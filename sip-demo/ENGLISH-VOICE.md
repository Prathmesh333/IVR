# English voice pack

The replacement scripts are in [ENGLISH-PROMPTS.md](ENGLISH-PROMPTS.md), with machine-readable text in `scripts.en.json`.

Current status: all 46 scripts are written and matched to the SIP flow. Thirteen standalone English WAVs have been generated. Gemini reports a daily free-tier quota of ten requests for the selected TTS model, so generation is paused. At the user's request, the live SIP server now uses the partial English pack in preview mode. No more API calls are scheduled. When generation resumes, completed files are skipped.

## Testing the partial English pack now

Call `sip:800@192.168.1.33:5060` from Linphone with the same account settings. The welcome, main menu, all nine service menus, shared navigation, invalid-option message, and timeout reminder are available in English.

Use 1–9 to listen to a service menu, # to repeat, * to go back, and 0 for the main menu. Detailed responses are not available yet. Selecting one plays the existing English invalid-option message and keeps the current service menu selected. It does not create a request, block a card, or verify/process a payment. Missing choices do not count toward the invalid-key hangup limit. On final timeout, the call ends without the unavailable goodbye recording.

The current configuration uses `AudioDirectory: audio-en`, `Language: English preview`, and `AllowPartialAudio: true`. The Hindi pack remains intact in `audio`. No Hindi fallback is used. After adding recordings, restart the server so readiness is checked again. Confirmation workflows become available only when their complete set of recordings exists. Set `AllowPartialAudio` to false once all 46 prompts are installed to restore strict completeness checking.

## Production method

Each of the 46 prompts is generated as a separate complete WAV using the explicitly requested Gemini API. The selected model is `gemini-3.8-flash-tts`, with the same `Kore` voice for every prompt. Delivery instructions ask for clear, calm English, a natural Indian accent, and short pauses between keypad options.

No long recording is split at estimated timestamps. `Prepare-EnglishAudio.py` converts full WAV files to 8 kHz mono PCM16 for the SIP media library and normalizes loudness. It stages output under `audio-en`, retaining the original WAVs in `recordings-en`. The existing Hindi `audio` folder is preserved.

## Runtime

`appsettings.json` selects `AudioDirectory` and `Language`. The English pack is enabled by setting these to `audio-en` and `English`, then restarting the SIP process. The extension, network address, transport, and keypad rules stay the same. Never enable a partially generated voice pack.

Speech generation happens once during preparation. Live calls play local files; they do not contact Gemini and require no API key or conversational AI agent.

## Credential handling

The PowerShell generator receives the API key through a nonterminal stdin pipe and sends it in an HTTPS header. It does not put the credential into request URLs, source files, configuration files, or generation logs. Error output includes status codes rather than full response bodies or headers.

If preparing additional missing recordings later, a shell session with `GEMINI_API_KEY` already set can invoke:

```powershell
$env:GEMINI_API_KEY | powershell -NoProfile -File .\Gemini-Speech.ps1 -Mode GenerateAll
python .\Prepare-EnglishAudio.py
```

Completed WAVs are skipped rather than regenerated. Confirmed quota rejections are paced with a bounded wait. Other failures stop the batch and retain completed files. Review changed scripts before intentionally replacing a recording.

## Voice and flow checks

- Script IDs must match all 46 required SIP prompt IDs.
- Generated WAVs must decode successfully.
- Conversion must retain full duration, apart from a short added silent tail.
- PCM output must have meaningful non-silent levels.
- Existing menu tests cover yes/no decisions and single-use retries.
- A local SIP/RTP probe checks audio delivery and keypad events.
- Phone listening remains the final check for pronunciation, pacing, and volume. Automated decoding and RTP counters cannot establish those qualities.

## Demo paths

- `2 → 1`: hear the sample balance.
- `3 → 1 → 1`: block the demo card.
- `4 → 1 → 1 → 1`: confirm and retry the held payment.
- `4 → 1 → 2`: reject the held payment.
- `#`: repeat; `*`: back; `0`: main menu.

The bank, account data, requests and financial outcomes are fictional.
