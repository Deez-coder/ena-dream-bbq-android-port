# Unpacks the largest level of every crunched DXT picture of the game into <cache>/crunched, named after the SHA-256 of its packed bytes. For ena-convert --astc on the PC (private folder).
# Usage: python tools/uncrunch.py <game>_Data <cache folder>
import sys,os,hashlib,glob
import UnityPy,texture2ddecoder
D,C=sys.argv[1],os.path.join(sys.argv[2],'crunched'); os.makedirs(C,exist_ok=True); n=0
for f in sorted(glob.glob(D+'/*.assets')+glob.glob(D+'/level*')):
    if f.endswith('.resS') or os.path.isdir(f): continue
    for o in UnityPy.load(f).objects:
        if o.type.name!='Texture2D': continue
        t=o.read_typetree()
        if t['m_TextureFormat'] not in(28,29): continue
        s=t['m_StreamData']; raw=bytes(t['image data'])
        if s['size']:
            with open(os.path.join(D,os.path.basename(s['path'])),'rb') as r: r.seek(s['offset']); raw=r.read(s['size'])
        p=os.path.join(C,hashlib.sha256(raw).hexdigest().upper()[:32]); w,h=t['m_Width'],t['m_Height']; want=(w+3)//4*((h+3)//4)*(8 if t['m_TextureFormat']==28 else 16)
        if not os.path.exists(p):
            x=texture2ddecoder.unpack_unity_crunch(raw)
            if len(x)<want: sys.exit(f'{t["m_Name"]}: {len(x)} bytes, expected {want}')
            open(p,'wb').write(x[:want])
        n+=1
print(n,'crunched pictures unpacked')
