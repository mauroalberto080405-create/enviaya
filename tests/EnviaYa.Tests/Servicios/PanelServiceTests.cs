using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Servicios;

namespace EnviaYa.Tests.Servicios;

/// <summary>
/// Métricas del dashboard. El reloj está fijo en el miércoles 2 de diciembre de 2026, 10:00 en Lima.
/// </summary>
public sealed class PanelServiceTests : IDisposable
{
    private readonly BaseDatosPrueba bd = new();
    private readonly EnviaYaDbContext db;
    private readonly EnvioService envios;
    private readonly PanelService panel;

    public PanelServiceTests()
    {
        db = bd.CrearContexto();
        envios = bd.CrearEnvioService(db);
        panel = new PanelService(db, new CatalogoService(db), bd.Reloj);
    }

    public void Dispose()
    {
        db.Dispose();
        bd.Dispose();
    }

    private static readonly DateOnly Hoy = new(2026, 12, 2);

    [Fact]
    public async Task Repartidor_NoAutorizado()
    {
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var resultado = await panel.ObtenerResumenAsync(repartidor);

        Assert.Equal(TipoFalla.NoAutorizado, resultado.Tipo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public async Task PeriodoFueraDeRango_FallaDeValidacion(int dias)
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);

        var resultado = await panel.ObtenerResumenAsync(operador, dias);

        Assert.Equal(TipoFalla.Validacion, resultado.Tipo);
    }

    [Fact]
    public async Task SinEnvios_DevuelveSeriesCompletasEnCero()
    {
        var admin = await bd.CrearUsuarioAsync(RolesSistema.Admin);

        var r = (await panel.ObtenerResumenAsync(admin, 7)).Valor!;

        // Las series no cambian de forma aunque no haya datos: un punto por día y todos los estados y zonas.
        Assert.Equal(7, r.PorDia.Count);
        Assert.Equal(Hoy.AddDays(-6), r.PorDia[0].Fecha);
        Assert.Equal(Hoy, r.PorDia[^1].Fecha);
        Assert.Equal(Enum.GetValues<EstadoEnvio>().Length, r.PorEstado.Count);
        Assert.Equal(Enum.GetValues<Zona>().Length, r.PorZona.Count);
        Assert.All(r.PorDia, p => Assert.Equal(0, p.Registrados + p.Entregados));
        Assert.Equal(0, r.RegistradosHoy + r.EnReparto + r.EntregadosHoy + r.IncidenciasAbiertas);
    }

    [Fact]
    public async Task CuentaEnHoraDeLima_YExcluyeAnulados()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var ocioso = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var enCalle = await CrearAsync(operador);                                         // hoy, en reparto
        var anulado = await CrearAsync(operador);                                         // hoy, pero anulado
        var entregado = await CrearAsync(operador, BaseDatosPrueba.Ahora.AddDays(-1));     // ayer, entregado hoy
        // 04:00 UTC del 2 de diciembre = 23:00 del 1 de diciembre en Lima: cuenta como "ayer".
        await CrearAsync(operador, new DateTimeOffset(2026, 12, 2, 4, 0, 0, TimeSpan.Zero));

        await LlevarAEnRepartoAsync(enCalle, repartidor.Id, operador);
        await LlevarAEnRepartoAsync(entregado, repartidor.Id, operador);
        Assert.True((await envios.CambiarEstadoAsync(entregado, new CambioEstado(EstadoEnvio.Entregado, "Ana Pérez"), repartidor)).Exito);
        (await db.Envios.FindAsync(anulado))!.Anulado = true;
        await db.SaveChangesAsync();

        var r = (await panel.ObtenerResumenAsync(operador, 14)).Valor!;

        Assert.Equal(1, r.RegistradosHoy);
        Assert.Equal(2, r.RegistradosAyer);
        Assert.Equal(1, r.EnReparto);
        Assert.Equal(1, r.EntregadosHoy);
        Assert.Equal(0, r.IncidenciasAbiertas);

        Assert.Equal(new PuntoDia(Hoy, 1, 1), r.PorDia[^1]);
        Assert.Equal(new PuntoDia(Hoy.AddDays(-1), 2, 0), r.PorDia[^2]);

        Assert.Equal(3, r.PorEstado.Sum(e => e.Cantidad)); // el anulado no cuenta
        Assert.Equal(1, Cantidad(r, EstadoEnvio.Registrado)); // el nocturno
        Assert.Equal(1, Cantidad(r, EstadoEnvio.EnReparto));
        Assert.Equal(1, Cantidad(r, EstadoEnvio.Entregado));
        Assert.Equal(3, r.PorZona.Single(z => z.Zona == Zona.Centro).Cantidad); // Jesús María

        // Todos los repartidores activos, el más cargado primero; el ocioso aparece con ceros.
        Assert.Collection(r.Repartidores,
            c => Assert.Equal((repartidor.Id, 1, 0, 1), (c.Id, c.EnReparto, c.Pendientes, c.EntregadosHoy)),
            c => Assert.Equal((ocioso.Id, 0, 0, 0), (c.Id, c.EnReparto, c.Pendientes, c.EntregadosHoy)));
    }

    [Fact]
    public async Task CargaDeRepartidor_CuentaPendientesEIncidencias()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var recogido = await CrearAsync(operador);
        Assert.True((await envios.CambiarEstadoAsync(recogido, new CambioEstado(EstadoEnvio.Recogido), operador)).Exito);
        Assert.True((await envios.AsignarRepartidorAsync(recogido, repartidor.Id, operador)).Exito);

        var conIncidencia = await CrearAsync(operador);
        await LlevarAEnRepartoAsync(conIncidencia, repartidor.Id, operador);
        Assert.True((await envios.CambiarEstadoAsync(
            conIncidencia, new CambioEstado(EstadoEnvio.Incidencia, Descripcion: "Destinatario ausente"), repartidor)).Exito);

        var r = (await panel.ObtenerResumenAsync(operador)).Valor!;

        var carga = Assert.Single(r.Repartidores);
        Assert.Equal((0, 2, 0), (carga.EnReparto, carga.Pendientes, carga.EntregadosHoy));
        Assert.Equal(1, r.IncidenciasAbiertas);
    }

    private static int Cantidad(ResumenPanel r, EstadoEnvio estado) => r.PorEstado.Single(e => e.Estado == estado).Cantidad;

    /// <summary>Registra un envío y, si se indica, mueve su fecha de registro.</summary>
    private async Task<int> CrearAsync(UsuarioActual operador, DateTimeOffset? registradoEn = null)
    {
        var envio = (await envios.CrearAsync(BaseDatosPrueba.DatosValidos(), operador)).Valor!;
        if (registradoEn is not null)
        {
            envio.FechaRegistro = registradoEn.Value.UtcDateTime;
            await db.SaveChangesAsync();
        }
        return envio.Id;
    }

    private async Task LlevarAEnRepartoAsync(int id, string repartidorId, UsuarioActual operador)
    {
        Assert.True((await envios.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Recogido), operador)).Exito);
        Assert.True((await envios.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.EnTransito), operador)).Exito);
        Assert.True((await envios.AsignarRepartidorAsync(id, repartidorId, operador)).Exito);
        Assert.True((await envios.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.EnReparto), operador)).Exito);
    }
}
