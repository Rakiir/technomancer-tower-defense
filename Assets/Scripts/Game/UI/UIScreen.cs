using System;
using System.Collections.Generic;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Base class for a UI screen: a root object, interactive elements and input blockers.</summary>
    public abstract class UIScreen
    {
        protected UIManager M { get; private set; }
        protected GameManager G => M.Game;
        public GameObject Root { get; private set; }
        public bool IsVisible => Root != null && Root.activeSelf;
        public readonly List<IInteractive> Interactives = new List<IInteractive>();
        /// <summary>Screen-space rectangles that swallow pointer input (bars, panels).</summary>
        public readonly List<Rect> Blockers = new List<Rect>();
        /// <summary>When true, the screen blocks all input to anything beneath it.</summary>
        public bool Modal { get; protected set; }
        protected Transform R => Root.transform;

        public void Create(UIManager manager, string name)
        {
            M = manager;
            Root = new GameObject(name) { layer = Layers.UI };
            Root.transform.SetParent(manager.transform, false);
            Build();
            if (SortBase != 0)
                foreach (var r in Root.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += SortBase;
            Root.SetActive(false);
        }

        /// <summary>Sorting offset for the whole screen so overlays draw above screens beneath them.</summary>
        protected virtual int SortBase => 0;

        protected abstract void Build();
        public abstract void Layout();
        public virtual void Tick(float dt) { }
        public virtual void OnShow() { }
        /// <summary>Android back / Escape. Return true if handled.</summary>
        public virtual bool OnBack() => false;

        public void Show()
        {
            if (Root.activeSelf) return;
            Root.SetActive(true);
            Layout();
            OnShow();
        }

        public void Hide()
        {
            if (!Root.activeSelf) return;
            Root.SetActive(false);
            OnHide();
        }

        public virtual void OnHide() { }

        // ------------------------------------------------------------ Helpers

        protected static float S(float v) => UILayout.S(v);
        protected static Rect Safe => UILayout.Safe;

        protected UIButton Button(string text, Color accent, Action onClick, float capRef = 30f, Transform parent = null)
        {
            var b = new UIButton(parent ?? R, text, accent, capRef, null);
            b.OnClick = () => { M.Click(); onClick?.Invoke(); };
            Interactives.Add(b);
            return b;
        }

        protected UILabel Label(string text, float capRef, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool title = false, Transform parent = null)
            => new UILabel(parent ?? R, text, S(capRef), color, anchor, title);

        protected UIPanel Panel(Color fill, Color outline, Transform parent = null, int sort = 0)
            => new UIPanel(parent ?? R, fill, outline, 18f, 2.5f, sort);

        /// <summary>Re-applies label sizes after a resolution change (labels are sized in pixels).</summary>
        protected static void Cap(UILabel l, float capRef) => l.SetCap(S(capRef));

        protected static string Thousands(long v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        protected static string Duration(double seconds)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return ts.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds)
                                      : string.Format("{0}:{1:00}", ts.Minutes, ts.Seconds);
        }

        protected static Color C(Rgba c) => c.ToColor();
    }
}
