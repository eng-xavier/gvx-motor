using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Conversión entre cuaterniones y tres ángulos en grados (X, Y, Z), que es lo que entiende una persona.
/// Orden de los giros: primero Z, luego X y por último Y, el de <see cref="Quaternion.CreateFromYawPitchRoll"/>.
/// </summary>
public static class EulerAngles
{
    // Con X casi a ±90 grados, los giros Y y Z actúan sobre el mismo eje (bloqueo de cardán).
    private const float GimbalLockSine = 0.99999f;

    public static Quaternion ToQuaternion(Vector3 degrees) => Quaternion.CreateFromYawPitchRoll(
        float.DegreesToRadians(degrees.Y),
        float.DegreesToRadians(degrees.X),
        float.DegreesToRadians(degrees.Z));

    /// <summary>
    /// Ángulos de un cuaternión: X de -90 a 90 grados; Y y Z de -180 a 180. En el bloqueo de cardán, Y y Z no se
    /// pueden distinguir y todo el giro se atribuye a Y.
    /// </summary>
    public static Vector3 FromQuaternion(Quaternion rotation)
    {
        Quaternion q = Quaternion.Normalize(rotation);
        float sinX = 2f * ((q.W * q.X) - (q.Y * q.Z));

        if (MathF.Abs(sinX) >= GimbalLockSine)
        {
            float y = MathF.Atan2(2f * ((q.W * q.Y) - (q.X * q.Z)), 1f - (2f * ((q.Y * q.Y) + (q.Z * q.Z))));
            return new Vector3(MathF.CopySign(90f, sinX), float.RadiansToDegrees(y), 0f);
        }

        return new Vector3(
            float.RadiansToDegrees(MathF.Asin(sinX)),
            float.RadiansToDegrees(MathF.Atan2(2f * ((q.X * q.Z) + (q.W * q.Y)), 1f - (2f * ((q.X * q.X) + (q.Y * q.Y))))),
            float.RadiansToDegrees(MathF.Atan2(2f * ((q.X * q.Y) + (q.W * q.Z)), 1f - (2f * ((q.X * q.X) + (q.Z * q.Z))))));
    }
}
