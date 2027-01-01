using System.Collections.Generic;

namespace DrewOrbit;

partial class Popup
{
    static void RelayTests()
    {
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
}
