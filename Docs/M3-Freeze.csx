// Editor-only stress case: real waves require no remaining enemies or projectiles before a choice.
var d=UnityEngine.Object.FindObjectOfType<PawDefense.BattleDirector>();
var state=UnityEngine.Random.state;UnityEngine.Random.InitState(26);d.Restart();UnityEngine.Random.state=state;
d.Summon();d.StartRound();var s=d.Sim;
for(int j=0;j<400&&!s.Attacks.Count.Equals(1);j++)s.Step();
var arrows=UnityEngine.GameObject.Find("Shots and impacts");UnityEngine.LineRenderer arrow=null;
for(int j=0;j<35&&!arrow;j++){
 await System.Threading.Tasks.Task.Delay(35);
 foreach(var l in arrows.GetComponentsInChildren<UnityEngine.LineRenderer>())if(l.name=="arrow projectile"&&l.enabled){arrow=l;break;}
}
if(!arrow||s.Mobs.Count==0||s.Attacks.Count==0)throw new System.Exception("no live arrow");
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var hud=d.GetType().GetField("hud",flags).GetValue(d);
s.GetType().GetMethod("OfferChoices",flags).Invoke(s,null);
hud.GetType().GetMethod("Refresh").Invoke(hud,new object[]{true});
var mob=s.Mobs[0];var monster=UnityEngine.GameObject.Find("Forest visitors").GetComponentInChildren<UnityEngine.MeshRenderer>().transform;
int ms=s.TimeMs,hp=mob.Hp,shots=s.Attacks.Count;float z=mob.Z;var p=arrow.transform.position;var trail=arrow.GetPosition(5);var loc=monster.position;
await System.Threading.Tasks.Task.Delay(900);for(int i=0;i<50;i++)s.Step();
if(!s.AwaitingChoice||s.TimeMs!=ms||mob.Z!=z||mob.Hp!=hp||monster.position!=loc||!arrow.gameObject.activeInHierarchy||arrow.transform.position!=p||arrow.GetPosition(5)!=trail||s.Attacks.Count!=shots)throw new System.Exception("not frozen");
string report=$"freeze={ms}ms live={s.Mobs.Count} projectiles={shots} arrow={p} mobZ={z}";
UnityEngine.GameObject.Find("Battle HUD/Safe area/Blessings/Choose/Card 1").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();await System.Threading.Tasks.Task.Delay(150);
if(s.TimeMs<=ms||s.AwaitingChoice||d.Speed!=1||(arrow.gameObject.activeInHierarchy&&arrow.transform.position==p))throw new System.Exception("resume");
// Separate normal one-cat negative control. No artificial offers in this game.
UnityEngine.Random.InitState(26);d.Restart();UnityEngine.Random.state=state;d.Summon();d.StartRound();s=d.Sim;
for(int i=0;i<6000&&s.WallHp>55&&!s.Lost;i++){
 if(s.AwaitingChoice){string id=s.Choices[0].id;foreach(var c in s.Choices)if(c.id=="merge_bonus"||c.id=="cash")id=c.id;s.Choose(id);}
 s.Step();
}
for(int j=0;j<80&&!s.Lost;j++)await System.Threading.Tasks.Task.Delay(100);
await System.Threading.Tasks.Task.Delay(200);
if(!s.Lost||!UnityEngine.GameObject.Find("Battle HUD/Safe area/Modal shade/Result/Restart"))throw new System.Exception("loss result");
report+=$" negative control: lost W{s.Wave} merges={s.MergeCount} picked={s.Picked[0].name} ms={s.TimeMs}";
UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/M3-Loss.png"));await System.Threading.Tasks.Task.Delay(230);d.Restart();return report;