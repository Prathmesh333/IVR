# Saarthi IVR — local keypad phone demo

Run a Marathi Payroll & HR helpdesk on a Windows PC and call it with Linphone.
It uses recorded audio, SIP/RTP, and fixed keypad rules. No AI agent, speech
model, API key, cloud voice service, or subscription is required at runtime.

## Start here

- [Manual installation and phone setup](docs/MANUAL-GUIDE.md): portable Windows
  app, source installation, LAN, remote Playit testing, and troubleshooting.
- [Add recordings and menu options](docs/CUSTOM-MENUS.md): edit the menu JSON,
  import WAV recordings, validate and restart.
- [Windows downloads](https://github.com/Prathmesh333/IVR/releases): release ZIPs
  when published. Extract the whole ZIP and double-click Start-Server.cmd.
- [Build workflow](https://github.com/Prathmesh333/IVR/actions/workflows/windows-package.yml):
  maintainers can run a portable build; completed runs provide a ZIP artifact.

For source users, install the .NET 10 SDK and Git, then:

```powershell
git clone https://github.com/Prathmesh333/IVR.git
cd IVR\sip-demo
dotnet run -c Release -- --validate-menu
dotnet run -c Release
```

The console prints your local SIP address. A phone on the same Wi-Fi uses
Linphone with UDP, PCMU/PCMA audio and RFC 4733 keypad events. Follow the manual
guide for firewall access. For remote testers the PC owner must run two UDP
Playit tunnels, one for SIP and one for RTP. No public tunnel is needed for LAN.

## Current features

- Six HR service branches with nested salary/payroll and report menus.
- Supplied Marathi recordings; keypad interrupts playback.
- 9 or # repeats, * goes back, 0 plays simulated support announcements.
- Editable menu JSON and WAV importer; menu and audio validation.
- One active call per server; configurable timeouts; local call-path logs.
- Windows x64 portable packaging with runtime included.

This is an informational demo. It does not execute payroll/banking operations,
transfer to real agents, dial mobile numbers, or provide speech recognition.
Remote anonymous mode is open to anyone with its public endpoint while running.
Authenticated remote Linphone interoperability is still being investigated.

## Project files

| Path | Purpose |
| --- | --- |
| sip-demo/ | C# phone server, configuration, recordings and menu engine |
| sip-demo/menus.hr-mr.json | Active HR keypad tree |
| sip-demo/audio-hr-mr/ | Supplied recordings converted to raw PCM for SIP |
| sip-demo/Build-Package.ps1 | Reproducible Windows portable ZIP build |
| docs/ | Manual installation, menu editing and original design proposal |
| web/ | Earlier bank browser demos, retained separately |

The uploaded HR pack identifies its language as Marathi and its voice as
mr-IN-AarohiNeural. Existing recordings are bundled; no generation runs during
installation or calls. Account secrets, machine-specific remote settings,
Playit keys, logs and generated build packages are excluded from Git.

The earlier bank concept and optional model experiments remain documented in
[the original proposal](docs/DESIGN-PROPOSAL.md), [browser demo guide](DEMO-GUIDE.md),
and [LiveKit test plan](LIVEKIT-TEST-PLAN.md).
