// [CAMBIO] ECR-GEN-0004 - Cartelera publica de la release 1.1.0.
// Solo lectura: devuelve viajes con tarifa activa, sin datos de pasajeros ni ventas.
using EcuaRutas.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Controllers;

[ApiController]
[Route("api/portal")]
public class PortalSalidasController : ControllerBase
{
    private readonly EcuaRutasDbContext _context;

    public PortalSalidasController(EcuaRutasDbContext context)
    {
        _context = context;
    }

    [HttpGet("salidas")]
    [AllowAnonymous]
    public async Task<IActionResult> Salidas(CancellationToken ct)
    {
        var zona = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows() ? "SA Pacific Standard Time" : "America/Guayaquil");
        var ahora = DateTime.UtcNow;
        var fechaLocal = TimeZoneInfo.ConvertTimeFromUtc(ahora, zona).Date;
        var finHoy = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(fechaLocal.AddDays(1), DateTimeKind.Unspecified), zona);

        // Devuelve todas las salidas restantes de hoy. Si ninguna tiene tarifa
        // vendible, muestra las salidas de los siete dias siguientes.
        var salidas = await ConsultarAsync(ahora, finHoy, zona, ct);
        if (salidas.Count > 0)
            return Ok(new { periodo = "HOY", salidas });

        var finSemana = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(fechaLocal.AddDays(8), DateTimeKind.Unspecified), zona);
        salidas = await ConsultarAsync(finHoy, finSemana, zona, ct);
        return Ok(new
        {
            periodo = salidas.Count > 0 ? "SEMANA" : "SIN_SALIDAS",
            salidas
        });
    }

    private async Task<List<SalidaDto>> ConsultarAsync(
        DateTime inicioUtc, DateTime finUtc, TimeZoneInfo zona, CancellationToken ct)
    {
        var viajes = await _context.Viajes
            .AsNoTracking()
            .AsSplitQuery()
            .Include(v => v.Bus)
            .Include(v => v.Frecuencia).ThenInclude(f => f.Cooperativa)
            .Include(v => v.Frecuencia).ThenInclude(f => f.Ruta)
                .ThenInclude(r => r.RutaParada).ThenInclude(p => p.Lugar)
            .Include(v => v.Frecuencia).ThenInclude(f => f.TarifasFrecuencia)
            .Where(v =>
                v.SalidaProgramada >= inicioUtc && v.SalidaProgramada < finUtc &&
                (v.Estado == "PROGRAMADO" || v.Estado == "ABIERTO") &&
                v.Frecuencia.Activa && v.Frecuencia.Ruta.Activa &&
                v.Frecuencia.Cooperativa.Activa && v.Bus.Estado != "INACTIVO")
            .OrderBy(v => v.SalidaProgramada)
            .ToListAsync(ct);

        var resultado = new List<SalidaDto>();
        foreach (var viaje in viajes)
        {
            var paradas = viaje.Frecuencia.Ruta.RutaParada
                .OrderBy(p => p.Orden).ToList();
            // Tarifa activa que une dos paradas en orden. Se elige un trayecto
            // representativo de cada viaje, sin duplicarlo por cada tramo.
            var tarifa = viaje.Frecuencia.TarifasFrecuencia
                .Where(t => t.Activa)
                .Select(t => new
                {
                    Tarifa = t,
                    Origen = paradas.FirstOrDefault(p => p.Id == t.OrigenRutaParadaId),
                    Destino = paradas.FirstOrDefault(p => p.Id == t.DestinoRutaParadaId)
                })
                .Where(t => t.Origen != null && t.Destino != null &&
                            t.Origen.Orden < t.Destino.Orden)
                .OrderBy(t => t.Origen!.Orden)
                .ThenByDescending(t => t.Destino!.Orden)
                .FirstOrDefault();

            if (tarifa == null || tarifa.Origen == null || tarifa.Destino == null)
                continue;

            resultado.Add(new SalidaDto
            {
                ViajeId = viaje.Id,
                FrecuenciaId = viaje.FrecuenciaId,
                RutaId = viaje.Frecuencia.RutaId,
                RutaNombre = viaje.Frecuencia.Ruta.Nombre,
                CodigoFrecuencia = viaje.Frecuencia.Codigo,
                SalidaProgramada = viaje.SalidaProgramada,
                Estado = viaje.Estado,
                BusId = viaje.BusId,
                NumeroInternoBus = viaje.Bus.NumeroInterno,
                PlacaBus = viaje.Bus.Placa,
                CapacidadBus = viaje.Bus.Capacidad,
                OrigenRutaParadaId = tarifa.Origen.Id,
                DestinoRutaParadaId = tarifa.Destino.Id,
                OrigenLugarId = tarifa.Origen.LugarId,
                DestinoLugarId = tarifa.Destino.LugarId,
                Origen = tarifa.Origen.Lugar.Canton ?? tarifa.Origen.Lugar.Nombre,
                Destino = tarifa.Destino.Lugar.Canton ?? tarifa.Destino.Lugar.Nombre,
                PrecioBase = tarifa.Tarifa.PrecioBase,
                Cooperativa = viaje.Frecuencia.Cooperativa.Nombre,
                Fecha = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(viaje.SalidaProgramada, DateTimeKind.Utc), zona)
                    .ToString("yyyy-MM-dd")
            });
        }
        return resultado;
    }

    public sealed class SalidaDto
    {
        public long ViajeId { get; set; }
        public long FrecuenciaId { get; set; }
        public long RutaId { get; set; }
        public string RutaNombre { get; set; } = string.Empty;
        public string? CodigoFrecuencia { get; set; }
        public DateTime SalidaProgramada { get; set; }
        public string Estado { get; set; } = string.Empty;
        public long BusId { get; set; }
        public string NumeroInternoBus { get; set; } = string.Empty;
        public string PlacaBus { get; set; } = string.Empty;
        public short CapacidadBus { get; set; }
        public long OrigenRutaParadaId { get; set; }
        public long DestinoRutaParadaId { get; set; }
        public long OrigenLugarId { get; set; }
        public long DestinoLugarId { get; set; }
        public string Origen { get; set; } = string.Empty;
        public string Destino { get; set; } = string.Empty;
        public decimal PrecioBase { get; set; }
        public string Cooperativa { get; set; } = string.Empty;
        public string Fecha { get; set; } = string.Empty;
    }
}
