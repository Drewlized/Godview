# Types requests about the microphone into the real app and reads the level from Windows itself.
# Usage: trial.py <app folder built with GodviewLocal=true>. Only for a disposable GitHub runner with a virtual sound device.
import json,sys,time
import psutil,level,lowtoken,app as gv
from app import check,near,windows,dump,prefs,saved,stop,launch,say
first=level.read();print(f"Before: {first:.1f}%");level.write(83.7);begin=level.read();print(f"Set for the test: {begin:.1f}%")
launch()
try:
    print("process",gv.pid,psutil.pid_exists(gv.pid),"administrator:",lowtoken.elevated(gv.pid),[w.Name for w in windows()])
    check(psutil.pid_exists(gv.pid) and not lowtoken.elevated(gv.pid),"the app runs, without administrator rights")
    check(near(level.read(),begin,.2),"starting the app changes nothing")
    low=say("my microphone is too loud");check(low<begin-10,"“my microphone is too loud” turns it down")
    check(near(say("put it back"),begin,.2),"“put it back” gives exactly the level from before")
    check(near(say("set my microphone to 40 percent"),40),"a level that is asked for is set")
    level.write(70);check(near(say("put it back"),70),"a level somebody chose since is left alone")
    a=say("turn my microphone down");b=say("turn my microphone down");check(b<a<70,"twice is lower than once")
    say("put it back");
    check(near(level.read(),a,.2),"“put it back” takes back the last one")
    check(near(say("what time is it"),a,.2),"another request changes nothing")
    # The other settings, read from the file that Godview keeps them in.
    say("talk quieter");check(saved("VoiceLoudness")==80,"“talk quieter” is saved")
    say("put it back");check(saved("VoiceLoudness")==100,"and put back")
    say("turn off animations");check(saved("Slow")==False,"“turn off animations” is about Windows, not about Godview")
    say("use the small AI");check(saved("Profile")=="Gaming" and saved("AiChosen")==True,"the small AI")
    say("put it back");check(saved("Profile")=="Balanced","and the everyday AI again")
    stop();had=json.loads(prefs.read_text("utf-8"));had.update(Profile="Maximum",Model="27B");prefs.write_text(json.dumps(had),"utf-8")
    launch()
    say("stop using the large model");check(saved("Profile")=="Balanced" and saved("LargeAi")==False,"the very large AI stops, also when it was the only one")
    say("put it back");check(saved("Profile")=="Balanced","going back to it needs a click")
    if gv.bad:dump()
finally:
    stop();level.write(first)
print("PASS" if not gv.bad else f"{gv.bad} FAILED");sys.exit(gv.bad)
