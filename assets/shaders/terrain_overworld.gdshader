shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;

uniform sampler2D road_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D dirt_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D ash_soil_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D ash_soil_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D ash_soil_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D moss_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec4 volcanic_ember_color : source_color = vec4(0.55, 0.14, 0.05, 1.0);

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_splat;

vec3 sample_pbr_albedo(sampler2D tex, vec2 wp, float scale, float n_macro) {
	vec2 uv1 = wp * scale;
	vec2 uv2 = vec2(wp.x * 0.866 - wp.y * 0.5, wp.x * 0.5 + wp.y * 0.866) * (scale * 0.47) + vec2(0.37, 0.71);
	vec3 a = texture(tex, uv1).rgb;
	vec3 b = texture(tex, uv2).rgb;
	return mix(a, b, clamp(n_macro * 0.55 + 0.15, 0.0, 0.7));
}

vec2 sample_pbr_normal_xz(sampler2D tex, vec2 wp, float scale, float n_macro) {
	vec2 uv1 = wp * scale;
	vec2 uv2 = vec2(wp.x * 0.866 - wp.y * 0.5, wp.x * 0.5 + wp.y * 0.866) * (scale * 0.47) + vec2(0.37, 0.71);
	vec2 n1 = texture(tex, uv1).xy * 2.0 - 1.0;
	vec2 n2 = texture(tex, uv2).xy * 2.0 - 1.0;
	return mix(n1, n2, clamp(n_macro * 0.55 + 0.15, 0.0, 0.7));
}

float sample_pbr_rough(sampler2D tex, vec2 wp, float scale, float n_macro) {
	vec2 uv1 = wp * scale;
	vec2 uv2 = vec2(wp.x * 0.866 - wp.y * 0.5, wp.x * 0.5 + wp.y * 0.866) * (scale * 0.47) + vec2(0.37, 0.71);
	return mix(texture(tex, uv1).r, texture(tex, uv2).r, clamp(n_macro * 0.55 + 0.15, 0.0, 0.7));
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_splat = COLOR;
}

void fragment() {
	vec2 wp = v_world_pos.xz;
	float n_macro = texture(noise_tex, wp * 0.022).r;
	float n_med = texture(noise_tex, wp * 0.095).r;
	float n_detail = texture(noise_tex, wp * 0.42).r;

	// 1. Base Ashgraves / dirt soil (Ground068 + Ground024 macro blend -> readable mid-value)
	vec3 ash_col = sample_pbr_albedo(ash_soil_albedo, wp, 0.28, n_macro) * vec3(0.84, 0.82, 0.78);
	vec2 ash_n = sample_pbr_normal_xz(ash_soil_normal, wp, 0.28, n_macro);
	float ash_r = sample_pbr_rough(ash_soil_rough, wp, 0.28, n_macro);

	vec3 mud_col = sample_pbr_albedo(dirt_albedo, wp, 0.28, n_macro) * vec3(0.86, 0.82, 0.74);
	vec2 mud_n = sample_pbr_normal_xz(dirt_normal, wp, 0.28, n_macro);
	float mud_r = sample_pbr_rough(dirt_rough, wp, 0.28, n_macro);

	float soil_mix = clamp(n_macro * 0.65 + (n_med - 0.5) * 0.35, 0.0, 1.0);
	vec3 col = mix(ash_col, mud_col, soil_mix * 0.55);
	vec2 n_xz = mix(ash_n, mud_n, soil_mix * 0.55);
	float rough = mix(ash_r, mud_r, soil_mix * 0.55);

	// 2. Deadwood / Forest Moss & Loam (G channel -> Moss002 + Ground024 patches)
	vec3 moss_col = sample_pbr_albedo(moss_albedo, wp, 0.30, n_macro) * vec3(0.62, 0.76, 0.52);
	vec2 moss_n = sample_pbr_normal_xz(moss_normal, wp, 0.30, n_macro);
	float moss_r = sample_pbr_rough(moss_rough, wp, 0.30, n_macro);
	vec3 forest_col = mix(mud_col * vec3(0.82, 0.90, 0.76), moss_col, smoothstep(0.28, 0.68, n_med));
	float moss_w = clamp(v_splat.g * mix(0.75, 1.15, n_med), 0.0, 1.0);
	col = mix(col, forest_col, moss_w);
	n_xz = mix(n_xz, mix(mud_n, moss_n, 0.65), moss_w);
	rough = mix(rough, mix(mud_r, moss_r, 0.65), moss_w);

	// 3. Volcanic Obsidian Ridge (B channel -> dark slate rock + subtle ember veins)
	vec3 rock_col = sample_pbr_albedo(rock_albedo, wp, 0.22, n_macro) * vec3(0.82, 0.85, 0.90);
	vec2 rock_n = sample_pbr_normal_xz(rock_normal, wp, 0.22, n_macro);
	float rock_r = sample_pbr_rough(rock_rough, wp, 0.22, n_macro);
	float ember_vein = smoothstep(0.76, 0.92, n_med) * smoothstep(0.45, 0.80, v_splat.b);
	vec3 volcanic_col = mix(rock_col * vec3(0.42, 0.36, 0.46), volcanic_ember_color.rgb, ember_vein * 0.42);
	float volc_w = clamp(v_splat.b, 0.0, 1.0);
	col = mix(col, volcanic_col, volc_w);
	n_xz = mix(n_xz, rock_n, volc_w);
	rough = mix(rough, rock_r * 0.9, volc_w);

	// 4. Riverbank gravel / damp mud (A channel)
	vec3 bank_col = mix(ash_col, rock_col, 0.45) * vec3(0.88, 0.86, 0.82);
	float bank_w = clamp(v_splat.a, 0.0, 1.0);
	col = mix(col, bank_col, bank_w);
	n_xz = mix(n_xz, rock_n, bank_w * 0.5);

	// 5. Cobblestone & Mud-Rut Road (R channel -> PavingStones141 + Ground024 ruts)
	vec3 cobble_col = sample_pbr_albedo(road_albedo, wp, 0.58, n_macro) * vec3(0.95, 0.94, 0.92);
	vec2 cobble_n = sample_pbr_normal_xz(road_normal, wp, 0.58, n_macro);
	float cobble_r = sample_pbr_rough(road_rough, wp, 0.58, n_macro);
	// Blend cobbles cleanly in center of road, muddy verge on shoulders; full cobbles in Oakhaven hub (v_splat.r > 0.88)
	float cobble_patch = smoothstep(0.22, 0.62, n_med * 0.55 + n_detail * 0.45) * smoothstep(0.22, 0.72, v_splat.r);
	cobble_patch = max(cobble_patch, smoothstep(0.87, 0.96, v_splat.r));
	vec3 road_col = mix(mud_col * 0.96, cobble_col, cobble_patch * 0.90);
	vec2 road_n_xz = mix(mud_n, cobble_n, cobble_patch * 0.90);
	float road_r_val = mix(mud_r, cobble_r, cobble_patch * 0.90);
	float road_w = clamp(v_splat.r * mix(0.86, 1.08, n_detail), 0.0, 1.0);
	col = mix(col, road_col, road_w);
	n_xz = mix(n_xz, road_n_xz, road_w);
	rough = mix(rough, road_r_val, road_w);

	// 6. Steep slope rock strata (Rock064)
	float rock_mask = 1.0 - smoothstep(0.72, 0.90, v_world_normal.y);
	float strata = sin(v_world_pos.y * 2.4 + n_macro * 4.5) * 0.08 + 0.96;
	col = mix(col, rock_col * strata, clamp(rock_mask * 0.92, 0.0, 1.0));
	n_xz = mix(n_xz, rock_n, rock_mask);
	rough = mix(rough, rock_r, rock_mask);

	// 7. Wet shoreline sheen near water level
	float wetness = 1.0 - smoothstep(-0.65, 0.22, v_world_pos.y);
	col *= mix(1.0, 0.68, wetness * 0.82);

	// Lift extreme shadows slightly so ground never crushes to pitch black
	col = max(col, vec3(0.075, 0.080, 0.088));

	vec3 world_n = normalize(v_world_normal + vec3(n_xz.x, 0.0, n_xz.y) * 0.78);
	NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);

	ALBEDO = col;
	ROUGHNESS = clamp(mix(rough, 0.30, wetness * 0.82), 0.26, 0.95);
	METALLIC = 0.02 + volc_w * 0.05;
	SPECULAR = 0.42 + wetness * 0.28;
	EMISSION = volcanic_ember_color.rgb * ember_vein * 0.25;
}
