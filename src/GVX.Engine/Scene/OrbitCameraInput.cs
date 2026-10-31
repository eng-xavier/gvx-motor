namespace GVX.Engine.Scene;

/// <summary>Botones del ratón que pueden mover la cámara.</summary>
public enum CameraButton
{
    Right,
    Middle,
}

/// <summary>Qué hace un arrastre del ratón con la cámara.</summary>
public enum CameraDragMode
{
    None,
    Orbit,
    Pan,
}

/// <summary>
/// Decide si un arrastre del ratón mueve la cámara. Lo que cuenta es dónde empezó la pulsación: la que empieza
/// sobre la escena sigue moviendo la cámara aunque el cursor salga del panel, y la que empieza fuera nunca la
/// mueve, aunque el cursor entre en él.
/// </summary>
public sealed class OrbitCameraInput
{
    private bool _rightOwned;
    private bool _middleOwned;

    /// <summary>Registra una pulsación e indica si empezó sobre la escena.</summary>
    public void ButtonPressed(CameraButton button, bool isOverScene)
    {
        switch (button)
        {
            case CameraButton.Right:
                _rightOwned = isOverScene;
                break;
            case CameraButton.Middle:
                _middleOwned = isOverScene;
                break;
        }
    }

    public void ButtonReleased(CameraButton button)
    {
        switch (button)
        {
            case CameraButton.Right:
                _rightOwned = false;
                break;
            case CameraButton.Middle:
                _middleOwned = false;
                break;
        }
    }

    /// <summary>Botón central o Mayús + derecho: desplazar. Botón derecho: orbitar.</summary>
    public CameraDragMode GetMode(bool isShiftDown)
    {
        if (_middleOwned || (_rightOwned && isShiftDown))
        {
            return CameraDragMode.Pan;
        }

        return _rightOwned ? CameraDragMode.Orbit : CameraDragMode.None;
    }
}
