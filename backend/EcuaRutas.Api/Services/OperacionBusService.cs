using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.OperacionBus;
using EcuaRutas.Api.DTOs.Viajes;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql; // Requerido para los Errores de PostgreSQL

namespace EcuaRutas.Api.Services;

public class OperacionBusService : IOperacionBusService
{
    private static readonly string[] EstadosVisibles =
        { EstadosViaje.Programado, EstadosViaje.Abierto, EstadosViaje.EnCurso };

    // Estados de boletos y ventas
    private const string BoletoActivo = "ACTIVO";
    private const string BoletoUsado = "USADO";
    private const string AsientoConfirmado = "CONFIRMADO";
    private const string ValidacionOk = "VALIDADO";
    private const string ValidacionRechazada = "RECHAZADO";
    private const string AbordajePendiente = "PENDIENTE";
    private const string ObservacionManual = "Abordaje registrado desde la lista, sin lectura de QR.";

    private readonly EcuaRutasDbContext _db;

    public OperacionBusService(EcuaRutasDbContext db) => _db = db;

    public async Task<IReadOnlyList<ViajeAsignadoDto>> ListarViajesAsignadosAsync(
        long usuarioBusId, CancellationToken ct = default)
        => await _db.Viajes.AsNoTracking()
            .Where(v => v.UsuarioBusId == usuarioBusId && EstadosVisibles.Contains(v.Estado))
            .OrderBy(v => v.SalidaProgramada)
            .Select(v => new ViajeAsignadoDto(
                v.Id, v.Estado, v.SalidaProgramada, v.IniciadoEn,
                v.BusId, v.Bus.NumeroInterno, v.Bus.Placa, v.FrecuenciaId,
                v.Frecuencia.Ruta.OrigenLugar.Nombre, v.Frecuencia.Ruta.DestinoLugar.Nombre,
                v.Frecuencia.Codigo))
            .ToListAsync(ct);

    public async Task<ViajeDto> IniciarViajeAsync(long viajeId, long usuarioBusId, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        if (viaje.Estado is not (EstadosViaje.Programado or EstadosViaje.Abierto))
            throw new ReglaNegocioException(409, $"No se puede iniciar un viaje en estado {viaje.Estado}.");
        if (await _db.Viajes.AnyAsync(v => v.BusId == viaje.BusId && v.Estado == EstadosViaje.EnCurso, ct))
            throw new ReglaNegocioException(409, "El bus ya tiene un viaje en curso.");

        viaje.Estado = EstadosViaje.EnCurso;
        viaje.IniciadoEn = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ViajeService.Mapear(viaje);
    }

    public async Task<OcupacionAsientoDto> AbordarPasajeroAsync(
        long viajeId, long usuarioBusId, AbordarPasajeroDto dto, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        var token = dto.QrToken.Trim();
        var boleto = await _db.Boletos.Include(b => b.VentaAsiento)
            .FirstOrDefaultAsync(b => b.QrToken == token, ct)
            ?? throw new ReglaNegocioException(404, "No existe un boleto con ese código QR.");

        return await RegistrarAbordajeAsync(boleto, viajeId, usuarioBusId, null, ct);
    }

    public async Task<OcupacionAsientoDto> AbordarDesdeListaAsync(
        long viajeId, long ventaAsientoId, long usuarioBusId, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        var boleto = await _db.Boletos.Include(b => b.VentaAsiento)
            .FirstOrDefaultAsync(b => b.VentaAsientoId == ventaAsientoId && b.VentaAsiento.ViajeId == viajeId, ct)
            ?? throw new ReglaNegocioException(404, "No hay un boleto emitido para ese asiento en este viaje.");

        return await RegistrarAbordajeAsync(boleto, viajeId, usuarioBusId, ObservacionManual, ct);
    }

    public async Task<IReadOnlyList<PasajeroViajeDto>> ListarPasajerosAsync(
        long viajeId, long usuarioBusId, CancellationToken ct = default)
    {
        await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);

        var ventas = await _db.VentaAsientos.AsNoTracking()
            .Include(v => v.Pasajero)
            .Include(v => v.AsientoBus)
            .Include(v => v.Boleto)
            .Include(v => v.OrigenRutaParada).ThenInclude(p => p.Lugar)
            .Include(v => v.DestinoRutaParada).ThenInclude(p => p.Lugar)
            .Where(v => v.ViajeId == viajeId
                && (v.EstadoAsiento == AsientoConfirmado || v.EstadoAsiento == AsientoUtilizado))
            .OrderBy(v => v.OrdenOrigen).ThenBy(v => v.AsientoBus.Numero)
            .ToListAsync(ct);
        var ocupaciones = await _db.OcupacionesAsientos.AsNoTracking()
            .Where(o => o.ViajeId == viajeId && o.Estado != EstadosOcupacion.Cancelado)
            .ToListAsync(ct);

        return ventas.Select(v =>
        {
            var ocupacion = ocupaciones.Where(o => o.VentaAsientoId == v.Id)
                .OrderByDescending(o => o.Id).FirstOrDefault();
            var estado = ocupacion?.Estado ?? AbordajePendiente;

            return new PasajeroViajeDto(
                v.Id, v.AsientoBus.Numero, v.AsientoBus.Piso,
                $"{v.Pasajero.Nombres} {v.Pasajero.Apellidos}", v.Pasajero.Documento,
                v.OrigenRutaParada.Lugar.Nombre, v.DestinoRutaParada.Lugar.Nombre, v.DestinoRutaParadaId,
                v.Boleto?.CodigoBoleto, v.Boleto?.Estado,
                estado, ocupacion?.Id,
                estado is EstadosOcupacion.Abordado or EstadosOcupacion.Liberado ? ocupacion!.AbordadoEn : null);
        }).ToList();
    }

    // Punto único de abordaje (QR o lista): valida el boleto, registra la ocupación y la auditoría.
    private async Task<OcupacionAsientoDto> RegistrarAbordajeAsync(
        Boleto boleto, long viajeId, long usuarioBusId, string? observacion, CancellationToken ct)
    {
        var rechazo = MotivoRechazo(boleto, viajeId);
        if (rechazo is not null)
        {
            _db.ValidacionesBoletos.Add(NuevaValidacion(boleto.Id, viajeId, usuarioBusId, ValidacionRechazada, rechazo));
            await _db.SaveChangesAsync(ct);
            throw new ReglaNegocioException(409, rechazo);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Si antes se marcó "no abordó" y el pasajero llegó, ese registro deja de contar.
        var noPresentados = await _db.OcupacionesAsientos
            .Where(o => o.VentaAsientoId == boleto.VentaAsientoId && o.Estado == EstadosOcupacion.NoPresentado)
            .ToListAsync(ct);
        foreach (var anterior in noPresentados) anterior.Estado = EstadosOcupacion.Cancelado;

        long ocupacionId;
        try
        {
            var ids = await _db.Database
                .SqlQuery<long>($"SELECT abordar_pasajero({boleto.VentaAsientoId}, {usuarioBusId}) AS \"Value\"")
                .ToListAsync(ct);
            ocupacionId = ids.Single();
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.RaiseException or PostgresErrorCodes.UniqueViolation)
        {
            throw new ReglaNegocioException(409, ex.SqlState == PostgresErrorCodes.UniqueViolation
                ? "El asiento todavía figura ocupado. Registre primero el descenso del pasajero anterior."
                : ex.MessageText);
        }

        boleto.Estado = BoletoUsado;
        _db.ValidacionesBoletos.Add(NuevaValidacion(boleto.Id, viajeId, usuarioBusId, ValidacionOk, observacion));
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await ObtenerOcupacionDtoAsync(ocupacionId, ct);
    }

    public async Task<OcupacionAsientoDto> MarcarNoPresentadoAsync(
        long viajeId, long usuarioBusId, MarcarNoPresentadoDto dto, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        var venta = await _db.VentaAsientos.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == dto.VentaAsientoId && v.ViajeId == viajeId, ct)
            ?? throw new ReglaNegocioException(404, "El asiento vendido no pertenece a este viaje.");
        if (venta.EstadoAsiento != AsientoConfirmado)
            throw new ReglaNegocioException(409, "Solo se marca como no presentado un asiento CONFIRMADO.");
        if (await _db.OcupacionesAsientos.AnyAsync(
                o => o.VentaAsientoId == venta.Id && o.Estado != EstadosOcupacion.Cancelado, ct))
            throw new ReglaNegocioException(409, "El asiento ya tiene un registro de ocupación.");

        var ocupacion = new OcupacionesAsiento
        {
            VentaAsientoId = venta.Id,
            ViajeId = viajeId,
            AsientoBusId = venta.AsientoBusId,
            PasajeroId = venta.PasajeroId,
            ParadaAbordajeId = venta.OrigenRutaParadaId,
            UsuarioBusAbordajeId = usuarioBusId,
            Estado = EstadosOcupacion.NoPresentado,
            Observacion = dto.Observacion
        };
        _db.OcupacionesAsientos.Add(ocupacion);
        await _db.SaveChangesAsync(ct);
        return MapearOcupacion(ocupacion);
    }

    public async Task<OcupacionAsientoDto> LiberarAsientoAsync(
        long viajeId, long ocupacionId, long usuarioBusId, LiberarAsientoDto dto, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        var ocupacion = await _db.OcupacionesAsientos.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == ocupacionId && o.ViajeId == viajeId, ct)
            ?? throw new ReglaNegocioException(404, "La ocupación no pertenece a este viaje.");
        if (ocupacion.Estado != EstadosOcupacion.Abordado)
            throw new ReglaNegocioException(409, "La ocupación ya no está abordada.");

        var rutaId = await ObtenerRutaIdAsync(viaje.FrecuenciaId, ct);
        if (!await _db.RutaParadas.AnyAsync(p => p.Id == dto.ParadaLiberacionId && p.RutaId == rutaId, ct))
            throw new ReglaNegocioException(400, "La parada de liberación no pertenece a la ruta del viaje.");

        try
        {
            await _db.Database.ExecuteSqlAsync(
                $"SELECT liberar_asiento({ocupacionId}, {usuarioBusId}, {dto.ParadaLiberacionId}, {dto.Observacion}::text)", ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.RaiseException)
        {
            throw new ReglaNegocioException(409, ex.MessageText);
        }

        return await ObtenerOcupacionDtoAsync(ocupacionId, ct);
    }
    private const string AsientoUtilizado = "UTILIZADO";
    private const string MapaLibre = "LIBRE";
    private const string MapaReservado = "RESERVADO";
    private const string MapaVendido = "VENDIDO";

    private static readonly string[] EstadosAsientoVendido = { "RETENIDO", AsientoConfirmado, AsientoUtilizado };

    public async Task<IReadOnlyList<AsientoMapaDto>> ObtenerMapaAsientosAsync(
        long viajeId, long usuarioBusId, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);

        var asientos = await _db.AsientosBus.AsNoTracking().Include(a => a.TipoAsiento)
            .Where(a => a.BusId == viaje.BusId && a.Activo)
            .OrderBy(a => a.Piso).ThenBy(a => a.Fila).ThenBy(a => a.Columna)
            .ToListAsync(ct);
        var ventas = await _db.VentaAsientos.AsNoTracking().Include(v => v.Pasajero)
            .Where(v => v.ViajeId == viajeId && EstadosAsientoVendido.Contains(v.EstadoAsiento))
            .ToListAsync(ct);
        var ocupaciones = await _db.OcupacionesAsientos.AsNoTracking()
            .Where(o => o.ViajeId == viajeId)
            .ToListAsync(ct);

        return asientos.Select(a => ConstruirAsientoMapa(a, ventas, ocupaciones)).ToList();
    }

    public async Task ExtenderBoletoAsync(
        long viajeId, long ventaAsientoId, long usuarioBusId, ExtenderBoletoDto dto, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        var venta = await _db.VentaAsientos.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == ventaAsientoId && v.ViajeId == viajeId, ct)
            ?? throw new ReglaNegocioException(404, "El asiento vendido no pertenece a este viaje.");
        if (venta.EstadoAsiento is not (AsientoConfirmado or AsientoUtilizado))
            throw new ReglaNegocioException(409, "Solo se extiende un boleto CONFIRMADO o UTILIZADO.");

        var rutaId = await ObtenerRutaIdAsync(viaje.FrecuenciaId, ct);
        var destino = await _db.RutaParadas.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == dto.DestinoNuevoId && p.RutaId == rutaId, ct)
            ?? throw new ReglaNegocioException(400, "El nuevo destino no pertenece a la ruta del viaje.");
        if (destino.Orden <= venta.OrdenDestino)
            throw new ReglaNegocioException(400, "El nuevo destino debe estar después del destino actual.");

        try
        {
            await _db.Database.ExecuteSqlAsync(
                $"SELECT extender_boleto({ventaAsientoId}, {usuarioBusId}, {dto.DestinoNuevoId}, {dto.MontoAdicional}, {dto.MetodoPago}, {dto.Observacion}::text)", ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.RaiseException)
        {
            throw new ReglaNegocioException(409, ex.MessageText);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ExclusionViolation)
        {
            throw new ReglaNegocioException(409, "El asiento está reservado en el tramo adicional.");
        }
    }

        public async Task<ReporteViajeDto> FinalizarViajeAsync(long viajeId, long usuarioBusId, CancellationToken ct = default)
    {
        var viaje = await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct);
        ExigirEnCurso(viaje);

        if (await _db.OcupacionesAsientos.AnyAsync(o => o.ViajeId == viajeId && o.Estado == EstadosOcupacion.Abordado, ct))
            throw new ReglaNegocioException(409, "No se puede finalizar el viaje mientras haya pasajeros abordados sin liberar.");

        // Quien tenía asiento pagado y nunca se registró queda como "no abordó".
        var sinRegistro = await _db.VentaAsientos.AsNoTracking()
            .Where(v => v.ViajeId == viajeId && v.EstadoAsiento == AsientoConfirmado
                && !v.OcupacionesAsientos.Any(o => o.Estado != EstadosOcupacion.Cancelado))
            .ToListAsync(ct);
        _db.OcupacionesAsientos.AddRange(sinRegistro.Select(v => new OcupacionesAsiento
        {
            VentaAsientoId = v.Id,
            ViajeId = viajeId,
            AsientoBusId = v.AsientoBusId,
            PasajeroId = v.PasajeroId,
            ParadaAbordajeId = v.OrigenRutaParadaId,
            UsuarioBusAbordajeId = usuarioBusId,
            Estado = EstadosOcupacion.NoPresentado,
            Observacion = "No abordó (registrado al finalizar el viaje)."
        }));

        viaje.Estado = EstadosViaje.Finalizado;
        viaje.FinalizadoEn = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await ConstruirReporteAsync(viaje, ct);
    }

    public async Task<ReporteViajeDto> ObtenerReporteAsync(long viajeId, long usuarioBusId, CancellationToken ct = default)
        => await ConstruirReporteAsync(await CargarViajeAsignadoAsync(viajeId, usuarioBusId, ct), ct);

    public async Task<IReadOnlyList<HistorialViajeDto>> ListarHistorialAsync(
        long usuarioBusId, CancellationToken ct = default)
        => await _db.Viajes.AsNoTracking()
            .Where(v => v.UsuarioBusId == usuarioBusId)
            .OrderByDescending(v => v.SalidaProgramada)
            .Select(v => new HistorialViajeDto(
                v.Id, v.Estado, v.SalidaProgramada, v.IniciadoEn, v.FinalizadoEn,
                v.Bus.NumeroInterno, v.Bus.Placa,
                v.FrecuenciaId, v.Frecuencia.Codigo, v.Frecuencia.HoraSalida,
                v.Frecuencia.Ruta.OrigenLugar.Nombre, v.Frecuencia.Ruta.DestinoLugar.Nombre,
                v.OcupacionesAsientos.Count(o =>
                    o.Estado == EstadosOcupacion.Abordado || o.Estado == EstadosOcupacion.Liberado),
                v.OcupacionesAsientos.Count(o => o.Estado == EstadosOcupacion.NoPresentado)))
            .ToListAsync(ct);

    // --- PRIVADOS ---
    private async Task<Viaje> CargarViajeAsignadoAsync(long viajeId, long usuarioBusId, CancellationToken ct)
    {
        var viaje = await _db.Viajes.FirstOrDefaultAsync(v => v.Id == viajeId, ct)
            ?? throw new ReglaNegocioException(404, "El viaje no existe.");
        if (viaje.UsuarioBusId != usuarioBusId)
            throw new ReglaNegocioException(403, "El viaje no está asignado a este usuario.");
        return viaje;
    }

    private static void ExigirEnCurso(Viaje viaje)
    {
        if (viaje.Estado != EstadosViaje.EnCurso)
            throw new ReglaNegocioException(409, "El viaje debe estar EN_CURSO.");
    }

    private static string? MotivoRechazo(Boleto b, long viajeId)
    {
        if (b.VentaAsiento.ViajeId != viajeId) return "El boleto no corresponde a este viaje.";
        if (b.Estado != BoletoActivo) return $"El boleto no está activo (estado: {b.Estado}).";
        if (b.VentaAsiento.EstadoAsiento != AsientoConfirmado) return "El asiento del boleto no está confirmado.";
        return null;
    }

    private static ValidacionesBoleto NuevaValidacion(
        long boletoId, long viajeId, long usuarioBusId, string resultado, string? observacion)
        => new()
        {
            BoletoId = boletoId,
            ViajeId = viajeId,
            UsuarioBusId = usuarioBusId,
            Resultado = resultado,
            Observacion = observacion
        };

    private async Task<long> ObtenerRutaIdAsync(long frecuenciaId, CancellationToken ct)
        => await _db.Frecuencias.AsNoTracking()
            .Where(f => f.Id == frecuenciaId).Select(f => f.RutaId).SingleAsync(ct);

    private static OcupacionAsientoDto MapearOcupacion(OcupacionesAsiento o) => new(
        o.Id, o.VentaAsientoId, o.ViajeId, o.AsientoBusId, o.PasajeroId, o.ParadaAbordajeId,
        o.ParadaLiberacionId, o.Estado, o.AbordadoEn, o.LiberadoEn, o.Observacion);

    private async Task<OcupacionAsientoDto> ObtenerOcupacionDtoAsync(long id, CancellationToken ct)
        => MapearOcupacion(await _db.OcupacionesAsientos.AsNoTracking().SingleAsync(o => o.Id == id, ct));
    private static AsientoMapaDto ConstruirAsientoMapa(
        AsientosBu a, IReadOnlyList<VentaAsiento> ventas, IReadOnlyList<OcupacionesAsiento> ocupaciones)
    {
        var activa = ocupaciones.FirstOrDefault(o => o.AsientoBusId == a.Id && o.Estado == EstadosOcupacion.Abordado);
        var pendientes = ventas
            .Where(v => v.AsientoBusId == a.Id
                && !ocupaciones.Any(o => o.VentaAsientoId == v.Id && o.Estado == EstadosOcupacion.Liberado))
            .OrderBy(v => v.OrdenOrigen)
            .ToList();
        var venta = activa is null ? pendientes.FirstOrDefault() : pendientes.FirstOrDefault(v => v.Id == activa.VentaAsientoId);

        var estado = activa is not null ? EstadosOcupacion.Abordado
            : venta is null ? MapaLibre
            : ocupaciones.Any(o => o.VentaAsientoId == venta.Id && o.Estado == EstadosOcupacion.NoPresentado)
                ? EstadosOcupacion.NoPresentado
            : venta.EstadoAsiento == AsientoConfirmado || venta.EstadoAsiento == AsientoUtilizado ? MapaVendido
            : MapaReservado;

        return new AsientoMapaDto(
            a.Id, a.Numero, a.Piso, a.Fila, a.Columna, a.TipoAsiento.Nombre, estado,
            venta?.Id, activa?.Id,
            venta is null ? null : $"{venta.Pasajero.Nombres} {venta.Pasajero.Apellidos}");
    }

    private async Task<ReporteViajeDto> ConstruirReporteAsync(Viaje viaje, CancellationToken ct)
    {
        var conteos = await _db.OcupacionesAsientos.AsNoTracking()
            .Where(o => o.ViajeId == viaje.Id)
            .GroupBy(o => o.Estado)
            .Select(g => new { Estado = g.Key, Total = g.Count() })
            .ToListAsync(ct);
        int Total(string estado) => conteos.Where(c => c.Estado == estado).Sum(c => c.Total);

        var ingresos = await _db.VentaAsientos.AsNoTracking()
            .Where(v => v.ViajeId == viaje.Id
                && (v.EstadoAsiento == AsientoConfirmado || v.EstadoAsiento == AsientoUtilizado))
            .SumAsync(v => (decimal?)v.PrecioFinal, ct) ?? 0m;

        int? duracion = viaje.IniciadoEn is null
            ? null
            : (int)Math.Round(((viaje.FinalizadoEn ?? DateTime.UtcNow) - viaje.IniciadoEn.Value).TotalMinutes);

        return new ReporteViajeDto(
            viaje.Id, viaje.Estado, viaje.SalidaProgramada, viaje.IniciadoEn, viaje.FinalizadoEn, duracion,
            Total(EstadosOcupacion.Abordado) + Total(EstadosOcupacion.Liberado),
            Total(EstadosOcupacion.NoPresentado),
            Total(EstadosOcupacion.Liberado),
            ingresos);
    }
}