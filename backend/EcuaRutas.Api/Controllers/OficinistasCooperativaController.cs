using EcuaRutas.Api.DTOs.Usuarios;
using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/cooperativas/oficinistas")]
[Authorize(Roles = "COOPERATIVA")]
public sealed class OficinistasCooperativaController : ControllerBase
{
    private readonly OficinistasCooperativaService _service;
    private readonly ILogger<OficinistasCooperativaController> _logger;

    public OficinistasCooperativaController(
        OficinistasCooperativaService service,
        ILogger<OficinistasCooperativaController> logger)
    {
        _service = service;
        _logger = logger;
    }

    private long CooperativaId() => User.ObtenerCooperativaContexto()
        ?? throw new ReglaNegocioException(403, "No tienes una cooperativa asociada.");

    [HttpGet]
    public Task<IActionResult> Listar(
        [FromQuery] string? busqueda, [FromQuery] bool? activo, CancellationToken ct) =>
        Ejecutar(async () => Ok(await _service.ListarAsync(CooperativaId(), busqueda, activo, ct)));

    [HttpGet("{id:long}")]
    public Task<IActionResult> Obtener(long id, CancellationToken ct) =>
        Ejecutar(async () =>
        {
            var usuario = await _service.ObtenerAsync(CooperativaId(), id, ct);
            return usuario is null ? NotFound(new { mensaje = "Oficinista no encontrado." }) : Ok(usuario);
        });

    [HttpPost]
    public Task<IActionResult> Crear(
        [FromBody] CrearOficinistaCooperativaRequest request, CancellationToken ct) =>
        Ejecutar(async () =>
        {
            var usuario = await _service.CrearAsync(CooperativaId(), request, ct);
            return CreatedAtAction(nameof(Obtener), new { id = usuario.Id }, usuario);
        });

    [HttpPut("{id:long}")]
    public Task<IActionResult> Actualizar(
        long id, [FromBody] ActualizarOficinistaCooperativaRequest request, CancellationToken ct) =>
        Ejecutar(async () =>
        {
            var usuario = await _service.ActualizarAsync(CooperativaId(), id, request, ct);
            return usuario is null ? NotFound(new { mensaje = "Oficinista no encontrado." }) : Ok(usuario);
        });

    [HttpPatch("{id:long}/estado")]
    public Task<IActionResult> CambiarEstado(
        long id, [FromBody] CambiarEstadoUsuarioRequest request, CancellationToken ct) =>
        Ejecutar(async () =>
        {
            var ok = await _service.CambiarEstadoAsync(CooperativaId(), id, request.Activo, ct);
            return ok ? Ok(new { mensaje = request.Activo ? "Oficinista activado." : "Oficinista desactivado.", activo = request.Activo })
                      : NotFound(new { mensaje = "Oficinista no encontrado." });
        });

    [HttpPatch("{id:long}/password")]
    public Task<IActionResult> RestablecerPassword(
        long id, [FromBody] CambiarPasswordOficinistaRequest request, CancellationToken ct) =>
        Ejecutar(async () =>
        {
            var ok = await _service.RestablecerPasswordAsync(CooperativaId(), id, request, ct);
            return ok ? Ok(new { mensaje = "Contraseña actualizada correctamente." })
                      : NotFound(new { mensaje = "Oficinista no encontrado." });
        });

    private async Task<IActionResult> Ejecutar(Func<Task<IActionResult>> accion)
    {
        try { return await accion(); }
        catch (ReglaNegocioException ex)
        {
            return StatusCode(ex.StatusCode, new { mensaje = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            return Conflict(new { mensaje = "Ya existe un usuario con ese correo o cédula." });
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "No se pudo guardar el oficinista.");
            return StatusCode(500, new { mensaje = "No se pudo guardar el oficinista." });
        }
    }
}
