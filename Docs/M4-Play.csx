// eval-runtime --stdin; uses an isolated directory even when a real game is in progress.
bool notch=false;
var d=UnityEngine.Object.FindObjectOfType<PawDefense.BattleDirector>();
foreach (var w in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>()) if(w.GetType().Name==(notch?"SimulatorWindow":"GameView")){w.Focus();w.Repaint();break;}
await System.Threading.Tasks.Task.Delay(680);
for(int i=0;i<60 && (Screen.width!=(notch?1170:720)||Screen.height!=(notch?2532:1280));i++) await System.Threading.Tasks.Task.Delay(50);
var cfg=UnityEngine.JsonUtility.FromJson<PawDefense.Content>(d.stageData.text);
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var type=d.GetType();
var root=System.IO.Path.GetFullPath("Temp/M4Play-"+System.Guid.NewGuid().ToString("N"));
var store=new PawDefense.LocalStore(root);
var es=UnityEngine.EventSystems.EventSystem.current;
int checks=0;
string report=$"{Screen.width}x{Screen.height}";
void Check(bool ok,string id){
    if(Screen.width!=(notch?1170:720)||Screen.height!=(notch?2532:1280))throw new System.Exception("Display changed: "+Screen.width+"x"+Screen.height+" after "+checks);
    if(!ok) throw new System.Exception(report+" FAIL "+id+" after "+checks); checks++;
}
UnityEngine.GameObject Obj(string path)=>UnityEngine.GameObject.Find("Battle HUD/"+path);
async System.Threading.Tasks.Task Click(string path){
    await System.Threading.Tasks.Task.Delay(100);
    Canvas.ForceUpdateCanvases(); var go=Obj(path); Check(go!=null,path);
    var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=7,position=go.transform.position};
    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(e,hits);
    Check(hits.Count>0&&hits[0].gameObject==go,"raycast "+path+" got "+(hits.Count>0?hits[0].gameObject.name:"none"));
    UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
}
async System.Threading.Tasks.Task Wait(){for(int i=0;i<150&&d.Saving;i++)await System.Threading.Tasks.Task.Delay(20);Check(!d.Saving,"save timeout");}
async System.Threading.Tasks.Task Shot(string name){
    if(notch && name!="Home" && name!="Load")return;
    await System.Threading.Tasks.Task.Delay(140);
    ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/M4-"+(notch?"Notch-":"")+name+".png"));
    await System.Threading.Tasks.Task.Delay(190);
}
PawDefense.SaveBook book=null;
async System.Threading.Tasks.Task Reload(){
    await Wait();
    book=new PawDefense.SaveBook(cfg,store);await book.Load();
    type.GetProperty("Book",flags).SetValue(d,book);
    type.GetMethod("ShowHome",flags).Invoke(d,null);
    await System.Threading.Tasks.Task.Delay(140);
}
void Safe(){
    foreach(var btn in Obj("Home").GetComponentsInChildren<UnityEngine.UI.Button>()){
        var corners=new Vector3[4];((RectTransform)btn.transform).GetWorldCorners(corners);
        Check(System.Array.TrueForAll(corners,p=>Screen.safeArea.Contains((Vector2)p)),"unsafe "+btn.name);
    }
}
var update=type.GetMethod("Update",flags);var accumulator=type.GetField("accumulator",flags);
async System.Threading.Tasks.Task Boundary(){
    int wave=book.Run.nextWave;
    for(int i=0;i<2400&&!d.Saving&&!d.Finished&&!d.Sim.AwaitingChoice;i++){
        accumulator.SetValue(d,.35f);update.Invoke(d,null);
        if(d.Sim.Wave==wave && d.Sim.BreakMs>0)break;
        if(d.Saving && !d.Finished && d.Sim.Wave<wave) await Wait();
    }
    await Wait();
    Check(d.Finished || (book.Run.nextWave==wave+1&&book.Run.gold==d.Sim.Gold),"checkpoint W"+wave);
}
const string h="Home/", b="Safe area/", wns="Windows/", ok="Windows/Confirm/OK",cancel="Windows/Confirm/Cancel", modal="Safe area/Modal shade/Result/",card="Safe area/Blessings/Choose/Card ";
await Reload();
Check(d.AtHome&&book.Run==null&&Screen.width==(notch?1170:720),"home");Safe();await Shot("Home");
await Click(h+"Load");Check(!Obj(wns+"Load"),"no save");
await Click(h+"Stage 3");await Click(h+"Challenge");Check(d.AtHome,"lock");
await Click(h+"Pets");await System.Threading.Tasks.Task.Delay(100);await Click(wns+"Pets/Pet 2");await Shot("Pets");await Click(wns+"Pets/Close");
await Click(h+"Rules");await Shot("Rules");await Click(wns+"Rules/Close");
await Click(h+"Stage 1");await Click(h+"Challenge");await Click(b+"Back");await Click(ok);Check(d.AtHome&&book.Current.revision==0,"setup");
var old=UnityEngine.Random.state;UnityEngine.Random.InitState(26);await Click(h+"Challenge");UnityEngine.Random.state=old;
for(int i=0;i<3;i++){await Click(b+"Summon");await System.Threading.Tasks.Task.Delay(290);}
await Click(b+"Start");await Wait();Check(d.Started&&book.Run.gold==0&&book.Run.nextWave==1,"opening");
await Click(b+"Speed");d.SendMessage("OnApplicationPause",true);d.SendMessage("OnApplicationPause",false);await Wait();Check(book.Run.speed==2&&d.Paused,"speed/background");await Click(modal+"Resume");
for(int i=0;i<420&&d.Sim.Kills==0;i++)d.Sim.Step();
Check(d.Sim.Gold>0&&book.Run.gold==0,"partial wave");
await Click(b+"Pause");await Click(modal+"Save");await Click(ok);await Reload();
await Click(h+"Challenge");await Click(cancel);Check(d.AtHome&&book.Run.gold==0,"cancel replacement");
await Click(h+"Challenge");await Click(ok);await Click(b+"Back");await Click(ok);Check(book.Run.gold==0,"setup preserves");
await Click(h+"Load");await Click(wns+"Load/Continue");Check(d.Started&&d.Sim.Kills==0&&d.Sim.Gold==0&&d.Speed==2,"rollback");
await Boundary();await Boundary();
Check(d.Sim.AwaitingChoice&&book.Run.phase=="AwaitChoice","await");
var pending=UnityEngine.JsonUtility.ToJson(book.Run);int clock=d.Sim.TimeMs;
d.SendMessage("OnApplicationPause",true);d.SendMessage("OnApplicationPause",false);await System.Threading.Tasks.Task.Delay(200);
Check(clock==d.Sim.TimeMs,"frozen");await Click(b+"Blessings/Map");await Reload();
await Click(h+"Load");await Shot("Load");await Click(wns+"Load/Continue");
Check(UnityEngine.JsonUtility.ToJson(d.Sim.Capture(book.Run.runId,d.Speed))==pending,"no reroll");
await Shot("Choice");
int choice=1;for(int i=0;i<3;i++)if(d.Sim.Choices[i].id=="cash")choice=i+1;
var id=d.Sim.Choices[choice-1].id;int gold=d.Sim.Gold;
// Force a write failure by occupying the disposable inactive file path with a directory.
string target=System.IO.Path.Combine(root,book.Current.revision%2==0?"paw-A.json":"paw-B.json");
System.IO.File.Move(target,target+".bak");System.IO.Directory.CreateDirectory(target);
var stale=Obj(card+choice).GetComponent<UnityEngine.UI.Button>();await Click(card+choice);await Wait();
Check(Obj(ok)&&d.Sim.AwaitingChoice&&d.Sim.Gold==gold&&UnityEngine.JsonUtility.ToJson(book.Run)==pending,"rejected choice write");
System.IO.Directory.Move(target,target+".empty");await Click(ok);stale.onClick.Invoke();await Wait();
Check(!d.Sim.AwaitingChoice&&d.Sim.Picked.Count==1&&d.Sim.Picked[0].id==id&&book.Run.phase=="BeforeWave"&&d.Sim.Gold==gold+(id=="cash"?120:0),"choice retry");
await Click(b+"Pause");await Click(modal+"Save");await Click(ok);await Reload();await Click(h+"Load");await Click(wns+"Load/Continue");
Check(d.Sim.Picked.Count==1&&d.Sim.Gold==book.Run.gold&&d.Speed==2,"persist pick");
await Click(b+"Summon");await System.Threading.Tasks.Task.Delay(290);
for(int i=0;i<30&&d.Sim.BreakMs>0;i++){accumulator.SetValue(d,.35f);update.Invoke(d,null);await Wait();}
Check(book.Run.summonCount==4&&book.Run.nextWave==3,"intermission action");
for(int i=0;i<8&&!d.Finished;i++){
    await Boundary();
    if(d.Sim.AwaitingChoice){await Click(card+1);await Wait();}
    if(!d.Finished){if(d.Sim.Occupied<7&&d.Sim.Gold>=100)d.Summon();else if(d.Sim.UpgradeCost>0&&d.Sim.Gold>=d.Sim.UpgradeCost)d.Upgrade();await System.Threading.Tasks.Task.Delay(265);}
}
Check(d.Sim.Won&&book.Run==null&&book.Progress.Unlocked(cfg.stages[1])&&!book.Progress.Unlocked(cfg.stages[2]),"win");
long settled=book.Current.revision;await Shot("Win");await Click(modal+"Next");Check(d.StageName==cfg.stages[1].name&&d.Sim.Gold==300,"next");
await Click(b+"Back");await Click(ok);await Reload();Check(book.Run==null&&book.Current.revision==settled,"single commit");
await Shot("Unlock");await Click(h+"Challenge");Check(d.Sim.StageId=="pine","default stage");
await Click(b+"Summon");await Click(b+"Start");await Wait();await Click(b+"Pause");await Click(modal+"Abandon");await Click(cancel);Check(d.Paused&&book.Run!=null,"cancel abandon");
await Click(modal+"Abandon");await Click(ok);await Wait();Check(d.AtHome&&book.Run==null&&book.Progress.Record("meadow").cleared,"abandon");
await Click(h+"Challenge");await Click(b+"Summon");await Click(b+"Start");await Wait();
for(int j=0;j<10&&!d.Finished;j++){await Boundary();if(d.Sim.AwaitingChoice){await Click(card+1);await Wait();}}
Check(d.Sim.Lost&&book.Run==null&&!book.Progress.Unlocked(cfg.stages[2]),"loss");await Click(modal+"Restart");Check(!d.Started&&d.Sim.Occupied==0&&d.Sim.StageId=="pine","retry");
await Click(b+"Back");await Click(ok);
int lossBest=book.Progress.Record("pine").bestClearedWave;
// Replay actual waves 1-9 to provide deterministic boss checkpoints, then let the controller settle each boss.
for(int index=1;index<cfg.stages.Length;index++){
    var stage=cfg.stages[index];
    Check(book.Progress.Unlocked(stage),"prerequisite");
    var sim=new PawDefense.BattleSim(cfg,stage.id,73129,1789230161);
    for(int i=0;i<3;i++)sim.Summon(out _);
    for(int i=0;i<20000&&!sim.Lost;i++){
        if(sim.AwaitingChoice)sim.Choose(sim.Choices[0].id);
        if(sim.Occupied<7)sim.Summon(out _);else sim.Upgrade();
        if(sim.Wave==9&&sim.BreakMs>0)break;
        sim.Step();
    }
    Check(sim.Wave==9&&sim.BreakMs>0,"boss fixture "+stage.id);
    await book.Commit(book.Current.revision,sim.Capture(stage.id,2),new[]{"cat","fox","rabbit"});
    await Reload();await Click(h+"Load");await Click(wns+"Load/Continue");
    Check(d.Sim.StageId==stage.id&&d.Speed==2,"boss reload");
    await Boundary();
    Check(d.Sim.Won&&book.Run==null&&book.Progress.Record(stage.id).cleared,"boss settled "+stage.id);
    Check((Obj(modal+"Next")?.activeInHierarchy==true)==(index==1),"next visibility");
    await Click(modal+"Map");await Reload();
}
Check(System.Array.TrueForAll(book.Progress.stageRecords,r=>r.cleared&&r.bestClearedWave==10)&&book.Run==null,"all clear");
await Shot("AllClear");await Click(h+"Challenge");Check(d.Sim.StageId=="cedar","all clear default");await Click(b+"Back");await Click(ok);
return report+$" M4 UI OK checks={checks} settled={settled} lossBest={lossBest} pick={id} allClear=true";
