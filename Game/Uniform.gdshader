shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://Weather.gdshaderinc"

uniform sampler2D portraits : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D cloth : repeat_enable, filter_linear_mipmap;
instance uniform float portrait = 0.0;
// Left and right hip swing, gaze, then the forward tilt of the upper body.
instance uniform vec4 posture = vec4(0.0);
// Kneeling, prone, raised arms and the short impulse of an attack.
instance uniform vec4 motion = vec4(0.0);

varying vec3 local;
varying vec4 tint;
varying flat float material_id;
varying vec2 face_uv;

mat2 turn(float a) {
    return mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a)));
}

mat3 frame(vec3 direction) {
    vec3 x = normalize(direction);
    vec3 z = normalize(cross(x, vec3(0, 1, 0)));
    return mat3(x, cross(z, x), z);
}

// Shortest rotation between the old and new axes of a sleeve segment.
vec3 align_limb(vec3 v, vec3 a, vec3 b) {
    vec3 k = cross(a, b);
    return v + cross(k, v) + cross(k, cross(k, v)) / max(.001, 1. + dot(a, b));
}

vec3 pivot(vec3 p, mat2 tilt) {
    p.yz = tilt * (p.yz - vec2(94., 0.)) + vec2(94., 0.);
    return p;
}

void vertex() {
    local = VERTEX * 240.;
    int region = int(UV.y + .5);
    vec3 p = local;
    mat2 tilt = turn(posture.w);
    if (region >= 4) {
        vec3 left = vec3(-16.5, 97.31, -20.31);
        vec3 right = vec3(16.7, 88.4, -25.6);
        vec3 center = .5 * (left + right);
        vec3 shoulder = vec3(0., 138.53, -.61);
        vec3 anchor = pivot(shoulder, tilt);
        vec3 axis = normalize(right - left);
        vec3 carry = axis;
        carry.yz = tilt * carry.yz;
        vec3 aim = vec3(.12, .042 * motion.w, -1.);
        mat3 rotation = frame(mix(carry, aim, motion.z)) * transpose(frame(axis));
        vec3 target = anchor + vec3(-6., 8.6 + motion.y * 1.7, -43. + 5. * motion.y + 2.4 * motion.w);
        vec3 dest = mix(pivot(center, tilt), target, motion.z);
        vec3 rigid = dest + rotation * (p - center);
        if (region == 6) {
            p = rigid;
            NORMAL = rotation * NORMAL;
        } else {
            // Solve both sleeves against the same animated prop, blending over each joint.
            float side = region == 4 ? -1. : 1.;
            shoulder.x = 19.52 * side;
            anchor.x = shoulder.x;
            vec3 palm = region == 4 ? left : right;
            vec3 elbow = region == 4 ? vec3(-24.67,114.71,1.61) : vec3(24.67,113.18,-4.01);
            vec3 hand = dest + rotation * (palm - center);
            vec3 reach = hand - anchor;
            vec3 forward = normalize(reach);
            vec3 pole = vec3(side * (.52 + .18 * motion.y), -1., .31);
            vec3 bend = normalize(pole - forward * dot(forward, pole));
            vec3 joint = anchor + .44 * reach + bend * sqrt(max(48., 875. - dot(reach,reach) * .196));
            joint = mix(pivot(elbow, tilt), joint, smoothstep(0., .72, motion.z));
            float t = UV2.x;
            float w = smoothstep(.73, 1.22, t);
            vec3 a = normalize(elbow - shoulder), b = normalize(joint - anchor);
            vec3 c = normalize(palm - elbow), d = normalize(hand - joint);
            vec3 upper = anchor + align_limb(p - shoulder, a, b) +
                b * (length(joint - anchor) - length(elbow - shoulder)) * min(1.,t);
            vec3 lower = hand + align_limb(p - palm, c, d) -
                d * (length(hand - joint) - length(palm - elbow)) * min(1., 2. - t);
            float fingers = smoothstep(1.69, 1.93, t);
            p = mix(mix(upper, lower, w), rigid, fingers);
            NORMAL = mix(mix(align_limb(NORMAL, a, b), align_limb(NORMAL, c, d), w),
                         rotation * NORMAL, fingers);
        }
    } else if (region != 0) {
        if (region == 2 && p.y < 94.) {
            float blend = smoothstep(-8., 8., p.x);
            float swing = mix(posture.x, posture.y, blend);
            float split = abs(posture.x - posture.y) * .24 * (1. - abs(blend*2.-1.));
            // Follow the thighs when crouching, then lay the coat out behind the hips.
            float hem = 94. - p.y;
            p.z -= hem * (sin(swing) - split * sign(p.z)) * (1. - motion.y);
            // Draw the front of the coat up over the leading knee, leaving the back hanging.
            float front = 1. - smoothstep(-10., 11., local.z);
            float thigh = front * (1. - smoothstep(-9., 9., local.x));
            p.y += motion.x * (hem * (.14 + .82 * thigh) - local.z * .57 * thigh);
            p.z = mix(p.z, local.z + hem * (.14 - 1.09 * thigh), motion.x);
        }
        if (region == 3) {
            float weight = smoothstep(148., 155., p.y);
            mat2 turn_head = turn(posture.z * weight);
            p.xz = turn_head * p.xz;
            NORMAL.xz = turn_head * NORMAL.xz;
            mat2 nod = turn(weight * (-posture.w * .79 + .18 * motion.z));
            p.yz = nod * (p.yz - vec2(150.,-2.)) + vec2(150.,-2.);
            NORMAL.yz = nod * NORMAL.yz;
            p.x -= 3.8 * motion.z * weight;
            p.z -= 5.1 * motion.z * weight;
        }
        p = pivot(p, tilt);
        NORMAL.yz = tilt * NORMAL.yz;
    }
    VERTEX = p / 240.;
    NORMAL = normalize(NORMAL);
    tint = COLOR;
    material_id = UV.x;
    vec2 center = portrait < .5 ? vec2(299., 386.) :
        (portrait < 1.5 ? vec2(888., 391.) : vec2(1486., 390.));
    face_uv = (center + vec2(UV2.x * 32.6, -UV2.y * 35.4)) / vec2(1774., 887.);
}

float hash(vec3 p) {
    p = fract(p * vec3(.1031, .11369, .13787));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
    vec3 i = floor(p);
    vec3 t = smoothstep(vec3(0.), vec3(1.), fract(p));
    vec3 dx = vec3(1,0,0), dy = vec3(0,1,0), dz = vec3(0,0,1);
    float a = mix(mix(hash(i),hash(i+dx),t.x),mix(hash(i+dy),hash(i+dx+dy),t.x),t.y);
    float b = mix(mix(hash(i+dz),hash(i+dx+dz),t.x),mix(hash(i+dy+dz),hash(i+dx+dy+dz),t.x),t.y);
    return mix(a,b,t.z);
}

void fragment() {
    int m = int(material_id + .5);
    float pixel = length(fwidth(local));
    float near = 1. - smoothstep(.5, 2.5, pixel);
    float micro = 1. - smoothstep(.07, .56, pixel);
    vec3 pigment = tint.rgb;
    float rough = .83;
    float metallic = 0.;
    float broad = noise3(local * .16);
    float fine = mix(.5, noise3(local * 1.82), near);
    float fiber = mix(.5, hash(floor(local * 8.6)), micro);
    float relief = fine * .32 + fiber * .18;
    float wear = smoothstep(.57, .81, .38 * broad + .25 * fine + .37 * fiber);
    if (m == 0 || m == 1) {
        // Wool nap and lighter canvas. Dirt stays in the garment even when the pose changes.
        vec2 uv = vec2(local.x+.57*local.z,local.y-.21*local.z) * .029;
        vec3 fold = texture(cloth,uv).rgb-.5;
        float twill = (fold.x+fold.y)*micro;
        float dirt = (1. - smoothstep(46., 111., local.y + 12.*broad)) * .45;
        pigment *= .42 + .48*broad + .36*fine + .28*fiber + .31*twill + 1.2*fold.b;
        pigment = mix(pigment, vec3(.19, .134, .079), wear * (.37 + dirt) + dirt * .35 * fine);
        relief += fold.b*1.1 + .21*twill;
        // Vary cloth fading between the three portraits. Preserve the
        // contrast between a lighter webbing strap and a wool tunic.
        pigment *= (m == 0 ? 1.04 : 1.14) + .088*(portrait-1.);
        rough = m == 0 ? .9 : .79;
        RIM = .12;
        RIM_TINT = .96;
    } else if (m == 2) {
        pigment *= .65 + .45*broad + .3*fine;
        pigment += vec3(.076,.046,.023) * wear;
        rough = .53 + .24*fine;
    } else if (m == 3) {
        if (tint.a > .001) {
            vec3 skin = texture(portraits, face_uv).rgb;
            pigment = mix(pigment, skin * vec3(.87,.86,.86), tint.a);
        }
        rough = .64 + .14*fine;
        EMISSION = .088*pigment*daylight(NODE_POSITION_WORLD.xz,TIME);
        pigment *= .85 + .15*broad + .11*fine;
        relief *= .15;
    } else if (m == 4 || m == 5) {
        float chips = smoothstep(.70, .83, .4*fine + .6*fiber);
        pigment *= .67 + .57*broad + .22*fine;
        float scratch = smoothstep(.83, .91, noise3(local * vec3(2., .36, 1.65))) * near;
        pigment += vec3(.24,.18,.117) * (chips + scratch * .54);
        metallic = m == 4 ? .62 : .28 + .36 * chips;
        rough = (m == 4 ? .31 : .53) + .21 * fine;
        relief = .07*fiber + .069*fine + chips * .24;
    } else if (m == 6) {
        float grain = noise3(vec3(local.x * .048, local.y * 1.8, local.z * .58) + .34*broad);
        pigment *= .59 + .65*grain + .21*fine;
        rough = .42 + .17*fine;
        relief *= .32;
    } else {
        pigment *= .64 + .72*fine;
    }
    vec2 bump = vec2(-dFdx(relief), dFdy(relief));
    NORMAL = normalize(NORMAL + vec3(bump, 0.) * near * .51);
    ALBEDO = pigment;
    ALBEDO *= daylight(NODE_POSITION_WORLD.xz,TIME);
    METALLIC = metallic;
    ROUGHNESS = rough;
}
