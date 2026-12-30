#!/usr/bin/env bash
# Compares a level's materials one by one, each alone, ours (work/<pack>-ours, packed with --pc --view) against the game's (work/<pack>-pc, --windows --view).
# Usage: tools/compare-materials.sh <n> [pack, vh = Hub] [Scene]     reads material names from ~/re/ena/work/part-0<n>, at most about 35 (the viewer stops after 100 s); prints views that differ
P=${2:-vh}; S=${3:-Hub}; cd ~/re/ena/work; for k in pc ours; do ( tr -d '\r' < part-0$1 > $P-$k/near.txt; touch $P-$k/alone.txt; bash ~/Documents/BBQ/tools/view-pc.sh $P-$k $S > ../notes/p$1-$k.run; mkdir -p p$1-$k; rm -f p$1-$k/*; mv $P-$k/view*.png p$1-$k/ ) & done; wait
python ~/Documents/BBQ/tools/compare-views.py p$1-pc p$1-ours ../notes/cmp$1.png 0.05 | grep -oE '[0-9]+: [0-9.]+ max [0-9]+' | awk '$2>0.05{split($1,a,":"); print a[1],$2}' | while read i d; do e=$((i/2*2)); echo "$i $d $(grep -oE "near $e: .*" ../notes/p$1-pc.run | cut -c1-130)"; done; grep -c 'near' ../notes/p$1-pc.run
