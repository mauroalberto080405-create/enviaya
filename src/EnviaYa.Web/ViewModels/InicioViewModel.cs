using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;

namespace EnviaYa.Web.ViewModels;

/// <summary>Datos de la landing: tarifas reales de la base, agrupadas por zona.</summary>
public sealed record InicioViewModel(
    IReadOnlyList<TarifaZonaViewModel> Zonas,
    decimal DesdeEstandar,
    decimal DesdeExpress)
{
    public static InicioViewModel Desde(IReadOnlyList<Tarifa> tarifas, IReadOnlyList<Distrito> distritos)
    {
        var zonas = tarifas
            .GroupBy(t => t.Zona)
            .OrderBy(g => g.Key)
            .Select(g => new TarifaZonaViewModel(
                g.Key,
                distritos.Where(d => d.Zona == g.Key).Select(d => d.Nombre).Order().ToList(),
                g.Single(t => t.TipoServicio == TipoServicio.Estandar),
                g.Single(t => t.TipoServicio == TipoServicio.Express)))
            .ToList();

        return new InicioViewModel(
            zonas,
            tarifas.Where(t => t.TipoServicio == TipoServicio.Estandar).Min(t => t.PrecioBase),
            tarifas.Where(t => t.TipoServicio == TipoServicio.Express).Min(t => t.PrecioBase));
    }
}

public sealed record TarifaZonaViewModel(Zona Zona, IReadOnlyList<string> Distritos, Tarifa Estandar, Tarifa Express);
