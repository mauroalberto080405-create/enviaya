namespace EnviaYa.Core.Comun;

/// <summary>Nombres de los roles de Identity. Constantes para usarlas en [Authorize(Roles = ...)].</summary>
public static class RolesSistema
{
    public const string Admin = "Admin";
    public const string Operador = "Operador";
    public const string Repartidor = "Repartidor";

    /// <summary>Roles que gestionan envíos (registrar, editar, asignar).</summary>
    public const string Gestores = Admin + "," + Operador;

    public static readonly IReadOnlyList<string> Todos = [Admin, Operador, Repartidor];
}
