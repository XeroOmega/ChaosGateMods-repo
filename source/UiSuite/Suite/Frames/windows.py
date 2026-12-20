from PIL import Image; import glob,hashlib,colorsys,json,os
import numpy as np
STYLE={'69425fde':'Circuit','a9caa23b':'Neon','d8ade8e7':'Ornate','dfab4e9e':'Pixel'}
out=[]
def run_min(d, lo):
    thr=np.percentile(d,40)*1.5+60
    best=(0,lo,lo); s=lo
    for i,v in enumerate(list(d)+[1e18]):
        if v>thr:
            if (lo+i)-s>best[0]: best=((lo+i)-s,s,lo+i)
            s=lo+i+1
    return best[1],best[2]
for f in sorted(glob.glob('/tmp/wz/windows/*.png')):
    base=os.path.basename(f)
    im=Image.open(f).convert('RGBA'); a=np.array(im)[:,:,3]
    ys,xs=np.nonzero(a>8); im=im.crop((xs.min(),ys.min(),xs.max()+1,ys.max()+1))
    im=im.resize(((im.width+1)//2,(im.height+1)//2),Image.LANCZOS)
    A=np.array(im).astype(np.int32); a=A[:,:,3]; H,W=a.shape
    # border thickness: at middle column from top, and middle row from left
    def thick(line):
        i=0
        while i<len(line) and line[i]<40: i+=1
        while i<len(line) and line[i]>=40: i+=1
        # skip small gaps (double lines) up to 4px
        j=i
        while True:
            k=j
            while k<len(line) and line[k]<40: k+=1
            if k-j<=3 and k<len(line):
                while k<len(line) and line[k]>=40: k+=1
                j=k
            else: break
        return j
    bt=int(np.median([thick(a[:,x]) for x in range(int(W*0.4),int(W*0.6))]))
    bl=int(np.median([thick(a[y,:]) for y in range(int(H*0.4),int(H*0.6))]))
    bb=int(np.median([thick(a[::-1,x]) for x in range(int(W*0.4),int(W*0.6))]))
    br=int(np.median([thick(a[y,::-1]) for y in range(int(H*0.4),int(H*0.6))]))
    band=max(bt,bb)
    lo=int(W*0.3); hi=int(W*0.7)
    d=[np.abs(A[:bt,x]-A[:bt,x+1]).sum()+np.abs(A[H-bb:,x]-A[H-bb:,x+1]).sum() for x in range(lo,hi)]
    sx0,sx1=run_min(d,lo)
    lo2=int(H*0.3); hi2=int(H*0.7)
    d2=[np.abs(A[y,:bl]-A[y+1,:bl]).sum()+np.abs(A[y,W-br:]-A[y+1,W-br:]).sum() for y in range(lo2,hi2)]
    sy0,sy1=run_min(d2,lo2)
    key=[k for k in STYLE if k in base][0]
    rgb=A[:,:,:3]/255.0; m=(a>200)
    hs=[colorsys.rgb_to_hsv(*p) for p in rgb[m][::5]]
    hs=[x for x in hs if x[1]>0.45 and x[2]>0.5]
    if len(hs)<40: cname='silver'
    else:
        hist=np.histogram([x[0] for x in hs],bins=12,range=(0,1))[0]; k=int(np.argmax(hist))
        cname=['red','orange','gold','lime','green','teal','cyan','blue','indigo','purple','magenta','pink'][k]
    fn=f"window{len(out):02d}.png"; im.save('/tmp/wframes/'+fn)
    out.append(dict(file=fn,name=f"{STYLE[key]} {cname}",w=W,h=H,sx0=int(sx0),sx1=int(sx1),sy0=int(sy0),sy1=int(sy1),bt=bt,bl=bl,bb=bb,br=br,src=base))
from collections import Counter
c=Counter(o['name'] for o in out); k=Counter()
for o in out:
    if c[o['name']]>1: k[o['name']]+=1; o['name']+=f" {k[o['name']]}"
json.dump(out,open('/tmp/wframes/frames.json','w'),indent=0)
for o in out: print(o['file'],o['name'],o['w'],o['h'],'x',o['sx0'],o['sx1'],'y',o['sy0'],o['sy1'],'border',o['bt'],o['bl'],o['bb'],o['br'])
