using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SPTLeaderboard.Delivery;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Decides whether the website confirmed the perks that were sent.
/// </summary>
internal static class PerkReply
{
    internal static DeliveryResult Read(string payload, int code, string body, TimeSpan? retryAfter)
    {
        string error = $"HTTP {code}";
        return code switch
        {
            >= 200 and < 300 => ReadPerks(body) is { } saved && saved.SetEquals(ReadPerks(payload)!)
                ? new DeliveryResult(DeliveryOutcome.Confirmed)
                : new DeliveryResult(DeliveryOutcome.Uncertain, $"{error} without a confirmation"),
            // The selection belongs to a season that is over.
            409 => new DeliveryResult(DeliveryOutcome.Obsolete, error),
            429 => new DeliveryResult(DeliveryOutcome.RateLimited, error, retryAfter),
            >= 400 and < 500 => new DeliveryResult(DeliveryOutcome.Rejected, error, TimeSpan.FromMinutes(5)),
            _ => new DeliveryResult(DeliveryOutcome.Uncertain, error, retryAfter)
        };
    }

    private static HashSet<string>? ReadPerks(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("perks", out var perks)
                && perks.ValueKind == JsonValueKind.Array
                ? perks.EnumerateArray().Select(perk => perk.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
