using EnviaYa.Core.Enums;
using EnviaYa.Core.Reglas;

namespace EnviaYa.Tests.Reglas;

public class TransicionesEstadoTests
{
    [Theory]
    [InlineData(EstadoEnvio.Registrado, EstadoEnvio.Recogido)]
    [InlineData(EstadoEnvio.Recogido, EstadoEnvio.EnTransito)]
    [InlineData(EstadoEnvio.EnTransito, EstadoEnvio.EnReparto)]
    [InlineData(EstadoEnvio.EnReparto, EstadoEnvio.Entregado)]
    [InlineData(EstadoEnvio.EnReparto, EstadoEnvio.Incidencia)]
    [InlineData(EstadoEnvio.Incidencia, EstadoEnvio.EnReparto)]
    [InlineData(EstadoEnvio.Incidencia, EstadoEnvio.Devuelto)]
    public void EsValida_TransicionesDelFlujo_SonPermitidas(EstadoEnvio origen, EstadoEnvio destino)
    {
        Assert.True(TransicionesEstado.EsValida(origen, destino));
    }

    [Theory]
    [InlineData(EstadoEnvio.Registrado, EstadoEnvio.Entregado)]  // saltar pasos
    [InlineData(EstadoEnvio.Registrado, EstadoEnvio.EnReparto)]
    [InlineData(EstadoEnvio.EnReparto, EstadoEnvio.Recogido)]    // retroceder
    [InlineData(EstadoEnvio.EnTransito, EstadoEnvio.Registrado)]
    [InlineData(EstadoEnvio.Entregado, EstadoEnvio.Incidencia)]  // desde un estado final
    [InlineData(EstadoEnvio.Devuelto, EstadoEnvio.EnReparto)]
    [InlineData(EstadoEnvio.Recogido, EstadoEnvio.Recogido)]     // al mismo estado
    public void EsValida_SaltosRetrocesosYFinales_SonRechazados(EstadoEnvio origen, EstadoEnvio destino)
    {
        Assert.False(TransicionesEstado.EsValida(origen, destino));
    }

    [Theory]
    [InlineData(EstadoEnvio.Entregado, true)]
    [InlineData(EstadoEnvio.Devuelto, true)]
    [InlineData(EstadoEnvio.Incidencia, false)]
    [InlineData(EstadoEnvio.Registrado, false)]
    public void EsFinal_SoloEntregadoYDevuelto(EstadoEnvio estado, bool esperado)
    {
        Assert.Equal(esperado, TransicionesEstado.EsFinal(estado));
    }

    [Fact]
    public void TodosLosEstados_TienenTransicionesDefinidas()
    {
        // Si alguien agrega un estado al enum y olvida la tabla, este test falla.
        foreach (var estado in Enum.GetValues<EstadoEnvio>())
        {
            var siguientes = TransicionesEstado.Siguientes(estado);
            Assert.NotNull(siguientes);
        }
    }
}
