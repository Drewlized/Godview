using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
partial class Popup {
    // Retry only isolated, disputed finals. Never dispatch text from truncated audio.
    internal static bool HasSteadyTail(float[] pcm){
        if(pcm.Length is <28800 or >64000)return false;
        double min=1,max=0,peak=0;
        int changes=0;
        for(int offset=pcm.Length-16000;offset>=0;offset-=320){
            double sum=0;
            for(int j=0;j<320;j++){
                float x=pcm[offset+j];
                if(!float.IsFinite(x))return false;
                sum+=x*x;
            }
            peak=Math.Max(peak,Math.Sqrt(sum/320));
        }
        for(int i=pcm.Length-16000;i<pcm.Length;i+=320){
            double sum=0;
            for(int j=i;j<i+320;j++){
                float x=pcm[j];
                if(!float.IsFinite(x))return false;
                sum+=x*x;
                if(j>i && (x<0)!=(pcm[j-1]<0))changes++;
            }
            double rms=Math.Sqrt(sum/320);
            min=Math.Min(min,rms);max=Math.Max(max,rms);
        }
        return min>.004 && max<.065 && max<1.25*min && changes>5300 && peak>max*1.5;
    }
    async Task<bool> RetryInterruption(string first,string final,float[] pcm,CancellationTokenSource owner,int epoch,CancellationToken token){
        if(voice.Language!="en" || voice.WhisperModel!="default" || mode!=2 || pausedTask!=null ||
           possibleStop!=null || !StillOwned(owner,epoch,token) || IsEcho(first) || IsEcho(final))return false;
        string a=LivePlanner.Key(first),b=LivePlanner.Key(final);
        if(a==b || !Regex.IsMatch(a,@"^[a-z]+(?: [a-z]+)?$") || !Regex.IsMatch(b,@"^[a-z]+(?: [a-z]+)?$") ||
           Regex.IsMatch(a+" "+b,@"\b(no|never|not|dont|keep|continue|resume|type|write|play|search|find|open|click|press|select)\b") ||
           !HasSteadyTail(pcm))return false;
        var guard=pausedTask=new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token,owner.Token);
        limit.CancelAfter(1500);
        try{
            var confirmed=await voice.Whisper(pcm[..^16000],limit.Token).WaitAsync(limit.Token);
            if(!StillOwned(owner,epoch,token) || guard!=pausedTask || mode!=2 || possibleStop!=null)return true;
            if(!limit.IsCancellationRequested && !IsEcho(confirmed) && LivePlanner.Key(confirmed) is "stop" or "cancel"){
                Flow(phrase,"local interruption confirmed on stationary tail");
                Cancel(this,new());return true;
            }
        }catch(Exception ex){Flow(phrase,"noise retry "+ex.GetType().Name);}
        finally{
            if(guard==pausedTask){pausedTask=null;guard.TrySetResult();}
        }
        if(StillOwned(owner,epoch,token))Caption("I couldn't verify that short phrase. Please repeat.");
        return true;
    }
}
