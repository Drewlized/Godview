// Test-only native COM client; no input, focus or application activation.
#include <windows.h>
#include <UIAutomation.h>
#include <wrl/client.h>
#include <cstdio>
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
int main() {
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
    // Experiment values only, not recommended production timeouts.
    bool set=SUCCEEDED(first->put_ConnectionTimeout(750)) &&
             SUCCEEDED(first->put_TransactionTimeout(3000)) &&
             SUCCEEDED(first->put_AutoSetFocus(FALSE));
    bool read=Read(first.Get(),changed)&&Read(second.Get(),other);
    Print("modified_first",changed);Print("observed_second",other);
    bool restore=SUCCEEDED(first->put_ConnectionTimeout(a.connection)) &&
                 SUCCEEDED(first->put_TransactionTimeout(a.transaction)) &&
                 SUCCEEDED(first->put_AutoSetFocus(a.focus)) &&
                 Read(first.Get(),restored)&&Same(restored,a);
    Print("restored_first",restored);
    if(!set||!read||!restore||changed.connection!=750||changed.transaction!=3000||changed.focus!=FALSE)return 5;
    std::printf("UIA2_INSTANCE_ISOLATION %s\n",Same(other,b)?"unchanged":"shared-or-global");
    // Do not assume isolation: a shared settings result is a measured blocker,
    // not permission to configure the production automation singleton.
    std::puts("PASS native IUIAutomation2 settings roundtrip; no external dispatch or provider timeout measurement");
    return 0;
}
