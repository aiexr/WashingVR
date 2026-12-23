#include "../src/Gloves.hpp"
#include <cassert>

using namespace vr;

int main()
{
    GlovePose hand;
    Gloves mesh;
    mesh.append(hand,0);
    assert(mesh.vertices.empty());
    hand.wrist=Point{0,-.08f,.4f};
    for (int finger=0;finger<5;++finger)
        for (int joint=0;joint<4;++joint)
            hand.fingers[finger][joint]=Point{.02f*(finger-2),joint*.021f,.41f+joint*.004f};
    mesh.append(hand,0);
    const auto count=mesh.vertices.size();
    assert(count>0);
    mesh.append(hand,1);
    assert(mesh.vertices.size()==2*count);
    for (int i:mesh.indices) assert(i>=0 && i<(int)mesh.vertices.size());
    for (const auto& v:mesh.vertices)
    {
        assert(std::isfinite(v.point.x+v.point.y+v.point.z));
        assert(std::isfinite(v.normal.x+v.normal.y+v.normal.z));
        assert(v.rgba[3]>0 && v.rgba[3]<255);
    }
    assert(mesh.vertices[count-1].rgba[0]!=mesh.vertices.back().rgba[0]);
    mesh.clear();
    hand.fingers[2][2].reset();
    mesh.append(hand,1);
    assert(!mesh.vertices.empty() && mesh.vertices.size()<count);
    mesh.clear();
    hand.wrist.reset();
    mesh.append(hand,0);
    assert(mesh.vertices.empty() && mesh.indices.empty());
}
