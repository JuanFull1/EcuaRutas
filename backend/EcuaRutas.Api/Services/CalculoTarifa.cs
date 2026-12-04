namespace EcuaRutas.Api.Services;

/// <summary>
/// Regla única de precio por tipo de asiento, para que lo mostrado sea lo cobrado.
/// El porcentaje se aplica sobre el precio base del tramo: positivo es recargo y
/// negativo es descuento. Se redondea a centavos; las mitades se alejan de cero.
/// </summary>
public static class CalculoTarifa
{
    public static decimal Ajuste(decimal precioBase, decimal porcentaje)
        => Redondear(precioBase * porcentaje / 100m);

    public static decimal PrecioAsiento(decimal precioBase, decimal porcentaje)
        => precioBase + Ajuste(precioBase, porcentaje);

    public static decimal Redondear(decimal valor)
        => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
