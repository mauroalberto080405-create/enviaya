using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using EnviaYa.Infrastructure.Servicios;

namespace EnviaYa.Tests.Servicios;

/// <summary>Lista de envíos: filtros, paginación y permisos de EnvioService.BuscarAsync.</summary>
public sealed class BusquedaEnviosTests : IDisposable
{
    private readonly BaseDatosPrueba bd = new();
    private readonly EnviaYaDbContext db;
    private readonly EnvioService servicio;

    public BusquedaEnviosTests()
    {
        db = bd.CrearContexto();
        servicio = bd.CrearEnvioService(db);
    }

    public void Dispose()
    {
        db.Dispose();
        bd.Dispose();
    }

    private async Task<(UsuarioActual Operador, List<string> Codigos)> CrearEnviosAsync(int cantidad)
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var codigos = new List<string>();
        for (var i = 0; i < cantidad; i++)
        {
            var r = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);
            Assert.True(r.Exito, r.Error);
            codigos.Add(r.Valor!.Codigo);
        }
        return (operador, codigos);
    }

    [Fact]
    public async Task SinFiltros_PaginaDelMasRecienteAlMasAntiguo()
    {
        var (operador, codigos) = await CrearEnviosAsync(20);

        var r = await servicio.BuscarAsync(new FiltroEnvios(), operador, tamanoPagina: 15);

        Assert.True(r.Exito);
        var pagina = r.Valor!;
        Assert.Equal(20, pagina.Total);
        Assert.Equal(2, pagina.TotalPaginas);
        Assert.Equal(15, pagina.Items.Count);
        Assert.Equal(codigos[^1], pagina.Items[0].Codigo); // el último registrado va primero

        var segunda = (await servicio.BuscarAsync(new FiltroEnvios { Pagina = 2 }, operador, 15)).Valor!;
        Assert.Equal(5, segunda.Items.Count);
        Assert.Equal(codigos[0], segunda.Items[^1].Codigo);
        Assert.False(segunda.TieneSiguiente);
    }

    [Fact]
    public async Task PaginaFueraDeRango_SeAjustaALaUltima()
    {
        var (operador, _) = await CrearEnviosAsync(3);

        var r = await servicio.BuscarAsync(new FiltroEnvios { Pagina = 99 }, operador, tamanoPagina: 2);

        Assert.Equal(2, r.Valor!.Numero);
        Assert.Single(r.Valor.Items);
    }

    [Fact]
    public async Task FiltraPorEstadoYZona()
    {
        var (operador, _) = await CrearEnviosAsync(2);                                                  // Jesús María (Centro)
        var norte = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(distritoId: 8), operador); // Comas (Norte)
        await servicio.CambiarEstadoAsync(norte.Valor!.Id, new CambioEstado(EstadoEnvio.Recogido), operador);

        var recogidos = (await servicio.BuscarAsync(new FiltroEnvios { Estado = EstadoEnvio.Recogido }, operador)).Valor!;
        var delNorte = (await servicio.BuscarAsync(new FiltroEnvios { Zona = Zona.Norte }, operador)).Valor!;
        var registradosCentro = (await servicio.BuscarAsync(
            new FiltroEnvios { Estado = EstadoEnvio.Registrado, Zona = Zona.Centro }, operador)).Valor!;

        Assert.Equal(norte.Valor.Codigo, Assert.Single(recogidos.Items).Codigo);
        Assert.Equal("Comas", Assert.Single(delNorte.Items).Distrito);
        Assert.Equal(2, registradosCentro.Total);
    }

    [Fact]
    public async Task Texto_BuscaPorNombreOTelefono_YCodigoCompletoExacto()
    {
        var (operador, codigos) = await CrearEnviosAsync(3);
        var rosa = await servicio.CrearAsync(
            BaseDatosPrueba.DatosValidos() with { DestinatarioNombre = "Rosa Quispe", DestinatarioTelefono = "987654321" }, operador);

        var porNombre = (await servicio.BuscarAsync(new FiltroEnvios { Texto = "Quispe" }, operador)).Valor!;
        var porTelefono = (await servicio.BuscarAsync(new FiltroEnvios { Texto = "98765" }, operador)).Valor!;
        // Con espacios y en minúsculas, como lo escribiría alguien apurado.
        var porCodigo = (await servicio.BuscarAsync(new FiltroEnvios { Texto = $"  {codigos[1].ToLowerInvariant()} " }, operador)).Valor!;

        Assert.Equal(rosa.Valor!.Codigo, Assert.Single(porNombre.Items).Codigo);
        Assert.Equal(rosa.Valor.Codigo, Assert.Single(porTelefono.Items).Codigo);
        Assert.Equal(codigos[1], Assert.Single(porCodigo.Items).Codigo);
    }

    [Fact]
    public async Task Anulados_SeExcluyenSalvoQueSePidan()
    {
        await CrearEnviosAsync(2);
        var admin = await bd.CrearUsuarioAsync(RolesSistema.Admin);
        var otro = await servicio.CrearAsync(BaseDatosPrueba.DatosValidos(), admin);
        await servicio.AnularAsync(otro.Valor!.Id, admin);

        var normal = (await servicio.BuscarAsync(new FiltroEnvios(), admin)).Valor!;
        var conAnulados = (await servicio.BuscarAsync(new FiltroEnvios { IncluirAnulados = true }, admin)).Valor!;

        Assert.Equal(2, normal.Total);
        Assert.Equal(3, conAnulados.Total);
        Assert.Contains(conAnulados.Items, e => e.Anulado);
    }

    [Fact]
    public async Task FiltraPorRepartidor_YSinAsignar()
    {
        var (operador, _) = await CrearEnviosAsync(3);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        var lista = (await servicio.BuscarAsync(new FiltroEnvios(), operador)).Valor!;
        var asignado = await servicio.AsignarRepartidorAsync(lista.Items[0].Id, repartidor.Id, operador);
        Assert.True(asignado.Exito, asignado.Error);

        var suyos = (await servicio.BuscarAsync(new FiltroEnvios { RepartidorId = repartidor.Id }, operador)).Valor!;
        var sinAsignar = (await servicio.BuscarAsync(new FiltroEnvios { RepartidorId = FiltroEnvios.SinRepartidor }, operador)).Valor!;

        Assert.Equal("Usuario Repartidor", Assert.Single(suyos.Items).Repartidor);
        Assert.Equal(2, sinAsignar.Total);
    }

    [Fact]
    public async Task FiltraPorFechaDeRegistro_EnHoraDeLima()
    {
        var (operador, codigos) = await CrearEnviosAsync(1); // hoy: 2 dic 2026, 10:00 en Lima
        // Otro registrado hace 3 días, con un reloj distinto.
        var antes = new EnvioService(db, new CotizacionService(db, new TarifaService()), bd.Notificador, new RelojFijo(BaseDatosPrueba.Ahora.AddDays(-3)));
        var viejo = await antes.CrearAsync(BaseDatosPrueba.DatosValidos(), operador);

        var deHoy = (await servicio.BuscarAsync(new FiltroEnvios { Desde = new DateOnly(2026, 12, 2) }, operador)).Valor!;
        var hastaEl29 = (await servicio.BuscarAsync(new FiltroEnvios { Hasta = new DateOnly(2026, 11, 29) }, operador)).Valor!;
        var rango = (await servicio.BuscarAsync(
            new FiltroEnvios { Desde = new DateOnly(2026, 11, 29), Hasta = new DateOnly(2026, 12, 2) }, operador)).Valor!;

        Assert.Equal(codigos[0], Assert.Single(deHoy.Items).Codigo);
        Assert.Equal(viejo.Valor!.Codigo, Assert.Single(hastaEl29.Items).Codigo);
        Assert.Equal(2, rango.Total);
    }

    [Fact]
    public async Task FechasInvertidas_DevuelveErrorDeValidacion()
    {
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);

        var r = await servicio.BuscarAsync(
            new FiltroEnvios { Desde = new DateOnly(2026, 12, 5), Hasta = new DateOnly(2026, 12, 1) }, operador);

        Assert.False(r.Exito);
        Assert.Equal(TipoFalla.Validacion, r.Tipo);
    }

    [Fact]
    public async Task Repartidor_NoPuedeListarTodosLosEnvios()
    {
        await CrearEnviosAsync(1);
        var repartidor = await bd.CrearUsuarioAsync(RolesSistema.Repartidor);

        var r = await servicio.BuscarAsync(new FiltroEnvios(), repartidor);

        Assert.Equal(TipoFalla.NoAutorizado, r.Tipo);
    }

    [Fact]
    public async Task Catalogo_ListaRepartidores_ActivosOTodos()
    {
        await bd.CrearUsuarioAsync(RolesSistema.Repartidor);
        await bd.CrearUsuarioAsync(RolesSistema.Repartidor, activo: false);
        await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var catalogo = new CatalogoService(db);

        var activos = await catalogo.ListarRepartidoresAsync();
        var todos = await catalogo.ListarRepartidoresAsync(soloActivos: false);

        Assert.Single(activos);
        Assert.Equal(2, todos.Count);
    }
}
