using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>What a request for a picture, a video or a Blender file needs, decided from the words and the chosen files alone.</summary>
internal sealed record CreativePlan(CreativeRequest? Picture=null,VideoRequest? Video=null,string[]? Files=null,string Ask="")
{
    static bool Clip(string f)=>Path.GetExtension(f).ToLowerInvariant() is ".mp4" or ".mov" or ".m4v" or ".mkv" or ".webm" or ".avi" or ".wmv" or ".flv" or ".ts" or ".mts" or ".m2ts" or ".mpg" or ".mpeg" or ".ogv" or ".3gp";
    static bool Scene(string f)=>Path.GetExtension(f).Equals(".blend",StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Null: these jobs have nothing to do with it, and today's route goes on. Files is null when File Explorer is not in
    /// front. Then "this picture" can be anything on the screen, so only a job that needs no file is taken.
    /// Title is false when "make a 3D title" may well mean another program. Then Blender has to be named.
    /// </summary>
    internal static CreativePlan? Make(string request,IReadOnlyList<string>? chosen,bool title=true)
    {
        var video=VideoWords.Read(request);
        if(video?.Kind==VideoKind.BlendTitle)return title || video.Format=="blender"?new(Video:video,Files:[]):null;
        if(chosen==null)return null;
        if(CreativeWords.Read(request) is {} picture){
            if(chosen.Count==1 && ImageJobs.Takes(chosen[0]))return new(Picture:picture,Files:[chosen[0]]);
            // "Make it brighter" says nothing about a picture, so without one it means something else.
            if(picture.Named)return new(Ask:chosen.Count>1?"Choose just one picture in this folder, then ask again.":"Click the picture in this folder once, then ask again.");
        }
        if(video==null)return null;
        if(video.Kind==VideoKind.Join)return chosen.Count==2 && chosen.All(Clip)?new(Video:video,Files:[..chosen]):new(Ask:"Choose the two videos in this folder, then ask again.");
        if(chosen.Count==1 && (video.Blender?Scene(chosen[0]):Clip(chosen[0])))return new(Video:video,Files:[chosen[0]]);
        return new(Ask:video.Blender?"Click the Blender file in this folder once, then ask again.":"Click the video in this folder once, then ask again.");
    }
}
