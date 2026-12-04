using EcuaRutas.Api.DTOs.OperacionBus;
using EcuaRutas.Api.DTOs.Viajes;

namespace EcuaRutas.Api.Services;

public interface IOperacionBusService
{
    Task<IReadOnlyList<ViajeAsignadoDto>> ListarViajesAsignadosAsync(long usuarioBusId, CancellationToken ct = default);
    Task<ViajeDto> IniciarViajeAsync(long viajeId, long usuarioBusId, CancellationToken ct = default);

    Task<OcupacionAsientoDto> AbordarPasajeroAsync(
        long viajeId, long usuarioBusId, AbordarPasajeroDto dto, CancellationToken ct = default);

    // Hoja de ruta: pasajeros con asiento pagado y su estado de abordaje.
    Task<IReadOnlyList<PasajeroViajeDto>> ListarPasajerosAsync(
        long viajeId, long usuarioBusId, CancellationToken ct = default);

    // Marca el abordaje desde la lista, sin leer el QR. Aplica las mismas reglas del boleto.
    Task<OcupacionAsientoDto> AbordarDesdeListaAsync(
        long viajeId, long ventaAsientoId, long usuarioBusId, CancellationToken ct = default);

    Task<OcupacionAsientoDto> MarcarNoPresentadoAsync(
        long viajeId, long usuarioBusId, MarcarNoPresentadoDto dto, CancellationToken ct = default);

    Task<OcupacionAsientoDto> LiberarAsientoAsync(
        long viajeId, long ocupacionId, long usuarioBusId, LiberarAsientoDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<AsientoMapaDto>> ObtenerMapaAsientosAsync(
        long viajeId, long usuarioBusId, CancellationToken ct = default);

    Task ExtenderBoletoAsync(
        long viajeId, long ventaAsientoId, long usuarioBusId, ExtenderBoletoDto dto, CancellationToken ct = default);

    Task<ReporteViajeDto> FinalizarViajeAsync(long viajeId, long usuarioBusId, CancellationToken ct = default);

    Task<ReporteViajeDto> ObtenerReporteAsync(long viajeId, long usuarioBusId, CancellationToken ct = default);

    Task<IReadOnlyList<HistorialViajeDto>> ListarHistorialAsync(long usuarioBusId, CancellationToken ct = default);
}