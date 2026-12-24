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
var root = FindRoot();
if (args.Contains("--self-test")) { SelfTest.Run(root); return; }
if (args.Contains("--probe")) { await Probe.Run(args); return; }
string? GetArg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
var settingsPath = Path.Combine(root, GetArg("--config") ?? "appsettings.json");
var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath))!;
var ip = GetArg("--ip") ?? settings.ListenAddress;
if (ip == "auto") ip = NetworkInterface.GetAllNetworkInterfaces()
    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))?.Address.ToString()
    ?? throw new InvalidOperationException("No LAN IPv4 address found. Use --ip YOUR_WIFI_IP.");
var address = IPAddress.Parse(ip);
List<RemoteSipAccount> remoteAccounts = new();
var advertisedAddress = address;
string advertisedHost = address.ToString();
int publicSipPort = settings.SipPort;
int? publicRtpPort = null;
var advertisedRtpAddress = address;
if (settings.Remote != null)
{
    if (!IPAddress.IsLoopback(address)) throw new InvalidOperationException("Remote tunnel mode must bind to loopback.");
    // PublicAddress may be a tunnel hostname (e.g. xxx.tun.ply.gg), an IP, or host:port.
    advertisedHost = settings.Remote.PublicAddress.Trim();
    int? embeddedPort = null;
    int colon = advertisedHost.LastIndexOf(':');
    if (colon > 0 && advertisedHost.Contains('.') && int.TryParse(advertisedHost[(colon + 1)..], out int parsedPort))
    {
        embeddedPort = parsedPort;
        advertisedHost = advertisedHost[..colon];
    }
    if (IPAddress.TryParse(advertisedHost, out var parsedIp)) advertisedAddress = parsedIp;
    else
    {
        try { advertisedAddress = Dns.GetHostAddresses(advertisedHost).First(a => a.AddressFamily == AddressFamily.InterNetwork); }
        catch (Exception ex) { throw new InvalidOperationException($"Cannot resolve remote public address '{advertisedHost}'.", ex); }
    }
    publicSipPort = settings.Remote.PublicSipPort ?? embeddedPort ?? settings.SipPort;
    publicRtpPort = settings.Remote.PublicRtpPort;
    advertisedRtpAddress = advertisedAddress;
    if (settings.Remote.PublicRtpAddress != null)
    {
        string rtpHost = settings.Remote.PublicRtpAddress.Trim();
        int rtpColon = rtpHost.LastIndexOf(':');
        if (rtpColon > 0 && rtpHost.Contains('.') && int.TryParse(rtpHost[(rtpColon + 1)..], out int embeddedRtpPort))
        {
            publicRtpPort ??= embeddedRtpPort;
            rtpHost = rtpHost[..rtpColon];
        }
        if (IPAddress.TryParse(rtpHost, out var parsedRtpIp)) advertisedRtpAddress = parsedRtpIp;
        else
        {
            try { advertisedRtpAddress = Dns.GetHostAddresses(rtpHost).First(a => a.AddressFamily == AddressFamily.InterNetwork); }
            catch (Exception ex) { throw new InvalidOperationException($"Cannot resolve remote public RTP address '{rtpHost}'.", ex); }
        }
    }
    var credentialFiles = new List<string> { settings.Remote.CredentialsFile };
    if (settings.Remote.CredentialsFiles != null) credentialFiles.AddRange(settings.Remote.CredentialsFiles);
    foreach (var file in settings.Remote.AllowAnonymousCalls ? Enumerable.Empty<string>() : credentialFiles)
    {
        var account = JsonSerializer.Deserialize<RemoteSipAccount>(File.ReadAllText(Path.Combine(root, file)))!;
        if (string.IsNullOrWhiteSpace(account.SIPUsername) || account.SIPPassword.Length < 12)
            throw new InvalidOperationException($"Remote mode requires a tester account with a strong password ({file}).");
        if (remoteAccounts.Any(a => a.SIPUsername == account.SIPUsername))
            throw new InvalidOperationException($"Duplicate remote tester username '{account.SIPUsername}' ({file}).");
        remoteAccounts.Add(account);
    }
}
var nicAddress = NetworkInterface.GetAllNetworkInterfaces().SelectMany(n => n.GetIPProperties().UnicastAddresses)
    .FirstOrDefault(a => a.Address.Equals(address));
int prefix = nicAddress?.PrefixLength ?? (IPAddress.IsLoopback(address) ? 8 : 24);
bool IsAllowed(IPAddress remote) => IPAddress.IsLoopback(remote) || SameSubnet(remote, address, prefix);
var data = MenuEngine.Load(Path.Combine(root, settings.MenuFile));
MenuValidation.Check(data);
var audio = new PromptStore(Path.Combine(root, settings.AudioDirectory));
bool transportOnly = args.Contains("--transport-only");
if (args.Contains("--check-audio") || args.Contains("--validate-menu")) { audio.Check(data, true, settings.AllowPartialAudio); return; }
if (!transportOnly) audio.Check(data, false, settings.AllowPartialAudio);
else Console.WriteLine("DIAGNOSTIC MODE: silent RTP only; speech recordings are not tested.");
Directory.CreateDirectory(Path.Combine(root, "logs"));
var logPath = Path.Combine(root, "logs", $"calls-{DateTime.Now:yyyy-MM-dd}.jsonl");
var logLock = new object();
void Log(string text)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {text}");
    lock (logLock) File.AppendAllText(logPath, JsonSerializer.Serialize(new { time = DateTimeOffset.Now, message = text }) + Environment.NewLine);
}

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };
var transport = new SIPTransport();
if (settings.Remote != null) transport.ContactHost = $"{advertisedHost}:{publicSipPort}";
// Contact for challenge responses: some clients (Linphone/belle-sip) route the
// authenticated INVITE retry using the 401 response Contact (or fall back to
// the Via received address, which behind a tunnel is a loopback-range peer).
List<SIPContactHeader>? remoteContact = null;
if (settings.Remote != null) remoteContact = SIPContactHeader.CreateSIPContactList(SIPURI.ParseSIPURI($"sip:{advertisedHost}:{publicSipPort}"));
transport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(address, settings.SipPort)));
int busy = 0;
Task? activeCall = null;
string publicRtpDescription = publicRtpPort == null ? "bound RTP port advertised" : $"public RTP port {publicRtpPort}";
if (settings.Remote != null && publicRtpPort == null)
    Console.WriteLine("REMOTE AUDIO INCOMPLETE: create the RTP tunnel and set Remote.PublicRtpPort. Registration alone does not verify audio.");
Console.WriteLine($"\nSAARTHI IVR — {settings.Language} SIP IVR\nCall sip:{settings.Extension}@{advertisedHost}:{publicSipPort} from your phone.\nUDP SIP {settings.SipPort}; RTP/RTCP {settings.RtpPort}-{settings.RtpPort + 1}; {publicRtpDescription}.\nMode: {(settings.Remote == null ? "LAN-only" : (settings.Remote.AllowAnonymousCalls ? "anonymous UDP tunnel demo" : "authenticated UDP tunnel"))}; one caller, demo only. {(data.Tree != null ? "9/# repeat / * back / 0 support" : "# repeat / * back / 0 main")}.\nVoice pack: {settings.AudioDirectory}\nLogs: {logPath}\nCtrl+C stops the server.\n");
transport.SIPTransportRequestReceived += async (local, remote, request) =>
{
    try
    {
        if (!IsAllowed(remote.Address))
        {
            Log($"Forbidden {request.Method} from {remote.Address} to {request.URI}");
            if (request.Method != SIPMethodsEnum.ACK)
                await transport.SendResponseAsync(SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Forbidden, null));
            return;
        }
        // In-dialog traffic is handled by the per-call user agent. Exception: some
        // clients (Linphone/belle-sip) copy the To tag from a 401 challenge into
        // their authenticated INVITE retry; when no call is active, treat that
        // retry as a new call instead of silently dropping it.
        if (request.Header.To.ToTag != null)
        {
            bool isAuthRetry = request.Method == SIPMethodsEnum.INVITE && (request.Header.AuthenticationHeaders?.Count ?? 0) > 0 && busy == 0;
            if (!isAuthRetry)
            {
                if (request.Method == SIPMethodsEnum.INVITE) Log($"Dropping in-dialog INVITE from {remote.Address} callId={request.Header.CallId} authCount={(request.Header.AuthenticationHeaders?.Count ?? 0)} busy={busy}");
                return;
            }
            Log($"Treating in-dialog authenticated INVITE retry as new call from {remote.Address}");
        }
        if (remoteAccounts.Count > 0 && settings.Remote?.AllowAnonymousCalls != true && request.Method is SIPMethodsEnum.REGISTER or SIPMethodsEnum.INVITE)
        {
            if (request.Method == SIPMethodsEnum.INVITE) Log($"Incoming INVITE identity={request.Header.From.FromURI.User}@{request.Header.From.FromURI.Host}; destination={request.URI}; client={request.Header.UserAgent}; callId={request.Header.CallId}");
            var suppliedUser = request.Header.AuthenticationHeaders?.FirstOrDefault()?.SIPDigest?.Username;
            var account = suppliedUser == null ? remoteAccounts[0] : remoteAccounts.FirstOrDefault(a => a.SIPUsername == suppliedUser);
            if (account == null)
            {
                await transport.SendResponseAsync(SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Forbidden, null));
                Log($"Unknown SIP account on {request.Method} from {remote.Address}; callId={request.Header.CallId}");
                return;
            }
            // The library contract requires a single validation per SIP request.
            var authentication = SIPRequestAuthenticator.AuthenticateSIPRequest(local, remote, request, account);
            if (!authentication.Authenticated)
            {
                Log($"Authentication challenge {request.Method} from {remote.Address}: {authentication.ErrorResponse}; credentialsPresent={suppliedUser != null}; callId={request.Header.CallId}");
                var denied = SIPResponse.GetResponse(request, authentication.ErrorResponse, null);
                if (request.Method == SIPMethodsEnum.INVITE)
                    denied.Header.To.ToTag ??= Guid.NewGuid().ToString("N")[..12];
                if (authentication.AuthenticationRequiredHeader != null)
                    denied.Header.AuthenticationHeaders.Add(authentication.AuthenticationRequiredHeader);
                if (remoteContact != null) denied.Header.Contact = remoteContact;
                // Stateless send (like REGISTER above): a UASInviteTransaction routes
                // the response by the Via sent-by in the request, which behind a UDP
                // tunnel points at the caller's private address, so the challenge
                // never returns through the tunnel and the caller never retries.
                var challengeResult = await transport.SendResponseAsync(remote, denied);
                Log($"Authentication response sent to tunnel peer {remote}; result={challengeResult}; callId={request.Header.CallId}");
                return;
            }
            else if (request.Method == SIPMethodsEnum.INVITE) Log($"Authenticated INVITE as {account.SIPUsername} from {remote.Address}; callId={request.Header.CallId}");
        }
        if (request.Method == SIPMethodsEnum.OPTIONS || request.Method == SIPMethodsEnum.REGISTER)
        {
            // Minimal LAN registration acknowledgment for softphones. No passwords or
            // persistent location database, no outbound routing, no provider account.
            var response = SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Ok, null);
            if (request.Method == SIPMethodsEnum.REGISTER)
            {
                response.Header.Contact = request.Header.Contact;
                response.Header.Expires = request.Header.Expires == 0 ? 0 : 300;
                Log($"SIP registration accepted from {remote.Address}; user={request.Header.From.FromURI.User}; callId={request.Header.CallId}");
            }
            await transport.SendResponseAsync(remote, response);
            return;
        }
        if (request.Method != SIPMethodsEnum.INVITE) return;
        if (request.URI.User != settings.Extension)
        {
            Log($"Rejecting INVITE to {request.URI} from {remote.Address}: extension mismatch");
            await transport.SendResponseAsync(SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.NotFound, null));
            return;
        }
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
        {
            Log($"Rejecting INVITE from {remote.Address}: busy");
            await transport.SendResponseAsync(SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.BusyHere, null));
            return;
        }
        activeCall = ServeCall(request, remote);
    }
    catch (Exception ex) { Log($"SIP request error: {ex.Message}"); }
};

try { await Task.Delay(Timeout.Infinite, shutdown.Token); }
catch (OperationCanceledException) { }
if (activeCall != null) { try { await activeCall.WaitAsync(TimeSpan.FromSeconds(4)); } catch (Exception) { } }
transport.Shutdown();

async Task ServeCall(SIPRequest request, SIPEndPoint remote)
{
    var ua = new SIPUserAgent(transport, null);
    using var callCts = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
    callCts.CancelAfter(TimeSpan.FromMinutes(settings.MaximumCallMinutes));
    var keys = Channel.CreateBounded<char>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropWrite });
    var engine = new MenuEngine(data, settings.AllowPartialAudio ? audio.IsReady : null);
    // Explicit None avoids the library's optional built-in music/test sources.
    var source = new AudioExtrasSource(new AudioEncoder(), new AudioSourceOptions { AudioSource = AudioSourcesEnum.None });
    source.RestrictFormats(f => f.Codec is AudioCodecsEnum.PCMU or AudioCodecsEnum.PCMA);
    var endpoints = new MediaEndPoints { AudioSource = source };
    VoIPMediaSession media = settings.Remote != null && publicRtpPort.HasValue
        ? new TunnelMediaSession(endpoints, address, settings.RtpPort, advertisedRtpAddress, publicRtpPort.Value)
        : new VoIPMediaSession(endpoints, address, settings.RtpPort);
    media.AudioExtrasSource.SetSource(AudioSourcesEnum.None);
    media.AcceptRtpFromAny = false;
    var relayReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var relayGate = new object();
    if (settings.Remote != null)
    {
        // The UDP tunnel rewrites the caller's media source to a loopback peer.
        // Learn that return path after authentication, then lock it for the call.
        media.AcceptRtpFromAny = true;
        var sink = new IPEndPoint(IPAddress.Loopback, 9);
        IPEndPoint audioReturn = sink, controlReturn = sink;
        void LearnPeer(IPEndPoint peer)
        {
            if (!IPAddress.IsLoopback(peer.Address)) return;
            lock (relayGate)
            {
                if (relayReady.Task.IsCompleted) return;
                audioReturn = peer;
                media.SetDestination(SDPMediaTypesEnum.audio, audioReturn, controlReturn);
                media.AcceptRtpFromAny = false;
                relayReady.TrySetResult();
            }
            Log("Authenticated tunnel media return path established.");
        }
        media.OnRtpPacketReceived += (peer, type, _) => { if (type == SDPMediaTypesEnum.audio) LearnPeer(peer); };
        media.OnRtpEvent += (peer, _, _) => LearnPeer(peer);
        media.OnReceiveReport += (peer, type, _) =>
        {
            if (type != SDPMediaTypesEnum.audio || !IPAddress.IsLoopback(peer.Address)) return;
            lock (relayGate)
            {
                controlReturn = peer;
                media.SetDestination(SDPMediaTypesEnum.audio, audioReturn, controlReturn);
            }
        };
    }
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
        if (!await ua.Answer(uas, media, advertisedAddress)) return;
        await media.Start();
        if (settings.Remote != null) Log($"Remote SDP audio endpoint: {advertisedRtpAddress}:{publicRtpPort ?? settings.RtpPort}");
        if (settings.Remote != null)
        {
            lock (relayGate)
                if (!relayReady.Task.IsCompleted)
                    media.SetDestination(SDPMediaTypesEnum.audio, new IPEndPoint(IPAddress.Loopback, 9), new IPEndPoint(IPAddress.Loopback, 9));
            await relayReady.Task.WaitAsync(TimeSpan.FromSeconds(15), callCts.Token);
        }
        Log($"Media target: {media.AudioDestinationEndPoint}");
        Log("Call answered; menu main");
        await Task.Delay(250, callCts.Token);
        string prompt = "main";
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
                Log($"DTMF {key} -> {engine.Node}/{prompt}: {engine.Description}; payment={engine.Payment}; cardBlocked={engine.CardBlocked}");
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
    catch (TimeoutException) when (settings.Remote != null) { Log("No tunneled media received within 15 seconds. Check the RTP tunnel and Remote.PublicRtpAddress/PublicRtpPort."); }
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
        Log($"Call closed; payment={engine.Payment}; requests={engine.Requests}; audioPacketsSent={sentPackets}");
    }

    async Task Play(string id, CancellationToken ct)
    {
        if (settings.AllowPartialAudio && id == "goodbye" && !audio.IsReady(id))
        {
            Log("Voice preview: ending call without an unavailable goodbye recording.");
            return;
        }
        if (transportOnly)
        {
            // Zero PCM is a silent transport fixture, never a replacement voice prompt.
            using var silence = new MemoryStream(new byte[16000 * 10]);
            await media.AudioExtrasSource.SendAudioFromStream(silence, AudioSamplingRatesEnum.Rate8KHz).WaitAsync(ct);
            return;
        }
        var ids = new List<string> { id };
        if (data.Tree != null ? data.Tree.GetValueOrDefault(id)?.Leaf == true : id.Contains('-') && id is not ("confirm-card" or "confirm-payment" or "payment-verified")) ids.Add("navigation");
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

static bool SameSubnet(IPAddress a, IPAddress b, int prefix)
{
    var left = a.GetAddressBytes(); var right = b.GetAddressBytes();
    if (left.Length != 4 || right.Length != 4) return false;
    for (int bit = 0; bit < prefix; bit++)
        if ((left[bit / 8] & (1 << (7 - bit % 8))) != (right[bit / 8] & (1 << (7 - bit % 8)))) return false;
    return true;
}

static string FindRoot()
{
    foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "appsettings.json"))) return d.FullName;
    throw new DirectoryNotFoundException("Run beside appsettings.json or use the packaged Start-Server.cmd.");
}

public sealed record Settings(string ListenAddress, int SipPort, int RtpPort, string Extension, int IdleSeconds, int MaximumCallMinutes, string AudioDirectory = "audio", string Language = "Hindi", bool AllowPartialAudio = false, RemoteOptions? Remote = null, string MenuFile = "menus.json");

public sealed class PromptStore(string directory)
{
    public string PathFor(string id) => Path.Combine(directory, id + ".raw");
    public bool IsReady(string id) => File.Exists(PathFor(id)) && new FileInfo(PathFor(id)).Length >= 320;
    public void Check(MenuData data, bool reportOnly, bool allowPartial = false)
    {
        var ids = new List<string> { "main", "navigation", "invalid", "timeout", "goodbye", "confirm-card", "confirm-payment", "card-blocked", "cancelled", "payment-verified", "payment-blocked", "payment-approved" };
        foreach (var m in data.Menus)
        {
            ids.Add(m.Id);
            for (int i = 0; i < m.Items.Count; i++)
                if (m.Items[i][2] is not ("block" or "verify")) ids.Add($"{m.Id}-{i + 1}");
        }
        if (data.Tree != null) ids = data.Tree.Keys.Concat(new[] { "navigation", "invalid", "timeout", "goodbye" }).Distinct().ToList();
        var missing = ids.Where(id => !IsReady(id)).ToList();
        Console.WriteLine($"Voice audio: {ids.Count - missing.Count}/{ids.Count} prompts ready.");
        if (missing.Count > 0)
        {
            Console.WriteLine("Missing: " + string.Join(", ", missing));
            if (allowPartial)
            {
                var essential = new[] { "main", "navigation", "invalid", "timeout" }.Concat(data.Menus.Select(m => m.Id));
                var missingEssential = essential.Where(id => !IsReady(id)).ToArray();
                if (missingEssential.Length == 0)
                {
                    Console.WriteLine("VOICE PREVIEW: unavailable choices are disabled; no language fallback. An unavailable goodbye is skipped.");
                    return;
                }
                Console.WriteLine("Missing essential preview prompts: " + string.Join(", ", missingEssential));
            }
            if (!reportOnly) throw new InvalidOperationException("Audio incomplete. Run Prepare-Audio.ps1; the server won't answer with silent menus.");
            Environment.ExitCode = 1;
        }
    }
}
