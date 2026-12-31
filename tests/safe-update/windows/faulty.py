# Only for the tests: a version that passes the look beforehand and fails once it is installed. faulty.py <src folder>
import pathlib,sys
f=pathlib.Path(sys.argv[1])/"StartCheck.cs";s=f.read_text("utf-8")
a="        try{\n            await Task.Delay(1000);\n            var report=await Task.Run(()=>StartCheck.Hear(voice,true));\n"
assert s.count(a)==1
s=s.replace(a,'''        string fault=Environment.GetEnvironmentVariable("GODVIEW_TEST_FAULT")??"";
        if(fault=="crash")Environment.FailFast("made-up crash");
        if(fault=="hang")System.Threading.Thread.Sleep(Timeout.Infinite);
        if(fault=="later")_=Task.Run(async ()=>{while(!System.IO.File.Exists(file))await Task.Delay(50);await Task.Delay(6000);Environment.Exit(3);});
'''+a+'''            if(fault=="deaf")report=report with{Hears=false,Why="speech"};
''')
f.write_text(s,"utf-8")
