#version 450 core

// Shader de fragmentos de la vista del mapa de sombras: la profundidad de cada punto, en gris. 0 (negro) es lo mas cerca
// de la luz y 1 (blanco), lo mas lejos o donde no hay nada. El mapa se lee sin comparar: se quiere el valor guardado.

in vec2 v_TexCoord;

uniform sampler2D u_ShadowMap;

out vec4 o_Color;

void main()
{
    float depth = texture(u_ShadowMap, v_TexCoord).r;
    o_Color = vec4(vec3(depth), 1.0);
}
