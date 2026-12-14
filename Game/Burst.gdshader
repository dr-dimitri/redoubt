shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, blend_mix;

#include "res://Grain.gdshaderinc"

// The Blender mesh is the expanded shape. Animate its five layers from
// the simulation clock so overlapping bursts can pause and resume together.
instance uniform float age = 0.0;
varying vec3 local;
varying flat float layer;
varying flat float seed;
varying flat float opacity;

void vertex() {
    local = VERTEX;
    layer = round(UV.x);
    seed = UV.y;
    float t = age * (1.0 + .11 * sin(seed));
    vec3 p = VERTEX;
    float swell = 1.0 - exp(-8.0 * t);
    if (layer < .5) {
        p.xz *= swell * (.91 + .23*t);
        p.y *= swell * (1. + t);
        opacity = .77 * (1. - smoothstep(.19, 1.03, t));
    } else if (layer < 1.5) {
        p *= swell * (1.09 + .21*t);
        p.y += t * (.38 + .13*cos(seed));
        p.xz += vec2(sin(seed),cos(seed)) * t * t * .16;
        opacity = .97 * (1. - smoothstep(.3, 1.37, t));
    } else if (layer < 2.5) {
        p *= 1.29 * (1. - exp(-6.*t));
        p.y -= 1.52*t*t;
        opacity = 1. - smoothstep(.21, .73, t);
    } else if (layer < 3.5) {
        p *= .29 + .48*(1. - exp(-22.*t));
        p.y += .34*t;
        opacity = .87*(1. - smoothstep(.035, .39, t));
    } else {
        p *= 1.63 * (1. - exp(-5.*t));
        p.y -= 1.9*t*t;
        opacity = 1. - smoothstep(.22, .71, t);
    }
    // Let the hot core show through the expanding dust.
    if (layer < 2.5)
        opacity *= smoothstep(.0, .13, t);
    VERTEX = opacity < .005 ? vec3(0.) : p;
}

// Interpolate adjacent, offset slices of the shared noise texture. Sampling
// in 3D avoids streaks on the sides of the lobes when the camera rotates.
float turbulence(vec3 p) {
    vec2 stride = vec2(37., 17.);
    vec2 uv = p.xy + floor(p.z)*stride;
    return mix(surface_noise(uv),surface_noise(uv+stride),smoothstep(0.,1.,fract(p.z)));
}

void fragment() {
    vec3 p = local*9.4 + seed*13.7;
    p.y -= age*1.35;
    float flow = turbulence(p);
    p += vec3(flow, flow+age*.74, -flow);
    float n = .39*flow + .29*turbulence(p*2.35) + .18*turbulence(p*5.2)
            + .09*turbulence(p*13.1) + .05*turbulence(p*32.5);
    float facing = max(0., dot(NORMAL, VIEW));
    float edge = smoothstep(.04, .94, facing + .79*(n-.6));
    float density = smoothstep(.23, .72, n);
    vec3 ash = COLOR.rgb * (.11+1.42*n*n+.29*local.y);
    float heat = (1.-smoothstep(.0,.39,age)) * max(0.,1.-length(local)*1.72);
    vec3 glow = mix(vec3(.53,.022,.002),vec3(2.6,.94,.18),smoothstep(.39,.89,n));
    if (layer > 3.5) {
        ALBEDO = vec3(2.1,.64,.09);
        ALPHA = opacity * (.3+.7*facing);
    } else if (layer > 2.5) {
        ALBEDO = glow * (.61 + .71*COLOR.rgb) * (1.14-1.42*age);
        ALPHA = opacity*edge*density;
    } else {
        ALBEDO = ash + glow*heat*.56;
        float erosion = layer > 1.5 ? smoothstep(.25, .6, n) : .93;
        ALPHA = opacity*edge*density*erosion;
    }
}
