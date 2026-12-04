using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.HojasRuta;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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
        var flota = await CargarFlotaAsync(grupo.Id, grupo.CooperativaId, ct);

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
        var grupo = await ObtenerGrupoAsync(dto.GrupoBusId, ResolverCooperativa(cooperativaContexto, dto.CooperativaId), ct);
        var flota = await CargarFlotaAsync(grupo.Id, grupo.CooperativaId, ct);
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
        await GuardarCambiosAsync(ct);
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

        var grupo = await ObtenerGrupoAsync(dto.GrupoBusId, ResolverCooperativa(cooperativaContexto, dto.CooperativaId), ct);
        var flota = await CargarFlotaAsync(grupo.Id, grupo.CooperativaId, ct);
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
            await GuardarCambiosAsync(ct);
            foreach (var hoja in hojas)
                await GenerarViajesPendientesAsync(hoja.Id, cooperativaContexto, ct);
            await tx.CommitAsync(ct);
        }

        return await ListarAsync(cooperativaContexto, grupo.Id, inicio, fin, ct);
    }

    public async Task<HojaRutaDto> ActualizarDetallesAsync(
        long id,
        IReadOnlyList<DetalleHojaRutaManualDto> detalles,
        long? cooperativaContexto,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var hoja = await _db.HojasRuta
            .Include(h => h.HojaRutaDetalles)
                .ThenInclude(d => d.Viaje)
            .FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new ReglaNegocioException(
                404, "La hoja de ruta no existe.");

        ValidarCooperativa(hoja, cooperativaContexto);

        if (hoja.Estado == EstadosHojaRuta.Cerrada)
            throw new ReglaNegocioException(
                409, "La hoja esta cerrada y no se puede modificar.");

        if (detalles is null || detalles.Count == 0)
            throw new ReglaNegocioException(
                400, "La hoja debe tener al menos un detalle.");

        if (detalles.Any(d =>
            d.BusId <= 0 ||
            d.OrdenDia <= 0 ||
            (d.TipoAsignacion != TiposAsignacion.Servicio &&
             d.TipoAsignacion != TiposAsignacion.Parada)))
        {
            throw new ReglaNegocioException(
                400, "Existe una asignacion invalida.");
        }

        var existentes = hoja.HojaRutaDetalles.ToList();

        var idsViajes = existentes
            .Where(d => d.Viaje is not null)
            .Select(d => d.Viaje!.Id)
            .ToList();

        if (idsViajes.Count > 0 &&
            await _db.Ventas.AsNoTracking().AnyAsync(
                v => idsViajes.Contains(v.ViajeId) &&
                     EstadosVenta.Activos.Contains(v.Estado), ct))
        {
            throw new ReglaNegocioException(
                409, "La hoja tiene ventas o reservas activas.");
        }

        foreach (var detalle in existentes)
        {
            if (await ProteccionBoletosVendidos.EnDetalleAsync(
                _db, detalle.Id, ct))
            {
                throw new ReglaNegocioException(
                    409, "La hoja contiene boletos vendidos o utilizados.");
            }
        }

        await ObtenerGrupoAsync(
            hoja.GrupoBusId, hoja.CooperativaId, ct);

        var flota = await CargarFlotaAsync(
            hoja.GrupoBusId, hoja.CooperativaId, ct);

        var frecuencias = await CargarFrecuenciasActivasAsync(
            hoja.CooperativaId, ct);

        var errores = HojaRutaValidador.Validar(
            detalles,
            flota.ToDictionary(b => b.Id),
            frecuencias.Keys.ToHashSet());

        if (errores.Count > 0)
            throw new ReglaNegocioException(
                400, string.Join(" ", errores));

        // Conservar los buses retirados durante esta hoja.
        var retirados = existentes
            .Where(d =>
                !string.IsNullOrWhiteSpace(d.Observacion) &&
                d.Observacion.StartsWith(
                    "FUERA DE SERVICIO",
                    StringComparison.OrdinalIgnoreCase))
            .ToDictionary(d => d.BusId, d => d.Observacion!);

        foreach (var retirado in retirados)
        {
            if (!detalles.Any(d =>
                d.BusId == retirado.Key &&
                d.TipoAsignacion == TiposAsignacion.Parada))
            {
                throw new ReglaNegocioException(
                    409,
                    $"El bus {retirado.Key} esta fuera de servicio en esta hoja.");
            }
        }

        // Relacionar los detalles antes de cambiar sus ordenes.
        var conservados = new HashSet<long>();

        var cambios = new List<(
            DetalleHojaRutaManualDto Solicitud,
            HojaRutaDetalle? Existente,
            TimeOnly? Hora,
            string? Observacion)>();

        var motivosRetiro = new Dictionary<long, string>();

        foreach (var detalle in detalles)
        {
            var existente = existentes.FirstOrDefault(actual =>
                !conservados.Contains(actual.Id) &&
                actual.TipoAsignacion == detalle.TipoAsignacion &&
                (
                    detalle.TipoAsignacion == TiposAsignacion.Servicio
                    ? actual.FrecuenciaId == detalle.FrecuenciaId
                    : actual.BusId == detalle.BusId
                ));

            if (existente is not null)
                conservados.Add(existente.Id);

            TimeOnly? hora = detalle.HoraProgramada;

            if (detalle.TipoAsignacion == TiposAsignacion.Servicio)
            {
                hora ??= existente?.HoraProgramada;

                if (hora is null &&
                    detalle.FrecuenciaId is long frecuenciaId &&
                    frecuencias.TryGetValue(frecuenciaId, out var horaFrecuencia))
                {
                    hora = horaFrecuencia;
                }

                if (hora is null)
                    throw new ReglaNegocioException(
                        400, "El servicio requiere una hora programada.");
            }
            else
            {
                hora = null;
            }

            var observacion = detalle.Observacion?.Trim();

            if (string.IsNullOrWhiteSpace(observacion) &&
                existente?.BusId == detalle.BusId)
            {
                observacion = existente.Observacion;
            }

            if (existente is not null &&
                detalle.TipoAsignacion == TiposAsignacion.Servicio &&
                existente.BusId != detalle.BusId)
            {
                var motivo = detalle.Observacion?.Trim();

                if (string.IsNullOrWhiteSpace(motivo))
                    throw new ReglaNegocioException(
                        400, "Debes indicar el motivo de la sustitucion.");

                var ocupado = await _db.Viajes.AsNoTracking()
                    .AnyAsync(v =>
                        v.BusId == detalle.BusId &&
                        (v.Estado == EstadosViaje.Abierto ||
                         v.Estado == EstadosViaje.EnCurso), ct);

                if (ocupado)
                    throw new ReglaNegocioException(
                        409, "El bus de reemplazo tiene otro viaje abierto o en curso.");

                var eraReten = existentes.Any(d =>
                    d.BusId == detalle.BusId &&
                    d.TipoAsignacion == TiposAsignacion.Parada);

                if (eraReten)
                {
                    if (!detalles.Any(d =>
                        d.BusId == existente.BusId &&
                        d.TipoAsignacion == TiposAsignacion.Parada))
                    {
                        throw new ReglaNegocioException(
                            409, "El bus sustituido debe quedar en parada.");
                    }

                    motivosRetiro[existente.BusId] =
                        $"FUERA DE SERVICIO EN ESTA HOJA ({hoja.Fecha}) - " +
                        $"Bus {existente.BusId}: {motivo}";
                }

                observacion =
                    $"Sustituido bus {existente.BusId} por {detalle.BusId}: {motivo}";
            }

            if (existente?.Viaje is Viaje viaje)
            {
                var cambiaViaje =
                    viaje.BusId != detalle.BusId ||
                    viaje.FrecuenciaId != detalle.FrecuenciaId ||
                    (hora.HasValue &&
                     viaje.SalidaProgramada !=
                     ViajeService.SalidaEcuadorAUtc(hoja.Fecha, hora.Value));

                if (cambiaViaje)
                    await ValidarViajeEditableAsync(viaje, ct);
            }

            if (detalle.TipoAsignacion == TiposAsignacion.Servicio &&
                hora.HasValue)
            {
                var salida = ViajeService.SalidaEcuadorAUtc(
                    hoja.Fecha, hora.Value);

                var conflicto = await _db.Viajes.AsNoTracking()
                    .AnyAsync(v =>
                        v.BusId == detalle.BusId &&
                        v.SalidaProgramada == salida &&
                        v.Estado != EstadosViaje.Cancelado &&
                        !idsViajes.Contains(v.Id), ct);

                if (conflicto)
                    throw new ReglaNegocioException(
                        409, "El bus ya tiene otro viaje programado a esa hora.");
            }

            cambios.Add((detalle, existente, hora, observacion));
        }

        var eliminados = existentes
            .Where(d => !conservados.Contains(d.Id))
            .ToList();

        foreach (var eliminado in eliminados)
        {
            if (eliminado.Viaje is Viaje viaje)
                await ValidarViajeEditableAsync(viaje, ct);
        }

        // Evitar colisiones temporales del indice unico.
        var ordenesEnUso = existentes.Select(d => d.OrdenDia)
            .Concat(detalles.Select(d => d.OrdenDia))
            .ToHashSet();

        var ordenTemporal = int.MaxValue;

        foreach (var existente in existentes)
        {
            while (ordenesEnUso.Contains(ordenTemporal))
                ordenTemporal--;

            existente.OrdenDia = ordenTemporal;
            ordenesEnUso.Add(ordenTemporal);
            ordenTemporal--;
        }

        if (existentes.Count > 0)
            await GuardarCambiosAsync(ct);

        foreach (var cambio in cambios)
        {
            var detalle = cambio.Solicitud;
            var existente = cambio.Existente;
            var observacion = cambio.Observacion;

            if (retirados.TryGetValue(detalle.BusId, out var anterior))
                observacion = anterior;

            if (motivosRetiro.TryGetValue(detalle.BusId, out var motivoRetiro))
                observacion = motivoRetiro;

            if (existente is null)
            {
                var nuevo = CrearDetalle(detalle, frecuencias);

                nuevo.HojaRutaId = hoja.Id;
                nuevo.HoraProgramada = cambio.Hora;
                nuevo.Observacion = observacion;

                _db.HojaRutaDetalles.Add(nuevo);
                continue;
            }

            existente.BusId = detalle.BusId;
            existente.FrecuenciaId = detalle.FrecuenciaId;
            existente.TipoAsignacion = detalle.TipoAsignacion;
            existente.OrdenDia = detalle.OrdenDia;
            existente.HoraProgramada = cambio.Hora;
            existente.Observacion = observacion;

            if (existente.Viaje is Viaje viaje)
            {
                if (viaje.BusId != detalle.BusId)
                    viaje.UsuarioBusId = null;

                viaje.BusId = detalle.BusId;
                viaje.FrecuenciaId = detalle.FrecuenciaId!.Value;
                viaje.SalidaProgramada =
                    ViajeService.SalidaEcuadorAUtc(
                        hoja.Fecha, cambio.Hora!.Value);
            }
        }

        foreach (var eliminado in eliminados)
        {
            if (eliminado.Viaje is Viaje viaje)
            {
                viaje.Estado = EstadosViaje.Cancelado;
                viaje.HojaRutaDetalleId = null;
            }

            _db.HojaRutaDetalles.Remove(eliminado);
        }

        // Compatibilidad con hojas antiguas en borrador.
        if (hoja.Estado == EstadosHojaRuta.Borrador)
            hoja.Estado = EstadosHojaRuta.Publicada;

        await GuardarCambiosAsync(ct);

        await GenerarViajesPendientesAsync(
            hoja.Id, cooperativaContexto, ct);

        await tx.CommitAsync(ct);

        return await ObtenerPorIdAsync(
            id, cooperativaContexto, ct);
    }

    private async Task ValidarViajeEditableAsync(
        Viaje viaje, CancellationToken ct)
    {
        if (viaje.Estado != EstadosViaje.Programado)
            throw new ReglaNegocioException(
                409,
                $"No se puede modificar un viaje en estado {viaje.Estado}.");

        var tieneHistorial = await _db.Viajes.AsNoTracking()
            .AnyAsync(v =>
                v.Id == viaje.Id &&
                (
                    v.Venta.Any() ||
                    v.VentaAsientos.Any() ||
                    v.OcupacionesAsientos.Any() ||
                    v.ValidacionesBoletos.Any() ||
                    v.PosicionesBus.Any()
                ), ct);

        if (tieneHistorial)
            throw new ReglaNegocioException(
                409, "El viaje contiene referencias historicas y no puede modificarse.");
    }

    public async Task<HojaRutaDto> CerrarAsync(
        long id, long? cooperativaContexto, CancellationToken ct = default)
    {
        var hoja = await _db.HojasRuta.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new ReglaNegocioException(404, "La hoja de ruta no existe.");

        ValidarCooperativa(hoja, cooperativaContexto);

        if (hoja.Estado != EstadosHojaRuta.Publicada)
            throw new ReglaNegocioException(
                409, "Solo una hoja PUBLICADA puede cerrarse.");

        hoja.Estado = EstadosHojaRuta.Cerrada;
        await GuardarCambiosAsync(ct);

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
        long hojaId,
        long? cooperativaContexto,
        CancellationToken ct)
    {
        var pendientes = await _db.HojaRutaDetalles
            .AsNoTracking()
            .AnyAsync(d =>
                d.HojaRutaId == hojaId &&
                d.TipoAsignacion == TiposAsignacion.Servicio &&
                d.Viaje == null, ct);

        if (pendientes)
        {
            await _viajes.GenerarDesdeHojaRutaAsync(
                hojaId, cooperativaContexto, ct);
        }
    }

    private async Task<GruposBuse> ObtenerGrupoAsync(
        long grupoBusId, long? cooperativaContexto, CancellationToken ct)
    {
        var grupo = await _db.GruposBuses.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == grupoBusId && g.Activo, ct)
            ?? throw new ReglaNegocioException(404, "El grupo de buses no existe.");

        if (cooperativaContexto.HasValue && grupo.CooperativaId != cooperativaContexto.Value)
            throw new ReglaNegocioException(403, "El grupo no pertenece a su cooperativa.");

        return grupo;
    }

    private async Task<List<Bus>> CargarFlotaAsync(long grupoBusId, long cooperativaId, CancellationToken ct) =>
        await _db.Buses.AsNoTracking()
            .Where(b => b.GrupoBusId == grupoBusId && b.CooperativaId == cooperativaId && b.Estado == EstadosBus.Activo)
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

    private static long ResolverCooperativa(
        long? contexto, long? dtoId)
    {
        if (contexto is null && dtoId is null)
            throw new ReglaNegocioException(
                400, "La cooperativa es obligatoria.");

        if (contexto is not null &&
            dtoId is not null &&
            contexto != dtoId)
        {
            throw new ReglaNegocioException(
                403, "No puede operar sobre otra cooperativa.");
        }

        return contexto ?? dtoId!.Value;
    }

    private async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ReglaNegocioException(
                409, "La hoja o una asignacion ya existe.");
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.CheckViolation })
        {
            throw new ReglaNegocioException(
                400, "Los datos no cumplen las restricciones de la hoja.");
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new ReglaNegocioException(
                400, "Alguna referencia indicada no existe.");
        }
    }
}
