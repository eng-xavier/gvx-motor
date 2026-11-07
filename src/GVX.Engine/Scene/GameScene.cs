using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// El conjunto de objetos de un mundo. Se llama así y no "Scene" porque ese es el nombre del espacio de nombres, y
/// C# los confundiría.
/// </summary>
public sealed class GameScene
{
    private readonly List<GameObject> _objects = [];
    private readonly List<GameObject> _roots = [];
    private int _nextId = 1;
    private Vector3 _ambientColor = Lighting.DefaultAmbient;

    /// <summary>
    /// Luz uniforme que llega a todo, venga de donde venga: lo que no da a ninguna luz se ve de este color multiplicado
    /// por el suyo, en lugar de negro.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si algún componente no es un número entre 0 y 1.</exception>
    public Vector3 AmbientColor
    {
        get => _ambientColor;
        set
        {
            if (!Material.IsValidColor(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Cada componente de la luz ambiente debe estar entre 0 y 1.");
            }

            _ambientColor = value;
        }
    }

    /// <summary>Todos los objetos, con y sin padre, en el orden en que se crearon.</summary>
    public IReadOnlyList<GameObject> Objects => _objects;

    /// <summary>Los objetos sin padre: de ellos cuelga todo lo demás.</summary>
    public IReadOnlyList<GameObject> Roots => _roots;

    /// <summary>Crea un objeto vacío en el origen y sin padre.</summary>
    /// <exception cref="ArgumentException">Si el nombre está vacío o solo tiene espacios.</exception>
    public GameObject CreateObject(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var gameObject = new GameObject(this, _nextId++, name);
        _objects.Add(gameObject);
        _roots.Add(gameObject);
        return gameObject;
    }

    /// <summary>Quita un objeto de la escena, junto con todos sus descendientes.</summary>
    /// <returns><c>true</c> si estaba en ella.</returns>
    public bool Remove(GameObject gameObject)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        if (!ReferenceEquals(gameObject.Scene, this))
        {
            return false;
        }

        gameObject.Detach();
        foreach (GameObject removed in gameObject.Descendants.Prepend(gameObject))
        {
            _objects.Remove(removed);
            removed.Scene = null;
        }

        return true;
    }

    /// <summary>
    /// Un nombre que aún no se usa, a partir del indicado: "Cubo", "Cubo 2", "Cubo 3"... Solo es una comodidad: el
    /// nombre no identifica al objeto, y después se puede cambiar por uno repetido.
    /// </summary>
    public string CreateUniqueName(string baseName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseName);

        string candidate = baseName;
        for (int number = 2; _objects.Exists(o => o.Name == candidate); number++)
        {
            candidate = $"{baseName} {number}";
        }

        return candidate;
    }

    /// <summary>
    /// El primer punto libre partiendo de <paramref name="start"/> y avanzando de <paramref name="step"/> en
    /// <paramref name="step"/>: uno que no tenga ningún objeto a menos de esa distancia. Así, lo que se acaba de crear
    /// no aparece dentro de otro objeto, donde no se vería.
    /// </summary>
    /// <param name="start">Primer punto que se prueba.</param>
    /// <param name="step">Desplazamiento entre un punto y el siguiente; no puede ser cero.</param>
    /// <exception cref="ArgumentException">Si el desplazamiento es cero.</exception>
    public Vector3 FindFreeSpot(Vector3 start, Vector3 step)
    {
        float spacing = step.Length();
        if (spacing <= 0f)
        {
            throw new ArgumentException("El desplazamiento no puede ser cero.", nameof(step));
        }

        Vector3 spot = start;
        while (_objects.Exists(o => Vector3.Distance(o.WorldPosition, spot) < spacing))
        {
            spot += step;
        }

        return spot;
    }

    /// <summary>Total de triángulos de todo lo que se dibuja en la escena.</summary>
    public int CountTriangles() =>
        _objects.Sum(o => o.GetComponent<MeshRenderer>()?.Mesh.TriangleCount ?? 0);

    /// <summary>
    /// Devuelve a la escena un objeto que se quitó con <see cref="Remove"/>, con todo lo que colgaba de él: conserva su
    /// número y vuelve al lugar indicado.
    /// </summary>
    internal void Restore(GameObject gameObject, GameObject? parent, int index)
    {
        foreach (GameObject restored in gameObject.Descendants.Prepend(gameObject))
        {
            restored.Scene = this;

            // Los números crecen al crear, así que ordenar por número conserva el orden de creación.
            int position = _objects.FindIndex(o => o.Id > restored.Id);
            _objects.Insert(position < 0 ? _objects.Count : position, restored);
        }

        gameObject.AttachAt(parent, index);
    }

    internal int RootIndexOf(GameObject gameObject) => _roots.IndexOf(gameObject);

    internal void InsertRoot(int index, GameObject gameObject) => _roots.Insert(index, gameObject);

    internal void RemoveRoot(GameObject gameObject) => _roots.Remove(gameObject);
}
