"""Face genes, hair and dress for people.py (first written for First Citizen, by the same owner)."""
import zlib
from roman import *
AX=[('head/head-fat',.35),('head/head-scale-horiz',.35),('head/head-scale-vert',.3),('head/head-scale-depth',.2),('head/head-angle',.3,'in','out'),
('nose/nose-hump',.75),('nose/nose-greek',.4),('nose/nose-curve',.5,'concave','convex'),('nose/nose-width1',.5),('nose/nose-width2',.5),('nose/nose-width3',.55),('nose/nose-point',.6,'up','down'),('nose/nose-scale-vert',.45),('nose/nose-scale-depth',.5),('nose/nose-volume',.4),('nose/nose-flaring',.4),('nose/nose-point-width',.5),
('mouth/mouth-scale-horiz',.5),('mouth/mouth-upperlip-volume',.6),('mouth/mouth-lowerlip-volume',.6),('mouth/mouth-angles',.25,'up','down'),('mouth/mouth-trans',.35,'up','down'),('mouth/mouth-scale-depth',.3),('mouth/mouth-cupidsbow',.5),
('chin/chin-width',.6),('chin/chin-height',.5),('chin/chin-prominent',.6),('chin/chin-prognathism',.35),('chin/chin-bones',.5),('chin/chin-cleft',.4),('chin/chin-jaw-drop',.4),
('forehead/forehead-scale-vert',.4),('forehead/forehead-temple',.4),('forehead/forehead-trans',.35,'forward','backward'),('eyebrows/eyebrows-angle',.4,'up','down'),('eyebrows/eyebrows-trans',.5,'up','down'),('neck/neck-scale-horiz',.4),
('cheek/*-cheek-bones',.7),('cheek/*-cheek-volume',.5),('cheek/*-cheek-inner',.4),('eyes/*-eye-scale',.45),('eyes/*-eye-height2',.45),('eyes/*-eye-corner1',.35,'up','down'),('eyes/*-eye-corner2',.3,'up','down'),('eyes/*-eye-trans',.35,'in','out'),('eyes/*-eye-bag',.4),('eyes/*-eye-eyefold',.5,'up','down'),
('ears/*-ear-scale',.4),('ears/*-ear-wing',.6),('ears/*-ear-lobe',.5)]
SHAPE=['oval','round','rectangular','square','triangular','invertedtriangular','diamond']
def draw(r): return np.clip(r.normal(0,.62,len(AX)),-1.25,1.25)
def genes(sex,line,k):
    a=np.random.default_rng(700+line); b=np.random.default_rng(zlib.crc32(f'{sex}{line}.{k}'.encode())); kin=draw(a); own=draw(b); w=.6; v=(kin*w+own*(1-w)*1.9)*(1.1 if sex=='male' else .75); g={}
    for x,val in zip(AX,v):
        n,amp=x[:2]; lo,hi=(x[2],x[3]) if len(x)>2 else ('decr','incr')
        if sex=='female' and 'eyebrows-angle' in n: val=abs(val)*.6
        for side in (('l','r') if '*' in n else ('',)): g[n.replace('*',side)+'-'+(hi if val>0 else lo)]=min(1,abs(val)*amp*1.2)
    S1,S2=(SHAPE[int(x.integers(7))] for x in (a,b)); f1,f2=.3+.4*a.random(),.2+.35*b.random(); wt,mu,i=float(np.clip(b.normal(.5,.2),.12,.95)),float(b.uniform(.35,.7)),int(b.integers(11))
    if sex=='male':   # level or lifted brows: slanting down to the nose they make a villain of an honest man
        up=g.pop('eyebrows/eyebrows-angle-up',0); down=g.pop('eyebrows/eyebrows-angle-down',0); g['eyebrows/eyebrows-angle-up']=.3+.4*up+.15*down; g['eyebrows/eyebrows-trans-up']=max(g.pop('eyebrows/eyebrows-trans-up',0),.15); g.pop('eyebrows/eyebrows-trans-down',0)
        g['head/head-'+S1]=f1; g['head/head-'+S2]=f2; return g,wt,mu,[1,12,8,9,1,12,8,9,12,8,12][i]   # full brows: thin ones look plucked
    # a woman keeps the family's nose and mouth, but not a man's jaw, brow or scowl
    for n in g:
        if n.startswith(('chin/','head/','neck/','forehead/')): g[n]*=.45
        if n.startswith('nose/'): g[n]*=.7
    soft={'square':'round','rectangular':'oval','triangular':'diamond'}; g['head/head-'+soft.get(S1,S1)]=f1*.7; g['head/head-'+soft.get(S2,S2)]=f2*.6
    for n in [n for n in g if 'eyebrows-angle' in n]: g['eyebrows/eyebrows-angle-up']=.35+.25*g.pop(n)   # level brows: slanting ones scowl
    for n,w in WOMAN.items():
        m=n.replace('incr','~').replace('decr','incr').replace('~','decr'); x=g.pop(m,0) if m!=n else 0; w-=x
        g[n if w>=0 else m]=min(1,g.get(n if w>=0 else m,0)+abs(w))
    return g,min(wt,.7),mu*.45,SLIM[i]
WOMAN={'chin/chin-width-decr':.45,'chin/chin-bones-decr':.4,'chin/chin-height-decr':.2,'nose/nose-scale-vert-decr':.25,'nose/nose-volume-decr':.25,'nose/nose-width2-decr':.2,'mouth/mouth-upperlip-volume-incr':.3,'mouth/mouth-lowerlip-volume-incr':.35,
**{f'eyes/{s}-eye-scale-incr':.4 for s in 'lr'},**{f'eyes/{s}-eye-height2-incr':.25 for s in 'lr'},**{f'cheek/{s}-cheek-bones-incr':.25 for s in 'lr'},'eyebrows/eyebrows-trans-up':.2,'neck/neck-scale-horiz-decr':.3,'head/head-scale-horiz-decr':.3,'head/head-oval':.35,'mouth/mouth-angles-up':.3,**{f'cheek/{s}-cheek-volume-decr':.2 for s in 'lr'}}
SLIM=[1,5,8,10,12,5,10,1,8,10,12]
WHITE=(.76,.72,.64); GOLD=(.62,.40,.09)
def loose(m,col,grey,n=26000):
    """a girl's hair, parted and falling behind the shoulders"""
    p,nn=m.roots(n,lambda p:(lambda a,y:y>line(a,0)-.02-.11*np.exp(-(a/.75)**2))(*m.uvw(p)),EARS); sg=np.where(p[:,0]+m.r.normal(0,.03,len(p))>=0,1,-1.); k=16; q=p.copy(); nr=nn; out=[p-nn*.02]; lay=m.r.random(len(p)); L=(1.7+.5*m.r.random(len(p)))/k; ph=m.r.normal(0,.4,len(p)); cl=m.r.integers(0,len(p),len(p)//45); fr=np.array([np.argmin(((p[cl]-x)**2).sum(1)) for x in p])
    for i in range(1,k+1):
        t=i/k; front=np.clip((m.ear[1]+.2-q[:,1])/1.0,0,1); d=np.stack([sg*(1-t)*1.2*(np.abs(q[:,0])<.85)*np.clip(.25+np.abs(q[:,0])/.3,0,1),front*1.3+.12,np.full(len(q),-.5-1.5*t)],1); d=tang(d,nr)*(1-t*.6)+d*t*.6; d[:,0]+=.22*np.sin(t*11+ph+fr*.7); d/=np.linalg.norm(d,axis=1)[:,None]; q=q+d*L[:,None]; q=q+(q[cl][fr]-q)*.12; q,nr=m.near(q,(.04+.13*lay)*min(1,.4+t*3)); out.append(q)
    two('hair',np.stack(out,1),.0042,col,grey,m.r)
def plaits(m,col,grey,sides=(-1,1),long=1.75,n=1500):
    """a plait over each shoulder (or one): three strands crossing, bound at the end"""
    k=44; t=np.linspace(0,1,k); r=m.r
    for sd in sides:
        a=np.array([sd*.86,m.ear[1]+.42,m.eye[2]-.55]); b=np.array([sd*.80,m.ear[1]-.62,m.eye[2]-.55-long]); c=a+(b-a)*t[:,None]; c[:,0]+=sd*.16*np.sin(t*np.pi); c,_=m.near(c,np.full(k,.27))
        for i in range(2,k-2): c[i]=c[i-2:i+3].mean(0)
        w=t*15; th=(.085*(1-.45*t)); P_=[]
        for s in range(3):
            f=w+s*2*np.pi/3; o=np.stack([.085*np.sin(f)*(1-.4*t),.05*np.sin(2*f),np.zeros(k)],1); g=r.normal(0,1,(n,1,3)); g/=np.linalg.norm(g,axis=2,keepdims=True); P_.append(c[None]+o[None]+g*th[None,:,None]*np.sqrt(r.random((n,1,1))))
        two('plait',np.concatenate(P_),.0045,col,grey,r)
def drape(m,col,seed=2,edge=None):
    b=m.chin; ny=m.ear[1]+.12; lim=lambda x: b[2]-1.75+x*1.15; k=lambda p: p[2]<lim(p[0]) and math.hypot(p[0]/.86,(p[1]-ny)/.86)>1 and p[2]<b[2]-.4 and p[2]>m.top-6
    cloth('drape',m,k,.2,folds((.68,.1,-.72),6.2,.11,seed),col,sub=4,band=(lambda v:(v[:,2]-lim(v[:,0])+.24)/.025,edge) if edge else None)
def cloak(m,col):
    b=m.chin; ny=m.ear[1]+.12; k=lambda p: math.hypot(p[0]/.9,(p[1]-ny)/.9)>1 and p[2]<b[2]-.4 and p[2]>m.top-6 and not(p[1]<ny+.1 and p[0]<.55 and p[2]<b[2]-.45+(p[0]-.0)*.2 and p[0]>-1.25)
    cloth('cloak',m,k,.22,folds((.9,.1,.3),5.4,.13,5),col,sub=4); import bpy as B; B.ops.mesh.primitive_uv_sphere_add(radius=.12,location=(-1.05,m.ear[1]-.42,b[2]-.62)); o=B.context.object; o.scale=(1,.4,1); M,bb,L=mat('pin'); bb.inputs['Base Color'].default_value=(*GOLD,1); bb.inputs['Metallic'].default_value=1; bb.inputs['Roughness'].default_value=.3; o.data.materials.append(M)
