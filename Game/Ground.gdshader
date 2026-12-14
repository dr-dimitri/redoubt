shader_type spatial;
render_mode cull_disabled;
#include "res://Weather.gdshaderinc"
#include "res://Grain.gdshaderinc"

uniform vec2 extent;
uniform sampler2D soil_scan : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D meadow_scan : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D loam : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D sward : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D scorch : repeat_disable, filter_linear;
uniform float chalk;
uniform vec4 field_area = vec4(0.,0.,1.,1.);
varying vec3 world;
varying vec3 sky;
varying vec3 pattern;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    // These patterns are much broader than the 1/8-cell terrain mesh.
    sky = daylight(world.xz,TIME);
    pattern = vec3(field_noise(world.xz * .41),field_noise(world.xz * 1.25),field_noise(world.xz * 2.2));
}

void fragment() {
    // Keep geometry and depth under the panels for shadows and SSAO.
    if (any(lessThan(SCREEN_UV,field_area.xy)) || any(greaterThan(SCREEN_UV,field_area.zw))) {
        ALBEDO = vec3(.12);
        ROUGHNESS = .95;
    } else {
        vec2 p = world.xz;
        float fine = 1.0 - smoothstep(0.008, 0.044, length(fwidth(p)));
        // Signed slopes baked from clay clods. One material lookup also
        // provides the fine grain and the depth of water collecting in cracks.
        vec3 clay = texture(loam,p*.54 + pattern.xy*.089).rgb;
        float grain = clay.b;
        float earth = pattern.z * 0.44 + surface_noise(p * 10.0) * 0.28 + surface_noise(p * 28.0) * 0.18 + grain * 0.10;
        float mud = smoothstep(0.13, 0.89, COLOR.g + (earth - 0.5) * 1.07);
        float grass = smoothstep(.21,.71, COLOR.a + (earth-.5)*1.12) * (1.0 - mud);
        vec2 wear = texture(scorch,(p+.5)/extent).rg;
        float trail = smoothstep(.034,.65,wear.g*(.68+grain*.7));
        grass *= 1. - trail*.91;
        // Crossfade two differently scaled and rotated samples outside the regular grid.
        vec2 other = mat2(vec2(.8, .6), vec2(-.6, .8)) * p;
        float patch = pattern.x;
        vec3 scan = mix(texture(soil_scan, p * .61).rgb,
            texture(soil_scan, other * .35 + vec2(.37, .1)).rgb, smoothstep(.18, .79, patch));
        // Keep the length of painted stems consistent with the new short tufts.
        vec3 field = mix(texture(meadow_scan, other * .93).rgb,
            texture(meadow_scan, p * 1.28 + vec2(.43, .81)).rgb, smoothstep(.32, .75, patch));
        vec3 thatch = texture(sward,p*1.31+pattern.xy*.082).rgb;
        float luma = dot(mix(scan,field,grass), vec3(.23, .64, .13));
        vec3 soil = mix(scan * 1.28, vec3(.152, .113, .078), .19);
        vec3 turf = field * mix(vec3(1.36,1.13,.91),vec3(.73,1.13,.67),smoothstep(.38,.85,COLOR.a));
        turf *= 1.+(thatch.b-.5)*fine*1.22;
        soil = mix(soil, turf, grass);
        // A common distance field for both lanes of the main road and the byways.
        float track = (pattern.y - .5) * .083;
        float rut = 1.0 - smoothstep(.01, .072, abs(UV.x + track - .194));
        float road = smoothstep(.22, .72, COLOR.r + (earth - 0.5) * 0.75);
        soil = mix(soil, (vec3(.219, .168, .112) + scan * .86) * (1.0 - .44 * rut), road);
        float wet = smoothstep(.10,.59,COLOR.b+.17*(grain-.5));
        soil = mix(soil, (vec3(.018, .013, .012) + scan * .72)*(1.-wet*.41), mud * .94);
        float spoil = smoothstep(.4,.96,UV.y + (grain-.52)*.69 + (earth-.52)*1.62);
        soil = mix(soil,vec3(.324,.267,.198)+scan*1.39,spoil*chalk*(.46+.47*patch));
        soil *= 1. - .27*trail;
        float mark = wear.r;
        float strike = smoothstep(.09,.64,mark * (.74+earth*.57));
        soil = mix(soil, (.21 + (1.-mark)*.92)*scan + vec3(.009,.009,.008), strike);
        // The wet basin is part of the sculpt. Resolve its shoreline per
        // pixel so the surface doesn't inherit the grid's triangular corners.
        float puddle = 0.;
        float ripple = 0.;
        if (COLOR.b > .04) {
            vec2 d = fract(p+.5)-.5;
            float shape = field_hash(floor(p+.5))-.5;
            d += (pattern.xy-.5)*.043;
            d.x += .63*shape*d.y;
            float radius = .099 + .06*patch + .061*shape + .064*(earth-.5) + .044*(grain-.5);
            float basin = length(d*vec2(1.+shape*.28,1.-shape*.35)) + .082*(.54-COLOR.b);
            puddle = 1.-smoothstep(radius-.013,radius+.013,basin);
            ripple = surface_noise(other * vec2(47.,109.) + vec2(.73,.2)*TIME);
        }
        float reflection = pow(1.0-clamp(dot(NORMAL,VIEW),0.,1.),3.);
        vec3 water = mix(vec3(.036,.038,.027),vec3(.49,.61,.72),.048+reflection+.092*ripple);
        water *= sky;
        vec2 margin = abs(p + .5 - extent * .5) - extent * .5;
        float border = max(margin.x, margin.y);
        float light = 1.0 - 0.77 * smoothstep(0.0, 1.28, border);
        float flecks = smoothstep(.56, .93, grain) * .38;
        float exposed = (1.-grass*.81)*fine;
        float low = smoothstep(.54,.91,1.-grain)*exposed;
        soil *= .61 + .59 * earth + .17 * grain + flecks * .56;
        soil *= 1.+(grain-.5)*exposed*1.15;
        soil = mix(soil,vec3(.039,.032,.027),low*.73);
        // Keep broad slopes legible under the moving clouds. A subtle change
        // from damp low ground to lighter crests follows the mesh in every view.
        soil *= mix(vec3(.81,.85,.89), vec3(1.11,1.08,1.03), smoothstep(.15,2.8,world.y));
        ALBEDO = mix(soil * sky,water,puddle) * light;
        ROUGHNESS = mix(clamp(.93-.31*mud-.18*road*rut-.42*low-.16*wet,.25,.98),.19,puddle);
        // Screen-space slope of continuous world detail, fading before subpixel aliasing.
        float grit = mix(grain*.47 + earth*1.1 + luma*2.7 + .25*spoil - .19*road*rut - .35*trail - 1.37*mark,
            .18*ripple,puddle);
        vec2 slope = (mix(clay.rg,thatch.rg,grass)*2.-1.) * fine * (1.-puddle);
        vec3 detail = mat3(VIEW_MATRIX)*vec3(slope.x,0.,slope.y);
        NORMAL = mix(NORMAL,mat3(VIEW_MATRIX)*vec3(0.,1.,0.),puddle);
        NORMAL = normalize(NORMAL + detail*.91 + vec3(-dFdx(grit), dFdy(grit), .0) * mix(.09, .43, fine));
    }
}
