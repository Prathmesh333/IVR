using System.Net;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

namespace Saarthi;

/// <summary>
/// Advertise the UDP relay's media address while retaining SIPUserAgent's
/// standard answer, ACK, DTMF and BYE handling. Sockets keep their local ports.
/// </summary>
public sealed class TunnelMediaSession(MediaEndPoints endpoints, IPAddress bindAddress, int bindPort,
    IPAddress publicAddress, int publicPort) : VoIPMediaSession(endpoints, bindAddress, bindPort)
{
    public override SDP CreateAnswer(IPAddress connectionAddress) => Advertise(base.CreateAnswer(publicAddress));
    public override SDP CreateOffer(IPAddress connectionAddress) => Advertise(base.CreateOffer(publicAddress));

    private SDP Advertise(SDP description)
    {
        foreach (var section in description.Media.Where(m => m.Media == SDPMediaTypesEnum.audio && m.Port != 0))
            section.Port = publicPort;
        return description;
    }
}
