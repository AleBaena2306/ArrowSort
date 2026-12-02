using System;
using System.Collections.Generic;

namespace ArrowSort.Core
{
    public enum TapResult { Ignored, Blocked, Frozen, Released, Won, Lost }
    public enum PlayState { Playing, Won, Lost }

    // Qué pasó con la arena en un toque, en orden, para que la vista lo anime:
    //   ToPixel: un grano-píxel cae en el cuadro (Source = flecha o hueco de la reserva).
    //   ToReserve: la arena que no cabe entra en un hueco de la reserva.
    //   FromReserve: un hueco se vacía hacia el cuadro (le siguen sus ToPixel).
    public enum SandStepKind { ToPixel, ToReserve, FromReserve }

    public struct SandStep
    {
        public SandStepKind Kind;
        public int Color;
        public int Pixel;        // ToPixel
        public int Units;        // ToReserve / FromReserve
        public int ReserveSlot;  // hueco de la reserva implicado (−1 si viene de la flecha)
    }

    public sealed class ReserveSlot
    {
        public int Color;
        public int Units;
    }

    // Reglas ajustables (las fija el nivel; en Unity salen de un ScriptableObject)
    public sealed class Rules
    {
        public int Hearts;      // choques permitidos por nivel; 0 = sin penalización (prototipo)
        public int Undos = 3;   // deshacer gratuitos por nivel
        public int ExtraSlots = 1;   // «+1 reserva» disponibles (por anuncio)
    }

    // Estado de una partida. Lógica pura: sin Unity, sin tiempo; la vista anima a partir de LastSteps.
    public sealed class GameState
    {
        public readonly LevelData Level;
        public readonly Rules Rules;
        public readonly PictureState Picture;
        public readonly bool[] Alive;
        public readonly List<ReserveSlot> Reserve = new List<ReserveSlot>();
        public readonly List<SandStep> LastSteps = new List<SandStep>();

        public int ReserveCapacity { get; private set; }
        public PlayState State { get; private set; } = PlayState.Playing;
        public int HeartsLeft { get; private set; }
        public int UndosLeft { get; private set; }
        public int ExtraSlotsLeft { get; private set; }
        public int Moves { get; private set; }
        public int Collisions { get; private set; }
        public int ReservePeak { get; private set; }
        public bool LostByHearts { get; private set; }
        public int Exits { get; private set; }                 // flechas que han salido (para el hielo)
        public readonly int[] ExitsByColor = new int[16];      // por color (para los candados)
        public readonly bool[] Revealed;                       // «?» ya descubiertas

        private readonly int[] occ;
        private readonly Stack<Snapshot> history = new Stack<Snapshot>();
        private bool overflow;

        private sealed class Snapshot
        {
            public bool[] Alive, Filled;
            public List<ReserveSlot> Reserve;
            public int Capacity, Exits;
            public int[] ExitsByColor;
        }

        public GameState(LevelData level, Rules rules = null)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Rules = rules ?? new Rules();
            Picture = new PictureState(level.Picture);
            Alive = new bool[level.Arrows.Count];
            Revealed = new bool[level.Arrows.Count];
            for (int i = 0; i < Alive.Length; i++) Alive[i] = true;
            ReserveCapacity = level.ReserveSlots;
            HeartsLeft = Rules.Hearts;
            UndosLeft = Rules.Undos;
            ExtraSlotsLeft = Rules.ExtraSlots;
            occ = new int[level.BoardSize * level.BoardSize];
            RebuildOccupancy();
            UpdateReveals();
        }

        // Cuánto le falta a una flecha para poder moverse por hielo o candado (0 = libre de mecánicas)
        public int IceLeft(int arrow) => Math.Max(0, Level.Arrows[arrow].Ice - Exits);
        public int LockLeft(int arrow) => Math.Max(0, Level.Arrows[arrow].Lock - ExitsByColor[Level.Arrows[arrow].Color]);
        public bool IsFrozen(int arrow) => IceLeft(arrow) > 0 || LockLeft(arrow) > 0;

        // Una «?» se descubre en cuanto tiene el camino libre, y ya no se vuelve a tapar
        private void UpdateReveals()
        {
            for (int i = 0; i < Alive.Length; i++)
                if (!Revealed[i] && (!Level.Arrows[i].Mystery || (Alive[i] && PathLength(i, out int b) >= 0 && b < 0)))
                    Revealed[i] = true;
        }

        public int Size => Level.BoardSize;
        public bool CanUndo => UndosLeft > 0 && history.Count > 0 && State != PlayState.Won && !LostByHearts;

        // Flecha que ocupa la casilla, o −1
        public int ArrowAt(int r, int c) =>
            r < 0 || c < 0 || r >= Size || c >= Size ? -1 : occ[r * Size + c];

        // Casillas que recorre hasta el borde, o hasta la flecha que la bloquea (blocker = su índice, o −1)
        public int PathLength(int arrow, out int blocker)
        {
            var a = Level.Arrows[arrow];
            int r = a.Head.R + Dir.DR[a.Dir], c = a.Head.C + Dir.DC[a.Dir], k = 0;
            while (r >= 0 && c >= 0 && r < Size && c < Size)
            {
                if (occ[r * Size + c] >= 0) { blocker = occ[r * Size + c]; return k; }
                r += Dir.DR[a.Dir]; c += Dir.DC[a.Dir]; k++;
            }
            blocker = -1;
            return k;
        }

        public bool CanExit(int arrow) => Alive[arrow] && !IsFrozen(arrow) && PathLength(arrow, out int b) >= 0 && b < 0;

        public TapResult Tap(int arrow)
        {
            LastSteps.Clear();
            if (State != PlayState.Playing || arrow < 0 || arrow >= Alive.Length || !Alive[arrow]) return TapResult.Ignored;

            if (IsFrozen(arrow)) return TapResult.Frozen;   // hielo o candado: tiembla, sin castigo

            PathLength(arrow, out int blocker);
            if (blocker >= 0)
            {
                Collisions++;
                if (Rules.Hearts > 0)
                {
                    HeartsLeft--;
                    if (HeartsLeft <= 0) { State = PlayState.Lost; LostByHearts = true; return TapResult.Lost; }
                }
                return TapResult.Blocked;
            }

            history.Push(TakeSnapshot());
            Moves++;
            Alive[arrow] = false;
            foreach (var cell in Level.Arrows[arrow].Cells) occ[cell.R * Size + cell.C] = -1;

            var a = Level.Arrows[arrow];
            Exits++;
            ExitsByColor[a.Color]++;
            Revealed[arrow] = true;
            UpdateReveals();
            Pour(a.Color, a.Amount, -1);
            if (overflow) { State = PlayState.Lost; return TapResult.Lost; }

            bool boardEmpty = true;
            foreach (bool alive in Alive) if (alive) { boardEmpty = false; break; }
            if (boardEmpty && Picture.Complete) { State = PlayState.Won; return TapResult.Won; }
            return TapResult.Released;
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            UndosLeft--;
            Restore(history.Pop());
            State = PlayState.Playing;
            return true;
        }

        // «+1 reserva» (anuncio). Si se acaba de perder por reserva llena, deshace ese último movimiento y sigue.
        public bool AddReserveSlot()
        {
            if (ExtraSlotsLeft <= 0 || State == PlayState.Won) return false;
            ExtraSlotsLeft--;
            if (State == PlayState.Lost && !LostByHearts && history.Count > 0) Restore(history.Pop());
            if (State == PlayState.Lost && LostByHearts) { HeartsLeft = 1; LostByHearts = false; }
            State = PlayState.Playing;
            ReserveCapacity++;
            return true;
        }

        // ---------------- Arena ----------------
        private void Pour(int color, int units, int sourceSlot)
        {
            while (units > 0)
            {
                int i = Picture.NextPixel(color);
                if (i < 0) break;
                Picture.Filled[i] = true;
                units--;
                LastSteps.Add(new SandStep { Kind = SandStepKind.ToPixel, Color = color, Pixel = i, ReserveSlot = sourceSlot });
            }
            if (units > 0)
            {
                int slot = Reserve.FindIndex(s => s.Color == color);
                if (slot < 0)
                {
                    if (Reserve.Count >= ReserveCapacity) { overflow = true; return; }
                    Reserve.Add(new ReserveSlot { Color = color });
                    slot = Reserve.Count - 1;
                }
                Reserve[slot].Units += units;
                ReservePeak = Math.Max(ReservePeak, Reserve.Count);
                LastSteps.Add(new SandStep { Kind = SandStepKind.ToReserve, Color = color, Units = units, ReserveSlot = slot });
            }
            Drain();
        }

        // La reserva se vacía sola en cuanto su color tiene sitio (en cascada)
        private void Drain()
        {
            for (int guard = 0; guard < 60; guard++)
            {
                int slot = Reserve.FindIndex(s => Picture.HasFront(s.Color));
                if (slot < 0) return;
                var s0 = Reserve[slot];
                Reserve.RemoveAt(slot);
                LastSteps.Add(new SandStep { Kind = SandStepKind.FromReserve, Color = s0.Color, Units = s0.Units, ReserveSlot = slot });
                Pour(s0.Color, s0.Units, slot);
                if (overflow) return;
            }
        }

        // ---------------- Historial ----------------
        private Snapshot TakeSnapshot() => new Snapshot
        {
            Alive = (bool[])Alive.Clone(),
            Filled = (bool[])Picture.Filled.Clone(),
            Reserve = Reserve.ConvertAll(s => new ReserveSlot { Color = s.Color, Units = s.Units }),
            Capacity = ReserveCapacity,
            Exits = Exits,
            ExitsByColor = (int[])ExitsByColor.Clone(),
        };

        private void Restore(Snapshot s)
        {
            Array.Copy(s.Alive, Alive, Alive.Length);
            Array.Copy(s.Filled, Picture.Filled, Picture.Filled.Length);
            Reserve.Clear();
            Reserve.AddRange(s.Reserve);
            ReserveCapacity = Math.Max(ReserveCapacity, s.Capacity);
            Exits = s.Exits;
            Array.Copy(s.ExitsByColor, ExitsByColor, ExitsByColor.Length);
            overflow = false;
            LastSteps.Clear();
            RebuildOccupancy();
        }

        private void RebuildOccupancy()
        {
            for (int i = 0; i < occ.Length; i++) occ[i] = -1;
            for (int a = 0; a < Alive.Length; a++)
                if (Alive[a]) foreach (var cell in Level.Arrows[a].Cells) occ[cell.R * Size + cell.C] = a;
        }
    }
}
