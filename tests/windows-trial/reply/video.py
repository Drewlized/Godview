# Shortens the screen recording for reading in the log, and prints it as base64. Usage: video.py <ffmpeg> <raw> <out> <name>
import sys,pathlib,subprocess,base64,re
ff,raw,out,name=sys.argv[1:];out=pathlib.Path(out)
# How many different pictures a second the recording really holds.
seen=subprocess.run([ff,"-i",raw,"-vf","mpdecimate","-an","-f","null","-"],capture_output=True,text=True).stderr
print(name,"recording:",re.findall(r"Duration: ([\d:.]+)",seen)[:1],"different pictures:",(re.findall(r"frame= *(\d+)",seen) or ["?"])[-1])
subprocess.run([ff,"-y","-loglevel","error","-ss","4","-i",raw,"-c:v","libx264","-crf","24","-preset","slow","-pix_fmt","yuv420p","-movflags","+faststart",str(out)],check=True)
data=base64.b64encode(out.read_bytes()).decode();print("bytes",out.stat().st_size);print("FILE-BEGIN",name+".mp4")
for i in range(0,len(data),4000):print(data[i:i+4000])
print("FILE-END")
