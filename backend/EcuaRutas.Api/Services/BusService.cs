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
        if (!request.PlantillaId.HasValue || request.PlantillaId.Value < 1)
            throw new ConflictoException("Seleccione una plantilla de asientos.");

        await ValidarReferenciasAsync(request.CooperativaId, request.GrupoBusId, request.PlantillaId, ct);
        var plantilla = await _db.PlantillasBus.AsNoTracking()
            .FirstAsync(p => p.Id == request.PlantillaId.Value, ct);
        var asientos = await _db.PlantillaAsientos.AsNoTracking()
            .Where(a => a.PlantillaId == plantilla.Id)
            .OrderBy(a => a.Id).ToListAsync(ct);
        var activos = asientos.Count(a => a.Activo);
        if (activos is < 1 or > 32767)
            throw new ConflictoException("La plantilla debe tener asientos activos.");

        var numeroInterno = request.NumeroInterno.Trim();
        var placa = request.Placa.Trim().ToUpperInvariant();
        await ValidarDuplicadosAsync(request.CooperativaId, numeroInterno, placa, null, ct);
        var chasis = await NormalizarMarcaAsync(request.MarcaChasis, "CHASIS", null, ct);
        var carroceria = await NormalizarMarcaAsync(request.MarcaCarroceria, "CARROCERIA", null, ct);

        // El bus y sus asientos se crean en un solo SaveChanges de EF Core.
        // Esto evita dejar buses nuevos sin asientos cuando se interrumpe la asignacion.
        var bus = new Bus
        {
            CooperativaId = request.CooperativaId,
            GrupoBusId = request.GrupoBusId,
            PlantillaId = plantilla.Id,
            NumeroInterno = numeroInterno,
            Placa = placa,
            Color = null,
            MarcaChasis = chasis,
            MarcaCarroceria = carroceria,
            Modelo = request.Modelo?.Trim(),
            Anio = (short?)request.Anio,
            Pisos = plantilla.Pisos,
            Capacidad = (short)activos,
            TieneBanio = plantilla.TieneBanio,
            Estado = EstadosBus.Activo,
            CreadoEn = DateTime.UtcNow,
            AsientosBus = asientos.Select(a => new AsientosBu
            {
                TipoAsientoId = a.TipoAsientoId,
                Numero = a.Numero,
                Piso = a.Piso,
                Fila = a.Fila,
                Columna = a.Columna,
                Activo = a.Activo
            }).ToList()
        };

        _db.Buses.Add(bus);
        await _db.SaveChangesAsync(ct);
        return Mapear(bus);
    }

    public async Task<BusDto?> ActualizarAsync(long id, ActualizarBusRequest request, CancellationToken ct = default)
    {
        var bus = await _db.Buses.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bus is null) return null;

        await ValidarReferenciasAsync(bus.CooperativaId, request.GrupoBusId, null, ct);
        var numeroInterno = request.NumeroInterno.Trim();
        var placa = request.Placa.Trim().ToUpperInvariant();
        await ValidarDuplicadosAsync(bus.CooperativaId, numeroInterno, placa, id, ct);
        var chasis = await NormalizarMarcaAsync(request.MarcaChasis, "CHASIS", bus.MarcaChasis, ct);
        var carroceria = await NormalizarMarcaAsync(request.MarcaCarroceria, "CARROCERIA", bus.MarcaCarroceria, ct);

        var cambiaDatosProtegidos =
            bus.GrupoBusId != request.GrupoBusId ||
            bus.NumeroInterno != numeroInterno ||
            bus.Placa != placa ||
            (bus.Estado != request.Estado && request.Estado == EstadosBus.Inactivo);

        if (cambiaDatosProtegidos && await ProteccionBoletosVendidos.EnBusAsync(_db, id, ct))
            throw new ConflictoException(
                "No se puede modificar la identidad ni desactivar un bus con boletos vendidos.");

        bus.GrupoBusId = request.GrupoBusId;
        bus.NumeroInterno = numeroInterno;
        bus.Placa = placa;
        bus.MarcaChasis = chasis;
        bus.MarcaCarroceria = carroceria;
        bus.Modelo = request.Modelo?.Trim();
        bus.Anio = (short?)request.Anio;
        bus.Estado = request.Estado;
        // Capacidad, pisos y bano provienen de la plantilla; color y foto no se reescriben.
        // La fotografia solo se sustituye por el endpoint protegido de subida.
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
            var existePlantilla = await _db.PlantillasBus.AnyAsync(p => p.Id == plantillaId.Value && p.Activa
                && (p.CooperativaId == null || p.CooperativaId == cooperativaId), ct);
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

    private async Task<string?> NormalizarMarcaAsync(
        string? nombre, string tipo, string? anterior, CancellationToken ct)
    {
        var limpio = nombre?.Trim();
        if (string.IsNullOrWhiteSpace(limpio)) return null;
        if (string.Equals(limpio, anterior, StringComparison.OrdinalIgnoreCase))
            return anterior;

        var minuscula = limpio.ToLowerInvariant();
        var marca = await _db.MarcasBusCatalogo.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Tipo == tipo && m.Activo && m.Nombre.ToLower() == minuscula, ct);
        if (marca is null)
            throw new ConflictoException($"La marca de {tipo.ToLowerInvariant()} debe seleccionarse del catalogo vigente.");
        return marca.Nombre;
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
