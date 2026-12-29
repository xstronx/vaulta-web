using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.PagosRecurrentes;

public enum EstadoConfirmacionPagoRecurrente
{
    Pagado,
    NoEncontrado,
    YaPagado,
    NoPendiente,
    CuentaNoEncontrada,
    CuentaArchivada,
    SaldoInsuficiente,
}

public record ResultadoConfirmacionPagoRecurrente(EstadoConfirmacionPagoRecurrente Estado, decimal SaldoActual = 0);

/// <summary>Genera vencimientos idempotentes y confirma pagos con saldo y movimiento atómicos.</summary>
public class ServicioPagosRecurrentes(AppDbContext db, TimeProvider reloj)
{
    public async Task AsegurarOcurrenciasDelMes(Guid usuarioId, int anio, int mes, CancellationToken ct)
    {
        var plantillas = await db.PagosRecurrentes.AsNoTracking()
            .Where(p => p.UsuarioId == usuarioId && p.Activa)
            .Select(p => new { p.Id, p.CuentaId, p.CategoriaId, p.Monto, p.DiaVencimiento })
            .ToListAsync(ct);
        if (plantillas.Count == 0) return;

        var ultimoDia = DateTime.DaysInMonth(anio, mes);
        var fechaCreacion = reloj.GetUtcNow();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        foreach (var plantilla in plantillas)
        {
            var fecha = new DateOnly(anio, mes, Math.Min(plantilla.DiaVencimiento, ultimoDia));
            // La restricción única por plantilla/año/mes hace segura la generación concurrente.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO vencimientos_pagos_recurrentes
                    (id, pago_recurrente_id, cuenta_id, categoria_id, monto, anio, mes, fecha_vencimiento, estado, fecha_creacion)
                VALUES
                    ({Guid.CreateVersion7()}, {plantilla.Id}, {plantilla.CuentaId}, {plantilla.CategoriaId}, {plantilla.Monto},
                     {anio}, {mes}, {fecha}, {EstadoVencimientoPago.Pendiente.ToString()}, {fechaCreacion})
                ON CONFLICT (pago_recurrente_id, anio, mes) DO NOTHING
                """, ct);
        }
        await transaccion.CommitAsync(ct);
    }

    public async Task<ResultadoConfirmacionPagoRecurrente> Confirmar(Guid usuarioId, Guid vencimientoId, CancellationToken ct)
    {
        var vencimiento = await db.VencimientosPagosRecurrentes.AsNoTracking()
            .Where(v => v.Id == vencimientoId && v.PagoRecurrente!.UsuarioId == usuarioId)
            .Select(v => new { v.Estado, v.CuentaId, v.CategoriaId, v.Monto, v.FechaVencimiento })
            .SingleOrDefaultAsync(ct);
        if (vencimiento is null) return new(EstadoConfirmacionPagoRecurrente.NoEncontrado);
        if (vencimiento.Estado == EstadoVencimientoPago.Pagado) return new(EstadoConfirmacionPagoRecurrente.YaPagado);
        if (vencimiento.Estado != EstadoVencimientoPago.Pendiente) return new(EstadoConfirmacionPagoRecurrente.NoPendiente);

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = reloj.GetUtcNow();
        var reclamada = await db.VencimientosPagosRecurrentes
            .Where(v => v.Id == vencimientoId && v.Estado == EstadoVencimientoPago.Pendiente
                && v.PagoRecurrente!.UsuarioId == usuarioId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(v => v.Estado, EstadoVencimientoPago.Procesando)
                .SetProperty(v => v.FechaPago, ahora), ct);
        if (reclamada == 0)
        {
            await transaccion.RollbackAsync(ct);
            var existe = await db.VencimientosPagosRecurrentes.AnyAsync(v => v.Id == vencimientoId
                && v.PagoRecurrente!.UsuarioId == usuarioId, ct);
            if (!existe) return new(EstadoConfirmacionPagoRecurrente.NoEncontrado);
            var estado = await db.VencimientosPagosRecurrentes.Where(v => v.Id == vencimientoId)
                .Select(v => v.Estado).SingleAsync(ct);
            return new(estado == EstadoVencimientoPago.Pagado
                ? EstadoConfirmacionPagoRecurrente.YaPagado
                : EstadoConfirmacionPagoRecurrente.NoPendiente);
        }

        var filas = await db.Cuentas.Where(c => c.Id == vencimiento.CuentaId && c.UsuarioId == usuarioId
                && !c.Archivada && c.SaldoActual >= vencimiento.Monto)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.SaldoActual, c => c.SaldoActual - vencimiento.Monto), ct);
        if (filas == 0)
        {
            await transaccion.RollbackAsync(ct);
            return new(await DiagnosticarCuenta(usuarioId, vencimiento.CuentaId, ct));
        }

        var movimiento = new Movimiento
        {
            Id = Guid.CreateVersion7(),
            CuentaId = vencimiento.CuentaId,
            CategoriaId = vencimiento.CategoriaId,
            Tipo = TipoMovimiento.Pago,
            Monto = vencimiento.Monto,
            Fecha = ahora,
            Descripcion = "Pago recurrente",
        };
        db.Movimientos.Add(movimiento);
        await db.SaveChangesAsync(ct);

        await db.VencimientosPagosRecurrentes.Where(v => v.Id == vencimientoId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(v => v.Estado, EstadoVencimientoPago.Pagado)
                .SetProperty(v => v.MovimientoId, movimiento.Id)
                .SetProperty(v => v.FechaPago, ahora), ct);
        var saldoActual = await db.Cuentas.Where(c => c.Id == vencimiento.CuentaId)
            .Select(c => c.SaldoActual).SingleAsync(ct);
        await transaccion.CommitAsync(ct);
        return new(EstadoConfirmacionPagoRecurrente.Pagado, saldoActual);
    }

    public async Task<bool> Cancelar(Guid usuarioId, Guid vencimientoId, CancellationToken ct)
    {
        var filas = await db.VencimientosPagosRecurrentes
            .Where(v => v.Id == vencimientoId && v.Estado == EstadoVencimientoPago.Pendiente
                && v.PagoRecurrente!.UsuarioId == usuarioId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Estado, EstadoVencimientoPago.Cancelado), ct);
        return filas > 0;
    }

    private async Task<EstadoConfirmacionPagoRecurrente> DiagnosticarCuenta(Guid usuarioId, Guid cuentaId, CancellationToken ct)
    {
        var cuenta = await db.Cuentas.AsNoTracking().Where(c => c.Id == cuentaId && c.UsuarioId == usuarioId)
            .Select(c => new { c.Archivada }).SingleOrDefaultAsync(ct);
        return cuenta switch
        {
            null => EstadoConfirmacionPagoRecurrente.CuentaNoEncontrada,
            { Archivada: true } => EstadoConfirmacionPagoRecurrente.CuentaArchivada,
            _ => EstadoConfirmacionPagoRecurrente.SaldoInsuficiente,
        };
    }
}
