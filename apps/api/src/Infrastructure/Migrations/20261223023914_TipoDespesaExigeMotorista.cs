using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Frota360.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TipoDespesaExigeMotorista : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ExigeMotorista",
                table: "TipoDespesa",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Só o tipo semeado pelo sistema: os criados pela empresa ficam a critério dela.
            migrationBuilder.Sql(
                """UPDATE "TipoDespesa" SET "ExigeMotorista" = TRUE WHERE "Nome" = 'Multa de trânsito';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExigeMotorista",
                table: "TipoDespesa");
        }
    }
}
