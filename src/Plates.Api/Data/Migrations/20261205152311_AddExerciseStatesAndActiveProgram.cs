using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plates.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExerciseStatesAndActiveProgram : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActiveProgramId",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExerciseStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Target = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    Record = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    SchemeState = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExerciseStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExerciseStates_AspNetUsers_ClientId",
                        column: x => x.ClientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExerciseStates_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExerciseStates_Gyms_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Gyms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ActiveProgramId",
                table: "AspNetUsers",
                column: "ActiveProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseStates_ClientId_ExerciseId",
                table: "ExerciseStates",
                columns: new[] { "ClientId", "ExerciseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseStates_ExerciseId",
                table: "ExerciseStates",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseStates_TenantId",
                table: "ExerciseStates",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Programs_ActiveProgramId",
                table: "AspNetUsers",
                column: "ActiveProgramId",
                principalTable: "Programs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Programs_ActiveProgramId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "ExerciseStates");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_ActiveProgramId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ActiveProgramId",
                table: "AspNetUsers");
        }
    }
}
