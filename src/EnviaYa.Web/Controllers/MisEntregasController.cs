using EnviaYa.Core.Comun;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Servicios;
using EnviaYa.Web.Presentacion;
using EnviaYa.Web.Seguridad;
using EnviaYa.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnviaYa.Web.Controllers;

/// <summary>
/// Vista móvil del repartidor. El rol se exige aquí y, además, el servicio comprueba que
/// cada envío sea suyo: aunque alguien envíe a mano el Id de otro envío, recibe 404.
/// </summary>
[Authorize(Roles = RolesSistema.Repartidor)]
public class MisEntregasController(IEnvioService envios, TimeProvider reloj) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var lista = await envios.ListarDeRepartidorAsync(User.ComoUsuarioActual(), ct);
        return View(MisEntregasViewModel.Desde(lista, HoraLima.Fecha(reloj.GetUtcNow().UtcDateTime)));
    }

    [HttpPost]
    public async Task<IActionResult> Marcar(MarcarEntregaViewModel modelo, CancellationToken ct)
    {
        if (!ModelState.IsValid || modelo.Estado is null)
        {
            TempData[Avisos.Error] = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                                     ?? "Datos incompletos.";
            return VolverA(modelo.Id);
        }

        string? descripcion = null;
        if (modelo.Estado == EstadoEnvio.Incidencia)
        {
            descripcion = modelo.DescripcionIncidencia();
            if (descripcion is null)
            {
                TempData[Avisos.Error] = "Elige el motivo de la incidencia o descríbelo.";
                return VolverA(modelo.Id);
            }
        }

        var resultado = await envios.CambiarEstadoAsync(
            modelo.Id, new CambioEstado(modelo.Estado.Value, modelo.RecibidoPor, descripcion), User.ComoUsuarioActual(), ct);

        switch (resultado.Tipo)
        {
            case TipoFalla.NoEncontrado:
                return NotFound();
            case TipoFalla.NoAutorizado:
                return Forbid();
            case TipoFalla.Validacion:
                TempData[Avisos.Error] = resultado.Error;
                return VolverA(modelo.Id);
        }

        TempData[Avisos.Exito] = modelo.Estado switch
        {
            EstadoEnvio.Entregado => "¡Entrega registrada!",
            EstadoEnvio.Incidencia => "Incidencia registrada. El equipo de operaciones la revisará.",
            _ => "Envío en reparto."
        };
        return VolverA(modelo.Id);
    }

    /// <summary>Post/Redirect/Get, volviendo a la tarjeta del envío (ancla #envio-{id}).</summary>
    private RedirectResult VolverA(int id) => Redirect(Url.Action(nameof(Index)) + $"#envio-{id}");
}
