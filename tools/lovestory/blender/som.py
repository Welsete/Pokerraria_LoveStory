# A musica e os sons do Prologo. A melodia e a esperanca da LoveStory (a mesma do meio da ultima fase da luta do Brock):
# sobe com a pagina, no violino, e volta na caixinha de musica quando ela cai na mochila. Nada e gravado: notas escritas em
# codigo (tools/music/band.py) e sons feitos de ondas e ruido.
# python som.py <saida.wav> [so]       so = tambem grava cada parte, para conferir
import os, sys, math
import numpy as np
from scipy import signal
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','music'))
import band
from band import RATE,key
END=14.8; CUT=(0,5.0,8.6,11.0); CRACK=6.72; SNAP=(0,0.24,0.42,0.60); LAND=13.86; N=int((END+0.2)*RATE); T=np.arange(N)/RATE; rng=np.random.default_rng(4); BUS=[[np.zeros((2,N),np.float32) for _ in range(2)] for _ in range(2)]; now=0; stems={}      # musica e sons: seco e com sala
hall=band.room(2.6,6800,before=0.022)
def add(name,x,lufs,pan=0.0,send=0.25,fx=None):
    """Poe uma parte na mistura com a altura pedida (LUFS enquanto ela toca)."""
    x=np.asarray(x,np.float32); x=np.stack([x,x]) if x.ndim==1 else x; x=x[:,:N]; x=np.pad(x,((0,0),(0,N-x.shape[1])))
    if fx: x=fx(x)
    x=x*10**((lufs-band.loudness(x))/20); x=band.pan(x,pan); BUS[now][0]+=x; BUS[now][1]+=x*send; stems[name]=x
def notes(name,prog,ns,lufs,pan=0.0,send=0.3,font='muse',swell=None,fx=None,loose=0.006,**k): add(name,band.play([(s,d,key(n) if isinstance(n,str) else n,v) for s,d,n,v in ns],prog,N,RATE,font=font,swell=swell,loose=loose,**k),lufs,pan,send,fx)
def env(*P): return np.interp(T,[p[0] for p in P],[p[1] for p in P])
def noise(seed): return np.random.default_rng(seed).normal(0,1,N)
def bandp(x,lo,hi): return signal.sosfilt(signal.butter(2,(lo,hi),'bp',fs=RATE,output='sos'),x)
# ---------------------------------------------------------------- musica
P=[(0.35,2.0,'F#2',50),(0.60,1.7,'C#3',46),(0.85,1.5,'A3',54),(1.10,1.2,'G#3',48),(1.35,1.0,'C#4',58),(1.70,1.0,'A3',46),(2.05,1.9,'D2',56),(2.30,1.6,'A2',48),(2.55,1.4,'F#3',54),(2.80,1.2,'C#4',60),(3.05,1.0,'E4',64),(3.45,1.8,'E2',56),(3.65,1.6,'B2',50),(3.85,1.4,'G#3',56),(4.05,1.2,'B3',58),(4.25,1.0,'E4',64),(4.48,0.9,'F#4',68),(4.72,0.7,'G#4',72)]
notes('piano',0,P,-23,-0.12,0.45)
notes('cello',42,[(0.2,1.9,'F#2',52),(2.0,1.5,'D2',58),(3.45,1.6,'E2',64)],-27,0.2,0.5,swell=[(0,0.2),(1.2,0.6),(3,0.7),(5,1)])
notes('cordas',49,[(2.0,1.6,n,58) for n in ('A3','C#4','F#4')]+[(3.45,1.6,n,66) for n in ('B3','E4','G#4')]+[(5.0,0.95,n,86) for n in ('D3','A3','E4','F#4','C#5')]+[(5.86,0.92,n,94) for n in ('E3','B3','E4','G#4','B4')]+[(7.32,1.32,n,100) for n in ('F#2','D3','A3','D4','F#4','A4','E5')]+[(8.6,1.22,n,84) for n in ('D3','A3','D4','F#4')]+[(9.8,1.22,n,92) for n in ('E3','B3','E4','G#4')]+[(11.0,3.6,n,62) for n in ('A2','E3','A3','C#4','E4')],-22.5,0.25,0.5,swell=[(0,0.3),(2,0.35),(4.9,0.8),(5.0,0.7),(6.70,1),(7.3,1),(8.5,0.75),(10.9,1),(11.05,0.62),(13.6,0.55),(14.8,0.05)],loose=0.012)
notes('celesta',8,[(2.15,1,'E6',62),(2.40,1,'C#6',54),(2.72,1,'A6',60),(3.05,1,'F#6',56),(3.42,1,'G#6',62),(3.80,1,'B6',62),(4.20,1,'E6',58),(4.55,1,'B5',60),(4.80,1,'E7',58)],-31,0.35,0.7,font='fluid')
gl=[key(n) for n in ('D4','E4','F#4','A4','B4','C#5','E5','F#5','A5','B5','C#6','E6','F#6','A6')]; notes('harpa',46,[(4.62+i*0.036,1.2,n,62+3*i) for i,n in enumerate(gl)]+[(8.62+i*0.15,0.8,n,70+i) for i,n in enumerate([key(q) for q in ('D3','A3','D4','F#4','A4','D5','F#5','A5','E3','B3','E4','G#4','B4','E5','G#5','B5')])]+[(11.02+i*0.05,1.6,n,66) for i,n in enumerate([key(q) for q in ('A3','C#4','E4','A4','C#5','E5','A5')])]+[(12.6+i*0.17,1.2,key(q),54) for i,q in enumerate(('D4','F#4','A4','D5','E4','A4','C#5'))],-23,0.3,0.45)
notes('coro',52,[(5.0,0.95,n,84) for n in ('D4','F#4','A4')]+[(5.86,0.92,n,96) for n in ('E4','G#4','B4')]+[(7.32,1.32,n,108) for n in ('D4','F#4','A4','D5')]+[(8.6,1.22,n,80) for n in ('D4','F#4','A4')]+[(9.8,1.25,n,92) for n in ('E4','G#4','B4')],-24,0,0.7,font='fluid',swell=[(4.9,0.35),(6.7,1),(7.3,1),(8.6,0.7),(10.9,1),(11.2,0.2)],fx=lambda x:band.cut(x,170,6200),loose=0.012)
notes('trompas',60,[(5.0,0.85,'F#3',76),(5.86,0.86,'G#3',88),(7.32,1.25,'D3',104),(7.32,1.25,'A3',104),(9.8,1.15,'E3',80)],-25.5,-0.3,0.45)
b=0.42; M=[(8.62,1.5*b,'E5',98),(8.62+1.5*b,0.5*b,'A5',92),(8.62+2*b,b,'B5',100),(8.62+3*b,b,'C#6',106),(8.62+4*b,0.75,'E6',112)]
notes('violino',48,M+[(s,d,key(n)-12,v-14) for s,d,n,v in M],-18.5,-0.25,0.5,swell=[(8.5,0.55),(10.9,1),(11.1,0.35)])
notes('sinos',14,[(7.32,2.2,'D5',96),(7.32,2.2,'A4',88)],-29,0.2,0.8,font='fluid')
q=0.48; B=[(11.22,1.5*q,'E6',84),(11.22+1.5*q,0.5*q,'A6',76),(11.22+2*q,q,'G#6',82),(11.22+3*q,q,'F#6',78),(11.22+4*q,1.0,'E6',84)]
notes('caixinha',10,B+[(s,d,key(n)-12,v-22) for s,d,n,v in B]+[(LAND+0.02,0.9,'A5',86),(LAND+0.10,0.9,'C#6',82),(LAND+0.18,1.0,'E6',84),(LAND+0.29,1.0,'A6',88)],-21,0.1,0.5,font='fluid')
notes('flauta',73,[(11.7,1.35,'C#5',62),(13.15,0.62,'D5',60),(LAND,0.85,'E5',66)],-28,-0.35,0.5,swell=[(11.6,0.2),(12.6,0.8),(13.8,0.7),(14.7,0)])
notes('pizz',45,[(11.0,0.4,'A2',80),(12.18,0.4,'E3',62),(12.66,0.4,'D3',62),(13.14,0.4,'A2',64),(LAND,0.4,'A2',104),(LAND,0.4,'E3',92)],-26,-0.1,0.3)
notes('timpano',47,[(5.75+i*0.0485,0.12,'E2',int(34+4.3*i)) for i in range(20)]+[(CRACK,0.5,'F#2',122),(7.32,1.0,'D2',124)]+[(10.2+i*0.05,0.12,'E2',int(30+3.6*i)) for i in range(16)],-24,0,0.35)
now=1
notes('taiko',116,[(CRACK,0.8,'E2',118),(CRACK+0.24,0.6,'E2',96),(CRACK+0.42,0.6,'E2',104),(CRACK+0.60,1.0,'C2',127)],-15.5,0,0.4,font='fluid',fx=lambda x:band.cut(x,34,2600))
# ---------------------------------------------------------------- sons
wind=bandp(noise(1),160,620)*(0.7+0.3*np.sin(T*1.3)+0.2*np.sin(T*3.1+1)); add('vento',wind*env((0,0),(0.6,.10),(4.95,.13),(5.05,.8),(6.6,.9),(7.4,1.3),(8.5,1.5),(8.65,1.6),(10.7,2.3),(11.05,.16),(14,.12),(14.8,0)),-33,-0.15,0.2)
air=bandp(noise(2),1400,4200)*(0.6+0.4*np.sin(T*2.3+0.6*np.sin(T*5.1))); add('sopro',air*env((0,0),(5,0),(5.2,.25),(7.2,.35),(8.6,.8),(10.75,1.7),(11.02,.0),(14.8,0)),-36,0.25,0.3)
cr=np.zeros(N)
for _ in range(46): a=int(rng.uniform(0.1,4.9)*RATE); n=700; cr[a:a+n]+=np.exp(-np.arange(n)/rng.uniform(18,80))*rng.normal(0,1,n)*rng.uniform(0.2,1)
add('lampiao',bandp(cr,500,6500),-40,0.55,0.15)
w=np.clip(np.sin(T*2*np.pi*5.7)*0.6+np.sin(T*2*np.pi*8.7+1)*0.5+0.15,0,1)*(((T>0.3)&(T<1.12))|((T>1.5)&(T<2.74))); w=signal.sosfiltfilt(signal.butter(1,32,'lp',fs=RATE,output='sos'),w); add('pena',bandp(noise(3),2300,7000)*w,-32,0.02,0.2)
cloth=bandp(noise(5),700,3400)*env((0,0),(2.88,0),(3.10,1),(3.35,.45),(3.65,.0),(14.8,0)); add('pano',cloth,-37,-0.45,0.25)
sh=sum(np.sin(2*np.pi*f*T+2.2*np.sin(2*np.pi*r_*T+k))*(0.5+0.5*np.sin(2*np.pi*(0.23+0.07*k)*T+k)) for k,(f,r_) in enumerate(((1174.7,.31),(1480.0,.43),(1760.0,.27),(2217.5,.52),(2960.0,.37)))); add('aurora',sh*env((0,0),(1.9,0),(3.6,.6),(4.95,.7),(5.1,1.2),(6.7,1.3),(6.74,.15),(7.4,.5),(8.6,.4),(10.8,.7),(11,0),(14.8,0)),-37,-0.2,0.7)
ice=np.zeros(N)
for k,at in enumerate(SNAP):
    a=int((CRACK+at)*RATE); n=int(1.5*RATE); t=np.arange(n)/RATE; x=sum(np.sin(2*np.pi*f*t+k)*np.exp(-t*d) for f,d in ((2130-150*k,15),(3370-200*k,22),(4710,32),(5930+90*k,38),(1240-90*k,11)))*0.16; q_=bandp(np.random.default_rng(30+k).normal(0,1,n),1300,8200)*np.exp(-t*(30-4*k)); g=np.sin(2*np.pi*(72-28*np.minimum(1,t*3))*t)*np.exp(-t*4.5); ice[a:a+n]+=(x+q_*1.5+g*(0.8+0.5*k))*(0.65+0.2*k)
add('racha',ice,-13.5,0.12,0.42)
sd=np.zeros(N)
for _ in range(70): a=CRACK+0.55+rng.random()**1.6*1.7; f=rng.uniform(2300,7800); i=int(a*RATE); n=int(0.35*RATE); t=np.arange(n)/RATE; sd[i:i+n]+=np.sin(2*np.pi*f*t)*np.exp(-t*rng.uniform(16,40))*rng.uniform(0.2,1)
add('cacos',sd,-28,0.3,0.6)
fp=bandp(noise(6),500,2600)*(0.5+0.5*signal.sawtooth(2*np.pi*13*T))*env((0,0),(8.58,0),(8.75,1),(9.4,.7),(10.5,.15),(10.8,0),(14.8,0)); add('folha',fp,-33,-0.05,0.25)
sp=np.zeros(N); sc=[key(n) for n in ('A5','B5','C#6','E6','F#6','A6','B6','C#7','E7')]
for k in range(96): a=9.0+(k/96)**0.85*2.0+rng.uniform(-.02,.02); f=440*2**((sc[min(8,int((a-9.0)/2.0*6)+int(rng.integers(0,3)))]-69)/12); i=int(a*RATE); n=int(0.5*RATE); t=np.arange(n)/RATE; sp[i:i+n]+=(np.sin(2*np.pi*f*t)+0.25*np.sin(2*np.pi*f*2.76*t)*np.exp(-t*30))*np.exp(-t*11)*rng.uniform(0.3,1)
add('faiscas',sp,-29,0.25,0.75)
sw=bandp(noise(7),900,5200)*env((0,0),(10.35,0),(10.98,1),(11.10,.35),(11.6,0),(14.8,0)); add('clarao',sw,-30,0,0.5)
bd=np.zeros(N)
for a,f0 in ((11.55,3100),(11.70,3520),(11.83,3300),(12.45,2750),(12.95,3380),(13.08,3680),(14.22,3000),(14.34,3440)): i=int(a*RATE); n=int(0.10*RATE); t=np.arange(n)/RATE; bd[i:i+n]+=np.sin(2*np.pi*(f0*t+4600*t*t+60*np.sin(2*np.pi*38*t)/38))*np.sin(np.pi*t/0.10)**1.5*rng.uniform(0.6,1)
add('passaros',bd,-35,-0.6,0.45)
lv=bandp(noise(8),2600,9000)*(0.6+0.4*np.sin(T*2.1))*env((0,0),(11.0,0),(11.5,1),(14.0,.9),(14.7,0)); add('copa',lv,-42,0.55,0.2)
fl=bandp(noise(9),900,4200)*(env((0,0),(12.05,0),(12.20,1),(12.42,0),(14.8,0))+env((0,0),(12.74,0),(12.90,.9),(13.1,0),(14.8,0))+env((0,0),(13.36,0),(13.52,1.3),(13.74,.0),(14.8,0))); add('queda',fl,-34,0.0,0.2)
th=np.zeros(N); i=int(LAND*RATE); n=int(0.5*RATE); t=np.arange(n)/RATE; th[i:i+n]=np.sin(2*np.pi*(96-40*np.minimum(1,t*8))*t)*np.exp(-t*17)*1.2+bandp(np.random.default_rng(40).normal(0,1,n),250,1900)*np.exp(-t*34)*1.6; i=int(12.72*RATE); n=int(0.3*RATE); t=np.arange(n)/RATE; th[i:i+n]+=bandp(np.random.default_rng(41).normal(0,1,n),500,2200)*np.sin(np.pi*t/0.3)**2*0.5; add('mochila',th,-25,0.08,0.18)
# ---------------------------------------------------------------- mistura
# a musica prende a respiracao antes do ceu rachar, volta inteira no quarto estalo e abre espaco para a mochila
ride=env((0,1),(6.50,1.05),(6.70,0.10),(7.28,0.10),(7.33,1.45),(8.45,1.20),(8.7,1.0),(9.8,1.08),(10.9,1.25),(11.1,0.95),(13.70,0.95),(13.84,0.75),(14.1,1.0),(14.8,1)).astype(np.float32)
x=BUS[0][0]*ride+band.echo(BUS[0][1]*ride,hall)*0.95+BUS[1][0]+band.echo(BUS[1][1],hall)*0.95; x=band.cut(x,34); x=band.shelf(x,9500,1.5,high=True); x=band.squeeze(x,-14,1.5,0.03,0.22,8)
for _ in range(3): x=x*10**((-16.5-band.loudness(x))/20); x=band.limit(band.dirt(x*0.8,0.35)/0.8,0.86)
x*=np.interp(T,[0,0.25,END-0.75,END-0.03,END+0.2],[0,1,1,0,0]).astype(np.float32); raw=(np.clip(x.T,-1,1)*32767).astype('<i2')
import wave
with wave.open(sys.argv[1],'wb') as f: f.setnchannels(2); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(raw[:int(END*RATE)].tobytes())
print(f'{sys.argv[1]}: {END} s, {band.loudness(x):.1f} LUFS, pico {np.abs(x).max():.2f}')
for a,b_ in zip((0,2.0,3.5,5.0,6.62,6.72,7.32,8.6,9.8,11.0,12.5,13.8),(2.0,3.5,5.0,6.5,6.72,7.3,8.6,9.8,11.0,12.5,13.8,14.7)):
    s=x[:,int(a*RATE):int(b_*RATE)]; o=band.octaves(np.pad(s,((0,0),(0,max(0,9000-s.shape[1])))));  print(f'  {a:5.2f} a {b_:5.2f}: {band.loudness(s) if b_-a>0.5 else 20*np.log10(np.sqrt((s**2).mean())):6.1f}   oitavas '+' '.join(f'{v-o.max():4.0f}' for v in o))
if len(sys.argv)>2:
    d=sys.argv[1][:-4]+'_partes'; os.makedirs(d,exist_ok=True)
    for k,v in stems.items(): np.save(f'{d}/{k}.npy',v)
