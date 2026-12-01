using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeluqueriaLucia.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class NumeracionSorteosDosCifras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ParticipantesSorteos_Numero",
                table: "ParticipantesSorteos");

            migrationBuilder.AddColumn<bool>(
                name: "DosCifras",
                table: "Sorteos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParticipantesSorteos_Numero",
                table: "ParticipantesSorteos",
                sql: "[Numero] BETWEEN 0 AND 99999");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ParticipantesSorteos_Numero",
                table: "ParticipantesSorteos");

            migrationBuilder.DropColumn(
                name: "DosCifras",
                table: "Sorteos");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParticipantesSorteos_Numero",
                table: "ParticipantesSorteos",
                sql: "[Numero] BETWEEN 1 AND 99999");
        }
    }
}
