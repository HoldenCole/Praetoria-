"""Finishes laid on the modelled heads: `engraved` (the ink alone, so the game can tint the paper), `carved` and `modelled` (brushed).
   python finish.py IN_DIR ../../../src/Web/wwwroot/img/faces"""
import sys,glob,os,numpy as np,cv2
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
def load(f): return np.asarray(Image.open(f).convert('RGBA')).astype(np.float32)/255
def kuwahara(x,al,r=4,q=8,n=8):
    """brush strokes: each point takes the calmest of eight sectors laid along the form (Kyprianidis' anisotropic Kuwahara)"""
    g=cv2.cvtColor(x,cv2.COLOR_RGB2GRAY); gx,gy=cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1); E,F,G=(cv2.GaussianBlur(v,(0,0),3) for v in(gx*gx,gx*gy,gy*gy)); ph=.5*np.arctan2(2*F,E-G)+np.pi/2; rt=np.sqrt((E-G)**2+4*F*F); an=rt/(E+G+1e-6); a,b=r*(1+an),r/(1+an)
    H,W=g.shape; yy,xx=np.mgrid[0:H,0:W].astype(np.float32); c,s=np.cos(ph),np.sin(ph); num=0; den=0
    for k in range(n):
        mu=0; m2=0; ws=0
        for rad in(.25,.5,.75,1.):
            for da in(-.3,0,.3):
                t=2*np.pi*k/n+da; u,v=a*rad*np.cos(t),b*rad*np.sin(t); mx,my=(xx+u*c-v*s).astype(np.float32),(yy+u*s+v*c).astype(np.float32); p=cv2.remap(x,mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); w=np.exp(-2*rad*rad); mu=mu+p*w; m2=m2+p*p*w; ws+=w
        mu/=ws; sd=np.sqrt(np.maximum(m2/ws-mu*mu,0)).sum(2,keepdims=True); w=1/(1+(60*sd)**q); num=num+mu*w; den=den+w
    return num/den
def noise(H,W,s,seed): r=np.random.default_rng(seed); return cv2.GaussianBlur(r.random((H,W)).astype(np.float32),(0,0),s)
def paint(f,seed=0):
    x=load(f); a=x[...,3:]; H,W=a.shape[:2]
    # the wall behind: neutral, brushed, lighter where the light falls; the game lays the house's colour over it
    yy,xx=np.mgrid[0:H,0:W]/H; n=noise(H,W,9,seed); n=(n-n.mean())/n.std(); st=cv2.GaussianBlur(np.random.default_rng(seed).random((H,W)).astype(np.float32),(0,0),sigmaX=14,sigmaY=1.6); st=(st-st.mean())/st.std()
    v=.30-.22*np.hypot(xx-.28,yy-.30)+.010*n+.004*st; bg=np.clip(v,.04,1)[...,None]*np.array([.92,1.,1.10],np.float32); y=x[...,:3]*a+bg*(1-a)
    y=np.clip(y,0,1).astype(np.float32); z=kuwahara(y,a,5); z=kuwahara(z.astype(np.float32),a,3); eye=.35; z=z*(1-eye)+y*eye       # keep some of the drawing under the paint
    g=cv2.cvtColor(z.astype(np.float32),cv2.COLOR_RGB2GRAY)[...,None]; z=g+(z-g)*.86; z=np.clip((z-.02)*1.12,0,1)**.86; z=z*np.array([1.,.985,.95])+np.array([.012,.014,.02])
    r=np.random.default_rng(seed+1); w=cv2.GaussianBlur(r.random((H,W)).astype(np.float32),(0,0),.7); w=(w-w.mean())/w.std()*(1-a[...,0]*.8); g=g[...,0]; dx,dy=cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1); z=z*(1+.022*w+np.clip((dx+dy)*.10,-.05,.05))[...,None]
    return Image.fromarray((np.clip(z,0,1)*255).astype(np.uint8))
def engrave(f,S=2):
    """a banknote's line: strokes that swell with the shade and bend over the form, crossed in the deepest shade"""
    x=load(f); y=load(f.replace('.stone','.flesh')); a=np.maximum(x[...,3],y[...,3]); L=lambda q:cv2.cvtColor(q[...,:3],cv2.COLOR_RGB2GRAY)*q[...,3]
    # the carving gives the form; the living head gives the eye, the brow, the colour of hair, skin and cloth
    s,l=L(x),L(y)**.55; g=(s*(.30+.80*np.minimum(1.15,l/max(.05,np.percentile(l[a>.5],85)))))*a+(1-a); H,W=g.shape; g=cv2.resize(g,(W*S,H*S),interpolation=cv2.INTER_CUBIC); a=cv2.resize(a,(W*S,H*S)); m=a>.5
    lo,hi=np.percentile(g[m],[2,97]); t=np.clip((g-lo)/(hi-lo),0,1); cl=cv2.createCLAHE(2.2,(6,6)); t2=cl.apply((t*255).astype(np.uint8))/255.; t=.45*t+.55*t2; t[~m]=1; t=t**.72
    form=cv2.GaussianBlur(np.where(m,t,.6).astype(np.float32),(0,0),9*S); yy,xx=np.mgrid[0:H*S,0:W*S].astype(np.float32); cx=(xx[m].mean()); p=3.5*S
    bow=((xx-cx)/(W*S))**2*46*S
    def lines(ang,shift): u=yy*np.cos(ang)+xx*np.sin(ang)+bow+form*24*S+shift; return .5+.5*np.cos(2*np.pi*u/p)
    d=1-t; ink=np.zeros_like(t); k=.75
    sm=lambda v,w:np.clip(v/w+.5,0,1)
    ink=np.maximum(ink,sm(lines(-.42,0)-(1-np.clip(d*1.02-.05,0,1)),.28)); ink=np.maximum(ink,sm(lines(.62,1)-(1-np.clip((d-.50)*1.25,0,1)),.28)*(d>.5))
    e=cv2.GaussianBlur(t.astype(np.float32),(0,0),1.0*S)-cv2.GaussianBlur(t.astype(np.float32),(0,0),2.0*S); ink=np.maximum(ink,np.clip(-e*11-.35,0,1)); ink=np.maximum(ink,np.clip((d-.90)*9,0,1)); ink*=m
    e2=cv2.resize(l.astype(np.float32),(W*S,H*S),interpolation=cv2.INTER_CUBIC); e2=cv2.GaussianBlur(e2,(0,0),.7*S)-cv2.GaussianBlur(e2,(0,0),2.4*S); ink=np.maximum(ink,np.clip(-e2*13-.45,0,1)*m); ink*=1-np.clip(e2*9-.5,0,.8)   # the drawn line of lid, pupil, brow and mouth, and the light left in the eye
    ed=cv2.GaussianBlur(a,(0,0),.8*S); ink=np.maximum(ink,np.clip(1-np.abs(ed-.5)*3.2,0,1)*(yy<H*S-2))
    ink=cv2.resize(ink.astype(np.float32),(W*S,H*S)); o=np.zeros((H*S,W*S,4),np.uint8); o[...,3]=(ink*255).astype(np.uint8); return Image.fromarray(o).resize((480,480),Image.LANCZOS)
def one(j):
    cv2.setNumThreads(1); f,out=j; n=os.path.basename(f).split('.')[0]
    import zlib
    if '.flesh' in f: paint(f,zlib.crc32(n[:5].encode())%999).resize((320,320),Image.LANCZOS).save(f'{out}/modelled/{n}.webp',quality=82,method=6)
    else: engrave(f).save(f'{out}/engraved/{n}.webp',quality=40,alpha_quality=20,method=6); Image.open(f).resize((320,320),Image.LANCZOS).save(f'{out}/carved/{n}.webp',quality=82,method=6)
if __name__=='__main__':
    i,o=sys.argv[1:3]; [os.makedirs(f'{o}/{k}',exist_ok=True) for k in('engraved','carved','modelled')]
    with ProcessPoolExecutor(4) as p: list(p.map(one,[(f,o) for f in sorted(glob.glob(i+'/*.png'))]))
