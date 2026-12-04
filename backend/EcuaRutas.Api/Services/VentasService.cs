using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.Ventas;
using EcuaRutas.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EcuaRutas.Api.Services;

public class VentasService
{
    private readonly EcuaRutasDbContext _context;
    private readonly BoletosService _boletosService;

    public VentasService(EcuaRutasDbContext context, BoletosService boletosService)
    {
        _context = context;
        _boletosService = boletosService;
    }

    public async Task<VentasPaginadasResponse> BuscarVentasAsync(
        string? busqueda,
        string? estado,
        DateTime? desde,
        DateTime? hasta,
        int pagina,
        int tamanoPagina,
        long cooperativaId)
    {
        if (cooperativaId <= 0)
            throw new InvalidOperationException("El oficinista no tiene cooperativa asignada.");

        await ExpirarReservasAsync();

        pagina = Math.Max(1, pagina);
        tamanoPagina = Math.Clamp(tamanoPagina, 1, 100);
        var consulta = _context.Ventas.AsNoTracking()
            .Where(v => v.Viaje.Frecuencia.CooperativaId == cooperativaId);

        if (!string.IsNullOrWhiteSpace(estado))
        {
            var estadoNormalizado = estado.Trim().ToUpperInvariant();
            consulta = consulta.Where(v => v.Estado == estadoNormalizado);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim().ToUpper();
            consulta = consulta.Where(v =>
                v.Codigo.ToUpper().Contains(termino) ||
                v.VentaAsientos.Any(va =>
                    va.Pasajero.Documento.ToUpper().Contains(termino) ||
                    (va.Boleto != null && va.Boleto.CodigoBoleto.ToUpper().Contains(termino))));
        }

        if (desde.HasValue)
        {
            // Fechas del calendario de Ecuador continental (UTC-05:00).
            var inicio = DateTime.SpecifyKind(desde.Value.Date, DateTimeKind.Utc)
                .AddHours(5);
            consulta = consulta.Where(v => v.CreadoEn >= inicio);
        }

        if (hasta.HasValue)
        {
            var finExclusivo = DateTime.SpecifyKind(hasta.Value.Date.AddDays(1), DateTimeKind.Utc)
                .AddHours(5);
            consulta = consulta.Where(v => v.CreadoEn < finExclusivo);
        }

        var total = await consulta.CountAsync();
        var items = await consulta
            .OrderByDescending(v => v.CreadoEn)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .Select(v => new VentaListadoResponse
            {
                VentaId = v.Id,
                Codigo = v.Codigo,
                Estado = v.Estado,
                Canal = v.Canal,
                Total = v.Total,
                CreadoEn = v.CreadoEn,
                ExpiraEn = v.ExpiraEn,
                EstadoPago = v.Pagos.OrderByDescending(p => p.CreadoEn).Select(p => p.Estado).FirstOrDefault(),
                MetodoPago = v.Pagos.OrderByDescending(p => p.CreadoEn).Select(p => p.Metodo).FirstOrDefault(),
                SalidaProgramada = v.Viaje.SalidaProgramada,
                RutaNombre = v.Viaje.Frecuencia.Ruta.Nombre,
                Origen = v.VentaAsientos.Select(va => va.OrigenRutaParada.Lugar.Nombre).FirstOrDefault() ?? string.Empty,
                Destino = v.VentaAsientos.Select(va => va.DestinoRutaParada.Lugar.Nombre).FirstOrDefault() ?? string.Empty,
                Asientos = v.VentaAsientos.Select(va => new VentaListadoAsientoResponse
                {
                    Documento = va.Pasajero.Documento,
                    Pasajero = va.Pasajero.Nombres + " " + va.Pasajero.Apellidos,
                    NumeroAsiento = va.AsientoBus.Numero,
                    PrecioFinal = va.PrecioFinal,
                    CodigoBoleto = va.Boleto == null ? null : va.Boleto.CodigoBoleto,
                    EstadoBoleto = va.Boleto == null ? null : va.Boleto.Estado
                }).ToList()
            })
            .ToListAsync();

        return new VentasPaginadasResponse
        {
            Items = items,
            Total = total,
            Pagina = pagina,
            TamanoPagina = tamanoPagina
        };
    }

    public async Task<object?> ObtenerPasajeroPorDocumentoAsync(string documento)
    {
        var documentoNormalizado = documento.Trim();
        if (string.IsNullOrWhiteSpace(documentoNormalizado))
        {
            throw new ArgumentException("Ingrese el documento del pasajero.");
        }

        var pasajero = await _context.Pasajeros
            .AsNoTracking()
            .Where(p => p.Documento == documentoNormalizado)
            .Select(p => new
            {
                pasajeroId = p.Id,
                p.Documento,
                p.Nombres,
                p.Apellidos
            })
            .FirstOrDefaultAsync();

        return pasajero;
    }

    public async Task<ReservaResponse> CrearReservaAsync(
        CrearReservaRequest request)
    {
        await ExpirarReservasAsync();

        if (request.Asientos == null || request.Asientos.Count == 0)
        {
            throw new ArgumentException(
                "Debe seleccionar al menos un asiento.");
        }

        if (request.Canal != "APP" &&
            request.Canal != "OFICINA" &&
            request.Canal != "BUS")
        {
            throw new ArgumentException(
                "El canal debe ser APP, OFICINA o BUS.");
        }

        if (request.MinutosExpiracion <= 0)
        {
            throw new ArgumentException(
                "Los minutos de expiración deben ser mayores que cero.");
        }

        var viaje = await _context.Viajes
            .Include(v => v.Bus)
            .FirstOrDefaultAsync(v => v.Id == request.ViajeId);

        if (viaje == null)
        {
            throw new ArgumentException(
                "El viaje no existe.");
        }

        if (viaje.Estado == "CANCELADO" ||
            viaje.Estado == "FINALIZADO")
        {
            throw new ArgumentException(
                "El viaje no está disponible para reservas.");
        }

        var frecuencia = await _context.Frecuencias
            .FirstOrDefaultAsync(f => f.Id == viaje.FrecuenciaId);

        if (frecuencia == null)
        {
            throw new ArgumentException(
                "La frecuencia del viaje no existe.");
        }

        var ahora = DateTime.UtcNow;
        var expiraEn = ahora.AddMinutes(
            request.MinutosExpiracion);

        var codigo = $"RES-{Guid.NewGuid():N}"
            .ToUpperInvariant();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            var venta = new Venta
            {
                Codigo = codigo,
                ViajeId = request.ViajeId,
                UsuarioClienteId = request.UsuarioClienteId,
                UsuarioVendedorId = request.UsuarioVendedorId,
                Canal = request.Canal,
                Estado = "RESERVADA",
                Subtotal = 0,
                DescuentoTotal = 0,
                Total = 0,
                ExpiraEn = expiraEn,
                CreadoEn = ahora,
                ActualizadoEn = ahora
            };

            _context.Ventas.Add(venta);

            await _context.SaveChangesAsync();

            decimal subtotal = 0;
            decimal descuentoTotal = 0;

            var respuestaAsientos =
                new List<ReservaAsientoResponse>();

            foreach (var item in request.Asientos)
            {
                var origen = await _context.RutaParadas
                    .FirstOrDefaultAsync(p =>
                        p.Id == item.OrigenRutaParadaId);

                var destino = await _context.RutaParadas
                    .FirstOrDefaultAsync(p =>
                        p.Id == item.DestinoRutaParadaId);

                if (origen == null || destino == null)
                {
                    throw new ArgumentException(
                        "Una de las paradas seleccionadas no existe.");
                }

                if (origen.RutaId != frecuencia.RutaId ||
                    destino.RutaId != frecuencia.RutaId)
                {
                    throw new ArgumentException(
                        "Las paradas no pertenecen a la ruta del viaje.");
                }

                if (destino.Orden <= origen.Orden)
                {
                    throw new ArgumentException(
                        "El destino debe estar después del origen.");
                }

                var pasajero = await _context.Pasajeros
                    .FirstOrDefaultAsync(p =>
                        p.Id == item.PasajeroId);

                if (pasajero == null)
                {
                    throw new ArgumentException(
                        $"El pasajero {item.PasajeroId} no existe.");
                }

                var asiento = await _context.AsientosBus
                    .Include(a => a.TipoAsiento)
                    .FirstOrDefaultAsync(a =>
                        a.Id == item.AsientoBusId);

                if (asiento == null)
                {
                    throw new ArgumentException(
                        $"El asiento {item.AsientoBusId} no existe.");
                }

                if (!asiento.Activo)
                {
                    throw new ArgumentException(
                        $"El asiento {asiento.Numero} está inactivo.");
                }

                if (asiento.BusId != viaje.BusId)
                {
                    throw new ArgumentException(
                        $"El asiento {asiento.Numero} no pertenece al bus del viaje.");
                }

                if (!asiento.TipoAsiento.Activo)
                {
                    throw new ArgumentException(
                        $"El tipo del asiento {asiento.Numero} está inactivo.");
                }

                if (await _context.TiposAsientoDeshabilitados.AnyAsync(d =>
                        d.TipoAsientoId == asiento.TipoAsientoId &&
                        _context.Buses.Any(b =>
                            b.Id == asiento.BusId &&
                            b.CooperativaId == d.CooperativaId)))
                {
                    throw new ArgumentException(
                        $"El asiento {asiento.Numero} no está disponible: su tipo está deshabilitado.");
                }

                var tarifa = await _context.TarifasFrecuencia
                    .FirstOrDefaultAsync(t =>
                        t.FrecuenciaId == viaje.FrecuenciaId &&
                        t.OrigenRutaParadaId ==
                            item.OrigenRutaParadaId &&
                        t.DestinoRutaParadaId ==
                            item.DestinoRutaParadaId &&
                        t.Activa);

                if (tarifa == null)
                {
                    throw new ArgumentException(
                        $"No existe una tarifa activa para el tramo seleccionado del asiento {asiento.Numero}.");
                }

                var recargo = CalculoTarifa.Ajuste(
                    tarifa.PrecioBase,
                    asiento.TipoAsiento.RecargoPorcentaje);

                var precioAntesDescuento =
                    tarifa.PrecioBase + recargo;

                var tipoDescuento = "NINGUNO";
                decimal porcentajeDescuento = 0;

                if (pasajero.Discapacidad)
                {
                    tipoDescuento = "DISCAPACIDAD";
                    porcentajeDescuento = 50;
                }

                var valorDescuento = CalculoTarifa.Ajuste(
                    precioAntesDescuento,
                    porcentajeDescuento);

                var precioFinal =
                    precioAntesDescuento -
                    valorDescuento;

                var ventaAsiento = new VentaAsiento
                {
                    VentaId = venta.Id,
                    ViajeId = viaje.Id,
                    PasajeroId = pasajero.Id,
                    AsientoBusId = asiento.Id,
                    OrigenRutaParadaId =
                        origen.Id,
                    DestinoRutaParadaId =
                        destino.Id,
                    OrdenOrigen = origen.Orden,
                    OrdenDestino = destino.Orden,
                    PrecioBase = tarifa.PrecioBase,
                    RecargoAsiento = recargo,
                    TipoDescuento = tipoDescuento,
                    PorcentajeDescuento =
                        porcentajeDescuento,
                    ValorDescuento = valorDescuento,
                    PrecioFinal = precioFinal,
                    EstadoAsiento = "RETENIDO",
                    CreadoEn = ahora
                };

                _context.VentaAsientos.Add(ventaAsiento);

                subtotal += precioAntesDescuento;
                descuentoTotal += valorDescuento;

                respuestaAsientos.Add(
                    new ReservaAsientoResponse
                    {
                        PasajeroId = pasajero.Id,
                        AsientoBusId = asiento.Id,
                        NumeroAsiento = asiento.Numero,
                        PrecioBase = tarifa.PrecioBase,
                        RecargoAsiento = recargo,
                        TipoDescuento = tipoDescuento,
                        PorcentajeDescuento =
                            porcentajeDescuento,
                        ValorDescuento = valorDescuento,
                        PrecioFinal = precioFinal,
                        EstadoAsiento = "RETENIDO"
                    });
            }

        venta.Subtotal = subtotal;
        venta.DescuentoTotal = descuentoTotal;
        venta.Total = subtotal - descuentoTotal;
        venta.ActualizadoEn = DateTime.UtcNow;

        // Registrar notificación de reserva creada.
        if (venta.UsuarioClienteId.HasValue)
        {
            var correoCliente = await _context.Usuarios
                .AsNoTracking()
                .Where(u => u.Id == venta.UsuarioClienteId.Value)
                .Select(u => u.Correo)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrWhiteSpace(correoCliente) &&
                correoCliente.Length <= 150)
            {
                _context.Notificaciones.Add(new Notificacione
                {
                    UsuarioId = venta.UsuarioClienteId.Value,
                    VentaId = venta.Id,
                    CorreoDestino = correoCliente,
                    Tipo = "RESERVA_CREADA",
                    Asunto = $"Tu reserva {venta.Codigo} fue registrada correctamente.",
                    Estado = "PENDIENTE",
                    CreadoEn = DateTime.UtcNow,
                    EnviadoEn = null
                });
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

            for (int i = 0;
                 i < venta.VentaAsientos.Count;
                 i++)
            {
                respuestaAsientos[i].VentaAsientoId =
                    venta.VentaAsientos.ElementAt(i).Id;
            }

            return new ReservaResponse
            {
                VentaId = venta.Id,
                Codigo = venta.Codigo,
                ViajeId = venta.ViajeId,
                Canal = venta.Canal,
                Estado = venta.Estado,
                Subtotal = venta.Subtotal,
                DescuentoTotal = venta.DescuentoTotal,
                Total = venta.Total,
                ExpiraEn = venta.ExpiraEn!.Value,
                Asientos = respuestaAsientos
            };
        }
        catch (PostgresException ex)
        {
            await transaction.RollbackAsync();

            if (ex.SqlState == "23P01")
            {
                throw new InvalidOperationException(
                    "Uno de los asientos ya está reservado o vendido para el tramo seleccionado.");
            }

            throw;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
    public async Task<int> ExpirarReservasAsync()
{
    var ahora = DateTime.UtcNow;

    var ventas = await _context.Ventas
        .Include(v => v.VentaAsientos)
        .Where(v =>
            (v.Estado == "RESERVADA" ||
             v.Estado == "PENDIENTE_PAGO") &&
            v.ExpiraEn.HasValue &&
            v.ExpiraEn.Value <= ahora)
        .ToListAsync();

    foreach (var venta in ventas)
    {
        venta.Estado = "EXPIRADA";
        venta.ActualizadoEn = ahora;

        foreach (var asiento in venta.VentaAsientos)
        {
            if (asiento.EstadoAsiento == "RETENIDO")
            {
                asiento.EstadoAsiento = "EXPIRADO";
            }
        }
    }

    if (ventas.Count > 0)
    {
        await _context.SaveChangesAsync();
    }

    return ventas.Count;
}

public async Task CancelarReservaAsync(long ventaId)
{
    var venta = await _context.Ventas
        .Include(v => v.VentaAsientos)
        .FirstOrDefaultAsync(v => v.Id == ventaId);

    if (venta == null)
    {
        throw new ArgumentException("La venta no existe.");
    }

    if (venta.Estado != "RESERVADA")
    {
        throw new InvalidOperationException(
            $"La reserva no puede cancelarse porque su estado actual es {venta.Estado}.");
    }

    var pagoActivo = await _context.Pagos.AnyAsync(p =>
        p.VentaId == ventaId &&
        (p.Estado == "PENDIENTE" || p.Estado == "EN_REVISION" || p.Estado == "APROBADO"));
    if (pagoActivo)
    {
        throw new InvalidOperationException(
            "Esta reserva tiene un pago registrado o en revisión. Gestione ese pago antes de cancelarla.");
    }

    venta.Estado = "CANCELADA";
    venta.ActualizadoEn = DateTime.UtcNow;

    foreach (var asiento in venta.VentaAsientos)
    {
        if (asiento.EstadoAsiento == "RETENIDO")
        {
            asiento.EstadoAsiento = "CANCELADO";
        }
    }

    // Registrar notificación de reserva cancelada
    if (venta.UsuarioClienteId.HasValue)
    {
        var correoCliente = await _context.Usuarios
            .AsNoTracking()
            .Where(u => u.Id == venta.UsuarioClienteId.Value)
            .Select(u => u.Correo)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrWhiteSpace(correoCliente) &&
            correoCliente.Length <= 150)
        {
            _context.Notificaciones.Add(new Notificacione
            {
                UsuarioId = venta.UsuarioClienteId.Value,
                VentaId = venta.Id,
                CorreoDestino = correoCliente,
                Tipo = "RESERVA_CANCELADA",
                Asunto = $"Tu reserva {venta.Codigo} fue cancelada.",
                Estado = "PENDIENTE",
                CreadoEn = DateTime.UtcNow,
                EnviadoEn = null
            });
        }
    }

    await _context.SaveChangesAsync();
}

public async Task<ReservaResponse> ConfirmarVentaAsync(
    long ventaId,
    long usuarioVendedorId,
    long cooperativaId)
{
    if (cooperativaId <= 0)
        throw new InvalidOperationException("El oficinista no tiene cooperativa asignada.");

    await using var transaction =
        await _context.Database.BeginTransactionAsync();

    // El pago en efectivo bloquea la MISMA venta que el registro bancario.
    // Asi ambos flujos no pueden confirmar una compra simultaneamente.
    var ventasBloqueadas = await _context.Ventas
        .FromSqlInterpolated(
            $"SELECT * FROM ventas WHERE id = {ventaId} FOR UPDATE")
        .ToListAsync();
    var venta = ventasBloqueadas.FirstOrDefault();

    if (venta == null)
        throw new ArgumentException("La venta no existe.");

    await _context.Entry(venta).Reference(v => v.Viaje)
        .Query().Include(v => v.Frecuencia).LoadAsync();

    if (venta.Viaje.Frecuencia.CooperativaId != cooperativaId)
        throw new InvalidOperationException("Esta venta no pertenece a tu cooperativa.");

    await _context.Entry(venta).Collection(v => v.VentaAsientos)
        .Query().Include(va => va.AsientoBus)
        .Include(va => va.Boleto).LoadAsync();

    if (venta.Estado != "RESERVADA")
    {
        throw new InvalidOperationException(
            $"La venta no puede confirmarse porque su estado actual es {venta.Estado}.");
    }

    var pagoExistente = await _context.Pagos.AnyAsync(p =>
        p.VentaId == ventaId &&
        (p.Estado == "PENDIENTE" || p.Estado == "EN_REVISION" ||
         p.Estado == "DEVUELTO" || p.Estado == "APROBADO"));
    if (pagoExistente)
    {
        throw new InvalidOperationException(
            "Esta reserva ya tiene un pago registrado o en revisión. Gestione ese pago antes de registrar efectivo.");
    }

    if (venta.ExpiraEn.HasValue &&
        venta.ExpiraEn.Value <= DateTime.UtcNow)
    {
        venta.Estado = "EXPIRADA";
        venta.ActualizadoEn = DateTime.UtcNow;

        foreach (var asiento in venta.VentaAsientos)
        {
            if (asiento.EstadoAsiento == "RETENIDO")
            {
                asiento.EstadoAsiento = "EXPIRADO";
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        throw new InvalidOperationException(
            "La reserva ya expiró y no puede confirmarse.");
    }

    if (venta.Viaje.SalidaProgramada <= DateTime.UtcNow)
        throw new InvalidOperationException("El viaje ya salio; no es posible confirmar la venta.");

    if (venta.Total <= 0)
        throw new InvalidOperationException("El total de la venta no es válido para registrar el pago.");

    if (venta.VentaAsientos.Count == 0)
        throw new InvalidOperationException("La venta no tiene asientos asociados.");

    if (venta.VentaAsientos.Any(va => va.Boleto != null))
        throw new InvalidOperationException("Esta venta ya tiene boletos emitidos.");

    var ahora = DateTime.UtcNow;
    venta.Estado = "PAGADA";
    venta.UsuarioVendedorId = usuarioVendedorId;
    venta.ActualizadoEn = ahora;

    _context.Pagos.Add(new Pago
    {
        VentaId = venta.Id,
        Metodo = "EFECTIVO",
        Monto = venta.Total,
        Estado = "APROBADO",
        UsuarioValidadorId = usuarioVendedorId,
        CreadoEn = ahora,
        ValidadoEn = ahora,
        Observacion = "Pago en efectivo registrado en punto de venta."
    });

    foreach (var asiento in venta.VentaAsientos)
    {
        if (asiento.EstadoAsiento == "RETENIDO")
        {
            asiento.EstadoAsiento = "CONFIRMADO";
        }
    }

    var codigosBoletos = await _boletosService.EmitirParaVentaAsync(venta, ahora);

    if (venta.UsuarioClienteId.HasValue)
    {
        var correoCliente = await _context.Usuarios
            .AsNoTracking()
            .Where(u => u.Id == venta.UsuarioClienteId.Value)
            .Select(u => u.Correo)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrWhiteSpace(correoCliente) &&
            correoCliente.Length <= 150)
        {
            _context.Notificaciones.Add(new Notificacione
            {
                UsuarioId = venta.UsuarioClienteId.Value,
                VentaId = venta.Id,
                CorreoDestino = correoCliente,
                Tipo = "VENTA_CONFIRMADA",
                Asunto = $"Tu compra {venta.Codigo} fue confirmada y tus boletos están disponibles.",
                Estado = "PENDIENTE",
                CreadoEn = DateTime.UtcNow,
                EnviadoEn = null
            });
        }
    }

    await _context.SaveChangesAsync();
    await transaction.CommitAsync();

    return new ReservaResponse
    {
        VentaId = venta.Id,
        Codigo = venta.Codigo,
        ViajeId = venta.ViajeId,
        Canal = venta.Canal,
        Estado = venta.Estado,
        Subtotal = venta.Subtotal,
        DescuentoTotal = venta.DescuentoTotal,
        Total = venta.Total,
        ExpiraEn = venta.ExpiraEn ?? DateTime.UtcNow,
        CodigosBoletos = codigosBoletos,
        Asientos = venta.VentaAsientos.Select(va => new ReservaAsientoResponse
        {
            VentaAsientoId = va.Id,
            PasajeroId = va.PasajeroId,
            AsientoBusId = va.AsientoBusId,
            NumeroAsiento = va.AsientoBus.Numero,
            PrecioBase = va.PrecioBase,
            RecargoAsiento = va.RecargoAsiento,
            TipoDescuento = va.TipoDescuento,
            PorcentajeDescuento = va.PorcentajeDescuento,
            ValorDescuento = va.ValorDescuento,
            PrecioFinal = va.PrecioFinal,
            EstadoAsiento = va.EstadoAsiento
        }).ToList()
    };
}

public async Task<VentaResponse> ObtenerVentaPorCodigoAsync(string codigo)
{
    if (string.IsNullOrWhiteSpace(codigo))
    {
        throw new ArgumentException("El código de venta es obligatorio.");
    }

    var venta = await _context.Ventas
        .Include(v => v.VentaAsientos)
            .ThenInclude(va => va.AsientoBus)
        .FirstOrDefaultAsync(v => v.Codigo == codigo);

    if (venta == null)
    {
        throw new ArgumentException(
            "No existe una venta con el código indicado.");
    }

    return new VentaResponse
    {
        VentaId = venta.Id,
        Codigo = venta.Codigo,
        ViajeId = venta.ViajeId,
        UsuarioClienteId = venta.UsuarioClienteId,
        UsuarioVendedorId = venta.UsuarioVendedorId,
        Canal = venta.Canal,
        Estado = venta.Estado,
        Subtotal = venta.Subtotal,
        DescuentoTotal = venta.DescuentoTotal,
        Total = venta.Total,
        ExpiraEn = venta.ExpiraEn,
        CreadoEn = venta.CreadoEn,
        ActualizadoEn = venta.ActualizadoEn,

        Asientos = venta.VentaAsientos
            .Select(va => new VentaAsientoResponse
            {
                VentaAsientoId = va.Id,
                PasajeroId = va.PasajeroId,
                AsientoBusId = va.AsientoBusId,
                NumeroAsiento = va.AsientoBus.Numero,
                OrigenRutaParadaId = va.OrigenRutaParadaId,
                DestinoRutaParadaId = va.DestinoRutaParadaId,
                PrecioBase = va.PrecioBase,
                RecargoAsiento = va.RecargoAsiento,
                TipoDescuento = va.TipoDescuento,
                PorcentajeDescuento = va.PorcentajeDescuento,
                ValorDescuento = va.ValorDescuento,
                PrecioFinal = va.PrecioFinal,
                EstadoAsiento = va.EstadoAsiento
            })
            .ToList()
    };
}
}
