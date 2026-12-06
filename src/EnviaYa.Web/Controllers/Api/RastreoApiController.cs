using EnviaYa.Core.Servicios;
using EnviaYa.Web.Configuracion;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnviaYa.Web.Controllers.Api;

/// <summary>
/// API JSON de rastreo. La consume la landing con fetch() y podría usarla
/// una app móvil o la web de un cliente.
/// </summary>
[ApiController]
[Route("api/rastreo")]
[EnableRateLimiting(LimiteTasa.Publico)]
public class RastreoApiController(IRastreoService rastreo) : ControllerBase
{
    [HttpGet("{codigo}")]
    [ProducesResponseType<RastreoRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RastreoRespuesta>> Obtener(string codigo, CancellationToken ct)
    {
        var info = await rastreo.BuscarAsync(codigo, ct);
        if (info is null)
        {
            // ProblemDetails (RFC 9457): el formato estándar de errores en APIs HTTP.
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Envío no encontrado",
                detail: "Revisa el código: tiene el formato EY-AAAA-NNNNNN.");
        }
        return RastreoRespuesta.Desde(info);
    }
}
