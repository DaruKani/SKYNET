using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Standard has no Cubic Vajra (35848331). This list retains both copies
    // of Unification and uses Cubic Wave to recover pressure after the Fusion.
    [Deck("CubicVajra", "AI_CubicVajra")]
    public sealed class CubicVajraExecutor : CubicExecutor
    {
        private const int Wave = 35058588;

        public CubicVajraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Wave, UseWave);
        }

        private bool UseWave()
        {
            if (!Ready() || !Enemy.GetFaceupMonsters().Any())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.Graveyard.Any(c => c.IsCode(Duza, Pritima))
                    && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                    && (!Field(Alditia) && !Field(Vagrada) || Bot.Graveyard.Count(c => c.IsCode(Pritima, Duza, Vijam)) > 3);
            return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack > 0 && c.IsCode(Infinity, Alditia, Vagrada, Duza));
        }

        protected override bool DelayBodhi()
        {
            // With a discard, save both Unifications for the same Fusion.
            return DefaultCheckWhetherBotCanSearch() && !Field(Infinity) && !Field(Pritima)
                && Bot.GetCardCountInDeck(Unification) >= 2 && Bot.Hand.Count >= 2
                && ((Field(Duza) && (Hand(Vijam) || Field(Vijam))) || Field(Alditia));
        }

        protected override int DiscardCost(ClientCard c)
        {
            return c.IsCode(Wave) ? 0 : c.IsCode(Pritima) && !Field(Infinity) ? 6 : base.DiscardCost(c);
        }

        protected override bool ShouldSendWithDuza()
        {
            return !(Field(Infinity) && Bot.GetFaceupMonsters().Count(c => c.Id == Duza) >= 3
                && (Hand(Vijam) || Grave(Karma))) && base.ShouldSendWithDuza();
        }

        protected override int[] SearchOrder()
        {
            if (Hand(Bodhi) && Hand(Pritima) && Field(Duza) && Field(Vijam) && !Field(Pritima)
                && Bot.GetCardCountInDeck(Unification) >= 2)
                return new[] { Pritima, Duza, Vijam };
            return base.SearchOrder();
        }

        protected override int[] MillOrder()
        {
            if (Hand(Bodhi) && Hand(Pritima) && Field(Duza) && Field(Vijam) && !Field(Pritima)
                && Bot.GetCardCountInDeck(Unification) >= 2)
                return new[] { Karma, Unification, Dharma, Vijam };
            if (!Field(Infinity) && Field(Bodhi) && Bodies().Count >= 3 && Bot.HasInDeck(Unification))
                return new[] { Unification, Karma, Dharma, Vijam };
            if (Field(Infinity) && Grave(Dharma) && Grave(Vijam) && Enemy.GetFaceupMonsters().Any())
                return new[] { Wave, Vijam, Karma, Unification };
            return base.MillOrder();
        }

        protected override int FusionGoal()
        {
            if (Field(Infinity) && !Field(Vagrada) && Bot.GetFaceupMonsters().Count(c => c.Id == Duza) >= 3
                && !HoldFusions() && Bot.HasInExtra(Vagrada))
                return Vagrada;
            // Duza can still send the second copy above Bodhi on this chain.
            if (!HoldFusions() && Bodies().Count >= 4 && !Field(Infinity) && Grave(Unification) && Bot.HasInExtra(Infinity))
                return Infinity;
            return base.FusionGoal();
        }

        protected override int[] RevivalOrder()
        {
            if (Field(Infinity) && Hand(Pritima))
                return new[] { Duza, Vijam, Pritima };
            if (Field(Infinity) && !Field(Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(Unification)) >= 2)
                return new[] { Pritima, Duza, Vijam };
            return new[] { Duza, Pritima, Vijam };
        }

        protected override int[] RecoverySearch(int source)
        {
            if (source == Alditia && Hand(Bodhi) && !Field(Pritima) && !Hand(Pritima))
                return new[] { Pritima, Karma, Dimension, Causality };
            if (source == Vagrada && Field(Infinity) && (Hand(Vijam) || Grave(Karma)))
                return new[] { Pritima, Duza, Vijam };
            if (Field(Infinity) && (Hand(Causality) || Bot.HasInSpellZone(Causality)) && EnemyBoard())
                return new[] { Wave, Vijam, Duza, Karma };
            return base.RecoverySearch(source);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min,
            int max, int hint, bool cancelable)
        {
            if (source != Wave)
                return base.SelectRoute(source, cards, min, max, hint, cancelable);
            if (hint == HintMsg.Self)
                return Prefer(cards, min, max, Infinity, Vagrada, Alditia, Duza, Pritima);
            if (hint == HintMsg.Remove)
            {
                int count = Math.Min(max, cards.Count(c => c.Controller == 0 && c.IsCode(Duza, Pritima)));
                return Prefer(cards, Math.Max(min, count), max, Pritima, Duza, Vijam);
            }
            return Threat(cards, min, max);
        }
    }
}
