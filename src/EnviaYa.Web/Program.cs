using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Web.Configuracion;
using EnviaYa.Web.Presentacion;
using EnviaYa.Web.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// ---- Servicios (equivale a lo que en .NET Framework se hacía en Global.asax / Startup) ----

var cadenaConexion = builder.Configuration.GetConnectionString("EnviaYa")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'ConnectionStrings:EnviaYa'.");
builder.Services.AddInfraestructura(cadenaConexion);
builder.Services.AddCorreo(builder.Configuration);
builder.Services.AddCaptcha(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IEnlacesPublicos, EnlacesPublicos>(); // URLs absolutas para correos, QR y PDF

// Las claves que cifran cookies y tokens se guardan en la base: así un reinicio o un nuevo
// despliegue no cierra todas las sesiones ni invalida los enlaces de contraseña ya enviados.
builder.Services.AddDataProtection()
    .SetApplicationName("EnviaYa")
    .PersistKeysToDbContext<EnviaYaDbContext>();

// /salud: para el monitor del hosting o el HEALTHCHECK del contenedor (incluye la conexión a la base).
builder.Services.AddHealthChecks().AddDbContextCheck<EnviaYaDbContext>("base-de-datos");

// Detrás de un proxy (Azure App Service en Linux, contenedores…) la app recibe HTTP y la IP del proxy.
// Con "App:DetrasDeProxy" se leen X-Forwarded-Proto/For: HTTPS correcto en los enlaces y límite por IP real.
var detrasDeProxy = builder.Configuration.GetValue<bool>("App:DetrasDeProxy");
if (detrasDeProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear(); // la red del proxy la controla el proveedor
        o.KnownProxies.Clear();
    });
}

builder.Services
    .AddIdentity<Usuario, IdentityRole>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        // Bloqueo tras 5 intentos fallidos durante 15 minutos.
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<EnviaYaDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<DescriptorErroresEs>()
    .AddClaimsPrincipalFactory<FabricaClaimsUsuario>();

// Enlace de "olvidé mi contraseña": vence en 1 hora.
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
// Cada 5 min se revisa el security stamp: tras cambiar la contraseña, las otras sesiones se cierran.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Cuenta/Login";
    o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    o.Cookie.Name = "EnviaYa.Auth";
    o.Cookie.HttpOnly = true;
    o.SlidingExpiration = true;
});

// Token anti-falsificación (CSRF) obligatorio en todo POST/PUT/DELETE, sin depender
// de acordarse de poner [ValidateAntiForgeryToken] en cada acción.
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddLimiteTasa();

// Razor escapa el HTML siempre (anti-XSS), pero por defecto también convierte tildes y eñes
// en entidades (&#xED;). Permitir todo Unicode mantiene la protección y deja el HTML legible.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

var app = builder.Build();

// ---- Base de datos: migraciones, roles y datos de demo ----

using (var scope = app.Services.CreateScope())
{
    var inicializador = scope.ServiceProvider.GetRequiredService<InicializadorDatos>();
    await inicializador.InicializarAsync(
        cargarDemo: app.Configuration.GetValue<bool>("DatosDemo:Habilitar"),
        contrasenaDemo: app.Configuration["DatosDemo:Contrasena"]);
}

// ---- Pipeline HTTP (middleware, en lugar de los módulos de System.Web) ----

if (detrasDeProxy)
{
    app.UseForwardedHeaders(); // primero: lo demás debe ver el esquema y la IP del cliente
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404, 403, 429… muestran una página con el diseño del sitio (si la respuesta no tiene cuerpo).
app.UseStatusCodePagesWithReExecute("/estado/{0}");

app.UseHttpsRedirection();

// Cabeceras de seguridad básicas para todas las respuestas.
app.Use(async (contexto, siguiente) =>
{
    var cabeceras = contexto.Response.Headers;
    cabeceras.XContentTypeOptions = "nosniff";
    cabeceras.XFrameOptions = "DENY";
    cabeceras["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await siguiente();
});

// Fechas, números y moneda en formato peruano (S/ 14.00, "02 dic 2026").
var peru = new CultureInfo("es-PE");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(peru),
    SupportedCultures = [peru],
    SupportedUICultures = [peru]
});

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/salud");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Permite que las pruebas de integración usen WebApplicationFactory<Program>.
public partial class Program;
