# For every weapon base: its own damage and speed, plus the best damage mods it can roll at each item level (Path of Building data).
import re,itertools
from tiers import *
import glob
W={}
for f in glob.glob(R+'Bases/*.lua'):
    for b in re.split(r'\nitemBases\[',open(f,encoding='utf-8').read())[1:]:
        w=re.search(r'weapon = \{([^}]*)\}',b); g=re.search(r'tags = \{([^}]*)\}',b); t=re.search(r'type = "([^"]+)"',b)
        if not w or 'hidden = true' in b: continue
        v=dict((k,float(x)) for k,x in re.findall(r'(\w+) = ([\d.]+)',w[1])); 
        if 'AttackRateBase' not in v: continue
        ph=(v.get('PhysicalMin',0)+v.get('PhysicalMax',0))/2; el=sum(v.get(e+a,0) for e in('Fire','Cold','Lightning','Chaos') for a in('Min','Max'))/2
        if ph+el<=0: continue
        tags=frozenset(re.findall(r'(\w+) = true',g[1])); ty=t[1]+('/war' if 'warstaff' in tags else '')
        W[re.search(r'name = "([^"]+)"',b)[1]]=(ph,el,v['AttackRateBase'],tags,ty)
def rng(x): return [max(map(float,g)) if g[1] else float(g[0]) for g in re.findall(r'(\d+(?:\.\d+)?)(?:-(\d+(?:\.\d+)?))?(?=\))|(?<![\d.(-])(\d+(?:\.\d+)?)(?![\d.)-])',x)] if 0 else [max(float(a),float(b or a)) for a,b in re.findall(r'(\d+(?:\.\d+)?)(?:-(\d+(?:\.\d+)?))?',x)]
def kind(m):
    t=m['txt']; a=t[0]
    if len(t)==1:
        for e in('Physical','Fire','Cold','Lightning'):
            if re.match(r'Adds .* %s Damage$'%e,a): return e,sum(rng(a)[:2])/2
        if re.search(r'% increased Physical Damage$',a): return 'pct',rng(a)[0]/100
        if re.search(r'% increased Attack Speed$',a): return 'as',rng(a)[0]/100
    elif re.search(r'% increased Physical Damage$',a) and 'Accuracy' in t[1]: return 'hyb',rng(a)[0]/100
K=['Physical','pct','hyb','Fire','Cold','Lightning','as']; sig={}; table={}
def tab(tags):
    use=[(m['lvl'],)+kind(m) for m in mods if kind(m) and can(m,tags)]
    lv=sorted({u[0] for u in use}); out=[]
    for l in lv:
        d={k:max([u[2] for u in use if u[1]==k and u[0]<=l] or [0]) for k in K}; out.append((l,[d[k] for k in K]))
    return out
def cap(b,row):
    ph,el,r=b[:3]; best=0
    for c in itertools.combinations(range(6),3):
        v=[row[i] if i in c else 0 for i in range(6)]; best=max(best,((ph+v[0])*(1+v[1]+v[2])*1.2+el+v[3]+v[4]+v[5])*r*(1+row[6]))
    return best
rows=[]; top={}
for n,b in W.items():
    t=tab(b[3]) if b[3] not in table else table[b[3]]; table[b[3]]=t; key=repr(t); sig.setdefault(key,len(sig))
    if t and 'Runeforged' not in n: top[b[4]]=max(top.get(b[4],0),cap(b,t[-1][1]))
for n,b in sorted(W.items()):
    t=table[b[3]]
    if t: rows.append('%s\t%g\t%g\t%g\t%d\t%d'%(n,b[0],b[1],b[2],sig[repr(t)],top[b[4]]))
done=set()
for tags,t in table.items():
    s=sig[repr(t)]
    if s in done: continue
    done.add(s)
    for l,r in t: rows.append('@%d\t%d\t%s'%(s,l,'\t'.join('%g'%x for x in r)))
open('weapons.txt','w').write('\n'.join(rows)); print(len(W),'bases',len(done),'tables',{k:round(v) for k,v in top.items()})
for n in('Dread Longsword','Striking Spear','Clockwork Trap','Double Limb Bow','Hexed Blade','Seaglass Spear'):
    b=W[n]; print(n,b[:3],[(l,round(cap(b,[r for q,r in table[b[3]] if q<=l][-1]))) for l in(40,55,67,75,82)],'lvl82 row',table[b[3]][-1])
