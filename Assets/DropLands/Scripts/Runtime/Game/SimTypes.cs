using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>A breakable thing in the valley (tree, rock, ruin, altar), in HTML coordinates.</summary>
    public class Thing
    {
        public int id;
        public EntityDefinition def;
        public float x, y, z, rot, s = 1, r = 0.5f, h;
        public int tier = 1, variant;
        public float maxHp, hp, k = 1, lk = 1;
        public bool alive = true;
        public double destroyedAt;
        public float hitT;
        public float grow = -1; // 0..1 while growing back
        public EntityView view, deadView;
        public int look = 1;
        public float visScale = 1; // EntityVisual.scale of the spawned look (animals, foxes)
    }

    public sealed class Animal : Thing
    {
        public float homeX, homeZ, tx, tz, wait, fleeT, fleeDx, fleeDz, grazeT;
        public bool moving, grazing, stray;
        public QuadrupedRig rig;
    }

    public enum FoxState { Idle, Chase, Windup, Recover, Return }

    public sealed class Fox : Thing
    {
        public float homeX, homeZ, tx, tz, wait, t, cd, lunge, bx, bz, howlT, scale = 1.2f, heroHitT;
        public int pack = -1;
        public FoxState state;
        public bool moving, called;
        public QuadrupedRig rig;
    }

    public sealed class Pickup
    {
        public ResourceKind kind;
        public float x, y, z, vx, vy, vz, rot, seed, t, ft;
        public int value, look = 1;
        public bool far;
        public int st; // 0 pop, 1 float, 2 fly
        public GameObject go;
    }

    public struct Particle
    {
        public float x, y, z, vx, vy, vz, size, life, max, rot, spin;
        public Vector4 col;
        public Prim mesh;
    }

    public struct Ring { public float x, z, max, t, life; public Vector4 col; public bool soft; }
    public struct Slash { public float x, y, z, yaw, t, life; public bool heavy; }
    public struct BeamFx { public float x, z, t, life; public Vector4 col; }
    public struct Streak { public float x, y, z, dx, dy, dz, len, t, life; }

    public sealed class Crater { public float x, z, r, p, fit = -1; public double t; }

    [Serializable]
    public sealed class Bag
    {
        public int wood, stone, meat;
        public int Get(ResourceKind k) => k == ResourceKind.Wood ? wood : k == ResourceKind.Stone ? stone : meat;
        public void Add(ResourceKind k, int v) { if (k == ResourceKind.Wood) wood += v; else if (k == ResourceKind.Stone) stone += v; else meat += v; }
        public int Total => wood + stone + meat;
        public void Clear() { wood = stone = meat = 0; }
        public Bag Copy() => new Bag { wood = wood, stone = stone, meat = meat };
    }

    /// <summary>The hero (HTML G.hero).</summary>
    public sealed class HeroSim
    {
        public float x, y = 0.5f, z, yaw, rx, rz, hp, walk, swing, attackCd, flash, vy, fallFrom, sink, drownT, drownAcc, heavyT;
        public bool moving, air;
        public int combo; public float comboMoveT, comboMoveD;
    }
}
