using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The valley as the HTML world generator made it (seed 1337): every tree, rock, ruin, herd, fox pack, lake,
    /// plateau and mountain, in HTML coordinates. Imported from the exporter's world.json; designers can edit entries.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/World Layout", fileName = "WorldLayout")]
    public class WorldLayout : ScriptableObject
    {
        public int seed = 1337;
        public List<StaticObj> objects = new List<StaticObj>();
        public List<AnimalSpawn> animals = new List<AnimalSpawn>();
        public List<FoxSpawn> foxes = new List<FoxSpawn>();
        public List<Lake> lakes = new List<Lake>();
        public List<Plateau> plateaus = new List<Plateau>();
        public List<Decor> decor = new List<Decor>();
        public bool hasCage;
        public Vector3 cage;
        [Tooltip("x, z, heightAt, groundAt from the HTML code, to check the terrain port.")]
        public List<Vector4> heightSamples = new List<Vector4>();

        [Serializable] public class StaticObj
        {
            public int id; public EntityKind kind; public float x, y, z, rot, s = 1, r, h;
            public int tier = 1, variant; public float maxHp, k = 1, lk = 1; public int lair;
        }
        [Serializable] public class AnimalSpawn
        {
            public int id; public float x, y, z, homeX, homeZ, rot; public int tier = 1;
            public float maxHp, k = 1, lk = 1, r = 0.9f; public bool stray;
        }
        [Serializable] public class FoxSpawn
        {
            public int id; public float x, y, z, homeX, homeZ, rot; public int tier = 1;
            public float maxHp, k = 1, lk = 1, r = 0.55f, scale = 1.2f; public int pack = -1;
        }
        [Serializable] public class Lake { public float x, z, r, y; }
        [Serializable] public class Ramp { public float ax, az, bx, bz, w = 4.2f, h0, h1; }
        [Serializable] public class Plateau
        {
            public int id; public float x, z, r, h, ph; public string content;
            public List<Ramp> ramps = new List<Ramp>();
        }
        [Serializable] public class Decor { public string kind; public float x, y, z, s = 1, h = 1; }
    }
}
