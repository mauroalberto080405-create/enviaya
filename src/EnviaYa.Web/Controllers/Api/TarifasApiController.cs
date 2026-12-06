using System.ComponentModel.DataAnnotations;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Web.Configuracion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnviaYa.Web.Controllers.Api;

/// <summary>
/// Cotización en vivo para el formulario de registro (fetch mientras el operador escribe).
/// Es pública porque las tarifas también lo son en la landing. El costo definitivo
/// se vuelve a calcular en el servidor al guardar: esto es solo una vista previa.
/// </summary>
[ApiController]
[Route("api/tarifas")]
[EnableRateLimiting(LimiteTasa.Cotizacion)]
public class TarifasApiController(ICotizacionService cotizador, TimeProvider reloj) : ControllerBase
{
    /// <summary>GET /api/tarifas/calcular?distritoId=2&amp;servicio=Estandar&amp;pesoKg=2.5</summary>
    [HttpGet("calcular")]
    [ProducesResponseType<CotizacionRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CotizacionRespuesta>> Calcular([FromQuery] CotizacionConsulta consulta, CancellationToken ct)
    {
        // [ApiController] ya respondió 400 si faltan datos o no cumplen [Range].
        var resultado = await cotizador.CotizarAsync(
            consulta.DistritoId, consulta.Servicio!.Value, consulta.PesoKg!.Value, reloj.GetUtcNow().UtcDateTime, ct);

        if (!resultado.Exito)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "No se pudo cotizar", detail: resultado.Error);
        }

        var c = resultado.Valor!;
        return new CotizacionRespuesta(c.Costo, c.DiasEntrega, c.FechaEntregaEstimada, c.Zona.Texto(), c.Distrito);
    }
}

public sealed class CotizacionConsulta
{
    [Range(1, int.MaxValue, ErrorMessage = "Elige un distrito.")]
    public int DistritoId { get; init; }

    [Required(ErrorMessage = "Elige el tipo de servicio.")]
    public TipoServicio? Servicio { get; init; }

    [Required(ErrorMessage = "Indica el peso.")]
    [Range(ReglasEnvio.PesoMinimoKg, ReglasEnvio.PesoMaximoKg, ErrorMessage = "El peso debe estar entre {1} y {2} kg.")]
    public decimal? PesoKg { get; init; }
}

/// <summary>Contrato JSON de la cotización (camelCase por defecto en System.Text.Json).</summary>
public sealed record CotizacionRespuesta(decimal Costo, int DiasEntrega, DateOnly FechaEntregaEstimada, string Zona, string Distrito);
