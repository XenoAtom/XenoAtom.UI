#version 450
#extension GL_GOOGLE_include_directive : require
#include "Studio.glsl"

layout(location = 0) in vec3 vertexPosition;
layout(location = 1) in vec3 vertexNormal;

void main()
{
    gl_Position = frame.lightViewProjection * (object.world * vec4(vertexPosition, 1));
}
