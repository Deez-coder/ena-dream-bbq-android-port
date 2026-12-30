# Prints fingers.txt for: opening of Outworld by taps, bed door "Leave", then "Open" into the Hub.
# Use: python tools/test-opening.py > ~/re/ena/work/<pack>/fingers.txt; N=2000 T=62 tools/play-pc.sh <pack> Outworld   (pack of level1,level2,level3; 1560x720)
t=4; n=0
while t<31:
    n+=1
    print(f'tap {t:.2f} Confirm' if n%3==0 else f'drag {t:.2f} {t+.09:.2f} 1 0.5 0.3 0.5 0.3'); t+=.8
print('''to 33 Bed_Door 1.6
press 34 34.2 1 interact
shot 35.4 a1
state 35.5
drag 35.6 35.7 1 0.564 0.411 0.564 0.411
tap 35.7 Leave
shot 37.4 a2
state 37.5
to 38 Bed_Door 1.6
press 39 39.2 1 interact
state 40.5
drag 40.6 40.7 1 0.436 0.411 0.436 0.411
tap 40.7 Open
shot 41.2 a3
state 52
shot 52 a4''')
