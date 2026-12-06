using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Web.Configuracion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnviaYa.Web.Controllers;

/// <summary>Rastreo público: no requiere cuenta y no muestra datos personales.</summary>
[EnableRateLimiting(LimiteTasa.Publico)]
public class RastreoController(IRastreoService rastreo) : Controller
{
    /// <summary>
    /// Destino del formulario de búsqueda cuando no hay JavaScript (GET /rastreo?codigo=...):
    /// redirige a la URL limpia /rastreo/{codigo}, que se puede compartir.
    /// </summary>
    [HttpGet("rastreo")]
    public IActionResult Index(string? codigo) =>
        string.IsNullOrWhiteSpace(codigo)
            ? View()
            : RedirectToAction(nameof(Detalle), new { codigo = CodigoEnvio.Normalizar(codigo) });

    [HttpGet("rastreo/{codigo}")]
    public async Task<IActionResult> Detalle(string codigo, CancellationToken ct)
    {
        var info = await rastreo.BuscarAsync(codigo, ct);
        if (info is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Index", CodigoEnvio.Normalizar(codigo));
        }
        return View(info);
    }
}
