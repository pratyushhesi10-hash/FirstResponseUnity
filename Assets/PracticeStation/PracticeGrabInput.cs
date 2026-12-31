using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FirstResponse.Practice
{
    public sealed class PracticeGrabInput : MonoBehaviour
    {
        [SerializeField] private PracticeStation station;
        [SerializeField] private XRGrabInteractable prop;

        private void OnEnable()
        {
            // Prevent XRI's deferred detach from applying throw velocity after Reset.
            prop.throwOnDetach = false;
            prop.selectEntered.AddListener(OnGrabbed);
            prop.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            prop.selectEntered.RemoveListener(OnGrabbed);
            prop.selectExited.RemoveListener(OnReleased);
        }

        public void ResetProp()
        {
            if (prop.isSelected)
                prop.interactionManager.CancelInteractableSelection((IXRSelectInteractable)prop);

            station.RestoreProp();
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            station.BeginAttempt();
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (!args.isCanceled && !prop.isSelected)
                station.EvaluateRelease();
        }
    }
}
