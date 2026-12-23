#version 300 es
precision highp float;
uniform highp int pass;
uniform sampler2D glyphs;
uniform highp sampler2DArray covers;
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
    if (pass == 3) {
        vec3 n = normalize(localNormal);
        float light = dot(n, vec3(-.30,.90,-.31));
        float rim = 1.0 - max(0.0,dot(n,normalize(localEye)));
        color.rgb = ink.rgb * (.66 + .32 * smoothstep(-.2,.28,light)) + .10 * rim * rim;
    } else if (pass != 2)
        color.rgb = shadeBooth(localPos,normalize(localNormal),normalize(localEye),ink.rgb,uv);
    else if (localNormal.z > 0.5)
        // Android getPixels returns ARGB integers, stored as BGRA on ARM64.
        color = texture(covers, vec3(uv, localNormal.z - 1.0)).bgra;
    else if (uv.x >= 0.0)
        color.a *= texture(glyphs, uv).r;
    result = vec4(pow(clamp(color.rgb,0.0,1.0), vec3(2.2)), color.a);
}
