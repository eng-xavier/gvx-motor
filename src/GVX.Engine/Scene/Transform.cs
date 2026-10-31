using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Posición, rotación y escala de un objeto en el mundo.
/// </summary>
public sealed class Transform
{
    private Quaternion _rotation = Quaternion.Identity;
    private Vector3 _rotationDegrees = Vector3.Zero;

    public Vector3 Position { get; set; } = Vector3.Zero;

    /// <summary>Rotación como cuaternión: evita los bloqueos de los ángulos de Euler.</summary>
    public Quaternion Rotation
    {
        get => _rotation;
        set
        {
            _rotation = value;
            _rotationDegrees = EulerAngles.FromQuaternion(value);
        }
    }

    /// <summary>
    /// La misma rotación en grados, para mostrarla y editarla (ver <see cref="EulerAngles"/>). Devuelve lo que se
    /// escribió, sin convertirlo: un mismo giro admite varios números (200 y -160 grados giran igual), y un campo
    /// de la interfaz no debe cambiar el número mientras se edita.
    /// </summary>
    public Vector3 RotationDegrees
    {
        get => _rotationDegrees;
        set
        {
            _rotationDegrees = value;
            _rotation = EulerAngles.ToQuaternion(value);
        }
    }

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
