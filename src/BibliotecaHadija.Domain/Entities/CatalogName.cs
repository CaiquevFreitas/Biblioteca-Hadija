using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace BibliotecaHadija.Domain.Entities;

public sealed class CatalogName
{
    public CatalogName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('\0') || !System.Text.Unicode.Utf16.IsValid(name))
            throw new ValidationException("Informe um nome válido.");

        Value = name.Trim();
        Normalized = Normalize(Value);
        if (string.IsNullOrWhiteSpace(Normalized))
            throw new ValidationException("Informe um nome válido.");
    }

    public string Value { get; }
    public string Normalized { get; }

    public static string Normalize(string value)
    {
        var result = new StringBuilder();
        foreach (var rune in value.Trim().Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.NonSpacingMark)
                result.Append(rune);
        }

        return result.ToString().ToUpperInvariant().Normalize();
    }
}
