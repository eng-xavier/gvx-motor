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

    /// <summary>
    /// Indica si una matriz refleja lo que transforma, como un espejo. Pasa con un número impar de escalas
    /// negativas: los triángulos pasan a verse en el sentido contrario.
    /// </summary>
    public static bool IsMirrored(Matrix4x4 matrix) => matrix.GetDeterminant() < 0f;

    /// <summary>
    /// La matriz que lleva las normales de un objeto al mundo: la traspuesta de la inversa de su parte de giro y escala.
    /// No sirve la del modelo: si un objeto se estira en un eje, sus normales se inclinarían con él y dejarían de ser
    /// perpendiculares a la superficie, y la luz se calcularía mal.
    /// </summary>
    /// <returns>La matriz, o la identidad si el objeto está aplastado (escala 0) y no tiene inversa.</returns>
    public static Matrix4x4 NormalMatrix(Matrix4x4 model)
    {
        Matrix4x4 rotationAndScale = model;
        rotationAndScale.Translation = Vector3.Zero;
        return Matrix4x4.Invert(rotationAndScale, out Matrix4x4 inverse) ? Matrix4x4.Transpose(inverse) : Matrix4x4.Identity;
    }

    /// <summary>Guarda los valores actuales.</summary>
    public TransformState Capture() => new(Position, _rotation, _rotationDegrees, Scale);

    /// <summary>Vuelve a unos valores guardados con <see cref="Capture"/>.</summary>
    public void Restore(TransformState state)
    {
        Position = state.Position;
        _rotation = state.Rotation;
        _rotationDegrees = state.RotationDegrees;
        Scale = state.Scale;
    }

    /// <summary>Toma la posición, la rotación y la escala de una matriz.</summary>
    /// <returns>
    /// <c>false</c> si la matriz tiene una inclinación (un objeto girado dentro de un padre con escala desigual), que no
    /// cabe en estos tres valores; entonces no cambia nada.
    /// </returns>
    public bool TrySetFromMatrix(Matrix4x4 matrix)
    {
        if (!Matrix4x4.Decompose(matrix, out Vector3 scale, out Quaternion rotation, out Vector3 translation))
        {
            return false;
        }

        Scale = scale;
        Rotation = rotation;
        Position = translation;
        return true;
    }
}
