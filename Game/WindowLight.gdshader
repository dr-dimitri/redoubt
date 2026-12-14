shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

void vertex() {
    float size = length(MODEL_MATRIX[0].xyz);
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * size,
        INV_VIEW_MATRIX[1] * size, INV_VIEW_MATRIX[2] * size, MODEL_MATRIX[3]);
}

void fragment() {
    vec2 p = UV * 2. - 1.;
    float r = length(p);
    float ray = pow(.5+.5*cos(7.*atan(p.y,p.x+.0001)+r*7.),5.);
    float core = 1.-smoothstep(.055,.24+.26*ray,r);
    ALBEDO = vec3(1.,.35,.055) + vec3(.8,.81,.39)*core;
    ALPHA = clamp(core + .48*pow(max(0.,1.-r),2.),0.,1.);
}
