using UnityEngine;

namespace DropLands
{
    // Launch, flight, the meteor landing, breaking things and the loot they drop (HTML: launch, update 'flight',
    // impact, destroyObject, spawnPickups, updatePickups).
    public partial class DropLandsGame
    {
        sealed class Flight { public float sx, sy, sz, tx, ty, tz, t, dur, speed, h, spin; public bool hasCam0; public Shot cam0; }
        Flight flight;
        GameObject flightTrail;

        /// <summary>Lets the flight trail fade out where it is.</summary>
        void EndTrail()
        {
            if (flightTrail == null) return;
            foreach (var ps in flightTrail.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(flightTrail, 1.5f);
            flightTrail = null;
        }

        void Launch()
        {
            hero.combo = 0;
            float dist = Mathf.Max(AM.minShot, aim.power * stats.range);
            float tx = Mathf.Clamp(aim.dx * dist, WR.minX + 3, WR.maxX - 3), tz = Mathf.Clamp(aim.dz * dist, WR.minZ + 3, WR.maxZ - 3);
            float d = Js.Hypot(tx, tz);
            float dur = AM.FlightTime(d, PG.Majors(save.sling));
            flight = new Flight
            {
                sx = hero.x, sy = hero.y, sz = hero.z, tx = tx, tz = tz, ty = Gh(tx, tz), dur = dur, speed = d / dur,
                h = AM.arcBase + Mathf.Min(d, AM.arcCapM) * AM.arcPerM,
                spin = Js.Rand(AM.spin.x, AM.spin.y) * (Random.value < 0.5f ? -1 : 1),
            };
            hero.yaw = Js.FaceYaw(aim.dx, aim.dz);
            mode = Mode.Flight; aim = null;
            save.launches++;
            sfx.Play(Sfx.Launch);
            if (config.fx != null)
            {
                Fx(config.fx.launch, hero.x, hero.y, hero.z, 1, hero.yaw);
                EndTrail();
                flightTrail = Fx(config.fx.flightTrail, hero.x, hero.y + 1, hero.z);
                if (flightTrail != null) Destroy(flightTrail, dur + 3f);
            }
            if (hud != null) hud.Refresh();
        }

        void StepFlight(float dt)
        {
            var f = flight; var h = hero;
            f.t += dt;
            float u = Mathf.Min(1, f.t / f.dur);
            h.x = Mathf.Lerp(f.sx, f.tx, u); h.z = Mathf.Lerp(f.sz, f.tz, u);
            h.y = Mathf.Lerp(f.sy, f.ty, u) + 4 * f.h * u * (1 - u);
            h.rx = u * f.spin; h.rz = Mathf.Sin(u * 9) * 0.4f;
            if (flightTrail != null) flightTrail.transform.position = Js.ToUnity(h.x, h.y + 1, h.z);
            float fast = Mathf.Clamp01((f.speed - 35) / 70);
            if (Random.value < dt * 30 * (1 - fast)) Burst(h.x, h.y, h.z, new Vector4(1, 1, 1, 0.6f), 1, 0.5f, 0.35f, 0.5f, 0, Prim.Sphere);
            if (fast > 0 && u < 0.97f)
            {
                float vx = (f.tx - f.sx) / f.dur, vz = (f.tz - f.sz) / f.dur, vy = ((f.ty - f.sy) + 4 * f.h * (1 - 2 * u)) / f.dur;
                float vl = Js.Hypot(vx, vy, vz); if (vl < 1e-3f) vl = 1;
                int n = Mathf.RoundToInt(1 + fast * 5);
                for (int i = 0; i < n; i++)
                    streaks.Add(new Streak { x = h.x + Js.Rand(-2.5f, 2.5f), y = h.y + Js.Rand(-1.5f, 2.5f), z = h.z + Js.Rand(-2.5f, 2.5f), dx = vx / vl, dy = vy / vl, dz = vz / vl, len = 2 + fast * 6, life = 0.18f });
            }
            if (u >= 1)
            {
                h.x = f.tx; h.z = f.tz; h.y = f.ty; h.rx = 0; h.rz = 0; h.vy = 0; h.air = false;
                mode = Mode.Explore;
                EndTrail();
                float d = Js.Hypot(f.tx, f.tz);
                if (d > save.best) save.best = d;
                Impact(f.tx, f.tz);
                if (hud != null) hud.Refresh();
            }
        }

        void Impact(float x, float z)
        {
            float wet = terrain.WaterAt(x, z, CB.waterSinkIn, out var lake), dry = Mathf.Pow(1 - wet, 1.5f);
            if (lake != null && dry < CB.waterNoBlast) { WaterSplash(x, z, lake, 1); Persist(); return; }
            float rad = (float)Js.RoundTo(stats.shock * dry, 2);
            camPullT0 = GameTime; camPullExtra = Mathf.Max(CS.pullMin, rad * 2 * CS.pullPad - CS.walkWidth);
            if (lake != null) WaterSplash(x, z, lake, 1 - dry);
            float p = stats.impact * dry, heavy = Mathf.Max(0, p - 1);
            shake = 0.7f + rad * 0.04f + 0.3f * heavy; hitstop = Mathf.Min(0.17f, 0.1f + 0.035f * heavy);
            sfx.Play(rad > 10 ? Sfx.BoomBig : Sfx.Boom);
            rings.Add(new Ring { x = x, z = z, max = rad, life = 0.45f, col = (Vector4)TH.blastRing });
            rings.Add(new Ring { x = x, z = z, max = rad * 1.25f, life = 0.7f, col = (Vector4)TH.blastRingOuter });
            if (heavy > 0)
            {
                rings.Add(new Ring { x = x, z = z, max = rad * 0.9f, life = 0.3f, col = new Vector4(0.55f, 0.2f, 0.08f, 1) });
                rings.Add(new Ring { x = x, z = z, max = rad * (1.05f + 0.05f * Mathf.Min(2, heavy)), t = -0.12f, life = 0.55f + 0.1f * Mathf.Min(2, heavy), col = new Vector4(1, 0.55f, 0.2f, 1) });
            }
            craters.Add(new Crater { x = x, z = z, r = rad, t = Js.NowMs, p = p });
            if (craters.Count > WR.craterMax) craters.RemoveAt(0);
            float gy = Gh(x, z);
            if (config.fx != null)
            {
                Fx(config.fx.landing, x, gy, z, rad / 10f);
                if (heavy > 0) Fx(config.fx.landingHeavy, x, gy, z, rad / 10f);
            }
            Burst(x, gy + 0.5f, z, (Vector4)TH.blastDirt, Mathf.RoundToInt(30 * (1 + 0.4f * heavy)), rad * 1.4f * (1 + 0.1f * heavy), 0.45f, 1.3f, 10 + 3 * heavy);
            Burst(x, gy + 0.5f, z, (Vector4)TH.blastSparks, Mathf.RoundToInt(14 * (1 + 0.4f * heavy)), rad, 0.3f, 0.6f, 6);
            if (heavy > 0) Burst(x, gy + 0.4f, z, new Vector4(0.35f, 0.27f, 0.2f, 1), Mathf.RoundToInt(12 * Mathf.Min(2, heavy)), rad * 0.7f, 0.55f, 0.9f, 14);
            // the shockwave only hits things on the level you land on; it deals damage instead of wiping everything
            float shock = stats.blastDamage * CB.shockMult * p;
            foreach (var o in QueryStatic(x, z, rad, tmp).ToArray())
            {
                if (!o.alive || o.def.kind == EntityKind.Altar || !SameLevel(o.y, gy, 3)) continue;
                o.hp -= shock;
                if (o.hp <= 0) DestroyThing(o, false); else o.hitT = 0.4f;
            }
            foreach (var a in animals)
            {
                if (!a.alive || Js.Dist(a.x, a.z, x, z) >= rad + a.r || !SameLevel(a.y, gy, 3)) continue;
                a.hp -= shock; ScareAnimal(a, x, z);
                if (a.hp <= 0) DestroyThing(a, false); else a.hitT = 0.4f;
            }
            blastGrowl = false; inBlast = true;
            foreach (var f in foxes) if (f.alive && Js.Dist(f.x, f.z, x, z) < rad + f.r && SameLevel(f.y, gy, 3)) DamageFox(f, shock, true);
            inBlast = false;
            Persist();
        }

        void WaterSplash(float x, float z, WorldLayout.Lake lake, float k)
        {
            float wy = lake.y + 0.35f;
            sfx.Play(Sfx.Splash, 1.1f - 0.3f * k);
            if (config.fx != null) Fx(config.fx.waterSplash, x, wy, z, 0.6f + 0.4f * k);
            Burst(x, wy, z, new Vector4(0.62f, 0.82f, 1, 0.9f), Mathf.RoundToInt(10 + 34 * k), 2 + 5 * k, 0.32f, 1.1f, 8 + 10 * k);
            for (int i = 0; i < 3; i++) rings.Add(new Ring { x = x, z = z, max = (3 + 4 * k) * (1 + i * 0.5f), t = -i * 0.12f, life = 0.9f, col = new Vector4(0.85f, 0.95f, 1, 1) });
            hitstop = Mathf.Max(hitstop, 0.04f);
            shake = Mathf.Max(shake, 0.25f * k);
        }

        /// <summary>destroyObject(): one piece of loot worth the whole object, chunks, and it stays gone until it regrows.</summary>
        void DestroyThing(Thing o, bool byHand)
        {
            if (!o.alive) return;
            o.alive = false; o.destroyedAt = Js.NowMs; o.hitT = 0; o.grow = -1;
            save.SetDestroyed(o.id, o.destroyedAt);
            var def = o.def;
            float hand = byHand && def.handLootApplies ? WR.handLoot : 1;
            int value = def.objectWorth * PG.LootValue(def.lootBase * hand, o.lk);
            float gy = o is Fox || o is Animal ? Gh(o.x, o.z) : o.y;
            if (def.drops != null) SpawnPickups(def.drops.kind, o.x, o.z, 1, value, true, PG.LootLook(o.lk));
            Burst(o.x, gy + def.breakChunkHeight, o.z, (Vector4)def.breakChunks, def.breakChunkCount, def.breakChunkSpeed, def.breakChunkSize, def.breakChunkLife, def.breakChunkUp);
            FxOf(config.Visual(def), true, o.x, gy, o.z);
            if (o is Fox) sfx.Play(Sfx.Kill);
            if (!(o is Animal) && !(o is Fox)) SyncThingView(o, true);
        }

        void SpawnPickups(ResourceKind kind, float x, float z, int count, int value, bool far, int look)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2, s = Js.Rand(1.5f, 4.5f);
                pickups.Add(new Pickup { kind = kind, x = x, y = Gh(x, z) + 1, z = z, vx = Mathf.Cos(a) * s, vy = Js.Rand(5, 9), vz = Mathf.Sin(a) * s, value = value, far = far, look = look, rot = Random.value * 6, seed = Random.value * 10 });
            }
        }

        void UpdatePickups(float dt)
        {
            var h = hero;
            pickComboT -= dt;
            if (pickComboT <= 0) pickCombo = 0;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i];
                p.t += dt;
                if (p.st == 0)
                {
                    p.vy -= 22 * dt;
                    p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt;
                    if (terrain.InLake(p.x, p.z, 0.8f)) { var w = terrain.ShoreOf(p.x, p.z, 1.4f); p.x = w.x; p.z = w.y; p.vx *= -0.3f; p.vz *= -0.3f; }
                    float fy = Gh(p.x, p.z) + 0.8f;
                    if (p.y <= fy && p.vy < 0) { p.y = fy; p.st = 1; }
                }
                else if (p.st == 1)
                {
                    if (mode == Mode.Explore && Js.Dist(p.x, p.z, h.x, h.z) < (p.far ? WR.magnetObject : WR.magnetOther)) { p.st = 2; p.ft = 0; }
                }
                else
                {
                    float ty = h.y + 1.3f * stats.scale;
                    float dx = h.x - p.x, dy = ty - p.y, dz = h.z - p.z, d = Js.Hypot(dx, dy, dz);
                    p.ft += dt;
                    float sp = 10 + p.ft * 20;
                    bool exploring = mode == Mode.Explore || mode == Mode.Calling;
                    if (d < 0.5f || sp * dt >= d || !exploring)
                    {
                        if (exploring)
                        {
                            bag.Add(p.kind, p.value);
                            if (config.fx != null) Fx(config.fx.pickupCollect, h.x, ty, h.z);
                            pickCombo++; pickComboT = 0.5f;
                            sfx.Play(Sfx.Pick, 1f + (pickCombo % 8) * 0.1f);
                            if (hud != null) { hud.FloatText(new Vector3(h.x, h.y + 3.2f * stats.scale, h.z), $"+{Js.Fmt(p.value)}", Hud.FloatKind.GainSmall, 0, config.Resource(p.kind).icon); hud.Refresh(); }
                        }
                        if (p.go != null) Destroy(p.go);
                        pickups.RemoveAt(i);
                        continue;
                    }
                    p.x += dx / d * sp * dt; p.y += dy / d * sp * dt; p.z += dz / d * sp * dt;
                }
            }
        }
    }
}
