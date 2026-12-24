// Ink lines over the whole picture, where the distance or the direction of a surface jumps.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D directions : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform vec4 ink : source_color = vec4(0.16, 0.12, 0.17, 1.0);
// In pixels of a window that is 720 high.
uniform float thickness = 1.3;
uniform float fades_from = 9.0;
uniform float fades_to = 40.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float distance_at(vec2 uv, mat4 unproject) {
	vec4 point = unproject * vec4(uv * 2.0 - 1.0, texture(depths, uv).r, 1.0);
	return -point.z / point.w;
}

vec3 direction_at(vec2 uv) {
	return normalize(texture(directions, uv).xyz * 2.0 - 1.0);
}

void fragment() {
	vec2 one = thickness * (VIEWPORT_SIZE.y / 720.0) / VIEWPORT_SIZE;
	vec2 x = vec2(one.x, 0.0);
	vec2 y = vec2(0.0, one.y);
	float here = distance_at(SCREEN_UV, INV_PROJECTION_MATRIX);
	float left = distance_at(SCREEN_UV - x, INV_PROJECTION_MATRIX);
	float right = distance_at(SCREEN_UV + x, INV_PROJECTION_MATRIX);
	float up = distance_at(SCREEN_UV - y, INV_PROJECTION_MATRIX);
	float down = distance_at(SCREEN_UV + y, INV_PROJECTION_MATRIX);

	// On a flat surface the two sides cancel each other out, however slanted it is.
	float jump = (abs(left + right - 2.0 * here) + abs(up + down - 2.0 * here)) / here;
	vec3 facing = direction_at(SCREEN_UV);
	float turn = max(max(1.0 - dot(facing, direction_at(SCREEN_UV - x)), 1.0 - dot(facing, direction_at(SCREEN_UV + x))),
		max(1.0 - dot(facing, direction_at(SCREEN_UV - y)), 1.0 - dot(facing, direction_at(SCREEN_UV + y))));
	float nearest = min(here, min(min(left, right), min(up, down)));
	float line = max(smoothstep(0.02, 0.05, jump), 0.75 * smoothstep(0.35, 0.6, turn));
	ALBEDO = ink.rgb;
	ALPHA = line * (1.0 - smoothstep(fades_from, fades_to, nearest)) * 0.9;
}
