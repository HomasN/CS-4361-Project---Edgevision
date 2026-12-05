using UnityEngine;

namespace ReBoxed
{
    /// <summary>
    /// Trigger volume at the bottom of a chasm. When the player falls into it,
    /// the level restarts: any held box is dropped, the level's boxes go back to
    /// where they were generated, and the player is put back at the respawn point.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PlayerKillZone : MonoBehaviour
    {
        [SerializeField] private Transform respawnPoint;
        [Tooltip("Boxes reset to their spawn when the player falls in.")]
        [SerializeField] private ObjectGrabbable[] boxesToReset;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null || respawnPoint == null)
                return;

            ObjectGrabber grabber = player.GetComponentInChildren<ObjectGrabber>();
            if (grabber != null)
                grabber.Release();

            if (boxesToReset != null)
                foreach (ObjectGrabbable box in boxesToReset)
                    if (box != null)
                        box.Respawn();

            player.Teleport(respawnPoint.position, respawnPoint.eulerAngles.y);
        }
    }
}
