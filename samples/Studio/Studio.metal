#include <metal_stdlib>
using namespace metal;

struct Frame
{
    float4x4 viewProjection;
    float4x4 lightViewProjection;
    float4 eye;
    float4 light;
    float4 background;
    float4 accent;
    float4 options;
    float4 size;
    float4 spheres[8];
};

struct Object
{
    float4x4 world;
    float4 color;
    float4 material;
};

struct Vertex
{
    packed_float3 position;
    packed_float3 normal;
};

struct Varyings
{
    float4 place [[position]];
    float3 position;
    float3 normal;
};

static float3x3 rotationOf(float4x4 world)
{
    return float3x3(world[0].xyz, world[1].xyz, world[2].xyz);
}

vertex Varyings studioVertex(uint id [[vertex_id]], constant Frame& frame [[buffer(0)]], constant Object& object [[buffer(1)]], const device Vertex* vertices [[buffer(2)]])
{
    float4 position = object.world * float4(float3(vertices[id].position), 1);
    float3 normal = normalize(rotationOf(object.world) * float3(vertices[id].normal));
    float4 place = frame.viewProjection * position;
    if (object.material.y == 2)
    {
        // The line around an object is as wide everywhere, however far away the object is.
        float2 aside = (frame.viewProjection * float4(normal, 0)).xy * frame.size.xy;
        place.xy += normalize(aside + 1e-6) * 2 * frame.options.w / frame.size.xy * place.w;
    }

    return { place, position.xyz, normal };
}

vertex float4 studioShadowVertex(uint id [[vertex_id]], constant Frame& frame [[buffer(0)]], constant Object& object [[buffer(1)]], const device Vertex* vertices [[buffer(2)]])
{
    return frame.lightViewProjection * (object.world * float4(float3(vertices[id].position), 1));
}

/// How much of the light comes to a point.
static float lit(constant Frame& frame, depth2d<float> shadows, float3 position, float3 normal)
{
    if (frame.options.y == 0) return 1;
    constexpr sampler compare(filter::linear, address::clamp_to_edge, compare_func::less_equal);
    float4 place = frame.lightViewProjection * float4(position + normal * 0.03, 1);
    float2 at = float2(place.x, -place.y) * 0.5 + 0.5;
    if (any(at < 0) || any(at > 1)) return 1;
    float sum = 0;
    for (int y = -3; y <= 3; y++)
        for (int x = -3; x <= 3; x++)
            sum += shadows.sample_compare(compare, at + float2(x, y) * 1.6 / 2048, place.z - 0.001);
    return sum / 49;
}

/// How much of the sky is free above a point, with a ball in the place of each object.
static float openness(constant Frame& frame, float3 position, float3 normal, float self)
{
    float result = 1;
    for (int i = 0; i < int(frame.options.z); i++)
    {
        float3 way = frame.spheres[i].xyz - position;
        float distance = max(length(way), 0.001);
        float ratio = frame.spheres[i].w / distance;
        if (i != int(self)) result *= 1 - 0.85 * saturate(dot(normal, way) / distance * 0.8 + 0.2) * min(ratio * ratio, 1.0);
    }

    return result;
}

/// What comes from a direction in the studio: a large lamp above, a narrow one at the side, and the floor.
static float3 surroundings(constant Frame& frame, float3 way, float roughness)
{
    float soft = mix(0.04, 0.6, roughness);
    float3 wall = mix(float3(0.34, 0.37, 0.43), frame.background.rgb + 0.18, 0.3);
    float3 result = mix(frame.background.rgb * 0.22 + 0.02, wall, smoothstep(-0.25 - soft, 0.35 + soft, way.y));
    float2 above = abs(way.xz / max(way.y, 0.05) - float2(0.15, 0.1));
    float lamp = way.y > 0 ? (1 - smoothstep(0.75 - soft, 0.75 + soft, above.x)) * (1 - smoothstep(0.5 - soft, 0.5 + soft, above.y)) : 0;
    float side = (1 - smoothstep(0.16 - soft, 0.16 + soft, abs(way.x * 0.45 + way.z * 0.89 - 0.25))) * smoothstep(-0.1, 0.2, way.y) * (1 - smoothstep(0.6, 0.9, way.y)) * step(way.x, 0);
    return result + (lamp * 3.2 * float3(1, 0.97, 0.93) + side * 1.8 * float3(0.85, 0.93, 1)) * (1 - 0.72 * roughness);
}

static float3 film(float3 color)
{
    return saturate(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14));
}

fragment float4 studioFragment(Varyings input [[stage_in]], constant Frame& frame [[buffer(0)]], constant Object& object [[buffer(1)]], depth2d<float> shadows [[texture(0)]])
{
    if (object.material.y == 2) return float4(frame.accent.rgb, 1);

    float3 normal = normalize(input.normal);
    float3 light = frame.light.xyz;
    bool isDark = frame.background.w == 1;
    if (object.material.y == 1)
    {
        // The floor has the color of what is behind it, so nobody sees where it ends.
        float away = length(input.position.xz);
        float near = 1 - smoothstep(2.0, 11.0, away);
        float shade = mix(1.0, mix(isDark ? 0.25 : 0.62, 1.0, lit(frame, shadows, input.position, normal)), near);
        float open = mix(1.0, openness(frame, input.position, normal, -1), near);
        float3 color = frame.background.rgb * (1 + (isDark ? 1.6 : 0.0) * near * near) * shade * open;
        if (frame.options.x == 1)
        {
            float2 line = abs(fract(input.position.xz - 0.5) - 0.5) / max(fwidth(input.position.xz), 1e-5);
            color = mix(color, float3(isDark ? 0.55 : 0.16), saturate(1.2 - min(line.x, line.y)) * near * (isDark ? 0.09 : 0.2));
        }

        return float4(color, 1);
    }

    float3 eye = normalize(frame.eye.xyz - input.position);
    float roughness = object.color.w;
    float metal = object.material.x;
    float open = openness(frame, input.position, normal, object.material.z);
    float beside = saturate(dot(normal, light));
    float shade = beside > 0 ? lit(frame, shadows, input.position, normal) : 0;

    float3 middle = normalize(eye + light);
    float facing = max(dot(normal, eye), 0.001);
    float glance = saturate(dot(normal, middle));
    float a = roughness * roughness;
    float d = glance * glance * (a * a - 1) + 1;
    float peak = a * a / (3.14159 * d * d);
    float k = (roughness + 1) * (roughness + 1) / 8;
    float hidden = 1 / (4 * mix(facing, 1.0, k) * mix(max(beside, 0.001), 1.0, k));
    float3 base = mix(float3(0.04), object.color.rgb, metal);
    float3 mirror = base + (1 - base) * pow(1 - saturate(dot(eye, middle)), 5);
    float3 matte = object.color.rgb * (1 - metal);

    float3 direct = (matte / 3.14159 * (1 - mirror) + min(peak * hidden, 12.0) * mirror) * beside * shade * 3.6;
    float3 sky = mix(frame.background.rgb * 0.5 + 0.08, float3(0.62, 0.66, 0.72), normal.y * 0.5 + 0.5);
    float3 edge = base + (max(float3(1 - roughness), base) - base) * pow(1 - facing, 5);
    float3 around = matte * sky * 0.85 + surroundings(frame, reflect(-eye, normal), roughness) * edge;
    return float4(film((direct + around * open) * 0.9), 1);
}
