using System;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Newtonsoft.Json;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;
using SPTLeaderboard.Data.Response;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Integrations;
using SPTLeaderboard.Patches;
using SPTLeaderboard.Services;
using SPTLeaderboard.Seasonal;
using SPTLeaderboard.Utils;
using UnityEngine;

namespace SPTLeaderboard
{
    [BepInIncompatibility("com.seasonalcharacters.client")]
    [BepInIncompatibility("com.homelessginger.seasonalcharacter")]
    [BepInIncompatibility("com.mybutthasarash.menubypass")]
    [BepInIncompatibility("com.desze.uicleanup")]
    [BepInPlugin("harmonyzt.SPTLeaderboard", "SPTLeaderboard.Client", "5.2.0")]
    public class LeaderboardPlugin : BasePlugin
    {
        public static LeaderboardPlugin Instance { get; private set; }
        
        private Settings _settings;
        private IconSaver _iconSaver;
        
        private long? _nextInRaidHeartbeat;
        private long _inRaidHeartbeatIntervalMs;
        private System.Timers.Timer _preRaidCheckTimer;
        
        public bool cachedPlayerModelPreview;
        public bool engLocaleLoaded;
        public bool configLimitsUpdated;
#if DEBUG || BETA
        public Action Tick;
#endif
        public Action FixedTick;

        public static ManualLogSource logger;
        
        private static readonly object RaidDataLock = new();
        private static bool _isSendingRaidData;
        private static string _lastSentDataHash;
        private static DateTime _lastSentDataTime = DateTime.MinValue;
        private const int HASH_EXPIRY_SECONDS = 120;
        public static bool IsDebugLogsEnabled = false;
        public bool IsPMCSelected = true;
        public bool IsExecutedSuspiciousCommand = false;
        public bool HasOtherFikaPlayers;

        public RaidSettingsData SavedRaidSettingsData = new();
        private Harmony pauseModIntegration;

        public override void Load()
        {
            logger = Log;
            Utils.Logger.LogInfo("Loading...");
            
            #region Checking Headless
            
            if (!FikaInterop.IsCheckedFikaHeadless)
            {
                FikaInterop.CheckFikaHeadless(_ => { });
            }
            if (FikaInterop.FikaHeadless != null)
            {
                Utils.Logger.LogWarning("FIKA HEADLESS is found. SPTLeaderboard initialization disabled");
                return;
            }
            
            #endregion
            
            _settings = Settings.Create(Config);
#if DEBUG || BETA
            IsDebugLogsEnabled = _settings.DebugLogsEnabled.Value;
#endif
            EncryptionService.Create();
            LocalizationService.Create();
            Instance = this;
            ClassInjector.RegisterTypeInIl2Cpp<LeaderboardLoop>();
            ClassInjector.RegisterTypeInIl2Cpp<IconSaver>();
            ClassInjector.RegisterTypeInIl2Cpp<NetworkApiRequest>();
            
            new ProfileCreationPatch().Enable();
            new BackendSessionPatch().Enable();
            new CharacterSelectionPatch().Enable();
            new SeasonalRaidMatchingPatch().Enable();
            new WebsiteBoardPatch().Enable();
            new WebsiteBoardPendingPatch().Enable();
            new OpenMainMenuScreenPatch().Enable();
            new OpenInventoryScreenPatch().Enable();
            new OpenAcceptMatchScreenPatch().Enable();
            new OpenLoadingRaidScreenPatch().Enable();
            new OnStartRaidPatch().Enable();
            new OnEndRaidPatch().Enable();
            new HideoutAwakePatch().Enable();
            new OnApplyDamageInfoPatch().Enable();
            new OnInitPlayerPatch().Enable();
            new OnEnemyDamagePatch().Enable();
            new OnEnemyKillPatch().Enable();
            new OnPlayerAddedItem().Enable();
            new OnPlayerRemovedItem().Enable();
            new WeaponModdingScreenPatch().Enable();
            new TraderScreensGroupPatch().Enable();
            new RagfairScreenPatch().Enable();
            new ClickESideScreenPatch().Enable();
            new OnShotWeaponPatch().Enable();
            if (!FikaInterop.IsCheckedFikaCore)
            {
                FikaInterop.CheckFikaCore(callback =>
                {
                    if (!callback)
                    {
                        // FIKA in 2.2.4 override vanilla raid settings screen
                        new RaidSettingsHookPatch().Enable();
                        return;
                    } 

                    new OnCoopApplyShotFourPatch().Enable();
                    Utils.Logger.LogInfo("FIKA is found. Enable patch for hit hook");
                });
            }
            
            pauseModIntegration = new Harmony("harmonyzt.SPTLeaderboard");
            if (PauseModInterop.Loaded())
            {
                Utils.Logger.LogInfo("Pause Mod Is Loaded!!");
                try
                {
                    var pauseType = AccessTools.TypeByName("Pause.PauseController");
                    if (pauseType == null)
                    {
                        return;
                    }
        
                    var pauseMethod = AccessTools.Method(pauseType, "Pause");
                    var unpauseMethod = AccessTools.Method(pauseType, "Unpause");
        
                    if (pauseMethod == null)
                    {
                        return;
                    }
                    if (unpauseMethod == null)
                    {
                        return;
                    }
        
                    pauseModIntegration.Patch(
                        pauseMethod,
                        postfix: new HarmonyMethod(AccessTools.Method(typeof(PauseModInterop), nameof(PauseModInterop.OnPausePostfix)))
                    );
        
                    pauseModIntegration.Patch(
                        unpauseMethod,
                        postfix: new HarmonyMethod(AccessTools.Method(typeof(PauseModInterop), nameof(PauseModInterop.OnUnpausePostfix)))
                    );
        
                    Utils.Logger.LogInfo("Pause Mod Is Patched!");
                }
                catch (Exception ex)
                {
                    Utils.Logger.LogError($"Pause mod patching failed: {ex}");
                }
            }
            else
            {
                Utils.Logger.LogInfo("Pause Mod not loaded.");
            }
            
            AddComponent<LeaderboardLoop>();
            Utils.Logger.LogInfo("Successful loaded!");
        }

        internal void Update()
        {
            if (!SeasonalSession.IsActive)
            {
                return;
            }

            UpdateInRaidHeartbeat();
            HandleKeybind();
#if DEBUG || BETA
            Tick?.Invoke();
#endif
        }

        private void HandleKeybind()
        {
            bool allKeysPressed = Input.GetKey(KeyCode.LeftControl) &&
                                  Input.GetKey(KeyCode.LeftShift) &&
                                  Input.GetKey(KeyCode.D);
            if (allKeysPressed)
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    IsDebugLogsEnabled = !IsDebugLogsEnabled;
#if DEBUG || BETA
                    Settings.Instance.DebugLogsEnabled.Value = IsDebugLogsEnabled;
#endif
                    LocalizationService.NotificationWarning($"Advanced SPTLB Logs are: {IsDebugLogsEnabled}");
                }
            }
        }

        internal void FixedUpdate()
        {
            if (SeasonalSession.IsActive)
            {
                FixedTick?.Invoke();
            }
        }


        #region Icons
        
        /// <summary>
        /// Capture icon preview with PMC full body
        /// </summary>
        public void CreateIconFullBodyPlayer()
        {
            if (!_iconSaver)
            {
                _iconSaver = AddComponent<IconSaver>();
            }

            _iconSaver.CreateFullBodyIcon();
        }
        
        internal void RetryFullBodyIconInMenu()
        {
            if (_iconSaver)
                _iconSaver.RetryFullBodyIconInMenu();
        }

        /// <summary>
        /// Caching player model view for future actions
        /// </summary>
        public void CacheFullBodyPlayerModelView()
        {
            if (!_iconSaver)
            {
                _iconSaver = AddComponent<IconSaver>();
            }

            _iconSaver.CachePlayerModelView();
        }

        /// <summary>
        /// Capture icon preview only face 
        /// </summary>
        public void CreateIconPlayer()
        {
            if (!IsPMCSelected) return;
            
            if (!_iconSaver)
            {
                _iconSaver = AddComponent<IconSaver>();
            }
            
            _iconSaver.CreateIcon();
        }
        
        #endregion

        #region Network
        
        /// <summary>
        /// Sends the player's profile image to the server.
        /// </summary>
        /// <param name="texture">The texture containing the profile image to send.</param>
        /// <param name="isFullBody">
        /// Indicates whether the image is a full-body picture (<c>true</c>) or just an avatar/icon (<c>false</c>).
        /// </param>
        /// <remarks>
        /// The method encodes <paramref name="texture"/> to PNG, then to Base64, creates a JSON payload with 
        /// the player's ID and image type, and sends it to the server at <see cref="GlobalData.IconUrl"/>.
        /// On success, the <c>OnSuccess</c> callback is triggered; on failure, the <c>OnFail</c> callback is triggered.
        /// </remarks>
        public static void SendProfileIcon(Texture2D texture, bool isFullBody)
        {
            if (!Settings.CanSend)
                return;

            var request = NetworkApiRequest.Create(GlobalData.IconUrl);
            var session = PlayerHelper.GetSession();
            request.OnSuccess = (response, code) =>
            {
                Utils.Logger.LogInfo($"[SendProfileIcon] OnSuccess {response}");
            };

            request.OnFail = (error, code) =>
            {
                if (Settings.CanSend)
                    ServerErrorHandler.HandleError(error, code);
            };
                    
            byte[] imageData = texture.EncodeToPNG();
            var encodedImage = Convert.ToBase64String(imageData);
            var data = new ImageData
            {
                EncodedImage = encodedImage,
                PlayerId = session.Profile.Id,
                IsFullBody = isFullBody,
                Token = EncryptionService.Instance.Token
            };
            string jsonBody = JsonConvert.SerializeObject(data);
                    
#if DEBUG
            var logData = new ImageData
            {
                EncodedImage = "VeryMoreDataForLogsBlaBla",
                PlayerId = data.PlayerId,
                IsFullBody = data.IsFullBody,
                Token = data.Token
            };
            string logJsonBody = JsonConvert.SerializeObject(logData);
            Utils.Logger.LogWarning($"[SendProfileIcon] Data {logJsonBody}");
#endif
            request.SetData(jsonBody);
            request.Send();
        }
        
        /// <summary>
        /// Sends the raid and profile data to the server.
        /// </summary>
        /// <param name="data">An object containing the profile and raid data to be serialized and sent.</param>
        /// <remarks>
        /// The method serializes <paramref name="data"/> to JSON and sends it to the server at 
        /// <see cref="GlobalData.ProfileUrl"/>.
        /// On success, the <c>OnSuccess</c> callback is triggered; on failure, the <c>OnFail</c> callback is triggered.
        /// </remarks>
        public static void SendRaidData(object data)
        {
            if (!Settings.CanSend)
                return;

            _ = SendRaidDataAsync(data, SeasonalSession.Lifetime);
        }
        
        /// <summary>
        /// Sends the raid and profile data to the server (async version).
        /// </summary>
        private static async Task SendRaidDataAsync(object data, CancellationToken cancellationToken)
        {
            if (!Settings.CanSend)
                return;

            // Serialize and compute hash in background thread to avoid blocking main thread
            string jsonBody;
            string dataHash;
            
            try
            {
                (jsonBody, dataHash) = await Task.Run(() =>
                {
                    string json = JsonConvert.SerializeObject(data);
                    string hash = DataUtils.ComputeHash(json);
                    return (json, hash);
                }, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            
            if (cancellationToken.IsCancellationRequested || !Settings.CanSend)
                return;

            lock (RaidDataLock)
            {
                bool isHashExpired = (DateTime.Now - _lastSentDataTime).TotalSeconds > HASH_EXPIRY_SECONDS;
                
                if (_lastSentDataHash == dataHash && !isHashExpired)
                {
                    Utils.Logger.LogWarning("SendRaidData: Duplicate data detected, skipping send (same data already sent recently)");
                    return;
                }
                
                if (_isSendingRaidData)
                {
                    Utils.Logger.LogWarning("SendRaidData: Request already in progress, skipping duplicate call");
                    return;
                }
                
                _isSendingRaidData = true;
                _lastSentDataHash = dataHash;
                _lastSentDataTime = DateTime.Now;
            }

            var request = NetworkApiRequest.Create(GlobalData.ProfileUrl);
            request.OnSkipped = () =>
            {
                lock (RaidDataLock)
                {
                    _isSendingRaidData = false;
                    _lastSentDataHash = null;
                }
            };

            request.OnSuccess = (response, code) =>
            {
                lock (RaidDataLock)
                {
                    _isSendingRaidData = false;
                    
                    _lastSentDataTime = DateTime.Now;
                }
                
                Utils.Logger.LogInfo($"[SendRaidDataAsync] OnSuccess {response}");

                if (!Settings.CanSend)
                    return;

                try
                {
                    var responseData = JsonConvert.DeserializeObject<ResponseRaidData>(response.ToString());
                    
                    if (responseData.Response == "success")
                    {
                        _ = SeasonalSession.RefreshCardsAfterUploadAsync();

                        if (responseData.AddedToBalance > 0 && Settings.Instance.ShowPointsNotification.Value)
                        {
                            LocalizationService.Notification(LocalizationService.Instance.GetLocaleCoin(responseData.AddedToBalance));
                        }

                        if (responseData.BattlePassExp > 0 && Settings.Instance.ShowExperienceNotification.Value)
                        {
                            LocalizationService.Notification(LocalizationService.Instance.GetLocaleExperience(responseData.BattlePassExp));
                        }
                    }
                }
                catch (Exception)
                {
                    //
                }
            
            };

            request.OnFail = (error, code) =>
            {
                lock (RaidDataLock)
                {
                    _isSendingRaidData = false;

                    _lastSentDataHash = null;
                    _lastSentDataTime = DateTime.MinValue;
                }
                
                if (Settings.CanSend)
                    ServerErrorHandler.HandleError(error, code);
            };
            
#if DEBUG
            Utils.Logger.LogWarning($"[SendRaidDataAsync] Data {jsonBody}");
#endif
            
            request.SetData(jsonBody);
            request.Send();
        }
        
        /// <summary>
        /// Sends pre-raid data to the server.
        /// </summary>
        /// <param name="data">
        /// An object containing the pre-raid information to be serialized and sent, typically 
        /// an instance of <see cref="PreRaidData"/>.
        /// </param>
        /// <remarks>
        /// The method serializes <paramref name="data"/> to JSON and sends it to the server at 
        /// <see cref="GlobalData.PreRaidUrl"/>.
        /// On success, the <c>OnSuccess</c> callback is triggered; on failure, the <c>OnFail</c> callback is triggered.
        /// </remarks>
        public static void SendPreRaidData(object data)
        {
            if (!Settings.CanSend)
                return;

            var request = NetworkApiRequest.Create(GlobalData.PreRaidUrl);

            request.OnSuccess = (response, code) =>
            {
                Utils.Logger.LogInfo($"[SendPreRaidData] OnSuccess {response}");
            };

            request.OnFail = (error, code) =>
            {
                if (Settings.CanSend)
                    ServerErrorHandler.HandleError(error, code);
            };

            string jsonBody = JsonConvert.SerializeObject(data);
            
#if DEBUG
            Utils.Logger.LogWarning($"[SendPreRaidData] Data {jsonBody}");
#endif
            
            request.SetData(jsonBody);
            request.Send();
        }
        
        #endregion

        #region Timers
        
        /// <summary>
        /// Start the timer to update the heartbeat during the raid
        /// </summary>
        public void StartInRaidHeartbeat()
        {
            StopInRaidHeartbeat();
            HeartbeatSender.Send(PlayerState.IN_RAID);
            _inRaidHeartbeatIntervalMs = Math.Max(1, _settings.SupportInRaidConnectionTimer.Value) * 1000L;
            _nextInRaidHeartbeat = Environment.TickCount64 + _inRaidHeartbeatIntervalMs;
        }

        private void UpdateInRaidHeartbeat()
        {
            long now = Environment.TickCount64;
            if (_nextInRaidHeartbeat is not long dueAt || now < dueAt)
                return;

            _nextInRaidHeartbeat = now + _inRaidHeartbeatIntervalMs;
            if (PlayerHelper.HasRaidStarted())
                HeartbeatSender.SendInRaid();
        }

        /// <summary>
        /// Stop the timer to update the heartbeat during the raid
        /// </summary>
        public void StopInRaidHeartbeat()
        {
            _nextInRaidHeartbeat = null;
        }
        
        /// <summary>
        /// Disable the delay for preRaid check
        /// </summary>
        public void StopPreRaidCheckTimer()
        {
            if (_preRaidCheckTimer == null) return;
            
            _preRaidCheckTimer.Stop();
            _preRaidCheckTimer.Dispose();
            _preRaidCheckTimer = null;
        }
        #endregion
        
        public TrackingLoot TrackingLoot { get; } = new();
    }

    public class LeaderboardLoop : MonoBehaviour
    {
        public LeaderboardLoop(IntPtr pointer) : base(pointer) { }

        private void Update() => LeaderboardPlugin.Instance.Update();
        private void FixedUpdate() => LeaderboardPlugin.Instance.FixedUpdate();
    }
}
