using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace KHelpDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Security2FAAndEncryptedChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MensagensDiretas_ConversasDiretas_ConversaDiretaId",
                table: "MensagensDiretas");

            migrationBuilder.DropForeignKey(
                name: "FK_MensagensDiretas_Usuarios_RemetenteId",
                table: "MensagensDiretas");

            migrationBuilder.DropIndex(
                name: "IX_MensagensDiretas_ConversaDiretaId",
                table: "MensagensDiretas");

            migrationBuilder.DropColumn(
                name: "ConversaDiretaId",
                table: "MensagensDiretas");

            migrationBuilder.DropColumn(
                name: "CriadaEm",
                table: "ConversasDiretas");

            migrationBuilder.DropColumn(
                name: "FechadoEm",
                table: "Chamados");

            migrationBuilder.RenameColumn(
                name: "SlaPausadoEm",
                table: "Chamados",
                newName: "PausadoDesde");

            migrationBuilder.AddColumn<string>(
                name: "ChaveSecreta2FA",
                table: "Usuarios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DoisFatoresAtivo",
                table: "Usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ExigeTrocaSenha",
                table: "Usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Excluida",
                table: "MensagensDiretas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExcluidaEm",
                table: "MensagensDiretas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "Numero",
                table: "Chamados",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer")
                .OldAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

            migrationBuilder.CreateIndex(
                name: "IX_MensagensDiretas_ConversaId",
                table: "MensagensDiretas",
                column: "ConversaId");

            migrationBuilder.AddForeignKey(
                name: "FK_MensagensDiretas_ConversasDiretas_ConversaId",
                table: "MensagensDiretas",
                column: "ConversaId",
                principalTable: "ConversasDiretas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MensagensDiretas_Usuarios_RemetenteId",
                table: "MensagensDiretas",
                column: "RemetenteId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MensagensDiretas_ConversasDiretas_ConversaId",
                table: "MensagensDiretas");

            migrationBuilder.DropForeignKey(
                name: "FK_MensagensDiretas_Usuarios_RemetenteId",
                table: "MensagensDiretas");

            migrationBuilder.DropIndex(
                name: "IX_MensagensDiretas_ConversaId",
                table: "MensagensDiretas");

            migrationBuilder.DropColumn(
                name: "ChaveSecreta2FA",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "DoisFatoresAtivo",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "ExigeTrocaSenha",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Excluida",
                table: "MensagensDiretas");

            migrationBuilder.DropColumn(
                name: "ExcluidaEm",
                table: "MensagensDiretas");

            migrationBuilder.RenameColumn(
                name: "PausadoDesde",
                table: "Chamados",
                newName: "SlaPausadoEm");

            migrationBuilder.AddColumn<Guid>(
                name: "ConversaDiretaId",
                table: "MensagensDiretas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadaEm",
                table: "ConversasDiretas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<int>(
                name: "Numero",
                table: "Chamados",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer")
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechadoEm",
                table: "Chamados",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MensagensDiretas_ConversaDiretaId",
                table: "MensagensDiretas",
                column: "ConversaDiretaId");

            migrationBuilder.AddForeignKey(
                name: "FK_MensagensDiretas_ConversasDiretas_ConversaDiretaId",
                table: "MensagensDiretas",
                column: "ConversaDiretaId",
                principalTable: "ConversasDiretas",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_MensagensDiretas_Usuarios_RemetenteId",
                table: "MensagensDiretas",
                column: "RemetenteId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
