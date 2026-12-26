using System;
using SharedUI;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// THE CAPTURE BAR (design A21, A38): a HUD readout, not a window. While the server's last status for the outpost the player stands in is fresh,
    /// it shows who is taking the ground and how far they are, or that the ground is contested, or - inside the capture circle only - why the standard
    /// cannot be touched right now. Drawn in the gilt theme the territory panel uses.
    /// </summary>
    /// <remarks>
    /// WHAT IT READS. Only Core/CaptureView.cs, what the server last told this game (Rules/CaptureClient.cs), and the territory list for the outpost's
    /// name and capture point. It works out nothing about who is winning: the numbers are the server's.
    ///
    /// WHERE IT SITS. Centred at the top by default, under the boss bars. The two LOCAL settings "CaptureBar X" and "CaptureBar Y" (section 2 - Client,
    /// -1 = the default) move it: it is never under the player's cursor in play (the cursor is locked, and the bar hides under every menu), so there is
    /// no dragging; the spot is read live each frame, so a change in Configuration Manager takes effect at once, and written by nobody, so there is no
    /// file write to throttle (menus schema v2 rule 3 is about writing). Rule 4 applies: the whole bar is kept on the screen, whatever was set.
    ///
    /// COSMETIC. Everything here is what a player SEES, so it has its own try/catch (Presence.CosmeticFailed): a bar that fails to draw never costs the
    /// player a rule. Tick is also where the client's real per-frame work runs (CaptureClient.Tick), FIRST and outside that try.
    /// </remarks>
    internal static class CaptureHud
    {
        private static CaptureClientMath.BarModel _model;
        private static string _outpostName = "";
        private static bool _hidden = true;

        // The words, rebuilt when the model changes (and once a second, so a language switch shows): not on every frame.
        private static CaptureClientMath.BarModel _builtFor;
        private static string _builtOutpost = "";
        private static float _builtAt = -100f;
        private static string _sentence = "";

        private static GUIStyle _baseValue, _centred, _wrapped;

        /// <summary>From Plugin.Update, every frame. Also runs the client's own per-frame capture work.</summary>
        internal static void Tick()
        {
            CaptureClient.Tick(Time.deltaTime);

            try
            {
                Refresh();
            }
            catch (Exception ex)
            {
                _model = default(CaptureClientMath.BarModel);
                Presence.CosmeticFailed(ex);
            }
        }

        /// <summary>What the bar shows now. Worked out in Update, so OnGUI (which runs twice a frame) only draws.</summary>
        private static void Refresh()
        {
            _model = default(CaptureClientMath.BarModel);
            _hidden = true;

            Player player = Player.m_localPlayer;
            CaptureStatus status = CaptureView.Status;
            if (player == null || status == null || ZNet.instance == null || player.IsDead() || player.InCutscene()) return;

            Territory post = TerritoryIndex.Find(status.TerritoryId);
            if (post == null || !post.IsCapturable) return;

            // The territory the player counts as in is the one Presence holds for them (3 m past its edge, so a step either way on a border changes nothing).
            Territory here = Presence.Current;
            bool inTerritory = here != null && here.Id == post.Id;

            post.GetStandardPoint(out float cx, out float cz);
            Vector3 at = player.transform.position;
            bool inCircle = CaptureMath.InCircle(at.x, at.z, cx, cz, TSConfig.CaptureRadius.Value);

            _model = CaptureClientMath.Bar(status, Time.time - CaptureView.StatusAt, inTerritory, inCircle);
            _outpostName = post.NameFor(TSLocalization.L);
            _hidden = VanillaOrOurWindowOpen();
        }

        /// <summary>Under the large map, the inventory, the pause menu, a shop, a text box, the territory panel, or with the HUD hidden (Ctrl+F3): nothing is drawn.</summary>
        private static bool VanillaOrOurWindowOpen()
        {
            return Hud.IsUserHidden() || Minimap.IsOpen() || InventoryGui.IsVisible() || Menu.IsVisible() || StoreGui.IsVisible()
                   || TextInput.IsVisible() || TerritoryPanel.IsOpen;
        }

        /// <summary>From Plugin.OnGUI.</summary>
        internal static void OnGUI()
        {
            if (_model.Kind == CaptureClientMath.BarKind.None || _hidden) return;
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint) return;     // a readout nobody clicks: drawn once a frame, never laid out

            try
            {
                Draw();
            }
            catch (Exception ex)
            {
                Presence.CosmeticFailed(ex);
            }
        }

        private static void Draw()
        {
            // The same call and arguments as the territory panel's (UI/TerritoryPanel.cs): two callers in one frame must agree on the theme.
            GiltFrameTheme.EnsureBuilt(GiltFrameTheme.Gold, TSConfig.PanelScale.Value);
            EnsureStyles();
            BuildWords();

            bool bar = _model.Kind == CaptureClientMath.BarKind.Rising || _model.Kind == CaptureClientMath.BarKind.Falling || _model.Kind == CaptureClientMath.BarKind.Contested;
            float pad = GiltFrameTheme.S(10f);
            float width = Mathf.Min(GiltFrameTheme.S(380f), Screen.width - 20f);
            float inner = width - 2f * pad;

            float nameH = GiltFrameTheme.S(20f), lineH = GiltFrameTheme.S(22f), barH = GiltFrameTheme.S(18f), gap = GiltFrameTheme.S(4f);
            // A long side or outpost name (up to 48 characters) in a long language wraps rather than runs off the bar.
            float sentenceH = Mathf.Max(lineH, _wrapped.CalcHeight(new GUIContent(_sentence), inner));
            float height = bar
                ? pad + nameH + sentenceH + gap + barH + pad
                : pad + sentenceH + pad;

            CaptureClientMath.Place(Screen.width, Screen.height, width, height, TSConfig.CaptureBarX.Value, TSConfig.CaptureBarY.Value,
                Mathf.Max(70f, Screen.height * 0.09f), out float x, out float y);
            var frame = new Rect(x, y, width, height);

            GiltFrameTheme.DrawFill(frame, new Color(0.04f, 0.03f, 0.02f, 0.78f));
            GiltFrameTheme.DrawOutline(frame, GiltFrameTheme.Metal(0.75f), 1f);

            float top = y + pad;
            if (!bar)
            {
                GiltFrameTheme.DrawShadowed(new Rect(x + pad, top, inner, sentenceH), _sentence, _wrapped);
                return;
            }

            GiltFrameTheme.DrawShadowed(new Rect(x + pad, top, inner, nameH), _outpostName, GiltFrameTheme.Header);
            top += nameH;
            GiltFrameTheme.DrawShadowed(new Rect(x + pad, top, inner, sentenceH), _sentence, _wrapped);
            top += sentenceH + gap;

            var well = new Rect(x + pad, top, inner, barH);
            GiltFrameTheme.DrawInset(well);
            var fill = new Rect(well.x + 2f, well.y + 2f, Mathf.Max(0f, (well.width - 4f) * _model.Fraction), well.height - 4f);
            GiltFrameTheme.DrawFill(fill, FillColour(_model.Kind));
            GiltFrameTheme.DrawShadowed(well, _model.Percent + "%", _centred);
        }

        private static Color FillColour(CaptureClientMath.BarKind kind)
        {
            switch (kind)
            {
                case CaptureClientMath.BarKind.Falling: return new Color(0.74f, 0.35f, 0.27f, 0.95f);       // draining: the progress owner has left
                case CaptureClientMath.BarKind.Contested: return new Color(0.55f, 0.55f, 0.60f, 0.95f);     // frozen: two sides in the circle
                default: return GiltFrameTheme.Metal(0.95f);                                                 // rising
            }
        }

        private static void BuildWords()
        {
            if (_model.Same(_builtFor) && _builtOutpost == _outpostName && Time.unscaledTime - _builtAt < 1f) return;
            _builtFor = _model;
            _builtOutpost = _outpostName;
            _builtAt = Time.unscaledTime;

            string side = _model.Side.Length > 0 ? _model.Side : TSLocalization.L("ts_capture_someone");
            switch (_model.Kind)
            {
                case CaptureClientMath.BarKind.Rising: _sentence = TSLocalization.L("ts_capture_hud_rising", side); break;
                case CaptureClientMath.BarKind.Falling: _sentence = TSLocalization.L("ts_capture_hud_falling", side); break;
                case CaptureClientMath.BarKind.Contested: _sentence = TSLocalization.L("ts_capture_hud_contested"); break;
                case CaptureClientMath.BarKind.ShieldAway: _sentence = TSLocalization.L("ts_capture_hud_shield_away", _outpostName); break;
                case CaptureClientMath.BarKind.ShieldLocked:
                    _sentence = TSLocalization.L("ts_capture_hud_shield_locked", _outpostName, CaptureClientMath.Clock(_model.LockSeconds));
                    break;
                case CaptureClientMath.BarKind.ShieldClosed: _sentence = TSLocalization.L("ts_capture_hud_shield_closed", _outpostName); break;
                default: _sentence = ""; break;
            }
        }

        // Derived from the theme's own styles, and rebuilt when the theme rebuilds its (a new Value style object): the same text size and font as the panel.
        private static void EnsureStyles()
        {
            if (_baseValue != null && ReferenceEquals(_baseValue, GiltFrameTheme.Value) && _centred != null && _wrapped != null) return;
            _baseValue = GiltFrameTheme.Value;
            _centred = new GUIStyle(GiltFrameTheme.Value) { alignment = TextAnchor.MiddleCenter };
            _wrapped = new GUIStyle(GiltFrameTheme.Value) { wordWrap = true, alignment = TextAnchor.UpperLeft };
        }
    }
}
