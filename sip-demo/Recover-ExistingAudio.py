"""Extract only existing Sound recordings; never generates speech or other audio."""
from pathlib import Path
import array
import json
import math
import shutil
import subprocess

ROOT = Path(__file__).resolve().parent
ORIGINALS = ROOT.parent / 'audio-originals'
WEB = ROOT.parent / 'web' / 'audio'
OUTPUT = ROOT / 'audio'
for directory in (WEB, OUTPUT, ROOT / 'recordings'):
    directory.mkdir(parents=True, exist_ok=True)

BATCHES = [
    'music-144s-a9ccb81a73ca.wav',
    'music-144s-997bc0131563.wav',
    'music-144s-120b27053a25.wav',
    'music-144s-7d5578316d10.wav',
]
MENU_A = [('main',0,40),('accounts',42,60),('balance',62,80),('cards',82,100),('payments',102,120),('loans',122,140)]
MENU_B = [('deposits',0,18),('digital',20,38),('complaints',40,58),('branches',60,78),('info',80,88),('request',90,98),('confirm',100,108),('success',110,118),('invalid',120,127),('timeout',129,136),('goodbye',138,145)]

def convert(source, start, end, destination, raw=False):
    # Negative stop_periods resumes after pauses, rather than truncating a prompt
    # at its first long pause. Keep a short pause between existing spoken phrases.
    filters = 'silenceremove=start_periods=1:start_duration=0.02:start_threshold=-48dB:stop_periods=-1:stop_duration=0.8:stop_threshold=-48dB:stop_silence=0.3,apad=pad_dur=0.15'
    command = ['ffmpeg','-hide_banner','-loglevel','error','-y','-ss',str(start),'-t',str(end-start),'-i',str(source),'-vn','-ac','1','-ar','8000' if raw else '24000','-af',filters]
    command += ['-f','s16le'] if raw else ['-codec:a','libmp3lame','-q:a','3']
    subprocess.run(command + [str(destination)], check=True, capture_output=True)

for name, windows in [('music-142s-e6ec479d0a1e.wav', MENU_A), ('music-147s-3483ff52c077.wav', MENU_B)]:
    source = ORIGINALS / name
    for prompt_id, start, end in windows:
        convert(source,start,end,WEB / f'{prompt_id}.mp3')
        if prompt_id in {m[0] for m in MENU_A + MENU_B[:4]}:
            convert(source,start,end,OUTPUT / f'{prompt_id}.raw',raw=True)

plan = json.loads((ROOT / 'audio-plan.json').read_text(encoding='utf-8-sig'))
for batch, filename in zip(plan, BATCHES, strict=True):
    source = ORIGINALS / filename
    saved = ROOT / 'recordings' / f"{batch['name']}.wav"
    if not saved.exists():
        shutil.copy2(source,saved)
    for clip in batch['clips']:
        convert(source,clip['start'],clip['end'],OUTPUT / f"{clip['id']}.raw",raw=True)

metrics = []
for path in sorted(OUTPUT.glob('*.raw')):
    pcm = array.array('h',path.read_bytes())
    peak = max(abs(x) for x in pcm) / 32768 if pcm else 0
    rms = math.sqrt(sum(x*x for x in pcm)/len(pcm))/32768 if pcm else 0
    metrics.append({'id':path.stem,'seconds':round(len(pcm)/8000,3),'peak':round(peak,5),'rms':round(rms,5)})
    if len(pcm)<1600 or rms<0.0001:
        raise RuntimeError(f'Empty or near-silent prompt: {path.name}')
(ROOT / 'audio-validation.json').write_text(json.dumps({'method':'Decoded PCM duration/level checks; not a pronunciation assessment','prompts':metrics},ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Prepared {len(metrics)} non-silent SIP prompts and {len(MENU_A)+len(MENU_B)} browser MP3 files from the original recordings.')
