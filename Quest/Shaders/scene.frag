#version 300 es
precision highp float;
uniform highp int pass;
uniform sampler2D glyphs;
uniform float _Chase, _Motion, _Travel;
in vec4 ink;
in vec3 localPos, localEye, localNormal;
in vec2 uv;
out vec4 result;

// The same procedural enamel, tiles, lamps and drum details run on both hosts.
#define float2 vec2
#define float3 vec3
#define frac fract
#define lerp mix
#define saturate(x) clamp(x,0.0,1.0)
#include "Surfaces.hlsl"

void main() {
    vec4 color = ink;
    if (pass != 2)
        color.rgb = shadeBooth(localPos,normalize(localNormal),normalize(localEye),ink.rgb,uv);
    else if (uv.x >= 0.0)
        color.a *= texture(glyphs, uv).r;
    result = vec4(pow(clamp(color.rgb,0.0,1.0), vec3(2.2)), color.a);
}
