using System.Text;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Correo;
using EnviaYa.Infrastructure.Documentos;
using EnviaYa.Web.Presentacion;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnviaYa.Tests.Servicios;

/// <summary>Fase 7: guía en PDF, QR, enlaces absolutos y avisos al destinatario.</summary>
public sealed class GuiaYAvisosTests : IDisposable
{
    private readonly BaseDatosPrueba bd = new();

    public void Dispose() => bd.Dispose();

    private static Envio EnvioDePrueba(EstadoEnvio estado = EstadoEnvio.Registrado) => new()
    {
        Id = 7,
        Codigo = "EY-2026-000007",
        RemitenteNombre = "Tienda Demo",
        RemitenteTelefono = "911111111",
        DestinatarioNombre = "Lucía Ramos",
        DestinatarioTelefono = "933333333",
        DestinatarioEmail = "lucia@correo.example",
        DireccionDestino = "Jr. Huiracocha 1234",
        Distrito = new Distrito { Id = 2, Nombre = "Jesús María", Zona = Zona.Centro },
        PesoKg = 2.5m,
        TipoServicio = TipoServicio.Express,
        Costo = 21.00m,
        Estado = estado,
        FechaRegistro = BaseDatosPrueba.Ahora.UtcDateTime,
        FechaEntregaEstimada = new DateOnly(2026, 12, 3),
        Observaciones = "Frágil"
    };

    // ---------- PDF y QR ----------

    [Fact]
    public void Guia_GeneraUnPdf()
    {
        var pdf = new GuiaPdfService().Generar(EnvioDePrueba(), "https://enviaya.example/rastreo/EY-2026-000007");

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 2_000);
    }

    [Fact]
    public void Guia_DeEnvioAnulado_TambienSeGenera()
    {
        var envio = EnvioDePrueba();
        envio.Anulado = true; // lleva la franja "ANULADO · NO DESPACHAR"

        Assert.Equal("%PDF", Encoding.ASCII.GetString(new GuiaPdfService().Generar(envio, "https://x.example/r"), 0, 4));
    }

    [Fact]
    public void Guia_SinDistritoCargado_FallaConMensajeClaro()
    {
        var envio = EnvioDePrueba();
        envio.Distrito = null!;

        var error = Assert.Throws<ArgumentException>(() => new GuiaPdfService().Generar(envio, "https://x.example/r"));
        Assert.Contains("distrito", error.Message);
    }

    [Fact]
    public void Qr_EsUnSvgEscalable()
    {
        var svg = CodigoQr.Svg("https://enviaya.example/rastreo/EY-2026-000007");

        Assert.StartsWith("<svg", svg.TrimStart());
        Assert.Contains("viewBox", svg);
        Assert.DoesNotContain("enviaya.example", svg); // solo módulos dibujados, no texto inyectable
    }

    // ---------- Enlaces absolutos ----------

    private static EnlacesPublicos Enlaces(string? urlPublica, string hostPeticion = "atacante.example")
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:UrlPublica"] = urlPublica })
            .Build();
        var contexto = new DefaultHttpContext();
        contexto.Request.Scheme = "https";
        contexto.Request.Host = new HostString(hostPeticion);
        return new EnlacesPublicos(configuracion, new HttpContextAccessor { HttpContext = contexto });
    }

    [Fact]
    public void Enlaces_ConUrlPublica_IgnoranLaCabeceraHost()
    {
        Assert.Equal("https://enviaya.example/rastreo/EY-2026-000001",
            Enlaces("https://enviaya.example/").Rastreo("EY-2026-000001"));
    }

    [Fact]
    public void Enlaces_SinUrlPublica_UsanLaPeticion()
    {
        Assert.Equal("https://localhost:5161/rastreo/EY-2026-000001",
            Enlaces(null, "localhost:5161").Rastreo("EY-2026-000001"));
    }

    [Theory]
    [InlineData("rastreo/x")]
    [InlineData("//otro.example/x")] // URL relativa al protocolo: saldría del sitio
    public void Enlaces_SoloAceptanRutasDelSitio(string ruta)
    {
        Assert.Throws<ArgumentException>(() => Enlaces("https://enviaya.example").Absoluto(ruta));
    }

    // ---------- Avisos al destinatario ----------

    private sealed class ColaPrueba : IColaCorreos
    {
        public List<MensajeCorreo> Mensajes { get; } = [];
        public bool Encolar(MensajeCorreo mensaje) { Mensajes.Add(mensaje); return true; }
    }

    private static (NotificadorEnvios Notificador, ColaPrueba Cola) Notificador()
    {
        var cola = new ColaPrueba();
        return (new NotificadorEnvios(cola, Enlaces("https://enviaya.example"), NullLogger<NotificadorEnvios>.Instance), cola);
    }

    [Fact]
    public void Aviso_SiNoSePuedeArmarElEnlace_NoRompeElCambioDeEstado()
    {
        var cola = new ColaPrueba();
        var sinBase = new EnlacesPublicos(new ConfigurationBuilder().Build(), new HttpContextAccessor()); // ni UrlPublica ni petición
        var notificador = new NotificadorEnvios(cola, sinBase, NullLogger<NotificadorEnvios>.Instance);

        var error = Record.Exception(() => notificador.EstadoCambiado(EnvioDePrueba(EstadoEnvio.EnReparto)));

        Assert.Null(error);
        Assert.Empty(cola.Mensajes);
    }

    [Fact]
    public void Aviso_EnReparto_LlevaElEnlaceDeRastreo()
    {
        var (notificador, cola) = Notificador();

        notificador.EstadoCambiado(EnvioDePrueba(EstadoEnvio.EnReparto));

        var correo = Assert.Single(cola.Mensajes);
        Assert.Equal("lucia@correo.example", correo.Para);
        Assert.Equal("Tu envío EY-2026-000007 está en camino", correo.Asunto);
        Assert.Contains("https://enviaya.example/rastreo/EY-2026-000007", correo.Html);
        Assert.Contains("https://enviaya.example/rastreo/EY-2026-000007", correo.Texto);
    }

    [Fact]
    public void Aviso_Entregado_DiceQuienRecibioYCuandoEnHoraDeLima_ConHtmlEscapado()
    {
        var (notificador, cola) = Notificador();
        var envio = EnvioDePrueba(EstadoEnvio.Entregado);
        envio.FechaEntrega = BaseDatosPrueba.Ahora.UtcDateTime; // 15:00 UTC = 10:00 en Lima
        envio.RecibidoPor = "<b>Rosa</b>";

        notificador.EstadoCambiado(envio);

        var correo = Assert.Single(cola.Mensajes);
        Assert.Contains("02/12/2026 a las 10:00", correo.Html);
        Assert.Contains("&lt;b&gt;Rosa&lt;/b&gt;", correo.Html);
        Assert.DoesNotContain("<b>Rosa</b>", correo.Html);
    }

    [Theory]
    [InlineData(EstadoEnvio.Recogido)]
    [InlineData(EstadoEnvio.EnTransito)]
    [InlineData(EstadoEnvio.Incidencia)]
    public void Aviso_OtrosEstados_NoMandanCorreo(EstadoEnvio estado)
    {
        var (notificador, cola) = Notificador();

        notificador.EstadoCambiado(EnvioDePrueba(estado));

        Assert.Empty(cola.Mensajes);
    }

    [Fact]
    public void Aviso_SinCorreoDelDestinatario_NoMandaNada()
    {
        var (notificador, cola) = Notificador();
        var envio = EnvioDePrueba(EstadoEnvio.EnReparto);
        envio.DestinatarioEmail = null;

        notificador.EstadoCambiado(envio);

        Assert.Empty(cola.Mensajes);
    }

    [Fact]
    public async Task CambiarEstado_AvisaSoloLosCambiosQueSeGuardaron()
    {
        await using var db = bd.CrearContexto();
        var servicio = bd.CrearEnvioService(db);
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var id = (await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador)).Valor!.Id;

        Assert.True((await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Recogido), operador)).Exito);
        Assert.False((await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, "Ana"), operador)).Exito); // salto inválido

        Assert.Equal([(id, EstadoEnvio.Recogido)], bd.Notificador.Avisos);
    }
}
