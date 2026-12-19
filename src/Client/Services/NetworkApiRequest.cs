using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;
using SPTLeaderboard.Utils;
using UnityEngine;
using Logger = SPTLeaderboard.Utils.Logger;

namespace SPTLeaderboard.Services
{
    public class NetworkApiRequest : MonoBehaviour
    {
        private static readonly HttpClient Client = new(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            UseCookies = false
        })
        {
            Timeout = Timeout.InfiniteTimeSpan,
            DefaultRequestHeaders = { { "X-SPT-Mod", "SPTLeaderboard" } }
        };

        private static readonly Dictionary<string, DateTime> SentReports = new();
        private static readonly object ReportLock = new();
        private static readonly TimeSpan ReportDeduplicationWindow = TimeSpan.FromSeconds(120);

        private readonly CancellationTokenSource _destroyCancellation = new();
        private string _url;
        private string _jsonBody;
        private HttpMethod _method;
        private int _maxRetries = 2;
        private bool _started;

        internal Action OnSkipped;
        public Action<string, long> OnSuccess;
        public Action<string, long> OnFail;

        public NetworkApiRequest(IntPtr pointer) : base(pointer) { }

        public static NetworkApiRequest Create(string url) => Create(url, HttpMethod.Post);

        public static NetworkApiRequest CreateGet(string url) => Create(url, HttpMethod.Get);

        private static NetworkApiRequest Create(string url, HttpMethod method)
        {
            Logger.LogDebugWarning($"[{method}] Request Url -> '{url}'");
            var obj = new GameObject("[SPTLeaderboard] NetworkRequest");
            DontDestroyOnLoad(obj);
            var request = obj.AddComponent<NetworkApiRequest>();
            request._url = url;
            request._method = method;
            return request;
        }

        public void SetData(string jsonBody) => _jsonBody = jsonBody;

        public void SetMaxRetries(int maxRetries) => _maxRetries = maxRetries;

        public void Send()
        {
            if (_started)
                return;

            _started = true;
            _ = RunAsync(_destroyCancellation.Token);
        }

        private async Task RunAsync(CancellationToken destroyed)
        {
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(destroyed, Seasonal.SeasonalSession.Lifetime);
            var cancellationToken = lifetime.Token;
            bool completed = false;
            try
            {
                if (!Settings.CanSend)
                {
                    Logger.LogDebugWarning("Leaderboard inactive, skipping request");
                    return;
                }

                if (_method == HttpMethod.Post && string.IsNullOrEmpty(_jsonBody))
                {
                    Logger.LogWarning("Data is null or empty, skipping POST request");
                    return;
                }

                string reportKey = null;
                if (_method == HttpMethod.Post && _url == GlobalData.ProfileUrl)
                {
                    reportKey = $"{_url}:{await DataUtils.ComputeHashAsync(_jsonBody, cancellationToken)}";
                    lock (ReportLock)
                    {
                        if (SentReports.TryGetValue(reportKey, out DateTime sentAt))
                        {
                            if (DateTime.UtcNow - sentAt <= ReportDeduplicationWindow)
                            {
                                Logger.LogWarning($"Duplicate data detected for URL {_url}, skipping send");
                                return;
                            }

                            SentReports.Remove(reportKey);
                        }
                    }
                }

                var (success, body, code) = await SendWithRetriesAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (!Settings.CanSend) return;
                completed = true;
                if (success)
                {
                    if (reportKey != null)
                    {
                        lock (ReportLock)
                            SentReports[reportKey] = DateTime.UtcNow;
                    }

                    OnSuccess?.Invoke(body, code);
                }
                else
                {
                    Logger.LogWarning($"OnFail response {body}");
                    OnFail?.Invoke(body, code);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The request was destroyed or the player switched profiles.
            }
            catch (Exception ex)
            {
                Logger.LogError($"[{_method}] Request to '{_url}' failed: {ex.Message}");
            }
            finally
            {
                if (!completed) OnSkipped?.Invoke();
                if (this)
                    Destroy(gameObject);
            }
        }

        private async Task<(bool Success, string Body, long Code)> SendWithRetriesAsync(
            CancellationToken cancellationToken)
        {
            int timeoutSeconds = Settings.Instance.ConnectionTimeout.Value;
            for (int attempt = 0; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Settings.CanSend) return (false, "Inactive profile", 0);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                if (timeoutSeconds > 0)
                    timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                long code = 0;
                try
                {
                    Logger.LogDebugWarning($"Request ID = {Guid.NewGuid()}");
                    using var request = new HttpRequestMessage(_method, _url);
                    if (_method == HttpMethod.Post)
                        request.Content = new StringContent(_jsonBody, Encoding.UTF8, "application/json");

                    using var response = await Client.SendAsync(request, timeout.Token);
                    code = (long)response.StatusCode;
                    string body = await response.Content.ReadAsStringAsync(timeout.Token);
                    if (!response.IsSuccessStatusCode && string.IsNullOrEmpty(body))
                        body = response.ReasonPhrase ?? "Unknown error";

                    return (response.IsSuccessStatusCode, body, code);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
                {
                    if (attempt >= _maxRetries)
                        return (false, "Request timed out", code);

                    Logger.LogDebugWarning($"Timeout, retrying {attempt + 1}/{_maxRetries}...");
                    await Task.Delay(TimeSpan.FromSeconds(0.5), cancellationToken);
                }
                catch (HttpRequestException ex)
                {
                    return (false, ex.Message, code);
                }
            }
        }

        private void OnDestroy()
        {
            _destroyCancellation.Cancel();
            _destroyCancellation.Dispose();
        }
    }
}
