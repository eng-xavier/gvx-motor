namespace GVX.Engine.Scene;

/// <summary>Un objeto de la escena: tiene nombre, una transformación y los componentes que se le añadan.</summary>
public sealed class GameObject
{
    private readonly List<Component> _components = [];
    private string _name;

    internal GameObject(GameScene scene, int id, string name)
    {
        Scene = scene;
        Id = id;
        _name = name;
    }

    /// <summary>Número único y estable dentro de su escena. Dos objetos sí pueden llamarse igual.</summary>
    public int Id { get; }

    /// <summary>La escena donde está; <c>null</c> si ya se quitó de ella.</summary>
    public GameScene? Scene { get; internal set; }

    /// <exception cref="ArgumentException">Si el nombre está vacío o solo tiene espacios.</exception>
    public string Name
    {
        get => _name;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            _name = value;
        }
    }

    public Transform Transform { get; } = new();

    public IReadOnlyList<Component> Components => _components;

    /// <summary>Añade un componente al objeto y lo devuelve.</summary>
    /// <exception cref="InvalidOperationException">Si el componente ya pertenece a un objeto.</exception>
    public T AddComponent<T>(T component)
        where T : Component
    {
        ArgumentNullException.ThrowIfNull(component);

        if (component.Owner is not null)
        {
            throw new InvalidOperationException($"El componente ya pertenece al objeto '{component.Owner.Name}'.");
        }

        component.Owner = this;
        _components.Add(component);
        return component;
    }

    /// <summary>El primer componente del tipo indicado, o <c>null</c> si no tiene ninguno.</summary>
    public T? GetComponent<T>()
        where T : Component => _components.OfType<T>().FirstOrDefault();
}
