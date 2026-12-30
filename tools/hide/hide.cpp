// What the player can't see because something solid stands in front of it. The big solid surfaces are drawn into a small depth picture on the processor, then the box of every far thing is held against it.
// Made just before each picture for the camera as it is, so nothing appears late. Errs on the side of showing: surfaces count only from their front, only where they cover the middle of a pixel, at their
// far edge within it; boxes count from their nearest corner, one pixel wider on every side. Shapes come from a file made by converter/Walls.cs. From an earlier port by the author. GPL-3.0-or-later.
#include <algorithm>
#include <atomic>
#include <chrono>
#include <cmath>
#include <condition_variable>
#include <functional>
#include <mutex>
#include <thread>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <map>
#include <unordered_map>
#include <vector>
#ifdef __ANDROID__
#include <sys/resource.h>
#include <unistd.h>
#endif
#ifdef _WIN32
#define API extern "C" __declspec(dllexport)
#else
#define API extern "C" __attribute__((visibility("default")))
#endif
namespace {
constexpr int W = 512, H = 256, T = 8;                       // depth holds 1/distance: 0 = nothing there, larger = nearer
struct Part { uint32_t corners, indices; uint64_t at; };
struct Kind { float half[3]; uint32_t indices; std::vector<Part> parts; };
struct Solid { std::vector<float> v; std::vector<uint16_t> i; float mid[3], half[3], radius; bool on; int flat = -1; float rough = 0; int owner = -1; };      // flat: the same piece of ground as two triangles, "rough" metres lower at most. owner: the number it was given out as; a wall cut into squares is several of these in a row
struct Box { float mid[3], half[3], from; bool on, hidden; float small = -1; }; float tiny;      // small: left out as well when its size by its distance is under "tiny"; -1 never, 0 the box itself is the size
std::unordered_map<uint64_t, std::vector<Kind>> kinds; FILE* file; long pointsAt, cornersAt; std::vector<Solid> solids; std::vector<Box> boxes;
alignas(64) float depth[W * H]; alignas(64) float tile[(W / T) * (H / T)]; int stats[8];
uint64_t Key(uint32_t name, uint32_t corners) { return (uint64_t)name << 32 | corners; }

// A little ahead of ordinary threads: somebody waits for this
void Quick()
{
#ifdef __ANDROID__
    setpriority(PRIO_PROCESS, gettid(), -6);
#endif
}
// Helpers that share the work: each picks the next piece until none are left; the caller works too.
struct Team
{
    std::vector<std::thread> people; std::mutex m; std::condition_variable go; std::function<void(int)> job; std::atomic<int> next{ 0 }, left{ 0 }, inside{ 0 }; int pieces = 0; unsigned round = 0; bool stop = false, shared = false;
    void Work() { for (int i; (i = next.fetch_add(1)) < pieces;) { job(i); left.fetch_sub(1); } }
    void Size(int n) { { std::lock_guard<std::mutex> l(m); stop = true; } go.notify_all(); for (auto& t : people) t.join(); people.clear(); stop = false; unsigned now = round; for (int i = 0; i < n; i++) people.emplace_back([this, now] { Quick(); unsigned seen = now; std::unique_lock<std::mutex> l(m); for (;;) { go.wait(l, [&] { return stop || round != seen; }); if (stop) return; seen = round; inside++; l.unlock(); Work(); inside--; l.lock(); } }); }
    // Joins whatever is being worked on until "over" says so
    template<class F> void Help(const F& over) { unsigned seen = ~0u; while (!over()) { std::unique_lock<std::mutex> l(m); if (round != seen && next.load() < pieces) { seen = round; inside++; l.unlock(); Work(); inside--; } else { l.unlock(); std::this_thread::yield(); } } }
    void Do(int n, const std::function<void(int)>& f) { if (n < 2 || (people.empty() && !shared)) { for (int i = 0; i < n; i++) f(i); return; } for (;;) { std::unique_lock<std::mutex> l(m); if (inside.load()) { l.unlock(); std::this_thread::yield(); continue; } job = f; pieces = n; left = n; next = 0; round++; break; } go.notify_all();      /* nobody may still be busy with the last job */ Work(); while (left.load()) std::this_thread::yield(); }
};
Team& team() { static Team* t = new Team; return *t; }
struct Face { float x[3], dx[3]; float y0[3], y1[3]; bool right[3]; float z, zx, zy; short top, bottom; };      // an edge: where it is at y = 0, its slope, its reach
bool Triangle(const float* a, const float* b, const float* c, Face& f)      // x, y in pixels, 1/w; front faces only
{
    float ax = b[0] - a[0], ay = b[1] - a[1], bx = c[0] - a[0], by = c[1] - a[1], area = ax * by - ay * bx; if (area <= .02f) return false;
    float lo = std::min({ a[1], b[1], c[1] }), hi = std::max({ a[1], b[1], c[1] }); int y0 = (int)std::ceil(std::max(lo, 0.f) - .5f), y1 = (int)std::floor(std::min(hi, (float)H) - .5f); if (y0 > y1) return false;
    float az = b[2] - a[2], bz = c[2] - a[2]; f.zx = (az * by - bz * ay) / area; f.zy = (bz * ax - az * bx) / area; f.z = a[2] - f.zx * (a[0] - .5f) - f.zy * (a[1] - .5f) - .5f * (std::fabs(f.zx) + std::fabs(f.zy)); f.top = (short)std::max(0, y0); f.bottom = (short)std::min(H - 1, y1);
    const float* p[4] = { a, b, c, a }; for (int e = 0; e < 3; e++) { const float *s = p[e], *t = p[e + 1]; float dy = t[1] - s[1]; f.right[e] = dy > 0; f.y0[e] = std::min(s[1], t[1]); f.y1[e] = std::max(s[1], t[1]); f.dx[e] = dy == 0 ? 0 : (t[0] - s[0]) / dy; f.x[e] = s[0] - s[1] * f.dx[e]; if (dy == 0) f.y1[e] = -1e9f; } return true;
}
void Fill(const Face& f, int from, int to)
{
    for (int y = std::max((int)f.top, from), last = std::min((int)f.bottom, to); y <= last; y++)
    {
        float l = 0, r = (float)W, cy = y + .5f; for (int e = 0; e < 3; e++) { if (cy < f.y0[e] || cy > f.y1[e]) continue; float x = f.x[e] + cy * f.dx[e]; if (f.right[e]) r = std::min(r, x); else l = std::max(l, x); }
        int x0 = (int)std::ceil(l - .501f), x1 = std::min(W - 1, (int)std::floor(r - .499f)); if (x0 < 0) x0 = 0; float* d = depth + y * W; float z = f.z + f.zy * y; for (int x = x0; x <= x1; x++) { float q = z + f.zx * x; d[x] = d[x] > q ? d[x] : q; }
    }
}
struct View { const float *vp, *eye; float pl[4][4]; };
bool Outside(const View& v, const float* m, const float* h) { bool out = false; for (auto& p : v.pl) out |= p[0] * m[0] + p[1] * m[1] + p[2] * m[2] + p[3] < -(std::fabs(p[0]) * h[0] + std::fabs(p[1]) * h[1] + std::fabs(p[2]) * h[2]); return out; }
bool Behind(const View& v, const float* m, const float* h)      // is all of this box behind what has been drawn?
{
    const float* vp = v.vp; float x0 = 1e30f, x1 = -1e30f, y0 = 1e30f, y1 = -1e30f, wn = 1e30f;
    for (int c = 0; c < 8; c++) { float px = m[0] + (c & 1 ? h[0] : -h[0]), py = m[1] + (c & 2 ? h[1] : -h[1]), pz = m[2] + (c & 4 ? h[2] : -h[2]), w = vp[3] * px + vp[7] * py + vp[11] * pz + vp[15]; if (w < .05f) return false; wn = std::min(wn, w); float r = 1 / w, x = (vp[0] * px + vp[4] * py + vp[8] * pz + vp[12]) * r, y = (vp[1] * px + vp[5] * py + vp[9] * pz + vp[13]) * r; x0 = std::min(x0, x); x1 = std::max(x1, x); y0 = std::min(y0, y); y1 = std::max(y1, y); }
    x0 = std::max(x0, -1.1f); y0 = std::max(y0, -1.1f); x1 = std::min(x1, 1.1f); y1 = std::min(y1, 1.1f); float z = 1.0005f / wn; int l = std::max(0, (int)std::floor((x0 * .5f + .5f) * W) - 1), r = std::min(W - 1, (int)std::floor((x1 * .5f + .5f) * W) + 1), d = std::max(0, (int)std::floor((y0 * .5f + .5f) * H) - 1), u = std::min(H - 1, (int)std::floor((y1 * .5f + .5f) * H) + 1);
    for (int ty = d / T; ty <= u / T; ty++) for (int tx = l / T; tx <= r / T; tx++) if (tile[ty * (W / T) + tx] <= z) for (int y = std::max(d, ty * T); y <= std::min(u, ty * T + T - 1); y++) for (int x = std::max(l, tx * T); x <= std::min(r, tx * T + T - 1); x++) if (depth[y * W + x] <= z) return false;
    return true;
}
void Setup(const View& v, const Solid& s, std::vector<Face>& to)
{
    static thread_local std::vector<float> scr; const float* vp = v.vp; size_t c = s.v.size() / 3; if (scr.size() < c * 4) scr.resize(c * 4); float* q = scr.data();
    for (size_t i = 0; i < c; i++) { const float* a = &s.v[i * 3]; q[i * 4] = vp[0] * a[0] + vp[4] * a[1] + vp[8] * a[2] + vp[12]; q[i * 4 + 1] = vp[1] * a[0] + vp[5] * a[1] + vp[9] * a[2] + vp[13]; q[i * 4 + 2] = vp[3] * a[0] + vp[7] * a[1] + vp[11] * a[2] + vp[15]; }
    for (size_t i = 0; i + 2 < s.i.size(); i += 3)
    {
        const float* t[3] = { q + s.i[i] * 4, q + s.i[i + 1] * 4, q + s.i[i + 2] * 4 };
        if ((t[0][0] > t[0][2] && t[1][0] > t[1][2] && t[2][0] > t[2][2]) || (t[0][0] < -t[0][2] && t[1][0] < -t[1][2] && t[2][0] < -t[2][2]) || (t[0][1] > t[0][2] && t[1][1] > t[1][2] && t[2][1] > t[2][2]) || (t[0][1] < -t[0][2] && t[1][1] < -t[1][2] && t[2][1] < -t[2][2])) continue;
        constexpr float near_ = .05f; float cut[4][3]; int m = 0; for (int e = 0; e < 3; e++) { const float *a = t[e], *b = t[(e + 1) % 3]; if (a[2] >= near_) memcpy(cut[m++], a, 12); if ((a[2] >= near_) != (b[2] >= near_)) { float k = (near_ - a[2]) / (b[2] - a[2]); cut[m][0] = a[0] + k * (b[0] - a[0]); cut[m][1] = a[1] + k * (b[1] - a[1]); cut[m++][2] = near_; } } if (m < 3) continue;
        float p[4][3]; for (int j = 0; j < m; j++) { float r = 1 / cut[j][2]; p[j][0] = (cut[j][0] * r * .5f + .5f) * W; p[j][1] = (cut[j][1] * r * .5f + .5f) * H; p[j][2] = r; } Face f; for (int j = 1; j + 1 < m; j++) if (Triangle(p[0], p[j + 1], p[j], f)) to.push_back(f);      // Unity's front faces run clockwise seen from the front
    }
}
}
namespace { void Changing(); }
API void hide_threads(int n) { Changing(); team().Size(n); }
// The file: 0x31444c53, kinds; each: name (FNV-1a), corners, indices, half box; parts; each: corners, indices, place; then all points (3 floats) and all corners (16 bits)
API int hide_open(const char* path)
{
    Changing();     if (file) { fclose(file); file = nullptr; } kinds.clear(); solids.clear(); boxes.clear(); FILE* f = fopen(path, "rb"); if (!f) return -1; uint32_t h[4]; if (fread(h, 4, 4, f) != 4 || h[0] != 0x31444c53) { fclose(f); return -2; }
    bool ok = true; for (uint32_t i = 0; i < h[1] && ok; i++) { struct { uint32_t name, corners, indices; float half[3]; uint32_t parts; } k; ok = fread(&k, 4, 7, f) == 7 && k.parts < 65536; if (!ok) break; Kind n{ { k.half[0], k.half[1], k.half[2] }, k.indices, {} }; for (uint32_t j = 0; j < k.parts && ok; j++) { uint32_t p[4]; ok = fread(p, 4, 4, f) == 4; n.parts.push_back({ p[0], p[1], (uint64_t)p[2] << 32 | p[3] }); } kinds[Key(k.name, k.corners)].push_back(std::move(n)); }
    if (!ok) { fclose(f); kinds.clear(); return -3; } file = f; pointsAt = ftell(f); cornersAt = pointsAt + (long)h[2] * 12; return (int)h[1];
}
API void hide_clear() { Changing(); solids.clear(); boxes.clear(); }
namespace {
void Measure(Solid& s)
{
    float lo[3] = { 1e30f, 1e30f, 1e30f }, hi[3] = { -1e30f, -1e30f, -1e30f }; for (size_t i = 0; i < s.v.size(); i++) { lo[i % 3] = std::min(lo[i % 3], s.v[i]); hi[i % 3] = std::max(hi[i % 3], s.v[i]); }
    s.radius = 0; for (int c = 0; c < 3; c++) { s.mid[c] = (lo[c] + hi[c]) / 2; s.half[c] = (hi[c] - lo[c]) / 2; s.radius += s.half[c] * s.half[c]; } s.radius = std::sqrt(s.radius);
}
// Whole streets of houses can be one wall. Only so many triangles count in a picture, and a few of those would use them up, mostly for what is behind the player: so they are cut into squares of 16 m
void Cut(Solid&& s, int id)
{
    constexpr float square = 16; s.owner = id; if (s.i.size() < 900 || std::max(s.half[0], s.half[2]) < square * .75f) { solids.push_back(std::move(s)); return; }
    std::map<std::pair<int, int>, std::vector<uint16_t>> to; for (size_t i = 0; i + 2 < s.i.size(); i += 3) { float x = 0, z = 0; for (int k = 0; k < 3; k++) { x += s.v[s.i[i + k] * 3] / 3; z += s.v[s.i[i + k] * 3 + 2] / 3; } auto& l = to[{ (int)std::floor(x / square), (int)std::floor(z / square) }]; l.insert(l.end(), { s.i[i], s.i[i + 1], s.i[i + 2] }); }
    std::vector<int> at(s.v.size() / 3, -1); for (auto& q : to) { Solid o; o.on = s.on; o.owner = id; for (uint16_t i : q.second) { if (at[i] < 0) { at[i] = (int)o.v.size() / 3; o.v.insert(o.v.end(), &s.v[i * 3], &s.v[i * 3] + 3); } o.i.push_back((uint16_t)at[i]); } for (uint16_t i : q.second) at[i] = -1; Measure(o); solids.push_back(std::move(o)); }
}
}
// One drawn part of a model as something that hides others. to: its place (Unity's matrix, column by column). -1: that model isn't in the file or has nothing big enough
API int hide_solid(uint32_t name, int vertices, int indices, float hx, float hy, float hz, int part, const float* m)
{
    Changing();     auto k = kinds.find(Key(name, vertices)); if (k == kinds.end()) return -1;
    for (auto& q : k->second)
    {
        float e = std::fabs(q.half[0] - hx) + std::fabs(q.half[1] - hy) + std::fabs(q.half[2] - hz); if ((int)q.indices != indices || e > .003f * (1 + hx + hy + hz) || part < 0 || part >= (int)q.parts.size()) continue; const Part& p = q.parts[part]; if (p.indices == 0) return -1;
        Solid s; s.on = true; uint32_t v0 = (uint32_t)(p.at >> 32), i0 = (uint32_t)p.at; float lo[3] = { 1e30f, 1e30f, 1e30f }, hi[3] = { -1e30f, -1e30f, -1e30f }; s.v.resize(p.corners * 3); s.i.resize(p.indices); static std::vector<float> raw; raw.resize(p.corners * 3); if (fseek(file, pointsAt + (long)v0 * 12, SEEK_SET) || fread(raw.data(), 12, p.corners, file) != p.corners || fseek(file, cornersAt + (long)i0 * 2, SEEK_SET) || fread(s.i.data(), 2, p.indices, file) != p.indices) return -1;
        for (uint32_t i = 0; i < p.corners; i++) { const float* a = &raw[i * 3]; for (int c = 0; c < 3; c++) { float x = m[c] * a[0] + m[4 + c] * a[1] + m[8 + c] * a[2] + m[12 + c]; s.v[i * 3 + c] = x; lo[c] = std::min(lo[c], x); hi[c] = std::max(hi[c], x); } }
        float det = m[0] * (m[5] * m[10] - m[6] * m[9]) - m[4] * (m[1] * m[10] - m[2] * m[9]) + m[8] * (m[1] * m[6] - m[2] * m[5]); if (det < 0) for (size_t i = 0; i + 2 < s.i.size(); i += 3) std::swap(s.i[i + 1], s.i[i + 2]);      // mirrored things turn their faces
        s.radius = 0; for (int c = 0; c < 3; c++) { s.mid[c] = (lo[c] + hi[c]) / 2; s.half[c] = (hi[c] - lo[c]) / 2; s.radius += (hi[c] - lo[c]) * (hi[c] - lo[c]) / 4; } s.radius = std::sqrt(s.radius); int id = (int)solids.size(); Cut(std::move(s), id); return id;
    }
    return -1;
}
API void hide_solid_on(int id, int on) { Changing(); for (int i = id; i >= 0 && i < (int)solids.size() && solids[i].owner == id; i++) solids[i].on = on != 0; }
// A thing that may be hidden, by its box; only when all of it is farther than "from"
API int hide_box(float x, float y, float z, float hx, float hy, float hz, float from) { Changing(); boxes.push_back({ { x, y, z }, { hx, hy, hz }, from, true, false }); return (int)boxes.size() - 1; }
// This one may be left out for its size alone; and how small that is: its box from corner to corner, divided by the distance (0: never). A fifth more brings it back, so that nothing comes and goes at the border
// "size": what is in the box is this large at most, a cloud's largest grain for example; 0: as large as the box
API void hide_box_small(int id, float size) { Changing(); if (id >= 0 && id < (int)boxes.size()) boxes[id].small = size; }
API void hide_tiny(float size) { if (size == tiny) return; Changing(); tiny = size; }
// It moved: its new place, asked again for the next picture
API void hide_box_move(int id, float x, float y, float z, float hx, float hy, float hz) { Changing(); if (id >= 0 && id < (int)boxes.size()) { Box& b = boxes[id]; b.mid[0] = x; b.mid[1] = y; b.mid[2] = z; b.half[0] = hx; b.half[1] = hy; b.half[2] = hz; } }
API void hide_box_on(int id, int on) { Changing(); if (id >= 0 && id < (int)boxes.size()) { boxes[id].on = on != 0; boxes[id].hidden = false; } }
namespace {
struct Ask { float vp[16], eye[3]; int most; bool operator==(const Ask& o) const { return !memcmp(this, &o, sizeof *this); } };
std::vector<int> used; std::vector<uint8_t> state; Ask last; bool known;      // the answer for "last"; known: nothing has changed since
void Look(const Ask& ask)
{
    const float *vp = ask.vp, *eye = ask.eye; int most = ask.most;
    auto t0 = std::chrono::steady_clock::now(); memset(depth, 0, sizeof depth); memset(tile, 0, sizeof tile); memset(stats, 0, sizeof stats); View v; v.vp = vp; v.eye = eye;
    for (int i = 0; i < 4; i++) { v.pl[0][i] = vp[i * 4 + 3] + vp[i * 4]; v.pl[1][i] = vp[i * 4 + 3] - vp[i * 4]; v.pl[2][i] = vp[i * 4 + 3] + vp[i * 4 + 1]; v.pl[3][i] = vp[i * 4 + 3] - vp[i * 4 + 1]; } for (auto& p : v.pl) { float l = std::sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]); for (float& x : p) x /= l; }
    static std::vector<std::pair<float, int>> order; order.clear(); used.clear();
    for (int i = 0; i < (int)solids.size(); i++) { const Solid& s = solids[i]; if (!s.on) continue; float dx = s.mid[0] - eye[0], dy = s.mid[1] - eye[1], dz = s.mid[2] - eye[2], d = std::sqrt(dx * dx + dy * dy + dz * dz), size = s.radius / std::max(d - s.radius, .3f); if (size <= .015f || Outside(v, s.mid, s.half)) continue; int k = i; if (s.flat >= 0 && s.rough < (d - s.radius) * .012f) k = s.flat; order.push_back({ -size, k }); }
    std::sort(order.begin(), order.end()); int triangles = 0; size_t at = 0;
    // in rounds: the largest first, then only those the earlier ones don't hide
    static std::vector<Face> faces[16]; static std::vector<int> pick; int round = 0;
    while (at < order.size() && triangles < most)
    {
        pick.clear(); int count = 0, goal = round < 3 ? 1500 : 3000; while (at < order.size() && count < goal) { const Solid& s = solids[order[at].second]; int id = order[at++].second; if (round > 0 && Behind(v, s.mid, s.half)) continue; pick.push_back(id); if (std::find(used.begin(), used.end(), s.owner) == used.end()) used.push_back(s.owner); count += (int)s.i.size() / 3; } triangles += count; stats[0] += (int)pick.size(); round++; if (pick.empty()) break;
        int parts = std::min(16, (int)pick.size()); team().Do(parts, [&](int p) { faces[p].clear(); for (size_t i = p; i < pick.size(); i += parts) Setup(v, solids[pick[i]], faces[p]); }); for (int p = 0; p < parts; p++) stats[1] += (int)faces[p].size();
        constexpr int bands = 16, high = H / bands; team().Do(bands, [&](int b) { int from = b * high, to = from + high - 1; for (int p = 0; p < parts; p++) for (const Face& f : faces[p]) if (f.top <= to && f.bottom >= from) Fill(f, from, to);
            for (int ty = from / T; ty <= to / T; ty++) for (int tx = 0; tx < W / T; tx++) { float m = 1e30f; for (int y = 0; y < T; y++) { const float* d = depth + (ty * T + y) * W + tx * T; for (int x = 0; x < T; x++) m = m < d[x] ? m : d[x]; } tile[ty * (W / T) + tx] = m; } });
    }
    auto t1 = std::chrono::steady_clock::now(); int all = (int)boxes.size(), parts = team().people.empty() && !team().shared ? 1 : 16; state.resize(all); std::atomic<int> tested{ 0 }, hidden{ 0 };
    team().Do(parts, [&](int p) { int te = 0, hi = 0; for (int i = (int)((long long)all * p / parts), last = (int)((long long)all * (p + 1) / parts); i < last; i++)
    {
        Box& b = boxes[i]; state[i] = 2; if (!b.on) continue; float dx = std::max(std::fabs(b.mid[0] - eye[0]) - b.half[0], 0.f), dy = std::max(std::fabs(b.mid[1] - eye[1]) - b.half[1], 0.f), dz = std::max(std::fabs(b.mid[2] - eye[2]) - b.half[2], 0.f);
        if (dx * dx + dy * dy + dz * dz <= b.from * b.from) { state[i] = 0; continue; } if (Outside(v, b.mid, b.half)) continue;      // not in the picture: leave it as it is
        te++; bool speck = false; if (b.small >= 0 && tiny > 0) { float x = b.mid[0] - eye[0], y = b.mid[1] - eye[1], z = b.mid[2] - eye[2], t = tiny * (b.hidden ? 1.2f : 1.f); speck = (b.small > 0 ? b.small * b.small : 4 * (b.half[0] * b.half[0] + b.half[1] * b.half[1] + b.half[2] * b.half[2])) < t * t * (x * x + y * y + z * z); }
        state[i] = speck || Behind(v, b.mid, b.half); hi += state[i];
    } tested += te; hidden += hi; });
    auto t2 = std::chrono::steady_clock::now(); stats[2] = tested; stats[3] = hidden; stats[4] = (int)std::chrono::duration_cast<std::chrono::microseconds>(t1 - t0).count(); stats[5] = (int)std::chrono::duration_cast<std::chrono::microseconds>(t2 - t1).count(); stats[6] = triangles; last = ask;
}
// One thread that works ahead: it gets the camera as soon as that stands still for this frame, and the main thread collects the answer when the camera draws. If the camera did move after all, the answer is
// thrown away and worked out again, so it is always the one for this very picture.
struct Ahead
{
    enum { Idle, Asked, Working, Done }; std::atomic<int> at{ Idle }; std::mutex m; std::condition_variable go; std::thread one; Ask ask; int early = 0, own = 0, wrong = 0, same = 0, taken = 0; long waited = 0; std::atomic<long> woke{ 0 }; std::chrono::steady_clock::time_point asked;
    void Start() { one = std::thread([this] { Quick(); for (;;) { { std::unique_lock<std::mutex> l(m); go.wait(l, [&] { return at.load() == Asked; }); } int a = Asked; if (!at.compare_exchange_strong(a, Working)) continue; woke += (long)std::chrono::duration_cast<std::chrono::microseconds>(std::chrono::steady_clock::now() - asked).count(); Look(ask); at = Done; } }); }
    // Nobody may be working on the lists while they are changed
    void Quiet() { int a = Asked; if (at.compare_exchange_strong(a, Idle)) return; if (a == Working) team().Help([&] { return at.load() == Done; }); at = Idle; }
};
Ahead& ahead() { static Ahead* a = new Ahead; return *a; }
void Changing() { ahead().Quiet(); known = false; }
Ask Make(const float* vp, const float* eye, int most) { Ask a; memcpy(a.vp, vp, sizeof a.vp); memcpy(a.eye, eye, sizeof a.eye); a.most = most; return a; }
}
// Start working for this camera; hide_run with the same one collects the answer
API void hide_start(const float* vp, const float* eye, int most)
{
    Ahead& h = ahead(); h.Quiet(); Ask a = Make(vp, eye, most); if (known && a == last) return; if (!h.one.joinable()) h.Start(); team().shared = true; { std::lock_guard<std::mutex> l(h.m); h.ask = a; h.asked = std::chrono::steady_clock::now(); h.at = Ahead::Asked; } h.go.notify_one();
}
// vp: projection x view (Unity's own, column by column). Returns how many things changed; their numbers go to "changed", a hidden one as number, a shown one as -1 - number
API int hide_run(const float* vp, const float* eye, int most, int* changed, int room)
{
    auto t0 = std::chrono::steady_clock::now(); Ahead& h = ahead(); Ask a = Make(vp, eye, most); int was = h.at.load();
    if (known && a == last && was == Ahead::Idle) { h.same++; stats[7] = 0; return 0; }
    if (was != Ahead::Idle && a == h.ask) { int q = Ahead::Asked; if (h.at.compare_exchange_strong(q, Ahead::Idle)) { h.taken++; h.own++; h.woke += (long)std::chrono::duration_cast<std::chrono::microseconds>(t0 - h.asked).count(); Look(a); } else { if (q == Ahead::Working) team().Help([&] { return h.at.load() == Ahead::Done; }); h.at = Ahead::Idle; h.early++; } }
    else { if (was != Ahead::Idle) h.wrong++; else h.own++; h.Quiet(); Look(a); }
    int n = 0, all = (int)boxes.size(); for (int i = 0; i < all && n < room; i++) if (state[i] != 2 && (state[i] != 0) != boxes[i].hidden) { boxes[i].hidden = state[i] != 0; changed[n++] = state[i] ? i : -1 - i; }
    known = n < room; stats[7] = n; h.waited += (long)std::chrono::duration_cast<std::chrono::microseconds>(std::chrono::steady_clock::now() - t0).count(); return n;
}
// since the last call: answers that were ready or under way, ones worked out here, ones for a camera that moved afterwards, frames without any change, microseconds the main thread spent here, how many of the second it took before the other thread had begun, microseconds from the question to the beginning
API void hide_ahead(int* to) { Ahead& h = ahead(); to[0] = h.early; to[1] = h.own; to[2] = h.wrong; to[3] = h.same; to[4] = (int)h.waited; to[5] = h.taken; to[6] = (int)h.woke.exchange(0); h.taken = 0; h.early = h.own = h.wrong = h.same = 0; h.waited = 0; }
// solids drawn, triangles filled, things tested, things hidden, microseconds for drawing and for testing, triangles looked at, changes
API void hide_stats(int* to) { memcpy(to, stats, sizeof stats); }
// The surfaces that stood in front in the last picture: only for these does it matter at once whether they are still there
API int hide_used(int* to, int room) { int n = std::min(room, (int)used.size()); memcpy(to, used.data(), n * sizeof(int)); return n; }
API int hide_picture(float* to) { memcpy(to, depth, sizeof depth); return W << 16 | H; }
