using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ReBoxed
{
    /// <summary>
    /// Trigger filling a bottomless pit below the walkway.
    ///
    ///  - A box that falls in is left to fall a long way (so the player watches it
    ///    drop into the dark) and only once it is below boxRespawnY does it come
    ///    back (at its original size) on the platform the player last stood on, so
    ///    the level can't become unwinnable.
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
        [Tooltip("World height a falling box must drop below before it comes back. Set well below the trigger.")]
        [SerializeField] private float boxRespawnY = -50f;
        [Tooltip("A box still falling after this many seconds (e.g. wedged in the shaft) comes back anyway.")]
        [SerializeField] private float maxBoxFallTime = 6f;

        private readonly Dictionary<ObjectGrabbable, float> fallingBoxes = new Dictionary<ObjectGrabbable, float>();
        private readonly List<ObjectGrabbable> landed = new List<ObjectGrabbable>();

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
            UpdateFallingBoxes();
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
            if (box != null && !box.IsHeld && !falling && !fallingBoxes.ContainsKey(box))
            {
                box.InPit = true; // we handle its respawn, after a long fall
                fallingBoxes.Add(box, Time.time);
            }
        }

        private void UpdateFallingBoxes()
        {
            if (fallingBoxes.Count == 0)
                return;

            landed.Clear();
            foreach (KeyValuePair<ObjectGrabbable, float> entry in fallingBoxes)
            {
                ObjectGrabbable box = entry.Key;
                if (box == null || box.IsHeld || !box.InPit)
                    landed.Add(box); // picked up, or already reset
                else if (box.transform.position.y < boxRespawnY || Time.time - entry.Value > maxBoxFallTime)
                {
                    if (lastPlatform != null)
                    {
                        Bounds b = lastPlatform.bounds;
                        box.RespawnAt(new Vector3(b.center.x, b.max.y, b.center.z));
                    }
                    else
                        box.Respawn();
                    landed.Add(box);
                }
            }
            foreach (ObjectGrabbable box in landed)
                fallingBoxes.Remove(box);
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

            fallingBoxes.Clear();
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
