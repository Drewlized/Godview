namespace DrewOrbit;
// Plain reasons until the listening bar's own version joins. Delete this file then.
internal enum HearReason{NotSpeech,TooShort,NoWords,ReadingsDiffer,SoundedLikeMe}
public partial class Popup
{
    void NotHeard(HearReason reason,string? words=null){
        string why=reason switch{
            HearReason.NotSpeech=>"That didn’t sound like speech",HearReason.TooShort=>"That was too short to hear",
            HearReason.NoWords=>"I couldn’t make out any words",HearReason.ReadingsDiffer=>"I heard two different things",
            _=>"That sounded like my own voice"};
        Caption(string.IsNullOrWhiteSpace(words)?why:why+": “"+words.Trim().TrimEnd('.')+"”");
    }
    void MicrophoneTooLoud(){if(mode is 0 or 1 && heard=="" && session==null)Caption("Your microphone is too loud");}
}
