// DropLands HTML -> Unity exporter.
// Runs the ORIGINAL HTML game code (world generator, model drawing code, balance config) in Node and writes
// JSON that the Unity importer (menu: DropLands > Import HTML Export) turns into ScriptableObjects, meshes and
// placeholder prefabs. Re-run it whenever the HTML prototype changes:
//
//   node Tools/HtmlExport/export.mjs <path to HTML game's app/src> Assets/DropLands/Data/HtmlExport
//
// Nothing here is hand-tuned: every number, colour and shape comes from the HTML code itself.
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { pathToFileURL } from 'node:url';

const [, , srcArg, outArg] = process.argv;
if (!srcArg || !outArg) { console.error('usage: node export.mjs <html app/src> <out dir>'); process.exit(1); }
const SRC = path.resolve(srcArg), OUT = path.resolve(outArg);
fs.mkdirSync(OUT, { recursive: true });

// ---- copy the sources to a temp folder and patch models.js so we can record node hierarchies (rigs) ----
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'dlsrc-'));
fs.cpSync(SRC, TMP, { recursive: true });
const modelsPath = path.join(TMP, 'game', 'models.js');
let models = fs.readFileSync(modelsPath, 'utf8').replace(/\r\n/g, '\n');
const nodeOld = 'const out = new Float32Array(16);\n  trs(L, 0, px, py, pz, rx, ry, rz, sx, sy, sz);\n  return mul(out, parent, L);';
if (!models.includes(nodeOld)) throw new Error('models.js node() changed: update the exporter patch');
models = models.replace(nodeOld, 'const out = new Float32Array(16);\n  trs(L, 0, px, py, pz, rx, ry, rz, sx, sy, sz);\n  mul(out, parent, L);\n  if (globalThis.__REC) globalThis.__REC.node(parent, [px, py, pz, rx, ry, rz, sx, sy, sz], out);\n  return out;');
const partOld = '  mul(M, parent, L);\n  r.putM(mesh, M, col, emit);';
if (!models.includes(partOld)) throw new Error('models.js part() changed: update the exporter patch');
models = models.replace(partOld, '  mul(M, parent, L);\n  globalThis.__PARENT = parent;\n  r.putM(mesh, M, col, emit);\n  globalThis.__PARENT = null;');
models += '\nexport { drawWeapon, drawBow, drawStaff, ROOT as __ROOT };\n';
fs.writeFileSync(modelsPath, models);

const imp = p => import(pathToFileURL(path.join(TMP, p)).href);
const R = await imp('engine/renderer.js');
const MATH = await imp('engine/math.js');
const ST = await imp('game/stones.js');
const W = await imp('game/world.js');
const C = await imp('game/config.js');
const M = await imp('game/models.js');

const r6 = v => Math.round(v * 1e6) / 1e6;
const arr = a => Array.from(a, r6);

// ---- primitives: the exact meshes the HTML renderer uses (9 floats per vertex: pos, normal, colour) ----
const primitives = {
  box: R.boxMesh(), cyl: R.cylMesh(8, 1, 1), cone: R.cylMesh(8, 1, 0), peakbase: R.cylMesh(8, 1, 0.38),
  sphere: R.sphereMesh(6, 8), disc: R.discMesh(28), ring: R.ringMesh(0.86, 48), thinring: R.ringMesh(0.97, 64),
};
for (let i = 0; i < ST.STONE_MESHES; i++) primitives['stone' + i] = ST.stoneMesh(101 + i, i % 2 ? 0.35 : 0);
fs.writeFileSync(path.join(OUT, 'primitives.json'), JSON.stringify(Object.fromEntries(Object.entries(primitives).map(([k, v]) => [k, arr(v)]))));

// ---- the world, exactly as the HTML game generates it ----
const world = W.generateWorld(1337);
M.setGround(world.heightAt);

// ---- a recording renderer: every put/putM becomes a part {mesh, m (column-major 4x4), col, emit, node} ----
function recorder() {
  const parts = [], nodes = [], ids = new WeakMap();
  const ROOTARR = M.__ROOT;
  const idOf = p => (p == null ? -1 : p === ROOTARR ? 0 : ids.has(p) ? ids.get(p) : -1);
  const rec = {
    parts, nodes,
    node(parent, params, out) { const id = nodes.length + 1; ids.set(out, id); nodes.push({ id, parent: idOf(parent), p: arr(params), m: arr(out) }); },
    put(name, px, py, pz, rx, ry, rz, sx, sy, sz, col, emit = 0) {
      const m = new Float32Array(16); MATH.trs(m, 0, px, py, pz, rx, ry, rz, sx, sy, sz);
      parts.push({ mesh: name, m: arr(m), col: arr([col[0], col[1], col[2], col.length > 3 ? col[3] : 1]), emit: r6(emit), node: -1 });
    },
    putM(name, m, col, emit = 0) {
      parts.push({ mesh: name, m: arr(m), col: arr([col[0], col[1], col[2], col.length > 3 ? col[3] : 1]), emit: r6(emit), node: idOf(globalThis.__PARENT) });
    },
  };
  return rec;
}
function record(fn) { const rec = recorder(); globalThis.__REC = rec; try { fn(rec); } finally { globalThis.__REC = null; } return { parts: rec.parts, nodes: rec.nodes }; }

const out = {};
const add = (name, fn) => { try { out[name] = record(fn); } catch (e) { console.warn('skip', name, e.message); } };
const O = extra => ({ x: 0, y: 0, z: 0, rot: 0, s: 1, alive: true, hitT: 0, ...extra });

for (let v = 0; v < 2; v++) for (let t = 1; t <= 5; t++) for (let l = 1; l <= 4; l++) add(`tree_v${v}_t${t}_l${l}`, r => M.drawTree(r, O({ variant: v, tier: t, lk: l }), 0));
for (let l = 1; l <= 4; l++) add(`tree_dead_l${l}`, r => M.drawTree(r, O({ variant: 0, tier: 1, lk: l, alive: false }), 0));
for (let v = 0; v < 3; v++) for (let t = 1; t <= 5; t++) for (let l = 1; l <= 2; l++) add(`rock_v${v}_t${t}_l${l}`, r => M.drawRock(r, O({ variant: v, tier: t, lk: l }), 0));
add('rock_dead', r => M.drawRock(r, O({ variant: 0, tier: 1, lk: 1, alive: false }), 0));
for (let h = 2.5; h <= 6.01; h += 0.5) for (let l = 1; l <= 3; l++) add(`ruin_h${h.toFixed(1)}_l${l}`, r => M.drawRuin(r, O({ h, lk: l }), 0));
add('ruin_dead', r => M.drawRuin(r, O({ h: 4, lk: 1, alive: false }), 0));
const rnd0 = Math.random; Math.random = () => 0.5; // altar flicker
add('altar', r => M.drawAltar(r, O({}), 0, false));
add('altar_open', r => M.drawAltar(r, O({}), 0, true));
add('altar_dead', r => M.drawAltar(r, O({ alive: false }), 0, false));
Math.random = rnd0;
for (const kind of ['wood', 'stone', 'meat']) for (let l = 1; l <= 4; l++) add(`pickup_${kind}_l${l}`, r => M.drawPickup(r, { kind, x: 0, y: 0, z: 0, rot: 0, st: 'pop', look: l, seed: 0 }, 0));
add('mountain', r => M.drawDecor(r, { kind: 'mountain', x: 0, y: 0, z: 0, s: 1, h: 1 }));
add('tower', r => M.drawDecor(r, { kind: 'tower', x: 0, y: 0, z: 0, s: 1 }));
add('camp_all', r => M.drawBase(r, 0, {}, 0));
for (let m = 0; m <= 4; m++) for (const first of [false, true]) add(`sling_m${m}_f${first ? 1 : 0}`, r => {
  const fs_ = M.slingSize(m, 1.3), rest = M.slingRest(fs_);
  M.drawSlingshot(r, rest, m, fs_, 1.3, first);
  r.parts.splice(r.parts.length - 4, 4); // the two bands and the pouch move while aiming: the game draws them
});
if (world.approach) add('approach', r => M.drawApproach(r, world.approach, () => true));
for (let wm = 0; wm <= 3; wm++) {
  add(`sword_m${wm}`, r => M.drawWeapon(r, MATH.mat4(), 'sword', wm, 0));
  add(`bow_m${wm}`, r => M.drawBow(r, MATH.mat4(), wm, 0, 0, false));
  add(`staff_m${wm}`, r => M.drawStaff(r, MATH.mat4(), wm, 0, 0));
}
// rigs: the hero, standing, bare-handed (nodes: Leg_L, Leg_R, Arm_L, Arm_R, Hand_R)
const hero = (bm, first) => ({ x: 0, y: 0, z: 0, yaw: 0, rx: 0, rz: 0, scale: 1, walk: 0, swing: 0, weapon: 'hands', bodyMajor: bm, weaponMajor: 0, flash: 0, pose: 'stand', bodyFirst: first });
for (let bm = 0; bm <= 4; bm++) add(`hero_b${bm}`, r => M.drawHero(r, hero(bm, false)));
add('hero_b0_first', r => M.drawHero(r, hero(0, true)));
add('hero_b1_first', r => M.drawHero(r, hero(1, true)));
fs.writeFileSync(path.join(OUT, 'models.json'), JSON.stringify(out));

// ---- the world layout ----
const pick = (o, keys) => Object.fromEntries(keys.filter(k => o[k] !== undefined).map(k => [k, typeof o[k] === 'number' ? r6(o[k]) : o[k]]));
const layout = {
  seed: 1337, bounds: C.WORLD,
  objects: world.objects.map(o => pick(o, ['id', 'type', 'x', 'y', 'z', 'rot', 's', 'r', 'h', 'tier', 'variant', 'maxHp', 'k', 'lk', 'lair'])),
  animals: world.animals.map(a => ({ ...pick(a, ['id', 'x', 'z', 'homeX', 'homeZ', 'rot', 'tier', 'maxHp', 'k', 'lk', 'r', 'stray']), y: r6(world.heightAt(a.x, a.z)) })),
  foxes: world.foxes.filter(f => !f.cage).map(f => pick(f, ['id', 'x', 'y', 'z', 'homeX', 'homeZ', 'rot', 'tier', 'maxHp', 'k', 'lk', 'r', 'pack', 'scale'])),
  packs: world.packs.map(p => pick(p, ['i', 'x', 'z', 'r', 'n'])),
  lairs: world.lairs.map(l => pick(l, ['id', 'kind', 'x', 'y', 'z', 'k', 'lk', 'tier'])),
  lakes: world.lakes.map(l => pick(l, ['x', 'z', 'r', 'y'])),
  plateaus: world.plateaus.map(p => ({ ...pick(p, ['id', 'x', 'z', 'r', 'h', 'ph', 'content']), ramps: p.ramps.map(r => pick(r, ['ax', 'az', 'bx', 'bz', 'w', 'h0', 'h1'])) })),
  decor: world.decor.map(d => pick(d, ['kind', 'x', 'y', 'z', 's', 'h'])),
  cage: world.cage ? pick(world.cage, ['x', 'y', 'z']) : null,
};
// height samples to check the C# terrain port against the original
const samples = [];
for (let i = 0; i < 400; i++) { const x = -150 + (i * 37.31) % 300, z = 100 - (i * 53.77) % 760; samples.push([r6(x), r6(z), r6(world.heightAt(x, z)), r6(world.groundAt(x, z))]); }
for (const p of world.plateaus) for (let a = 0; a < 6.28; a += 0.7) for (const k of [0.3, 0.8, 0.98, 1.05]) { const x = p.x + Math.cos(a) * p.r * k, z = p.z + Math.sin(a) * p.r * k; samples.push([r6(x), r6(z), r6(world.heightAt(x, z)), r6(world.groundAt(x, z))]); }
for (const r of world.ramps) for (let u = 0; u <= 1; u += 0.25) { const x = r.ax + (r.bx - r.ax) * u, z = r.az + (r.bz - r.az) * u; samples.push([r6(x), r6(z), r6(world.heightAt(x, z)), r6(world.groundAt(x, z))]); }
layout.heightSamples = samples;
fs.writeFileSync(path.join(OUT, 'world.json'), JSON.stringify(layout));

// ---- balance tables, to check the C# formula ports against the original ----
const L = [...Array(40)].map((_, i) => i + 1);
const D = [0, 10, 20, 32, 40, 60, 79, 100, 150, 205, 300, 362, 450, 558];
const pulls = [];
for (const range of [32, 47, 79, 205, 362, 558]) for (const px of [0, 20, 36, 50, 61, 80, 100, 120, 139, 140]) pulls.push([range, px, r6(C.pullLanding(px, range))]);
const balance = {
  slingRange: L.map(C.slingRange), bodyHp: L.map(C.bodyHp), bodyShock: L.map(C.bodyShock), bodyImpact: L.map(C.bodyImpact),
  weaponValue: L.map(l => C.UPGRADES.weapon.value(l)),
  cost: { sling: L.map(l => C.upgradeCost('sling', l)), body: L.map(l => C.upgradeCost('body', l)), weapon: L.map(l => C.upgradeCost('weapon', l)) },
  zone: D.map(d => [d, r6(C.zoneLevel(d)), r6(C.distScale(0, d)), r6(C.lootScale(0, d)), r6(C.dmgScale(C.distScale(0, d)))]),
  foxHp: D.map(d => [d, C.roamingFoxHp(0, -d)]),
  flight: D.map(d => [d, r6(C.flightTime(d, 0)), r6(C.flightTime(d, 2))]),
  pull: pulls,
};
fs.writeFileSync(path.join(OUT, 'balance.json'), JSON.stringify(balance));

const n = Object.keys(out).length;
console.log(`exported ${n} models, ${layout.objects.length} objects, ${layout.animals.length} animals, ${layout.foxes.length} foxes -> ${OUT}`);
fs.rmSync(TMP, { recursive: true, force: true });
