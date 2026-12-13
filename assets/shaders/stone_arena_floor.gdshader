shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_albedo : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_rough : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float pbr_blend : hint_range(0.0, 1.0) = 0.92;
uniform float pbr_scale = 0.34;
uniform vec4 stone_dark : source_color = vec4(0.16, 0.18, 0.22, 1.0);
uniform vec4 stone_light : source_color = vec4(0.28, 0.31, 0.36, 1.0);
uniform vec4 mortar_color : source_color = vec4(0.065, 0.07, 0.085, 1.0);
uniform vec4 moss_color : source_color = vec4(0.09, 0.15, 0.08, 1.0);
uniform vec4 rune_color : source_color = vec4(0.90, 0.42, 0.15, 1.0);
uniform float tile_size = 1.8;
uniform vec2 arena_center = vec2(0.0, -4.0);
uniform float ring_radius = 6.2;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 wp = v_world_pos.xz;
	float n_macro = texture(noise_tex, wp * 0.065).r;
	float n_med = texture(noise_tex, wp * 0.22).r;
	float n_detail = texture(noise_tex, wp * 0.58).r;

	// Single sharp world-XZ PBR stone sample (no dual-copy blur, no 2.0m synthetic grid bevels)
	vec2 uv = wp * pbr_scale;
	vec3 pbr_col = texture(stone_albedo, uv).rgb * mix(0.84, 1.14, n_macro);
	vec2 pbr_nxz = texture(stone_normal, uv).xy * 2.0 - 1.0;
	float pbr_r = texture(stone_rough, uv).r;

	vec3 fallback_stone = mix(stone_dark.rgb, stone_light.rgb, clamp(0.45 + (n_med - 0.5) * 0.55 + (n_detail - 0.5) * 0.25, 0.0, 1.0));
	vec3 pbr_tinted = pbr_col * mix(stone_dark.rgb, stone_light.rgb, 0.72) * 2.35;
	vec3 col = mix(fallback_stone, pbr_tinted, pbr_blend);

	// Macro dampness, soot & outer moss
	float dist_from_center = length(wp - arena_center);
	float damp = smoothstep(0.55, 0.85, n_macro) * 0.24;
	col *= (1.0 - damp);

	float outer_moss = smoothstep(9.0, 22.0, dist_from_center) * smoothstep(0.42, 0.74, n_med);
	float crack_moss = smoothstep(0.68, 0.88, n_detail) * smoothstep(0.45, 0.75, n_macro) * 0.40;
	float moss_mask = clamp(outer_moss * 0.50 + crack_moss, 0.0, 0.72);
	col = mix(col, moss_color.rgb, moss_mask);

	// Subtle carved segmented rune inlays (replaces 1px unbroken neon ring)
	float ring_d = abs(dist_from_center - ring_radius);
	float ring_groove = 1.0 - smoothstep(0.08, 0.24, ring_d);
	float angle = atan(wp.y - arena_center.y, wp.x - arena_center.x);
	float rune_segments = smoothstep(0.35, 0.65, sin(angle * 24.0));
	float ring_core = (1.0 - smoothstep(0.015, 0.065, ring_d)) * rune_segments * (0.45 + 0.25 * sin(TIME * 1.4 + angle * 6.0));
	col = mix(col, mortar_color.rgb * 0.78, ring_groove * 0.55);

	vec3 wn = normalize(vec3(-(pbr_nxz.x * pbr_blend * 1.35 + (n_detail - 0.5) * 0.25) * 0.26, 1.0, -(pbr_nxz.y * pbr_blend * 1.35 + (n_med - 0.5) * 0.25) * 0.26));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	ALBEDO = col;
	ROUGHNESS = clamp(mix(mix(0.68, 0.90, n_detail * 0.4), pbr_r, pbr_blend * 0.85) - damp * 0.45, 0.24, 0.95);
	METALLIC = 0.04;
	SPECULAR = 0.46 + damp * 0.25;
	EMISSION = rune_color.rgb * ring_core * 0.28;
}
