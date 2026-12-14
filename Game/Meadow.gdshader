shader_type spatial;
render_mode cull_disabled;
uniform bool seeds;
uniform float fade_end;
uniform sampler2D scorch : repeat_disable, filter_linear;
uniform vec2 extent;
varying vec3 blades;
#include "res://Weather.gdshaderinc"

void vertex() {
    vec2 root = MODEL_MATRIX[3].xz;
    float span = 2.0 / abs(PROJECTION_MATRIX[1][1]);
    float fade = smoothstep(.55*fade_end,fade_end,span);
    vec2 wear = textureLod(scorch,(root+.5)/extent,0.).rg;
    fade = max(fade,smoothstep(.08,.51,max(wear.r,wear.g)));
    // Blender coordinates are centimetres. Wind only moves the tips sideways.
    float height = smoothstep(0., seeds ? 26. : 19., VERTEX.y);
    float gust = sin(dot(root,vec2(1.94,.76)) + TIME * 1.76)
               + .35 * sin(dot(root,vec2(-4.1,3.8)) + TIME * 4.);
    vec3 sway = vec3(.91,0.,.38) * (gust + .46) * height * height;
    VERTEX.x += dot(sway,normalize(MODEL_MATRIX[0].xyz));
    VERTEX.z += dot(sway,normalize(MODEL_MATRIX[2].xyz));
    VERTEX *= 1. - fade;
    blades = COLOR.rgb * mix(.65, seeds ? 1.7 : 1.42, height);
    NORMAL = vec3(0.,1.,0.);
}

void fragment() {
    if (!FRONT_FACING) NORMAL = -NORMAL;
    ALBEDO = blades * daylight(NODE_POSITION_WORLD.xz,TIME);
    ROUGHNESS = .92;
    BACKLIGHT = blades * .28;
}
