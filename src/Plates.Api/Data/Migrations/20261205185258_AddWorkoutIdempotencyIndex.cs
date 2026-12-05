using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plates.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutIdempotencyIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workouts_ClientId",
                table: "Workouts");

            // xmin is a PostgreSQL system column: Npgsql generates no SQL for this operation (see the script), it only
            // records the concurrency token in the model.
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "ExerciseStates",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_ClientId_ClientWorkoutId",
                table: "Workouts",
                columns: new[] { "ClientId", "ClientWorkoutId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workouts_ClientId_ClientWorkoutId",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "ExerciseStates");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_ClientId",
                table: "Workouts",
                column: "ClientId");
        }
    }
}
