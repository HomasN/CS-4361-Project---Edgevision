using UnityEngine;

namespace Edgevision
{
    /// <summary>
    /// Invisible wall in each doorway that stops boxes but lets the player
    /// walk through, so boxes can't be carried from one room to the next.
    ///
    /// Barrier colliders sit on the "DoorBarrier" layer. At startup that layer
    /// is set to collide ONLY with the "Grabbable" layer, so the player's
    /// CharacterController passes through while released boxes bounce off.
    /// ObjectGrabber also includes the layer in its placement raycasts (a held
    /// box can't be pushed through) and drops the box when the player reaches
    /// a doorway.
    /// </summary>
    public class DoorBarrier : MonoBehaviour
    {
        public const string LayerName = "DoorBarrier";
        public const string GrabbableLayerName = "Grabbable";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureCollisions()
        {
            int barrier = LayerMask.NameToLayer(LayerName);
            int grabbable = LayerMask.NameToLayer(GrabbableLayerName);
            if (barrier < 0)
                return;
            for (int layer = 0; layer < 32; layer++)
                Physics.IgnoreLayerCollision(barrier, layer, layer != grabbable);
        }
    }
}
