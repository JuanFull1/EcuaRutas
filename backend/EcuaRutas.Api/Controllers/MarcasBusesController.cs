using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.MarcasBuses;
using EcuaRutas.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/catalogos/marcas-buses")]
[Authorize(Roles = "ADMIN,COOPERATIVA")]
public sealed class MarcasBusesController(EcuaRutasDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? tipo,
        [FromQuery] bool incluirInactivas = false,
        CancellationToken ct = default)
    {
        if (tipo is not null && tipo is not ("CHASIS" or "CARROCERIA"))
            return BadRequest(new { mensaje = "Tipo de marca no valido." });

        var consulta = db.MarcasBusCatalogo.AsNoTracking().AsQueryable();
        if (tipo is not null) consulta = consulta.Where(m => m.Tipo == tipo);
        if (!User.IsInRole("ADMIN") || !incluirInactivas)
            consulta = consulta.Where(m => m.Activo);
        var marcas = await consulta.OrderBy(m => m.Tipo).ThenBy(m => m.Nombre)
            .Select(m => new { m.Id, m.Tipo, m.Nombre, m.Activo }).ToListAsync(ct);
        return Ok(marcas);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] MarcaBusRequest request, CancellationToken ct)
    {
        var nombre = request.Nombre.Trim();
        if (nombre.Length < 2)
            return BadRequest(new { mensaje = "El nombre debe tener al menos 2 caracteres." });
        if (await ExisteAsync(request.Tipo, nombre, null, ct))
            return Conflict(new { mensaje = "Esta marca ya existe para el tipo seleccionado." });

        var marca = new MarcaBusCatalogo { Tipo = request.Tipo, Nombre = nombre, Activo = true };
        db.MarcasBusCatalogo.Add(marca);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (EsDuplicado(ex))
        { return Conflict(new { mensaje = "Esta marca ya existe." }); }
        return CreatedAtAction(nameof(Listar), new { tipo = marca.Tipo },
            new { marca.Id, marca.Tipo, marca.Nombre, marca.Activo });
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Actualizar(long id, [FromBody] MarcaBusRequest request, CancellationToken ct)
    {
        var marca = await db.MarcasBusCatalogo.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (marca is null) return NotFound(new { mensaje = "Marca no encontrada." });

        var nombre = request.Nombre.Trim();
        if (nombre.Length < 2)
            return BadRequest(new { mensaje = "El nombre debe tener al menos 2 caracteres." });
        if (await ExisteAsync(request.Tipo, nombre, id, ct))
            return Conflict(new { mensaje = "Esta marca ya existe para el tipo seleccionado." });

        // Una marca usada conserva su nombre/tipo para mantener coherentes los buses existentes.
        if ((marca.Tipo != request.Tipo || !string.Equals(marca.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
            && await db.Buses.AnyAsync(b => marca.Tipo == "CHASIS"
                ? b.MarcaChasis != null && b.MarcaChasis.ToLower() == marca.Nombre.ToLower()
                : b.MarcaCarroceria != null && b.MarcaCarroceria.ToLower() == marca.Nombre.ToLower(), ct))
            return Conflict(new { mensaje = "La marca esta en uso. Puede desactivarla, pero no cambiar su identidad." });

        marca.Tipo = request.Tipo;
        marca.Nombre = nombre;
        marca.Activo = request.Activo;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (EsDuplicado(ex))
        { return Conflict(new { mensaje = "Esta marca ya existe." }); }
        return Ok(new { marca.Id, marca.Tipo, marca.Nombre, marca.Activo });
    }

    [Authorize(Roles = "ADMIN")]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Desactivar(long id, CancellationToken ct)
    {
        var marca = await db.MarcasBusCatalogo.FindAsync(new object[] { id }, ct);
        if (marca is null) return NotFound();
        marca.Activo = false;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private Task<bool> ExisteAsync(string tipo, string nombre, long? excluir, CancellationToken ct)
    {
        var clave = nombre.ToLowerInvariant();
        return db.MarcasBusCatalogo.AnyAsync(m => m.Tipo == tipo && m.Id != excluir && m.Nombre.ToLower() == clave, ct);
    }

    private static bool EsDuplicado(DbUpdateException ex)
        => ex.InnerException is PostgresException p && p.SqlState == PostgresErrorCodes.UniqueViolation;
}
