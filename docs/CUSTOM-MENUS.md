# Create your own menu/audio pack

Packs are independent folders. No recordings or business-specific flow is
bundled. You choose the spoken content and keypad choices. Use your own recordings
or audio you are authorized to use. No AI is required.

## Copy the starter

From the app folder:

```powershell
New-Item -ItemType Directory -Path packs/custom -Force
Copy-Item packs/starter packs/custom/my-pack -Recurse
```

Each pack contains:

```text
my-pack/
  pack.json
  menu.json
  audio/
    (your imported recordings)
```

pack.json selects the name and relative paths:

```json
{ "Name": "My local IVR", "MenuFile": "menu.json", "AudioDirectory": "audio" }
```

Manifest paths must stay inside the pack folder. Select a pack with
`--pack packs/custom/my-pack`, or change PackDirectory in appsettings.json.
packs/custom is ignored by Git. Custom packs are excluded from portable builds.

## Record and import prompts

Export recordings from an ordinary audio editor as **WAV signed PCM 16-bit,
mono, 8000 Hz**. Renaming an MP3 to WAV does not convert it. The importer extracts
PCM samples; it does not generate speech or convert incompatible formats.

The starter needs five recordings whose content you decide:

| Prompt ID | Purpose |
| --- | --- |
| main | Welcome and available choices/navigation |
| option_one | Your example option's information |
| invalid | Invalid-key message |
| timeout | No-input message |
| goodbye | Closing message |

Example import:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Import-Wav.ps1 -PackDirectory packs/custom/my-pack -InputWav 'C:\Recordings\main.wav' -PromptId main
```

Repeat for the other IDs using their WAVs. Add -Replace only to intentionally
replace an existing prompt. The importer writes <PromptId>.raw in the selected
pack's audio folder. Raw files must contain samples without WAV headers.
There is no fallback recording, voice, tone or music.

## Edit menu.json

```json
{
  "Start": "main",
  "Navigation": { "#": "repeat", "*": "back", "0": "home", "9": "end" },
  "Common": { "Invalid": "invalid", "Timeout": "timeout", "Goodbye": "goodbye" },
  "Nodes": {
    "main": {
      "Label": "Main menu", "Prompt": "main", "Parent": "main",
      "Choices": { "1": "option_one" }
    },
    "option_one": {
      "Label": "Option one", "Prompt": "option_one", "Parent": "main",
      "Choices": {}
    }
  }
}
```

Add an option by mapping an unused key in Choices to a new node ID, adding the
node, and importing the recording named by its Prompt. For nested menus, give
the new node its own Choices. Empty Choices plays an instruction. Parent is the
destination for back. The Start node must be its own parent.

Navigation mappings are configurable. Supported actions: repeat, back, home,
end. Remaining 0-9, * or # keys can be service choices. A global navigation key
cannot also be a choice. Node/prompt IDs use ASCII letters, digits, underscores
or hyphens. Multiple nodes may reuse a Prompt.

Replace the parent menu's recording when changing its choices so spoken content
matches JSON. The server does not turn labels or menu JSON into speech.

For an optional navigation message after selected recordings, set
Common.Navigation to its prompt ID and AppendNavigation to true on those nodes.
Supply that recording yourself. It is not appended to errors or goodbye.

## Validate and run

```powershell
.\Saarthi.Sip.exe --pack packs/custom/my-pack --validate-menu
.\Saarthi.Sip.exe --pack packs/custom/my-pack --check-audio
.\Start-Server.cmd --pack packs/custom/my-pack
```

Source equivalent: `dotnet run -c Release -- --pack packs/custom/my-pack`.
Validation checks targets, parents, cycles, unreachable nodes, reserved keys and
safe IDs. Audio checking requires all referenced recordings. Three invalid keys
or two idle waits end the call using your Goodbye recording. Keys interrupt
playback. Restart after changing packs or settings.

There is no visual menu editor or automatic business action. Real data APIs,
speech recognition, human transfers and simultaneous callers are outside this demo.
