namespace DrewOrbit;

// Says once that the model made room for another program, and when it must not move.
public partial class Popup
{
    void WatchCard(){
        // Someone is speaking, or an answer started before the end of the sentence.
        brain.Hearing=()=>heard.Length>0 && Now-seenAt<4000 || mode is 1 && !Live;
        brain.Listening=()=>Live && !standby;
        brain.SteppedAside+=()=>Dispatcher.BeginInvoke(()=>{
            if(mode is not (3 or 4))Caption(CardWatch.Notice);
            if(mode==0)UpdateIdle();
        });
    }
}
