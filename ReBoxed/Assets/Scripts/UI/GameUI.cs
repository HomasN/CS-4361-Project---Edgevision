using UnityEngine;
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

        [Header("Crosshair")]
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.8f);
        [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.3f, 1f);

        [Header("Prompts")]
        [TextArea]
        [SerializeField] private string explorePrompt = "WASD move · Space jump\nAim at a cube and LMB to grab";
        [TextArea]
        [SerializeField] private string targetPrompt = "LMB: grab";
        [TextArea]
        [SerializeField] private string holdingPrompt = "Aim at a surface: the object moves there and resizes\nRMB + mouse: turn · Scroll: tilt · LMB: let go";

        private bool targeting;
        private bool holding;

        /// <summary>True while the win screen is up: the cursor stays free so the Restart button can be clicked.</summary>
        public static bool MenuOpen { get; private set; }

        private void Awake()
        {
            MenuOpen = false;
            if (completionRoot != null)
                completionRoot.SetActive(false);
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
