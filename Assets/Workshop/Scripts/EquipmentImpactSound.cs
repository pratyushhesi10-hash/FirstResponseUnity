using UnityEngine;

namespace FirstResponse.Workshop
{
    [RequireComponent(typeof(WorkshopKit), typeof(AudioSource))]
    public sealed class EquipmentImpactSound : MonoBehaviour
    {
        [SerializeField] private Collider worktop;
        [SerializeField] private AudioClip[] worktopClips;
        [SerializeField] private AudioClip[] otherClips;
        [SerializeField, Min(0f)] private float minimumSpeed = 0.65f;
        [SerializeField, Min(0f)] private float cooldown = 0.18f;

        private WorkshopKit kit;
        private Rigidbody body;
        private AudioSource voice;
        private float nextImpactTime;
        private int worktopIndex, otherIndex;

        private void Awake()
        {
            kit = GetComponent<WorkshopKit>();
            body = GetComponent<Rigidbody>();
            voice = GetComponent<AudioSource>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (kit.Held || body.isKinematic || voice.isPlaying || Time.time < nextImpactTime)
                return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < minimumSpeed)
                return;

            AudioClip clip = collision.collider == worktop
                ? NextClip(worktopClips, ref worktopIndex)
                : NextClip(otherClips, ref otherIndex);
            if (clip == null)
                return;

            voice.clip = clip;
            voice.pitch = Random.Range(0.94f, 1.06f);
            voice.volume = Mathf.Lerp(0.16f, 0.40f, Mathf.InverseLerp(minimumSpeed, 4f, speed))
                * Random.Range(0.92f, 1f);
            voice.Play();
            nextImpactTime = Time.time + cooldown;
        }

        private static AudioClip NextClip(AudioClip[] clips, ref int index)
        {
            if (clips == null || clips.Length == 0)
                return null;

            AudioClip clip = clips[index];
            index = (index + 1) % clips.Length;
            return clip;
        }
    }
}
