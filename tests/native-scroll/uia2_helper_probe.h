// Included only by the disposable native test executable. Fixed-size,
// single-flight IPC; no text, credentials, arbitrary selectors or input API.
// Same-user fixture containment, NOT a security sandbox.
#include <algorithm>
#include <array>
#include <chrono>
#include <psapi.h>
#include <tlhelp32.h>
#include <cstdint>
#include <cstdlib>
#include <thread>
#include <string>
using Clock=std::chrono::steady_clock;
static double Ms(Clock::time_point from){return std::chrono::duration<double,std::milli>(Clock::now()-from).count();}
struct OwnedChild{
    Handle job,process;
    DWORD pid=0;
    bool assigned=false,closing=false,confirmed=false,attemptedRetirement=false;
    Handle completionPort;
    std::array<Handle,16> descendants{};
    size_t descendantCount=0;
    bool TrackDescendant(DWORD id){
        // A bare PID is only a lookup hint. Retain a live process handle and
        // prove exact membership in this job before counting the descendant.
        if(!id)return false;
        if(id==pid)return true;
        for(size_t i=0;i<descendantCount;i++)
            if(GetProcessId(descendants[i].h)==id)return true;
        if(!job.h||descendantCount==descendants.size())return false;
        Handle observed(OpenProcess(SYNCHRONIZE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,id));
        BOOL member=FALSE;
        if(!observed.h||GetProcessId(observed.h)!=id||
            !IsProcessInJob(observed.h,job.h,&member)||!member||
            WaitForSingleObject(observed.h,0)!=WAIT_TIMEOUT)return false;
        descendants[descendantCount++].h=observed.h;observed.h=nullptr;
        return true;
    }
    bool Accounting(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION& info){
        return job.h&&QueryInformationJobObject(job.h,JobObjectBasicAccountingInformation,
            &info,sizeof(info),nullptr)!=FALSE;
    }
    bool TrackActiveMembers(){
        // The PID list is an enumeration hint only. Every PID must be converted
        // immediately into a retained handle and verified against this exact job.
        struct alignas(ULONG_PTR) IdList{DWORD assigned,returned;ULONG_PTR ids[32];} list{};
        if(!job.h||!QueryInformationJobObject(job.h,JobObjectBasicProcessIdList,&list,sizeof(list),nullptr)||
            list.returned>32||list.assigned!=list.returned)return false;
        for(DWORD i=0;i<list.returned;i++){
            DWORD id=static_cast<DWORD>(list.ids[i]);
            if(id!=pid&&!TrackDescendant(id))return false;
        }
        return true;
    }
    void ObserveMembers(const char* stage){
        struct alignas(ULONG_PTR) IdList{DWORD assigned,returned;ULONG_PTR ids[32];} list{};
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info{};
        bool account=Accounting(info);
        BOOL listed=job.h&&QueryInformationJobObject(job.h,JobObjectBasicProcessIdList,&list,sizeof(list),nullptr);
        DWORD error=listed?0:GetLastError();
        bool tracked=TrackActiveMembers();
        std::printf("HELPER_JOB stage=%s root=%lu accounting=%d total=%lu active=%lu listed=%d assigned=%lu returned=%lu tracked=%d error=%lu\n",
            stage,(unsigned long)pid,(int)account,(unsigned long)info.TotalProcesses,
            (unsigned long)info.ActiveProcesses,(int)listed,(unsigned long)list.assigned,
            (unsigned long)list.returned,(int)tracked,(unsigned long)error);
        if(listed&&list.returned<=32)
            for(DWORD i=0;i<list.returned;i++)
                std::printf("HELPER_JOB_MEMBER stage=%s pid=%llu root=%d\n",
                    stage,static_cast<unsigned long long>(list.ids[i]),(int)(list.ids[i]==pid));
    }
    bool AllKnownExited(){
        if(process.h&&WaitForSingleObject(process.h,0)!=WAIT_OBJECT_0)return false;
        for(size_t i=0;i<descendantCount;i++)
            if(WaitForSingleObject(descendants[i].h,0)!=WAIT_OBJECT_0)return false;
        return true;
    }
    bool Start(const wchar_t* mode,const std::wstring& map){
        return StartCommand(std::wstring(mode)+L" \""+map+L"\"",nullptr,0);
    }
    bool StartCommand(const std::wstring& args,HANDLE* inherited,SIZE_T count,int fixtureFault=0){
        if(job.h||process.h||closing)return false;
        job.h=CreateJobObjectW(nullptr,nullptr);
        if(!job.h)return false;
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION limit{};
        limit.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if(!SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&limit,sizeof(limit)))return false;
        // Notifications are optional observations, never a retirement condition.
        if(fixtureFault!=3)completionPort.h=CreateIoCompletionPort(INVALID_HANDLE_VALUE,nullptr,0,1);
        if(completionPort.h){
            JOBOBJECT_ASSOCIATE_COMPLETION_PORT association{};
            association.CompletionKey=this;association.CompletionPort=completionPort.h;
            if(!SetInformationJobObject(job.h,JobObjectAssociateCompletionPortInformation,&association,sizeof(association))){
                CloseHandle(completionPort.h);completionPort.h=nullptr;
            }
        }
        wchar_t exe[32768]{};
        DWORD n=GetModuleFileNameW(nullptr,exe,32768);
        if(!n||n>=32768)return false;
        std::wstring command=L"\""+std::wstring(exe)+L"\" "+args;
        STARTUPINFOEXW si{};
        si.StartupInfo.cb=count?sizeof(si):sizeof(STARTUPINFOW);
        struct Attributes{
            LPPROC_THREAD_ATTRIBUTE_LIST list=nullptr;bool initialized=false;
            ~Attributes(){if(initialized)DeleteProcThreadAttributeList(list);if(list)HeapFree(GetProcessHeap(),0,list);}
        } attributes;
        if(count){
            SIZE_T bytes=0;
            InitializeProcThreadAttributeList(nullptr,1,0,&bytes);
            if(!bytes)return false;
            attributes.list=static_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(HeapAlloc(GetProcessHeap(),0,bytes));
            if(!attributes.list||!InitializeProcThreadAttributeList(attributes.list,1,0,&bytes))return false;
            attributes.initialized=true;
            if(!UpdateProcThreadAttribute(attributes.list,0,PROC_THREAD_ATTRIBUTE_HANDLE_LIST,inherited,
                count*sizeof(HANDLE),nullptr,nullptr))return false;
            si.lpAttributeList=attributes.list;
        }
        PROCESS_INFORMATION pi{};
        // These fixture children use explicit IPC exclusively. Do not
        // allocate a console host inside the measured job. Unexpected
        // members must still fail the exact accounting checks.
        DWORD flags=CREATE_SUSPENDED|DETACHED_PROCESS|(count?EXTENDED_STARTUPINFO_PRESENT:0);
        if(!CreateProcessW(exe,command.data(),nullptr,nullptr,count?TRUE:FALSE,flags,
            nullptr,nullptr,&si.StartupInfo,&pi))return false;
        process.h=pi.hProcess;pid=pi.dwProcessId;
        Handle thread(pi.hThread);
        if(!AssignProcessToJobObject(fixtureFault==1?nullptr:job.h,process.h)){
            Retire();return false;
        }
        assigned=true;
        ObserveMembers("assigned-suspended");
        if(ResumeThread(fixtureFault==2?nullptr:thread.h)==static_cast<DWORD>(-1)){
            Retire();return false;
        }
        return true;
    }
    bool Retire(DWORD budgetMs=5000,bool closeLastHandle=false,bool failTermination=false){
        if(confirmed)return true;
        if(!job.h&&!process.h){closing=true;confirmed=true;return true;}
        if(attemptedRetirement)return false; // no hidden second timeout budget
        closing=true;attemptedRetirement=true;
        auto started=Clock::now();
        auto deadline=started+std::chrono::milliseconds(budgetMs);
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info{};
        bool accounting=false,covered=false,requested=false;
        DWORD expected=0,error=0,notifications=0;
        if(budgetMs==0){
            std::puts("HELPER_RETIRE unresolved=deadline-before-request");return false;
        }
        // Acquire live descendant handles before termination. This list is
        // not historical proof; TotalProcesses must still equal our handles.
        ObserveMembers("pre-termination");
        expected=(assigned?1u:0u)+static_cast<DWORD>(descendantCount);
        accounting=Accounting(info);
        covered=accounting&&info.TotalProcesses==expected;
        if(!assigned&&process.h&&WaitForSingleObject(process.h,0)!=WAIT_OBJECT_0){
            requested=TerminateProcess(process.h,1)!=FALSE;
            if(!requested)error=GetLastError();
        }
        if(job.h&&closeLastHandle){
            // No work is in flight; all current and historical members must
            // already have exact retained handles before the final close.
            if(!covered)return false;
            if(!CloseHandle(job.h))return false;
            job.h=nullptr;requested=true;
        }else if(job.h&&(!accounting||info.ActiveProcesses!=0)){
            requested=TerminateJobObject(failTermination?nullptr:job.h,1)!=FALSE;
            if(!requested)error=GetLastError();
        }
        // Job notifications are identity-discovery hints only, never proof.
        // A bounded process-handle + historical-count check is authoritative.
        do{
            DWORD before=static_cast<DWORD>(descendantCount);
            if(completionPort.h){
                for(int n=0;n<64;n++){
                    DWORD message=0;ULONG_PTR key=0;LPOVERLAPPED value=nullptr;
                    if(!GetQueuedCompletionStatus(completionPort.h,&message,&key,&value,0))break;
                    if(key==reinterpret_cast<ULONG_PTR>(this)){
                        notifications++;
                        if(job.h&&(message==JOB_OBJECT_MSG_NEW_PROCESS||
                            message==JOB_OBJECT_MSG_EXIT_PROCESS||message==JOB_OBJECT_MSG_ABNORMAL_EXIT_PROCESS)){
                            DWORD id=static_cast<DWORD>(reinterpret_cast<ULONG_PTR>(value));
                            TrackDescendant(id); // failure leaves TotalProcesses > known handles
                        }
                        std::printf("HELPER_JOB_NOTIFICATION code=%lu value=%llu\n",
                            (unsigned long)message,static_cast<unsigned long long>(reinterpret_cast<ULONG_PTR>(value)));
                    }
                }
            }
            if(job.h)TrackActiveMembers(); // retry active PIDs; every accepted PID becomes a verified handle
            bool newDescendant=descendantCount>before;
            expected=(assigned?1u:0u)+static_cast<DWORD>(descendantCount);
            if(job.h){
                accounting=Accounting(info);
                covered=accounting&&info.TotalProcesses==expected;
            }
            // An admitted child can appear after the first termination request.
            // Re-terminate only when a new exact member was discovered.
            if(newDescendant&&job.h&&accounting&&info.ActiveProcesses!=0){
                if(TerminateJobObject(job.h,1))requested=true;
                else{
                    JOBOBJECT_BASIC_ACCOUNTING_INFORMATION after{};
                    if(!Accounting(after)||after.ActiveProcesses!=0)error=GetLastError();
                }
            }
            bool knownExited=AllKnownExited();
            bool empty=job.h?(accounting&&info.ActiveProcesses==0):closeLastHandle;
            if(Clock::now()<deadline&&knownExited&&covered&&empty&&error==0){
                confirmed=true;break;
            }
            if(Clock::now()>=deadline)break;
            Sleep(1);
        }while(true);
        std::printf("HELPER_RETIRE confirmed=%d requested=%d error=%lu known=%lu total=%lu active=%lu notifications=%lu elapsed_ms=%.3f close_last=%d\n",
            (int)confirmed,(int)requested,(unsigned long)error,(unsigned long)expected,
            (unsigned long)info.TotalProcesses,(unsigned long)info.ActiveProcesses,
            (unsigned long)notifications,Ms(started),(int)closeLastHandle);
        if(!confirmed){ObserveMembers("unresolved");std::puts("HELPER_RETIRE unresolved=identity-accounting-or-process-exit; no verified retirement");}
        return confirmed;
    }
};
struct alignas(8) HelperWire{
    LONG version,requestBytes;
    LONG64 hwnd;
    DWORD pid;
    LONG generation,request,operation;
    ULONGLONG attempt;
    LONG responseVersion,responseBytes,responseGeneration,responseRequest,responseOperation;
    ULONGLONG responseAttempt;
    LONG hr,matched;
    DWORD descendantPid;
};
static_assert(sizeof(HelperWire)<=128,"Bounded fixture schema");
static constexpr LONG WireVersion=2,MaxRequests=11000;
static constexpr LONG Ping=1,Read=2,Exit=3,Crash=4,ReadCached=5,Partial=6,WrongAttempt=7,BadFlag=8,SpawnDescendant=9,SpawnDescendantExit=10,SpawnDuringShutdown=11,SpawnQuickDescendant=12;
static ULONGLONG AttemptIdentity(LONG generation,LONG sequence){
    return (static_cast<ULONGLONG>(static_cast<DWORD>(generation))<<32)|static_cast<DWORD>(sequence);
}
static HANDLE ParseInherited(const wchar_t* arg){
    wchar_t* end=nullptr;
    unsigned long long raw=_wcstoui64(arg,&end,10);
    if(!raw||!end||*end||raw>UINTPTR_MAX)return nullptr;
    HANDLE value=reinterpret_cast<HANDLE>(static_cast<uintptr_t>(raw));
    DWORD flags=0;
    if(!GetHandleInformation(value,&flags)||!SetHandleInformation(value,HANDLE_FLAG_INHERIT,0))return nullptr;
    return value;
}
static bool DuplicateForChild(HANDLE from,DWORD access,Handle& to){
    return DuplicateHandle(GetCurrentProcess(),from,GetCurrentProcess(),&to.h,access,TRUE,0)!=FALSE;
}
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
static int HelperMain(const wchar_t* mapArg,const wchar_t* requestArg,const wchar_t* responseArg,bool retirementOnly=false){
    // Anonymous objects, inherited through an explicit three-handle list.
    Handle map(ParseInherited(mapArg)),request(ParseInherited(requestArg)),response(ParseInherited(responseArg));
    if(!map.h||!request.h||!response.h||map.h==request.h||map.h==response.h||request.h==response.h)return 30;
    auto* wire=static_cast<HelperWire*>(MapViewOfFile(map.h,FILE_MAP_READ|FILE_MAP_WRITE,0,0,sizeof(HelperWire)));
    if(!wire)return 31;
    struct Unmap{void* p;~Unmap(){UnmapViewOfFile(p);}} mapped{wire};
    Apartment apt(COINIT_MULTITHREADED);
    ComPtr<IUIAutomation2> client;
    if(FAILED(apt.hr)||wire->version!=WireVersion)return 32;
    ComPtr<IUIAutomationCacheRequest> cache;
    if(!retirementOnly&&(!NewReadClient(client)||!OwnedCache(client.Get(),AutomationElementMode_None,cache)))return 40;
    const HWND hwnd=reinterpret_cast<HWND>(wire->hwnd);
    const DWORD pid=wire->pid;
    const LONG generation=wire->generation;
    LONG previous=0;
    if(!SetEvent(response.h))return 33;
    for(int count=0;count<MaxRequests;count++){
        if(WaitForSingleObject(request.h,30000)!=WAIT_OBJECT_0)return 34;
        LONG id=wire->request,op=wire->operation;
        if(wire->version!=WireVersion||wire->requestBytes!=sizeof(HelperWire)||wire->generation!=generation||
            id<=previous||id>MaxRequests||wire->attempt!=AttemptIdentity(generation,id)||
            wire->hwnd!=reinterpret_cast<LONG64>(hwnd)||wire->pid!=pid)return 35;
        previous=id;
        if(retirementOnly&&(op==Read||op==ReadCached))return 43;
        if(op==Crash)return 36; // deterministic owned-child failure injection
        HRESULT hr=S_OK;bool matched=false;
        if(op==Read)matched=ReadOwned(client.Get(),hwnd,pid,hr);
        else if(op==ReadCached)matched=ReadOwnedCached(client.Get(),cache.Get(),hwnd,pid,hr);
        else if(op==SpawnDescendant||op==SpawnDescendantExit||op==SpawnDuringShutdown||op==SpawnQuickDescendant){
            // Test-only barrier: an admitted creation can outlive closed admission.
            if(op==SpawnDuringShutdown&&(!SetEvent(response.h)||WaitForSingleObject(request.h,5000)!=WAIT_OBJECT_0))return 42;
            wchar_t exe[32768]{};
            DWORD length=GetModuleFileNameW(nullptr,exe,32768);
            if(!length||length>=32768)hr=E_FAIL;
            else{
                // Quick-exit mode exercises a historical process whose PID is
                // unavailable if both the completion-port receipt is lost and
                // the process has already left the active-member list.
                const wchar_t* leaf=op==SpawnQuickDescendant?L"--retirement-leaf-fast":L"--retirement-leaf";
                std::wstring command=L"\""+std::wstring(exe)+L"\" "+leaf;
                STARTUPINFOW startup{};startup.cb=sizeof(startup);
                PROCESS_INFORMATION child{};
                if(!CreateProcessW(exe,command.data(),nullptr,nullptr,FALSE,DETACHED_PROCESS,
                    nullptr,nullptr,&startup,&child))hr=HRESULT_FROM_WIN32(GetLastError());
                else{
                    wire->descendantPid=child.dwProcessId;
                    matched=true;
                    CloseHandle(child.hThread);CloseHandle(child.hProcess);
                }
            }
        }
        else if(op!=Ping&&op!=Exit&&op!=Partial&&op!=WrongAttempt&&op!=BadFlag)return 37;
        // Controlled malformed responses, used only by this test executable.
        wire->responseVersion=WireVersion;wire->responseBytes=op==Partial?0:sizeof(HelperWire);
        wire->responseGeneration=generation;wire->responseRequest=id;wire->responseOperation=op;
        wire->responseAttempt=AttemptIdentity(generation,id)+(op==WrongAttempt?1:0);
        wire->hr=hr;wire->matched=op==BadFlag?2:(matched?1:0);
        if(!SetEvent(response.h))return 38;
        if(op==Exit||op==SpawnDescendantExit)return 0;
    }
    return 39;
}
struct HelperSession{
    Handle mapping,request,response;
    OwnedChild child;
    HelperWire* wire=nullptr;
    LONG generation=0,sequence=0,pendingOperation=0;
    const DWORD ownerThread=GetCurrentThreadId();
    Clock::time_point deadline{};
    bool pending=false,retired=false;
    bool IpcClosed() const{return !wire&&!mapping.h&&!request.h&&!response.h;}
    bool CloseIpc(){
        bool closed=true;
        if(wire){if(UnmapViewOfFile(wire))wire=nullptr;else closed=false;}
        for(Handle* h:{&mapping,&request,&response}){
            if(h->h){if(CloseHandle(h->h))h->h=nullptr;else closed=false;}
        }
        if(!closed)std::puts("HELPER_IPC close failed; unresolved");
        return closed&&IpcClosed();
    }
    bool Retire(DWORD budgetMs=5000,bool closeLastHandle=false){
        if(GetCurrentThreadId()!=ownerThread)return false;
        retired=true;
        // Last-handle close cannot be used if a creator request is pending.
        if(closeLastHandle&&pending)return false;
        if(!child.Retire(budgetMs,closeLastHandle))return false;
        pending=false;return CloseIpc();
    }
    ~HelperSession(){
        if(!Retire())std::puts("HELPER_IPC disposal with unresolved retirement; not a completion receipt");
        CloseIpc();
    }
    bool Start(HWND hwnd,DWORD pid,LONG gen,bool retirementOnly=false){
        if(GetCurrentThreadId()!=ownerThread||mapping.h||gen<=0)return false;
        generation=gen;
        mapping.h=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(HelperWire),nullptr);
        if(!mapping.h)return false;
        request.h=CreateEventW(nullptr,FALSE,FALSE,nullptr);
        if(!request.h)return false;
        response.h=CreateEventW(nullptr,FALSE,FALSE,nullptr);
        if(!response.h)return false;
        wire=static_cast<HelperWire*>(MapViewOfFile(mapping.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(HelperWire)));
        if(!wire)return false;
        ZeroMemory(wire,sizeof(*wire));wire->version=WireVersion;wire->requestBytes=sizeof(HelperWire);
        wire->hwnd=reinterpret_cast<LONG64>(hwnd);wire->pid=pid;wire->generation=gen;
        auto started=Clock::now();
        {
            Handle childMap,childRequest,childResponse;
            if(!DuplicateForChild(mapping.h,FILE_MAP_READ|FILE_MAP_WRITE,childMap)||
               !DuplicateForChild(request.h,SYNCHRONIZE,childRequest)||
               !DuplicateForChild(response.h,EVENT_MODIFY_STATE,childResponse))return false;
            HANDLE allowed[]={childMap.h,childRequest.h,childResponse.h};
            std::wstring args=retirementOnly?L"--helper-retirement-handles":L"--helper-handles";
            for(HANDLE value:allowed)args+=L" "+std::to_wstring(reinterpret_cast<uintptr_t>(value));
            if(!child.StartCommand(args,allowed,3))return false;
        } // Parent closes the temporary inheritable duplicates immediately.
        std::puts("HELPER_TRANSPORT anonymous_objects=3 inherited_allowlist=3 single_owner=1");

        HANDLE handles[]={response.h,child.process.h};
        bool ready=WaitForMultipleObjects(2,handles,FALSE,8000)==WAIT_OBJECT_0;
        std::printf("HELPER_START generation=%ld ready=%d ms=%.3f\n",(long)gen,(int)ready,Ms(started));
        child.ObserveMembers("ready");
        return ready;
    }
    bool Begin(LONG operation,DWORD budgetMs=5000){
        // Deliberately no queue. A second caller receives busy/refused;
        // only the owning thread may read/write the single shared slot.
        if(GetCurrentThreadId()!=ownerThread)return false;
        if(child.closing||retired||pending||!wire||sequence>=MaxRequests-1||budgetMs==0||budgetMs>5000||
            operation<Ping||operation>SpawnQuickDescendant)return false;
        deadline=Clock::now()+std::chrono::milliseconds(budgetMs);
        pendingOperation=operation;
        wire->request=++sequence;wire->operation=operation;wire->attempt=AttemptIdentity(generation,sequence);
        wire->responseVersion=0;wire->responseBytes=0;wire->responseAttempt=0;wire->descendantPid=0;
        pending=SetEvent(request.h)!=FALSE;
        if(!pending)retired=true;
        return pending;
    }
    enum class Result{Accepted,Stale,Timeout,Exited,Invalid};
    Result Finish(LONG expectedGeneration,LONG operation,DWORD wait,bool requireMatch){
        if(GetCurrentThreadId()!=ownerThread||!pending||retired||operation!=pendingOperation)return Result::Invalid;
        auto remaining=std::chrono::duration_cast<std::chrono::milliseconds>(deadline-Clock::now()).count();
        if(remaining<=0){retired=true;return Result::Timeout;}
        DWORD allowed=static_cast<DWORD>((std::min)(static_cast<long long>(wait),static_cast<long long>(remaining)));
        HANDLE handles[]={response.h,child.process.h};
        DWORD status=WaitForMultipleObjects(2,handles,FALSE,allowed);
        if(status==WAIT_TIMEOUT){retired=true;return Result::Timeout;}
        pending=false;
        if(status==WAIT_OBJECT_0+1){retired=true;return Result::Exited;}
        if(status!=WAIT_OBJECT_0){retired=true;return Result::Invalid;}
        if(Clock::now()>=deadline){retired=true;return Result::Timeout;}
        if(wire->responseVersion!=WireVersion||wire->responseBytes!=sizeof(HelperWire)||
            (wire->matched!=0&&wire->matched!=1)){retired=true;return Result::Invalid;}
        if(wire->responseGeneration!=expectedGeneration||expectedGeneration!=generation||
            wire->responseRequest!=sequence||wire->responseOperation!=operation||
            wire->responseAttempt!=AttemptIdentity(generation,sequence)){retired=true;return Result::Stale;}
        if(FAILED(wire->hr)||(requireMatch&&!wire->matched)){retired=true;return Result::Invalid;}
        if(operation==SpawnDescendant||operation==SpawnDescendantExit||operation==SpawnDuringShutdown||operation==SpawnQuickDescendant){
            if(!child.TrackDescendant(static_cast<DWORD>(wire->descendantPid))){retired=true;return Result::Invalid;}
            if(operation==SpawnDescendantExit)retired=true;
        }else if(operation==Exit)retired=true;
        return Result::Accepted;
    }
    bool Run(LONG op,bool match=false){
        return Begin(op)&&Finish(generation,op,5000,match)==Result::Accepted;
    }
};
static DWORD JobActiveProcesses(HANDLE job){
    JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info{};
    if(!job||!QueryInformationJobObject(job,JobObjectBasicAccountingInformation,&info,sizeof(info),nullptr))return 0;
    return info.ActiveProcesses;
}
static unsigned long long Cpu100ns(HANDLE process){
    FILETIME create{},exit{},kernel{},user{};
    if(!GetProcessTimes(process,&create,&exit,&kernel,&user))return 0;
    ULARGE_INTEGER k{},u{};k.LowPart=kernel.dwLowDateTime;k.HighPart=kernel.dwHighDateTime;
    u.LowPart=user.dwLowDateTime;u.HighPart=user.dwHighDateTime;return k.QuadPart+u.QuadPart;
}
static DWORD ThreadCountForOwnedProcess(DWORD pid){
    Handle snapshot(CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD,0));
    if(snapshot.h==INVALID_HANDLE_VALUE)return 0;
    THREADENTRY32 entry{};entry.dwSize=sizeof(entry);
    DWORD count=0;
    if(Thread32First(snapshot.h,&entry))do{if(entry.th32OwnerProcessID==pid)count++;}while(Thread32Next(snapshot.h,&entry));
    return count;
}
static void Resources(const char* name,HANDLE process,unsigned long long startCpu){
    PROCESS_MEMORY_COUNTERS_EX counters{};counters.cb=sizeof(counters);
    if(!GetProcessMemoryInfo(process,reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&counters),sizeof(counters)))return;
    DWORD handles=0;GetProcessHandleCount(process,&handles);
    auto cpu=Cpu100ns(process);
    std::printf("HELPER_RESOURCES mode=%s cpu_ms=%.3f private_bytes=%llu working_bytes=%llu handles=%lu threads=%lu\n",
        name,cpu>=startCpu?(cpu-startCpu)/10000.0:-1.0,(unsigned long long)counters.PrivateUsage,
        (unsigned long long)counters.WorkingSetSize,(unsigned long)handles,(unsigned long)ThreadCountForOwnedProcess(GetProcessId(process)));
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
    // Controlled leaf handles survive root exit. Keep every historical handle,
    // not merely the most recently returned descendant PID.
    for(LONG op:{SpawnDescendant,SpawnDescendantExit}){
        HelperSession session;
        LONG generation=50+op;
        if(!session.Start(hwnd,pid,generation,true)||!session.Run(SpawnDescendant,true)||!session.Run(op,true))return false;
        session.child.ObserveMembers("two-leaves");
        if(session.child.descendantCount!=2)return false;
        bool rootExited=op==SpawnDescendantExit;
        if(rootExited&&WaitForSingleObject(session.child.process.h,5000)!=WAIT_OBJECT_0)return false;
        auto retiredAt=Clock::now();
        if(!session.Retire()||!session.child.AllKnownExited()||!session.IpcClosed()||session.Begin(Ping))return false;
        if(WaitForSingleObject(provider.process.h,0)!=WAIT_TIMEOUT)return false;
        std::printf("PASS helper descendant retirement mode=%s generations=2 elapsed_ms=%.3f unrelated_provider_alive=1\n",
            rootExited?"root-exited":"root-live",Ms(retiredAt));
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,70,true)||!session.Run(SpawnDescendant,true))return false;
        if(!session.Retire(5000,true)||!session.child.AllKnownExited()||!session.IpcClosed())return false;
        std::puts("PASS last-job-handle close independently confirmed by retained root and descendant process handles");
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,71,true)||!session.Run(Exit)||
            WaitForSingleObject(session.child.process.h,5000)!=WAIT_OBJECT_0||!session.Retire())return false;
        std::puts("PASS natural root completion and accounting");
    }
    {
        // Lose the completion-port receipt and let the child exit before the
        // active PID list is sampled. Historical count without a retained
        // process handle must remain unresolved, even when ActiveProcesses=0.
        HelperSession session;
        if(!session.Start(hwnd,pid,72,true))return false;
        HANDLE port=session.child.completionPort.h;session.child.completionPort.h=nullptr;
        if(port&&!CloseHandle(port))return false;
        if(!session.Begin(SpawnQuickDescendant)||
            WaitForSingleObject(session.response.h,5000)!=WAIT_OBJECT_0||
            !session.wire->descendantPid)return false;
        auto deadline=Clock::now()+std::chrono::seconds(5);
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info{};
        do{
            if(!session.child.Accounting(info))return false;
            if(info.ActiveProcesses==1)break;
            Sleep(10);
        }while(Clock::now()<deadline);
        if(info.ActiveProcesses!=1||info.TotalProcesses!=2||
            session.Retire(500)||session.Begin(Ping)||!session.child.job.h||
            session.child.confirmed||session.IpcClosed())return false;
        std::puts("PASS lost notification after quick-exit descendant remains unresolved; no fabricated cleanup receipt");
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,75,true)||!session.Begin(SpawnDuringShutdown)||
            WaitForSingleObject(session.response.h,5000)!=WAIT_OBJECT_0)return false;
        session.retired=true; // close new admission while the existing creation is paused
        if(session.Begin(Ping)||!SetEvent(session.request.h)||
            WaitForSingleObject(session.response.h,5000)!=WAIT_OBJECT_0)return false;
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info{};
        if(!session.child.Accounting(info)||info.TotalProcesses!=2||
            !session.Retire(5000)||!session.child.confirmed||
            !session.child.AllKnownExited()||!session.IpcClosed())return false;
        std::puts("PASS admitted descendant after admission closure recovered by exact job-member handle and retired");
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,73,true)||session.Retire(0)||session.Begin(Ping)||!session.child.job.h)return false;
        std::puts("PASS expired retirement deadline closes admission without claiming cleanup");
    }
    // Exercise documented nested jobs using only a known controlled leaf.
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,74,true)||!session.Run(SpawnDescendant,true))return false;
        Handle nested(CreateJobObjectW(nullptr,nullptr));
        DWORD leafId=GetProcessId(session.child.descendants[0].h);
        Handle leaf(OpenProcess(PROCESS_SET_QUOTA|PROCESS_TERMINATE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,leafId));
        BOOL member=FALSE;
        if(!nested.h||!leaf.h||!IsProcessInJob(leaf.h,session.child.job.h,&member)||!member||
            !AssignProcessToJobObject(nested.h,leaf.h))return false;
        if(!session.Retire()||!session.child.AllKnownExited())return false;
        std::puts("PASS nested job descendant process retirement");
    }
    for(int fault:{1,2}){
        OwnedChild startup;
        if(startup.StartCommand(L"--retirement-leaf",nullptr,0,fault)||!startup.confirmed||
            !startup.AllKnownExited())return false;
        std::printf("PASS startup fault=%d process exit verified; no live suspended process\n",fault);
    }
    {
        OwnedChild noNotifications;
        if(!noNotifications.StartCommand(L"--retirement-leaf",nullptr,0,3)||
            noNotifications.completionPort.h||!noNotifications.Retire())return false;
        std::puts("PASS retirement does not require completion-port notifications");
    }
    {
        OwnedChild failedTermination;
        if(!failedTermination.StartCommand(L"--retirement-leaf",nullptr,0)||
            failedTermination.Retire(100,false,true)||!failedTermination.job.h||
            WaitForSingleObject(failedTermination.process.h,0)!=WAIT_TIMEOUT)return false;
        std::puts("PASS injected termination failure retains unresolved query handle");
        // Deliberate fixture cleanup, not a successful retirement receipt.
        HANDLE job=failedTermination.job.h;failedTermination.job.h=nullptr;
        if(!CloseHandle(job)||WaitForSingleObject(failedTermination.process.h,5000)!=WAIT_OBJECT_0)return false;
    }
    {
        // A retained writer outside the job proves that process retirement
        // alone is not pipe retirement. Both handles are fixture-owned.
        SECURITY_ATTRIBUTES attributes{sizeof(SECURITY_ATTRIBUTES),nullptr,TRUE};
        Handle read,write;
        if(!CreatePipe(&read.h,&write.h,&attributes,0)||
            !SetHandleInformation(read.h,HANDLE_FLAG_INHERIT,0))return false;
        OwnedChild pipeChild;
        HANDLE allowed[]={write.h};
        std::wstring args=L"--retirement-pipe "+std::to_wstring(reinterpret_cast<uintptr_t>(write.h));
        if(!pipeChild.StartCommand(args,allowed,1)||!pipeChild.Retire())return false;
        DWORD available=0;
        if(!PeekNamedPipe(read.h,nullptr,0,nullptr,&available,nullptr))return false;
        CloseHandle(write.h);write.h=nullptr;
        if(PeekNamedPipe(read.h,nullptr,0,nullptr,&available,nullptr)||GetLastError()!=ERROR_BROKEN_PIPE)return false;
        std::puts("PASS retained outside-job writer prevents pipe EOF until separately closed");
    }
    ComPtr<IUIAutomation2> direct;
    if(!NewReadClient(direct))return false;
    HRESULT hr=E_FAIL;
    if(!ReadOwned(direct.Get(),hwnd,pid,hr))return false;
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,1)||!session.Run(Read,true))return false;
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
        // One outstanding request, no queue and no cross-thread access.
        if(!session.Begin(Ping)||session.Begin(Ping))return false;
        bool otherAccepted=false;
        std::thread other([&]{otherAccepted=session.Begin(Ping);});other.join();
        if(otherAccepted||session.Finish(1,Ping,5000,false)!=HelperSession::Result::Accepted)return false;
        std::puts("PASS helper bounded single-flight and non-owner refusal");
        // Reject a reply from a now-obsolete generation. No provider data
        // leaves this process, and no stale result can authorize an action.
        if(!session.Begin(Read)||session.Finish(2,Read,5000,true)!=HelperSession::Result::Stale||!session.Retire())return false;
        std::puts("PASS helper obsolete-generation reply refused");
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,2)||!session.Begin(Crash)||
            session.Finish(2,Crash,5000,false)!=HelperSession::Result::Exited)return false;
        std::puts("PASS helper controlled crash detected");
    }
    {
        HelperSession session;
        if(!session.Start(hwnd,pid,3)||!session.Run(Read,true))return false;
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
        if(!session.Retire())return false;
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
        if(!session.Start(hwnd,pid,4)||!session.Run(Read,true)||!session.Run(Exit))return false;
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
        if(!session.Start(hwnd,pid,5)||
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
        constexpr int sustainedCount=10000;
        auto cpu=Cpu100ns(session.child.process.h);Resources("helper-before-10000",session.child.process.h,cpu);
        std::array<double,sustainedCount> sustained{};
        for(int i=0;i<sustainedCount;i++){
            auto tick=Clock::now();if(!session.Run(ReadCached,true))return false;
            sustained[i]=Ms(tick);
            if((i+1)%1000==0){
                std::printf("HELPER_CHECKPOINT reads=%d\n",i+1);
                Resources("helper-sustained",session.child.process.h,cpu);
            }
        }
        std::sort(sustained.begin(),sustained.end());
        std::printf("HELPER_SUSTAINED n=%d median_ms=%.3f p95_ms=%.3f p99_ms=%.3f max_ms=%.3f\n",
            sustainedCount,(sustained[4999]+sustained[5000])/2,sustained[9499],sustained[9899],sustained[9999]);
        auto idleCpu=Cpu100ns(session.child.process.h);
        Sleep(1000);Resources("helper-idle-after-10000",session.child.process.h,idleCpu);
        if(!session.Run(Exit)||WaitForSingleObject(session.child.process.h,5000)!=WAIT_OBJECT_0)return false;
        std::puts("PASS native cached reads and 10000 helper requests");
    }
    // Malformed responses must retire the exact session; no queue or retry.
    for(LONG op:{Partial,WrongAttempt,BadFlag}){
        HelperSession session;
        if(!session.Start(hwnd,pid,10+op)||!session.Begin(op))return false;
        auto expected=op==WrongAttempt?HelperSession::Result::Stale:HelperSession::Result::Invalid;
        if(session.Finish(10+op,op,5000,false)!=expected||session.Begin(Ping)||!session.Retire())return false;
        std::printf("PASS malformed helper response op=%ld refused\n",(long)op);
    }
    // Repeated actual delayed provider entry with an absolute read deadline.
    // Backoff is bounded and a new observation requires an explicit fresh
    // session. This is NOT an action retry policy.
    for(int cycle=0;cycle<4;cycle++){
        HelperSession session;
        LONG generation=30+cycle;
        if(!session.Start(hwnd,pid,generation)||!session.Run(Read,true))return false;
        LONG beforeEnter=Load(&s->nameEnter),beforeExit=Load(&s->nameExit);
        InterlockedExchange(&s->nameDelay,900);
        auto started=Clock::now();
        if(!session.Begin(Read,200)||session.Finish(generation,Read,5000,true)!=HelperSession::Result::Timeout||
            session.Begin(Ping)||!session.Retire())return false;
        double retiredMs=Ms(started);
        LONG entered=Load(&s->nameEnter)-beforeEnter,exitAtRetirement=Load(&s->nameExit)-beforeExit;
        auto observe=Clock::now();
        while(Load(&s->nameExit)==beforeExit&&Ms(observe)<3000)Sleep(10);
        LONG lateExit=Load(&s->nameExit)-beforeExit;
        InterlockedExchange(&s->nameDelay,0);
        DWORD backoff=100u<<cycle;
        std::printf("HELPER_STORM cycle=%d deadline_ms=200 retired_ms=%.3f provider_enter=%ld exit_at_retirement=%ld late_exit=%ld backoff_ms=%lu\n",
            cycle,retiredMs,(long)entered,(long)exitAtRetirement,(long)lateExit,(unsigned long)backoff);
        if(entered<1||exitAtRetirement!=0||lateExit<1)return false;
        Sleep(backoff);
    }
    {
        HelperSession recovered;
        if(!recovered.Start(hwnd,pid,40)||!recovered.Run(ReadCached,true)||!recovered.Run(Exit)||
            WaitForSingleObject(recovered.child.process.h,5000)!=WAIT_OBJECT_0)return false;
        std::puts("PASS helper repeated timeout storm and fresh recovery");
    }
    direct.Reset();
    PostMessageW(hwnd,WM_CLOSE,0,0);
    if(WaitForSingleObject(provider.process.h,5000)!=WAIT_OBJECT_0||!provider.Retire())return false;
    std::puts("PASS read-only helper comparison; no control patterns, native dispatch or production dependency");
    return true;
}
