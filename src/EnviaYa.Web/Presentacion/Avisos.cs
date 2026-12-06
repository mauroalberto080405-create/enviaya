namespace EnviaYa.Web.Presentacion;

/// <summary>
/// Claves de TempData para los avisos (toasts) que sobreviven a un redirect.
/// TempData se guarda en una cookie cifrada y se borra al leerse.
/// </summary>
public static class Avisos
{
    public const string Exito = "aviso-exito";
    public const string Error = "aviso-error";
}
