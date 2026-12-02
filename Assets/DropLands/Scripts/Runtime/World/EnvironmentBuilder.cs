using System;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Puts the static valley into the scene: ground, plateaus, the old road, the camp, the background mountains and
    /// the far tower, all from their EntityVisual slots. The scene builder calls it in the editor (so the valley shows
    /// while you work); the game calls it at start if the scene has no "Environment" object.
    /// </summary>
    public static class EnvironmentBuilder
    {
        public const string RootName = "Environment";

        public static GameObject Build(GameConfig cfg, Func<GameObject, Transform, GameObject> instantiate = null)
        {
            instantiate ??= (p, parent) => UnityEngine.Object.Instantiate(p, parent);
            var root = new GameObject(RootName);
            Place(cfg.ground, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            Place(cfg.plateaus, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            Place(cfg.approach, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            Place(cfg.camp, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            Place(cfg.campFire, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            Place(cfg.dressing, root.transform, instantiate, Vector3.zero, Quaternion.identity, Vector3.one);
            var decor = new GameObject("Scenery").transform;
            decor.SetParent(root.transform, false);
            if (cfg.layout != null)
                foreach (var d in cfg.layout.decor)
                {
                    if (d.kind == "mountain") Place(cfg.mountain, decor, instantiate, Js.ToUnity(d.x, d.y, d.z), Js.Yaw(d.x), new Vector3(d.s, d.h, d.s));
                    else if (d.kind == "tower") Place(cfg.tower, decor, instantiate, Js.ToUnity(d.x, d.y, d.z), Quaternion.identity, Vector3.one * d.s);
                }
            return root;
        }

        static void Place(EntityVisual vis, Transform parent, Func<GameObject, Transform, GameObject> instantiate, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (vis == null || vis.prefab == null) return;
            var go = instantiate(vis.prefab, parent);
            go.transform.localPosition = pos + vis.offset;
            go.transform.localRotation = rot * Quaternion.Euler(0, vis.yawOffset, 0);
            go.transform.localScale = scale * vis.scale;
        }
    }
}
