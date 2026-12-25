# O ceu da LoveStory pintado em numpy: estrelas, cortinas de aurora que andam, montanhas e a fenda que racha o ceu.
# As cores e as cortinas sao as da janela do quadro aprovado. Coordenadas de tela: x de 0 a 2.2 e y de 0 a 1 (y para baixo).
import numpy as np, cv2, math
WIDE=2.2
def ease(t): t=min(1.0,max(0.0,t)); return t*t*(3-2*t)
def coords(W,H,cam=(1.1,0.5,1.0)):
    cx,cy,z=cam; x=cx+((np.arange(W,dtype=np.float32)+0.5)/W-0.5)*WIDE/z; y=cy+((np.arange(H,dtype=np.float32)+0.5)/H-0.5)/z; return x,y
def to_px(X,Y,W,H,cam): cx,cy,z=cam; return ((X-cx)*z/WIDE+0.5)*W,((Y-cy)*z+0.5)*H
def curtain(img,x,y,c,tall,ray,col,edge,gain,thin):
    """Uma cortina de luz que sobe da linha c. gain pode mudar ao longo de x (ate onde ela ja se espalhou)."""
    up=np.clip((c-y[:,None])/tall,0,1); a=(y[:,None]<c)*np.exp(-up*2.6)*(1-up)*ray*gain
    img*=(1-a[...,None]*0.75); img+=np.array(col,np.float32)*a[...,None]*1.15; line=np.exp(-((y[:,None]-c)/thin)**2)*gain; img+=np.array(edge,np.float32)*line[...,None]*0.75
def rays(x,ph,t,f): return 0.62+0.38*np.sin(x*f+3*np.sin(x*f*0.22+ph+t*0.35)+ph+t*0.7)*np.sin(x*f*0.39+ph*2-t*0.45)
BANDS=((0.36,0.05,5.0,0.4,0.42,(150,96,232),(236,214,255),0.75,0.30),(0.55,0.06,6.2,2.1,0.40,(70,214,166),(214,255,232),1.0,0.42),(0.70,0.035,7.5,4.0,0.22,(60,170,170),(170,240,225),0.6,0.55))
def aurora(img,x,y,t,power,reach=9.0,wide=1.0,scale=1.0,top=0.0,bands=BANDS):
    """x de 0 a wide em unidades da janela. reach: ate onde ela ja se espalhou, da esquerda para a direita."""
    for base,amp,fr,ph,tall,col,edge,g,sp in bands:
        w=t*sp; c=top+scale*(base+amp*np.sin(x*fr+ph+w)+amp*0.45*np.sin(x*fr*2.3+ph*1.7-w*1.3)+amp*0.2*np.sin(x*fr*5.1+ph+w*1.8))
        front=np.clip((reach*1.35-x/wide)/0.35,0,1); curtain(img,x,y,c,tall*scale*(0.8+0.2*np.sin(x*3.1+ph+w)),rays(x,ph,t,95),col,edge,g*power*front,0.006*scale)
class Stars:
    def __init__(s,seed,n,x0,x1,y0,y1): r=np.random.default_rng(seed); s.p=np.stack([r.uniform(x0,x1,n),y0+(y1-y0)*r.random(n)**1.15,r.choice([1,1,1,1.7],n),r.uniform(0.45,1,n),r.uniform(0,6.28,n),r.uniform(1.5,4.5,n)],1)
    def draw(s,img,t,W,H,cam,size=1.0):
        lay=np.zeros(img.shape[:2],np.float32)
        for X,Y,r,b,ph,sp in s.p:
            i,j=to_px(X,Y,W,H,cam)
            if -4<i<W+4 and -4<j<H+4: cv2.circle(lay,(int(i*16),int(j*16)),int(r*size*16),float(b*(0.72+0.28*math.sin(t*sp+ph))),-1,cv2.LINE_AA,4)
        img+=lay[...,None]*np.array([235,238,255],np.float32)
def window(t,power,W=900,H=728):
    """A vista da janela da escrivaninha (RGB, 0 a 255)."""
    x,y=coords(W,H,(0.5*WIDE,0.5,1.0)); x=x/WIDE; img=np.empty((H,W,3),np.float32); top=np.array([14,12,46],np.float32); low=np.array([44,58,118],np.float32); img[:]=(top+(low-top)*(y[:,None]**1.3))[:,None]
    r=np.random.default_rng(4)
    for k in range(420):
        px,py=r.integers(0,1200)/1200,r.random()**1.2*0.85; s=r.choice([1,1,1,2]); b=r.uniform(120,255)*(0.8+0.2*math.sin(t*(1.5+k%5*0.6)+k)); cv2.circle(img,(int(px*W*16),int(py*H*16)),int(s*0.8*16),(float(b*0.97),float(b*0.97),float(min(255,b*1.05))),-1,cv2.LINE_AA,4)
    if power>0: aurora(img,x,y,t+3,power,power*1.15,1.0)
    for k,(h,c) in enumerate(((0.80,(30,34,78)),(0.88,(20,24,58)))): rr=h+0.03*np.sin(x*7+k*2)+0.015*np.sin(x*19+k); m=np.clip((y[:,None]-rr)*H/2,0,1)[...,None]; img=img*(1-m)+np.array(c,np.float32)*m
    return img
# ---------- montanhas com neve, ao longe
def poly(img,P,col,W,H,cam):
    P=np.asarray(P,np.float64); i,j=to_px(P[:,0],P[:,1],W,H,cam); cv2.fillPoly(img,[np.round(np.stack([i,j],1)*16).astype(np.int32)],tuple(float(c) for c in col),cv2.LINE_AA,4)
def peak(img,ax,ay,wl,wr,base,cols,seed,W,H,cam,snow=0.5):
    """Uma montanha: lado claro, lado na sombra e o topo de neve. cols: pedra clara, pedra escura, neve clara, neve escura."""
    r=np.random.default_rng(seed); n=9; v=np.linspace(0,1,n); h=base-ay
    def side(w,s): q=v**1.12*w*(1+r.uniform(-0.10,0.10,n)); q[0]=0; return np.stack([ax+s*q,ay+h*v],1)
    L,R=side(wl,-1),side(wr,1); z=np.where(np.arange(n)%2==0,1,-1)*r.uniform(0.01,0.05,n)*h; z[0]=0; M=np.stack([ax+z+0.10*h*v*r.uniform(-1,1),ay+h*v],1)
    poly(img,np.concatenate([L,R[::-1]]),cols[0],W,H,cam); poly(img,np.concatenate([M,R[::-1]]),cols[1],W,H,cam)
    def at(P,q): return np.array([np.interp(q,v,P[:,0]),np.interp(q,v,P[:,1])])
    def teeth(A,B,k):
        out=[]
        for q in range(k*2+1): p=A+(B-A)*min(1,max(0,(q+(r.uniform(-0.35,0.35) if 0<q<k*2 else 0))/(k*2))); out.append(p+np.array([0,(r.uniform(0.05,0.20) if q%2 else r.uniform(-0.09,0.0))*h]))
        return out
    top=[at(L,q) for q in np.linspace(0,snow,6)]; mid=[at(M,q) for q in np.linspace(0,snow*1.05,6)]; rig=[at(R,q) for q in np.linspace(0,snow*0.92,6)]
    poly(img,top+teeth(top[-1],mid[-1],max(2,int(wl/0.12)))[1:]+mid[::-1],cols[2],W,H,cam); poly(img,mid+teeth(mid[-1],rig[-1],max(2,int(wr/0.12)))[1:]+rig[::-1],cols[3],W,H,cam)
def mountains(img,W,H,cam,glow):
    """glow: cor (RGB) que a aurora poe na neve."""
    g=np.asarray(glow,np.float32); far=((48,60,120),(34,42,94),np.array((138,152,208))+g,np.array((78,90,156))+g*0.5); near=((33,42,90),(23,29,68),np.array((104,120,182))+g*0.9,np.array((56,68,132))+g*0.4)
    for ax,ay,wl,wr,sd in ((0.10,0.60,0.34,0.30,1),(1.95,0.585,0.36,0.34,2),(0.98,0.63,0.30,0.26,3),(2.32,0.64,0.30,0.3,9),(0.50,0.535,0.36,0.34,4),(1.52,0.555,0.38,0.36,5)): peak(img,ax,ay,wl,wr,0.88,far,sd,W,H,cam,0.46)
    for ax,ay,wl,wr,sd in ((-0.10,0.70,0.4,0.36,11),(0.78,0.715,0.34,0.32,12),(2.10,0.695,0.38,0.36,13),(1.22,0.735,0.30,0.30,14),(0.28,0.745,0.28,0.28,15),(1.68,0.74,0.30,0.28,16)): peak(img,ax,ay,wl,wr,0.95,near,sd,W,H,cam,0.38)
# ---------- a fenda
class Rift:
    """Uma rachadura de vidro no ceu, de (x,y0) a (x,y1), com ramos. Abre em quatro estalos."""
    AT=(0,0.24,0.42,0.6)
    def __init__(s,x,y0,y1,seed=5,width=0.019):
        r=np.random.default_rng(seed); n=13; v=np.r_[0,np.linspace(0.085,0.915,n-2)+r.uniform(-0.024,0.024,n-2),1]; zig=np.where(np.arange(n)%2==0,1,-1)*r.choice([0.10,0.22,0.36,0.55,0.74],n)*(y1-y0)/n; zig[[0,-1]]=0; lean=0.035*np.sin(v*3.6+0.5)
        s.c=np.stack([x+zig+lean,y0+(y1-y0)*v],1); s.x,s.y0,s.y1=x,y0,y1; p=np.sin(np.pi*v)**0.9; s.l=width*p*r.uniform(0.45,1.25,n); s.r=width*p*r.uniform(0.45,1.25,n); s.arms=[]
        def arm(p,a,L,th,need,depth):
            pts=[np.array(p)]
            for q in range(int(r.integers(3,5))): a+=r.uniform(-0.38,0.38); pts.append(pts[-1]+np.array([math.cos(a),math.sin(a)])*L*r.uniform(0.7,1.3)*0.88**q)
            s.arms.append((np.array(pts),th,need))
            if depth and r.random()<0.75: k=int(r.integers(1,len(pts)-1)); arm(pts[k],a+r.choice([-1,1])*r.uniform(0.5,0.9),L*0.62,th*0.55,min(3,need+1),depth-1)
        for k,q in enumerate((0.13,0.22,0.30,0.38,0.47,0.55,0.63,0.72,0.80,0.90)):
            d=1 if k%2 else -1; p=[np.interp(q,v,s.c[:,0]),np.interp(q,v,s.c[:,1])]; tilt=(q-0.5)*2.3+r.uniform(-0.25,0.25); arm(p,tilt if d>0 else math.pi-tilt,r.uniform(0.036,0.060),r.uniform(0.0016,0.0031),1+(k*2)%3,1)
        # os cacos: celulas em volta da fenda, desenhadas uma vez so num retangulo do ceu
        from scipy.spatial import Voronoi
        s.box=(x-0.46,y0-0.14,x+0.46,y1+0.12); D=1500; w,h=int((s.box[2]-s.box[0])*D),int((s.box[3]-s.box[1])*D); m=150; seeds=np.concatenate([np.stack([x+0.035*np.sin(3)+r.normal(0,0.13,m),r.uniform(y0-0.06,y1+0.05,m)],1),np.stack([r.uniform(s.box[0]-0.2,s.box[2]+0.2,60),r.uniform(s.box[1]-0.2,s.box[3]+0.2,60)],1)])
        V=Voronoi(np.concatenate([seeds,[[-9,-9],[9,-9],[9,9],[-9,9]]])); s.ox=np.zeros((h,w),np.float32); s.oy=s.ox.copy(); s.lu=s.ox.copy(); s.ed=s.ox.copy(); off=r.normal(0,0.0075,(len(seeds),2)); lum=r.uniform(-1,1,len(seeds)); Q=lambda P: np.round((np.asarray(P)-np.array(s.box[:2]))*D*16).astype(np.int32)
        for k in range(len(seeds)):
            reg=V.regions[V.point_region[k]]
            if reg and -1 not in reg: P=[Q(V.vertices[reg])]; cv2.fillPoly(s.ox,P,float(off[k,0]),cv2.LINE_8,4); cv2.fillPoly(s.oy,P,float(off[k,1]),cv2.LINE_8,4); cv2.fillPoly(s.lu,P,float(lum[k]),cv2.LINE_8,4)
        for (a,b) in V.ridge_vertices:
            if a>=0 and b>=0 and np.abs(V.vertices[[a,b]]).max()<5: cv2.line(s.ed,tuple(int(q) for q in Q(V.vertices[a])),tuple(int(q) for q in Q(V.vertices[b])),1.0,2,cv2.LINE_AA,4)
        gx,gy=np.meshgrid(np.linspace(s.box[0],s.box[2],w,dtype=np.float32),np.linspace(s.box[1],s.box[3],h,dtype=np.float32)); d=np.sqrt(((gx-x)/0.17)**2+(np.maximum(0,np.maximum(y0+0.05-gy,gy-y1+0.05))/0.10)**2); s.near=np.clip(1.25-d,0,1)**1.2; s.near[[0,-1]]=0; s.near[:,[0,-1]]=0
    def state(s,c):
        k=-1;fl=0.0
        for i,a in enumerate(s.AT):
            if c>=a: k=i; fl=max(0.0,1-(c-a)/0.42)
        return k,fl
    def shape(s,k,W,H,cam,grow=1.0):
        """Mascara do miolo branco (0 a 1) no estagio k."""
        m=np.zeros((H,W),np.float32); op=(0.30,0.55,0.78,1.0)[k]*grow; n=len(s.c); mid=(n-1)/2; span=(0.42,0.68,0.88,1.0)[k]; a,b=int(math.floor(mid-span*mid)),int(math.ceil(mid+span*mid)); px=lambda P: np.stack(to_px(P[:,0],P[:,1],W,H,cam),1)
        def fill(P): cv2.fillPoly(m,[np.round(px(P)*16).astype(np.int32)],1.0,cv2.LINE_AA,4)
        C=s.c[a:b+1]; l,r=s.l[a:b+1]*op,s.r[a:b+1]*op; l[[0,-1]]=0; r[[0,-1]]=0; fill(np.concatenate([C-np.stack([l,0*l],1),(C+np.stack([r,0*r],1))[::-1]]))
        for pts,th,need in s.arms:
            if k<need: continue
            P=pts[:max(2,int(round(len(pts)*min(1.0,(k-need+1)*0.65))))]; tw=th*(0.6+0.4*op)*np.linspace(1,0.0,len(P))**0.8; d=np.gradient(P,axis=0); nn=np.stack([-d[:,1],d[:,0]],1); nn/=np.linalg.norm(nn,axis=1)[:,None]+1e-9; fill(np.concatenate([P+nn*tw[:,None],(P-nn*tw[:,None])[::-1]]))
        return m
    def glass(s,img,W,H,cam,k,fl,t):
        """O ceu em volta vira vidro quebrado: cada caco mostra o ceu um pouco fora do lugar, com a borda acesa."""
        if k<1: return img
        h,w=s.ox.shape; i0,j0=to_px(s.box[0],s.box[1],W,H,cam); i1,j1=to_px(s.box[2],s.box[3],W,H,cam); A=np.array([[(i1-i0)/w,0,i0],[0,(j1-j0)/h,j0]],np.float32); put=lambda q: cv2.warpAffine(q,A,(W,H),flags=cv2.INTER_AREA if (i1-i0)<w else cv2.INTER_LINEAR)
        p=(0,0.35,0.7,1.0)[k]*(1+0.5*fl)*(0.93+0.07*math.sin(t*2.2)); near=put(s.near); on=np.clip(near*1.8,0,1)*p*H*cam[2]; ii,jj=np.meshgrid(np.arange(W,dtype=np.float32),np.arange(H,dtype=np.float32))
        out=cv2.remap(img,ii+put(s.ox)*on,jj+put(s.oy)*on,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT); out*=(1+0.22*put(s.lu)*p*near)[...,None]; out+=(put(s.ed)*near**1.2*p*(0.50+0.8*fl))[...,None]*np.array([190,214,255],np.float32); return out
    def draw(s,img,W,H,cam,c,t):
        k,fl=s.state(c)
        if k<0: return img,0.0
        img=s.glass(img,W,H,cam,k,fl,t); m=s.shape(k,W,H,cam,1+0.35*fl); z=H*cam[2]/872; pulse=0.85+0.12*math.sin(t*2.6)+0.55*fl
        def blur(a,r): q=cv2.resize(a,(max(1,W//8),max(1,H//8)),interpolation=cv2.INTER_AREA); return cv2.resize(cv2.GaussianBlur(q,(0,0),max(0.4,r*z/8)),(W,H),interpolation=cv2.INTER_LINEAR)
        img+=blur(m,75)[...,None]*np.array([150,96,255],np.float32)*2.9*pulse+blur(m,20)[...,None]*np.array([130,170,255],np.float32)*0.95*pulse
        def shift(a,d): return cv2.warpAffine(a,np.float32([[1,0,d],[0,1,0]]),(W,H),flags=cv2.INTER_LINEAR)
        sh=2.6*z; e=max(1,int(round(1.2*z))); fat=cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*e+1,2*e+1)))
        for a,c_ in ((shift(fat,-sh),(170,112,255)),(shift(fat,sh),(96,232,200))): img=img*(1-a[...,None])+a[...,None]*np.array(c_,np.float32)
        return img*(1-m[...,None])+m[...,None]*np.array([255,255,255],np.float32),fl
