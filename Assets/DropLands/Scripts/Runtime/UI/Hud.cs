using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DropLands
{
    /// <summary>
    /// The HUD, built at runtime from UIStyle (HTML: index markup + style.css): resource chips at the top, the power bar
    /// while aiming, the three upgrade cards at the slingshot, the bag and the call-home button in the field, the
    /// joystick where the finger presses, HP bars and damage numbers over the world, the death panel.
    /// Layout units are the HTML game's CSS px on a 390 x 844 portrait screen.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public enum FloatKind { Damage, Hurt, Gain, GainSmall }

        DropLandsGame game;
        GameConfig cfg;
        UIStyle st;
        Canvas canvas;
        RectTransform rootRt, worldLayer;
        Font font;
        Sprite rounded, circle, pill, heart;

        readonly Text[] chipText = new Text[3];
        readonly RectTransform[] chips = new RectTransform[3];
        RectTransform powerRt; Image powerFill; Text powerText;
        RectTransform cardsRt; readonly Card[] cards = new Card[3];
        RectTransform bagRt; readonly Text[] bagText = new Text[3]; readonly GameObject[] bagSlot = new GameObject[3];
        RectTransform homeRt; Image homeFill;
        RectTransform deathRt; Text deathText;
        RectTransform menuRt; Text soundText, resetText; bool resetArmed;
        Image hurtImg; float hurtT;
        RectTransform joyRing, joyKnob, joyLine;
        Bar heroBar;
        readonly List<Bar> bars = new List<Bar>();
        readonly List<FloatItem> floats = new List<FloatItem>();
        float pulseT;

        sealed class Card { public Button btn; public Image bg, prog, costIcon; public Text name, lv, stat, cost, evo; public Image icon; public Image[] pips; public UpgradeKind kind; public RectTransform rt; public float pop; }
        sealed class Bar { public RectTransform rt; public Image fill, lag, shine, frame, heart; public Text num; public float lagK = 1, lastK = -1, punch; public bool hero; }
        sealed class FloatItem { public Text text; public Image icon; public Vector3 pos; public float t, life, delay; public FloatKind kind; public Vector2 jitter; }

        // ------------------------------------------------------------------ build
        public void Bind(DropLandsGame g, GameConfig c)
        {
            game = g; cfg = c; st = c.ui;
            font = st != null && st.font != null ? st.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rounded = MakeRounded(64, 22); circle = MakeRounded(128, 64, false);
            pill = MakeRounded(68, 32); heart = MakeHeart(64); // 4 px solid middle so the 9-slice centre isn't empty
            if (st != null && st.panelSprite != null) rounded = st.panelSprite;
            if (st != null && st.circleSprite != null) circle = st.circleSprite;
            BuildCanvas();
            Refresh();
        }

        Color Panel => st != null ? st.panel : new Color(0.07f, 0.1f, 0.086f, 0.78f);
        Color TextCol => st != null ? st.text : Color.white;
        Color Accent => st != null ? st.accent : new Color(1f, 0.81f, 0.29f);
        Color Muted => st != null ? st.muted : new Color(0.72f, 0.76f, 0.69f);
        Color Good => st != null ? st.good : new Color(0.49f, 0.86f, 0.42f);

        static Sprite MakeRounded(int size, int radius, bool slice = true)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, slice ? new Vector4(radius, radius, radius, radius) : Vector4.zero);
        }

        static RectTransform Rt(GameObject go, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        Image Img(Transform parent, string name, Color col, Sprite sprite, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, float ppu = 1f)
        {
            var go = new GameObject(name);
            Rt(go, parent, aMin, aMax, pivot, pos, size);
            var im = go.AddComponent<Image>();
            im.color = col; im.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) { im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = ppu; }
            im.raycastTarget = false;
            return im;
        }

        Text Txt(Transform parent, string name, string s, int size, Color col, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sz, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject(name);
            Rt(go, parent, aMin, aMax, pivot, pos, sz);
            var t = go.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.color = col; t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(0, -1.5f);
            return t;
        }

        Sprite ResIcon(ResourceKind k) { var r = cfg.Resource(k); return r != null ? r.icon : null; }

        void BuildCanvas()
        {
            var cgo = new GameObject("HUD Canvas");
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.matchWidthOrHeight = 1f;
            cgo.AddComponent<GraphicRaycaster>();
            rootRt = cgo.GetComponent<RectTransform>();

            worldLayer = Rt(new GameObject("World Labels"), rootRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero);

            // hurt vignette
            hurtImg = Img(rootRt, "Hurt", new Color(1, 0.15f, 0.1f, 0), null, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // top chips (what is safe at home)
            var top = Rt(new GameObject("Top"), rootRt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -58), new Vector2(-36, 32));
            for (int i = 0; i < 3; i++)
            {
                var k = (ResourceKind)i;
                var bg = Img(top, "Chip " + k, Panel, rounded, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(i * 92, 0), new Vector2(86, 30), 1.6f);
                chips[i] = bg.rectTransform;
                var ic = Img(bg.transform, "Icon", Color.white, ResIcon(k), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(20, 20));
                ic.preserveAspect = true;
                if (ResIcon(k) == null) { ic.enabled = false; Txt(bg.transform, "Emoji", cfg.Resource(k).emoji, 15, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(20, 20)); }
                chipText[i] = Txt(bg.transform, "Value", "0", 15, TextCol, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(-34, 0));
            }
            // settings
            var menuBtnImg = Img(rootRt, "Menu Button", Panel, circle, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(36, 36));
            menuBtnImg.raycastTarget = true;
            var mb = menuBtnImg.gameObject.AddComponent<Button>();
            if (st != null && st.settingsIcon != null) { var gi = Img(menuBtnImg.transform, "Icon", Color.white, st.settingsIcon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22)); gi.preserveAspect = true; }
            else Txt(menuBtnImg.transform, "Glyph", "≡", 20, TextCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mb.onClick.AddListener(() => { resetArmed = false; menuRt.gameObject.SetActive(!menuRt.gameObject.activeSelf); RefreshMenu(); });

            // power bar
            powerRt = Rt(new GameObject("Power"), rootRt, new Vector2(0.15f, 1), new Vector2(0.85f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(0, 34));
            var pbg = Img(powerRt, "Bar", new Color(0, 0, 0, 0.45f), rounded, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 12), 5f);
            powerFill = Img(pbg.transform, "Fill", new Color(1f, 0.81f, 0.29f), rounded, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 0), 5f);
            powerText = Txt(powerRt, "Text", "", 14, TextCol, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(0, 20));

            // upgrade cards
            cardsRt = Rt(new GameObject("Upgrades"), rootRt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 58), new Vector2(-36, 122));
            for (int i = 0; i < 3; i++) cards[i] = BuildCard(i);

            // bag (what you carry)
            bagRt = Rt(new GameObject("Bag"), rootRt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 64), new Vector2(240, 52));
            var bagBg = Img(bagRt, "Bg", Panel, rounded, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(240, 52), 1.4f);
            var bagIcon = Img(bagBg.transform, "Backpack", Color.white, st != null ? st.bagIcon : null, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(38, 38));
            bagIcon.preserveAspect = true; if (bagIcon.sprite == null) bagIcon.enabled = false;
            for (int i = 0; i < 3; i++)
            {
                var slot = new GameObject("Slot " + (ResourceKind)i);
                var srt = Rt(slot, bagBg.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50 + i * 62, 0), new Vector2(58, 40));
                var ic = Img(srt, "Icon", Color.white, ResIcon((ResourceKind)i), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(22, 22));
                ic.preserveAspect = true;
                bagText[i] = Txt(srt, "Count", "0", 15, TextCol, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(-24, 0));
                bagSlot[i] = slot;
            }

            // call home
            var hb = Img(rootRt, "Home Button", Panel, circle, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 58), new Vector2(66, 66));
            hb.raycastTarget = true;
            homeRt = hb.rectTransform;
            homeFill = Img(hb.transform, "Fill", new Color(1f, 0.81f, 0.29f, 0.85f), circle, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            homeFill.type = Image.Type.Filled; homeFill.fillMethod = Image.FillMethod.Radial360; homeFill.fillOrigin = (int)Image.Origin360.Top; homeFill.fillAmount = 0;
            var he = Img(hb.transform, "Eagle", Color.white, st != null ? st.homeButtonIcon : null, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            he.preserveAspect = true;
            hb.gameObject.AddComponent<Button>().onClick.AddListener(() => game.ToggleCall());

            // joystick
            joyRing = Img(rootRt, "Joystick", new Color(0.08f, 0.12f, 0.1f, 0.18f), circle, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150)).rectTransform;
            var ringOutline = joyRing.gameObject.AddComponent<UnityEngine.UI.Outline>(); ringOutline.effectColor = new Color(1, 1, 1, 0.6f); ringOutline.effectDistance = new Vector2(2, 2);
            joyLine = Img(joyRing, "Line", new Color(1f, 0.85f, 0.45f, 0.7f), null, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), Vector2.zero, new Vector2(2, 75)).rectTransform;
            joyKnob = Img(joyRing, "Knob", new Color(1, 1, 1, 0.7f), circle, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46)).rectTransform;

            heroBar = MakeBar(72, 11, true);

            // death
            deathRt = Img(rootRt, "Death", new Color(0.1f, 0.02f, 0.02f, 0.82f), rounded, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(320, 200), 1f).rectTransform;
            deathRt.GetComponent<Image>().raycastTarget = true;
            Txt(deathRt, "Title", "You fell", 28, st != null ? st.danger : new Color(1, 0.35f, 0.29f), TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(0, 34));
            deathText = Txt(deathRt, "Lost", "", 15, TextCol, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(-30, 70), FontStyle.Normal);
            deathText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rb = Img(deathRt, "Back", Accent, rounded, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(180, 44), 1.2f);
            rb.raycastTarget = true;
            Txt(rb.transform, "Label", "Back to camp", 17, new Color(0.12f, 0.16f, 0.13f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rb.gameObject.AddComponent<Button>().onClick.AddListener(() => game.Respawn());
            deathRt.gameObject.SetActive(false);

            // menu
            menuRt = Img(rootRt, "Menu", new Color(0.086f, 0.13f, 0.106f, 0.96f), rounded, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 230), 1f).rectTransform;
            menuRt.GetComponent<Image>().raycastTarget = true;
            Txt(menuRt, "Title", "Droplands", 22, Accent, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(0, 30));
            soundText = MenuButton(menuRt, -60, () => { game.SetMuted(!game.Muted); RefreshMenu(); });
            resetText = MenuButton(menuRt, -112, () => { if (!resetArmed) { resetArmed = true; RefreshMenu(); } else game.ResetProgress(); });
            var close = MenuButton(menuRt, -164, () => menuRt.gameObject.SetActive(false)); close.text = "Close";
            menuRt.gameObject.SetActive(false);
        }

        Text MenuButton(RectTransform parent, float y, UnityEngine.Events.UnityAction act)
        {
            var b = Img(parent, "Button", new Color(1, 1, 1, 0.08f), rounded, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(240, 42), 1.2f);
            b.raycastTarget = true;
            b.gameObject.AddComponent<Button>().onClick.AddListener(act);
            return Txt(b.transform, "Label", "", 16, TextCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        void RefreshMenu()
        {
            soundText.text = game.Muted ? "Sound: off" : "Sound: on";
            resetText.text = resetArmed ? "Tap again to erase everything" : "Reset progress";
            resetText.color = resetArmed ? (st != null ? st.danger : Color.red) : TextCol;
        }

        Card BuildCard(int i)
        {
            var kind = (UpgradeKind)i;
            var c = new Card { kind = kind };
            var go = new GameObject("Card " + kind);
            c.rt = Rt(go, cardsRt, new Vector2(i / 3f, 0), new Vector2((i + 1) / 3f, 1), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-6, 0));
            c.bg = go.AddComponent<Image>(); c.bg.sprite = rounded; c.bg.type = Image.Type.Sliced; c.bg.pixelsPerUnitMultiplier = 1.4f; c.bg.color = Panel;
            c.btn = go.AddComponent<Button>();
            c.btn.onClick.AddListener(() => { if (game.Buy(kind)) c.pop = 1; else c.pop = -1; });
            var up = cfg.Upgrade(kind);
            c.icon = Img(c.rt, "Icon", Color.white, up != null ? up.icon : null, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(7, -7), new Vector2(20, 20));
            c.icon.preserveAspect = true;
            c.name = Txt(c.rt, "Name", up != null ? up.displayName : kind.ToString(), 14, TextCol, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(31, -9), new Vector2(-34, 18));
            c.lv = Txt(c.rt, "Level", "Level 1", 11, Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(8, -31), new Vector2(-10, 14));
            c.stat = Txt(c.rt, "Stat", "", 11, Muted, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(8, -46), new Vector2(-10, 30), FontStyle.Normal);
            c.stat.supportRichText = true;
            c.pips = new Image[5];
            for (int p = 0; p < 5; p++)
            {
                bool big = p == 4;
                c.pips[p] = Img(c.rt, "Pip", new Color(1, 1, 1, 0.18f), rounded, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(8 + p * 13, 38), new Vector2(big ? 12 : 10, big ? 10 : 6), 8f);
            }
            c.evo = Txt(c.rt, "Evolve", "EVOLVE", 11, Accent, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0.5f), new Vector2(8, 38), new Vector2(-10, 14));
            var cost = Img(c.rt, "Cost", new Color(0, 0, 0, 0.35f), rounded, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-12, 22), 3f);
            c.prog = Img(cost.transform, "Progress", new Color(Good.r, Good.g, Good.b, 0.45f), rounded, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, 3f);
            c.costIcon = Img(cost.transform, "Icon", Color.white, up != null && up.resource != null ? up.resource.icon : null, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(16, 16));
            c.costIcon.preserveAspect = true;
            c.cost = Txt(cost.transform, "Text", "", 12, TextCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8, 0), Vector2.zero);
            c.cost.supportRichText = true;
            return c;
        }

        /// <summary>A heart (for the hero's HP bar), anti-aliased.</summary>
        static Sprite MakeHeart(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            const int ss = 4;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / ss) / size - 0.5f) * 2.6f, v = ((y + (sy + 0.5f) / ss) / size - 0.45f) * 2.6f;
                            float a = u * u + v * v - 1;
                            if (a * a * a - u * u * v * v * v <= 0) inside++;
                        }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(inside * 255 / (ss * ss)));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        /// <summary>ppu multiplier that makes the 32 px rounded corners of `pill` a full half-circle at this height.</summary>
        static float PillPpu(float h) => 32f / Mathf.Max(1f, h * 0.5f);

        /// <summary>
        /// A chunky game-style bar: dark rim, dark-red track, a cream "damage taken" lag, the coloured fill with a light
        /// band on top and a darker bottom, quarter ticks, and for the hero a heart badge and the HP number.
        /// </summary>
        Bar MakeBar(float w, float h, bool hero)
        {
            float rim = hero ? 2.5f : 1.75f;
            float hs = h + rim * 2 + 9;              // the hero's heart badge
            float inset = hero ? hs * 0.4f : 0;      // the track starts right of the badge
            var frame = Img(worldLayer, hero ? "Hero HP" : "HP", new Color(0.07f, 0.05f, 0.08f, 0.95f), pill, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(w + rim * 2 + inset, h + rim * 2), PillPpu(h + rim * 2));
            var b = new Bar { rt = frame.rectTransform, frame = frame, hero = hero };
            var track = Img(frame.transform, "Track", new Color(0.24f, 0.1f, 0.1f, 1f), pill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PillPpu(h));
            track.rectTransform.offsetMin = new Vector2(rim + inset, rim); track.rectTransform.offsetMax = new Vector2(-rim, -rim);
            b.lag = Img(track.transform, "Lag", new Color(1f, 0.93f, 0.74f), pill, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, PillPpu(h));
            b.fill = Img(track.transform, "Fill", Color.white, pill, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, PillPpu(h));
            // bottom shade and top shine give the fill some body
            Img(b.fill.transform, "Shade", new Color(0, 0, 0, 0.22f), pill, new Vector2(0, 0), new Vector2(1, 0.42f), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero, PillPpu(h * 0.42f));
            b.shine = Img(b.fill.transform, "Shine", new Color(1, 1, 1, 0.38f), pill, new Vector2(0, 0.55f), new Vector2(1, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-h * 0.6f, 0), PillPpu(h * 0.3f));
            // quarter ticks
            for (int i = 1; i < 4; i++)
                Img(track.transform, "Tick", new Color(0, 0, 0, 0.28f), null, new Vector2(i / 4f, 0.15f), new Vector2(i / 4f, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(hero ? 1.5f : 1f, 0));
            if (hero)
            {
                var badge = Img(frame.transform, "Badge", new Color(0.07f, 0.05f, 0.08f, 0.95f), circle, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1, 0), new Vector2(hs, hs));
                b.heart = Img(badge.transform, "Heart", new Color(1f, 0.32f, 0.36f), heart, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(hs * 0.68f, hs * 0.68f));
                Img(b.heart.transform, "Glint", new Color(1, 1, 1, 0.55f), circle, new Vector2(0.3f, 0.68f), new Vector2(0.3f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(hs * 0.14f, hs * 0.14f));
                b.num = Txt(frame.transform, "Num", "", 10, Color.white, TextAnchor.MiddleLeft, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(30, 14));
                var ol = b.num.gameObject.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0.07f, 0.05f, 0.08f, 0.95f); ol.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return b;
        }

        // ------------------------------------------------------------------ state -> UI
        public void Refresh(bool pulse = false)
        {
            if (game == null || cardsRt == null) return;
            if (pulse) pulseT = 0.5f;
            var save = game.Save;
            for (int i = 0; i < 3; i++) chipText[i].text = Js.Fmt(save.bank.Get((ResourceKind)i));
            var mode = game.mode;
            bool atBase = mode == DropLandsGame.Mode.Base;
            cardsRt.gameObject.SetActive(atBase);
            bool exploring = mode == DropLandsGame.Mode.Explore || mode == DropLandsGame.Mode.Calling;
            bagRt.gameObject.SetActive(exploring);
            homeRt.gameObject.SetActive(exploring && game.CanCallHome);
            var bag = game.Carried;
            float x = 50;
            for (int i = 0; i < 3; i++)
            {
                int v = bag.Get((ResourceKind)i);
                bagSlot[i].SetActive(v > 0);
                bagText[i].text = Js.Fmt(v);
                if (v > 0) { ((RectTransform)bagSlot[i].transform).anchoredPosition = new Vector2(x, 0); x += 22 + 10 + bagText[i].preferredWidth + 6; }
            }
            ((RectTransform)bagRt.GetChild(0)).sizeDelta = new Vector2(Mathf.Max(52, x), 52);
            foreach (var c in cards) RefreshCard(c);
        }

        void RefreshCard(Card c)
        {
            var up = cfg.Upgrade(c.kind);
            var save = game.Save;
            bool locked = game.UpgradeLocked(c.kind);
            int lvl = game.UpgradeLevel(c.kind), cost = game.UpgradeCost(c.kind), have = save.bank.Get(up.resource.kind);
            bool ok = !locked && have >= cost, major = !locked && cfg.progression.IsMajor(lvl + 1);
            c.bg.color = ok ? new Color(Panel.r + 0.05f, Panel.g + 0.12f, Panel.b + 0.04f, 0.9f) : Panel;
            var outline = c.bg.GetComponent<UnityEngine.UI.Outline>();
            if (outline == null) outline = c.bg.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = major ? new Color(Accent.r, Accent.g, Accent.b, 0.9f) : ok ? new Color(Good.r, Good.g, Good.b, 0.7f) : new Color(1, 1, 1, 0.08f);
            outline.effectDistance = new Vector2(2, -2);
            string name = c.kind == UpgradeKind.Weapon && !locked ? game.stats.weapon.displayName : up.displayName;
            c.name.text = name;
            Sprite icon = c.kind == UpgradeKind.Weapon && !locked && game.stats.weapon.icon != null ? game.stats.weapon.icon : up.icon;
            c.icon.sprite = icon; c.icon.enabled = icon != null;
            var resIcon = up.resource;
            if (locked)
            {
                c.lv.text = "Find a weapon"; c.stat.text = "Bare hands";
                foreach (var p in c.pips) p.gameObject.SetActive(false);
                c.evo.gameObject.SetActive(false);
                c.cost.text = Js.Fmt(have); c.prog.rectTransform.anchorMax = new Vector2(0, 1);
                return;
            }
            c.lv.text = (c.kind == UpgradeKind.Weapon ? "Skill " : "Level ") + lvl;
            float a = game.UpgradeValue(c.kind, lvl), b = game.UpgradeValue(c.kind, lvl + 1);
            string extra = c.kind == UpgradeKind.Body && lvl > 5 ? $" · x{cfg.progression.BodyImpact(lvl)}" : "";
            c.stat.text = $"{up.statName}{extra}\n<color=#{ColorUtility.ToHtmlStringRGB(TextCol)}><b>{Js.Fmt(a)}</b> → <b>{Js.Fmt(b)}</b></color> {up.unit}";
            for (int p = 0; p < 5; p++)
            {
                c.pips[p].gameObject.SetActive(!major);
                bool on = lvl % 5 >= p + 1;
                c.pips[p].color = p == 4 ? (on ? Accent : new Color(Accent.r, Accent.g, Accent.b, 0.18f)) : (on ? Good : new Color(1, 1, 1, 0.18f));
            }
            c.evo.gameObject.SetActive(major);
            c.cost.text = $"{Js.Fmt(have)}/{Js.Fmt(cost)}";
            c.prog.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(have / (float)Mathf.Max(1, cost)), 1);
        }

        public void ShowDeath(bool show)
        {
            if (deathRt == null) return;
            deathRt.gameObject.SetActive(show);
            if (show)
            {
                var s = game.Save;
                string waits = s.hasDrop ? $"Waiting under the beacon: <b>{BagText(s.dropBag)}</b>" : "";
                string lost = game.DeathLost > 0 ? $"\nLost: {Js.Fmt(game.DeathLost)} resources" : "";
                deathText.supportRichText = true;
                deathText.text = (waits + lost).Trim().Length > 0 ? waits + lost + (s.hasDrop ? "\n<size=12>Look for the beacon from base.</size>" : "") : "You were not carrying anything.\n<size=12>What you discovered stays discovered.</size>";
            }
        }

        string BagText(Bag b)
        {
            var parts = new List<string>();
            for (int i = 0; i < 3; i++) { int v = b.Get((ResourceKind)i); if (v > 0) parts.Add($"{Js.Fmt(v)} {cfg.Resource((ResourceKind)i).displayName.ToLowerInvariant()}"); }
            return string.Join("  ", parts);
        }

        public void HurtFlash() { hurtT = 0.35f; }

        public void FloatText(Vector3 jsPos, string text, FloatKind kind, float delay = 0, Sprite icon = null)
        {
            if (worldLayer == null) return;
            FloatItem f = null;
            foreach (var o in floats) if (o.t >= o.life) { f = o; break; }
            if (f == null)
            {
                f = new FloatItem();
                f.text = Txt(worldLayer, "Float", "", 18, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
                var o = f.text.gameObject.AddComponent<UnityEngine.UI.Outline>(); o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(1.2f, -1.2f);
                f.icon = Img(f.text.transform, "Icon", Color.white, null, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(20, 20));
                f.icon.preserveAspect = true;
                floats.Add(f);
            }
            f.text.text = text; f.pos = jsPos; f.t = 0; f.life = 1.1f; f.delay = delay; f.kind = kind;
            f.jitter = new Vector2(Random.Range(-14f, 14f), 0);
            switch (kind)
            {
                case FloatKind.Damage: f.text.fontSize = 18; f.text.color = Color.white; break;
                case FloatKind.Hurt: f.text.fontSize = 20; f.text.color = st != null ? st.danger : new Color(1, 0.35f, 0.29f); break;
                case FloatKind.Gain: f.text.fontSize = 22; f.text.color = Accent; f.life = 1.6f; break;
                default: f.text.fontSize = 15; f.text.color = Accent; break;
            }
            f.icon.sprite = icon; f.icon.enabled = icon != null;
            if (icon != null) { float sz = f.text.fontSize * 1.1f; f.icon.rectTransform.sizeDelta = new Vector2(sz, sz); f.icon.rectTransform.anchoredPosition = new Vector2(f.text.preferredWidth / 2 + 3, 0); }
            f.text.gameObject.SetActive(delay <= 0);
        }

        // ------------------------------------------------------------------ per frame
        public void Tick(float dt)
        {
            if (game == null || canvas == null) return;
            float sf = canvas.scaleFactor;
            var mode = game.mode;
            // power bar
            bool aiming = mode == DropLandsGame.Mode.Aim && game.Aim != null;
            powerRt.gameObject.SetActive(aiming);
            if (aiming)
            {
                var a = game.Aim;
                powerFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(a.pull), 1);
                powerFill.color = Color.Lerp(new Color(0.49f, 0.86f, 0.42f), new Color(1f, 0.48f, 0.23f), a.pull);
                powerText.text = game.AimLaunches ? $"{Mathf.RoundToInt(game.AimDistance)} m" : "";
            }
            // joystick
            if (game.StickVisual(out var c, out var k, out bool aimStick))
            {
                joyRing.gameObject.SetActive(true);
                Vector2 screen = game.CssToScreen(c);
                joyRing.anchoredPosition = screen / sf;
                float size = aimStick ? 150 : 92;
                joyRing.sizeDelta = new Vector2(size, size);
                joyKnob.anchoredPosition = new Vector2(k.x, -k.y);
                joyLine.gameObject.SetActive(aimStick);
            }
            else joyRing.gameObject.SetActive(false);
            // home button fill
            if (homeRt.gameObject.activeSelf) homeFill.fillAmount = game.CallProgress;
            // hurt flash
            hurtT = Mathf.Max(0, hurtT - dt);
            hurtImg.color = new Color(1, 0.15f, 0.1f, hurtT / 0.35f * 0.28f);
            // chips pulse
            pulseT = Mathf.Max(0, pulseT - dt);
            float ps = 1 + 0.12f * Mathf.Sin(Mathf.Clamp01(pulseT / 0.5f) * Mathf.PI);
            foreach (var ch in chips) ch.localScale = Vector3.one * ps;
            foreach (var cd in cards)
            {
                if (cd.pop > 0) { cd.pop = Mathf.Max(0, cd.pop - dt * 3); cd.rt.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(cd.pop * Mathf.PI)); }
                else if (cd.pop < 0) { cd.pop = Mathf.Min(0, cd.pop + dt * 3); cd.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(cd.pop * 30) * 3); }
                else { cd.rt.localScale = Vector3.one; cd.rt.localRotation = Quaternion.identity; }
            }
            // hero HP bar
            var h = game.Hero;
            bool fieldMode = mode == DropLandsGame.Mode.Explore || mode == DropLandsGame.Mode.Calling;
            heroBar.rt.gameObject.SetActive(fieldMode);
            if (fieldMode) PlaceBar(heroBar, new Vector3(h.x, h.y + 3.05f * game.stats.scale, h.z), h.hp / Mathf.Max(1, game.stats.maxHp), Js.Fmt(Mathf.Max(0, Mathf.Ceil(h.hp))), sf, dt,
                h.hp / game.stats.maxHp < 0.3f ? (st != null ? st.hpLow : Color.red) : (st != null ? st.hpFill : Color.green));
            int bi = 0;
            foreach (var (pos, kk, kind) in game.HpBars())
            {
                if (bi >= bars.Count) bars.Add(MakeBar(46, 6, false));
                var b = bars[bi++];
                if (!b.rt.gameObject.activeSelf) { b.lastK = -1; b.lagK = 1; b.punch = 0; }
                b.rt.gameObject.SetActive(true);
                PlaceBar(b, pos, kk, "", sf, dt, kind == 1 ? (st != null ? st.enemyHp : Color.red) : (st != null ? st.envHp : Color.yellow));
            }
            for (; bi < bars.Count; bi++) bars[bi].rt.gameObject.SetActive(false);
            // floating numbers
            foreach (var f in floats)
            {
                if (f.t >= f.life) { if (f.text.gameObject.activeSelf) f.text.gameObject.SetActive(false); continue; }
                if (f.delay > 0) { f.delay -= dt; if (f.delay <= 0) f.text.gameObject.SetActive(true); continue; }
                f.t += dt;
                var sp = game.WorldToScreen(f.pos);
                if (sp.z <= 0) { f.text.enabled = false; continue; }
                f.text.enabled = true;
                float u = f.t / f.life;
                f.text.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y) / sf + f.jitter + new Vector2(0, 46 * Js.EaseOut(Mathf.Min(1, u * 1.6f)));
                var col = f.text.color; col.a = u < 0.6f ? 1 : 1 - (u - 0.6f) / 0.4f; f.text.color = col;
                if (f.icon.enabled) f.icon.color = new Color(1, 1, 1, col.a);
                float pop = u < 0.12f ? 0.6f + u / 0.12f * 0.55f : 1.15f - Mathf.Min(0.15f, (u - 0.12f) * 0.6f);
                f.text.rectTransform.localScale = Vector3.one * pop;
            }
        }

        void PlaceBar(Bar b, Vector3 jsPos, float k, string num, float sf, float dt, Color fill)
        {
            var sp = game.WorldToScreen(jsPos);
            if (sp.z <= 0) { b.rt.gameObject.SetActive(false); return; }
            k = Mathf.Clamp01(k);
            if (b.lastK >= 0 && k < b.lastK - 0.001f) b.punch = 1;   // just took damage: the bar jolts and flashes
            b.lastK = k;
            b.punch = Mathf.Max(0, b.punch - dt * 4.5f);
            float jolt = b.punch * b.punch;
            b.rt.anchoredPosition = new Vector2(sp.x, sp.y) / sf + new Vector2(Mathf.Sin(b.punch * 40) * 2.2f * jolt, 0);
            b.rt.localScale = Vector3.one * (1 + 0.14f * jolt);
            // a low hero bar pulses
            float low = b.hero && k < 0.3f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9) : 0;
            var c = Color.Lerp(fill, Color.white, jolt * 0.7f + low * 0.25f);
            b.fill.color = new Color(c.r, c.g, c.b, 1);
            b.fill.rectTransform.anchorMax = new Vector2(k, 1);
            b.fill.enabled = k > 0.001f;
            b.lagK = b.lagK > k ? Mathf.MoveTowards(b.lagK, k, dt * (b.punch > 0 ? 0.25f : 1.1f)) : k;
            b.lag.rectTransform.anchorMax = new Vector2(b.lagK, 1);
            b.lag.enabled = b.lagK > k + 0.001f;
            if (b.heart != null) b.heart.rectTransform.localScale = Vector3.one * (1 + 0.25f * jolt + 0.12f * low);
            if (b.num != null) b.num.text = num;
        }
    }
}
