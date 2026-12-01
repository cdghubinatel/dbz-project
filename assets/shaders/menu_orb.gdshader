shader_type canvas_item;
render_mode blend_mix, blend_premultiplied_alpha;

// Genki Dama Menu Orb Shader (minimal diagnostic)
// Substitui MenuOrb._Draw() - roda inteiramente na GPU

uniform vec4 core_color = vec4(0.957, 0.992, 1.0, 1.0);
uniform vec4 mid_color = vec4(0.447, 0.902, 1.0, 1.0);
uniform vec4 edge_color = vec4(0.078, 0.490, 1.0, 1.0);
uniform vec4 aura_color = vec4(1.0, 0.690, 0.125, 1.0);
uniform vec4 arc_color = vec4(0.608, 0.918, 1.0, 1.0);

uniform bool reduce_motion = false;

void fragment() {
    // UV está em [0,1] relativo aos limites do controle
    vec2 center = vec2(0.5);
    float radius = 0.245; // 24.5% do tamanho do controle

    vec2 uv = (UV - center) / radius;
    float dist = length(uv);
    float time = TIME;

    // Pulso simples
    float pulse = 0.5 + 0.5 * sin(time * 2.0);

    // Núcleo brilhante
    float core = 1.0 - smoothstep(0.0, 1.0, dist);
    core = pow(core, 3.0) * pulse;

    // Aura externa
    float aura = 1.0 - smoothstep(1.0, 3.0, dist);
    aura = pow(aura, 2.0) * 0.5;

    // Cor final
    vec3 color = mix(edge_color.rgb, mid_color.rgb, pow(1.0 - dist, 0.5));
    color = mix(color, core_color.rgb, core);
    color += aura_color.rgb * aura;

    float alpha = core + aura * 0.5;
    alpha = clamp(alpha, 0.0, 1.0);

    COLOR = vec4(color, alpha);
}
