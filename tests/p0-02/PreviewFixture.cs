// The exact production preview handlers run against deterministic delayed playback.
sealed class PreviewFixture
{
    sealed class RoutedEventArgs {}
    sealed class Button { public string? Content,ToolTip; public bool IsEnabled=true; }
    sealed class Label { public string Text=""; }
    sealed class Voice
    {
        public static readonly string[] Voices=["A","B"];
        public static bool IsVoiceAvailable(string name)=>Voices.Contains(name,StringComparer.Ordinal);
        public string Selected="A";
        internal readonly List<TaskCompletionSource> Calls=[];
        public Task SpeakAsync(string text,Action<float> meter,CancellationToken token)
        {
            // Deliberately ignore cancellation to exercise late driver completion.
            var call=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Calls.Add(call);
            return call.Task;
        }
    }
    readonly Voice voice=new();
    readonly Button Sample=new();
    readonly Label VoiceStatus=new();
    CancellationTokenSource? preview;
    // PREVIEW
    internal static async Task Run(Action<bool,string> check)
    {
        var v=new PreviewFixture();
        var first=v.PreviewVoiceAsync();
        var retired=v.preview;
        check(v.Sample.Content=="Stop preview" && retired!=null,"preview starts and retains its own token");
        v.StopSample();
        v.voice.Selected="B";
        var second=v.PreviewVoiceAsync();
        var active=v.preview;
        v.voice.Calls[0].SetResult();
        await first;
        check(v.preview==active && v.Sample.Content=="Stop preview" &&
            v.VoiceStatus.Text=="Previewing B…","obsolete preview success cannot overwrite a new preview");
        v.voice.Calls[1].SetResult();
        await second;
        check(v.preview==null && v.Sample.Content=="Preview B" &&
            v.VoiceStatus.Text=="Preview completed.","current preview success restores selected voice button");
        var third=v.PreviewVoiceAsync();
        v.StopSample();
        var fourth=v.PreviewVoiceAsync();
        active=v.preview;
        v.voice.Calls[2].SetException(new IOException("obsolete driver failure"));
        await third;
        check(v.preview==active && v.Sample.Content=="Stop preview" &&
            v.VoiceStatus.Text=="Previewing B…","obsolete preview failure cannot overwrite a new preview");
        v.voice.Calls[3].SetException(new IOException("selected model missing"));
        await fourth;
        check(v.preview==null && v.Sample.Content=="Playback failed · try again" &&
            v.Sample.ToolTip=="selected model missing" && v.VoiceStatus.Text.Contains("selected model missing"),
            "current preview failure remains visible and retry is enabled");
        var retry=v.PreviewVoiceAsync();
        check(v.Sample.ToolTip==null && v.Sample.Content=="Stop preview","retry clears obsolete failure tooltip");
        await v.PreviewVoiceAsync(); // click the stop button while pending
        v.voice.Calls[4].SetResult();
        await retry;
        check(v.preview==null && v.Sample.Content=="Preview B" &&
            v.VoiceStatus.Text!="Preview completed.","stop does not report late playback success");
    }
}
