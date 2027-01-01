// What all shaders of the studio read, as in StudioUniforms.cs.
layout(set = 0, binding = 0, std140) uniform Frame
{
    mat4 viewProjection;
    mat4 lightViewProjection;
    vec4 eye;
    vec4 light;
    vec4 background;
    vec4 accent;
    vec4 options;
    vec4 size;
    vec4 spheres[8];
} frame;

layout(set = 0, binding = 1, std140) uniform Object
{
    mat4 world;
    vec4 color;
    vec4 material;
} object;
