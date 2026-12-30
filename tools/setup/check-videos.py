# Compares the H.264 clips inside converted bundles with the original WebM (~/re/ena/work/video/web, from "ena-convert videos"). Usage: check-videos.py <folder with bundles> <out folder for the clips> [name filter]. GPL-3.0-or-later.
import sys,os,glob,subprocess,json,numpy as np,UnityPy
from concurrent.futures import ThreadPoolExecutor
src,out=sys.argv[1:3]; flt=sys.argv[3] if len(sys.argv)>3 else ''; os.makedirs(out,exist_ok=True); here=os.path.expanduser('~/re/ena/work/video'); clips={}
for b in sorted(glob.glob(src+'/data-*assets')):
    env=UnityPy.load(b)
    for o in env.objects:
        if o.type.name!='VideoClip': continue
        t=o.read_typetree(); n=t['m_Name']
        r=t['m_ExternalResources']; name=os.path.basename(r['m_Source']); f=next(iter(env.files.values())).files; res=next(v for k,v in f.items() if os.path.basename(k)==name)
        res.Position=r['m_Offset']; d=res.read_bytes(r['m_Size']); isMp4=bytes(d[4:8])==b'ftyp'; p=f"{out}/{n}{'.split' if t.get('m_HasSplitAlpha') else ''}.{'mp4' if isMp4 else 'webm'}"
        open(p,'wb').write(d); clips[n]=(p,bool(t.get('m_HasSplitAlpha')),isMp4)
def raw(p,dec,fmt,w,h,k,ch):
    d=subprocess.run(['ffmpeg','-v','error',*dec,'-i',p,'-an','-vf',f"select='not(mod(n,{k}))'",'-fps_mode','passthrough','-pix_fmt',fmt,'-f','rawvideo','-'],capture_output=True).stdout; return np.frombuffer(d,np.uint8).reshape(-1,int(w*h*ch))
def pl(a,w,h): n=w*h; return a[:n].reshape(h,w).astype(np.float32),a[n:n+n//4].reshape(h//2,w//2).astype(np.float32),a[n+n//4:n+n//2].reshape(h//2,w//2).astype(np.float32)
def one(n):
    p,split,mp4=clips[n]; web=f'{here}/web/{n}.webm'
    if not mp4: return n,'still WebM'
    pr=lambda q: subprocess.run(['ffprobe','-v','error','-count_packets','-select_streams','v:0','-show_entries','stream=width,height,nb_read_packets,duration,profile,level','-of','json',q],capture_output=True,text=True).stdout
    a,b=(json.loads(pr(q))['streams'][0] for q in (web,p)); w,h,c=a['width'],a['height'],int(a['nb_read_packets']); W=b['width']
    if (W,b['height'],int(b['nb_read_packets']))!=(w*2 if split else w,h,c): return n,f"differs: {a} {b}"
    k=max(1,c//8); A=raw(web,['-c:v','libvpx'],'yuva420p' if split else 'yuv420p',w,h,k,2.5 if split else 1.5); B=raw(p,[],'yuv420p',W,h,k,1.5); s=[]
    if len(A)!=len(B): return n,f'{len(A)} and {len(B)} pictures'
    for x,y in zip(A,B):
        y0,u0,v0=pl(x,w,h); y1,u1,v1=pl(y,W,h); al=x[w*h*3//2:].reshape(h,w)/255. if split else np.ones((h,w)); al2=al[::2,::2]
        g=(y1[:,w:]-16)*255/219 if split else None; y1,u1,v1=y1[:,:w],u1[:,:w//2],v1[:,:w//2]
        if not split and (w>720 or h>576):
            cb,cr=u0-128,v0-128; ad=np.repeat(np.repeat(-0.118188*cb-0.212685*cr,2,0),2,1); y0=y0+ad; u0=128+1.018640*cb+0.114618*cr; v0=128+0.075049*cb+1.025327*cr
        z=max(al.sum(),1); z2=max(al2.sum(),1); s.append([(abs(y1-y0)*al).sum()/z,((y1-y0)*al).sum()/z,((abs(u1-u0)+abs(v1-v0))*al2).sum()/z2/2,((u1-u0)*al2).sum()/z2,((v1-v0)*al2).sum()/z2,0 if g is None else abs(g-al*255).mean(),0 if g is None else (abs(g-al*255)>40).mean()*100])
    return n,np.mean(s,0),b.get('profile'),b.get('level'),os.path.getsize(p)/1e6,os.path.getsize(web)/1e6,float(b['duration'])
with ThreadPoolExecutor(4) as x: R=list(x.map(one,[n for n in clips if flt in n]))
bad=[r for r in R if len(r)==2]; R=[r for r in R if len(r)>2]; print(len(R),'compared; not comparable:',bad)
if R:
    m=np.array([r[1] for r in R]); print('average: Y %.2f shift %.2f, UV %.2f shift %.2f %.2f, alpha %.2f, far off %.2f%%'%tuple(m.mean(0))); print('MB: %.0f from %.0f'%(sum(r[4] for r in R),sum(r[5] for r in R)),{(r[2],r[3]) for r in R})
    for r in sorted(R,key=lambda r:-r[1][0])[:5]+sorted(R,key=lambda r:-r[1][5])[:4]: print('  %s: Y %.2f shift %.2f, UV %.2f shift %.2f %.2f, alpha %.2f, far off %.2f%%'%(r[0],*r[1]),f'{r[4]:.1f} from {r[5]:.1f} MB, {r[4]*8/r[6]:.1f} Mbit/s')
