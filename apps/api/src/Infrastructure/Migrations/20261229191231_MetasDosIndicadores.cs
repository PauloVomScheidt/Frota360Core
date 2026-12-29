using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Frota360.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MetasDosIndicadores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MetaCustoPorKm",
                table: "Empresa",
                type: "integer",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<int>(
                name: "MetaKmSemRota",
                table: "Empresa",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "MetaPrecoDoCombustivel",
                table: "Empresa",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "MetaUsoDaFrota",
                table: "Empresa",
                type: "integer",
                nullable: false,
                defaultValue: 70);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MetaCustoPorKm",
                table: "Empresa");

            migrationBuilder.DropColumn(
                name: "MetaKmSemRota",
                table: "Empresa");

            migrationBuilder.DropColumn(
                name: "MetaPrecoDoCombustivel",
                table: "Empresa");

            migrationBuilder.DropColumn(
                name: "MetaUsoDaFrota",
                table: "Empresa");
        }
    }
}
