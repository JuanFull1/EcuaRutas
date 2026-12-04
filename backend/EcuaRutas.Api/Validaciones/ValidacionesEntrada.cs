using System;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EcuaRutas.Api.Validaciones;

/// <summary>Reglas de entrada de ECR-GEN-0001. No modifica la base de datos.</summary>
public static class ReglasEntrada
{
    public static bool Cedula(string? valor)
    {
        if (valor is null || !Regex.IsMatch(valor, @"^[0-9]{10}$")) return false;
        var provincia = int.Parse(valor.Substring(0, 2), CultureInfo.InvariantCulture);
        var tercero = valor[2] - '0';
        var provinciaRegular = provincia >= 1 && provincia <= 24 && tercero <= 5;
        // Serie 30: ecuatorianos inscritos en el exterior (tercer digito 4 o 5).
        var provinciaExterior = provincia == 30 && (tercero == 4 || tercero == 5);
        if (!provinciaRegular && !provinciaExterior) return false;
        var suma = 0;
        for (var i = 0; i < 9; i++)
        {
            var d = valor[i] - '0';
            if (i % 2 == 0) { d *= 2; if (d > 9) d -= 9; }
            suma += d;
        }
        return ((10 - suma % 10) % 10) == valor[9] - '0';
    }

    public static bool Ruc(string? valor)
    {
        if (valor is null || !Regex.IsMatch(valor, @"^[0-9]{13}$")) return false;
        var provincia = int.Parse(valor.Substring(0, 2), CultureInfo.InvariantCulture);
        if (provincia < 1 || provincia > 24) return false;
        var tercero = valor[2] - '0';
        if (tercero <= 5)
            return Cedula(valor.Substring(0, 10)) && valor.Substring(10) != "000";
        int[] pesos;
        int indice;
        int inicioEstablecimiento;
        if (tercero == 6)
        {
            pesos = new[] { 3, 2, 7, 6, 5, 4, 3, 2 };
            indice = 8;
            inicioEstablecimiento = 9;
        }
        else if (tercero == 9)
        {
            pesos = new[] { 4, 3, 2, 7, 6, 5, 4, 3, 2 };
            indice = 9;
            inicioEstablecimiento = 10;
        }
        else return false;
        var suma = 0;
        for (var i = 0; i < pesos.Length; i++) suma += (valor[i] - '0') * pesos[i];
        var digito = (11 - suma % 11) % 11;
        return digito < 10 && digito == valor[indice] - '0'
            && valor.Substring(inicioEstablecimiento).Any(c => c != '0');
    }

    public static bool Correo(string? valor) =>
        !string.IsNullOrWhiteSpace(valor) && valor.Length <= 150 &&
        Regex.IsMatch(valor, @"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.CultureInvariant);

    // Conserva el criterio 7-15 digitos ya presente en el formulario.
    public static bool Telefono(string? valor) =>
        !string.IsNullOrEmpty(valor) && Regex.IsMatch(valor, @"^[0-9]{7,15}$");

    public static bool Contrasena(string? valor) =>
        !string.IsNullOrEmpty(valor) && valor.Length >= 8 && valor.Length <= 100 &&
        !valor.Any(char.IsWhiteSpace) &&
        Regex.IsMatch(valor, @"[A-Z]") && Regex.IsMatch(valor, @"[a-z]") &&
        Regex.IsMatch(valor, @"[0-9]") && Regex.IsMatch(valor, @"[^A-Za-z0-9\s]");

    public static bool FechaNacimiento(object? valor)
    {
        if (valor is null) return true;
        DateOnly fecha;
        if (valor is DateOnly d) fecha = d;
        else if (valor is DateTime dt) fecha = DateOnly.FromDateTime(dt);
        else if (valor is string s && DateOnly.TryParseExact(
                     s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            fecha = parsed;
        else return false;
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        return fecha <= hoy && fecha >= hoy.AddYears(-120);
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class CedulaEcuatorianaAttribute : ValidationAttribute
{
    public CedulaEcuatorianaAttribute() => ErrorMessage = "La cedula ecuatoriana no es valida (provincia o digito verificador).";
    public override bool IsValid(object? value) => value is null ||
        (value is string s && (s.Length == 0 || ReglasEntrada.Cedula(s)));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class RucEcuatorianoAttribute : ValidationAttribute
{
    public RucEcuatorianoAttribute() => ErrorMessage = "El RUC ecuatoriano no es valido.";
    public override bool IsValid(object? value) => value is null ||
        (value is string s && (s.Length == 0 || ReglasEntrada.Ruc(s)));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class CorreoValidoAttribute : ValidationAttribute
{
    public CorreoValidoAttribute() => ErrorMessage = "Ingresa un correo electronico valido.";
    public override bool IsValid(object? value) => value is null ||
        (value is string s && (s.Length == 0 || ReglasEntrada.Correo(s)));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class TelefonoValidoAttribute : ValidationAttribute
{
    public TelefonoValidoAttribute() => ErrorMessage = "El telefono debe tener entre 7 y 15 digitos numericos.";
    public override bool IsValid(object? value) => value is null ||
        (value is string s && (s.Length == 0 || ReglasEntrada.Telefono(s)));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class ContrasenaSeguraAttribute : ValidationAttribute
{
    public ContrasenaSeguraAttribute() => ErrorMessage =
        "La contrasena requiere 8 a 100 caracteres, mayuscula, minuscula, numero y caracter especial, sin espacios.";
    public override bool IsValid(object? value) => value is null ||
        (value is string s && (s.Length == 0 || ReglasEntrada.Contrasena(s)));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class FechaNacimientoValidaAttribute : ValidationAttribute
{
    public FechaNacimientoValidaAttribute() => ErrorMessage =
        "La fecha de nacimiento debe ser real, no futura y de hasta 120 anos de antiguedad.";
    public override bool IsValid(object? value) => ReglasEntrada.FechaNacimiento(value);
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class DocumentoEcuatorianoAttribute : ValidationAttribute
{
    public DocumentoEcuatorianoAttribute() => ErrorMessage = "El documento no coincide con el tipo indicado.";
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is null || value is string { Length: 0 }) return ValidationResult.Success;
        if (value is not string documento) return new ValidationResult(ErrorMessage);
        var tipo = context.ObjectType.GetProperty("TipoDocumento")?.GetValue(context.ObjectInstance)?
            .ToString()?.Trim().ToUpperInvariant();
        var valido = tipo switch
        {
            "CEDULA" or "CÉDULA" => ReglasEntrada.Cedula(documento),
            "RUC" => ReglasEntrada.Ruc(documento),
            "PASAPORTE" => Regex.IsMatch(documento, @"^[A-Za-z0-9]{5,20}$"),
            _ => true // No imponer cedula a documentos cuyo tipo no se conoce.
        };
        return valido ? ValidationResult.Success : new ValidationResult(ErrorMessage);
    }
}