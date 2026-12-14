shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

// Packed per puff: stable noise seed, opacity, heat and local time.
varying flat vec4 puff;

void vertex() {
    puff = INSTANCE_CUSTOM;
    vec3 origin = MODEL_MATRIX[3].xyz;
    float w = length(MODEL_MATRIX[0].xyz);
    float h = length(MODEL_MATRIX[1].xyz);
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0]*w, INV_VIEW_MATRIX[1]*h,
        INV_VIEW_MATRIX[2], vec4(origin,1.0));
}

#include "res://Grain.gdshaderinc"

vec4 smoke(vec2 uv, float r) {
    vec2 seed = vec2(puff.x*79.7, puff.x*33.8);
    vec2 p = uv*3.6 + seed + vec2(-.076,.22)*puff.w;
    mat2 turn = mat2(vec2(1.63,1.24),vec2(-1.24,1.63));
    float big = surface_noise(p);
    p = turn*p + vec2(big,.27*puff.w);
    float n = .47*big + .27*surface_noise(p) + .16*surface_noise(turn*p)
              + .07*surface_noise(turn*turn*p) + .03*surface_noise(p*15.);
    float edge = r + .31*(.5-n);
    float alpha = (1.-smoothstep(.078,.488,edge)) * (1.-smoothstep(.42,.5,r));
    float lit = smoothstep(.1,.94,n-.45*uv.y-.18*uv.x);
    vec3 soil = mix(vec3(.032,.021,.015),vec3(.32,.23,.145),lit);
    vec3 ash = mix(vec3(.068,.063,.056),vec3(.50,.478,.421),lit);
    vec3 albedo = mix(soil,ash,smoothstep(.13,2.1,puff.w));
    float flame = smoothstep(.35,.91,n+.49*puff.z-.83*r);
    vec3 fire = mix(vec3(.6,.063,.006),vec3(3.2,1.62,.36),flame);
    return vec4(mix(albedo,fire,clamp(puff.z*(.25+1.25*flame),0.,1.)),
                clamp(puff.y*alpha*(.42+.85*n),0.,1.));
}

void fragment() {
    vec2 uv = UV - .5;
    float r = length(uv);
    if (r > .5) discard;
    // Negative heat selects the soft halo around a moving tracer.
    vec4 colour = puff.z < 0. ? vec4(3.2,1.37,.19,.68*exp(-20.*r*r)) : smoke(uv,r);
    ALBEDO = colour.rgb;
    ALPHA = colour.a;
}
