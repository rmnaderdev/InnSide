using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnSide.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206232531_ShiftNotes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ShiftNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                ShiftDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                ShiftDate = table.Column<DateOnly>(type: "date", nullable: false),
                AudienceDepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                IsMustRead = table.Column<bool>(type: "boolean", nullable: false),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShiftNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShiftNotes_AspNetUsers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNotes_Departments_AudienceDepartmentId",
                    column: x => x.AudienceDepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNotes_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNotes_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNotes_ShiftDefinitions_ShiftDefinitionId",
                    column: x => x.ShiftDefinitionId,
                    principalTable: "ShiftDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ShiftNoteAcknowledgments",
            columns: table => new
            {
                ShiftNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                AcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShiftNoteAcknowledgments", x => new { x.ShiftNoteId, x.UserId });
                table.ForeignKey(
                    name: "FK_ShiftNoteAcknowledgments_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNoteAcknowledgments_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNoteAcknowledgments_Properties_PropertyId",
                    column: x => x.PropertyId,
                    principalTable: "Properties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShiftNoteAcknowledgments_ShiftNotes_ShiftNoteId",
                    column: x => x.ShiftNoteId,
                    principalTable: "ShiftNotes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNoteAcknowledgments_OrganizationId",
            table: "ShiftNoteAcknowledgments",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNoteAcknowledgments_PropertyId",
            table: "ShiftNoteAcknowledgments",
            column: "PropertyId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNoteAcknowledgments_UserId",
            table: "ShiftNoteAcknowledgments",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_AudienceDepartmentId",
            table: "ShiftNotes",
            column: "AudienceDepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_AuthorId",
            table: "ShiftNotes",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_OrganizationId",
            table: "ShiftNotes",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_PropertyId_CreatedAt",
            table: "ShiftNotes",
            columns: new[] { "PropertyId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_PropertyId_ShiftDate",
            table: "ShiftNotes",
            columns: new[] { "PropertyId", "ShiftDate" });

        migrationBuilder.CreateIndex(
            name: "IX_ShiftNotes_ShiftDefinitionId",
            table: "ShiftNotes",
            column: "ShiftDefinitionId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ShiftNoteAcknowledgments");

        migrationBuilder.DropTable(
            name: "ShiftNotes");
    }
}
