#version 450 core

// Shader de fragmentos de los objetos iluminados: Blinn-Phong por pixel.
// Color = ambiente + por cada luz (difusa + reflejo). Lighting.Shade, en C#, hace el mismo calculo para las pruebas.

const int MAX_LIGHTS = 4;

in vec3 v_Color;
in vec3 v_Normal;
in vec3 v_WorldPosition;
in vec2 v_TexCoord;

uniform sampler2D u_Texture;       // textura del material; sin textura, un pixel blanco (no cambia el color)
uniform sampler2D u_EmissionTexture; // imagen de la luz propia; sin ella, un pixel blanco
uniform vec3 u_Emission;           // luz propia del material: se suma al final, haya luz o no
uniform float u_AlphaCutoff;       // recorte: lo que tenga menos opacidad no se dibuja; negativo, opaco
uniform int u_DoubleSided;         // 1: se ven las dos caras, y la de atras se ilumina como tal
uniform vec3 u_MaterialColor;      // color del material; se multiplica por el del vertice y el de la textura
uniform float u_SpecularStrength;  // intensidad del reflejo
uniform float u_SpecularExponent;  // tamano del reflejo: cuanto mayor, mas pequeno
uniform vec3 u_Ambient;            // luz ambiente de la escena
uniform vec3 u_CameraPosition;     // desde donde se mira, en el mundo
uniform int u_LightCount;
uniform vec4 u_LightVectors[MAX_LIGHTS];  // w = 0: direccional, xyz = hacia donde viaja; w = 1: puntual, xyz = posicion
uniform vec3 u_LightRadiance[MAX_LIGHTS]; // color por intensidad
uniform float u_LightRanges[MAX_LIGHTS];  // alcance de las puntuales

out vec4 o_Color;

void main()
{
    // El alfa de la textura solo sirve para recortar: los objetos son opacos. (Dibujar transparencias exige ordenar los
    // objetos de lejos a cerca; queda para mas adelante.)
    vec4 texel = texture(u_Texture, v_TexCoord);
    if (u_AlphaCutoff >= 0.0 && texel.a < u_AlphaCutoff)
    {
        discard;
    }

    vec3 baseColor = v_Color * u_MaterialColor * texel.rgb;

    // La normal interpolada entre vertices ya no mide 1: hay que normalizarla en cada pixel.
    vec3 n = normalize(v_Normal);

    // Por detras, la normal apunta hacia el otro lado: se le da la vuelta para que esa cara reciba la luz que le llega.
    if (u_DoubleSided != 0 && !gl_FrontFacing)
    {
        n = -n;
    }
    vec3 toCamera = normalize(u_CameraPosition - v_WorldPosition);
    vec3 color = u_Ambient * baseColor;

    for (int i = 0; i < u_LightCount && i < MAX_LIGHTS; i++)
    {
        vec3 toLight;
        float attenuation = 1.0;
        if (u_LightVectors[i].w == 0.0)
        {
            toLight = -u_LightVectors[i].xyz;
        }
        else
        {
            vec3 offset = u_LightVectors[i].xyz - v_WorldPosition;
            float dist = length(offset);
            toLight = dist > 1e-4 ? offset / dist : n;

            // De 1 en la luz a 0 en su alcance, sin cortes.
            float ratio = dist / u_LightRanges[i];
            float window = clamp(1.0 - ratio * ratio, 0.0, 1.0);
            attenuation = window * window;
        }

        float diffuse = max(dot(n, toLight), 0.0);
        float specular = 0.0;
        if (diffuse > 0.0)
        {
            vec3 halfway = toLight + toCamera;
            halfway = dot(halfway, halfway) > 1e-12 ? normalize(halfway) : n;
            specular = u_SpecularStrength * pow(max(dot(n, halfway), 0.0), u_SpecularExponent);
        }

        color += u_LightRadiance[i] * attenuation * (baseColor * diffuse + vec3(specular));
    }

    color += u_Emission * texture(u_EmissionTexture, v_TexCoord).rgb;
    o_Color = vec4(clamp(color, 0.0, 1.0), 1.0);
}
