// Light in three flat steps, like paint.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, specular_disabled;

uniform vec4 color : source_color = vec4(1.0);
uniform sampler2D picture : source_color, filter_nearest, hint_default_white;
// For a picture with more in it than a few plain colors.
uniform sampler2D fine_picture : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
// How often the picture fits on the model, and where it begins.
uniform vec4 tiles = vec4(1.0, 1.0, 0.0, 0.0);
// The eyes of the gnome have their picture on the second layout.
uniform bool uses_second_layout = false;
uniform bool uses_vertex_colors = false;
// Whatever is less solid than that is a gap, for example between the hairs.
uniform float solid_from = 0.0;
// More than 1 brightens the dark colors, and leaves the light ones almost as they are.
uniform float lift = 1.0;
// How far the wind moves it, for each unit of height above its own origin.
uniform float sway = 0.0;

// Where the gnome is. Whatever hides him gets a round hole.
global uniform vec3 gnome_place;
const float HOLE = 0.85;
// Somebody with a hole would look terrible.
uniform bool stays_whole = false;

const vec3 SHADE = vec3(0.50, 0.55, 0.74);

void vertex() {
	vec3 place = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	VERTEX.x += sin(TIME * 1.6 + place.x * 1.3 + place.z * 0.7) * sway * max(VERTEX.y, 0.0);
}

void fragment() {
	if (!IN_SHADOW_PASS && !stays_whole) {
		vec3 gnome = (VIEW_MATRIX * vec4(gnome_place, 1.0)).xyz;
		// How far it is from the line between the camera and him. So the closer to the camera, the larger the hole looks.
		vec2 beside = VERTEX.xy - gnome.xy * (VERTEX.z / gnome.z);
		if (VERTEX.z > gnome.z + 0.6 && length(beside) < HOLE) {
			discard;
		}
	}

	vec2 spot = (uses_second_layout ? UV2 : UV) * tiles.xy + tiles.zw;
	vec4 mixed = color * texture(picture, spot) * texture(fine_picture, spot) * (uses_vertex_colors ? COLOR : vec4(1.0));
	if (mixed.a < solid_from) {
		discard;
	}

	vec3 paint = mixed.rgb;
	ALBEDO = paint * pow(max(dot(paint, vec3(0.21, 0.72, 0.07)), 0.001), 1.0 / lift - 1.0);
	ROUGHNESS = 1.0;
	EMISSION = ALBEDO * SHADE;
}

void light() {
	float sun = dot(NORMAL, LIGHT) * 0.5 + 0.5;
	float shadow = smoothstep(0.35, 0.65, ATTENUATION);
	float bands = 0.75 * smoothstep(0.50, 0.52, sun) + 0.25 * smoothstep(0.80, 0.82, sun);
	DIFFUSE_LIGHT += (LIGHT_COLOR / PI) * bands * shadow;
}
