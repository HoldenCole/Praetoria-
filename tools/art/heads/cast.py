"""The cast as the game shows it (the owner chose it, 2026-12-23): plain bones, sculpted hair. MakeHuman's own head hardly touched in its bones, with
the nose, the mouth and the eyes to tell people apart; hair from the MakeHuman community's packs (hair01 CC0; hair02 and hair03 CC-BY, credited in the
game), dyed; beards and close curls are ours; the dress, the paint on the skin and the light are beauty.py's.
   PORTRAIT_KIT=/path/to/kit [SIZE=760] kit/bv/bin/python cast.py OUT_DIR PART PARTS [name_age ...]
The packs are unzipped to kit/data/hairpacks/hair01, hair02 and hair03. finish.py lays the pictures into the game."""
import beauty
from beauty import *
EVEN=('short01','elvs_reverse_french_braid_bun','elvs_double_mh_braid','braid01','elvs_ashley_may_hair','toigo_curled_under_bob')   # their own pictures are streaked in two colours
def wigfile(n): return (glob.glob(D+f'hairpacks/hair0?/**/{n}.mhclo',recursive=True)+glob.glob(D+f'hair/{n}/{n}.mhclo'))[0]
def wig(n,hv,col,grey,sub=1):
    """a sculpted head of hair, fitted to this head and dyed: the weave of its own picture, the colour of the person"""
    p=wigfile(n); x,uv,Fa,Fu=fit(p,hv); d=os.path.dirname(p); tex=None
    for q in glob.glob(d+'/*.mhmat'):
        for l in open(q,errors='replace'):
            a=l.split()
            if a and a[0]=='diffuseTexture' and os.path.exists(os.path.join(d,a[1])): tex=tex or os.path.join(d,a[1])
    M,b,L=mat('wig'); N=M.node_tree.nodes; c=[a*(1-grey)+g*grey for a,g in zip(col,(.50,.48,.45))]
    if tex:
        t=img(M,tex); im=bpy.data.images.load(tex,check_existing=True); px=np.empty(len(im.pixels),np.float32); im.pixels.foreach_get(px); px=px.reshape(-1,4); k=px[:,3]>.5; lum=(px[k][:,:3]@[.3,.59,.11]) if k.any() else np.array([.5]); m0=float(np.median(lum))**2.2+1e-3
        bw=N.new('ShaderNodeRGBToBW'); L.new(t.outputs[0],bw.inputs[0]); r=N.new('ShaderNodeMath'); r.operation='DIVIDE'; r.inputs[1].default_value=m0; L.new(bw.outputs[0],r.inputs[0]); cl=N.new('ShaderNodeClamp'); flat=n in EVEN; cl.inputs[1].default_value=.75 if flat else .35; cl.inputs[2].default_value=1.25 if flat else 2.2; L.new(r.outputs[0],cl.inputs[0])
        s=N.new('ShaderNodeVectorMath'); s.operation='SCALE'; s.inputs[0].default_value=c; L.new(cl.outputs[0],s.inputs['Scale']); L.new(s.outputs[0],b.inputs['Base Color']); 
        if (px[:,3]<.5).mean()>.02: L.new(t.outputs[1],b.inputs['Alpha'])
        bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.35; bp.inputs['Distance'].default_value=.03; L.new(cl.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal'])
    else: b.inputs['Base Color'].default_value=(*c,1)
    b.inputs['Roughness'].default_value=.42; b.inputs['Anisotropic'].default_value=.6; b.inputs['Specular IOR Level'].default_value=.45; b.inputs['Sheen Weight'].default_value=.15; return mesh('wig',x,Fa,uv,Fu,M,sub if len(Fa)<30000 else 0)

FACES=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../src/Web/wwwroot/img/portraits/manifest.json')))['faces']
HERS=['elvs_50s_updo','elvs_hazel_hair','elvs_reverse_french_braid_bun','elvs_ashley_may_hair','toigo_curled_under_bob','braid01','elvs_lady_hippy_hair','ponytail01','elvs_daisy_hair']
HERS_OLD=['elvs_50s_updo','elvs_reverse_french_braid_bun','braid01','ponytail01']
HIS=['culturalibre_hair_05','short04','culturalibre_hair_14','short01','short02','elvs_grump_hair']   # not culturalibre_hair_02: its own file says AGPL
GIRL=['braid01','elvs_hazel_hair','toigo_curled_under_bob','elvs_lady_hippy_hair']; BOY=['culturalibre_hair_05','short02','short01']
def place(name):
    """where a face stands among those of its sex and ancestry, so that no two neighbours share a head of hair"""
    f=FACES[name]; pool=[n for n in FACES if FACES[n]['sex']==f['sex'] and FACES[n]['ancestry']==f['ancestry']]; ways=sorted({(FACES[n]['sex'],FACES[n]['ancestry']) for n in FACES}); return pool.index(name)+2*ways.index((f['sex'],f['ancestry']))
def hairof(name,fem,age,tight):
    k=place(name)
    if tight and not fem: return ('curls',(.06,.12,.20,.09)[k%4])
    if tight: return [('elvs_50s_updo',0),('curls',.30),('elvs_reverse_french_braid_bun',0),('curls',.12),('braid01',0),('elvs_ashley_may_hair',0)][k%6] if 13<=age<60 else [('elvs_50s_updo',0),('curls',.14),('braid01',0)][k%3]
    pool=(GIRL if fem else BOY) if age<13 else (HERS if age<60 else HERS_OLD) if fem else HIS
    if fem and age>=60 and HERS[k%len(HERS)] in HERS_OLD: return (HERS[k%len(HERS)],0)   # she keeps the way she always wore it, where it suits her years
    w=pool[k%len(pool)]; return ({'culturalibre_hair_05':'short01','culturalibre_hair_14':'short02'}.get(w,w) if age>=50 else w,0)   # the two loose styles look moulded in grey
SOFT={'chin/chin-jaw-drop-decr':.35,'chin/chin-bones-decr':.45,'chin/chin-width-decr':.28,'head/head-fat-decr':.12,'neck/neck-scale-horiz-decr':.5,'eyebrows/eyebrows-trans-up':.22,'mouth/mouth-upperlip-volume-incr':.06,'mouth/mouth-lowerlip-volume-incr':.08,**LR('eyes/*-eye-scale-incr',.22),**LR('eyes/*-eye-bag-decr',.4),**LR('cheek/*-cheek-bones-incr',.15)}
def nature(s,name,fem,kid):
    """what tells one face from another: much in the nose, the mouth and the eyes, a hair's breadth in the bones"""
    r=np.random.default_rng(zlib.crc32(name.encode())+11); k=.45 if kid else 1; g={}
    def ax(n,amp,lo='decr',hi='incr',mid=0):
        v=float(np.clip(r.normal(mid,.55),-1,1))*amp*k
        for q in ([n] if '*' not in n else [n.replace('*',z) for z in 'lr']): g[f'{q}-{hi if v>0 else lo}']=abs(v)
    ax('nose/nose-scale-vert',.40); ax('nose/nose-width2',.35,mid=-.15); ax('nose/nose-width3',.40,mid=-.25 if fem else 0); ax('nose/nose-point',.45,'down','up',.15 if fem else 0); ax('nose/nose-curve',.40,'concave','convex',-.15 if fem else .1); ax('nose/nose-hump',.35 if fem else .55); ax('nose/nose-volume',.25,mid=-.2 if fem else 0); ax('nose/nose-point-width',.30)
    ax('mouth/mouth-scale-horiz',.40); ax('mouth/mouth-upperlip-volume',.35,mid=.2 if fem else 0); ax('mouth/mouth-lowerlip-volume',.35,mid=.2 if fem else 0); ax('mouth/mouth-cupidsbow',.40); ax('mouth/mouth-trans',.20,'down','up')
    ax('eyes/*-eye-scale',.28,mid=.55 if fem else .2); ax('eyes/*-eye-corner2',.45,'down','up',.15); ax('eyes/*-eye-corner1',.25,'down','up'); ax('eyes/*-eye-eyefold',.35,'down','up'); ax('eyes/*-eye-trans',.22,'in','out'); ax('eyes/*-eye-height2',.14)
    ax('eyebrows/eyebrows-trans',.35,'down','up',.45 if fem else 0); ax('eyebrows/eyebrows-angle',.20,'down','up',.15); ax('chin/chin-width',.22,mid=-.5 if fem else .1); ax('chin/chin-height',.14); ax('chin/chin-prominent',.18); ax('cheek/*-cheek-volume',.14); ax('cheek/*-cheek-bones',.12); ax('head/head-fat',.22,mid=-.2)
    for q in(('head/head-oval','head/head-round','head/head-diamond','head/head-invertedtriangular') if fem else ('head/head-oval','head/head-square','head/head-rectangular','head/head-round')): g[q]=float(r.random())*.28*k
    g['mouth/mouth-angles-up']=.30+.15*float(r.random())
    e=max(s['a']['mix'],key=s['a']['mix'].get)
    if fem and not kid:
        for q,v in SOFT.items(): g[q]=g.get(q,0)*.6+v
        if e!='asian': g['eyebrows/eyebrows-angle-up']=.35 if e=='african' else .08   # each mesh has its own brow: this is what lays it level
        else:   # this mesh frowns by itself: leave its brow alone and open the eye
            g={q:v for q,v in g.items() if not any(x in q for x in('eye-corner2-down','eye-scale-decr','eyefold','eyebrows-angle'))}; g['mouth/mouth-upperlip-height-decr']=.1
            for q,v in LR('eyes/*-eye-scale-incr',.15).items(): g[q]=g.get(q,0)+v
    g[f"expression/units/{'caucasian' if e=='asian' else e}/mouth-corner-puller"]=(.20+.10*float(r.random())) if fem or kid else .05+.09*float(r.random())   # at ease, not scowling
    if kid: g.update({'forehead/forehead-scale-vert-decr':.25,**LR('cheek/*-cheek-volume-incr',.12)})
    return g
def person(out,name,band):
    size=int(os.environ.get('SIZE','760')); s=spec(name,FACES[name]); age=AGE[band]; sex=s['sex']; fem=sex=='female'; kid=age<13; tight=s['a']['curl']>=1; seed=zlib.crc32(name.encode())%9973; k=place(name); yrs=(7 if kid else 25 if fem and age==34 else age) if age<40 else 40+(age-40)*.75
    r=np.random.default_rng(seed+3); s['hue']=s['a']['hue'][k%len(s['a']['hue'])]; s['eye']=s['a']['eye'][k%len(s['a']['eye'])]; s['cover']=0; s['coat']=(k*5+seed)%6; s['wrap']=(k+seed)%5; tone=float(r.uniform(.90,1.25 if s['a']['skin']=='african' else 1.04)); s['a']={**s['a'],'tint':tuple(min(1,c*tone) for c in s['a']['tint'])}
    if fem and s['a']['mix']=={'asian':1.}: s['a']['mix']={'asian':.72,'caucasian':.28}
    turn=17; reset(size,size,20); hv=body(sex,yrs,nature(s,name,fem,kid),(.38+.10*float(r.random())) if fem else (.44+.14*float(r.random())),.22 if fem else .6,s['a']['mix']); m=Man(hv,seed); people._M=m; grey=float(np.clip((age-42)/30,0,1))**1.1*.95
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(yrs,s['a']['skin'],sex,s['a']['tint']),2); paintskin(m,m.body,s,age,grey); m.eyes=eyes(hv,s['eye']); look(m.eyes,turn-3); iris(m.eyes)
    br='001' if fem or kid else ('012','001','012','009')[k%4]
    for q,c in((f'eyebrows/eyebrow{br}/eyebrow{br}',tuple(a*(1-grey)+c*grey for a,c in zip(s['hue'],(.22,.20,.17)))),('eyelashes/eyelashes01/eyelashes01',(.02,.01,.01))):
        x,uv,Fa,Fu=fit(D+q+'.mhclo',hv); mesh('e',x,Fa,uv,Fu,cut(D+q+'.png',c))
    w,L_=hairof(name,fem,age,tight)
    if w=='curls': crop(m,s['hue'],grey,0,L_,1.25,46000,.2)
    else: wig(w,hv,s['hue'],grey)
    ch=(0,2,1,0,2)[k%5] if not fem and age>=25 else 0
    if ch: beard(m,s['hue'],min(1,grey*1.15),**(dict(length=.05,curl=.05,n=24000) if ch==1 else dict(length=.11,curl=.25,n=26000)))
    dressed(m,s,age,sex); tailor(s,age); z=.88 if kid else 1; studio((0,m.ear[1]-.25,m.top-1.33*z),3.74*z,turn)
    sc=bpy.context.scene; sc.render.film_transparent=True; sc.cycles.max_bounces=4; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.cycles.use_adaptive_sampling=True; sc.cycles.adaptive_threshold=.04; sc.render.image_settings.color_mode='RGBA'; sc.view_settings.exposure={'african':.5}.get(s['a']['skin'],0)
    shot(f'{out}/{name}_{band}.{os.getpid()}.tmp.png'); os.replace(f'{out}/{name}_{band}.{os.getpid()}.tmp.png',f'{out}/{name}_{band}.png')
if __name__=='__main__':
    out,part,parts,only=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4:]; os.makedirs(out,exist_ok=True)
    J=[(n,b) for b in('adult','elder','older','youth','child') for n in FACES if b in FACES[n]['ages'] if not only or f'{n}_{b}' in only]
    for i,(n,b) in enumerate(J):
        if i%parts!=part or os.path.exists(f'{out}/{n}_{b}.png'): continue
        t=time.time()
        try: person(out,n,b); print('done',n,b,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,b,flush=True); traceback.print_exc()
