namespace EnviaYa.Infrastructure.Correo;

public enum ModoCorreo
{
    /// <summary>Guarda cada correo como .html en una carpeta local. Para desarrollo: no envía nada.</summary>
    Carpeta,

    /// <summary>Envía por SMTP (por ejemplo Gmail con una contraseña de aplicación).</summary>
    Smtp
}

/// <summary>
/// Sección "Correo" de la configuración. La contraseña SMTP NO va en appsettings:
/// se guarda con User Secrets en desarrollo o con variables de entorno en el servidor
/// (Correo__Smtp__Contrasena).
/// </summary>
public sealed class OpcionesCorreo
{
    public const string Seccion = "Correo";

    public ModoCorreo Modo { get; set; } = ModoCorreo.Carpeta;
    public string Remitente { get; set; } = "no-responder@enviaya.local";
    public string NombreRemitente { get; set; } = "EnvíaYa";

    /// <summary>Carpeta del modo <see cref="ModoCorreo.Carpeta"/>; relativa a la raíz de la app.</summary>
    public string Carpeta { get; set; } = "App_Data/correos";

    public OpcionesSmtp Smtp { get; set; } = new();

    /// <summary>Errores de configuración; vacío si todo está bien. Se revisa al arrancar la app.</summary>
    public IEnumerable<string> Errores()
    {
        if (string.IsNullOrWhiteSpace(Remitente)) yield return "Correo:Remitente es obligatorio.";
        if (Modo != ModoCorreo.Smtp) yield break;

        if (string.IsNullOrWhiteSpace(Smtp.Host)) yield return "Correo:Smtp:Host es obligatorio en modo Smtp.";
        if (Smtp.Puerto is <= 0 or > 65535) yield return "Correo:Smtp:Puerto no es válido.";
        if (string.IsNullOrWhiteSpace(Smtp.Usuario)) yield return "Correo:Smtp:Usuario es obligatorio en modo Smtp.";
        if (string.IsNullOrWhiteSpace(Smtp.Contrasena))
            yield return "Correo:Smtp:Contrasena es obligatoria en modo Smtp (guárdala con dotnet user-secrets).";
    }
}

public sealed class OpcionesSmtp
{
    public string Host { get; set; } = "smtp.gmail.com";

    /// <summary>587 = STARTTLS (la conexión empieza en claro y se cifra antes de autenticar).</summary>
    public int Puerto { get; set; } = 587;

    public string Usuario { get; set; } = "";
    public string Contrasena { get; set; } = "";
}
