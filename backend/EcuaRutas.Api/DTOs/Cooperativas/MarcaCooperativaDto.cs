namespace EcuaRutas.Api.DTOs.Cooperativas;

public sealed class MarcaCooperativaDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? ColorPrimario { get; set; }
    public string? ColorSecundario { get; set; }
}
