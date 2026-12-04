shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 stone_dark : source_color = vec4(0.11, 0.12, 0.14, 1.0);
uniform vec4 stone_light : source_color = vec4(0.21, 0.22, 0.25, 1.0);
uniform vec4 mortar_color : source_color = vec4(0.045, 0.05, 0.06, 1.0);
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

	// Only 2 noise_tex fetches per fragment (macro + detail); derive cracks and normals analytically.
	float n_macro = texture(noise_tex, v_world_pos.xz * 0.08).r;
	float n_detail = texture(noise_tex, v_world_pos.xz * 0.42 + h * 0.37).r;
	float n_crack = abs((n_macro * 0.62 + n_detail * 0.38) - 0.5) * 2.0;
	float crack_mask = (1.0 - smoothstep(0.015, 0.045, n_crack)) * 0.65;

	vec3 base_stone = mix(stone_dark.rgb, stone_light.rgb, clamp(0.35 + 0.45 * h + 0.35 * (n_detail - 0.5), 0.0, 1.0));
	base_stone *= mix(0.82, 1.08, n_macro);

	float dist_from_center = length(v_world_pos.xz - arena_center);
	float outer_moss = smoothstep(9.0, 22.0, dist_from_center) * smoothstep(0.42, 0.72, n_macro);
	float crevice_moss = mortar * smoothstep(0.45, 0.75, n_macro) * 0.7;
	float moss_mask = clamp(outer_moss * 0.65 + crevice_moss, 0.0, 0.85);

	vec3 col = mix(base_stone, mortar_color.rgb, clamp(mortar + crack_mask * (1.0 - mortar), 0.0, 1.0));
	col = mix(col, moss_color.rgb, moss_mask);

	float ring_d = abs(dist_from_center - ring_radius);
	float ring_groove = 1.0 - smoothstep(0.08, 0.22, ring_d);
	float ring_core = (1.0 - smoothstep(0.015, 0.055, ring_d)) * (0.55 + 0.45 * sin(TIME * 1.8 + atan(v_world_pos.z - arena_center.y, v_world_pos.x - arena_center.x) * 8.0));
	col = mix(col, mortar_color.rgb * 0.8, ring_groove * 0.75);

	// Analytical tile bevel gradient + reused noise grain transformed into View Space
	float ux = clamp((edge_dist.x - 0.015) / 0.045, 0.0, 1.0);
	float uz = clamp((edge_dist.y - 0.015) / 0.045, 0.0, 1.0);
	float d_bx = (ux * (1.0 - ux) * 6.0 / (0.045 * tile_size)) * (tile_uv.x < 0.5 ? 1.0 : -1.0);
	float d_bz = (uz * (1.0 - uz) * 6.0 / (0.045 * tile_size)) * (tile_uv.y < 0.5 ? 1.0 : -1.0);
	float use_x = step(edge_dist.x, edge_dist.y);
	float grad_x = d_bx * use_x + (n_detail - 0.5) * 0.45;
	float grad_z = d_bz * (1.0 - use_x) + (n_macro - 0.5) * 0.45;
	vec3 wn = normalize(vec3(-grad_x * 0.18, 1.0, -grad_z * 0.18));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	ALBEDO = col;
	ROUGHNESS = clamp(mix(0.68, 0.94, mortar + n_detail * 0.3) - smoothstep(0.62, 0.85, n_macro) * 0.22, 0.32, 0.96);
	METALLIC = 0.04;
	SPECULAR = 0.45;
	EMISSION = rune_color.rgb * ring_core * 0.65;
}
