using System.Collections.Generic;
using UnityEngine;

namespace PawDefense
{
    sealed class BattleView
    {
        sealed class Unit
        {
            public Transform root, hay;
            public Renderer body;
            public LineRenderer cork;
            public float flash, cover;
            public bool dashing;
            // Once detached from live these are scenery, not valid targets.
            public Mob leaving;
            public float exitTime;
            public Vector3 takeoff;
        }

        sealed class Ripple
        {
            public LineRenderer line;
            public Vector3 origin;
            public float age, radius;
        }

        readonly BattleDirector game;
        readonly Transform units, effects;
        readonly List<Unit> exits = new List<Unit>(8);
        Transform granary, plank;
        int summons, dressedWave;
        bool AtGate => game.Sim.StageId == "gate";
        bool AtGranary => game.Sim.StageId == "granary";
        readonly Dictionary<Mob, Unit> live = new Dictionary<Mob, Unit>();
        readonly Dictionary<string, Stack<Unit>> pool = new Dictionary<string, Stack<Unit>>();
        readonly MaterialPropertyBlock colors = new MaterialPropertyBlock();
        readonly Ripple[] rings = new Ripple[20];
        readonly Volley volley;
        readonly Mesh contacts;
        readonly List<Vector3> vertices = new List<Vector3>(160);
        readonly List<Vector2> uv = new List<Vector2>(160);
        readonly List<Color32> shade = new List<Color32>(160);
        readonly List<int> triangles = new List<int>(240);
        int cursor;
        float clock, nextSound;
        static readonly int Pose = Shader.PropertyToID("_Pose");
        static readonly Color Mint = new Color(.025f, 1f, .72f);
        static readonly Color Ice = new Color(.07f, .68f, 1f);
        static readonly Color Fire = new Color(1, .23f, .025f);
        static readonly Color Arrow = new Color(1, .75f, .19f);
        static readonly int Tint = Shader.PropertyToID("_Tint");

        public BattleView(BattleDirector owner)
        {
            game = owner;
            units = new GameObject("Forest visitors").transform;
            effects = new GameObject("Shots and impacts").transform;
            volley = new Volley(owner, effects);
            var shadows = new GameObject("Contact shadows", typeof(MeshFilter), typeof(MeshRenderer));
            shadows.transform.SetParent(effects, false);
            var renderer = shadows.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = game.lightFx;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sortingOrder = -1;
            contacts = new Mesh { name = "Ground contacts" };
            contacts.MarkDynamic();
            shadows.GetComponent<MeshFilter>().sharedMesh = contacts;
            for (int i = 0; i < rings.Length; i++)
            {
                var line = new GameObject("Ripple").AddComponent<LineRenderer>();
                line.transform.SetParent(effects);
                line.sharedMaterial = game.lightFx;
                line.loop = true;
                line.positionCount = 24;
                line.enabled = false;
                rings[i] = new Ripple { line = line };
            }
        }

        public void Dispose()
        {
            Object.Destroy(contacts);
            if (units) Object.Destroy(units.gameObject);
            if (effects) Object.Destroy(effects.gameObject);
        }

        // Keep the model's bounds correction local, even for skewed or animated props.
        Transform Prop(string kind, float width, Vector3 pos, float yaw = 0)
        {
            var pivot = new GameObject(kind).transform;
            pivot.SetParent(units, false);
            game.CreateModel(kind, pivot, width);
            pivot.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return pivot;
        }

        void DressGate()
        {
            // The road ends at x=4.2. Keep the eaves beyond it and inside the camera edge.
            if (!granary) granary = Prop("granary", 1.56f, new Vector3(4.97f, .22f, 5.1f), 8);
            granary.gameObject.SetActive(true);
            if (AtGranary && game.Sim.Wave < 2) return;
            // A snapped upright lying diagonally against the near face, below the left slots.
            if (!plank)
            {
                plank = Prop("plank", .44f, new Vector3(-1.43f, .21f, -1.05f));
                plank.localRotation = Quaternion.Euler(13, 0, 70);
            }
            plank.gameObject.SetActive(true);
        }

        public bool EnemyAt(Vector2 screen)
        {
            var ray = game.battleCamera.ScreenPointToRay(screen);
            foreach (var unit in live.Values)
                if (unit.body.bounds.IntersectRay(ray)) return true;
            return false;
        }

        public void SyncSlot(int index)
        {
            var slot = game.defenders[index];
            var pet = game.AtHome ? null : game.Sim.PetAt(index);
            // Reset seeds the count from the snapshot. Rebinds after a move or a restore
            // must never introduce a second dog or replay the change of sides.
            bool join = AtGate && game.Sim.SummonCount > summons &&
                ((index == 2 && pet?.id == "dog") || (index == 4 && pet?.id == "fox"));
            summons = game.Sim.SummonCount;
            slot.gameObject.SetActive(pet != null);
            slot.localPosition = new Vector3((index - 3) * 1.2f, .65f, 0);
            slot.localScale = Vector3.one;
            slot.localRotation = Quaternion.identity;
            Transform model = null;
            foreach (Transform child in slot)
            {
                bool match = pet != null && child.name == pet.id;
                child.gameObject.SetActive(match);
                if (match) model = child;
            }
            if (pet != null && !model) model = game.CreateModel(pet.id, slot, 1.02f);
            slot.localRotation = Quaternion.Euler(0, 180, 0);
            volley.Bind(index, model ? model.GetComponentInChildren<MeshRenderer>() : null, clock, join);
        }

        void Contact(Vector3 foot, float size)
        {
            int start = vertices.Count;
            var center = new Vector3(foot.x + .055f, .027f, foot.z - .035f);
            var x = Vector3.right * (.55f * size);
            var z = Vector3.forward * (.44f * size);
            vertices.Add(center - x - z);
            vertices.Add(center - x + z);
            vertices.Add(center + x + z);
            vertices.Add(center + x - z);
            if (uv.Count > start) return;
            uv.Add(new Vector2(2, 0)); uv.Add(new Vector2(2, 1));
            uv.Add(new Vector2(3, 1)); uv.Add(new Vector2(3, 0));
            for (int j = 0; j < 4; j++) shade.Add(new Color32(39, 19, 44, 120));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        void DrawContacts()
        {
            contacts.Clear();
            vertices.Clear();
            foreach (var entry in live) Contact(Ground(entry.Key), Size(entry.Key.Kind));
            foreach (var u in exits) Contact(u.root.position, u.hay ? 1.32f : u.root.localScale.y);
            if (AtGate)
                for (int i = 0; i < game.defenders.Length; i++)
                    if (volley.RunningIn(i)) Contact(game.defenders[i].position, 1);
            if (vertices.Count == 0) return;
            contacts.SetVertices(vertices);
            contacts.SetUVs(0, uv, 0, vertices.Count);
            contacts.SetColors(shade, 0, vertices.Count);
            contacts.SetTriangles(triangles, 0, vertices.Count / 4 * 6, 0);
        }

        public void Reset()
        {
            contacts.Clear();
            colors.Clear();
            dressedWave = 0;
            foreach (var entry in live) Recycle(entry.Key, entry.Value);
            live.Clear();
            foreach (var u in exits) Recycle(u.leaving, u);
            exits.Clear();
            if (granary) granary.gameObject.SetActive(false);
            if (plank) plank.gameObject.SetActive(false);
            foreach (var ring in rings) ring.line.enabled = false;
            volley.Clear();
            clock = nextSound = 0;
            summons = game.Sim.SummonCount;
            for (int i = 0; i < game.defenders.Length; i++) SyncSlot(i);
            game.pop.Stop();
            game.pop.pitch = 1;
        }

        internal const float LaneStart = .95f, LaneScale = .94f;
        static Vector3 Ground(Mob m) => new Vector3(m.X, .015f, LaneStart + m.Z * LaneScale);
        internal static Vector3 HitPoint(Mob m, float clock)
        {
            float y = Size(m.Kind) * .57f;
            if (m.Kind == "bean") y += .38f * Bounce(m, clock);
            if (m.Kind == "dart") y += .16f;
            if (m.Kind == "lid" && m.Shelled) y *= .62f;
            return Ground(m) + Vector3.up * y;
        }

        internal static Color TintFor(Attack shot) => shot.Pet.id == "dog" ? Mint :
            shot.Pet.attack == "frost" ? Ice : shot.Pet.attack == "splash" ? Fire : Arrow;

        static float Size(string kind)
        {
            switch (kind)
            {
                case "raiderFox": return 1.18f;
                case "raiderDog": return 1.07f;
                case "bean": return .92f;
                case "dart": return .89f;
                case "lid": return 1.28f;
                case "swift": return .82f;
                case "shell": return 1.18f;
                case "guard": return 1.6f;
                case "chief": return 2.15f;
                default: return 1f;
            }
        }

        Unit Spawn(Mob m)
        {
            if (!pool.TryGetValue(m.Kind, out var available))
                pool[m.Kind] = available = new Stack<Unit>();
            Unit unit;
            if (available.Count > 0)
            {
                unit = available.Pop();
                unit.root.gameObject.SetActive(true);
            }
            else
            {
                var root = new GameObject(m.Kind).transform;
                root.SetParent(units);
                var model = game.CreateModel(m.Kind, root, Size(m.Kind));
                unit = new Unit { root = root, body = model.GetComponentInChildren<MeshRenderer>() };
                if (AtGate)
                {
                    var cork = root.gameObject.AddComponent<LineRenderer>();
                    cork.enabled = false;
                    cork.sharedMaterial = game.lightFx;
                    cork.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cork.positionCount = 2;
                    cork.numCapVertices = 4;
                    unit.cork = cork;
                }
            }
            unit.root.position = Ground(m);
            unit.root.localScale = Vector3.one;
            unit.flash = 0;
            unit.cover = m.Shelled ? 1 : 0;
            unit.dashing = false;
            live.Add(m, unit);
            return unit;
        }

        void Recycle(Mob m, Unit unit)
        {
            unit.root.gameObject.SetActive(false);
            if (unit.hay) unit.hay.gameObject.SetActive(false);
            if (unit.cork) unit.cork.enabled = false;
            unit.leaving = null;
            pool[m.Kind].Push(unit);
        }

        void Burst(Vector3 pos, Color tint, float radius)
        {
            var ring = rings[cursor++ % rings.Length];
            ring.age = 0;
            ring.origin = pos;
            ring.radius = radius;
            ring.line.startColor = ring.line.endColor = tint;
            ring.line.enabled = true;
        }

        public void Shoot(Attack shot) => volley.Aim(shot);

        public void Impact(Attack shot)
        {
            float radius = shot.RadiusCm * .01f;
            var point = Ground(shot.Target);
            Burst(point, TintFor(shot), Mathf.Max(.51f, radius));
            foreach (var entry in live)
                if (entry.Key == shot.Target || (radius > 0 && (Ground(entry.Key) - point).sqrMagnitude < radius * radius))
                    entry.Value.flash = .16f;
            if (AtGate && shot.Pet.id == "dog") Burst(point + Vector3.up * .21f, Mint, .78f);
            if (AtGate && shot.Pet.attack == "splash") Burst(point + Vector3.up * .32f, Arrow, radius * .61f);
        }

        public void Defeat(Mob m)
        {
            if (AtGranary || AtGate)
            {
                // More than one simulation tick can elapse between rendered frames.
                if (!live.TryGetValue(m, out var actor)) actor = Spawn(m);
                live.Remove(m);
                actor.leaving = m;
                actor.takeoff = actor.root.position;
                actor.exitTime = clock;
                exits.Add(actor);
                if (AtGranary)
                {
                    if (!actor.hay) actor.hay = Prop("hay", 1.39f, Ground(m));
                    actor.hay.gameObject.SetActive(true);
                }
                else Burst(Ground(m) + Vector3.up * .35f, Mint, .59f);
                volley.Pop(clock, AtGate ? 1.25f + .05f * (m.Id % 3) : .86f, AtGate ? .73f : .42f);
                return;
            }
            if (live.TryGetValue(m, out var unit))
            {
                Recycle(m, unit);
                live.Remove(m);
            }
            Burst(Ground(m) + Vector3.up * .24f, Arrow, .63f);
            if (clock < nextSound) return;
            game.pop.pitch = .95f + .055f * (m.Id % 4);
            game.pop.Play();
            nextSound = clock + .11f * game.Speed;
        }

        void Paint(Unit u, Color tint, Vector4 pose)
        {
            colors.SetVector(Pose, pose);
            colors.SetColor(Tint, tint);
            u.body.SetPropertyBlock(colors);
        }

        void Surrender(Unit u, float age)
        {
            var landing = Ground(u.leaving) + Vector3.forward * .59f;
            float t = Mathf.Clamp01(age / .36f);
            float land = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .31f) / .18f));
            float paws = Mathf.SmoothStep(0, 1, (age - .29f) / .25f);
            float hay = Mathf.SmoothStep(0, 1, age / .29f);
            // Flatten the tall tied stook into a cushion so the paws and faces stay visible.
            u.hay.position = landing + Vector3.forward * .10f;
            u.hay.localScale = new Vector3(1 + land * .14f, .40f - land * .14f, 1) * Mathf.Max(.01f, hay);
            u.root.position = Vector3.Lerp(u.takeoff, landing + Vector3.up * .14f, t)
                + Vector3.up * (.62f * Mathf.Sin(t * Mathf.PI) - .12f * land);
            u.root.localScale = new Vector3(1 + .1f * land, 1 - .14f * t - .22f * land, 1);
            u.root.rotation = Quaternion.Euler(7 + 12 * t - 8 * land, 12 * t, 9 * Mathf.Sin(11 * age) * (1 - paws));
            Paint(u, Color.white, new Vector4(paws + .05f * Mathf.Sin(age * 17), -.12f * paws, .28f * Mathf.Sin(9 * age), 0));
        }

        void Vent(Unit u, float age)
        {
            var m = u.leaving;
            float t = Mathf.Clamp01(age / .5f);
            float pressure = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .16f));
            float air = 1 - Mathf.SmoothStep(0, 1, (age - .1f) / .4f);
            u.root.position = Vector3.Lerp(u.takeoff, Ground(m), t);
            u.root.rotation = Quaternion.Euler(-16, 0, 20 * Mathf.Sin(t * 10) * t);
            u.root.localScale = new Vector3(1 + .24f * pressure, air, 1) * Mathf.Sqrt(air);
            Paint(u, Color.Lerp(Color.white, new Color(1.5f, 2, 1.8f), pressure), new Vector4(0, .20f, 0, 0));
            // Short, rounded stroke in the existing spark material: gold stopper, no shards.
            var cork = u.cork;
            var center = u.takeoff + new Vector3((m.Id % 2 == 0 ? 1 : -1) * t * .67f,
                .78f + 1.14f * Mathf.Sin(t * Mathf.PI), t * .55f);
            var axis = Quaternion.Euler(0, 0, -330 * t) * Vector3.right * (.11f * air);
            cork.enabled = true;
            cork.startColor = cork.endColor = Arrow;
            cork.startWidth = cork.endWidth = .21f * air;
            cork.SetPosition(0, center - axis);
            cork.SetPosition(1, center + axis);
        }

        void DrawExits()
        {
            for (int i = exits.Count - 1; i >= 0; i--)
            {
                var u = exits[i];
                float age = clock - u.exitTime;
                // The result screen freezes Draw on the final tick: hold a readable pose.
                if (game.Finished) age = Mathf.Max(age, u.hay ? .65f : .17f);
                if (age >= (u.hay ? 1.28f : .50f))
                {
                    Recycle(u.leaving, u);
                    exits.RemoveAt(i);
                }
                else if (u.hay) Surrender(u, age);
                else Vent(u, age);
            }
        }

        static float Bounce(Mob m, float time) => Mathf.Abs(Mathf.Sin(time * 7.2f + m.Id)) * (m.Z > 0 ? 1 : .26f);

        void DrawVisitor(Unit u, Mob m, float dt)
        {
            float stride = clock * 10 + m.Id;
            float step = Mathf.Sin(stride);
            float rise = .12f * Mathf.Abs(step);
            float lean = 7, roll = 6 * Mathf.Cos(stride), stretch = 0, length = 1;
            var pose = Vector4.zero;
            var tint = m.Slowed ? new Color(.54f, 1.63f, 1.24f) : Color.white;
            var ground = Ground(m);
            if (AtGranary)
            {
                pose = new Vector4(.20f * step, .055f * step, .28f * Mathf.Cos(stride), 0);
            }
            else if (m.Kind == "bean")
            {
                float jump = Bounce(m, clock);
                rise = .38f * jump;
                stretch = Mathf.Lerp(-.22f, .12f, Mathf.Clamp01(jump * 2));
            }
            else if (m.Kind == "dart")
            {
                rise = .25f + .07f * step;
                lean = m.Dashing ? -7 : m.Charging ? 19 : 5;
                roll = m.Charging ? 9 * Mathf.Sin(clock * 46) : 4 * step;
                length = m.Dashing ? 1.25f : m.Charging ? .76f : 1;
                pose.z = m.Charging ? 1.12f : m.Dashing ? .05f : .31f * step;
                if (m.Charging) tint = Color.Lerp(tint, new Color(2, 1.34f, .58f), .65f + .35f * step);
                if (m.Dashing && !u.dashing) Burst(ground, Arrow, .66f);
                u.dashing = m.Dashing;
            }
            else if (m.Kind == "lid")
            {
                u.cover = Mathf.MoveTowards(u.cover, m.Shelled ? 1 : 0, dt * 7);
                rise = .065f * Mathf.Abs(step) * (1 - u.cover);
                stretch = -.26f * u.cover;
                roll *= 1 - u.cover;
                lean = -5 * (1 - u.cover);
                pose.y = Mathf.Lerp(.17f, -.24f, u.cover);
                tint = Color.Lerp(tint, new Color(1.72f, 1.15f, .67f), u.cover * (.72f + .25f * step));
            }
            float hit = u.flash / .16f;
            stretch -= .16f * hit;
            u.root.position = ground + Vector3.up * rise;
            u.root.rotation = Quaternion.Euler(lean - hit * 14, 4 * step, roll);
            u.root.localScale = new Vector3(1 - stretch * .46f, 1 + stretch, length);
            Paint(u, Color.Lerp(tint, new Color(2, 1.45f, 1.18f), hit), pose);
            u.flash = Mathf.Max(0, u.flash - dt);
        }

        public void Draw(float dt, float ms)
        {
            if (game.AtHome || game.Paused) return;
            clock += dt;
            bool prologue = AtGranary || AtGate;
            if (prologue && dressedWave != game.Sim.Wave)
            {
                DressGate();
                dressedWave = game.Sim.Wave;
            }
            volley.Draw(clock, ms);
            foreach (var m in game.Sim.Mobs)
            {
                if (!live.TryGetValue(m, out var u)) u = Spawn(m);
                if (prologue) { DrawVisitor(u, m, dt); continue; }
                float stride = clock * (m.Kind == "swift" ? 14 : 9) + m.Id;
                var pos = Ground(m) + Vector3.up * (.115f * Mathf.Abs(Mathf.Sin(stride)));
                u.root.position = Vector3.Lerp(u.root.position, pos, Mathf.Min(1, dt * 23));
                u.root.rotation = Quaternion.Euler(-10 - u.flash * 85, 4 * Mathf.Sin(stride), 7 * Mathf.Cos(stride));
                u.flash = Mathf.Max(0, u.flash - dt);
                colors.SetColor(Tint, u.flash > 0 ? new Color(2, 1.25f, 1) : m.Slowed ? new Color(.72f, 1.45f, 1.72f) : Color.white);
                u.body.SetPropertyBlock(colors);
            }
            DrawExits();
            DrawContacts();
            foreach (var r in rings)
            {
                var line = r.line;
                if (!line.enabled) continue;
                float t = r.age / .3f;
                r.age += dt;
                if (t >= 1 || game.Finished) { line.enabled = false; continue; }
                for (int j = 0; j < 24; j++)
                {
                    float a = j * Mathf.PI / 12;
                    line.SetPosition(j, r.origin + new Vector3(Mathf.Sin(a), .11f, Mathf.Cos(a)) * r.radius * (.18f + .82f * t));
                }
                line.startWidth = line.endWidth = .12f * (1 - t);
            }
        }
    }
}
