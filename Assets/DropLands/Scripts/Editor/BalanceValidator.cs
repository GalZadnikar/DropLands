using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DropLands.EditorTools
{
    /// <summary>
    /// DropLands > Validate Balance Against HTML: checks the C# ports against tables the exporter took from the original
    /// code (slingshot range, Body HP and blast, weapon damage, upgrade costs, zone levels, flight time, the curved pull,
    /// terrain heights). Run it after changing a formula; when you change a number on purpose, differences are expected.
    /// </summary>
    public static class BalanceValidator
    {
        [MenuItem("DropLands/Validate Balance Against HTML", priority = 10)]
        public static void Run() => Debug.Log(Report());

        public static string Report()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath);
            var b = MiniJson.O(MiniJson.Parse(File.ReadAllText(HtmlImporter.Root + "/Data/HtmlExport/balance.json")));
            var P = cfg.progression;
            var sb = new StringBuilder("[DropLands] Balance check against the HTML game\n");
            int bad = 0, total = 0;
            void Cmp(string what, double want, double got, double tol = 1e-3)
            {
                total++;
                if (System.Math.Abs(want - got) > tol * System.Math.Max(1, System.Math.Abs(want))) { bad++; if (bad < 40) sb.AppendLine($"  MISMATCH {what}: HTML {want} / Unity {got}"); }
            }
            List<object> A(string k) => (List<object>)b[k];
            for (int i = 0; i < 40; i++)
            {
                int L = i + 1;
                Cmp($"slingRange({L})", MiniJson.F(A("slingRange")[i]), P.SlingRange(L));
                Cmp($"bodyHp({L})", MiniJson.F(A("bodyHp")[i]), P.BodyHp(L));
                Cmp($"bodyShock({L})", MiniJson.F(A("bodyShock")[i]), P.BodyShock(L));
                Cmp($"bodyImpact({L})", MiniJson.F(A("bodyImpact")[i]), P.BodyImpact(L));
                Cmp($"weapon({L})", MiniJson.F(A("weaponValue")[i]), P.WeaponDamage(L));
                var cost = MiniJson.O(b["cost"]);
                Cmp($"cost sling({L})", MiniJson.F(((List<object>)cost["sling"])[i]), P.UpgradeCost(cfg.slingUpgrade, L));
                Cmp($"cost body({L})", MiniJson.F(((List<object>)cost["body"])[i]), P.UpgradeCost(cfg.bodyUpgrade, L));
                Cmp($"cost weapon({L})", MiniJson.F(((List<object>)cost["weapon"])[i]), P.UpgradeCost(cfg.weaponUpgrade, L));
            }
            foreach (var zo in A("zone"))
            {
                var z = (List<object>)zo; double d = MiniJson.F(z[0]);
                Cmp($"zoneLevel({d})", MiniJson.F(z[1]), P.ZoneLevel(d));
                Cmp($"distScale({d})", MiniJson.F(z[2]), P.DistScale(0, d));
                Cmp($"lootScale({d})", MiniJson.F(z[3]), P.LootScale(0, d));
                Cmp($"dmgScale({d})", MiniJson.F(z[4]), P.DmgScale(MiniJson.F(z[2])), 2e-3);
            }
            foreach (var fo in A("flight"))
            {
                var f = (List<object>)fo; float d = MiniJson.F(f[0]);
                Cmp($"flightTime({d}, 0)", MiniJson.F(f[1]), cfg.aim.FlightTime(d, 0));
                Cmp($"flightTime({d}, 2)", MiniJson.F(f[2]), cfg.aim.FlightTime(d, 2));
            }
            var aim = new AimModel(cfg.aim);
            foreach (var po in A("pull"))
            {
                var p = (List<object>)po;
                Cmp($"pullLanding({MiniJson.F(p[1])} px @ {MiniJson.F(p[0])} m)", MiniJson.F(p[2]), aim.PullLanding(MiniJson.F(p[1]), MiniJson.F(p[0])), 2e-3);
            }
            var terrain = new DLTerrain(cfg.layout, cfg.world);
            int hb = 0;
            foreach (var s in cfg.layout.heightSamples)
            {
                total++;
                if (Mathf.Abs(terrain.HeightAt(s.x, s.y) - s.z) > 0.02f || Mathf.Abs(terrain.GroundAt(s.x, s.y) - s.w) > 0.02f) { hb++; bad++; if (hb < 6) sb.AppendLine($"  MISMATCH height at ({s.x:0.0}, {s.y:0.0}): HTML {s.z:0.000}/{s.w:0.000} Unity {terrain.HeightAt(s.x, s.y):0.000}/{terrain.GroundAt(s.x, s.y):0.000}"); }
            }
            sb.Insert(0, bad == 0 ? $"[DropLands] All {total} balance and terrain checks match the HTML game.\n" : $"[DropLands] {bad} of {total} checks differ from the HTML game.\n");
            return sb.ToString();
        }
    }
}
