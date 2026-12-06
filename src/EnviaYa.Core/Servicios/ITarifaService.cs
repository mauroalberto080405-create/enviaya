using EnviaYa.Core.Entidades;

namespace EnviaYa.Core.Servicios;

/// <summary>Cálculos puros de tarifa: sin base de datos, fáciles de probar.</summary>
public interface ITarifaService
{
    decimal CalcularCosto(Tarifa tarifa, decimal pesoKg);

    DateOnly CalcularFechaEntregaEstimada(DateOnly fechaRegistro, int diasEntrega);
}
