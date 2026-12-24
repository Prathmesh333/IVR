# Run the IVR manually

This is a keypad-controlled Marathi Payroll & HR helpdesk. It plays supplied
recordings and follows a JSON menu tree. No AI assistant, LLM, STT, TTS service,
Google account, API key, or Python installation is needed to run the phone demo.
It makes SIP internet calls, not calls through a mobile carrier's regular dialer.
Only one caller can use each running server at a time.

## Option A: portable Windows app

1. Download the Windows x64 ZIP supplied with this project. Use Windows 10/11
   on an Intel/AMD 64-bit PC. No .NET installation is needed for this package.
2. Right-click the ZIP, choose **Extract All**, and keep all extracted files
   together. Do not run the EXE from inside the ZIP.
3. Double-click **Validate-Menu.cmd**. It should report all required prompts ready.
4. Double-click **Start-Server.cmd**. Leave its console open. It prints a call
   address such as `sip:800@192.168.1.20:5060`. Use your printed address, not this example.
5. For a phone on the same Wi-Fi, double-click **Enable-Phone-Access.cmd** and
   approve Windows' administrator prompt. This opens only the configured UDP
   SIP/audio ports from your local subnet for this EXE. Run it again if you move
   the extracted folder. No router forwarding is required.
6. Follow the Linphone setup below. Press Ctrl+C in the server console to stop it.

The EXE is unsigned. Build from source if your organization does not allow
unsigned downloaded apps. Keep the PC awake and connected for the whole test.
If Wi-Fi changes, restart the server and use its newly printed address.

## Connect Linphone on the same network

Install Linphone on Android/iOS or another computer. Phone and server PC must
use the same local network; guest Wi-Fi/client isolation can block connections.
Create a third-party SIP account, not an account on Linphone's public service.

| Field | Local demo value |
| --- | --- |
| Username | `guest1` (another tester can use `guest2`) |
| Domain/server | PC IPv4 address printed by server, port `5060` |
| Password | Leave empty if allowed; otherwise `Demo1234`. Local mode ignores it. |
| Transport | UDP |
| Outbound proxy, if required | `sip:YOUR_PC_IP:5060;transport=udp` |
| Media encryption | Off for this demo |
| Audio codecs | PCMU/G.711 u-law or PCMA/G.711 A-law |
| Keypad/DTMF | RFC 4733 (also called RFC 2833 or RTP events) |

Call `sip:800@YOUR_PC_IP:5060`. The phone's regular cellular dialer will not work.
Allow Linphone microphone access; the media return path requires outgoing RTP.
Registration is a minimal compatibility acknowledgment, not a full SIP registrar.

## What testers can try

| Main key | Service |
| --- | --- |
| 1 | Attendance and leave |
| 2 | Overtime |
| 3 | Salary and payroll |
| 4 | Reports |
| 5 | Employee details |
| 6 | Technical support |
| 0 | Simulated support announcement |
| 9 or # | Repeat current recording |
| * | Previous menu |

Example: press `3`, `2`, `1` for payroll preparation instructions; `9` repeats
them, and `*` returns one level. Support plays connecting/unavailable recordings;
there is no real human transfer. HR instructions are informational: no payroll,
account, complaint, message, or database operation is performed.
Three invalid keys or two idle waits end the call. A digit interrupts playback.

## Option B: build from source

Install Git and the **.NET 10 SDK** manually. Then in PowerShell:

```powershell
git clone https://github.com/Prathmesh333/IVR.git
cd IVR\sip-demo
dotnet build -c Release
dotnet run -c Release -- --validate-menu
dotnet run -c Release
```

The first build needs internet access to restore the pinned SIPSorcery package.
Audio and menu assets must be present in the checkout. No API credentials are
required. The optional older browser demo is separate from the phone server.

For source mode, allow the printed SIP/audio ports through Windows Firewall
for the actual `dotnet.exe` used to run the app, limited to LocalSubnet. For example,
in an **Administrator PowerShell**, from `sip-demo`:

```powershell
$dotnetPath = (Get-Command dotnet).Source
New-NetFirewallRule -Name 'Saarthi-IVR-Source-LAN' -DisplayName 'Saarthi source LAN' -Direction Inbound -Action Allow -Program $dotnetPath -Protocol UDP -LocalPort 5060,10000,10001 -RemoteAddress LocalSubnet -Profile Any
```

Build a portable package yourself:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Package.ps1
```

This creates a timestamped folder, ZIP, and SHA256 checksum under `dist/`.
Share the ZIP, not just the EXE: recordings and editable config remain external.
Package creation downloads the Windows runtime if it is not already cached.

## Test from another location using Playit

The PC owner runs the server and Playit agent. Testers need only Linphone.
Do not use the private Wi-Fi IP for a tester outside that network.

1. Install Playit from its official site and connect your own agent/account.
2. Create **two custom UDP tunnels**, one port each:
   SIP to `127.0.0.1:15060`; RTP audio to `127.0.0.1:15062`.
3. Copy `appsettings.json` to `appsettings.remote.json`. Set ListenAddress to
   `127.0.0.1`, SipPort to `15060`, RtpPort to `15062`, and add a Remote object
   using **your** public tunnel endpoints:

```json
"Remote": {
  "PublicAddress": "YOUR_SIP_HOST.tun.ply.gg",
  "PublicSipPort": 12345,
  "PublicRtpAddress": "YOUR_AUDIO_HOST.tun.ply.gg",
  "PublicRtpPort": 23456,
  "CredentialsFile": "remote.secrets.json",
  "AllowAnonymousCalls": true
}
```

4. With `AllowAnonymousCalls: true`, no credential file is required. This is an
   open demonstration endpoint: anyone knowing its address can call. It supports
   one caller, has a duration limit, and provides no outbound calling.
5. Start the packaged server with:

```powershell
.\Saarthi.Sip.exe --config appsettings.remote.json
```

   Source equivalent: `dotnet run -c Release -- --config appsettings.remote.json`.
6. Keep both server and agent running. In Linphone use username `guest1`, your
   **SIP** public hostname/port, UDP, and a placeholder password if required.
   Dial `sip:800@YOUR_SIP_HOST:YOUR_SIP_PORT`. The audio endpoint is advertised
   automatically; do not put it in the SIP account's server field.

For this project's currently hosted session, the SIP endpoint is
`edu-breakout.tun.ply.gg:55433`. That endpoint only works while its owner's PC
and agent are running; it is not a permanent hosted service or a default for your PC.

To enable authentication, set AllowAnonymousCalls to false and create the
credential file with SIPUsername, SIPPassword (at least 12 characters), and
SIPDomain (authentication realm). Configure Linphone with matching credentials.
Do not commit account passwords or Playit keys. Remote authenticated Linphone
interoperability remains under investigation; anonymous calls passed automated
tunnel tests. Registration success alone does not prove a complete call works.

## Troubleshooting and cleanup

| Symptom | Check |
| --- | --- |
| Server exits immediately | Read the console error; validate JSON and audio; extract the whole ZIP. |
| Port already in use | Stop the other server using that port, or change SIP/RTP ports and matching firewall/tunnel settings. |
| Linphone timeout/408 | Check exact proxy host/port and UDP; inspect server logs to see if REGISTER/INVITE arrived. |
| Call connects but silent | PCMU/PCMA enabled, microphone permission, RTP ports/tunnel, media encryption off. |
| Keypad does nothing | Select RFC 4733/RTP DTMF. |
| Phone cannot reach LAN PC | Same network? VPN/guest Wi-Fi isolation? Correct IP? Firewall rule points to this EXE path? |
| Only one tester works | One active call is supported; hang up before the next tester calls. |
| Changed file has no effect | Restart after menu/config changes; run validation before testing. |

Logs are local JSONL files under `logs/` beside the configuration. They contain
call identifiers, addresses and keypad paths; share only relevant redacted lines.
To remove the portable firewall rule, run as administrator:
`Remove-NetFirewallRule -Name Saarthi-IVR-Portable-LAN`.
For source mode use the rule name `Saarthi-IVR-Source-LAN` instead.

Menu customization is covered in **CUSTOM-MENUS.md** (packaged beside this guide)
or [the repository guide](CUSTOM-MENUS.md).
