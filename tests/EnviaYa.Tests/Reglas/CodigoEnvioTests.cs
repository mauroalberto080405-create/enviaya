using EnviaYa.Core.Reglas;

namespace EnviaYa.Tests.Reglas;

public class CodigoEnvioTests
{
    [Fact]
    public void Formatear_RellenaConCerosASeisDigitos()
    {
        Assert.Equal("EY-2026-000123", CodigoEnvio.Formatear(2026, 123));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000)]
    public void Formatear_CorrelativoFueraDeRango_LanzaExcepcion(int correlativo)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CodigoEnvio.Formatear(2026, correlativo));
    }

    [Theory]
    [InlineData("EY-2026-000123", true)]
    [InlineData("  ey-2026-000123 ", true)] // lo que escribe el cliente se normaliza
    [InlineData("EY-2026-123", false)]
    [InlineData("XX-2026-000123", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EsValido_AceptaSoloElFormatoOficial(string? codigo, bool esperado)
    {
        Assert.Equal(esperado, CodigoEnvio.EsValido(codigo));
    }

    [Fact]
    public void Correlativo_ExtraeElNumeroDeUnCodigoValido()
    {
        Assert.Equal(42, CodigoEnvio.Correlativo("EY-2026-000042"));
        Assert.Null(CodigoEnvio.Correlativo("no-es-un-codigo"));
    }
}
