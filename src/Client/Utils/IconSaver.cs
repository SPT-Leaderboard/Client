using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.PlayerIcons;
using EFT.UI;
using PlayerIcons;
using SPTLeaderboard.Data;
using UnityEngine;
using UnityEngine.UI;

namespace SPTLeaderboard.Utils
{
    public class IconSaver : MonoBehaviour
    {
        public IconSaver(IntPtr pointer) : base(pointer) { }

        private bool _fullBodyCaptureInProgress;
        private bool _retryFullBodyInMenu;
        private ItemIcon _presetIcon;
        private PlayerModelView _targetPlayerModelView;
        private readonly CancellationTokenSource _destroyCancellation = new();
        
        private GameObject clonePlayerModelViewObj;
        public GameObject cachedPlayerModelViewObj;
        
        /// <summary>
        /// Create icon with face player model 500*500
        /// </summary>
        public void CreateIcon()
        {
            var profile = PlayerHelper.GetProfile();

            IntVec2 textureSize = new IntVec2(500, 500);

            var request = new PlayerIconRequest(
                profile.Inventory.Equipment.CloneVisibleItem<InventoryEquipment>(),
                profile.Customization);
            _presetIcon = Singleton<PlayerIconCreator>.Instance.GetIconInternal(request, textureSize);

            if (_presetIcon.Sprite == null)
            {
                _presetIcon.Changed.Bind(IconChangedState);
            }
            else
            {
                LeaderboardPlugin.SendProfileIcon(_presetIcon.Sprite.texture, false);
                SaveSpriteAsPNG(GlobalData.LeaderboardIconPath, _presetIcon.Sprite);
            }
        }
        
        /// <summary>
        /// Create icon with full body player model 1295*2160
        /// </summary>
        public void CreateFullBodyIcon()
        {
            if (_fullBodyCaptureInProgress)
                return;

            _fullBodyCaptureInProgress = true;
            _retryFullBodyInMenu = false;
            _ = WaitForLoadingCompleteAsync(true, _destroyCancellation.Token);
        }

        internal void RetryFullBodyIconInMenu()
        {
            if (!_retryFullBodyInMenu || _fullBodyCaptureInProgress)
                return;

            _retryFullBodyInMenu = false;
            _fullBodyCaptureInProgress = true;
            _ = WaitForLoadingCompleteAsync(false, _destroyCancellation.Token);
        }
        
        /// <summary>
        /// Capture the preview render texture and save it as a PNG
        /// </summary>
        /// <param name="renderTexture"></param>
        /// <param name="filePath"></param>
        /// <returns></returns>
        private bool CaptureFromRenderTexture(RenderTexture renderTexture, string filePath)
        {
            RenderTexture currentActiveRT = RenderTexture.active;
            Texture2D texture2D = null;
            Texture2D croppedTexture = null;

            try
            {
                texture2D = new(renderTexture.width, renderTexture.height, TextureFormat.ARGB32, false);
                
                RenderTexture.active = renderTexture;
                
                texture2D.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
                
                texture2D.Apply();

                croppedTexture = CropCentered(texture2D);
                if (!croppedTexture)
                {
                    Logger.LogWarning("[FullBodyIcon] Preview rendered a transparent image; keeping the previous icon.");
                    return false;
                }
                
                byte[] bytes = croppedTexture.EncodeToPNG();
                
                RenderTexture.active = currentActiveRT;
                File.WriteAllBytes(filePath, bytes);
                Logger.LogInfo($"Saved fullbody icon in {filePath}");
                LeaderboardPlugin.SendProfileIcon(croppedTexture, true);
                
            }
            catch (Exception ex)
            {
                EFT.Communications.NotificationManager.DisplayMessageNotification("Error to save screenshot", ENotificationDurationType.Default, ENotificationIconType.Alert);
                Logger.LogError($"Error to save screenshot: {ex.Message}");
                Logger.LogError($"{ex.StackTrace}");
                return false;
            }
            finally
            {
                RenderTexture.active = currentActiveRT;
                if (croppedTexture && croppedTexture != texture2D)
                    Destroy(croppedTexture);
                if (texture2D)
                    Destroy(texture2D);
            }
            
            return true;
        }

        /// <summary>
        /// Method when player model initialized and loaded
        /// </summary>
        private bool CaptureFullBodyIcon()
        {
            var camera = _targetPlayerModelView.transform.Find("Camera_inventory")?.GetComponent<Camera>();
            var renderTexture = camera ? camera.targetTexture : null;
            if (!renderTexture)
                renderTexture = clonePlayerModelViewObj.GetComponent<RawImage>()?.texture?.TryCast<RenderTexture>();

            if (!camera && !renderTexture)
            {
                Logger.LogWarning("[FullBodyIcon] No preview camera or render texture");
                LogPreviewHierarchy();
                return false;
            }

            RenderTexture ownedTexture = null;
            var previousTarget = camera ? camera.targetTexture : null;
            var previousActive = RenderTexture.active;
            try
            {
                if (!renderTexture)
                {
                    ownedTexture = new RenderTexture(2160, 2160, 24, RenderTextureFormat.ARGB32);
                    renderTexture = ownedTexture;
                    Logger.LogDebugInfo("[FullBodyIcon] Rendering preview into a dedicated texture");
                }

                if (camera)
                {
                    camera.targetTexture = renderTexture;
                    camera.Render();
                }

                bool saved = CaptureFromRenderTexture(renderTexture, GlobalData.LeaderboardFullImagePath);
                if (!saved)
                    Logger.LogWarning("[FullBodyIcon] Full-body icon was not saved");
                return saved;
            }
            finally
            {
                if (camera)
                    camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                if (ownedTexture)
                    Destroy(ownedTexture);
            }
        }
        
        /// <summary>
        /// Create clone gameObject and place it in other gameObject
        /// </summary>
        public GameObject CreateClonedPlayerModelView()
        {
            GameObject prefab;
            if (cachedPlayerModelViewObj == null)
            {
                prefab = GameObject.Find("Common UI/Common UI/InventoryScreen/Overall Panel/LeftSide/CharacterPanel/PlayerModelView");
                Logger.LogError("CreateClonedPlayerModelView - Cache not exists, create from original obj");
            }
            else
            {
                prefab = cachedPlayerModelViewObj;
                Logger.LogDebugInfo("CreateClonedPlayerModelView - Using cached prefab.");
            }
            var flag = prefab == null;
            GameObject clonedPlayerModelObject;
            if (flag)
            {
                Logger.LogError("CreateClonedPlayerModelView - Prefab is null.");
                clonedPlayerModelObject = null;
            }
            else
            {
                GameObject copyPlayerModel = Instantiate(prefab, transform);
                copyPlayerModel.name = "[SPTLeaderboard] PlayerModelView";
                copyPlayerModel.transform.position = GetOffScreenPosition();
                var canvasGroup = copyPlayerModel.GetComponent<CanvasGroup>();
                if (!canvasGroup)
                    canvasGroup = copyPlayerModel.AddComponent<CanvasGroup>();
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                copyPlayerModel.SetActive(true);

                try
                {
                    Transform playerViewTransform = copyPlayerModel.transform.Find("PlayerMVObject");
                    
                    if (playerViewTransform != null)
                    {
                        GameObject playerViewObject = playerViewTransform.gameObject;
                        playerViewObject.SetActive(true);
                        Transform playerLightsTransform = playerViewObject.transform.Find("PlayerMVObjectLights");
                        if (playerLightsTransform != null)
                        {
                            GameObject playerLightObject = playerLightsTransform.gameObject;
                            playerLightObject.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                            playerLightObject.transform.localScale = new Vector3(1.2f, 2f, 1f);

                            Transform mainLightTransform = playerLightObject.transform.Find("Main Light (1)");
                            if (mainLightTransform != null)
                            {
                                GameObject mainLightObject = mainLightTransform.gameObject;
                                Light mainLight = mainLightObject.GetComponent<Light>();
                                mainLight.range = 3f;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Error while search obj in playerView\n{ex}");
                }
                
                clonedPlayerModelObject = copyPlayerModel;
            }
            return clonedPlayerModelObject;
        }
        
        /// <summary>
        /// Create clone gameObject and cache it in other gameObject
        /// </summary>
        public void CachePlayerModelView()
        {
            Logger.LogDebugWarning("CachePlayerModelView - Start caching...");
            
            GameObject prefab = GameObject.Find("Common UI/Common UI/InventoryScreen/Overall Panel/LeftSide/CharacterPanel/PlayerModelView");
            GameObject parent = GameObject.Find("Common UI/Common UI/MenuScreen");

            GameObject cachePlayerModel = Instantiate(prefab, parent.transform);
            cachePlayerModel.name = "[SPTLeaderboard][Cache] PlayerModelView";
            cachePlayerModel.SetActive(false);
            cachePlayerModel.transform.position = GetOffScreenPosition();
            cachedPlayerModelViewObj = cachePlayerModel;
            
            Logger.LogWarning("CachePlayerModelView - Cache created!");
            LeaderboardPlugin.Instance.cachedPlayerModelPreview = true;
        }

        #region Utils
        
        private void SaveSpriteAsPNG(string filePath, Sprite spriteToSave)
        {
            Texture2D texture = spriteToSave.texture;
            byte[] pngData = texture.EncodeToPNG();
            File.WriteAllBytes(filePath, pngData);
            Logger.LogInfo($"Saved player icon in {filePath}");
        }
        
        private void IconChangedState()
        {
            if (_presetIcon.Sprite)
            {
                LeaderboardPlugin.SendProfileIcon(_presetIcon.Sprite.texture, false);
                SaveSpriteAsPNG(GlobalData.LeaderboardIconPath, _presetIcon.Sprite);
            }
        }
        
        /// <summary>
        /// Used for search ideal size for crop
        /// </summary>
        /// <param name="original"></param>
        /// <returns></returns>
        private Texture2D CropToVisible(Texture2D original)
        {
            int width = original.width;
            int height = original.height;
            Color[] pixels = original.GetPixels();

            int left = width, right = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = pixels[y * width + x];
                    if (pixel.a > 0.01f || pixel.r + pixel.g + pixel.b > 0.01f)
                    {
                        if (x < left) left = x;
                        if (x > right) right = x;
                    }
                }
            }
            
            left = Mathf.Clamp(left, 0, width - 1);
            right = Mathf.Clamp(right, 0, width - 1);

            int croppedWidth = right - left + 1;
            int croppedHeight = height;

            if (croppedWidth <= 0 || croppedHeight <= 0)
            {
                Logger.LogWarning("[Screenshot] Nothing to crop horizontally, returning full image");
                return original;
            }

            if (left + croppedWidth > width)
            {
                Logger.LogError("[Screenshot] Cropping region is out of bounds");
                return original;
            }

            Texture2D cropped = new Texture2D(croppedWidth, croppedHeight, TextureFormat.ARGB32, false);
            cropped.SetPixels(original.GetPixels(left, 0, croppedWidth, croppedHeight));
            cropped.Apply();

            return cropped;
        }
        
        /// <summary>
        /// Cropping image by target size
        /// </summary>
        /// <param name="original"></param>
        /// <returns></returns>
        private Texture2D CropCentered(Texture2D original)
        {
            int targetWidth = Mathf.Min(1295, original.width);
            int targetHeight = original.height; // Keep full height

            int centerX = original.width / 2;
            int startX = centerX - (targetWidth / 2);

            // Clamp to avoid out-of-bounds
            startX = Mathf.Clamp(startX, 0, original.width - targetWidth);

            Color[] pixels = original.GetPixels(startX, 0, targetWidth, targetHeight);
            if (!Array.Exists(pixels, pixel => pixel.a > 0f))
                return null;

            Texture2D cropped = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false);
            cropped.SetPixels(pixels);
            cropped.Apply();

            return cropped;
        }
        
        /// <summary>
        /// Little latency for capture screenshot FullBody
        /// </summary>
        private async Task WaitForLoadingCompleteAsync(bool fromMatchConfirmation, CancellationToken cancellationToken)
        {
            bool saved = false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                clonePlayerModelViewObj = CreateClonedPlayerModelView();
                if (!clonePlayerModelViewObj)
                    return;

                HidePlayerModelExtraElements();
                _targetPlayerModelView = clonePlayerModelViewObj.GetComponentInChildren<PlayerModelView>();
                var profile = PlayerHelper.GetSession()?.GetProfileBySide(ESideType.Pmc);
                if (!_targetPlayerModelView || profile == null)
                {
                    Logger.LogWarning("[FullBodyIcon] Player model view or profile unavailable");
                    return;
                }

                var load = _targetPlayerModelView.Show(profile, null, null, 0f, null, false);
                Logger.LogDebugInfo(fromMatchConfirmation
                    ? "[FullBodyIcon] Starting PMC preview on the match confirmation screen"
                    : "[FullBodyIcon] Retrying PMC preview in the main menu");
                long deadline = Environment.TickCount64 + 15000;
                while (_targetPlayerModelView && !load.IsCompleted && Environment.TickCount64 < deadline)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Yield();
                }

                if (!_targetPlayerModelView || !load.IsCompleted ||
                    load.Status != Il2CppSystem.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Logger.LogWarning($"[FullBodyIcon] Model did not finish loading (status: {load.Status})");
                    return;
                }

                // Show completing does not guarantee that the preview body is ready.
                while (_targetPlayerModelView &&
                       (!_targetPlayerModelView.LoadingComplete || !_targetPlayerModelView.PlayerBody) &&
                       Environment.TickCount64 < deadline)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Yield();
                }

                if (!_targetPlayerModelView || !_targetPlayerModelView.LoadingComplete || !_targetPlayerModelView.PlayerBody)
                {
                    Logger.LogWarning("[FullBodyIcon] Preview body was not ready before capture timeout");
                    LogPreviewHierarchy();
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                if (clonePlayerModelViewObj)
                    saved = CaptureFullBodyIcon();
                else
                    Logger.LogWarning("[FullBodyIcon] Model view was destroyed before capture");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Logger.LogError($"[FullBodyIcon] Capture failed: {ex}");
            }
            finally
            {
                try
                {
                    if (_targetPlayerModelView)
                        _targetPlayerModelView.Close();
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"[FullBodyIcon] Failed to close preview: {ex}");
                }
                finally
                {
                    if (clonePlayerModelViewObj)
                        Destroy(clonePlayerModelViewObj);
                    clonePlayerModelViewObj = null;
                    _targetPlayerModelView = null;
                    _retryFullBodyInMenu = fromMatchConfirmation && !saved && !cancellationToken.IsCancellationRequested;
                    _fullBodyCaptureInProgress = false;
                }
            }
        }

        private void LogPreviewHierarchy()
        {
#if DEBUG
            if (!clonePlayerModelViewObj)
                return;

            var root = clonePlayerModelViewObj.transform;
            Logger.LogInfo($"[FullBodyIcon] Parent={root.parent.name}, active={root.gameObject.activeInHierarchy}, " +
                           $"LoadingComplete={(_targetPlayerModelView && _targetPlayerModelView.LoadingComplete)}, " +
                           $"PlayerBody={(_targetPlayerModelView && _targetPlayerModelView.PlayerBody)}");

            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                var path = node.name;
                for (var ancestor = node.parent; ancestor && ancestor != root; ancestor = ancestor.parent)
                    path = $"{ancestor.name}/{path}";

                var preview = node.GetComponent<PlayerModelView>();
                var image = node.GetComponent<RawImage>();
                var camera = node.GetComponent<Camera>();
                if (node == root || node.parent == root || preview || image || camera)
                {
                    Logger.LogInfo($"[FullBodyIcon] {path}: active={node.gameObject.activeInHierarchy}, " +
                                   $"view={preview != null}, imageTexture={(image ? image.texture?.name : null)}, " +
                                   $"cameraEnabled={camera && camera.enabled}, cameraTarget={(camera ? camera.targetTexture?.name : null)}");
                }
            }
#endif
        }

        private void OnDestroy()
        {
            _destroyCancellation.Cancel();
            _destroyCancellation.Dispose();
        }
        
        private Vector3 GetOffScreenPosition(float offset = 500f)
        {
            return new Vector3(Screen.width + offset, Screen.height / 2f, 0f);
        }
        
        private void SetChildActive(GameObject parent, string childName, bool isActive)
        {
            var flag = parent == null || string.IsNullOrEmpty(childName);
            if (!flag)
            {
                Transform transform = parent.transform.Find(childName);
                bool flag2 = transform != null;
                if (flag2)
                {
                    transform.gameObject.SetActive(isActive);
                }
                else
                {
                    Logger.LogError(childName + " not found in " + parent.name + ".");
                }
            }
        }
        
        public void HidePlayerModelExtraElements()
        {
            
            var flag = clonePlayerModelViewObj == null;
            if (flag)
            {
                Logger.LogWarning("HidePlayerModelExtraElements - modelObj is null.");
            }
            else
            {
                var iconsContainer = clonePlayerModelViewObj.transform.Find("IconsContainer");
                if (iconsContainer != null)
                    iconsContainer.gameObject.SetActive(false);

                foreach (var name in new[] { "IconsContainerLeft", "IconsContainerRight" })
                {
                    var container = clonePlayerModelViewObj.transform.Find(name);
                    if (container)
                        container.gameObject.SetActive(false);
                }

                SetChildActive(clonePlayerModelViewObj, "DragTrigger", false);
                SetChildActive(clonePlayerModelViewObj, "BottomField", false);
            }
        }
        
        #endregion
    }
}
