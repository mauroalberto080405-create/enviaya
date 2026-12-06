using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Modelos;

namespace EnviaYa.Core.Servicios;

/// <summary>Casos de uso de envíos. Aquí viven las reglas; los controladores solo coordinan.</summary>
public interface IEnvioService
{
    Task<Resultado<Envio>> CrearAsync(DatosEnvio datos, UsuarioActual usuario, CancellationToken ct = default);

    Task<Resultado> EditarAsync(int envioId, DatosEnvio datos, UsuarioActual usuario, CancellationToken ct = default);

    Task<Resultado> CambiarEstadoAsync(int envioId, CambioEstado cambio, UsuarioActual usuario, CancellationToken ct = default);

    Task<Resultado> AsignarRepartidorAsync(int envioId, string repartidorId, UsuarioActual usuario, CancellationToken ct = default);

    Task<Resultado> AnularAsync(int envioId, UsuarioActual usuario, CancellationToken ct = default);

    /// <summary>Detalle con distrito, repartidor e historial. Un repartidor solo obtiene los suyos.</summary>
    Task<Resultado<Envio>> ObtenerAsync(int envioId, UsuarioActual usuario, CancellationToken ct = default);

    /// <summary>Lista paginada con filtros, del más reciente al más antiguo. Solo gestores.</summary>
    Task<Resultado<Pagina<EnvioResumen>>> BuscarAsync(FiltroEnvios filtro, UsuarioActual usuario, int tamanoPagina = 15, CancellationToken ct = default);

    /// <summary>Entregas pendientes y del día del repartidor que llama.</summary>
    Task<IReadOnlyList<Envio>> ListarDeRepartidorAsync(UsuarioActual repartidor, CancellationToken ct = default);
}
