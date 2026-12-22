"""The brush laid on the modelled heads. The wall behind is left out: the game puts one in the house's colour there.
   python finish.py IN_DIR ../../../src/Web/wwwroot/img/portraits"""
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
    y=np.clip(y,0,1).astype(np.float32); z=kuwahara(y,a,3.2); eye=.62; z=z*(1-eye)+y*eye       # keep some of the drawing under the paint
    g=cv2.cvtColor(z.astype(np.float32),cv2.COLOR_RGB2GRAY)[...,None]; z=g+(z-g)*.86; z=np.clip((z-.02)*1.12,0,1)**.86; z=z*np.array([1.,.985,.95])+np.array([.012,.014,.02])
    r=np.random.default_rng(seed+1); w=cv2.GaussianBlur(r.random((H,W)).astype(np.float32),(0,0),.7); w=(w-w.mean())/w.std()*(1-a[...,0]*.8); g=g[...,0]; dx,dy=cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1); z=z*(1+.022*w+np.clip((dx+dy)*.10,-.05,.05))[...,None]
    return Image.fromarray((np.clip(z,0,1)*255).astype(np.uint8))
def one(j):
    import zlib
    cv2.setNumThreads(1); f,out=j; n=os.path.basename(f)[:-4]; z=paint(f,zlib.crc32(n[:5].encode())%999); z.putalpha(Image.open(f).convert('RGBA').split()[3]); z.save(f'{out}/{n}.webp',quality=84,alpha_quality=90,method=6)
if __name__=='__main__':
    i,o=sys.argv[1:3]; os.makedirs(o,exist_ok=True)
    with ProcessPoolExecutor(4) as p: list(p.map(one,[(f,o) for f in sorted(glob.glob(i+'/*.png'))]))
