using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;
using EnviaYa.Core.Servicios;
using EnviaYa.Infrastructure.Datos;
using Microsoft.EntityFrameworkCore;

namespace EnviaYa.Infrastructure.Servicios;

public class EnvioService(
    EnviaYaDbContext db,
    ICotizacionService cotizador,
    INotificadorEnvios notificador,
    TimeProvider reloj) : IEnvioService
{
    // Si dos operadores registran a la vez pueden calcular el mismo correlativo;
    // el índice único lo impide y aquí se reintenta con el siguiente número.
    private const int MaxIntentosCodigo = 3;

    public async Task<Resultado<Envio>> CrearAsync(DatosEnvio datos, UsuarioActual usuario, CancellationToken ct = default)
    {
        if (!usuario.PuedeGestionar)
        {
            return Resultado<Envio>.NoAutorizado();
        }

        var ahora = Ahora();
        var cotizacion = await cotizador.CotizarAsync(datos.DistritoId, datos.TipoServicio, datos.PesoKg, ahora, ct);
        if (!cotizacion.Exito)
        {
            return Resultado<Envio>.Falla(cotizacion.Error!);
        }

        var envio = new Envio
        {
            Estado = EstadoEnvio.Registrado,
            FechaRegistro = ahora,
            CreadoPorId = usuario.Id
        };
        AplicarDatos(envio, datos, cotizacion.Valor!);
        envio.Eventos.Add(NuevoEvento(EstadoEnvio.Registrado, ahora, usuario.Id, null));

        var anio = HoraLima.DesdeUtc(ahora).Year;
        db.Envios.Add(envio);
        for (var intento = 1; ; intento++)
        {
            envio.Codigo = await SiguienteCodigoAsync(anio, ct);
            try
            {
                await db.SaveChangesAsync(ct);
                return Resultado<Envio>.Ok(envio);
            }
            catch (DbUpdateException) when (intento < MaxIntentosCodigo)
            {
                // Código duplicado por concurrencia: se vuelve a calcular.
            }
        }
    }

    public async Task<Resultado> EditarAsync(int envioId, DatosEnvio datos, UsuarioActual usuario, CancellationToken ct = default)
    {
        if (!usuario.PuedeGestionar)
        {
            return Resultado.NoAutorizado();
        }

        var envio = await db.Envios.FirstOrDefaultAsync(e => e.Id == envioId, ct);
        if (envio is null)
        {
            return Resultado.NoEncontrado("El envío no existe.");
        }
        if (envio.Anulado)
        {
            return Resultado.Falla("No se puede editar un envío anulado.");
        }
        if (TransicionesEstado.EsFinal(envio.Estado))
        {
            return Resultado.Falla($"No se puede editar un envío {envio.Estado.Texto().ToLowerInvariant()}.");
        }

        // Se recotiza con la fecha de registro original: cambiar el peso o el distrito
        // cambia el costo, pero no "reinicia" el plazo de entrega.
        var cotizacion = await cotizador.CotizarAsync(datos.DistritoId, datos.TipoServicio, datos.PesoKg, envio.FechaRegistro, ct);
        if (!cotizacion.Exito)
        {
            return Resultado.Falla(cotizacion.Error!);
        }

        AplicarDatos(envio, datos, cotizacion.Valor!);
        await db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> CambiarEstadoAsync(int envioId, CambioEstado cambio, UsuarioActual usuario, CancellationToken ct = default)
    {
        var envio = await db.Envios.FirstOrDefaultAsync(e => e.Id == envioId, ct);
        var acceso = VerificarAcceso(envio, usuario);
        if (!acceso.Exito)
        {
            return acceso;
        }

        if (envio!.Anulado)
        {
            return Resultado.Falla("El envío está anulado.");
        }
        if (!usuario.PuedeGestionar && !TransicionesEstado.MarcablesPorRepartidor.Contains(cambio.Nuevo))
        {
            return Resultado.NoAutorizado("Un repartidor solo puede marcar En reparto, Entregado o Incidencia.");
        }
        if (!TransicionesEstado.EsValida(envio.Estado, cambio.Nuevo))
        {
            return Resultado.Falla($"No se puede pasar de {envio.Estado.Texto()} a {cambio.Nuevo.Texto()}.");
        }

        var descripcion = cambio.Descripcion?.Trim();
        if (descripcion?.Length > ReglasEnvio.DescripcionMaxima)
        {
            return Resultado.Falla($"La descripción admite hasta {ReglasEnvio.DescripcionMaxima} caracteres.");
        }

        var ahora = Ahora();
        switch (cambio.Nuevo)
        {
            case EstadoEnvio.EnReparto when envio.RepartidorId is null:
                return Resultado.Falla("Asigna un repartidor antes de pasar el envío a reparto.");

            case EstadoEnvio.Entregado:
                var recibidoPor = cambio.RecibidoPor?.Trim();
                if (string.IsNullOrEmpty(recibidoPor))
                {
                    return Resultado.Falla("Indica el nombre de quien recibe el paquete.");
                }
                envio.RecibidoPor = recibidoPor;
                envio.FechaEntrega = ahora;
                break;

            case EstadoEnvio.Incidencia when string.IsNullOrEmpty(descripcion):
                return Resultado.Falla("Describe el motivo de la incidencia.");
        }

        envio.Estado = cambio.Nuevo;
        db.EventosEnvio.Add(NuevoEvento(cambio.Nuevo, ahora, usuario.Id, descripcion, envio.Id));
        await db.SaveChangesAsync(ct);

        // Después de guardar: si el guardado falla, el cliente no recibe un aviso de algo que no pasó.
        notificador.EstadoCambiado(envio);
        return Resultado.Ok();
    }

    public async Task<Resultado> AsignarRepartidorAsync(int envioId, string repartidorId, UsuarioActual usuario, CancellationToken ct = default)
    {
        if (!usuario.PuedeGestionar)
        {
            return Resultado.NoAutorizado();
        }

        var envio = await db.Envios.FirstOrDefaultAsync(e => e.Id == envioId, ct);
        if (envio is null)
        {
            return Resultado.NoEncontrado("El envío no existe.");
        }
        if (envio.Anulado || TransicionesEstado.EsFinal(envio.Estado))
        {
            return Resultado.Falla("Solo se puede asignar repartidor a envíos activos.");
        }

        var esRepartidorActivo = await (
            from u in db.Users
            join ur in db.UserRoles on u.Id equals ur.UserId
            join r in db.Roles on ur.RoleId equals r.Id
            where u.Id == repartidorId && u.Activo && r.Name == RolesSistema.Repartidor
            select u.Id).AnyAsync(ct);
        if (!esRepartidorActivo)
        {
            return Resultado.Falla("El usuario elegido no es un repartidor activo.");
        }

        envio.RepartidorId = repartidorId;
        await db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> AnularAsync(int envioId, UsuarioActual usuario, CancellationToken ct = default)
    {
        if (!usuario.EsAdmin)
        {
            return Resultado.NoAutorizado("Solo un administrador puede anular envíos.");
        }

        var envio = await db.Envios.FirstOrDefaultAsync(e => e.Id == envioId, ct);
        if (envio is null)
        {
            return Resultado.NoEncontrado("El envío no existe.");
        }
        if (envio.Anulado)
        {
            return Resultado.Falla("El envío ya está anulado.");
        }
        if (envio.Estado == EstadoEnvio.Entregado)
        {
            return Resultado.Falla("No se puede anular un envío entregado.");
        }

        envio.Anulado = true;
        await db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado<Envio>> ObtenerAsync(int envioId, UsuarioActual usuario, CancellationToken ct = default)
    {
        var envio = await db.Envios.AsNoTracking()
            .Include(e => e.Distrito)
            .Include(e => e.Repartidor)
            .Include(e => e.CreadoPor)
            .Include(e => e.Eventos.OrderBy(ev => ev.Fecha)).ThenInclude(ev => ev.Usuario)
            .FirstOrDefaultAsync(e => e.Id == envioId, ct);

        var acceso = VerificarAcceso(envio, usuario);
        return acceso.Exito
            ? Resultado<Envio>.Ok(envio!)
            : Resultado<Envio>.Falla(acceso.Error!, acceso.Tipo!.Value);
    }

    public async Task<Resultado<Pagina<EnvioResumen>>> BuscarAsync(
        FiltroEnvios filtro, UsuarioActual usuario, int tamanoPagina = 15, CancellationToken ct = default)
    {
        if (!usuario.PuedeGestionar)
        {
            return Resultado<Pagina<EnvioResumen>>.NoAutorizado();
        }
        if (filtro.Desde > filtro.Hasta)
        {
            return Resultado<Pagina<EnvioResumen>>.Falla("La fecha «desde» no puede ser posterior a la fecha «hasta».");
        }

        var consulta = db.Envios.AsNoTracking();

        if (!filtro.IncluirAnulados)
        {
            consulta = consulta.Where(e => !e.Anulado);
        }

        var texto = filtro.Texto?.Trim();
        if (!string.IsNullOrEmpty(texto))
        {
            if (CodigoEnvio.EsValido(texto))
            {
                // Un código completo se busca exacto (usa el índice único).
                var codigo = CodigoEnvio.Normalizar(texto);
                consulta = consulta.Where(e => e.Codigo == codigo);
            }
            else
            {
                // EF Core lo traduce a LIKE '%texto%' parametrizado (sin inyección SQL).
                consulta = consulta.Where(e =>
                    e.Codigo.Contains(texto)
                    || e.DestinatarioNombre.Contains(texto)
                    || e.RemitenteNombre.Contains(texto)
                    || e.DestinatarioTelefono.Contains(texto)
                    || e.RemitenteTelefono.Contains(texto));
            }
        }

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(e => e.Estado == estado);
        }
        if (filtro.Zona is { } zona)
        {
            consulta = consulta.Where(e => e.Distrito.Zona == zona);
        }
        if (filtro.Desde is { } desde)
        {
            var inicio = HoraLima.InicioDelDiaUtc(desde);
            consulta = consulta.Where(e => e.FechaRegistro >= inicio);
        }
        if (filtro.Hasta is { } hasta)
        {
            var fin = HoraLima.InicioDelDiaUtc(hasta.AddDays(1));
            consulta = consulta.Where(e => e.FechaRegistro < fin);
        }
        if (filtro.RepartidorId == FiltroEnvios.SinRepartidor)
        {
            consulta = consulta.Where(e => e.RepartidorId == null);
        }
        else if (!string.IsNullOrEmpty(filtro.RepartidorId))
        {
            consulta = consulta.Where(e => e.RepartidorId == filtro.RepartidorId);
        }

        var total = await consulta.CountAsync(ct);
        var pagina = Math.Clamp(filtro.Pagina, 1, Math.Max(1, (int)Math.Ceiling(total / (double)tamanoPagina)));

        var items = await consulta
            .OrderByDescending(e => e.FechaRegistro).ThenByDescending(e => e.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .Select(e => new EnvioResumen(
                e.Id, e.Codigo, e.DestinatarioNombre, e.Distrito.Nombre, e.Distrito.Zona,
                e.TipoServicio, e.Costo, e.Estado, e.FechaRegistro, e.FechaEntregaEstimada,
                e.Repartidor != null ? e.Repartidor.NombreCompleto : null, e.Anulado))
            .ToListAsync(ct);

        return Resultado<Pagina<EnvioResumen>>.Ok(new Pagina<EnvioResumen>(items, total, pagina, tamanoPagina));
    }

    public async Task<IReadOnlyList<Envio>> ListarDeRepartidorAsync(UsuarioActual repartidor, CancellationToken ct = default)
    {
        if (!repartidor.EsRepartidor)
        {
            return [];
        }

        // Pendientes (no finales) + los entregados hoy, para que vea su avance del día.
        var inicioHoy = HoraLima.InicioDelDiaUtc(HoraLima.Fecha(Ahora()));
        return await db.Envios.AsNoTracking()
            .Include(e => e.Distrito)
            .Where(e => e.RepartidorId == repartidor.Id && !e.Anulado)
            .Where(e => e.Estado == EstadoEnvio.Recogido
                     || e.Estado == EstadoEnvio.EnTransito
                     || e.Estado == EstadoEnvio.EnReparto
                     || e.Estado == EstadoEnvio.Incidencia
                     || (e.Estado == EstadoEnvio.Entregado && e.FechaEntrega >= inicioHoy))
            .OrderBy(e => e.Estado == EstadoEnvio.EnReparto ? 0 : e.Estado == EstadoEnvio.Entregado ? 2 : 1)
            .ThenBy(e => e.FechaEntregaEstimada)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Autorización por recurso: gestores ven todo; un repartidor solo lo asignado a él.
    /// Para envíos ajenos responde "no existe" (no "prohibido") para no revelar qué códigos existen.
    /// </summary>
    private static Resultado VerificarAcceso(Envio? envio, UsuarioActual usuario)
    {
        if (envio is null)
        {
            return Resultado.NoEncontrado("El envío no existe.");
        }
        if (usuario.PuedeGestionar)
        {
            return Resultado.Ok();
        }
        return usuario.EsRepartidor && envio.RepartidorId == usuario.Id
            ? Resultado.Ok()
            : Resultado.NoEncontrado("El envío no existe.");
    }

    private async Task<string> SiguienteCodigoAsync(int anio, CancellationToken ct)
    {
        var prefijo = CodigoEnvio.Prefijo(anio);
        var ultimo = await db.Envios
            .Where(e => e.Codigo.StartsWith(prefijo))
            .OrderByDescending(e => e.Codigo)
            .Select(e => e.Codigo)
            .FirstOrDefaultAsync(ct);
        return CodigoEnvio.Formatear(anio, (CodigoEnvio.Correlativo(ultimo) ?? 0) + 1);
    }

    private static void AplicarDatos(Envio envio, DatosEnvio datos, Cotizacion cotizacion)
    {
        envio.RemitenteNombre = datos.RemitenteNombre.Trim();
        envio.RemitenteTelefono = datos.RemitenteTelefono.Trim();
        envio.DestinatarioNombre = datos.DestinatarioNombre.Trim();
        envio.DestinatarioTelefono = datos.DestinatarioTelefono.Trim();
        envio.DestinatarioEmail = string.IsNullOrWhiteSpace(datos.DestinatarioEmail) ? null : datos.DestinatarioEmail.Trim();
        envio.DireccionDestino = datos.DireccionDestino.Trim();
        envio.DistritoId = datos.DistritoId;
        envio.PesoKg = datos.PesoKg;
        envio.TipoServicio = datos.TipoServicio;
        envio.Observaciones = string.IsNullOrWhiteSpace(datos.Observaciones) ? null : datos.Observaciones.Trim();
        envio.Costo = cotizacion.Costo;
        envio.FechaEntregaEstimada = cotizacion.FechaEntregaEstimada;
    }

    internal static EventoEnvio NuevoEvento(EstadoEnvio estado, DateTime fechaUtc, string? usuarioId, string? descripcion, int envioId = 0) => new()
    {
        EnvioId = envioId,
        Estado = estado,
        Fecha = fechaUtc,
        UsuarioId = usuarioId,
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? DescripcionPorDefecto(estado) : descripcion
    };

    internal static string DescripcionPorDefecto(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.Registrado => "Envío registrado en EnvíaYa.",
        EstadoEnvio.Recogido => "Paquete recogido por EnvíaYa.",
        EstadoEnvio.EnTransito => "Paquete en el centro de distribución.",
        EstadoEnvio.EnReparto => "El repartidor salió a entregar tu paquete.",
        EstadoEnvio.Entregado => "Paquete entregado.",
        EstadoEnvio.Incidencia => "Hubo un problema con la entrega.",
        EstadoEnvio.Devuelto => "Paquete devuelto al remitente.",
        _ => estado.Texto()
    };

    private DateTime Ahora() => reloj.GetUtcNow().UtcDateTime;
}
