// Test-only native COM client; no input, focus or application activation.
#include <windows.h>
#include <UIAutomation.h>
#include <wrl/client.h>
#include <cstdio>
#include <cwchar>
#include <string>
#include <thread>
using Microsoft::WRL::ComPtr;

struct Apartment {
    HRESULT result = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    ~Apartment() { if(SUCCEEDED(result)) CoUninitialize(); }
};
struct Settings { DWORD connection=0, transaction=0; BOOL focus=FALSE; };
static bool Read(IUIAutomation2* u, Settings& s) {
    return SUCCEEDED(u->get_ConnectionTimeout(&s.connection)) &&
           SUCCEEDED(u->get_TransactionTimeout(&s.transaction)) &&
           SUCCEEDED(u->get_AutoSetFocus(&s.focus));
}
static bool Same(const Settings& a, const Settings& b) {
    return a.connection==b.connection && a.transaction==b.transaction && a.focus==b.focus;
}
static void Print(const char* name,const Settings& s) {
    std::printf("UIA2 %s connection_ms=%lu transaction_ms=%lu auto_focus=%d\n",
        name,(unsigned long)s.connection,(unsigned long)s.transaction,(int)s.focus);
}
static bool ReadNewClient(const char* label,DWORD mode){
    HRESULT initialized=CoInitializeEx(nullptr,mode);
    if(FAILED(initialized))return false;
    bool success=false;
    {
        ComPtr<IUIAutomation2> client;
        Settings settings;
        success=SUCCEEDED(CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,
            IID_PPV_ARGS(client.GetAddressOf())))&&Read(client.Get(),settings);
        if(success)Print(label,settings);
    }
    CoUninitialize();
    return success;
}
static bool ObserveOtherApartments(const char* phase){
    bool mta=false,sta=false;
    std::string mtaLabel=std::string(phase)+"_other_mta_thread";
    std::string staLabel=std::string(phase)+"_sta_thread";
    std::thread a([&]{mta=ReadNewClient(mtaLabel.c_str(),COINIT_MULTITHREADED);});
    a.join();
    std::thread b([&]{sta=ReadNewClient(staLabel.c_str(),COINIT_APARTMENTTHREADED);});
    b.join();
    return mta&&sta;
}
static bool ObserveOtherProcess(const wchar_t* phase){
    wchar_t exe[32768]{};
    DWORD n=GetModuleFileNameW(nullptr,exe,32768);
    if(!n||n>=32768)return false;
    std::wstring command=L"\""+std::wstring(exe)+L"\" --observe "+phase;
    STARTUPINFOW startup{};startup.cb=sizeof(startup);
    PROCESS_INFORMATION process{};
    std::fflush(stdout);
    // Only an owned read-only child; inherit the runner console/redirects.
    if(!CreateProcessW(exe,command.data(),nullptr,nullptr,TRUE,0,nullptr,nullptr,&startup,&process))return false;
    CloseHandle(process.hThread);
    DWORD code=1;
    bool done=WaitForSingleObject(process.hProcess,10000)==WAIT_OBJECT_0;
    if(!done){TerminateProcess(process.hProcess,1);WaitForSingleObject(process.hProcess,3000);}
    else GetExitCodeProcess(process.hProcess,&code);
    CloseHandle(process.hProcess);
    return done&&code==0;
}
int wmain(int argc,wchar_t** argv) {
    if(argc==3&&wcscmp(argv[1],L"--observe")==0){
        const char* label=wcscmp(argv[2],L"before")==0?"before_other_process":
            wcscmp(argv[2],L"modified")==0?"modified_other_process":
            wcscmp(argv[2],L"restored")==0?"restored_other_process":nullptr;
        return label&&ReadNewClient(label,COINIT_MULTITHREADED)?0:6;
    }
    if(argc!=1)return 7;
    Apartment apartment;
    if(FAILED(apartment.result)) { std::printf("MTA init failed: 0x%08lx\n",(unsigned long)apartment.result); return 1; }
    // No managed UIA singleton is touched. Both instances live in this MTA
    // and are released before CoUninitialize.
    ComPtr<IUIAutomation2> first, second;
    HRESULT hr=CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(first.GetAddressOf()));
    if(FAILED(hr)) { std::printf("Create first: 0x%08lx\n",(unsigned long)hr); return 2; }
    hr=CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(second.GetAddressOf()));
    if(FAILED(hr)) { std::printf("Create second: 0x%08lx\n",(unsigned long)hr); return 3; }
    Settings a,b,changed,other,restored;
    if(!Read(first.Get(),a)||!Read(second.Get(),b))return 4;
    Print("initial_first",a);Print("initial_second",b);
    bool beforeScopes=ObserveOtherApartments("before")&&ObserveOtherProcess(L"before");
    if(!beforeScopes)return 8;
    // Experiment values only, not recommended production timeouts.
    bool set=SUCCEEDED(first->put_ConnectionTimeout(750)) &&
             SUCCEEDED(first->put_TransactionTimeout(3000)) &&
             SUCCEEDED(first->put_AutoSetFocus(FALSE));
    bool read=Read(first.Get(),changed)&&Read(second.Get(),other);
    Print("modified_first",changed);Print("observed_second",other);
    // All observers are read-only. Failure does not skip restoration.
    bool modifiedScopes=ObserveOtherApartments("modified")&&ObserveOtherProcess(L"modified");
    bool restore=SUCCEEDED(first->put_ConnectionTimeout(a.connection)) &&
                 SUCCEEDED(first->put_TransactionTimeout(a.transaction)) &&
                 SUCCEEDED(first->put_AutoSetFocus(a.focus)) &&
                 Read(first.Get(),restored)&&Same(restored,a);
    Print("restored_first",restored);
    bool restoredScopes=ObserveOtherApartments("restored")&&ObserveOtherProcess(L"restored");
    if(!set||!read||!restore||!modifiedScopes||!restoredScopes||changed.connection!=750||changed.transaction!=3000||changed.focus!=FALSE)return 5;
    std::printf("UIA2_INSTANCE_ISOLATION %s\n",Same(other,b)?"unchanged":"shared-or-global");
    // Do not assume isolation: a shared settings result is a measured blocker,
    // not permission to configure the production automation singleton.
    std::puts("PASS native IUIAutomation2 settings roundtrip; no external dispatch or provider timeout measurement");
    return 0;
}
