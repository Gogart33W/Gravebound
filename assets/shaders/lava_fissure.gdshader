shader_type spatial;
render_mode specular_schlick_ggx;

uniform sampler2D noise_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_albedo : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_rough : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;

uniform float pbr_scale = 0.14;
uniform float fissure_scale = 0.045;
uniform float flow_speed = 0.035;
uniform float emission_strength = 2.6;
uniform vec4 basalt_dark : source_color = vec4(0.024, 0.024, 0.028, 1.0);
uniform vec4 basalt_light : source_color = vec4(0.068, 0.066, 0.072, 1.0);
uniform vec4 lava_cool : source_color = vec4(0.75, 0.12, 0.02, 1.0);
uniform vec4 lava_hot : source_color = vec4(1.0, 0.56, 0.10, 1.0);

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 wp = v_world_pos.xz;
	vec2 uv = wp * pbr_scale;

	vec3 rock_col = texture(rock_albedo, uv).rgb;
	vec2 rock_nxz = texture(rock_normal, uv).xy * 2.0 - 1.0;
	float rock_r = texture(rock_rough, uv).r;

	// Domain-warped branching ridge cracks (|n - 0.5| -> sharp glowing magma veins)
	vec2 warp = vec2(
		texture(noise_tex, wp * fissure_scale * 0.65 + vec2(TIME * flow_speed * 0.15, 0.0)).r,
		texture(noise_tex, wp * fissure_scale * 0.65 + vec2(0.37, -TIME * flow_speed * 0.12)).r
	) * 3.6;

	float f1 = abs(texture(noise_tex, wp * fissure_scale + warp * 0.08 + vec2(TIME * flow_speed * 0.08, 0.0)).r - 0.5) * 2.0;
	float f2 = abs(texture(noise_tex, wp * fissure_scale * 2.35 - warp * 0.06 + vec2(0.0, TIME * flow_speed * 0.11)).r - 0.5) * 2.0;
	float f_macro = texture(noise_tex, wp * 0.018).r;

	float main_vein = 1.0 - smoothstep(0.02, 0.14, f1);
	float branch_vein = (1.0 - smoothstep(0.015, 0.10, f2)) * smoothstep(0.35, 0.75, f_macro);
	float magma_mask = clamp(main_vein + branch_vein * 0.85, 0.0, 1.0);

	// Hot core pulse inside main cracks
	float pulse = 0.78 + 0.22 * sin(TIME * 1.6 + f_macro * 10.0 + wp.x * 0.12);
	float core = clamp((1.0 - smoothstep(0.0, 0.055, min(f1, f2 * 1.15))) * pulse, 0.0, 1.0);
	float halo = clamp(1.0 - smoothstep(0.04, 0.28, min(f1, f2)), 0.0, 1.0);

	vec3 crust = mix(basalt_dark.rgb, basalt_light.rgb, clamp(rock_col.r * 0.9 + f_macro * 0.3, 0.0, 1.0));
	crust += vec3(0.16, 0.04, 0.01) * halo * 0.45;
	crust *= (1.0 - magma_mask * 0.85);

	vec3 magma_em = mix(lava_cool.rgb, lava_hot.rgb, core) * (magma_mask * emission_strength + halo * 0.22);

	vec3 wn = normalize(vec3(-rock_nxz.x * 0.35, 1.0, -rock_nxz.y * 0.35));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	ALBEDO = crust;
	ROUGHNESS = mix(clamp(0.72 + rock_r * 0.22, 0.5, 0.95), 0.35, magma_mask);
	METALLIC = 0.04;
	SPECULAR = 0.35;
	EMISSION = magma_em;
}
