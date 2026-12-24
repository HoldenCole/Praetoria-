"""Puts people together from parts.py's pictures, and packs the parts for a page that does the same.
   python partsheet.py sheet DIR AGX.png OUT.png  |  python partsheet.py pack DIR AGX.png OUT_DIR"""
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
class Kit:
    def __init__(s,d,agx): s.d=d; s.L=luts(agx); s.get=functools.lru_cache(None)(s._get)
    def _get(s,n):
        f=f'{s.d}/{n}.exr'
        if not os.path.exists(f): return None
        x=cv2.imread(f,cv2.IMREAD_UNCHANGED)[...,[2,1,0,3]].astype(np.float32); x=np.nan_to_num(np.clip(x,0,64)); return x
    def shade(s,sex,h):
        a,b=s.get(f'shade_{sex}_{h}'),s.get(f'bare_{sex}')
        if a is None or b is None: return None
        k=cv2.GaussianBlur(a[...,:3].mean(2),(0,0),1.2)/np.maximum(cv2.GaussianBlur(b[...,:3].mean(2),(0,0),1.2),1e-3); return np.where(b[...,3]>.02,np.clip(k,0,1),1)[...,None]
    def eye(s,face,band,c):
        """the eye alone, its iris (where the brown and the blue drawing differ) given back the colour the bright light takes from it"""
        e,k,a,b=s.get(f'eyes_{face}_{band}_{c}'),s.get(f'eyemask_{face}_{band}'),s.get(f'eyes_{face}_{band}_brown'),s.get(f'eyes_{face}_{band}_blue'); m=np.clip(k[...,3:],0,1)*(e[...,3:]>0); q=np.abs(a[...,:3]-b[...,:3]).sum(2)/(a[...,:3].sum(2)+b[...,:3].sum(2)+1e-3); i=np.clip(cv2.GaussianBlur((q-.03)/.07,(0,0),1.2),0,1)[...,None]
        t=np.array(dict(brown=(.95,.60,.38),hazel=(1.,.80,.52),green=(.86,.98,.76),blue=(.80,.95,1.08),grey=(.90,.98,1.05))[c],np.float32); return np.concatenate([e[...,:3]*(1-i+i*t)*m,m],2)
    def one(s,face,sex,band='young',hair=None,hue='brown',eyes='brown',brow=1,beard=None,dress='coat',cloth='ember',trim='bronze',rank=0,skin=1.,wall=None,ev=.25):
        g=lambda v:np.array(v,np.float32); base=s.get(f'face_{face}_{band}'); y=base[...,:3].copy(); al=base[...,3:].copy(); H=g(HUES[hue])
        def lay(p,rgb): nonlocal y,al; a=p[...,3:]; y=y*(1-a)+rgb; al=al*(1-a)+a
        two=lambda p,c:(np.maximum(p[...,:1]-p[...,1:2],0)*2*c+p[...,1:2]*.62)*WARM   # a softer shine than the lamp gives
        y=y*(g((skin**.8,skin,skin**1.12)) if skin!=1 else 1); lay(*(lambda e:(e,e[...,:3]))(s.eye(face,band,eyes)))
        b=s.get(f'brow_{face}_{band}_{brow}')
        if b is not None:
            q=np.clip(b[...,3:]*1.3,0,1)/np.maximum(b[...,3:],1e-4); b=b*np.concatenate([q]*4,2); lay(b,two(b,np.minimum(H*.55,.10)*g((1.1,.86,.70))))
        def garment(p): lay(p,(np.maximum(p[...,:1]-p[...,2:3],0)*2*g(HOUSE[cloth])+np.maximum(p[...,1:2]-p[...,2:3],0)*2*g(TRIM[trim])+p[...,2:3])*WARM)
        garment(s.get(f'dress_{sex}_{dress}'))
        r=s.get(f'rank_{sex}_{rank}') if rank else None
        if r is not None and dress=='coat': garment(r)
        if beard: b=s.get(f'beard_{beard}'); lay(b,two(b,H))
        if hair:
            q=s.shade(sex,hair); y=y*q if q is not None else y; h=s.get(f'hair_{sex}_{hair}'); lay(h,two(h,H))
        o=tone(y/np.maximum(al,1e-3)*2**ev,s.L); 
        if wall is not None: o=o*al+np.array(wall)*(1-al)
        return (np.clip(o,0,1)*255).astype(np.uint8),(np.clip(al[...,0],0,1)*255).astype(np.uint8)
HI=4.
def fill(rgb,a):
    """colour carried out past the edge, so neither the brush nor the packing leaves a dark rim"""
    c=rgb/np.maximum(a,1e-4); out=np.where(a>.6,c,0); w=(a>.6).astype(np.float32)[...,0]
    for s in(1,2,4,8,16,32,64):
        n=cv2.GaussianBlur(out*w[...,None],(0,0),s); d=cv2.GaussianBlur(w,(0,0),s)[...,None]; k=(w[...,None]<.5)&(d>1e-3); out=np.where(k,n/np.maximum(d,1e-6),out); w=np.maximum(w,k[...,0].astype(np.float32))
    return np.where(a>.04,np.where(a>.6,c,out*.6+c*.4),out)
def one_part(j):
    f,d,agx,o=j; cv2.setNumThreads(1); K=Kit(d,agx); n=os.path.basename(f)[:-4]; x=K.get(n)
    if n.startswith('shade'):
        _,sex,h=n.split('_',2); s=np.repeat(K.shade(sex,h),3,2); H=s.shape[0]; Image.fromarray((cv2.resize(s,(H//2,H//2),interpolation=cv2.INTER_AREA)*255).astype(np.uint8)).save(f'{o}/{n}.webp',quality=80,method=6); return n,[0,0]
    if n.startswith('eyes'): x=K.eye(*n.split('_')[1:])
    rgb,a=x[...,:3],x[...,3:]; ys,xs=np.where(a[...,0]>.004); y0,y1,x0,x1=max(0,ys.min()-1),ys.max()+2,max(0,xs.min()-1),xs.max()+2; e=((np.clip(fill(rgb,a),0,HI)/HI)**(1/2.4)).astype(np.float32)
    if not n.startswith(('eyes','brow','rank')): e=e*.62+kuwahara(e,a,3.2)*.38
    im=np.concatenate([e,np.clip(a,0,1)],2)[y0:y1,x0:x1]; Image.fromarray((np.clip(im,0,1)*255+.5).astype(np.uint8)).save(f'{o}/{n}.webp',quality=86,alpha_quality=95,method=6,exact=True); return n,[int(x0),int(y0)]
def pack(d,agx,o):
    """every part as a WebP cut to its own box: colour in the 2.4 root of linear light over HI, cover in the alpha"""
    from concurrent.futures import ProcessPoolExecutor
    os.makedirs(o,exist_ok=True); K=Kit(d,agx); F=[f for f in sorted(glob.glob(d+'/*.exr')) if os.path.basename(f).count('.')==1 and not os.path.basename(f).startswith(('bare','eyemask'))]
    with ProcessPoolExecutor(4) as p: J=dict(p.map(one_part,[(f,d,agx,o) for f in F]))
    L=(np.clip(K.L,0,1)*255+.5).astype(np.uint8).reshape(33*33,33,3); Image.fromarray(L).save(o+'/tone.png'); json.dump(dict(at=J,size=int(K.get('bare_female').shape[0]),hi=HI,hues=HUES,house=HOUSE,trim=TRIM,warm=WARM.tolist()),open(o+'/parts.json','w'))
if __name__=='__main__':
    if sys.argv[1]=='pack': pack(*sys.argv[2:5])
