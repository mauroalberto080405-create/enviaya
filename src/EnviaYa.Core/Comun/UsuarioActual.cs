namespace EnviaYa.Core.Comun;

/// <summary>
/// Quién ejecuta una operación. La capa web lo arma desde el usuario autenticado;
/// los servicios lo usan para la autorización por recurso (p. ej. un repartidor
/// solo puede tocar sus envíos), sin depender de HttpContext.
/// </summary>
public sealed record UsuarioActual(string Id, IReadOnlyCollection<string> Roles)
{
    public bool EsAdmin => Roles.Contains(RolesSistema.Admin);
    public bool EsOperador => Roles.Contains(RolesSistema.Operador);
    public bool EsRepartidor => Roles.Contains(RolesSistema.Repartidor);

    /// <summary>Admin u Operador: puede gestionar cualquier envío.</summary>
    public bool PuedeGestionar => EsAdmin || EsOperador;
}
