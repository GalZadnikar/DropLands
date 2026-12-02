using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The game: a port of the HTML prototype's main loop (app/src/main.js) for the core loop: aim and launch from the
    /// slingshot, fly, land like a meteor, break things, collect loot, fight foxes, go home, upgrade.
    /// It simulates in HTML coordinates; every visual comes from the ScriptableObjects in GameConfig.
    /// Split over several files (DropLandsGame.*.cs) the way main.js is organised.
    /// </summary>
    public partial class DropLandsGame : MonoBehaviour
    {
        public GameConfig config;
        public Camera cam;
        public LightingRig lighting;
        public Hud hud;

        public enum Mode { Base, Aim, Flight, Explore, Calling, Carry, Dead }
        public Mode mode = Mode.Base;

        ProgressionConfig PG => config.progression;
        CombatConfig CB => config.combat;
        AimConfig AM => config.aim;
        CameraConfig CS => config.cameraShots;
        WorldRules WR => config.world;
        VisualTheme TH => config.theme;

        DLTerrain terrain;
        CinemachineRig cmRig;
        DLDraw draw;
        AimModel aimModel;
        SfxPlayer sfx;
        SaveData save;
        Transform root, staticRoot, liveRoot, pickupRoot;

        readonly List<Thing> things = new List<Thing>();
        readonly Dictionary<long, List<Thing>> grid = new Dictionary<long, List<Thing>>();
        readonly List<Animal> animals = new List<Animal>();
        readonly List<Fox> foxes = new List<Fox>();
        readonly List<Pickup> pickups = new List<Pickup>();
        readonly List<Particle> particles = new List<Particle>();
        readonly List<Ring> rings = new List<Ring>();
        readonly List<Slash> slashes = new List<Slash>();
        readonly List<BeamFx> beams = new List<BeamFx>();
        readonly List<Streak> streaks = new List<Streak>();
        readonly List<Crater> craters = new List<Crater>();
        readonly List<Thing> tmp = new List<Thing>();

        readonly HeroSim hero = new HeroSim();
        readonly HeroRig heroRig = new HeroRig();
        GameObject heroGo, slingGo;
        int heroKey = -1, slingKey = -1, weaponKey = -1;
        Bag bag = new Bag();

        public float GameTime { get; private set; }
        float shake, hitstop, regrowTimer, saveTimer, pickComboT, deathPanelT = -1, callT, homeFxT = -1;
        int pickCombo;

        public struct Stats
        {
            public int range, damage, blastDamage, maxHp, weaponLevel;
            public float shock, reach, impact, scale;
            public WeaponDefinition weapon;
        }
        public Stats stats;

        public SaveData Save => save;
        public Bag Carried => bag;
        public HeroSim Hero => hero;
        public AimModel.State Aim => aim;
        public int DeathLost { get; private set; }

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            Application.targetFrameRate = 60;
#if UNITY_EDITOR
            Application.runInBackground = true; // keeps play mode running while another window has focus
#endif
            if (cam == null) cam = Camera.main;
            if (CS.useCinemachine) cmRig = CinemachineRig.Setup(cam);
            save = SaveData.Load();
            if (WR.startWithSword) save.ownSword = true;
            stats = CalcStats();
            terrain = new DLTerrain(config.layout, WR);
            draw = new DLDraw(config.primitives) { Ground = Gh };
            aimModel = new AimModel(AM);
            sfx = gameObject.GetComponent<SfxPlayer>();
            if (sfx == null) sfx = gameObject.AddComponent<SfxPlayer>();
            sfx.library = config.audio;
            root = new GameObject("World (runtime)").transform;
            staticRoot = new GameObject("Things").transform; staticRoot.SetParent(root, false);
            liveRoot = new GameObject("Living").transform; liveRoot.SetParent(root, false);
            pickupRoot = new GameObject("Loot").transform; pickupRoot.SetParent(root, false);
            if (GameObject.Find(EnvironmentBuilder.RootName) == null) EnvironmentBuilder.Build(config);
            BuildWorld();
            hero.hp = stats.maxHp;
            ToBase();
            camSnap = true;
            if (hud != null) hud.Bind(this, config);
        }

        public Stats CalcStats()
        {
            var w = save.ownSword ? config.sword : config.hands;
            int wl = w.isHands ? 1 : save.sword;
            var s = new Stats
            {
                range = PG.SlingRange(save.sling),
                shock = PG.BodyShock(save.body),
                impact = PG.BodyImpact(save.body),
                scale = CB.heroScale,
                maxHp = PG.BodyHp(save.body),
                weapon = w,
                weaponLevel = wl,
                damage = Js.Round(PG.WeaponDamage(wl) * w.damageMult),
                blastDamage = PG.WeaponDamage(save.ownSword ? save.sword : 1),
            };
            s.reach = s.shock + PG.discoveryPad;
            return s;
        }

        public float Gh(float x, float z) => terrain.HeightAt(x, z);
        bool SameLevel(float a, float b, float tol = -1) => Mathf.Abs(a - b) < (tol < 0 ? CB.sameLevel : tol);
        float HeroR => CB.HeroR;
        public float ForkSize() => Mathf.Max(1 + 0.3f * Mathf.Min(4, PG.Majors(save.sling)), stats.scale / 1.25f);
        Vector3 SlingRest() { float fs = ForkSize(); return new Vector3(0, 0.5f + WR.slingSeatY * fs, WR.slingForkZ + WR.slingRestBack * fs); }
        void SeatHero(float px, float py, float pz) { hero.x = px; hero.y = py - CB.hip * stats.scale + 0.08f; hero.z = pz; }

        static long Key(int cx, int cz) => (long)cx * 100000 + cz;

        void BuildWorld()
        {
            var L = config.layout;
            double now = Js.NowMs;
            foreach (var o in L.objects)
            {
                var def = o.kind == EntityKind.Tree ? config.tree : o.kind == EntityKind.Rock ? config.rock : o.kind == EntityKind.Ruin ? config.ruin : config.altar;
                if (def == null) continue;
                var t = new Thing { id = o.id, def = def, x = o.x, y = o.y, z = o.z, rot = o.rot, s = o.s, r = o.r > 0 ? o.r : 0.9f, h = o.h, tier = o.tier, variant = o.variant, maxHp = o.maxHp, hp = o.maxHp, k = o.k, lk = o.lk };
                t.look = PG.LootLook(t.lk);
                if (o.kind == EntityKind.Ruin) t.variant = Mathf.Clamp(Mathf.RoundToInt((o.h - 2.5f) / 0.5f), 0, 7);
                int si = save.destroyedIds.IndexOf(t.id);
                if (si >= 0) { t.alive = false; t.destroyedAt = save.destroyedAt[si]; }
                things.Add(t);
                for (int cx = Mathf.FloorToInt((t.x - t.r) / 10); cx <= Mathf.FloorToInt((t.x + t.r) / 10); cx++)
                    for (int cz = Mathf.FloorToInt((t.z - t.r) / 10); cz <= Mathf.FloorToInt((t.z + t.r) / 10); cz++)
                    {
                        if (!grid.TryGetValue(Key(cx, cz), out var list)) grid[Key(cx, cz)] = list = new List<Thing>();
                        list.Add(t);
                    }
                SyncThingView(t, true);
            }
            foreach (var a in L.animals)
            {
                var def = a.tier <= 1 ? config.sheep : config.cow;
                var an = new Animal { id = a.id, def = def, x = a.x, z = a.z, y = Gh(a.x, a.z), homeX = a.homeX, homeZ = a.homeZ, tx = a.x, tz = a.z, rot = a.rot, tier = a.tier, maxHp = a.maxHp, hp = a.maxHp, k = a.k, lk = a.lk, r = a.r, stray = a.stray, wait = Js.Rand(0, 4) };
                an.look = PG.LootLook(an.lk);
                int si = save.destroyedIds.IndexOf(an.id);
                if (si >= 0) { an.alive = false; an.destroyedAt = save.destroyedAt[si]; }
                animals.Add(an);
            }
            foreach (var f in L.foxes)
            {
                var fx = new Fox { id = f.id, def = config.fox, x = f.x, z = f.z, y = Gh(f.x, f.z), homeX = f.homeX, homeZ = f.homeZ, tx = f.x, tz = f.z, rot = f.rot, tier = f.tier, maxHp = f.maxHp, hp = f.maxHp, k = f.k, lk = f.lk, r = f.r, pack = f.pack, scale = f.scale > 0 ? f.scale : 1.2f, wait = Js.Rand(0, 3) };
                fx.look = PG.LootLook(fx.lk);
                int si = save.destroyedIds.IndexOf(fx.id);
                if (si >= 0) { fx.alive = false; fx.destroyedAt = save.destroyedAt[si]; }
                foxes.Add(fx);
            }
        }

        public List<Thing> QueryStatic(float x, float z, float r, List<Thing> outList)
        {
            outList.Clear();
            int c0 = Mathf.FloorToInt((x - r) / 10), c1 = Mathf.FloorToInt((x + r) / 10);
            int d0 = Mathf.FloorToInt((z - r) / 10), d1 = Mathf.FloorToInt((z + r) / 10);
            for (int cx = c0; cx <= c1; cx++)
                for (int cz = d0; cz <= d1; cz++)
                {
                    if (!grid.TryGetValue(Key(cx, cz), out var list)) continue;
                    foreach (var o in list) if (!outList.Contains(o) && Js.Dist(o.x, o.z, x, z) < r + o.r) outList.Add(o);
                }
            return outList;
        }

        // ------------------------------------------------------------------ the frame (HTML frame(): update, camera, render)
        void Update()
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (hitstop > 0) { hitstop -= dt; dt *= 0.08f; }
            UpdateInput();
            Step(dt);
            UpdateCamera(dt);
            Render();
            if (hud != null) hud.Tick(dt);
        }

        void Step(float dt)
        {
            GameTime += dt;
            var h = hero;
            h.flash = Mathf.Max(0, h.flash - dt);
            switch (mode)
            {
                case Mode.Aim:
                {
                    h.yaw = Js.FaceYaw(aim.dx, aim.dz);
                    float vis = Mathf.Max(aim.pull, 0.08f), pull = vis * 2.8f;
                    var rest = SlingRest();
                    SeatHero(rest.x - aim.dx * pull, rest.y - vis * 0.35f, rest.z - aim.dz * pull);
                    h.rx = 0.22f * vis;
                    break;
                }
                case Mode.Base:
                {
                    var rest = SlingRest();
                    float sway = Mathf.Sin(GameTime * 1.7f) * 0.03f;
                    h.x = Js.Damp(h.x, rest.x, 10, dt); h.z = Js.Damp(h.z, rest.z, 10, dt);
                    h.y = Js.Damp(h.y, rest.y - CB.hip * stats.scale + 0.08f + sway, 10, dt);
                    h.rx = 0; h.yaw = 0; h.walk = 0;
                    break;
                }
                case Mode.Flight: StepFlight(dt); break;
                case Mode.Explore:
                    UpdateHeroMovement(dt);
                    UpdateAttack(dt);
                    UpdateDrop();
                    if (mode == Mode.Explore && !h.air && Mathf.Abs(h.x) < WR.homePadWidth / 2 && h.z > WR.homePadZ0 && h.z < WR.homePadZ1) { beams.Add(new BeamFx { x = h.x, z = h.z, life = 0.6f, col = new Vector4(1, 0.9f, 0.6f, 1) }); DeliverHome(); }
                    break;
                case Mode.Calling: UpdateCall(dt); break;
                case Mode.Carry: UpdateCarry(dt); break;
                case Mode.Dead:
                    if (deathPanelT > 0) { deathPanelT -= dt; if (deathPanelT <= 0 && hud != null) hud.ShowDeath(true); }
                    break;
            }
            h.swing = Mathf.Max(0, h.swing - dt / 0.28f);
            h.heavyT = Mathf.Max(0, h.heavyT - dt);
            UpdateAnimals(dt);
            UpdateFoxes(dt);
            UpdatePickups(dt);
            UpdateEffects(dt);
            foreach (var o in things)
            {
                if (o.hitT > 0) o.hitT = Mathf.Max(0, o.hitT - dt);
                if (o.grow >= 0) { o.grow += dt * 1.5f; if (o.grow >= 1) o.grow = -1; }
            }
            shake = Mathf.Max(0, shake - dt * CS.shakeDecay);
            regrowTimer -= dt;
            if (regrowTimer <= 0) { regrowTimer = 1; Regrow(); }
            saveTimer -= dt;
            if (saveTimer <= 0) { saveTimer = 5; Persist(); }
        }

        public void Persist() => save.Store();

        void OnApplicationPause(bool paused) { if (paused && save != null) Persist(); }
        void OnApplicationQuit() { if (save != null) Persist(); }

        void Regrow()
        {
            double now = Js.NowMs;
            bool changed = false;
            foreach (var o in things)
            {
                if (o.alive) continue;
                if (now - o.destroyedAt > o.def.regrowSeconds * 1000 && Js.Dist(o.x, o.z, hero.x, hero.z) > 14)
                {
                    o.alive = true; o.hp = o.maxHp; o.grow = 0.05f; save.ClearDestroyed(o.id); changed = true;
                    SyncThingView(o, true);
                }
            }
            foreach (var a in animals)
            {
                if (a.alive) continue;
                if (now - a.destroyedAt > a.def.regrowSeconds * 1000 && Js.Dist(a.homeX, a.homeZ, hero.x, hero.z) > 20)
                {
                    a.alive = true; a.hp = a.maxHp; a.x = a.homeX; a.z = a.homeZ; a.fleeT = 0; save.ClearDestroyed(a.id); changed = true;
                }
            }
            foreach (var f in foxes)
            {
                if (f.alive) continue;
                if (now - f.destroyedAt > f.def.regrowSeconds * 1000 && Js.Dist(f.homeX, f.homeZ, hero.x, hero.z) > 30)
                {
                    f.alive = true; f.hp = f.maxHp; f.x = f.homeX; f.z = f.homeZ; f.tx = f.x; f.tz = f.z; f.state = FoxState.Idle; f.cd = 0; f.called = false; f.howlT = 0;
                    save.ClearDestroyed(f.id); changed = true;
                }
            }
            craters.RemoveAll(c => (now - c.t) / 1000 > WR.craterLife);
            if (changed) Persist();
        }

        // ------------------------------------------------------------------ home and upgrades
        public void ToBase()
        {
            var h = hero;
            mode = Mode.Base;
            var rest = SlingRest();
            SeatHero(rest.x, rest.y, rest.z);
            h.air = false; h.vy = 0; h.yaw = 0; h.rx = 0; h.rz = 0; h.hp = stats.maxHp; h.swing = 0; h.combo = 0; h.sink = 0;
            foreach (var p in pickups) if (p.go != null) Destroy(p.go);
            pickups.Clear();
            joy = null; aim = null;
            foreach (var f in foxes) if (f.alive && f.state != FoxState.Idle) f.state = FoxState.Return;
            if (hud != null) { hud.ShowDeath(false); hud.Refresh(); }
        }

        void DeliverHome()
        {
            var carried = bag.Copy();
            ToBase();
            int n = 0;
            foreach (ResourceKind k in System.Enum.GetValues(typeof(ResourceKind)))
            {
                int v = carried.Get(k);
                if (v <= 0) continue;
                save.bank.Add(k, v);
                if (hud != null) hud.FloatText(new Vector3(0, 3.5f + n * 0.1f, 0), $"+{Js.Fmt(v)}", Hud.FloatKind.Gain, 0.3f + n * 0.22f, config.Resource(k).icon);
                sfx.Play(Sfx.Deposit, 1f + n * 0.12f);
                n++;
            }
            bag.Clear();
            if (n > 0 && config.fx != null) Fx(config.fx.deliver, hero.x, hero.y, hero.z);
            Persist();
            if (hud != null) hud.Refresh(true);
        }

        public int UpgradeLevel(UpgradeKind k) => k == UpgradeKind.Slingshot ? save.sling : k == UpgradeKind.Body ? save.body : (stats.weapon.isHands ? 1 : save.sword);
        public bool UpgradeLocked(UpgradeKind k) => k == UpgradeKind.Weapon && stats.weapon.isHands;
        public int UpgradeCost(UpgradeKind k) => PG.UpgradeCost(config.Upgrade(k), UpgradeLevel(k));
        public float UpgradeValue(UpgradeKind k, int level) => k == UpgradeKind.Weapon ? Js.Round(PG.WeaponDamage(level) * stats.weapon.damageMult) : PG.UpgradeValue(k, level);

        public bool Buy(UpgradeKind k)
        {
            if (mode != Mode.Base) return false;
            var def = config.Upgrade(k);
            int lvl = UpgradeLevel(k), cost = PG.UpgradeCost(def, lvl);
            if (UpgradeLocked(k) || save.bank.Get(def.resource.kind) < cost) { sfx.Play(Sfx.Deny); return false; }
            save.bank.Add(def.resource.kind, -cost);
            if (k == UpgradeKind.Slingshot) { save.sling = lvl + 1; save.slingFirst = true; }
            else if (k == UpgradeKind.Body) { save.body = lvl + 1; save.bodyFirst = true; }
            else save.sword = lvl + 1;
            int oldMax = stats.maxHp;
            stats = CalcStats();
            hero.hp = Mathf.Min(stats.maxHp, hero.hp + (stats.maxHp - oldMax));
            sfx.Play(Sfx.Upgrade, PG.IsMajor(lvl + 1) ? 0.85f : 1f);
            if (PG.IsMajor(lvl + 1)) { shake = Mathf.Max(shake, 0.4f); Burst(0, 2.5f, 0, new Vector4(1, 0.85f, 0.4f, 1), 24, 6, 0.25f, 1.1f, 8); }
            if (config.fx != null) Fx(PG.IsMajor(lvl + 1) && config.fx.upgradeMajor.Has ? config.fx.upgradeMajor : config.fx.upgrade, hero.x, hero.y, hero.z);
            Persist();
            if (hud != null) hud.Refresh(true);
            return true;
        }

        public void ResetProgress()
        {
            SaveData.Erase();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        // ------------------------------------------------------------------ playtest hooks (like the HTML game's ?playtest=1)
        /// <summary>Steps the game by hand (works while the editor is in the background), then draws one frame.</summary>
        public void PlaytestStep(int frames, float dt = 1f / 60f)
        {
            for (int i = 0; i < frames; i++) { Step(dt); UpdateCamera(dt); }
            Render();
            if (hud != null) hud.Tick(dt);
        }

        /// <summary>Launches at a share of the range (0..1) and a sideways turn (-1..1), as if pulled and let go.</summary>
        public void PlaytestLaunch(float power, float side)
        {
            if (mode != Mode.Base) return;
            aim = aimModel.Begin(0, 0, 0);
            aim.power = aim.pull = Mathf.Clamp01(power);
            aim.side = Mathf.Clamp(side, -1, 1);
            float ang = -aim.side * AM.MaxAngle;
            aim.dx = Mathf.Sin(ang); aim.dz = -Mathf.Cos(ang);
            mode = Mode.Aim;
            Launch();
        }

        /// <summary>Holds the walking stick (x right, y toward the camera; 0, 0 lets go).</summary>
        public void PlaytestStick(float x, float y) { joy = x == 0 && y == 0 ? null : new Joy { x = x, y = y }; }

        public void PlaytestGive(int wood, int stone, int meat) { save.bank.wood += wood; save.bank.stone += stone; save.bank.meat += meat; if (hud != null) hud.Refresh(true); }

        public void SetMuted(bool m) { if (sfx != null) sfx.muted = m; }
        public bool Muted => sfx != null && sfx.muted;
        public void PlaySfx(Sfx s, float pitch = 1) => sfx.Play(s, pitch);
    }
}
