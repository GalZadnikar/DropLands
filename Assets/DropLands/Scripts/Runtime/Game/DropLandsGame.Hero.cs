using UnityEngine;

namespace DropLands
{
    // The hero in the field (HTML: updateHeroMovement, walkTo, updateWater, pickTarget, updateAttack, heroHit,
    // hitTarget, swordChop, hurtHero, die, dropLoot, updateDrop, callEagle).
    public partial class DropLandsGame
    {
        enum TargetKind { None, Fox, Animal, Static }
        Thing heroTarget;

        void UpdateHeroMovement(float dt)
        {
            var h = hero;
            float mx = 0, mz = 0;
            if (joy != null) { mx = joy.x; mz = joy.y; }
            float mag = Js.Hypot(mx, mz);
            h.moving = mag > 0.15f;
            if (h.moving)
            {
                float slow = terrain.WaterAt(h.x, h.z, CB.waterSinkIn, out _) > 0 ? CB.waterSpeed : 1;
                float sp = CB.playerSpeed * Mathf.Min(1, mag) * slow;
                WalkTo(h.x + mx / mag * sp * dt, h.z + mz / mag * sp * dt, h.y);
                ComboMove(true, dt, sp * dt);
                if (h.swing <= 0) h.yaw = Js.FaceYaw(mx, mz);
                h.walk += dt * 14;
            }
            else { h.walk = Js.Damp(h.walk, Mathf.Round(h.walk / Mathf.PI) * Mathf.PI, 12, dt); ComboMove(false, dt, 0); }
            // collisions with solid things on the same level
            float hr = HeroR, px = h.x, pz = h.z;
            foreach (var o in QueryStatic(h.x, h.z, hr + 0.5f, tmp))
            {
                if (!o.alive || !SameLevel(o.y, h.y)) continue;
                float dx = h.x - o.x, dz = h.z - o.z, d = Js.Hypot(dx, dz), min = hr + o.r;
                if (d < min && d > 0.001f) { h.x = o.x + dx / d * min; h.z = o.z + dz / d * min; }
            }
            h.x = Mathf.Clamp(h.x, WR.minX, WR.maxX); h.z = Mathf.Clamp(h.z, WR.minZ, WR.maxZ);
            if (Gh(h.x, h.z) > h.y + CB.stepUp) { h.x = px; h.z = pz; }
            float g = Gh(h.x, h.z);
            if (!h.air && h.y > g + CB.stepUp) { h.air = true; h.vy = CB.hopOff; h.fallFrom = h.y; }
            UpdateWater(dt);
            if (h.air)
            {
                h.vy -= CB.gravity * dt; h.y += h.vy * dt;
                if (h.y <= g)
                {
                    h.y = g; h.air = false;
                    float drop = h.fallFrom - g;
                    Burst(h.x, g + 0.2f, h.z, new Vector4(0.7f, 0.62f, 0.5f, 1), 8 + Mathf.RoundToInt(drop), 4, 0.25f, 0.5f, 3);
                    if (drop > 3) { shake = Mathf.Max(shake, 0.25f); sfx.Play(Sfx.Heavy, 0.7f); }
                }
            }
            else h.y = g;
        }

        bool WalkTo(float nx, float nz, float feetY)
        {
            var h = hero;
            bool Ok(float x, float z) => Gh(x, z) <= feetY + CB.stepUp;
            if (Ok(nx, nz)) { h.x = nx; h.z = nz; return true; }
            if (Ok(nx, h.z)) { h.x = nx; return true; }
            if (Ok(h.x, nz)) { h.z = nz; return true; }
            return false;
        }

        void UpdateWater(float dt)
        {
            var h = hero;
            float k = mode == Mode.Explore && !h.air ? terrain.WaterAt(h.x, h.z, CB.waterSinkIn, out _) : 0;
            float was = h.sink;
            h.sink = Js.Damp(was, k, 10, dt);
            if (k > 0.05f && was <= 0.05f) { Burst(h.x, Gh(h.x, h.z) + 0.6f, h.z, new Vector4(0.6f, 0.8f, 1, 1), 18, 4, 0.2f, 0.7f, 6); sfx.Play(Sfx.Splash, 1.3f, 0.5f); }
            if (k < 0.5f) { h.drownT = 0; h.drownAcc = 0; return; }
            h.drownAcc += stats.maxHp * CB.waterDrain * dt;
            h.drownT += dt;
            if (h.drownT >= 0.5f && h.drownAcc >= 1) { int d = Mathf.FloorToInt(h.drownAcc); h.drownAcc -= d; h.drownT = 0; HurtHero(d, 0.05f); }
        }

        // ---- the heavy-attack combo (heavy.js) ----
        void ComboMove(bool moving, float dt, float dist)
        {
            var h = hero;
            if (!moving) { h.comboMoveT = 0; h.comboMoveD = 0; return; }
            h.comboMoveT += dt; h.comboMoveD += dist;
            if (stats.weapon.isHands || h.combo == 0) return;
            if (h.comboMoveT > CB.swordGraceTime || h.comboMoveD > CB.swordGraceDist) h.combo = 0;
        }

        bool ComboAttack()
        {
            var h = hero;
            if (stats.weapon.isHands) { h.combo = 0; return false; }
            h.combo++;
            if (h.combo >= CB.heavyEvery) { h.combo = 0; return true; }
            return false;
        }

        public bool HeavyReady => !stats.weapon.isHands && hero.combo == CB.heavyEvery - 1;

        // ---- attacking ----
        static bool FoxHostile(Fox f) => f.state == FoxState.Chase || f.state == FoxState.Windup || f.state == FoxState.Recover;

        float Gap(Thing o) => Js.Dist(hero.x, hero.z, o.x, o.z) - HeroR - o.r;

        Thing PickTarget(out TargetKind kind)
        {
            var h = hero;
            Thing best = null; float bestD = float.MaxValue; kind = TargetKind.None;
            foreach (var f in foxes)
            {
                if (!f.alive || !FoxHostile(f) || !SameLevel(f.y, h.y)) continue;
                float d = Gap(f); if (d < CB.reachFox && d < bestD) { best = f; bestD = d; kind = TargetKind.Fox; }
            }
            if (best != null) return best;
            foreach (var f in foxes)
            {
                if (!f.alive || FoxHostile(f) || !SameLevel(f.y, h.y)) continue;
                float d = Gap(f); if (d < CB.reachFox && d < bestD) { best = f; bestD = d; kind = TargetKind.Fox; }
            }
            if (best != null) return best;
            foreach (var a in animals)
            {
                if (!a.alive || !SameLevel(a.y, h.y)) continue;
                float d = Gap(a); if (d < CB.reachAnimal && d < bestD) { best = a; bestD = d; kind = TargetKind.Animal; }
            }
            foreach (var o in QueryStatic(h.x, h.z, HeroR + CB.reachStatic + 2, tmp))
            {
                if (!o.alive || !SameLevel(o.y, h.y) || o.def.kind == EntityKind.Altar) continue;
                float d = Gap(o); if (d < CB.reachStatic && d < bestD) { best = o; bestD = d; kind = TargetKind.Static; }
            }
            return best;
        }

        void UpdateAttack(float dt)
        {
            var h = hero;
            h.attackCd -= dt;
            if (HeavyReady && Random.value < dt * 10)
                Burst(h.x - Mathf.Sin(h.yaw) * 0.6f, h.y + 1.3f * stats.scale, h.z - Mathf.Cos(h.yaw) * 0.6f, (Vector4)TH.heavySpark, 1, 1.2f, 0.1f, 0.4f, 1.5f);
            if (h.attackCd > 0 || h.air) return;
            var t = PickTarget(out var kind);
            if (t == null) return;
            h.attackCd = stats.weapon.interval;
            bool heavy = ComboAttack();
            h.yaw = Js.FaceYaw(t.x - h.x, t.z - h.z);
            h.swing = 1;
            heroRig.Attack();
            if (heavy)
            {
                HitTarget(t, kind, Js.Round(stats.damage * CB.swordHeavyMult));
                if (config.fx != null) Fx(config.fx.heavyHit, t.x, Gh(t.x, t.z) + 1, t.z, 1, h.yaw);
                hitstop = Mathf.Max(hitstop, CB.heavyHitstop);
                shake = Mathf.Max(shake, CB.heavyShake);
                sfx.Play(Sfx.Heavy);
                Burst(h.x, Gh(h.x, h.z) + 1, h.z, (Vector4)TH.heavySpark, 10, 6, 0.2f, 0.45f, 5);
                float R0 = HeroR + 1.2f;
                for (int i = -1; i <= 1; i++) { float yy = h.yaw + i * 0.12f; slashes.Add(new Slash { x = h.x - Mathf.Sin(yy) * R0, z = h.z - Mathf.Cos(yy) * R0, y = h.y, yaw = yy, life = 0.34f, heavy = true }); }
                h.heavyT = 0.32f;
            }
            else HitTarget(t, kind, stats.damage);
        }

        void HitTarget(Thing o, TargetKind kind, int dmg)
        {
            if (kind == TargetKind.Fox) { DamageFox((Fox)o, dmg, false); return; }
            o.hp -= dmg; o.hitT = 0.3f;
            float gy = kind == TargetKind.Animal ? Gh(o.x, o.z) : o.y;
            if (hud != null) hud.FloatText(new Vector3(o.x, gy + o.def.labelHeight, o.z), "-" + Js.Fmt(dmg), Hud.FloatKind.Damage);
            if (kind == TargetKind.Animal) { ScareAnimal((Animal)o, hero.x, hero.z); sfx.Play(Sfx.Hit); }
            else sfx.Play(Sfx.Chop);
            Burst(o.x, Gh(o.x, o.z) + 1, o.z, (Vector4)o.def.hitChunks, 4, 4, 0.2f, 0.5f, 4);
            FxOf(config.Visual(o.def), false, o.x, gy, o.z);
            if (o.hp <= 0) { DestroyThing(o, true); Persist(); }
        }

        // ---- getting hurt, dying, the pile you leave behind ----
        public void HurtHero(int dmg, float shk = 0.5f)
        {
            if (mode != Mode.Explore && mode != Mode.Calling) return;
            var h = hero;
            if (mode == Mode.Calling && dmg > 0) StopCall();
            h.hp -= dmg; h.flash = 0.15f;
            shake = Mathf.Max(shake, shk);
            if (hud != null) { hud.FloatText(new Vector3(h.x, h.y + 3.4f * stats.scale, h.z), "-" + Js.Fmt(dmg), Hud.FloatKind.Hurt); hud.HurtFlash(); }
            sfx.Play(Sfx.Hurt);
            heroRig.Hit();
            if (config.fx != null) Fx(config.fx.heroHurt, h.x, h.y + 1.2f * stats.scale, h.z);
            if (h.hp <= 0) Die();
        }

        void Die()
        {
            var h = hero;
            mode = Mode.Dead;
            h.hp = 0;
            sfx.Play(Sfx.Death);
            Burst(h.x, h.y + 1, h.z, new Vector4(0.9f, 0.2f, 0.2f, 1), 20, 6, 0.3f, 1.2f, 7);
            if (config.fx != null) Fx(config.fx.heroDeath, h.x, h.y, h.z);
            // what you carried drops here: half of each resource waits under a beacon (drop.js)
            var keep = new Bag(); int lost = 0;
            foreach (ResourceKind k in System.Enum.GetValues(typeof(ResourceKind)))
            {
                int v = bag.Get(k), kept = Js.Round(v * CB.dropKeep);
                keep.Add(k, kept); lost += v - kept;
            }
            float x = h.x, z = h.z;
            if (terrain.InLake(x, z, 1)) { var s = terrain.ShoreOf(x, z, 2); x = s.x; z = s.y; }
            if (keep.Total > 0)
            {
                if (save.hasDrop && save.dropBag.Total > keep.Total * CB.dropSimilar) lost += keep.Total;
                else { if (save.hasDrop) lost += save.dropBag.Total; save.hasDrop = true; save.dropX = x; save.dropZ = z; save.dropBag = keep; save.dropT = Js.NowMs; }
            }
            DeathLost = lost;
            save.deaths++;
            bag.Clear();
            Persist();
            deathPanelT = 0.7f;
            if (hud != null) hud.Refresh();
        }

        public void Respawn() { if (hud != null) hud.ShowDeath(false); ToBase(); }

        void UpdateDrop()
        {
            var h = hero;
            if (!save.hasDrop || h.air || !h.moving || !SameLevel(h.y, Gh(save.dropX, save.dropZ))) return;
            if (Js.Dist(h.x, h.z, save.dropX, save.dropZ) > CB.dropReach + HeroR + 0.5f) return;
            bag.wood += save.dropBag.wood; bag.stone += save.dropBag.stone; bag.meat += save.dropBag.meat;
            save.hasDrop = false; save.dropBag = new Bag();
            float gy = Gh(save.dropX, save.dropZ);
            Burst(save.dropX, gy + 1, save.dropZ, new Vector4(1, 0.6f, 0.45f, 1), 24, 6, 0.22f, 1.2f, 9);
            beams.Add(new BeamFx { x = save.dropX, z = save.dropZ, life = 0.8f, col = new Vector4(1, 0.55f, 0.45f, 1) });
            sfx.Play(Sfx.Treasure);
            Persist();
            if (hud != null) hud.Refresh(true);
        }

        // ---- going home: call (stand still), then the trip home (the eagle comes in a later pass) ----
        sealed class Carry { public float t, dur, sx, sy, sz; }
        Carry carry;
        public bool CanCallHome => WR.callHomeFromStart && (mode == Mode.Explore || mode == Mode.Calling);
        public float CallProgress => mode == Mode.Calling ? Mathf.Clamp01(callT / WR.callTime) : 0;

        public void ToggleCall()
        {
            if (mode == Mode.Calling) { StopCall(); return; }
            if (mode != Mode.Explore || hero.air) return;
            mode = Mode.Calling; callT = 0;
            sfx.Play(Sfx.Horn);
            if (hud != null) hud.Refresh();
        }

        void StopCall() { if (mode == Mode.Calling) { mode = Mode.Explore; callT = 0; if (hud != null) hud.Refresh(); } }

        void UpdateCall(float dt)
        {
            if (joy != null && Js.Hypot(joy.x, joy.y) > 0.15f) { StopCall(); return; }
            hero.moving = false;
            callT += dt;
            if (callT >= WR.callTime)
            {
                float d = Js.Hypot(hero.x, hero.z);
                carry = new Carry { t = 0, dur = Mathf.Clamp(WR.carryMin + d * WR.carryPerM, WR.carryMin, WR.carryMax), sx = hero.x, sy = hero.y, sz = hero.z };
                mode = Mode.Carry;
                sfx.Play(Sfx.Launch, 0.8f);
                Burst(hero.x, hero.y + 0.5f, hero.z, new Vector4(1, 1, 1, 0.6f), 12, 4, 0.3f, 0.6f, 6, Prim.Sphere);
            }
        }

        void UpdateCarry(float dt)
        {
            var c = carry; var h = hero;
            c.t += dt;
            float u = Mathf.Clamp01(c.t / c.dur), e = u * u * (3 - 2 * u);
            var rest = SlingRest();
            h.x = Mathf.Lerp(c.sx, rest.x, e); h.z = Mathf.Lerp(c.sz, rest.z, e);
            h.y = Mathf.Lerp(c.sy, rest.y - CB.hip * stats.scale, e) + Mathf.Sin(u * Mathf.PI) * (14 + Js.Hypot(c.sx, c.sz) * 0.05f);
            h.yaw = Js.FaceYaw(-c.sx, -c.sz); h.rx = 0;
            if (u >= 1) DeliverHome();
        }
    }
}
