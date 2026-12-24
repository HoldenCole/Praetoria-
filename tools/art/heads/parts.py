"""People in parts: a trial. One skull for each sex; a face differs from another only inside the oval of the eyes, the nose and the mouth, so any head
of hair, beard or collar drawn once sits on every face. Hair, beards, brows and dress are drawn in code colours (what takes the dye in one channel, the
shine in another) and dyed when the picture is put together, so one drawing gives every colour. All pictures are kept in linear light (EXR);
partsheet.py packs them.
   PORTRAIT_KIT=/path/to/kit [SIZE=760] kit/bv/bin/python parts.py OUT_DIR PART PARTS [job ...]"""
import cast
from cast import *
YRS=dict(young=26,middle=50,old=72)
PEOPLE={'f1':dict(sex='female',a='mediterranean',seed='fme03'),'f2':dict(sex='female',a='south_asian',seed='fso02'),'m1':dict(sex='male',a='northern',seed='mno01'),'m2':dict(sex='male',a='african',seed='maf04')}
EYES=dict(brown='brown',hazel='brownlight',green='green',blue='blue',grey='grey')
HAIR=dict(female=['elvs_hazel_hair','elvs_50s_updo','toigo_curled_under_bob','elvs_lady_hippy_hair','braid01','curls'],male=['culturalibre_hair_05','short04','short01','short02','elvs_grump_hair','curls'])
BEARDS=dict(stubble=dict(stub=True,n=30000),short=dict(length=.055,curl=.05,n=26000),full=dict(length=.20,curl=.3,n=30000))
DRESS=['coat','mantle','cloak']
SKULL={'female':({**SOFT,'head/head-oval':.15},.42,.22),'male':({'head/head-oval':.10,'chin/chin-prominent-incr':.08},.48,.6)}
_S={}
def skull(sex):
    if sex not in _S: g,w,mu=SKULL[sex]; _S[sex]=body(sex,27,g,w,mu,{'caucasian':.72,'african':.12,'asian':.16})
    return _S[sex]
def onskull(hv,sex):
    """this face laid into the shared skull: carried over whole, then let in only inside the oval"""
    c=skull(sex); m=Man(c,1); W=m.W; zc=(m.eye[2]+m.mouth[2])/2; d=np.hypot(W[:,0]/.98,(W[:,2]-zc)/np.where(W[:,2]>zc,1.02,.98)); front=np.clip((m.ear[1]-.12-W[:,1])/.35,0,1); w=np.clip((1-d)/.36,0,1); w=w*w*(3-2*w)*front
    for f,q in zip(BASE[2],BASE[4]):
        if 'hair' in q: w[list(f)]=0
    ix=np.unique(m.tri); far=ix[(w[ix]<.01)&(W[ix][:,2]>m.chin[2]-.2)]; a,b=hv[far],c[far]; a0,b0=a.mean(0),b.mean(0); u,sv,vt=np.linalg.svd((a-a0).T@(b-b0)); R=u@vt; k=sv.sum()/((a-a0)**2).sum(); return c+w[:,None]*(((hv-a0)@R)*k+b0-c)
def start(sex,hv,code=True):
    reset(int(os.environ.get('SIZE','760')),int(os.environ.get('SIZE','760')),28); m=Man(hv,7); people._M=m; c=Man(skull(sex),7) if hv is not skull(sex) else m; studio((0,c.ear[1]-.25,c.top-1.24),3.46,17); s=bpy.context.scene
    s.render.film_transparent=True; s.cycles.max_bounces=4; s.render.threads_mode='FIXED'; s.render.threads=1; s.cycles.use_adaptive_sampling=True; s.cycles.adaptive_threshold=.03; i=s.render.image_settings; i.file_format='OPEN_EXR'; i.color_depth='16'; i.color_mode='RGBA'
    if code:
        for o in s.objects:
            if o.type=='LIGHT': o.data.color=(1,1,1)
        s.world.node_tree.nodes['Background'].inputs[0].default_value=(.05,.05,.05,1)
    return m
def out_(d,n): t=f'{d}/{n}.{os.getpid()}.exr'; shot(t); os.replace(t,f'{d}/{n}.exr')
def flesh(m,hold=True):
    m.body=mesh('b',m.hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],None,2); M,b,L=mat('plain'); b.inputs['Base Color'].default_value=(.4,.4,.4,1); b.inputs['Roughness'].default_value=1; m.body.data.materials.append(M); m.body.is_holdout=hold; return m.body
RED=(.5,0,0); GREEN=(0,.5,0)
def dyed(*a,**k):
    m,b,L=mat('hair'); b.inputs['Base Color'].default_value=(*RED,1); b.inputs['Roughness'].default_value=.46; b.inputs['Specular IOR Level'].default_value=.4; return m
roman.hairmat=dyed; people.hairmat=dyed; beauty.hairmat=dyed
def coat(m,kind,sex):
    beauty.GILT=[GREEN]*3; s=dict(coat=0,chin=dict(coat=0,mantle=2,cloak=1)[kind],wrap=0,girl=0); suit(m,RED,GREEN)
    if kind=='mantle': drape(m,GREEN,seed=4,edge=RED)
    if kind=='cloak': cloak(m,tuple(x*.7 for x in RED))
    tailor(s,30)
def since(f):
    a=set(bpy.context.scene.objects); f(); return [o for o in bpy.context.scene.objects if o not in a]
def border(m,lo,hi):
    """draw only the part of the picture that holds this box"""
    from bpy_extras.object_utils import world_to_camera_view as w; s=bpy.context.scene; bpy.context.view_layer.update(); q=np.array([w(s,s.camera,Vector((x,y,z)))[:2] for x in(lo[0],hi[0]) for y in(lo[1],hi[1]) for z in(lo[2],hi[2])]); r=s.render; r.use_border=True; r.use_crop_to_border=False; r.border_min_x,r.border_min_y=np.clip(q.min(0)-.01,0,1); r.border_max_x,r.border_max_y=np.clip(q.max(0)+.01,0,1)
def face(d,pid,band):
    p=PEOPLE[pid]; sex=p['sex']; fem=sex=='female'; a=dict(A[p['a']]); y=YRS[band]; age=y; yrs=y if y<40 else 40+(y-40)*.8; s=dict(sex=sex,a=a,hue=(.05,.03,.02),cover=0,bald=0); a['tint']=tuple(a['tint'])
    hv=onskull(body(sex,yrs,nature(s,p['seed'],fem,False),.42 if fem else .48,.22 if fem else .6,a['mix']),sex); m=start(sex,hv,False)
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(yrs,a['skin'],sex,a['tint']),2); paintskin(m,m.body,s,age,0); lash=mesh('e',*(lambda q:(q[0],q[2],q[1],q[3]))(fit(D+'eyelashes/eyelashes01/eyelashes01.mhclo',hv)),cut(D+'eyelashes/eyelashes01/eyelashes01.png',(.02,.01,.01)))
    e=None
    for n,(k,v) in enumerate(EYES.items()):
        if e: bpy.data.objects.remove(e)
        e=eyes(hv,v); look(e,14); iris(e)
        if n==0: out_(d,f'face_{pid}_{band}')
        border(m,(-m.eye[0]-.32,m.eye[1]-.35,m.eye[2]-.2),(m.eye[0]+.32,m.eye[1],m.eye[2]+.2)); out_(d,f'eyes_{pid}_{band}_{k}')
    lash.hide_render=True; m.body.is_holdout=True; out_(d,f'eyemask_{pid}_{band}')
def brows(d,pid,band):
    p=PEOPLE[pid]; sex=p['sex']; fem=sex=='female'; a=A[p['a']]; y=YRS[band]; yrs=y if y<40 else 40+(y-40)*.8; hv=onskull(body(sex,yrs,nature(dict(a=a),p['seed'],fem,False),.42 if fem else .48,.22 if fem else .6,a['mix']),sex)
    for n,br in enumerate(('001','012') if fem else ('012','009')):
        m=start(sex,hv); flesh(m); q=D+f'eyebrows/eyebrow{br}/eyebrow{br}'; x,uv,Fa,Fu=fit(q+'.mhclo',hv); mesh('e',x,Fa,uv,Fu,cut(q+'.png',RED)); border(m,(-.85,m.eye[1]-.4,m.eye[2]-.1),(.85,m.eye[1]+.2,m.eye[2]+.6)); out_(d,f'brow_{pid}_{band}_{n+1}')
def hair_(d,sex,style):
    m=start(sex,skull(sex)); b=flesh(m); c=since(lambda:coat(m,'coat',sex))
    def do():
        if style=='curls': crop(m,RED,0,0,.62 if sex=='female' else .11,1.25,60000 if sex=='female' else 46000,.2)
        else: wig(style,m.hv,RED,0)
    h=since(do)
    for o in c: o.is_holdout=True
    out_(d,f'hair_{sex}_{style}')
    for o in [b]+c: o.is_holdout=False
    plain=b.data.materials[0]
    for o in c: o.data.materials.clear(); o.data.materials.append(plain)
    for o in h: o.visible_camera=False
    out_(d,f'shade_{sex}_{style}')
def bare(d,sex,_):
    m=start(sex,skull(sex)); b=flesh(m,False)
    for o in since(lambda:coat(m,'coat',sex)): o.data.materials.clear(); o.data.materials.append(b.data.materials[0])
    out_(d,f'bare_{sex}')
def beard_(d,sex,style):
    m=start(sex,skull(sex)); flesh(m); c=since(lambda:coat(m,'coat',sex)); beard(m,RED,0,**BEARDS[style])
    for o in c: o.is_holdout=True
    out_(d,f'beard_{style}')
def dress(d,sex,kind):
    m=start(sex,skull(sex)); flesh(m); c=since(lambda:coat(m,kind,sex)); out_(d,f'dress_{sex}_{kind}')
    if kind!='coat': return
    # the studs of rank: on the collar, beside the seam
    dg=bpy.context.evaluated_depsgraph_get(); cam=bpy.context.scene.camera.location; j=jaw(m); S=[]
    for i in range(3):
        at=Vector((.20+.17*i,j[1]-1.5,j[2]-.44+.035*i)); hit,loc,nn,*_=bpy.context.scene.ray_cast(dg,at,Vector((0,1,0)))
        if hit: bead(loc+nn*.01,.052,GREEN,.3); S.append(bpy.context.object)
    for o in c: o.is_holdout=True
    for i,o in enumerate(S): o.hide_render=True
    for i,o in enumerate(S): o.hide_render=False; out_(d,f'rank_{sex}_{i+1}')
JOBS=[('bare',s,'') for s in SKULL]+[('dress',s,k) for s in SKULL for k in DRESS]+[('hair',s,h) for s in HAIR for h in HAIR[s]]+[('beard','male',b) for b in BEARDS]+[('face',p,b) for p in PEOPLE for b in YRS]+[('brows',p,b) for p in PEOPLE for b in YRS]
if __name__=='__main__':
    d,part,parts,only=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4:]; os.makedirs(d,exist_ok=True)
    for i,j in enumerate([j for j in JOBS if not only or '_'.join(j).strip('_') in only]):
        n='_'.join(j).strip('_')
        if i%parts!=part or os.path.exists(f'{d}/{n}.done'): continue
        t=time.time()
        try: dict(bare=bare,dress=dress,hair=hair_,beard=beard_,face=face,brows=brows)[j[0]](d,*j[1:]); open(f'{d}/{n}.done','w').close(); print('done',n,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,flush=True); traceback.print_exc()
