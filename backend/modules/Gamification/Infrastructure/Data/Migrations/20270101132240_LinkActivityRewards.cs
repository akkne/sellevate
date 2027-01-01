using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Gamification.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class LinkActivityRewards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ActivityId",
            schema: "gamification",
            table: "UserXpRecords",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "StreakDate",
            schema: "gamification",
            table: "UserXpRecords",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "StreakDayCount",
            schema: "gamification",
            table: "UserXpRecords",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ActivityId",
            schema: "gamification",
            table: "UserAchievements",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserXpRecords_ActivityId",
            schema: "gamification",
            table: "UserXpRecords",
            column: "ActivityId",
            filter: "\"ActivityId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserAchievements_ActivityId",
            schema: "gamification",
            table: "UserAchievements",
            column: "ActivityId",
            filter: "\"ActivityId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CompletedActivities_CompletedAt_Id",
            schema: "gamification",
            table: "CompletedActivities",
            columns: new[] { "CompletedAt", "Id" });

        migrationBuilder.AddForeignKey(
            name: "FK_UserAchievements_CompletedActivities_ActivityId",
            schema: "gamification",
            table: "UserAchievements",
            column: "ActivityId",
            principalSchema: "gamification",
            principalTable: "CompletedActivities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_UserXpRecords_CompletedActivities_ActivityId",
            schema: "gamification",
            table: "UserXpRecords",
            column: "ActivityId",
            principalSchema: "gamification",
            principalTable: "CompletedActivities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
