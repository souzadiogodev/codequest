using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CodeQuest.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarMapaConceitos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Aulas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlayerId = table.Column<int>(type: "integer", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    AbertaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EncerradaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aulas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Aulas_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Conceitos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlayerId = table.Column<int>(type: "integer", nullable: false),
                    TopicoId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "text", nullable: false),
                    NomeNormalizado = table.Column<string>(type: "text", nullable: false),
                    Situacao = table.Column<string>(type: "text", nullable: false),
                    Entendeu = table.Column<string>(type: "text", nullable: false),
                    Faltou = table.Column<string>(type: "text", nullable: false),
                    PrimeiroAcertoEm = table.Column<DateOnly>(type: "date", nullable: true),
                    RevisarEm = table.Column<DateOnly>(type: "date", nullable: true),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conceitos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conceitos_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Conceitos_Topicos_TopicoId",
                        column: x => x.TopicoId,
                        principalTable: "Topicos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosEstudo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConceitoId = table.Column<int>(type: "integer", nullable: false),
                    AulaId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Resultado = table.Column<string>(type: "text", nullable: false),
                    Resposta = table.Column<string>(type: "text", nullable: false),
                    Entendeu = table.Column<string>(type: "text", nullable: false),
                    Faltou = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosEstudo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistrosEstudo_Aulas_AulaId",
                        column: x => x.AulaId,
                        principalTable: "Aulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RegistrosEstudo_Conceitos_ConceitoId",
                        column: x => x.ConceitoId,
                        principalTable: "Conceitos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Aulas_PlayerId",
                table: "Aulas",
                column: "PlayerId",
                unique: true,
                filter: "\"EncerradaEm\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Aulas_PlayerId_Numero",
                table: "Aulas",
                columns: new[] { "PlayerId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Conceitos_PlayerId_TopicoId_NomeNormalizado",
                table: "Conceitos",
                columns: new[] { "PlayerId", "TopicoId", "NomeNormalizado" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Conceitos_TopicoId",
                table: "Conceitos",
                column: "TopicoId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosEstudo_AulaId",
                table: "RegistrosEstudo",
                column: "AulaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosEstudo_ConceitoId",
                table: "RegistrosEstudo",
                column: "ConceitoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosEstudo");

            migrationBuilder.DropTable(
                name: "Aulas");

            migrationBuilder.DropTable(
                name: "Conceitos");
        }
    }
}
