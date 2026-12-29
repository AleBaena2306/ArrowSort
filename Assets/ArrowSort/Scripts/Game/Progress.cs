using System;
using KovusPride.Publishing;
using UnityEngine;

namespace ArrowSort
{
    // Progreso guardado del jugador: nivel, monedas, vidas, potenciadores y compras.
    // Se guarda como JSON con StorePlatform (PlayerPrefs, o el SDK del portal si lo tiene).
    // Números del modelo de Sand Loop (verificar con la grabación del juego): 5 vidas, 30 min por vida,
    // 50 monedas por nivel, potenciadores a 900 monedas, anuncio ×3 en la recompensa.
    [Serializable]
    public class Progress
    {
        public const string Key = "arrowsort.save.v1";
        public const int MaxLives = 5;
        public const int LifeMinutes = 30;
        public const int BoosterPrice = 900;
        public const int RefillPrice = 900;
        public const int StartCoins = 300;

        public int level = 1;
        public int coins = StartCoins;
        public int lives = MaxLives;
        public long nextLifeAtTicks;          // UTC: cuándo se recupera la próxima vida (0 = llenas)
        public long infiniteLivesUntilTicks;  // UTC: vidas infinitas hasta (compras)
        public int undoBoosters;
        public int slotBoosters;
        public bool noAds;
        public bool undoGifted, slotGifted;   // ya se regalaron los de desbloqueo

        public static Progress Load()
        {
            string json = StorePlatform.LoadString(Key, "");
            Progress p = null;
            // Partidas antiguas (antes del 02/12/2026) guardaban solo el número de nivel
            if (int.TryParse(json, out int oldLevel)) p = new Progress { level = Mathf.Max(1, oldLevel) };
            else if (!string.IsNullOrEmpty(json))
            {
                try { p = JsonUtility.FromJson<Progress>(json); } catch (Exception e) { Debug.LogWarning("[Progress] " + e.Message); }
            }
            p = p ?? new Progress();
            p.Tick();
            return p;
        }

        public void Save() => StorePlatform.SaveString(Key, JsonUtility.ToJson(this));

        private static DateTime Now => DateTime.UtcNow;

        public bool InfiniteLives => infiniteLivesUntilTicks > Now.Ticks;
        public bool HasLife => InfiniteLives || lives > 0;

        // Recupera las vidas que tocan por tiempo
        public void Tick()
        {
            if (lives >= MaxLives) { nextLifeAtTicks = 0; return; }
            if (nextLifeAtTicks == 0) nextLifeAtTicks = Now.AddMinutes(LifeMinutes).Ticks;
            while (lives < MaxLives && Now.Ticks >= nextLifeAtTicks)
            {
                lives++;
                nextLifeAtTicks = lives >= MaxLives ? 0 : new DateTime(nextLifeAtTicks, DateTimeKind.Utc).AddMinutes(LifeMinutes).Ticks;
            }
        }

        public TimeSpan TimeToNextLife => nextLifeAtTicks == 0 ? TimeSpan.Zero : new DateTime(nextLifeAtTicks, DateTimeKind.Utc) - Now;
        public TimeSpan InfiniteLeft => InfiniteLives ? new DateTime(infiniteLivesUntilTicks, DateTimeKind.Utc) - Now : TimeSpan.Zero;

        public void LoseLife()
        {
            if (InfiniteLives) return;
            lives = Mathf.Max(0, lives - 1);
            if (lives < MaxLives && nextLifeAtTicks == 0) nextLifeAtTicks = Now.AddMinutes(LifeMinutes).Ticks;
            Save();
        }

        public void AddLives(int n)
        {
            lives = Mathf.Min(MaxLives, lives + n);
            if (lives >= MaxLives) nextLifeAtTicks = 0;
            Save();
        }

        public void AddInfiniteLives(TimeSpan span)
        {
            var from = InfiniteLives ? new DateTime(infiniteLivesUntilTicks, DateTimeKind.Utc) : Now;
            infiniteLivesUntilTicks = from.Add(span).Ticks;
            Save();
        }

        public bool Spend(int amount)
        {
            if (coins < amount) return false;
            coins -= amount;
            Save();
            return true;
        }

        public static string Clock(TimeSpan t)
        {
            if (t.TotalSeconds < 0) t = TimeSpan.Zero;
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
        }
    }

    // Catálogo de compras. Precios = los de Sand Loop en la App Store de EE. UU. (02/12/2026); contenidos propios.
    // En la web no se venden (no hay pasarela): la tienda muestra solo las monedas gratis por anuncio.
    public static class Catalog
    {
        public sealed class Product
        {
            public string Id, Name, Price, Description;
            public int Coins, Undo, Slots;
            public int InfiniteHours;
            public bool NoAds;
        }

        public static readonly Product[] All =
        {
            new Product { Id = "arrowsort.coins1", Name = "Bolsa de monedas", Price = "1,99 $", Coins = 1000, Description = "1.000 monedas" },
            new Product { Id = "arrowsort.happyhour", Name = "Happy Hour", Price = "3,99 $", Coins = 1500, InfiniteHours = 1, Description = "1.500 monedas + 1 h de vidas infinitas" },
            new Product { Id = "arrowsort.special", Name = "Oferta especial", Price = "4,99 $", Coins = 2000, Undo = 2, Slots = 2, InfiniteHours = 2, Description = "2.000 monedas, 2 deshacer, 2 +1 reserva, 2 h de vidas infinitas" },
            new Product { Id = "arrowsort.noads", Name = "Sin anuncios", Price = "5,99 $", NoAds = true, Coins = 500, Description = "Sin intersticiales para siempre + 500 monedas" },
            new Product { Id = "arrowsort.coins2", Name = "Cofre de monedas", Price = "7,99 $", Coins = 5000, Description = "5.000 monedas" },
            new Product { Id = "arrowsort.essentials", Name = "Esenciales del pintor", Price = "9,99 $", NoAds = true, Coins = 3000, Undo = 3, Slots = 3, Description = "Sin anuncios, 3.000 monedas y 3 de cada potenciador" },
            new Product { Id = "arrowsort.coins3", Name = "Tesoro de monedas", Price = "14,99 $", Coins = 10000, Description = "10.000 monedas" },
            new Product { Id = "arrowsort.gift", Name = "Regalo del museo", Price = "19,99 $", Coins = 12000, Undo = 5, Slots = 5, InfiniteHours = 24, Description = "12.000 monedas, 5 de cada potenciador y 24 h de vidas infinitas" },
        };

        public static string Name(Product p) { var s = Loc.T(p.Id); int i = s.IndexOf('|'); return i < 0 ? p.Name : s.Substring(0, i); }
        public static string Description(Product p) { var s = Loc.T(p.Id); int i = s.IndexOf('|'); return i < 0 ? p.Description : s.Substring(i + 1); }

        public static void Grant(Progress p, Product product)
        {
            p.coins += product.Coins;
            p.undoBoosters += product.Undo;
            p.slotBoosters += product.Slots;
            if (product.NoAds) p.noAds = true;
            if (product.InfiniteHours > 0) p.AddInfiniteLives(TimeSpan.FromHours(product.InfiniteHours));
            p.Save();
        }

        // Compras con dinero real: solo en el Editor (simuladas) hasta integrar Unity Purchasing en Android
        public static bool PurchasesAvailable => Application.isEditor;
    }
}
