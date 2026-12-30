# Starts a Windows program on a desktop of its own, so that its window never shows and never takes the focus or the mouse from what the user is doing; low priority. Usage: quiet.py <seconds at most> <program> <arguments...>
# Exit code: the program's, or 124 if the time was up (then only this program is ended). GPL-3.0-or-later.
import sys, subprocess, ctypes
from ctypes import wintypes as w
u = ctypes.WinDLL('user32', use_last_error=True); k = ctypes.WinDLL('kernel32', use_last_error=True)
u.CreateDesktopW.restype = w.HANDLE; u.CreateDesktopW.argtypes = [w.LPCWSTR, w.LPCWSTR, ctypes.c_void_p, w.DWORD, w.DWORD, ctypes.c_void_p]
class SI(ctypes.Structure): _fields_ = [('cb', w.DWORD), ('r', w.LPWSTR), ('desktop', w.LPWSTR), ('title', w.LPWSTR)] + [(n, w.DWORD) for n in ('x', 'y', 'xs', 'ys', 'xc', 'yc', 'fill', 'flags')] + [('show', w.WORD), ('r2', w.WORD), ('p', ctypes.c_void_p), ('i', w.HANDLE), ('o', w.HANDLE), ('e', w.HANDLE)]
class PI(ctypes.Structure): _fields_ = [('process', w.HANDLE), ('thread', w.HANDLE), ('pid', w.DWORD), ('tid', w.DWORD)]
k.CreateProcessW.argtypes = [w.LPCWSTR, w.LPWSTR, ctypes.c_void_p, ctypes.c_void_p, w.BOOL, w.DWORD, ctypes.c_void_p, w.LPCWSTR, ctypes.POINTER(SI), ctypes.POINTER(PI)]
k.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]; k.TerminateProcess.argtypes = [w.HANDLE, w.UINT]; k.GetExitCodeProcess.argtypes = [w.HANDLE, ctypes.POINTER(w.DWORD)]
d = u.CreateDesktopW('bbq-tests', None, None, 0, 0x10000000, None)
if not d: sys.exit('no desktop: %d' % ctypes.get_last_error())
s = SI(); s.cb = ctypes.sizeof(s); s.desktop = 'winsta0\\bbq-tests'; p = PI()
if not k.CreateProcessW(None, ctypes.create_unicode_buffer(subprocess.list2cmdline(sys.argv[2:])), None, None, False, 0x4000, None, None, ctypes.byref(s), ctypes.byref(p)): sys.exit('not started: %d' % ctypes.get_last_error())
if k.WaitForSingleObject(p.process, int(float(sys.argv[1]) * 1000)) != 0: k.TerminateProcess(p.process, 1); sys.exit(124)
c = w.DWORD(); k.GetExitCodeProcess(p.process, ctypes.byref(c)); sys.exit(c.value & 255)
