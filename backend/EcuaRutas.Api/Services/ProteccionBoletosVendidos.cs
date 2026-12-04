using EcuaRutas.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

/// <summary>
/// ECR-GEN-0016-R1-EME. Proteccion de ventas confirmadas.
/// Se conservan tambien las referencias de reservas e historiales.
/// </summary>
public static class ProteccionBoletosVendidos
{
    public static Task<bool> EnBusAsync(EcuaRutasDbContext db, long busId, CancellationToken ct)
        => db.VentaAsientos.AsNoTracking().AnyAsync(a =>
            (a.Viaje.BusId == busId || a.AsientoBus.BusId == busId) &&
            ((a.Boleto != null && (a.Boleto.Estado == "ACTIVO" || a.Boleto.Estado == "USADO")) ||
             (a.Venta.Estado == "PAGADA" &&
              (a.EstadoAsiento == "CONFIRMADO" || a.EstadoAsiento == "UTILIZADO"))), ct);

    public static Task<bool> EnPlantillaAsync(EcuaRutasDbContext db, long plantillaId, CancellationToken ct)
        => db.VentaAsientos.AsNoTracking().AnyAsync(a =>
            a.AsientoBus.Bus.PlantillaId == plantillaId &&
            ((a.Boleto != null && (a.Boleto.Estado == "ACTIVO" || a.Boleto.Estado == "USADO")) ||
             (a.Venta.Estado == "PAGADA" &&
              (a.EstadoAsiento == "CONFIRMADO" || a.EstadoAsiento == "UTILIZADO"))), ct);

    public static Task<bool> EnDetalleAsync(EcuaRutasDbContext db, long detalleId, CancellationToken ct)
        => db.VentaAsientos.AsNoTracking().AnyAsync(a =>
            a.Viaje.HojaRutaDetalleId == detalleId &&
            ((a.Boleto != null && (a.Boleto.Estado == "ACTIVO" || a.Boleto.Estado == "USADO")) ||
             (a.Venta.Estado == "PAGADA" &&
              (a.EstadoAsiento == "CONFIRMADO" || a.EstadoAsiento == "UTILIZADO"))), ct);

    public static async Task<bool> HayReferenciasDeAsientosAsync(
        EcuaRutasDbContext db, long busId, CancellationToken ct)
    {
        return await db.VentaAsientos.AsNoTracking()
            .AnyAsync(a => a.AsientoBus.BusId == busId, ct)
            || await db.OcupacionesAsientos.AsNoTracking()
                .AnyAsync(o => o.AsientoBus.BusId == busId, ct);
    }
}