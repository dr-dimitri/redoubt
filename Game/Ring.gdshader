shader_type spatial;
render_mode unshaded, depth_draw_never;

uniform sampler2D terrain : filter_linear, repeat_disable;
uniform vec2 grid;
uniform vec2 ring_frame; // world units per UI pixel, simulation time
instance uniform float footprint = 1.;
instance uniform vec4 ring_style; // linear colour and selection
varying vec2 radial;
varying float crown;

void vertex() {
    float selected = ring_style.a;
    float pulse = selected * (.5 + .5 * sin(ring_frame.y * 3.2));
    radial = normalize(VERTEX.xz);
    crown = NORMAL.y;
    float radius = .445 + selected * .075 + pulse * .012;
    float tube = max(.007 + .006 * selected, min(.108, ring_frame.x * (.82 + .48 * selected)));
    if (footprint > 1.) {
        vec2 distances = pow(abs(radial),vec2(8.));
        radius *= footprint / pow(distances.x+distances.y,.125);
    }
    VERTEX.xz = radial * radius + NORMAL.xz * tube;
    // Sample the same height field as the landscape. Keep the centre open
    // and let the normal depth test hide the back arc behind the figures.
    vec2 uv = ((MODEL_MATRIX[3].xz + VERTEX.xz) * grid.x + grid.y) / vec2(textureSize(terrain, 0));
    float ground = textureLod(terrain, uv, 0.).r - MODEL_MATRIX[3].y;
    VERTEX.y = max(.032, ground + .013) + tube * (1. + NORMAL.y);
}

void fragment() {
    float t = ring_frame.y * 1.6;
    float glint = pow(abs(dot(normalize(radial), vec2(cos(t), sin(t)))), 18.) * ring_style.a;
    float light = .12 + .64 * smoothstep(-.2, .99, crown) + .18 * max(0., dot(NORMAL, VIEW));
    vec3 base = ring_style.rgb * mix(1., .86, ring_style.a);
    ALBEDO = base * light + vec3(.54, .77, .83) * glint;
    ALPHA = .84 + .14 * ring_style.a;
}
