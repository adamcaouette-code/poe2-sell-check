# Adds the stats the game's own trade site knows and data/stats.txt lacks. Lines already there are left as they are.
# Get the list first: https://www.pathofexile.com/api/trade2/data/stats   Run as: mktrade.py <that file> data/stats.txt
# Bases that Path of Building lacks, after mkbases.py: add .../trade2/data/items, the folder of saved prices and data/bases.txt
import glob,json,re,sys
official,path=sys.argv[1],sys.argv[2]
raw=open(path,'rb').read().decode('utf-8'); nl='\r\n' if '\r\n' in raw else '\n'
rows=[l.rstrip('\r') for l in raw.split('\n') if l.strip()]
have={l.split('\t')[0] for l in rows}
new={}
for group in json.load(open(official,encoding='utf-8'))['result']:
    if group['id']!='explicit': continue
    for e in group['entries']:
        # stats with a choice ("|" in the id) and ones written over two lines can't be matched line by line
        if '\n' in e['text'] or '|' in e['id']: continue
        t=re.sub(r'\[([^\]|]*\|)?([^\]]*)\]',r'\2',e['text'])
        k=re.sub(r'\+?#','#',re.sub(r' \((Local|Jewel|Charm|Flask)\)$','',t)).strip().lower()
        if k not in have and e['id'] not in new.setdefault(k,[]): new[k].append(e['id'])
# The app sends a minimum, so a "reduced" wording of a stat also known as "increased" would search the opposite roll.
# A number written out in the text never matches either, as the app reads every number on an item as "#".
way=lambda k: -1 if re.search(r'\b(reduced|less|fewer|slower)\b',k) else 1 if re.search(r'\b(increased|more|faster)\b',k) else 0
ways={}
for k,ids in [(l.split('\t')[0],l.split('\t')[1].split(',')) for l in rows]+list(new.items()):
    for i in ids: ways.setdefault(i.split('|')[0],set()).add(way(k))
# Skill grants are read apart from the mods, so those lines would never be asked for. A wording without a number
# that shares its ID with one that has a number would match any roll of it, which is only right for "an additional" (1 or more).
numbered={i for k,ids in [(l.split('\t')[0],l.split('\t')[1].split(',')) for l in rows]+list(new.items()) if '#' in k for i in ids}
new={k:v for k,v in new.items() if v and not re.search(r'\d',k) and not any(-way(k) in ways[i] for i in v if way(k))
     and not k.startswith('grants skill') and ('#' in k or 'an additional' in k or not any(i in numbered for i in v))}
rows+=[k+'\t'+','.join(v) for k,v in new.items() if v]
rows.sort(key=lambda l:l.split('\t')[0])
open(path,'wb').write((nl.join(rows)+(nl if raw.endswith('\n') else '')).encode('utf-8'))
print(len(new),'stats added')

if len(sys.argv)>3:
    items,prices,path=sys.argv[3:6]
    real={e['type'] for g in json.load(open(items,encoding='utf-8'))['result'] for e in g['entries']}
    raw=open(path,'rb').read().decode('utf-8'); nl='\r\n' if '\r\n' in raw else '\n'
    rows=[l.rstrip('\r') for l in raw.split('\n') if l.strip()]
    have={l.split('\t')[0] for l in rows}; new={}
    # only the kinds of gear the file already holds: no flasks, charms, relics or tablets
    gear={l.split('\t')[2] for l in rows}
    for f in glob.glob(prices+'/*.Unique*.json'):
        for line in json.load(open(f,encoding='utf-8'))['lines']:
            base=re.sub(r'^Rune(forged|mastered) ','',line.get('baseType') or '')
            kind=re.sub(r'\[([^\]|]*\|)?([^\]]*)\]',r'\2',line.get('category') or '').replace('Socketless ','')
            if kind.endswith('Shield') or kind in ('Buckler','Targe'): kind='Shield'
            # level 0: not known, so it's never called a top base
            if kind in gear and base in real and base not in have: new[base]=base+'\t0\t'+kind
    rows+=new.values()
    rows.sort(key=lambda l:l.split('\t')[0])
    open(path,'wb').write((nl.join(rows)+(nl if raw.endswith('\n') else '')).encode('utf-8'))
    print(len(new),'bases added:',', '.join(new))
