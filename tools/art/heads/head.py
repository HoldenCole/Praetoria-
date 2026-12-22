"""One person in, one portrait out. Shapes from MakeHuman's CC0 face genes; rendering by Blender Cycles."""
import bpy, numpy as np, gzip, glob, os, math, random
from mathutils import Vector
R=os.path.join(os.environ.get('PORTRAIT_KIT',os.path.join(os.path.dirname(os.path.abspath(__file__)),'kit')),''); D=R+'data/'; T=R+'addon/data/targets/'
def read_obj(p):
    v=[];uv=[];F=[];Fu=[];G=[];g=''
    for l in open(p,errors='replace'):
        if l.startswith('v '): v.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('vt '): uv.append([float(x) for x in l.split()[1:3]])
        elif l.startswith('g '): g=l[2:].strip()
        elif l.startswith('f '):
            a=[x.split('/') for x in l.split()[1:]]; F.append([int(x[0])-1 for x in a]); Fu.append([int(x[1])-1 if len(x)>1 and x[1] else 0 for x in a]); G.append(g)
    return np.array(v),np.array(uv) if uv else np.zeros((1,2)),F,Fu,G
BASE=read_obj(R+'addon/data/3dobjs/base.obj'); _T={}
def target(n):
    if n not in _T:
        ix=[];d=[]
        with gzip.open(T+n+'.target.gz','rt') as f:
            for l in f:
                if l[0]!='#' and l.strip(): a=l.split(); ix.append(int(a[0])); d.append([float(x) for x in a[1:4]])
        _T[n]=(np.array(ix,int),np.array(d).reshape(-1,3))
    return _T[n]
def body(sex,age,genes,weight=.5,muscle=.5,mix=None):
    """age in years; genes {target name: 0..1}"""
    v=BASE[0].copy()
    def add(n,w):
        if w>0.001: i,d=target(n); v[i]+=d*w
    if age<=12: st={'baby':max(0,1-age/9) if age<9 else 0}; st['child']=1-st['baby']
    elif age<=22: k=(age-12)/10; st={'child':1-k,'young':k}
    else: k=min(1,(age-22)/62); st={'young':1-k,'old':k}
    for a,w in st.items():
        for e,ew in (mix or {'caucasian':1}).items(): add(f'macrodetails/{e}-{sex}-{a}',w*ew)
        mw={'minmuscle':max(0,1-2*muscle),'averagemuscle':1-abs(2*muscle-1),'maxmuscle':max(0,2*muscle-1)}
        ww={'minweight':max(0,1-2*weight),'averageweight':1-abs(2*weight-1),'maxweight':max(0,2*weight-1)}
        for m,x in mw.items():
            for q,y in ww.items(): add(f'macrodetails/universal-{sex}-{a}-{m}-{q}',w*x*y)
    for n,w in genes.items(): add(n,w)
    return v
def P(v): return np.stack([v[:,0],-v[:,2],v[:,1]],1)   # y-up to Blender's z-up
def mesh(name,v,F,uv=None,Fu=None,mat=None,sub=0):
    used=sorted({i for f in F for i in f}); m={o:n for n,o in enumerate(used)}
    me=bpy.data.meshes.new(name); me.from_pydata(P(v[used]).tolist(),[],[[m[i] for i in f] for f in F])
    if uv is not None:
        l=me.uv_layers.new(); l.data.foreach_set('uv',np.array([uv[i] for f in Fu for i in f]).ravel())
    me.polygons.foreach_set('use_smooth',[True]*len(F)); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
    if mat: me.materials.append(mat)
    if sub: s=o.modifiers.new('s','SUBSURF'); s.levels=s.render_levels=sub
    return o
def fit(p,hv):
    """fit an asset (mhclo) to this head"""
    sc=np.ones(3); vs=[]; on=False; obj=None
    for l in open(p,errors='replace'):
        a=l.split()
        if not a or l[0]=='#': continue
        if a[0]=='obj_file': obj=a[1]
        elif a[0] in('x_scale','y_scale','z_scale'): k='xyz'.index(a[0][0]); sc[k]=abs(hv[int(a[1])][k]-hv[int(a[2])][k])/float(a[3])
        elif a[0]=='verts': on=True
        elif on:
            if a[0].lstrip('-').isdigit():
                if len(a)==1: vs.append(hv[int(a[0])])
                elif len(a)>=6:
                    i=[int(x) for x in a[:3]]; w=[float(x) for x in a[3:6]]; d=np.array([float(x) for x in a[6:9]]) if len(a)>=9 else 0
                    vs.append(w[0]*hv[i[0]]+w[1]*hv[i[1]]+w[2]*hv[i[2]]+d*sc)
            elif a[0]!='material': on=False
    _,uv,F,Fu,_=read_obj(os.path.join(os.path.dirname(p),obj)); return np.array(vs),uv,F,Fu
def img(m,p,cs='sRGB'):
    n=m.node_tree.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(p,check_existing=True); n.image.colorspace_settings.name=cs; return n
def mat(n):
    m=bpy.data.materials.new(n); m.use_nodes=True; return m,m.node_tree.nodes['Principled BSDF'],m.node_tree.links
def skin(tex,tint=(1,1,1),tex2=None,blend=0):
    m,b,L=mat('skin'); N=m.node_tree.nodes; t=img(m,tex); c=t.outputs[0]
    def mixn(a,bb,f,mode='MIX'):
        x=N.new('ShaderNodeMix'); x.data_type='RGBA'; x.blend_type=mode; x.inputs[0].default_value=f; L.new(a,x.inputs[6])
        if isinstance(bb,tuple): x.inputs[7].default_value=(*bb,1)
        else: L.new(bb,x.inputs[7])
        return x.outputs[2]
    if tex2: c=mixn(c,img(m,tex2).outputs[0],blend)
    c=mixn(c,tint,1,'MULTIPLY'); L.new(c,b.inputs['Base Color'])
    b.inputs['Subsurface Weight'].default_value=.22; b.inputs['Subsurface Radius'].default_value=(1,.35,.18); b.inputs['Subsurface Scale'].default_value=.12
    b.inputs['Roughness'].default_value=.5; b.inputs['Specular IOR Level'].default_value=.38
    # pores, and the painted creases lifted into relief
    bw=N.new('ShaderNodeRGBToBW'); L.new(t.outputs[0],bw.inputs[0]); nz=N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=38; nz.inputs['Detail'].default_value=4
    tc=N.new('ShaderNodeTexCoord'); L.new(tc.outputs['Object'],nz.inputs['Vector'])
    b1=N.new('ShaderNodeBump'); b1.inputs['Strength'].default_value=.35; b1.inputs['Distance'].default_value=.06; L.new(bw.outputs[0],b1.inputs['Height'])
    b2=N.new('ShaderNodeBump'); b2.inputs['Strength'].default_value=.12; b2.inputs['Distance'].default_value=.02; L.new(nz.outputs[0],b2.inputs['Height']); L.new(b1.outputs[0],b2.inputs['Normal']); L.new(b2.outputs[0],b.inputs['Normal'])
    return m
def cut(p,color=None,rough=.6):
    m,b,L=mat('cut'); t=img(m,p); L.new(t.outputs[1],b.inputs['Alpha']); b.inputs['Roughness'].default_value=rough; b.inputs['Specular IOR Level'].default_value=.2
    if color: b.inputs['Base Color'].default_value=(*color,1)
    else: L.new(t.outputs[0],b.inputs['Base Color'])
    return m
def eyes(hv,color='brown'):
    v,uv,F,Fu=fit(D+'eyes/high-poly/high-poly.mhclo',hv); m,b,L=mat('eye'); t=img(m,D+f'eyes/materials/{color}_eye.png'); h=m.node_tree.nodes.new('ShaderNodeHueSaturation'); h.inputs['Hue'].default_value=.522 if 'brown' in color else .5; h.inputs['Saturation'].default_value=.72 if 'brown' in color else .85; h.inputs['Value'].default_value=1.25; L.new(t.outputs[0],h.inputs['Color']); L.new(h.outputs[0],b.inputs['Base Color'])
    b.inputs['Roughness'].default_value=.06; b.inputs['Coat Weight'].default_value=.6; b.inputs['Coat Roughness'].default_value=.02
    # the clear outer shell of the asset is dropped by its transparent texture
    L.new(t.outputs[1],b.inputs['Alpha']); return mesh('eyes',v,F,uv,Fu,m,1)
def reset(w=440,h=528,samples=48):
    bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=samples; s.cycles.use_denoising=True; s.cycles.device='CPU'
    s.render.resolution_x=w; s.render.resolution_y=h; s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.render.film_transparent=False; s.cycles.max_bounces=6
    s.render.image_settings.file_format='PNG'; return s
def light(n,loc,at,power,size,col):
    l=bpy.data.lights.new(n,'AREA'); l.energy=power; l.size=size; l.color=col; o=bpy.data.objects.new(n,l); o.location=loc; o.rotation_euler=(Vector(at)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(o)
def stage(c,size,turn=22,bg=(.05,.035,.028)):
    """a painter's light: warm key from the upper left, cool fill, a rim to lift him off the wall"""
    s=bpy.context.scene; a=math.radians(turn); c=Vector(c)
    cam=bpy.data.cameras.new('c'); cam.lens=85; cam.sensor_fit='VERTICAL'; cam.sensor_height=24; o=bpy.data.objects.new('c',cam); d=size/(2*math.tan(cam.angle_y/2)); o.location=c+Vector((math.sin(a)*d,-math.cos(a)*d,size*.05)); o.rotation_euler=(c-o.location).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(o); s.camera=o
    k=size/4.2
    light('key',c+Vector((-5,-7,5.5))*k,c,1020*k*k,4*k,(1,.90,.79)); light('fill',c+Vector((8,-6,.5))*k,c,185*k*k,7*k,(.78,.86,1)); light('rim',c+Vector((5,6,5))*k,c,520*k*k,2.2*k,(1,.88,.74))
    # a painted wall behind him, lighter on the side the light falls
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; N=w.node_tree.nodes; L=w.node_tree.links; B=N['Background']; tc=N.new('ShaderNodeTexCoord'); g=N.new('ShaderNodeTexGradient'); g.gradient_type='SPHERICAL'; mp=N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value=(-.62*1.1,-.55*1.1,0); mp.inputs['Scale'].default_value=(1.1,1.1,1)
    L.new(tc.outputs['Window'],mp.inputs[0]); L.new(mp.outputs[0],g.inputs[0]); nz=N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=5; nz.inputs['Detail'].default_value=8; L.new(tc.outputs['Window'],nz.inputs['Vector']); ad=N.new('ShaderNodeMath'); ad.operation='MULTIPLY_ADD'; L.new(nz.outputs[0],ad.inputs[0]); ad.inputs[1].default_value=.35; L.new(g.outputs[1],ad.inputs[2])
    r=N.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.15; r.color_ramp.elements[0].color=(*[x*.45 for x in bg],1); r.color_ramp.elements[1].position=1.0; r.color_ramp.elements[1].color=(*[x*3.2 for x in bg],1); L.new(ad.outputs[0],r.inputs[0]); L.new(r.outputs[0],B.inputs[0])
def headbox(hv):
    ix=np.unique([i for f,g in zip(BASE[2],BASE[4]) if g=='body' for i in f]); v=hv[ix]; top=v[:,1].max(); return top,v
