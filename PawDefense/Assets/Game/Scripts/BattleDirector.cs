using System;
using UnityEngine;

namespace PawDefense
{
    public sealed partial class BattleDirector : MonoBehaviour
    {
        public TextAsset stageData;
        public Camera battleCamera;
        public Renderer meadow;
        internal float HalfLane => Stage.widthCm * .005f;
        public Font font;
        public Sprite panelSprite;
        public Texture2D blessingIcons;
        public AudioSource pop;
        public GameObject[] models;
        public Material paint, lightFx;
        public Transform[] defenders;
        public int SaleSlot { get; private set; } = -1;
        public bool CanManage => !AtHome && !Saving && !hud.Blocked && !Paused && !Finished && SaleSlot < 0 && !Sim.AwaitingChoice;
        public Rules Rules => content.rules;
        float nextPurchase;
        public BattleSim Sim { get; private set; }
        public bool Started { get; private set; }
        public bool Paused { get; private set; }
        public int Speed { get; private set; } = 1;
        public bool Finished => Sim.Won || Sim.Lost;
        public string StageName => Stage.name;
        public Rect Frame { get; private set; }
        Content content;
        BattleView view;
        BattleHud hud;
        float accumulator;
        Rect safe;
        int width, height;

        void Awake()
        {
            Application.targetFrameRate = 60;
            content = JsonUtility.FromJson<Content>(stageData.text);
            Stage = content.FindStage("granary");
            Sim = new BattleSim(content, Stage.id, 1, 2);
            view = new BattleView(this);
            hud = new BattleHud(this, 10);
            Layout();
            OpenBook();
        }

        void Layout()
        {
            safe = Screen.safeArea;
            width = Screen.width;
            height = Screen.height;
            if (width < 1 || height < 1) return;
            float w = Mathf.Min(safe.width, safe.height * 9 / 16f);
            Frame = new Rect(safe.center.x - w / 2, safe.y, w, safe.height);
            battleCamera.rect = new Rect(0, 0, 1, 1);
            FrameCamera(battleCamera, (float)width / height);
            hud.Resize();
        }

        public static void FrameCamera(Camera cam, float aspect)
        {
            // Frame the wall by width, not height: narrow phones must retain both end slots.
            cam.orthographic = false;
            cam.aspect = aspect;
            cam.transform.position = new Vector3(0, 14.3f, -15.5f);
            cam.transform.rotation = Quaternion.Euler(29f, 0, 0);
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(26.7f, Mathf.Min(aspect, 9f / 16));
            cam.farClipPlane = 115;
            cam.backgroundColor = new Color(.78f, .9f, .94f);
        }

        void ResetRound()
        {
            var sim = new BattleSim(content, Stage.id, UnityEngine.Random.Range(1, int.MaxValue), UnityEngine.Random.Range(1, int.MaxValue));
            Enter(sim, Guid.NewGuid().ToString("N"), 1, false);
        }

        void Enter(BattleSim sim, string id, int speed, bool started)
        {
            AtHome = false;
            runId = id;
            breakEdited = false;
            seen.Clear();
            Sim = sim;
            SaleSlot = -1;
            nextPurchase = 0;
            hud.CancelGesture();
            hud.Notify("");
            Sim.Shot += view.Shoot;
            Sim.Impact += view.Impact;
            Sim.Died += view.Defeat;
            accumulator = 0;
            Started = started;
            Paused = false;
            Speed = speed;
            FrameCamera(battleCamera, (float)Screen.width / Screen.height);
            hud.ShowBattle();
            view.Reset();
            view.Draw(0, Sim.TimeMs);
            hud.Refresh(true);
        }

        public void StartRound()
        {
            if (Started || !CanManage || hud.Holding) return;
            if (!Sim.ReadyToStart) { hud.Notify(Tutorial ? "请先完成布防提示" : "请先召唤一只萌宠"); return; }
            SaveBreak(() => {
                Started = true;
                hud.Notify("");
                hud.Refresh(true);
            });
        }

        public void Restart()
        {
            if (!AtHome && Sim.Lost && !Saving && !hud.Blocked && !Defending) ResetRound();
        }

        public void Summon() => Purchase(true);
        public void Upgrade() => Purchase(false);

        void Purchase(bool summon)
        {
            if (!CanManage || hud.Holding || Time.unscaledTime < nextPurchase) return;
            int cost = summon ? Sim.SummonCost : Sim.UpgradeCost;
            int slot = -1;
            var result = summon ? Sim.Summon(out slot) : Sim.Upgrade();
            if (result == BoardResult.Poor) { hud.Notify($"金币不足  ·  还差 {cost - Sim.Gold} 金"); return; }
            if (result == BoardResult.Full) { hud.Notify("位置已满，请合成或出售"); return; }
            if (result == BoardResult.MaxLevel) { hud.Notify("强化已满级"); return; }
            if (result != BoardResult.Ok) return;
            nextPurchase = Time.unscaledTime + .22f;
            BoardEdited();
            if (summon)
            {
                if (!Tutorial) seen.Add(Sim.PetAt(slot).id);
                view.SyncSlot(slot);
            }
            hud.Refresh(true);
            if (!Tutorial) hud.Notify(summon ? $"召唤成功  ·  {Sim.PetAt(slot).name}" : $"全队伤害 +{Sim.DamageBonusPermille / 10}%");
        }

        internal void Drop(int from, int to)
        {
            if (!CanManage || from == to || to < 0) return;
            bool merging = Sim.PetAt(to) != null;
            var result = Sim.Move(from, to);
            if (result != BoardResult.Ok)
            {
                hud.Notify(result == BoardResult.MaxStar ? "已达最高星级" : "仅同宠同星可以合成");
                return;
            }
            BoardEdited();
            view.SyncSlot(from);
            view.SyncSlot(to);
            hud.Refresh(true);
            string refund = Sim.MergeGold > 0 ? $"  +{Sim.MergeGold} 金" : "";
            hud.Notify(merging ? $"合成成功  ·  {Sim.PetAt(to).name} {Sim.StarAt(to)} 星{refund}" : "");
        }

        internal void AskSale(int index, Vector2 screen)
        {
            if (!CanManage || Sim.PetAt(index) == null || view.EnemyAt(screen)) return;
            if (Tutorial) { hud.Notify("教学伙伴不能出售"); return; }
            if (Sim.Occupied == 1) { hud.Notify("不能出售最后一只萌宠"); return; }
            SaleSlot = index;
            pop.Pause();
            hud.Notify("");
            hud.Refresh(true);
        }

        internal void CloseSale(bool confirm)
        {
            if (SaleSlot < 0) return;
            int index = SaleSlot;
            SaleSlot = -1;
            pop.UnPause();
            int price = Sim.SellPrice(index);
            if (confirm && Sim.Sell(index) == BoardResult.Ok)
            {
                BoardEdited();
                view.SyncSlot(index);
                hud.Notify($"出售成功  ·  +{price} 金");
            }
            hud.Refresh(true);
        }

        public void ToggleSpeed()
        {
            if (!CanManage || hud.Holding) return;
            int speed = 3 - Speed;
            void Apply() { Speed = speed; hud.Refresh(true); }
            if (!Started) { Apply(); return; }
            // Only the preference changes. Never serialize a partial wave's earnings.
            var run = breakEdited
                ? Sim.Capture(runId, speed)
                : JsonUtility.FromJson<RunCheckpoint>(JsonUtility.ToJson(Book.Run));
            run.speed = speed;
            Commit(run, () => { breakEdited = false; Apply(); });
        }

        internal void PickBlessing(int index)
        {
            if (!Started || Saving || hud.Blocked || Paused || !Sim.AwaitingChoice || index < 0 || index >= Sim.Choices.Count) return;
            var card = Sim.Choices[index];
            var proposal = BattleSim.Restore(content, Book.Run);
            if (!proposal.Choose(card.id)) return;
            Commit(proposal.Capture(runId, Speed), () => {
                Sim.Choose(card.id);
                hud.Refresh(true);
                hud.Notify($"获得祝福  ·  {card.name}");
            });
        }

        public void TogglePause()
        {
            if (!Started || Saving || hud.Blocked || Finished || SaleSlot >= 0 || Sim.AwaitingChoice) return;
            Paused = !Paused;
            if (Paused) pop.Pause(); else pop.UnPause();
            hud.Refresh(true);
        }

        void OnDestroy()
        {
            hud?.Dispose();
            view?.Dispose();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) hud?.CancelGesture();
        }

        void OnApplicationPause(bool background)
        {
            // The first foreground delta may include time spent suspended.
            if (backgrounded && !background) resumedFrame = Time.frameCount;
            backgrounded = background;
            if (hud == null) return;
            if (background && CanBrowse) FlushClock(null);
            if (!background || AtHome) return;
            if (Saving) pauseAfterSave = true;
            hud.CancelGesture();
            CloseSale(false);
            if (Started && !Paused) TogglePause();
        }

        void Update()
        {
            if (width != Screen.width || height != Screen.height || safe != Screen.safeArea) Layout();
            if (backgrounded) return;
            if (AtHome) { TickWorld(); return; }
            hud.TickBoard();
            if (!CanManage) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .2f) * Speed;
            if (Started)
            {
                accumulator += dt;
                while (accumulator >= .05f && !Finished && !Sim.AwaitingChoice)
                {
                    if (breakEdited && Sim.BreakMs == 50)
                    {
                        SaveBreak(() => hud.Refresh(true));
                        return;
                    }
                    bool fighting = Sim.BreakMs == 0;
                    Sim.Step();
                    accumulator -= .05f;
                    if (Finished || (fighting && Sim.BreakMs > 0))
                    {
                        EndWave();
                        return;
                    }
                }
                hud.Refresh(false);
            }
            view.Draw(dt, Sim.TimeMs + accumulator * 1000);
        }

        public Transform CreateModel(string kind, Transform parent, float size)
        {
            var prefab = Array.Find(models, p => p.name == kind);
            if (!prefab) prefab = Resources.Load<GameObject>("Prologue/" + kind);
            if (!prefab) throw new InvalidOperationException("Missing model: " + kind);
            var model = Instantiate(prefab, parent, false);
            model.name = kind;
            var renderer = model.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial = paint;
            var bounds = renderer.bounds;
            float scale = size / bounds.size.x;
            model.transform.localScale *= scale;
            model.transform.localPosition = (parent.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale;
            return model.transform;
        }
    }
}
