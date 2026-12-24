# Add recordings and keypad menu options

No AI is required. Record a person, use audio you are authorized to use, or
prepare recordings in an ordinary audio editor. The supplied HR audio remains
unchanged unless you intentionally replace it.

## Replace a recording

1. Stop the server with Ctrl+C.
2. Record/export a **WAV: signed PCM 16-bit, mono, 8000 Hz** in an audio editor.
   Do not rename an MP3 to WAV. Export to the specified format.
3. Identify the prompt ID in `menus.hr-mr.json`, for example `main` or
   `leaf_1_1_mark_attendance`. In PowerShell from the extracted app folder:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Import-Wav.ps1 -InputWav 'C:\Recordings\welcome.wav' -PromptId main -Replace
```

The importer checks the WAV format and extracts PCM samples into
`audio-hr-mr\main.raw`. It does not synthesize speech or resample an unsupported
file. For a new ID omit `-Replace`; an existing prompt is protected by default.
`-AudioDirectory` can select another audio folder.

4. Double-click Validate-Menu.cmd, then Start-Server.cmd. From source use
   `dotnet run -c Release -- --validate-menu` and `dotnet run -c Release`.

## Add an option to an existing menu

The JSON `Tree` maps prompt IDs to nodes. Each node contains:

- `Parent`: the node reached by pressing `*`.
- `Choices`: key-to-node mappings. Available service keys are `1` through `8`.
- `Leaf`: true for a spoken instruction, false for a menu.

`0` is reserved for simulated support, `9` and `#` replay, and `*` goes back.
Do not assign those keys to service choices. Every node needs a matching `.raw`
recording. Filenames/IDs use ASCII letters, digits, underscores, or hyphens.

For example, add key `6` to the attendance menu's existing Choices object:

```json
"6": "leaf_attendance_help"
```

Add this entry to Tree (preserving all the other entries and commas):

```json
"leaf_attendance_help": {
  "Parent": "menu_1_attendance_leave",
  "Choices": {},
  "Leaf": true
}
```

Add a label under Captions:

```json
"leaf_attendance_help": "Attendance help"
```

Import `leaf_attendance_help.wav` with PromptId `leaf_attendance_help`. Also
replace the **attendance menu recording** so it actually announces option 6.
Changing JSON does not change speech in an existing recording.

For another submenu, set Leaf to false and add Choices leading to child nodes.
Each child must name that submenu as its Parent. The validator checks targets,
reserved keys, parent consistency, cycles, unreachable nodes and missing audio.
The root is `main` with Parent `main`; retain the `support` node.

Leaf playback automatically appends `navigation.raw`. The menu recordings must
announce their own choices; they do not get the leaf navigation appended.
If changing global navigation, update both code and the related recordings.

## Create another menu pack

Copy `menus.hr-mr.json` to a new menu filename, create a separate audio folder,
and set `MenuFile`, `AudioDirectory`, and `Language` in your configuration.
Keep `AllowPartialAudio` false so missing prompts fail validation.
Set extension, ports, idle timeout and maximum call duration in appsettings.json.
Restart the server after editing. Keep SIP/RTP ports consistent with firewall
rules and tunnels. Use an even RTP port and leave the next port available for RTCP.

The bank menu file uses the older schema and is preserved separately. This guide
describes the newer HR tree schema. There is no visual menu editor yet.
JSON edits change navigation only; database actions, real support transfer,
speech recognition, and multiple simultaneous calls need further implementation.
