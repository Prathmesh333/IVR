using SIPSorcery.SIP.App;

namespace Saarthi;

// Account validation and SIP digest challenges are delegated to SIPSorcery.
public sealed class RemoteSipAccount : ISIPAccount
{
    public string ID => "saarthi-remote-tester";
    public bool IsDisabled => false;
    public string HA1Digest => null!;
    public string SIPDomain { get; init; } = "saarthi-demo";
    public string SIPUsername { get; init; } = "tester";
    public string SIPPassword { get; init; } = "";
}

/// <summary>
/// Remote tunnel settings. PublicAddress is a hostname or IP (an optional
/// ":port" suffix is treated as the public SIP port) because UDP tunnel
/// providers such as Playit expose a hostname with a random public port,
/// not a stable IP:5060. PublicSipPort/PublicRtpPort override the advertised
/// SIP/RTP ports when they differ from the local bind ports (SipPort/RtpPort).
/// PublicRtpAddress optionally overrides the SDP connection address for media
/// when the RTP tunnel has a different public hostname/IP than the SIP tunnel
/// (an optional ":port" suffix is treated as PublicRtpPort).
/// </summary>
public sealed record RemoteOptions(string PublicAddress, string CredentialsFile, int? PublicSipPort = null, int? PublicRtpPort = null, string? PublicRtpAddress = null, List<string>? CredentialsFiles = null, bool AllowAnonymousCalls = false);
