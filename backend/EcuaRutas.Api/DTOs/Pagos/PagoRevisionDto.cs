namespace EcuaRutas.Api.DTOs.Pagos;

public class PagoRevisionDto
{
    public long PagoId { get; set; }

    public long VentaId { get; set; }

    public string CodigoVenta { get; set; } = string.Empty;

    public string Metodo { get; set; } = string.Empty;

    public decimal Monto { get; set; }

    public string Estado { get; set; } = string.Empty;

    public bool ComprobanteDisponible { get; set; }

    public string? Observacion { get; set; }

    public DateTime CreadoEn { get; set; }

    public DateTime? ValidadoEn { get; set; }

    public long ViajeId { get; set; }

    public string RutaNombre { get; set; } = string.Empty;

    public DateTime SalidaProgramada { get; set; }

    public string Origen { get; set; } = string.Empty;

    public string Destino { get; set; } = string.Empty;

    public List<PagoRevisionAsientoDto> Asientos { get; set; } = [];
}

public class PagoRevisionAsientoDto
{
    public string Documento { get; set; } = string.Empty;

    public string Pasajero { get; set; } = string.Empty;

    public string NumeroAsiento { get; set; } = string.Empty;

    public decimal PrecioFinal { get; set; }
}