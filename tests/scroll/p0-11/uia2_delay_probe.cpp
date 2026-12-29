// Disposable, read-only native UIA2 experiment. No control patterns, input,
// focus, enumeration of unrelated windows or production settings changes.
#include <windows.h>
#include <UIAutomation.h>
#include <UIAutomationCoreApi.h>
#include <wrl/client.h>
#include <cstdio>
#include <cwchar>
#include <string>
#include <new>
#include <cmath>
#include <initializer_list>
using Microsoft::WRL::ComPtr;

struct Handle {
    HANDLE h=nullptr;
    Handle()=default;
    explicit Handle(HANDLE value):h(value){}
    Handle(const Handle&)=delete;
    Handle& operator=(const Handle&)=delete;
    ~Handle(){if(h&&h!=INVALID_HANDLE_VALUE)CloseHandle(h);}
};
struct Apartment {
    HRESULT hr;
    explicit Apartment(DWORD mode):hr(CoInitializeEx(nullptr,mode)){}
    ~Apartment(){if(SUCCEEDED(hr))CoUninitialize();}
};
struct alignas(8) Shared {
    volatile LONG64 hwnd;
    volatile LONG connectDelay,nameDelay,connectEnter,connectExit,nameEnter,nameExit;
};
struct Mapping {
    Shared* data;
    explicit Mapping(HANDLE h):data(static_cast<Shared*>(MapViewOfFile(h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Shared)))){}
    ~Mapping(){if(data)UnmapViewOfFile(data);}
};
static LONG Load(volatile LONG* n){return InterlockedCompareExchange(n,0,0);}
static Shared* state=nullptr;
static constexpr wchar_t ProviderName[]=L"P011 synthetic delayed property";
static constexpr wchar_t WindowTitle[]=L"P011 owned provider fixture";

class Provider final:public IRawElementProviderSimple {
    volatile LONG refs=1;
    HWND hwnd;
public:
    explicit Provider(HWND h):hwnd(h){}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(iid==IID_IUnknown||iid==__uuidof(IRawElementProviderSimple)){
            *out=static_cast<IRawElementProviderSimple*>(this);AddRef();return S_OK;
        }
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override{return static_cast<ULONG>(InterlockedIncrement(&refs));}
    ULONG STDMETHODCALLTYPE Release() override{
        LONG left=InterlockedDecrement(&refs);
        if(!left)delete this;
        return static_cast<ULONG>(left);
    }
    HRESULT STDMETHODCALLTYPE get_ProviderOptions(ProviderOptions* value) override{
        if(!value)return E_POINTER;*value=ProviderOptions_ServerSideProvider;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetPatternProvider(PATTERNID,IUnknown** value) override{
        if(!value)return E_POINTER;*value=nullptr;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE get_HostRawElementProvider(IRawElementProviderSimple** value) override{
        return UiaHostProviderFromHwnd(hwnd,value);
    }
    HRESULT STDMETHODCALLTYPE GetPropertyValue(PROPERTYID id,VARIANT* value) override{
        if(!value)return E_POINTER;
        VariantInit(value);
        if(id==UIA_NamePropertyId){
            InterlockedIncrement(&state->nameEnter);
            Sleep(static_cast<DWORD>(Load(&state->nameDelay)));
            value->vt=VT_BSTR;value->bstrVal=SysAllocString(ProviderName);
            InterlockedIncrement(&state->nameExit);
            return value->bstrVal?S_OK:E_OUTOFMEMORY;
        }
        if(id==UIA_ControlTypePropertyId){value->vt=VT_I4;value->lVal=UIA_PaneControlTypeId;}
        if(id==UIA_IsControlElementPropertyId||id==UIA_IsContentElementPropertyId){value->vt=VT_BOOL;value->boolVal=VARIANT_TRUE;}
        if(id==UIA_IsKeyboardFocusablePropertyId){value->vt=VT_BOOL;value->boolVal=VARIANT_FALSE;}
        return S_OK;
    }
};
static LRESULT CALLBACK WindowProc(HWND hwnd,UINT message,WPARAM wp,LPARAM lp){
    if(message==WM_GETOBJECT&&static_cast<LONG>(lp)==UiaRootObjectId){
        InterlockedIncrement(&state->connectEnter);
        Sleep(static_cast<DWORD>(Load(&state->connectDelay)));
        auto* provider=new(std::nothrow) Provider(hwnd);
        if(!provider){InterlockedIncrement(&state->connectExit);return 0;}
        LRESULT result=UiaReturnRawElementProvider(hwnd,wp,lp,provider);
        provider->Release();
        InterlockedIncrement(&state->connectExit);
        return result;
    }
    if(message==WM_DESTROY){
        UiaReturnRawElementProvider(hwnd,0,0,nullptr);
        PostQuitMessage(0);return 0;
    }
    return DefWindowProcW(hwnd,message,wp,lp);
}
static int ProviderMain(const wchar_t* mapName){
    Handle map(OpenFileMappingW(FILE_MAP_ALL_ACCESS,FALSE,mapName));
    if(!map.h)return 11;
    Mapping memory(map.h);
    if(!memory.data)return 12;
    Apartment apartment(COINIT_APARTMENTTHREADED);
    if(FAILED(apartment.hr))return 10;
    state=memory.data;
    HINSTANCE instance=GetModuleHandleW(nullptr);
    WNDCLASSW klass{};klass.lpfnWndProc=WindowProc;klass.hInstance=instance;klass.lpszClassName=L"P011DelayProvider";
    if(!RegisterClassW(&klass))return 13;
    HWND hwnd=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,klass.lpszClassName,WindowTitle,
        WS_OVERLAPPEDWINDOW,CW_USEDEFAULT,CW_USEDEFAULT,320,200,nullptr,nullptr,instance,nullptr);
    if(!hwnd)return 14;
    ShowWindow(hwnd,SW_SHOWNOACTIVATE);
    InterlockedExchange64(&state->hwnd,reinterpret_cast<LONG64>(hwnd));
    MSG message{};
    while(GetMessageW(&message,nullptr,0,0)>0){TranslateMessage(&message);DispatchMessageW(&message);}
    return 0;
}
static bool Name(IUIAutomationElement* element,HRESULT& hr){
    VARIANT value;VariantInit(&value);
    hr=element->GetCurrentPropertyValueEx(UIA_NamePropertyId,TRUE,&value);
    bool matched=SUCCEEDED(hr)&&value.vt==VT_BSTR&&value.bstrVal&&wcscmp(value.bstrVal,ProviderName)==0;
    VariantClear(&value);return matched;
}
static bool Sample(bool connection,bool shortTimeout,bool slow,int replicate,int sequence){
    std::wstring mapName=L"Local\\P011Delay-"+std::to_wstring(GetCurrentProcessId())+L"-"+
        std::to_wstring(GetTickCount64())+L"-"+std::to_wstring(sequence);
    Handle map(CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(Shared),mapName.c_str()));
    if(!map.h||GetLastError()==ERROR_ALREADY_EXISTS)return false;
    Mapping memory(map.h);if(!memory.data)return false;
    auto* s=memory.data;
    ZeroMemory(s,sizeof(Shared));
    const LONG delay=slow?1500:0;
    InterlockedExchange(&s->connectDelay,connection?delay:0);
    Handle job(CreateJobObjectW(nullptr,nullptr));
    if(!job.h)return false;
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
    limits.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
    if(!SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&limits,sizeof(limits)))return false;
    wchar_t exe[32768]{};
    DWORD n=GetModuleFileNameW(nullptr,exe,32768);
    if(!n||n>=32768)return false;
    std::wstring command=L"\""+std::wstring(exe)+L"\" --provider \""+mapName+L"\"";
    STARTUPINFOW startup{};startup.cb=sizeof(startup);
    PROCESS_INFORMATION pi{};
    if(!CreateProcessW(exe,command.data(),nullptr,nullptr,FALSE,CREATE_SUSPENDED|CREATE_NO_WINDOW,
        nullptr,nullptr,&startup,&pi))return false;
    Handle child(pi.hProcess),thread(pi.hThread);
    if(!AssignProcessToJobObject(job.h,child.h)){
        TerminateProcess(child.h,1);WaitForSingleObject(child.h,3000);return false;
    }
    if(ResumeThread(thread.h)==static_cast<DWORD>(-1))return false;
    HWND hwnd=nullptr;
    ULONGLONG readyAt=GetTickCount64();
    while(GetTickCount64()-readyAt<8000&&WaitForSingleObject(child.h,0)==WAIT_TIMEOUT){
        hwnd=reinterpret_cast<HWND>(InterlockedCompareExchange64(&s->hwnd,0,0));
        if(hwnd)break;Sleep(20);
    }
    DWORD pid=0;GetWindowThreadProcessId(hwnd,&pid);
    if(!hwnd||pid!=pi.dwProcessId)return false;
    ComPtr<IUIAutomation2> client;
    HRESULT hr=CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(client.GetAddressOf()));
    if(FAILED(hr))return false;
    // Explicitly reset both values for each client; do not assume settings are instance-local.
    if(FAILED(client->put_ConnectionTimeout(shortTimeout?750:2000))||FAILED(client->put_TransactionTimeout(shortTimeout?750:20000)))return false;
    if(FAILED(client->put_AutoSetFocus(FALSE)))return false;
    DWORD connectionTimeout=0,transactionTimeout=0;
    if(FAILED(client->get_ConnectionTimeout(&connectionTimeout))||FAILED(client->get_TransactionTimeout(&transactionTimeout)))return false;
    // The old run proved these values can leak between client instances.
    if(connectionTimeout!=(shortTimeout?750u:2000u)||transactionTimeout!=(shortTimeout?750u:20000u)){
        std::printf("UIA_DELAY_CONFIG_MISMATCH requested=%s actual_connection=%lu actual_transaction=%lu\n",
            shortTimeout?"short":"default",(unsigned long)connectionTimeout,(unsigned long)transactionTimeout);
        return false;
    }
    ComPtr<IUIAutomationElement> element;
    if(!connection){
        // First establish an actual custom provider, not a fallback element.
        if(FAILED(client->ElementFromHandle(hwnd,element.GetAddressOf()))||!element||!Name(element.Get(),hr))return false;
        InterlockedExchange(&s->nameDelay,delay);
    }
    auto enter=connection?&s->connectEnter:&s->nameEnter;
    auto exit=connection?&s->connectExit:&s->nameExit;
    LONG beforeEnter=Load(enter),beforeExit=Load(exit);
    LARGE_INTEGER frequency{},start{},finish{};
    if(!QueryPerformanceFrequency(&frequency)||frequency.QuadPart<=0)return false;
    ULONGLONG coarseStart=GetTickCount64();
    if(!QueryPerformanceCounter(&start))return false;
    bool match=false;
    if(connection)hr=client->ElementFromHandle(hwnd,element.GetAddressOf());
    else match=Name(element.Get(),hr);
    if(!QueryPerformanceCounter(&finish))return false;
    ULONGLONG coarseElapsed=GetTickCount64()-coarseStart;
    double duration=1000.0*static_cast<double>(finish.QuadPart-start.QuadPart)/frequency.QuadPart;
    bool validClock=std::isfinite(duration)&&duration>=0&&std::abs(duration-static_cast<double>(coarseElapsed))<=100.0&&(!slow||duration>0);
    LONG entered=Load(enter)-beforeEnter,exited=Load(exit)-beforeExit;
    // Observe a possible late provider return. Never use this as action proof.
    if(slow)Sleep(1800);
    LONG lateEnter=Load(enter)-beforeEnter,lateExit=Load(exit)-beforeExit;
    InterlockedExchange(&s->connectDelay,0);InterlockedExchange(&s->nameDelay,0);
    HRESULT checkHr=E_FAIL;
    if(connection&&element)match=Name(element.Get(),checkHr);
    if(!connection)checkHr=hr;
    const char* classification=entered<=0?"provider-not-observed":
        hr==static_cast<HRESULT>(0x80131505L)?"timeout":
        FAILED(hr)?"other-error":match?"custom-success":"fallback-or-mismatch";
    std::printf("UIA_DELAY mode=%s timeout=%s replicate=%d delay_ms=%ld connection_ms=%lu transaction_ms=%lu elapsed_ms=%.3f coarse_ms=%llu clock_valid=%d hr=0x%08lx matched_custom=%d provider_enter_at_return=%ld provider_exit_at_return=%ld provider_enter_after=%ld provider_exit_after=%ld check_hr=0x%08lx classification=%s\n",
        connection?"connection":"transaction",shortTimeout?"short":"default",replicate,(long)delay,
        (unsigned long)connectionTimeout,(unsigned long)transactionTimeout,duration,
        static_cast<unsigned long long>(coarseElapsed),static_cast<int>(validClock),
        (unsigned long)hr,(int)match,(long)entered,(long)exited,(long)lateEnter,(long)lateExit,(unsigned long)checkHr,classification);
    // Responsive controls must reach our provider. For delayed cases, log
    // actual outcome, including fallback or missing entry; no guessed cutoff.
    bool valid=validClock&&(slow||(SUCCEEDED(hr)&&match&&entered>0&&exited>0));
    element.Reset();client.Reset();
    PostMessageW(hwnd,WM_CLOSE,0,0);
    if(WaitForSingleObject(child.h,5000)!=WAIT_OBJECT_0){
        // Job lifetime is restricted to this disposable child.
        std::puts("UIA_DELAY cleanup required job retirement");valid=false;
    }
    return valid;
}
#include "uia2_helper_probe.h"
int wmain(int argc,wchar_t** argv){
    if(argc==2&&wcscmp(argv[1],L"--retirement-leaf")==0){Sleep(60000);return 0;}
    if(argc==2&&wcscmp(argv[1],L"--retirement-leaf-fast")==0){Sleep(100);return 0;}
    if(argc==3&&wcscmp(argv[1],L"--retirement-pipe")==0){
        Handle writer(ParseInherited(argv[2]));
        if(!writer.h)return 41;
        Sleep(60000);return 0;
    }
    if(argc==3&&wcscmp(argv[1],L"--provider")==0)return ProviderMain(argv[2]);
    if(argc==5&&wcscmp(argv[1],L"--helper-retirement-handles")==0)return HelperMain(argv[2],argv[3],argv[4],true);
    if(argc==5&&wcscmp(argv[1],L"--helper-handles")==0)return HelperMain(argv[2],argv[3],argv[4]);
    if(argc!=1)return 1;
    Apartment apartment(COINIT_MULTITHREADED);
    if(FAILED(apartment.hr))return 2;
    int sequence=0,failures=0;
    for(int rep=0;rep<2;rep++)
        for(bool connection:{true,false})
            for(bool slow:{false,true})
                for(int i=0;i<2;i++){
                    bool shortTimeout=((i+rep)%2)!=0;
                    if(!Sample(connection,shortTimeout,slow,rep,++sequence))failures++;
                }
    std::printf("UIA_DELAY_SUMMARY samples=%d fixture_failures=%d; read-only native client, no action dispatch\n",sequence,failures);
    if(failures)return 3;
    return HelperExperiment()?0:4;
}
