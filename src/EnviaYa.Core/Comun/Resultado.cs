namespace EnviaYa.Core.Comun;

public enum TipoFalla
{
    Validacion,
    NoEncontrado,
    NoAutorizado
}

/// <summary>
/// Resultado de una operación de negocio. Se usa en lugar de excepciones para los
/// errores esperados (regla incumplida, recurso inexistente, sin permiso), así el
/// controlador decide qué mostrar sin try/catch.
/// </summary>
public class Resultado
{
    protected Resultado(bool exito, string? error, TipoFalla? tipo)
    {
        Exito = exito;
        Error = error;
        Tipo = tipo;
    }

    public bool Exito { get; }
    public string? Error { get; }
    public TipoFalla? Tipo { get; }

    public static Resultado Ok() => new(true, null, null);

    public static Resultado Falla(string error, TipoFalla tipo = TipoFalla.Validacion) =>
        new(false, error, tipo);

    public static Resultado NoEncontrado(string error = "El recurso no existe.") =>
        Falla(error, TipoFalla.NoEncontrado);

    public static Resultado NoAutorizado(string error = "No tienes permiso para esta acción.") =>
        Falla(error, TipoFalla.NoAutorizado);
}

public sealed class Resultado<T> : Resultado
{
    private Resultado(bool exito, T? valor, string? error, TipoFalla? tipo)
        : base(exito, error, tipo)
    {
        Valor = valor;
    }

    /// <summary>Solo tiene valor cuando <see cref="Resultado.Exito"/> es true.</summary>
    public T? Valor { get; }

    public static Resultado<T> Ok(T valor) => new(true, valor, null, null);

    public static new Resultado<T> Falla(string error, TipoFalla tipo = TipoFalla.Validacion) =>
        new(false, default, error, tipo);

    public static new Resultado<T> NoEncontrado(string error = "El recurso no existe.") =>
        Falla(error, TipoFalla.NoEncontrado);

    public static new Resultado<T> NoAutorizado(string error = "No tienes permiso para esta acción.") =>
        Falla(error, TipoFalla.NoAutorizado);
}
