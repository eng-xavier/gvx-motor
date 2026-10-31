#version 450 core

// El color del vertice se multiplica por la textura: los rellenos usan un texel blanco y el texto, las letras.

in vec2 v_TexCoord;
in vec4 v_Color;

uniform sampler2D u_Texture;

out vec4 o_Color;

void main()
{
    o_Color = v_Color * texture(u_Texture, v_TexCoord);
}
