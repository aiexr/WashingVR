// Adapted from USC VR's segmented gloves. See licenses/USC.txt.
#include "Gloves.hpp"

namespace vr
{
namespace
{
Point operator+(Point a, Point b) { return {a.x+b.x,a.y+b.y,a.z+b.z}; }
Point operator-(Point a, Point b) { return {a.x-b.x,a.y-b.y,a.z-b.z}; }
Point operator*(Point a, float k) { return {a.x*k,a.y*k,a.z*k}; }
float dot(Point a, Point b) { return a.x*b.x+a.y*b.y+a.z*b.z; }
Point cross(Point a, Point b) { return {a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x}; }
Point unit(Point a) { return a*(1.f/std::sqrt(std::max(1.e-10f,dot(a,a)))); }
}

void Gloves::append(const GlovePose& pose, int hand, Point board)
{
    const auto begin=vertices.size();
    const auto& fingers=pose.fingers;
    if (!pose.wrist || !fingers[1][0] || !fingers[4][0]) return;
    const Point wrist=*pose.wrist, index=*fingers[1][0], pinky=*fingers[4][0];
    const Point across=pinky-index, front=(index+pinky)*.5f;
    const float width=std::clamp(.5f*std::sqrt(dot(across,across))+.009f,.029f,.052f);
    const unsigned accent=hand ? 0xff493d : 0x25d6ce;
    auto link=[&](Point a, Point b, float w, float r, unsigned color, float taper=1.f)
    {
        if (dot(b-a,b-a)<.000001f) return;
        const Point axis=unit(b-a);
        Point n=unit(cross(axis,across));
        if (dot(n,n)<.5f) n=unit(cross(axis,std::abs(axis.y)<.8f ? Point{0,1,0} : Point{1,0,0}));
        const Point side=cross(n,axis);
        constexpr float k=.70710678f;
        constexpr Point circle[]={{1,0},{k,k},{0,1},{-k,k},{-1,0},{-k,-k},{0,-1},{k,-k}};
        constexpr float slopes[]={-1,-k,0,0,k,1};
        for (int row=0;row<6;++row)
        {
            const float slope=slopes[row], scale=std::sqrt(1-slope*slope);
            const Point center=(row<3 ? a : b)+axis*(r*.86f*slope);
            const float radius=row<3 ? w*taper : w;
            const int first=int(vertices.size());
            for (int i=0;i<8;++i)
            {
                auto c=circle[i];
                Point p=center+side*(radius*c.x*scale)+n*(r*c.y*scale);
                Point normal=unit(side*(r/radius*c.x*scale)+n*(c.y*scale)+axis*slope);
                vertices.push_back({p,{(unsigned char)(color>>16),(unsigned char)(color>>8),(unsigned char)color,200},normal,0,0});
                if (!row) continue;
                int u=first+i, v=first+(i+1)%8;
                if (row>1) indices.insert(indices.end(),{u-8,v-8,v});
                if (row<5) indices.insert(indices.end(),{u-8,v,u});
            }
        }
    };

    const Point axis=unit(front-wrist);
    link(wrist,front-axis*.005f,width,.018f,0x364954,.76f);
    link(wrist-axis*.012f,wrist-axis*.006f,width*.79f,.017f,accent);
    for (int i=0;i<5;++i)
    {
        const auto& f=fingers[i];
        if (!f[0] || !f[1] || !f[2] || !f[3]) continue;
        const float r=i==0 ? .0105f : i==4 ? .0075f : .009f;
        link(*f[0],*f[1],r*1.08f,r,0xfff8ed);
        link(*f[1],*f[2],r,r*.94f,0xc5d5db);
        link(*f[2],*f[3],r*.94f,r*.94f,accent);
    }

    // Move this glove as a unit along the board normal. Preserve the fingers'
    // shape and lateral motion, and leave the tracked pose untouched for input.
    float penetration=0;
    for (auto i=begin;i<vertices.size();++i)
    {
        const Point p=vertices[i].point-board;
        const float r2=p.x*p.x+p.y*p.y;
        if (r2>.35f*.35f) continue;
        const float face=r2>.26f*.26f ? -.011f : -.001f;
        penetration=std::max(penetration,p.z-face);
    }
    if (penetration>0)
        for (auto i=begin;i<vertices.size();++i) vertices[i].point.z-=penetration;
}
}
