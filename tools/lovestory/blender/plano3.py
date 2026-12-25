# Plano 3, a pagina parte: o vulto, de costas na neve, levanta a pagina, que se desfaz em luz e sobe para a fenda.
# So o vulto, a pagina e a neve, com fundo transparente: o ceu entra na montagem. O lugar de onde cada faisca sai vai para faiscas.json.
# python plano3.py <pasta> <altura> <amostras> <quadros> [faiscas]     12 quadros por segundo
import sys, math, os, json, cv2
import numpy as np
import bpy, estudio as E, vulto
from estudio import *
out,H,SPP,which=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4]; W=int(round(H*2.2/2))*2; os.makedirs(out,exist_ok=True)
FR=[i for p in which.split(',') for i in (range(int(p.split('-')[0]),int(p.split('-')[-1])+1))]
start(W,H,SPP,True); S=E.S; snow=toon('neve',(0.66,0.72,0.90),0.55,0,0.80,0.03)
def ground(x,y): return 0.02*math.sin(x*1.7+y)+0.05*math.sin(x*0.45+0.6)-0.0045*max(0,y-1.5)**2-0.02*max(0,x-1)**1.5+0.03*math.sin(y*0.9)
grid('chao',lambda u,v:(-9+22*u,-4+22*v,ground(-9+22*u,-4+22*v)),140,140,snow)
camera((-0.30,-3.05,1.32),(0.56,0.30,1.60),0.4309); ink(skip=True)
sun('fenda',(-1.0,-0.42,-0.50),(0.86,0.88,1.0),2.4); sun('lua',(0.75,0.55,-0.75),(0.42,0.55,1.0),0.22); sun('aurora',(-0.1,0.45,-1.0),(0.22,1.0,0.68),0.55)
# ---------- a pagina: a mesma da escrivaninha, com as palavras acesas
def words():
    r=np.random.default_rng(3); im=np.full((900,660,3),(196,226,240),np.uint8); im=np.clip(im+r.normal(0,1,(900,660,1))*2,0,255).astype(np.uint8); cv2.rectangle(im,(26,26),(634,874),(150,190,214),3)
    for k in range(9):
        y=90+k*58; x=70; end=590 if k%5!=4 else 380
        while x<end: w=int(r.integers(28,74)); cv2.polylines(im,[np.array([(x+int(w*q/9),y+int(14*math.sin(q*1.9+r.random()*2)*(0.5+r.random()*0.7))) for q in range(10)])],False,(150,190,30),7,cv2.LINE_AA); x+=w+18
    cv2.rectangle(im,(0,0),(659,899),(70,40,50),9); return im
PAGE=words(); rr=np.random.default_rng(12); n1=cv2.GaussianBlur(rr.random((900,660)).astype(np.float32),(0,0),9); n2=cv2.GaussianBlur(rr.random((900,660)).astype(np.float32),(0,0),30); n1=(n1-n1.min())/(n1.max()-n1.min()); n2=(n2-n2.min())/(n2.max()-n2.min())
vv,uu=np.mgrid[0:900,0:660].astype(np.float32); uu/=660; vv=1-vv/900; FAR=np.clip((uu*0.62+vv*0.90)/1.52,0,1)      # 0 no canto que a mao segura, 1 no canto de la
WHEN=1-FAR; WHEN=0.80*WHEN+0.16*n1+0.18*n2; WHEN=(WHEN-WHEN.min())/(WHEN.max()-WHEN.min())                             # 0: some primeiro
gone=lambda t: ease((t-0.45)/1.55)*1.12-0.04
def texture(t):
    g=gone(t); d=WHEN-g; a=(d>0).astype(np.float32); im=PAGE[...,::-1].astype(np.float32)/255; e=np.clip(1-d/0.075,0,1)[...,None]*(g>-0.03); im=im*(1-e)+np.array([0.80,1.0,0.90],np.float32)*e; q=np.dstack([im,a])[::-1].astype(np.float32); t_=bpy.data.images.new('pagina',660,900,alpha=True); t_.alpha_mode='CHANNEL_PACKED'; t_.pixels.foreach_set(q.ravel()); t_.update(); return t_,e
E1=Vector((0.86,0.16,0.20)).normalized()*0.235; E2=Vector((-0.24,0.10,0.96)).normalized()*0.325; NN=E1.cross(E2).normalized(); GRIP=Vector((0.600,-0.015,1.665))
def leaf(u,v,t):
    far=(u+v)/2; w=math.sin(5.2*(u*0.8+v*0.6)-t*11)*0.5+math.sin(8.1*(u*0.5+v)-t*15+1)*0.25; a=u-0.05; b=v-0.05
    return GRIP+shake(t)+E1*a+E2*b+NN*(0.070*far*w+0.09*a*a)-UP_*0.05*a*b+Vector((0.86,0.30,0.36))*0.035*far*far
UP_=Vector((0,0,1)); shake=lambda t: Vector((0.004*math.sin(t*17),0,0.004*math.sin(t*21+1)))+Vector((0.02,0.0,0.035))*ease((t-0.2)/1.2)
if len(sys.argv)>5:
    # de onde sai cada faisca (posicao na tela e hora), para a montagem
    r=np.random.default_rng(5); F=[]
    for _ in range(620):
        u,v=r.random(),r.random(); w=WHEN[min(899,int((1-v)*900)),min(659,int(u*660))]; ts=np.linspace(0,2.4,241); g=np.array([gone(q) for q in ts]); k=int(np.searchsorted(g,w)); 
        if k<241: x,y,_z=spot(leaf(u,v,ts[k])); F.append((float(ts[k]),x,y))
    json.dump(dict(faiscas=F,mao=spot(GRIP)[:2],pagina=spot(leaf(0.5,0.5,0.5))[:2]),open(f'{out}/faiscas.json','w')); print(len(F),'faiscas'); sys.exit()
cast=Actors(); lit=light('pagina',(0.70,-0.10,1.85),(0.35,1.0,0.75),0,[(0,1),(0.10,0.65),(0.25,0.22),(0.45,0.05),(1,0)])
for i in FR:
    t=i/12
    with cast:
        M=vulto.mats(); g=max(0,min(1,gone(t))); tip=leaf(0.05,0.05,t); qd=(leaf(0.10,0.35,t)-leaf(0.05,0.05,t)).normalized(); pull=Vector((0.52,0.02,0.86)).normalized(); wr=tip-pull*0.150-Vector((0.03,0.0,0.0)); vulto.standing(M,t,Vector((0.60,0.72,0.34)),wr,pull,tip,qd)
        im,_=texture(t); nolines(grid('pagina',lambda u,v:leaf(u,v,t),30,40,toon('pagina',(1,1,1),1.0,image=im,size=0.99,glow=0.0,lit=(0.42,0.42,0.42),cut=True),False,0,True)); dim(lit,20*(1-g)**0.7+3)
    b=os.environ.get('RECORTE'); crop(tuple(map(float,b.split(','))) if b else None); shoot(f'{out}/{i:04d}.png')
