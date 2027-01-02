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

uniform sampler2D loam_albedo : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D loam_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D loam_rough : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_rough : filter_linear_mipmap_anisotropic, repeat_enable;

uniform float use_burned_obsidian = 0.0;
uniform sampler2D burned_albedo : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D burned_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D burned_rough : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec4 volcanic_ember_color : source_color = vec4(0.55, 0.14, 0.05, 1.0);

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_splat;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i + vec2(0.0, 0.0)), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y
	);
}

float fbm3(vec2 p) {
	float sum = 0.0;
	float amp = 0.5;
	mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		sum += vnoise(p) * amp;
		p = rot * p * 2.03 + vec2(17.1, 31.7);
		amp *= 0.5;
	}
	return sum / 0.875;
}

vec2 rot_uv(vec2 wp, float scale) {
	// ~37 deg rotation to break grid tiling periodicity
	return vec2(wp.x * 0.7986 - wp.y * 0.6018, wp.x * 0.6018 + wp.y * 0.7986) * scale;
}

vec2 rot_uv_alt(vec2 wp, float scale) {
	// ~112 deg oblique rotation for 3-phase anti-checkerboard breakup
	return vec2(wp.x * -0.3746 - wp.y * 0.9272, wp.x * 0.9272 - wp.y * 0.3746) * scale;
}

vec3 sample_pbr_albedo(sampler2D tex, vec2 wp, float scale, float n_macro, float n_phase) {
	vec3 a = texture(tex, wp * scale).rgb;
	vec3 b = texture(tex, rot_uv(wp, scale * 0.61) + vec2(0.37, 0.71)).rgb;
	vec3 c = texture(tex, rot_uv_alt(wp, scale * 0.43) + vec2(0.63, 0.19)).rgb;
	vec3 ab = mix(a, b, 0.38 + 0.16 * n_phase);
	return mix(ab, c, 0.28) * mix(0.82, 1.18, n_macro);
}

vec2 sample_pbr_normal_xz(sampler2D tex, vec2 wp, float scale) {
	vec2 a = texture(tex, wp * scale).xy * 2.0 - 1.0;
	vec2 b = texture(tex, rot_uv(wp, scale * 0.61) + vec2(0.37, 0.71)).xy * 2.0 - 1.0;
	return mix(a, b, 0.38);
}

float sample_pbr_rough(sampler2D tex, vec2 wp, float scale) {
	float a = texture(tex, wp * scale).r;
	float b = texture(tex, rot_uv(wp, scale * 0.61) + vec2(0.37, 0.71)).r;
	return mix(a, b, 0.40);
}

vec3 sample_rock_albedo(sampler2D tex, vec2 p2, float phase_w) {
	vec3 a = texture(tex, p2 * 0.17).rgb;
	vec3 b = texture(tex, rot_uv(p2, 0.097) + vec2(0.37, 0.71)).rgb;
	return mix(a, b, phase_w);
}

vec2 sample_rock_normal(sampler2D tex, vec2 p2, float phase_w) {
	vec2 a = texture(tex, p2 * 0.17).xy * 2.0 - 1.0;
	vec2 b_rot = texture(tex, rot_uv(p2, 0.097) + vec2(0.37, 0.71)).xy * 2.0 - 1.0;
	vec2 b = vec2(b_rot.x * 0.7986 + b_rot.y * 0.6018, -b_rot.x * 0.6018 + b_rot.y * 0.7986);
	return mix(a, b, phase_w);
}

float sample_rock_rough(sampler2D tex, vec2 p2, float phase_w) {
	float a = texture(tex, p2 * 0.17).r;
	float b = texture(tex, rot_uv(p2, 0.097) + vec2(0.37, 0.71)).r;
	return mix(a, b, phase_w);
}

float height_proxy(vec3 col) {
	return dot(col, vec3(0.30, 0.50, 0.20));
}

float height_blend_mask(float h_base, float h_top, float weight, float depth) {
	float w = clamp(weight, 0.0, 1.0);
	if (w <= 0.001) return 0.0;
	if (w >= 0.999) return 1.0;
	float a = h_base + (1.0 - w);
	float b = h_top + w;
	float ma = max(a, b) - depth;
	float b1 = max(a - ma, 0.0);
	float b2 = max(b - ma, 0.0);
	return b2 / max(b1 + b2, 0.0001);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_splat = COLOR;
}

void fragment() {
	vec2 wp = v_world_pos.xz;
	// 100% non-repeating procedural GLSL noise across 780x501m world (eliminates 45.4m / 10.5m noise_tex tiling)
	vec2 warp_vec = vec2(
		fbm3(wp * 0.019 + vec2(2.1, 7.3)) - 0.5,
		fbm3(wp * 0.019 + vec2(14.7, 3.9)) - 0.5
	);
	vec2 wp_warp = wp + warp_vec * 6.5;
	float n_macro = fbm3(wp_warp * 0.018);
	float n_edge = fbm3(wp_warp * 0.068);
	float n_med = fbm3(wp_warp * 0.085);
	float n_phase = vnoise(wp * 0.048);
	float n_detail = texture(noise_tex, wp * 0.37).r * 0.55 + vnoise(wp * 0.62) * 0.45;
	float splat_noise = (n_edge * 0.55 + n_detail * 0.45 - 0.5) * 0.38;

	// 1. Base Ashgraves / warm dark-fantasy earth (Ground024 + brown mud leaves + subtle loam)
	vec3 ash_raw = sample_pbr_albedo(ash_soil_albedo, wp, 0.22, n_macro, n_phase);
	vec3 ash_col = ash_raw * vec3(0.44, 0.42, 0.39);
	vec2 ash_n = sample_pbr_normal_xz(ash_soil_normal, wp, 0.22);
	float ash_r = sample_pbr_rough(ash_soil_rough, wp, 0.22);

	vec3 mud_raw = sample_pbr_albedo(dirt_albedo, wp, 0.22, n_macro, n_phase);
	vec3 mud_col = mud_raw * vec3(0.39, 0.36, 0.32);
	vec2 mud_n = sample_pbr_normal_xz(dirt_normal, wp, 0.22);
	float mud_r = sample_pbr_rough(dirt_rough, wp, 0.22);

	float soil_mix = clamp(n_macro * 0.65 + (n_med - 0.5) * 0.40, 0.0, 1.0);
	float soil_h_mask = height_blend_mask(height_proxy(ash_raw), height_proxy(mud_raw), soil_mix * 0.55, 0.18);
	vec3 col = mix(ash_col, mud_col, soil_h_mask);
	vec2 n_xz = mix(ash_n, mud_n, soil_h_mask);
	float rough = mix(ash_r, mud_r, soil_h_mask);

	// 2. Deadwood / Forest Loam (Ground068) & Deep Moss (Moss002) (G channel)
	if (v_splat.g > 0.005) {
		vec3 loam_raw = sample_pbr_albedo(loam_albedo, wp, 0.22, n_macro, n_phase);
		vec3 loam_col = loam_raw * vec3(0.39, 0.40, 0.36);
		vec2 loam_n = sample_pbr_normal_xz(loam_normal, wp, 0.22);
		float loam_r = sample_pbr_rough(loam_rough, wp, 0.22);

		vec3 moss_raw = sample_pbr_albedo(moss_albedo, wp, 0.24, n_macro, n_phase);
		vec3 moss_col = moss_raw * vec3(0.24, 0.29, 0.21);
		vec2 moss_n = sample_pbr_normal_xz(moss_normal, wp, 0.24);
		float moss_r = sample_pbr_rough(moss_rough, wp, 0.24);

		float forest_sub = height_blend_mask(height_proxy(loam_raw), height_proxy(moss_raw), smoothstep(0.36, 0.78, n_med * 0.6 + n_macro * 0.4), 0.18);
		vec3 forest_col = mix(loam_col, moss_col, forest_sub);
		float moss_w = height_blend_mask(height_proxy(col), mix(height_proxy(loam_raw), height_proxy(moss_raw), forest_sub), clamp(v_splat.g + splat_noise * smoothstep(0.01, 0.16, v_splat.g), 0.0, 1.0), 0.18);
		col = mix(col, forest_col, moss_w);
		n_xz = mix(n_xz, mix(loam_n, moss_n, forest_sub), moss_w);
		rough = mix(rough, mix(loam_r, moss_r, forest_sub), moss_w);
	}

	// 3. Triplanar Cliff Rock (clothes all +20..45m mountain slopes in Rock059)
	float slope_w = 1.0 - smoothstep(0.70, 0.88, v_world_normal.y);
	bool need_tri_rock = slope_w > 0.005;
	bool need_planar_rock = !need_tri_rock && ((v_splat.a > 0.005) || (v_splat.b > 0.005 && use_burned_obsidian < 0.995));

	vec3 rock_raw = vec3(0.45);
	vec3 rock_col = vec3(0.32);
	vec2 rn_xz = vec2(0.0);
	vec3 tri_rock_n_offset = vec3(0.0);
	float rock_r = 0.85;

	float rock_phase = 0.36 + 0.30 * n_phase;
	if (need_tri_rock) {
		vec3 tri_w = pow(abs(v_world_normal), vec3(4.0));
		tri_w /= max(tri_w.x + tri_w.y + tri_w.z, 0.0001);

		vec3 rock_accum = vec3(0.0);
		float rock_r_accum = 0.0;

		if (tri_w.x > 0.01) {
			vec2 p_zy = v_world_pos.zy + warp_vec * 0.45;
			rock_accum += sample_rock_albedo(rock_albedo, p_zy, rock_phase) * tri_w.x;
			vec2 rn_zy = sample_rock_normal(rock_normal, p_zy, rock_phase);
			tri_rock_n_offset += vec3(0.0, rn_zy.y, rn_zy.x) * tri_w.x;
			rock_r_accum += sample_rock_rough(rock_rough, p_zy, rock_phase) * tri_w.x;
		}
		if (tri_w.y > 0.01 || v_splat.a > 0.005) {
			vec2 p_xz = v_world_pos.xz + warp_vec * 0.45;
			rock_accum += sample_rock_albedo(rock_albedo, p_xz, rock_phase) * tri_w.y;
			rn_xz = sample_rock_normal(rock_normal, p_xz, rock_phase);
			tri_rock_n_offset += vec3(rn_xz.x, 0.0, rn_xz.y) * tri_w.y;
			rock_r_accum += sample_rock_rough(rock_rough, p_xz, rock_phase) * tri_w.y;
		}
		if (tri_w.z > 0.01) {
			vec2 p_xy = v_world_pos.xy + warp_vec * 0.45;
			rock_accum += sample_rock_albedo(rock_albedo, p_xy, rock_phase) * tri_w.z;
			vec2 rn_xy = sample_rock_normal(rock_normal, p_xy, rock_phase);
			tri_rock_n_offset += vec3(rn_xy.x, rn_xy.y, 0.0) * tri_w.z;
			rock_r_accum += sample_rock_rough(rock_rough, p_xy, rock_phase) * tri_w.z;
		}
		rock_raw = rock_accum * mix(0.80, 1.18, n_macro * 0.70 + n_edge * 0.30);
		rock_col = rock_raw * vec3(0.54, 0.53, 0.51);
		rock_r = rock_r_accum;
	} else if (need_planar_rock) {
		vec2 p_xz = v_world_pos.xz + warp_vec * 0.45;
		rock_raw = sample_rock_albedo(rock_albedo, p_xz, rock_phase) * mix(0.80, 1.18, n_macro * 0.70 + n_edge * 0.30);
		rock_col = rock_raw * vec3(0.54, 0.53, 0.51);
		rn_xz = sample_rock_normal(rock_normal, p_xz, rock_phase);
		rock_r = sample_rock_rough(rock_rough, p_xz, rock_phase);
	}

	// 4. Volcanic Obsidian Ridge & Burned Ash Alcoves (B channel -> multi-phase breakup kills NE checkerboard)
	float volc_w = 0.0;
	float ember_vein = 0.0;
	if (v_splat.b > 0.005) {
		float burn_mix = clamp(use_burned_obsidian, 0.0, 1.0);
		vec3 base_volc = (burn_mix < 0.995) ? rock_raw * vec3(0.45, 0.41, 0.46) : vec3(0.0);
		vec2 base_vn = (burn_mix < 0.995) ? rn_xz : vec2(0.0);
		float base_vr = (burn_mix < 0.995) ? rock_r * 0.9 : 0.8;

		vec3 volc_raw = base_volc;
		vec2 volc_n = base_vn;
		float volc_r_val = base_vr;
		if (burn_mix > 0.005) {
			vec3 b_col = sample_pbr_albedo(burned_albedo, wp + warp_vec * 2.2, 0.16, n_macro, n_phase);
			// Soften strong diagonal brightness contrast across burned_ground_01_diff_1k
			float b_lum = dot(b_col, vec3(0.3333));
			b_col = mix(b_col, vec3(b_lum), 0.30) * vec3(0.52, 0.50, 0.52);
			vec2 b_n = sample_pbr_normal_xz(burned_normal, wp + warp_vec * 2.2, 0.16);
			float b_r = sample_pbr_rough(burned_rough, wp + warp_vec * 2.2, 0.16);
			volc_raw = mix(base_volc, b_col, burn_mix);
			volc_n = mix(base_vn, b_n, burn_mix);
			volc_r_val = mix(base_vr, b_r, burn_mix);
		}
		ember_vein = smoothstep(0.76, 0.92, n_med) * smoothstep(0.48, 0.82, v_splat.b);
		vec3 volcanic_col = mix(volc_raw, volcanic_ember_color.rgb, ember_vein * 0.42);
		volc_w = height_blend_mask(height_proxy(col), height_proxy(volc_raw), clamp(v_splat.b + splat_noise * smoothstep(0.01, 0.16, v_splat.b), 0.0, 1.0), 0.18);
		col = mix(col, volcanic_col, volc_w);
		n_xz = mix(n_xz, volc_n, volc_w);
		rough = mix(rough, volc_r_val, volc_w);
	}

	// 5. Riverbank gravel / damp mud (A channel)
	if (v_splat.a > 0.005) {
		vec3 bank_col = mix(ash_col, rock_col, 0.45) * vec3(0.78, 0.77, 0.74);
		float bank_w = height_blend_mask(height_proxy(col), height_proxy(rock_raw), clamp(v_splat.a + splat_noise * smoothstep(0.01, 0.16, v_splat.a), 0.0, 1.0), 0.16);
		col = mix(col, bank_col, bank_w);
		n_xz = mix(n_xz, rn_xz, bank_w * 0.5);
	}

	// 6. 3-Tier Trails & Cobblestone Plazas (R channel: Plaza [0.78..1.0], MainRoad [0.62..0.76], SecondaryTrail [0.40..0.58], cobble-free Footpath [0.18..0.34])
	if (v_splat.r > 0.005) {
		float edge_perturb = (n_edge - 0.5) * 0.42 + (n_macro - 0.5) * 0.22 + (n_detail - 0.5) * 0.14;
		float edge_fade = smoothstep(0.005, 0.12, v_splat.r);
		float road_mask = clamp(v_splat.r + edge_perturb * edge_fade, 0.0, 1.0);

		float is_plaza = smoothstep(0.76, 0.90, v_splat.r);
		float is_main_road = smoothstep(0.57, 0.66, v_splat.r) * (1.0 - is_plaza);
		float is_secondary = smoothstep(0.36, 0.45, v_splat.r) * (1.0 - smoothstep(0.57, 0.66, v_splat.r));
		float is_footpath = smoothstep(0.14, 0.22, v_splat.r) * (1.0 - smoothstep(0.35, 0.44, v_splat.r));

		float plaza_wear = smoothstep(0.64, 0.88, n_macro * 0.58 + n_edge * 0.42);
		float center_track = smoothstep(0.54, 0.72, road_mask) * is_main_road;
		float cobble_noise = smoothstep(0.30, 0.72, n_edge * 0.55 + n_detail * 0.45);
		float rut_wear = smoothstep(0.58, 0.80, road_mask) * is_main_road * smoothstep(0.45, 0.78, n_med);
		float stray_gravel_cobble = is_secondary * smoothstep(0.76, 0.92, n_edge * 0.60 + n_detail * 0.40) * 0.08;
		float cobble_patch = clamp(
			max(
				is_plaza * mix(0.92, 0.66, plaza_wear),
				max(center_track * cobble_noise * mix(0.80, 0.38, rut_wear), stray_gravel_cobble)
			),
			0.0,
			1.0
		);

		float shoulder_t = smoothstep(0.16, 0.58, road_mask) * (1.0 - is_plaza * 0.75);
		vec3 shoulder_dirt = mix(ash_col * 0.88, mud_col * vec3(0.76, 0.71, 0.65), shoulder_t);
		vec3 trail_dirt = mix(mud_col * vec3(0.82, 0.76, 0.68), ash_col * 0.84, 0.35);
		vec3 road_col = mix(shoulder_dirt, trail_dirt, is_secondary * 0.75 + is_footpath * 0.85);
		float rut_r = clamp(mix(mud_r, 0.54, center_track * 0.45), 0.42, 0.90);
		vec2 road_n_xz = mix(ash_n, mud_n, shoulder_t);
		float road_r_val = rut_r;
		float road_h_proxy = mix(height_proxy(ash_raw), height_proxy(mud_raw), shoulder_t);

		if (cobble_patch > 0.005) {
			vec3 cobble_raw = sample_pbr_albedo(road_albedo, wp, 0.40, n_macro, n_phase);
			vec3 cobble_col = cobble_raw * vec3(0.35, 0.36, 0.38);
			vec2 cobble_n = sample_pbr_normal_xz(road_normal, wp, 0.40);
			float cobble_r = sample_pbr_rough(road_rough, wp, 0.40);
			float cobble_h_blend = height_blend_mask(height_proxy(mud_raw), height_proxy(cobble_raw), cobble_patch, 0.24);
			road_col = mix(road_col, cobble_col, cobble_h_blend);
			road_n_xz = mix(road_n_xz, cobble_n, cobble_h_blend);
			road_r_val = mix(rut_r, cobble_r, cobble_h_blend);
			road_h_proxy = mix(road_h_proxy, height_proxy(cobble_raw), cobble_h_blend);
		}

		float footpath_patch = smoothstep(0.14, 0.42, road_mask + (n_edge - 0.5) * 0.34 + (n_detail - 0.5) * 0.20) * 0.78;
		float soft_edge = mix(smoothstep(0.04, 0.58, road_mask), footpath_patch, is_footpath);
		float road_w = height_blend_mask(height_proxy(col), road_h_proxy, soft_edge, 0.28);
		col = mix(col, road_col, road_w);
		n_xz = mix(n_xz, road_n_xz, road_w);
		rough = mix(rough, road_r_val, road_w);
	}

	// 6b. Organic moss, fallen leaves & damp dirt near plateau/wall skirts & plaza edges
	float skirt_slope = smoothstep(0.95, 0.84, v_world_normal.y) * (1.0 - slope_w);
	float plaza_edge_noise = smoothstep(0.62, 0.86, n_macro * 0.55 + n_edge * 0.45) * smoothstep(0.76, 0.90, v_splat.r);
	float breakup_mask = clamp(max(skirt_slope * 0.65, plaza_edge_noise * 0.45) * smoothstep(0.32, 0.72, n_edge * 0.65 + n_detail * 0.35), 0.0, 1.0);
	if (breakup_mask > 0.005) {
		vec3 leaf_dirt_col = mud_col * vec3(0.72, 0.68, 0.62);
		vec3 skirt_moss_col = sample_pbr_albedo(moss_albedo, wp, 0.24, n_macro, n_phase) * vec3(0.24, 0.29, 0.21);
		float moss_vs_leaf = smoothstep(0.45, 0.76, n_med);
		vec3 skirt_col = mix(leaf_dirt_col, skirt_moss_col, moss_vs_leaf);
		col = mix(col, skirt_col, breakup_mask * 0.62);
		rough = mix(rough, mix(mud_r, 0.90, moss_vs_leaf), breakup_mask * 0.60);
	}

	// 7. Steep slope triplanar rock (smooth, no elevation strata)
	float rock_mask = 0.0;
	if (need_tri_rock) {
		rock_mask = height_blend_mask(height_proxy(col), height_proxy(rock_raw), slope_w, 0.16);
		col = mix(col, rock_col, clamp(rock_mask * 0.95, 0.0, 1.0));
		rough = mix(rough, rock_r, rock_mask);
	}

	// 8. Restricted wet shoreline sheen near water level (v_splat.a only)
	float wetness = (v_splat.a > 0.005) ? (clamp(v_splat.a * 1.25, 0.0, 1.0) * (1.0 - smoothstep(-0.55, -0.08, v_world_pos.y))) : 0.0;
	col *= mix(1.0, 0.66, wetness * 0.85);

	vec3 planar_n = normalize(v_world_normal + vec3(n_xz.x, 0.0, n_xz.y) * 0.95);
	vec3 world_n = planar_n;
	if (rock_mask > 0.005) {
		vec3 tri_n = normalize(v_world_normal + tri_rock_n_offset * 0.95);
		world_n = normalize(mix(planar_n, tri_n, rock_mask));
	}
	NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);

	ALBEDO = col;
	ROUGHNESS = clamp(mix(rough, 0.26, wetness * 0.85), 0.24, 0.95);
	METALLIC = 0.02 + volc_w * 0.05;
	SPECULAR = 0.42 + wetness * 0.30;
	EMISSION = volcanic_ember_color.rgb * ember_vein * 0.25;
}
