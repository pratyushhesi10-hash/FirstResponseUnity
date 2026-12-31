using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace FirstResponse.Workshop
{
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public sealed class CareSupply : MonoBehaviour
    {
        public Supply kind;
        [NonSerialized] public CareBench bench;
        public GameObject wrapper, opened;
        public AudioSource rustle;
        public XRGrabInteractable Grab { get; private set; }
        public bool Ready { get; private set; }
        public bool Held => Grab && Grab.isSelected;
        public event Action<CareSupply> Taken, Unwrapped, Released;
        Rigidbody body;
        bool parking;
        XRBaseInputInteractor holder;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            Grab = GetComponent<XRGrabInteractable>();
            Grab.selectFilters.Add(new XRSelectFilterDelegate((hand, item) =>
                (!bench.Active || bench.Active == this) && (!item.isSelected || item.firstInteractorSelecting == hand)));
            Grab.selectEntered.AddListener(OnTaken);
            Grab.activated.AddListener(OnTrigger);
            Grab.selectExited.AddListener(OnRelease);
        }

        void OnTaken(SelectEnterEventArgs args)
        {
            holder = args.interactorObject as XRBaseInputInteractor;
            Feedback(.09f);
            Taken?.Invoke(this);
        }

        void OnTrigger(ActivateEventArgs args)
        {
            if (Ready || !Held || !ReferenceEquals(args.interactorObject, holder)) return;
            Ready = true;
            wrapper.SetActive(false);
            opened.SetActive(true);
            Feedback(.18f);
            Unwrapped?.Invoke(this);
        }

        void OnRelease(SelectExitEventArgs args)
        {
            if (!parking && !Grab.isSelected)
            {
                if (args.isCanceled) Ready = false;
                Released?.Invoke(this);
            }
            holder = null;
        }

        public void Pulse(float strength)
        {
            if (holder) WorkshopKit.Pulse(holder, strength, .035f);
        }

        public void Feedback(float strength)
        {
            Pulse(strength);
            if (rustle && !rustle.isPlaying)
            {
                rustle.pitch = UnityEngine.Random.Range(.94f, 1.06f);
                rustle.Play();
            }
        }

        public void Park(Transform tray, bool visible, bool available)
        {
            // Called outside XRI selection callbacks. The slots are fixed to the docked case.
            parking = true;
            gameObject.SetActive(true);
            if (Held) Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)Grab);
            Grab.enabled = available;
            body.isKinematic = true;
            body.position = tray.TransformPoint(new Vector3(((int)kind-1)*.057f,.021f,0));
            body.rotation = tray.rotation;
            transform.SetPositionAndRotation(body.position, body.rotation);
            Ready = false;
            wrapper.SetActive(true);
            opened.SetActive(false);
            gameObject.SetActive(visible);
            parking = false;
        }
    }
}
