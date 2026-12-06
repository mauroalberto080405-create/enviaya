namespace EnviaYa.Core.Reglas;

/// <summary>
/// Límites del negocio compartidos por servicios y ViewModels
/// (los atributos [Range] necesitan constantes double).
/// </summary>
public static class ReglasEnvio
{
    public const double PesoMinimoKg = 0.1;
    public const double PesoMaximoKg = 50;
    public const int DescripcionMaxima = 300;
}
