using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Movimientos;

public enum EstadoRegistro
{
    Registrado,
    CuentaNoEncontrada,
    CuentaArchivada,
    SaldoInsuficiente,
}

public record ResultadoRegistro(EstadoRegistro Estado, Movimiento? Movimiento = null, decimal SaldoActual = 0m);

/// <summary>
/// Registra movimientos y actualiza el saldo de la cuenta en la misma transacción (decisión 2.4).
/// Lo usan los depósitos y retiros (Fase 5) y los ingresos y pagos (Fase 6).
/// </summary>
public class ServicioMovimientos(AppDbContext db)
{
    /// <summary>Margen para relojes de cliente un poco adelantados al validar que la fecha no sea futura.</summary>
    public static readonly TimeSpan ToleranciaFechaFutura = TimeSpan.FromMinutes(5);

    public static bool EsFutura(DateTimeOffset fecha, DateTimeOffset ahora) => fecha > ahora + ToleranciaFechaFutura;

    public async Task<ResultadoRegistro> Registrar(Guid usuarioId, Movimiento movimiento, CancellationToken ct)
    {
        var delta = movimiento.Tipo.SumaAlSaldo() ? movimiento.Monto : -movimiento.Monto;

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        // UPDATE atómico y condicional. Si dos retiros llegan a la vez, PostgreSQL bloquea la fila
        // y vuelve a evaluar el WHERE para el segundo con el saldo ya descontado: nunca queda negativo.
        var filas = await db.Cuentas
            .Where(c => c.Id == movimiento.CuentaId
                        && c.UsuarioId == usuarioId
                        && !c.Archivada
                        && c.SaldoActual + delta >= 0)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.SaldoActual, c => c.SaldoActual + delta), ct);

        if (filas == 0)
        {
            await transaccion.RollbackAsync(ct);
            return new ResultadoRegistro(await DiagnosticarRechazo(usuarioId, movimiento.CuentaId, ct));
        }

        db.Movimientos.Add(movimiento);
        await db.SaveChangesAsync(ct);

        var saldoActual = await db.Cuentas
            .Where(c => c.Id == movimiento.CuentaId)
            .Select(c => c.SaldoActual)
            .SingleAsync(ct);

        await transaccion.CommitAsync(ct);
        return new ResultadoRegistro(EstadoRegistro.Registrado, movimiento, saldoActual);
    }

    /// <summary>Explica por qué el UPDATE no afectó ninguna fila.</summary>
    private async Task<EstadoRegistro> DiagnosticarRechazo(Guid usuarioId, Guid cuentaId, CancellationToken ct)
    {
        var cuenta = await db.Cuentas
            .AsNoTracking()
            .Where(c => c.Id == cuentaId && c.UsuarioId == usuarioId)
            .Select(c => new { c.Archivada })
            .SingleOrDefaultAsync(ct);

        return cuenta switch
        {
            null => EstadoRegistro.CuentaNoEncontrada,
            { Archivada: true } => EstadoRegistro.CuentaArchivada,
            _ => EstadoRegistro.SaldoInsuficiente,
        };
    }
}
