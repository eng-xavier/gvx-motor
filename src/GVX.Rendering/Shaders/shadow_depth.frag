#version 450 core

// Shader de fragmentos del mapa de sombras: no escribe color, solo la profundidad (lo hace la GPU sola). Lo recortado
// de un material con recorte tampoco tapa la luz, igual que no se dibuja.

in vec2 v_TexCoord;

uniform sampler2D u_Texture;   // textura del material (la blanca si no tiene)
uniform float u_AlphaCutoff;   // recorte, como en lit_color; negativo, opaco

void main()
{
    if (u_AlphaCutoff >= 0.0 && texture(u_Texture, v_TexCoord).a < u_AlphaCutoff)
    {
        discard;
    }
}
