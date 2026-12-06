using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnSide.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206054913_RoomUpdates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RoomUpdates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomUpdates", x => x.Id);
                table.ForeignKey(
                    name: "FK_RoomUpdates_AspNetUsers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomUpdates_Locations_LocationId",
                    column: x => x.LocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomUpdates_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomUpdates_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomUpdates_Requests_RequestId",
                    column: x => x.RequestId,
                    principalTable: "Requests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RoomUpdates_AuthorId",
            table: "RoomUpdates",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomUpdates_LocationId",
            table: "RoomUpdates",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomUpdates_OrganizationId",
            table: "RoomUpdates",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomUpdates_PropertyId_LocationId_CreatedAt",
            table: "RoomUpdates",
            columns: new[] { "PropertyId", "LocationId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RoomUpdates_RequestId",
            table: "RoomUpdates",
            column: "RequestId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RoomUpdates");
    }
}
