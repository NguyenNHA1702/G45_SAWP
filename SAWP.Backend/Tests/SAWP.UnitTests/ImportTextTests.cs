using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Core.DTOs;
using FluentAssertions;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// ImportText: the values of the file are marked where a message is written, and the message records where each one
/// is in its text, so the web client sets them apart without searching.
/// </summary>
public class ImportTextTests
{
    [Fact]
    public void IMPF04_MarkedValue_IsRecordedAsAKey_AndTheTextKeepsItsQuotes()
    {
        var message = ImportMessageDto.Error("Giới tính", "nam", $"Giới tính '{ImportText.Key("nam")}' không hợp lệ.");

        message.Text.Should().Be("Giới tính 'nam' không hợp lệ.", "the plain text keeps the quote marks for Excel and toasts");
        message.Keys.Should().ContainSingle();
        var key = message.Keys![0];
        message.Text.Substring(key.Start, key.Length).Should().Be("nam");
    }

    [Fact]
    public void IMPF04_SeveralMarkedValues_AreEachRecorded()
    {
        var message = ImportMessageDto.Error("Class name", "5D",
            $"Lớp {ImportText.Key("5D")} không có ở sheet {ImportText.Key("Lop")}.");

        message.Text.Should().Be("Lớp 5D không có ở sheet Lop.");
        message.Keys!.Select(k => message.Text.Substring(k.Start, k.Length)).Should().Equal("5D", "Lop");
    }

    [Fact]
    public void IMPF04_TextWithoutMarks_HasNoKeys()
    {
        var message = ImportMessageDto.Error("Họ và tên", "an", "Họ và tên phải có ít nhất 2 từ.");

        message.Keys.Should().BeNull();
        JsonSerializer.Serialize(message, new JsonSerializerOptions(JsonSerializerDefaults.Web)).Should().NotContain("keys");
    }

    [Fact]
    public void IMPF04_MessageSentBack_KeepsItsKeys()
    {
        // The web client sends messages back (the marked file): plain text and keys, no marks
        var json = "{\"severity\":\"Error\",\"text\":\"Lớp 5D không có.\",\"keys\":[{\"start\":4,\"length\":2}]}";

        var message = JsonSerializer.Deserialize<ImportMessageDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        message.Text.Should().Be("Lớp 5D không có.");
        message.Keys.Should().ContainSingle().Which.Start.Should().Be(4);
    }

    [Fact]
    public void IMPF11_LongMarkedValue_IsShortenedInPlace_AndTheKeysMove()
    {
        var longName = "Nguyễn " + new string('y', 150);
        var row = new StaffImportRowDto
        {
            RowNumber = 2,
            FullName = longName,
            Email = "nv@truong.edu.vn",
            Messages = new List<ImportMessageDto>
            {
                ImportMessageDto.Error("Họ và tên", longName,
                    $"Họ và tên '{ImportText.Key(longName)}' quá dài; email {ImportText.Key("nv@truong.edu.vn")}."),
            },
        };

        ImportEcho.ShortenMessages(new[] { row });

        var message = row.Messages[0];
        var shortened = ImportEcho.Shorten(longName);
        message.Text.Should().Be($"Họ và tên '{shortened}' quá dài; email nv@truong.edu.vn.");
        message.Keys!.Select(k => message.Text.Substring(k.Start, k.Length)).Should().Equal(shortened, "nv@truong.edu.vn");
        row.FullName.Should().Be(longName, "the row keeps the value whole for the marked file");
    }
}
