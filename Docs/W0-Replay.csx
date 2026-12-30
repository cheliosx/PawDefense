// eval-editor --stdin；只读工程配置，不访问场景及存档。左局直跑，右局反复经 JSON 恢复。
var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(System.IO.File.ReadAllText(
    UnityEngine.Application.dataPath + "/Game/Configs/first-stage.json"));
string where = "W0", report = "";
void Check(bool ok, string why) { if (!ok) throw new System.Exception(where + ": " + why); }
Check(c.contentVersion == "0.3.0" && c.prologue.Length == 2 && c.stages.Length == 3 && c.FindStage("missing") == null, "版本/关卡");
var legacy = new PawDefense.BattleSim(c, 1);
Check((int)PawDefense.BattleMode.Classic == 0 && legacy.StageId == "meadow" && !legacy.ReadyToStart, "默认构造");
legacy.Step();
Check(legacy.TimeMs == 50 && legacy.Summon(out _) == PawDefense.BoardResult.Ok && legacy.ReadyToStart, "经典空板推进与准备提示");
foreach (var classic in c.stages)
    Check(c.FindStage(classic.id) == classic && classic.mode == PawDefense.BattleMode.Classic && classic.waves.Length == 10 &&
          string.Join(",", classic.petPool) == "cat,fox,rabbit", "经典关隔离");
var dog = c.pets[c.pets.Length - 1];
var dart = System.Array.Find(c.enemies, e => e.id == "dart");
var lid = System.Array.Find(c.enemies, e => e.id == "lid");
Check(dog.id == "dog" && dog.attack == "frost" && dog.slowPermille > 0 && dog.slowPermille < 1000, "哨子减速");
Check(dart.dashSpeedCmSec > dart.speedCmSec && lid.shellDamagePermille > 0 && lid.shellDamagePermille < 1000, "特殊机制配置");
void NoCapture(PawDefense.BattleSim sim)
{
    try { sim.Capture("w0", 1); } catch (System.InvalidOperationException) { return; }
    Check(false, "不应接受此时存档");
}
void Reject(string json, System.Action<PawDefense.RunCheckpoint> tamper, string reason)
{
    var r = UnityEngine.JsonUtility.FromJson<PawDefense.RunCheckpoint>(json);
    tamper(r);
    try { PawDefense.BattleSim.Restore(c, r); } catch (System.ArgumentException) { return; }
    Check(false, "误接受篡改：" + reason);
}
int Play(string id, int catSlot)
{
    where = id;
    var stage = c.FindStage(id);
    bool cats = id == "granary";
    var slots = cats ? new[] { 2, 3 } : new[] { 3, 2, 4 };
    var pets = cats ? new[] { "cat", "cat" } : new[] { "cat", "dog", "fox" };
    var kinds = cats ? new[] { "raiderFox", "raiderDog" } : new[] { "bean", "dart", "lid" };
    var ok = PawDefense.BoardResult.Ok;
    var a = new PawDefense.BattleSim(c, id, 73129, 1789230161);
    Check(a.Mode == PawDefense.BattleMode.Prologue && a.TotalWaves == kinds.Length && a.ChoiceCount == 0 && stage.waveGold == 0, "教学规则");
    Check(a.Upgrade() != ok && a.Occupied == 0, "预填格/强化");
    for (int i = 0; i <= slots.Length; i++) {
        if (cats || i < slots.Length) {
            Check(!a.ReadyToStart, "提前准备完成");
            a.Step(); NoCapture(a);
            Check(a.TimeMs == 0 && a.Mobs.Count == 0, "提前开战");
        }
        if (i == slots.Length) break;
        Check(a.Summon(out int s) == ok && s == slots[i] && a.PetAt(s).id == pets[i] && a.StarAt(s) == 1, "教学召唤 " + i);
        Check(a.SummonCount == i+1 && a.Sell(s) != ok && a.Move(s, 0) != ok && a.Upgrade() != ok, "非法操作");
    }
    Check(a.Summon(out _) != ok, "超额召唤");
    if (cats) Check(a.Move(5-catSlot, catSlot) == ok && a.StarAt(catSlot) == 2, "双向合成");
    int gold = c.rules.startGold - slots.Length * c.rules.summonCost;
    Check(a.ReadyToStart && a.Summon(out _) != ok && a.Gold == gold && a.MergeCount == (cats ? 1 : 0), "开战阵容/金币");
    for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++)
        Check(a.CanMove(i,j) != ok && a.Move(i,j) != ok, "开战后仍可改阵");

    PawDefense.BattleSim b = null;
    int saves = 0, cleared = 0, kills = 0;
    void Replay() {
        int speed = 1 + saves++ % 2;
        var r = a.Capture(id, speed);
        string json = UnityEngine.JsonUtility.ToJson(r);
        Check(r.mode == a.Mode && r.phase == "BeforeWave" && r.nextWave == cleared+1 && r.kills == kills && r.gold == gold &&
            r.random.summonState == 73129 && r.random.choiceState == 1789230161, "快照/教学误用随机流");
        if (b != null) Check(UnityEngine.JsonUtility.ToJson(b.Capture(id, speed)) == json, "分支快照不同");
        b = PawDefense.BattleSim.Restore(c, UnityEngine.JsonUtility.FromJson<PawDefense.RunCheckpoint>(json));
        Check(b.ReadyToStart && UnityEngine.JsonUtility.ToJson(b.Capture(id, speed)) == json, "快照往返");
        Reject(json, x => x.mode = PawDefense.BattleMode.Classic, "模式");
        Reject(json, x => x.summonCount++, "召唤数"); Reject(json, x => x.mergeCount++, "合成数");
        Reject(json, x => x.gold++, "金币"); Reject(json, x => x.upgradeLevel++, "强化");
        Reject(json, x => x.slots[catSlot].star = cats ? 1 : 2, "星级");
        Reject(json, x => { x.slots[0] = x.slots[catSlot]; x.slots[catSlot] = new PawDefense.SlotState { petId = "" }; }, "挪位");
        if (!cats) Reject(json, x => { x.slots[2].petId = "fox"; x.slots[4].petId = "dog"; }, "换职");
        Reject(json, x => x.kills++, "击杀"); Reject(json, x => x.random.spawnState ^= 2, "刷怪流");
        Reject(json, x => x.pickedSkillIds = new[] { "cash" }, "选牌");
    }
    Replay();
    // Impact 在扣血前触发；在下一枚命中前或本步末复核，避免多发同帧混算。
    PawDefense.Mob hit = null;
    int expectedHp = 0, reduced = 0, reopened = 0, slowedDash = 0, charges = 0;
    var opened = new System.Collections.Generic.HashSet<int>();
    void VerifyHit() {
        if (hit != null) Check(hit.Hp == expectedHp, "扣盖虫实际扣血");
        hit = null;
    }
    a.Impact += shot => {
        VerifyHit();
        var m = shot.Target;
        if (m.Kind != "lid" || m.Hp <= shot.Damage) return;
        hit = m;
        int damage = shot.Damage;
        if (m.Shelled) {
            damage = System.Math.Max(1, damage * lid.shellDamagePermille / 1000);
            Check(damage > 0 && damage < shot.Damage, "缩壳应减伤而非无敌");
            reduced++;
        } else if (opened.Contains(m.Id)) reopened++;
        expectedHp = m.Hp - damage;
    };
    var starts = new System.Collections.Generic.Dictionary<int,int>();
    var resumed = new System.Collections.Generic.HashSet<int>();
    var seen = new System.Collections.Generic.HashSet<string>();
    for (int tick = 1; tick <= 3000 && !a.Won && !a.Lost; tick++) {
        where = $"{id} W{a.Wave} {a.TimeMs}ms";
        bool fighting = a.BreakMs == 0;
        // 右局仍处于上一步：直接用相同 Id 的前后位置验证状态对应的实际运动。
        a.Step(); VerifyHit();
        foreach (var old in b.Mobs) {
            var m = a.Mobs.Find(x => x.Id == old.Id);
            if (m == null) continue;
            Check(m.X == old.X, "偏离原路");
            if (old.Charging || old.Shelled) {
                if (!starts.ContainsKey(m.Id)) starts.Add(m.Id, b.TimeMs);
                Check(m.Z == old.Z, "蓄力或扣盖时仍在前进");
                if (old.Charging && !m.Charging) {
                    Check(m.Dashing && a.TimeMs - starts[m.Id] == dart.chargeMs, "蓄力时长/短冲起点");
                    charges++;
                }
                if (old.Shelled && !m.Shelled) {
                    Check(a.TimeMs - starts[m.Id] == lid.shellMs, "自动开盖时长");
                    opened.Add(m.Id);
                }
            }
            if (old.Dashing && old.Slowed) {
                int cm = (int)System.Math.Round((old.Z - m.Z) * 100);
                int full = dart.dashSpeedCmSec * 50 / 1000;
                Check(cm > dart.speedCmSec / 20 && cm < full && cm == full * (1000 - dog.slowPermille) / 1000, "短冲未按哨音减速");
                slowedDash++;
            }
            if (opened.Contains(m.Id) && !old.Shelled && old.Z > m.Z) resumed.Add(m.Id);
        }
        b.Step();
        Check(a.TimeMs == tick*50 && b.TimeMs == a.TimeMs && a.Wave == b.Wave && a.BreakMs == b.BreakMs &&
            a.Won == b.Won && a.Lost == b.Lost && a.Gold == gold && b.Gold == gold && a.WallHp == b.WallHp && a.Kills == b.Kills &&
            !a.AwaitingChoice && !b.AwaitingChoice && a.Mobs.Count == b.Mobs.Count && a.Attacks.Count == b.Attacks.Count, "逐步回放");
        for (int i = 0; i < a.Mobs.Count; i++) {
            var x = a.Mobs[i]; var y = b.Mobs[i];
            Check(x.Id == y.Id && x.Kind == y.Kind && x.X == y.X && x.Z == y.Z && x.Hp == y.Hp && x.Slowed == y.Slowed &&
                x.Charging == y.Charging && x.Dashing == y.Dashing && x.Shelled == y.Shelled, "怪物分歧");
            Check(x.Kind == kinds[a.Wave-1] || (!cats && x.Kind == "bean"), "敌人出场顺序");
            seen.Add(x.Kind);
        }
        for (int i = 0; i < a.Attacks.Count; i++) {
            var x = a.Attacks[i]; var y = b.Attacks[i];
            Check(x.Slot == y.Slot && x.Target.Id == y.Target.Id && x.StartMs == y.StartMs && x.ImpactMs == y.ImpactMs && x.Damage == y.Damage, "攻击分歧");
        }
        if (tick == 1) NoCapture(a);
        if (fighting && (a.Won || a.BreakMs > 0)) {
            foreach (var g in stage.waves[cleared].groups) kills += g.count;
            Check(seen.Contains(kinds[cleared]) && a.Kills == kills && a.Wave == cleared+1, "波次/击杀");
            seen.Clear(); cleared++;
            if (!a.Won) Replay();
        } else if (a.BreakMs == 50) Replay();
    }
    Check(a.Won && b.Won && cleared == kinds.Length && saves == 2*cleared-1 && a.WallHp > a.MaxHp/2, "未轻松通关或超出 3000 步");
    NoCapture(a);
    report += $"{id} cat@{catSlot}: {a.TimeMs}ms, HP {a.WallHp}, gold {gold}, {kills} kills, {saves} restores; ";
    if (!cats) {
        Check(charges > 0 && slowedDash > 0 && reduced > 0 && reopened > 0 && resumed.Count > 0, "特殊机制样本不足");
        report += $"charges={charges}, slowedDashTicks={slowedDash}, reducedHits={reduced}, resumed={resumed.Count}, openHits={reopened}; ";
    }
    return a.TimeMs;
}
int left = Play("granary", 2), right = Play("granary", 3), gate = Play("gate", 3);
foreach (int total in new[] { left+gate, right+gate }) Check(total >= 140000 && total <= 175000, "合计时长 " + total);
return $"W0 replay OK; {report}totals {left+gate}/{right+gate}ms";
