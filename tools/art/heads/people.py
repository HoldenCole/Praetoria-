"""The people of Praetoria as modelled heads: no image model, no photographs. One identity = one set of face genes, aged from
child to elder, so a face keeps its nose for life. Heads, skins and eyes are MakeHuman's (CC0); hair, dress, light and finish are ours.
   PORTRAIT_KIT=/path/to/kit kit/bv/bin/python people.py OUT_DIR PART PARTS [name_age ...]
Each picture is made twice from the same head: `flesh` (alive) and `stone` (carved). finish.py makes the engraving and packs all three."""
import sys, time, zlib, json
from roman import *
from gear import genes, loose, drape, cloak
nm0=lambda o:not o.name.startswith('beard')
AGE=dict(child=9,youth=18,adult=34,older=54,elder=76)
# ancestry: descent of the bones, which skins, tint of the skin, hair colours, eye colours, and how tightly the hair curls
A=dict(
 mediterranean=dict(mix=dict(caucasian=.92,african=.08),skin='caucasian',tint=(.97,.90,.83),hue=[(.012,.008,.006),(.03,.015,.008),(.05,.024,.012)],eye=['brown','brown','brownlight'],curl=.45),
 northern=dict(mix=dict(caucasian=1.),skin='caucasian',tint=(1,.99,.99),hue=[(.24,.13,.05),(.10,.038,.014),(.06,.028,.012),(.17,.05,.015)],eye=['blue','grey','green','bluegreen'],curl=.18),
 levantine=dict(mix=dict(caucasian=.8,african=.1,asian=.1),skin='caucasian',tint=(.90,.80,.70),hue=[(.010,.007,.006),(.02,.011,.007)],eye=['brown','brownlight'],curl=.55),
 african=dict(mix=dict(african=1.),skin='african',tint=(1,1,1),hue=[(.008,.006,.005)],eye=['brown'],curl=1.5),
 east_asian=dict(mix=dict(asian=1.),skin='asian',tint=(1,1,1),hue=[(.007,.006,.006),(.014,.009,.007)],eye=['brown'],curl=.04),
 south_asian=dict(mix=dict(caucasian=.68,asian=.12,african=.2),skin='caucasian',tint=(.68,.53,.42),hue=[(.008,.006,.005)],eye=['brown'],curl=.25),
 steppe=dict(mix=dict(asian=.62,caucasian=.38),skin='asian',tint=(.92,.84,.76),hue=[(.012,.008,.006),(.03,.015,.008)],eye=['brown','brownlight'],curl=.12))
A['eastasian']=A['east_asian']; A['southasian']=A['south_asian']
IVORY=(.62,.57,.47); SLATE=(.055,.062,.078); INK=(.022,.024,.032); UMBER=(.16,.085,.045); MOSS=(.075,.09,.055); WINE=(.13,.028,.036); STEEL=(.16,.19,.23)
def skins(age,race,sex,tint):
    S=lambda a:glob.glob(D+f'skins/{a}_{race}_{sex}/*.png')[0]
    a,b,k=('young','middleage',min(1,max(0,(age-24)/22))) if age<44 else ('middleage','old',min(1,(age-44)/24))
    return skin(S(a),tint,S(b),k)
def stone(col=(.66,.62,.56)):
    """worked marble: veins, a little light inside it, the chisel left in the low places"""
    m,b,L=mat('stone'); N=m.node_tree.nodes; tc=N.new('ShaderNodeTexCoord')
    n=N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value=1.1; n.inputs['Detail'].default_value=9; n.inputs['Distortion'].default_value=1.6; L.new(tc.outputs['Object'],n.inputs['Vector'])
    r=N.new('ShaderNodeValToRGB'); e=r.color_ramp.elements; e[0].position=.46; e[0].color=(*[c*.80 for c in col],1); e[1].position=.53; e[1].color=(*col,1); L.new(n.outputs[0],r.inputs[0])
    ao=N.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.35; ao.samples=4; x=N.new('ShaderNodeMix'); x.data_type='RGBA'; x.blend_type='MULTIPLY'; x.inputs[0].default_value=.75; L.new(r.outputs[0],x.inputs[6]); L.new(ao.outputs[0],x.inputs[7]); L.new(x.outputs[2],b.inputs['Base Color'])
    b.inputs['Roughness'].default_value=.42; b.inputs['Subsurface Weight'].default_value=.18; b.inputs['Subsurface Radius'].default_value=(1,.8,.6); b.inputs['Subsurface Scale'].default_value=.06; b.inputs['Specular IOR Level'].default_value=.4
    g=N.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value=26; g.inputs['Detail'].default_value=5; L.new(tc.outputs['Object'],g.inputs['Vector']); bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.22; bp.inputs['Distance'].default_value=.02; L.new(g.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal']); return m
def jaw(m):
    """the underside of the chin: where the profile, followed down from the mouth, turns back toward the neck"""
    P_=sorted((x for x in m.W[np.unique(m.tri)] if abs(x[0])<.05 and x[1]<m.ear[1]-.3 and m.mouth[2]-1.2<x[2]<m.mouth[2]-.15),key=lambda x:-x[2]); f=min(x[1] for x in P_); return next((q for q in P_ if q[1]>f+.14 and q[2]<m.mouth[2]-.25),P_[-1])
def suit(m,col,trim=None):
    """the Reach's everyday dress: a close coat with a standing collar, its edge bound in another cloth"""
    b=jaw(m); ny=m.ear[1]+.12; top=lambda y: b[2]-.36+.16*(np.clip(y-ny+.6,0,1.2) if isinstance(y,np.ndarray) else min(1.2,max(0,y-ny+.6)))
    cloth('suit',m,lambda p:p[2]<top(p[1]) and p[2]>m.top-6,.10,lambda v:folds((1,.15,.1),7,.04,3)(v)*np.clip((b[2]-1.15-v[:,2])/.5,0,1),col,rough=.7,sub=4,band=(lambda v:(v[:,2]-top(v[:,1])+.10)/.02,trim) if trim else None)
_two=strands
def strands(name,paths,rad,mt):
    """no lock falls across the face"""
    global _M
    if _M is not None and not name.startswith('beard'):
        x,y,z=paths[...,0],paths[...,1],paths[...,2]; bad=((np.abs(x)<.62)&(y<_M.ear[1]-.45)&(z<_M.eye[2]+_M.h*.34)&(z>_M.mouth[2]-1.0)).any(1); paths=paths[~bad]
        if not len(paths): return
    _two(name,paths,rad,mt)
_M=None
import roman, gear; roman.strands=strands; gear.strands=strands
def ringcollar(m,col,h=.0):
    """an officer's gorget: a plain metal ring standing round the neck"""
    b=m.chin; import bpy as B; B.ops.mesh.primitive_torus_add(major_radius=.86,minor_radius=.075,location=(0,m.ear[1]+.10,b[2]-.98+h),rotation=(-.28,0,0),major_segments=96); o=B.context.object; o.scale=(1.06,.98,1.5); M,bb,L=mat('ring'); bb.inputs['Base Color'].default_value=(*col,1); bb.inputs['Metallic'].default_value=1; bb.inputs['Roughness'].default_value=.34; o.data.materials.append(M); B.ops.object.shade_smooth()
def spec(name,man):
    """everything about one identity that does not change with age"""
    r=np.random.default_rng(zlib.crc32(name.encode())); a=A[man['ancestry'].replace(' ','_').replace('-','_')]; sex=man['sex']; g,wt,mu,brow=genes(sex,int(r.integers(1000)),int(r.integers(9)))
    if a['skin']!='caucasian' or 'african' in a['mix'] and a['mix']['african']>.5: g={k:v*(.55 if k.startswith(('nose/','mouth/','eyes/')) else .8) for k,v in g.items()}   # leave the ancestry its own nose, mouth and eyes
    return dict(sex=sex,a=a,genes=g,wt=wt,mu=mu,brow=brow,hue=a['hue'][int(r.integers(len(a['hue'])))],eye=a['eye'][int(r.integers(len(a['eye'])))],cut=int(r.integers(5)),chin=int(r.integers(5)),coat=int(r.integers(6)),wrap=int(r.integers(5)),bald=float(r.random()),curl=a['curl']*float(r.uniform(.7,1.2)))
def hair(m,s,age,sex,grey,thin=1):
    c,cu,h=s['cut'],s['curl'],s['hue']; n=lambda k:int(k*thin)
    if sex=='female':
        if age<13: return loose(m,h,0) if cu<1 else crop(m,h,0,0,.42,1.5,n(30000),.2)
        if cu>=1: return (crop(m,h,grey,0,.16,1.3,n(34000),.2) if c<2 else comb_back(m,h,grey,part=False,tower=.8) if c<4 else crop(m,h,grey,0,.6,1.7,n(36000),.1))
        if age<20 and c%2: return loose(m,h,grey)
        return [lambda:comb_back(m,h,grey,wave=.06),lambda:comb_back(m,h,grey,wave=.2,vol=.2,bun=(.34,.35,.75)),lambda:comb_back(m,h,grey,wave=.36,vol=.15),lambda:comb_back(m,h,grey,part=False,wave=.05),lambda:loose(m,h,grey) if age<60 else comb_back(m,h,grey,wave=.2)][c]()
    if cu>=1: return crop(m,h,grey,(0 if age<45 else .5*s['bald']+(.25 if age>65 else 0)),[.09,.14,.10,.30,.07][c],1.3,n(36000),.2)
    b=0 if age<40 else (.55 if age<65 else .95)*s['bald']
    return [lambda:crop(m,h,grey,b,.34,cu,n(28000)),lambda:crop(m,h,grey,b,.13,cu*.3,n(32000)),lambda:crop(m,h,grey,max(b,.12),.46,cu*.6,n(28000),-.9),lambda:crop(m,h,grey,b,.36,.06,n(30000),1.3),lambda:crop(m,h,grey,max(b,.04),.72,cu,n(27000),-.9)][c]()
def dressed(m,s,age,sex):
    """a coat for everyone; a mantle or a gorget on the grown"""
    col=[SLATE,INK,UMBER,MOSS,WINE,STEEL][s['coat']]; suit(m,col,[IVORY,(.30,.27,.22),IVORY,(.30,.27,.22),IVORY,INK][s['coat']]); w=s['wrap']
    if age<13: return
    if w in(0,1): drape(m,IVORY if w==0 else [WINE,STEEL,SLATE,IVORY,INK,UMBER][s['coat']],seed=s['coat']+2,edge=(col if w==0 else (.42,.36,.26)))
    elif w==2 and sex=='male' and age>=18: ringcollar(m,(.42,.40,.37))
    elif w==3: cloak(m,[INK,UMBER,SLATE,STEEL,INK,WINE][s['coat']])
def build(s,age,seed,size,samples):
    sex=s['sex']; g=dict(s['genes']); 
    if age<13: g={k:v*.5 for k,v in g.items() if 'eyebrows' not in k}; g['eyebrows/eyebrows-angle-up']=.9; g['eyebrows/eyebrows-trans-up']=.5; g['mouth/mouth-angles-up']=.35   # an open face
    reset(size,size,samples); hv=body(sex,age,g,s['wt']+(.08 if age>40 else 0),s['mu'],s['a']['mix']); m=Man(hv,seed); globals()['_M']=m; grey=float(np.clip((age-40)/32,0,1))**1.2*(.95)
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(age,s['a']['skin'],sex,s['a']['tint']),2); m.eyes=eyes(hv,s['eye']); m.fuzz=[]; br=s['brow']; hb=tuple(x*(1-grey)*1.1+.33*grey for x in s['hue'])
    for q,c in((f'eyebrows/eyebrow{br:03d}/eyebrow{br:03d}',hb),('eyelashes/eyelashes01/eyelashes01',(.02,.012,.008))):
        x,uv,F,Fu=fit(D+q+'.mhclo',hv); m.fuzz.append(mesh('e',x,F,uv,Fu,cut(D+q+'.png',c)))
    hair(m,s,age,sex,grey)
    if sex=='male' and age>=25 and s['chin']>=2: beard(m,s['hue'],min(1,grey*1.2),**[dict(length=.05,curl=.05,n=17000),dict(length=.13,curl=max(.2,s['curl']*.6),n=16000),dict(length=.28,curl=max(.35,s['curl']*.6))][s['chin']-2])
    dressed(m,s,age,sex); k=.90 if age<13 else 1; stage((0,m.ear[1]-.25,m.top-1.5*k),3.7*k,20,(.045,.048,.055)); return m
def shot(f): bpy.context.scene.render.filepath=f; bpy.ops.render.render(write_still=True)
def person(out,name,man,band,size=384,samples=7,only=None):
    s=spec(name,man); m=build(s,AGE[band],zlib.crc32(name.encode())%9973,size,samples); sc=bpy.context.scene; sc.render.film_transparent=True; sc.cycles.max_bounces=3; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.cycles.use_adaptive_sampling=True; sc.cycles.adaptive_threshold=.05; sc.render.use_persistent_data=False; sc.render.image_settings.color_mode='RGBA'
    if only!='stone': shot(f'{out}/{name}_{band}.flesh.png')
    # the same head, carved: every surface one stone; the hair in locks as a chisel leaves it, the lashes gone, the eye blank but for its lid
    M=stone(); 
    for o in list(bpy.data.objects):
        if o.type in('LIGHT','CAMERA'): continue
        if o in m.fuzz: 
            if o is m.fuzz[1]: o.hide_render=True; continue
        if o.type=='CURVES':
            n=len(o.data.curves); k=len(o.data.points)//n; p=np.empty(n*k*3,np.float32); o.data.points.foreach_get('position',p); p=p.reshape(n,k,3); r=np.random.default_rng(1); pick=r.random(n)<min(1,(2600 if nm0(o) else 2200)/n); mt=M; nm=o.name; bpy.data.objects.remove(o); _two(nm+'s',p[pick],.034,mt); continue
        o.data.materials.clear(); o.data.materials.append(M)
    shot(f'{out}/{name}_{band}.stone.png')
if __name__=='__main__':
    out,part,parts,only=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4:]; os.makedirs(out,exist_ok=True); F=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../src/Web/wwwroot/img/portraits/manifest.json')))['faces']
    J=[(n,b) for b in('adult','elder','older','youth','child') for n in F if b in F[n]['ages'] if not only or f'{n}_{b}' in only]
    for i,(n,b) in enumerate(J):
        if i%parts!=part or os.path.exists(f'{out}/{n}_{b}.stone.png'): continue
        t=time.time()
        try: person(out,n,F[n],b); print('done',n,b,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,b,flush=True); traceback.print_exc()
