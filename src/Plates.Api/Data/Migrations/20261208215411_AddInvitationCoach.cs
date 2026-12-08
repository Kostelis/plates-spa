using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plates.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInvitationCoach : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CoachId",
                table: "Invitations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invitations_CoachId",
                table: "Invitations",
                column: "CoachId");

            migrationBuilder.AddForeignKey(
                name: "FK_Invitations_AspNetUsers_CoachId",
                table: "Invitations",
                column: "CoachId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invitations_AspNetUsers_CoachId",
                table: "Invitations");

            migrationBuilder.DropIndex(
                name: "IX_Invitations_CoachId",
                table: "Invitations");

            migrationBuilder.DropColumn(
                name: "CoachId",
                table: "Invitations");
        }
    }
}
