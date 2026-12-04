using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.HojasRuta;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

public class HojaRutaService : IHojaRutaService
{
    private readonly EcuaRutasDbContext _db;
    private readonly IViajeService _viajes;

    public HojaRutaService(EcuaRutasDbContext db, IViajeService viajes)
    {
        _db = db;
        _viajes = viajes;
    }

    public async Task<IReadOnlyList<HojaRutaDto>> ListarAsync(
        long? cooperativaContexto, long? grupoBusId, DateOnly? desde, DateOnly? hasta, CancellationToken ct = default)
    {
        if (desde.HasValue && hasta.HasValue && hasta < desde)
            throw new ReglaNegocioException(400, "La fecha final no puede ser anterior a la inicial.");

        var consulta = IncluirHoja(_db.HojasRuta.AsNoTracking());

        if (cooperativaContexto.HasValue)
            consulta = consulta.Where(h => h.CooperativaId == cooperativaContexto.Value);

        if (grupoBusId.HasValue)
            consulta = consulta.Where(h => h.GrupoBusId == grupoBusId.Value);

        if (desde.HasValue)
            consulta = consulta.Where(h => h.Fecha >= desde.Value);

        if (hasta.HasValue)
            consulta = consulta.Where(h => h.Fecha <= hasta.Value);

        var hojas = await consulta.OrderBy(h => h.Fecha).ToListAsync(ct);
        return hojas.Select(MapearHoja).ToList();
    }

    public async Task<HojaRutaDto> ObtenerPorIdAsync(
        long id, long? cooperativaContexto, CancellationToken ct = default)
    {
        var hoja = await IncluirHoja(_db.HojasRuta.AsNoTracking())
            .FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new ReglaNegocioException(404, "La hoja de ruta no existe.");

        ValidarCooperativa(hoja, cooperativaContexto);
        return MapearHoja(hoja);
    }

    public async Task<IReadOnlyList<UnidadDisponibilidadDto>> ObtenerUnidadesAsync(
        long grupoBusId, DateOnly fecha, long? cooperativaContexto, CancellationToken ct = default)
    {
        var grupo = await ObtenerGrupoAsync(grupoBusId, cooperativaContexto, ct);
        var flota = await CargarFlotaAsync(grupo.Id, ct);

        var asignados = (await _db.HojaRutaDetalles.AsNoTracking()
                .Where(d => d.HojaRuta.GrupoBusId == grupo.Id && d.HojaRuta.Fecha == fecha)
                .Select(d => d.BusId)
                .ToListAsync(ct))
            .ToHashSet();

        return flota
            .Select(b => new UnidadDisponibilidadDto(
                b.Id,
                b.NumeroInterno,
                asignados.Contains(b.Id) ? "ASIGNADA" : "DISPONIBLE"))
            .ToList();
    }

    public async Task<HojaRutaDto> CrearManualAsync(
        CrearHojaRutaManualDto dto, long? cooperativaContexto, CancellationToken ct = default)
    {
        var fecha = dto.Fecha ?? throw new ReglaNegocioException(400, "La fecha es obligatoria.");
        var grupo = await ObtenerGrupoAsync(dto.GrupoBusId, cooperativaContexto, ct);
        var flota = await CargarFlotaAsync(grupo.Id, ct);
        var frecuencias = await CargarFrecuenciasActivasAsync(grupo.CooperativaId, ct);

        var errores = HojaRutaValidador.Validar(
            dto.Detalles,
            flota.ToDictionary(b => b.Id),
            frecuencias.Keys.ToHashSet());

        if (errores.Count > 0)
            throw new ReglaNegocioException(400, string.Join(" ", errores));

        await ValidarFechaLibreAsync(grupo.Id, fecha, ct);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var hoja = CrearHoja(grupo, fecha, ModosGeneracion.Manual, dto.Detalles, frecuencias);
        _db.HojasRuta.Add(hoja);
        await _db.SaveChangesAsync(ct);
        await GenerarViajesPendientesAsync(hoja.Id, cooperativaContexto, ct);
        await tx.CommitAsync(ct);

        return await ObtenerPorIdAsync(hoja.Id, cooperativaContexto, ct);
    }

    public async Task<IReadOnlyList<HojaRutaDto>> GenerarAutomaticaAsync(
        GenerarHojasRutaAutomaticaDto dto, long? cooperativaContexto, CancellationToken ct = default)
    {
        var inicio = dto.FechaInicio ?? throw new ReglaNegocioException(400, "La fecha de inicio es obligatoria.");
        var fin = dto.FechaFin ?? throw new ReglaNegocioException(400, "La fecha de fin es obligatoria.");

        if (fin < inicio)
            throw new ReglaNegocioException(400, "La fecha final no puede ser anterior a la inicial.");

        var dias = fin.DayNumber - inicio.DayNumber + 1;
        if (dias > ReglasHojaRuta.MaxDiasRango)
            throw new ReglaNegocioException(400, $"El rango admite máximo {ReglasHojaRuta.MaxDiasRango} días.");

        var grupo = await ObtenerGrupoAsync(dto.GrupoBusId, cooperativaContexto, ct);
        var flota = await CargarFlotaAsync(grupo.Id, ct);
        var frecuenciasActivas = await CargarFrecuenciasActivasAsync(grupo.CooperativaId, ct);
        var periodoEsperado = Math.Max(
            flota.Count,
            frecuenciasActivas.Count + ReglasHojaRuta.ParadasMinimas);
        if (dias != periodoEsperado)
            throw new ReglaNegocioException(400,
                $"El periodo debe incluir {periodoEsperado} días para completar el ciclo del grupo.");

        if (dto.Frecuencias.Select(f => f.FrecuenciaId).Distinct().Count() != dto.Frecuencias.Count)
            throw new ReglaNegocioException(400, "Una frecuencia aparece repetida en la selección.");

        if (dto.Frecuencias.Any(f => !frecuenciasActivas.ContainsKey(f.FrecuenciaId)))
            throw new ReglaNegocioException(400, "Una de las frecuencias no existe o está inactiva.");
        if (!dto.Frecuencias.Select(f => f.FrecuenciaId).ToHashSet().SetEquals(frecuenciasActivas.Keys))
            throw new ReglaNegocioException(400, "La planificación debe incluir todas las frecuencias activas.");

        var elegidas = dto.Frecuencias
            .Select(f => (f.FrecuenciaId, Hora: f.HoraProgramada ?? frecuenciasActivas[f.FrecuenciaId]))
            .OrderBy(f => f.Hora)
            .ToList();

        var ocupadas = await _db.HojasRuta.AsNoTracking()
            .Where(h => h.GrupoBusId == grupo.Id && h.Fecha >= inicio && h.Fecha <= fin)
            .OrderBy(h => h.Fecha)
            .Select(h => h.Fecha)
            .ToListAsync(ct);

        if (ocupadas.Count > 0)
            throw new ReglaNegocioException(409,
                $"Ya existen hojas para {ocupadas.Count} día(s) del rango, empezando el {ocupadas[0]:dd/MM/yyyy}.");

        var flotaDict = flota.ToDictionary(b => b.Id);
        var frecuenciasSet = frecuenciasActivas.Keys.ToHashSet();
        var hojas = new List<HojasRutum>();
        var errores = new List<string>();

        for (var i = 0; i < dias; i++)
        {
            var fecha = inicio.AddDays(i);
            var resultado = HojaRutaPlanificador.Generar(i, fecha, flota, elegidas);

            if (resultado.Error is not null)
            {
                errores.Add(resultado.Error);
                continue;
            }

            var validacion = HojaRutaValidador.Validar(
                resultado.Detalles, flotaDict, frecuenciasSet);

            if (validacion.Count > 0)
            {
                errores.AddRange(validacion.Select(v => $"{fecha:dd/MM}: {v}"));
                continue;
            }

            hojas.Add(CrearHoja(grupo, fecha, ModosGeneracion.Automatica, resultado.Detalles, frecuenciasActivas));
        }

        if (errores.Count > 0)
            throw new ReglaNegocioException(400, string.Join(" ", errores.Take(5)));

        await using (var tx = await _db.Database.BeginTransactionAsync(ct))
        {
            _db.HojasRuta.AddRange(hojas);
            await _db.SaveChangesAsync(ct);
            foreach (var hoja in hojas)
                await GenerarViajesPendientesAsync(hoja.Id, cooperativaContexto, ct);
            await tx.CommitAsync(ct);
        }

        return await ListarAsync(cooperativaContexto, grupo.Id, inicio, fin, ct);
    }

    public async Task<HojaRutaDto> ActualizarDetallesAsync(
        long id, IReadOnlyList<DetalleHojaRutaManualDto> detalles, long? cooperativaContexto, CancellationToken ct = default)
    {
        var hoja = await _db.HojasRuta
            .Include(h => h.HojaRutaDetalles)
                .ThenInclude(d => d.Viaje)
            .FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new ReglaNegocioException(404, "La hoja de ruta no existe.");

        ValidarCooperativa(hoja, cooperativaContexto);

        if (hoja.Estado == EstadosHojaRuta.Cerrada)
            throw new ReglaNegocioException(409, "La hoja está cerrada y no se puede modificar.");

        var idsViajes = hoja.HojaRutaDetalles
            .Where(d => d.Viaje != null)
            .Select(d => d.Viaje!.Id)
            .ToList();
        var tieneVentasActivas = idsViajes.Count > 0
            && await _db.VentaAsientos.AnyAsync(
                va => idsViajes.Contains(va.ViajeId) && EstadosVenta.Activos.Contains(va.Venta.Estado), ct);

        if (tieneVentasActivas)
            throw new ReglaNegocioException(409,
                "La hoja tiene boletos vendidos o reservados; no se puede modificar.");

        var flota = await CargarFlotaAsync(hoja.GrupoBusId, ct);
        var frecuencias = await CargarFrecuenciasActivasAsync(hoja.CooperativaId, ct);

        var errores = HojaRutaValidador.Validar(
            detalles,
            flota.ToDictionary(b => b.Id),
            frecuencias.Keys.ToHashSet());

        if (errores.Count > 0)
            throw new ReglaNegocioException(400, string.Join(" ", errores));

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var existentes = hoja.HojaRutaDetalles.ToList();
        // Evita colisiones transitorias con el índice único durante intercambios.
        var ordenesEnUso = existentes.Select(d => d.OrdenDia).ToHashSet();
        var ordenTemporal = int.MaxValue;
        var ordenesTemporales = new List<int>(existentes.Count);
        while (ordenesTemporales.Count < existentes.Count)
        {
            if (!ordenesEnUso.Contains(ordenTemporal))
                ordenesTemporales.Add(ordenTemporal);
            if (ordenTemporal == int.MinValue)
                throw new ReglaNegocioException(409, "No se pudo preparar la actualización de la hoja.");
            ordenTemporal--;
        }

        for (var i = 0; i < existentes.Count; i++)
            existentes[i].OrdenDia = ordenesTemporales[i];
        if (existentes.Count > 0)
            await _db.SaveChangesAsync(ct);

        var conservados = new HashSet<long>();
        foreach (var detalle in detalles)
        {
            var existente = existentes.FirstOrDefault(actual =>
                actual.TipoAsignacion == detalle.TipoAsignacion
                && actual.FrecuenciaId == detalle.FrecuenciaId
                && (detalle.TipoAsignacion == TiposAsignacion.Servicio
                    || actual.OrdenDia == detalle.OrdenDia));

            if (existente is null)
            {
                var nuevo = CrearDetalle(detalle, frecuencias);
                nuevo.HojaRutaId = hoja.Id;
                _db.HojaRutaDetalles.Add(nuevo);
                continue;
            }

            conservados.Add(existente.Id);
            existente.BusId = detalle.BusId;
            existente.FrecuenciaId = detalle.FrecuenciaId;
            existente.TipoAsignacion = detalle.TipoAsignacion;
            existente.OrdenDia = detalle.OrdenDia;
            existente.HoraProgramada = detalle.HoraProgramada
                ?? (detalle.FrecuenciaId is long frecuenciaId && frecuencias.TryGetValue(frecuenciaId, out var hora)
                    ? hora
                    : null);
            existente.Observacion = detalle.Observacion;

            if (existente.Viaje is not null)
            {
                existente.Viaje.BusId = detalle.BusId;
                existente.Viaje.FrecuenciaId = detalle.FrecuenciaId!.Value;
                existente.Viaje.SalidaProgramada =
                    ViajeService.SalidaEcuadorAUtc(hoja.Fecha, existente.HoraProgramada!.Value);
            }
        }

        foreach (var eliminado in existentes.Where(actual => !conservados.Contains(actual.Id)))
        {
            if (eliminado.Viaje is not null)
            {
                eliminado.Viaje.Estado = EstadosViaje.Cancelado;
                eliminado.Viaje.HojaRutaDetalleId = null;
            }
            _db.HojaRutaDetalles.Remove(eliminado);
        }

        await _db.SaveChangesAsync(ct);
        await GenerarViajesPendientesAsync(hoja.Id, cooperativaContexto, ct);
        await tx.CommitAsync(ct);

        return await ObtenerPorIdAsync(id, cooperativaContexto, ct);
    }

    public async Task<HojaRutaDto> CerrarAsync(
        long id, long? cooperativaContexto, CancellationToken ct = default)
    {
        var hoja = await _db.HojasRuta.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new ReglaNegocioException(404, "La hoja de ruta no existe.");

        ValidarCooperativa(hoja, cooperativaContexto);

        hoja.Estado = EstadosHojaRuta.Cerrada;
        await _db.SaveChangesAsync(ct);

        return await ObtenerPorIdAsync(id, cooperativaContexto, ct);
    }

    // ---------- Auxiliares ----------

    private static IQueryable<HojasRutum> IncluirHoja(IQueryable<HojasRutum> consulta) =>
        consulta
            .Include(h => h.GrupoBus)
            .Include(h => h.HojaRutaDetalles).ThenInclude(d => d.Bus)
            .Include(h => h.HojaRutaDetalles).ThenInclude(d => d.Frecuencia!).ThenInclude(f => f.Ruta)
            .Include(h => h.HojaRutaDetalles).ThenInclude(d => d.Viaje).ThenInclude(v => v!.Venta);

    private async Task GenerarViajesPendientesAsync(
        long hojaId, long? cooperativaContexto, CancellationToken ct)
    {
        var tieneServicios = await _db.HojaRutaDetalles.AnyAsync(
            d => d.HojaRutaId == hojaId && d.TipoAsignacion == TiposAsignacion.Servicio, ct);
        if (tieneServicios)
            await _viajes.GenerarDesdeHojaRutaAsync(hojaId, cooperativaContexto, ct);
    }

    private async Task<GruposBuse> ObtenerGrupoAsync(
        long grupoBusId, long? cooperativaContexto, CancellationToken ct)
    {
        var grupo = await _db.GruposBuses.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == grupoBusId, ct)
            ?? throw new ReglaNegocioException(404, "El grupo de buses no existe.");

        if (cooperativaContexto.HasValue && grupo.CooperativaId != cooperativaContexto.Value)
            throw new ReglaNegocioException(403, "El grupo no pertenece a su cooperativa.");

        return grupo;
    }

    private async Task<List<Bus>> CargarFlotaAsync(long grupoBusId, CancellationToken ct) =>
        await _db.Buses.AsNoTracking()
            .Where(b => b.GrupoBusId == grupoBusId && b.Estado == EstadosBus.Activo)
            .OrderBy(b => b.Id)
            .ToListAsync(ct);

    private async Task<Dictionary<long, TimeOnly>> CargarFrecuenciasActivasAsync(
        long cooperativaId, CancellationToken ct) =>
        await _db.Frecuencias.AsNoTracking()
            .Where(f => f.CooperativaId == cooperativaId && f.Activa)
            .ToDictionaryAsync(f => f.Id, f => f.HoraSalida, ct);

    private async Task ValidarFechaLibreAsync(long grupoBusId, DateOnly fecha, CancellationToken ct)
    {
        if (await _db.HojasRuta.AnyAsync(h => h.GrupoBusId == grupoBusId && h.Fecha == fecha, ct))
            throw new ReglaNegocioException(409, $"Ya existe una hoja de ruta para el {fecha:dd/MM/yyyy}.");
    }

    private static void ValidarCooperativa(HojasRutum hoja, long? cooperativaContexto)
    {
        if (cooperativaContexto.HasValue && hoja.CooperativaId != cooperativaContexto.Value)
            throw new ReglaNegocioException(403, "La hoja no pertenece a su cooperativa.");
    }

    private static HojasRutum CrearHoja(
        GruposBuse grupo,
        DateOnly fecha,
        string modo,
        IEnumerable<DetalleHojaRutaManualDto> detalles,
        IReadOnlyDictionary<long, TimeOnly> frecuencias)
    {
        var hoja = new HojasRutum
        {
            CooperativaId = grupo.CooperativaId,
            GrupoBusId = grupo.Id,
            Fecha = fecha,
            ModoGeneracion = modo,
            Estado = EstadosHojaRuta.Publicada,
            CreadoEn = DateTime.UtcNow
        };

        foreach (var d in detalles)
            hoja.HojaRutaDetalles.Add(CrearDetalle(d, frecuencias));

        return hoja;
    }

    private static HojaRutaDetalle CrearDetalle(
        DetalleHojaRutaManualDto d, IReadOnlyDictionary<long, TimeOnly> frecuencias)
    {
        TimeOnly? hora = d.HoraProgramada;

        if (hora is null && d.FrecuenciaId is long f && frecuencias.TryGetValue(f, out var horaFrecuencia))
            hora = horaFrecuencia;

        return new HojaRutaDetalle
        {
            BusId = d.BusId,
            FrecuenciaId = d.FrecuenciaId,
            TipoAsignacion = d.TipoAsignacion,
            OrdenDia = d.OrdenDia,
            HoraProgramada = hora,
            Observacion = d.Observacion
        };
    }

    private static HojaRutaDto MapearHoja(HojasRutum h) => new(
    h.Id,
    h.CooperativaId,
    h.GrupoBusId,
    h.Fecha,
    h.ModoGeneracion,
    h.Estado,
    h.CreadoEn,
    h.HojaRutaDetalles.OrderBy(d => d.OrdenDia).Select(MapearDetalle).ToList()
);

private static HojaRutaDetalleDto MapearDetalle(HojaRutaDetalle d) => new(
    d.Id,
    d.HojaRutaId,
    d.BusId,
    d.FrecuenciaId,
    d.TipoAsignacion,
    d.OrdenDia,
    d.HoraProgramada,
    d.Observacion,
    d.Viaje is not null,
    d.Viaje?.Venta.Any(v => EstadosVenta.Activos.Contains(v.Estado)) == true
);
}