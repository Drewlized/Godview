using System.Collections.Generic;

namespace DrewOrbit;

partial class Popup
{
    static void RelayTests()
    {
        CompressedRelay();
        var relay=new PlaybackRelay();
        float[] envelope=[.09f,.42f,.16f,.34f,.04f,.29f,.13f,.53f,.08f,.26f,.45f,.17f,.31f,.11f,.28f,.07f,.39f,.14f];
        const uint self=11,copy=22,video=33;
        long now=0;
        Dictionary<uint,float> Tick(float own,float other,float music=.17f,uint me=self){
            var scan=new Dictionary<uint,float>{{me,own},{copy,other},{video,music},{0,other}};
            relay.Filter(scan,me,now);
            now+=200;
            return scan;
        }
        void Learn(int delay){
            relay.Reset();
            bool independent=true,warmup=true;
            Dictionary<uint,float> result=new();
            for(int i=0;i<envelope.Length;i++){
                float delayed=i<delay?0:envelope[i-delay]*.55f+(i%2==0 ? .001f : -.001f);
                float song=envelope[(i*5+2)%envelope.Length];
                result=Tick(envelope[i],delayed,song);
                independent&=result[video]==song && result[self]==envelope[i] && result[0]==delayed;
                if(i<delay+7)warmup&=result.ContainsKey(copy);
            }
            Is(independent && warmup,"relay keeps independent music, own and unknown peaks during learning "+delay);
            Is(!result.ContainsKey(copy),"delayed playback isolated by envelope "+delay);
        }
        Learn(2);
        Is(Tick(.15f,.85f).ContainsKey(copy),"relay process starts independent audio on this tick");
        Learn(1);
        now+=1000;
        Is(Tick(.22f,envelope[^1]*.55f).ContainsKey(copy),"late scan invalidates correlation");
        Learn(3);
        relay.Reset();
        Is(Tick(.22f,envelope[^3]*.55f).ContainsKey(copy),"rest clears relay history");
        Learn(2);
        Is(Tick(.22f,envelope[^2]*.55f,me:44).ContainsKey(copy),"self process changed");
        bool quiet=true,flat=true;
        relay.Reset();
        for(int i=1;i<envelope.Length;i++)
            quiet&=Tick(envelope[i]*.01f,envelope[i-1]*.5f).ContainsKey(copy);
        relay.Reset();
        for(int i=0;i<20;i++)flat&=Tick(.2f,.1f).ContainsKey(copy);
        Is(quiet && flat,"near silence and flat levels cannot establish relay identity");
        Learn(1);
        Tick(0,envelope[^1]*.55f);
        Is(Tick(0,.16f).ContainsKey(copy),"independent output after delayed speech remains visible");
    }
    static void CompressedRelay(){
        var relay=new PlaybackRelay();
        const uint me=10,monitor=20,browser=30,background=40;
        var outputs=new Dictionary<uint,int>{{me,0},{monitor,1},{browser,0},{background,2}};
        long now=0;
        Dictionary<uint,float> Tick(float a,float b){
            var scan=new Dictionary<uint,float>{{me,a},{monitor,b},{browser,.2f},{background,.22f}};
            relay.Filter(scan,me,now,outputs);
            now+=200;
            return scan;
        }
        for(int i=0;i<10;i++)Tick(0,i==5?.008f:0);
        // Adjacent meter samples from a compressed second output. The
        // strongest peak can be in the following observation.
        float[] spoken=[.35f,.088f,.32f,.25f,.16f,.077f,.19f,.24f,.32f,.11f,.013f,0];
        float[] copied=[.002f,.28f,.21f,.29f,.23f,.23f,.22f,.21f,.22f,.23f,.056f,.0004f];
        bool isolated=true;
        for(int i=0;i<spoken.Length;i++){
            var scan=Tick(spoken[i],copied[i]);
            isolated&=scan.GetValueOrDefault(monitor)<.01f && scan[browser]==.2f && scan[background]==.22f;
        }
        Is(isolated,"compressed relay excluded without suppressing video or independent output");
        Tick(0,0);Tick(0,0);
        Is(Tick(0,.25f).ContainsKey(monitor),"same program is independent after the reply");
        relay.Reset();
        outputs[monitor]=outputs[me];
        for(int i=0;i<10;i++)Tick(0,0);
        bool shared=true;
        for(int i=0;i<spoken.Length;i++){
            var scan=Tick(spoken[i],copied[i]);
            shared&=scan.GetValueOrDefault(monitor)<.01f && scan.ContainsKey(browser) && scan.ContainsKey(background);
        }
        Is(shared,"shared virtual endpoint preserves the independent source");
        Tick(0,0);Tick(0,0);
        Is(!Tick(.30f,.31f).ContainsKey(monitor) && !Tick(.32f,.24f).ContainsKey(monitor),
            "monitor return after a sentence break is still our own voice");
    }
}
