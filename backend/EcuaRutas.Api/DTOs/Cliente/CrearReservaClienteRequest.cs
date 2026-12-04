using EcuaRutas.Api.Validaciones;
namespace EcuaRutas.Api.DTOs.Cliente;

public sealed class CrearReservaClienteRequest
{
    public long ViajeId { get; set; }
    public long AsientoBusId { get; set; }
    public long OrigenRutaParadaId { get; set; }
    public long DestinoRutaParadaId { get; set; }
    [CedulaEcuatoriana]
    public string Documento { get; set; } = string.Empty;

    // Acompañantes: cada uno con su asiento y datos. El titular sigue usando
    // AsientoBusId y Documento de arriba.
    public List<PasajeroAsientoClienteRequest> Asientos { get; set; } = new();
}

public sealed class PasajeroAsientoClienteRequest
{
    public long AsientoBusId { get; set; }
    [CedulaEcuatoriana]
    public string Documento { get; set; } = string.Empty;
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
}
