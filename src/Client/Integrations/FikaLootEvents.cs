using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Integrations
{
    /// <summary>
    /// Subscribes to Fika 3.0 without requiring Fika.Core.dll in single-player installations.
    /// </summary>
    internal sealed class FikaLootEvents
    {
        private const string FikaPlayerTypeName = "Fika.Core.Main.Players.FikaPlayer";
        private const string CoopGameTypeName = "Fika.Core.Main.GameMode.CoopGame";
        private const string CoopHandlerTypeName = "Fika.Core.Main.Components.CoopHandler";

        private readonly List<(PropertyInfo Property, Delegate Callback)> _subscriptions = new();
        private readonly Player _localPlayer;
        private readonly Action<Player> _onExtracted;

#if DEBUG
        internal string Role { get; private set; } = "Fika/unknown";
#endif

        private FikaLootEvents(Player localPlayer, Action<Player> onExtracted)
        {
            _localPlayer = localPlayer;
            _onExtracted = onExtracted;
        }

        internal static FikaLootEvents Subscribe(Player player, Action<Player> onExtracted, Action<Player> onDeath)
        {
            var playerType = player.GetType();
            if (playerType.FullName != FikaPlayerTypeName)
                return null;

            var events = new FikaLootEvents(player, onExtracted);
            try
            {
                var gameType = playerType.Assembly.GetType(CoopGameTypeName);
#if DEBUG
                var utilsType = playerType.Assembly.GetType("Fika.Core.Main.Utils.FikaBackendUtils");
                events.Role = "Fika/" + utilsType?.GetProperty("ClientType")?.GetValue(null);
#endif
                events.AddHandler(gameType.GetProperty("MainPlayerExtracted"), events.OnPlayerExtracted);
                events.AddHandler(playerType.GetProperty("OnPlayerDeath"), onDeath);
            }
            catch (Exception ex)
            {
                events.Unsubscribe();
                LogFailure("hooks unavailable", ex);
            }

            // The local dogtag is regenerated even if the event hooks are unavailable.
            return events;
        }

        private void OnPlayerExtracted(Player player)
        {
            try
            {
                if (!player || !_localPlayer || !player.IsYourPlayer || player.Pointer != _localPlayer.Pointer)
                    return;

                if (player.Profile?.Id == _localPlayer.Profile?.Id && HasExtracted(player))
                    _onExtracted(player);
            }
            catch (Exception ex)
            {
                LogFailure("extraction", ex);
            }
        }

        private bool HasExtracted(Player player)
        {
            var playerType = _localPlayer.GetType();
            var handlerType = playerType.Assembly.GetType(CoopHandlerTypeName);
            var tryGetHandler = handlerType.GetMethod("TryGetCoopHandler");
            var arguments = new object[1];
            if (tryGetHandler.Invoke(null, arguments) is not true)
                return false;

            var game = handlerType.GetProperty("LocalGameInstance").GetValue(arguments[0]);
            if (game == null)
                return false;

            var gameType = playerType.Assembly.GetType(CoopGameTypeName);
            var extractedPlayers = gameType.GetProperty("ExtractedPlayers").GetValue(game) as List<int>;
            var netId = (int)playerType.GetField("NetId").GetValue(player);
            if (extractedPlayers == null || !extractedPlayers.Contains(netId))
                return false;

            var status = gameType.GetProperty("ExitStatus").GetValue(game);
            return status is ExitStatus.Survived or ExitStatus.Runner or ExitStatus.Transit;
        }

        // Fika exposes delegate properties. Preserve callbacks registered by other mods.
        private void AddHandler(PropertyInfo property, Action<Player> callback)
        {
            var handler = Delegate.CreateDelegate(property.PropertyType, callback.Target, callback.Method);
            var existing = (Delegate)property.GetValue(null);
            property.SetValue(null, Delegate.Combine(existing, handler));
            _subscriptions.Add((property, handler));
        }

        internal void Unsubscribe()
        {
            foreach (var (property, callback) in _subscriptions)
            {
                try
                {
                    var existing = (Delegate)property.GetValue(null);
                    property.SetValue(null, Delegate.Remove(existing, callback));
                }
                catch (Exception ex)
                {
                    LogFailure("detach", ex);
                }
            }

            _subscriptions.Clear();
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void LogFailure(string action, Exception error)
        {
#if DEBUG
            var message = $"[TrackingLoot] Fika {action}: {error.GetType().Name}";
            if (action == "hooks unavailable")
                Logger.LogWarning(message);
            else
                Logger.LogDebugInfo(message);
#endif
        }
    }
}
