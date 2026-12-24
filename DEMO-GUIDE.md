# Saarthi Demo Bank: local Hindi keypad IVR

## Run

Double-click `Start-Demo.cmd`, then open **http://localhost:8765**.

Or run from this folder:

```powershell
python server.py
```

Python's standard library is sufficient. No packages, API keys, GPU, microphone permission or internet are needed. Stop the server with Ctrl+C. If the port is busy, run `python server.py --port 8766` and open that port instead.

## Hindi audio

The original Sound recordings have now been recovered using Windows HTTPS with normal TLS certificate validation. The earlier Python transfer failure was a certificate-validation problem. Seventeen browser MP3 prompts and all 46 SIP PCM prompts are installed. No replacement speech provider or browser speech synthesis is used. Pronunciation and perceived voice quality still need a listening check by the presenter.

Local playback paths are `web/audio/<prompt>.mp3`. Prompt IDs and complete Hindi captions are in `web/ivr.mjs`: main, accounts, balance, cards, payments, loans, deposits, digital, complaints, branches, info, request, confirm, success, invalid, timeout, goodbye. The six original source WAVs and matching continuation files remain outside the web server's public directory. For calls from a physical phone's SIP app, follow [PHONE-SETUP.md](sip-demo/PHONE-SETUP.md).

## Presentation scenario

You are calling fictional Saarthi Demo Bank. An opening Hindi menu offers nine services, each with three options:

| Key | Main service | Submenu: 1 / 2 / 3 |
| --- | --- | --- |
| 1 | Open an account | Savings / current / opening request |
| 2 | Balance & statement | Balance / recent transactions / statement request |
| 3 | Cards | Block lost card / new card request / limits |
| 4 | Payments | Verify held payment / transfer status / payment complaint |
| 5 | Loans | Personal / home / callback request |
| 6 | Deposits | Fixed / recurring / callback request |
| 7 | Digital banking | Mobile / UPI / internet help |
| 8 | Complaints | New / status / escalation callback |
| 9 | Branch & support | Hours / facilities / representative request |

`#` replays the current prompt; `*` goes back; `0` returns to the main menu. Use the on-screen keypad, click a menu card, or type a key. Requests receive fictional references. Information is prewritten, not real bank data. Account openings, transfers, callbacks and complaints do not contact anybody or create real bank records.

## A short walkthrough for feedback

1. Start the call and explore `1 → 1`: savings account information.
2. Use `#` to repeat and `*` to return. Press `0` for the main menu.
3. Try `3 → 1 → 2`: cancel a card block. Then `* → 1 → 1`: confirm the demo card block.
4. Try `0 → 4 → 1 → 1`: verify the held ₹2,500 demo payment. Click **Retry demo payment**. It approves once only.
5. Call again to reset. Try `4 → 1 → 2`: reject the payment; it stays blocked.
6. End the call. Give a 1–5 ease-of-use rating and comment, save feedback, then export the JSON file.

Feedback stays in this browser's local storage until exported or cleared; it is not automatically sent to a server. Export combines saved responses with their demo session paths and outcomes. Do not enter personal or sensitive information. Data saved in another browser/profile or another localhost port is separate.

## Behavior and limitations

- This is a local call **simulation**, not a telephone call and not a LiveKit transport test. The previous LiveKit test plan remains available separately.
- Runtime decisions are fixed rules: no AI agent, STT or LLM. Sound was used only to attempt preparation of static voice assets.
- A new call resets fictional card/payment/request state. Reloading the page also resets the active call. Saved feedback persists in the browser.
- Confirming a payment enables a manual retry; it does not immediately approve the payment. Repeated retries cannot approve the same sample twice.
- Three invalid choices end the call. Two unanswered prompts end it without approval. Input waiting lasts 20 seconds after playback or after a missing-audio error. A deliberately paused prompt pauses the input timer.
- The display timer stops when the call ends. A real call, user identity check, live representative, recording upload and real financial services are outside this prototype.
- Share the folder or a ZIP with someone who has Python to run it on their computer. The server binds to localhost; other computers cannot reach it directly. No public hosting has been configured.

## Files

- `server.py`: local static web server.
- `web/index.html`, `style.css`: responsive Hindi/English demo interface.
- `web/ivr.mjs`: menu data and deterministic state machine.
- `web/app.mjs`: keypad, playback, session view and feedback.
- `tests/ivr.test.mjs`: state-machine checks.

Run validation with `node --test tests/ivr.test.mjs`. Node is needed for these development checks, not to run the demo.

## Next feedback questions

Are nine options too many? Are the Hindi captions understandable? Is replay easy to find? Should 0 mean main menu or a representative? Are the confirmation and rejection choices unambiguous? Once audio is supplied, evaluate Hindi pronunciation, pacing and number clarity separately.
- **Phone testing:** the separate SIP server supports a SIP app over the same Wi-Fi. It is separate from these browser simulations.
