using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using EnviaYa.Core.Comun;
using EnviaYa.Web.Presentacion;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnviaYa.Tests.Web;

/// <summary>
/// Flujo real del panel por HTTP: login con Identity, autorización por rol,
/// token anti-CSRF, registro de envío y API de cotización.
/// </summary>
public sealed partial class PanelEnviosTests(FabricaWeb fabrica) : IClassFixture<FabricaWeb>
{
    private HttpClient NuevoCliente() =>
        fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenAntiforgery();

    private static async Task<string> TokenDeAsync(HttpClient cliente, string url)
    {
        var html = await cliente.GetStringAsync(url);
        var m = TokenAntiforgery().Match(html);
        Assert.True(m.Success, $"No se encontró el token anti-CSRF en {url}");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient cliente, string email, string contrasena, string? returnUrl = null)
    {
        var token = await TokenDeAsync(cliente, "/Cuenta/Login");
        var campos = new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Contrasena"] = contrasena,
            ["__RequestVerificationToken"] = token
        };
        if (returnUrl is not null) campos["ReturnUrl"] = returnUrl;
        return await cliente.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(campos));
    }

    private async Task<HttpClient> ClienteConSesionAsync(string rol)
    {
        var cliente = NuevoCliente();
        var respuesta = await LoginAsync(cliente, await fabrica.CrearEmpleadoAsync(rol), FabricaWeb.ContrasenaPrueba);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return cliente;
    }

    private static string Destino(HttpResponseMessage r) => r.Headers.Location?.OriginalString ?? "";

    [Fact]
    public async Task Envios_SinSesion_RedirigeAlLogin()
    {
        var respuesta = await NuevoCliente().GetAsync("/Envios");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/Login?ReturnUrl=%2FEnvios", Destino(respuesta));
    }

    [Fact]
    public async Task Login_Operador_LlegaAlPanel_YPuedeVerEnvios()
    {
        var cliente = NuevoCliente();

        var login = await LoginAsync(cliente, await fabrica.CrearEmpleadoAsync(RolesSistema.Operador), FabricaWeb.ContrasenaPrueba);
        var lista = await cliente.GetAsync("/Envios");

        Assert.Equal("/Panel", Destino(login)); // los gestores aterrizan en el dashboard
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Contains("Registrar envío", await lista.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_ContrasenaIncorrecta_MuestraMensajeGenerico()
    {
        var respuesta = await LoginAsync(NuevoCliente(), await fabrica.CrearEmpleadoAsync(RolesSistema.Operador), "Equivocada#1");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Correo o contraseña incorrectos.", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_ReturnUrlExterno_SeIgnora()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);

        var respuesta = await LoginAsync(NuevoCliente(), email, FabricaWeb.ContrasenaPrueba, "https://sitio-malicioso.example/robar");

        Assert.Equal("/Panel", Destino(respuesta)); // no hay "open redirect"
    }

    // ---------- Guía en PDF y QR ----------

    [Fact]
    public async Task Guia_Gestor_DescargaElPdfParaVerEImprimir()
    {
        var envio = await fabrica.CrearEnvioAsignadoAsync(await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor));
        var cliente = await ClienteConSesionAsync(RolesSistema.Operador);

        var respuesta = await cliente.GetAsync($"/Envios/Guia/{envio.Id}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", respuesta.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains($"guia-{envio.Codigo}.pdf", respuesta.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await respuesta.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task Guia_EnvioInexistente_404()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Admin);

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/Envios/Guia/999999")).StatusCode);
    }

    [Fact]
    public async Task Guia_Repartidor_AccesoDenegado()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Repartidor);

        var respuesta = await cliente.GetAsync("/Envios/Guia/1");

        Assert.Contains("/Cuenta/AccesoDenegado", Destino(respuesta));
    }

    [Fact]
    public async Task Detalle_MuestraQrYBotonDeGuia()
    {
        var envio = await fabrica.CrearEnvioAsignadoAsync(await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor));
        var cliente = await ClienteConSesionAsync(RolesSistema.Operador);

        var html = await cliente.GetStringAsync($"/Envios/Detalle/{envio.Id}");

        Assert.Contains("class=\"qr-envio", html);
        Assert.Contains("<svg", html);
        Assert.Contains($"href=\"/Envios/Guia/{envio.Id}\"", html);
    }

    [Fact]
    public async Task Repartidor_NoEntraAlPanelDeGestion()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Repartidor);

        var respuesta = await cliente.GetAsync("/Envios");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", Destino(respuesta));
    }

    [Fact]
    public async Task Crear_ConDatosValidos_RegistraYMuestraElDetalle()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Operador);
        var token = await TokenDeAsync(cliente, "/Envios/Crear");

        var respuesta = await cliente.PostAsync("/Envios/Crear", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["RemitenteNombre"] = "Tienda Demo",
            ["RemitenteTelefono"] = "911111111",
            ["DestinatarioNombre"] = "Lucía Ramos",
            ["DestinatarioTelefono"] = "933333333",
            ["DireccionDestino"] = "Jr. Huiracocha 1234",
            ["DistritoId"] = "2",
            ["PesoKg"] = "2.5",
            ["TipoServicio"] = "Estandar",
            ["__RequestVerificationToken"] = token
        }));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var detalle = await cliente.GetStringAsync(Destino(respuesta));
        Assert.Contains("Lucía Ramos", detalle);
        Assert.Contains("S/ 14.00", detalle); // costo calculado en el servidor
        Assert.Matches(@"EY-2026-\d{6}", detalle);
    }

    [Fact]
    public async Task Crear_DatosInvalidos_VuelveAlFormularioConErrores()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Operador);
        var token = await TokenDeAsync(cliente, "/Envios/Crear");

        var respuesta = await cliente.PostAsync("/Envios/Crear", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["RemitenteNombre"] = "Tienda Demo",
            ["RemitenteTelefono"] = "123",
            ["PesoKg"] = "80",
            ["__RequestVerificationToken"] = token
        }));

        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("El peso debe estar entre 0.1 y 50 kg.", html);
        Assert.Contains("Elige el distrito de destino.", html);
    }

    [Fact]
    public async Task Post_SinTokenAntiCsrf_EsRechazado()
    {
        var cliente = await ClienteConSesionAsync(RolesSistema.Operador);

        var respuesta = await cliente.PostAsync("/Envios/Crear", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["RemitenteNombre"] = "Ataque CSRF"
        }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Exportar_DevuelveCsv()
    {
        await fabrica.CrearEnvioAsync();
        var cliente = await ClienteConSesionAsync(RolesSistema.Admin);

        var respuesta = await cliente.GetAsync("/Envios/Exportar");
        var csv = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal("text/csv", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Código,Registrado,Destinatario", csv.TrimStart('﻿'));
        Assert.Contains("Cliente Demo", csv);
    }

    [Fact]
    public async Task ApiTarifas_CalculaCostoYFechaEstimada()
    {
        var json = await NuevoCliente().GetFromJsonAsync<JsonElement>("/api/tarifas/calcular?distritoId=2&servicio=Estandar&pesoKg=2.5");

        Assert.Equal(14.00m, json.GetProperty("costo").GetDecimal());
        Assert.Equal("2026-12-04", json.GetProperty("fechaEntregaEstimada").GetString());
        Assert.Equal("Jesús María", json.GetProperty("distrito").GetString());
    }

    [Theory]
    [InlineData("distritoId=2&servicio=Estandar&pesoKg=80")]  // peso fuera de rango
    [InlineData("distritoId=0&servicio=Estandar&pesoKg=2")]   // sin distrito
    [InlineData("distritoId=999&servicio=Express&pesoKg=2")]  // distrito inexistente
    public async Task ApiTarifas_DatosInvalidos_Devuelve400ProblemDetails(string consulta)
    {
        var respuesta = await NuevoCliente().GetAsync($"/api/tarifas/calcular?{consulta}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+51 999", "'+51 999")]
    [InlineData("Pérez, Ana", "\"Pérez, Ana\"")]
    [InlineData("Normal", "Normal")]
    public void Csv_EscapaComasComillasYFormulas(string valor, string esperado) =>
        Assert.Equal(esperado, CsvEnvios.Celda(valor));
}
