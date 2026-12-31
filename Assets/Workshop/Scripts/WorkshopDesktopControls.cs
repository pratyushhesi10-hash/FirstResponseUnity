using UnityEngine;

#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
#endif

namespace FirstResponse.Workshop
{
    // On the Workshop's EditorOnly simulator instance. The simulator remains the
    // sole publisher of tracked poses, and uses the existing XRI action bindings.
    [DefaultExecutionOrder(-30000)]
    public sealed class WorkshopDesktopControls : MonoBehaviour
    {
#if UNITY_EDITOR
        const float Reach = .80f;
        [SerializeField] WorkshopIncident incident;
        XRInteractionSimulator simulator;
        Transform eyes;
        InputAction horizontal, vertical, forward;
        TargetedDevices lastHand = TargetedDevices.RightDevice;
        readonly InputAction leftPose = new InputAction(binding: "<Keyboard>/leftBracket");
        readonly InputAction rightPose = new InputAction(binding: "<Keyboard>/rightBracket");
        readonly InputAction help = new InputAction(binding: "<Keyboard>/f1");
        readonly InputAction recover = new InputAction(binding: "<Keyboard>/backspace");
        bool actionHeldLastFrame;
        bool showHelp = true;

        void OnEnable()
        {
            leftPose.Enable();
            rightPose.Enable();
            help.Enable();
            recover.Enable();
            home.Enable();
            fine.Enable();
        }

        void OnDisable()
        {
            leftPose.Disable();
            rightPose.Disable();
            help.Disable();
            recover.Disable();
            home.Disable();
            fine.Disable();
            actionHeldLastFrame = false;
        }

        void OnDestroy()
        {
            leftPose.Dispose();
            rightPose.Dispose();
            help.Dispose();
            recover.Dispose();
            home.Dispose();
            fine.Dispose();
        }

        void Start()
        {
            simulator = GetComponent<XRInteractionSimulator>();
            eyes = Camera.main.transform;
            horizontal = simulator.translateXInput.inputActionReference.action;
            vertical = simulator.translateYInput.inputActionReference.action;
            forward = simulator.translateZInput.inputActionReference.action;
            simulator.translateXInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            simulator.translateYInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            simulator.translateZInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            arrows = simulator.keyboardRotationDeltaInput.inputActionReference.action;
            mouse = simulator.mouseRotationDeltaInput.inputActionReference.action;
            simulator.keyboardRotationDeltaInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            simulator.mouseRotationDeltaInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            simulator.mouseScrollInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.resetInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            // Tab, H and bracket release previously latched different pose targets.
            simulator.toggleManipulateLeftInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            simulator.toggleManipulateRightInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            simulator.toggleManipulateHeadInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            simulator.cycleDevicesInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
        }

        // All offsets refer to the simulated eye, in metres. Body pitch must
        // never lower the hands while looking down at the work surface.
        public static Vector3 RestOffset(bool left) => new Vector3(left ? -.172f : .172f, -.327f, .323f);

        readonly InputAction home = new InputAction(binding: "<Keyboard>/r");
        readonly InputAction fine = new InputAction(binding: "<Keyboard>/ctrl");
        InputAction arrows, mouse;
        Vector2 turnRate;
        Vector3 velocity;
        TargetedDevices previous;
        int returning = 1;
        bool initialPose = true;
        bool wasHolding;

        void Update()
        {
            if (!simulator || !simulator.enabled) return;
            if (help.WasPressedThisFrame()) showHelp = !showHelp;
            if (recover.WasPressedThisFrame()) incident.Recover();
            bool left = leftPose.IsPressed();
            bool right = rightPose.IsPressed();
            bool hand = left ^ right;
            // Deliver grip-up on the previous hand before accepting a switch.
            if (hand && !actionHeldLastFrame)
                lastHand = left ? TargetedDevices.LeftDevice : TargetedDevices.RightDevice;
            bool grip = simulator.gripInput.ReadIsPerformed();
            bool clicked = simulator.mouseClickInput.ReadIsPerformed();
            actionHeldLastFrame = grip || simulator.triggerInput.ReadIsPerformed() || clicked;
            if (home.WasPressedThisFrame()) returning = 1;

            float dt = Time.deltaTime;
            if (dt <= 0) return;
            var keys = Vector2.ClampMagnitude(arrows.ReadValue<Vector2>(),1);
            // XRI consumes rotation as deltas. The arrow action has stacked
            // processors, so normalize before converting degrees/sec to input.
            turnRate = Vector2.MoveTowards(turnRate, Vector2.Scale(keys,new Vector2(83,60)),
                (keys == Vector2.zero ? 1800 : 850) * dt);
            var turn = turnRate * Mathf.Min(dt,.12f);
            var drag = simulator.toggleMouseInput.ReadIsPerformed()
                ? Vector2.ClampMagnitude(mouse.ReadValue<Vector2>() * .095f, 9f) : Vector2.zero;
            if (drag != Vector2.zero) turn = drag;
            bool looking = turn != Vector2.zero || simulator.toggleMouseInput.ReadIsPerformed();
            simulator.keyboardRotationDeltaInput.manualValue = new Vector2(
                turn.x / simulator.rotateXSensitivity, turn.y / simulator.rotateYSensitivity);

            var input = Vector3.ClampMagnitude(new Vector3(horizontal.ReadValue<float>(),
                vertical.ReadValue<float>(), forward.ReadValue<float>()), 1f);
            var target = hand && !looking ? lastHand : TargetedDevices.FPS | lastHand;
            if (hand && looking) input=Vector3.zero;

            // Preserve the grip orientation instead of re-aiming at the table or
            // the held object when the cursor crosses the wrist. The first FPS
            // tick synchronizes XRI's cached rotation, without moving the body.
            if (grip && !wasHolding && !clicked) { target=TargetedDevices.FPS|lastHand; input=Vector3.zero; }
            wasHolding = grip;
            simulator.usePointAndClick = !grip || clicked;
            if (returning!=0 && !grip && !clicked && !looking && input==Vector3.zero)
            {
                if (ReturnHand(dt)) return;
            }
            else if (!initialPose) returning=0;
            if (target != previous) velocity = Vector3.zero;
            bool pose = (target & TargetedDevices.FPS)==0;
            if (pose)
            {
                if (grip && !clicked && incident.CareMode && incident.Bench.Active)
                {
                    // Keep the face of the pad level as the player manipulates
                    // it. Point-and-click can leave the wrist aimed up at the UI.
                    var device = InputSystem.GetDevice<XRSimulatedController>(
                        lastHand == TargetedDevices.LeftDevice ? CommonUsages.LeftHand : CommonUsages.RightHand);
                    if (device!=null)
                    {
                        float pitch = Mathf.DeltaAngle(0,device.deviceRotation.ReadValue().eulerAngles.x);
                        float step = Mathf.Min(160*dt,12);
                        float correction = Mathf.Clamp(pitch,-step,step) / simulator.rotateYSensitivity;
                        simulator.keyboardRotationDeltaInput.manualValue = new Vector2(0,
                            simulator.rotateYInvert ? -correction : correction);
                    }
                }
                // Short taps make small, precise corrections. A release stops
                // at the current sample rather than coasting past the pad.
                Vector3 speed = input * (fine.IsPressed() ? .125f : grip ? .405f : .52f);
                if (input==Vector3.zero) velocity=Vector3.zero;
                else velocity=Vector3.MoveTowards(velocity, speed, 14f*dt);
                input = LimitReach(velocity * Mathf.Min(1,.12f/dt), lastHand==TargetedDevices.LeftDevice);
            }
            else
            {
                var desired = new Vector3(input.x*.9f,0,input.z*.9f);
                velocity.y=0;
                velocity = Vector3.MoveTowards(velocity, desired, (input==Vector3.zero?12f:7.5f)*dt);
                velocity.y=input.y*.47f;
                if (hand) velocity=Vector3.zero;
                input = GuardBody(velocity,dt);
            }
            Drive(target,input);
        }

        Vector3 GuardBody(Vector3 input, float dt)
        {
            float step = simulator.translateXSpeed*simulator.bodyTranslateMultiplier*dt;
            if (step<.000001f || input==Vector3.zero) return Vector3.zero;
            var yaw=Quaternion.Euler(0,eyes.eulerAngles.y,0);
            Vector3 p=eyes.position;
            var delta=yaw*input*Mathf.Min(step,.12f);
            var next=p+delta;
            next.y=Mathf.Clamp(next.y,1.10f,1.93f);
            // Stay in the clear aisle in front of the workbench. The rig
            // itself never moves and real room-scale tracking is unaffected.
            next.x=Mathf.Clamp(next.x,-2.25f,2.25f);
            next.z=Mathf.Clamp(next.z,-2.15f,2.20f);
            if (Mathf.Abs(next.x)<.97f && next.z>.185f && next.z<1.54f)
            {
                if (p.z<=.1851f) next.z=.185f;
                else if(p.z>=1.5399f) next.z=1.54f;
                else next.x=Mathf.Sign(p.x)*.97f;
            }
            return Quaternion.Inverse(yaw)*(next-p)/step;
        }

        bool ReturnHand(float dt)
        {
            // R never teleports an occupied hand. Reposition free devices
            // through the same action path used by individual hand movement.
            bool left=returning==1;
            var controller=InputSystem.GetDevice<XRSimulatedController>(left ? CommonUsages.LeftHand : CommonUsages.RightHand);
            var headset=InputSystem.GetDevice<XRSimulatedHMD>();
            if(controller==null || headset==null) return false;
            float step=simulator.translateXSpeed*simulator.bodyTranslateMultiplier*dt;
            if(step<=.000001f) return false;
            var yaw=Quaternion.Euler(0,headset.deviceRotation.ReadValue().eulerAngles.y,0);
            var diff=RestOffset(left)-Quaternion.Inverse(yaw)*(controller.devicePosition.ReadValue()-headset.devicePosition.ReadValue());
            if(diff.sqrMagnitude<.000004f)
            {
                returning=left?2:0;
                if(left) return ReturnHand(dt);
                initialPose=false;
                return false;
            }
            velocity=Vector3.zero;
            Drive(left ? TargetedDevices.LeftDevice : TargetedDevices.RightDevice,Vector3.ClampMagnitude(diff/step,3.3f));
            return true;
        }

        void Drive(TargetedDevices target, Vector3 input)
        {
#pragma warning disable CS0618
            if (simulator.currentState.targetedDeviceInput != target) simulator.targetedDeviceInput = target;
#pragma warning restore CS0618
            previous = target;
            simulator.translateXInput.manualValue = input.x;
            simulator.translateYInput.manualValue = input.y;
            simulator.translateZInput.manualValue = input.z;
        }

        Vector3 LimitReach(Vector3 input, bool left)
        {
            var controller = InputSystem.GetDevice<XRSimulatedController>(left ? CommonUsages.LeftHand : CommonUsages.RightHand);
            var headset = InputSystem.GetDevice<XRSimulatedHMD>();
            if (controller == null || headset == null || input == Vector3.zero) return Vector3.zero;
            Vector3 localForward = eyes.parent.InverseTransformDirection(eyes.forward);
            localForward.y = 0;
            if (localForward.sqrMagnitude < .0001f) return Vector3.zero;
            var yaw = Quaternion.LookRotation(localForward, Vector3.up);
            // The Workshop uses equal X/Y/Z speed and Parent translation space.
            float step = simulator.translateXSpeed * simulator.bodyTranslateMultiplier * Time.deltaTime;
            if (step <= .00001f) return Vector3.zero;
            Vector3 offset = controller.devicePosition.ReadValue() - headset.devicePosition.ReadValue();
            Vector3 delta = yaw * (input * step);
            float nextRadius = (offset + delta).sqrMagnitude;
            if (nextRadius <= Reach * Reach || nextRadius < offset.sqrMagnitude) return input;
            // Stop on the commanded line. A sideways key must not slide the hand
            // forward or down along the surface of the reach sphere.
            float along = Vector3.Dot(offset, delta.normalized);
            float discriminant = along * along + Reach * Reach - offset.sqrMagnitude;
            if (discriminant <= 0) return Vector3.zero;
            return input * Mathf.Clamp01((Mathf.Sqrt(discriminant) - along) / delta.magnitude);
        }

        void OnGUI()
        {
            if (!showHelp || !simulator || !simulator.enabled) return;
            if (incident.Phase == RunPhase.Running && incident.Mode == RunMode.Certification) return;
            GUI.Box(new Rect(10, 10, Mathf.Min(460,Screen.width-20), 78),
                "WASD move    Arrows / right drag look    Q/E height\nHold [ or ] to move the left or right hand\n" +
                "G grip / T trigger     Shift for left buttons     Ctrl fine reach\nR recenter hands     Backspace return training kit     F1 hide");
        }
#endif
    }
}
