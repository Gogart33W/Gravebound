shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(0.18, 0.16, 0.20, 1.0);
uniform vec4 edge_color : source_color = vec4(1.0, 0.30, 0.08, 1.0);
instance uniform float dissolve_amount : hint_range(0.0, 1.0) = 0.0;
uniform float edge_width : hint_range(0.01, 0.25) = 0.10;
uniform float edge_emission : hint_range(1.0, 8.0) = 4.5;

void fragment() {
	float n = texture(noise_tex, UV * 2.0).r;
	if (n < dissolve_amount) {
		discard;
	}
	float edge = 1.0 - smoothstep(dissolve_amount, dissolve_amount + edge_width, n);
	ALBEDO = albedo_color.rgb;
	ROUGHNESS = 0.78;
	EMISSION = edge_color.rgb * edge * edge_emission;
}
