shader_type spatial;
render_mode cull_disabled;
#include "res://Weather.gdshaderinc"

uniform sampler2D bark : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 local;
varying flat float phase;

void vertex() {
    local = VERTEX;
    phase = dot(MODEL_MATRIX[3].xz,vec2(4.36,8.52));
    if (UV.x > 2.5) {
        float breeze = sin(1.76*TIME+phase+VERTEX.y*3.);
        VERTEX.xz += vec2(.007,.003) * breeze;
    }
}

void fragment() {
    if (!FRONT_FACING) NORMAL = -NORMAL;
    vec3 tint = COLOR.rgb;
    float close = 1. - smoothstep(.006,.026,length(fwidth(local)));
    if (UV.x > 2.5) {
        BACKLIGHT = tint*.59;
        tint *= .93+.12*sin(phase+local.y*9.);
    } else if (UV.x > 1.5) {
        float rings = sin(321.*length(local.xz)+8.*local.y);
        tint = mix(tint,vec3(.46,.252,.098),.46)*(.85+.13*close*rings);
    } else {
        float grain = texture(bark,UV+fract(phase)).b;
        float patch = field_noise(vec2(local.x+local.z,local.y)*9.+phase);
        float fissure = smoothstep(.21,.69,grain);
        tint *= (.32+1.07*fissure+.39*patch);
        tint = mix(tint, vec3(.154,.151,.078),smoothstep(.74,.96,patch)*.49);
        float relief = grain+.21*patch;
        NORMAL = normalize(NORMAL + vec3(-dFdx(relief),dFdy(relief),0.)*close*1.15);
    }
    ALBEDO = tint * daylight(NODE_POSITION_WORLD.xz,TIME);
    EMISSION = ALBEDO*.086;
    ROUGHNESS = .93;
}
