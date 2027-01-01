#version 450
#extension GL_GOOGLE_include_directive : require
#include "Studio.glsl"

layout(set = 0, binding = 2) uniform texture2D shadows;
layout(set = 0, binding = 3) uniform samplerShadow compare;

layout(location = 0) in vec3 position;
layout(location = 1) in vec3 surfaceNormal;

layout(location = 0) out vec4 result;

float clamp01(float value) { return clamp(value, 0.0, 1.0); }

vec3 clamp01(vec3 value) { return clamp(value, vec3(0), vec3(1)); }

// How much of the light comes to a point.
float lit(vec3 position, vec3 normal)
{
    if (frame.options.y == 0) return 1;
    vec4 place = frame.lightViewProjection * vec4(position + normal * 0.03, 1);
    vec2 at = place.xy * 0.5 + 0.5;
    if (any(lessThan(at, vec2(0))) || any(greaterThan(at, vec2(1)))) return 1;
    float sum = 0;
    for (int y = -3; y <= 3; y++)
        for (int x = -3; x <= 3; x++)
            sum += texture(sampler2DShadow(shadows, compare), vec3(at + vec2(x, y) * 1.6 / 2048, place.z - 0.001));
    return sum / 49;
}

// How much of the sky is free above a point, with a ball in the place of each object.
float openness(vec3 position, vec3 normal, float self)
{
    float result = 1;
    for (int i = 0; i < int(frame.options.z); i++)
    {
        vec3 way = frame.spheres[i].xyz - position;
        float distance = max(length(way), 0.001);
        float ratio = frame.spheres[i].w / distance;
        if (i != int(self)) result *= 1 - 0.85 * clamp01(dot(normal, way) / distance * 0.8 + 0.2) * min(ratio * ratio, 1.0);
    }

    return result;
}

// What comes from a direction in the studio: a large lamp above, a narrow one at the side, and the floor.
vec3 surroundings(vec3 way, float roughness)
{
    float soft = mix(0.04, 0.6, roughness);
    vec3 wall = mix(vec3(0.34, 0.37, 0.43), frame.background.rgb + 0.18, 0.3);
    vec3 result = mix(frame.background.rgb * 0.22 + 0.02, wall, smoothstep(-0.25 - soft, 0.35 + soft, way.y));
    vec2 above = abs(way.xz / max(way.y, 0.05) - vec2(0.15, 0.1));
    float lamp = way.y > 0 ? (1 - smoothstep(0.75 - soft, 0.75 + soft, above.x)) * (1 - smoothstep(0.5 - soft, 0.5 + soft, above.y)) : 0;
    float side = (1 - smoothstep(0.16 - soft, 0.16 + soft, abs(way.x * 0.45 + way.z * 0.89 - 0.25))) * smoothstep(-0.1, 0.2, way.y) * (1 - smoothstep(0.6, 0.9, way.y)) * step(way.x, 0);
    return result + (lamp * 3.2 * vec3(1, 0.97, 0.93) + side * 1.8 * vec3(0.85, 0.93, 1)) * (1 - 0.72 * roughness);
}

vec3 film(vec3 color)
{
    return clamp01(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14));
}

void main()
{
    if (object.material.y == 2)
    {
        result = vec4(frame.accent.rgb, 1);
        return;
    }

    vec3 normal = normalize(surfaceNormal);
    vec3 light = frame.light.xyz;
    bool isDark = frame.background.w == 1;
    if (object.material.y == 1)
    {
        // The floor has the color of what is behind it, so nobody sees where it ends.
        float away = length(position.xz);
        float near = 1 - smoothstep(2.0, 11.0, away);
        float shade = mix(1.0, mix(isDark ? 0.25 : 0.62, 1.0, lit(position, normal)), near);
        float open = mix(1.0, openness(position, normal, -1), near);
        vec3 color = frame.background.rgb * (1 + (isDark ? 1.6 : 0.0) * near * near) * shade * open;
        if (frame.options.x == 1)
        {
            vec2 line = abs(fract(position.xz - 0.5) - 0.5) / max(fwidth(position.xz), 1e-5);
            color = mix(color, vec3(isDark ? 0.55 : 0.16), clamp01(1.2 - min(line.x, line.y)) * near * (isDark ? 0.09 : 0.2));
        }

        result = vec4(color, 1);
        return;
    }

    vec3 eye = normalize(frame.eye.xyz - position);
    float roughness = object.color.w;
    float metal = object.material.x;
    float open = openness(position, normal, object.material.z);
    float beside = clamp01(dot(normal, light));
    float shade = beside > 0 ? lit(position, normal) : 0;

    vec3 middle = normalize(eye + light);
    float facing = max(dot(normal, eye), 0.001);
    float glance = clamp01(dot(normal, middle));
    float a = roughness * roughness;
    float d = glance * glance * (a * a - 1) + 1;
    float peak = a * a / (3.14159 * d * d);
    float k = (roughness + 1) * (roughness + 1) / 8;
    float hidden = 1 / (4 * mix(facing, 1.0, k) * mix(max(beside, 0.001), 1.0, k));
    vec3 base = mix(vec3(0.04), object.color.rgb, metal);
    vec3 mirror = base + (1 - base) * pow(1 - clamp01(dot(eye, middle)), 5);
    vec3 matte = object.color.rgb * (1 - metal);

    vec3 direct = (matte / 3.14159 * (1 - mirror) + min(peak * hidden, 12.0) * mirror) * beside * shade * 3.6;
    vec3 sky = mix(frame.background.rgb * 0.5 + 0.08, vec3(0.62, 0.66, 0.72), normal.y * 0.5 + 0.5);
    vec3 edge = base + (max(vec3(1 - roughness), base) - base) * pow(1 - facing, 5);
    vec3 around = matte * sky * 0.85 + surroundings(reflect(-eye, normal), roughness) * edge;
    result = vec4(film((direct + around * open) * 0.9), 1);
}
