using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTLeaderboard.Server.Models;
using SPTLeaderboard.Server.Utils;

namespace SPTLeaderboard.Server.Callbacks;

[Injectable]
public class InboxCallbacks(
    Seasonal.SeasonalSaves saves,
    SessionInboxChecks inboxChecks,
    InboxUtils inboxUtils,
    ILogger<InboxCallbacks> logger)
{
    public ValueTask<object> HandleInboxNotChecked(MongoId sessionId, string? output)
    {
        if (!saves.IsSeasonal(sessionId))
            return ValueTask.FromResult<object>(output ?? string.Empty);

        logger.LogDebug("[SPTLeaderboard] {SessionId} not checked", sessionId);
        if (!inboxChecks.TrySetSessionInboxState(sessionId, false))
        {
            logger.LogDebug("added {SessionId} to inbox checks", sessionId);
            inboxChecks.AddSessionInboxState(sessionId, false);
        }

        return new ValueTask<object>(output ?? string.Empty);
    }

    public ValueTask<object> HandleInboxChecked(MongoId sessionId, string? output)
    {
        if (!saves.IsSeasonal(sessionId))
            return ValueTask.FromResult<object>(output ?? string.Empty);

        logger.LogDebug("{SessionId} is checked", sessionId);
        Task.Run(() => inboxUtils.CheckInbox(sessionId));
        if (!inboxChecks.TrySetSessionInboxState(sessionId, true))
        {
            logger.LogDebug("added {SessionId} to inbox checks", sessionId);
            inboxChecks.AddSessionInboxState(sessionId, true);
        }
        return new ValueTask<object>(output ?? string.Empty);
    }
}
