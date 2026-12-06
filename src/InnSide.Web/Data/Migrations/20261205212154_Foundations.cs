using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnSide.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261205212154_Foundations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "DepartmentId",
            table: "AspNetUsers",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<string>(
            name: "DisplayName",
            table: "AspNetUsers",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<bool>(
            name: "IsManager",
            table: "AspNetUsers",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "JobTitle",
            table: "AspNetUsers",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "OrganizationId",
            table: "AspNetUsers",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<Guid>(
            name: "PropertyId",
            table: "AspNetUsers",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "Organizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Properties",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Properties", x => x.Id);
                table.ForeignKey(
                    name: "FK_Properties_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Departments_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Departments_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Locations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Floor = table.Column<int>(type: "integer", nullable: true),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Locations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Locations_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Locations_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ShiftDefinitions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShiftDefinitions", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShiftDefinitions_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftDefinitions_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_DepartmentId",
            table: "AspNetUsers",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_OrganizationId",
            table: "AspNetUsers",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_PropertyId",
            table: "AspNetUsers",
            column: "PropertyId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_OrganizationId",
            table: "Departments",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_PropertyId_Name",
            table: "Departments",
            columns: new[] { "PropertyId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Locations_OrganizationId",
            table: "Locations",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Locations_PropertyId_Name",
            table: "Locations",
            columns: new[] { "PropertyId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Properties_OrganizationId_Name",
            table: "Properties",
            columns: new[] { "OrganizationId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShiftDefinitions_OrganizationId",
            table: "ShiftDefinitions",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftDefinitions_PropertyId_Name",
            table: "ShiftDefinitions",
            columns: new[] { "PropertyId", "Name" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUsers_Departments_DepartmentId",
            table: "AspNetUsers",
            column: "DepartmentId",
            principalTable: "Departments",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUsers_Organizations_OrganizationId",
            table: "AspNetUsers",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUsers_Properties_PropertyId",
            table: "AspNetUsers",
            column: "PropertyId",
            principalTable: "Properties",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUsers_Departments_DepartmentId",
            table: "AspNetUsers");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUsers_Organizations_OrganizationId",
            table: "AspNetUsers");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUsers_Properties_PropertyId",
            table: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "Departments");

        migrationBuilder.DropTable(
            name: "Locations");

        migrationBuilder.DropTable(
            name: "ShiftDefinitions");

        migrationBuilder.DropTable(
            name: "Properties");

        migrationBuilder.DropTable(
            name: "Organizations");

        migrationBuilder.DropIndex(
            name: "IX_AspNetUsers_DepartmentId",
            table: "AspNetUsers");

        migrationBuilder.DropIndex(
            name: "IX_AspNetUsers_OrganizationId",
            table: "AspNetUsers");

        migrationBuilder.DropIndex(
            name: "IX_AspNetUsers_PropertyId",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "DepartmentId",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "DisplayName",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "IsManager",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "JobTitle",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "OrganizationId",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "PropertyId",
            table: "AspNetUsers");
    }
}
