# The level of the default microphone, read and set through Windows itself. Nothing of Godview is used here.
import ctypes
from ctypes import wintypes as w
import comtypes
from comtypes import GUID, COMMETHOD, HRESULT, IUnknown, CLSCTX_ALL
class IVolume(IUnknown):
    _iid_=GUID("{5CDF2C82-841E-4546-9722-0CF74078229A}")
    _methods_=[COMMETHOD([],HRESULT,"RegisterControlChangeNotify",(["in"],ctypes.c_void_p)),COMMETHOD([],HRESULT,"UnregisterControlChangeNotify",(["in"],ctypes.c_void_p)),
        COMMETHOD([],HRESULT,"GetChannelCount",(["out"],ctypes.POINTER(ctypes.c_uint))),COMMETHOD([],HRESULT,"SetMasterVolumeLevel",(["in"],ctypes.c_float),(["in"],ctypes.c_void_p)),
        COMMETHOD([],HRESULT,"SetMasterVolumeLevelScalar",(["in"],ctypes.c_float),(["in"],ctypes.c_void_p)),COMMETHOD([],HRESULT,"GetMasterVolumeLevel",(["out"],ctypes.POINTER(ctypes.c_float))),
        COMMETHOD([],HRESULT,"GetMasterVolumeLevelScalar",(["out"],ctypes.POINTER(ctypes.c_float)))]
class IDevice(IUnknown):
    _iid_=GUID("{D666063F-1587-4E43-81F1-B948E807363F}")
    _methods_=[COMMETHOD([],HRESULT,"Activate",(["in"],ctypes.POINTER(GUID)),(["in"],w.DWORD),(["in"],ctypes.c_void_p),(["out"],ctypes.POINTER(ctypes.c_void_p)))]
class IDevices(IUnknown):
    _iid_=GUID("{A95664D2-9614-4F35-A746-DE8DB63617E6}")
    _methods_=[COMMETHOD([],HRESULT,"EnumAudioEndpoints",(["in"],ctypes.c_int),(["in"],w.DWORD),(["out"],ctypes.POINTER(ctypes.c_void_p))),
        COMMETHOD([],HRESULT,"GetDefaultAudioEndpoint",(["in"],ctypes.c_int),(["in"],ctypes.c_int),(["out"],ctypes.POINTER(ctypes.POINTER(IDevice))))]
def endpoint():
    comtypes.CoInitialize()
    all_=comtypes.CoCreateInstance(GUID("{BCDE0395-E52F-467C-8E3D-C4579291692E}"),IDevices,CLSCTX_ALL)
    p=all_.GetDefaultAudioEndpoint(1,0).Activate(ctypes.byref(IVolume._iid_),CLSCTX_ALL,None)
    return ctypes.cast(p,ctypes.POINTER(IVolume))
def read():return endpoint().GetMasterVolumeLevelScalar()*100
def write(percent):endpoint().SetMasterVolumeLevelScalar(percent/100,None)
