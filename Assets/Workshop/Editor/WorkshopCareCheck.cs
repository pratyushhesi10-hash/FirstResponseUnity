using System;
using System.Collections;
using System.Linq;
using FirstResponse.Workshop;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

public sealed partial class WorkshopControllerCheck
{
    bool careRun;
    [MenuItem("First Response/Verify forearm exercise")]
    public static void RunCare() => StartRun(true);

    IEnumerator OpenCase(int hand)
    {
        yield return Pickup(hand);
        Hand(hand,positions[hand],Quaternion.identity,true,true);
        yield return Settle(.18f);
        Expect(incident.Bench.Open,"Case trigger failed at "+kit.transform.position+" held="+kit.Held);
        yield return Release(hand);
        yield return Settle(.55f);
        Expect(incident.Bench.Deployed && incident.Bench.items.All(i=>i.Grab.isActiveAndEnabled),"Packets unavailable");
        Note("Case opened, three separate grips enabled");
    }

    IEnumerator Take(int hand, Supply which, bool unwrap=true)
    {
        var item=incident.Bench.items[(int)which];
        var p=item.transform.position+V(0,.015f,-.025f);
        Hand(hand,p,Quaternion.identity);
        yield return Settle();
        var ray=Object.FindObjectsByType<NearFarInteractor>().Single(x=>x.handedness.ToString()==(hand==Left?"Left":"Right"));
        Hand(hand,p,Quaternion.identity,true);
        yield return Settle(.25f);
        Expect(item.Held,which+" missing at "+p+" selected "+string.Join(",",ray.interactablesSelected.Select(x=>x.transform.name))+" hovered "+string.Join(",",ray.interactablesHovered.Select(x=>x.transform.name)));
        Hand(hand,p+Vector3.up*.13f,Quaternion.identity,true);
        yield return Settle();
        if (unwrap)
        {
            Hand(hand,positions[hand],Quaternion.identity,true,true);yield return Settle(.13f);
            Hand(hand,positions[hand],Quaternion.identity,true);yield return Settle(.12f);
            if (which==incident.Attempt.Care.Required)
                Expect(item.Ready && item.opened.activeSelf && !item.wrapper.activeSelf,"Failed to unwrap "+which);
        }
    }

    IEnumerator ApplyItem(int hand, Supply kind, bool pictures)
    {
        var bench=incident.Bench;
        var item=bench.items[(int)kind];
        yield return Take(hand,kind);
        Vector3 at = positions[hand]+bench.surface.position-item.transform.position+Vector3.up*.006f;
        Hand(hand,at+Vector3.up*.07f,Quaternion.identity,true);
        yield return Settle();
        if (kind==Supply.Wipe)
        {
            Hand(hand,at+Vector3.left*.031f,Quaternion.identity,true);
            yield return Settle(.25f);
            Expect(incident.Attempt.Care.Completed==0,"Stationary wipe succeeded");
            if (pictures) Capture("wipe.png");
            for(int i=-3;i<=3;i++)
            {
                Hand(hand,at+Vector3.right*(.009f*i),Quaternion.identity,true);
                yield return Settle(.06f);
            }
            Expect(!bench.dust.activeSelf,"Wipe left dust, state "+incident.Attempt.Care.State+" item "+item.transform.position);
        }
        if(kind==Supply.Swab)
        {
            Hand(hand,at,Quaternion.identity,true);yield return Settle(.32f);
            Expect(incident.Attempt.Care.State==Gesture.Lift,"Static swab failed to request lift");
            Hand(hand,at+Vector3.up*.06f,Quaternion.identity,true);yield return Settle(.25f);
            Expect(incident.Attempt.Care.State==Gesture.PatAgain,"Missing second pat prompt");
            Hand(hand,at,Quaternion.identity,true);yield return Settle(.30f);
        }
        if(kind==Supply.Dressing)
        {
            Hand(hand,at,Quaternion.identity,true);yield return Settle(.82f);
            double end=Time.timeAsDouble+2.5;
            while (incident.Attempt.Care.State==Gesture.Contact && Time.timeAsDouble<end) yield return null;
            Expect(incident.Attempt.Care.State==Gesture.Ready && incident.Phase==RunPhase.Running,"Dressing should await release at "+bench.surface.InverseTransformPoint(item.transform.position)+" state "+incident.Attempt.Care.State+" dwell "+incident.Attempt.Care.Dwell);
            if(pictures)Capture("press.png");
        }
        yield return Release(hand);
        Expect(incident.Attempt.Care.Completed==(int)kind+1,"Gesture incomplete: "+kind);
        Note(kind+" recorded with "+(hand==Left?"left":"right")+" grip");
    }

    IEnumerator Exercise(RunMode mode)
    {
        var guided=mode==RunMode.Training;
        yield return Click(guided?"Primary":"Secondary");
        CheckPanelText();
        yield return Click("Primary");
        var bench=incident.Bench;
        Expect(incident.CareMode && incident.Phase==RunPhase.Running && incident.Mode==mode,"Exercise mode");
        if(!guided) NoAids();
        if(guided)
        {
            yield return Pickup(Left);
            yield return Valid(Left);
            Expect(incident.Phase==RunPhase.Running && !bench.Open,"Case placement bypassed exercise");
            yield return Click("Primary");
            Note("Case placement alone did not pass");
        }
        yield return OpenCase(guided?Left:Right);
        var view=eyes.transform.position;
        var initial=eyes.transform.rotation;
        if(guided)
        {
            Head(V(-.15f,1.345f,.19f),Quaternion.LookRotation(V(-.13f,-.28f,.44f)));
            yield return Settle();Capture("open.png");
            yield return Take(Right,Supply.Dressing);
            yield return Release(Right);
            Expect(incident.Attempt.Care.Rejections==1 && incident.Attempt.Care.Completed==0,"Wrong order accepted");
            yield return Take(Left,Supply.Wipe,false);
            yield return Release(Left);
            Expect(incident.Attempt.Care.Rejections==2 && incident.Attempt.Care.Completed==0,"Sealed item accepted");
            yield return Take(Left,Supply.Wipe);
            yield return Click("Primary",Right);
            yield return Release(Left);
            Expect(!bench.Open && !bench.Active && bench.items.All(i=>!i.Held && !i.gameObject.activeSelf),"Held restock");
            Note("Wrong order and sealed release rejected. Restock canceled held supply");
            yield return OpenCase(Left);
            Head(V(-.02f,1.35f,.19f),Quaternion.LookRotation(V(.045f,-.275f,.415f)));
            yield return Settle();
        }
        yield return ApplyItem(guided?Left:Right,Supply.Wipe,guided);
        if(!guided) NoAids();
        yield return ApplyItem(guided?Right:Left,Supply.Swab,guided);
        if(guided)
        {
            yield return Take(Right,Supply.Dressing);
            var held=bench.Active;
            var center=positions[Right]+bench.surface.position-held.transform.position+Vector3.up*.006f;
            Hand(Right,center+Vector3.right*.014f,Quaternion.identity,true);
            yield return Settle(.84f);
            Expect(incident.Attempt.Care.State==Gesture.Moving,"Off-center dressing accepted");
            Hand(Right,center,Quaternion.identity,true);yield return Settle(.12f);
            Expect(incident.Attempt.Care.State==Gesture.Contact,"No brief contact");
            yield return Release(Right);
            Expect(incident.Attempt.Care.Rejections==3 && incident.Attempt.Care.Completed==2,"Early dressing release");
        }
        yield return ApplyItem(guided?Right:Left,Supply.Dressing,guided);
        Expect(incident.Phase==RunPhase.Debrief && incident.Attempt.Outcome==RunEvent.Completed && bench.dressing.activeSelf,"Completion");
        CheckPanelText();
        Note(mode+" "+string.Join(" > ",incident.Attempt.Events.Select(x=>$"{x.Kind} {x.Seconds:0.00}")));
        if(guided)
        {
            Capture("debrief.png");
            var first=Text("Attempt timeline").text;
            yield return Click("More events");
            CheckPanelText();
            var page=Text("Attempt timeline").text;
            Expect(first!=page && page.Contains(ClockStamp(incident.Attempt.Events[5].Seconds)+"    Case opened"),"Page two event missing");
            yield return Click("Primary");
            Expect(!bench.Open && incident.Attempt.Care.Completed==0 && incident.Attempt.Care.Rejections==0 && bench.dust.activeSelf && !bench.dressing.activeSelf,"Restart");
            yield return OpenCase(Right);
            yield return Take(Left,Supply.Wipe);
            yield return Click("Secondary",Right);
            yield return Release(Left);
            Expect(incident.Attempt.Outcome==RunEvent.Abandoned && !bench.items.Any(i=>i.Held),"Held exit");
            Note("Retry, paging and exit while holding passed");
        }
        yield return Click("Secondary");
        Head(view,initial);yield return Settle();
    }

    IEnumerator CareSuite()
    {
        eyes=Camera.main;kit=Object.FindAnyObjectByType<WorkshopKit>();grab=kit.GetComponent<XRGrabInteractable>();panel=Pose("Incident display");
        hmd=InputSystem.devices.OfType<XRSimulatedHMD>().Single();
        for(int i=0;i<2;i++)devices[i]=InputSystem.devices.OfType<XRSimulatedController>().Single(d=>d.usages.Any(u=>u.ToString()==(i==Left?"LeftHand":"RightHand")));
        Park(Left); Park(Right); yield return Settle(.85f);
        CheckPanelText(); Capture("start.png");
        yield return Exercise(RunMode.Training);
        yield return Exercise(RunMode.Certification);
        Expect(incident.Phase==RunPhase.ModeSelect && !incident.Bench.Open && incident.Attempt==null,"Final reset");
        yield return Click("Secondary");
        yield return Click("Primary");
        yield return OpenCase(Right);
        yield return Take(Left,Supply.Wipe);
        Note("Waiting for timed care deadline with opened wipe held");
        yield return Settle(incident.TimeLimit-(float)incident.Elapsed+.2f);
        Expect(incident.Attempt.Outcome==RunEvent.TimedOut && Math.Abs(incident.Elapsed-incident.TimeLimit)<.001 &&
            !incident.Bench.Active && incident.Bench.items.All(t=>!t.Held && !t.gameObject.activeSelf),"Care deadline cleanup");
        CheckPanelText();
        Note("Timed care expired at "+incident.Elapsed+" seconds. All supplies released.");
        yield return Release(Left);
        yield return Click("Secondary");
        Expect(incident.Phase==RunPhase.ModeSelect && incident.Attempt==null,"Timeout reset");
    }
}
