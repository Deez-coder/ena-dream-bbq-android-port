# Stands in for the phone app: runs the converter and answers its "read" requests, so that the PC tests what the phone does. STOP=<bundles> kills the converter after so many. "gone" files are only refused from then on (also in the next run: <list>.gone), never deleted. From an earlier port by the author. usage: serve.py <game>_Data <list file> <program> <arguments...>
import os, struct, subprocess, sys, time
root, listing, cmd = sys.argv[1], sys.argv[2], sys.argv[3:]
names = [os.path.relpath(os.path.join(d, f), root).replace(os.sep, '/') for d, _, fs in os.walk(root) for f in fs]; names = [n for n in names if not n.startswith('Managed/')]
hide = set(os.environ.get('MISSING', '').lower().split(',')); names = [n for n in names if n.lower() not in hide]; cut = set(os.environ.get('CUT', '').lower().split(','))      # an incomplete copy: files that aren't there, files of half the size
gone = set(open(listing + '.gone').read().split('\n')[:-1]) if os.path.exists(listing + '.gone') else set()
with open(listing, 'w', encoding='utf8', newline='\n') as f: f.writelines(f'{os.path.getsize(os.path.join(root, n)) // (2 if n.lower() in cut else 1)} {n}\n' for n in names if n.lower() not in gone)
real = {n.lower(): os.path.join(root, n) for n in names}; opened = {}; t0 = time.time(); shown = 0
out = os.environ.get('OUT'); stop = int(os.environ.get('STOP', 0)); made = 0; size = {n.lower(): os.path.getsize(real[n.lower()]) for n in names}
peak = left = 0; looked = 0
def space():
    global peak, left
    if out: used = sum(e.stat().st_size for d, _, fs in os.walk(out) for e in os.scandir(d) if e.is_file()); left = sum(size.values()) - sum(size[g] for g in gone); peak = max(peak, used + left)
p = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
for line in p.stdout:
    if line.startswith(b'read '):
        _, at, n, name = line.decode('utf8').rstrip('\r\n').split(' ', 3)
        if name.lower() in gone: print('ASKED FOR A DELETED FILE: ' + name, flush=True); p.stdin.write(struct.pack('<i', -1)); p.stdin.flush(); continue
        if out and time.time() - looked > .5: looked = time.time(); space()
        f = opened.get(name.lower()) or opened.setdefault(name.lower(), open(real[name.lower()], 'rb')); f.seek(int(at)); d = f.read(int(n)); p.stdin.write(struct.pack('<i', len(d)) + d); p.stdin.flush()
    elif line.startswith(b'gone '):
        g = line.decode('utf8').strip()[5:].lower(); space(); gone.add(g); open(listing + '.gone', 'a', newline='\n').write(g + '\n')
    elif line.startswith(b'progress '):
        if time.time() - shown > 20: shown = time.time(); print(f'{shown - t0:.0f} s: {line.decode().strip()}', flush=True)
    else:
        made += b' objects, ' in line
        if stop and made >= stop: p.kill(); print('STOPPED on purpose', flush=True); break
        print(f'{time.time() - t0:.0f} s: {line.decode("utf8", "replace").rstrip()}', flush=True)
if out: print(f'most storage at once {peak / 2**30:.1f} GB (originals alone {sum(size.values()) / 2**30:.1f}), originals left {left / 2**30:.1f}, converted {sum(os.path.getsize(os.path.join(out, f)) for f in os.listdir(out) if os.path.isfile(os.path.join(out, f))) / 2**30:.1f}')
print(f'exit {p.wait()} after {time.time() - t0:.0f} s'); sys.exit(p.returncode)
