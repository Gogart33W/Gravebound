shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_albedo : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_rough : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float pbr_blend : hint_range(0.0, 1.0) = 0.0;
uniform float pbr_scale = 0.42;
uniform vec4 stone_dark : source_color = vec4(0.16, 0.18, 0.22, 1.0);
uniform vec4 stone_light : source_color = vec4(0.28, 0.31, 0.36, 1.0);
uniform vec4 mortar_color : source_color = vec4(0.065, 0.07, 0.085, 1.0);
uniform vec4 moss_color : source_color = vec4(0.09, 0.15, 0.08, 1.0);
uniform vec4 rune_color : source_color = vec4(0.90, 0.42, 0.15, 1.0);
uniform float tile_size = 1.8;
uniform vec2 arena_center = vec2(0.0, -4.0);
uniform float ring_radius = 6.2;

varying vec3 v_world_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = v_world_pos.xz / tile_size;
	float row = floor(p.y);
	p.x += 0.5 * mod(row, 2.0);
	vec2 tile_id = floor(p);
	vec2 tile_uv = fract(p);

	float h = hash21(tile_id);
	vec2 edge_dist = min(tile_uv, 1.0 - tile_uv);
	float min_edge = min(edge_dist.x, edge_dist.y);
	float mortar = 1.0 - smoothstep(0.018, 0.045, min_edge);

	float n_macro = texture(noise_tex, v_world_pos.xz * 0.08).r;
	float n_detail = texture(noise_tex, v_world_pos.xz * 0.42 + h * 0.37).r;
	float n_crack = abs((n_macro * 0.62 + n_detail * 0.38) - 0.5) * 2.0;
	float crack_mask = (1.0 - smoothstep(0.015, 0.045, n_crack)) * 0.55;

	vec3 base_stone = mix(stone_dark.rgb, stone_light.rgb, clamp(0.35 + 0.45 * h + 0.35 * (n_detail - 0.5), 0.0, 1.0));
	base_stone *= mix(0.86, 1.08, n_macro);

	// Dual-scale world-XZ PBR stone sampling
	vec2 wp = v_world_pos.xz;
	vec2 uv1 = wp * pbr_scale;
	vec2 uv2 = vec2(wp.x * 0.866 - wp.y * 0.5, wp.x * 0.5 + wp.y * 0.866) * (pbr_scale * 0.52) + vec2(0.37, 0.71);
	vec3 pbr_col = mix(texture(stone_albedo, uv1).rgb, texture(stone_albedo, uv2).rgb, clamp(n_macro * 0.55 + 0.15, 0.0, 0.7));
	vec2 pbr_n1 = texture(stone_normal, uv1).xy * 2.0 - 1.0;
	vec2 pbr_n2 = texture(stone_normal, uv2).xy * 2.0 - 1.0;
	vec2 pbr_nxz = mix(pbr_n1, pbr_n2, 0.45);
	float pbr_r = mix(texture(stone_rough, uv1).r, texture(stone_rough, uv2).r, 0.45);

	vec3 pbr_tinted = pbr_col * mix(stone_dark.rgb, stone_light.rgb, 0.65) * 2.15;
	base_stone = mix(base_stone, pbr_tinted, pbr_blend);

	float dist_from_center = length(v_world_pos.xz - arena_center);
	float outer_moss = smoothstep(9.0, 22.0, dist_from_center) * smoothstep(0.42, 0.72, n_macro);
	float crevice_moss = mortar * smoothstep(0.45, 0.75, n_macro) * 0.65;
	float moss_mask = clamp(outer_moss * 0.55 + crevice_moss, 0.0, 0.75);

	vec3 col = mix(base_stone, mortar_color.rgb, clamp(mortar * (1.0 - pbr_blend * 0.45) + crack_mask * (1.0 - mortar), 0.0, 1.0));
	col = mix(col, moss_color.rgb, moss_mask);

	float ring_d = abs(dist_from_center - ring_radius);
	float ring_groove = 1.0 - smoothstep(0.08, 0.22, ring_d);
	float ring_core = (1.0 - smoothstep(0.015, 0.055, ring_d)) * (0.55 + 0.45 * sin(TIME * 1.8 + atan(v_world_pos.z - arena_center.y, v_world_pos.x - arena_center.x) * 8.0));
	col = mix(col, mortar_color.rgb * 0.85, ring_groove * 0.65);

	// Prevent pitch-black crush so Hero, traps, and bosses always silhouette cleanly
	col = max(col, vec3(0.085, 0.090, 0.105));

	// Analytical tile bevel gradient + PBR normal perturbation
	float ux = clamp((edge_dist.x - 0.015) / 0.045, 0.0, 1.0);
	float uz = clamp((edge_dist.y - 0.015) / 0.045, 0.0, 1.0);
	float d_bx = (ux * (1.0 - ux) * 6.0 / (0.045 * tile_size)) * (tile_uv.x < 0.5 ? 1.0 : -1.0);
	float d_bz = (uz * (1.0 - uz) * 6.0 / (0.045 * tile_size)) * (tile_uv.y < 0.5 ? 1.0 : -1.0);
	float use_x = step(edge_dist.x, edge_dist.y);
	float grad_x = d_bx * use_x * (1.0 - pbr_blend * 0.5) + (n_detail - 0.5) * 0.35 + pbr_nxz.x * pbr_blend * 1.65;
	float grad_z = d_bz * (1.0 - use_x) * (1.0 - pbr_blend * 0.5) + (n_macro - 0.5) * 0.35 + pbr_nxz.y * pbr_blend * 1.65;
	vec3 wn = normalize(vec3(-grad_x * 0.24, 1.0, -grad_z * 0.24));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	ALBEDO = col;
	float base_rough = clamp(mix(0.65, 0.90, mortar + n_detail * 0.3) - smoothstep(0.62, 0.85, n_macro) * 0.20, 0.32, 0.94);
	ROUGHNESS = clamp(mix(base_rough, pbr_r, pbr_blend * 0.7), 0.28, 0.94);
	METALLIC = 0.04;
	SPECULAR = 0.48;
	EMISSION = rune_color.rgb * ring_core * 0.65;
}
