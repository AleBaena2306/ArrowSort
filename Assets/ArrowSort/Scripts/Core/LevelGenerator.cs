using System;
using System.Collections.Generic;

namespace ArrowSort.Core
{
    // Generador con solución garantizada (port exacto del prototipo HTML):
    //   1. Se simula el relleno del cuadro de abajo arriba y se trocea en cargas (color + cantidad).
    //   2. Se colocan las flechas de una en una: cada flecha nueva tiene el camino libre hasta el borde respecto a
    //      las ya colocadas. Por tanto, sacarlas en orden inverso de colocación siempre funciona.
    //   3. La primera carga va a la última flecha colocada (la primera que sale), y así sucesivamente: con ese orden
    //      la arena siempre tiene dónde caer y nunca hace falta la reserva.
    // Los parámetros por nivel (dificultad, tamaño de carga) viven en LevelParams.
    public static class LevelGenerator
    {
        public const int MaxAttempts = 120;

        public sealed class LevelParams
        {
            public PictureDef Picture;
            public bool Hard;
            public bool SuperHard;
            public double AverageLoad;
            public int MysteryCount;   // flechas «?»
            public int IceCount;       // flechas con hielo
            public int LockCount;      // flechas con candado
            public int MaxArrowLength;
            public int ReserveSlots;
        }

        // Curva del prototipo: un difícil cada 5 niveles desde el 5; cargas medias de 5,2 que bajan hasta 2,6
        public static LevelParams ParamsFor(int level, IReadOnlyList<PictureDef> pictures = null)
        {
            pictures = pictures ?? TestPictures.All;
            bool superHard = level >= 25 && level % 25 == 0;
            bool hard = superHard || (level >= 5 && level % 5 == 0);
            return new LevelParams
            {
                Picture = pictures[(level - 1) % pictures.Count],
                Hard = hard,
                SuperHard = superHard,
                AverageLoad = Math.Max(2.6, 5.2 - (level - 1) * 0.18) - (superHard ? 1.0 : hard ? 0.6 : 0),
                MaxArrowLength = level <= 2 ? 2 : 3,
                ReserveSlots = superHard ? 3 : hard ? 4 : 5,
                // Calendario de mecánicas (GDD, sección 4): «?» desde el 12, hielo desde el 18, candado desde el 32
                MysteryCount = level < 12 ? 0 : level < 18 ? 2 : 3 + (hard ? 1 : 0),
                IceCount = level < 18 ? 0 : level < 32 ? 1 : 1 + (hard ? 1 : 0),
                LockCount = level < 32 ? 0 : 1 + (superHard ? 1 : 0),
            };
        }

        public static int BoardSizeFor(int arrowCount) =>
            arrowCount <= 7 ? 5 : arrowCount <= 11 ? 6 : arrowCount <= 16 ? 7 : arrowCount <= 22 ? 8 : 9;

        public static LevelData Generate(int level, IReadOnlyList<PictureDef> pictures = null) =>
            Generate(level, ParamsFor(level, pictures));

        public static LevelData Generate(int level, LevelParams p)
        {
            for (int att = 0; att < MaxAttempts; att++)
            {
                var rng = new Rng(level * 7919 + att * 104729 + 13);
                double avg = p.AverageLoad + (att / 30) * 0.8;
                var loads = Loads(p.Picture, avg, rng);
                int n = loads.Count;
                int size = BoardSizeFor(n);
                var arrows = Geometry(size, n, p.MaxArrowLength, rng);
                if (arrows == null) continue;
                for (int j = 0; j < n; j++)
                {
                    var a = arrows[n - 1 - j];   // orden de salida = inverso de colocación
                    a.Color = loads[j].color;
                    a.Amount = loads[j].amount;
                }
                AddMechanics(arrows, p, new Rng(level * 3301 + 977));
                return new LevelData
                {
                    Number = level, BoardSize = size, Hard = p.Hard, SuperHard = p.SuperHard, ReserveSlots = p.ReserveSlots,
                    Picture = p.Picture, Arrows = arrows, Attempt = att,
                };
            }
            return level != 1 ? Generate(1, ParamsFor(1)) : null;
        }

        // Hielo y candado se colocan sin romper la solución garantizada: en el orden de salida (inverso de colocación),
        // una flecha con hielo N solo se elige si antes de ella salen al menos N flechas, y una con candado N si antes
        // salen al menos N de su color. Las «?» no cambian la lógica, solo lo que se ve.
        private static void AddMechanics(List<ArrowDef> arrows, LevelParams p, Rng rng)
        {
            int n = arrows.Count;
            var exitOrder = new List<ArrowDef>();
            for (int i = n - 1; i >= 0; i--) exitOrder.Add(arrows[i]);
            var used = new HashSet<ArrowDef>();

            for (int k = 0; k < p.IceCount; k++)
            {
                var candidates = new List<int>();
                for (int j = 2; j < n; j++) if (!used.Contains(exitOrder[j])) candidates.Add(j);
                if (candidates.Count == 0) break;
                int pick = candidates[rng.Range(candidates.Count)];
                var a = exitOrder[pick];
                a.Ice = Math.Max(2, Math.Min(5, pick - rng.Range(2)));   // 2–5, nunca más que las que salen antes
                if (a.Ice > pick) a.Ice = pick;
                used.Add(a);
            }

            for (int k = 0; k < p.LockCount; k++)
            {
                var candidates = new List<(int index, int before)>();
                for (int j = 1; j < n; j++)
                {
                    if (used.Contains(exitOrder[j])) continue;
                    int sameBefore = 0;
                    for (int q = 0; q < j; q++) if (exitOrder[q].Color == exitOrder[j].Color) sameBefore++;
                    if (sameBefore >= 1) candidates.Add((j, sameBefore));
                }
                if (candidates.Count == 0) break;
                var c = candidates[rng.Range(candidates.Count)];
                var a = exitOrder[c.index];
                a.Lock = Math.Min(3, c.before);
                used.Add(a);
            }

            for (int k = 0; k < p.MysteryCount; k++)
            {
                var candidates = new List<ArrowDef>();
                foreach (var a in arrows) if (!a.Mystery && a.Ice == 0 && a.Lock == 0) candidates.Add(a);
                if (candidates.Count == 0) break;
                candidates[rng.Range(candidates.Count)].Mystery = true;
            }
        }

        private static List<(int color, int amount)> Loads(PictureDef def, double avg, Rng rng)
        {
            var pic = new PictureState(def);
            var output = new List<(int, int)>();
            int amin = Math.Max(1, (int)Math.Floor(avg * 0.6));
            int amax = (int)Math.Ceiling(avg * 1.45);
            while (!pic.Complete)
            {
                var candidates = pic.PendingColors().FindAll(pic.HasFront);
                int c = candidates[rng.Range(candidates.Count)];
                int want = amin + rng.Range(amax - amin + 1);
                int k = 0;
                while (k < want)
                {
                    int i = pic.NextPixel(c);
                    if (i < 0) break;
                    pic.Filled[i] = true;
                    k++;
                }
                output.Add((c, k));
            }
            return output;
        }

        private static List<ArrowDef> Geometry(int n, int count, int maxLen, Rng rng)
        {
            var occ = new int[n * n];
            for (int i = 0; i < occ.Length; i++) occ[i] = -1;
            var arr = new List<ArrowDef>();
            bool Inside(int r, int c) => r >= 0 && c >= 0 && r < n && c < n;
            bool Clear(int r, int c, int d)
            {
                r += Dir.DR[d]; c += Dir.DC[d];
                while (Inside(r, c))
                {
                    if (occ[r * n + c] >= 0) return false;
                    r += Dir.DR[d]; c += Dir.DC[d];
                }
                return true;
            }

            int fails = 0;
            while (arr.Count < count && fails < 300)
            {
                ArrowDef best = null; double bestScore = -1;
                for (int k = 0; k < 30; k++)
                {
                    int d = rng.Range(4);
                    int len = 1 + rng.Range(maxLen);
                    int hr = rng.Range(n), hc = rng.Range(n);
                    var cells = new List<Cell>();
                    bool ok = true;
                    for (int j = len - 1; j >= 0; j--)
                    {
                        int r = hr - Dir.DR[d] * j, c = hc - Dir.DC[d] * j;
                        if (!Inside(r, c) || occ[r * n + c] >= 0) { ok = false; break; }
                        cells.Add(new Cell(r, c));
                    }
                    if (!ok || !Clear(hr, hc, d)) continue;
                    var set = new HashSet<int>();
                    foreach (var cell in cells) set.Add(cell.R * n + cell.C);
                    // Preferir posiciones que bloqueen a flechas ya colocadas (así el puzle tiene orden)
                    double s = 0;
                    foreach (var a in arr)
                    {
                        int r = a.Head.R + Dir.DR[a.Dir], c = a.Head.C + Dir.DC[a.Dir];
                        while (Inside(r, c))
                        {
                            if (set.Contains(r * n + c)) { s++; break; }
                            r += Dir.DR[a.Dir]; c += Dir.DC[a.Dir];
                        }
                    }
                    s += rng.Next() * 0.9 + len * 0.15;
                    if (s > bestScore) { bestScore = s; best = new ArrowDef(cells.ToArray(), d); }
                }
                if (best == null) { fails++; continue; }
                foreach (var cell in best.Cells) occ[cell.R * n + cell.C] = arr.Count;
                arr.Add(best);
            }
            return arr.Count == count ? arr : null;
        }
    }
}
