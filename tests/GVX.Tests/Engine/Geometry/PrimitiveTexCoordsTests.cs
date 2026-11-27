using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Tests.Engine.Geometry;

// Coordenadas de textura de las formas básicas: (0, 0) es la esquina de arriba a la izquierda de la imagen y (1, 1) la
// de abajo a la derecha. Lo que importa es que, vista desde fuera, la imagen no salga del revés ni como en un espejo.
public class PrimitiveTexCoordsTests
{
    private const float Tolerance = 1e-5f;

    [Fact]
    public void EveryCubeFace_ShowsTheWholeImage()
    {
        Vertex[] vertices = Primitives.CreateCube().Vertices.ToArray();

        for (int face = 0; face < 6; face++)
        {
            Vector2[] corners = [.. vertices.Skip(face * 4).Take(4).Select(v => v.TexCoord)];
            Assert.Equal(new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) }, corners);
        }
    }

    [Fact]
    public void EveryCubeFace_ShowsTheImageUnmirroredFromOutside()
    {
        Vertex[] vertices = Primitives.CreateCube().Vertices.ToArray();

        for (int face = 0; face < 6; face++)
        {
            Vertex[] corners = [.. vertices.Skip(face * 4).Take(4)];
            AssertUnmirrored(corners, corners[0].Normal, $"cara {face}");
        }
    }

    [Fact]
    public void TheSideFacesOfTheCube_ShowTheImageUpright()
    {
        // En las caras laterales, la parte alta de la imagen (V = 0) está arriba (Y = +0,5).
        foreach (Vertex vertex in Primitives.CreateCube().Vertices)
        {
            if (vertex.Normal.Y == 0f)
            {
                Assert.Equal(vertex.TexCoord.Y == 0f ? 0.5f : -0.5f, vertex.Position.Y);
            }
        }
    }

    [Fact]
    public void ThePlane_ShowsTheWholeImage_WithItsTopTowardsMinusZ()
    {
        foreach (Vertex vertex in Primitives.CreatePlane(size: 2f).Vertices)
        {
            Assert.Equal(new Vector2((vertex.Position.X / 2f) + 0.5f, (vertex.Position.Z / 2f) + 0.5f), vertex.TexCoord);
        }

        Vertex[] corners = Primitives.CreatePlane().Vertices.ToArray();
        AssertUnmirrored(corners, Vector3.UnitY, "plano");
    }

    [Fact]
    public void EveryRingVertexOfTheSphere_TakesItsPointOfTheImageFromItsDirection()
    {
        // Como en un mapamundi: la longitud da el ancho (el centro de la imagen mira a +Z) y la latitud, el alto.
        foreach (Vertex vertex in Primitives.CreateSphere(radius: 1f).Vertices)
        {
            Vector3 direction = vertex.Position;
            float v = MathF.Acos(Math.Clamp(direction.Y, -1f, 1f)) / MathF.PI;
            Assert.Equal(v, vertex.TexCoord.Y, Tolerance);

            if (MathF.Abs(direction.Y) < 1f - Tolerance)
            {
                float u = (MathF.Atan2(direction.X, direction.Z) / (2f * MathF.PI)) + 0.5f;

                // En la costura (detrás, en -Z) el mismo punto es a la vez el principio (0) y el final (1) de la imagen.
                bool onTheSeam = MathF.Abs(direction.X) < Tolerance && direction.Z < 0f;
                if (onTheSeam)
                {
                    Assert.True(vertex.TexCoord.X is 0f or 1f, $"Un vértice de la costura tiene U = {vertex.TexCoord.X}.");
                }
                else
                {
                    Assert.Equal(u, vertex.TexCoord.X, Tolerance);
                }
            }
        }
    }

    [Fact]
    public void TheCenterOfTheImage_FacesPlusZ()
    {
        Vertex center = Assert.Single(
            Primitives.CreateSphere(radius: 1f).Vertices.ToArray(),
            v => Vector2.Distance(v.TexCoord, new Vector2(0.5f, 0.5f)) < Tolerance);

        TestMath.AssertClose(Vector3.UnitZ, center.Position);
    }

    [Fact]
    public void TheSphere_ShowsTheImageUnmirroredFromOutside()
    {
        // Vista desde +Z: avanzar en U es ir hacia la derecha (+X) y avanzar en V es bajar.
        Vertex[] vertices = Primitives.CreateSphere(radius: 1f, segments: 8, rings: 4).Vertices.ToArray();
        Vertex center = vertices.Single(v => Vector2.Distance(v.TexCoord, new Vector2(0.5f, 0.5f)) < Tolerance);
        Vertex right = vertices.Single(v => Vector2.Distance(v.TexCoord, new Vector2(0.625f, 0.5f)) < Tolerance);
        Vertex below = vertices.Single(v => Vector2.Distance(v.TexCoord, new Vector2(0.5f, 0.75f)) < Tolerance);

        Assert.True(right.Position.X > center.Position.X + 0.1f);
        Assert.True(below.Position.Y < center.Position.Y - 0.1f);
    }

    [Fact]
    public void EachPoleVertex_TakesTheMiddleOfItsStrip()
    {
        const int Segments = 8;
        Vertex[] vertices = Primitives.CreateSphere(radius: 1f, segments: Segments, rings: 4).Vertices.ToArray();

        float[] north = [.. vertices.Where(v => v.Position.Y > 1f - Tolerance).Select(v => v.TexCoord.X).Order()];
        float[] south = [.. vertices.Where(v => v.Position.Y < -1f + Tolerance).Select(v => v.TexCoord.X).Order()];
        float[] middles = [.. Enumerable.Range(0, Segments).Select(segment => (segment + 0.5f) / Segments)];

        Assert.Equal(middles, north);
        Assert.Equal(middles, south);
    }

    [Fact]
    public void NoTriangleOfTheSphere_CrossesTheWholeImage()
    {
        // Si un triángulo fuera de U = 0,97 a U = 0,03, la GPU pintaría en él la imagen entera, comprimida y al revés: la
        // costura existe para que eso no pase.
        const int Segments = 32;
        MeshData sphere = Primitives.CreateSphere(segments: Segments);
        ReadOnlySpan<Vertex> v = sphere.Vertices;
        ReadOnlySpan<uint> idx = sphere.Indices;

        for (int t = 0; t < sphere.TriangleCount; t++)
        {
            float[] us = [v[(int)idx[t * 3]].TexCoord.X, v[(int)idx[(t * 3) + 1]].TexCoord.X, v[(int)idx[(t * 3) + 2]].TexCoord.X];
            Assert.True(us.Max() - us.Min() <= (1f / Segments) + Tolerance, $"El triángulo {t} va de U = {us.Min()} a U = {us.Max()}.");
        }
    }

    [Fact]
    public void TheShapesUsedInScenes_HaveTexCoordsInsideTheImage()
    {
        foreach (MeshData mesh in new[] { Primitives.CreateCube(), Primitives.CreatePlane(), Primitives.CreateSphere() })
        {
            Assert.All(mesh.Vertices.ToArray(), vertex =>
            {
                Assert.InRange(vertex.TexCoord.X, 0f, 1f);
                Assert.InRange(vertex.TexCoord.Y, 0f, 1f);
            });
        }
    }

    /// <summary>
    /// Vista desde fuera (desde donde apunta la normal), la imagen no está reflejada: su derecha (U creciente) por su
    /// arriba (V decreciente) da la normal, igual que X por Y da Z.
    /// </summary>
    private static void AssertUnmirrored(Vertex[] corners, Vector3 normal, string what)
    {
        Vertex topLeft = corners.Single(c => c.TexCoord == new Vector2(0f, 0f));
        Vertex topRight = corners.Single(c => c.TexCoord == new Vector2(1f, 0f));
        Vertex bottomLeft = corners.Single(c => c.TexCoord == new Vector2(0f, 1f));

        Vector3 right = topRight.Position - topLeft.Position;
        Vector3 up = topLeft.Position - bottomLeft.Position;

        Assert.True(Vector3.Dot(Vector3.Cross(right, up), normal) > 0f, $"En {what} la imagen se ve como en un espejo.");
    }
}
