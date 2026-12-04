using EcuaRutas.Api.Validaciones;
using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.Usuarios;

public class CrearUsuarioRequest
{
    [StringLength(20)]
    [CedulaEcuatoriana]
    public string? Cedula { get; set; }

    [Required]
    [StringLength(120)]
    public string Nombres { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string Apellidos { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    [CorreoValido]
    public string Correo { get; set; } = string.Empty;

    [StringLength(30)]
    [TelefonoValido]
    public string? Telefono { get; set; }

    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    [ContrasenaSegura]
    public string Password { get; set; } = string.Empty;

    [Range(1, long.MaxValue)]
    public long RolId { get; set; }

    public long? CooperativaId { get; set; }

    public bool Activo { get; set; } = true;
}