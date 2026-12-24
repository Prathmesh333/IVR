# Separate simple dialer

Run `python server.py` and open http://localhost:8765/dialer.html.

The original page at http://localhost:8765/ is preserved unchanged.

This version shows only the bank name, a call button, a 12-key dial pad, the call status, and an end-call button. The Hindi transcript is collapsed beneath the keypad. It reuses the existing deterministic IVR menu/state module and expected audio paths, without changing the original UI files.

Press Call, then 1–9 for the main menu and 1–3 for submenu options. `#` repeats, `*` goes back, `0` opens the main menu, and Escape ends the call. A new call resets the fictional banking state. This is an immediate local connection simulation, not a real phone call; no number is dialed.

Hindi audio files are now installed. The transcript remains available as a fallback and to show detailed results. For the held payment flow, select 4 → 1 → 1, open the transcript and click Retry demo payment. For an actual phone SIP app rather than the browser simulation, see `sip-demo/PHONE-SETUP.md`.

The previous feedback/presentation page is still available at the original URL. No LiveKit, STT, LLM or telephone integration was added.
