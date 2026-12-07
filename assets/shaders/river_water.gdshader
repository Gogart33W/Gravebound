shader_type spatial;
render_mode specular_schlick_ggx, cull_disabled;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform vec4 deep_water_color : source_color = vec4(0.035, 0.075, 0.105, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.085, 0.155, 0.185, 1.0);
uniform vec4 foam_color : source_color = vec4(0.42, 0.50, 0.54, 1.0);
uniform float flow_speed = 0.06;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv_a = v_world_pos.xz * 0.085 + vec2(TIME * flow_speed * 0.45, TIME * flow_speed);
	vec2 uv_b = v_world_pos.xz * 0.160 + vec2(-TIME * flow_speed * 0.35, TIME * flow_speed * 0.72);
	float n1 = texture(noise_tex, uv_a).r;
	float n2 = texture(noise_tex, uv_b).r;
	float ripple = (n1 + n2) * 0.5;

	float edge_dist = min(UV.x, 1.0 - UV.x);
	float shallow = 1.0 - smoothstep(0.04, 0.34, edge_dist);
	float bank_foam = (1.0 - smoothstep(0.0, 0.16, edge_dist)) * smoothstep(0.44, 0.74, ripple);

	vec3 water_col = mix(deep_water_color.rgb, shallow_water_color.rgb, clamp(shallow + (ripple - 0.5) * 0.35, 0.0, 1.0));
	water_col = mix(water_col, foam_color.rgb, clamp(bank_foam * 0.65, 0.0, 0.75));

	vec3 wn = normalize(vec3((n1 - 0.5) * 0.24, 1.0, (n2 - 0.5) * 0.24));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	ALBEDO = water_col;
	ALPHA = mix(0.86, 0.55, 1.0 - smoothstep(0.0, 0.10, edge_dist));
	ROUGHNESS = mix(0.14, 0.35, bank_foam);
	METALLIC = 0.08;
	SPECULAR = 0.82;
}
