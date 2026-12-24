# Local transaction-verification IVR — design proposal

Status: local browser keypad demos and a separate phone-accessible SIP demo are implemented. Hindi Sound recordings have been recovered and installed: 17 browser MP3s and 46 SIP prompts. See [DEMO-GUIDE.md](DEMO-GUIDE.md), [SIMPLE-DIALER.md](SIMPLE-DIALER.md), and [phone setup](sip-demo/PHONE-SETUP.md). Physical-phone connectivity still needs the administrator firewall step and a phone test. No STT, LLM or LiveKit transport is installed. The sections below preserve the earlier transaction-verification design proposal; they are not a description of every feature in the current demos.

Related: [LiveKit local testing and Kaggle/Colab model experiments](LIVEKIT-TEST-PLAN.md).

## 1. What we are building

A small demo of the verification experience you sometimes encounter after a suspicious transaction:

1. You attempt a simulated payment.
2. A demo rule flags it for verification and leaves it on hold.
3. An incoming-call screen appears in the browser.
4. You answer and hear a recording asking whether you initiated the payment.
5. You press **1** or say **yes** to confirm, or press **2** or say **no** to reject.
6. Confirmation allows you to retry that specific payment. The simulated retry succeeds if its remaining checks pass.
7. Rejection blocks that payment. Silence, unclear speech, and an unanswered call never approve it.

Everything in the first version runs on one computer. There is no real bank, money movement, mobile phone call, or payment gateway.

The recommended first version uses **recorded prompts + keypad input + optional offline speech recognition + fixed rules**. It needs no LLM, chatbot, paid AI API, or generated voice.

## 2. What “without AI” means here

| Capability | How it works | Model required? |
| --- | --- | --- |
| Ask the question | Play your own recorded audio file | No |
| Accept 1 or 2 | Read a button/key event in the browser | No |
| Accept spoken yes or no | Convert microphone audio to text locally | Yes: an STT model |
| Decide what happens next | Explicit rules and a state machine | No |
| Identify the speaker by their voice | Outside this demo's scope | Not implemented |

STT means speech-to-text. It is technically machine learning, but it does not require a conversational AI service. If you want **zero machine learning**, use keypad-only input. If you want speech input without cloud services, use a local STT model.

Recognizing “yes” answers **what was said**, not **who said it**. Voice recognition in this proposal is not voice identity verification.

## 3. Recommended architecture

```mermaid
flowchart LR
    UI[Browser: payment and call screen] --> API[Local Python backend]
    API --> DB[(SQLite: payments and call state)]
    UI --> Audio[Your recorded prompts]
    UI -->|Microphone audio| API
    API --> STT[Local Vosk model]
    STT --> Rules[Yes / no / unclear rules]
    Rules --> DB
    API -->|Updated state| UI
```

The browser displays the demo, plays recordings, collects microphone audio, and offers keypad buttons. The backend owns all payment and verification decisions. SQLite keeps the state and event history so a page refresh does not create a second payment or lose a completed decision.

The browser sends audio only to the local backend. The backend passes it to a model stored on disk; it does not call a cloud transcription endpoint.

## 4. What we need

| Item | Purpose | Required for first demo? |
| --- | --- | --- |
| Laptop or desktop | Runs the app and local server | Yes |
| Modern browser | Payment UI, simulated call, audio playback | Yes |
| Supported Python release, preferably 3.11 or 3.12 for the initial compatibility check | Runs the backend and STT integration | Yes |
| FastAPI and Uvicorn | Local HTTP API and server | Proposed dependencies |
| SQLite | Local persistence, available through Python | Yes |
| Microphone and browser permission | Capture spoken responses | Only for speech |
| Speakers or headphones | Hear your recordings; headphones reduce microphone feedback | Only for audible prompts |
| Vosk Python package | Offline transcription | Only for speech |
| A downloaded Vosk model for your language | Speech model weights | Only for speech |
| Your recorded WAV prompts | Spoken instructions and outcomes | For audible prompts |
| Internet during initial setup | Download packages and a model | Setup only |
| Phone number, SIM, Twilio account, or PBX | Actual telephone connectivity | No |

Vosk supports offline recognition and multiple languages. Start with a small English model, then evaluate an Indian English or other language model if it fits the intended speaker better. Model size, vocabulary support, and accuracy vary; test the chosen model with the actual microphone and speakers. See the [Vosk project](https://alphacephei.com/vosk/) and [model catalog](https://alphacephei.com/vosk/models).

The current workspace machine has Python 3.13 installed. Before implementation, check whether the selected Vosk package and its dependencies work with that interpreter; use an isolated compatible Python environment if needed. No environment has been created yet.

No GPU is planned for this small demo. Actual recognition latency should be measured on the target computer rather than promised in advance.

## 5. Detailed user flow

### A. Attempt a payment

The screen shows a fictional merchant, an amount, and a “Pay” button. Use a fixed example, such as a payment of 2,500 demo units to Demo Store.

For a predictable presentation, a “Require verification” demo setting flags the payment. This is a simulated fraud rule, not a fraud-detection model. The result is “Payment on hold — verification required.”

Only a verification hold should lead to this call flow. An unrelated failure, such as insufficient funds or a network problem, should not become approved just because the user says yes.

### B. Receive the simulated call

The browser opens a call panel with Answer and Decline controls. No phone actually rings over the telephone network. The user clicks Answer, which also provides the user interaction browsers normally need before audible playback.

If the call is declined or not answered, the payment stays unapproved. A new call can be requested after the previous attempt ends, subject to a small demo attempt limit.

### C. Play the verification prompt

The app plays your recorded question and displays its text. The keypad remains available. In the first version, microphone listening starts only after prompt playback ends and the user activates the microphone control. This prevents the recording from answering its own question through the speakers.

If a recording is missing or playback fails, show a clear message and retain the written question and keypad controls. Do not silently generate replacement speech.

### D. Collect an answer

The user can press 1/2, click the matching buttons, or activate a short microphone recording and say yes/no. For the first speech version, use a visible “Record answer” control with automatic stop after a short limit rather than continuous listening.

The backend converts the audio into text and classifies it using a narrow, explicit phrase list. The UI displays what it heard so recognition errors are visible.

### E. Confirm or reject

Yes marks only the current payment as verified and eligible for one retry. No marks it as blocked. Unclear input triggers a repeat prompt and then a keypad fallback after the attempt limit.

### F. Retry the payment

After confirmation, the user clicks “Retry payment.” The backend rechecks the payment's state, expiry, and other simulated conditions, consumes its verification permission once, and marks the payment approved only when the retry succeeds.

This proposal uses a **manual retry** because it matches the requested experience and makes the transition visible. An automatic retry could be added later as an explicit alternative, with the same duplicate-payment protection.

## 6. State and retry rules

Keep payment state separate from call state. A completed call is not automatically an approved payment.

| Payment state | Meaning | Allowed next step |
| --- | --- | --- |
| CREATED | Demo payment exists | Attempt payment |
| VERIFICATION_REQUIRED | Payment was flagged and held | Start a verification call |
| VERIFIED | User confirmed this exact payment | Retry before verification expires |
| APPROVED | Simulated retry succeeded | Terminal; no second processing |
| BLOCKED | User rejected the payment | Terminal for this payment |
| EXPIRED | Verification window ended | Create a new payment attempt |
| FAILED | Another simulated payment check failed | Show failure; do not claim approval |

Call states: RINGING, CONNECTED, AWAITING_INPUT, CONFIRMED, REJECTED, UNRESOLVED, DECLINED, NO_ANSWER, and ENDED. Store the outcome separately when ending a call.

Proposed configurable demo defaults:

- Ring for up to 20 seconds.
- Wait up to 10 seconds for a response after a prompt.
- Limit each microphone recording to 5 seconds.
- Allow up to 2 unclear or silent responses per call, then end unresolved.
- Allow up to 2 call attempts per payment.
- Expire the verification window 5 minutes after the initial hold; a confirmation does not extend it.
- Accept only the first valid decision for an active call. Ignore duplicate or late responses.
- Bind verification to one payment ID, amount, merchant, and call session. Changing payment details requires new verification.
- Make retry processing atomic and idempotent: repeated clicks return the existing result, not a second simulated charge.
- End or invalidate any open call when its payment expires.

These are demo design choices, not banking standards.

## 7. Speech recognition and answer matching

The audio path is: microphone → browser capture → mono PCM audio → local backend → Vosk → transcript → fixed answer matcher.

Use an explicit audio format contract, for example 16 kHz, mono, signed 16-bit PCM. Browser microphone capture may use a different sample rate, so implementation must convert it correctly. Do not send a compressed browser recording to an API expecting raw PCM. Actual telephone audio later may use different rates/codecs and will need its own conversion.

Proposed answer policy:

| Input | Result |
| --- | --- |
| Keypad 1 | Confirm |
| Keypad 2 | Reject |
| Exact normalized phrase “yes” or “yes i did” | Confirm |
| Exact normalized phrase “no” or “not me” | Reject |
| “yes no”, “maybe”, “i don't know”, or an unlisted phrase | Unclear; repeat/fallback |
| Silence or empty transcript | No input; repeat/fallback |
| STT unavailable, microphone denied, or audio capture failure | Explain the problem; offer keypad |

Normalize case, punctuation, and repeated spaces. Avoid loose substring checks: a sentence containing the word “yes” is not necessarily consent. Do not approve an arbitrary sentence based on a single recognized word. Do not force every sound into yes/no by restricting recognition so aggressively that unrelated speech loses its uncertainty.

If the selected recognizer exposes useful confidence information, evaluate it against sample recordings before selecting a threshold. An empty or ambiguous transcript remains unresolved regardless of a confidence score. The demo cannot guarantee perfect recognition.

If keypad and speech overlap, let the backend atomically accept the first valid response and stop the other input path. Never allow a late STT result to overwrite a rejection or a completed decision.

## 8. Your own voice scripts

Yes—you can record every prompt yourself. The application only needs to play your files; it does not need voice cloning or text-to-speech.

| Proposed filename | Suggested script |
| --- | --- |
| verify.wav | “This is a transaction verification demo. Did you attempt the payment shown on your screen? Press 1 or say yes if you did. Press 2 or say no if you did not.” |
| confirmed.wav | “Thank you. You confirmed this payment. Please retry it on the payment screen.” |
| rejected.wav | “This payment has been blocked in the demo.” |
| repeat.wav | “We could not understand your response. Press 1 for yes, or press 2 for no.” |
| unresolved.wav | “We could not verify this payment. It remains on hold.” |
| expired.wav | “This verification request has expired. Please start a new payment.” |

Record in a quiet room, keep volume consistent, and use uncompressed WAV files for predictable local playback. Show the same wording as captions. These filenames describe future assets; none have been created.

For the first version, display the changing amount and merchant on screen and keep the recording generic. If you later want spoken amounts, record a fixed full prompt for each demonstration scenario or design a library of recorded number fragments. Do not imply that a static recording can automatically speak any amount.

## 9. Proposed screens

1. **Payment panel:** fictional merchant, amount, transaction ID, Pay/Retry button, and current payment status.
2. **Call panel:** incoming/connected state, Answer/Decline, prompt captions, microphone recording status, and 1/2 buttons.
3. **Event timeline:** payment held → call answered → response received → verified/rejected → retry outcome.
4. **Demo controls:** reset sample data, require verification, and optionally simulate a second failure after verification.

Use clearly visible labels for “simulated call” and “demo payment.” Do not ask for actual bank credentials, card details, PINs, or OTPs.

## 10. Proposed backend and storage

The API below is a design sketch, not an implemented or finalized contract.

| Operation | Responsibility |
| --- | --- |
| Create/attempt payment | Validate fictional payment details and apply the demo hold rule |
| Start/answer/end call | Manage a call session belonging to one held payment |
| Submit keypad response | Accept only 1 or 2 in the correct state |
| Submit speech audio | Enforce duration/size/format limits, transcribe, and process the result |
| Retry payment | Validate and consume verification once; return a stable result on duplicates |
| Read payment/session | Restore the UI after refresh and show event history |
| Reset demo | Explicitly clear local demo data and stop active sessions |

Store a payment ID, merchant, amount in integer minor units, payment state, verification expiry, and retry result. Store a separate call ID, linked payment ID, call state/outcome, input-attempt count, and timestamps. Events should reference their payment and call IDs.

Keep raw microphone audio in memory only for transcription and discard it afterwards by default. Store only the answer classification and minimal diagnostics needed for the demo. Display a transcript temporarily; persistent transcripts or recordings should be an explicit later debugging option.

For the local demo, bind the server to localhost. The backend must validate transitions rather than trusting a browser-supplied “verified” flag. Use a per-session token and same-origin request checks for state-changing requests. No bank integration is included.

## 11. Local simulation versus real calls

| Option | What rings? | Runs without internet after setup? | Additional requirements |
| --- | --- | --- | --- |
| Browser simulation — recommended first | A call panel on the computer | Yes | Local app, optional microphone/model, recordings |
| Local SIP/PBX demo | A registered softphone on the computer or LAN | Yes, for local extensions | Asterisk, typically Linux/VM, softphone, SIP configuration, audio/STT bridge |
| Call a real mobile number | A telephone over the public network | No, for a typical cloud provider setup | Telephony provider or appropriate PSTN gateway/trunk, number/account, connectivity and usage charges |

Asterisk can handle local SIP phone scenarios; its official getting-started material assumes Linux/Unix and demonstrates a SIP softphone. On this Windows machine, a Linux VM is a possible later deployment choice. See [Beginning Asterisk](https://docs.asterisk.org/Getting-Started/Beginning-Asterisk/) and its [softphone example](https://docs.asterisk.org/Getting-Started/Hello-World/).

For a cloud route, Twilio supports collecting keypad input and speech during calls through its Gather feature. Provider-managed speech recognition is a different deployment from our offline Vosk design. Keeping STT local during a real call requires an explicit audio transport/streaming integration and local recognition pipeline. See [Twilio Gather](https://www.twilio.com/docs/voice/twiml/gather).

Provider-driven real calls also need a reachable webhook endpoint and provider authentication checks. Call completion alone must not be treated as a positive answer. See [Twilio voice webhooks](https://www.twilio.com/docs/usage/webhooks/voice-webhooks).

No fixed telephony price is assumed. Check number rental, destination call rates, speech charges, and account/trial restrictions when selecting a provider. The local browser design has no per-call provider fee.

## 12. Implementation phases, when requested

### Phase 1 — keypad workflow

Build the local payment screen, simulated call, state machine, SQLite persistence, text captions, and 1/2 input. Verify approval-on-retry, rejection, expiry, and duplicate handling. This proves the business flow without speech dependencies.

### Phase 2 — recorded prompts

Add your recordings, Answer-triggered playback, replay controls, captions, and missing-audio fallback. Start listening after the prompt ends.

### Phase 3 — offline speech

Create a compatible Python environment, install Vosk, download a selected model, implement microphone capture/conversion, and add conservative phrase matching with keypad fallback. Test real microphone input locally.

### Phase 4 — optional actual calls

Choose either a local Asterisk/softphone setup or a telephony provider. Add a call adapter while retaining the same payment state rules. Test call disconnects, duplicate callbacks, late responses, and network failures.

Each phase should be usable before adding the next. A separate browser keypad prototype is now available; consult DEMO-GUIDE.md for its implemented scope.

## 13. Acceptance checklist for the future demo

- Confirm with 1 → payment becomes verified → retry approves it once.
- Confirm with a clearly recognized yes → same behavior.
- Reject with 2 or a recognized no → payment is blocked; retry cannot approve it.
- Saying an unsupported phrase, staying silent, or exceeding attempts never approves the payment.
- Decline/no answer/disconnect leaves the payment unapproved.
- Missing model or denied microphone permission leaves keypad input usable.
- Missing recording leaves captions and keypad input usable.
- Changing amount or merchant cannot reuse an old confirmation.
- Expired calls and late speech results cannot change payment state.
- Repeated clicks and simultaneous inputs cannot create duplicate approvals.
- A verified payment can still fail an unrelated simulated payment check.
- Refresh restores the recorded state; a backend restart ends any interrupted live call safely while retaining the payment record.
- After dependencies/model are installed, disconnecting the internet does not break local keypad, recordings, or STT.
- Audio is not retained on disk by default.

## 14. Decisions before implementation

Recommended defaults are a browser simulation, Python backend, plain HTML/CSS/JavaScript frontend, SQLite, manual retry, English yes/no recognition with Vosk, and your own recorded prompts. Keypad input is always available.

The choices still open are the spoken language/accent, whether speech is needed in the first usable version, which recordings you want to supply, and whether a later version must ring a real mobile number. These do not block this design document.

The demo demonstrates transaction-specific confirmation. It is not a production banking authentication system: a spoken yes and a phone answer do not establish account ownership. A real payment integration would need the payment provider's supported authorization and retry flow, verified user identity, and its own operational requirements.
