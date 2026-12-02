using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DropLands
{
    // Input (HTML: pointerdown / pointermove / pointerup on #game). One finger: at the slingshot it pulls the elastic,
    // in the field it is a joystick that appears where you press. Finger positions are converted to the HTML game's
    // CSS px (y down) so every distance in AimConfig means what it meant in the browser.
    public partial class DropLandsGame
    {
        public sealed class Joy { public float sx, sy, x, y; }
        AimModel.State aim;
        Joy joy;
        Vector2 aimPress;
        bool pointerOwned;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        public Joy Joystick => joy;
        public float CssScale => AM.referenceScreenHeight / Mathf.Max(1, Screen.height);

        Vector2 ToCss(Vector2 screen) => new Vector2(screen.x * CssScale, (Screen.height - screen.y) * CssScale);
        public Vector2 CssToScreen(Vector2 css) => new Vector2(css.x / CssScale, Screen.height - css.y / CssScale);

        bool OverUI(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            uiHits.Clear();
            EventSystem.current.RaycastAll(ped, uiHits);
            return uiHits.Count > 0;
        }

        Pointer activePointer;

        /// <summary>
        /// The pointer that is pressing now. Pointer.current is not used: after the Device Simulator has run, it can stay
        /// pointed at the simulator's touchscreen (and the simulator leaves the mouse disabled), so the Game view got
        /// no input at all. This looks at every enabled pointer (mouse, pen, touchscreen) and follows the one pressed.
        /// </summary>
        Pointer PressedPointer()
        {
            if (activePointer != null && activePointer.added && activePointer.enabled && (activePointer.press.isPressed || activePointer.press.wasReleasedThisFrame))
                return activePointer;
            activePointer = null;
            foreach (var d in InputSystem.devices)
            {
                if (d is Pointer ptr && ptr.enabled && ptr.press.wasPressedThisFrame) { activePointer = ptr; break; }
            }
            return activePointer;
        }

#if UNITY_EDITOR
        float mouseCheckT;
        /// <summary>The Device Simulator disables the mouse while it is open and sometimes doesn't turn it back on.
        /// In the plain Game view (not simulating a phone) the mouse is switched back on.</summary>
        void KeepEditorMouseAlive()
        {
            if ((mouseCheckT -= Time.unscaledDeltaTime) > 0) return;
            mouseCheckT = 0.5f;
            if (UnityEngine.Device.Application.isMobilePlatform) return; // simulating a phone: leave it to the simulator
            foreach (var d in InputSystem.devices)
                if (d is Mouse m && !m.enabled) InputSystem.EnableDevice(m);
        }
#endif

        void UpdateInput()
        {
#if UNITY_EDITOR
            KeepEditorMouseAlive();
#endif
            var p = PressedPointer();
            if (p == null) return;
            Vector2 pos = p.position.ReadValue();
            if (p.press.wasPressedThisFrame)
            {
                if (OverUI(pos)) { pointerOwned = false; activePointer = null; return; }
                pointerOwned = true;
                PointerDown(ToCss(pos));
            }
            else if (p.press.isPressed && pointerOwned) PointerMove(ToCss(pos));
            if (p.press.wasReleasedThisFrame)
            {
                if (pointerOwned) { pointerOwned = false; PointerUp(); }
                activePointer = null;
            }
        }

        void PointerDown(Vector2 css)
        {
            if (mode == Mode.Base)
            {
                aim = aimModel.Begin(css.x, css.y, Time.realtimeSinceStartupAsDouble * 1000);
                aimPress = css;
                mode = Mode.Aim;
                sfx.Play(Sfx.Stretch, 0.9f);
                if (hud != null) hud.Refresh();
            }
            else if (mode == Mode.Explore || mode == Mode.Calling)
            {
                joy = new Joy { sx = css.x, sy = css.y };
            }
        }

        void PointerMove(Vector2 css)
        {
            if (aim != null && mode == Mode.Aim)
            {
                aimModel.Move(aim, css.x, css.y, Time.realtimeSinceStartupAsDouble * 1000, stats.range);
                int step = Mathf.FloorToInt(aim.pull * 10);
                if (step != aim.lastStep) { aim.lastStep = step; sfx.Play(Sfx.Stretch, 0.8f + aim.pull * 0.9f); }
            }
            if (joy != null)
            {
                float dx = css.x - joy.sx, dy = css.y - joy.sy, len = Js.Hypot(dx, dy);
                const float max = 46f;
                if (len > max) { dx = dx / len * max; dy = dy / len * max; }
                joy.x = dx / max; joy.y = dy / max;
            }
        }

        void PointerUp()
        {
            if (aim != null && mode == Mode.Aim)
            {
                if (AM.Launches(aim.power, stats.range)) Launch();
                else { aim = null; mode = Mode.Base; if (hud != null) hud.Refresh(); }
            }
            joy = null;
        }

        /// <summary>Knob offset for the HUD (CSS px), or null when no stick shows.</summary>
        public bool StickVisual(out Vector2 centreCss, out Vector2 knobCss, out bool aiming)
        {
            aiming = aim != null && mode == Mode.Aim;
            if (aiming)
            {
                float sx = Mathf.Clamp(aim.vx / AM.sidePx, -1, 1);
                Vector2 k = new Vector2(sx * AM.knobPx, aim.pull * AM.knobPx);
                if (k.magnitude > AM.knobPx) k = k.normalized * AM.knobPx;
                centreCss = aimPress; knobCss = k;
                return true;
            }
            if (joy != null) { centreCss = new Vector2(joy.sx, joy.sy); knobCss = new Vector2(joy.x * 46, joy.y * 46); return true; }
            centreCss = knobCss = Vector2.zero;
            return false;
        }
    }
}
