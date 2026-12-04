namespace EcuaRutas.Api.DTOs.OperacionBus;

/// <summary>Fila de la hoja de ruta: un pasajero con asiento pagado en el viaje.</summary>
public record PasajeroViajeDto(
    long VentaAsientoId,
    string NumeroAsiento,
    int Piso,
    string Pasajero,
    string Documento,
    string Origen,
    string Destino,
    long DestinoRutaParadaId,
    string? CodigoBoleto,
    string? EstadoBoleto,
    string EstadoAbordaje,
    long? OcupacionId,
    DateTime? AbordadoEn);
