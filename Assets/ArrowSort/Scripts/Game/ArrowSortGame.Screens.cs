using System;
using System.Collections.Generic;
using ArrowSort.Core;
using KovusPride.Publishing;
using UnityEngine;

namespace ArrowSort
{
    // Ventanas: victoria (con ×3 por anuncio), fallo (seguir o rendirse), sin vidas, reiniciar y tienda
    public partial class ArrowSortGame
    {
        private bool RewardedReady => ads != null && ads.IsReady;

        private void Rewarded(string placement, Action onReward)
        {
            if (!RewardedReady) return;
            ads.ShowRewarded(placement, ok => { if (ok) onReward(); });
        }

        // Intersticial en pausas naturales (tras ganar o rendirse), desde el nivel 5, nunca con «Sin anuncios»
        private void Interstitial(string placement, Action then)
        {
            if (prog.noAds || level.Number < FirstInterstitialLevel) { then(); return; }
            Analytics.Log("ad_interstitial_show", ("level", level.Number), ("placement", placement));
            StorePlatform.ShowInterstitial(placement, then);
        }

        // ---------------- Victoria ----------------
        private void ShowWin()
        {
            ReportWin();
            StorePlatform.GameplayStop();
            StorePlatform.Happytime();
            sfx.Play(880, 0.3f, Sfx.Wave.Triangle);
            Haptics.Pulse(60);
            int reward = Reward;
            var buttons = new List<(string, Action, bool)>();
            if (RewardedReady) buttons.Add(($"Recoger ×3 · {reward * 3} (anuncio)", (Action)(() => Rewarded("reward_x3", () => CollectAndNext(reward * 3))), true));
            buttons.Add(($"Recoger {reward}", (Action)(() => CollectAndNext(reward)), !RewardedReady));
            ShowOverlay($"¡{level.Picture.Name} terminado!", () => $"Nivel {level.Number} completado · +{reward} monedas", buttons.ToArray());
        }

        private void CollectAndNext(int coins)
        {
            prog.coins += coins;
            prog.Save();
            Analytics.Log("coins_earned", ("level", level.Number), ("amount", coins), ("source", coins > Reward ? "reward_x3" : "level"));
            int next = level.Number + 1;
            HideOverlay();
            Interstitial("level_complete", () => TryStartLevel(next));
        }

        // ---------------- Fallo ----------------
        private void ShowFail()
        {
            StorePlatform.GameplayStop();
            sfx.Play(180, 0.3f, Sfx.Wave.Triangle);
            var buttons = new List<(string, Action, bool)>();
            if (prog.slotBoosters > 0) buttons.Add(($"Seguir con +1 reserva ({prog.slotBoosters})", (Action)ContinueWithBooster, true));
            else buttons.Add(($"Seguir con +1 reserva · {Progress.BoosterPrice} monedas", (Action)ContinueWithCoins, true));
            if (!freeContinueUsed && RewardedReady) buttons.Add(("Seguir gratis (anuncio)", (Action)(() => Rewarded("continue", ContinueFree)), false));
            buttons.Add(("Rendirse", (Action)GiveUp, false));
            ShowOverlay(G.LostByHearts ? "¡Sin corazones!" : "¡Reserva llena!",
                () => $"Esa arena no tenía dónde caer.\nSi te rindes, pierdes una vida ({LivesText()}).", buttons.ToArray());
            Analytics.Log("fail_offer_show", ("level", level.Number), ("coins", prog.coins));
        }

        private void ContinueWithBooster()
        {
            prog.slotBoosters--;
            Continue("booster");
        }

        private void ContinueWithCoins()
        {
            if (!prog.Spend(Progress.BoosterPrice)) { ShowShop(); return; }
            Continue("coins");
        }

        private void ContinueFree()
        {
            freeContinueUsed = true;
            Continue("ad");
        }

        private void Continue(string via)
        {
            G.AddReserveSlot();
            prog.Save();
            Analytics.Log("level_continue", ("level", level.Number), ("via", via));
            AfterRescue();
        }

        private void GiveUp()
        {
            ReportFail();
            prog.LoseLife();
            HideOverlay();
            Interstitial("level_fail", ShowRetry);
        }

        private void ShowRetry()
        {
            prog.Tick();
            if (!prog.HasLife) { ShowNoLives(); return; }
            ShowOverlay($"Nivel {level.Number}", () => $"Te quedan {LivesText()}.",
                ("Reintentar", (Action)(() => TryStartLevel(level.Number)), true));
        }

        // ---------------- Reiniciar (cuesta una vida) ----------------
        private void AskRestart()
        {
            if (G == null || G.State == PlayState.Won) return;
            if (G.Moves == 0) return;   // aún no ha tocado nada: no hay nada que reiniciar
            ShowOverlay("¿Reiniciar el nivel?", () => $"Perderás una vida ({LivesText()}).",
                ("Reiniciar", (Action)(() => { ReportQuitIfPlaying(); lastReported = 3; prog.LoseLife(); TryStartLevel(level.Number); }), true),
                ("Seguir jugando", (Action)(() => { HideOverlay(); StorePlatform.GameplayStart(); }), false));
        }

        // ---------------- Sin vidas ----------------
        private void ShowNoLives()
        {
            StorePlatform.GameplayStop();
            var buttons = new List<(string, Action, bool)>();
            if (RewardedReady) buttons.Add(("+1 vida (anuncio)", (Action)(() => Rewarded("life", () => { prog.AddLives(1); LivesRecovered(); })), true));
            buttons.Add(($"Llenar vidas · {Progress.RefillPrice} monedas", (Action)(() =>
            {
                if (!prog.Spend(Progress.RefillPrice)) { ShowShop(); return; }
                prog.AddLives(Progress.MaxLives);
                Analytics.Log("lives_refill", ("via", "coins"));
                LivesRecovered();
            }), !RewardedReady));
            buttons.Add(("Tienda", (Action)ShowShop, false));
            ShowOverlay("Sin vidas", () => prog.HasLife ? "¡Ya tienes una vida!" : $"Siguiente vida en {Progress.Clock(prog.TimeToNextLife)}", buttons.ToArray());
            noLivesOpen = true;
        }

        private bool noLivesOpen;

        private void LivesRecovered()
        {
            noLivesOpen = false;
            HideOverlay();
            TryStartLevel(level.Number);
        }

        // ---------------- Tienda ----------------
        private void ShowShop()
        {
            var buttons = new List<(string, Action, bool)>();
            if (RewardedReady) buttons.Add(("Monedas gratis · +100 (anuncio)", (Action)(() => Rewarded("free_coins", () => { prog.coins += 100; prog.Save(); RefreshHud(); })), true));
            if (Catalog.PurchasesAvailable)
            {
                foreach (var p in Catalog.All)
                {
                    var product = p;
                    if (product.NoAds && prog.noAds && product.Coins <= 500) continue;
                    buttons.Add(($"{product.Name} · {product.Price}\n{product.Description}", (Action)(() => Buy(product)), false));
                }
            }
            buttons.Add(("Cerrar", (Action)CloseShop, false));
            string note = Catalog.PurchasesAvailable ? "Compras simuladas en el Editor." : "Las compras llegarán con la versión de Android.";
            ShowOverlay("Tienda", () => $"Tienes {prog.coins} monedas · {note}", buttons.ToArray());
            shopOpen = true;
        }

        private bool shopOpen;

        private void Buy(Catalog.Product product)
        {
            Catalog.Grant(prog, product);
            Analytics.Log("iap_purchase", ("product", product.Id), ("placement", "shop"));
            RefreshHud();
            ShowShop();
        }

        private void CloseShop()
        {
            shopOpen = false;
            prog.Tick();
            if (!prog.HasLife) { ShowNoLives(); return; }
            if (noLivesOpen) { LivesRecovered(); return; }
            if (G != null && G.State == PlayState.Lost && resultShown) { ShowFail(); return; }
            if (G != null && G.State == PlayState.Won && resultShown) { ShowWin(); return; }
            HideOverlay();
            StorePlatform.GameplayStart();
        }

        private string LivesText()
        {
            if (prog.InfiniteLives) return "vidas infinitas";
            return prog.lives == 1 ? "1 vida" : $"{prog.lives} vidas";
        }
    }
}
