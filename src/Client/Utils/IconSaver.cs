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
using SPTushonka.Reflection.Utils;
using SPTLeaderboard.Data;
using UnityEngine;
using UnityEngine.UI;

namespace SPTLeaderboard.Utils
{
    public class IconSaver : MonoBehaviour
    {
        public IconSaver(IntPtr pointer) : base(pointer) { }

        private bool _isShowed;
        private ItemIcon _presetIcon;
        private PlayerModelView _targetPlayerModelView;
        private readonly CancellationTokenSource _destroyCancellation = new();
        
        public GameObject clonePlayerModelViewObj;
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
            if (clonePlayerModelViewObj != null)
            {
                _targetPlayerModelView = clonePlayerModelViewObj.GetComponentInChildren<PlayerModelView>();
                if (_targetPlayerModelView)
                {
                    if (!_isShowed)
                    {
                        IEftSession backEndSession = PatchConstants.BackEndSession;
                        if (backEndSession?.Profile != null)
                        {
                            _ = WaitForLoadingCompleteAsync(_destroyCancellation.Token);
                            _ = _targetPlayerModelView.Show(PatchConstants.BackEndSession.Profile, null, null, 0f, null, false);
                        }
                        else
                        {
                            Logger.LogError("CreateFullIcon - BackEndSession.Profile is null. Cannot show player model view.");
                        } 
                    }
                    else
                    {
                        PlayerModelLoaded();
                    }
                }
                else
                {
                    Logger.LogWarning("Not found component PlayerModelView");
                }
            }
        }
        
        /// <summary>
        /// Capture screenshot from raw image and save by path
        /// </summary>
        /// <param name="rawImage"></param>
        /// <param name="filePath"></param>
        /// <returns></returns>
        private async Task<bool> CaptureFromRenderTextureAsync(RawImage rawImage, string filePath, CancellationToken cancellationToken = default)
        {
            Texture source = rawImage.texture;
            if (source is not RenderTexture renderTexture)
            {
                Logger.LogError("The texture in RawImage is not a RenderTexture!");
                return false;
            }
            
            RenderTexture currentActiveRT = RenderTexture.active;

            try
            {
                Texture2D texture2D = new(renderTexture.width, renderTexture.height, TextureFormat.ARGB32, false);
                
                RenderTexture.active = renderTexture;
                
                texture2D.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
                
                texture2D.Apply();

                Texture2D croppedTexture = CropCentered(texture2D);
                
                LeaderboardPlugin.SendProfileIcon(croppedTexture, true);
                
                byte[] bytes = croppedTexture.EncodeToPNG();
                
                // Yield to allow other operations before file write
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                File.WriteAllBytes(filePath, bytes);
                
                Destroy(texture2D);
                Destroy(croppedTexture);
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
            }
            
            return true;
        }

        /// <summary>
        /// Method when player model initialized and loaded
        /// </summary>
        public void PlayerModelLoaded()
        {
            _ = PlayerModelLoadedAsync(_destroyCancellation.Token);
        }

        private async Task PlayerModelLoadedAsync(CancellationToken cancellationToken = default)
        {
            RawImage rawImage = clonePlayerModelViewObj.GetComponent<RawImage>();

            if (rawImage)
            {
                bool success = await CaptureFromRenderTextureAsync(rawImage, GlobalData.LeaderboardFullImagePath, cancellationToken);
                
                if (success)
                {
                    Logger.LogInfo("Saved fullbody icon");
                }
                else
                {
                    Logger.LogWarning("Not saved fullbody icon");
                }
            }
            else
            {
                Logger.LogWarning("RawImage not found in PlayerModelView");
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                _isShowed = false;
                _targetPlayerModelView?.Close();
                Destroy(clonePlayerModelViewObj);
                clonePlayerModelViewObj = null;
                _targetPlayerModelView = null;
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
                Logger.LogWarning("CreateClonedPlayerModelView - Prefab is cache.");
            }
            GameObject parent = GameObject.Find("Menu UI/UI/Matchmaker Time Has Come");
            
            var flag = parent == null || prefab == null;
            GameObject clonedPlayerModelObject;
            if (flag)
            {
                Logger.LogError("CreateClonedPlayerModelView - Parent or Prefab is null.");
                clonedPlayerModelObject = null;
            }
            else
            {
                GameObject copyPlayerModel = Instantiate(prefab, parent.transform);
                copyPlayerModel.name = "[SPTLeaderboard] PlayerModelView";
                copyPlayerModel.SetActive(true);
                copyPlayerModel.transform.position = GetOffScreenPosition();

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
            const int targetWidth = 1295;
            int targetHeight = original.height; // Keep full height

            if (original.width < targetWidth)
            {
                Logger.LogWarning("Original width is less than target width. Returning original.");
                return original;
            }

            int centerX = original.width / 2;
            int startX = centerX - (targetWidth / 2);

            // Clamp to avoid out-of-bounds
            startX = Mathf.Clamp(startX, 0, original.width - targetWidth);

            Color[] pixels = original.GetPixels(startX, 0, targetWidth, targetHeight);
            Texture2D cropped = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false);
            cropped.SetPixels(pixels);
            cropped.Apply();

            return cropped;
        }
        
        /// <summary>
        /// Little latency for capture screenshot FullBody
        /// </summary>
        private async Task WaitForLoadingCompleteAsync(CancellationToken cancellationToken = default)
        {
            while (!_targetPlayerModelView.LoadingComplete && !cancellationToken.IsCancellationRequested)
            {
                await Task.Yield();
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            _isShowed = true;
            await Task.Delay(TimeSpan.FromSeconds(2f), cancellationToken);

            if (!cancellationToken.IsCancellationRequested)
            {
                PlayerModelLoaded();
            }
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
                SetChildActive(clonePlayerModelViewObj, "IconsContainer", false);
                SetChildActive(clonePlayerModelViewObj, "DragTrigger", false);
                SetChildActive(clonePlayerModelViewObj, "BottomField", false);
            }
        }
        
        #endregion
    }
}
