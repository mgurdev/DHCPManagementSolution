using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMissingScopeColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DefaultGateway",
                table: "Scopes",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DnsServer1",
                table: "Scopes",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DnsServer2",
                table: "Scopes",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LeaseDuration",
                table: "Scopes",
                type: "int",
                nullable: false,
                defaultValue: 8,
                comment: "Lease duration in days");

            migrationBuilder.AddColumn<string>(
                name: "ScopeState",
                table: "Scopes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Scopes_IsEnabled",
                table: "Scopes",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_Scopes_LastSyncAt",
                table: "Scopes",
                column: "LastSyncAt");

            migrationBuilder.CreateIndex(
                name: "IX_Scopes_ScopeState",
                table: "Scopes",
                column: "ScopeState");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Scopes_LeaseDuration",
                table: "Scopes",
                sql: "LeaseDuration >= 1 AND LeaseDuration <= 999");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Scopes_IsEnabled",
                table: "Scopes");

            migrationBuilder.DropIndex(
                name: "IX_Scopes_LastSyncAt",
                table: "Scopes");

            migrationBuilder.DropIndex(
                name: "IX_Scopes_ScopeState",
                table: "Scopes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Scopes_LeaseDuration",
                table: "Scopes");

            migrationBuilder.DropColumn(
                name: "DefaultGateway",
                table: "Scopes");

            migrationBuilder.DropColumn(
                name: "DnsServer1",
                table: "Scopes");

            migrationBuilder.DropColumn(
                name: "DnsServer2",
                table: "Scopes");

            migrationBuilder.DropColumn(
                name: "LeaseDuration",
                table: "Scopes");

            migrationBuilder.DropColumn(
                name: "ScopeState",
                table: "Scopes");
        }
    }
}
