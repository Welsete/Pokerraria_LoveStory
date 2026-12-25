# O ceu com aurora que aparece na janela (pintura original, feita em numpy)
import numpy as np, cv2
W,H=1200,900; rng=np.random.default_rng(4)
y,x=np.mgrid[0:H,0:W].astype(np.float32); y/=H; x/=W
top=np.array([14,12,46],np.float32); low=np.array([44,58,118],np.float32)
img=top+(low-top)*(y[...,None]**1.3)
for _ in range(420):
    px,py=rng.integers(0,W),int(H*rng.random()**1.2*0.85); s=rng.choice([1,1,1,2]); b=rng.uniform(120,255)
    cv2.circle(img,(int(px),py),int(s),(float(b),float(b*0.97),float(min(255,b*1.05))),-1,cv2.LINE_AA)
def curtain(base,amp,freq,ph,tall,col,edge,gain):
    global img
    c=base+amp*np.sin(x*freq+ph)+amp*0.45*np.sin(x*freq*2.3+ph*1.7)+amp*0.2*np.sin(x*freq*5.1+ph)
    ray=0.62+0.38*np.sin(x*95+3*np.sin(x*21+ph)+ph)*np.sin(x*37+ph*2)
    up=np.clip((c-y)/tall,0,1); on=(y<c)
    a=on*np.exp(-up*2.6)*(1-up)*ray*gain
    img=img*(1-a[...,None]*0.75)+np.array(col,np.float32)*a[...,None]*1.15
    line=np.exp(-((y-c)/0.006)**2)*gain
    img+=np.array(edge,np.float32)*line[...,None]*0.75
curtain(0.36,0.05,5.0,0.4,0.42,(150,96,232),(236,214,255),0.75)
curtain(0.55,0.06,6.2,2.1,0.40,(70,214,166),(214,255,232),1.0)
curtain(0.70,0.035,7.5,4.0,0.22,(60,170,170),(170,240,225),0.6)
for k,(h,c) in enumerate(((0.80,(30,34,78)),(0.88,(20,24,58)))):
    r=h+0.03*np.sin(x*7+k*2)+0.015*np.sin(x*19+k); m=np.clip((y-r)*H/2,0,1)[...,None]; img=img*(1-m)+np.array(c,np.float32)*m
cv2.imwrite('ceu.png',cv2.cvtColor(np.clip(img,0,255).astype(np.uint8),cv2.COLOR_RGB2BGR)); print('ok')
