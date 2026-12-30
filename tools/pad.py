#!/usr/bin/env python3
"""Writes a script for Android's `uinput` shell command: a made-up Xbox pad that presses buttons. Lets a phone test controller support without a controller.
Usage: pad.py <out file> <step> ...      steps: wait:<ms>  <button>[:<ms held>]  <stick or trigger>:<x>,<y>:<ms>  (ls, rs, dpad: -1 to 1; lt, rt: 0 to 1)
Run:   adb push <out file> /data/local/tmp/pad.json && adb shell uinput /data/local/tmp/pad.json      The pad is unplugged when the command ends.
GPL-3.0-or-later."""
import json, sys

KEYS = dict(a=304, b=305, x=307, y=308, lb=310, rb=311, back=314, start=315, l3=317, r3=318)
AXES = dict(ls=(0, 1), rs=(3, 4), dpad=(16, 17), lt=(2,), rt=(5,))
SYN = [0, 0, 0]

def rng(a):
    if a in (16, 17): return dict(minimum=-1, maximum=1, fuzz=0, flat=0, resolution=0)
    if a in (2, 5): return dict(minimum=0, maximum=1023, fuzz=0, flat=0, resolution=0)
    return dict(minimum=-32768, maximum=32767, fuzz=16, flat=128, resolution=0)

def scale(a, v): return int(v) if a in (16, 17) else int(v * (1023 if a in (2, 5) else 32767))

def main(out, steps):
    lines = [dict(id=1, command="register", name="Microsoft X-Box One pad", vid=0x045e, pid=0x02ea, bus="usb",
                  configuration=[dict(type=100, data=[1, 3]), dict(type=101, data=sorted(KEYS.values())), dict(type=103, data=sorted(a for t in AXES.values() for a in t))],
                  abs_info=[dict(code=a, info=dict(value=0, **rng(a))) for a in sorted(a for t in AXES.values() for a in t)])]
    wait = lambda ms: lines.append(dict(id=1, command="delay", duration=int(ms)))
    send = lambda ev: lines.append(dict(id=1, command="inject", events=ev + SYN))
    wait(2000)
    for s in steps:
        w = s.split(":")
        if w[0] == "wait": wait(w[1]); continue
        if w[0] in KEYS:
            send([1, KEYS[w[0]], 1]); wait(w[1] if len(w) > 1 else 120); send([1, KEYS[w[0]], 0]); wait(200); continue
        axes, to = AXES[w[0]], [float(v) for v in w[1].split(",")]
        if len(axes) != len(to): sys.exit("wrong number of values: " + s)
        send([v for a, t in zip(axes, to) for v in (3, a, scale(a, t))]); wait(w[2]); send([v for a in axes for v in (3, a, 0)]); wait(200)
    with open(out, "w", newline="\n") as f: f.writelines(json.dumps(l) + "\n" for l in lines)

if __name__ == "__main__":
    if len(sys.argv) < 3: sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2:])
