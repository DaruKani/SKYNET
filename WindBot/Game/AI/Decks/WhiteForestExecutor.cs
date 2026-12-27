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
        public static class CardId
        {
            // Monsters
            public const int Astellar = 25592142; // Astellar of the White Forest
            public const int Silvy = 98385955; // Silvy of the White Forest
            public const int Elzette = 61980241; // Elzette of the White Forest
            public const int Rucia = 24779554; // Rucia of the White Forest
            public const int AzaminaElzette = 38648860; // Elzette, Azamina of the White Forest
            public const int Diabellze = 60145298; // Diabellze the White Witch
            public const int Vengeance = 23151193; // Diabellstar Vengeance
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Witch = 4398189; // Witch of the White Forest
            public const int Tales = 99289828; // Tales of the White Forest
            public const int Filia = 78293584; // Filia Diabell
            public const int Spoils = 3496543; // Sinful Spoils of the White Forest
            public const int Terraforming = 73628505; // Terraforming
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Woes = 62995268; // Woes of the White Forest
            public const int Morrian = 53329234; // Sinful Spoils of Slumber - Morrian
            public const int Curse = 64998567; // Curse of Diabell
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Rciela = 77313225; // Rciela, Sinister Soul of the White Forest
            public const int Silvera = 41924516; // Silvera, Wolf Tamer of the White Forest
            public const int Diabell = 14307929; // Diabell, Queen of the White Forest
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int TriEdge = 52445243; // Tri-Edge Master
            public const int Malong = 93125329; // Golden Cloud Beast - Malong
            public const int Coral = 42566602; // Coral Dragon
        }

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
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Baronne) &&
                link.ActivateDescription == Util.GetStringId(CardId.Baronne, 1) &&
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
            return c.IsCode(CardId.Tales, CardId.Woes, CardId.Spoils) && !UsedGrave(c.Id);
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
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, CardId.Vengeance, VengeanceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Silvera, () => Ready() && CanFlip());
            AddExecutor(ExecutorType.Activate, CardId.Diabell, QueenEffect);
            AddExecutor(ExecutorType.Activate, CardId.Morrian, MorrianEffect);
            AddExecutor(ExecutorType.Activate, CardId.Curse, CurseEffect);
            AddExecutor(ExecutorType.Activate, CardId.Woes, WoesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rciela, () => CanSearch() && Costs().Any());
            AddExecutor(ExecutorType.Activate, CardId.TriEdge, () => Ready() && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.Malong, () => Ready() && (Card.Location == CardLocation.Grave
                ? EnemyBoard() : MalongAdjustment(Card) != 0));
            AddExecutor(ExecutorType.Activate, CardId.Coral, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanDraw() : EnemyBoard() && Bot.Hand.Count > 0));

            // First turn an existing pair into Rciela before spending Tales.
            // Her cost resets Tales and can revive the Astellar just used.
            AddExecutor(ExecutorType.Activate, CardId.Astellar, AstellarEffect);
            AddExecutor(ExecutorType.Activate, CardId.Silvy, SilvyEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, SummonBaronne);
            AddExecutor(ExecutorType.SpSummon, CardId.Rciela, () => !Used(CardId.Rciela) && Costs().Any() &&
                DefaultCheckWhetherBotCanSearch() && Synchro(6, CardId.Astellar, CardId.AzaminaElzette, CardId.Silvy, CardId.Elzette, CardId.Rucia));

            AddExecutor(ExecutorType.Activate, CardId.Witch, WitchEffect);
            AddExecutor(ExecutorType.Summon, CardId.Astellar, () => !Used(CardId.Astellar) && Costs().Any() &&
                Bot.HasInDeck(CardId.Silvy, CardId.Rucia));
            AddExecutor(ExecutorType.Summon, CardId.Silvy, () => !Used(CardId.Silvy) || HasLevel(2, false));
            AddExecutor(ExecutorType.Activate, CardId.Tales, () => Ready() && (Card.Location == CardLocation.Grave ||
                DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.SpSummon, CardId.Diabell, () => !Field(CardId.Diabell) && Synchro(8,
                CardId.Rciela, CardId.Astellar, CardId.AzaminaElzette, CardId.Elzette, CardId.Silvera, CardId.Coral, CardId.Malong));
            AddExecutor(ExecutorType.Activate, CardId.AzaminaElzette, AzaminaElzetteEffect);
            AddExecutor(ExecutorType.Activate, CardId.Elzette, () => Ready() && (Card.Location == CardLocation.Grave ||
                Costs().Any() && (DefaultCheckWhetherBotCanSearch() || HasLevel(4, true) || HasLevel(6, true))));
            AddExecutor(ExecutorType.Activate, CardId.Rucia, RuciaEffect);
            // Rucia is a Spellcaster and can make Tales live on an empty field.
            AddExecutor(ExecutorType.Summon, CardId.Rucia, () => HasLevel(2, false) || HasLevel(6, false) ||
                Bot.GetMonsterCount() == 0 && Backrow(CardId.Tales) && !Used(CardId.Tales) &&
                DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.AzaminaElzette, CanNormalTwo);
            AddExecutor(ExecutorType.Summon, CardId.Elzette, CanNormalTwo);
            AddExecutor(ExecutorType.Summon, CardId.Astellar, CanNormalTwo);

            AddExecutor(ExecutorType.Activate, CardId.Filia, () => Ready() && (Card.Location == CardLocation.Removed ||
                DefaultCheckWhetherBotCanSearch() || Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.Activate, CardId.Diabellze, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || Costs().Any()));
            AddExecutor(ExecutorType.Activate, CardId.Spoils, SpoilsEffect);
            // Clear a face-up search restriction before trying to draw or
            // search. Silvera turns those monsters face-down without targeting.
            AddExecutor(ExecutorType.SpSummon, CardId.Silvera, () => CanFlipSearchBlocker() &&
                Synchro(6, CardId.Elzette, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            AddExecutor(ExecutorType.SpSummon, CardId.TriEdge, () => !Used(CardId.TriEdge) && !Field(CardId.TriEdge) &&
                (HasLevel(4, true) && (Field(CardId.Diabell) || Used(CardId.Rciela) || CanReviveTuner() ||
                Bot.GetFaceupMonsters().Count(c => c.IsTuner() && c.Level == 4) > 1 ||
                // A 2+4 pair still draws when Rciela cannot pay for a search.
                !Costs().Any() && !CanFlip() && HasLevel(2, false) && DefaultCheckWhetherBotCanDraw())) &&
                Synchro(6, CardId.Elzette, CardId.Rucia, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar));
            AddExecutor(ExecutorType.SpSummon, CardId.Silvera, () => !Field(CardId.Silvera) && CanFlip() &&
                Synchro(6, CardId.Elzette, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            AddExecutor(ExecutorType.SpSummon, CardId.Coral, () => EnemyBoard() && Bot.Hand.Count > 0 &&
                !Field(CardId.Coral) && Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.Rucia));
            AddExecutor(ExecutorType.SpSummon, CardId.Malong, () => EnemyBoard() && Bot.GetMonsterCount() >= 3 &&
                Synchro(6, CardId.Elzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            AddExecutor(ExecutorType.SpSummon, CardId.Rciela, () => !Field(CardId.Rciela) &&
                Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.Rucia));
            AddExecutor(ExecutorType.SpellSet, CardId.Woes, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, CardId.Morrian, DefaultSpellSet);
        }

        private bool CanNormalTwo()
        {
            return HasLevel(4, true) || HasLevel(6, true) || Backrow(CardId.Tales) || Hand(CardId.Rucia);
        }

        protected virtual bool SummonBaronne()
        {
            return !Field(CardId.Baronne) && Synchro(10, CardId.TriEdge, CardId.Silvy, CardId.Rucia, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabell);
        }

        private bool BaronneEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 2) ||
                ActivateDescription == -1 && Duel.Phase == DuelPhase.Standby && !Respond())
                return Card == _spentBaronne && (Grave(CardId.Vengeance) || Grave(CardId.Diabell) && Costs().Any() ||
                    Grave(CardId.Silvera) && CanFlip() || Grave(CardId.Diabellze) && !Field(CardId.Diabellze));
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1))
                return Respond();
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 0))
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
            foreach (int target in new[] { CardId.Baronne, CardId.Diabell })
            {
                if (!Bot.HasInExtra(target) || Field(target))
                    continue;
                int gap = (target == CardId.Baronne ? 10 : 8) - malong.Level;
                if (HasLevel(gap, false))
                    return 0;
                if (HasLevel(gap - 1, false))
                    return 1;
                if (HasLevel(gap + 1, false))
                    return -1;
            }
            return 0;
        }

        private bool LastingTarget(ClientCard target)
        {
            // Destroying an activated Normal or Quick-Play Spell does not
            // negate it. Keep Vengeance's half-LP cost for a lasting target.
            return target.Controller == 1 && target.IsOnField() &&
                (target.Location != CardLocation.SpellZone || !target.IsFaceup() ||
                !Duel.CurrentChain.Contains(target) ||
                target.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum));
        }

        private bool VengeanceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return !Field(CardId.Vengeance) && (Grave(CardId.Curse) || Hand(CardId.Curse) || Bot.Graveyard.Any(c => c.IsTrap()) ||
                    !Hand(CardId.Woes) && !Hand(CardId.Morrian));
            return (Duel.Player == 0 || Respond() || Enemy.GetMonsterCount() > 0 || Duel.Phase == DuelPhase.End) &&
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(LastingTarget);
        }

        private bool QueenEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Diabell, 1) || Respond())
            {
                if (!Respond() || !Costs().Any())
                    return false;
                if (CanFlip() || Duel.ChainTargets.Contains(Card))
                    return true;
                // With no immediate Silvera target, keep the only Filia for
                // Vengeance when Rciela would have no follow-up cost.
                if (Duel.Player == 0 && Hand(CardId.Filia) && Searchable(CardId.Vengeance) &&
                    Costs().Count() == 1 && !Hand(CardId.Vengeance) && !Grave(CardId.Vengeance))
                    return false;
                return !Field(CardId.Rciela);
            }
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
                return CanSearch() && Bot.HasInDeck(CardId.Filia);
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
                Costs().Any() && Bot.HasInDeck(CardId.Silvy, CardId.Rucia, _CardId.EffectVeiler));
        }

        private bool CanReviveTuner()
        {
            return (Grave(CardId.Silvy) && !UsedGrave(CardId.Silvy) || Grave(CardId.Rucia) && !UsedGrave(CardId.Rucia)) &&
                Bot.HasInGraveyard(new[] { CardId.Rciela, CardId.Silvera, CardId.Diabell });
        }

        private bool RecycleSynchro()
        {
            if (Respond() && Duel.ChainTargets.Any(c => c.Controller == 0 && c.IsFaceup() &&
                c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Rciela, CardId.Silvera, CardId.Diabell)))
                return true;
            if (!CanReviveTuner() || Duel.CurrentChain.Count != 0)
                return false;
            if (Duel.Player == 1)
                return Grave(CardId.Elzette) && !UsedGrave(CardId.Elzette) && Duel.Phase == DuelPhase.End;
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
                return HasLevel(2, false) || HasLevel(6, false) || Hand(CardId.Elzette) || Costs().Any(CanReset);
            return DefaultCheckWhetherBotCanDraw() && Costs().Any(CanReset);
        }

        protected virtual bool AzaminaElzetteEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return CanSearch();
            return Ready() && Card.Location == CardLocation.Hand &&
                (HasLevel(4, true) || HasLevel(6, true) || Hand(CardId.Astellar) || Hand(CardId.Silvy) ||
                Hand(CardId.Rucia) || Backrow(CardId.Tales) || Hand(CardId.Diabellze));
        }

        protected virtual bool WitchEffect()
        {
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Ready() && Field(CardId.Diabell) && !Field(CardId.Baronne) && HasLevel(2, false) &&
                    !HasLevel(2, true) && (Hand(CardId.Diabellze) || Field(CardId.Diabellze)) && Bot.HasInExtra(CardId.Baronne);
            return CanSearch() && !Field(CardId.Witch);
        }

        private bool CanFlipSearchBlocker()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() &&
                c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh));
        }

        private bool NeedElzetteForSilvera()
        {
            return HasLevel(4, true) && !HasLevel(2, false) && Hand(CardId.Elzette) &&
                Bot.HasInExtra(CardId.Silvera) && CanFlipSearchBlocker();
        }

        protected virtual bool SpoilsEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ||
                Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (NeedElzetteForSilvera() || Hand(CardId.Diabellze) || Hand(CardId.Astellar) && Costs().Any(c => c != Card) ||
                Hand(CardId.Silvy) && !Used(CardId.Silvy) || Hand(CardId.Rucia) && HasLevel(2, false)));
        }

        // Recompute the next search from the live board. Having paid Tales is
        // different from having already used its search, including after Ash.
        protected virtual int[] SearchOrder(int source)
        {
            switch (source)
            {
                case CardId.Silvy:
                    if (!HasLevel(2, false) && !Backrow(CardId.Witch) && !Used(CardId.Witch) && !Hand(CardId.AzaminaElzette))
                        return new[] { CardId.Witch, CardId.Tales, CardId.Woes, CardId.Spoils };
                    if (!Used(CardId.Tales) && !Backrow(CardId.Tales))
                        return new[] { CardId.Tales, CardId.Woes, CardId.Witch, CardId.Spoils };
                    return new[] { CardId.Woes, CardId.Spoils, CardId.Witch, CardId.Tales };
                case CardId.Witch:
                    if (Field(CardId.Silvy) && !HasLevel(2, false))
                        return new[] { CardId.AzaminaElzette, CardId.Elzette, CardId.Astellar, CardId.Diabellze };
                    if (!Used(CardId.Astellar) && !Hand(CardId.Astellar) && !Used(CardId.Silvy) && !Field(CardId.Silvy))
                        return new[] { CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.AzaminaElzette };
                    if (Hand(CardId.Astellar) && !Used(CardId.Astellar))
                        return new[] { CardId.Elzette, CardId.AzaminaElzette, CardId.Rucia, CardId.Diabellze };
                    return new[] { CardId.Elzette, CardId.Diabellze, CardId.AzaminaElzette, CardId.Silvy };
                case CardId.Elzette:
                    if (!Used(CardId.Silvy) && !Field(CardId.Silvy) && !Hand(CardId.Silvy))
                        return new[] { CardId.Silvy, CardId.Rucia, CardId.AzaminaElzette, CardId.Diabellze };
                    if (Field(CardId.Diabell) && !Field(CardId.Witch) && !Hand(CardId.Rucia))
                        return new[] { CardId.Rucia, CardId.Diabellze, CardId.AzaminaElzette, CardId.Silvy };
                    return new[] { CardId.Diabellze, CardId.Rucia, CardId.AzaminaElzette, CardId.Silvy };
                case CardId.Rciela:
                    if (Grave(CardId.AzaminaElzette) && !Used(CardId.Tales) && !Backrow(CardId.Tales))
                        return Backrow(CardId.Morrian) && !Used(CardId.Elzette) && !Hand(CardId.Elzette)
                            ? new[] { CardId.Elzette, CardId.Tales, CardId.Woes, CardId.Diabellze } : new[] { CardId.Tales, CardId.Elzette, CardId.Woes, CardId.Diabellze };
                    if (Used(CardId.Elzette) && Used(CardId.Witch) && !Hand(CardId.Diabellze))
                        return new[] { CardId.Diabellze, CardId.Woes, CardId.AzaminaElzette, CardId.Tales };
                    if (!Backrow(CardId.Woes) && (Grave(CardId.Astellar) || Grave(CardId.Tales) || Backrow(CardId.Tales) || Hand(CardId.AzaminaElzette)))
                        return new[] { CardId.Woes, CardId.Tales, CardId.Elzette, CardId.AzaminaElzette };
                    if (!Used(CardId.Elzette) && !Hand(CardId.Elzette) && Costs().Any())
                        return new[] { CardId.Elzette, CardId.Woes, CardId.AzaminaElzette, CardId.Diabellze };
                    return new[] { CardId.AzaminaElzette, CardId.Diabellze, CardId.Woes, CardId.Tales };
                case CardId.Tales:
                    if (Used(CardId.Elzette) && !Used(CardId.AzaminaElzette) && !Hand(CardId.AzaminaElzette))
                        return new[] { CardId.AzaminaElzette, CardId.Rucia, CardId.Diabellze, CardId.Astellar };
                    if (!Used(CardId.Elzette) && !Hand(CardId.Elzette) && (Costs().Any(c => c.Id != CardId.Tales) ||
                        Field(CardId.Diabell) || Field(CardId.Rciela)))
                        return new[] { CardId.Elzette, CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia };
                    if (HasLevel(2, false) && !HasLevel(4, true) && !HasLevel(6, true))
                        return new[] { CardId.Rucia, CardId.Silvy, CardId.AzaminaElzette, CardId.Astellar };
                    return new[] { CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia, CardId.Silvy };
                case CardId.AzaminaElzette:
                    return new[] { CardId.Morrian, CardId.Spoils, CardId.Vengeance };
                case CardId.Curse:
                    return new[] { CardId.Filia };
                default:
                    return null;
            }
        }

        protected virtual int CostRank(int source, ClientCard c)
        {
            if (source == CardId.Rciela && c.Id == CardId.Tales && CanReset(c))
                return 0;
            if (source == CardId.Elzette && c.Id == CardId.Woes && CanReset(c))
                return 0;
            if (source == CardId.Diabellze && c.Id == CardId.Tales && CanReset(c))
                return 0;
            if (c.Id == CardId.Morrian && !UsedGrave(CardId.Morrian))
                return 1;
            if (CanReset(c))
                return 2;
            if (c.Id == CardId.Curse && c.Location == CardLocation.Hand && Bot.HasInDeck(CardId.Filia))
                return 3;
            if (c.Id == CardId.Witch && Field(CardId.Witch) && (source == CardId.Elzette || Costs().Count() == 1))
                return 4;
            if (c.Id == CardId.Witch && Field(CardId.Witch))
                return 10;
            if (c.IsCode(CardId.Woes, CardId.Tales, CardId.Filia, _CardId.CalledByTheGrave))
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
                IList<ClientCard> target = CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Diabell, CardId.Rciela) :
                    Prefer(cards, min, max, CardId.Diabell, CardId.Rciela, CardId.Silvera);
                if (target != null && target.Count == 1)
                {
                    if (target[0].Id == CardId.Diabell)
                        Synchro(8, CardId.Rciela, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Silvera);
                    else
                        Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia, CardId.Elzette);
                }
                return target;
            }
            if (HasLevel(6, true) || HasLevel(4, true))
                return Prefer(cards, min, max, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Diabellze);
            if (HasLevel(2, false) || !Used(CardId.Silvy) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, CardId.Silvy, CardId.Rucia, CardId.Diabellze);
            return Prefer(cards, min, max, CardId.Diabellze, CardId.Silvy, CardId.Astellar, CardId.Elzette);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SynchroMaterial || hint == HintMsg.FusionMaterial)
                return null;
            if (source == CardId.Vengeance && hint == HintMsg.Destroy)
                return Threat(cards.Where(LastingTarget).ToList(), min, max) ?? Threat(cards, min, max);
            if (hint == HintMsg.Destroy && (source == CardId.Baronne || source == CardId.Coral ||
                source == CardId.TriEdge) || source == CardId.Malong && hint == HintMsg.ReturnToHand ||
                source == CardId.Morrian && hint == HintMsg.Faceup)
                return Threat(cards, min, max);

            IEnumerable<ClientCard> own = cards.Where(c => c.Controller == 0);
            if (hint == HintMsg.ToGrave || hint == HintMsg.Discard && source == CardId.Coral)
            {
                if (source == CardId.Diabellze && cards.Any(c => c.Location == CardLocation.Deck))
                {
                    if (Bot.HasInDeck(CardId.Filia) && !Hand(CardId.Filia) && !Hand(CardId.Vengeance))
                        return Prefer(cards, min, max, CardId.Curse, CardId.Vengeance, CardId.Morrian, CardId.Spoils);
                    return Prefer(cards, min, max, CardId.Vengeance, CardId.Morrian, CardId.Curse, CardId.Spoils);
                }
                if (source == CardId.Curse)
                    return Prefer(cards, min, max, CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.Rucia, CardId.Malong, CardId.AzaminaElzette, CardId.Rciela);
                if (source == CardId.Astellar || source == CardId.Elzette || source == CardId.Rciela || source == CardId.Diabellze ||
                    source == CardId.Diabell || source == CardId.Rucia || source == CardId.Coral)
                    return Pick(own.OrderBy(c => CostRank(source, c)), min, max);
            }
            if (source == CardId.Witch && hint == HintMsg.Target)
                return Prefer(cards, min, max, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette);
            if (source == CardId.Vengeance && hint == HintMsg.Remove)
                return Pick(own.OrderByDescending(c => c.IsCode(CardId.Filia, CardId.Curse))
                    .ThenByDescending(c => c.Location == CardLocation.Grave), min, max);
            if (source == CardId.Filia && hint == HintMsg.OperateCard)
                return Hand(CardId.Vengeance) || Grave(CardId.Vengeance) ? Prefer(cards, min, max, CardId.Diabellze, CardId.Vengeance) :
                    Prefer(cards, min, max, CardId.Vengeance, CardId.Diabellze);
            if ((source == CardId.Silvy || source == CardId.Rucia) && hint == HintMsg.ToDeck)
            {
                IList<ClientCard> rescue = Pick(own.Where(c => c.Location == CardLocation.MonsterZone &&
                    Duel.ChainTargets.Contains(c)), min, max);
                if (rescue != null)
                    return rescue;
                return Prefer(own.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                    CardId.Rciela, CardId.Silvera, CardId.Diabell);
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == CardId.Diabell)
                    return Prefer(cards, min, max, CardId.Tales, _CardId.CalledByTheGrave, CardId.Woes, CardId.Witch, CardId.Spoils, CardId.Filia);
                int[] targets = SearchOrder(source);
                if (targets != null)
                    return Prefer(cards, min, max, targets);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.Baronne)
                    return CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Vengeance, CardId.Diabell, CardId.Diabellze) :
                        Prefer(cards, min, max, CardId.Vengeance, CardId.Diabell, CardId.Diabellze, CardId.Rciela, CardId.Silvy);
                if (source == CardId.Astellar)
                    return Used(CardId.Silvy) ? Prefer(cards, min, max, CardId.Rucia, CardId.Silvy) : Prefer(cards, min, max, CardId.Silvy, CardId.Rucia);
                if (source == CardId.AzaminaElzette)
                    return HasLevel(4, true) || HasLevel(6, true)
                        ? Prefer(cards, min, max, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Diabellze)
                        : Prefer(cards, min, max, CardId.Silvy, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia);
                if (source == CardId.Woes)
                    return ChooseWoes(cards, min, max);
                if (source == CardId.Spoils && NeedElzetteForSilvera())
                    return Prefer(cards, min, max, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabellze);
                if (source == CardId.Spoils)
                    return Prefer(cards, min, max, CardId.Diabellze, CardId.Astellar, CardId.Silvy, CardId.Rucia, CardId.AzaminaElzette);
                if (source == CardId.Diabell || source == CardId.Vengeance)
                    return CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Rciela, CardId.Malong, CardId.Coral) :
                        Prefer(cards, min, max, CardId.Rciela, CardId.Silvera, CardId.Coral, CardId.Malong);
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Witch, 3))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(CardId.Woes, 2))
                return CanFlip() || !Field(CardId.Diabell) || !Field(CardId.Rciela);
            if (desc == Util.GetStringId(CardId.Vengeance, 2))
                return CanFlip() || !Field(CardId.Rciela) || Duel.Player == 0;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int summon = options.IndexOf(Util.GetStringId(CardId.Spoils, 2));
            if (summon >= 0)
                return summon;
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Malong))
            {
                int adjust = MalongAdjustment(link.RelatedCard);
                int index = options.IndexOf(Util.GetStringId(CardId.Malong, adjust < 0 ? 3 : 2));
                if (index >= 0)
                    return index;
            }
            if (link != null && link.IsActivateCode(CardId.Filia) && options.Contains(1152))
                return options.IndexOf(1152);
            return base.OnSelectOption(options);
        }
    }
}
