using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The opening determines Cherubini's cost and which pair makes Scythe.
    // Re-evaluate the next transition from live material and chain observations.
    [Deck("PhantomKnights", "AI_PhantomKnights")]
    public class PhantomKnightsExecutor : RouteExecutor
    {
        private const int Decayed = 46072770, Soleret = 83566725, Scales = 25538345;
        private const int Boots = 36426778, Ancient = 90432163, Greaves = 88544390;
        private const int Reinforcement = 32807846, Foolish = 81439173, RankUp = 62104532;
        private const int Eldam = 54143349, Swen = 80538047, Typhoon = 5318639;
        private const int Fog = 25542642, Veil = 85257384;
        private const int Cherubini = 58699500, Bardiche = 26692769, Scythe = 78449284;
        private const int Shaman = 16237004, BreakSword = 62709239;
        private const int Rebellion = 16195942, Requiem = 1621413, FourDragons = 90091224;
        private const int Ophion = 91279700, Karmael = 77675029;
        private const int Masquerena = 65741786, LittleKnight = 29301450;

        private static readonly int[] Knights = { Decayed, Soleret, Scales, Boots, Ancient, Greaves };
        private static readonly int[] Revival = { Decayed, Soleret, Scales, Ancient, Greaves, Boots };
        private static readonly int[] SpentBodies = { Shaman, BreakSword, Scythe, Greaves, Soleret, Boots, Ancient, Decayed, Scales };
        private readonly HashSet<int> _graveUses = new HashSet<int>();
        private bool _veilActivated;
        private bool _scalesDiscard;
        private bool _cherubiniUsed;
        private bool _scytheUsed;
        private bool _madeRequiem;
        private bool _fourSelectedOwn;
        private ClientCard _rankAsLevel;
        private int _summon;

        public PhantomKnightsExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Requiem, RequiemEffect);
            AddExecutor(ExecutorType.Activate, Karmael, () => Ready() && Respond() && !Effect(0));
            AddExecutor(ExecutorType.Activate, LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, FourDragons, FourDragonsEffect);
            AddExecutor(ExecutorType.Activate, Bardiche, BardicheEffect);
            AddExecutor(ExecutorType.Activate, Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, Typhoon, DefaultMysticalSpaceTyphoon);
            AddExecutor(ExecutorType.Activate, Typhoon, ClearForEldam);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, ClearForEldam);
            AddExecutor(ExecutorType.Activate, Eldam, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Swen, () => Ready() && Searchable(Typhoon));

            AddExecutor(ExecutorType.Activate, Cherubini, CherubiniCost);
            AddExecutor(ExecutorType.Activate, Scythe, ScytheEffect);
            AddExecutor(ExecutorType.Activate, Shaman, ShamanEffect);
            AddExecutor(ExecutorType.Activate, Boots, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Scales, ScalesEffect);
            AddExecutor(ExecutorType.Activate, Ancient, () => InGrave() && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Decayed, CloakEffect);
            AddExecutor(ExecutorType.Activate, Greaves, GreavesEffect);
            AddExecutor(ExecutorType.Activate, Fog, FogEffect);
            AddExecutor(ExecutorType.Activate, Veil, VeilEffect);
            AddExecutor(ExecutorType.Activate, Soleret, SoleretEffect);
            AddExecutor(ExecutorType.Activate, RankUp, RankUpEffect);
            AddExecutor(ExecutorType.Activate, BreakSword, BreakSwordEffect);

            AddExecutor(ExecutorType.SpSummon, Soleret, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpSummon, Eldam, () => Bot.GetMonsterCount() == 0 && (Live(Swen) || Hand(Decayed)));
            AddExecutor(ExecutorType.SpSummon, Swen, () => Field(Eldam) || (!_cherubiniUsed && !Hand(Boots) && Bodies(3).Count == 1));
            AddExecutor(ExecutorType.SpSummon, Boots, () => !Complete() && Bodies(3).Count == 1);
            AddExecutor(ExecutorType.SpellSet, Veil, () => NeedVeil() && !Bot.HasInSpellZone(Veil));
            foreach (int id in new[] { Rebellion, Cherubini, Scythe, Bardiche, Shaman, Masquerena, BreakSword, FourDragons })
                AddExecutor(ExecutorType.SpSummon, id, NextSummon);

            AddExecutor(ExecutorType.Activate, Reinforcement, ReinforcementEffect);
            AddExecutor(ExecutorType.Summon, Decayed, NormalSummon);
            AddExecutor(ExecutorType.Summon, Scales, () => Bot.Hand.Count > 1 && NormalSummon());
            AddExecutor(ExecutorType.Activate, Foolish, () => Ready() && !Complete() && Bodies(3).Count < 2
                && (DefaultCheckWhetherBotCanSearch() || Grave(Boots) || Grave(Ancient)));
            AddExecutor(ExecutorType.Activate, Decayed, () => Card.Location == CardLocation.Hand && Ready() && NormalSummon());
            foreach (int id in new[] { Soleret, Ancient, Greaves, Boots })
                AddExecutor(ExecutorType.Summon, id, NormalSummon);
            AddExecutor(ExecutorType.Summon, Scales, () => Bot.Hand.Count == 1 && NormalSummon());
            AddExecutor(ExecutorType.Summon, Eldam, () => NormalSummon() && Hand(Swen) && Searchable(Typhoon));
            AddExecutor(ExecutorType.Summon, Swen, () => NormalSummon() && Hand(Eldam) && Searchable(Typhoon));
            AddExecutor(ExecutorType.Activate, Ancient, () => !InGrave() && Ready() && Field(Requiem) && Duel.Turn > 1);
            AddExecutor(ExecutorType.Activate, Rebellion, () => Ready() && !HasRankUp() && !Field(Scythe));
            FinishRoutes();
        }

        // An activation can spend an effect without adding a card to our board.
        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.Grave)
                _graveUses.Add(card.Id);
            if (card.IsCode(Veil) && card.Location == CardLocation.SpellZone)
                _veilActivated = true;
            if (card.IsCode(Scales) && card.Location == CardLocation.MonsterZone)
                _scalesDiscard = true;
            if (card.IsCode(Cherubini))
                _cherubiniUsed = true;
            if (card.IsCode(Scythe) && card.Location == CardLocation.MonsterZone)
                _scytheUsed = true;
            if (card.IsCode(FourDragons))
                _fourSelectedOwn = false;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Decayed)
                && link.ActivateLocation == CardLocation.Grave && !Duel.IsCurrentSolvingChainNegated())
                _rankAsLevel = link.Targets.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup()
                    && c.Location == CardLocation.MonsterZone && c.HasType(CardType.Xyz));
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card != null && card.IsCode(Requiem) && currentControler == 0
                && currentLocation == (int)CardLocation.MonsterZone && previousLocation == (int)CardLocation.Extra)
                _madeRequiem = true;
            if (card == _rankAsLevel && (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone))
                _rankAsLevel = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == _rankAsLevel && card != null && card.IsFacedown())
                _rankAsLevel = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _graveUses.Clear();
            _veilActivated = _scalesDiscard = _cherubiniUsed = _scytheUsed = _fourSelectedOwn = _madeRequiem = false;
            _rankAsLevel = null;
            _summon = 0;
        }

        public override void OnSpSummoning()
        {
            base.OnSpSummoning();
            _summon = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _fourSelectedOwn = false;
            _summon = 0;
        }

        private bool Effect(int offset) { return ActivateDescription == Util.GetStringId(Card.Id, offset); }
        private bool InGrave() { return Card.Location == CardLocation.Grave; }
        private bool HasRankUp() { return Hand(RankUp) || Bot.HasInSpellZone(RankUp); }
        private bool OwnMain() { return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2); }
        private bool Complete() { return Field(Requiem) && (_madeRequiem || Duel.Turn == 1); }

        private bool NeedVeil()
        {
            return !_veilActivated && !Complete() && Bodies(3).Count == 1
                && !(Field(Cherubini) && Field(Shaman));
        }

        private bool TyphoonOpening() { return _cherubiniUsed && Grave(Eldam) && Grave(Swen); }

        private List<ClientCard> Bodies(int level)
        {
            return Bot.GetFaceupMonsters().Where(c => c.Level == level && !c.HasType(CardType.Xyz | CardType.Link | CardType.Token)
                && c.HasAttribute(CardAttribute.Dark)).ToList();
        }

        private bool TornBranch()
        {
            return _veilActivated && !_graveUses.Contains(Fog) && Field(Decayed) && Field(Soleret) && Field(Scythe);
        }

        private bool NeedFogInGrave()
        {
            return OwnMain() && Field(Shaman) && !Field(Scythe) && !Field(Requiem)
                && !_graveUses.Contains(Fog) && !Grave(Fog) && Bot.HasInSpellZone(Fog) && Grave(Scales);
        }

        private bool CanRecycleSword()
        {
            ClientCard sword = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(BreakSword));
            return sword != null && sword.OverlayCount > 0
                && Bot.Graveyard.Count(c => c.IsCode(Knights)) + sword.Overlays.Count(id => Knights.Contains(id)) >= 2;
        }

        // Fixed one-step material model. A failed or interrupted offer leaves no plan behind.
        private IList<ClientCard> PlanMaterials(int id)
        {
            List<ClientCard> threes = Bodies(3);
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            switch (id)
            {
                case Cherubini:
                    if (_cherubiniUsed || Field(Cherubini) || Field(Scythe) || Field(Bardiche) || Field(Requiem))
                        return null;
                    // Under Droll, Boots and Ancient cannot start the graveyard loop.
                    // Go directly to Scythe for a deck summon and Soleret's set instead.
                    if (threes.Count >= 2 && Bot.HasInExtra(Scythe) && !DefaultCheckWhetherBotCanSearch())
                        return null;
                    return Prefer(monsters.Where(c => c.Level == 3).ToList(), 2, 2, Eldam, Swen, Boots, Soleret, Veil, Scales, Decayed, Ancient);
                case Scythe:
                    if (_scytheUsed || Field(Scythe) || Field(Shaman) || Field(Requiem))
                        return null;
                    return Prefer(threes, 2, 2, Boots, Scales, Decayed, Veil, Soleret);
                case Bardiche:
                    if (Field(Bardiche))
                        return null;
                    if (!Field(Cherubini))
                    {
                        if (Field(Scythe) && !DefaultCheckWhetherBotCanSearch() && !HasRankUp())
                            return Prefer(monsters.Where(c => c.IsCode(Scythe) || threes.Contains(c)).ToList(),
                                3, 3, Scythe, Veil, Soleret);
                        return null;
                    }
                    // Keep Scythe for its Rank-Up search except when Soleret already set the spell.
                    if (Field(Shaman))
                        return Prefer(monsters, 2, 2, Cherubini, Shaman);
                    if (TornBranch() && HasRankUp())
                        return Prefer(monsters, 2, 2, Cherubini, Scythe);
                    // If Scythe was negated before it could recruit, keep the Fog Blade set.
                    if (Field(Scythe) && !Field(Rebellion) && !Field(Requiem) && threes.Count == 0
                        && (_scytheUsed || !Bot.HasInMonstersZone(Scythe, notDisabled: true, faceUp: true)))
                        return Prefer(monsters, 2, 2, Cherubini, Scythe);
                    if (threes.Count == 1 && !Field(Scythe) && !Field(Requiem) && !Hand(Decayed))
                        return new[] { monsters.First(c => c.IsCode(Cherubini)), threes[0] };
                    return null;
                case Shaman:
                    if (Field(Shaman) || Field(Requiem) || (!Bot.HasInBanished(Fog) && !(Field(Bardiche) && Bot.HasInSpellZone(Fog))))
                        return null;
                    return Prefer(threes, 2, 2, Soleret, Veil, Scales, Decayed);
                case Rebellion:
                    if (Field(Requiem) || !(Field(Scythe) || HasRankUp() || Duel.Turn > 1))
                        return null;
                    return Prefer(Bodies(4), 2, 2, Ancient, Greaves, Scales, Soleret, Decayed);
                case BreakSword:
                    if (Field(BreakSword) || (!EnemyBoard() && !Field(Bardiche)))
                        return null;
                    if (_rankAsLevel != null && _rankAsLevel.Rank == 3 && monsters.Contains(_rankAsLevel)
                        && threes.Count > 0 && Field(Requiem))
                        return new[] { _rankAsLevel, threes.OrderBy(c => c.Id != Soleret).First() };
                    if (Field(Scythe) && !Field(Requiem))
                        return null;
                    return Prefer(threes, 2, 2, Soleret, Decayed, Boots, Ancient);
                case Masquerena:
                    if (!Field(Requiem) || !Field(Shaman) || threes.Count == 0 || Field(Masquerena))
                        return null;
                    return new[] { monsters.First(c => c.IsCode(Shaman)), threes.OrderBy(c => c.Id != Greaves).First() };
                case FourDragons:
                    if (Field(FourDragons) || (Complete() && (Duel.Turn == 1 || !EnemyBoard())))
                        return null;
                    return Prefer(Bodies(4), 2, 2, Soleret, Decayed, Scales, Ancient);
                default:
                    return null;
            }
        }

        private bool NextSummon()
        {
            IList<ClientCard> materials = PlanMaterials(Card.Id);
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            _summon = Card.Id;
            return true;
        }

        private bool NormalSummon()
        {
            return !Complete() && Bodies(3).Count < 2 && !Field(Rebellion);
        }

        private bool ClearForEldam()
        {
            return Ready() && OwnMain() && (Hand(Eldam) || (Field(Eldam) && Hand(Swen)))
                && !Grave(Typhoon) && Enemy.GetSpellCount() > 0;
        }

        private bool ReinforcementEffect()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch() || Complete() || Bodies(3).Count >= 2)
                return false;
            return Bodies(3).Count == 0 ? !Hand(Decayed) && !Hand(Soleret) : !Hand(Boots) && !Field(Boots);
        }

        private bool CherubiniCost()
        {
            // The mill is a cost even through Veiler. Decline the separate destruction substitution.
            return ActivateDescription != 96 && !_cherubiniUsed && Bot.HasInDeck(Knights);
        }

        private bool ScytheEffect()
        {
            if (!Ready())
                return false;
            if (InGrave() || Effect(2))
                return true;
            if (Effect(1) || Field(Rebellion))
                return DefaultCheckWhetherBotCanSearch() && !HasRankUp();
            return Card.OverlayCount > 0;
        }

        private bool ScalesEffect()
        {
            if (!Ready() || Complete())
                return false;
            if (InGrave())
                return !Field(Shaman) || Field(Bardiche);
            return Bot.Hand.Count > 0 && !_scalesDiscard;
        }

        private bool CloakEffect()
        {
            if (!Ready() || Card.Location == CardLocation.Hand)
                return false;
            if (!InGrave())
                return DefaultCheckWhetherBotCanSearch();
            return Field(Scythe) && (Field(Requiem) || (Field(Bardiche) && Grave(Scales)
                && !_graveUses.Contains(Scales) && Bodies(3).Count == 1));
        }

        private bool GreavesEffect()
        {
            if (!Ready() || Complete())
                return false;
            if (InGrave())
                return Hand(Soleret) || (Field(Scythe) && !Field(Shaman) && Bodies(3).Count == 1);
            return Field(Shaman) || (Bodies(3).Count == 1 && !Field(Scythe) && !Hand(Boots)
                && !Field(Soleret) && !Field(Decayed) && !Field(Scales));
        }

        private bool SoleretEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
                return true;
            if ((Field(Cherubini) && Field(Shaman) && Bot.HasInExtra(Bardiche))
                || (!Field(Bardiche) && !Field(Scythe) && !Field(Shaman))
                || (Field(Bardiche) && !Field(Shaman) && Field(Decayed) && Field(Soleret) && Bot.HasInSpellZone(Fog)))
                return false;
            int count = Bodies(3).Count;
            return !Field(Requiem) && !Field(Rebellion)
                && (count >= 2 || (count == 1 && Bodies(4).Count == 1));
        }

        private bool ShamanEffect()
        {
            if (!Ready())
                return false;
            if (Effect(0) || (Card.OverlayCount < 3 && Bot.HasInBanished(Fog)))
                return true;
            if (Card.OverlayCount < 3)
                return false;
            AI.SelectNumber(3);
            return true;
        }

        private bool BardicheEffect()
        {
            if (!Ready())
                return false;
            if (!OwnMain() || Effect(0) || AI.SelectingEffectYn || CurrentTiming != -1)
                return EnemyBoard() || NeedFogInGrave() || (OwnMain() && CanRecycleSword());
            return Bot.GetSpellCountWithoutField() < 5;
        }

        private bool RankUpEffect()
        {
            return Ready() && !Field(Requiem) && Bot.HasInExtra(Requiem)
                && (Field(Rebellion) || Grave(Rebellion) || Bot.HasInBanished(Rebellion));
        }

        private bool BreakSwordEffect()
        {
            if (InGrave() || Effect(1))
                return Ready();
            return Ready() && EnemyBoard() && (CanRecycleSword() || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool RequiemEffect()
        {
            if (!Ready() || !Card.Overlays.Contains(Rebellion))
                return false;
            if (Respond())
                return !Effect(0) && Duel.GetCurrentChainCard().IsMonster();
            return OwnMain() && Duel.Turn > 1 && !Effect(1) && Card.OverlayCount > 1
                && Enemy.GetFaceupMonsters().Any(c => c.Attack >= 1500);
        }

        private bool FogEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
            {
                ClientCard opponent = Respond() ? Duel.GetCurrentChainCard() : Enemy.BattlingMonster;
                return opponent != null && opponent.Controller == 1 && opponent.Location == CardLocation.MonsterZone
                    && opponent.IsFaceup() && opponent.HasType(CardType.Effect) && !opponent.IsDisabled();
            }
            if (Duel.LastChainPlayer == 0)
                return false;
            if (Duel.Player == 1)
                return EnemyBoard() && ((Field(Bardiche) && (Grave(BreakSword) || Grave(Scythe))) || Grave(Bardiche));
            if (!OwnMain() || Field(Requiem) || Duel.CurrentChain.Count != 0)
                return false;
            if (Field(Shaman))
                return Field(Bardiche) && !Field(Scythe) && Grave(Scales);
            if (Field(Scales) && Bodies(3).Count == 1)
                return Field(Scythe) ? Grave(Soleret) : Field(Cherubini) && _scalesDiscard && Grave(Decayed);
            return !Field(Cherubini) && Bodies(3).Count <= 1 && Bot.Graveyard.Any(c => c.IsCode(Knights));
        }

        private bool VeilEffect()
        {
            if (!Ready() || Duel.LastChainPlayer == 0)
                return false;
            if (!InGrave())
                return (OwnMain() && NeedVeil()) || (Duel.Player == 1 && Enemy.BattlingMonster != null);
            return Duel.Player == 1 && EnemyBoard() && Bodies(4).Count >= 2 && Bot.HasInExtra(FourDragons);
        }

        private bool FourDragonsEffect()
        {
            if (!Ready())
                return false;
            if (Respond() && !Effect(0))
                return Bot.HasInExtra(Karmael) || Bot.HasInExtra(Ophion);
            return EnemyBoard() && (Bot.HasInSpellZone(Fog) || Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies)));
        }

        private bool MasquerenaEffect()
        {
            return Ready() && Duel.Player == 1 && EnemyBoard() && Bot.HasInExtra(LittleKnight)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies) && c.HasType(CardType.Effect));
        }

        private bool LittleKnightEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1) || Respond())
                return Enemy.GetFaceupMonsters().Count > 0;
            return EnemyBoard() || Enemy.Graveyard.Count > 0;
        }

        private int[] StarterTargets()
        {
            if (Bodies(3).Count > 0 && !Hand(Boots) && !Field(Boots))
                return new[] { Boots, Decayed, Greaves };
            if (Field(Cherubini) || Hand(Soleret))
                return new[] { Decayed, Scales, Boots };
            return new[] { Soleret, Decayed, Scales, Boots };
        }

        private int[] CherubiniTargets()
        {
            if (Grave(Scales))
                return new[] { Greaves, Ancient, Boots };
            if (Grave(Boots))
                return new[] { Scales, Ancient, Greaves };
            return new[] { Ancient, Boots, Scales };
        }

        private int[] ScytheTargets()
        {
            if (TyphoonOpening())
                return new[] { Scales, Soleret, Decayed };
            if (!_veilActivated)
                return new[] { Soleret, Decayed, Scales };
            if (Grave(Soleret))
                return new[] { Scales, Decayed, Soleret };
            return new[] { Decayed, Soleret, Scales };
        }

        private int[] BardicheTargets()
        {
            if (TyphoonOpening())
                return new[] { Greaves, Scales, Decayed };
            if (!Field(Scythe))
                return new[] { Soleret, Scales, Boots };
            if (Grave(Scales) && !_graveUses.Contains(Scales) && Grave(Decayed))
                return new[] { Scales, Decayed, Boots };
            return new[] { Decayed, Scales, Soleret, Boots };
        }

        private int[] FogTargets()
        {
            if (Duel.Player == 1)
                return Field(Bardiche) ? new[] { BreakSword, Scythe, Bardiche } : new[] { Bardiche, Scythe, BreakSword };
            if (Field(Shaman))
                return new[] { Scales, Decayed, Soleret };
            return Field(Scythe) ? new[] { Soleret, Decayed, Scales } : new[] { Decayed, Scales, Soleret };
        }

        private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int min, int max)
        {
            if (min > 1 || max < 1)
                return null;
            ClientCard choice = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(Fog))
                .ThenByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                .ThenByDescending(c => c.IsCode(Ancient, Greaves))
                .ThenBy(c => c.IsCode(Boots, Veil, Decayed, RankUp))
                .FirstOrDefault();
            return choice == null ? null : new[] { choice };
        }

        private IList<ClientCard> SelectFogTarget(IList<ClientCard> cards, int min, int max)
        {
            // The latest link is Fog itself. The monster we answered can have moved by now.
            ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
            ClientCard target = previous != null && previous.ActivatePlayer == 1 ? previous.RelatedCard : Enemy.BattlingMonster;
            if (target != null && target.Controller == 1 && cards.Contains(target) && min <= 1 && max >= 1)
                return new[] { target };
            return Threat(cards, min, max);
        }

        private IList<ClientCard> SelectFourTargets(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // aux.SelectSameCount offers both fields repeatedly. Stop after the first balanced exchange.
            if (min == 0 && cancelable)
                return new List<ClientCard>();
            if (!_fourSelectedOwn)
            {
                IList<ClientCard> cost = Prefer(cards, min, max, Fog, Shaman, BreakSword, Greaves, Soleret, Boots,
                    Ancient, Decayed, Scales, Scythe, FourDragons);
                if (cost != null)
                {
                    _fourSelectedOwn = true;
                    return cost;
                }
            }
            return Threat(cards, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (zone == CardLocation.Overlay)
            {
                if (source == Scythe)
                    return Prefer(cards, min, max, Boots, Decayed, Scales, Soleret, Veil);
                if (source == Requiem && min <= 1)
                    return cards.OrderBy(c => c.CurrentCode == Rebellion).ThenByDescending(c => c.IsCode(Veil)).Take(1).ToList();
                return null;
            }

            switch (source)
            {
                case Typhoon:
                    return Threat(cards, min, max);
                case Eldam:
                    return Hand(Swen) ? Prefer(cards, min, max, Typhoon, Swen) : Prefer(cards, min, max, Swen, Typhoon);
                case Swen:
                    return Prefer(cards, min, max, Typhoon);
                case Reinforcement:
                    return Prefer(cards, min, max, StarterTargets());
                case Foolish:
                    if (Grave(Boots) || Grave(Ancient))
                        return Prefer(cards, min, max, Scales, Greaves);
                    return Prefer(cards, min, max, Ancient, Boots, Scales);
                case Cherubini:
                    if (zone == CardLocation.Deck)
                        return Prefer(cards, min, max, CherubiniTargets());
                    if (hint == HintMsg.Faceup)
                        return Prefer(cards, min, max, Cherubini);
                    break;
                case Decayed:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, Scythe, Shaman);
                    if (zone == CardLocation.Hand)
                        return Prefer(cards, min, max, Boots, Soleret, Ancient, Veil, Greaves);
                    if (Field(Scythe) && Grave(Greaves))
                        return Prefer(cards, min, max, Soleret, Boots, Greaves);
                    if (Hand(Boots))
                        return Prefer(cards, min, max, Greaves, Soleret, Scales);
                    return Prefer(cards, min, max, Boots, Greaves, Scales);
                case Soleret:
                    if (zone == CardLocation.Deck)
                        return _veilActivated || Hand(Veil) || Bot.HasInSpellZone(Veil)
                            ? Prefer(cards, min, max, RankUp, Veil) : Prefer(cards, min, max, Veil, RankUp);
                    if (hint == HintMsg.Target)
                    {
                        // Raising Scythe's Rank instead of a second Level 3 strands Dark Rebellion.
                        IList<ClientCard> levels = cards.Where(c => c.Level == 3 && !c.HasType(CardType.Xyz)).ToList();
                        int count = Math.Min(2 - Bodies(4).Count, Math.Min(max, levels.Count));
                        if (count >= min && count > 0)
                            return Prefer(levels, count, max, Ancient, Greaves, Scales, Decayed, Soleret, Boots, Veil);
                    }
                    break;
                case Scales:
                    if (zone == CardLocation.Hand)
                        return SelectDiscard(cards, min, max);
                    if (zone == CardLocation.Deck && TyphoonOpening())
                        return Prefer(cards, min, max, Soleret, Decayed, Ancient);
                    if (zone == CardLocation.Deck)
                        return _graveUses.Contains(Ancient) || Grave(Ancient)
                            ? Prefer(cards, min, max, Decayed, Soleret, Fog)
                            : Prefer(cards, min, max, Ancient, Decayed, Boots);
                    break;
                case Ancient:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, Requiem, Rebellion, Bardiche);
                    if (Field(Cherubini) && Field(Scales))
                        return Prefer(cards, min, max, Greaves, Decayed, Soleret);
                    return Prefer(cards, min, max, StarterTargets());
                case Boots:
                    if (_scalesDiscard && !_veilActivated && !Hand(Veil))
                        return Prefer(cards, min, max, Veil, Fog, RankUp);
                    return Prefer(cards, min, max, Fog, RankUp, Veil);
                case Greaves:
                    return Prefer(cards, min, max, Soleret, Decayed, Scales, Ancient, Boots);
                case Fog:
                    if (zone == CardLocation.Grave)
                        return Prefer(cards, min, max, FogTargets());
                    if (hint == HintMsg.Faceup)
                        return SelectFogTarget(cards, min, max);
                    break;
                case Veil:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, FourDragons, Rebellion);
                    if (hint == HintMsg.PosChange)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Revival);
                    break;
                case Scythe:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, RankUp, Decayed, Soleret, Scales, Boots);
                    return Prefer(cards, min, max, ScytheTargets());
                case Shaman:
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Fog, Veil, _CardId.InfiniteImpermanence);
                    return Prefer(cards, min, max, Ancient, Boots, Scales, Decayed, Greaves);
                case Bardiche:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, BardicheTargets());
                    if (hint == HintMsg.Set)
                        return Prefer(cards, min, max, Fog, Veil, RankUp);
                    if (hint == HintMsg.Destroy)
                    {
                        if (NeedFogInGrave())
                            return Prefer(cards, min, max, Fog) ?? Threat(cards, min, max);
                        if (OwnMain() && CanRecycleSword())
                            return Prefer(cards, min, max, BreakSword) ?? Threat(cards, min, max);
                        return Threat(cards, min, max);
                    }
                    break;
                case RankUp:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, Requiem, FourDragons, Rebellion);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Rebellion, FourDragons, Scythe);
                    if (!Field(Rebellion))
                        return Prefer(cards, min, max, Rebellion);
                    return Field(Shaman) ? Prefer(cards, min, max, Greaves, Soleret, Decayed)
                        : Prefer(cards, min, max, Soleret, Greaves, Decayed, Boots);
                case Rebellion:
                case Requiem:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Shaman, BreakSword, Scythe, Rebellion);
                    if (hint == HintMsg.Faceup)
                        return Threat(cards, min, max);
                    break;
                case BreakSword:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Revival);
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, BreakSword, Fog);
                    break;
                case FourDragons:
                    if (hint == HintMsg.Destroy)
                        return SelectFourTargets(cards, min, max, cancelable);
                    if (zone == CardLocation.Extra)
                    {
                        // Ophion has a passive lock. Karmael needs a card in our GY.
                        ChainInfo previous = Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1).LastOrDefault();
                        bool highLevel = previous != null && previous.ActivatePlayer == 1 && previous.ActivateLevel >= 5
                            && previous.HasLocation(CardLocation.Hand | CardLocation.Grave);
                        return highLevel || Bot.Graveyard.Count == 0 ? Prefer(cards, min, max, Ophion, Karmael)
                            : Prefer(cards, min, max, Karmael, Ophion);
                    }
                    break;
                case Masquerena:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, LittleKnight);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, SpentBodies);
                    break;
                case LittleKnight:
                    if (hint == HintMsg.Remove)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, LittleKnight, Shaman, BreakSword, Scythe);
                    break;
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Greaves, 2))
                return Bodies(4).Count == 1 && !Grave(Soleret);
            if (desc == Util.GetStringId(Veil, 2))
                return Duel.Player == 1;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone)
                return base.OnSelectPlace(cardId, player, location, available);
            // Some cores send only a material hint for the non-chain placement.
            int summon = _summon != 0 ? _summon : cardId;
            if ((summon == Cherubini || summon == Bardiche) && (available & Zones.ExtraMonsterZones) != 0)
                return available & Zones.ExtraMonsterZones;
            ClientCard rusty = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Bardiche));
            if (rusty == null)
                return base.OnSelectPlace(cardId, player, location, available);
            int arrows = rusty.GetLinkedZones() & Zones.MainMonsterZones;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            bool revive = Duel.Player == 1 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Fog, Requiem, Veil);
            bool useArrows = revive || summon == BreakSword || summon == Shaman || summon == FourDragons || summon == Masquerena;
            int preferred = available & Zones.MainMonsterZones & (useArrows ? arrows : ~arrows);
            return preferred != 0 ? preferred : available;
        }
    }
}
