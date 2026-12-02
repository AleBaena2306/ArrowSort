using ArrowSort.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowSort
{
    public enum AnimKind { None, Bump, Fly }

    // Una flecha de arena dibujada con uGUI (como drawArrow del prototipo): cuerpo redondeado con sombra y brillo,
    // punta triangular y la carga en un círculo blanco en la cola. Animaciones: rebote al chocar y vuelo al salir.
    public sealed class ArrowView
    {
        public readonly RectTransform Root;
        private readonly ArrowDef def;
        private readonly ArrowSortGame owner;
        private readonly Image shadow, body, shine, head, badge;
        private readonly Text count;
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
            head = Ui.Image("Head", Root, Look.Triangle, col);
            badge = Ui.Image("Badge", Root, Look.Circle, Color.white);
            count = Ui.Text("Count", badge.transform, def.Amount.ToString(), 60, Look.Shade(col, -0.35f), black: true);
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

            float rad = Mathf.Max(22, cell * 0.17f);
            Ui.Place((RectTransform)badge.transform, tail.x, tail.y, rad * 2, rad * 2);
            Ui.Place((RectTransform)count.transform, rad, rad, rad * 2.2f, rad * 1.9f);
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
