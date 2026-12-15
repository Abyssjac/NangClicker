#ifndef GROVE_CANOPY_INCLUDE
#define GROVE_CANOPY_INCLUDE
float groveSeed(float2 id)
{
    float3 h = frac(id.xyx * float3(.1031,.1030,.0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float groveNoise(float2 p)
{
    float2 id = floor(p), s = frac(p);
    s = s*s*(3.-2.*s);
    return lerp(lerp(groveSeed(id), groveSeed(id+float2(1,0)),s.x),
                lerp(groveSeed(id+float2(0,1)),groveSeed(id+1.),s.x),s.y);
}

float3 groveSun(float2 p)
{
    float sway = sin(_Time.y*.64 + p.x*.26 + p.y*.21);
    float2 drift = float2(.15*sway,.14*sin(_Time.y*.49));
    float broad = groveNoise(p*.34 + drift);
    float leaves = groveNoise(p*1.36 + drift*1.7);
    float patches = smoothstep(.30,.72,broad*.73+leaves*.27);
    float rays = smoothstep(.82,1.,cos(p.x*.93+p.y*.62+sway*.22));
    return lerp(float3(.73,.82,.87),float3(1.18,1.12,.97),patches)
           + float3(.153,.127,.047)*rays*patches;
}
#endif
