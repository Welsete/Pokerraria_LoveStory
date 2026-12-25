# Acabamento: brilho do lampiao e da janela, poeira na luz, cantos escuros. E a comparacao com o rascunho do jogo.
import sys, cv2, numpy as np
im=cv2.imread(sys.argv[1]).astype(np.float32)/255; H,W=im.shape[:2]; k=W/1280
def blur(a,r): 
    q=cv2.resize(a,(W//4,H//4),interpolation=cv2.INTER_AREA); return cv2.resize(cv2.GaussianBlur(q,(0,0),r*k/4),(W,H),interpolation=cv2.INTER_LINEAR)
y,x=np.mgrid[0:H,0:W].astype(np.float32); lx,ly=980*k,490*k; d=np.hypot(x-lx,y-ly)/k
hi=np.clip(im-0.55,0,1); g=im+blur(hi,10)*0.55+blur(hi,34)*0.55
halo=np.exp(-(d/150)**1.25)*0.30+np.exp(-(d/430)**2)*0.13; g+=halo[...,None]*np.array([0.20,0.55,1.0],np.float32)
wx=np.exp(-(((x/k-720)/230)**2+((y/k-170)/190)**2))*0.055; g+=wx[...,None]*np.array([1.0,0.95,0.45],np.float32)
r=np.random.default_rng(6); du=np.zeros((H,W),np.float32)
for _ in range(70):
    a,b=r.uniform(0,6.28),r.uniform(60,430); px,py=lx+math_cos(a)*b*k if False else lx+np.cos(a)*b*k,ly+np.sin(a)*b*0.72*k; cv2.circle(du,(int(px),int(py)),max(1,int(r.choice([1,1,1,2])*k)),float(r.uniform(0.15,0.6)*np.exp(-b/330)),-1,cv2.LINE_AA)
g+=(du+blur(du,3)*0.8)[...,None]*np.array([0.45,0.78,1.0],np.float32)
v=np.clip(np.hypot((x/W-0.56)/0.78,(y/H-0.52)/0.80),0,1.3); g*=(1-0.42*np.clip(v-0.35,0,1)**1.6)[...,None]
g=np.clip(g,0,1); g=g*0.94+(g*g*(3-2*g))*0.06; cv2.imwrite(sys.argv[2],(g*255).astype(np.uint8))
