using System.Diagnostics;
using System.Numerics;
using DrewOrbit;

static float Dot(float[] a,float[] b,int offset){
    var sum=Vector<float>.Zero;int i=0;
    for(;i<=a.Length-Vector<float>.Count;i+=Vector<float>.Count)
        sum+=new Vector<float>(a,i)*new Vector<float>(b,offset+i);
    float result=Vector.Sum(sum);
    for(;i<a.Length;i++)result+=a[i]*b[offset+i];
    return result;
}
static int Exact(float[] mic,float[] reference,float[] energy,float power,int end){
    float best=power*.25f;int selected=-1;
    for(int j=0;j<=end;j++){
        float norm=energy[j+mic.Length]-energy[j];
        if(norm<.000005f*mic.Length)continue;
        float corr=Dot(mic,reference,j);
        if(corr*corr<=norm*best)continue;
        best=corr*corr/norm;selected=j;
    }
    return selected;
}
var random=new Random(4567);
var reference=Enumerable.Range(0,10240).Select(_=>(float)(random.NextDouble()-.5)*.2f).ToArray();
var energy=new float[reference.Length+1];
for(int i=0;i<reference.Length;i++)energy[i+1]=energy[i]+reference[i]*reference[i];
float[] Make(int offset,float noise)=>Enumerable.Range(0,512).Select(i=>reference[offset+i]+(float)(random.NextDouble()-.5)*noise).ToArray();
int fallback=0;
foreach(int offset in new[]{0,1,137,4096,9728})foreach(float noise in new[]{0f,.02f,.5f}){
    var mic=Make(offset,noise);float power=Dot(mic,mic,0);
    int expected=Exact(mic,reference,energy,power,reference.Length-mic.Length);
    int? found=WideCorrelation.Find(mic,reference,energy,power,0,reference.Length-mic.Length,.5f);
    if(found==null)fallback++;
    else if(found!=expected)throw new Exception($"Mismatch at {offset}: {found} != {expected}");
}
var duplicate=(float[])reference.Clone();
Array.Copy(duplicate,0,duplicate,6000,512);
var duplicateEnergy=new float[duplicate.Length+1];
for(int i=0;i<duplicate.Length;i++)duplicateEnergy[i+1]=duplicateEnergy[i]+duplicate[i]*duplicate[i];
var repeated=duplicate[..512];
if(WideCorrelation.Find(repeated,duplicate,duplicateEnergy,Dot(repeated,repeated,0),0,duplicate.Length-512,.5f)!=null)
    throw new Exception("Equal candidates must use the exact scan.");
var unrelated=Enumerable.Range(0,512).Select(_=>(float)(random.NextDouble()-.5)*.2f).ToArray();
var none=WideCorrelation.Find(unrelated,reference,energy,Dot(unrelated,unrelated,0),0,reference.Length-512,.5f);
if(none is >=0)throw new Exception("Unrelated audio selected a match.");
if(WideCorrelation.Find(repeated,reference,energy,1,0,100,.5f)!=null)
    throw new Exception("Short search must use the exact scan.");
var sample=Make(4096,.02f);float p=Dot(sample,sample,0);int end=reference.Length-sample.Length;
_ = Exact(sample,reference,energy,p,end);
_ = WideCorrelation.Find(sample,reference,energy,p,0,end,.5f);
const int iterations=12;
var watch=Stopwatch.StartNew();
for(int i=0;i<iterations;i++)_ = Exact(sample,reference,energy,p,end);
watch.Stop();double exactMs=watch.Elapsed.TotalMilliseconds/iterations;
watch.Restart();
for(int i=0;i<iterations;i++)_ = WideCorrelation.Find(sample,reference,energy,p,0,end,.5f);
watch.Stop();double fastMs=watch.Elapsed.TotalMilliseconds/iterations;
Console.WriteLine($"PASS 18 correlation cases, {fallback} exact fallbacks in offset cases; SIMD lanes {Vector<float>.Count}; exact {exactMs:F2} ms, wide {fastMs:F2} ms");
