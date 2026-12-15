using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeluqueriaLucia.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class BonosDeServicios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BonoClienteId",
                table: "ServiciosGenericosRealizados",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsBono",
                table: "ServiciosGenericos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ServiciosBono",
                table: "ServiciosGenericos",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BonosClientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    BonoId = table.Column<int>(type: "int", nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Precio = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FechaAlta = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VisitaId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BonosClientes", x => x.Id);
                    table.CheckConstraint("CK_BonosClientes_Precio", "[Precio] > 0");
                    table.ForeignKey(
                        name: "FK_BonosClientes_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BonosClientes_ServiciosClientes_VisitaId",
                        column: x => x.VisitaId,
                        principalTable: "ServiciosClientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BonosClientes_ServiciosGenericos_BonoId",
                        column: x => x.BonoId,
                        principalTable: "ServiciosGenericos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiciosDeBonos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BonoId = table.Column<int>(type: "int", nullable: false),
                    ServicioId = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiciosDeBonos", x => x.Id);
                    table.CheckConstraint("CK_ServiciosDeBonos_Cantidad", "[Cantidad] BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_ServiciosDeBonos_ServiciosGenericos_BonoId",
                        column: x => x.BonoId,
                        principalTable: "ServiciosGenericos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServiciosDeBonos_ServiciosGenericos_ServicioId",
                        column: x => x.ServicioId,
                        principalTable: "ServiciosGenericos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiciosBonosClientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BonoClienteId = table.Column<int>(type: "int", nullable: false),
                    ServicioId = table.Column<int>(type: "int", nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiciosBonosClientes", x => x.Id);
                    table.CheckConstraint("CK_ServiciosBonosClientes_Cantidad", "[Cantidad] BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_ServiciosBonosClientes_BonosClientes_BonoClienteId",
                        column: x => x.BonoClienteId,
                        principalTable: "BonosClientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServiciosBonosClientes_ServiciosGenericos_ServicioId",
                        column: x => x.ServicioId,
                        principalTable: "ServiciosGenericos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosGenericosRealizados_BonoClienteId",
                table: "ServiciosGenericosRealizados",
                column: "BonoClienteId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiciosGenericosRealizados_ConBonoGratis",
                table: "ServiciosGenericosRealizados",
                sql: "[BonoClienteId] IS NULL OR [PrecioAplicado] = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiciosGenericos_BonoSinPublicar",
                table: "ServiciosGenericos",
                sql: "[EsBono] = 0 OR [Publicado] = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiciosGenericos_ServiciosBono",
                table: "ServiciosGenericos",
                sql: "([EsBono] = 0 AND [ServiciosBono] IS NULL) OR ([EsBono] = 1 AND [ServiciosBono] BETWEEN 1 AND 100)");

            migrationBuilder.CreateIndex(
                name: "IX_BonosClientes_BonoId",
                table: "BonosClientes",
                column: "BonoId");

            migrationBuilder.CreateIndex(
                name: "IX_BonosClientes_ClienteId",
                table: "BonosClientes",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_BonosClientes_VisitaId",
                table: "BonosClientes",
                column: "VisitaId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosBonosClientes_BonoClienteId",
                table: "ServiciosBonosClientes",
                column: "BonoClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosBonosClientes_ServicioId",
                table: "ServiciosBonosClientes",
                column: "ServicioId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosDeBonos_BonoId_ServicioId",
                table: "ServiciosDeBonos",
                columns: new[] { "BonoId", "ServicioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosDeBonos_ServicioId",
                table: "ServiciosDeBonos",
                column: "ServicioId");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiciosGenericosRealizados_BonosClientes_BonoClienteId",
                table: "ServiciosGenericosRealizados",
                column: "BonoClienteId",
                principalTable: "BonosClientes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiciosGenericosRealizados_BonosClientes_BonoClienteId",
                table: "ServiciosGenericosRealizados");

            migrationBuilder.DropTable(
                name: "ServiciosBonosClientes");

            migrationBuilder.DropTable(
                name: "ServiciosDeBonos");

            migrationBuilder.DropTable(
                name: "BonosClientes");

            migrationBuilder.DropIndex(
                name: "IX_ServiciosGenericosRealizados_BonoClienteId",
                table: "ServiciosGenericosRealizados");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiciosGenericosRealizados_ConBonoGratis",
                table: "ServiciosGenericosRealizados");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiciosGenericos_BonoSinPublicar",
                table: "ServiciosGenericos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiciosGenericos_ServiciosBono",
                table: "ServiciosGenericos");

            migrationBuilder.DropColumn(
                name: "BonoClienteId",
                table: "ServiciosGenericosRealizados");

            migrationBuilder.DropColumn(
                name: "EsBono",
                table: "ServiciosGenericos");

            migrationBuilder.DropColumn(
                name: "ServiciosBono",
                table: "ServiciosGenericos");
        }
    }
}
