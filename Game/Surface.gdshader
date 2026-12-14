shader_type spatial;
#include "res://Weather.gdshaderinc"

uniform bool rubble = false;
varying vec3 local;
varying vec3 pigment;

void vertex() {
    local = VERTEX;
    pigment = COLOR.rgb;
    if (rubble) {
        float variation = dot(MODEL_MATRIX[3].xz, vec2(3.13, 7.79));
        VERTEX *= .96 + .24 * sin(dot(local, vec3(7., 13., 5.)) + variation);
        VERTEX.y *= .77;
        NORMAL = normalize(NORMAL + .28 * sin(local * 17. + variation));
    }
}

float hash3(vec3 p) {
    p = fract(p * vec3(.1031, .11369, .13787));
    p += dot(p, p.yzx + 19.19);
    return fract((p.x + p.y) * p.z);
}

// A worn painted finish in object space so the grain follows a moving miniature.
void fragment() {
    float a = hash3(floor(local * 52.0));
    float b = hash3(floor(local * 177.0));
    float facing = abs(dot(NORMAL, VIEW));
    float rim = pow(1.0 - facing, 3.0);
    float broad = sin(local.x * 17.0 + local.z * 36.0 + sin(local.y * 59.0));
    float detail = 1.0 - smoothstep(.015, .07, length(fwidth(local)));
    ALBEDO = pigment * (1.0 + detail * (.28 * (a - .5) + .21 * (b - .5) + .076 * broad)) + .027 * rim;
    ALBEDO *= daylight(NODE_POSITION_WORLD.xz,TIME);
    ROUGHNESS = .78 + .19 * a;
}
