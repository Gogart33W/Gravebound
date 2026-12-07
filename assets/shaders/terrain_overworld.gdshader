shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform vec4 ash_soil_dark : source_color = vec4(0.085, 0.085, 0.095, 1.0);
uniform vec4 ash_soil_light : source_color = vec4(0.155, 0.148, 0.140, 1.0);
uniform vec4 road_dirt_color : source_color = vec4(0.245, 0.195, 0.145, 1.0);
uniform vec4 road_cobble_color : source_color = vec4(0.185, 0.175, 0.165, 1.0);
uniform vec4 moss_forest_dark : source_color = vec4(0.065, 0.115, 0.065, 1.0);
uniform vec4 moss_forest_light : source_color = vec4(0.125, 0.185, 0.095, 1.0);
uniform vec4 volcanic_ash_color : source_color = vec4(0.055, 0.045, 0.060, 1.0);
uniform vec4 volcanic_ember_color : source_color = vec4(0.320, 0.085, 0.040, 1.0);
uniform vec4 riverbank_gravel : source_color = vec4(0.165, 0.155, 0.135, 1.0);
uniform vec4 cliff_rock_dark : source_color = vec4(0.110, 0.115, 0.128, 1.0);
uniform vec4 cliff_rock_light : source_color = vec4(0.205, 0.210, 0.225, 1.0);

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_splat;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_splat = COLOR;
}

void fragment() {
	float n_macro = texture(noise_tex, v_world_pos.xz * 0.022).r;
	float n_med = texture(noise_tex, v_world_pos.xz * 0.11).r;
	float n_detail = texture(noise_tex, v_world_pos.xz * 0.48).r;

	// Base soil: ashen graveyard dirt
	vec3 base_soil = mix(ash_soil_dark.rgb, ash_soil_light.rgb, clamp(0.30 + 0.55 * n_macro + 0.25 * (n_detail - 0.5), 0.0, 1.0));

	// Forest moss & turf (G channel)
	vec3 forest_col = mix(moss_forest_dark.rgb, moss_forest_light.rgb, clamp(n_macro * 0.65 + n_med * 0.35, 0.0, 1.0));
	float moss_w = clamp(v_splat.g * mix(0.78, 1.12, n_med), 0.0, 1.0);
	vec3 col = mix(base_soil, forest_col, moss_w);

	// Volcanic ash & obsidian ridge (B channel)
	float ember_vein = smoothstep(0.76, 0.92, n_med) * smoothstep(0.45, 0.80, v_splat.b);
	vec3 volcanic_col = mix(volcanic_ash_color.rgb, volcanic_ember_color.rgb, ember_vein * 0.45);
	float volc_w = clamp(v_splat.b, 0.0, 1.0);
	col = mix(col, volcanic_col, volc_w);

	// Riverbank sand & wet gravel (A channel)
	vec3 bank_col = riverbank_gravel.rgb * mix(0.80, 1.12, n_detail);
	float bank_w = clamp(v_splat.a, 0.0, 1.0);
	col = mix(col, bank_col, bank_w);

	// Winding packed dirt & cobblestone road (R channel)
	float cobble_mix = smoothstep(0.35, 0.72, n_detail) * 0.55;
	vec3 road_col = mix(road_dirt_color.rgb, road_cobble_color.rgb, cobble_mix) * mix(0.86, 1.08, n_med);
	float road_w = clamp(v_splat.r * mix(0.85, 1.05, n_detail), 0.0, 1.0);
	col = mix(col, road_col, road_w);

	// Steep slope rock strata based on world normal Y
	float rock_mask = 1.0 - smoothstep(0.72, 0.90, v_world_normal.y);
	vec3 rock_col = mix(cliff_rock_dark.rgb, cliff_rock_light.rgb, clamp(n_med * 0.7 + n_detail * 0.3, 0.0, 1.0));
	float strata = sin(v_world_pos.y * 2.8 + n_macro * 4.5) * 0.08 + 0.96;
	col = mix(col, rock_col * strata, clamp(rock_mask * 0.92, 0.0, 1.0));

	// Wet shoreline darkening near water level
	float wetness = 1.0 - smoothstep(-0.65, 0.18, v_world_pos.y);
	col *= mix(1.0, 0.62, wetness * 0.85);

	// Subtle detail normal perturbation in view space
	float gx = (n_detail - 0.5) * 0.32 + (n_med - 0.5) * 0.18;
	float gz = (n_med - 0.5) * 0.32 - (n_detail - 0.5) * 0.18;
	vec3 perturbed_wn = normalize(v_world_normal + vec3(gx, 0.0, gz) * 0.22);
	NORMAL = normalize((VIEW_MATRIX * vec4(perturbed_wn, 0.0)).xyz);

	ALBEDO = col;
	float base_rough = mix(0.88, 0.72, road_w * 0.6 + rock_mask * 0.4);
	ROUGHNESS = clamp(mix(base_rough, 0.34, wetness * 0.85), 0.28, 0.96);
	METALLIC = 0.02 + volc_w * 0.08;
	SPECULAR = 0.35 + wetness * 0.25;
	EMISSION = volcanic_ember_color.rgb * ember_vein * 0.22;
}
