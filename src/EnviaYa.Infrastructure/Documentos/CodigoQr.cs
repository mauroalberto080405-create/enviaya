using QRCoder;

namespace EnviaYa.Infrastructure.Documentos;

/// <summary>
/// Códigos QR con QRCoder. Se generan como SVG: es vectorial (se imprime nítido a cualquier
/// tamaño) y no depende de System.Drawing, que en Linux no está soportado.
/// </summary>
public static class CodigoQr
{
    /// <summary>
    /// SVG con viewBox (sin ancho ni alto fijos), para que lo dimensione quien lo contiene.
    /// Corrección de errores nivel M (~15 %): aguanta una etiqueta algo arrugada o sucia.
    /// </summary>
    public static string Svg(string contenido)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contenido);
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(datos).GetGraphic(10, "#000000", "#FFFFFF", drawQuietZones: true,
            sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
