# Reads "atrace sched" text: for the busiest threads of our app, time running, ready but without a core, and asleep, per second, and who woke them. Usage: python tools/read-trace.py <trace.txt>
import re,sys,collections as C
L=open(sys.argv[1],encoding='utf-8',errors='replace').read().splitlines(); pid=re.search(r'# pid (\d+)',L[0])[1]; T=C.defaultdict(lambda:C.Counter()); name={}; state={}; woke=C.defaultdict(C.Counter); first=last=None; tg={}; naps=C.defaultdict(C.Counter); wk={}
for l in L:
    m=re.match(r'\s*(.+?)-(\d+)\s+\(\s*(\d+|-+)\)\s+\[(\d+)\]\s+\S+\s+([\d.]+): (\w+): (.*)',l)
    if not m: continue
    who,tid,g,cpu,t,ev,rest=m.groups(); t=float(t); first=first or t; last=t; tg[tid]=g; name.setdefault(tid,who)
    def go(x,s):
        if x in state: o,t0=state[x]; T[x][o]+=t-t0; (o=='sleep' and s!='sleep') and naps[x].update({wk.get(x,'?'):t-t0})
        state[x]=(s,t)
    if ev=='sched_switch':
        q=re.search(r'prev_comm=(.*) prev_pid=(\d+) prev_prio=\d+ prev_state=(\S+) ==> next_comm=(.*) next_pid=(\d+)',rest)
        if q: name[q[2]]=q[1]; name[q[5]]=q[4]; go(q[2],'ready' if q[3].startswith('R') else 'sleep'); go(q[5],'run')
    elif ev in('sched_waking','sched_wakeup'):
        q=re.search(r'comm=(.*) pid=(\d+)',rest)
        if q and ev=='sched_waking': wk[q[2]]=name.get(tid,who); woke[q[2]][name.get(tid,who)]+=1
        if q and ev=='sched_wakeup' and state.get(q[2],('',))[0]=='sleep': go(q[2],'ready')
S=last-first; ours=[x for x in T if tg.get(x)==pid]; print(f'{S:.2f} s recorded, {len(ours)} threads of the app')
for x in sorted(ours,key=lambda x:-T[x]['run'])[:9]:
    c=T[x]; print(f"{name[x]:<16} runs {c['run']/S*100:5.1f}%  waits for a core {c['ready']/S*100:4.1f}%  sleeps {c['sleep']/S*100:5.1f}%; sleeps ended by: "+', '.join(f"{n} {v/S*100:.0f}% ({woke[x][n]/S:.0f}/s)" for n,v in naps[x].most_common(4)))
