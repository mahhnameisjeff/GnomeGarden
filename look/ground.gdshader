// Grass in patches of two greens, wherever the ground is.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;

uniform vec4 light_grass : source_color = vec4(0.56, 0.75, 0.32, 1.0);
uniform vec4 dark_grass : source_color = vec4(0.47, 0.68, 0.29, 1.0);

const vec3 SHADE = vec3(0.50, 0.55, 0.74);
varying vec2 place;

float random(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = smoothstep(0.0, 1.0, fract(p));
	return mix(mix(random(i), random(i + vec2(1.0, 0.0)), f.x), mix(random(i + vec2(0.0, 1.0)), random(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	float patches = noise(place * 0.45) * 0.7 + noise(place * 1.7) * 0.3;
	ALBEDO = mix(dark_grass.rgb, light_grass.rgb, smoothstep(0.49, 0.51, patches));
	ROUGHNESS = 1.0;
	EMISSION = ALBEDO * SHADE;
}

void light() {
	DIFFUSE_LIGHT += (LIGHT_COLOR / PI) * smoothstep(0.35, 0.65, ATTENUATION);
}
