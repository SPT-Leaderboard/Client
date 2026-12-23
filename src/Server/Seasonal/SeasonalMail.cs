using System.Text.Json;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Contents of the letters sent by modifiers, embedded in the server DLL from seasonal-mail.json.
/// </summary>
internal sealed record SeasonalMail(Dictionary<string, SeasonalLetter> Letters)
{
    private const string FileName = "seasonal-mail.json";

    internal static SeasonalMail Load()
    {
        using var source = typeof(SeasonalMail).Assembly.GetManifestResourceStream(FileName)!;

        return JsonSerializer.Deserialize<SeasonalMail>(source, JsonSerializerOptions.Web)
            is { Letters: not null } mail
            ? mail
            : throw new InvalidDataException($"SPTLB: expected letters in {FileName}");
    }
}

internal sealed record SeasonalLetter(string Text, bool Once, Dictionary<string, int> Items);
