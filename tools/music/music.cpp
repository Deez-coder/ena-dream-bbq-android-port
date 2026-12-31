// Repacks the music of a sound bank from Vorbis to FMOD's own ADPCM (FADPCM): nearly four times the size, half the work to play. For levels whose music is many layers at once: Uncanny Streets Bright plays 27.
// Runs once, while setting up, with the FMOD library that is in the app anyway; nothing of FMOD's is in here. Every sound is unpacked again and held against the old one; if one is off, nothing is written.
// From an own study of the format (docs/KNOWLEDGE.md). GPL-3.0-or-later.
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <mutex>
#include <string>
#include <thread>
#include <vector>
#ifdef _WIN32
#include <windows.h>
#define fseeko _fseeki64
static void* Find(void* lib, const char* name) { return (void*)GetProcAddress((HMODULE)lib, name); }
#else
#include <dlfcn.h>
#include <jni.h>
#include <sys/resource.h>
#include <unistd.h>
static void* Find(void* lib, const char* name) { return dlsym(lib, name); }
static JavaVM* java;      // FMOD asks its Java part on the thread it is called from: a thread Java doesn't know gets error 28
#endif
namespace {
typedef int (*Fn)(...);
struct Fmod { Fn Create, Output, Init, Release, Load, Sub, Format, Length, Lock, Unlock, Free; } f;
bool Bind(void* lib)
{
    struct { Fn* to; const char* name; } all[] = { { &f.Create, "FMOD5_System_Create" }, { &f.Output, "FMOD5_System_SetOutput" }, { &f.Init, "FMOD5_System_Init" }, { &f.Release, "FMOD5_System_Release" }, { &f.Load, "FMOD5_System_CreateSound" }, { &f.Sub, "FMOD5_Sound_GetSubSound" },
        { &f.Format, "FMOD5_Sound_GetFormat" }, { &f.Length, "FMOD5_Sound_GetLength" }, { &f.Lock, "FMOD5_Sound_Lock" }, { &f.Unlock, "FMOD5_Sound_Unlock" }, { &f.Free, "FMOD5_Sound_Release" } };
    if (!lib) return false; for (auto& a : all) if (!(*a.to = (Fn)Find(lib, a.name))) return false; return true;
}
constexpr int Vorbis = 15, Fadpcm = 16, Frame = 256, Packed = 140, VorbisData = 11;
struct Extra { uint32_t type; std::vector<uint8_t> data; };
struct Sound { uint64_t mode; std::vector<Extra> extra; uint64_t at, size, to, packed; uint32_t samples; int channels; };
uint32_t U32(const uint8_t* p) { uint32_t v; memcpy(&v, p, 4); return v; }
void Put(std::vector<uint8_t>& to, const void* p, size_t n) { to.insert(to.end(), (const uint8_t*)p, (const uint8_t*)p + n); }
void Set(std::vector<uint8_t>& to, size_t at, uint32_t v) { memcpy(&to[at], &v, 4); }
// everything of a sound file before its data; "first" to "last" of the sounds, their data one after the other
std::vector<uint8_t> Head(const std::vector<uint8_t>& old, const std::vector<Sound>& l, size_t first, size_t last, int format, const std::vector<uint8_t>& names)
{
    std::vector<uint8_t> r = old; uint64_t at = 0;
    for (size_t i = first; i < last; i++)
    {
        const Sound& s = l[i]; std::vector<const Extra*> ex; for (auto& e : s.extra) if (format == Vorbis || e.type != VorbisData) ex.push_back(&e);
        uint64_t m = (s.mode & ~(0x7ffffffull << 7) & ~1ull) | (at / 32) << 7 | (ex.empty() ? 0 : 1); Put(r, &m, 8);
        for (size_t k = 0; k < ex.size(); k++) { uint32_t h = (k + 1 < ex.size()) | (uint32_t)ex[k]->data.size() << 1 | ex[k]->type << 25; Put(r, &h, 4); Put(r, ex[k]->data.data(), ex[k]->data.size()); }
        at += format == Vorbis ? s.size : s.packed;
    }
    while ((r.size() + names.size()) % 32) r.push_back(0);      // the data starts at a multiple of 32
    Set(r, 8, (uint32_t)(last - first)); Set(r, 12, (uint32_t)(r.size() - old.size())); Set(r, 16, (uint32_t)names.size()); Set(r, 20, (uint32_t)at); Set(r, 24, format); r.insert(r.end(), names.begin(), names.end()); return r;
}
const int A[5] = { 0, 60, 122, 115, 98 }, B[5] = { 0, 0, 60, 52, 55 };
// 256 values of one channel become 140 bytes: 8 groups of 32, each with the filter (of 5) and step (of 13) that come closest
void Encode(const int16_t* x, uint32_t samples, int channels, int c, uint8_t* out)
{
    int h1 = 0, h2 = 0; uint32_t frames = (samples + Frame - 1) / Frame;
    for (uint32_t n = 0; n < frames; n++)
    {
        uint8_t* d = out + ((size_t)n * channels + c) * Packed; memset(d, 0, Packed); uint32_t filters = 0, steps = 0; int16_t a = (int16_t)h1, b = (int16_t)h2; memcpy(d + 8, &a, 2); memcpy(d + 10, &b, 2);
        for (int g = 0; g < 8; g++)
        {
            int v[32]; for (int k = 0; k < 32; k++) { uint32_t at = n * Frame + g * 32 + k; v[k] = at < samples ? x[(size_t)at * channels + c] : 0; }
            int64_t low = INT64_MAX; int bf = 0, bs = 0, b1 = 0, b2 = 0; uint8_t best[32], t[32];
            for (int q = 0; q < 5; q++)
            {
                int most = 0, p1 = h1, p2 = h2; for (int k = 0; k < 32; k++) { int e = v[k] - ((p1 * A[q] - p2 * B[q]) >> 6); most = std::max(most, std::abs(e)); p2 = p1; p1 = v[k]; }
                int s0 = 0; while (s0 < 12 && most > (7 << s0)) s0++;
                for (int s = std::max(0, s0 - 1); s <= std::min(12, s0 + 1); s++)
                {
                    int64_t err = 0; p1 = h1; p2 = h2; int half = s > 0 ? 1 << (s - 1) : 0;
                    for (int k = 0; k < 32 && err < low; k++) { int p = p1 * A[q] - p2 * B[q], z = std::clamp((v[k] - (p >> 6) + half) >> s, -8, 7), y = std::clamp((z * (1 << (s + 6)) + p) >> 6, -32768, 32767); t[k] = (uint8_t)(z & 15); int64_t u = v[k] - y; err += u * u; p2 = p1; p1 = y; }
                    if (err < low) { low = err; bf = q; bs = s; b1 = p1; b2 = p2; memcpy(best, t, 32); }
                }
            }
            h1 = b1; h2 = b2; filters |= (uint32_t)bf << (g * 4); steps |= (uint32_t)bs << (g * 4); for (int k = 0; k < 32; k++) d[12 + g * 16 + k / 2] |= (uint8_t)(best[k] << (k % 2 * 4));
        }
        memcpy(d, &filters, 4); memcpy(d + 4, &steps, 4);
    }
}
bool Write(const std::string& file, const std::vector<uint8_t>& head, const uint8_t* data, size_t n) { FILE* o = fopen(file.c_str(), "wb"); if (!o) return false; bool ok = fwrite(head.data(), 1, head.size(), o) == head.size() && fwrite(data, 1, n, o) == n; return fclose(o) == 0 && ok; }
// a file with one sound, unpacked by FMOD into 16 bit
std::string Unpack(void* system, const std::string& file, const Sound& s, std::vector<int16_t>& to)
{
    void *all = nullptr, *one = nullptr, *p = nullptr, *q = nullptr; unsigned len = 0, lp = 0, lq = 0, count = 0; int type, form = 0, ch = 0, bits, r;
    if ((r = f.Load(system, file.c_str(), 0x100u, (void*)nullptr, &all))) return "FMOD can't load it: " + std::to_string(r); std::string bad;
    if ((r = f.Sub(all, 0, &one)) || (r = f.Format(one, &type, &form, &ch, &bits)) || (r = f.Length(one, &count, 2u)) || (r = f.Length(one, &len, 4u)) || (r = f.Lock(one, 0u, len, &p, &q, &lp, &lq))) bad = "FMOD: " + std::to_string(r);
    else
    {
        size_t n = (size_t)s.samples * s.channels, by = form == 5 ? 4 : form == 2 ? 2 : 0; if (ch != s.channels || count != s.samples || !by || lp < n * by) bad = "other length or kind: " + std::to_string(count) + " of " + std::to_string(s.samples) + ", format " + std::to_string(form);
        else { to.resize(n); if (by == 2) memcpy(to.data(), p, n * 2); else for (size_t i = 0; i < n; i++) to[i] = (int16_t)std::clamp((int)std::lrintf(((float*)p)[i] * 32768.f), -32768, 32767); }
        f.Unlock(one, p, q, lp, lq);
    }
    f.Free(all); return bad;
}
// Returns "ok ..." when "out" is ready, else what went wrong; "already": nothing to do
std::string Repack(const char* in, const char* out, const char* scratch, int people)
{
    FILE* i = fopen(in, "rb"); if (!i) return "can't read it"; struct Shut { FILE* f; ~Shut() { if (f) fclose(f); } } shut{ i }; fseeko(i, 0, SEEK_END); uint64_t whole = ftell(i); std::vector<uint8_t> b(std::min<uint64_t>(whole, 4 << 20)); fseeko(i, 0, SEEK_SET); if (fread(b.data(), 1, b.size(), i) != b.size()) return "can't read it";
    if (b.size() < 64 || memcmp(b.data(), "RIFF", 4) || U32(&b[4]) + 8ull != whole) return "not a sound bank";
    size_t snd = 0, sndh = 0, p = 0; for (size_t k = 12; k + 8 <= b.size() && !p; k++) if (!memcmp(&b[k], "SNDH", 4) && U32(&b[k + 4]) == 12) sndh = k + 8; else if (!memcmp(&b[k], "SND ", 4) && k + 8ull + U32(&b[k + 4]) == whole) { snd = k + 4; for (size_t e = k + 8; e < k + 48 && e + 64 < b.size(); e++) if (!memcmp(&b[e], "FSB5", 4)) { p = e; break; } }
    if (!p || !sndh || U32(&b[sndh + 4]) != p || U32(&b[sndh + 8]) != whole - p || U32(&b[p + 4]) != 1) return "another layout";
    uint32_t n = U32(&b[p + 8]), heads = U32(&b[p + 12]), nt = U32(&b[p + 16]), bytes = U32(&b[p + 20]), format = U32(&b[p + 24]); if (format == Fadpcm) return "already"; if (format != Vorbis) return "not Vorbis";
    size_t start = p + 60, data = start + heads + nt; if (data > b.size() || data + (uint64_t)bytes != whole || n == 0 || n > 4096) return "another layout";
    std::vector<uint8_t> head(b.begin() + p, b.begin() + start), names(b.begin() + start + heads, b.begin() + data); std::vector<Sound> l(n); size_t at = start; uint64_t to = 0;
    for (auto& s : l)
    {
        if (at + 8 > start + heads) return "another layout"; memcpy(&s.mode, &b[at], 8); at += 8; s.at = (s.mode >> 7 & 0x7ffffff) * 32; s.channels = (int[]){ 1, 2, 6, 8 }[s.mode >> 5 & 3]; s.samples = (uint32_t)(s.mode >> 34);
        for (bool more = s.mode & 1; more;) { if (at + 4 > start + heads) return "another layout"; uint32_t h = U32(&b[at]); at += 4; uint32_t size = h >> 1 & 0xffffff; if (at + size > start + heads) return "another layout"; s.extra.push_back({ h >> 25, { b.begin() + at, b.begin() + at + size } }); at += size; more = h & 1; }
        s.packed = (((uint64_t)s.samples + Frame - 1) / Frame * Packed * s.channels + 31) & ~31ull; s.to = to; to += s.packed;
    }
    for (size_t k = 0; k < n; k++) { uint64_t end = k + 1 < n ? l[k + 1].at : bytes; if (end <= l[k].at || end > bytes) return "another layout"; l[k].size = end - l[k].at; } if (to >> 31) return "too long";
    std::vector<uint8_t> fresh = Head(head, l, 0, n, Fadpcm, names), top(b.begin(), b.begin() + p); uint64_t size = fresh.size() + to; Set(top, 4, (uint32_t)(p + size - 8)); Set(top, snd, (uint32_t)(p - snd - 4 + size)); Set(top, sndh + 8, (uint32_t)size);
    FILE* o = fopen(out, "wb"); if (!o) return "can't write"; if (fwrite(top.data(), 1, p, o) != p || fwrite(fresh.data(), 1, fresh.size(), o) != fresh.size()) { fclose(o); return "can't write"; }
    // each helper takes the next sound; reading and writing take turns
    std::vector<size_t> order(n); for (size_t k = 0; k < n; k++) order[k] = k; std::sort(order.begin(), order.end(), [&](size_t x, size_t y) { return l[x].samples > l[y].samples; });
    std::atomic<size_t> next{ 0 }; std::mutex file; std::string bad; std::atomic<bool> stop{ false }; auto Fail = [&](const std::string& w) { std::lock_guard<std::mutex> g(file); if (bad.empty()) bad = w; stop = true; };
    std::atomic<int> worst{ 1000 };
    auto Work = [&](int who)
    {
#ifndef _WIN32
        setpriority(PRIO_PROCESS, gettid(), 5); JNIEnv* env = nullptr; bool joined = java && java->GetEnv((void**)&env, JNI_VERSION_1_6) == JNI_EDETACHED && java->AttachCurrentThread(&env, nullptr) == JNI_OK;
#endif
        void* system = nullptr; int r; { std::lock_guard<std::mutex> g(file); const char* at = "create"; if (!(r = f.Create(&system, 0x00020222u))) { at = "output"; if (!(r = f.Output(system, 2))) { at = "init"; r = f.Init(system, 4, 0u, (void*)nullptr); } } if (r) { if (bad.empty()) bad = "FMOD doesn't start: " + std::to_string(r) + " at " + at + ", helper " + std::to_string(who); stop = true; } }
        std::string one = std::string(scratch) + "/music" + std::to_string(who) + ".fsb"; std::vector<uint8_t> raw, made; std::vector<int16_t> x, y;
        for (size_t k; !stop && (k = next++) < n;)
        {
            const Sound& s = l[order[k]]; std::string name = "sound " + std::to_string(order[k]) + ": ", w; raw.resize(s.size);
            { std::lock_guard<std::mutex> g(file); if (fseeko(i, data + s.at, SEEK_SET) || fread(raw.data(), 1, raw.size(), i) != raw.size()) w = "can't read"; }
            if (w.empty() && !Write(one, Head(head, l, order[k], order[k] + 1, Vorbis, {}), raw.data(), raw.size())) w = "no room"; if (w.empty()) w = Unpack(system, one, s, x); if (!w.empty()) { Fail(name + w); break; }
            made.assign(s.packed, 0); for (int c = 0; c < s.channels; c++) Encode(x.data(), s.samples, s.channels, c, made.data());
            if (!Write(one, Head(head, l, order[k], order[k] + 1, Fadpcm, {}), made.data(), made.size())) w = "no room"; else w = Unpack(system, one, s, y); if (!w.empty()) { Fail(name + "new, " + w); break; }
            double e = 0, loud = 0; for (size_t j = 0; j < x.size(); j++) { double u = x[j] - y[j]; e += u * u; loud += (double)x[j] * x[j]; } double db = 10 * std::log10((loud + 1) / (e + 1)); int now = worst; while (db < now && !worst.compare_exchange_weak(now, (int)db)) { }
            if (db < 20 && e / x.size() > 16) { Fail(name + "sounds different, " + std::to_string((int)db) + " dB"); break; }
            { std::lock_guard<std::mutex> g(file); if (fseeko(o, p + fresh.size() + s.to, SEEK_SET) || fwrite(made.data(), 1, made.size(), o) != made.size()) w = "no room"; } if (!w.empty()) Fail(name + w);
        }
        remove(one.c_str()); if (system) f.Release(system);
#ifndef _WIN32
        if (joined) java->DetachCurrentThread(); setpriority(PRIO_PROCESS, gettid(), 0);
#endif
    };
    std::vector<std::thread> team; for (int t = 1; t < people; t++) team.emplace_back(Work, t); Work(0); for (auto& t : team) t.join();
#ifndef _WIN32
    fflush(o); fsync(fileno(o));
#endif
    if (fclose(o) && bad.empty()) bad = "no room"; if (bad.empty()) { FILE* c = fopen(out, "rb"); fseeko(c, 0, SEEK_END); if ((uint64_t)ftell(c) != p + size) bad = "not whole"; fclose(c); } if (!bad.empty()) { remove(out); return bad; }
    char said[160]; snprintf(said, sizeof said, "ok %u sounds, %.0f to %.0f MB, at least %d dB like the old", n, whole / 1e6, (p + size) / 1e6, worst.load()); return said;
}
}
#ifdef _WIN32
// music.exe <fmodstudio.dll> <bank> <new bank> <folder for scraps> <threads>
int main(int c, char** a) { if (c < 6 || !Bind((void*)LoadLibraryA(a[1]))) { puts("no FMOD"); return 2; } std::string r = Repack(a[2], a[3], a[4], atoi(a[5])); puts(r.c_str()); return r.rfind("ok ", 0) ? 1 : 0; }
#else
extern "C" JNIEXPORT jstring JNICALL Java_com_enaport_launcher_Music_repack(JNIEnv* e, jclass, jstring in, jstring out, jstring scratch, jint people)
{
    e->GetJavaVM(&java); std::string s[3]; int k = 0; for (jstring j : { in, out, scratch }) { const char* t = e->GetStringUTFChars(j, nullptr); s[k++] = t; e->ReleaseStringUTFChars(j, t); }
    std::string r = Bind(dlopen("libfmod.so", RTLD_NOW)) ? Repack(s[0].c_str(), s[1].c_str(), s[2].c_str(), people) : "no FMOD"; return e->NewStringUTF(r.c_str());
}
#endif
