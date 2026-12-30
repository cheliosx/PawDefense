var json = System.IO.File.ReadAllText(UnityEngine.Application.dataPath + "/Game/Configs/first-stage.json");
string scenario = "", seeds = "";
System.Action<bool,string> check = (ok, why) => { if (!ok) throw new System.Exception(scenario + ": " + why); };
System.Action<PawDefense.BattleSim,System.Func<bool>> until = (b, done) => {
    for (int i = 0; i < 200 && !done(); i++) b.Step();
    check(done(), $"timeout wave={b.Wave} ms={b.TimeMs}");
};
// One 1-HP puff per pick, then a durable target. Keep all nine skills and sample eight matching seeds.
System.Func<string,string,int,PawDefense.BattleSim> run = (pet, path, hit) => {
    var c = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(json);
    var ids = path.Split(' '); var stage = c.stages[0]; c.rules.firstPetId = pet;
    stage.lengthCm = 400; stage.widthCm = pet == "fox" ? 1098 : 100;
    var puff = System.Array.Find(c.enemies, e => e.id == "puff"); puff.hp = 1;
    if (hit > 0) { puff.speedCmSec = 2000; puff.wallDamage = hit; }
    System.Array.Find(c.pets, p => p.id == "rabbit").intervalMs = path == "long_frost" ? 2600 : 400;
    System.Array.Resize(ref stage.waves, ids.Length + 1); stage.choiceAfter = new int[ids.Length];
    for (int i = 0; i < ids.Length; i++) {
        stage.choiceAfter[i] = i + 1;
        stage.waves[i].groups = new[] { new PawDefense.SpawnGroup { enemyId = "puff", count = 1 } };
    }
    var g = new PawDefense.SpawnGroup { enemyId = "guard", count = 1 };
    stage.waves[ids.Length].groups = pet == "fox" ? new[] { g, g, g } : new[] { g };
    int matches = 0;
    for (int seed = 1; seed <= 1024; seed++) {
        scenario = $"{path} hit={hit} seed={seed}";
        var b = new PawDefense.BattleSim(c, 3, seed);
        check(b.Summon(out int slot) == PawDefense.BoardResult.Ok && b.Move(slot, 3) == PawDefense.BoardResult.Ok, "setup");
        for (int i = 0; i < ids.Length; i++) {
            until(b, () => b.AwaitingChoice);
            var seen = new System.Collections.Generic.HashSet<string>(); bool general = false;
            foreach (var card in b.Choices) {
                bool any = System.String.IsNullOrEmpty(card.requiresPet); general |= any;
                int stacks = 0; foreach (var old in b.Picked) if (old.id == card.id) stacks++;
                check(seen.Add(card.id) && (any || card.requiresPet == pet) && stacks < card.maxStacks &&
                    (card.id != "repair" || b.WallHp < b.MaxHp), "illegal offer " + card.id);
            }
            check(seen.Count == 3 && general, "three choices / general");
            string id = ids[i]; if (!seen.Contains(id)) break;
            int gold = b.Gold, hp = b.WallHp;
            check(hp == b.MaxHp - hit && b.Choose(id) && !b.AwaitingChoice && !b.Choose(id), "choose once " + id);
            check(b.Picked.Count == i + 1 && b.Picked[i].id == id && b.Choices.Count == 0, "history " + id);
            check(b.Gold == gold + (id == "cash" ? 120 : 0) && b.WallHp == System.Math.Min(b.MaxHp, hp + (id == "repair" ? 250 : 0)), "instant " + id);
            if (pet == "cat" && id == "team_power") check(b.DamageAt(3) == 22 + i * 2, "power stack");
        }
        if (b.Picked.Count == ids.Length && ++matches == 8) { seeds += " " + seed; return b; }
    }
    throw new System.Exception(scenario + " insufficient matches: " + matches);
};
System.Func<PawDefense.BattleSim,PawDefense.Attack> first = b => { until(b, () => b.Attacks.Count > 0); return b.Attacks[0]; };
System.Action<PawDefense.BattleSim,int> to = (b, ms) => until(b, () => b.TimeMs == ms);

run("cat", "repair", 300); run("cat", "repair", 15);
var cat = run("cat", "team_power team_power team_power merge_bonus cash", 0);
check(cat.Summon(out int src) == PawDefense.BoardResult.Ok, "second cat"); // summon seed 3 draws cat
int coins = cat.Gold;
check(cat.Move(src, 1) == PawDefense.BoardResult.Ok && cat.Move(1, 1) != PawDefense.BoardResult.Ok && cat.Gold == coins && cat.MergeCount == 0, "non-merge");
check(cat.Move(1, 3) == PawDefense.BoardResult.Ok && cat.Gold == coins + 30 && cat.MergeCount == 1 && cat.StarAt(3) == 2, "merge once");
check(cat.Upgrade() == PawDefense.BoardResult.Ok && cat.DamageAt(3) == 63, "20 x 2.2 x 1.45");
var power = first(cat); to(cat, power.ImpactMs);
check(power.Damage == 63 && power.Target.Hp == 950 - 63, "power impact");

var fast = run("cat", "cat_volley haste", 0);
var normal = new System.Collections.Generic.List<int>(); var extra = new System.Collections.Generic.List<int>();
fast.Shot += a => (a.Extra ? extra : normal).Add(a.StartMs);
var arrow = first(fast); to(fast, arrow.ImpactMs + 5 * 550);
check(normal.Count == 6 && extra.Count == 2 && extra[0] == normal[2] && extra[1] == normal[5] && arrow.Target.Hp == 950 - 8 * 20, "volley 3/6 only");
for (int i = 1; i < 6; i++) check(normal[i] - normal[i-1] == 550, "haste tick ceiling");

// Spawn stream draws 2..4 modulo 999: x = -492, -152, +88 cm. Only the last pair fits 240 (not 180).
var fox = run("fox", "fox_blast", 0); var fire = first(fox);
check(fire.RadiusCm == 240 && fire.Target == fox.Mobs[1], "blast targeting");
to(fox, fire.ImpactMs);
check(fox.Mobs[0].Hp == 950 && fox.Mobs[1].Hp == 926 && fox.Mobs[2].Hp == 926, "blast coverage");

var cold = run("rabbit", "long_frost", 0); var ice = first(cold);
to(cold, ice.ImpactMs + 1950); check(ice.SlowMs == 2000 && ice.Target.Slowed, "extended frost");
cold.Step(); check(!ice.Target.Slowed, "frost expires at 2000");
// Both lock before first impact. Only the second hits a slowed target; round 12 x 1.2 x 1.25 once.
var mark = run("rabbit", "ice_mark team_power team_power", 0); var one = first(mark);
to(mark, one.StartMs + 400);
check(mark.Attacks.Count == 2 && !one.Target.Slowed && one.Damage == 14 && mark.Attacks[1].Damage == 14, "pre-impact snapshots");
to(mark, one.ImpactMs); check(one.Target.Hp == 950 - 14 && one.Target.Slowed, "no self-mark");
to(mark, one.ImpactMs + 400); check(one.Target.Hp == 950 - 14 - 18, "mark on impact");
return "M3 effects 9/9 OK; choice seeds:" + seeds;
