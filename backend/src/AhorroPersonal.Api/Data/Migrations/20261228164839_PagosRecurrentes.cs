using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AhorroPersonal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PagosRecurrentes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pagos_recurrentes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    dia_vencimiento = table.Column<int>(type: "integer", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pagos_recurrentes", x => x.id);
                    table.CheckConstraint("ck_pagos_recurrentes_dia_valido", "dia_vencimiento BETWEEN 1 AND 31");
                    table.CheckConstraint("ck_pagos_recurrentes_monto_positivo", "monto > 0");
                    table.ForeignKey(
                        name: "fk_pagos_recurrentes_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pagos_recurrentes_cuentas_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pagos_recurrentes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vencimientos_pagos_recurrentes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pago_recurrente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    anio = table.Column<int>(type: "integer", nullable: false),
                    mes = table.Column<int>(type: "integer", nullable: false),
                    fecha_vencimiento = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    movimiento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fecha_pago = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vencimientos_pagos_recurrentes", x => x.id);
                    table.CheckConstraint("ck_vencimientos_pagos_recurrentes_estado_valido", "estado IN ('Pendiente', 'Procesando', 'Pagado', 'Cancelado')");
                    table.CheckConstraint("ck_vencimientos_pagos_recurrentes_mes_valido", "mes BETWEEN 1 AND 12");
                    table.CheckConstraint("ck_vencimientos_pagos_recurrentes_monto_positivo", "monto > 0");
                    table.ForeignKey(
                        name: "fk_vencimientos_pagos_recurrentes_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vencimientos_pagos_recurrentes_cuentas_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vencimientos_pagos_recurrentes_movimientos_movimiento_id",
                        column: x => x.movimiento_id,
                        principalTable: "movimientos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vencimientos_pagos_recurrentes_pagos_recurrentes_pago_recur",
                        column: x => x.pago_recurrente_id,
                        principalTable: "pagos_recurrentes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pagos_recurrentes_categoria_id",
                table: "pagos_recurrentes",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_pagos_recurrentes_cuenta_id",
                table: "pagos_recurrentes",
                column: "cuenta_id");

            migrationBuilder.CreateIndex(
                name: "ix_pagos_recurrentes_usuario_id",
                table: "pagos_recurrentes",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_pagos_recurrentes_usuario_id_activa",
                table: "pagos_recurrentes",
                columns: new[] { "usuario_id", "activa" });

            migrationBuilder.CreateIndex(
                name: "ix_vencimientos_pagos_recurrentes_categoria_id",
                table: "vencimientos_pagos_recurrentes",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_vencimientos_pagos_recurrentes_cuenta_id_fecha_vencimiento",
                table: "vencimientos_pagos_recurrentes",
                columns: new[] { "cuenta_id", "fecha_vencimiento" });

            migrationBuilder.CreateIndex(
                name: "ix_vencimientos_pagos_recurrentes_movimiento_id",
                table: "vencimientos_pagos_recurrentes",
                column: "movimiento_id");

            migrationBuilder.CreateIndex(
                name: "ix_vencimientos_pagos_recurrentes_pago_recurrente_id_anio_mes",
                table: "vencimientos_pagos_recurrentes",
                columns: new[] { "pago_recurrente_id", "anio", "mes" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vencimientos_pagos_recurrentes");

            migrationBuilder.DropTable(
                name: "pagos_recurrentes");
        }
    }
}
