using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Infrastructure.Servicios;

namespace EnviaYa.Tests.Servicios;

public sealed class RastreoServiceTests : IDisposable
{
    private readonly BaseDatosPrueba bd = new();

    public void Dispose() => bd.Dispose();

    [Fact]
    public async Task Buscar_NormalizaElCodigo_YDevuelveElHistorialEnOrden()
    {
        await using var db = bd.CrearContexto();
        var operador = await bd.CrearUsuarioAsync(RolesSistema.Operador);
        var envioService = bd.CrearEnvioService(db);
        var envio = (await envioService.CrearAsync(BaseDatosPrueba.DatosValidos(), operador)).Valor!;
        await envioService.CambiarEstadoAsync(envio.Id, new CambioEstado(EstadoEnvio.Recogido), operador);

        var info = await new RastreoService(db).BuscarAsync("  ey-2026-000001 ");

        Assert.NotNull(info);
        Assert.Equal("Jesús María", info.Distrito);
        Assert.Equal(EstadoEnvio.Recogido, info.EstadoActual);
        Assert.Equal([EstadoEnvio.Registrado, EstadoEnvio.Recogido], info.Eventos.Select(e => e.Estado));
    }

    [Theory]
    [InlineData("EY-2026-999999")] // formato válido, no existe
    [InlineData("hola")]           // formato inválido: ni siquiera consulta la base
    public async Task Buscar_CodigoDesconocido_DevuelveNull(string codigo)
    {
        await using var db = bd.CrearContexto();

        Assert.Null(await new RastreoService(db).BuscarAsync(codigo));
    }

    [Fact]
    public void RastreoInfo_NoExponeDatosPersonales()
    {
        // Test de contrato: si alguien agrega un teléfono o una dirección a la respuesta
        // pública, este test falla.
        var prohibidas = new[] { "Telefono", "Direccion", "Nombre", "Email", "RecibidoPor" };
        var propiedades = typeof(RastreoInfo).GetProperties().Select(p => p.Name)
            .Concat(typeof(RastreoEvento).GetProperties().Select(p => p.Name));

        Assert.DoesNotContain(propiedades, p => prohibidas.Any(x => p.Contains(x, StringComparison.OrdinalIgnoreCase)));
    }
}
