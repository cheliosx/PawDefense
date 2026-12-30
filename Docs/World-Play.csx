// eval-runtime --stdin. Match GameView resolution; enable notch for the 1170x2532 simulator.
bool notch=false;
foreach(var w in Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>()) if(w.GetType().Name==(notch?"SimulatorWindow":"GameView")){w.Focus();w.Repaint();break;}
await System.Threading.Tasks.Task.Delay(800);
var d=UnityEngine.Object.FindObjectOfType<PawDefense.BattleDirector>();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var type=d.GetType();var ui=type.GetField("hud",flags).GetValue(d);
object Hud(string key)=>ui.GetType().GetField(key,flags).GetValue(ui);
string Text(string key)=>((UnityEngine.UI.Text)Hud(key)).text;
var books=(PawDefense.SaveBook[])type.GetField("books",flags).GetValue(d);
var cfg=JsonUtility.FromJson<PawDefense.Content>(d.stageData.text);
var cam=d.battleCamera;var es=UnityEngine.EventSystems.EventSystem.current;
var root=System.IO.Path.GetFullPath("Temp/WorldPlay-"+System.Guid.NewGuid().ToString("N"));
var dir=System.IO.Directory.CreateDirectory(System.IO.Path.GetFullPath("Temp/World-"+Screen.width));
var report=$"{Screen.width}x{Screen.height} safe={Screen.safeArea}";
int checks=0;
GameObject Obj(string path){var go=GameObject.Find("Battle HUD/"+path);return go&&go.activeInHierarchy?go:null;}
void Check(bool ok,string label){
    if(!ok||Screen.width!=(notch?1170:720)||Screen.height!=(notch?2532:1280)||cam.pixelHeight!=Screen.height||cam.pixelWidth!=Screen.width||GameObject.Find("Battle HUD").GetComponent<Canvas>().pixelRect.size!=new Vector2(Screen.width,Screen.height))
        throw new System.Exception(report+" FAIL "+label+" #"+checks+" page="+Hud("page")+" wave="+d.Sim.Wave+" ms="+d.Sim.TimeMs+" camera="+cam.pixelRect);
    checks++;
}
const string home="Home/Welcome/",slot="Home/Saves/Slot ",map="World/",surface="World/Surface",town="Town/Details/",act="Town/Details/Action",story="Story/",b="Safe area/",modal="Safe area/Modal shade/Result/",ok="Windows/Confirm/OK";
async System.Threading.Tasks.Task Wait(){for(int i=0;i<240&&d.Saving;i++)await System.Threading.Tasks.Task.Delay(18);Check(!d.Saving,"save");}
async System.Threading.Tasks.Task Load(int index){
    var book=new PawDefense.SaveBook(cfg,new PawDefense.LocalStore(root+"/slot-"+(index+1)));await book.Load();books[index]=book;
}
void Title(){ui.GetType().GetMethod("ShowHome").Invoke(ui,new object[]{books});}
async System.Threading.Tasks.Task Shot(string key){
    await System.Threading.Tasks.Task.Delay(120);Canvas.ForceUpdateCanvases();
    foreach(var btn in GameObject.Find("Battle HUD").GetComponentsInChildren<UnityEngine.UI.Button>()){
        if(btn.name=="Illustration"||btn.name=="Battlefield")continue;
        var corners=new Vector3[4];((RectTransform)btn.transform).GetWorldCorners(corners);
        Check(System.Array.TrueForAll(corners,p=>Screen.safeArea.Contains((Vector2)p)),key+" unsafe "+btn.name);
    }
    string path=dir.FullName+"/"+key+".png";ScreenCapture.CaptureScreenshot(path);await System.Threading.Tasks.Task.Delay(250);
    Check(System.IO.File.Exists(path),key+" screenshot");
}
UnityEngine.EventSystems.PointerEventData Ray(string path,Vector2? at=null,int id=11){
    Canvas.ForceUpdateCanvases();var go=Obj(path);Check(go,path);
    var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=id,position=at??(Vector2)go.transform.position};
    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(e,hits);
    Check(hits.Count>0&&hits[0].gameObject==go,"ray "+path+" at "+e.position+" got "+(hits.Count>0?hits[0].gameObject.name:"none"));
    e.pointerCurrentRaycast=hits[0];return e;
}
async System.Threading.Tasks.Task Click(string path){
    await System.Threading.Tasks.Task.Delay(68);await Wait();var e=Ray(path);UnityEngine.EventSystems.ExecuteEvents.Execute(Obj(path),e,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);await Wait();await System.Threading.Tasks.Task.Delay(68);
}
void Touch(string path,UnityEngine.EventSystems.PointerEventData e,string action){
    var go=Obj(path);
    if(action=="down")UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
    else if(action=="drag")UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.dragHandler);
    else UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
}
int City()=>(int)type.GetProperty("City",flags).GetValue(d);
void Visit(int id){
    var pin=Obj(map+"City "+id);Check(pin,"missing pin "+id);var e=Ray(surface,pin.transform.position);
    Touch(surface,e,"down");Touch(surface,e,"up");Check(City()==id&&Obj(town+"Leave")&&cam.orthographic,"town "+id+" got "+City());
}
async System.Threading.Tasks.Task Pick(int id){await Click(home+"Saves");await Click(slot+id);Check(Obj(surface)&&type.GetProperty("Book",flags).GetValue(d)==books[id-1],"slot "+id);}
await Wait();Check(Obj(home+"Play")&&Obj("Home").GetComponentsInChildren<UnityEngine.UI.Button>().Length==2&&(!notch||Screen.safeArea.height<Screen.height),"fresh title");
for(int k=0;k<3;k++)await Load(k);
Title();await Shot("Title");await Click(home+"Play");Check(books[0].Current.revision==1&&Obj(surface)&&cam.orthographic,"new world");
var world=GameObject.Find("Thirty lanterns");Check(world,"3D");var meshes=world.GetComponentsInChildren<MeshFilter>();int vertices=0;
foreach(var m in meshes)vertices+=m.sharedMesh.vertexCount;
Check(vertices>10000,"geometry");report+=$" meshes={meshes.Length} vertices={vertices}";
await Shot("Map");
for(int id=1;id<=30;id++){
    Visit(id);Check(Text("townTitle").Contains(PawDefense.WorldData.Get(id).name),"title "+id);
    if(id!=1)Check(!Obj(act).GetComponent<UnityEngine.UI.Button>().interactable&&Text("dispatch").Contains("10")&&Text("resources").Contains(PawDefense.WorldData.Get(id).product),"locked "+id);
    if(id==30)await Shot("Tower");await Click(town+"Leave");
}
Vector2 center=d.Frame.center;float unit=d.Frame.width/720f,full=cam.orthographicSize;
var left=Ray(surface,center-Vector2.right*40*unit);var right=Ray(surface,center+Vector2.right*40*unit,12);
Touch(surface,left,"down");Touch(surface,right,"down");
var extra=Ray(surface,center,13);Touch(surface,extra,"down");Touch(surface,extra,"up");
Vector3 cameraStart=cam.transform.position;
left.position-=Vector2.right*80*unit;right.position+=Vector2.right*80*unit;
Touch(surface,left,"drag");Touch(surface,right,"drag");
float AnchorDrift()=>Vector2.Distance(center,(Vector2)cam.WorldToScreenPoint(world.transform.position));
Check(Mathf.Abs(cam.orthographicSize*3-full)<.01f&&AnchorDrift()<.1f,"pinch anchor px="+AnchorDrift());
right.position-=Vector2.right*36*unit;left.position+=Vector2.right*36*unit;
Touch(surface,right,"drag");Touch(surface,left,"drag");
Check(Mathf.Abs(cam.orthographicSize*2.1f-full)<.01f&&AnchorDrift()<.1f,"pinch inward");
Touch(surface,left,"up");right.position+=new Vector2(94,157)*unit;Touch(surface,right,"drag");Touch(surface,right,"up");
Check(City()==0&&cam.transform.position.x<cameraStart.x-1&&cam.transform.position.z<cameraStart.z-1,"pan");
var wheel=Ray(surface,center);wheel.scrollDelta=Vector2.up*22;UnityEngine.EventSystems.ExecuteEvents.Execute(Obj(surface),wheel,UnityEngine.EventSystems.ExecuteEvents.scrollHandler);
Check(cam.orthographicSize<full/5,"zoom in");
var drag=Ray(surface,center);Touch(surface,drag,"down");drag.position+=new Vector2(2400,4600)*unit;Touch(surface,drag,"drag");Touch(surface,drag,"up");
Check(City()==0&&cam.transform.position.x>182,"southwest limit");
var point=(Vector3)Hud("landscape").GetType().GetMethod("Point").Invoke(Hud("landscape"),new object[]{2});
drag=Ray(surface,center);Touch(surface,drag,"down");drag.position+=center-(Vector2)cam.WorldToScreenPoint(point);Touch(surface,drag,"drag");Touch(surface,drag,"up");
Check(Obj(map+"City 2"),"focus");await Shot("Zoom");
var saved=cam.transform.position;Visit(2);await Click(town+"Leave");Check(cam.transform.position==saved,"return camera");
await Click(map+"Fit");Check(cam.orthographicSize==full&&cam.transform.position==cameraStart,"fit");
Visit(1);await Shot("Village");await Click(act);Check(Obj(story+"Letter"),"story");await Shot("Story");
if(Text("words")!=(string)Hud("text"))await Click(story+"Letter");await Click(story+"Illustration");
Check(books[0].Progress.story==PawDefense.StoryBeat.Village,"advance");await Click(story+"Menu");await Click(map+"Home");
await Pick(2);await Click(map+"Home");await Pick(3);await Click(map+"Home");
Check(books[1].Current.revision==1&&books[2].Current.revision==1&&books[0].Current.revision==2,"separate saves");
await Click(home+"Play");Check(type.GetProperty("Book",flags).GetValue(d)==books[2],"latest");await Click(map+"Home");await Load(0);Title();await Pick(1);await Click(map+"Objective");await Click(act);Check(Hud("page").ToString()=="Village","story restored");
await Click(story+"Skip");Check(!cam.orthographic&&!world.activeSelf&&d.Sim.StageId=="granary","tutorial camera");
PawDefense.WorldState W()=>books[0].Progress.world;
async System.Threading.Tasks.Task Summon(){await Click(b+"Summon");await System.Threading.Tasks.Task.Delay(160);}
void Drop(int from,int to){
    var path=b+"Slot "+from;var e=Ray(path);Touch(path,e,"down");
    var end=to==0?Ray(b+"Battlefield",center+new Vector2(-267,230)*unit):Ray(b+"Slot "+to);
    e.position=end.position;e.pointerCurrentRaycast=end.pointerCurrentRaycast;Touch(path,e,"drag");Check(Obj(b+"Drag preview"),"preview");Touch(path,e,"up");Check(!Obj(b+"Drag preview"),"release");
}
var update=type.GetMethod("Update",flags);var acc=type.GetField("accumulator",flags);
async System.Threading.Tasks.Task Wave(){
    int wave=books[0].Run.nextWave;
    for(int i=0;i<1200&&!d.Finished&&!d.Sim.AwaitingChoice;i++){
        if(d.Saving)await Wait();
        if(d.Sim.Wave==wave&&d.Sim.BreakMs>0)break;
        acc.SetValue(d,.19f);update.Invoke(d,null);
    }
    await Wait();Check(d.Finished||books[0].Run.nextWave==wave+1,"wave "+wave);
}
async System.Threading.Tasks.Task Resume(){
    string snapshot=JsonUtility.ToJson(books[0].Run);await Click(map+"Home");await Load(0);Title();await Pick(1);
    Check(snapshot==JsonUtility.ToJson(books[0].Run),"reloaded checkpoint");await Click(map+"Objective");Check(!cam.orthographic&&d.Started,"resume");
}
await Summon();await Summon();Drop(3,4);Check(d.Sim.StarAt(3)==2,"merge");await Click(b+"Start");
await Click(b+"Pause");await Click(modal+"Save");await Click(ok);await Resume();await Wave();await Wave();
Check(d.Sim.Won&&books[0].Progress.heroIds.Length==1,"granary");await Click(modal+"Next");await Click(story+"Skip");Check(Hud("page").ToString()=="Promise","promise");
await Click(story+"Skip");await Click(story+"Skip");Check(d.Sim.StageId=="gate","gate");
await Summon();await Summon();await Summon();await Click(b+"Start");await Wave();await Wave();await Wave();
Check(d.Sim.Won&&books[0].Progress.heroIds.Length==3,"allies");await Click(modal+"Next");await Click(story+"Skip");
Check(Hud("page").ToString()=="Atlas"&&W().gold==400,"atlas");await System.Threading.Tasks.Task.Delay(2200);await Shot("Atlas");
long before=books[0].Current.revision;await Click(story+"Routes/Postcard/Replay");await Click(story+"Skip");Check(books[0].Current.revision==before,"replay");await Click(story+"Menu");
await Shot("Frontier");Visit(4);Check(!Obj(act).GetComponent<UnityEngine.UI.Button>().interactable,"locked road");await Click(town+"Leave");Visit(2);await Shot("Enemy");
async System.Threading.Tasks.Task StartBattle(bool defense){
    await Click(act);Check(d.Sim.StageId==PawDefense.WorldData.StageId(2,defense)&&!cam.orthographic,"strategy");
    await Summon();await Summon();await Summon();
    if(!defense){
        int first=0;for(int i=0;i<7;i++)if(d.Sim.StarAt(i)>0){first=i+1;break;}
        string path=b+"Slot "+first;var e=Ray(path);Touch(path,e,"down");Touch(path,e,"up");Check((int)Hud("selected")==first-1,"range");
        Touch(path,e,"down");Touch(path,e,"up");Check((int)Hud("selected")==-1,"hide range");
        Drop(first,0);Check(d.SaleSlot==first-1,"sale");await Click(b+"Sale/Confirm/Cancel");Check(d.Sim.Occupied==3&&d.Sim.Gold==0,"cancel sale");
    }
    await Click(b+"Start");Check(books[0].Run.nextWave==1,"strategy start");
}
async System.Threading.Tasks.Task Win(bool reload){
    for(int j=1;j<=10&&!d.Finished;j++){
        await Wave();if(d.Finished)break;
        if(d.Sim.AwaitingChoice){
            if(j==2&&reload){
                int ms=d.Sim.TimeMs;await Shot("Choice");Check(ms==d.Sim.TimeMs,"frozen");
                await Click(b+"Blessings/Map");await Resume();Check(d.Sim.AwaitingChoice,"choice restored");
            }
            int pick=1;for(int q=0;q<3;q++)if(d.Sim.Choices[q].id=="team_power"||d.Sim.Choices[q].id=="cat_volley")pick=q+1;
            await Click(b+"Blessings/Choose/Card "+pick);Check(!d.Sim.AwaitingChoice,"choice");
        }
        if(d.Sim.Occupied<7&&d.Sim.Gold>=100)await Summon();
        else if(d.Sim.UpgradeCost>0&&d.Sim.Gold>=d.Sim.UpgradeCost)await Click(b+"Upgrade");
    }
    Check(d.Sim.Won&&books[0].Run==null&&W().Owns(2)&&d.Sim.Picked.Count==4,"strategy win");
}
await StartBattle(false);await Shot("Attack");await Win(true);Check(W().gold==568&&W().food==12,"first gold");await Shot("Victory");await Click(modal+"Next");await Shot("Recruit");
for(int i=0;i<5;i++)await Click(town+"Recruit 0");await Click(town+"Recruit 0");Check(Obj(ok)&&W().recruits.Length==5&&W().gold==68,"insufficient");await Click(ok);
await Click(town+"Leave");Check(GameObject.Find("Thirty lanterns")==world&&W().CanAttack(4),"map reuse");
var pause=type.GetMethod("OnApplicationPause",flags);pause.Invoke(d,new object[]{true});await Wait();var frozen=W().remainingMs;await System.Threading.Tasks.Task.Delay(300);Check(frozen==W().remainingMs,"background");pause.Invoke(d,new object[]{false});
var pending=type.GetField("pendingMs",flags);float previousMs=(float)pending.GetValue(d);update.Invoke(d,null);Check((float)pending.GetValue(d)==previousMs,"ignore suspended delta");
async System.Threading.Tasks.Task Boundary(){
    await Wait();type.GetField("pendingMs",flags).SetValue(d,(float)W().remainingMs);update.Invoke(d,null);await Wait();await System.Threading.Tasks.Task.Delay(110);
}
await Boundary();Check(W().alert==2&&Text("objective").Contains("麦穗镇"),"alert");
Check(Obj(map+"City 2").transform.GetSiblingIndex()<Obj(map+"Home").transform.GetSiblingIndex()&&Obj(map+"City 2").GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("遇袭"),"warning below navigation");await Shot("Alert");
var startText=Text("objective");await System.Threading.Tasks.Task.Delay(1150);Check(startText!=Text("objective"),"clock");
await Click(map+"Home");var remaining=W().remainingMs;await Click(home+"Saves");await Shot("Slots");await Click(slot+2);await Click(map+"Home");await Load(0);Title();Check(W().remainingMs==remaining,"inactive slot");await Pick(1);
await Click(map+"Objective");Check(Text("action")=="立即应战"&&Text("dispatch").Contains("来袭"),"rescue");await Shot("Rescue");await StartBattle(true);await Shot("Defense");
await Click(b+"Pause");await Click(modal+"Save");await Click(ok);remaining=W().remainingMs;await Resume();Check(W().remainingMs==remaining&&W().alert==2,"defense frozen");await Win(false);Check(W().gold==174&&W().alert==0,"defense reward");await Click(modal+"Map");
Visit(1);await Boundary();Check(Text("action")=="前往救援","alert in town");await Click(town+"Recruit 0");Check(W().gold==74,"recruit during alert");await Click(act);Check(City()==2,"redirect");await Click(town+"Leave");
await Boundary();Check(Obj(ok)&&!W().Owns(2)&&W().CanAttack(2),"timeout");await Shot("Timeout");await Click(ok);Visit(2);Check(!Obj(town+"Recruit 0")&&Text("action")=="夺回城镇","lost");await Shot("Lost");
await StartBattle(false);await Win(false);Check(W().gold==134,"reclaim");await Shot("Reclaim");await Click(modal+"Map");await Boundary();Visit(2);await StartBattle(true);await Click(b+"Pause");await Click(modal+"Abandon");await Click(ok);Check(W().Count==1&&!W().Owns(2)&&Obj(surface),"withdraw");
await Click(map+"Home");await Load(0);var savedThird=books[2];books[2]=null;Title();await Click(home+"Saves");Check(!Obj(slot+3).GetComponent<UnityEngine.UI.Button>().interactable&&Obj(slot+1).GetComponent<UnityEngine.UI.Button>().interactable,"unreadable slot");books[2]=savedThird;Title();
Check(W().Count==1&&W().gold==134&&books[1].Current.revision==1&&books[2].Current.revision==1,"durable isolation");
return report+" World UI OK checks="+checks+" rev="+books[0].Current.revision;
