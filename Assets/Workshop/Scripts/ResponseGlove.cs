using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FirstResponse.Workshop
{
    // A replaceable visual layer on a tracked controller. No pose or input writes.
    public sealed class ResponseGlove : MonoBehaviour
    {
        public NearFarInteractor hand;
        public Transform fingers, index;
        public MeshRenderer[] controller;
        MeshRenderer[] glove;
        bool visible;
        bool[] shown;
        float grip, trigger, pinch;
        Vector3 home;
        Quaternion rotation;
        float side;
        Transform sleeve, eyes;

        void OnEnable()
        {
            glove = GetComponentsInChildren<MeshRenderer>(true);
            sleeve = transform.Find("Duty sleeve");
            eyes = Camera.main ? Camera.main.transform : null;
            home = transform.localPosition;
            rotation = transform.localRotation;
            side = hand.handedness == InteractorHandedness.Left ? -1 : 1;
            shown = new bool[controller.Length];
            for (int i=0; i<shown.Length; i++)
            {
                shown[i] = controller[i].enabled;
                controller[i].enabled = false;
            }
        }

        void LateUpdate()
        {
            // Both controllers share the camera origin until the first tracked frame.
            bool tracked = hand && hand.isActiveAndEnabled && transform.parent.localPosition.sqrMagnitude > .0001f;
            if (visible != tracked)
            {
                foreach (var mesh in glove) mesh.enabled = tracked;
                visible = tracked;
            }
            if (!tracked) return;
            float amount = 10f * Time.deltaTime;
            grip = Mathf.MoveTowards(grip, hand.hasSelection ? 1 : hand.selectInput.ReadValue(), amount);
            trigger = Mathf.MoveTowards(trigger, Mathf.Max(grip*.55f, hand.activateInput.ReadValue()), amount);
            // Approach a small packet from the side so the wrist clears the working surface.
            bool tool = hand.hasSelection && hand.interactablesSelected[0].transform.TryGetComponent<CareSupply>(out _);
            pinch = Mathf.MoveTowards(pinch, tool ? 1 : 0, amount);
            float bend = Mathf.SmoothStep(0,1,grip);
            float hold = Mathf.SmoothStep(0,1,pinch);
            transform.localPosition = Vector3.Lerp(home, new Vector3(.057f*side,.020f,.003f), hold);
            transform.localRotation = rotation * Quaternion.Euler(0,-46*side*hold,0);
            fingers.localRotation = Quaternion.Euler(bend*Mathf.Lerp(57,5,hold),0,0);
            index.localRotation = Quaternion.Euler(Mathf.Lerp(trigger*51,10+trigger*4,hold),0,0);
            if (sleeve && eyes)
            {
                // Estimate the forearm direction only. The controller, grab point
                // and fingers stay independent of the estimated elbow.
                var torso = Quaternion.Euler(0,eyes.eulerAngles.y,0);
                var elbow = eyes.position + torso * new Vector3(.27f*side,-.405f,.036f);
                var axis = (elbow - sleeve.position).normalized;
                var up = Vector3.ProjectOnPlane(Vector3.up,axis);
                if (up.sqrMagnitude < .01f) up = torso * Vector3.back;
                if (axis.sqrMagnitude > .01f)
                    sleeve.localRotation = Quaternion.LookRotation(transform.InverseTransformVector(axis),
                        transform.InverseTransformVector(up));
            }
        }

        void OnDisable()
        {
            if (shown == null) return;
            foreach (var mesh in glove) if (mesh) mesh.enabled = false;
            visible = false;
            transform.SetLocalPositionAndRotation(home, rotation);
            for (int i=0; i<shown.Length; i++)
                if (controller[i]) controller[i].enabled = shown[i];
        }
    }
}
