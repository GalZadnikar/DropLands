using System;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Upgrade curves and the zone-level danger scale (HTML: config.js, slingRange .. dmgScale). Every number is the
    /// prototype's; the formulas are ports. Menu "DropLands > Validate Balance Against HTML" checks them against the
    /// tables the exporter took from the original code.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Config/Progression", fileName = "Progression")]
    public class ProgressionConfig : ScriptableObject
    {
        [Tooltip("Every Nth level is a Major Upgrade (evolution).")]
        public int evolutionEvery = 5;

        [Header("Slingshot range (m)")]
        public float slingStart = 32f;
        [Tooltip("+m per normal level before the first evolution.")]
        public float stepBeforeFirstEvolution = 5f;
        [Tooltip("Later normal steps: scale x (1 + evolutions)^power.")]
        public float stepScale = 3f;
        public float stepPower = 1.5f;
        public float firstEvolutionJump = 32f;
        public float secondEvolutionJump = 92f;
        public float laterEvolutionJump = 95f;
        [Tooltip("Each evolution after the third jumps this much further than the one before.")]
        public float laterEvolutionJumpGrowth = 5f;

        [Header("Landing blast (Body)")]
        public float shockBase = 6.5f;
        public float shockPerLevel = 0.9f;
        public float shockPerEvolution = 3f;
        [Tooltip("The blast stops growing at this Body level.")]
        public int shockCapLevel = 5;
        [Tooltip("What the landing discovers reaches this far past the blast's edge.")]
        public float discoveryPad = 0f;

        [Header("Body impact (blast damage x, past the first evolution)")]
        public float impactPerLevel = 0.08f;
        public float impactPerEvolution = 0.25f;
        public int impactFrom = 5;
        public float impactMax = 3f;

        [Header("Body HP")]
        public float hpBase = 100f;
        public float hpPerLevel = 1.1f;
        public float hpPerEvolution = 1.5f;

        [Header("Weapon damage")]
        public float weaponBase = 10f;
        public float weaponPerLevel = 4f;
        public float weaponPerEvolution = 1.5f;

        [Header("Upgrade costs")]
        [Tooltip("Each level costs this much more than the last.")]
        public float costGrowth = 1.35f;
        [Tooltip("Every evolution makes all later levels cost this much more.")]
        public float majorCostStep = 1.4f;

        [Header("Zone levels")]
        public int zoneMax = 60;

        [Header("Loot per pickup (by distance)")]
        public float lootNear = 20f;
        public float lootPerStep = 48f;
        [Tooltip("How many looks loot and objects have farther out (one per whole loot scale).")]
        public int lookSteps = 4;

        public int Majors(int level) => level / evolutionEvery;
        public bool IsMajor(int level) => level % evolutionEvery == 0;

        public int SlingRange(int level)
        {
            double v = slingStart;
            for (int l = 2; l <= level; l++)
            {
                int m = Majors(l);
                if (l % evolutionEvery == 0) v += m == 1 ? firstEvolutionJump : m == 2 ? secondEvolutionJump : laterEvolutionJump + laterEvolutionJumpGrowth * (m - 3);
                else v += m == 0 ? stepBeforeFirstEvolution : stepScale * Math.Pow(1 + m, stepPower);
            }
            return Js.Round(v);
        }

        public float BodyShock(int level)
        {
            int l = Math.Min(level, shockCapLevel);
            return (float)Js.RoundTo(shockBase + shockPerLevel * (l - 1) + shockPerEvolution * Majors(l), 1);
        }

        public float BodyImpact(int level)
        {
            if (level <= impactFrom) return 1f;
            return (float)Js.RoundTo(Math.Min(impactMax, 1 + impactPerLevel * (level - impactFrom) + impactPerEvolution * (Majors(level) - 1)), 2);
        }

        public int BodyHp(int level) => Js.Round(hpBase * Math.Pow(hpPerLevel, level - 1) * Math.Pow(hpPerEvolution, Majors(level)));

        public int WeaponDamage(int level) => Js.Round((weaponBase + weaponPerLevel * (level - 1)) * Math.Pow(weaponPerEvolution, Majors(level)));

        public int UpgradeCost(UpgradeDefinition u, int level)
        {
            if (level == 1 && u.firstCost > 0) return u.firstCost;
            return Js.Round(u.baseCost * Math.Pow(costGrowth, level - 1) * Math.Pow(majorCostStep, Majors(level + 1)));
        }

        public float UpgradeValue(UpgradeKind kind, int level) => kind switch
        {
            UpgradeKind.Slingshot => SlingRange(level),
            UpgradeKind.Body => BodyHp(level),
            _ => WeaponDamage(level),
        };

        // ---- zone levels: every distance from the slingshot has the level whose Slingshot reach ends there ----
        [NonSerialized] double[] zoneRange, zoneHpf, zoneDmg;

        void OnValidate() { zoneRange = null; }

        void EnsureZones()
        {
            if (zoneRange != null && zoneRange.Length == zoneMax + 1) return;
            zoneRange = new double[zoneMax + 1]; zoneHpf = new double[zoneMax + 1]; zoneDmg = new double[zoneMax + 1];
            double w1 = WeaponDamage(1), h1 = BodyHp(1);
            for (int l = 1; l <= zoneMax; l++) { zoneRange[l] = SlingRange(l); zoneHpf[l] = WeaponDamage(l) / w1; zoneDmg[l] = BodyHp(l) / h1; }
        }

        double LerpAt(double[] arr, double level)
        {
            double a = Math.Max(1, Math.Min(zoneMax, level));
            int i = Math.Min(zoneMax - 1, (int)Math.Floor(a));
            return arr[i] + (arr[i + 1] - arr[i]) * (a - i);
        }

        public double ZoneLevel(double d)
        {
            EnsureZones();
            if (d <= zoneRange[1]) return 1;
            for (int l = 1; l < zoneMax; l++) if (d < zoneRange[l + 1]) return l + (d - zoneRange[l]) / (zoneRange[l + 1] - zoneRange[l]);
            return zoneMax;
        }

        public double LevelForHp(double k)
        {
            EnsureZones();
            if (k <= 1) return 1;
            for (int l = 1; l < zoneMax; l++) if (k < zoneHpf[l + 1]) return l + (k - zoneHpf[l]) / (zoneHpf[l + 1] - zoneHpf[l]);
            return zoneMax;
        }

        /// <summary>HP factor of everything at (x, z): the Weapon damage at the zone level / at level 1.</summary>
        public double DistScale(double x, double z) { EnsureZones(); return LerpAt(zoneHpf, ZoneLevel(Math.Sqrt(x * x + z * z))); }

        /// <summary>Enemy damage factor for an HP factor k: Body HP at that zone level / at level 1.</summary>
        public double DmgScale(double k) { EnsureZones(); return LerpAt(zoneDmg, LevelForHp(k)); }

        public double LootScale(double x, double z) => 1 + Math.Max(0, Math.Sqrt(x * x + z * z) - lootNear) / lootPerStep;
        public int LootLook(double lk) => Math.Max(1, Math.Min(lookSteps, (int)Math.Floor(lk <= 0 ? 1 : lk)));
        public int LootValue(double baseValue, double k) => Math.Max(1, Js.Round(baseValue * k));
        public int ReachLevel(double d) => Math.Max(1, (int)Math.Ceiling(ZoneLevel(d) - 1e-9));
    }

    public enum UpgradeKind { Slingshot, Body, Weapon }
}
