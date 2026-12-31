using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FirstResponse.Workshop
{
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public sealed class WorkshopKit : MonoBehaviour
    {
        private XRGrabInteractable grab;
        private Rigidbody body;
        private XRSelectFilterDelegate singleHolder;
        private bool canceling;

        public event Action PickedUp;
        public event Action Released;
        public event Action Interrupted;
        public bool Held => grab.isSelected;
        public Vector3 Position => body.position;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            // A second grip must not displace the holder and produce a false release.
            singleHolder = new XRSelectFilterDelegate((hand, item) =>
                !item.isSelected || item.firstInteractorSelecting == hand);
        }

        private void OnEnable()
        {
            grab.selectFilters.Add(singleHolder);
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            grab.selectFilters.Remove(singleHolder);
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
        }

        public void CancelGrip()
        {
            if (!Held) return;
            canceling = true;
            try { grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab); }
            finally { canceling = false; }
        }

        public void SetAvailable(bool available)
        {
            CancelGrip();
            grab.enabled = available;
            body.isKinematic = !available;
        }

        public void Dock(Transform pose)
        {
            body.position = pose.position;
            body.rotation = pose.rotation;
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            PickedUp?.Invoke();
            if (grab.isSelected && args.interactorObject is XRBaseInputInteractor hand)
                Pulse(hand, 0.15f, 0.035f);
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (canceling || grab.isSelected) return;
            // Instantaneous tracking moves the Transform between physics ticks.
            // Start the drop and evaluate placement at the last visible pose.
            if (grab.movementType == XRBaseInteractable.MovementType.Instantaneous)
            {
                var rotationAtRelease = transform.rotation;
                body.position = transform.position;
                body.rotation = rotationAtRelease;
            }
            // The exercise uses controlled placement. Residual velocity from a fast
            // physics-tracked hand should not launch the pouch across the room.
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            if (args.isCanceled)
            {
                Interrupted?.Invoke();
                return;
            }
            if (args.interactorObject is XRBaseInputInteractor hand)
                Pulse(hand, 0.10f, 0.022f);
            Released?.Invoke();
        }

        internal static void Pulse(XRBaseInputInteractor hand, float strength, float seconds)
        {
            var node = hand.handedness == InteractorHandedness.Left ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (device.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                hand.SendHapticImpulse(strength, seconds);
        }
    }
}
