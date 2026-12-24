"""Packs parts.py's pictures for the game, which puts people together from them (src/Web/wwwroot/js/people.js).
   python partsheet.py DIR AGX.png OUT_DIR        (only pictures that are new or changed are packed again)"""
import os; os.environ['OPENCV_IO_ENABLE_OPENEXR']='1'
import sys,glob,json,functools,numpy as np,cv2
from PIL import Image
from finish import kuwahara
HUES=dict(black=(.010,.007,.006),dark=(.030,.015,.008),brown=(.075,.036,.017),chestnut=(.115,.040,.015),copper=(.26,.075,.018),fair=(.34,.19,.075),flaxen=(.60,.42,.22),steel=(.22,.21,.20),white=(.62,.60,.57))
HOUSE=dict(ember=(.30,.050,.020),teal=(.012,.13,.115),wine=(.13,.012,.032),navy=(.016,.034,.115),moss=(.060,.085,.028),violet=(.075,.026,.13),ochre=(.34,.17,.030),slate=(.055,.065,.085))
TRIM=dict(iron=(.16,.16,.17),bronze=(.45,.21,.08),silver=(.62,.62,.62),gold=(.78,.48,.15),ivory=(.62,.57,.47),ink=(.02,.02,.026))
WARM=np.array((1.,.95,.89),np.float32)
def luts(p):
    n=33; a=cv2.imread(p,cv2.IMREAD_UNCHANGED)[...,2::-1].astype(np.float32)/65535; return a[::-1].reshape(n,n,n,3)   # [b,g,r]; the picture is written bottom row first
def tone(x,L):
    n=L.shape[0]; t=np.clip((np.log2(np.maximum(x,0)+2**-11.)+11)/15,0,1)*(n-1); i=np.minimum(t.astype(int),n-2); f=t-i; o=0
    for c in range(8):
        r,g,b=c&1,c>>1&1,c>>2&1; w=np.where(r,f[...,0],1-f[...,0])*np.where(g,f[...,1],1-f[...,1])*np.where(b,f[...,2],1-f[...,2]); o=o+w[...,None]*L[i[...,2]+b,i[...,1]+g,i[...,0]+r]
    o=np.clip((o-.02)*1.12,0,1)**.86; return np.clip(o*np.array([1.,.985,.95])+np.array([.012,.014,.02]),0,1)
def read(f): return np.nan_to_num(np.clip(cv2.imread(f,cv2.IMREAD_UNCHANGED)[...,[2,1,0,3]].astype(np.float32),0,64))
HI=4.
def fill(rgb,a):
    """colour carried out past the edge, so neither the brush nor the packing leaves a dark rim"""
    c=rgb/np.maximum(a,1e-4); out=np.where(a>.6,c,0); w=(a>.6).astype(np.float32)[...,0]
    for s in(1,2,4,8,16):
        n=cv2.GaussianBlur(out*w[...,None],(0,0),s); d=cv2.GaussianBlur(w,(0,0),s)[...,None]; k=(w[...,None]<.5)&(d>1e-3); out=np.where(k,n/np.maximum(d,1e-6),out); w=np.maximum(w,k[...,0].astype(np.float32))
    return np.where(a>.04,np.where(a>.6,c,out*.6+c*.4),out)
def code(rgb,a,brush=True):
    """light and cover as the game reads them; worked only where there is something, for speed"""
    y0,y1,x0,x1=box(a[...,0],1e-5,24); z=np.zeros(rgb.shape[:2]+(4,),np.float32); z[y0:y1,x0:x1]=code_(rgb[y0:y1,x0:x1],a[y0:y1,x0:x1],brush); return z
def code_(rgb,a,brush):
    e=((np.clip(fill(rgb,a),0,HI)/HI)**(1/2.4)).astype(np.float32); e=e*.62+kuwahara(e,a,3.2)*.38 if brush else e; return np.concatenate([e,np.clip(a,0,1)],2)
def box(a,t=.004,pad=1): ys,xs=np.where(a>t); return max(0,ys.min()-pad),min(a.shape[0],ys.max()+1+pad),max(0,xs.min()-pad),min(a.shape[1],xs.max()+1+pad)
def save(im,f,q=86): Image.fromarray((np.clip(im,0,1)*255+.5).astype(np.uint8)).save(f,quality=q,alpha_quality=95,method=6,exact=True)
def flesh(n,d,o):
    """one face at an age in a mood. The calm one whole; another only where it moves, to lie over the calm. Under it in the same picture: the eye, the iris (light alone,
    to be given a colour) and two pairs of brows. Where each goes: [x, y, wide, high, how far down the picture]"""
    pid,band,feel=n.split('_'); r=lambda k,e='':read(f'{d}/{k}_{n}{e}.exr'); f=r('face'); x=code(f[...,:3],f[...,3:]); P=[]
    if feel=='calm': y0,y1,x0,x1=box(f[...,3]); P.append((x[y0:y1,x0:x1],x0,y0))
    else:
        c=read(f'{d}/face_{pid}_{band}_calm.exr'); g=lambda v:cv2.GaussianBlur(v[...,:3].mean(2),(0,0),3); c=c*(f[...,3:]>0); q=np.abs(g(f)-g(c))/(g(c)+.02)*(cv2.erode((f[...,3]>0).astype(np.uint8),np.ones((13,13),np.uint8))>0); w=np.clip((cv2.GaussianBlur((q>.022).astype(np.float32),(0,0),5)-.04)/.12,0,1); m,L_,S_,_=cv2.connectedComponentsWithStats((w>0).astype(np.uint8)); keep=[i for i in range(1,m) if S_[i,4]>400]
        w=w*np.isin(L_,keep); x[...,3]*=w; y0,y1,x0,x1=box(x[...,3]); P.append((x[y0:y1,x0:x1],x0,y0))
    k=np.clip(r('eyemask')[...,3:],0,1); b=r('blue'); s=k*(b[...,3:]>0); q=np.abs(f[...,:3]-b[...,:3]).sum(2)/(f[...,:3].sum(2)+b[...,:3].sum(2)+1e-3)*s[...,0]; i=np.clip(cv2.GaussianBlur((q-.03)/.07,(0,0),1.2),0,1)[...,None]*s
    light=np.repeat(b[...,:3]@np.array((.25,.5,.25),np.float32)[:,None],3,2)
    for im in(np.concatenate([(np.clip(f[...,:3],0,HI)/HI)**(1/2.4),s],2),np.concatenate([(np.clip(light,0,HI)/HI)**(1/2.4),i],2)): y0,y1,x0,x1=box(im[...,3]); P.append((im[y0:y1,x0:x1],x0,y0))
    for e in('_1','_2'): v=r('brow',e); y0,y1,x0,x1=box(v[...,3]); P.append((code(v[...,:3],v[...,3:],False)[y0:y1,x0:x1],x0,y0))
    W=max(p[0].shape[1] for p in P); H=sum(p[0].shape[0] for p in P); S=np.zeros((H,W,4),np.float32); y=0; at=[]
    for im,x0,y0 in P: h,w_=im.shape[:2]; S[y:y+h,:w_]=im; at.append([int(x0),int(y0),w_,h,y]); y+=h
    name=f'{pid}_{band}' if feel=='calm' else n; save(S,f'{o}/{name}.webp',84); return name,at
def one_part(j):
    n,d,o=j; cv2.setNumThreads(1)
    if n.startswith('face_'): return flesh(n[5:],d,o)
    if n.startswith('shade_'):
        sex=n.split('_')[1]; a,b=read(f'{d}/{n}.exr'),read(f'{d}/bare_{sex}.exr'); g=lambda v:cv2.GaussianBlur(v[...,:3].mean(2),(0,0),1.2); s=np.where(b[...,3]>.02,np.clip(g(a)/np.maximum(g(b),1e-3),0,1),1); H=s.shape[0]; s=cv2.resize(s,(H//2,H//2),interpolation=cv2.INTER_AREA); y0,y1,x0,x1=box(1-s,.01); Image.fromarray((np.repeat(s[y0:y1,x0:x1,None],3,2)*255).astype(np.uint8)).save(f'{o}/{n}.webp',quality=80,method=6); return n,[[int(x0)*2,int(y0)*2,int(x1-x0)*2,int(y1-y0)*2,0]]
    x=read(f'{d}/{n}.exr'); y0,y1,x0,x1=box(x[...,3]); im=code(x[...,:3],x[...,3:],not n.startswith(('rank','worn')))[y0:y1,x0:x1]; save(im,f'{o}/{n}.webp'); return n,[[int(x0),int(y0),im.shape[1],im.shape[0],0]]
def scar(d,o,sex):
    """an old cut from the brow to the cheek: paler than the skin, with a dark lip. A picture to multiply by, at half its strength"""
    b=read(f'{d}/bare_{sex}.exr'); H=b.shape[0]; P=(np.array(dict(female=[(.507,.385),(.513,.42),(.530,.47),(.545,.525),(.548,.565)],male=[(.512,.385),(.520,.42),(.540,.47),(.556,.53),(.560,.575)])[sex])*H*4).astype(np.int32); A=np.zeros((H*4,H*4),np.float32); B=A.copy()
    for i in range(len(P)-1):
        t=int(4*(5-abs(i-1.5))*.8); cv2.line(A,tuple(map(int,P[i])),tuple(map(int,P[i+1])),1.,t,cv2.LINE_AA); cv2.line(B,tuple(map(int,P[i]+[14,4])),tuple(map(int,P[i+1]+[14,4])),1.,max(3,t//2),cv2.LINE_AA)
    f=lambda v,s:cv2.GaussianBlur(cv2.resize(v,(H,H),interpolation=cv2.INTER_AREA),(0,0),s)[...,None]; a,k=f(A,.9),f(B,1.1); m=1+a*np.array((.30,.16,.18))-np.clip(k-a,0,1)*np.array((.30,.42,.40)); y0,y1,x0,x1=box(np.abs(m-1).max(2),.004); Image.fromarray((np.clip(m[y0:y1,x0:x1]/2,0,1)*255+.5).astype(np.uint8)).save(f'{o}/scar_{sex}.webp',quality=92,method=6); return f'scar_{sex}',[[int(x0),int(y0),int(x1-x0),int(y1-y0),0]]
def pack(d,agx,o):
    """every part as a WebP cut to its own box: colour in the 2.4 root of linear light over HI, cover in the alpha; where each goes in people.json"""
    from concurrent.futures import ProcessPoolExecutor
    os.makedirs(o,exist_ok=True); L=luts(agx); done={os.path.basename(f)[:-5] for f in glob.glob(d+'/*.done')}; old=json.load(open(o+'/people.json')) if os.path.exists(o+'/people.json') else dict(at={})
    A=[f for f in sorted(glob.glob(d+'/*.exr')) if os.path.basename(f).count('.')==1]; F=[]
    for f in A:
        n=os.path.basename(f)[:-4]; k=n.split('_')[0]
        if k in('bare','blue','eyemask','brow') or k=='face' and (n not in done or n.rsplit('_',1)[0]+'_calm' not in done): continue
        w=n[5:].replace('_calm','') if k=='face' else n; q=f'{o}/{w}.webp'
        F.append((n,w,not(w in old['at'] and os.path.exists(q) and os.path.getmtime(q)>os.path.getmtime(f))))
    with ProcessPoolExecutor(int(os.environ.get('JOBS','4'))) as p: J=dict(p.map(one_part,[(n,d,o) for n,_,new in F if new]))
    at={w:J.get(w) or old['at'][w] for _,w,_ in F}
    for s in('female','male'):
        n,v=scar(d,o,s); at[n]=v
    who={}
    for w in at:
        q=w.split('_')
        if len(q)==2 and q[1] in('child','youth','adult','older','elder'): who.setdefault(q[0],[]).append(q[1])
    ANC=dict(af='african',ea='east_asian',le='levantine',me='mediterranean',no='northern',so='south_asian',st='steppe'); T=(np.clip(L,0,1)*255+.5).astype(np.uint8).reshape(33*33,33,3); Image.fromarray(T).save(o+'/tone.png')
    for f in glob.glob(o+'/*.webp'):
        if os.path.basename(f)[:-5] not in at: os.remove(f)
    json.dump(dict(note='People in parts, made in code; see tools/art/heads/README.md',size=int(read(f'{d}/bare_female.exr').shape[0]),hi=HI,hues=HUES,trim=TRIM,warm=WARM.tolist(),faces={k:dict(sex='female' if k[0]=='f' else 'male',ancestry=ANC[k[1:3]],ages=v) for k,v in sorted(who.items())},at=at),open(o+'/people.json','w'),separators=(',',':')); print(len(at),'parts,',len(who),'faces,',round(sum(os.path.getsize(f) for f in glob.glob(o+'/*'))/1e6,2),'MB,',len(J),'packed now')
if __name__=='__main__': pack(*sys.argv[1:4])
