shader_type spatial;
render_mode specular_schlick_ggx, cull_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform vec4 deep_water_color : source_color = vec4(0.028, 0.068, 0.042, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.115, 0.195, 0.088, 1.0);
uniform vec4 foam_color : source_color = vec4(0.32, 0.40, 0.28, 1.0);
uniform float flow_speed = 0.055;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Per-pixel water depth via DEPTH_TEXTURE
	float raw_d = texture(depth_tex, SCREEN_UV).r;
	vec4 ndc = vec4(SCREEN_UV * 2.0 - 1.0, raw_d, 1.0);
	vec4 view_pos = INV_PROJECTION_MATRIX * ndc;
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, (-view_pos.z) - (-VERTEX.z));

	// Tight dual-wave ripples + macro swamp scum noise
	vec2 wp = v_world_pos.xz;
	vec2 uv_a = wp * 0.45 + vec2(TIME * flow_speed * 0.38, TIME * flow_speed * 0.95);
	vec2 uv_b = wp * 0.95 + vec2(-TIME * flow_speed * 0.30, TIME * flow_speed * 0.68);
	vec2 uv_c = wp * 0.22 + vec2(TIME * flow_speed * 0.14, -TIME * flow_speed * 0.22);
	float n1 = texture(noise_tex, uv_a).r;
	float n2 = texture(noise_tex, uv_b).r;
	float n3 = texture(noise_tex, uv_c).r;
	float ripple = n1 * 0.45 + n2 * 0.35 + n3 * 0.20;

	// Murky olive-moss swamp palette (graded so even legacy scene params read olive-moss)
	vec3 deep_col = mix(deep_water_color.rgb * vec3(0.45, 0.58, 0.34), vec3(0.028, 0.068, 0.042), 0.72);
	vec3 shallow_col = mix(shallow_water_color.rgb * vec3(0.75, 0.85, 0.45), vec3(0.115, 0.195, 0.088), 0.72);
	vec3 foam_col = mix(foam_color.rgb * vec3(0.72, 0.78, 0.60), vec3(0.32, 0.40, 0.28), 0.65);

	float shallow_mask = 1.0 - smoothstep(0.08, 1.35, water_depth);
	vec3 water_col = mix(deep_col, shallow_col, clamp(shallow_mask * 0.85 + (ripple - 0.45) * 0.28, 0.0, 1.0));

	// Shallow caustics glow in teal-green (04_swamp_rotmire_bridges.jpg)
	float caustic = (1.0 - smoothstep(0.0, 0.18, abs(n1 - n2))) * (1.0 - smoothstep(0.05, 1.20, water_depth));
	water_col += vec3(0.22, 0.42, 0.28) * caustic * 0.42;

	// Bank/piling foam from water_depth
	float bank_foam = (1.0 - smoothstep(0.02, 0.28, water_depth)) * smoothstep(0.48, 0.74, ripple);
	water_col = mix(water_col, foam_col, clamp(bank_foam * 0.55, 0.0, 0.65));

	// Floating algae / duckweed scum patches biased to shallow edges
	float scum_noise = texture(noise_tex, wp * 0.085 + vec2(TIME * flow_speed * 0.04, 0.0)).r;
	float duckweed = smoothstep(0.62, 0.78, scum_noise) * (1.0 - smoothstep(0.15, 0.90, water_depth));
	water_col = mix(water_col, vec3(0.16, 0.25, 0.09), duckweed * 0.85);

	vec3 wn = normalize(vec3((n1 - 0.5) * 0.42 + (n3 - 0.5) * 0.18, 1.0, (n2 - 0.5) * 0.42 - (n3 - 0.5) * 0.18));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	water_col = mix(water_col, vec3(0.10, 0.15, 0.13), fresnel * 0.28 * (1.0 - duckweed));

	ALBEDO = water_col;
	ALPHA = mix(mix(0.18, 0.94, smoothstep(0.0, 0.35, water_depth)), 0.96, duckweed);
	ROUGHNESS = mix(mix(0.09, 0.32, bank_foam), 0.65, duckweed);
	METALLIC = 0.04;
	SPECULAR = mix(0.85, 0.15, duckweed);
}
