using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Services.Interfaces;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// Staff account import (docs/import-workflow-redesign.md, design C): preview with every row's result, no silent skip,
/// the single-account rules of UC-53, accounts Disabled until enabled (OVR-07).
/// </summary>
public class StaffImporterTests : TestBase
{
    private readonly Mock<IAccountLinkService> _links = new();
    private readonly StaffImporter _importer;
    private readonly List<User> _users;

    private static readonly string[] Header =
        { "Họ và tên (*)", "Email (*)", "SĐT (10 số)", "Vai trò (*)", "Mã nhân viên", "Chức vụ", "Tổ / Bộ phận" };

    public StaffImporterTests()
    {
        _users = new List<User> { new() { Id = 1, Email = "giaovu@sawp.edu.vn", FullName = "Giáo Vụ" } };
        SetupRepository(_users);
        SetupRepository(new List<Role>
        {
            new() { Id = 1, Name = "Admin" }, new() { Id = 2, Name = "SchoolBoard" }, new() { Id = 3, Name = "OfficeStaff" },
            new() { Id = 4, Name = "Teacher" }, new() { Id = 5, Name = "ServiceStaff" }, new() { Id = 6, Name = "Parent" }
        });
        SetupRepository(new List<StaffProfile> { new() { Id = 1, UserId = 1, StaffCode = "GV001" } });
        _links.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _importer = new StaffImporter(UnitOfWorkMock.Object, _links.Object, AuditServiceMock.Object);
    }

    private static MemoryStream Workbook(params string[][] rows)
    {
        var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("NhanSu");
        for (var c = 0; c < Header.Length; c++) ws.Cell(1, c + 1).Value = Header[c];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++) ws.Cell(r + 2, c + 1).Value = rows[r][c];
        var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    // One row of the file. The email address is "<mailbox>@truong.edu.vn" unless an email is given.
    private static string[] Row(string mailbox, string role = "Giáo viên", string email = "", string name = "Nguyễn Văn An",
        string phone = "", string code = "")
    {
        var address = email;
        if (address.Length == 0)
        {
            address = mailbox + "@truong.edu.vn";
        }
        return new[] { name, address, phone, role, code, "", "" };
    }

    [Fact]
    public async Task IMPF04_Preview_SwappedColumns_FileRefusedWithEachColumnNamed()
    {
        var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("NhanSu");
        for (var c = 0; c < Header.Length; c++) ws.Cell(1, c + 1).Value = Header[c];
        ws.Cell(1, 1).Value = Header[1];
        ws.Cell(1, 2).Value = Header[0];
        var values = Row("nguyenvana");
        for (var c = 0; c < values.Length; c++) ws.Cell(2, c + 1).Value = values[c];
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var result = await _importer.PreviewAsync(ms);

        result.Success.Should().BeFalse("the email would be read as the full name");
        result.Errors.Should().Contain(e => e.StartsWith("Cột A")).And.Contain(e => e.StartsWith("Cột B"));
    }

    // OVR-09: the template lost its first column, "Tên đăng nhập"; a file in the old layout would be read one column off
    [Fact]
    public async Task OVR09_Preview_FileWithTheFormerUsernameColumn_RefusedWithTheReason()
    {
        var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("NhanSu");
        var oldHeader = new[] { "Tên đăng nhập (*)", "Họ và tên (*)", "Email (*)", "SĐT (10 số)", "Vai trò (*)", "Mã nhân viên", "Chức vụ", "Tổ / Bộ phận" };
        for (var c = 0; c < oldHeader.Length; c++) ws.Cell(1, c + 1).Value = oldHeader[c];
        var oldRow = new[] { "nguyenvana", "Nguyễn Văn An", "nguyenvana@truong.edu.vn", "", "Giáo viên", "", "", "" };
        for (var c = 0; c < oldRow.Length; c++) ws.Cell(2, c + 1).Value = oldRow[c];
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var result = await _importer.PreviewAsync(ms);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG41.Code);
        result.Errors.Should().ContainSingle().Which.Should().Contain("mẫu cũ").And.Contain("Tên đăng nhập");
        _users.Should().HaveCount(1, "nothing is written");
    }

    [Fact]
    public async Task Rule_Preview_EveryRowGetsAResult_NothingSkippedSilently()
    {
        using var file = Workbook(
            Row("nguyenvana"),                                    // valid
            Row("x", email: "x@"),                                // invalid email
            Row("tranb", role: "Teacher"),                        // system name, not the label shown in the app
            Row("lec", role: "Phụ huynh"),                        // Parent accounts come from account requests
            Row("adminx", role: "Quản trị hệ thống"),             // System Administrator accounts are created one by one
            Row("phamd", email: "giaovu@sawp.edu.vn"),            // email already in the system
            Row("nguyenvana", name: "Trần Văn Bình"),             // email earlier in the file
            Row("hoange", name: "Hoàng  E", phone: "12345", role: "")); // several errors: all listed

        var result = await _importer.PreviewAsync(file);

        result.Success.Should().BeTrue();
        var rows = result.Data!;
        rows.Should().HaveCount(8, "every non-empty row is returned, none is skipped");
        rows[0].Outcome.Should().Be(ImportRowOutcomes.Create);
        rows[1].Messages.Should().ContainSingle(m => m.Column == "Email" && m.Value == "x@");
        rows[2].Outcome.Should().Be(ImportRowOutcomes.Error);
        rows[2].Messages.Single().Text.Should().Contain("Vai trò 'Teacher' không hợp lệ").And.Contain("Giáo viên");
        rows[3].Messages.Single().Text.Should().Contain("yêu cầu cấp tài khoản");
        rows[4].Outcome.Should().Be(ImportRowOutcomes.Error);
        rows[5].Outcome.Should().Be(ImportRowOutcomes.Duplicate);
        rows[5].Messages.Single().Text.Should().Contain("đã có trong hệ thống");
        rows[6].Outcome.Should().Be(ImportRowOutcomes.Duplicate);
        rows[6].Messages.Single().Text.Should().Contain("dòng 2");
        rows[7].Outcome.Should().Be(ImportRowOutcomes.Error);
        rows[7].Messages.Select(m => m.Column).Should().BeEquivalentTo(new[] { "Họ và tên", "SĐT", "Vai trò" });
        rows[7].Messages.Single(m => m.Column == "SĐT").Code.Should().Be(SystemMessages.MSG122.Code);
        _users.Should().HaveCount(1, "the preview writes nothing");
    }

    [Fact]
    public async Task Rule_Preview_UnknownRole_IsAnError_NeverDefaultsToTeacher()
    {
        using var file = Workbook(Row("nguyenvana", role: "Giao vien"));

        var row = (await _importer.PreviewAsync(file)).Data!.Single();

        row.IsValid.Should().BeFalse();
        row.Messages.Single().Column.Should().Be("Vai trò");
    }

    [Fact]
    public async Task Rule_Confirm_CreatesDisabledAccounts_NoActivationLink()
    {
        var rows = (await _importer.PreviewAsync(Workbook(Row("nguyenvana", code: "GV101")))).Data!;

        var result = await _importer.ImportAsync(new StaffImportConfirmDto { Rows = rows, EnableNow = false }, actorUserId: 9);

        result.Success.Should().BeTrue();
        result.Data!.CreatedCount.Should().Be(1);
        result.Data.SkippedCount.Should().Be(0);
        var created = _users.Single(u => u.Email == "nguyenvana@truong.edu.vn");
        created.Status.Should().Be(AccountStatus.Deactivated, "accounts stay Disabled until the Administrator enables them (OVR-07)");
        created.PasswordHash.Should().BeEmpty();
        created.StaffProfile!.StaffCode.Should().Be("GV101");
        created.StaffProfile.IsHomeroomTeacher.Should().BeTrue();
        _links.Verify(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        AuditServiceMock.Verify(a => a.LogActionAsync(9, AuditActions.StaffBulkImport, nameof(User), null, null,
            It.IsAny<object>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rule_Confirm_EnableNow_PendingActivationAndLinkSent()
    {
        var rows = (await _importer.PreviewAsync(Workbook(Row("nguyenvana", role: "Giáo vụ / Văn phòng")))).Data!;

        var result = await _importer.ImportAsync(new StaffImportConfirmDto { Rows = rows, EnableNow = true });

        result.Data!.CreatedCount.Should().Be(1);
        _users.Single(u => u.Email == "nguyenvana@truong.edu.vn").Status.Should().Be(AccountStatus.PendingActivation);
        _links.Verify(l => l.SendActivationLinkAsync(It.Is<User>(u => u.Email == "nguyenvana@truong.edu.vn"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rule_Confirm_ChecksEveryRowAgain_EditedPreviewIsNotTrusted()
    {
        var rows = (await _importer.PreviewAsync(Workbook(Row("nguyenvana")))).Data!;
        rows[0].Role = "Quản trị hệ thống"; // changed after the preview, e.g. by a crafted request

        var result = await _importer.ImportAsync(new StaffImportConfirmDto { Rows = rows });

        result.Data!.CreatedCount.Should().Be(0);
        result.Data.Rows.Single().Outcome.Should().Be(ImportRowOutcomes.Error);
        _users.Should().HaveCount(1);
    }

    [Fact]
    public async Task IMPR_Confirm_EveryRowSaysWhatWasDone_ResultFileListsThem()
    {
        _links.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var rows = (await _importer.PreviewAsync(Workbook(Row("nguyenvana"), Row("tranthib")))).Data!;

        var result = await _importer.ImportAsync(new StaffImportConfirmDto { Rows = rows, EnableNow = true });

        var created = result.Data!.Rows.Single(r => r.Email == "nguyenvana@truong.edu.vn");
        created.Messages.Should().Contain(m => m.Severity == ImportSeverities.Info && m.Text.StartsWith("Đã tạo tài khoản"));
        created.Messages.Should().Contain(m => m.Code == SystemMessages.MSG59.Code, "the activation email could not be sent");

        using var wb = new XLWorkbook(new MemoryStream(_importer.BuildInvalidRowsWorkbook(result.Data.Rows)));
        wb.Worksheet(1).Cell(2, 8).GetString().Should().StartWith("Đã tạo tài khoản", "a row note is written without a 'Ghi chú' prefix");
    }

    [Fact]
    public async Task OVR13_Confirm_OneRefusedRow_NoAccountCreated_EveryRowSaysWhy()
    {
        var rows = (await _importer.PreviewAsync(Workbook(Row("nguyenvana"), Row("x", email: "x@")))).Data!;
        var before = _users.Count;

        var result = await _importer.ImportAsync(new StaffImportConfirmDto { Rows = rows });

        result.Success.Should().BeFalse("all or nothing: the user fixes the file and imports it again");
        result.Code.Should().Be(SystemMessages.MSG49.Code);
        result.Message.Should().Be(ImportTexts.NothingImported(1));
        _users.Should().HaveCount(before, "no account is created");
        result.Data!.CreatedCount.Should().Be(0);
        result.Data.Rows.Single(r => r.Email == "nguyenvana@truong.edu.vn").Messages.Last().Text.Should().Be(ImportTexts.ValidButNotImported);
        result.Data.Rows.Single(r => r.Email == "x@").Messages.Last().Text.Should().Be(ImportTexts.RowNotImported);

        using var wb = new XLWorkbook(new MemoryStream(_importer.BuildInvalidRowsWorkbook(result.Data.Rows)));
        wb.Worksheet(1).Cell(3, 8).GetString().Should().Contain("Lỗi – Email").And.EndWith(ImportTexts.RowNotImported);
    }

    [Fact]
    public void Rule_Template_HasTheColumnsAndTheAcceptedRoles()
    {
        using var wb = new XLWorkbook(new MemoryStream(_importer.GenerateTemplate()));

        wb.Worksheet(1).Row(1).CellsUsed().Select(c => c.GetString()).Should().Equal(Header);
        var help = wb.Worksheet(2).Column(1).CellsUsed().Select(c => c.GetString()).ToList();
        help.Should().Contain(new[] { "Giáo viên", "Giáo vụ / Văn phòng", "Nhân viên Bếp / Bán trú", "Ban Giám hiệu" });
    }

    [Fact]
    public async Task Rule_InvalidRowsWorkbook_ValuesAsTyped_ResultColumn_CellsMarked()
    {
        var rows = (await _importer.PreviewAsync(Workbook(Row("hoange", phone: "012", role: "Teacher")))).Data!;

        using var wb = new XLWorkbook(new MemoryStream(_importer.BuildInvalidRowsWorkbook(rows)));
        var ws = wb.Worksheet(1);

        ws.Cell(1, 8).GetString().Should().Be("Kết quả");
        ws.Cell(2, 2).GetString().Should().Be("hoange@truong.edu.vn");
        ws.Cell(2, 3).GetString().Should().Be("012", "the phone keeps its leading zero (text cell)");
        ws.Cell(2, 8).GetString().Should().Contain("SĐT").And.Contain("Vai trò");
        ws.Cell(2, 3).Style.Fill.BackgroundColor.Should().NotBe(ws.Cell(2, 1).Style.Fill.BackgroundColor, "the wrong cells are highlighted");
        ws.Cell(2, 4).Style.Fill.BackgroundColor.Should().Be(ws.Cell(2, 3).Style.Fill.BackgroundColor);
    }

    // OVR-16: names in the staff import follow the same person-name rule as every other name in SAWP
    [Fact]
    public async Task OVR16_Preview_NamesBreakingTheRule_AreErrorsInTheNameColumn()
    {
        using var file = Workbook(
            Row("nguyenvana", name: "Nguyễn Văn An"),              // valid
            Row("hieutruong", name: "Thầy Trần Đức Minh (Hiệu trưởng)"), // a role in brackets
            Row("minh", name: "Minh"),                              // one word
            Row("tranb", name: "Trần Văn B2"));                      // a digit

        var result = await _importer.PreviewAsync(file);

        var rows = result.Data!;
        rows[0].Outcome.Should().Be(ImportRowOutcomes.Create);
        for (var index = 1; index < rows.Count; index++)
        {
            rows[index].Outcome.Should().Be(ImportRowOutcomes.Error);
            rows[index].Messages.Should().ContainSingle(m => m.Column == "Họ và tên");
        }
    }
}
