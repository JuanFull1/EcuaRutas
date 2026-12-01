using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.Pagos;
using EcuaRutas.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

public class PagosService
{
    private readonly EcuaRutasDbContext _context;

    private readonly ComprobantesStorageService
        _comprobantesStorage;

    private readonly BoletosService
        _boletosService;

    public PagosService(
        EcuaRutasDbContext context,
        ComprobantesStorageService comprobantesStorage,
        BoletosService boletosService)
    {
        _context = context;
        _comprobantesStorage =
            comprobantesStorage;
        _boletosService =
            boletosService;
    }

    public async Task<Pago>
        RegistrarPagoAsync(
            RegistrarPagoDto dto,
            long usuarioId)
    {
        if (dto.VentaId <= 0)
        {
            throw new ArgumentException(
                "El identificador de venta no es válido.");
        }

        var metodo =
            dto.Metodo?
                .Trim()
                .ToUpperInvariant();

        if (metodo != "TRANSFERENCIA" &&
            metodo != "DEPOSITO")
        {
            throw new ArgumentException(
                "El método debe ser TRANSFERENCIA o DEPOSITO.");
        }

        // Bloquear la venta para impedir dos registros simultaneos
        // del mismo pago. El monto corresponde a toda la venta,
        // independientemente de cuantos asientos tenga.
        await using var transaccion =
            await _context.Database.BeginTransactionAsync();

        var ventasBloqueadas = await _context.Ventas
            .FromSqlInterpolated(
                $"SELECT * FROM ventas WHERE id = {dto.VentaId} FOR UPDATE")
            .ToListAsync();

        var venta = ventasBloqueadas.FirstOrDefault();

        if (venta == null)
        {
            throw new KeyNotFoundException(
                "La venta no existe.");
        }

        await _context.Entry(venta)
            .Reference(v => v.Viaje)
            .LoadAsync();

        if (venta.UsuarioClienteId !=
            usuarioId)
        {
            throw new UnauthorizedAccessException(
                "No tienes autorización para pagar esta venta.");
        }

        if (venta.Estado != "RESERVADA" &&
            venta.Estado !=
            "PENDIENTE_PAGO")
        {
            throw new InvalidOperationException(
                "La venta no permite registrar un pago.");
        }

        if (venta.ExpiraEn.HasValue &&
            venta.ExpiraEn.Value <=
            DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "La reserva ha expirado.");
        }

        if (venta.Viaje.SalidaProgramada <= DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "No se puede registrar un pago despues de la salida del viaje.");
        }

        if (venta.Total <= 0)
        {
            throw new InvalidOperationException(
                "El monto de la venta no es válido.");
        }

        var existePagoActivo =
            await _context.Pagos
                .AnyAsync(
                    p =>
                        p.VentaId ==
                        venta.Id &&
                        (
                            p.Estado ==
                            "PENDIENTE" ||
                            p.Estado ==
                            "EN_REVISION" ||
                            p.Estado ==
                            "APROBADO"
                        ));

        if (existePagoActivo)
        {
            throw new InvalidOperationException(
                "La venta ya tiene un pago activo.");
        }

        var ahora =
            DateTime.UtcNow;

        var pago =
            new Pago
            {
                VentaId =
                    venta.Id,

                Metodo =
                    metodo,

                Monto =
                    venta.Total,

                Estado =
                    "PENDIENTE",

                CreadoEn =
                    ahora
            };

        _context.Pagos.Add(
            pago);

        await AgregarNotificacionClienteAsync(
            venta,
            "PAGO_REGISTRADO",
            $"Registraste un pago por {metodo.ToLowerInvariant()} para la reserva {venta.Codigo}. Adjunta el comprobante para enviarlo a revisión."
        );

        await _context
            .SaveChangesAsync();

        await transaccion.CommitAsync();
        return pago;
    }

    public async Task<
        List<PagoRespuestaDto>>
        ObtenerPagosPorVentaAsync(
            long ventaId,
            long usuarioId)
    {
        if (ventaId <= 0)
        {
            throw new ArgumentException(
                "El ID de la venta no es válido.");
        }

        var venta =
            await _context.Ventas
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    v =>
                        v.Id ==
                        ventaId);

        if (venta == null)
        {
            throw new KeyNotFoundException(
                "La venta no existe.");
        }

        if (venta.UsuarioClienteId !=
            usuarioId)
        {
            throw new UnauthorizedAccessException(
                "No tienes permiso para consultar esta venta.");
        }

        return await _context.Pagos
            .AsNoTracking()
            .Where(
                p =>
                    p.VentaId ==
                    ventaId)
            .OrderByDescending(p => p.CreadoEn)
            .ThenByDescending(p => p.Id)
            .Select(
                p =>
                    new PagoRespuestaDto
                    {
                        Id =
                            p.Id,

                        VentaId =
                            p.VentaId,

                        Metodo =
                            p.Metodo,

                        Monto =
                            p.Monto,

                        Estado =
                            p.Estado,

                        ComprobanteDisponible =
                            p.ComprobanteUrl !=
                            null,

                        Observacion =
                            p.Observacion,

                        CreadoEn =
                            p.CreadoEn,

                        ValidadoEn =
                            p.ValidadoEn
                    })
            .ToListAsync();
    }

    public async Task<PagoRespuestaDto>
        SubirComprobanteAsync(
            long pagoId,
            long usuarioId,
            IFormFile archivo)
    {
        if (pagoId <= 0)
        {
            throw new ArgumentException(
                "El identificador del pago no es válido.");
        }

        await using var transaccion =
            await _context.Database
                .BeginTransactionAsync();

        var pagosEncontrados =
            await _context.Pagos
                .FromSqlInterpolated(
                    $"SELECT * FROM pagos WHERE id = {pagoId} FOR UPDATE")
                .ToListAsync();

        var pago =
            pagosEncontrados
                .FirstOrDefault();

        if (pago == null)
        {
            throw new KeyNotFoundException(
                "El pago no existe.");
        }

        await _context.Entry(
                pago)
            .Reference(
                p =>
                    p.Venta)
            .LoadAsync();

        var venta =
            pago.Venta;

        if (venta.UsuarioClienteId !=
            usuarioId)
        {
            throw new KeyNotFoundException(
                "El pago no existe.");
        }

        if (pago.Estado !=
            "PENDIENTE" ||
            !string.IsNullOrWhiteSpace(
                pago.ComprobanteUrl))
        {
            throw new ConflictoException(
                "Este pago no permite adjuntar un comprobante.");
        }

        if (venta.Estado != "RESERVADA" &&
            venta.Estado != "PENDIENTE_PAGO")
        {
            throw new ConflictoException(
                "La venta ya no permite enviar comprobantes.");
        }

        await _context.Entry(venta)
            .Reference(v => v.Viaje)
            .LoadAsync();

        if (venta.Viaje.SalidaProgramada <= DateTime.UtcNow)
        {
            throw new ConflictoException(
                "El viaje ya salio; no se puede enviar el comprobante.");
        }

        if (venta.ExpiraEn.HasValue &&
            venta.ExpiraEn.Value <=
            DateTime.UtcNow)
        {
            throw new ConflictoException(
                "La reserva ya expiró y no permite enviar el comprobante.");
        }

        string? nombreArchivo =
            null;

        try
        {
            nombreArchivo =
                await _comprobantesStorage
                    .GuardarAsync(
                        archivo);

            var ahora =
                DateTime.UtcNow;

            pago.ComprobanteUrl =
                nombreArchivo;

            pago.Estado =
                "EN_REVISION";

            /*
             * Una vez enviado el comprobante,
             * el asiento permanece retenido
             * mientras el oficinista lo revisa.
             */
            // La compra sigue reservada hasta la decision del oficinista.
            // ExpiraEn = null mantiene los asientos retenidos durante la revision.
            venta.Estado =
                "RESERVADA";

            venta.ExpiraEn =
                null;

            venta.ActualizadoEn =
                ahora;

            await AgregarNotificacionClienteAsync(
                venta,
                "COMPROBANTE_RECIBIDO",
                $"El comprobante de tu reserva {venta.Codigo} fue recibido y está pendiente de revisión."
            );

            await _context
                .SaveChangesAsync();

            await transaccion
                .CommitAsync();

            return MapearPago(
                pago);
        }
        catch
        {
            await transaccion
                .RollbackAsync();

            if (nombreArchivo != null)
            {
                try
                {
                    _comprobantesStorage
                        .Eliminar(
                            nombreArchivo);
                }
                catch (IOException)
                {
                    // Se conserva el error original.
                }
                catch (
                    UnauthorizedAccessException)
                {
                    // Se conserva el error original.
                }
            }

            throw;
        }
    }

    public async Task<
        List<PagoRevisionDto>>
        ListarParaOficinaAsync(
            long cooperativaId,
            string? estado)
    {
        if (cooperativaId <= 0)
        {
            throw new ArgumentException(
                "La cooperativa del oficinista no es válida.");
        }

        var consulta =
            _context.Pagos
                .AsNoTracking()
                .Where(
                    p =>
                        p.Venta
                            .Viaje
                            .Frecuencia
                            .CooperativaId ==
                        cooperativaId &&
                        (
                            p.Metodo ==
                            "TRANSFERENCIA" ||
                            p.Metodo ==
                            "DEPOSITO"
                        ));

        if (!string.IsNullOrWhiteSpace(
                estado))
        {
            var estadoNormalizado =
                estado.Trim()
                    .ToUpperInvariant();

            var estadosPermitidos =
                new[]
                {
                    "PENDIENTE",
                    "EN_REVISION",
                    "APROBADO",
                    "RECHAZADO",
                    "DEVUELTO"
                };

            if (!estadosPermitidos
                .Contains(
                    estadoNormalizado))
            {
                throw new ArgumentException(
                    "El estado de pago indicado no es válido.");
            }

            consulta =
                consulta.Where(
                    p =>
                        p.Estado ==
                        estadoNormalizado);
        }

        return await consulta
            .OrderByDescending(
                p =>
                    p.CreadoEn)
            .Select(
                p =>
                    new PagoRevisionDto
                    {
                        PagoId =
                            p.Id,

                        VentaId =
                            p.VentaId,

                        CodigoVenta =
                            p.Venta.Codigo,

                        Metodo =
                            p.Metodo,

                        Monto =
                            p.Monto,

                        Estado =
                            p.Estado,

                        ComprobanteDisponible =
                            p.ComprobanteUrl !=
                            null,

                        Observacion =
                            p.Observacion,

                        CreadoEn =
                            p.CreadoEn,

                        ValidadoEn =
                            p.ValidadoEn,

                        ViajeId =
                            p.Venta.ViajeId,

                        RutaNombre =
                            p.Venta
                                .Viaje
                                .Frecuencia
                                .Ruta
                                .Nombre,

                        SalidaProgramada =
                            p.Venta
                                .Viaje
                                .SalidaProgramada,

                        Origen =
                            p.Venta
                                .VentaAsientos
                                .OrderBy(
                                    va =>
                                        va.Id)
                                .Select(
                                    va =>
                                        va
                                            .OrigenRutaParada
                                            .Lugar
                                            .Nombre)
                                .FirstOrDefault()
                            ?? string.Empty,

                        Destino =
                            p.Venta
                                .VentaAsientos
                                .OrderBy(
                                    va =>
                                        va.Id)
                                .Select(
                                    va =>
                                        va
                                            .DestinoRutaParada
                                            .Lugar
                                            .Nombre)
                                .FirstOrDefault()
                            ?? string.Empty,

                        Asientos =
                            p.Venta
                                .VentaAsientos
                                .OrderBy(
                                    va =>
                                        va.Id)
                                .Select(
                                    va =>
                                        new PagoRevisionAsientoDto
                                        {
                                            Documento =
                                                va.Pasajero
                                                    .Documento,

                                            Pasajero =
                                                va.Pasajero
                                                    .Nombres +
                                                " " +
                                                va.Pasajero
                                                    .Apellidos,

                                            NumeroAsiento =
                                                va.AsientoBus
                                                    .Numero,

                                            PrecioFinal =
                                                va.PrecioFinal
                                        })
                                .ToList()
                    })
            .ToListAsync();
    }

    // Consulta acotada a una venta y a la cooperativa del oficinista.
    // Evita traer todos los comprobantes al abrir una venta antigua.
    public async Task<List<PagoRespuestaDto>> ObtenerPagosVentaOficinaAsync(
        long ventaId,
        long cooperativaId)
    {
        if (ventaId <= 0 || cooperativaId <= 0)
            throw new ArgumentException("La venta o cooperativa no es valida.");

        var ventaAutorizada = await _context.Ventas
            .AsNoTracking()
            .AnyAsync(v => v.Id == ventaId &&
                v.Viaje.Frecuencia.CooperativaId == cooperativaId);

        if (!ventaAutorizada)
            throw new KeyNotFoundException("La venta no existe o no pertenece a tu cooperativa.");

        return await _context.Pagos
            .AsNoTracking()
            .Where(p => p.VentaId == ventaId)
            .OrderByDescending(p => p.CreadoEn)
            .ThenByDescending(p => p.Id)
            .Select(p => new PagoRespuestaDto
            {
                Id = p.Id,
                VentaId = p.VentaId,
                Metodo = p.Metodo,
                Monto = p.Monto,
                Estado = p.Estado,
                ComprobanteDisponible = p.ComprobanteUrl != null,
                Observacion = p.Observacion,
                CreadoEn = p.CreadoEn,
                ValidadoEn = p.ValidadoEn
            })
            .ToListAsync();
    }

    // Solo el propietario de la venta puede leer el archivo que envio.
    public async Task<string> ObtenerNombreComprobanteClienteAsync(
        long pagoId,
        long usuarioId)
    {
        if (pagoId <= 0 || usuarioId <= 0)
            throw new ArgumentException("Identificadores no validos.");

        var archivo = await _context.Pagos
            .AsNoTracking()
            .Where(p => p.Id == pagoId && p.Venta.UsuarioClienteId == usuarioId)
            .Select(p => p.ComprobanteUrl)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(archivo))
            throw new KeyNotFoundException("El comprobante no existe o no pertenece a tu cuenta.");

        return archivo;
    }

    public async Task<string>
        ObtenerNombreComprobanteOficinaAsync(
            long pagoId,
            long cooperativaId)
    {
        if (pagoId <= 0)
        {
            throw new ArgumentException(
                "El identificador del pago no es válido.");
        }

        var pago =
            await _context.Pagos
                .AsNoTracking()
                .Where(
                    p =>
                        p.Id ==
                        pagoId &&
                        p.Venta
                            .Viaje
                            .Frecuencia
                            .CooperativaId ==
                        cooperativaId)
                .Select(
                    p =>
                        new
                        {
                            p.ComprobanteUrl
                        })
                .FirstOrDefaultAsync();

        if (pago == null)
        {
            throw new KeyNotFoundException(
                "El pago no existe o no pertenece a tu cooperativa.");
        }

        if (string.IsNullOrWhiteSpace(
                pago.ComprobanteUrl))
        {
            throw new InvalidOperationException(
                "Este pago todavía no tiene un comprobante adjunto.");
        }

        return pago.ComprobanteUrl;
    }

    public async Task<PagoRespuestaDto>
        AprobarPagoAsync(
            long pagoId,
            long usuarioValidadorId,
            long cooperativaId,
            RevisionPagoRequest request)
    {
        if (pagoId <= 0)
        {
            throw new ArgumentException(
                "El identificador del pago no es válido.");
        }

        await using var transaccion =
            await _context.Database
                .BeginTransactionAsync();

        try
        {
            var pago =
                await ObtenerPagoBloqueadoAsync(
                    pagoId);

            var venta =
                pago.Venta;

            await CargarContextoVentaAsync(
                venta,
                cargarAsientos:
                    true);

            ValidarCooperativa(
                venta,
                cooperativaId);

            if (pago.Estado !=
                "EN_REVISION")
            {
                throw new ConflictoException(
                    "Solo se pueden aprobar pagos que estén EN_REVISION.");
            }

            if (string.IsNullOrWhiteSpace(
                pago.ComprobanteUrl))
            {
                throw new ConflictoException(
                    "El pago no tiene un comprobante para revisar.");
            }

            if (venta.Estado !=
                "PENDIENTE_PAGO" &&
                venta.Estado !=
                "RESERVADA")
            {
                throw new ConflictoException(
                    $"La venta no puede aprobarse porque su estado actual es {venta.Estado}.");
            }

            if (pago.Monto !=
                venta.Total)
            {
                throw new ConflictoException(
                    "El monto registrado no coincide con el total actual de la venta.");
            }

            if (venta.VentaAsientos.Count == 0)
                throw new ConflictoException("La venta no tiene asientos asociados.");

            if (venta.VentaAsientos.Any(va => va.Boleto != null))
                throw new ConflictoException("La venta ya tiene boletos emitidos.");

            var ahora =
                DateTime.UtcNow;

            pago.Estado =
                "APROBADO";

            pago.UsuarioValidadorId =
                usuarioValidadorId;

            pago.ValidadoEn =
                ahora;

            pago.Observacion =
                string.IsNullOrWhiteSpace(
                    request.Observacion)
                    ? "Comprobante aprobado por el oficinista."
                    : request.Observacion.Trim();

            venta.Estado =
                "PAGADA";

            venta.ExpiraEn =
                null;

            venta.ActualizadoEn =
                ahora;

            foreach (
                var asiento in
                venta.VentaAsientos)
            {
                if (asiento.EstadoAsiento ==
                    "RETENIDO")
                {
                    asiento.EstadoAsiento =
                        "CONFIRMADO";
                }
            }

            await _boletosService
                .EmitirParaVentaAsync(
                    venta,
                    ahora);

            await AgregarNotificacionClienteAsync(
                venta,
                "PAGO_APROBADO",
                $"Tu pago de la reserva {venta.Codigo} fue aprobado. Tus boletos ya están disponibles."
            );

            await _context
                .SaveChangesAsync();

            await transaccion
                .CommitAsync();

            return MapearPago(
                pago);
        }
        catch
        {
            await transaccion
                .RollbackAsync();

            throw;
        }
    }

    public async Task<PagoRespuestaDto>
        RechazarPagoAsync(
            long pagoId,
            long usuarioValidadorId,
            long cooperativaId,
            RevisionPagoRequest request)
    {
        if (pagoId <= 0)
        {
            throw new ArgumentException(
                "El identificador del pago no es válido.");
        }

        if (string.IsNullOrWhiteSpace(
            request.Observacion))
        {
            throw new ArgumentException(
                "Debes indicar el motivo por el que se rechaza el comprobante.");
        }

        var motivo =
            request.Observacion
                .Trim();

        await using var transaccion =
            await _context.Database
                .BeginTransactionAsync();

        try
        {
            var pago =
                await ObtenerPagoBloqueadoAsync(
                    pagoId);

            var venta =
                pago.Venta;

            await CargarContextoVentaAsync(
                venta,
                cargarAsientos:
                    true);

            ValidarCooperativa(
                venta,
                cooperativaId);

            if (pago.Estado !=
                "EN_REVISION")
            {
                throw new ConflictoException(
                    "Solo se pueden rechazar pagos que estén EN_REVISION.");
            }

            if (venta.Estado != "PENDIENTE_PAGO" &&
                venta.Estado != "RESERVADA")
                throw new ConflictoException("La venta ya no permite rechazar este pago.");

            var ahora =
                DateTime.UtcNow;

            pago.Estado =
                "RECHAZADO";

            pago.UsuarioValidadorId =
                usuarioValidadorId;

            pago.ValidadoEn =
                ahora;

            pago.Observacion =
                motivo;

            /*
             * Al rechazarse el pago se devuelve
             * temporalmente la venta al estado
             * RESERVADA para permitir un nuevo
             * intento.
             */
            if (venta.Viaje.SalidaProgramada <=
                ahora)
            {
                venta.Estado =
                    "EXPIRADA";

                venta.ExpiraEn =
                    ahora;

                foreach (
                    var asiento in
                    venta.VentaAsientos)
                {
                    if (asiento.EstadoAsiento ==
                        "RETENIDO")
                    {
                        asiento.EstadoAsiento =
                            "EXPIRADO";
                    }
                }
            }
            else
            {
                var nuevoVencimiento =
                    ahora.AddMinutes(
                        10);

                if (nuevoVencimiento >
                    venta.Viaje
                        .SalidaProgramada)
                {
                    nuevoVencimiento =
                        venta.Viaje
                            .SalidaProgramada;
                }

                venta.Estado =
                    "RESERVADA";

                venta.ExpiraEn =
                    nuevoVencimiento;
            }

            venta.ActualizadoEn =
                ahora;

            await AgregarNotificacionClienteAsync(
                venta,
                "PAGO_RECHAZADO",
                $"El comprobante de la reserva {venta.Codigo} fue rechazado. Motivo: {motivo}"
            );

            await _context
                .SaveChangesAsync();

            await transaccion
                .CommitAsync();

            return MapearPago(
                pago);
        }
        catch
        {
            await transaccion
                .RollbackAsync();

            throw;
        }
    }

    // La devolucion conserva el intento original, la foto y la observacion.
    // El cliente puede enviar otra version como un NUEVO intento de pago
    // vinculado a la MISMA venta, sin volver a reservar asientos.
    public async Task<PagoRespuestaDto> DevolverPagoAsync(
        long pagoId,
        long usuarioValidadorId,
        long cooperativaId,
        RevisionPagoRequest request)
    {
        if (pagoId <= 0)
            throw new ArgumentException("El identificador del pago no es valido.");

        var motivo = request?.Observacion?.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
            throw new ArgumentException("Indica que debe corregir el cliente.");
        if (motivo.Length > 500)
            throw new ArgumentException("La observacion no puede superar 500 caracteres.");

        await using var transaccion = await _context.Database.BeginTransactionAsync();
        try
        {
            var pago = await ObtenerPagoBloqueadoAsync(pagoId);
            var venta = pago.Venta;
            await CargarContextoVentaAsync(venta, cargarAsientos: false);
            ValidarCooperativa(venta, cooperativaId);

            if (pago.Estado != "EN_REVISION")
                throw new ConflictoException("Solo se pueden devolver pagos EN_REVISION.");
            if (venta.Estado != "PENDIENTE_PAGO" && venta.Estado != "RESERVADA")
                throw new ConflictoException("La venta ya no permite corregir el pago.");
            if (string.IsNullOrWhiteSpace(pago.ComprobanteUrl))
                throw new ConflictoException("El pago no tiene comprobante para devolver.");
            if (venta.Viaje.SalidaProgramada <= DateTime.UtcNow)
                throw new ConflictoException("El viaje ya salio; no es posible devolver para correccion.");

            var ahora = DateTime.UtcNow;
            pago.Estado = "DEVUELTO";
            pago.UsuarioValidadorId = usuarioValidadorId;
            pago.ValidadoEn = ahora;
            pago.Observacion = motivo;

            // La devolucion conserva la misma venta y los asientos retenidos.
            // El intento DEVUELTO impide cobrar en efectivo desde el panel.
            venta.Estado = "RESERVADA";
            venta.ExpiraEn = null;
            venta.ActualizadoEn = ahora;

            await AgregarNotificacionClienteAsync(
                venta,
                "PAGO_DEVUELTO",
                $"Corrige el comprobante de tu reserva {venta.Codigo}. Observacion: {motivo}");

            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();
            return MapearPago(pago);
        }
        catch
        {
            await transaccion.RollbackAsync();
            throw;
        }
    }

    private async Task<Pago>
        ObtenerPagoBloqueadoAsync(
            long pagoId)
    {
        var pagos =
            await _context.Pagos
                .FromSqlInterpolated(
                    $"SELECT * FROM pagos WHERE id = {pagoId} FOR UPDATE")
                .ToListAsync();

        var pago =
            pagos.FirstOrDefault();

        if (pago == null)
        {
            throw new KeyNotFoundException(
                "El pago no existe.");
        }

        // Bloqueo en orden estable: primero el pago y luego su venta.
        // Leer la venta DESPUES del bloqueo evita aprobar contra estados
        // antiguos cuando dos comprobantes se procesan simultaneamente.
        var ventasBloqueadas = await _context.Ventas
            .FromSqlInterpolated(
                $"SELECT * FROM ventas WHERE id = {pago.VentaId} FOR UPDATE")
            .ToListAsync();

        if (ventasBloqueadas.Count == 0)
            throw new KeyNotFoundException("La venta del pago ya no existe.");

        await _context.Entry(pago)
            .Reference(p => p.Venta)
            .LoadAsync();

        return pago;
    }

    private async Task
        CargarContextoVentaAsync(
            Venta venta,
            bool cargarAsientos)
    {
        await _context.Entry(
                venta)
            .Reference(
                v =>
                    v.Viaje)
            .LoadAsync();

        await _context.Entry(
                venta.Viaje)
            .Reference(
                v =>
                    v.Frecuencia)
            .LoadAsync();

        if (cargarAsientos)
        {
            await _context.Entry(
                    venta)
                .Collection(
                    v =>
                        v.VentaAsientos)
                .Query()
                .Include(
                    va =>
                        va.AsientoBus)
                .Include(
                    va =>
                        va.Boleto)
                .LoadAsync();
        }
    }

    private static void
        ValidarCooperativa(
            Venta venta,
            long cooperativaId)
    {
        if (cooperativaId <= 0)
        {
            throw new UnauthorizedAccessException(
                "El oficinista no tiene una cooperativa válida.");
        }

        if (venta.Viaje
                .Frecuencia
                .CooperativaId !=
            cooperativaId)
        {
            throw new UnauthorizedAccessException(
                "No puedes gestionar pagos de otra cooperativa.");
        }
    }

    private async Task
        AgregarNotificacionClienteAsync(
            Venta venta,
            string tipo,
            string asunto)
    {
        if (!venta.UsuarioClienteId
            .HasValue)
        {
            return;
        }

        var correoCliente =
            await _context.Usuarios
                .AsNoTracking()
                .Where(
                    u =>
                        u.Id ==
                        venta.UsuarioClienteId
                            .Value)
                .Select(
                    u =>
                        u.Correo)
                .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(
                correoCliente) ||
            correoCliente.Length > 150)
        {
            return;
        }

        _context.Notificaciones.Add(
            new Notificacione
            {
                UsuarioId =
                    venta.UsuarioClienteId
                        .Value,

                VentaId =
                    venta.Id,

                CorreoDestino =
                    correoCliente,

                Tipo =
                    tipo,

                Asunto =
                    asunto,

                Estado =
                    "PENDIENTE",

                CreadoEn =
                    DateTime.UtcNow,

                EnviadoEn =
                    null
            });
    }

    private static PagoRespuestaDto
        MapearPago(
            Pago pago)
    {
        return new PagoRespuestaDto
        {
            Id =
                pago.Id,

            VentaId =
                pago.VentaId,

            Metodo =
                pago.Metodo,

            Monto =
                pago.Monto,

            Estado =
                pago.Estado,

            ComprobanteDisponible =
                !string.IsNullOrWhiteSpace(
                    pago.ComprobanteUrl),

            Observacion =
                pago.Observacion,

            CreadoEn =
                pago.CreadoEn,

            ValidadoEn =
                pago.ValidadoEn
        };
    }
}
