using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Added at runtime to every spawned visual. Hit flash (the HTML emissive flash, via a property block, works with
    /// DropLands/FlatLit), optional Animator parameters for artist rigs, and named pivots for the procedural rigs.
    /// Animator parameters, all optional (only the ones the controller has are set):
    ///   Speed (float: 0 still, 1 walk, 2 run), Attack (trigger), Hit (trigger), Sit (bool, hero in the slingshot),
    ///   Air (bool, hero flying), Windup (bool, fox about to bite), Graze (bool), Howl (bool).
    /// </summary>
    public class EntityView : MonoBehaviour
    {
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int TintId = Shader.PropertyToID("_BaseColor");
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int SitId = Animator.StringToHash("Sit");
        static readonly int WindupId = Animator.StringToHash("Windup");
        static readonly int AirId = Animator.StringToHash("Air");
        static readonly int GrazeId = Animator.StringToHash("Graze");
        static readonly int HowlId = Animator.StringToHash("Howl");

        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        float flash = 0f;
        Color tint = Color.white;
        readonly Dictionary<string, Transform> pivots = new Dictionary<string, Transform>();
        public Animator Animator { get; private set; }
        HashSet<int> animParams;

        public static EntityView Attach(GameObject go)
        {
            var v = go.GetComponent<EntityView>();
            if (v == null) v = go.AddComponent<EntityView>();
            v.Init();
            return v;
        }

        void Init()
        {
            if (renderers != null) return;
            renderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
            Animator = GetComponentInChildren<Animator>();
            if (Animator != null && Animator.runtimeAnimatorController != null)
            {
                animParams = new HashSet<int>();
                foreach (var p in Animator.parameters) animParams.Add(p.nameHash);
            }
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (!pivots.ContainsKey(t.name)) pivots[t.name] = t;
        }

        public Transform Pivot(string name) { Init(); return pivots.TryGetValue(name, out var t) ? t : null; }

        public void SetFlash(float f)
        {
            if (Mathf.Abs(f - flash) < 0.001f) return;
            flash = f;
            ApplyBlock();
        }

        public void SetTint(Color c)
        {
            if (c == tint) return;
            tint = c;
            ApplyBlock();
        }

        void ApplyBlock()
        {
            Init();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(FlashId, flash);
                if (tint != Color.white) mpb.SetColor(TintId, tint); else mpb.SetColor(TintId, Color.white);
                r.SetPropertyBlock(mpb);
            }
        }

        bool Has(int id) => animParams != null && animParams.Contains(id);
        public void AnimSpeed(float v) { if (Has(SpeedId)) Animator.SetFloat(SpeedId, v, 0.1f, Time.deltaTime); } // eased, so idle, walk and run blend
        public void AnimAttack() { if (Has(AttackId)) Animator.SetTrigger(AttackId); }
        public void AnimHit() { if (Has(HitId)) Animator.SetTrigger(HitId); }
        public void AnimSit(bool v) { if (Has(SitId)) Animator.SetBool(SitId, v); }
        public void AnimWindup(bool v) { if (Has(WindupId)) Animator.SetBool(WindupId, v); }
        public void AnimAir(bool v) { if (Has(AirId)) Animator.SetBool(AirId, v); }
        public void AnimGraze(bool v) { if (Has(GrazeId)) Animator.SetBool(GrazeId, v); }
        public void AnimHowl(bool v) { if (Has(HowlId)) Animator.SetBool(HowlId, v); }

        /// <summary>Sets a pivot's local transform from HTML node(...) parameters.</summary>
        public static void SetNode(Transform t, float px, float py, float pz, float rx, float ry, float rz)
        {
            if (t == null) return;
            t.localPosition = new Vector3(px, py, -pz);
            t.localRotation = Js.Euler(rx, ry, rz);
        }
    }
}
