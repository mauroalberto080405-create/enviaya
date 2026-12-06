using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Entidades;

/// <summary>Precio por zona y tipo de servicio. Hay una sola tarifa por combinación.</summary>
public class Tarifa
{
    public int Id { get; set; }
    public Zona Zona { get; set; }
    public TipoServicio TipoServicio { get; set; }

    /// <summary>Precio del primer kilo, en soles.</summary>
    public decimal PrecioBase { get; set; }

    /// <summary>Precio de cada kilo iniciado por encima del primero, en soles.</summary>
    public decimal PrecioKgAdicional { get; set; }

    /// <summary>Días hábiles (lunes a sábado) hasta la entrega.</summary>
    public int DiasEntrega { get; set; }
}
