# Plano 1, a escrivaninha: o vulto escreve, o ceu acende la fora, ele para e olha para a janela.
# python plano1.py <pasta> <altura> <amostras> <quadros: 0-59 ou 7,9,30> [mascara]     12 quadros por segundo
import sys, math, os, cv2
import numpy as np
import bpy, estudio as E, vulto
from estudio import *
out,H,SPP,which=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4]; MASK=len(sys.argv)>5
FR=[i for p in which.split(',') for i in (range(int(p.split('-')[0]),int(p.split('-')[-1])+1))]
os.makedirs(out,exist_ok=True); W=int(round(H*2.2/2))*2; ST=start(W,H,SPP); WALL=0.85; WX0,WX1,WZ0,WZ1=-0.02,0.66,1.17,1.72; LX,LY,LZ=0.80,0.12,0.75
# ---------- quarto
fl_=toon('chao',(0.33,0.195,0.15),0.36,0.20,0.98,0.02,(0.8,7,1))
for i in range(9): box('chao',(-3.2,-1.6+i*0.28,-0.05),(3.4,-1.6+i*0.28+0.274,0.0),fl_,0.006)
for i in range(3): box('p',(-3.2,WALL,-0.10+i*0.15),(3.4,WALL+0.05,-0.10+i*0.15+0.146),toon(f'baixo{i}',(0.37,0.215,0.155),0.36,0.20,0.98,0.02,(0.7,1,9)),0.006)
rng=np.random.default_rng(2)
for i in range(12):
    z=0.35+i*0.15; k=rng.uniform(0.86,1.1); w=toon(f'tabua{i}',(0.40*k,0.235*k,0.165*k),0.36,0.20,0.98,0.02,(0.7,1,9)); x=-2.6-0*i
    while x<3: l=rng.uniform(0.9,1.7); box('p',(x,WALL,z),(x+l-0.006,WALL+0.05,z+0.146),w,0.006); x+=l
mesh('vista',[(WX0,WALL-0.004,WZ0),(WX1,WALL-0.004,WZ0),(WX1,WALL-0.004,WZ1),(WX0,WALL-0.004,WZ1)],[(0,1,2,3)],flat('ceu',(0,0,0),0),False)
fr=toon('moldura',(0.52,0.31,0.19),0.55,0.14,0.98,0.02,(6,6,1)); e=0.045
for a,b in (((WX0-e,WZ0-e),(WX0,WZ1+e)),((WX1,WZ0-e),(WX1+e,WZ1+e)),((WX0-e,WZ1),(WX1+e,WZ1+e)),((WX0-e*1.8,WZ0-e*1.3),(WX1+e*1.8,WZ0)),(((WX0+WX1)/2-0.013,WZ0),((WX0+WX1)/2+0.013,WZ1)),((WX0,1.455),(WX1,1.481))): box('m',(a[0],WALL-0.045,a[1]),(b[0],WALL,b[1]),fr)
cu=toon('cortina',(0.46,0.27,0.52),0.62,0,0.72,0.02)
for s in (-1,1):
    x0=WX0-0.13 if s<0 else WX1+0.13
    def cf(u,v,s=s,x0=x0): z=1.80-v*0.72; g=math.exp(-((v-0.62)/0.16)**2); wd=0.20*(1-0.62*g)+0.03*v; return (x0-s*0.02+s*0.03*g+(u-0.5)*wd*1.0,WALL-0.07-0.022*math.sin(u*math.tau*3.5+v*1.5+s)*(1-0.4*g),z)
    grid('cort',cf,90,40,cu,False,0.004); lathe('laco',[(0.045,-0.018),(0.052,0),(0.045,0.018)],(x0+s*0.012,WALL-0.07,1.35),toon('latao1',(0.86,0.62,0.26),0.6))
tube('varao',lambda t:Vector((-0.28+1.2*t,WALL-0.07,1.80)),lambda t:0.012,toon('latao2',(0.80,0.56,0.24),0.6),12,8)
box('prat',(-2.2,WALL-0.17,1.50),(-0.42,WALL,1.53),fr); bx=-1.66
for i in range(14):
    w=rng.uniform(0.03,0.058); h=rng.uniform(0.15,0.235); c=[(0.52,0.22,0.27),(0.22,0.36,0.46),(0.66,0.47,0.24),(0.30,0.26,0.50),(0.24,0.42,0.34)][rng.integers(5)]
    box('livro',(bx,WALL-0.14,1.53),(bx+w,WALL-0.01,1.53+h),toon(f'l{i}',c,0.6)); box('faixa',(bx-0.0005,WALL-0.1408,1.53+h*0.74),(bx+w+0.0005,WALL-0.05,1.53+h*0.80),toon(f'lf{i}',(0.86,0.68,0.36),0.6),0); bx+=w+0.003
# riscos na parede, de cinco em cinco: quem escreve conta os dias
r2=np.random.default_rng(11); cut=toon('risco',(0.17,0.095,0.085),0.5,0,0.98)
for g in range(9):
    gx=1.30+0.135*(g%4)+r2.uniform(-.008,.008); gz=1.63-0.15*(g//4)
    for k in range(5 if g<8 else 3):
        a,b=((gx+0.020*k+r2.uniform(-.003,.003),gz-0.043+r2.uniform(-.006,.006)),(gx+0.020*k+r2.uniform(-.004,.004),gz+0.043+r2.uniform(-.006,.006))) if k<4 else ((gx-0.014,gz-0.022),(gx+0.074,gz+0.024))
        a,b=Vector((a[0],WALL-0.0035,a[1])),Vector((b[0],WALL-0.0035,b[1])); n=(b-a).normalized().cross(Vector((0,1,0)))*0.0034; m=(a+b)/2; mesh('risco',[a,m-n,b,m+n],[(0,1,2,3)],cut,False)
top=toon('mesa',(0.60,0.345,0.19),0.36,0.18,0.99,0.02,(1.1,9,1)); D0,D1=-0.42,2.3
for i in range(5): y0=-0.50+i*0.258; box('tampo',(D0,y0,0.705),(D1,y0+0.254,0.75),top,0.006)
box('saia',(D0+0.03,-0.46,0.45),(D1,-0.43,0.705),toon('saia',(0.40,0.22,0.14),0.5,0.18,0.99,0.02,(1,1,9)))
# ---------- a escrita: as mesmas palavras do quadro aprovado, que agora aparecem com a pena
def words(glow,seed):
    r=np.random.default_rng(seed); im=np.full((900,660,3),(196,226,240),np.uint8); im=np.clip(im+r.normal(0,1,(900,660,1))*2,0,255).astype(np.uint8); cv2.rectangle(im,(26,26),(634,874),(150,190,214),3); lines=[]
    for k in range(13):
        y=90+k*58; x=70; end=590 if k%5!=4 else 380; ws=[]
        if glow and k>8: break
        while x<end: w=int(r.integers(28,74)); ws.append([(x+int(w*q/9),y+int(14*math.sin(q*1.9+r.random()*2)*(0.5+r.random()*0.7))) for q in range(10)]); x+=w+18
        lines.append(ws)
    return im,lines
BLANK,LINES=words(True,3); im2,l2=words(False,8)
for ws in l2:
    for p in ws: cv2.polylines(im2,[np.array(p)],False,(70,58,78),6,cv2.LINE_AA)
def tex(name,im):
    t=bpy.data.images.new(name,im.shape[1],im.shape[0]); a=np.ones((*im.shape[:2],4),np.float32); a[...,:3]=im[::-1,:,::-1]/255.0; t.pixels.foreach_set(a.ravel()); t.update(); return t
def sheet(name,img,cx,cy,rot,curl,z=0.752,left=1,w=0.215,h=0.30):
    """left=0 deixa a beira esquerda deitada, para nao furar a folha de cima."""
    c,s=math.cos(rot),math.sin(rot)
    def fn(u,v): x,y=(u-0.5)*w,(v-0.5)*h; return (cx+x*c-y*s,cy+x*s+y*c,z+curl*(max(0,v-0.72)**2*2.2+left*max(0,0.25-u)**2*1.2+max(0,u-0.8)**2))
    return grid(name,fn,24,24,toon(name,(1,1,1),0.75,image=tex(name,img),size=0.99),False,0,True),fn
sheet('solta',im2,0.50,-0.17,0.35,0.22,0.754); sheet('solta2',im2,0.585,-0.05,-0.25,0.12,0.752,0)
def written(upto):
    """A folha com as palavras ate (linha, x)."""
    im=BLANK.copy()
    for k,ws in enumerate(LINES):
        for p in ws:
            q=[a for a in p if k<upto[0] or (k==upto[0] and a[0]<=upto[1])]
            if len(q)>1: cv2.polylines(im,[np.array(q)],False,(150,190,30),6,cv2.LINE_AA)
    return im
def pen(t):
    """Onde a pena esta na folha (linha, x, y) e quanto ela esta levantada (0 a 1)."""
    if t<1.15: k,x,up=5,lerp(262,592,t/1.15),0
    elif t<1.47: q=ease((t-1.15)/0.32); return (5,592),lerp(592,72,q),90+58*(5+q),math.sin(math.pi*q)
    else: k,x,up=6,min(lerp(72,520,(t-1.47)/1.30),520),0
    y=90+58*k; gap=True
    for p in LINES[k]:
        if p[0][0]<=x<=p[-1][0]: y=float(np.interp(x,[a[0] for a in p],[a[1] for a in p])); y=90+58*k+(y-90-58*k)*0.8; gap=False
    stop=ease((t-2.80)/0.45); return (k,x),x,y,max(up,0.18 if gap else 0,stop)
# ---------- diario, tinteiro, lampiao
lea=toon('couro',(0.50,0.20,0.22),0.55,0.10,0.9); lat=toon('latao',(0.94,0.70,0.30),0.6,0,0.8); pg=toon('miolo',(0.90,0.82,0.64),0.6); at=Vector((1.04,-0.25,0.75))
def placed(o,at,rot): o.matrix_world=Matrix.Translation(at)@Matrix.Rotation(rot,4,'Z'); return o
for a,b,m in (((-0.13,-0.17,0),(0.13,0.17,0.012),lea),((-0.12,-0.16,0.012),(0.125,0.16,0.052),pg),((-0.13,-0.17,0.052),(0.13,0.17,0.066),lea),((-0.136,-0.17,0.0),(-0.12,0.17,0.066),lea),((0.09,-0.02,0.02),(0.136,0.02,0.071),lat)): placed(box('diario',a,b,m),at,0.30)
hv=[]
for k in range(40): a=k/40*math.tau; hv.append((0.0034*16*math.sin(a)**3-0.01,0.0034*(13*math.cos(a)-5*math.cos(2*a)-2*math.cos(3*a)-math.cos(4*a)),0.0675))
placed(mesh('coracao',hv,[tuple(range(40))[::-1]],lat,False),at,0.30)
lathe('tinta',[(0.0,0),(0.036,0.0),(0.040,0.02),(0.036,0.045),(0.020,0.055),(0.022,0.066),(0.015,0.066)],(0.335,0.10,0.75),toon('vidro',(0.24,0.27,0.46),0.7))
lathe('base',[(0,0),(0.085,0),(0.088,0.018),(0.066,0.030),(0.060,0.050),(0.070,0.060),(0.070,0.068)],(LX,LY,LZ),lat); lathe('tampa',[(0.074,0.245),(0.078,0.255),(0.060,0.275),(0.040,0.300),(0.022,0.312),(0.020,0.330),(0.0,0.336)],(LX,LY,LZ),lat)
lathe('luz',[(0.060,0.068),(0.066,0.11),(0.066,0.19),(0.060,0.245)],(LX,LY,LZ),flat('luz',(1.0,0.76,0.36),0.9,alpha=0.42))
for k in range(4): a=k*math.pi/2+0.5; tube('haste',lambda t,a=a:Vector((LX+0.072*math.cos(a),LY+0.072*math.sin(a),LZ+0.06+0.19*t)),lambda t:0.0042,lat,8,4)
tube('alca',lambda t:Vector((LX+0.075*math.cos(math.pi*t),LY,LZ+0.29+0.115*math.sin(math.pi*t))),lambda t:0.0048,lat,10,30)
lamp=light('lampiao',(LX-0.02,LY-0.13,LZ+0.20),(1.0,0.56,0.24),82,[(0,1),(0.13,0.80),(0.30,0.46),(0.50,0.22),(0.72,0.09),(1,0.03)])
light('noite',(-1.9,-1.5,2.7),(0.30,0.50,1.0),5.5,[(0,1),(1,0.75)])
ink_=light('letras',(0.10,-0.17,0.86),(0.25,1.0,0.70),9,[(0,1),(0.06,0.55),(0.13,0.12),(0.2,0.0),(1,0)])
aur=light('aurora',(0.32,0.42,1.52),(0.22,1.0,0.66),0,[(0,1),(0.12,0.85),(0.30,0.50),(0.55,0.20),(0.8,0.07),(1,0.02)])
camera((0.33,-2.92,1.62),(0.17,0.25,1.115),0.4309); ink()
if MASK:
    # so a vista da janela, em branco: a mascara para o ceu que se mexe
    S_=E.S; S_.render.use_freestyle=False; w=flat('branco',(1,1,1),1); k=flat('preto',(0,0,0),0)
    for o in list(S_.objects):
        if o.type=='MESH': o.data.materials.clear(); o.data.materials.append(w if o.name.startswith('vista') else k)
    S_.cycles.samples=64; S_.cycles.use_denoising=False; S_.view_settings.view_transform='Raw'; shoot(f'{out}/mascara.png')
    q=[spot((x,WALL-0.004,z))[:2] for x,z in ((WX0,WZ1),(WX1,WZ1),(WX1,WZ0),(WX0,WZ0))]; lamp_=spot((LX,LY,LZ+0.13))[:2]; import json; json.dump(dict(janela=q,lampiao=lamp_,mao=spot((0.10,-0.30,0.80))[:2]),open(f'{out}/lugares.json','w')); sys.exit()
def fading(t):
    """A mao some um pouco quando a luz da aurora chega: um lampejo, volta, e depois fica quase transparente."""
    return 0.55*math.exp(-((t-3.62)/0.085)**2)+0.72*ease((t-3.95)/0.55)*(0.86+0.14*math.sin(t*15))
FACE0=Vector((0.86,-0.40,-0.30)).normalized(); FACE1=Vector((0.79,0.60,0.03)).normalized(); cast=Actors()
import json
for i in FR:
    t=i/12; upto,px,py,up=pen(t); glow=ease((t-2.0)/1.7)
    with cast:
        M=vulto.mats(fading(t)); o,fn=sheet('folha',written(upto),0.095,-0.262,-0.42,0.25,0.757); tip=Vector(fn(px/660,1-py/900)); tip.z+=0.009+0.020*up; tip.x-=0.006*up; look=ease((t-2.95)/0.75); f=(FACE0*(1-look)+FACE1*look+Vector((0,0,0.10))*math.sin(math.pi*look)).normalized()
        if t<2.95: f=(f+Vector((0,0.03,0.02))*math.sin(t*2.1)).normalized()
        sway=0.004*math.sin(t*1.4)+0.012*look; lift=0.0035*math.sin(t*1.9)+0.010*look
        qd=(Vector((-0.12,0.20,0.98)).normalized()+Vector((0.05*math.sin(t*9.5),0.03*math.sin(t*7.7+1),0))*(1-look)+Vector((-0.10,0.02,0))*up).normalized()
        vulto.seated(M,sway,lift,f,tip,qd,0.012*math.sin(t*5.1)*(1-look))
        fl=0.006*math.sin(t*13)+0.003*math.sin(t*23+1); hh=1+0.05*math.sin(t*17)
        lathe('chama',[(0,0.074),(0.016,0.088),(0.021,0.108),(0.013,0.140),(0.0,0.074+0.104*hh)],(LX+fl,LY,LZ),flat('chama',(1.0,0.97,0.78),1.6)); lathe('chama2',[(0,0.070),(0.026,0.090),(0.034,0.114),(0.021,0.156),(0.0,0.070+0.138*hh)],(LX+fl*1.4,LY+0.004,LZ),flat('chama2',(1.0,0.70,0.28),1.2,alpha=0.75))
        dim(lamp,82*(1-0.13*glow)*(1+0.022*math.sin(t*11)+0.016*math.sin(t*19+2))); dim(ink_,9+8*glow+1.0*math.sin(t*6)); dim(aur,50*glow*(1+0.08*math.sin(t*3.3)))
        noshadow('luz','chama','chama2','base','tampa','haste','alca')
    b=os.environ.get('RECORTE'); crop(tuple(map(float,b.split(','))) if b else None); shoot(f'{out}/{i:04d}.png')
