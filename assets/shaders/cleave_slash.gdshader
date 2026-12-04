shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 core_color : source_color = vec4(1.0, 0.92, 0.65, 1.0);
uniform vec4 trail_color : source_color = vec4(0.98, 0.34, 0.12, 1.0);
instance uniform float arc_angle_rad : hint_range(0.1, 6.283) = 2.618;
instance uniform float sweep_progress : hint_range(0.0, 1.0) = 0.45;
instance uniform float fade_alpha : hint_range(0.0, 1.0) = 1.0;

void fragment() {
	vec2 d = UV - vec2(0.5);
	float r = length(d) * 2.0;
	if (r < 0.28 || r > 1.0) {
		discard;
	}

	float ang = atan(d.x, d.y);
	float half_arc = arc_angle_rad * 0.5;
	if (abs(ang) > half_arc) {
		discard;
	}

	float ang_t = (ang + half_arc) / max(arc_angle_rad, 0.001);
	float head_pos = mix(-0.12, 1.15, sweep_progress);
	float behind = head_pos - ang_t;
	if (behind < -0.06) {
		discard;
	}

	float trail_mask = smoothstep(-0.06, 0.04, behind) * (1.0 - smoothstep(0.18, 0.95, behind));
	float arc_taper = sin(clamp(ang_t, 0.0, 1.0) * 3.14159265);
	float radial_band = smoothstep(0.28, 0.56, r) * (1.0 - smoothstep(0.84, 1.0, r));
	float outer_edge = smoothstep(0.70, 0.91, r) * (1.0 - smoothstep(0.92, 1.0, r));

	float n = texture(noise_tex, vec2(ang_t * 2.5 - sweep_progress * 0.8, r * 2.5)).r;
	float intensity = (radial_band * (0.55 + 0.80 * n) + outer_edge * 1.6) * trail_mask * pow(arc_taper, 0.45);

	vec3 col = mix(trail_color.rgb, core_color.rgb, clamp(outer_edge * 1.4 + (1.0 - smoothstep(0.0, 0.22, behind)), 0.0, 1.0));
	ALBEDO = col * (3.4 * intensity);
	ALPHA = clamp(intensity * 1.45 * fade_alpha, 0.0, 1.0);
}
