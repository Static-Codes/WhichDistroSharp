namespace WhichDistroSharp.SourceGenerators.Json;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary> The kind of a parsed JSON value. </summary>
internal enum JsonKind
{
    Object,
    Array,
    String,
    Number,
    Boolean,
    Null,
}

/// <summary>A parsed JSON value.</summary>
/// <remarks>
/// The generator cannot take a dependency on System.Text.Json: it targets netstandard2.0 and runs
/// as an analyzer, where its own dependencies have to ship alongside the analyzer assembly.
/// This is a small, strict reader for the shapes the package manager table actually uses.
/// </remarks>
internal sealed class JsonValue
{
    private static readonly JsonValue NullValue = new(JsonKind.Null, "");

    private readonly Dictionary<string, JsonValue> members = new(StringComparer.Ordinal);
    private readonly List<JsonValue> items = [];

    internal JsonValue(JsonKind kind, string stringValue)
    {
        Kind = kind;
        StringValue = stringValue;
    }

    public JsonKind Kind { get; }

    /// <summary>The decoded text of a string or number value; empty otherwise.</summary>
    public string StringValue { get; }

    public IReadOnlyCollection<string> MemberNames => members.Keys;

    public IReadOnlyList<JsonValue> Items => items;

    public static JsonValue Null => NullValue;

    public static JsonValue Parse(string text)
    {
        var parser = new JsonParser(text);
        var value = parser.ParseValue();
        parser.SkipWhitespaceAndComments();

        if (parser.MoreLeftToParse) {
            throw parser.Error("Unexpected trailing content");
        }

        return value;
    }

    /// <summary>Returns the named member, or <c>null</c> when it is absent.</summary>
    public JsonValue? GetMember(string name) {
        return members.TryGetValue(name, out var value) ? value : null;
    }

    /// <summary>Returns the named member as a string, or <c>null</c> when it is absent or JSON null.</summary>
    public string? GetString(string name)
    {
        var member = GetMember(name);

        if (member == null || member.Kind == JsonKind.Null) { return null; }

        if (member.Kind != JsonKind.String) {
            throw new FormatException($"'{name}' must be a string.");
        }

        return member.StringValue;
    }

    /// <summary>Returns the named member as an object, or <c>null</c> when it is absent.</summary>
    public JsonValue? GetObject(string name)
    {
        var member = GetMember(name);

        if (member == null) { return null; }

        if (member.Kind != JsonKind.Object) {
            throw new FormatException($"'{name}' must be an object.");
        }

        return member;
    }

    internal void AddMember(string name, JsonValue value) => members[name] = value;

    internal void AddItem(JsonValue value) => items.Add(value);
}

/// <summary>A recursive descent reader for JSON text.</summary>
internal sealed class JsonParser
{
    private readonly string text;
    private int index;

    internal JsonParser(string text) {
        this.text = text ?? "";
    }

    internal bool MoreLeftToParse => index < text.Length;

    internal JsonValue ParseValue()
    {
        SkipWhitespaceAndComments();

        if (!MoreLeftToParse) { throw Error("Unexpected end of input"); }

        return text[index] switch
        {
            '{' => ParseObject(),
            '[' => ParseArray(),
            '"' => new JsonValue(JsonKind.String, ParseString()),
            't' => ParseKeyword("true", JsonKind.Boolean),
            'f' => ParseKeyword("false", JsonKind.Boolean),
            'n' => ParseKeyword("null", JsonKind.Null),
            _ => ParseNumber(),
        };
    }

    internal void SkipWhitespaceAndComments()
    {
        while (MoreLeftToParse)
        {
            char current = text[index];

            if (current is ' ' or '\t' or '\r' or '\n')
            {
                index++;
                continue;
            }

            // Line comments keep the table annotatable, which is the whole point of hand maintaining it.
            if (current == '/' && index + 1 < text.Length && text[index + 1] == '/')
            {
                while (MoreLeftToParse && text[index] != '\n') { index++; }
                continue;
            }

            break;
        }
    }

    internal FormatException Error(string message) => new($"{message} at offset {index}.");

    private JsonValue ParseObject()
    {
        var result = new JsonValue(JsonKind.Object, "");

        Expect('{');
        SkipWhitespaceAndComments();

        if (Peek() == '}')
        {
            index++;
            return result;
        }

        while (true)
        {
            SkipWhitespaceAndComments();
            string name = ParseString();
            SkipWhitespaceAndComments();
            Expect(':');
            result.AddMember(name, ParseValue());
            SkipWhitespaceAndComments();

            char next = Peek();

            if (next == ',') { index++; continue; }
            if (next == '}') { index++; return result; }

            throw Error($"Expected ',' or '}}' but found '{next}'");
        }
    }

    private JsonValue ParseArray()
    {
        var result = new JsonValue(JsonKind.Array, "");

        Expect('[');
        SkipWhitespaceAndComments();

        if (Peek() == ']')
        {
            index++;
            return result;
        }

        while (true)
        {
            result.AddItem(ParseValue());
            SkipWhitespaceAndComments();

            char next = Peek();

            if (next == ',') { index++; continue; }
            if (next == ']') { index++; return result; }

            throw Error($"Expected ',' or ']' but found '{next}'");
        }
    }

    private string ParseString()
    {
        Expect('"');
        var builder = new StringBuilder();

        while (true)
        {
            if (!MoreLeftToParse) {
                throw Error("Unterminated string");
            }

            char current = text[index++];

            if (current == '"') { return builder.ToString(); }

            if (current != '\\')
            {
                builder.Append(current);
                continue;
            }

            if (!MoreLeftToParse)
            {
                throw Error("Unterminated escape sequence");
            }

            AppendEscape(builder, text[index++]);
        }
    }

    private void AppendEscape(StringBuilder builder, char escaped)
    {
        switch (escaped)
        {
            case '"': builder.Append('"'); break;
            case '\\': builder.Append('\\'); break;
            case '/': builder.Append('/'); break;
            case 'b': builder.Append('\b'); break;
            case 'f': builder.Append('\f'); break;
            case 'n': builder.Append('\n'); break;
            case 'r': builder.Append('\r'); break;
            case 't': builder.Append('\t'); break;

            case 'u':
                if (index + 4 > text.Length || !ushort.TryParse(
                    text.Substring(index, 4),
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out ushort codePoint)) {
                    throw Error("Malformed \\u escape sequence");
                }

                builder.Append((char)codePoint);
                index += 4;
                break;

            default:
                throw Error($"Unsupported escape sequence '\\{escaped}'");
        }
    }

    private JsonValue ParseNumber()
    {
        int start = index;

        while (MoreLeftToParse && (char.IsDigit(text[index]) || text[index] is '-' or '+' or '.' or 'e' or 'E')) {
            index++;
        }

        if (start == index)
        {
            throw Error($"Unexpected character '{text[index]}'");
        }

        return new JsonValue(JsonKind.Number, text.Substring(start, index - start));
    }

    private JsonValue ParseKeyword(string keyword, JsonKind kind)
    {
        if (index + keyword.Length > text.Length || string.CompareOrdinal(text, index, keyword, 0, keyword.Length) != 0)
        {
            throw Error($"Expected '{keyword}'");
        }

        index += keyword.Length;
        return new JsonValue(kind, keyword);
    }

    private char Peek()
    {
        if (!MoreLeftToParse)
        {
            throw Error("Unexpected end of input");
        }

        return text[index];
    }

    private void Expect(char expected)
    {
        char actual = Peek();

        if (actual != expected) {
            throw Error($"Expected '{expected}' but found '{actual}'");
        }

        index++;
    }
}