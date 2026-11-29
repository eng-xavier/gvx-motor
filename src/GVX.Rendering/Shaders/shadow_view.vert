#version 450 core

// Shader de vertices de la vista del mapa de sombras: un triangulo que cubre toda la imagen, sin malla. Cada vertice sale de
// su numero (0, 1 o 2): las esquinas (-1, -1), (3, -1) y (-1, 3) dejan dentro el cuadrado de -1 a 1.

out vec2 v_TexCoord;

void main()
{
    vec2 corner = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
    v_TexCoord = corner;
    gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
}
