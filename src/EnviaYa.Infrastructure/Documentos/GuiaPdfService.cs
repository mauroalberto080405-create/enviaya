using System.Globalization;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Servicios;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EnviaYa.Infrastructure.Documentos;

/// <summary>
/// Guía de envío en PDF con QuestPDF: etiqueta de 10 × 15 cm (el tamaño de las impresoras
/// térmicas de courier) con el destinatario bien visible y un QR al rastreo público.
/// </summary>
/// <remarks>
/// QuestPDF es gratis con la licencia Community para empresas con ingresos menores a 1 millón
/// de dólares al año y para proyectos sin fines de lucro, como este. Hay que declararla en código.
/// </remarks>
public sealed class GuiaPdfService : IGuiaPdfService
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    private const string Azul = "#0B3D91";
    private const string Naranja = "#FF7A00";
    private const string Texto = "#1F2937";
    private const string Suave = "#5B6478";
    private const string Borde = "#C9D2E3";
    private const string Fondo = "#F5F7FB";
    private const string Rojo = "#B42318";

    static GuiaPdfService() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Generar(Envio envio, string enlaceRastreo)
    {
        ArgumentNullException.ThrowIfNull(envio);
        if (envio.Distrito is null)
        {
            throw new ArgumentException("El envío debe traer su distrito cargado.", nameof(envio));
        }

        var qr = CodigoQr.Svg(enlaceRastreo);

        return Document
            .Create(documento => documento.Page(pagina =>
            {
                pagina.Size(100, 150, Unit.Millimetre);
                pagina.Margin(6, Unit.Millimetre);
                pagina.PageColor(Colors.White);
                pagina.DefaultTextStyle(t => t.FontSize(8).FontColor(Texto).LineHeight(1.2f));

                pagina.Header().Element(c => Encabezado(c, envio));
                pagina.Content().PaddingVertical(3, Unit.Millimetre).Element(c => Cuerpo(c, envio, qr));
                pagina.Footer().Element(c => Pie(c, enlaceRastreo));
            }))
            .WithMetadata(new DocumentMetadata
            {
                Title = $"Guía de envío {envio.Codigo}",
                Author = "EnvíaYa",
                Subject = "Guía de envío (datos ficticios de demostración)",
                CreationDate = DateTimeOffset.UtcNow,
                ModifiedDate = DateTimeOffset.UtcNow
            })
            .GeneratePdf();
    }

    private static void Encabezado(IContainer contenedor, Envio envio)
    {
        contenedor.Column(columna =>
        {
            columna.Item().BorderBottom(2).BorderColor(Azul).PaddingBottom(2, Unit.Millimetre).Row(fila =>
            {
                fila.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span("Envía").FontSize(18).Bold().FontColor(Azul);
                    t.Span("Ya").FontSize(18).Bold().FontColor(Naranja);
                });
                fila.AutoItem().AlignBottom().Column(c =>
                {
                    if (envio.TipoServicio == TipoServicio.Express)
                    {
                        c.Item().AlignRight().Background(Naranja).PaddingHorizontal(4).PaddingVertical(1)
                            .Text("EXPRESS").FontSize(9).Bold().FontColor(Colors.White);
                    }
                    c.Item().AlignRight().Text("Guía de envío").FontSize(8).FontColor(Suave);
                });
            });

            if (envio.Anulado)
            {
                columna.Item().PaddingTop(2, Unit.Millimetre).Border(1.5f).BorderColor(Rojo).Padding(3)
                    .AlignCenter().Text("ANULADO · NO DESPACHAR").FontSize(11).Bold().FontColor(Rojo);
            }
        });
    }

    private static void Cuerpo(IContainer contenedor, Envio envio, string qr)
    {
        contenedor.Column(columna =>
        {
            columna.Spacing(3, Unit.Millimetre);

            // Código y QR: lo primero que escanea o lee quien recibe el paquete en el almacén.
            columna.Item().Row(fila =>
            {
                fila.Spacing(3, Unit.Millimetre);
                fila.ConstantItem(30, Unit.Millimetre).AspectRatio(1).Svg(qr);
                fila.RelativeItem().AlignMiddle().Column(c =>
                {
                    c.Item().Text("Código de rastreo").FontSize(7).FontColor(Suave);
                    c.Item().Text(envio.Codigo).FontSize(13).Bold().FontColor(Azul);
                    c.Item().PaddingTop(2).Text(t =>
                    {
                        t.Span("Registrado: ").FontColor(Suave);
                        t.Span(HoraLima.DesdeUtc(envio.FechaRegistro).ToString("dd/MM/yyyy HH:mm", Peru));
                    });
                    c.Item().Text(t =>
                    {
                        t.Span("Entrega estimada: ").FontColor(Suave);
                        t.Span(envio.FechaEntregaEstimada.ToString("dd/MM/yyyy", Peru)).Bold();
                    });
                });
            });

            // Destinatario: la parte más grande, se lee a un brazo de distancia.
            columna.Item().Border(1.5f).BorderColor(Azul).Background(Fondo).Padding(3, Unit.Millimetre).Column(c =>
            {
                c.Spacing(1);
                c.Item().Text("PARA").FontSize(7).Bold().FontColor(Naranja).LetterSpacing(0.1f);
                c.Item().Text(envio.DestinatarioNombre).FontSize(12).Bold();
                c.Item().Text(envio.DireccionDestino).FontSize(9);
                c.Item().Text($"{envio.Distrito.Nombre} · Zona {envio.Distrito.Zona.Texto()}").FontSize(9).Bold();
                c.Item().Text($"Tel. {envio.DestinatarioTelefono}").FontSize(9);
            });

            columna.Item().Border(1).BorderColor(Borde).Padding(2, Unit.Millimetre).Column(c =>
            {
                c.Item().Text("DE").FontSize(7).Bold().FontColor(Suave).LetterSpacing(0.1f);
                c.Item().Text(t =>
                {
                    t.Span(envio.RemitenteNombre).Bold();
                    t.Span($"  ·  Tel. {envio.RemitenteTelefono}");
                });
            });

            columna.Item().Row(fila =>
            {
                fila.Spacing(2, Unit.Millimetre);
                Dato(fila.RelativeItem(), "Peso", envio.PesoKg.ToString("0.##", Peru) + " kg");
                Dato(fila.RelativeItem(), "Servicio", envio.TipoServicio.Texto());
                Dato(fila.RelativeItem(), "Costo", "S/ " + envio.Costo.ToString("N2", Peru));
            });

            if (!string.IsNullOrWhiteSpace(envio.Observaciones))
            {
                columna.Item().Text(t =>
                {
                    t.Span("Observaciones: ").Bold();
                    t.Span(envio.Observaciones);
                });
            }
        });
    }

    private static void Dato(IContainer contenedor, string etiqueta, string valor) =>
        contenedor.Border(1).BorderColor(Borde).Padding(2, Unit.Millimetre).Column(c =>
        {
            c.Item().Text(etiqueta).FontSize(7).FontColor(Suave);
            c.Item().Text(valor).FontSize(9).Bold();
        });

    private static void Pie(IContainer contenedor, string enlaceRastreo) =>
        contenedor.BorderTop(1).BorderColor(Borde).PaddingTop(2, Unit.Millimetre).Column(c =>
        {
            c.Item().Text("Escanea el QR o entra a este enlace para seguir tu envío:").FontSize(7).FontColor(Suave);
            c.Item().Hyperlink(enlaceRastreo).Text(enlaceRastreo).FontSize(7).FontColor(Azul);
            c.Item().PaddingTop(1).Text("EnvíaYa · empresa ficticia, documento de demostración").FontSize(6).FontColor(Suave);
        });
}
