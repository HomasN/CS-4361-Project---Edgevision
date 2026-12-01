using UnityEngine;

namespace Edgevision
{
    /// <summary>
    /// A two-panel sliding door. The panels slide apart along the wall when the
    /// door opens and back together when it closes.
    ///
    ///  - Proximity: opens when the player walks up to it (Level 1 exit).
    ///  - Button:    open only while ALL linked PressureButtons are pressed at
    ///               the same time (stand on one, leave boxes on the others).
    ///
    /// A fully open door stays open while the player stands in the doorway, but
    /// once a door starts closing it finishes closing before it can open again.
    /// The door's pivot is the bottom-centre of the opening.
    /// </summary>
    public class LevelDoor : MonoBehaviour
    {
        public enum OpenMode { Proximity, Button }

        [SerializeField] private OpenMode mode = OpenMode.Proximity;
        [SerializeField] private Transform player;
        [SerializeField] private PressureButton[] buttons;

        [Header("Panels")]
        [SerializeField] private Transform leftPanel;
        [SerializeField] private Transform rightPanel;
        [Tooltip("How far each panel slides sideways when fully open.")]
        [SerializeField] private float slideDistance = 1f;
        [SerializeField] private float doorHeight = 2.6f;

        [Header("Behaviour")]
        [Tooltip("Proximity mode: horizontal distance from the door at which it opens.")]
        [SerializeField] private float openDistance = 2.5f;
        [Tooltip("Seconds to open or close fully.")]
        [SerializeField] private float openTime = 0.6f;
        [Tooltip("The door stays open while the player is this close to the doorway.")]
        [SerializeField] private float doorwayClearance = 1.0f;

        private Vector3 leftClosed, rightClosed, slideDirLocal;
        private AudioSource openingAudio;
        private float amount;
        private bool closing; // true from the moment the door starts closing until it is fully shut

        public bool IsOpen => amount > 0.99f;

        private void Awake()
        {
            openingAudio = GetComponent<AudioSource>();
            if (player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) player = p.transform;
            }
            if (leftPanel != null) leftClosed = leftPanel.localPosition;
            if (rightPanel != null) rightClosed = rightPanel.localPosition;
            slideDirLocal = leftPanel != null && rightPanel != null
                ? (leftClosed - rightClosed).normalized
                : Vector3.right;
            Apply();
        }

        private void Update()
        {
            bool wantOpen = mode == OpenMode.Button
                ? AllButtonsPressed()
                : PlayerWithin(openDistance);

            // Hold a fully open door open while the player stands in the doorway.
            if (!wantOpen && !closing && amount >= 1f && PlayerInDoorway())
                wantOpen = true;

            // Once the door starts closing it always finishes closing; it can
            // only open again after it has shut completely.
            if (!wantOpen && amount > 0f && !closing)
            {
                closing = true;
                if (openingAudio != null)
                    openingAudio.Stop();
            }
            if (closing)
            {
                wantOpen = false;
                if (amount <= 0f)
                    closing = false;
            }

            float target = wantOpen ? 1f : 0f;
            if (!Mathf.Approximately(amount, target))
            {
                if (wantOpen && amount == 0f && Time.deltaTime > 0f && openingAudio != null && openingAudio.clip != null)
                    openingAudio.Play();

                amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(0.05f, openTime));
                Apply();
            }
        }

        private bool AllButtonsPressed()
        {
            if (buttons == null || buttons.Length == 0)
                return false;
            foreach (PressureButton b in buttons)
                if (b == null || !b.IsPressed)
                    return false;
            return true;
        }

        private void Apply()
        {
            float e = Mathf.SmoothStep(0f, 1f, amount) * slideDistance;
            if (leftPanel != null) leftPanel.localPosition = leftClosed + slideDirLocal * e;
            if (rightPanel != null) rightPanel.localPosition = rightClosed - slideDirLocal * e;
        }

        private bool PlayerWithin(float distance)
        {
            if (player == null)
                return false;
            Vector3 d = player.position - transform.position;
            float dy = d.y;
            d.y = 0f;
            // Feet roughly at the door's floor level (e.g. up on the ledge).
            return d.sqrMagnitude < distance * distance && dy > -0.6f && dy < doorHeight;
        }

        private bool PlayerInDoorway()
        {
            if (player == null)
                return false;
            Vector3 along = transform.TransformDirection(slideDirLocal);
            Vector3 across = Vector3.Cross(along, Vector3.up).normalized;
            Vector3 d = player.position - transform.position;
            return Mathf.Abs(Vector3.Dot(d, across)) < doorwayClearance &&
                   Mathf.Abs(Vector3.Dot(d, along)) < slideDistance + 0.5f &&
                   PlayerWithin(3f);
        }
    }
}
