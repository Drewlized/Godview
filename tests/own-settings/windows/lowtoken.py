# Starts programs the way they run on a normal PC: without administrator rights, in the visible session.
# Hosted runners have UAC off, so everything would otherwise be elevated and GODVIEW rightly refuses that.
import ctypes, subprocess, os
from ctypes import wintypes as w
adv=ctypes.WinDLL("advapi32",use_last_error=True);k=ctypes.WinDLL("kernel32",use_last_error=True)
class SI(ctypes.Structure):_fields_=[("cb",w.DWORD),("r",w.LPWSTR),("desk",w.LPWSTR),("title",w.LPWSTR)]+[(n,w.DWORD) for n in "x y xs ys xc yc fill flags".split()]+[("show",w.WORD),("cb2",w.WORD),("r2",ctypes.c_void_p),("i",w.HANDLE),("o",w.HANDLE),("e",w.HANDLE)]
class PI(ctypes.Structure):_fields_=[("p",w.HANDLE),("t",w.HANDLE),("pid",w.DWORD),("tid",w.DWORD)]
class SA(ctypes.Structure):_fields_=[("sid",ctypes.c_void_p),("attr",w.DWORD)]
class TML(ctypes.Structure):_fields_=[("label",SA)]
k.GetCurrentProcess.restype=w.HANDLE;k.OpenProcess.restype=w.HANDLE;k.OpenProcess.argtypes=[w.DWORD,w.BOOL,w.DWORD];k.CloseHandle.argtypes=[w.HANDLE]
adv.OpenProcessToken.argtypes=[w.HANDLE,w.DWORD,ctypes.POINTER(w.HANDLE)]
adv.GetTokenInformation.argtypes=[w.HANDLE,ctypes.c_int,ctypes.c_void_p,w.DWORD,ctypes.POINTER(w.DWORD)]
adv.SaferCreateLevel.argtypes=[w.DWORD,w.DWORD,w.DWORD,ctypes.POINTER(w.HANDLE),ctypes.c_void_p]
adv.SaferComputeTokenFromLevel.argtypes=[w.HANDLE,w.HANDLE,ctypes.POINTER(w.HANDLE),w.DWORD,ctypes.c_void_p]
adv.SetTokenInformation.argtypes=[w.HANDLE,ctypes.c_int,ctypes.c_void_p,w.DWORD]
adv.ConvertStringSidToSidW.argtypes=[w.LPCWSTR,ctypes.POINTER(ctypes.c_void_p)]
adv.CreateProcessAsUserW.argtypes=[w.HANDLE,w.LPCWSTR,w.LPWSTR,ctypes.c_void_p,ctypes.c_void_p,w.BOOL,w.DWORD,ctypes.c_void_p,w.LPCWSTR,ctypes.POINTER(SI),ctypes.POINTER(PI)]
def token():
    level=w.HANDLE();t=w.HANDLE()
    if not adv.SaferCreateLevel(2,0x20000,1,ctypes.byref(level),None):raise ctypes.WinError(ctypes.get_last_error())
    if not adv.SaferComputeTokenFromLevel(level,None,ctypes.byref(t),0,None):raise ctypes.WinError(ctypes.get_last_error())
    sid=ctypes.c_void_p();adv.ConvertStringSidToSidW("S-1-16-8192",ctypes.byref(sid))
    label=TML(SA(sid,0x20))
    if not adv.SetTokenInformation(t,25,ctypes.byref(label),ctypes.sizeof(label)+12):raise ctypes.WinError(ctypes.get_last_error())
    return t
def start(args,cwd=None,env=None):
    si=SI();si.cb=ctypes.sizeof(si);si.desk="winsta0\\default";pi=PI()
    line=ctypes.create_unicode_buffer(args if isinstance(args,str) else subprocess.list2cmdline(args))
    block=None
    if env is not None:
        block=ctypes.create_unicode_buffer("\0".join(f"{a}={b}" for a,b in sorted(env.items(),key=lambda x:x[0].upper()))+"\0\0")
    if not adv.CreateProcessAsUserW(token(),None,line,None,None,False,0x400,block,cwd,ctypes.byref(si),ctypes.byref(pi)):raise ctypes.WinError(ctypes.get_last_error())
    k.CloseHandle(pi.t);k.CloseHandle(pi.p);return pi.pid
def elevated(pid):
    p=k.OpenProcess(0x1000,False,pid)
    if not p:return None
    try:
        t=w.HANDLE()
        if not adv.OpenProcessToken(p,8,ctypes.byref(t)):return None
        v=w.DWORD();n=w.DWORD();ok=adv.GetTokenInformation(t,20,ctypes.byref(v),4,ctypes.byref(n));k.CloseHandle(t)
        return bool(v.value) if ok else None
    finally:k.CloseHandle(p)
