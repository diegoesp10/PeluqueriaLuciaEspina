using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeluqueriaLucia.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AvisosDeConfirmacionAlSalon : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AjustesAvisoConfirmaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false),
                    Correo = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    ActualizadoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AjustesAvisoConfirmaciones", x => x.Id);
                    table.CheckConstraint("CK_AjustesAvisoConfirmaciones_Unico", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "AvisosSalon",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Destinatario = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcesadoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosSalon", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvisosSalon_ReservasCitas_ReservaId",
                        column: x => x.ReservaId,
                        principalTable: "ReservasCitas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvisosSalon_Estado_CreadoUtc",
                table: "AvisosSalon",
                columns: new[] { "Estado", "CreadoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AvisosSalon_ReservaId",
                table: "AvisosSalon",
                column: "ReservaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AjustesAvisoConfirmaciones");

            migrationBuilder.DropTable(
                name: "AvisosSalon");
        }
    }
}
