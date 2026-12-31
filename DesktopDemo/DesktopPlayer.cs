using UnityEngine;
using UnityEngine.Scripting;
using System.Runtime.InteropServices;
using FirstResponse.Workshop;

[DefaultExecutionOrder(-20)]
public class DesktopPlayer : MonoBehaviour
{
    [DllImport("__Internal")] static extern void StationUI(string text);
    WorkshopIncident game;
    WorkshopKit kit;
    CareBench bench;
    Camera view;
    Transform dock;
    Vector3 cursor,anchor;
    float yaw,pitch,side,forward,nudge;
    bool carrying,press,paused,crouch,started,aim;
    string last="";
    void Start(){
        view=GetComponent<Camera>();
        game=FindAnyObjectByType<WorkshopIncident>();
        kit=FindAnyObjectByType<WorkshopKit>();
        bench=game.Bench;
        dock=GameObject.Find("Docked kit pose").transform;
        Home(); Application.targetFrameRate=60;
    }
    void Home(){
        yaw=0;pitch=27;crouch=false;
        transform.SetPositionAndRotation(new Vector3(0,1.52f,-.11f),Quaternion.Euler(pitch,yaw,0));
        side=forward=nudge=0; carrying=press=aim=false;
    }
    bool Near(Vector3 p)=>Vector3.Distance(transform.position,p)<1.65f;
    Vector3 PlaneAt(float y){
        var ray=view.ViewportPointToRay(cursor);
        float length=(y-ray.origin.y)/Mathf.Min(-.01f,ray.direction.y);
        return ray.GetPoint(Mathf.Clamp(length,.1f,1.42f));
    }
    void MoveKit(){
        var dest=aim?dock.position:carrying?transform.position+transform.forward*.65f:PlaneAt(dock.position.y-.066f)+Vector3.up*.066f;
        if(Near(dest))kit.DockAt(dest);
    }
    void FocusTool(){
        aim=true;
        anchor=bench.Active && bench.Active.kind==Supply.Wipe?Vector3.left*.032f:Vector3.zero;
    }
    [Preserve] public void Command(string raw){
        var a=raw.Split(',');
        var op=a[0];
        if(op=="start"||op=="menu"){
            Time.timeScale=1;paused=false;
            game.Exit();game.ShowModes(); Home();last="";
            started=op=="start";
            if(!started)return;
            if(game.CareMode!=(a[1]=="care"))game.SwitchExercise();
            if(a[2]=="timed")game.ChooseCertification();else game.ChooseTraining();
            game.Begin();return;
        }
        if(!started||game.Phase!=RunPhase.Running)return;
        if(op=="pause"||op=="resume"){
            paused=op=="pause";Time.timeScale=paused?0:1;
            side=forward=nudge=0;press=false;return;
        }
        if(paused)return;
        var item=bench.Active;
        switch(op){
        case "move":side=float.Parse(a[1]);forward=float.Parse(a[2]);nudge=float.Parse(a[3]);break;
        case "look":yaw+=float.Parse(a[1])*.18f;pitch=Mathf.Clamp(pitch+float.Parse(a[2])*.18f,-68,80);break;
        case "point":carrying=false;cursor=new Vector3(float.Parse(a[1]),float.Parse(a[2]),0);aim=false;break;
        case "home":Home();break;
        case "crouch":crouch=!crouch;break;
        case "reset":game.Recover();carrying=press=aim=false;break;
        case "focus":FocusTool();break;
        case "drop":
            if(item)item.Drop();else if(kit.Held){MoveKit();kit.Drop();}
            press=false;break;
        case "use":
            if(item){item.OpenPacket();FocusTool();}
            else if(!bench.Open && Near(kit.transform.position)){
                if(game.CareMode){if(!kit.Held)kit.Take();bench.OpenDesktop();}
                else if(kit.Held){MoveKit();kit.Drop();}else{kit.Take();aim=false;carrying=true;}
            }
            break;
        case "pick":
            if(!item && bench.Deployed && Near(kit.transform.position)){
                var tool=bench.items[int.Parse(a[1])];
                if(tool.gameObject.activeInHierarchy)tool.Take();
            }
            break;
        case "keyboard":
            if(item && item.Ready)FocusTool();
            goto case "down";
        case "down":
            if(item){
                if(!item.Ready){item.OpenPacket();FocusTool();}else press=true;
            }else if(kit.Held){MoveKit();kit.Drop();}
            else if(!bench.Open&&Near(kit.transform.position)){
                var p=PlaneAt(kit.transform.position.y+.035f);
                if(Vector3.Distance(p,kit.transform.position)<.18f)Command("use");
            }else if(bench.Deployed && Near(kit.transform.position)){
                var p=kit.transform.InverseTransformPoint(PlaneAt(kit.transform.position.y+.024f));
                if(Mathf.Abs(p.z)<.10f&&Mathf.Abs(p.x)<.10f)Command("pick,"+Mathf.Clamp(Mathf.RoundToInt(p.x/.057f)+1,0,2));
            }
            break;
        case "up":
            if(press&&item&&item.kind==Supply.Dressing)item.Drop();
            press=false;break;
        }
    }
    void Update(){
        if(!started||paused)return;
        if(game.Phase==RunPhase.Debrief){
            started=false;
            StationUI("end|"+game.Attempt.Outcome+"|"+game.Elapsed.ToString("F1")+"|"+(game.CareMode?game.Attempt.Care.Rejections:game.Attempt.Misses));
            return;
        }
        var dt=Time.deltaTime;
        var p=transform.position;
        p+=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(new Vector3(side,0,forward),1)*dt*1.55f;
        p.x=Mathf.Clamp(p.x,-2.2f,2.2f);p.z=Mathf.Clamp(p.z,-2.1f,.16f);
        p.y=Mathf.MoveTowards(p.y,crouch?1.22f:1.52f,dt*1.6f);
        transform.SetPositionAndRotation(p,Quaternion.Euler(pitch,yaw,0));
        var item=bench.Active;
        if(!item)press=false;
        if(kit.Held && !game.CareMode){
            MoveKit();
        }
        if(item&&item.Held){
            var pad=bench.surface;
            if(aim && bench.Active.Ready && (!press || bench.Active.kind!=Supply.Wipe || game.Attempt.Care.State==Gesture.Contact))anchor.x=Mathf.Clamp(anchor.x+nudge*dt*.102f,-.042f,.042f);
            var q=aim?anchor:pad.InverseTransformPoint(PlaneAt(pad.position.y));
            q.y=press?.006f:.075f;
            var goal=item.Ready?pad.TransformPoint(q):kit.transform.position+Vector3.up*.155f;
            if(!Near(goal))goal=transform.position+transform.forward*.6f;
            item.transform.SetPositionAndRotation(Vector3.MoveTowards(item.transform.position,goal,dt*(press?.155f:1.7f)),pad.rotation);
            var rb=item.GetComponent<Rigidbody>();rb.position=item.transform.position;rb.rotation=item.transform.rotation;
        }
        var seq=game.Attempt.Care;
        string msg=game.Step==TrainingStep.RecoverKit?"Press B to return the kit":!Near(kit.transform.position)?"Walk closer to the bench  /  H to return":
          !game.CareMode?(kit.Held?"Aim at the pad and click to place  /  F to center":"Click the case or press E to carry it"):
          !bench.Open?"Click the case or press E to open":!bench.Deployed?"Opening case":
          !item?"Choose a packet   /   1 Wipe     2 Gauze     3 Dressing":
          !item.Ready?"Press E to unwrap the "+item.kind:
          item.kind==Supply.Wipe?"Hold Space for 1 second, then hold → to wipe":
          item.kind==Supply.Swab?(seq.State==Gesture.Lift?"Release to lift the gauze":"Press and lift twice   /   Space or mouse"):
          seq.State==Gesture.Ready?"Release to leave the dressing":"Hold flat until ready   /   Space or mouse";
        string info="run|"+msg+"|"+seq.Completed+"|"+(int)(game.Mode==RunMode.Training?game.Elapsed:game.TimeLimit-game.Elapsed)+"|"+(bench.Feedback??"");
        if(info!=last){StationUI(info);last=info;}
    }
}
