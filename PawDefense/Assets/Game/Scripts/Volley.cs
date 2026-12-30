using UnityEngine;

namespace PawDefense
{
    // A shot can still be airborne when the next wind-up starts.
    sealed class Volley
    {
        sealed class Bolt
        {
            public string kind;
            public Attack shot;
            public Transform root;
            public LineRenderer trail;
            public Vector3 start;
            public float lift;
        }

        readonly BattleDirector game;
        readonly Transform parent;
        readonly System.Collections.Generic.List<Bolt> bolts = new System.Collections.Generic.List<Bolt>(14);
        readonly float[] arrival = new float[7];
        readonly bool[] running = new bool[7];
        AudioClip signal;
        bool loadedSignal;
        float nextSignal, nextPop;
        readonly Attack[] poses = new Attack[7];
        readonly Renderer[] pets = new Renderer[7];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        static readonly int Pose = Shader.PropertyToID("_Pose");

        public Volley(BattleDirector owner, Transform effects)
        {
            game = owner;
            parent = effects;
        }

        public bool RunningIn(int index) => running[index];

        public void Bind(int index, Renderer body, float clock, bool join)
        {
            poses[index] = default;
            pets[index] = body;
            // Restored tutorial slots are already standing on the rampart.
            arrival[index] = game.Started && game.Tutorial ? clock - .32f : clock;
            running[index] = join;
            if (body) body.SetPropertyBlock(null);
            if (join) RunIn(index, 0);
        }

        public void Clear()
        {
            nextSignal = nextPop = 0;
            System.Array.Clear(poses, 0, poses.Length);
            System.Array.Clear(running, 0, running.Length);
            foreach (var bolt in bolts) Release(bolt);
        }

        static void Release(Bolt bolt)
        {
            bolt.shot = default;
            bolt.root.gameObject.SetActive(false);
        }

        // The director pauses/stops this same source for menus, backgrounding and exits.
        // Never replace its classic clip or use Play(), which would cut the whistle short.
        public void Pop(float clock, float pitch, float gain)
        {
            if (clock < nextPop || game.Paused || game.AtHome || !game.pop.clip) return;
            game.pop.pitch = pitch;
            game.pop.PlayOneShot(game.pop.clip, gain);
            nextPop = clock + .11f * game.Speed;
        }

        void Whistle(float clock)
        {
            if (clock < nextSignal || game.Paused || game.AtHome) return;
            if (!loadedSignal)
            {
                signal = Resources.Load<AudioClip>("Prologue/Signal");
                loadedSignal = true;
            }
            if (!signal) return;
            game.pop.pitch = 1;
            game.pop.PlayOneShot(signal, .66f);
            nextSignal = clock + .26f * game.Speed;
        }

        public void Aim(Attack shot)
        {
            poses[shot.Slot] = shot;
            string kind = shot.Pet.id == "dog" ? "whistle" : shot.Pet.attack == "frost" ? "ice" : shot.Pet.attack == "splash" ? "fire" : "arrow";
            Bolt bolt = null;
            foreach (var candidate in bolts)
            {
                if (candidate.kind != kind || candidate.shot.ImpactMs > shot.StartMs) continue;
                Release(candidate);
                bolt = candidate;
                break;
            }
            if (bolt == null)
            {
                bolt = Make(kind, BattleView.TintFor(shot));
                bolts.Add(bolt);
            }
            bolt.shot = shot;
            // Keep the original origin even if the slot changes before release.
            bolt.start = LaunchPoint(shot);
        }

        void RunIn(int index, float age)
        {
            var pet = game.defenders[index];
            float side = index - 3;
            float run = Mathf.Clamp01(age / .72f);
            float vault = Mathf.Clamp01((age - .72f) / .38f);
            float turn = Mathf.SmoothStep(0, 1, vault);
            float beat = age * 21;
            float leap = Mathf.Sin(vault * Mathf.PI);
            float y = Mathf.Lerp(.015f, .65f, vault) + leap * .89f + .15f * Mathf.Abs(Mathf.Sin(beat)) * (1 - turn);
            float x = side * (1.2f + 2.17f * (1 - run) + .33f * (1 - vault));
            pet.localPosition = new Vector3(x, y, 5.48f * (1 - run) + 1.49f * (1 - vault));
            pet.localRotation = Quaternion.Euler(8 * (1 - turn) - 19 * leap,
                side * Mathf.Lerp(21, 180, turn), 8 * Mathf.Cos(beat) * (1 - turn));
            properties.SetVector(Pose, new Vector4(.18f * Mathf.Sin(beat), .08f * leap, .42f * Mathf.Cos(beat), 0));
            pets[index].SetPropertyBlock(properties);
        }

        void PosePet(int index, float clock, float ms)
        {
            Transform pet = game.defenders[index];
            if (!pet.gameObject.activeSelf) return;
            var shot = poses[index];
            if (running[index])
            {
                float age = clock - arrival[index];
                if (age < 1.1f && shot.Target == null) { RunIn(index, age); return; }
                running[index] = false;
            }
            float cycle = clock * 3.8f + index * 1.87f;
            float draw = 0, snap = 0, settle = 0, yaw = 0;
            string id = game.Sim.PetAt(index).id;
            bool archer = id == "cat";
            bool ice = id == "dog";
            if (shot.Target != null)
            {
                float t = (ms - shot.ReleaseMs) / 1000f;
                float wind = Mathf.SmoothStep(0, 1, (ms - shot.StartMs) / (shot.ReleaseMs - shot.StartMs));
                draw = wind * (1 - Mathf.SmoothStep(0, 1, t / .09f));
                snap = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .22f));
                settle = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .17f) / .19f));
                float aim = Mathf.Atan2(shot.Target.X - pet.position.x, shot.Target.Z + .95f) * Mathf.Rad2Deg;
                yaw = Mathf.Clamp(aim, -55, 55) * wind * (1 - Mathf.SmoothStep(0, 1, (t - .16f) / .27f));
            }
            float breath = Mathf.Sin(cycle);
            float stretch = .023f * breath - .12f * draw + .12f * snap - .05f * settle;
            float hop = (ice ? .28f : archer ? .06f : .15f) * snap;
            hop += .29f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((clock - arrival[index]) / .32f));
            pet.localPosition = new Vector3((index - 3) * 1.2f, .65f + hop, -.1f * draw + (archer ? -.08f : .11f) * snap);
            pet.localScale = new Vector3(1 - stretch * .45f, 1 + stretch, 1 - stretch * .45f);
            float lean = (archer ? 9 : 14) * draw - 15 * snap + 4 * settle;
            pet.localRotation = Quaternion.Euler(lean, 180 + yaw + (archer ? -20 : 12) * draw, 2 * breath + (ice ? -9 : 7) * snap);
            properties.SetVector(Pose, new Vector4((archer ? .47f : .72f) * draw - .62f * snap,
                .055f * breath + .16f * draw - .13f * snap, .29f * Mathf.Sin(cycle * 1.35f) + .45f * snap, archer ? draw : 0));
            pets[index].SetPropertyBlock(properties);
        }

        Vector3 LaunchPoint(Attack shot)
        {
            var body = pets[shot.Slot];
            body.GetPropertyBlock(properties);
            Vector4 pose = properties.GetVector(Pose);
            if (shot.Pet.id == "dog")
            {
                var neck = new Vector3(0, .55f, 0);
                var mouth = new Vector3(0, .685f, -.418f);
                return body.transform.TransformPoint(neck + Quaternion.AngleAxis(pose.y * Mathf.Rad2Deg, Vector3.right) * (mouth - neck));
            }
            string attack = shot.Pet.attack;
            float angle = pose.x;
            // Mesh-space tips follow the same shoulder pivot as ForestToon.Pose.
            var tip = attack == "arrow" ? new Vector3(-.822f, .63f, -.375f) :
                attack == "frost" ? new Vector3(-.563f, 1.181f, -.295f) : new Vector3(.579f, 1.217f, -.295f);
            var pivot = new Vector3(0, .44f, -.05f);
            return body.transform.TransformPoint(pivot + Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.right) * (tip - pivot));
        }

        Bolt Make(string kind, Color tint)
        {
            var pivot = new GameObject(kind + " projectile").transform;
            pivot.SetParent(parent, false);
            var model = game.CreateModel(kind, pivot, kind == "arrow" ? .34f : kind == "ice" ? .43f : .52f);
            var body = model.GetComponentInChildren<MeshRenderer>();
            model.localPosition -= Vector3.up * body.bounds.extents.y;
            properties.Clear();
            properties.SetColor("_Tint", kind == "whistle" ? new Color(.82f, 2.15f, 1.7f) :
                kind == "fire" ? new Color(3f, 2.4f, 1) : new Color(1.65f, 1.6f, 1.6f));
            body.SetPropertyBlock(properties);
            properties.Clear();
            var line = pivot.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = game.lightFx;
            line.positionCount = 12;
            line.startWidth = .012f;
            line.endWidth = kind == "arrow" ? .14f : .25f;
            if (kind == "arrow") tint = new Color(1, .38f, .045f);
            line.startColor = new Color(tint.r, tint.g, tint.b, 0);
            line.endColor = tint;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pivot.gameObject.SetActive(false);
            return new Bolt { kind = kind, root = pivot, trail = line };
        }

        static Vector3 Point(Bolt b, Vector3 end, float t) => Vector3.LerpUnclamped(b.start, end, t)
            + Vector3.up * (4 * b.lift * t * (1 - t));

        public void Draw(float clock, float ms)
        {
            for (int i = 0; i < pets.Length; i++) PosePet(i, clock, ms);
            foreach (var b in bolts)
            {
                var shot = b.shot;
                if (shot.Target == null) continue;
                if (ms >= shot.ImpactMs || game.Finished) { Release(b); continue; }
                if (ms < shot.ReleaseMs) continue;
                int slot = shot.Slot;
                var end = BattleView.HitPoint(shot.Target, clock);
                if (!b.root.gameObject.activeSelf)
                {
                    b.root.gameObject.SetActive(true);
                    if (game.Sim.StageId == "gate")
                    {
                        if (b.kind == "whistle") Whistle(clock);
                        if (b.kind == "fire") Pop(clock, .74f, .72f);
                    }
                    bool bow = shot.Pet.attack == "arrow";
                    if (poses[slot].Target != null && poses[slot].StartMs == shot.StartMs) b.start = LaunchPoint(shot);
                    float distance = Vector3.Distance(b.start, end);
                    b.lift = .55f + distance * (bow ? .165f : shot.Pet.attack == "splash" ? .28f : .215f);
                    if (shot.Extra) b.lift += .85f;
                }
                float t = Mathf.Clamp01((ms - shot.ReleaseMs) / (shot.ImpactMs - shot.ReleaseMs));
                var tangent = end - b.start + Vector3.up * (4 * b.lift * (1 - 2 * t));
                b.root.SetPositionAndRotation(Point(b, end, t), Quaternion.LookRotation(tangent));
                float tail = Mathf.Max(0, t - .58f);
                int last = b.trail.positionCount - 1;
                for (int j = 0; j <= last; j++)
                    b.trail.SetPosition(j, Point(b, end, Mathf.Lerp(tail, t, (float)j / last)));
            }
        }
    }
}
