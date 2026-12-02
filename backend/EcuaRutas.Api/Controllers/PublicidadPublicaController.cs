using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/publicidad")]
public class PublicidadPublicaController : ControllerBase
{
    private readonly PublicidadService _service;

    public PublicidadPublicaController(PublicidadService service)
    {
        _service = service;
    }

    // GET api/publicidad/destacadas (público): frecuencias promocionadas con viaje próximo.
    [HttpGet("destacadas")]
    public async Task<IActionResult> Destacadas(CancellationToken ct)
        => Ok(await _service.ListarDestacadasAsync(6, ct));
}
