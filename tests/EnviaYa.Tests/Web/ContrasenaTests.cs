using System.Net;
using System.Text.RegularExpressions;
using EnviaYa.Core.Comun;
using EnviaYa.Web.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnviaYa.Tests.Web;

/// <summary>
/// Recuperación y cambio de contraseña de punta a punta (correo incluido) y captcha en el login.
/// </summary>
public sealed partial class ContrasenaTests(FabricaWeb fabrica) : IClassFixture<FabricaWeb>
{
    private const string Nueva = "Nueva#2027";

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenAntiforgery();

    [GeneratedRegex(@"https?://\S+/Cuenta/RestablecerContrasena\S+")]
    private static partial Regex EnlaceRestablecer();

    [GeneratedRegex("name=\"(Id|Token)\"[^>]*value=\"([^\"]*)\"")]
    private static partial Regex CamposOcultos();

    private static HttpClient NuevoCliente(WebApplicationFactory<Program> f) =>
        f.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> TokenDeAsync(HttpClient cliente, string url)
    {
        var m = TokenAntiforgery().Match(await cliente.GetStringAsync(url));
        Assert.True(m.Success, $"No se encontró el token anti-CSRF en {url}");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente, string urlFormulario, string urlPost, Dictionary<string, string> campos)
    {
        campos["__RequestVerificationToken"] = await TokenDeAsync(cliente, urlFormulario);
        return await cliente.PostAsync(urlPost, new FormUrlEncodedContent(campos));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient cliente, string email, string contrasena) =>
        PostAsync(cliente, "/Cuenta/Login", "/Cuenta/Login", new() { ["Email"] = email, ["Contrasena"] = contrasena });

    private static Task<HttpResponseMessage> PedirEnlaceAsync(HttpClient cliente, string email) =>
        PostAsync(cliente, "/Cuenta/OlvideContrasena", "/Cuenta/OlvideContrasena", new() { ["Email"] = email });

    /// <summary>Pide el enlace y devuelve la ruta relativa que llegó por correo.</summary>
    private async Task<string> EnlaceDelCorreoAsync(string email)
    {
        var respuesta = await PedirEnlaceAsync(NuevoCliente(fabrica), email);
        Assert.Equal("/Cuenta/OlvideContrasenaEnviado", respuesta.Headers.Location?.OriginalString);

        var correo = await fabrica.Buzon.EsperarAsync(email, "Restablece tu contraseña");
        var enlace = EnlaceRestablecer().Match(correo.Texto);
        Assert.True(enlace.Success, "El correo no trae el enlace");
        return new Uri(enlace.Value).PathAndQuery;
    }

    private static async Task<HttpResponseMessage> RestablecerAsync(HttpClient cliente, string enlace, string contrasena, string? confirmacion = null)
    {
        var html = await cliente.GetStringAsync(enlace);
        var campos = CamposOcultos().Matches(html).ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value));
        campos["Contrasena"] = contrasena;
        campos["Confirmacion"] = confirmacion ?? contrasena;
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(TokenAntiforgery().Match(html).Groups[1].Value);
        return await cliente.PostAsync("/Cuenta/RestablecerContrasena", new FormUrlEncodedContent(campos));
    }

    [Fact]
    public async Task Restablecer_FlujoCompleto_PorCorreo()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);
        var enlace = await EnlaceDelCorreoAsync(email);
        var cliente = NuevoCliente(fabrica);

        var restablecido = await RestablecerAsync(cliente, enlace, Nueva);

        Assert.Equal(HttpStatusCode.Redirect, restablecido.StatusCode);
        Assert.Equal("/Cuenta/Login", restablecido.Headers.Location?.OriginalString);
        Assert.Equal("/Panel", (await LoginAsync(NuevoCliente(fabrica), email, Nueva)).Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NuevoCliente(fabrica), email, FabricaWeb.ContrasenaPrueba)).StatusCode);
        await fabrica.Buzon.EsperarAsync(email, "Tu contraseña de EnvíaYa cambió"); // aviso de seguridad
    }

    [Fact]
    public async Task Restablecer_EnlaceUsado_YaNoSirve()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);
        var enlace = await EnlaceDelCorreoAsync(email);
        await RestablecerAsync(NuevoCliente(fabrica), enlace, Nueva);

        var otraVez = await NuevoCliente(fabrica).GetStringAsync(enlace);

        Assert.Contains("Este enlace ya no sirve", otraVez); // un solo uso: el security stamp cambió
    }

    [Fact]
    public async Task Restablecer_TokenAlterado_EsInvalido()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);
        var enlace = await EnlaceDelCorreoAsync(email);

        var html = await NuevoCliente(fabrica).GetStringAsync(enlace[..^4] + "AAAA");

        Assert.Contains("Este enlace ya no sirve", html);
    }

    [Fact]
    public async Task Restablecer_ContrasenaDebil_MuestraErrorEnEspanol()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);
        var enlace = await EnlaceDelCorreoAsync(email);

        var respuesta = await RestablecerAsync(NuevoCliente(fabrica), enlace, "sinnumeros");
        var html = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        // Todos los requisitos que faltan, no solo el primero.
        Assert.Contains("La contraseña debe tener al menos un número.", html);
        Assert.Contains("La contraseña debe tener al menos una mayúscula.", html);
    }

    [Fact]
    public async Task OlvideContrasena_CorreoSinCuenta_MismaRespuestaYSinCorreo()
    {
        const string email = "nadie-registrado@enviaya.example";

        var respuesta = await PedirEnlaceAsync(NuevoCliente(fabrica), email);
        await Task.Delay(200); // margen para el trabajador en segundo plano

        Assert.Equal("/Cuenta/OlvideContrasenaEnviado", respuesta.Headers.Location?.OriginalString);
        Assert.Empty(fabrica.Buzon.Para(email));
    }

    [Fact]
    public async Task CambiarContrasena_ExigeLaActualCorrecta()
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Repartidor);
        var cliente = NuevoCliente(fabrica);
        await LoginAsync(cliente, email, FabricaWeb.ContrasenaPrueba);

        var mala = await PostAsync(cliente, "/Cuenta/CambiarContrasena", "/Cuenta/CambiarContrasena",
            new() { ["Actual"] = "Equivocada#1", ["Nueva"] = Nueva, ["Confirmacion"] = Nueva });
        var buena = await PostAsync(cliente, "/Cuenta/CambiarContrasena", "/Cuenta/CambiarContrasena",
            new() { ["Actual"] = FabricaWeb.ContrasenaPrueba, ["Nueva"] = Nueva, ["Confirmacion"] = Nueva });

        Assert.Contains("La contraseña actual no es correcta.", await mala.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, buena.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(NuevoCliente(fabrica), email, Nueva)).StatusCode);
    }

    [Fact]
    public async Task CuentaDemo_ConBloqueoActivo_NiCambiaDeContrasenaNiRecibeEnlace()
    {
        // Como en la demo pública: todos comparten las mismas cuentas.
        await using var demo = fabrica.WithWebHostBuilder(b => b.UseSetting("DatosDemo:BloquearContrasenas", "true"));
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador, "operador@enviaya.example");
        var cliente = NuevoCliente(demo);
        await LoginAsync(cliente, email, FabricaWeb.ContrasenaPrueba);

        var cambio = await PostAsync(cliente, "/Cuenta/CambiarContrasena", "/Cuenta/CambiarContrasena",
            new() { ["Actual"] = FabricaWeb.ContrasenaPrueba, ["Nueva"] = Nueva, ["Confirmacion"] = Nueva });
        var pedido = await PedirEnlaceAsync(NuevoCliente(demo), email);

        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.Contains("cuenta de demostración compartida", await cambio.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(NuevoCliente(demo), email, FabricaWeb.ContrasenaPrueba)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, pedido.StatusCode); // la misma respuesta de siempre…
        await Task.Delay(300);
        Assert.Empty(fabrica.Buzon.Para(email));                   // …pero no sale ningún enlace
    }

    [Fact]
    public async Task CambiarContrasena_SinSesion_PideLogin()
    {
        var respuesta = await NuevoCliente(fabrica).GetAsync("/Cuenta/CambiarContrasena");

        Assert.Contains("/Cuenta/Login", respuesta.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.OK)]       // vuelve al formulario con el error
    [InlineData(true, HttpStatusCode.Redirect)]  // entra
    public async Task Login_ConCaptchaHabilitado_SoloPasaSiSeVerifica(bool captchaValido, HttpStatusCode esperado)
    {
        var email = await fabrica.CrearEmpleadoAsync(RolesSistema.Operador);
        using var conCaptcha = fabrica.WithWebHostBuilder(b =>
        {
            b.UseSetting("Turnstile:Habilitado", "true");
            b.UseSetting("Turnstile:SiteKey", "clave-sitio-prueba");
            b.UseSetting("Turnstile:SecretKey", "clave-secreta-prueba");
            b.ConfigureServices(s =>
            {
                s.RemoveAll<IVerificadorCaptcha>();
                s.AddSingleton<IVerificadorCaptcha>(new VerificadorFijo(captchaValido));
            });
        });
        var cliente = NuevoCliente(conCaptcha);

        var formulario = await cliente.GetStringAsync("/Cuenta/Login");
        var respuesta = await LoginAsync(cliente, email, FabricaWeb.ContrasenaPrueba);

        Assert.Contains("data-sitekey=\"clave-sitio-prueba\"", formulario);
        Assert.Equal(esperado, respuesta.StatusCode);
        if (!captchaValido)
        {
            Assert.Contains(ValidarCaptchaAttribute.Mensaje, await respuesta.Content.ReadAsStringAsync());
        }
    }

    private sealed class VerificadorFijo(bool resultado) : IVerificadorCaptcha
    {
        public Task<bool> VerificarAsync(string? respuesta, string? ip, CancellationToken ct = default) => Task.FromResult(resultado);
    }
}
