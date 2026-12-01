namespace EcuaRutas.Api.DTOs.Pagos;

public class PagoRespuestaDto
{
    public long Id { get; set; }

    public long VentaId { get; set; }

    public string Metodo { get; set; } = string.Empty;

    public decimal Monto { get; set; }

    public string Estado { get; set; } = string.Empty;

    public bool ComprobanteDisponible { get; set; }

    public string? Observacion { get; set; }

    public DateTime CreadoEn { get; set; }

    public DateTime? ValidadoEn { get; set; }
}