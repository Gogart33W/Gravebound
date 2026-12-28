shader_type spatial;
render_mode specular_schlick_ggx, cull_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform vec4 deep_water_color : source_color = vec4(0.028, 0.068, 0.042, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.115, 0.195, 0.088, 1.0);
uniform vec4 foam_color : source_color = vec4(0.32, 0.40, 0.28, 1.0);
uniform float flow_speed = 0.055;

varying vec3 v_world_pos;
varying vec2 v_river_uv;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_river_uv = UV;
}

void fragment() {
	// Per-pixel water depth via DEPTH_TEXTURE
	float raw_d = texture(depth_tex, SCREEN_UV).r;
	vec4 ndc = vec4(SCREEN_UV * 2.0 - 1.0, raw_d, 1.0);
	vec4 view_pos = INV_PROJECTION_MATRIX * ndc;
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, (-view_pos.z) - (-VERTEX.z));

	// Downstream UV-aligned dual currents + macro turbulence (uses noise_arena_detail.tres)
	vec2 wp = v_world_pos.xz;
	float t_flow = TIME * flow_speed;
	vec2 uv_a = vec2(
		v_river_uv.x * 2.8 + sin(v_river_uv.y * 6.0 - t_flow * 2.0) * 0.05,
		v_river_uv.y * 4.2 - t_flow * 2.8
	);
	vec2 uv_b = vec2(v_river_uv.x * 5.0 - 0.31, v_river_uv.y * 7.0 - t_flow * 4.1);
	vec2 uv_c = vec2(v_river_uv.x * 1.6 + 0.17, v_river_uv.y * 2.2 - t_flow * 1.5);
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
	water_col += vec3(0.22, 0.42, 0.28) * caustic * 0.38;

	// Animated shoreline ripples & StonePier_0..3 wake rings (water_depth < 0.48)
	float shore_band = (1.0 - smoothstep(0.02, 0.48, water_depth)) * smoothstep(0.0, 0.02, water_depth);
	float shore_wave = 0.5 + 0.5 * sin(water_depth * 28.0 - TIME * 2.8 + ripple * 5.0);
	float wake_crest = smoothstep(0.54, 0.86, shore_wave * (0.65 + 0.35 * n2));
	float bank_foam = clamp(
		(1.0 - smoothstep(0.01, 0.26, water_depth)) * smoothstep(0.42, 0.72, ripple) * 0.85
		+ shore_band * wake_crest * 0.72,
		0.0, 1.0
	);
	water_col = mix(water_col, foam_col, clamp(bank_foam * 0.68, 0.0, 0.72));

	// Floating algae / duckweed scum patches biased to shallow edges, drifting slowly downstream
	float scum_noise = texture(noise_tex, vec2(v_river_uv.x * 0.85, v_river_uv.y * 1.15 - t_flow * 0.25) + wp * 0.035).r;
	float duckweed = smoothstep(0.62, 0.78, scum_noise) * (1.0 - smoothstep(0.15, 0.90, water_depth));
	water_col = mix(water_col, vec3(0.16, 0.25, 0.09), duckweed * 0.85);

	vec3 wn = normalize(vec3((n1 - 0.5) * 0.42 + (n3 - 0.5) * 0.18, 1.0, (n2 - 0.5) * 0.42 - (n3 - 0.5) * 0.18));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	water_col = mix(water_col, vec3(0.10, 0.15, 0.13), fresnel * 0.28 * (1.0 - duckweed));

	ALBEDO = water_col;
	float base_alpha = mix(0.24, 0.94, smoothstep(0.0, 0.34, water_depth));
	ALPHA = mix(max(base_alpha, bank_foam * 0.82), 0.96, duckweed);
	ROUGHNESS = mix(mix(0.09, 0.32, bank_foam), 0.65, duckweed);
	METALLIC = 0.04;
	SPECULAR = mix(0.85, 0.15, duckweed);
}
