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
            sfx.Clip("jingles-pizzicato_00", 0.8f);
            WinBurst();
            Haptics.Pulse(60);
            int reward = Reward;
            var buttons = new List<(string, Action, bool)>();
            if (RewardedReady) buttons.Add((Loc.T("collect_x3", reward * 3), (Action)(() => Rewarded("reward_x3", () => CollectAndNext(reward * 3))), true));
            buttons.Add((Loc.T("collect", reward), (Action)(() => CollectAndNext(reward)), !RewardedReady));
            ShowOverlay(Loc.T("win_title", Loc.T(level.Picture.Name)), () => Loc.T("win_body", level.Number, reward), buttons.ToArray());
        }

        private void CollectAndNext(int coins)
        {
            prog.coins += coins;
            prog.Save();
            sfx.Clip("confirmation_002", 0.7f);
            Analytics.Log("coins_earned", ("level", level.Number), ("amount", coins), ("source", coins > Reward ? "reward_x3" : "level"));
            int next = level.Number + 1;
            HideOverlay();
            Interstitial("level_complete", () => TryStartLevel(next));
        }

        // ---------------- Fallo ----------------
        private void ShowFail()
        {
            StorePlatform.GameplayStop();
            sfx.Clip("error_006", 0.7f);
            var buttons = new List<(string, Action, bool)>();
            if (prog.slotBoosters > 0) buttons.Add((Loc.T("continue_booster", prog.slotBoosters), (Action)ContinueWithBooster, true));
            else buttons.Add((Loc.T("continue_coins", Progress.BoosterPrice), (Action)ContinueWithCoins, true));
            if (!freeContinueUsed && RewardedReady) buttons.Add((Loc.T("continue_ad"), (Action)(() => Rewarded("continue", ContinueFree)), false));
            buttons.Add((Loc.T("give_up"), (Action)GiveUp, false));
            ShowOverlay(G.LostByHearts ? Loc.T("fail_hearts") : Loc.T("fail_reserve"),
                () => Loc.T("fail_body", LivesText()), buttons.ToArray());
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
            ShowOverlay(Loc.T("level", level.Number), () => Loc.T("retry_body", LivesText()),
                (Loc.T("retry"), (Action)(() => TryStartLevel(level.Number)), true));
        }

        // ---------------- Reiniciar (cuesta una vida) ----------------
        private void AskRestart()
        {
            if (G == null || G.State == PlayState.Won) return;
            if (G.Moves == 0) return;   // aún no ha tocado nada: no hay nada que reiniciar
            ShowOverlay(Loc.T("restart_title"), () => Loc.T("restart_body", LivesText()),
                (Loc.T("restart"), (Action)(() => { ReportQuitIfPlaying(); lastReported = 3; prog.LoseLife(); TryStartLevel(level.Number); }), true),
                (Loc.T("keep_playing"), (Action)(() => { HideOverlay(); StorePlatform.GameplayStart(); }), false));
        }

        // ---------------- Sin vidas ----------------
        private void ShowNoLives()
        {
            StorePlatform.GameplayStop();
            var buttons = new List<(string, Action, bool)>();
            if (RewardedReady) buttons.Add((Loc.T("life_ad"), (Action)(() => Rewarded("life", () => { prog.AddLives(1); LivesRecovered(); })), true));
            buttons.Add((Loc.T("refill", Progress.RefillPrice), (Action)(() =>
            {
                if (!prog.Spend(Progress.RefillPrice)) { ShowShop(); return; }
                prog.AddLives(Progress.MaxLives);
                Analytics.Log("lives_refill", ("via", "coins"));
                LivesRecovered();
            }), !RewardedReady));
            buttons.Add((Loc.T("shop"), (Action)ShowShop, false));
            ShowOverlay(Loc.T("no_lives"), () => prog.HasLife ? Loc.T("life_ready") : Loc.T("next_life", Progress.Clock(prog.TimeToNextLife)), buttons.ToArray());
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
            if (RewardedReady) buttons.Add((Loc.T("free_coins"), (Action)(() => Rewarded("free_coins", () => { prog.coins += 100; prog.Save(); RefreshHud(); })), true));
            if (Catalog.PurchasesAvailable)
            {
                foreach (var p in Catalog.All)
                {
                    var product = p;
                    if (product.NoAds && prog.noAds && product.Coins <= 500) continue;
                    buttons.Add(($"{Catalog.Name(product)} · {product.Price}\n{Catalog.Description(product)}", (Action)(() => Buy(product)), false));
                }
            }
            buttons.Add((Loc.T("close"), (Action)CloseShop, false));
            string note = Catalog.PurchasesAvailable ? Loc.T("shop_editor") : Loc.T("shop_soon");
            ShowOverlay(Loc.T("shop"), () => Loc.T("shop_body", prog.coins, note), buttons.ToArray());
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
            if (prog.InfiniteLives) return Loc.T("lives_inf");
            return prog.lives == 1 ? Loc.T("lives_1") : Loc.T("lives_n", prog.lives);
        }
    }
}
