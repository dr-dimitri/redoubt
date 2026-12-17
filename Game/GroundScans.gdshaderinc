#include "res://Weather.gdshaderinc"
#include "res://Grain.gdshaderinc"

uniform sampler2D soil_scan : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D meadow_scan : source_color, repeat_enable, filter_linear_mipmap_anisotropic;

float clods(vec2 p) {
    return surface_noise(p * 10.) * .28 + surface_noise(p * 28.) * .18;
}

vec2 rotated(vec2 p) {
    return mat2(vec2(.8, .6), vec2(-.6, .8)) * p;
}

// Use exactly the same sampling footprints for colour and relief.
vec3 earth_scan(vec2 p, vec2 other, float patch) {
    return mix(texture(soil_scan, p * .61).rgb,
        texture(soil_scan, other * .35 + vec2(.37, .1)).rgb, smoothstep(.18, .79, patch));
}

vec3 grass_scan(vec2 p, vec2 other, float patch) {
    return mix(texture(meadow_scan, other * .93).rgb,
        texture(meadow_scan, p * 1.28 + vec2(.43, .81)).rgb, smoothstep(.32, .75, patch));
}

float brightness(vec3 scan) {
    return dot(scan,vec3(.23,.64,.13));
}
