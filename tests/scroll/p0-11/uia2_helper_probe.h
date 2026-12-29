// Included only by the disposable native test executable. Fixed-size,
// single-flight IPC; no text, credentials, arbitrary selectors or input API.
// Same-user fixture containment, NOT a security sandbox.
#include <algorithm>
#include <array>
#include <chrono>
#include <psapi.h>
using Clock=std::chrono::steady_clock;
static double Ms(Clock::time_point from){return std::chrono::duration<double,std::milli>(Clock::now()-from).count();}
struct OwnedChild{
    Handle job,process;
    DWORD pid=0;
    bool Start(const wchar_t* mode,const std::wstring& map){
        job.h=CreateJobObjectW(nullptr,nullptr);
        if(!job.h)return false;
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION limit{};
        limit.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if(!SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&limit,sizeof(limit)))return false;
        wchar_t exe[32768]{};
        DWORD n=GetModuleFileNameW(nullptr,exe,32768);
        if(!n||n>=32768)return false;
        std::wstring command=L"\""+std::wstring(exe)+L"\" "+mode+L" \""+map+L"\"";
        STARTUPINFOW si{};si.cb=sizeof(si);PROCESS_INFORMATION pi{};
        if(!CreateProcessW(exe,command.data(),nullptr,nullptr,FALSE,CREATE_SUSPENDED|CREATE_NO_WINDOW,
            nullptr,nullptr,&si,&pi))return false;
        process.h=pi.hProcess;pid=pi.dwProcessId;
        Handle thread(pi.hThread);
        if(!AssignProcessToJobObject(job.h,process.h)){
            TerminateProcess(process.h,1);WaitForSingleObject(process.h,3000);return false;
        }
        return ResumeThread(thread.h)!=static_cast<DWORD>(-1);
    }
    bool Retire(){
        if(!process.h)return true;
        if(WaitForSingleObject(process.h,0)==WAIT_TIMEOUT){
            if(!TerminateJobObject(job.h,1))return false;
        }
        return WaitForSingleObject(process.h,5000)==WAIT_OBJECT_0;
    }
};
struct alignas(8) HelperWire{
    LONG version;
    LONG64 hwnd;
    DWORD pid;
    LONG generation,request,operation;
    LONG responseGeneration,responseRequest,responseOperation;
    LONG hr,matched;
};
static constexpr LONG WireVersion=1;
static constexpr LONG Ping=1,Read=2,Exit=3,Crash=4,ReadCached=5;
static bool NewReadClient(ComPtr<IUIAutomation2>& client){
    return SUCCEEDED(CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(client.GetAddressOf())))&&
        SUCCEEDED(client->put_AutoSetFocus(FALSE))&&
        SUCCEEDED(client->put_ConnectionTimeout(2000))&&SUCCEEDED(client->put_TransactionTimeout(20000));
}
static bool ReadOwned(IUIAutomation2* client,HWND hwnd,DWORD expected,HRESULT& hr){
    DWORD actual=0;GetWindowThreadProcessId(hwnd,&actual);
    wchar_t klass[80]{};
    if(!expected||actual!=expected||GetClassNameW(hwnd,klass,80)<=0||wcscmp(klass,L"P011DelayProvider")!=0){
        hr=E_ACCESSDENIED;return false;
    }
    ComPtr<IUIAutomationElement> element;
    hr=client->ElementFromHandle(hwnd,element.GetAddressOf());
    if(FAILED(hr)||!element)return false;
    bool match=Name(element.Get(),hr);
    GetWindowThreadProcessId(hwnd,&actual);
    return match&&actual==expected;
}
static bool OwnedCache(IUIAutomation2* client,AutomationElementMode mode,ComPtr<IUIAutomationCacheRequest>& cache){
    return SUCCEEDED(client->CreateCacheRequest(cache.GetAddressOf()))&&
        SUCCEEDED(cache->put_TreeScope(TreeScope_Element))&&
        SUCCEEDED(cache->put_AutomationElementMode(mode))&&
        SUCCEEDED(cache->AddProperty(UIA_NamePropertyId));
}
static bool ReadOwnedCached(IUIAutomation2* client,IUIAutomationCacheRequest* cache,HWND hwnd,DWORD expected,HRESULT& hr){
    DWORD actual=0;GetWindowThreadProcessId(hwnd,&actual);
    wchar_t klass[80]{};
    if(!expected||actual!=expected||GetClassNameW(hwnd,klass,80)<=0||wcscmp(klass,L"P011DelayProvider")!=0){
        hr=E_ACCESSDENIED;return false;
    }
    ComPtr<IUIAutomationElement> element;
    hr=client->ElementFromHandleBuildCache(hwnd,cache,element.GetAddressOf());
    if(FAILED(hr)||!element)return false;
    VARIANT value;VariantInit(&value);
    hr=element->GetCachedPropertyValueEx(UIA_NamePropertyId,TRUE,&value);
    bool match=SUCCEEDED(hr)&&value.vt==VT_BSTR&&value.bstrVal&&wcscmp(value.bstrVal,ProviderName)==0;
    VariantClear(&value);
    GetWindowThreadProcessId(hwnd,&actual);
    return match&&actual==expected;
}
static int HelperMain(const wchar_t* key){
    Handle map(OpenFileMappingW(FILE_MAP_ALL_ACCESS,FALSE,key));
    Handle request(OpenEventW(SYNCHRONIZE,FALSE,(std::wstring(key)+L"-request").c_str()));
    Handle response(OpenEventW(EVENT_MODIFY_STATE,FALSE,(std::wstring(key)+L"-response").c_str()));
    if(!map.h||!request.h||!response.h)return 30;
    auto* wire=static_cast<HelperWire*>(MapViewOfFile(map.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(HelperWire)));
    if(!wire)return 31;
    struct Unmap{void* p;~Unmap(){UnmapViewOfFile(p);}} mapped{wire};
    Apartment apt(COINIT_MULTITHREADED);
    ComPtr<IUIAutomation2> client;
    if(FAILED(apt.hr)||!NewReadClient(client)||wire->version!=WireVersion)return 32;
    ComPtr<IUIAutomationCacheRequest> cache;
    if(!OwnedCache(client.Get(),AutomationElementMode_None,cache))return 40;
    const HWND hwnd=reinterpret_cast<HWND>(wire->hwnd);
    const DWORD pid=wire->pid;
    const LONG generation=wire->generation;
    LONG previous=0;
    if(!SetEvent(response.h))return 33;
    for(int count=0;count<1536;count++){
        if(WaitForSingleObject(request.h,30000)!=WAIT_OBJECT_0)return 34;
        LONG id=wire->request,op=wire->operation;
        if(wire->version!=WireVersion||wire->generation!=generation||id<=previous||
            wire->hwnd!=reinterpret_cast<LONG64>(hwnd)||wire->pid!=pid)return 35;
        previous=id;
        if(op==Crash)return 36; // deterministic owned-child failure injection
        HRESULT hr=S_OK;bool matched=false;
        if(op==Read)matched=ReadOwned(client.Get(),hwnd,pid,hr);
        else if(op==ReadCached)matched=ReadOwnedCached(client.Get(),cache.Get(),hwnd,pid,hr);
        else if(op!=Ping&&op!=Exit)return 37;
        wire->responseGeneration=generation;wire->responseRequest=id;wire->responseOperation=op;
        wire->hr=hr;wire->matched=matched?1:0;
        if(!SetEvent(response.h))return 38;
        if(op==Exit)return 0;
    }
    return 39;
}
struct HelperSession{
    Handle mapping,request,response;
    OwnedChild child;
    HelperWire* wire=nullptr;
    LONG generation=0,sequence=0;
    bool pending=false,retired=false;
    ~HelperSession(){
        child.Retire();
        if(wire)UnmapViewOfFile(wire);
    }
    bool Start(const std::wstring& key,HWND hwnd,DWORD pid,LONG gen){
        generation=gen;
        mapping.h=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(HelperWire),key.c_str());
        if(!mapping.h||GetLastError()==ERROR_ALREADY_EXISTS)return false;
        request.h=CreateEventW(nullptr,FALSE,FALSE,(key+L"-request").c_str());
        if(!request.h||GetLastError()==ERROR_ALREADY_EXISTS)return false;
        response.h=CreateEventW(nullptr,FALSE,FALSE,(key+L"-response").c_str());
        if(!response.h||GetLastError()==ERROR_ALREADY_EXISTS)return false;
        wire=static_cast<HelperWire*>(MapViewOfFile(mapping.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(HelperWire)));
        if(!wire)return false;
        ZeroMemory(wire,sizeof(*wire));wire->version=WireVersion;wire->hwnd=reinterpret_cast<LONG64>(hwnd);
        wire->pid=pid;wire->generation=gen;
        auto started=Clock::now();
        if(!child.Start(L"--helper",key))return false;
        HANDLE handles[]={response.h,child.process.h};
        bool ready=WaitForMultipleObjects(2,handles,FALSE,8000)==WAIT_OBJECT_0;
        std::printf("HELPER_START generation=%ld ready=%d ms=%.3f\n",(long)gen,(int)ready,Ms(started));
        return ready;
    }
    bool Begin(LONG operation){
        if(retired||pending||sequence>=1534)return false;
        wire->request=++sequence;wire->operation=operation;
        pending=SetEvent(request.h)!=FALSE;
        return pending;
    }
    enum class Result{Accepted,Stale,Timeout,Exited,Invalid};
    Result Finish(LONG expectedGeneration,LONG operation,DWORD wait,bool requireMatch){
        if(!pending)return Result::Invalid;
        HANDLE handles[]={response.h,child.process.h};
        DWORD status=WaitForMultipleObjects(2,handles,FALSE,wait);
        if(status==WAIT_TIMEOUT){retired=true;return Result::Timeout;}
        pending=false;
        if(status==WAIT_OBJECT_0+1){retired=true;return Result::Exited;}
        if(status!=WAIT_OBJECT_0){retired=true;return Result::Invalid;}
        if(wire->responseGeneration!=expectedGeneration||expectedGeneration!=generation||
            wire->responseRequest!=sequence||wire->responseOperation!=operation){retired=true;return Result::Stale;}
        if(FAILED(wire->hr)||(requireMatch&&!wire->matched)){retired=true;return Result::Invalid;}
        return Result::Accepted;
    }
    bool Run(LONG op,bool match=false){
        return Begin(op)&&Finish(generation,op,5000,match)==Result::Accepted;
    }
};
static unsigned long long Cpu100ns(HANDLE process){
    FILETIME create{},exit{},kernel{},user{};
    if(!GetProcessTimes(process,&create,&exit,&kernel,&user))return 0;
    ULARGE_INTEGER k{},u{};k.LowPart=kernel.dwLowDateTime;k.HighPart=kernel.dwHighDateTime;
    u.LowPart=user.dwLowDateTime;u.HighPart=user.dwHighDateTime;return k.QuadPart+u.QuadPart;
}
static void Resources(const char* name,HANDLE process,unsigned long long startCpu){
    PROCESS_MEMORY_COUNTERS_EX counters{};counters.cb=sizeof(counters);
    if(!GetProcessMemoryInfo(process,reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&counters),sizeof(counters)))return;
    DWORD handles=0;GetProcessHandleCount(process,&handles);
    auto cpu=Cpu100ns(process);
    std::printf("HELPER_RESOURCES mode=%s cpu_ms=%.3f private_bytes=%llu working_bytes=%llu handles=%lu\n",
        name,cpu>=startCpu?(cpu-startCpu)/10000.0:-1.0,(unsigned long long)counters.PrivateUsage,
        (unsigned long long)counters.WorkingSetSize,(unsigned long)handles);
}
static bool HelperExperiment(){
    std::wstring key=L"Local\\P011Helper-"+std::to_wstring(GetCurrentProcessId())+L"-"+std::to_wstring(GetTickCount64());
    Handle map(CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(Shared),key.c_str()));
    if(!map.h||GetLastError()==ERROR_ALREADY_EXISTS)return false;
    Mapping memory(map.h);if(!memory.data)return false;
    auto* s=memory.data;ZeroMemory(s,sizeof(*s));
    OwnedChild provider;
    if(!provider.Start(L"--provider",key))return false;
    HWND hwnd=nullptr;auto start=Clock::now();
    while(Ms(start)<8000&&WaitForSingleObject(provider.process.h,0)==WAIT_TIMEOUT){
        hwnd=reinterpret_cast<HWND>(InterlockedCompareExchange64(&s->hwnd,0,0));
        if(hwnd)break;Sleep(10);
    }
    DWORD pid=0;GetWindowThreadProcessId(hwnd,&pid);
    if(!hwnd||pid!=provider.pid)return false;
    ComPtr<IUIAutomation2> direct;
    if(!NewReadClient(direct))return false;
    HRESULT hr=E_FAIL;
    if(!ReadOwned(direct.Get(),hwnd,pid,hr))return false;
    {
        HelperSession session;
        if(!session.Start(key+L"-one",hwnd,pid,1)||!session.Run(Read,true))return false;
        constexpr int N=100;
        std::array<std::array<double,N>,3> times{};
        auto parentCpu=Cpu100ns(GetCurrentProcess()),helperCpu=Cpu100ns(session.child.process.h);
        for(int i=0;i<N;i++){
            for(int j=0;j<3;j++){
                int mode=(i+j)%3;auto tick=Clock::now();
                bool ok=mode==0?ReadOwned(direct.Get(),hwnd,pid,hr):session.Run(mode==1?Read:Ping,mode==1);
                times[mode][i]=Ms(tick);
                if(!ok)return false;
            }
        }
        const char* names[]={"native-direct","native-helper","ipc-ping"};
        for(int mode=0;mode<3;mode++){
            auto& a=times[mode];std::sort(a.begin(),a.end());
            std::printf("HELPER_BENCH mode=%s n=%d median_ms=%.3f p95_ms=%.3f p99_ms=%.3f\n",
                names[mode],N,(a[49]+a[50])/2,a[94],a[98]);
        }
        Resources("parent-mixed-workload",GetCurrentProcess(),parentCpu);
        Resources("helper-read-and-ping",session.child.process.h,helperCpu);
        // Reject a reply from a now-obsolete generation. No provider data
        // leaves this process, and no stale result can authorize an action.
        if(!session.Begin(Read)||session.Finish(2,Read,5000,true)!=HelperSession::Result::Stale||!session.child.Retire())return false;
        std::puts("PASS helper obsolete-generation reply refused");
    }
    {
        HelperSession session;
        if(!session.Start(key+L"-crash",hwnd,pid,2)||!session.Begin(Crash)||
            session.Finish(2,Crash,5000,false)!=HelperSession::Result::Exited)return false;
        std::puts("PASS helper controlled crash detected");
    }
    {
        HelperSession session;
        if(!session.Start(key+L"-hung",hwnd,pid,3)||!session.Run(Read,true))return false;
        LONG beforeEnter=Load(&s->nameEnter),beforeExit=Load(&s->nameExit);
        InterlockedExchange(&s->nameDelay,3000);
        auto tick=Clock::now();
        if(!session.Begin(Read))return false;
        // Wait for real provider entry before starting a short cancellation
        // window; no arbitrary process termination or provider-side action.
        while(Load(&s->nameEnter)==beforeEnter&&Ms(tick)<2000)Sleep(5);
        if(Load(&s->nameEnter)==beforeEnter)return false;
        auto deadline=Clock::now();
        if(session.Finish(3,Read,200,false)!=HelperSession::Result::Timeout)return false;
        LONG exitAtTimeout=Load(&s->nameExit)-beforeExit;
        if(!session.child.Retire())return false;
        double retireMs=Ms(deadline);
        auto observe=Clock::now();
        while(Load(&s->nameExit)==beforeExit&&Ms(observe)<5000)Sleep(10);
        LONG lateExit=Load(&s->nameExit)-beforeExit;
        InterlockedExchange(&s->nameDelay,0);
        std::printf("HELPER_DEADLINE provider_enter=%ld exit_at_timeout=%ld late_exit=%ld timeout_and_retire_ms=%.3f\n",
            (long)(Load(&s->nameEnter)-beforeEnter),(long)exitAtTimeout,(long)lateExit,retireMs);
        if(exitAtTimeout!=0||lateExit<1)return false;
        std::puts("PASS helper deadline retirement; provider continued after client retirement");
    }
    {
        HelperSession session;
        if(!session.Start(key+L"-recover",hwnd,pid,4)||!session.Run(Read,true)||!session.Run(Exit))return false;
        if(WaitForSingleObject(session.child.process.h,5000)!=WAIT_OBJECT_0)return false;
        std::puts("PASS helper restart recovery with fresh generation");
    }
    {
        // Same exact fixture and property, fresh acquisition each operation.
        // Compare full reference, cache-only snapshot, and IPC transport.
        ComPtr<IUIAutomationCacheRequest> full,none;
        if(!OwnedCache(direct.Get(),AutomationElementMode_Full,full)||
           !OwnedCache(direct.Get(),AutomationElementMode_None,none))return false;
        HelperSession session;
        if(!session.Start(key+L"-cache",hwnd,pid,5)||
            !ReadOwnedCached(direct.Get(),full.Get(),hwnd,pid,hr)||
            !ReadOwnedCached(direct.Get(),none.Get(),hwnd,pid,hr)||
            !session.Run(ReadCached,true))return false;
        constexpr int N=120;
        std::array<std::array<double,N>,4> times{};
        // Balanced rotation plus reversal; same provider, no state changes.
        const int orders[8][4]={{0,1,2,3},{1,2,3,0},{2,3,0,1},{3,0,1,2},
            {3,2,1,0},{0,3,2,1},{1,0,3,2},{2,1,0,3}};
        for(int i=0;i<N;i++)for(int j=0;j<4;j++){
            int mode=orders[i%8][j];auto tick=Clock::now();
            bool ok=mode==0?ReadOwned(direct.Get(),hwnd,pid,hr):
                mode==1?ReadOwnedCached(direct.Get(),full.Get(),hwnd,pid,hr):
                mode==2?ReadOwnedCached(direct.Get(),none.Get(),hwnd,pid,hr):session.Run(ReadCached,true);
            times[mode][i]=Ms(tick);if(!ok)return false;
        }
        const char* names[]={"native-live","native-full-cache","native-none-cache","helper-none-cache"};
        for(int mode=0;mode<4;mode++){
            auto& a=times[mode];std::sort(a.begin(),a.end());
            std::printf("NATIVE_CACHE_BENCH mode=%s n=%d median_ms=%.3f p95_ms=%.3f p99_ms=%.3f\n",
                names[mode],N,(a[59]+a[60])/2,a[113],a[118]);
        }
        // Sustained cache-only helper workload; no forced GC or resource
        // reclamation; independently verify each boolean fixture read.
        auto cpu=Cpu100ns(session.child.process.h);Resources("helper-before-1000",session.child.process.h,cpu);
        std::array<double,1000> sustained{};
        for(int i=0;i<1000;i++){
            auto tick=Clock::now();if(!session.Run(ReadCached,true))return false;
            sustained[i]=Ms(tick);
            if((i+1)%250==0){
                std::printf("HELPER_CHECKPOINT reads=%d\n",i+1);
                Resources("helper-sustained",session.child.process.h,cpu);
            }
        }
        std::sort(sustained.begin(),sustained.end());
        std::printf("HELPER_SUSTAINED n=1000 median_ms=%.3f p95_ms=%.3f p99_ms=%.3f max_ms=%.3f\n",
            (sustained[499]+sustained[500])/2,sustained[949],sustained[989],sustained[999]);
        Sleep(1000);Resources("helper-idle-after-1000",session.child.process.h,cpu);
        if(!session.Run(Exit)||WaitForSingleObject(session.child.process.h,5000)!=WAIT_OBJECT_0)return false;
        std::puts("PASS native cached reads and 1000 helper requests");
    }
    direct.Reset();
    PostMessageW(hwnd,WM_CLOSE,0,0);
    if(WaitForSingleObject(provider.process.h,5000)!=WAIT_OBJECT_0)return false;
    std::puts("PASS read-only helper comparison; no control patterns, native dispatch or production dependency");
    return true;
}
