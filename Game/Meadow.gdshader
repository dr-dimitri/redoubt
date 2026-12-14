shader_type spatial;
render_mode cull_disabled;
uniform bool seeds;
uniform bool crown;
uniform float fade_end;
uniform sampler2D scorch : repeat_disable, filter_linear;
uniform vec2 extent;
varying vec3 blades;
#include "res://Weather.gdshaderinc"

void vertex() {
    vec2 root = MODEL_MATRIX[3].xz;
    float span = 2.0 / abs(PROJECTION_MATRIX[1][1]);
    float fade = smoothstep(.55*fade_end,fade_end,span);
    float height = smoothstep(0., seeds ? .168 : .113, VERTEX.y);
    if (crown) {
        height = clamp(.45 + VERTEX.y * 3.8, .0, 1.);
        fade = 0.;
    } else {
        vec2 wear = textureLod(scorch,(root+.5)/extent,0.).rg;
        fade = max(fade,smoothstep(.08,.51,max(wear.r,wear.g)));
    }
    // Coherent gusts travel across the field while each root stays fixed.
    float gust = sin(dot(root,vec2(1.94,.76)) + TIME * 1.76)
               + .35 * sin(dot(root,vec2(-4.1,3.8)) + TIME * 4.);
    vec3 sway = vec3(.012,0.,.005) * (gust + .55) * height * height;
    VERTEX += (sway * mat3(MODEL_MATRIX));
    // Collapse the entire blade into its root before culling its batch.
    // A flat triangle could still catch the light on a sloping bank.
    VERTEX *= 1. - fade;
    blades = COLOR.rgb * mix(.43, seeds ? 1.68 : 1.44, height);
    if (!crown) NORMAL = vec3(0.,1.,0.);
}

void fragment() {
    if (!FRONT_FACING) NORMAL = -NORMAL;
    ALBEDO = blades;
    ALBEDO *= daylight(NODE_POSITION_WORLD.xz,TIME);
    ROUGHNESS = .92;
    BACKLIGHT = blades * .28;
}
