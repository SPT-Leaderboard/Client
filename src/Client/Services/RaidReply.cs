#nullable enable
using System;
using System.Text.Json;
using SPTLeaderboard.Delivery;

namespace SPTLeaderboard.Services;

/// <summary>
/// Decides whether an API reply confirms that a raid was saved.
/// </summary>
internal static class RaidReply
{
    internal const int TooManyRequests = 801;

    // The API accepts one request per 60 seconds and answers 801 to anything faster.
    internal static readonly TimeSpan RateLimit = TimeSpan.FromSeconds(65);

    internal static DeliveryResult Read(DeliveryRecord record, int code, string? body, TimeSpan? retryAfter,
        long now)
    {
        if (code is >= 200 and < 300)
            return IsConfirmation(record, body)
                ? new DeliveryResult(DeliveryOutcome.Confirmed)
                : new DeliveryResult(DeliveryOutcome.Uncertain, $"HTTP {code} without a confirmation");

        if (code == TooManyRequests)
        {
            // The same code is used for the rate limit and for a repeat of the last saved raid.
            // Once the limit has expired, only the repeat is left.
            bool limitExpired = record.RateLimitedAt is { } since && now - since >= RateLimit.TotalMilliseconds;
            return record.Uncertain && limitExpired
                ? new DeliveryResult(DeliveryOutcome.PresumedDelivered)
                : new DeliveryResult(DeliveryOutcome.RateLimited, "HTTP 801", RateLimit);
        }

        if (code == 429)
            return new DeliveryResult(DeliveryOutcome.RateLimited, "HTTP 429", Longest(retryAfter, RateLimit));

        // Refusals are sent before any statistics are written. The JSON check excludes error pages of a proxy.
        if (code is 400 or 403 or 409 or 699 or 707 or (>= 709 and <= 713) or 715 or 777 && IsObject(body))
            return new DeliveryResult(DeliveryOutcome.Invalid, $"HTTP {code}", TimeSpan.FromMinutes(5));

        if (code is >= 400 and < 500 or >= 600)
            return new DeliveryResult(DeliveryOutcome.Rejected, $"HTTP {code}", TimeSpan.FromMinutes(5));

        return new DeliveryResult(DeliveryOutcome.Uncertain, $"HTTP {code}", retryAfter);
    }

    private static bool IsConfirmation(DeliveryRecord record, string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return false;

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            string? status = Text(root, "status");
            if (root.TryGetProperty("raid_id", out _))
            {
                return root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True
                    && string.Equals(Text(root, "raid_id"), record.Id, StringComparison.OrdinalIgnoreCase)
                    && status is "saved" or "already_processed";
            }

            // The current API does not know raid_id and names the player instead.
            return status == "success" && Text(root, "playerId") == record.Profile;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsObject(string? body)
    {
        try
        {
            using var document = JsonDocument.Parse(body ?? "");
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static TimeSpan Longest(TimeSpan? first, TimeSpan second) =>
        first is { } value && value > second ? value : second;
}
