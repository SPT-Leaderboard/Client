using System.Text.Json;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Contents of the letters sent by modifiers, editable in seasonal-mail.json beside the server DLL.
/// </summary>
internal sealed record SeasonalMail(Dictionary<string, SeasonalLetter> Letters)
{
    private const string FileName = "seasonal-mail.json";

    internal static SeasonalMail Load()
    {
        var assembly = typeof(SeasonalMail).Assembly;
        var folder = Path.GetDirectoryName(assembly.Location) ?? Path.Combine("user", "mods", "SPT-Leaderboard");
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            using var source = assembly.GetManifestResourceStream(FileName)!;
            using var target = File.Create(path);
            source.CopyTo(target);
        }

        return JsonSerializer.Deserialize<SeasonalMail>(File.ReadAllText(path), JsonSerializerOptions.Web)
            is { Letters: not null } mail
            ? mail
            : throw new InvalidDataException($"SPTLB: expected letters in {path}");
    }
}

internal sealed record SeasonalLetter(string Text, bool Once, Dictionary<string, int> Items);
