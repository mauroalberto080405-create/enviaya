using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;

namespace EnviaYa.Infrastructure.Datos;

/// <summary>
/// Catálogos que necesita el sistema para funcionar (no son datos de demo).
/// Se insertan con HasData, así que forman parte de las migraciones.
/// Precios ficticios.
/// </summary>
public static class DatosReferencia
{
    public static readonly Distrito[] Distritos =
    [
        new() { Id = 1, Nombre = "Cercado de Lima", Zona = Zona.Centro },
        new() { Id = 2, Nombre = "Jesús María", Zona = Zona.Centro },
        new() { Id = 3, Nombre = "Lince", Zona = Zona.Centro },
        new() { Id = 4, Nombre = "San Isidro", Zona = Zona.Centro },
        new() { Id = 5, Nombre = "Miraflores", Zona = Zona.Centro },
        new() { Id = 6, Nombre = "Los Olivos", Zona = Zona.Norte },
        new() { Id = 7, Nombre = "San Martín de Porres", Zona = Zona.Norte },
        new() { Id = 8, Nombre = "Comas", Zona = Zona.Norte },
        new() { Id = 9, Nombre = "Santiago de Surco", Zona = Zona.Sur },
        new() { Id = 10, Nombre = "Chorrillos", Zona = Zona.Sur },
        new() { Id = 11, Nombre = "Ate", Zona = Zona.Este },
        new() { Id = 12, Nombre = "San Juan de Lurigancho", Zona = Zona.Este },
        new() { Id = 13, Nombre = "La Molina", Zona = Zona.Este },
        new() { Id = 14, Nombre = "Callao", Zona = Zona.Callao },
        new() { Id = 15, Nombre = "Bellavista", Zona = Zona.Callao }
    ];

    public static readonly Tarifa[] Tarifas =
    [
        new() { Id = 1, Zona = Zona.Centro, TipoServicio = TipoServicio.Estandar, PrecioBase = 10.00m, PrecioKgAdicional = 2.00m, DiasEntrega = 2 },
        new() { Id = 2, Zona = Zona.Norte, TipoServicio = TipoServicio.Estandar, PrecioBase = 12.00m, PrecioKgAdicional = 2.50m, DiasEntrega = 3 },
        new() { Id = 3, Zona = Zona.Sur, TipoServicio = TipoServicio.Estandar, PrecioBase = 12.00m, PrecioKgAdicional = 2.50m, DiasEntrega = 3 },
        new() { Id = 4, Zona = Zona.Este, TipoServicio = TipoServicio.Estandar, PrecioBase = 13.00m, PrecioKgAdicional = 2.50m, DiasEntrega = 3 },
        new() { Id = 5, Zona = Zona.Callao, TipoServicio = TipoServicio.Estandar, PrecioBase = 14.00m, PrecioKgAdicional = 3.00m, DiasEntrega = 3 },
        new() { Id = 6, Zona = Zona.Centro, TipoServicio = TipoServicio.Express, PrecioBase = 18.00m, PrecioKgAdicional = 3.00m, DiasEntrega = 1 },
        new() { Id = 7, Zona = Zona.Norte, TipoServicio = TipoServicio.Express, PrecioBase = 20.00m, PrecioKgAdicional = 3.50m, DiasEntrega = 1 },
        new() { Id = 8, Zona = Zona.Sur, TipoServicio = TipoServicio.Express, PrecioBase = 20.00m, PrecioKgAdicional = 3.50m, DiasEntrega = 1 },
        new() { Id = 9, Zona = Zona.Este, TipoServicio = TipoServicio.Express, PrecioBase = 21.00m, PrecioKgAdicional = 3.50m, DiasEntrega = 1 },
        new() { Id = 10, Zona = Zona.Callao, TipoServicio = TipoServicio.Express, PrecioBase = 22.00m, PrecioKgAdicional = 4.00m, DiasEntrega = 1 }
    ];
}
