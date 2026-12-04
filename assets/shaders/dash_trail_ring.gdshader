shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

uniform vec4 ring_color : source_color = vec4(0.48, 0.82, 1.0, 1.0);
uniform vec4 ember_color : source_color = vec4(1.0, 0.56, 0.22, 1.0);
instance uniform float progress : hint_range(0.0, 1.0) = 0.2;
instance uniform float fade_alpha : hint_range(0.0, 1.0) = 1.0;

void fragment() {
	vec2 d = UV - vec2(0.5);
	float r = length(d) * 2.0;
	float radius = mix(0.28, 0.92, progress);
	float band = 1.0 - smoothstep(0.0, 0.24, abs(r - radius));
	float inner_glow = (1.0 - smoothstep(0.0, radius, r)) * 0.30 * (1.0 - progress * 0.7);
	float ang = atan(d.x, d.y);
	float streak = 0.75 + 0.25 * sin(ang * 10.0 + progress * 12.0);
	vec3 col = mix(ember_color.rgb, ring_color.rgb, clamp(band, 0.0, 1.0));
	float alpha = (band * streak + inner_glow) * fade_alpha * (1.0 - progress * 0.75);
	ALBEDO = col * 3.0;
	ALPHA = clamp(alpha * 1.35, 0.0, 1.0);
}
