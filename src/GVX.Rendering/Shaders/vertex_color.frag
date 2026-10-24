#version 450 core

// Shader de fragmentos: la GPU lo ejecuta una vez por cada pixel que cubre el triangulo.
// v_Color llega ya mezclado segun la distancia del pixel a cada vertice.

in vec3 v_Color;

out vec4 o_Color; // color final del pixel (rojo, verde, azul, opacidad)

void main()
{
    o_Color = vec4(v_Color, 1.0);
}
