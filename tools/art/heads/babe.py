"""The newborn: a child of under three, swaddled, one pair of pictures for each ancestry (a face is given to them only when they are a child).
   PORTRAIT_KIT=/path/to/kit kit/bv/bin/python babe.py OUT_DIR [ancestry_n ...]"""
import people
from people import *
KINDS=['african','east_asian','levantine','mediterranean','northern','south_asian','steppe']
WOOL=[(.62,.55,.43),(.30,.055,.062)]                       # undyed wool; the Reach's red
HEM=[(.30,.055,.062),(.62,.52,.34)]
def wool(col,rough=.9):
    M,b,L=mat('wool'); N=M.node_tree.nodes; b.inputs['Roughness'].default_value=rough; b.inputs['Sheen Weight'].default_value=.5; b.inputs['Specular IOR Level'].default_value=.1
    tc=N.new('ShaderNodeTexCoord'); n=N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value=2.2; n.inputs['Detail'].default_value=6; L.new(tc.outputs['Object'],n.inputs['Vector']); r=N.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.3; r.color_ramp.elements[1].position=.7
    r.color_ramp.elements[0].color=(*[x*.8 for x in col],1); r.color_ramp.elements[1].color=(*[min(1,x*1.12) for x in col],1); L.new(n.outputs[0],r.inputs[0]); L.new(r.outputs[0],b.inputs['Base Color'])
    w=N.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value=70; L.new(tc.outputs['Object'],w.inputs['Vector']); bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.25; bp.inputs['Distance'].default_value=.02; L.new(w.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal']); return M
def sheet(name,X,mt,thick=.07):
    """a cloth from a grid of points (rows, columns, 3), closed round its columns"""
    r,c,_=X.shape; F=[(i*c+j,i*c+(j+1)%c,(i+1)*c+(j+1)%c,(i+1)*c+j) for i in range(r-1) for j in range(c)]
    me=bpy.data.meshes.new(name); me.from_pydata(X.reshape(-1,3).tolist(),[],F); me.polygons.foreach_set('use_smooth',[True]*len(F)); me.materials.append(mt); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
    s=o.modifiers.new('t','SOLIDIFY'); s.thickness=thick; s.offset=1; b=o.modifiers.new('b','SUBSURF'); b.levels=b.render_levels=1; return o
def swaddle(m,k,seed,wl=None,hem=None):
    """a hood drawn round the face, its edge turned back, and the wrapping crossed over the breast below it"""
    r=np.random.default_rng(seed); v=m.W[np.unique(m.tri)]; head=v[v[:,2]>m.mouth[2]-.55]; lo,hi=head.min(0),head.max(0); C=(lo+hi)/2; R=(hi-lo)/2; C[2]-=R[2]*.14; C[0]-=R[0]*.03; C[1]-=R[1]*.10
    n=160; a=np.linspace(0,2*np.pi,n,endpoint=False); cs,sn=np.sin(a),np.cos(a)   # round the face, from its top
    # from the edge round the face back over the crown to a point behind: t is the angle from the direction the face looks
    ph=r.uniform(0,6.28,6); T=np.linspace(.90 if hem else .70,np.pi-.02,46); X=[]
    for t in T:
        f=(t-T[0])/(T[-1]-T[0]); w=.012*np.sin(7*a+ph[0]+3*f)+.010*np.sin(17*a+ph[1]-4*f)+.016*np.sin(4*a+ph[2]+6*f); w=w*(.5+.9*np.sin(np.pi*min(1,f*1.3)))
        s=(1.05+w*.9 if hem else 1.12+w)+.05*np.exp(-(f/.05)**2)                                                                                  # the turned edge stands proud
        x=C[0]+R[0]*s*np.sin(t)*cs*(1.02 if not hem else 1.0-.02*np.exp(-f*5)); z=C[2]+R[2]*s*np.sin(t)*sn*(1.02 if not hem else 1.0+.10*np.exp(-f*4)*(sn<0)*-sn-.02*np.exp(-f*5)*(sn>0)*sn); y=C[1]-R[1]*s*np.cos(t)*(.62+.40*np.clip(sn,0,1)+.25*np.clip(-sn,0,1) if hem and t<np.pi/2 else 1); X.append(np.stack([x,y,z],1))
    mt=wool(wl or WOOL[k]); sheet('hood',np.array(X),mt,.09)
    e=X[0]; c=bpy.data.curves.new('hem','CURVE'); c.dimensions='3D'; c.bevel_depth=.045 if hem else .06; c.bevel_resolution=8; sp=c.splines.new('POLY'); sp.points.add(n-1); sp.use_cyclic_u=True; sp.points.foreach_set('co',np.concatenate([e*1.0,np.ones((n,1))],1).ravel()); sp.use_smooth=True; h=bpy.data.objects.new('hem',c); bpy.context.collection.objects.link(h); c.materials.append(wool(hem or HEM[k]))
    # the bundle: a long egg from the chin down, with the wrapping laid across it in turns
    top=m.mouth[2]-.42; S=np.linspace(0,1,120); B=[]
    for s in S:
        z=top-5.6*s; g=.30+.94*np.sin(np.pi*min(.5,s*1.05+.05))**.8; q=np.linspace(0,2*np.pi,n,endpoint=False); lay=(s*6+.75*np.sin(q-.5)+.06*np.sin(4*q+ph[3]))%1
        rr=g*(1+.075*lay+.012*np.sin(11*q+ph[4]+9*s)); B.append(np.stack([C[0]+R[0]*1.62*rr*np.sin(q),C[1]+.30-R[1]*1.42*rr*np.cos(q),np.full(n,z)+.05*np.sin(q*2+ph[5])],1))
    sheet('wrap',np.array(B),mt,.05)
def babe(out,kind,k,size=760,samples=8,raw=None):
    """raw(): writes the picture itself, in linear light (parts.py); the wool is then undyed for everyone"""
    n=f'babe_{kind}_{k}'; seed=zlib.crc32(n.encode())%9973; sex='female' if k else 'male'; s=spec(n,dict(ancestry=kind,sex=sex)); g={q:v*.25 for q,v in s['genes'].items() if 'eyebrows' not in q}; g['mouth/mouth-angles-up']=.6; g['eyebrows/eyebrows-angle-up']=.55; g['eyebrows/eyebrows-trans-up']=.3
    reset(size,size,samples); hv=body(sex,.6,g,.62,.5,s['a']['mix']); m=Man(hv,seed); people._M=m; F=[(f,u) for f,u in m.F if m.W[f][:,2].min()>m.mouth[2]-.75 and not (raw and m.W[f][:,2].min()<m.mouth[2]-.55 and m.W[f][:,1].max()>m.ear[1]-.25)]   # the head alone: the rest of the child is the bundle
    m.body=mesh('b',hv,[x[0] for x in F],BASE[1],[x[1] for x in F],skins(20,s['a']['skin'],'female',s['a']['tint']),2); m.eyes=eyes(hv,s['eye'])
    for q,c in((f"eyebrows/eyebrow{s['brow']:03d}/eyebrow{s['brow']:03d}",tuple(x*.4+c*(.35 if s['a']['skin']=='african' else .6 if s['a']['tint'][0]<.75 else 1) for x,c in zip(s['hue'],(.34,.23,.165)))),('eyelashes/eyelashes01/eyelashes01',(.05,.03,.02))):
        x,uv,F,Fu=fit(D+q+'.mhclo',hv); mesh('e',x,F,uv,Fu,cut(D+q+'.png',c))
    if not raw: crop(m,s['hue'],0,0,.16,s['curl'],9000,.9)
    swaddle(m,k,seed,*(((.50,.43,.34),(.17,.11,.075)) if raw else ()))
    v=m.W[np.unique(m.tri)]; stage((0,m.ear[1]-.25,m.mouth[2]-.05),(m.top-m.mouth[2])*2.55,16,(.045,.048,.055)); sc=bpy.context.scene; sc.render.film_transparent=True; sc.cycles.max_bounces=3; sc.render.threads_mode='FIXED'; sc.render.threads=2; sc.cycles.use_adaptive_sampling=True; sc.cycles.adaptive_threshold=.05; sc.render.image_settings.color_mode='RGBA'
    if raw: i=sc.render.image_settings; i.file_format='OPEN_EXR'; i.color_depth='16'; sc.cycles.max_bounces=4; sc.cycles.adaptive_threshold=.03; sc.render.threads=1; return raw()
    sc.view_settings.exposure={'african':.6}.get(s['a']['skin'],.10); shot(f'{out}/{n}.png')
if __name__=='__main__':
    out,only=sys.argv[1],sys.argv[2:]; os.makedirs(out,exist_ok=True)
    for kind in KINDS:
        for k in(0,1):
            if not only or f'{kind}_{k}' in only: babe(out,kind,k); print('done',kind,k,flush=True)
