from PIL import Image; import glob,hashlib,colorsys,json,os
import numpy as np
STYLE={'34355f95':'Glyph','7c9d0f52':'Steel','86dfc5bb':'Rune','a96acb0b':'Bright Rune','f5fd658':'Ornate','fd52f7f7':'Tech'}
seen=set(); out=[]
for f in sorted(glob.glob('/tmp/skz/skills/*.png')):
    b=open(f,'rb').read(); h=hashlib.md5(b).hexdigest()
    base=os.path.basename(f)
    if h in seen or base in ('image_f5fd658_05.png','image_f5fd658_06.png'): continue
    seen.add(h)
    im=Image.open(f).convert('RGBA')
    a=np.array(im)[:,:,3]
    ys,xs=np.nonzero(a>8); im=im.crop((xs.min(),ys.min(),xs.max()+1,ys.max()+1))
    im=im.resize(((im.width+1)//2,(im.height+1)//2),Image.LANCZOS)
    A=np.array(im).astype(np.int32); a=A[:,:,3]; H,W=a.shape
    # diamond: column with the tallest opaque span in the left 40%
    best=(0,0,0,0)
    for x in range(int(min(W*0.25, H*0.9))):
        r=np.nonzero(a[:,x]>60)[0]
        if len(r) and r[-1]-r[0]>best[0]: best=(r[-1]-r[0],x,r[0],r[-1])
    span,cx,t,bt=best; cy=(t+bt)/2; half=span/2
    # diamond's right edge: from cx go right along row cy until past the diamond's outline (opaque->clear->opaque..)
    dr=int(cx+half)
    # stretch run: columns with small change, between diamond right and 85% of width
    lo=min(W-2,dr+4); hi=int(W*0.9)
    d=[np.abs(A[:,x]-A[:,x+1]).sum() for x in range(lo,hi)]
    thr=np.percentile(d,40)*1.5+50
    run=(0,lo,lo); s=lo
    for i,v in enumerate(d+[1e18]):
        if v>thr:
            if i-(s-lo)>run[0]: run=(i-(s-lo),s,lo+i)
            s=lo+i+1
    _,s0,s1=run
    # inner box: at middle of the stretch run, the tallest clear gap
    mx=(s0+s1)//2; col=a[:,mx]
    gaps=[];g=None
    for y in range(H):
        if col[y]<50:
            g=y if g is None else g
        else:
            if g is not None: gaps.append((y-g,g,y)); g=None
    if g is not None: gaps.append((H-g,g,H))
    gl=max(gaps) if gaps else (0,0,H)
    _,iy0,iy1=gl
    # inner right: along the inner box's middle row from mx to the right until opaque
    ym=(iy0+iy1)//2; ix1=mx
    while ix1<W-1 and a[ym,ix1]<50: ix1+=1
    ix0=mx
    while ix0>0 and a[ym,ix0]<50: ix0-=1
    # colour: hue of bright saturated pixels
    rgb=A[:,:,:3]/255.0; m=(a>200)
    px=rgb[m]; hs=[colorsys.rgb_to_hsv(*p) for p in px[::7]]
    hs=[x for x in hs if x[1]>0.45 and x[2]>0.55]
    if len(hs)<30: cname='silver'
    else:
        hist=np.histogram([x[0] for x in hs],bins=12,range=(0,1))[0]; k=int(np.argmax(hist))
        cname=['red','orange','gold','lime','green','teal','cyan','blue','indigo','purple','magenta','pink'][k]
    key=[k for k in STYLE if k in base][0]
    name=f"{STYLE[key]} {cname}"
    fn=f"frame{len(out):02d}.png"; im.save('/tmp/frames/'+fn,optimize=False)
    out.append(dict(file=fn,name=name,w=W,h=H,s0=int(s0),s1=int(s1),cx=float(cx),cy=float(cy),dr=float(half),ix0=int(ix0),ix1=int(ix1),iy0=int(iy0),iy1=int(iy1),src=base))
# make names unique
from collections import Counter
c=Counter(o['name'] for o in out); k=Counter()
for o in out:
    if c[o['name']]>1: k[o['name']]+=1; o['name']+=f" {k[o['name']]}"
json.dump(out,open('/tmp/frames/frames.json','w'),indent=0)
for o in out: print(o['file'],o['name'],o['w'],o['h'],'stretch',o['s0'],o['s1'],'diamond',int(o['cx']),int(o['cy']),int(o['dr']),'inner',o['ix0'],o['ix1'],o['iy0'],o['iy1'])
