using EcuaRutas.Api.Services;
using Xunit;

namespace EcuaRutas.Api.Tests.Services;

public class CalculoTarifaTests
{
    [Theory]
    [InlineData("100", "0", "100")]
    [InlineData("100", "15", "115")]
    [InlineData("100", "-50", "50")]
    [InlineData("3.50", "15", "4.03")]   // 0.525 se redondea a 0.53
    [InlineData("10.01", "-50", "5.00")] // -5.005 se redondea a -5.01
    public void AplicaElPorcentajeYRedondeaACentavos(string precioBase, string porcentaje, string esperado)
    {
        Assert.Equal(
            decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture),
            CalculoTarifa.PrecioAsiento(
                decimal.Parse(precioBase, System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(porcentaje, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
