using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

public class PlantillaService : IPlantillaService
{
    private readonly EcuaRutasDbContext _db;

    public PlantillaService(EcuaRutasDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<TipoAsientoDto>> ListarTiposAsientoAsync(long? cooperativaId = null, CancellationToken ct = default)
    {
        var consulta = _db.TiposAsientos.AsNoTracking().Where(t => t.Activo);

        // Con cooperativa: sus tipos propios más los generales (cooperativa_id nulo)
        if (cooperativaId.HasValue)
            consulta = consulta.Where(t => t.CooperativaId == cooperativaId || t.CooperativaId == null);

        var tipos = await consulta.OrderBy(t => t.Nombre).ToListAsync(ct);
        var resultado = tipos.Select(MapearTipo).ToList();

        if (cooperativaId.HasValue)
        {
            var deshabilitados = await _db.TiposAsientoDeshabilitados.AsNoTracking()
                .Where(d => d.CooperativaId == cooperativaId.Value)
                .Select(d => d.TipoAsientoId)
                .ToListAsync(ct);
            foreach (var tipo in resultado)
                tipo.Habilitado = !deshabilitados.Contains(tipo.Id);
        }

        return resultado;
    }

    public async Task<TipoAsientoDto?> ObtenerTipoAsientoAsync(long id, CancellationToken ct = default)
    {
        var tipo = await _db.TiposAsientos.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        return tipo is null ? null : MapearTipo(tipo);
    }

    public async Task<TipoAsientoDto> CrearTipoAsientoAsync(CrearTipoAsientoRequest request, CancellationToken ct = default)
    {
        if (request.CooperativaId.HasValue &&
            !await _db.Cooperativas.AnyAsync(c => c.Id == request.CooperativaId.Value, ct))
            throw new RecursoNoEncontradoException($"No existe la cooperativa con id {request.CooperativaId}.");

        var nombre = request.Nombre.Trim();
        await ValidarNombreTipoUnicoAsync(nombre, request.CooperativaId, null, ct);

        var tipo = new TiposAsiento
        {
            CooperativaId = request.CooperativaId,
            Nombre = nombre,
            RecargoPorcentaje = request.RecargoPorcentaje,
            Activo = true
        };

        _db.TiposAsientos.Add(tipo);
        await _db.SaveChangesAsync(ct);

        return MapearTipo(tipo);
    }

    public async Task<TipoAsientoDto?> ActualizarTipoAsientoAsync(
        long id, ActualizarTipoAsientoRequest request, CancellationToken ct = default)
    {
        var tipo = await _db.TiposAsientos.FirstOrDefaultAsync(t => t.Id == id, ct);

        if (tipo is null)
            return null;

        var nombre = request.Nombre.Trim();
        await ValidarNombreTipoUnicoAsync(nombre, tipo.CooperativaId, id, ct);

        tipo.Nombre = nombre;
        tipo.RecargoPorcentaje = request.RecargoPorcentaje;
        await _db.SaveChangesAsync(ct);

        return MapearTipo(tipo);
    }

    public async Task<bool> DesactivarTipoAsientoAsync(long id, CancellationToken ct = default)
    {
        var tipo = await _db.TiposAsientos.FirstOrDefaultAsync(t => t.Id == id, ct);

        if (tipo is null)
            return false;

        tipo.Activo = false;
        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<bool> CambiarDisponibilidadTipoAsync(
        long tipoId, long cooperativaId, bool habilitado, CancellationToken ct = default)
    {
        var tipo = await _db.TiposAsientos.AsNoTracking().FirstOrDefaultAsync(
            t => t.Id == tipoId && t.Activo
                && (t.CooperativaId == null || t.CooperativaId == cooperativaId), ct);
        if (tipo is null) return false;

        // Solo los asientos especiales (con recargo o descuento) se pueden deshabilitar.
        if (!habilitado && tipo.RecargoPorcentaje == 0)
            throw new ConflictoException("El asiento normal no se puede deshabilitar.");

        var actual = await _db.TiposAsientoDeshabilitados.FirstOrDefaultAsync(
            d => d.CooperativaId == cooperativaId && d.TipoAsientoId == tipoId, ct);

        if (habilitado && actual is not null)
            _db.TiposAsientoDeshabilitados.Remove(actual);
        else if (!habilitado && actual is null)
            _db.TiposAsientoDeshabilitados.Add(new TipoAsientoDeshabilitado
            {
                CooperativaId = cooperativaId,
                TipoAsientoId = tipoId
            });

        await _db.SaveChangesAsync(ct);
        return true;
    }

    // Dentro de una cooperativa no puede repetirse el nombre de un tipo activo
    // (ni coincidir con uno general).
    private async Task ValidarNombreTipoUnicoAsync(
        string nombre, long? cooperativaId, long? excluirId, CancellationToken ct)
    {
        var minuscula = nombre.ToLower();

        var repetido = await _db.TiposAsientos.AnyAsync(t =>
            t.Activo
            && t.Id != excluirId
            && t.Nombre.ToLower() == minuscula
            && (t.CooperativaId == cooperativaId || t.CooperativaId == null), ct);

        if (repetido)
            throw new ConflictoException("Ya existe un tipo de asiento con ese nombre.");
    }

    public async Task<IReadOnlyList<PlantillaBusDto>> ListarAsync(long? cooperativaId = null, CancellationToken ct = default)
    {
        var consulta = _db.PlantillasBus.AsNoTracking().Where(p => p.Activa);

        if (cooperativaId.HasValue)
            consulta = consulta.Where(p => p.CooperativaId == cooperativaId || p.CooperativaId == null);

        var plantillas = await consulta.OrderBy(p => p.Nombre).ToListAsync(ct);
        return plantillas.Select(MapearPlantilla).ToList();
    }

    public async Task<PlantillaBusDto?> ObtenerAsync(long id, CancellationToken ct = default)
    {
        var plantilla = await _db.PlantillasBus.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return plantilla is null ? null : MapearPlantilla(plantilla);
    }

    public async Task<PlantillaBusDto> CrearAsync(CrearPlantillaBusRequest request, CancellationToken ct = default)
    {
        if (request.CooperativaId.HasValue &&
            !await _db.Cooperativas.AnyAsync(c => c.Id == request.CooperativaId.Value, ct))
            throw new RecursoNoEncontradoException($"No existe la cooperativa con id {request.CooperativaId}.");

        var plantilla = new PlantillasBu
        {
            CooperativaId = request.CooperativaId,
            Nombre = request.Nombre.Trim(),
            Pisos = (short)request.Pisos,
            TieneBanio = request.TieneBanio,
            Activa = true
        };

        _db.PlantillasBus.Add(plantilla);
        await _db.SaveChangesAsync(ct);

        return MapearPlantilla(plantilla);
    }

    public async Task<PlantillaBusDto?> ActualizarAsync(
        long id, ActualizarPlantillaBusRequest request, CancellationToken ct = default)
    {
        var plantilla = await _db.PlantillasBus.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (plantilla is null)
            return null;

        if (plantilla.TieneBanio != request.TieneBanio &&
            await ProteccionBoletosVendidos.EnPlantillaAsync(_db, id, ct))
            throw new ConflictoException(
                "No se puede modificar la configuracion de esta plantilla: existen boletos vendidos.");

        plantilla.Nombre = request.Nombre.Trim();
        plantilla.TieneBanio = request.TieneBanio;
        await _db.SaveChangesAsync(ct);

        return MapearPlantilla(plantilla);
    }

    public async Task<bool> DesactivarAsync(long id, CancellationToken ct = default)
    {
        var plantilla = await _db.PlantillasBus.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (plantilla is null)
            return false;

        if (await ProteccionBoletosVendidos.EnPlantillaAsync(_db, id, ct))
            throw new ConflictoException(
                "No se puede desactivar la plantilla porque existen boletos vendidos asociados.");

        plantilla.Activa = false;
        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<IReadOnlyList<PlantillaAsientoDto>?> ObtenerDisposicionAsync(long plantillaId, CancellationToken ct = default)
    {
        var existe = await _db.PlantillasBus.AnyAsync(p => p.Id == plantillaId, ct);
        if (!existe) return null;

        var asientos = await _db.PlantillaAsientos.AsNoTracking()
            .Where(a => a.PlantillaId == plantillaId)
            .OrderBy(a => a.Piso).ThenBy(a => a.Fila).ThenBy(a => a.Columna)
            .ToListAsync(ct);

        return asientos.Select(MapearAsiento).ToList();
    }

    public async Task<IReadOnlyList<PlantillaAsientoDto>?> DefinirDisposicionAsync(long plantillaId, IReadOnlyList<CrearAsientoPlantillaRequest> asientos, CancellationToken ct = default)
    {
        var plantilla = await _db.PlantillasBus.FirstOrDefaultAsync(p => p.Id == plantillaId, ct);
        if (plantilla is null) return null;

        if (await ProteccionBoletosVendidos.EnPlantillaAsync(_db, plantillaId, ct))
            throw new ConflictoException(
                "No se puede cambiar la distribucion de asientos: existen boletos vendidos.");

        var errores = DisposicionPlantillaValidator.Validar(plantilla.Pisos, asientos);
        if (errores.Count > 0)
            throw new ArgumentException(string.Join(" ", errores));

        var tiposIds = asientos.Select(a => a.TipoAsientoId).Distinct().ToList();
        var tiposExistentes = await _db.TiposAsientos.CountAsync(t => tiposIds.Contains(t.Id), ct);
        if (tiposExistentes != tiposIds.Count)
            throw new RecursoNoEncontradoException("Uno o más tipos de asiento no existen.");

        var anteriores = await _db.PlantillaAsientos
            .Where(a => a.PlantillaId == plantillaId)
            .ToListAsync(ct);
        _db.PlantillaAsientos.RemoveRange(anteriores);

        var nuevos = asientos.Select(a => new PlantillaAsiento
        {
            PlantillaId = plantillaId,
            TipoAsientoId = a.TipoAsientoId,
            Numero = a.Numero.Trim(),
            Piso = (short)a.Piso,
            Fila = (short?)a.Fila,
            Columna = (short?)a.Columna,
            Activo = true
        }).ToList();

        _db.PlantillaAsientos.AddRange(nuevos);
        await _db.SaveChangesAsync(ct);

        return nuevos.Select(MapearAsiento).ToList();
    }

    private static PlantillaAsientoDto MapearAsiento(PlantillaAsiento a) => new()
    {
        Id = a.Id,
        PlantillaId = a.PlantillaId,
        TipoAsientoId = a.TipoAsientoId,
        Numero = a.Numero,
        Piso = a.Piso,
        Fila = a.Fila,
        Columna = a.Columna,
        Activo = a.Activo
    };

    public async Task<bool> AsignarABusAsync(long busId, long plantillaId, CancellationToken ct = default)
    {
        var bus = await _db.Buses.FirstOrDefaultAsync(b => b.Id == busId, ct);
        if (bus is null) return false;

        if (bus.PlantillaId == plantillaId)
            return true;

        if (await ProteccionBoletosVendidos.EnBusAsync(_db, busId, ct))
            throw new ConflictoException(
                "No se puede cambiar la plantilla de este bus: existen boletos vendidos.");

        var plantilla = await _db.PlantillasBus.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == plantillaId, ct);
        if (plantilla is null) return false;
        if (!plantilla.Activa)
            throw new ConflictoException("La plantilla está inactiva.");

        var plantillaAsientos = await _db.PlantillaAsientos.AsNoTracking()
            .Where(a => a.PlantillaId == plantillaId)
            .ToListAsync(ct);

        if (plantillaAsientos.Count == 0)
            throw new ConflictoException("La plantilla no tiene asientos definidos.");

        for (var piso = 1; piso <= plantilla.Pisos; piso++)
        {
            if (!plantillaAsientos.Any(a => a.Piso == piso && a.Activo))
                throw new ConflictoException(
                    $"La plantilla no tiene asientos en el Piso {piso}. Complétela antes de usarla.");
        }

        if (await ProteccionBoletosVendidos.HayReferenciasDeAsientosAsync(_db, busId, ct))
            throw new ConflictoException(
                "No se pueden recrear asientos vinculados a reservas, ventas o abordajes.");

        var anteriores = await _db.AsientosBus
            .Where(a => a.BusId == busId)
            .ToListAsync(ct);

        // Los asientos que ya tienen ventas o reservas no se pueden reemplazar.
        var idsAnteriores = anteriores.Select(a => a.Id).ToList();
        var conVentas = idsAnteriores.Count > 0
            && await _db.VentaAsientos.AnyAsync(v => idsAnteriores.Contains(v.AsientoBusId), ct);

        if (conVentas)
            throw new ConflictoException(
                "El bus ya tiene asientos con ventas o reservas; no se puede cambiar su plantilla.");
        _db.AsientosBus.RemoveRange(anteriores);

        var copias = plantillaAsientos.Select(a => new AsientosBu
        {
            BusId = busId,
            TipoAsientoId = a.TipoAsientoId,
            Numero = a.Numero,
            Piso = a.Piso,
            Fila = a.Fila,
            Columna = a.Columna,
            Activo = a.Activo
        });
        _db.AsientosBus.AddRange(copias);

        bus.PlantillaId = plantillaId;
        // Pisos y capacidad de la unidad siguen a la plantilla asignada.
        bus.Pisos = plantilla.Pisos;
        bus.Capacidad = (short)plantillaAsientos.Count(a => a.Activo);
        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<IReadOnlyList<AsientoBusDto>?> ListarAsientosDeBusAsync(long busId, CancellationToken ct = default)
    {
        var existe = await _db.Buses.AnyAsync(b => b.Id == busId, ct);
        if (!existe) return null;

        return await _db.AsientosBus.AsNoTracking()
            .Where(a => a.BusId == busId && a.Activo)
            .OrderBy(a => a.Piso).ThenBy(a => a.Fila).ThenBy(a => a.Columna)
            .Select(a => new AsientoBusDto
            {
                Id = a.Id,
                BusId = a.BusId,
                TipoAsientoId = a.TipoAsientoId,
                TipoAsiento = a.TipoAsiento.Nombre,
                RecargoPorcentaje = a.TipoAsiento.RecargoPorcentaje,
                Numero = a.Numero,
                Piso = a.Piso,
                Fila = a.Fila,
                Columna = a.Columna,
                Activo = a.Activo
            })
            .ToListAsync(ct);
    }

    private static TipoAsientoDto MapearTipo(TiposAsiento t) => new()
    {
        Id = t.Id,
        CooperativaId = t.CooperativaId,
        Nombre = t.Nombre,
        RecargoPorcentaje = t.RecargoPorcentaje,
        Activo = t.Activo
    };

    private static PlantillaBusDto MapearPlantilla(PlantillasBu p) => new()
    {
        Id = p.Id,
        CooperativaId = p.CooperativaId,
        Nombre = p.Nombre,
        Pisos = p.Pisos,
        TieneBanio = p.TieneBanio,
        Activa = p.Activa
    };
}
