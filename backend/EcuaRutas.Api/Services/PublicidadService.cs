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
            .Where(f => f.CooperativaId == cooperativaId && f.Destacada)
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

        // Bloquea también la frecuencia: una baja o reactivación simultánea
        // se atiende antes o después, nunca a la mitad.
        var frecuencia = await _db.Frecuencias
            .FromSqlInterpolated($"SELECT * FROM frecuencias WHERE id = {frecuenciaId} AND cooperativa_id = {cooperativaId} FOR UPDATE")
            .SingleOrDefaultAsync(ct)
            ?? throw new RecursoNoEncontradoException("La frecuencia no existe.");

        if (destacada && !frecuencia.Destacada)
        {
            if (!frecuencia.Activa)
                throw new ReglaNegocioException(400, "Solo se pueden destacar frecuencias activas.");

            // Cuenta todas las destacadas, estén activas o no: así un dato
            // inconsistente nunca libera cupos de más.
            var usados = await _db.Frecuencias.CountAsync(
                f => f.CooperativaId == cooperativaId
                     && f.Destacada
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
    /// <summary>
    /// Frecuencias destacadas y activas que tienen un próximo viaje a la venta.
    /// Es público: alimenta la zona publicitaria del buscador.
    /// </summary>
    public async Task<List<FrecuenciaDestacadaDto>> ListarDestacadasAsync(
        int maximo = 6,
        CancellationToken ct = default)
    {
        var ahora = DateTime.UtcNow;

        var frecuencias = await _db.Frecuencias
            .AsNoTracking()
            .Include(f => f.Cooperativa)
            .Include(f => f.Ruta)
                .ThenInclude(r => r.RutaParada)
                    .ThenInclude(rp => rp.Lugar)
            .Include(f => f.TarifasFrecuencia)
            .Where(f => f.Destacada
                        && f.Activa
                        && f.Cooperativa.Activa
                        && f.Ruta.Activa)
            .ToListAsync(ct);

        if (frecuencias.Count == 0)
            return new List<FrecuenciaDestacadaDto>();

        var ids = frecuencias.Select(f => f.Id).ToList();

        var proximas = await _db.Viajes
            .AsNoTracking()
            .Where(v => ids.Contains(v.FrecuenciaId)
                        && v.SalidaProgramada >= ahora
                        && (v.Estado == "PROGRAMADO" || v.Estado == "ABIERTO"))
            .GroupBy(v => v.FrecuenciaId)
            .Select(g => new { FrecuenciaId = g.Key, Salida = g.Min(v => v.SalidaProgramada) })
            .ToDictionaryAsync(x => x.FrecuenciaId, x => x.Salida, ct);

        var resultado = new List<FrecuenciaDestacadaDto>();

        foreach (var f in frecuencias)
        {
            if (!proximas.TryGetValue(f.Id, out var salida))
                continue;

            var paradas = f.Ruta.RutaParada.OrderBy(rp => rp.Orden).ToList();
            var tarifas = f.TarifasFrecuencia.Where(t => t.Activa).ToList();

            if (paradas.Count < 2 || tarifas.Count == 0)
                continue;

            // Tramo principal (primera a última parada); si no tiene tarifa, el más barato.
            // El precio mostrado es el de ese mismo tramo (origen y destino de la tarjeta).
            var principal = tarifas.FirstOrDefault(t =>
                t.OrigenRutaParadaId == paradas.First().Id
                && t.DestinoRutaParadaId == paradas.Last().Id);

            var tramo = principal ?? tarifas.OrderBy(t => t.PrecioBase).First();

            var origen = paradas.FirstOrDefault(p => p.Id == tramo.OrigenRutaParadaId);
            var destino = paradas.FirstOrDefault(p => p.Id == tramo.DestinoRutaParadaId);

            if (origen is null || destino is null)
                continue;

            resultado.Add(new FrecuenciaDestacadaDto
            {
                FrecuenciaId = f.Id,
                Cooperativa = f.Cooperativa.Nombre,
                LogoUrl = f.Cooperativa.LogoUrl,
                RutaNombre = f.Ruta.Nombre,
                OrigenLugarId = origen.LugarId,
                OrigenNombre = origen.Lugar.Nombre,
                DestinoLugarId = destino.LugarId,
                DestinoNombre = destino.Lugar.Nombre,
                ProximaSalida = salida,
                PrecioDesde = tramo.PrecioBase
            });
        }

        return resultado
            .OrderBy(r => r.ProximaSalida)
            .Take(maximo)
            .ToList();
    }
}
