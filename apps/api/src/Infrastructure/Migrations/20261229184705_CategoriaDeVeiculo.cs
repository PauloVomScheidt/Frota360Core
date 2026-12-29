using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Frota360.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CategoriaDeVeiculo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoriaVeiculoId",
                table: "Veiculo",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoriaVeiculo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EmpresaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DataInclusao = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriaVeiculo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CategoriaVeiculo_Empresa_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "Empresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Veiculo_CategoriaVeiculoId",
                table: "Veiculo",
                column: "CategoriaVeiculoId");

            migrationBuilder.CreateIndex(
                name: "IX_CategoriaVeiculo_EmpresaId_Nome",
                table: "CategoriaVeiculo",
                columns: new[] { "EmpresaId", "Nome" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Veiculo_CategoriaVeiculo_CategoriaVeiculoId",
                table: "Veiculo",
                column: "CategoriaVeiculoId",
                principalTable: "CategoriaVeiculo",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Empresa nova recebe a lista pelo BackofficeService; esta cobre as que já existem.
            migrationBuilder.Sql("""
                INSERT INTO "CategoriaVeiculo" ("EmpresaId", "Nome", "Ativo", "DataInclusao")
                SELECT e."Id", c.nome, true, CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'
                FROM "Empresa" e
                CROSS JOIN (VALUES ('Moto'), ('Carro'), ('Picape e utilitário leve'), ('Van e furgão'),
                                   ('Caminhão leve ou médio'), ('Caminhão pesado')) AS c(nome);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Veiculo_CategoriaVeiculo_CategoriaVeiculoId",
                table: "Veiculo");

            migrationBuilder.DropTable(
                name: "CategoriaVeiculo");

            migrationBuilder.DropIndex(
                name: "IX_Veiculo_CategoriaVeiculoId",
                table: "Veiculo");

            migrationBuilder.DropColumn(
                name: "CategoriaVeiculoId",
                table: "Veiculo");
        }
    }
}
