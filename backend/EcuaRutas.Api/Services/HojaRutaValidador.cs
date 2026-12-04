using EcuaRutas.Api.DTOs.HojasRuta;
using EcuaRutas.Api.Models;

namespace EcuaRutas.Api.Services;

public static class HojaRutaValidador
{
    public static List<string> Validar(
        IReadOnlyCollection<DetalleHojaRutaManualDto> detalles,
        IReadOnlyDictionary<long, Bus> flota,
        IReadOnlySet<long> frecuenciasActivas)
    {
        var errores = new List<string>();

        var principales = detalles.Where(d => d.TipoAsignacion == TiposAsignacion.Servicio).ToList();
        var paradas = detalles.Where(d => d.TipoAsignacion == TiposAsignacion.Parada).ToList();

        if (detalles.Select(d => d.BusId).Distinct().Count() != detalles.Count)
            errores.Add("Un bus no puede aparecer más de una vez en el mismo día.");

        if (principales.Any(d => d.FrecuenciaId is null))
            errores.Add("Cada servicio debe tener una frecuencia asignada.");

        if (principales.Any(d => d.FrecuenciaId is not null && !frecuenciasActivas.Contains(d.FrecuenciaId.Value)))
            errores.Add("Una de las frecuencias no existe o está inactiva.");

        if (principales
                .Where(d => d.FrecuenciaId is not null)
                .GroupBy(d => d.FrecuenciaId)
                .Any(g => g.Count() > 1))
            errores.Add("Una frecuencia no puede tener más de un bus el mismo día.");

        if (paradas.Any(d => d.FrecuenciaId is not null))
            errores.Add("Un bus de parada no puede tener frecuencia asignada.");

        if (detalles.Any(d => !flota.ContainsKey(d.BusId)))
            errores.Add("Uno de los buses no pertenece al grupo o no está ACTIVO.");

        if (paradas.Count < ReglasHojaRuta.ParadasMinimas)
            errores.Add(
                $"Se requieren al menos {ReglasHojaRuta.ParadasMinimas} buses en parada; hay {paradas.Count}.");

        var necesarios = frecuenciasActivas.Count + ReglasHojaRuta.ParadasMinimas;
        if (flota.Count < necesarios)
            errores.Add(
                $"Con {frecuenciasActivas.Count} frecuencias activas y {ReglasHojaRuta.ParadasMinimas} paradas se necesitan " +
                $"{necesarios} buses activos; hay {flota.Count}.");

        return errores.Distinct().ToList();
    }
}