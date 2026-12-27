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
        public new static class CardId
        {
            // Monsters
            public const int Duza = 20137754; // Duza the Meteor Cubic Vessel
            public const int Pritima = 65506471; // Pritima the Infinity Cubic Vessel
            public const int Vijam = 15610297; // Vijam the Cubic Seed
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgreSnowRabbit = 59438930; // Ghost Ogre & Snow Rabbit
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos
            public const int DrollLockBird = 94145021; // Droll & Lock Bird

            // Spell Cards
            public const int Dimension = 31878592; // Cubic Dimension
            public const int Terraforming = 73628505; // Terraforming
            public const int Bodhi = 68272637; // Cubic Bodhi
            public const int FoolishBurialGoods = 35726888; // Foolish Burial Goods
            public const int Karma = 9659580; // Cubic Karma
            public const int Dharma = 1218214; // Cubic Dharma
            public const int Wave = 35058588; // Cubic Wave
            public const int SuperPolymerization = 48130397; // Super Polymerization (Overframe 48130398)

            // Trap Cards
            public const int Unification = 34325937; // Unification of the Cubic Lords
            public const int Causality = 38606913; // Cubic Causality
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Alditia = 92990170; // Alditia Hell Blaze the Burning Cubic Lord
            public const int Infinity = 5383983; // Divine Anima Infinity the Omnific Cubic Supreme Lord
            public const int Vagrada = 28395288; // Abyss Vagrada the Abyssal Cubic Lord
            public const int MudragonOfTheSwamp = 54757758; // Mudragon of the Swamp
            public const int GaruraWingsOfResonantLife = 11765832; // Garura, Wings of Resonant Life
            public const int FavoriteHEROFlameWingman = 13243124; // Favorite HERO Flame Wingman (Overframe 13243125)
            public const int EvilswarmExcitonKnight = 46772449; // Evilswarm Exciton Knight
            public const int SuperStarslayerTYPHONSkyCrisis = 93039339; // Super Starslayer TY-PHON - Sky Crisis
            public const int DivineArsenalAAZEUSSkyThunder = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int SPLittleKnight = 29301450; // S:P Little Knight
        }

        public CubicVajraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Wave, UseWave);
        }

        private bool UseWave()
        {
            if (!Ready() || !Enemy.GetFaceupMonsters().Any())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.Graveyard.Any(c => c.IsCode(CardId.Duza, CardId.Pritima))
                    && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                    && (!Field(CardId.Alditia) && !Field(CardId.Vagrada) || Bot.Graveyard.Count(c => c.IsCode(CardId.Pritima, CardId.Duza, CardId.Vijam)) > 3);
            return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack > 0 && c.IsCode(CardId.Infinity, CardId.Alditia, CardId.Vagrada, CardId.Duza));
        }

        protected override bool DelayBodhi()
        {
            // With a discard, save both Unifications for the same Fusion.
            return DefaultCheckWhetherBotCanSearch() && !Field(CardId.Infinity) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2 && Bot.Hand.Count >= 2
                && ((Field(CardId.Duza) && (Hand(CardId.Vijam) || Field(CardId.Vijam))) || Field(CardId.Alditia));
        }

        protected override int DiscardCost(ClientCard c)
        {
            return c.IsCode(CardId.Wave) ? 0 : c.IsCode(CardId.Pritima) && !Field(CardId.Infinity) ? 6 : base.DiscardCost(c);
        }

        protected override bool ShouldSendWithDuza()
        {
            return !(Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Duza) >= 3
                && (Hand(CardId.Vijam) || Grave(CardId.Karma))) && base.ShouldSendWithDuza();
        }

        protected override int[] SearchOrder()
        {
            if (Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Duza) && Field(CardId.Vijam) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return base.SearchOrder();
        }

        protected override int[] MillOrder()
        {
            if (Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Duza) && Field(CardId.Vijam) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2)
                return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
            if (!Field(CardId.Infinity) && Field(CardId.Bodhi) && Bodies().Count >= 3 && Bot.HasInDeck(CardId.Unification))
                return new[] { CardId.Unification, CardId.Karma, CardId.Dharma, CardId.Vijam };
            if (Field(CardId.Infinity) && Grave(CardId.Dharma) && Grave(CardId.Vijam) && Enemy.GetFaceupMonsters().Any())
                return new[] { CardId.Wave, CardId.Vijam, CardId.Karma, CardId.Unification };
            return base.MillOrder();
        }

        protected override int FusionGoal()
        {
            if (Field(CardId.Infinity) && !Field(CardId.Vagrada) && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Duza) >= 3
                && !HoldFusions() && Bot.HasInExtra(CardId.Vagrada))
                return CardId.Vagrada;
            // Duza can still send the second copy above Bodhi on this chain.
            if (!HoldFusions() && Bodies().Count >= 4 && !Field(CardId.Infinity) && Grave(CardId.Unification) && Bot.HasInExtra(CardId.Infinity))
                return CardId.Infinity;
            return base.FusionGoal();
        }

        protected override int[] RevivalOrder()
        {
            if (Field(CardId.Infinity) && Hand(CardId.Pritima))
                return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
            if (Field(CardId.Infinity) && !Field(CardId.Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Unification)) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return new[] { CardId.Duza, CardId.Pritima, CardId.Vijam };
        }

        protected override int[] RecoverySearch(int source)
        {
            if (source == CardId.Alditia && Hand(CardId.Bodhi) && !Field(CardId.Pritima) && !Hand(CardId.Pritima))
                return new[] { CardId.Pritima, CardId.Karma, CardId.Dimension, CardId.Causality };
            if (source == CardId.Vagrada && Field(CardId.Infinity) && (Hand(CardId.Vijam) || Grave(CardId.Karma)))
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (Field(CardId.Infinity) && (Hand(CardId.Causality) || Bot.HasInSpellZone(CardId.Causality)) && EnemyBoard())
                return new[] { CardId.Wave, CardId.Vijam, CardId.Duza, CardId.Karma };
            return base.RecoverySearch(source);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min,
            int max, int hint, bool cancelable)
        {
            if (source != CardId.Wave)
                return base.SelectRoute(source, cards, min, max, hint, cancelable);
            if (hint == HintMsg.Self)
                return Prefer(cards, min, max, CardId.Infinity, CardId.Vagrada, CardId.Alditia, CardId.Duza, CardId.Pritima);
            if (hint == HintMsg.Remove)
            {
                int count = Math.Min(max, cards.Count(c => c.Controller == 0 && c.IsCode(CardId.Duza, CardId.Pritima)));
                return Prefer(cards, Math.Max(min, count), max, CardId.Pritima, CardId.Duza, CardId.Vijam);
            }
            return Threat(cards, min, max);
        }
    }
}
