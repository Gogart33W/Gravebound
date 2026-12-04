shader_type spatial;
render_mode unshaded, depth_draw_never, cull_back, blend_add;

uniform vec4 flash_color : source_color = vec4(1.0, 0.30, 0.14, 1.0);
uniform vec4 core_color : source_color = vec4(1.0, 0.96, 0.90, 1.0);
uniform float flash_amount : hint_range(0.0, 1.0) = 0.0;
uniform float rim_power : hint_range(0.5, 6.0) = 1.8;

void fragment() {
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), rim_power);
	vec3 col = mix(core_color.rgb, flash_color.rgb, fresnel);
	ALBEDO = col * (3.2 * flash_amount);
	ALPHA = clamp(flash_amount * (0.55 + 0.45 * fresnel), 0.0, 1.0);
}
