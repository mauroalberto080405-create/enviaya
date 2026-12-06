using EnviaYa.Core.Entidades;

namespace EnviaYa.Core.Servicios;

public class TarifaService : ITarifaService
{
    /// <summary>
    /// Precio base (incluye el primer kilo) + precio por cada kilo iniciado adicional.
    /// Ej.: 1.2 kg cobra 2 kg → base + 1 × adicional.
    /// </summary>
    public decimal CalcularCosto(Tarifa tarifa, decimal pesoKg)
    {
        ArgumentNullException.ThrowIfNull(tarifa);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pesoKg);

        var kgExtra = Math.Max(0, Math.Ceiling(pesoKg) - 1);
        return Math.Round(tarifa.PrecioBase + kgExtra * tarifa.PrecioKgAdicional, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Suma días hábiles de lunes a sábado: los domingos no hay reparto.</summary>
    public DateOnly CalcularFechaEntregaEstimada(DateOnly fechaRegistro, int diasEntrega)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(diasEntrega);

        var fecha = fechaRegistro;
        var restantes = diasEntrega;
        while (restantes > 0)
        {
            fecha = fecha.AddDays(1);
            if (fecha.DayOfWeek != DayOfWeek.Sunday)
            {
                restantes--;
            }
        }
        return fecha;
    }
}
