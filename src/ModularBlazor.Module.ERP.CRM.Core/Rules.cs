namespace ModularBlazor.Module.ERP.CRM.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>A phone number as people write it: digits with + - ( ) and spaces, 5 to 30 characters. Null when empty.</summary>
    public static string? Phone(string? phone)
    {
        var value = phone?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length is >= 5 and <= 30 && value.All(c => char.IsAsciiDigit(c) || c is '+' or '-' or '(' or ')' or ' ') && value.Count(char.IsAsciiDigit) >= 5
            ? value
            : throw new DomainException("A phone number has 5 to 30 characters: digits, spaces and + - ( ).");
    }

    /// <summary>An e-mail address: one @ with something either side and a dot after it, no spaces, at most 254 characters. Null when empty.</summary>
    public static string? Email(string? email)
    {
        var value = email?.Trim() ?? "";
        if (value.Length == 0) return null;
        var at = value.IndexOf('@');
        var ok = value.Length <= 254 && at > 0 && at == value.LastIndexOf('@') && value.IndexOf('.', at) > at + 1 && !value.EndsWith('.') && !value.Any(char.IsWhiteSpace);
        return ok ? value : throw new DomainException("That e-mail address is not valid.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }
}
