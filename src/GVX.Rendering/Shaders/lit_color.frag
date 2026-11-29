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
uniform sampler2DShadow u_ShadowMap;      // mapa de sombras: la profundidad de lo mas cercano, vista desde la luz
uniform mat4 u_LightViewProjection;       // mundo -> mapa de sombras
uniform int u_ShadowLight;                // que luz da sombra (su numero en las listas de arriba), o -1 si ninguna
uniform float u_ShadowTexel;              // 1 / lado del mapa de sombras
uniform float u_ShadowNormalOffset;       // cuanto se adelanta el punto segun su normal antes de mirar el mapa (en el mundo)
uniform float u_ShadowBias;               // margen de profundidad: sin el, una superficie se taparia a si misma
uniform int u_Shading;                    // modo de vista: 0 con luz, 1 sin luz, 2 normales, 3 un solo color (u_FlatColor)
uniform vec3 u_FlatColor;                 // el color del modo 3: las aristas del alambre

out vec4 o_Color;

// Cuanto llega de la luz con sombra a este punto: 1, nada en medio; 0, a la sombra. Nueve lecturas del mapa alrededor
// del punto (y cada una ya mezcla cuatro pixeles) suavizan el borde de la sombra. Lo que cae fuera del mapa esta al sol.
float ShadowVisibility(vec3 n)
{
    vec4 position = u_LightViewProjection * vec4(v_WorldPosition + n * u_ShadowNormalOffset, 1.0);
    vec3 p = position.xyz / position.w;
    if (p.z > 1.0)
    {
        return 1.0;
    }

    vec2 uv = p.xy * 0.5 + 0.5;
    float sum = 0.0;
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            sum += texture(u_ShadowMap, vec3(uv + vec2(x, y) * u_ShadowTexel, p.z - u_ShadowBias));
        }
    }

    return sum / 9.0;
}

void main()
{
    // El alfa de la textura solo sirve para recortar: los objetos son opacos. (Dibujar transparencias exige ordenar los
    // objetos de lejos a cerca; queda para mas adelante.)
    vec4 texel = texture(u_Texture, v_TexCoord);
    if (u_AlphaCutoff >= 0.0 && texel.a < u_AlphaCutoff)
    {
        discard;
    }

    // Los modos de vista que no iluminan: lo recortado tampoco se dibuja en ellos.
    if (u_Shading == 3)
    {
        o_Color = vec4(u_FlatColor, 1.0);
        return;
    }

    vec3 baseColor = v_Color * u_MaterialColor * texel.rgb;
    if (u_Shading == 1)
    {
        o_Color = vec4(clamp(baseColor, 0.0, 1.0), 1.0);
        return;
    }

    // La normal interpolada entre vertices ya no mide 1: hay que normalizarla en cada pixel.
    vec3 n = normalize(v_Normal);

    // Por detras, la normal apunta hacia el otro lado: se le da la vuelta para que esa cara reciba la luz que le llega.
    if (u_DoubleSided != 0 && !gl_FrontFacing)
    {
        n = -n;
    }

    if (u_Shading == 2)
    {
        o_Color = vec4(n * 0.5 + 0.5, 1.0);
        return;
    }

    vec3 toCamera = normalize(u_CameraPosition - v_WorldPosition);
    vec3 color = u_Ambient * baseColor;
    float shadow = u_ShadowLight >= 0 ? ShadowVisibility(n) : 1.0;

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

        // La sombra quita la luz difusa y el reflejo de su luz, nunca el ambiente.
        float reaches = i == u_ShadowLight ? shadow : 1.0;
        color += u_LightRadiance[i] * attenuation * reaches * (baseColor * diffuse + vec3(specular));
    }

    color += u_Emission * texture(u_EmissionTexture, v_TexCoord).rgb;
    o_Color = vec4(clamp(color, 0.0, 1.0), 1.0);
}
