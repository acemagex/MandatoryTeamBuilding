# How much memory this program has taken at most so far, in GB, as Windows counts it (PeakWorkingSet). Memory on the graphics card is not in it.
import ctypes
from ctypes import wintypes as w

class Counters(ctypes.Structure):
    _fields_ = [('size', w.DWORD), ('faults', w.DWORD)] + [(n, ctypes.c_size_t) for n in ('peak', 'now', 'a', 'b', 'c', 'd', 'e', 'f')]

def peak():
    k = ctypes.WinDLL('kernel32', use_last_error=True); m = Counters(); m.size = ctypes.sizeof(m)
    k.GetCurrentProcess.restype = w.HANDLE; k.K32GetProcessMemoryInfo.argtypes = [w.HANDLE, ctypes.POINTER(Counters), w.DWORD]
    return m.peak / 2**30 if k.K32GetProcessMemoryInfo(k.GetCurrentProcess(), ctypes.byref(m), m.size) else float('nan')
