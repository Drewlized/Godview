# Turns the practice lists into spoken cases. Usage: cases.py <repo root> <out.json> [list,list]
# Same input, same voices: two versions of the app always hear exactly the same sound.
import sys,json,hashlib,pathlib,re
root=pathlib.Path(sys.argv[1]);here=pathlib.Path(__file__).parent;only=set(sys.argv[3].split(",")) if len(sys.argv)>3 and sys.argv[3] else None
OFTEN=("seen-failing","short-words")
LISTS={"seen-failing":here/"lists/seen-failing.tsv","short-words":here/"lists/short-words.tsv","tv":here/"lists/tv.tsv","second-voice":here/"lists/second-voice.tsv","after-request":here/"lists/after-request.tsv","times":here/"lists/times.tsv","spoken-intent":root/"tests/spoken-intent/phrases.tsv","endings":root/"tests/spoken-intent/endings.tsv","guards":root/"tests/spoken-intent/guards.tsv",
 "windows-flow":root/"tests/windows-flow/phrases.tsv","scorecard-1":here/"lists/scorecard-1.tsv","scorecard-2":here/"lists/scorecard-2.tsv","new-phrases":here/"lists/new-phrases.tsv"}
# These computers have no brightness control, Wi-Fi, Bluetooth or second display. Such cases can't be judged here.
CANNOT=re.compile(r"^(brightness|radio|slider|file|glide|key|desktop|window:move|page-search|tab-named):?")
REPEAT=2;PARTS_OF_LEVEL=[.18,.06,.03]
# "Stop" and one-word requests are the hardest to keep apart from other talk, so they get more voices.
SHORT={"stop.","pause.","godview, stop.","back.","mute.","new tab."};MORE=5
KOKORO=[0,3,5,6,9,11,13,16,18,20,21,26];LIBRI=[4,17,42,79,108,150,203,260,311,402,455,512,600,677,733,801,860,899]
SPEEDS=[.85,.95,1,1,1.1,1.25];LEVELS=[("normal",-20),("normal",-20),("loud",-12),("quiet",-34)]
def pick(key):
    h=int(hashlib.sha256(key.encode()).hexdigest(),16)
    engine,voices=("kokoro",KOKORO) if h%2 else ("libritts",LIBRI)
    level=LEVELS[(h>>40)%4];return dict(engine=engine,voice=voices[(h>>8)%len(voices)],speed=SPEEDS[(h>>24)%6],level=level[0],db=level[1])
cases=[];skipped=0
for name,path in LISTS.items():
    if only and name not in only:continue
    for line in path.read_text("utf-8").splitlines():
        if not line or line[0]=="#":continue
        i,group,say,want=line.split("\t")[:4];want=[] if want=="none" else want.split("+")
        if any(CANNOT.match(w) for w in want):skipped+=1;continue
        for n in range(2 if name=="times" else 20 if name in OFTEN else 6 if name=="tv" else 2 if name=="after-request" else 3*(MORE if say.lower() in SHORT else REPEAT) if name=="second-voice" else 1):
            key=f"{name}-{i}"+(f"-{n+1}" if name in OFTEN or name in("times","tv","second-voice","after-request") else "")
            cases.append(dict(id=key,list=name,group=group,scene="desktop" if group.startswith("desktop") else "settings" if group=="settings-open" else "browser",
              say=[s.strip() for s in say.split("||")],want=want,held=name in("spoken-intent","endings","guards","windows-flow","scorecard-1","scorecard-2") and int(i)%3==0,**pick(key)))
            # Once from across the room, once as loud as a person who sits close.
            if name=="tv":cases[-1].update(level=f"tv {[-40,-28][n%2]}",db=[-40,-28][n%2],room=True,speed=1)
            if name=="times":
                # Kokoro's voices from India, Spain, France, Italy, Japan and Brazil keep their accent in English.
                j=int(i)%10;c=cases[-1];c.update(level=["clear","accent","fast","echo"][n],db=-20)
                c.update([dict(engine="libritts",voice=LIBRI[int(i)%18],speed=1),dict(engine="kokoro",voice=[31,29,33,30,36,37,32,34,28,43][j],speed=1),dict(engine="libritts",voice=LIBRI[(int(i)*5+3)%18],speed=1.4),dict(engine="libritts" if j%2 else "kokoro",voice=LIBRI[(int(i)*7+1)%18] if j%2 else [3,16,5,11,26][j//2],speed=1.1,room=True,echo=True)][n])
            if name=="after-request":
                c=cases[-1];c.update(db=-20,level="normal")
                if group=="talk":c["each"]=[{},dict(engine="libritts",voice=[311,42][n],speed=1,db=-28,room=True)]  # the video, from the loudspeakers
                else:c.update(second=.06,bed=1+n,bedvoice=n)
                if c["engine"]=="libritts" and c["voice"] in(311,42):c["voice"]=899
            if name=="second-voice":
                # The same sentence in the same voice at every level, so only the second voice changes.
                k=pick(f"{name}-{i}-take{n//3}")
                if k["engine"]=="libritts" and k["voice"]==[311,42][n//3%2]:k["voice"]=899  # never the second voice itself
                c=cases[-1];c.update(k);c.update(db=-20,level="normal",second=PARTS_OF_LEVEL[n%3],bed=[1,2][(n//3+int(i))%2],bedvoice=n//3%2)
if any(c["list"] in("second-voice","after-request") for c in cases):
    for line in (here/"lists/beds.tsv").read_text("utf-8").splitlines():
        if line[0]=="#":continue
        i,*say=line.split("\t")
        for v,(engine,voice) in enumerate([("libritts",311),("libritts",42)]):  # neither voice speaks a request of this list in the same case
            cases.append(dict(id=f"bed-{i}-{v}",list="bed",group="bed",scene="none",say=say,want=[],held=False,engine=engine,voice=voice,speed=1,level="bed",db=-20))
plan=json.load(open(here/"plan.json"))
if plan.get("only"):
    # A small round: a fixed set of cases, and the plain requests a person makes first in a quiet room.
    keep=set(plan["only"]);first=[dict(c,list="plain",id="plain-"+c["id"]) for c in cases if c["id"] in set(plan.get("plain",[]))]
    cases=[c for c in cases if c["id"] in keep or c["list"]=="bed"]+first;import random;random.Random(3).shuffle(cases)  # every computer gets every level
json.dump(cases,open(sys.argv[2],"w"),indent=0);print(len(cases),"cases,",skipped,"left out because these computers can't show the result")
