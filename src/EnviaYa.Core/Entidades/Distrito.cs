using EnviaYa.Core.Enums;

namespace EnviaYa.Core.Entidades;

public class Distrito
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public Zona Zona { get; set; }
}
