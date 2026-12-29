using System.Collections.Generic;
using UnityEngine;

namespace ArrowSort
{
    // Textos del juego en inglés (por defecto) y español. Loc.T("clave", args) usa string.Format.
    // El idioma se guarda en PlayerPrefs («arrowsort.lang») y se cambia con el botón del pie.
    public static class Loc
    {
        public static readonly string[] Languages = { "en", "es" };
        private const string Key = "arrowsort.lang";
        private static int lang = -1;

        public static int Lang
        {
            get { if (lang < 0) lang = Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Languages.Length - 1); return lang; }
            set { lang = Mathf.Clamp(value, 0, Languages.Length - 1); PlayerPrefs.SetInt(Key, lang); PlayerPrefs.Save(); }
        }

        public static string Code => Languages[Lang];

        public static string T(string key, params object[] args)
        {
            if (!Table.TryGetValue(key, out var row)) return key;
            string s = row[Lang];
            return args.Length == 0 ? s : string.Format(s, args);
        }

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // HUD
            ["lives"] = new[] { "Lives {0}", "Vidas {0}" },
            ["lives_timer"] = new[] { "Lives {0} · {1}", "Vidas {0} · {1}" },
            ["lives_infinite"] = new[] { "Unlimited · {0}", "Infinitas · {0}" },
            ["coins_pill"] = new[] { "{0} coins  +", "{0} monedas  +" },
            ["level"] = new[] { "Level {0}", "Nivel {0}" },
            ["hard"] = new[] { "Hard", "Difícil" },
            ["super_hard"] = new[] { "Super hard", "Muy difícil" },
            ["reserve"] = new[] { "Reserve {0}/{1}", "Reserva {0}/{1}" },
            ["undo"] = new[] { "Undo", "Deshacer" },
            ["slot"] = new[] { "+1 slot", "+1 reserva" },
            ["restart"] = new[] { "Restart", "Reiniciar" },
            ["unlock_at"] = new[] { "{0}\nlevel {1}", "{0}\nnivel {1}" },
            ["footer"] = new[] { "Kovu's Pride · Español", "Kovu's Pride · English" },
            // Pistas
            ["hint1"] = new[] { "Tap an arrow with a clear path: its sand paints the picture.", "Toca una flecha con el camino libre: su arena pinta el cuadro." },
            ["hint2"] = new[] { "Sand falls from the bottom up: it only lands where its colour has support.", "La arena cae de abajo arriba: solo entra donde su color tiene apoyo." },
            ["hint3"] = new[] { "Sand with nowhere to land waits in the reserve. Don't let it fill up!", "Si no cabe, va a la reserva. ¡Que no se llene!" },
            ["hint12"] = new[] { "“?” arrows show their colour once their path is clear.", "Las flechas «?» muestran su color cuando tienen el camino libre." },
            ["hint18"] = new[] { "Ice breaks after as many arrows leave as its number shows.", "El hielo se rompe cuando salen tantas flechas como marca." },
            ["hint32"] = new[] { "A lock opens after as many arrows of its colour leave as its number shows.", "El candado se abre cuando salen tantas flechas de su color como marca." },
            // Victoria
            ["win_title"] = new[] { "{0} complete!", "¡{0} terminado!" },
            ["win_body"] = new[] { "Level {0} complete · +{1} coins", "Nivel {0} completado · +{1} monedas" },
            ["collect"] = new[] { "Collect {0}", "Recoger {0}" },
            ["collect_x3"] = new[] { "Collect ×3 · {0} (ad)", "Recoger ×3 · {0} (anuncio)" },
            // Fallo
            ["fail_reserve"] = new[] { "Reserve full!", "¡Reserva llena!" },
            ["fail_hearts"] = new[] { "Out of hearts!", "¡Sin corazones!" },
            ["fail_body"] = new[] { "That sand had nowhere to land.\nGive up and you lose a life ({0}).", "Esa arena no tenía dónde caer.\nSi te rindes, pierdes una vida ({0})." },
            ["continue_booster"] = new[] { "Continue with +1 slot ({0})", "Seguir con +1 reserva ({0})" },
            ["continue_coins"] = new[] { "Continue with +1 slot · {0} coins", "Seguir con +1 reserva · {0} monedas" },
            ["continue_ad"] = new[] { "Continue free (ad)", "Seguir gratis (anuncio)" },
            ["give_up"] = new[] { "Give up", "Rendirse" },
            ["retry_body"] = new[] { "You have {0} left.", "Te quedan {0}." },
            ["retry"] = new[] { "Try again", "Reintentar" },
            ["restart_title"] = new[] { "Restart the level?", "¿Reiniciar el nivel?" },
            ["restart_body"] = new[] { "You will lose a life ({0}).", "Perderás una vida ({0})." },
            ["keep_playing"] = new[] { "Keep playing", "Seguir jugando" },
            // Vidas
            ["no_lives"] = new[] { "Out of lives", "Sin vidas" },
            ["life_ready"] = new[] { "You have a life!", "¡Ya tienes una vida!" },
            ["next_life"] = new[] { "Next life in {0}", "Siguiente vida en {0}" },
            ["life_ad"] = new[] { "+1 life (ad)", "+1 vida (anuncio)" },
            ["refill"] = new[] { "Refill lives · {0} coins", "Llenar vidas · {0} monedas" },
            ["lives_n"] = new[] { "{0} lives", "{0} vidas" },
            ["lives_1"] = new[] { "1 life", "1 vida" },
            ["lives_inf"] = new[] { "unlimited lives", "vidas infinitas" },
            // Tienda
            ["shop"] = new[] { "Shop", "Tienda" },
            ["free_coins"] = new[] { "Free coins · +100 (ad)", "Monedas gratis · +100 (anuncio)" },
            ["close"] = new[] { "Close", "Cerrar" },
            ["shop_body"] = new[] { "You have {0} coins · {1}", "Tienes {0} monedas · {1}" },
            ["shop_editor"] = new[] { "Purchases are simulated in the Editor.", "Compras simuladas en el Editor." },
            ["shop_soon"] = new[] { "Purchases arrive with the Android version.", "Las compras llegarán con la versión de Android." },
            // Cuadros de prueba
            ["Corazón"] = new[] { "Heart", "Corazón" },
            ["Helado"] = new[] { "Ice cream", "Helado" },
            ["Pez"] = new[] { "Fish", "Pez" },
            ["Flor"] = new[] { "Flower", "Flor" },
            ["Casa"] = new[] { "House", "Casa" },
            ["Árbol"] = new[] { "Tree", "Árbol" },
            ["Gato"] = new[] { "Cat", "Gato" },
            ["Cohete"] = new[] { "Rocket", "Cohete" },
            // Productos
            ["arrowsort.coins1"] = new[] { "Bag of coins|1,000 coins", "Bolsa de monedas|1.000 monedas" },
            ["arrowsort.happyhour"] = new[] { "Happy Hour|1,500 coins + 1 h of unlimited lives", "Happy Hour|1.500 monedas + 1 h de vidas infinitas" },
            ["arrowsort.special"] = new[] { "Special offer|2,000 coins, 2 undo, 2 +1 slot, 2 h of unlimited lives", "Oferta especial|2.000 monedas, 2 deshacer, 2 +1 reserva, 2 h de vidas infinitas" },
            ["arrowsort.noads"] = new[] { "No ads|No interstitials, forever + 500 coins", "Sin anuncios|Sin intersticiales para siempre + 500 monedas" },
            ["arrowsort.coins2"] = new[] { "Chest of coins|5,000 coins", "Cofre de monedas|5.000 monedas" },
            ["arrowsort.essentials"] = new[] { "Painter's essentials|No ads, 3,000 coins and 3 of each booster", "Esenciales del pintor|Sin anuncios, 3.000 monedas y 3 de cada potenciador" },
            ["arrowsort.coins3"] = new[] { "Treasure of coins|10,000 coins", "Tesoro de monedas|10.000 monedas" },
            ["arrowsort.gift"] = new[] { "Museum gift|12,000 coins, 5 of each booster and 24 h of unlimited lives", "Regalo del museo|12.000 monedas, 5 de cada potenciador y 24 h de vidas infinitas" },
        };
    }
}
