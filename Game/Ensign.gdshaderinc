// Both the staff building and the barracks get these values per instance.
instance uniform int ensign = 0;
instance uniform vec3 drift = vec3(0.);

void fly_flag(inout vec3 position, inout vec3 normal, vec2 uv, float size) {
    float hem = uv.x;
    if (ensign == 2) position.x -= .21 * hem * size;
    float phase = 19. * hem + drift.x - 1.8 * uv.y;
    position.z += size * hem * (.018 * sin(phase) + drift.z);
    position.y += size * hem * .013 * cos(12. * hem + drift.y);
    normal.x -= hem * .32 * cos(phase) * normal.z;
}

float stripe(float distance_to_edge, float aa) {
    return 1. - smoothstep(-aa, aa, distance_to_edge);
}

// Front of the cloth, measured from the top corner next to the pole.
// Counterchanged diagonals leave more white above the red at the hoist.
vec3 union_flag(vec2 uv, float aa) {
    vec2 p = (uv - .5) * vec2(2.,1.);
    vec3 white = vec3(.97,.939,.852), red = vec3(.689,.009,.034);
    float d = (abs(p.y) - abs(p.x) * .5) * .894427;
    vec3 col = mix(vec3(.008,.025,.165), white, stripe(abs(d) - .10, aa));
    col = mix(col, red, stripe(abs(d - sign(p.x)/30.) - 1./30., aa));
    float cross_d = min(abs(p.x),abs(p.y));
    col = mix(col, white, stripe(cross_d - 1./6., aa));
    return mix(col, red, stripe(cross_d - .1, aa));
}

float star(vec2 p, float radius, float points, float aa) {
    float a = PI / points;
    float t = abs(mod(atan(p.x,-p.y+.000001) + a, 2.*a) - a);
    // Each half point is a straight line from the tip to an inner vertex.
    float w = sin(a)*.44444;
    float r = radius*w/(w*cos(t) + (1.-.44444*cos(a))*sin(t));
    return stripe(length(p)-r,aa);
}

vec3 flag_colour(vec2 uv, float aa) {
    if (ensign == 2) {
        vec3 col = mix(vec3(.009),vec3(.973,.957,.92),smoothstep(1./3.-aa,1./3.+aa,uv.y));
        return mix(col,vec3(.723,.014,.017),smoothstep(2./3.-aa,2./3.+aa,uv.y));
    }
    if (ensign == 0) return union_flag(uv,aa);
    vec2 p = uv*vec2(2.,1.);
    if (p.x < 1. && p.y < .5) return union_flag(uv*2.,aa*2.);
    float k = star(p-vec2(.5,.75),.15,7.,aa);
    k += star(p-vec2(1.5,5./6.),1./14.,7.,aa);
    k += star(p-vec2(1.25,7./16.),1./14.,7.,aa);
    k += star(p-vec2(1.5,1./6.),1./14.,7.,aa);
    k += star(p-vec2(1.72222,.37292),1./14.,7.,aa);
    k += star(p-vec2(1.6,.54167),1./24.,5.,aa);
    return mix(vec3(.006,.019,.152),vec3(.97,.939,.852),clamp(k,0.,1.));
}
