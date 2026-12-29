using System.Collections.Generic;
using ArrowSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowSort
{
    // Arena en vuelo, cuadro que se rellena y sonidos programados (makeFx / drawPicture / parts del prototipo)
    public partial class ArrowSortGame
    {
        private const int Sub = 8;   // texels por píxel del cuadro (los «granos» de cada bloque)

        private Texture2D pictureTex;
        private Color32[] texels;
        private float[] noise;
        private float[] showAt;      // cuándo aparece pintado cada píxel (al llegar su arena)

        private readonly Dictionary<int, float> reserveVis = new Dictionary<int, float>();   // color → arena visible en su hueco

        private sealed class Grain
        {
            public Image Img;
            public Vector2 From;
            public float T0, Dur, Arc;
            public int Pixel = -1;      // destino: píxel del cuadro…
            public int ReserveColor = -1; // …o hueco de la reserva de ese color
            public float Amount;
            public Vector2 Jitter;
            public bool Active;
        }

        private readonly List<Grain> grains = new List<Grain>();
        private readonly Stack<Grain> pool = new Stack<Grain>();
        private readonly List<(float at, float freq, float dur, Sfx.Wave wave)> scheduled = new List<(float, float, float, Sfx.Wave)>();

        // ---------------- Cuadro ----------------
        private void BuildPicture()
        {
            var P = level.Picture;
            int tw = P.Width * Sub, th = P.Height * Sub;
            if (pictureTex == null || pictureTex.width != tw || pictureTex.height != th)
            {
                if (pictureTex != null) Destroy(pictureTex);
                pictureTex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                texels = new Color32[tw * th];
            }
            pictureImage.texture = pictureTex;
            var rng = new System.Random(level.Number * 131 + 7);
            noise = new float[tw * th];
            for (int i = 0; i < noise.Length; i++) noise[i] = ((float)rng.NextDouble() - 0.5f) * 0.45f;
            showAt = new float[P.Colors.Length];
        }

        private void DrawPicture(float now)
        {
            var P = level.Picture;
            int tw = P.Width * Sub;
            Color plate = Look.Plate;
            float blink = 0.6f + 0.4f * Mathf.Sin(now / 0.18f);
            for (int i = 0; i < P.Colors.Length; i++)
            {
                int c = P.Colors[i];
                int cx = i % P.Width, cy = P.Height - 1 - i / P.Width;   // la textura empieza abajo
                bool shown = c >= 0 && G.Picture.Filled[i] && now >= showAt[i];
                bool front = c >= 0 && !G.Picture.Filled[i] && G.Picture.Supported(i);
                Color baseCol = c >= 0 ? (Color)Look.Sand[c] : plate;
                Color ghost = c >= 0 ? Look.Shade(baseCol, 0.8f) : plate;
                float flash = shown ? Mathf.Clamp01(1 - (now - showAt[i]) / 0.16f) * 0.5f : 0;
                for (int sy = 0; sy < Sub; sy++)
                {
                    for (int sx = 0; sx < Sub; sx++)
                    {
                        int t = (cy * Sub + sy) * tw + cx * Sub + sx;
                        Color col;
                        if (c < 0) col = plate;
                        else if (shown)
                        {
                            col = Look.Shade(baseCol, noise[t]);
                            if (flash > 0) col = Color.Lerp(col, Color.white, flash);
                        }
                        else
                        {
                            bool edge = sx == 0 || sy == 0 || sx == Sub - 1 || sy == Sub - 1;
                            col = edge ? plate : ghost;
                            if (front && (sx == 1 || sy == 1 || sx == Sub - 2 || sy == Sub - 2) && !edge)
                                col = Color.Lerp(ghost, baseCol, blink);
                        }
                        texels[t] = col;
                    }
                }
            }
            pictureTex.SetPixels32(texels);
            pictureTex.Apply(false);
        }

        // ---------------- Arena en vuelo ----------------
        private Grain Spawn()
        {
            var g = pool.Count > 0 ? pool.Pop() : new Grain { Img = Ui.Image("Grain", fxLayer, Look.White, Color.white) };
            g.Active = true; g.Pixel = -1; g.ReserveColor = -1; g.Amount = 0;
            g.Img.gameObject.SetActive(false);
            grains.Add(g);
            return g;
        }

        // Traduce los pasos de arena del núcleo (SandStep) a granos que vuelan, con los mismos tiempos del prototipo
        private void PlaySteps(Vector2 source, float delay)
        {
            float now = Time.time;
            int k = 0, lastSource = int.MinValue;
            Vector2 src = source;
            foreach (var s in G.LastSteps)
            {
                switch (s.Kind)
                {
                    case SandStepKind.FromReserve:
                        src = SlotCenter(s.ReserveSlot);
                        reserveVis.Remove(s.Color);
                        lastSource = s.ReserveSlot;
                        k = 0;
                        break;
                    case SandStepKind.ToPixel:
                    {
                        if (s.ReserveSlot != lastSource) { lastSource = s.ReserveSlot; k = 0; if (s.ReserveSlot < 0) src = source; }
                        float t0 = now + delay + k * 0.055f, dur = 0.42f;
                        showAt[s.Pixel] = t0 + dur;
                        for (int j = 0; j < 7; j++)
                        {
                            var g = Spawn();
                            g.From = src + new Vector2(Random.Range(-16f, 16f), Random.Range(-16f, 16f));
                            g.T0 = t0 + j * 0.01f; g.Dur = dur - 0.04f + Random.Range(0, 0.06f);
                            g.Pixel = s.Pixel;
                            g.Jitter = new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.4f, 0.4f));
                            g.Arc = Random.Range(80f, 215f);
                            g.Img.color = Look.Shade(Look.Sand[s.Color], Random.Range(-0.25f, 0.25f));
                        }
                        if (k % 2 == 0) scheduled.Add((t0 + dur, k, 0f, Sfx.Wave.Triangle));
                        sparkAt.Add((t0 + dur, s.Pixel, s.Color));
                        k++;
                        break;
                    }
                    case SandStepKind.ToReserve:
                    {
                        if (!reserveVis.ContainsKey(s.Color)) reserveVis[s.Color] = 0;
                        int n = Mathf.Max(1, Mathf.RoundToInt(s.Units * 6f));
                        for (int j = 0; j < n; j++)
                        {
                            var g = Spawn();
                            g.From = src;
                            g.T0 = now + delay + j * 0.015f; g.Dur = 0.38f + Random.Range(0, 0.1f);
                            g.ReserveColor = s.Color;
                            g.Amount = s.Units / (float)n;
                            g.Arc = Random.Range(68f, 150f);
                            g.Img.color = Look.Shade(Look.Sand[s.Color], Random.Range(-0.25f, 0.25f));
                        }
                        break;
                    }
                }
            }
        }

        private float LastShowTime()
        {
            float m = 0;
            if (showAt != null) foreach (float t in showAt) m = Mathf.Max(m, t);
            return m;
        }

        private void ResetFx()
        {
            foreach (var g in grains) { g.Active = false; g.Img.gameObject.SetActive(false); pool.Push(g); }
            grains.Clear();
            scheduled.Clear();
            sparkAt.Clear();
            foreach (var p in sparks) Destroy(p.img.gameObject);
            sparks.Clear();
            reserveVis.Clear();
            lastFailAt = winAt = -1;
        }

        // Tras deshacer o «+1 reserva»: todo en su sitio, sin animaciones pendientes
        private void SyncAfterRestore()
        {
            ResetFx();
            for (int i = 0; i < showAt.Length; i++) showAt[i] = 0;
            foreach (var s in G.Reserve) reserveVis[s.Color] = s.Units;
            for (int i = 0; i < arrowViews.Count; i++) arrowViews[i].Snap(G.Alive[i]);
            resultShown = false;
            dirtyLayout = true;
            RefreshHud();
        }

        // ---------------- Fotograma ----------------
        private void TickFx(float now)
        {
            if (G == null) return;
            for (int i = 0; i < arrowViews.Count; i++)
            {
                arrowViews[i].Tick(now, G.Alive[i]);
                arrowViews[i].Refresh(G.Revealed[i], G.IceLeft(i), G.LockLeft(i));
            }
            DrawPicture(now);

            float grainSize = Mathf.Max(8, L.px * 0.22f);
            for (int i = grains.Count - 1; i >= 0; i--)
            {
                var g = grains[i];
                if (now < g.T0) continue;
                Vector2 target;
                if (g.Pixel >= 0) target = PixelCenter(g.Pixel) + g.Jitter * L.px * 0.5f;
                else
                {
                    int slot = SlotOf(g.ReserveColor);
                    if (slot < 0) { Recycle(i); continue; }
                    target = SlotCenter(slot);
                }
                float k = Mathf.Min(1, (now - g.T0) / g.Dur), e = k * k * (3 - 2 * k);
                Vector2 p = Vector2.Lerp(g.From, target, e) - new Vector2(0, Mathf.Sin(k * Mathf.PI) * g.Arc);
                if (!g.Img.gameObject.activeSelf) g.Img.gameObject.SetActive(true);
                Ui.Place((RectTransform)g.Img.transform, p.x, p.y, grainSize, grainSize);
                if (k >= 1)
                {
                    if (g.ReserveColor >= 0 && reserveVis.ContainsKey(g.ReserveColor)) reserveVis[g.ReserveColor] += g.Amount;
                    Recycle(i);
                }
            }
            // Huecos sin arena en vuelo: muestran su cantidad exacta
            foreach (var s in G.Reserve)
            {
                bool pending = false;
                foreach (var g in grains) if (g.ReserveColor == s.Color) { pending = true; break; }
                if (!pending) reserveVis[s.Color] = s.Units;
            }
            DrawReserve(now);

            for (int i = scheduled.Count - 1; i >= 0; i--)
            {
                if (now < scheduled[i].at) continue;
                var s = scheduled[i];
                scheduled.RemoveAt(i);
                sfx.Grain((int)s.freq);
            }
            for (int i = sparkAt.Count - 1; i >= 0; i--)
            {
                if (now < sparkAt[i].at) continue;
                var e = sparkAt[i];
                sparkAt.RemoveAt(i);
                if (Random.value < 0.35f) Burst(PixelCenter(e.pixel), Look.Sand[e.color], 2, 26f, 0.45f, false);
            }
            UpdateSparks(now);
        }

        // ---------------- Destellos (Particle Pack de Kenney) ----------------
        private readonly List<(float at, int pixel, int color)> sparkAt = new List<(float, int, int)>();
        private class Spark { public Image img; public Vector2 pos, vel; public float t0, life, size, spin; }
        private readonly List<Spark> sparks = new List<Spark>();

        private void Burst(Vector2 at, Color color, int count, float speed, float life, bool stars)
        {
            var sprite = Look.Kenney(stars ? "Fx/star_06" : "Fx/spark_04");
            if (sprite == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                var img = Ui.Image("Spark", fxLayer, sprite, color);
                img.raycastTarget = false;
                float a = Random.Range(0f, Mathf.PI * 2f), v = speed * Random.Range(0.6f, 1.4f);
                sparks.Add(new Spark { img = img, pos = at, vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, t0 = now, life = life * Random.Range(0.8f, 1.2f),
                                       size = stars ? Random.Range(60f, 110f) : Random.Range(40f, 70f), spin = Random.Range(-240f, 240f) });
            }
        }

        private void UpdateSparks(float now)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var p = sparks[i];
                float t = (now - p.t0) / p.life;
                if (t >= 1f) { Destroy(p.img.gameObject); sparks.RemoveAt(i); continue; }
                var rt = (RectTransform)p.img.transform;
                float dt = now - p.t0;
                var pos = p.pos + p.vel * dt * 6f + new Vector2(0, 260f * dt * dt);   // y hacia abajo
                float sz = p.size * (t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f * 0.6f);
                Ui.Place(rt, pos.x, pos.y, sz, sz);
                rt.localEulerAngles = new Vector3(0, 0, p.spin * (now - p.t0));
                var c = p.img.color; c.a = 1f - t * t; p.img.color = c;
            }
        }

        // Confeti de estrellas al completar el cuadro
        private void WinBurst()
        {
            var P = level.Picture;
            Vector2 c = new Vector2(L.fx + P.Width * L.px / 2f, L.fy + P.Height * L.px / 2f);
            for (int i = 0; i < Look.Sand.Length; i++) Burst(c, Look.Sand[i], 5, 120f, 1.3f, true);
            Burst(c, Color.white, 6, 90f, 1.0f, false);
        }

        private int SlotOf(int color)
        {
            for (int i = 0; i < G.Reserve.Count; i++) if (G.Reserve[i].Color == color) return i;
            return -1;
        }

        private void Recycle(int index)
        {
            var g = grains[index];
            g.Active = false;
            g.Img.gameObject.SetActive(false);
            grains.RemoveAt(index);
            pool.Push(g);
        }
    }
}
