using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Tachyon", "AI_Tachyon")]
    public class TachyonExecutor : RouteExecutor
    {
        private const int Infinity = 18294799, Spiral = 88774734, Cloud = 72705654, Primal = 45710945;
        private const int Seyfert = 15381421, Lubellion = 32731036, Magnamhut = 33854624, Druiswurm = 6637331, Baldrake = 72656408;
        private const int Seventh = 7477101, Regained = 34090915, Transmigration = 8038143, Destruction = 71083002;
        private const int Dragluxion = 44698398, Tachyon = 88177324, Neo = 68396121, Harbinger = 63767246;
        private const int Draglubion = 28400508, Numeron = 57314798, Satellite = 92362073, Sentry = 49678559;

        // Only facts not recoverable from the current zones persist across prompts.
        private bool _normalSpent;
        private bool _infinityUsed;
        private bool _seventhActivated;
        private bool _primalSearchUsed;
        private bool _overlayUsed;
        private bool _magnamhutPending;
        private int _seventhKeep;

        public TachyonExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, Harbinger, HarbingerEffect);
            AddExecutor(ExecutorType.Activate, Transmigration, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Destruction, SpiralOfDestruction);
            AddExecutor(ExecutorType.Activate, Satellite, SatelliteEffect);
            AddExecutor(ExecutorType.Activate, Sentry, () => Ready() && (ActivateDescription == 96
                || Effect(0) && Enemy.GetFaceupMonsters().Count > 0));
            AddExecutor(ExecutorType.Activate, Tachyon, BattleNegate);
            AddExecutor(ExecutorType.Activate, Neo, NeoAttack);
            AddExecutor(ExecutorType.Activate, Neo, () => Ready() && Effect(0) && EnemyBoard());
            AddExecutor(ExecutorType.Activate, Numeron, NumeronEffect);
            AddExecutor(ExecutorType.Activate, Regained, RegainedEffect);

            AddExecutor(ExecutorType.Activate, Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, Dragluxion, () => Effect(0) && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.SpSummon, Dragluxion, SummonDragluxion);
            AddExecutor(ExecutorType.Activate, Cloud, CloudEffect);
            AddExecutor(ExecutorType.Activate, Seyfert, SeyfertEffect);
            AddExecutor(ExecutorType.Summon, Seyfert, () => !Field(Primal) && !Field(Cloud) && Searchable(Cloud));
            AddExecutor(ExecutorType.Summon, Cloud, () => !Field(Primal) && CanRecruitPrimal());
            AddExecutor(ExecutorType.Activate, Seventh, SeventhEffect);
            AddExecutor(ExecutorType.Activate, Lubellion, LubellionEffect);
            AddExecutor(ExecutorType.Activate, Magnamhut, BystialEffect);
            AddExecutor(ExecutorType.Activate, Druiswurm, BystialEffect);
            AddExecutor(ExecutorType.Activate, Baldrake, BystialEffect);
            AddExecutor(ExecutorType.SpSummon, Lubellion, SummonLubellion);

            // Finish the first pair before spending Spiral in the GY. Draglubion
            // locks all further summons for the turn, so use it last.
            AddExecutor(ExecutorType.Activate, Dragluxion, Overlay);
            AddExecutor(ExecutorType.Activate, Primal, PrimalEffect);
            AddExecutor(ExecutorType.Activate, Spiral, SpiralEffect);
            AddExecutor(ExecutorType.SpSummon, Draglubion, SummonDraglubion);
            AddExecutor(ExecutorType.SpSummon, Harbinger, () => !Field(Harbinger) && RankEightPair());
            AddExecutor(ExecutorType.SpSummon, Tachyon, () => !TachyonReady() && RankEightPair());
            AddExecutor(ExecutorType.Activate, Draglubion, () => Ready() && (Util.IsTurn1OrMain2() || NumeronAttack()));
            AddExecutor(ExecutorType.SpSummon, Sentry, SummonSentry);
            AddExecutor(ExecutorType.SpSummon, Satellite, SummonSatellite);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, SetBackrow);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _normalSpent = _infinityUsed = _seventhActivated = _primalSearchUsed = _overlayUsed = _magnamhutPending = false;
            _seventhKeep = 0;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
                _normalSpent = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.IsCode(Seventh))
                _seventhActivated = true;
            if (card.IsCode(Infinity))
                _infinityUsed = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            if (link.IsActivateCode(Primal) && link.ActivateDescription == Util.GetStringId(Primal, 1))
                _primalSearchUsed = true;
            if (link.IsActivateCode(Dragluxion) && link.ActivateDescription == Util.GetStringId(Dragluxion, 1))
                _overlayUsed = true;
            if (link.IsActivateCode(Magnamhut) && link.ActivateLocation == CardLocation.MonsterZone
                && !Duel.IsCurrentSolvingChainNegated())
                _magnamhutPending = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _seventhKeep = 0;
        }

        // Recompute the route from the surviving bodies after each effect. A
        // negated recruit or a lost material must never count as a second eight.
        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        private bool TachyonReady()
        {
            return Field(Tachyon) || Field(Neo);
        }

        private int Eights()
        {
            return Bot.GetFaceupMonsters().Count(c => c.Level == 8 && !c.HasType(CardType.Token));
        }

        private bool CanRecruitPrimal()
        {
            return Grave(Primal) || Bot.HasInDeck(Primal);
        }

        private bool InfinityEffect()
        {
            return !_infinityUsed && Ready() && Card.Location == CardLocation.Hand && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                && Bot.HasInDeck(Spiral, Primal)
                && (Bot.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool CloudEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return CanRecruitPrimal() && (!Field(Primal) || Eights() == 1);
            if (Card.Location == CardLocation.Hand && Effect(0))
                return CanRecruitPrimal() && !Field(Primal);
            // Keep the hand starter and the graveyard cost for Magnamhut.
            return Card.Location == CardLocation.Grave && Effect(2)
                && Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 && c.IsCode(Harbinger, Neo));
        }

        private bool SeyfertEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return (Grave(Primal) && !Hand(Primal) && (TachyonReady() || Field(Draglubion) || Field(Harbinger)))
                    || (Grave(Infinity) && !Hand(Infinity) && (TachyonReady() || Bot.GetMonsterCount() == 0));
            if (Card.Location != CardLocation.MonsterZone || !Searchable(Cloud) || Field(Primal))
                return false;
            AI.SelectNumber(4);
            return true;
        }

        private bool SeventhEffect()
        {
            int spare = Bot.Hand.Count - (Card.Location == CardLocation.Hand ? 1 : 0);
            return Ready() && !_seventhActivated && spare > 0 && DefaultCheckWhetherBotCanSearch()
                && SeventhTarget() != 0;
        }

        private int SeventhTarget()
        {
            // Ash can leave our board empty after Infinity has already been
            // used. Reveal Sentry for a normal starter in that case.
            if (!_infinityUsed && !DefaultCheckWhetherCardIdIsNegated(Infinity) && Bot.GetMonsterCount() == 0
                && !Hand(Infinity) && Bot.HasInDeck(Infinity) && Bot.HasInDeck(Spiral, Primal))
                return Infinity;
            if (Field(Primal) && Eights() == 1 && !TachyonReady() && !Hand(Lubellion) && !Grave(Lubellion)
                && Bot.HasInDeck(Lubellion))
                return Lubellion;
            if (!_normalSpent && !Hand(Seyfert) && !Hand(Cloud) && !Field(Primal) && !TachyonReady()
                && Bot.HasInDeck(Seyfert) && CanRecruitPrimal())
                return Seyfert;
            if (!Hand(Primal) && !Field(Primal) && !_primalSearchUsed && Bot.HasInDeck(Primal)
                && (Field(Dragluxion) || TachyonReady() || Field(Harbinger)))
                return Primal;
            return 0;
        }

        private bool LubellionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return !Field(Regained) && Bot.HasInDeck(Regained);
            return Card.Location == CardLocation.Hand && DefaultCheckWhetherBotCanSearch()
                && Bot.HasInDeck(Magnamhut, Druiswurm, Baldrake);
        }

        private bool SummonLubellion()
        {
            // The special summon procedure asks for a release, not Xyz materials.
            // Never trade either member of Infinity's first pair for Lubellion.
            ClientCard tribute = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Druiswurm, Magnamhut, Baldrake)
                && c.Level >= 6 && c.HasAttribute(CardAttribute.Dark));
            if (tribute == null)
                return false;
            AI.SelectCard(tribute);
            return true;
        }

        private static bool LightOrDark(ClientCard card)
        {
            return card != null && card.IsMonster() && (card.HasAttribute(CardAttribute.Light | CardAttribute.Dark)
                || card.Attribute == 0 && card.Data != null &&
                    (card.Data.Attribute & (int)(CardAttribute.Light | CardAttribute.Dark)) != 0);
        }

        private bool BystialEffect()
        {
            if (!Ready())
                return false;
            if (Card.IsCode(Magnamhut) && Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch() || Grave(Primal);
            if (Card.IsCode(Baldrake) && Card.Location == CardLocation.MonsterZone)
                return Effect(1) && Bot.GetFaceupMonsters().Any(c => c.IsCode(Magnamhut, Druiswurm, Primal, Seyfert, Cloud, Spiral));
            if (Card.IsCode(Druiswurm) && Card.Location == CardLocation.Grave)
                return Enemy.GetMonsterCount() > 0;
            if (Card.Location != CardLocation.Hand || (Field(Magnamhut) && Duel.Player == 0))
                return false;
            bool enemyCost = Enemy.Graveyard.Any(LightOrDark);
            if (Duel.Player == 1)
                return enemyCost && (Respond() || Enemy.GetMonsterCount() > 0)
                    || Card.IsCode(Baldrake) && (Grave(Cloud) || Grave(Lubellion)) && Enemy.GetMonsterCount() > 0;
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Duel.CurrentChain.Count != 0 || Bot.GetMonsterCount() == 0 && Hand(Infinity))
                return false;
            bool extend = (Grave(Lubellion) || Hand(Lubellion)) && Eights() == 1;
            return (extend || enemyCost || Field(Spiral)) && (enemyCost || Grave(Cloud) || Grave(Infinity)
                || Grave(Seyfert) || Bot.Graveyard.Any(c => LightOrDark(c) && !c.IsCode(Lubellion, Primal, Spiral)));
        }

        private bool RegainedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Regained);
            return Effect(1) ? Grave(Magnamhut) || Grave(Druiswurm) || Grave(Baldrake)
                : Effect(0) && Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw();
        }

        private bool RankEightPair()
        {
            return Pair(8, Spiral, Infinity, Primal, Lubellion, Magnamhut, Druiswurm);
        }

        private bool SummonDragluxion()
        {
            // Resolve the field placement before overlaying Lubellion.
            if (Bot.HasInMonstersZone(Lubellion, notDisabled: true, faceUp: true) && !Field(Regained)
                && Duel.MainPhase.ActivableCards.Any(c => c.Location == CardLocation.MonsterZone && c.IsCode(Lubellion)))
                return false;
            return !_overlayUsed && !Field(Dragluxion) && !TachyonReady()
                && !DefaultCheckWhetherCardIdIsNegated(Dragluxion) && RankEightPair();
        }

        private bool Overlay()
        {
            return Ready() && Effect(1) && Card.OverlayCount >= 2 && !_overlayUsed;
        }

        // The last Seyfert line uses a second copy next turn. Only give the
        // opponent a monster when the owner can search Destruction and still
        // replace Primal in the End Phase. Never depend on seeing their hand.
        private bool CanGivePrimal()
        {
            return Duel.Turn == 1 && Duel.Player == 0 && _magnamhutPending && _primalSearchUsed
                && Field(Regained) && Hand(Transmigration) && !Hand(Destruction) && Searchable(Destruction)
                && Bot.HasInDeck(Primal) && !EnemyBoard();
        }

        private bool PrimalEffect()
        {
            if (Card.Location != CardLocation.Hand || !Ready() || !Bot.MonsterZone.Take(5).Any(c => c == null))
                return false;
            if (Duel.Player == 1)
                return !_primalSearchUsed && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(Transmigration, Destruction);
            if (Duel.CurrentChain.Count > 0)
                return false;
            if (_primalSearchUsed)
                return Field(Tachyon) && CanGivePrimal();
            return TachyonReady() || Field(Harbinger) || Field(Draglubion)
                || Bot.GetFaceupMonsters().Any(c => c.IsCode(Dragluxion) && c.IsDisabled());
        }

        private bool SpiralEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.GetFaceupMonsters().Any(c => c.Level > 0 && c.Level != 8);
            return Eights() == 1 || Field(Magnamhut) || Field(Druiswurm) || Field(Baldrake);
        }

        private bool NumeronAttack()
        {
            if (Duel.Player != 0 || Duel.Turn == 1 || Duel.Phase != DuelPhase.Main1 || !Bot.HasInExtra(Numeron))
                return false;
            int power = 1000 * (1 + Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Sum(c => c.Rank));
            if (!Field(Draglubion))
                power += 8000;
            return Enemy.GetMonsterCount() == 0 ? power >= Enemy.LifePoints
                : Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && power - c.Attack >= Enemy.LifePoints);
        }

        private bool SummonDraglubion()
        {
            return !Field(Draglubion) && (NumeronAttack() ||
                Util.IsTurn1OrMain2() && TachyonReady() && (Grave(Seyfert) || _magnamhutPending))
                && RankEightPair();
        }

        private bool HarbingerEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1))
                return Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack < Card.GetDefensePower();
            if (Effect(2))
                return true;
            return Respond() && Duel.GetCurrentChainCard().IsSpell();
        }

        // 102 normally stays in the Extra Deck to reveal for Seventh. Spend
        // three stranded fours only to answer an opposing face-up threat.
        private bool SummonSentry()
        {
            if (Enemy.GetFaceupMonsters().Count == 0 || Field(Sentry) || Hand(Seventh) && !_seventhActivated)
                return false;
            List<ClientCard> group = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 4, 3, false,
                c => c.HasAttribute(CardAttribute.Light)).FirstOrDefault();
            if (group == null)
                return false;
            AI.SelectMaterials(group);
            return true;
        }

        private bool SummonSatellite()
        {
            // Reserve the first copy for Dragluxion. Use a second as a
            // recovery Link on a later offer outside the Dragon Xyz lock.
            if (Field(Satellite) || !Util.IsTurn1OrMain2() ||
                Bot.ExtraDeck.Count(c => c.IsCode(Satellite)) < 2)
                return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasRace(CardRace.Dragon) && c.IsCode(Cloud, Seyfert)).FirstOrDefault();
            if (group == null)
                return false;
            AI.SelectMaterials(group);
            return true;
        }

        private bool NeoAttack()
        {
            if (!Ready() || !Effect(1) || !Duel.MainPhase.CanBattlePhase ||
                Enemy.GetFaceupMonsters().Count(c => c.IsAttack() && c.Attack < Card.Attack) < 2)
                return false;
            return Bot.GetFaceupMonsters().Count(TributeForNeo) >= 2;
        }

        private static bool TributeForNeo(ClientCard c)
        {
            return c.IsCode(Cloud, Seyfert, Spiral, Druiswurm, Magnamhut) && c.Attack < 3000;
        }

        private bool SatelliteEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1))
                return Duel.Player == 1 && Duel.Phase == DuelPhase.End && Bot.Deck.Count > 1;
            if (!Effect(0))
                return false;
            ClientCard battling = Bot.BattlingMonster;
            if (battling == null || !battling.IsAttack())
                return false;
            if (battling.IsCode(Harbinger))
                return Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack >= battling.Attack
                    && Enemy.BattlingMonster.Attack < 3800;
            return battling.IsCode(Tachyon, Neo) && battling.Attack < 5350;
        }

        private bool BattleNegate()
        {
            // 107 permanently negates our other monsters too. Preserve a live
            // Harbinger unless a body on the other side prevents our attacks.
            if (!Ready() || Duel.Player != 0)
                return false;
            bool protect = Bot.HasInMonstersZone(Harbinger, notDisabled: true, faceUp: true);
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && c.HasType(CardType.Effect)
                && (!protect || c.GetDefensePower() >= Card.Attack || c.IsFloodgate()));
        }

        private bool NumeronEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Effect(0) && Card.OverlayCount > 0;
            return Card.Location == CardLocation.Grave && (Effect(2) ||
                Effect(1) && Enemy.GetMonsterCount() > Bot.GetMonsterCount());
        }

        private bool SpiralOfDestruction()
        {
            if (!Ready())
                return false;
            if (Effect(0))
                return Enemy.GetFaceupMonsters().Any(c => c.IsDisabled()) ||
                    Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsDisabled());
            if (Effect(1))
                return Grave(Transmigration) && (TachyonReady() || Duel.Player == 0)
                    || Duel.Player == 0 && !_normalSpent && Grave(Cloud) && !TachyonReady();
            if (Effect(2))
                return !TachyonReady() && (Grave(Tachyon) || Grave(Neo)) || !Field(Harbinger) && Grave(Harbinger);
            return false;
        }

        private bool SetBackrow()
        {
            if (Card.IsCode(Transmigration) && TachyonReady())
                return false;
            if (Card.IsCode(Destruction) && Duel.MainPhase.CanBattlePhase && TachyonReady())
                return false;
            return DefaultSpellSet();
        }

        // Prompt routing. The Primal add is mandatory; it must work even when
        // the engine bypassed the Activate predicate. Magnamhut adds in a later
        // continuous End Phase operation with no active chain link.
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(Primal)
                && link.ActivateDescription == Util.GetStringId(Primal, 1) && hint == HintMsg.AddToHand
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, Destruction, Transmigration, Seventh);
            if (_magnamhutPending && Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0
                && hint == HintMsg.AddToHand && !AI.HaveSelectedCards()
                && cards.All(c => c.Controller == 0 && (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)))
            {
                _magnamhutPending = false;
                return Hand(Primal) || !TachyonReady()
                    ? Prefer(cards, min, max, Baldrake, Infinity, Seyfert, Cloud, Lubellion, Primal)
                    : Prefer(cards, min, max, Primal, Baldrake, Infinity, Seyfert, Cloud);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Seyfert) && hint == HintMsg.ToGrave && exactEqual
                && sum == 4 && min <= 1 && max >= 1 && mandatoryCards.Count == 0)
            {
                ClientCard cost = cards.FirstOrDefault(c => c == link.RelatedCard && c.Location == CardLocation.MonsterZone
                    && (c.OpParam1 == 4 || c.OpParam2 == 4));
                if (cost != null)
                    return new[] { cost };
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Primal))
            {
                int other = options.IndexOf(Util.GetStringId(Primal, 4));
                if (other >= 0 && CanGivePrimal() && Field(Tachyon))
                    return other;
                int own = options.IndexOf(Util.GetStringId(Primal, 3));
                if (own >= 0)
                    return own;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Dragluxion, 2))
                return Bot.HasInExtra(Satellite) || Bot.HasInExtra(Tachyon);
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == Numeron && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if ((cardId == Primal || cardId == Cloud) && Duel.Player == 1 && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            // Detach before the summon. Recover Primal with Seyfert or Magnamhut,
            // or put Satellite in the GY before 107 declares its attack.
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == Neo)
                    return Prefer(cards, min, max, Cloud, Satellite, Dragluxion, Tachyon);
                if (source == Dragluxion || source == Draglubion || source == Harbinger || source == Tachyon)
                    return Prefer(cards, min, max, Primal, Satellite, Spiral, Infinity, Lubellion, Cloud);
                return null;
            }
            switch (source)
            {
                case Infinity:
                    return Prefer(cards, min, max, Spiral, Primal);
                case Seyfert:
                    return cards.Any(c => c.Location == CardLocation.Grave)
                        ? Prefer(cards, min, max, Primal, Infinity, Lubellion, Spiral)
                        : Prefer(cards, min, max, Cloud, Infinity, Lubellion);
                case Cloud:
                    return Prefer(cards, min, max, Primal, Harbinger, Neo, Tachyon);
                case Primal:
                    // Cloud -> Primal has only one eight. Seventh bridges to
                    // Lubellion. The Seyfert extension takes the trap instead.
                    if (Duel.Player == 0 && !TachyonReady() && (!Field(Dragluxion) || !Grave(Seyfert)) && Eights() == 1
                        && !_seventhActivated && Bot.Hand.Count > 0 && !Hand(Seventh) && !Hand(Lubellion)
                        && !Grave(Lubellion) && Bot.HasInDeck(Lubellion))
                        return Prefer(cards, min, max, Seventh, Transmigration, Destruction);
                    if (Hand(Transmigration) && Grave(Transmigration))
                        return Prefer(cards, min, max, Destruction, Transmigration, Seventh);
                    return Prefer(cards, min, max, Transmigration, Destruction, Seventh);
                case Seventh:
                    return ChooseSeventh(cards, min, max, hint);
                case Lubellion:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Regained);
                    return Hand(Magnamhut)
                        ? Prefer(cards, min, max, Druiswurm, Baldrake, Magnamhut)
                        : Prefer(cards, min, max, Magnamhut, Druiswurm, Baldrake);
                case Magnamhut:
                case Druiswurm:
                case Baldrake:
                    if (cards.Any(c => c.Location == CardLocation.MonsterZone))
                    {
                        if (source == Baldrake && cards.Any(c => c.Controller == 0))
                            return Prefer(cards, min, max, Druiswurm, Primal, Magnamhut, Cloud, Seyfert, Spiral);
                        return Threat(cards, min, max);
                    }
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Infinity, Cloud, _CardId.EffectVeiler,
                        Seyfert, Dragluxion, Druiswurm, Magnamhut, Spiral, Primal, Lubellion);
                case Regained:
                    return Prefer(cards, min, max, Magnamhut, Baldrake, Druiswurm, Seyfert, Cloud, Infinity, Primal);
                case Dragluxion:
                    return ChooseDragluxion(cards, min, max, hint);
                case Draglubion:
                    if (hint == HintMsg.XyzMaterial)
                        return TachyonReady() ? Prefer(cards, min, max, Numeron, Tachyon, Neo, Harbinger)
                            : Prefer(cards, min, max, Tachyon, Numeron, Harbinger);
                    if (NumeronAttack())
                        return Prefer(cards, min, max, Numeron, Harbinger, Tachyon);
                    return TachyonReady() ? Prefer(cards, min, max, Harbinger, Neo, Tachyon)
                        : Prefer(cards, min, max, Neo, Tachyon, Harbinger);
                case Sentry:
                    return Threat(cards, min, max);
                case Neo:
                    IList<ClientCard> cost = cards.Where(c => c.Controller == 0 && TributeForNeo(c))
                        .Distinct().OrderBy(c => c.Attack).Take(Math.Max(min, 1)).ToList();
                    return cost.Count >= min && cost.Count > 0 ? cost : null;
                case Harbinger:
                    return Prefer(cards, min, max, Tachyon, Neo, Harbinger, Draglubion);
                case Satellite:
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return TachyonReady() && !Hand(Transmigration)
                            ? Prefer(cards, min, max, Transmigration, Cloud, Seyfert)
                            : Prefer(cards, min, max, Cloud, Seyfert, Lubellion, Seventh);
                    if (min <= 1 && Bot.BattlingMonster != null && cards.Contains(Bot.BattlingMonster))
                        return new[] { Bot.BattlingMonster };
                    return Prefer(cards, min, max, Tachyon, Neo, Harbinger);
                case Destruction:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Tachyon, Neo, Harbinger, Draglubion);
                    return Prefer(cards, min, max, Transmigration, Cloud, Primal, Seventh);
                case Numeron:
                    return Prefer(cards, min, max, Transmigration, Destruction, _CardId.InfiniteImpermanence);
            }
            return null;
        }

        private IList<ClientCard> ChooseSeventh(IList<ClientCard> cards, int min, int max, int hint)
        {
            int target = SeventhTarget();
            if (hint == HintMsg.Confirm)
                return target == Seyfert ? Prefer(cards, min, max, Sentry, Tachyon)
                    : Prefer(cards, min, max, Tachyon, Sentry);
            if (hint == HintMsg.AddToHand)
            {
                IList<ClientCard> result = Prefer(cards, min, max, target, Infinity, Seyfert, Lubellion, Cloud, Primal);
                if (result != null)
                    _seventhKeep = result[0].Id;
                return result;
            }
            if (hint == HintMsg.ToDeck && min <= 1 && max >= 1)
            {
                ClientCard putBack = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                    .OrderBy(c => c.Id == _seventhKeep)
                    .ThenBy(c => c.IsCode(Transmigration))
                    .ThenByDescending(c => cards.Count(other => other.Id == c.Id))
                    .ThenByDescending(c => c.IsCode(Spiral, Regained, Seventh, Infinity))
                    .FirstOrDefault();
                if (putBack != null)
                    return new[] { putBack };
            }
            return null;
        }

        private IList<ClientCard> ChooseDragluxion(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.XyzMaterial)
                return Prefer(cards, min, max, Satellite, Tachyon, Harbinger, Neo);
            if (hint == HintMsg.SpSummon)
            {
                // With Seyfert available to retrieve Primal, 97 can finish
                // the Bystial line by summoning C107 with 107 as material.
                if (Util.IsTurn1OrMain2() && Grave(Seyfert) && Grave(Primal) && Field(Regained)
                    && (!CanGivePrimal() || Bot.Hand.Count >= 3)
                    && Bot.HasInExtra(Neo) && Bot.HasInExtra(Tachyon))
                    return Prefer(cards, min, max, Draglubion, Tachyon, Harbinger);
                if (Util.IsTurn1OrMain2() && !Hand(Transmigration) && !Hand(Primal) && !Field(Primal)
                    && !Grave(Primal) && !Field(Harbinger))
                    return Prefer(cards, min, max, Harbinger, Tachyon, Draglubion);
                return Prefer(cards, min, max, Tachyon, Harbinger, Draglubion);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            if (_primalSearchUsed || Hand(Primal) || Field(Primal)
                || !_normalSpent && (Hand(Cloud) || Hand(Seyfert) || Hand(Seventh) && !_seventhActivated))
                return Prefer(cards, min, max, Transmigration, Destruction, Primal);
            if (!_seventhActivated && Bot.Hand.Count > 0 && CanRecruitPrimal()
                && (Hand(Lubellion) || _normalSpent || !Bot.HasInDeck(Seyfert)))
                return Prefer(cards, min, max, Cloud, Primal, Transmigration);
            if (!_normalSpent && !_seventhActivated && Bot.Hand.Count > 0 && Bot.HasInDeck(Seyfert)
                && Bot.HasInExtra(Sentry) && CanRecruitPrimal())
                return Prefer(cards, min, max, Seventh, Cloud, Primal, Transmigration);
            return Prefer(cards, min, max, Primal, Transmigration, Cloud);
        }
    }
}
