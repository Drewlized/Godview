# Windows PowerShell. Builds three tiny made-up programs: a starter like Discord's, an OBS that hides
# near the clock, and a Steam whose window belongs to its helper.
param([string]$Update,[string]$Obs,[string]$Steam,[string]$Helper)
$ErrorActionPreference='Stop'
$use=@{OutputType='WindowsApplication';ReferencedAssemblies='System.Windows.Forms','System.Drawing','System'}
Add-Type @use -OutputAssembly $Update -TypeDefinition @'
using System;using System.Diagnostics;using System.IO;using System.Linq;
static class P{static void Main(string[] a){
 string here=AppDomain.CurrentDomain.BaseDirectory;
 File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("APP_TRIAL_OUT"),"starter.log"),string.Join(" ",a)+"\n");
 if(a.Length!=2||a[0]!="--processStart")return;
 string best=Directory.GetDirectories(here,"app-*").OrderByDescending(d=>new Version(Path.GetFileName(d).Substring(4))).First();
 Process.Start(new ProcessStartInfo(Path.Combine(best,a[1])){UseShellExecute=false,WorkingDirectory=best});}}
'@
Add-Type @use -OutputAssembly $Obs -TypeDefinition @'
using System;using System.IO;using System.Threading;using System.Windows.Forms;
static class P{[STAThread]static void Main(){
 string o=Environment.GetEnvironmentVariable("APP_TRIAL_OUT");bool first;
 using(var m=new Mutex(true,"MadeUpObs",out first)){
  File.AppendAllText(Path.Combine(o,"obs.log"),first?"start\n":"second\n");
  if(!first){MessageBox.Show("OBS is already running!","OBS is already running!");return;}
  var f=new Form{Text="Made-up studio",Width=500,Height=300};
  var t=new System.Windows.Forms.Timer{Interval=100};
  t.Tick+=delegate{var p=Path.Combine(o,"obs.hide");if(File.Exists(p)){File.Delete(p);f.Hide();}};t.Start();
  Application.Run(f);}}}
'@
Add-Type @use -OutputAssembly $Helper -TypeDefinition @'
using System;using System.Windows.Forms;
static class P{[STAThread]static void Main(){Application.Run(new Form{Text="Library of games",Width=520,Height=320});}}
'@
Add-Type @use -OutputAssembly $Steam -TypeDefinition @'
using System;using System.Diagnostics;using System.IO;using System.Threading;
static class P{static void Main(){
 string h=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"bin\cef\cef.win64\steamwebhelper.exe");
 using(var p=Process.Start(new ProcessStartInfo(h){UseShellExecute=false}))p.WaitForExit();}}
'@
