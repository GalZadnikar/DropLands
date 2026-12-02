using UnityEngine;

namespace DropLands
{
    // The valley's animals and foxes (HTML: updateAnimals, sheepHit, damageFox, foxCall, updateFoxes, packs.js).
    public partial class DropLandsGame
    {
        bool inBlast, blastGrowl;
        static readonly Vector2[] FoxSlots = MakeSlots();
        static Vector2[] MakeSlots()
        {
            var raw = new[] { new Vector2(1, 0.25f), new Vector2(-1, 0.25f), new Vector2(0.6f, 0.8f), new Vector2(-0.6f, 0.8f), new Vector2(0.9f, -0.45f), new Vector2(-0.9f, -0.45f) };
            for (int i = 0; i < raw.Length; i++) raw[i] = raw[i].normalized;
            return raw;
        }

        bool LevelWalk(Thing m, float nx, float nz)
        {
            bool Ok(float x, float z) => Mathf.Abs(Gh(x, z) - m.y) <= CB.stepUp && !terrain.InLake(x, z, 0.4f);
            if (Ok(nx, nz)) { m.x = nx; m.z = nz; return true; }
            if (Ok(nx, m.z)) { m.x = nx; return true; }
            if (Ok(m.x, nz)) { m.z = nz; return true; }
            return false;
        }

        bool WalkToward(Thing m, float tx, float tz, float speed, float dt, ref float rot)
        {
            float d = Js.Dist(m.x, m.z, tx, tz);
            if (d < 0.05f) return false;
            rot = Js.FaceYaw(tx - m.x, tz - m.z);
            float step = Mathf.Min(d, speed * dt);
            return LevelWalk(m, m.x + (tx - m.x) / d * step, m.z + (tz - m.z) / d * step);
        }

        // ---------------------------------------------------------------- animals: graze, wander, flee when hit
        void ScareAnimal(Animal a, float fromX, float fromZ)
        {
            foreach (var o in animals)
            {
                if (!o.alive || (o != a && Js.Dist(o.x, o.z, a.x, a.z) > 12)) continue;
                float dx = o.x - fromX, dz = o.z - fromZ, d = Js.Hypot(dx, dz);
                if (d < 0.01f) { dx = 1; dz = 0; d = 1; }
                o.fleeDx = dx / d; o.fleeDz = dz / d; o.fleeT = Js.Rand(2f, 3.5f); o.grazing = false;
            }
        }

        void UpdateAnimals(float dt)
        {
            foreach (var a in animals)
            {
                if (!a.alive) continue;
                a.hitT = Mathf.Max(0, a.hitT - dt);
                if (Js.Dist(a.x, a.z, hero.x, hero.z) > 160 && a.fleeT <= 0) continue;
                a.moving = false;
                if (a.fleeT > 0)
                {
                    a.fleeT -= dt;
                    a.grazing = false;
                    a.rot = Js.FaceYaw(a.fleeDx, a.fleeDz);
                    a.moving = LevelWalk(a, a.x + a.fleeDx * 4.4f * dt, a.z + a.fleeDz * 4.4f * dt);
                    if (!a.moving) { float ang = Mathf.Atan2(a.fleeDx, a.fleeDz) + 1.2f; a.fleeDx = Mathf.Sin(ang); a.fleeDz = Mathf.Cos(ang); }
                }
                else
                {
                    a.wait -= dt;
                    if (a.wait <= 0)
                    {
                        if (a.grazing || Random.value < 0.4f) { a.grazing = false; float ang = Random.value * Mathf.PI * 2, st = Js.Rand(1.5f, 4f); a.tx = Mathf.Clamp(a.x + Mathf.Cos(ang) * st, a.homeX - 6, a.homeX + 6); a.tz = Mathf.Clamp(a.z + Mathf.Sin(ang) * st, a.homeZ - 6, a.homeZ + 6); a.wait = 6; }
                        else { a.grazing = true; a.wait = Js.Rand(4, 11); }
                    }
                    if (!a.grazing) { a.moving = WalkToward(a, a.tx, a.tz, 1.1f, dt, ref a.rot); if (!a.moving && a.wait > 3) a.wait = 0.5f; }
                }
                a.y = Gh(a.x, a.z);
            }
        }

        // ---------------------------------------------------------------- foxes
        void DamageFox(Fox f, float dmg, bool fromShock)
        {
            if (!f.alive) return;
            f.hp -= dmg; f.hitT = 0.3f;
            if (!fromShock) { sfx.Play(Sfx.Hit); if (hud != null) hud.FloatText(new Vector3(f.x, f.y + 1.6f, f.z), "-" + Js.Fmt(dmg), Hud.FloatKind.Damage); }
            Burst(f.x, f.y + 0.8f, f.z, new Vector4(1, 0.85f, 0.6f, 1), 3, 4, 0.16f, 0.4f, 3);
            if (!fromShock) FxOf(config.Visual(f.def), false, f.x, f.y, f.z);
            if (f.hp <= 0) { DestroyThing(f, false); Persist(); return; }
            f.heroHitT = GameTime;
            // every fox you damage fights back; at half its HP a pack fox calls the calm pack members near it
            if (f.state == FoxState.Idle || f.state == FoxState.Return)
            {
                f.state = FoxState.Chase;
                if (!blastGrowl) sfx.Play(Sfx.Growl);
                if (inBlast) blastGrowl = true;
                if (hud != null) hud.FloatText(new Vector3(f.x, f.y + 2.2f, f.z), "!", Hud.FloatKind.Hurt);
            }
            if (f.pack >= 0 && !f.called && f.hp > 0 && f.hp <= f.maxHp * CB.packCallAt) FoxCall(f);
        }

        void FoxCall(Fox f)
        {
            f.called = true; f.howlT = CB.packHowlTime;
            sfx.Play(Sfx.Howl);
            foreach (var o in foxes)
            {
                if (o == f || !o.alive || o.pack != f.pack || (o.state != FoxState.Idle && o.state != FoxState.Return)) continue;
                if (Js.Dist(o.x, o.z, f.x, f.z) > CB.packCallRadius) continue;
                o.state = FoxState.Chase; o.cd = 0.4f + Random.value * 0.5f;
                if (hud != null) hud.FloatText(new Vector3(o.x, o.y + 2.2f, o.z), "!", Hud.FloatKind.Hurt);
            }
        }

        bool PackIsGroup(Fox f)
        {
            if (f.pack < 0) return false;
            int n = 0; foreach (var o in foxes) if (o.pack == f.pack) n++;
            return n > 1;
        }

        void UpdateFoxes(float dt)
        {
            var h = hero;
            bool heroActive = mode == Mode.Explore || mode == Mode.Calling;
            float hr = HeroR;
            foreach (var f in foxes)
            {
                if (!f.alive) continue;
                f.hitT = Mathf.Max(0, f.hitT - dt);
                f.lunge = Mathf.Max(0, f.lunge - dt);
                f.cd -= dt;
                float dh = Js.Dist(f.x, f.z, h.x, h.z);
                if (dh > 90 && f.state == FoxState.Idle) continue;
                f.moving = false;
                bool canSee = heroActive && !h.air && SameLevel(f.y, h.y);
                float fromHome = Js.Dist(f.x, f.z, f.homeX, f.homeZ);
                if (f.howlT > 0)
                {
                    f.howlT -= dt; if (f.state == FoxState.Windup) f.state = FoxState.Chase;
                    f.rot = Js.FaceYaw(h.x - f.x, h.z - f.z); f.y = Gh(f.x, f.z);
                    continue;
                }
                // foxes defend their ground: walk close to a calm fox and it attacks
                if (canSee && (f.state == FoxState.Idle || f.state == FoxState.Return) && dh < CB.foxGround + f.r)
                {
                    f.state = FoxState.Chase; f.heroHitT = GameTime; f.cd = Mathf.Max(f.cd, 0.35f);
                    sfx.Play(Sfx.Growl);
                    if (hud != null) hud.FloatText(new Vector3(f.x, f.y + 2.2f, f.z), "!", Hud.FloatKind.Hurt);
                }
                switch (f.state)
                {
                    case FoxState.Idle:
                        f.wait -= dt;
                        if (f.wait <= 0) { f.wait = Js.Rand(2, 5); float w = PackIsGroup(f) ? CB.packWander : CB.soloWander; f.tx = f.homeX + Js.Rand(-w, w); f.tz = f.homeZ + Js.Rand(-w, w); }
                        f.moving = WalkToward(f, f.tx, f.tz, 1.8f, dt, ref f.rot);
                        break;
                    case FoxState.Chase:
                    {
                        if (!canSee || fromHome > CB.foxLeash || dh > CB.foxAggro * 1.8f) { f.state = FoxState.Return; break; }
                        float reach = f.r + hr + 1.1f;
                        var sl = FoxSlots[f.id % FoxSlots.Length];
                        float sx = h.x + sl.x * reach * 0.85f, sz = h.z + sl.y * reach * 0.85f;
                        float ds = Js.Dist(f.x, f.z, sx, sz);
                        if (ds > 0.2f)
                        {
                            float sp = dh < reach * 1.6f ? CB.foxSpeed * 0.75f : CB.foxSpeed;
                            f.moving = WalkToward(f, sx, sz, sp, dt, ref f.rot);
                            // its flanking spot is up a cliff it can't climb: come straight at the hero instead
                            if (!f.moving && dh > reach) f.moving = WalkToward(f, h.x, h.z, sp, dt, ref f.rot);
                        }
                        if (dh < reach * 1.2f) f.rot = Js.FaceYaw(h.x - f.x, h.z - f.z);
                        if (dh < reach + 0.35f && ds < 1.2f && f.cd <= 0)
                        {
                            float ux = (h.x - f.x) / (dh > 0 ? dh : 1), uz = (h.z - f.z) / (dh > 0 ? dh : 1);
                            f.bx = f.x + ux * (dh - hr * 0.3f); f.bz = f.z + uz * (dh - hr * 0.3f);
                            f.state = FoxState.Windup; f.t = CB.foxWindup;
                        }
                        break;
                    }
                    case FoxState.Windup:
                        f.t -= dt;
                        f.rot = Js.FaceYaw(f.bx - f.x, f.bz - f.z);
                        if (f.t <= 0)
                        {
                            f.lunge = 0.22f; sfx.Play(Sfx.Bite);
                            slashes.Add(new Slash { x = f.bx, z = f.bz, y = f.y, yaw = f.rot, life = 0.3f });
                            if (config.fx != null) Fx(config.fx.foxBite, f.bx, f.y + 0.7f, f.bz, 1, f.rot);
                            if (heroActive && !h.air && SameLevel(f.y, h.y) && Js.Dist(h.x, h.z, f.bx, f.bz) < CB.foxBiteRange + hr * 0.4f)
                            {
                                HurtHero(Js.Round(CB.foxDamage * PG.DmgScale(f.k)), 0.22f);
                                Burst(h.x, h.y + 1.2f * stats.scale, h.z, new Vector4(0.9f, 0.15f, 0.1f, 1), 6, 4, 0.18f, 0.5f, 4);
                            }
                            f.state = FoxState.Recover; f.t = 0.45f; f.cd = CB.foxCooldown;
                        }
                        break;
                    case FoxState.Recover:
                        f.t -= dt;
                        if (f.t > 0.2f) LevelWalk(f, f.x + Mathf.Sin(f.rot) * 3.5f * dt, f.z + Mathf.Cos(f.rot) * 3.5f * dt);
                        if (f.t <= 0) f.state = FoxState.Chase;
                        break;
                    case FoxState.Return:
                        f.hp = Mathf.Min(f.maxHp, f.hp + f.maxHp * 0.25f * dt);
                        if (f.hp >= f.maxHp) f.called = false;
                        f.moving = WalkToward(f, f.homeX, f.homeZ, 4.5f, dt, ref f.rot);
                        if (fromHome < 1.5f || !f.moving) f.state = FoxState.Idle;
                        break;
                }
                if (SameLevel(f.y, h.y) && heroActive)
                {
                    float min = f.r + hr, d = Js.Dist(f.x, f.z, h.x, h.z);
                    if (d < min && d > 0.001f) LevelWalk(f, h.x + (f.x - h.x) / d * min, h.z + (f.z - h.z) / d * min);
                }
                foreach (var o in foxes)
                {
                    if (o == f || !o.alive) continue;
                    float d = Js.Dist(f.x, f.z, o.x, o.z), min = f.r + o.r + 0.2f;
                    if (d < min && d > 0.001f) LevelWalk(f, f.x + (f.x - o.x) / d * (min - d) * 0.5f, f.z + (f.z - o.z) / d * (min - d) * 0.5f);
                }
                f.y = Gh(f.x, f.z);
            }
        }
    }
}
