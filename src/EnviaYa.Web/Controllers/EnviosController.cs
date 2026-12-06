using System.Text;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Documentos;
using EnviaYa.Web.Presentacion;
using EnviaYa.Web.Seguridad;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace EnviaYa.Web.Controllers;

/// <summary>
/// Gestión de envíos para Admin y Operador. El controlador solo coordina:
/// valida el formulario, llama al servicio y traduce el Resultado a HTTP.
/// Las reglas (costo, estados, permisos por recurso) viven en EnvioService.
/// </summary>
[Authorize(Roles = RolesSistema.Gestores)]
public class EnviosController(
    IEnvioService envios,
    ICatalogoService catalogo,
    IGuiaPdfService guias,
    IEnlacesPublicos enlaces,
    TimeProvider reloj) : Controller
{
    private const int TamanoPagina = 15;
    private const int MaxFilasExportacion = 5000;

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] FiltroEnvios filtro, CancellationToken ct)
    {
        var resultado = await envios.BuscarAsync(filtro, User.ComoUsuarioActual(), TamanoPagina, ct);
        if (!resultado.Exito)
        {
            if (resultado.Tipo != TipoFalla.Validacion)
            {
                return ResultadoHttp(resultado);
            }
            // Filtro incoherente (fechas invertidas): se avisa y se muestra todo.
            TempData[Avisos.Error] = resultado.Error;
            filtro = new FiltroEnvios();
            resultado = await envios.BuscarAsync(filtro, User.ComoUsuarioActual(), TamanoPagina, ct);
        }

        return View(new EnviosListaViewModel
        {
            Filtro = filtro,
            Resultado = resultado.Valor!,
            Repartidores = await catalogo.ListarRepartidoresAsync(soloActivos: false, ct)
        });
    }

    /// <summary>Descarga la lista filtrada en CSV (abre directo en Excel).</summary>
    [HttpGet]
    public async Task<IActionResult> Exportar([FromQuery] FiltroEnvios filtro, CancellationToken ct)
    {
        var resultado = await envios.BuscarAsync(filtro with { Pagina = 1 }, User.ComoUsuarioActual(), MaxFilasExportacion, ct);
        if (!resultado.Exito)
        {
            return ResultadoHttp(resultado);
        }

        var csv = CsvEnvios.Generar(resultado.Valor!.Items);
        var nombre = $"envios-{HoraLima.Fecha(reloj.GetUtcNow().UtcDateTime):yyyy-MM-dd}.csv";
        // BOM UTF-8 para que Excel muestre bien tildes y eñes.
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", nombre);
    }

    [HttpGet]
    public async Task<IActionResult> Crear(CancellationToken ct) =>
        View(await ConCatalogoAsync(new EnvioFormularioViewModel(), ct));

    [HttpPost]
    public async Task<IActionResult> Crear(EnvioFormularioViewModel modelo, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(await ConCatalogoAsync(modelo, ct));
        }

        var resultado = await envios.CrearAsync(modelo.ADatos(), User.ComoUsuarioActual(), ct);
        if (!resultado.Exito)
        {
            if (resultado.Tipo != TipoFalla.Validacion)
            {
                return ResultadoHttp(resultado);
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
            return View(await ConCatalogoAsync(modelo, ct));
        }

        var envio = resultado.Valor!;
        TempData[Avisos.Exito] = $"Envío {envio.Codigo} registrado. Costo: {Formato.Soles(envio.Costo)}.";
        // Post/Redirect/Get: recargar la página no vuelve a registrar el envío.
        return RedirectToAction(nameof(Detalle), new { id = envio.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Detalle(int id, CancellationToken ct)
    {
        var usuario = User.ComoUsuarioActual();
        var resultado = await envios.ObtenerAsync(id, usuario, ct);
        if (!resultado.Exito)
        {
            return ResultadoHttp(resultado);
        }

        var envio = resultado.Valor!;
        return View(new EnvioDetalleViewModel
        {
            Envio = envio,
            Eventos = envio.Eventos.Select(EventoLinea.Desde).ToList(),
            Siguientes = TransicionesEstado.Siguientes(envio.Estado),
            Repartidores = await catalogo.ListarRepartidoresAsync(soloActivos: true, ct),
            EsAdmin = usuario.EsAdmin,
            QrSvg = CodigoQr.Svg(enlaces.Rastreo(envio.Codigo))
        });
    }

    /// <summary>Guía de envío en PDF. Se abre en el visor del navegador, desde donde se imprime.</summary>
    [HttpGet]
    public async Task<IActionResult> Guia(int id, CancellationToken ct)
    {
        var resultado = await envios.ObtenerAsync(id, User.ComoUsuarioActual(), ct);
        if (!resultado.Exito)
        {
            return ResultadoHttp(resultado);
        }

        var envio = resultado.Valor!;
        var pdf = guias.Generar(envio, enlaces.Rastreo(envio.Codigo));

        // "inline" para verla e imprimirla; el nombre se usa si se descarga.
        Response.Headers.ContentDisposition =
            new ContentDispositionHeaderValue("inline") { FileNameStar = $"guia-{envio.Codigo}.pdf" }.ToString();
        Response.Headers.CacheControl = "no-store"; // trae datos personales: que no quede en cachés compartidas
        return File(pdf, "application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id, CancellationToken ct)
    {
        var resultado = await envios.ObtenerAsync(id, User.ComoUsuarioActual(), ct);
        if (!resultado.Exito)
        {
            return ResultadoHttp(resultado);
        }

        var envio = resultado.Valor!;
        if (envio.Anulado || TransicionesEstado.EsFinal(envio.Estado))
        {
            TempData[Avisos.Error] = "Este envío ya no se puede editar.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(await ConCatalogoAsync(EnvioFormularioViewModel.Desde(envio), ct));
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, EnvioFormularioViewModel modelo, CancellationToken ct)
    {
        modelo.Id = id;
        if (!ModelState.IsValid)
        {
            return View(await ConCatalogoAsync(modelo, ct));
        }

        var resultado = await envios.EditarAsync(id, modelo.ADatos(), User.ComoUsuarioActual(), ct);
        if (!resultado.Exito)
        {
            if (resultado.Tipo != TipoFalla.Validacion)
            {
                return ResultadoHttp(resultado);
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
            return View(await ConCatalogoAsync(modelo, ct));
        }

        TempData[Avisos.Exito] = "Cambios guardados. El costo se recalculó con la tarifa vigente.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstado(int id, [Bind(Prefix = nameof(EnvioDetalleViewModel.CambioEstado))] CambioEstadoViewModel cambio, CancellationToken ct)
    {
        if (!ModelState.IsValid || cambio.Nuevo is null)
        {
            TempData[Avisos.Error] = PrimerError() ?? "Elige el nuevo estado.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        var resultado = await envios.CambiarEstadoAsync(
            id, new CambioEstado(cambio.Nuevo.Value, cambio.RecibidoPor, cambio.Descripcion), User.ComoUsuarioActual(), ct);
        return VolverAlDetalle(id, resultado, $"Estado actualizado a «{cambio.Nuevo.Value.Texto()}».");
    }

    [HttpPost]
    public async Task<IActionResult> AsignarRepartidor(int id, string? repartidorId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(repartidorId))
        {
            TempData[Avisos.Error] = "Elige un repartidor.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        var resultado = await envios.AsignarRepartidorAsync(id, repartidorId, User.ComoUsuarioActual(), ct);
        return VolverAlDetalle(id, resultado, "Repartidor asignado.");
    }

    /// <summary>Borrado lógico. El rol se exige aquí y otra vez en el servicio (defensa en profundidad).</summary>
    [HttpPost]
    [Authorize(Roles = RolesSistema.Admin)]
    public async Task<IActionResult> Anular(int id, CancellationToken ct)
    {
        var resultado = await envios.AnularAsync(id, User.ComoUsuarioActual(), ct);
        return VolverAlDetalle(id, resultado, "Envío anulado. Ya no aparece en la lista por defecto.");
    }

    private IActionResult VolverAlDetalle(int id, Resultado resultado, string mensajeExito)
    {
        if (resultado.Exito)
        {
            TempData[Avisos.Exito] = mensajeExito;
        }
        else if (resultado.Tipo == TipoFalla.Validacion)
        {
            TempData[Avisos.Error] = resultado.Error;
        }
        else
        {
            return ResultadoHttp(resultado);
        }
        return RedirectToAction(nameof(Detalle), new { id });
    }

    /// <summary>NoEncontrado → 404 y NoAutorizado → 403 (con la página de error del sitio).</summary>
    private IActionResult ResultadoHttp(Resultado resultado) => resultado.Tipo switch
    {
        TipoFalla.NoEncontrado => NotFound(),
        TipoFalla.NoAutorizado => Forbid(),
        _ => BadRequest()
    };

    private async Task<EnvioFormularioViewModel> ConCatalogoAsync(EnvioFormularioViewModel modelo, CancellationToken ct)
    {
        modelo.Distritos = await catalogo.ListarDistritosAsync(ct);
        return modelo;
    }

    private string? PrimerError() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m));
}
