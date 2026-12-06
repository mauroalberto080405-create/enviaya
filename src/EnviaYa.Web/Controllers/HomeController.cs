using System.Diagnostics;
using EnviaYa.Core.Servicios;
using EnviaYa.Web.Models;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EnviaYa.Web.Controllers;

public class HomeController(ICatalogoService catalogo) : Controller
{
    /// <summary>Landing pública: las tarifas se leen de la base, no están escritas en la vista.</summary>
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var tarifas = await catalogo.ListarTarifasAsync(ct);
        var distritos = await catalogo.ListarDistritosAsync(ct);
        return View(InicioViewModel.Desde(tarifas, distritos));
    }

    /// <summary>Página amigable para 404, 403, 429… (UseStatusCodePagesWithReExecute).</summary>
    [Route("estado/{codigo:int}")]
    public IActionResult Estado(int codigo)
    {
        Response.StatusCode = codigo;
        return View(codigo);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
