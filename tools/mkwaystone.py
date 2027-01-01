# The mods a waystone can roll, for the list in Settings and the "Don't run this" warning (Exiled Exchange 2 data).
# Run inside data/. Writes waystone.txt: <trade id>\t<label>\t<wording>\t<wording>...  ("|" joins a mod of two lines).
import json,os,re
# the data names these by their good side; the one that can kill you is the other
AS={'Players have #% more Cooldown Recovery Rate':'Players have #% less Cooldown Recovery Rate',
    "Players have #% more Movement and Skill Speed for each time they've used a Skill Recently":"Players have #% less Movement and Skill Speed for each time they've used a Skill Recently"}
# one id covers both directions; the wording that says the opposite of the label is the harmless one
OPPOSITE={'increased':'reduced','reduced':'increased','more':'less','less':'more'}
def opposite(label,words):
    return any(OPPOSITE[x] in re.findall('[a-z]+',words) for x in re.findall('[a-z]+',label) if x in OPPOSITE)
out={}
for l in open(os.path.join(os.environ['EE2_DIR'],'renderer/public/data/en/stats.ndjson'),encoding='utf-8'):
    top=json.loads(l)
    for d in top.get('stats',[top]):
        ex=((d.get('trade') or {}).get('ids') or {}).get('explicit')
        if not ex or not (top.get('fromAreaMods') or d.get('fromAreaMods')): continue
        label,words=out.setdefault(ex[0].split('_',1)[1],(AS.get(d['ref'],d['ref']).replace('\n',' '),[]))
        for m in d['matchers']:
            w=m['string'].replace('\n','|')
            if w not in words and not opposite(label,w): words.append(w)
with open('waystone.txt','w',encoding='utf-8',newline='\n') as f:
    for k,(label,words) in sorted(out.items(),key=lambda x:x[1][0].lower()):
        f.write('\t'.join([k,label]+words)+'\n')
