# Writes requests.txt: the same requests for Chrome and Edge.
B=[]
def app(n,p,flags):
    u='http://127.0.0.1:8124/shop'
    run=lambda x,t:f"run {p}.exe :: {flags} {x};until {t}"
    shop=run(u,'Trail shop');stop=run(u+'?stop','Trail shop')
    B.append(f"\napp | {n} | {p} | {p}.exe :: {flags} {u}")
    a=lambda w,e,b='':B.append(f"{w} | {e} | {b}" if b else f"{w} | {e}")
    P='see:player is playing';Z='see:player is paused'
    a('pause the video',Z,shop);a('unpause the video',P);a('pause it',Z);a('resume',P);a('pause',Z);a('play',P);a('stop the video',Z);a('keep playing the video',P)
    a('can you unpause the video for me',P,stop);a('play the video',P,stop)
    a('unpause the video','see:player is playing full',stop+';press Full screen')
    n=run(u+'?native','Trail shop')
    a('pause that video',Z,n);a('ok now unpause it',P);a('hold the video for a second',Z);a('continue the video',P)
    F='see:player is playing full'
    a('play the video in full screen',F,stop);a('play the video and make it full screen',F,stop);a('watch the video in full screen',F,shop);a('unpause it in full screen','see:^exit full screen',run(u+'?native&stop','Trail shop')+';wait')
    # Speed, captions, volume and the small window through the browser's own controls.
    c=run(u+'?native&cc','Trail shop')+';wait'
    a('play the video at 1.5 speed','see:speed 1[.]5 volume',c);a('make it faster','see:speed 1[.]75 volume');a('back to normal speed','see:speed 1 volume')
    a('turn on the subtitles','see:captions on');a('turn the captions off','see:captions off');a('set the video to 40 percent','see:volume 40 captions');a('mute the video','see: muted');a('unmute the video','see:volume 40 captions')
    a('put the video in picture in picture','see:small window');a('exit picture in picture','see:volume 40 captions')
    # An older tab with the same title that plays, or stands still. The one in front is meant.
    old=lambda x,y:run(x,'Trail shop')+';wait;'+run(y,'Trail shop')+';wait'
    a('unpause the video',P,old(u,u+'?stop'));a('unpause it',P,old(u,u+'?native&stop'));a('pause the video',Z,old(u+'?stop',u));a('play the video',P,old(u+'?stop',u+'?native&stop'))
    a('click pricing','title:(?i)Page pricing',shop);a('click on the about us link','title:(?i)Page about',shop);a('click on red mountain boots','title:(?i)Page boots',shop);a('click the see details button','see:details shown',shop);a('open small tent','title:(?i)Page tent',run(u+'?title','Trail shop'))
    a('scroll down','scrolled',shop)
    for w in ('search for running shoes','search running shoes','search this site for running shoes','type running shoes in the search bar and press enter'):a(w,'title:(?i)Results for running shoes',shop)
    a('search this page for running shoes','title:(?i)Results for running shoes',run(u+'?app','Trail shop'))
    a('search for running shoes on this website','title:(?i)Results for running shoes',run(u+'?bare','Trail shop'))
    for w in ('click search','press enter','enter','submit','hit the search button','search it','click on the search button','go ahead and search'):
        a('type running shoes in the search bar','see:Search products = running shoes',shop);a(w,'title:(?i)Results for running shoes')
def real(n,p,flags):
    run=lambda x,t:f"run {p}.exe :: {flags} {x};until {t};wait"
    B.append(f"\napp | {n} | {p} | {p}.exe :: {flags} https://en.wikipedia.org/wiki/Bicycle")
    a=lambda w,e,b='':B.append(f"{w} | {e} | {b}" if b else f"{w} | {e}")
    w=run('https://en.wikipedia.org/wiki/Bicycle','Bicycle')
    a('search for black holes','title:(?i)black hole',w);a('search wikipedia for black holes','title:(?i)black hole',w)
    a('type black holes in the search bar','see:Search Wikipedia = black holes',w);a('click search','title:(?i)black hole')
    f=run('https://media.w3.org/2010/05/sintel/trailer.mp4','trailer')
    a('pause the video','media:paused',f);a('unpause the video','media:playing');a('pause','media:paused');a('resume','media:playing')
    y=run('https://www.youtube.com/watch?v=aqz-KE-bpKQ','YouTube')
    a('pause the video','see:^Play( |$)',y);a('unpause the video','see:^Pause( |$)');a('pause','see:^Play( |$)');a('resume the video','see:^Pause( |$)')
    a('search for piano music','title:(?i)piano music',y);a('type piano music in the search bar','look',y);a('press enter','title:(?i)piano music')
chrome='--no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --start-maximized'
edge='--no-first-run --autoplay-policy=no-user-gesture-required --start-maximized'
app('chrome-shop','chrome',chrome);app('edge-shop','msedge',edge);real('chrome-real','chrome',chrome);real('edge-real','msedge',edge)
open('requests.txt','w').write('# request | what must be true afterwards | what the test does first. Made by make.py.\n'+'\n'.join(B)+'\n')
