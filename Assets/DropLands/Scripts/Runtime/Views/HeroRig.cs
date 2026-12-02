using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Poses the hero like drawHeroBody(): legs swing from the hips, arms from the shoulders, the sword arm chops
    /// (swing 1 -> 0), seated in the pouch the legs go forward and both hands grip the bands. Works on the generated
    /// placeholder (pivots Leg_L, Leg_R, Arm_L, Arm_R, Hand_R). An artist prefab with an Animator gets Speed / Attack /
    /// Hit / Sit / Air instead; the weapon goes on a child named Hand_R (put it under the rig's hand bone), and on
    /// a child named Back while seated.
    /// </summary>
    public sealed class HeroRig
    {
        public EntityView View { get; private set; }
        Transform legL, legR, armL, armR, hand, back, weaponObj;
        bool procedural;
        Vector3 seatedOffset;

        public void Bind(EntityView view, EntityVisual visual = null)
        {
            View = view;
            seatedOffset = visual != null ? visual.seatedOffset : Vector3.zero;
            legL = view.Pivot("Leg_L"); legR = view.Pivot("Leg_R");
            armL = view.Pivot("Arm_L"); armR = view.Pivot("Arm_R"); hand = view.Pivot("Hand_R");
            procedural = legL != null && armR != null && view.Animator == null;
            back = view.Pivot("Back");
            if (back == null)
            {
                back = new GameObject("Back").transform;
                back.SetParent(view.transform, false);
                EntityView.SetNode(back, 0.05f, 0.75f, 0.56f, 0, 0, -0.75f);
            }
            if (weaponObj != null) Attach(weaponObj, false);
        }

        public void SetWeapon(GameObject instance)
        {
            if (weaponObj != null) Object.Destroy(weaponObj.gameObject);
            weaponObj = instance != null ? instance.transform : null;
            if (weaponObj != null) Attach(weaponObj, false);
        }

        void Attach(Transform w, bool onBack)
        {
            var parent = onBack ? back : (hand != null ? hand : View.transform);
            if (w.parent != parent) { w.SetParent(parent, false); w.localPosition = Vector3.zero; w.localRotation = Quaternion.identity; w.localScale = Vector3.one; }
        }

        /// <summary>One frame of the hero (HTML space). swing: 1 at the start of a chop, falling to 0.</summary>
        public void Pose(Vector3 pos, float rx, float yaw, float rz, float scale, float walk, float swing, bool sit, float flash, bool moving, bool air = false)
        {
            if (View == null) return;
            var t = View.transform;
            t.position = Js.ToUnity(pos);
            t.rotation = Js.Euler(rx, yaw, rz);
            t.localScale = Vector3.one * scale;
            View.SetFlash(flash > 0 ? 1.4f : 0f);
            if (weaponObj != null) Attach(weaponObj, sit);
            if (!procedural)
            {
                if (sit) t.position += t.rotation * (seatedOffset * scale);
                View.AnimSit(sit);
                View.AnimAir(air);
                View.AnimSpeed(moving ? 2f : 0f);
                return;
            }
            float w = Mathf.Sin(walk) * 0.7f;
            if (sit)
            {
                EntityView.SetNode(legL, -0.19f, 0.72f, 0, 1.4f, 0, -0.1f);
                EntityView.SetNode(legR, 0.19f, 0.72f, 0, 1.4f, 0, 0.1f);
                EntityView.SetNode(armL, -0.46f, 1.36f, 0, 2.45f, 0, -0.45f);
                EntityView.SetNode(armR, 0.46f, 1.36f, 0, 2.45f, 0, 0.45f);
            }
            else
            {
                EntityView.SetNode(legL, -0.17f, 0.72f, 0, -w, 0, 0);
                EntityView.SetNode(legR, 0.17f, 0.72f, 0, w, 0, 0);
                EntityView.SetNode(armL, -0.46f, 1.36f, 0, -w * 0.8f, 0, 0.15f);
                const float up = 2.2f;
                float s = swing;
                float raRx = s > 0 ? (s > 0.6f ? (1 - s) / 0.4f * -up : -up + (0.6f - s) / 0.6f * (up + 1.2f)) : w * 0.8f - 0.3f;
                EntityView.SetNode(armR, 0.46f, 1.36f, 0, raRx, 0, -0.15f);
            }
            EntityView.SetNode(hand, 0, -0.66f, -0.05f, -1.35f, 0, 0);
        }

        public void Attack() { if (!procedural && View != null) View.AnimAttack(); }
        public void Hit() { if (!procedural && View != null) View.AnimHit(); }
    }

    /// <summary>
    /// Poses a fox (drawFox) or a sheep/cow (drawAnimal): legs trot, the tail wags, the head dips to graze, a fox
    /// crouches and leans back before a bite and lunges across the gap.
    /// </summary>
    public sealed class QuadrupedRig
    {
        public EntityView View { get; private set; }
        Transform head, tail, fl, fr, bl, br;
        bool procedural, wasLunge;
        float lastHit;

        public QuadrupedRig(EntityView view)
        {
            View = view;
            head = view.Pivot("Head"); tail = view.Pivot("Tail");
            fl = view.Pivot("Leg_FL"); fr = view.Pivot("Leg_FR"); bl = view.Pivot("Leg_BL"); br = view.Pivot("Leg_BR");
            procedural = fl != null && view.Animator == null;
        }

        void HitAnim(float hitT)
        {
            if (hitT > lastHit + 0.05f) View.AnimHit();
            lastHit = hitT;
        }

        /// <summary>pace: 0 still, 1 walking, 2 running (only Animator rigs tell walk from run).</summary>
        public void PoseFox(float x, float y, float z, float rot, float scale, bool moving, float lunge, float crouch, float howl, float hitT, float t, int id, float pace = -1)
        {
            float mv = moving && procedural ? Mathf.Sin(t * 18 + id) : 0;
            float lungeK = lunge > 0 ? Mathf.Sin((1 - lunge / 0.22f) * Mathf.PI) : 0;
            float fwd = lungeK * 1.5f - crouch * 0.3f;
            float sx = -Mathf.Sin(rot) * fwd, sz = -Mathf.Cos(rot) * fwd;
            var tr = View.transform;
            tr.position = Js.ToUnity(x + sx, y + Mathf.Abs(mv) * 0.06f - crouch * 0.12f, z + sz);
            tr.rotation = Js.Euler(-crouch * 0.25f + lungeK * 0.15f, rot, 0);
            tr.localScale = Vector3.one * scale;
            View.SetFlash(hitT > 0.1f ? 0.9f : crouch * (0.6f + 0.4f * Mathf.Sin(t * 40)));
            View.SetTint(crouch > 0 ? new Color(1f, 1f - 0.6f * crouch, 1f - 0.5f * crouch) : Color.white);
            if (!procedural)
            {
                View.AnimSpeed(pace >= 0 ? pace : moving ? 2 : 0);
                View.AnimWindup(crouch > 0);
                View.AnimHowl(howl > 0);
                bool lg = lunge > 0;
                if (lg && !wasLunge) View.AnimAttack();
                wasLunge = lg;
                HitAnim(hitT);
                return;
            }
            Legs(mv * 0.6f, 0.15f, 0.18f, -0.3f, 0.38f);
            float wag = Mathf.Sin(t * 6 + id) * 0.25f;
            EntityView.SetNode(tail, 0, 0.62f, 0.5f, 0.7f + crouch * 0.5f, wag, 0);
            EntityView.SetNode(head, 0, 0.8f, -0.45f, -0.9f * howl, 0, 0);
        }

        public void PoseAnimal(float x, float y, float z, float rot, float scale, bool moving, bool grazing, float hitT, float t, int id, float pace = -1)
        {
            float mv = moving && procedural ? Mathf.Sin(t * 14 + id) : 0;
            var tr = View.transform;
            tr.position = Js.ToUnity(x, y + Mathf.Abs(mv) * 0.08f, z);
            tr.rotation = Js.Yaw(rot);
            tr.localScale = Vector3.one * scale;
            View.SetFlash(hitT > 0.1f ? 0.8f : 0);
            if (!procedural) { View.AnimSpeed(pace >= 0 ? pace : moving ? 1 : 0); View.AnimGraze(grazing && !moving); HitAnim(hitT); return; }
            Legs(mv * 0.5f, 0.3f, 0.2f, -0.45f, 0.45f);
            float g = grazing ? 1 : 0;
            float hy = 0.9f - 0.42f * g + 0.03f * g * Mathf.Sin(t * 6 + id), hz = -0.8f - 0.12f * g;
            EntityView.SetNode(head, 0, hy, hz, 0.5f * g, 0, 0);
        }

        void Legs(float swing, float lx, float ly, float zFront, float zBack)
        {
            // rx = moving x k x (lx * lz > 0 ? 1 : -1)
            EntityView.SetNode(fl, -lx, ly, zFront, swing, 0, 0);
            EntityView.SetNode(fr, lx, ly, zFront, -swing, 0, 0);
            EntityView.SetNode(bl, -lx, ly, zBack, -swing, 0, 0);
            EntityView.SetNode(br, lx, ly, zBack, swing, 0, 0);
        }
    }
}
