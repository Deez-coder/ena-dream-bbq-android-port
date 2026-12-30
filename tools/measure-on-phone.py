# Plays Menu -> new game -> Outworld -> bed door -> Hub -> USBright (door opened by a test line) on the phone with real taps, and measures speed, memory and touch in each level.
# ASK THE OWNER AND THE PHONE SESSIONS FIRST. Usage: python tools/measure-on-phone.py [run]    run = the app is already installed
# Taps go only to our own app and only while it is in front. The app's saves are copied first and put back afterwards. No phone settings are changed.
import subprocess,sys,re,time,os,shutil,tempfile
H=os.path.expanduser('~'); ADB=H+'/Tools/android-sdk/platform-tools/adb.exe'; P='com.enaport.bbq'; D=f'/storage/emulated/0/Android/data/{P}/files'
W=H+'/re/ena/work'; OUT=W+'/levels-phone'; os.makedirs(OUT,exist_ok=True); env=dict(os.environ,MSYS_NO_PATHCONV='1')
def raw(*a,t=60): return subprocess.run([ADB,*a],capture_output=True,text=True,encoding='utf-8',errors='replace',env=env,timeout=t)
S=[l.split()[0] for l in raw('devices').stdout.splitlines()[1:] if l.strip().endswith('device') and not l.startswith('emulator')]
if len(S)!=1: sys.exit(f'need exactly one real phone, found {len(S)}')
def a(*x,t=60): return raw('-s',S[0],*x,t=t)
def sh(c,t=60): return a('shell',c,t=t).stdout
def busy(): return re.search(r'^ *mCallState=[12]',sh('dumpsys telephony.registry'),re.M) is not None
def front(): f=sh('dumpsys window | grep mCurrentFocus'); return P in f
def ready():
    w=sh('dumpsys window | grep -E "mCurrentFocus|isKeyguardShowing"; dumpsys power | grep mWakefulness='); return re.search('launcher|'+re.escape(P),w) and 'isKeyguardShowing=true' not in w and not re.search('Asleep|Dozing',w) and not busy()
if not ready(): print('phone not ready (locked, asleep, in a call, or another app in front)'); sys.exit(2)
class Stop(Exception): pass
def guard():
    if busy() or not front(): raise Stop('our app is not in front any more, or a call came in: stopped')
def tap(x,y,why): guard(); a('shell',f'input tap {x} {y}'); print(f'  tap {why} at {x},{y}')
def swipe(x,y,x2,y2,ms,why): guard(); a('shell',f'input swipe {x} {y} {x2} {y2} {ms}'); print(f'  swipe {why}')
T0=None; tag=0
def log(): return [l.split('ENA play: ',1)[1] for l in a('logcat','-d','-T',T0,'-s','Unity:V').stdout.splitlines() if 'ENA play: ' in l]
def do(lines):
    f=os.path.join(tempfile.gettempdir(),'ena-do.txt'); open(f,'w',newline='\n').write('\n'.join(lines)+'\n')
    for n in range(4):
        r=a('push',f,D+'/play/do.tmp'); q=a('shell',f'chmod 666 {D}/play/do.tmp && mv {D}/play/do.tmp {D}/play/do.txt && echo sent')
        if r.returncode==0 and 'sent' in q.stdout: return
        print('  command not delivered, again:',(r.stdout+r.stderr+q.stdout+q.stderr).strip()[-200:]); time.sleep(1)
    raise Stop('commands do not reach the phone')
def texts():
    global tag
    for n in range(3):
        tag+=1; do([f'texts 0 n{tag}'])
        for _ in range(15):
            time.sleep(.4); m=[l for l in log() if l.startswith(f'texts n{tag}: ')]
            if m: return m[-1]
        guard(); print('  no answer, again; do.txt still there:',sh(f'ls -la {D}/play/do.txt 2>&1').strip()[-160:])
    raise Stop('the app no longer answers')
def find(t,label): m=re.findall(r'\[(?:key-)?[^\]]*? (-?\d+),(-?\d+)(?:: ([^\]]*))?\]',t); return next(((int(x),int(y)) for x,y,s in m if s and re.search(label,s)),None)
def key(t,name): m=re.search(rf'\[key-{name} (\d+),(\d+)\]',t); return m and (int(m[1]),int(m[2]))
def press(label,wait=1.5):
    t=texts(); p=find(t,label)
    if not p: print(f'  no "{label}" in: {t[:700]}'); return False
    tap(*p,label); time.sleep(wait); return True
def loaded(scene,limit):
    e=time.time()+limit
    while time.time()<e:
        if any(l.startswith(f'scene {scene} loaded') for l in log()): return True
        guard(); time.sleep(1)
    return False
def measure(name,sec,act=None):
    n=len(log()); e=time.time()+sec
    while time.time()<e: act() if act else time.sleep(1)
    m=sh('dumpsys meminfo '+P); pick=lambda k:(re.search(k+r'\s+(\d+)',m) or [0,'0'])[1]
    open(f'{OUT}/{name}-memory.txt','w',encoding='utf-8').write(m)
    heat=re.search(r'temperature: (\d+)',sh('dumpsys battery'))
    print(f'== {name}: all {int(pick("TOTAL PSS:"))//1024} MB, graphics {int(pick("Graphics:"))//1024}, native {int(pick("Native Heap:"))//1024}, battery {int(heat[1])/10 if heat else "?"} C')
    for l in log()[n:]:
        if re.search(r' fps, |^main thread',l): print('  '+l[:520])
    pic=f'{OUT}/{name}.png'; guard()
    with open(pic,'wb') as f: f.write(subprocess.run([ADB,'-s',S[0],'exec-out','screencap','-p'],capture_output=True,timeout=30).stdout)
    if act is None:      # what is loaded, after the numbers are taken (listing it costs time in the game)
        do([f'mem 0 {name}']); time.sleep(2.5)
        for l in [l for l in log() if l.startswith(f'mem {name}: ') and ': big' not in l][:9]: print('  '+l[:200])
def shot(n):
    guard()
    with open(f'{OUT}/{n}.png','wb') as f: f.write(subprocess.run([ADB,'-s',S[0],'exec-out','screencap','-p'],capture_output=True,timeout=30).stdout)
saves=OUT+'/saves-before'; had=False
try:
    if sys.argv[1:]!=['run']:
        r=a('install','-r',W+'/../unity/Builds/bbq.apk',t=240); print('install',r.returncode,r.stderr[-200:])
        if r.returncode: raise Stop('not installed')
    a('shell',f'am force-stop {P}'); shutil.rmtree(saves,ignore_errors=True); r=a('pull',D+'/saves',saves); had=r.returncode==0; print('saves copied' if had else 'no saves on the phone yet')
    sh(f'rm -rf {D}/play/aa; rm -f {D}/*.png {D}/play/fingers.txt {D}/play/do.txt; mkdir -p {D}/play {D}/game {D}/aot')
    for x,y in (('play','play'),('game-phone','game'),('aot','aot')):
        r=a('push','--sync',f'{W}/{x}/.',f'{D}/{y}/',t=560); print(x,r.returncode,(r.stdout+r.stderr).strip().splitlines()[-1:])
        if r.returncode: raise Stop('files not sent')
    sh(f'rm -f {D}/play/fingers.txt; touch {D}/play/measure.txt; chmod -R 777 {D}/play {D}/game {D}/aot'); T0=sh('date +%s').strip()+'.000'; t1=time.time()
    if not ready(): raise Stop('phone not ready')
    a('shell',f'am start -n {P}/com.unity3d.player.UnityPlayerActivity'); time.sleep(3)
    if not loaded('Menu',60): raise Stop('Menu did not load')
    print('Menu up',[l for l in log() if 'loaded' in l]); time.sleep(6); w,h=[int(v) for v in re.search(r'(\d+)x(\d+), files',' '.join(log())).groups()]; print('screen',w,h)
    for i in range(12):
        t=texts()
        if find(t,'^Continue$'): break
        if not find(t,'Press any key'): time.sleep(1); continue
        if i%2==0: tap(w//2,int(h*.6),'title, a very short tap')
        else: swipe(w//2,int(h*.6),w//2,int(h*.6),90,'title, a 90 ms tap')
        time.sleep(2.5)
    measure('menu',12)
    if not press('^Continue',2.5): raise Stop('no Continue')
    if not press(r'150%>\+',2): raise Stop('no empty slot')
    press('(?i)^(confirm|yes)$',1)
    if not loaded('Outworld',60): raise Stop('Outworld did not load')
    print('Outworld up'); e=time.time()+110
    while time.time()<e:
        t=texts(); c=find(t,'^Confirm$')
        if 'scene Outworld, walk' in t:
            time.sleep(2)
            if 'scene Outworld, walk' in texts(): break
            continue
        tap(*c,'Confirm') if c else tap(w//2,int(h*.7),'to go on'); time.sleep(1)
    t=texts(); print('  opening over:',t[:160])
    measure('outworld',18)
    j=re.search(r'\[key-(?:stick|move)[^ ]* (\d+),(\d+)\]',t); jx,jy=(int(j[1]),int(j[2])) if j else (int(w*.13),int(h*.73))
    do(['state 0']); time.sleep(1); 
    def walk(): swipe(jx,jy,jx,jy-int(h*.12),2500,'stick forward'); swipe(int(w*.6),h//2,int(w*.75),h//2,600,'look right')
    measure('outworld-moving',18,walk); do(['state 0']); time.sleep(1)
    for l in [l for l in log() if l.startswith('state at')][-2:]: print('  '+l[:420])
    for answer in ('Leave','Open'):
        do(['to 0 Bed_Door 1.6']); time.sleep(2); t=texts(); k=key(t,'interact')
        if not k: raise Stop('no TALK button: '+t[:300])
        tap(*k,'TALK'); time.sleep(1.8)
        if not press('^'+answer+'$',2.5): raise Stop('no '+answer)
        print('  after',answer,':',texts()[:260])
    if not loaded('Hub',60): raise Stop('Hub did not load')
    print('Hub up'); time.sleep(4); measure('hub',18); measure('hub-moving',18,walk)
    k=key(texts(),'pause')
    if k: tap(*k,'MENU'); time.sleep(2); print('  menu:',texts()[:500]); press('^Resume',2); print('  after Resume:',texts()[:160])
    do(['to 0 Door1_Prefab 2.2','open 1 Door1_Prefab']); 
    if not loaded('USBright',60): raise Stop('USBright did not load')
    print('USBright up'); time.sleep(6); measure('usbright',12)
    do(['to 0 NPCs_Southside_East/AmoebaGuy 2.5']); time.sleep(3); k=key(texts(),'interact')
    if k: tap(*k,'TALK'); time.sleep(3); print('  talk:',texts()[:260]); shot('usbright-talk')
    for i in range(12):
        t=texts()
        if 'USBright, walk' in t: break
        tap(w//2,int(h*.7),'to go on'); time.sleep(1.2)
    measure('usbright-outside',14)
    # what the game's extra passes cost, there and back again (a phone's clock steps change over time)
    for n,off in (('all on','-'),('no far sky','custom_skybox'),('no lantern','lantern'),('none','custom,lantern,purge,motion,crt,outline'),('no lantern again','lantern'),('no far sky again','custom_skybox'),('all on again','-')):
        do(['off 0 '+off]); time.sleep(1.5); c=len(log()); time.sleep(11); print('-- '+n); [print('  '+l[:200]+' ... '+l[-140:]) for l in log()[c:] if l.startswith('main thread')]; guard()
        if n in('no far sky','none','all on'): shot('passes-'+n.replace(' ','-'))
    measure('usbright-moving',18,walk)
except (Stop,subprocess.TimeoutExpired) as x: print('STOPPED:',x)
finally:
    if T0:
        L=log(); open(OUT+'/log.txt','w',encoding='utf-8').write('\n'.join(L)); fatal=[l for l in a('logcat','-d','-T',T0,'-s','CRASH:V','AndroidRuntime:E','DEBUG:V','lowmemorykiller:V').stdout.splitlines() if 'Fatal' in l or 'FATAL' in l or P in l]
        for l in sorted({l[:300] for l in L if 'error' in l or 'FAIL' in l}): print('ERR',l)
        print('crash lines:',fatal[:6]); 
    a('shell',f'am force-stop {P}; rm -f {D}/play/measure.txt {D}/play/do.txt {D}/play/do.tmp')
    if T0:
        if had: sh(f'rm -rf {D}/saves.test; mv {D}/saves {D}/saves.test'); r=a('push',saves,D+'/saves'); sh(f'chmod -R 777 {D}/saves'); print('saves put back',r.returncode); r.returncode==0 and sh(f'rm -rf {D}/saves.test')
        else: print('the test save stays (there were none before)')
