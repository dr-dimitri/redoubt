// One filtered fetch replaces four corner hashes. The fractional part
// keeps the original smooth interpolation within a cell.
uniform sampler2D grain_grid : repeat_enable, filter_linear;

float surface_noise(vec2 p) {
    vec2 grid = floor(p) + smoothstep(vec2(0.), vec2(1.), fract(p));
    return textureLod(grain_grid,(grid+.5)/vec2(textureSize(grain_grid,0)),0.).r;
}
