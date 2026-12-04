namespace EcuaRutas.Api.Models;

public sealed class MarcaBusCatalogo
{
    public long Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
}
