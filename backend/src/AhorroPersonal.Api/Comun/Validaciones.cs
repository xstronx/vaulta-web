using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace AhorroPersonal.Api.Comun;

/// <summary>Códigos de moneda ISO 4217 conocidos por .NET (tomados de las regiones del sistema).</summary>
public static class Monedas
{
    private static readonly HashSet<string> Codigos = CultureInfo
        .GetCultures(CultureTypes.SpecificCultures)
        .Select(c => { try { return new RegionInfo(c.Name).ISOCurrencySymbol; } catch (ArgumentException) { return null; } })
        .Where(codigo => codigo is { Length: 3 })
        .Select(codigo => codigo!.ToUpperInvariant())
        .ToHashSet();

    public static string Normalizar(string moneda) => moneda.Trim().ToUpperInvariant();

    public static bool EsValida(string? moneda) => moneda is not null && Codigos.Contains(Normalizar(moneda));
}

/// <summary>La moneda debe ser un código ISO 4217 (USD, BOB, EUR...). Acepta minúsculas.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class MonedaIsoAttribute : ValidationAttribute
{
    public MonedaIsoAttribute() : base("La moneda debe ser un código ISO 4217 válido, por ejemplo USD o BOB.") { }

    public override bool IsValid(object? value) => value is null || Monedas.EsValida(value as string);
}

/// <summary>
/// Monto con a lo sumo 2 decimales y dentro de lo que admite numeric(18,2).
/// Evita que PostgreSQL redondee en silencio un monto como 10.005.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class MontoAttribute : ValidationAttribute
{
    public const decimal Maximo = 9_999_999_999_999_999.99m;

    /// <summary>Si es true, el monto debe ser mayor que 0; si no, basta con que no sea negativo.</summary>
    public bool Positivo { get; init; }

    public override bool IsValid(object? value)
    {
        if (value is not decimal monto) return value is null;
        if (Positivo ? monto <= 0 : monto < 0) return false;
        return monto <= Maximo && decimal.Round(monto, 2) == monto;
    }

    public override string FormatErrorMessage(string name) =>
        $"El campo {name} debe ser {(Positivo ? "mayor que 0" : "mayor o igual a 0")} y tener como máximo 2 decimales.";
}
