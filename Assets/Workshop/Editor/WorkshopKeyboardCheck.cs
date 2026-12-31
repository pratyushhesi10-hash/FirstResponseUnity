using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using FirstResponse.Workshop;

public sealed class WorkshopKeyboardCheck
{
    readonly List<string> trace = new List<string>();
    Keyboard keyboard;
    Mouse mouse;
    MouseState? pointer;
    InputActionAsset simulatorActions;
    UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>? previousDevices;
    KeyboardState? pending;
    float previousCaptureDelta;
    WorkshopCheckLifetime lifetime;
    XRInteractionSimulator sim;
    Transform head;
    NearFarInteractor left, right;
    XRGrabInteractable kit;
    bool oldBackground;
    public static string Status { get; private set; }
    [MenuItem("First Response/Verify Workshop keyboard controls")]
    public static void RunWorkshop() => Run(true);
    public static void Run(bool corrected)
    {
        string scene=SceneManager.GetActiveScene().name;
        if (!Application.isPlaying || WorkshopCheckLifetime.IsRunning || !XRInteractionSimulator.instance ||
            (scene!="WorkshopIncident" && (corrected || scene!="VRFoundation")))
            throw new InvalidOperationException("Start a fresh simulated Workshop Play session.");
        var check = new WorkshopKeyboardCheck();
        check.sim=XRInteractionSimulator.instance;
        check.sim.StartCoroutine(check.RunChecked(corrected));
    }

    IEnumerator RunChecked(bool corrected)
    {
        Status="Running";
        keyboard=InputSystem.AddDevice<Keyboard>();
        mouse=InputSystem.AddDevice<Mouse>();
        simulatorActions=sim.mousePointInput.inputActionReference.action.actionMap.asset;
        previousDevices=simulatorActions.devices;
        simulatorActions.devices=new InputDevice[]{keyboard,mouse};
        oldBackground=Application.runInBackground;
        previousCaptureDelta=Time.captureDeltaTime;
        Time.captureDeltaTime=1f/60f;
        Application.runInBackground=true;
        InputSystem.onBeforeUpdate+=Flush;
        lifetime = new WorkshopCheckLifetime(Cleanup, () => Status="Interrupted");
        var stack=new Stack<IEnumerator>();
        stack.Push(TraceControls(corrected));
        string failure=null;
        while(stack.Count>0)
        {
            var e=stack.Peek();
            bool moved;
            try { moved=e.MoveNext(); }
            catch(Exception ex) { failure=ex.ToString(); break; }
            if (!moved) { stack.Pop(); continue; }
            if(e.Current is IEnumerator child) stack.Push(child);
            else yield return e.Current;
        }
        lifetime.Finish();
        Status=failure??"PASS";
        trace.Add(Status);
        File.WriteAllLines(Path.Combine(Application.dataPath,(corrected ? "../docs/captures/comfort/" : "../docs/captures/")+SceneManager.GetActiveScene().name+
            (corrected?"-keyboard-after.txt":"-keyboard-before.txt")),trace);
    }

    void Cleanup()
    {
        InputSystem.onBeforeUpdate-=Flush;
        simulatorActions.devices=previousDevices;
        if (keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (mouse.added) InputSystem.RemoveDevice(mouse);
        Time.captureDeltaTime=previousCaptureDelta;
        Application.runInBackground=oldBackground;
    }

    void Flush()
    {
        if(InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
        if (pointer.HasValue)
        {
            InputSystem.QueueStateEvent(mouse, pointer.Value);
            pointer=null;
        }
        if (!pending.HasValue) return;
        InputSystem.QueueStateEvent(keyboard,pending.Value);
        pending=null;
    }
    IEnumerator Keys(float seconds, params Key[] keys)
    {
        pending=new KeyboardState(keys);
        yield return null;
        yield return new WaitForSeconds(seconds);
    }
    static void Check(bool value,string message) { if(!value)throw new InvalidOperationException(message); }
    string Pose(Transform t) => t.localPosition.ToString("F3")+"/"+t.position.ToString("F3");
    void Snapshot(string label)
    {
        var lt=left.transform; var rt=right.transform;
        var models=UnityEngine.Object.FindObjectsByType<MeshRenderer>().Where(x=>x.enabled && (x.name=="Glove palm" || x.name=="Controller_Base")).OrderBy(x=>x.transform.position.x);
        var devices=InputSystem.devices.OfType<XRSimulatedController>();
        string raw=string.Join(" ",devices.Select(d=>d.usages[0]+" "+d.devicePosition.ReadValue().ToString("F3")+"/"+d.deviceRotation.ReadValue().eulerAngles.ToString("F0")));
        trace.Add($"{label}   mode={sim.currentState.targetedDeviceInput} Y={sim.translateYInput.ReadValue():F1} Q={keyboard.qKey.ReadValue()} E={keyboard.eKey.ReadValue()}  H={Pose(head)} L={Pose(lt)} R={Pose(rt)} visual local/world={string.Join(" ",models.Select(m=>Pose(m.transform)))} kit={Pose(kit.transform)} held={kit.isSelected} raw tracking-space XYZ/YPR={raw}");
    }
    IEnumerator TraceControls(bool corrected)
    {
        yield return Keys(1.2f);
        head=Camera.main.transform;
        var rays=UnityEngine.Object.FindObjectsByType<NearFarInteractor>();
        Check(rays.Any(r=>r.handedness==InteractorHandedness.Left) && rays.Any(r=>r.handedness==InteractorHandedness.Right),
            "Both simulated controllers must be active. Found "+rays.Length+" interactors, focus="+Application.isFocused);
        left=rays.First(h=>h.handedness==InteractorHandedness.Left);
        right=rays.First(h=>h.handedness==InteractorHandedness.Right);
        kit=corrected ? UnityEngine.Object.FindAnyObjectByType<WorkshopKit>().GetComponent<XRGrabInteractable>() : UnityEngine.Object.FindAnyObjectByType<XRGrabInteractable>();
        trace.Add(sim.GetType().FullName+" | "+SceneManager.GetActiveScene().path+" | local/world metres | "+sim.translateYInput.inputActionReference.action);
        Snapshot("Start");
        if(!corrected)
        {
            yield return Keys(.22f,Key.Q);Snapshot("Q whole body");
            yield return Keys(.22f,Key.E);Snapshot("E whole body");
            yield return Keys(.12f,Key.H);yield return Keys(.12f);Snapshot("H head only");
            yield return Keys(.35f,Key.Q);Snapshot("Q head");
            yield return Keys(.12f,Key.RightBracket);yield return Keys(.15f);
            yield return Keys(.35f,Key.E);Snapshot("E after selecting right");
            yield return Keys(1.55f,Key.D);Snapshot("Right prolonged D");
            yield return Keys(.15f,Key.R);Snapshot("R");
            yield break;
        }
        var session=UnityEngine.Object.FindAnyObjectByType<WorkshopIncident>();
        CheckRest("Spawn");
        var startEye=head.position;
        var startYaw=head.eulerAngles.y;
        yield return Keys(.45f,Key.RightArrow);
        yield return Keys(.13f);
        float turned=Mathf.DeltaAngle(startYaw,head.eulerAngles.y);
        Snapshot("Right turn");
        Check(turned>29 && turned<43 && Vector3.Distance(startEye,head.position)<.005f,"Turn speed or pivot "+turned);
        CheckRest("Turn");
        yield return Keys(.45f,Key.LeftArrow);
        yield return Keys(.13f);
        Check(Mathf.Abs(Mathf.DeltaAngle(startYaw,head.eulerAngles.y))<2,"Turn round trip");
        Snapshot("Facing bench again");
        // Reach a case and an individual packet at rest height with no Q/E,
        // even when the cursor was left pointing at the briefing monitor.
        yield return ClickPrimary();
        yield return ClickPrimary();
        Check(session.CareMode && session.Phase==RunPhase.Running,"Keyboard care start");
        float height=left.transform.position.y;
        var pick=kit.transform.position+new Vector3(0,0,-.058f);
        pick.y=height;
        yield return Align(left,Key.LeftBracket,pick,false,true);
        yield return Keys(.18f,Key.LeftBracket,Key.LeftShift,Key.G);
        Check(kit.isSelected && ReferenceEquals(kit.firstInteractorSelecting,left),"Level case grip");
        Snapshot("Level case grip");
        yield return Keys(.18f,Key.LeftBracket,Key.LeftShift,Key.G,Key.T);
        yield return Keys(.83f);
        Check(session.Bench.Deployed,"Keyboard open");
        var wipe=session.Bench.items.Single(i=>i.kind==Supply.Wipe);
        pick=wipe.transform.position+new Vector3(0,0,-.024f);
        pick.y=height;
        yield return Align(left,Key.LeftBracket,pick,false,true);
        yield return Keys(.7f,Key.LeftBracket,Key.LeftShift,Key.G);
        Snapshot("Level wipe grip");
        Check(wipe.Held && Mathf.Abs(left.transform.position.y-height)<.004f &&
            Vector3.Distance(head.position,startEye)<.006f,"Grip wipe at work height");
        Check(Vector3.Dot(wipe.transform.up,Vector3.up)>.98f,"Wipe not level "+wipe.transform.eulerAngles);
        var from=left.transform.position;
        yield return Keys(.2f,Key.LeftBracket,Key.LeftShift,Key.G,Key.LeftCtrl,Key.D);
        float fineTravel=Vector3.Distance(left.transform.position,from);
        trace.Add($"Precision travel {fineTravel:F4} m. Right turn {turned:F2} degrees.");
        Check(fineTravel>.015f && fineTravel<.04f && wipe.Held,"Fine movement while gripping");
        yield return Keys(.18f);
        session.Exit();
        session.ShowModes();
        yield return Keys(.22f,Key.R);
        yield return Keys(.17f);
        CheckRest("After packet");
        yield return ClickPrimary("More events");
        Check(!session.CareMode,"Keyboard handling toggle");
        yield return ClickPrimary();
        Check(session.Phase==RunPhase.Briefing, "Mouse aim / T did not open Training");
        yield return ClickPrimary();
        Check(session.Phase==RunPhase.Running, "Mouse aim / T did not begin Training");
        trace.Add("Mouse aim + keyboard T opened Training and Begin");
        for(int i=0;i<5;i++)
        {
            var start=head.position;var l=left.transform.position-start;var r=right.transform.position-start;
            yield return Keys(.19f,Key.Q);var down=head.position.y;Snapshot("Down "+(i+1));
            yield return Keys(.19f,Key.E);Snapshot("Up "+(i+1));
            Check(down<start.y-.04f && head.position.y>down+.04f,"Asymmetric body height");
            Check(Vector3.Distance(l,left.transform.position-head.position)<.012f && Vector3.Distance(r,right.transform.position-head.position)<.012f,"Hands detached in body mode");
        }
        yield return Keys(.12f);
        var h0=head.position;
        yield return Keys(2f,Key.RightBracket,Key.D);
        Snapshot("Right reach limit");
        Check(Vector3.Distance(h0,head.position)<.008f && Vector3.Distance(head.position,right.transform.position)<.85f,"Right reach limit");
        yield return Keys(.2f,Key.R);yield return Keys(.1f);
        CheckRest("Recenter");
        yield return Keys(.62f,Key.W);Snapshot("Body forward stopped at bench");
        Check(head.position.z>h0.z+.15f && Mathf.Abs(head.position.z-.185f)<.006f,"Bench stop");
        CheckRest("Forward");
        yield return Keys(.14f);
        yield return Keys(.23f,Key.S);
        yield return Keys(.12f);
        Check(head.position.z<.08f && head.position.z>-.12f,"Bench retreat");
        foreach(bool isLeft in new[]{true,false})
        {
            var hand=isLeft?left:right;
            Key select=isLeft?Key.LeftBracket:Key.RightBracket;
            var body=kit.GetComponent<Rigidbody>();
            yield return Keys(.12f,Key.R);yield return Keys(.12f);
            var target=body.position+new Vector3(0,.019f,-.055f);
            yield return Align(hand,select,target,false,isLeft);
            var heldKeys=isLeft?new[]{select,Key.LeftShift,Key.G}:new[]{select,Key.G};
            yield return Keys(.24f,heldKeys);
            Snapshot("Keyboard pickup "+hand.handedness);
            Check(kit.isSelected && ReferenceEquals(kit.firstInteractorSelecting,hand),"Keyboard grab "+hand.handedness);
            var before=body.position;
            yield return Keys(.2f,isLeft?new[]{Key.LeftShift,Key.G,Key.E}:new[]{Key.G,Key.E});
            Snapshot("Held kit body up");
            Check(kit.isSelected && body.position.y>before.y+.045f,"Held kit failed to follow body");
            if(isLeft)
            {
                var heldPosition=body.position;
                yield return Keys(.14f,Key.G,Key.LeftShift,Key.R);Snapshot("Recenter ignored during grip");
                Check(Vector3.Distance(heldPosition,body.position)<.017f,"Recenter moved a held kit");
                Check(kit.isSelected && session.Attempt.Misses==0,"Pose recenter counted as a release");
                yield return Keys(.14f,Key.G,Key.LeftShift,Key.Backspace);yield return Keys(.16f);
                Check(!kit.isSelected && session.Attempt.Misses==0,"Held Return kit scored"); 
                yield return Keys(.19f,Key.Q);
                yield return Align(hand,select,body.position+new Vector3(0,.019f,-.055f),false,true);
                yield return Keys(.22f,heldKeys);
            }
            var dock=GameObject.Find("Docked kit pose").transform.position;
            yield return Align(hand,select,hand.transform.position+Vector3.up*.12f,true,isLeft);
            yield return Align(hand,select,hand.transform.position+(dock+Vector3.up*.02f-body.position),true,isLeft);
            if (!isLeft)
                yield return Keys(.12f,Key.LeftBracket,Key.G);
            yield return Keys(.18f,isLeft ? select : Key.LeftBracket);
            Snapshot("Release "+hand.handedness);
            Check(!kit.isSelected, "Grip release after posing another hand");
            Check(session.Attempt.Outcome==RunEvent.Completed,"Placement "+hand.handedness);
            session.Begin();yield return Keys(.12f);
            Check(session.Attempt.Misses==0 && !session.Attempt.Outcome.HasValue,"Restart");
        }
    }

    void CheckRest(string stage)
    {
        var yaw=Quaternion.Euler(0,head.eulerAngles.y,0);
        foreach(var hand in new[]{left,right})
        {
            var expected = head.position + yaw*WorkshopDesktopControls.RestOffset(hand==left);
            float gap=Vector3.Distance(hand.transform.position,expected);
            trace.Add($"{stage} {hand.handedness} height {hand.transform.position.y:F3} gap {gap:F4}");
            Check(gap < .012f && hand.transform.position.y > .99f && hand.transform.position.y < 1.07f,stage+" hand "+hand.handedness+" gap "+gap);
        }
    }

    IEnumerator ClickPrimary(string button = "Primary")
    {
        var rect=(RectTransform)GameObject.Find("Incident display").transform.Find(button);
        var primaryCenter=Camera.main.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
        pointer=new MouseState { position=new Vector2(primaryCenter.x,primaryCenter.y) };
        yield return Keys(.25f,Key.RightBracket);
        UnityEngine.EventSystems.RaycastResult result;
        double deadline=Time.timeAsDouble+2;
        while (Time.timeAsDouble<deadline)
        {
            if (right.TryGetCurrentUIRaycastResult(out result) &&
                (result.gameObject==rect.gameObject || result.gameObject.transform.IsChildOf(rect))) break;
            yield return null;
        }
        bool hit=right.TryGetCurrentUIRaycastResult(out result);
        trace.Add($"Primary screen {primaryCenter:F0}, mouse {sim.mousePointInput.ReadValue():F0}, right ray {(hit?result.gameObject.name:"none")}, origin {right.transform.position:F3} direction {right.transform.forward:F3} mode {sim.currentState.targetedDeviceInput}");
        yield return Keys(.15f,Key.RightBracket,Key.T);
        yield return Keys(.2f,Key.RightBracket);
    }

    IEnumerator Align(NearFarInteractor hand, Key select, Vector3 target,bool grip,bool isLeft)
    {
        double deadline=Time.timeAsDouble+7;
        while(Vector3.Distance(hand.transform.position,target)>.017f && Time.timeAsDouble<deadline)
        {
            var diff=target-hand.transform.position;
            var keys=new List<Key>{select};
            if (grip) { keys.Add(Key.G); if(isLeft)keys.Add(Key.LeftShift); }
            if(Mathf.Abs(diff.x)>.008f)keys.Add(diff.x>0?Key.D:Key.A);
            if(Mathf.Abs(diff.y)>.008f)keys.Add(diff.y>0?Key.E:Key.Q);
            if(Mathf.Abs(diff.z)>.008f)keys.Add(diff.z>0?Key.W:Key.S);
            yield return Keys(.012f,keys.ToArray());
        }
        yield return Keys(.13f,grip?(isLeft?new[]{select,Key.LeftShift,Key.G}:new[]{select,Key.G}):new[]{select});
        Check(Vector3.Distance(hand.transform.position,target)<.04f,"Hand could not reach "+target+" from "+hand.transform.position);
    }
}

// Both checks own simulated input for the duration of one Play session.
// Unity can stop their scene-hosted coroutine without reloading the domain.
internal sealed class WorkshopCheckLifetime
{
    public static bool IsRunning { get; private set; }
    readonly Scene scene = SceneManager.GetActiveScene();
    Action cleanup;
    readonly Action interrupted;

    public WorkshopCheckLifetime(Action cleanup, Action interrupted)
    {
        this.cleanup = cleanup;
        this.interrupted = interrupted;
        IsRunning = true;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingPlayMode) Interrupt();
    }

    void OnSceneUnloaded(Scene unloaded)
    {
        if (unloaded == scene) Interrupt();
    }

    void Interrupt()
    {
        Finish();
        interrupted();
    }

    public void Finish()
    {
        if (cleanup == null) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        IsRunning = false;
        var restore = cleanup;
        cleanup = null;
        restore();
    }
}
