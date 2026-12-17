// Reads the texts a user may see from C# files, using the C# compiler's syntax tree (Roslyn).
//
// Input: one file path per line on standard input (tools/check_user_text_ids.py chooses the files).
// Output: one JSON object per line on standard output: {"file": path, "line": number, "text": text}.
// The Python script then looks for requirement ids in these texts; this program only finds the texts.
//
// What is a text:
//   - a string literal of any form: "…", @"…", """…""" (raw), u8 strings;
//   - an interpolated string ($"…", $@"…", $"""…"""): its text parts, with each filled-in part written as "{…}".
// What is not a text:
//   - comments (the syntax tree keeps them apart from the code, so they never show up here);
//   - literals inside an attribute, e.g. [Route("api/classes")];
//   - literals inside a call that writes to the server log, e.g. _logger.LogWarning("…");
//   - in SystemMessages.cs, everything except the text of each message (the fourth argument of new("MSG…", …)).

using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// The file whose messages are read only by their text argument.
const string SystemMessagesFileName = "SystemMessages.cs";

// A message is created as new("MSG04", "type", "context", "text"): the text is the fourth argument (index 3).
const int MessageTextArgumentIndex = 3;

// What replaces a filled-in part of an interpolated string, so the Python script skips it as a placeholder.
const string FilledInPartMark = "{…}";

// The method names of the server log, e.g. _logger.LogWarning(…).
var logMethodNames = new HashSet<string>
{
    "Log", "LogTrace", "LogDebug", "LogInformation", "LogWarning", "LogError", "LogCritical",
};

var output = Console.Out;
string? path;
while ((path = Console.In.ReadLine()) != null)
{
    if (path.Length == 0)
    {
        continue;
    }

    var source = File.ReadAllText(path);
    var tree = CSharpSyntaxTree.ParseText(source, path: path);
    var root = tree.GetRoot();
    var isSystemMessagesFile = Path.GetFileName(path) == SystemMessagesFileName;

    foreach (var node in root.DescendantNodes())
    {
        string? text = null;

        if (node is LiteralExpressionSyntax literal && IsStringLiteral(literal))
        {
            // An interpolated string's text parts are read with the whole interpolated string below.
            text = literal.Token.ValueText;
        }
        else if (node is InterpolatedStringExpressionSyntax interpolated)
        {
            text = TextOfInterpolatedString(interpolated);
        }

        if (text == null)
        {
            continue;
        }

        if (IsInsideAttribute(node) || IsInsideLogCall(node))
        {
            continue;
        }

        if (isSystemMessagesFile && !IsMessageText(node))
        {
            continue;
        }

        var lineNumber = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        WriteText(path, lineNumber, text);
    }
}

return 0;

bool IsStringLiteral(LiteralExpressionSyntax literal)
{
    var kind = literal.Kind();
    return kind == SyntaxKind.StringLiteralExpression || kind == SyntaxKind.Utf8StringLiteralExpression;
}

string TextOfInterpolatedString(InterpolatedStringExpressionSyntax interpolated)
{
    var text = new StringBuilder();
    foreach (var part in interpolated.Contents)
    {
        if (part is InterpolatedStringTextSyntax textPart)
        {
            text.Append(textPart.TextToken.ValueText);
        }
        else
        {
            text.Append(FilledInPartMark);
        }
    }
    return text.ToString();
}

bool IsInsideAttribute(SyntaxNode node)
{
    foreach (var ancestor in node.Ancestors())
    {
        if (ancestor is AttributeSyntax)
        {
            return true;
        }
    }
    return false;
}

bool IsInsideLogCall(SyntaxNode node)
{
    foreach (var ancestor in node.Ancestors())
    {
        if (ancestor is not InvocationExpressionSyntax call)
        {
            continue;
        }
        if (call.Expression is MemberAccessExpressionSyntax memberAccess
            && logMethodNames.Contains(memberAccess.Name.Identifier.ValueText))
        {
            return true;
        }
    }
    return false;
}

bool IsMessageText(SyntaxNode node)
{
    // The literal must be an argument of an object creation whose first argument is "MSG…",
    // and it must be the text argument.
    if (node.Parent is not ArgumentSyntax argument)
    {
        return false;
    }
    if (argument.Parent is not ArgumentListSyntax argumentList)
    {
        return false;
    }
    if (argumentList.Parent is not BaseObjectCreationExpressionSyntax)
    {
        return false;
    }
    var arguments = argumentList.Arguments;
    if (arguments.Count <= MessageTextArgumentIndex)
    {
        return false;
    }
    if (arguments[0].Expression is not LiteralExpressionSyntax firstArgument)
    {
        return false;
    }
    if (!firstArgument.Token.ValueText.StartsWith("MSG", StringComparison.Ordinal))
    {
        return false;
    }
    return arguments.IndexOf(argument) == MessageTextArgumentIndex;
}

void WriteText(string file, int line, string text)
{
    var record = new Dictionary<string, object> { ["file"] = file, ["line"] = line, ["text"] = text };
    output.WriteLine(JsonSerializer.Serialize(record));
}
