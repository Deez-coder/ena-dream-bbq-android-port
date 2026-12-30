#!/usr/bin/env bash
# Does Screens.cs change the picture? Freezes time and takes the same picture with it off, on, and off again. Usage: tools/compare-screens.sh <folder> <Scene> [<seconds to freeze at> <lines before it, ; between>]
cd "$(dirname "$0")/.." || exit 1; P=~/re/ena/work/$1; at=${3:-4}; t() { awk "BEGIN{print $at+$1}"; }
{ [ -n "$4" ] && printf '%s\n' "$4" | tr ';' '\n'; echo "freeze $at 1"; echo "screens $(t .1) 0"; echo "shot $(t .8) c0"; echo "screens $(t .9) 1"; echo "shot $(t 1.6) c1"; echo "passes $(t 1.8)"; echo "screens $(t 2.2) 0"; echo "shot $(t 2.9) c2"; } > $P/fingers.txt
rm -f $P/c[012].png; N=3000 C=1200 T=$(t 13 | cut -d. -f1) bash tools/play-pc.sh $1 $2 | grep -E "${SHOW:-FAIL|show:|state}" | cut -c1-900; rm -f $P/fingers.txt
python - "$(cygpath -m $P)" "$2" <<'PY'
import sys,numpy as np; from PIL import Image
a=[np.asarray(Image.open(f'{sys.argv[1]}/c{i}.png').convert('RGB')).astype(int) for i in (0,1,2)]; d=lambda x,y:abs(x-y).max(2)
u,v=d(a[0],a[1]),d(a[0],a[2]); print(f'{sys.argv[2]}: on against off: mean {u.mean():.4f}, most {u.max()}, pixels off by more than 4: {(u>4).sum()};  off against off: mean {v.mean():.4f}, most {v.max()}, {(v>4).sum()}')
import os; s=Image.new('RGB',(1560,360)); s.paste(Image.open(f'{sys.argv[1]}/c1.png').convert('RGB').resize((780,360)),(0,0)); s.paste(Image.fromarray(np.minimum(u*16,255).astype('uint8')).convert('RGB').resize((780,360)),(780,0)); s.save(os.path.expanduser('~/re/ena/notes/cmp-'+(os.environ.get('NAME') or sys.argv[2])+'.png'))
PY
