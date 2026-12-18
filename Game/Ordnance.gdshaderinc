// UV.y is assigned by art/ordnance.py. A zero vector is the resting
// pose used by the build palette. Animation time follows the simulation.
instance uniform vec4 firing = vec4(0.);
instance uniform vec3 bore = vec3(0.);

mat2 turn_part(float a) {
    return mat2(vec2(cos(a),sin(a)),vec2(-sin(a),cos(a)));
}

void operate_weapon(inout vec3 p, inout vec3 n, int part, float weight) {
    float age = firing.x - 1.;
    if (part <= 15) {
        if (age < 0.) {
            if (part == 13 || part == 12) p = vec3(0.);
            return;
        }
        float shot = age * 9.;
        float t = fract(shot);
        float kick = 1. - smoothstep(.0,.55,t);
        if (part == 10) p.z += .004 * kick;
        if (part == 11) {
            // Advance the canvas belt by one cartridge per flash.
            p.x -= .012 * t;
            p.y += .018 * t * smoothstep(.03,.16,p.x);
        }
        if (part == 12) {
            float angle = t * 5.;
            p.xy = turn_part(angle)*(p.xy - vec2(0.,.303)) + vec2(-.105*t,.303-.247*t*t);
            p.z -= .082*t;
        }
        if (part == 13) {
            vec3 tip = vec3(0.,.344,-.384);
            float light = step(t,.3) * (.8 + .26 * sin(7.23 * floor(shot)));
            p = tip + (p-tip)*light*10.;
        }
        if (part == 14) p.z += .008*kick*smoothstep(.22,.39,p.y);
        if (part == 15) p.x -= .014*sin(age*14.)*smoothstep(.19,.34,p.y);
        return;
    }

    // The cradle elevates with the tube but does not recoil. The block
    // opens after the return stroke and closes behind the incoming round.
    float cycle = firing.w;
    float push = smoothstep(.44,.67,cycle)-smoothstep(.74,.96,cycle);
    if (part <= 19) {
        vec2 pivot = vec2(drift.z,-.033);
        if (part == 18) {
            if (age < 0. || age > .118) {
                p = vec3(0.);
                return;
            }
            p = bore + (p-bore)*10.*(1.-smoothstep(.036,.118,age));
        }
        if (part <= 17) {
            float recoil = smoothstep(0.,.074,age)-smoothstep(.084,.42,age);
            p.yz -= normalize(bore.yz-pivot)*recoil*.071;
            if (part == 17) p.x += .093*(smoothstep(.31,.43,cycle)-smoothstep(.79,.92,cycle));
        }
        mat2 raise = turn_part(firing.y);
        p.yz = pivot+raise*(p.yz-pivot);
        n.yz = raise*n.yz;
    } else if (part == 20 || part == 21) {
        float stride = (part==20 ? 1. : -1.)*sin(drift.x*3.)*firing.z;
        p.yz += vec2(max(0.,stride)*.034,stride*.074)*(1.-smoothstep(.025,.25,p.y));
    } else if (part == 22 || part == 23) {
        float reach = smoothstep(.18,.28,cycle)-smoothstep(.28,.44,cycle);
        vec3 move = vec3(.12,.155-drift.z,.128)*reach+vec3(-.128,.012,-.063)*push;
        if (part == 23) {
            if (cycle<.28 || cycle>.72) p = vec3(0.);
            else p += move;
        } else {
            p += move*weight;
        }
    } else if (part == 24 || part == 25) {
        vec2 axle = vec2(drift.z-.052,.059);
        float angle = 7.*firing.y+.66*push;
        if (part == 24) {
            p.yz = axle + turn_part(angle)*(p.yz-axle);
            n.yz = turn_part(angle)*n.yz;
        } else {
            vec2 handle = vec2(0.,.044);
            p.yz += (turn_part(angle)*handle-handle)*(1.-smoothstep(.015,.092,length(p.yz-axle-handle)));
        }
    } else if (part == 26 && firing.z > 0.) {
        p = vec3(0.);
    }
}
