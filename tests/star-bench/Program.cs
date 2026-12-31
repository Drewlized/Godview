using System.Diagnostics;using System.IO;using System.Windows.Media;using System.Windows.Media.Imaging;using DrewOrbit;
// Bench <folder> <designs> : times pictures and keeps the raw ones.
Thread run=new(Go);run.SetApartmentState(ApartmentState.STA);run.Start();run.Join();
void Go(){ if(args.Length>2)Gpu.StarTable=int.Parse(args[2]);
 string to=args[0];Directory.CreateDirectory(to);var want=args[1].Split(',').Select(int.Parse).ToArray();
 foreach(var (W,H) in new[]{(424,262),(238,153)})foreach(int d in want){
  using var gpu=new Gpu(W,H,false);var target=new WriteableBitmap(W,H,96,96,PixelFormats.Pbgra32,null);
  float[] V(float t,int s,float f)=>[t,s==1?.6f:s==3?.7f:0,s==1?1:0,s==2?1:0,s==3?1:0,0,16*d,f,W,H,0,1,0,0,0,0,.2f,-.3f,0,s==4?1:0];
  gpu.Render(target,V(1,0,1));var data=new byte[W*H*4];int n=0;
  using(var file=File.Create(Path.Combine(to,$"{d}-{W}.raw")))foreach(float t in new[]{7.3f,411.7f,20011.3f})for(int s=0;s<5;s++){gpu.Render(target,V(t,s,1));target.CopyPixels(data,W*4,0);file.Write(data);}
  var times=new List<double>();var w=Stopwatch.StartNew();
  while(times.Count<40 && w.Elapsed.TotalSeconds<2.2){var a=Stopwatch.GetTimestamp();gpu.Render(target,V(9+n*.02f,3,1));times.Add(Stopwatch.GetElapsedTime(a).TotalMilliseconds);n++;}
  times.Sort();Console.WriteLine($"{OrbLooks.All.First(o=>o.Design==d).Name,-11} {W}x{H} middle {times[times.Count/2]:0.0} ms  best {times[0]:0.0} ms  of {times.Count}");
 }}
