using System.ComponentModel.DataAnnotations;

namespace EcuaRutas.Api.DTOs.HojasRuta;

public class ActualizarDetallesHojaRutaDto
{
    [Required(ErrorMessage = "Los detalles son obligatorios.")]
    [MinLength(1, ErrorMessage = "La hoja debe tener al menos un detalle.")]
    public List<DetalleHojaRutaManualDto> Detalles { get; set; } = new();
}