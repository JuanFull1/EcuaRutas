using EcuaRutas.Api.DTOs.HojasRuta;
using EcuaRutas.Api.Models;

namespace EcuaRutas.Api.Services;

public static class HojaRutaPlanificador
{
    public sealed record Resultado(List<DetalleHojaRutaManualDto> Detalles, string? Error);

    public static Resultado Generar(
        int indiceDia,
        DateOnly fecha,
        IReadOnlyList<Bus> busesOrdenados,
        IReadOnlyList<(long FrecuenciaId, TimeOnly Hora)> frecuencias)
    {
        var principales = frecuencias.Count;
        var necesarios = principales + ReglasHojaRuta.ParadasMinimas;

        if (busesOrdenados.Count < necesarios)
        {
            return new Resultado(
                new List<DetalleHojaRutaManualDto>(),
                $"El {fecha:dd/MM/yyyy} hay {busesOrdenados.Count} buses activos; " +
                $"se necesitan {necesarios} ({principales} servicios + {ReglasHojaRuta.ParadasMinimas} paradas).");
        }

        var paradas = Math.Max(ReglasHojaRuta.ParadasMinimas, busesOrdenados.Count - principales);
        var offset = indiceDia % busesOrdenados.Count;
        var rotados = busesOrdenados
            .Skip(busesOrdenados.Count - offset)
            .Concat(busesOrdenados.Take(busesOrdenados.Count - offset))
            .ToList();

        var detalles = new List<DetalleHojaRutaManualDto>();

        for (var j = 0; j < principales; j++)
        {
            detalles.Add(new DetalleHojaRutaManualDto
            {
                BusId = rotados[j].Id,
                FrecuenciaId = frecuencias[j].FrecuenciaId,
                TipoAsignacion = TiposAsignacion.Servicio,
                OrdenDia = 1,
                HoraProgramada = frecuencias[j].Hora
            });
        }

        for (var r = 0; r < paradas; r++)
        {
            detalles.Add(new DetalleHojaRutaManualDto
            {
                BusId = rotados[principales + r].Id,
                FrecuenciaId = null,
                TipoAsignacion = TiposAsignacion.Parada,
                OrdenDia = r + 1
            });
        }

        return new Resultado(detalles, null);
    }
}