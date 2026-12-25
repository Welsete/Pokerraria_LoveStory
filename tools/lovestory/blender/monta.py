# Junta tudo: os quadros do Blender, os ceus, a camera, as luzes e o acabamento, em 24 quadros por segundo.
# python monta.py <pasta dos planos> <saida.mkv> <largura> <altura> [de] [ate] [passo dos quadros: 2 = rascunho]
import sys, os, json, math, subprocess
import numpy as np, cv2, OpenEXR
import ceu, manha
from ceu import WIDE,ease,to_px
CUTS=(0.0,5.0,8.6,11.0,14.8); FPS=24; HOLD=2          # planos: escrivaninha | ceu | pagina | mochila
lerp=lambda a,b,t:a+(b-a)*t
def blur(a,r):
    """Borrao grande, feito pequeno."""
    H,W=a.shape[:2]; f=max(1,min(16,int(r/2.5))); q=cv2.resize(a,(max(1,W//f),max(1,H//f)),interpolation=cv2.INTER_AREA); return cv2.resize(cv2.GaussianBlur(q,(0,0),r/f),(W,H),interpolation=cv2.INTER_LINEAR)
def push(img,z,cx,cy,W,H,shake=(0,0)):
    """A camera chega perto: recorta em volta de (cx, cy) e amplia z vezes."""
    h,w=img.shape[:2]; k=W/w*z; cx=min(1-0.5/z,max(0.5/z,cx)); cy=min(1-0.5/z,max(0.5/z,cy)); A=np.float32([[k,0,W/2-cx*w*k+shake[0]*W],[0,k,H/2-cy*h*k+shake[1]*W]]); return cv2.warpAffine(img,A,(W,H),flags=cv2.INTER_LANCZOS4 if k>0.75 else cv2.INTER_AREA,borderMode=cv2.BORDER_REPLICATE)
def grade(g,vig=0.42,cx=0.5,cy=0.5):
    H,W=g.shape[:2]; y,x=np.ogrid[0:H,0:W]; v=np.sqrt(((x/W-cx)/0.80)**2+((y/H-cy)/0.80)**2); g=g*(1-vig*np.clip(v-0.35,0,1)**1.6)[...,None].astype(np.float32); g=np.clip(g,0,1); return g*0.94+(g*g*(3-2*g))*0.06
def bloom(g,k,a=0.55,b=0.55,th=0.55): hi=np.clip(g-th,0,1); return g+blur(hi,10*k)*a+blur(hi,34*k)*b
def srgb(a): a=np.clip(a,0,1); return np.where(a<=0.0031308,a*12.92,1.055*np.maximum(a,1e-6)**(1/2.4)-0.055).astype(np.float32)
def dots(lay,P):
    """Pontos de luz com rastro: (x0, y0, x1, y1, raio, forca) em pixels."""
    for x0,y0,x1,y1,r,b in P:
        if b<=0.01: continue
        if abs(x1-x0)+abs(y1-y0)>1: cv2.line(lay,(int(x0*16),int(y0*16)),(int(x1*16),int(y1*16)),float(b*0.45),max(1,int(round(r*0.9))),cv2.LINE_AA,4)
        cv2.circle(lay,(int(x1*16),int(y1*16)),max(6,int(r*16)),float(b),-1,cv2.LINE_AA,4)
class Film:
    def __init__(s,root,W,H,step=1): s.root,s.W,s.H,s.step=root,W,H,step; s.cache={}
    def frame(s,shot,t):
        """O quadro do Blender para o instante t: desenho em dois (12 por segundo)."""
        i=int(t*12+1e-6)//s.step*s.step; d=f'{s.root}/{shot}'
        while i>0 and not os.path.exists(f'{d}/{i:04d}.png'): i-=1
        k=(shot,i)
        if s.cache.get('k')!=k: s.cache['k']=k; a=cv2.imread(f'{d}/{i:04d}.png',-1); s.cache['v']=a[...,[2,1,0]+([3] if a.shape[2]==4 else [])].astype(np.float32)/255
        return s.cache['v']
    # ---------------------------------------------------------------- a escrivaninha
    def desk(s,t):
        im=s.frame('p1',t); H,W=im.shape[:2]; k=H/720
        if not hasattr(s,'m1'): m=cv2.imread(f'{s.root}/p1/mascara.png'); s.m1=cv2.resize(m[...,0],(W,H),interpolation=cv2.INTER_AREA).astype(np.float32)/255; s.m1[s.m1<0.06]=0; s.l1=json.load(open(f'{s.root}/p1/lugares.json'))
        glow=ease((t-2.0)/1.7); w=ceu.window(t,glow)*0.965; q=np.float32([[a*W,b*H] for a,b in s.l1['janela']]); h_,w_=w.shape[:2]; M=cv2.getPerspectiveTransform(np.float32([[0,0],[w_,0],[w_,h_],[0,h_]]),q); g=im+cv2.warpPerspective(w,M,(W,H),flags=cv2.INTER_AREA)/255*s.m1[...,None]
        fl=1+0.05*math.sin(t*17)+0.04*math.sin(t*29+1); g=bloom(g,k); y,x=np.ogrid[0:H,0:W]; lx,ly=s.l1['lampiao'][0]*W,s.l1['lampiao'][1]*H; d=np.sqrt((x-lx)**2+(y-ly)**2)/k; halo=(np.exp(-(d/(150*fl))**1.25)*0.30+np.exp(-(d/430)**2)*0.13)*fl; g=g+halo[...,None]*np.array([1.0,0.55,0.20],np.float32)
        wx,wy=q.mean(0); wg=np.exp(-(((x-wx)/k/250)**2+((y-wy)/k/200)**2))*(0.018+0.085*glow); g+=wg[...,None]*np.array([0.45,0.95,1.0-0.25*glow],np.float32)
        r=np.random.default_rng(6); lay=np.zeros((H,W),np.float32); P=[]
        for _ in range(80): a,b=r.uniform(0,6.28),r.uniform(50,440); vx,vy=r.uniform(-9,9),r.uniform(-11,-2); ph=r.uniform(0,6); sz=float(r.choice([1,1,1,1.8])); e=float(r.uniform(0.15,0.6)*math.exp(-b/330)); px=lx+(math.cos(a)*b+vx*t+4*math.sin(t*0.9+ph))*k; py=ly+(math.sin(a)*b*0.72+vy*t+3*math.sin(t*0.7+ph*2))*k; P.append((px,py,px,py,sz*k,e*(0.7+0.3*math.sin(t*1.6+ph))))
        dots(lay,P); g+=(lay+blur(lay,3*k)*0.8)[...,None]*np.array([1.0,0.78,0.45],np.float32)
        # a mao que some solta faiscas da cor da aurora
        lay=np.zeros((H,W),np.float32); P=[]; r=np.random.default_rng(31); hx,hy=s.l1['mao'][0]*W,s.l1['mao'][1]*H
        for _ in range(70):
            t0=3.55+0.12*r.random() if r.random()<0.2 else r.uniform(3.95,5.0); T=r.uniform(0.5,1.1); u=(t-t0)/T; ox,oy=r.normal(0,0.026)*H,r.normal(0,0.017)*H; vx,vy=r.uniform(-0.03,0.05)*H,r.uniform(-0.17,-0.06)*H; ph=r.uniform(0,6); sz=r.uniform(0.7,1.7)
            if 0<u<1: at=lambda q:(hx+ox+vx*q+0.008*H*math.sin(q*6+ph),hy+oy+vy*q); P.append((*at(max(0,u-0.05)),*at(u),sz*k,min(1,u*6)*(1-u)))
        dots(lay,P); g+=(lay+blur(lay,3*k)*0.9+blur(lay,11*k)*0.8)[...,None]*np.array([0.55,1.0,0.80],np.float32); q_=ease(t/5.0)*0.5+t/5.0*0.5; z=lerp(1.0,1.21,q_); g=push(g,z,lerp(0.5,0.44,q_),0.505,s.W,s.H); return grade(g,0.42,0.54,0.52)*ease(t/0.8)
    # ---------------------------------------------------------------- o ceu racha
    BANDS=((0.24,0.045,2.6,0.4,0.36,(150,96,232),(236,214,255),0.80,0.30),(0.43,0.055,3.1,2.1,0.36,(70,214,166),(214,255,232),1.0,0.42),(0.60,0.035,3.9,4.0,0.22,(60,170,170),(170,240,225),0.6,0.55)); CRACK=1.72; PLATE=(-0.25,0.35)
    def night(s,W,H,cam,t,au,reach,c):
        if not hasattr(s,'st'): s.st=ceu.Stars(21,620,-0.4,2.6,-0.6,0.95); s.rf=ceu.Rift(1.52,0.05,0.62)
        x,y=ceu.coords(W,H,cam); img=np.empty((H,W,3),np.float32); a,b=np.array([14,12,46],np.float32),np.array([44,58,118],np.float32); img[:]=(a+(b-a)*(np.clip(y+0.05,0,1)[:,None]**1.2))[:,None]; s.st.draw(img,t,W,H,cam,H/900*cam[2]**0.5); 
        if au>0: ceu.aurora(img,x,y,t,au,reach,2.2,1.0,0,s.BANDS)
        ceu.mountains(img,W,H,cam,(0,26*au,14*au)); return s.rf.draw(img,W,H,cam,c,t)
    def sky(s,t):
        W,H=s.W,s.H; c=t-s.CRACK; q=ease(t/1.55); z=lerp(1.75,1.03,q)*(1+0.055*ease((c-0.55)/1.5)); cx,cy=lerp(0.83,1.10,q),lerp(0.735,0.50,q); cx+=0.05*ease((c-0.5)/1.5); k,fl=ceu.Rift.state(s.rf,c) if hasattr(s,'rf') else (-1,0); sh=(0,0)
        if c>=0: n=int(t*24); r=np.random.default_rng(n); a=0.0075*max(fl,0)+0.0010; cx+=r.uniform(-a,a); cy+=r.uniform(-a,a)
        cam=(cx,cy,z); au=0.18+0.82*ease((t-0.25)/1.3); img,fl=s.night(W,H,cam,t,au,0.25+t/1.15,c); op=ease(c/0.7) if c>0 else 0
        if not hasattr(s,'pl'): s.pl={(l,k_):OpenEXR.File(f'{s.root}/p2/{l}_{k_}.exr').channels()['RGBA'].pixels.astype(np.float32) for l in ('cena','frente') for k_ in ('base','janela','aurora','fenda')}; s.D=s.pl['cena','base'].shape[0]/0.9
        wt=dict(base=1.0,janela=1.0+0.05*math.sin(t*15)+0.03*math.sin(t*27),aurora=1.9*au*(1+0.10*math.sin(t*2.4)),fenda=0.72*fl+0.34*op*(1+0.10*math.sin(t*2.6)))
        def plate(l,cm): a=sum(s.pl[l,k_][...,:3]*v for k_,v in wt.items() if v>0); al=s.pl[l,'base'][...,3]; i,j=to_px(s.PLATE[0],s.PLATE[1],W,H,cm); sc=H*cm[2]/s.D; A=np.float32([[sc,0,i],[0,sc,j]]); f=cv2.INTER_AREA if sc<1 else cv2.INTER_CUBIC; return srgb(np.clip(cv2.warpAffine(a,A,(W,H),flags=f),0,None))*255,np.clip(cv2.warpAffine(al,A,(W,H),flags=f),0,1)[...,None]
        # fumaca da chamine, que a fenda puxa depois de abrir
        t2=int(t*12)/12; sm=np.zeros((H,W,4),np.float32); lay,al=np.zeros((H,W,3),np.float32),np.zeros((H,W),np.float32)
        for n in range(-9,14):
            age=t2-n*0.42; 
            if not 0<age<3.4: continue
            r=np.random.default_rng(n+50); rad=0.007+0.0098*age; X=0.709+0.010*age+0.012*math.sin(age*1.7+n)+0.10*op*age*age*0.25; Y=0.583-0.058*age-0.02*op*age; f=1-ease((age-1.8)/1.6)
            for dx,dy,q in ((0,0,1),(0.75,0.15,0.72),(-0.72,0.2,0.68),(0.15,-0.6,0.7)):
                i,j=to_px(X+dx*rad,Y+dy*rad,W,H,cam); R=rad*q*H*z; p=(int(i*16),int(j*16)); cv2.circle(lay,p,int(R*16),(104.,112.,172.),-1,cv2.LINE_AA,4); cv2.circle(al,p,int(R*16),float(0.80*f),-1,cv2.LINE_AA,4)
            for dx,dy,q in ((-0.18,-0.2,0.78),(0.6,-0.02,0.5),(-0.8,0.05,0.44),(0.02,-0.75,0.5)): i,j=to_px(X+dx*rad,Y+dy*rad,W,H,cam); cv2.circle(lay,(int(i*16),int(j*16)),int(rad*q*H*z*16),(150.,160.,214.),-1,cv2.LINE_AA,4)
        img=img*(1-al[...,None])+lay*al[...,None]; p,a=plate('cena',cam); img=img*(1-a)+p*a
        cm=(1.1+(cx-1.1)*1.35,0.5+(cy-0.5)*1.35,1+(z-1)*1.35); p,a=plate('frente',cm); f=blur(np.dstack([p*0.62*a,a]),2.6*H/800*cm[2]); img=img*(1-f[...,3:])+f[...,:3]; g=img/255
        # neve no ar: cai devagar e depois sobe para a fenda
        r=np.random.default_rng(9); lay=np.zeros((H,W),np.float32); P=[]
        for n in range(230):
            bx,by=r.uniform(-0.1,2.3),r.uniform(0,1.1); vy=r.uniform(0.02,0.05); ph=r.uniform(0,6); sz=r.uniform(0.6,1.7); st=r.uniform(0.35,1.5); T=r.uniform(0.7,1.3); tx,ty=1.52+r.normal(0,0.02),r.uniform(0.15,0.55)
            def at(q):
                b=(bx+0.02*math.sin(q*1.3+ph),(by+vy*q)%1.1); 
                if q-s.CRACK<st or n%3==0: return (*b,1.0)
                u=min(1,(q-s.CRACK-st)/T); e=u*u; m=(lerp(b[0],tx,0.45)+0.10*math.sin(ph),lerp(b[1],ty,0.30)); return (1-e)**2*b[0]+2*e*(1-e)*m[0]+e*e*tx,(1-e)**2*b[1]+2*e*(1-e)*m[1]+e*e*ty,1-ease((u-0.75)/0.25)
            x1,y1,f=at(t); x0,y0,_=at(t-0.05); a_=to_px(x0,y0,W,H,cam); b_=to_px(x1,y1,W,H,cam)
            if abs(b_[1]-a_[1])<H*0.3: P.append((*a_,*b_,sz*H/800*z**0.5,0.75*f))
        dots(lay,P); g=g+(lay*0.8+blur(lay,2.5*H/800)*0.7)[...,None]*np.array([0.86,0.94,1.0],np.float32); g=bloom(g,H/720,0.40,0.45,0.62)
        if c>0:
            ax,ay=to_px(1.52,0.34,W,H,cam); ii,jj=np.meshgrid(np.arange(W,dtype=np.float32),np.arange(H,dtype=np.float32)); d=np.sqrt((ii-ax)**2+(jj-ay)**2)+1e-3; m=np.zeros((H,W),np.float32)
            for a0 in ceu.Rift.AT:
                e=c-a0
                if 0<e<0.9: m+=np.exp(-((d-e*1.55*H)/(0.055*H))**2)*0.014*H*(1-e/0.9)*(0.55+0.45*(a0>0.5))
            if m.max()>0.2: g=cv2.remap(g,ii-(ii-ax)/d*m,jj-(jj-ay)/d*m,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
            g=g+np.exp(-(d/(0.75*H))**1.3)[...,None]*np.array([0.62,0.50,1.0],np.float32)*(0.22*fl+0.07*op)
        return grade(g,0.38)
    # ---------------------------------------------------------------- a pagina parte
    def page(s,t):
        W,H=s.W,s.H; q=ease(t/2.4)*0.5+t/2.4*0.5; cam=(1.235+0.03*q,0.40-0.01*q,1.42+0.10*q); img,_=s.night(W,H,cam,t+6.0,1.0,9.0,3.0+t); g=img/255; k=H/720; f=s.frame('p3',t); z=1.05+0.11*q; F=push(np.dstack([f[...,:3]*f[...,3:],f[...,3]]),z,0.50,0.46,W,H); F=np.clip(F,0,1.2); ax,ay=to_px(1.52,0.30,W,H,cam); y,x=np.ogrid[0:H,0:W]; d=np.sqrt((x-ax)**2+((y-ay)*0.8)**2)/H; lit=np.exp(-(d/0.55)**1.4)
        g=g*(1-F[...,3:])+F[...,:3]; a=F[...,3]; edge=np.clip(a-cv2.warpAffine(blur(a,3*k),np.float32([[1,0,-3.2*k],[0,1,1.6*k]]),(W,H)),0,1); g+=(edge*(0.25+0.9*np.exp(-(d/0.8)**2)))[...,None]*np.array([0.85,0.92,1.0],np.float32)*1.35; g+=lit[...,None]*np.array([0.30,0.26,0.52],np.float32)*0.55
        if not hasattr(s,'f3'): s.f3=json.load(open(f'{s.root}/p3/faiscas.json'))
        def scr(p): return ((p[0]-0.5)*z+0.5+(0.5-0.50)*z)*W,((p[1]-0.46)*z+0.5)*H if 0.5/z<=0.46<=1-0.5/z else ((p[1]-min(1-0.5/z,max(0.5/z,0.46)))*z+0.5)*H
        r=np.random.default_rng(17); L=[np.zeros((H,W),np.float32) for _ in range(3)]; P=[[],[],[]]; more=[(1.75+0.6*r.random(),s.f3['mao'][0]+r.normal(0,0.006),s.f3['mao'][1]+r.normal(0,0.012)) for _ in range(46)]
        for n,(t0,px,py) in enumerate(s.f3['faiscas']+more):
            T=r.uniform(0.60,1.45); ph=r.uniform(0,6); sz=float(r.choice([0.7,0.9,1.2,1.9],p=[.35,.3,.23,.12])); tx,ty=to_px(1.52+r.normal(0,0.012),r.uniform(0.08,0.50),W,H,cam); bx,by=scr((px,py)); wob=r.uniform(-0.07,0.07)*H; mx,my=lerp(bx,tx,0.40)-r.uniform(-0.02,0.10)*H,lerp(by,ty,0.35)-r.uniform(-0.10,0.26)*H; u=(t-t0)/T
            if not 0<u<1: continue
            def at(u): e=u**1.5; w=math.sin(e*5+ph)*wob*(1-e)*e*2; return (1-e)**2*bx+2*e*(1-e)*mx+e*e*tx+w*0.5,(1-e)**2*by+2*e*(1-e)*my+e*e*ty+w
            a_,b_=at(max(0,u-0.055)),at(u); P[n%3].append((*a_,*b_,sz*k*(1-0.35*u),min(1,u*7)*(1-ease((u-0.8)/0.2))*(0.55+0.45*math.sin(u*19+ph)**2)))
        for l,p,c in zip(L,P,((0.55,1.0,0.82),(0.86,0.74,1.0),(1.0,0.93,0.70))): dots(l,p); g=g+(l*0.95+blur(l,4*k)*0.55+blur(l,16*k)*0.45)[...,None]*np.array(c,np.float32)
        g=bloom(g,k,0.45,0.45,0.62); wh=np.clip(ease((t-1.86)/0.54)*2.3-d*1.15,0,1)[...,None].astype(np.float32); g=grade(g,0.40); return 1-(1-g)*(1-wh*np.array([0.94,0.92,1.0],np.float32))*(1-wh*0.6)
    # ---------------------------------------------------------------- a mochila
    def bag(s,t):
        W,H=s.W,s.H
        if not hasattr(s,'mo'): s.mo=manha.Morning(max(500,H*1.05)); s.l4=json.load(open(f'{s.root}/p4/lugares.json'))
        f=s.frame('p4',t); h,w=f.shape[:2]; k=H/720; q=ease(t/3.8)*0.6+t/3.8*0.4; z=1.0+0.13*q; bx,by=0.555,0.56; cam=(1.1,0.5,1.0); img=np.empty((h,w,3),np.float32); s.mo.sky(img,t,cam); g=img/255; a=f[...,3:]; g=g*(1-a)+f[...,:3]*a
        # sombra da copa no tronco e no capim, e a copa por cima
        c2=manha.Plate.__new__(manha.Plate); lf=s.mo.lf; i,j=to_px(lf.b[0],lf.b[1]+0.13,w,h,cam); sc=h/lf.D; sh=cv2.warpAffine(s.mo.shade,np.float32([[sc,0,i],[0,sc,j]]),(w,h),flags=cv2.INTER_AREA); g*=1-(sh[...,None]*a)*np.array([0.52,0.42,0.30],np.float32); g=g*255; s.mo.canopy(g,t,cam); g/=255
        y,x=np.ogrid[0:h,0:w]; sun=np.exp(-(((x/w-0.02)/0.55)**2+((y/h+0.05)/0.75)**2)); g=g+sun[...,None]*np.array([0.11,0.085,0.02],np.float32)+s.mo.rays(t,w,h,cam)[...,None]*np.array([0.095,0.085,0.045],np.float32)
        # a luz que cai, as faiscas em volta e o sopro quando ela entra
        way=s.l4['caminho']; at=lambda t_: (np.interp(t_,[p[0] for p in way],[p[1] for p in way])*w,np.interp(t_,[p[0] for p in way],[p[2] for p in way])*h); kk=h/720; L=np.zeros((h,w),np.float32); P=[]; r=np.random.default_rng(23); px,py=at(t); orb=(1-ease((t-0.78)/0.30))*ease(t/0.2)
        for n in range(150):
            t0=r.uniform(0,2.6); T=r.uniform(0.35,0.8); u=(t-t0)/T; ox,oy=r.normal(0,0.016)*h,r.normal(0,0.016)*h; vx,vy=r.uniform(-0.03,0.03)*h,r.uniform(-0.02,0.07)*h; sz=r.uniform(0.8,2.0)
            if 0<u<1: x0,y0=at(t0); P.append((x0+ox+vx*u*0.93,y0+oy+vy*u*0.93,x0+ox+vx*u,y0+oy+vy*u,sz*kk,(1-u)*0.95))
        mx,my=s.l4['boca'][0]*w,s.l4['boca'][1]*h
        for n in range(46):
            a_=r.uniform(-math.pi,0); sp=r.uniform(0.07,0.24)*h; T=r.uniform(0.45,0.95); u=(t-2.84)/T; sz=r.uniform(1.0,2.3)
            if 0<u<1: e=1-(1-u)**2.4; e0=1-(1-max(0,u-0.06))**2.4; P.append((mx+math.cos(a_)*sp*e0*1.3,my+math.sin(a_)*sp*e0+0.05*h*u*u,mx+math.cos(a_)*sp*e*1.3,my+math.sin(a_)*sp*e+0.05*h*u*u,sz*kk,1-u))
        dots(L,P); O,ST=np.zeros((h,w),np.float32),np.zeros((h,w),np.float32)
        if orb>0:
            q_=(6.2+0.9*math.sin(t*21))*kk*orb; cv2.circle(O,(int(px*16),int(py*16)),int(q_*16)+8,1.0,-1,cv2.LINE_AA,4)
            for a_,l_ in ((0.12+t*0.35,8.5),(0.12+t*0.35+math.pi/2,8.5),(0.12+t*0.35+math.pi/4,4.2),(0.12+t*0.35+3*math.pi/4,4.2)):
                c_,s_=math.cos(a_),math.sin(a_); cv2.fillPoly(ST,[np.round(np.array([(px+c_*q_*l_,py+s_*q_*l_),(px-s_*q_*0.42,py+c_*q_*0.42),(px-c_*q_*l_,py-s_*q_*l_),(px+s_*q_*0.42,py-c_*q_*0.42)])*16).astype(np.int32)],1.0,cv2.LINE_AA,4)
        flash=math.exp(-((t-0.92)/0.13)**2); inn=ease((t-1.72)/0.36)*(1-ease((t-2.72)/0.18))+0.9*math.exp(-max(0,t-2.86)*2.6)*(t>=2.86); d=np.sqrt((x-px)**2+(y-py)**2)/kk; dm=np.sqrt(((x-mx)/1.5)**2+(y-my)**2)/kk; on=1-ease((t-2.45)/0.3)
        g=g*(1-(np.exp(-(d/115)**1.6)*0.42*orb)[...,None]*np.array([1.0,0.35,0.55],np.float32)); g=g+(L+blur(L,4*kk)*1.3)[...,None]*np.array([1.0,1.0,0.80],np.float32)+(O+ST*0.95+blur(ST,2.2*kk)*0.7+blur(O,7*kk)*1.7)[...,None]*np.array([0.95,1.0,0.90],np.float32); g+=(np.exp(-(d/62)**1.2)*(0.46*orb+0.80*flash+0.22*on)+np.exp(-(dm/70)**1.3)*0.50*inn)[...,None]*np.array([0.60,1.0,0.80],np.float32)
        g=bloom(g,kk,0.16,0.16,0.86); g=push(g,z,bx,by,W,H); g=grade(g,0.26,0.5,0.5); wh=1-ease(t/0.55); g=1-(1-g)*(1-wh); return g*(1-ease((t-3.28)/0.46))
    def at(s,T):
        for n,fn in enumerate((s.desk,s.sky,s.page,s.bag)):
            if T<CUTS[n+1]-1e-6: return fn(T-CUTS[n])
        return np.zeros((s.H,s.W,3),np.float32)
if __name__=='__main__':
    root,out,W,H=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); a=float(sys.argv[5]) if len(sys.argv)>5 else 0; b=float(sys.argv[6]) if len(sys.argv)>6 else CUTS[-1]; cv2.setNumThreads(2); F=Film(root,W,H,int(sys.argv[7]) if len(sys.argv)>7 else 1)
    if out.endswith('/'):
        os.makedirs(out,exist_ok=True)
        for T in map(float,sys.argv[8].split(',')): cv2.imwrite(f'{out}{T:06.3f}.png',(np.clip(F.at(T),0,1)*255+0.5).astype(np.uint8)[...,::-1])
        sys.exit()
    p=subprocess.Popen(['ffmpeg','-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','-','-c:v','ffv1','-pix_fmt','bgr0',out],stdin=subprocess.PIPE)
    grain=np.random.default_rng(1).uniform(0,1,(H,W,1)).astype(np.float32)      # sempre o mesmo: tira as faixas dos degrades sem pesar no video
    for i in range(int(round(a*FPS)),int(round(b*FPS))): p.stdin.write(np.clip(F.at(i/FPS)*255+grain,0,255).astype(np.uint8).tobytes())
    p.stdin.close(); p.wait(); print('feito',out)
