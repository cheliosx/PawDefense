// 在 PawDefense 目录：Get-Content -Raw -Encoding UTF8 ../Docs/World-Store.csx | tuanjie command eval-editor --stdin --timeout 180000
// 每次只在 Temp 下新建三个独立的 A/B 目录。所有对局均用正式配置和 Step，不写玩家档、不改快照。
var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(System.IO.File.ReadAllText(
    UnityEngine.Application.dataPath + "/Game/Configs/first-stage.json"));
var root = System.IO.Path.GetFullPath("Temp/WorldStore-" + System.Guid.NewGuid().ToString("N"));
var empty = System.Array.Empty<string>();
var ok = PawDefense.BoardResult.Ok;
int checks = 0, wins = 0, picks = 0, checkpoints = 0, restores = 0;
string folder = "", where = "map";
PawDefense.LocalStore store = null;
PawDefense.SaveBook book = null;
long Rev() => book.Current.revision;
PawDefense.WorldState World() => book.Progress.world;
string Json(object value) => UnityEngine.JsonUtility.ToJson(value);
void Check(bool pass, string label)
{
    if (!pass) throw new System.Exception($"World {where}: {label} after {checks} checks ({folder})");
    checks++;
}
async System.Threading.Tasks.Task<PawDefense.SaveBook> Open()
{
    var loaded = new PawDefense.SaveBook(c, store);
    await loaded.Load();
    Check(loaded.Warning == null, "unexpected fallback: " + loaded.Warning);
    return loaded;
}
async System.Threading.Tasks.Task Select(int slot)
{
    folder = System.IO.Path.Combine(root, "slot-" + slot);
    store = new PawDefense.LocalStore(folder);
    book = await Open();
}
async System.Threading.Tasks.Task Reload(long expected)
{
    var before = Json(book.Current);
    book = await Open();
    Check(Rev() == expected && Json(book.Current) == before, "durable r" + expected);
}
async System.Threading.Tasks.Task Reject(string label, System.Func<System.Threading.Tasks.Task> action)
{
    string before = Json(book.Current), a = await store.Read(0), b = await store.Read(1);
    bool refused = false;
    try { await action(); } catch (System.InvalidOperationException) { refused = true; }
    Check(refused && before == Json(book.Current) && a == await store.Read(0) && b == await store.Read(1), label);
}
async System.Threading.Tasks.Task FailWrite(System.Func<System.Threading.Tasks.Task> action)
{
    // 两槽均已有数据；仅在非活动文件的位置临时放一个目录，逼出真实 I/O 失败。
    string before = Json(book.Current);
    int inactive = await store.Read(0) == before ? 1 : 0;
    Check(await store.Read(1 - inactive) == before, "identify active file");
    string path = System.IO.Path.Combine(folder, inactive == 0 ? "paw-A.json" : "paw-B.json");
    bool failed = false;
    System.IO.File.Move(path, path + ".bak");
    try {
        System.IO.Directory.CreateDirectory(path);
        try { await action(); }
        catch (System.UnauthorizedAccessException) { failed = true; }
        catch (System.IO.IOException) { failed = true; }
    } finally {
        if (System.IO.Directory.Exists(path)) System.IO.Directory.Delete(path);
        System.IO.File.Move(path + ".bak", path);
    }
    Check(failed && Json(book.Current) == before && Json((await Open()).Current) == before, "failed write published");
}
string Stage(int city, bool defense = false) => PawDefense.WorldData.StageId(city, defense);
PawDefense.BattleSim Deploy(string stage, bool solo = false)
{
    var sim = new PawDefense.BattleSim(c, stage, 73129, 1789230161);
    for (int i = 0; i < (solo ? 1 : stage == "granary" ? 2 : 3); i++) Check(sim.Summon(out _) == ok, stage + " summon");
    if (stage == "granary") Check(sim.Move(2, 3) == ok && sim.StarAt(3) == 2, "tutorial merge");
    Check(sim.ReadyToStart, stage + " not ready");
    return sim;
}
// 与 M4 回放同策略：先铺队伍，预留强化费，满格且有钱补位才合成。
void Manage(PawDefense.BattleSim sim)
{
    if (sim.UpgradeCost > 0 && sim.Occupied >= 5 + sim.UpgradeLevel) {
        if (sim.Gold >= sim.UpgradeCost) Check(sim.Upgrade() == ok, "upgrade");
        return;
    }
    if (sim.Gold < sim.SummonCost) return;
    if (sim.Occupied < 7) { Check(sim.Summon(out _) == ok, "summon"); return; }
    for (int i = 0; i < 7; i++) for (int j = i+1; j < 7; j++)
        if (sim.CanMove(i, j) == ok) { Check(sim.Move(i, j) == ok, "merge"); return; }
}
async System.Threading.Tasks.Task<PawDefense.BattleSim> Save(PawDefense.BattleSim sim, string token, int wave, bool reopen)
{
    var run = sim.Capture(token, 1);
    Check(run.nextWave == wave && run.phase == (sim.AwaitingChoice ? "AwaitChoice" : "BeforeWave"), "phase W" + wave);
    long rev = Rev();
    await book.Commit(rev, run, empty);
    checkpoints++;
    Check(Rev() == rev + 1 && Json(book.Run) == Json(run), "commit W" + wave);
    if (!reopen) return sim;
    if (!sim.AwaitingChoice) {
        // 弃掉实际跑出的半波，而非将原局作为恢复结果。
        for (int i = 0; i < 1000 && sim.Mobs.Count == 0 && !sim.Lost && !sim.Won && !sim.AwaitingChoice; i++) sim.Step();
        Check(sim.Wave == wave && sim.Mobs.Count > 0 && sim.TimeMs > run.timeMs, "interrupt W" + wave);
    }
    await Reload(rev + 1);
    var restored = PawDefense.BattleSim.Restore(c, book.Run);
    Check(Json(restored.Capture(token, 1)) == Json(run), "restore board/clock/cards/RNG W" + wave);
    restores++;
    return restored;
}
async System.Threading.Tasks.Task<PawDefense.BattleSim> Fight(string stage, string token, bool probe = false, bool solo = false)
{
    where = token;
    bool lesson = stage == "granary" || stage == "gate";
    var sim = Deploy(stage, solo);
    Check(sim.TotalWaves == (lesson ? (stage == "granary" ? 2 : 3) : 10) && (lesson || sim.ChoiceCount > 0), "waves/choices");
    sim = await Save(sim, token, 1, probe);
    if (probe || (!lesson && PawDefense.WorldData.Defense(stage))) {
        // 允许显式拒绝或无操作，但活动战中不得推进、失守或写新版本。
        string snapshot = Json(book.Current);
        try { await book.Elapse(Rev(), 60000); } catch (System.InvalidOperationException) { }
        Check(Json(book.Current) == snapshot, "clock during battle");
        await Reject("unfinished result", () => book.SettleWorld(Rev(), token, sim));
    }
    int kills = 0;
    for (int wave = 1; wave <= sim.TotalWaves; wave++) {
        for (int tick = 0; tick < 4000 && !sim.Lost && !sim.Won && !sim.AwaitingChoice; tick++) {
            if (!lesson && !solo && sim.TimeMs % 1000 == 0) Manage(sim);
            sim.Step();
            if (sim.Wave == wave && sim.BreakMs > 0) break;
        }
        Check(sim.Wave == wave && (sim.Lost || sim.Won || sim.BreakMs > 0), "timeout W" + wave);
        if (sim.Lost) {
            Check(solo && !sim.Won && sim.WallHp == 0 && sim.TimeMs > book.Run.timeMs, "defeat W" + wave);
            return sim;
        }
        foreach (var group in c.FindStage(stage).waves[wave - 1].groups) kills += group.count;
        Check(sim.Kills == kills && sim.Won == (wave == sim.TotalWaves), "kills/result W" + wave);
        if (sim.Won) break;
        if (sim.AwaitingChoice) {
            sim = await Save(sim, token, wave + 1, probe);
            Check(sim.Choices.Count == 3, "three cards");
            string id = sim.Choices[0].id;
            foreach (string key in "repair long_frost ice_mark merge_bonus haste team_power fox_blast cash cat_volley".Split(' '))
                foreach (var card in sim.Choices) if (card.id == key) id = key;
            int n = sim.Picked.Count;
            Check(sim.Choose(id) && !sim.Choose(id) && !sim.AwaitingChoice && sim.Picked.Count == n + 1, "choose once");
            picks++;
        }
        sim = await Save(sim, token, wave + 1, probe);
    }
    Check(!solo && sim.Won && sim.Picked.Count == sim.ChoiceCount && sim.Wave == sim.TotalWaves, "win and picks");
    if (!lesson) {
        Check(sim.SummonCount > 3 && sim.MergeCount > 0 && sim.UpgradeLevel > 0, "autoplay");
        wins++;
    }
    return sim;
}
async System.Threading.Tasks.Task Intro()
{
    foreach (string stage in new[] { "granary", "gate" }) {
        var beat = stage == "granary" ? PawDefense.StoryBeat.Granary : PawDefense.StoryBeat.Gate;
        for (int i = 0; i < 6 && book.Progress.story != beat; i++) await book.Advance(Rev(), true);
        Check(book.Progress.story == beat, "skip stops at " + stage);
        var sim = await Fight(stage, stage);
        await book.Settle(Rev(), stage, sim);
    }
    long rev = Rev();
    await book.Advance(rev, true);
    await Reload(rev + 1);
    var w = World();
    Check(book.Progress.story == PawDefense.StoryBeat.Atlas && book.Run == null && w.Count == 1 && w.Owns(1) && w.Ever(1), "Atlas");
    Check(w.gold == 400 && w.food == 10 && w.wood == 10 && w.alert == 0 && w.remainingMs == 180000, "starting treasury/clock");
    for (int i = 1; i <= 30; i++) Check(w.CanAttack(i) == (i == 2 || i == 3), "first route " + i);
}
async System.Threading.Tasks.Task Battle(int city, bool defense = false, bool solo = false, bool probe = false)
{
    int count = World().Count, gold = World().gold, food = World().food, wood = World().wood;
    bool first = !World().Ever(city);
    string stage = Stage(city, defense), token = stage + "-" + Rev();
    Check(defense ? World().alert == city && World().Owns(city) : World().CanAttack(city) && !World().Owns(city), "legal " + token);
    var sim = await Fight(stage, token, probe, solo);
    long rev = Rev();
    if (probe) {
        await Reject("wrong run", () => book.SettleWorld(rev, token + "-other", sim));
        await Reject("stale result", () => book.SettleWorld(rev - 1, token, sim));
        await FailWrite(() => book.SettleWorld(rev, token, sim));
    }
    await book.SettleWorld(rev, token, sim);
    if (probe || defense || !first) await Reload(rev + 1);
    var w = World();
    Check(Rev() == rev + 1 && book.Run == null && w.alert == 0 && w.Owns(city) == sim.Won && w.Ever(city), "settlement");
    Check(w.Count == count + (defense ? (solo ? -1 : 0) : 1), "territories");
    if (defense) Check(solo ? w.gold == gold : w.gold >= gold + 90, "defense reward");
    else if (first) Check(w.gold >= gold + 100 + PawDefense.WorldData.Get(city).bonus, "first award");
    else Check(w.gold == gold + 60 && w.food == food && w.wood == wood, "reclaim without bonus/production");
    if (probe) {
        await Reject("duplicate revision", () => book.SettleWorld(rev, token, sim));
        await Reject("duplicate win", () => book.SettleWorld(Rev(), token, sim));
    }
}
async System.Threading.Tasks.Task Clock(int ms, int alert, int left)
{
    long rev = Rev();
    await book.Elapse(rev, ms);
    await Reload(rev + 1);
    Check(World().alert == alert && World().remainingMs == left, $"+{ms}ms expected alert {alert} left {left}");
}
void LostCity(int city)
{
    var w = World();
    Check(book.Run == null && w.alert == 0 && w.Count == 1 && w.Owns(1) && !w.Owns(city) && w.Ever(city) && w.CanAttack(city), "lost " + city);
}

// 先验地图连通性，再在同一个真实存档里按 CanAttack 开路，不假设编号就是拓扑序。
var reached = new bool[31];
reached[1] = true;
for (int city = 1; city <= 30; city++) {
    var town = PawDefense.WorldData.Get(city);
    Check(town.id == city && town.recruits.Length == 2 && !string.IsNullOrWhiteSpace(town.name), "town " + city);
    foreach (int breed in town.recruits) Check(PawDefense.WorldData.Price(breed) > 0, "price " + city);
    if (city == 1) continue;
    foreach (int parent in town.parents) Check(parent >= 1 && parent <= 30 && parent != city, "parent " + city);
    foreach (bool defense in new[] { false, true }) {
        string stage = Stage(city, defense);
        Check(PawDefense.WorldData.City(stage) == city && PawDefense.WorldData.Defense(stage) == defense &&
              c.FindStage(stage)?.waves.Length == 10, "stage " + stage);
    }
}
for (int pass = 1; pass < 30; pass++) for (int city = 2; city <= 30; city++)
    foreach (int parent in PawDefense.WorldData.Get(city).parents) if (reached[parent]) reached[city] = true;
for (int city = 1; city <= 30; city++) Check(reached[city], "no path from 01 to " + city);

for (int slot = 1; slot <= 3; slot++) {
    await Select(slot);
    Check(Rev() == 0, "not fresh");
    await book.Create(0);
    await Reload(1);
    Check(book.Progress.story == PawDefense.StoryBeat.Map && book.Run == null, "new slot " + slot);
}
string third = Json(book.Current);
await Select(2);
await Intro();
await Battle(3);
Check(World().CanAttack(2) && World().CanAttack(4), "03 opens 04");
await Clock(180000, 3, 60000);
await Battle(3, defense: true, solo: true); // 单猫不补兵，实打至墙血归零。
LostCity(3);
string second = Json(book.Current);

await Select(1);
await Intro();
long home = Rev();
await book.Elapse(home, 180000);
Check(Rev() == home && World().alert == 0 && World().remainingMs == 180000, "village alone");
await Reject("unreachable", () => book.Commit(Rev(), Deploy(Stage(30)).Capture("locked", 1), empty));
int breed2 = PawDefense.WorldData.Get(2).recruits[0];
await Reject("recruit before conquest", () => book.Recruit(Rev(), 2, breed2));
await Battle(2, probe: true);
Check(World().CanAttack(3) && World().CanAttack(4), "02 opens 04");
int price = PawDefense.WorldData.Price(breed2);
for (int i = 0; i < 2; i++) {
    int gold = World().gold, n = World().recruits.Length;
    long rev = Rev();
    await book.Recruit(rev, 2, breed2);
    await Reload(rev + 1);
    Check(World().gold == gold - price && World().recruits.Length == n + 1 && World().recruits[n] == breed2, "recruit " + i);
    await Reject("stale recruit", () => book.Recruit(rev, 2, breed2));
}
await Clock(179999, 0, 1);
await Clock(1, 2, 60000);
await Reject("attack during alarm", () => book.Commit(Rev(), Deploy(Stage(3)).Capture("busy", 1), empty));
await Reject("wrong defense", () => book.Commit(Rev(), Deploy(Stage(3, true)).Capture("wrong", 1), empty));
await Clock(59999, 2, 1);
Check(World().Owns(2), "early loss");
await Clock(1, 0, 180000);
LostCity(2);
await Battle(2);
await Clock(180000, 2, 60000);
await Battle(2, defense: true);
await Clock(180000, 2, 60000);
await Save(Deploy(Stage(2, true)), "quit", 1, true);
long abandon = Rev();
await book.Commit(abandon, null, empty);
await Reload(abandon + 1);
LostCity(2);
await Battle(2);

for (int count = 2; count < 30; count++) {
    Check(World().Count == count && World().CanAttack(30) == (count == 29), "final city gate " + count);
    if (!World().Owns(21)) Check(World().CanAttack(21) == (World().Owns(15) && World().Owns(20)), "two branches into 21");
    int next = 0;
    for (int city = 2; city <= 30; city++) if (World().CanAttack(city)) { next = city; break; }
    Check(next != 0 && !World().Ever(next), "stuck at " + count);
    await Battle(next);
}
await Reload(Rev());
Check(World().Count == 30 && book.Run == null, "full map");
for (int city = 1; city <= 30; city++) Check(World().Owns(city) && World().Ever(city), "missing " + city);
long finalRevision = Rev();
await Select(2);
Check(Json(book.Current) == second, "slot 2 changed");
await Select(3);
Check(Json(book.Current) == third, "slot 3 changed");
return $"World store OK: slots=3 cities=30/30 r{finalRevision} worldWins={wins} defenseLoss=1 picks={picks} checkpoints={checkpoints} restores={restores} checks={checks}";
