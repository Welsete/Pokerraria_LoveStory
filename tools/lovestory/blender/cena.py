# O primeiro quadro do Prologo (vulto de capuz escrevendo) em Blender, com cara de animacao. Visual aprovado pelo Welsete em
# 2026-12-24 (o liso, sem pixel art). Tudo original: vulto sem rosto, diario, lampiao, quarto. A mao de luva esta em mao.py.
#
# Precisa de Python com bpy 5, opencv-python-headless e numpy. Rodar nesta pasta:
#   python ceu.py                                      faz ceu.png, a aurora da janela
#   python cena.py /tmp/quadro.png 1920 48 [quadro]    largura, amostras e quadro (24 por segundo; o que se mexe usa T)
#   python acaba.py /tmp/quadro.png final.png          brilho do lampiao, poeira na luz e cantos escuros
# RECORTE=x0,x1,y0,y1 (de 0 a 1) no ambiente faz so um pedaco da imagem, para testar rapido.
import bpy, math, sys, time
import numpy as np
from mathutils import Vector, Matrix, noise
out=sys.argv[1]; RW=int(sys.argv[2]) if len(sys.argv)>2 else 1280; SPP=int(sys.argv[3]) if len(sys.argv)>3 else 24; T=float(sys.argv[4]) if len(sys.argv)>4 else 0
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.device='CPU'; S.cycles.samples=SPP; S.cycles.use_denoising=True; S.cycles.denoiser='OPENIMAGEDENOISE'; S.cycles.use_adaptive_sampling=False; S.cycles.use_light_tree=False
S.cycles.max_bounces=0; S.cycles.transparent_max_bounces=8; S.view_settings.view_transform='Standard'; S.render.resolution_x=RW; S.render.resolution_y=RW*9//16; S.render.resolution_percentage=100
S.render.image_settings.file_format='PNG'; S.render.filepath=out
AMB=(0.30,0.30,0.60)
def lin(c): return tuple((v/12.92 if v<=0.04045 else ((v+0.055)/1.055)**2.4) for v in c)
def toon(name,col,amb=0.42,grain=0,size=0.62,smooth=0.03,scale=(1,1,1),image=None,glow=0,lit=None):
    m=bpy.data.materials.new(name)
    try: m.use_nodes=True
    except Exception: pass
    nt=m.node_tree; N=nt.nodes; L=nt.links; N.clear(); c=lin(col)
    o=N.new('ShaderNodeOutputMaterial'); add=N.new('ShaderNodeAddShader'); em=N.new('ShaderNodeEmission'); bs=N.new('ShaderNodeBsdfToon'); bs.component='DIFFUSE'
    bs.inputs['Size'].default_value=size; bs.inputs['Smooth'].default_value=smooth
    mul=N.new('ShaderNodeMix'); mul.data_type='RGBA'; mul.blend_type='MULTIPLY'; mul.inputs[0].default_value=1
    colin=[i for i in mul.inputs if i.type=='RGBA']; colout=[i for i in mul.outputs if i.type=='RGBA'][0]
    colin[1].default_value=(AMB[0]*amb,AMB[1]*amb,AMB[2]*amb,1)
    if image:
        t=N.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(image); src=t.outputs['Color']
    elif grain:
        tc=N.new('ShaderNodeTexCoord'); mp=N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=scale; ns=N.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value=3; ns.inputs['Detail'].default_value=3
        rp=N.new('ShaderNodeValToRGB'); rp.color_ramp.interpolation='CONSTANT'; e=rp.color_ramp.elements; e[0].position=0; e[0].color=(*[v*(1-grain) for v in c],1); e[1].position=0.47; e[1].color=(*c,1); k=e.new(0.60); k.color=(*[min(1,v*(1+grain*0.55)) for v in c],1)
        L.new(tc.outputs['Object'],mp.inputs['Vector']); L.new(mp.outputs[0],ns.inputs['Vector']); L.new(ns.outputs[0],rp.inputs[0]); src=rp.outputs[0]
    else:
        g=N.new('ShaderNodeRGB'); g.outputs[0].default_value=(*c,1); src=g.outputs[0]
    L.new(src,colin[0]); L.new(colout,em.inputs['Color']); em.inputs['Strength'].default_value=1+glow; (L.new(src,bs.inputs['Color']) if lit is None else setattr(bs.inputs['Color'],'default_value',(*lin(lit),1))); L.new(em.outputs[0],add.inputs[0]); L.new(bs.outputs[0],add.inputs[1]); L.new(add.outputs[0],o.inputs['Surface'])
    return m
def flat(name,col,power=1,image=None,alpha=1):
    m=bpy.data.materials.new(name)
    try: m.use_nodes=True
    except Exception: pass
    nt=m.node_tree; N=nt.nodes; L=nt.links; N.clear(); o=N.new('ShaderNodeOutputMaterial'); em=N.new('ShaderNodeEmission'); em.inputs['Color'].default_value=(*lin(col),1); em.inputs['Strength'].default_value=power
    if image: t=N.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(image); L.new(t.outputs['Color'],em.inputs['Color'])
    if alpha<1:
        tr=N.new('ShaderNodeBsdfTransparent'); mx=N.new('ShaderNodeMixShader'); mx.inputs[0].default_value=alpha; L.new(tr.outputs[0],mx.inputs[1]); L.new(em.outputs[0],mx.inputs[2]); L.new(mx.outputs[0],o.inputs['Surface'])
    else: L.new(em.outputs[0],o.inputs['Surface'])
    return m
def mesh(name,v,f,mat,smooth=True,uv=None):
    me=bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v],[],f); me.update(); ob=bpy.data.objects.new(name,me); S.collection.objects.link(ob); me.materials.append(mat)
    for p in me.polygons: p.use_smooth=smooth
    if uv:
        l=me.uv_layers.new(name='uv')
        for p in me.polygons:
            for li in p.loop_indices: l.data[li].uv=uv[me.loops[li].vertex_index]
    return ob
def box(name,a,b,mat,bev=0.004):
    (x0,y0,z0),(x1,y1,z1)=a,b; v=[(x,y,z) for x in (x0,x1) for y in (y0,y1) for z in (z0,z1)]; f=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
    o=mesh(name,v,f,mat,False)
    if bev: d=o.modifiers.new('b','BEVEL'); d.width=bev; d.segments=2
    return o
def grid(name,fn,nu,nv,mat,closed=False,thick=0,uv=False):
    v=[];u_=[]
    for j in range(nv):
        for i in range(nu): v.append(fn(i/(nu if closed else nu-1),j/(nv-1))); u_.append((i/(nu-1),j/(nv-1)))
    f=[(j*nu+i,j*nu+(i+1)%nu,(j+1)*nu+(i+1)%nu,(j+1)*nu+i) for j in range(nv-1) for i in range(nu if closed else nu-1)]
    o=mesh(name,v,f,mat,True,u_ if uv else None)
    if thick: d=o.modifiers.new('s','SOLIDIFY'); d.thickness=thick
    return o
def lathe(name,prof,at,mat,n=40):
    P=[Vector(p) for p in prof]
    def fn(u,v):
        k=v*(len(P)-1); i=min(int(k),len(P)-2); p=P[i].lerp(P[i+1],k-i); a=u*math.tau; return (at[0]+p.x*math.cos(a),at[1]+p.x*math.sin(a),at[2]+p.y)
    return grid(name,fn,n,(len(P)-1)*3+1,mat,True)
def bez(P,t):
    P=[Vector(p) for p in P]
    while len(P)>1: P=[P[i].lerp(P[i+1],t) for i in range(len(P)-1)]
    return P[0]
def tube(name,path,rad,mat,n=28,m=40,fold=0,seed=0):
    def fn(u,v):
        c=path(v); d=(path(min(1,v+0.01))-path(max(0,v-0.01))).normalized(); s=d.cross(Vector((0,0,1))).normalized(); w=s.cross(d); a=u*math.tau; r=rad(v)
        r*=1+fold*(math.sin(v*34+2*math.sin(a+seed))*0.5+math.sin(a*3+v*9+seed)*0.35)
        return c+(s*math.cos(a)+w*math.sin(a))*r
    return grid(name,fn,n,m,mat,True)
def ring(name,path,rad,mat,n=10,m=140):
    C=[Vector(path(j/m)) for j in range(m)]; D=[(C[(j+1)%m]-C[j-1]).normalized() for j in range(m)]
    a0=Vector((0,0,1)) if abs(D[0].z)<0.9 else Vector((0,1,0)); F=[D[0].cross(a0).normalized()]
    for j in range(m): q=F[-1].copy(); q.rotate(D[j].rotation_difference(D[(j+1)%m])); F.append(q)
    # o que sobrou de giro na volta inteira e dividido pelo aro todo, sem emenda
    left=math.atan2(F[m].cross(F[0]).dot(D[0]),F[m].dot(F[0])); v=[]
    for j in range(m):
        s_=F[j]; w=s_.cross(D[j])
        for i in range(n): a=i/n*math.tau-left*j/m; v.append(C[j]+(s_*math.cos(a)+w*math.sin(a))*rad)
    return mesh(name,v,[(j*n+i,j*n+(i+1)%n,((j+1)%m)*n+(i+1)%n,((j+1)%m)*n+i) for j in range(m) for i in range(n)],mat)
# ---------- quarto
rng=np.random.default_rng(2); WALL=0.85; WX0,WX1,WZ0,WZ1=-0.02,0.66,1.17,1.72
for i in range(12):
    z=0.35+i*0.15; k=rng.uniform(0.86,1.1); w=toon(f'tabua{i}',(0.40*k,0.235*k,0.165*k),0.36,0.20,0.98,0.02,(0.7,1,9)); x=-2.6
    while x<3: l=rng.uniform(0.9,1.7); box('p',(x,WALL,z),(x+l-0.006,WALL+0.05,z+0.146),w,0.006); x+=l
sky=flat('ceu',(1,1,1),0.95,'ceu.png'); mesh('vista',[(WX0,WALL-0.004,WZ0),(WX1,WALL-0.004,WZ0),(WX1,WALL-0.004,WZ1),(WX0,WALL-0.004,WZ1)],[(0,1,2,3)],sky,False,[(0,0),(1,0),(1,1),(0,1)])
fr=toon('moldura',(0.52,0.31,0.19),0.55,0.14,0.98,0.02,(6,6,1))
e=0.045
for a,b in (((WX0-e,WZ0-e),(WX0,WZ1+e)),((WX1,WZ0-e),(WX1+e,WZ1+e)),((WX0-e,WZ1),(WX1+e,WZ1+e)),((WX0-e*1.8,WZ0-e*1.3),(WX1+e*1.8,WZ0)),(((WX0+WX1)/2-0.013,WZ0),((WX0+WX1)/2+0.013,WZ1)),((WX0,1.455),(WX1,1.481))):
    sill=a[1]<WZ0-e*1.2; box('m',(a[0],WALL-0.045,a[1]),(b[0],WALL,b[1]),fr)
cu=toon('cortina',(0.46,0.27,0.52),0.62,0,0.72,0.02)
for s in (-1,1):
    x0=WX0-0.13 if s<0 else WX1+0.13
    def cf(u,v,s=s,x0=x0):
        z=1.80-v*0.72; g=math.exp(-((v-0.62)/0.16)**2); wd=0.20*(1-0.62*g)+0.03*v; return (x0-s*0.02+s*0.03*g+(u-0.5)*wd*1.0,WALL-0.07-0.022*math.sin(u*math.tau*3.5+v*1.5+s)*(1-0.4*g),z)
    grid('cort',cf,90,40,cu,False,0.004); lathe('laco',[(0.045,-0.018),(0.052,0),(0.045,0.018)],(x0+s*0.012,WALL-0.07,1.35),toon('latao1',(0.86,0.62,0.26),0.6))
tube('varao',lambda t:Vector((-0.28+1.2*t,WALL-0.07,1.80)),lambda t:0.012,toon('latao2',(0.80,0.56,0.24),0.6),12,8)
# prateleira com livros, atras do vulto
box('prat',(-1.75,WALL-0.17,1.50),(-0.42,WALL,1.53),fr); bx=-1.66
for i in range(14):
    w=rng.uniform(0.03,0.058); h=rng.uniform(0.15,0.235); c=[(0.52,0.22,0.27),(0.22,0.36,0.46),(0.66,0.47,0.24),(0.30,0.26,0.50),(0.24,0.42,0.34)][rng.integers(5)]
    b=box('livro',(bx,WALL-0.14,1.53),(bx+w,WALL-0.01,1.53+h),toon(f'l{i}',c,0.6)); box('faixa',(bx-0.0005,WALL-0.1408,1.53+h*0.74),(bx+w+0.0005,WALL-0.05,1.53+h*0.80),toon(f'lf{i}',(0.86,0.68,0.36),0.6),0); bx+=w+0.003
# mesa
top=toon('mesa',(0.60,0.345,0.19),0.36,0.18,0.99,0.02,(1.1,9,1)); D0,D1=-0.42,2.3
for i in range(5): y0=-0.50+i*0.258; box('tampo',(D0,y0,0.705),(D1,y0+0.254,0.75),top,0.006)
box('saia',(D0+0.03,-0.46,0.45),(D1,-0.43,0.705),toon('saia',(0.40,0.22,0.14),0.5,0.18,0.99,0.02,(1,1,9)))
# papeis
import cv2
def page(n,glow,seed):
    r=np.random.default_rng(seed); im=np.full((900,660,3),(196,226,240),np.uint8); im=np.clip(im+r.normal(0,1,(900,660,1))*2,0,255).astype(np.uint8)
    cv2.rectangle(im,(26,26),(634,874),(150,190,214),3)
    for k in range(13):
        y=90+k*58; x=70; end=590 if k%5!=4 else 380
        if glow and k>8: break
        while x<end:
            w=int(r.integers(28,74)); pts=[(x+int(w*q/9),y+int(14*math.sin(q*1.9+r.random()*2)*(0.5+r.random()*0.7))) for q in range(10)]; cv2.polylines(im,[np.array(pts)],False,(150,190,30) if glow else (70,58,78),6,cv2.LINE_AA); x+=w+18
    cv2.imwrite(n,im)
page('folha1.png',True,3); page('folha2.png',False,8)
def sheet(name,img,cx,cy,rot,curl,z=0.752,w=0.215,h=0.30):
    c,s=math.cos(rot),math.sin(rot)
    def fn(u,v): x,y=(u-0.5)*w,(v-0.5)*h; return (cx+x*c-y*s,cy+x*s+y*c,z+curl*(max(0,v-0.72)**2*2.2+max(0,0.25-u)**2*1.2+max(0,u-0.8)**2))
    m=toon(name,(1,1,1),0.75,image=img,size=0.99); return grid(name,fn,24,24,m,False,0,True)
sheet('folha',"folha1.png",0.095,-0.262,-0.42,0.25,0.757); sheet('solta',"folha2.png",0.50,-0.17,0.35,0.22,0.754); sheet('solta2',"folha2.png",0.585,-0.05,-0.25,0.12,0.752)
# diario fechado, com o coracao
lea=toon('couro',(0.50,0.20,0.22),0.55,0.10,0.9); lat=toon('latao',(0.94,0.70,0.30),0.6,0,0.8); pg=toon('miolo',(0.90,0.82,0.64),0.6)
def placed(o,at,rot): o.matrix_world=Matrix.Translation(at)@Matrix.Rotation(rot,4,'Z'); return o
at=Vector((1.04,-0.25,0.75))
for a,b,m in (((-0.13,-0.17,0),(0.13,0.17,0.012),lea),((-0.12,-0.16,0.012),(0.125,0.16,0.052),pg),((-0.13,-0.17,0.052),(0.13,0.17,0.066),lea),((-0.136,-0.17,0.0),(-0.12,0.17,0.066),lea),((0.09,-0.02,0.02),(0.136,0.02,0.071),lat)): placed(box('diario',a,b,m),at,0.30)
hv=[]; 
for k in range(40):
    a=k/40*math.tau; hv.append((0.0034*16*math.sin(a)**3-0.01,0.0034*(13*math.cos(a)-5*math.cos(2*a)-2*math.cos(3*a)-math.cos(4*a)),0.0675))
placed(mesh('coracao',hv,[tuple(range(40))[::-1]],lat,False),at,0.30)
# tinteiro e lampiao
lathe('tinta',[(0.0,0),(0.036,0.0),(0.040,0.02),(0.036,0.045),(0.020,0.055),(0.022,0.066),(0.015,0.066)],(0.335,0.10,0.75),toon('vidro',(0.24,0.27,0.46),0.7))
LX,LY,LZ=0.80,0.12,0.75
lathe('base',[(0,0),(0.085,0),(0.088,0.018),(0.066,0.030),(0.060,0.050),(0.070,0.060),(0.070,0.068)],(LX,LY,LZ),lat)
lathe('tampa',[(0.074,0.245),(0.078,0.255),(0.060,0.275),(0.040,0.300),(0.022,0.312),(0.020,0.330),(0.0,0.336)],(LX,LY,LZ),lat)
lathe('luz',[(0.060,0.068),(0.066,0.11),(0.066,0.19),(0.060,0.245)],(LX,LY,LZ),flat('luz',(1.0,0.76,0.36),0.9,alpha=0.42))
fl=0.006*math.sin(T*1.3); lathe('chama',[(0,0.074),(0.016,0.088),(0.021,0.108),(0.013,0.140),(0.0,0.178)],(LX+fl,LY,LZ),flat('chama',(1.0,0.97,0.78),1.6)); lathe('chama2',[(0,0.070),(0.026,0.090),(0.034,0.114),(0.021,0.156),(0.0,0.208)],(LX+fl*1.4,LY+0.004,LZ),flat('chama2',(1.0,0.70,0.28),1.2,alpha=0.75))
for k in range(4): a=k*math.pi/2+0.5; tube('haste',lambda t,a=a:Vector((LX+0.072*math.cos(a),LY+0.072*math.sin(a),LZ+0.06+0.19*t)),lambda t:0.0042,lat,8,4)
tube('alca',lambda t:Vector((LX+0.075*math.cos(math.pi*t),LY,LZ+0.29+0.115*math.sin(math.pi*t))),lambda t:0.0048,lat,10,30)
# ---------- o vulto
cl=toon('manto',(0.20,0.29,0.44),0.62,0,0.60,0.015,lit=(0.35,0.37,0.52)); cl2=toon('manto2',(0.235,0.34,0.50),0.62,0,0.545,0.015,lit=(0.40,0.42,0.58)); dark=flat('escuro',(0.028,0.026,0.066),1); glove=toon('luva',(0.64,0.36,0.26),0.95,0,0.66)
BX=-0.70; sway=0.004*math.sin(T*0.5)
def body(u,v):
    a=u*math.tau; z=0.30+v*1.02; K=[(0,0.38,0.37),(0.3,0.32,0.32),(0.6,0.235,0.26),(0.8,0.17,0.22),(0.92,0.12,0.15),(1,0.09,0.10)]
    for i in range(len(K)-1):
        if K[i][0]<=v<=K[i+1][0]: q=(v-K[i][0])/(K[i+1][0]-K[i][0]); q=q*q*(3-2*q); rx=K[i][1]+(K[i+1][1]-K[i][1])*q; ry=K[i][2]+(K[i+1][2]-K[i][2])*q; break
    f=1+(1-v)**0.7*(0.075*math.sin(a*8+2.2*math.sin(v*3)+0.6)+0.045*math.sin(a*13+v*2)); return (BX+sway+(z-0.45)*0.15+rx*f*math.cos(a),ry*f*math.sin(a),z)
grid('corpo',body,160,60,cl,True)
def cape(u,v):
    a=u*math.tau; w=(a-math.radians(292)+math.pi)%math.tau-math.pi; b=math.exp(-(w/0.62)**2)
    r=0.085+0.235*v**0.75+0.115*b*v**1.1; hem=0.022*math.sin(a*6+0.9)+0.010*math.sin(a*11); z=1.315-0.285*v**1.5-(hem*v**3)-0.050*b*v**2; f=1+(0.075*v**1.6*math.sin(a*8+1.0)+0.03*v**2*math.sin(a*14+0.4))*(1-0.55*b)
    return (BX+0.128+sway-0.10*v+r*0.86*f*math.cos(a),r*1.12*f*math.sin(a),z)
grid('capa',cape,220,40,cl2,True,0.006); ring('barra',lambda t:cape(t%1,1.0),0.0064,lat,8,240)
face=Vector((0.86,-0.40,-0.30)).normalized(); up=Vector((0,0,1)); side=face.cross(up).normalized(); hu=side.cross(face).normalized(); HC=Vector((BX+0.165+sway,-0.005,1.475))
def hood(u,v,inner=0):
    a=u*math.tau; K=[(0,0.128,0.098,0.142,0.004),(0.12,0.118,0.116,0.160,0.004),(0.42,0.03,0.138,0.172,0.004),(0.70,-0.075,0.122,0.145,0.0),(0.90,-0.155,0.066,0.074,-0.008),(1,-0.192,0.006,0.008,-0.018)]
    for i in range(len(K)-1):
        if K[i][0]<=v<=K[i+1][0]:
            q=(v-K[i][0])/(K[i+1][0]-K[i][0]); q=q*q*(3-2*q); X,ry,rz,dz=[K[i][j]+(K[i+1][j]-K[i][j])*q for j in range(1,5)]; break
    ca,sa=math.cos(a),math.sin(a); peak=0.016*max(0,sa)**6; low=0.050*max(0,-sa)**2*(1-v); ry*=1-0.30*max(0,-sa)**2*(1-v); fo=1+0.028*math.sin(a*5+v*7)*min(1,v*4)*(1-v)+0.02*math.sin(v*16+a*2)*min(1,v*3); s=1-0.10*inner
    return HC+face*(X-0.02*inner+0.012*max(0,sa)*(1-v))+side*(ry*fo*s*ca)+hu*((rz*sa+peak*rz*6-low)*fo*s+dz)
grid('capuz',lambda u,v:hood(u,v),110,70,cl2,True); grid('dentro',lambda u,v:HC+face*0.045+(hood(u,0.02+v*0.36,1)-HC-face*0.045)*(1-v**5),80,30,dark,True); ring('aba',lambda t:hood(t%1,0.0),0.0072,lat,10,150)
def cowl(u,v): a=u*math.tau; b=v*math.tau; r=0.108+0.040*math.cos(b)*(1+0.22*math.sin(a*7+1)); return (BX+0.142+sway+r*1.0*math.cos(a),r*1.12*math.sin(a),1.318+0.036*math.sin(b)*(1+0.3*math.sin(a*5))+0.012*math.sin(a*2))
grid('gola',cowl,120,24,cl,True)
wr=Vector((BX+0.715+0.010*math.sin(T*1.1),-0.345,0.832+0.003*math.sin(T*2.3))); sh=Vector((BX+0.10+sway,-0.21,1.11)); arm=lambda t:bez([sh,Vector((BX+0.13,-0.33,0.95)),Vector((BX+0.17,-0.35,0.80)),Vector((BX+0.42,-0.31,0.83)),wr],t)
SR=lambda t:0.092-0.012*math.sin(math.pi*min(1,t*1.15))+0.020*max(0,(t-0.62)/0.38)**1.5
tube('manga',arm,lambda t:SR(t)*(1+0.05*math.sin(t*38)*math.exp(-((t-0.45)/0.16)**2)+0.035*math.sin(t*46+1)*max(0,t-0.70)*3),cl,60,140,0.055,1.0); end=arm(1); dd=(arm(1)-arm(0.97)).normalized(); s0=dd.cross(Vector((0,0,1))).normalized(); w0=s0.cross(dd); RE=SR(1)
tube('forro',lambda t:end-dd*(0.001+0.10*t),lambda t:(RE-0.004)*(1-0.55*t),dark,40,10); ring('debrum',lambda t:end+(s0*math.cos(t*math.tau)+w0*math.sin(t*math.tau))*RE*1.01,0.0068,lat,10,80)
hd=wr+dd*0.052+Vector((0,0,-0.016)); tip=hd+Vector((0.117,0.016,-0.046)); tip.z=0.766
qd=Vector((-0.12,0.20,0.98)).normalized()
import mao
hand,HB=mao.build(wr,dd,tip,qd)
glove2=toon('correia',(0.40,0.20,0.17),0.95,0,0.66); seam=toon('costura',(0.34,0.17,0.15),0.95,0,0.66); cuff=toon('cano',(0.72,0.45,0.31),0.95,0,0.66)
for nome,(vs,fs) in hand.items(): mesh(nome,vs,[tuple(int(q) for q in x) for x in fs],glove2 if nome=='correia' else seam if nome.startswith('costura') else cuff if nome=='cano' else glove)
bo=Vector(HB['button']); be=Vector(HB['out']); bs_=be.cross(Vector((0,0,1))).normalized(); bw=bs_.cross(be)
grid('botao',lambda u,v:bo+(bs_*math.cos(u*math.tau)+bw*math.sin(u*math.tau))*0.0062*math.sin(v*math.pi/2+0.02)+be*0.0034*math.cos(v*math.pi/2),18,8,lat,True)
QL=0.335; quill=lambda t:tip+qd*(QL*t)+Vector((-0.07,0.02,0))*t*t; tube('cabo',quill,lambda t:0.0036*(1-0.6*t),toon('cabo',(0.93,0.88,0.80),0.8),8,24)
fe=toon('pena',(0.93,0.95,1.0),0.85,0,0.9)
def feather(u,v):
    t=0.28+0.74*v; w=0.037*math.sin(math.pi*min(1,v**0.75*0.95+0.05))**0.7; left=u<0.42
    for p in ((0.30,0.66) if left else (0.47,0.82)): w*=1-0.42*max(0,1-abs(v-p)/0.05)**1.5
    c=quill(min(1,t))+qd*max(0,t-1)*0.3; return c+Vector((1,-0.35,0.12)).normalized()*((u-0.42)*2*w)+Vector((0,0,1))*(abs(u-0.42)*0.030)+Vector((0,-1,0))*(0.010*(1-(2*u-1)**2))
grid('pluma',feather,18,90,fe); tube('nervo',lambda t:quill(0.28+0.70*t)+Vector((0,-0.0125,0)),lambda t:0.0022*(1-0.7*t),toon('nervo',(0.62,0.62,0.80),0.8),6,20)
# ---------- luz: lampiao (quente) e janela (fria), sem perder forca com a distancia do jeito real
def light(name,at,col,power,ramp):
    l=bpy.data.lights.new(name,'POINT'); l.energy=1; l.shadow_soft_size=0.004; o=bpy.data.objects.new(name,l); o.location=at; S.collection.objects.link(o)
    try: l.use_nodes=True
    except Exception: pass
    nt=l.node_tree; N=nt.nodes; L=nt.links; N.clear(); ou=N.new('ShaderNodeOutputLight'); em=N.new('ShaderNodeEmission'); fa=N.new('ShaderNodeLightFalloff'); lp=N.new('ShaderNodeLightPath'); rp=N.new('ShaderNodeValToRGB'); mt=N.new('ShaderNodeMath'); mt.operation='MULTIPLY'; dv=N.new('ShaderNodeMath'); dv.operation='DIVIDE'; dv.inputs[1].default_value=3.0
    e=rp.color_ramp.elements; e[0].position,e[0].color=ramp[0][0],(ramp[0][1],)*3+(1,); e[1].position,e[1].color=ramp[-1][0],(ramp[-1][1],)*3+(1,)
    for p,c in ramp[1:-1]: k=e.new(p); k.color=(c,c,c,1)
    fa.inputs['Strength'].default_value=power; em.inputs['Color'].default_value=(*col,1); L.new(lp.outputs['Ray Length'],dv.inputs[0]); L.new(dv.outputs[0],rp.inputs[0]); L.new(fa.outputs['Constant'],mt.inputs[0]); L.new(rp.outputs[0],mt.inputs[1]); L.new(mt.outputs[0],em.inputs['Strength']); L.new(em.outputs[0],ou.inputs[0]); return o
light('lampiao',(LX-0.02,LY-0.13,LZ+0.20),(1.0,0.56,0.24),82*(1+0.02*math.sin(T*2.1)),[(0,1),(0.13,0.80),(0.30,0.46),(0.50,0.22),(0.72,0.09),(1,0.03)])
light('noite',(-1.9,-1.5,2.7),(0.30,0.50,1.0),5.5,[(0,1),(1,0.75)])
light('letras',(0.10,-0.17,0.86),(0.25,1.0,0.70),9,[(0,1),(0.06,0.55),(0.13,0.12),(0.2,0.0),(1,0)])
# ---------- camera e tracos
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); S.collection.objects.link(co); S.camera=co; cam.lens=47; p=Vector((0.33+0.02*T/24,-2.92,1.62)); co.location=p; tg=Vector((0.17,0.25,1.115)); co.rotation_euler=(tg-p).to_track_quat('-Z','Y').to_euler()
S.render.use_freestyle=True; S.render.line_thickness=1.0; vl=S.view_layers[0]; vl.use_freestyle=True; fs=vl.freestyle_settings; fs.crease_angle=math.radians(128)
ls=fs.linesets[0] if len(fs.linesets) else fs.linesets.new('t'); ls.select_silhouette=True; ls.select_border=True; ls.select_crease=True; st=ls.linestyle or bpy.data.linestyles.new('t'); ls.linestyle=st; st.color=lin((0.09,0.06,0.13)); st.thickness=2.5*RW/1280; st.alpha=0.95; st.thickness_position='CENTER'
mo=st.thickness_modifiers.new('ao longo','ALONG_STROKE'); mo.blend='MULTIPLY'; mo.influence=0.8; mo.mapping='CURVE'; cv=mo.curve.curves[0]; cv.points[0].location=(0,0.25); cv.points[-1].location=(1,0.25); cv.points.new(0.5,1.0); mo.curve.update(); mo.value_min=0; mo.value_max=1
w=bpy.data.worlds.new('w'); S.world=w
import os
if os.environ.get('RECORTE'):
    x0,x1,y0,y1=map(float,os.environ['RECORTE'].split(',')); S.render.use_border=True; S.render.use_crop_to_border=True; S.render.border_min_x,S.render.border_max_x,S.render.border_min_y,S.render.border_max_y=x0,x1,y0,y1
for o in S.objects:
    if o.name.split('.')[0] in ('luz','chama','chama2','base','tampa','haste','alca'): o.visible_shadow=False
t0=time.time(); bpy.ops.render.render(write_still=True); print(f'TEMPO {time.time()-t0:.1f} s')
