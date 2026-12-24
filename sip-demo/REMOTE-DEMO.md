> Active voice/menu flow: [Marathi Payroll & HR demo](HR-DEMO.md). The older bank setup below is retained for reference.

> Current testing mode: `Remote.AllowAnonymousCalls=true`. REGISTER and INVITE
> do not require credentials. The public demo is accessible to anyone who knows
> its address; it has one-call capacity and no real banking or outbound routing.
> Set this flag to false and restart to restore the authenticated setup below.
> An unauthenticated public probe passed with audio and keypad events.

# Saarthi IVR — remote demonstration via Playit tunnel

Latest follow-up: [Codex fixes and verification](../remote-demo-worklog/CODEX-FIXES.md). The live server now uses normal SIPUserAgent call handling with `TunnelMediaSession` for public audio addressing. Both tester accounts now pass calls through the public SIP and audio tunnels, including non-silent G.711 audio and keypad events. A physical phone on another network remains the final manual check.

Lets a phone **outside your LAN** (mobile data, another Wi-Fi, another city)
call this PC's SIP IVR through a Playit.gg UDP tunnel, with digest
authentication. The PC must stay on, online, and running both the Playit
agent and the remote-mode SIP server for the whole demonstration.

## How it works

```text
Phone (Linphone, any internet connection)
  |  SIP to edu-breakout.tun.ply.gg:55433 (UDP)
  v
Playit cloud  --->  playitd agent on this PC  --->  127.0.0.1:15060
                                                        Saarthi remote server
  ^                                                       (digest auth: tester@saarthi-demo)
  |  RTP to lotion-address.tun.ply.gg:55924   |
  |                                                             v
Playit cloud  --->  playitd agent on this PC  --->  127.0.0.1:15062 (bound RTP)
```

- The SIP server binds **loopback only** in remote mode; only the tunnel
  agent can reach it, and REGISTER/INVITE require digest credentials
  (`remote.secrets.json`, git-ignored).
- Playit assigns a **random public port per tunnel**, unlike LAN mode's
  fixed 5060/10000. `appsettings.remote.json` therefore has separate
  `Remote.PublicSipPort` / `Remote.PublicRtpPort` (and optional
  `Remote.PublicRtpAddress` if the RTP tunnel hostname differs from the
  SIP tunnel hostname). When the public RTP port differs from the bound
  port, `TunnelMediaSession.cs` advertises the public address and port through
  SDP creation hooks. SIPUserAgent handles answering and call teardown.
  The server learns the tunnel return peer from initial RTP/DTMF packets.
- Keep the bound RTP port at `15062`, with its companion RTCP port `15063`.

## Tunnels

| Tunnel | Public endpoint | Local destination | Status |
| --- | --- | --- | --- |
| SIP | `edu-breakout.tun.ply.gg:55433` (147.185.221.216:55433) | `127.0.0.1:15060` UDP | Created; verified by probe 24 Dec |
| RTP | `lotion-address.tun.ply.gg:55924` (147.185.221.220:55924) | `127.0.0.1:15062` UDP | Active; audio and keypad verified |

The audio tunnel already forwards to the correct local destination; no further
local-address entry is needed. Remote config uses `PublicRtpAddress` =
`lotion-address.tun.ply.gg` and `PublicRtpPort` = `55924`.
Keep the Linphone SIP account on `edu-breakout.tun.ply.gg:55433`.
No RTCP tunnel is configured for this demo.

## Run (demo day)

```powershell
cd sip-demo
# 1. Playit agent (skip if already running; check with the status command)
.\.tools\playit\playit.exe --socket-path '\\.\pipe\SaarthiPlayit' status
.\.tools\playit\playitd.exe --secret-path .tools\playit\playit.toml --socket-path '\\.\pipe\SaarthiPlayit' --log-path .tools\playit\daemon.log

# 2. Remote SIP server (Hindi complete pack, 46/46 prompts)
.\.tools\dotnet\dotnet.exe build -c Release -o .tools\remote-build
.\.tools\dotnet\dotnet.exe .tools\remote-build\Saarthi.Sip.dll --config appsettings.remote.json
```

The console prints `Call sip:800@edu-breakout.tun.ply.gg:55433 ...`.
The LAN server (`Start-SipDemo.cmd`, port 5060) can run at the same time;
both append to the same daily log in `logs/`.

## Tester profiles

The server accepts any account listed in `appsettings.remote.json`
(`Remote.CredentialsFile` plus optional `Remote.CredentialsFiles`, each a
git-ignored JSON file with `SIPUsername`/`SIPPassword`/`SIPDomain`):

| Profile | Username | Password stored in |
| --- | --- | --- |
| Tester 1 | `tester` | `remote.secrets.json` |
| Tester 2 | `tester2` | `remote-tester2.secrets.json` |

Both use domain `saarthi-demo` and the same tunnel server/port below.
Share each password only with its tester, over a secure channel; never
commit these files. Successful calls log `Authenticated INVITE as <username>`.

## Phone setup (Linphone, remote tester)

Same as LAN setup (`PHONE-SETUP.md` §4) except:

| Field | Value |
| --- | --- |
| Username | `tester` |
| Domain / server | `edu-breakout.tun.ply.gg` |
| SIP port | `55433` |
| Password | from the tester's credentials file (`SIPPassword`, see Tester profiles) — share securely, never commit |
| Transport / DTMF / codec | UDP / RFC 4733 / PCMU-PCMA, encryption off |

Or dial directly: `sip:800@edu-breakout.tun.ply.gg:55433`.
Unauthenticated calls are rejected with a digest challenge — that is
expected and required, because the tunnel endpoint is internet-facing.

## Verification performed (24 Dec 2026)

- `--check-audio` with `appsettings.remote.json`: 46/46 Hindi prompts ready.
- `--self-test`: PASS (177 menu/state assertions).
- Unauthenticated probe rejected, both loopback and via the Playit public
  address — proves the SIP tunnel forwards to `127.0.0.1:15060`.
- Authenticated loopback probe: media relay established, DTMF processed.
- Simulated UDP port translation passed using the standard answer lifecycle.
- Actual public tunnels: tester received 331 G.711 RTP packets (327 non-silent)
  and sent `2#*4111`; server logs confirm the fictional payment was approved.
- A subsequent tester2 call received 148 non-silent packets; server logs confirm
  card-menu navigation and replay. Both calls authenticated and disconnected.
- These probes ran from this PC through the public endpoints. A Linphone call
  from mobile data or another location is still required to verify that phone.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Call never reaches server log | Playit agent running? SIP tunnel local port `15060`? PC online? |
| `Authentication rejected … Unauthorised` for every attempt | Phone password/username mismatch with `remote.secrets.json`; realm/domain is `saarthi-demo` |
| Call connects, then drops after ~15 s, no audio | RTP tunnel missing, or `PublicRtpPort`/`PublicRtpAddress` in `appsettings.remote.json` wrong — check server log for `Remote SDP answer: <ip> m=audio <port>` |
| Digits do nothing | Linphone DTMF must be RFC 4733/RTP events |
| `Cannot resolve remote public address` at startup | DNS/hostname typo in `appsettings.remote.json` |
