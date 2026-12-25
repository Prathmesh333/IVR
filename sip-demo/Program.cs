using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;
using Saarthi;

Console.OutputEncoding = Encoding.UTF8;
if (args.Contains("--help"))
{
    Console.WriteLine("Local IVR: --pack FOLDER | --config FILE | --ip LAN_IP | --validate-menu | --check-audio | --self-test. Pack folders contain pack.json, menu.json and your audio recordings. Same-network SIP only.");
    return;
}
if (args.Contains("--probe")) { await Probe.Run(args); return; }
var root = FindRoot();
if (args.Contains("--self-test")) { SelfTest.Run(root); return; }
string? GetArg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
var settingsPath = Path.Combine(root, GetArg("--config") ?? "appsettings.json");
var json = File.ReadAllText(settingsPath);
using (var document = JsonDocument.Parse(json))
    if (document.RootElement.TryGetProperty("Remote", out _)) throw new InvalidDataException("This app supports local-network configuration only.");
var settings = JsonSerializer.Deserialize<Settings>(json)!;
var pack = LocalPack.Load(Path.Combine(root, GetArg("--pack") ?? settings.PackDirectory));
var data = pack.Menu; var audio = pack.Audio;
if (args.Contains("--validate-menu")) { Console.WriteLine("Menu structure valid: " + pack.Manifest.Name); audio.Report(data, false); return; }
if (args.Contains("--check-audio")) { audio.Report(data, true); return; }
bool transportOnly = args.Contains("--transport-only");
bool bankApi = args.Contains("--bank-api");
bool hrIdentity = args.Contains("--hr-identity");
var allowedIdentities = hrIdentity
    ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(root, "..", "bank-local", "identities.json")))!.Keys.ToHashSet(StringComparer.Ordinal)
    : null;
if (!transportOnly && !bankApi) audio.Report(data, true);
else if (transportOnly) Console.WriteLine("DIAGNOSTIC MODE: silent RTP transport test only; no voice prompts.");
if (bankApi && transportOnly) throw new ArgumentException("Choose either --bank-api or --transport-only.");
var ip = GetArg("--ip") ?? settings.ListenAddress;
if (ip == "auto") ip = NetworkInterface.GetAllNetworkInterfaces()
    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
    .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
    .FirstOrDefault(a => LanNetwork.IsLocal(a.Address) && !IPAddress.IsLoopback(a.Address))?.Address.ToString()
    ?? throw new InvalidOperationException("Connect to Wi-Fi or use --ip YOUR_LAN_IP.");
var address = IPAddress.Parse(ip);
if (!LanNetwork.IsLocal(address)) throw new InvalidOperationException("ListenAddress must be a local IPv4 address.");
var nic = NetworkInterface.GetAllNetworkInterfaces().SelectMany(n => n.GetIPProperties().UnicastAddresses).FirstOrDefault(a => a.Address.Equals(address));
int prefix = nic?.PrefixLength ?? (IPAddress.IsLoopback(address) ? 8 : 24);
bool IsAllowed(IPAddress peer) => LanNetwork.SameSubnet(peer, address, prefix);
Directory.CreateDirectory(Path.Combine(root, "logs"));
var logPath = Path.Combine(root, "logs", $"calls-{DateTime.Now:yyyy-MM-dd}.jsonl");
var logLock = new object();
void Log(string message)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
    lock (logLock) File.AppendAllText(logPath, JsonSerializer.Serialize(new { time = DateTimeOffset.Now, message }) + Environment.NewLine);
}
using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };
var transport = new SIPTransport();
transport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(address, settings.SipPort)));
int busy = 0; Task? activeCall = null;
Console.WriteLine($"\nLOCAL IVR — {(bankApi ? "Python Marathi demo" : pack.Manifest.Name)}\nCall sip:{settings.Extension}@{address}:{settings.SipPort} from Linphone on the same Wi-Fi.\nSIP UDP {settings.SipPort}; RTP/RTCP {settings.RtpPort}-{settings.RtpPort + 1}. One caller at a time.\nNavigation: {(bankApi ? "Follow the spoken menu" : string.Join(", ", data.Navigation.Select(k => k.Key + "=" + k.Value)))}\nCtrl+C stops the server.");
transport.SIPTransportRequestReceived += async (local, remote, request) =>
{
    try
    {
        if (!IsAllowed(remote.Address))
        {
            if (request.Method != SIPMethodsEnum.ACK) await transport.SendResponseAsync(remote, SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Forbidden, null));
            return;
        }
        if (request.Header.To.ToTag != null) return;
        if (hrIdentity && request.Method is SIPMethodsEnum.REGISTER or SIPMethodsEnum.INVITE)
        {
            string identity = request.Header.From.FromURI.User ?? "";
            if (!allowedIdentities!.Contains(identity))
            {
                await transport.SendResponseAsync(remote, SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Forbidden, null));
                return;
            }
        }
        if (request.Method is SIPMethodsEnum.REGISTER or SIPMethodsEnum.OPTIONS)
        {
            var response = SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Ok, null);
            if (request.Method == SIPMethodsEnum.REGISTER) { response.Header.Contact = request.Header.Contact; response.Header.Expires = request.Header.Expires == 0 ? 0 : 300; }
            await transport.SendResponseAsync(remote, response);
            return;
        }
        if (request.Method != SIPMethodsEnum.INVITE) return;
        if (request.URI.User != settings.Extension) { await transport.SendResponseAsync(remote, SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.NotFound, null)); return; }
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { await transport.SendResponseAsync(remote, SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.BusyHere, null)); return; }
        activeCall = ServeCall(request, remote);
    }
    catch (Exception ex) { Log("SIP request error: " + ex.Message); }
};
try { await Task.Delay(Timeout.Infinite, shutdown.Token); } catch (OperationCanceledException) { }
if (activeCall != null) { try { await activeCall.WaitAsync(TimeSpan.FromSeconds(4)); } catch (Exception) { } }
transport.Shutdown();

async Task ServeCall(SIPRequest request, SIPEndPoint remote)
{
    var ua = new SIPUserAgent(transport, null);
    using var callCts = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
    callCts.CancelAfter(TimeSpan.FromMinutes(settings.MaximumCallMinutes));
    var keys = Channel.CreateBounded<char>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropWrite });
    var engine = new MenuEngine(data);
    // Explicit None avoids the library's optional built-in music/test sources.
    var source = new AudioExtrasSource(new AudioEncoder(), new AudioSourceOptions { AudioSource = AudioSourcesEnum.None });
    source.RestrictFormats(f => f.Codec is AudioCodecsEnum.PCMU or AudioCodecsEnum.PCMA);
    var endpoints = new MediaEndPoints { AudioSource = source };
    var media = new VoIPMediaSession(endpoints, address, settings.RtpPort);
    media.AudioExtrasSource.SetSource(AudioSourcesEnum.None);
    media.AcceptRtpFromAny = false;
    ua.OnCallHungup += _ => callCts.Cancel();
    ua.ServerCallCancelled += (_, _) => callCts.Cancel();
    ua.ServerCallRingTimeout += _ => callCts.Cancel();
    ua.OnDtmfTone += (tone, _) =>
    {
        char digit = tone switch { <= 9 => (char)('0' + tone), 10 => '*', 11 => '#', _ => '?' };
        keys.Writer.TryWrite(digit);
    };
    try
    {
        Log($"Incoming call {request.Header.CallId} from {remote.Address}");
        var uas = ua.AcceptCall(request);
        await Task.Delay(250, callCts.Token);
        if (!await ua.Answer(uas, media, address)) return;
        await media.Start();
        Log($"Media target: {media.AudioDestinationEndPoint}");
        Log("Call answered; menu main");
        await Task.Delay(250, callCts.Token);
        if (bankApi)
        {
            await RunBankApi(request.Header.From.FromURI.User ?? "", callCts.Token);
            return;
        }
        string prompt = engine.Prompt;
        while (!callCts.IsCancellationRequested)
        {
            if (engine.Finished)
            {
                await Play(prompt, callCts.Token);
                break;
            }
            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(callCts.Token);
            using var playCts = CancellationTokenSource.CreateLinkedTokenSource(callCts.Token);
            var read = keys.Reader.ReadAsync(waitCts.Token).AsTask();
            var playback = Play(prompt, playCts.Token);
            var completed = await Task.WhenAny(playback, read);
            if (completed == playback)
            {
                await playback;
                try { await read.WaitAsync(TimeSpan.FromSeconds(settings.IdleSeconds), callCts.Token); }
                catch (TimeoutException) { waitCts.Cancel(); }
            }
            if (read.IsCompletedSuccessfully)
            {
                playCts.Cancel();
                media.AudioExtrasSource.CancelSendAudioFromStream();
                try { await playback; }
                catch (OperationCanceledException) when (!callCts.IsCancellationRequested) { }
                char key = await read;
                prompt = engine.Key(key);
                Log($"DTMF {key} -> {engine.Node}/{prompt}: {engine.Description}");
            }
            else
            {
                callCts.Token.ThrowIfCancellationRequested();
                prompt = engine.Timeout();
                Log($"No input -> {prompt}");
            }
        }
    }

    catch (OperationCanceledException) { Log("Call ended/disconnected or reached duration limit"); }
    catch (Exception ex) { Log($"Call error: {ex.Message}"); }
    finally
    {
        callCts.Cancel();
        media.AudioExtrasSource.CancelSendAudioFromStream();
        var sentPackets = media.AudioRtcpSession?.PacketsSentCount;
        if (ua.IsCallActive) ua.Hangup();
        media.Close("Demo call finished");
        ua.Close();
        keys.Writer.TryComplete();
        Interlocked.Exchange(ref busy, 0);
        Log($"Call closed; audioPacketsSent={sentPackets}");
    }

    async Task RunBankApi(string caller, CancellationToken ct)
    {
        // Loopback only. Caller is a fictional demo identifier, never authentication.
        using var client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:8082"), Timeout = TimeSpan.FromSeconds(15) };
        static StringContent JsonBody(object value) => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");
        string state = "main";
        string? digit = null;
        int idle = 0;
        int pinFailures = 0;
        while (!ct.IsCancellationRequested)
        {
            using var stepBody = JsonBody(new { state, digit, caller });
            using var response = await client.PostAsync("/step", stepBody, ct);
            response.EnsureSuccessStatusCode();
            using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            state = result.RootElement.GetProperty("state").GetString()!;
            string prompt = result.RootElement.GetProperty("prompt").GetString()!;
            if (result.RootElement.TryGetProperty("tool", out var tool))
                Console.WriteLine($"Tool {tool.GetString()}: {result.RootElement.GetProperty("data")}");
            Console.WriteLine("Marathi reply: " + prompt);
            using var speechBody = JsonBody(new { text = prompt });
            using var speech = await client.PostAsync("/audio", speechBody, ct);
            speech.EnsureSuccessStatusCode();
            using var pcm = new MemoryStream(await speech.Content.ReadAsByteArrayAsync(ct));
            using var playCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var playback = media.AudioExtrasSource.SendAudioFromStream(pcm, AudioSamplingRatesEnum.Rate8KHz).WaitAsync(playCts.Token);
            if (state == "end") { await playback; return; }
            if (state == "pin")
            {
                // Keep the fictional access code in memory for this call only.
                // Never log individual verification digits or the completed code.
                using var pinCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var code = new StringBuilder(4);
                try
                {
                    for (int i = 0; i < 4; i++)
                    {
                        char key = await keys.Reader.ReadAsync(pinCts.Token).AsTask()
                            .WaitAsync(TimeSpan.FromSeconds(settings.IdleSeconds), ct);
                        if (i == 0)
                        {
                            playCts.Cancel();
                            media.AudioExtrasSource.CancelSendAudioFromStream();
                            try { await playback; } catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                        }
                        if (key < '0' || key > '9') break;
                        code.Append(key);
                    }
                }
                catch (TimeoutException) { }
                finally
                {
                    pinCts.Cancel();
                    playCts.Cancel();
                    media.AudioExtrasSource.CancelSendAudioFromStream();
                }
                using var verifyBody = JsonBody(new { caller, code = code.ToString() });
                using var verification = await client.PostAsync("/verify", verifyBody, ct);
                verification.EnsureSuccessStatusCode();
                using var verdict = JsonDocument.Parse(await verification.Content.ReadAsStringAsync(ct));
                bool ok = verdict.RootElement.GetProperty("ok").GetBoolean();
                state = ok ? verdict.RootElement.GetProperty("state").GetString()!
                    : (++pinFailures >= 3 ? "locked" : "pin_error");
                digit = null;
                Log(ok ? "Demo access code verified" : "Demo access code rejected");
                continue;
            }
            var read = keys.Reader.ReadAsync(readCts.Token).AsTask();
            if (await Task.WhenAny(playback, read) == playback)
            {
                await playback;
                try { await read.WaitAsync(TimeSpan.FromSeconds(settings.IdleSeconds), ct); }
                catch (TimeoutException) { readCts.Cancel(); }
            }
            if (read.IsCompletedSuccessfully)
            {
                playCts.Cancel();
                media.AudioExtrasSource.CancelSendAudioFromStream();
                try { await playback; } catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                digit = (await read).ToString();
                idle = 0;
                Log("Bank demo DTMF " + digit);
            }
            else
            {
                ct.ThrowIfCancellationRequested();
                if (++idle >= 2) return;
                digit = "#";
            }
        }
    }
    async Task Play(string id, CancellationToken ct)
    {
        if (transportOnly)
        {
            // Zero PCM is a silent transport fixture, never a replacement voice prompt.
            using var silence = new MemoryStream(new byte[16000 * 10]);
            await media.AudioExtrasSource.SendAudioFromStream(silence, AudioSamplingRatesEnum.Rate8KHz).WaitAsync(ct);
            return;
        }
        var ids = new List<string> { id };
        if (!engine.Finished && id == engine.Prompt && data.Nodes[engine.Node].AppendNavigation && data.Common.Navigation != null) ids.Add(data.Common.Navigation);
        foreach (var part in ids)
        {
            ct.ThrowIfCancellationRequested();
            var path = audio.PathFor(part);
            if (!File.Exists(path)) throw new FileNotFoundException($"Missing voice recording {part}. Prepare the configured voice pack before calling.", path);
            using var stream = File.OpenRead(path);
            await media.AudioExtrasSource.SendAudioFromStream(stream, AudioSamplingRatesEnum.Rate8KHz).WaitAsync(ct);
            // A digit interrupts the entire announcement, including navigation.
            if (keys.Reader.TryPeek(out _)) break;
        }
    }

}

static string FindRoot()
{
    foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "appsettings.json"))) return d.FullName;
    throw new DirectoryNotFoundException("Run beside appsettings.json or use Start-Server.cmd.");
}
public sealed record Settings(string ListenAddress = "auto", int SipPort = 5060, int RtpPort = 10000, string Extension = "800", int IdleSeconds = 15, int MaximumCallMinutes = 10, string PackDirectory = "packs/starter");
