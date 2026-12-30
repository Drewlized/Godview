// Which job a request becomes, from its words and the files that are chosen. Made-up names only.
using DrewOrbit;
int bad=0,all=0;
void Is(string words,string[]? chosen,string want,bool title=true){
    var p=CreativePlan.Make(words,chosen,title);
    string got=p==null?"-":p.Ask!=""?"ask":(p.Picture?.Kind.ToString()??p.Video!.Kind.ToString())+" "+string.Join(",",p.Files!);
    all++;if(got!=want){bad++;Console.WriteLine($"FAIL “{words}” [{(chosen==null?"no folder":string.Join(",",chosen))}]: {got}, wanted {want}");}
}
string[] none=[],cat=["cat.png"],film=["film.mp4"],two=["a.mp4","b.mov"],scene=["room.blend"],note=["note.txt"],net=[""];
Is("make this picture brighter",cat,"Brighter cat.png");
Is("make it brighter",cat,"Brighter cat.png");
Is("make it brighter",film,"-");
Is("make it brighter",none,"-");
Is("make it brighter",note,"-");
Is("make this picture brighter",none,"ask");
Is("make this picture brighter",note,"ask");
Is("make this picture brighter",net,"ask");
Is("make this picture brighter",["a.png","b.png"],"ask");
Is("make this picture brighter",null,"-");
Is("make it brighter",null,"-");
Is("remove the background from this picture",cat,"RemoveBackground cat.png");
Is("crop this picture to a square",cat,"CropSquare cat.png");
Is("make this video square",film,"Square film.mp4");
Is("make this video square",cat,"ask");
Is("make this video square",null,"-");
Is("cut the first 10 seconds",film,"CutStart film.mp4");
Is("mute this video",film,"-");
Is("join these two videos",two,"Join a.mp4,b.mov");
Is("join these two videos",film,"ask");
Is("join these two videos",["a.mp4","note.txt"],"ask");
Is("render this blender file",scene,"BlendPicture room.blend");
Is("render this blender file",film,"ask");
Is("make a 3D title saying Hello",null,"BlendTitle ");
Is("make a 3D title saying Hello",cat,"BlendTitle ");
// Another program may be meant, or Blender isn't there: only with its name.
Is("make a 3D title saying Hello",null,"-",false);
Is("make a 3D title in Blender saying Hello",null,"BlendTitle ",false);
Is("make a 3D title saying Hello with Blender",null,"BlendTitle ",false);
Is("in Blender, make a 3D title saying Hello",null,"BlendTitle ",false);
Is("make a 3D title saying Blender",null,"-",false);
Is("make this picture brighter",cat,"Brighter cat.png",false);
Is("render this blender file",scene,"BlendPicture room.blend",false);
Is("open this picture",cat,"-");
Is("delete this picture",cat,"-");
Is("don't make this picture brighter",cat,"-");
Is("make this picture brighter and send it to Anna",cat,"-");
// The sentences of the trial on Windows.
Is("Hey, can you make it black and white, please?",cat,"BlackAndWhite cat.png");
Is("Save this picture as a JPEG.",cat,"SaveAs cat.png");
Is("Cut the first two seconds.",film,"CutStart film.mp4");
Is("Render this Blender file.",scene,"BlendPicture room.blend");
Is("Make a turntable video of this Blender file.",scene,"BlendTurntable room.blend");
Is("Make this picture brighter and scrap that.",cat,"-");
Console.WriteLine($"{all-bad} of {all} checks passed");
return bad;
