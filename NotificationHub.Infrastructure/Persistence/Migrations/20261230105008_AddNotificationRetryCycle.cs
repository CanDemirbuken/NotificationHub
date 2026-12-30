using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NotificationHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationRetryCycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationAttempts_NotificationId_RetryCount",
                table: "NotificationAttempts");

            migrationBuilder.AddColumn<int>(
                name: "CurrentRetryCycle",
                table: "Notifications",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RetryCycle",
                table: "NotificationAttempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationAttempts_NotificationId_RetryCycle_RetryCount",
                table: "NotificationAttempts",
                columns: new[] { "NotificationId", "RetryCycle", "RetryCount" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationAttempts_NotificationId_RetryCycle_RetryCount",
                table: "NotificationAttempts");

            migrationBuilder.DropColumn(
                name: "CurrentRetryCycle",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "RetryCycle",
                table: "NotificationAttempts");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationAttempts_NotificationId_RetryCount",
                table: "NotificationAttempts",
                columns: new[] { "NotificationId", "RetryCount" },
                unique: true)
                .Annotation("SqlServer:Clustered", false);
        }
    }
}
