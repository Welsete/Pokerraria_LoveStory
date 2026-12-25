# O vulto de capuz: corpo, capa, capuz sem rosto, manga e a mao de luva (mao.py) com a pena. Nunca mostra quem e (PLOT_TWIST.md).
import math
import numpy as np
import estudio as E, mao
from estudio import toon,flat,mesh,grid,tube,ring,lathe,bez,lin,Vector
UP=Vector((0,0,1))
def mats(ghost=0):
    """ghost: quanto a mao esta sumindo (0 a 1)."""
    return dict(cl=toon('manto',(0.20,0.29,0.44),0.62,0,0.60,0.015,lit=(0.35,0.37,0.52)),cl2=toon('manto2',(0.235,0.34,0.50),0.62,0,0.545,0.015,lit=(0.40,0.42,0.58)),dark=flat('escuro',(0.028,0.026,0.066),1),
        glove=toon('luva',(0.64,0.36,0.26),0.95,0,0.66,ghost=ghost),strap=toon('correia',(0.40,0.20,0.17),0.95,0,0.66,ghost=ghost),seam=toon('costura',(0.34,0.17,0.15),0.95,0,0.66,ghost=ghost),cuff=toon('cano',(0.72,0.45,0.31),0.95,0,0.66,ghost=ghost),lat=toon('latao',(0.94,0.70,0.30),0.6,0,0.8))
def table(K,v):
    for a,b in zip(K,K[1:]):
        if a[0]<=v<=b[0]: q=(v-a[0])/(b[0]-a[0]); q=q*q*(3-2*q); return [x+(y-x)*q for x,y in zip(a[1:],b[1:])]
    return list(K[-1][1:])
def hood(M,HC,face,flow=None,back=0.0):
    """Capuz em volta de HC, aberto para face. flow(ponto, v) mexe o pano (vento); back alonga a ponta de tras."""
    face=face.normalized(); side=face.cross(UP).normalized(); hu=side.cross(face).normalized()
    K=[(0,0.128,0.098,0.142,0.004),(0.12,0.118,0.116,0.160,0.004),(0.42,0.03,0.138,0.172,0.004),(0.70,-0.075-back*0.2,0.122,0.145,0.0),(0.90,-0.155-back*0.7,0.066,0.074,-0.008-back*0.15),(1,-0.192-back,0.0006,0.0006,-0.018-back*0.3)]
    def at(u,v,inner=0):
        a=u*math.tau; X,ry,rz,dz=table(K,v); ca,sa=math.cos(a),math.sin(a); peak=0.016*max(0,sa)**6; low=0.050*max(0,-sa)**2*(1-v); ry*=1-0.30*max(0,-sa)**2*(1-v)
        fo=1+0.028*math.sin(a*5+v*7)*min(1,v*4)*(1-v)+0.02*math.sin(v*16+a*2)*min(1,v*3); s=1-0.10*inner
        p=HC+face*(X-0.02*inner+0.012*max(0,sa)*(1-v))+side*(ry*fo*s*ca)+hu*((rz*sa+peak*rz*6-low)*fo*s+dz); return p+flow(p,v) if flow else p
    grid('capuz',lambda u,v:at(u,v),110,70,M['cl2'],True); m=HC+face*0.045+(flow(HC,0) if flow else Vector())
    grid('dentro',lambda u,v:m+(at(u,0.02+v*0.36,1)-m)*(1-v**5),80,30,M['dark'],True); ring('aba',lambda t:at(t%1,0.0),0.0072,M['lat'],10,150)
def sleeve(M,arm,RE0=0.092,fold=0.055,dress=1.0,n=60,m=140):
    """Manga que segue arm(t) do ombro (0) ao pulso (1), com o forro escuro e o debrum. A mao sai de dentro dela."""
    SR=lambda t:(RE0-0.012*math.sin(math.pi*min(1,t*1.15))+0.020*max(0,(t-0.62)/0.38)**1.5)*dress
    tube('manga',arm,lambda t:SR(t)*(1+0.05*math.sin(t*38)*math.exp(-((t-0.45)/0.16)**2)+0.035*math.sin(t*46+1)*max(0,t-0.70)*3),M['cl'],n,m,fold,1.0)
    end=arm(1); dd=(arm(1)-arm(0.97)).normalized(); s0=dd.cross(UP).normalized(); w0=s0.cross(dd); R=SR(1)
    tube('forro',lambda t:end-dd*(0.001+0.10*t),lambda t:(R-0.004)*(1-0.55*t),M['dark'],40,10); ring('debrum',lambda t:end+(s0*math.cos(t*math.tau)+w0*math.sin(t*math.tau))*R*1.01,0.0068,M['lat'],10,80); return dd
def glove(M,wr,dd,tip,qd,**k):
    hand,B=mao.build(wr,dd,tip,qd,**k)
    for n,(vs,fs) in hand.items(): mesh(n,vs,[tuple(int(q) for q in x) for x in fs],M['strap'] if n=='correia' else M['seam'] if n.startswith('costura') else M['cuff'] if n=='cano' else M['glove'])
    bo=Vector(B['button']); be=Vector(B['out']); bs=be.cross(UP).normalized(); bw=bs.cross(be)
    grid('botao',lambda u,v:bo+(bs*math.cos(u*math.tau)+bw*math.sin(u*math.tau))*0.0062*math.sin(v*math.pi/2+0.02)+be*0.0034*math.cos(v*math.pi/2),18,8,M['lat'],True); return B
def quill(tip,qd,wind=0.0):
    QL=0.335; q=lambda t:tip+qd*(QL*t)+Vector((-0.07-wind,0.02,0))*t*t
    tube('cabo',q,lambda t:0.0036*(1-0.6*t),toon('cabo',(0.93,0.88,0.80),0.8),8,24); fe=toon('pena',(0.93,0.95,1.0),0.85,0,0.9)
    def feather(u,v):
        t=0.28+0.74*v; w=0.037*math.sin(math.pi*min(1,v**0.75*0.95+0.05))**0.7; left=u<0.42
        for p in ((0.30,0.66) if left else (0.47,0.82)): w*=1-0.42*max(0,1-abs(v-p)/0.05)**1.5
        c=q(min(1,t))+qd*max(0,t-1)*0.3; return c+Vector((1,-0.35,0.12)).normalized()*((u-0.42)*2*w)+UP*(abs(u-0.42)*0.030)+Vector((0,-1,0))*(0.010*(1-(2*u-1)**2))
    grid('pluma',feather,18,90,fe); tube('nervo',lambda t:q(0.28+0.70*t)+Vector((0,-0.0125,0)),lambda t:0.0022*(1-0.7*t),toon('nervo',(0.62,0.62,0.80),0.8),6,20)
def seated(M,sway,lift,face,tip,qd,wind=0.0):
    """Sentado a mesa, escrevendo: o quadro que o Welsete aprovou. sway: para o lado; lift: a respiracao (ombros e cabeca)."""
    BX=-0.70
    def body(u,v):
        a=u*math.tau; z=0.30+v*1.02; rx,ry=table([(0,0.38,0.37),(0.3,0.32,0.32),(0.6,0.235,0.26),(0.8,0.17,0.22),(0.92,0.12,0.15),(1,0.09,0.10)],v)
        f=1+(1-v)**0.7*(0.075*math.sin(a*8+2.2*math.sin(v*3)+0.6)+0.045*math.sin(a*13+v*2)); return (BX+sway*v+(z-0.45)*0.15+rx*f*math.cos(a),ry*f*math.sin(a),z+lift*v)
    grid('corpo',body,160,60,M['cl'],True)
    def cape(u,v):
        a=u*math.tau; w=(a-math.radians(292)+math.pi)%math.tau-math.pi; b=math.exp(-(w/0.62)**2)
        r=0.085+0.235*v**0.75+0.115*b*v**1.1; hem=0.022*math.sin(a*6+0.9)+0.010*math.sin(a*11); z=1.315-0.285*v**1.5-(hem*v**3)-0.050*b*v**2; f=1+(0.075*v**1.6*math.sin(a*8+1.0)+0.03*v**2*math.sin(a*14+0.4))*(1-0.55*b)
        return (BX+0.128+sway-0.10*v+r*0.86*f*math.cos(a),r*1.12*f*math.sin(a),z+lift*(1-0.5*v))
    grid('capa',cape,220,40,M['cl2'],True,0.006); ring('barra',lambda t:cape(t%1,1.0),0.0064,M['lat'],8,240)
    hood(M,Vector((BX+0.165+sway,-0.005,1.475+lift)),face)
    def cowl(u,v): a=u*math.tau; b=v*math.tau; r=0.108+0.040*math.cos(b)*(1+0.22*math.sin(a*7+1)); return (BX+0.142+sway+r*1.0*math.cos(a),r*1.12*math.sin(a),1.318+lift+0.036*math.sin(b)*(1+0.3*math.sin(a*5))+0.012*math.sin(a*2))
    grid('gola',cowl,120,24,M['cl'],True)
    sh=Vector((BX+0.10+sway,-0.21,1.11+lift*0.7)); wr=tip-Vector((0.169,0.009,-0.062)); 
    for _ in range(4):
        arm=lambda t,w=wr:bez([sh,Vector((BX+0.13,-0.33,0.95)),Vector((BX+0.17+(w.x-0.015)*0.35,-0.35,0.80)),Vector((BX+0.42+(w.x-0.015)*0.72,-0.31+(w.y+0.345)*0.6,0.83+(w.z-0.832)*0.7)),w],t)
        dd=(arm(1)-arm(0.97)).normalized(); wr=tip-dd*0.052-Vector((0.117,0.016,-0.062))
    dd=sleeve(M,arm); glove(M,wr,dd,tip,qd); quill(tip,qd,wind)
def standing(M,t,face,wr,pull,tip,qd,wind=Vector((0.78,0.30,0.30)),force=1.0):
    """De pe na neve, de costas, com o braco direito levantado para wr. wind: para onde o vento puxa o pano."""
    wind=wind.normalized(); br=0.004*math.sin(t*2.0)
    def blow(p,v,k=1.0,ph=0.0):
        """Quanto o pano anda no ponto p: mais longe de onde esta preso (v=1), mais solto."""
        s=p.dot(wind); q=v**1.7*force*k; return wind*(0.085+0.030*math.sin(t*5.2+ph)+0.026*math.sin(s*11-t*9.5+ph))*q+Vector((-wind.y,wind.x,0))*0.022*math.sin(s*14-t*11+p.z*7+ph)*q+UP*(0.030+0.028*math.sin(s*12-t*10.3+1+ph))*q
    def body(u,v):
        a=u*math.tau; z=0.02+v*1.30; rx,ry=table([(0,0.36,0.34),(0.35,0.285,0.27),(0.6,0.225,0.225),(0.8,0.185,0.20),(0.92,0.125,0.15),(1,0.09,0.10)],v)
        f=1+(1-v)**0.7*(0.085*math.sin(a*8+2.2*math.sin(v*3)+0.6)+0.050*math.sin(a*13+v*2)); p=Vector((rx*f*math.cos(a),ry*f*math.sin(a),z+br*v)); return p+blow(p,1-v,0.9,1.0)
    grid('corpo',body,160,60,M['cl'],True)
    def cape(u,v):
        a=u*math.tau; w=(a-math.radians(338)+math.pi)%math.tau-math.pi; b=math.exp(-(w/0.55)**2)
        r=0.085+0.215*v**0.75+0.10*b*v; hem=0.024*math.sin(a*6+0.9)+0.012*math.sin(a*11); z=1.315-0.40*v**1.4-(hem*v**3)+0.16*b*v**1.5; f=1+(0.085*v**1.6*math.sin(a*8+1.0+0.5*math.sin(t*4))+0.035*v**2*math.sin(a*14+0.4))*(1-0.55*b)
        p=Vector((r*0.92*f*math.cos(a),r*1.05*f*math.sin(a),z+br)); return p+blow(p,v,1.0)
    grid('capa',cape,240,44,M['cl2'],True,0.006); ring('barra',lambda q:cape(q%1,1.0),0.0062,M['lat'],8,280)
    HC=Vector((0.02,0.03,1.475+br)); hood(M,HC,face,lambda p,v:blow(p,max(0,min(1,(v-0.35)*1.2)),0.45,2.0)+blow(p,max(0,0.25-v)*2.2,0.35,4.0),0.045)
    def cowl(u,v): a=u*math.tau; b=v*math.tau; r=0.106+0.040*math.cos(b)*(1+0.22*math.sin(a*7+1)); return (0.01+r*1.0*math.cos(a),0.01+r*1.05*math.sin(a),1.318+br+0.036*math.sin(b)*(1+0.3*math.sin(a*5))+0.012*math.sin(a*2))
    grid('gola',cowl,120,24,M['cl'],True)
    sh=Vector((0.085,-0.075,1.165+br)); el=Vector((0.33,-0.06,1.23)); 
    def arm(q): p=bez([sh,sh+Vector((0.13,-0.05,-0.03)),el,wr-pull*0.13,wr],q); return p-UP*0.016*math.sin(math.pi*q)
    dd=sleeve(M,arm,0.096,0.060); glove(M,wr,dd,tip,qd,turn=(0.25,-0.90,0.30)); return dd
