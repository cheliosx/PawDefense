using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace PawDefense
{
    public sealed partial class BattleDirector
    {
        internal Content Data => content;
        internal StageDef Stage { get; private set; }
        internal bool Tutorial => Stage.mode == BattleMode.Prologue;
        internal bool Defending => !Tutorial && WorldData.Defense(Stage.id);
        internal SaveBook Book { get; private set; }
        internal WorldState World => Book.Progress.world;
        internal int Slot { get; private set; }
        internal int City { get; private set; }
        internal int SecondsLeft => Mathf.Max(0, Mathf.CeilToInt((World.remainingMs - pendingMs) / 1000));
        internal int Earned { get; private set; }
        public bool AtHome { get; private set; } = true;
        public bool Saving { get; private set; }
        readonly HashSet<string> seen = new HashSet<string>();
        readonly SaveBook[] books = new SaveBook[3];
        string runId;
        bool breakEdited, backgrounded, pauseAfterSave;
        float pendingMs;
        int resumedFrame = -1;

        async void OpenBook()
        {
            Saving = true;
            hud.SetBusy(true);
            for (int i = 0; i < books.Length; i++)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                ISaveStore store = new WebStore(i);
#else
                ISaveStore store = new LocalStore(Path.Combine(Application.persistentDataPath, "PawDefense", content.contentVersion, "slot-" + (i + 1)));
#endif
                var book = new SaveBook(content, store);
                try { await book.Load(); books[i] = book; }
                catch (Exception) { books[i] = null; }
                if (!this) return;
            }
            Saving = false;
            hud.SetBusy(false);
            hud.ShowHome(books);
        }

        internal void SelectBook(int index)
        {
            if (Saving || hud.Blocked || Book != null || index < 0 || index >= books.Length) return;
            var book = books[index];
            if (book == null) return;
            void Open()
            {
                Slot = index + 1;
                Book = book;
                pendingMs = 0;
                ShowMap(true);
                if (Book.Warning != null) hud.Dialog("存档提示", Book.Warning, "知道了", null, false);
            }
            if (book.Current.revision > 0) Open();
            else _ = Save(() => book.Create(0), Open);
        }

        internal void TitleScreen()
        {
            if (!CanBrowse) return;
            FlushClock(() => {
                Book = null;
                City = Slot = 0;
                pendingMs = 0;
                hud.ShowHome(books);
            });
        }

        bool CanBrowse => AtHome && Book != null && !Saving && !hud.Blocked;
        internal int RunCity => Book.Run == null ? 0 : Book.Run.mode == BattleMode.Prologue ? 1 : WorldData.City(Book.Run.stageId);

        void TickWorld()
        {
            if (!AtHome || Book == null || backgrounded) return;
            if (!Saving && !hud.Blocked) hud.TickStory();
            if (Book.Run != null || World.Count < 2) return;
            if (!Saving && !hud.Blocked)
            {
                if (Time.frameCount != resumedFrame) pendingMs += Time.unscaledDeltaTime * 1000;
                if (pendingMs >= World.remainingMs || pendingMs >= 5000) FlushClock(null);
            }
            hud.TickClock();
        }

        // Clock advances only while this save's world is open. Switching slots flushes the fraction since the last checkpoint.
        void FlushClock(Action done)
        {
            int ms = Mathf.FloorToInt(pendingMs);
            if (ms == 0 || Book.Run != null || World.Count < 2) { done?.Invoke(); return; }
            int previous = World.alert;
            long revision = Book.Current.revision;
            _ = Save(() => Book.Elapse(revision, ms), () => {
                pendingMs -= ms;
                if (World.alert != previous) hud.WorldChanged(previous);
                done?.Invoke();
            }, ms >= World.remainingMs || done != null);
        }

        void LeaveBattle()
        {
            AtHome = true;
            Started = Paused = false;
            hud.CancelGesture();
            pop.Stop();
            view.Reset();
        }

        void ShowMap(bool reset = false)
        {
            if (!AtHome) LeaveBattle();
            City = 0;
            hud.ShowWorld(reset);
        }

        internal void LeaveTown()
        {
            if (CanBrowse) ShowMap();
        }

        internal void Visit(int city)
        {
            if (!CanBrowse || city < 1 || city > 30) return;
            City = city;
            hud.ShowTown();
        }

        internal void Journey()
        {
            if (!CanBrowse || City != 1 || Book.Run != null) return;
            var p = Book.Progress;
            if (p.Tutorial != null)
            {
                Stage = content.FindStage(p.Tutorial);
                ResetRound();
            }
            else hud.ShowStory(p.story);
        }

        internal void AdvanceStory(bool skip)
        {
            if (!CanBrowse || City != 1 || Book.Run != null || Book.Progress.Tutorial != null || Book.Progress.story == StoryBeat.Atlas) return;
            long revision = Book.Current.revision;
            _ = Save(() => Book.Advance(revision, skip), Journey);
        }

        internal void Recruit(int breed)
        {
            if (!CanBrowse || City == 0 || Book.Run != null || !World.Owns(City) || Book.Progress.story != StoryBeat.Atlas) return;
            int city = City;
            if (World.gold < WorldData.Price(breed)) { hud.Dialog("金币不足", "赢得攻城或守城战，可以获得金币。", "知道了", null, false); return; }
            long revision = Book.Current.revision;
            _ = Save(() => Book.Recruit(revision, city, breed), () => hud.ShowTown(WorldData.Breed(breed) + "加入队伍！"));
        }

        internal void Challenge()
        {
            if (!CanBrowse || City < 2 || Book.Run != null || Book.Progress.story != StoryBeat.Atlas) return;
            bool defense = City == World.alert;
            if (!defense && (World.alert != 0 || !World.CanAttack(City))) return;
            FlushClock(() => {
                if (defense ? World.alert != City : World.alert != 0 || !World.CanAttack(City)) return;
                Stage = content.FindStage(WorldData.StageId(City, defense));
                ResetRound();
            });
        }

        async Task Save(Func<Task> operation, Action done, bool blockInput = true)
        {
            if (Saving) return;
            Saving = true;
            if (blockInput) hud.SetBusy(true);
            try { await operation(); }
            catch (Exception e)
            {
                if (!this) return;
                Saving = false;
                hud.SetBusy(false);
                pop.Pause();
                string message = e is NotSupportedException || e is InvalidDataException ? e.Message : "读写失败，请检查可用空间后重试";
                hud.Dialog("本地存档", message, "重试", () => _ = Save(operation, done), false);
                return;
            }
            if (!this) return;
            Saving = false;
            hud.SetBusy(false);
            done();
            if ((backgrounded || pauseAfterSave) && Started && !Paused && !Finished && !Sim.AwaitingChoice) TogglePause();
            pauseAfterSave = false;
            if (CanManage) pop.UnPause();
        }

        void Commit(RunCheckpoint next, Action done)
        {
            long revision = Book.Current.revision;
            _ = Save(() => Book.Commit(revision, next, seen), done);
        }

        internal void ContinueRun()
        {
            if (!CanBrowse || Book.Run == null) return;
            var run = Book.Run;
            City = RunCity;
            Stage = content.FindStage(run.stageId);
            Enter(BattleSim.Restore(content, run), run.runId, run.speed, true);
        }

        internal void ReturnHome()
        {
            if (AtHome || Saving || hud.Blocked || SaleSlot >= 0) return;
            void Back() => ShowMap();
            if (Finished || Sim.AwaitingChoice) { Back(); return; }
            if (!Started)
            {
                hud.CancelGesture();
                hud.Dialog("返回地图？", Defending ? "取消布防后，应战倒计时继续。" : "尚未开战，本次布防不会保留", "返回地图", Back);
                return;
            }
            if (!Paused) return;
            int wave = Book.Run.nextWave;
            string notice = Sim.BreakMs > 0 ? $"继续时从第 {wave} 波开始" : $"继续时从第 {wave} 波开始重打\n本波内的金币和阵容变动不会保留";
            hud.Dialog("保存并返回？", notice, "保存返回", () => {
                if (breakEdited) SaveBreak(Back);
                else Commit(Book.Run, Back);
            });
        }

        internal void Abandon()
        {
            if (AtHome || Saving || !Paused || hud.Blocked) return;
            hud.Dialog("放弃本局？", Defending ? "撤退后，这座城将被怪物占领。" : "放弃本局战斗，不会清除其他进度。", "确认放弃", () => Commit(null, () => ShowMap()));
        }

        internal void NextStage()
        {
            if (AtHome || Saving || hud.Blocked || !Sim.Won || Book.Run != null) return;
            LeaveBattle();
            if (Tutorial) Journey();
            else hud.ShowTown();
        }

        void SaveBreak(Action done)
        {
            var run = Sim.Capture(runId, Speed);
            Commit(run, () => { breakEdited = false; done(); });
        }

        void BoardEdited()
        {
            if (Sim.BreakMs > 0) breakEdited = true;
        }

        void EndWave()
        {
            accumulator = 0;
            view.Draw(0, Sim.TimeMs);
            hud.CancelGesture();
            hud.Notify("");
            if (Sim.AwaitingChoice || Finished) pop.Pause();
            if (!Finished) { SaveBreak(() => hud.Refresh(true)); return; }
            long revision = Book.Current.revision;
            int gold = World.gold;
            Task Settle() => !Tutorial ? Book.SettleWorld(revision, runId, Sim) : Sim.Won ?
                Book.Settle(revision, runId, Sim) : Book.Commit(revision, null, seen);
            _ = Save(Settle, () => { Earned = World.gold - gold; hud.Refresh(true); });
        }
    }
}
