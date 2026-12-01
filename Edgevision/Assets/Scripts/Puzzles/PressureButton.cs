using UnityEngine;

namespace Edgevision
{
    /// <summary>
    /// A floor button that is pressed while the player OR a (released)
    /// grabbable object rests on it. Objects being held don't count, because
    /// their colliders are disabled while held.
    ///
    /// Presence is checked every physics step with an overlap box instead of
    /// trigger enter/exit events, which are unreliable when colliders are
    /// enabled/disabled or objects are resized in place.
    /// </summary>
    public class PressureButton : MonoBehaviour
    {
        [Tooltip("The moving red plate (visual only).")]
        [SerializeField] private Transform plate;
        [Tooltip("Size of the detection zone resting on top of the button (local space).")]
        [SerializeField] private Vector3 zoneSize = new Vector3(1.3f, 0.6f, 1.3f);
        [Tooltip("Height of the button's top surface above its pivot.")]
        [SerializeField] private float topHeight = 0.1f;
        [SerializeField] private float pressDepth = 0.04f;
        [SerializeField] private Color idleEmission = new Color(0.6f, 0.02f, 0.02f);
        [SerializeField] private Color pressedEmission = new Color(2.5f, 0.15f, 0.1f);

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private readonly Collider[] hits = new Collider[16];
        private Vector3 plateRestPosition;
        private Renderer plateRenderer;
        private MaterialPropertyBlock mpb;
        private AudioSource pressAudio;

        public bool IsPressed { get; private set; }

        private void Awake()
        {
            pressAudio = GetComponent<AudioSource>();
            mpb = new MaterialPropertyBlock();
            if (plate != null)
            {
                plateRestPosition = plate.localPosition;
                plateRenderer = plate.GetComponent<Renderer>();
            }
            UpdateVisual();
        }

        private void FixedUpdate()
        {
            bool pressed = false;
            Vector3 centre = transform.TransformPoint(new Vector3(0f, topHeight + zoneSize.y * 0.5f, 0f));
            int count = Physics.OverlapBoxNonAlloc(centre, zoneSize * 0.5f, hits, transform.rotation,
                                                   Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && !pressed; i++)
            {
                Collider c = hits[i];
                if (c is CharacterController)
                    pressed = true;
                else
                {
                    ObjectGrabbable g = c.GetComponentInParent<ObjectGrabbable>();
                    pressed = g != null && !g.IsHeld;
                }
            }

            if (pressed != IsPressed)
            {
                IsPressed = pressed;
                UpdateVisual();
                if (IsPressed && pressAudio != null && pressAudio.clip != null)
                    pressAudio.Play();
            }
        }

        private void UpdateVisual()
        {
            if (plate != null)
                plate.localPosition = plateRestPosition + Vector3.down * (IsPressed ? pressDepth : 0f);
            if (plateRenderer != null)
            {
                plateRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, IsPressed ? pressedEmission : idleEmission);
                plateRenderer.SetPropertyBlock(mpb);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, topHeight + zoneSize.y * 0.5f, 0f), zoneSize);
        }
    }
}
