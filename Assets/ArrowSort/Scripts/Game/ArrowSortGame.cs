using System;
using System.Collections.Generic;
using ArrowSort.Core;
using KovusPride.Publishing;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowSort
{
    // Arrow Sort: el juego entero se monta por código al arrancar (la escena solo tiene la cámara), igual que el
    // prototipo HTML: cuadro arriba, tablero de flechas de arena, reserva y botones abajo.
    // La lógica vive en ArrowSort.Core (GameState); aquí solo hay presentación, animación, sonido y plataforma.
    public partial class ArrowSortGame : MonoBehaviour
    {
        private const string SaveKey = "arrowsort.save.v1";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<ArrowSortGame>() != null) return;
            var go = new GameObject("ArrowSortGame");
            go.AddComponent<ArrowSortGame>();
        }

        private ArrowSortConfig cfg;
        private Sfx sfx;
        private Ads ads;

        private LevelData level;
        private GameState G;
        private float levelStart;
        private bool resultShown;
        private int lastReported;   // evita contar dos veces el final de un nivel

        private void Awake()
        {
            Application.targetFrameRate = 60;
            cfg = ArrowSortConfig.Load();
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Look.Background; }
            sfx = Sfx.Create(transform);
            ads = Ads.Create(transform);
            BuildView();

            StorePlatform.Init();
            StorePlatform.PauseRequested += paused => { if (paused) StorePlatform.GameplayStop(); else if (G != null && G.State == PlayState.Playing) StorePlatform.GameplayStart(); };
            StorePlatform.MuteRequested += muted => Sfx.Muted = muted;
            StorePlatform.InterstitialMinSeconds = 180f;

            int saved = 1;
            int.TryParse(StorePlatform.LoadString(SaveKey, "1"), out saved);
            StartLevel(Mathf.Max(1, saved));
            StorePlatform.GameReady();
        }

        // ---------------- Flujo de niveles ----------------
        private void StartLevel(int number)
        {
            ReportQuitIfPlaying();
            level = LevelGenerator.Generate(number) ?? LevelGenerator.Generate(1);
            level.Number = number;
            G = new GameState(level, new Rules { Hearts = cfg.hearts, Undos = cfg.undosPerLevel, ExtraSlots = cfg.extraSlotsPerLevel });
            levelStart = Time.time;
            resultShown = false;
            lastReported = 0;
            StorePlatform.SaveString(SaveKey, number.ToString());

            ResetFx();
            BuildBoard();
            HideOverlay();
            levelLabel.text = $"Nivel {number} · {level.Picture.Name}";
            hardTag.gameObject.SetActive(level.Hard);
            hint.text = number == 1 ? "Toca una flecha con el camino libre: su arena pinta el cuadro."
                      : number == 2 ? "La arena cae de abajo arriba: solo entra donde su color tiene apoyo."
                      : number == 3 ? "Si no cabe, va a la reserva. ¡Que no se llene!" : "";
            dirtyLayout = true;
            RefreshHud();

            var colors = new HashSet<int>();
            foreach (int c in level.Picture.Colors) if (c >= 0) colors.Add(c);
            Analytics.Log("game_start", ("mode", "level"), ("level_id", number.ToString()));
            Analytics.Log("level_start", ("level", number), ("picture_id", level.Picture.Name), ("board", level.BoardSize),
                          ("colors", colors.Count), ("is_hard", level.Hard));
            if (number <= 3) Analytics.Log("tutorial_step", ("step", number.ToString()), ("seconds", Mathf.RoundToInt(Time.realtimeSinceStartup)));
            StorePlatform.GameplayStart();
        }

        private int Seconds => Mathf.RoundToInt(Time.time - levelStart);

        private float ProgressPct()
        {
            int total = 0, done = 0;
            for (int i = 0; i < level.Picture.Colors.Length; i++)
                if (level.Picture.Colors[i] >= 0) { total++; if (G.Picture.Filled[i]) done++; }
            return total == 0 ? 0 : Mathf.Round(100f * done / total);
        }

        private void ReportQuitIfPlaying()
        {
            if (G == null || lastReported != 0 || G.State == PlayState.Won) return;
            Analytics.Log("game_end", ("mode", "level"), ("level_id", level.Number.ToString()), ("duration_sec", Seconds), ("result", "quit"));
        }

        private void ReportWin()
        {
            if (lastReported == 1) return;
            lastReported = 1;
            Analytics.Log("level_complete", ("level", level.Number), ("duration_sec", Seconds), ("moves", G.Moves),
                          ("collisions", G.Collisions), ("reserve_peak", G.ReservePeak));
            Analytics.Log("game_end", ("mode", "level"), ("level_id", level.Number.ToString()), ("duration_sec", Seconds), ("result", "win"));
        }

        private void ReportFail()
        {
            if (lastReported == 2) return;
            lastReported = 2;
            Analytics.Log("level_fail", ("level", level.Number), ("reason", G.LostByHearts ? "hearts" : "reserve"),
                          ("duration_sec", Seconds), ("progress_pct", ProgressPct()));
            Analytics.Log("game_end", ("mode", "level"), ("level_id", level.Number.ToString()), ("duration_sec", Seconds), ("result", "lose"));
        }

        // ---------------- Acciones del jugador ----------------
        private void OnBoardTap(Vector2 local)
        {
            if (G == null || G.State != PlayState.Playing || overlayOpen || StorePlatform.AdShowing) return;
            int c = Mathf.FloorToInt(local.x / L.cell), r = Mathf.FloorToInt(local.y / L.cell);
            int id = G.ArrowAt(r, c);
            if (id < 0) return;

            var a = level.Arrows[id];
            int path = G.PathLength(id, out int blocker);
            var view = arrowViews[id];
            var result = G.Tap(id);

            if (result == TapResult.Blocked || (result == TapResult.Lost && G.LostByHearts))
            {
                view.Animate(AnimKind.Bump, 0.3f, path + 0.3f);
                sfx.Play(140, 0.15f, Sfx.Wave.Square);
                Haptics.Pulse(40);
                if (result == TapResult.Lost) { lastFailAt = Time.time + 0.6f; }
                RefreshHud();
                return;
            }
            if (result == TapResult.Ignored) return;

            int k = path + 1;
            float dist = k + a.Cells.Length, dur = 0.14f + dist * 0.03f;
            view.Animate(AnimKind.Fly, dur, dist);
            Vector2 head = CellCenter(a.Head.R, a.Head.C);
            var exit = new Vector2(
                Mathf.Clamp(head.x + Dir.DC[a.Dir] * (k - 0.5f) * L.cell, L.bx + 16, L.bx + L.B - 16),
                Mathf.Clamp(head.y + Dir.DR[a.Dir] * (k - 0.5f) * L.cell, L.by + 16, L.by + L.B - 16));
            PlaySteps(exit, dur * 0.45f);
            sfx.Play(380 + a.Color * 45, 0.1f);
            Haptics.Pulse(12);

            if (result == TapResult.Lost) lastFailAt = Time.time + dur + 0.8f;
            else if (result == TapResult.Won) winAt = Mathf.Max(Time.time, LastShowTime()) + 0.7f;
            RefreshHud();
        }

        private float lastFailAt = -1, winAt = -1;

        private void DoUndo()
        {
            if (G == null || !G.Undo()) return;
            lastFailAt = winAt = -1;
            SyncAfterRestore();
            HideOverlay();
            StorePlatform.GameplayStart();
        }

        private void DoExtraSlot()
        {
            if (G == null || G.ExtraSlotsLeft <= 0 || G.State == PlayState.Won || StorePlatform.AdShowing) return;
            void Grant()
            {
                if (!G.AddReserveSlot()) return;
                lastFailAt = -1;
                SyncAfterRestore();
                HideOverlay();
                StorePlatform.GameplayStart();
            }
            // Anuncio bonificado si hay; si la plataforma no tiene anuncios, se da gratis (no se bloquea al jugador)
            if (ads != null && ads.IsReady) ads.ShowRewarded("extra_slot", ok => { if (ok) Grant(); });
            else Grant();
        }

        private void Restart()
        {
            if (G == null) return;
            StartLevel(level.Number);
        }

        private void NextLevel()
        {
            int next = level.Number + 1;
            // Intersticial solo entre niveles, desde el 11 y con el ritmo de StorePlatform (nunca en partida)
            if (level.Number >= 10) StorePlatform.ShowInterstitial("level_complete", () => StartLevel(next));
            else StartLevel(next);
        }

        // ---------------- Bucle ----------------
        private void Update()
        {
            CheckLayout();
            float now = Time.time;
            if (G != null && !resultShown)
            {
                if (G.State == PlayState.Won && winAt > 0 && now >= winAt) { resultShown = true; ShowWin(); }
                else if (G.State == PlayState.Lost && lastFailAt > 0 && now >= lastFailAt) { resultShown = true; ShowLose(); }
            }
            Keys();
            TickFx(now);
        }

        private void Keys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) DoUndo();
            if (kb.rKey.wasPressedThisFrame) Restart();
            if ((kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) && G != null && G.State == PlayState.Won && resultShown) NextLevel();
#if UNITY_EDITOR
            if (kb.nKey.wasPressedThisFrame) StartLevel(level.Number + 1);   // trampa del Editor: saltar nivel
#endif
        }

        private void ShowWin()
        {
            ReportWin();
            StorePlatform.GameplayStop();
            StorePlatform.Happytime();
            sfx.Play(880, 0.3f, Sfx.Wave.Triangle);
            Haptics.Pulse(60);
            ShowOverlay($"¡{level.Picture.Name} terminado!",
                $"Nivel {level.Number} · {Seconds} s · {G.Moves} toques · {G.Collisions} choques",
                ("Siguiente cuadro", (Action)NextLevel, true));
        }

        private void ShowLose()
        {
            ReportFail();
            StorePlatform.GameplayStop();
            var buttons = new List<(string, Action, bool)>();
            if (G.ExtraSlotsLeft > 0) buttons.Add((G.LostByHearts ? "+1 corazón y seguir (anuncio)" : "+1 reserva y seguir (anuncio)", (Action)DoExtraSlot, true));
            if (G.CanUndo) buttons.Add(("Deshacer último movimiento", (Action)DoUndo, false));
            buttons.Add(("Reintentar", (Action)Restart, false));
            ShowOverlay(G.LostByHearts ? "¡Sin corazones!" : "¡Reserva llena!",
                G.LostByHearts ? "Demasiados choques: mira el camino antes de tocar." : "Esa arena no tenía dónde caer.",
                buttons.ToArray());
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && G != null) StorePlatform.SaveString(SaveKey, level.Number.ToString());
        }
    }

    // Toques sobre el tablero (ratón y pantalla táctil, por el EventSystem)
    public class BoardInput : MonoBehaviour, IPointerDownHandler
    {
        public Action<Vector2> OnTap;   // coordenadas locales de página (0,0 arriba a la izquierda)
        public void OnPointerDown(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p)) return;
            var size = rt.rect.size;
            OnTap?.Invoke(new Vector2(p.x + size.x * rt.pivot.x, size.y * (1 - rt.pivot.y) - p.y));
        }
    }
}
