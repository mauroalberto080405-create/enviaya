using EnviaYa.Core.Entidades;

namespace EnviaYa.Core.Servicios;

/// <summary>
/// URLs absolutas hacia el sitio público (rastreo, restablecer contraseña…). Se usan donde no
/// hay un navegador que complete la URL: correos, el QR y el PDF de la guía.
/// </summary>
public interface IEnlacesPublicos
{
    /// <summary>"/rastreo/EY-2026-000001" → "https://enviaya.example/rastreo/EY-2026-000001".</summary>
    string Absoluto(string rutaRelativa);
}

public static class EnlacesPublicosExtensiones
{
    public static string Rastreo(this IEnlacesPublicos enlaces, string codigo) =>
        enlaces.Absoluto("/rastreo/" + Uri.EscapeDataString(codigo));
}

/// <summary>Guía de envío imprimible (etiqueta de 10 × 15 cm) con QR al rastreo público.</summary>
public interface IGuiaPdfService
{
    /// <param name="envio">Con <see cref="Envio.Distrito"/> cargado.</param>
    /// <param name="enlaceRastreo">URL absoluta que codifica el QR.</param>
    byte[] Generar(Envio envio, string enlaceRastreo);
}

/// <summary>
/// Se llama después de guardar un cambio de estado. La implementación decide si avisa
/// (hoy: correo al destinatario cuando sale a reparto y cuando se entrega).
/// </summary>
public interface INotificadorEnvios
{
    void EstadoCambiado(Envio envio);
}
