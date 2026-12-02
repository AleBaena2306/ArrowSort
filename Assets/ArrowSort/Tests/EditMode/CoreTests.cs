using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace ArrowSort.Core.Tests
{
    // Window > General > Test Runner > EditMode > Run All
    public class CoreTests
    {
        // Niveles 1–16 generados por el prototipo HTML (Node, 02/12/2026): tamaño, flechas, intento y huella MD5 de
        // todas las flechas (casillas|dirección|color|carga). Si el port C# es fiel, coinciden exactamente.
        private static readonly (int level, int size, int count, int attempt, string md5)[] Prototype =
        {
            (1, 5, 5, 0, "e6320320"), (2, 6, 8, 0, "d473f86c"), (3, 6, 11, 0, "d9d0f125"), (4, 7, 12, 0, "1d15edd2"),
            (5, 8, 18, 0, "aac1015b"), (6, 6, 11, 0, "5c9fa5cf"), (7, 7, 15, 0, "912f0a6e"), (8, 8, 19, 0, "8b6b701e"),
            (9, 6, 8, 0, "f73ea678"), (10, 6, 11, 0, "d1af4b6e"), (11, 7, 13, 0, "6da3b787"), (12, 7, 15, 0, "b7015fdb"),
            (13, 9, 25, 0, "742f35d3"), (14, 7, 14, 0, "604dc973"), (15, 8, 22, 0, "2e87efd7"), (16, 9, 23, 0, "4bc08512"),
        };

        private static string Signature(LevelData l) =>
            string.Join(" ", l.Arrows.Select(a => string.Join(";", a.Cells.Select(c => c.ToString())) + $"|{a.Dir}|{a.Color}|{a.Amount}"));

        private static string Md5(string s)
        {
            using (var md5 = MD5.Create())
                return string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes(s)).Select(b => b.ToString("x2"))).Substring(0, 8);
        }

        [Test]
        public void Level1_MatchesPrototypeExactly()
        {
            var l = LevelGenerator.Generate(1);
            Assert.AreEqual("4,0;4,1|1|0|3 4,3;4,4|1|5|3 4,2;3,2|0|0|7 1,1;1,2|1|0|8 1,3|0|0|6", Signature(l));
        }

        [Test]
        public void Levels1To16_MatchPrototype()
        {
            foreach (var p in Prototype)
            {
                var l = LevelGenerator.Generate(p.level);
                Assert.AreEqual(p.size, l.BoardSize, $"Nivel {p.level}: tamaño");
                Assert.AreEqual(p.count, l.Arrows.Count, $"Nivel {p.level}: flechas");
                Assert.AreEqual(p.attempt, l.Attempt, $"Nivel {p.level}: intento");
                Assert.AreEqual(p.md5, Md5(Signature(l)), $"Nivel {p.level}: flechas distintas al prototipo");
            }
        }

        [Test]
        public void GuaranteedSolution_WinsWithoutReserve([Values(1, 2, 3, 5, 10, 13, 25, 40, 60, 100)] int level)
        {
            var l = LevelGenerator.Generate(level);
            var g = new GameState(l);
            for (int i = l.Arrows.Count - 1; i >= 0; i--)
            {
                Assert.IsTrue(g.CanExit(i), $"Nivel {level}: la flecha {i} debería tener el camino libre");
                var r = g.Tap(i);
                Assert.AreNotEqual(TapResult.Lost, r);
                Assert.AreEqual(0, g.Reserve.Count, "Con el orden de la solución la reserva no se usa");
            }
            Assert.AreEqual(PlayState.Won, g.State);
            Assert.IsTrue(g.Picture.Complete);
        }

        [Test]
        public void ArenaTotal_EqualsPaintedPixels([Values(1, 7, 20, 33)] int level)
        {
            var l = LevelGenerator.Generate(level);
            Assert.AreEqual(l.Picture.PaintedCount, l.Arrows.Sum(a => a.Amount));
        }

        [Test]
        public void Gravity_FillsBottomRowFirst_CenterFirst()
        {
            var pic = new PictureState(new PictureDef("t", "rrr", "rrr"));
            Assert.AreEqual(4, pic.NextPixel(0));       // fila de abajo, columna central
            pic.Filled[4] = true;
            Assert.AreEqual(3, pic.NextPixel(0));       // empate: la de la izquierda
            Assert.IsTrue(pic.IsFront(1));              // arriba del píxel pintado: ya tiene apoyo
            Assert.IsFalse(pic.IsFront(0));             // arriba de uno vacío: sin apoyo
            Assert.AreEqual(-1, pic.NextPixel(1));      // color que no existe
        }

        [Test]
        public void BlockedArrow_Bounces_AndCostsHeartWhenEnabled()
        {
            var l = LevelGenerator.Generate(2);
            var g = new GameState(l, new Rules { Hearts = 3 });
            int blocked = Enumerable.Range(0, l.Arrows.Count).First(i => !g.CanExit(i));
            Assert.AreEqual(TapResult.Blocked, g.Tap(blocked));
            Assert.AreEqual(2, g.HeartsLeft);
            Assert.AreEqual(TapResult.Blocked, g.Tap(blocked));
            Assert.AreEqual(TapResult.Lost, g.Tap(blocked));
            Assert.IsTrue(g.LostByHearts);
            Assert.IsTrue(g.AddReserveSlot(), "El «+1» también rescata de los corazones");
            Assert.AreEqual(PlayState.Playing, g.State);
        }

        [Test]
        public void WrongOrder_UsesReserve_AndUndoRestores()
        {
            var l = LevelGenerator.Generate(3);
            var g = new GameState(l);
            // Busca una flecha libre que no sea la primera de la solución y cuya arena no quepa entera
            for (int i = 0; i < l.Arrows.Count - 1; i++)
            {
                if (!g.CanExit(i)) continue;
                g.Tap(i);
                if (g.Reserve.Count > 0)
                {
                    Assert.IsTrue(g.Undo());
                    Assert.AreEqual(0, g.Reserve.Count);
                    Assert.IsTrue(g.Alive[i]);
                    return;
                }
                g.Undo();
            }
            Assert.Inconclusive("En este nivel ninguna flecha libre manda arena a la reserva");
        }

        [Test]
        public void FullReserve_Loses_AndExtraSlotRescues()
        {
            // Cuadro de 5 colores apilados: sacar primero los de arriba llena una reserva de 2
            var pic = new PictureDef("pila", "o", "p", "y", "g", "b", "r");
            var arrows = new System.Collections.Generic.List<ArrowDef>();
            for (int i = 0; i < 6; i++)
                arrows.Add(new ArrowDef(new[] { new Cell(i, 0) }, 3) { Amount = 1 });
            // Flecha i en la fila i apuntando a la izquierda: todas libres. Colores de arriba abajo: o p y g b r
            string colors = "opygbr";
            for (int i = 0; i < 6; i++) arrows[i].Color = PictureDef.ColorChars.IndexOf(colors[i]);
            var level = new LevelData { Number = 99, BoardSize = 6, ReserveSlots = 2, Picture = pic, Arrows = arrows };
            var g = new GameState(level);
            Assert.AreEqual(TapResult.Released, g.Tap(0));   // naranja → reserva (1/2)
            Assert.AreEqual(TapResult.Released, g.Tap(1));   // morado → reserva (2/2)
            Assert.AreEqual(TapResult.Lost, g.Tap(2));       // amarillo → no hay hueco
            Assert.IsTrue(g.AddReserveSlot());
            Assert.AreEqual(3, g.ReserveCapacity);
            Assert.IsTrue(g.Alive[2], "El «+1 reserva» deshace el movimiento que hizo perder");
            g.Tap(5); g.Tap(4); g.Tap(3);                    // rojo, azul, verde: la reserva se vacía en cascada
            Assert.AreEqual(TapResult.Won, g.Tap(2));
        }

        [Test]
        public void Mechanics_AppearOnSchedule_AndKeepSolution([Values(12, 18, 32, 40, 50, 75, 100)] int level)
        {
            var l = LevelGenerator.Generate(level);
            var p = LevelGenerator.ParamsFor(level);
            Assert.AreEqual(p.MysteryCount > 0, l.Arrows.Any(a => a.Mystery), "«?»");
            if (p.IceCount > 0) Assert.IsTrue(l.Arrows.Any(a => a.Ice > 0), "hielo");
            var g = new GameState(l);
            // Antes de que salga nada, toda flecha con hielo está congelada
            int frozen = Enumerable.Range(0, l.Arrows.Count).FirstOrDefault(i => l.Arrows[i].Ice > 0);
            if (l.Arrows[frozen].Ice > 0) Assert.AreEqual(TapResult.Frozen, g.Tap(frozen));
            for (int i = l.Arrows.Count - 1; i >= 0; i--)
            {
                Assert.IsTrue(g.CanExit(i), $"Nivel {level}: la flecha {i} (hielo {l.Arrows[i].Ice}, candado {l.Arrows[i].Lock}) debería poder salir");
                Assert.AreNotEqual(TapResult.Lost, g.Tap(i));
            }
            Assert.AreEqual(PlayState.Won, g.State);
        }
    }
}
