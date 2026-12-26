import os,re,json,collections
R=os.path.join(os.environ['POB_DIR'],'src/Data/') # your copy of Path of Building PoE2
bases=collections.defaultdict(list); props=collections.defaultdict(list)
import glob
for f in glob.glob(R+'Bases/*.lua'):
    s=open(f,encoding='utf-8').read()
    for b in re.split(r'\nitemBases\[',s)[1:]:
        t=re.search(r'type = "([^"]+)"',b); st=re.search(r'subType = "([^"]+)"',b); g=re.search(r'tags = \{([^}]*)\}',b)
        if not t or not g or 'hidden = true' in b: continue
        tags=re.findall(r'(\w+) = true',g.group(1)); k=t.group(1)
        lv=re.search(r'level = (\d+)',b); bases[k].append(set(tags)); props[k].append((int(lv.group(1)) if lv else 0, re.search(r'name = "([^"]+)"',b).group(1), re.sub(r'\s+',' ',(re.search(r'(armour|weapon) = \{([^}]*)\}',b) or [0,'',''])[2])))
mods=[]
for l in open(R+'ModItem.lua',encoding='utf-8'):
    m=re.match(r'\t\["(\w+)"\] = \{ type = "(\w+)", affix = "([^"]*)", (.*?), statOrder',l)
    if not m: continue
    txt=re.findall(r'"([^"]*)"',m.group(4)); wk=re.findall(r'"(\w+)"',re.search(r'weightKey = \{([^}]*)\}',l).group(1)); wv=[float(x) for x in re.findall(r'[\d.]+',re.search(r'weightVal = \{([^}]*)\}',l).group(1))]
    mods.append(dict(id=m.group(1),type=m.group(2),affix=m.group(3),txt=txt,wk=wk,wv=wv,lvl=int(re.search(r'level = (\d+)',l).group(1)),group=(re.search(r'group = "([^"]*)"',l) or [0,''])[1]))
def can(m,tags):
    for k,v in zip(m['wk'],m['wv']):
        if k in tags: return v>0
    return False
def fam(cls):
    out=collections.defaultdict(list)
    for m in mods:
        if any(can(m,t) for t in bases[cls]):
            out[(m['type'],m['group'],' / '.join(re.sub(r'\(?-?[\d.]+(-[\d.]+)?\)?','#',x) for x in m['txt']))].append((m['lvl'],' / '.join(','.join(re.findall(r'\(?[\d.]+(?:-[\d.]+)?\)?',x)) for x in m['txt'])))
    return {k:sorted(v,reverse=True) for k,v in out.items()}
if __name__=='__main__':
    import sys
    print(len(mods),{k:len(v) for k,v in bases.items()})
    for c in sys.argv[1:]:
        print('=====',c)
        for k,v in sorted(fam(c).items()): print(k[0][0],k[2][:95],'|',len(v),'|','  '.join(x[1] for x in v[:4]))
