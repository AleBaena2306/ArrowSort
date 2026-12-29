using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowSort
{
    // Construcción de interfaz por código (uGUI). Coordenadas «de página»: (0,0) arriba a la izquierda del padre,
    // y hacia abajo, en unidades del lienzo (1080 de ancho de referencia).
    public static class Ui
    {
        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;   // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        // Coloca el centro en (x, y) de página con tamaño (w, h)
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        // Rectángulo redondeado con radio en unidades del lienzo
        public static Image Rounded(string name, Transform parent, Color color, float radius, bool raycast = false)
        {
            var img = Image(name, parent, Look.Rounded, color, raycast);
            SetRadius(img, radius);
            return img;
        }

        public static void SetRadius(Image img, float radius) =>
            img.pixelsPerUnitMultiplier = Look.RoundedBorder / Mathf.Max(1f, radius);

        public static Text Text(string name, Transform parent, string text, float size, Color color, bool black = false,
                                TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = black ? Look.Black : Look.Bold;
            t.text = text;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            // Auto-size con límites: nunca se sale de su caja
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = Mathf.RoundToInt(size);
            t.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.5f));
            t.fontSize = Mathf.RoundToInt(size);
            return t;
        }

        // Botón «de juguete»: placa con sombra inferior, se hunde al pulsar
        public sealed class ToyButton
        {
            public RectTransform Root;
            public Button Button;
            public Image Face, Shadow, Icon;
            public Text Label;
            public bool Interactable
            {
                get => Button.interactable;
                set { Button.interactable = value; Root.GetComponent<CanvasGroup>().alpha = value ? 1f : 0.35f; }
            }
        }

        public static ToyButton Button(string name, Transform parent, string label, Color face, Color ink, float fontSize, Action onClick,
                                       Sprite kenney = null)
        {
            var root = Node(name, parent);
            root.gameObject.AddComponent<CanvasGroup>();
            var shadow = Rounded("Shadow", root, new Color(0, 0, 0, 0.25f), 40);
            Image faceImg;
            if (kenney != null)
            {
                // Botón del UI Pack de Kenney: ya trae el relieve, así que sin sombra propia
                shadow.enabled = false;
                faceImg = Image("Face", root, kenney, Color.white, raycast: true);
            }
            else faceImg = Rounded("Face", root, face, 40, raycast: true);
            var b = faceImg.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            var txt = Text("Label", faceImg.transform, label, fontSize, ink, black: true);
            Stretch((RectTransform)txt.transform);
            ((RectTransform)txt.transform).offsetMin = new Vector2(16, 4);
            ((RectTransform)txt.transform).offsetMax = new Vector2(-16, -4);
            var press = faceImg.gameObject.AddComponent<PressSink>();
            press.Target = (RectTransform)faceImg.transform;
            b.onClick.AddListener(() => onClick?.Invoke());
            var tb = new ToyButton { Root = root, Button = b, Face = faceImg, Shadow = shadow, Label = txt };
            return tb;
        }

        // Icono a la izquierda del texto (vidas, monedas)
        public static Image AddIcon(ToyButton b, Sprite sprite, Color color)
        {
            var icon = Image("Icon", b.Face.transform, sprite, color);
            icon.preserveAspect = true;
            b.Icon = icon;
            return icon;
        }

        public static void PlaceButton(ToyButton b, float x, float y, float w, float h)
        {
            Place(b.Root, x, y, w, h);
            Stretch((RectTransform)b.Face.transform);
            var s = (RectTransform)b.Shadow.transform;
            Stretch(s);
            s.offsetMin = new Vector2(0, -10); s.offsetMax = new Vector2(0, -10);
            if (b.Face.sprite == Look.Rounded) SetRadius(b.Face, h * 0.33f);
            else b.Face.pixelsPerUnitMultiplier = Look.ButtonBorder.x / Mathf.Max(8f, h * 0.2f);
            SetRadius(b.Shadow, h * 0.33f);
            if (b.Icon != null)
            {
                float isz = h * 0.56f;
                var irt = (RectTransform)b.Icon.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
                irt.sizeDelta = new Vector2(isz, isz);
                irt.anchoredPosition = new Vector2(h * 0.18f + isz / 2, h * 0.04f);
                var lrt = (RectTransform)b.Label.transform;
                lrt.offsetMin = new Vector2(h * 0.18f + isz + 8, 4);
            }
        }
    }

    // Hunde el botón 8 unidades mientras se pulsa (como :active del prototipo)
    public class PressSink : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler,
                             UnityEngine.EventSystems.IPointerExitHandler
    {
        public RectTransform Target;
        private bool down;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { if (!down) { down = true; Target.anchoredPosition += new Vector2(0, -8); } }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => Release();
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Release();
        private void Release() { if (down) { down = false; Target.anchoredPosition += new Vector2(0, 8); } }
        private void OnDisable() => Release();
    }
}
