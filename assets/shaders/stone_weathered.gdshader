shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 stone_base : source_color = vec4(0.20, 0.20, 0.22, 1.0);
uniform vec4 stone_highlight : source_color = vec4(0.32, 0.31, 0.30, 1.0);
uniform vec4 moss_color : source_color = vec4(0.10, 0.16, 0.09, 1.0);
uniform float block_scale = 1.15;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 w = abs(v_world_nrm);
	w = pow(w, vec3(4.0));
	w /= max(w.x + w.y + w.z, 0.0001);

	float n_xy = texture(noise_tex, v_world_pos.xy * 0.45).r;
	float n_zy = texture(noise_tex, v_world_pos.zy * 0.45).r;
	float n_xz = texture(noise_tex, v_world_pos.xz * 0.45).r;
	float n = n_xy * w.z + n_zy * w.x + n_xz * w.y;

	float course_y = fract(v_world_pos.y * block_scale);
	float course_row = floor(v_world_pos.y * block_scale);
	float horiz_coord = (v_world_pos.x + v_world_pos.z) * 0.65 + 0.5 * mod(course_row, 2.0);
	float vert_u = fract(horiz_coord);
	float seam_h = 1.0 - smoothstep(0.02, 0.055, min(course_y, 1.0 - course_y));
	float seam_v = 1.0 - smoothstep(0.02, 0.055, min(vert_u, 1.0 - vert_u));
	float seam = clamp(max(seam_h * (1.0 - w.y), seam_v * (1.0 - w.y)), 0.0, 1.0);

	vec3 col = mix(stone_base.rgb, stone_highlight.rgb, clamp(n * 1.15 + w.y * 0.2, 0.0, 1.0));
	col = mix(col, stone_base.rgb * 0.35, seam * 0.85);

	float base_moss = (1.0 - smoothstep(0.15, 0.95, v_world_pos.y)) * smoothstep(0.38, 0.72, n);
	float top_moss = w.y * smoothstep(0.52, 0.78, n) * 0.65;
	col = mix(col, moss_color.rgb, clamp(base_moss + top_moss, 0.0, 0.8));

	ALBEDO = col;
	ROUGHNESS = clamp(0.70 + (1.0 - n) * 0.2 + seam * 0.15, 0.45, 0.96);
	METALLIC = 0.03;
}
