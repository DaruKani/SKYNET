using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Tachyon", "AI_Tachyon")]
    public class TachyonExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Infinity = 18294799; // Schwarzschild Infinity Dragon
            public const int Cloud = 72705654; // Tachyon Cloudragon
            public const int Seyfert = 15381421; // Starliege Seyfert
            public const int Lubellion = 32731036; // The Bystial Lubellion
            public const int Spiral = 88774734; // Galactic Spiral Dragon
            public const int Primal = 45710945; // Galaxy-Eyes Tachyon Primal
            public const int Baldrake = 72656408; // Bystial Baldrake
            public const int Magnamhut = 33854624; // Bystial Magnamhut
            public const int Druiswurm = 6637331; // Bystial Druiswurm
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Seventh = 7477101; // Seventh Tachyon
            public const int Regained = 34090915; // Branded Regained
            public const int Destruction = 71083002; // Tachyon Spiral of Destruction
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Transmigration = 8038143; // Tachyon Transmigration
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Dragluxion = 44698398; // Divine Golden Shadow Dragon Dragluxion
            public const int Tachyon = 88177324; // Number 107: Galaxy-Eyes Tachyon Dragon
            public const int Harbinger = 63767246; // Number 38: Hope Harbinger Dragon Titanic Galaxy
            public const int Draglubion = 28400508; // Number 97: Draglubion
            public const int Satellite = 92362073; // Galaxy Satellite Dragon
            public const int Neo = 68396121; // Number C107: Neo Galaxy-Eyes Tachyon Dragon
            public const int Numeron = 57314798; // Number 100: Numeron Dragon
            public const int Sentry = 49678559; // Number 102: Star Seraph Sentry
        }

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
            AddExecutor(ExecutorType.Activate, CardId.Harbinger, HarbingerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Transmigration, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Destruction, SpiralOfDestruction);
            AddExecutor(ExecutorType.Activate, CardId.Satellite, SatelliteEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sentry, () => Ready() && (ActivateDescription == 96
                || Effect(0) && Enemy.GetFaceupMonsters().Count > 0));
            AddExecutor(ExecutorType.Activate, CardId.Tachyon, BattleNegate);
            AddExecutor(ExecutorType.Activate, CardId.Neo, NeoAttack);
            AddExecutor(ExecutorType.Activate, CardId.Neo, () => Ready() && Effect(0) && EnemyBoard());
            AddExecutor(ExecutorType.Activate, CardId.Numeron, NumeronEffect);
            AddExecutor(ExecutorType.Activate, CardId.Regained, RegainedEffect);

            AddExecutor(ExecutorType.Activate, CardId.Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dragluxion, () => (Effect(0) || UnlabelledTrigger())
                && Card.Location == CardLocation.MonsterZone && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.SpSummon, CardId.Dragluxion, SummonDragluxion);
            AddExecutor(ExecutorType.Activate, CardId.Cloud, CloudEffect);
            AddExecutor(ExecutorType.Activate, CardId.Seyfert, SeyfertEffect);
            AddExecutor(ExecutorType.Summon, CardId.Seyfert, () => !Field(CardId.Primal) && !Field(CardId.Cloud) && Searchable(CardId.Cloud));
            AddExecutor(ExecutorType.Summon, CardId.Cloud, () => !Field(CardId.Primal) && CanRecruitPrimal());
            AddExecutor(ExecutorType.Activate, CardId.Seventh, SeventhEffect);
            AddExecutor(ExecutorType.Activate, CardId.Lubellion, LubellionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Magnamhut, BystialEffect);
            AddExecutor(ExecutorType.Activate, CardId.Druiswurm, BystialEffect);
            AddExecutor(ExecutorType.Activate, CardId.Baldrake, BystialEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Lubellion, SummonLubellion);

            // Finish the first pair before spending Spiral in the GY. Draglubion
            // locks all further summons for the turn, so use it last.
            AddExecutor(ExecutorType.Activate, CardId.Dragluxion, Overlay);
            AddExecutor(ExecutorType.Activate, CardId.Primal, PrimalEffect);
            AddExecutor(ExecutorType.Activate, CardId.Spiral, SpiralEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Draglubion, SummonDraglubion);
            AddExecutor(ExecutorType.SpSummon, CardId.Harbinger, () => !Field(CardId.Harbinger) && RankEightPair());
            AddExecutor(ExecutorType.SpSummon, CardId.Tachyon, () => !TachyonReady() && RankEightPair());
            AddExecutor(ExecutorType.Activate, CardId.Draglubion, () => Ready() && (Util.IsTurn1OrMain2() || NumeronAttack()));
            // Let Draglubion detach Primal before spending Seyfert on Infinity.
            // If that line fails, recover the starter for the next turn.
            AddExecutor(ExecutorType.Activate, CardId.Seyfert, () => Card.Location == CardLocation.Grave && Ready()
                && Grave(CardId.Infinity) && !Hand(CardId.Infinity) && (TachyonReady() || Bot.GetMonsterCount() == 0));
            AddExecutor(ExecutorType.SpSummon, CardId.Sentry, SummonSentry);
            AddExecutor(ExecutorType.SpSummon, CardId.Satellite, SummonSatellite);
            AddExecutor(ExecutorType.Activate, CardId.Magnamhut, RecoverWithMagnamhut);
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
            if (card.IsCode(CardId.Seventh))
                _seventhActivated = true;
            if (card.IsCode(CardId.Infinity))
                _infinityUsed = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            if (link.IsActivateCode(CardId.Primal) && link.ActivateDescription == Util.GetStringId(CardId.Primal, 1))
                _primalSearchUsed = true;
            if (link.IsActivateCode(CardId.Dragluxion) && link.ActivateDescription == Util.GetStringId(CardId.Dragluxion, 1))
                _overlayUsed = true;
            if (link.IsActivateCode(CardId.Magnamhut) && link.ActivateLocation == CardLocation.MonsterZone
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

        // The core can send 221 for a single optional trigger. GameBehavior
        // normalizes that prompt to -1. Ignition and response menus stay distinct.
        private bool UnlabelledTrigger()
        {
            return AI.SelectingEffectYn && ActivateDescription == -1;
        }

        private bool TachyonReady()
        {
            return Field(CardId.Tachyon) || Field(CardId.Neo);
        }

        private int Eights()
        {
            return Bot.GetFaceupMonsters().Count(c => c.Level == 8 && !c.HasType(CardType.Token));
        }

        private bool CanRecruitPrimal()
        {
            return Grave(CardId.Primal) || Bot.HasInDeck(CardId.Primal);
        }

        private bool InfinityEffect()
        {
            return !_infinityUsed && Ready() && Card.Location == CardLocation.Hand && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                && Bot.HasInDeck(CardId.Spiral, CardId.Primal)
                && (Bot.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool CloudEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return CanRecruitPrimal() && (!Field(CardId.Primal) || Eights() == 1);
            if (Card.Location == CardLocation.Hand && (Effect(0) || UnlabelledTrigger()))
                return CanRecruitPrimal() && !Field(CardId.Primal);
            // Keep the hand starter and the graveyard cost for Magnamhut.
            return Card.Location == CardLocation.Grave && (Effect(2) || UnlabelledTrigger())
                && Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.Harbinger, CardId.Neo));
        }

        private bool SeyfertEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(CardId.Primal) && !Hand(CardId.Primal)
                    && (TachyonReady() || Field(CardId.Draglubion) || Field(CardId.Harbinger));
            if (Card.Location != CardLocation.MonsterZone || !Searchable(CardId.Cloud) || Field(CardId.Primal))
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
            if (!_infinityUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Infinity) && Bot.GetMonsterCount() == 0
                && !Hand(CardId.Infinity) && Bot.HasInDeck(CardId.Infinity) && Bot.HasInDeck(CardId.Spiral, CardId.Primal))
                return CardId.Infinity;
            if (Field(CardId.Primal) && Eights() == 1 && !TachyonReady() && !Hand(CardId.Lubellion) && !Grave(CardId.Lubellion)
                && Bot.HasInDeck(CardId.Lubellion))
                return CardId.Lubellion;
            if (!_normalSpent && !Hand(CardId.Seyfert) && !Hand(CardId.Cloud) && !Field(CardId.Primal) && !TachyonReady()
                && Bot.HasInDeck(CardId.Seyfert) && CanRecruitPrimal())
                return CardId.Seyfert;
            if (!Hand(CardId.Primal) && !Field(CardId.Primal) && !_primalSearchUsed && Bot.HasInDeck(CardId.Primal)
                && (Field(CardId.Dragluxion) || TachyonReady() || Field(CardId.Harbinger)))
                return CardId.Primal;
            return 0;
        }

        private bool LubellionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return !Field(CardId.Regained) && Bot.HasInDeck(CardId.Regained);
            return Card.Location == CardLocation.Hand && DefaultCheckWhetherBotCanSearch()
                && Bot.HasInDeck(CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake);
        }

        private bool SummonLubellion()
        {
            // The special summon procedure asks for a release, not Xyz materials.
            // Never trade either member of Infinity's first pair for Lubellion.
            ClientCard tribute = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Druiswurm, CardId.Magnamhut, CardId.Baldrake)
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
            if (Card.IsCode(CardId.Magnamhut) && Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch() || Grave(CardId.Primal);
            if (Card.IsCode(CardId.Baldrake) && Card.Location == CardLocation.MonsterZone)
                return (Effect(1) || UnlabelledTrigger()) && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Magnamhut, CardId.Druiswurm, CardId.Primal, CardId.Seyfert, CardId.Cloud, CardId.Spiral));
            if (Card.IsCode(CardId.Druiswurm) && Card.Location == CardLocation.Grave)
                return Enemy.GetMonsterCount() > 0;
            if (Card.Location != CardLocation.Hand || (Field(CardId.Magnamhut) && Duel.Player == 0))
                return false;
            bool enemyCost = Enemy.Graveyard.Any(LightOrDark);
            if (Duel.Player == 1)
                return enemyCost && (Respond() || Enemy.GetMonsterCount() > 0)
                    || Card.IsCode(CardId.Baldrake) && (Grave(CardId.Cloud) || Grave(CardId.Lubellion)) && Enemy.GetMonsterCount() > 0;
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Duel.CurrentChain.Count != 0 || Bot.GetMonsterCount() == 0 && Hand(CardId.Infinity))
                return false;
            bool extend = (Grave(CardId.Lubellion) || Hand(CardId.Lubellion)) && Eights() == 1;
            return (extend || enemyCost || Field(CardId.Spiral)) && (enemyCost || Grave(CardId.Cloud) || Grave(CardId.Infinity)
                || Grave(CardId.Seyfert) || Bot.Graveyard.Any(c => LightOrDark(c) && !c.IsCode(CardId.Lubellion, CardId.Primal, CardId.Spiral)));
        }

        private bool RecoverWithMagnamhut()
        {
            // After the normal and Rank 8 lines are exhausted, a stranded
            // Lubellion can still fund a body and an End Phase Dragon search.
            return Card.Location == CardLocation.Hand && Duel.Player == 0 && Duel.CurrentChain.Count == 0
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Bot.GetMonsterCount() == 0 && Grave(CardId.Lubellion) && !_magnamhutPending
                && (!Hand(CardId.Infinity) || _infinityUsed) && Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool RegainedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Regained);
            return Effect(1) ? Grave(CardId.Magnamhut) || Grave(CardId.Druiswurm) || Grave(CardId.Baldrake)
                : (Effect(0) || UnlabelledTrigger()) && Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw();
        }

        private bool RankEightPair()
        {
            return Pair(8, CardId.Spiral, CardId.Infinity, CardId.Primal, CardId.Lubellion, CardId.Magnamhut, CardId.Druiswurm);
        }

        private bool SummonDragluxion()
        {
            // Resolve the field placement before overlaying Lubellion.
            if (Bot.HasInMonstersZone(CardId.Lubellion, notDisabled: true, faceUp: true) && !Field(CardId.Regained)
                && Duel.MainPhase.ActivableCards.Any(c => c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Lubellion)))
                return false;
            return !_overlayUsed && !Field(CardId.Dragluxion) && !TachyonReady()
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Dragluxion) && RankEightPair();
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
                && Field(CardId.Regained) && Hand(CardId.Transmigration) && !Hand(CardId.Destruction) && Searchable(CardId.Destruction)
                && Bot.HasInDeck(CardId.Primal) && !EnemyBoard();
        }

        private bool PrimalEffect()
        {
            if (Card.Location != CardLocation.Hand || !Ready() || !Bot.MonsterZone.Take(5).Any(c => c == null))
                return false;
            if (Duel.Player == 1)
                return !_primalSearchUsed && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Transmigration, CardId.Destruction);
            if (Duel.CurrentChain.Count > 0)
                return false;
            if (_primalSearchUsed)
                return Field(CardId.Tachyon) && CanGivePrimal();
            return TachyonReady() || Field(CardId.Harbinger) || Field(CardId.Draglubion)
                || Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Dragluxion) && c.IsDisabled());
        }

        private bool SpiralEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.GetFaceupMonsters().Any(c => c.Level > 0 && c.Level != 8);
            return Eights() == 1 || Field(CardId.Magnamhut) || Field(CardId.Druiswurm) || Field(CardId.Baldrake);
        }

        private bool NumeronAttack()
        {
            if (Duel.Player != 0 || Duel.Turn == 1 || Duel.Phase != DuelPhase.Main1 || !Bot.HasInExtra(CardId.Numeron))
                return false;
            int power = 1000 * (1 + Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Sum(c => c.Rank));
            if (!Field(CardId.Draglubion))
                power += 8000;
            return Enemy.GetMonsterCount() == 0 ? power >= Enemy.LifePoints
                : Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && power - c.Attack >= Enemy.LifePoints);
        }

        private bool SummonDraglubion()
        {
            return !Field(CardId.Draglubion) && (NumeronAttack() ||
                Util.IsTurn1OrMain2() && TachyonReady() && (Grave(CardId.Seyfert) || _magnamhutPending))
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
            if (Enemy.GetFaceupMonsters().Count == 0 || Field(CardId.Sentry) || Hand(CardId.Seventh) && !_seventhActivated)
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
            if (Field(CardId.Satellite) || !Util.IsTurn1OrMain2() ||
                Bot.ExtraDeck.Count(c => c.IsCode(CardId.Satellite)) < 2)
                return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasRace(CardRace.Dragon) && c.IsCode(CardId.Cloud, CardId.Seyfert)).FirstOrDefault();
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
            return c.IsCode(CardId.Cloud, CardId.Seyfert, CardId.Spiral, CardId.Druiswurm, CardId.Magnamhut) && c.Attack < 3000;
        }

        private bool SatelliteEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1) || UnlabelledTrigger())
                return Duel.Player == 1 && Duel.Phase == DuelPhase.End && Bot.Deck.Count > 1;
            if (!Effect(0))
                return false;
            ClientCard battling = Bot.BattlingMonster;
            if (battling == null || !battling.IsAttack())
                return false;
            if (battling.IsCode(CardId.Harbinger))
                return Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack >= battling.Attack
                    && Enemy.BattlingMonster.Attack < 3800;
            return battling.IsCode(CardId.Tachyon, CardId.Neo) && battling.Attack < 5350;
        }

        private bool BattleNegate()
        {
            // 107 permanently negates our other monsters too. Preserve a live
            // Harbinger unless a body on the other side prevents our attacks.
            if (!Ready() || Duel.Player != 0)
                return false;
            bool protect = Bot.HasInMonstersZone(CardId.Harbinger, notDisabled: true, faceUp: true);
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
                return Grave(CardId.Transmigration) && (TachyonReady() || Duel.Player == 0)
                    || Duel.Player == 0 && !_normalSpent && Grave(CardId.Cloud) && !TachyonReady();
            if (Effect(2))
                return !TachyonReady() && (Grave(CardId.Tachyon) || Grave(CardId.Neo)) || !Field(CardId.Harbinger) && Grave(CardId.Harbinger);
            return false;
        }

        private bool SetBackrow()
        {
            if (Card.IsCode(CardId.Transmigration) && TachyonReady())
            {
                // Primal keeps a Set copy live if our only Tachyon Xyz leaves.
                // Leave the next copy in hand to split the risk of removal.
                if (Bot.HasInSpellZone(CardId.Transmigration) || !Hand(CardId.Primal)
                    || !Searchable(CardId.Transmigration) || Field(CardId.Tachyon) && Field(CardId.Neo))
                    return false;
            }
            if (Card.IsCode(CardId.Destruction) && Duel.MainPhase.CanBattlePhase && TachyonReady())
                return false;
            return DefaultSpellSet();
        }

        // Prompt routing. The Primal add is mandatory; it must work even when
        // the engine bypassed the Activate predicate. Magnamhut adds in a later
        // continuous End Phase operation with no active chain link.
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Primal)
                && link.ActivateDescription == Util.GetStringId(CardId.Primal, 1) && hint == HintMsg.AddToHand
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, CardId.Destruction, CardId.Transmigration, CardId.Seventh);
            if (_magnamhutPending && Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0
                && hint == HintMsg.AddToHand && !AI.HaveSelectedCards()
                && cards.All(c => c.Controller == 0 && (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)))
            {
                _magnamhutPending = false;
                if (Duel.Player == 0 && Field(CardId.Magnamhut) && Bot.GetMonsterCount() == 1
                    && !Hand(CardId.Seyfert) && !Hand(CardId.Cloud) && CanRecruitPrimal())
                    return Prefer(cards, min, max, CardId.Seyfert, CardId.Cloud, CardId.Infinity, CardId.Baldrake);
                return Hand(CardId.Primal) || !TachyonReady()
                    ? Prefer(cards, min, max, CardId.Baldrake, CardId.Infinity, CardId.Seyfert, CardId.Cloud, CardId.Lubellion, CardId.Primal)
                    : Prefer(cards, min, max, CardId.Primal, CardId.Baldrake, CardId.Infinity, CardId.Seyfert, CardId.Cloud);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Seyfert) && hint == HintMsg.ToGrave && exactEqual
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
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Primal))
            {
                int other = options.IndexOf(Util.GetStringId(CardId.Primal, 4));
                if (other >= 0 && CanGivePrimal() && Field(CardId.Tachyon))
                    return other;
                int own = options.IndexOf(Util.GetStringId(CardId.Primal, 3));
                if (own >= 0)
                    return own;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Dragluxion, 2))
                return Bot.HasInExtra(CardId.Satellite) || Bot.HasInExtra(CardId.Tachyon);
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == CardId.Numeron && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if ((cardId == CardId.Primal || cardId == CardId.Cloud) && Duel.Player == 1 && positions.Contains(CardPosition.FaceUpDefence))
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
                if (source == CardId.Neo)
                    return Prefer(cards, min, max, CardId.Cloud, CardId.Satellite, CardId.Dragluxion, CardId.Tachyon);
                if (source == CardId.Dragluxion || source == CardId.Draglubion || source == CardId.Harbinger || source == CardId.Tachyon)
                    return Prefer(cards, min, max, CardId.Primal, CardId.Satellite, CardId.Spiral, CardId.Infinity, CardId.Lubellion, CardId.Cloud);
                return null;
            }
            switch (source)
            {
                case CardId.Infinity:
                    return Prefer(cards, min, max, CardId.Spiral, CardId.Primal);
                case CardId.Seyfert:
                    return cards.Any(c => c.Location == CardLocation.Grave)
                        ? Prefer(cards, min, max, CardId.Primal, CardId.Infinity, CardId.Lubellion, CardId.Spiral)
                        : Prefer(cards, min, max, CardId.Cloud, CardId.Infinity, CardId.Lubellion);
                case CardId.Cloud:
                    return Prefer(cards, min, max, CardId.Primal, CardId.Harbinger, CardId.Neo, CardId.Tachyon);
                case CardId.Primal:
                    // Cloud -> Primal has only one eight. Seventh bridges to
                    // Lubellion. The Seyfert extension takes the trap instead.
                    if (Duel.Player == 0 && !TachyonReady() && (!Field(CardId.Dragluxion) || !Grave(CardId.Seyfert)) && Eights() == 1
                        && !_seventhActivated && Bot.Hand.Count > 0 && !Hand(CardId.Seventh) && !Hand(CardId.Lubellion)
                        && !Grave(CardId.Lubellion) && Bot.HasInDeck(CardId.Lubellion))
                        return Prefer(cards, min, max, CardId.Seventh, CardId.Transmigration, CardId.Destruction);
                    if (Hand(CardId.Transmigration) && Grave(CardId.Transmigration))
                        return Prefer(cards, min, max, CardId.Destruction, CardId.Transmigration, CardId.Seventh);
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, CardId.Seventh);
                case CardId.Seventh:
                    return ChooseSeventh(cards, min, max, hint);
                case CardId.Lubellion:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, CardId.Regained);
                    return Hand(CardId.Magnamhut)
                        ? Prefer(cards, min, max, CardId.Druiswurm, CardId.Baldrake, CardId.Magnamhut)
                        : Prefer(cards, min, max, CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake);
                case CardId.Magnamhut:
                case CardId.Druiswurm:
                case CardId.Baldrake:
                    if (cards.Any(c => c.Location == CardLocation.MonsterZone))
                    {
                        if (source == CardId.Baldrake && cards.Any(c => c.Controller == 0))
                            return Prefer(cards, min, max, CardId.Druiswurm, CardId.Primal, CardId.Magnamhut, CardId.Cloud, CardId.Seyfert, CardId.Spiral);
                        return Threat(cards, min, max);
                    }
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Infinity, CardId.Cloud, _CardId.EffectVeiler,
                        CardId.Seyfert, CardId.Dragluxion, CardId.Druiswurm, CardId.Magnamhut, CardId.Spiral, CardId.Primal, CardId.Lubellion);
                case CardId.Regained:
                    return Prefer(cards, min, max, CardId.Magnamhut, CardId.Baldrake, CardId.Druiswurm, CardId.Seyfert, CardId.Cloud, CardId.Infinity, CardId.Primal);
                case CardId.Dragluxion:
                    return ChooseDragluxion(cards, min, max, hint);
                case CardId.Draglubion:
                    if (hint == HintMsg.XyzMaterial)
                        return TachyonReady() ? Prefer(cards, min, max, CardId.Numeron, CardId.Tachyon, CardId.Neo, CardId.Harbinger)
                            : Prefer(cards, min, max, CardId.Tachyon, CardId.Numeron, CardId.Harbinger);
                    if (NumeronAttack())
                        return Prefer(cards, min, max, CardId.Numeron, CardId.Harbinger, CardId.Tachyon);
                    return TachyonReady() ? Prefer(cards, min, max, CardId.Harbinger, CardId.Neo, CardId.Tachyon)
                        : Prefer(cards, min, max, CardId.Neo, CardId.Tachyon, CardId.Harbinger);
                case CardId.Sentry:
                    return Threat(cards, min, max);
                case CardId.Neo:
                    IList<ClientCard> cost = cards.Where(c => c.Controller == 0 && TributeForNeo(c))
                        .Distinct().OrderBy(c => c.Attack).Take(Math.Max(min, 1)).ToList();
                    return cost.Count >= min && cost.Count > 0 ? cost : null;
                case CardId.Harbinger:
                    return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger, CardId.Draglubion);
                case CardId.Satellite:
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return TachyonReady() && !Hand(CardId.Transmigration)
                            ? Prefer(cards, min, max, CardId.Transmigration, CardId.Cloud, CardId.Seyfert)
                            : Prefer(cards, min, max, CardId.Cloud, CardId.Seyfert, CardId.Lubellion, CardId.Seventh);
                    if (min <= 1 && Bot.BattlingMonster != null && cards.Contains(Bot.BattlingMonster))
                        return new[] { Bot.BattlingMonster };
                    return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger);
                case CardId.Destruction:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger, CardId.Draglubion);
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Cloud, CardId.Primal, CardId.Seventh);
                case CardId.Numeron:
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, _CardId.InfiniteImpermanence);
            }
            return null;
        }

        private IList<ClientCard> ChooseSeventh(IList<ClientCard> cards, int min, int max, int hint)
        {
            int target = SeventhTarget();
            if (hint == HintMsg.Confirm)
                return target == CardId.Seyfert ? Prefer(cards, min, max, CardId.Sentry, CardId.Tachyon)
                    : Prefer(cards, min, max, CardId.Tachyon, CardId.Sentry);
            if (hint == HintMsg.AddToHand)
            {
                IList<ClientCard> result = Prefer(cards, min, max, target, CardId.Infinity, CardId.Seyfert, CardId.Lubellion, CardId.Cloud, CardId.Primal);
                if (result != null)
                    _seventhKeep = result[0].Id;
                return result;
            }
            if (hint == HintMsg.ToDeck && min <= 1 && max >= 1)
            {
                ClientCard putBack = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                    .OrderBy(c => c.Id == _seventhKeep)
                    .ThenBy(c => c.IsCode(CardId.Transmigration))
                    .ThenByDescending(c => cards.Count(other => other.Id == c.Id))
                    .ThenByDescending(c => c.IsCode(CardId.Spiral, CardId.Regained, CardId.Seventh, CardId.Infinity))
                    .FirstOrDefault();
                if (putBack != null)
                    return new[] { putBack };
            }
            return null;
        }

        private IList<ClientCard> ChooseDragluxion(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.XyzMaterial)
                return Prefer(cards, min, max, CardId.Satellite, CardId.Tachyon, CardId.Harbinger, CardId.Neo);
            if (hint == HintMsg.SpSummon)
            {
                // With Seyfert available to retrieve Primal, 97 can finish
                // the Bystial line by summoning C107 with 107 as material.
                if (Util.IsTurn1OrMain2() && Grave(CardId.Seyfert) && Grave(CardId.Primal) && Field(CardId.Regained)
                    && (!CanGivePrimal() || Bot.Hand.Count >= 3)
                    && Bot.HasInExtra(CardId.Neo) && Bot.HasInExtra(CardId.Tachyon))
                    return Prefer(cards, min, max, CardId.Draglubion, CardId.Tachyon, CardId.Harbinger);
                if (Util.IsTurn1OrMain2() && !Hand(CardId.Transmigration) && !Hand(CardId.Primal) && !Field(CardId.Primal)
                    && !Grave(CardId.Primal) && !Field(CardId.Harbinger))
                    return Prefer(cards, min, max, CardId.Harbinger, CardId.Tachyon, CardId.Draglubion);
                return Prefer(cards, min, max, CardId.Tachyon, CardId.Harbinger, CardId.Draglubion);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            if (_primalSearchUsed || Hand(CardId.Primal) || Field(CardId.Primal)
                || !_normalSpent && (Hand(CardId.Cloud) || Hand(CardId.Seyfert) || Hand(CardId.Seventh) && !_seventhActivated))
                return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, CardId.Primal);
            if (!_seventhActivated && Bot.Hand.Count > 0 && CanRecruitPrimal()
                && (Hand(CardId.Lubellion) || _normalSpent || !Bot.HasInDeck(CardId.Seyfert)))
                return Prefer(cards, min, max, CardId.Cloud, CardId.Primal, CardId.Transmigration);
            if (!_normalSpent && !_seventhActivated && Bot.Hand.Count > 0 && Bot.HasInDeck(CardId.Seyfert)
                && Bot.HasInExtra(CardId.Sentry) && CanRecruitPrimal())
                return Prefer(cards, min, max, CardId.Seventh, CardId.Cloud, CardId.Primal, CardId.Transmigration);
            return Prefer(cards, min, max, CardId.Primal, CardId.Transmigration, CardId.Cloud);
        }
    }
}
