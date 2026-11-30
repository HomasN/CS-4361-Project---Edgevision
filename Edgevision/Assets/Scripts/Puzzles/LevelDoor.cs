using ModularSciFiPack;
using UnityEngine;

namespace Edgevision
{
    /// <summary>
    /// Opens and closes a Modular Sci-Fi Pack door (Door*_Open prefab with
    /// SimpleAutoDoor). The pack's own proximity logic is switched off; this
    /// component decides when the door is open:
    ///
    ///  - Proximity: opens when the player walks up to it (Level 1 exit).
    ///  - Button:    open only while the linked PressureButton is pressed
    ///               (Level 2: stand on it, or leave a box on it).
    ///
    /// The door never closes on the player while they stand in the doorway.
    /// </summary>
    [RequireComponent(typeof(SimpleAutoDoor))]
    public class LevelDoor : MonoBehaviour
    {
        public enum OpenMode { Proximity, Button }

        [SerializeField] private OpenMode mode = OpenMode.Proximity;
        [SerializeField] private Transform player;
        [SerializeField] private PressureButton button;
        [Tooltip("Proximity mode: horizontal distance from the door centre at which it opens.")]
        [SerializeField] private float openDistance = 2.5f;
        [Tooltip("Seconds to open or close fully.")]
        [SerializeField] private float openTime = 0.6f;
        [Tooltip("The door stays open while the player is this close to the doorway.")]
        [SerializeField] private float doorwayClearance = 1.0f;

        private SimpleAutoDoor door;
        private Vector3 centre;
        private float bottom;
        private float amount;

        public bool IsOpen => amount > 0.99f;

        private void Awake()
        {
            door = GetComponent<SimpleAutoDoor>();
            door.enabled = false; // we drive it instead of its built-in proximity check
            door.Init();
            door.motion = SimpleAutoDoor.Motion.Slide;

            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            centre = b.center;
            bottom = b.min.y;

            if (player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) player = p.transform;
            }
            door.SetOpen(0f);
        }

        private void Update()
        {
            bool wantOpen = mode == OpenMode.Button
                ? button != null && button.IsPressed
                : PlayerWithin(openDistance);

            if (!wantOpen && amount > 0f && PlayerInDoorway())
                wantOpen = true; // don't shut the door on the player

            float target = wantOpen ? 1f : 0f;
            if (!Mathf.Approximately(amount, target))
            {
                amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(0.05f, openTime));
                door.SetOpen(amount);
            }
        }

        private bool PlayerWithin(float distance)
        {
            if (player == null)
                return false;
            Vector3 d = player.position - centre;
            float dy = player.position.y - bottom;
            d.y = 0f;
            // Player's feet must be roughly at the door's floor level (e.g. up on the ledge).
            return d.sqrMagnitude < distance * distance && dy > -0.6f && dy < 2.5f;
        }

        private bool PlayerInDoorway()
        {
            if (player == null)
                return false;
            // The pack's door prefabs span local X and are thin along local Z.
            Vector3 local = transform.InverseTransformPoint(player.position) - transform.InverseTransformPoint(centre);
            float across = Mathf.Abs(local.z);
            float along = Mathf.Abs(local.x);
            return across < doorwayClearance && along < 1.5f && PlayerWithin(3f);
        }
    }
}
