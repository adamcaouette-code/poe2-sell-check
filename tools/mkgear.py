# How high each scored stat can go at each item level, and how much defence each armour base can reach (Path of Building data).
# Run as: mkgear.py <path to PoE2SellCheck.exe>. Needs Feed.exe (mcs tools/Feed.cs) in the current folder, which runs the app's own scoring over every mod, so both always agree.
import re,itertools,subprocess,collections,glob,sys,tempfile,os
tmp=tempfile.mkdtemp(); fin,fout=os.path.join(tmp,'in.tsv'),os.path.join(tmp,'out.tsv')
from tiers import *
C={'Quiver':'Quivers','Amulet':'Amulets','Ring':'Rings','Belt':'Belts','Boots':'Boots','Gloves':'Gloves','Helmet':'Helmets','Body Armour':'Body Armours','Focus':'Foci','Wand':'Wands','Sceptre':'Sceptres','Bow':'Bows','Crossbow':'Crossbows','Spear':'Spears','Two Hand Mace':'Two Hand Maces','One Hand Mace':'One Hand Maces','Two Hand Sword':'Two Hand Swords','One Hand Sword':'One Hand Swords','Two Hand Axe':'Two Hand Axes','One Hand Axe':'One Hand Axes','Dagger':'Daggers','Claw':'Claws','Flail':'Flails','Talisman':'Talismans','Shield':'Shields','Trap':'Traps'}
sets={v:bases[k] for k,v in C.items()}; sets['Staves']=[t for t in bases['Staff'] if 'warstaff' not in t]; sets['Quarterstaves']=[t for t in bases['Staff'] if 'warstaff' in t]
hi=lambda x:re.sub(r'\((-?[\d.]+)-(-?[\d.]+)\)',r'\2',x); rows=[]
for cls,bs in sets.items():
    for m in mods:
        if any(can(m,t) for t in bs): rows.append((cls,m,'|'.join(hi(x) for x in m['txt'])))
open(fin,'w').write('\n'.join('%d\t%s\t%s'%(i,r[0],r[2]) for i,r in enumerate(rows)))
subprocess.run((['mono'] if os.name!='nt' else [])+['Feed.exe',sys.argv[1],fin,fout],check=True)
F=collections.defaultdict(list)
for l in open(fout,encoding='utf-8-sig'):
    i,d=l.rstrip('\r\n').split('\t'); cls,m,_=rows[int(i)]
    for kv in filter(None,d.split(';')): k,v=kv.split('='); F[(cls,k)].append((m['lvl'],m['type'][0],m['group'],float(v)))
def best(L,l,k=''):
    if k=='lvl': return max([v for lv,t,gr,v in L if lv<=l] or [0]) # skill types don't add up
    s=0
    for ty in 'PS':
        g=collections.defaultdict(float)
        for lv,t,gr,v in L:
            if t==ty and lv<=l: g[gr]=max(g[gr],v)
        s+=sum(sorted(g.values())[-3:])
    return s
out=[]; show={}
for (cls,k),L in sorted(F.items()):
    last=-1
    for l in sorted({x[0] for x in L}):
        b=best(L,l,k)
        if b!=last: out.append('S\t%s\t%s\t%d\t%g'%(cls,k,l,b)); last=b
    show[(cls,k)]=(best(L,60),best(L,67),best(L,75),best(L,82))
MX={'Body Armours':(2948,2749,898),'Helmets':(1728,1588,528),'Boots':(1128,1034,343),'Gloves':(1095,1005,331),'Shields':(1363,1141,207),'Foci':(1363,1141,526)}
def eff(m):
    f=[0,0,0]; p=[0,0,0]
    for t in m['txt']:
        t=hi(t); a=re.match(r'^\+([\d.]+) to (Armour|Evasion Rating|maximum Energy Shield)$',t)
        if a: f[['Armour','Evasion Rating','maximum Energy Shield'].index(a[2])]=float(a[1])
        a=re.match(r'^([\d.]+)% increased (Armour|Evasion|Energy Shield)( Rating)?(, Evasion and Energy Shield| and Evasion| and Energy Shield)?$',t)
        if a:
            for j,w in enumerate(('Armour','Evasion','Energy Shield')):
                if w in t: p[j]=float(a[1])/100
    return (f,p) if any(f+p) else None
D=[(m,)+eff(m) for m in mods if m['type']=='Prefix' and eff(m)]; A={}
for f in glob.glob(R+'Bases/*.lua'):
    for b in re.split(r'\nitemBases\[',open(f,encoding='utf-8').read())[1:]:
        a=re.search(r'armour = \{([^}]*)\}',b); t=re.search(r'type = "([^"]+)"',b); g=re.search(r'tags = \{([^}]*)\}',b)
        if a and t and g and C.get(t[1]) in MX and 'hidden = true' not in b:
            v=dict(re.findall(r'(\w+) = ([\d.]+)',a[1])); d=[float(v.get(k,0)) for k in('Armour','Evasion','EnergyShield')]
            if sum(d)>0: A[re.search(r'name = "([^"]+)"',b)[1]]=(C[t[1]],d,frozenset(re.findall(r'(\w+) = true',g[1])))
cache={}
def cap(cls,d,tags,l):
    k=(tags,)
    if k not in cache: cache[k]=[x for x in D if can(x[0],tags)]
    g={}
    for m,f,p in cache[k]:
        if m['lvl']<=l and (m['group'] not in g or m['lvl']>g[m['group']][0]): g[m['group']]=(m['lvl'],f,p)
    b=0; mx=MX[cls]
    for c in itertools.combinations(list(g.values())+[(0,[0]*3,[0]*3)]*3,3):
        b=max(b,sum((d[j]+sum(x[1][j] for x in c)*(d[j]>0))*(1+sum(x[2][j] for x in c))*1.2/mx[j] for j in range(3))*100)
    return b
top=collections.defaultdict(float); caps={}; kinds={}; lv=[1,16,25,33,40,46,51,55,60,65,68,72,75,78,80]
for n,(cls,d,tags) in A.items():
    caps[n]=[cap(cls,d,tags,l) for l in lv]
    ty=(cls,tuple(x>0 for x in d)); kinds[n]=ty
    if 'Runeforged' not in n: top[ty]=max(top[ty],caps[n][-1])
for n in sorted(A):
    c=caps.get(n.replace('Runeforged ',''),caps[n]); out.append('D\t%s\t%s'%(n,'\t'.join('%d:%.3g'%(l,min(1,x/(top[kinds.get(n.replace('Runeforged ',''),kinds[n])] or x))) for l,x in zip(lv,c))))
open('gear.txt','w').write('\n'.join(out)); print(len(out),{k:round(v) for k,v in top.items()})
