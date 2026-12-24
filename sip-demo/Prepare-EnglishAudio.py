"""Validate and convert complete Gemini English WAVs to a staged SIP voice pack."""
from pathlib import Path
import array
import argparse
import json
import math
import subprocess
import wave

root=Path(__file__).resolve().parent
parser=argparse.ArgumentParser()
parser.add_argument('--partial',action='store_true',help='Validate and stage available recordings only; never activates them')
args=parser.parse_args()
scripts=json.loads((root/'scripts.en.json').read_text(encoding='utf-8'))
source=root/'recordings-en'
destination=root/'audio-en'
destination.mkdir(exist_ok=True)
missing=[k for k in scripts if not (source/f'{k}.wav').is_file()]
if missing and not args.partial:
    raise SystemExit('English generation incomplete: '+', '.join(missing))
report=[]
for key,words in scripts.items():
    wav=source/f'{key}.wav'
    if not wav.is_file():
        continue
    # Convert the full standalone file. No timed splitting or interior silence cuts.
    command=['ffmpeg','-hide_banner','-loglevel','error','-y','-i',str(wav),'-vn','-ac','1','-ar','8000','-af','loudnorm=I=-19:TP=-2:LRA=7,apad=pad_dur=0.15','-f','s16le',str(destination/f'{key}.raw')]
    subprocess.run(command,check=True,capture_output=True)
    pcm=array.array('h',(destination/f'{key}.raw').read_bytes())
    seconds=len(pcm)/8000
    rms=math.sqrt(sum(v*v for v in pcm)/len(pcm))/32768
    peak=max(abs(v) for v in pcm)/32768
    with wave.open(str(wav),'rb') as f:
        input_seconds=f.getnframes()/f.getframerate()
    if seconds<0.5 or rms<0.001 or abs(seconds-input_seconds)>0.3:
        raise SystemExit('Invalid converted audio: '+key)
    report.append({'id':key,'seconds':round(seconds,3),'words':len(words.split()),'rms':round(rms,5),'peak':round(peak,5)})
(root/'audio-validation.en.json').write_text(json.dumps({'complete':not missing,'missing':missing,'provider':'Gemini','model':'gemini-3.8-flash-tts','voice':'Kore','language':'English','format':'8000 Hz mono signed PCM16 little endian','prompts':report},indent=2),encoding='utf-8')
print(f'Validated and staged {len(report)} English prompts; existing Hindi pack unchanged.')
