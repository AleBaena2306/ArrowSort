using System;
using System.Collections.Generic;

namespace ArrowSort.Core
{
    // Cuadro definido por texto: una cadena por fila (de arriba abajo), un carácter por píxel.
    // '.' = fondo (cuenta como apoyo); r b g y p o k = colores 0..6 (los del prototipo).
    public sealed class PictureDef
    {
        public const string ColorChars = "rbgypok";

        public readonly string Name;
        public readonly int Width, Height;
        public readonly int[] Colors;   // -1 = fondo

        public PictureDef(string name, params string[] rows)
        {
            if (rows == null || rows.Length == 0) throw new ArgumentException("Cuadro vacío", nameof(rows));
            Name = name;
            Height = rows.Length;
            Width = rows[0].Length;
            Colors = new int[Width * Height];
            for (int r = 0; r < Height; r++)
            {
                if (rows[r].Length != Width) throw new ArgumentException($"{name}: la fila {r} no mide {Width}");
                for (int x = 0; x < Width; x++) Colors[r * Width + x] = ColorChars.IndexOf(rows[r][x]);
            }
        }

        public PictureDef(string name, int width, int height, int[] colors)
        {
            if (colors == null || colors.Length != width * height) throw new ArgumentException("Tamaño incorrecto", nameof(colors));
            Name = name; Width = width; Height = height; Colors = (int[])colors.Clone();
        }

        public int PaintedCount { get { int n = 0; foreach (int c in Colors) if (c >= 0) n++; return n; } }
    }

    // Estado del cuadro durante una partida: qué píxeles están ya pintados. La arena cae de abajo arriba:
    // un píxel solo admite arena si el de debajo está pintado o es fondo (o es la fila inferior).
    public sealed class PictureState
    {
        public readonly PictureDef Def;
        public readonly bool[] Filled;

        public PictureState(PictureDef def)
        {
            Def = def;
            Filled = new bool[def.Colors.Length];
            for (int i = 0; i < Filled.Length; i++) Filled[i] = def.Colors[i] < 0;
        }

        public bool Complete { get { foreach (bool f in Filled) if (!f) return false; return true; } }

        public bool Supported(int i)
        {
            int r = i / Def.Width;
            return r == Def.Height - 1 || Filled[i + Def.Width];
        }

        // Puede recibir arena ahora mismo (para el parpadeo de «aquí cabe»)
        public bool IsFront(int i) => !Filled[i] && Supported(i);

        // Siguiente píxel de ese color que puede recibir arena: la fila más baja con hueco y, dentro de ella,
        // el más cercano al centro (en empate, el de la izquierda). -1 si no cabe.
        public int NextPixel(int color)
        {
            int w = Def.Width;
            double mid = (w - 1) / 2.0;
            for (int r = Def.Height - 1; r >= 0; r--)
            {
                int best = -1; double bestDist = double.MaxValue;
                for (int x = 0; x < w; x++)
                {
                    int i = r * w + x;
                    if (Filled[i] || Def.Colors[i] != color || !Supported(i)) continue;
                    double d = Math.Abs(x - mid);
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                if (best >= 0) return best;
            }
            return -1;
        }

        public bool HasFront(int color) => NextPixel(color) >= 0;

        // Colores con píxeles sin pintar, en el orden en que aparecen (como el Set del prototipo)
        public List<int> PendingColors()
        {
            var list = new List<int>();
            for (int i = 0; i < Filled.Length; i++)
            {
                int c = Def.Colors[i];
                if (!Filled[i] && c >= 0 && !list.Contains(c)) list.Add(c);
            }
            return list;
        }
    }

    // Los 8 cuadros de prueba del prototipo
    public static class TestPictures
    {
        public static readonly PictureDef[] All =
        {
            new PictureDef("Corazón", ".rr.rr.", "roorrrr", "rorrrrr", ".rrrrr.", "..rrr..", "...r..."),
            new PictureDef("Helado", "...r...", "..ppp..", ".ppppp.", ".ppppp.", ".yyyyy.", "..yoy..", "..yyy..", "...y..."),
            new PictureDef("Pez", "...bbb....", ".bbbbbb..o", "bkbbybbboo", "bbbbybbboo", ".bbbbbb..o", "...bbb...."),
            new PictureDef("Flor", ".p.p.p.", "ppyyypp", ".pyyyp.", "ppyyypp", ".p.g.p.", "...g...", ".g.g.g.", "..ggg..", "kkkkkkk"),
            new PictureDef("Casa", "....rr....", "...rrrr...", "..rrrrrr..", ".rrrrrrrr.", ".yyyyyyyy.", ".ybbyykky.", ".ybbyykky.", ".yyyyykky.", "gggggggggg"),
            new PictureDef("Árbol", "......yy.", "..grg.yy.", ".ggggg...", "ggrgggg..", ".ggggg...", "...k.....", "...k.....", "ggggggggg"),
            new PictureDef("Gato", "o.......o", "oo.....oo", "ooooooooo", "ooggoggoo", "ooooooooo", "ooooroooo", ".ooooooo.", "..ooooo.."),
            new PictureDef("Cohete", "...rr...", "..rrrr..", "..pppp..", "..pbbp..", "..pbbp..", "..pppp..", ".rppppr.", "rr.pp.rr", "...oo...", "..oyyo..", "...yy..."),
        };
    }
}
