using EcuaRutas.Api.Validaciones;
using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.Auth;

public class RegistroClienteRequest
{
    [Required]
    [StringLength(10, MinimumLength = 10)]
    [CedulaEcuatoriana]
    public string Cedula { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Nombres { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Apellidos { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    [CorreoValido]
    public string Correo { get; set; } = string.Empty;

    [StringLength(20)]
    [TelefonoValido]
    public string? Telefono { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 8)]
    [ContrasenaSegura]
    public string Password { get; set; } = string.Empty;
}
