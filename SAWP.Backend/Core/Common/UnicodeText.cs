using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Core.Common;

/// <summary>
/// OVR-16: a Vietnamese letter can be stored composed ("ễ" as one character, NFC) or decomposed ("e" plus separate accent
/// marks, NFD); both look the same. Only Vietnamese free text that SAWP checks or compares – person names and addresses –
/// is converted to NFC where it enters (<see cref="VietnameseTextAttribute"/> on request properties, the importers'
/// name and address cells). Every other field (codes, emails, phones, usernames, passwords, tokens) is read exactly as
/// typed: NFC also maps a few look-alike characters to ASCII (the Kelvin sign U+212A becomes "K"), which would let an
/// invalid code pass its check.
/// </summary>
public static class UnicodeText
{
    /// <summary>The composed (NFC) form; null stays null, text already in NFC is returned as is.</summary>
    public static string? Nfc(string? value) =>
        value == null || value.IsNormalized(NormalizationForm.FormC) ? value : value.Normalize(NormalizationForm.FormC);
}

/// <summary>Reads a JSON string as NFC; writes it unchanged. Used through <see cref="VietnameseTextAttribute"/>.</summary>
public sealed class NfcStringJsonConverter : JsonConverter<string>
{
    public override bool HandleNull => false;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        UnicodeText.Nfc(reader.GetString());

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

/// <summary>
/// OVR-16: marks a DTO property holding a person name or an address; the API reads it in the composed Unicode form
/// (NFC). Every FullName, GuardianName, Address and ResidentialArea property of a DTO carries it (checked by a unit test).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class VietnameseTextAttribute : JsonConverterAttribute
{
    public VietnameseTextAttribute() : base(typeof(NfcStringJsonConverter)) { }
}
