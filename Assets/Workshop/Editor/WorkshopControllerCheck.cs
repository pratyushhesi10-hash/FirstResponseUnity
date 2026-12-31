using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FirstResponse.Workshop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

// An explicitly invoked Editor check. All gameplay input enters through simulated
// tracked devices and the scene's real actions, interactors and uGUI buttons.
public sealed partial class WorkshopControllerCheck
{
    public static string Status { get; private set; } = "Idle";
    private readonly List<string> evidence = new List<string>();
    private readonly XRSimulatedController[] devices = new XRSimulatedController[2];
    private readonly Vector3[] positions = new Vector3[2];
    private readonly XRSimulatedControllerState?[] pendingHands = new XRSimulatedControllerState?[2];
    private XRSimulatedHMDState? pendingHead;
    private XRSimulatedHMD hmd;
    private WorkshopIncident incident;
    private WorkshopKit kit;
    private XRGrabInteractable grab;
    private XRInteractionSimulator simulator;
    private Camera eyes;
    private Transform panel;
    private bool oldBackground, oldSimulator;
    private float peakFollowError;
    private float peakGripGap;
    private const int Left = 0, Right = 1;
    private string EvidenceDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, careRun ? "../docs/captures/comfort/Play" : "../docs/captures/comfort/Handling"));
    private WorkshopCheckLifetime lifetime;

    [MenuItem("First Response/Verify Workshop with simulated controllers")]
    public static void Run() => StartRun(false);
    static void StartRun(bool careRun)
    {
        if (WorkshopCheckLifetime.IsRunning || !Application.isPlaying || SceneManager.GetActiveScene().path != "Assets/Scenes/WorkshopIncident.unity")
            throw new InvalidOperationException("Start Play in WorkshopIncident at mode selection first.");
        var check = new WorkshopControllerCheck { careRun = careRun };
        check.incident = Object.FindAnyObjectByType<WorkshopIncident>();
        check.simulator = XRInteractionSimulator.instance;
        if (!check.simulator || check.incident.Phase != RunPhase.ModeSelect)
            throw new InvalidOperationException("Start from the fresh simulator mode-selection screen.");
        check.incident.StartCoroutine(check.Guarded());
    }

    private IEnumerator Guarded()
    {
        Status = "Running";
        Directory.CreateDirectory(EvidenceDirectory);
        oldBackground = Application.runInBackground;
        oldSimulator = simulator.enabled;
        Application.runInBackground = true;
        simulator.enabled = false;
        InputSystem.onBeforeUpdate += FlushInputs;
        lifetime = new WorkshopCheckLifetime(Cleanup, () => Status = "Interrupted");
        var stack = new Stack<IEnumerator>();
        stack.Push(careRun ? CareSuite() : Suite());
        string failure = null;
        while (stack.Count > 0)
        {
            var next = stack.Peek();
            bool moved;
            try { moved = next.MoveNext(); }
            catch (Exception error) { failure = error.ToString(); break; }
            if (!moved) { stack.Pop(); continue; }
            if (next.Current is IEnumerator nested) stack.Push(nested);
            else yield return next.Current;
        }
        lifetime.Finish();
        Status = failure == null ? "PASS" : "FAILED " + failure;
        evidence.Add(Status);
        File.WriteAllLines(Path.Combine(EvidenceDirectory, "workshop-play-check.txt"), evidence);
        Debug.Log("Workshop controller check " + Status);
    }

    private void Cleanup()
    {
        InputSystem.onBeforeUpdate -= FlushInputs;
        if (simulator) simulator.enabled = oldSimulator;
        Application.runInBackground = oldBackground;
    }

    private void Expect(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private void Note(string message) { Status = message; evidence.Add(message); }
    private GameObject Part(string name) => panel.Find(name).gameObject;
    private TMP_Text Text(string name) => Part(name).GetComponent<TMP_Text>();
    private Transform Pose(string name) => GameObject.Find(name).transform;
    private Transform StartPose => Pose(incident.Mode == RunMode.Training ? "Training kit pose" : "Certification kit pose");
    private bool Hint(string name) => (Resources.FindObjectsOfTypeAll<GameObject>().First(g =>
        g.name == name && g.scene == incident.gameObject.scene)).activeInHierarchy;
    private static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
    private static IEnumerator Settle(float seconds=.2f)
    {
        double until = Time.timeAsDouble + seconds;
        do { yield return null; } while (Time.timeAsDouble < until);
        yield return null;
    }

    private void Hand(int i, Vector3 world, Quaternion aim, bool grip=false, bool trigger=false)
    {
        positions[i] = world;
        var origin = eyes.transform.parent;
        pendingHands[i] = new XRSimulatedControllerState
        {
            isTracked = true, trackingState = 3, devicePosition = origin.InverseTransformPoint(world),
            deviceRotation = Quaternion.Inverse(origin.rotation) * aim, grip = grip ? 1 : 0, trigger = trigger ? 1 : 0,
            buttons = (ushort)((grip ? 16 : 0) | (trigger ? 32 : 0))
        };
    }
    private void Head(Vector3 world, Quaternion aim)
    {
        var origin = eyes.transform.parent;
        var point = origin.InverseTransformPoint(world);
        var rot = Quaternion.Inverse(origin.rotation) * aim;
        pendingHead = new XRSimulatedHMDState
        {
            isTracked=true, trackingState=3, devicePosition=point, deviceRotation=rot, centerEyePosition=point, centerEyeRotation=rot,
            leftEyePosition=point+rot*Vector3.left*.032f, rightEyePosition=point+rot*Vector3.right*.032f,
            leftEyeRotation=rot, rightEyeRotation=rot
        };
    }

    // Queue button edges at the gameplay input update. A coroutine runs between
    // Dynamic and BeforeRender. A tracking-only BeforeRender tick can consume the
    // edge before XRI's StateChange grip is evaluated on the next Dynamic tick.
    private void FlushInputs()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        for (int i=0; i<pendingHands.Length; i++)
        {
            if (!pendingHands[i].HasValue) continue;
            InputSystem.QueueStateEvent(devices[i], pendingHands[i].Value);
            pendingHands[i]=null;
        }
        if (!pendingHead.HasValue) return;
        InputSystem.QueueStateEvent(hmd,pendingHead.Value);
        pendingHead=null;
    }
    private void Park(int hand) => Hand(hand,V(hand==Left?-.23f:.23f,1.06f,.19f),Quaternion.identity);
    private IEnumerator Click(string button, int hand=Right)
    {
        var rect = (RectTransform)Part(button).transform;
        Expect(rect.gameObject.activeInHierarchy,button+" control is hidden");
        string label = rect.GetComponentInChildren<TMP_Text>().text;
        var aimAt = rect.TransformPoint(rect.rect.center);
        var origin = aimAt - panel.forward*.31f;
        var rotation = Quaternion.LookRotation(aimAt-origin, panel.up);
        Hand(hand,origin,rotation);yield return Settle();
        var ray = Object.FindObjectsByType<NearFarInteractor>().Single(x=>x.handedness.ToString()==(hand==Left?"Left":"Right"));
        // The stabilized ray can take several input updates after a large pose change.
        double settleUntil=Time.timeAsDouble+.85;
        while(Time.timeAsDouble<settleUntil)
        {
            if(ray.TryGetCurrentUIRaycastResult(out var current) &&
                (current.gameObject==rect.gameObject || current.gameObject.transform.IsChildOf(rect))) break;
            yield return null;
        }
        bool hit=ray.TryGetCurrentUIRaycastResult(out var result);
        Expect(hit && (result.gameObject==rect.gameObject || result.gameObject.transform.IsChildOf(rect)),
            "Could not point at "+label+", UI hit "+(hit?result.gameObject.name:"none")+", origin "+origin+", aim "+aimAt);
        Hand(hand,origin,rotation,false,true);yield return Settle(.10f);
        Hand(hand,origin,rotation);yield return Settle(.14f);
        Park(hand);yield return Settle(.08f);
    }
    private IEnumerator BeginMode(RunMode mode)
    {
        yield return Click(mode==RunMode.Training?"Primary":"Secondary");
        Expect(incident.Phase==RunPhase.Briefing && incident.Attempt==null && incident.Elapsed==0 &&
            !Part("Clock").activeInHierarchy && !grab.isSelected,"Briefing started the clock or kit");
        Expect(Text("Message").text.Contains("forearm pad") && Text("Message").text.Contains("Begin"),"Briefing omitted the goal or start");
        CheckPanelText();
        if (mode==RunMode.Training) Capture("workshop-briefing.png");
        yield return Click("Primary");
        Expect(incident.Phase==RunPhase.Running && incident.Mode==mode && incident.Attempt.Events.Count==1 &&
            incident.Attempt.Misses==0 && !incident.Attempt.Outcome.HasValue,"Start did not create one fresh attempt");
        Expect(Vector3.Distance(kit.Position,StartPose.position)<.025f,"Kit layout incorrect at start");
    }
    private IEnumerator Pickup(int hand)
    {
        var ray=Object.FindObjectsByType<NearFarInteractor>().Single(x=>x.handedness.ToString()==(hand==Left?"Left":"Right"));
        var at = kit.Position + V(.014f,.014f,-.068f);
        Hand(hand,at,Quaternion.identity);
        yield return Settle(.25f);
        double until=Time.timeAsDouble+1;
        while (!ray.interactablesHovered.Contains(grab) && Time.timeAsDouble<until) yield return null;
        var before=kit.Position;var rotation=kit.transform.rotation;
        Hand(hand,at,Quaternion.identity,true);yield return Settle(.22f);
        Expect(grab.isSelected && ReferenceEquals(grab.firstInteractorSelecting,ray),"Grip failed for "+ray.handedness+" at "+at+" kit "+kit.Position+
            " interactor "+ray.transform.position+" input "+ray.selectInput.ReadIsPerformed()+" held "+grab.isSelected+
            " hovered "+string.Join(",",ray.interactablesHovered.Select(item=>item.transform.name)));
        float shift=Vector3.Distance(before,kit.Position), angle=Quaternion.Angle(rotation,kit.transform.rotation);
        Expect(shift<.035f && angle<8,"Grip snapped "+shift+" m / "+angle+" degrees");
    }
    private IEnumerator Carry(int hand,Vector3 destination)
    {
        var startKit=kit.Position;
        var from=positions[hand];var end=from+destination-kit.Position;
        double start=Time.timeAsDouble;
        float duration=Mathf.Max(.12f,Vector3.Distance(from,end)/1.6f);
        peakFollowError=0;
        peakGripGap=0;
        var holder=grab.firstInteractorSelecting;
        float fraction;
        do
        {
            fraction=Mathf.Clamp01((float)(Time.timeAsDouble-start)/duration);
            Hand(hand,Vector3.Lerp(from,end,fraction),Quaternion.identity,true);
            yield return null;
            var handPoint=holder.GetAttachTransform(grab).position;
            var kitPoint=grab.GetAttachTransform(holder).position;
            peakGripGap=Mathf.Max(peakGripGap,Vector3.Distance(handPoint,kitPoint));
            peakFollowError=Mathf.Max(peakFollowError,Vector3.Distance(Vector3.Lerp(startKit,destination,fraction),kit.Position));
        } while(fraction<1);
        yield return Settle(.20f);
    }
    private IEnumerator Release(int hand)
    {
        Hand(hand,positions[hand],Quaternion.identity);yield return Settle(.2f);Park(hand);yield return Settle(.08f);
    }
    private IEnumerator Valid(int hand)
    {
        yield return Carry(hand,kit.Position+Vector3.up*.18f);
        yield return Carry(hand,Pose("Docked kit pose").position+Vector3.up*.018f);
        yield return Release(hand);
    }
    private IEnumerator Result(RunEvent expected,int misses,params RunEvent[] events)
    {
        var run=incident.Attempt;
        Expect(incident.Phase==RunPhase.Debrief && run.Outcome==expected && !grab.isSelected && run.Misses==misses,"Unexpected end for "+expected);
        Expect(run.Events.Select(e=>e.Kind).SequenceEqual(events),"Unexpected event order for "+expected+": "+string.Join(", ",run.Events.Select(e=>e.Kind)));
        double last=-1;foreach(var entry in run.Events){Expect(entry.Seconds>=last,"Time moved backwards");last=entry.Seconds;}
        string heading = Text("Heading").text;
        string suggestion = Text("Message").text;
        var rows = new List<string>();
        int pageCount = (events.Length+4)/5;
        for (int page=0; page<pageCount; page++)
        {
            CheckPanelText();
            var lines=Text("Attempt timeline").text.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
            Expect(lines[0].Contains(ClockStamp(last)) && lines[0].Contains("Missed placements   "+misses),"Incorrect debrief totals");
            rows.AddRange(lines.Skip(1));
            Expect(Part("More events").activeInHierarchy==(pageCount>1),"Incorrect event paging controls");
            if (page+1<pageCount) yield return Click("More events");
        }
        if (pageCount>1)
        {
            yield return Click("More events");
            Expect(Text("Attempt timeline").text.Contains("00:00.0    Run began"),"First events did not restore page one");
        }
        Expect(rows.Count==events.Length,"Debrief omitted or duplicated an event");
        for (int i=0; i<events.Length; i++)
        {
            string label=events[i] switch
            {
                RunEvent.Began => "Run began", RunEvent.Pickup => "Kit picked up", RunEvent.Miss => "Released outside pad",
                RunEvent.Recovered => "Kit returned", _ => heading
            };
            Expect(rows[i]==ClockStamp(run.Events[i].Seconds)+"    "+label,"Incorrect displayed event "+rows[i]);
        }
        Expect(!string.IsNullOrWhiteSpace(suggestion),"No practice suggestion");
        if (misses>0 && expected!=RunEvent.OutOfReach)
            Expect(suggestion.Contains(ClockStamp(run.Events.First(e=>e.Kind==RunEvent.Miss).Seconds)),"Practice tip omitted the missed release");
        var viewed=string.Join(" / ",rows);
        var camera=eyes.WorldToViewportPoint(panel.position);
        Expect(Mathf.Abs(camera.x-.5f)<.04f && Mathf.Abs(camera.y-.5f)<.04f && camera.z>0,"Debrief outside current gaze "+camera);
        Note(run.Mode+" "+expected+" | "+string.Join(" > ",run.Events.Select(e=>$"{e.Kind} {e.Seconds:F2}s"))+" | screen: "+viewed.Replace("\n"," / "));
    }
    private static string ClockStamp(double seconds) =>
        TimeSpan.FromMilliseconds(Math.Floor(seconds*10+.00001)*100).ToString(@"mm\:ss\.f");

    private void CheckPanelText()
    {
        foreach (var field in panel.GetComponentsInChildren<TMP_Text>())
        {
            field.ForceMeshUpdate();
            var size=field.rectTransform.rect.size;
            Expect(field.preferredHeight<=size.y+1 && field.textBounds.size.x<=size.x+1,"Text exceeds "+field.name+" in "+incident.Phase);
        }
    }

    private void NoAids()
    {
        Expect(!Part("Primary").activeInHierarchy && !Part("Message").activeInHierarchy && !Part("Attempt timeline").activeInHierarchy && !Part("More events").activeInHierarchy &&
            !Hint("Training kit tabs") && !Hint("Training pad outline") && Part("Clock").activeInHierarchy &&
            Text("Heading").text=="Time remaining" && Part("Secondary").activeInHierarchy,"Certification showed assistance or lost timer/exit");
    }
    private IEnumerator Suite()
    {
        eyes=Camera.main;kit=Object.FindAnyObjectByType<WorkshopKit>();grab=kit.GetComponent<XRGrabInteractable>();panel=Pose("Incident display");
        hmd=InputSystem.devices.OfType<XRSimulatedHMD>().Single();
        for(int i=0;i<2;i++)devices[i]=InputSystem.devices.OfType<XRSimulatedController>().Single(d=>d.usages.Any(u=>u.ToString()==(i==Left?"LeftHand":"RightHand")));
        Note("Unity "+Application.unityVersion+" | "+SceneManager.GetActiveScene().path+" | simulated tracked devices and controller grip / trigger");
        Park(Left);Park(Right);yield return Settle(.85f);
        Expect(incident.Attempt==null && incident.Elapsed==0 && !Hint("Training pad outline"),"Dirty fresh launch");
        var initialHead=eyes.transform.position;var initialAim=eyes.transform.rotation;
        CheckPanelText();
        Expect(Text("Message").text.Contains("first on scene") && Text("Message").text.Contains("index trigger"),"Opening missing role or menu controls");
        Expect(Vector3.Distance(Pose("Training kit pose").position,Pose("Certification kit pose").position)>.3f,"Mode kit positions overlap");
        yield return Click("More events");
        Expect(!incident.CareMode, "Handling toggle failed");
        Capture("workshop-opening.png");
        Head(V(0,1.16f,0),Quaternion.identity);yield return Settle();
        foreach(string objectName in new[]{"Incident display","Silicone head","Equipment kit","Marked forearm pad","Workstation status"})
        {
            var v=eyes.WorldToViewportPoint(Pose(objectName).position);
            Expect(v.z>0 && v.x>0 && v.x<1 && v.y>0 && v.y<1,"Lower eye missed "+objectName);
        }
        Head(initialHead,initialAim);yield return Settle();Note("Opening and 1.16 m lower eye framing checked.");
        yield return BeginMode(RunMode.Training);Expect(Hint("Training kit tabs") && !Hint("Training pad outline"),"First training cue");
        yield return Pickup(Left);Expect(!Hint("Training kit tabs") && Hint("Training pad outline"),"Held training cue");
        var otherHand=kit.Position + V(.016f,.018f,-.063f);
        Hand(Right,otherHand,Quaternion.identity);yield return Settle();
        Hand(Right,otherHand,Quaternion.identity,true);yield return Settle();
        Expect(ReferenceEquals(grab.firstInteractorSelecting,Object.FindObjectsByType<NearFarInteractor>().Single(x=>x.handedness==InteractorHandedness.Left)) &&
            incident.Attempt.Events.Count==2 && incident.Attempt.Misses==0,"Second grip displaced the holding hand");
        Park(Right);yield return Settle(.12f);
        yield return Carry(Left,V(-.15f,1.19f,.53f));
        var still=kit.Position;yield return Settle(.32f);
        var drift=Vector3.Distance(still,kit.Position);Expect(drift<.006f,"Held kit drift "+drift);
        var desired=V(.01f,1.23f,.56f);yield return Carry(Left,desired);
        float follow=Vector3.Distance(desired,kit.Position);Expect(follow<.04f,"Kit follow error "+follow);
        Head(V(-.06f,1.34f,.09f),Quaternion.LookRotation(V(.045f,-.13f,.55f)));yield return Settle();
        Capture("workshop-interaction.png");
        Note($"Left grip steady drift {drift:F4} m, peak same-frame hand/kit gap {peakGripGap:F4} m, peak commanded-position error {peakFollowError:F4} m, settled error {follow:F4} m.");
        Expect(peakGripGap<.02f,"Kit separated from the moving hand by "+peakGripGap+" m");
        yield return Valid(Left);yield return Result(RunEvent.Completed,0,RunEvent.Began,RunEvent.Pickup,RunEvent.Completed);
        Head(initialHead,initialAim);yield return Settle();
        yield return Click("Primary");var sameRun=incident.Attempt;
        yield return Pickup(Right);yield return Carry(Right,V(.37f,1.03f,.56f));yield return Release(Right);
        Expect(incident.Step==TrainingStep.RetryPlacement && sameRun.Misses==1 && Text("Heading").text=="Try again","Recoverable miss failed");
        Expect(Hint("Training kit tabs") && !Hint("Training pad outline") && Text("Message").text.Contains("missed"),"Miss did not focus the kit");
        CheckPanelText();
        double elapsedAtMiss=incident.Elapsed;
        yield return Pickup(Right);yield return Valid(Right);
        Expect(incident.Attempt==sameRun && incident.Elapsed>elapsedAtMiss,"Training clock restarted");
        yield return Result(RunEvent.Completed,1,RunEvent.Began,RunEvent.Pickup,RunEvent.Miss,RunEvent.Pickup,RunEvent.Completed);
        Capture("workshop-debrief.png");

        yield return Click("Primary");yield return Pickup(Left);
        int before=incident.Attempt.Events.Count;yield return Click("Primary",Right);
        var body=kit.GetComponent<Rigidbody>();
        Expect(!grab.isSelected && incident.Attempt.Events.Count==before+1 && incident.Attempt.Misses==0 &&
            incident.Attempt.Events.Last().Kind==RunEvent.Recovered && Vector3.Distance(kit.Position,StartPose.position)<.025f &&
            body.linearVelocity.magnitude<.02f && body.angularVelocity.magnitude<.02f,"Holding recovery failed");
        Park(Left);yield return Settle();yield return Pickup(Right);
        yield return Carry(Right,kit.Position+Vector3.up*.22f);
        yield return Carry(Right,V(.96f,1.18f,.48f));var releasedFrom=kit.Position;yield return Release(Right);
        yield return Settle(.55f);
        Expect(incident.Phase==RunPhase.Running && incident.Step==TrainingStep.RecoverKit && kit.Position.y<.74f,"Drop recovery prompt failed: "+kit.Position);
        var sideways=Vector2.Distance(new Vector2(releasedFrom.x,releasedFrom.z),new Vector2(kit.Position.x,kit.Position.z));
        Expect(sideways<.10f,"Stationary release launched the kit "+sideways+" m horizontally");
        Note($"Off-bench release at {releasedFrom:F3} landed at {kit.Position:F3}, horizontal travel {sideways:F4} m.");
        yield return Click("Primary");Expect(incident.Attempt.Misses==1 && incident.Step==TrainingStep.FindKit,"Return after drop failed");
        yield return Pickup(Left);yield return Valid(Left);
        yield return Result(RunEvent.Completed,1,RunEvent.Began,RunEvent.Pickup,RunEvent.Recovered,RunEvent.Pickup,RunEvent.Miss,RunEvent.Recovered,RunEvent.Pickup,RunEvent.Completed);
        yield return Click("Secondary");Expect(incident.Attempt==null && incident.Elapsed==0 && !grab.isSelected,"Mode select retained attempt");
        yield return BeginMode(RunMode.Certification);NoAids();CheckPanelText();Capture("workshop-certification.png");
        yield return Pickup(Right);NoAids();yield return Carry(Right,V(.29f,1.44f,.62f));yield return Release(Right);
        yield return Settle(.5f);NoAids();
        Expect(incident.Phase==RunPhase.Running && kit.Position.y>.95f && kit.Position.y<1.03f,
            "An above-bench miss should settle on the bench and keep Certification running");
        yield return Pickup(Left);NoAids();yield return Valid(Left);
        yield return Result(RunEvent.Completed,1,RunEvent.Began,RunEvent.Pickup,RunEvent.Miss,RunEvent.Pickup,RunEvent.Completed);
        yield return Click("Primary");NoAids();yield return Pickup(Left);yield return Click("Secondary",Right);
        yield return Result(RunEvent.Abandoned,0,RunEvent.Began,RunEvent.Pickup,RunEvent.Abandoned);
        Park(Left);yield return Settle();yield return Click("Primary");
        yield return Pickup(Right);yield return Carry(Right,V(.91f,1.12f,.51f));yield return Release(Right);
        yield return Result(RunEvent.OutOfReach,1,RunEvent.Began,RunEvent.Pickup,RunEvent.Miss,RunEvent.OutOfReach);
        yield return Click("Primary");yield return Pickup(Left);NoAids();float limit=incident.TimeLimit;
        Expect(Mathf.Approximately(limit,90f),"Saved time limit changed");
        Note("Waiting for the saved 90-second Certification timeout with the left grip held.");
        yield return Settle(limit+.15f);
        yield return Result(RunEvent.TimedOut,0,RunEvent.Began,RunEvent.Pickup,RunEvent.TimedOut);
        Expect(Math.Abs(incident.Elapsed-limit)<.001,"Deadline was not exact");
        Park(Left);yield return Settle();yield return Click("Secondary");
        Expect(incident.Phase==RunPhase.ModeSelect && incident.Attempt==null && !Part("Clock").activeInHierarchy &&
            !Hint("Training kit tabs") && !Hint("Training pad outline") &&
            Object.FindObjectsByType<WorkshopKit>().Length==1,"Final reset or prop count failed");
    }
    private void Capture(string name)
    {
        var target=RenderTexture.GetTemporary(1280,848,24,RenderTextureFormat.ARGB32);
        var oldTarget=eyes.targetTexture;var active=RenderTexture.active;var aspect=eyes.aspect;
        Texture2D pixels=null;
        try
        {
            eyes.targetTexture=target;eyes.aspect=1280f/848f;
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            RenderPipeline.SubmitRenderRequest(eyes,request);RenderPipeline.SubmitRenderRequest(eyes,request);
            RenderTexture.active=target;pixels=new Texture2D(1280,848,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,1280,848),0,0);pixels.Apply();
            File.WriteAllBytes(Path.Combine(EvidenceDirectory,name),pixels.EncodeToPNG());
        }
        finally
        {
            if(pixels)Object.Destroy(pixels);
            RenderTexture.active=active;eyes.targetTexture=oldTarget;eyes.aspect=aspect;RenderTexture.ReleaseTemporary(target);
        }
    }
}
