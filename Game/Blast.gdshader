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

float hash(vec2 p) {
    vec3 v = fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    v += dot(v,v.yzx + 33.33);
    return fract((v.x+v.y)*v.z);
}
float noise(vec2 p) {
    vec2 g = floor(p);
    vec2 f = smoothstep(vec2(0.), vec2(1.),fract(p));
    return mix(mix(hash(g),hash(g+vec2(1,0)),f.x),
               mix(hash(g+vec2(0,1)),hash(g+vec2(1,1)),f.x),f.y);
}

void fragment() {
    vec2 uv = UV - .5;
    float r = length(uv);
    if (r > .5) discard;
    vec2 seed = vec2(puff.x*79.7, puff.x*33.8);
    vec2 p = uv*3.6 + seed + vec2(-.076,.22)*puff.w;
    mat2 turn = mat2(vec2(1.63,1.24),vec2(-1.24,1.63));
    float big = noise(p);
    p = turn*p + vec2(big,.27*puff.w);
    float n = .47*big + .27*noise(p) + .16*noise(turn*p)
              + .07*noise(turn*turn*p) + .03*noise(p*15.);
    float edge = r + .31*(.5-n);
    float alpha = (1.-smoothstep(.078,.488,edge)) * (1.-smoothstep(.42,.5,r));
    float lit = smoothstep(.1,.94,n-.45*uv.y-.18*uv.x);
    vec3 soil = mix(vec3(.032,.021,.015),vec3(.32,.23,.145),lit);
    vec3 ash = mix(vec3(.068,.063,.056),vec3(.50,.478,.421),lit);
    vec3 albedo = mix(soil,ash,smoothstep(.13,2.1,puff.w));
    float flame = smoothstep(.35,.91,n+.49*puff.z-.83*r);
    vec3 fire = mix(vec3(.6,.063,.006),vec3(3.2,1.62,.36),flame);
    ALBEDO = mix(albedo,fire,clamp(puff.z*(.25+1.25*flame),0.,1.));
    ALPHA = clamp(puff.y*alpha*(.42+.85*n),0.,1.);
}
