shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://GroundScans.gdshaderinc"

uniform mat4 world_to_clip;
uniform vec2 pixels;
varying vec3 world;
varying float patch;

void vertex() {
    // The canvas reads XY from the shared ground mesh. CUSTOM0 supplies Z.
    world = vec3(VERTEX, CUSTOM0.x);
    vec4 projected = world_to_clip * vec4(world,1.);
    VERTEX = (projected.xy * vec2(.5,-.5) + .5) * pixels;
    patch = field_noise(world.xz*.41);
}

void fragment() {
    vec2 p = world.xz;
    vec2 other = rotated(p);
    // Keep the scans independent. Tracks can change their mixing ratio at
    // any time. Reserve zero alpha for the cleared area outside the mesh.
    COLOR = vec4(brightness(earth_scan(p,other,patch)), brightness(grass_scan(p,other,patch)),
        clods(p), world.y + 8.);
}
