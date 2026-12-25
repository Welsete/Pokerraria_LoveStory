# O estudio do Prologo: materiais de desenho animado, formas, luzes, camera e tracos, iguais em todos os planos.
# Precisa de Python com bpy 5, opencv-python-headless e numpy. Medidas em metros.
import bpy, math, os, time
import numpy as np
from mathutils import Vector, Matrix
S=None; AMB=(0.30,0.30,0.60); INK=(0.09,0.06,0.13)
def lin(c): return tuple((v/12.92 if v<=0.04045 else ((v+0.055)/1.055)**2.4) for v in c)
def ease(t): t=min(1.0,max(0.0,t)); return t*t*(3-2*t)
def lerp(a,b,t): return a+(b-a)*t
def keys(t,K):
    """Valor entre marcas (tempo, valor), com entrada e saida suaves. O valor pode ser numero ou vetor."""
    if t<=K[0][0]: return K[0][1]
    for (a,x),(b,y) in zip(K,K[1:]):
        if t<=b: q=ease((t-a)/(b-a)); return x+(y-x)*q
    return K[-1][1]
def start(w,h,spp,clear=False,amb=None):
    """Um palco vazio. clear deixa o fundo transparente."""
    global S,AMB
    bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; r=S.render; c=S.cycles
    if amb: AMB=amb
    r.engine='CYCLES'; c.device='CPU'; c.samples=spp; c.use_denoising=True; c.denoiser='OPENIMAGEDENOISE'; c.use_adaptive_sampling=False; c.use_light_tree=False
    c.max_bounces=0; c.transparent_max_bounces=12; c.seed=1; r.use_persistent_data=True; S.view_settings.view_transform='Standard'
    r.resolution_x,r.resolution_y,r.resolution_percentage=w,h,100; r.film_transparent=clear; r.image_settings.file_format='PNG'; r.image_settings.color_mode='RGBA' if clear else 'RGB'; r.image_settings.compression=15
    S.world=bpy.data.worlds.new('w'); return S
def nodes(m):
    try: m.use_nodes=True
    except Exception: pass
    nt=m.node_tree; nt.nodes.clear(); return nt.nodes,nt.links
def toon(name,col,amb=0.42,grain=0,size=0.62,smooth=0.03,scale=(1,1,1),image=None,glow=0,lit=None,cut=False,ghost=0):
    """Cor chapada com uma sombra so. grain: veios de tres tons. image: textura. cut: o alfa da textura recorta a forma. ghost: quanto se ve atraves dela (0 a 1)."""
    m=bpy.data.materials.new(name); N,L=nodes(m); c=lin(col)
    o=N.new('ShaderNodeOutputMaterial'); add=N.new('ShaderNodeAddShader'); em=N.new('ShaderNodeEmission'); bs=N.new('ShaderNodeBsdfToon'); bs.component='DIFFUSE'; bs.inputs['Size'].default_value=size; bs.inputs['Smooth'].default_value=smooth
    mul=N.new('ShaderNodeMix'); mul.data_type='RGBA'; mul.blend_type='MULTIPLY'; mul.inputs[0].default_value=1
    ci=[i for i in mul.inputs if i.type=='RGBA']; co=[i for i in mul.outputs if i.type=='RGBA'][0]; ci[1].default_value=(AMB[0]*amb,AMB[1]*amb,AMB[2]*amb,1)
    if image: t=N.new('ShaderNodeTexImage'); t.image=image if not isinstance(image,str) else bpy.data.images.load(image); src=t.outputs['Color']
    elif grain:
        tc=N.new('ShaderNodeTexCoord'); mp=N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=scale; ns=N.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value=3; ns.inputs['Detail'].default_value=3
        rp=N.new('ShaderNodeValToRGB'); rp.color_ramp.interpolation='CONSTANT'; e=rp.color_ramp.elements; e[0].position=0; e[0].color=(*[v*(1-grain) for v in c],1); e[1].position=0.47; e[1].color=(*c,1); k=e.new(0.60); k.color=(*[min(1,v*(1+grain*0.55)) for v in c],1)
        L.new(tc.outputs['Object'],mp.inputs['Vector']); L.new(mp.outputs[0],ns.inputs['Vector']); L.new(ns.outputs[0],rp.inputs[0]); src=rp.outputs[0]
    else: g=N.new('ShaderNodeRGB'); g.outputs[0].default_value=(*c,1); src=g.outputs[0]
    L.new(src,ci[0]); L.new(co,em.inputs['Color']); em.inputs['Strength'].default_value=1+glow
    if lit is None: L.new(src,bs.inputs['Color'])
    else: bs.inputs['Color'].default_value=(*lin(lit),1)
    L.new(em.outputs[0],add.inputs[0]); L.new(bs.outputs[0],add.inputs[1]); top=add.outputs[0]
    if cut: tr=N.new('ShaderNodeBsdfTransparent'); mx=N.new('ShaderNodeMixShader'); gt=N.new('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=0.5; L.new(t.outputs['Alpha'],gt.inputs[0]); L.new(gt.outputs[0],mx.inputs[0]); L.new(tr.outputs[0],mx.inputs[1]); L.new(top,mx.inputs[2]); top=mx.outputs[0]
    if ghost>0: tr=N.new('ShaderNodeBsdfTransparent'); mx=N.new('ShaderNodeMixShader'); mx.inputs[0].default_value=ghost; L.new(top,mx.inputs[1]); L.new(tr.outputs[0],mx.inputs[2]); top=mx.outputs[0]
    L.new(top,o.inputs['Surface']); return m
def flat(name,col,power=1,image=None,alpha=1):
    m=bpy.data.materials.new(name); N,L=nodes(m); o=N.new('ShaderNodeOutputMaterial'); em=N.new('ShaderNodeEmission'); em.inputs['Color'].default_value=(*lin(col),1); em.inputs['Strength'].default_value=power
    if image: t=N.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(image); L.new(t.outputs['Color'],em.inputs['Color'])
    if alpha<1: tr=N.new('ShaderNodeBsdfTransparent'); mx=N.new('ShaderNodeMixShader'); mx.inputs[0].default_value=alpha; L.new(tr.outputs[0],mx.inputs[1]); L.new(em.outputs[0],mx.inputs[2]); L.new(mx.outputs[0],o.inputs['Surface'])
    else: L.new(em.outputs[0],o.inputs['Surface'])
    return m
def mesh(name,v,f,mat,smooth=True,uv=None):
    me=bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v],[],f); me.update(); ob=bpy.data.objects.new(name,me); S.collection.objects.link(ob); me.materials.append(mat)
    me.polygons.foreach_set('use_smooth',[smooth]*len(me.polygons))
    if uv:
        l=me.uv_layers.new(name='uv'); idx=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',idx); l.data.foreach_set('uv',np.asarray(uv,np.float32)[idx].ravel())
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
    def fn(u,v): k=v*(len(P)-1); i=min(int(k),len(P)-2); p=P[i].lerp(P[i+1],k-i); a=u*math.tau; return (at[0]+p.x*math.cos(a),at[1]+p.x*math.sin(a),at[2]+p.y)
    return grid(name,fn,n,(len(P)-1)*3+1,mat,True)
def bez(P,t):
    P=[Vector(p) for p in P]
    while len(P)>1: P=[P[i].lerp(P[i+1],t) for i in range(len(P)-1)]
    return P[0]
def tube(name,path,rad,mat,n=28,m=40,fold=0,seed=0):
    def fn(u,v):
        c=path(v); d=(path(min(1,v+0.01))-path(max(0,v-0.01))).normalized(); s=d.cross(Vector((0,0,1))).normalized(); w=s.cross(d); a=u*math.tau; r=rad(v)
        r*=1+fold*(math.sin(v*34+2*math.sin(a+seed))*0.5+math.sin(a*3+v*9+seed)*0.35); return c+(s*math.cos(a)+w*math.sin(a))*r
    return grid(name,fn,n,m,mat,True)
def ring(name,path,rad,mat,n=10,m=140):
    C=[Vector(path(j/m)) for j in range(m)]; D=[(C[(j+1)%m]-C[j-1]).normalized() for j in range(m)]
    a0=Vector((0,0,1)) if abs(D[0].z)<0.9 else Vector((0,1,0)); F=[D[0].cross(a0).normalized()]
    for j in range(m): q=F[-1].copy(); q.rotate(D[j].rotation_difference(D[(j+1)%m])); F.append(q)
    left=math.atan2(F[m].cross(F[0]).dot(D[0]),F[m].dot(F[0])); v=[]
    for j in range(m):
        s_=F[j]; w=s_.cross(D[j])
        for i in range(n): a=i/n*math.tau-left*j/m; v.append(C[j]+(s_*math.cos(a)+w*math.sin(a))*rad)
    return mesh(name,v,[(j*n+i,j*n+(i+1)%n,((j+1)%m)*n+(i+1)%n,((j+1)%m)*n+i) for j in range(m) for i in range(n)],mat)
def light(name,at,col,power,ramp):
    """Lampada que perde forca com a distancia do jeito que o desenho pede: ramp traz (distancia/3 m, forca)."""
    l=bpy.data.lights.new(name,'POINT'); l.energy=1; l.shadow_soft_size=0.004; o=bpy.data.objects.new(name,l); o.location=at; S.collection.objects.link(o)
    N,L=nodes(l); ou=N.new('ShaderNodeOutputLight'); em=N.new('ShaderNodeEmission'); fa=N.new('ShaderNodeLightFalloff'); lp=N.new('ShaderNodeLightPath'); rp=N.new('ShaderNodeValToRGB'); mt=N.new('ShaderNodeMath'); mt.operation='MULTIPLY'; dv=N.new('ShaderNodeMath'); dv.operation='DIVIDE'; dv.inputs[1].default_value=3.0
    e=rp.color_ramp.elements; e[0].position,e[0].color=ramp[0][0],(ramp[0][1],)*3+(1,); e[1].position,e[1].color=ramp[-1][0],(ramp[-1][1],)*3+(1,)
    for p,c in ramp[1:-1]: k=e.new(p); k.color=(c,c,c,1)
    fa.name='forca'; em.name='cor'; fa.inputs['Strength'].default_value=power; em.inputs['Color'].default_value=(*col,1); L.new(lp.outputs['Ray Length'],dv.inputs[0]); L.new(dv.outputs[0],rp.inputs[0]); L.new(fa.outputs['Constant'],mt.inputs[0]); L.new(rp.outputs[0],mt.inputs[1]); L.new(mt.outputs[0],em.inputs['Strength']); L.new(em.outputs[0],ou.inputs[0]); return o
def dim(o,power,col=None):
    """Muda a forca (e a cor) de uma lampada ja posta."""
    N=o.data.node_tree.nodes; N['forca'].inputs['Strength'].default_value=power
    if col: N['cor'].inputs['Color'].default_value=(*col,1)
def sun(name,way,col,power):
    l=bpy.data.lights.new(name,'SUN'); l.energy=power; l.color=col; l.angle=0.002; o=bpy.data.objects.new(name,l); o.rotation_euler=Vector(way).to_track_quat('-Z','Y').to_euler(); S.collection.objects.link(o); return o
def camera(p,tg,tall):
    """tall: altura do que se ve a 1 m da camera (assim o quadro e o mesmo em qualquer proporcao)."""
    cam=S.camera.data if S.camera else bpy.data.cameras.new('c')
    if not S.camera: co=bpy.data.objects.new('c',cam); S.collection.objects.link(co); S.camera=co
    p,tg=Vector(p),Vector(tg); cam.sensor_fit='VERTICAL'; cam.sensor_height=24; cam.lens=24/tall; S.camera.location=p; S.camera.rotation_euler=(tg-p).to_track_quat('-Z','Y').to_euler(); cam.clip_end=500; return S.camera
def spot(p):
    """Onde um ponto do mundo cai na imagem: x e y de 0 a 1 (y para baixo) e a distancia."""
    from bpy_extras.object_utils import world_to_camera_view as w
    bpy.context.view_layer.update(); q=w(S,S.camera,Vector(p)); return q.x,1-q.y,q.z
def ink(thick=2.5,alpha=0.95,col=INK,crease=128,skip=()):
    """Tracos de tinta, mais finos nas pontas. thick em pixels de uma imagem de 720 de altura. skip: colecao sem traco."""
    r=S.render; r.use_freestyle=True; r.line_thickness=1.0; vl=S.view_layers[0]; vl.use_freestyle=True; fs=vl.freestyle_settings; fs.crease_angle=math.radians(crease)
    ls=fs.linesets[0] if len(fs.linesets) else fs.linesets.new('t'); ls.select_silhouette=True; ls.select_border=True; ls.select_crease=True; st=ls.linestyle or bpy.data.linestyles.new('t'); ls.linestyle=st; st.color=lin(col); st.thickness=thick*r.resolution_y/720; st.alpha=alpha; st.thickness_position='CENTER'
    mo=st.thickness_modifiers.new('ao longo','ALONG_STROKE'); mo.blend='MULTIPLY'; mo.influence=0.8; mo.mapping='CURVE'; cv=mo.curve.curves[0]; cv.points[0].location=(0,0.25); cv.points[-1].location=(1,0.25); cv.points.new(0.5,1.0); mo.curve.update(); mo.value_min=0; mo.value_max=1
    if skip:
        c=bpy.data.collections.new('sem traco'); S.collection.children.link(c); ls.select_by_collection=True; ls.collection=c; ls.collection_negation='EXCLUSIVE'
def nolines(*obs):
    c=bpy.data.collections['sem traco']
    for o in obs: c.objects.link(o)
def noshadow(*names):
    for o in S.objects:
        if o.name.split('.')[0] in names: o.visible_shadow=False
class Actors:
    """O que muda de quadro para quadro: tudo o que for feito dentro do with some antes do quadro seguinte."""
    def __enter__(self):
        for o in getattr(self,'mine',[]): bpy.data.objects.remove(o,do_unlink=True)
        for kind in (bpy.data.meshes,bpy.data.materials,bpy.data.images,bpy.data.lights):
            for q in [q for q in kind if q.users==0]: kind.remove(q)
        self.before=set(S.objects); return self
    def __exit__(self,*a): self.mine=[o for o in S.objects if o not in self.before]
def crop(box_):
    if box_: S.render.use_border=S.render.use_crop_to_border=True; S.render.border_min_x,S.render.border_max_x,S.render.border_min_y,S.render.border_max_y=box_
def shoot(path):
    t=time.time(); S.render.filepath=path; bpy.ops.render.render(write_still=True); print(f'FEITO {os.path.basename(path)} {time.time()-t:.1f} s',flush=True)
