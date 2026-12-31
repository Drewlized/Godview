namespace DrewOrbit;

// Made by tests/meant-for-me/train. Hundredths; more than zero leans towards a request. "^" is the start, "$" the end, "#" the length.
// Learned from the Cornell film dialogues, Creative Commons video transcripts, MASSIVE and CLINC150 (CC BY) and GODVIEW's own test phrases.
internal static class MeantWeights
{
    internal const string Text=
        "=-112|#10=-343|#11=-314|#2=43|#3=20|#4=-16|#5=-18|#6=-56|#7=-69|#8=-143|#9=-267|0=36|0 $=65|0 people=23|1st=57|401k=221|^ 0=-83|^ a=-216|^ a bit=446|"+
        "^ a little=44|^ actually=197|^ add=196|^ align=196|^ all=-49|^ alright=31|^ alright i=107|^ alright im=91|^ always=-8|^ am i=85|^ an=-29|^ and=-150|"+
        "^ and what=21|^ archive=226|^ are=166|^ are there=58|^ ask=47|^ at=-36|^ attach=51|^ back=189|^ back up=-27|^ bass=125|^ be honest=425|^ big=-192|"+
        "^ book=82|^ bookmark=80|^ bring=23|^ bring me=-41|^ built=-35|^ but=-229|^ can=130|^ can you=45|^ can your=-27|^ cancel=64|^ change=259|^ chat=-328|"+
        "^ check=17|^ choose=200|^ clear=114|^ click=285|^ clip=305|^ close=238|^ come=-162|^ come on=-8|^ coming=-26|^ could=61|^ could you=217|^ count=94|"+
        "^ crank=190|^ create=90|^ dark=89|^ deafen=225|^ define=59|^ delicious=-14|^ describe=29|^ dictate=310|^ did=40|^ did you=-123|^ do=66|^ do it=-131|"+
        "^ do you=101|^ does=91|^ does anyone=-37|^ dont=-71|^ double=206|^ down=-43|^ drop the=250|^ end=96|^ every=-155|^ everything=-74|^ expand=195|"+
        "^ explain=515|^ find=250|^ flag=176|^ flush=193|^ flush the=12|^ for=-119|^ forget it=-34|^ format=110|^ forward=321|^ four=-131|^ freeze=6|^ from=-7|"+
        "^ get out=-107|^ gimme=48|^ git=102|^ give=15|^ give me=38|^ go=67|^ go ahead=-298|^ go live=10|^ go to=181|^ good=-50|^ got=-22|^ half=169|"+
        "^ happy birthday=-104|^ has=179|^ hell=-81|^ hello=-31|^ hey do=107|^ hey you=170|^ hide=78|^ hit=90|^ hmm=127|^ hold=-26|^ honey=-31|^ how=145|"+
        "^ how come=199|^ how many=12|^ how old=61|^ how tall=35|^ how would=41|^ i=-34|^ i am=76|^ i can=-129|^ i dont=-9|^ i dunno=34|^ i had=41|^ i have=13|"+
        "^ i just=10|^ i must=101|^ i need=80|^ i swear=-70|^ i think=18|^ i wanna=158|^ i want=209|^ i would=223|^ id like=107|^ if=-20|^ im=31|^ im going=69|"+
        "^ im thinking=70|^ in=-122|^ in the=-72|^ invite=99|^ ip=144|^ is=173|^ is it=155|^ is that=-75|^ is the=-30|^ is there=172|^ is this=-97|^ it=-63|"+
        "^ it is=53|^ it was=-11|^ its=-26|^ ive=-8|^ ive been=-21|^ ive got=95|^ keep that=11|^ kill=201|^ know=-37|^ last=-134|^ launch=287|^ leave=16|"+
        "^ leave that=191|^ let me=-67|^ lets=72|^ lets play=45|^ like this=83|^ lock the=-102|^ lock up=6|^ look up=191|^ lose the=33|^ made=-41|^ make=160|"+
        "^ make this=-69|^ manage=215|^ mark=90|^ mark this=14|^ maximize=236|^ may=94|^ me=-179|^ merge=125|^ minimize=253|^ mirror=260|^ miss=-31|"+
        "^ moisture=-70|^ mom=-215|^ move=28|^ mute=83|^ my name=-32|^ never mind=11|^ next=28|^ next up=-80|^ nicer=16|^ no dont=222|^ no idea=133|^ no you=27|"+
        "^ not=-24|^ nothing=-78|^ now=-99|^ now the=190|^ of=-207|^ oh oh=271|^ okay=49|^ okay but=287|^ okay so=7|^ okay that=138|^ okay thats=135|"+
        "^ okay who=-6|^ okay yes=137|^ on=-44|^ once=-26|^ one=-94|^ open=167|^ or=-226|^ our=-118|^ out=-41|^ pair=136|^ pick the=158|^ play=319|^ please=163|"+
        "^ please tell=9|^ post=130|^ previous=219|^ properties=204|^ raise=71|^ read=260|^ real=-382|^ really=-65|^ recommend=188|^ record=124|^ release=-94|"+
        "^ remove=26|^ resize=91|^ rewind=210|^ right=-96|^ right click=251|^ roast=34|^ roll=30|^ run=70|^ say it=-118|^ say something=27|^ scratch=299|"+
        "^ scroll=27|^ search=106|^ see=8|^ see if=8|^ select=248|^ select all=110|^ send=44|^ set=286|^ share=64|^ she=-24|^ shorter=295|^ should i=57|"+
        "^ show=298|^ show me=-62|^ shut=-75|^ skip=104|^ sleep=229|^ snooze=218|^ so=-191|^ so the=-92|^ somebody=-119|^ someone=-121|^ something=-25|"+
        "^ speak=37|^ start=151|^ stay=-129|^ stop there=104|^ sure=-105|^ sure my=-230|^ switch=270|^ tail=23|^ take me=112|^ tell=43|^ tell me=194|"+
        "^ terms=-80|^ text=11|^ thanks=54|^ that=-76|^ that is=41|^ thats so=-88|^ the=-166|^ the camera=31|^ the one=45|^ the other=129|^ the things=150|"+
        "^ then=-65|^ there=-140|^ these=-135|^ they=-122|^ theyre=-82|^ this=-72|^ this is=-38|^ this thing=83|^ three=-98|^ tired=-78|^ to=-263|^ toms=-70|"+
        "^ tonight=-15|^ trim=175|^ trim the=127|^ turn=16|^ turn off=54|^ turn on=20|^ twenty=-81|^ two=-132|^ type=368|^ type hello=182|^ unfreeze=260|"+
        "^ wait=8|^ wake=214|^ we=-81|^ well thats=45|^ were=-163|^ what=50|^ what a=-116|^ what about=-171|^ what are=44|^ what day=48|^ what does=94|"+
        "^ what for=-62|^ what i=-289|^ what is=104|^ what the=-20|^ what were=35|^ what year=246|^ whats=90|^ whats a=247|^ whats that=-250|^ whats the=198|"+
        "^ when did=113|^ when does=44|^ when i=-39|^ when its=-35|^ whens=189|^ where=86|^ where can=12|^ where does=-25|^ which=229|^ which one=-227|"+
        "^ who=161|^ who has=174|^ who invented=200|^ who is=114|^ who left=-83|^ who was=224|^ whos=67|^ whos your=93|^ why did=88|^ why do=272|^ why does=326|"+
        "^ will=138|^ with=-135|^ word=133|^ would=25|^ would you=56|^ write=96|^ yeah=57|^ yeah come=83|^ yes that=76|^ yo=60|^ you=-84|^ you did=181|"+
        "^ you forgot=26|^ you know=-52|^ you missed=82|^ your=-9|^ youre funny=121|^ youve=37|^ youve been=6|^ zoom=40|a=-6|a $=-47|a baby=14|a bear=19|"+
        "a bot=55|a bunch=72|a cow=-44|a good=85|a he=529|a hotel=73|a hundred=-51|a k=458|a lifesaver=170|a living=-276|a month=-231|a new=48|a p=-297|"+
        "a promotion=238|a scam=221|a she=197|a story=30|a table=188|a taxi=95|a thing=-95|a third=-21|a tomato=72|a wee=-79|a week=-137|a zero=236|about=-27|"+
        "about it=-115|about my=-70|about this=-9|above=-141|absolutely=-183|accent=272|account=309|account $=52|across=-82|act=-141|activate=36|actual=-28|"+
        "actually=-24|actually leave=40|ad=194|add=193|add my=69|address=139|adobe $=458|advantage=-153|affect=239|after=-31|after that=261|after the=-35|"+
        "again=59|again thats=-135|against=-83|age=68|ago=-9|ai=331|aint right=69|airplane=257|airplane $=43|alarm=329|alarms=154|alert=82|alerts=65|alexa=170|"+
        "aliens $=136|align=5|all=-36|all changes=196|all day=-120|all my=114|all of=24|all this=-44|almost no=40|alone=-28|along=-184|already and=264|"+
        "alright i=138|alright im=54|also=-154|aluminum=34|always=-137|am=92|amazon=230|ambulance=-219|amount=17|an=-13|an account=-286|an airport=-113|"+
        "an ambulance=-45|an email=23|an essay=-56|and=-49|and $=-301|and a=-100|and ask=143|and by=-55|and do=23|and earn=-81|and find=56|and give=36|"+
        "and i=-29|and if=24|and it=18|and its=47|and just=-58|and my=-45|and need=65|and now=92|and pick=-401|and put=10|and somehow=-7|and tell=136|"+
        "and that=-53|and thats=-287|and the=-42|and white=132|angry $=-99|annoying=29|another=-33|answer=103|answer $=58|antivirus=355|any=69|any good=22|"+
        "any time=-360|anybody=-135|anymore=55|anyone=-21|anything=115|anything $=11|anything did=116|anything for=-184|anything from=113|anything in=169|"+
        "anyway=-73|anywhere where=63|apart=-30|app=25|apple=128|application=53|appointment=19|appreciate=46|apps=191|april=31|archive=42|are $=-58|are some=60|"+
        "are still=-119|are the=125|are there=141|are you=-15|area=125|around and=-19|around here=137|article=65|as=24|as a=-40|as last=82|as somebody=30|"+
        "ask=59|ask how=-15|asked for=200|asked you=11|asking me=114|assistance=8|at=47|at 0=18|at before=16|at it=113|at least=-110|at the=-69|at you=72|"+
        "attachment=104|attack=-15|audio=34|audiobook=9|available=22|away=-100|away before=79|baby shower=9|back=-49|back and=-21|back in=51|back it=-120|"+
        "back on=137|back the=164|back there=-167|background=162|background $=233|backwards=362|bad about=114|baking=8|bank=103|basement=-169|basketball=176|"+
        "battery=304|be called=17|be either=150|be funny=-32|be okay=124|be on=-66|beach=7|beard=14|beautiful=-120|because=-277|been=-22|been asking=90|"+
        "been like=49|been working=-215|beer=-68|before $=178|before i=74|begin to=-81|behind=-137|being=-64|believe=-90|below=-51|better but=48|between=108|"+
        "big screen=128|bill=51|bill though=-161|bin=355|birth $=62|birthday=117|bit=-36|bit of=-34|bit to=343|black=241|black $=-201|black it=53|blank=290|"+
        "blast $=192|bleeding=-107|blender=145|blender $=227|bloody=-186|blow=-93|blue=111|bluetooth=206|bob $=-34|body=-144|book=132|book a=60|bookmark=81|"+
        "bookmarks=308|border=104|bored=64|born=218|boss=178|boss is=181|bot=154|both $=98|bother=-60|bottom $=70|boy=-169|boys=-21|brand new=-46|brazil=48|"+
        "break=-115|brightness=285|brillo=25|brillo de=26|bring a=-9|bring it=166|bring me=-26|bring up=174|bros=-156|brought=-62|browser=184|built=-21|"+
        "bump it=525|busy=73|but=-94|but for=195|but the=-58|butter=76|button=29|button $=164|buy=8|by=9|by a=-6|by accident=200|by itself=227|by the=-5|c=107|"+
        "c $=12|calculator=380|calendar=352|call=169|call you=61|calling=-26|calling you=134|calories=91|came=-69|camera off=25|can $=-190|can call=118|"+
        "can i=120|can see=-56|can we=122|can you=360|cancel=184|cancel that=166|cancellation=30|cant=-46|cant do=-14|cant find=103|cant see=-78|cant sleep=143|"+
        "capcut=200|car=19|car $=-84|car like=-30|card=331|care=-83|careful=-114|carry=65|carry on=24|case $=8|cash=-49|cats=126|cell=37|cells $=307|center=34|"+
        "chair=-235|chance=-33|change=116|change the=41|changes $=38|chase=33|chat=-12|chatgpt=192|cheaper=40|cheapest=56|check=217|check if=430|check out=-166|"+
        "checks=96|chicken=95|children=-184|chill=28|chinese=6|christmas=-108|chrome=417|cinemas this=-74|circle=177|circle and=318|class=-39|clean the=27|"+
        "cleaner=46|clear $=-104|click it=94|click on=-46|clicked=158|clicking=277|climb=-16|clipboard=351|clock=228|close=131|close it=238|close the=-65|"+
        "clue=108|coffee=171|coffee $=-5|coin=221|cold $=11|cold to=44|colonies=-14|color=129|colors=148|colors $=175|column=179|come=-93|come back=-147|"+
        "come on=75|comes=-29|coming=-36|coming out=203|coming up=-73|command=-61|command prompt=335|comments=-11|company=103|compare=78|complaint=115|"+
        "completely=-132|completely wrong=-46|computer=255|computer $=13|confident=-52|confused=37|connect=119|connection on=195|connects=25|contacts=563|"+
        "continue=84|contrast=101|contrast $=166|convert=215|cook=155|coordinates=14|copy=184|copy this=85|corner=154|correct $=153|could=-45|could a=177|"+
        "could go=166|could save=-244|could you=150|couldnt=-219|counter=128|country=72|course=-322|court=-156|cover=-133|cow=-80|crazy=-12|create=54|"+
        "credit=213|crew=-47|crop=152|cups=40|currency=14|current=184|currently=14|curry=-24|cursor=187|cuts=-54|d=74|d $=129|dad=-87|damn=-39|dance=-186|"+
        "danny=-119|dark=85|dark $=-67|date=130|day=133|day or=-29|dead $=-155|deafen=100|deal $=-117|deep=-202|define=209|definition=195|delete=330|"+
        "delete it=418|delivery=33|depends $=56|derek=-24|derek $=-37|describe=228|desk=-28|desk $=-196|desktop=438|desktop $=10|destroy=-32|details=59|"+
        "detectives=-13|device=56|dice=87|did=17|did he=-49|did the=28|did to=-78|didnt=-65|didnt i=112|difference between=102|different=-58|digging=-91|dim=57|"+
        "dinner=88|dinosaurs=10|direct=105|directions=115|directly=-114|disc $=169|discord=306|disk=226|display=312|district=-15|dns=21|do=133|do $=-136|"+
        "do a=-42|do i=122|do in=62|do is=-38|do people=112|do they=43|do this=-33|do we=-31|do with=-89|do you=68|doctor=-128|document=73|does=111|does it=-99|"+
        "does this=-81|dog a=189|dog ate=324|dogs=135|doing it=178|doing today=320|dollar=81|dollars=123|donkey=-14|dont=-96|dont $=92|dont close=225|"+
        "dont help=108|dont just=267|dont like=68|dont make=-41|dont send=82|dont start=-43|door=-228|dot=271|dots=-66|double it=15|down a=122|down now=102|"+
        "down to=-149|download=182|download the=-138|downloads=314|downstairs=-118|dr=-75|drake=76|drawer=-211|drawn=-13|drink=-64|drink and=-177|drive=160|"+
        "driver=92|dry=-157|dumb=77|duplicates=20|duplicates $=15|dvd=42|dying=-102|each one=43|earbuds=17|early=-91|eastern=67|easy=-50|eat=26|eaten=-17|"+
        "edge=172|egg=198|eggs=14|eighteen=-34|either=8|eject=305|el brillo=33|elevated=266|else $=-23|else up=136|em=-70|email=460|email i=86|emailed=206|"+
        "emails=391|empty the=46|end $=236|end of=-136|ends=-76|enemy=-67|english=88|enough=-21|enter=129|enter $=61|erase=316|erased=178|error=157|escape=134|"+
        "escape $=76|especially the=66|even=-136|even listening=407|even the=-23|evening $=9|event=205|events=205|ever make=97|every=-54|every day=34|"+
        "every single=-14|every time=178|everybody=-67|everyone=-221|everything=124|everything $=-79|everywhere $=-252|exactly=-175|excel=377|exchange=129|"+
        "exclamation=262|excuse=-80|expected=-33|experience=-35|expired=463|external drive=179|extra=-110|extract this=67|eyes=18|eyes are=138|face=-133|"+
        "facebook=251|facebook $=16|fact about=118|factory=51|facts=68|false=271|families=-89|far is=25|faster=82|father=-148|favor=-25|favorite=71|"+
        "favourite=-18|feathers $=288|feel=-159|feet=-136|fell=-18|few=-27|fi=14|fifteen=90|fifty=103|fifty $=229|fight with=253|figure out=13|file=295|"+
        "file not=102|files=330|files $=8|fill=212|film=-41|filter=38|final=-17|finally=-159|find=148|find me=53|find what=101|fine=-45|fingerprint=34|"+
        "fingers=-492|fire=-125|fire on=-19|firefox=427|firewall=267|first $=63|first line=296|first place=-102|first thing=-167|first time=34|first to=-58|"+
        "fish=22|five hundred=-49|five minutes=59|five times=-87|fix=298|fix it=62|fixed=107|flight=229|flight from=12|flip=192|floor=-19|flush the=26|fly=8|"+
        "folder=316|folder $=101|folders=22|follow=-198|following me=-101|food=70|footage=-33|for=63|for $=-17|for 0=115|for four=-43|for how=25|for it=-128|"+
        "for lunch=74|for me=107|for real=-124|for the=-74|for them=-44|for this=-13|for three=-100|for yelling=152|for your=161|forever=107|forever $=119|"+
        "forget=76|forgot=110|form=129|format=207|formatting=39|formula=54|fortnite=191|forty=-149|forward=6|found=-5|four=-35|four $=20|fourteen $=64|"+
        "frame $=26|fraudulent=156|free time=149|free up=12|freeze=214|french=61|friday=16|fridge=95|fridge since=203|from=60|from $=7|from a=-147|"+
        "from last=-50|from now=128|from the=-98|from this=30|from where=394|front=-16|froze=302|frozen=85|fuck=-199|fucking=-120|full=75|full screen=219|"+
        "fun=36|funny here=-16|funny you=271|further=-47|game=43|games=7|gas=97|gave=-63|gentle=-182|get me=87|get rid=331|get through=-61|get tired=16|"+
        "gets=-72|girl=-56|github=192|give it=-204|give me=161|giving=-62|glass=-127|gmail=204|go=63|go ahead=191|go away=134|go back=263|go forward=50|"+
        "go home=-41|go live=108|go of=28|go on=-230|go through=203|go with=184|goal=-32|goat=-100|god=-56|goin=-55|going=-61|gold=-70|gone in=-125|"+
        "gone its=-118|gonna=-219|good=32|good night=74|good year=159|goodbye=-76|google=390|got=-47|got a=13|got the=-67|gps=66|grab=-31|grapes=42|gray $=162|"+
        "green one=101|grid=181|group=159|grown=-98|gun=-145|guy=-218|guy from=-133|guys=-200|gym $=316|hack=-110|hack into=-45|had=-28|hair $=141|half of=49|"+
        "half price=-33|half the=-16|hand=-186|hands=-188|happened $=-39|happens=-26|happy=-86|has=-76|has that=-41|has the=244|hate=-108|hates me=-40|have=-31|"+
        "have any=42|have feelings=142|have i=183|have this=-116|have to=-80|have you=-27|having=-99|hdr=20|he=-320|he gonna=178|head=-31|headphones=181|"+
        "healing=-261|healing $=-89|health=50|health $=52|hear=99|hear that=-169|hear you=19|heard something=55|heart=-78|hell=-158|hell did=160|help=82|"+
        "help me=183|henry=-41|her=-190|her $=-39|here=-174|here $=48|here that=-74|heres=-287|hes=-361|hes an=191|hey $=-25|hey do=98|hey put=-30|hey you=92|"+
        "hide=208|hide it=75|highlight=65|him=-332|his=-249|history=28|hit=-24|hobbies=372|hogging=270|hold=-6|hold my=-156|hold off=192|holding=-225|"+
        "holding up=-28|hole=-109|holiday $=-120|honest i=-166|honestly=-145|horses=-50|hot=90|hot or=93|hotspot=400|hounds=-24|hour=80|house=-44|hover=247|"+
        "how=97|how $=-123|how about=-23|how are=46|how can=-62|how did=-55|how do=113|how long=255|how many=215|how much=101|how old=152|how tall=35|"+
        "hows the=27|huh=-145|human=29|hundred=-41|hundred and=106|hurry=-13|hurt=-62|hurt $=-8|hurts=-96|husband=-45|i $=-242|i actually=-18|i appreciate=112|"+
        "i asked=30|i be=-59|i been=15|i changed=112|i did=-144|i do=-18|i dont=32|i feel=200|i find=-94|i get=75|i got=182|i guess=-254|i have=45|i havent=-29|"+
        "i just=110|i know=-189|i look=-229|i meant=378|i must=38|i need=92|i object=-117|i open=-324|i press=389|i read=-56|i speak=-81|i think=18|i type=265|"+
        "i usually=-48|i wanna=14|i want=83|i was=-7|i wont=-105|icon=253|icons=260|id=-203|id like=368|id normally=-78|ideas=39|if=29|if $=-51|if you=7|"+
        "if youve=-14|ignore=243|ill=-284|ill be=210|ill take=-6|im=-83|im bored=301|im fine=-62|im not=-28|im out=42|im the=-15|im trying=59|images=-281|in=28|"+
        "in $=-78|in a=-15|in all=-153|in black=38|in cinemas=-8|in front=-64|in it=-91|in minutes=-163|in my=-113|in one=-30|in order=-7|in spanish=375|"+
        "in the=-69|in with=-54|in your=6|inbox=351|included=-19|incognito=142|increase=112|incredible=-74|indent=77|infected=-28|inflation and=161|info=228|"+
        "inform=80|information=93|information about=15|ingredients=116|inside=-70|instagram=174|instagram $=35|install=173|installed this=135|instead=132|"+
        "insurance=113|interest=-75|international=65|internet=384|into=-69|into a=114|into the=-58|introducing=-138|investigators=-234|invisible $=99|ip=110|"+
        "is=6|is $=-70|is actually=-116|is all=-26|is frozen=245|is it=-62|is likely=-16|is not=-21|is so=-21|is that=-167|is the=129|is this=-62|is why=-75|"+
        "is worse=6|is wrong=88|is your=99|iso=292|it=48|it $=23|it a=-58|it always=-15|it as=233|it asks=-305|it back=130|it bad=17|it be=13|it burn=-404|"+
        "it by=21|it depends=166|it doesnt=-8|it doing=126|it dont=61|it dry=-21|it going=170|it has=-11|it hurts=-191|it in=43|it is=-75|it off=79|it on=-97|"+
        "it out=140|it over=255|it red=39|it so=102|it stinks=-125|it take=72|it ten=140|it to=64|it up=29|it was=40|it way=175|it were=246|it what=15|"+
        "it with=-75|it wont=7|it work=-172|italian=92|item=16|items=72|its=-95|its a=-113|its been=64|its doing=391|its got=-46|its in=-140|its still=181|"+
        "its ten=184|ive=-137|january=16|japanese $=84|jazz=122|jesus=-98|jobs=82|joke=178|jokes=156|junk=228|junk $=65|just=-124|just gonna=-99|just got=70|"+
        "just like=-37|just read=111|just say=125|just set=138|just sitting=465|just talk=133|just this=131|just want=152|justify this=67|k=74|keep=64|"+
        "keep asking=-97|keep going=284|keep it=65|keep playing=88|keep the=220|keep your=-298|keeps=17|key and=-88|keyboard=312|kid=-33|kids=-20|kill you=-88|"+
        "kind with=144|kiss=-83|kitchen=-72|knew=-50|knife=-65|know=42|know $=-86|know about=111|know the=100|known=-65|knows=-60|la=92|la pantalla=35|"+
        "lady=-164|lan=17|landscape $=310|language=236|laptop=109|last=119|last $=-50|last name=11|last of=-48|last one=-22|last page=80|last thirty=87|"+
        "last years=247|late=-19|lately=127|later $=20|latest=155|lawyer=-190|lax=9|layout=152|layout $=168|lazy=-233|leap=395|leave a=-139|leave it=81|"+
        "leave that=9|left=-25|left $=134|left on=52|legs=-13|lemon=-72|less=99|let=40|lets=-72|lets get=-61|letter=107|letters=274|level=40|levels $=259|"+
        "lever=-246|library=89|lid $=-82|lifesaver=235|lift=-75|light=143|lighter=-15|lights=287|like=-45|like a=-11|like in=281|like ten=312|like that=-189|"+
        "like your=56|liked=19|likely=-67|link $=482|link in=-214|links $=107|lisa=16|lisa and=51|list=373|list $=29|listen=-67|listen $=-191|listening to=208|"+
        "lists=128|little=-42|little a=48|little more=381|live=39|live $=56|living room=140|load=51|load $=678|local=72|located=64|location=226|lock=51|"+
        "lock $=-173|lock on=45|lock up=27|locked out=-11|log=147|log $=122|logged=312|long=-55|long have=-128|long to=172|long will=65|longer=170|look=-37|"+
        "look $=71|look at=-79|look for=214|look in=232|look up=150|look what=-93|loop=199|lord $=-33|losing the=175|lot=-15|loud=138|louder=533|love=-34|"+
        "love $=-46|low=224|luck $=-50|lunchbox=-65|m=133|machine=13|made=-17|made $=46|mail=155|make=193|make it=84|make mistakes=150|make of=-408|make the=27|"+
        "making=-58|making my=-128|making that=26|male=36|man=-213|man $=-45|man the=246|manager=201|many $=-206|march=121|march $=-10|marcus=-156|"+
        "margarine=108|margarine $=17|margins=267|mark=45|mark this=92|marks $=24|math=208|matter $=-23|matter what=40|matters to=49|mattress=-29|maximize=73|"+
        "may be=-194|maybe=-48|me=35|me $=-18|me a=100|me about=21|me an=90|me as=26|me back=10|me do=-36|me down=-252|me i=-42|me if=44|me ive=57|me know=199|"+
        "me now=-246|me or=-92|me out=142|me some=11|me something=91|me that=-128|me the=46|me through=102|me whats=-259|me when=115|me where=-72|me which=287|"+
        "me why=-34|me your=-17|meal=151|mean=-18|mean it=13|meaning=151|meaning of=84|means=-106|mechanic $=180|medium=-18|meeting=321|meetings=166|"+
        "members=-21|men=-142|menu=122|message=150|messages=112|messages $=150|mic=48|mic $=92|microsoft=31|mics=155|midnight $=-17|milk=20|milk out=-45|"+
        "million dollars=15|millions=-37|mind if=-166|minecraft=138|minecraft $=18|minimize=144|minutes=-31|miss=-141|miss me=15|missed=40|missed the=-63|"+
        "mix=83|mode=193|mode $=199|model $=259|mods=-104|mods can=-38|moment=-74|moment please=-8|monday=90|money $=-186|monitor=325|month=119|moon=28|"+
        "more $=119|more a=33|more minutes=158|more than=-39|more time=24|morning=24|mother=-106|motivational=136|mount=72|mount the=125|mouse=521|mouth=-187|"+
        "move $=-183|movie=98|movies=137|moving=-243|mpg=82|mr=-127|mr $=-96|mrs=-138|much is=51|much you=-138|mum=-327|music=330|must=-15|mute=353|my=120|"+
        "my $=-158|my back=-60|my bank=246|my bill=-76|my brother=46|my calls=33|my car=108|my card=239|my command=-60|my credit=5|my day=44|my ear=-408|"+
        "my earbuds=38|my essay=138|my face=-120|my fingerprint=137|my first=-25|my god=-54|my hand=127|my head=-261|my house=-31|my lawyer=-186|my left=171|"+
        "my life=-85|my luggage=394|my microphone=39|my moms=-23|my name=-31|my office=-124|my other=-58|my phone=318|my printer=22|my screen=-45|"+
        "my signature=-5|my sleep=-134|my son=54|my stuff=178|my whole=-33|my wife=41|myself=-35|name=164|name $=-42|name is=-101|name the=28|nap and=-430|"+
        "naturally=-5|near=20|need=105|need a=-9|need like=170|need to=83|need you=95|needs=-72|needs to=55|netflix=336|network=138|network $=120|never=-73|"+
        "never mind=93|new=31|new york=94|newest=225|news=209|next=127|next up=-73|nice to=126|nicer than=230|night $=-69|night light=56|nine=-23|"+
        "nine hundred=84|nineteen=-8|ninety=151|ninety $=139|ninety nine=-85|no=-41|no $=-52|no idea=21|no keep=14|no leave=36|no matter=101|no one=-43|"+
        "no room=77|no sound=380|no that=128|nobody=-321|normally=-205|not=-45|not a=-51|not always=515|not go=104|not included=-64|not on=-86|not sure=156|"+
        "not that=142|not the=213|not to=-17|notepad=303|notes=28|nothing=-45|notice=-13|notification=15|notifications=320|notify=31|now $=51|now and=-6|"+
        "now do=241|now its=331|now put=101|number $=46|number seven=-128|numbers=187|o $=7|obs=306|oclock=-59|of $=-129|of chocolate=306|of it=-44|of life=20|"+
        "of my=-85|of the=-15|of this=89|of you=-52|off=93|off $=158|off all=-70|off and=187|off the=-43|off to=-80|offer=-69|offline=143|oh=-175|oh my=-7|"+
        "oh one=8|oil=105|okay=-30|okay $=-34|okay but=15|okay now=210|okay the=-86|okay to=30|okay who=-23|old=5|old are=7|old for=-104|old friend=36|olly=443|"+
        "on=53|on $=38|on a=-73|on it=-8|on just=18|on me=68|on not=112|on some=138|on that=-123|on the=-87|on this=185|on voice=-216|on when=58|on yes=68|"+
        "once=-21|one=-24|one $=141|one again=95|one and=135|one day=-18|one hundred=259|one moment=-114|one no=-115|one of=-30|one off=212|one on=-61|"+
        "one should=294|one thank=257|one thousand=77|one to=-210|ones=98|online=33|only=-99|only one=-94|only use=266|open=253|open a=-156|open up=-113|"+
        "opened=225|opening=109|opens=127|opinion=26|or=39|or $=-37|or a=130|or did=120|or do=-214|or is=-163|or no=323|or not=11|or what=220|orange=126|"+
        "order=236|order in=-48|order me=50|other=-62|other account=28|other drawer=-212|other one=88|others=-35|our=-172|our brain=90|our jobs=190|ours=-177|"+
        "out again=-80|out all=7|out anything=11|out of=16|out the=119|outlook=246|outside $=12|oven=-21|over=-67|own=-27|p m=185|pack=-31|packed=-91|page=334|"+
        "page its=239|paid for=-39|paint=225|panel $=328|pantalla=45|pantalla $=19|paragraph=480|parents=-86|park=-23|part $=182|party=5|pass me=-474|"+
        "password=102|passwords=188|passwords $=216|past=-42|past the=-7|paste=488|paste it=57|pause=263|payment=31|pc=224|pdf=345|people=-30|people start=177|"+
        "percent=-63|percent $=101|periods=106|person=146|person $=27|personally=-146|pets=332|phone number=133|photos=137|photoshop=177|picture=113|"+
        "picture $=115|picture in=139|pictures=182|pin=291|pivot=237|pizza=314|place $=-57|place or=-422|place to=82|planet=28|plates=-86|play=210|play $=-7|"+
        "play it=-284|player=27|playing=170|playing tonight=92|playlist=267|please=58|please $=68|please dont=-13|please go=-10|please the=-54|plug=187|"+
        "plugged=598|plugged in=149|podcast=188|pointer=286|points $=44|police=-124|polls=-148|pop=71|potatoes=85|pound=8|pounds=-100|powerpoint=205|prefer=116|"+
        "president on=-70|press=144|press it=13|pretending=-55|pretty=-60|previous=148|price=17|price of=44|prices=-22|print=505|print this=42|printer=283|"+
        "prisoner=-178|privacy $=-131|probably=-110|process=194|process $=37|program $=145|programme=-115|prompt=69|properties $=106|provide=45|pto=217|"+
        "pull up=130|pulling $=212|pulse=-71|purchase=26|push=-65|put=158|put it=260|put there=120|question=-67|questions=158|queue $=8|quiet=69|quieter=356|"+
        "quieter $=21|radio=167|rain=102|rain will=-44|rainbow=216|ram=149|ram $=36|rate=146|ray=-112|read=96|read me=155|reader=210|ready=-96|ready $=-89|"+
        "real i=94|really die=437|reason=-182|recent=62|recently=63|recipe=92|recording=42|recording $=43|red=33|reddit=198|redo=425|refer=57|refresh=184|"+
        "relief=-45|remain=-69|remember $=-26|remember what=49|remind=277|remind me=186|reminder=216|reminders=96|remove=241|rename=350|rent=63|rent a=9|"+
        "rental=157|renting=263|repeat=160|replace=135|reply=383|report=48|reservation=347|reservations=259|reserve=18|reset=132|resize=129|respond=103|"+
        "responsibly=-404|restart=398|restaurant=119|restaurants=121|restore=316|results=-107|resume=292|revert=226|reviews=131|revive=-28|rice=46|rid of=39|"+
        "right=-26|right $=-7|right is=-111|right now=78|right thats=269|right the=188|road=-35|road $=-133|roblox=192|robot=95|rock=99|roll=120|roll a=12|"+
        "room $=148|rooms=-82|rough=88|round=-135|route=149|route to=116|router=215|routine=-7|routing=16|running in=271|safe=67|said $=27|said in=-140|"+
        "sale=-157|same=119|same $=-82|same as=33|same pair=-41|samsung=85|saturday=46|save=156|save it=466|saw=-75|say for=36|says=177|says on=-6|scalp=-16|"+
        "scan=321|scaring the=94|scene=46|schedule=176|school=-67|score=78|scratch that=6|screen=325|screen $=56|screen went=53|screenshot $=373|screw me=18|"+
        "scroll=440|scrum=-94|sea=-125|search=240|seat=-207|second option=352|seconds $=57|security=-94|see=-54|see $=-160|see if=96|see it=129|see the=-43|"+
        "see you=47|seeing=-14|seen=-124|select all=36|selected=-79|send=274|send that=41|send the=-138|sense=-38|sentences=166|servers=-96|set=95|set at=91|"+
        "set the=96|settings=107|settings $=268|seven=-17|share=14|she=-246|shed=-13|shes=-434|ship=-102|shit=-165|shoes $=55|shoes off=-159|shop=121|shop $=76|"+
        "shopping=68|shortcut $=18|shot=-70|should=52|should i=209|should you=298|shoulders=-109|show=18|show me=193|show you=-232|shows=181|shows me=103|"+
        "shuffle=286|shut=206|shut down=253|shut up=-278|side $=17|sided=87|sideways=172|signature=-54|simulated=-121|since=-134|single=-68|sir=-237|siri=349|"+
        "sister=-20|sister $=-48|sit=-151|site=381|sitting down=-61|sitting there=74|six=-85|sixteen=-85|sizes=259|sizes $=8|skin=-53|skip=224|sleep $=37|"+
        "sleeping=-118|slide=14|slide $=166|slideshow=119|slightly=-65|slow=131|slower=146|small for=16|smaller=-34|smart=9|smile=-49|smile $=-89|smoke=-171|"+
        "smooth=-26|snack=-178|snap it=208|snow=13|so=-76|so $=-129|so famous=34|so far=177|so i=69|so make=176|so the=-42|so what=-52|socket=155|soldiers=-44|"+
        "some=13|some more=85|some of=-39|somebody=-172|somebodys=-71|someone=-35|something=44|something $=-81|something chill=173|something funny=70|"+
        "sometimes=-17|son=-65|song=381|songs=186|sorry=-114|sorry $=-90|sort=132|sort by=266|sort it=111|sort of=-69|sound=210|sounds=70|space=127|space $=51|"+
        "spanish=61|speak=53|speaker=98|speakers=294|speakers $=153|speaking=55|specifically=-61|speech=145|speed=252|speed test=35|spell=236|spelled=11|"+
        "split=58|spotify=320|spreadsheet=320|spring=-35|square=81|stairs=-40|stalling=-197|stand=-112|standing=-170|start=118|start $=-78|start the=-58|"+
        "start to=-151|starting $=-12|startup=135|state=24|status=134|status $=31|stay=-55|stayed=-189|steam=247|step=-186|stepping=254|stick=83|sticky=165|"+
        "sticky keys=172|stock=168|stone=-25|stop=143|stop $=121|stop at=-28|stop it=-110|stop keep=40|stopped=-9|stops=-43|store=11|store $=33|straight=-35|"+
        "stream=6|stretch=105|strong=-80|stuck=320|stuff=62|stupid=-45|subjects=171|subtitles=312|such=-49|suffer=-25|suggest=42|suggested=182|suggested $=162|"+
        "sum=78|summer=-178|sun $=-15|sunny=52|sunrise=-45|sure=-25|sure you=-35|swap=35|swear=-44|sweetie=-59|swim=-119|switch=120|switch to=57|sword=-166|"+
        "sync=93|system=-28|tab=528|tab its=106|table=55|table the=214|tabs=139|take=35|take $=206|take down=105|take out=231|take the=-110|takeaway=125|"+
        "taking up=21|talk=75|talk about=-92|talk to=94|talking=171|talking about=-267|talks=-318|task=175|taskbar=220|taste=-161|tax=54|tea=-72|team=-74|"+
        "teams=235|tell=48|tell it=31|tell me=86|tell the=-28|temp=6|temperature=158|ten=33|ten percent=104|terrible=-146|text=495|than the=-26|thank you=80|"+
        "thanks for=-13|that=-32|that $=62|that a=-7|that again=113|that back=28|that close=230|that didnt=425|that from=-144|that hes=304|that i=62|that is=28|"+
        "that isnt=148|that it=-108|that one=216|that or=385|that right=-34|that sound=-63|that the=-241|that to=72|that video=303|that was=-14|thats=-106|"+
        "thats a=-14|thats closer=88|thats enough=281|thats how=-122|thats my=-135|thats no=8|thats the=-22|thats what=-148|the=-13|the $=-272|the air=61|"+
        "the answer=93|the attachment=341|the baby=-82|the bank=37|the best=77|the brightness=85|the browser=144|the call=126|the capital=29|the car=-106|"+
        "the case=78|the chair=-100|the closest=72|the cloud=78|the computer=423|the computers=212|the corner=194|the cpu=94|the date=203|the day=-44|"+
        "the deal=67|the dns=47|the edge=-59|the first=143|the fourth=7|the game=126|the gate=-75|the greatest=65|the green=61|the hour=-125|the house=123|"+
        "the image=100|the keys=-288|the knife=-145|the label=-31|the light=13|the list=10|the little=138|the logo=91|the longer=26|the matter=-363|the mic=164|"+
        "the mics=180|the money=-32|the music=7|the network=124|the new=-23|the next=22|the one=291|the ones=125|the only=-5|the other=272|the outer=-34|"+
        "the phone=-71|the pictures=89|the program=-321|the question=-96|the rest=51|the river=-70|the screen=54|the second=110|the server=-71|the set=-33|"+
        "the site=50|the sky=89|the sound=58|the space=7|the table=-146|the third=171|the time=92|the titles=342|the top=86|the total=108|the totals=511|"+
        "the trash=100|the us=140|the video=-34|the vpn=329|the wall=-29|the wedding=-283|the window=-281|the windows=170|the wine=-244|the wireless=77|"+
        "the wrong=142|their=-95|them=-28|them all=21|them in=94|then=-59|then do=137|then you=-98|there=-23|there $=34|there thats=-49|theres=-192|"+
        "theres another=24|these=-49|these $=43|these are=-59|they=-191|they change=-25|theyre=-138|theyre coming=-203|theyve=-150|thing=79|thing $=-98|"+
        "thing down=-188|thing i=106|thing where=280|thing wont=245|things=92|think $=-152|thinking=12|thinks=-33|third $=69|thirty seconds=23|this app=86|"+
        "this call=121|this car=102|this for=-342|this in=-90|this is=-179|this machine=128|this mean=-57|this month=89|this next=-70|this program=192|"+
        "this song=36|this thing=156|this week=50|this weekend=106|this years=30|those=-132|though=-27|though $=-111|thought=-202|three=-63|three hundred=-10|"+
        "throw=-13|throw this=156|thursday $=29|ticket=40|tiktok=192|till=33|time=36|time $=84|time in=32|time is=53|time please=258|time zone=311|timer=189|"+
        "times $=-48|times in=-7|timezone=293|tiny=35|tiny bit=330|tire=274|tires=128|titles=258|to=36|to $=-99|to all=25|to answer=48|to believe=-18|to buy=45|"+
        "to call=25|to crack=218|to do=-104|to download=-466|to eat=90|to end=-242|to get=15|to go=-27|to hear=33|to keep=-170|to know=68|to leave=-19|"+
        "to listen=288|to make=-75|to me=16|to my=26|to pay=217|to see=50|to seventy=-260|to tell=-89|to that=8|to this=-55|to wait=38|to where=102|"+
        "to write=-43|to you=26|to your=-33|today=181|today $=36|today and=-286|today i=146|todays the=-21|toilet=-68|told=-56|tomato=133|tomato a=9|"+
        "tomorrow=86|tomorrow $=39|toms=-59|tonight in=97|too=62|too bright=421|too cold=26|too fast=102|too old=-11|too small=475|took=-185|top=110|torch=-196|"+
        "total=74|totals=62|touching=-139|tough=-7|trace=108|track=129|track $=13|traffic=372|train=201|transaction=131|transfer=78|transition=142|"+
        "translate=172|trapped in=71|trash=220|travel=128|traveling=66|trial=-15|trick=131|tried=-142|trip=14|trivia=92|true $=164|true we=125|trump=106|"+
        "trust=-66|trust me=-64|try=76|try that=340|try to=-126|tuesday=58|tune=131|turn=107|turn around=-490|turn it=194|turn off=168|turn on=257|turn the=39|"+
        "turned=13|turning the=-99|tv $=27|tweet=609|twenty=38|twenty past=-23|twenty questions=77|twice $=-90|twitch=201|twitter=111|two=-27|two $=29|"+
        "two hours=80|two thousand=39|type=109|type $=89|type hello=137|typed=57|types=141|typing=381|u=62|uber=315|ugh=236|uh=-86|um=-7|umbrella=16|under=8|"+
        "under that=31|undo=459|unfreeze=77|uninstall=479|units=-154|unless=-143|unlimited=-22|unmute=237|unpack=228|unread=79|unwrap=-43|up=66|up $=75|up a=20|"+
        "up and=-238|up for=49|up some=49|up the=-61|up there=-6|up to=-15|up will=168|up your=-32|update=190|updates=213|upside=93|upside down=185|us=-102|"+
        "use=150|used to=-215|using=70|vacation=295|vacuum=141|vary=-88|version=183|very=-124|video $=203|view $=268|vinegar $=67|visa=212|vlc=198|voice=124|"+
        "voice from=114|volume=420|vpn=179|w2=45|wait=9|wait dont=66|wait the=-166|wait who=227|waiting=67|waiting room=75|walk=-57|wallpaper=47|walter=-56|"+
        "want=-66|want from=-98|want my=-23|want tea=-38|want that=-11|want this=121|wants=-103|war $=35|warehouse=-11|warm=-58|warmer=-92|was=-118|"+
        "was good=166|was having=-90|was nice=118|was that=-323|was trying=62|was your=106|washing=-103|wasnt=-146|watch=-40|watched=-38|watched it=-5|"+
        "watermark=162|wattage=160|way=-41|way i=-118|way it=165|way to=75|we=-304|we do=-13|we stopped=61|wearing=-187|weather=265|website $=112|wednesday=57|"+
        "wee=-10|wee $=-209|week=27|week $=61|weekdays=211|weekdays $=173|weird=171|welcome=-102|welcome to=-118|well=-233|went=-56|were=-113|were done=160|"+
        "were i=214|were the=21|were you=121|weve=-276|what=141|what $=-267|what a=-172|what are=44|what do=-16|what else=-61|what for=-14|what happened=-138|"+
        "what if=-110|what im=-67|what is=39|what kind=19|what matters=-89|what the=-25|what time=149|what was=193|what you=-60|whatever is=224|whatevers=27|"+
        "whats=118|whats a=141|whats in=-57|whats the=64|whats up=-164|whats wrong=-292|whats your=103|whatsapp=253|when=158|when $=-88|when im=106|when is=178|"+
        "when the=-220|when was=156|when will=95|when you=-84|when youre=77|where=97|where $=-154|where does=-14|where i=7|where is=92|where it=-261|"+
        "where would=24|whered=152|wheres my=140|wheres the=-165|which is=-109|which of=-141|while=13|whisper=67|who=-15|who $=-155|who built=66|who is=34|"+
        "who keeps=-81|who left=-49|who made=327|who sent=-75|who was=23|who won=137|who would=89|whoever=-41|whole things=166|whos your=8|why=-28|why $=-72|"+
        "why is=276|why not=-34|why would=-103|whys=19|wi=59|wi fi=109|wife $=-96|wifi=413|will=-9|will $=-96|will i=117|will it=51|will somebody=-19|"+
        "will take=71|will the=86|will you=42|win=31|window=229|window $=25|window i=236|window it=-196|windows=165|windows and=-128|with=12|with me=-43|"+
        "with you=74|with your=-66|without=-58|without even=452|without me=-25|witness=-15|wont=56|word=149|working=194|works=-25|world=102|world war=73|"+
        "would=16|would be=12|would i=111|would like=154|would you=210|wouldnt=-47|wound $=-108|wow=-26|wrench=-108|write=102|wrong=139|wrong $=-129|"+
        "wrong its=70|wuthering=170|wuthering heights=19|ya=-64|yeah=-126|yeah $=-127|yeah come=88|year=-9|year $=52|years=-60|years $=14|yelling=14|"+
        "yelling at=93|yellow=56|yep $=-40|yep do=107|yes=8|yes $=-101|yes i=-22|yes to=325|yesterday=162|yesterdays=-119|yet=23|you=-160|you $=15|you a=42|"+
        "you able=22|you and=-40|you are=64|you before=21|you believe=37|you closed=74|you do=-13|you doing=-15|you done=-61|you dream=451|you ever=126|"+
        "you for=30|you from=48|you froze=187|you get=-27|you had=40|you have=7|you hear=-166|you just=268|you know=-50|you later=86|you look=62|you make=-12|"+
        "you mean=-290|you mind=-107|you missed=181|you my=-34|you need=-103|you on=-129|you prefer=57|you rather=86|you said=112|you say=11|you see=23|"+
        "you talk=84|you there=104|you think=49|you to=55|you tomorrow=105|you up=186|you want=-266|you wearing=-13|you were=218|you work=110|youd=-424|"+
        "youll=-222|your=-211|your day=225|your favorite=294|your hands=-145|your head=170|your name=193|your opinion=180|your phone=-37|your take=50|"+
        "youre=-259|youre a=121|youre funny=324|youre going=-59|youre there=39|yours=-163|yourself=-56|youtube=123|youtube $=94|youve=-236|z=263|zip=315|"+
        "zoom=360";
}
