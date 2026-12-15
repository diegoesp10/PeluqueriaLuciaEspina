using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeluqueriaLucia.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class GaleriaDeResultados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrabajosGaleria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    ServicioId = table.Column<int>(type: "int", nullable: true),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    TituloEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Descripcion = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    DescripcionEn = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    NotaInterna = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Consentimiento = table.Column<bool>(type: "bit", nullable: false),
                    ConsentimientoEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NotaConsentimiento = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Publicado = table.Column<bool>(type: "bit", nullable: false),
                    PublicadoEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActualizadoEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrabajosGaleria", x => x.Id);
                    table.CheckConstraint("CK_TrabajosGaleria_PublicadoConConsentimiento", "[Publicado] = 0 OR [Consentimiento] = 1");
                    table.ForeignKey(
                        name: "FK_TrabajosGaleria_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrabajosGaleria_ServiciosGenericos_ServicioId",
                        column: x => x.ServicioId,
                        principalTable: "ServiciosGenericos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FotosGaleria",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrabajoId = table.Column<int>(type: "int", nullable: false),
                    Momento = table.Column<int>(type: "int", nullable: false),
                    Orden = table.Column<int>(type: "int", nullable: false),
                    Ancho = table.Column<int>(type: "int", nullable: false),
                    Alto = table.Column<int>(type: "int", nullable: false),
                    OcultaEnWeb = table.Column<bool>(type: "bit", nullable: false),
                    SubidaEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotosGaleria", x => x.Id);
                    table.CheckConstraint("CK_FotosGaleria_Medidas", "[Ancho] > 0 AND [Alto] > 0");
                    table.CheckConstraint("CK_FotosGaleria_Momento", "[Momento] IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_FotosGaleria_TrabajosGaleria_TrabajoId",
                        column: x => x.TrabajoId,
                        principalTable: "TrabajosGaleria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FotosGaleria_TrabajoId_Orden",
                table: "FotosGaleria",
                columns: new[] { "TrabajoId", "Orden" });

            migrationBuilder.CreateIndex(
                name: "IX_TrabajosGaleria_ClienteId_Fecha",
                table: "TrabajosGaleria",
                columns: new[] { "ClienteId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_TrabajosGaleria_Publicado_Fecha",
                table: "TrabajosGaleria",
                columns: new[] { "Publicado", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_TrabajosGaleria_ServicioId",
                table: "TrabajosGaleria",
                column: "ServicioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FotosGaleria");

            migrationBuilder.DropTable(
                name: "TrabajosGaleria");
        }
    }
}
