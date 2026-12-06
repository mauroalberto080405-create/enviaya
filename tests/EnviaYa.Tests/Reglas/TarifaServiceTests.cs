using System.Globalization;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Servicios;

namespace EnviaYa.Tests.Reglas;

public class TarifaServiceTests
{
    private readonly TarifaService servicio = new();

    private static readonly Tarifa Tarifa = new()
    {
        Zona = Zona.Centro,
        TipoServicio = TipoServicio.Estandar,
        PrecioBase = 10.00m,
        PrecioKgAdicional = 2.00m,
        DiasEntrega = 2
    };

    // Los decimales van como string: los atributos de C# no aceptan literales decimal.
    [Theory]
    [InlineData("0.5", "10.00")]  // menos de 1 kg: solo precio base
    [InlineData("1", "10.00")]
    [InlineData("1.01", "12.00")] // el kilo iniciado se cobra completo
    [InlineData("2", "12.00")]
    [InlineData("2.5", "14.00")]
    [InlineData("10", "28.00")]
    public void CalcularCosto_CobraCadaKiloIniciadoSobreElPrimero(string peso, string esperado)
    {
        var costo = servicio.CalcularCosto(Tarifa, decimal.Parse(peso, CultureInfo.InvariantCulture));

        Assert.Equal(decimal.Parse(esperado, CultureInfo.InvariantCulture), costo);
    }

    [Fact]
    public void CalcularCosto_ConDecimales_NoPierdePrecision()
    {
        var tarifa = new Tarifa { PrecioBase = 10.10m, PrecioKgAdicional = 0.10m };

        // Con double, 10.10 + 2 * 0.10 daría 10.299999...; con decimal es exacto.
        Assert.Equal(10.30m, servicio.CalcularCosto(tarifa, 3m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CalcularCosto_PesoNoPositivo_LanzaExcepcion(int peso)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => servicio.CalcularCosto(Tarifa, peso));
    }

    [Theory]
    [InlineData("2026-12-02", 2, "2026-12-04")] // miércoles + 2 → viernes
    [InlineData("2026-12-04", 2, "2026-12-07")] // viernes + 2 → sábado cuenta, domingo no → lunes
    [InlineData("2026-12-05", 1, "2026-12-07")] // sábado + 1 → lunes
    [InlineData("2026-12-06", 1, "2026-12-07")] // registrado en domingo + 1 → lunes
    public void CalcularFechaEntregaEstimada_SaltaDomingos(string registro, int dias, string esperada)
    {
        var fecha = servicio.CalcularFechaEntregaEstimada(DateOnly.Parse(registro, CultureInfo.InvariantCulture), dias);

        Assert.Equal(DateOnly.Parse(esperada, CultureInfo.InvariantCulture), fecha);
    }
}
