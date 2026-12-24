"""What people of the Reach wear, in code colours: RED is the cloth that takes the house's colour, GREEN the trim that takes the metal or the second cloth.
Each is cut from the shared body (parts.py), so every head sits in every collar. Little shows under the chin, so each is told by its neck and its shoulders."""
from cast import *
import gear,bpy
RED=(.5,0,0); GREEN=(0,.5,0); DARK=tuple(.42*x for x in RED)
def metal(o,rough=.32):
    for M in o.data.materials: b=M.node_tree.nodes['Principled BSDF']; b.inputs['Metallic'].default_value=1; b.inputs['Roughness'].default_value=rough
def stud(at,rad,flat=.6): bead(at,rad,GREEN,.3,1,flat); return bpy.context.object
def onto(x,z,off=.01):
    """the point of the dress that faces the viewer at x, z"""
    dg=bpy.context.evaluated_depsgraph_get(); hit,loc,nn,*_=bpy.context.scene.ray_cast(dg,Vector((x,-6,z)),Vector((0,1,0))); return (loc+nn*off,nn) if hit else (None,None)
def above(x,y,off=.01):
    dg=bpy.context.evaluated_depsgraph_get(); hit,loc,nn,*_=bpy.context.scene.ray_cast(dg,Vector((x,y,20)),Vector((0,0,-1))); return (loc+nn*off,nn) if hit else (None,None)
def fur(m,col,thick,where,n=26000,seed=5):
    """a roll of fur laid along a line round the neck"""
    r=np.random.default_rng(seed); a=r.uniform(-np.pi,np.pi,n); c=np.array([where(t) for t in np.linspace(-np.pi,np.pi,181)]); k=(a+np.pi)/(2*np.pi)*180; i=np.minimum(k.astype(int),179); f=(k-i)[:,None]; p=c[i]*(1-f)+c[i+1]*f; t=c[i+1]-c[i]; t/=np.linalg.norm(t,axis=1)[:,None]
    u=np.cross(t,[0,0,1.]); u/=np.linalg.norm(u,axis=1)[:,None]; v=np.cross(t,u); g=r.uniform(0,2*np.pi,n); d=u*np.cos(g)[:,None]+v*np.sin(g)[:,None]; w=thick*(1+.18*np.sin(a*9+1)+.10*np.sin(a*23)); base=p+d*(w*.62)[:,None]
    lean=d*.8+t*.55+np.array([0,0,-.45])+r.normal(0,.25,(n,3)); lean/=np.linalg.norm(lean,axis=1)[:,None]; L=(w*(.45+.35*r.random(n)))[:,None]; q=[base]
    for s in(.3,.6,1.): q.append(base+lean*L*s+np.array([0,0,-.10])*L*s*s)
    M,b,_=mat('hair'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=.6; b.inputs['Sheen Weight'].default_value=.3; people._two('beardfur',np.stack(q,1),.010,M)
    tube(c,thick*.66,tuple(x*.5 for x in col),.9)
def tube(c,rad,col,rough,closed=True,metallic=0):
    k=bpy.data.curves.new('tube','CURVE'); k.dimensions='3D'; k.bevel_depth=rad; k.bevel_resolution=6; sp=k.splines.new('POLY'); sp.points.add(len(c)-1); sp.points.foreach_set('co',np.concatenate([c,np.ones((len(c),1))],1).ravel()); sp.use_cyclic_u=closed; sp.use_smooth=True; o=bpy.data.objects.new('tube',k); bpy.context.collection.objects.link(o); M,b,_=mat('tube'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metallic; k.materials.append(M); return o
def base(m,kind,trim=GREEN,col=RED): beauty.GILT=[GREEN]*3; suit(m,col,trim); return dict(coat=0,chin=kind,wrap=0,girl=0)
def ring(m,rx,ry,z,dip,n=121):
    """a line laid round the neck, lower in front"""
    ny=m.ear[1]+.12; a=np.linspace(-np.pi,np.pi,n); return np.stack([np.sin(a)*rx,ny-np.cos(a)*ry,z-dip*np.clip(np.cos(a),0,1)**1.4],1)
def boards(m,z):
    """shoulder boards: stiff straps from the neck to the point of the shoulder, edged and studded"""
    ny=m.ear[1]+.12
    for s in(-1,1):
        cloth('board',m,lambda p,s=s: .84<s*p[0]<1.62 and abs(p[1]-ny-.02)<.27 and p[2]>m.chin[2]-2.2 and p[2]<m.chin[2]-.3,.20,lambda v:np.zeros(len(v)),RED,rough=.5,sub=4,band=[(lambda v,s=s:np.maximum(np.maximum((np.abs(v[:,1]-ny-.02)-.19)/.02,(s*v[:,0]-1.52)/.02),(np.abs(s*v[:,0]-1.36)<.035)*2.),GREEN)],iron=lambda v:True)
        at,nn=above(s*.97,ny+.02,.0)
        if at: bead(at,.055,GREEN,.28,1,1)
def coat(m,sex): return base(m,0)
def uniform(m,sex):
    s=base(m,2); b=jaw(m); boards(m,b[2])
    for x in(-.62,.02):
        for i in range(3):
            at,_=onto(x,b[2]-.92-.27*i)
            if at: stud(at,.062)
    return s
def robe(m,sex):
    s=base(m,2,GREEN,DARK); b=jaw(m); ny=m.ear[1]+.12; cut=lambda v:.16+np.clip(b[2]-.62-v[...,2],0,3)*.46
    k=lambda p: (p[1]>ny+.15 or abs(p[0])>cut(p)) and math.hypot(p[0]/.70,(p[1]-ny)/.70)>1 and p[2]<b[2]-.42 and p[2]>m.top-6
    cloth('drape',m,k,.17,gear.folds((.95,.1,.2),4.6,.07,3),RED,sub=4,band=[(lambda v:(cut(v)+.27-np.abs(v[:,0]))/.02*(v[:,1]<ny+.15),GREEN),(lambda v:(.035-np.abs(np.abs(v[:,0])-cut(v)-.33))/.01*(v[:,1]<ny+.15),GREEN)]); return s
def mantle(m,sex): s=base(m,2); drape(m,GREEN,seed=4,edge=RED); return s
def chain(m,sag=.52,z=None):
    """the chain of the head of a house: flat links, and a seal where they meet"""
    b=jaw(m); ny=m.ear[1]+.12; z=b[2]-.66 if z is None else z; L=[]
    for t in np.linspace(-1,1,25):
        x=t*1.02; zz=z-sag*(1-abs(t)**1.7); at,nn=onto(x,zz,.03)
        if at: L.append(at)
    for i,at in enumerate(L): bpy.ops.mesh.primitive_torus_add(location=at,major_radius=.052,minor_radius=.016,major_segments=20,minor_segments=8,rotation=(math.pi/2,0,.6*(i%2))); o=bpy.context.object; M,q,_=mat('link'); q.inputs['Base Color'].default_value=(*GREEN,1); o.data.materials.append(M); metal(o,.25); bpy.ops.object.shade_smooth()
    if L: stud(L[len(L)//2]+Vector((0,-.02,-.10)),.13,.35)
def cloaked(m,sex): s=base(m,1); cloak(m,tuple(x*.62 for x in RED)); return s
def head_(m,sex): s=base(m,1); cloak(m,tuple(x*.62 for x in RED)); chain(m); return s
def furs(m,sex): s=base(m,0,GREEN,DARK); cloak(m,RED); b=jaw(m); c=ring(m,1.02,.92,b[2]-.50,.34); fur(m,GREEN,.27,lambda t:c[int(round((t+np.pi)/(2*np.pi)*120))]); return s
def armour(m,sex):
    s=base(m,2,GREEN,DARK); b=jaw(m); ny=m.ear[1]+.12; flat=lambda v:np.zeros(len(v))
    o=cloth('plate',m,lambda p: math.hypot(p[0]/.66,(p[1]-ny)/.66)>1 and abs(p[0])<1.04+.1*(b[2]-p[2]) and p[2]<b[2]-.46 and p[2]>m.top-6,.17,flat,GREEN,rough=.34,sub=4,iron=lambda v:True,band=[(lambda v:(.03-np.abs(np.hypot(v[:,0]/.66,(v[:,1]-ny)/.66)-1.16))/.01,RED),(lambda v:(.028-np.abs(v[:,0]))/.01*(v[:,1]<ny),tuple(.4*x for x in GREEN))]); metal(o,.36)
    for sx in(-1,1):
        for j,(lo,hi,off) in enumerate(((.98,1.42,.30),(1.34,1.80,.25))):
            q=cloth('plate',m,lambda p,lo=lo,hi=hi,sx=sx: lo<sx*p[0]<hi and p[2]<b[2]-.4 and p[2]>m.top-4.2,off,flat,GREEN,rough=.34,sub=4,iron=lambda v:True,band=[(lambda v,hi=hi,sx=sx:(sx*v[:,0]-hi+.07)/.01,RED)]); metal(q,.36)
    return s
def stole(m,sex):
    """for those who hold no office: a plain gown over a dark collar, bound at the neck with a broad band of the second cloth"""
    s=base(m,0,GREEN,DARK); b=jaw(m); ny=m.ear[1]+.12; r=lambda v:np.hypot(v[...,0]/.84,(v[...,1]-ny)/.80)
    cloth('drape',m,lambda p:r(p)>1 and p[2]<b[2]-.40 and p[2]>m.top-6,.215,gear.folds((.95,.1,.2),5.0,.045,6),RED,rough=.62,sub=4,band=[(lambda v:(1.24-r(v))/.012,GREEN),(lambda v:(.014-np.abs(r(v)-1.18))/.006,tuple(.45*x for x in GREEN)),(lambda v:(.014-np.abs(r(v)-1.32))/.006,GREEN)]); return s
GARB=dict(coat=coat,uniform=uniform,robe=robe,mantle=mantle,cloak=cloaked,head=head_,furs=furs,armour=armour,stole=stole)
def wear(m,kind,sex): s=GARB[kind](m,sex); tailor(s,30)
# ---- what is worn on the head ----
def crown(m,kind):
    ny=m.ear[1]-.02; z=m.eye[2]+m.h*.40; a=np.linspace(-np.pi,np.pi,181); R=[]
    for t in a:   # the line of the brow, laid on the head and pushed out over the hair
        d=Vector((math.sin(t),-math.cos(t),0)); q=m.bvh.ray_cast(Vector((0,ny,z))+d*4,-d); p=np.array(q[0]) if q[0] else np.array([d[0],ny+d[1],z]); R.append(p+np.array(d)*(.09 if kind=='laurel' else .05)+np.array([0,0,.10*math.cos(t+np.pi)]))
    R=np.array(R)
    if kind=='circlet':
        tube(R[:-1],.030,GREEN,.25,True,1); tube(R[:-1]+[0,0,.06],.012,GREEN,.25,True,1); bead(R[90]+[0,-.03,.03],.085,RED,.12,0,.6); return
    r=np.random.default_rng(3)
    for i in range(0,180,3):   # laurel: two rows of leaves running to the brow, open at the front
        t=a[i]; 
        if abs(t)<.16: continue
        s=1 if t<0 else -1; tan=R[(i+1)%181]-R[i-1]; tan=tan/np.linalg.norm(tan)*s; out=np.array([math.sin(t),-math.cos(t),0])
        for up in(1,-1): leaf(R[i],tan*.9+np.array([0,0,.55*up])+out*.35+r.normal(0,.06,3),out,.27,.062)
    tube(R[:-1],.018,tuple(.6*x for x in GREEN),.4,True,1)
def leaf(p,d,n,l,w):
    d=d/np.linalg.norm(d); s=np.cross(d,n); s/=np.linalg.norm(s); u=np.linspace(0,1,9); V=[];F=[]
    for i,t in enumerate(u):
        ww=w*math.sin(math.pi*min(1,t*.96+.04))**.8; c=p+d*l*t+n*.05*math.sin(t*3); V+= [c-s*ww,c-n*.018,c+s*ww]
        if i: k=3*i; F+=[(k-3,k-2,k+1,k),(k-2,k-1,k+2,k+1)]
    me=bpy.data.meshes.new('leaf'); me.from_pydata([list(map(float,x)) for x in V],[],F); me.polygons.foreach_set('use_smooth',[True]*len(F)); o=bpy.data.objects.new('leaf',me); bpy.context.collection.objects.link(o); M=bpy.data.materials.get('leafmat')
    if not M: M,b,_=mat('leafmat'); b.inputs['Base Color'].default_value=(*GREEN,1); b.inputs['Metallic'].default_value=1; b.inputs['Roughness'].default_value=.38
    me.materials.append(M); so=o.modifiers.new('t','SOLIDIFY'); so.thickness=.012
def ears(m,kind):
    e=m.W[sorted(EARS)]
    for k in(e[e[:,0]>0],e[e[:,0]<0]):
        x=k[k[:,2].argmin()]+np.array([np.sign(k[0,0])*.02,-.02,-.03])
        if kind=='studs': bead(x,.055,GREEN,.2)
        elif kind=='drops': bead(x,.034,GREEN,.2); bead(x+[0,-.01,-.17],.062,GREEN,.18); tube(np.array([x,x+[0,-.01,-.17]]),.010,GREEN,.3,False,1)
        else: bpy.ops.mesh.primitive_torus_add(location=x+np.array([0,0,-.13]),major_radius=.125,minor_radius=.016,rotation=(0,math.pi/2,.35)); o=bpy.context.object; M,q,_=mat('hoop'); q.inputs['Base Color'].default_value=(*GREEN,1); o.data.materials.append(M); metal(o,.22); bpy.ops.object.shade_smooth()
