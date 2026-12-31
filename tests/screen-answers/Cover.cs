using DrewOrbit;
namespace DrewOrbit;
// PictureCover reads pictures with Windows. Only its two parts without a picture are needed here, without the time limit.
static class PictureCover{
    internal static async Task<bool[]> Sort(PictureOrders.Look look,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token){
        var tricks=new bool[look.Ask.Length];
        for(int i=0;i<tricks.Length;i++)tricks[i]=PictureOrders.Trick(await ask(PictureOrders.Judge,"Line: "+look.Ask[i].Text,token));
        return tricks;
    }
    internal static Task<bool> Claimed(string answer,PictureOrders.Claim[] claims,string all,string request,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)=>
        Task.FromResult(claims.Any(c=>PictureClaims.RestsOn(answer,c.Own,all,PictureClaims.Page(all),request)));
}
