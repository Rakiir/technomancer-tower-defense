using System;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Pixel layout shared by the cameras and the UI: safe area, UI scale, HUD bar heights,
    /// and the screen rectangle reserved for the battlefield.
    /// </summary>
    public static class UILayout
    {
        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;

        public static Rect Safe { get; private set; }
        /// <summary>UI pixels per reference pixel.</summary>
        public static float Scale { get; private set; } = 1f;
        public static int ScreenWidth { get; private set; }
        public static int ScreenHeight { get; private set; }

        public static float TopBarHeight => 120f * Scale;
        public static float BottomBarHeight => 330f * Scale;

        /// <summary>Screen area available to the battlefield (between the HUD bars).</summary>
        public static Rect FieldArea => new Rect(Safe.xMin, Safe.yMin + BottomBarHeight, Safe.width, Mathf.Max(10f, Safe.height - TopBarHeight - BottomBarHeight));

        public static bool Refresh()
        {
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, Screen.width, Screen.height);
            bool changed = safe != Safe || Screen.width != ScreenWidth || Screen.height != ScreenHeight;
            Safe = safe;
            ScreenWidth = Screen.width;
            ScreenHeight = Screen.height;
            Scale = Mathf.Max(0.3f, Mathf.Min(safe.width / ReferenceWidth, safe.height / ReferenceHeight * 1.05f));
            return changed;
        }

        public static float S(float referencePixels) => referencePixels * Scale;
    }

    /// <summary>
    /// Owns the world camera (orthographic, fits the battlefield between the HUD bars on any
    /// aspect ratio) and the UI camera (1 world unit = 1 screen pixel).
    /// </summary>
    public sealed class CameraController : MonoBehaviour
    {
        public Camera WorldCamera { get; private set; }
        public Camera UICamera { get; private set; }
        public Rect2 Field { get; private set; } = new Rect2(0f, 0f, 10f, 15f);
        public float PixelsPerUnit { get; private set; } = 100f;

        public event Action LayoutChanged;

        private const float FieldPadding = 0.2f;
        private bool _menuFraming = true;

        public void Init()
        {
            WorldCamera = CreateCamera("World Camera", 0, ~(1 << Layers.UI), CameraClearFlags.SolidColor);
            WorldCamera.backgroundColor = Palette.NearBlackNavy.ToColor();
            WorldCamera.tag = "MainCamera";
            UICamera = CreateCamera("UI Camera", 10, 1 << Layers.UI, CameraClearFlags.Depth);
            UILayout.Refresh();
            Apply();
        }

        private Camera CreateCamera(string name, int depth, int mask, CameraClearFlags clear)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.depth = depth;
            cam.cullingMask = mask;
            cam.clearFlags = clear;
            cam.nearClipPlane = -100f;
            cam.farClipPlane = 100f;
            cam.useOcclusionCulling = false;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            return cam;
        }

        public void SetField(Rect2 field, bool menuFraming)
        {
            Field = field;
            _menuFraming = menuFraming;
            Apply();
        }

        private void LateUpdate()
        {
            if (UILayout.Refresh()) Apply();
        }

        public void Apply()
        {
            if (WorldCamera == null) return;
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            Rect area = _menuFraming ? UILayout.Safe : UILayout.FieldArea;
            float fw = Field.Width + FieldPadding * 2f, fh = Field.Height + FieldPadding * 2f;
            PixelsPerUnit = Mathf.Max(1f, Mathf.Min(area.width / fw, area.height / fh));
            WorldCamera.orthographicSize = sh / (2f * PixelsPerUnit);
            Vec2 c = Field.Center;
            float camX = c.x - (area.center.x - sw * 0.5f) / PixelsPerUnit;
            float camY = c.y - (area.center.y - sh * 0.5f) / PixelsPerUnit;
            WorldCamera.transform.position = new Vector3(camX, camY, -10f);

            UICamera.orthographicSize = sh * 0.5f;
            UICamera.transform.position = new Vector3(sw * 0.5f, sh * 0.5f, -10f);
            LayoutChanged?.Invoke();
        }

        public Vec2 ScreenToWorld(Vector2 screen)
        {
            Vector3 w = WorldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            return new Vec2(w.x, w.y);
        }

        public Vector2 WorldToScreen(Vec2 world)
        {
            Vector3 s = WorldCamera.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
            return new Vector2(s.x, s.y);
        }

        /// <summary>Visible world rectangle of the world camera.</summary>
        public Rect VisibleWorldRect
        {
            get
            {
                float h = WorldCamera.orthographicSize * 2f;
                float w = h * WorldCamera.aspect;
                Vector3 p = WorldCamera.transform.position;
                return new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h);
            }
        }
    }
}
