using System.Collections.Generic;

namespace ArrowSort.Core
{
    public struct Cell
    {
        public int R, C;
        public Cell(int r, int c) { R = r; C = c; }
        public override string ToString() => R + "," + C;
    }

    public static class Dir
    {
        // Arriba, derecha, abajo, izquierda (fila, columna): el mismo orden que DIRS del prototipo
        public static readonly int[] DR = { -1, 0, 1, 0 };
        public static readonly int[] DC = { 0, 1, 0, -1 };
    }

    // Una flecha: casillas de la cola a la punta, dirección (0..3), color y cantidad de arena (píxeles)
    public sealed class ArrowDef
    {
        public readonly Cell[] Cells;
        public readonly int Dir;
        public int Color;
        public int Amount;

        public ArrowDef(Cell[] cells, int dir) { Cells = cells; Dir = dir; }

        public Cell Head => Cells[Cells.Length - 1];
        public Cell Tail => Cells[0];
    }

    public sealed class LevelData
    {
        public int Number;
        public int BoardSize;
        public bool Hard;
        public int ReserveSlots;
        public PictureDef Picture;
        public List<ArrowDef> Arrows;   // en orden de colocación: la solución garantizada es sacarlas al revés
        public int Attempt;             // intento del generador que dio el nivel (para depurar)
    }
}
