using ArrowSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowSort
{
    public enum AnimKind { None, Bump, Fly, Shake }

    // Una flecha de arena dibujada con uGUI (como drawArrow del prototipo): cuerpo redondeado con sombra y brillo,
    // punta triangular y la carga en un círculo blanco en la cola. Animaciones: rebote al chocar y vuelo al salir.
    public sealed class ArrowView
    {
        public readonly RectTransform Root;
        private readonly ArrowDef def;
        private readonly ArrowSortGame owner;
        private readonly Image shadow, body, shine, head, badge;
        private readonly Text count;
        // Mecánicas: hielo (bloque translúcido con contador) y candado (placa oscura con arco y contador)
        private readonly Image ice, lockPlate, lockShackle;
        private readonly Text iceCount, lockCount;
        private static readonly Color MysteryColor = new Color32(0x8E, 0x86, 0x9C, 255);
        private static readonly Color IceColor = new Color(0.66f, 0.86f, 1f, 0.92f);
        private bool shownRevealed = true;
        private float cell;

        private AnimKind anim;
        private float t0, dur, dist;
        public bool Hidden { get; private set; }

        public ArrowView(ArrowSortGame owner, ArrowDef def, int index, RectTransform parent)
        {
            this.owner = owner;
            this.def = def;
            Root = Ui.Node("Arrow" + index, parent);
            Color col = Look.Sand[def.Color];
            shadow = Ui.Image("Shadow", Root, Look.Rounded, Look.Shadow);
            body = Ui.Image("Body", Root, Look.Rounded, col);
            shine = Ui.Image("Shine", Root, Look.Rounded, new Color(1, 1, 1, 0.45f));
            badge = Ui.Image("Badge", Root, Look.Circle, Color.white);
            count = Ui.Text("Count", badge.transform, def.Amount.ToString(), 60, Look.Shade(col, -0.35f), black: true);
            head = Ui.Image("Head", Root, Look.Triangle, col);
            ice = Ui.Image("Ice", Root, Look.Rounded, IceColor);
            iceCount = Ui.Text("IceCount", ice.transform, "", 70, Color.white, black: true);
            lockShackle = Ui.Image("Shackle", Root, Look.Ring, Look.Ink);
            lockPlate = Ui.Image("Lock", Root, Look.Rounded, Look.Ink);
            lockCount = Ui.Text("LockCount", lockPlate.transform, "", 56, Look.Cream, black: true);
            ice.gameObject.SetActive(def.Ice > 0);
            lockPlate.gameObject.SetActive(def.Lock > 0);
            lockShackle.gameObject.SetActive(def.Lock > 0);
        }

        // Estado visible según la partida: «?» tapada o descubierta, hielo y candado con lo que les falta
        public void Refresh(bool revealed, int iceLeft, int lockLeft)
        {
            if (revealed != shownRevealed)
            {
                shownRevealed = revealed;
                Color col = revealed ? (Color)Look.Sand[def.Color] : MysteryColor;
                body.color = col; head.color = col;
                count.text = revealed ? def.Amount.ToString() : "?";
                count.color = Look.Shade(col, -0.35f);
            }
            ice.gameObject.SetActive(iceLeft > 0);
            if (iceLeft > 0) iceCount.text = iceLeft.ToString();
            bool locked = lockLeft > 0;
            lockPlate.gameObject.SetActive(locked);
            lockShackle.gameObject.SetActive(locked);
            if (locked)
            {
                lockCount.text = lockLeft.ToString();
                lockPlate.color = Look.Shade(Look.Sand[def.Color], -0.45f);
                lockShackle.color = lockPlate.color;
            }
        }

        public void Layout(float cellSize)
        {
            cell = cellSize;
            Ui.Place(Root, 0, 0, 0, 0);
            Root.anchorMin = Root.anchorMax = new Vector2(0, 1);
            Root.pivot = new Vector2(0, 1);
            Root.sizeDelta = Vector2.zero;
            ApplyOffset(CurrentOffset(Time.time));

            int d = def.Dir;
            var dirV = new Vector2(Dir.DC[d], Dir.DR[d]);   // página (y hacia abajo)
            Vector2 P(Cell c) => new Vector2((c.C + 0.5f) * cell, (c.R + 0.5f) * cell);
            Vector2 tail = P(def.Tail), tip = P(def.Head);
            Vector2 start = tail - dirV * cell * 0.3f;
            float lw = cell * 0.4f;
            float len = Vector2.Distance(start, tip);
            float angle = Mathf.Atan2(-dirV.y, dirV.x) * Mathf.Rad2Deg;
            Vector2 mid = (start + tip) / 2;

            void Pill(Image img, Vector2 center, float length, float width)
            {
                var rt = (RectTransform)img.transform;
                Ui.Place(rt, center.x, center.y, length, width);
                rt.localRotation = Quaternion.Euler(0, 0, angle);
                Ui.SetRadius(img, width / 2);
            }
            Pill(shadow, mid + new Vector2(0, cell * 0.06f), len + lw, lw);
            Pill(body, mid, len + lw, lw);
            // El brillo va siempre «arriba» en pantalla, como en el prototipo
            Pill(shine, mid + new Vector2(0, -lw * 0.28f), len + lw * 0.4f, cell * 0.06f);

            Vector2 tipPoint = tip + dirV * cell * 0.44f, baseMid = tip - dirV * cell * 0.06f;
            var hrt = (RectTransform)head.transform;
            Vector2 hc = (tipPoint + baseMid) / 2;
            Ui.Place(hrt, hc.x, hc.y, cell * 0.5f, cell * 0.68f);
            hrt.localRotation = Quaternion.Euler(0, 0, angle);

            // Hielo: bloque que cubre toda la flecha; candado: sobre la casilla central
            int minR = int.MaxValue, maxR = int.MinValue, minC = int.MaxValue, maxC = int.MinValue;
            foreach (var c in def.Cells) { minR = Mathf.Min(minR, c.R); maxR = Mathf.Max(maxR, c.R); minC = Mathf.Min(minC, c.C); maxC = Mathf.Max(maxC, c.C); }
            float iw = (maxC - minC + 1) * cell - cell * 0.1f, ih = (maxR - minR + 1) * cell - cell * 0.1f;
            Ui.Place((RectTransform)ice.transform, (minC + maxC + 1) * cell / 2, (minR + maxR + 1) * cell / 2, iw, ih);
            Ui.SetRadius(ice, cell * 0.22f);
            Ui.Place((RectTransform)iceCount.transform, iw / 2, ih / 2, Mathf.Min(iw, cell * 0.9f), Mathf.Min(ih, cell * 0.7f));
            var mc = def.Cells[def.Cells.Length / 2];
            Vector2 lc = new Vector2((mc.C + 0.5f) * cell, (mc.R + 0.5f) * cell);
            float ls = cell * 0.46f;
            Ui.Place((RectTransform)lockShackle.transform, lc.x, lc.y - ls * 0.42f, ls * 0.8f, ls * 0.8f);
            Ui.Place((RectTransform)lockPlate.transform, lc.x, lc.y + ls * 0.12f, ls, ls * 0.8f);
            Ui.SetRadius(lockPlate, ls * 0.18f);
            Ui.Place((RectTransform)lockCount.transform, ls / 2, ls * 0.4f, ls, ls * 0.75f);

            // Etiqueta con la carga en la cola; en las flechas de una casilla se retrasa para no tapar la punta
            float rad = Mathf.Max(18, cell * 0.15f);
            Vector2 badgeAt = def.Cells.Length == 1 ? tail - dirV * cell * 0.2f : tail;
            Ui.Place((RectTransform)badge.transform, badgeAt.x, badgeAt.y, rad * 2, rad * 2);
            Ui.Place((RectTransform)count.transform, rad, rad, rad * 2.2f, rad * 1.9f);
            // El número escala con la etiqueta; sin esto uGUI lo oculta cuando no cabe
            count.fontSize = Mathf.Max(14, Mathf.RoundToInt(rad * 1.25f));
            count.horizontalOverflow = HorizontalWrapMode.Overflow;
            count.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public void Animate(AnimKind kind, float duration, float distance)
        {
            anim = kind; t0 = Time.time; dur = duration; dist = distance;
            Hidden = false;
            Root.gameObject.SetActive(true);
        }

        public void Snap(bool alive)
        {
            anim = AnimKind.None;
            Hidden = !alive;
            Root.gameObject.SetActive(alive);
            ApplyOffset(0);
        }

        private float CurrentOffset(float now)
        {
            if (anim == AnimKind.None) return 0;
            float k = Mathf.Min(1, (now - t0) / dur);
            if (anim == AnimKind.Shake) return Mathf.Sin(k * Mathf.PI * 6) * (1 - k) * dist;
            return anim == AnimKind.Bump ? Mathf.Sin(Mathf.PI * k) * dist : Mathf.Pow(k, 1.5f) * dist;
        }

        public void Tick(float now, bool alive)
        {
            if (anim == AnimKind.None) return;
            float k = Mathf.Min(1, (now - t0) / dur);
            ApplyOffset(CurrentOffset(now));
            if (k >= 1)
            {
                anim = AnimKind.None;
                if (!alive) { Hidden = true; Root.gameObject.SetActive(false); }
                ApplyOffset(0);
            }
        }

        private void ApplyOffset(float off)
        {
            int d = def.Dir;
            Root.anchoredPosition = new Vector2(Dir.DC[d] * off * cell, -Dir.DR[d] * off * cell);
        }
    }
}
