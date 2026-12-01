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
