using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Frota360.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RotaAbertaUnica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Rota_EmpresaId_CodigoMotorista",
                table: "Rota",
                columns: new[] { "EmpresaId", "CodigoMotorista" },
                unique: true,
                filter: "\"Ativo\" AND \"DataFim\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Rota_EmpresaId_CodigoVeiculo",
                table: "Rota",
                columns: new[] { "EmpresaId", "CodigoVeiculo" },
                unique: true,
                filter: "\"Ativo\" AND \"DataFim\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Rota_EmpresaId_CodigoMotorista",
                table: "Rota");

            migrationBuilder.DropIndex(
                name: "IX_Rota_EmpresaId_CodigoVeiculo",
                table: "Rota");
        }
    }
}
