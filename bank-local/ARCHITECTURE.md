# Marathi HR IVR architecture

## Current local demo

```mermaid
flowchart TD
    Phone[Linphone on same Wi-Fi] <-->|SIP, RTP and DTMF| SIP[C# SIPSorcery server]
    SIP <-->|Loopback HTTP| API[Python IVR controller]
    API --> Verify[Demo access-code check]
    API --> Tools[HR tools]
    Tools --> DB[(Fictional SQLite records)]
    API --> Cache[Local audio cache]
    Cache -->|Cache miss| TTS[Indic Marathi TTS on CPU]
    TTS --> Cache
    Cache --> API
```

The SIP From username selects a fictional employee through `identities.json`. The caller enters the matching four-digit demo code before selecting an HR option. Python returns Marathi text to the local TTS pipeline, which generates cached 8 kHz audio for SIP playback.

The server accepts local-subnet UDP SIP and RTP, with one active call at a time. SIP passwords are not verified. The public demo codes and per-call attempt limit are unsuitable for real employee information.

## Proposed managed telecom integration

```mermaid
flowchart TD
    Phone[Caller on mobile network] --> Number[Indian business number]
    Number --> Provider[Telecom provider IVR]
    Provider -->|HTTPS webhook or API integration| Adapter[Python provider adapter]
    Adapter --> Sessions[(Private session store)]
    Adapter --> HR[Existing HR API]
    HR --> DB[(Existing database)]
    Adapter --> TTS[Local Marathi TTS and audio cache]
    Adapter -->|Provider-specific response| Provider
    Provider -->|Audio and keypad interaction| Phone
```

Exotel is one provider to evaluate. Its [incoming call flows](https://developer.exotel.com/docs/voice-v1/api-reference/incoming-call) and [Passthru applet](https://developer.exotel.com/docs/app-bazaar/passthru-applet-guide/) support provider-managed routing and HTTP integration. Confirm dynamic audio playback and authentication requirements for the selected product before implementation. A Passthru response alone does not automatically speak arbitrary JSON.

Alternatively, a [SIP trunk](https://developer.exotel.com/docs/sip-trunking/quickstart) can connect a number to a compatible production SIP gateway. The gateway handles media and calls the Python tools. The current LAN-only UDP server requires changes or a gateway to support the provider's transport, network and concurrency requirements.

## Integration work

1. Obtain an approved Indian number and confirm provider pricing, KYC, routing and concurrent-call limits.
2. Choose managed IVR webhooks or SIP trunking. Implement the provider-specific adapter; the local `/step` and `/audio` endpoints are not provider contracts.
3. Map provider call IDs to expiring, independent sessions. Verify provider requests using the supported security mechanism.
4. Replace demo identity and code checks with an approved verification flow. Enforce authorization for each HR API operation.
5. Connect the HR tools to the existing application. Keep salary changes behind explicit confirmation and idempotent writes.
6. Confirm secure audio delivery, test telephone-quality Marathi playback and verify keypad events.
7. Add monitoring, timeouts, duplicate-callback handling and support fallback. Test concurrent calls before launch.

The provider integration is proposed and has not been deployed or verified with a real Indian telephone number.
