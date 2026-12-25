# Plano 2, o ceu racha: a cabana na neve, com pinheiros. O ceu, as montanhas e a fenda sao pintados por ceu.py na montagem.
# Cada luz sai numa imagem separada (EXR linear): a montagem soma as quatro com a forca de cada instante.
# python plano2.py <pasta> <pixels por unidade> <amostras> [base,janela,aurora,fenda] [cena,frente]
import sys, math, os
import numpy as np
import bpy, estudio as E
from estudio import *
from mathutils import noise
out,D,SPP=sys.argv[1],float(sys.argv[2]),int(sys.argv[3]); PASS=(sys.argv[4] if len(sys.argv)>4 else 'base,janela,aurora,fenda').split(','); LAY=(sys.argv[5] if len(sys.argv)>5 else 'cena,frente').split(',')
os.makedirs(out,exist_ok=True); PX=(-0.25,2.45); PY=(0.35,1.25); W,H=int((PX[1]-PX[0])*D),int((PY[1]-PY[0])*D); rng=np.random.default_rng(7)
def ground(x,y):
    s=lambda a,b,v: ease((v-a)/(b-a)); z=-0.4+0.55*s(-6,1,y)+0.95*s(0,7,y)+0.35*s(6,10,y)-2.6*s(10.5,18,y); z-=1.15*s(-1.5,9,x)*s(-2,8,y); z+=0.10*math.sin(x*0.55+1)+0.07*math.sin(x*1.3+y*0.7)+0.05*math.sin(y*1.1+x*0.3)
    z+=0.16*math.exp(-(((x+5.9)/2.1)**2+((y-6.0)/0.7)**2)); return z
CAB=Matrix.Translation((-5.9,6.9,1.02))@Matrix.Rotation(math.radians(-17),4,'Z')
def build(layer):
    start(W,H,SPP,True); S=E.S; S.render.image_settings.file_format='OPEN_EXR'; S.render.image_settings.color_depth='16'; S.render.image_settings.color_mode='RGBA'
    snow=toon('neve',(0.66,0.72,0.90),0.62,0,0.80,0.03); snow2=toon('neve2',(0.72,0.78,0.94),0.66,0,0.72,0.03); green=toon('pinho',(0.13,0.25,0.31),0.60,0,0.66,0.03); green2=toon('pinho2',(0.11,0.21,0.28),0.60,0,0.66,0.03); bark=toon('casca',(0.26,0.18,0.18),0.6)
    def pine(x,y,h,seed,mat=green):
        r=np.random.default_rng(seed); z0=ground(x,y)-0.05 if layer=='cena' else y*0; base=Vector((x,y,z0)); tube('tronco',lambda t:base+Vector((0,0,h*0.30*t)),lambda t:0.035*h*(1-0.3*t),bark,10,4); n=5; lean=Vector((r.uniform(-0.02,0.02),0,0))*h
        for k in range(n):
            q=k/(n-1); z1=h*(0.13+0.60*q**0.9); hh=h*(0.42-0.13*q); R=h*(0.235-0.155*q); ph=r.uniform(0,6); teeth=int(11-3*q)
            def cone(u,v,s=1.0,up=0.0,cut=1.0):
                a=u*math.tau; tri=abs(((u*teeth+ph)%1)*2-1); vv=v*cut; rr=R*s*(vv**0.82)*(1+0.16*(tri-0.5)*vv**3+0.05*math.sin(a*3+ph)); return base+lean*(z1/h)+Vector((rr*math.cos(a),rr*math.sin(a),z1+hh*(1-vv)+up-0.045*h*(1-tri)*vv**4*(1 if cut==1 else 1.5)))
            grid('pinho',lambda u,v:cone(u,v),teeth*6,9,mat,True); grid('nevada',lambda u,v:cone(u,v,1.045,0.020*h,0.60+0.07*math.sin(ph*3)),teeth*6,8,snow2,True)
    if layer=='frente':
        for x,y,z,h,sd in ((-4.15,-5.0,-1.35,4.2,31),(4.75,-4.6,-1.55,4.6,32),(5.9,-3.6,-1.4,3.8,34)):
            g=pine; o0=set(S.objects); pine(0,0,h,sd,green2)
            for o in set(S.objects)-o0: o.matrix_world=Matrix.Translation((x,y,z))
    else:
        nx,ny=230,120; grid('chao',lambda u,v:(-19+38*u,-8+27*v,ground(-19+38*u,-8+27*v)),nx,ny,snow)
        # pegadas da porta ate a frente
        foot=toon('pegada',(0.40,0.46,0.70),0.62,0,0.8)
        for k in range(17):
            q=k/16; p=bez([CAB@Vector((0.62,-0.45,0)),(-4.7,4.4,0),(-2.4,4.6,0),(-0.6,2.9,0)],q); d=(bez([CAB@Vector((0.62,-0.45,0)),(-4.7,4.4,0),(-2.4,4.6,0),(-0.6,2.9,0)],min(1,q+0.02))-p); d.z=0
            if d.length<1e-5: continue
            d.normalize(); s_=Vector((-d.y,d.x,0))*(0.10 if k%2 else -0.10); mesh('pegada',[(c:=p+s_+d*0.15*math.cos(a)+Vector((-d.y,d.x,0))*0.065*math.sin(a)) and (c.x,c.y,ground(c.x,c.y)+0.012) for a in np.linspace(0,math.tau,14,endpoint=False)],[tuple(range(14))],foot,False)
        T=[(-9.9,8.3,3.9),(-8.7,9.6,4.6),(-10.8,6.0,3.3),(-7.9,10.4,3.8),(-3.2,9.9,4.4),(-2.0,10.7,3.6),(-12.6,8.4,4.5),(-13.9,6.4,3.8),(-0.6,10.2,3.0),(0.9,11.2,3.7),(2.6,10.9,3.1),(3.7,11.8,3.9),(5.6,11.0,3.2),(6.9,12.2,4.0),(8.6,11.4,3.4),(10.0,12.6,4.3),(11.8,11.7,3.6),(-3.6,7.9,2.0),(-9.0,4.9,1.8),(7.7,8.8,2.2),(1.7,8.6,1.7),(12.9,9.6,3.0),(-15.4,9.5,4.4),(4.6,8.0,1.5)]
        for k,(x,y,h) in enumerate(T): pine(x,y,h,100+k,green if k%3 else green2)
        # a cabana
        log=toon('tora',(0.44,0.27,0.22),0.62,0.14,0.70,0.03,(1.2,9,9)); logd=toon('tora2',(0.33,0.20,0.18),0.62); wood=toon('porta',(0.52,0.31,0.22),0.62,0.16,0.9,0.03,(9,9,1.2)); stone=toon('pedra',(0.40,0.40,0.50),0.6,0.12,0.7,0.03,(4,4,4)); glass=flat('vidro',(1.0,0.74,0.36),1.15); cur=toon('cortina',(0.55,0.30,0.52),0.9,0.0,0.8); brass=toon('latao',(0.94,0.70,0.30),0.7)
        o0=set(S.objects); L,Dp,Hw=1.45,2.1,1.55; rr=0.088
        for k in range(9):
            z=0.09+k*0.175
            for y in (0,Dp): tube('tora',lambda t,y=y,z=z:Vector((-L-0.16+(2*L+0.32)*t,y,z)),lambda t:rr*(1 if 0.001<t<0.999 else 0.98),log,14,3)
            for x in (-L,L): tube('tora',lambda t,x=x,z=z:Vector((x,-0.16+(Dp+0.32)*t,z+0.085)),lambda t:rr,log,14,3)
            for x in (-L-0.161,L+0.161): mesh('topo',[(x,0.075*math.cos(a),z+0.075*math.sin(a)) for a in np.linspace(0,math.tau,16,endpoint=False)],[tuple(range(16))],wood,False)
        for x in (-L,L): mesh('empena',[(x,-0.05,Hw),(x,Dp+0.05,Hw),(x,Dp/2,2.72)],[(0,1,2)],logd,False)
        box('miolo',(-L+0.02,0.03,0),(L-0.02,Dp-0.03,Hw),logd,0)
        rg=Vector((0,Dp/2,2.80)); ov=0.42
        for s in (-1,1):
            eave=Vector((0,Dp/2+s*(Dp/2+ov),1.42)); n=(eave-rg).normalized(); up=Vector((0,-s*n.z,abs(n.y)))
            mesh('telhado',[(x,p.y,p.z-0.03) for p in (rg,eave) for x in (-L-0.38,L+0.38)],[(0,1,3,2)],logd,False).modifiers.new('s','SOLIDIFY').thickness=0.05
            def cap(u,v,s=s,eave=eave,up=up): x=(-1+2*u)*(L+0.42); wav=0.055*math.sin(u*23+s)+0.035*math.sin(u*41+1); p=rg+(eave-rg)*(v*(1.02+wav*0.35)); th=0.17*(1-0.25*v)*min(1,(1-v)*9+0.35)*min(1,min(u,1-u)*22+0.45); return Vector((x,p.y,p.z))+up*th
            grid('nevado',cap,90,16,snow2,False,0.10)
        # janela com a mesma cortina, porta, degrau e lanterna
        x0,x1,z0,z1=-1.02,-0.22,0.62,1.24; y=-0.105; mesh('vidro',[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)],[(0,1,2,3)],glass,False); e=0.05
        for a,b in (((x0-e,z0-e),(x0,z1+e)),((x1,z0-e),(x1+e,z1+e)),((x0-e,z1),(x1+e,z1+e)),((x0-e*1.6,z0-e*1.5),(x1+e*1.6,z0)),(((x0+x1)/2-0.018,z0),((x0+x1)/2+0.018,z1)),((x0,0.92),(x1,0.952))): box('m',(a[0],y-0.05,a[1]),(b[0],y+0.01,b[1]),wood,0.006)
        for s,a in ((1,x0),(-1,x1)): grid('cort',lambda u,v,s=s,a=a:(a+s*(0.02+u*(0.20-0.11*math.exp(-((v-0.62)/0.2)**2))),y-0.012-0.012*math.sin(u*14),z1-v*(z1-z0)),24,18,cur)
        grid('neve_janela',lambda u,v:(x0-0.10+(x1-x0+0.20)*u,y-0.075+0.075*math.cos(v*math.pi),z0-0.055+0.075*math.sin(v*math.pi)*(0.7+0.3*math.sin(u*9))*min(1,min(u,1-u)*12)),30,8,snow2)
        for k in range(4): box('porta',(0.36+k*0.14,-0.13,0.04),(0.36+k*0.14+0.134,-0.09,1.30),wood,0.008)
        for a,b in (((0.29,0.0),(0.36,1.37)),((0.92,0.0),(0.99,1.37)),((0.29,1.30),(0.99,1.38))): box('batente',(a[0],-0.15,a[1]),(b[0],-0.07,b[1]),wood,0.008)
        grid('macaneta',lambda u,v:Vector((0.83,-0.155,0.66))+Vector((math.cos(u*math.tau)*math.sin(v*math.pi),math.sin(u*math.tau)*math.sin(v*math.pi),math.cos(v*math.pi)))*0.028,14,8,brass,True); box('degrau',(0.22,-0.55,-0.06),(1.06,-0.12,0.05),wood,0.02)
        box('lant',(1.14,-0.24,1.05),(1.24,-0.14,1.22),flat('lant',(1.0,0.80,0.45),1.2),0.01); box('lantt',(1.12,-0.26,1.22),(1.26,-0.12,1.25),brass,0.01); box('lantb',(1.12,-0.26,1.02),(1.26,-0.12,1.05),brass,0.01)
        # chamine de pedra
        r=np.random.default_rng(3)
        for k in range(8):
            z=1.9+k*0.17; o=0.0
            while o<0.50: w=r.uniform(0.13,0.24); box('pedra',(0.62+o,Dp/2+0.22,z),(0.62+min(0.50,o+w)-0.008,Dp/2+0.70,z+0.162),stone,0.018); o+=w
        box('pedra',(0.57,Dp/2+0.17,3.26),(1.17,Dp/2+0.75,3.34),stone,0.02); grid('neve_ch',lambda u,v:Vector((0.87,Dp/2+0.46,3.34))+Vector((0.31*math.cos(u*math.tau)*math.sin(v*math.pi/2+0.01),0.29*math.sin(u*math.tau)*math.sin(v*math.pi/2+0.01),0.13*math.cos(v*math.pi/2))),20,8,snow2,True)
        for o in set(S.objects)-o0: o.matrix_world=CAB@o.matrix_world
    camera((0,-11,1.9),(0,0,1.9),0.62*(PY[1]-PY[0])); ink(2.2*(PY[1]-PY[0]),0.95,(0.035,0.045,0.11),skip=True); nolines(*[o for o in S.objects if o.name.startswith(('chao','pegada'))]); return S
def lights(kind):
    for o in [o for o in E.S.objects if o.type=='LIGHT']: bpy.data.objects.remove(o,do_unlink=True)
    amb=1 if kind=='base' else 0
    for m in bpy.data.materials:
        if m.node_tree:
            for n in m.node_tree.nodes:
                if n.type=='EMISSION': n.inputs['Strength'].default_value=n.get('forca0',n.inputs['Strength'].default_value) if amb else 0
    if kind=='base': sun('lua',(0.75,0.55,-0.75),(0.42,0.55,1.0),0.42)
    if kind=='janela':
        p=CAB@Vector((-0.62,-0.75,0.98)); light('janela',p,(1.0,0.56,0.22),46,[(0,1),(0.18,0.75),(0.45,0.42),(0.8,0.14),(1,0)]); p=CAB@Vector((1.19,-0.55,1.12)); light('lanterna',p,(1.0,0.60,0.26),24,[(0,1),(0.12,0.7),(0.35,0.28),(0.6,0.06),(1,0)])
    if kind=='aurora': sun('aurora',(-0.25,-0.62,-0.85),(0.20,1.0,0.66),1.15)
    if kind=='fenda': sun('fenda',(-0.42,-1.0,-0.62),(0.80,0.78,1.0),4.2)
for lay in LAY:
    build(lay)
    for m in bpy.data.materials:
        if m.node_tree:
            for n in m.node_tree.nodes:
                if n.type=='EMISSION': n['forca0']=n.inputs['Strength'].default_value
    for k in PASS: lights(k); shoot(f'{out}/{lay}_{k}.exr')
