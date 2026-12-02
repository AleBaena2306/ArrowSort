namespace ArrowSort.Core
{
    // Mulberry32: el mismo generador que el prototipo HTML (mul), bit a bit. Con la misma semilla da la misma
    // secuencia, así que el nivel N de Unity es idéntico al nivel N del prototipo.
    public sealed class Rng
    {
        private int a;

        public Rng(int seed) { a = seed; }

        public double Next()
        {
            unchecked
            {
                a = a + 0x6D2B79F5;
                int t = Imul(a ^ (int)((uint)a >> 15), 1 | a);
                t = (t + Imul(t ^ (int)((uint)t >> 7), 61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        }

        // Entero en [0, n)
        public int Range(int n) => (int)System.Math.Floor(Next() * n);

        private static int Imul(int x, int y) { unchecked { return x * y; } }
    }
}
