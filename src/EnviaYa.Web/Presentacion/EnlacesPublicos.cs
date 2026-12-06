using EnviaYa.Core.Servicios;

namespace EnviaYa.Web.Presentacion;

/// <summary>
/// Arma URLs absolutas. Si está configurada "App:UrlPublica" se usa esa base y no la cabecera
/// Host de la petición: así nadie puede forzar un correo o un QR con un enlace hacia su propio
/// dominio (ataque "host header poisoning"), por ejemplo para robar un token de contraseña.
/// Sin esa configuración (desarrollo) se usa la URL de la petición en curso.
/// </summary>
public sealed class EnlacesPublicos(IConfiguration configuracion, IHttpContextAccessor http) : IEnlacesPublicos
{
    public string Absoluto(string rutaRelativa)
    {
        if (!rutaRelativa.StartsWith('/') || rutaRelativa.StartsWith("//"))
        {
            throw new ArgumentException("Se espera una ruta del propio sitio, como \"/rastreo/...\".", nameof(rutaRelativa));
        }

        var raiz = configuracion["App:UrlPublica"];
        if (string.IsNullOrWhiteSpace(raiz))
        {
            var peticion = http.HttpContext?.Request
                ?? throw new InvalidOperationException("Configura \"App:UrlPublica\" para generar enlaces fuera de una petición web.");
            raiz = $"{peticion.Scheme}://{peticion.Host}{peticion.PathBase}";
        }

        return raiz.TrimEnd('/') + rutaRelativa;
    }
}
