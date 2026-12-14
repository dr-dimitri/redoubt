shader_type spatial;
render_mode cull_disabled;
#include "res://Weather.gdshaderinc"

uniform sampler2D timber : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cloth_map : repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool allied;
#include "res://Ensign.gdshaderinc"
instance uniform float damage = 0.;
varying vec3 local;
varying vec3 dye;
varying vec3 sky;
varying flat float finish;

void vertex() {
    local = VERTEX;
    dye = COLOR.rgb;
    sky = daylight(NODE_POSITION_WORLD.xz,TIME);
    finish = floor(UV.x);
    if (UV.y > 6.) {
        finish = 23.;
        fly_flag(VERTEX,NORMAL,dye.rg,.61);
    }
}

void fragment() {
    int m = int(finish+.5);
    vec3 paint = dye;
    float gloss = .84;
    vec2 board = UV - vec2(finish,0.);
    float relief = 0.;
    if (m == 23) {
        float px = max(.0001, length(fwidth(local)) / .61);
        paint = flag_colour(dye.rg, min(.038,px*1.12));
        float cloth = texture(cloth_map,dye.rg*vec2(3.,1.5)).b - .5;
        EMISSION = .106*paint;
        paint *= .99 + .43*cloth;
        relief = .5*cloth;
    } else if (m == 0 || m == 4) {
        vec2 uv = board * vec2(.93,1.8) + dye.rb*4.;
        vec3 grain = texture(timber,uv).rgb;
        float fibre = grain.b-.5;
        float bleach = smoothstep(.47,.71,grain.b);
        vec3 colour = allied ? dye : dye*vec3(.69,.94,1.19);
        paint = mix(colour,vec3(.36,.323,.256),.16*bleach+.09);
        paint *= 1. + fibre * 1.81;
        paint *= .55+.45*smoothstep(.02,.18,local.y+fibre*.15);
        relief = fibre*1.6;
    } else if (m == 1 || m == 2) {
        // Weathering collects along the folds and at sheet boundaries.
        vec2 uv = local.xz * vec2(3.2,1.8);
        float rain = texture(timber,uv.yx*.37).b;
        float bloom = field_noise(uv*vec2(17.,8.));
        float oxide = smoothstep(.56,.82,.59*rain+.41*bloom+.048*cos(local.x*72.));
        paint = mix(dye,vec3(.31,.094,.035),oxide*.87);
        paint *= .74+.54*rain;
        gloss = .38+.55*oxide;
        METALLIC = .38-.32*oxide;
        relief = rain;
    } else if (m == 3) {
        float reflection = pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),2.);
        paint = mix(vec3(.019,.026,.026),vec3(.22,.31,.34),
            .59*smoothstep(.17,.28,local.y)+.41*reflection);
        gloss = .19;
    } else if (m == 5) {
        paint = allied ? vec3(.035,.28,.45) : vec3(.64,.165,.029);
        EMISSION = paint*.28;
    } else if (m == 6) {
        EMISSION = vec3(1.,.51,.12)*1.6;
    }
    float soot = smoothstep(.38,.77,local.x+damage*.75+relief*.16);
    ALBEDO = paint*sky*(m == 23 ? 1. : 1.-damage*.32-soot*.57);
    ROUGHNESS = gloss;
    NORMAL = normalize(NORMAL + vec3(-dFdx(relief),dFdy(relief),0.)*.63);
}
