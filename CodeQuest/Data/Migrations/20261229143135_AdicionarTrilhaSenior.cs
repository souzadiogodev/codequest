using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CodeQuest.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarTrilhaSenior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ArquivadoPeloSeeder",
                table: "Topicos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DoCurriculo",
                table: "Topicos",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EstudadoEm",
                table: "Topicos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Ordem",
                table: "Topicos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "Arquivado",
                table: "Modulos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EmFoco",
                table: "Modulos",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArquivadoPeloSeeder",
                table: "Topicos");

            migrationBuilder.DropColumn(
                name: "DoCurriculo",
                table: "Topicos");

            migrationBuilder.DropColumn(
                name: "EstudadoEm",
                table: "Topicos");

            migrationBuilder.DropColumn(
                name: "Ordem",
                table: "Topicos");

            migrationBuilder.DropColumn(
                name: "Arquivado",
                table: "Modulos");

            migrationBuilder.DropColumn(
                name: "EmFoco",
                table: "Modulos");
        }
    }
}
