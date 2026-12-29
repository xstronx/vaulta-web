using System.Text.Json.Serialization;

namespace AhorroPersonal.Api.Dominio;

/// <summary>En JSON viaja como texto: "Deposito", "Retiro", "Ingreso" o "Pago".</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TipoMovimiento>))]
public enum TipoMovimiento
{
    /// <summary>Dinero que muevo a mis ahorros. Suma al saldo.</summary>
    Deposito,

    /// <summary>Dinero que saco de mis ahorros. Resta del saldo.</summary>
    Retiro,

    /// <summary>Dinero que recibo (sueldo, venta, etc.). Suma al saldo. Lleva categoría.</summary>
    Ingreso,

    /// <summary>Dinero que gasto (servicios básicos, pagos en general). Resta del saldo. Lleva categoría.</summary>
    Pago,
}

public static class TipoMovimientoExtensiones
{
    public static bool SumaAlSaldo(this TipoMovimiento tipo) =>
        tipo is TipoMovimiento.Deposito or TipoMovimiento.Ingreso;

    public static bool RequiereCategoria(this TipoMovimiento tipo) =>
        tipo is TipoMovimiento.Ingreso or TipoMovimiento.Pago;
}
