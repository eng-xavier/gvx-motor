#version 450 core

// Shader de vertices: la GPU lo ejecuta una vez por cada vertice.
// Recibe los atributos que describe el VAO y decide donde cae el vertice en pantalla.
// (Los shaders se escriben solo con caracteres ASCII: algunos drivers rechazan las tildes.)

layout(location = 0) in vec3 a_Position; // atributo 0: posicion
layout(location = 1) in vec3 a_Color;    // atributo 1: color

// Matrices que envia el Renderer en cada dibujo.
uniform mat4 u_Model;      // objeto -> mundo (posicion, rotacion y escala del objeto)
uniform mat4 u_View;       // mundo -> camara (el mundo visto desde la camara)
uniform mat4 u_Projection; // camara -> recorte (perspectiva; profundidad de 0 a 1)

out vec3 v_Color; // se interpola entre los vertices y llega al shader de fragmentos

void main()
{
    v_Color = a_Color;

    // GLSL multiplica de derecha a izquierda: primero modelo, luego vista y por ultimo proyeccion.
    gl_Position = u_Projection * u_View * u_Model * vec4(a_Position, 1.0);
}
