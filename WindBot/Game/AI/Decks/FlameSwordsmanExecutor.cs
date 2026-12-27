using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("FlameSwordsman", "AI_FlameSwordsman")]
    public sealed class FlameSwordsmanExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Fighter = 1047075; // Fighting Flame Swordsman
            public const int DarkFlare = 94979322; // Dark Flare Swordsman
            public const int Salamandra = 37531679; // Salamandra, the Flying Flame Dragon
            public const int MaxxC = 23434538; // Maxx "C"
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Sword = 35697544; // Fighting Flame Sword
            public const int Realm = 73714736; // Flame Swordsrealm
            public const int Durendal = 37478723; // "Infernoble Arms - Durendal"
            public const int Storm = 14532163; // Lightning Storm
            public const int Fusion = 9102835; // Salamandra Fusion
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Reinforcement = 32807846; // Reinforcement of the Army
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Chain = 62091148; // Salamandra with Chain

            // Extra Deck
            public const int Flame = 45231177; // Flame Swordsman
            public const int Dragon = 36319131; // Fighting Flame Dragon
            public const int Ultimate = 324483; // Ultimate Flame Swordsman
        }

        private bool _normalSpent;
        private bool _fighterSearchSpent;
        private bool _fighterSendSpent;
        private bool _salamandraSearchSpent;
        private bool _durendalSpent;
        private bool _fusionSpent;
        private bool _doubleSpent;
        private bool _darkFlareSpent;

        public FlameSwordsmanExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Sword, SwordResponse);
            AddExecutor(ExecutorType.Activate, CardId.Storm, LightningStorm);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Reinforcement, NeedStarter);
            AddExecutor(ExecutorType.Activate, CardId.Durendal, UseDurendal);
            AddExecutor(ExecutorType.Activate, CardId.Realm, OpenRealm);
            AddExecutor(ExecutorType.Summon, CardId.Fighter, () => !Field(CardId.Fighter) || Field(CardId.Ultimate));
            AddExecutor(ExecutorType.Activate, CardId.DarkFlare, UseDarkFlare);
            AddExecutor(ExecutorType.Activate, CardId.Fighter, UseFighter);
            AddExecutor(ExecutorType.Activate, CardId.Salamandra, SearchFusion);
            AddExecutor(ExecutorType.Activate, CardId.Sword, SwordSearch);
            AddExecutor(ExecutorType.Activate, CardId.Salamandra, PrepareSalamandra);
            AddExecutor(ExecutorType.Activate, CardId.Realm, UseRealm);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, UseFusion);
            AddExecutor(ExecutorType.Activate, CardId.Chain, UseChain);
            AddExecutor(ExecutorType.Activate, CardId.Dragon, EquipDragon);
            AddExecutor(ExecutorType.Activate, CardId.Salamandra, EquipSalamandra);
            AddExecutor(ExecutorType.Activate, CardId.Ultimate, UseUltimate);
            AddExecutor(ExecutorType.Repos, Reposition);
            AddExecutor(ExecutorType.SpellSet, SetSupport);
        }

        public override bool OnSelectHand()
        {
            return false;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _normalSpent = _fighterSearchSpent = _fighterSendSpent = false;
            _salamandraSearchSpent = _durendalSpent = _fusionSpent = false;
            _doubleSpent = _darkFlareSpent = false;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
                _normalSpent = true;
        }

        public override void OnChainEnd()
        {
            // These are once-per-turn uses, including negated attempts. Never
            // infer that the search succeeded or that the Fusion was summoned.
            foreach (ChainInfo link in Duel.CurrentChainInfo.Where(c => c.ActivatePlayer == 0))
            {
                int desc = link.ActivateDescription;
                switch (link.ActivateId)
                {
                    case CardId.Fighter:
                        if (link.ActivateLocation == CardLocation.Grave)
                            _fighterSendSpent = true;
                        else
                            _fighterSearchSpent = true;
                        break;
                    case CardId.Salamandra:
                        if (desc == Util.GetStringId(CardId.Salamandra, 1))
                            _salamandraSearchSpent = true;
                        break;
                    case CardId.Durendal:
                        if (desc == Util.GetStringId(CardId.Durendal, 0) || desc == Util.GetStringId(CardId.Durendal, 1))
                            _durendalSpent = true;
                        break;
                    case CardId.Fusion:
                        if (desc == Util.GetStringId(CardId.Fusion, 0))
                            _fusionSpent = true;
                        break;
                    case CardId.Ultimate:
                        if (desc == Util.GetStringId(CardId.Ultimate, 1))
                            _doubleSpent = true;
                        break;
                    case CardId.DarkFlare:
                        if (link.ActivateLocation == CardLocation.Hand)
                            _darkFlareSpent = true;
                        break;
                }
            }
            base.OnChainEnd();
        }

        // Capture the route's resource dependencies independently of candidate
        // order. A card already in hand is not assumed to be in the Graveyard.
        private sealed class Line
        {
            internal readonly bool HaveRealm;
            internal readonly bool HaveFusion;
            internal readonly bool HaveDragon;
            internal readonly bool CanFindFusion;
            internal readonly bool CanAddAttacker;
            internal readonly bool NeedFighter;
            internal readonly bool BaseReady;
            internal readonly bool BossReady;

            internal Line(FlameSwordsmanExecutor deck)
            {
                HaveRealm = deck.Hand(CardId.Realm) || deck.Field(CardId.Realm);
                HaveFusion = deck.Hand(CardId.Fusion) || deck.Bot.HasInSpellZone(CardId.Fusion);
                HaveDragon = deck.Grave(CardId.Dragon) || deck.Field(CardId.Dragon);
                // The equip and Fighter can trigger together. A negated search
                // on a higher link has already consumed Salamandra's use.
                CanFindFusion = !deck._salamandraSearchSpent && deck.Searchable(CardId.Fusion)
                    && !deck.Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                        && link.IsActivateCode(CardId.Salamandra) && link.ActivateDescription == deck.Util.GetStringId(CardId.Salamandra, 1));
                CanAddAttacker = !deck._darkFlareSpent && !deck.Hand(CardId.DarkFlare)
                    && deck.Bot.HasInExtra(CardId.Dragon) && deck.Searchable(CardId.DarkFlare);
                BaseReady = deck.Field(CardId.Flame);
                BossReady = deck.Field(CardId.Ultimate);
                NeedFighter = !BaseReady && !BossReady && !deck.Field(CardId.Fighter)
                    && !(deck.Hand(CardId.Fighter) && !deck._normalSpent);
            }

            internal int[] FighterSearch()
            {
                if (!HaveRealm && !BaseReady)
                    return new[] { CardId.Realm, CardId.Sword, CardId.Fusion, CardId.Chain };
                return HaveFusion ? new[] { CardId.Sword, CardId.Chain, CardId.Fusion, CardId.Realm } : new[] { CardId.Fusion, CardId.Sword, CardId.Realm, CardId.Chain };
            }

            internal int[] SendTargets()
            {
                // A spare Fusion means the mill can buy the second attack.
                if (!HaveDragon && (HaveFusion || !CanFindFusion))
                    return new[] { CardId.Dragon, CardId.Salamandra };
                return new[] { CardId.Salamandra, CardId.Dragon };
            }
        }

        private bool NeedStarter()
        {
            return Ready() && !_normalSpent && !Hand(CardId.Fighter) && !Field(CardId.Fighter)
                && !Field(CardId.Ultimate) && Searchable(CardId.Fighter);
        }

        private bool UseDurendal()
        {
            if (_durendalSpent || !Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(CardId.Fighter) || Grave(CardId.Flame);
            if (!NeedStarter())
                return false;
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Card.EquipTarget != null;
            return !Field(CardId.Durendal);
        }

        private bool UseDarkFlare()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
            {
                if (enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && !new Line(this).NeedFighter)
                    return false;
                return !_darkFlareSpent && Bot.HasInExtra(CardId.Dragon)
                    && (!Field(CardId.Ultimate) || !Field(CardId.Dragon) || Duel.MainPhase.CanBattlePhase);
            }
            if (Card.Location != CardLocation.MonsterZone || !Bot.HasInDeck(CardId.Fighter))
                return false;
            if (Respond() && Duel.CurrentChainInfo.LastOrDefault()?.Targets.Contains(Card) == true)
                return true;
            return !_fighterSearchSpent && !Field(CardId.Fighter)
                && (Duel.Player == 0 ? new Line(this).NeedFighter : Duel.Phase == DuelPhase.End);
        }

        private bool UseFighter()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return !_fighterSendSpent && (Bot.HasInDeck(CardId.Salamandra) || Bot.HasInExtra(CardId.Dragon))
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            return Card.Location == CardLocation.MonsterZone && !_fighterSearchSpent
                && DefaultCheckWhetherBotCanSearch();
        }

        private bool SearchFusion()
        {
            // A legacy -1 trigger confirmation in the GY is distinct from
            // Salamandra's ignition effect in an idle main phase.
            return Ready() && Card.Location == CardLocation.Grave && !_salamandraSearchSpent
                && (ActivateDescription == Util.GetStringId(CardId.Salamandra, 1)
                    || (ActivateDescription == -1 && AI.SelectingEffectYn))
                && DefaultCheckWhetherBotCanSearch();
        }

        private bool PrepareSalamandra()
        {
            // Realm sends Fighter as cost. Its equip loses its target and can
            // search Fusion, leaving Fighter's send free for Fighting Flame Dragon.
            if (Card.Location != CardLocation.Hand || !Ready() || !Field(CardId.Fighter)
                || _fighterSendSpent || _fusionSpent || !Bot.HasInExtra(CardId.Dragon)
                || !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.Realm)
                    && c.Location == CardLocation.SpellZone && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c)))
                return false;
            Line line = new Line(this);
            return !line.BaseReady && !line.BossReady && !line.HaveDragon && !line.HaveFusion
                && line.CanFindFusion && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.SpellZone);
        }

        private bool SwordResponse()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Sword, 2))
                return Respond();
            return ActivateDescription == Util.GetStringId(CardId.Sword, 1) && EnemyBoard();
        }

        private bool SwordSearch()
        {
            if (!Ready() || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || ActivateDescription != Util.GetStringId(CardId.Sword, 0) || !DefaultCheckWhetherBotCanSearch())
                return false;
            Line line = new Line(this);
            return (line.NeedFighter && (!_normalSpent || line.CanAddAttacker))
                || (!line.HaveRealm && !line.BaseReady && !line.BossReady)
                || (line.BaseReady && !line.HaveFusion && !_fusionSpent)
                || (line.BossReady && !line.HaveDragon && line.CanAddAttacker);
        }

        private int[] SwordTargets()
        {
            Line line = new Line(this);
            // With no pieces, the Standard extender buys both a second swing
            // and the starter. Under Maxx "C" take the shorter normal-summon line.
            if (line.NeedFighter && line.CanAddAttacker && !line.HaveRealm && !line.HaveFusion
                && !line.HaveDragon && Bot.HasInDeck(CardId.Fighter) && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC))
                return new[] { CardId.DarkFlare, CardId.Fighter, CardId.Realm, CardId.Fusion, CardId.Salamandra };
            if (line.NeedFighter && !_normalSpent)
                return new[] { CardId.Fighter, CardId.DarkFlare, CardId.Realm, CardId.Fusion, CardId.Salamandra };
            if (line.NeedFighter || line.BossReady)
                return new[] { CardId.DarkFlare, CardId.Fighter, CardId.Realm, CardId.Fusion, CardId.Salamandra };
            if (!line.HaveRealm && !line.BaseReady)
                return new[] { CardId.Realm, CardId.Fusion, CardId.DarkFlare, CardId.Fighter };
            return new[] { CardId.Fusion, CardId.DarkFlare, CardId.Salamandra, CardId.Realm };
        }

        private bool OpenRealm()
        {
            if (!Ready() || (Card.Location == CardLocation.SpellZone && Card.IsFaceup()))
                return false;
            if (!Field(CardId.Realm))
                return true;
            // Each copy can summon once. Retry an interrupted line without
            // filling the last two zones needed for Fusion and the Dragon.
            return !Field(CardId.Flame) && !Field(CardId.Ultimate) && Bot.GetSpellCountWithoutField() <= 2
                && (Hand(CardId.Fighter) || Hand(CardId.Salamandra) || Field(CardId.Fighter)) && Bot.HasInExtra(CardId.Flame)
                && !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.Realm) && c.Location == CardLocation.SpellZone
                    && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool UseRealm()
        {
            if (!Ready() || Card.Location != CardLocation.SpellZone || !Card.IsFaceup())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Realm, 1)
                || (ActivateDescription == -1 && Bot.BattlingMonster != null))
            {
                ClientCard battle = Bot.BattlingMonster;
                return battle != null && battle.IsAttack() && Bot.GetFaceupMonsters().Any(IsDonor)
                    && (battle.IsCode(CardId.Ultimate) || Duel.Player == 1 || !Field(CardId.Ultimate));
            }
            if (Field(CardId.Flame) || Field(CardId.Ultimate) || !Bot.HasInExtra(CardId.Flame))
                return false;
            return RealmCost(Bot.Hand.Concat(Bot.GetFaceupMonsters())) != null;
        }

        private bool IsDonor(ClientCard c)
        {
            return c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c != Bot.BattlingMonster && !c.IsCode(CardId.Ultimate) && c.IsFaceup()
                && c.Attack >= 1000 && c.HasRace(CardRace.Warrior);
        }

        private ClientCard RealmCost(IEnumerable<ClientCard> cards)
        {
            var pool = cards.Where(c => c.Controller == 0 && c.IsMonster() &&
                (c.Location == CardLocation.Hand || (c.Location == CardLocation.MonsterZone && c.IsFaceup()))).ToList();
            var fighter = pool.Where(c => c.IsCode(CardId.Fighter))
                .OrderByDescending(c => c.EquipCards.Any(e => e.IsCode(CardId.Salamandra)))
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone).FirstOrDefault();
            var salamandra = pool.FirstOrDefault(c => c.IsCode(CardId.Salamandra));
            if (fighter != null && (!_fighterSendSpent || salamandra == null))
                return fighter;
            if (salamandra != null)
                return salamandra;
            if (!Hand(CardId.Fusion) && Bot.GetMonsterCount() > 0)
                return null;
            return pool.Where(c => c.Location == CardLocation.Hand && !c.IsCode(CardId.DarkFlare))
                .OrderByDescending(c => Bot.Hand.Count(other => other.IsCode(c.Id)))
                .ThenBy(c => c.IsCode(_CardId.AshBlossom) ? 1 : 0).FirstOrDefault();
        }

        private bool UseFusion()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.SpellZone || Card.IsFacedown())
                return Field(CardId.Flame) || Field(CardId.Ultimate);
            if (AI.SelectingEffectYn && ActivateDescription == 96)
                return Card.EquipTarget != null && Card.EquipTarget.Controller == 0;
            return !_fusionSpent && Card.EquipTarget != null && Card.EquipTarget.Controller == 0
                && Card.EquipTarget.IsCode(CardId.Flame) && Bot.HasInExtra(CardId.Ultimate)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone);
        }

        private bool CanEquipNow()
        {
            if (Field(CardId.Ultimate))
                return true;
            if (!Field(CardId.Flame) || Duel.CurrentChain.Count != 0)
                return false;
            // Do not put an equip on the base Fusion while we can upgrade it.
            return _fusionSpent || !Bot.HasInExtra(CardId.Ultimate)
                || (!Hand(CardId.Fusion) && !Field(CardId.Fusion) && Duel.SummoningCards.Count == 0);
        }

        private bool EquipDragon()
        {
            return Ready() && CanEquipNow() && (Field(CardId.Ultimate) || Duel.Phase >= DuelPhase.BattleStart);
        }

        private bool EquipSalamandra()
        {
            return Ready() && ActivateDescription != Util.GetStringId(CardId.Salamandra, 1)
                && !(ActivateDescription == -1 && AI.SelectingEffectYn && Card.Location == CardLocation.Grave)
                && CanEquipNow();
        }

        private static bool CanTurnDown(ClientCard c)
        {
            return c.IsFaceup() && c.HasType(CardType.Effect) && !c.HasType(CardType.Link)
                && !c.HasType(CardType.Token) && !c.IsMonsterImmuneTrap();
        }

        private bool UseChain()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                return !Field(CardId.Ultimate) && Grave(CardId.Flame) && Grave(CardId.Dragon) && Bot.HasInExtra(CardId.Ultimate)
                    && ((Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1)
                        || (Duel.Player == 1 && Enemy.GetMonsterCount() > 0 && Duel.Phase >= DuelPhase.BattleStart
                            && Duel.Phase <= DuelPhase.Battle));
            }
            if (!Bot.GetFaceupMonsters().Any(c => c.HasAttribute(CardAttribute.Fire)))
                return false;
            return (Duel.Player == 1 && Enemy.GetMonsters().Any(CanTurnDown))
                || (Bot.BattlingMonster != null && Bot.BattlingMonster.IsAttack());
        }

        private bool LightningStorm()
        {
            if (!Ready())
                return false;
            if (Enemy.GetSpellCount() > 0)
                return true;
            // Durendal can temporarily equip an opposing monster, search,
            // then destroy itself and release the face-up restriction on Storm.
            if (!_durendalSpent && NeedStarter() && Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.Durendal))
                && !Enemy.GetFaceupMonsters().Any(c => c.IsDefense()))
                return false;
            return Enemy.GetFaceupMonsters().Any(c => c.IsAttack());
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Storm))
            {
                int monsters = options.IndexOf(Util.GetStringId(CardId.Storm, 0));
                int spells = options.IndexOf(Util.GetStringId(CardId.Storm, 1));
                if (spells >= 0 && (monsters < 0 || Enemy.GetSpellCount() > 0))
                    return spells;
                if (monsters >= 0)
                    return monsters;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Chain)
                && desc == Util.GetStringId(CardId.Chain, 2))
                return Enemy.GetMonsters().Any(CanTurnDown);
            return base.OnSelectYesNo(desc);
        }

        // All selections are taken from the client's actual offer. Effects
        // sharing a source are separated by stage, Lua hint and candidate zone.
        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            bool resolving = Duel.GetCurrentSolvingChainInfo() != null;
            if (resolving && source == CardId.Chain && hint == HintMsg.FusionMaterial)
                return RecoveryMaterials(cards, min, max);
            if (min > 1 || max < 1)
                return null;

            if (resolving && hint == HintMsg.AddToHand)
            {
                var deck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                switch (source)
                {
                    case CardId.Fighter:
                        return Prefer(deck, min, max, new Line(this).FighterSearch());
                    case CardId.Salamandra:
                        return Hand(CardId.Fusion) || Field(CardId.Fusion) ? Prefer(deck, min, max, CardId.Chain, CardId.Fusion)
                            : Prefer(deck, min, max, CardId.Fusion, CardId.Chain);
                    case CardId.Sword:
                        return Prefer(deck, min, max, SwordTargets());
                    case CardId.Durendal:
                    case CardId.Reinforcement:
                        return Prefer(deck, min, max, CardId.Fighter);
                }
            }

            if (hint == HintMsg.ToGrave)
            {
                if (source == CardId.Fighter && resolving)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Deck || c.Location == CardLocation.Extra).ToList(),
                        min, max, new Line(this).SendTargets());
                if (source == CardId.DarkFlare && !resolving)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Extra).ToList(), min, max, CardId.Dragon, CardId.Flame);
                if (source == CardId.Realm && !resolving)
                {
                    ClientCard cost = RealmCost(cards);
                    return cost == null ? null : new[] { cost };
                }
            }

            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.DarkFlare && resolving)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Deck).ToList(), min, max, CardId.Fighter, CardId.Salamandra);
                if (source == CardId.Durendal && !resolving)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, CardId.Fighter, CardId.Flame);
                if (resolving && (source == CardId.Realm || source == CardId.Fusion || source == CardId.Chain))
                    return Prefer(cards.Where(c => c.Location == CardLocation.Extra).ToList(),
                        min, max, source == CardId.Realm ? CardId.Flame : CardId.Ultimate, CardId.Flame, CardId.Dragon);
            }

            var monsters = cards.Where(c => c.Location == CardLocation.MonsterZone).ToList();
            if (hint == HintMsg.Equip && !resolving)
            {
                if (source == CardId.Durendal)
                    return Prefer(monsters, min, max, CardId.Fighter, CardId.DarkFlare, CardId.Flame, CardId.Ultimate) ?? Threat(monsters, min, max);
                if (source == CardId.Fusion && !_fusionSpent && !Field(CardId.Ultimate))
                    return Prefer(monsters, min, max, CardId.Flame);
                if (source == CardId.Salamandra && !Field(CardId.Ultimate) && !Field(CardId.Flame))
                    return Prefer(monsters, min, max, CardId.Fighter);
                if (source == CardId.Fusion || source == CardId.Chain || source == CardId.Dragon || source == CardId.Salamandra)
                    return Prefer(monsters, min, max, CardId.Ultimate, CardId.Flame, CardId.DarkFlare, CardId.Fighter);
            }
            if (hint == HintMsg.Faceup)
            {
                if (source == CardId.Chain && resolving)
                    return Threat(monsters, min, max);
                if (source == CardId.Realm && !resolving)
                {
                    ClientCard donor = monsters.Where(IsDonor).OrderByDescending(c => c.Attacked)
                        .ThenBy(c => c.Attack).FirstOrDefault();
                    return donor == null ? null : new[] { donor };
                }
            }
            if (!resolving && hint == HintMsg.Destroy && (source == CardId.Ultimate || source == CardId.Sword))
            {
                var enemies = cards.Where(c => c.Controller == 1 && c.IsOnField()
                    && (source == CardId.Sword || c.Location == CardLocation.MonsterZone));
                ClientCard target = enemies.OrderByDescending(c => c.IsFacedown() || (!c.IsShouldNotBeTarget()
                        && !(source == CardId.Ultimate ? c.IsShouldNotBeMonsterTarget() : c.IsShouldNotBeSpellTrapTarget())))
                    .ThenByDescending(c => c.IsFaceup() && (c.IsFloodgate() || c.IsMonsterDangerous()))
                    .ThenByDescending(c => c.Location == CardLocation.MonsterZone)
                    .ThenByDescending(c => c.IsFaceup() ? c.GetDefensePower() : 0).FirstOrDefault();
                return target == null ? null : new[] { target };
            }
            return null;
        }

        private static IList<ClientCard> RecoveryMaterials(IList<ClientCard> cards, int min, int max)
        {
            // The trap shuffles back both named materials. Prefer the actual GY
            // copies, even if a second copy remains in play.
            var group = cards.Where(c => c.Controller == 0 && (c.CurrentCode == CardId.Flame || c.CurrentCode == CardId.Dragon))
                .OrderByDescending(c => c.Location == CardLocation.Grave)
                .GroupBy(c => c.CurrentCode).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
            return group.Count >= Math.Max(1, min) ? group : null;
        }

        private bool UseUltimate()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Ultimate, 1)
                || (ActivateDescription == -1 && AI.SelectingEffectYn && Bot.BattlingMonster == Card))
                return !_doubleSpent && ShouldDouble(Card);
            if (ActivateDescription != Util.GetStringId(CardId.Ultimate, 0)
                && !(ActivateDescription == -1 && Bot.BattlingMonster == null))
                return false;
            if (Duel.LastChainPlayer == 0 && Duel.CurrentChain.Count > 0)
                return false;
            return Enemy.GetMonsters().Any(c => c.IsFacedown() || (!c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()));
        }

        private bool ShouldDouble(ClientCard attacker)
        {
            if (!attacker.IsAttack() || attacker.Attack <= 0)
                return false;
            ClientCard other = Enemy.BattlingMonster;
            int opposing = other != null && other.IsFaceup() ? other.GetDefensePower() : 0;
            if (other != null && opposing >= attacker.Attack)
                return true;
            if (attacker.EquipCards.Any(c => c.IsCode(CardId.Fusion) && !c.IsDisabled()))
                return true;
            // Doubling destroys Ultimate in the End Phase. Spend it to deal
            // lethal, counting the second swing only with the Dragon equipped.
            int first = other != null && other.IsDefense() ? 0 : 2 * attacker.Attack - opposing;
            int second = 0;
            if (Duel.Player == 0 && attacker.EquipCards.Any(c => c.IsCode(CardId.Dragon) && !c.IsDisabled()))
            {
                var remaining = Enemy.GetMonsters().Where(c => c != other).ToList();
                second = remaining.Count == 0 ? 2 * attacker.Attack :
                    remaining.Where(c => c.IsFaceup() && c.IsAttack())
                        .Select(c => Math.Max(0, 2 * attacker.Attack - c.Attack)).DefaultIfEmpty().Max();
            }
            return first + second >= Enemy.LifePoints;
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (!base.OnPreBattleBetween(attacker, defender))
                return false;
            if (attacker.IsCode(CardId.Ultimate) && !_doubleSpent && !DefaultCheckWhetherCardIsNegated(attacker)
                && !defender.IsMonsterHasPreventActivationEffectInBattle())
                attacker.RealPower = Math.Max(attacker.RealPower, 2 * attacker.Attack);
            return true;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Ultimate || cardId == CardId.Flame || cardId == CardId.Fighter || cardId == CardId.DarkFlare)
                && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool Reposition()
        {
            if (Card.IsCode(CardId.Ultimate) && Ready() && !_doubleSpent && Duel.MainPhase.CanBattlePhase)
                return Card.IsDefense();
            return DefaultMonsterRepos();
        }

        private bool SetSupport()
        {
            // Retain Quick-Plays for attack declaration and targeted disruption.
            if (Card.HasType(CardType.QuickPlay) && Duel.MainPhase.CanBattlePhase && Bot.HasAttackingMonster())
                return false;
            if (Field(CardId.Ultimate) && (Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
                return Bot.GetSpellCountWithoutField() < 5;
            return DefaultSpellSet();
        }
    }
}
