using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DreamDungeon
{
    /// <summary>
    /// Controller for the dedicated LoginScene (Boot -> LoginScene -> MainMenu).
    /// Handles UGS initialization, Auto Login when an existing session token exists,
    /// Guest / Google sign-in, and loads Player Database before navigating to MainMenu.
    /// </summary>
    public sealed class LoginSceneController : MonoBehaviour
    {
        private bool transitioning;

        private void Start()
        {
            EnsureCameraAndEventSystem();
            RectTransform safeRoot = EnsureCanvasAndSafeArea();

            if (AuthenticationManager.Instance == null)
            {
                new GameObject("AuthenticationManager").AddComponent<AuthenticationManager>();
            }
            AuthenticationManager.Instance.EnsureCompanionManagers();

            AccountUIManager accountUI = FindAnyObjectByType<AccountUIManager>() ?? gameObject.AddComponent<AccountUIManager>();
            accountUI.InitializeForLoginScene(safeRoot, OnLoginCompleted);
        }

        private void OnLoginCompleted()
        {
            if (transitioning) return;
            transitioning = true;
            SceneLoader.Load("MainMenu");
        }

        private static void EnsureCameraAndEventSystem()
        {
            if (Camera.main == null)
            {
                GameObject camObj = new GameObject("Main Camera", typeof(Camera));
                camObj.tag = "MainCamera";
                Camera cam = camObj.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.04f, 0.03f, 0.08f, 1f);
                cam.orthographic = true;
            }

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private static RectTransform EnsureCanvasAndSafeArea()
        {
            GameObject existingSafe = GameObject.Find("SafeAreaRoot");
            if (existingSafe != null)
            {
                return existingSafe.GetComponent<RectTransform>();
            }

            GameObject canvasObj = new GameObject("LoginCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject safeObj = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaController));
            safeObj.transform.SetParent(canvasObj.transform, false);
            RectTransform rt = safeObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }
    }
}
