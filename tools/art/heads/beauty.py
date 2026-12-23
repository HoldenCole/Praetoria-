"""The people again, made to be looked at (the owner, 2026-12-23: "the people are still very ugly"). The same names, ancestries and ages as
people.py; what changes is the drawing. Every face starts from a handsome one and leaves it by a little; the skin is painted (lips, cheeks, the
line of the eyes, the shadow of hair on the scalp); the eyes meet the viewer's; the hair is three times as fine; the light is a portrait's.
   PORTRAIT_KIT=/path/to/kit kit/bv/bin/python beauty.py OUT_DIR PART PARTS [name_age ...]"""
import people, roman, gear
from people import *
LR=lambda n,v:{f'{n.replace("*",s)}':v for s in 'lr'}
FAIR={'head/head-oval':.55,'head/head-invertedtriangular':.30,'head/head-scale-horiz-decr':.35,'head/head-fat-decr':.45,'chin/chin-width-decr':.45,'chin/chin-bones-decr':.60,'chin/chin-jaw-drop-decr':.45,'chin/chin-prominent-incr':.15,'chin/chin-height-decr':.10,
 'nose/nose-scale-vert-decr':.15,'nose/nose-width1-decr':.20,'nose/nose-width2-decr':.35,'nose/nose-width3-decr':.40,'nose/nose-point-width-decr':.40,'nose/nose-point-up':.18,'nose/nose-volume-decr':.25,'nose/nose-hump-decr':.3,
 'mouth/mouth-upperlip-volume-incr':.20,'mouth/mouth-lowerlip-volume-incr':.28,'mouth/mouth-upperlip-height-incr':.12,'mouth/mouth-lowerlip-height-incr':.12,'mouth/mouth-cupidsbow-incr':.40,'mouth/mouth-angles-up':.38,'mouth/mouth-scale-horiz-incr':.10,
 'neck/neck-scale-horiz-decr':.65,'neck/neck-scale-depth-decr':.4,'neck/neck-scale-vert-incr':.15,'eyebrows/eyebrows-trans-up':.28,'eyebrows/eyebrows-angle-up':.42,'forehead/forehead-scale-vert-decr':.30,
 **LR('eyes/*-eye-scale-incr',.42),**LR('eyes/*-eye-corner2-up',.40),**LR('eyes/*-eye-bag-decr',.5),**LR('cheek/*-cheek-bones-incr',.40),**LR('cheek/*-cheek-volume-decr',.35)}
BOLD={'head/head-oval':.25,'head/head-rectangular':.18,'head/head-fat-decr':.45,'chin/chin-bones-incr':.35,'chin/chin-prominent-incr':.35,'chin/chin-width-incr':.10,'chin/chin-height-incr':.10,'chin/chin-jaw-drop-incr':.15,
 'nose/nose-width2-decr':.20,'nose/nose-width3-decr':.35,'nose/nose-point-width-decr':.25,'nose/nose-volume-decr':.15,'nose/nose-greek-incr':.15,'mouth/mouth-lowerlip-volume-incr':.30,'mouth/mouth-upperlip-volume-incr':.15,'mouth/mouth-angles-up':.25,'mouth/mouth-scale-horiz-incr':.10,
 'neck/neck-scale-horiz-incr':.10,'eyebrows/eyebrows-trans-down':.10,'eyebrows/eyebrows-angle-up':.12,**LR('eyes/*-eye-scale-incr',.30),**LR('eyes/*-eye-corner2-up',.15),**LR('eyes/*-eye-bag-decr',.4),**LR('cheek/*-cheek-bones-incr',.45),**LR('cheek/*-cheek-volume-decr',.40)}
OPP=[('incr','decr'),('up','down'),('in','out'),('convex','concave'),('forward','backward')]
def other(n):
    for a,b in OPP:
        if n.endswith('-'+a): return n[:-len(a)]+b
        if n.endswith('-'+b): return n[:-len(b)]+a
def handsome(s,age):
    base=dict(FAIR if s['sex']=='female' else BOLD); keep=.32 if s['sex']=='female' else .42; eth=s['a']['skin']!='caucasian' or s['a']['mix'].get('african',0)>.5
    if eth: base={k:v*(.30 if k.startswith('nose/') else .6 if k.startswith('mouth/') and 'volume' in k else .8) for k,v in base.items()}
    for n,v in s['genes'].items():
        v*=keep
        if n.startswith('head/head-') and other(n) is None: v*=.8
        o=other(n)
        if o in base:
            d=base[o]-v
            if d>=0: base[o]=d
            else: del base[o]; base[n]=-d
        else: base[n]=base.get(n,0)+v
    if age<13:   # round cheeks, level brows, a small nose and chin: nothing of the grown face's bones
        base={k:v*(.35 if not k.startswith('eyes/') else .55) for k,v in base.items() if not k.startswith(('cheek/','eyebrows/','head/head-fat','head/head-scale','chin/chin-prom','chin/chin-bones-incr'))}; base.update({'eyebrows/eyebrows-angle-up':.42,'forehead/forehead-scale-vert-decr':.35,'mouth/mouth-angles-up':.45,**LR('cheek/*-cheek-volume-incr',.25)})
    if age>45: k=min(1,(age-45)/30); base={n:v*(1-.45*k) for n,v in base.items()}
    # a little narrowed: an eye with white all round it stares
    e=max(s['a']['mix'],key=s['a']['mix'].get); base.update({f'expression/units/{e}/eye-{x}-slit':(.16 if s['sex']=='female' else .20) for x in('left','right')}); base[f'expression/units/{e}/mouth-corner-puller']=.10 if s['sex']=='female' else .05
    return {n:min(1,v) for n,v in base.items() if v>.005}
def paintskin(m,o,s,age,grey):
    """lips, cheeks, the line of the eyes and the shadow under the hair, painted on the points of the head"""
    used=sorted({i for f,_ in m.F for i in f}); W=m.W[used]; n=len(used); C=np.zeros((n,4)); C[:,:3]=1; fem=s['sex']=='female'; af=s['a']['skin']=='african'; dark=s['a']['tint'][0]<.75
    def lay(k,col):
        k=np.clip(k,0,1); a=C[:,3]; t=a+k*(1-a); C[:,:3]=np.where(t[:,None]>0,(C[:,:3]*(a*(1-k))[:,None]+np.array(col)*k[:,None])/np.maximum(t,1e-6)[:,None],C[:,:3]); C[:,3]=t
    # the hair's own shade on the scalp, so no parting shows as a bald notch
    a,y=m.uvw(W); front=np.interp(np.degrees(a),[0,60,92,180],[.0,.0,.03,.0]); k=np.clip((y-line(a,0 if fem or age<45 else .5*s['bald'])-front+.02)/.12,0,1)*(W[:,2]>m.mouth[2]-1.0); skin_=(.10,.05,.03) if af else (.42,.27,.19)
    h=np.array(s['hue'])*(1-grey)+np.array((.42,.39,.35))*grey; lay(k*(.88 if s.get('cover',1) else .4),h*.8+np.array(skin_)*.12)
    # cheeks: warm under the bone
    for sx in(-1,1):
        c=np.array([sx*.60,m.mouth[1]+.42,(m.mouth[2]+m.eye[2])/2+.10]); d=np.linalg.norm((W-c)*[1,.7,1.25],axis=1); lay((.08 if af else .16 if dark else .24 if fem else .15)*np.exp(-(d/.34)**2)*(1 if age<60 else .7),(.36,.09,.06) if af else (.66,.22,.17) if dark else (.86,.33,.27))
    # lips
    tip=np.zeros(len(m.W))
    for x in('mouth/mouth-lowerlip-volume-incr','mouth/mouth-upperlip-volume-incr'): i,d=target(x); q=np.linalg.norm(d,axis=1); tip[i]=np.maximum(tip[i],q/q.max())
    lay(np.clip(tip[used]*2.2,0,1)*((.55 if age>=16 else .30) if fem else .25),((.20,.045,.045) if af else (.46,.10,.10) if dark else (.62,.17,.16)) if fem else ((.24,.07,.06) if af else (.58,.24,.20)))
    # the line of the eyes
    if fem and age>=16:
        for sx in(-1,1):
            e=np.array([sx*abs(m.eye[0]),m.eye[1],m.eye[2]]); d=(W-e)*[1/.36,0,1/.22]; r=np.hypot(d[:,0],d[:,2]-.25); lay(.34*np.exp(-((r-.80)/.26)**2)*(W[:,1]<m.eye[1]+.15)*(W[:,2]>m.eye[2]-.02)*np.clip((np.abs(W[:,0])-abs(m.eye[0])+.16)/.14,0,1),(.10,.045,.04))
    me=o.data; at=me.color_attributes.new('paint','FLOAT_COLOR','POINT'); at.data.foreach_set('color',C.astype(np.float32).ravel())
    M=me.materials[0]; N=M.node_tree.nodes; L=M.node_tree.links; b=N['Principled BSDF']; i=b.inputs['Base Color']; src=i.links[0].from_socket; v=N.new('ShaderNodeVertexColor'); v.layer_name='paint'; x=N.new('ShaderNodeMix'); x.data_type='RGBA'; L.new(v.outputs[1],x.inputs[0]); L.new(src,x.inputs[6]); L.new(v.outputs[0],x.inputs[7]); L.new(x.outputs[2],i)
    b.inputs['Subsurface Weight'].default_value=.24; b.inputs['Subsurface Scale'].default_value=.09; b.inputs['Roughness'].default_value=.52 if fem else .54; b.inputs['Specular IOR Level'].default_value=.36; b.inputs['Coat Weight'].default_value=.03; b.inputs['Coat Roughness'].default_value=.35
    for q in N:
        if q.type=='BUMP': q.inputs['Strength'].default_value*=(.35 if age<45 else .8)
def iris(o):
    """the colour of the eye held against the light, which washes brown to grey"""
    for M in o.data.materials:
        for q in M.node_tree.nodes:
            if q.type=='HUE_SAT': q.inputs['Value'].default_value*=.66; q.inputs['Saturation'].default_value*=1.25
def look(o,deg):
    """both eyes turned to the one who looks at the picture"""
    n=len(o.data.vertices); v=np.empty(n*3); o.data.vertices.foreach_get('co',v); v=v.reshape(-1,3); t=math.radians(deg)
    for q in(v[:,0]>0,v[:,0]<0): c=v[q].mean(0); w=v[q]-c; v[q]=np.stack([w[:,0]*math.cos(t)-w[:,1]*math.sin(t),w[:,0]*math.sin(t)+w[:,1]*math.cos(t),w[:,2]],1)+c
    o.data.vertices.foreach_set('co',v.ravel()); o.data.update()
# ---- cloth that is cloth ----
def soft(ax,freq,amp,seed):
    """folds that run, split and die away, in place of even ribs"""
    r=np.random.default_rng(seed); ax=np.array(ax,float); ax/=np.linalg.norm(ax); ph=r.random(8)*6.28; o=np.cross(ax,[0,1,0]); o/=np.linalg.norm(o)
    def f(v):
        x=v@ax; y=v@o; w=x+.16*np.sin(y*1.3+ph[0])+.07*np.sin(y*3.1+ph[1]+x*2); big=1-np.abs(np.sin(w*freq*.55+ph[2]))**.55; mid=1-np.abs(np.sin(w*freq*1.27+ph[3]+.5*np.sin(y*1.1+ph[4])))**.7; tiny=np.sin(w*freq*3.1+ph[5]+y)
        return amp*(1.15*big*(.6+.4*np.sin(y*.9+ph[6]))+.55*mid*(.5+.5*np.sin(y*1.7+ph[7]))+.06*tiny-.45)
    return f
gear.folds=soft
GILT=[(.50,.30,.10),(.40,.36,.30),(.45,.22,.11)]
def tailor(s,age):
    """the coat quilted or figured in its own colour, wool with a nap, and the bound edge in bronze or silver thread"""
    kind=(s['coat']+s['chin'])%3; g=GILT[(s['wrap']+s['girl'])%3]
    for o in bpy.context.scene.objects:
        for M in getattr(o.data,'materials',[]) or []:
            if not M or not M.use_nodes or 'Principled BSDF' not in M.node_tree.nodes: continue
            N=M.node_tree.nodes; L=M.node_tree.links; b=N['Principled BSDF']; n=M.name.split('.')[0]
            if n=='binding':
                b.inputs['Base Color'].default_value=(*g,1); b.inputs['Metallic'].default_value=.85; b.inputs['Roughness'].default_value=.42; w=N.new('ShaderNodeTexWave'); w.inputs['Scale'].default_value=9; w.inputs['Distortion'].default_value=1; tc=N.new('ShaderNodeTexCoord'); L.new(tc.outputs['Object'],w.inputs[0]); bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.5; bp.inputs['Distance'].default_value=.03; L.new(w.outputs[1],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal'])
            elif n in('suit','drape','cloak'):
                b.inputs['Sheen Weight'].default_value=.45; b.inputs['Sheen Roughness'].default_value=.4; tc=N.new('ShaderNodeTexCoord'); src=b.inputs['Base Color'].links[0].from_socket; nz=N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=3.2; nz.inputs['Detail'].default_value=5; L.new(tc.outputs['Object'],nz.inputs[0]); mr=N.new('ShaderNodeMapRange'); mr.inputs[1].default_value=.3; mr.inputs[2].default_value=.7; mr.inputs[3].default_value=.72; mr.inputs[4].default_value=1.12; L.new(nz.outputs[0],mr.inputs[0])
                mul=N.new('ShaderNodeVectorMath'); mul.operation='SCALE'; L.new(src,mul.inputs[0]); L.new(mr.outputs[0],mul.inputs['Scale']); out=mul.outputs[0]
                if n=='suit' and age>=13:
                    waves=[]
                    for ang in(.80,-.80):
                        mp=N.new('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=(0,ang,0); L.new(tc.outputs['Object'],mp.inputs[0]); w=N.new('ShaderNodeTexWave'); w.wave_profile='SIN'; w.bands_direction='X'; w.inputs['Scale'].default_value=(1.5,3.6,0)[kind] or 1; L.new(mp.outputs[0],w.inputs[0]); waves.append(w.outputs[1])
                    x=N.new('ShaderNodeMath'); x.operation='MINIMUM' if kind==0 else 'MULTIPLY'; L.new(waves[0],x.inputs[0]); L.new(waves[1],x.inputs[1])
                    if kind==0:   # quilted: the stitched lines sink
                        r=N.new('ShaderNodeMapRange'); r.inputs[1].default_value=0; r.inputs[2].default_value=.22; L.new(x.outputs[0],r.inputs[0]); bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.55; bp.inputs['Distance'].default_value=.05; L.new(r.outputs[0],bp.inputs['Height']); old=b.inputs['Normal'].links[0].from_socket; L.new(old,bp.inputs['Normal']); L.new(bp.outputs[0],b.inputs['Normal'])
                    elif kind==1:   # figured: small lozenges a shade lighter, with a silk's shine
                        r=N.new('ShaderNodeMapRange'); r.inputs[1].default_value=.58; r.inputs[2].default_value=.70; r.inputs[3].default_value=0; r.inputs[4].default_value=.32; L.new(x.outputs[0],r.inputs[0]); mx=N.new('ShaderNodeMix'); mx.data_type='RGBA'; L.new(r.outputs[0],mx.inputs[0]); L.new(out,mx.inputs[6]); mx.inputs[7].default_value=(*[c*.42 for c in g],1); out=mx.outputs[2]
                L.new(out,b.inputs['Base Color'])
# ---- finer hair ----
_t=roman.two
def fine(name,paths,rad,col,grey,r):
    m=people._M
    if name=='hair' and m is not None:   # no wisp stands far out from the head, and none hangs across the brow
        x,y,z=paths[...,0],paths[...,1],paths[...,2]; bad=((np.abs(x)>1.32)&(z>m.mouth[2]-1.6)).any(1)|((np.abs(x)<.66)&(y<m.ear[1]-.5)&(z<m.eye[2]+m.h*.47)&(z>m.mouth[2]-1.4)).any(1); paths=paths[~bad]
    _t(name,paths,rad*(.60 if name=='hair' else .80),col,grey,r)
for q in(roman,gear,people): q.two=fine
def strands_(name,paths,rad,mt):
    """a hair keeps most of its breadth to near its end, so long hair does not thin to rats' tails"""
    n,k,_=paths.shape
    if not n: return
    c=bpy.data.hair_curves.new(name); c.add_curves([k]*n); c.points.foreach_set('position',paths.astype(np.float32).ravel()); f=np.linspace(0,1,k); c.points.foreach_set('radius',(np.ones((n,1))*(1-.65*f**3)*rad*(1.25 if name.startswith('hair') else 1)).astype(np.float32).ravel()); o=bpy.data.objects.new(name,c); bpy.context.collection.objects.link(o); c.materials.append(mt)
people._two=strands_
def cutof(m,s,age,grey):
    """a man's hair: brushed back, brushed over from a parting, a short Reach crop, close curls, or long and tied"""
    c,cu=s['cut'],s['curl']; r=m.r; b=0 if age<42 else (.5 if age<65 else .85)*s['bald']; crown=np.array([0,m.ear[1]+.45,m.top])
    def ok(p):
        a,y=m.uvw(p); k=y>line(a,b)+(HL*(1.7 if age<13 else 1) if age<42 else 0)+r.normal(0,.03,len(p))
        if b>.55: k&=np.linalg.norm((p-crown)*[1,.62,.8]+[0,.25,0],axis=1)>(b-.45)*2.1+r.normal(0,.1,len(p))
        return k
    if cu>=1: return crop(m,s['hue'],grey,b,[.07,.11,.09,.18,.06][c],1.2,60000,.2)
    p,nn=m.roots(int(62000*FAST),ok,EARS); a,y=m.uvw(p); deg=np.degrees(a); side=.38*(1 if s['chin']%2 else -1)
    if c in(0,3):    # brushed back off the brow
        def comb(q): d=np.stack([q[:,0]*.35,np.full(len(q),1.),np.interp(q[:,2]-m.eye[2],[0,m.h*.6,m.h],[-.9,.25,.15])],1); return d
        L=(.62 if c==0 else .9)*np.interp(deg,[0,60,95,180],[1.05,.75,.42,.6]); lift=np.interp(deg,[0,45,80],[.40,.25,.05]); off=.04+.075*np.interp(deg,[0,50,85,180],[1.5,1,.25,.4])
    elif c in(1,4):  # over from a parting
        def comb(q): d=np.stack([np.sign(q[:,0]-side)*1.*np.where(q[:,2]>m.eye[2]+m.h*.55,1,.15),np.interp(q[:,1]-m.ear[1],[-1,0,1],[.25,.5,.2]),np.interp(q[:,2]-m.eye[2],[0,m.h*.6,m.h],[-1.1,-.3,.05])],1); return d
        L=.62*np.interp(deg,[0,60,95,180],[1,.75,.40,.55]); lift=np.interp(deg,[0,45,80],[.55,.35,.05]); off=.05+.10*np.interp(deg,[0,50,85,180],[1.4,1,.25,.4])
    else: return crop(m,s['hue'],grey,b,.24,cu*.35,64000,.9)
    fine('hair',grow(m,p,nn,comb,L,10,lift,cu*.42,70,.12,off*0+.055+(off-.05)),.0042,s['hue'],grey,r)
HL=-.07   # the hairline a little lower than the bald head's: less brow
def hers(m,s,age,grey):
    """a woman's hair, brushed back off the brow with some body in it: to a low knot, down behind the shoulders, over one shoulder in a plait, or waved from a side parting"""
    cu=s['curl']; g=s['girl']; h=s['hue']; c=s['cut']; r=m.r
    if cu>=1 and c%3!=1: return crop(m,h,grey,0,(.16,0,.5)[c%3],1.35,56000,.1)
    long=age>=13 and age<60 and g in(0,3) and cu<1; plait=age<24 and g in(2,4) or age<13; side=.30*(1 if c%2 else -1); parted=c in(1,3,4)
    def ok(p): a,y=m.uvw(p); return y>line(a,0)+HL*(1.7 if age<13 else 1)+r.normal(0,.022,len(p))
    p,nn=m.roots(int(66000*FAST),ok,EARS); a,y=m.uvw(p); deg=np.degrees(a); knot=np.array([0,m.ear[1]+1.02,m.eye[2]-.25])
    def comb(q):
        N=len(q); up=(q[:,2]-m.eye[2])/m.h; behind=np.clip((q[:,1]-m.ear[1]+.15)/.5,0,1)
        if parted: x=np.sign(q[:,0]-side)*np.where(up>.55,.95,.10)*(1-behind)
        else: x=q[:,0]*.30*(1-behind)
        d=np.stack([x,np.full(N,1.),np.interp(up,[-.3,0,.5,.8,1],[-1.2,-.75,-.25,.10,.02])],1)
        if long: low=np.clip((m.eye[2]+.1-q[:,2])/.8,0,1); behind=np.maximum(behind,low); d=d*(1-behind)[:,None]+np.stack([-q[:,0]*.30*low,np.full(N,.10)-.25*low,np.full(N,-1.6)],1)*behind[:,None]
        else: k=knot-q; k/=np.linalg.norm(k,axis=1)[:,None]+1e-6; d=d*(1-behind)[:,None]+k*behind[:,None]*1.4
        return d
    L=np.interp(deg,[0,60,95,180],[3.3,3.0,2.5,2.1]) if long else np.linalg.norm(p-knot,axis=1)*np.interp(deg,[0,60,95,180],[1.12,1.08,1.0,.9])+.05
    lift=np.interp(deg,[0,45,80],[.22,.12,.02])*(.4 if age<13 else 1); off=.04+.085*np.interp(deg,[0,50,85,180],[1.1,1,.45,.7])*(.5 if age<13 else 1); old=roman.EARS
    fine('hair',grow(m,p,nn,comb,L,18 if long else 14,lift,(min(.12,.03+cu*.12)+(.05 if c in(0,4) else 0) if long else min(.30,.06+cu*.28)),75,.10 if long else .02,off),.0042,h,grey,r)
    if plait: plaits(m,h,grey,(-1,1) if age<13 and g%2 else (-1,))
    elif not long:   # the knot
        M=int(9000*FAST)+2500; u=r.random(M)*6.28; R0=.30; tube=R0*.66*np.sqrt(r.random(M)); v0=r.random(M)*6.28; P_=[]
        for q in np.linspace(0,1,16): th=u+q*2.4; ph=v0+q*3; P_.append(np.stack([np.cos(th)*(R0+tube*np.cos(ph)),.20+tube*np.sin(ph)*1.2,np.sin(th)*(R0+tube*np.cos(ph))],1)+knot)
        fine('bun',np.stack(P_,1),.0045,h,grey,r)
FAST=float(os.environ.get('FAST','1'))
def studio(c,size,turn):
    """a portrait's light: a broad warm key high at the left, a soft fill at the lens, a cool edge at the right and a warm one behind"""
    s=bpy.context.scene; a=math.radians(turn); c=Vector(c); cam=bpy.data.cameras.new('c'); cam.lens=105; cam.sensor_fit='VERTICAL'; cam.sensor_height=24; o=bpy.data.objects.new('c',cam); d=size/(2*math.tan(cam.angle_y/2)); o.location=c+Vector((math.sin(a)*d,-math.cos(a)*d,size*.03)); o.rotation_euler=(c-o.location).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(o); s.camera=o; k=size/4.2
    light('key',c+Vector((-3.6,-7,4.6))*k,c,740*k*k,5.6*k,(1,.93,.85)); light('lens',c+Vector((2.4,-9,.6))*k,c,230*k*k,6*k,(1,.93,.90)); light('edge',c+Vector((6.5,3.5,2.8))*k,c,400*k*k,2.2*k,(.72,.90,.88)); light('back',c+Vector((-6,5,4))*k,c,400*k*k,2.2*k,(1,.72,.50))
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.05,.045,.05,1)
def person(out,name,man,band,size=760,samples=24):
    s=spec(name,man); age=AGE[band]; sex=s['sex']; fem=sex=='female'; seed=zlib.crc32(name.encode())%9973; turn=17; mix=s['a']['mix']
    size=int(os.environ.get('SIZE',size)); reset(size,size,samples); hv=body(sex,age if age<40 else 40+(age-40)*.82,handsome(s,age),(min(.45,s['wt']) if fem else min(.55,s['wt'])),(.35 if fem else .62),mix); m=Man(hv,seed); people._M=m; grey=float(np.clip((age-42)/32,0,1))**1.2*.92
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(age if age<40 else 40+(age-40)*.8,s['a']['skin'],sex,s['a']['tint']),2); paintskin(m,m.body,s,age,grey); m.eyes=eyes(hv,s['eye']); look(m.eyes,turn-3); iris(m.eyes); br=(1 if age<13 else (5,1,10,5,10)[s['cut']]) if fem else (1 if age>60 or age<13 else s['brow'])
    hb=tuple(x*(1-grey)*1.0+c*grey for x,c in zip(s['hue'],(.20,.18,.155)))
    for q,c in((f'eyebrows/eyebrow{br:03d}/eyebrow{br:03d}',hb),('eyelashes/eyelashes01/eyelashes01' if not fem else 'eyelashes/eyelashes02/eyelashes02',(.012,.008,.006))):
        if not glob.glob(D+q+'.mhclo'): q='eyelashes/eyelashes01/eyelashes01'
        x,uv,F,Fu=fit(D+q+'.mhclo',hv); mesh('e',x,F,uv,Fu,cut(D+q+'.png',c))
    hers(m,s,age,grey) if fem else cutof(m,s,age,grey)
    if not fem and age>=25 and s['chin']>=3: beard(m,s['hue'],min(1,grey*1.2),**[dict(length=.05,curl=.05,n=30000),dict(length=.10,curl=max(.2,s['curl']*.4),n=32000)][s['chin']-3])
    dressed(m,s,age,sex); tailor(s,age); jewels(m,s,age,sex); k=.90 if age<13 else 1; studio((0,m.ear[1]-.25,m.top-1.36*k),3.62*k,turn)
    sc=bpy.context.scene; sc.render.film_transparent=True; sc.cycles.max_bounces=4; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.cycles.use_adaptive_sampling=True; sc.cycles.adaptive_threshold=.03; sc.render.image_settings.color_mode='RGBA'
    sc.view_settings.exposure={'african':.60}.get(s['a']['skin'],.10 if s['a']['tint'][0]<.75 else 0); shot(f'{out}/{name}_{band}.png')
if __name__=='__main__':
    out,part,parts,only=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4:]; os.makedirs(out,exist_ok=True); F=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../src/Web/wwwroot/img/portraits/manifest.json')))['faces']
    J=[(n,b) for b in('adult','elder','older','youth','child') for n in F if b in F[n]['ages'] if not only or f'{n}_{b}' in only]
    for i,(n,b) in enumerate(J):
        if i%parts!=part or os.path.exists(f'{out}/{n}_{b}.png'): continue
        t=time.time()
        try: person(out,n,F[n],b); print('done',n,b,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,b,flush=True); traceback.print_exc()
