# share-texts.py <release folder name> <shown name>: the texts that go with a release: READ ME FIRST.txt (docs/TESTERS.md if there is one, else docs/GUIDE.md) and THIRD-PARTY.txt (licences of what is in the app)
import glob,os,sys
H=os.path.expanduser('~').replace('\\','/')+'/'; R=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); S=H+f're/ena/releases/{sys.argv[1]}/share/'; os.makedirs(S,exist_ok=True)
f=R+'/docs/TESTERS.md'; f=f if os.path.exists(f) else R+'/docs/GUIDE.md'; s=open(f,encoding='utf-8').read(); t=s.replace('# For testers',f'BBQ Port {sys.argv[2]}: for testers',1).replace('# Guide',f'BBQ Port {sys.argv[2]}',1).replace('## ','').replace('`',''); open(S+'READ ME FIRST.txt','w',encoding='utf-8-sig',newline='\r\n').write(t)
mit=open(glob.glob(H+'re/ena/unity/Library/PackageCache/com.code-philosophy.hybridclr@*/LICENSE')[0],encoding='utf-8').read(); body=mit[mit.index('Permission is hereby'):]
n=open(H+'Tools/android-sdk/emulator/NOTICE.txt',encoding='utf-8',errors='replace').read(); i=n.index('TERMS AND CONDITIONS FOR USE'); i=n.rindex('Apache License',0,i); j=n.index('END OF TERMS AND CONDITIONS',i); ap=n[i:j]+'END OF TERMS AND CONDITIONS\n'; assert 8000<len(ap)<13000,len(ap)
k=H+'.nuget/packages/microsoft.dotnet.ilcompiler/8.0.31/'; net=open(k+'LICENSE.TXT',encoding='utf-8').read(); third=open(k+'THIRD-PARTY-NOTICES.TXT',encoding='utf-8').read(); line='\n'+'='*70+'\n'
open(S+'THIRD-PARTY.txt','w',encoding='utf-8-sig',newline='\r\n').write(f'''BBQ Port {sys.argv[2]}: software by others that is in the app

Made with FMOD Studio by Firelight Technologies Pty Ltd.
Made with Unity. Unity is a trademark of Unity Technologies.

Under the MIT licence (text below):
- HybridCLR, Copyright (c) 2025 Code Philosophy Technology Ltd., https://github.com/focus-creative-games/hybridclr
- Mono.Cecil, by Jb Evain and contributors, https://github.com/jbevain/cecil
- AssetsTools.NET, by nesrak1, https://github.com/nesrak1/AssetsTools.NET
- AssetRipper.TextureDecoder, Copyright (c) 2022 - 2026 ds5678, https://github.com/AssetRipper/TextureDecoder
- meshoptimizer, Copyright (c) 2016-2025 Arseny Kapoulkine, https://github.com/zeux/meshoptimizer
- classdata.tpk from UABEA, by nesrak1, https://github.com/nesrak1/UABEA
- Path Creator, Copyright (c) 2019 Sebastian Lague, https://github.com/SebLague/Path-Creator
- Newtonsoft.Json, Copyright (c) 2007 James Newton-King
- .NET, Copyright (c) .NET Foundation and Contributors
- simplex noise, by Ashima Arts and Stefan Gustavson

Under the Apache License 2.0 (text below):
- astcenc 5.7.1, by Arm Limited, https://github.com/ARM-software/astc-encoder
'''+line+'MIT licence\n\n'+body+line+ap+line+'.NET\n\n'+net+'\n'+third); print({f:os.path.getsize(S+f) for f in os.listdir(S)})
