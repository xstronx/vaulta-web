using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AhorroPersonal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuarios", x => x.id);
                    table.CheckConstraint("ck_usuarios_email_minusculas", "email = lower(email)");
                    table.CheckConstraint("ck_usuarios_nombre_no_vacio", "length(trim(nombre)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "categorias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorias", x => x.id);
                    table.CheckConstraint("ck_categorias_nombre_no_vacio", "length(trim(nombre)) > 0");
                    table.CheckConstraint("ck_categorias_tipo_valido", "tipo IN ('Ingreso', 'Pago')");
                    table.ForeignKey(
                        name: "fk_categorias_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cuentas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    saldo_inicial = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    saldo_actual = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    archivada = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuentas", x => x.id);
                    table.CheckConstraint("ck_cuentas_moneda_iso", "moneda ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_cuentas_nombre_no_vacio", "length(trim(nombre)) > 0");
                    table.CheckConstraint("ck_cuentas_saldo_actual_no_negativo", "saldo_actual >= 0");
                    table.CheckConstraint("ck_cuentas_saldo_inicial_no_negativo", "saldo_inicial >= 0");
                    table.ForeignKey(
                        name: "fk_cuentas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "metas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    monto_objetivo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fecha_limite = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_metas", x => x.id);
                    table.CheckConstraint("ck_metas_monto_objetivo_positivo", "monto_objetivo > 0");
                    table.CheckConstraint("ck_metas_nombre_no_vacio", "length(trim(nombre)) > 0");
                    table.ForeignKey(
                        name: "fk_metas_cuentas_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "movimientos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: true),
                    descripcion = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    contraparte = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    referencia = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fecha_registro = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_movimientos", x => x.id);
                    table.CheckConstraint("ck_movimientos_categoria_segun_tipo", "(tipo IN ('Ingreso', 'Pago') AND categoria_id IS NOT NULL) OR (tipo IN ('Deposito', 'Retiro') AND categoria_id IS NULL)");
                    table.CheckConstraint("ck_movimientos_monto_positivo", "monto > 0");
                    table.CheckConstraint("ck_movimientos_tipo_valido", "tipo IN ('Deposito', 'Retiro', 'Ingreso', 'Pago')");
                    table.ForeignKey(
                        name: "fk_movimientos_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_movimientos_cuentas_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "nombre", "tipo", "usuario_id" },
                values: new object[,]
                {
                    { new Guid("01940000-0000-7000-8000-000000000001"), "Luz", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000002"), "Agua", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000003"), "Gas", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000004"), "Internet", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000005"), "Teléfono", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000006"), "Alquiler", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000007"), "Otros", "Pago", null },
                    { new Guid("01940000-0000-7000-8000-000000000101"), "Sueldo", "Ingreso", null },
                    { new Guid("01940000-0000-7000-8000-000000000102"), "Trabajo extra", "Ingreso", null },
                    { new Guid("01940000-0000-7000-8000-000000000103"), "Ventas", "Ingreso", null },
                    { new Guid("01940000-0000-7000-8000-000000000104"), "Otros", "Ingreso", null }
                });

            migrationBuilder.CreateIndex(
                name: "ix_categorias_usuario_id_tipo_nombre",
                table: "categorias",
                columns: new[] { "usuario_id", "tipo", "nombre" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_cuentas_usuario_id",
                table: "cuentas",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_metas_cuenta_id",
                table: "metas",
                column: "cuenta_id");

            migrationBuilder.CreateIndex(
                name: "ix_metas_usuario_id",
                table: "metas",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_categoria_id",
                table: "movimientos",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_cuenta_id_fecha",
                table: "movimientos",
                columns: new[] { "cuenta_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_email",
                table: "usuarios",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "metas");

            migrationBuilder.DropTable(
                name: "movimientos");

            migrationBuilder.DropTable(
                name: "categorias");

            migrationBuilder.DropTable(
                name: "cuentas");

            migrationBuilder.DropTable(
                name: "usuarios");
        }
    }
}
