using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The Azamina variant reuses these Forest prompts but starts its own Fusion
    // priorities before registering the common Synchro lines.
    [Deck("WhiteForest", "AI_WhiteForest")]
    public class WhiteForestExecutor : RouteExecutor
    {
        protected const int Astellar = 25592142;
        protected const int Silvy = 98385955;
        protected const int Rucia = 24779554;
        protected const int Elzette = 61980241;
        protected const int AzaminaElzette = 38648860;
        protected const int Diabellze = 60145298;
        protected const int Vengeance = 23151193;
        protected const int Witch = 4398189;
        protected const int Tales = 99289828;
        protected const int Woes = 62995268;
        protected const int Spoils = 3496543;
        protected const int Morrian = 53329234;
        protected const int Curse = 64998567;
        protected const int Filia = 78293584;
        protected const int Rciela = 77313225;
        protected const int Silvera = 41924516;
        protected const int Diabell = 14307929;
        protected const int Baronne = 84815190;
        protected const int TriEdge = 52445243;
        private const int Malong = 93125329;
        private const int Coral = 42566602;

        // A paid cost can trigger Astellar and the reset even if the search is
        // negated. Only observed links count as uses. Recheck the zones for results.
        private readonly HashSet<int> _started = new HashSet<int>();
        private readonly HashSet<int> _graveEffects = new HashSet<int>();
        private ClientCard _spentBaronne;

        public WhiteForestExecutor(GameAI ai, Duel duel) : this(ai, duel, true)
        {
        }

        protected WhiteForestExecutor(GameAI ai, Duel duel, bool pure) : base(ai, duel)
        {
            if (pure)
            {
                RegisterForest();
                FinishRoutes();
            }
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null)
            {
                if (card.Location == CardLocation.Grave)
                    _graveEffects.Add(card.Id);
                else
                    _started.Add(card.Id);
            }
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _started.Clear();
            _graveEffects.Clear();
            if (Duel.Turn <= 1)
                _spentBaronne = null;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Baronne) &&
                link.ActivateDescription == Util.GetStringId(Baronne, 1) &&
                link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup())
                _spentBaronne = link.RelatedCard;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == _spentBaronne && currentLocation != (int)CardLocation.MonsterZone)
                _spentBaronne = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == _spentBaronne && (currentPosition & (int)CardPosition.FaceDown) != 0)
                _spentBaronne = null;
        }

        protected bool Used(int id)
        {
            return _started.Contains(id);
        }

        protected bool UsedGrave(int id)
        {
            return _graveEffects.Contains(id);
        }

        protected bool Backrow(int id)
        {
            return Bot.HasInHandOrInSpellZone(id);
        }

        protected IEnumerable<ClientCard> Costs()
        {
            return Bot.GetSpells().Concat(Bot.Hand.Where(c => c.IsSpell() || c.IsTrap()));
        }

        private bool CanReset(ClientCard c)
        {
            return c.IsCode(Tales, Woes, Spoils) && !UsedGrave(c.Id);
        }

        private bool HasLevel(int level, bool tuner)
        {
            return Bot.GetFaceupMonsters().Any(c => c.Level == level && c.IsTuner() == tuner);
        }

        private bool CanFlip()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link) && !c.HasType(CardType.Token));
        }

        protected bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        protected void RegisterForest()
        {
            AddExecutor(ExecutorType.Activate, Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, Vengeance, VengeanceEffect);
            AddExecutor(ExecutorType.Activate, Silvera, () => Ready() && CanFlip());
            AddExecutor(ExecutorType.Activate, Diabell, QueenEffect);
            AddExecutor(ExecutorType.Activate, Morrian, MorrianEffect);
            AddExecutor(ExecutorType.Activate, Curse, CurseEffect);
            AddExecutor(ExecutorType.Activate, Woes, WoesEffect);
            AddExecutor(ExecutorType.Activate, Rciela, () => CanSearch() && Costs().Any());
            AddExecutor(ExecutorType.Activate, TriEdge, () => Ready() && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, Malong, () => Ready() && (Card.Location == CardLocation.Grave
                ? EnemyBoard() : MalongAdjustment(Card) != 0));
            AddExecutor(ExecutorType.Activate, Coral, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanDraw() : EnemyBoard() && Bot.Hand.Count > 0));

            // First turn an existing pair into Rciela before spending Tales.
            // Her cost resets Tales and can revive the Astellar just used.
            AddExecutor(ExecutorType.Activate, Astellar, AstellarEffect);
            AddExecutor(ExecutorType.Activate, Silvy, SilvyEffect);
            AddExecutor(ExecutorType.SpSummon, Baronne, SummonBaronne);
            AddExecutor(ExecutorType.SpSummon, Rciela, () => !Used(Rciela) && Costs().Any() &&
                DefaultCheckWhetherBotCanSearch() && Synchro(6, Astellar, AzaminaElzette, Silvy, Elzette, Rucia));

            AddExecutor(ExecutorType.Activate, Witch, WitchEffect);
            AddExecutor(ExecutorType.Summon, Astellar, () => !Used(Astellar) && Costs().Any() &&
                Bot.HasInDeck(Silvy, Rucia));
            AddExecutor(ExecutorType.Summon, Silvy, () => !Used(Silvy) || HasLevel(2, false));
            AddExecutor(ExecutorType.Activate, Tales, () => Ready() && (Card.Location == CardLocation.Grave ||
                DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.SpSummon, Diabell, () => !Field(Diabell) && Synchro(8,
                Rciela, Astellar, AzaminaElzette, Elzette, Silvera, Coral, Malong));
            AddExecutor(ExecutorType.Activate, AzaminaElzette, AzaminaElzetteEffect);
            AddExecutor(ExecutorType.Activate, Elzette, () => Ready() && (Card.Location == CardLocation.Grave ||
                Costs().Any() && (DefaultCheckWhetherBotCanSearch() || HasLevel(4, true) || HasLevel(6, true))));
            AddExecutor(ExecutorType.Activate, Rucia, RuciaEffect);
            AddExecutor(ExecutorType.Summon, Rucia, () => HasLevel(2, false) || HasLevel(6, false));
            AddExecutor(ExecutorType.Summon, AzaminaElzette, CanNormalTwo);
            AddExecutor(ExecutorType.Summon, Elzette, CanNormalTwo);
            AddExecutor(ExecutorType.Summon, Astellar, CanNormalTwo);

            AddExecutor(ExecutorType.Activate, Filia, () => Ready() && (Card.Location == CardLocation.Removed ||
                DefaultCheckWhetherBotCanSearch() || Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.Activate, Diabellze, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || Costs().Any()));
            AddExecutor(ExecutorType.Activate, Spoils, SpoilsEffect);
            AddExecutor(ExecutorType.SpSummon, TriEdge, () => !Used(TriEdge) && !Field(TriEdge) &&
                (HasLevel(4, true) && (Field(Diabell) || Used(Rciela) || CanReviveTuner() ||
                Bot.GetFaceupMonsters().Count(c => c.IsTuner() && c.Level == 4) > 1)) &&
                Synchro(6, Elzette, Rucia, AzaminaElzette, Silvy, Astellar));
            AddExecutor(ExecutorType.SpSummon, Silvera, () => !Field(Silvera) && CanFlip() &&
                Synchro(6, Elzette, AzaminaElzette, Silvy, Astellar, Rucia));
            AddExecutor(ExecutorType.SpSummon, Coral, () => EnemyBoard() && Bot.Hand.Count > 0 &&
                !Field(Coral) && Synchro(6, AzaminaElzette, Silvy, Astellar, Elzette, Rucia));
            AddExecutor(ExecutorType.SpSummon, Malong, () => EnemyBoard() && Bot.GetMonsterCount() >= 3 &&
                Synchro(6, Elzette, Silvy, Astellar, Rucia));
            AddExecutor(ExecutorType.SpSummon, Rciela, () => !Field(Rciela) &&
                Synchro(6, AzaminaElzette, Silvy, Astellar, Elzette, Rucia));
            AddExecutor(ExecutorType.SpellSet, Woes, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, Morrian, DefaultSpellSet);
        }

        private bool CanNormalTwo()
        {
            return HasLevel(4, true) || HasLevel(6, true) || Backrow(Tales) || Hand(Rucia);
        }

        protected virtual bool SummonBaronne()
        {
            return !Field(Baronne) && Synchro(10, TriEdge, Silvy, Rucia, Elzette, Astellar, AzaminaElzette, Diabell);
        }

        private bool BaronneEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Baronne, 2) ||
                ActivateDescription == -1 && Duel.Phase == DuelPhase.Standby && !Respond())
                return Card == _spentBaronne && (Grave(Vengeance) || Grave(Diabell) && Costs().Any() ||
                    Grave(Silvera) && CanFlip() || Grave(Diabellze) && !Field(Diabellze));
            if (ActivateDescription == Util.GetStringId(Baronne, 1))
                return Respond();
            if (ActivateDescription == Util.GetStringId(Baronne, 0))
                return EnemyBoard();
            return ActivateDescription == -1 && (Respond() ||
                Duel.Player == 0 && Duel.CurrentChain.Count == 0 && EnemyBoard());
        }

        // Keep level 6 for the usual climb unless a changed level or an
        // unusual non-Tuner would enable an immediate level 8 or 10 instead.
        private int MalongAdjustment(ClientCard malong)
        {
            if (malong == null || malong.Location != CardLocation.MonsterZone || Duel.Player != 0)
                return 0;
            foreach (int target in new[] { Baronne, Diabell })
            {
                if (!Bot.HasInExtra(target) || Field(target))
                    continue;
                int gap = (target == Baronne ? 10 : 8) - malong.Level;
                if (HasLevel(gap, false))
                    return 0;
                if (HasLevel(gap - 1, false))
                    return 1;
                if (HasLevel(gap + 1, false))
                    return -1;
            }
            return 0;
        }

        private bool VengeanceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return !Field(Vengeance) && (Grave(Curse) || Hand(Curse) || Bot.Graveyard.Any(c => c.IsTrap()) ||
                    !Hand(Woes) && !Hand(Morrian));
            return EnemyBoard() && (Duel.Player == 0 || Respond() || Enemy.GetMonsterCount() > 0 ||
                Duel.Phase == DuelPhase.End);
        }

        private bool QueenEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Diabell, 1) || Respond())
                return Respond() && Costs().Any() && (CanFlip() || !Field(Rciela) || Duel.ChainTargets.Contains(Card));
            return Bot.Graveyard.Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool MorrianEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.GetSpellCountWithoutField() < 5;
            return Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && !c.HasType(CardType.Link) &&
                !c.HasType(CardType.Token)) && (Duel.Player == 0 || Respond() || Bot.UnderAttack ||
                    Enemy.GetMonsterCount() > 1 || Duel.ChainTargets.Contains(Card));
        }

        private bool CurseEffect()
        {
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed)
                return CanSearch() && Bot.HasInDeck(Filia);
            int threats = Enemy.GetFaceupMonsters().Count + Enemy.GetSpells().Count(c => c.IsFaceup());
            return Ready() && (threats >= 2 || threats == 1 && (Bot.UnderAttack || Duel.ChainTargets.Contains(Card)));
        }

        private bool WoesEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave || Duel.Player == 0 ||
                CanFlip() || Duel.ChainTargets.Contains(Card) || Duel.Phase == DuelPhase.End);
        }

        private bool AstellarEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ||
                Costs().Any() && Bot.HasInDeck(Silvy, Rucia, _CardId.EffectVeiler));
        }

        private bool CanReviveTuner()
        {
            return (Grave(Silvy) && !UsedGrave(Silvy) || Grave(Rucia) && !UsedGrave(Rucia)) &&
                Bot.HasInGraveyard(new[] { Rciela, Silvera, Diabell });
        }

        private bool RecycleSynchro()
        {
            if (Respond() && Duel.ChainTargets.Any(c => c.Controller == 0 && c.IsFaceup() &&
                c.Location == CardLocation.MonsterZone && c.IsCode(Rciela, Silvera, Diabell)))
                return true;
            if (!CanReviveTuner() || Duel.CurrentChain.Count != 0)
                return false;
            if (Duel.Player == 1)
                return Grave(Elzette) && !UsedGrave(Elzette) && Duel.Phase == DuelPhase.End;
            return (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                (HasLevel(6, false) || HasLevel(2, false) && !HasLevel(4, true) && !HasLevel(6, true));
        }

        private bool SilvyEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ? RecycleSynchro() :
                DefaultCheckWhetherBotCanSearch());
        }

        private bool RuciaEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return RecycleSynchro();
            if (Card.Location == CardLocation.Hand)
                return HasLevel(2, false) || HasLevel(6, false) || Hand(Elzette) || Costs().Any(CanReset);
            return DefaultCheckWhetherBotCanDraw() && Costs().Any(CanReset);
        }

        protected virtual bool AzaminaElzetteEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return CanSearch();
            return Ready() && Card.Location == CardLocation.Hand &&
                (HasLevel(4, true) || HasLevel(6, true) || Hand(Astellar) || Hand(Silvy) ||
                Hand(Rucia) || Backrow(Tales) || Hand(Diabellze));
        }

        protected virtual bool WitchEffect()
        {
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Ready() && Field(Diabell) && !Field(Baronne) && HasLevel(2, false) &&
                    !HasLevel(2, true) && (Hand(Diabellze) || Field(Diabellze)) && Bot.HasInExtra(Baronne);
            return CanSearch() && !Field(Witch);
        }

        protected virtual bool SpoilsEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ||
                Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (Hand(Diabellze) || Hand(Astellar) && Costs().Any(c => c != Card) ||
                Hand(Silvy) && !Used(Silvy) || Hand(Rucia) && HasLevel(2, false)));
        }

        // Recompute the next search from the live board. Having paid Tales is
        // different from having already used its search, including after Ash.
        protected virtual int[] SearchOrder(int source)
        {
            switch (source)
            {
                case Silvy:
                    if (!HasLevel(2, false) && !Backrow(Witch) && !Used(Witch) && !Hand(AzaminaElzette))
                        return new[] { Witch, Tales, Woes, Spoils };
                    if (!Used(Tales) && !Backrow(Tales))
                        return new[] { Tales, Woes, Witch, Spoils };
                    return new[] { Woes, Spoils, Witch, Tales };
                case Witch:
                    if (Field(Silvy) && !HasLevel(2, false))
                        return new[] { AzaminaElzette, Elzette, Astellar, Diabellze };
                    if (!Used(Astellar) && !Hand(Astellar) && !Used(Silvy) && !Field(Silvy))
                        return new[] { Astellar, Elzette, Silvy, AzaminaElzette };
                    if (Hand(Astellar) && !Used(Astellar))
                        return new[] { Elzette, AzaminaElzette, Rucia, Diabellze };
                    return new[] { Elzette, Diabellze, AzaminaElzette, Silvy };
                case Elzette:
                    if (!Used(Silvy) && !Field(Silvy) && !Hand(Silvy))
                        return new[] { Silvy, Rucia, AzaminaElzette, Diabellze };
                    if (Field(Diabell) && !Field(Witch) && !Hand(Rucia))
                        return new[] { Rucia, Diabellze, AzaminaElzette, Silvy };
                    return new[] { Diabellze, Rucia, AzaminaElzette, Silvy };
                case Rciela:
                    if (Grave(AzaminaElzette) && !Used(Tales) && !Backrow(Tales))
                        return Backrow(Morrian) && !Used(Elzette) && !Hand(Elzette)
                            ? new[] { Elzette, Tales, Woes, Diabellze } : new[] { Tales, Elzette, Woes, Diabellze };
                    if (Used(Elzette) && Used(Witch) && !Hand(Diabellze))
                        return new[] { Diabellze, Woes, AzaminaElzette, Tales };
                    if (!Backrow(Woes) && (Grave(Astellar) || Grave(Tales) || Backrow(Tales) || Hand(AzaminaElzette)))
                        return new[] { Woes, Tales, Elzette, AzaminaElzette };
                    if (!Used(Elzette) && !Hand(Elzette) && Costs().Any())
                        return new[] { Elzette, Woes, AzaminaElzette, Diabellze };
                    return new[] { AzaminaElzette, Diabellze, Woes, Tales };
                case Tales:
                    if (Used(Elzette) && !Used(AzaminaElzette) && !Hand(AzaminaElzette))
                        return new[] { AzaminaElzette, Rucia, Diabellze, Astellar };
                    if (!Used(Elzette) && !Hand(Elzette) && (Costs().Any(c => c.Id != Tales) ||
                        Field(Diabell) || Field(Rciela)))
                        return new[] { Elzette, AzaminaElzette, Diabellze, Rucia };
                    if (HasLevel(2, false) && !HasLevel(4, true) && !HasLevel(6, true))
                        return new[] { Rucia, Silvy, AzaminaElzette, Astellar };
                    return new[] { AzaminaElzette, Diabellze, Rucia, Silvy };
                case AzaminaElzette:
                    return new[] { Morrian, Spoils, Vengeance };
                case Curse:
                    return new[] { Filia };
                default:
                    return null;
            }
        }

        protected virtual int CostRank(int source, ClientCard c)
        {
            if (source == Rciela && c.Id == Tales && CanReset(c))
                return 0;
            if (source == Elzette && c.Id == Woes && CanReset(c))
                return 0;
            if (source == Diabellze && c.Id == Tales && CanReset(c))
                return 0;
            if (c.Id == Morrian && !UsedGrave(Morrian))
                return 1;
            if (CanReset(c))
                return 2;
            if (c.Id == Curse && c.Location == CardLocation.Hand && Bot.HasInDeck(Filia))
                return 3;
            if (c.Id == Witch && Field(Witch) && (source == Elzette || Costs().Count() == 1))
                return 4;
            if (c.Id == Witch && Field(Witch))
                return 10;
            if (c.IsCode(Woes, Tales, Filia, _CardId.CalledByTheGrave))
                return 8;
            return 5;
        }

        protected static IList<ClientCard> Pick(IEnumerable<ClientCard> preferred, int min, int max)
        {
            int need = Math.Max(1, min);
            if (max < need)
                return null;
            List<ClientCard> picks = preferred.Distinct().Take(need).ToList();
            return picks.Count == need ? picks : null;
        }

        private IList<ClientCard> ChooseWoes(IList<ClientCard> cards, int min, int max)
        {
            if (cards.Any(c => c.Location == CardLocation.Extra))
            {
                IList<ClientCard> target = CanFlip() ? Prefer(cards, min, max, Silvera, Diabell, Rciela) :
                    Prefer(cards, min, max, Diabell, Rciela, Silvera);
                if (target != null && target.Count == 1)
                {
                    if (target[0].Id == Diabell)
                        Synchro(8, Rciela, AzaminaElzette, Astellar, Elzette, Silvera);
                    else
                        Synchro(6, AzaminaElzette, Silvy, Astellar, Rucia, Elzette);
                }
                return target;
            }
            if (HasLevel(6, true) || HasLevel(4, true))
                return Prefer(cards, min, max, AzaminaElzette, Astellar, Elzette, Diabellze);
            if (HasLevel(2, false) || !Used(Silvy) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, Silvy, Rucia, Diabellze);
            return Prefer(cards, min, max, Diabellze, Silvy, Astellar, Elzette);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SynchroMaterial || hint == HintMsg.FusionMaterial)
                return null;
            if (hint == HintMsg.Destroy && (source == Baronne || source == Vengeance || source == Coral ||
                source == TriEdge) || source == Malong && hint == HintMsg.ReturnToHand ||
                source == Morrian && hint == HintMsg.Faceup)
                return Threat(cards, min, max);

            IEnumerable<ClientCard> own = cards.Where(c => c.Controller == 0);
            if (hint == HintMsg.ToGrave || hint == HintMsg.Discard && source == Coral)
            {
                if (source == Diabellze && cards.Any(c => c.Location == CardLocation.Deck))
                {
                    if (Bot.HasInDeck(Filia) && !Hand(Filia) && !Hand(Vengeance))
                        return Prefer(cards, min, max, Curse, Vengeance, Morrian, Spoils);
                    return Prefer(cards, min, max, Vengeance, Morrian, Curse, Spoils);
                }
                if (source == Curse)
                    return Prefer(cards, min, max, Astellar, Elzette, Silvy, Rucia, Malong, AzaminaElzette, Rciela);
                if (source == Astellar || source == Elzette || source == Rciela || source == Diabellze ||
                    source == Diabell || source == Rucia || source == Coral)
                    return Pick(own.OrderBy(c => CostRank(source, c)), min, max);
            }
            if (source == Witch && hint == HintMsg.Target)
                return Prefer(cards, min, max, Elzette, Astellar, AzaminaElzette);
            if (source == Vengeance && hint == HintMsg.Remove)
                return Pick(own.OrderByDescending(c => c.IsCode(Filia, Curse))
                    .ThenByDescending(c => c.Location == CardLocation.Grave), min, max);
            if (source == Filia && hint == HintMsg.OperateCard)
                return Hand(Vengeance) || Grave(Vengeance) ? Prefer(cards, min, max, Diabellze, Vengeance) :
                    Prefer(cards, min, max, Vengeance, Diabellze);
            if ((source == Silvy || source == Rucia) && hint == HintMsg.ToDeck)
            {
                IList<ClientCard> rescue = Pick(own.Where(c => c.Location == CardLocation.MonsterZone &&
                    Duel.ChainTargets.Contains(c)), min, max);
                if (rescue != null)
                    return rescue;
                return Prefer(own.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                    Rciela, Silvera, Diabell);
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == Diabell)
                    return Prefer(cards, min, max, Tales, _CardId.CalledByTheGrave, Woes, Witch, Spoils, Filia);
                int[] targets = SearchOrder(source);
                if (targets != null)
                    return Prefer(cards, min, max, targets);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == Baronne)
                    return CanFlip() ? Prefer(cards, min, max, Silvera, Vengeance, Diabell, Diabellze) :
                        Prefer(cards, min, max, Vengeance, Diabell, Diabellze, Rciela, Silvy);
                if (source == Astellar)
                    return Used(Silvy) ? Prefer(cards, min, max, Rucia, Silvy) : Prefer(cards, min, max, Silvy, Rucia);
                if (source == AzaminaElzette)
                    return HasLevel(4, true) || HasLevel(6, true)
                        ? Prefer(cards, min, max, AzaminaElzette, Astellar, Elzette, Diabellze)
                        : Prefer(cards, min, max, Silvy, Astellar, AzaminaElzette, Diabellze, Rucia);
                if (source == Woes)
                    return ChooseWoes(cards, min, max);
                if (source == Spoils)
                    return Prefer(cards, min, max, Diabellze, Astellar, Silvy, Rucia, AzaminaElzette);
                if (source == Diabell || source == Vengeance)
                    return CanFlip() ? Prefer(cards, min, max, Silvera, Rciela, Malong, Coral) :
                        Prefer(cards, min, max, Rciela, Silvera, Coral, Malong);
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Witch, 3))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(Woes, 2))
                return CanFlip() || !Field(Diabell) || !Field(Rciela);
            if (desc == Util.GetStringId(Vengeance, 2))
                return CanFlip() || !Field(Rciela) || Duel.Player == 0;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int summon = options.IndexOf(Util.GetStringId(Spoils, 2));
            if (summon >= 0)
                return summon;
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Malong))
            {
                int adjust = MalongAdjustment(link.RelatedCard);
                int index = options.IndexOf(Util.GetStringId(Malong, adjust < 0 ? 3 : 2));
                if (index >= 0)
                    return index;
            }
            if (link != null && link.IsActivateCode(Filia) && options.Contains(1152))
                return options.IndexOf(1152);
            return base.OnSelectOption(options);
        }
    }
}
