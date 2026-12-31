namespace DrewOrbit;
internal static class TaskLanguage {
    /// <summary>What ends or holds a task, heard while the microphone is set to another language. SpokenSpanish knows the words.</summary>
    internal static string Normalize(string raw,string language){
        if(raw.Length>160 || raw.IndexOfAny(new[]{'"','“','”'})>=0 || !(language is "es" or "auto"))return raw;
        string means=AssistantAddress.Body(raw);
        return means is "stop" or "pause task" or "resume task" or "go back"?means:raw;
    }
}
