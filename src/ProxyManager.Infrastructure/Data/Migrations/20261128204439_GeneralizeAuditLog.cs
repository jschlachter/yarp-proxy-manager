using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProxyManager.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class GeneralizeAuditLog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "proxy_host_id",
            table: "audit_log_entries",
            newName: "resource_id");

        migrationBuilder.AddColumn<string>(
            name: "actor_name",
            table: "audit_log_entries",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "resource_name",
            table: "audit_log_entries",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "resource_type",
            table: "audit_log_entries",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "ProxyHost");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "actor_name",
            table: "audit_log_entries");

        migrationBuilder.DropColumn(
            name: "resource_name",
            table: "audit_log_entries");

        migrationBuilder.DropColumn(
            name: "resource_type",
            table: "audit_log_entries");

        migrationBuilder.RenameColumn(
            name: "resource_id",
            table: "audit_log_entries",
            newName: "proxy_host_id");
    }
}
