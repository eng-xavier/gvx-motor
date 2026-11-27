using System.Numerics;

namespace GVX.Engine.Geometry;

/// <summary>Generadores de mallas básicas.</summary>
public static class Primitives
{
    /// <summary>
    /// Color de los vértices del cubo, el plano y la esfera: blanco. El color de un objeto lo ponen su material y su
    /// textura, que multiplican a este: con blanco, se ven tal cual.
    /// </summary>
    public static Vector3 ShapeColor { get; } = Vector3.One;

    /// <summary>
    /// Color del resaltado del objeto seleccionado: naranja. Se distingue de las formas blancas, del fondo, de la
    /// cuadrícula y de los colores de los ejes.
    /// </summary>
    public static Vector3 SelectionColor { get; } = new(1f, 0.55f, 0.1f);

    /// <summary>Color de las líneas normales de la cuadrícula: gris.</summary>
    public static Vector3 GridLineColor { get; } = new(0.36f, 0.38f, 0.44f);

    /// <summary>Color del eje X en la cuadrícula: rojo.</summary>
    public static Vector3 GridAxisXColor { get; } = new(0.90f, 0.20f, 0.20f);

    /// <summary>Color del eje Y: verde. La cuadrícula no lo dibuja (está en el suelo); lo usa el manipulador.</summary>
    public static Vector3 AxisYColor { get; } = new(0.18f, 0.80f, 0.44f);

    /// <summary>Color del eje Z en la cuadrícula: azul.</summary>
    public static Vector3 GridAxisZColor { get; } = new(0.20f, 0.45f, 0.95f);

    // Cada cara se describe con su dirección hacia fuera (normal) y dos ejes U y V sobre la cara,
    // elegidos de forma que U x V = normal. Así los vértices recorren la cara en sentido antihorario
    // vistos desde fuera, que es lo que OpenGL considera la cara delantera. U y V son también los ejes de la
    // textura: U hacia la derecha de la imagen y V hacia arriba. En las caras laterales V es +Y, así que la imagen
    // queda de pie; en la de arriba, su parte alta apunta a -Z.
    private static readonly (Vector3 Normal, Vector3 U, Vector3 V)[] CubeFaces =
    [
        (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY),
        (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
        (Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ),
        (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
        (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
        (-Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY),
    ];

    /// <summary>
    /// Triángulo con un vértice rojo, uno verde y uno azul. Las posiciones están en coordenadas
    /// normalizadas de OpenGL (de -1 a 1 en cada eje): con matrices identidad se ve como en la Fase 3A.
    /// Los vértices van en sentido antihorario, que OpenGL considera la cara delantera.
    /// </summary>
    public static MeshData CreateTriangle()
    {
        Vertex[] vertices =
        [
            new(new Vector3(-0.6f, -0.5f, 0f), new Vector3(1f, 0f, 0f)), // abajo a la izquierda: rojo
            new(new Vector3(0.6f, -0.5f, 0f), new Vector3(0f, 1f, 0f)),  // abajo a la derecha: verde
            new(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0f, 1f)),     // arriba: azul
        ];

        uint[] indices = [0, 1, 2];

        return new MeshData(vertices, indices);
    }

    /// <summary>
    /// Cubo blanco centrado en el origen con 24 vértices (4 por cara) y 36 índices (2 triángulos por cara).
    /// Las caras no comparten vértices porque cada una tiene su propia normal y sus propias coordenadas de textura: en
    /// cada cara cabe la imagen entera.
    /// </summary>
    /// <param name="size">Longitud de cada arista.</param>
    public static MeshData CreateCube(float size = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        float half = size / 2f;
        var vertices = new Vertex[CubeFaces.Length * 4];
        var indices = new uint[CubeFaces.Length * 6];

        for (int face = 0; face < CubeFaces.Length; face++)
        {
            (Vector3 normal, Vector3 u, Vector3 v) = CubeFaces[face];
            Vector3 center = normal * half;
            int first = face * 4;

            // Esquinas en sentido antihorario: abajo-izquierda, abajo-derecha, arriba-derecha, arriba-izquierda.
            // Los cuatro vértices de una cara comparten su normal: la cara es plana y la luz la ilumina por igual.
            // En la textura, (0, 0) es arriba a la izquierda: por eso las esquinas de abajo llevan un 1 en la segunda.
            vertices[first + 0] = new Vertex(center + ((-u - v) * half), ShapeColor, normal, new Vector2(0f, 1f));
            vertices[first + 1] = new Vertex(center + ((u - v) * half), ShapeColor, normal, new Vector2(1f, 1f));
            vertices[first + 2] = new Vertex(center + ((u + v) * half), ShapeColor, normal, new Vector2(1f, 0f));
            vertices[first + 3] = new Vertex(center + ((-u + v) * half), ShapeColor, normal, new Vector2(0f, 0f));

            // Dos triángulos por cara: (0, 1, 2) y (0, 2, 3).
            int index = face * 6;
            indices[index + 0] = (uint)first;
            indices[index + 1] = (uint)(first + 1);
            indices[index + 2] = (uint)(first + 2);
            indices[index + 3] = (uint)first;
            indices[index + 4] = (uint)(first + 2);
            indices[index + 5] = (uint)(first + 3);
        }

        return new MeshData(vertices, indices);
    }

    /// <summary>Las 12 aristas de un cubo de arista 1 centrado en el origen, como líneas de un solo color.</summary>
    public static MeshData CreateWireCube(Vector3 color)
    {
        var vertices = new Vertex[8];
        for (int corner = 0; corner < vertices.Length; corner++)
        {
            // Cada bit del número de esquina elige un lado en un eje: 0 es -0,5 y 1 es +0,5.
            vertices[corner] = new Vertex(
                new Vector3((corner & 1) - 0.5f, ((corner >> 1) & 1) - 0.5f, ((corner >> 2) & 1) - 0.5f),
                color);
        }

        uint[] indices =
        [
            0, 1, 2, 3, 4, 5, 6, 7, // aristas a lo largo de X
            0, 2, 1, 3, 4, 6, 5, 7, // a lo largo de Y
            0, 4, 1, 5, 2, 6, 3, 7, // a lo largo de Z
        ];

        return new MeshData(vertices, indices, MeshTopology.Lines);
    }

    /// <summary>
    /// Plano horizontal (XZ, con Y = 0) centrado en el origen y blanco. Mira hacia +Y: por debajo no se ve, igual que
    /// las caras traseras de cualquier otra malla. La textura lo cubre entero, con su parte alta hacia -Z: vista desde
    /// +Z, que es de donde mira la cámara al empezar, la imagen queda derecha.
    /// </summary>
    /// <param name="size">Longitud de cada lado.</param>
    public static MeshData CreatePlane(float size = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        float half = size / 2f;
        Vertex[] vertices =
        [
            new(new Vector3(-half, 0f, half), ShapeColor, Vector3.UnitY, new Vector2(0f, 1f)),
            new(new Vector3(half, 0f, half), ShapeColor, Vector3.UnitY, new Vector2(1f, 1f)),
            new(new Vector3(half, 0f, -half), ShapeColor, Vector3.UnitY, new Vector2(1f, 0f)),
            new(new Vector3(-half, 0f, -half), ShapeColor, Vector3.UnitY, new Vector2(0f, 0f)),
        ];

        uint[] indices = [0, 1, 2, 0, 2, 3];

        return new MeshData(vertices, indices);
    }

    /// <summary>
    /// Esfera blanca centrada en el origen, hecha de anillos paralelos entre dos polos. La normal de cada vértice es su
    /// dirección desde el centro: en una esfera, la superficie mira siempre hacia fuera.
    /// <para>
    /// La textura la envuelve como un mapamundi: el ancho de la imagen da la vuelta entera y el alto va de polo a polo. El
    /// centro de la imagen mira a +Z y sus bordes izquierdo y derecho se juntan detrás, en -Z. Ahí hay una
    /// <b>costura</b>: una columna de vértices repetida, porque el mismo punto tiene que ser a la vez el final de la
    /// imagen (1) y su principio (0). Y en cada polo hay un vértice por división, cada uno con su punto de la imagen.
    /// </para>
    /// </summary>
    /// <param name="radius">Radio.</param>
    /// <param name="segments">Divisiones alrededor de la esfera; al menos 3.</param>
    /// <param name="rings">Divisiones de polo a polo; al menos 2.</param>
    public static MeshData CreateSphere(float radius = 0.5f, int segments = 32, int rings = 16)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(rings, 2);

        static Vertex CreateVertex(Vector3 direction, float radius, Vector2 texCoord) =>
            new(direction * radius, ShapeColor, direction, texCoord);

        // Primero los vértices del polo norte, después los anillos intermedios (con la columna repetida de la costura) y
        // al final los del polo sur.
        int columns = segments + 1;
        var vertices = new Vertex[(2 * segments) + ((rings - 1) * columns)];
        int firstRingVertex = segments;
        int firstSouthVertex = vertices.Length - segments;

        for (int segment = 0; segment < segments; segment++)
        {
            // Un polo es un solo punto, pero cada triángulo que llega a él necesita su propio punto de la imagen: el
            // del centro de su franja.
            float u = (segment + 0.5f) / segments;
            vertices[segment] = CreateVertex(Vector3.UnitY, radius, new Vector2(u, 0f));
            vertices[firstSouthVertex + segment] = CreateVertex(-Vector3.UnitY, radius, new Vector2(u, 1f));
        }

        for (int ring = 1; ring < rings; ring++)
        {
            float v = (float)ring / rings;
            float polar = MathF.PI * v;
            for (int column = 0; column < columns; column++)
            {
                // La vuelta empieza y acaba detrás (-Z): la mitad de la imagen cae delante (+Z).
                float u = (float)column / segments;
                float around = 2f * MathF.PI * (u - 0.5f);
                var direction = new Vector3(
                    MathF.Sin(polar) * MathF.Sin(around),
                    MathF.Cos(polar),
                    MathF.Sin(polar) * MathF.Cos(around));
                vertices[firstRingVertex + ((ring - 1) * columns) + column] = CreateVertex(direction, radius, new Vector2(u, v));
            }
        }

        uint RingVertex(int ring, int column) => (uint)(firstRingVertex + ((ring - 1) * columns) + column);

        // Vista desde fuera, la esfera avanza hacia la derecha al subir "segment": así los triángulos quedan en
        // sentido antihorario. Un casquete de un triángulo por segmento en cada polo y dos por segmento en el resto.
        var indices = new List<uint>(6 * segments * (rings - 1));
        for (int segment = 0; segment < segments; segment++)
        {
            indices.AddRange([(uint)segment, RingVertex(1, segment), RingVertex(1, segment + 1)]);

            for (int ring = 1; ring < rings - 1; ring++)
            {
                uint upperLeft = RingVertex(ring, segment);
                uint upperRight = RingVertex(ring, segment + 1);
                uint lowerLeft = RingVertex(ring + 1, segment);
                uint lowerRight = RingVertex(ring + 1, segment + 1);
                indices.AddRange([upperLeft, lowerLeft, lowerRight, upperLeft, lowerRight, upperRight]);
            }

            indices.AddRange([RingVertex(rings - 1, segment), (uint)(firstSouthVertex + segment), RingVertex(rings - 1, segment + 1)]);
        }

        return new MeshData(vertices, [.. indices]);
    }

    /// <summary>
    /// Cuadrícula en el suelo (plano XZ, con Y = 0) centrada en el origen, hecha de líneas: grises en general,
    /// y roja y azul las que coinciden con los ejes X y Z.
    /// </summary>
    /// <param name="halfSize">Número de celdas desde el origen hasta cada borde.</param>
    /// <param name="spacing">Separación entre líneas.</param>
    public static MeshData CreateGrid(int halfSize = 10, float spacing = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(halfSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);

        float extent = halfSize * spacing;
        int lineCount = 2 * ((2 * halfSize) + 1);
        var vertices = new Vertex[lineCount * 2];
        var indices = new uint[lineCount * 2];
        int next = 0;

        void AddLine(Vector3 from, Vector3 to, Vector3 color)
        {
            vertices[next] = new Vertex(from, color);
            indices[next] = (uint)next;
            next++;
            vertices[next] = new Vertex(to, color);
            indices[next] = (uint)next;
            next++;
        }

        // Los ejes van primero: si dos líneas se cruzan con igual profundidad, se conserva la que llegó antes.
        AddLine(new Vector3(-extent, 0f, 0f), new Vector3(extent, 0f, 0f), GridAxisXColor);
        AddLine(new Vector3(0f, 0f, -extent), new Vector3(0f, 0f, extent), GridAxisZColor);

        for (int i = -halfSize; i <= halfSize; i++)
        {
            if (i == 0)
            {
                continue;
            }

            float offset = i * spacing;
            AddLine(new Vector3(-extent, 0f, offset), new Vector3(extent, 0f, offset), GridLineColor);
            AddLine(new Vector3(offset, 0f, -extent), new Vector3(offset, 0f, extent), GridLineColor);
        }

        return new MeshData(vertices, indices, MeshTopology.Lines);
    }
}
