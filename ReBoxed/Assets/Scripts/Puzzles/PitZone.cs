using System.Collections;
using UnityEngine;

namespace ReBoxed
{
    /// <summary>
    /// Trigger filling a bottomless pit below the walkway.
    ///
    ///  - A box that falls in comes back (at its original size) on the platform
    ///    the player last stood on, so the level can't become unwinnable.
    ///  - The player falling in gets a black wipe (top to bottom, like falling
    ///    into the dark), then the level restarts: boxes go back to where they
    ///    were generated and the player back to the entrance.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PitZone : MonoBehaviour
    {
        [SerializeField] private Transform entrance;
        [SerializeField] private GameUI ui;
        [Tooltip("Boxes of this level: reset when the player falls.")]
        [SerializeField] private ObjectGrabbable[] boxes;
        [Tooltip("Walkable platform tops. The first one is the entrance platform.")]
        [SerializeField] private Collider[] platforms;

        private PlayerController player;
        private Collider lastPlatform;
        private bool falling;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void Awake()
        {
            player = FindFirstObjectByType<PlayerController>();
            lastPlatform = platforms != null && platforms.Length > 0 ? platforms[0] : null;
        }

        private void Update()
        {
            if (player == null || falling || platforms == null)
                return;
            Collider ground = player.GroundCollider;
            if (ground != null && ground != lastPlatform && System.Array.IndexOf(platforms, ground) >= 0)
                lastPlatform = ground;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerController pc = other.GetComponentInParent<PlayerController>();
            if (pc != null)
            {
                if (!falling)
                    StartCoroutine(PlayerFell(pc));
                return;
            }

            ObjectGrabbable box = other.GetComponentInParent<ObjectGrabbable>();
            if (box != null && !box.IsHeld && !falling && lastPlatform != null)
            {
                Bounds b = lastPlatform.bounds;
                box.RespawnAt(new Vector3(b.center.x, b.max.y, b.center.z));
            }
        }

        private IEnumerator PlayerFell(PlayerController pc)
        {
            falling = true;
            if (ui != null)
                yield return ui.FallTransition(() => RestartLevel(pc));
            else
                RestartLevel(pc);
            falling = false;
        }

        private void RestartLevel(PlayerController pc)
        {
            ObjectGrabber grabber = pc.GetComponentInChildren<ObjectGrabber>();
            if (grabber != null)
                grabber.Release();

            if (boxes != null)
                foreach (ObjectGrabbable box in boxes)
                    if (box != null)
                        box.Respawn();

            if (entrance != null)
                pc.Teleport(entrance.position, entrance.eulerAngles.y);
            lastPlatform = platforms != null && platforms.Length > 0 ? platforms[0] : null;
        }
    }
}
