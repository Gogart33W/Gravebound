shader_type spatial;
render_mode cull_disabled;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D orm_tex : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform vec3 tint_color : source_color = vec3(0.74, 0.78, 0.84);
uniform float metallic_val : hint_range(0.0, 1.0) = 0.88;
uniform float roughness_scale : hint_range(0.1, 1.5) = 0.55;
uniform float lum_boost : hint_range(0.5, 2.5) = 1.65;
uniform float lum_bias : hint_range(-0.2, 0.4) = 0.18;

void fragment() {
    vec3 alb = texture(albedo_tex, UV).rgb;
    vec3 orm = texture(orm_tex, UV).rgb;
    float lum = dot(alb, vec3(0.299, 0.587, 0.114));
    float metal_lum = clamp(lum * lum_boost + lum_bias, 0.12, 1.0);
    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
    if (FRONT_FACING) {
        ALBEDO = tint_color * metal_lum;
        AO = orm.r;
        ROUGHNESS = clamp(orm.g * roughness_scale, 0.16, 0.85);
        METALLIC = mix(metallic_val * 0.85, 1.0, orm.b);
        NORMAL_MAP = texture(normal_tex, UV).rgb;
        EMISSION = mix(tint_color, vec3(0.75, 0.82, 0.95), 0.5) * fresnel * 0.22;
    } else {
        ALBEDO = tint_color * (metal_lum * 0.22);
        AO = orm.r * 0.5;
        ROUGHNESS = 0.90;
        METALLIC = 0.15;
    }
}
