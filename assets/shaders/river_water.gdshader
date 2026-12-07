shader_type spatial;
render_mode specular_schlick_ggx, cull_disabled;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform vec4 deep_water_color : source_color = vec4(0.065, 0.135, 0.145, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.145, 0.235, 0.215, 1.0);
uniform vec4 foam_color : source_color = vec4(0.46, 0.54, 0.52, 1.0);
uniform float flow_speed = 0.055;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv_a = v_world_pos.xz * 0.065 + vec2(TIME * flow_speed * 0.38, TIME * flow_speed * 0.95);
	vec2 uv_b = v_world_pos.xz * 0.135 + vec2(-TIME * flow_speed * 0.30, TIME * flow_speed * 0.68);
	vec2 uv_c = v_world_pos.xz * 0.280 + vec2(TIME * flow_speed * 0.22, -TIME * flow_speed * 0.40);
	float n1 = texture(noise_tex, uv_a).r;
	float n2 = texture(noise_tex, uv_b).r;
	float n3 = texture(noise_tex, uv_c).r;
	float ripple = n1 * 0.45 + n2 * 0.35 + n3 * 0.20;

	float edge_dist = min(UV.x, 1.0 - UV.x);
	float shallow = 1.0 - smoothstep(0.05, 0.38, edge_dist);
	float bank_foam = (1.0 - smoothstep(0.02, 0.18, edge_dist)) * smoothstep(0.48, 0.72, ripple);

	vec3 water_col = mix(deep_water_color.rgb, shallow_water_color.rgb, clamp(shallow * 0.85 + (ripple - 0.45) * 0.42, 0.0, 1.0));
	water_col = mix(water_col, foam_color.rgb, clamp(bank_foam * 0.55, 0.0, 0.68));

	vec3 wn = normalize(vec3((n1 - 0.5) * 0.22 + (n3 - 0.5) * 0.12, 1.0, (n2 - 0.5) * 0.22 - (n3 - 0.5) * 0.12));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	water_col = mix(water_col, vec3(0.24, 0.32, 0.38), fresnel * 0.32);

	ALBEDO = water_col;
	ALPHA = mix(0.25, 0.88, smoothstep(0.0, 0.14, edge_dist));
	ROUGHNESS = mix(0.16, 0.36, bank_foam);
	METALLIC = 0.06;
	SPECULAR = 0.85;
}
