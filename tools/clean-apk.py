# Takes the Windows account name out of the paths the build tools leave in the APK (same length, so nothing moves). The result has no signature: sign it afterwards (tools/sign.ps1).
# Usage: python tools/clean-apk.py <in.apk> <out.apk> [account name]
import sys,re,os,zipfile,getpass
src,dst=sys.argv[1:3]; me=(sys.argv[3] if len(sys.argv)>3 else getpass.getuser()).encode(); u=me.decode().encode('utf-16le')
one=re.compile(rb'([Uu]sers[\\/]+)'+re.escape(me))
z=zipfile.ZipFile(src); o=zipfile.ZipFile(dst,'w'); n=0; left=[]
for i in z.infolist():
    if re.match(r'META-INF/(MANIFEST\.MF|.*\.(SF|RSA|DSA|EC))$',i.filename): continue
    d=z.read(i); d,k=one.subn(lambda m:m[1]+b'x'*len(me),d); n+=k; k=d.count(u); d=d.replace(u,('x'*len(me)).encode('utf-16le')); n+=k
    if me in d: left.append((i.filename,d.count(me)))
    j=zipfile.ZipInfo(i.filename,i.date_time); j.compress_type=i.compress_type; j.external_attr=i.external_attr; o.writestr(j,d,compresslevel=9)
o.close(); print(f'{n} places blanked; left:',left or 'none'); sys.exit(1 if left else 0)
