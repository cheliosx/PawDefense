using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace PawDefense
{
    [Serializable]
    public class Settings
    {
        public bool soundEnabled = true;
        public string quality = "low";
    }

    [Serializable]
    public class Profile
    {
        public WorldState world = new WorldState();
        public StoryBeat story = StoryBeat.Map;
        public string[] heroIds = { "aju" };
        public bool PrologueCleared => story >= StoryBeat.Hay;
        public string Tutorial => story == StoryBeat.Granary ? "granary" : story == StoryBeat.Gate ? "gate" : null;
        public string[] seenPetIds = Array.Empty<string>();
        public Settings settings = new Settings();
    }

    [Serializable]
    public class SaveEnvelope
    {
        public const int Schema = 3;
        public int schemaVersion = Schema;
        public string contentVersion, savedAtUtc;
        public long revision;
        public Profile profile;
        public bool hasRun;
        public RunCheckpoint run;
    }

    public interface ISaveStore
    {
        Task<string> Read(int slot);
        Task Write(int slot, string data);
    }

    public sealed class LocalStore : ISaveStore
    {
        readonly string root;
        public LocalStore(string directory) { root = directory; }
        string PathFor(int slot) => Path.Combine(root, slot == 0 ? "paw-A.json" : "paw-B.json");

        public async Task<string> Read(int slot)
        {
            try
            {
                using (var stream = new FileStream(PathFor(slot), FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true))
                using (var reader = new StreamReader(stream, Encoding.UTF8)) return await reader.ReadToEndAsync();
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public async Task Write(int slot, string data)
        {
            Directory.CreateDirectory(root);
            var bytes = Encoding.UTF8.GetBytes(data);
            using (var stream = new FileStream(PathFor(slot), FileMode.Create, FileAccess.Write, FileShare.None, 4096, true))
            {
                await stream.WriteAsync(bytes, 0, bytes.Length);
                await stream.FlushAsync();
            }
        }
    }

    public sealed class SaveBook
    {
        readonly Content content;
        readonly ISaveStore store;
        int active = -1;
        bool writing, loaded;
        public SaveEnvelope Current { get; private set; }
        public RunCheckpoint Run => Current.hasRun ? Current.run : null;
        public Profile Progress => Current.profile;
        public string Warning { get; private set; }

        public SaveBook(Content definitions, ISaveStore storage)
        {
            content = definitions;
            store = storage;
            Current = new SaveEnvelope { contentVersion = content.contentVersion, profile = new Profile() };
        }

        static bool Allowed(Profile profile, RunCheckpoint run)
        {
            if (run == null || string.IsNullOrWhiteSpace(run.stageId)) return false;
            if (run.mode == BattleMode.Prologue) return run.stageId == profile.Tutorial;
            if (run.mode != BattleMode.Strategy || profile.story != StoryBeat.Atlas) return false;
            int city = WorldData.City(run.stageId);
            if (city <= 1 || city > 30) return false;
            bool defense = WorldData.Defense(run.stageId);
            return run.stageId == WorldData.StageId(city, defense) &&
                (defense ? profile.world.alert == city && profile.world.Owns(city) : profile.world.CanAttack(city));
        }

        void Validate(SaveEnvelope save)
        {
            if (save == null || save.schemaVersion < 1 || string.IsNullOrEmpty(save.contentVersion))
                throw new InvalidDataException();
            if (save.schemaVersion != SaveEnvelope.Schema || save.contentVersion != content.contentVersion)
                throw new NotSupportedException("存档版本不兼容，已保留原文件");
            var profile = save.profile;
            if (save.revision < 1 || save.revision == long.MaxValue || !DateTime.TryParse(save.savedAtUtc, out _) ||
                profile?.world == null || profile.settings == null || profile.seenPetIds == null)
                throw new InvalidDataException();
            if (!Enum.IsDefined(typeof(StoryBeat), profile.story) || profile.heroIds == null ||
                profile.heroIds.Length != (profile.PrologueCleared ? 3 : 1) || profile.heroIds[0] != "aju" ||
                (profile.PrologueCleared && (profile.heroIds[1] != "huomiao" || profile.heroIds[2] != "shaozi")))
                throw new InvalidDataException();
            foreach (var id in profile.seenPetIds)
                if (!Array.Exists(content.pets, p => p.id == id)) throw new InvalidDataException();
            profile.world.Validate(profile.story == StoryBeat.Atlas);
            if (!save.hasRun)
            {
                // JsonUtility can materialize an empty inline object for a null reference.
                if (!string.IsNullOrEmpty(save.run?.runId)) throw new InvalidDataException();
                save.run = null;
                return;
            }
            if (!Allowed(profile, save.run)) throw new InvalidDataException();
            BattleSim.Restore(content, save.run);
        }

        public async Task Load()
        {
            if (writing || loaded) throw new InvalidOperationException();
            writing = true;
            try
            {
                bool damaged = false;
                int selected = -1;
                var best = Current;
                for (int i = 0; i < 2; i++)
                {
                    var raw = await store.Read(i);
                    if (raw == null) continue;
                    SaveEnvelope save;
                    try
                    {
                        save = JsonUtility.FromJson<SaveEnvelope>(raw);
                        Validate(save);
                    }
                    catch (NotSupportedException) { throw; }
                    catch (Exception) { damaged = true; continue; }
                    if (save.revision <= best.revision) continue;
                    best = save;
                    selected = i;
                }
                if (damaged && selected < 0) throw new InvalidDataException("存档已损坏，未覆盖原文件");
                Current = best;
                active = selected;
                if (damaged) Warning = "已从备用存档恢复";
                loaded = true;
            }
            finally { writing = false; }
        }

        public Task Create(long expected)
        {
            if (active != -1 || expected != 0) throw new InvalidOperationException();
            return Publish(expected, null);
        }

        public Task Advance(long expected, bool skip)
        {
            if (Run != null) throw new InvalidOperationException();
            var beat = Prologue.Next(Progress.story, skip);
            return Publish(expected, null, profile => {
                profile.story = beat;
                if (beat == StoryBeat.Atlas) profile.world.Open();
            });
        }

        public Task Recruit(long expected, int city, int breed)
        {
            if (Run != null || Progress.story != StoryBeat.Atlas) throw new InvalidOperationException();
            return Publish(expected, null, profile => profile.world.Recruit(city, breed));
        }

        public Task Elapse(long expected, int ms)
        {
            CheckRevision(expected);
            if (ms < 0) throw new ArgumentOutOfRangeException(nameof(ms));
            if (ms == 0 || Run != null || Progress.story != StoryBeat.Atlas || Progress.world.Count == 1)
                return Task.CompletedTask;
            return Publish(expected, null, profile => profile.world.Elapse(ms));
        }

        void CheckResult(string runId, BattleSim sim, BattleMode mode)
        {
            var run = Run;
            if (run == null || run.runId != runId || run.mode != mode || sim == null || sim.Mode != mode ||
                sim.StageId != run.stageId || sim.Won == sim.Lost || sim.TimeMs <= run.timeMs ||
                sim.Wave != run.nextWave || sim.TotalWaves != content.FindStage(run.stageId).waves.Length ||
                (sim.Won && sim.Wave != sim.TotalWaves)) throw new InvalidOperationException();
        }

        public Task Settle(long expected, string runId, BattleSim sim)
        {
            CheckResult(runId, sim, BattleMode.Prologue);
            if (!sim.Won) throw new InvalidOperationException();
            return Publish(expected, null, profile => {
                if (profile.story == StoryBeat.Granary) profile.story = StoryBeat.Haystack;
                else
                {
                    profile.story = StoryBeat.Hay;
                    profile.heroIds = new[] { "aju", "huomiao", "shaozi" };
                }
            });
        }

        public Task SettleWorld(long expected, string runId, BattleSim sim)
        {
            CheckResult(runId, sim, BattleMode.Strategy);
            string stage = Run.stageId;
            return Publish(expected, null, profile =>
                profile.world.Settle(WorldData.City(stage), WorldData.Defense(stage), sim.Won));
        }

        public Task Commit(long expected, RunCheckpoint next, IEnumerable<string> seen)
        {
            var run = Run;
            if (next == null)
            {
                if (run == null) throw new InvalidOperationException();
            }
            else if (!Allowed(Progress, next) || (run == null ? next.nextWave != 1 :
                next.runId != run.runId || next.stageId != run.stageId || next.mode != run.mode ||
                next.nextWave < run.nextWave || next.nextWave > run.nextWave + 1 || next.timeMs < run.timeMs))
                throw new InvalidOperationException();

            return Publish(expected, next, profile => {
                if (next == null && run.mode == BattleMode.Strategy && WorldData.Defense(run.stageId))
                    profile.world.Settle(WorldData.City(run.stageId), true, false);
                var pets = new List<string>(profile.seenPetIds);
                foreach (var id in seen) if (!pets.Contains(id)) pets.Add(id);
                profile.seenPetIds = pets.ToArray();
            });
        }

        void CheckRevision(long expected)
        {
            if (!loaded || writing || expected != Current.revision) throw new InvalidOperationException();
        }

        // Mutate only a detached candidate. Retrying a successful transition cannot consume a second revision.
        async Task Publish(long expected, RunCheckpoint next, Action<Profile> change = null)
        {
            CheckRevision(expected);
            writing = true;
            try
            {
                var candidate = JsonUtility.FromJson<SaveEnvelope>(JsonUtility.ToJson(Current));
                candidate.revision++;
                candidate.savedAtUtc = DateTime.UtcNow.ToString("o");
                candidate.hasRun = next != null;
                candidate.run = next;
                change?.Invoke(candidate.profile);
                Validate(candidate);
                string raw = JsonUtility.ToJson(candidate);
                int target = active == 0 ? 1 : 0;
                await store.Write(target, raw);
                string check = await store.Read(target);
                if (raw != check) throw new IOException("存档写入校验失败");
                var confirmed = JsonUtility.FromJson<SaveEnvelope>(check);
                Validate(confirmed);
                Current = confirmed;
                active = target;
                Warning = null;
            }
            finally { writing = false; }
        }
    }
}
