# Finds what a level costs on the phone: starts right in it, prints the stopwatch around the game's script methods, each camera, and on/off pairs (EnaPort.Timer).
# ASK THE OWNER AND THE PHONE SESSIONS FIRST. Usage: python tools/profile-on-phone.py [run] <Scene> <thing to stand at> <what,what,...> [jobs] [same] [threads] [touch] [films] [spots=...] [clips=<part of the names>] [tag=<name for its pictures>]
#   same = pictures of a frozen moment with Screens.cs on, off, on; run = the app is already installed; jobs = start twice more, without and with Unity's own drawing threads ("legacy" graphics jobs), to compare them
# Needs work/game-timed (stage ... --silent --phone --time). Saves are copied first and put back; the normal DLLs and start scene are put back at the end.
import os,sys,re
src=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'measure-on-phone.py'),encoding='utf-8').read(); args=sys.argv[1:]; again='run' in args[:1]; args=args[again:]
exec(src.split("saves=OUT+'/saves-before'")[0].replace("/levels-phone'","/profile-phone'"))
args=args[:3]+','.join(args[3:]).split(','); scene,thing,what=args[0],args[1],[x for x in args[2].split(',') if x]; names=open(W+'/game-timed/timed.txt',encoding='utf-8').read().splitlines(); saves=OUT+'/saves-before'; had=False; tag=next((x[4:] for x in args[3:] if x.startswith('tag=')),'')
def start(extra=''):
    global T0
    if not ready(): raise Stop('phone not ready')
    T0=sh('date +%s').strip()+'.000'; a('shell',f'am start -n {P}/com.unity3d.player.UnityPlayerActivity{extra}'); time.sleep(3)
    if not loaded(scene,60): raise Stop(scene+' did not load')
    time.sleep(8); do([f'to 0 {thing} 2.5']); time.sleep(7)
def show(k):
    for l in log():
        if l.startswith('timed: '): last=l
    print(re.search(r'all [\d.]+ ms',last)[0],'for all timed methods')
    for i,ms,c,m in re.findall(r'#(\d+) ([\d.]+) ([\d.]+) ([\d.]+)',last)[:k]: print(f'   {ms} ms {c:>6}x, most {m}  {names[int(i)]}')
def lines(n,pat):
    for l in log()[n:]:
        if re.search(pat,l): print('  '+l[:620])
try:
    if not again:
        r=a('install','-r',W+'/../unity/Builds/bbq.apk',t=240); print('install',r.returncode,r.stderr[-200:])
        if r.returncode: raise Stop('not installed')
    a('shell',f'am force-stop {P}'); shutil.rmtree(saves,ignore_errors=True); had=a('pull',D+'/saves',saves).returncode==0; print('saves copied' if had else 'no saves on the phone yet')
    for x,y in (('game-timed','game'),('aot','aot')):
        r=a('push','--sync',f'{W}/{x}/.',f'{D}/{y}/',t=560)
        if r.returncode: raise Stop('files not sent')
    sh(f'rm -f {D}/play/fingers.txt {D}/play/do.txt; touch {D}/play/measure.txt; echo {scene} > {D}/play/start.txt; chmod -R 777 {D}/play {D}/game {D}/aot')
    start(); n=len(log()); time.sleep(13); lines(n,'^main thread|^cameras: | fps, '); show(45); guard(); shot('profile')
    for w in what:
        n=len(log())
        if '=' in w: do([w.replace('=',' 0 ')]); time.sleep(.6); print('  now',w); continue      # wiggle=1: a setting for the pairs after it
        do(['pair 0 '+w]); e=time.time()+40
        while time.time()<e and not any(l.startswith('pair ') for l in log()[n:]): guard(); time.sleep(1)
        lines(n,'^pair ')
    if 'threads' in args[3:]:      # who works, at what clock, and (trace.txt, read with tools/read-trace.py) who waits for whom
        pid=sh('pidof '+P).strip(); print('clocks: processor',sh('cat /sys/devices/system/cpu/cpufreq/policy*/scaling_cur_freq').split(),'graphics',sh('cat /sys/class/kgsl/kgsl-3d0/clock_mhz; cat /sys/class/kgsl/kgsl-3d0/gpubusy').split())
        t=sh(f'top -H -b -n 2 -d 4 -p {pid} -o TID,%CPU,CMD -s 2 -m 14'); print('  busiest threads (100 = one core):',', '.join(' '.join(l.split()[1:]) for l in t.split('TID')[-1].splitlines()[1:13] if l.strip())); guard()
        open(OUT+f'/trace-{scene}.txt','w',encoding='utf-8').write(f'# pid {pid}\n'+a('shell','atrace -t 2 -b 60000 sched freq',t=60).stdout); guard()
    if 'films' in args[3:]:      # the level's videos: do they run evenly, also at the turn, and one exact picture of each (compare them with those of other data)
        clips={'USBright':[('vt_CodeWater',100),('vt_SealTentInteriorPool_USBright',60)],'Menu':[('vid_Menu_Logo',120)]}[scene]; n=len(log()); do([f'video-watch 0 {clips[0][0]} 14']); time.sleep(15); guard()
        for c,f in clips: do([f'video-shot 0 {c} {f} film-{c}']); time.sleep(4); guard()
        if sh(f'ls {D}/play/vt 2>/dev/null').strip():
            m=len(log()); do(['video-files 0 vt 24']); e=time.time()+90
            while time.time()<e and not any('video-files: done' in l for l in log()[m:]): guard(); time.sleep(2)
            shutil.rmtree(OUT+'/vt',ignore_errors=True); a('pull',D+'/play/vt',OUT)
        lines(n,'^video')
        for c,f in clips: r=a('pull',f'{D}/film-{c}.png',OUT+f'/film-{c}{tag}.png'); print('  picture of',c,r.returncode); sh(f'rm -f {D}/film-{c}.png')
    part=next((x[6:] for x in args[3:] if x.startswith('clips=')),None)
    if part:      # every video of the level with this in its name: how fast it runs and picture 60 of each, into clips<tag>
        n=len(log()); do([f'video-clips 0 {part} 60']); e=time.time()+300
        while time.time()<e and not any('video-clips: done' in l for l in log()[n:]): guard(); time.sleep(3)
        lines(n,'^video-clip'); dst=OUT+'/clips'+tag; shutil.rmtree(dst,ignore_errors=True); print('  pictures',a('pull',D+'/clips',dst,t=240).returncode); sh(f'rm -f {D}/clips/*.png')
    spots=next((x[6:] for x in args[3:] if x.startswith('spots=')),None)
    if spots:      # spots=<thing>+<thing>: stands at each for a while: speed, memory, a picture; "!" before a name also talks to it, "@" opens that door past its story condition and waits 26 s
        for i,q in enumerate(spots.split('+')):
            c,q=(q[0],q[1:]) if q[0] in '!@' else ('',q); guard(); do([f'to 0 {q} 2']+([f'open 1.5 {q}'] if c=='@' else [])); n=len(log()); time.sleep(26 if c=='@' else 13)
            print('== at',q); lines(n,' fps, |^main thread|^scene |^test:'); m=sh('dumpsys meminfo '+P); r=re.search(r'TOTAL PSS:\s+(\d+)',m); print('  memory',int(r[1])//1024 if r else '?','MB'); guard(); shot(f'{scene}-spot{i}')
    if 'touch' in args[3:]:      # a real finger on the stick for 3 s: does Android draw anything of its own over the game? (0 = no)
        sh(f'dumpsys gfxinfo {P} reset'); guard(); n=len(log()); sh('input swipe 420 760 520 700 3000'); g=sh('dumpsys gfxinfo '+P); print('  a finger for 3 s: Android drew',re.findall(r'Total frames rendered: (\d+)',g) or 'no','frames of its own; process known to gfxinfo:','** Graphics info for pid' in g)
    if 'same' in args[3:]:      # Screens.cs on, off, on in a frozen moment: same picture?
        do(['freeze 0 1']); time.sleep(1)
        for k,v in enumerate((1,0,1)): do([f'screens 0 {v}']); time.sleep(1.5); guard(); shot(f'{scene}-same{k}')
        do(['screens 0 1','freeze 0.1 0']); time.sleep(1)
    if 'jobs' in args[3:]:
        for name,extra in (('off',''),('legacy'," -e unity '-force-gfx-jobs legacy'"),('off again',''),('legacy again'," -e unity '-force-gfx-jobs legacy'")):
            a('shell',f'am force-stop {P}'); time.sleep(1); start(extra); n=len(log()); time.sleep(13); print('== graphics jobs',name); lines(n,'^main thread|^cameras: | fps, '); m=sh('dumpsys meminfo '+P); print('  memory',int(re.search(r'TOTAL PSS:\s+(\d+)',m)[1])//1024,'MB'); guard()
except (Stop,subprocess.TimeoutExpired) as x: print('STOPPED:',x)
finally:
    if T0: L=log(); open(OUT+'/log.txt','w',encoding='utf-8').write('\n'.join(L)); [print('ERR',l) for l in sorted({l[:220] for l in L if 'FAIL' in l or 'error' in l})[:12]]
    a('shell',f'am force-stop {P}; rm -f {D}/play/measure.txt {D}/play/do.txt {D}/play/do.tmp; echo Menu > {D}/play/start.txt; rm -f {D}/game/timed.txt'); r=a('push','--sync',f'{W}/game-phone/.',f'{D}/game/',t=560); print('normal DLLs back',r.returncode)
    if T0 and had: sh(f'rm -rf {D}/saves.test; mv {D}/saves {D}/saves.test'); r=a('push',saves,D+'/saves'); sh(f'chmod -R 777 {D}/saves'); print('saves put back',r.returncode); r.returncode==0 and sh(f'rm -rf {D}/saves.test')
