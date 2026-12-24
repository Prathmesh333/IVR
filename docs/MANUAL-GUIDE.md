# Manual setup: same-network IVR

Run the server on a Windows PC and call it through Linphone on the same Wi-Fi
or local network. No AI assistant, model download, API key or external calling
service is required. The starter contains **no voice recordings**.

## Portable Windows package

1. Download the latest Windows x64 ZIP from this repository's Releases page.
2. On Windows 10/11 with an Intel/AMD 64-bit PC, right-click the ZIP and choose
   **Extract All**. Keep the extracted files together. No .NET installation is needed.
3. Follow CUSTOM-MENUS.md: copy packs/starter to packs/custom/my-pack, edit its
   menu and add your own recordings.
4. Open PowerShell in the extracted app folder and validate:

```powershell
.\Saarthi.Sip.exe --pack packs/custom/my-pack --validate-menu
.\Saarthi.Sip.exe --pack packs/custom/my-pack --check-audio
```

Menu validation checks structure and lists missing audio. Audio checking requires
every recording. An empty starter is intentional.

5. Start the server:

```powershell
.\Start-Server.cmd --pack packs/custom/my-pack
```

Alternatively set PackDirectory in appsettings.json and double-click
Start-Server.cmd. The console prints a local call address such as
`sip:800@192.168.1.20:5060`. Use your printed address.

6. Double-click **Enable-Phone-Access.cmd** and approve the Windows administrator
   prompt. It allows the configured UDP ports from the local subnet for this EXE.
   Repeat after moving the folder or changing ports.
7. Leave the console open, connect Linphone below, and press Ctrl+C to stop.

The EXE is unsigned; build from source if your organization disallows unsigned
apps. Keep the PC awake. Restart the server if its Wi-Fi address changes.

## Linphone on another local device

Phone and PC must share a network. Guest Wi-Fi isolation may prevent local
devices from reaching each other. Create a third-party SIP account in Linphone.

| Field | Value |
| --- | --- |
| Username | Any local tester name, for example guest1 |
| Domain/server | PC IPv4 address printed by the server |
| SIP port | 5060 unless changed in appsettings.json |
| Password | Empty if allowed; otherwise any placeholder. Local registration ignores it. |
| Transport | UDP |
| Proxy if required | sip:YOUR_PC_IP:5060;transport=udp |
| Media encryption | Off for this demo |
| Audio codecs | PCMU/G.711 u-law or PCMA/G.711 A-law |
| Keypad/DTMF | RFC 4733, also called RFC 2833 or RTP events |

Dial `sip:800@YOUR_PC_IP:5060`. Allow microphone access. Use Linphone's keypad
during the call. The phone's cellular dialer is not used. Only one caller is
supported; other testers should wait. Registration is a minimal compatibility
acknowledgment, not an account service. There are no external login credentials.

Starter navigation: # repeat, * back, 0 home, 9 end. Example service choice: 1.
Pack authors can change these mappings. Recordings must announce the actual keys.

## Build from source

Install Git and the .NET 10 SDK manually. Then:

```powershell
git clone https://github.com/Prathmesh333/IVR.git
cd IVR\sip-demo
dotnet build -c Release
dotnet run -c Release -- --self-test
dotnet run -c Release -- --validate-menu
```

The initial build needs internet for NuGet packages. It does not call an AI
provider. Create your pack, then:

```powershell
dotnet run -c Release -- --pack packs/custom/my-pack --check-audio
dotnet run -c Release -- --pack packs/custom/my-pack
```

For source mode, allow the actual dotnet.exe through Windows Firewall, limited
to the local subnet. Run in an **Administrator PowerShell**:

```powershell
$dotnetPath = (Get-Command dotnet).Source
New-NetFirewallRule -Name 'Local-IVR-Source-LAN' -DisplayName 'Local IVR source' -Direction Inbound -Action Allow -Program $dotnetPath -Protocol UDP -LocalPort 5060,10000,10001 -RemoteAddress LocalSubnet -Profile Any
```

If needed, select the Wi-Fi interface using `--ip YOUR_PC_IP`. Keep the RTP port
even and its following port free for RTCP.

Build a portable package:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Package.ps1
```

The timestamped ZIP and checksum appear under dist/. Only the neutral starter
JSON/template is included. Custom packs and recordings are never copied into
the EXE distribution. Share the ZIP and let each host add their own pack.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Missing recordings at startup | Import the IDs listed by --check-audio. |
| Menu validates but calls will not start | --validate-menu checks structure; --check-audio requires files. |
| Timeout/408 | Same Wi-Fi, printed PC address/port, UDP and firewall rule. |
| Silent call | PCMU/PCMA, microphone access, encryption off, RTP ports allowed. |
| Keys do nothing | RFC 4733/RTP events and matching menu choices. |
| Wrong interface | Restart with --ip YOUR_WIFI_IP. |
| Busy | End the current call before the next tester calls. |
| Port in use | Stop the earlier server or change ports and firewall rules together. |

Logs under logs/ contain addresses and keypad paths; redact them before sharing.
To remove portable firewall access, run as administrator:
`Remove-NetFirewallRule -Name Saarthi-IVR-Portable-LAN`.
For source mode use Local-IVR-Source-LAN instead.
