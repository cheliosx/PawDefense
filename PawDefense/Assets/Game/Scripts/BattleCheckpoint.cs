using System;

namespace PawDefense
{
    [Serializable]
    public sealed class RunCheckpoint
    {
        public string runId, stageId, phase;
        public BattleMode mode;
        public int nextWave, wallHp, gold, upgradeLevel, speed, summonCount, mergeCount;
        public int timeMs, kills, breakMs;
        public SlotState[] slots;
        public string[] pickedSkillIds, pendingSkillIds;
        public RandomState random;
    }

    [Serializable]
    public sealed class SlotState
    {
        public string petId;
        public int star;
    }

    [Serializable]
    public sealed class RandomState
    {
        public string algorithm;
        public int summonState, choiceState, spawnState;
    }

    public partial class BattleSim
    {
        const string BeforeWave = "BeforeWave", AwaitChoice = "AwaitChoice", RandomAlgorithm = "PM16807-v1";

        static void ValidateRunInfo(string runId, int speed)
        {
            if (string.IsNullOrWhiteSpace(runId)) throw new ArgumentException("Missing run ID.", nameof(runId));
            if (speed != 1 && speed != 2) throw new ArgumentOutOfRangeException(nameof(speed));
        }

        public RunCheckpoint Capture(string runId, int speed)
        {
            ValidateRunInfo(runId, speed);
            bool opening = Wave == 1 && TimeMs == 0 && !AwaitingChoice;
            if (Won || Lost || (!opening && BreakMs <= 0) || Mobs.Count != 0 || pendingShots.Count != 0)
                throw new InvalidOperationException("Checkpoints require a wave boundary.");
            if (!ReadyToStart || Occupied == 0 || SummonCount - MergeCount < Occupied)
                throw new InvalidOperationException("A checkpoint requires a summoned lineup.");

            var slots = new SlotState[SlotCount];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = new SlotState { petId = board[i].Pet?.id ?? "", star = board[i].Star };
            return new RunCheckpoint
            {
                runId = runId, stageId = StageId, mode = Mode, phase = AwaitingChoice ? AwaitChoice : BeforeWave,
                nextWave = opening ? 1 : Wave + 1, wallHp = WallHp, gold = Gold, upgradeLevel = UpgradeLevel,
                speed = speed, summonCount = SummonCount, mergeCount = MergeCount,
                timeMs = TimeMs, kills = Kills, breakMs = BreakMs, slots = slots,
                pickedSkillIds = picked.ConvertAll(s => s.id).ToArray(),
                pendingSkillIds = choices.ConvertAll(s => s.id).ToArray(),
                random = new RandomState
                {
                    algorithm = RandomAlgorithm, summonState = this.summonState,
                    choiceState = this.choiceState, spawnState = this.spawnState
                }
            };
        }

        public static BattleSim Restore(Content content, RunCheckpoint run)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            ValidateRunInfo(run.runId, run.speed);
            var rng = run.random;
            if (rng == null || rng.algorithm != RandomAlgorithm || rng.spawnState < 1 || rng.spawnState == int.MaxValue)
                throw new ArgumentException("Invalid random state.", nameof(run));

            // The constructor validates the two draw states without consuming either stream.
            var sim = new BattleSim(content, run.stageId, rng.summonState, rng.choiceState);
            if (run.mode != sim.Mode) throw new ArgumentException("Stage mode mismatch.", nameof(run));
            sim.spawnState = rng.spawnState;
            sim.RestoreBoundary(run);
            sim.RestoreBoard(run);
            sim.RestoreBlessings(run);
            if (sim.Mode == BattleMode.Prologue)
            {
                // No sales, upgrades, drops, blessings or other sources of income in the lessons.
                if (!sim.ReadyToStart || sim.UpgradeLevel != 0 ||
                    sim.Gold != sim.rules.startGold - sim.SummonCount * sim.SummonCost)
                    throw new ArgumentException("Invalid tutorial lineup or economy.", nameof(run));
                int expected = 1;
                for (int i = 0; i < sim.Kills; i++) NextRandom(ref expected);
                if (expected != sim.spawnState) throw new ArgumentException("Invalid tutorial spawn state.", nameof(run));
            }
            return sim;
        }

        void RestoreBoundary(RunCheckpoint run)
        {
            if (run.nextWave < 1 || run.nextWave > TotalWaves ||
                (run.phase != BeforeWave && run.phase != AwaitChoice))
                throw new ArgumentException("Invalid wave or phase.", nameof(run));
            if (run.wallHp <= 0 || run.wallHp > MaxHp || run.gold < 0 ||
                run.upgradeLevel < 0 || run.upgradeLevel > rules.upgradeCosts.Length)
                throw new ArgumentException("Invalid wall HP, gold or upgrade level.", nameof(run));

            int cleared = run.nextWave - 1;
            if (cleared == 0)
            {
                if (run.phase != BeforeWave || run.timeMs != 0 || run.breakMs != 0 || run.wallHp != MaxHp)
                    throw new ArgumentException("Invalid opening checkpoint.", nameof(run));
            }
            else if (run.timeMs <= 0 || run.timeMs % TickMs != 0 || run.breakMs <= 0 ||
                     run.breakMs > IntermissionMs || run.breakMs % TickMs != 0 ||
                     (run.phase == AwaitChoice && run.breakMs != IntermissionMs))
                throw new ArgumentException("Invalid intermission clock.", nameof(run));

            long killed = 0;
            for (int i = 0; i < cleared; i++)
                foreach (var group in stage.waves[i].groups) killed += group.count;
            if (run.kills != killed) throw new ArgumentException("Kills do not match cleared waves.", nameof(run));

            // Keep the cleared wave until Step consumes the remaining break and resets wave-local state.
            Wave = Math.Max(1, cleared);
            TimeMs = run.timeMs;
            BreakMs = run.breakMs;
            Kills = nextId = run.kills;
            WallHp = run.wallHp;
            Gold = run.gold;
            UpgradeLevel = run.upgradeLevel;
        }

        void RestoreBoard(RunCheckpoint run)
        {
            if (run.slots == null || run.slots.Length != SlotCount || run.summonCount < 1 || run.mergeCount < 0)
                throw new ArgumentException("Invalid board or counters.", nameof(run));
            // Building a star-N pet from pairs takes at least N slots and 2^(N-1) summons.
            int maxStar = Math.Min(rules.maxStar, SlotCount);
            long requiredMerges = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                var slot = run.slots[i];
                if (slot == null || slot.petId == null) throw new ArgumentException("Missing slot " + i, nameof(run));
                if (slot.petId == "" && slot.star == 0) continue;
                var pet = Array.Find(petPool, p => p.id == slot.petId);
                if (pet == null || slot.star < 1 || slot.star > maxStar)
                    throw new ArgumentException("Invalid pet or star at slot " + i, nameof(run));
                board[i] = new SlotRuntime { Pet = pet, Star = slot.star };
                Occupied++;
                requiredMerges += (1L << (slot.star - 1)) - 1;
            }
            // Sold pets no longer occupy a slot but still count towards summons and merges.
            long sold = (long)run.summonCount - run.mergeCount - Occupied;
            long maxMergesPerSale = (1L << (maxStar - 1)) - 1;
            if (Occupied == 0 || sold < 0 || requiredMerges > run.mergeCount ||
                run.mergeCount > requiredMerges + sold * maxMergesPerSale)
                throw new ArgumentException("Inconsistent summon or merge counts.", nameof(run));
            SummonCount = run.summonCount;
            MergeCount = run.mergeCount;
        }

        void RestoreBlessings(RunCheckpoint run)
        {
            bool waiting = run.phase == AwaitChoice;
            int cleared = run.nextWave - 1;
            int due = 0;
            foreach (int wave in choiceAfter) if (wave <= cleared) due++;
            if ((waiting && Array.IndexOf(choiceAfter, cleared) < 0) ||
                run.pickedSkillIds == null || run.pickedSkillIds.Length != due - (waiting ? 1 : 0) ||
                run.pendingSkillIds == null || run.pendingSkillIds.Length != (waiting ? 3 : 0))
                throw new ArgumentException("Blessing counts do not match the phase.", nameof(run));

            foreach (string id in run.pickedSkillIds)
            {
                var skill = Array.Find(skills, s => s.id == id);
                // A previously required pet may since have been sold.
                if (skill == null || Stacks(skill) >= skill.maxStacks ||
                    (!string.IsNullOrEmpty(skill.requiresPet) && Array.IndexOf(stage.petPool, skill.requiresPet) < 0))
                    throw new ArgumentException("Invalid picked blessing: " + id, nameof(run));
                AddPicked(skill, grantInstant: false);
            }
            bool general = false;
            foreach (string id in run.pendingSkillIds)
            {
                var skill = Array.Find(skills, s => s.id == id);
                if (skill == null || choices.Contains(skill) || !CanOffer(skill))
                    throw new ArgumentException("Invalid pending blessing: " + id, nameof(run));
                general |= string.IsNullOrEmpty(skill.requiresPet);
                choices.Add(skill);
            }
            if (waiting && !general) throw new ArgumentException("Missing general blessing.", nameof(run));
        }
    }
}
