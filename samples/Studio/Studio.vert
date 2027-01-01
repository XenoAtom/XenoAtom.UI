#version 450
#extension GL_GOOGLE_include_directive : require
#include "Studio.glsl"

layout(location = 0) in vec3 vertexPosition;
layout(location = 1) in vec3 vertexNormal;

layout(location = 0) out vec3 position;
layout(location = 1) out vec3 normal;

void main()
{
    vec4 point = object.world * vec4(vertexPosition, 1);
    position = point.xyz;
    normal = normalize(mat3(object.world) * vertexNormal);
    gl_Position = frame.viewProjection * point;
    if (object.material.y == 2)
    {
        // The line around an object is as wide everywhere, however far away the object is.
        vec2 aside = (frame.viewProjection * vec4(normal, 0)).xy * frame.size.xy;
        gl_Position.xy += normalize(aside + 1e-6) * 2 * frame.options.w / frame.size.xy * gl_Position.w;
    }
}
