// Rounded glove sections adapted from USC VR's Gloves.cpp (MIT, see licenses/USC.txt).
#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <optional>
#include <vector>

namespace vr
{
struct Point { float x=0, y=0, z=0; };
struct Vertex { Point point; unsigned char rgba[4]; Point normal; float u,v; };
static_assert(sizeof(Vertex)==36);

struct GlovePose
{
    std::optional<Point> wrist;
    // Knuckle, two bends and tip, starting with the thumb.
    std::array<std::array<std::optional<Point>,4>,5> fingers{};
};

struct Gloves
{
    std::vector<Vertex> vertices;
    std::vector<int> indices;
    void clear() { vertices.clear(); indices.clear(); }
    void append(const GlovePose& pose, int hand, Point board);
};
}
