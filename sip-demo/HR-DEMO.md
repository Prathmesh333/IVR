# Marathi Payroll & HR phone demo

The active LAN and remote SIP configurations use `menus.hr-mr.json` and
`audio-hr-mr/`, imported from the user-supplied `../ivr_audio_pack.zip`.
The pack identifies its voice as mr-IN-AarohiNeural. Existing recordings were
reused; no new voice was generated. All 53 WAVs are PCM16 mono at 8 kHz.
WAV headers were removed for the SIP raw PCM player; original files remain.

Call `sip:800@edu-breakout.tun.ply.gg:55433` remotely, or
`sip:800@192.168.1.33:5060` on the local network.
Remote authentication remains disabled as requested.

| Key at main menu | Service |
| --- | --- |
| 1 | Attendance and leave |
| 2 | Overtime |
| 3 | Salary and payroll |
| 4 | Reports |
| 5 | Employee details |
| 6 | Technical support |
| 0 | Simulated support announcement |
| 9 or # | Replay current recording |
| * | Previous menu |

Salary slip (3,1), payroll generation (3,2), and spillover reports (4,1)
have nested menus. Leaf instructions append the supplied navigation recording.
Support plays connecting and unavailable recordings; no actual transfer occurs.
Press * to return from support. Invalid keys preserve the current replay target;
three invalid keys or two idle waits end the call using the supplied goodbye.

Bank recordings and `menus.json` remain available. Restore the saved
`appsettings.bank-backup.json` / `appsettings.remote.bank-backup.json` settings
and restart the relevant service to return to the bank flow. Browser demos
retain their original bank interface.

Validation: build has zero warnings/errors; 460 bank and HR assertions pass.
Public tunnel probe received 425 audio packets (350 non-silent), with logged
nested payroll navigation, replay, back, and invalid-input handling.
