using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ReBoxed
{
    /// <summary>
    /// HUD for the prototype: a center crosshair that tints when a grabbable
    /// object is targeted, a context-sensitive prompt line, and a completion
    /// overlay shown by GoalTrigger.
    /// Uses legacy uGUI Text so no extra packages or font assets are required.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private Graphic crosshair;
        [SerializeField] private Text promptText;
        [SerializeField] private GameObject completionRoot;
        [Tooltip("Title screen shown when the scene starts (Play hides it).")]
        [SerializeField] private GameObject startRoot;
        [Tooltip("Full-screen black panel used for the fall transition.")]
        [SerializeField] private RectTransform fadeOverlay;

        [Header("Fall transition")]
        [SerializeField] private float wipeDownTime = 0.9f;
        [SerializeField] private float holdBlackTime = 0.35f;
        [SerializeField] private float revealTime = 0.7f;

        [Header("Crosshair")]
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.8f);
        [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.3f, 1f);

        [Header("Prompts")]
        [TextArea]
        [SerializeField] private string explorePrompt = "WASD move · Space jump\nAim at a cube and LMB to grab";
        [TextArea]
        [SerializeField] private string targetPrompt = "LMB: grab";
        [TextArea]
        [SerializeField] private string holdingPrompt = "Aim at a surface: the object moves there and resizes\nRMB + mouse: rotate (left/right turns or up/down tilts, one at a time) · LMB: let go";

        private bool targeting;
        private bool holding;

        /// <summary>True while the start or win screen is up: the player is frozen and the cursor stays free for the buttons.</summary>
        public static bool MenuOpen { get; private set; }

        private void Awake()
        {
            MenuOpen = false;
            if (completionRoot != null)
                completionRoot.SetActive(false);
            if (fadeOverlay != null)
                fadeOverlay.gameObject.SetActive(false);
            EnsureEventSystem();

            if (startRoot != null)
            {
                startRoot.SetActive(true);
                SetHudVisible(false);
                MenuOpen = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            Refresh();
        }

        public void SetTargeting(bool value)
        {
            targeting = value;
            Refresh();
        }

        public void SetHolding(bool value)
        {
            holding = value;
            if (value) targeting = false;
            Refresh();
        }

        public void ShowCompletion()
        {
            if (completionRoot != null)
                completionRoot.SetActive(true);
            if (promptText != null)
                promptText.gameObject.SetActive(false);
            if (crosshair != null)
                crosshair.gameObject.SetActive(false);

            MenuOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>
        /// Black screen sweeps down from the top (falling into the dark), calls
        /// atBlack while the screen is fully black, then slides away downward.
        /// Run it with StartCoroutine or yield return it from a coroutine.
        /// </summary>
        public IEnumerator FallTransition(Action atBlack)
        {
            if (fadeOverlay == null)
            {
                atBlack?.Invoke();
                yield break;
            }

            fadeOverlay.SetAsLastSibling();
            fadeOverlay.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / wipeDownTime)
            {
                SetFade(1f - Mathf.SmoothStep(0f, 1f, t), 1f); // bottom edge moves down
                yield return null;
            }
            SetFade(0f, 1f);
            yield return new WaitForSecondsRealtime(holdBlackTime);

            atBlack?.Invoke();
            yield return new WaitForSecondsRealtime(0.15f);

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / revealTime)
            {
                SetFade(0f, 1f - Mathf.SmoothStep(0f, 1f, t)); // top edge moves down
                yield return null;
            }
            fadeOverlay.gameObject.SetActive(false);
        }

        private void SetFade(float bottom, float top)
        {
            fadeOverlay.anchorMin = new Vector2(0f, bottom);
            fadeOverlay.anchorMax = new Vector2(1f, top);
            fadeOverlay.offsetMin = Vector2.zero;
            fadeOverlay.offsetMax = Vector2.zero;
        }

        /// <summary>UI clicks need an EventSystem with an input module that has actions.</summary>
        private static void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current != null ? EventSystem.current : FindFirstObjectByType<EventSystem>();
            if (es == null)
                es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null)
                module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null)
                module.AssignDefaultActions();
        }

        /// <summary>Play button: hide the title screen and hand control to the player.</summary>
        public void Play()
        {
            if (startRoot != null)
                startRoot.SetActive(false);
            SetHudVisible(true);
            MenuOpen = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SetHudVisible(bool visible)
        {
            if (crosshair != null) crosshair.gameObject.SetActive(visible);
            if (promptText != null) promptText.gameObject.SetActive(visible);
        }

        /// <summary>Restart button: reload the scene from the beginning.</summary>
        public void Restart()
        {
            MenuOpen = false;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
                SceneManager.LoadScene(scene.buildIndex);
            else
                SceneManager.LoadScene(scene.name);
        }

        private void Refresh()
        {
            if (crosshair != null)
                crosshair.color = targeting && !holding ? targetColor : idleColor;
            if (promptText != null)
                promptText.text = holding ? holdingPrompt : (targeting ? targetPrompt : explorePrompt);
        }
    }
}
