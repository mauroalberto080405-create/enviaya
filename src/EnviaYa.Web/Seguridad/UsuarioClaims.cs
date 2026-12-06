using System.Security.Claims;
using EnviaYa.Core.Comun;
using EnviaYa.Core.Entidades;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EnviaYa.Web.Seguridad;

public static class UsuarioClaims
{
    /// <summary>Claim con el nombre para mostrar en la barra (evita consultar la BD en cada página).</summary>
    public const string Nombre = "enviaya:nombre";

    /// <summary>
    /// Traduce la cookie de Identity al tipo que entienden los servicios de Core.
    /// Así Core no depende de ASP.NET (y los servicios se prueban sin HTTP).
    /// </summary>
    public static UsuarioActual ComoUsuarioActual(this ClaimsPrincipal principal) => new(
        principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
        principal.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray());

    public static string NombreVisible(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(Nombre) ?? principal.Identity?.Name ?? string.Empty;
}

/// <summary>Agrega el nombre completo a la cookie al iniciar sesión.</summary>
public sealed class FabricaClaimsUsuario(
    UserManager<Usuario> usuarios, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> opciones)
    : UserClaimsPrincipalFactory<Usuario, IdentityRole>(usuarios, roles, opciones)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario usuario)
    {
        var identidad = await base.GenerateClaimsAsync(usuario);
        identidad.AddClaim(new Claim(UsuarioClaims.Nombre, usuario.NombreCompleto));
        return identidad;
    }
}
