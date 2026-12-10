using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// OVR-25 (UC-67): Office Staff create Parent accounts directly; there is no account request and no approval.
    /// AccountRequests keeps one record per creation (who, when, source) and AccountRequestItems one row per guardian
    /// (email, check result, outcome, the account created). The request's title, reason, note, status, follow-up link
    /// and the review columns go.
    /// </summary>
    public partial class CreateParentAccountsDirectly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A draft request never created anything: remove it and its rows
            migrationBuilder.Sql(@"
DELETE FROM AccountRequestItems WHERE AccountRequestId IN (SELECT Id FROM AccountRequests WHERE Status = 1);
DELETE FROM AccountRequests WHERE Status = 1;");

            // Rows that were waiting (1), rejected (4) or closed (6) got no account: they become Not created (5).
            // A rejection or closing reason is kept; a waiting row gets a reason in the app's language.
            migrationBuilder.Sql(@"
UPDATE AccountRequestItems
SET Status = 5,
    Reason = COALESCE(Reason, N'Không tạo tài khoản: yêu cầu cũ chưa được duyệt trước khi bỏ bước duyệt.')
WHERE Status IN (1, 4, 6);");

            // The check result 'in an unprocessed request' (3) no longer exists
            migrationBuilder.Sql("UPDATE AccountRequestItems SET CheckResult = NULL WHERE CheckResult = 3;");

            // Request columns
            migrationBuilder.DropForeignKey(
                name: "FK_AccountRequests_AccountRequests_FollowsUpRequestId",
                table: "AccountRequests");

            migrationBuilder.DropIndex(
                name: "IX_AccountRequests_FollowsUpRequestId",
                table: "AccountRequests");

            migrationBuilder.DropIndex(
                name: "IX_AccountRequests_Status",
                table: "AccountRequests");

            migrationBuilder.DropColumn(name: "FollowsUpRequestId", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "Title", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "Reason", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "Note", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "Status", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "SubmittedAt", table: "AccountRequests");
            migrationBuilder.DropColumn(name: "CompletedAt", table: "AccountRequests");

            // The requester is now the creator
            migrationBuilder.DropForeignKey(
                name: "FK_AccountRequests_Users_RequestedByUserId",
                table: "AccountRequests");

            migrationBuilder.RenameColumn(
                name: "RequestedByUserId",
                table: "AccountRequests",
                newName: "CreatedByUserId");

            migrationBuilder.RenameIndex(
                name: "IX_AccountRequests_RequestedByUserId",
                table: "AccountRequests",
                newName: "IX_AccountRequests_CreatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountRequests_Users_CreatedByUserId",
                table: "AccountRequests",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Row review columns
            migrationBuilder.DropForeignKey(
                name: "FK_AccountRequestItems_Users_DecidedByUserId",
                table: "AccountRequestItems");

            migrationBuilder.DropIndex(
                name: "IX_AccountRequestItems_DecidedByUserId",
                table: "AccountRequestItems");

            migrationBuilder.DropColumn(name: "DecidedByUserId", table: "AccountRequestItems");
            migrationBuilder.DropColumn(name: "DecidedAt", table: "AccountRequestItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The columns come back; values that were never stored get neutral defaults: every creation becomes a
            // completed request (status 4) titled by its id, and the creator counts as the requester.
            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAt",
                table: "AccountRequestItems",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DecidedByUserId",
                table: "AccountRequestItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountRequestItems_DecidedByUserId",
                table: "AccountRequestItems",
                column: "DecidedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountRequestItems_Users_DecidedByUserId",
                table: "AccountRequestItems",
                column: "DecidedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropForeignKey(
                name: "FK_AccountRequests_Users_CreatedByUserId",
                table: "AccountRequests");

            migrationBuilder.RenameIndex(
                name: "IX_AccountRequests_CreatedByUserId",
                table: "AccountRequests",
                newName: "IX_AccountRequests_RequestedByUserId");

            migrationBuilder.RenameColumn(
                name: "CreatedByUserId",
                table: "AccountRequests",
                newName: "RequestedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountRequests_Users_RequestedByUserId",
                table: "AccountRequests",
                column: "RequestedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "AccountRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "AccountRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "AccountRequests",
                type: "int",
                nullable: false,
                defaultValue: 4);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "AccountRequests",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Reason",
                table: "AccountRequests",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "AccountRequests",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "FollowsUpRequestId",
                table: "AccountRequests",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE AccountRequests
SET Title = CONCAT(N'Tạo tài khoản phụ huynh #', Id), SubmittedAt = CreatedAt, CompletedAt = CreatedAt;");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRequests_Status",
                table: "AccountRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRequests_FollowsUpRequestId",
                table: "AccountRequests",
                column: "FollowsUpRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountRequests_AccountRequests_FollowsUpRequestId",
                table: "AccountRequests",
                column: "FollowsUpRequestId",
                principalTable: "AccountRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
