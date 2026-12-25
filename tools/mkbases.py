# Base items and their level requirement, from Path of Building's data. Used to tell endgame bases from low-level ones.
from tiers import *
seen={}
for t,v in props.items():
    if t in('Prospero\'s Coin','Transcendent Limb','Fishing Rod','Charm','Flask'): continue
    for lvl,name,_ in v:
        k='Quarterstaff' if name.endswith('Quarterstaff') else t
        seen[name]=(max(lvl,seen.get(name,(0,))[0]),k)
open('bases.txt','w',encoding='utf-8').write('\n'.join(f'{n}\t{l}\t{t}' for n,(l,t) in sorted(seen.items())))
print(len(seen))
