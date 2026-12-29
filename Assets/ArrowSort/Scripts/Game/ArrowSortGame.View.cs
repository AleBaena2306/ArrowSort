using System;
using System.Collections.Generic;
using ArrowSort.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowSort
{
    public partial class ArrowSortGame
    {
        // Medidas calculadas en Layout() (página del «escenario», y hacia abajo, unidades del lienzo)
        private struct Metrics
        {
            public float W, H;              // escenario
            public float px, pw, ph, fx, fy; // cuadro: tamaño de píxel, ancho, alto, esquina
            public float B, bx, by, cell;   // tablero
            public float br, ry;            // reserva: radio de hueco y centro vertical
        }

        private Metrics L;
        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform root, column, stage, fxLayer;
        private Text levelLabel, hint, footer, hardTagText;
        private Ui.ToyButton livesPill, coinsPill;
        private Image hardTagBg;
        private RectTransform hardTag;
        private Ui.ToyButton undoBtn, slotBtn, restartBtn;

        private Image frameShadow, frame;
        private RawImage pictureImage;
        private Image boardShadow, boardPlate;
        private RectTransform boardRect, arrowsLayer, dotsLayer;
        private readonly List<ArrowView> arrowViews = new List<ArrowView>();
        private readonly List<ReserveView> reserveViews = new List<ReserveView>();
        private Text reserveLabel;

        private RectTransform overlay;
        private Image overlayCard;
        private bool overlayOpen;

        private bool dirtyLayout = true;
        private RawImage pattern;
        private Vector2 lastScreen;
        private Rect lastSafe;

        private void BuildView()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

            var bg = Ui.Image("Background", cgo.transform, Look.White, Look.Background);
            Ui.Stretch((RectTransform)bg.transform);
            // Dunas suaves de fondo (Pattern Pack de Kenney, en mosaico)
            var patTex = Resources.Load<Texture2D>("Kenney/UI/pattern_waves");
            if (patTex != null)
            {
                patTex.wrapMode = TextureWrapMode.Repeat;
                var pgo = Ui.Node("Dunes", cgo.transform);
                Ui.Stretch(pgo);
                pattern = pgo.gameObject.AddComponent<RawImage>();
                pattern.texture = patTex;
                pattern.color = new Color(0.78f, 0.45f, 0.05f, 0.13f);
                pattern.raycastTarget = false;
            }
            root = Ui.Node("Root", cgo.transform);
            Ui.Stretch(root);
            column = Ui.Node("Column", root);

            livesPill = Ui.Button("Lives", column, "5", Look.Plate, Look.Ink, 40, () => { if (!overlayOpen && !prog.HasLife) ShowNoLives(); }, Look.ButtonGrey);
            coinsPill = Ui.Button("Coins", column, "300", Look.Plate, Look.Ink, 40, () => { if (!overlayOpen || noLivesOpen) ShowShop(); }, Look.ButtonGrey);
            var heart = Look.Kenney("Icons/suit_hearts"); if (heart != null) Ui.AddIcon(livesPill, heart, Look.Danger);
            var coin = Look.Kenney("Icons/coin"); if (coin != null) Ui.AddIcon(coinsPill, coin, Look.Gold);
            hardTag = Ui.Node("HardTag", column);
            hardTagBg = Ui.Rounded("Bg", hardTag, Look.Danger, 30);
            Ui.Stretch((RectTransform)hardTagBg.transform);
            hardTagText = Ui.Text("Text", hardTag, "Difícil", 34, Color.white, black: true);
            Ui.Stretch((RectTransform)hardTagText.transform);
            levelLabel = Ui.Text("Level", column, "Nivel 1", 50, Look.Ink, black: true);
            hint = Ui.Text("Hint", column, "", 40, new Color(Look.Ink.r, Look.Ink.g, Look.Ink.b, 0.85f));

            stage = Ui.Node("Stage", column);

            // Cuadro
            frameShadow = Ui.Rounded("FrameShadow", stage, new Color(0, 0, 0, 0.2f), 32);
            frame = Ui.Rounded("Frame", stage, Look.Ink, 32);
            var picGo = Ui.Node("Picture", stage);
            pictureImage = picGo.gameObject.AddComponent<RawImage>();
            pictureImage.raycastTarget = false;

            // Tablero
            boardShadow = Ui.Rounded("BoardShadow", stage, new Color(0, 0, 0, 0.16f), 60);
            boardPlate = Ui.Rounded("Board", stage, Look.Plate, 60, raycast: true);
            boardRect = (RectTransform)boardPlate.transform;
            boardRect.gameObject.AddComponent<BoardInput>().OnTap = OnBoardTap;
            dotsLayer = Ui.Node("Dots", boardRect);
            arrowsLayer = Ui.Node("Arrows", boardRect);
            arrowsLayer.gameObject.AddComponent<RectMask2D>();

            reserveLabel = Ui.Text("ReserveLabel", stage, "", 32, Look.Ink);

            fxLayer = Ui.Node("Fx", stage);

            undoBtn = Ui.Button("Undo", column, "Undo", Look.Ink, Color.white, 40, () => { sfx.Click(); UseUndo(); }, Look.ButtonBlue);
            slotBtn = Ui.Button("Slot", column, "+1 slot", Look.Ink, Color.white, 40, () => { sfx.Click(); UseSlot(); }, Look.ButtonBlue);
            restartBtn = Ui.Button("Restart", column, "Restart", Look.Ink, Color.white, 40, () => { sfx.Click(); AskRestart(); }, Look.ButtonBlue);
            footer = Ui.Text("Footer", column, Loc.T("footer"), 32, new Color(Look.Ink.r, Look.Ink.g, Look.Ink.b, 0.7f));
            footer.raycastTarget = true;   // tocar el pie cambia de idioma (inglés / español)
            footer.gameObject.AddComponent<Button>().onClick.AddListener(ToggleLanguage);

            // Superposición de victoria / derrota
            overlay = Ui.Node("Overlay", column);
            var dim = Ui.Image("Dim", overlay, Look.White, new Color(20 / 255f, 12 / 255f, 32 / 255f, 0.55f), raycast: true);
            Ui.Stretch((RectTransform)dim.transform);
            overlayCard = Ui.Rounded("Card", overlay, Look.Plate, 64);
            overlay.gameObject.SetActive(false);
        }

        // ---------------- Disposición (como layout() del prototipo, en unidades del lienzo) ----------------
        private void CheckLayout()
        {
            var size = new Vector2(Screen.width, Screen.height);
            if (size != lastScreen || Screen.safeArea != lastSafe) { lastScreen = size; lastSafe = Screen.safeArea; dirtyLayout = true; }
            if (!dirtyLayout || G == null) return;
            dirtyLayout = false;
            scaler.matchWidthOrHeight = size.x / Mathf.Max(1, size.y) < 1080f / 1920f ? 0f : 1f;
            Canvas.ForceUpdateCanvases();
            Layout();
        }

        private void Layout()
        {
            var full = root.rect.size;
            float scale = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1;
            var safe = Screen.safeArea;
            float top = (Screen.height - safe.yMax) / scale, bottom = safe.yMin / scale;
            float H = full.y - top - bottom;
            float W = Mathf.Min(full.x, H * 0.62f);   // en pantallas anchas, una columna vertical centrada
            Ui.Place(column, full.x / 2, top + H / 2, W, H);
            if (pattern != null) pattern.uvRect = new Rect(0, 0, full.x / 360f, full.y / 360f);

            float pad = 36;
            float pillW = Mathf.Min(270, (W - 2 * pad) * 0.3f);
            Ui.PlaceButton(livesPill, pad + pillW / 2, 62, pillW, 86);
            Ui.PlaceButton(coinsPill, W - pad - pillW / 2, 62, pillW, 86);
            Ui.Place((RectTransform)levelLabel.transform, W / 2, 50, W - 2 * pillW - 2 * pad - 30, 70);
            Ui.Place(hardTag, W / 2, 108, 230, 50);
            Ui.Place((RectTransform)hint.transform, W / 2, 158, W - 2 * pad, 56);

            float barH = 130, footerH = 50;
            float barY = H - footerH - 20 - barH / 2;
            float bw = (W - 2 * pad - 2 * 28) / 3f;
            Ui.PlaceButton(undoBtn, pad + bw / 2, barY, bw, barH);
            Ui.PlaceButton(slotBtn, pad + bw * 1.5f + 28, barY, bw, barH);
            Ui.PlaceButton(restartBtn, pad + bw * 2.5f + 56, barY, bw, barH);
            Ui.Place((RectTransform)footer.transform, W / 2, H - footerH / 2 - 6, W - 2 * pad, footerH);

            float stageTop = 190, stageBottom = barY - barH / 2 - 24;
            float SW = W - 2 * pad, SH = Mathf.Max(400, stageBottom - stageTop);
            Ui.Place(stage, W / 2, stageTop + SH / 2, SW, SH);
            Ui.Place(overlay, W / 2, H / 2, W, H);

            var P = level.Picture;
            L.W = SW; L.H = SH;
            L.br = Mathf.Min(46, (SW - 108) / (G.ReserveCapacity * 2.6f));
            float resH = L.br * 2 + 70;
            float avail = SH - resH - 65;
            float picH = Mathf.Min(avail * 0.40f, SW * 0.62f);
            L.px = Mathf.Floor(Mathf.Min(picH / P.Height, SW * 0.8f / P.Width));
            L.pw = L.px * P.Width; L.ph = L.px * P.Height;
            L.fx = (SW - L.pw) / 2; L.fy = 27;
            L.B = Mathf.Max(300, Mathf.Min(SW - 22, avail - L.ph - 70));
            L.bx = (SW - L.B) / 2; L.by = L.fy + L.ph + 60; L.cell = L.B / G.Size;
            L.ry = L.by + L.B + 38 + L.br;

            Ui.Place((RectTransform)frameShadow.transform, L.fx + L.pw / 2, L.fy + L.ph / 2 + 16, L.pw + 54, L.ph + 54);
            Ui.Place((RectTransform)frame.transform, L.fx + L.pw / 2, L.fy + L.ph / 2, L.pw + 54, L.ph + 54);
            Ui.Place((RectTransform)pictureImage.transform, L.fx + L.pw / 2, L.fy + L.ph / 2, L.pw, L.ph);

            Ui.Place((RectTransform)boardShadow.transform, L.bx + L.B / 2, L.by + L.B / 2 + 16, L.B, L.B);
            Ui.Place(boardRect, L.bx + L.B / 2, L.by + L.B / 2, L.B, L.B);
            Ui.Place(dotsLayer, L.B / 2, L.B / 2, L.B, L.B);
            Ui.Place(arrowsLayer, L.B / 2, L.B / 2, L.B, L.B);
            Ui.Place(fxLayer, SW / 2, SH / 2, SW, SH);

            LayoutDots();
            foreach (var v in arrowViews) v.Layout(L.cell);
            LayoutReserve();
            LayoutOverlay();
        }

        private Vector2 CellCenter(int r, int c) => new Vector2(L.bx + (c + 0.5f) * L.cell, L.by + (r + 0.5f) * L.cell);
        private Vector2 PixelCenter(int i) => new Vector2(L.fx + (i % level.Picture.Width + 0.5f) * L.px, L.fy + (i / level.Picture.Width + 0.5f) * L.px);
        private Vector2 SlotCenter(int i) => new Vector2(L.W / 2 + (i - (G.ReserveCapacity - 1) / 2f) * L.br * 2.5f, L.ry);

        // ---------------- Tablero ----------------
        private readonly List<Image> dots = new List<Image>();

        private void BuildBoard()
        {
            foreach (var v in arrowViews) Destroy(v.Root.gameObject);
            arrowViews.Clear();
            for (int i = 0; i < level.Arrows.Count; i++) arrowViews.Add(new ArrowView(this, level.Arrows[i], i, arrowsLayer));
            foreach (var d in dots) Destroy(d.gameObject);
            dots.Clear();
            for (int i = 0; i < G.Size * G.Size; i++) dots.Add(Ui.Image("Dot", dotsLayer, Look.Circle, Look.Dot));
            BuildPicture();
            RebuildReserve();
        }

        private void LayoutDots()
        {
            float d = Mathf.Max(10, L.cell * 0.12f);
            for (int i = 0; i < dots.Count; i++)
            {
                int r = i / G.Size, c = i % G.Size;
                Ui.Place((RectTransform)dots[i].transform, (c + 0.5f) * L.cell, (r + 0.5f) * L.cell, d, d);
            }
        }

        // ---------------- Reserva ----------------
        private sealed class ReserveView
        {
            public Image Ring, Slot, Fill;
            public Text Count;
        }

        private void RebuildReserve()
        {
            foreach (var v in reserveViews) { Destroy(v.Ring.gameObject); Destroy(v.Slot.gameObject); }
            reserveViews.Clear();
            for (int i = 0; i < G.ReserveCapacity; i++)
            {
                var v = new ReserveView();
                v.Ring = Ui.Image("Danger", stage, Look.Ring, Look.Danger);
                v.Slot = Ui.Image("Slot", stage, Look.Circle, Look.Ink);
                v.Fill = Ui.Image("Fill", v.Slot.transform, Look.Circle, Color.white);
                v.Count = Ui.Text("Count", v.Slot.transform, "", 40, Color.white, black: true);
                reserveViews.Add(v);
            }
            reserveLabel.transform.SetAsLastSibling();
            fxLayer.SetAsLastSibling();
            dirtyLayout = true;
        }

        private void LayoutReserve()
        {
            for (int i = 0; i < reserveViews.Count; i++)
            {
                var c = SlotCenter(i);
                Ui.Place((RectTransform)reserveViews[i].Ring.transform, c.x, c.y, L.br * 2 + 14, L.br * 2 + 14);
                Ui.Place((RectTransform)reserveViews[i].Slot.transform, c.x, c.y, L.br * 2, L.br * 2);
                Ui.Place((RectTransform)reserveViews[i].Count.transform, L.br, L.br, L.br * 2, L.br * 2);
            }
            Ui.Place((RectTransform)reserveLabel.transform, L.W / 2, L.ry + L.br + 30, 500, 44);
        }

        private void DrawReserve(float now)
        {
            if (reserveViews.Count != G.ReserveCapacity) RebuildReserve();
            bool danger = G.Reserve.Count >= G.ReserveCapacity - 1 && G.State != PlayState.Won;
            for (int i = 0; i < reserveViews.Count; i++)
            {
                var v = reserveViews[i];
                v.Ring.enabled = danger;
                if (danger) v.Ring.color = new Color(Look.Danger.r, Look.Danger.g, Look.Danger.b, 0.55f + 0.45f * Mathf.Sin(now / 0.12f));
                var slot = i < G.Reserve.Count ? G.Reserve[i] : null;
                float vis = slot != null && reserveVis.TryGetValue(slot.Color, out var f) ? f : 0;
                bool show = slot != null && vis > 0.05f;
                v.Fill.enabled = show;
                v.Count.text = show ? Mathf.RoundToInt(vis).ToString() : "";
                if (show)
                {
                    v.Fill.color = Look.Sand[slot.Color];
                    float d = L.br * 2 * 0.86f * Mathf.Min(1, 0.5f + vis / 8f);
                    Ui.Place((RectTransform)v.Fill.transform, L.br, L.br, d, d);
                }
            }
            reserveLabel.text = Loc.T("reserve", G.Reserve.Count, G.ReserveCapacity);
        }

        // ---------------- HUD ----------------
        private void RefreshHud()
        {
            if (G == null || prog == null) return;
            livesPill.Label.text = prog.InfiniteLives ? Loc.T("lives_infinite", Progress.Clock(prog.InfiniteLeft))
                : prog.lives >= Progress.MaxLives ? Loc.T("lives", prog.lives) : Loc.T("lives_timer", prog.lives, Progress.Clock(prog.TimeToNextLife));
            coinsPill.Label.text = Loc.T("coins_pill", prog.coins);
            levelLabel.text = cfg.hearts > 0 ? Loc.T("level", level.Number) + $" · ♥{Mathf.Max(0, G.HeartsLeft)}" : Loc.T("level", level.Number);

            bool undoOpen = level.Number >= UndoUnlockLevel, slotOpen = level.Number >= SlotUnlockLevel;
            undoBtn.Label.text = !undoOpen ? Loc.T("unlock_at", Loc.T("undo"), UndoUnlockLevel)
                : prog.undoBoosters > 0 ? $"{Loc.T("undo")} · {prog.undoBoosters}" : $"{Loc.T("undo")}\n{Progress.BoosterPrice}";
            slotBtn.Label.text = !slotOpen ? Loc.T("unlock_at", Loc.T("slot"), SlotUnlockLevel)
                : prog.slotBoosters > 0 ? $"{Loc.T("slot")} · {prog.slotBoosters}" : $"{Loc.T("slot")}\n{Progress.BoosterPrice}";
            undoBtn.Interactable = undoOpen && G.CanUndo && G.State != PlayState.Won;
            slotBtn.Interactable = slotOpen && G.State == PlayState.Playing;
            restartBtn.Interactable = G.State == PlayState.Playing && G.Moves > 0;
        }

        // ---------------- Superposición ----------------
        private readonly List<GameObject> overlayItems = new List<GameObject>();
        private (string text, Action action, bool primary)[] overlayButtons;
        private Func<string> overlayBody;
        private Text overlayBodyText;

        private void ShowOverlay(string titleText, Func<string> body, params (string, Action, bool)[] buttons)
        {
            overlayBody = body; overlayButtons = buttons;
            foreach (var go in overlayItems) Destroy(go);
            overlayItems.Clear();
            var t = Ui.Text("Title", overlayCard.transform, titleText, 76, Look.Ink, black: true);
            var b = Ui.Text("Body", overlayCard.transform, body?.Invoke() ?? "", 42, new Color(Look.Ink.r, Look.Ink.g, Look.Ink.b, 0.85f));
            overlayBodyText = b;
            overlayItems.Add(t.gameObject); overlayItems.Add(b.gameObject);
            foreach (var (text, action, primary) in buttons)
            {
                var btn = Ui.Button("Button", overlayCard.transform, text, primary ? Look.Ink : Look.Dot, primary ? Color.white : Look.Ink, 40, () =>
                {
                    if (KovusPride.Publishing.StorePlatform.AdShowing) return;
                    sfx.Click();
                    action?.Invoke();
                }, primary ? Look.ButtonGreen : Look.ButtonGrey);
                overlayItems.Add(btn.Root.gameObject);
            }
            overlay.gameObject.SetActive(true);
            overlay.SetAsLastSibling();
            overlayOpen = true;
            LayoutOverlay();
            RefreshHud();
        }

        private void HideOverlay()
        {
            overlay.gameObject.SetActive(false);
            overlayOpen = false;
            overlayBody = null;
        }

        private void RefreshOverlayBody()
        {
            if (overlayOpen && overlayBody != null && overlayBodyText != null) overlayBodyText.text = overlayBody();
        }

        private void LayoutOverlay()
        {
            if (!overlayOpen || overlayItems.Count == 0) return;
            float W = column.rect.width, H = column.rect.height;
            float cw = Mathf.Min(890, W * 0.88f);
            int nb = overlayButtons.Length;
            float gap = 22;
            // Los botones se encogen si no caben (la tienda tiene muchos)
            float bh = Mathf.Clamp((H * 0.92f - 330 - nb * gap) / Mathf.Max(1, nb), 84, 130);
            float ch = 60 + 130 + 130 + nb * (bh + gap) + 40;
            Ui.Place((RectTransform)overlayCard.transform, W / 2, H / 2, cw, ch);
            float y = 60;
            Ui.Place((RectTransform)overlayItems[0].transform, cw / 2, y + 55, cw - 80, 110); y += 130;
            Ui.Place((RectTransform)overlayItems[1].transform, cw / 2, y + 50, cw - 80, 100); y += 130;
            int k = 0;
            foreach (var go in overlayItems.GetRange(2, overlayItems.Count - 2))
            {
                var tb = go.transform;
                var face = tb.Find("Face").GetComponent<Image>();
                var shadow = tb.Find("Shadow").GetComponent<Image>();
                var label = face.transform.Find("Label").GetComponent<Text>();
                Ui.PlaceButton(new Ui.ToyButton { Root = (RectTransform)tb, Face = face, Shadow = shadow, Label = label }, cw / 2, y + bh / 2, cw - 100, bh);
                y += bh + gap; k++;
            }
        }
    }
}
