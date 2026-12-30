// eval-editor --stdin；只读配置，双局同步推进，仅右侧经过 JSON 恢复。
var assets = UnityEngine.Application.dataPath;
var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(System.IO.File.ReadAllText(assets + "/Game/Configs/first-stage.json"));
string scene = "M4", report = "";
void Check(bool ok, string why) { if (!ok) throw new System.Exception(scene + ": " + why); }
string Ids(System.Collections.Generic.IReadOnlyList<PawDefense.SkillDef> cards) =>
    string.Join("/", System.Linq.Enumerable.Select(cards, x => x.id));
string Save(PawDefense.BattleSim b, string id, int speed)
{
    Check(!b.Won && !b.Lost && (b.TimeMs == 0 || b.BreakMs > 0) && b.Mobs.Count == 0 && b.Attacks.Count == 0, "非检查点");
    var r = b.Capture(id, speed);
    Check(r.runId == id && r.speed == speed && r.stageId == b.StageId && r.phase == (b.AwaitingChoice ? "AwaitChoice" : "BeforeWave") &&
        r.nextWave == (b.TimeMs == 0 ? 1 : b.Wave + 1) && r.breakMs == b.BreakMs && r.timeMs == b.TimeMs && r.kills == b.Kills, "波次/阶段");
    Check(r.gold == b.Gold && r.wallHp == b.WallHp && r.summonCount == b.SummonCount && r.mergeCount == b.MergeCount &&
        r.upgradeLevel == b.UpgradeLevel && r.slots.Length == 7 && r.random.algorithm == "PM16807-v1", "局内字段");
    for (int i = 0; i < 7; i++) Check(r.slots[i].petId == (b.PetAt(i)?.id ?? "") && r.slots[i].star == b.StarAt(i), "格位 " + i);
    Check(string.Join("/", r.pickedSkillIds) == Ids(b.Picked) && string.Join("/", r.pendingSkillIds) == Ids(b.Choices), "祝福顺序");
    return UnityEngine.JsonUtility.ToJson(r);
}
PawDefense.BattleSim Load(string json)
{
    var r = UnityEngine.JsonUtility.FromJson<PawDefense.RunCheckpoint>(json);
    var b = PawDefense.BattleSim.Restore(c, r);
    Check(b.Wave == (r.breakMs == 0 ? 1 : r.nextWave - 1) && b.BreakMs == r.breakMs && Save(b, r.runId, r.speed) == json, "恢复后快照不一致");
    return b;
}
void Manage(PawDefense.BattleSim b)
{
    if (b.UpgradeCost > 0 && b.Occupied >= 5 + b.UpgradeLevel) {
        if (b.Gold >= b.UpgradeCost) Check(b.Upgrade() == PawDefense.BoardResult.Ok, "强化");
        return;
    }
    if (b.Gold < b.SummonCost) return;
    if (b.Occupied < 7) { Check(b.Summon(out _) == PawDefense.BoardResult.Ok, "召唤"); return; }
    for (int i = 0; i < 7; i++) for (int j = i+1; j < 7; j++)
        if (b.CanMove(i,j) == PawDefense.BoardResult.Ok) { Check(b.Move(i,j) == PawDefense.BoardResult.Ok, "合成"); return; }
}
var stages = new System.Collections.Generic.HashSet<string>();
Check(c.stages.Length == 3, "需要三关配置");
foreach (var stage in c.stages) {
    scene = stage.id;
    Check(stages.Add(stage.id) && stage.waves.Length == 10, "关卡 ID 或波数");
    var a = new PawDefense.BattleSim(c, stage.id, 73129, 1789230161);
    var b = new PawDefense.BattleSim(c, stage.id, 73129, 1789230161);
    int cleared = 0, kills = 0, picks = 0, saves = 0;
    void Replay() {
        int speed = 1 + saves++ % 2;
        string json = Save(b, stage.id, speed);
        Check(json == Save(a, stage.id, speed), "分支快照不同");
        b = Load(json);
        Check(a.DamageBonusPermille == b.DamageBonusPermille && a.MergeGold == b.MergeGold, "持续加成");
    }
    for (int i = 0; i < 3; i++) { Manage(a); Manage(b); }
    Replay();
    for (int tick = 1; tick <= 24000 && !a.Won && !a.Lost; tick++) {
        if (a.TimeMs % 1000 == 0) { Manage(a); Manage(b); }
        bool fighting = a.BreakMs == 0;
        a.Step(); b.Step();
        scene = $"{stage.id} W{a.Wave} {a.TimeMs}ms";
        Check(a.StageId == stage.id && b.StageId == stage.id && a.TimeMs == tick * 50 && a.TimeMs == b.TimeMs &&
            a.Wave == b.Wave && a.BreakMs == b.BreakMs && a.AwaitingChoice == b.AwaitingChoice && a.Won == b.Won && a.Lost == b.Lost &&
            a.WallHp == b.WallHp && a.Gold == b.Gold && a.Kills == b.Kills && a.SummonCount == b.SummonCount && a.MergeCount == b.MergeCount &&
            a.UpgradeLevel == b.UpgradeLevel && a.Mobs.Count == b.Mobs.Count && a.Attacks.Count == b.Attacks.Count, "逐步回放分歧");
        for (int i = 0; i < a.Mobs.Count; i++) {
            var x = a.Mobs[i]; var y = b.Mobs[i];
            Check(x.Kind == y.Kind && x.X == y.X && x.Z == y.Z && x.Hp == y.Hp && x.Slowed == y.Slowed, "怪物分歧");
        }
        if (!fighting || (a.BreakMs == 0 && !a.Won)) continue;
        foreach (var g in stage.waves[cleared].groups) kills += g.count;
        cleared++;
        Check(a.Wave == cleared && a.Kills == kills && a.AwaitingChoice == (System.Array.IndexOf(stage.choiceAfter, cleared) >= 0), "清波/击杀/选牌时机");
        if (a.Won) break;
        Replay();
        if (a.AwaitingChoice) {
            Check(a.Choices.Count == 3 && Ids(a.Choices) == Ids(b.Choices), "待选被重抽");
            string id = a.Choices[0].id;
            foreach (string key in "repair long_frost ice_mark merge_bonus haste team_power fox_blast cash cat_volley".Split(' '))
                foreach (var card in a.Choices) if (card.id == key) id = key;
            Check(a.Choose(id) && b.Choose(id) && !a.AwaitingChoice && !b.AwaitingChoice && a.Picked.Count == ++picks, "选牌");
            Replay();
        }
    }
    Check(a.Won && b.Won && !a.Lost && cleared == 10 && picks == stage.choiceAfter.Length && saves == 10 + picks, "未通关或超出 24000 步");
    report += $"{stage.id}: {kills} kills, {a.TimeMs}ms, {saves} restores; ";
}

// 只解析文档中的 run，不依赖外层存档类型。按真实刷怪组复核前四波账目。
scene = "save-choice";
var text = System.IO.File.ReadAllText(assets + "/../../Docs/save-choice.json");
int start = text.IndexOf('{', text.IndexOf("\"run\"", System.StringComparison.Ordinal));
var sample = UnityEngine.JsonUtility.FromJson<PawDefense.RunCheckpoint>(text.Substring(start, text.LastIndexOf('}') - start));
var meadow = System.Array.Find(c.stages, s => s.id == "meadow");
int count = 0, gold = c.rules.startGold - 6 * c.rules.summonCost;
for (int i = 0; i < 4; i++) {
    int n = 0, reward = 0;
    foreach (var g in meadow.waves[i].groups) { n += g.count; reward += g.count * System.Array.Find(c.enemies, e => e.id == g.enemyId).gold; }
    Check(n == new[] {10,16,17,21}[i] && reward == new[] {40,64,80,104}[i], "第 " + (i+1) + " 波账目");
    count += n; gold += reward + meadow.waveGold;
}
Check(count == 64 && gold == 148 && sample.gold == gold && sample.nextWave == 5 && sample.stageId == meadow.id, "前四波");
sample.kills = count; sample.timeMs = 145000; sample.breakMs = 2000;
var demo = Load(UnityEngine.JsonUtility.ToJson(sample));
Check(demo.Occupied == 5 && demo.DamageAt(0) == 22 && Ids(demo.Picked) == "team_power" && Ids(demo.Choices) == "cat_volley/ice_mark/merge_bonus", "示例候选");
Check(demo.Choose("merge_bonus") && !demo.Choose("merge_bonus") && demo.Gold == 148, "红包提前入账");
string before = Save(demo, sample.runId, 2);
demo = Load(before);
demo.Step();
Check(demo.Wave == 4 && demo.BreakMs == 1950, "波间倒计时");
demo = Load(Save(demo, sample.runId, 2));
for (int i = 0; i < 100 && demo.BreakMs > 0; i++) demo.Step();
Check(demo.Wave == 5 && demo.BreakMs == 0 && demo.Move(0,3) == PawDefense.BoardResult.Ok && demo.Gold == 178 && demo.Occupied == 4, "波内合成");
for (int i = 0; i < 1000 && demo.Kills == count; i++) demo.Step();
Check(demo.Wave == 5 && demo.BreakMs == 0 && demo.Kills > count && demo.Gold > 178, "未产生波内进度");
demo = Load(before);
Check(demo.Gold == 148 && demo.Kills == 64 && demo.Occupied == 5 && demo.MergeCount == 1 && demo.MergeGold == 30 &&
    Ids(demo.Picked) == "team_power/merge_bonus" && !demo.AwaitingChoice, "回退波前");

// 独立待选分支：修墙后仍未满血，防止上限掩盖重复回血。
sample.wallHp = 500; sample.pendingSkillIds = new[] { "cash", "repair", "team_power" };
foreach (string id in sample.pendingSkillIds) {
    scene = id;
    var sim = Load(UnityEngine.JsonUtility.ToJson(sample));
    Check(sim.Choose(id) && !sim.Choose(id), "重复提交");
    for (int i = 0; i < 2; i++) sim = Load(Save(sim, sample.runId, 2));
    Check(sim.Gold == (id == "cash" ? 268 : 148) && sim.WallHp == (id == "repair" ? 750 : 500) &&
        sim.DamageAt(0) == (id == "team_power" ? 24 : 22) && Ids(sim.Picked) == "team_power/" + id, "即时重发或持续层数错误");
}
return "M4 replay OK; " + report + "148 -> 178 -> 148; cash/repair/power OK";
