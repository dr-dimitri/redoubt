shader_type spatial;
uniform bool timber;
uniform sampler2D surface_map : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 local;
varying vec3 pigment;
varying float phase;
varying vec3 sky;
#include "res://Weather.gdshaderinc"

void vertex() {
    pigment = COLOR.rgb;
    local = VERTEX;
    phase = dot(MODEL_MATRIX[3].xz,vec2(8.13,11.38));
    sky = daylight(NODE_POSITION_WORLD.xz,TIME);
}

void fragment() {
    float close = 1. - smoothstep(.018, .15, length(fwidth(local)));
    float shade = .91 + .23 * local.y;
    float wet = 0.;
    float metal = 0.;
    float relief;
    if (timber) {
        // Each Blender component supplies its own grain direction. The
        // horizontal faces of the steps share the grain of their front edge.
        vec2 plank = UV.x < .5 ? vec2(local.y,local.x+.51*local.z)
                              : vec2(local.x,local.z+.77*local.y);
        vec2 uv = plank*vec2(1.48,2.1) + vec2(phase*.173,phase*.24);
        vec3 wood = texture(surface_map,uv).rgb - .5;
        metal = 1.-step(.35,abs(UV.x-2.));
        float tie = step(2.5,UV.x);
        wet = .73*(1.-smoothstep(.0,.18,local.y+.067*wood.b));
        float grit = wood.b*1.95 + wood.g*.65 + wood.r*.28;
        shade = 1.07 + grit*close - .32*wet;
        shade += .18*close*tie*cos(1048.*(local.x+.61*local.y));
        shade = mix(shade,1.18+wood.b,metal);
        relief = wood.b*(1.16-.93*metal);
    } else {
        vec2 uv = vec2(local.z,local.x+.66*local.y) + vec2(.11,.29)*phase;
        vec3 folds = texture(surface_map,uv*.51).rgb - .5;
        uv = uv*1.29 + folds.rg*.072;
        vec3 cloth = texture(surface_map,uv).rgb - .5;
        float seam = abs(local.y-.042*local.x*local.z);
        float thread = smoothstep(.1,.8,cos(local.z*112.+phase));
        float stain = field_noise(vec2(local.x+.59*local.y,local.z)*8.7+phase);
        shade += .09*sin(phase)+1.08*cloth.b+.34*cloth.r+.67*folds.b;
        shade *= .75+.44*stain;
        shade *= .78+.22*smoothstep(.0,.24,.52-abs(local.z));
        shade -= (.32-.51*thread*close)*(1.-smoothstep(.008,.045,seam));
        wet = (1.-smoothstep(-.39,.24,local.y+cloth.b*.31))*.52;
        relief = cloth.b+folds.b*.69+.18*thread*exp(-seam*22.);
    }
    NORMAL = normalize(NORMAL+vec3(-dFdx(relief),dFdy(relief),0.)*close*.72);
    ALBEDO = pigment * sky * max(.08,shade);
    METALLIC = .55*metal;
    ROUGHNESS = .92 - wet*.46 - .24*metal;
}
