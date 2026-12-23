import sys; sys.path.insert(0,'/home/user/Praetoria-/tools/art/heads')
import beauty; from beauty import *
F=json.load(open('/home/user/Praetoria-/src/Web/wwwroot/img/portraits/manifest.json'))['faces']
def wigfile(n): return (glob.glob(f'/tmp/claude-0/look/packs/hair0?/**/{n}.mhclo',recursive=True)+glob.glob(D+f'hair/{n}/{n}.mhclo'))[0]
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
        bw=N.new('ShaderNodeRGBToBW'); L.new(t.outputs[0],bw.inputs[0]); r=N.new('ShaderNodeMath'); r.operation='DIVIDE'; r.inputs[1].default_value=m0; L.new(bw.outputs[0],r.inputs[0]); cl=N.new('ShaderNodeClamp'); cl.inputs[1].default_value=.35; cl.inputs[2].default_value=2.2; L.new(r.outputs[0],cl.inputs[0])
        s=N.new('ShaderNodeVectorMath'); s.operation='SCALE'; s.inputs[0].default_value=c; L.new(cl.outputs[0],s.inputs['Scale']); L.new(s.outputs[0],b.inputs['Base Color']); 
        if (px[:,3]<.5).mean()>.02: L.new(t.outputs[1],b.inputs['Alpha'])
        bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.35; bp.inputs['Distance'].default_value=.03; L.new(cl.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal'])
    else: b.inputs['Base Color'].default_value=(*c,1)
    b.inputs['Roughness'].default_value=.42; b.inputs['Anisotropic'].default_value=.6; b.inputs['Specular IOR Level'].default_value=.45; b.inputs['Sheen Weight'].default_value=.15; return mesh('wig',x,Fa,uv,Fu,M,sub if len(Fa)<30000 else 0)
def head(out,name,w,size=380,vary=.55,turn=17,age=30,chin=0):
    s=spec(name,F[name]); sex=s['sex']; fem=sex=='female'; skip=('head/','cheek/','chin/chin-jaw','chin/chin-height','neck/','forehead/','ears/')
    kid=age<13; r=np.random.default_rng(zlib.crc32(name.encode())+5); vary*=.5 if kid else .6 if fem else 1; grey=float(np.clip((age-42)/30,0,1))**1.1*.95
    g={k:min(.45,v*vary) for k,v in s['genes'].items() if not k.startswith(skip+('eyebrows/',))}   # noses, mouths and eyes differ; the bones only by a hair
    g[['head/head-oval','head/head-round','head/head-square' if not fem else 'head/head-oval','head/head-rectangular' if not fem else 'head/head-diamond'][int(r.integers(4))]]=.22
    g.update({'mouth/mouth-angles-up':.32,**LR('eyes/*-eye-scale-incr',.28 if fem else .12),'eyebrows/eyebrows-angle-up':.02 if fem else .12})
    if fem: g.update({'chin/chin-width-decr':.22,'chin/chin-bones-decr':.25,'neck/neck-scale-horiz-decr':.30,'eyebrows/eyebrows-trans-up':.30,'mouth/mouth-scale-horiz-decr':.1,'head/head-fat-decr':.12,**LR('cheek/*-cheek-volume-decr',.06),**LR('eyes/*-eye-bag-decr',.3),'nose/nose-width3-decr':g.get('nose/nose-width3-decr',0)+.12})
    reset(size,size,16); hv=body(sex,age if age<40 else 40+(age-40)*.75,g,.45 if fem else .5,.35 if fem else .6,s['a']['mix']); m=Man(hv,1); people._M=m; s['cover']=0
    m.body=mesh('b',hv,[x[0] for x in m.F],BASE[1],[x[1] for x in m.F],skins(age if age<40 else 40+(age-40)*.75,s['a']['skin'],sex,s['a']['tint']),2); paintskin(m,m.body,s,age,grey); m.eyes=eyes(hv,s['eye']); look(m.eyes,turn-3); iris(m.eyes)
    for q,c in((('eyebrows/eyebrow001/eyebrow001' if fem and not kid else 'eyebrows/eyebrow001/eyebrow001' if fem or kid else 'eyebrows/eyebrow012/eyebrow012'),tuple(a*(1-grey)+c*grey for a,c in zip(s['hue'],(.22,.20,.17)))),('eyelashes/eyelashes01/eyelashes01',(.02,.01,.01))):
        x,uv,Fa,Fu=fit(D+q+'.mhclo',hv); mesh('e',x,Fa,uv,Fu,cut(D+q+'.png',c))
    (crop(m,s['hue'],grey,0,.10,1.2,42000,.2) if w=='curls' else wig(w,hv,s['hue'],grey));
    if chin: beard(m,s['hue'],min(1,grey*1.15),**(dict(length=.05,curl=.05,n=24000) if chin==1 else dict(length=.11,curl=.25,n=26000)))
    dressed(m,s,age,sex); tailor(s,age); studio((0,m.ear[1]-.25,m.top-1.36),3.62,turn); sc=bpy.context.scene; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.view_settings.exposure={'african':.5}.get(s['a']['skin'],0); shot(out)
if __name__=='__main__':
    O='/tmp/claude-0/look/wigs3/'; os.makedirs(O,exist_ok=True); part=int(sys.argv[1])
    J=[('fno00','elvs_50s_updo',34,0),('fme00','elvs_adrienne_hair',28,0),('fle00','elvs_reverse_french_braid_bun',36,0),('faf00','curls',32,0),('fea01','elvs_daisy_hair',24,0),('fno02','elvs_short_daisy_hair',30,0),('fme01','elvs_hazel_hair',20,0),('fst00','elvs_short_side_do',46,0)]
    for i,(n,w,age,ch) in enumerate(J):
        if i%4!=part or n not in F: continue
        try: head(O+f'{i:02d}.png',n,w,age=age,chin=ch)
        except Exception as e: import traceback; traceback.print_exc()
