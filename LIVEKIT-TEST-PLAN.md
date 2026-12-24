# LiveKit locally and voice-model experiments in notebooks

This is a feasibility and test plan, not an implementation or test report. No LiveKit server, notebook, agent, or model has been installed or run.

## What we can test

Yes: self-host LiveKit on this computer first, then evaluate downloaded models separately in Kaggle or Colab. Treat media transport, model quality, and complete conversational performance as three separate tests.

The SDK is a library used by our application. We self-host the **LiveKit server**, run a **client using its SDK**, and optionally run an **agent process using LiveKit Agents**. Installing an SDK alone does not start a call server or provide speech models.

| Component | Responsibility | Needs a GPU? |
| --- | --- | --- |
| LiveKit server | Rooms and real-time media transport | No for this small test |
| Browser client | Microphone, speaker, connection controls | No |
| Token backend | Issues scoped participant access tokens | No |
| Agent process | Joins the room and coordinates conversation | Depends on models |
| STT model | Audio to text | Model-dependent |
| LLM | Optional conversational interpretation/replies | Model-dependent |
| Recorded prompts or voice-output model | Audible responses | Recordings need no GPU; models vary |
| Payment backend | Transaction state, confirmation and retry rules | No |

Self-hosting transport does not automatically make model inference local. Every configured plugin, model endpoint, downloaded component, and credential must be checked separately. LiveKit Cloud Inference is a hosted service, distinct from self-hosting the media server. See [self-hosting](https://docs.livekit.io/transport/self-hosting/) and [models](https://docs.livekit.io/agents/models/).

## Test 1: local media transport, without an LLM

Purpose: prove that the server and browser can exchange microphone audio before introducing model latency.

Requirements: Windows LiveKit server binary, browser client, backend token generation, headphones, and microphone permission. Start with a native server binary on Windows to avoid adding container networking to the initial test. Keep API secrets in the backend.

The official development command is:

```powershell
livekit-server --dev
```

Official local development settings are `ws://127.0.0.1:7880`, API key `devkey`, and secret `secret`. These are public development credentials, for an isolated local test only. The server command alone does not provide our custom browser frontend or voice agent. See [running LiveKit locally](https://docs.livekit.io/transport/self-hosting/local/).

Planned procedure:

1. Start the server on localhost.
2. Start a minimal local browser client and token backend.
3. Connect two distinct participant identities to the same test room.
4. Publish a microphone track and verify the other participant receives it.
5. Check mute, unmute, disconnect, and reconnect.
6. Verify room/participant events and inspect connection errors.

Use headphones and avoid routing a participant's output back into its own microphone. Two browser tabs prove a basic connection; two separate devices later provide a stronger network test. Do not confuse a successful WebSocket connection with working media.

Pass condition: participants connect, an actual audio track is received, and mute/reconnect behavior is understood. Human listening is needed to assess intelligibility; track counters alone cannot prove sound quality.

For a second device, replace localhost with a reachable LAN address, configure binding/firewalls, and serve the microphone client in a suitable secure context. Do not expose the development server and its default credentials publicly.

## Test 2: local scripted IVR over LiveKit

Purpose: prove the original transaction workflow before adding a conversational LLM.

```text
Browser microphone → local LiveKit server → local IVR participant
                                           ↓
                                    STT → yes/no rules
                                           ↓
                                    payment backend
Browser speaker ← local LiveKit server ← your recorded prompt
```

Start with keypad decisions and your recordings; add STT next. A browser's 1/2 buttons should send validated application events. They are not automatically telephone DTMF tones. A future SIP/telephone integration needs its own input mapping.

An agent can be a custom room participant with deterministic logic; it does not have to be an LLM agent. Confirm the chosen framework path supports prerecorded audio and the intended input handling before implementation.

Pass condition: 1/yes verifies the exact payment, 2/no blocks it, unclear input remains unresolved, and an allowed retry is processed once. The existing [IVR proposal](README.md) defines expiry and duplicate handling.

## Test 3: downloaded-model experiments in Kaggle or Colab

Yes, these notebooks can be used to download permitted model weights, load them onto available CPU/GPU resources, and test inference interactively. Check each model's license, gated-access requirements, runtime support, and memory requirements before selecting it.

| Experiment | Input | What to measure |
| --- | --- | --- |
| STT | Your uploaded short speech recordings | Transcript accuracy, yes/no confusion, silence handling, processing time |
| LLM | Fixed IVR conversations as text | Appropriate response, structured decision quality, first-token delay, total generation time |
| Voice output, if separately requested | Fixed prompt text | Intelligibility, initial delay, generation speed |
| Combined turn | One recording through the selected stages | Total turn time, failures and memory use |

Start with STT and text-only LLM tests. Use your existing recorded prompts for the IVR's output. No generated audio is required to test its core behavior.

Notebook structure to prepare later:

1. Report actual GPU, available memory, Python, CUDA, and library versions.
2. Install compatible dependencies with pinned versions after a successful setup.
3. Download one selected model; record its repository/revision and license.
4. Load and warm up the model.
5. Run a small repeatable test set.
6. Save results separately from temporary runtime storage.
7. Unload models between experiments if memory is insufficient.

Use a set including “yes,” “no,” negations, unrelated sentences, background noise, and silence. Include the intended accents/languages. Evaluate false confirmations explicitly; overall transcription accuracy can hide this failure.

Measure model loading separately from warm inference. For STT, report processing time divided by recording duration; below 1 means faster than real time for that sample, but does not prove streaming support or acceptable turn latency. For an LLM, measure time to first token as well as completion time. Loading all stages simultaneously may exceed notebook GPU memory even when each works alone.

Local microphone APIs in a remote notebook access the remote machine, not your laptop's microphone. Begin with uploaded recordings. Live microphone capture requires browser-side capture and transport; it is an additional integration.

Kaggle provides GPU notebook environments subject to quotas and session constraints; check the account's actual allocation rather than assuming a particular GPU. Model downloads require enabled internet access or prepared input assets. See [Kaggle notebooks](https://www.kaggle.com/docs/notebooks) and [GPU usage](https://www.kaggle.com/docs/efficient-gpu-usage).

Colab resources and hardware are not guaranteed. Its policies restrict unrelated hosting and, on free managed runtimes without a positive compute-unit balance, primarily bypassing the notebook UI and distributed workers. Use it for interactive notebook evaluation; do not base the planned live demo on a background service or tunnel workaround. Paid access does not remove every restriction. See the [Colab FAQ](https://research.google.com/colaboratory/faq.html).

Neither platform has been tested from this workspace, and no notebook GPU allocation is assumed.

## Why not host the whole LiveKit stack inside a notebook?

LiveKit needs signaling **and** WebRTC media connectivity. An ordinary HTTP URL or HTTP tunnel does not by itself provide the required media paths. Hosting a reachable media server involves network addresses, UDP/TCP connectivity, and potentially TURN. The [official firewall reference](https://docs.livekit.io/transport/self-hosting/ports-firewall/) documents these separately.

Notebook runtimes also stop, restart, and vary in available resources. They are useful model laboratories, but should not be assumed to provide a stable publicly reachable media server.

A remote agent can, in principle, initiate an outbound connection to a reachable LiveKit server. However, `127.0.0.1` in Kaggle/Colab refers to that notebook machine, not this Windows PC. A notebook worker cannot reach our localhost server just by reusing its URL. Any such integration needs permitted worker execution, real media connectivity, credentials, and session-lifetime planning. It is not the initial recommended test.

For a reliable remote live demonstration, use either managed LiveKit transport or a properly networked self-hosted server, with model/agent compute on a suitable VM. Select and size that VM after measuring the models. Notebook benchmark success does not prove end-to-end voice quality.

## Adding an LLM later

An optional conversational pipeline is audio → STT → LLM → voice output, with turn detection and interruption handling. We can evaluate whether it offers enough benefit over the fixed yes/no IVR to justify extra latency and complexity.

The LLM must not independently approve a payment. It may propose an interpretation or invoke a constrained action, but the backend validates transaction identity, explicit confirmation, expiry, state and one-time retry rules. Ambiguous or conflicting answers remain unresolved.

For repeatable banking-style prompts, prerecorded audio remains a suitable output choice even if an LLM is used elsewhere.

## Recommended sequence

1. **Local LiveKit transport smoke test:** no models, no payment integration.
2. **Local scripted IVR:** recordings, keypad, then local STT.
3. **Notebook model benchmarks:** STT and optional LLM, using the same fixed examples.
4. **Select deployment:** keep lightweight inference local or use a suitable remote GPU VM.
5. **Integrated voice-agent test:** measure complete audio turn latency, interruptions, silence, reconnects, and payment decisions.

This order distinguishes a model problem from a microphone, networking, or payment-state problem. It adds no real telephone calling until the browser-based flow is proven.
