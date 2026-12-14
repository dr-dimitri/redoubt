shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;

varying vec2 seed;
void vertex() {
    // Face the orthographic camera while retaining world size and depth testing.
    seed = MODEL_MATRIX[3].xz * 5.37;
    float size = length(MODEL_MATRIX[0].xyz);
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * size,
        INV_VIEW_MATRIX[1] * size, INV_VIEW_MATRIX[2] * size, MODEL_MATRIX[3]);
}

#include "res://Grain.gdshaderinc"

void fragment() {
    vec2 p = UV * 4.7 + seed;
    float billow = surface_noise(p) * .52 + surface_noise(p * 2.8) * .34 + surface_noise(p * 6.5) * .14;
    float radius = length(UV - .5) + .23 * (.5 - billow);
    ALBEDO = mix(vec3(.066, .052, .044), vec3(.39, .361, .318), billow - .34 * (UV.y - .5));
    ALPHA = (1. - smoothstep(.074, .465, radius)) * (.19 + .56 * billow);
}
