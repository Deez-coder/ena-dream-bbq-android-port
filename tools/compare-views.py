# compare-views.py <folder a> <folder b> <out.png> [only views above this difference]: any number of views
import sys,os,glob;sys.path.append(os.path.expandvars(r'%LOCALAPPDATA%/Packages/PythonSoftwareFoundation.Python.3.13_qbz5n2kfra8p0/LocalCache/local-packages/Python313/site-packages'))
from PIL import Image, ImageChops, ImageStat
a,b,out=sys.argv[1:4]; lim=float(sys.argv[4]) if len(sys.argv)>4 else -1; n=len(glob.glob(a+'/view*.png')); keep=[]
for i in range(n):
    if not os.path.exists(f'{b}/view{i}.png'): print(i,'no picture'); continue
    x,y=[Image.open(f'{d}/view{i}.png').convert('RGB') for d in (a,b)]; d=ImageChops.difference(x,y); m=sum(ImageStat.Stat(d).mean)/3; top=max(e[1] for e in d.getextrema())
    print(f'{i}: {m:.3f} max {top}',end='  '); keep+= [(x,y,d)] if m>lim else []
print(); W,H=520,240; s=Image.new('RGB',(W*3,H*max(1,len(keep[:9]))))
for r,(x,y,d) in enumerate(keep[:9]):
    for k,im in enumerate((x,y,d.point(lambda v:min(255,v*4)))): s.paste(im.resize((W,H)),(k*W,r*H))
s.save(out)
