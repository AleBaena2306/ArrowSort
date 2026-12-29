using UnityEngine;

namespace ArrowSort
{
    // Colores, sprites generados por código y fuentes. Los sprites se crean una vez al arrancar (sin assets).
    public static class Look
    {
        // Arena: los 7 colores del prototipo (r b g y p o k)
        public static readonly Color32[] Sand =
        {
            new Color32(0xFF, 0x4D, 0x6D, 255), new Color32(0x3A, 0x86, 0xFF, 255), new Color32(0x2E, 0xC2, 0x7E, 255),
            new Color32(0xFF, 0xB7, 0x03, 255), new Color32(0x9B, 0x5D, 0xE5, 255), new Color32(0xFF, 0x7A, 0x00, 255),
            new Color32(0xA0, 0x66, 0x3C, 255),
        };

        public static readonly Color Background = new Color32(0xFF, 0xD2, 0x3F, 255);   // amarillo sol
        public static readonly Color Ink = new Color32(0x22, 0x18, 0x3A, 255);          // tinta ciruela
        public static readonly Color Plate = new Color32(0xFF, 0xFA, 0xF0, 255);        // bandeja y lienzo
        public static readonly Color Dot = new Color32(0xEA, 0xDF, 0xC8, 255);
        public static readonly Color Cream = new Color32(0xFF, 0xF1, 0xD0, 255);
        public static readonly Color Danger = new Color32(0xFF, 0x4D, 0x6D, 255);
        public static readonly Color Shadow = new Color(0, 0, 0, 0.18f);

        // Igual que shade() del prototipo: k > 0 aclara hacia blanco, k < 0 oscurece
        public static Color Shade(Color c, float k)
        {
            float f(float v) => Mathf.Clamp01(k > 0 ? v + (1 - v) * k : v * (1 + k));
            return new Color(f(c.r), f(c.g), f(c.b), c.a);
        }

        private static Sprite rounded, circle, triangle, ring, white;
        private static Font bold, black;

        public static Font Bold => bold ? bold : (bold = Resources.Load<Font>("Fonts/Nunito-ExtraBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Font Black => black ? black : (black = Resources.Load<Font>("Fonts/Nunito-Black") ?? Bold);

        public const int RoundedBorder = 32;   // radio de las esquinas del sprite redondeado, en texels

        // Rectángulo redondeado blanco de 9 cortes (esquinas de 32 texels): sirve para paneles, botones y píldoras
        public static Sprite Rounded => rounded ? rounded : (rounded = Make(66, 66, (x, y) => RoundedAlpha(x, y, 66, 66, RoundedBorder),
            new Vector4(RoundedBorder, RoundedBorder, RoundedBorder, RoundedBorder)));

        public static Sprite Circle => circle ? circle : (circle = Make(128, 128, (x, y) =>
            Mathf.Clamp01(64f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64))), Vector4.zero));

        public static Sprite Ring => ring ? ring : (ring = Make(128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
            return Mathf.Clamp01(64f - d) * Mathf.Clamp01(d - 52f);
        }, Vector4.zero));

        // Triángulo que apunta a la derecha (punta en x = 128)
        public static Sprite Triangle => triangle ? triangle : (triangle = Make(128, 128, (x, y) =>
        {
            float px = x + 0.5f, py = y + 0.5f - 64f;
            float half = 64f * (1f - px / 128f);
            return Mathf.Clamp01(half - Mathf.Abs(py) + 0.5f) * Mathf.Clamp01(px);
        }, Vector4.zero));

        // ---------------- Assets de Kenney (CC0, Assets/ArrowSort/Resources/Kenney) ----------------
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> kenney = new System.Collections.Generic.Dictionary<string, Sprite>();

        // Sprite de Kenney; border en texels para los botones de 9 cortes. null si falta (se usa el dibujado por código)
        public static Sprite Kenney(string path, Vector4 border = default)
        {
            if (kenney.TryGetValue(path, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Kenney/" + path);
            s = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            kenney[path] = s;
            return s;
        }

        public static readonly Vector4 ButtonBorder = new Vector4(22, 26, 22, 22);   // izquierda, abajo (relieve), derecha, arriba
        public static Sprite ButtonBlue => Kenney("UI/button_blue", ButtonBorder);
        public static Sprite ButtonGreen => Kenney("UI/button_green", ButtonBorder);
        public static Sprite ButtonGrey => Kenney("UI/button_grey", ButtonBorder);
        public static readonly Color Gold = new Color32(0xFF, 0xC2, 0x1A, 255);

        public static Sprite White => white ? white : (white = Make(4, 4, (x, y) => 1f, Vector4.zero));

        private static float RoundedAlpha(int x, int y, int w, int h, int r)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float cx = Mathf.Clamp(px, r, w - r), cy = Mathf.Clamp(py, r, h - r);
            return Mathf.Clamp01(r - Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy)) + 0.5f);
        }

        private static Sprite Make(int w, int h, System.Func<int, int, float> alpha, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha(x, y) * 255));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
