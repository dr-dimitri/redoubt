shader_type spatial;
render_mode cull_disabled;

varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash(vec2 p) {
    vec3 n = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
    n += dot(n, n.yzx + 33.33);
    return fract((n.x + n.y) * n.z);
}

float noise(vec2 p) {
    vec2 grid = floor(p);
    vec2 w = smoothstep(vec2(0.), vec2(1.), fract(p));
    return mix(mix(hash(grid), hash(grid + vec2(1,0)), w.x),
               mix(hash(grid + vec2(0,1)), hash(grid + vec2(1,1)), w.x), w.y);
}

void fragment() {
    vec2 p = world.xz;
    float grain = noise(p * 85.0);
    float earth = noise(p * 2.2) * 0.42 + noise(p * 9.0) * 0.3 + noise(p * 28.0) * 0.16 + grain * 0.12;
    float grass = smoothstep(0.29, 0.68, noise(p * 0.65) * 0.43 + earth * 0.57);
    vec3 soil = mix(vec3(0.125, 0.083, 0.055), vec3(0.245, 0.235, 0.092), grass);
    soil = mix(soil, vec3(0.42, 0.30, 0.185), smoothstep(0.18, 0.66, COLOR.r + earth * 0.23));
    soil = mix(soil, vec3(0.068, 0.042, 0.025), COLOR.g);
    float border = max(abs(p.x - 11.0) - 11.5, abs(p.y - 7.0) - 7.5);
    float light = 1.0 - 0.63 * smoothstep(0.0, 1.4, border);
    ALBEDO = soil * light * (0.25 + 1.35 * earth + 0.16 * grain);
    ROUGHNESS = 0.94;
}
