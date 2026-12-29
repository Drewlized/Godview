from __future__ import annotations
import ctypes, os, subprocess
from ctypes import wintypes

class _StartupInfo(ctypes.Structure):
    _fields_=[("cb",wintypes.DWORD),("lpReserved",wintypes.LPWSTR),("lpDesktop",wintypes.LPWSTR),
      ("lpTitle",wintypes.LPWSTR),("dwX",wintypes.DWORD),("dwY",wintypes.DWORD),
      ("dwXSize",wintypes.DWORD),("dwYSize",wintypes.DWORD),("dwXCountChars",wintypes.DWORD),
      ("dwYCountChars",wintypes.DWORD),("dwFillAttribute",wintypes.DWORD),("dwFlags",wintypes.DWORD),
      ("wShowWindow",wintypes.WORD),("cbReserved2",wintypes.WORD),("lpReserved2",ctypes.POINTER(ctypes.c_byte)),
      ("hStdInput",wintypes.HANDLE),("hStdOutput",wintypes.HANDLE),("hStdError",wintypes.HANDLE)]
class _ProcessInfo(ctypes.Structure):
    _fields_=[("hProcess",wintypes.HANDLE),("hThread",wintypes.HANDLE),("dwProcessId",wintypes.DWORD),("dwThreadId",wintypes.DWORD)]
class _BasicLimit(ctypes.Structure):
    _fields_=[("PerProcessUserTimeLimit",ctypes.c_longlong),("PerJobUserTimeLimit",ctypes.c_longlong),
      ("LimitFlags",wintypes.DWORD),("MinimumWorkingSetSize",ctypes.c_size_t),("MaximumWorkingSetSize",ctypes.c_size_t),
      ("ActiveProcessLimit",wintypes.DWORD),("Affinity",ctypes.c_size_t),("PriorityClass",wintypes.DWORD),("SchedulingClass",wintypes.DWORD)]
class _IoCounters(ctypes.Structure):
    _fields_=[("ReadOperationCount",ctypes.c_ulonglong),("WriteOperationCount",ctypes.c_ulonglong),("OtherOperationCount",ctypes.c_ulonglong),
      ("ReadTransferCount",ctypes.c_ulonglong),("WriteTransferCount",ctypes.c_ulonglong),("OtherTransferCount",ctypes.c_ulonglong)]
class _ExtendedLimit(ctypes.Structure):
    _fields_=[("BasicLimitInformation",_BasicLimit),("IoInfo",_IoCounters),("ProcessMemoryLimit",ctypes.c_size_t),
      ("JobMemoryLimit",ctypes.c_size_t),("PeakProcessMemoryUsed",ctypes.c_size_t),("PeakJobMemoryUsed",ctypes.c_size_t)]

class JobProcess:
    CREATE_SUSPENDED=0x4
    CREATE_NEW_PROCESS_GROUP=0x200
    JOB_OBJECT_EXTENDED_LIMIT_INFORMATION=9
    JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE=0x2000
    STILL_ACTIVE=259
    def __init__(self,kernel,process,job,pid):
        self._kernel,self._process,self._job,self.pid=kernel,process,job,int(pid);self._closed=False
    @classmethod
    def launch(cls,application,args=(),cwd=None):
        if os.name!="nt":raise OSError("Windows Job Objects are required for the production runner.")
        k=ctypes.WinDLL("kernel32",use_last_error=True)
        k.CreateJobObjectW.restype=wintypes.HANDLE
        k.SetInformationJobObject.argtypes=[wintypes.HANDLE,wintypes.INT,ctypes.c_void_p,wintypes.DWORD]
        k.CreateProcessW.restype=wintypes.BOOL
        k.CreateProcessW.argtypes=[wintypes.LPCWSTR,wintypes.LPWSTR,wintypes.LPVOID,wintypes.LPVOID,wintypes.BOOL,wintypes.DWORD,wintypes.LPVOID,wintypes.LPCWSTR,ctypes.POINTER(_StartupInfo),ctypes.POINTER(_ProcessInfo)]
        k.AssignProcessToJobObject.argtypes=[wintypes.HANDLE,wintypes.HANDLE]
        k.ResumeThread.argtypes=[wintypes.HANDLE];k.ResumeThread.restype=wintypes.DWORD
        k.CloseHandle.argtypes=[wintypes.HANDLE]
        k.TerminateProcess.argtypes=[wintypes.HANDLE,wintypes.UINT]
        k.GetExitCodeProcess.argtypes=[wintypes.HANDLE,ctypes.POINTER(wintypes.DWORD)]
        k.GetExitCodeProcess.restype=wintypes.BOOL
        k.WaitForSingleObject.argtypes=[wintypes.HANDLE,wintypes.DWORD]
        job=k.CreateJobObjectW(None,None)
        if not job:raise ctypes.WinError(ctypes.get_last_error())
        pi=_ProcessInfo();si=_StartupInfo();si.cb=ctypes.sizeof(si)
        try:
            limits=_ExtendedLimit();limits.BasicLimitInformation.LimitFlags=cls.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if not k.SetInformationJobObject(job,cls.JOB_OBJECT_EXTENDED_LIMIT_INFORMATION,ctypes.byref(limits),ctypes.sizeof(limits)):
                raise ctypes.WinError(ctypes.get_last_error())
            command=ctypes.create_unicode_buffer(subprocess.list2cmdline([str(application),*map(str,args)]))
            flags=cls.CREATE_SUSPENDED|cls.CREATE_NEW_PROCESS_GROUP
            if not k.CreateProcessW(str(application),command,None,None,False,flags,None,str(cwd) if cwd else None,ctypes.byref(si),ctypes.byref(pi)):
                raise ctypes.WinError(ctypes.get_last_error())
            if not k.AssignProcessToJobObject(job,pi.hProcess):raise ctypes.WinError(ctypes.get_last_error())
            if k.ResumeThread(pi.hThread)==0xFFFFFFFF:raise ctypes.WinError(ctypes.get_last_error())
            k.CloseHandle(pi.hThread)
            return cls(k,pi.hProcess,job,pi.dwProcessId)
        except Exception:
            if pi.hProcess:
                k.TerminateProcess(pi.hProcess,1);k.WaitForSingleObject(pi.hProcess,5000);k.CloseHandle(pi.hProcess)
            if pi.hThread:k.CloseHandle(pi.hThread)
            k.CloseHandle(job);raise
    def poll(self):
        code=wintypes.DWORD()
        if not self._kernel.GetExitCodeProcess(self._process,ctypes.byref(code)):raise ctypes.WinError(ctypes.get_last_error())
        return None if code.value==self.STILL_ACTIVE else int(code.value)
    def wait(self,timeout=None):
        ms=0xFFFFFFFF if timeout is None else max(0,int(timeout*1000))
        result=self._kernel.WaitForSingleObject(self._process,ms)
        if result==0x102:raise subprocess.TimeoutExpired("JobProcess",timeout)
        if result!=0:raise ctypes.WinError(ctypes.get_last_error())
        return self.poll()
    def terminate_tree(self):
        if self._job:self._kernel.CloseHandle(self._job);self._job=None
    def terminate(self):
        if self.poll() is None and not self._kernel.TerminateProcess(self._process,1):raise ctypes.WinError(ctypes.get_last_error())
    kill=terminate
    def close(self):
        if self._closed:return
        self.terminate_tree()
        try:self.wait(5)
        except Exception:
            try:self.terminate()
            except Exception:pass
        if self._process:self._kernel.CloseHandle(self._process);self._process=None
        self._closed=True
