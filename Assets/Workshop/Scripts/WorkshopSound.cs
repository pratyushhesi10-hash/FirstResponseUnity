using UnityEngine;

namespace FirstResponse.Workshop
{
    public sealed class WorkshopSound : MonoBehaviour
    {
        [SerializeField] private WorkshopIncident incident;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip pickup, complete, ended;

        private void OnEnable() => incident.EventRecorded += Play;
        private void OnDisable() => incident.EventRecorded -= Play;

        private void Play(RunEvent kind)
        {
            switch (kind)
            {
                case RunEvent.Pickup: effects.PlayOneShot(pickup); break;
                case RunEvent.Completed: effects.PlayOneShot(complete); break;
                case RunEvent.TimedOut:
                case RunEvent.Abandoned:
                case RunEvent.OutOfReach: effects.PlayOneShot(ended); break;
            }
        }
    }
}
