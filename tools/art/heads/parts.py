"""People in parts. One skull for each sex; a face differs from another only inside the oval of the eyes, the nose and the mouth, so any head
of hair, beard or collar drawn once sits on every face. Hair, beards, brows and dress are drawn in code colours (what takes the dye in one channel, the
shine in another) and dyed when the picture is put together, so one drawing gives every colour. All pictures are kept in linear light (EXR);
partsheet.py packs them.
   PORTRAIT_KIT=/path/to/kit [SIZE=760] kit/bv/bin/python parts.py OUT_DIR [job, or a pattern ...]"""
import cast
from cast import *
import wardrobe
from wardrobe import *
YRS=dict(child=8,youth=16,adult=27,older=50,elder=72)
MOODS=('calm','stern','warm','proud'); KID=('calm','warm')
L_=lambda q,v:{q.replace('*',z):v for z in('left','right')}
MOOD=dict(calm={**L_('eye-*-opened-up',.22)},
 warm={'mouth-corner-puller':.62,**L_('eye-*-slit',.10),**L_('eyebrows-*-up',.18)},
 stern={**L_('eyebrows-*-down',.95),'mouth-compression':.55,'mouth-depression':.28,**L_('eye-*-slit',.30)},
 proud={**L_('eyebrows-*-extern-up',.62),**L_('eye-*-closure',.16),'mouth-corner-puller':.14,'mouth-elevation':.10,'mouth-depression':.14})
def mood(k,mix): e=max(mix,key=mix.get); return {f'expression/units/{e}/{q}':v for q,v in MOOD[k].items()}
# three natures, so that no two faces of a people are told apart by their hair alone; each is laid over the dice of the name
N='nose/nose-'; Mo='mouth/mouth-'
NATURE=dict(
 fine={N+'width3-decr':.45,N+'point-width-decr':.45,N+'point-up':.35,N+'scale-vert-decr':.25,**LR('eyes/*-eye-scale-incr',.35),**LR('eyes/*-eye-corner2-up',.30),Mo+'scale-horiz-decr':.30,Mo+'cupidsbow-incr':.4},
 hawk={N+'hump-incr':.55,N+'scale-vert-incr':.45,N+'point-down':.35,N+'width2-decr':.35,**LR('eyes/*-eye-height2-decr',.30),**LR('eyes/*-eye-push1-in',.3),'eyebrows/eyebrows-angle-up':.30,Mo+'upperlip-volume-decr':.30,Mo+'scale-horiz-incr':.25},
 full={N+'width3-incr':.40,N+'point-width-incr':.40,N+'curve-concave':.30,Mo+'upperlip-volume-incr':.45,Mo+'lowerlip-volume-incr':.50,Mo+'scale-horiz-incr':.35,**LR('eyes/*-eye-corner2-down',.35),**LR('eyes/*-eye-eyefold-down',.35)})
PEOPLE={f'{x}{k[:2]}{i+1}':dict(sex=sex,a=k,seed=f'{x}{k[:2]}{i}q',nature=n) for x,sex in(('f','female'),('m','male')) for k in('african','east_asian','levantine','mediterranean','northern','south_asian','steppe') for i,n in enumerate(NATURE)}
C_=lambda l,c,n:dict(curls=(l,c,n))
HAIR=dict(female=dict(swept='elvs_hazel_hair',updo='elvs_50s_updo',bun='elvs_reverse_french_braid_bun',knot='elvs_braid_bun',rows='elvs_braided_rows',waves='elvs_ashley_may_hair',long='long01',halfup='elvs_island_princess_hair',aside='elvs_short_side_do',curved='toigo_inverted_bob',straight='toigo_curled_under_bob',fringe='toigo_blunt_bob_with_bangs',ends='elvs_that_80s_babe_hair',tied='ponytail01',loose='culturalibre_hair_05',bob='braid01',side='elvs_keylth_hair',curls=C_(.62,1.25,60000),crop=C_(.13,1.25,46000),shaved=C_(.022,0,70000)),
 male=dict(waves='culturalibre_hair_05',tousled='culturalibre_hair_06',up='elvs_maxwell_hair',rows='elvs_braided_rows',sweep='elvs_grump_hair',half='faydaen_hair_1',long='long01',tied='ponytail01',cropped='short01',short='short02',back='short04',crop=C_(.11,1.25,46000),curls=C_(.34,1.25,56000),thin=dict(curls=(.10,.12,40000),bald=.62),shaved=C_(.022,0,70000)),
 child=dict(bob='braid01',long='long01',fringe='toigo_curled_under_bob_with_bangs',tied='ponytail01',rows='elvs_braided_rows',straight='toigo_curled_under_bob',short='short02',cropped='short01',waves='culturalibre_hair_05',tousled='culturalibre_hair_06',crop=C_(.12,1.25,46000)))
BEARDS=dict(stubble=dict(stub=True,n=34000),tash=dict(length=.13,curl=.06,n=60000,lip=True),short=dict(length=.060,curl=.05,n=30000),full=dict(length=.20,curl=.3,n=30000),long=dict(length=.52,curl=.35,n=30000))
SKULL={'female':({**SOFT,'head/head-oval':.18,'head/head-fat-decr':.20,**LR('cheek/*-cheek-volume-decr',.05)},.40,.22,27),'male':({'head/head-oval':.12,'chin/chin-prominent-incr':.10,'head/head-fat-decr':.22},.46,.52,27),'child':({'forehead/forehead-scale-vert-decr':.2,**LR('cheek/*-cheek-volume-incr',.10)},.45,.4,7)}
_S={}
def skull(sex):
    if sex not in _S: g,w,mu,y=SKULL[sex]; _S[sex]=body('male' if sex=='child' else sex,y,g,w,mu,{'caucasian':.72,'african':.12,'asian':.16})
    return _S[sex]
def onskull(hv,sex):
    """this face laid into the shared skull: carried over whole, then let in only inside the oval"""
    c=skull(sex); m=Man(c,1); W=m.W; zc=(m.eye[2]+m.mouth[2])/2; d=np.hypot(W[:,0]/.98,(W[:,2]-zc)/np.where(W[:,2]>zc,1.02,.98)); front=np.clip((m.ear[1]-.12-W[:,1])/.35,0,1); w=np.clip((1-d)/.36,0,1); w=w*w*(3-2*w)*front
    for f,q in zip(BASE[2],BASE[4]):
        if 'hair' in q: w[list(f)]=0
    ix=np.unique(m.tri); far=ix[(w[ix]<.01)&(W[ix][:,2]>m.chin[2]-.2)]; a,b=hv[far],c[far]; a0,b0=a.mean(0),b.mean(0); u,sv,vt=np.linalg.svd((a-a0).T@(b-b0)); R=u@vt; k=sv.sum()/((a-a0)**2).sum(); return c+w[:,None]*(((hv-a0)@R)*k+b0-c)
def start(sex,hv,code=True):
    reset(int(os.environ.get('SIZE','760')),int(os.environ.get('SIZE','760')),28); m=Man(hv,7); people._M=m; c=Man(skull(sex),7) if hv is not skull(sex) else m; z=.86 if sex=='child' else 1; studio((0,c.ear[1]-.25,c.top-1.42*z),3.86*z,17); s=bpy.context.scene
    s.render.film_transparent=True; s.cycles.max_bounces=4; s.render.threads_mode='FIXED'; s.render.threads=1; s.cycles.use_adaptive_sampling=True; s.cycles.adaptive_threshold=.03; i=s.render.image_settings; i.file_format='OPEN_EXR'; i.color_depth='16'; i.color_mode='RGBA'
    if code:
        for o in s.objects:
            if o.type=='LIGHT': o.data.color=(1,1,1)
        s.world.node_tree.nodes['Background'].inputs[0].default_value=(.05,.05,.05,1)
    return m
def out_(d,n): t=f'{d}/{n}.{os.getpid()}.exr'; shot(t); os.replace(t,f'{d}/{n}.exr')
def flesh(m,hold=True):
    m.body=mesh('b',m.hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],None,2); M,b,L=mat('plain'); b.inputs['Base Color'].default_value=(.4,.4,.4,1); b.inputs['Roughness'].default_value=1; m.body.data.materials.append(M); m.body.is_holdout=hold; return m.body
def dyed(*a,**k):
    m,b,L=mat('hair'); b.inputs['Base Color'].default_value=(*RED,1); b.inputs['Roughness'].default_value=.46; b.inputs['Specular IOR Level'].default_value=.4; return m
roman.hairmat=dyed; people.hairmat=dyed; beauty.hairmat=dyed
def since(f):
    a=set(bpy.context.scene.objects); f(); return [o for o in bpy.context.scene.objects if o not in a]
def border(m,lo,hi):
    """draw only the part of the picture that holds this box"""
    from bpy_extras.object_utils import world_to_camera_view as w; s=bpy.context.scene; bpy.context.view_layer.update(); q=np.array([w(s,s.camera,Vector((x,y,z)))[:2] for x in(lo[0],hi[0]) for y in(lo[1],hi[1]) for z in(lo[2],hi[2])]); r=s.render; r.use_border=True; r.use_crop_to_border=False; r.border_min_x,r.border_min_y=np.clip(q.min(0)-.01,0,1); r.border_max_x,r.border_max_y=np.clip(q.max(0)+.01,0,1)
def flesh_of(pid,band,feel):
    p=PEOPLE[pid]; sex=p['sex']; fem=sex=='female'; a=dict(A[p['a']]); y=YRS[band]; yrs=y if y<40 else 40+(y-40)*.8; kid=band=='child'; k=.45 if kid else .8 if band=='youth' else 1
    g={q:v*.55 for q,v in nature(dict(a=a),p['seed'],fem,kid).items()} if not kid else nature(dict(a=a),p['seed'],fem,kid)
    for q,v in NATURE[p['nature']].items(): g[q]=g.get(q,0)+v*k
    if fem and not kid: g.update({q:g.get(q,0)+v for q,v in {**LR('eyes/*-eye-scale-incr',.22),**LR('eyes/*-eye-height2-incr',.12)}.items()})
    for q,v in mood(feel,a['mix']).items(): g[q]=v*(.8 if kid else 1)
    return p,sex,fem,a,y,yrs,'child' if kid else sex,onskull(body(sex,yrs,g,.45 if kid else .42 if fem else .48,.4 if kid else .22 if fem else .55,a['mix']),'child' if kid else sex)
def face(d,pid,band,feel):
    """a face at an age in a mood: the flesh with brown eyes in it; the same eyes blue, and the mask of the eye, from which the iris is cut; two pairs of brows"""
    n=f'{pid}_{band}_{feel}'; p,sex,fem,a,y,yrs,sk,hv=flesh_of(pid,band,feel); s=dict(sex=sex,a=a,hue=(.05,.03,.02),cover=-1,bald=0)
    m=start(sk,hv,False); m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(yrs,a['skin'],sex,tuple(a['tint'])),2); paintskin(m,m.body,s,y,0); lash=mesh('e',*(lambda q:(q[0],q[2],q[1],q[3]))(fit(D+'eyelashes/eyelashes01/eyelashes01.mhclo',hv)),cut(D+'eyelashes/eyelashes01/eyelashes01.png',(.02,.01,.01)))
    if a['skin']=='african' or a['tint'][0]<.75:
        for o in bpy.context.scene.objects:   # the cool light at the edge turns deep skin to slate
            if o.type=='LIGHT' and o.data.color[2]>o.data.color[0]: o.data.color=(1,.88,.76); o.data.energy*=.8
    e=eyes(hv,'brown'); look(e,14); iris(e)
    if feel!='calm': zc=(m.eye[2]+m.mouth[2])/2; border(m,(-1.02,m.mouth[1]-.3,zc-1.04),(1.02,m.ear[1]-.12,zc+1.08))   # a mood moves nothing outside the oval
    out_(d,f'face_{n}')
    b=(-m.eye[0]-.32,m.eye[1]-.35,m.eye[2]-.2),(m.eye[0]+.32,m.eye[1],m.eye[2]+.2); bpy.data.objects.remove(e); e=eyes(hv,'blue'); look(e,14); iris(e); border(m,*b); out_(d,f'blue_{n}')
    lash.hide_render=True; m.body.is_holdout=True; out_(d,f'eyemask_{n}')
    for i,br in enumerate(('001','012') if fem or band=='child' else ('012','009')):
        m=start(sk,hv); flesh(m); q=D+f'eyebrows/eyebrow{br}/eyebrow{br}'; x,uv,Fa,Fu=fit(q+'.mhclo',hv); mesh('e',x,Fa,uv,Fu,cut(q+'.png',RED)); border(m,(-.85,m.eye[1]-.4,m.eye[2]-.1),(.85,m.eye[1]+.2,m.eye[2]+.6)); out_(d,f'brow_{n}_{i+1}')
def hair_(d,sex,style):
    m=start(sex,skull(sex)); b=flesh(m); c=since(lambda:wear(m,'coat',sex))
    def do():
        w=HAIR[sex][style]
        if isinstance(w,dict): l,c_,n=w['curls']; crop(m,RED,0,w.get('bald',0),l,c_,n,.2)
        else: wig(w,m.hv,RED,0)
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
    for o in since(lambda:wear(m,'coat',sex)): o.data.materials.clear(); o.data.materials.append(b.data.materials[0])
    out_(d,f'bare_{sex}')
def whiskers(m,length=.2,curl=.3,n=30000,stub=False,lip=False):
    """a beard kept clear of the lips: what grows above the mouth is short, whatever hangs from the chin"""
    j=m.chin
    def ok(p):
        a,y=m.uvw(p); d=np.degrees(a); up=np.interp(d,[0,12,20,32,48,62,74,86],[-.50,-.50,-.60,-.74,-.70,-.42,-.12,.05]); lo=np.interp(d,[0,30,60,90],[j[2]-.12,j[2]-.05,j[2]+.35,j[2]+.75]); w=np.hypot(p[:,0]/.36,(p[:,2]-m.mouth[2])/.145)<1
        k=(y<up+m.r.normal(0,.03,len(p)))&(p[:,2]>lo+m.r.normal(0,.05,len(p)))&(d<84)&~w&(p[:,1]<m.ear[1]+.05); return k&(p[:,2]>m.mouth[2]-.06)&(np.abs(p[:,0])<.46) if lip else k
    p,nn=m.roots(n,ok,EARS|LIPS); down=lambda q:np.stack([q[:,0]*.25,np.full(len(q),-.25),np.full(len(q),-1.)],1)
    if stub: roman.two('beard',np.stack([p,p+nn*.012+[0,0,-.012],p+nn*.016+[0,0,-.03]],1),.0035,RED,0,m.r); return
    over=(p[:,2]>m.mouth[2])&(np.abs(p[:,0])<.44); L=length*(1+.5*np.exp(-((p[:,0]/.35)**2))*~over); L=L*np.interp(np.degrees(m.uvw(p)[0]),[0,35,60,84],[1,.85,.40,.14]) if length>.1 else L; L=np.where(over,np.minimum(length*1.2,.065+.10*np.clip((p[:,2]-m.mouth[2]-.14)/.2,0,1)+.12*np.clip((np.abs(p[:,0])-.24)/.2,0,1)),L)
    side=lambda q:np.stack([np.where(q[:,2]>m.mouth[2]-.05,np.sign(q[:,0])*1.1,q[:,0]*.25),np.full(len(q),-.25),np.where(q[:,2]>m.mouth[2]-.05,-.55,-1.)],1); roman.two('beard',grow(m,p,nn,side,L,8,.35,curl*1.2,24,.3,.04),.0042,RED,0,m.r)
def beard_(d,sex,style):
    m=start(sex,skull(sex)); flesh(m); c=since(lambda:wear(m,'coat',sex)); whiskers(m,**BEARDS[style])
    for o in c: o.is_holdout=True
    out_(d,f'beard_{style}')
def dress(d,sex,kind):
    m=start(sex,skull(sex)); flesh(m); c=since(lambda:wear(m,kind,sex)); out_(d,f'dress_{sex}_{kind}')
    if kind not in('coat','uniform'): return
    # the studs of rank: on the collar, beside the seam
    dg=bpy.context.evaluated_depsgraph_get(); j=jaw(m); S=[]
    for i in range(5):
        at=Vector((.16+.145*i,j[1]-1.5,j[2]-.44+.028*i)); hit,loc,nn,*_=bpy.context.scene.ray_cast(dg,at,Vector((0,1,0)))
        if hit: S.append(stud(loc+nn*.01,.046,1))
    for o in c: o.is_holdout=True
    for o in S: o.hide_render=True
    for i,o in enumerate(S): o.hide_render=False; out_(d,f'rank_{sex}_{kind}_{i+1}')
def worn(d,sex,kind):
    """on the head or at the ears: drawn on the bare head"""
    m=start(sex,skull(sex)); flesh(m); (crown if kind in('circlet','laurel') else ears)(m,kind); out_(d,f'worn_{sex}_{kind}')
def babe_(d,sex,kind):
    """a child of under three, whole: swaddled in undyed wool, it needs no parts"""
    import babe; n=int(os.environ.get('SIZE','760')); babe.babe(d,next(k for k in babe.KINDS if k[:2]==kind),int(sex=='female'),n,28,lambda:out_(d,f'babe_{sex}_{kind}'))
GROWN=('female','male')
JOBS=[('bare',s,'') for s in SKULL]+[('dress',s,k) for s in GROWN for k in GARB]+[('dress','child',k) for k in('coat','stole','mantle')]+[('worn',s,k) for s in GROWN for k in('circlet','laurel')]+[('worn','female',k) for k in('studs','drops','hoops')]+[('hair',s,h) for s in HAIR for h in HAIR[s]]+[('beard','male',b) for b in BEARDS]
FACES_=[('face',p,b,f) for n in range(3) for f in MOODS for b in('adult','older','elder','youth','child') if b!='child' or f in KID for p in PEOPLE if p[-1]==str(n+1)]
JOBS+=[('babe',s,k) for s in GROWN for k in('af','ea','le','me','no','so','st')]+FACES_
DO=dict(bare=bare,dress=dress,hair=hair_,beard=beard_,face=face,worn=worn,babe=babe_)
if __name__=='__main__':
    # run several at once with the same OUT_DIR: each takes the next job nobody has (OUT/name.lock)
    import fnmatch; d,only=sys.argv[1],sys.argv[2:]; os.makedirs(d,exist_ok=True)
    for j in JOBS:
        n='_'.join(j).strip('_')
        if (only and not any(fnmatch.fnmatch(n,q) for q in only)) or os.path.exists(f'{d}/{n}.done'): continue
        try: os.close(os.open(f'{d}/{n}.lock',os.O_CREAT|os.O_EXCL))
        except FileExistsError: continue
        t=time.time()
        try: DO[j[0]](d,*j[1:]); open(f'{d}/{n}.done','w').close(); print('done',n,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,flush=True); traceback.print_exc()
