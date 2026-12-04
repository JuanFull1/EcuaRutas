using EcuaRutas.Api.DTOs.HojasRuta;

namespace EcuaRutas.Api.Services;

public interface IHojaRutaService
{
    Task<IReadOnlyList<HojaRutaDto>> ListarAsync(
        long? cooperativaContexto, long? grupoBusId, DateOnly? desde, DateOnly? hasta, CancellationToken ct = default);

    Task<HojaRutaDto> ObtenerPorIdAsync(
        long id, long? cooperativaContexto, CancellationToken ct = default);

    Task<IReadOnlyList<UnidadDisponibilidadDto>> ObtenerUnidadesAsync(
        long grupoBusId, DateOnly fecha, long? cooperativaContexto, CancellationToken ct = default);

    Task<HojaRutaDto> CrearManualAsync(
        CrearHojaRutaManualDto dto, long? cooperativaContexto, CancellationToken ct = default);

    Task<IReadOnlyList<HojaRutaDto>> GenerarAutomaticaAsync(
        GenerarHojasRutaAutomaticaDto dto, long? cooperativaContexto, CancellationToken ct = default);

    Task<HojaRutaDto> ActualizarDetallesAsync(
        long id, IReadOnlyList<DetalleHojaRutaManualDto> detalles, long? cooperativaContexto, CancellationToken ct = default);

    Task<HojaRutaDto> CerrarAsync(
        long id, long? cooperativaContexto, CancellationToken ct = default);
}