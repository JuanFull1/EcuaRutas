using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.Usuarios;

public sealed class CrearOficinistaCooperativaRequest
{
    [Required, RegularExpression(@"^[0-9]{10}$", ErrorMessage = "Ingresa una cédula de 10 dígitos.")]
    public string Cedula { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Nombres { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Apellidos { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Correo { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Telefono { get; set; }

    [Required, StringLength(100, MinimumLength = 10)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public sealed class ActualizarOficinistaCooperativaRequest
{
    [Required, RegularExpression(@"^[0-9]{10}$", ErrorMessage = "Ingresa una cédula de 10 dígitos.")]
    public string Cedula { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Nombres { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Apellidos { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Correo { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Telefono { get; set; }
}

public sealed class CambiarPasswordOficinistaRequest
{
    [Required, StringLength(100, MinimumLength = 10)]
    public string NuevaPassword { get; set; } = string.Empty;

    [Required, Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}
