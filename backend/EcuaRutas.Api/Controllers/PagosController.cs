using System.Security.Claims;
using EcuaRutas.Api.DTOs.Pagos;
using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/pagos")]
[Authorize]
public class PagosController : ControllerBase
{
    private readonly PagosService
        _pagosService;

    private readonly ComprobantesStorageService
        _comprobantesStorage;

    public PagosController(
        PagosService pagosService,
        ComprobantesStorageService comprobantesStorage)
    {
        _pagosService =
            pagosService;

        _comprobantesStorage =
            comprobantesStorage;
    }

    /*
     * =========================================================
     * CLIENTE
     * =========================================================
     */

    [Authorize(Roles = "CLIENTE")]
    [HttpPost]
    public async Task<IActionResult>
        RegistrarPago(
            [FromBody]
            RegistrarPagoDto dto)
    {
        if (!long.TryParse(
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier),
                out var usuarioId))
        {
            return Unauthorized(
                new
                {
                    mensaje =
                        "Usuario no válido."
                });
        }

        try
        {
            var pago =
                await _pagosService
                    .RegistrarPagoAsync(
                        dto,
                        usuarioId);

            return Ok(
                new
                {
                    mensaje =
                        "Pago registrado correctamente. Ahora adjunta el comprobante.",

                    pagoId =
                        pago.Id,

                    ventaId =
                        pago.VentaId,

                    metodo =
                        pago.Metodo,

                    monto =
                        pago.Monto,

                    estado =
                        pago.Estado
                });
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            InvalidOperationException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ConflictoException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "CLIENTE")]
    [HttpGet(
        "venta/{ventaId:long}")]
    public async Task<IActionResult>
        ObtenerPagosPorVenta(
            long ventaId)
    {
        if (!long.TryParse(
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier),
                out var usuarioId))
        {
            return Unauthorized(
                new
                {
                    mensaje =
                        "Usuario no válido."
                });
        }

        try
        {
            var pagos =
                await _pagosService
                    .ObtenerPagosPorVentaAsync(
                        ventaId,
                        usuarioId);

            return Ok(
                pagos);
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "CLIENTE")]
    [HttpPost(
        "{pagoId:long}/comprobante")]
    [Consumes(
        "multipart/form-data")]
    [RequestSizeLimit(
        6 * 1024 * 1024)]
    public async Task<IActionResult>
        SubirComprobante(
            long pagoId,
            [FromForm]
            IFormFile archivo)
    {
        if (!long.TryParse(
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier),
                out var usuarioId))
        {
            return Unauthorized(
                new
                {
                    mensaje =
                        "Usuario no válido."
                });
        }

        try
        {
            var pago =
                await _pagosService
                    .SubirComprobanteAsync(
                        pagoId,
                        usuarioId,
                        archivo);

            return Ok(
                new
                {
                    mensaje =
                        "Comprobante enviado para revisión.",

                    pago
                });
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            InvalidOperationException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ConflictoException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "CLIENTE")]
    [HttpGet("{pagoId:long}/comprobante")]
    public async Task<IActionResult> VerComprobanteCliente(
        long pagoId,
        [FromQuery] bool descargar = false)
    {
        if (!long.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            return Unauthorized(new { mensaje = "Usuario no valido." });

        try
        {
            // No se expone ninguna ruta fisica ni nombre interno del archivo.
            var nombre = await _pagosService
                .ObtenerNombreComprobanteClienteAsync(pagoId, usuarioId);
            var tipo = _comprobantesStorage.ObtenerTipoContenido(nombre);
            var archivo = _comprobantesStorage.AbrirLectura(nombre);
            Response.Headers["Cache-Control"] = "private, no-store";

            return descargar
                ? File(archivo, tipo, $"comprobante-pago-{pagoId}{Path.GetExtension(nombre)}")
                : File(archivo, tipo);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }


    /*
     * =========================================================
     * OFICINISTA
     * =========================================================
     */

    [Authorize(Roles = "OFICINISTA")]
    [HttpGet("oficina")]
    public async Task<IActionResult>
        ListarParaOficina(
            [FromQuery]
            string? estado)
    {
        try
        {
            var cooperativaId =
                ObtenerCooperativaOficinista();

            var pagos =
                await _pagosService
                    .ListarParaOficinaAsync(
                        cooperativaId,
                        estado);

            return Ok(
                pagos);
        }
        catch (
            ReglaNegocioException ex)
        {
            return StatusCode(
                ex.StatusCode,
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "OFICINISTA")]
    [HttpGet("oficina/venta/{ventaId:long}")]
    public async Task<IActionResult> ObtenerPagosVentaOficina(long ventaId)
    {
        try
        {
            var cooperativaId = ObtenerCooperativaOficinista();
            var pagos = await _pagosService
                .ObtenerPagosVentaOficinaAsync(ventaId, cooperativaId);
            return Ok(pagos);
        }
        catch (ReglaNegocioException ex)
        {
            return StatusCode(ex.StatusCode, new { mensaje = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }


    [Authorize(Roles = "OFICINISTA")]
    [HttpGet(
        "oficina/{pagoId:long}/comprobante")]
    public async Task<IActionResult>
        ObtenerComprobante(
            long pagoId,
            [FromQuery]
            bool descargar = false)
    {
        try
        {
            var cooperativaId =
                ObtenerCooperativaOficinista();

            var nombreArchivo =
                await _pagosService
                    .ObtenerNombreComprobanteOficinaAsync(
                        pagoId,
                        cooperativaId);

            var tipoContenido =
                _comprobantesStorage
                    .ObtenerTipoContenido(
                        nombreArchivo);

            var flujo =
                _comprobantesStorage
                    .AbrirLectura(
                        nombreArchivo);

            if (descargar)
            {
                var extension =
                    Path.GetExtension(
                        nombreArchivo);

                var nombreDescarga =
                    $"comprobante-pago-{pagoId}{extension}";

                return File(
                    flujo,
                    tipoContenido,
                    nombreDescarga);
            }

            return File(
                flujo,
                tipoContenido);
        }
        catch (
            ReglaNegocioException ex)
        {
            return StatusCode(
                ex.StatusCode,
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            FileNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            InvalidOperationException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "OFICINISTA")]
    [HttpPost(
        "oficina/{pagoId:long}/aprobar")]
    public async Task<IActionResult>
        AprobarPago(
            long pagoId,
            [FromBody]
            RevisionPagoRequest request)
    {
        try
        {
            var cooperativaId =
                ObtenerCooperativaOficinista();

            var usuarioId =
                User.ObtenerUsuarioId();

            var pago =
                await _pagosService
                    .AprobarPagoAsync(
                        pagoId,
                        usuarioId,
                        cooperativaId,
                        request);

            return Ok(
                new
                {
                    mensaje =
                        "Pago aprobado correctamente. Los boletos fueron emitidos.",

                    pago
                });
        }
        catch (
            ReglaNegocioException ex)
        {
            return StatusCode(
                ex.StatusCode,
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ConflictoException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "OFICINISTA")]
    [HttpPost(
        "oficina/{pagoId:long}/rechazar")]
    public async Task<IActionResult>
        RechazarPago(
            long pagoId,
            [FromBody]
            RevisionPagoRequest request)
    {
        try
        {
            var cooperativaId =
                ObtenerCooperativaOficinista();

            var usuarioId =
                User.ObtenerUsuarioId();

            var pago =
                await _pagosService
                    .RechazarPagoAsync(
                        pagoId,
                        usuarioId,
                        cooperativaId,
                        request);

            return Ok(
                new
                {
                    mensaje =
                        "Pago rechazado. El cliente podrá enviar un nuevo comprobante mientras la reserva continúe vigente.",

                    pago
                });
        }
        catch (
            ReglaNegocioException ex)
        {
            return StatusCode(
                ex.StatusCode,
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            KeyNotFoundException ex)
        {
            return NotFound(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (
            ArgumentException ex)
        {
            return BadRequest(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
        catch (
            ConflictoException ex)
        {
            return Conflict(
                new
                {
                    mensaje =
                        ex.Message
                });
        }
    }

    [Authorize(Roles = "OFICINISTA")]
    [HttpPost("oficina/{pagoId:long}/devolver")]
    public async Task<IActionResult> DevolverPago(
        long pagoId,
        [FromBody] RevisionPagoRequest request)
    {
        try
        {
            var pago = await _pagosService.DevolverPagoAsync(
                pagoId,
                User.ObtenerUsuarioId(),
                ObtenerCooperativaOficinista(),
                request);
            return Ok(new
            {
                mensaje = "Comprobante devuelto para correccion; el cliente puede reenviarlo.",
                pago
            });
        }
        catch (ReglaNegocioException ex)
        {
            return StatusCode(ex.StatusCode, new { mensaje = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
        catch (ConflictoException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
    }

    private long
        ObtenerCooperativaOficinista()
    {
        var cooperativaId =
            User.ObtenerCooperativaContexto();

        if (!cooperativaId.HasValue ||
            cooperativaId.Value <= 0)
        {
            throw new ReglaNegocioException(
                403,
                "El oficinista no tiene una cooperativa asociada.");
        }

        return cooperativaId.Value;
    }
}
