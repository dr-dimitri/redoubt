shader_type spatial;
uniform bool timber;
uniform sampler2D surface_map : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 local;
varying vec3 pigment;
varying float phase;
varying vec3 dimensions;
varying vec3 sky;
#include "res://Weather.gdshaderinc"

void vertex() {
    pigment = COLOR.rgb;
    local = VERTEX;
    dimensions = vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    phase = dot(MODEL_MATRIX[3].xz,vec2(8.13,11.38));
    sky = daylight(NODE_POSITION_WORLD.xz,TIME);
}

void fragment() {
    float close = 1. - smoothstep(.018, .15, length(fwidth(local)));
    float shade = .91 + .23 * local.y;
    float wet = 0.;
    float relief;
    if (timber) {
        bool upright = dimensions.y > max(dimensions.x,dimensions.z);
        vec2 plank = upright ? local.yz : local.xz;
        if (dimensions.z > max(dimensions.x,dimensions.y)) plank = local.zy;
        vec2 uv = plank*vec2(.72,.31) + vec2(phase*.173,phase*.24);
        vec3 wood = texture(surface_map,uv).rgb - .5;
        float edge = min(.5-abs(plank.x),.5-abs(plank.y));
        shade += (wood.b*1.76 + wood.g*.83)*close;
        shade *= .58 + .42*smoothstep(.0,.046,edge);
        // Darkened end grain and recessed fasteners on the broad face.
        vec2 pin = (abs(plank)-vec2(.365,.21))*vec2(3.2,1.);
        shade *= 1.-.7*close*(1.-smoothstep(.021,.055,length(pin)));
        wet = upright ? 1.-smoothstep(-.44,.05,local.y+wood.b*.32) : .42+.21*cos(phase);
        shade *= 1.-.38*wet;
        relief = wood.b*.92;
    } else {
        vec2 uv = vec2(local.z,local.x+.66*local.y) + vec2(.11,.29)*phase;
        vec3 cloth = texture(surface_map,uv).rgb - .5;
        float seam = abs(local.y-.042*local.x*local.z);
        float thread = smoothstep(.1,.8,cos(local.z*112.+phase));
        shade += .09*sin(phase)+.88*cloth.b+.19*cloth.r;
        shade -= (.32-.51*thread*close)*(1.-smoothstep(.008,.045,seam));
        wet = (1.-smoothstep(-.39,.24,local.y+cloth.b*.31))*.52;
        relief = cloth.b+.18*thread*exp(-seam*22.);
    }
    NORMAL = normalize(NORMAL+vec3(-dFdx(relief),dFdy(relief),0.)*close*.72);
    ALBEDO = pigment * sky * max(.08,shade);
    ROUGHNESS = .92 - wet*.46;
}
