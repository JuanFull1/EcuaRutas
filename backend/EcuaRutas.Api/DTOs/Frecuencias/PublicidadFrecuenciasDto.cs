namespace EcuaRutas.Api.DTOs.Frecuencias;

public class CambiarDestacadaRequest
{
    public bool Destacada { get; set; }
}

public class ResumenPublicidadDto
{
    public int CuposTotales { get; set; }

    public int CuposUsados { get; set; }

    public List<long> FrecuenciaIdsDestacadas { get; set; } = new();
}

/// <summary>Frecuencia destacada lista para mostrarse como tarjeta publicitaria.</summary>
public class FrecuenciaDestacadaDto
{
    public long FrecuenciaId { get; set; }

    public string Cooperativa { get; set; } = string.Empty;

    public string? LogoUrl { get; set; }

    public string RutaNombre { get; set; } = string.Empty;

    public long OrigenLugarId { get; set; }

    public string OrigenNombre { get; set; } = string.Empty;

    public long DestinoLugarId { get; set; }

    public string DestinoNombre { get; set; } = string.Empty;

    public DateTime ProximaSalida { get; set; }

    public decimal PrecioDesde { get; set; }
}
