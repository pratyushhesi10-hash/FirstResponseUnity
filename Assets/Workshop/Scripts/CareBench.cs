using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FirstResponse.Workshop
{
    // Owns physical props. WorkshopIncident owns the deadline and terminal outcomes.
    public sealed class CareBench : MonoBehaviour
    {
        public Transform lid, catches, surface;
        public GameObject insert, dust, dressing;
        public AudioSource latch, contact;
        public CareSupply[] items;
        public bool Open { get; private set; }
        public bool Deployed => Open && travel >= 1;
        public CareSupply Active { get; private set; }
        public string Feedback { get; private set; }
        WorkshopIncident incident;
        WorkshopKit kit;
        XRGrabInteractable handle;
        CareSequence Sequence => incident.Attempt.Care;
        float travel;
        bool requestOpen, released, stow;
        Gesture last;

        public void Bind(WorkshopIncident scenario, WorkshopKit equipment)
        {
            incident = scenario;
            kit = equipment;
            handle = kit.GetComponent<XRGrabInteractable>();
            handle.activated.AddListener(Trigger);
            foreach (var item in items)
            {
                item.bench = this;
                item.Taken += Taken;
                item.Unwrapped += Unwrap;
                item.Released += Release;
            }
        }

        void Trigger(ActivateEventArgs args)
        {
            if (!incident.CareMode || Open || !kit.Held ||
                !ReferenceEquals(args.interactorObject,handle.firstInteractorSelecting)) return;
            requestOpen = true;
        }

        void Pose()
        {
            catches.localRotation = Quaternion.Euler(-112 * Mathf.SmoothStep(0,1,travel*4),0,0);
            lid.localRotation = Quaternion.Euler(106 * Mathf.SmoothStep(0,1,(travel-.18f)/.82f),0,0);
        }

        void Stow()
        {
            Active = null;
            stow = released = false;
            foreach (var item in items)
            {
                bool present = Open && (int)item.kind >= Sequence.Completed;
                item.Park(kit.transform,present,present && Deployed);
            }
        }

        public void ResetBench(bool care)
        {
            Open = requestOpen = false;
            travel = 0;
            Feedback = null;
            Pose();
            Stow();
            insert.SetActive(care);
            dust.SetActive(true);
            dressing.SetActive(false);
        }

        public void StopUse()
        {
            requestOpen = false;
            Active = null;
            foreach (var item in items) item.Park(kit.transform,false,false);
        }

        void Taken(CareSupply item)
        {
            if (Active || !Deployed || incident.Phase != RunPhase.Running) return;
            Active = item;
            Feedback = null;
            last = Gesture.Moving;
            Sequence.ResetMotion();
            incident.LogCare(item.kind switch
            {
                Supply.Wipe => RunEvent.WipeTaken,
                Supply.Swab => RunEvent.SwabTaken,
                _ => RunEvent.DressingTaken
            });
        }

        void Unwrap(CareSupply item)
        {
            if (item != Active || !incident.CheckClock()) return;
            if (item.kind != Sequence.Required)
            {
                Reject("Wrong supply. Check the sequence.",RunEvent.WrongTool);
                return;
            }
            incident.LogCare(RunEvent.OpenedPack);
        }

        void Release(CareSupply item)
        {
            if (Active == item) released = true;
        }

        void Reject(string reason, RunEvent kind)
        {
            Sequence.Reject();
            Feedback = reason;
            stow = true;
            incident.LogCare(kind);
        }

        public void Tick(Transform dock)
        {
            if (stow) { Stow(); incident.NotifyCare(); }
            if (!Open)
            {
                if (!requestOpen) return;
                requestOpen = false;
                if (!kit.Held) return;
                if (Vector3.Distance(kit.transform.position,dock.position) > .105f)
                {
                    Feedback = "Return to the starting spot to open.";
                    incident.NotifyCare();
                    return;
                }
                if (handle.firstInteractorSelecting is XRBaseInputInteractor h)
                    WorkshopKit.Pulse(h,.25f,.06f);
                kit.SetAvailable(false);
                kit.Dock(dock);
                kit.transform.SetPositionAndRotation(dock.position,dock.rotation);
                Open = true;
                Feedback = null;
                latch.Play();
                incident.LogCare(RunEvent.CaseOpened);
            }
            if (!Deployed)
            {
                float prev = travel;
                travel = Mathf.Min(1,travel+Time.deltaTime/.64f);
                Pose();
                if (prev < .45f && travel >= .45f) Stow();
                if (Deployed) { Stow(); incident.NotifyCare(); }
                return;
            }
            if (!Active) return;
            if (Active.Ready && Active.kind == Sequence.Required)
            {
                Transform t = Active.transform;
                var tip = surface.InverseTransformPoint(t.position - t.up*.002f);
                var rotation = Quaternion.Inverse(surface.rotation) * t.rotation;
                Sequence.Sample(tip, rotation, released ? 0 : Time.deltaTime);
                if (last != Sequence.State)
                {
                    last = Sequence.State;
                    if (last == Gesture.Lift || last == Gesture.Ready) Active.Feedback(.19f);
                    incident.NotifyCare();
                }
                if (Sequence.Accept(Active.kind,released))
                {
                    Active.Pulse(.24f);
                    var kind = Active.kind;
                    if (kind == Supply.Wipe) dust.SetActive(false);
                    if (kind == Supply.Dressing)
                    {
                        dressing.transform.localPosition = new Vector3(tip.x,.003f,tip.z);
                        dressing.transform.localRotation = Quaternion.Euler(0,rotation.eulerAngles.y,0);
                        dressing.SetActive(true);
                    }
                    contact.pitch = kind == Supply.Wipe ? 1.16f : kind == Supply.Swab ? 1.03f : .92f;
                    contact.Play();
                    Stow();
                    incident.LogCare(kind == Supply.Wipe ? RunEvent.Cleaned :
                        kind == Supply.Swab ? RunEvent.Dried : RunEvent.Covered);
                    if (kind == Supply.Dressing) incident.FinishCare();
                    return;
                }
            }
            if (released)
                Reject("Supply replaced. Retry at the graze.",RunEvent.Discarded);
        }
    }
}
