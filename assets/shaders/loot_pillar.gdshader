shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

instance uniform vec4 pillar_color : source_color = vec4(1.0, 0.78, 0.25, 1.0);
instance uniform float intensity : hint_range(0.0, 5.0) = 1.4;

varying vec3 v_local_pos;

void vertex() {
	v_local_pos = VERTEX;
}

void fragment() {
	float h = clamp((v_local_pos.y + 1.2) / 2.4, 0.0, 1.0);
	float vertical_fade = pow(1.0 - h, 1.85) * smoothstep(0.0, 0.09, h);
	float view_dot = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float edge_soft = pow(clamp(view_dot, 0.0, 1.0), 1.45);
	float shimmer = 0.86 + 0.14 * sin(TIME * 3.2 - h * 9.0);
	float core_boost = 1.0 + (1.0 - h) * 0.6;

	vec3 col = pillar_color.rgb * intensity * vertical_fade * edge_soft * shimmer * core_boost;
	ALBEDO = col;
	ALPHA = clamp(pillar_color.a * vertical_fade * edge_soft * intensity, 0.0, 1.0);
}
