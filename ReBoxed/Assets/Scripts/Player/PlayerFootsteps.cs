using UnityEngine;

namespace ReBoxed
{
    [RequireComponent(typeof(CharacterController), typeof(AudioSource))]
    public class PlayerFootsteps : MonoBehaviour
    {
        private const float FirstStepDistance = 0.45f;
        private const float StrideDistance = 1.8f;
        private const float MinimumWalkingSpeed = 0.15f;
        private const float MinimumLandingAirTime = 0.18f;

        [SerializeField] private AudioClip[] clips;
        [SerializeField] private AudioClip landingClip;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.045f;
        [SerializeField, Range(0f, 1f)] private float landingVolume = 0.085f;

        private CharacterController controller;
        private AudioSource footstepAudio;
        private float distanceToStep = FirstStepDistance;
        private float airborneTime;
        private bool hasBeenGrounded;
        private int nextClip;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            footstepAudio = GetComponent<AudioSource>();
        }

        private void LateUpdate()
        {
            // Game won: the player is frozen (its controller's last velocity would keep the steps going).
            if (GameUI.MenuOpen)
            {
                if (footstepAudio.isPlaying)
                    footstepAudio.Stop();
                distanceToStep = FirstStepDistance;
                return;
            }

            if (!controller.isGrounded)
            {
                if (hasBeenGrounded)
                    airborneTime += Time.deltaTime;
                distanceToStep = FirstStepDistance;
                return;
            }

            hasBeenGrounded = true;
            bool landed = airborneTime >= MinimumLandingAirTime;
            airborneTime = 0f;
            if (landed && landingClip != null)
            {
                footstepAudio.PlayOneShot(landingClip, landingVolume);
                return;
            }

            if (clips == null || clips.Length == 0)
                return;

            // CharacterController.velocity reflects actual movement, including collisions.
            Vector3 velocity = controller.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (speed < MinimumWalkingSpeed)
            {
                distanceToStep = FirstStepDistance;
                return;
            }

            distanceToStep -= speed * Time.deltaTime;
            if (distanceToStep > 0f)
                return;

            footstepAudio.PlayOneShot(clips[nextClip], footstepVolume);
            nextClip = (nextClip + 1) % clips.Length;
            distanceToStep += StrideDistance;
        }
    }
}
