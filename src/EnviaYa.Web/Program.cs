using EnviaYa.Core.Entidades;
using EnviaYa.Infrastructure;
using EnviaYa.Infrastructure.Datos;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// ---- Servicios (equivale a lo que en .NET Framework se hacía en Global.asax / Startup) ----

var cadenaConexion = builder.Configuration.GetConnectionString("EnviaYa")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'ConnectionStrings:EnviaYa'.");
builder.Services.AddInfraestructura(cadenaConexion);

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
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Cuenta/Login";
    o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    o.Cookie.Name = "EnviaYa.Auth";
    o.Cookie.HttpOnly = true;
    o.SlidingExpiration = true;
});

builder.Services.AddControllersWithViews();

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

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
