namespace EcuaRutas.Api.DTOs.HojasRuta;

// Situacion: DISPONIBLE | ASIGNADA
public record UnidadDisponibilidadDto(
    long BusId,
    string NumeroInterno,
    string Situacion);