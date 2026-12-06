using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Servicios;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Tests.Servicios;

public sealed class EnvioServiceTests : IDisposable
{
    private readonly BaseDatosPrueba bd = new();
    private readonly EnviaYaDbContext db;
    private readonly EnvioService servicio;

    public EnvioServiceTests()
    {
        db = bd.CrearContexto();
        servicio = bd.CrearEnvioService(db);
    }

    public void Dispose()
    {
        db.Dispose();
        bd.Dispose();
    }

    // ---------- Registro ----------

    [Fact]
    public async Task Crear_CalculaCostoYFechaEnServidor_YRegistraPrimerEvento()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);

        var resultado = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);

        Assert.True(resultado.Exito, resultado.Error);
        var envio = resultado.Valor!;
        Assert.Equal(14.00m, envio.Costo);                           // 10 + 2 kg extra × 2
        Assert.Equal(new DateOnly(2026, 12, 4), envio.FechaEntregaEstimada); // miércoles + 2 días
        Assert.Equal(EstadoEnvio.Registrado, envio.Estado);
        var evento = Assert.Single(envio.Eventos);
        Assert.Equal(EstadoEnvio.Registrado, evento.Estado);
        Assert.Equal(operador.Id, evento.UsuarioId);
    }

    [Fact]
    public async Task Crear_GeneraCodigosCorrelativosPorAnio()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);

        var primero = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);
        var segundo = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);

        Assert.Equal("EY-2026-000001", primero.Valor!.Codigo);
        Assert.Equal("EY-2026-000002", segundo.Valor!.Codigo);
    }

    [Fact]
    public async Task Crear_ComoRepartidor_NoAutorizado()
    {
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var resultado = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), repartidor);

        Assert.Equal(TipoFalla.NoAutorizado, resultado.Tipo);
    }

    [Theory]
    [InlineData(999, 2.5)] // distrito inexistente
    [InlineData(2, 0)]     // peso cero
    [InlineData(2, 80)]    // supera el máximo
    public async Task Crear_DatosInvalidos_FallaSinGuardar(int distritoId, double peso)
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);

        var resultado = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(distritoId, (decimal)peso), operador);

        Assert.False(resultado.Exito);
        Assert.Equal(TipoFalla.Validacion, resultado.Tipo);
        Assert.Equal(0, await db.Envios.CountAsync());
    }

    // ---------- Cambios de estado ----------

    [Fact]
    public async Task CambiarEstado_SaltandoPasos_FallaYNoModificaElEnvio()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var id = await CrearEnvioAsync(operador);

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, "Alguien"), operador);

        Assert.False(resultado.Exito);
        var envio = await db.Envios.AsNoTracking().Include(e => e.Eventos).SingleAsync(e => e.Id == id);
        Assert.Equal(EstadoEnvio.Registrado, envio.Estado);
        Assert.Single(envio.Eventos);
    }

    [Fact]
    public async Task CambiarEstado_AEnRepartoSinRepartidor_Falla()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var id = await CrearEnvioAsync(operador);
        await AvanzarAsync(id, operador, EstadoEnvio.Recogido, EstadoEnvio.EnTransito);

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.EnReparto), operador);

        Assert.False(resultado.Exito);
        Assert.Contains("repartidor", resultado.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task CambiarEstado_AEntregadoSinRecibidoPor_Falla(string? recibidoPor)
    {
        var (operador, _, id) = await EnvioEnRepartoAsync();

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, recibidoPor), operador);

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task CambiarEstado_AIncidenciaSinMotivo_Falla()
    {
        var (operador, _, id) = await EnvioEnRepartoAsync();

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Incidencia), operador);

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task CambiarEstado_FlujoCompleto_CreaUnEventoPorCambioYMarcaLaEntrega()
    {
        var (_, repartidor, id) = await EnvioEnRepartoAsync();

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, "  Ana Pérez "), repartidor);

        Assert.True(resultado.Exito, resultado.Error);
        var envio = await db.Envios.AsNoTracking().Include(e => e.Eventos).SingleAsync(e => e.Id == id);
        Assert.Equal(EstadoEnvio.Entregado, envio.Estado);
        Assert.Equal("Ana Pérez", envio.RecibidoPor);
        Assert.Equal(BaseDatosPrueba.Ahora.UtcDateTime, envio.FechaEntrega);
        Assert.Equal(
            [EstadoEnvio.Registrado, EstadoEnvio.Recogido, EstadoEnvio.EnTransito, EstadoEnvio.EnReparto, EstadoEnvio.Entregado],
            envio.Eventos.OrderBy(e => e.Id).Select(e => e.Estado));
        Assert.Equal(repartidor.Id, envio.Eventos.OrderBy(e => e.Id).Last().UsuarioId);
    }

    // ---------- Autorización por recurso (repartidor) ----------

    [Fact]
    public async Task Repartidor_NoPuedeVerNiModificarEnviosAjenos()
    {
        var (_, _, id) = await EnvioEnRepartoAsync();
        var otroRepartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var detalle = await servicio.ObtenerAsync(id, otroRepartidor);
        var cambio = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, "X"), otroRepartidor);

        // Responde "no existe" en lugar de "prohibido" para no revelar envíos ajenos.
        Assert.Equal(TipoFalla.NoEncontrado, detalle.Tipo);
        Assert.Equal(TipoFalla.NoEncontrado, cambio.Tipo);
    }

    [Fact]
    public async Task Repartidor_NoPuedeMarcarEstadosDeAlmacen()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var id = await CrearEnvioAsync(operador);
        await servicio.AsignarRepartidorAsync(id, repartidor.Id, operador);

        var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Recogido), repartidor);

        Assert.Equal(TipoFalla.NoAutorizado, resultado.Tipo);
    }

    [Fact]
    public async Task ListarDeRepartidor_SoloDevuelveSusEnviosActivos()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var carlos = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var rosa = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var deCarlos = await CrearEnvioAsync(operador);
        var deRosa = await CrearEnvioAsync(operador);
        await AvanzarAsync(deCarlos, operador, EstadoEnvio.Recogido);
        await AvanzarAsync(deRosa, operador, EstadoEnvio.Recogido);
        await servicio.AsignarRepartidorAsync(deCarlos, carlos.Id, operador);
        await servicio.AsignarRepartidorAsync(deRosa, rosa.Id, operador);

        var lista = await servicio.ListarDeRepartidorAsync(carlos);

        Assert.Equal(deCarlos, Assert.Single(lista).Id);
    }

    [Fact]
    public async Task AsignarRepartidor_UsuarioSinRolRepartidor_Falla()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var id = await CrearEnvioAsync(operador);

        var resultado = await servicio.AsignarRepartidorAsync(id, operador.Id, operador);

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task AsignarRepartidor_Inactivo_Falla()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var inactivo = await bd.CrearUsuarioAsync(RolesSistema.Repartidor, activo: false);
        var id = await CrearEnvioAsync(operador);

        var resultado = await servicio.AsignarRepartidorAsync(id, inactivo.Id, operador);

        Assert.False(resultado.Exito);
    }

    // ---------- Anulación y edición ----------

    [Fact]
    public async Task Anular_SoloAdmin()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var admin = await bd.CrearUsuarioAsync(RolesSistema.Admin);
        var id = await CrearEnvioAsync(operador);

        var comoOperador = await servicio.AnularAsync(id, operador);
        var comoAdmin = await servicio.AnularAsync(id, admin);

        Assert.Equal(TipoFalla.NoAutorizado, comoOperador.Tipo);
        Assert.True(comoAdmin.Exito, comoAdmin.Error);
        Assert.True((await db.Envios.AsNoTracking().SingleAsync(e => e.Id == id)).Anulado);
    }

    [Fact]
    public async Task Anular_EnvioEntregado_Falla()
    {
        var (operador, repartidor, id) = await EnvioEnRepartoAsync();
        await servicio.CambiarEstadoAsync(id, new CambioEstado(EstadoEnvio.Entregado, "Ana"), repartidor);
        var admin = await bd.CrearUsuarioAsync(RolesSistema.Admin);

        var resultado = await servicio.AnularAsync(id, admin);

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task Editar_RecalculaElCosto()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var id = await CrearEnvioAsync(operador);

        // Comas (zona Norte), 4 kg: 12 + 3 × 2.50 = 19.50
        var resultado = await servicio.EditarAsync(id, BaseDatosPrueba.DatosValidos(distritoId: 8, pesoKg: 4m), operador);

        Assert.True(resultado.Exito, resultado.Error);
        Assert.Equal(19.50m, (await db.Envios.AsNoTracking().SingleAsync(e => e.Id == id)).Costo);
    }

    // ---------- Ayudantes ----------

    private async Task<int> CrearEnvioAsync(UsuarioActual operador)
    {
        var resultado = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);
        Assert.True(resultado.Exito, resultado.Error);
        return resultado.Valor!.Id;
    }

    private async Task AvanzarAsync(int id, UsuarioActual usuario, params EstadoEnvio[] estados)
    {
        foreach (var estado in estados)
        {
            var resultado = await servicio.CambiarEstadoAsync(id, new CambioEstado(estado), usuario);
            Assert.True(resultado.Exito, resultado.Error);
        }
    }

    private async Task<(UsuarioActual Operador, UsuarioActual Repartidor, int EnvioId)> EnvioEnRepartoAsync()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var id = await CrearEnvioAsync(operador);
        await AvanzarAsync(id, operador, EstadoEnvio.Recogido, EstadoEnvio.EnTransito);
        Assert.True((await servicio.AsignarRepartidorAsync(id, repartidor.Id, operador)).Exito);
        await AvanzarAsync(id, repartidor, EstadoEnvio.EnReparto);
        return (operador, repartidor, id);
    }
}
