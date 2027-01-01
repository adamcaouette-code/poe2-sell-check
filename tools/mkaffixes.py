# Which prefixes and suffixes can roll on which base, for the "a roll would beat your gear" line (Path of Building data).
# Run as: mkaffixes.py, inside data/. Writes affixes.txt:
#   B <base> <tags>                      a base and its tags that matter to some mod
#   M <P|S> <group> <ilvl> <tag=0|1,...> <text>|<text>   a mod; the first of its tags the base has says whether it can roll
from tiers import *
used={k for m in mods if any(m['wv']) for k in m['wk']}
with open('affixes.txt','w',encoding='utf-8',newline='\n') as f:
    seen=set()
    for cls in sorted(bases):
        for (level,name,_),tags in zip(props[cls],bases[cls]):
            if name in seen: continue
            seen.add(name); f.write('B\t%s\t%s\n'%(name,','.join(sorted(tags&used))))
    for m in mods:
        if not any(m['wv']): continue
        f.write('M\t%s\t%s\t%d\t%s\t%s\n'%(m['type'][0],m['group'],m['lvl'],','.join('%s=%d'%(k,v>0) for k,v in zip(m['wk'],m['wv'])),'|'.join(m['txt'])))
