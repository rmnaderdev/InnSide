using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnSide.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206035430_Requests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Requests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Details = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ClaimedById = table.Column<Guid>(type: "uuid", nullable: true),
                ClaimedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CompletedById = table.Column<Guid>(type: "uuid", nullable: true),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Requests", x => x.Id);
                table.ForeignKey(
                    name: "FK_Requests_AspNetUsers_ClaimedById",
                    column: x => x.ClaimedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_AspNetUsers_CompletedById",
                    column: x => x.CompletedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_Locations_LocationId",
                    column: x => x.LocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requests_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RequestComments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RequestComments", x => x.Id);
                table.ForeignKey(
                    name: "FK_RequestComments_AspNetUsers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestComments_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestComments_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestComments_Requests_RequestId",
                    column: x => x.RequestId,
                    principalTable: "Requests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RequestComments_AuthorId",
            table: "RequestComments",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestComments_OrganizationId",
            table: "RequestComments",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestComments_PropertyId",
            table: "RequestComments",
            column: "PropertyId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestComments_RequestId_CreatedAt",
            table: "RequestComments",
            columns: new[] { "RequestId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Requests_ClaimedById",
            table: "Requests",
            column: "ClaimedById");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_CompletedById",
            table: "Requests",
            column: "CompletedById");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_CreatedById",
            table: "Requests",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_DepartmentId",
            table: "Requests",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_LocationId",
            table: "Requests",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_OrganizationId",
            table: "Requests",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Requests_PropertyId_CreatedById",
            table: "Requests",
            columns: new[] { "PropertyId", "CreatedById" });

        migrationBuilder.CreateIndex(
            name: "IX_Requests_PropertyId_DepartmentId_Status",
            table: "Requests",
            columns: new[] { "PropertyId", "DepartmentId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Requests_PropertyId_Number",
            table: "Requests",
            columns: new[] { "PropertyId", "Number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RequestComments");

        migrationBuilder.DropTable(
            name: "Requests");
    }
}
