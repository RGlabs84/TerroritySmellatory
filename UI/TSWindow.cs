using System;
using BepInEx.Configuration;
using SharedUI;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// Menus schema v2 (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md): the one window the territory panel is drawn in. Njord 2.1.2's NjordWindow
    /// (HUD/NjordWindow.cs, proven in the game), renamed, with this mod's words, a width and a height that follow the panel's text scale, and a status
    /// line the owner draws itself.
    ///
    ///   - rule 1: a real GUI.Window with no chrome of its own; the gilt frame and the title are painted inside the callback, in window-local coordinates;
    ///   - rule 2: dragged by ANY empty part of it: GUI.DragWindow over the whole window runs LAST, so every control has already taken its own click;
    ///   - rule 3: it remembers where it was put: two local config entries, written ONCE when the mouse button is let go (a ConfigEntry setter rewrites
    ///     the whole .cfg, so a write per dragged frame is a file write per frame); -1 means "centred";
    ///   - rule 4: kept on the screen: clamped at every draw, so a spot saved on a bigger screen is pulled back on;
    ///   - rule 5: never taller than the screen: a fixed header (the tabs), ONE scroll view for the body, a status line and the Close row;
    ///   - rule 6: a Close button and a footer that says what closes it and how to move it;
    ///   - rule 7: tooltips float at the cursor, drawn last before the drag;
    ///   - rule 10b and 11: the callback runs AFTER the OnGUI that called GUI.Window returns, so a flag it sets is read in the NEXT pass (Draw's return
    ///     value), and what changes the control list is queued by the owner and run after Draw, on any event.
    /// The input gate (rule 8), the vanilla-menu close (rule 9) and the close on death or a cutscene (rule 12) are the owner's: UI/TerritoryPanel.cs.
    /// </summary>
    internal sealed class TSWindow
    {
        private readonly int _id;
        private readonly Func<float> _width;
        private readonly Func<float> _designHeight;
        private readonly Func<ConfigEntry<float>> _x;
        private readonly Func<ConfigEntry<float>> _y;

        private Rect _rect;
        private bool _positionDirty;
        private Action _header, _body, _status;
        private string _title, _footer;
        private bool _closeClicked;
        private bool _placePending = true;

        /// <summary>Where the body's scroll view is. The owner puts it back to the top when the tab changes.</summary>
        internal Vector2 BodyScroll;

        /// <summary>The floating tooltip's box: the theme's Note, word-wrapped and left-aligned on a dark ground.</summary>
        private static GUIStyle _tooltipStyle;

        internal TSWindow(string name, Func<float> width, Func<float> designHeight, Func<ConfigEntry<float>> x, Func<ConfigEntry<float>> y)
        {
            _id = ("TerroritySmellatory_" + name).GetHashCode();
            _width = width;
            _designHeight = designHeight;
            _x = x;
            _y = y;
            _rect = new Rect(0f, 0f, width(), designHeight());
        }

        /// <summary>Where the window is now, in screen coordinates (the cursor test of whoever needs one).</summary>
        internal Rect Rect => _rect;

        /// <summary>
        /// Opens it: the next draw puts it where it was left, or centred, and onto the screen. The placing waits for that draw because the size
        /// follows the panel's text scale, which is built in OnGUI: a window sized and centred in Update would be centred for the wrong size.
        /// </summary>
        internal void Open()
        {
            BodyScroll = Vector2.zero;
            _positionDirty = false;
            _closeClicked = false;
            _placePending = true;
        }

        private void Place()
        {
            _placePending = false;
            float x = _x()?.Value ?? -1f;
            float y = _y()?.Value ?? -1f;
            SetSize();
            _rect.x = x >= 0f ? x : (Screen.width - _rect.width) * 0.5f;
            _rect.y = y >= 0f ? y : (Screen.height - _rect.height) * 0.5f;
            FitToScreen();
        }

        /// <summary>From the owner's Close: keeps a spot that was dragged but never released over the window.</summary>
        internal void Closing()
        {
            SavePositionIfMoved();
            _closeClicked = false;
        }

        /// <summary>
        /// True when a vanilla window that takes the cursor is up: the owner closes at once (rule 9). It reads the LIVE state: Menu.IsVisible() and
        /// Minimap.IsOpen() stay true for about two frames after they close and Menu.IsVisible() is still false on the frame Show() runs, so a window
        /// that tested those on the frame it was opened over the map, or right after the map closed, would shut at once or never.
        /// </summary>
        internal static bool VanillaMenuOpen()
        {
            try
            {
                if (InventoryGui.IsVisible() || Menu.IsActive()) return true;
                Minimap map = Minimap.instance;
                return map != null && map.m_mode == Minimap.MapMode.Large;
            }
            catch { return false; }
        }

        /// <summary>
        /// Draws the window. <paramref name="header"/> (the tabs) stays put at the top; <paramref name="body"/> lays out the contents (GUILayout,
        /// window-local) in the one scroll view; <paramref name="status"/> sits under it, above the Close button. Returns true when Close was clicked:
        /// the owner closes AFTER this returns, never inside the layout.
        /// </summary>
        internal bool Draw(string title, Action header, Action body, Action status, string footer)
        {
            _title = title;
            _header = header;
            _body = body;
            _status = status;
            _footer = footer;

            if (_placePending) Place();

            // Unity runs a window's callback AFTER the OnGUI that called GUI.Window has returned, not inside GUI.Window. So a Close click set in the
            // callback of pass N is read here, in pass N+1, and consumed. (Resetting the flag before GUI.Window and reading it after loses every click:
            // found by Njord 2.1.2's first cut, MENUS-SCHEMA-V2 rule 10b.)
            bool closeClicked = _closeClicked;
            _closeClicked = false;

            FitToScreen();
            Rect before = _rect;
            _rect = GUI.Window(_id, _rect, DrawWindow, GUIContent.none, GUIStyle.none);
            if (_rect.x != before.x || _rect.y != before.y)
            {
                FitToScreen();
                _positionDirty = true;
            }
            if (_positionDirty && !Input.GetMouseButton(0))
                SavePositionIfMoved();

            return closeClicked;
        }

        private void DrawWindow(int id)
        {
            Rect win = new Rect(0f, 0f, _rect.width, _rect.height);
            GiltFrameTheme.DrawWindow(win, _title);

            Rect body = GiltFrameTheme.Body(win);
            GUILayout.BeginArea(body);
            GUILayout.BeginVertical();

            // A fixed header (the tabs), the body in ONE scroll view that takes the room that is left, then a fixed status line. At the design
            // height everything fits and no bar shows; on a short screen only the body scrolls. A failure in the owner's drawing is logged (not more
            // than once in 30 s) and the window carries on, so one bad row cannot take the Close button with it.
            Guarded(_header);
            BodyScroll = GUILayout.BeginScrollView(BodyScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            Guarded(_body);
            GUILayout.EndScrollView();

            GUILayout.Space(GiltFrameTheme.S(4f));
            Guarded(_status);

            GUILayout.Space(GiltFrameTheme.S(4f));
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            string close = TSLocalization.L("ts_panel_close");
            // Measured, not a number that fits English: the longest language's word decides how wide the button is (rule 13).
            float closeW = Mathf.Max(GiltFrameTheme.S(140f), Mathf.Ceil(GiltFrameTheme.Button.CalcSize(new GUIContent(close)).x));
            if (GUILayout.Button(new GUIContent(close, TSLocalization.L("ts_panel_close_tip")), GiltFrameTheme.Button, GUILayout.Width(closeW)))
                _closeClicked = true;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndArea();

            // The frame's own footer strip, where every VikingOS window puts its dismissal hint.
            GUI.Label(GiltFrameTheme.FooterLine(win), _footer ?? "", GiltFrameTheme.Footer);

            DrawFloatingTooltip(win);

            // LAST, over the whole window: only a press on empty panel (title, frame, labels, gaps) starts a drag.
            GUI.DragWindow(new Rect(0f, 0f, win.width, win.height));
        }

        private static float _lastError = -1000f;

        private static void Guarded(Action draw)
        {
            if (draw == null) return;
            try { draw(); }
            catch (Exception ex)
            {
                if (Time.realtimeSinceStartup - _lastError < 30f) return;
                _lastError = Time.realtimeSinceStartup;
                Plugin.Log.LogError($"Territory panel drawing failed (repeats suppressed for 30 s): {ex}");
            }
        }

        private void SetSize()
        {
            _rect.width = Mathf.Min(_width(), Mathf.Max(200f, Screen.width));
            _rect.height = Mathf.Min(_designHeight(), Mathf.Max(200f, Screen.height));
        }

        private void FitToScreen()
        {
            SetSize();
            _rect.x = Mathf.Clamp(_rect.x, 0f, Mathf.Max(0f, Screen.width - _rect.width));
            _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - _rect.height));
        }

        private void SavePositionIfMoved()
        {
            if (!_positionDirty) return;
            _positionDirty = false;

            ConfigEntry<float> x = _x(), y = _y();
            if (x == null || y == null) return;

            float nx = Mathf.Round(_rect.x), ny = Mathf.Round(_rect.y);
            if (x.Value != nx) x.Value = nx;
            if (y.Value != ny) y.Value = ny;
        }

        // GUI.tooltip is only filled in the repaint pass AFTER the hovered control drew, so this runs last in the window. Window-local coordinates,
        // clamped inside the window, flipped above the cursor when there is no room below, word-wrapped.
        private static void DrawFloatingTooltip(Rect win)
        {
            if (string.IsNullOrEmpty(GUI.tooltip)) return;

            if (_tooltipStyle == null || _tooltipStyle.normal.background == null || _tooltipStyle.font != GiltFrameTheme.Note.font)
            {
                var bg = new Texture2D(1, 1);
                bg.SetPixel(0, 0, new Color(0.10f, 0.08f, 0.05f, 0.97f));
                bg.Apply();
                _tooltipStyle = new GUIStyle(GiltFrameTheme.Note)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(9, 9, 7, 7),
                    normal = { background = bg, textColor = new Color(0.92f, 0.87f, 0.74f, 1f) },
                };
            }

            var content = new GUIContent(GUI.tooltip);
            float width = Mathf.Min(GiltFrameTheme.S(300f), win.width - 24f);
            float height = _tooltipStyle.CalcHeight(content, width);
            Vector2 mouse = Event.current.mousePosition;

            var box = new Rect(mouse.x + 16f, mouse.y + 24f, width, height);
            if (box.xMax > win.width - 8f) box.x = Mathf.Max(8f, win.width - 8f - width);
            if (box.yMax > win.height - 8f) box.y = Mathf.Max(8f, mouse.y - height - 10f);

            GUI.Label(box, content, _tooltipStyle);
        }
    }
}
