using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.MarcasBuses;

public sealed class MarcaBusRequest
{
    [Required(ErrorMessage = "El tipo es obligatorio.")]
    [RegularExpression("^(CHASIS|CARROCERIA)$", ErrorMessage = "El tipo debe ser CHASIS o CARROCERIA.")]
    public string Tipo { get; set; } = "CHASIS";

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
