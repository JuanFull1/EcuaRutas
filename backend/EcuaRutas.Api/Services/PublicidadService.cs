using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.Frecuencias;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

/// <summary>
/// Publicidad de frecuencias: el administrador fija los cupos de cada cooperativa y la
/// cooperativa decide qué frecuencias activas destaca, sin superar esos cupos.
/// </summary>
public class PublicidadService
{
    private readonly EcuaRutasDbContext _db;

    public PublicidadService(EcuaRutasDbContext db) => _db = db;

    public async Task<ResumenPublicidadDto> ObtenerResumenAsync(
        long cooperativaId,
        CancellationToken ct = default)
    {
        var cupos = await _db.Cooperativas
            .AsNoTracking()
            .Where(c => c.Id == cooperativaId)
            .Select(c => (int?)c.CuposPublicidad)
            .SingleOrDefaultAsync(ct)
            ?? throw new RecursoNoEncontradoException("No se encontró la cooperativa.");

        var ids = await _db.Frecuencias
            .AsNoTracking()
            .Where(f => f.CooperativaId == cooperativaId && f.Destacada && f.Activa)
            .OrderBy(f => f.Id)
            .Select(f => f.Id)
            .ToListAsync(ct);

        return new ResumenPublicidadDto
        {
            CuposTotales = cupos,
            CuposUsados = ids.Count,
            FrecuenciaIdsDestacadas = ids
        };
    }

    public async Task<ResumenPublicidadDto> CambiarDestacadaAsync(
        long cooperativaId,
        long frecuenciaId,
        bool destacada,
        CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        // Bloquea la cooperativa: dos clics seguidos se atienden uno tras otro
        // y no pueden superar el límite de cupos.
        var cooperativa = await _db.Cooperativas
            .FromSqlInterpolated($"SELECT * FROM cooperativas WHERE id = {cooperativaId} FOR UPDATE")
            .SingleOrDefaultAsync(ct)
            ?? throw new RecursoNoEncontradoException("No se encontró la cooperativa.");

        var frecuencia = await _db.Frecuencias
            .FirstOrDefaultAsync(f => f.Id == frecuenciaId && f.CooperativaId == cooperativaId, ct)
            ?? throw new RecursoNoEncontradoException("La frecuencia no existe.");

        if (destacada && !frecuencia.Destacada)
        {
            if (!frecuencia.Activa)
                throw new ReglaNegocioException(400, "Solo se pueden destacar frecuencias activas.");

            var usados = await _db.Frecuencias.CountAsync(
                f => f.CooperativaId == cooperativaId
                     && f.Destacada
                     && f.Activa
                     && f.Id != frecuenciaId,
                ct);

            if (usados >= cooperativa.CuposPublicidad)
                throw new ReglaNegocioException(
                    409,
                    "Ya usaste todos tus cupos publicitarios. Desmarca otra frecuencia primero.");
        }

        frecuencia.Destacada = destacada;

        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await ObtenerResumenAsync(cooperativaId, ct);
    }
}
