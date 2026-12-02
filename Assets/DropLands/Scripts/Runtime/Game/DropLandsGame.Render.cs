using UnityEngine;

namespace DropLands
{
    // Effects, the camera and drawing (HTML: particle, updateEffects, updateCamera, render, drawAimGuide).
    public partial class DropLandsGame
    {
        public struct Shot { public float ex, ey, ez, tx, ty, tz; }
        Shot camCur;
        float camDist = 25;
        bool camSnap;
        float camPullT0 = -999, camPullExtra;

        // ---------------------------------------------------------------- effects
        void Burst(float x, float y, float z, Vector4 col, int n = 6, float speed = 6, float size = 0.3f, float life = 0.9f, float up = 6, Prim mesh = Prim.Box)
        {
            if (mesh == Prim.Box && config.fx != null && config.fx.builtinChunks < 1f)
            {
                n = Mathf.CeilToInt(n * config.fx.builtinChunks);
                if (n <= 0) return;
            }
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2, s = speed * (0.4f + Random.value * 0.8f);
                particles.Add(new Particle { x = x, y = y, z = z, vx = Mathf.Cos(a) * s, vy = up * (0.5f + Random.value), vz = Mathf.Sin(a) * s, col = col, size = size * (0.6f + Random.value * 0.8f), life = life, max = life, rot = Random.value * 6, spin = Js.Rand(-10, 10), mesh = mesh });
            }
        }

        /// <summary>Spawns a particle prefab at a spot given in HTML coordinates (yaw in HTML radians).</summary>
        GameObject Fx(FxSet.Fx fx, float x, float y, float z, float scaleMul = 1, float yaw = 0, Transform follow = null)
        {
            if (fx == null || fx.prefab == null) return null;
            var rot = Js.Yaw(yaw);
            var go = Instantiate(fx.prefab, Js.ToUnity(x, y, z) + rot * fx.offset, rot, follow != null ? follow : root);
            go.transform.localScale = fx.prefab.transform.localScale * (fx.scale * scaleMul);
            QuietFx(go);
            Destroy(go, Mathf.Max(0.2f, fx.life));
            return go;
        }

        /// <summary>Makes every particle system of a spawned effect follow its size, and silences pack sounds unless asked for.</summary>
        void QuietFx(GameObject go)
        {
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.scalingMode = ParticleSystemScalingMode.Hierarchy; }
            if (config.fx != null && config.fx.playPrefabSounds && !Muted) return;
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
        }

        void FxOf(EntityVisual vis, bool breaking, float x, float y, float z)
        {
            var prefab = vis == null ? null : breaking ? vis.breakFx : vis.hitFx;
            if (prefab == null) return;
            var go = Instantiate(prefab, Js.ToUnity(x, y + (breaking ? 0 : vis.hitFxHeight), z), Quaternion.identity, root);
            go.transform.localScale = prefab.transform.localScale * vis.fxScale;
            QuietFx(go);
            Destroy(go, breaking ? 5f : 3f);
        }

        void UpdateEffects(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.life -= dt;
                if (p.life <= 0) { particles.RemoveAt(i); continue; }
                p.vy -= 20 * dt;
                p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt; p.rot += p.spin * dt;
                float floor = Gh(p.x, p.z) + 0.1f;
                if (p.y < floor) { p.y = floor; p.vy *= -0.3f; p.vx *= 0.7f; p.vz *= 0.7f; }
                particles[i] = p;
            }
            for (int i = rings.Count - 1; i >= 0; i--) { var r = rings[i]; r.t += dt; if (r.t > r.life) rings.RemoveAt(i); else rings[i] = r; }
            for (int i = beams.Count - 1; i >= 0; i--) { var b = beams[i]; b.t += dt; if (b.t > b.life) beams.RemoveAt(i); else beams[i] = b; }
            for (int i = slashes.Count - 1; i >= 0; i--) { var s = slashes[i]; s.t += dt; if (s.t > s.life) slashes.RemoveAt(i); else slashes[i] = s; }
            for (int i = streaks.Count - 1; i >= 0; i--) { var s = streaks[i]; s.t += dt; if (s.t > s.life) streaks.RemoveAt(i); else streaks[i] = s; }
        }

        // ---------------------------------------------------------------- camera shots
        Shot ShotBase()
        {
            float p = aim != null ? aim.pull : 0;
            float w = aim != null ? Mathf.Min(1, p * 3) : 0;
            float dx = aim != null ? aim.dx * w * 0.5f : 0, dz = -1;
            float l = Js.Hypot(dx, dz); dx /= l; dz /= l;
            float k = ForkSize();
            float back = CS.baseBack * k + p * CS.pullBack;
            var o = new Shot { ex = -dx * back, ey = CS.baseHeight * k + p * CS.pullRise, ez = -dz * back, tx = dx * CS.baseAhead * k, ty = CS.baseLookY, tz = dz * CS.baseAhead * k };
            if (aim != null) { float u = Js.Smooth01(CS.aimFrom, CS.aimTo, Mathf.Max(10, aim.power * stats.range)); o.ey += CS.aimRise * u; o.ez += CS.aimBack * u; }
            return o;
        }

        Shot ShotChase(float x, float y, float z, float dx, float dz)
        {
            var o = new Shot { ex = x - dx * CS.chaseBack, ey = y + CS.chaseHeight, ez = z - dz * CS.chaseBack, tx = x + dx * CS.chaseAhead, tz = z + dz * CS.chaseAhead };
            o.ty = Mathf.Max(Gh(o.tx, o.tz), y - CS.chaseDrop);
            return o;
        }

        float ImpactPull()
        {
            float t = GameTime - camPullT0;
            if (t < 0 || t >= CS.pullRiseT + CS.pullHold + CS.pullSettle) return 0;
            float k = t < CS.pullRiseT ? Js.Smooth01(0, CS.pullRiseT, t) : t < CS.pullRiseT + CS.pullHold ? 1 : 1 - Js.Smooth01(CS.pullRiseT + CS.pullHold, CS.pullRiseT + CS.pullHold + CS.pullSettle, t);
            return camPullExtra * k;
        }

        Shot ShotOverview(float x, float z, float hTan)
        {
            float width = CS.walkWidth + (mode == Mode.Explore ? ImpactPull() : 0), pitch = CS.walkPitch;
            float dist = (width / 2) / hTan;
            var o = new Shot { tx = x, ty = Gh(x, z), tz = z - 2 };
            o.ex = x; o.ey = o.ty + Mathf.Sin(pitch) * dist; o.ez = o.tz + Mathf.Cos(pitch) * dist;
            return o;
        }

        static Shot Lerp(Shot a, Shot b, float k) => new Shot
        {
            ex = a.ex + (b.ex - a.ex) * k, ey = a.ey + (b.ey - a.ey) * k, ez = a.ez + (b.ez - a.ez) * k,
            tx = a.tx + (b.tx - a.tx) * k, ty = a.ty + (b.ty - a.ty) * k, tz = a.tz + (b.tz - a.tz) * k,
        };

        void UpdateCamera(float dt)
        {
            if (cam == null) return;
            float aspect = cam.aspect, vfov = CS.verticalFov * Mathf.Deg2Rad;
            float hTan = Mathf.Tan(vfov / 2) * aspect;
            var h = hero;
            float k = CS.walkFollow;
            Shot want;
            if (mode == Mode.Base || mode == Mode.Aim) { want = ShotBase(); k = CS.baseFollow; }
            else if (mode == Mode.Flight)
            {
                var f = flight;
                float u = Mathf.Min(1, f.t / f.dur), len = Js.Dist(f.tx, f.tz, f.sx, f.sz); if (len < 1e-3f) len = 1;
                var a = ShotChase(h.x, h.y, h.z, (f.tx - f.sx) / len, (f.tz - f.sz) / len);
                var b = ShotOverview(f.tx, f.tz, hTan);
                want = Lerp(a, b, Js.Smooth01(CS.landZoom.x, CS.landZoom.y, u));
                if (!f.hasCam0) { f.hasCam0 = true; f.cam0 = camCur; }
                want = Lerp(f.cam0, want, Js.Smooth01(0, 0.35f, f.t));
                k = 0;
            }
            else if (mode == Mode.Carry)
            {
                var c = carry; float u = Mathf.Clamp01(c.t / c.dur);
                var a = new Shot { ex = h.x * 0.6f, ey = h.y + 4, ez = h.z + 19, tx = h.x, ty = h.y - 3, tz = h.z - 8 };
                want = Lerp(a, ShotBase(), Js.Smooth01(0.5f, 1, u));
                k = 3 + 5 * u;
            }
            else want = ShotOverview(h.x, h.z, hTan);
            bool snapped = camSnap;
            if (camSnap) { camSnap = false; k = 0; }
            if (k == 0) camCur = want;
            else
            {
                camCur.ex = Js.Damp(camCur.ex, want.ex, k, dt); camCur.ey = Js.Damp(camCur.ey, want.ey, k, dt); camCur.ez = Js.Damp(camCur.ez, want.ez, k, dt);
                camCur.tx = Js.Damp(camCur.tx, want.tx, k, dt); camCur.ty = Js.Damp(camCur.ty, want.ty, k, dt); camCur.tz = Js.Damp(camCur.tz, want.tz, k, dt);
            }
            camDist = Js.Hypot(camCur.ex - camCur.tx, camCur.ey - camCur.ty, camCur.ez - camCur.tz);
            float sh = shake * shake * CS.shakeScale;
            if (cmRig != null && cmRig.Ready && CS.useCinemachine)
            {
                // Cinemachine: the walking view is a follow camera; every other shot is placed as computed above
                bool walking = mode == Mode.Explore || mode == Mode.Calling;
                var o = ShotOverview(h.x, h.z, hTan);
                Vector3 oe = Js.ToUnity(o.ex, o.ey, o.ez), ot = Js.ToUnity(o.tx, o.ty, o.tz);
                var shakeOff = sh > 0 ? new Vector3(Js.Rand(-sh, sh), Js.Rand(-sh, sh), Js.Rand(-sh, sh)) : Vector3.zero;
                cmRig.Frame(CS, walking, Js.ToUnity(camCur.ex, camCur.ey, camCur.ez), Js.ToUnity(camCur.tx, camCur.ty, camCur.tz),
                    ot, Quaternion.LookRotation(ot - oe, Vector3.up), Vector3.Distance(oe, ot), shakeOff, snapped, dt);
            }
            else
            {
                var eye = Js.ToUnity(camCur.ex + Js.Rand(-sh, sh), camCur.ey + Js.Rand(-sh, sh), camCur.ez + Js.Rand(-sh, sh));
                cam.fieldOfView = CS.verticalFov; cam.nearClipPlane = CS.near; cam.farClipPlane = CS.far;
                cam.transform.position = eye;
                cam.transform.LookAt(Js.ToUnity(camCur.tx, camCur.ty, camCur.tz), Vector3.up);
            }
            if (lighting != null)
            {
                var fo = TH.fogOffset;
                lighting.fogRange = (mode == Mode.Base || mode == Mode.Aim)
                    ? new Vector2(camDist + Mathf.Max(fo.x, stats.range * TH.aimFogFromRange.x), camDist + Mathf.Max(fo.y, stats.range * TH.aimFogFromRange.y + TH.aimFogFromRange.z))
                    : new Vector2(camDist + fo.x, camDist + fo.y);
            }
        }

        // ---------------------------------------------------------------- views and drawing
        void SyncThingView(Thing o, bool rebuild)
        {
            var vis = config.Visual(o.def);
            if (vis == null) return;
            if (rebuild)
            {
                if (o.view != null) { Destroy(o.view.gameObject); o.view = null; }
                if (o.deadView != null) { Destroy(o.deadView.gameObject); o.deadView = null; }
                var prefab = o.alive ? vis.Resolve(o.variant, o.tier, o.look) : vis.ResolveDead(o.variant, o.tier, o.look);
                if (prefab == null) return;
                var go = Instantiate(prefab, staticRoot);
                go.name = $"{o.def.displayName} {o.id}";
                var v = EntityView.Attach(go);
                if (o.alive) o.view = v; else o.deadView = v;
            }
            PlaceThing(o);
        }

        void PlaceThing(Thing o)
        {
            var vis = config.Visual(o.def);
            var v = o.alive ? o.view : o.deadView;
            if (v == null || vis == null) return;
            float s = o.s * vis.scale * (o.grow >= 0 ? o.grow : 1);
            float sh = o.alive && o.hitT > 0 ? Mathf.Sin(GameTime * vis.hitShakeSpeed) * o.hitT * vis.hitShake : 0;
            var t = v.transform;
            if (vis.shakeTilts)
            {
                t.position = Js.ToUnity(o.x, o.y, o.z) + vis.offset;
                t.rotation = Js.Euler(sh, o.rot, sh * 0.6f) * Quaternion.Euler(0, vis.yawOffset, 0);
            }
            else
            {
                t.position = Js.ToUnity(o.x + sh, o.y, o.z) + vis.offset;
                t.rotation = Js.Yaw(o.rot) * Quaternion.Euler(0, vis.yawOffset, 0);
            }
            t.localScale = Vector3.one * s;
            if (o.alive) v.SetFlash(o.hitT > 0.15f ? vis.hitFlash : 0);
        }

        QuadrupedRig RigFor(Thing o, EntityVisual vis, int variant, int tier)
        {
            var prefab = vis != null ? vis.Resolve(variant, tier, o.look) : null;
            if (prefab == null) return null;
            var go = Instantiate(prefab, liveRoot);
            go.name = $"{o.def.displayName} {o.id}";
            o.view = EntityView.Attach(go);
            o.visScale = vis.scale;
            return new QuadrupedRig(o.view);
        }

        void SyncHero()
        {
            int key = PG.Majors(save.body) * 10 + (save.bodyFirst ? 1 : 0);
            if (heroGo == null || key != heroKey)
            {
                if (heroGo != null) Destroy(heroGo);
                var prefab = config.hero != null ? config.hero.Resolve(Mathf.Min(4, PG.Majors(save.body)), -1, save.bodyFirst ? 1 : 0) : null;
                if (prefab != null) { heroGo = Instantiate(prefab, root); heroGo.name = "Hero"; CharacterOutline.Apply(heroGo, TH); heroRig.Bind(EntityView.Attach(heroGo), config.hero); }
                heroKey = key; weaponKey = -1;
            }
            int wkey = stats.weapon.isHands ? -1 : Mathf.Min(3, PG.Majors(stats.weaponLevel));
            if (heroGo != null && wkey != weaponKey)
            {
                weaponKey = wkey;
                var wvis = config.Visual(stats.weapon);
                var wp = wvis != null ? wvis.Resolve(wkey) : null;
                var wgo = wp != null ? Instantiate(wp) : null;
                CharacterOutline.Apply(wgo, TH);
                heroRig.SetWeapon(wgo);
            }
            if (heroGo == null) return;
            bool seated = mode == Mode.Base || mode == Mode.Aim;
            var h = hero;
            float fwd = h.heavyT > 0 ? Mathf.Sin(Mathf.PI * (1 - h.heavyT / 0.32f)) * 0.45f : 0;
            var pos = new Vector3(h.x - Mathf.Sin(h.yaw) * fwd, h.y - h.sink * CB.waterDepth, h.z - Mathf.Cos(h.yaw) * fwd);
            heroRig.Pose(pos, h.rx, h.yaw, h.rz, stats.scale, h.walk, h.swing, seated, h.flash, h.moving, mode == Mode.Flight || mode == Mode.Carry);
            heroGo.SetActive(mode != Mode.Dead);
        }

        void SyncSling()
        {
            int m = Mathf.Min(4, PG.Majors(save.sling));
            int key = m * 10 + (save.slingFirst ? 1 : 0);
            if (slingGo == null || key != slingKey)
            {
                if (slingGo != null) Destroy(slingGo);
                var prefab = config.slingshot != null ? config.slingshot.Resolve(m, -1, save.slingFirst ? 1 : 0) : null;
                if (prefab != null) { slingGo = Instantiate(prefab, root); slingGo.name = "Slingshot"; }
                slingKey = key;
            }
        }

        void Render()
        {
            float t = GameTime;
            draw.ShadowScale = TH.blobShadowStrength;
            foreach (var o in things) if (o.hitT > 0 || o.grow >= 0 || (o.view != null && o.alive)) { if (o.hitT > 0 || o.grow >= 0) PlaceThing(o); }
            // animals and foxes
            foreach (var a in animals)
            {
                if (a.alive && a.rig == null) a.rig = RigFor(a, config.Visual(a.def), -1, a.tier);
                if (a.view == null) continue;
                bool show = a.alive && Js.Dist(a.x, a.z, camCur.tx, camCur.tz) < 260;
                if (a.view.gameObject.activeSelf != show) a.view.gameObject.SetActive(show);
                if (!show) continue;
                a.rig.PoseAnimal(a.x, a.y, a.z, a.rot, (0.9f + 0.12f * a.tier) * a.visScale, a.moving, a.grazing, a.hitT, t, a.id, a.moving ? (a.fleeT > 0 ? 2 : 1) : 0);
                draw.Shadow(a.x, a.z, 1.0f, 0.2f);
            }
            foreach (var f in foxes)
            {
                if (f.alive && f.rig == null) f.rig = RigFor(f, config.Visual(f.def), -1, f.tier);
                if (f.view == null) continue;
                bool show = f.alive && Js.Dist(f.x, f.z, camCur.tx, camCur.tz) < 260;
                if (f.view.gameObject.activeSelf != show) f.view.gameObject.SetActive(show);
                if (!show) continue;
                float crouch = f.state == FoxState.Windup ? 1 - f.t / CB.foxWindup : 0;
                if (f.state == FoxState.Windup)
                {
                    float k = 1 - f.t / CB.foxWindup, br = CB.foxBiteRange;
                    draw.Decal(Prim.Disc, f.bx, f.bz, br, new Vector4(1, 0.15f, 0.1f, 0.22f), 1, 0.1f);
                    draw.Decal(Prim.Disc, f.bx, f.bz, br * k, new Vector4(TH.biteMarker.r, TH.biteMarker.g, TH.biteMarker.b, 0.5f), 1, 0.11f);
                    draw.Decal(Prim.Ring, f.bx, f.bz, br, new Vector4(1, 0.3f, 0.15f, 0.95f), 1, 0.12f);
                }
                float howl = f.howlT > 0 ? Mathf.Sin(Mathf.Min(1, (CB.packHowlTime - f.howlT) / CB.packHowlTime + 0.15f) * Mathf.PI) : 0;
                f.rig.PoseFox(f.x, f.y, f.z, f.rot, f.scale * f.visScale, f.moving, f.lunge, crouch, howl, f.hitT, t, f.id, f.moving ? (f.state == FoxState.Chase || f.state == FoxState.Return ? 2 : 1) : 0);
                draw.Shadow(f.x, f.z, 0.7f, 0.22f);
            }
            SyncSling();
            SyncHero();
            DrawSlingBands();
            var h = hero;
            bool seated = mode == Mode.Base || mode == Mode.Aim;
            if (seated) { float fs = ForkSize(); draw.Shadow(0, WR.slingForkZ, 1.3f * fs, 0.12f); draw.Shadow(0, WR.slingForkZ, 0.9f * fs, 0.16f); }
            else if (h.sink < 0.3f && mode != Mode.Dead) draw.Shadow(h.x, h.z, 0.8f * stats.scale * Mathf.Max(0.3f, 1 - (h.y - Gh(h.x, h.z)) * 0.02f), 0.3f);
            // pickups
            foreach (var p in pickups)
            {
                if (p.go == null)
                {
                    var vis = config.PickupVisual(config.Resource(p.kind));
                    var prefab = vis != null ? vis.Resolve(-1, -1, p.look) : null;
                    if (prefab != null) { p.go = Instantiate(prefab, pickupRoot); p.go.transform.localScale = Vector3.one * vis.scale; }
                }
                float bob = p.st == 1 ? Mathf.Sin(t * 4 + p.seed) * 0.15f : 0;
                if (p.go != null) { p.go.transform.position = Js.ToUnity(p.x, p.y + bob, p.z); p.go.transform.rotation = Js.Yaw(p.rot + t * 1.5f); }
                if (p.st == 1) draw.Decal(Prim.Disc, p.x, p.z, 0.5f, new Vector4(1, 0.95f, 0.6f, 0.35f), 1);
            }
            // the death pile's beacon
            if (save.hasDrop)
            {
                float gy = Gh(save.dropX, save.dropZ), pulse = 0.5f + 0.5f * Mathf.Sin(t * 3);
                draw.Put(Prim.Cyl, save.dropX, gy - 1, save.dropZ, 0, 0, 0, 0.7f, 60, 0.7f, new Vector4(TH.deathBeacon.r, TH.deathBeacon.g, TH.deathBeacon.b, 0.22f + 0.1f * pulse), 9.5f);
                for (int i = 0; i < 3; i++) draw.Put(Prim.Box, save.dropX + (i - 1) * 0.35f, gy + 0.2f, save.dropZ + (i % 2) * 0.3f, 0.3f * i, i, 0.2f, 0.4f, 0.3f, 0.35f, new Vector4(0.72f, 0.48f, 0.26f, 1), 0.3f);
                draw.Decal(Prim.Ring, save.dropX, save.dropZ, 1.2f + 0.2f * pulse, new Vector4(TH.deathBeacon.r, TH.deathBeacon.g, TH.deathBeacon.b, 0.8f), 1.4f, 0.06f);
            }
            // craters
            double now = Js.NowMs;
            foreach (var cr in craters)
            {
                float age = (float)((now - cr.t) / 1000 / WR.craterLife);
                if (cr.fit < 0) cr.fit = DecalFit(cr.x, cr.z, cr.r * 0.95f);
                float hv = Mathf.Min(2, Mathf.Max(0, cr.p - 1)), dk = 1 - 0.14f * hv;
                if (cr.fit > 0) draw.Decal(Prim.Disc, cr.x, cr.z, cr.fit, new Vector4(TH.crater.r * dk, TH.crater.g * dk, TH.crater.b * dk, (0.45f + 0.12f * hv) * (1 - age)), 0, 0.06f);
                if (cr.fit > 0 && hv > 0) draw.Decal(Prim.Disc, cr.x, cr.z, cr.fit * 0.55f, new Vector4(0.18f, 0.13f, 0.09f, 0.3f * hv * (1 - age)), 0, 0.065f);
            }
            if (mode == Mode.Aim) DrawAimGuide();
            foreach (var p in particles)
            {
                float a = p.col.w < 1 ? p.col.w * (p.life / p.max) : 1;
                float s = p.size * (p.mesh == Prim.Sphere ? 1 + (1 - p.life / p.max) * 2 : Mathf.Min(1, p.life / p.max * 2));
                draw.Put(p.mesh, p.x, p.y, p.z, p.rot, p.rot * 0.7f, 0, s, s, s, new Vector4(p.col.x, p.col.y, p.col.z, a), 0.2f);
            }
            foreach (var st in streaks)
            {
                float k = st.t / st.life;
                draw.Beam(new Vector3(st.x, st.y, st.z), new Vector3(st.x - st.dx * st.len, st.y - st.dy * st.len, st.z - st.dz * st.len), 0.06f, new Vector4(1, 1, 1, 0.55f * (1 - k)), 1.2f);
            }
            foreach (var sl in slashes)
            {
                float k = sl.t / sl.life;
                if (sl.heavy) { draw.Put(Prim.Box, sl.x, sl.y + 2.0f - k * 1.2f, sl.z, 0, sl.yaw, 0, 0.1f, 1.3f * (1 - k * 0.5f), 0.3f, new Vector4(1, 0.88f, 0.5f, 0.9f * (1 - k)), 2); continue; }
                float c = Mathf.Cos(sl.yaw), sn = Mathf.Sin(sl.yaw);
                for (int i = -1; i <= 1; i++)
                {
                    float o = i * 0.35f, px = sl.x + c * o, pz = sl.z - sn * o;
                    draw.Put(Prim.Box, px, sl.y + 0.9f - k * 0.5f, pz, 0.9f, sl.yaw, 0.5f, 0.07f, 1.1f * (1 - k * 0.5f), 0.07f, new Vector4(1, 1, 1, 0.9f * (1 - k)), 1.5f);
                }
            }
            foreach (var r in rings)
            {
                if (r.t < 0) continue;
                float k = r.t / r.life, rad = r.soft ? r.max * (0.97f + 0.03f * k) : r.max * (0.2f + 0.8f * Mathf.Sqrt(k));
                draw.Decal(Prim.Ring, r.x, r.z, rad, new Vector4(r.col.x, r.col.y, r.col.z, r.soft ? 0.55f * Mathf.Sin(Mathf.PI * Mathf.Min(1, k * 1.4f)) : 1 - k), 1, 0.15f);
                if (k < 0.3f && !r.soft) draw.Decal(Prim.Disc, r.x, r.z, rad, new Vector4(1, 1, 0.9f, 0.5f * (1 - k / 0.3f)), 1, 0.14f);
            }
            foreach (var b in beams)
            {
                float k = b.t / b.life;
                draw.Put(Prim.Cyl, b.x, Gh(b.x, b.z) - 1, b.z, 0, 0, 0, 1.4f * (1 - k * 0.5f), 30, 1.4f * (1 - k * 0.5f), new Vector4(b.col.x, b.col.y, b.col.z, 0.6f * (1 - k)), 1);
            }
            // lakes (drawn each frame, like the HTML)
            foreach (var l in terrain.Lakes)
            {
                draw.Put(Prim.Disc, l.x, l.y + 0.3f, l.z, 0, 0, 0, l.r + 0.6f, 1, l.r + 0.6f, (Vector4)TH.water, TH.waterGlow);
                draw.Put(Prim.Ring, l.x, l.y + 0.31f, l.z, 0, 0, 0, (l.r + 0.6f) * 1.05f, 1, (l.r + 0.6f) * 1.05f, (Vector4)TH.sand, TH.sandGlow);
            }
            draw.Flush();
        }

        float DecalFit(float x, float z, float rad)
        {
            float y0 = Gh(x, z);
            float[] fs = { 1, 0.85f, 0.72f, 0.6f, 0.5f, 0.4f, 0.32f, 0.25f, 0.18f };
            foreach (var f in fs)
            {
                float R = rad * f, e = Mathf.Max(0.8f, Mathf.Min(R * 0.6f, 5));
                float gx = (Gh(x + e, z) - Gh(x - e, z)) / (2 * e), gz = (Gh(x, z + e) - Gh(x, z - e)) / (2 * e);
                if (Js.Hypot(gx, gz) > 0.6f) { gx = 0; gz = 0; }
                bool ok = true;
                float[,] rings3 = { { 1, 16 }, { 0.66f, 10 }, { 0.33f, 6 } };
                for (int ri = 0; ri < 3 && ok; ri++)
                {
                    float kk = rings3[ri, 0]; int n = (int)rings3[ri, 1];
                    for (int i = 0; i < n && ok; i++)
                    {
                        float a = i / (float)n * Mathf.PI * 2, px = x + Mathf.Cos(a) * R * kk, pz = z + Mathf.Sin(a) * R * kk;
                        if (terrain.InLake(px, pz, 0.8f) || Mathf.Abs(Gh(px, pz) - (y0 + gx * (px - x) + gz * (pz - z))) > 0.3f + R * 0.012f) ok = false;
                    }
                }
                if (ok) return R;
            }
            return 0;
        }

        /// <summary>The slingshot's two bands and leather pouch (drawSlingshot's moving part).</summary>
        void DrawSlingBands()
        {
            int m = Mathf.Min(4, PG.Majors(save.sling));
            float fs = ForkSize(), hs = stats.scale, pw = 0.62f * hs;
            Vector3 pouch;
            if (mode == Mode.Base || mode == Mode.Aim) pouch = new Vector3(hero.x, hero.y + CB.hip * hs - 0.08f, hero.z);
            else pouch = SlingRest();
            Color bc = m >= 4 ? TH.bandColorTop : m >= 2 ? TH.bandColorEvolved : TH.bandColor;
            var band = (Vector4)bc; float be = m >= 2 ? 0.3f : 0;
            float ax = 0.12f + Mathf.Sin(0.72f) * 2.0f, ay = 1.35f + Mathf.Cos(0.72f) * 2.0f;
            var t0 = new Vector3(-ax * fs, 0.5f + ay * fs, WR.slingForkZ); var t1 = new Vector3(ax * fs, 0.5f + ay * fs, WR.slingForkZ);
            var pl = new Vector3(pouch.x - pw, pouch.y + 0.05f, pouch.z); var pr = new Vector3(pouch.x + pw, pouch.y + 0.05f, pouch.z);
            draw.Beam(t0, pl, 0.11f, band, be);
            draw.Beam(t1, pr, 0.11f, band, be);
            draw.Put(Prim.Box, pouch.x, pouch.y - 0.02f, pouch.z + 0.05f, 0.25f, 0, 0, pw * 2, 0.14f, 0.62f * hs, (Vector4)TH.pouchColor);
            draw.Put(Prim.Box, pouch.x, pouch.y + 0.12f, pouch.z + 0.36f * hs, -0.5f, 0, 0, pw * 2, 0.1f, 0.28f * hs, (Vector4)TH.pouchLip);
        }

        /// <summary>drawAimGuide(): range marks, the pin on the landing spot and the arc into it (seen through the fog).</summary>
        void DrawAimGuide()
        {
            var a = aim;
            float dist = Mathf.Max(10, a.power * stats.range);
            for (int i = -8; i <= 8; i++)
            {
                float ang = i / 8f * AM.MaxAngle;
                draw.Decal(Prim.Disc, -Mathf.Sin(ang) * stats.range, -Mathf.Cos(ang) * stats.range, 0.6f, new Vector4(1, 1, 1, 0.3f), 1, 0.12f);
            }
            if (!AM.Launches(a.power, stats.range)) return;
            float lx = a.dx * dist, lz = a.dz * dist, gy = Gh(lx, lz);
            var cp = Js.FromUnity(cam.transform.position);
            float see = Mathf.Max(10, Js.Hypot(cp.x - lx, cp.y - gy, cp.z - lz) - (CS.baseBack + 3));
            float ph = 1.6f + see * 0.035f, pr = 0.35f + see * 0.008f;
            draw.Decal(Prim.Disc, lx, lz, pr * 3.2f, new Vector4(0, 0, 0, 0.14f), 0, 0.1f);
            draw.Decal(Prim.Disc, lx, lz, pr * 1.8f, new Vector4(0, 0, 0, 0.22f), 0, 0.11f);
            var pin = TH.aimPin;
            draw.Put(Prim.Cone, lx, gy + ph, lz, Mathf.PI, 0, 0, pr, ph, pr, new Vector4(pin.r, pin.g, pin.b, 0.99f), 9);
            draw.Put(Prim.Sphere, lx, gy + ph + pr * 0.6f, lz, 0, 0, 0, pr * 1.5f, pr * 1.5f, pr * 1.5f, new Vector4(pin.r, pin.g + 0.05f, pin.b, 0.99f), 9);
            draw.Put(Prim.Sphere, lx, gy + ph + pr * 0.6f, lz, 0, 0, 0, pr * 0.6f, pr * 0.6f, pr * 0.6f, new Vector4(1, 0.95f, 0.85f, 0.99f), 9.2f);
            // the arc from the slingshot down into the pin head, kept below the top quarter of the screen
            float headY = gy + ph + pr * 0.6f;
            Vector3 hp = cam.WorldToScreenPoint(Js.ToUnity(lx, headY, lz));
            float H = Screen.height;
            float topPx = Mathf.Max(H * 0.24f, (hp.z > 0 ? H - hp.y : H * 0.4f) - 34 / CssScale);
            float sy = SlingRest().y;
            const int n = 32;
            Vector3 Pt(float u, float hh)
            {
                float x = a.dx * dist * u, z = a.dz * dist * u;
                return new Vector3(x, Mathf.Max(Gh(x, z) + 0.2f, Mathf.Lerp(sy, headY, u) + 4 * hh * u * (1 - u)), z);
            }
            float Ha = 3 + dist * 0.3f;
            for (int k = 0; k < 14 && Ha > 0.05f; k++)
            {
                bool fits = true;
                for (int i = 1; i < n - 1 && fits; i++)
                {
                    var sp = cam.WorldToScreenPoint(Js.ToUnity(Pt(i / (float)n, Ha)));
                    if (sp.z <= 0 || H - sp.y < topPx) fits = false;
                }
                if (fits) break;
                Ha *= 0.75f;
            }
            float uEnd = Mathf.Max(0.5f, 1 - pr * 1.2f / dist);
            var prev = Pt(0, Ha);
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n * uEnd;
                var cur = Pt(u, Ha);
                float th = 0.16f + Mathf.Max(0, Js.Hypot(cp.x - cur.x, cp.y - cur.y, cp.z - cur.z) - (CS.baseBack + 3)) * 0.006f;
                draw.Beam(prev, cur, th, new Vector4(1, 1, 1, 0.5f - 0.1f * u), 9);
                prev = cur;
            }
        }

        // ---- for the HUD ----
        public Vector3 WorldToScreen(Vector3 js) => cam.WorldToScreenPoint(Js.ToUnity(js));
        public float AimDistance => aim != null ? Mathf.Max(10, aim.power * stats.range) : 0;
        public bool AimLaunches => aim != null && AM.Launches(aim.power, stats.range);
        public int FoxCountNear => 0;

        public System.Collections.Generic.IEnumerable<(Vector3 pos, float k, int kind)> HpBars()
        {
            var h = hero;
            if (mode != Mode.Explore && mode != Mode.Calling) yield break;
            int n = 0;
            foreach (var f in foxes)
            {
                if (!f.alive || f.hp >= f.maxHp || Js.Dist(f.x, f.z, h.x, h.z) > 20) continue;
                yield return (new Vector3(f.x, f.y + 1.6f * f.scale, f.z), f.hp / f.maxHp, 1);
            }
            foreach (var o in QueryStatic(h.x, h.z, 9, new System.Collections.Generic.List<Thing>()))
            {
                if (!o.alive || o.hp >= o.maxHp || n++ > 24) continue;
                yield return (new Vector3(o.x, o.y + o.def.labelHeight, o.z), Mathf.Max(0, o.hp / o.maxHp), 2);
            }
            foreach (var a in animals)
            {
                if (!a.alive || a.hp >= a.maxHp || Js.Dist(a.x, a.z, h.x, h.z) > 9) continue;
                yield return (new Vector3(a.x, a.y + 1.6f, a.z), Mathf.Max(0, a.hp / a.maxHp), 2);
            }
        }
    }
}
