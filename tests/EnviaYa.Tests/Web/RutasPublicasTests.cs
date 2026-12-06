using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnviaYa.Tests.Servicios;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnviaYa.Tests.Web;

/// <summary>Pruebas de integración: peticiones HTTP reales contra la app en memoria.</summary>
public sealed class RutasPublicasTests(FabricaWeb fabrica) : IClassFixture<FabricaWeb>
{
    private readonly HttpClient cliente = fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Salud_ConLaBaseDisponible_RespondeHealthy()
    {
        var respuesta = await cliente.GetAsync("/salud");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Healthy", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Landing_MuestraLasTarifasDeLaBase()
    {
        var html = await cliente.GetStringAsync("/");

        Assert.Contains("S/ 10.00", html);    // tarifa base Estándar más barata (zona Centro)
        Assert.Contains("Jesús María", html); // distritos desde la base, sin entidades HTML
    }

    [Fact]
    public async Task Rastreo_CodigoExistente_MuestraElEnvioSinDatosPersonales()
    {
        var codigo = await fabrica.CrearEnvioAsync();

        var respuesta = await cliente.GetAsync($"/rastreo/{codigo}");
        var html = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(codigo, html);
        Assert.Contains("Jesús María", html);
        var datos = BaseDatosPrueba.DatosValidos();
        Assert.DoesNotContain(datos.DestinatarioTelefono, html);
        Assert.DoesNotContain(datos.DireccionDestino, html);
        Assert.DoesNotContain(datos.DestinatarioNombre, html);
    }

    [Fact]
    public async Task Rastreo_CodigoInexistente_Responde404ConMensaje()
    {
        var respuesta = await cliente.GetAsync("/rastreo/EY-2026-999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No encontramos el envío", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Buscador_SinJavaScript_RedirigeALaUrlLimpia()
    {
        var respuesta = await cliente.GetAsync("/rastreo?codigo=%20ey-2026-000001%20");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal("/rastreo/EY-2026-000001", respuesta.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Api_CodigoExistente_DevuelveJsonConFechasUtc()
    {
        var codigo = await fabrica.CrearEnvioAsync();

        var json = await cliente.GetFromJsonAsync<JsonElement>($"/api/rastreo/{codigo.ToLowerInvariant()}");

        Assert.Equal(codigo, json.GetProperty("codigo").GetString());
        Assert.Equal("Registrado", json.GetProperty("estado").GetString());
        Assert.EndsWith("Z", json.GetProperty("fechaRegistro").GetString()); // UTC explícito
        Assert.Equal(1, json.GetProperty("eventos").GetArrayLength());
        Assert.False(json.TryGetProperty("destinatarioTelefono", out _));
    }

    [Fact]
    public async Task Api_CodigoInexistente_Devuelve404ProblemDetails()
    {
        var respuesta = await cliente.GetAsync("/api/rastreo/EY-2026-999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task RutaInexistente_MuestraPagina404DelSitio()
    {
        var respuesta = await cliente.GetAsync("/esta-pagina-no-existe");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No encontramos esta página", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Respuestas_IncluyenCabecerasDeSeguridad()
    {
        var respuesta = await cliente.GetAsync("/");

        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", respuesta.Headers.GetValues("X-Frame-Options").Single());
    }
}
