using EcuaRutas.Api.Validaciones;
using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.Cooperativas;

public class ActualizarCooperativaAdminRequest
{
    [Required(
        ErrorMessage = "El nombre de la cooperativa es obligatorio."
    )]
    [StringLength(
        150,
        ErrorMessage = "El nombre no puede superar los 150 caracteres."
    )]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(
        20,
        ErrorMessage = "El RUC no puede superar los 20 caracteres."
    )]
    [RucEcuatoriano]
    public string? Ruc { get; set; }

    // Frecuencias que la cooperativa puede destacar. Omitir para no cambiarlo.
    [Range(
        0,
        1000,
        ErrorMessage = "Los cupos publicitarios deben estar entre 0 y 1000."
    )]
    public int? CuposPublicidad { get; set; }
}
