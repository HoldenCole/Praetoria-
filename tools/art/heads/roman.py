from head import *
from mathutils.bvhtree import BVHTree
def tix(*n): return np.unique(np.concatenate([target(x)[0] for x in n]))
EARS={int(i) for n in('l','r') for i,d in zip(*target(f'ears/{n}-ear-wing-incr')) if np.linalg.norm(d)>.02}; LIPS=set(tix('mouth/mouth-lowerlip-volume-incr','mouth/mouth-upperlip-volume-incr').tolist())
class Man:
    def __init__(s,hv,seed):
        s.hv=hv; s.r=np.random.default_rng(seed); s.F=[(f,u) for f,u,q in zip(BASE[2],BASE[3],BASE[4]) if q=='body']; s.top,_=headbox(hv)
        s.F=[(f,u) for f,u in s.F if hv[f,1].min()>s.top-6]; s.W=P(hv)
        ev=np.unique([i for f,q in zip(BASE[2],BASE[4]) if q=='helper-l-eye' for i in f]); s.eye=s.W[ev].mean(0); s.h=s.top-s.eye[2]
        ear=s.W[sorted(EARS)]; s.ear=ear[ear[:,0]>0].mean(0); s.tri=np.array([t for f,_ in s.F for t in ([f[0],f[1],f[2]],)+(([f[0],f[2],f[3]],) if len(f)>3 else ())])
        s.bvh=BVHTree.FromPolygons([Vector(x) for x in s.W],[list(map(int,t)) for t in s.tri]); s.mouth=s.W[sorted(LIPS)].mean(0)
        s.chin=min((x for x in s.W[np.unique(s.tri)] if abs(x[0])<.05 and x[1]<s.ear[1]-.5 and x[2]>s.mouth[2]-1),key=lambda x:x[2]) 
    def uvw(s,p):
        """azimuth round the ears' axis (0 = brow, pi = nape) and height above the eyes in brow-to-crown units"""
        return np.abs(np.arctan2(p[:,0],-(p[:,1]-s.ear[1]))),(p[:,2]-s.eye[2])/s.h
    def roots(s,n,test,skip):
        t=s.tri; ok=~np.array([any(i in skip for i in x) for x in t]); t=t[ok]; a,b,c=(s.W[t[:,i]] for i in range(3)); cr=np.cross(b-a,c-a); ar=np.linalg.norm(cr,axis=1)
        z=a[:,2]>s.top-3.4; ar=ar*z; k=s.r.choice(len(t),n*5,p=ar/ar.sum()); u,v=s.r.random((2,n*5)); f=u+v>1; u[f]=1-u[f]; v[f]=1-v[f]
        p=a[k]+(b-a)[k]*u[:,None]+(c-a)[k]*v[:,None]; nn=cr[k]/np.linalg.norm(cr[k],axis=1)[:,None]; m=test(p); return p[m][:n],nn[m][:n]
    def near(s,p,off):
        out=np.empty_like(p); nr=np.empty_like(p)
        for i,x in enumerate(p):
            q,n,_,_=s.bvh.find_nearest(Vector(x)); d=(x-np.array(q))@np.array(n); out[i]=x if d>off[i] else np.array(q)+np.array(n)*off[i]; nr[i]=n
        return out,nr
def strands(name,paths,rad,mt):
    n,k,_=paths.shape; c=bpy.data.hair_curves.new(name); c.add_curves([k]*n); c.points.foreach_set('position',paths.astype(np.float32).ravel())
    taper=np.linspace(1,.35,k); r=(np.ones((n,1))*taper*rad).astype(np.float32).ravel(); c.points.foreach_set('radius',r); o=bpy.data.objects.new(name,c); bpy.context.collection.objects.link(o); c.materials.append(mt)
def hairmat(col,rough=.38):
    m,b,L=mat('hair'); h=m.node_tree.nodes.new('ShaderNodeBsdfHairPrincipled'); h.parametrization='COLOR'; h.inputs['Color'].default_value=(*col,1); h.inputs['Roughness'].default_value=rough; h.inputs['Radial Roughness'].default_value=.5
    for i in h.inputs:
        if i.name=='Random Roughness': i.default_value=.3
    L.new(h.outputs[0],m.node_tree.nodes['Material Output'].inputs[0]); return m
def two(name,paths,rad,col,grey,r):
    g=r.random(len(paths))<grey
    if (~g).any(): strands(name,paths[~g],rad,hairmat(col))
    if g.any(): strands(name+'g',paths[g],rad,hairmat((.62,.6,.57)))
def tang(d,n): d=d-(d*n).sum(1)[:,None]*n; return d/(np.linalg.norm(d,axis=1)[:,None]+1e-9)
def grow(m,p,n,dirf,length,k,lift,curl,clump,grav,off):
    """walk each hair along the head, combed, curled and gathered into locks"""
    N=len(p); r=m.r; out=[p-n*.02]; q=p.copy(); nr=n; L=length*(.8+.4*r.random(N)); st=L/k
    K=max(8,N//clump); g=r.integers(0,N,K); from_=np.array([np.argmin(((p[g]-x)**2).sum(1)) for x in p]); ph=r.random(K)[from_]*6.28+r.normal(0,.35,N); amp=curl*(.7+.6*r.random(K))[from_]; ph=np.where(curl<.35,r.random(K)[from_]*6.28,ph); sw=r.normal(0,.2,(K,3))[from_]+r.normal(0,.035,(N,3))
    for i in range(1,k+1):
        d=tang(dirf(q)+sw,nr); side=np.cross(nr,d); t=i/k; d=d+nr*(lift*(1-t*1.2))[:,None] if isinstance(lift,np.ndarray) else d+nr*lift*(1-t*1.2)
        a=ph+t*5.2; d=d+(side*np.cos(a)[:,None]+nr*np.sin(a)[:,None]*.8)*amp[:,None]; d[:,2]-=grav*t; q=q+d/np.linalg.norm(d,axis=1)[:,None]*st[:,None]
        c=q[g][from_]; q=q+(c-q)*(.22*t); q,nr=m.near(q,off*(.4+.9*r.random(N))*(.5+t)); out.append(q)
    return np.stack(out,1)
def line(phi,bald):
    d=np.degrees(phi); y=np.interp(d,[0,14,30,44,58,70,80,92,108,125,150,180],[.60,.61,.66,.60,.42,.16,.0,.10,.12,-.12,-.42,-.55]); return y+bald*np.interp(d,[0,20,38,55,75],[.16,.24,.30,.16,0])
def crop(m,col,grey=0,bald=0,length=.32,curl=.3,n=26000,fwd=1):
    crown=np.array([0,m.ear[1]+.45,m.top])
    def ok(p):
        a,y=m.uvw(p); e=line(a,bald)+m.r.normal(0,.035,len(p)); k=y>e
        if bald>.55: # the crown goes too
            c=np.linalg.norm((p-crown)*[1,.62,.8]+[0,.25,0],axis=1); k&=(c>(bald-.45)*2.1+m.r.normal(0,.1,len(p)))|(m.r.random(len(p))<.008)
        return k
    p,nn=m.roots(n,ok,EARS)
    def comb(q):
        d=q-crown; d=d/(np.linalg.norm(d,axis=1)[:,None]+.15); front=np.clip((-(q[:,1]-crown[1]))/1.2,0,1); d[:,1]-=front*fwd*.8; d[:,2]-=.45; return d
    a,_=m.uvw(p); L=length*np.interp(np.degrees(a),[0,60,100,180],[1,.8,.6,.75]); two('hair',grow(m,p,nn,comb,L,8,.12+curl*.4,curl*1.1,60,.45,.04+length*.16),.0042,col,grey,m.r)
def beard(m,col,grey=0,length=.25,curl=.4,n=15000,stub=False):
    j=m.chin
    def ok(p):
        a,y=m.uvw(p); d=np.degrees(a); up=np.interp(d,[0,12,20,32,48,62,74,86],[-.50,-.50,-.60,-.74,-.70,-.42,-.12,.05]); lo=np.interp(d,[0,30,60,90],[j[2]-.12,j[2]-.05,j[2]+.35,j[2]+.75])
        w=np.hypot(p[:,0]/.33,(p[:,2]-m.mouth[2])/.13)<1; return (y<up+m.r.normal(0,.03,len(p)))&(p[:,2]>lo+m.r.normal(0,.05,len(p)))&(d<84)&~w&(p[:,1]<m.ear[1]+.05)
    p,nn=m.roots(n,ok,EARS|LIPS); down=lambda q: np.stack([q[:,0]*.25,np.full(len(q),-.25),np.full(len(q),-1.)],1)
    if stub: two('beard',np.stack([p,p+nn*.012+[0,0,-.012],p+nn*.016+[0,0,-.03]],1),.0035,col,grey,m.r); return
    L=length*(1+.5*np.exp(-((p[:,0]/.35)**2))*(p[:,2]<m.mouth[2])); two('beard',grow(m,p,nn,down,L,8,.35,curl*1.2,24,.3,.04),.0042,col,grey,m.r)
def cloth(name,m,keep,off,fold,col,rough=.85,band=None,sub=3,iron=None):
    """cloth cut from the body's own shape, pushed out and creased"""
    import bmesh
    F=[(f,u) for f,u in m.F if m.top-4.6<m.W[f][:,2].min()<m.chin[2]+.1]; o=mesh('tmp',m.hv,[x[0] for x in F],sub=sub); dg=bpy.context.evaluated_depsgraph_get(); me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); bpy.data.objects.remove(o)
    # cut the hem on the flat cloth, then crease it, so hem and border run true along the folds
    bm=bmesh.new(); bm.from_mesh(me);
    if iron:   # stiff cloth does not follow the folds of an old neck: they go before it is cut, or its edge tears along them
        V=[x for x in bm.verts if iron(x.co) and not x.is_boundary]
        for _ in range(90): bmesh.ops.smooth_vert(bm,verts=V,factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    dead=[f for f in bm.faces if not keep(np.array(f.calc_center_median()))]; bmesh.ops.delete(bm,geom=dead,context='FACES')
    for _ in range(14):
        E=[x for x in bm.verts if x.is_boundary]; new=[(x,sum((e.other_vert(x).co for e in x.link_edges if e.is_boundary),Vector())/max(1,sum(e.is_boundary for e in x.link_edges))) for x in E]
        for x,c in new: x.co=x.co*.5+c*.5
    bm.to_mesh(me); bm.free(); me.update(); n=len(me.vertices); v=np.empty(n*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3).copy(); flat=v.copy(); nn=np.empty(n*3); me.vertices.foreach_get('normal',nn); nn=nn.reshape(-1,3); me.vertices.foreach_set('co',(v+nn*(off+fold(v))[:,None]).ravel()); me.update()
    me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); s=o.modifiers.new('t','SOLIDIFY'); s.thickness=.05; s.offset=1
    M,b,L=mat(name); b.inputs['Roughness'].default_value=rough; b.inputs['Sheen Weight'].default_value=.3; b.inputs['Specular IOR Level'].default_value=.15; me.materials.clear(); me.materials.append(M); N=M.node_tree.nodes
    c=me.color_attributes.new('c','FLOAT_COLOR','POINT'); C=np.tile([*col,1.],(n,1))
    for f,c2 in (band if isinstance(band,list) else [band] if band else []): k=np.clip(f(flat),0,1)[:,None]; C[:,:3]=C[:,:3]*(1-k)+np.array(c2)*k
    c.data.foreach_set('color',C.astype(np.float32).ravel()); a=N.new('ShaderNodeVertexColor'); a.layer_name='c'; L.new(a.outputs[0],b.inputs['Base Color'])
    w=N.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value=60; bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.15; bp.inputs['Distance'].default_value=.02; L.new(w.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal'])
    return o
def folds(ax,freq,amp,seed):
    r=np.random.default_rng(seed); ax=np.array(ax,float); ax/=np.linalg.norm(ax); ph=r.random(4)*6.28; o=np.cross(ax,[0,1,0]); o/=np.linalg.norm(o)
    def f(v):
        t=v@ax; s=v@o; w=t+.09*np.sin(s*1.9+ph[0])+.05*np.sin(s*3.7+ph[1]); return amp*(np.abs(np.sin(w*freq+ph[2]))**.7+.45*np.abs(np.sin(w*freq*1.83+ph[3]+s*.6))-.5)
    return f
def comb_back(m,col,grey=0,part=True,wave=0,vol=.1,bun=(.28,.35,.55),n=24000,nodus=0,tower=0,back=2.0):
    """a matron's hair: parted, drawn round the skull to a knot; waved, rolled at the brow (nodus) or piled in curls (tower) as the age wore it"""
    r=m.r; B=np.array([0,m.ear[1]+1.02,m.eye[2]+bun[2]-.75]); ax=np.array([0,m.ear[1]+.25,m.eye[2]+.35])
    def ok(p): a,y=m.uvw(p); return y>line(a,-.0)-.02-(.11 if part else .06)*np.exp(-(a/.75)**2)+r.normal(0,.02,len(p))
    p,nn=m.roots(n,ok,EARS)
    if not part:   # drawn straight back, the brow's edge has to be full: more hairs start there
        def edge(p): a,y=m.uvw(p); e=line(a,0)-.05; return (y>e+r.normal(0,.012,len(p)))&(y<e+.22)&(np.abs(a)<1.1)
        p2,n2=m.roots(n//2,edge,EARS); p=np.concatenate([p,p2]); nn=np.concatenate([nn,n2])
    sg=np.where(p[:,0]+r.normal(0,.03,len(p))>=0,1,-1.); N=len(p); k=18; q=p.copy(); nr=nn; out=[p-nn*.02]; dist=np.linalg.norm(p-B,axis=1); lay=r.random(N); K=N//40; g=r.integers(0,N,K); fr=np.array([np.argmin(((p[g]-x)**2).sum(1)) for x in p]); ph=r.normal(0,.25,N)
    for i in range(1,k+1):
        t=i/k; to=B-q; side=np.stack([sg*(np.abs(q[:,0])<.75)*1.1*np.clip(.25+np.abs(q[:,0])/.3,0,1)*(1-t)*(q[:,1]<m.ear[1]+.35),np.zeros(N),-.35*(1-t)*np.ones(N)],1) if part else np.stack([np.zeros(N),np.zeros(N),1.5*(1-t)**1.5*(q[:,1]<m.ear[1]+.1)*np.exp(-(q[:,0]/.9)**2)],1); d=tang(to/np.linalg.norm(to,axis=1)[:,None]+side,nr); d+=np.cross(nr,d)*(wave*np.sin(t*17+ph+q[:,2]*2))[:,None]
        q=q+d*(np.linalg.norm(to,axis=1)/(k-i+1.0)*1.05)[:,None]; c=q[g][fr]; q=q+(c-q)*(.12 if part else .05); q,nr=m.near(q,(.03+vol*lay)*min(1,.4+t*3)); out.append(q)
    two('hair',np.stack(out,1),.0042,col,grey,r)
    # the knot
    M=5000; u=r.random(M)*6.28; T=np.linspace(0,1,14); R0=bun[0]; tube=R0*.62*np.sqrt(r.random(M)); v0=r.random(M)*6.28; P_=[]
    for t in T: th=u+t*2.2; ph=v0+t*3; P_.append(np.stack([np.cos(th)*(R0+tube*np.cos(ph)),bun[1]*.6+tube*np.sin(ph)*1.2,np.sin(th)*(R0+tube*np.cos(ph))],1)+B)
    two('bun',np.stack(P_,1),.0045,col,grey,r)
    def curls(C,size,num,seedcol=.0042):
        for c,nrm in C:
            nrm=nrm/np.linalg.norm(nrm); e1=np.cross(nrm,[0,0,1.]); e1/=np.linalg.norm(e1)+1e-9; e2=np.cross(nrm,e1); th=r.random(num)*6.28; rr=size*(.35+.65*np.sqrt(r.random(num))); z=r.normal(0,size*.42,num)
            pa=np.stack([c+e1*(np.cos(th+a*3.6)*rr*(1-.35*a))[:,None]+e2*(np.sin(th+a*3.6)*rr*(1-.35*a))[:,None]+nrm*(z*(1-a*.3)+size*.5)[:,None] for a in np.linspace(0,1,10)],1); two('curl',pa,seedcol,col,grey,r)
    if nodus:
        M=4500; u=r.normal(0,.5,M).clip(-1,1); th0=r.random(M)*1.2; rr=.15*nodus*(.75+.3*r.random(M)); T=np.linspace(0,1,14); yy=m.eye[1]+.02; zz=m.eye[2]+m.h*.80; pts=[]
        for a in T: th=-1.9+a*4.2+th0*.25; w=(1-.45*np.abs(u)); pts.append(np.stack([u*.24+.02*np.sin(a*5+u*9),yy+.10-np.cos(th)*rr*w,zz+np.sin(th)*rr*w-np.abs(u)*.03],1))
        two('nodus',np.stack(pts,1),.0042,col,grey,r)
    if tower:
        C=[]
        for row in range(4):
            for a in np.linspace(-1.2,1.2,19-row*2):
                a+=r.normal(0,.03); el=.60+row*.125*tower+r.normal(0,.03); x=math.sin(a)*(.86-row*.05); y=m.ear[1]-.15-math.cos(a)*(.95-row*.13); z=m.eye[2]+m.h*(el+.10)-abs(a)**2.2*.40; C.append((np.array([x,y,z]),np.array([math.sin(a)+r.normal(0,.35),-math.cos(a)+r.normal(0,.3),.35+r.normal(0,.35)])))
        [curls([c],.055+.035*r.random(),260) for c in C]
