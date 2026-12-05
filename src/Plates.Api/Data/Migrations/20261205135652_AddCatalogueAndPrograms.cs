using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Plates.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogueAndPrograms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Exercises",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Exercises", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Programs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CoachId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Programs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Programs_AspNetUsers_CoachId",
                        column: x => x.CoachId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Programs_Gyms_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Gyms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramExercises",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProgramId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SchemeKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Parameters = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramExercises", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramExercises_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramExercises_Gyms_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Gyms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramExercises_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Exercises",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a01"), "Pritūpimas" },
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a02"), "Spaudimas gulint" },
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a03"), "Mirties trauka" },
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a04"), "Spaudimas stovint" },
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a05"), "Štangos trauka pasilenkus" },
                    { new Guid("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a06"), "Priekinis pritūpimas" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_Name",
                table: "Exercises",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramExercises_ExerciseId",
                table: "ProgramExercises",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramExercises_ProgramId_ExerciseId",
                table: "ProgramExercises",
                columns: new[] { "ProgramId", "ExerciseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramExercises_ProgramId_Position",
                table: "ProgramExercises",
                columns: new[] { "ProgramId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramExercises_TenantId",
                table: "ProgramExercises",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_CoachId",
                table: "Programs",
                column: "CoachId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_TenantId_CoachId",
                table: "Programs",
                columns: new[] { "TenantId", "CoachId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramExercises");

            migrationBuilder.DropTable(
                name: "Exercises");

            migrationBuilder.DropTable(
                name: "Programs");
        }
    }
}
