# Saarthi IVR — phone setup on Windows

**Current live mode: English voice preview.** Thirteen English recordings are enabled: the welcome, nine service menus, navigation, invalid selection, and timeout. Missing detailed actions stay in their submenu and play the English unavailable-option message. Payment/card actions are disabled until their full English recordings are supplied. The Hindi pack is preserved. See [English voice status](ENGLISH-VOICE.md). Connection settings below are unchanged; Hindi/full-flow test paths apply only when the complete voice pack is selected.

This separate C# application answers a SIP call from a phone on your local Wi-Fi. It uses SIPSorcery, prerecorded Hindi prompts, and keypad rules. No Asterisk, WSL, LiveKit, telephone number, cloud account, LLM, microphone permission on the PC, or paid activation is needed.

## Current readiness

- .NET 10 SDK installed privately in `sip-demo/.tools/dotnet`; system PATH was not changed.
- Builds with SIPSorcery 10.0.24.
- 111 automated menu/state assertions pass.
- A real local SIP client answered and sent keypad events through the full payment confirmation/retry path; received silent G.711 RTP packets in explicit transport-diagnostic mode.
- All six original Sound WAVs and their matching continuation files have been recovered. All **46/46 non-silent Hindi PCM prompts** are installed. Browser MP3 prompts are installed too.
- A SIP call to the PC's Wi-Fi address received **453 G.711 RTP packets, 416 non-silent**, and sent `2#*4111`; the server log confirms payment approval. The probe's LAN interface selection was fixed so it no longer advertises an unusable `0.0.0.0` media address.
- Audio files passed decoding/duration/level checks. Pronunciation and subjective quality have not been checked by listening; please assess these on your phone.
- Phone-to-PC connectivity has **not** yet been verified with a physical phone.
- The user-approved administrator setup has enabled `Saarthi-SIP-Demo-LAN` for the private .NET executable, local-subnet UDP 5060 and 10000–10001.

The server can now answer with Hindi audio. The firewall step was completed through a user-approved administrator prompt. Test from your phone using the account settings below.

## 1. Prepare recordings

**Already completed:** the supplied recordings are installed. You can skip to step 2. `audio-validation.json` contains metrics for every prompt. `Recover-ExistingAudio.py` reproduces the exports from the six saved original Sound WAVs; it generates no speech.

The server needs 46 raw PCM prompts. `menus.json` is a snapshot of the browser demo's nine menu sections. `scripts.hi.json` contains 36 exact phone-specific Hindi scripts (including outcomes and navigation); `audio-plan.json` records the planned four 144-second recording batches and their clip boundaries.

When the existing generated recordings have been saved successfully, put the four batch WAVs in `recordings` as `sip-prompts-1.wav` through `sip-prompts-4.wav`. The original bank menu recordings belong in `../web/audio`, or in `recordings` using their menu IDs (`main`, `accounts`, `balance`, `cards`, `payments`, `loans`, `deposits`, `digital`, `complaints`, `branches`). WAV or MP3 is accepted for those ten files.

Run from this folder:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Prepare-Audio.ps1
.\.tools\dotnet\dotnet.exe bin\Release\net10.0\Saarthi.Sip.dll --check-audio
```

The conversion script uses existing audio only: 8 kHz, mono, signed 16-bit little-endian PCM without a WAV header. Inspect extracted prompts for timing and pronunciation before presenting. A successful file check proves presence, not speech quality. You can also supply your own recordings with these IDs and convert them to the same format.

## 2. Allow local phone access

**Already completed on this PC:** the named firewall rule has been verified enabled. The instructions below are for a fresh installation or if the rule is removed later.

On your trusted demonstration Wi-Fi, double-click **Enable-Phone-Access.cmd** and accept the Windows administrator prompt. The script writes `phone-access-status.json` after confirming the rule. This approval is needed because Windows does not allow this session to modify firewall rules.

Alternatively, open **PowerShell as Administrator**, then run:

```powershell
Set-Location -LiteralPath 'D:\Job\IVR- Phone Call System Demo\sip-demo'
powershell -NoProfile -ExecutionPolicy Bypass -File .\Enable-LanAccess.ps1
```

This adds a named inbound firewall rule for the private .NET program, UDP 5060 and UDP 10000–10001, scoped to `LocalSubnet`. It does not change your Wi-Fi network profile or configure router forwarding. Remove it later with:

```powershell
Remove-NetFirewallRule -Name Saarthi-SIP-Demo-LAN
```

## 3. Start the server

Double-click `Start-SipDemo.cmd`, or run:

```powershell
.\Start-SipDemo.ps1
```

The console prints the exact address to call. The Wi-Fi address found during setup was **192.168.1.33**; DHCP can change it. With multiple adapters, specify the correct one:

```powershell
.\Start-SipDemo.ps1 -ListenAddress 192.168.1.33
```

Keep the console open. Ctrl+C stops the server. The application listens on that interface, accepts only loopback/the same IPv4 subnet, answers extension **800**, and handles **one call at a time**. A second call receives Busy.

## 4. Configure your phone

Connect the phone to the same Wi-Fi as the PC. Avoid a guest network that isolates devices. Install Linphone and choose a **third-party SIP account**.

USB debugging is not required. Keep the initial test on Wi-Fi. USB tethering is a separate network configuration that would need interface/IP selection and testing, not an automatic replacement for this setup.

| Field | Value |
| --- | --- |
| Display name | Demo Phone |
| Username | 1001 |
| Domain / server | 192.168.1.33 (use the console's current address) |
| SIP port | 5060 |
| Transport | UDP |
| Password | Blank if allowed; a local placeholder if the UI requires it |
| DTMF | RFC 4733 / RFC 2833 / RTP telephone events |
| Audio codec | PCMU / PCMA (G.711) |
| Encryption | Off for this isolated LAN demo |

This is a deliberately minimal LAN endpoint: it acknowledges SIP registration but does **not** implement password authentication, a full registrar, outbound calls, or a phone directory. The password field is not checked. Do not use real credentials or expose it to the internet. It is suitable for a trusted local test, not shared/public deployment.

You may also use a SIP client with registration disabled and dial the full URI directly. If an app forces TLS or refuses unencrypted local SIP, select a client/account configuration that supports ordinary UDP SIP.

Dial:

```text
sip:800@192.168.1.33:5060
```

If the app uses the account's domain automatically, dialing `800` may suffice. Open the in-call keypad after the call connects.

## 5. Try these paths

| Keys | What happens |
| --- | --- |
| 1 → 1 | Hear savings-account information |
| 2 → 1 | Hear the fictional balance |
| 3 → 1 → 1 | Confirm blocking the sample card |
| 3 → 1 → 2 | Cancel blocking the sample card |
| 4 → 1 → 1 → 1 | Confirm the sample payment, then retry it once |
| 4 → 1 → 2 | Reject and block the sample payment |
| # | Repeat the current prompt |
| * | Back to the service menu; from a service menu, back to main |
| 0 | Main menu |

Sections 5–9 cover loans, deposits, digital banking, complaints, and branch assistance. Each section has three choices. Digits interrupt the current prompt. Silence triggers one reminder, then goodbye; three invalid selections end the call. Calls end after ten minutes maximum. New calls reset fictional payment/card/request state. No actual account, charge, callback, or complaint is created.

Call paths are logged locally under `logs/`. Request reference numbers appear in the console; they are not dynamically spoken. There is no live human transfer.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Server reports missing audio | Complete the recordings/export and run Prepare-Audio.ps1 |
| Port already in use | Stop the other SIP app/server or change SipPort in appsettings.json |
| Phone registration fails | Correct Wi-Fi IP, UDP transport, firewall rule, no guest isolation/VPN |
| Call connects but is silent | Audio readiness, RTP ports 10000–10001, PCMU/PCMA support, correct LAN interface |
| Digits do nothing | Use RFC 4733/2833 DTMF, not in-band-only tones |
| “Not found” | Dial extension 800 at the printed address |
| Busy | End the other call; only one caller is supported |

Do not open router ports. Plain SIP/UDP and RTP here are local test protocols, without TLS/SRTP encryption or caller authentication.

## Developer verification

```powershell
.\.tools\dotnet\dotnet.exe build -c Release
.\.tools\dotnet\dotnet.exe bin\Release\net10.0\Saarthi.Sip.dll --self-test
```

For a **silent network diagnostic only**, start a separate console with:

```powershell
.\.tools\dotnet\dotnet.exe bin\Release\net10.0\Saarthi.Sip.dll --transport-only --ip 127.0.0.1
```

Then test from another console:

```powershell
.\.tools\dotnet\dotnet.exe bin\Release\net10.0\Saarthi.Sip.dll --probe --allow-silence --digits '2#*4111'
```

The diagnostic sends zero-valued PCM to verify signaling, RTP transport, and keypad routing. It does not prove Hindi playback or phone-to-PC connectivity. Normal mode never silently substitutes diagnostic audio for a missing recording.

## Remote demonstration (phone outside the LAN)

For a tester on mobile data or another network, see [REMOTE-DEMO.md](REMOTE-DEMO.md):
the same server runs in authenticated loopback mode behind a Playit UDP
tunnel (`sip:800@edu-breakout.tun.ply.gg:55433`, tester account). Signalling
and authentication through the tunnel are verified; the RTP tunnel still
needs to be created in the Playit dashboard (local `127.0.0.1:15062`).

## Dependency information

SIPSorcery has no paid activation requirement, but its current license contains additional geographic/use restrictions. See [the dependency's license](https://github.com/sipsorcery-org/sipsorcery/blob/master/LICENSE.md). The pinned package includes its license in the local NuGet cache. This demo does not enable the library's music, noise, or synthesized test-tone sources.
