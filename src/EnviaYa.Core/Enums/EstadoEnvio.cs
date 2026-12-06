namespace EnviaYa.Core.Enums;

/// <summary>
/// Ciclo de vida de un envío. El flujo normal es
/// Registrado → Recogido → EnTransito → EnReparto → Entregado;
/// Incidencia y Devuelto cubren los problemas.
/// Las transiciones permitidas viven en <see cref="Reglas.TransicionesEstado"/>.
/// </summary>
public enum EstadoEnvio
{
    Registrado = 0,
    Recogido = 1,
    EnTransito = 2,
    EnReparto = 3,
    Entregado = 4,
    Incidencia = 5,
    Devuelto = 6
}
