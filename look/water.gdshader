// A round pond: light edges, and rings that move slowly.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;

uniform vec4 deep : source_color = vec4(0.20, 0.55, 0.70, 1.0);
uniform vec4 shallow : source_color = vec4(0.38, 0.74, 0.80, 1.0);
uniform vec4 foam : source_color = vec4(0.88, 0.97, 0.97, 1.0);
uniform float radius = 2.4;

const vec3 SHADE = vec3(0.60, 0.65, 0.78);
varying vec2 place;

void vertex() {
	place = VERTEX.xz;
}

void fragment() {
	float angle = atan(place.y, place.x);
	float away = length(place) / radius + 0.02 * sin(angle * 5.0 + TIME * 0.5) + 0.012 * sin(angle * 11.0 - TIME * 0.8);
	vec3 water = mix(deep.rgb, shallow.rgb, step(0.68, away));
	float ring = step(0.965, sin(away * 26.0 - TIME * 0.9)) * step(0.15, away) * step(0.35, sin(angle * 3.0 + floor(away * 4.0) * 2.0));
	ALBEDO = mix(water, foam.rgb, max(ring * 0.7, step(0.95, away)));
	ROUGHNESS = 1.0;
	EMISSION = ALBEDO * SHADE;
}

void light() {
	DIFFUSE_LIGHT += (LIGHT_COLOR / PI) * 0.8 * smoothstep(0.45, 0.55, ATTENUATION);
}
