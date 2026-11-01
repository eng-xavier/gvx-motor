using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>Lo que hace el manipulador de la escena con el objeto seleccionado.</summary>
public enum GizmoMode
{
    Move,
    Rotate,
    Scale,
}

/// <summary>Las asas del manipulador, una por eje.</summary>
public enum GizmoAxis
{
    None,
    X,
    Y,
    Z,
}

/// <summary>
/// El manipulador de la escena: tres asas sobre el objeto seleccionado que se arrastran con el ratón. Aquí está toda la
/// geometría y las matemáticas, sin saber nada de la interfaz ni de la ventana: recibe rayos y píxeles.
/// <list type="bullet">
///   <item>Mover y rotar usan los ejes del mundo; escalar, los del propio objeto, que son los únicos en los que tiene sentido.</item>
///   <item>Un arrastre calcula siempre desde cómo estaba el objeto al empezar, así que los errores no se acumulan.</item>
/// </list>
/// </summary>
public sealed class TransformGizmo
{
    /// <summary>Longitud de las asas, como parte de la altura de la imagen: se ven igual de grandes de cerca y de lejos.</summary>
    public const float ScreenSizeFraction = 0.18f;

    /// <summary>Un asa se puede coger a esta distancia, en píxeles de imagen.</summary>
    public const float HitDistancePixels = 8f;

    /// <summary>Lo mínimo que puede encoger una escala de un solo arrastre. Pasar por 0 aplanaría el objeto sin vuelta atrás.</summary>
    public const float MinScaleFactor = 0.01f;

    private const int RingSegments = 64;

    // Por encima de este valor, el rayo va casi paralelo al eje, y un píxel de ratón sería un salto enorme.
    private const float MaxAxisAlignment = 0.999f;

    // Lo mismo con el plano de un anillo: visto de canto, no se puede saber a qué ángulo apunta el ratón.
    private const float MinPlaneAlignment = 0.02f;

    private GameObject? _target;
    private TransformState _before;
    private Matrix4x4 _worldToParent;
    private Vector3 _pivot;
    private Vector3 _direction;
    private float _handleLength;
    private float _dragStart;

    public GizmoMode Mode { get; set; } = GizmoMode.Move;

    /// <summary>El asa que se está arrastrando, o <see cref="GizmoAxis.None"/>.</summary>
    public GizmoAxis ActiveAxis { get; private set; }

    public bool IsDragging => ActiveAxis != GizmoAxis.None;

    /// <summary>El objeto que se está arrastrando.</summary>
    public GameObject? Target => IsDragging ? _target : null;

    /// <summary>Dirección en el mundo de un asa de un objeto. Si su escala es 0, usa la del mundo, porque la suya no existe.</summary>
    public Vector3 GetDirection(GameObject gameObject, GizmoAxis axis)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        Vector3 worldAxis = axis switch
        {
            GizmoAxis.X => Vector3.UnitX,
            GizmoAxis.Y => Vector3.UnitY,
            GizmoAxis.Z => Vector3.UnitZ,
            _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Esa no es un asa."),
        };

        if (Mode != GizmoMode.Scale)
        {
            return worldAxis;
        }

        // Cada fila de la matriz es lo que le pasa a un eje: ahí están la rotación y la escala del objeto.
        Matrix4x4 m = gameObject.WorldMatrix;
        Vector3 own = axis switch
        {
            GizmoAxis.X => new Vector3(m.M11, m.M12, m.M13),
            GizmoAxis.Y => new Vector3(m.M21, m.M22, m.M23),
            _ => new Vector3(m.M31, m.M32, m.M33),
        };

        return own.LengthSquared() > 1e-12f ? Vector3.Normalize(own) : worldAxis;
    }

    /// <summary>
    /// Los puntos del mundo que forman un asa, para dibujarla y para saber si el ratón está encima. Mover y escalar son un
    /// segmento desde el objeto; rotar, un anillo cerrado a su alrededor.
    /// </summary>
    public IReadOnlyList<Vector3> GetHandle(GameObject gameObject, Camera camera, GizmoAxis axis)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        ArgumentNullException.ThrowIfNull(camera);

        Vector3 pivot = gameObject.WorldPosition;
        float length = GetHandleLength(camera, pivot);
        Vector3 direction = GetDirection(gameObject, axis);

        if (Mode != GizmoMode.Rotate)
        {
            return [pivot, pivot + (direction * length)];
        }

        (Vector3 u, Vector3 v) = GetPlaneBasis(direction);
        var ring = new Vector3[RingSegments + 1];
        for (int i = 0; i <= RingSegments; i++)
        {
            float angle = 2f * MathF.PI * i / RingSegments;
            ring[i] = pivot + (((u * MathF.Cos(angle)) + (v * MathF.Sin(angle))) * length);
        }

        return ring;
    }

    /// <summary>El asa bajo un lugar de la imagen, o <see cref="GizmoAxis.None"/>. Si hay varias, la más cercana al cursor.</summary>
    public GizmoAxis HitTest(GameObject gameObject, Camera camera, Vector2 pixel, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        ArgumentNullException.ThrowIfNull(camera);

        GizmoAxis nearest = GizmoAxis.None;
        float nearestDistance = HitDistancePixels;

        foreach (GizmoAxis axis in new[] { GizmoAxis.X, GizmoAxis.Y, GizmoAxis.Z })
        {
            IReadOnlyList<Vector3> handle = GetHandle(gameObject, camera, axis);
            for (int i = 0; i + 1 < handle.Count; i++)
            {
                if (!camera.IsInFront(handle[i]) || !camera.IsInFront(handle[i + 1]))
                {
                    continue;
                }

                float distance = DistanceToSegment(
                    pixel,
                    camera.WorldToPixel(handle[i], width, height),
                    camera.WorldToPixel(handle[i + 1], width, height));

                if (distance < nearestDistance)
                {
                    nearest = axis;
                    nearestDistance = distance;
                }
            }
        }

        return nearest;
    }

    /// <summary>Empieza a arrastrar un asa.</summary>
    /// <returns>
    /// <c>false</c> si no se puede: el padre del objeto tiene una escala 0, de modo que ningún valor propio lo llevaría al
    /// punto deseado, o el rayo va paralelo al asa.
    /// </returns>
    public bool BeginDrag(GameObject gameObject, Camera camera, GizmoAxis axis, Ray ray)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        ArgumentNullException.ThrowIfNull(camera);

        Matrix4x4 parentWorld = gameObject.Parent?.WorldMatrix ?? Matrix4x4.Identity;
        if (!Matrix4x4.Invert(parentWorld, out _worldToParent))
        {
            return false;
        }

        _pivot = gameObject.WorldPosition;
        _direction = GetDirection(gameObject, axis);
        _handleLength = GetHandleLength(camera, _pivot);

        if (GetDragValue(ray) is not float start)
        {
            return false;
        }

        _target = gameObject;
        _before = gameObject.Transform.Capture();
        _dragStart = start;
        ActiveAxis = axis;
        return true;
    }

    /// <summary>Actualiza el objeto según dónde apunta ahora el ratón. Si el rayo no da un valor fiable, no cambia nada.</summary>
    public void UpdateDrag(Ray ray)
    {
        if (!IsDragging || _target is null || GetDragValue(ray) is not float value)
        {
            return;
        }

        Transform transform = _target.Transform;
        float change = value - _dragStart;

        switch (Mode)
        {
            case GizmoMode.Move:
                transform.Position = Vector3.Transform(_pivot + (_direction * change), _worldToParent);
                break;

            case GizmoMode.Rotate:
                // El giro se pide en los ejes del mundo, y el objeto guarda el suyo respecto a su padre.
                Vector3 axisInParent = Vector3.Normalize(Vector3.TransformNormal(_direction, _worldToParent));
                transform.Rotation = Quaternion.Concatenate(_before.Rotation, Quaternion.CreateFromAxisAngle(axisInParent, change));
                break;

            case GizmoMode.Scale:
                float factor = MathF.Max(1f + (change / _handleLength), MinScaleFactor);
                transform.Scale = ActiveAxis switch
                {
                    GizmoAxis.X => _before.Scale with { X = _before.Scale.X * factor },
                    GizmoAxis.Y => _before.Scale with { Y = _before.Scale.Y * factor },
                    _ => _before.Scale with { Z = _before.Scale.Z * factor },
                };
                break;
        }
    }

    /// <summary>Termina el arrastre.</summary>
    /// <returns>Cómo estaba el objeto al empezar, para poder deshacerlo.</returns>
    public TransformState EndDrag()
    {
        ActiveAxis = GizmoAxis.None;
        return _before;
    }

    /// <summary>Termina el arrastre devolviendo el objeto a como estaba.</summary>
    public void CancelDrag()
    {
        if (IsDragging)
        {
            _target?.Transform.Restore(_before);
        }

        ActiveAxis = GizmoAxis.None;
    }

    private static float GetHandleLength(Camera camera, Vector3 pivot)
    {
        float visibleHeight = 2f * Vector3.Distance(camera.Position, pivot) * MathF.Tan(float.DegreesToRadians(camera.FieldOfViewDegrees) / 2f);
        return visibleHeight * ScreenSizeFraction;
    }

    /// <summary>Dos direcciones perpendiculares entre sí y al eje, de modo que u × v apunta como el eje.</summary>
    private static (Vector3 U, Vector3 V) GetPlaneBasis(Vector3 axis)
    {
        Vector3 helper = MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 u = Vector3.Normalize(Vector3.Cross(helper, axis));
        return (u, Vector3.Cross(axis, u));
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 segment = to - from;
        float lengthSquared = segment.LengthSquared();
        float t = lengthSquared > 0f ? float.Clamp(Vector2.Dot(point - from, segment) / lengthSquared, 0f, 1f) : 0f;
        return Vector2.Distance(point, from + (segment * t));
    }

    /// <summary>Un ángulo para los anillos o una distancia a lo largo del eje para el resto; <c>null</c> si el rayo no da un valor fiable.</summary>
    private float? GetDragValue(Ray ray) => Mode == GizmoMode.Rotate ? GetAngleOnRing(ray) : GetDistanceAlongAxis(ray);

    /// <summary>El punto del eje más cercano al rayo, como distancia desde el objeto a lo largo del eje.</summary>
    private float? GetDistanceAlongAxis(Ray ray)
    {
        float alignment = Vector3.Dot(_direction, ray.Direction);
        if (MathF.Abs(alignment) > MaxAxisAlignment)
        {
            return null;
        }

        Vector3 fromPivot = ray.Origin - _pivot;
        return (Vector3.Dot(_direction, fromPivot) - (alignment * Vector3.Dot(ray.Direction, fromPivot))) / (1f - (alignment * alignment));
    }

    /// <summary>El ángulo del punto donde el rayo corta el plano del anillo.</summary>
    private float? GetAngleOnRing(Ray ray)
    {
        float alignment = Vector3.Dot(_direction, ray.Direction);
        if (MathF.Abs(alignment) < MinPlaneAlignment)
        {
            return null;
        }

        float distance = Vector3.Dot(_pivot - ray.Origin, _direction) / alignment;
        if (distance <= 0f)
        {
            return null;
        }

        Vector3 onPlane = ray.Origin + (ray.Direction * distance) - _pivot;
        (Vector3 u, Vector3 v) = GetPlaneBasis(_direction);
        return MathF.Atan2(Vector3.Dot(onPlane, v), Vector3.Dot(onPlane, u));
    }
}
