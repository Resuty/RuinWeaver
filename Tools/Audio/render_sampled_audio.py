"""Render both rune Foley banks in D minor for the supplied Combo Ricochet master."""
import argparse, functools, subprocess, urllib.request, wave, zipfile
from pathlib import Path
import numpy as np

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("cache",type=Path,help="Local source download cache")
parser.add_argument("--output",type=Path,default=Path(__file__).resolve().parents[2]/"Assets/Runecaster/Production/Audio")
args=parser.parse_args()
src=args.cache; out=args.output
src.mkdir(parents=True,exist_ok=True)
oga='https://opengameart.org/sites/default/files/'
files={'rpg_sound_pack.zip':oga+'rpg_sound_pack.zip','swishes.zip':oga+'swishes.zip','glass_breaking.wav':oga+'glass_breaking.wav','debris.zip':oga+'sfx_breaking_and_falling.zip'}
vsco='https://raw.githubusercontent.com/sgossner/VSCO-2-CE/440300901dfe9275fd84e0b7763af1f8443ae62e/Percussion/'
for pitch in ('G4','C5','G5','C6'):
    files['Glock'+pitch+'.wav']=vsco+'Glock/glock_medium_'+pitch+'.wav'
for pitch in ('G2','B2','F3','C4','G4','F5','C6'):
    files['Marimba'+pitch+'.wav']=vsco+'Marimba/Marimba_hit_Outrigger_'+pitch+'_loud_01.wav'
for name,url in files.items():
    file=src/name
    if not file.is_file():
        tmp=file.with_suffix(file.suffix+'.part')
        urllib.request.urlretrieve(url,tmp)
        tmp.replace(file)
rate=48000
def ff(args,data=None):
    return subprocess.run(['ffmpeg','-v','error','-nostdin','-y',*args],input=data,stdout=subprocess.PIPE,check=True).stdout

def decode(file, data=None, channels=1):
    return np.frombuffer(ff(['-i',str(file),'-ac',str(channels),'-ar',str(rate),'-f','f32le','-'],data),'<f4').copy()

@functools.lru_cache(None)
def sample(name):
    if name.startswith('bfh1_'): pack,member='debris.zip',name+'.ogg'
    elif name.startswith('swish-'): pack,member='swishes.zip','swishes/'+name+'.wav'
    elif '/' in name: pack,member='rpg_sound_pack.zip','RPG Sound Pack/'+name+'.wav'
    else: pack=None
    if pack:
        with zipfile.ZipFile(src/pack) as z: x=decode('-',z.read(member))
    else: x=decode(src/(name+'.wav'))
    peak=max(abs(x))
    idx=max(0,np.flatnonzero(abs(x)>.055*peak)[0]-24)
    return x[idx:]/peak

def piece(x,length,speed=1,decay=1,reverse=False):
    x=sample(x) if isinstance(x,str) else x
    i=np.arange(round(rate*length))*speed
    a=np.interp(i,np.arange(len(x)),x,right=0)
    if reverse:a=a[::-1].copy()
    t=np.arange(len(a))/rate
    a*=np.exp(-decay*t/length)*np.minimum(1,t/.00045)*np.clip((length-t)/min(.022,length*.22),0,1)
    return a

def add(*layers):
    n=max(round(pos*rate)+len(x) for pos,g,x in layers)
    y=np.zeros(n)
    for pos,g,x in layers:
        i=round(pos*rate); y[i:i+len(x)]+=g*x
    return y
def band(x,lo=70,hi=7900):
    # Gradual slopes and short fades avoid a brickwall filter's ringing.
    n=2**(len(x)+1023).bit_length()
    f=np.fft.rfftfreq(n,1/rate)
    gain=(1-1/(1+(f/lo)**2))/(1+(f/hi)**4)
    y=np.fft.irfft(np.fft.rfft(x,n)*gain,n)[:len(x)]
    y[:20]*=np.linspace(0,1,20);y[-80:]*=np.linspace(1,0,80)
    return y
def render(folder,name,x,peak=.83):
    x=band(x)
    x=x/max(abs(x))*peak
    with wave.open(str(folder/(name+'.wav')),'wb') as w:
        w.setparams((1,2,rate,0,'NONE','not compressed'))
        w.writeframes(np.rint(x*32767).astype('<i2').tobytes())

glock={79:'GlockG4',84:'GlockC5',91:'GlockG5',96:'GlockC6'}
wood={55:'MarimbaG2',59:'MarimbaB2',65:'MarimbaF3',72:'MarimbaC4',79:'MarimbaG4',89:'MarimbaF5',96:'MarimbaC6'}
def mallet(midi,bank,duration,damping=1.1):
    root=min(bank,key=lambda k:abs(k-midi))
    return piece(bank[root],duration,2**((midi-root)/12),damping)
def chord(notes,offsets,length,crystal):
    layers=[]
    for i,(m,delay) in enumerate(zip(notes,offsets)):
        layers.append((delay,.84,mallet(m,wood,length)))
        if i:layers.append((delay+.007,.68 if crystal else .38,mallet(m+12,glock,length*.82,1.5)))
    return add(*layers)
for crystal in (False,True):
    folder=out/'RuneSets'/('Crystal' if crystal else 'Bronze')
    folder.mkdir(parents=True,exist_ok=True)
    def save(n,x):render(folder,n,x)
    for i,note in enumerate((74,77,81)):
        clasp=piece('inventory/'+(['beads','coin3','coin2'][i] if crystal else ['metal-small1','metal-small2','chainmail1'][i]),.082,1.04,2.8)
        save('Link'+str(i+1),add((0,.85,clasp),(.003,.48,mallet(note+5,glock,.114,2)),(.009,.38,mallet(note-12,wood,.095,1.6))))
    rise=piece('battle/sword-unsheathe3' if crystal else 'battle/sword-unsheathe2',.125,1.18,.12,True)
    save('Charge',add((0,.82,rise),(.006,.48,piece('bfh1_glass_hit_01',.112,.88,.25,True)),(.077,.27,mallet(81,wood,.048))))
    save('Rupture',add((0,.88,piece('glass_breaking',.24,1.07 if crystal else .89,1.7)),(0,.94,piece('bfh1_rock_hit_01',.145,.69,1.65)),(.009,.79,piece('bfh1_rock_breaking_0'+('1' if crystal else '2'),.19,.9,1.8)),(.035,.54,piece('bfh1_glass_falling_03',.21,1.12,1.45)),(.016,.35,mallet(55,wood,.14))))
    save('Intake',add((0,.76,piece('swish-7' if crystal else 'swish-10',.130,.85,.05,True)),(.010,.39,piece('inventory/bottle',.113,1.12,.16,True))))
    save('Launch',add((0,.88,piece('swish-3' if crystal else 'swish-1',.089,1.48,1.35)),(.002,.34,piece('battle/sword-unsheathe5',.036,1.54,2))))
    for i in range(3):
        hard=piece(['bfh1_metal_hit_02','bfh1_metal_hit_04','bfh1_metal_hit_06'][i],.119,.94+.04*i,2.35)
        clink=piece(['bfh1_glass_hit_01','inventory/coin2','bfh1_glass_hit_02'][i],.10,1.05,2.65)
        save('Strike'+str(i+1),add((0,.78 if crystal else 1,hard),(.002,.89 if crystal else .42,clink),(0,.42,mallet(55+i,wood,.056,2.5))))
    for i,m in enumerate([74,77,79,81,84,86]):
        save('Note'+str(i+1),add((0,.74 if crystal else 1,mallet(m if crystal else m-12,wood,.18)),(.002,.86 if crystal else .54,mallet(m,glock,.18,1.42))))
    for name,ns,ts,l in [('Lift',[65,69,76],[0,.027,.052],.21),('Chord',[50,62,65,76],[0,.011,.021,.032],.27),('Close',[62,69,74],[0,.012,.038],.22),('DoubleClose',[53,62,69,77],[0,.012,.03,.052],.29),('Crown',[50,57,65,72,76],[0,.007,.018,.032,.046],.43)]:
        y=chord(ns,ts,l,crystal)
        if name in ('Crown','Chord','DoubleClose'):
            y=add((0,1,y),(0,.45,piece('bfh1_rock_hit_01',.13,.66,1.8)))
        save(name,y)