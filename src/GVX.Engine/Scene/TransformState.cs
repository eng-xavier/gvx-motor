using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Los valores de un <see cref="Transform"/> en un momento dado, para poder volver a ellos. Guarda también los grados
/// tal como se escribieron: si no, deshacer convertiría un 200 en -160.
/// </summary>
public readonly record struct TransformState(Vector3 Position, Quaternion Rotation, Vector3 RotationDegrees, Vector3 Scale);
