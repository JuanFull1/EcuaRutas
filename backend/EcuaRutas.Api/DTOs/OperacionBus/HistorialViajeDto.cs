namespace EcuaRutas.Api.DTOs.OperacionBus;

/// <summary>Viaje asignado al chófer (realizado o no) con su frecuencia y totales de abordaje.</summary>
public record HistorialViajeDto(
    long ViajeId,
    string Estado,
    DateTime SalidaProgramada,
    DateTime? IniciadoEn,
    DateTime? FinalizadoEn,
    string NumeroInterno,
    string Placa,
    long FrecuenciaId,
    string? FrecuenciaCodigo,
    TimeOnly HoraSalida,
    string Origen,
    string Destino,
    int TotalAbordados,
    int TotalNoPresentados);
