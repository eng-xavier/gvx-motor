using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Posición, rotación y escala de un objeto en el mundo.
/// </summary>
public sealed class Transform
{
    public Vector3 Position { get; set; } = Vector3.Zero;

    /// <summary>Rotación como cuaternión: evita los bloqueos de los ángulos de Euler.</summary>
    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    public Vector3 Scale { get; set; } = Vector3.One;

    /// <summary>
    /// Matriz de modelo: primero escala, luego rota y por último traslada.
    /// System.Numerics multiplica vectores por la izquierda (v * M), así que el orden
    /// de las multiplicaciones se lee de izquierda a derecha, igual que el orden de las operaciones.
    /// </summary>
    public Matrix4x4 LocalMatrix =>
        Matrix4x4.CreateScale(Scale) *
        Matrix4x4.CreateFromQuaternion(Rotation) *
        Matrix4x4.CreateTranslation(Position);
}
