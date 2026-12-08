"""New local Turkish lines for the physical adventure; synthetic voices, no runtime network."""
import argparse,asyncio,hashlib,json,pathlib,re,subprocess,wave,random,math,struct
import edge_tts,imageio_ffmpeg
root=pathlib.Path(__file__).resolve().parents[2];out=root/'Assets/YanYana/Audio/Physical';source=root/'ArtDirection/YanYana/Audio/Physical'
out.mkdir(parents=True,exist_ok=True);source.mkdir(parents=True,exist_ok=True)
lines=set()
parser=argparse.ArgumentParser();parser.add_argument('--source',action='append');args=parser.parse_args()
paths=[root/path for path in args.source] if args.source else (root/'Assets/YanYana/Editor').glob('*.cs')
for path in paths:
 if path.stem in ('YanYanaFlowAuthor','YanYanaWorldAuthor','YanYanaInteractionAuthor','YanYanaConsequencesAuthor'):continue
 for line in re.findall(r'"([^"\r\n]+)"',path.read_text(encoding='utf-8-sig')):
  line=line.replace(r'\n','\n')
  if re.match(r'^(Ada|Efe|Derya|Emre|Yusuf|İdil|Bora|Komşu|Radyo|Eren|Ece|Zeynep|Deniz|Gül|Mina|Görevli): ',line) and len(line)<220:lines.add(line)
manifest_path = source / 'manifest.json'
previous = json.loads(manifest_path.read_text(encoding='utf-8-sig')) if manifest_path.exists() else []
previous_by_line = {entry['line']: entry for entry in previous}
manifest = [entry for entry in previous if entry['line'] not in lines] if args.source else []
limit=asyncio.Semaphore(3)

def convert_to_wav(source_file, destination):
    temporary = destination.with_suffix('.pending.wav')
    subprocess.run([
        imageio_ffmpeg.get_ffmpeg_exe(), '-y', '-loglevel', 'error',
        '-i', str(source_file), '-ar', '24000', '-ac', '1', str(temporary),
    ], check=True)
    temporary.replace(destination)

async def one(line):
 existing=previous_by_line.get(line)
 # Baked scene graphs and mouth curves refer to the clip key across script revisions.
 key=existing['key'] if existing else 'physical_'+hashlib.sha256(line.encode()).hexdigest()[:12]
 speaker,spoken=line.split(':',1);voice='tr-TR-AhmetNeural' if speaker in ('Emre','Yusuf','Bora','Eren','Deniz','Görevli') else 'tr-TR-EmelNeural'
 target=out/(key+'.wav');mp3=source/(key+'.mp3')
 async with limit:
  if existing and (target.exists() or existing.get('performers')):
   if not target.exists() and mp3.exists():
    convert_to_wav(mp3, target)
   if not target.exists():
    print('Missing authored voice clip:', key, flush=True)
   manifest.append(dict(existing, ready=target.exists()))
   return
  if not target.exists():
   for attempt in range(3):
    try:
     await edge_tts.Communicate(spoken.strip(),voice,rate='-5%',pitch='+10Hz' if speaker=='Efe' else '+4Hz' if speaker=='Ada' else '+0Hz').save(str(mp3))
     convert_to_wav(mp3, target)
     break
    except Exception as e:
     if attempt==2:print('VOICE FAILURE',key,str(e)[:100],flush=True)
     else:await asyncio.sleep(2)
  manifest.append(dict(key=key,line=line,voice=voice,synthetic=True,ready=target.exists()))
async def run():
 await asyncio.gather(*(one(line) for line in sorted(lines)))
 manifest_path.write_text(json.dumps(sorted(manifest,key=lambda entry:entry['key']),ensure_ascii=False,indent=2),encoding='utf-8')
 print('PHYSICAL VOICES',sum(x['ready'] for x in manifest),'/',len(manifest),flush=True)
asyncio.run(run())
if args.source:raise SystemExit(0)
random.seed(909)
with wave.open(str(out/'radio_static.wav'),'wb') as wav:
 wav.setnchannels(1);wav.setsampwidth(2);wav.setframerate(24000)
 wav.writeframes(b''.join(struct.pack('<h',round(3000*random.uniform(-1,1)*(0.65+.35*math.sin(i/24000*82)))) for i in range(48000)))
