# Local IVR demo

A modular keypad-controlled SIP demo for a PC and phones on the **same Wi-Fi
or local network**. Users supply their own menu tree and recorded audio.
No AI service, model, API key, hosted calling service or public tunnel is needed.
The app binds to a local IPv4 address and accepts SIP from that subnet.
One caller at a time is supported.

## Start here

- [Local Marathi HR demo](bank-local/README.md) — optional Python tools, fictional employee records, keypad verification and local Indic TTS.
- [HR integration architecture](bank-local/ARCHITECTURE.md) — current LAN setup and proposed telecom integration.

- [Manual installation and Linphone setup](docs/MANUAL-GUIDE.md)
- [Create your own audio/menu pack](docs/CUSTOM-MENUS.md)
- [Windows portable downloads](https://github.com/Prathmesh333/IVR/releases)
- [Build a portable ZIP](sip-demo/Build-Package.ps1)

The Windows package includes an EXE, configuration, an **empty starter pack**,
a WAV importer and validation tools. It contains **no recordings or custom
voice packs**. Add your own recordings before starting calls. No .NET installation
is needed for the portable package.

## How it works

```mermaid
flowchart LR
    Phone[Linphone on same Wi-Fi] -->|SIP and keypad events| PC[Local IVR server]
    Pack[Your selected menu and audio pack] --> PC
    PC -->|Recorded audio over RTP| Phone
```

A pack contains pack.json, menu.json and an audio folder. Select one without
changing server code:

```powershell
.\Saarthi.Sip.exe --pack packs/custom/my-pack
```

The server prints a local address such as `sip:800@192.168.1.20:5060`.
Use the address printed on your own PC.

## Source installation

Install Git and the .NET 10 SDK manually:

```powershell
git clone https://github.com/Prathmesh333/IVR.git
cd IVR\sip-demo
dotnet run -c Release -- --validate-menu
```

Copy packs/starter to packs/custom/my-pack, edit the menu and import your
recordings using the pack guide. Then:

```powershell
dotnet run -c Release -- --pack packs/custom/my-pack --check-audio
dotnet run -c Release -- --pack packs/custom/my-pack
```

## Capabilities

- Nested menu choices and configurable repeat, back, home and end keys.
- Recordings in any language chosen by the pack author.
- WAV importer and structural/audio validation.
- Local-subnet SIP, RTP audio and RFC 4733 keypad input.
- Configurable call duration and idle limits; local call-path logs.
- Windows x64 portable builds and a local-subnet firewall helper.

There is no built-in speech generation, speech recognition, public hosting,
real support transfer, outbound telephone dialing or business integration.
The empty starter validates its structure but needs recordings before calls
can play. The server does not substitute another voice.

| Path | Purpose |
| --- | --- |
| sip-demo/packs/starter/ | Neutral template with an empty audio folder |
| sip-demo/packs/custom/ | User-created packs; ignored by Git |
| sip-demo/appsettings.json | Local server settings and default pack selection |
| sip-demo/Import-Wav.ps1 | Import a user's WAV into a selected pack |
| docs/ | Manual setup and customization guides |
