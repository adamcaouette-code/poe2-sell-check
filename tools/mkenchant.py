# Adds the trade site's corruption ("enchant") filters to stats.txt, under keys that start "enchant:".
# Run after mkstats.py, as: mkenchant.py <stats.json saved from /api/trade2/data/stats> <stats.txt>
import json,re,sys
ids={}
for g in json.load(open(sys.argv[1],encoding='utf-8'))['result']:
    if g['id']!='enchant': continue
    for e in g['entries']:
        t=re.sub(r'\[([^\]|]*\|)?([^\]]*)\]',r'\2',e['text']).lower()
        if t.startswith('allocates') or '\n' in t: continue
        local=t.endswith(' (local)'); k=t[:-8] if local else t
        ids.setdefault(k,[]).insert(0,e['id']) if local else ids.setdefault(k,[]).append(e['id'])  # a worn piece's own stat first
s=open(sys.argv[2],encoding='utf-8').read().rstrip('\n')
s='\n'.join(l for l in s.split('\n') if not l.startswith('enchant:'))
open(sys.argv[2],'w',encoding='utf-8',newline='').write(s+'\n'+'\n'.join('enchant:%s\t%s'%(k,','.join(v)) for k,v in sorted(ids.items()))+'\n')
