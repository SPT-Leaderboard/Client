using System.Text.Json;

namespace SPTLeaderboard.Server;

internal sealed class WebsiteConfig
{
    internal const string DefaultBaseUrl = "https://sptlb.katrinfoxvr.com";
    public string BaseUrl { get; init; } = DefaultBaseUrl;

    internal static string Site { get; private set; } = DefaultBaseUrl;

    internal static void Load()
    {
        var folder = Path.GetDirectoryName(typeof(WebsiteConfig).Assembly.Location)
            ?? Path.Combine("user", "mods", "SPT-Leaderboard");
        var path = Path.Combine(folder, "website.json");
        if (!File.Exists(path))
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new WebsiteConfig(), new JsonSerializerOptions { WriteIndented = true }));
            return;
        }

        var config = JsonSerializer.Deserialize<WebsiteConfig>(File.ReadAllText(path));
        if (!Uri.TryCreate(config?.BaseUrl, UriKind.Absolute, out var site)
            || site.Scheme != Uri.UriSchemeHttps || site.UserInfo.Length != 0
            || site.Query.Length != 0 || site.Fragment.Length != 0)
            throw new InvalidDataException($"SPTLB: expected an HTTPS BaseUrl in {path}");

        Site = site.AbsoluteUri.TrimEnd('/');
    }
}
