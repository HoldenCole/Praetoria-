"""The people of Praetoria as modelled heads: no image model, no photographs. One identity = one set of face genes, aged from
child to elder, so a face keeps its nose for life. Heads, skins and eyes are MakeHuman's (CC0); hair, dress, light and finish are ours.
   PORTRAIT_KIT=/path/to/kit kit/bv/bin/python people.py OUT_DIR PART PARTS [name_age ...]
finish.py paints and packs them."""
import sys, time, zlib, json
from roman import *
from gear import genes, loose, plaits, drape, cloak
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
    m=skin(S(a),tint,S(b),k); L=m.node_tree.links; i=m.node_tree.nodes['Principled BSDF'].inputs['Base Color']; h=m.node_tree.nodes.new('ShaderNodeHueSaturation')
    # the old skins are painted far too red: age takes the colour out of a face, not into it
    old=max(0,min(1,(age-40)/30)); h.inputs['Saturation'].default_value=((1.08 if tint[0]>.98 else .98 if tint[0]>.8 else .90) if race=='caucasian' else 1.02 if race=='asian' else .88)-old*(.12 if race=='african' else .27 if race=='asian' or tint[0]>.98 else .20 if tint[0]>.95 else .06); h.inputs['Hue'].default_value=.5+.008*old; h.inputs['Value'].default_value=(1+.02*old)*(1-.17*old if tint[0]<.75 else 1-.08*old if tint[0]<.91 and race!='asian' else 1)
    L.new(i.links[0].from_socket,h.inputs['Color']); L.new(h.outputs[0],i); return m
def jaw(m):
    """the underside of the chin: where the profile, followed down from the mouth, turns back toward the neck"""
    P_=sorted((x for x in m.W[np.unique(m.tri)] if abs(x[0])<.05 and x[1]<m.ear[1]-.3 and m.mouth[2]-1.2<x[2]<m.mouth[2]-.15),key=lambda x:-x[2]); f=min(x[1] for x in P_); return next((q for q in P_ if q[1]>f+.14 and q[2]<m.mouth[2]-.25),P_[-1])
def binding(o,ny,z0,col):
    """the bound edge of the collar: a smooth cord run along the edge of the cut cloth, which follows every fold of an old neck and would show as torn"""
    me=o.data; n=len(me.vertices); v=np.empty(n*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3); L_=np.empty(len(me.loops),int); me.loops.foreach_get('edge_index',L_); e=np.empty(len(me.edges)*2,int); me.edges.foreach_get('vertices',e); q=v[np.unique(e.reshape(-1,2)[np.bincount(L_,minlength=len(me.edges))==1])]; q=q[q[:,2]>z0]
    a=np.arctan2(q[:,0],ny-q[:,1]); k=np.linspace(-np.pi,np.pi,120,endpoint=False); w=np.exp(-((a[None]-k[:,None]+np.pi)%(2*np.pi)-np.pi)**2/.012); w/=w.sum(1,keepdims=True); r=w@np.hypot(q[:,0],q[:,1]-ny); z=w@q[:,2]
    low=lambda x:(lambda f:np.fft.irfft(np.concatenate([f[:8],0*f[8:]]),120))(np.fft.rfft(x)); r,z=low(r)+.02,low(z)-.01
    # the cloth's own edge is drawn onto the cord, so no fold of it stands out past
    t=np.arctan2(v[:,0],ny-v[:,1]); e_z=np.interp(t,np.append(k,np.pi),np.append(z,z[0])); e_r=np.interp(t,np.append(k,np.pi),np.append(r,r[0])); w=np.clip((v[:,2]-e_z+.24)/.18,0,1)*(np.hypot(v[:,0],v[:,1]-ny)<e_r+.30); f=v.copy()
    f[:,0]+=w*(np.sin(t)*(e_r-.02)-v[:,0]); f[:,1]+=w*(ny-np.cos(t)*(e_r-.02)-v[:,1]); f[:,2]=np.where(w>0,np.minimum(v[:,2],e_z),v[:,2]); me.vertices.foreach_set('co',f.ravel()); me.update()
    c=bpy.data.curves.new('binding','CURVE'); c.dimensions='3D'; c.bevel_depth=.052; c.bevel_resolution=6; sp=c.splines.new('POLY'); sp.points.add(119); sp.use_cyclic_u=True; sp.points.foreach_set('co',np.stack([np.sin(k)*r,ny-np.cos(k)*r,z,0*k+1],1).ravel()); sp.use_smooth=True; b_=bpy.data.objects.new('binding',c); bpy.context.collection.objects.link(b_)
    M,b,L=mat('binding'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=.6; b.inputs['Sheen Weight'].default_value=.3; b.inputs['Specular IOR Level'].default_value=.15; c.materials.append(M)
def suit(m,col,trim):
    """the Reach's everyday dress: a close coat with a standing collar, bound at its edge, closing off the middle with a piped seam"""
    b=jaw(m); ny=m.ear[1]+.12; top=lambda y: b[2]-.27+.16*np.clip(y-ny+.6,0,1.2); dark=[c*.55 for c in col]; X=-.30
    foot=lambda v:top(v[:,1])-.34
    band=[(lambda v:(.016-np.abs(np.abs(v[:,0])-1.02-.10*(v[:,2]-b[2])))/.008*(v[:,1]<ny)*(v[:,2]<foot(v)),dark),            # the seam of the sleeve
          (lambda v:(v[:,2]-foot(v))/.02,dark),                                                                              # the collar
          (lambda v:(.024-np.abs(v[:,0]-X))/.010*(v[:,1]<ny)*(v[:,2]<foot(v)+.02),trim)]
    o=cloth('suit',m,lambda p:p[2]<top(p[1])-.07 and p[2]>m.top-6,.12,lambda v:folds((1,.15,.1),7,.04,3)(v)*np.clip((b[2]-1.15-v[:,2])/.5,0,1)+.05*np.clip((v[:,2]-foot(v))/.03,0,1),col,rough=.62,sub=4,band=band,iron=lambda v:v[2]>b[2]-1.0); binding(o,ny,b[2]-.8,trim)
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
def spec(name,man):
    """everything about one identity that does not change with age"""
    r=np.random.default_rng(zlib.crc32(name.encode())); a=A[man['ancestry'].replace(' ','_').replace('-','_')]; sex=man['sex']; g,wt,mu,brow=genes(sex,int(r.integers(1000)),int(r.integers(9)))
    if a['skin']!='caucasian' or 'african' in a['mix'] and a['mix']['african']>.5: g={k:v*(.55 if k.startswith(('nose/','mouth/','eyes/')) else .8) for k,v in g.items()}   # leave the ancestry its own nose, mouth and eyes
    return dict(sex=sex,a=a,genes=g,wt=wt,mu=mu,brow=brow,hue=a['hue'][int(r.integers(len(a['hue'])))],eye=a['eye'][int(r.integers(len(a['eye'])))],cut=int(r.integers(5)),chin=int(r.integers(5)),coat=int(r.integers(6)),wrap=int(r.integers(5)),bald=float(r.random()),curl=a['curl']*float(r.uniform(.7,1.2)),girl=int(r.integers(5)))
def hair(m,s,age,sex,grey,thin=1):
    c,cu,h=s['cut'],s['curl'],s['hue']; n=lambda k:int(k*thin)
    if sex=='female':
        tied=lambda sides: (comb_back(m,h,grey,wave=.05,bun=(.05,.2,.3)),plaits(m,h,grey,sides))
        if age<20 and cu<1: return [lambda:tied((-1,1) if age<13 else (-1,)),lambda:loose(m,h,0),lambda:comb_back(m,h,0,part=False,wave=.05,bun=(.30,.35,1.15)),lambda:crop(m,h,0,0,.95,cu*.2,n(34000),.9),lambda:comb_back(m,h,0,wave=.3,vol=.18)][s['girl']]()
        if age<13: return crop(m,h,0,0,.42,1.5,n(30000),.2) if c%2 else comb_back(m,h,0,part=False,tower=.55)
        if cu>=1: return (crop(m,h,grey,0,.16,1.3,n(34000),.2) if c<2 else comb_back(m,h,grey,part=False,tower=.8) if c<4 else crop(m,h,grey,0,.6,1.7,n(36000),.1))
        return [lambda:comb_back(m,h,grey,wave=.06),lambda:comb_back(m,h,grey,wave=.2,vol=.2,bun=(.34,.35,.75)),lambda:comb_back(m,h,grey,wave=.36,vol=.15),lambda:comb_back(m,h,grey,part=False,wave=.05),lambda:loose(m,h,grey) if age<60 else comb_back(m,h,grey,wave=.2)][c]()
    if cu>=1: return crop(m,h,grey,(0 if age<45 else .5*s['bald']+(.25 if age>65 else 0)),[.09,.14,.10,.30,.07][c],1.3,n(36000),.2)
    b=0 if age<40 else (.55 if age<65 else .95)*s['bald']
    return [lambda:crop(m,h,grey,b,.34,cu,n(28000)),lambda:crop(m,h,grey,b,.13,cu*.3,n(32000)),lambda:crop(m,h,grey,max(b,.12),.46,cu*.6,n(28000),-.9),lambda:crop(m,h,grey,b,.36,.06,n(30000),1.3),lambda:crop(m,h,grey,max(b,.04),.72,cu,n(27000),-.9)][c]()
def bead(at,rad,col,rough,metal=1,flat=1):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=rad,location=[float(x) for x in at],segments=48,ring_count=24); o=bpy.context.object; o.scale=(1,flat,1); M,b,L=mat('bead'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Metallic'].default_value=metal; b.inputs['Roughness'].default_value=rough; o.data.materials.append(M); bpy.ops.object.shade_smooth()
def jewels(m,s,age,sex):
    """a pearl or a drop of silver in a grown woman's ears"""
    if sex=='female' and age>=18 and s['girl']<4:
        e=m.W[sorted(EARS)]
        for k in(e[e[:,0]>0],e[e[:,0]<0]): x=k[k[:,2].argmin()]; bead(x+[np.sign(x[0])*.02,-.02,-.045],.05,*(((.86,.82,.74),.22,0) if s['girl']<2 else ((.78,.77,.75),.2,1)))
def dressed(m,s,age,sex):
    """a coat for everyone; a mantle on most of the grown"""
    col=[SLATE,INK,UMBER,MOSS,WINE,STEEL][s['coat']]; suit(m,col,[IVORY,(.30,.27,.22),IVORY,(.30,.27,.22),IVORY,INK][s['coat']]); w=s['wrap']
    if age<13: return
    if w in(0,1): drape(m,IVORY if w==0 else [WINE,STEEL,SLATE,IVORY,INK,UMBER][s['coat']],seed=s['coat']+2,edge=(col if w==0 else (.42,.36,.26)))
    elif w==3: cloak(m,[INK,UMBER,SLATE,STEEL,INK,WINE][s['coat']])
def build(s,age,seed,size,samples):
    sex=s['sex']; g=dict(s['genes']); 
    if age<13: g={k:v*.5 for k,v in g.items() if 'eyebrows' not in k}; g['eyebrows/eyebrows-angle-up']=.45; g['eyebrows/eyebrows-trans-up']=.12; g['mouth/mouth-angles-up']=.5   # an open face
    if age>=13 and sex=='male': g['mouth/mouth-angles-up']=max(.38,g.get('mouth/mouth-angles-up',0)); g.pop('mouth/mouth-angles-down',0)   # nobody scowls at a painter
    reset(size,size,samples); hv=body(sex,age,g,s['wt']+(.08 if age>40 else 0),s['mu'],s['a']['mix']); m=Man(hv,seed); globals()['_M']=m; grey=float(np.clip((age-40)/32,0,1))**1.2*(.95)
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(age,s['a']['skin'],sex,s['a']['tint']),2); m.eyes=eyes(hv,s['eye']); m.fuzz=[]; br=s['brow']; hb=tuple(x*(1-grey)*1.1+c*grey for x,c in zip(s['hue'],(.20,.18,.155)))
    for q,c in((f'eyebrows/eyebrow{br:03d}/eyebrow{br:03d}',hb),('eyelashes/eyelashes01/eyelashes01',(.02,.012,.008))):
        x,uv,F,Fu=fit(D+q+'.mhclo',hv); m.fuzz.append(mesh('e',x,F,uv,Fu,cut(D+q+'.png',c)))
    hair(m,s,age,sex,grey)
    if sex=='male' and age>=25 and s['chin']>=2: beard(m,s['hue'],min(1,grey*1.2),**[dict(length=.05,curl=.05,n=17000),dict(length=.13,curl=max(.2,s['curl']*.6),n=16000),dict(length=.28,curl=max(.35,s['curl']*.6))][s['chin']-2])
    dressed(m,s,age,sex); jewels(m,s,age,sex); k=.90 if age<13 else 1; stage((0,m.ear[1]-.25,m.top-1.5*k),3.7*k,20,(.045,.048,.055)); return m
def shot(f): bpy.context.scene.render.filepath=f; bpy.ops.render.render(write_still=True)
def person(out,name,man,band,size=760,samples=8):
    s=spec(name,man); build(s,AGE[band],zlib.crc32(name.encode())%9973,size,samples); sc=bpy.context.scene; sc.render.film_transparent=True; sc.cycles.max_bounces=3; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.cycles.use_adaptive_sampling=True; sc.cycles.adaptive_threshold=.05; sc.render.image_settings.color_mode='RGBA'
    sc.view_settings.exposure={'african':.75}.get(s['a']['skin'],.10 if s['a']['tint'][0]<.75 else .05)-(.12 if AGE[band]>60 and s['a']['skin']!='african' else 0)   # a painter opens the light for a dark face
    shot(f'{out}/{name}_{band}.png')
if __name__=='__main__':
    out,part,parts,only=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4:]; os.makedirs(out,exist_ok=True); F=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../src/Web/wwwroot/img/portraits/manifest.json')))['faces']
    J=[(n,b) for b in('adult','elder','older','youth','child') for n in F if b in F[n]['ages'] if not only or f'{n}_{b}' in only]
    for i,(n,b) in enumerate(J):
        if i%parts!=part or os.path.exists(f'{out}/{n}_{b}.png'): continue
        t=time.time()
        try: person(out,n,F[n],b); print('done',n,b,round(time.time()-t,1),flush=True)
        except Exception: import traceback; print('FAILED',n,b,flush=True); traceback.print_exc()
