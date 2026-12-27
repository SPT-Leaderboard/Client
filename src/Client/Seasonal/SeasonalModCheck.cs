#nullable enable
using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using Newtonsoft.Json;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;
using SPTLeaderboard.Services;
using SPTLeaderboard.Utils;
using Controller = EFT.UI.CharacterSelectionScreen.CharacterSelectionScreenController;

namespace SPTLeaderboard.Seasonal;

internal static class SeasonalModCheck
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { DefaultRequestHeaders = { { "X-SPT-Mod", "SPTLeaderboard" } } };

    private static CharacterSelectionScreen? _screen;
    private static Controller? _controller;
    private static CharacterSelectionProfileData? _profile;
    private static CancellationTokenSource? _timeout;
    private static Task<string?>? _pending;
    private static bool _resuming;

    internal static void Track(CharacterSelectionScreen screen, Controller controller)
    {
        if (_controller?.Pointer != controller.Pointer || _screen != screen)
            Cancel();
        _screen = screen;
        _controller = controller;
    }

    internal static bool Defer(Controller controller, CharacterSelectionProfileData? profile)
    {
        if (_resuming || !Settings.Instance.EnableSendData.Value)
            return false;
        if (_screen == null || _controller?.Pointer != controller.Pointer)
        {
            Cancel();
            Warn("selection screen unavailable");
            return false;
        }
        if (_pending != null)
            return true;

        try
        {
            _controller = controller;
            _profile = profile;
            _timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            _pending = CheckAsync(_timeout.Token);
            return true;
        }
        catch (Exception ex)
        {
            Cancel();
            Warn(ex.GetType().Name);
            return false;
        }
    }

    // Capture game state before leaving the main thread. Only 699 stops selection.
    private static async Task<string?> CheckAsync(CancellationToken token)
    {
        try
        {
            var mods = DataUtils.GetLocalMods();
            var data = new
            {
                ver = GlobalData.Version,
                mods,
                isCasual = Settings.Instance.ModCasualMode.Value,
                isHardcore = Settings.Instance.IsHardcore.Value,
                token = EncryptionService.Instance.Token,
                password = EncryptionService.Instance.Password
            };
            string url = GlobalData.CheckModsUrl;
            mods.AddRange(await Task.Run(DataUtils.GetServerMods, token).ConfigureAwait(false));
            token.ThrowIfCancellationRequested();
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(JsonConvert.SerializeObject(data), Encoding.UTF8, "application/json");
            using var response = await Http.SendAsync(request, token).ConfigureAwait(false);
            if ((int)response.StatusCode == 699)
                return await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                Warn($"HTTP {(int)response.StatusCode}");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Warn(ex.GetType().Name);
        }
        return null;
    }

    internal static void Cancel()
    {
        _timeout?.Cancel();
        _timeout?.Dispose();
        _timeout = null;
        _pending = null;
        _profile = null;
    }

    internal static void Update()
    {
        if (_pending == null)
            return;
        if (_screen == null || !_screen.isActiveAndEnabled)
        {
            Cancel();
            return;
        }
        if (!_pending.IsCompleted && !_timeout!.IsCancellationRequested)
            return;

        var profile = _profile;
        var rejection = _pending.IsCompletedSuccessfully ? _pending.Result : null;
        if (_timeout!.IsCancellationRequested && rejection == null)
            Warn("timeout");
        Cancel();
        if (rejection != null)
        {
            ServerErrorHandler.HandleError(rejection, 699);
            return;
        }

        // Re-enter the original submit path, including the seasonal save link.
        _resuming = true;
        try { _ = _controller!.SubmitAsync(EGameMode.PvpSeason, profile); }
        finally { _resuming = false; }
    }

    private static void Warn(string reason) =>
        LeaderboardPlugin.logger.LogWarning($"Seasonal mod check unavailable ({reason}); allowing selection.");
}
