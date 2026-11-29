#version 450 core

// Shader de vertices del mapa de sombras: coloca cada vertice como lo ve la luz. Solo hace falta la profundidad, y las
// coordenadas de textura para el recorte.

layout(location = 0) in vec3 a_Position; // atributo 0: posicion
layout(location = 3) in vec2 a_TexCoord; // atributo 3: coordenadas de textura

uniform mat4 u_Model;                // objeto -> mundo
uniform mat4 u_LightViewProjection;  // mundo -> mapa de sombras

out vec2 v_TexCoord;

void main()
{
    v_TexCoord = a_TexCoord;
    gl_Position = u_LightViewProjection * u_Model * vec4(a_Position, 1.0);
}
