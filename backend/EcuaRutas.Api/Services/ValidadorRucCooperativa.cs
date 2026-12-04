using System;
using System.Linq;

namespace EcuaRutas.Api.Services;

/// <summary>
/// Comprueba la estructura basica de un RUC ecuatoriano sin rechazar
/// sociedades a causa de algoritmos de digito verificador no exigidos por el SRI.
/// No sustituye una consulta de existencia en el catastro del SRI.
/// </summary>
public static class ValidadorRucCooperativa
{
    public static void Validar(string? ruc)
    {
        if (ruc is null) return; // Campo opcional; null significa sin registrar.
        if (ruc.Length != 13 || ruc.Any(c => c < '0' || c > '9'))
            throw new InvalidOperationException("El RUC debe tener exactamente 13 digitos numericos.");

        var provincia = int.Parse(ruc[..2]);
        if (!((provincia >= 1 && provincia <= 24) || provincia == 30))
            throw new InvalidOperationException("Los dos primeros digitos del RUC no corresponden a una provincia valida.");

        var tercero = ruc[2] - '0';
        if (tercero > 5 && tercero != 6 && tercero != 9)
            throw new InvalidOperationException("El tercer digito del RUC es invalido.");

        if (ruc[10..] == "000")
            throw new InvalidOperationException("El codigo de establecimiento del RUC debe ser mayor que cero.");

        // Persona natural: RUC = cedula (10 digitos) + establecimiento.
        if (tercero <= 5)
        {
            int suma = 0;
            for (int i = 0; i < 9; i++)
            {
                int valor = (ruc[i] - '0') * (i % 2 == 0 ? 2 : 1);
                suma += valor > 9 ? valor - 9 : valor;
            }
            int digito = (10 - (suma % 10)) % 10;
            if (digito != ruc[9] - '0')
                throw new InvalidOperationException("El digito verificador del RUC de persona natural es invalido.");
        }
    }
}
