shader_type spatial;
uniform bool timber;
varying vec3 local;
varying vec3 pigment;
varying float phase;
varying vec3 dimensions;
#include "res://Weather.gdshaderinc"

void vertex() {
    pigment = COLOR.rgb;
    local = VERTEX;
    dimensions = vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    phase = dot(MODEL_MATRIX[3].xz,vec2(8.13,11.38));
    if (!timber && length(MODEL_MATRIX[1].xyz) < .19) {
        // Squashed canvas, broad seams and an uneven crown.
        vec3 v = VERTEX * 2.;
        vec3 sack = sign(v) * pow(abs(v), vec3(.64, .79, .55));
        sack.x *= 1. - .07 * cos(v.z * 11.) * abs(v.z);
        sack.y *= .85 + .21 * cos(v.z * 3.) - .1 * sin(v.x * 5. + v.z * 9.);
        sack.z += .06 * sin(v.x * 4.) * abs(v.z);
        VERTEX = sack * .5;
    }
}

float hash(vec3 p) {
    p = fract(p * vec3(.1031, .11369, .13787));
    p += dot(p, p.yzx + 19.19);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    float close = 1. - smoothstep(.017, .128, length(fwidth(local)));
    float grain = hash(floor(local * 87.)) - .5;
    float wear = hash(floor(local * vec3(7., 13., 37.) + phase)) - .5;
    float shade = .86 + .21 * local.y;
    float wet = 0.;
    if (timber) {
        bool upright = dimensions.y > max(dimensions.x,dimensions.z);
        vec2 plank = upright ? local.yx : local.xz;
        if (dimensions.z > max(dimensions.x,dimensions.y)) plank = local.zx;
        float knot = length(vec2(plank.x*1.7+.3*sin(phase),plank.y+.2*cos(phase)));
        float lines = plank.y * 55. + sin(plank.x*5.+phase) + 2.8*exp(-knot*6.) + phase;
        float streak = sin(lines) * .11 + sin(lines*2.7 + sin(lines*.83))*.08;
        shade += (.91*streak + .27*wear - .26*exp(-knot*13.))*close;
        float end = min(.5-abs(plank.x),.5-abs(plank.y));
        shade *= .75 + .25*smoothstep(.0,.072,end);
        wet = upright ? 1.-smoothstep(-.4,.04,local.y) : .22+.18*cos(phase);
        shade *= 1.-.33*wet;
    } else {
        float warp = sin(local.z * 24. + phase)*.013;
        float seam = abs(local.y+warp);
        shade += .13*wear + .049*sin(phase+local.z*15.3);
        shade -= .36 * (1. - smoothstep(.004,.031,seam));
        float thread = sin(local.z*132.)*sin(local.x*156.);
        shade += (.063*thread + .14*exp(-seam*22.)*sin(local.z*81.))*close;
    }
    ALBEDO = pigment * (shade + grain * .44 * close);
    ALBEDO *= daylight(NODE_POSITION_WORLD.xz,TIME);
    ROUGHNESS = .88 - wet*.46;
}
