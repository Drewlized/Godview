using System;

namespace DrewOrbit;

internal enum StartNeed{Files,Space,Blocked,NoMicrophone,Unplugged,TooLoud,Memory,Large}
/// <summary>What the PC has. Sizes are in bytes and count only what is missing.</summary>
internal sealed record PcHas(long SpeechMissing,long AiMissing,bool SmallAi,long? FreeDisk,bool MicrophoneBlocked,int Microphones,bool Unplugged,bool TooLoud,int? FreeMemoryMiB,bool AiReady,bool LargeUnasked=false,bool FirstEver=false,bool Again=false);
/// <summary>One short line for the bar, one button, and the few words that the bar keeps.</summary>
internal sealed record StartLine(StartNeed Need,string Line,string Button,string Bar);

// Decides what to say at the start. No windows and no files, so the tests run it anywhere.
internal static class FirstStart
{
    const long Spare=1_000_000_000; // Unpacking needs room too.
    const int LowMiB=2048;
    /// <summary>The first thing that is missing, or null. The person never gets a list.</summary>
    internal static StartLine? Next(PcHas has,Func<StartNeed,bool> skip){
        long files=has.SpeechMissing+has.AiMissing;
        if(files>0){
            if(has.FreeDisk is long free && free<files+Spare){
                if(!skip(StartNeed.Space))return new(StartNeed.Space,$"I need {Size(files+Spare-free)} more free space on this drive for my files.","Free up space","I need more disk space");
            }else if(!skip(StartNeed.Files)){
                string ai=has.SmallAi?"my small AI":"my AI";
                return has.AiMissing==0?new(StartNeed.Files,$"I need my speech files ({Size(files)}) to hear you. You can type now.","Get them","I can’t hear you yet"):
                    has.SpeechMissing==0?new(StartNeed.Files,$"I need {ai} ({Size(files)}) to answer questions. Simple commands work now.","Get it","My AI model isn’t set up yet"):
                    new(StartNeed.Files,(has.FirstEver?"Hi, I’m Godview, and I do what you say. First I need ":"I need ")+$"my speech files and {ai} ({Size(files)})."+(has.FirstEver?"":" You can type simple commands now."),"Get them","I’m not set up yet");
            }
        }
        if(has.MicrophoneBlocked && !skip(StartNeed.Blocked))return new(StartNeed.Blocked,"Windows is blocking the microphone. "+AboutMe.Type,"Open that setting","Windows is blocking the microphone");
        if(!has.MicrophoneBlocked && has.Microphones==0 && !skip(StartNeed.NoMicrophone))return new(StartNeed.NoMicrophone,(has.Again?"Still no microphone. Check its plug. ":"I can’t find a microphone. Plug one in. ")+AboutMe.Type,"Look again","No microphone found");
        if(has.Unplugged && has.Microphones>0 && !skip(StartNeed.Unplugged))return new(StartNeed.Unplugged,"The microphone you chose is unplugged.","Use the Windows one","Your microphone is unplugged");
        if(has.TooLoud && !skip(StartNeed.TooLoud))return new(StartNeed.TooLoud,"Your microphone is too loud, so your words get distorted.","Turn it down","Your microphone is too loud");
        // For people whose very large model was used before it became a choice.
        if(has.LargeUnasked && !skip(StartNeed.Large))return new(StartNeed.Large,"My everyday AI answers everything now. The very large one is a choice under More.","Show me","The very large AI is resting");
        if(has.AiReady && has.FreeMemoryMiB is int memory && memory<LowMiB && !skip(StartNeed.Memory))
            return new(StartNeed.Memory,$"Only {memory/1024d:0.0} GB of memory is free, so my AI may be slow.","See what uses it","Little memory is free");
        return null;
    }
    // On 8 GB or less the everyday model leaves too little for anything else.
    internal static bool Small(long totalMemory)=>totalMemory>0 && totalMemory<9_000_000_000;
    internal static string Size(long bytes)=>bytes>=950_000_000?FormattableString.Invariant($"{bytes/1e9:0.0} GB"):$"{Math.Max(1,(int)Math.Round(bytes/1e6))} MB";
}
