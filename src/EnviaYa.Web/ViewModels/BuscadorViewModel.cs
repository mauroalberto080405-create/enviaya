namespace EnviaYa.Web.ViewModels;

/// <summary>Parcial _Buscador. Rapido = consulta la API con fetch y muestra el resultado en la misma página.</summary>
public sealed record BuscadorViewModel(string? Codigo = null, bool Rapido = false);
