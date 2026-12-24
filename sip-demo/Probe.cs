using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Saarthi;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;

/// <summary>A real SIP/RTP client for local integration checks, not a mocked call.</summary>
public static class Probe
{
    public static async Task Run(string[] args)
    {
        string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        var target = Option("--target", "sip:800@127.0.0.1:5060");
        var digits = Option("--digits", "2#*4111");
        var credentialsPath = Option("--credentials", "");
        var account = string.IsNullOrEmpty(credentialsPath) ? null : JsonSerializer.Deserialize<RemoteSipAccount>(File.ReadAllText(credentialsPath));
        var source = new AudioExtrasSource(new AudioEncoder(), new AudioSourceOptions { AudioSource = AudioSourcesEnum.None });
        source.RestrictFormats(f => f.Codec is AudioCodecsEnum.PCMU or AudioCodecsEnum.PCMA);
        // Binding to Any advertises 0.0.0.0 in SDP, which is not a reachable
        // RTP destination. Select the interface used to reach the target.
        var targetUri = new Uri("sip://" + target["sip:".Length..]);
        var targetAddress = Dns.GetHostAddresses(targetUri.Host).First(a => a.AddressFamily == AddressFamily.InterNetwork);
        using var routeSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        routeSocket.Connect(targetAddress, targetUri.Port > 0 ? targetUri.Port : 5060);
        var localAddress = ((IPEndPoint)routeSocket.LocalEndPoint!).Address;
        var media = new VoIPMediaSession(new MediaEndPoints { AudioSource = source }, localAddress);
        media.AudioExtrasSource.SetSource(AudioSourcesEnum.None);
        int packets = 0, voicePackets = 0;
        media.OnRtpPacketReceived += (_, type, packet) =>
        {
            if (type == SDPMediaTypesEnum.audio && packet.Header.PayloadType is 0 or 8)
            {
                Interlocked.Increment(ref packets);
                byte silent = packet.Header.PayloadType == 0 ? (byte)255 : (byte)213;
                byte negativeSilent = packet.Header.PayloadType == 0 ? (byte)127 : (byte)85;
                if (packet.Payload.Any(b => b != silent && b != negativeSilent)) Interlocked.Increment(ref voicePackets);
            }
        };
        var transport = new SIPTransport();
        transport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(localAddress, 0)));
        var ua = new SIPUserAgent(transport, null);
        bool hungup = false;
        ua.OnCallHungup += _ => hungup = true;
        try
        {
            bool answered = await ua.Call(target, account?.SIPUsername, account?.SIPPassword, media).WaitAsync(TimeSpan.FromSeconds(15));
            if (args.Contains("--expect-auth-rejection"))
            {
                if (answered) throw new Exception("Unauthenticated probe was unexpectedly answered.");
                Console.WriteLine("PASS: unauthenticated call was rejected.");
                return;
            }
            if (!answered) throw new Exception("SIP call was not answered.");
            if (args.Contains("--signaling-only"))
            {
                Console.WriteLine("PASS: SIP authentication and call answer completed. Media was not tested.");
                return;
            }
            Console.WriteLine($"Probe media target: {media.AudioDestinationEndPoint}; codecs: {string.Join(',', media.AudioLocalTrack.Capabilities)}");
            await Task.Delay(2000);
            foreach (char digit in digits)
            {
                byte tone = digit switch { '*' => 10, '#' => 11, _ => (byte)(digit - '0') };
                await ua.SendDtmf(tone);
                await Task.Delay(700);
            }
            await Task.Delay(1500);
            Console.WriteLine($"RTP statistics: received={media.AudioRtcpSession?.PacketsReceivedCount}, sent={media.AudioRtcpSession?.PacketsSentCount}");
            if (packets < 10 || (!args.Contains("--allow-silence") && voicePackets < 5)) throw new Exception($"Insufficient received audio: packets={packets}, active={voicePackets}");
            Console.WriteLine($"PASS: SIP answered; received {packets} G.711 RTP packets ({voicePackets} non-silent); sent DTMF {digits}; remoteHungup={hungup}.");
        }
        finally
        {
            if (ua.IsCallActive) ua.Hangup();
            await Task.Delay(250);
            media.Close("Probe finished"); ua.Close(); transport.Shutdown();
        }
    }
}
