# A manha do ultimo plano, pintada em numpy: ceu, nuvens, morros, copa da arvore e raios de sol. Mesmas coordenadas de ceu.py.
import numpy as np, cv2, math
import ceu
from ceu import WIDE,to_px,ease
class Plate:
    """Uma camada pintada uma vez so (RGB e alfa), maior que o quadro, que a camera percorre."""
    def __init__(s,x0,y0,x1,y1,D): s.b=(x0,y0,x1,y1); s.D=D; s.w,s.h=int((x1-x0)*D),int((y1-y0)*D); s.c=np.zeros((s.h,s.w,3),np.float32); s.a=np.zeros((s.h,s.w),np.float32)
    def px(s,P): return np.round((np.asarray(P,np.float64)-np.array(s.b[:2]))*s.D*16).astype(np.int32)
    def fill(s,P,col,a=1.0): q=[s.px(P)]; cv2.fillPoly(s.c,q,tuple(float(v) for v in col),cv2.LINE_AA,4); cv2.fillPoly(s.a,q,float(a),cv2.LINE_AA,4)
    def disc(s,x,y,r,col): c=tuple(int(v) for v in s.px((x,y))); cv2.circle(s.c,c,int(r*s.D*16),tuple(float(v) for v in col),-1,cv2.LINE_AA,4); cv2.circle(s.a,c,int(r*s.D*16),1.0,-1,cv2.LINE_AA,4)
    def put(s,img,cam,dx=0,dy=0,sway=None):
        H,W=img.shape[:2]; i,j=to_px(s.b[0]+dx,s.b[1]+dy,W,H,cam); k=H*cam[2]/s.D; A=np.float32([[k,0,i],[0,k,j]]); f=cv2.INTER_AREA if k<1 else cv2.INTER_LINEAR; pre=np.dstack([s.c*s.a[...,None],s.a]) if not hasattr(s,'pre') else s.pre; s.pre=pre; q=cv2.warpAffine(pre,A,(W,H),flags=f)
        if sway is not None: q=cv2.remap(q,sway[0],sway[1],cv2.INTER_LINEAR)
        img*=(1-q[...,3:]); img+=q[...,:3]; return q[...,3]
def cloud(P,x,y,s,seed):
    r=np.random.default_rng(seed); D=P.D; h,w=P.a.shape; B=[(x+s*q*0.62,y-s*(0.10+0.20*math.exp(-(q/0.55)**2))*r.uniform(0.7,1.25)+0.02*s,s*(0.11+0.13*math.exp(-(q/0.6)**2))*r.uniform(0.8,1.2)) for q in np.linspace(-1,1,13)]; m=np.zeros((h,w),np.float32)
    def blob(dx,dy,k):
        q=np.zeros((h,w),np.float32)
        for a,b,c in B: cv2.circle(q,tuple(int(v) for v in P.px((a+dx,b+dy))),int(c*k*D*16),1.0,-1,cv2.LINE_AA,4)
        q[int((y-P.b[1])*D):]=0; return q
    m=blob(0,0,1.0); mid=blob(-0.030*s,-0.055*s,0.92)*m; hi=blob(-0.060*s,-0.115*s,0.76)*m; c=np.array((166,190,230),np.float32); c=c+(np.array((214,229,247),np.float32)-c)*mid[...,None]; c=c+(np.array((255,253,246),np.float32)-c)*hi[...,None]; P.c[:]=P.c*(1-m[...,None])+c*m[...,None]; P.a[:]=np.maximum(P.a,m)
def leaves(P,blobs,seed,size=0.017):
    """Copa: folhas em cinco tons, das escuras atras para as que pegam sol em cima, a esquerda."""
    r=np.random.default_rng(seed); T=[(34,86,60),(48,114,66),(72,146,74),(112,182,84),(158,208,104)]; sub=[[(x+R*r.uniform(-0.62,0.30),y+R*r.uniform(-0.62,0.12),R*r.uniform(0.20,0.36)) for _ in range(6)] for x,y,R in blobs]
    for tone,cover,off,many in ((0,1.06,0.0,1.0),(1,0.96,0.08,1.0),(2,0.80,0.20,0.72),(3,1.0,0,0.62),(4,0.72,0,0.30)):
        for (x,y,R),patches in zip(blobs,sub):
            for _ in range(int(150*(R/0.13)**2*many)):
                a=r.uniform(0,math.tau)
                if tone<3: q=math.sqrt(r.random())*R*cover; cx,cy=x+q*math.cos(a)-off*R*0.42,y+q*math.sin(a)*0.80-off*R*0.50
                else: X_,Y_,R_=patches[int(r.integers(6))]; q=math.sqrt(r.random())*R_*cover; cx,cy=X_+q*1.25*math.cos(a)-(0.02 if tone==4 else 0)*R,Y_+q*0.75*math.sin(a)-(0.06 if tone==4 else 0)*R
                t=r.uniform(0,math.tau); L=size*r.uniform(0.7,1.25); w=L*0.42; ca,sa=math.cos(t),math.sin(t); pts=[(q_*L,w*math.sin(math.pi*(q_+1)/2)*sg) for sg in (1,-1) for q_ in (np.linspace(-1,1,6) if sg>0 else np.linspace(1,-1,6)[1:-1])]
                P.fill([(cx+u*ca-v*sa,cy+u*sa+v*ca) for u,v in pts],tuple(c*r.uniform(0.94,1.06) for c in T[tone]))
    e=cv2.dilate(P.a,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(5,5))); m=(e-P.a)[...,None]; P.c[:]=P.c*(1-m)+np.array((20,46,44),np.float32)*m; P.a[:]=e
class Morning:
    def __init__(s,D=900):
        s.cl=Plate(-0.5,-0.05,2.9,0.62,D)
        for k,(x,y,z) in enumerate(((0.42,0.40,0.42),(1.22,0.30,0.30),(-0.18,0.24,0.26),(2.0,0.44,0.36),(2.62,0.26,0.30),(0.98,0.50,0.20))): cloud(s.cl,x,y,z,40+k)
        s.hi=Plate(-0.4,0.40,2.6,1.05,D); X=np.linspace(-0.4,2.6,400); r=np.random.default_rng(3)
        for base,am,f,ph,c1,c2,trees in ((0.60,0.040,3.1,0.3,(158,196,214),(176,212,222),0),(0.655,0.034,4.0,2.0,(128,184,168),(150,202,176),70),(0.70,0.026,5.2,4.1,(104,172,122),(126,192,130),46)):
            Y=lambda x: base+am*np.sin(x*f+ph)+am*0.4*np.sin(x*f*2.7+ph*2)
            for _ in range(trees):
                x=r.uniform(-0.4,2.6); R=r.uniform(0.008,0.019)*(1 if trees==70 else 1.35); yy=float(Y(x))
                for dx,dy,q in ((0,0,1),(0.8,0.25,0.7),(-0.8,0.3,0.7)): s.hi.disc(x+dx*R,yy-R*0.55+dy*R,R*q,tuple(v*0.86 for v in c1))
                s.hi.disc(x-0.25*R,yy-R*0.85,R*0.6,c1)
            s.hi.fill(np.stack([np.r_[X,2.6,-0.4],np.r_[Y(X),1.05,1.05]],1),c1); top=Y(X); s.hi.fill(np.stack([np.r_[X,X[::-1]],np.r_[top,(top+0.018+0.010*np.sin(X*17))[::-1]]],1),c2)
        s.lf=Plate(1.02,-0.30,2.55,0.52,D); leaves(s.lf,[(1.36,-0.03,0.13),(1.52,0.03,0.15),(1.70,-0.02,0.16),(1.86,0.05,0.16),(2.02,0.02,0.16),(2.18,0.08,0.17),(2.34,0.05,0.16),(1.24,-0.08,0.10),(1.62,0.13,0.10),(2.10,0.18,0.11),(2.27,0.20,0.11),(1.43,0.09,0.07)],9)
        s.shade=cv2.GaussianBlur(s.lf.a,(0,0),D*0.02)
    def sky(s,img,t,cam):
        H,W=img.shape[:2]; x,y=ceu.coords(W,H,cam); a,b=np.array([92,164,226],np.float32),np.array([214,236,236],np.float32); q=np.clip((y+0.05)/0.72,0,1)**1.1; img[:]=(a+(b-a)*q[:,None])[:,None]; g=np.exp(-(((x[None]-0.10)/0.75)**2+((y[:,None]+0.02)/0.62)**2)); img+=g[...,None]*np.array([44,34,8],np.float32); s.cl.put(img,cam,0.012*t); s.hi.put(img,cam)
    def rays(s,t,W,H,cam):
        """Feixes de sol, da esquerda de cima (0 a 1)."""
        x,y=ceu.coords(W//4,H//4,cam); X,Y=np.meshgrid(x,y); a=np.arctan2(Y+0.55,X+0.35); d=np.hypot(Y+0.55,X+0.35); q=(0.5+0.5*np.sin(a*23+0.15*t))*(0.5+0.5*np.sin(a*41-0.1*t+1)); return cv2.resize((np.clip(q*1.6-0.35,0,1)*np.exp(-((d-0.8)/0.9)**2)).astype(np.float32),(W,H),interpolation=cv2.INTER_LINEAR)
    def canopy(s,img,t,cam):
        H,W=img.shape[:2]; ii,jj=np.meshgrid(np.arange(W,dtype=np.float32),np.arange(H,dtype=np.float32)); k=H*cam[2]/872; w=(ii+3.2*k*np.sin(ii/(95*k)+t*1.7)+1.5*k*np.sin(jj/(40*k)+t*2.6),jj+2.4*k*np.sin(ii/(70*k)+t*1.9+1)); s.lf.put(img,cam,0,0,w)
