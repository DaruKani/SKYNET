using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Gray Layer bridges to Planet Pathfinder and turns
    // Metal Slave's destruction into a second removal. Re-evaluate the bridge
    // after each offer, since paying the tribute does not guarantee the search.
    [Deck("BES", "AI_BES", "NotFinished")]
    public class BESExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Metal = 41516133; // Super B.E.S. Metal Slave
            public const int Derringer = 5121528; // B.E.S. Derringer Core
            public const int Blaster = 84257883; // B.E.S. Blaster Cannon Core
            public const int Mk3 = 82821760; // B.E.S. Big Core MK-3
            public const int Mk2 = 75937826; // B.E.S. Big Core MK-2
            public const int Tetran = 44954628; // B.E.S. Tetran
            public const int Gray = 18616294; // Gray Layer
            public const int Pathfinder = 97526666; // Planet Pathfinder
            public const int TypeL = 78910832; // Vic Viper Type-L
            public const int T301 = 10642488; // Vic Viper T301
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Parade = 4909946; // Boss on Parade
            public const int Zelos = 975299; // B.E.F. Zelos
            public const int Rush = 66947414; // Boss Rush
            public const int Terraforming = 73628505; // Terraforming
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int PhotonLord = 8165596; // Number 90: Galaxy-Eyes Photon Lord
            public const int Enterblathnir = 95113856; // Phantom Fortress Enterblathnir
            public const int Gustav = 56910167; // Superdreadnought Rail Cannon Gustav Max
        }

        private static readonly int[] Ships = { CardId.Metal, CardId.Derringer, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran };
        private static readonly int[] Revivable = { CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran };
        private bool _grayUsed;
        private bool _derringerUsed;
        private bool _normalAttempted;

        public BESExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.PhotonLord, () => Ready() && Respond()
                && Duel.GetCurrentChainCard().IsMonster());
            AddExecutor(ExecutorType.Activate, CardId.T301, () => Ready() && FreeZone());
            AddExecutor(ExecutorType.Activate, CardId.TypeL, ViperEffect);
            AddExecutor(ExecutorType.Activate, CardId.Gray, GrayEffect);
            AddExecutor(ExecutorType.Activate, CardId.Pathfinder, NeedPathfinder);
            AddExecutor(ExecutorType.Activate, CardId.Tetran, () => Ready() && Enemy.GetSpells().Any(CanTarget));
            AddExecutor(ExecutorType.Activate, CardId.Gustav, () => Ready() && Enemy.LifePoints > 0);
            AddExecutor(ExecutorType.Activate, CardId.Enterblathnir, () => Ready() && EnemyBoard());

            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () =>
                Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate()));
            AddExecutor(ExecutorType.Activate, CardId.Zelos, () => OpeningSpell() && !ZelosUp());
            AddExecutor(ExecutorType.Activate, CardId.Parade, () => OpeningSpell() && DefaultCheckWhetherBotCanSearch());
            // Destroying Type-L to launch Gray preserves the right to activate Rush.
            AddExecutor(ExecutorType.Activate, CardId.Parade, () => Card.Location == CardLocation.SpellZone
                && Hand(CardId.TypeL) && Bot.HasInDeck(CardId.Gray) && CanUseGrayAfter(Bot.Hand.First(c => c.IsCode(CardId.TypeL)))
                && ParadeEffect());
            AddExecutor(ExecutorType.Summon, CardId.Gray, () => CanUseGrayAfter(Card));
            AddExecutor(ExecutorType.Summon, CardId.Pathfinder, NeedPathfinder);
            // Reveal the other ship before spending it as an extender or a cost.
            AddExecutor(ExecutorType.Activate, CardId.Derringer, () => Card.Location == CardLocation.Hand
                && Ready() && Bot.Hand.Any(c => c != Card && Ship(c)));
            AddExecutor(ExecutorType.Activate, CardId.Derringer, DerringerEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Mk3, () => Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Blaster, () => Enemy.GetMonsterCount() > Bot.GetMonsterCount());
            AddExecutor(ExecutorType.Activate, _CardId.Raigeki, () => Enemy.GetMonsterCount() > 1
                || Enemy.GetMonsterCount() > 0 && Duel.MainPhase.CanBattlePhase
                    && Util.GetTotalAttackingMonsterAttack(0) >= Enemy.LifePoints);
            AddExecutor(ExecutorType.Activate, CardId.Rush, BossRush);
            AddExecutor(ExecutorType.Activate, CardId.Parade, ParadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Metal, MetalEffect);
            AddExecutor(ExecutorType.Activate, CardId.Zelos, () => Card.Location == CardLocation.SpellZone && Card.IsFaceup() && Ready()
                && (ActivateDescription == Util.GetStringId(CardId.Zelos, 2) || Bot.HasInHand(Ships)));
            AddExecutor(ExecutorType.Activate, CardId.Mk3, RecycleShips);
            AddExecutor(ExecutorType.Summon, CardId.Tetran, () => Enemy.GetSpells().Any(CanTarget)
                && Bot.GetFaceupMonsters().Any(TributeForTetran));
            AddExecutor(ExecutorType.Summon, CardId.TypeL, () => Duel.MainPhase.CanBattlePhase
                && (Bot.HasInHand(Ships) || Bot.HasInDeck(CardId.Gray, CardId.T301)));
            AddExecutor(ExecutorType.Summon, CardId.Mk2, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Gustav, () => Enemy.LifePoints <= 2000 && Pair(10, CardId.Derringer));
            AddExecutor(ExecutorType.SpSummon, CardId.Enterblathnir, () => EnemyBoard()
                && (Util.IsOneEnemyBetter() || Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate()))
                && Pair(9, CardId.Blaster));
            AddExecutor(ExecutorType.SpSummon, CardId.PhotonLord, () => !Field(CardId.PhotonLord)
                && !Duel.MainPhase.CanBattlePhase && Pair(8, CardId.Mk3));
            FinishRoutes();
        }

        public override bool OnPreActivate(ClientCard card)
        {
            // Clearing the last opposing monster can strand the free summons.
            if (card.IsCode(_CardId.Raigeki) && Duel.Player == 0 && Duel.MainPhase != null
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Mk3, CardId.Blaster)))
                return false;
            return base.OnPreActivate(card);
        }

        private static bool TributeForTetran(ClientCard card)
        {
            return card.Controller == 0 && card.IsFaceup() && card.IsCode(CardId.Gray, CardId.Pathfinder, CardId.TypeL, CardId.T301)
                && card.Attack < 1800;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (Duel.Player == 0 && Duel.CurrentChain.Count == 0 && Hand(CardId.Tetran) && min == 1 && max == 1)
            {
                var offers = cards.Where(TributeForTetran).OrderBy(c => c.Attack).ToList();
                if (offers.Count > 0) return AI.FindTributeSelection(offers, min, max);
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) _normalAttempted = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null || card.Location != CardLocation.MonsterZone)
                return;
            // Both are once-per-turn uses, including a negated activation.
            if (card.IsCode(CardId.Gray)) _grayUsed = true;
            if (card.IsCode(CardId.Derringer)) _derringerUsed = true;
        }

        public override void OnNewTurn()
        {
            _grayUsed = _derringerUsed = _normalAttempted = false;
            base.OnNewTurn();
        }

        private static bool Ship(ClientCard card)
        {
            return card != null && card.IsCode(Ships);
        }

        private static bool Machine(ClientCard card)
        {
            return card.Race != 0 ? card.HasRace(CardRace.Machine) : card.Data?.Race == (int)CardRace.Machine;
        }

        private bool FreeZone()
        {
            return Bot.GetMonstersInMainZone().Count < 5;
        }

        private bool ZelosUp()
        {
            return Bot.HasInSpellZone(CardId.Zelos, notDisabled: true, faceUp: true);
        }

        private bool OpeningSpell()
        {
            return Ready() && (Card.Location == CardLocation.Hand
                || Card.Location == CardLocation.SpellZone && Card.IsFacedown());
        }

        private bool NeedPathfinder()
        {
            return Ready() && !Hand(CardId.Zelos) && !ZelosUp() && Searchable(CardId.Zelos);
        }

        // A small ordered model of the reachable routes. Choose the reveal
        // using deck counts, then recompute from the actual search offer.
        private IEnumerable<int> GrayTargets()
        {
            if (!ZelosUp() && !Hand(CardId.Zelos) && Bot.HasInDeck(CardId.Zelos))
                yield return CardId.Pathfinder;
            if (!Hand(CardId.Derringer) && !Field(CardId.Derringer) && (Bot.HasInHand(Ships) || ZelosUp()))
                yield return CardId.Derringer;
            if (!Hand(CardId.Metal) && !Field(CardId.Metal))
                yield return CardId.Metal;
            if (Bot.HasInHand(Ships))
            {
                // A small search unlocks any Machine already in hand.
                yield return CardId.TypeL;
                yield return CardId.Pathfinder;
                yield return CardId.T301;
                yield return CardId.Gray;
            }
            foreach (int id in Ships)
                yield return id;
        }

        private ClientCard RevealForGray(IEnumerable<ClientCard> candidates)
        {
            var machines = candidates.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand && Machine(c)).ToList();
            foreach (int target in GrayTargets().Distinct().Where(id => Bot.HasInDeck(id)))
            {
                NamedCard data = NamedCard.Get(target);
                if (data == null) continue;
                ClientCard reveal = machines.FirstOrDefault(c =>
                    ((c.Attribute != 0 ? c.Attribute : c.Data?.Attribute ?? 0) & data.Attribute) == 0);
                if (reveal != null) return reveal;
            }
            return null;
        }

        private bool CanUseGrayAfter(ClientCard spent)
        {
            return !_grayUsed && DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIdIsNegated(CardId.Gray)
                && RevealForGray(Bot.Hand.Where(c => c != spent)) != null;
        }

        private bool GrayEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return EnemyBoard();
            return Card.Location == CardLocation.MonsterZone && CanUseGrayAfter(null);
        }

        private int[] SupportOrder()
        {
            if (!ZelosUp() && !Hand(CardId.Zelos)) return new[] { CardId.Zelos, CardId.Parade, CardId.Rush };
            if (!Field(CardId.Parade) && !Hand(CardId.Parade)) return new[] { CardId.Parade, CardId.Rush, CardId.Zelos };
            if (!Field(CardId.Rush) && !Hand(CardId.Rush)) return new[] { CardId.Rush, CardId.Parade, CardId.Zelos };
            return new[] { CardId.Parade, CardId.Zelos, CardId.Rush };
        }

        private bool WantSupport()
        {
            return DefaultCheckWhetherBotCanSearch() && SupportOrder()
                .Any(id => !(id == CardId.Rush && _normalAttempted) && !Field(id) && !Hand(id) && Bot.HasInDeck(id));
        }

        private bool DerringerEffect()
        {
            if (!Ready() || _derringerUsed || Card.Location != CardLocation.MonsterZone
                || Duel.LastChainPlayer == 0) return false;
            if (FreeZone() && Bot.HasInGraveyard(Revivable)) return true;
            if (!DefaultCheckWhetherBotCanSearch() || !Bot.HasInDeck(CardId.Parade, CardId.Rush, CardId.Zelos)) return false;
            // If support is already assembled, wait until Metal has paid its cost.
            return WantSupport() || Duel.Player == 1 || !Hand(CardId.Metal);
        }

        private bool BossRush()
        {
            if (OpeningSpell())
            {
                // A face-up Rush turns off normal summons, even on the next turn.
                if (_normalAttempted) return false;
                if (Field(CardId.Rush))
                    return Field(CardId.Metal) && Bot.GetFaceupMonsters().Count(Ship) >= 2 && Bot.GetSpellCountWithoutField() < 4;
                return Bot.GetFaceupMonsters().Any(Ship) || Hand(CardId.Metal)
                    || ZelosUp() && Bot.HasInHand(Ships);
            }
            return Ready() && Card.Location == CardLocation.SpellZone && Card.IsFaceup()
                && Duel.Phase == DuelPhase.End && Bot.HasInDeck(Ships);
        }

        private bool ParadeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return !Field(CardId.Rush) && (Grave(CardId.Rush) || Bot.HasInDeck(CardId.Rush));
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup()) return false;
            return ParadeFood(Bot.Hand.Concat(Bot.GetFaceupMonsters())).Any();
        }

        private IEnumerable<ClientCard> ParadeFood(IEnumerable<ClientCard> cards)
        {
            // Type-L floats even when destroyed in hand. A ship destroyed on
            // the field can instead be replaced by Rush at the End Phase.
            foreach (ClientCard c in cards.Where(c => c.Controller == 0 && c.IsMonster())
                .OrderByDescending(c => c.IsCode(CardId.TypeL)).ThenByDescending(c => c.IsCode(CardId.T301))
                .ThenByDescending(Machine).ThenByDescending(c => c.Location == CardLocation.Hand)
                .ThenBy(c => c.Data?.Attack ?? 0))
            {
                if (c.Location == CardLocation.Hand && !FreeZone()) continue;
                if (c.IsCode(CardId.Metal, CardId.Derringer) && Bot.Hand.Count(h => h.IsCode(c.Id)) < 2) continue;
                if (c.Location == CardLocation.MonsterZone && !c.IsCode(CardId.TypeL, CardId.T301)
                    && !(Ship(c) && Field(CardId.Rush))) continue;
                bool grayRoute = Bot.HasInDeck(CardId.Gray) && CanUseGrayAfter(c);
                bool viperRoute = Bot.HasInDeck(CardId.TypeL) && Duel.MainPhase.CanBattlePhase
                    && Bot.Hand.Any(h => h != c && Ship(h));
                if (!grayRoute && !viperRoute && !(c.IsCode(CardId.TypeL) && Bot.HasInDeck(CardId.Gray, CardId.T301))) continue;
                if (c.IsCode(CardId.TypeL, CardId.T301, CardId.Tetran, CardId.Mk2, CardId.Mk3, CardId.Blaster, CardId.Pathfinder)
                    || Bot.Hand.Count(h => h.IsCode(c.Id)) > 1 || grayRoute && !Hand(CardId.Metal) && !Field(CardId.Metal))
                    yield return c;
            }
        }

        private bool ViperEffect()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.MonsterZone) return FreeZone();
            return (FreeZone() && Bot.Hand.Any(Machine)) || Bot.HasInDeck(CardId.T301, CardId.Gray);
        }

        private bool RecycleShips()
        {
            if (Card.Location != CardLocation.Grave || !Ready()) return false;
            // Even a spent Derringer can revive a ship on the opposing turn.
            if ((Hand(CardId.Derringer) || Field(CardId.Derringer)) && Bot.HasInDeck(Ships))
                return false;
            return !Bot.HasInDeck(Ships) || Bot.GetCardCountInDeck(Ships) < 3 && Bot.Graveyard.Count(Ship) >= 4
                || Grave(CardId.Metal) && !Bot.HasInDeck(CardId.Metal);
        }

        private static bool CanTarget(ClientCard c)
        {
            return !c.IsFaceup() || (!c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        private static bool LastingThreat(ClientCard c)
        {
            return c.IsFaceup() && (c.Location == CardLocation.MonsterZone
                || c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum));
        }

        private bool MetalEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
                return FreeZone() && (Bot.HasInDeck(CardId.Derringer, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran)
                    || Bot.Hand.Any(c => Ship(c) && c.Id != CardId.Metal));
            if (Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer == 0) return false;
            bool replaceable = Field(CardId.Rush) || Grave(CardId.Gray) && Enemy.GetFieldCount() >= 2
                || Bot.GetFaceupMonsters().Any(c => c != Card && Ship(c));
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => LastingThreat(c) && CanTarget(c)
                && (replaceable || c.IsFloodgate() || c.IsMonsterDangerous() || c.Attack >= Card.Attack
                    || Duel.ChainTargets.Contains(Card)));
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link == null) return base.OnSelectOption(options);
            int[] order;
            if (link.IsActivateCode(CardId.Derringer))
                order = WantSupport() ? new[] { 2, 3 } : new[] { 3, 2 };
            else if (link.IsActivateCode(CardId.TypeL))
                order = Bot.HasInHand(Ships) ? new[] { 2, 3 } : new[] { 3, 2 };
            else if (link.IsActivateCode(CardId.Enterblathnir))
                order = new[] { 1, 2, 3, 4 };
            else return base.OnSelectOption(options);
            foreach (int offset in order)
            {
                int index = options.IndexOf(Util.GetStringId(link.ActivateId, offset));
                if (index >= 0) return index;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(CardId.Parade) && desc == Util.GetStringId(CardId.Parade, 3))
                    return false; // The question asks to give the fighter to the opponent.
                if (link.IsActivateCode(CardId.Zelos) && desc == Util.GetStringId(CardId.Zelos, 0))
                    return DefaultCheckWhetherBotCanSearch();
                if (link.IsActivateCode(CardId.Gray) && desc == Util.GetStringId(CardId.Gray, 2))
                    return FreeZone();
            }
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (!AI.HaveSelectedPosition() && positions.Contains(CardPosition.FaceUpDefence)
                && (Duel.Player == 1 || Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                && (cardId == CardId.Derringer || cardId == CardId.Blaster || cardId == CardId.TypeL || cardId == CardId.T301 || cardId == CardId.PhotonLord))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private int[] DeployOrder()
        {
            if (ZelosUp() && !Field(CardId.Derringer) && !_derringerUsed)
                return new[] { CardId.Derringer, CardId.Metal, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran };
            if (ZelosUp() && Enemy.GetSpellCount() > 0 && Duel.Player == 0)
                return new[] { CardId.Tetran, CardId.Metal, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Derringer };
            return new[] { CardId.Metal, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Derringer, CardId.Tetran };
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || cards.Count == 0) return null;
            if (source == CardId.Metal && hint == HintMsg.ToGrave)
                return MetalCost(cards, min, max, cancelable);
            if (source == CardId.Metal && hint == HintMsg.Destroy)
                return MetalTargets(cards, min, max);
            if (min > 1) return null;
            if (hint == HintMsg.Confirm)
            {
                if (source == CardId.Gray)
                {
                    ClientCard reveal = RevealForGray(cards);
                    return reveal == null ? null : new[] { reveal };
                }
                if (source == CardId.Derringer) return Prefer(cards, min, max, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran, CardId.Metal, CardId.Derringer);
            }
            if (hint == HintMsg.AddToHand)
            {
                switch (source)
                {
                    case CardId.Gray: return Prefer(cards, min, max, GrayTargets().ToArray());
                    case CardId.Pathfinder:
                    case CardId.Terraforming: return Prefer(cards, min, max, CardId.Zelos);
                    case CardId.Zelos: return Prefer(cards, min, max, CardId.Rush);
                    case CardId.Derringer: return Prefer(cards, min, max, SupportOrder());
                    case CardId.Parade:
                        if (!Hand(CardId.Derringer) && !Field(CardId.Derringer) && (Bot.HasInHand(Ships) || ZelosUp()))
                            return Prefer(cards, min, max, CardId.Derringer, CardId.Metal, CardId.Mk3, CardId.Blaster);
                        return Prefer(cards, min, max, CardId.Metal, CardId.Derringer, CardId.Mk3, CardId.Blaster, CardId.Mk2, CardId.Tetran);
                }
            }
            if (hint == HintMsg.SpSummon)
            {
                switch (source)
                {
                    case CardId.Gray:
                        if (!ZelosUp() && !Hand(CardId.Zelos) && Searchable(CardId.Zelos))
                            return Prefer(cards, min, max, CardId.Pathfinder, CardId.Derringer, CardId.Metal, CardId.Mk3, CardId.Blaster, CardId.TypeL);
                        return Prefer(cards, min, max, DeployOrder().Concat(new[] { CardId.TypeL, CardId.T301, CardId.Gray, CardId.Pathfinder }).ToArray());
                    case CardId.Parade:
                        return CanUseGrayAfter(null) ? Prefer(cards, min, max, CardId.Gray, CardId.TypeL, CardId.T301)
                            : Prefer(cards, min, max, CardId.TypeL, CardId.T301, CardId.Gray);
                    case CardId.TypeL:
                        if (cards.Any(c => c.Location == CardLocation.Grave))
                            return Prefer(cards, min, max, ZelosUp() ? CardId.Derringer : CardId.Mk3, CardId.Mk3, CardId.TypeL, CardId.T301, CardId.Gray, CardId.Derringer);
                        return Prefer(cards, min, max, DeployOrder());
                    case CardId.Derringer:
                    case CardId.Zelos:
                    case CardId.Rush: return Prefer(cards, min, max, DeployOrder());
                }
            }
            if (source == CardId.TypeL && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, CardId.T301, CardId.Gray, CardId.TypeL);
            if (source == CardId.Parade && hint == HintMsg.ToField)
            {
                ClientCard rush = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.Rush))
                    .OrderByDescending(c => c.Location == CardLocation.Grave).FirstOrDefault();
                return rush == null ? null : new[] { rush };
            }
            if (source == CardId.Parade && hint == HintMsg.Destroy)
            {
                ClientCard food = ParadeFood(cards).FirstOrDefault();
                return food == null ? Prefer(cards, min, max, CardId.TypeL, CardId.T301, CardId.Mk2, CardId.Tetran, CardId.Pathfinder) : new[] { food };
            }
            if ((source == CardId.Gray || source == CardId.Tetran) && hint == HintMsg.Destroy
                || source == CardId.Enterblathnir && hint == HintMsg.Remove)
            {
                ClientCard target = EnemyTarget(cards);
                if (target != null) return new[] { target };
                // Gray chooses on resolution. If the last enemy card left, float
                // Type-L or send Parade for its graveyard effect when forced.
                return Prefer(cards, min, max, CardId.TypeL, CardId.Parade, CardId.T301, CardId.Tetran, CardId.Mk2);
            }
            return null;
        }

        // SelectSubGroup asks one card at a time, including a finishable offer
        // after the first cost. Preserve Derringer and hand resources if possible.
        private static IList<ClientCard> MetalCost(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            var costs = cards.Where(c => c.Controller == 0 && Ship(c) && c.Id != CardId.Metal)
                .OrderByDescending(c => c.Location == CardLocation.Deck)
                .ThenBy(c => c.Id == CardId.Derringer ? 4 : Array.IndexOf(Revivable, c.Id))
                .GroupBy(c => c.Id).Select(g => g.First()).ToList();
            int useful = costs.Count(c => c.Location == CardLocation.Deck && c.Id != CardId.Derringer);
            int count = Math.Min(max, Math.Max(min, useful));
            if (count < min || costs.Count < count || (count == 0 && !cancelable)) return null;
            return costs.Take(count).ToList();
        }

        private static ClientCard EnemyTarget(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c.Controller == 1)
                .OrderByDescending(c => c.IsFaceup() && c.IsFloodgate())
                .ThenByDescending(LastingThreat)
                .ThenByDescending(c => c.IsFaceup() && c.IsMonsterDangerous())
                .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault();
        }

        private static IList<ClientCard> MetalTargets(IList<ClientCard> cards, int min, int max)
        {
            // Select the enemy first so the next subgroup offer must be a ship.
            ClientCard target = EnemyTarget(cards.Where(c => c.IsFaceup()));
            ClientCard ship = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup() && Ship(c)).OrderBy(c => c.IsCode(CardId.Metal)).ThenBy(c => c.IsCode(CardId.Derringer))
                .ThenBy(c => c.Attack).FirstOrDefault();
            var pair = new[] { target, ship }.Where(c => c != null).Take(max).ToList();
            return pair.Count >= min && pair.Count > 0 ? pair : null;
        }
    }
}
