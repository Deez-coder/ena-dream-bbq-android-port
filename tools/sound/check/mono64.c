// PC only: runs Host.exe under the 64-bit Mono that a Unity player brings along (the mono.exe in Unity's editor folder is 32-bit). Usage: mono64 <mono-2.0-bdwgc.dll> <folders with DLLs, ";" between> <config folder> <program.exe> [its arguments]. GPL-3.0-or-later.
#include <windows.h>
#include <stdio.h>
int main(int n, char **a)
{
    if (n < 5) return 2; HMODULE m = LoadLibraryExA(a[1], 0, LOAD_WITH_ALTERED_SEARCH_PATH); if (!m) { printf("no Mono: %lu\n", GetLastError()); return 2; }
#define F(r, name, ...) r (*name)(__VA_ARGS__) = (r (*)(__VA_ARGS__))(void *)GetProcAddress(m, #name)
    F(void, mono_set_assemblies_path, const char *); F(void, mono_set_dirs, const char *, const char *); F(void, mono_config_parse, const char *); F(void *, mono_jit_init_version, const char *, const char *); F(void *, mono_domain_assembly_open, void *, const char *); F(int, mono_jit_exec, void *, void *, int, char **); F(int, mono_environment_exitcode_get, void);
    mono_set_dirs(a[2], a[3]); mono_set_assemblies_path(a[2]); mono_config_parse(0); void *d = mono_jit_init_version("check", "v4.0.30319"), *p = d ? mono_domain_assembly_open(d, a[4]) : 0; if (!p) { printf("cannot open %s\n", a[4]); return 2; }
    int r = mono_jit_exec(d, p, n - 4, a + 4); fflush(stdout); return r ? r : mono_environment_exitcode_get();
}
