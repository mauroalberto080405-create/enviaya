using System.Net;
using System.Text;
using EnviaYa.Infrastructure.Correo;
using EnviaYa.Web.Seguridad;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnviaYa.Tests.Servicios;

/// <summary>Piezas sueltas de la Fase 5: plantillas, configuración de correo y verificador de Turnstile.</summary>
public sealed class CorreoYCaptchaTests
{
    [Fact]
    public void Plantilla_EscapaElHtmlDelNombre()
    {
        var m = PlantillasCorreo.RestablecerContrasena("a@b.pe", "<script>alert(1)</script>", "https://x.pe/r?t=1&u=2", TimeSpan.FromHours(1));

        Assert.DoesNotContain("<script>", m.Html);
        Assert.Contains("&lt;script&gt;", m.Html);
        Assert.Contains("&amp;u=2", m.Html);         // el enlace también va codificado dentro del HTML
        Assert.Contains("https://x.pe/r?t=1&u=2", m.Texto);
        Assert.Contains("60 minutos", m.Texto);
    }

    [Theory]
    [InlineData("lucia.ramos@correo.pe", "l***@correo.pe")]
    [InlineData("sin-arroba", "***")]
    public void Enmascarar_OcultaLaDireccion(string email, string esperado) =>
        Assert.Equal(esperado, ColaCorreos.Enmascarar(email));

    [Fact]
    public void OpcionesSmtp_SinContrasena_SonInvalidas()
    {
        var o = new OpcionesCorreo { Modo = ModoCorreo.Smtp, Smtp = { Usuario = "cuenta@gmail.com" } };

        Assert.Contains(o.Errores(), e => e.Contains("Contrasena"));
        Assert.Empty(new OpcionesCorreo().Errores()); // modo carpeta no necesita credenciales
    }

    private static (ServicioTurnstile Servicio, Respondedor Http) Turnstile(Func<HttpResponseMessage> responder)
    {
        var http = new Respondedor(responder);
        var opciones = Options.Create(new OpcionesTurnstile { Habilitado = true, SiteKey = "s", SecretKey = "secreto" });
        return (new ServicioTurnstile(new HttpClient(http), opciones, NullLogger<ServicioTurnstile>.Instance), http);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Turnstile_RespuestaValida_EnviaSecretoYDevuelveTrue()
    {
        var (servicio, http) = Turnstile(() => Json("""{"success":true,"error-codes":[]}"""));

        Assert.True(await servicio.VerificarAsync("respuesta-widget", "203.0.113.5"));
        Assert.Contains("secret=secreto", http.UltimoCuerpo);
        Assert.Contains("remoteip=203.0.113.5", http.UltimoCuerpo);
    }

    [Fact]
    public async Task Turnstile_Rechazada_DevuelveFalse()
    {
        var (servicio, _) = Turnstile(() => Json("""{"success":false,"error-codes":["invalid-input-response"]}"""));

        Assert.False(await servicio.VerificarAsync("respuesta-falsa", null));
    }

    [Fact]
    public async Task Turnstile_CloudflareCaido_NoDejaPasar()
    {
        var (servicio, _) = Turnstile(() => throw new HttpRequestException("sin red"));

        Assert.False(await servicio.VerificarAsync("respuesta", null));
    }

    [Fact]
    public async Task Turnstile_SinRespuesta_NiSiquieraLlamaACloudflare()
    {
        var (servicio, http) = Turnstile(() => Json("""{"success":true}"""));

        Assert.False(await servicio.VerificarAsync("", null));
        Assert.Equal(0, http.Llamadas);
    }

    private sealed class Respondedor(Func<HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Llamadas { get; private set; }
        public string UltimoCuerpo { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Llamadas++;
            UltimoCuerpo = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            return responder();
        }
    }
}
