using System;
using System.Collections.Generic;

namespace PawDefense
{
    public enum BattleMode { Prologue = 1, Strategy = 2 }

    // Both the JSON lessons and generated world stages are read-only to the simulation.
    [Serializable]
    public class Content
    {
        public string contentVersion;
        public Rules rules;
        public PetDef[] pets;
        public EnemyDef[] enemies;
        public SkillDef[] skills;
        public StageDef[] prologue;
        [NonSerialized] Dictionary<string, StageDef> worldStages;

        public StageDef FindStage(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            int city = WorldData.City(id);
            StageDef match = null;
            if (prologue != null)
                foreach (var candidate in prologue)
                {
                    if (candidate == null || candidate.id != id) continue;
                    if (match != null || city != 0) throw new ArgumentException("Duplicate stage: " + id);
                    if (candidate.mode != BattleMode.Prologue) throw new ArgumentException("Wrong stage mode: " + id);
                    match = candidate;
                }
            if (city == 0) return match;
            if (worldStages == null) worldStages = new Dictionary<string, StageDef>();
            if (!worldStages.TryGetValue(id, out match))
            {
                match = WorldData.BuildStage(city, WorldData.Defense(id));
                worldStages.Add(id, match);
            }
            return match;
        }
    }

    [Serializable]
    public class Rules
    {
        public int slotCount, maxStar, startGold, summonCost, upgradeDamagePermille;
        public string firstPetId;
        public int[] starDamagePermille, sellGold, upgradeCosts;
    }

    [Serializable]
    public class PetDef
    {
        public string id, name, assetKey, attack;
        public int damage, intervalMs, rangeCm, radiusCm, slowPermille, slowMs;
    }

    [Serializable]
    public class EnemyDef
    {
        public string id, name;
        public int hp, speedCmSec, wallDamage, intervalMs, gold;
        public int abilityAtCm, chargeMs, dashMs, dashSpeedCmSec, shellMs, shellDamagePermille;

        // Retain the gate enemies' telegraphs and abilities, never enable drops on the shared definitions.
        internal EnemyDef ForStrategy(int city)
        {
            // Bamboo and Canyon are parallel routes, both accessible immediately after the locks.
            int rank = city <= 15 ? city - 1 : city - 6;
            var enemy = (EnemyDef)MemberwiseClone();
            // Eight gold per budget point: wave one gives 64 + 40, enough for the fourth summon.
            const int drop = 8;
            switch (id)
            {
                case "bean":
                    enemy.hp = 56 + 2 * rank;
                    enemy.speedCmSec = 100 + 2 * rank;
                    enemy.wallDamage = 12 + rank / 3;
                    enemy.gold = drop;
                    break;
                case "dart":
                    enemy.hp = hp + 3 * rank;
                    enemy.speedCmSec = 120 + 2 * rank;
                    enemy.wallDamage += rank / 3;
                    enemy.gold = drop * 2;
                    break;
                case "lid":
                    enemy.hp = 210 + 5 * rank;
                    enemy.speedCmSec = 95 + 2 * rank;
                    enemy.wallDamage += rank / 2;
                    enemy.gold = drop * 3;
                    break;
                default: throw new ArgumentException("Unknown strategy enemy: " + id);
            }
            return enemy;
        }
    }

    [Serializable]
    public class StageDef
    {
        public string id, name, prerequisiteId, mapKey;
        public BattleMode mode;
        public int wallMaxHp, widthCm, lengthCm, waveGold;
        public string[] petPool;
        public int[] choiceAfter;
        public WaveDef[] waves;
    }

    [Serializable]
    public class WaveDef
    {
        public int number;
        public SpawnGroup[] groups;
    }

    [Serializable]
    public class SpawnGroup
    {
        public string enemyId;
        public int count, startMs, intervalMs;
    }

    public class Mob
    {
        internal readonly EnemyDef Def;
        internal readonly int XCm;
        internal int ZCm, MoveRemainder, NextHitMs, SlowPermille, SlowUntilMs;

        public int Id { get; private set; }
        public int Hp { get; internal set; }
        public int MaxHp { get { return Def.hp; } }
        public string Kind { get { return Def.id; } }
        public float X { get { return XCm / 100f; } }
        public float Z { get { return ZCm / 100f; } }
        public bool Slowed { get { return SlowPermille > 0; } }

        // One activation per enemy. The state after movement governs impacts now and travel next tick.
        int abilityMs = -1;
        public bool Charging => abilityMs >= 0 && abilityMs < Def.chargeMs;
        public bool Dashing => abilityMs >= Def.chargeMs && abilityMs < Def.chargeMs + Def.dashMs;
        public bool Shelled => abilityMs >= 0 && abilityMs < Def.shellMs;

        internal void AdvanceAbility(int tickMs)
        {
            if (abilityMs >= 0) abilityMs += tickMs;
            else if (ZCm <= Def.abilityAtCm) abilityMs = 0;
        }

        internal Mob(int id, EnemyDef def, int xCm, int zCm)
        {
            Id = id;
            Def = def;
            Hp = def.hp;
            XCm = xCm;
            ZCm = zCm;
        }
    }

    public readonly struct Attack
    {
        public readonly int Slot, StartMs, ReleaseMs, ImpactMs, Damage, RadiusCm, SlowMs;
        public readonly bool Extra;
        public readonly Mob Target;
        public readonly PetDef Pet;
        readonly long scaledDamage;

        // Preserve fractional damage until the target's slow status is known at impact.
        internal int DamageWithMark(int permille) => (int)Math.Max(1L, scaledDamage * (1000L + permille) / 1000000000L);

        public Attack(int slot, PetDef pet, Mob target, int timeMs)
            : this(slot, pet, target, timeMs, pet.damage * 1000000L, pet.radiusCm, pet.slowMs, false) { }

        internal Attack(int slot, PetDef pet, Mob target, int timeMs, long damage, int radius, int slow, bool extra)
        {
            Slot = slot;
            scaledDamage = damage;
            Damage = (int)Math.Max(1L, damage / 1000000L);
            RadiusCm = radius;
            SlowMs = slow;
            Extra = extra;
            Pet = pet;
            Target = target;
            StartMs = timeMs;
            ReleaseMs = timeMs + (pet.attack == "arrow" ? 150 : pet.attack == "frost" ? 200 : 250);
            int dx = target.XCm - (slot - 3) * 120;
            double distance = Math.Sqrt(dx * dx + target.ZCm * target.ZCm);
            int travelTicks = (int)Math.Ceiling(distance / (pet.attack == "arrow" ? 115 : 100));
            ImpactMs = ReleaseMs + 50 * Math.Max(5, travelTicks);
        }
    }

    public enum BoardResult { Ok, Full, Poor, MaxLevel, LastPet, Invalid, Mismatch, MaxStar, Finished, Choosing }

    public partial class BattleSim
    {
        struct SlotRuntime
        {
            public PetDef Pet;
            public int Star, NextShotMs, NormalShots;
        }

        readonly List<Attack> pendingShots = new List<Attack>(14);
        public IReadOnlyList<Attack> Attacks => pendingShots;
        public event Action<Attack> Impact;
        const int TickMs = 50, IntermissionMs = 2000, SlotCount = 7;
        readonly StageDef stage;
        readonly Dictionary<string, EnemyDef> enemies = new Dictionary<string, EnemyDef>();
        readonly Rules rules;
        readonly PetDef firstPet;
        readonly PetDef[] petPool;
        readonly SlotRuntime[] board = new SlotRuntime[SlotCount];
        readonly int[] cursors;
        readonly int halfWidthCm;
        int waveMs, nextId, spawnState = 1, summonState;

        public int Occupied { get; private set; }
        public int UpgradeLevel { get; private set; }
        public int UpgradeCost => UpgradeLevel < rules.upgradeCosts.Length ? rules.upgradeCosts[UpgradeLevel] : 0;
        public int SummonCost => rules.summonCost;
        public int SummonCount { get; private set; }

        public string StageId => stage.id;
        public BattleMode Mode => stage.mode;

        // Both lessons require actual summons. The only variable is which cat receives the merge.
        static readonly int[] GranarySlots = { 2, 3 }, GateSlots = { 3, 2, 4 };
        readonly int[] tutorialSlots;
        public bool ReadyToStart
        {
            get
            {
                if (Mode != BattleMode.Prologue) return Occupied > 0;
                if (SummonCount != tutorialSlots.Length) return false;
                if (tutorialSlots == GranarySlots)
                    return MergeCount == 1 && Occupied == 1 && (StarAt(2) == 2 || StarAt(3) == 2);
                if (MergeCount != 0 || Occupied != GateSlots.Length) return false;
                for (int i = 0; i < GateSlots.Length; i++)
                    if (PetAt(GateSlots[i]) != petPool[i] || StarAt(GateSlots[i]) != 1) return false;
                return true;
            }
        }
        public int Wave { get; private set; }
        public int TotalWaves { get { return stage.waves.Length; } }
        public int WallHp { get; private set; }
        public int MaxHp { get { return stage.wallMaxHp; } }
        public int Gold { get; private set; }
        public int Kills { get; private set; }
        public int TimeMs { get; private set; }
        public int BreakMs { get; private set; }
        public bool Won { get; private set; }
        public bool Lost { get { return WallHp == 0; } }
        // Observe only. Callbacks run synchronously; do not edit the list or re-enter Step.
        public List<Mob> Mobs { get; private set; }
        public event Action<Attack> Shot;
        public event Action<Mob> Died;

        public BattleSim(Content content, int summonSeed, int choiceSeed = 2)
            : this(content, "granary", summonSeed, choiceSeed) { }

        public BattleSim(Content content, string stageId, int summonSeed, int choiceSeed)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (stageId == null) throw new ArgumentNullException(nameof(stageId));
            rules = content.rules;
            if (rules == null || rules.slotCount != SlotCount)
                throw new ArgumentException("Expected seven slots.", nameof(content));
            if (summonSeed < 1 || summonSeed == int.MaxValue)
                throw new ArgumentOutOfRangeException("summonSeed");
            summonState = summonSeed;
            if (rules.maxStar < 1 || rules.starDamagePermille == null || rules.starDamagePermille.Length != rules.maxStar ||
                rules.sellGold == null || rules.sellGold.Length != rules.maxStar || rules.upgradeCosts == null ||
                rules.summonCost < 0 || Array.Exists(rules.upgradeCosts, cost => cost < 0))
                throw new ArgumentException("Invalid board rules.", "content");

            var byId = new Dictionary<string, PetDef>();
            foreach (var pet in content.pets)
            {
                if (pet.attack != "arrow" && pet.attack != "splash" && pet.attack != "frost")
                    throw new ArgumentException("Unknown attack: " + pet.attack);
                byId.Add(pet.id, pet);
            }
            stage = content.FindStage(stageId) ?? throw new ArgumentException("Unknown stage: " + stageId, nameof(stageId));
            if (stage.waves == null || stage.waves.Length == 0 || stage.wallMaxHp <= 0)
                throw new ArgumentException("Invalid battle stage.", "content");
            if (stage.petPool == null || Array.IndexOf(stage.petPool, rules.firstPetId) < 0)
                throw new ArgumentException("First pet must be in the stage pool.", "content");
            petPool = new PetDef[stage.petPool.Length];
            for (int i = 0; i < petPool.Length; i++)
            {
                if (!byId.TryGetValue(stage.petPool[i], out petPool[i]))
                    throw new ArgumentException("Unknown pool pet: " + stage.petPool[i], "content");
            }
            firstPet = byId[rules.firstPetId];
            if (choiceSeed < 1 || choiceSeed == int.MaxValue) throw new ArgumentOutOfRangeException("choiceSeed");
            choiceState = choiceSeed;
            skills = content.skills ?? Array.Empty<SkillDef>();
            choiceAfter = stage.choiceAfter ?? Array.Empty<int>();
            ValidateSkills(byId);
            if (Mode == BattleMode.Prologue)
            {
                if (StageId == "granary" && petPool.Length == 1 && petPool[0].id == "cat" && rules.maxStar >= 2)
                    tutorialSlots = GranarySlots;
                else if (StageId == "gate" && petPool.Length == 3 && petPool[0].id == "cat" &&
                         petPool[1].id == "dog" && petPool[2].id == "fox")
                    tutorialSlots = GateSlots;
                else throw new ArgumentException("Invalid tutorial pool: " + StageId, nameof(content));
                if (TotalWaves != tutorialSlots.Length || ChoiceCount != 0 || stage.waveGold != 0 ||
                    rules.startGold < (long)SummonCost * tutorialSlots.Length)
                    throw new ArgumentException("Invalid tutorial rules: " + StageId, nameof(content));
            }

            int city = WorldData.City(stageId);
            foreach (var enemy in content.enemies)
            {
                if (Mode == BattleMode.Strategy && (enemy.id == "raiderFox" || enemy.id == "raiderDog")) continue;
                enemies.Add(enemy.id, Mode == BattleMode.Strategy ? enemy.ForStrategy(city) : enemy);
            }

            halfWidthCm = Math.Max(0, stage.widthCm / 2 - 50); // Keep half a metre clear at each edge.
            int maxGroups = 0, maxMobs = 0;
            for (int i = 0; i < TotalWaves; i++)
            {
                WaveDef wave = stage.waves[i];
                if (wave.number != i + 1) throw new ArgumentException("Nonconsecutive waves.");
                maxGroups = Math.Max(maxGroups, wave.groups.Length);
                int count = 0;
                foreach (var group in wave.groups)
                {
                    if (!enemies.ContainsKey(group.enemyId) || group.count < 1 || group.startMs < 0 ||
                        group.intervalMs < 0 || (group.intervalMs == 0 && group.count > 1))
                        throw new ArgumentException("Invalid spawn group in wave " + wave.number);
                    if (Mode == BattleMode.Prologue && enemies[group.enemyId].gold != 0)
                        throw new ArgumentException("Tutorial enemies must not drop gold.", nameof(content));
                    count += group.count;
                }
                maxMobs = Math.Max(maxMobs, count);
            }
            cursors = new int[maxGroups];
            Mobs = new List<Mob>(maxMobs);
            Wave = 1;
            WallHp = MaxHp;
            Gold = rules.startGold;
        }

        static bool ValidSlot(int slot) => slot >= 0 && slot < SlotCount;
        public PetDef PetAt(int slot) => ValidSlot(slot) ? board[slot].Pet : null;
        public int StarAt(int slot) => ValidSlot(slot) ? board[slot].Star : 0;

        public int SellPrice(int slot)
        {
            int star = StarAt(slot);
            return star == 0 ? 0 : rules.sellGold[star - 1];
        }

        public int DamageAt(int slot) => PetAt(slot) == null ? 0 : (int)Math.Max(1L, ScaledDamage(slot) / 1000000L);

        long ScaledDamage(int slot)
        {
            long scaled = (long)board[slot].Pet.damage * rules.starDamagePermille[board[slot].Star - 1];
            return scaled * (1000L + DamageBonusPermille);
        }

        // PM16807-v1; spawn and summon advance separate states.
        static int NextRandom(ref int state)
        {
            state = (int)((long)state * 16807 % 2147483647);
            return state;
        }

        PetDef DrawPet()
        {
            // Use whole sets of residues even when the pool size does not divide the period.
            const int period = 2147483646;
            int limit = period - period % petPool.Length;
            int value;
            do { value = NextRandom(ref summonState); } while (value > limit);
            return petPool[value % petPool.Length];
        }

        public BoardResult Summon(out int slot)
        {
            slot = -1;
            if (Won || Lost) return BoardResult.Finished;
            if (AwaitingChoice) return BoardResult.Choosing;
            if (Occupied == SlotCount || (Mode == BattleMode.Prologue && SummonCount >= tutorialSlots.Length))
                return BoardResult.Full;
            if (Gold < SummonCost) return BoardResult.Poor;

            PetDef pet;
            if (Mode == BattleMode.Prologue)
            {
                slot = tutorialSlots[SummonCount];
                pet = tutorialSlots == GranarySlots ? petPool[0] : petPool[SummonCount];
            }
            else
            {
                slot = 0;
                while (board[slot].Pet != null) slot++;
                pet = SummonCount == 0 ? firstPet : DrawPet();
            }
            board[slot] = new SlotRuntime { Pet = pet, Star = 1 };
            Gold -= SummonCost;
            SummonCount++;
            Occupied++;
            return BoardResult.Ok;
        }

        public BoardResult CanMove(int from, int to)
        {
            if (Won || Lost) return BoardResult.Finished;
            if (AwaitingChoice) return BoardResult.Choosing;
            if (from == to || PetAt(from) == null || !ValidSlot(to)) return BoardResult.Invalid;
            if (Mode == BattleMode.Prologue && (tutorialSlots != GranarySlots || MergeCount != 0 ||
                !((from == 2 && to == 3) || (from == 3 && to == 2)) || board[to].Pet == null))
                return BoardResult.Invalid;
            if (board[to].Pet == null) return BoardResult.Ok;
            if (board[from].Pet != board[to].Pet || board[from].Star != board[to].Star)
                return BoardResult.Mismatch;
            return board[to].Star >= rules.maxStar ? BoardResult.MaxStar : BoardResult.Ok;
        }

        public BoardResult Move(int from, int to)
        {
            BoardResult result = CanMove(from, to);
            if (result != BoardResult.Ok) return result;
            if (board[to].Pet == null)
                board[to] = board[from];
            else
            {
                // Neither parent can bypass its shot cooldown by merging.
                MergeCount++;
                Gold += MergeGold;
                board[to].Star++;
                board[to].NormalShots = 0;
                board[to].NextShotMs = Math.Max(board[from].NextShotMs, board[to].NextShotMs);
                Occupied--;
            }
            board[from] = default;
            return BoardResult.Ok;
        }

        public BoardResult Sell(int slot)
        {
            if (Won || Lost) return BoardResult.Finished;
            if (AwaitingChoice) return BoardResult.Choosing;
            if (Mode == BattleMode.Prologue || PetAt(slot) == null) return BoardResult.Invalid;
            if (Occupied == 1) return BoardResult.LastPet;
            Gold += SellPrice(slot);
            board[slot] = default;
            Occupied--;
            return BoardResult.Ok;
        }

        public BoardResult Upgrade()
        {
            if (Won || Lost) return BoardResult.Finished;
            if (AwaitingChoice) return BoardResult.Choosing;
            if (Mode == BattleMode.Prologue) return BoardResult.Invalid;
            if (UpgradeLevel == rules.upgradeCosts.Length) return BoardResult.MaxLevel;
            int cost = UpgradeCost;
            if (Gold < cost) return BoardResult.Poor;
            Gold -= cost;
            UpgradeLevel++;
            return BoardResult.Ok;
        }

        public void Step()
        {
            if (Won || Lost || AwaitingChoice) return;
            if (Mode == BattleMode.Prologue && !ReadyToStart) return;
            TimeMs += TickMs;
            if (BreakMs > 0)
            {
                BreakMs -= TickMs;
                if (BreakMs > 0) return;
                Wave++;
                waveMs = 0;
                Array.Clear(cursors, 0, cursors.Length);
                for (int i = 0; i < SlotCount; i++) board[i].NextShotMs = board[i].NormalShots = 0;
            }

            // Resolve wall attacks first: lethal wall damage wins ties with a final kill.
            AdvanceMobs();
            if (Lost) { pendingShots.Clear(); return; }
            for (int i = 0; i < pendingShots.Count;)
            {
                var attack = pendingShots[i];
                if (TimeMs < attack.ImpactMs) { i++; continue; }
                pendingShots.RemoveAt(i);
                Impact?.Invoke(attack);
                if (attack.Target.Hp > 0 || attack.Pet.attack == "splash")
                    Hit(attack);
            }
            bool pending = SpawnDue();
            for (int i = 0; i < SlotCount && Mobs.Count > 0; i++)
            {
                PetDef pet = board[i].Pet;
                if (pet == null || waveMs < board[i].NextShotMs) continue;
                int x = (i - 3) * 120;
                int radius = pet.attack == "splash" ? pet.radiusCm + blastBonus : 0;
                Mob target = FindTarget(x, pet, radius);
                if (target == null) continue;
                board[i].NextShotMs = waveMs + IntervalMs(pet);
                board[i].NormalShots++;
                Fire(i, target, radius, false);
                if (pet.attack == "arrow" && volleyEvery > 0 && board[i].NormalShots % volleyEvery == 0)
                    Fire(i, FindTarget(x, pet, radius) ?? target, radius, true);
            }
            waveMs += TickMs;
            if (pending || Mobs.Count != 0 || pendingShots.Count != 0) return;
            Gold += stage.waveGold;
            if (Wave == TotalWaves) Won = true;
            else
            {
                BreakMs = IntermissionMs;
                if (Array.IndexOf(choiceAfter, Wave) >= 0) OfferChoices();
            }
        }

        void Fire(int slot, Mob target, int radius, bool extra)
        {
            var pet = board[slot].Pet;
            int slow = pet.attack == "frost" ? pet.slowMs + frostBonus : 0;
            var attack = new Attack(slot, pet, target, TimeMs, ScaledDamage(slot), radius, slow, extra);
            pendingShots.Add(attack);
            Shot?.Invoke(attack);
        }

        bool SpawnDue()
        {
            bool pending = false;
            SpawnGroup[] groups = stage.waves[Wave - 1].groups;
            for (int i = 0; i < groups.Length; i++)
            {
                SpawnGroup g = groups[i];
                while (cursors[i] < g.count && g.startMs + (long)cursors[i] * g.intervalMs <= waveMs)
                {
                    int x = NextRandom(ref spawnState) % (2 * halfWidthCm + 1) - halfWidthCm;
                    Mobs.Add(new Mob(++nextId, enemies[g.enemyId], x, stage.lengthCm));
                    cursors[i]++;
                }
                if (cursors[i] < g.count) pending = true;
            }
            return pending;
        }

        void AdvanceMobs()
        {
            for (int i = 0; i < Mobs.Count; i++)
            {
                Mob mob = Mobs[i];
                EnemyDef def = mob.Def;
                if (mob.ZCm > 0)
                {
                    // Keep fractional centimetres across ticks and changes of speed.
                    int speed = def.speedCmSec;
                    if (def.abilityAtCm > 0)
                    {
                        if (mob.Charging || mob.Shelled) speed = 0;
                        else if (mob.Dashing) speed = def.dashSpeedCmSec;
                    }
                    long travel = (long)speed * TickMs * (1000 - mob.SlowPermille) + mob.MoveRemainder;
                    mob.MoveRemainder = (int)(travel % 1000000);
                    mob.ZCm = Math.Max(0, mob.ZCm - (int)(travel / 1000000));
                    if (def.abilityAtCm > 0) mob.AdvanceAbility(TickMs);
                }
                if (waveMs >= mob.SlowUntilMs) mob.SlowPermille = 0;
                if (mob.ZCm != 0 || waveMs < mob.NextHitMs) continue;
                WallHp = Math.Max(0, WallHp - def.wallDamage);
                mob.NextHitMs = waveMs + def.intervalMs;
                if (Lost) return;
            }
        }

        static bool InRange(Mob mob, int x, int z, int radius)
        {
            long dx = mob.XCm - x, dz = mob.ZCm - z;
            return dx * dx + dz * dz <= (long)radius * radius;
        }

        Mob FindTarget(int x, PetDef pet, int radius)
        {
            Mob best = null;
            int bestCount = 0;
            for (int i = 0; i < Mobs.Count; i++)
            {
                Mob m = Mobs[i];
                if (!InRange(m, x, 0, pet.rangeCm)) continue;
                // Reserve direct damage so the whole wall doesn't fire at a doomed target.
                int remaining = m.Hp;
                foreach (var shot in pendingShots)
                    if (shot.Target == m) remaining -= shot.Damage;
                if (remaining <= 0) continue;
                int count = 1;
                if (pet.attack == "splash")
                {
                    for (int j = 0; j < Mobs.Count; j++)
                        if (j != i && InRange(Mobs[j], m.XCm, m.ZCm, radius)) count++;
                }
                // Equal scores and wall distances keep the earlier (lower Id) insertion.
                if (count > bestCount || (count == bestCount && m.ZCm < best.ZCm))
                {
                    best = m;
                    bestCount = count;
                }
            }
            return best;
        }

        void Hit(Attack attack)
        {
            PetDef pet = attack.Pet;
            Mob target = attack.Target;
            bool splash = pet.attack == "splash";
            for (int i = Mobs.Count - 1; i >= 0; i--)
            {
                Mob m = Mobs[i];
                if (m != target && (!splash || !InRange(m, target.XCm, target.ZCm, attack.RadiusCm))) continue;
                int damage = m.Slowed && markBonus > 0 && HasPet(markPet) ? attack.DamageWithMark(markBonus) : attack.Damage;
                if (m.Shelled) damage = Math.Max(1, damage * m.Def.shellDamagePermille / 1000);
                m.Hp = Math.Max(0, m.Hp - damage);
                if (m.Hp == 0)
                {
                    Mobs.RemoveAt(i);
                    Kills++;
                    Gold += m.Def.gold;
                    if (Died != null) Died(m);
                }
                else if (pet.attack == "frost" && pet.slowPermille >= m.SlowPermille)
                {
                    m.SlowPermille = pet.slowPermille;
                    m.SlowUntilMs = waveMs + attack.SlowMs;
                }
                if (!splash) break;
            }
        }
    }
}
