#version 450 core

// Shader de vertices: la GPU lo ejecuta una vez por cada vertice.
// Recibe los atributos que describe el VAO y decide donde cae el vertice en pantalla.
// (Los shaders se escriben solo con caracteres ASCII: algunos drivers rechazan las tildes.)

layout(location = 0) in vec3 a_Position; // atributo 0: posicion
layout(location = 1) in vec3 a_Color;    // atributo 1: color

out vec3 v_Color; // se interpola entre los vertices y llega al shader de fragmentos

void main()
{
    v_Color = a_Color;

    // En la Fase 3A la posicion ya esta en coordenadas normalizadas (-1 a 1).
    // En la 3B se multiplicara aqui por las matrices de modelo, vista y proyeccion.
    gl_Position = vec4(a_Position, 1.0);
}
