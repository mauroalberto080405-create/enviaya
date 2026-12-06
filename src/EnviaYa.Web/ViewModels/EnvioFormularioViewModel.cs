using System.ComponentModel.DataAnnotations;
using EnviaYa.Core.Entidades;
using EnviaYa.Core.Enums;
using EnviaYa.Core.Modelos;
using EnviaYa.Core.Reglas;

namespace EnviaYa.Web.ViewModels;

/// <summary>
/// Formulario de registro y edición. Las DataAnnotations validan en el navegador
/// (jQuery Validation) y otra vez en el servidor; las reglas de negocio (tarifa,
/// estado) siguen en el servicio. La entidad nunca llega directo a la vista.
/// </summary>
public sealed class EnvioFormularioViewModel
{
    private const string PatronTelefono = @"^(9\d{8}|\d{7})$";
    private const string MensajeTelefono = "Usa 9 dígitos de celular (9XXXXXXXX) o 7 de teléfono fijo, sin espacios.";

    /// <summary>Null al registrar; el id del envío al editar.</summary>
    public int? Id { get; set; }
    public string? Codigo { get; set; }

    [Display(Name = "Nombre del remitente")]
    [Required(ErrorMessage = "Ingresa el nombre del remitente.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string RemitenteNombre { get; set; } = string.Empty;

    [Display(Name = "Teléfono del remitente")]
    [Required(ErrorMessage = "Ingresa el teléfono del remitente.")]
    [RegularExpression(PatronTelefono, ErrorMessage = MensajeTelefono)]
    public string RemitenteTelefono { get; set; } = string.Empty;

    [Display(Name = "Nombre del destinatario")]
    [Required(ErrorMessage = "Ingresa el nombre del destinatario.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string DestinatarioNombre { get; set; } = string.Empty;

    [Display(Name = "Teléfono del destinatario")]
    [Required(ErrorMessage = "Ingresa el teléfono del destinatario.")]
    [RegularExpression(PatronTelefono, ErrorMessage = MensajeTelefono)]
    public string DestinatarioTelefono { get; set; } = string.Empty;

    [Display(Name = "Correo del destinatario (opcional)")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    [StringLength(256)]
    public string? DestinatarioEmail { get; set; }

    [Display(Name = "Dirección de entrega")]
    [Required(ErrorMessage = "Ingresa la dirección de entrega.")]
    [StringLength(200, ErrorMessage = "Máximo {1} caracteres.")]
    public string DireccionDestino { get; set; } = string.Empty;

    [Display(Name = "Distrito")]
    [Range(1, int.MaxValue, ErrorMessage = "Elige el distrito de destino.")]
    public int DistritoId { get; set; }

    [Display(Name = "Peso (kg)")]
    [Required(ErrorMessage = "Ingresa el peso.")]
    [Range(ReglasEnvio.PesoMinimoKg, ReglasEnvio.PesoMaximoKg, ErrorMessage = "El peso debe estar entre {1} y {2} kg.")]
    public decimal? PesoKg { get; set; }

    [Display(Name = "Servicio")]
    public TipoServicio TipoServicio { get; set; } = TipoServicio.Estandar;

    [Display(Name = "Observaciones (opcional)")]
    [StringLength(500, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Observaciones { get; set; }

    /// <summary>Catálogo para el select agrupado por zona (no viene del formulario).</summary>
    public IReadOnlyList<Distrito> Distritos { get; set; } = [];

    public bool EsEdicion => Id is not null;

    public DatosEnvio ADatos() => new(
        RemitenteNombre, RemitenteTelefono, DestinatarioNombre, DestinatarioTelefono,
        DestinatarioEmail, DireccionDestino, DistritoId, PesoKg ?? 0, TipoServicio, Observaciones);

    public static EnvioFormularioViewModel Desde(Envio e) => new()
    {
        Id = e.Id,
        Codigo = e.Codigo,
        RemitenteNombre = e.RemitenteNombre,
        RemitenteTelefono = e.RemitenteTelefono,
        DestinatarioNombre = e.DestinatarioNombre,
        DestinatarioTelefono = e.DestinatarioTelefono,
        DestinatarioEmail = e.DestinatarioEmail,
        DireccionDestino = e.DireccionDestino,
        DistritoId = e.DistritoId,
        PesoKg = e.PesoKg,
        TipoServicio = e.TipoServicio,
        Observaciones = e.Observaciones
    };
}
