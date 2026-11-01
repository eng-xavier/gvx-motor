using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Un objeto de la escena: tiene nombre, una transformación, los componentes que se le añadan y, si se quiere, un padre.
/// Su <see cref="Transform"/> es relativo al padre: si el padre se mueve, el objeto lo sigue.
/// </summary>
public sealed class GameObject
{
    private readonly List<Component> _components = [];
    private readonly List<GameObject> _children = [];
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

    /// <summary>Posición, rotación y escala respecto al padre, o respecto al mundo si no tiene.</summary>
    public Transform Transform { get; } = new();

    public IReadOnlyList<Component> Components => _components;

    public GameObject? Parent { get; private set; }

    public IReadOnlyList<GameObject> Children => _children;

    /// <summary>
    /// Matriz de objeto a mundo: primero la propia y después la de cada antepasado. Se calcula cada vez, porque
    /// cualquier antepasado puede haberse movido.
    /// </summary>
    public Matrix4x4 WorldMatrix => Parent is null ? Transform.LocalMatrix : Transform.LocalMatrix * Parent.WorldMatrix;

    public Vector3 WorldPosition => WorldMatrix.Translation;

    /// <summary>Todos los objetos que cuelgan de este: hijos, hijos de los hijos...</summary>
    public IEnumerable<GameObject> Descendants => _children.SelectMany(child => child.Descendants.Prepend(child));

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

    /// <summary>
    /// Indica si este objeto puede pasar a ser hijo de <paramref name="parent"/> (o de nadie, con <c>null</c>). No se
    /// puede ser hijo de uno mismo ni de un descendiente, porque se formaría un ciclo, ni de un objeto de otra escena.
    /// </summary>
    public bool CanHaveParent(GameObject? parent)
    {
        if (Scene is null)
        {
            return false;
        }

        return parent is null ||
            (ReferenceEquals(parent.Scene, Scene) && !ReferenceEquals(parent, this) && !IsAncestorOf(parent));
    }

    /// <summary>Cambia el padre del objeto, o lo deja sin padre con <c>null</c>.</summary>
    /// <param name="parent">El nuevo padre.</param>
    /// <param name="keepWorldTransform">
    /// Si es verdadero, el objeto no se mueve en el mundo: se recalculan sus valores respecto al nuevo padre. Hay dos
    /// excepciones. Si el nuevo padre tiene una escala 0, se conservan los valores y el objeto se mueve. Y si el objeto
    /// queda girado dentro de un padre con escala desigual, conserva su posición, pero su forma puede cambiar: esa
    /// inclinación no cabe en una posición, una rotación y una escala. Si es falso, siempre se conservan los valores.
    /// </param>
    /// <exception cref="InvalidOperationException">Si <see cref="CanHaveParent"/> dice que no.</exception>
    public void SetParent(GameObject? parent, bool keepWorldTransform = true)
    {
        if (!CanHaveParent(parent))
        {
            throw new InvalidOperationException($"El objeto '{Name}' no puede ser hijo de '{parent?.Name}'.");
        }

        if (ReferenceEquals(parent, Parent))
        {
            return;
        }

        Matrix4x4 world = WorldMatrix;

        Detach();
        AttachAt(parent, parent?._children.Count ?? Scene!.Roots.Count);

        if (keepWorldTransform)
        {
            Matrix4x4 parentWorld = parent?.WorldMatrix ?? Matrix4x4.Identity;
            if (Matrix4x4.Invert(parentWorld, out Matrix4x4 inverse))
            {
                Matrix4x4 local = world * inverse;
                if (!Transform.TrySetFromMatrix(local))
                {
                    Transform.Position = local.Translation;
                }
            }
        }
    }

    /// <summary>Lugar que ocupa entre sus hermanos o entre las raíces. Deshacer lo devuelve justo ahí.</summary>
    internal int SiblingIndex => Parent is null ? Scene!.RootIndexOf(this) : Parent._children.IndexOf(this);

    /// <summary>Pasa a colgar de un padre o, con <c>null</c>, de la lista de raíces, en el lugar indicado.</summary>
    internal void AttachAt(GameObject? parent, int index)
    {
        Parent = parent;
        if (parent is null)
        {
            Scene!.InsertRoot(index, this);
        }
        else
        {
            parent._children.Insert(index, this);
        }
    }

    /// <summary>Deja de colgar de su padre o de la lista de raíces de la escena.</summary>
    internal void Detach()
    {
        if (Parent is null)
        {
            Scene?.RemoveRoot(this);
        }
        else
        {
            Parent._children.Remove(this);
            Parent = null;
        }
    }

    private bool IsAncestorOf(GameObject other)
    {
        for (GameObject? current = other.Parent; current is not null; current = current.Parent)
        {
            if (ReferenceEquals(current, this))
            {
                return true;
            }
        }

        return false;
    }
}
