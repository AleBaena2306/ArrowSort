using System;
using System.Collections.Generic;
using ArrowSort.Core;
using KovusPride.Publishing;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowSort
{
    // Arrow Sort: el juego entero se monta por código al arrancar (la escena solo tiene la cámara).
    // Flujo y economía con el modelo de Sand Loop (GDD y proyectos/arrow-sort.md):
    //   · 5 vidas; se pierde una al rendirse o reiniciar; una vida cada 30 min; sin vidas no se juega
    //   · 50 monedas por nivel (100 difícil, 150 muy difícil), ×3 con anuncio bonificado
    //   · Potenciadores a 900 monedas: Deshacer (desde el nivel 4) y +1 reserva (desde el 8), con regalo al desbloquear
    //   · Al fallar: seguir con +1 reserva (potenciador, 900 monedas o anuncio) o rendirse
    //   · Intersticial tras ganar y tras rendirse, desde el nivel 5 y con el ritmo de StorePlatform; «Sin anuncios» los quita
    // La lógica del puzle vive en ArrowSort.Core (GameState); aquí hay presentación, flujo, economía y plataforma.
    public partial class ArrowSortGame : MonoBehaviour
    {
        public const int UndoUnlockLevel = 4, SlotUnlockLevel = 8, FirstInterstitialLevel = 5;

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
        private Progress prog;

        private LevelData level;
        private GameState G;
        private float levelStart;
        private bool resultShown;
        private int lastReported;       // 1 = ganado, 2 = fallado (evita contar dos veces)
        private bool freeContinueUsed;  // el «seguir gratis con anuncio» es una vez por nivel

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
            StorePlatform.PauseRequested += paused => { if (paused) StorePlatform.GameplayStop(); else if (G != null && G.State == PlayState.Playing && !overlayOpen) StorePlatform.GameplayStart(); };
            StorePlatform.MuteRequested += muted => sfx.SetMuted(muted);
            StorePlatform.InterstitialMinSeconds = 60f;
            StorePlatform.FirstInterstitialSeconds = 60f;

            sfx.StartMusic();
            prog = Progress.Load();
            LoadLevel(Mathf.Max(1, prog.level));
            if (!prog.HasLife) ShowNoLives();
            StorePlatform.GameReady();
        }

        // ---------------- Flujo de niveles ----------------
        // Intenta empezar un nivel: sin vidas, muestra la ventana de vidas
        private void TryStartLevel(int number)
        {
            prog.Tick();
            if (!prog.HasLife) { ShowNoLives(); return; }
            LoadLevel(number);
        }

        private void LoadLevel(int number)
        {
            ReportQuitIfPlaying();
            level = LevelGenerator.Generate(number) ?? LevelGenerator.Generate(1);
            level.Number = number;
            G = new GameState(level, new Rules { Hearts = cfg.hearts, Undos = 9999, ExtraSlots = 9999 });
            levelStart = Time.time;
            resultShown = false;
            lastReported = 0;
            freeContinueUsed = false;
            noLivesOpen = shopOpen = false;
            prog.level = number;
            GiftUnlockedBoosters();
            prog.Save();

            ResetFx();
            BuildBoard();
            HideOverlay();
            hardTag.gameObject.SetActive(level.Hard);
            hardTagText.text = Loc.T(level.SuperHard ? "super_hard" : "hard");
            restartBtn.Label.text = Loc.T("restart");
            footer.text = Loc.T("footer");
            hint.text = number == 1 || number == 2 || number == 3 || number == 12 || number == 18 || number == 32 ? Loc.T("hint" + number) : "";
            dirtyLayout = true;
            RefreshHud();

            var colors = new HashSet<int>();
            foreach (int c in level.Picture.Colors) if (c >= 0) colors.Add(c);
            Analytics.Log("game_start", ("mode", "level"), ("level_id", number.ToString()));
            Analytics.Log("level_start", ("level", number), ("picture_id", level.Picture.Name), ("board", level.BoardSize),
                          ("colors", colors.Count), ("is_hard", level.Hard), ("lives", prog.lives), ("coins", prog.coins));
            if (number <= 3) Analytics.Log("tutorial_step", ("step", number.ToString()), ("seconds", Mathf.RoundToInt(Time.realtimeSinceStartup)));
            StorePlatform.GameplayStart();
        }

        // Al desbloquear un potenciador se regalan 2 (como los potenciadores gratis de los primeros niveles)
        private void GiftUnlockedBoosters()
        {
            if (!prog.undoGifted && prog.level >= UndoUnlockLevel) { prog.undoGifted = true; prog.undoBoosters += 2; }
            if (!prog.slotGifted && prog.level >= SlotUnlockLevel) { prog.slotGifted = true; prog.slotBoosters += 2; }
        }

        private int Seconds => Mathf.RoundToInt(Time.time - levelStart);

        private float ProgressPct()
        {
            int total = 0, done = 0;
            for (int i = 0; i < level.Picture.Colors.Length; i++)
                if (level.Picture.Colors[i] >= 0) { total++; if (G.Picture.Filled[i]) done++; }
            return total == 0 ? 0 : Mathf.Round(100f * done / total);
        }

        private int Reward => level.SuperHard ? 150 : level.Hard ? 100 : 50;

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

        // ---------------- Toques en el tablero ----------------
        private float lastFailAt = -1, winAt = -1;

        private void OnBoardTap(Vector2 local)
        {
            if (G == null || G.State != PlayState.Playing || overlayOpen || StorePlatform.AdShowing) return;
            int c = Mathf.FloorToInt(local.x / L.cell), r = Mathf.FloorToInt(local.y / L.cell);
            int id = G.ArrowAt(r, c);
            if (id < 0) return;

            var a = level.Arrows[id];
            int path = G.PathLength(id, out _);
            var view = arrowViews[id];
            var result = G.Tap(id);

            if (result == TapResult.Frozen)
            {
                view.Animate(AnimKind.Shake, 0.35f, 0.08f);
                sfx.Clip("impactWood_light_000", 0.7f);
                Haptics.Pulse(20);
                return;
            }
            if (result == TapResult.Blocked || (result == TapResult.Lost && G.LostByHearts))
            {
                view.Animate(AnimKind.Bump, 0.3f, path + 0.3f);
                sfx.Clip("impactSoft_medium_000", 0.9f);
                Haptics.Pulse(40);
                if (result == TapResult.Lost) lastFailAt = Time.time + 0.6f;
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
            sfx.Clip("drop_002", 0.7f, 0.9f + a.Color * 0.06f);
            Haptics.Pulse(12);

            if (result == TapResult.Lost) lastFailAt = Time.time + dur + 0.8f;
            else if (result == TapResult.Won) winAt = Mathf.Max(Time.time, LastShowTime()) + 0.7f;
            RefreshHud();
        }

        // ---------------- Idioma ----------------
        private void ToggleLanguage()
        {
            Loc.Lang = (Loc.Lang + 1) % Loc.Languages.Length;
            Analytics.Log("language_change", ("lang", Loc.Code));
            if (level == null) return;
            int n = level.Number;
            hint.text = n == 1 || n == 2 || n == 3 || n == 12 || n == 18 || n == 32 ? Loc.T("hint" + n) : "";
            hardTagText.text = Loc.T(level.SuperHard ? "super_hard" : "hard");
            restartBtn.Label.text = Loc.T("restart");
            footer.text = Loc.T("footer");
            RefreshHud();
        }

        // ---------------- Potenciadores ----------------
        private void UseUndo()
        {
            if (G == null || level.Number < UndoUnlockLevel || !G.CanUndo || StorePlatform.AdShowing) return;
            if (prog.undoBoosters > 0) prog.undoBoosters--;
            else if (!prog.Spend(Progress.BoosterPrice)) { ShowShop(); return; }
            G.Undo();
            prog.Save();
            Analytics.Log("booster_use", ("level", level.Number), ("booster", "undo"));
            AfterRescue();
        }

        private void UseSlot()
        {
            if (G == null || level.Number < SlotUnlockLevel || G.State == PlayState.Won || StorePlatform.AdShowing) return;
            if (prog.slotBoosters > 0) prog.slotBoosters--;
            else if (!prog.Spend(Progress.BoosterPrice)) { ShowShop(); return; }
            G.AddReserveSlot();
            prog.Save();
            Analytics.Log("booster_use", ("level", level.Number), ("booster", "extra_slot"));
            AfterRescue();
        }

        private void AfterRescue()
        {
            lastFailAt = winAt = -1;
            lastReported = 0;
            SyncAfterRestore();
            HideOverlay();
            StorePlatform.GameplayStart();
        }

        // ---------------- Bucle ----------------
        private float nextSecond;

        private void Update()
        {
            CheckLayout();
            float now = Time.time;
            if (G != null && !resultShown)
            {
                if (G.State == PlayState.Won && winAt > 0 && now >= winAt) { resultShown = true; ShowWin(); }
                else if (G.State == PlayState.Lost && lastFailAt > 0 && now >= lastFailAt) { resultShown = true; ShowFail(); }
            }
            if (Time.unscaledTime >= nextSecond)
            {
                nextSecond = Time.unscaledTime + 0.5f;
                prog?.Tick();
                RefreshHud();
                RefreshOverlayBody();
            }
            Keys();
            TickFx(now);
        }

        private void Keys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || overlayOpen) return;
            if (kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) UseUndo();
            if (kb.rKey.wasPressedThisFrame) AskRestart();
#if UNITY_EDITOR
            if (kb.nKey.wasPressedThisFrame) LoadLevel(level.Number + 1);   // trampas del Editor: saltar nivel,
            if (kb.cKey.wasPressedThisFrame) { prog.coins += 1000; prog.Save(); }   // +1.000 monedas,
            if (kb.lKey.wasPressedThisFrame) { prog.lives = 0; prog.nextLifeAtTicks = 0; prog.Tick(); prog.Save(); }   // quitar vidas
#endif
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) prog?.Save();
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
