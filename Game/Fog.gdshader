shader_type canvas_item;

// The mesh stores map coordinates in XY and terrain height in CUSTOM0.
// Only the orthographic projection changes during a pan, turn or zoom.
uniform mat4 world_to_screen;

void vertex() {
    VERTEX = (world_to_screen * vec4(VERTEX.x, CUSTOM0.x, VERTEX.y, 1.0)).xy;
}
