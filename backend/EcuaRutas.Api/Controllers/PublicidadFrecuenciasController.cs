using EcuaRutas.Api.DTOs.Frecuencias;
using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/frecuencias")]
[Authorize(Roles = "COOPERATIVA")]
public class PublicidadFrecuenciasController : ControllerBase
{
    private readonly PublicidadService _service;

    public PublicidadFrecuenciasController(PublicidadService service)
    {
        _service = service;
    }

    // GET api/frecuencias/publicidad: cupos y frecuencias destacadas de mi cooperativa.
    [HttpGet("publicidad")]
    public async Task<IActionResult> ObtenerResumen(CancellationToken ct)
    {
        try
        {
            var cooperativaId = ObtenerCooperativaId();
            return Ok(await _service.ObtenerResumenAsync(cooperativaId, ct));
        }
        catch (ReglaNegocioException ex)
        {
            return StatusCode(ex.StatusCode, new { mensaje = ex.Message });
        }
        catch (RecursoNoEncontradoException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
    }

    // PUT api/frecuencias/{id}/destacada con { "destacada": true|false }.
    [HttpPut("{id:long}/destacada")]
    public async Task<IActionResult> CambiarDestacada(
        long id,
        [FromBody] CambiarDestacadaRequest request,
        CancellationToken ct)
    {
        if (id <= 0)
            return BadRequest(new { mensaje = "El identificador debe ser positivo." });

        try
        {
            var cooperativaId = ObtenerCooperativaId();

            return Ok(await _service.CambiarDestacadaAsync(
                cooperativaId,
                id,
                request.Destacada,
                ct));
        }
        catch (ReglaNegocioException ex)
        {
            return StatusCode(ex.StatusCode, new { mensaje = ex.Message });
        }
        catch (RecursoNoEncontradoException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
    }

    private long ObtenerCooperativaId()
    {
        return User.ObtenerCooperativaContexto()
            ?? throw new ReglaNegocioException(
                403,
                "El usuario no tiene una cooperativa asociada.");
    }
}
