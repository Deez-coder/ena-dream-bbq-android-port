// Simpler versions of the game's heaviest models, made during set-up (converter/Thin.cs) with meshoptimizer by Arseny Kapoulkine (MIT, see meshoptimizer/LICENSE.md). GPL-3.0-or-later.
#include "meshoptimizer/meshoptimizer.h"
#ifdef _WIN32
#define OUT extern "C" __declspec(dllexport)
#else
#define OUT extern "C" __attribute__((visibility("default")))
#endif
// to: room for all corners. error: how far the shape may be off, in the model's measure. also: other values of each point (normal, colour, place in the picture) with a weight each. Returns the number of corners.
OUT int thin_make(unsigned* to, const unsigned* from, int corners, const float* points, int count, const float* also, int each, const float* weights, float error, unsigned options, float* off)
{
    return (int)meshopt_simplifyWithAttributes(to, from, corners, points, count, 12, also, each * 4, weights, each, nullptr, 0, error, options | meshopt_SimplifyErrorAbsolute, off);
}
// rougher: points close together become one, whatever they belong to. For what is only an outline
OUT int thin_rough(unsigned* to, const unsigned* from, int corners, const float* points, int count, float error, float* off)
{
    float whole = meshopt_simplifyScale(points, count, 12); return whole <= 0 ? 0 : (int)meshopt_simplifySloppy(to, from, corners, points, count, 12, nullptr, 0, error / whole, off);
}
