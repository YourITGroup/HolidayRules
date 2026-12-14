namespace HolidayRules.Evaluation;

/// <summary>Chooses one name from a map of language to name.</summary>
internal static class NameChooser
{
    /// <summary>
    /// For each of <paramref name="languages"/> in order, the name for that language (case-insensitive), then for its
    /// base language (<c>de</c> for <c>de-AT</c>); then the same for <paramref name="ownLanguage"/> (the country's
    /// first <c>langs</c> entry); then the first name in <paramref name="names"/>. Null only when there are no names.
    /// </summary>
    public static string? Choose(
        IReadOnlyList<KeyValuePair<string, string>> names, IReadOnlyList<string> languages, string? ownLanguage)
    {
        if (names.Count == 0) return null;

        foreach (var language in languages)
        {
            if (Find(names, language) is { } name) return name;
        }

        if (ownLanguage is not null && Find(names, ownLanguage) is { } own) return own;

        return names[0].Value;
    }

    private static string? Find(IReadOnlyList<KeyValuePair<string, string>> names, string language)
    {
        if (string.IsNullOrEmpty(language)) return null;
        if (Exact(names, language) is { } exact) return exact;

        var dash = language.IndexOf('-');
        return dash > 0 ? Exact(names, language[..dash]) : null;
    }

    private static string? Exact(IReadOnlyList<KeyValuePair<string, string>> names, string language)
    {
        foreach (var (key, value) in names)
        {
            if (string.Equals(key, language, StringComparison.OrdinalIgnoreCase)) return value;
        }

        return null;
    }
}
