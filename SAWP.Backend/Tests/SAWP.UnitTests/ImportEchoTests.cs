using System.Collections.Generic;
using System.Text.Json;
using Core.DTOs;
using FluentAssertions;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// ImportEcho: a long value is quoted shortened in the messages of a preview, while the row's own fields keep it whole
/// (the marked file is built from them).
/// </summary>
public class ImportEchoTests
{
    private static readonly string LongAddress = "Số 21 Thôn Thượng, Tân Lập, Đan Phượng, Hà Nội " + new string('x', 150);

    [Fact]
    public void IMPF11_Shorten_ShortValue_StaysAsItIs()
    {
        var value = new string('a', ImportEcho.LongValueLength);
        ImportEcho.Shorten(value).Should().Be(value);
    }

    [Fact]
    public void IMPF11_Shorten_LongValue_KeepsItsStartAndEnd()
    {
        var shortened = ImportEcho.Shorten(LongAddress);

        shortened.Should().StartWith(LongAddress.Substring(0, 40));
        shortened.Should().EndWith(LongAddress.Substring(LongAddress.Length - 20));
        shortened.Should().Contain("…");
        shortened.Length.Should().Be(61);
    }

    [Fact]
    public void IMPF11_StudentRow_MessagesQuoteTheLongValueShortened_TheFieldStaysWhole()
    {
        var row = new ImportStudentRowDto
        {
            RowNumber = 2,
            StudentCode = "HS2027001",
            ResidentialArea = LongAddress,
            Messages = new List<ImportMessageDto>
            {
                ImportMessageDto.Error("Địa chỉ thường trú", LongAddress, $"Địa chỉ '{LongAddress}' dài quá 200 ký tự."),
                ImportMessageDto.Error("Mã học sinh", "HS2027001", "Mã học sinh 'HS2027001' đã có trong SAWP."),
            },
        };

        ImportEcho.ShortenMessages(new[] { row });

        row.ResidentialArea.Should().Be(LongAddress, "the marked file is built from the row's fields");
        var shortened = ImportEcho.Shorten(LongAddress);
        row.Messages[0].Value.Should().Be(shortened);
        row.Messages[0].Text.Should().Be($"Địa chỉ '{shortened}' dài quá 200 ký tự.");
        row.Messages[1].Text.Should().Be("Mã học sinh 'HS2027001' đã có trong SAWP.", "short values are not touched");
    }

    [Fact]
    public void IMPF11_StaffRow_LongValueInAMessage_IsShortened()
    {
        var longName = "Nguyễn " + new string('y', 150);
        var row = new StaffImportRowDto
        {
            RowNumber = 2,
            FullName = longName,
            Messages = new List<ImportMessageDto> { ImportMessageDto.Error("Họ và tên", longName, $"Họ và tên '{longName}' quá dài.") },
        };

        ImportEcho.ShortenMessages(new[] { row });

        row.FullName.Should().Be(longName);
        row.Messages[0].Text.Should().NotContain(longName);
        row.Messages[0].Value!.Length.Should().BeLessThan(longName.Length);
    }

    [Fact]
    public void IMPF11_PreviewRows_AreSentWithoutTheOlderErrorList()
    {
        var student = new ImportStudentRowDto { RowNumber = 2, Errors = new List<string> { "Thiếu mã học sinh." }, ErrorMessage = "Thiếu mã học sinh." };
        var classRow = new ClassImportClassRowDto { RowNumber = 2, Errors = new List<string> { "Thiếu tên lớp." } };
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var studentJson = JsonSerializer.Serialize(student, options);
        var classJson = JsonSerializer.Serialize(classRow, options);

        studentJson.Should().NotContain("\"errors\"").And.NotContain("errorMessage").And.Contain("\"messages\"");
        classJson.Should().NotContain("\"errors\"").And.Contain("\"messages\"");
    }
}
