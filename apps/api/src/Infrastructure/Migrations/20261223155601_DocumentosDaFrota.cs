using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Frota360.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DocumentosDaFrota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Documento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EmpresaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VeiculoId = table.Column<int>(type: "integer", nullable: true),
                    MotoristaId = table.Column<int>(type: "integer", nullable: true),
                    Descricao = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DataVencimento = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DataInclusao = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documento", x => x.Id);
                    table.CheckConstraint("CK_Documento_UmDono", "num_nonnulls(\"VeiculoId\", \"MotoristaId\") = 1");
                    table.ForeignKey(
                        name: "FK_Documento_Empresa_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "Empresa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_Usuario_MotoristaId",
                        column: x => x.MotoristaId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_Veiculo_VeiculoId",
                        column: x => x.VeiculoId,
                        principalTable: "Veiculo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Documento_EmpresaId_DataVencimento",
                table: "Documento",
                columns: new[] { "EmpresaId", "DataVencimento" });

            migrationBuilder.CreateIndex(
                name: "IX_Documento_EmpresaId_MotoristaId",
                table: "Documento",
                columns: new[] { "EmpresaId", "MotoristaId" },
                unique: true,
                filter: "\"Tipo\" = 'Cnh'");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_EmpresaId_VeiculoId",
                table: "Documento",
                columns: new[] { "EmpresaId", "VeiculoId" },
                unique: true,
                filter: "\"Tipo\" = 'Licenciamento'");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_MotoristaId",
                table: "Documento",
                column: "MotoristaId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_VeiculoId",
                table: "Documento",
                column: "VeiculoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Documento");
        }
    }
}
