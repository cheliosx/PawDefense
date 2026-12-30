// eval-editor --stdin. Disposable A/B files; never open the player's directory.
var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(System.IO.File.ReadAllText("Assets/Game/Configs/first-stage.json"));
var folder = System.IO.Path.GetFullPath("Temp/M4Store-" + System.Guid.NewGuid().ToString("N"));
var store = new PawDefense.LocalStore(folder);
int checks = 0;
void Check(bool ok,string message) { if (!ok) throw new System.Exception(message); checks++; }
async System.Threading.Tasks.Task<PawDefense.SaveBook> Open()
{
    var book = new PawDefense.SaveBook(c, store);
    await book.Load();
    return book;
}
var empty = System.Array.Empty<string>();
var b = await Open();
Check(b.Run == null && b.Current.revision == 0 && b.Progress.Unlocked(c.stages[0]) && !b.Progress.Unlocked(c.stages[1]), "fresh");
var sim = new PawDefense.BattleSim(c, 73129, 1789230161);
for (int i=0; i<3; i++) sim.Summon(out _);
await b.Commit(0, sim.Capture("alpha", 2),new[]{"cat"});
var a = await store.Read(0);
Check(a != null && await store.Read(1) == null, "first slot");
for (int i=0; i<3000 && !sim.AwaitingChoice; i++) sim.Step();
Check(sim.AwaitingChoice,"wave two");
await b.Commit(1, sim.Capture("alpha",2),empty);
var second = await store.Read(1);
b = await Open();
Check(b.Current.revision == 2 && b.Run.nextWave == 3 && b.Run.phase == "AwaitChoice" && b.Progress.Record("meadow").bestClearedWave == 2,"highest");
var copy = PawDefense.BattleSim.Restore(c,b.Run);
for (int i=0;i<3;i++) Check(copy.Choices[i].id == sim.Choices[i].id,"pending");
var invalid = UnityEngine.JsonUtility.FromJson<PawDefense.SaveEnvelope>(second);
invalid.run.pendingSkillIds[2] = invalid.run.pendingSkillIds[1];
await store.Write(1,UnityEngine.JsonUtility.ToJson(invalid));
b = await Open();
Check(b.Warning != null && b.Current.revision == 1 && b.Run.nextWave == 1,"bad candidate fallback");
await store.Write(1,"{");
b = await Open();
Check(b.Warning != null && b.Current.revision == 1,"truncated fallback");
await store.Write(0,"{}");
bool blocked = false;
try { await Open(); } catch(System.IO.InvalidDataException) { blocked=true; }
Check(blocked && await store.Read(0) == "{}" && await store.Read(1) == "{", "corrupt preserved");
await store.Write(0,a);
invalid = UnityEngine.JsonUtility.FromJson<PawDefense.SaveEnvelope>(second);
invalid.schemaVersion = 999;
await store.Write(1,UnityEngine.JsonUtility.ToJson(invalid));
blocked=false;
try { await Open(); } catch(System.NotSupportedException) { blocked=true; }
Check(blocked && (await store.Read(1)).Contains("999"),"version preserved");
await store.Write(1,second);
b = await Open();
for (int i=0;i<16000 && !copy.Won && !copy.Lost;i++) {
    if (copy.AwaitingChoice) copy.Choose(copy.Choices[0].id);
    if (copy.Occupied<7) copy.Summon(out _); else copy.Upgrade();
    if (copy.Wave == 9 && copy.BreakMs>0) break;
    copy.Step();
}
Check(copy.Wave==9 && copy.BreakMs>0,"before boss");
await b.Commit(2,copy.Capture("alpha",2),empty);
for (int i=0;i<3000&&!copy.Won&&!copy.Lost;i++) copy.Step();
Check(copy.Won,"win");
var rev=b.Current.revision;
await b.Commit(rev,null,empty,true);
b=await Open();
Check(b.Run==null && b.Progress.Record("meadow").cleared && b.Progress.Unlocked(c.stages[1]) && !b.Progress.Unlocked(c.stages[2]),"win record");
for (int i=0;i<2;i++) {
    blocked=false;
    try { await b.Commit(rev+i,null,empty,true); } catch(System.InvalidOperationException) { blocked=true; }
    Check(blocked && (await Open()).Current.revision==rev+1,"double settle");
}
return $"M4 store OK checks={checks} revision={b.Current.revision} active={b.Run!=null}";
