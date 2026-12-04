using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

public class BusService : IBusService
{
    private readonly EcuaRutasDbContext _db;

    public BusService(EcuaRutasDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<BusDto>> ListarAsync(
        long cooperativaId,
        long? grupoBusId = null,
        string? estado = null,
        CancellationToken ct = default)
    {
        var consulta = _db.Buses
            .AsNoTracking()
            .Where(b => b.CooperativaId == cooperativaId);

        if (grupoBusId.HasValue)
            consulta = consulta.Where(b => b.GrupoBusId == grupoBusId);

        if (!string.IsNullOrWhiteSpace(estado))
            consulta = consulta.Where(b => b.Estado == estado);

        var buses = await consulta
            .OrderBy(b => b.NumeroInterno)
            .ToListAsync(ct);

        return buses.Select(Mapear).ToList();
    }

    public async Task<BusDto?> ObtenerAsync(long id, CancellationToken ct = default)
    {
        var bus = await _db.Buses
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        return bus is null ? null : Mapear(bus);
    }

    public async Task<BusDto> CrearAsync(CrearBusRequest request, CancellationToken ct = default)
    {
        await ValidarReferenciasAsync(request.CooperativaId, null, null, ct);
        var asientos = await ValidarPrerrequisitosAsync(request, ct);
        var numeroInterno = request.NumeroInterno.Trim();
        var placa = request.Placa.Trim().ToUpperInvariant();
        await ValidarDuplicadosAsync(request.CooperativaId, numeroInterno, placa, null, ct);
        
        var bus = new Bus
        {
            CooperativaId = request.CooperativaId,
            GrupoBusId = request.GrupoBusId,
            PlantillaId = request.PlantillaId,
            NumeroInterno = numeroInterno,
            Placa = placa,
            Color = request.Color,
            MarcaChasis = request.MarcaChasis,
            MarcaCarroceria = request.MarcaCarroceria,
            Modelo = request.Modelo,
            Anio = (short?)request.Anio,
            Pisos = (short)request.Pisos,
            // La capacidad sale de la plantilla para que coincida con los asientos reales.
            Capacidad = (short)asientos.Count,
            TieneBanio = request.TieneBanio,
            FotoUrl = request.FotoUrl,
            Estado = EstadosBus.Activo,
            CreadoEn = DateTime.UtcNow
        };

        // La unidad y sus asientos se guardan juntos, en una sola transacción.
        foreach (var asiento in asientos)
        {
            bus.AsientosBus.Add(new AsientosBu
            {
                TipoAsientoId = asiento.TipoAsientoId,
                Numero = asiento.Numero,
                Piso = asiento.Piso,
                Fila = asiento.Fila,
                Columna = asiento.Columna,
                Activo = true
            });
        }

        _db.Buses.Add(bus);
        await _db.SaveChangesAsync(ct);

        return Mapear(bus);
    }

    public async Task<BusDto?> ActualizarAsync(long id, ActualizarBusRequest request, CancellationToken ct = default)
    {
        var bus = await _db.Buses.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bus is null)
            return null;
        await ValidarReferenciasAsync(bus.CooperativaId, request.GrupoBusId, null, ct);
        if (bus.GrupoBusId is not null && request.GrupoBusId is null)
            throw new ConflictoException("La unidad no puede quedar sin grupo de buses.");
        if (request.GrupoBusId != bus.GrupoBusId &&
            !await _db.GruposBuses.AnyAsync(g => g.Id == request.GrupoBusId && g.Activo, ct))
            throw new ConflictoException("El grupo de buses seleccionado está inactivo.");
        var numeroInterno = request.NumeroInterno.Trim();
        var placa = request.Placa.Trim().ToUpperInvariant();
        await ValidarDuplicadosAsync(bus.CooperativaId, numeroInterno, placa, id, ct);

        var cambiaDatosProtegidos =
            bus.GrupoBusId != request.GrupoBusId ||
            bus.NumeroInterno != numeroInterno ||
            bus.Placa != placa ||
            bus.Pisos != request.Pisos ||
            bus.Capacidad != request.Capacidad ||
            bus.TieneBanio != request.TieneBanio ||
            (bus.Estado != request.Estado && request.Estado == EstadosBus.Inactivo);

        if (cambiaDatosProtegidos &&
            await ProteccionBoletosVendidos.EnBusAsync(_db, id, ct))
            throw new ConflictoException(
                "No se puede modificar la identidad, la estructura o desactivar un bus con boletos vendidos.");

        bus.GrupoBusId = request.GrupoBusId;
        // La plantilla solo cambia al asignarla al bus (copia sus asientos); aquí se conserva.
        bus.NumeroInterno = numeroInterno;
        bus.Placa = placa;
        bus.Color = request.Color;
        bus.MarcaChasis = request.MarcaChasis;
        bus.MarcaCarroceria = request.MarcaCarroceria;
        bus.Modelo = request.Modelo;
        bus.Anio = (short?)request.Anio;
        bus.Pisos = (short)request.Pisos;
        bus.Capacidad = (short)request.Capacidad;
        bus.TieneBanio = request.TieneBanio;
        bus.FotoUrl = request.FotoUrl;
        bus.Estado = request.Estado;

        await _db.SaveChangesAsync(ct);

        return Mapear(bus);
    }

    public async Task<bool> DarDeBajaAsync(long id, CancellationToken ct = default)
    {
        var bus = await _db.Buses.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bus is null)
            return false;

        if (await ProteccionBoletosVendidos.EnBusAsync(_db, id, ct))
            throw new ConflictoException(
                "No se puede dar de baja el bus mientras existan boletos vendidos asociados.");

        bus.Estado = EstadosBus.Inactivo;
        await _db.SaveChangesAsync(ct);

        return true;
    }

    // No se registra una unidad sin grupo ni plantilla. Devuelve los asientos a copiar.
    private async Task<List<PlantillaAsiento>> ValidarPrerrequisitosAsync(
        CrearBusRequest request, CancellationToken ct)
    {
        var faltantes = new List<string>();

        if (!await _db.GruposBuses.AnyAsync(
                g => g.CooperativaId == request.CooperativaId && g.Activo, ct))
            faltantes.Add("un grupo de buses activo");

        if (!await _db.PlantillasBus.AnyAsync(p => p.Activa
                && (p.CooperativaId == request.CooperativaId || p.CooperativaId == null)
                && p.PlantillaAsientos.Any(a => a.Activo), ct))
            faltantes.Add("una plantilla de asientos con asientos definidos");

        if (faltantes.Count > 0)
            throw new ConflictoException(
                $"No se puede registrar la unidad. Primero cree {string.Join(" y ", faltantes)}.");

        if (request.GrupoBusId is null)
            throw new ConflictoException("Seleccione el grupo de buses de la unidad.");
        if (request.PlantillaId is null)
            throw new ConflictoException("Seleccione la plantilla de asientos de la unidad.");

        if (!await _db.GruposBuses.AnyAsync(g => g.Id == request.GrupoBusId
                && g.CooperativaId == request.CooperativaId && g.Activo, ct))
            throw new RecursoNoEncontradoException(
                "El grupo de buses no existe, está inactivo o es de otra cooperativa.");

        var plantilla = await _db.PlantillasBus.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PlantillaId && p.Activa
                && (p.CooperativaId == request.CooperativaId || p.CooperativaId == null), ct)
            ?? throw new RecursoNoEncontradoException(
                "La plantilla no existe, está inactiva o es de otra cooperativa.");

        if (plantilla.Pisos != request.Pisos)
            throw new ConflictoException(
                $"La plantilla es de {plantilla.Pisos} piso(s) y la unidad indica {request.Pisos}.");

        var asientos = await _db.PlantillaAsientos.AsNoTracking()
            .Where(a => a.PlantillaId == plantilla.Id && a.Activo)
            .ToListAsync(ct);

        for (var piso = 1; piso <= plantilla.Pisos; piso++)
        {
            if (!asientos.Any(a => a.Piso == piso))
                throw new ConflictoException(
                    $"La plantilla no tiene asientos en el Piso {piso}. Complétela antes de usarla.");
        }

        return asientos;
    }

    private async Task ValidarReferenciasAsync(
        long cooperativaId,
        long? grupoBusId,
        long? plantillaId,
        CancellationToken ct)
    {
        var existeCooperativa = await _db.Cooperativas.AnyAsync(c => c.Id == cooperativaId, ct);
        if (!existeCooperativa)
            throw new RecursoNoEncontradoException($"No existe la cooperativa con id {cooperativaId}.");

        if (grupoBusId.HasValue)
        {
            var existeGrupo = await _db.GruposBuses.AnyAsync(
                g => g.Id == grupoBusId.Value && g.CooperativaId == cooperativaId, ct);
            if (!existeGrupo)
                throw new RecursoNoEncontradoException(
                    $"No existe el grupo {grupoBusId.Value} en la cooperativa {cooperativaId}.");
        }

        if (plantillaId.HasValue)
        {
            var existePlantilla = await _db.PlantillasBus.AnyAsync(p => p.Id == plantillaId.Value, ct);
            if (!existePlantilla)
                throw new RecursoNoEncontradoException($"No existe la plantilla con id {plantillaId.Value}.");
        }
    }

        private async Task ValidarDuplicadosAsync(
        long cooperativaId,
        string numeroInterno,
        string placa,
        long? idActual,
        CancellationToken ct)
    {
        var placaRepetida = await _db.Buses.AnyAsync(
            b => b.Placa == placa && b.Id != idActual, ct);
        if (placaRepetida)
            throw new ConflictoException($"Ya existe un bus con la placa '{placa}'.");

        var numeroRepetido = await _db.Buses.AnyAsync(
            b => b.CooperativaId == cooperativaId && b.NumeroInterno == numeroInterno && b.Id != idActual, ct);
        if (numeroRepetido)
            throw new ConflictoException(
                $"Ya existe un bus con el número interno '{numeroInterno}' en esta cooperativa.");
    }

    private static BusDto Mapear(Bus bus) => new()
    {
        Id = bus.Id,
        CooperativaId = bus.CooperativaId,
        GrupoBusId = bus.GrupoBusId,
        PlantillaId = bus.PlantillaId,
        NumeroInterno = bus.NumeroInterno,
        Placa = bus.Placa,
        Color = bus.Color,
        MarcaChasis = bus.MarcaChasis,
        MarcaCarroceria = bus.MarcaCarroceria,
        Modelo = bus.Modelo,
        Anio = bus.Anio,
        Pisos = bus.Pisos,
        Capacidad = bus.Capacidad,
        TieneBanio = bus.TieneBanio,
        FotoUrl = bus.FotoUrl,
        Estado = bus.Estado
    };
}
