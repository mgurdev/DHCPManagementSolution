using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnhancedReservationEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientType",
                table: "Reservations",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "UnspecifiedClient");

            migrationBuilder.AddColumn<string>(
                name: "ConflictReasons",
                table: "Reservations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Reservations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsConflicted",
                table: "Reservations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastModifiedAt",
                table: "Reservations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastModifiedBy",
                table: "Reservations",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSeenAt",
                table: "Reservations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReservationType",
                table: "Reservations",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Dhcp");

            migrationBuilder.AddColumn<string>(
                name: "UserClass",
                table: "Reservations",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VendorClass",
                table: "Reservations",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_CreatedAt",
                table: "Reservations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_HostName",
                table: "Reservations",
                column: "HostName");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_IPAddress",
                table: "Reservations",
                column: "IPAddress");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_IsActive",
                table: "Reservations",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_LastSeenAt",
                table: "Reservations",
                column: "LastSeenAt");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_MACAddress",
                table: "Reservations",
                column: "MACAddress");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_ClientType",
                table: "Reservations",
                sql: "ClientType IN ('UnspecifiedClient', 'DhcpClient', 'BootpClient')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_ReservationType",
                table: "Reservations",
                sql: "ReservationType IN ('Dhcp', 'Bootp', 'Both')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_CreatedAt",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_HostName",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_IPAddress",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_IsActive",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_LastSeenAt",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_MACAddress",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_ClientType",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_ReservationType",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ClientType",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ConflictReasons",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "IsConflicted",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "LastModifiedAt",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "LastModifiedBy",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ReservationType",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "UserClass",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "VendorClass",
                table: "Reservations");
        }
    }
}
