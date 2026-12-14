shader_type spatial;
#include "res://Weather.gdshaderinc"

varying vec3 bark_point;
varying float cut;
varying flat float phase;

void vertex() {
    bark_point = VERTEX;
    cut = smoothstep(.5,.96,abs(NORMAL.y));
    phase = dot(MODEL_MATRIX[3].xz,vec2(4.36,8.52));
    float grain = dot(VERTEX.xz,vec2(11.4,8.9));
    VERTEX.xz *= 1. + .11*sin(phase + grain + .4*VERTEX.y)
                     + .046*cos(grain*2.7 + VERTEX.y*6.);
    VERTEX.y += .041*sin(phase + grain*.68)*smoothstep(.15,.5,VERTEX.y);
}

void fragment() {
    float close = 1. - smoothstep(.028,.15,length(fwidth(bark_point)));
    vec2 p = vec2(dot(bark_point.xz,vec2(1.42,.84)),bark_point.y);
    float broad = field_noise(p*vec2(11.,2.) + phase);
    float ridge = field_noise(p*vec2(31.,4.) + .88*broad);
    float splinter = field_noise(p*vec2(67.,11.) + 2.4*ridge + phase);
    vec3 wood = COLOR.rgb * (.72 + .57*broad + close*(ridge*.86 + splinter*.37 - .55));
    float rings = sin(length(bark_point.xz)*85.+1.8*ridge);
    vec3 end = vec3(.24,.131,.064) * (.8 + .17*rings + .42*ridge);
    ALBEDO = mix(wood,end,cut*.72) * daylight(NODE_POSITION_WORLD.xz,TIME);
    float relief = ridge*.86 + splinter*.41;
    NORMAL = normalize(NORMAL + vec3(-dFdx(relief),dFdy(relief),0.)*.63*close);
    ROUGHNESS = .91;
}
