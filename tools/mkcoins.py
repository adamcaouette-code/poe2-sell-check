# Coin mods (range across both tiers) and trade IDs the wording match missed, joined through the game's own stat hashes. Run after mkstats.py.
import os,re,json
E={}
for l in open(os.path.join(os.environ['EE2_DIR'],'renderer/public/data/en/stats.ndjson'),encoding='utf-8'):
    top=json.loads(l)
    for d in top.get('stats',[top]):
        t=d.get('trade') or {}
        if t.get('option'): continue
        for i in (t.get('ids') or {}).get('explicit') or []: E[i]=d['ref']
SAN={}
for l in open(os.path.join(os.environ['EE2_DIR'],'renderer/public/data/en/stats.ndjson'),encoding='utf-8'):
    top=json.loads(l)
    for d in top.get('stats',[top]):
        t=d.get('trade') or {}
        for i in (t.get('ids') or {}).get('sanctum') or []:
            if not t.get('option'):
                for m in d['matchers']:
                    if not m.get('negate') and 'value' not in m and '\n' not in m['string']: SAN[re.sub(r'\+?#','#',m['string']).strip().lower()]=i
stats=[l.rstrip('\n') for l in open('stats.txt',encoding='utf-8')]; have={l.split('\t')[0] for l in stats}
R=r'-?[\d.]+'
def key(t): t=re.sub(r'(\d)?[+]?\((%s)-(%s)\)'%(R,R),'#',t); return re.sub(r'[+]?\d+(?:\.\d+)?','#',t).strip().lower()
coins={}; add={}
for f in('ModAssassinCoin','ModJewel','ModCharm','ModFlask'):
    for l in open(os.path.join(os.environ['POB_DIR'],'src/Data/%s.lua'%f),encoding='utf-8'):
        m=re.match(r'\t\["([^"]+)"\] = \{ type = "(\w+)", affix = "([^"]*)", (.*?), statOrder.*tradeHashes = \{(.*)\}',l)
        if not m: continue
        for h,b in re.findall(r'\[(\d+)\] = \{([^}]*)\}',m[5]):
            for t in re.findall(r'"([^"]*)"',b):
                k=key(t.split('\\n')[0].split('\n')[0]); i='explicit.stat_'+h
                if k and k not in have and i in E: add[k]=i
        if f=='ModAssassinCoin':
            for t in re.findall(r'"([^"]*)"',m[4]):
                g=re.findall(r'\((%s)-(%s)\)'%(R,R),t); n=len(re.findall(r'#',key(t)))
                if len(g)!=1: continue
                a,b=map(float,g[0]); c=coins.setdefault((m[2][0],key(t)),[a,b]); c[0]=min(c[0],a); c[1]=max(c[1],b)
add.update({k:i for k,i in SAN.items() if k not in have and k not in add}) # relic mods
open('stats.txt','w',encoding='utf-8').write('\n'.join(sorted(stats+[k+'\t'+v for k,v in add.items()])))
open('coins.txt','w',encoding='utf-8').write('\n'.join('%s\t%s\t%g\t%g'%(p,k,a,b) for (p,k),(a,b) in sorted(coins.items())))
print('trade ids added',len(add),'coin ranges',len(coins)); [print(' ',k,v) for k,v in list(add.items())[:50]]
