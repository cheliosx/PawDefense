// GameView 720x1280 or SimulatorWindow 1170x2532. Run with eval-runtime in Battle.scene.
bool notch=false;
var d=UnityEngine.Object.FindObjectOfType<PawDefense.BattleDirector>();
foreach(var w in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>()) if(w.GetType().Name==(notch?"SimulatorWindow":"GameView")){w.Focus();w.Repaint();break;}
await System.Threading.Tasks.Task.Delay(650);
var es=UnityEngine.EventSystems.EventSystem.current;
int checks=0;string report=$"{UnityEngine.Screen.width}x{UnityEngine.Screen.height}";
System.Action<bool,string> check=(b,n)=>{if(!b)throw new System.Exception(report+" FAIL "+n);checks++;};
System.Func<string,UnityEngine.GameObject> obj=n=>UnityEngine.GameObject.Find("Battle HUD/Safe area/"+n);
System.Func<string,UnityEngine.GameObject> hit=n=>{var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=7,position=obj(n).transform.position};var results=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(e,results);return results.Count>0?results[0].gameObject:null;};
System.Action<string> click=n=>{check(hit(n)==obj(n),"hit "+n);var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=7,position=obj(n).transform.position};UnityEngine.EventSystems.ExecuteEvents.Execute(obj(n),e,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);};
System.Func<int,string> card=i=>"Blessings/Choose/Card "+(i+1);
System.Action<string> shot=name=>UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/M3-"+name+".png"));
var state=UnityEngine.Random.state;var cfg=UnityEngine.JsonUtility.FromJson<PawDefense.Content>(d.stageData.text);
// A deterministic UI fixture, separate from the 20 recorded games.
const int seed=26;
UnityEngine.Random.InitState(seed);d.Restart();UnityEngine.Random.state=state;
for(int i=0;i<3;i++){d.Summon();await System.Threading.Tasks.Task.Delay(320);}
var a=d.Sim;d.StartRound();d.ToggleSpeed();
// Use an identical reference simulation to skip only to just BEFORE each prompt, leaving the transition to Update.
check(a.PetAt(1).id=="fox"&&a.PetAt(2).id=="rabbit","fixture");
var baseline=UnityEngine.Random.state;UnityEngine.Random.InitState(seed);var mirror=new PawDefense.BattleSim(cfg,UnityEngine.Random.Range(1,int.MaxValue),UnityEngine.Random.Range(1,int.MaxValue));UnityEngine.Random.state=baseline;
for(int i=0;i<3;i++)mirror.Summon(out _);
for(int pick=0;pick<4;pick++){
 for(int j=0;j<4000&&!mirror.AwaitingChoice&&!mirror.Lost;j++)mirror.Step();
 check(mirror.AwaitingChoice,"mirror");
 for(int j=0;j<4000&&a.TimeMs<mirror.TimeMs-200&&!a.AwaitingChoice;j++)a.Step();
 if(pick==0){var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=3,position=obj("Slot 1").transform.position};UnityEngine.EventSystems.ExecuteEvents.Execute(obj("Slot 1"),e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);e.position=obj("Slot 2").transform.position;UnityEngine.EventSystems.ExecuteEvents.Execute(obj("Slot 1"),e,UnityEngine.EventSystems.ExecuteEvents.dragHandler);check(obj("Drag preview").activeInHierarchy,"start drag");}
 await System.Threading.Tasks.Task.Delay(570);
 check(a.AwaitingChoice&&a.Wave==2*pick+2&&a.Picked.Count==pick&&a.Choices.Count==3&&a.Gold==mirror.Gold&&a.TimeMs==mirror.TimeMs,"present");
 check(!d.CanManage&&a.Mobs.Count==0&&a.Attacks.Count==0&&(!obj("Drag preview")||!obj("Drag preview").activeInHierarchy),"gate");
 var corners=new UnityEngine.Vector3[4];((UnityEngine.RectTransform)obj("Blessings/Choose").transform).GetWorldCorners(corners);
 check(System.Array.TrueForAll(corners,x=>UnityEngine.Screen.safeArea.Contains((UnityEngine.Vector2)x)),"safe");
 for(int k=0;k<3;k++)check(hit(card(k))==obj(card(k))&&obj(card(k)).GetComponentInChildren<UnityEngine.UI.RawImage>().texture==d.blessingIcons,"card "+k);
 foreach(var control in new[]{"Summon","Speed","Pause","Upgrade","Slot 1"})check(hit(control)!=obj(control),"blocked "+control);
 int money=a.Gold,ms=a.TimeMs,wait=a.BreakMs,speed=d.Speed;var pos=d.defenders[0].localPosition;var rot=d.defenders[0].localRotation;
 d.ToggleSpeed();d.TogglePause();d.Summon();d.Upgrade();
 check(a.Upgrade()==PawDefense.BoardResult.Choosing&&a.Summon(out _)==PawDefense.BoardResult.Choosing&&a.Sell(0)==PawDefense.BoardResult.Choosing&&a.Move(0,1)==PawDefense.BoardResult.Choosing,"core locks");
 if(pick==0){d.SendMessage("OnApplicationPause",true);d.SendMessage("OnApplicationPause",false);shot(notch?"Notch":"Choice");}
 await System.Threading.Tasks.Task.Delay(470);check(a.Gold==money&&ms==a.TimeMs&&wait==a.BreakMs&&pos==d.defenders[0].localPosition&&rot==d.defenders[0].localRotation&&speed==d.Speed&&!d.Paused,"freeze");
 int selected=0;for(int i=0;i<3;i++)if(a.Choices[i].id=="cat_volley"||a.Choices[i].id=="cash")selected=i;
 string chosen=a.Choices[selected].id;var btn=obj(card(selected)).GetComponent<UnityEngine.UI.Button>();click(card(selected));btn.onClick.Invoke();
 check(mirror.Choose(chosen)&&a.Gold==mirror.Gold&&d.CanManage&&!a.AwaitingChoice&&a.Picked.Count==pick+1&&a.Picked[pick].id==chosen,"choose once");
 float t=UnityEngine.Time.unscaledTime;await System.Threading.Tasks.Task.Delay(380);int delta=a.TimeMs-ms;
 check(delta>0&&d.Speed==speed&&UnityEngine.Mathf.Abs(delta-1000*(UnityEngine.Time.unscaledTime-t)*speed)<160,"speed");report+=$" W{a.Wave}:{chosen}@{speed}x+{delta}";
 d.ToggleSpeed();
 for(int q=0;q<2&&mirror.Gold>=100&&mirror.Occupied<7;q++){d.Summon();mirror.Summon(out _);check(a.Gold==mirror.Gold,"buy");await System.Threading.Tasks.Task.Delay(310);}
}
for(int j=0;j<4000&&!mirror.Won&&!mirror.Lost;j++)mirror.Step();for(int j=0;j<4000&&a.TimeMs<mirror.TimeMs-300;j++)a.Step();await System.Threading.Tasks.Task.Delay(680);
check(a.Won&&a.Picked.Count==4&&a.Kills==254&&obj("Modal shade/Result/Restart").activeInHierarchy,"victory");
if(!notch){shot("Result");await System.Threading.Tasks.Task.Delay(250);}click("Modal shade/Result/Restart");
check(d.Sim.Picked.Count==0&&!d.Sim.AwaitingChoice&&d.Sim.MergeCount==0&&d.Sim.DamageBonusPermille==0&&d.Speed==1&&d.Sim.Gold==300,"restart");
return report+" checks="+checks;