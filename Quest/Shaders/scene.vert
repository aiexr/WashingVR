#version 300 es
layout(location=0) in vec3 position;
layout(location=1) in vec4 tint;
layout(location=2) in vec3 normal;
layout(location=3) in vec2 surface;
uniform vec4 q, fov, buttons[2];
uniform vec3 offset, eye, board;
uniform float scale;
uniform int pass;
out vec4 ink;
out vec3 localPos, localEye, localNormal;
out vec2 uv;

void main() {
    vec3 p = position;
    ink = tint;
    if (pass == 1 && surface.x <= -2.0 && surface.y == 0.0) {
        int lane = int(-surface.x - 2.0);
        float press = buttons[lane / 4][lane % 4];
        p.z += 0.022 * press;
        ink.rgb = mix(ink.rgb, vec3(0.96,1.0,0.88),0.5 * press);
    }
    localPos = p;
    localNormal = normal;
    uv = surface;
    if (pass == 1) p *= scale;
    if (pass == 1 || pass == 2) p += board;
    localEye = eye - p;
    // Cabinet coordinates use positive depth. OpenXR looks down negative Z.
    p.z = -p.z;
    p += 2.0 * cross(q.xyz, cross(q.xyz,p) + q.w*p) + offset;
    vec2 xy = (2.0*p.xy + p.z*(fov.zw + fov.xy)) / (fov.zw - fov.xy);
    gl_Position = vec4(xy, -p.z-0.08, -p.z);
}
