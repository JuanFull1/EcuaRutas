using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.Pagos;

public class RevisionPagoRequest
{
    [StringLength(
        500,
        ErrorMessage = "La observación no puede superar los 500 caracteres.")]
    public string? Observacion { get; set; }
}