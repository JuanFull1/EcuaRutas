using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace EcuaRutas.Api.Services;

public class ComprobantesStorageService
{
    private const long TamanoMaximo =
        5 * 1024 * 1024;

    private static readonly Dictionary<string, string>
        TiposPermitidos =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".png"] = "image/png",
                [".pdf"] = "application/pdf"
            };

    private readonly string _directorio;

    public ComprobantesStorageService(
        IHostEnvironment environment)
    {
        _directorio = Path.Combine(
            environment.ContentRootPath,
            "Storage",
            "Comprobantes"
        );
    }

    public async Task<string> GuardarAsync(
        IFormFile archivo)
    {
        if (archivo == null ||
            archivo.Length == 0)
        {
            throw new ArgumentException(
                "Debes seleccionar un comprobante.");
        }

        if (archivo.Length > TamanoMaximo)
        {
            throw new ArgumentException(
                "El comprobante no puede superar los 5 MB.");
        }

        var extension =
            Path.GetExtension(
                    archivo.FileName)
                .ToLowerInvariant();

        if (!TiposPermitidos.TryGetValue(
                extension,
                out var tipoEsperado) ||
            !string.Equals(
                archivo.ContentType,
                tipoEsperado,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Solo se permiten archivos JPG, JPEG, PNG o PDF.");
        }

        await using var entrada =
            archivo.OpenReadStream();

        var firma = new byte[8];

        var leidos = 0;

        while (leidos < firma.Length)
        {
            var cantidad =
                await entrada.ReadAsync(
                    firma.AsMemory(
                        leidos,
                        firma.Length - leidos));

            if (cantidad == 0)
            {
                break;
            }

            leidos += cantidad;
        }

        var firmaValida =
            extension switch
            {
                ".jpg" or ".jpeg" =>
                    leidos >= 3 &&
                    firma[0] == 0xFF &&
                    firma[1] == 0xD8 &&
                    firma[2] == 0xFF,

                ".png" =>
                    leidos >= 8 &&
                    firma.Take(8)
                        .SequenceEqual(
                            new byte[]
                            {
                                137,
                                80,
                                78,
                                71,
                                13,
                                10,
                                26,
                                10
                            }),

                ".pdf" =>
                    leidos >= 5 &&
                    firma.Take(5)
                        .SequenceEqual(
                            new byte[]
                            {
                                37,
                                80,
                                68,
                                70,
                                45
                            }),

                _ => false
            };

        if (!firmaValida)
        {
            throw new ArgumentException(
                "El contenido del archivo no corresponde a su formato.");
        }

        Directory.CreateDirectory(
            _directorio);

        var nombreArchivo =
            $"{Guid.NewGuid():N}{extension}";

        var rutaCompleta =
            Path.Combine(
                _directorio,
                nombreArchivo);

        entrada.Position = 0;

        try
        {
            await using (
                var salida = new FileStream(
                    rutaCompleta,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true))
            {
                await entrada.CopyToAsync(
                    salida);

                await salida.FlushAsync();
            }

            return nombreArchivo;
        }
        catch
        {
            try
            {
                if (File.Exists(
                    rutaCompleta))
                {
                    File.Delete(
                        rutaCompleta);
                }
            }
            catch (IOException)
            {
                // Se conserva el error original.
            }
            catch (UnauthorizedAccessException)
            {
                // Se conserva el error original.
            }

            throw;
        }
    }

    public Stream AbrirLectura(
        string nombreArchivo)
    {
        ValidarNombreArchivo(
            nombreArchivo);

        var rutaCompleta =
            Path.Combine(
                _directorio,
                nombreArchivo);

        if (!File.Exists(
            rutaCompleta))
        {
            throw new FileNotFoundException(
                "El archivo del comprobante no existe.");
        }

        return new FileStream(
            rutaCompleta,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);
    }

    public string ObtenerTipoContenido(
        string nombreArchivo)
    {
        ValidarNombreArchivo(
            nombreArchivo);

        var extension =
            Path.GetExtension(
                    nombreArchivo)
                .ToLowerInvariant();

        if (!TiposPermitidos.TryGetValue(
                extension,
                out var tipoContenido))
        {
            throw new InvalidOperationException(
                "El formato del comprobante almacenado no es válido.");
        }

        return tipoContenido;
    }

    public void Eliminar(
        string nombreArchivo)
    {
        if (string.IsNullOrWhiteSpace(
            nombreArchivo))
        {
            return;
        }

        ValidarNombreArchivo(
            nombreArchivo);

        var rutaCompleta =
            Path.Combine(
                _directorio,
                nombreArchivo);

        if (File.Exists(
            rutaCompleta))
        {
            File.Delete(
                rutaCompleta);
        }
    }

    private static void ValidarNombreArchivo(
        string nombreArchivo)
    {
        if (string.IsNullOrWhiteSpace(
                nombreArchivo) ||
            Path.GetFileName(
                nombreArchivo) !=
            nombreArchivo)
        {
            throw new ArgumentException(
                "El nombre del archivo no es válido.");
        }
    }
}