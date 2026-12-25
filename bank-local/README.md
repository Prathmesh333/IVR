# Local Marathi bank IVR

## Payroll and HR first-menu demo

The HR mode uses a refined version of the first script from `ivr_audio_pack/manifest.csv`. The introduction pronounces HR as `एच आर` without punctuation between the letters. The menu and replies are synthesized by Indic Tiny TTS Marathi and cached locally. The original WAV remains untouched.

~~~powershell
./bank-local/Start-BankDemo.ps1 -Menu hr
~~~

Use the SIP address printed by the launcher in Linphone on the same Wi-Fi. The original bank demo remains available with `-Menu bank`.

| Key | Local tool |
| --- | --- |
| 1 | Attendance and leave balance |
| 2 | Overtime hours |
| 3 | Payroll salary and status |
| 4 | Report status |
| 5 | Employee details and demo basic-salary update; press 1 to confirm or 2 to cancel |
| 6 | Technical service status |
| 0 | Record a simulated support callback request |
| 9 | Repeat the original main menu |

The demo uses four fictional employees from `hr-demo-v2.sqlite3`. Profiles and monthly records are stored in separate tables. The initial records come from `hr-seed.json` and use the month when the database is first created. Existing changes survive restarts. The earlier database remains untouched.

| SIP username | Employee | Fictional IVR access code |
| --- | --- | --- |
| `hr-demo-101` | आशा पाटील | `2468` |
| `hr-demo-102` | राहुल शिंदे | `1357` |
| `hr-demo-103` | मीरा जोशी | `4826` |
| `hr-demo-104` | अमोल देशमुख | `6904` |

For local Linphone registration, use `sip:hr-demo-101@PC_LAN_IP` as the identity and `sip:PC_LAN_IP:5060` as the proxy over UDP. Replace the IP with the one printed by the launcher. SIP registration accepts the listed usernames without a SIP password. If Linphone requires a password field, its value is not verified. The username must be present in the SIP From header on the call.

After dialing extension 800, enter the corresponding four-digit IVR code on the in-call keypad. Three failed attempts end the call. The console prints tool results and the Marathi reply, but omits verification digits. The reply is passed to TTS, and the resulting 8 kHz audio is sent over SIP. Repeated text uses the cache.

These public codes are for the local demonstration only. The SIP identity is not authenticated and the attempt counter resets on a new call. Never enter a real ATM PIN or use real employee data.

The support option records a callback request locally; it does not transfer the call. The salary update changes the fictional demo record after confirmation. No real employee data or production actions are connected.

To run the Python tests

~~~powershell
& ./bank-local/.venv/Scripts/python.exe -m unittest discover -s bank-local -v
~~~

The first-menu SIP flow was checked with a local SIP/RTP probe. A physical phone call and native-speaker review remain to be checked.

Call the existing SIP server from Linphone on the same Wi-Fi. Python handles the menu decisions, fictional bank tools, SQLite data and Marathi speech synthesis. No cloud AI, GPU, LiveKit or public phone number is needed.

## Start

Install Python 3.11 and .NET 10 SDK if they are not already available. This workspace already has a local .NET SDK and the Python environment may already be prepared.

From the repository root, run these once if the Python environment is missing.

~~~powershell
py -3.11 -m venv bank-local/.venv
& ./bank-local/.venv/Scripts/python.exe -m pip install -r bank-local/requirements.txt
& ./bank-local/.venv/Scripts/python.exe bank-local/download_model.py
~~~

Then run

~~~powershell
./bank-local/Start-BankDemo.ps1
~~~

The console shows the PC's LAN IP and SIP port. If it chooses the wrong interface, run `./bank-local/Start-BankDemo.ps1 -ListenAddress 192.168.1.63` with your actual Wi-Fi IP. Alternatively double-click Start-BankDemo.cmd. Keep the console open. Ctrl+C stops the SIP server and the launcher stops its Python process.

## Connect from Android Linphone

1. Connect the phone and PC to the same Wi-Fi. Guest networks may isolate devices.
2. In Linphone's dialer enter `sip:800@PC_LAN_IP:5060`, for example `sip:800@192.168.1.63:5060`. Use the IP printed by the server.
3. If Linphone requires an account, use a local SIP identity such as `sip:101@PC_LAN_IP` and proxy `sip:PC_LAN_IP:5060` over UDP. The demo does not authenticate accounts. Direct calling may use the currently selected account.
4. Press the in-call keypad. Press 5 then 1, 2 or 3 to select a fictional account. Press 1 for balance, 2 for status, 3 for the last transaction, 4 for the account name, # to hear the menu, and 9 to end.

If Windows Firewall blocks the call, allow inbound UDP 5060 and 10000–10001 for the server on the Private profile, restricted to the local subnet. Ask the machine administrator if required. Do not forward router ports or expose this demo to the internet.

## Data and speech

- `customers.csv` seeds `bank.sqlite3` on first run. Balances are in paise. The SQLite database also contains fictional transactions. Use a SQLite viewer to inspect or edit it while stopped. CSV edits do not update an existing database.
- `server.py` contains the menu and Python functions `customer_lookup`, `get_balance`, `get_status` and `get_transactions`. Only fictional data is used.
- Indic Tiny TTS Marathi runs on CPU through ONNX Runtime. The default is the female voice. Speech is converted to 8 kHz PCM for SIP. Review pronunciation with a Marathi speaker. See TTS-ATTRIBUTION.md for license details.
- Audio is cached in `cache/` by text and voice settings. The disk cache works without Redis. An optional Redis instance can be used by starting `server.py --redis redis://127.0.0.1:6379/0` separately and running the SIP server with `--bank-api`. Keep Redis private. The cache contains spoken demo information.
- No speech recognition is used. Callers press keys and hear generated replies. The Python service binds to 127.0.0.1:8082. SIP and RTP remain on the LAN.

## Test without a phone

~~~powershell
& ./bank-local/.venv/Scripts/python.exe -m unittest discover -s bank-local
~~~

For an HTTP test, start `server.py` with the venv Python and run

~~~powershell
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:8082/step -ContentType application/json -Body '{"state":"account:101","digit":"1","caller":""}'
~~~

The result contains the Marathi reply. The SIP integration was tested with a local SIP/RTP probe. A physical Android call and native-speaker listening review still need to be performed.

## Safety and limits

This is a one-call-at-a-time LAN demonstration. SIP identities and selected accounts are unverified. Never load real customer data or use it for banking authentication. For production, use a supported telecom provider, verified sessions, authorization, TLS, monitoring, secure storage and appropriate compliance review.
