using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;

internal static class OnlineReal {
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(nint handle,int index,StringBuilder value,int length,out int needed);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint handle,out uint pid);
    static string PrivateDesktop(){
        var name=new StringBuilder(128);
        if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,256,out _) ||
            !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))
            throw new InvalidOperationException("Use Run.ps1 on a disposable test desktop.");
        return name.ToString();
    }
    static readonly string[] Cases=["normal","code","password","restored"];
    static async Task Drive(string[] args){
        if(PrivateDesktop()!=args[1])throw new Exception("Desktop changed");
        var handle=(nint)long.Parse(args[2]);
        var desktop=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"Godview.dll")).GetType("DrewOrbit.Desktop",true)!;
        MethodInfo Method(string name)=>desktop.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)??throw new MissingMethodException(name);
        var take=Method("SharedWindow").CreateDelegate<Func<nint,bool,CancellationToken,Task<string?>>>();
        foreach(var test in Cases){
            if(await Console.In.ReadLineAsync()!=test || GetWindowThreadProcessId(handle,out uint owner)==0 || owner!=uint.Parse(args[3]))
                throw new Exception("Fixture closed or changed");
            var root=AutomationElement.FromHandle(handle);
            var field=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"fixtureField"));
            if(field==null || field.Current.IsOffscreen || field.Current.IsPassword!=(test=="password") ||
                (test=="code" && field.Current.Name!="Verification code"))throw new Exception("Unexpected field for "+test);
            bool allow=test is "normal" or "restored";
            if((bool)Method("ShareableFields").Invoke(null,[handle,CancellationToken.None])! != allow)
                throw new Exception("Incorrect UIA eligibility for "+test);
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var image=await take(handle,false,stop.Token);
            if(allow && image==null)throw new Exception("No image returned for "+test);
            if(!allow && image!=null)throw new Exception("Unexpected image for "+test);
            if(image!=null){
                using var data=new MemoryStream(Convert.FromBase64String(image));
                using var frame=new System.Drawing.Bitmap(data);
                if(frame.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Jpeg.Guid || frame.Width<100 || frame.Height<100)
                    throw new Exception("Invalid frame");
            }
            Console.WriteLine(test+(allow?" JPEG":" blocked"));
        }
    }
    [STAThread] static int Main(string[] args){
        var desktop=PrivateDesktop();
        if(args.Length==4 && args[0]=="drive"){
            try{Drive(args).GetAwaiter().GetResult();return 0;}
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var stack=new StackPanel{Margin=new Thickness(24)};
        stack.Children.Add(new TextBlock{Text="Garden planning",FontSize=34});
        stack.Children.Add(new TextBlock{Text="Plant tulips in the courtyard",FontSize=24,Margin=new Thickness(0,22,0,24)});
        var slot=new ContentControl();
        stack.Children.Add(slot);
        var window=new Window{Title="Garden notes",Content=stack,Width=540,Height=300,Left=40,Top=40,Background=System.Windows.Media.Brushes.White};
        void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
        window.ContentRendered+=async (_,_)=>{
            using var child=new Process{StartInfo=new ProcessStartInfo(Environment.ProcessPath!){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                ArgumentList={"drive",desktop,new WindowInteropHelper(window).Handle.ToString(),Environment.ProcessId.ToString()}}};
            try{
                child.Start();
                var errors=child.StandardError.ReadToEndAsync();
                foreach(string test in Cases){
                    Control field=test=="password"?new PasswordBox():new TextBox();
                    field.Height=36;
                    AutomationProperties.SetName(field,test=="code"?"Verification code":"Entry");
                    AutomationProperties.SetAutomationId(field,"fixtureField");
                    slot.Content=field;
                    window.UpdateLayout();
                    await window.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    await Task.Delay(200);
                    await child.StandardInput.WriteLineAsync(test);
                    var reply=await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(18));
                    if(reply!=test+(test is "normal" or "restored"?" JPEG":" blocked"))
                        throw new Exception(test+" "+(reply??await errors));
                    Log("PASS window "+reply);
                }
                await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));
                if(child.ExitCode!=0)throw new Exception(await errors);
                Log("PASS all 4 offline picture checks");
                app.Shutdown(0);
            }catch(Exception e){
                Log("FAIL "+e);
                try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}
                app.Shutdown(1);
            }
        };
        return app.Run(window);
    }
}
