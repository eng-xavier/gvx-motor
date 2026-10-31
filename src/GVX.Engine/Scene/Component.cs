namespace GVX.Engine.Scene;

/// <summary>Una capacidad que se añade a un objeto. Un objeto es lo que sus componentes le permiten hacer.</summary>
public abstract class Component
{
    /// <summary>El objeto al que pertenece; <c>null</c> hasta que se añade a uno.</summary>
    public GameObject? Owner { get; internal set; }
}
