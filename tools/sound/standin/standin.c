// A silent stand-in for FMOD's library, for tests: written by us from the function signatures, holds nothing of FMOD. GPL-3.0-or-later.
// It writes down every call as text with the values that arrived, fills the answers with known values, and calls the game back, partly from a thread of its own.
// PC: one library with both halves (-DCORE -DSTUDIO), as in the game. Android: libfmod.so (-DCORE) and libfmodstudio.so (-DSTUDIO, needs the first).
#include <stdint.h>
#include <stdio.h>
#include <stdarg.h>
#include <string.h>
#ifdef _WIN32
#include <windows.h>
#define API __declspec(dllexport)
typedef DWORD tret; typedef HANDLE thr;
#define RUN(t, f, p) ((t = CreateThread(0, 0, f, p, 0, 0)) != 0)
#define JOIN(t) (WaitForSingleObject(t, INFINITE), CloseHandle(t))
#define TCALL WINAPI
#define THREAD() ((int)GetCurrentThreadId())
#define SLEEP(ms) Sleep(ms)
#else
#include <pthread.h>
#include <unistd.h>
#define API __attribute__((visibility("default")))
typedef void *tret; typedef pthread_t thr;
#define RUN(t, f, p) (pthread_create(&t, 0, f, p) == 0)
#define JOIN(t) pthread_join(t, 0)
#define TCALL
#define THREAD() gettid()
#define SLEEP(ms) usleep((ms) * 1000)
#endif
typedef void *H; typedef int R; typedef int B; typedef const char *S;
typedef struct { float x, y, z; } V3; typedef struct { V3 position, velocity, forward, up; } A3; typedef struct { uint32_t a; uint16_t b, c; uint8_t d[8]; } GUID_; typedef struct { uint32_t a, b; } PID;
typedef struct { S name; PID id; float min, max, def; int type; uint32_t flags; GUID_ guid; } PARAM;
typedef struct { int size; uint32_t length, fileoffset; int channels, frequency, format; uint32_t decode; int initialsub, numsub; int *list; int listnum; H pcmread, pcmset, nonblock; S dls, key; int poly; H user; int type; H open, close, read, seek, aread, acancel, fuser; int fbuf, order; H group; uint32_t seekpos; int seektype, ignore; uint32_t audioqueue, minmidi; int threadid; H guid; } EXINFO; _Static_assert(sizeof(EXINFO) == 224, "size");
typedef struct { S name; H sound; int sub; } PROG; typedef struct { S name; int pos; } MARK; typedef struct { int bar, beat, pos; float tempo; int upper, lower; } BEAT;
_Static_assert(sizeof(PARAM) == 56 && sizeof(PROG) == 24 && sizeof(A3) == 48, "size");
typedef R (*EVCB)(uint32_t type, H ev, H params); typedef R (*SYSCB)(H sys, uint32_t type, H a, H b, H user);

API void EnaStandIn_Note(const char *f, ...); API H EnaStandIn_New(void);
#define NOTE EnaStandIn_Note
#define NEW EnaStandIn_New
#ifdef CORE
static char last[1024]; static int count, handles = 0x1000;
API void EnaStandIn_Note(const char *f, ...) { va_list a; va_start(a, f); char t[1024]; vsnprintf(t, sizeof t, f, a); va_end(a); memcpy(last, t, sizeof last); __atomic_add_fetch(&count, 1, __ATOMIC_RELAXED); }
API H EnaStandIn_New(void) { return (H)(intptr_t)__atomic_add_fetch(&handles, 16, __ATOMIC_RELAXED); }
API int EnaStandIn_Version(void) { return 1; }
API int EnaStandIn_Last(char *out, int n) { snprintf(out, n, "%s", last); return count; }
API R FMOD5_ChannelGroup_GetDSP(H a, int i, H *d) { NOTE("GetDSP %p %d", a, i); *d = NEW(); return 0; }
API R FMOD5_ChannelGroup_GetNumDSPs(H a, int *n) { NOTE("GetNumDSPs %p", a); *n = 3; return 0; }
API R FMOD5_DSP_GetInfo(H a, char *name, uint32_t *v, int *c, int *w, int *h) { NOTE("GetInfo %p", a); if (name) strcpy(name, "stand-in dsp"); *v = 0x10203; *c = 2; *w = 3; *h = 4; return 0; }
API R FMOD5_DSP_GetMeteringEnabled(H a, B *i, B *o) { NOTE("GetMeteringEnabled %p", a); *i = 0; *o = 1; return 0; }
API R FMOD5_DSP_SetMeteringEnabled(H a, B i, B o) { NOTE("SetMeteringEnabled %p %d %d", a, i, o); return 0; }
typedef struct { int samples; float peak[32], rms[32]; short channels; } METER;
API R FMOD5_DSP_GetMeteringInfo(H a, METER *in, METER *out) { NOTE("GetMeteringInfo %p %p", a, (H)in); if (out) { memset(out, 0, sizeof *out); out->samples = 512; out->channels = 2; for (int i = 0; i < 32; i++) { out->peak[i] = i * .5f / 1000; out->rms[i] = i * .25f / 1000; } } return 0; }
API R FMOD5_DSP_SetParameterData(H a, int i, H d, uint32_t n) { NOTE("SetParameterData %p %d %u first=%d last=%d", a, i, n, n ? ((uint8_t *)d)[0] : -1, n ? ((uint8_t *)d)[n - 1] : -1); return 0; }
API R FMOD5_Memory_GetStats(int *c, int *m, B block) { NOTE("GetStats %d", block); *c = 11 << 20; *m = 22 << 20; return 0; }
API R FMOD5_Sound_Release(H a) { NOTE("Sound_Release %p", a); return 0; }
API R FMOD5_System_CreateSound(H a, S name, uint32_t mode, EXINFO *x, H *s) { NOTE("CreateSound %p \"%s\" %u size=%d length=%u seektype=%d threadid=%d", a, name, mode, x ? x->size : -1, x ? x->length : 0, x ? x->seektype : 0, x ? x->threadid : 0); *s = NEW(); return x && x->size != (int)sizeof(EXINFO) ? 31 : 0; }
API R FMOD5_System_Get3DListenerAttributes(H a, int i, V3 *p, V3 *v, V3 *f, V3 *u) { NOTE("Get3DListener %p %d", a, i); V3 n[4] = { { 1, 2, 3 }, { 4, 5, 6 }, { 7, 8, 9 }, { 10, 11, 12 } }; if (p) *p = n[0]; if (v) *v = n[1]; if (f) *f = n[2]; if (u) *u = n[3]; return 0; }
API R FMOD5_System_GetChannelsPlaying(H a, int *n, int *r) { NOTE("GetChannelsPlaying %p", a); *n = 9; if (r) *r = 7; return 0; }
API R FMOD5_System_GetMasterChannelGroup(H a, H *g) { NOTE("GetMasterChannelGroup %p", a); *g = NEW(); return 0; }
API R FMOD5_System_LoadPlugin(H a, S name, uint32_t *h, uint32_t prio) { NOTE("LoadPlugin %p \"%s\" %u", a, name, prio); *h = 77; return 0; }
API R FMOD5_System_MixerResume(H a) { NOTE("MixerResume %p", a); return 0; }
API R FMOD5_System_MixerSuspend(H a) { NOTE("MixerSuspend %p", a); return 0; }
typedef struct { int size, mpeg, adpcm, xma, vorbis, at9, fadpcm, pcm, asio; H asiolist, speakers; float vol0; uint32_t decode; uint16_t port; uint32_t fade; float centre; int reverb, pool, resampler; uint32_t seed; int conv, opus, spatial; } ADV;
_Static_assert(sizeof(ADV) == 104 && sizeof(METER) == 264, "size");
API R FMOD5_System_SetAdvancedSettings(H a, ADV *s) { NOTE("SetAdvanced %p size=%d vorbis=%d fadpcm=%d vol0=%g port=%u seed=%u opus=%d", a, s->size, s->vorbis, s->fadpcm, s->vol0, s->port, s->seed, s->opus); return s->size == (int)sizeof(ADV) ? 0 : 31; }
static SYSCB syscb; API R FMOD5_System_SetCallback(H a, SYSCB cb, uint32_t mask) { NOTE("System_SetCallback %p %s %u", a, cb ? "set" : "none", mask); syscb = cb; return 0; }
typedef struct { int result, type; H instance; S name, params; } ERRINFO;
API int EnaStandIn_FireSystem(void) { if (!syscb) return -1; ERRINFO e = { 30, 4, (H)0x1234, "Stand::in", "1, 2" }; return syscb((H)0x77, 0x80, &e, 0, (H)0x55); }
API R FMOD5_System_SetDSPBufferSize(H a, uint32_t l, int n) { NOTE("SetDSPBufferSize %p %u %d", a, l, n); return 0; }
API R FMOD5_System_SetOutput(H a, int o) { NOTE("SetOutput %p %d", a, o); return 0; }
API R FMOD5_System_SetSoftwareChannels(H a, int n) { NOTE("SetSoftwareChannels %p %d", a, n); return 0; }
API R FMOD5_System_SetSoftwareFormat(H a, int rate, int mode, int raw) { NOTE("SetSoftwareFormat %p %d %d %d", a, rate, mode, raw); return 0; }
API R FMOD5_Thread_SetAttributes(int t, int64_t aff, int prio, uint32_t stack) { NOTE("Thread %d %lld %d %u", t, (long long)aff, prio, stack); return 0; }
#endif

#ifdef STUDIO
typedef struct { H h, desc, user; EVCB cb; uint32_t mask; int told; } EV; static EV evs[4096]; static int nev;
static EV *Ev(H h) { for (int i = nev < 4096 ? nev : 4096; i-- > 0;) if (evs[i].h == h) return &evs[i]; return 0; }
static void Param(PARAM *p) { static const PARAM x = { "Stand-in parameter", { 0x11111111, 0x22222222 }, -1.5f, 9.5f, 2.25f, 3, 5, { 0xA1B2C3D4, 0x1122, 0x3344, { 1, 2, 3, 4, 5, 6, 7, 8 } } }; *p = x; }
static R Path(char *out, int n, int *need, S text) { int l = (int)strlen(text) + 1; if (need) *need = l; if (!out || n < l) return out ? 65 : 0; memcpy(out, text, l); return 0; }      // 65: too short
#define A3F "%g,%g,%g %g,%g,%g %g,%g,%g %g,%g,%g"
#define A3V(a) (a)->position.x, (a)->position.y, (a)->position.z, (a)->velocity.x, (a)->velocity.y, (a)->velocity.z, (a)->forward.x, (a)->forward.y, (a)->forward.z, (a)->up.x, (a)->up.y, (a)->up.z
// a voice line, the way FMOD does it: its own thread asks for a sound, gives it back, and says goodbye
static tret TCALL Voice(void *p) { EV e = *(EV *)p; PROG g = { "stand-in voice", 0, -7 }; SLEEP(20); R a = e.cb(0x80, e.h, &g); PROG got = g; SLEEP(20); R b = e.cb(0x100, e.h, &g); R c = e.cb(2, e.h, 0); NOTE("Voice results=%d,%d,%d sound=%d sub=%d thread=%d", a, b, c, got.sound != 0, got.sub, THREAD()); return 0; }
API int EnaStandIn_Voice(H h, int wait) { EV *e = Ev(h); thr t; if (!e || !e->cb || !RUN(t, Voice, e)) return -1; if (wait) JOIN(t); else
#ifdef _WIN32
    CloseHandle(t);
#else
    pthread_detach(t);
#endif
    return 0; }
API int EnaStandIn_Thread(void) { return THREAD(); }
API int EnaStandIn_Music(H h) { EV *e = Ev(h); if (!e || !e->cb) return -1; BEAT b = { 1, 2, 3456, 120.5f, 4, 8 }; MARK m = { "Stand-in m\xC3\xA4rker", 789 }; R x = e->cb(0x1000, h, &b), y = e->cb(0x800, h, &m); return x | y; }
API R FMOD_Studio_Bank_GetBusCount(H a, int *n) { NOTE("GetBusCount %p", a); *n = 2; return 0; }
API R FMOD_Studio_Bank_GetBusList(H a, H *l, int cap, int *n) { NOTE("GetBusList %p %d", a, cap); int k = cap < 2 ? cap : 2; for (int i = 0; i < k; i++) l[i] = (H)(intptr_t)(0xB000 + i); *n = k; return 0; }
API R FMOD_Studio_Bank_GetSampleLoadingState(H a, int *s) { NOTE("Bank_GetSampleLoadingState %p", a); *s = 3; return 0; }
API R FMOD_Studio_Bank_LoadSampleData(H a) { NOTE("Bank_LoadSampleData %p", a); return 0; }
API R FMOD_Studio_Bank_Unload(H a) { NOTE("Bank_Unload %p", a); return 0; }
API R FMOD_Studio_Bus_GetChannelGroup(H a, H *g) { NOTE("Bus_GetChannelGroup %p", a); *g = NEW(); return 0; }
API R FMOD_Studio_Bus_GetPath(H a, char *o, int n, int *need) { NOTE("Bus_GetPath %p %d", a, n); return Path(o, n, need, "bus:/stand-in"); }
API R FMOD_Studio_Bus_LockChannelGroup(H a) { NOTE("Lock %p", a); return 0; }
API R FMOD_Studio_Bus_SetMute(H a, B m) { NOTE("Bus_SetMute %p %d", a, m); return 0; }
API R FMOD_Studio_Bus_SetPaused(H a, B m) { NOTE("Bus_SetPaused %p %d", a, m); return 0; }
API R FMOD_Studio_Bus_SetVolume(H a, float v) { NOTE("Bus_SetVolume %p %g", a, v); return 0; }
API R FMOD_Studio_Bus_StopAllEvents(H a, int m) { NOTE("Bus_StopAllEvents %p %d", a, m); return 0; }
API R FMOD_Studio_Bus_UnlockChannelGroup(H a) { NOTE("Unlock %p", a); return 0; }
API R FMOD_Studio_EventDescription_CreateInstance(H a, H *e) { NOTE("CreateInstance %p", a); int i = __atomic_fetch_add(&nev, 1, __ATOMIC_RELAXED); if (i >= 4096) { nev = 0; i = 0; } EV v = { NEW(), a, 0, 0, 0, 0 }; evs[i] = v; *e = v.h; return 0; }
API R FMOD_Studio_EventDescription_GetMinMaxDistance(H a, float *n, float *x) { NOTE("GetMinMax %p", a); *n = 1.5f; *x = 40.25f; return 0; }
API R FMOD_Studio_EventDescription_GetParameterDescriptionByID(H a, PID id, PARAM *p) { NOTE("ParamByID %p %u,%u", a, id.a, id.b); Param(p); return 0; }
API R FMOD_Studio_EventDescription_GetParameterDescriptionByIndex(H a, int i, PARAM *p) { NOTE("ParamByIndex %p %d", a, i); Param(p); return 0; }
API R FMOD_Studio_EventDescription_GetParameterDescriptionByName(H a, S n, PARAM *p) { NOTE("ParamByName %p \"%s\"", a, n); Param(p); return 0; }
API R FMOD_Studio_EventDescription_GetParameterDescriptionCount(H a, int *n) { NOTE("ParamCount %p", a); *n = 0; return 0; }
API R FMOD_Studio_EventDescription_GetPath(H a, char *o, int n, int *need) { NOTE("Event_GetPath %p %d", a, n); return Path(o, n, need, "event:/Stand-in/M\xC3\xBCsik"); }
API R FMOD_Studio_EventDescription_GetSampleLoadingState(H a, int *s) { NOTE("Event_GetSampleLoadingState %p", a); *s = 3; return 0; }
API R FMOD_Studio_EventDescription_Is3D(H a, B *b) { NOTE("Is3D %p", a); *b = 1; return 0; }
API R FMOD_Studio_EventDescription_IsOneshot(H a, B *b) { NOTE("IsOneshot %p", a); *b = 1; return 0; }
API R FMOD_Studio_EventDescription_IsSnapshot(H a, B *b) { NOTE("IsSnapshot %p", a); *b = 0; return 0; }
API B FMOD_Studio_EventDescription_IsValid(H a) { return a != 0; }
API R FMOD_Studio_EventDescription_LoadSampleData(H a) { NOTE("Event_LoadSampleData %p", a); return 0; }
API R FMOD_Studio_EventDescription_UnloadSampleData(H a) { NOTE("Event_UnloadSampleData %p", a); return 0; }
API R FMOD_Studio_EventInstance_GetChannelGroup(H a, H *g) { NOTE("Event_GetChannelGroup %p", a); *g = NEW(); return 0; }
API R FMOD_Studio_EventInstance_GetDescription(H a, H *d) { NOTE("GetDescription %p", a); EV *e = Ev(a); *d = e ? e->desc : 0; return e ? 0 : 30; }
API R FMOD_Studio_EventInstance_GetPaused(H a, B *b) { NOTE("GetPaused %p", a); *b = 1; return 0; }
API R FMOD_Studio_EventInstance_GetPlaybackState(H a, int *s) { NOTE("GetPlaybackState %p", a); *s = 2; return 0; }
API R FMOD_Studio_EventInstance_GetTimelinePosition(H a, int *p) { NOTE("GetTimelinePosition %p", a); *p = 4321; return 0; }
API R FMOD_Studio_EventInstance_GetUserData(H a, H *u) { EV *e = Ev(a); *u = e ? e->user : 0; return 0; }
API B FMOD_Studio_EventInstance_IsValid(H a) { return a != 0; }
API R FMOD_Studio_EventInstance_Release(H a) { NOTE("Release %p", a); return 0; }
API R FMOD_Studio_EventInstance_Set3DAttributes(H a, A3 *t) { NOTE("Set3D %p " A3F, a, A3V(t)); return 0; }
API R FMOD_Studio_EventInstance_SetCallback(H a, EVCB cb, uint32_t mask) { NOTE("Event_SetCallback %p %s %u", a, cb ? "set" : "none", mask); EV *e = Ev(a); if (!e) return 30; e->cb = cb; e->mask = mask; return 0; }
API R FMOD_Studio_EventInstance_SetParameterByID(H a, PID id, float v, B now) { NOTE("SetParamByID %p %u,%u %g %d", a, id.a, id.b, v, now); return 0; }
API R FMOD_Studio_EventInstance_SetParameterByName(H a, S n, float v, B now) { NOTE("SetParamByName %p \"%s\" %g %d", a, n, v, now); return 0; }
API R FMOD_Studio_EventInstance_SetPaused(H a, B b) { NOTE("Event_SetPaused %p %d", a, b); return 0; }
API R FMOD_Studio_EventInstance_SetPitch(H a, float v) { NOTE("SetPitch %p %g", a, v); return 0; }
API R FMOD_Studio_EventInstance_SetProperty(H a, int i, float v) { NOTE("SetProperty %p %d %g", a, i, v); return 0; }
API R FMOD_Studio_EventInstance_SetTimelinePosition(H a, int v) { NOTE("SetTimelinePosition %p %d", a, v); return 0; }
API R FMOD_Studio_EventInstance_SetUserData(H a, H u) { NOTE("SetUserData %p", a); EV *e = Ev(a); if (e) e->user = u; return 0; }
API R FMOD_Studio_EventInstance_SetVolume(H a, float v) { NOTE("Event_SetVolume %p %g", a, v); return 0; }
API R FMOD_Studio_EventInstance_Start(H a) { NOTE("Start %p", a); EV *e = Ev(a); if (e && e->cb && e->mask & 0x80 && !e->told) { e->told = 1; EnaStandIn_Voice(a, 0); } return 0; }
API R FMOD_Studio_EventInstance_Stop(H a, int m) { NOTE("Stop %p %d", a, m); return 0; }
API R FMOD_Studio_ParseID(S t, GUID_ *g) { NOTE("ParseID \"%s\"", t); GUID_ x = { 0xA1B2C3D4, 0x1122, 0x3344, { 1, 2, 3, 4, 5, 6, 7, 8 } }; *g = x; return 0; }
API R FMOD_Studio_System_Create(H *s, uint32_t v) { NOTE("Create %x", v); *s = NEW(); return 0; }
API R FMOD_Studio_System_FlushCommands(H a) { NOTE("FlushCommands %p", a); return 0; }
API R FMOD_Studio_System_FlushSampleLoading(H a) { NOTE("FlushSampleLoading %p", a); return 0; }
API R FMOD_Studio_System_GetBankCount(H a, int *n) { NOTE("GetBankCount %p", a); *n = 2; return 0; }
API R FMOD_Studio_System_GetBankList(H a, H *l, int cap, int *n) { NOTE("GetBankList %p %d", a, cap); int k = cap < 2 ? cap : 2; for (int i = 0; i < k; i++) l[i] = (H)(intptr_t)(0xBA00 + i); *n = k; return 0; }
API R FMOD_Studio_System_GetBus(H a, S p, H *b) { NOTE("GetBus %p \"%s\"", a, p); *b = NEW(); return 0; }
API R FMOD_Studio_System_GetCoreSystem(H a, H *c) { NOTE("GetCoreSystem %p", a); *c = NEW(); return 0; }
API R FMOD_Studio_System_GetCPUUsage(H a, float *u, float *c) { NOTE("GetCPUUsage %p", a); if (u) *u = 1.25f; if (c) for (int i = 0; i < 6; i++) c[i] = i + .5f; return 0; }
API R FMOD_Studio_System_GetEventByID(H a, GUID_ *g, H *e) { NOTE("GetEventByID %p %08x-%04x-%04x-%02x..%02x", a, g->a, g->b, g->c, g->d[0], g->d[7]); *e = NEW(); return 0; }
API R FMOD_Studio_System_GetParameterDescriptionByName(H a, S n, PARAM *p) { NOTE("System_ParamByName %p \"%s\"", a, n); Param(p); return 0; }
typedef struct { S name; uint32_t mode; EXINFO x; int sub; } SOUND;
API R FMOD_Studio_System_GetSoundInfo(H a, S key, SOUND *s) { NOTE("GetSoundInfo %p \"%s\"", a, key); memset(s, 0, sizeof *s); s->name = "stand-in.fsb"; s->mode = 0x40; s->x.size = sizeof(EXINFO); s->x.length = 5555; s->x.seektype = 6; s->x.threadid = 88; s->sub = 12; return 0; }
API R FMOD_Studio_System_GetVCA(H a, S p, H *b) { NOTE("GetVCA %p \"%s\"", a, p); *b = NEW(); return 0; }
API R FMOD_Studio_System_Initialize(H a, int n, uint32_t s, uint32_t c, H x) { NOTE("Initialize %p %d %u %u %p", a, n, s, c, x); return 0; }
API B FMOD_Studio_System_IsValid(H a) { return a != 0; }
API R FMOD_Studio_System_LoadBankFile(H a, S p, uint32_t f, H *b) { NOTE("LoadBankFile %p \"%s\" %u", a, p, f); FILE *t = fopen(p, "rb"); char h[4] = { 0 }; if (t) { fread(h, 1, 4, t); fclose(t); } *b = NEW(); return memcmp(h, "RIFF", 4) ? 18 : 0; }      // 18: file not found
API R FMOD_Studio_System_LoadBankMemory(H a, uint8_t *d, int n, int mode, uint32_t f, H *b) { NOTE("LoadBankMemory %p %d %d %u first=%d last=%d", a, n, mode, f, d[0], d[n - 1]); *b = NEW(); return 0; }
API R FMOD_Studio_System_LookupID(H a, S p, GUID_ *g) { NOTE("LookupID %p \"%s\"", a, p); GUID_ x = { 0xA1B2C3D4, 0x1122, 0x3344, { 1, 2, 3, 4, 5, 6, 7, 8 } }; *g = x; return 0; }
API R FMOD_Studio_System_Release(H a) { NOTE("System_Release %p", a); return 0; }
typedef struct { int size; uint32_t cmd, handle; int period, idle; uint32_t stream; S key; } SADV;
API R FMOD_Studio_System_SetAdvancedSettings(H a, SADV *s) { NOTE("Studio_SetAdvanced %p size=%d idle=%d key=\"%s\"", a, s->size, s->idle, s->key ? s->key : ""); return 0; }
API R FMOD_Studio_System_SetListenerAttributes(H a, int i, A3 *t, V3 *p) { char x[64] = "none"; if (p) snprintf(x, 64, "%g,%g,%g", p->x, p->y, p->z); NOTE("SetListener %p %d " A3F " %s", a, i, A3V(t), x); return 0; }
API R FMOD_Studio_System_SetNumListeners(H a, int n) { NOTE("SetNumListeners %p %d", a, n); return 0; }
API R FMOD_Studio_System_SetParameterByID(H a, PID id, float v, B now) { NOTE("System_SetParamByID %p %u,%u %g %d", a, id.a, id.b, v, now); return 0; }
API R FMOD_Studio_System_SetParameterByName(H a, S n, float v, B now) { NOTE("System_SetParamByName %p \"%s\" %g %d", a, n, v, now); return 0; }
API R FMOD_Studio_System_Update(H a)      // music callbacks come from here, on the game's thread, as FMOD does with "deferred callbacks"
{
    for (int i = 0; i < nev && i < 4096; i++) if (evs[i].cb && !evs[i].told && (evs[i].mask & 0x1880) == 0x1800) { evs[i].told = 1; EnaStandIn_Music(evs[i].h); } return 0;
}
#endif
