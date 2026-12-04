namespace EcuaRutas.Api.Models;

/// <summary>Tipo de asiento que una cooperativa tiene deshabilitado para la venta.</summary>
public class TipoAsientoDeshabilitado
{
    public long CooperativaId { get; set; }

    public long TipoAsientoId { get; set; }
}
