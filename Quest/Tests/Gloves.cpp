#include "../src/Gloves.hpp"
#include <cassert>

using namespace vr;

int main()
{
    GlovePose hand;
    Gloves mesh;
    const Point board{0,0,.6f};
    mesh.append(hand,0,board);
    assert(mesh.vertices.empty());
    hand.wrist=Point{0,-.08f,.4f};
    for (int finger=0;finger<5;++finger)
        for (int joint=0;joint<4;++joint)
            hand.fingers[finger][joint]=Point{.02f*(finger-2),joint*.021f,.41f+joint*.004f};
    mesh.append(hand,0,board);
    const auto count=mesh.vertices.size();
    assert(count>0);
    mesh.append(hand,1,board);
    assert(mesh.vertices.size()==2*count);
    for (int i:mesh.indices) assert(i>=0 && i<(int)mesh.vertices.size());
    for (const auto& v:mesh.vertices)
    {
        assert(std::isfinite(v.point.x+v.point.y+v.point.z));
        assert(std::isfinite(v.normal.x+v.normal.y+v.normal.z));
        assert(v.rgba[3]>0 && v.rgba[3]<255);
    }
    assert(mesh.vertices[count-1].rgba[0]!=mesh.vertices.back().rgba[0]);
    // The second glove penetrates the screen. It must retain its shape and
    // lateral coordinates without shifting the first glove or the source pose.
    const float z=mesh.vertices[0].point.z;
    mesh.append(hand,1,{0,0,.32f});
    float front=0;
    for (size_t i=0;i<count;++i)
    {
        const auto a=mesh.vertices[i].point, b=mesh.vertices[i+2*count].point;
        assert(a.x==b.x && a.y==b.y);
        assert(std::abs((a.z-z)-(b.z-mesh.vertices[2*count].point.z))<1.e-6f);
        front=std::max(front,b.z);
    }
    assert(front<=.32f && front>.318f && mesh.vertices[0].point.z==z);
    assert(hand.wrist->z==.4f);
    mesh.append(hand,0,{1,0,.32f});
    assert(mesh.vertices[3*count].point.z==z);
    mesh.clear();
    hand.fingers[2][2].reset();
    mesh.append(hand,1,board);
    assert(!mesh.vertices.empty() && mesh.vertices.size()<count);
    mesh.clear();
    hand.wrist.reset();
    mesh.append(hand,0,board);
    assert(mesh.vertices.empty() && mesh.indices.empty());
}
