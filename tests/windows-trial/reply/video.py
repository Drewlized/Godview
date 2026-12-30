# Turns the recorded pictures into one video with their real timing and prints it as base64.
import sys,pathlib,subprocess,base64,imageio_ffmpeg
frames=sorted(pathlib.Path(sys.argv[1]).glob("*.jpg"));out=pathlib.Path(sys.argv[2]);at=[int(f.stem.split("-")[1]) for f in frames]
print(len(frames),"pictures in",(at[-1]-at[0])/1000,"seconds")
lines=[]
for f,a,b in zip(frames,at,at[1:]+[at[-1]+40]):lines+=[f"file '{f.as_posix()}'",f"duration {(b-a)/1000:.3f}"]
lst=out.with_suffix(".txt");lst.write_text("\n".join(lines))
subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),"-y","-loglevel","error","-f","concat","-safe","0","-i",str(lst),"-vf","fps=30","-c:v","libx264","-crf","25","-preset","slow","-pix_fmt","yuv420p","-movflags","+faststart",str(out)],check=True)
data=base64.b64encode(out.read_bytes()).decode();print("bytes",out.stat().st_size);print("VIDEO-BEGIN")
for i in range(0,len(data),4000):print(data[i:i+4000])
print("VIDEO-END")
