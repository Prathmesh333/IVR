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

public sealed record RemoteOptions(string PublicAddress, string CredentialsFile);
