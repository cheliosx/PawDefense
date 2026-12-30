// eval-runtime --stdin; use matching GameView size and Simulator for notch=true.
bool notch=false;
var d=UnityEngine.Object.FindObjectOfType<PawDefense.BattleDirector>();
foreach(var w in Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>()) if(w.GetType().Name==(notch?"SimulatorWindow":"GameView")){w.Focus();w.Repaint();break;}
await System.Threading.Tasks.Task.Delay(800);
var root=System.IO.Path.GetFullPath("Temp/W1aPlay-"+System.Guid.NewGuid().ToString("N"));
var cfg=JsonUtility.FromJson<PawDefense.Content>(d.stageData.text);
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var type=d.GetType(); var ui=type.GetField("hud",flags).GetValue(d);
object Hud(string field)=>ui.GetType().GetField(field,flags).GetValue(ui);
var es=UnityEngine.EventSystems.EventSystem.current;
var store=new PawDefense.LocalStore(root);
PawDefense.SaveBook book=null;
int checks=0;
string report=$"{Screen.width}x{Screen.height} safe={Screen.safeArea}";
GameObject Obj(string path){var go=GameObject.Find("Battle HUD/"+path);return go&&go.activeInHierarchy?go:null;}
void Check(bool ok,string label){
    if(!ok || Screen.width!=(notch?1170:720) || Screen.height!=(notch?2532:1280) || d.battleCamera.pixelHeight!=Screen.height || GameObject.Find("Battle HUD").GetComponent<Canvas>().pixelRect.width!=Screen.width)
        throw new System.Exception(report+" FAIL "+label+" #"+checks+" page="+Hud("page")+" wave="+d.Sim.Wave+" ms="+d.Sim.TimeMs);
    checks++;
}
const string s="Story/", b="Safe area/", h="Home/", result="Safe area/Modal shade/Result/", ok="Windows/Confirm/OK", post="Story/Routes/Postcard/";
async System.Threading.Tasks.Task Wait(){for(int i=0;i<200&&d.Saving;i++)await System.Threading.Tasks.Task.Delay(20); Check(!d.Saving,"save");}
async System.Threading.Tasks.Task Reload(){
    await Wait();book=new PawDefense.SaveBook(cfg,store);await book.Load();
    type.GetProperty("Book",flags).SetValue(d,book);type.GetMethod("OpenJourney",flags).Invoke(d,null);
    await System.Threading.Tasks.Task.Delay(120);
}
void Safe(string path){
    Canvas.ForceUpdateCanvases();
    foreach(var btn in Obj(path).GetComponentsInChildren<UnityEngine.UI.Button>()){
        if(btn.name=="Illustration"||btn.name=="Battlefield")continue;
        var pts=new Vector3[4];((RectTransform)btn.transform).GetWorldCorners(pts);
        Check(System.Array.TrueForAll(pts,p=>Screen.safeArea.Contains((Vector2)p)),"unsafe "+btn.name);
    }
}
UnityEngine.EventSystems.PointerEventData Point(string path){
    Canvas.ForceUpdateCanvases();var go=Obj(path);Check(go,path);
    var e=new UnityEngine.EventSystems.PointerEventData(es){pointerId=11,position=go.transform.position};
    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(e,hits);
    Check(hits.Count>0&&hits[0].gameObject==go,"raycast "+path+" got "+(hits.Count>0?hits[0].gameObject.name:"none"));
    e.pointerCurrentRaycast=hits[0];return e;
}
async System.Threading.Tasks.Task Click(string path){
    await System.Threading.Tasks.Task.Delay(90);var e=Point(path);
    UnityEngine.EventSystems.ExecuteEvents.Execute(Obj(path),e,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);await Wait();
}
async System.Threading.Tasks.Task Shot(string name){
    await System.Threading.Tasks.Task.Delay(105);
    ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/W1a-"+(notch?"Notch-":"")+name+".png"));
    await System.Threading.Tasks.Task.Delay(170);
}
async System.Threading.Tasks.Task Drag(string dest){
    string start=b+"Slot 3";var e=Point(start);var go=Obj(start);
    UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
    var to=Point(b+dest);e.position=to.position;e.pointerCurrentRaycast=to.pointerCurrentRaycast;
    UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.dragHandler);
    Check(Obj(b+"Drag preview"),"ghost");if(dest=="Slot 4")await Shot("Merge");
    UnityEngine.EventSystems.ExecuteEvents.Execute(go,e,UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
    Check(!Obj(b+"Drag preview")&&d.SaleSlot<0,"release");
}
void Beat(string expected){Check(Obj("Story")&&Hud("page").ToString()==expected&&book.Progress.story.ToString()==expected,"beat "+expected);}
var words=(UnityEngine.UI.Text)Hud("words");
async System.Threading.Tasks.Task Full(){
    if(words.text!=(string)Hud("text"))await Click(s+"Letter");
    Canvas.ForceUpdateCanvases();Check(words.text==(string)Hud("text")&&words.preferredHeight<=words.rectTransform.rect.height+1,"line "+words.text+" height "+words.preferredHeight);
    Check(((UnityEngine.UI.RawImage)Hud("scene")).texture,"art");
}
async System.Threading.Tasks.Task Line(){await Full();await Click(s+"Illustration");}
async System.Threading.Tasks.Task Summon(){await Click(b+"Summon");await System.Threading.Tasks.Task.Delay(260);}
var update=type.GetMethod("Update",flags);var acc=type.GetField("accumulator",flags);
void RunUntil(System.Func<bool> stop,string label){
    for(int i=0;i<900&&!stop()&&!d.Finished&&!d.Saving;i++){
        acc.SetValue(d,.073f);update.Invoke(d,null);
    }
    Check(stop(),label);
}
async System.Threading.Tasks.Task End(){RunUntil(()=>d.Finished||d.Saving||d.Sim.BreakMs>0,"wave end");await Wait();}
async System.Threading.Tasks.Task Resume(int wave){
    string id=book.Run.runId;int kills=book.Run.kills;
    await Reload();Check(d.AtHome&&book.Run.runId==id&&book.Run.nextWave==wave,"reload");
    await Click(h+"Challenge");Check(Obj(ok)&&book.Run.runId==id,"cannot replace tutorial");await Click("Windows/Confirm/Cancel");
    await Click(h+"Load");if(wave==1)await Shot("Load-"+book.Run.stageId);await Click("Windows/Load/Continue");
    Check(d.Started&&d.Sim.Kills==kills&&d.Sim.StageId==book.Run.stageId,"restore");
    if(d.Sim.StageId=="gate")Check(d.defenders[2].position.z<.2f&&d.defenders[4].position.z<.2f,"no repeated entrance");
}
async System.Threading.Tasks.Task Deploy(bool first){
    Check(!d.Started&&!Obj(b+"Start")&&!Obj(b+"Upgrade")&&d.Sim.StageId==(first?"granary":"gate"),"deploy");
    await Summon();Check(!Obj(b+"Start")&&d.Sim.PetAt(first?2:3).id=="cat","cat");
    await Summon();Check(!Obj(b+"Start"),"two not ready");
    if(first){await Drag("Slot 2");Check(d.Sim.StarAt(2)==1&&d.Sim.Occupied==2,"reject move");await Drag("Slot 4");Check(d.Sim.StarAt(3)==2&&d.Sim.Occupied==1,"merge");}
    else {
        Check(d.Sim.PetAt(2).id=="dog"&&d.defenders[2].position.z>0,"dog incoming");
        await Summon();Check(d.Sim.PetAt(4).id=="fox"&&d.defenders[4].position.z>0,"fox incoming");
        await Shot("Join");await System.Threading.Tasks.Task.Delay(1050);
        Check(d.defenders[4].position.z<.1f&&d.defenders[2].position.z<.1f&&GameObject.Find("Forest visitors/plank"),"same door");
    }
    Check(Obj(b+"Start")&&!Obj(b+"Summon")&&d.Sim.ReadyToStart,"ready");Safe("Safe area");
    await Click(b+"Start");Check(d.Started&&book.Run.nextWave==1&&book.Progress.heroIds.Length==1,"opening");
}
// Swap only the in-memory simulation for an intentionally unwinnable copy.
async System.Threading.Tasks.Task Lose(){
    var hard=JsonUtility.FromJson<PawDefense.Content>(d.stageData.text);
    foreach(var mob in hard.enemies){mob.hp+=100000;mob.wallDamage+=100000;}
    type.GetMethod("Enter",flags).Invoke(d,new object[]{PawDefense.BattleSim.Restore(hard,book.Run),book.Run.runId,1,true});
    await End();Check(d.Sim.Lost&&book.Run==null&&book.Progress.heroIds.Length==1,"loss");await Shot("Loss-"+d.Sim.StageId);
    await Click(result+"Restart");Check(!d.Started&&d.Sim.Occupied==0,"restart");
}
await Reload();Beat("Map");Safe("Story");Check(book.Current.revision==0&&string.Join(",",book.Progress.heroIds)=="aju"&&(!notch||Screen.safeArea.height<Screen.height),"empty");
int count=words.text.Length;float scale=Obj(s+"Illustration").transform.localScale.x;await System.Threading.Tasks.Task.Delay(230);
Check(words.text.Length>count&&Obj(s+"Illustration").transform.localScale.x>scale,"type and drift");await Full();Beat("Map");await Shot("Map");
await Click(s+"Menu");await Click(h+"Pets");Check(!Obj("Windows/Pets/Pet 3"),"catalog");await Click("Windows/Pets/Close");await Click(h+"Rules");await Click("Windows/Rules/Close");await Click(h+"Journey");Beat("Map");
await Line();Beat("Village");await Line();Beat("Granny");await Full();await Shot("PostOffice");await Click(s+"Skip");
await Deploy(true);await Lose();await Deploy(true);
RunUntil(()=>d.Sim.Kills>=2,"fox");await Shot("Fox");await Click(b+"Pause");int time=d.Sim.TimeMs;await System.Threading.Tasks.Task.Delay(175);Check(time==d.Sim.TimeMs&&!d.pop.isPlaying,"pause");
await Click(result+"Save");await Click(ok);await Resume(1);Check(d.Sim.Kills==0,"rollback");await End();Check(book.Run.nextWave==2,"granary second");
RunUntil(()=>d.Sim.Wave==2&&d.Sim.Kills>=17,"raiders");Check(GameObject.Find("Forest visitors/plank")&&GameObject.Find("Forest visitors/hay"),"plank hay");await Shot("Raider");
await End();Check(d.Sim.Won&&book.Progress.heroIds.Length==1&&book.Run==null&&!Obj(result+"Restart"),"first win");await Click(result+"Next");Beat("Haystack");
await Line();Beat("Biscuit");await Reload();Beat("Biscuit");await Full();await Shot("Biscuit");long rev=book.Current.revision;
await Click(s+"Letter/Rewind");await Line();Beat("Biscuit");Check(book.Current.revision==rev,"rewind");
await Click(s+"Skip");Beat("Promise");await Full();Check(words.text.Contains("天一亮"),"promise");await Shot("Promise");await Line();Beat("Ring");Check(d.pop.isPlaying&&Hud("bell")!=null,"bell");
await Line();Beat("Alien");await Full();await Shot("Alien");await Click(s+"Skip");
await Deploy(false);await Lose();await Deploy(false);await Click(b+"Pause");await Click(result+"Abandon");await Click(ok);
Check(d.AtHome&&book.Run==null&&book.Progress.heroIds.Length==1,"abandon");await Click(h+"Journey");await Deploy(false);
System.IO.File.WriteAllText("Temp/W1a-opening.json",JsonUtility.ToJson(book.Current,true));await Resume(1);
RunUntil(()=>GameObject.Find("whistle projectile")!=null,"whistle");Check(d.pop.isPlaying&&!d.pop.loop,"signal");await Shot("Bean");await End();await Resume(2);
RunUntil(()=>d.Sim.Mobs.Exists(m=>m.Dashing),"dash");await Shot("Dart");await End();await Resume(3);
RunUntil(()=>d.Sim.Mobs.Exists(m=>m.Shelled),"shell");await Shot("Lid");
rev=book.Current.revision;string file=System.IO.Path.Combine(root,rev%2==0?"paw-A.json":"paw-B.json");
System.IO.File.Move(file,file+".bak");System.IO.Directory.CreateDirectory(file);
try{
    await End();Check(d.Sim.Won&&Obj(ok)&&!Obj(result+"Next")&&book.Current.revision==rev&&book.Progress.heroIds.Length==1&&book.Run!=null,"write rejection");await Shot("Retry");
}finally{System.IO.Directory.Move(file,file+".empty");System.IO.File.Move(file+".bak",file);}
await Click(ok);Check(book.Current.revision==rev+1&&book.Run==null&&string.Join(",",book.Progress.heroIds)=="aju,huomiao,shaozi","atomic join");await Shot("Win");
await Click(result+"Next");await Reload();Beat("Hay");Check(book.Progress.heroIds.Length==3&&book.Progress.seenPetIds.Length==0&&book.Progress.Record("meadow").bestClearedWave==0,"persist");
await Line();await Line();Beat("Joined");await Full();await Shot("Joined");await Line();await Line();await Line();await Line();Beat("Goodbye");await Full();await Shot("Farewell");await Line();Beat("Postcard");await Line();Beat("Atlas");
Check(Obj(s+"Village").transform.localScale.x>.4f&&!Obj(s+"Routes"),"pull back");await System.Threading.Tasks.Task.Delay(2300);
Check(Obj(s+"Village").transform.localScale.x<.12f&&Obj(s+"Routes/02  麦穗镇")&&Obj(s+"Routes/03  松针驿")&&Obj(s+"Routes").GetComponentsInChildren<UnityEngine.UI.Button>().Length==2,"preview only");Safe("Story");await Shot("Atlas");
rev=book.Current.revision;await Click(post+"Replay");
for(int i=0;i<36&&Hud("page").ToString()!="Atlas";i++)await Line();
Beat("Atlas");Check(rev==book.Current.revision&&book.Run==null&&book.Progress.heroIds.Length==3,"read only");
await Click(s+"Menu");await Click(h+"Challenge");await Summon();await Click(b+"Start");await Click(b+"Pause");await Click(result+"Save");await Click(ok);await Click(h+"Journey");
Check(Obj(ok)&&book.Run.stageId=="meadow"&&book.Progress.story==PawDefense.StoryBeat.Atlas,"protect classic");await Click(ok);Check(d.Started&&d.Sim.Mode==PawDefense.BattleMode.Classic,"classic resume");await Click(b+"Pause");
return report+" W1a OK checks="+checks+" Atlas revision="+rev;
