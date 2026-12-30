// eval-editor --stdin. Only this invocation's disposable A/B slots are used.
var source = System.IO.File.ReadAllText("Assets/Game/Configs/first-stage.json");
var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(source);
var folder = System.IO.Path.GetFullPath("Temp/W0Store-" + System.Guid.NewGuid().ToString("N"));
var store = new PawDefense.LocalStore(folder);
var empty = System.Array.Empty<string>();
int checks = 0, classicBest = 0;
void Check(bool ok, string label) { if (!ok) throw new System.Exception($"W0 store: {label} after {checks}"); checks++; }
string Json(object value) => UnityEngine.JsonUtility.ToJson(value);
async System.Threading.Tasks.Task<PawDefense.SaveBook> Open()
{
    var loaded = new PawDefense.SaveBook(c, store);
    await loaded.Load();
    return loaded;
}
var book = await Open();
void Expect(PawDefense.StoryBeat beat, bool active)
{
    var p = book.Progress;
    bool joined = beat >= PawDefense.StoryBeat.Hay;
    Check(p.story == beat && book.Current.hasRun == active && (book.Run != null) == active, $"{beat} active={active}");
    Check(p.PrologueCleared == joined && p.heroIds.Length == (joined ? 3 : 1) && p.heroIds[0] == "aju" &&
          (!joined || (p.heroIds[1] == "huomiao" && p.heroIds[2] == "shaozi")), "roster " + beat);
    Check(p.stageRecords.Length == c.stages.Length && p.Record("granary") == null && p.Record("gate") == null &&
          System.Array.TrueForAll(p.stageRecords, r => !r.cleared && r.bestClearedWave == (r.stageId == "meadow" ? classicBest : 0)) &&
          p.Unlocked(c.stages[0]) && !p.Unlocked(c.stages[1]), "classic records " + beat);
}
async System.Threading.Tasks.Task Reload(long revision)
{
    string snapshot = Json(book.Current);
    book = await Open();
    Check(book.Warning == null && book.Current.revision == revision && Json(book.Current) == snapshot, "reload r" + revision);
}
async System.Threading.Tasks.Task Reject(string label, System.Func<System.Threading.Tasks.Task> operation)
{
    string snapshot = Json(book.Current), a = await store.Read(0), b = await store.Read(1);
    bool rejected = false;
    try { await operation(); } catch (System.InvalidOperationException) { rejected = true; }
    Check(rejected && Json(book.Current) == snapshot && await store.Read(0) == a && await store.Read(1) == b, label);
}
async System.Threading.Tasks.Task Story(bool skip, PawDefense.StoryBeat target)
{
    long rev = book.Current.revision;
    Check(book.Run == null && PawDefense.Prologue.Next(book.Progress.story, skip) == target, "stop " + target);
    await book.Advance(rev, skip);
    await Reload(rev + 1);
    Expect(target, false);
}
PawDefense.BattleSim Deploy(string stage)
{
    var sim = new PawDefense.BattleSim(c, stage, 73129, 1789230161);
    for (int i = 0; i < (stage == "granary" ? 2 : 3); i++)
        Check(sim.Summon(out _) == PawDefense.BoardResult.Ok, stage + " summon");
    if (stage == "granary") Check(sim.Move(2, 3) == PawDefense.BoardResult.Ok && sim.StarAt(3) == 2, "granary merge");
    return sim;
}
void PlayWave(PawDefense.BattleSim sim, int wave)
{
    for (int tick = 0; tick < 4000 && !sim.Lost && !sim.Won && !sim.AwaitingChoice; tick++) {
        sim.Step();
        if (sim.Wave == wave && sim.BreakMs > 0) break;
    }
    Check(sim.Wave == wave && !sim.AwaitingChoice && sim.Picked.Count == 0 && sim.Choices.Count == 0 &&
          (sim.Lost || sim.Won || sim.BreakMs > 0), $"{sim.StageId} wave {wave} boundary");
}
async System.Threading.Tasks.Task ClearRun(PawDefense.StoryBeat beat)
{
    long rev = book.Current.revision;
    await book.Commit(rev, null, empty);
    await Reload(rev + 1);
    Expect(beat, false);
}

// Interrupt a normal conversation, then skip. Neither a stale click nor a skip may cross a battle.
Check(book.Current.revision == 0, "fresh");
Expect(PawDefense.StoryBeat.Map, false);
await Story(false, PawDefense.StoryBeat.Village);
await Reject("stale story", () => book.Advance(0, true));
var granary = Deploy("granary").Capture("granary", 1);
var gate = Deploy("gate").Capture("gate", 1);
await Reject("early granary", () => book.Commit(book.Current.revision, granary, empty));
// Village would normally allow both transitions; only the active classic run blocks them.
await book.Commit(book.Current.revision, Deploy("meadow").Capture("keep", 1), empty);
await Reject("advance over classic", () => book.Advance(book.Current.revision, false));
await Reject("skip over classic", () => book.Advance(book.Current.revision, true));
await ClearRun(PawDefense.StoryBeat.Village);
await Story(true, PawDefense.StoryBeat.Granary);
await Reject("wrong tutorial", () => book.Commit(book.Current.revision, gate, empty));

// Both openings are individually valid here. An active classic run must not be stolen.
var classic = Deploy("meadow");
var opening = classic.Capture("classic", 2);
await book.Commit(book.Current.revision, opening, new[] { "cat" });
await Reject("steal classic", () => book.Commit(book.Current.revision, granary, empty));
await Reject("classic to prologue", () => book.Commit(book.Current.revision, granary, empty, replaceId: opening.runId));
PlayWave(classic, 1);
Check(classic.BreakMs > 0, "meadow clear W1");
await book.Commit(book.Current.revision, classic.Capture("classic", 2), empty);
classicBest = 1;
await Reload(book.Current.revision);
Check(book.Run.stageId == "meadow" && book.Run.nextWave == 2, "classic checkpoint");
await ClearRun(PawDefense.StoryBeat.Granary);

async System.Threading.Tasks.Task<PawDefense.BattleSim> Fight(string stage)
{
    var beat = book.Progress.story;
    var sim = Deploy(stage);
    Check(sim.TotalWaves == (stage == "granary" ? 2 : 3), stage + " waves");
    for (int wave = 1; wave <= sim.TotalWaves; wave++) {
        long rev = book.Current.revision;
        var boundary = sim.Capture(stage, 1);
        Check(boundary.phase == "BeforeWave" && boundary.nextWave == wave && boundary.mode == PawDefense.BattleMode.Prologue,
              $"{stage} before W{wave}");
        await book.Commit(rev, boundary, empty);
        // Interrupt mid-wave; no partial kills, clock, wall damage or RNG may survive.
        for (int tick = 0; tick < 1000 && sim.Mobs.Count == 0 && !sim.Won && !sim.Lost && !sim.AwaitingChoice; tick++) sim.Step();
        Check(sim.Wave == wave && sim.Mobs.Count > 0 && sim.TimeMs > boundary.timeMs, $"{stage} interrupt W{wave}");
        await Reload(rev + 1);
        Expect(beat, true);
        sim = PawDefense.BattleSim.Restore(c, book.Run);
        Check(Json(book.Run) == Json(boundary) && Json(sim.Capture(stage, 1)) == Json(boundary), $"{stage} restore W{wave}");
        if (wave == 1) {
            await Reject("prologue to classic", () => book.Commit(book.Current.revision, opening, empty));
            await Reject("advance active", () => book.Advance(book.Current.revision, false));
        }
        if (wave == sim.TotalWaves) {
            // Negative probes only: even at the last checkpoint neither a flag nor an unfinished sim is a win.
            await Reject("fake victory flag", () => book.Commit(book.Current.revision, null, empty, victory: true));
            await Reject("fake victory sim", () => book.Settle(book.Current.revision, stage, sim));
        }
        PlayWave(sim, wave);
        Check(!sim.Lost && sim.Won == (wave == sim.TotalWaves), $"{stage} result W{wave}");
    }
    return sim;
}
async System.Threading.Tasks.Task Win(string stage, PawDefense.BattleSim sim, PawDefense.StoryBeat target)
{
    long rev = book.Current.revision;
    Check(sim.Won && book.Run.runId == stage, stage + " won");
    await Reject("stale win", () => book.Settle(rev - 1, stage, sim));
    await Reject("wrong run", () => book.Settle(rev, stage + "-other", sim));
    await book.Settle(rev, stage, sim);
    await Reload(rev + 1);
    Expect(target, false);
    await Reject("duplicate revision", () => book.Settle(rev, stage, sim));
    await Reject("duplicate result", () => book.Settle(rev + 1, stage, sim));
}
await Reject("skip granary", () => book.Advance(book.Current.revision, true));
var first = await Fight("granary");
await Win("granary", first, PawDefense.StoryBeat.Haystack);
await Story(false, PawDefense.StoryBeat.Biscuit);
await Story(true, PawDefense.StoryBeat.Promise);
await Story(true, PawDefense.StoryBeat.Ring);
await Story(true, PawDefense.StoryBeat.Gate);
await Reject("skip gate", () => book.Advance(book.Current.revision, true));
await Reject("repeat granary", () => book.Commit(book.Current.revision, granary, empty));

// Abandon and defeat are separate attempts. Alter only enemy HP and wall damage on a private configuration copy.
await book.Commit(book.Current.revision, Deploy("gate").Capture("quit", 1), empty);
await ClearRun(PawDefense.StoryBeat.Gate);
var hard = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(source);
foreach (var enemy in hard.enemies) { enemy.hp += 100000; enemy.wallDamage += 100000; }
await book.Commit(book.Current.revision, Deploy("gate").Capture("loss", 1), empty);
var loss = PawDefense.BattleSim.Restore(hard, book.Run);
PlayWave(loss, 1);
Check(loss.Lost && !loss.Won && loss.WallHp == 0, "real defeat");
await Reject("settle defeat", () => book.Settle(book.Current.revision, "loss", loss));
await ClearRun(PawDefense.StoryBeat.Gate);

var second = await Fight("gate");
long pending = book.Current.revision;
await Reject("wrong winning sim", () => book.Settle(pending, "gate", first));
string before = Json(book.Current);
// Occupy the inactive slot with a directory. Restore it before reopening and retry the SAME operation.
int targetSlot = pending % 2 == 0 ? 0 : 1;
string path = System.IO.Path.Combine(folder, targetSlot == 0 ? "paw-A.json" : "paw-B.json");
System.IO.File.Move(path, path + ".bak");
bool failed = false;
try {
    System.IO.Directory.CreateDirectory(path);
    try { await book.Settle(pending, "gate", second); }
    catch (System.UnauthorizedAccessException) { failed = true; }
    catch (System.IO.IOException) { failed = true; }
} finally {
    if (System.IO.Directory.Exists(path)) System.IO.Directory.Move(path, path + ".empty");
    System.IO.File.Move(path + ".bak", path);
}
Check(failed && Json(book.Current) == before && Json((await Open()).Current) == before, "failed settlement is atomic");
Expect(PawDefense.StoryBeat.Gate, true);
await Win("gate", second, PawDefense.StoryBeat.Hay);

// Damage only the new roster; the previous slot must recover the gate's final wave without recruits.
string good = await store.Read(targetSlot);
var damaged = UnityEngine.JsonUtility.FromJson<PawDefense.SaveEnvelope>(good);
Check(damaged.revision == pending + 1, "retry slot");
damaged.profile.heroIds[2] = "huomiao";
await store.Write(targetSlot, Json(damaged));
book = await Open();
Check(book.Warning != null && Json(book.Current) == before && book.Run.nextWave == second.TotalWaves, "roster fallback");
Expect(PawDefense.StoryBeat.Gate, true);
await store.Write(targetSlot, good);
book = await Open();
Check(book.Warning == null && book.Current.revision == pending + 1, "retry durable");
Expect(PawDefense.StoryBeat.Hay, false);
await Story(false, PawDefense.StoryBeat.Ears);
await Story(true, PawDefense.StoryBeat.Atlas);
await Reject("past atlas", () => book.Advance(book.Current.revision, true));
await book.Commit(book.Current.revision, Deploy("meadow").Capture("after", 1), empty);
await ClearRun(PawDefense.StoryBeat.Atlas);
return $"W0 store OK checks={checks} revision={book.Current.revision} story={book.Progress.story} heroes={string.Join(",", book.Progress.heroIds)} meadow={classicBest}";
