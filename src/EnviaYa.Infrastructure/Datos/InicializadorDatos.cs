using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Servicios;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnviaYa.Infrastructure.Datos;

/// <summary>
/// Se ejecuta al arrancar: aplica migraciones, crea los roles y, si está habilitado,
/// carga usuarios y envíos ficticios de demostración. Es idempotente: no duplica nada
/// si se ejecuta varias veces.
/// </summary>
public class InicializadorDatos(
    EnviaYaDbContext db,
    UserManager<Usuario> usuarios,
    RoleManager<IdentityRole> roles,
    ITarifaService tarifas,
    TimeProvider reloj,
    ILogger<InicializadorDatos> log)
{
    public const int CantidadEnviosDemo = 40;

    // Dominio reservado .example (RFC 2606): ningún correo de demo llega a una persona real.
    public static readonly (string Email, string Nombre, string Rol)[] EmpleadosDemo =
    [
        ("admin@enviaya.example", "Ana Torres", RolesSistema.Admin),
        ("operador@enviaya.example", "Luis Ramírez", RolesSistema.Operador),
        ("repartidor@enviaya.example", "Carlos Quispe", RolesSistema.Repartidor),
        ("repartidor2@enviaya.example", "Rosa Huamán", RolesSistema.Repartidor)
    ];

    public async Task InicializarAsync(bool cargarDemo, string? contrasenaDemo, CancellationToken ct = default)
    {
        if (db.Database.IsSqlServer())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            // Pruebas de integración (SQLite en memoria): las migraciones son específicas de SQL Server.
            await db.Database.EnsureCreatedAsync(ct);
        }
        await CrearRolesAsync();

        if (!cargarDemo)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(contrasenaDemo))
        {
            throw new InvalidOperationException("Configura DatosDemo:Contrasena para cargar los usuarios de demostración.");
        }

        var empleados = await CrearEmpleadosDemoAsync(contrasenaDemo);
        await CrearEnviosDemoAsync(empleados, ct);
    }

    private async Task CrearRolesAsync()
    {
        foreach (var rol in RolesSistema.Todos)
        {
            if (!await roles.RoleExistsAsync(rol))
            {
                Verificar(await roles.CreateAsync(new IdentityRole(rol)), $"crear el rol {rol}");
            }
        }
    }

    private async Task<Dictionary<string, List<Usuario>>> CrearEmpleadosDemoAsync(string contrasena)
    {
        var porRol = new Dictionary<string, List<Usuario>>();
        foreach (var (email, nombre, rol) in EmpleadosDemo)
        {
            var usuario = await usuarios.FindByEmailAsync(email);
            if (usuario is null)
            {
                usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, NombreCompleto = nombre };
                Verificar(await usuarios.CreateAsync(usuario, contrasena), $"crear el usuario {email}");
                Verificar(await usuarios.AddToRoleAsync(usuario, rol), $"asignar el rol {rol} a {email}");
            }

            if (!porRol.TryGetValue(rol, out var lista))
            {
                porRol[rol] = lista = [];
            }
            lista.Add(usuario);
        }
        return porRol;
    }

    private async Task CrearEnviosDemoAsync(Dictionary<string, List<Usuario>> empleados, CancellationToken ct)
    {
        if (await db.Envios.AnyAsync(ct))
        {
            return;
        }

        var rnd = new Random(2026); // semilla fija: la demo siempre se ve igual
        var operadorId = empleados[RolesSistema.Operador][0].Id;
        var repartidores = empleados[RolesSistema.Repartidor];
        var distritos = await db.Distritos.AsNoTracking().ToListAsync(ct);
        var tarifaPorClave = await db.Tarifas.AsNoTracking().ToDictionaryAsync(t => (t.Zona, t.TipoServicio), ct);

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var hoyLima = HoraLima.Fecha(ahora);
        var envios = new List<Envio>(CantidadEnviosDemo);

        for (var i = 0; i < CantidadEnviosDemo; i++)
        {
            var diasAtras = rnd.Next(0, 14);
            var registro = HoraLima.AUtc(hoyLima.AddDays(-diasAtras).ToDateTime(new TimeOnly(rnd.Next(8, 18), rnd.Next(0, 60))));
            if (registro > ahora)
            {
                registro = ahora.AddMinutes(-rnd.Next(30, 240));
            }

            var distrito = distritos[rnd.Next(distritos.Count)];
            var servicio = rnd.Next(10) < 3 ? TipoServicio.Express : TipoServicio.Estandar;
            var peso = Math.Round((decimal)(0.3 + rnd.NextDouble() * 11.7), 1);
            var tarifa = tarifaPorClave[(distrito.Zona, servicio)];

            var envio = new Envio
            {
                RemitenteNombre = Elegir(rnd, Remitentes),
                RemitenteTelefono = Telefono(rnd),
                DestinatarioNombre = $"{Elegir(rnd, Nombres)} {Elegir(rnd, Apellidos)}",
                DestinatarioTelefono = Telefono(rnd),
                DireccionDestino = $"{Elegir(rnd, Calles)} {rnd.Next(100, 3000)}",
                DistritoId = distrito.Id,
                PesoKg = peso,
                TipoServicio = servicio,
                Costo = tarifas.CalcularCosto(tarifa, peso),
                FechaRegistro = registro,
                FechaEntregaEstimada = tarifas.CalcularFechaEntregaEstimada(HoraLima.Fecha(registro), tarifa.DiasEntrega),
                CreadoPorId = operadorId
            };

            var repartidorId = repartidores[rnd.Next(repartidores.Count)].Id;
            AplicarHistorial(envio, ElegirRecorrido(rnd, diasAtras), ahora, rnd, operadorId, repartidorId);
            envios.Add(envio);
        }

        // Códigos correlativos en orden de registro, como si se hubieran creado uno a uno.
        var correlativoPorAnio = new Dictionary<int, int>();
        foreach (var envio in envios.OrderBy(e => e.FechaRegistro))
        {
            var anio = HoraLima.DesdeUtc(envio.FechaRegistro).Year;
            correlativoPorAnio[anio] = correlativoPorAnio.GetValueOrDefault(anio) + 1;
            envio.Codigo = CodigoEnvio.Formatear(anio, correlativoPorAnio[anio]);
        }

        db.Envios.AddRange(envios);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Se cargaron {Cantidad} envíos de demostración.", envios.Count);
    }

    /// <summary>Recorre los estados del envío creando un evento por paso, sin pasar de "ahora".</summary>
    private static void AplicarHistorial(Envio envio, EstadoEnvio[] recorrido, DateTime ahora, Random rnd, string operadorId, string repartidorId)
    {
        var fecha = envio.FechaRegistro;
        for (var i = 0; i < recorrido.Length; i++)
        {
            if (i > 0)
            {
                fecha = fecha.AddMinutes(rnd.Next(90, 600));
                if (fecha > ahora)
                {
                    break;
                }
            }

            var estado = recorrido[i];
            if (estado == EstadoEnvio.EnTransito)
            {
                envio.RepartidorId = repartidorId; // se asigna al salir del almacén
            }

            var hechoPorRepartidor = estado is EstadoEnvio.EnReparto or EstadoEnvio.Entregado or EstadoEnvio.Incidencia;
            var descripcion = estado == EstadoEnvio.Incidencia ? Elegir(rnd, Incidencias) : null;
            envio.Eventos.Add(EnvioService.NuevoEvento(estado, fecha, hechoPorRepartidor ? repartidorId : operadorId, descripcion));
            envio.Estado = estado;

            if (estado == EstadoEnvio.Entregado)
            {
                envio.FechaEntrega = fecha;
                envio.RecibidoPor = rnd.Next(4) == 0 ? "Portería del edificio" : envio.DestinatarioNombre;
            }
        }
    }

    private static EstadoEnvio[] ElegirRecorrido(Random rnd, int diasAtras)
    {
        var recorrido = rnd.Next(100) switch
        {
            < 75 => RecorridoNormal,
            < 85 => RecorridoConIncidencia,
            < 93 => RecorridoConReintento,
            _ => RecorridoDevuelto
        };

        // Los envíos de hoy y ayer todavía van a medio camino.
        return diasAtras <= 1 ? recorrido[..rnd.Next(1, recorrido.Length + 1)] : recorrido;
    }

    private static void Verificar(IdentityResult resultado, string accion)
    {
        if (!resultado.Succeeded)
        {
            var errores = string.Join("; ", resultado.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"No se pudo {accion}: {errores}");
        }
    }

    private static string Elegir(Random rnd, string[] opciones) => opciones[rnd.Next(opciones.Length)];

    private static string Telefono(Random rnd) => $"9{rnd.Next(10_000_000, 100_000_000)}";

    private static readonly EstadoEnvio[] RecorridoNormal =
        [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Entregado];

    private static readonly EstadoEnvio[] RecorridoConIncidencia =
        [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Incidencia];

    private static readonly EstadoEnvio[] RecorridoConReintento =
        [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Incidencia, EstadoEnvio.EnReparto, EstadoEnvio.Entregado];

    private static readonly EstadoEnvio[] RecorridoDevuelto =
        [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Incidencia, EstadoEnvio.Devuelto];

    // Datos 100 % ficticios.
    private static readonly string[] Nombres =
        ["María", "José", "Lucía", "Jorge", "Carmen", "Diego", "Valeria", "Miguel", "Sofía", "Andrés", "Camila", "Renato", "Daniela", "Kevin", "Fiorella", "Álvaro"];

    private static readonly string[] Apellidos =
        ["Fernández", "Gutiérrez", "Paredes", "Salazar", "Rojas", "Vargas", "Mendoza", "Chávez", "Flores", "Ramos", "Castro", "Silva", "Herrera", "Delgado"];

    private static readonly string[] Remitentes =
        ["Tienda Kallpa", "Librería Andina", "Moda Pacífico", "TecnoPunto", "Dulcería La Esquina", "Artesanías Inti", "Botica Vida Sana", "Café Altura"];

    private static readonly string[] Calles =
        ["Av. Arequipa", "Jr. Huiracocha", "Av. Brasil", "Calle Los Pinos", "Av. Universitaria", "Jr. Las Begonias", "Av. La Marina", "Calle Las Orquídeas", "Av. Javier Prado", "Jr. Cuzco"];

    private static readonly string[] Incidencias =
    [
        "Destinatario ausente; se reprogramará la visita.",
        "Dirección incompleta; se contactará al destinatario.",
        "Acceso restringido al condominio."
    ];
}
