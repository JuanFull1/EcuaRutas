using System.ComponentModel.DataAnnotations;
using EcuaRutas.Api.Data;
using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/buses")]
[Authorize(Roles = "COOPERATIVA")]
public sealed class FotosBusesController(EcuaRutasDbContext db, IWebHostEnvironment ambiente) : ControllerBase
{
    private const long LimiteBytes = 5L * 1024 * 1024;

    [HttpPost("{id:long}/foto")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6L * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6L * 1024 * 1024)]
    public async Task<IActionResult> Subir(long id, [FromForm, Required] IFormFile archivo, CancellationToken ct)
    {
        var bus = await db.Buses.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bus is null) return NotFound(new { mensaje = "El bus no existe." });

        long? cooperativa;
        try { cooperativa = User.ObtenerCooperativaContexto(); }
        catch (ReglaNegocioException ex) { return StatusCode(ex.StatusCode, new { mensaje = ex.Message }); }
        if (cooperativa is null || cooperativa.Value != bus.CooperativaId)
            return StatusCode(403, new { mensaje = "No puede modificar un bus de otra cooperativa." });

        if (archivo is null || archivo.Length == 0 || archivo.Length > LimiteBytes)
            return BadRequest(new { mensaje = "Seleccione una imagen de hasta 5 MB." });

        byte[] datos;
        await using (var memoria = new MemoryStream())
        {
            await archivo.CopyToAsync(memoria, ct);
            if (memoria.Length == 0 || memoria.Length > LimiteBytes)
                return BadRequest(new { mensaje = "La imagen excede el limite permitido." });
            datos = memoria.ToArray();
        }

        var extension = ExtensionSegura(datos);
        if (extension is null)
            return BadRequest(new { mensaje = "Archivo no valido. Use JPG, PNG o WebP." });

        var carpeta = Path.Combine(ambiente.ContentRootPath, "wwwroot", "uploads", "buses");
        Directory.CreateDirectory(carpeta);
        var nombre = Guid.NewGuid().ToString("N") + extension;
        var ruta = Path.Combine(carpeta, nombre);

        try
        {
            await using (var destino = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, useAsync: true))
                await destino.WriteAsync(datos.AsMemory(), ct);

            bus.FotoUrl = "/uploads/buses/" + nombre;
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            if (System.IO.File.Exists(ruta)) System.IO.File.Delete(ruta);
            throw;
        }

        // Se conservan archivos historicos: nunca se elimina una foto anterior.
        return Ok(new { fotoUrl = bus.FotoUrl });
    }

    private static string? ExtensionSegura(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return ".jpg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E
            && bytes[3] == 0x47 && bytes[4] == 0x0D && bytes[5] == 0x0A
            && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return ".png";
        if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46
            && bytes[3] == 0x46 && bytes[8] == 0x57 && bytes[9] == 0x45
            && bytes[10] == 0x42 && bytes[11] == 0x50)
            return ".webp";
        return null;
    }
}
