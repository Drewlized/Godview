import json,re,csv,random,pyarrow.parquet as pq,sys
random.seed(5);csv.field_size_limit(10**8)
R='/tmp/real/';C='/mnt/project-files/combined-test/'
pc=[]
def tsv(p,col):
    for l in open(p,encoding='utf-8-sig'):
        l=l.rstrip('\n')
        if not l or l[0]=='#':continue
        c=l.split('\t')
        if len(c)>col:
            for u in re.split(r' \|\| ',c[col]):
                if c[-1]!='-':pc.append(u)
tsv(R+'tests/windows-intent/phrases.tsv',1);tsv(R+'tests/spoken-intent/phrases.tsv',2);tsv(R+'tests/windows-flow/phrases.tsv',2)
tsv(C+'follow-ups.tsv',1);tsv(C+'new-phrases.tsv',2);tsv(C+'several-steps.tsv',0)
pc+= [l.strip() for l in open(R+'tests/stream-compare/phrases.txt')]
pc+= [l.split(' | ')[0] for l in open(R+'tests/real-apps/requests.txt') if not l.startswith(('#','app'))]
for l in open('/mnt/project-files/godview-patches/skills/skills-list.md'):
    if l.startswith('| ') and '---' not in l:pc.append(re.split(r'\s*\|\s*',l)[2])
pc=[p for p in pc if p and len(p)<250]
apps='Chrome,Edge,Firefox,Spotify,Discord,Steam,Notepad,Word,Excel,OBS,Photoshop,Blender,YouTube,Gmail,Netflix,Twitch,Reddit,WhatsApp,Zoom,Teams,Paint,Calculator,Settings,File Explorer,Task Manager,VLC,Amazon,Google Maps,TikTok,Instagram,Outlook,PowerPoint,CapCut,Fortnite,Minecraft,Roblox,GitHub,ChatGPT,Google Docs,Facebook'.split(',')
for a in apps:
    for t in 'open {}|close {}|launch {}|minimize {}|maximize {}|switch to {}|go to {}|bring up {}|move {} to my other monitor|pull up {} for me|can you open {}|is {} open|search {} for shoes|play something on {}|get {} up|{}'.split('|'):pc.append(t.format(a))
pc=list(dict.fromkeys(pc))
mas=lambda f:[json.loads(l)['text'] for l in open(f)]
cl=lambda s:pq.read_table(f'clinc_{s}.parquet')['text'].to_pylist()
mov=[]
for l in open('movie_lines.txt',encoding='latin-1'):
    c=l.rstrip('\n').split(' +++$+++ ')
    if len(c)==5 and c[4].strip():mov.append((int(c[2][1:]),re.sub(r'<[^>]+>','',c[4]).strip()))
def cut(t):  # what a turn detector hears: one sentence or two or three together
    s=[x for x in re.split(r'(?<=[.!?])\s+',t) if re.search(r'[A-Za-z]{2}',x)];o=[];i=0
    while i<len(s):
        n=random.choice([1,1,1,2,3]);o.append(' '.join(s[i:i+n]));i+=n
    return o
yt=[]
for r in csv.DictReader(open('transcripts.csv',encoding='utf-8')):
    if r['language']!='en' or 'music' in r['quality_flags']:continue
    w=re.sub(r'\[[^\]]*\]|&\w+;','',r['text']).split();i=0;n=0
    while i<len(w) and n<60:
        k=random.randint(3,22);yt.append((r['video_id'],' '.join(w[i:i+k])));i+=k;n+=1
def split():
    pt=[p for i,p in enumerate(pc) if i%5];pd=[p for i,p in enumerate(pc) if i%5==0]
    A=dict(pc=pt,mas=mas('m2.jsonl')+mas('massive_validation.jsonl'),cl=cl('train'))
    D=dict(pc=pd,mas=mas('massive_test.jsonl'),cl=cl('test'))
    N=dict(mov=[],yt=[]);M=dict(mov=[],yt=[])
    for m,t in mov:(M if m%6==0 else N)['mov'].extend(cut(t))
    for v,t in yt:(M if hash(v[1:4].encode().hex())%1 or sum(map(ord,v))%6==0 else N)['yt'].append(t)
    return A,D,N,M
if __name__=='__main__':
    for d in split():print({k:len(v) for k,v in d.items()})
    print(random.sample(pc,12))
