import json,os,re
out={}
for l in open(os.path.join(os.environ['EE2_DIR'],'renderer/public/data/en/stats.ndjson'),encoding='utf-8'):
    top=json.loads(l)
    for d in top.get('stats',[top]):
        ex=((d.get('trade') or {}).get('ids') or {}).get('explicit')
        if not ex: continue
        if d['trade'].get('option'): # one ID per choice, like a skill name or a Mageblood legacy
            for m in d['matchers']:
                if 'value' in m: out.setdefault(re.sub(r'\+?#','#',m['string'].split('\n')[0]).strip().lower(),[]).extend(f"{e}|{m['value']}" for e in ex)
            continue
        for m in d.get('matchers',[]):
            if m.get('negate') or 'value' in m or '\n' in m['string']: continue
            k=re.sub(r'\+?#','#',m['string']).strip().lower()
            for e in ex:
                L=out.setdefault(k,[])
                if e not in L: L.append(e)
open('stats.txt','w',encoding='utf-8').write('\n'.join(k+'\t'+','.join(v) for k,v in sorted(out.items())))
print(len(out))
for k in ['#% increased movement speed','# to maximum life','# to spirit','#% increased spirit','#% increased attack speed','#% increased rarity of items found','# to level of all projectile skills','#% to critical hit chance']: print(k,out.get(k))
