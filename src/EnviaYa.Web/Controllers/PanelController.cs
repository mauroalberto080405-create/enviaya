using EnviaYa.Core.Comun;
using EnviaYa.Core.Servicios;
using EnviaYa.Web.Seguridad;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnviaYa.Web.Controllers;

/// <summary>Dashboard de operaciones: tarjetas del día y gráficos con Chart.js.</summary>
[Authorize(Roles = RolesSistema.Gestores)]
public class PanelController(IPanelService panel) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int dias = 14, CancellationToken ct = default)
    {
        // Solo los periodos del selector: ?dias=100000 no debe disparar una consulta enorme.
        if (!IPanelService.PeriodosDias.Contains(dias))
        {
            dias = 14;
        }

        var resultado = await panel.ObtenerResumenAsync(User.ComoUsuarioActual(), dias, ct);
        return resultado.Exito ? View(new PanelViewModel(resultado.Valor!)) : Forbid();
    }
}
