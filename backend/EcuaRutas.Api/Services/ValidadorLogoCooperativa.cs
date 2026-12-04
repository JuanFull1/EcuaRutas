using Microsoft.AspNetCore.Http;

namespace EcuaRutas.Api.Services;

public static class ValidadorLogoCooperativa
{
    public static async Task ValidarAsync(IFormFile archivo, string extension)
    {
        var cabecera = new byte[12];
        await using var flujo = archivo.OpenReadStream();
        var leidos = 0;

        while (leidos < cabecera.Length)
        {
            var recibidos = await flujo.ReadAsync(
                cabecera.AsMemory(leidos, cabecera.Length - leidos));
            if (recibidos == 0) break;
            leidos += recibidos;
        }

        if (leidos < cabecera.Length)
        {
            throw new InvalidOperationException("El logo no contiene una imagen vÃ¡lida.");
        }

        var png = cabecera[0] == 137 && cabecera[1] == 80 &&
                  cabecera[2] == 78 && cabecera[3] == 71 &&
                  cabecera[4] == 13 && cabecera[5] == 10 &&
                  cabecera[6] == 26 && cabecera[7] == 10;
        var jpg = cabecera[0] == 255 && cabecera[1] == 216 &&
                  cabecera[2] == 255;
        var webp = cabecera[0] == 82 && cabecera[1] == 73 &&
                   cabecera[2] == 70 && cabecera[3] == 70 &&
                   cabecera[8] == 87 && cabecera[9] == 69 &&
                   cabecera[10] == 66 && cabecera[11] == 80;

        var tipoCorrecto = extension.ToLowerInvariant() switch
        {
            ".png" => png && archivo.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase),
            ".jpg" or ".jpeg" => jpg && archivo.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase),
            ".webp" => webp && archivo.ContentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase),
            _ => false
        };

        if (!tipoCorrecto)
        {
            throw new InvalidOperationException(
                "El logo no coincide con un archivo PNG, JPG, JPEG o WEBP vÃ¡lido.");
        }
    }
}