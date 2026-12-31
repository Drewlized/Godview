param([string]$Lines,[string]$Out)
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $Out | Out-Null
$format=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
Add-Type -TypeDefinition @'
namespace Trial { using System; using System.IO; using System.Text;
public static class Sound {
    // Without the silence around it, and as loud as asked.
    public static byte[] Part(byte[] pcm,double loud){
        int n=pcm.Length/2,from=0,to=n-1;Func<int,int> at=k=>Math.Abs((int)BitConverter.ToInt16(pcm,k*2));
        while(from<to && at(from)<130)from++;while(to>from && at(to)<130)to--;
        from=Math.Max(0,from-800);to=Math.Min(n-1,to+1600);var part=new byte[(to-from+1)*2];
        for(int k=from;k<=to;k++){var two=BitConverter.GetBytes((short)(BitConverter.ToInt16(pcm,k*2)*loud));part[(k-from)*2]=two[0];part[(k-from)*2+1]=two[1];}
        return part;
    }
    public static void Save(string file,byte[] pcm){
        using(var w=new BinaryWriter(File.Create(file))){
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
            w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
        }
    }
} }
'@
$i=0
foreach($line in Get-Content $Lines -Encoding utf8){
    if(!$line -or $line[0] -eq '#'){continue}
    # "Open YouTube. [500] {40 Dinner is almost ready.}" is somebody else, 40 percent as loud.
    if($line -match '\{'){
        $all=New-Object System.IO.MemoryStream
        foreach($part in [regex]::Matches($line.Split('|')[0],'\[(\d+)\]|\{(\d+) ([^}]*)\}|[^\[{]+')){
            if($part.Groups[1].Success){$quiet=New-Object byte[] (32*[int]$part.Groups[1].Value);$all.Write($quiet,0,$quiet.Length);continue}
            $other=$part.Groups[2].Success;$text=$(if($other){$part.Groups[3].Value}else{$part.Value}).Trim();if(!$text){continue}
            $s=New-Object System.Speech.Synthesis.SpeechSynthesizer;$one=New-Object System.IO.MemoryStream
            $s.SelectVoice($(if([bool]($i%2) -ne $other){'Microsoft Zira Desktop'}else{'Microsoft David Desktop'}));$s.Rate=1
            $s.SetOutputToAudioStream($one,$format);$s.Speak($text);$s.Dispose()
            $sound=[Trial.Sound]::Part($one.ToArray(),$(if($other){[int]$part.Groups[2].Value/100}else{1}));$all.Write($sound,0,$sound.Length)
        }
        [Trial.Sound]::Save((Join-Path $Out ("{0:d3}.wav" -f $i)),$all.ToArray());$i++;continue
    }
    $s=New-Object System.Speech.Synthesis.SpeechSynthesizer
    $s.SelectVoice($(if($i%2){'Microsoft Zira Desktop'}else{'Microsoft David Desktop'}));$s.Rate=1
    $s.SetOutputToWaveFile((Join-Path $Out ("{0:d3}.wav" -f $i)),$format);
    # "[500]" is half a second in which the person thinks.
    $words=New-Object System.Speech.Synthesis.PromptBuilder
    foreach($part in [regex]::Split($line.Split('|')[0].Trim(),'\s*(\[\d+\])\s*')){
        if($part -match '^\[(\d+)\]$'){$words.AppendBreak([TimeSpan]::FromMilliseconds([int]$Matches[1]))}elseif($part){$words.AppendText($part)}
    }
    $s.Speak($words);$s.Dispose();$i++
}
