shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;

// Genki Dama Battle Shader - Spatial (Unificado)
// Aplica-se a Core, Glow e Aura via parâmetros uniform

uniform vec4 core_color : source_color = vec4(0.957, 0.992, 1.0, 1.0);
uniform vec4 mid_color  : source_color = vec4(0.447, 0.902, 1.0, 1.0);
uniform vec4 edge_color : source_color = vec4(0.078, 0.490, 1.0, 1.0);
uniform vec4 glow_color : source_color = vec4(0.33, 0.85, 1.0, 1.0);
uniform vec4 aura_color : source_color = vec4(1.0, 0.69, 0.125, 1.0);
uniform vec4 particle_color : source_color = vec4(0.6, 0.92, 1.0, 1.0);

uniform float energy = 0.0;           // 0.0 a 1.0 - energia acumulada
uniform float orb_reveal = 0.0;       // 0.0 a 1.0 - revelação do orbe
uniform float raise_glow = 0.0;       // 0.0 a 1.0 - progresso levantar braços
uniform float aura_fade = 1.0;        // 1.0 a 0.0 - fade out aura
uniform float time = 0.0;             // tempo global

uniform int layer_type = 0;           // 0=Core, 1=Glow, 2=Aura, 3=Particles

uniform float core_emit_min = 1.0;
uniform float core_emit_max = 6.0;
uniform float glow_scale_min = 1.0;
uniform float glow_scale_max = 1.8;
uniform float aura_scale_min = 1.0;
uniform float aura_scale_max = 1.6;
uniform float particles_ratio_min = 0.2;
uniform float particles_ratio_max = 1.0;

varying vec3 v_normal;
varying vec3 v_world_pos;
varying float v_dist_center;
varying vec2 v_uv;

void vertex() {
    v_normal = normalize(NORMAL);
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_dist_center = length(VERTEX);
    v_uv = UV;
}

void fragment() {
    // Energia visual combinada
    float visual_energy = max(energy, mix(raise_glow * 0.7, 1.0, orb_reveal)) * aura_fade;
    float reveal = orb_reveal;
    
    if (reveal < 0.001) {
        ALPHA = 0.0;
    }

    float dist = v_dist_center;
    float pulse = 1.0 + 0.15 * sin(time * 3.0);
    float slow_pulse = 1.0 + 0.1 * sin(time * 1.5);
    
    vec3 final_color = vec3(0.0);
    float final_alpha = 0.0;
    float emission_mult = 1.0;

    // ===== CORE (NÚCLEO) =====
    if (layer_type == 0) {
        // Gradiente radial: edge -> mid -> core
        vec3 color = mix(edge_color.rgb, mid_color.rgb, pow(1.0 - dist, 0.55));
        color = mix(color, core_color.rgb, pow(1.0 - dist, 3.2));
        
        // Emissão baseada na energia
        emission_mult = mix(core_emit_min, core_emit_max, visual_energy) * pulse;
        
        // Pulso interno
        float inner_pulse = 1.0 + 0.2 * sin(time * 6.0);
        emission_mult *= inner_pulse;
        
        final_color = color;
        final_alpha = reveal;
        
    // ===== GLOW (BRILHO EXTERNO) =====
    } else if (layer_type == 1) {
        // Glow suave - máscara esférica com falloff
        float glow_dist = smoothstep(1.0, 0.3, dist);
        
        // Cor: transição glow_color -> aura_color baseado na energia
        vec3 color = mix(glow_color.rgb, aura_color.rgb, visual_energy * 0.5);
        
        // Pulsação
        float glow_pulse = 1.0 + 0.3 * sin(time * 2.5) * visual_energy;
        float scale_mult = mix(glow_scale_min, glow_scale_max, visual_energy) * reveal * glow_pulse * slow_pulse;
        
        // Falloff esférico
        float falloff = 1.0 - smoothstep(0.5, 1.0, dist);
        
        final_color = color * falloff;
        final_alpha = reveal * falloff * 0.5;
        emission_mult = 1.0 + visual_energy * 2.0;
        
    // ===== AURA (CAMADA MAIS EXTERNA) =====
    } else if (layer_type == 2) {
        // Aura dourada - mais larga e sutil
        float aura_dist = smoothstep(1.0, 0.2, dist);
        
        vec3 color = aura_color.rgb;
        
        // Pulso mais lento
        float aura_pulse = 1.0 + 0.2 * sin(time * 1.8) * visual_energy;
        float scale_mult = mix(aura_scale_min, aura_scale_max, visual_energy) * reveal * aura_pulse * slow_pulse;
        
        // Falloff mais suave
        float falloff = 1.0 - smoothstep(0.3, 1.0, dist);
        falloff *= falloff; // quadrático para mais suavidade
        
        final_color = color * falloff;
        final_alpha = reveal * falloff * 0.5;
        emission_mult = 0.5 + visual_energy * 1.0;
        
    // ===== PARTICLES (pontos brilhantes) =====
    } else {
        // Para GPUParticles3D - cor base
        final_color = particle_color.rgb;
        final_alpha = reveal * mix(particles_ratio_min, particles_ratio_max, visual_energy);
        emission_mult = 5.0;
    }

    // Aplicar reveal global
    final_alpha *= reveal;
    emission_mult *= reveal;
    
    ALBEDO = final_color;
    ALPHA = clamp(final_alpha, 0.0, 1.0);
    EMISSION = final_color * emission_mult;
}

void light() {
    // Auto-iluminado - não recebe luzes
}