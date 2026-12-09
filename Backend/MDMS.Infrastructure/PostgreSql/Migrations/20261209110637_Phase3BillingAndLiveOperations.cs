using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MDMS.Infrastructure.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class Phase3BillingAndLiveOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bills_CustomerId_Month",
                table: "Bills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bills_Statement",
                table: "Bills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Alerts_State",
                table: "Alerts");

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                table: "UserInboxNotifications",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "InApp");

            migrationBuilder.AddColumn<string>(
                name: "DeliveryStatus",
                table: "UserInboxNotifications",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "NotApplicable");

            migrationBuilder.AddColumn<decimal>(
                name: "ElectricityTax",
                table: "Bills",
                type: "numeric(16,4)",
                precision: 16,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EnergyCharge",
                table: "Bills",
                type: "numeric(16,4)",
                precision: 16,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "FixedCharge",
                table: "Bills",
                type: "numeric(16,4)",
                precision: 16,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeneratedAtUtc",
                table: "Bills",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.AddColumn<decimal>(
                name: "LateFee",
                table: "Bills",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "MeterId",
                table: "Bills",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAtUtc",
                table: "Alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChangedByUserId",
                table: "Alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MeterId",
                table: "Alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Alerts",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Rule",
                table: "Alerts",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "NotificationMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RecipientId = table.Column<int>(type: "integer", nullable: false),
                    Channel = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Content = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Sent = table.Column<bool>(type: "boolean", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationMessages_Users_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BillId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Status = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    TransactionId = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint("CK_Payments_State", "\"Amount\" > 0 AND \"Method\" IN ('UPI','Card','NetBanking') AND \"Status\" IN ('Pending','Succeeded','Failed')");
                    table.ForeignKey(
                        name: "FK_Payments_Bills_BillId",
                        column: x => x.BillId,
                        principalTable: "Bills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bills_CustomerId_MeterId_Month",
                table: "Bills",
                columns: new[] { "CustomerId", "MeterId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bills_MeterId",
                table: "Bills",
                column: "MeterId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bills_Statement",
                table: "Bills",
                sql: "\"Amount\" >= 0 AND \"EnergyCharge\" >= 0 AND \"FixedCharge\" >= 0 AND \"ElectricityTax\" >= 0 AND \"LateFee\" >= 0 AND extract(day from \"Month\") = 1 AND \"DueDate\" >= \"Month\" AND ((\"Status\" = 'Paid' AND \"PaidOn\" >= \"Month\" AND \"PaidOn\" IS NOT NULL) OR (\"Status\" IN ('Pending', 'Overdue') AND \"PaidOn\" IS NULL))");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_ChangedByUserId",
                table: "Alerts",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_MeterId_Rule",
                table: "Alerts",
                columns: new[] { "MeterId", "Rule" },
                unique: true,
                filter: "\"MeterId\" IS NOT NULL AND \"Status\" <> 'Resolved'");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_MeterId_Rule_Status",
                table: "Alerts",
                columns: new[] { "MeterId", "Rule", "Status" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alerts_State",
                table: "Alerts",
                sql: "\"Severity\" IN ('Info','Warning','Critical') AND \"Status\" IN ('Pending','Open','Acknowledged','Resolved')");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationMessages_RecipientId_CreatedAtUtc",
                table: "NotificationMessages",
                columns: new[] { "RecipientId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BillId",
                table: "Payments",
                column: "BillId",
                unique: true,
                filter: "\"Status\" = 'Succeeded'");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BillId_CreatedAtUtc",
                table: "Payments",
                columns: new[] { "BillId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BillId_IdempotencyKey",
                table: "Payments",
                columns: new[] { "BillId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TransactionId",
                table: "Payments",
                column: "TransactionId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Alerts_Meters_MeterId",
                table: "Alerts",
                column: "MeterId",
                principalTable: "Meters",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Alerts_Users_ChangedByUserId",
                table: "Alerts",
                column: "ChangedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Bills_Meters_MeterId",
                table: "Bills",
                column: "MeterId",
                principalTable: "Meters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Alerts_Meters_MeterId",
                table: "Alerts");

            migrationBuilder.DropForeignKey(
                name: "FK_Alerts_Users_ChangedByUserId",
                table: "Alerts");

            migrationBuilder.DropForeignKey(
                name: "FK_Bills_Meters_MeterId",
                table: "Bills");

            migrationBuilder.DropTable(
                name: "NotificationMessages");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Bills_CustomerId_MeterId_Month",
                table: "Bills");

            migrationBuilder.DropIndex(
                name: "IX_Bills_MeterId",
                table: "Bills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bills_Statement",
                table: "Bills");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_ChangedByUserId",
                table: "Alerts");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_MeterId_Rule",
                table: "Alerts");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_MeterId_Rule_Status",
                table: "Alerts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Alerts_State",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "Channel",
                table: "UserInboxNotifications");

            migrationBuilder.DropColumn(
                name: "DeliveryStatus",
                table: "UserInboxNotifications");

            migrationBuilder.DropColumn(
                name: "ElectricityTax",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "EnergyCharge",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "FixedCharge",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "GeneratedAtUtc",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "LateFee",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "MeterId",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "ChangedAtUtc",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ChangedByUserId",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "MeterId",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "Rule",
                table: "Alerts");

            migrationBuilder.CreateIndex(
                name: "IX_Bills_CustomerId_Month",
                table: "Bills",
                columns: new[] { "CustomerId", "Month" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bills_Statement",
                table: "Bills",
                sql: "\"Amount\" >= 0 AND extract(day from \"Month\") = 1 AND \"DueDate\" >= \"Month\" AND ((\"Status\" = 'Paid' AND \"PaidOn\" >= \"Month\" AND \"PaidOn\" IS NOT NULL) OR (\"Status\" IN ('Pending', 'Overdue') AND \"PaidOn\" IS NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alerts_State",
                table: "Alerts",
                sql: "\"Severity\" IN ('Info','Warning','Critical') AND \"Status\" IN ('Pending','Resolved')");
        }
    }
}
