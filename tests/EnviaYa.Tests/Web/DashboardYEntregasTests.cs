using System.Net;
using System.Text.RegularExpressions;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnviaYa.Tests.Web;

/// <summary>
/// Fase 6 por HTTP: el dashboard de gestión (/Panel) y la vista móvil del repartidor (/MisEntregas),
/// con sesión real, autorización por rol, token anti-CSRF y verificación en la base.
/// </summary>
public sealed partial class DashboardYEntregasTests(FabricaWeb fabrica) : IClassFixture<FabricaWeb>
{
    private HttpClient NuevoCliente() =>
        fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenAntiforgery();

    private static async Task<string> TokenDeAsync(HttpClient cliente, string url)
    {
        var m = TokenAntiforgery().Match(await cliente.GetStringAsync(url));
        Assert.True(m.Success, $"No se encontró el token anti-CSRF en {url}");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private async Task<(HttpClient Cliente, HttpResponseMessage Login)> IniciarSesionAsync(string email)
    {
        var cliente = NuevoCliente();
        var token = await TokenDeAsync(cliente, "/Cuenta/Login");
        var login = await cliente.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Contrasena"] = FabricaWeb.ContrasenaPrueba,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (cliente, login);
    }

    private async Task<HttpClient> ClienteAsync(string rol) =>
        (await IniciarSesionAsync(await fabrica.CrearEmpleadoAsync(rol))).Cliente;

    private static string Destino(HttpResponseMessage r) => r.Headers.Location?.OriginalString ?? "";

    private static async Task<HttpResponseMessage> MarcarAsync(HttpClient cliente, Dictionary<string, string> campos)
    {
        campos["__RequestVerificationToken"] = await TokenDeAsync(cliente, "/MisEntregas");
        return await cliente.PostAsync("/MisEntregas/Marcar", new FormUrlEncodedContent(campos));
    }

    // ---------- Panel ----------

    [Fact]
    public async Task Panel_Operador_MuestraCifrasYDatosDeGraficos()
    {
        var cliente = await ClienteAsync(RolesSistema.Operador);

        var respuesta = await cliente.GetAsync("/Panel");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("Resumen del día", html);
        Assert.Contains("<script type=\"application/json\" id=\"datos-panel\">", html);
        Assert.Contains("integrity=\"sha256-", html); // Chart.js con SRI
        Assert.Contains("Ver datos en tabla", html);  // alternativa accesible de cada gráfico
    }

    [Fact]
    public async Task Panel_PeriodoNoOfrecido_UsaCatorceDias()
    {
        var cliente = await ClienteAsync(RolesSistema.Admin);

        var html = await cliente.GetStringAsync("/Panel?dias=100000");

        Assert.Matches("aria-current=\"true\"[^>]*>14 días<", html);
    }

    [Fact]
    public async Task Panel_Repartidor_AccesoDenegado()
    {
        var cliente = await ClienteAsync(RolesSistema.Repartidor);

        var respuesta = await cliente.GetAsync("/Panel");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", Destino(respuesta));
    }

    // ---------- Mis entregas ----------

    [Fact]
    public async Task Login_Repartidor_LlegaAMisEntregas()
    {
        var (_, login) = await IniciarSesionAsync(await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor));

        Assert.Equal("/MisEntregas", Destino(login));
    }

    [Fact]
    public async Task MisEntregas_Gestor_AccesoDenegado()
    {
        var cliente = await ClienteAsync(RolesSistema.Operador);

        var respuesta = await cliente.GetAsync("/MisEntregas");

        Assert.Contains("/Cuenta/AccesoDenegado", Destino(respuesta));
    }

    [Fact]
    public async Task MisEntregas_MuestraSoloLosEnviosDelRepartidor()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var otro = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var mio = await fabrica.CrearEnvioAsignadoAsync(yo);
        var pendiente = await fabrica.CrearEnvioAsignadoAsync(yo, EstadoEnvio.EnTransito);
        var ajeno = await fabrica.CrearEnvioAsignadoAsync(otro);
        var (cliente, _) = await IniciarSesionAsync(yo);

        var html = await cliente.GetStringAsync("/MisEntregas");

        Assert.Contains(mio.Codigo, html);
        Assert.Contains(pendiente.Codigo, html);
        Assert.DoesNotContain(ajeno.Codigo, html);
        Assert.Contains("En reparto ahora", html);
        Assert.Contains("Pendientes", html);
    }

    [Fact]
    public async Task Marcar_EntregadoConNombre_GuardaQuienRecibio()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var envio = await fabrica.CrearEnvioAsignadoAsync(yo);
        var (cliente, _) = await IniciarSesionAsync(yo);

        var respuesta = await MarcarAsync(cliente, new()
        {
            ["Id"] = envio.Id.ToString(),
            ["Estado"] = nameof(EstadoEnvio.Entregado),
            ["RecibidoPor"] = "  Rosa Quispe  "
        });

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.EndsWith($"#envio-{envio.Id}", Destino(respuesta)); // vuelve a la tarjeta
        var guardado = await fabrica.LeerEnvioAsync(envio.Id);
        Assert.Equal(EstadoEnvio.Entregado, guardado.Estado);
        Assert.Equal("Rosa Quispe", guardado.RecibidoPor);
        Assert.Contains("Entrega registrada", await cliente.GetStringAsync("/MisEntregas"));
    }

    [Fact]
    public async Task Marcar_Entregado_AvisaAlDestinatarioPorCorreo()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var destinatario = $"cliente-{Guid.NewGuid():N}@correo.example";
        var envio = await fabrica.CrearEnvioAsignadoAsync(yo, emailDestinatario: destinatario);
        var (cliente, _) = await IniciarSesionAsync(yo);

        await MarcarAsync(cliente, new()
        {
            ["Id"] = envio.Id.ToString(),
            ["Estado"] = nameof(EstadoEnvio.Entregado),
            ["RecibidoPor"] = "Rosa Quispe"
        });

        // Llegan los dos avisos: al salir a reparto (lo hizo el operador) y al entregarse.
        await fabrica.Buzon.EsperarAsync(destinatario, "está en camino");
        var entregado = await fabrica.Buzon.EsperarAsync(destinatario, "fue entregado");
        Assert.Contains("Rosa Quispe", entregado.Texto);
        Assert.Contains($"{FabricaWeb.UrlPublica}/rastreo/{envio.Codigo}", entregado.Texto); // URL absoluta, no relativa
    }

    [Fact]
    public async Task Marcar_EntregadoSinNombre_NoCambiaElEstado()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var envio = await fabrica.CrearEnvioAsignadoAsync(yo);
        var (cliente, _) = await IniciarSesionAsync(yo);

        await MarcarAsync(cliente, new() { ["Id"] = envio.Id.ToString(), ["Estado"] = nameof(EstadoEnvio.Entregado) });

        Assert.Equal(EstadoEnvio.EnReparto, (await fabrica.LeerEnvioAsync(envio.Id)).Estado);
        Assert.Contains("Indica el nombre de quien recibe", await cliente.GetStringAsync("/MisEntregas"));
    }

    [Fact]
    public async Task Marcar_IncidenciaSinMotivo_SeRechaza_ConMotivo_SeRegistra()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var envio = await fabrica.CrearEnvioAsignadoAsync(yo);
        var (cliente, _) = await IniciarSesionAsync(yo);
        var campos = () => new Dictionary<string, string> { ["Id"] = envio.Id.ToString(), ["Estado"] = nameof(EstadoEnvio.Incidencia) };

        await MarcarAsync(cliente, campos());
        Assert.Equal(EstadoEnvio.EnReparto, (await fabrica.LeerEnvioAsync(envio.Id)).Estado);

        var conMotivo = campos();
        conMotivo["Motivo"] = "Destinatario ausente";
        conMotivo["Detalle"] = "Nadie en casa a las 3 p. m.";
        await MarcarAsync(cliente, conMotivo);

        var guardado = await fabrica.LeerEnvioAsync(envio.Id);
        Assert.Equal(EstadoEnvio.Incidencia, guardado.Estado);
        Assert.Equal("Destinatario ausente: Nadie en casa a las 3 p. m.", guardado.Eventos.OrderBy(e => e.Id).Last().Descripcion);
    }

    [Fact]
    public async Task Marcar_EnvioDeOtroRepartidor_NoExiste()
    {
        var yo = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var otro = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        await fabrica.CrearEnvioAsignadoAsync(yo); // para que la página tenga formularios con token
        var ajeno = await fabrica.CrearEnvioAsignadoAsync(otro);
        var (cliente, _) = await IniciarSesionAsync(yo);

        var respuesta = await MarcarAsync(cliente, new()
        {
            ["Id"] = ajeno.Id.ToString(),
            ["Estado"] = nameof(EstadoEnvio.Entregado),
            ["RecibidoPor"] = "Alguien"
        });

        // 404 y no 403: no se revela que ese envío existe.
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(EstadoEnvio.EnReparto, (await fabrica.LeerEnvioAsync(ajeno.Id)).Estado);
    }

    // ---------- Texto de la incidencia ----------

    [Theory]
    [InlineData("Destinatario ausente", null, "Destinatario ausente")]
    [InlineData("Destinatario ausente", "  Tocó 3 veces ", "Destinatario ausente: Tocó 3 veces")]
    [InlineData("Otro", "Perro bravo en la puerta", "Perro bravo en la puerta")]
    [InlineData(null, "Sin motivo elegido", "Sin motivo elegido")]
    [InlineData("Motivo inventado", null, null)] // solo se aceptan los motivos de la lista
    [InlineData("Otro", "   ", null)]
    public void DescripcionIncidencia_CombinaMotivoYDetalle(string? motivo, string? detalle, string? esperado)
    {
        var modelo = new MarcarEntregaViewModel { Motivo = motivo, Detalle = detalle };

        Assert.Equal(esperado, modelo.DescripcionIncidencia());
    }
}
