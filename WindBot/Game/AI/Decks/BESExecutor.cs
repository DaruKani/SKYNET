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
    [Deck("BES", "AI_BES", "Normal")]
    public class BESExecutor : RouteExecutor
    {
        private const int Gray = 18616294;
        private const int Pathfinder = 97526666;
        private const int TypeL = 78910832;
        private const int T301 = 10642488;
        private const int Derringer = 5121528;
        private const int Metal = 41516133;
        private const int Blaster = 84257883;
        private const int Mk3 = 82821760;
        private const int Mk2 = 75937826;
        private const int Tetran = 44954628;
        private const int Zelos = 975299;
        private const int Parade = 4909946;
        private const int Rush = 66947414;
        private const int Terraforming = 73628505;
        private const int PhotonLord = 8165596;
        private const int Enterblathnir = 95113856;
        private const int Gustav = 56910167;

        private static readonly int[] Ships = { Metal, Derringer, Mk3, Blaster, Mk2, Tetran };
        private static readonly int[] Revivable = { Mk3, Blaster, Mk2, Tetran };
        private bool _grayUsed;
        private bool _derringerUsed;
        private bool _normalAttempted;

        public BESExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, PhotonLord, () => Ready() && Respond()
                && Duel.GetCurrentChainCard().IsMonster());
            AddExecutor(ExecutorType.Activate, T301, () => Ready() && FreeZone());
            AddExecutor(ExecutorType.Activate, TypeL, ViperEffect);
            AddExecutor(ExecutorType.Activate, Gray, GrayEffect);
            AddExecutor(ExecutorType.Activate, Pathfinder, NeedPathfinder);
            AddExecutor(ExecutorType.Activate, Tetran, () => Ready() && Enemy.GetSpells().Any(CanTarget));
            AddExecutor(ExecutorType.Activate, Gustav, () => Ready() && Enemy.LifePoints > 0);
            AddExecutor(ExecutorType.Activate, Enterblathnir, () => Ready() && EnemyBoard());

            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () =>
                Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate()));
            AddExecutor(ExecutorType.Activate, Zelos, () => OpeningSpell() && !ZelosUp());
            AddExecutor(ExecutorType.Activate, Parade, () => OpeningSpell() && DefaultCheckWhetherBotCanSearch());
            // Destroying Type-L to launch Gray preserves the right to activate Rush.
            AddExecutor(ExecutorType.Activate, Parade, () => Card.Location == CardLocation.SpellZone
                && Hand(TypeL) && Bot.HasInDeck(Gray) && CanUseGrayAfter(Bot.Hand.First(c => c.IsCode(TypeL)))
                && ParadeEffect());
            AddExecutor(ExecutorType.Summon, Gray, () => CanUseGrayAfter(Card));
            AddExecutor(ExecutorType.Summon, Pathfinder, NeedPathfinder);
            // Reveal the other ship before spending it as an extender or a cost.
            AddExecutor(ExecutorType.Activate, Derringer, () => Card.Location == CardLocation.Hand
                && Ready() && Bot.Hand.Any(c => c != Card && Ship(c)));
            AddExecutor(ExecutorType.Activate, Derringer, DerringerEffect);
            AddExecutor(ExecutorType.SpSummon, Mk3, () => Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.SpSummon, Blaster, () => Enemy.GetMonsterCount() > Bot.GetMonsterCount());
            AddExecutor(ExecutorType.Activate, _CardId.Raigeki, () => Enemy.GetMonsterCount() > 1
                || Enemy.GetMonsterCount() > 0 && Duel.MainPhase.CanBattlePhase
                    && Util.GetTotalAttackingMonsterAttack(0) >= Enemy.LifePoints);
            AddExecutor(ExecutorType.Activate, Rush, BossRush);
            AddExecutor(ExecutorType.Activate, Parade, ParadeEffect);
            AddExecutor(ExecutorType.Activate, Metal, MetalEffect);
            AddExecutor(ExecutorType.Activate, Zelos, () => Card.Location == CardLocation.SpellZone && Card.IsFaceup() && Ready()
                && (ActivateDescription == Util.GetStringId(Zelos, 2) || Bot.HasInHand(Ships)));
            AddExecutor(ExecutorType.Activate, Mk3, RecycleShips);
            AddExecutor(ExecutorType.Summon, Tetran, () => Enemy.GetSpells().Any(CanTarget)
                && Bot.GetFaceupMonsters().Any(TributeForTetran));
            AddExecutor(ExecutorType.Summon, TypeL, () => Duel.MainPhase.CanBattlePhase
                && (Bot.HasInHand(Ships) || Bot.HasInDeck(Gray, T301)));
            AddExecutor(ExecutorType.Summon, Mk2, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpSummon, Gustav, () => Enemy.LifePoints <= 2000 && Pair(10, Derringer));
            AddExecutor(ExecutorType.SpSummon, Enterblathnir, () => EnemyBoard()
                && (Util.IsOneEnemyBetter() || Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate()))
                && Pair(9, Blaster));
            AddExecutor(ExecutorType.SpSummon, PhotonLord, () => !Field(PhotonLord)
                && !Duel.MainPhase.CanBattlePhase && Pair(8, Mk3));
            FinishRoutes();
        }

        public override bool OnPreActivate(ClientCard card)
        {
            // Clearing the last opposing monster can strand the free summons.
            if (card.IsCode(_CardId.Raigeki) && Duel.Player == 0 && Duel.MainPhase != null
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(Mk3, Blaster)))
                return false;
            return base.OnPreActivate(card);
        }

        private static bool TributeForTetran(ClientCard card)
        {
            return card.Controller == 0 && card.IsFaceup() && card.IsCode(Gray, Pathfinder, TypeL, T301)
                && card.Attack < 1800;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (Duel.Player == 0 && Duel.CurrentChain.Count == 0 && Hand(Tetran) && min == 1 && max == 1)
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
            if (card.IsCode(Gray)) _grayUsed = true;
            if (card.IsCode(Derringer)) _derringerUsed = true;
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
            return Bot.HasInSpellZone(Zelos, notDisabled: true, faceUp: true);
        }

        private bool OpeningSpell()
        {
            return Ready() && (Card.Location == CardLocation.Hand
                || Card.Location == CardLocation.SpellZone && Card.IsFacedown());
        }

        private bool NeedPathfinder()
        {
            return Ready() && !Hand(Zelos) && !ZelosUp() && Searchable(Zelos);
        }

        // A small ordered model of the reachable routes. Choose the reveal
        // using deck counts, then recompute from the actual search offer.
        private IEnumerable<int> GrayTargets()
        {
            if (!ZelosUp() && !Hand(Zelos) && Bot.HasInDeck(Zelos))
                yield return Pathfinder;
            if (!Hand(Derringer) && !Field(Derringer) && (Bot.HasInHand(Ships) || ZelosUp()))
                yield return Derringer;
            if (!Hand(Metal) && !Field(Metal))
                yield return Metal;
            if (Bot.HasInHand(Ships))
            {
                // A small search unlocks any Machine already in hand.
                yield return TypeL;
                yield return Pathfinder;
                yield return T301;
                yield return Gray;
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
            return !_grayUsed && DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIdIsNegated(Gray)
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
            if (!ZelosUp() && !Hand(Zelos)) return new[] { Zelos, Parade, Rush };
            if (!Field(Parade) && !Hand(Parade)) return new[] { Parade, Rush, Zelos };
            if (!Field(Rush) && !Hand(Rush)) return new[] { Rush, Parade, Zelos };
            return new[] { Parade, Zelos, Rush };
        }

        private bool WantSupport()
        {
            return DefaultCheckWhetherBotCanSearch() && SupportOrder()
                .Any(id => !(id == Rush && _normalAttempted) && !Field(id) && !Hand(id) && Bot.HasInDeck(id));
        }

        private bool DerringerEffect()
        {
            if (!Ready() || _derringerUsed || Card.Location != CardLocation.MonsterZone
                || Duel.LastChainPlayer == 0) return false;
            if (FreeZone() && Bot.HasInGraveyard(Revivable)) return true;
            if (!DefaultCheckWhetherBotCanSearch() || !Bot.HasInDeck(Parade, Rush, Zelos)) return false;
            // If support is already assembled, wait until Metal has paid its cost.
            return WantSupport() || Duel.Player == 1 || !Hand(Metal);
        }

        private bool BossRush()
        {
            if (OpeningSpell())
            {
                // A face-up Rush turns off normal summons, even on the next turn.
                if (_normalAttempted) return false;
                if (Field(Rush))
                    return Field(Metal) && Bot.GetFaceupMonsters().Count(Ship) >= 2 && Bot.GetSpellCountWithoutField() < 4;
                return Bot.GetFaceupMonsters().Any(Ship) || Hand(Metal)
                    || ZelosUp() && Bot.HasInHand(Ships);
            }
            return Ready() && Card.Location == CardLocation.SpellZone && Card.IsFaceup()
                && Duel.Phase == DuelPhase.End && Bot.HasInDeck(Ships);
        }

        private bool ParadeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return !Field(Rush) && (Grave(Rush) || Bot.HasInDeck(Rush));
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup()) return false;
            return ParadeFood(Bot.Hand.Concat(Bot.GetFaceupMonsters())).Any();
        }

        private IEnumerable<ClientCard> ParadeFood(IEnumerable<ClientCard> cards)
        {
            // Type-L floats even when destroyed in hand. A ship destroyed on
            // the field can instead be replaced by Rush at the End Phase.
            foreach (ClientCard c in cards.Where(c => c.Controller == 0 && c.IsMonster())
                .OrderByDescending(c => c.IsCode(TypeL)).ThenByDescending(c => c.IsCode(T301))
                .ThenByDescending(Machine).ThenByDescending(c => c.Location == CardLocation.Hand)
                .ThenBy(c => c.Data?.Attack ?? 0))
            {
                if (c.Location == CardLocation.Hand && !FreeZone()) continue;
                if (c.IsCode(Metal, Derringer) && Bot.Hand.Count(h => h.IsCode(c.Id)) < 2) continue;
                if (c.Location == CardLocation.MonsterZone && !c.IsCode(TypeL, T301)
                    && !(Ship(c) && Field(Rush))) continue;
                bool grayRoute = Bot.HasInDeck(Gray) && CanUseGrayAfter(c);
                bool viperRoute = Bot.HasInDeck(TypeL) && Duel.MainPhase.CanBattlePhase
                    && Bot.Hand.Any(h => h != c && Ship(h));
                if (!grayRoute && !viperRoute && !(c.IsCode(TypeL) && Bot.HasInDeck(Gray, T301))) continue;
                if (c.IsCode(TypeL, T301, Tetran, Mk2, Mk3, Blaster, Pathfinder)
                    || Bot.Hand.Count(h => h.IsCode(c.Id)) > 1 || grayRoute && !Hand(Metal) && !Field(Metal))
                    yield return c;
            }
        }

        private bool ViperEffect()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.MonsterZone) return FreeZone();
            return (FreeZone() && Bot.Hand.Any(Machine)) || Bot.HasInDeck(T301, Gray);
        }

        private bool RecycleShips()
        {
            if (Card.Location != CardLocation.Grave || !Ready()) return false;
            // Even a spent Derringer can revive a ship on the opposing turn.
            if ((Hand(Derringer) || Field(Derringer)) && Bot.HasInDeck(Ships))
                return false;
            return !Bot.HasInDeck(Ships) || Bot.GetCardCountInDeck(Ships) < 3 && Bot.Graveyard.Count(Ship) >= 4
                || Grave(Metal) && !Bot.HasInDeck(Metal);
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
                return FreeZone() && (Bot.HasInDeck(Derringer, Mk3, Blaster, Mk2, Tetran)
                    || Bot.Hand.Any(c => Ship(c) && c.Id != Metal));
            if (Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer == 0) return false;
            bool replaceable = Field(Rush) || Grave(Gray) && Enemy.GetFieldCount() >= 2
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
            if (link.IsActivateCode(Derringer))
                order = WantSupport() ? new[] { 2, 3 } : new[] { 3, 2 };
            else if (link.IsActivateCode(TypeL))
                order = Bot.HasInHand(Ships) ? new[] { 2, 3 } : new[] { 3, 2 };
            else if (link.IsActivateCode(Enterblathnir))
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
                if (link.IsActivateCode(Parade) && desc == Util.GetStringId(Parade, 3))
                    return false; // The question asks to give the fighter to the opponent.
                if (link.IsActivateCode(Zelos) && desc == Util.GetStringId(Zelos, 0))
                    return DefaultCheckWhetherBotCanSearch();
                if (link.IsActivateCode(Gray) && desc == Util.GetStringId(Gray, 2))
                    return FreeZone();
            }
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (!AI.HaveSelectedPosition() && positions.Contains(CardPosition.FaceUpDefence)
                && (Duel.Player == 1 || Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                && (cardId == Derringer || cardId == Blaster || cardId == TypeL || cardId == T301 || cardId == PhotonLord))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private int[] DeployOrder()
        {
            if (ZelosUp() && !Field(Derringer) && !_derringerUsed)
                return new[] { Derringer, Metal, Mk3, Blaster, Mk2, Tetran };
            if (ZelosUp() && Enemy.GetSpellCount() > 0 && Duel.Player == 0)
                return new[] { Tetran, Metal, Mk3, Blaster, Mk2, Derringer };
            return new[] { Metal, Mk3, Blaster, Mk2, Derringer, Tetran };
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || cards.Count == 0) return null;
            if (source == Metal && hint == HintMsg.ToGrave)
                return MetalCost(cards, min, max, cancelable);
            if (source == Metal && hint == HintMsg.Destroy)
                return MetalTargets(cards, min, max);
            if (min > 1) return null;
            if (hint == HintMsg.Confirm)
            {
                if (source == Gray)
                {
                    ClientCard reveal = RevealForGray(cards);
                    return reveal == null ? null : new[] { reveal };
                }
                if (source == Derringer) return Prefer(cards, min, max, Mk3, Blaster, Mk2, Tetran, Metal, Derringer);
            }
            if (hint == HintMsg.AddToHand)
            {
                switch (source)
                {
                    case Gray: return Prefer(cards, min, max, GrayTargets().ToArray());
                    case Pathfinder:
                    case Terraforming: return Prefer(cards, min, max, Zelos);
                    case Zelos: return Prefer(cards, min, max, Rush);
                    case Derringer: return Prefer(cards, min, max, SupportOrder());
                    case Parade:
                        if (!Hand(Derringer) && !Field(Derringer) && (Bot.HasInHand(Ships) || ZelosUp()))
                            return Prefer(cards, min, max, Derringer, Metal, Mk3, Blaster);
                        return Prefer(cards, min, max, Metal, Derringer, Mk3, Blaster, Mk2, Tetran);
                }
            }
            if (hint == HintMsg.SpSummon)
            {
                switch (source)
                {
                    case Gray:
                        if (!ZelosUp() && !Hand(Zelos) && Searchable(Zelos))
                            return Prefer(cards, min, max, Pathfinder, Derringer, Metal, Mk3, Blaster, TypeL);
                        return Prefer(cards, min, max, DeployOrder().Concat(new[] { TypeL, T301, Gray, Pathfinder }).ToArray());
                    case Parade:
                        return CanUseGrayAfter(null) ? Prefer(cards, min, max, Gray, TypeL, T301)
                            : Prefer(cards, min, max, TypeL, T301, Gray);
                    case TypeL:
                        if (cards.Any(c => c.Location == CardLocation.Grave))
                            return Prefer(cards, min, max, ZelosUp() ? Derringer : Mk3, Mk3, TypeL, T301, Gray, Derringer);
                        return Prefer(cards, min, max, DeployOrder());
                    case Derringer:
                    case Zelos:
                    case Rush: return Prefer(cards, min, max, DeployOrder());
                }
            }
            if (source == TypeL && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, T301, Gray, TypeL);
            if (source == Parade && hint == HintMsg.ToField)
            {
                ClientCard rush = cards.Where(c => c.Controller == 0 && c.IsCode(Rush))
                    .OrderByDescending(c => c.Location == CardLocation.Grave).FirstOrDefault();
                return rush == null ? null : new[] { rush };
            }
            if (source == Parade && hint == HintMsg.Destroy)
            {
                ClientCard food = ParadeFood(cards).FirstOrDefault();
                return food == null ? Prefer(cards, min, max, TypeL, T301, Mk2, Tetran, Pathfinder) : new[] { food };
            }
            if ((source == Gray || source == Tetran) && hint == HintMsg.Destroy
                || source == Enterblathnir && hint == HintMsg.Remove)
            {
                ClientCard target = EnemyTarget(cards);
                if (target != null) return new[] { target };
                // Gray chooses on resolution. If the last enemy card left, float
                // Type-L or send Parade for its graveyard effect when forced.
                return Prefer(cards, min, max, TypeL, Parade, T301, Tetran, Mk2);
            }
            return null;
        }

        // SelectSubGroup asks one card at a time, including a finishable offer
        // after the first cost. Preserve Derringer and hand resources if possible.
        private static IList<ClientCard> MetalCost(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            var costs = cards.Where(c => c.Controller == 0 && Ship(c) && c.Id != Metal)
                .OrderByDescending(c => c.Location == CardLocation.Deck)
                .ThenBy(c => c.Id == Derringer ? 4 : Array.IndexOf(Revivable, c.Id))
                .GroupBy(c => c.Id).Select(g => g.First()).ToList();
            int useful = costs.Count(c => c.Location == CardLocation.Deck && c.Id != Derringer);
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
                && c.IsFaceup() && Ship(c)).OrderBy(c => c.IsCode(Metal)).ThenBy(c => c.IsCode(Derringer))
                .ThenBy(c => c.Attack).FirstOrDefault();
            var pair = new[] { target, ship }.Where(c => c != null).Take(max).ToList();
            return pair.Count >= min && pair.Count > 0 ? pair : null;
        }
    }
}
