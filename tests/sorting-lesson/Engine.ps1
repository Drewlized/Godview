# Part of SpokenIntent.ps1 when ORBIT_TEST_ENGINE names a running engine. The imitation PC stays, so nothing real is touched.
# Only the sorting question goes to the real model. Its answer runs through all of Godview's own rules, and what would
# have been done is written down. ORBIT_TEST_LESSON=1: that engine was started with the lesson.
Set-Once 'Brain.cs' 'if(route)return SpokenProbe.Model("route:"' 'if(route){RealEngine();return await GenerateCore(null,prompt,null,stream,token,planner,true,localFrame,"4B",offlineOnly,windows,shape,"",sorting);} if(route)return SpokenProbe.Model("route:"'
Set-Once 'Brain.cs' '    async Task StartCore(' @'
    void RealEngine(){
        if(client!=null)return;
        lock(lifecycle){
            Profile="Manual";Model="4B";ActiveModel="4B";
            process=System.Diagnostics.Process.GetCurrentProcess();startup=Task.CompletedTask;
            if(Environment.GetEnvironmentVariable("ORBIT_TEST_LESSON")=="1"){SortingLesson.On=true;lesson=System.IO.File.Create("lesson-is-on");}
            client=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri(Environment.GetEnvironmentVariable("ORBIT_TEST_ENGINE")!),Timeout=TimeSpan.FromMinutes(2)};
            if(Environment.GetEnvironmentVariable("ORBIT_TEST_KEY") is {Length:>0} pass)client.DefaultRequestHeaders.Authorization=new("Bearer",pass);
        }
    }
    async Task StartCore(
'@.TrimEnd()
Set-Once 'Harness.cs' 'TickCount64+9000' 'TickCount64+60000'
# The router really answers here, so trying out other answers says nothing more.
Set-Once 'Harness.cs' 'if(verdictNow=="MODEL" && p.Want.Length==0)' 'if(false && verdictNow=="MODEL" && p.Want.Length==0)'
