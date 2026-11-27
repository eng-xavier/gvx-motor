#version 450 core

// Shader de vertices de los objetos iluminados. Ademas de colocar el vertice en pantalla, pasa al shader de
// fragmentos lo que necesita la luz: la posicion en el mundo y la normal.
// (Los shaders se escriben solo con caracteres ASCII: algunos drivers rechazan las tildes.)

layout(location = 0) in vec3 a_Position; // atributo 0: posicion
layout(location = 1) in vec3 a_Color;    // atributo 1: color
layout(location = 2) in vec3 a_Normal;   // atributo 2: normal
layout(location = 3) in vec2 a_TexCoord; // atributo 3: coordenadas de textura (0, 0 = arriba a la izquierda de la imagen)

uniform mat4 u_Model;        // objeto -> mundo
uniform mat4 u_View;         // mundo -> camara
uniform mat4 u_Projection;   // camara -> recorte
uniform mat3 u_NormalMatrix; // normales del objeto -> mundo (traspuesta de la inversa del modelo)

out vec3 v_Color;
out vec3 v_Normal;
out vec3 v_WorldPosition;
out vec2 v_TexCoord;

void main()
{
    vec4 world = u_Model * vec4(a_Position, 1.0);
    v_WorldPosition = world.xyz;
    v_Normal = u_NormalMatrix * a_Normal;
    v_Color = a_Color;
    v_TexCoord = a_TexCoord;
    gl_Position = u_Projection * u_View * world;
}
