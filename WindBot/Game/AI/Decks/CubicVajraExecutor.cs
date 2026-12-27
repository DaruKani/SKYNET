using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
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

        // The prerelease printing belongs only to the optional deck file.
        // Do not alias it to an absent card in the Standard database.
        private const int Vajra = 100275004; // Cubic Vajra

        private bool _spentRevival;

        public CubicVajraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            int beforeDimension = Executors.IndexOf(Executors.First(e => e.CardId == CardId.Dimension));
            Executors.Insert(beforeDimension, new CardExecutor(ExecutorType.Activate, Vajra, UseVajra));
            AddExecutor(ExecutorType.Activate, CardId.Wave, UseWave);
        }

        private bool WithVajra()
        {
            return Hand(Vajra) || Grave(Vajra) || Field(Vajra) || Bot.HasInDeck(Vajra)
                || Bot.Banished.Any(c => c.IsCode(Vajra));
        }

        // Recreate legal continuations at resolution. In particular a chained
        // removal can change both the best search and the usable materials.
        private struct SearchState
        {
            public bool Bodhi, Duza, Seed, Trap, Wave, CanMillKarma, CanFindDuza, CanFindSeed;
            public bool CanContact, SaveSummons, LiveCounter, Attacker;
            public int Life;
        }

        private static int SearchValue(SearchState state, int target)
        {
            switch (target)
            {
                case CardId.Bodhi:
                    if (state.Bodhi)
                        return 2;
                    state.Bodhi = true;
                    // A Karma mill gives access to a missing half of the pair.
                    if (state.CanMillKarma)
                    {
                        if (!state.Duza && state.CanFindDuza)
                            state.Duza = true;
                        else if (!state.Seed && state.CanFindSeed)
                            state.Seed = true;
                    }
                    break;
                case CardId.Vijam:
                    if (state.Life > 0 && state.Life <= 800)
                        return 1000;
                    if (state.Seed)
                        return 5;
                    state.Seed = true;
                    break;
                case CardId.Causality:
                    return state.Trap ? 1 : state.LiveCounter || state.SaveSummons && state.Duza ? 54 : 16;
                case CardId.Wave:
                    return state.Wave ? 1 : state.Attacker ? 56 : 3;
                default:
                    return 0;
            }

            int value = target == CardId.Bodhi ? 28 : 10;
            if (state.Duza)
                value += 30;
            if (state.Duza && state.Seed && state.CanContact && !state.SaveSummons)
                value += 45;
            return value;
        }

        private int SearchTarget(IEnumerable<int> offered)
        {
            var state = new SearchState
            {
                Bodhi = Field(CardId.Bodhi) || Hand(CardId.Bodhi),
                Duza = Field(CardId.Duza) || Hand(CardId.Duza),
                Seed = Field(CardId.Vijam) || Hand(CardId.Vijam),
                Trap = Hand(CardId.Causality) || Bot.HasInSpellZone(CardId.Causality),
                Wave = Hand(CardId.Wave) || Bot.HasInSpellZone(CardId.Wave),
                CanMillKarma = Bot.HasInDeck(CardId.Karma),
                CanFindDuza = Bot.HasInDeck(CardId.Duza),
                CanFindSeed = Bot.HasInDeck(CardId.Vijam),
                CanContact = !Field(CardId.Alditia) && Bot.HasInExtra(CardId.Alditia),
                SaveSummons = HoldFusions(),
                LiveCounter = Field(CardId.Infinity) || Field(CardId.Vagrada),
                Attacker = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Enemy.GetFaceupMonsters().Any()
                    && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.IsCode(CardId.Infinity, CardId.Vagrada, CardId.Alditia)),
                Life = Enemy.LifePoints
            };
            int best = 0, score = 0;
            foreach (int id in offered.Distinct())
            {
                int next = SearchValue(state, id);
                if (next > score)
                {
                    score = next;
                    best = id;
                }
            }
            return best;
        }

        private bool MatchesVajra(int description, bool revival)
        {
            return description == -1 || description == 0 || description == Util.GetStringId(Vajra, revival ? 1 : 0);
        }

        private bool ResolvingVajra(bool revival)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0 || !link.IsActivateCode(Vajra)
                || Duel.IsCurrentSolvingChainNegated() || !MatchesVajra(link.ActivateDescription, revival))
                return false;
            return revival ? link.ActivateLocation == CardLocation.Grave
                : link.ActivateLocation == CardLocation.SpellZone || link.ActivateLocation == CardLocation.Hand;
        }

        private bool UseVajra()
        {
            if (!Ready() || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || !MatchesVajra(ActivateDescription, Card.Location == CardLocation.Grave))
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (_spentRevival || HoldFusions() || !Grave(CardId.Vijam)
                    || !Bot.MonsterZone.Take(5).Any(c => c == null))
                    return false;
                int count = Bodies().Count;
                if (Field(CardId.Infinity) && Field(CardId.Vagrada) && !EnemyBoard())
                    return false;
                if (count < 3 && Grave(CardId.Karma) && DefaultCheckWhetherBotCanSearch()
                    && Bot.HasInDeck(CardId.Pritima, CardId.Vijam, CardId.Duza))
                    return false;
                if (count < 3 && Hand(CardId.Dimension) && !Field(CardId.Dimension) && DefaultCheckWhetherBotCanSearch())
                    return false;
                // Keep the paid revival until it can extend into a real
                // Fusion or recover the contact pair after an interruption.
                return count >= 2 && Bot.HasInExtra(CardId.Vagrada)
                    || count >= 3 && Bot.HasInExtra(CardId.Infinity)
                    || count == 1 && !Field(CardId.Alditia) && Bot.HasInExtra(CardId.Alditia)
                        && !Bodies().Any(c => c.IsCode(CardId.Vijam))
                    || count == 0 && !Bot.GetFaceupMonsters().Any() && !Hand(CardId.Bodhi)
                        && !Hand(CardId.Dimension);
            }
            if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone)
                return false;
            int[] targets = { CardId.Bodhi, CardId.Vijam, CardId.Causality, CardId.Wave };
            return DefaultCheckWhetherBotCanSearch() && SearchTarget(targets.Where(id => Bot.HasInDeck(id))) != 0;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            // The new ChainInfo is appended after this callback. Mark the
            // offered graveyard effect on activation, even if later negated.
            if (player == 0 && card != null && card.IsCode(Vajra) && card.Location == CardLocation.Grave)
                _spentRevival = true;
        }

        public override void OnNewTurn()
        {
            _spentRevival = false;
            base.OnNewTurn();
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Vajra, 2))
            {
                return ResolvingVajra(true) && Field(CardId.Vijam)
                    && !HoldFusions() && FusionGoal() != 0;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone && cardId == CardId.Infinity)
            {
                if ((available & 32) != 0)
                    return 32;
                if ((available & 64) != 0)
                    return 64;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        // Destruction does not negate an activated normal spell or trap.
        // Save Infinity when that is the only card it could remove.
        public override bool OnPreActivate(ClientCard card)
        {
            if (!base.OnPreActivate(card))
                return false;
            if (card.IsCode(CardId.Infinity) && card.Location == CardLocation.MonsterZone
                && ActivateDescription != Util.GetStringId(CardId.Infinity, 2)
                && Duel.LastChainPlayer == 1 && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 1)
            {
                var active = Duel.GetCurrentChainCard();
                if (active != null && active.Controller == 1 && active.Location == CardLocation.SpellZone
                    && active.IsFaceup() && Enemy.SpellZone.Contains(active) && (active.IsSpell() || active.IsTrap())
                    && !active.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum))
                    return false;
            }
            return true;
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
            if (_spentRevival && Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) == 3)
                return Bot.HasInDeck(CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma);
            if (WithVajra() && Field(CardId.Infinity) && !Grave(CardId.Dharma) && Bot.HasInDeck(CardId.Dharma)
                && (Grave(Vajra) || _spentRevival))
                return true;
            if (!_spentRevival && !Grave(Vajra) && Bot.HasInDeck(Vajra) && Field(CardId.Infinity)
                && !HoldFusions() && Grave(CardId.Vijam))
                return true;
            return !(Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Duza) >= 3
                && (Hand(CardId.Vijam) || Grave(CardId.Karma))) && base.ShouldSendWithDuza();
        }

        protected override int[] SearchOrder()
        {
            if (WithVajra() && Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Dimension)
                && Field(CardId.Duza) && Field(CardId.Vijam) && !Hand(CardId.Duza))
                return new[] { CardId.Duza, CardId.Pritima, CardId.Vijam };
            if (Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Duza) && Field(CardId.Vijam) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return base.SearchOrder();
        }

        protected override int[] MillOrder()
        {
            if (WithVajra())
            {
                if (Field(CardId.Infinity) && Hand(Vajra) && !Grave(CardId.Dharma))
                    return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
                if (!Field(CardId.Duza) && !Hand(CardId.Duza) && !Field(CardId.Infinity) && !Field(CardId.Vagrada)
                    && !Field(CardId.Alditia) && Bot.HasInDeck(CardId.Duza) && DefaultCheckWhetherBotCanSearch())
                    return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
                // On an early Vagrada, get an extender before putting the
                // second Unification behind the four-material Fusion.
                if (Field(CardId.Vagrada) && !Field(CardId.Infinity) && Bot.HasInDeck(CardId.Unification)
                    && Bot.HasInDeck(CardId.Karma) && !Grave(CardId.Karma) && !Hand(CardId.Pritima))
                    return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
                if (Field(CardId.Infinity) && (Grave(Vajra) || _spentRevival) && !Grave(CardId.Dharma))
                    return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
            }
            if (Field(CardId.Infinity) && Grave(CardId.Vijam) && !_spentRevival && !Grave(Vajra)
                && Bot.HasInDeck(Vajra) && !HoldFusions())
                return new[] { Vajra, CardId.Dharma, CardId.Karma, CardId.Vijam };
            if (_spentRevival && Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) == 3)
                return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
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
            if (WithVajra() && Field(CardId.Infinity))
            {
                if (Field(CardId.Vagrada) || HoldFusions() || Bodies().Count < 3)
                    return 0;
                if (!_spentRevival && (Grave(Vajra) || Bot.HasInDeck(Vajra)) && Grave(CardId.Vijam)
                    && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) < 3
                    && Duel.Player == 0 && !EnemyBoard() && Bot.MonsterZone.Take(5).Any(c => c == null))
                    return 0;
                return Bot.HasInExtra(CardId.Vagrada) ? CardId.Vagrada : 0;
            }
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
            if (WithVajra() && Field(CardId.Infinity) && !Field(CardId.Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Unification)) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (Field(CardId.Infinity) && Hand(CardId.Pritima))
                return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
            if (Field(CardId.Infinity) && !Field(CardId.Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Unification)) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return new[] { CardId.Duza, CardId.Pritima, CardId.Vijam };
        }

        protected override int[] RecoverySearch(int source)
        {
            if (source == CardId.Vagrada && WithVajra() && Field(CardId.Infinity) && Hand(CardId.Vijam)
                && !Hand(CardId.Causality) && !Bot.HasInSpellZone(CardId.Causality))
                return new[] { CardId.Causality, CardId.Pritima, CardId.Duza };
            if (source == CardId.Vagrada && WithVajra() && !Field(CardId.Infinity) && Field(CardId.Bodhi)
                && Field(CardId.Pritima) && Bodies().Count >= 4)
                return Grave(Vajra) || Hand(Vajra)
                    ? new[] { CardId.Vijam, CardId.Causality, CardId.Duza }
                    : new[] { Vajra, CardId.Vijam, CardId.Causality };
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
            if (source == Vajra)
            {
                if (!ResolvingVajra(hint != HintMsg.AddToHand))
                    return null;
                if (hint == HintMsg.AddToHand)
                {
                    var offered = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck).ToList();
                    int pick = SearchTarget(offered.Select(c => c.Id));
                    return pick == 0 ? null : Prefer(offered, min, max, pick);
                }
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Grave))
                    return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, CardId.Vijam);
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Prefer(cards, min, max, FusionGoal(), CardId.Vagrada, CardId.Infinity);
                if (hint == HintMsg.FusionMaterial)
                {
                    var bodies = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.Vijam, CardId.Duza, CardId.Pritima))
                        .OrderBy(c => c.Location == CardLocation.Hand).ThenBy(c => c.IsCode(CardId.Vijam)).Distinct().Take(Math.Max(1, min)).ToList();
                    if (bodies.Count == Math.Max(1, min) && bodies.Count <= max)
                        return bodies;
                    if (cancelable)
                        return new List<ClientCard>();
                }
                return null;
            }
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
