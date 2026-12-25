# Plano 4, a mochila: manha, noutro lugar e noutro tempo. A luz cai do ceu, vira pagina e entra na mochila do jogador.
# So o chao, a arvore, a mochila e a pagina, com fundo transparente: ceu, nuvens, morros e folhas entram na montagem (manha.py).
# python plano4.py <pasta> <altura> <amostras> <quadros> [lugares]     12 quadros por segundo
import sys, math, os, json, cv2
import numpy as np
import bpy, estudio as E
from estudio import *
out,H,SPP,which=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4]; W=int(round(H*2.2/2))*2; os.makedirs(out,exist_ok=True)
FR=[i for p in which.split(',') for i in (range(int(p.split('-')[0]),int(p.split('-')[-1])+1))]
start(W,H,SPP,True,(0.62,0.72,0.92)); S=E.S; UP=Vector((0,0,1))
def ground(x,y): return 0.05*math.sin(x*0.9+0.5)+0.03*math.sin(x*2.1+y)+0.035*math.sin(y*1.3+1)-0.020*max(0,y-0.9)**2-0.030*max(0,-x-0.4)**1.4+0.05*math.exp(-((x-1.2)**2+(y-0.6)**2)/0.5)
grass=toon('grama',(0.42,0.70,0.33),0.62,0.10,0.86,0.03,(5,5,5)); grid('chao',lambda u,v:(-4.5+9*u,-3.2+7*v,ground(-4.5+9*u,-3.2+7*v)),150,120,grass)
camera((0.02,-4.25,1.16),(0.16,0,0.76),0.385); ink(skip=True); sun('sol',(0.62,0.52,-0.78),(1.0,0.90,0.70),2.7)
# ---------- capim e flores
r=np.random.default_rng(8); tones=[toon(f'capim{k}',c,0.66,0,0.99) for k,c in enumerate(((0.36,0.64,0.30),(0.48,0.76,0.36),(0.62,0.85,0.44)))]
def tuft(pts,mat,lean=0.35):
    v=[];f=[]
    for x,y,h in pts:
        a=r.uniform(-1,1)*lean; b=r.uniform(-0.25,0.25); w=h*0.075+0.003; z=ground(x,y)-0.01; n=len(v)
        for q in range(4): t=q/3; c=(x+a*h*t*t,y+b*h*t,z+h*(t-0.12*abs(a)*t*t)); ww=w*(1-t)**0.8; v+=[(c[0]-ww,c[1],c[2]),(c[0]+ww,c[1],c[2])]
        f+=[(n+2*q,n+2*q+1,n+2*q+3,n+2*q+2) for q in range(3)]
    o=mesh('capim',v,f,mat,False); nolines(o); return o
P=[(r.uniform(-3.4,3.4),-2.3+5.0*r.random()**0.9) for _ in range(5200)]; P=[(x,y) for x,y in P if not (abs(x-0.42)<0.33 and -0.42<y<0.35) and (x-1.30)**2+(y-0.62)**2>0.36]
for k in range(3): tuft([(x,y,r.uniform(0.035,0.085)*(1.25 if y>0.8 else 1)) for x,y in P[k::3]],tones[k])
for cx,cy in ((0.10,-0.40),(0.80,-0.34),(-1.35,-0.9),(-0.75,0.2),(1.95,-0.6),(2.3,0.1),(-2.2,0.0),(0.95,-0.9),(-0.2,0.7)): tuft([(cx+r.normal(0,0.055),cy+r.normal(0,0.035),r.uniform(0.10,0.21)) for _ in range(16)],tones[int(r.integers(3))],0.55)
for k in range(46):
    x,y=(r.uniform(-2.6,-0.2),r.uniform(-1.6,0.9)) if k%3 else (r.uniform(0.9,2.4),r.uniform(-1.5,-0.2)); z=ground(x,y)+r.uniform(0.05,0.10); s=r.uniform(0.016,0.026); col=[(0.98,0.96,0.92),(0.98,0.80,0.36),(0.80,0.62,0.94)][int(r.integers(3))]; pet=toon('flor',col,0.85,0,0.99); v=[(x,y,z)]
    for a in np.linspace(0,math.tau,10,endpoint=False): q=s*(1.0 if int(round(a/math.tau*10))%2==0 else 0.55); v.append((x+q*math.cos(a),y-0.006,z+q*math.sin(a)*0.8))
    nolines(mesh('flor',v,[(0,i+1,(i+1)%10+1) for i in range(10)],pet,False)); nolines(mesh('miolo',[(x+0.3*s*math.cos(a),y-0.010,z+0.3*s*math.sin(a)) for a in np.linspace(0,math.tau,8,endpoint=False)],[tuple(range(8))],toon('miolo',(0.96,0.72,0.26),0.9),False))
# ---------- a arvore: tronco com raizes e veios
bark=toon('casca',(0.50,0.335,0.25),0.60,0.16,0.62,0.03,(7,7,0.9)); TX,TY=1.32,0.62
def trunk(u,v):
    a=u*math.tau; z=-0.12+v*3.0; fl=math.exp(-max(0,z)/0.17); root=(0.5+0.5*math.cos(a*5+0.9))**2; R=0.36*(1-0.05*v)+fl*(0.10+0.34*root)+0.018*math.sin(a*11+math.sin(z*3)*1.2)+0.012*math.sin(a*19+z*2.2); return (TX+0.05*math.sin(z*1.1)+R*math.cos(a),TY+R*0.92*math.sin(a),z+ground(TX,TY)*0.5)
grid('tronco',trunk,150,60,bark,True); knot=toon('no',(0.36,0.23,0.18),0.6)
for a,z,s in ((4.35,1.28,0.060),(4.95,0.70,0.035)): grid('no',lambda u,v,a=a,z=z,s=s:Vector(trunk(a/math.tau,(z+0.12)/3.0))+Vector((s*(1-v)*math.cos(u*math.tau),-0.012-0.010*v,1.5*s*(1-v)*math.sin(u*math.tau))),18,5,knot,True)
# ---------- a mochila
BAG=Matrix.Translation((0.44,-0.02,ground(0.44,-0.02)-0.012))@Matrix.Rotation(math.radians(-10),4,'Z')@Matrix.Rotation(math.radians(-7),4,'X')
def bag(open_,sq,glow,t):
    """open_: aba de 0 (fechada) a 1. sq: amassado do pulo (positivo achata). glow: luz que sai de dentro."""
    lea=toon('couro',(0.62,0.38,0.24),0.62,0,0.64); lea2=toon('couro2',(0.68,0.43,0.27),0.64,0,0.64); dk=toon('couro3',(0.42,0.25,0.18),0.62,0,0.64); lat=toon('fivela',(0.96,0.74,0.32),0.72,0,0.8); ro=toon('rolo',(0.36,0.54,0.42),0.62,0,0.64); ro2=toon('rolo2',(0.50,0.68,0.52),0.62,0,0.64); ins=flat('dentro',tuple(lerp(a,b,glow) for a,b in zip((0.13,0.08,0.09),(0.72,1.0,0.86))),1+0.5*glow); o0=set(S.objects)
    HX,HY,HZ=0.250,0.145,0.50; K=[(0,0.80,0.80),(0.035,0.955,0.95),(0.10,1.0,1.0),(0.45,1.03,1.06),(0.80,0.965,0.94),(1,0.90,0.84)]
    def shell(u,v,g=0.0):
        a=u*math.tau; ca,sa=math.cos(a),math.sin(a); e=2/3.4
        for i in range(len(K)-1):
            if K[i][0]<=v<=K[i+1][0]: q=(v-K[i][0])/(K[i+1][0]-K[i][0]); q=q*q*(3-2*q); kx=lerp(K[i][1],K[i+1][1],q); ky=lerp(K[i][2],K[i+1][2],q); break
        sag=0.006*math.sin(a*4+v*9)+0.005*math.sin(v*21+a*2); return Vector(((HX*kx+g+sag)*math.copysign(abs(ca)**e,ca),(HY*ky+g+sag)*math.copysign(abs(sa)**e,sa),HZ*v))
    grid('corpo',lambda u,v:shell(u,v),96,40,lea,True); mesh('boca',[shell(k/48,0.965,-0.012) for k in range(48)],[tuple(range(48))],ins,False); ring('beira',lambda q:shell(q%1,0.995),0.010,dk,8,96)
    # bolso da frente
    def pocket(u,v):
        a=u*math.tau; ca,sa=math.cos(a),math.sin(a); e=2/4.0; k=1-(1-min(1,(1-v)/0.30))**2 if v>0.70 else 1; return Vector((0.002+0.150*math.copysign(abs(ca)**e,ca)*(0.90+0.10*k),-HY*1.03-0.052*v*(1 if v<0.7 else 1),0.150+0.098*math.copysign(abs(sa)**e,sa)*(0.86+0.14*k))) if v<0.999 else Vector((0.002,-HY*1.03-0.056,0.150))
    grid('bolso',lambda u,v:pocket(u,min(v*1.25,0.70)) if v<0.8 else Vector((0.002,-HY*1.03-0.052*0.70-0.004,0.150)).lerp(pocket(u,0.70),(1-v)/0.2),60,16,lea2,True)
    def pflap(u,v): x=(u-0.5)*2; return Vector((0.002+x*0.156,-HY*1.03-0.043-0.012*math.sin(v*math.pi*0.6),0.252-v*(0.088-0.040*abs(x)**2.6)))
    grid('abinha',pflap,24,8,dk,False,0.008); grid('botao',lambda u,v:Vector((0.002,-HY*1.03-0.062-0.008*math.cos(v*math.pi/2),0.180))+Vector((0.013*math.cos(u*math.tau)*math.sin(v*math.pi/2+0.02),0,0.013*math.sin(u*math.tau)*math.sin(v*math.pi/2+0.02))),16,6,lat,True)
    # aba que abre em volta da beira de tras
    hinge=Vector((0,HY*0.86,HZ*0.985)); base=[(HY*0.86,HZ*0.985),(HY*0.45,HZ*1.075),(-HY*0.35,HZ*1.085),(-HY*0.98,HZ*0.99),(-HY*1.18,HZ*0.80),(-HY*1.20,HZ*0.575)]
    def flap(u,v,g=0.0):
        k=v*(len(base)-1); i=min(int(k),len(base)-2); q=k-i; P0=Vector((0,*base[max(0,i-1)])); P1=Vector((0,*base[i])); P2=Vector((0,*base[i+1])); P3=Vector((0,*base[min(len(base)-1,i+2)])); p=0.5*((2*P1)+(P2-P0)*q+(2*P0-5*P1+4*P2-P3)*q*q+(3*P1-P0-3*P2+P3)*q*q*q)
        d=0.5*((P2-P0)+2*(2*P0-5*P1+4*P2-P3)*q+3*(3*P1-P0-3*P2+P3)*q*q); n=Vector((0,d.z,-d.y)).normalized(); n=n if n.z>0 or n.y<0 else -n; p=p+n*g; x=(u-0.5)*2; edge=1-0.16*max(0,(v-0.78)/0.22)**2.2; p=Vector((x*HX*1.02*edge,p.y,p.z-(-0.020*(1-abs(x)**2.4)*max(0,(v-0.6)/0.4)*-1)))
        th=math.radians(118)*open_*(0.55+0.45*v)*(1+0.03*math.sin(t*9)*open_); rel=p-hinge; return Vector((p.x,hinge.y+rel.y*math.cos(th)-rel.z*math.sin(th)*-1*-1,hinge.z+rel.z*math.cos(th)+rel.y*math.sin(th)*-1))
    grid('aba',lambda u,v:flap(u,v),40,40,lea2,False,0.012); 
    for sx in (-0.105,0.105):
        uu=0.5+sx/(2*HX*1.02); grid('tira',lambda u,v,uu=uu:flap(uu+(u-0.5)*0.068,0.10+v*0.93,0.0125),6,30,dk,False,0.005); c=flap(uu,0.86,0.020); d=(flap(uu,0.90,0.020)-flap(uu,0.82,0.020)).normalized(); X=Vector((1,0,0)); q=[(-0.026,-0.024),(0.026,-0.024),(0.026,0.024),(-0.026,0.024)]
        for a,b in zip(q,q[1:]+q[:1]): tube('fivela',lambda w,a=a,b=b:c+X*lerp(a[0],b[0],w)+d*lerp(a[1],b[1],w),lambda w:0.0052,lat,8,3)
        tube('pino',lambda w:c+d*lerp(-0.024,0.024,w),lambda w:0.0038,lat,6,3)
    # rolo de dormir do lado, alcas atras
    for s in (0,): lathe('rolo',[(0.0,0.0),(0.062,0.002),(0.070,0.014),(0.070,0.40),(0.062,0.412),(0.0,0.414)],(-HX-0.066,0.02,0.045),ro,30); mesh('espiral',[(-HX-0.066+0.0,0.02,0.4155)]+[(-HX-0.066+(0.056-0.0)*math.cos(a),0.02+0.056*math.sin(a),0.4155) for a in np.linspace(0,math.tau,24,endpoint=False)],[(0,i+1,(i+1)%24+1) for i in range(24)],ro2,False)
    for z in (0.13,0.33): ring('cinta',lambda q,z=z:Vector((-HX-0.066+0.0725*math.cos(q*math.tau),0.02+0.0725*math.sin(q*math.tau),z)),0.0085,dk,8,40)
    for sx in (-1,1): tube('alca',lambda w,sx=sx:bez([(sx*0.13,HY*0.95,0.47),(sx*0.33,HY*1.4,0.52),(sx*0.38,HY*1.2,0.18),(sx*0.21,HY*0.9,0.05)],w),lambda w:0.017,dk,10,24)
    M=BAG@Matrix.Diagonal((1+0.55*sq,1+0.55*sq,1-sq,1))
    for o in set(S.objects)-o0: o.matrix_world=M@o.matrix_world
# ---------- a pagina, que cai como folha
def words():
    r=np.random.default_rng(3); im=np.full((900,660,3),(196,226,240),np.uint8); cv2.rectangle(im,(26,26),(634,874),(150,190,214),3)
    for k in range(9):
        y=90+k*58; x=70; end=590 if k%5!=4 else 380
        while x<end: w=int(r.integers(28,74)); cv2.polylines(im,[np.array([(x+int(w*q/9),y+int(14*math.sin(q*1.9+r.random()*2)*(0.5+r.random()*0.7))) for q in range(10)])],False,(110,140,40),7,cv2.LINE_AA); x+=w+18
    return im
im=words(); PG=bpy.data.images.new('pg',660,900); a_=np.ones((900,660,4),np.float32); a_[...,:3]=im[::-1,:,::-1]/255.0; PG.pixels.foreach_set(a_.ravel()); PG.update(); PG.use_fake_user=True
MOUTH=BAG@Vector((0,0.0,0.50))
def fall(t):
    """Centro, giro e tamanho da pagina no instante t (s). Antes de 0.85 ela e so luz."""
    q=min(1.0,max(0.0,t/2.40)); q=lerp(q,ease(q),0.55); base=Vector((-1.38,0.10,1.50)).lerp(MOUTH+Vector((0.02,0,0.27)),q); sw=math.sin((t-0.55)*4.1)*(1-ease((t-1.75)/0.65)); drop=ease((t-2.40)/0.36); p=base+Vector((0.26*sw*ease(t/0.8),0.0,-0.06*abs(sw)+0.09*math.sin(math.pi*q)))-UP*0.40*drop
    return p,sw,ease((t-0.72)/0.38),drop
def leaf(u,v,t):
    p,sw,size,drop=fall(t); up=ease((t-1.80)/0.55); X=(Vector((math.cos(0.45*sw),0.25*math.sin(t*3),0.55*sw)).normalized()).lerp(Vector((0.985,-0.17,0.0)),up).normalized(); Y0=Vector((0.25*sw,0.78,0.62)).normalized().lerp(Vector((0,0.06,1.0)),up); Y=(Y0-X*Y0.dot(X)).normalized(); N=X.cross(Y); a,b=(u-0.5),(v-0.5); k=size*(1-0.10*up)
    return p+(X*a*0.235+Y*b*0.325+N*((0.055*(1-up)+0.012)*math.cos(a*math.pi)*(1+0.6*sw)+0.018*(1-up)*math.sin(v*5+t*7)))*k
def flapping(t): return ease((t-1.72)/0.36)*(1-ease((t-2.70)/0.20))
def bump(t): a=t-2.86; return 0.0 if a<0 else 0.085*math.exp(-a*6.5)*math.cos(a*21)
def inner(t): return ease((t-1.72)/0.36)*(1-0.55*ease((t-2.9)/0.7))
if len(sys.argv)>5:
    json.dump(dict(caminho=[(q/24,*spot(fall(q/24)[0])[:2]) for q in range(0,96)],boca=spot(MOUTH)[:2],frente=spot(BAG@Vector((0,-0.2,0.25)))[:2]),open(f'{out}/lugares.json','w')); sys.exit()
cast=Actors(); lit=light('pagina',(0,0,3),(0.55,1.0,0.80),0,[(0,1),(0.10,0.6),(0.22,0.18),(0.4,0.03),(1,0)])
for i in FR:
    t=i/12
    with cast:
        bag(flapping(t),bump(t),inner(t),t); p,sw,size,drop=fall(t)
        if size>0.02 and drop<0.98: grid('pagina',lambda u,v:leaf(u,v,t),18,24,toon('pagina',(1,1,1),1.0,image=PG,size=0.99,glow=0.10+0.9*(1-size)),False,0.0016,True)
        lit.location=p+Vector((0,-0.12,0)) if drop<0.5 else MOUTH+Vector((0,-0.05,0.06)); dim(lit,5*(1-0.6*size)*(1-drop)+4.5*inner(t)*(1 if t<2.8 else 0.3))
    b=os.environ.get('RECORTE'); crop(tuple(map(float,b.split(','))) if b else None); shoot(f'{out}/{i:04d}.png')
