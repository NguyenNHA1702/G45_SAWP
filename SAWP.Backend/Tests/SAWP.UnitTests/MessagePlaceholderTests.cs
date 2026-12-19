using System.Reflection;
using System.Text.RegularExpressions;
using Core.Constants;
using FluentAssertions;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// Each placeholder a message's code fills is a constant of that message, named MSGxxx_PLACEHOLDER_NAME, next to it in
/// <see cref="SystemMessages"/>. The text is built from the constant and the code fills it with the same constant, so
/// a key is written once per message. Vietnamese placeholders (e.g. "{họ tên}") are SRS texts that no code fills.
/// </summary>
public class MessagePlaceholderTests
{
    // An ASCII placeholder: "{" + letters + "}". Matches "{count}", "{guardianName}"; not "{họ tên}" or "{ }".
    private static readonly Regex AsciiPlaceholder = new(@"\{[A-Za-z]+\}");

    // A placeholder constant's name: the message code, "_PLACEHOLDER_", then the key in capitals and underscores.
    // Matches "MSG60_PLACEHOLDER_COUNT", "MSG348_PLACEHOLDER_STORED_VALUE"; not "MSG60_Count" or "PLACEHOLDER_COUNT".
    private static readonly Regex PlaceholderConstantName = new(@"^(MSG\d+)_PLACEHOLDER_[A-Z]+(_[A-Z]+)*$");

    /// <summary>The message type of the SRS descriptions of emails.</summary>
    private const string EmailMessageType = "Email";

    private static List<SystemMessage> AllMessages() =>
        typeof(SystemMessages).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(SystemMessage))
            .Select(field => (SystemMessage)field.GetValue(null)!)
            .Distinct()
            .ToList();

    private static List<FieldInfo> PlaceholderConstants() =>
        typeof(SystemMessages).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.Name.Contains("_PLACEHOLDER_"))
            .ToList();

    [Fact]
    public void EveryAsciiPlaceholderOfAMessage_IsAConstantOfThatMessage()
    {
        var constants = PlaceholderConstants();
        var missing = new List<string>();
        foreach (var message in AllMessages())
        {
            // An "Email" message (e.g. MSG92) describes an email for the SRS reader; the email itself is built from the
            // email templates (EmailTemplateRenderer), which have their own placeholders. No code fills these texts.
            if (message.MessageType == EmailMessageType) continue;

            var prefix = message.Code + "_PLACEHOLDER_";
            var keysOfThisMessage = constants
                .Where(field => field.Name.StartsWith(prefix, StringComparison.Ordinal))
                .Select(field => (string)field.GetRawConstantValue()!)
                .ToHashSet();
            foreach (Match placeholder in AsciiPlaceholder.Matches(message.Content))
            {
                if (!keysOfThisMessage.Contains(placeholder.Value))
                {
                    missing.Add($"{message.Code}: {placeholder.Value}");
                }
            }
        }

        missing.Should().BeEmpty("a placeholder that code fills is written once, as a MSGxxx_PLACEHOLDER_ constant");
    }

    [Fact]
    public void EveryPlaceholderConstant_IsNamedForItsMessage_AndUsedInItsText()
    {
        var messagesByCode = AllMessages().ToDictionary(message => message.Code);
        foreach (var field in PlaceholderConstants())
        {
            var name = PlaceholderConstantName.Match(field.Name);
            name.Success.Should().BeTrue($"{field.Name} must look like MSG60_PLACEHOLDER_COUNT");
            var code = name.Groups[1].Value;
            messagesByCode.Should().ContainKey(code, $"{field.Name} names a message");
            var key = (string)field.GetRawConstantValue()!;
            messagesByCode[code].Content.Should().Contain(key, $"{field.Name} is a placeholder of {code}'s text");
        }
    }
}
