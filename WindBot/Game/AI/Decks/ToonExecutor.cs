using System;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper.Enums;
using BP = WindBot.Game.AI.Decks.ToonBurnPlanner;

namespace WindBot.Game.AI.Decks
{
    // User-supplied AI_Toon.ydk; YgoCombo Toon FTK #318-324.
    // Script reference: ProjectIgnis/CardScripts 5890be8c9e5cc8571d25daecdce690c3e504dc0c.
    // The supplied list has three Table/Bookmark copies, not the guide's Limited list.
    // Test registration until matching CDB/Lua and native fixtures establish correctness.
    [Deck("Toon", "AI_Toon", "Test")]
    public sealed class ToonExecutor : DefaultExecutor
    {
        public static class CardId
        {
            public const int Blue = 53183600, Magician = 21296502, Warlock = 29436665;
            public const int Box = 8915275, Cannon = 79875176, Rabbit = 45536531;
            public const int Cat = 72921536, Eyes = 34314989, World = 7293697;
            public const int Table = 89997728, Bookmark = 91500017, Terror = 53094821;
            public const int Mind = 34298391, Bifrost = 32236916, Terraforming = 73628505;
            public const int OneForOne = 2295440, Ultimate = 71808988, Destruction = 59400890;
            public const int Raigeki = 12580477, DarkHole = 53129443;
            public const int Nibiru = 27204311, Veiler = 97268402;
            public const int Masquerena = 65741786, LittleKnight = 29301450, Dharc = 8264361;
            public const int Odin = 93483212, ChaosAngel = 22850702;
            public const int Fuwalos = 42141493, Ash = 14558127, Ogre = 59438930;
            public const int Maxx = 23434538, Droll = 94145021, Imperm = 10045474;
        }

        private const int ToonSet = 0x62;
        private const int OriginalWorld = 15259703;
        private bool _routeChosen, _ftk, _interrupted, _bookmarkUsed, _normalUsed;
        private int _acceptedSource, _summonSource, _resetTarget, _magicianMode, _eyesMode;
        private bool _awaitingChain;
        private readonly HashSet<string> _loggedOffers = new HashSet<string>();
        private readonly HashSet<int> _resetNames = new HashSet<int>();
        private readonly HashSet<ClientCard> _materialPicks = new HashSet<ClientCard>();
        private int _rabbitPlacements, _worldSearches, _magicianUses, _ultimateRecoveries;
        private int[] _mindNames;
        private ClientCard _mindSource;
        private int _mindDeclared;
        private bool _mindResolved;
        private bool _mindCatOffered;
        private bool _rabbitExtra, _rabbitGrantSeen, _usedInterruption;
        private bool _negateOffered;
        private readonly HashSet<int> _mindSpent = new HashSet<int>();
        private int _ultimateSummons;
        private bool _ftkReported;
        private int _burnStartLp;
        private int _guideRoute;
        private bool _boxSummoned;
        private bool _catLethal;
        private bool _pureLine;
        private bool _magicianWorldBridge;
        private int _fuwalosResolved;
        private bool _recoverRabbitWithEyes;
        private bool _destructionSearchNegated;
        private bool _tableForFusion;

        private bool DrollOpponent()
        {
            if (Duel.Player != 1 || !Usable()) return false;
            // Droll stops BOTH players from drawing. Do not erase our
            // already-resolved Fuwalos engine before it can replenish a
            // starterless hand. A later turn resets this flag.
            if (_fuwalosResolved > 0)
            {
                Logger.DebugWriteLine("Toon holds Droll: active Fuwalos=" + _fuwalosResolved);
                return false;
            }
            return true;
        }

        private bool CanRecoverRabbit()
        {
            return OwnMain() && !Live(CardId.Rabbit) && GraveCount(CardId.Rabbit) > 0 &&
                !_eyesRevived && (HasHand(CardId.Cat) || HasMonster(CardId.Cat) ||
                    DeckCount(CardId.Cat) > 0);
        }

        private bool OneForOneRecovery()
        {
            return !Live(CardId.Warlock) && !HasMonster(CardId.Cat) &&
                !Live(CardId.Rabbit) && (_normalUsed || !HasHand(CardId.Rabbit) &&
                    !StarterReachable()) && Available(CardId.Cat);
        }

        private int OneForOneCostScore(ClientCard c)
        {
            if (c.IsCode(CardId.Fuwalos, CardId.Maxx, CardId.Droll, CardId.Ogre, CardId.Ash))
                return 10000;
            if (c.IsCode(CardId.Blue)) return 9000; // remains contact material in GY
            if (c.IsCode(CardId.Cat) && HandCount(CardId.Cat) == 1 &&
                DeckCount(CardId.Cat) == 0) return -10000;
            if (c.IsCode(CardId.Warlock, CardId.Magician, CardId.Rabbit, CardId.Cat)) return -5000;
            return 100;
        }
        private ClientCard _boxInterruptTarget;
        private int _catTarget;
        private int _pureBoxRecycles;

        // Published 3-Table one-card FTK, YgoCombo #43 (not the
        // Limited-Table #318-324). Keep the old planner as fallback only.
        private bool PureResources()
        {
            return HandCount(CardId.Table) + DeckCount(CardId.Table) + GraveCount(CardId.Table) >= 3 &&
                (Available(CardId.Box) || HasMonster(CardId.Box) || GraveCount(CardId.Box) > 0) &&
                ExtraCopies(CardId.Ultimate, 3) > 0 &&
                (Available(CardId.Blue) || BlueMaterials() > 0);
        }

        private bool WorldStarterInHand()
        {
            return HasHand(CardId.World) || HasHand(CardId.Table) ||
                !_bookmarkUsed && HasHand(CardId.Bookmark) || HasHand(CardId.Terraforming) ||
                !_bifrostUsed && HasHand(CardId.Bifrost) && BifrostCostAvailable();
        }

        // Ash can stop the placement without disabling Rabbit or taking away
        // its extra Normal Summon. Only a fresh idle offer can place World again.
        private bool RabbitCanOpenWorld()
        {
            if (DeckCount(CardId.World) == 0) return false;
            if (HasMonster(CardId.Rabbit))
                return MainOffer(CardId.Rabbit, CardLocation.MonsterZone);
            return Duel.MainPhase != null && Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Rabbit));
        }

        private bool OpeningWorldTutor()
        {
            if (!OwnMain() || Duel.CurrentChain.Count != 0 || !Usable() ||
                WorldUp() || HasHand(CardId.World) || RabbitCanOpenWorld() ||
                DeckCount(CardId.World) == 0 ||
                !DefaultCheckWhetherBotCanSearch() || Card.Location != CardLocation.Hand) return false;
            if (Card.IsCode(CardId.Bookmark))
            {
                if (_bookmarkUsed || MainOffer(CardId.Table, CardLocation.Hand) ||
                    MainOffer(CardId.Terraforming, CardLocation.Hand)) return false;
                _bookmarkUsed = true;
            }
            if (Card.IsCode(CardId.Table) && MainOffer(CardId.Terraforming, CardLocation.Hand)) return false;
            return Accept(Card.Id);
        }

        private bool SummonCat()
        {
            if (!OwnMain() || Duel.CurrentChain.Count != 0 || HasMonster(CardId.Cat) || _catUsed) return false;
            // World tutors and Rabbit have already had priority over this offer.
            // Do not pass on the extra summon just because a stranded tutor is in hand.
            if (!HasMonster(CardId.Rabbit) && !HasHand(CardId.Rabbit) && !_normalUsed &&
                WorldUp() && DeckCount(CardId.Rabbit) > 0 &&
                MainOffer(CardId.World, CardLocation.SpellZone)) return false;
            return true;
        }

        // The published #43 burn loop needs Box. If Bookmark was spent on
        // the opener and Box is not yet accessible, follow the observed-state
        // planner instead of letting the fixed Table/Blue priorities override it.
        private bool PureBurnRouteAvailable()
        {
            return _pureLine && (!_bookmarkUsed || HasHand(CardId.Box) || Live(CardId.Box));
        }

        private bool PureBurn()
        {
            if (!PureBurnRouteAvailable() || !OwnMain() || !Live(CardId.Warlock) ||
                Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn || !Usable()) return false;
            if (Type == ExecutorType.Activate && Card.IsCode(CardId.Table) &&
                Card.Location != CardLocation.Grave && DefaultCheckWhetherBotCanSearch())
            {
                // If the published setup was interrupted, do not force its
                // search sequence: allow the adaptive planner to find Blue.
                if (BlueMaterials() == 0 && Enemy.LifePoints > 1000) return false;
                return Accept(CardId.Table);
            }
            if (Type == ExecutorType.Activate && Card.IsCode(CardId.Bookmark) &&
                Card.Location != CardLocation.Grave && !_bookmarkUsed &&
                DefaultCheckWhetherBotCanSearch())
            {
                // Three Tables first, then Bookmark to Box. If there is no
                // Table left on hand this is the published next action.
                if (BlueMaterials() == 0 && Enemy.LifePoints > 1000) return false;
                if (HasHand(CardId.Table) && MainOffer(CardId.Table, CardLocation.Hand)) return false;
                _bookmarkUsed = true;
                return Accept(CardId.Bookmark);
            }
            if (Type == ExecutorType.Activate && Card.IsCode(CardId.Box))
            {
                if (Card.Location == CardLocation.Hand) return BoxSummon();
                if (Card.Location == CardLocation.MonsterZone && GraveCount(CardId.Table) >= 2 &&
                    PureContactReady() && CanRetrieveRecycledTable() &&
                    _pureBoxRecycles < 2 && !HasMonster(CardId.Ultimate) &&
                    !HasHand(CardId.Table))
                {
                    _pureBoxRecycles++;
                    return Accept(CardId.Box);
                }
            }
            if (Type == ExecutorType.SpSummon && Card.IsCode(CardId.Ultimate) &&
                !HasMonster(CardId.Ultimate) && HasMonster(CardId.Rabbit) &&
                HasMonster(CardId.Box) && BlueMaterials() > 0 && GraveCount(CardId.Table) > 0 &&
                !HasHand(CardId.Table) && (_pureBoxRecycles >= 2 ||
                    !MainOffer(CardId.Box, CardLocation.MonsterZone)))
            {
                _ultimateSummons++;
                return AcceptSummon(CardId.Ultimate);
            }
            if (Type == ExecutorType.Activate && Card.IsCode(CardId.Ultimate) &&
                Card.Location == CardLocation.MonsterZone && GraveCount(CardId.Table) > 0 &&
                !HasHand(CardId.Table))
            {
                _ultimateRecoveries++;
                return Accept(CardId.Ultimate);
            }
            return false;
        }
        private bool _bifrostUsed, _eyesRevived, _catUsed;
        private BP.Step _burnStep;
        private BP.Result _burnPlan;
        private string _burnKey;
        private readonly HashSet<ClientCard> _summonedThisTurn = new HashSet<ClientCard>();
        private List<ClientCard> _fusionRecipe;

        // Own Extra Deck may still contain protocol placeholders on the first
        // idle packet. Use the fixed AI_Toon list less OBSERVED departures.
        private int ExtraCopies(int id, int initial)
        {
            int known = Bot.ExtraDeck.Count(c => c.IsCode(id));
            int unknown = Bot.ExtraDeck.Count(c => c.Id == 0);
            if (unknown == 0) return known;
            int outside = Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.Banished)
                .Concat(Bot.GetMonsters()).Concat(Bot.GetSpells()).Count(c => c.IsCode(id));
            return Math.Min(known + unknown, Math.Max(known, initial - outside));
        }

        private bool BifrostCostAvailable()
        {
            return ExtraCopies(CardId.Odin, 1) > 0 && ExtraCopies(CardId.ChaosAngel, 1) > 0 &&
                ExtraCopies(CardId.Ultimate, 3) > 0;
        }

        private bool BattleAvailable()
        {
            return OwnMain() && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 &&
                Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase;
        }

        private bool ReadyAttack(ClientCard c)
        {
            return c.IsFaceup() && c.IsAttack() && !c.Attacked && c.Attack > 0 &&
                (!c.IsCode(CardId.Blue) || Bot.LifePoints > 500) &&
                !(c.IsCode(CardId.Blue, CardId.Magician, CardId.Cannon) &&
                    _summonedThisTurn.Contains(c));
        }

        private bool DirectAttackKnown(ClientCard c, bool ultimate)
        {
            if (Enemy.GetMonsterCount() == 0) return true;
            if (ultimate && IsToon(c)) return true;
            return WorldUp() && c.IsCode(CardId.Blue, CardId.Magician, CardId.Cannon) &&
                !DefaultCheckWhetherCardIsNegated(c) &&
                !Enemy.GetMonsters().Any(e => e.IsFacedown() || e.HasType(CardType.Toon));
        }

        // Attack position alone does not justify delaying a Link or entering
        // battle. Leave unknown defenders and potential trades to battle AI.
        private bool HasBattlePlay()
        {
            bool ultimate = Live(CardId.Ultimate);
            var defenders = Enemy.GetMonsters();
            return Bot.GetMonsters().Any(c => ReadyAttack(c) &&
                (DirectAttackKnown(c, ultimate) || defenders.Any(d => d.IsFacedown() ||
                    c.Attack > d.GetDefensePower() || d.IsAttack() && c.Attack == d.Attack)));
        }

        private bool SkipEmptyBattle()
        {
            return BattleAvailable() && WorldUp() && Duel.CurrentChain.Count == 0 &&
                !HasBattlePlay() && Bot.GetMonsters().Any(c => c.IsAttack() && IsToon(c));
        }

        private int DirectDamage()
        {
            return AttackTotal(Bot.GetMonsters(), Live(CardId.Ultimate));
        }

        private int AttackTotal(IEnumerable<ClientCard> monsters, bool ultimate)
        {
            var attackers = monsters.Where(c => ReadyAttack(c) && DirectAttackKnown(c, ultimate)).ToList();
            return attackers.Where(c => !c.IsCode(CardId.Blue)).Sum(c => c.Attack)
                + attackers.Where(c => c.IsCode(CardId.Blue)).OrderByDescending(c => c.Attack)
                    .Take(Math.Max(0, (Bot.LifePoints - 1) / 500)).Sum(c => c.Attack);
        }

        // Only count battle damage through visible attack-position monsters.
        // Reuse the normal battle safety rules without changing later comparisons.
        private ClientCard DamageTarget(ClientCard attacker, IEnumerable<ClientCard> defenders)
        {
            foreach (ClientCard target in defenders.Where(c => c.IsFaceup() && c.IsAttack() &&
                c.Attack >= 0 && c.Attack < attacker.Attack).OrderBy(c => c.Attack))
            {
                int a = attacker.RealPower, d = target.RealPower;
                try
                {
                    attacker.RealPower = attacker.Attack;
                    target.RealPower = target.Attack;
                    if (OnPreBattleBetween(attacker, target) && attacker.RealPower >= attacker.Attack &&
                        target.RealPower <= target.Attack) return target;
                }
                finally
                {
                    attacker.RealPower = a;
                    target.RealPower = d;
                }
            }
            return null;
        }

        private int BattleDamage(IList<ClientCard> monsters, bool ultimate)
        {
            int damage = AttackTotal(monsters, ultimate);
            var targets = Enemy.GetMonsters().ToList();
            foreach (ClientCard attacker in monsters.Where(c => ReadyAttack(c) &&
                !DirectAttackKnown(c, ultimate) && !c.IsCode(CardId.Blue)).OrderByDescending(c => c.Attack))
            {
                ClientCard target = DamageTarget(attacker, targets);
                if (target == null) continue;
                damage += attacker.Attack - target.Attack;
                targets.Remove(target);
            }
            return damage;
        }

        private bool BattleLethal()
        {
            if (!BattleAvailable()) return false;
            int damage = BattleDamage(Bot.GetMonsters(), Live(CardId.Ultimate));
            if (damage == 0) return false;
            BP.Result plan = CurrentBurnPlan();
            if (plan != null && plan.Lethal) return false;
            if (damage >= Enemy.LifePoints) return true;
            return damage + CannonReach(Bot.GetMonsterCount(), Live(CardId.Cat)) >= Enemy.LifePoints;
        }

        // A battle projection only. Main Phase 2 still requires a fresh offer
        // and enough actual bodies to finish at the opponent's observed LP.
        private int CannonReach(int bodies, bool cat)
        {
            if (Live(CardId.Cannon)) return 500 * bodies;
            if (Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Cannon)))
                return 500 * (bodies + 1);
            return cat && !_catUsed && !MindBlocksActivation(CardId.Cat) &&
                WorldUp() && Available(CardId.Cannon) ? 500 * bodies : 0;
        }

        // Look for a battle finish before spending materials on a partial burn.
        // A turn-one opener never enters this handler.
        private bool BattleUltimate()
        {
            if (!BattleAvailable() || Duel.CurrentChain.Count != 0 || !Usable() ||
                DirectDamage() >= Enemy.LifePoints || BlueMaterials() == 0) return false;
            BP.Result burn = CurrentBurnPlan();
            if (burn != null && burn.Lethal) return false;
            var recipe = FindBattleFusion(null);
            return recipe != null && AcceptFusion(recipe, "projected battle lethal");
        }

        private bool AcceptFusion(List<ClientCard> recipe, string reason)
        {
            _fusionRecipe = recipe;
            Logger.DebugWriteLine("Toon Ultimate: " + reason + " materials=" +
                string.Join(",", recipe.Select(c => c.Id + "/" + c.Location)));
            return AcceptSummon(CardId.Ultimate);
        }

        private bool FusionCandidate(ClientCard c)
        {
            if (c.Controller != 0 || c.IsCode(CardId.Warlock)) return false;
            if (c.Location == CardLocation.MonsterZone)
                return c.IsFaceup() && IsToon(c) &&
                    (!c.IsCode(CardId.Rabbit, CardId.Cat, CardId.Box) || WorldUp() && !c.IsDisabled());
            // Temporary Toon type from World ends when Rabbit, Cat or Box leaves play.
            return !c.IsCode(CardId.Rabbit, CardId.Cat, CardId.Box) &&
                (c.IsCode(CardId.Blue, CardId.Magician, CardId.Ultimate, CardId.Cannon) || c.HasType(CardType.Toon));
        }

        // A search can supply one missing material. Never commit that projection
        // as a recipe. Rebuild it from the next actual summon offer instead.
        private List<ClientCard> FindBattleFusion(ClientCard search)
        {
            if (!BattleAvailable()) return null;
            var pool = Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.GetMonsters())
                .Where(FusionCandidate).ToList();
            if (search != null) pool.Add(search);
            List<ClientCard> best = null; int bestCost = int.MaxValue;
            for (int i = 0; i < pool.Count; i++)
                for (int j = i + 1; j < pool.Count; j++)
                    for (int k = j + 1; k < pool.Count; k++)
                    {
                        var m = new List<ClientCard> { pool[i], pool[j], pool[k] };
                        if ((search != null && !m.Contains(search)) || !m.Any(c => c.IsCode(CardId.Blue))) continue;
                        if (Bot.GetMonstersInMainZone().Count >= 5 &&
                            !m.Any(c => c.Location == CardLocation.MonsterZone)) continue;
                        var remaining = Bot.GetMonsters().Where(c => !m.Contains(c)).ToList();
                        int damage = 4500 + BattleDamage(remaining, true);
                        bool cat = remaining.Any(c => c.IsCode(CardId.Cat) && c.IsFaceup() &&
                            !DefaultCheckWhetherCardIsNegated(c));
                        // A returned Cannon is no longer a live or summonable finisher.
                        bool spendCannon = m.Any(c => c.IsCode(CardId.Cannon));
                        if (damage < Enemy.LifePoints && (spendCannon ||
                            damage + CannonReach(remaining.Count + 1, cat) < Enemy.LifePoints)) continue;
                        int cost = (damage < Enemy.LifePoints ? 200 : 0) + (spendCannon ? 100 : 0) +
                            m.Sum(c => c.Location == CardLocation.MonsterZone ?
                                10 + (c.IsCode(CardId.Cat, CardId.Box) ? 20 : 0) : 1);
                        if (cost < bestCost) { best = m; bestCost = cost; }
                    }
            return best;
        }
        private static readonly int[] BurnIds = { CardId.Table, CardId.Bookmark,
            CardId.Blue, CardId.World, CardId.Box, CardId.Rabbit, CardId.Cat,
            CardId.Eyes, CardId.Cannon, CardId.Ultimate, CardId.Terraforming,
            CardId.Bifrost, CardId.OneForOne, CardId.Magician, CardId.Terror };

        private int BurnId(int index) { return index >= 0 && index < BurnIds.Length ? BurnIds[index] : 0; }

        private bool MainOffer(int id, CardLocation location, int description = -1)
        {
            MainPhase main = Duel.MainPhase;
            return main != null && !MindBlocksActivation(id) &&
                Enumerable.Range(0, main.ActivableCards.Count).Any(i =>
                main.ActivableCards[i].IsCode(id) && main.ActivableCards[i].Location == location &&
                (description < 0 || main.ActivableDescs[i] == description) &&
                !DefaultCheckWhetherCardIsNegated(main.ActivableCards[i]) &&
                (!main.ActivableCards[i].IsSpell() || !DefaultSpellWillBeNegated(main.ActivableCards[i])));
        }

        private BP.State ObserveBurnState()
        {
            var state = new BP.State();
            for (int i = 0; i < BurnIds.Length; i++)
            {
                int id = BurnIds[i];
                state.Add(BP.H, i, HandCount(id));
                state.Add(BP.D, i, DeckCount(id));
                state.Add(BP.G, i, GraveCount(id));
                state.Add(BP.F, i, id == CardId.World ? (WorldUp() ? 1 : 0) :
                    Bot.GetMonsters().Count(c => c.IsCode(id) && c.IsFaceup()));
            }
            state.OtherBodies = Math.Max(0, Bot.GetMonsterCount() - state.Bodies);
            state.Life = Enemy.LifePoints;
            state.EnemyBodies = Enemy.GetMonsterCount();
            state.Extra = ExtraCopies(CardId.Ultimate, 3);
            state.WorldSearches = _worldSearches;
            state.WorldUp = WorldUp();
            state.WorldReady = MainOffer(CardId.World, CardLocation.SpellZone);
            state.RabbitReady = MainOffer(CardId.Rabbit, CardLocation.MonsterZone);
            state.BoxReady = MainOffer(CardId.Box, CardLocation.MonsterZone);
            state.UltimateReady = MainOffer(CardId.Ultimate, CardLocation.MonsterZone);
            state.BoxSummonUsed = _boxSummoned;
            state.UltimateResetUsed = _resetNames.Contains(CardId.Ultimate);
            state.BoxResetUsed = _resetNames.Contains(CardId.Box);
            state.BookmarkUsed = _bookmarkUsed;
            state.BifrostUsed = _bifrostUsed;
            state.BifrostCost = BifrostCostAvailable();
            state.EyesUsed = _eyesRevived;
            state.CatUsed = _catUsed || MindBlocksActivation(CardId.Cat);
            state.SearchAllowed = DefaultCheckWhetherBotCanSearch();
            state.GraveAllowed = !Bot.GetSpells().Concat(Enemy.GetSpells()).Any(c =>
                c.IsFaceup() && c.IsCode(47355498) && !DefaultCheckWhetherCardIsNegated(c)); // Necrovalley
            state.SpareMonsterCost = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand) ?
                0 : Bot.Hand.Count(c => c.IsCode(CardId.Ash, CardId.Ogre,
                    CardId.Fuwalos, CardId.Maxx, CardId.Droll));
            state.NormalAvailable = !_normalUsed || (Duel.MainPhase != null &&
                Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Cannon)));
            return state;
        }

        private bool BurnOffered(BP.Step p)
        {
            MainPhase m = Duel.MainPhase;
            if (m == null) return false;
            switch (p.Action)
            {
                case BP.Kind.Fusion: return m.SpecialSummonableCards.Any(c => c.IsCode(CardId.Ultimate));
                case BP.Kind.CannonSummon: return m.SummonableCards.Any(c => c.IsCode(CardId.Cannon));
                case BP.Kind.WorldSearch: return MainOffer(CardId.World, CardLocation.SpellZone);
                case BP.Kind.WorldPlace: return MainOffer(CardId.World, CardLocation.Hand);
                case BP.Kind.RabbitPlace: return MainOffer(CardId.Rabbit, CardLocation.MonsterZone);
                case BP.Kind.BoxSummon: return MainOffer(CardId.Box, CardLocation.Hand);
                case BP.Kind.BoxRecycle: return MainOffer(CardId.Box, CardLocation.MonsterZone);
                case BP.Kind.Recover: return MainOffer(CardId.Ultimate, CardLocation.MonsterZone);
                case BP.Kind.EyesRecover: return MainOffer(CardId.Eyes, CardLocation.Hand);
                case BP.Kind.CatSummon: return MainOffer(CardId.Cat, CardLocation.MonsterZone);
                case BP.Kind.CannonFinish: return MainOffer(CardId.Cannon, CardLocation.MonsterZone);
                case BP.Kind.Table: return MainOffer(CardId.Table, CardLocation.Hand);
                case BP.Kind.Bookmark: return MainOffer(CardId.Bookmark, CardLocation.Hand);
                case BP.Kind.Terraforming: return MainOffer(CardId.Terraforming, CardLocation.Hand);
                case BP.Kind.Bifrost: return MainOffer(CardId.Bifrost, CardLocation.Hand) &&
                    (Enemy.LifePoints <= 1000 || !FreeWorldSearchPending());
                case BP.Kind.OneForOne: return MainOffer(CardId.OneForOne, CardLocation.Hand);
                default: return false;
            }
        }

        private BP.Result CurrentBurnPlan()
        {
            if (!OwnMain() || !Live(CardId.Warlock) || Duel.CurrentChain.Count != 0) return null;
            BP.State state = ObserveBurnState();
            MainPhase m = Duel.MainPhase;
            string key = state.Key() + "|" + (m == null ? "" : string.Join(",", m.ActivableDescs) +
                ":" + string.Join(",", m.ActivableCards.Select(c => c.Id + "/" + c.Location)) +
                ":" + string.Join(",", m.SpecialSummonableCards.Select(c => c.Id)) +
                ":" + string.Join(",", m.SummonableCards.Select(c => c.Id)));
            if (key != _burnKey)
            {
                _burnKey = key;
                _burnPlan = BP.Plan(state, BurnOffered);
                if (_burnPlan != null)
                    Logger.DebugWriteLine("Toon burn prediction: " + (_burnPlan.Lethal ? "lethal" : "partial") +
                        " remaining=" + _burnPlan.Remaining + " nodes=" + _burnPlan.Nodes +
                        " line=" + _burnPlan.Line);
            }
            return _burnPlan;
        }

        private bool TryBurnPlan()
        {
            if (!OwnMain() || !Live(CardId.Warlock) || AI.SelectingEffectYn ||
                Duel.CurrentChain.Count != 0 || !Usable()) return false;
            BP.Result plan = CurrentBurnPlan();
            if (plan == null || plan.First == null ||
                !plan.Lethal && plan.Remaining >= Enemy.LifePoints) return false;
            BP.Step step = plan.First;
            bool matches = false;
            switch (step.Action)
            {
                case BP.Kind.Fusion: matches = Type == ExecutorType.SpSummon && Card.IsCode(CardId.Ultimate); break;
                case BP.Kind.CannonSummon: matches = Type == ExecutorType.Summon && Card.IsCode(CardId.Cannon); break;
                case BP.Kind.CannonFinish: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Cannon) &&
                    Enemy.LifePoints <= 500 * Bot.GetMonsterCount(); break;
                case BP.Kind.Table: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Table) && Card.Location != CardLocation.Grave; break;
                case BP.Kind.Bookmark: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Bookmark) && Card.Location != CardLocation.Grave; break;
                case BP.Kind.Terraforming: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Terraforming); break;
                case BP.Kind.Bifrost: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Bifrost); break;
                case BP.Kind.OneForOne: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.OneForOne); break;
                case BP.Kind.WorldSearch: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.World) && Card.Location == CardLocation.SpellZone; break;
                case BP.Kind.WorldPlace: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.World) && Card.Location == CardLocation.Hand; break;
                case BP.Kind.RabbitPlace: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Rabbit) && Card.Location == CardLocation.MonsterZone; break;
                case BP.Kind.BoxSummon: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Box) && Card.Location == CardLocation.Hand; break;
                case BP.Kind.BoxRecycle: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Box) && Card.Location == CardLocation.MonsterZone; break;
                case BP.Kind.Recover: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Ultimate) && Card.Location == CardLocation.MonsterZone; break;
                case BP.Kind.EyesRecover: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Eyes) && Card.Location == CardLocation.Hand; break;
                case BP.Kind.CatSummon: matches = Type == ExecutorType.Activate && Card.IsCode(CardId.Cat) && Card.Location == CardLocation.MonsterZone; break;
            }
            if (!matches) return false;
            _burnStep = step;
            switch (step.Action)
            {
                case BP.Kind.Bookmark: _bookmarkUsed = true; break;
                case BP.Kind.Bifrost: _bifrostUsed = true; _materialPicks.Clear(); break;
                case BP.Kind.WorldSearch: _worldSearches++; break;
                case BP.Kind.BoxSummon: _boxSummoned = true; break;
                case BP.Kind.Recover: _ultimateRecoveries++; break;
                case BP.Kind.Fusion: _ultimateSummons++; break;
                case BP.Kind.EyesRecover: _eyesMode = 2; _eyesRevived = true; break;
                case BP.Kind.CatSummon: _catUsed = true; break;
            }
            Logger.DebugWriteLine("Toon burn action: " + step + " target=" + BurnId(step.Target));
            if (step.Action == BP.Kind.Fusion) return AcceptSummon(CardId.Ultimate);
            if (step.Action == BP.Kind.CannonSummon) return true;
            return Accept(Card.Id);
        }

        private void ClearBurnPlan()
        {
            _burnKey = null; _burnPlan = null; _burnStep = null;
        }
        private bool _magicianSearched, _magicianPending, _myCardScripts;
        private int _magicianFuelBefore;

        // MyCard and legacy YGOPro use two distinct ignition offers.
        // Project Ignis uses one ignition offer and an option prompt.
        private bool IsSplitMagician()
        {
            if (_myCardScripts) return true;
            MainPhase main = Duel.MainPhase;
            return main != null && Enumerable.Range(0, main.ActivableCards.Count).Any(i =>
                main.ActivableCards[i].IsCode(CardId.Magician) &&
                main.ActivableDescs[i] == Util.GetStringId(CardId.Magician, 1));
        }

        // A face-up field whose search was stopped does not provide a
        // starter. Wait for resolution, then use the new idle menu.
        private bool WorldCanFindStarter()
        {
            return WorldUp() && (!_interrupted || _awaitingChain || Duel.CurrentChain.Count != 0 ||
                _worldSearches < 3 && MainOffer(CardId.World, CardLocation.SpellZone));
        }

        private bool StarterReachable()
        {
            return HasHand(CardId.Rabbit) || HasMonster(CardId.Rabbit) ||
                !_normalUsed && DeckCount(CardId.Rabbit) > 0 && DefaultCheckWhetherBotCanSearch() &&
                (HasHand(CardId.Bookmark) && !_bookmarkUsed || HasHand(CardId.Table) ||
                 HasHand(CardId.World) || WorldCanFindStarter() || HasHand(CardId.Terraforming) || HasHand(CardId.Bifrost));
        }

        private bool PreserveOpening()
        {
            return !Live(CardId.Warlock) && StarterReachable() &&
                (HasHand(CardId.Blue) || HasHand(CardId.Cat) || HasHand(CardId.OneForOne) ||
                 HasHand(CardId.Terror) && (HasHand(CardId.Table) || HasHand(CardId.Bookmark) || HasHand(CardId.Box)));
        }
        private string _lastStage;
        private bool OnBurnRoute() { return OwnMain() && (_ftk || Live(CardId.Warlock)); }

        // Shared deterministic route checkpoints. These describe the observed
        // board, not hypothetical successful resolutions.
        private string GuideStage()
        {
            if (Live(CardId.Warlock))
            {
                if (HasMonster(CardId.Cannon) && Enemy.LifePoints <= 500 * Bot.GetMonsterCount())
                    return "Cannon lethal";
                if (Enemy.LifePoints <= 2500 && !HasMonster(CardId.Cat) &&
                    (HasHand(CardId.Eyes) || HasHand(CardId.World) || _worldSearches < 3))
                    return "restore final tribute body";
                if (!_bookmarkUsed && HasHand(CardId.Bookmark)) return "resolve Bookmark";
                if (HasHand(CardId.Box) && !HasMonster(CardId.Box) && !_boxSummoned) return "summon Box";
                if (HasHand(CardId.Table)) return "resolve Table";
                if (HasMonster(CardId.Ultimate) && GraveCount(CardId.Table) > 0) return "recover Table or replace Ultimate";
                return "contact fusion";
            }
            if (HasMonster(CardId.Destruction)) return "establish Warlock";
            if (HasMonster(CardId.Cannon) && HasMonster(CardId.Magician) && _magicianSearched) return "summon Destruction";
            if (HasMonster(CardId.Magician))
                return _rabbitPlacements < 2 ? "second Rabbit placement" :
                    _worldSearches < 2 ? "second World search" :
                    !_magicianSearched ? "Magician search" : "optional extension / Warlock setup";
            if (HasMonster(CardId.Cat) && HasMonster(CardId.Rabbit) && WorldUp()) return "Cat resets Rabbit";
            if (!HasMonster(CardId.Rabbit)) return "summon Rabbit";
            return _worldSearches == 0 ? "first World placement/search" : "summon Cat";
        }

        private void TraceGuideStage()
        {
            if (!_ftk && !Live(CardId.Warlock)) return;
            string stage = GuideStage();
            if (stage == _lastStage) return;
            _lastStage = stage;
            Logger.DebugWriteLine("Toon guide #" + _guideRoute + " stage=" + stage +
                " LP=" + Enemy.LifePoints + " Blue=" + BlueMaterials() +
                " Table hand=" + HandCount(CardId.Table) + " GY=" + GraveCount(CardId.Table));
        }
        private int BlueMaterials()
        {
            return HandCount(CardId.Blue) + GraveCount(CardId.Blue) +
                Bot.GetMonsters().Count(c => c.IsCode(CardId.Blue));
        }

        // A description encodes the card ID in its high bits. String indexes
        // differ between the reference Lua and the user's live card scripts.
        private static bool DescriptionOf(int desc, int id)
        {
            return desc > 0 && desc / 16 == id;
        }

        public ToonExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Interruptions first; never accept our own chain as a negate target.
            AddExecutor(ExecutorType.Activate, CardId.Terror, () =>
                Duel.LastChainPlayer == 1 && !MindCoversLastEffect() && DefaultTrap());
            AddExecutor(ExecutorType.Activate, CardId.Ash, () =>
                !MindCoversLastEffect() && !HoldInterruption() && DefaultAshBlossomAndJoyousSpring());
            AddExecutor(ExecutorType.Activate, CardId.Ogre, () =>
                !MindCoversLastEffect() && !HoldInterruption() && DefaultGhostOgreAndSnowRabbit());
            AddExecutor(ExecutorType.Activate, CardId.Imperm, () =>
                !MindCoversLastEffect(true) && !HoldInterruption() && DefaultInfiniteImpermanence());
            AddExecutor(ExecutorType.Activate, CardId.Maxx, () => Duel.Player == 1 && DefaultMaxxC());
            AddExecutor(ExecutorType.Activate, CardId.Fuwalos, () => Duel.Player == 1 && Bot.GetMonsterCount() == 0 && Usable());
            AddExecutor(ExecutorType.Activate, CardId.Droll, DrollOpponent);
            AddExecutor(ExecutorType.Activate, CardId.World, ProtectWorld);
            AddExecutor(ExecutorType.Activate, OriginalWorld, ProtectWorld);
            AddExecutor(ExecutorType.Activate, CardId.Bookmark, ProtectBookmark);
            AddExecutor(ExecutorType.Activate, CardId.Mind, MindEffect);
            AddExecutor(ExecutorType.Activate, CardId.Mind, MindActivation);
            AddExecutor(ExecutorType.Activate, CardId.Box, () =>
                (!OwnMain() || Duel.CurrentChain.Count != 0) && BoxGraveEffect());
            AddExecutor(ExecutorType.Activate, CardId.Ultimate, UltimateBattleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cat, OpponentCat);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cat, SaveThreatenedCat);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dharc, DharcEffect);
            AddExecutor(ExecutorType.Activate, CardId.Destruction, () => Usable() && WantWarlock() &&
                DefaultCheckWhetherBotCanSearch() && DeckCount(CardId.Warlock) > 0 && Accept(CardId.Destruction));

            // Actual lethal first, then the bounded burn planner. Fallback
            // handlers remain available if no modeled action is legal.
            AddExecutor(ExecutorType.Activate, CardId.Cannon, CannonLethal);
            foreach (int id in new[] { CardId.Table, CardId.Bookmark, CardId.Box, CardId.Ultimate })
                AddExecutor(ExecutorType.Activate, id, PureBurn);
            AddExecutor(ExecutorType.SpSummon, CardId.Ultimate, PureBurn);
            AddExecutor(ExecutorType.GoToBattlePhase, BattleLethal);
            AddExecutor(ExecutorType.SpSummon, CardId.Ultimate, BattleUltimate);
            foreach (int id in new[] { CardId.Table, CardId.Bookmark, CardId.Terraforming,
                CardId.Bifrost, CardId.OneForOne, CardId.World, CardId.Rabbit, CardId.Box,
                CardId.Ultimate, CardId.Eyes, CardId.Cat })
                AddExecutor(ExecutorType.Activate, id, TryBurnPlan);
            AddExecutor(ExecutorType.SpSummon, CardId.Ultimate, TryBurnPlan);
            AddExecutor(ExecutorType.Summon, CardId.Cannon, TryBurnPlan);
            AddExecutor(ExecutorType.Activate, CardId.Box, BoxGraveEffect);
            AddExecutor(ExecutorType.Summon, CardId.Cannon, SummonCannonLethal);
            AddExecutor(ExecutorType.Activate, CardId.Cat, CatCannonLethal);
            AddExecutor(ExecutorType.SpSummon, CardId.Warlock, SummonWarlock);
            AddExecutor(ExecutorType.SpSummon, CardId.Destruction, SummonDestruction);
            AddExecutor(ExecutorType.Activate, CardId.Bookmark, BurnSpell);
            AddExecutor(ExecutorType.Activate, CardId.Table, BurnSpell);
            AddExecutor(ExecutorType.Activate, CardId.Terraforming, BurnSpell);
            AddExecutor(ExecutorType.Activate, CardId.Bifrost, BurnFieldSpell);
            AddExecutor(ExecutorType.Activate, CardId.Terraforming, OpeningWorldTutor);
            AddExecutor(ExecutorType.Activate, CardId.Table, OpeningWorldTutor);
            AddExecutor(ExecutorType.Activate, CardId.Bookmark, OpeningWorldTutor);
            AddExecutor(ExecutorType.Activate, CardId.Bifrost, FieldSearch);
            AddExecutor(ExecutorType.Activate, CardId.OneForOne, OneForOne);
            AddExecutor(ExecutorType.Activate, CardId.World, WorldEffect);
            AddExecutor(ExecutorType.Activate, OriginalWorld, WorldEffect);
            AddExecutor(ExecutorType.Activate, CardId.Eyes, EyesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rabbit, RabbitEffect);
            AddExecutor(ExecutorType.Summon, CardId.Rabbit, SummonRabbit);
            AddExecutor(ExecutorType.Activate, CardId.Cat, CatEffect);
            AddExecutor(ExecutorType.Summon, CardId.Cat, SummonCat);
            AddExecutor(ExecutorType.Summon, CardId.Cannon, () => Ftk() && !HasMonster(CardId.Cannon) &&
                HasMonster(CardId.Magician));
            AddExecutor(ExecutorType.Activate, CardId.Magician, MagicianEffect);
            AddExecutor(ExecutorType.Activate, CardId.Box, BoxSummon);
            AddExecutor(ExecutorType.Activate, CardId.Ultimate, RecoverUltimate);
            AddExecutor(ExecutorType.SpSummon, CardId.Ultimate, SummonUltimate);
            AddExecutor(ExecutorType.Activate, CardId.Table, StarterSearch);
            AddExecutor(ExecutorType.Activate, CardId.Bookmark, StarterSearch);
            AddExecutor(ExecutorType.Activate, CardId.Terraforming, FieldSearch);
            AddExecutor(ExecutorType.Activate, CardId.Bifrost, FieldSearch);
            // Give every offered burn line, tutor, revival and Normal Summon
            // first refusal before committing Cat's once-per-turn effect.
            AddExecutor(ExecutorType.Activate, CardId.Cat, CatRestoreWorld);
            AddExecutor(ExecutorType.SpSummon, CardId.Blue, BlueFallback);
            AddExecutor(ExecutorType.Summon, CardId.Box, () => OwnMain() && !HasMonster(CardId.Box) && Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpellSet, CardId.Terror, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, CardId.Mind, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, CardId.Imperm, DefaultSpellSet);
            AddExecutor(ExecutorType.MonsterSet, CardId.Eyes, () => OwnMain() && Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.Repos, () => Duel.Turn > 1 && DefaultMonsterRepos());

            // A surviving Warlock alone cannot make a stalled burn line work.
            // Only revisit resources after all ordinary burn handlers declined.
            AddExecutor(ExecutorType.SpSummon, CardId.Ultimate, SpentBurnFusion);
            AddExecutor(ExecutorType.Activate, CardId.Eyes, SpentBurnEyes);

            // Consider spare bodies only after the Toon lines and attacks.
            AddExecutor(ExecutorType.SpSummon, CardId.Dharc, ControlLink);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, ControlLink);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, ControlLink);

            // Last-resort plays without a working engine.
            AddExecutor(ExecutorType.SpSummon, 46772449, RescueExcitonSummon);
            AddExecutor(ExecutorType.SpSummon, 6983839, RescueTornadoSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, RescueLittleKnightSummon);
            AddExecutor(ExecutorType.SpSummon, 90448279, RescueZeusSummon);
            AddExecutor(ExecutorType.Activate, 46772449, RescueExcitonEffect);
            AddExecutor(ExecutorType.Activate, 6983839, RescueTornadoEffect);
            AddExecutor(ExecutorType.Activate, 90448279, RescueZeusEffect);
            AddExecutor(ExecutorType.GoToEndPhase, SkipEmptyBattle);
        }

        // Deliberately conservative: do not turn an intact Toon board or a
        // recoverable opening into a generic Extra Deck line. No planner calls
        // here, because Ftk() also updates the original route state.
        private bool RescueResourcesExhausted()
        {
            return !_ftk && !WorldUp() && !Live(CardId.Warlock) &&
                !Bot.Hand.Any(c => c.IsCode(CardId.Blue, CardId.Magician, CardId.Warlock,
                    CardId.Cannon, CardId.Rabbit, CardId.Cat, CardId.Box, CardId.Eyes,
                    CardId.World, CardId.Table, CardId.Bookmark, CardId.Bifrost,
                    CardId.Terraforming, CardId.OneForOne, CardId.Mind)) &&
                !HasMonster(CardId.Cat) && !HasMonster(CardId.Magician) &&
                !HasMonster(CardId.Destruction) && !HasMonster(CardId.Blue) &&
                !HasMonster(CardId.Ultimate) && !HasMonster(CardId.Cannon) &&
                !HasMonster(CardId.Warlock);
        }

        private bool RescueWindow()
        {
            return OwnMain() && Duel.Turn > 1 && Duel.CurrentChain.Count == 0 &&
                RescueResourcesExhausted() && DirectDamage() < Enemy.LifePoints;
        }

        private bool RescueMaterial(ClientCard c)
        {
            if (c.Controller != 0 || !c.IsFaceup() || !c.HasType(CardType.Effect))
                return false;
            if (c.IsCode(CardId.Rabbit))
                return DeckCount(CardId.World) == 0 && GraveCount(CardId.World) == 0;
            if (c.IsCode(CardId.Box))
                return Enemy.Graveyard.Count == 0 && GraveCount(CardId.World) == 0 &&
                    GraveCount(CardId.Table) == 0;
            return c.IsCode(CardId.Ash, CardId.Ogre, CardId.Fuwalos, CardId.Maxx, CardId.Droll);
        }

        private bool RescuePair(bool rankFour)
        {
            var bodies = Bot.GetMonsters();
            return bodies.Count == 2 && bodies.All(c => RescueMaterial(c) &&
                (!rankFour || c.Level == 4 && !c.IsExtraCard()));
        }

        private int EnemyFieldCount()
        {
            return Enemy.GetMonsterCount() + Enemy.GetSpellCount();
        }

        private bool RescueExcitonSummon()
        {
            return RescueWindow() && RescuePair(true) && Bot.GetSpellCount() == 0 &&
                EnemyFieldCount() >= 3 &&
                EnemyFieldCount() + Enemy.Hand.Count > 1 + Bot.Hand.Count &&
                AcceptSummon(46772449);
        }

        private bool RescueTornadoSummon()
        {
            return RescueWindow() && RescuePair(true) &&
                Enemy.GetSpells().Any(c => !c.IsShouldNotBeTarget()) &&
                AcceptSummon(6983839);
        }

        private bool RescueLittleKnightSummon()
        {
            return RescueWindow() && RescuePair(false) &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsShouldNotBeTarget() &&
                    c.Attack > Bot.GetMonsters().Max(m => m.Attack)) &&
                AcceptSummon(CardId.LittleKnight);
        }

        private bool RescueZeusSummon()
        {
            var bodies = Bot.GetMonsters();
            return RescueWindow() && Duel.Phase == DuelPhase.Main2 &&
                Bot.GetSpellCount() == 0 && EnemyFieldCount() >= 2 && bodies.Count == 1 &&
                bodies[0].IsFaceup() && bodies[0].IsCode(6983839, 46772449) &&
                bodies[0].Overlays.Count >= 1 && AcceptSummon(90448279);
        }

        private bool RescueExcitonEffect()
        {
            // The engine supplies the phase/card-count legality. Exciton also
            // prevents opponent damage for the rest of this turn.
            return Card.Location == CardLocation.MonsterZone && Usable() &&
                RescueResourcesExhausted() && Bot.GetMonsterCount() == 1 &&
                Bot.GetSpellCount() == 0 && EnemyFieldCount() >= 2 &&
                Card.Overlays.Count >= 1 &&
                (!OwnMain() || DirectDamage() < Enemy.LifePoints) &&
                Accept(46772449);
        }

        private bool RescueTornadoEffect()
        {
            if (Card.Location != CardLocation.MonsterZone || !Usable() ||
                Card.Overlays.Count < 1) return false;
            // On the opponent's turn prioritize persistent cards, not a Normal
            // Spell which will normally resolve even if destroyed in chain.
            return Enemy.GetSpells().Any(c => !c.IsShouldNotBeTarget() &&
                (OwnMain() || c.IsFaceup() &&
                    (c.HasType(CardType.Continuous) || c.HasType(CardType.Field) ||
                     c.HasType(CardType.Equip)))) && Accept(6983839);
        }

        private List<ClientCard> _linkPair;
        private bool _singleBanish, _spOwnPicked;

        private bool SpareLinkBody(ClientCard c)
        {
            if (c.Controller != 0 || !c.IsFaceup() || !c.HasType(CardType.Effect) ||
                c.HasType(CardType.Link) || c.IsCode(CardId.Warlock, CardId.Cannon,
                    CardId.Magician, CardId.Destruction, CardId.Ultimate)) return false;
            if (c.IsDisabled()) return true;
            if (c.IsCode(CardId.Cat, CardId.Box))
                return Bot.GetMonsters().Any(x => x != c && x.IsFaceup() && x.IsCode(c.Id));
            if (c.IsCode(CardId.Rabbit))
                return !RabbitPlacementUseful() || !MainOffer(CardId.Rabbit, CardLocation.MonsterZone);
            return c.IsCode(CardId.Blue, CardId.Ash, CardId.Ogre, CardId.Maxx, CardId.Fuwalos, CardId.Droll);
        }

        private bool DarkRevival(ClientCard c)
        {
            return c.Controller == 1 && c.Location == CardLocation.Grave && c.Id != 0 &&
                c.IsMonster() && c.HasAttribute(CardAttribute.Dark) && c.IsCanRevive();
        }

        private bool ControlLink()
        {
            if (!OwnMain() || Duel.CurrentChain.Count != 0 || Ftk() ||
                BattleAvailable() && HasBattlePlay() ||
                Live(CardId.Masquerena) || Live(CardId.LittleKnight)) return false;
            bool dharc = Card.IsCode(CardId.Dharc);
            if (dharc && !Enemy.Graveyard.Any(c => DarkRevival(c) && c.Attack >= 1800)) return false;
            var pair = Bot.GetMonsters().Where(SpareLinkBody)
                .OrderByDescending(c => dharc && c.HasAttribute(CardAttribute.Dark))
                .ThenBy(c => c.Attack).ToList();
            if (pair.Count < 2 || dharc && !pair[0].HasAttribute(CardAttribute.Dark)) return false;
            if (pair[0].IsCode(CardId.Cat, CardId.Box))
                pair.RemoveAll(c => c != pair[0] && c.IsCode(pair[0].Id));
            if (pair.Count < 2) return false;
            pair = pair.Take(2).ToList();
            if (Card.IsCode(CardId.Masquerena))
            {
                if (ExtraCopies(CardId.LittleKnight, 1) == 0 ||
                    !Bot.GetMonsters().Any(c => !pair.Contains(c) && c.IsFaceup() &&
                        c.HasType(CardType.Effect) && (SpareLinkBody(c) || c.IsCode(CardId.Cat)))) return false;
            }
            else if (!dharc && (!Enemy.GetMonsters().Any(BanishThreat) ||
                pair.Sum(c => c.Attack) > 2500)) return false;
            _linkPair = pair;
            Logger.DebugWriteLine("Toon control Link " + Card.Id + " materials=" + pair[0].Id + "," + pair[1].Id);
            return AcceptSummon(Card.Id);
        }

        private bool BanishThreat(ClientCard c)
        {
            return c.Controller == 1 && c.Location == CardLocation.MonsterZone && c.IsFaceup() &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget();
        }

        private bool MasquerenaEffect()
        {
            if (Duel.Player != 1 || Card.Location != CardLocation.MonsterZone || !Usable() ||
                Duel.LastChainPlayer == 0 || ExtraCopies(CardId.LittleKnight, 1) == 0 ||
                !Enemy.GetMonsters().Any(BanishThreat))
                return false;
            bool danger = Util.IsChainTarget(Card) || Duel.CurrentChain.Any(c => c.Controller == 1 &&
                ThreatensMonsters(c));
            // Let Cat tribute first. A newly summoned body may be cheaper.
            var partner = Bot.GetMonsters().Where(c => c != Card && c.IsFaceup() &&
                c.HasType(CardType.Effect) && (danger || SpareLinkBody(c) ||
                    c.IsCode(CardId.Cat) && (_catUsed || !WorldUp())))
                .OrderBy(c => c.IsCode(CardId.Cat, CardId.Box, CardId.Ultimate))
                .ThenBy(c => c.Attack).FirstOrDefault();
            if (partner == null) return false;
            _linkPair = new List<ClientCard> { Card, partner };
            _materialPicks.Clear();
            return Accept(CardId.Masquerena);
        }

        private bool DharcEffect()
        {
            if (!Usable()) return false;
            if (Card.Location == CardLocation.MonsterZone && OwnMain() && Enemy.Graveyard.Any(DarkRevival))
                return Accept(CardId.Dharc);
            return Card.Location == CardLocation.Grave && DefaultCheckWhetherBotCanSearch() &&
                Accept(CardId.Dharc);
        }

        private bool LittleKnightEffect()
        {
            if (Card.Location != CardLocation.MonsterZone || !Usable() ||
                !Enemy.GetMonsters().Any(BanishThreat)) return false;
            // A lower chain link may summon another monster after I:P.
            // Only the on-summon effect can be offered on an empty chain.
            bool single = ActivateDescription == Util.GetStringId(CardId.LittleKnight, 0) ||
                ActivateDescription == -1 && AI.SelectingEffectYn && Duel.CurrentChain.Count == 0 &&
                (Duel.LastSummonedCards.Contains(Card) || Card.LastLocation == CardLocation.Extra);
            if (single)
            {
                // The on-summon banish locks direct attacks for this turn.
                if (OwnMain() && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1) return false;
            }
            else if (ActivateDescription != Util.GetStringId(CardId.LittleKnight, 1) ||
                Duel.LastChainPlayer != 1) return false;
            _singleBanish = single;
            _spOwnPicked = false;
            return Accept(CardId.LittleKnight);
        }

        private bool RescueZeusEffect()
        {
            return ActivateDescription == Util.GetStringId(90448279, 1) &&
                Card.Location == CardLocation.MonsterZone && Usable() &&
                Card.Overlays.Count >= 2 && RescueResourcesExhausted() &&
                Bot.GetMonsterCount() == 1 && Bot.GetSpellCount() == 0 &&
                EnemyFieldCount() >= 2 && Accept(90448279);
        }

        public override bool OnSelectHand() { return true; }

        private int DeckCount(int id) { return Bot.GetCardCountInDeck(id); }
        private int HandCount(int id) { return Bot.Hand.Count(c => c.IsCode(id)); }
        private int GraveCount(int id) { return Bot.Graveyard.Count(c => c.IsCode(id)); }
        private bool HasHand(int id) { return HandCount(id) > 0; }
        private bool HasMonster(int id) { return Bot.GetMonsters().Any(c => c.IsCode(id) && c.IsFaceup()); }
        private bool Live(int id) { return Bot.GetMonsters().Any(c => c.IsCode(id) && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c)); }
        private bool HasSpell(int id) { return Bot.GetSpells().Any(c => c.IsCode(id) && c.IsFaceup()); }
        // A negated Perfect World no longer supplies its field effects.
        // The original spell retains its printed name even when negated.
        private bool WorldUp()
        {
            return Bot.GetSpells().Any(c => c.IsFaceup() &&
                (c.IsOriginalCode(OriginalWorld) ||
                 c.IsCode(CardId.World) && !DefaultCheckWhetherCardIsNegated(c)));
        }
        private bool Available(int id) { return HasHand(id) || DeckCount(id) > 0; }
        private bool IsToon(ClientCard c)
        {
            return c.HasType(CardType.Toon) || (c.Location == CardLocation.MonsterZone && c.IsFaceup() && WorldUp()
                && c.IsCode(CardId.Rabbit, CardId.Cat, CardId.Box));
        }

        private bool Usable()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.IsSpell() && Card.Location != CardLocation.Grave &&
                Card.Location != CardLocation.Removed)
            {
                if (DefaultSpellWillBeNegated(Card)) return false;
                // Field spells do not occupy an Impermanence column.
                if (!Card.HasType(CardType.Field) &&
                    DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            }
            return true;
        }
        private bool OwnMain()
        {
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);
        }

        // Before Warlock, use a reachability bound only to decide whether
        // to assemble the engine. The post-Warlock planner searches concrete
        // resource transitions, and all actual selections remain engine-led.
        private int BurnFuelBound()
        {
            int tables = HandCount(CardId.Table) + DeckCount(CardId.Table);
            int book = !_bookmarkUsed && Available(CardId.Bookmark) ? 1 : 0;
            int extra = ExtraCopies(CardId.Ultimate, 3);
            int recycle = (tables + GraveCount(CardId.Table) > 0 && Available(CardId.Blue) ||
                BlueMaterials() > 0 && GraveCount(CardId.Table) > 0)
                ? Math.Min(4, extra + (_resetNames.Contains(CardId.Ultimate) ? 0 : 1)) : 0;
            int fields = (HandCount(CardId.Terraforming) > 0 ? 1 : 0) +
                (!_bifrostUsed && HandCount(CardId.Bifrost) > 0 && extra > 0 &&
                 BifrostCostAvailable() ? 1 : 0);
            int one = HasHand(CardId.OneForOne) && Available(CardId.Cat) &&
                Bot.Hand.Any(c => c.IsCode(CardId.Ash, CardId.Ogre, CardId.Fuwalos, CardId.Maxx, CardId.Droll)) ? 1 : 0;
            int box = (Available(CardId.Box) || HasMonster(CardId.Box)) &&
                tables + GraveCount(CardId.Table) > 0 ? 2 : 0;
            return tables + book + recycle + fields + one + box;
        }

        // Destruction searches on summon, not as an idle ignition. A
        // negated search cannot be retried by simply keeping it on the field.
        private bool DestructionSearchBlocked()
        {
            return _destructionSearchNegated && HasMonster(CardId.Destruction) &&
                !HasHand(CardId.Warlock) && !HasMonster(CardId.Warlock);
        }

        // A spell in the deck only contributes damage if we can reach it.
        // Recheck before committing Cat or trading Magician for Warlock.
        private bool BurnAccessExhausted()
        {
            if (Duel.CurrentChain.Count != 0 || _awaitingChain || _magicianPending ||
                _worldSearches < 3 && (!_interrupted || FreeWorldSearchPending() ||
                    HasHand(CardId.World) || DeckCount(CardId.World) > 0)) return false;
            if (HasHand(CardId.Table) || !_bookmarkUsed && HasHand(CardId.Bookmark) ||
                DeckCount(CardId.World) > 0 && (HasHand(CardId.Terraforming) ||
                    !_bifrostUsed && HasHand(CardId.Bifrost) && BifrostCostAvailable()) ||
                HasHand(CardId.OneForOne) && Available(CardId.Cat) &&
                    Bot.Hand.Any(c => c.IsMonster() && !c.IsCode(CardId.Warlock))) return false;
            if (_magicianUses < 2 && HasSpareToonCost() && DefaultCheckWhetherBotCanSearch() &&
                (Live(CardId.Magician) || !_catUsed && Available(CardId.Magician))) return false;
            // Keep routes that can recover a spell or finish without searching.
            return BlueMaterials() == 0 && !Live(CardId.Ultimate) && !HasHand(CardId.Eyes) &&
                !HasHand(CardId.Cannon) && !HasMonster(CardId.Cannon);
        }

        private bool Ftk()
        {
            if (!OwnMain()) return false;
            if (Live(CardId.Warlock)) return true;
            if (DestructionSearchBlocked())
            {
                if (_ftk || !_routeChosen)
                    Logger.DebugWriteLine("Toon route: control (Destruction search negated; Warlock inaccessible)");
                _routeChosen = true;
                _ftk = false;
                _pureLine = false;
                return false;
            }
            bool search = DefaultCheckWhetherBotCanSearch();
            bool magician = HasMonster(CardId.Magician), destruction = HasMonster(CardId.Destruction);
            bool warlockAccess = HasHand(CardId.Warlock) || search && DeckCount(CardId.Warlock) > 0;
            bool rabbit = HasHand(CardId.Rabbit) || HasMonster(CardId.Rabbit);
            bool cat = HasHand(CardId.Cat) || HasMonster(CardId.Cat);
            bool discard = HasHand(CardId.Terror) || HandCount(CardId.Table) > 1 ||
                HandCount(CardId.Bookmark) > 1;
            bool one = HasHand(CardId.OneForOne) && Bot.Hand.Any(c =>
                c.IsCode(CardId.Ash, CardId.Ogre, CardId.Fuwalos, CardId.Maxx, CardId.Droll));
            int guide = cat ? 319 : HasHand(CardId.Blue) ? 318 :
                discard && HasHand(CardId.Table) ? 320 :
                discard && HasHand(CardId.Bookmark) ? 321 :
                discard && HasHand(CardId.Box) ? 322 : one ? 324 : 0;
            bool worldAccess = WorldUp() || Available(CardId.World);
            bool magicianRecovery = !_eyesRevived && GraveCount(CardId.Magician) > 0 &&
                (HasHand(CardId.Eyes) || WorldUp() && _worldSearches < 3 && DeckCount(CardId.Eyes) > 0);
            bool reachableRabbit = rabbit || !_normalUsed && (WorldCanFindStarter() || WorldStarterInHand()) &&
                DeckCount(CardId.Rabbit) > 0;
            bool pure = PureResources() && (reachableRabbit || magician || destruction || magicianRecovery) &&
                (magician || destruction || magicianRecovery || !_catUsed && Available(CardId.Magician) &&
                 (cat || Available(CardId.Cat))) && warlockAccess;
            if (pure) { _pureLine = true; guide = 43; }
            // Additional real-list routes: drawn Cannon, surplus World or
            // duplicate fuel. They need not match the guide's exact hand.
            bool extraStarter = rabbit && worldAccess &&
                (HasHand(CardId.Cannon) || HasHand(CardId.World) && HasHand(CardId.Bookmark) ||
                 HasHand(CardId.Box) && HasHand(CardId.Bookmark) ||
                 HasHand(CardId.Table) && HasHand(CardId.Bookmark));
            int bound = BurnFuelBound();
            int cannonBound = HasMonster(CardId.Cannon) ? 500 * Bot.GetMonsterCount() :
                Available(CardId.Cannon) ? 2000 : 0;
            bool battleTurn = Duel.Turn > 1;
            bool enoughPotential = bound * 1000 + cannonBound >= Enemy.LifePoints ||
                battleTurn && bound >= 2;
            bool continuation = magician || destruction ||
                _ftk && (rabbit || cat || _magicianPending || Duel.CurrentChain.Count != 0);
            bool next = warlockAccess && enoughPotential &&
                (destruction || magician || magicianRecovery || search && worldAccess && !_catUsed &&
                (pure || continuation || rabbit && (guide != 0 || extraStarter) &&
                 (cat || Available(CardId.Cat))) && Available(CardId.Magician));
            // Cat's hard OPT may be spent while its own chain is resolving.
            if (Duel.CurrentChain.Count != 0 && _catTarget == CardId.Magician &&
                warlockAccess && enoughPotential) next = true;
            if (_interrupted && Duel.CurrentChain.Count == 0 && !magician && !destruction && !magicianRecovery)
            {
                bool reachableWorld = WorldUp() || HasHand(CardId.World) ||
                    MainOffer(CardId.Rabbit, CardLocation.MonsterZone) || HasHand(CardId.Rabbit) ||
                    HasHand(CardId.Terraforming) || HasHand(CardId.Bifrost) ||
                    HasHand(CardId.Table) || !_bookmarkUsed && HasHand(CardId.Bookmark);
                // Cat is a hard OPT; a negated Cat cannot be reset into
                // another tribute that turn. Do not lock into a dead route.
                if (!reachableWorld || _catUsed || !_awaitingChain && !reachableRabbit && !cat &&
                    !MainOffer(CardId.OneForOne, CardLocation.Hand) &&
                    !(HasHand(CardId.Eyes) && CanRecoverRabbit())) next = false;
            }
            if (next && BurnAccessExhausted())
            {
                next = false;
                _pureLine = false;
                if (_loggedOffers.Add("no-burn-access"))
                    Logger.DebugWriteLine("Toon switches to control: no reachable burn spell");
            }
            if (next != _ftk || !_routeChosen && (rabbit || magician || destruction))
            {
                _routeChosen = true;
                _ftk = next;
                if (guide != 0) _guideRoute = guide;
                Logger.DebugWriteLine("Toon route: " + (next ? (Duel.Turn == 1 ? "FTK candidate" : "OTK candidate") :
                    "control") + " guide=" + _guideRoute + " spell upper bound=" + bound +
                    " LP=" + Enemy.LifePoints + " Cannon deck=" + DeckCount(CardId.Cannon) +
                    " hand=" + HandCount(CardId.Cannon));
            }
            return next;
        }

        private bool SummonRabbit()
        {
            if (!OwnMain() || HasMonster(CardId.Rabbit)) return false;
            Ftk();
            return true;
        }

        private bool WantWarlock()
        {
            return Ftk() && (Available(CardId.Warlock) || Live(CardId.Warlock));
        }

        private bool Accept(int id)
        {
            _acceptedSource = id;
            _awaitingChain = true;
            _summonSource = 0;
            return true;
        }

        private bool AcceptSummon(int id)
        {
            _summonSource = id;
            _acceptedSource = 0;
            _awaitingChain = false;
            _materialPicks.Clear();
            return true;
        }

        public override bool OnPreActivate(ClientCard card)
        {
            // Mind Scan negates the original name on both sides. We may
            // still chain our own copy above a pending declaration.
            bool allowed = base.OnPreActivate(card) && !MindBlocksActivation(card.GetNonAltartCode());
            // MyCard World search=1/reset=3; Rabbit ignition=2.
            if (card.IsCode(CardId.World) &&
                (ActivateDescription == Util.GetStringId(CardId.World, 1) && !AI.SelectingEffectYn ||
                 ActivateDescription == Util.GetStringId(CardId.World, 3) && AI.SelectingEffectYn) ||
                card.IsCode(CardId.Rabbit) && ActivateDescription == Util.GetStringId(CardId.Rabbit, 2))
                _myCardScripts = true;
            if (OwnMain()) TraceGuideStage();
            if (card.IsCode(CardId.World, OriginalWorld, CardId.Rabbit, CardId.Cat,
                CardId.Magician, CardId.Destruction, CardId.Ultimate, CardId.Eyes, CardId.Box, CardId.Cannon,
                CardId.Mind, CardId.Masquerena, CardId.LittleKnight, CardId.Dharc))
            {
                string offer = card.Id + " desc=" + ActivateDescription + " loc=" + card.Location +
                    " pos=" + card.Position + " yn=" + AI.SelectingEffectYn + " pre=" + allowed;
                if (_loggedOffers.Add(offer)) Logger.DebugWriteLine("Toon engine offer: " + offer);
            }
            return allowed;
        }

        private bool RabbitPlacementUseful()
        {
            if (DeckCount(CardId.World) == 0) return false;
            // Restoring the field also enables Box, Cat and Terror after
            // all three searches have been used.
            if (!WorldUp()) return true;
            if (_worldSearches >= 3) return false;
            if (_ftk && !Live(CardId.Warlock)) return _rabbitPlacements < 2;
            return Live(CardId.Warlock) || _rabbitPlacements < 2 ||
                !HasSpell(CardId.Mind) || !(HasMonster(CardId.Box) || HasHand(CardId.Box));
        }

        // A spent field can support Cat even when Rabbit has no World
        // left to place. Keep Rabbit for a real follow-up or a Box recycle.
        private bool RabbitExtendsControl()
        {
            if (RabbitPlacementUseful()) return true;
            if (_worldSearches < 3 && GraveCount(CardId.World) > 0 &&
                (Live(CardId.Box) || HasHand(CardId.Box))) return true;
            if (_normalUsed) return false;
            if (HasHand(CardId.Cannon) && Enemy.LifePoints <= 500 * (Bot.GetMonsterCount() + 2))
                return true;
            return !_catUsed && (HasHand(CardId.Cat) || !_bookmarkUsed && HasHand(CardId.Bookmark) &&
                DeckCount(CardId.Cat) > 0 && DefaultCheckWhetherBotCanSearch());
        }

        private bool RabbitEffect()
        {
            if (!OwnMain() || !Usable() || AI.SelectingEffectYn || Card.Location != CardLocation.MonsterZone)
                return false;
            Ftk();
            return RabbitPlacementUseful() && Accept(CardId.Rabbit);
        }

        private bool WorldEffect()
        {
            if (!OwnMain() || !Usable() || AI.SelectingEffectYn) return false;
            Ftk();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
            {
                bool finish = Live(CardId.Warlock) && !HasHand(CardId.Eyes) &&
                    GraveCount(CardId.Cat) > 0 && !HasMonster(CardId.Cat) && _worldSearches < 3 &&
                    Enemy.LifePoints <= 3500;
                return (!WorldUp() && !RabbitCanOpenWorld() || finish || RecoveryWorldInHand()) ?
                    Accept(CardId.World) : false;
            }
            // The original field spell has only one idle ignition effect.
            // The banish effect is a separate optional resolution prompt.
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup() ||
                !DefaultCheckWhetherBotCanSearch() || Duel.CurrentChain.Count != 0) return false;
            if (!Card.IsCode(CardId.World) && !DescriptionOf(ActivateDescription, CardId.World)) return false;
            _worldSearches++;
            Logger.DebugWriteLine("Toon: Perfect World search #" + _worldSearches);
            return Accept(CardId.World);
        }

        // Only use the configured card text of a known card. Description
        // offsets in the protocol are string indices, not effect numbers.
        private static string[] EffectLines(ClientCard card)
        {
            if (card == null || card.Id == 0 || card.Data == null) return new string[0];
            return card.Data.Description.ToLowerInvariant().Split(new[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool SearchesDeck(string line)
        {
            return line.Contains("from your deck") && line.Contains("to your hand") &&
                (line.Contains("add 1 ") || line.Contains("add a "));
        }

        private static bool QuickOnField(ClientCard source, string line)
        {
            return line.Contains("(quick effect)") && !line.Contains("this card is in your hand") &&
                !line.Contains("this card is in your gy") && !line.Contains("this card from your hand") &&
                !line.Contains("discard this card") &&
                (!line.Contains("detach ") || source.HasXyzMaterial(line.Contains("detach 2 ") ? 2 : 1)) &&
                (!line.Contains("send 1 equip") || source.EquipCards.Count > 0);
        }

        private static bool QuickDisable(ClientCard source, string line)
        {
            return QuickOnField(source, line) && line.Contains("target ") &&
                (line.Contains("negate its effects") || line.Contains("negate their effects") ||
                 line.Contains("negate the effects of that"));
        }

        private static bool MonsterSweep(string line)
        {
            return line.Contains("destroy all monsters") || line.Contains("destroy all cards your opponent controls") ||
                line.Contains("send all other cards from the field to the gy") ||
                line.Contains("banish all monsters") || line.Contains("destroy all other monsters");
        }

        private static bool BackRowSweep(string line)
        {
            return line.Contains("destroy all spells/traps") || line.Contains("destroy all spell and trap");
        }

        private bool ThreatensMonsters(ClientCard source)
        {
            if (source == null) return false;
            if (source.IsCode(CardId.Raigeki, CardId.DarkHole)) return true;
            string[] lines = EffectLines(source);
            foreach (string line in lines.Where(MonsterSweep))
            {
                // Numbered modes can include a monster revived before the choice.
                int threshold = line.IndexOf("+:");
                if (threshold > 0 && char.IsDigit(line[threshold - 1]))
                {
                    string condition = lines.FirstOrDefault(s => s.Contains("based on the number of"));
                    int bodies = Enemy.GetMonsters().Count(m => m.IsFaceup() &&
                        (condition == null || !condition.Contains("\"") || MentionsMonster(condition, m)));
                    if (lines.Any(s => s.Contains("special summon") && s.Contains("then"))) bodies++;
                    if (bodies < line[threshold - 1] - '0') continue;
                }
                return true;
            }
            return false;
        }

        private void ObserveRabbitGrant()
        {
            if (_rabbitGrantSeen || Duel.Player != 0 || !Duel.LastSummonedCards.Any(c =>
                c != null && c.Controller == 0 && c.IsCode(CardId.Rabbit) && !c.IsDisabled())) return;
            _rabbitGrantSeen = _rabbitExtra = true;
        }

        private bool RabbitCanReturn(ChainInfo link, ClientCard target)
        {
            if (!OwnMain() || !target.IsCode(CardId.Rabbit) || !WorldUp() || Live(CardId.Warlock) ||
                link.Targets.Count != 1 || link.ActivateLocation == CardLocation.Grave ||
                Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.RelatedCard == target))
                return false;
            // Restrict the inference to an unambiguous, targeted return.
            // Keep protecting against destruction, banish and mixed removal.
            var effects = EffectLines(link.RelatedCard).Where(s => s.Contains("target ") &&
                !s.Contains("this card from your gy")).ToList();
            if (effects.Count != 1) return false;
            string effect = effects[0];
            if (!effect.Contains("return ") || !effect.Contains("to the hand") ||
                effect.Contains("destroy") || effect.Contains("banish") || effect.Contains("negate")) return false;
            bool replay = (!_normalUsed || _rabbitExtra) && !MindBlocksActivation(CardId.Rabbit);
            bool convert = HasHand(CardId.OneForOne) && !_catUsed && !HasMonster(CardId.Cat) &&
                DeckCount(CardId.Cat) > 0 && !MindBlocksActivation(CardId.Cat) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand);
            bool exposed = Enemy.GetMonsters().Any(m => m.IsFaceup() && !m.IsDisabled() &&
                !_mindSpent.Contains(m.Id) && !MindBlocksActivation(m.Id) &&
                EffectLines(m).Any(s => QuickDisable(m, s)));
            if (!(replay && (exposed || convert) || !replay && convert && target.IsDisabled())) return false;
            Logger.DebugWriteLine("Toon saves World on return: replay=" + replay +
                " targeted negate=" + exposed + " One for One=" + convert);
            return true;
        }

        private int ResetForCurrentChain()
        {
            ChainInfo info = Duel.GetCurrentSolvingChainInfo();
            if (info == null) return 0;
            if (info.ActivatePlayer == 0 && Ftk())
            {
                if ((_pureLine && _pureBoxRecycles == 1 ||
                    _burnStep != null && _burnStep.Action == BP.Kind.BoxRecycle) &&
                    info.IsActivateCode(CardId.Box) && Live(CardId.Box) &&
                    !_resetNames.Contains(CardId.Box)) return CardId.Box;
                if (info.IsActivateCode(CardId.Cat) && Live(CardId.Rabbit) &&
                    !HasMonster(CardId.Magician) && DeckCount(CardId.World) > 0 &&
                    !_resetNames.Contains(CardId.Rabbit)) return CardId.Rabbit;
                if ((!_pureLine || _magicianWorldBridge) && info.IsActivateCode(CardId.Magician) && _magicianUses == 1 &&
                    !_resetNames.Contains(CardId.Magician) && Live(CardId.Magician))
                    return CardId.Magician;
                if (info.IsActivateCode(CardId.Ultimate) && !_resetNames.Contains(CardId.Ultimate) &&
                    Live(CardId.Ultimate) && (!HasMonster(CardId.Cannon) ||
                    Enemy.LifePoints > Bot.GetMonsterCount() * 500))
                    return CardId.Ultimate;
                // On the final Eyes activation free a zone, if the field is
                // full. Otherwise retain Cannon on field through the recovery.
                if (info.IsActivateCode(CardId.Eyes) && Bot.GetMonstersInMainZone().Count >= 5 &&
                    Live(CardId.Cannon) && !_resetNames.Contains(CardId.Cannon))
                    return CardId.Cannon;
                // Especially do not reset Rabbit on Rabbit's second placement.
                return 0;
            }
            if (info.ActivatePlayer == 0 && !Ftk())
            {
                // Reset a spent recovery only when a second target actually remains.
                // Keep an attacking Ultimate on the field during Main Phase 1.
                if (info.IsActivateCode(CardId.Ultimate) && Live(CardId.Ultimate) &&
                    !_resetNames.Contains(CardId.Ultimate) && !BattleAvailable() &&
                    Bot.Graveyard.Count(CanRecoverToon) >= 2) return CardId.Ultimate;
                // #254: reset Rabbit while replacing an already active World.
                // #256: reset Rabbit while Dark-Eyes places Mind Scan.
                if (info.IsActivateCode(CardId.Rabbit, CardId.Eyes) &&
                    Live(CardId.Rabbit) && DeckCount(CardId.World) > 0 &&
                    !_resetNames.Contains(CardId.Rabbit) &&
                    (!HasSpell(CardId.Mind) || _rabbitPlacements < 2))
                    return CardId.Rabbit;
                if (info.IsActivateCode(CardId.Box) && Live(CardId.Box) &&
                    !_resetNames.Contains(CardId.Box) && GraveCount(CardId.World) > 1)
                    return CardId.Box;
            }
            if (info.ActivatePlayer == 1)
            {
                bool sweep = ThreatensMonsters(info.RelatedCard);
                ClientCard target = Bot.GetMonsters().Where(c => IsToon(c) && c.IsFaceup() &&
                    !_resetNames.Contains(c.Id) && (sweep || info.Targets.Contains(c) &&
                        !RabbitCanReturn(info, c)))
                    .OrderByDescending(c => c.Attack).FirstOrDefault();
                return target == null ? 0 : target.Id;
            }
            return 0;
        }

        private bool ProtectWorld()
        {
            // Perfect World's only optional effect-confirmation prompt is
            // its temporary banish. Live replay: 116699155 (index 3);
            // reference Lua: index 1. Do not confuse these with idle search.
            if (!AI.SelectingEffectYn || !Card.IsFaceup() || DefaultCheckWhetherCardIsNegated(Card) ||
                !DescriptionOf(ActivateDescription, CardId.World)) return false;
            int target = ResetForCurrentChain();
            Logger.DebugWriteLine("Toon World reset offer: desc=" + ActivateDescription + " target=" + target);
            if (target == 0) return false;
            _resetTarget = target;
            return true;
        }

        private bool ProtectBookmark()
        {
            return AI.SelectingEffectYn && Card.Location == CardLocation.Grave &&
                (ActivateDescription == 96 || ActivateDescription == Util.GetStringId(CardId.Bookmark, 1));
        }

        private bool CatReady()
        {
            return OwnMain() && Duel.CurrentChain.Count == 0 && !_catUsed &&
                Card.Location == CardLocation.MonsterZone && Usable();
        }

        private bool CatRestoreWorld()
        {
            // A World left in the deck is only potential fuel. If no earlier
            // action can reach it, spend Cat for a fresh Rabbit and replan
            // from the actual summon and placement offers after resolution.
            if (WorldUp() || !CatReady() || !Available(CardId.Rabbit) ||
                DeckCount(CardId.World) == 0) return false;
            _catTarget = CardId.Rabbit;
            _catUsed = true;
            Logger.DebugWriteLine("Toon recovery: Cat into Rabbit for missing World");
            return Accept(CardId.Cat);
        }

        private bool CatEffect()
        {
            if (!WorldUp() || !CatReady()) return false;
            if (Ftk() && !Live(CardId.Warlock))
            {
                if (HasMonster(CardId.Destruction) || HasMonster(CardId.Magician)) return false;
                if (!Live(CardId.Rabbit))
                {
                    // Recover a Rabbit first when possible; its successful
                    // Special Summon also grants the extra Normal Summon.
                    if (CanRecoverRabbit() && HasHand(CardId.Eyes)) return false;
                    if (Available(CardId.Rabbit) && (!HasMonster(CardId.Rabbit) ||
                        Enemy.GetMonsterCount() > 0))
                        _catTarget = CardId.Rabbit;
                    else if (Available(CardId.Magician) &&
                        Bot.Hand.Any(c => c.HasSetcode(ToonSet)))
                        _catTarget = CardId.Magician;
                    else return false;
                }
                else
                {
                    if (!Available(CardId.Magician)) return false;
                    _catTarget = CardId.Magician;
                }
                _catUsed = true;
                return Accept(CardId.Cat);
            }
            if (Enemy.GetMonsterCount() > 0 &&
                (Available(CardId.Box) || Available(CardId.Blue) || Available(CardId.Rabbit)))
            {
                _catUsed = true;
                return Accept(CardId.Cat);
            }
            // #256: trade a spent Rabbit for a fresh copy, keeping Cat as an
            // interruption. Do not sacrifice Cat to build a worse control board.
            if (HasMonster(CardId.Rabbit) && _rabbitPlacements >= 2 &&
                DeckCount(CardId.World) > 0 && DeckCount(CardId.Rabbit) > 0 &&
                !HasMonster(CardId.Box) && !HasHand(CardId.Box))
                return Accept(CardId.Cat);
            return false;
        }

        // Give I:P first use of the spare body. Without World, Cat can
        // still tribute itself to escape removal, never an opposing monster.
        private bool SaveThreatenedCat()
        {
            if (Duel.Player != 1 || WorldUp() || _catUsed || !Usable() ||
                Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer != 1 ||
                !Util.IsChainTarget(Card) || !Available(CardId.Blue)) return false;
            _catTarget = CardId.Blue;
            return Accept(CardId.Cat);
        }

        private bool OpponentCat()
        {
            return Duel.Player == 1 && WorldUp() && Enemy.GetMonsterCount() > 0 &&
                Usable() && Card.Location == CardLocation.MonsterZone &&
                (Available(CardId.Box) || Available(CardId.Blue) || Available(CardId.Rabbit))
                && Accept(CardId.Cat);
        }

        private bool MagicianEffect()
        {
            if (!OwnMain() || !Usable() || Card.Location != CardLocation.MonsterZone ||
                !Bot.Hand.Any(c => c.HasSetcode(ToonSet))) return false;
            int mode;
            if (Ftk())
            {
                if (_magicianUses >= 2 || FreeWorldSearchPending() ||
                    RecoveryWorldInHand()) return false;
                bool bridge = NeedsRecoveryWorld();
                if (_pureLine && _magicianSearched && !(_magicianWorldBridge &&
                    HasHand(CardId.Blue) && DeckCount(CardId.Cannon) > 0 && !HasMonster(CardId.Cannon))) return false;
                if (bridge)
                    mode = 2;
                else if (_magicianWorldBridge && HasHand(CardId.Blue) &&
                    DeckCount(CardId.Cannon) > 0 && !HasMonster(CardId.Cannon) && HasHand(CardId.Table))
                    mode = 1;
                else if (!_magicianSearched && DefaultCheckWhetherBotCanSearch() &&
                    (DeckCount(CardId.Table) > 0 || (!_bookmarkUsed && DeckCount(CardId.Bookmark) > 0)))
                    mode = 2;
                else if (!HasMonster(CardId.Cannon) && DeckCount(CardId.Cannon) > 0 &&
                    HasSpareToonCost()) mode = 1;
                else if (DeckCount(CardId.Blue) > 0 && BlueMaterials() < 2 &&
                    HasSpareToonCost()) mode = 1;
                else if (DefaultCheckWhetherBotCanSearch() && DeckCount(CardId.Table) > 0 &&
                    HasSpareToonCost() && _magicianUses < 2) mode = 2;
                else return false;
            }
            else
            {
                if (!HasMonster(CardId.Blue) && DeckCount(CardId.Blue) > 0) mode = 1;
                else if (DefaultCheckWhetherBotCanSearch() && !HasHand(CardId.Terror) &&
                    !HasSpell(CardId.Terror) && DeckCount(CardId.Terror) > 0) mode = 2;
                else return false;
            }
            // MyCard c21296502.lua: e5 index 0 summon; e6 index 1 search.
            // Select the correct actual offer before cost or activation.
            bool split = IsSplitMagician();
            if (split && ActivateDescription != Util.GetStringId(CardId.Magician, mode == 2 ? 1 : 0))
                return false;
            if (mode == 2 && Ftk() && NeedsRecoveryWorld()) _magicianWorldBridge = true;
            _magicianMode = mode;
            _magicianPending = true;
            _magicianFuelBefore = HandCount(CardId.Table) + HandCount(CardId.Bookmark);
            _magicianUses++;
            Logger.DebugWriteLine("Toon Magician accepted: desc=" + ActivateDescription +
                " mode=" + (mode == 2 ? "search" : "summon") + " split=" + split);
            return Accept(CardId.Magician);
        }

        private bool HasSpareToonCost()
        {
            return Bot.Hand.Any(c => c.HasSetcode(ToonSet) && !c.IsCode(CardId.Table, CardId.Bookmark)) ||
                HandCount(CardId.Table) + HandCount(CardId.Bookmark) > 1;
        }

        // #43: the returned Rabbit and the unused World search are setup,
        // not optional extensions. Check actual idle offers, not whether
        // Warlock or a random Normal Spell happens to be in hand.
        private bool FreeWorldSearchPending()
        {
            if (!DefaultCheckWhetherBotCanSearch() || _worldSearches >= 3) return false;
            return WorldUp() && MainOffer(CardId.World, CardLocation.SpellZone) ||
                DeckCount(CardId.World) > 0 && _rabbitPlacements < 2 &&
                Live(CardId.Rabbit) && MainOffer(CardId.Rabbit, CardLocation.MonsterZone);
        }

        private bool RecoveryWorldInHand()
        {
            return _interrupted && _magicianWorldBridge && _worldSearches < 3 &&
                BlueMaterials() == 0 && HasHand(CardId.World) && DefaultCheckWhetherBotCanSearch();
        }

        private bool NeedsRecoveryWorld()
        {
            return _interrupted && !_magicianWorldBridge && _worldSearches < 3 &&
                BlueMaterials() == 0 && DeckCount(CardId.World) > 0 &&
                DeckCount(CardId.Blue) > 0 && DefaultCheckWhetherBotCanSearch() &&
                !FreeWorldSearchPending() && HasSpareToonCost();
        }

        private bool PureSetupPending()
        {
            return _pureLine && !_magicianSearched && FreeWorldSearchPending() ||
                RecoveryWorldInHand();
        }

        private bool PureContactReady()
        {
            return BlueMaterials() > 0 && Live(CardId.Rabbit) && Live(CardId.Box) &&
                ExtraCopies(CardId.Ultimate, 3) > 0;
        }

        private bool CanRetrieveRecycledTable()
        {
            // A card returned to Deck is not usable fuel without a way to
            // access it. In #43 that access is the remaining GY Table via
            // Ultimate; otherwise an already available Table/World can do it.
            return HasHand(CardId.Table) || FreeWorldSearchPending() ||
                Live(CardId.Ultimate) && MainOffer(CardId.Ultimate, CardLocation.MonsterZone) ||
                PureContactReady() && GraveCount(CardId.Table) >= 2;
        }

        private bool SummonDestruction()
        {
            if (!OwnMain() || !WantWarlock() || !Live(CardId.Magician)) return false;
            if (PureSetupPending()) return false;
            if (_magicianUses < 2 && HasSpareToonCost() &&
                MainOffer(CardId.Magician, CardLocation.MonsterZone) &&
                (NeedsRecoveryWorld() || _magicianWorldBridge && HasHand(CardId.Blue) &&
                 HasHand(CardId.Table) && DeckCount(CardId.Cannon) > 0 && !HasMonster(CardId.Cannon))) return false;
            bool fuel = HasHand(CardId.Table) || !_bookmarkUsed && HasHand(CardId.Bookmark) ||
                HasHand(CardId.Terraforming) || HasHand(CardId.Bifrost) || HasHand(CardId.OneForOne);
            if (!fuel && !_magicianSearched && DeckCount(CardId.Table) > 0 &&
                DefaultCheckWhetherBotCanSearch() && _magicianUses < 2 &&
                MainOffer(CardId.Magician, CardLocation.MonsterZone)) return false;
            if (_pureLine && (fuel || _magicianSearched) &&
                (_magicianSearched || !MainOffer(CardId.Magician, CardLocation.MonsterZone) ||
                 !HasSpareToonCost())) return AcceptSummon(CardId.Destruction);
            // One more useful Magician activation is optional, not a Cannon
            // requirement. Only wait for it if the engine actually offers it.
            if (_magicianUses < 2 && HasSpareToonCost() &&
                MainOffer(CardId.Magician, CardLocation.MonsterZone) &&
                (!_magicianSearched || !HasMonster(CardId.Cannon) && DeckCount(CardId.Cannon) > 0 ||
                 BlueMaterials() < 2 && DeckCount(CardId.Blue) > 0 ||
                 !HasMonster(CardId.Cannon) && DeckCount(CardId.Cannon) == 0 &&
                 DeckCount(CardId.Table) > 0 && HandCount(CardId.Table) < 2)) return false;
            return (fuel || _magicianSearched || GraveCount(CardId.Table) > 0 ||
                DeckCount(CardId.Table) > 0 && _worldSearches < 3) && AcceptSummon(CardId.Destruction);
        }

        private bool SummonWarlock()
        {
            return OwnMain() && WantWarlock() && HasMonster(CardId.Destruction) &&
                AcceptSummon(CardId.Warlock);
        }

        private bool BurnSpell()
        {
            if (!OwnMain() || !Live(CardId.Warlock) || !Usable() || !DefaultCheckWhetherBotCanSearch() ||
                Card.Location == CardLocation.Grave) return false;
            if (Card.IsCode(CardId.Bookmark))
            {
                if (_bookmarkUsed) return false;
                // #320/#321: Table must obtain the missing second Blue
                // before Bookmark obtains Box.
                if (BlueMaterials() < 2 && HasHand(CardId.Table) &&
                    !HasHand(CardId.Box) && !HasMonster(CardId.Box)) return false;
                _bookmarkUsed = true;
            }
            if (Card.IsCode(CardId.Table))
            {
                if (HasHand(CardId.Box) && !HasMonster(CardId.Box) && !_boxSummoned &&
                    BlueMaterials() >= 2) return false;
                // Do not spend extra Tables before the first fusion if its
                // required material and a spent Table are already available.
                if (Ftk() && Enemy.LifePoints > 3500 && _ultimateSummons == 0 &&
                    GraveCount(CardId.Table) > 0 && BlueMaterials() >= 2 &&
                    HasMonster(CardId.Box) && HasMonster(CardId.Rabbit)) return false;
            }
            if (Card.IsCode(CardId.Terraforming) && DeckCount(CardId.World) == 0) return false;
            if (_burnStartLp == 0) _burnStartLp = Enemy.LifePoints;
            return Accept(Card.Id);
        }

        private bool BurnFieldSpell()
        {
            if (!OwnMain() || !Live(CardId.Warlock) || !Usable() || _bifrostUsed ||
                !DefaultCheckWhetherBotCanSearch() || DeckCount(CardId.World) == 0) return false;
            // Do not pay three Extra Deck cards to replace a free World
            // search. An immediate 1000-damage finish is the exception.
            if (!BifrostCostAvailable() || Enemy.LifePoints > 1000 && FreeWorldSearchPending()) return false;
            _bifrostUsed = true;
            _materialPicks.Clear();
            return Accept(CardId.Bifrost);
        }

        private bool SummonCannonLethal()
        {
            // The core supplies the legal summon offer, including remaining
            // Normal Summons. Cannon can tribute itself for the last 500.
            return OwnMain() && !HasMonster(CardId.Cannon) &&
                Enemy.LifePoints > 0 && Enemy.LifePoints <= 500 * (Bot.GetMonsterCount() + 1);
        }

        private bool CatCannonLethal()
        {
            if (!OwnMain() || !WorldUp() || !Usable() ||
                Card.Location != CardLocation.MonsterZone || HasMonster(CardId.Cannon) ||
                !Available(CardId.Cannon) || Enemy.LifePoints <= 0 ||
                Enemy.LifePoints > 500 * Bot.GetMonsterCount()) return false;
            // Conservatively assume one of our monsters must be tributed.
            _catLethal = true;
            return Accept(CardId.Cat);
        }

        private bool CannonLethal()
        {
            // Never commit on a model's future damage or an expected resurrection.
            return OwnMain() && Duel.CurrentChain.Count == 0 && Usable() &&
                Enemy.LifePoints > 0 && Enemy.LifePoints <= 500 * Bot.GetMonsterCount() &&
                Accept(CardId.Cannon);
        }

        // The first Blue cannot attack on arrival. Table can supply the
        // third material without using the Cat or Box we need next turn.
        private bool CanCompleteControlFusion()
        {
            if (!BattleAvailable() || Duel.CurrentChain.Count != 0 || HasMonster(CardId.Ultimate) ||
                DeckCount(CardId.Blue) == 0 || ExtraCopies(CardId.Ultimate, 3) == 0) return false;
            if (BlueMaterials() == 0)
            {
                // A searched Blue is material, never immediate attack damage.
                int spare = Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.GetMonsters()).Count(ControlFusionMaterial);
                return spare >= 2 || spare == 1 && CanSpendRabbit();
            }
            return BlueMaterials() == 1 && CanSpendRabbit() &&
                Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Ultimate)) &&
                Bot.GetMonsters().Any(c => c.IsCode(CardId.Blue) && c.IsFaceup() &&
                    _summonedThisTurn.Contains(c));
        }

        private bool StarterSearch()
        {
            if (!OwnMain() || !Usable() || !DefaultCheckWhetherBotCanSearch() || Card.Location == CardLocation.Grave) return false;
            if (Ftk() && !Live(CardId.Warlock) && (HasHand(CardId.Rabbit) || HasMonster(CardId.Rabbit))) return false;
            bool book = Card.IsCode(CardId.Bookmark);
            if (book && _bookmarkUsed) return false;
            if (!book && !Ftk() && CanCompleteControlFusion())
            {
                _tableForFusion = true;
                Logger.DebugWriteLine("Toon: Table for Blue as Ultimate material");
                return Accept(CardId.Table);
            }
            // After the Warlock search is stopped, build actual interaction
            // instead of burning Table for a redundant search. Bookmark can
            // find Box; Table can bridge to Bookmark or get Terror directly.
            if (DestructionSearchBlocked() && WorldUp() && HasMonster(CardId.Rabbit) &&
                Card.Location == CardLocation.Hand)
            {
                bool boxNeeded = !HasHand(CardId.Box) && !HasMonster(CardId.Box) &&
                    DeckCount(CardId.Box) > 0;
                bool terrorNeeded = !HasHand(CardId.Terror) && !HasSpell(CardId.Terror) &&
                    !Bot.GetSpells().Any(c => c.IsCode(CardId.Terror)) &&
                    DeckCount(CardId.Terror) > 0;
                if (book && boxNeeded)
                {
                    _bookmarkUsed = true;
                    return Accept(CardId.Bookmark);
                }
                if (!book && boxNeeded && !_bookmarkUsed)
                {
                    if (HasHand(CardId.Bookmark)) return false;
                    if (DeckCount(CardId.Bookmark) > 0) return Accept(CardId.Table);
                }
                if (terrorNeeded && !HasHand(CardId.Box) && !HasMonster(CardId.Box))
                {
                    if (book && HasHand(CardId.Table)) return false;
                    if (book) _bookmarkUsed = true;
                    return Accept(Card.Id);
                }
                // Preserve the remaining spells for next turn when the
                // existing Cat/Box/Terror control line is established.
                return false;
            }
            bool needRabbit = !HasHand(CardId.Rabbit) && !HasMonster(CardId.Rabbit) &&
                DeckCount(CardId.Rabbit) > 0 && !_normalUsed;
            bool needCat = !HasHand(CardId.Cat) && !HasMonster(CardId.Cat) &&
                !HasMonster(CardId.Magician) && !Live(CardId.Warlock) && DeckCount(CardId.Cat) > 0;
            bool needWorld = !WorldUp() && !HasHand(CardId.World) && DeckCount(CardId.World) > 0;
            if (!Ftk() && !needRabbit && !needCat && !needWorld)
            {
                bool needBox = !HasMonster(CardId.Box) && !HasHand(CardId.Box) && Available(CardId.Box);
                bool needMind = !HasSpell(CardId.Mind) && !HasHand(CardId.Mind) &&
                    !HasHand(CardId.Eyes) && Available(CardId.Eyes);
                bool needTerror = !HasSpell(CardId.Terror) && !HasHand(CardId.Terror) &&
                    DeckCount(CardId.Terror) > 0 && !HasMonster(CardId.Box) && !HasHand(CardId.Box);
                if (!(needBox || needMind || needTerror)) return false;
                if (!book && !needTerror &&
                    (_bookmarkUsed || DeckCount(CardId.Bookmark) == 0 || HasHand(CardId.Bookmark))) return false;
                if (!book && !_bookmarkUsed && HasHand(CardId.Bookmark) && !needTerror) return false;
            }
            // Reserve Normal Spells for Warlock if the route already has access.
            if (Ftk() && (HasMonster(CardId.Magician) || HasMonster(CardId.Destruction) ||
                HasMonster(CardId.Cannon))) return false;
            if (book && !(needRabbit || needCat || needWorld || !Ftk())) return false;
            if (!book && Ftk() && !needWorld && !needRabbit && !(needCat && !WorldUp())) return false;
            if (!book && Ftk() && HasHand(CardId.Bookmark) && needRabbit) return false;
            if (book) _bookmarkUsed = true;
            return Accept(Card.Id);
        }

        private bool FieldSearch()
        {
            if (!OwnMain() || !Usable() || !DefaultCheckWhetherBotCanSearch() || WorldUp() || HasHand(CardId.World) ||
                DeckCount(CardId.World) == 0 || RabbitCanOpenWorld()) return false;
            if (Card.IsCode(CardId.Bifrost))
            {
                if (_bifrostUsed || !BifrostCostAvailable()) return false;
                _bifrostUsed = true;
                _materialPicks.Clear();
            }
            return Accept(Card.Id);
        }

        private bool OneForOne()
        {
            if (!OwnMain() || !Usable() || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand) ||
                HasMonster(CardId.Cat) || !Available(CardId.Cat)) return false;
            // A returned Rabbit gets first refusal on the next real menu.
            // Convert a stranded copy only with an offered One for One.
            if (_normalUsed && WorldUp() && !_catUsed && !Live(CardId.Warlock) &&
                HasHand(CardId.Rabbit) && !HasMonster(CardId.Rabbit) && !MindBlocksActivation(CardId.Cat) &&
                !Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Rabbit)))
                return Accept(CardId.OneForOne);
            // When the normal summon was stopped, One for One can summon
            // Cat directly from hand as well as Deck. Blue is a useful GY
            // material, not a prohibited cost. Prefer a free World/Eyes
            // recovery if it is already available.
            if (OneForOneRecovery() && Bot.Hand.Any(c => c.IsMonster() && OneForOneCostScore(c) > 0) &&
                !(CanRecoverRabbit() && (HasHand(CardId.Eyes) ||
                    WorldUp() && MainOffer(CardId.World, CardLocation.SpellZone))))
                return Accept(CardId.OneForOne);
            if (!Live(CardId.Warlock) && HasHand(CardId.Cat) ||
                !Bot.Hand.Any(c => c.IsCode(CardId.Ash, CardId.Ogre,
                    CardId.Fuwalos, CardId.Maxx, CardId.Droll))) return false;
            // #43 does not need One for One if Rabbit's extra Normal Summon
            // can summon Cat. Keep One for One as Warlock fuel.
            if (!Live(CardId.Warlock) && PureResources() && HasHand(CardId.Rabbit) &&
                (Available(CardId.Cat) || HasMonster(CardId.Cat))) return false;
            if (!Live(CardId.Warlock) && StarterReachable() &&
                (HasHand(CardId.Cat) || HasMonster(CardId.Cat) || HasHand(CardId.Blue))) return false;
            Ftk();
            return Accept(CardId.OneForOne);
        }

        private bool BoxSummon()
        {
            if (!OwnMain() || Card.Location != CardLocation.Hand || !Usable() || !WorldUp() ||
                (Ftk() && !Live(CardId.Warlock))) return false;
            _boxSummoned = true;
            return Accept(CardId.Box);
        }

        private ClientCard FindBoxInterruptTarget()
        {
            if (Duel.LastChainPlayer != 1) return null;
            ClientCard last = Duel.GetCurrentChainCard();
            if (last == null || last.Controller != 1) return null;
            // The activating copy, not another card with the same name.
            // Moving a Normal/Quick-Play Spell in GY cannot stop an active
            // copy in the S/T zone. A self-reviving monster must remain in GY.
            if (Duel.LastChainLocation == CardLocation.Grave &&
                last.Location == CardLocation.Grave && last.IsMonster() &&
                Enemy.Graveyard.Contains(last))
                return last;
            // Target-dependent GY effects (revival/recovery etc.). Only
            // consider the most recent link's actual target, never an older link.
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (link != null && link.ActivatePlayer == 1)
                return link.Targets.FirstOrDefault(c => c.Controller == 1 &&
                    c.Location == CardLocation.Grave && Enemy.Graveyard.Contains(c));
            return null;
        }

        private bool BoxGraveEffect()
        {
            if (Card.Location != CardLocation.MonsterZone || !Usable() ||
                AI.SelectingEffectYn || !DescriptionOf(ActivateDescription, CardId.Box)) return false;
            // #43 recycles on the idle menu, not as an unsolicited chain to
            // its own search or other effects. Preserve the reset window.
            if (_pureLine && OwnMain() && Live(CardId.Warlock) &&
                Duel.CurrentChain.Count != 0 && Duel.LastChainPlayer == 0) return false;
            // On our turn only recycle a spent Table when none remains accessible.
            if (OwnMain() && Live(CardId.Warlock) && HandCount(CardId.Table) == 0 &&
                DeckCount(CardId.Table) == 0 && GraveCount(CardId.Table) > 0 &&
                (HasHand(CardId.Bookmark) && !_bookmarkUsed || Live(CardId.Ultimate)))
                return false; // recovery is preferable; do not remove its target.
            if (OwnMain() && Live(CardId.Warlock) && GraveCount(CardId.Table) > 0 &&
                HandCount(CardId.Table) == 0 && DeckCount(CardId.Table) == 0 &&
                !Live(CardId.Ultimate) && CanRetrieveRecycledTable()) return Accept(CardId.Box);
            if (OwnMain() && !OnBurnRoute() && GraveCount(CardId.World) > 0 &&
                DeckCount(CardId.World) == 0 && HasMonster(CardId.Rabbit) && _worldSearches < 3)
                return Accept(CardId.Box);
            _boxInterruptTarget = FindBoxInterruptTarget();
            return _boxInterruptTarget != null && Accept(CardId.Box);
        }

        private bool RecoverUltimate()
        {
            // On our idle menu, Ultimate's ignition recovery is its only
            // activatable effect; its battle protection is not an idle action.
            if (!OwnMain() || !Usable() || AI.SelectingEffectYn ||
                Card.Location != CardLocation.MonsterZone || Duel.CurrentChain.Count != 0 ||
                !DescriptionOf(ActivateDescription, CardId.Ultimate)) return false;
            if (Live(CardId.Warlock) && (GraveCount(CardId.Table) > 0 ||
                !_bookmarkUsed && GraveCount(CardId.Bookmark) > 0) &&
                (!HasMonster(CardId.Cannon) || Enemy.LifePoints > 500 * Bot.GetMonsterCount()))
            {
                _ultimateRecoveries++;
                return Accept(CardId.Ultimate);
            }
            return (!Ftk() || BurnSpent()) && Bot.Graveyard.Any(CanRecoverToon) &&
                Accept(CardId.Ultimate);
        }

        private bool UltimateBattleEffect()
        {
            if (Duel.Player != 1 || Card.Location != CardLocation.MonsterZone ||
                !Card.IsFaceup() || !Usable()) return false;
            if (DescriptionOf(ActivateDescription, CardId.Ultimate)) return true;
            // The sole damage-calculation trigger may arrive as a generic
            // yes/no (221 -> -1), even after Ultimate dodged an earlier attack.
            // HINT_EVENT can clear UnderAttack before damage calculation.
            ClientCard defender = Bot.BattlingMonster;
            return ActivateDescription == -1 && AI.SelectingEffectYn &&
                Duel.Phase >= DuelPhase.BattleStart && Duel.Phase <= DuelPhase.Battle &&
                Enemy.BattlingMonster != null && defender != null && defender.Controller == 0 &&
                defender.Location == CardLocation.MonsterZone && defender.IsFaceup() && IsToon(defender);
        }

        private bool SummonUltimate()
        {
            if (!OwnMain() || !Usable()) return false;
            if (Ftk() && !Live(CardId.Warlock)) return false;
            if (Live(CardId.Warlock))
            {
                if (GraveCount(CardId.Table) == 0 || HasMonster(CardId.Cannon) &&
                    Enemy.LifePoints <= Bot.GetMonsterCount() * 500)
                    return false;
                // The guide's loop: 2 Blue + Rabbit, 2 Blue + old Ultimate,
                // then Blue + old Ultimate + Box. Never fuse away Cannon,
                // Warlock or the Cat reserved for the four-tribute finish.
                if (BlueMaterials() < 1) return false;
                bool oldUltimate = HasMonster(CardId.Ultimate);
                // First Ultimate must preserve Box to be the third fusion's
                // material. Don't contact fuse before Box is actually summoned.
                if (Ftk() && !oldUltimate && _ultimateSummons == 0 &&
                    (!HasMonster(CardId.Box) || BlueMaterials() < 2 || !HasMonster(CardId.Rabbit)))
                    return false;
                if (Ftk() && oldUltimate && _ultimateRecoveries < 2) return false;
                if (!oldUltimate && !(BlueMaterials() >= 2 && HasMonster(CardId.Rabbit)) &&
                    !(BlueMaterials() >= 1 && HasMonster(CardId.Rabbit) && HasMonster(CardId.Box))) return false;
                if (oldUltimate && BlueMaterials() < 2 && !HasMonster(CardId.Box)) return false;
                // Preserve an available second recovery before replacing it;
                // the recovery handler is earlier in the executor list.
                if (_ultimateSummons >= 6) return false;
                _ultimateSummons++;
                Logger.DebugWriteLine("Toon FTK contact fusion #" + _ultimateSummons +
                    " LP=" + Enemy.LifePoints + " blue=" + BlueMaterials());
                return AcceptSummon(CardId.Ultimate);
            }
            return ControlFusion();
        }

        private bool BurnSpent()
        {
            if (!OwnMain() || Duel.CurrentChain.Count != 0 || !Live(CardId.Warlock)) return false;
            BP.Result plan = CurrentBurnPlan();
            return plan == null || !plan.Lethal && plan.Remaining >= Enemy.LifePoints;
        }

        private bool SpentBurnFusion()
        {
            return Usable() && BurnSpent() && ControlFusion();
        }

        private bool SpentBurnEyes()
        {
            if (Card.Location != CardLocation.Hand || !Usable() || !BurnSpent() ||
                HasSpell(CardId.Mind) || !Available(CardId.Mind)) return false;
            _eyesMode = 1;
            return Accept(CardId.Eyes);
        }

        private bool CanSpendRabbit()
        {
            return WorldUp() && Live(CardId.Rabbit) &&
                (Live(CardId.Cat) || Live(CardId.Box) || HasHand(CardId.Terror) ||
                    Bot.GetSpells().Any(c => c.IsCode(CardId.Terror))) &&
                !(RabbitPlacementUseful() && MainOffer(CardId.Rabbit, CardLocation.MonsterZone));
        }

        private bool ControlFusion()
        {
            if (BlueMaterials() == 0 || HasMonster(CardId.Ultimate)) return false;
            var safe = Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetMonsters())
                .Where(ControlFusionMaterial).OrderByDescending(c => c.IsCode(CardId.Blue))
                .Take(3).ToList();
            if (safe.Count == 3 && safe[0].IsCode(CardId.Blue))
                return AcceptFusion(safe, "spare materials");

            // A spent Rabbit is worth converting if we keep our interruption
            // and either recover a card or gain damage this turn.
            if (safe.Count != 2 || !safe[0].IsCode(CardId.Blue)) return false;
            if (!CanSpendRabbit())
            {
                // After Cat has traded, Ultimate can replace next turn's
                // interruption with Terror while threatening 4500 now.
                if (!_catUsed || !WorldUp() || !BattleAvailable() || Live(CardId.Warlock)) return false;
                bool recoverTerror = GraveCount(CardId.Terror) > 0 && !MindBlocksActivation(CardId.Ultimate);
                if (!HasHand(CardId.Terror) && !recoverTerror) return false;
                ClientCard cat = Bot.GetMonsters().FirstOrDefault(c => c.IsCode(CardId.Cat) && FusionCandidate(c));
                if (cat == null || AttackTotal(safe.Where(c => c.Location == CardLocation.MonsterZone),
                    false) >= 4500) return false;
                safe.Add(cat);
                return AcceptFusion(safe, "spent Cat with Terror backup");
            }
            var rabbit = Bot.GetMonsters().First(c => c.IsCode(CardId.Rabbit) && c.IsFaceup());
            safe.Add(rabbit);
            bool recover = Bot.Graveyard.Any(c => !safe.Contains(c) && CanRecoverToon(c));
            bool pressure = BattleAvailable() && AttackTotal(safe.Where(c =>
                c.Location == CardLocation.MonsterZone), false) < 4500;
            if (!recover && !pressure) return false;
            return AcceptFusion(safe, recover ? "spent Rabbit and recovery" : "spent Rabbit and attack");
        }

        private bool CanRecoverToon(ClientCard c)
        {
            return c.IsCode(CardId.Bookmark, CardId.Table, CardId.World, CardId.Rabbit,
                CardId.Cat, CardId.Box, CardId.Eyes, CardId.Terror);
        }

        private bool CanRestoreControlCat()
        {
            return OwnMain() && WorldUp() && _catUsed && !_eyesRevived &&
                !HasMonster(CardId.Cat) && GraveCount(CardId.Cat) > 0 &&
                Bot.GetMonstersInMainZone().Count < 5 && !Ftk();
        }

        private bool EyesEffect()
        {
            if (!OwnMain() || !Usable() || Card.Location != CardLocation.Hand) return false;
            // Ultimate can return Eyes after its revival mode was used. Its
            // placement mode has a separate once-per-turn limit.
            if (WorldUp() && Live(CardId.Cat) && !HasSpell(CardId.Mind) &&
                Available(CardId.Mind) && !Ftk())
            {
                _eyesMode = 1;
                return Accept(CardId.Eyes);
            }
            if (!Live(CardId.Warlock) && CanRecoverRabbit() && !HasMonster(CardId.Magician) &&
                !HasMonster(CardId.Destruction))
            {
                _recoverRabbitWithEyes = true;
                _eyesMode = 2;
                _eyesRevived = true;
                return Accept(CardId.Eyes);
            }
            if (!Live(CardId.Warlock) && !_eyesRevived && GraveCount(CardId.Magician) > 0 &&
                !HasMonster(CardId.Magician) && Available(CardId.Warlock))
            {
                _eyesMode = 2;
                _eyesRevived = true;
                return Accept(CardId.Eyes);
            }
            // Cat was spent establishing Rabbit; restoring it now supplies
            // an opponent-turn tribute interruption rather than passing on Rabbit alone.
            if (CanRestoreControlCat())
            {
                _eyesMode = 2;
                _eyesRevived = true;
                return Accept(CardId.Eyes);
            }
            if (Live(CardId.Warlock) && !_eyesRevived &&
                (GraveCount(CardId.Cat) > 0 && !HasMonster(CardId.Cat) ||
                 GraveCount(CardId.Cannon) > 0 && !HasMonster(CardId.Cannon)) &&
                (Enemy.LifePoints <= 2500 || _ultimateSummons >= 3))
                _eyesMode = 2;
            else if (Ftk() || (!DestructionSearchBlocked() && PreserveOpening()) ||
                Live(CardId.Warlock)) return false;
            else if (!HasSpell(CardId.Mind) && Available(CardId.Mind) && !Ftk()) _eyesMode = 1;
            else if (!Ftk() && Bot.Graveyard.Any(c => c.IsCode(CardId.Rabbit, CardId.Cat, CardId.Box, CardId.Blue, CardId.Magician)))
                _eyesMode = 2;
            else return false;
            if (_eyesMode == 2) _eyesRevived = true;
            return Accept(CardId.Eyes);
        }

        private bool BlueFallback()
        {
            return OwnMain() && !Ftk() && WorldUp() && Bot.LifePoints > 500 &&
                Bot.GetMonsterCount() >= 3 && !HasMonster(CardId.Blue) &&
                !HasMonster(CardId.Ultimate) && !HasMonster(CardId.Cat) &&
                !HasMonster(CardId.Box) && AcceptSummon(CardId.Blue);
        }

        private void ClearMindDeclaration()
        {
            _mindNames = null;
            _mindSource = null;
            _mindDeclared = 0;
            _mindResolved = false;
        }

        private bool MindSourceLive()
        {
            return _mindSource != null && _mindSource.IsFaceup() && _mindSource.IsCode(CardId.Mind) &&
                Bot.SpellZone.Contains(_mindSource) && !DefaultTrapWillBeNegated(_mindSource);
        }

        private bool MindBlocksActivation(int id)
        {
            return _mindResolved && id == _mindDeclared && MindSourceLive();
        }

        private bool MindCoversLastEffect(bool checkImpermTarget = false)
        {
            if (!_mindResolved || Duel.LastChainPlayer != 1 || !MindSourceLive()) return false;
            // Compare the original name at activation, even if the card moved
            // to pay a cost. A different effect above it still needs an answer.
            var last = Duel.CurrentChainInfo.LastOrDefault();
            if (last == null || last.ActivatePlayer != 1 || !last.IsActivateCode(_mindDeclared)) return false;
            if (checkImpermTarget)
            {
                var target = DefaultGetDisableMonsterTarget();
                if (target == null || !target.IsOriginalCode(_mindDeclared)) return false;
            }
            Logger.DebugWriteLine("Toon holds " + Card.Name + ": Mind Scan covers " + _mindDeclared);
            return true;
        }

        private bool MindActivation()
        {
            // A set continuous Trap opens separately from its name declaration.
            return Card.Location == CardLocation.SpellZone && Card.IsFacedown() &&
                Usable() && !DefaultTrapWillBeNegated(Card) && Accept(CardId.Mind);
        }

        // Reserve responses only for a recognizable low-impact search.
        // Unknown effects, removal and committed plays retain the normal rules.
        private bool HoldInterruption()
        {
            if (Duel.Player != 1 || Duel.Phase != DuelPhase.Main1 || Duel.LastChainPlayer != 1 ||
                Duel.CurrentChainInfo.Count != 1) return false;
            ChainInfo link = Duel.CurrentChainInfo[0];
            ClientCard source = link.RelatedCard;
            if (source == null || link.ActivatePlayer != 1 || source.IsExtraCard() ||
                source.IsMonsterShouldBeDisabledBeforeItUseEffect() || link.Targets.Any(c => c.Controller == 0))
                return false;
            string[] lines = EffectLines(source);
            bool field = link.ActivateLocation == CardLocation.MonsterZone;
            bool opening = source.IsSpell() && link.ActivateLocation == CardLocation.SpellZone &&
                !source.HasType(CardType.Field) && !source.HasType(CardType.Continuous) &&
                lines.Length == 1 && SearchesDeck(lines[0]) && !lines[0].Contains("then");
            if (!opening && !(field && Duel.LastSummonedCards.Contains(source) &&
                lines.Any(s => s.Contains("this card is") && s.Contains("summoned:") &&
                    SearchesDeck(s) && !s.Contains("special summon ") && !s.Contains("then")))) return false;

            bool lastCost = Card.Location == CardLocation.Hand && Card.IsMonster() &&
                HasHand(CardId.OneForOne) && Bot.Hand.Count(c => c.IsMonster()) == 1 &&
                DeckCount(CardId.Cat) > 0 && !StarterReachable();
            // Destruction alone will not stop an independent on-summon search.
            bool saveOgre = field && Card.IsCode(CardId.Ogre) && (_negateOffered || lastCost);
            bool early = Duel.Turn == 1 && Enemy.Hand.Count >= 2 && Enemy.GetMonsterCount() <= 2;
            bool hold = saveOgre || early && (lastCost || opening && Enemy.GetMonsterCount() == 0 &&
                Enemy.Hand.Count >= 3 && HasHand(CardId.Imperm) ||
                field && _usedInterruption && Card.IsCode(CardId.Imperm) &&
                DefaultGetDisableMonsterTarget() == source && !lines.Any(s => s.Contains("fusion summon ")));
            if (hold) Logger.DebugWriteLine("Toon holds " + Card.Name + " on search by " + source.Name);
            return hold;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            ObserveRabbitGrant();
            _negateOffered = cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Ash, CardId.Imperm) &&
                !MindBlocksActivation(c.Id) && !DefaultCheckWhetherCardIsNegated(c));
            _mindCatOffered = Duel.Player == 1 && cards.Any(c => c.Controller == 0 &&
                c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Cat) &&
                !DefaultCheckWhetherCardIsNegated(c));
        }

        // Higher ranks protect the current play first. A large attacker alone
        // is not a reason to spend this turn's declaration.
        private enum MindPriority
        {
            Hold, Draw, Extender, Search, Starter, Removal, HandNegate, StopSearch,
            QuickDisruption, Fusion, MassRemoval, Negate
        }

        private MindPriority MindHandPriority(ClientCard c)
        {
            bool main = Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2;
            var lines = EffectLines(c);
            if (main && lines.Any(s => s.Contains("in your hand (quick effect)") &&
                s.Contains("monster you control") && s.Contains("return ") &&
                Enemy.GetMonsters().Any(m => m.IsFaceup() && m.Data != null &&
                    s.Contains(((CardAttribute)m.Attribute).ToString().ToLowerInvariant() + " "))))
                return MindPriority.QuickDisruption;
            if (Duel.Player == 1)
            {
                bool preempt = main || Duel.Phase == DuelPhase.Standby;
                if (preempt && c.IsSpell())
                {
                    if (Bot.GetMonsterCount() > 0 && ThreatensMonsters(c) ||
                        Bot.GetSpellCount() > 0 && lines.Any(BackRowSweep))
                        return MindPriority.MassRemoval;
                    if (main && lines.Any(s => s.StartsWith("fusion summon "))) return MindPriority.Starter;
                    if (lines.Any(s => s.Contains("special summon") && s.Contains("your gy")) &&
                        Enemy.Graveyard.Any(m => m.Id != 0 && m.IsMonster())) return MindPriority.Starter;
                    if (lines.Any(SearchesDeck) || c.IsCode(CardId.Table, CardId.Bookmark, CardId.Terraforming))
                        return MindPriority.Search;
                }
                if (main && c.IsMonster() && (c.IsCode(CardId.Cat) || lines.Any(s =>
                    s.Contains("this card is normal or special summoned:") &&
                    (SearchesDeck(s) || s.Contains("set 1") && s.Contains("from your deck")))))
                    return MindPriority.Extender;
                return MindPriority.Hold;
            }
            if (!main) return MindPriority.Hold;
            if (c.IsCode(CardId.Droll, CardId.Ash) && DefaultCheckWhetherBotCanSearch())
                return MindPriority.StopSearch;
            if (c.IsCode(CardId.Nibiru) && _summonedThisTurn.Count >= 3) return MindPriority.MassRemoval;
            if (c.IsCode(CardId.Veiler) || c.IsCode(CardId.Imperm) && EnemyFieldCount() == 0)
                return MindPriority.HandNegate;
            if (c.IsCode(CardId.Ogre)) return MindPriority.Removal;
            if (c.IsCode(CardId.Maxx) || c.IsCode(CardId.Fuwalos) && EnemyFieldCount() == 0)
                return MindPriority.Draw;
            return MindPriority.Hold;
        }

        private static bool MentionsMonster(string line, ClientCard monster)
        {
            if (monster.Name == null) return false;
            string[] terms = line.Split('"');
            for (int i = 1; i < terms.Length; i += 2)
                if (monster.Name.IndexOf(terms[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Only evaluate visible, reusable effects. An activation-only search
        // has already resolved by the time its continuous spell stays face up.
        private MindPriority MindBackRowPriority(ClientCard c)
        {
            if (!c.IsFaceup() || DefaultCheckWhetherCardIsNegated(c) ||
                !(c.HasType(CardType.Continuous) || c.HasType(CardType.Equip) ||
                  c.HasType(CardType.Field))) return MindPriority.Hold;
            bool theirMain = Duel.Player == 1 && (Duel.Phase == DuelPhase.Draw ||
                Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1 ||
                Duel.Phase == DuelPhase.Main2);
            MindPriority rank = MindPriority.Hold;
            foreach (string line in EffectLines(c))
            {
                if (!line.Contains("you can ") || line.Contains("when this card is activated") ||
                    line.Contains("if this card is activated") || line.Contains("this card is sent") ||
                    line.Contains("this card from your gy") || line.Contains("this card is in your gy"))
                    continue;
                if (line.Contains("if you control a \"") && line.Contains("\" monster:") &&
                    !Enemy.GetMonsters().Any(m => m.IsFaceup() && MentionsMonster(line, m))) continue;
                if (line.Contains("equipped to a non-effect monster") &&
                    (c.EquipTarget == null || !c.EquipTarget.IsFaceup() ||
                     c.EquipTarget.HasType(CardType.Effect))) continue;
                if (line.Contains("during your main phase") && !theirMain) continue;
                if (!theirMain && !c.IsTrap() && !line.Contains("(quick effect)")) continue;
                if (line.Contains("target 1 card your opponent controls") &&
                    Bot.GetSpellCount() + Bot.GetMonsterCount() > 0 &&
                    (line.Contains("return it to the hand") || line.Contains("destroy it") ||
                     line.Contains("banish it") || line.Contains("negate its effects")))
                    return MindPriority.QuickDisruption;
                if (line.Contains("target 1 face-up monster your opponent controls") &&
                    Bot.GetMonsters().Any(m => m.IsFaceup()) &&
                    (line.Contains("negate its effects") || line.Contains("destroy it") ||
                     line.Contains("banish it"))) return MindPriority.QuickDisruption;
                if ((line.Contains("during your main phase") || line.StartsWith("once per turn:")) &&
                    (SearchesDeck(line) || line.Contains("special summon") && line.Contains("from your deck")))
                    rank = MindPriority.Search;
            }
            return rank;
        }

        private MindPriority MindFieldPriority(ClientCard c)
        {
            if (!c.IsFaceup() || c.IsDisabled() || !c.HasType(CardType.Effect)) return MindPriority.Hold;
            var lines = EffectLines(c);
            foreach (string line in lines.Where(s => QuickOnField(c, s)))
            {
                if (Duel.Player == 0 && line.Contains("per your turn")) continue;
                if (line.Contains("monster effect in the hand or gy") && Duel.Player == 0 &&
                    !HasHand(CardId.Eyes)) continue;
                if (line.Contains("negate the activation") || line.Contains("negate that effect") ||
                    line.Contains("negate that monster's effect")) return MindPriority.Negate;
                if (BackRowSweep(line) || MonsterSweep(line)) return MindPriority.MassRemoval;
            }
            ClientCard fighter = Enemy.BattlingMonster;
            if (Bot.BattlingMonster != null && fighter != null && fighter.IsFaceup() &&
                lines.Any(s => s.Contains("damage calculation") && s.Contains("no battle damage") &&
                    (fighter == c || MentionsMonster(s, fighter)))) return MindPriority.QuickDisruption;
            if (c.IsCode(CardId.LittleKnight) && Enemy.GetMonsterCount() + Bot.GetMonsterCount() > 1)
                return MindPriority.QuickDisruption;
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return MindPriority.Hold;
            if (lines.Any(s => QuickDisable(c, s)) && Bot.GetMonsters().Any(m =>
                m.IsFaceup() && m.HasType(CardType.Effect) && !m.IsDisabled()))
                return MindPriority.QuickDisruption;
            if (lines.Any(s => QuickOnField(c, s) && s.Contains("target ") &&
                (s.Contains("banish it") || s.Contains("return it to the hand") || s.Contains("destroy it"))) &&
                Bot.GetMonsterCount() > 0) return MindPriority.QuickDisruption;
            if (c.IsCode(CardId.Cat) || c.IsCode(CardId.Masquerena) &&
                Duel.Player == 0 && Enemy.GetMonsterCount() >= 2) return MindPriority.QuickDisruption;
            // On our turn, leave ordinary bodies to Cat. On their turn, let
            // an actual Cat offer handle the lone starter before spending Mind.
            if (Duel.Player == 0) return MindPriority.Hold;
            bool catReady = WorldUp() && _mindCatOffered && !_catUsed &&
                (Available(CardId.Box) || Available(CardId.Blue) || Available(CardId.Rabbit));
            if (Enemy.GetMonsterCount() == 1 && (catReady || WorldUp() &&
                Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Cat))))
                return MindPriority.Hold;
            if (lines.Any(s => s.Contains("fusion summon ") && !s.Contains("fusion summoned") &&
                !s.Contains("this card is in your gy") &&
                (!s.Contains("non-fusion monster in your gy") || Enemy.Graveyard.Any(m =>
                    m.Id != 0 && m.IsMonster() && !m.HasType(CardType.Fusion)))))
                return catReady ? MindPriority.Fusion : MindPriority.Starter;
            if (c.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
                c.IsCode(CardId.Rabbit, CardId.Magician, CardId.Ultimate, CardId.Cannon))
                return MindPriority.Starter;
            return MindPriority.Hold;
        }

        private bool MindEffect()
        {
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup() || !Usable() ||
                DefaultTrapWillBeNegated(Card) ||
                ActivateDescription != Util.GetStringId(CardId.Mind, 1) &&
                (_myCardScripts || ActivateDescription != Util.GetStringId(CardId.Mind, 0))) return false;

            // Keep only names revealed to this client. Save the ranked choices
            // until the server supplies the legal announcement list.
            var choices = Enemy.GetMonsters().Concat(Enemy.GetSpells().Where(c => c.IsFaceup()))
                .Concat(Enemy.Hand)
                .Where(c => c.Id != 0 && !_mindSpent.Contains(c.Id) &&
                    !Duel.CurrentChainInfo.Any(x => x.IsActivateCode(c.Id)) &&
                    !Duel.CurrentChain.Any(x => x.IsCode(c.Id)))
                .Select(c => new { c.Id, Priority = c.Location == CardLocation.Hand ?
                    MindHandPriority(c) : c.Location == CardLocation.SpellZone ?
                    MindBackRowPriority(c) : MindFieldPriority(c) })
                .Where(x => x.Priority != MindPriority.Hold)
                .OrderByDescending(x => x.Priority).ToList();
            if (choices.Count == 0)
            {
                if (Enemy.GetMonsterCount() != 0 && _loggedOffers.Add("mind-hold"))
                    Logger.DebugWriteLine("Toon Mind Scan holds: no uncovered threat");
                return false;
            }
            ClearMindDeclaration();
            _mindSource = Card;
            _mindNames = choices.Select(x => x.Id).Distinct().ToArray();
            Logger.DebugWriteLine("Toon Mind Scan priority: " + choices[0].Priority + " id=" + _mindNames[0]);
            return Accept(CardId.Mind);
        }

        public override int OnAnnounceCard(IList<int> avail)
        {
            if (_mindNames != null)
            {
                int name = _mindNames.FirstOrDefault(avail.Contains);
                _mindNames = null;
                if (name != 0)
                {
                    _mindDeclared = name;
                    Logger.DebugWriteLine("Toon Mind Scan declares " + name);
                    return name;
                }
            }
            return base.OnAnnounceCard(avail);
        }

        // Resolution uses the active ChainInfo snapshot; activation prompts use the
        // current chain card. The accepted-action fallback is only for pre-chain
        // costs/procedures where the protocol has not created a link yet.
        private int PromptSource()
        {
            // Cost/target prompts may precede MSG_CHAINING, even when another
            // player already has a link on the chain. Never use that older link.
            if (_awaitingChain) return _acceptedSource;
            ChainInfo info = Duel.GetCurrentSolvingChainInfo();
            if (info != null)
            {
                if (info.ActivatePlayer != 0) return 0;
                if (DescriptionOf(info.ActivateDescription, CardId.World)) return CardId.World;
                return info.ActivateId;
            }
            ClientCard current = Duel.GetCurrentChainCard();
            if (current != null) return current.Controller == 0 ? current.Id : 0;
            return 0;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            ObserveRabbitGrant();
            if (player == 0 && card.IsCode(CardId.Cat)) _catUsed = true;
            if (player == 0 && card.IsCode(CardId.Ash, CardId.Imperm, CardId.Ogre))
                _usedInterruption = true;
            // Only track single-effect, once-per-name uses. An activation
            // of a different effect on a multi-effect monster is not enough.
            if (player == 1)
            {
                var lines = EffectLines(card);
                if (card.IsCode(CardId.Ash, CardId.Ogre, CardId.Nibiru, CardId.Maxx, CardId.Cat,
                    CardId.Masquerena) || lines.Any(s => s.Contains("you can only use this effect of") &&
                    s.Contains("once per turn")) && lines.Count(s => s.Contains(":") || s.Contains(";")) == 1)
                    _mindSpent.Add(card.Id);
            }
            // The current main core calls this before appending ChainInfo.
            _awaitingChain = false;
            _acceptedSource = 0;
            _summonSource = 0;
            _materialPicks.Clear();
            base.OnChaining(player, card);
        }

        private int SearchScore(ClientCard c, int source)
        {
            int id = c.Id;
            bool ftk = Ftk(), warlock = Live(CardId.Warlock);
            if (source == CardId.Destruction) return id == CardId.Warlock ? 1000 : 0;
            if (!ftk && BattleAvailable() && c.Location == CardLocation.Deck &&
                c.IsCode(CardId.Blue, CardId.Magician, CardId.Cannon) && c.Controller == 0 &&
                ExtraCopies(CardId.Ultimate, 3) > 0 && DirectDamage() < Enemy.LifePoints &&
                FindBattleFusion(c) != null)
                return id == CardId.Cannon ? 110000 : 120000;
            if (_tableForFusion && source == CardId.Table && id == CardId.Blue) return 100000;
            if (source == CardId.Ultimate && !ftk)
            {
                if (id == CardId.World && !WorldUp() && !HasHand(id)) return 22000;
                if (id == CardId.Eyes && Available(CardId.Mind) && !HasSpell(CardId.Mind) &&
                    HasMonster(CardId.Cat)) return 21000;
                if (id == CardId.Terror && WorldUp() && !HasHand(id) &&
                    !Bot.GetSpells().Any(x => x.IsCode(id))) return 20000;
                if (id == CardId.Table && !HasHand(id) && DefaultCheckWhetherBotCanSearch() &&
                    (DeckCount(CardId.Terror) > 0 || !_bookmarkUsed && DeckCount(CardId.Bookmark) > 0))
                    return 19000;
            }
            if (DestructionSearchBlocked() && WorldUp() && HasMonster(CardId.Rabbit) &&
                (source == CardId.Table || source == CardId.Bookmark))
            {
                bool needBox = !HasHand(CardId.Box) && !HasMonster(CardId.Box) &&
                    DeckCount(CardId.Box) > 0;
                if (source == CardId.Bookmark && needBox && id == CardId.Box)
                    return 100000;
                if (source == CardId.Table && needBox && !_bookmarkUsed &&
                    !HasHand(CardId.Bookmark) && id == CardId.Bookmark)
                    return 100000;
                if (id == CardId.Terror && !HasHand(id) &&
                    !Bot.GetSpells().Any(x => x.IsCode(id)))
                    return 90000;
            }
            if (!warlock && !WorldUp() && !HasHand(CardId.World) && id == CardId.World &&
                (source == CardId.Table || source == CardId.Bookmark && (HasMonster(CardId.Rabbit) || _normalUsed)))
                return 50000;
            if (!ftk && (source == CardId.World || source == CardId.Bookmark) &&
                id == CardId.Cat && WorldUp() && Enemy.GetMonsterCount() > 0 &&
                !_normalUsed && !_catUsed && !HasHand(id) && !HasMonster(id) &&
                !MindBlocksActivation(id) && !RabbitExtendsControl() &&
                (Available(CardId.Blue) || Available(CardId.Box) || Available(CardId.Rabbit)))
                return 60000;
            if (!warlock && source == CardId.World && !HasHand(CardId.Rabbit) &&
                !HasMonster(CardId.Rabbit) && !_normalUsed && id == CardId.Rabbit) return 50000;
            if (!warlock && (source == CardId.World || source == CardId.Bookmark) &&
                CanRecoverRabbit() && !HasHand(CardId.Eyes) && id == CardId.Eyes &&
                (_normalUsed || HasHand(CardId.Cat) || HasMonster(CardId.Cat)))
                return 55000;
            if (!warlock && source == CardId.World && GraveCount(CardId.Magician) > 0 &&
                !HasHand(CardId.Eyes) && !_eyesRevived && id == CardId.Eyes) return 45000;
            if (_pureLine && !warlock && source == CardId.World &&
                HasMonster(CardId.Magician) && BlueMaterials() == 0 && id == CardId.Blue)
                return 49000;
            if (source == CardId.Magician && _magicianWorldBridge && _magicianUses == 1 &&
                id == CardId.World) return 60000;
            if (_magicianWorldBridge && !warlock && source == CardId.World &&
                BlueMaterials() == 0 && id == CardId.Blue) return 60000;
            if (_pureLine && source == CardId.Magician && id == CardId.Table) return 40000;
            if (PureBurnRouteAvailable() && warlock && _burnStep == null && BlueMaterials() > 0)
            {
                if (source == CardId.Table)
                {
                    if (id == CardId.Table) return 40000;
                    if (id == CardId.Bookmark && !_bookmarkUsed && !HasHand(id)) return 39000;
                    if (id == CardId.Blue) return 38000;
                    if (id == CardId.World) return 37000;
                }
                if (source == CardId.Bookmark && id == CardId.Box &&
                    !HasMonster(id) && !HasHand(id)) return 40000;
                if (source == CardId.Ultimate && id == CardId.Table) return 40000;
            }
            if (source == CardId.Terraforming || source == CardId.Bifrost || source == CardId.Rabbit)
                return id == CardId.World ? 1000 : 0;
            // Replay opening: using Table for World rather than Bookmark
            // preserves the Bookmark for Box, and Eyes for the final Cat.
            if (!warlock && !HasHand(CardId.Rabbit) && !HasMonster(CardId.Rabbit) && !_normalUsed &&
                source == CardId.Table && HasHand(CardId.Bookmark) && !_bookmarkUsed &&
                HasHand(CardId.Blue) && HasHand(CardId.Eyes) && !WorldUp() && !HasHand(CardId.World) &&
                DeckCount(CardId.Rabbit) > 0 && id == CardId.World) return 20000;
            if (!warlock && !HasHand(CardId.Rabbit) && !HasMonster(CardId.Rabbit) && !_normalUsed &&
                source == CardId.Bookmark && id == CardId.Rabbit) return 20000;
            if (_burnStep != null && warlock && id == BurnId(_burnStep.Target) &&
                (source == CardId.World || source == CardId.Table || source == CardId.Bookmark ||
                 source == CardId.Ultimate || source == CardId.Terraforming || source == CardId.Bifrost))
                return 100000;
            if (source == CardId.Ultimate && warlock && id == CardId.Table) return 10000;
            if (warlock)
            {
                // Remaining LP is observed before the current Normal Spell's
                // damage. At <=3000, the last Table can fetch the third World;
                // Eyes then restores Cat as the final tribute body.
                if (source == CardId.World && id == CardId.Eyes && !HasMonster(CardId.Cat) &&
                    GraveCount(CardId.Cat) > 0 && !HasHand(id)) return 10000;
                if (source == CardId.Bookmark)
                {
                    if (id == CardId.Blue && BlueMaterials() < 2 &&
                        (HasHand(CardId.Box) || HasMonster(CardId.Box))) return 11000;
                    if (id == CardId.Box && !HasHand(id) && !HasMonster(id)) return 10000;
                    if (id == CardId.Blue && BlueMaterials() < 2) return 9800;
                }
                if (source == CardId.Table)
                {
                    if (Enemy.LifePoints <= 3000 && _worldSearches < 3 &&
                        !HasMonster(CardId.Cat) && GraveCount(CardId.Cat) > 0 &&
                        !HasHand(CardId.Eyes) && !HasHand(CardId.World) && id == CardId.World)
                        return 10000;
                    if (id == CardId.Blue && BlueMaterials() < 2 &&
                        (HasHand(CardId.Bookmark) || _bookmarkUsed) && _ultimateSummons == 0) return 11000;
                    if (id == CardId.Bookmark && !_bookmarkUsed && !HasHand(id) &&
                        (!HasHand(CardId.Box) || BlueMaterials() < 2 || Enemy.LifePoints > 4000))
                        return 9900;
                    if (id == CardId.Blue && BlueMaterials() < 2) return 9800;
                    // This deck has three Tables. Extra copies are valid
                    // additional fuel, but don't replace the first Box/Blue search.
                    if (id == CardId.Table) return 9700;
                    if (id == CardId.Box && !HasHand(id) && !HasMonster(id)) return 9600;
                }
                if (id == CardId.Blue && BlueMaterials() < 2) return 9000;
                if (id == CardId.Box && !HasHand(id) && !HasMonster(id)) return 8900;
                if (id == CardId.Bookmark && !_bookmarkUsed && !HasHand(id)) return 8800;
                if (id == CardId.Table) return 8700;
                if (id == CardId.Eyes && !HasHand(id) && GraveCount(CardId.Cat) > 0) return 8600;
                if (id == CardId.World && _worldSearches < 3 && !HasHand(id)) return 8500;
            }
            if (ftk)
            {
                if (source == CardId.Magician)
                {
                    // First magician activation searches, never consumes the
                    // final Normal Spell as discard. Both branches are mandatory.
                    if (id == CardId.Bookmark && HasHand(CardId.Table) && !HasHand(id) && !_bookmarkUsed)
                        return 11000;
                    if (id == CardId.Table && !HasHand(id)) return 10000;
                    if (id == CardId.Bookmark && !HasHand(id) && !_bookmarkUsed) return 9900;
                    if (id == CardId.Table) return 9800;
                }
                if (source == CardId.World)
                {
                    if (id == CardId.Cat && !HasHand(id) && !HasMonster(id) &&
                        !HasMonster(CardId.Magician) && !HasMonster(CardId.Destruction) &&
                        !HasMonster(CardId.Cannon)) return 10000;
                    if (id == CardId.Blue && BlueMaterials() < 2) return 9900;
                    if (id == CardId.Table && !HasHand(id)) return 9800;
                }
                if (id == CardId.Table && !HasHand(id)) return 9700;
            }
            // Standard field line #254 and Rabbit line #256. Table cannot add
            // Rabbit/Cat directly; Bookmark bridges the archetype restriction.
            bool rabbit = HasHand(CardId.Rabbit) || HasMonster(CardId.Rabbit);
            bool cat = HasHand(CardId.Cat) || HasMonster(CardId.Cat);
            bool box = HasHand(CardId.Box) || HasMonster(CardId.Box);
            bool mind = HasSpell(CardId.Mind) || HasHand(CardId.Mind) || HasHand(CardId.Eyes);
            if (!rabbit && !_normalUsed)
            {
                if (id == CardId.Rabbit) return 1600;
                if (id == CardId.Bookmark && !_bookmarkUsed && !HasHand(id) && DeckCount(CardId.Rabbit) > 0) return 1550;
            }
            if (id == CardId.World && !WorldUp() && !HasHand(id)) return 1500;
            if (rabbit && !mind && id == CardId.Eyes) return 1480;
            if (rabbit && !mind && id == CardId.Mind) return 1470;
            if (rabbit && mind && !cat && !box && _worldSearches < 3 &&
                DeckCount(CardId.World) > 0 && id == CardId.Cat) return 1450;
            if (!box && WorldUp() && id == CardId.Box) return 1430;
            if (!cat && rabbit && id == CardId.Cat && DeckCount(CardId.World) > 0) return 1420;
            if (id == CardId.Bookmark && !_bookmarkUsed && !HasHand(id) &&
                (!cat || !rabbit || !box)) return 1410;
            if (id == CardId.Eyes && !mind) return 1350;
            if (id == CardId.Mind && !mind) return 1340;
            if (id == CardId.Cat && !cat) return 1300;
            if (id == CardId.Box && !box) return 1250;
            if (id == CardId.Terror && !HasHand(id) && !Bot.GetSpells().Any(x => x.IsCode(id)) &&
                (box || Bot.GetMonsters().Any(x => x.IsFaceup() && IsToon(x)))) return 1200;
            if (id == CardId.Blue) return 400 - HandCount(id) * 50;
            if (id == CardId.Table) return 300;
            if (id == CardId.Warlock || id == CardId.Cannon || id == CardId.Terror) return -100;
            return 10;
        }

        private int DiscardScore(ClientCard c)
        {
            if (c.IsCode(CardId.Terror) && Ftk() && _magicianUses <= 1 &&
                HandCount(CardId.Blue) < 2) return 1100;
            if (Ftk() && _magicianUses <= 1 && c.IsCode(CardId.Table, CardId.Bookmark) &&
                HandCount(c.Id) > 1 && HandCount(CardId.Blue) < 2) return 1050;
            if (c.IsCode(CardId.Blue)) return 1000;
            if (Ftk() && c.IsCode(CardId.Table, CardId.Bookmark) && HandCount(c.Id) == 1) return -2000;
            if (c.IsCode(CardId.Bookmark) && (_bookmarkUsed || HandCount(c.Id) > 1)) return 800;
            if (c.IsCode(CardId.Table) && HandCount(c.Id) > 1) return 600;
            if (c.IsCode(CardId.World) && (WorldUp() || HandCount(c.Id) > 1)) return 500;
            if (c.IsCode(CardId.Terror)) return Ftk() ? 400 : 0;
            if (c.IsCode(CardId.Cannon) && Ftk() && !HasMonster(CardId.Cannon) &&
                HandCount(CardId.Cannon) > 0 && DeckCount(CardId.Cannon) == 0 &&
                !Bot.Hand.Any(x => x.IsCode(CardId.Blue, CardId.Terror, CardId.World)))
                return 450; // recover later with Eyes, do not consume last fuel
            if (c.IsCode(CardId.Cannon, CardId.Warlock, CardId.Magician)) return -1000;
            return 100;
        }

        private int CannonTributeScore(ClientCard c)
        {
            if (c.IsCode(CardId.Cannon)) return -10000;
            if (c.IsCode(CardId.Warlock)) return -1000;
            if (c.IsCode(CardId.Cat)) return 10000;
            if (c.IsCode(CardId.Ultimate)) return 9000;
            return 1000 - c.Attack;
        }

        private bool ControlFusionMaterial(ClientCard c)
        {
            if (c.IsCode(CardId.Cat, CardId.Cannon)) return false;
            if (c.Location == CardLocation.MonsterZone &&
                c.IsCode(CardId.Rabbit, CardId.Box, CardId.Magician, CardId.Ultimate)) return false;
            return FusionCandidate(c);
        }

        private int MaterialScore(ClientCard c)
        {
            if (!Live(CardId.Warlock) && !ControlFusionMaterial(c)) return -10000;
            if (c.IsCode(CardId.Cannon, CardId.Warlock, CardId.Cat)) return -10000;
            if (!Live(CardId.Warlock) && c.Location != CardLocation.MonsterZone)
                return c.IsCode(CardId.Blue) ? 10000 : 9500;
            if (c.IsCode(CardId.Blue))
                return !_materialPicks.Any(x => x.IsCode(CardId.Blue)) ? 10000 : 9000;
            if (c.IsCode(CardId.Ultimate)) return 9500;
            if (c.IsCode(CardId.Rabbit)) return 8500;
            if (c.IsCode(CardId.Box)) return 8000;
            return c.Location == CardLocation.Grave ? 1000 : 100;
        }

        private int PlannedMaterialScore(ClientCard c)
        {
            if (_fusionRecipe != null && _fusionRecipe.Contains(c)) return 50000;
            if (_pureLine && _burnStep == null && Live(CardId.Warlock) && !HasMonster(CardId.Ultimate))
            {
                if (c.IsCode(CardId.Blue) && !_materialPicks.Any(x => x.IsCode(CardId.Blue))) return 40000;
                if (c.IsCode(CardId.Rabbit, CardId.Box) && c.Location == CardLocation.MonsterZone) return 35000;
            }
            if (_burnStep == null || _burnStep.Action != BP.Kind.Fusion ||
                _burnStep.Materials == null) return MaterialScore(c);
            int zone = c.Location == CardLocation.Hand ? BP.H : c.Location == CardLocation.Grave ? BP.G : BP.F;
            int need = Enumerable.Range(0, _burnStep.Materials.Length).Count(i =>
                BurnId(_burnStep.Materials[i]) == c.Id && _burnStep.Zones[i] == zone);
            int selected = _materialPicks.Count(x => x.Id == c.Id && x.Location == c.Location);
            return need > selected ? 20000 + MaterialScore(c) : -10000 + MaterialScore(c);
        }

        private IList<ClientCard> ContactMaterials(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            if (min == 0 && cancelable && _materialPicks.Count >= 3) return new List<ClientCard>();
            var ordered = cards.Where(c => c.Controller == 0 && !_materialPicks.Contains(c) &&
                (_fusionRecipe != null ? _fusionRecipe.Contains(c) :
                    Live(CardId.Warlock) ? !c.IsCode(CardId.Cannon, CardId.Warlock) : ControlFusionMaterial(c)))
                .OrderByDescending(c => PlannedMaterialScore(c)).ToList();
            if (ordered.Count < min) return null;
            int remaining = Math.Max(0, 3 - _materialPicks.Count);
            int count = Math.Min(max, Math.Min(ordered.Count, Math.Max(min, remaining)));
            if (count == 0) return min == 0 && cancelable ? new List<ClientCard>() : null;
            var picked = new List<ClientCard>();
            for (int i = 0; i < count; i++)
            {
                ClientCard chosen = ordered.Where(c => !_materialPicks.Contains(c))
                    .OrderByDescending(PlannedMaterialScore).FirstOrDefault();
                if (chosen == null) break;
                _materialPicks.Add(chosen);
                picked.Add(chosen);
            }
            Logger.DebugWriteLine("Toon contact material: " + string.Join(", ", picked.Select(c => c.Name)));
            return picked;
        }

        private IList<ClientCard> Pick(IList<ClientCard> cards, int min, int max, Func<ClientCard, int> score)
        {
            if (cards.Count < min) return null;
            int count = Math.Min(max, Math.Max(min, 1));
            var picked = cards.OrderByDescending(score).Take(count).ToList();
            if (picked.Count > 0)
                Logger.DebugWriteLine("Toon selection: " + string.Join(", ", picked.Select(c => c.Name + " (" + c.Id + ")")));
            return picked;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return base.OnSelectCard(cards, min, max, hint, cancelable);
            if (_resetTarget != 0 && hint == HintMsg.Remove)
            {
                ClientCard target = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(_resetTarget));
                int id = _resetTarget;
                _resetTarget = 0;
                if (target != null && min <= 1 && max >= 1)
                {
                    _resetNames.Add(id);
                    Logger.DebugWriteLine("Toon World reset: " + id);
                    return new List<ClientCard> { target };
                }
                if (min == 0 && cancelable) return new List<ClientCard>();
            }

            int source = PromptSource();
            if (source == CardId.Dharc && min <= 1 && max >= 1)
            {
                if (hint == HintMsg.SpSummon && cards.Any(DarkRevival))
                    return new List<ClientCard> { cards.Where(DarkRevival).OrderByDescending(c => c.Attack).First() };
                if (hint == HintMsg.AddToHand && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                    return Pick(cards, min, max, c => c.IsCode(CardId.Cat) ? 2 : c.IsCode(CardId.Rabbit) ? 1 : 0);
            }
            if (source == CardId.Masquerena && hint == HintMsg.SpSummon && min <= 1 && max >= 1)
            {
                var sp = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Extra &&
                    c.IsCode(CardId.LittleKnight));
                if (sp != null) return new List<ClientCard> { sp };
            }
            if (_linkPair != null && (source == CardId.Masquerena || Duel.CurrentChain.Count == 0 &&
                (_summonSource == CardId.Masquerena || _summonSource == CardId.Dharc ||
                 _summonSource == CardId.LittleKnight)) &&
                (hint == HintMsg.LinkMaterial || hint == HintMsg.Select) &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone))
            {
                var chosen = cards.Where(c => !_materialPicks.Contains(c) && _linkPair.Contains(c))
                    .Distinct().Take(Math.Min(max, 2 - _materialPicks.Count)).ToList();
                if (chosen.Count >= min && (chosen.Count > 0 || cancelable))
                {
                    foreach (var c in chosen) _materialPicks.Add(c);
                    return chosen;
                }
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            }
            // The original rescue lines choose from expendable bodies only.
            if (Duel.CurrentChain.Count == 0 &&
                (hint == HintMsg.XyzMaterial || hint == HintMsg.LinkMaterial || hint == HintMsg.Select) &&
                (_summonSource == 46772449 || _summonSource == 6983839 ||
                 _summonSource == CardId.LittleKnight || _summonSource == 90448279) &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone))
            {
                int need = _summonSource == 90448279 ? 1 : 2;
                var legal = cards.Where(c => !_materialPicks.Contains(c) &&
                    (_summonSource == 90448279 ? c.IsCode(6983839, 46772449) :
                     RescueMaterial(c) && (_summonSource == CardId.LittleKnight ||
                        c.Level == 4 && !c.IsExtraCard()))).ToList();
                int count = Math.Min(max, need - _materialPicks.Count);
                if (count >= min && legal.Count >= count)
                {
                    var selected = legal.Take(count).ToList();
                    foreach (ClientCard c in selected) _materialPicks.Add(c);
                    return selected;
                }
                if (cancelable && min == 0) return new List<ClientCard>();
            }
            if (source == 6983839 && hint == HintMsg.Destroy && min <= 1 && max >= 1)
            {
                var target = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.SpellZone)
                    .OrderByDescending(c => c.IsFaceup() &&
                        (c.HasType(CardType.Continuous) || c.HasType(CardType.Field) ||
                         c.HasType(CardType.Equip))).FirstOrDefault();
                if (target != null) return new List<ClientCard> { target };
            }
            if (source == CardId.LittleKnight && hint == HintMsg.Remove && min <= 1 && max >= 1)
            {
                // MyCard issues two separate target prompts: our monster first.
                var target = !_singleBanish && !_spOwnPicked
                    ? cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.LittleKnight))
                    : cards.Where(BanishThreat)
                        .OrderByDescending(c => c.Attack).FirstOrDefault();
                if (target != null)
                {
                    _spOwnPicked = true;
                    return new List<ClientCard> { target };
                }
            }
            if (_burnStep != null && Live(CardId.Warlock) && min <= 1 && max >= 1)
            {
                int target = BurnId(_burnStep.Target);
                bool plannedTarget = hint == HintMsg.AddToHand &&
                    (source == CardId.World || source == CardId.Table || source == CardId.Bookmark ||
                     source == CardId.Ultimate || source == CardId.Eyes || source == CardId.Terraforming ||
                     source == CardId.Bifrost) ||
                    hint == HintMsg.ToDeck && source == CardId.Box && _burnStep.Action == BP.Kind.BoxRecycle ||
                    hint == HintMsg.SpSummon && (source == CardId.Cat || source == CardId.OneForOne);
                if (plannedTarget && target != 0)
                {
                    // Break a partial damage tie in favor of a live interruption.
                    // Preserve lethal lines and the second Blue for fusion.
                    if (source == CardId.Table && hint == HintMsg.AddToHand &&
                        _burnPlan != null && !_burnPlan.Lethal && _burnPlan.Steps == 1 &&
                        _burnStep.Action == BP.Kind.Table && target == CardId.Blue && BlueMaterials() == 0 &&
                        !BattleAvailable() && WorldUp() && Bot.GetMonsters().Any(c => c.IsFaceup() && IsToon(c)) &&
                        !HasHand(CardId.Terror) && !Bot.GetSpells().Any(c => c.IsCode(CardId.Terror)) &&
                        Bot.SpellZone.Take(5).Any(c => c == null) &&
                        cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Terror)))
                    {
                        target = CardId.Terror;
                        Logger.DebugWriteLine("Toon last Table: take Terror after partial burn");
                    }
                    ClientCard selected = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(target));
                    if (selected != null) return new List<ClientCard> { selected };
                    Logger.DebugWriteLine("Toon prediction diverged: target " + target +
                        " not offered for source " + source + "; using legal fallback");
                    _burnKey = null;
                }
                if (source == CardId.Cat && hint == HintMsg.Release && _burnStep.Action == BP.Kind.CatSummon)
                    return Pick(cards, min, max, c => _burnStep.Tribute < 0 && c.Controller == 1 ? 30000 + c.Attack :
                        c.Controller == 0 && c.IsCode(BurnId(_burnStep.Tribute)) ? 20000 : -c.Attack);
            }
            if (Duel.GetCurrentSolvingChainInfo() == null && Duel.CurrentChain.Count == 0)
            {
                if (_summonSource == CardId.Ultimate && cards.All(c => c.Controller == 0) &&
                    (hint == HintMsg.FusionMaterial || hint == HintMsg.ToDeck || hint == HintMsg.Select ||
                     cards.All(c => c.IsMonster() && (c.Location == CardLocation.Hand ||
                         c.Location == CardLocation.Grave || c.Location == CardLocation.MonsterZone))))
                    return ContactMaterials(cards, min, max, cancelable);
                if (_summonSource == CardId.Destruction && hint == HintMsg.Remove)
                    return Pick(cards, min, max, c => c.IsCode(CardId.Magician) ? 1000 : 0);
                if (_summonSource == CardId.Warlock && (hint == HintMsg.Release || hint == HintMsg.Tribute))
                    return Pick(cards, min, max, c => c.IsCode(CardId.Destruction) ? 1000 : 0);
            }

            if (source == CardId.Cannon && (hint == HintMsg.Release || hint == HintMsg.Tribute))
                return Pick(cards, min, max, CannonTributeScore);
            if (source == CardId.Magician && hint == HintMsg.Discard)
                return Pick(cards, min, max, DiscardScore);
            if (source == CardId.Cat && hint == HintMsg.Release && _catLethal)
                return Pick(cards, min, max, c => c.Controller == 1 ? 30000 + c.Attack :
                    c.IsCode(CardId.Cat) ? 1000 : 2000 - c.Attack);
            // Cat can resolve above a pending Mind Scan. Prefer the other
            // disruption while the declaration still has a live source.
            if (source == CardId.Cat && hint == HintMsg.Release && Duel.Player == 1 &&
                _mindDeclared != 0 && MindSourceLive() && cards.Any(c => c.Controller == 1))
                return Pick(cards, min, max, c => c.Controller == 0 ? -1 :
                    (c.IsOriginalCode(_mindDeclared) ? 0 : 20000) + c.Attack);
            if (source == CardId.Cat && hint == HintMsg.Release)
                return Pick(cards, min, max, c => _catTarget == CardId.Blue && !WorldUp() &&
                    c.Controller == 0 && c.IsCode(CardId.Cat) ? 50000 :
                    _catTarget != 0 && c.Controller == 1 ? 40000 + c.Attack :
                    _catTarget == CardId.Rabbit && !WorldUp() && c.IsCode(CardId.Rabbit) ? 31000 :
                    _catTarget == CardId.Magician && c.Controller == 0 && c.IsCode(CardId.Cat) ? 30000 :
                    Ftk() && c.Controller == 0 && c.IsCode(CardId.Cat) ? 30000 :
                    c.Controller == 1 ? 20000 + c.Attack :
                    !Ftk() && WorldUp() && c.IsCode(CardId.Rabbit) ? 1500 :
                    c.IsCode(CardId.Cat) ? 1000 : -c.Attack);
            if (source == CardId.Cat && hint == HintMsg.SpSummon && _catLethal)
                return Pick(cards, min, max, c => c.IsCode(CardId.Cannon) ? 10000 : 0);
            if (source == CardId.Cat && hint == HintMsg.SpSummon)
            {
                bool burn = Ftk();
                bool extend = !OwnMain() || burn || RabbitExtendsControl();
                return Pick(cards, min, max, c => _catTarget != 0 && c.IsCode(_catTarget) ? 30000 :
                    burn && !HasMonster(CardId.Magician) && c.IsCode(CardId.Magician) ? 1000 :
                    extend && !HasMonster(CardId.Rabbit) && c.IsCode(CardId.Rabbit) ? 900 :
                    c.IsCode(CardId.Box) && !HasMonster(CardId.Box) ? 800 :
                    c.IsCode(CardId.Blue) ? 700 : c.IsCode(CardId.Rabbit) ? 600 : 0);
            }
            if (source == CardId.Magician && hint == HintMsg.SpSummon)
                return Pick(cards, min, max, c => Ftk() && !HasMonster(CardId.Cannon) &&
                    c.IsCode(CardId.Cannon) ? 1000 : c.IsCode(CardId.Blue) ? 800 : 0);
            if (source == CardId.OneForOne && hint == HintMsg.ToGrave)
                return Pick(cards, min, max, OneForOneCostScore);
            if (source == CardId.OneForOne && hint == HintMsg.SpSummon)
                return Pick(cards, min, max, c => c.IsCode(CardId.Cat) ? 1000 : 0);
            if (source == CardId.Bifrost && hint == HintMsg.Remove)
            {
                if (min == 0 && cancelable && _materialPicks.Count >= 3) return new List<ClientCard>();
                var choices = cards.Where(c => !_materialPicks.Contains(c))
                    .OrderByDescending(c => c.IsCode(CardId.Odin) ? 1000 :
                        c.IsCode(CardId.ChaosAngel) ? 900 : c.IsCode(CardId.Ultimate) ? 800 : 0)
                    .Take(Math.Min(max, Math.Max(min, 3 - _materialPicks.Count))).ToList();
                if (choices.Count < min) return base.OnSelectCard(cards, min, max, hint, cancelable);
                foreach (ClientCard c in choices) _materialPicks.Add(c);
                return choices;
            }
            if (source == CardId.Box && hint == HintMsg.ToDeck && _boxInterruptTarget != null)
            {
                ClientCard target = cards.FirstOrDefault(c => c == _boxInterruptTarget);
                if (target != null && min <= 1 && max >= 1)
                {
                    _boxInterruptTarget = null;
                    return new List<ClientCard> { target };
                }
                _boxInterruptTarget = null;
            }
            if (source == CardId.Box && hint == HintMsg.ToDeck)
                return Pick(cards, min, max, c => OwnMain() && Live(CardId.Warlock) &&
                    c.Controller == 0 && c.IsCode(CardId.Table) ? 20000 :
                    OwnMain() && !Ftk() && c.Controller == 0 && c.IsCode(CardId.World) ? 10000 :
                    c.Controller == 1 ? 1000 + c.Attack : -1000);
            if (source == CardId.Box && (DescriptionOf(hint, CardId.Box) || hint == HintMsg.AddToHand || hint == HintMsg.Set))
                return Pick(cards, min, max, c => c.IsCode(CardId.Terror) ? 1000 : 0);
            if (source == CardId.Eyes && hint == HintMsg.ToField)
                return Pick(cards, min, max, c => c.IsCode(CardId.Mind) ? 1000 : 0);
            if (source == CardId.Eyes && hint == HintMsg.AddToHand)
                return Pick(cards, min, max, c => _recoverRabbitWithEyes && c.IsCode(CardId.Rabbit) ? 50000 :
                    !Live(CardId.Warlock) && !HasMonster(CardId.Magician) &&
                    Available(CardId.Warlock) && c.IsCode(CardId.Magician) ? 4000 :
                    Live(CardId.Warlock) &&
                    !HasMonster(CardId.Cannon) && c.IsCode(CardId.Cannon) ? 2000 :
                    c.IsCode(CardId.Cat) ? 1000 :
                    c.IsCode(CardId.Rabbit) ? 900 : c.IsCode(CardId.Box) ? 800 : c.Attack / 10);
            if (source == CardId.Rabbit && (DescriptionOf(hint, CardId.Rabbit) || hint == HintMsg.AddToHand ||
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck && c.IsSpell())))
                return Pick(cards, min, max, c => SearchScore(c, source));
            if (hint == HintMsg.AddToHand && (source == CardId.World || source == CardId.Table ||
                source == CardId.Bookmark || source == CardId.Magician || source == CardId.Ultimate ||
                source == CardId.Destruction || source == CardId.Terraforming || source == CardId.Bifrost))
                return Pick(cards, min, max, c => SearchScore(c, source));
            // Some server builds report the changed World code or omit its
            // source description. The actual offered own-deck search targets
            // remain authoritative; never choose an arbitrary first candidate.
            if (OwnMain() && hint == HintMsg.AddToHand &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck) &&
                cards.Any(c => c.IsCode(CardId.Rabbit, CardId.World, CardId.Bookmark, CardId.Box,
                    CardId.Eyes, CardId.Cat, CardId.Table)))
            {
                Logger.DebugWriteLine("Toon search prompt fallback: source=" + source);
                return Pick(cards, min, max, c => SearchScore(c, source));
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_summonSource == CardId.Warlock || PromptSource() == CardId.Cannon)
            {
                bool warlock = _summonSource == CardId.Warlock;
                var ordered = cards.OrderByDescending(c => warlock
                    ? (c.IsCode(CardId.Destruction) ? 10000 : 0)
                    : CannonTributeScore(c)).ToList();
                // Tribute prompts use tribute-value sums, not ordinary card counts.
                return AI.FindTributeSelection(ordered, min, max);
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectFusionMaterial(IList<ClientCard> cards, int min, int max)
        {
            if (_summonSource == CardId.Ultimate) return ContactMaterials(cards, min, max, false);
            return base.OnSelectFusionMaterial(cards, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int source = PromptSource();
            int choice = -1;
            if (options.Count == 1) choice = 0;
            else if (source == CardId.Rabbit || options.Any(x => DescriptionOf(x, CardId.Rabbit)))
                // aux.ToHandOrElse offers [add, place]; the literal add label
                // in reference Lua is 573, not 1190.
                choice = 1;
            else if (source == CardId.Box || options.Any(x => DescriptionOf(x, CardId.Box)))
                choice = Ftk() ? 0 : 1;
            else if (_magicianMode != 0 &&
                (source == CardId.Magician || options.Any(x => DescriptionOf(x, CardId.Magician))))
            {
                choice = options.IndexOf(Util.GetStringId(CardId.Magician, _magicianMode));
                if (choice < 0) choice = _magicianMode == 2 ? 1 : 0;
            }
            else if (_eyesMode != 0 &&
                (source == CardId.Eyes || options.Any(x => DescriptionOf(x, CardId.Eyes))))
            {
                choice = options.IndexOf(Util.GetStringId(CardId.Eyes, _eyesMode));
                if (choice < 0) choice = _eyesMode == 2 ? 1 : 0;
            }
            Logger.DebugWriteLine("Toon option: source=" + source + " options=" +
                string.Join(",", options) + " index=" + choice +
                " magicianMode=" + _magicianMode + " eyesMode=" + _eyesMode);
            return choice >= 0 && choice < options.Count ? choice : base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            int source = PromptSource();
            if (DescriptionOf(desc, CardId.World))
            {
                _resetTarget = ResetForCurrentChain();
                return _resetTarget != 0;
            }
            if (source == CardId.Box && DescriptionOf(desc, CardId.Box) ||
                source == CardId.Eyes && DescriptionOf(desc, CardId.Eyes))
                return true;
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((Duel.Turn == 1 || Duel.Player == 1) &&
                (cardId == CardId.Rabbit || cardId == CardId.Cat || cardId == CardId.Box) &&
                positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            Logger.DebugWriteLine("Toon battle attackers offered: " +
                string.Join(",", attackers.Select(c => c.Id.ToString())));
            return base.OnSelectAttacker(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.CanDirectAttack && IsToon(attacker) && attacker.Attack > 0)
                return AI.Attack(attacker, null);
            // Re-evaluate after every attack or replay. Avoid spending the
            // finishing attack on a defense-position monster for zero damage.
            if (!attacker.CanDirectAttack && defenders.Count > 0 &&
                BattleDamage(Bot.GetMonsters(), Live(CardId.Ultimate)) +
                    CannonReach(Bot.GetMonsterCount(), Live(CardId.Cat)) >= Enemy.LifePoints)
            {
                ClientCard target = DamageTarget(attacker, defenders);
                if (target != null) return AI.Attack(attacker, target);
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                for (int i = 0; i < 5; i++)
                    if ((available & (1 << i)) != 0 && !infiniteImpermanenceNegatedColumns.Contains(i))
                        return 1 << i;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override void OnSummoning()
        {
            if (Duel.LastSummonPlayer == 0)
            {
                if (_normalUsed) _rabbitExtra = false;
                _normalUsed = true;
            }
            base.OnSummoning();
        }

        public override void OnSpSummoned()
        {
            ObserveRabbitGrant();
            _summonSource = 0;
            _materialPicks.Clear();
            _fusionRecipe = null;
            _linkPair = null;
            ClearBurnPlan();
            base.OnSpSummoned();
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            if (card == _mindSource && (currentPosition & (int)CardPosition.FaceDown) != 0)
                ClearMindDeclaration();
            base.OnPosChange(card, previousPosition, currentPosition);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            if (_mindSource != null && card == _mindSource &&
                (currentControler != 0 || currentLocation != (int)CardLocation.SpellZone))
                ClearMindDeclaration();
            // Count completed placements, not attempted activations. A negated
            // Rabbit must not consume the post-reset placement in the burn line.
            if (previousControler == 0 && currentControler == 0 &&
                previousLocation == (int)CardLocation.Deck && currentLocation == (int)CardLocation.SpellZone &&
                card.IsCode(CardId.World, OriginalWorld) && PromptSource() == CardId.Rabbit)
                _rabbitPlacements++;
            // A genuinely new Destruction summon from Extra can search again
            // if the engine offers it; a temporary return from banishment cannot.
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                previousLocation == (int)CardLocation.Extra && card.IsCode(CardId.Destruction))
                _destructionSearchNegated = false;
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                previousLocation != (int)CardLocation.MonsterZone && previousLocation != (int)CardLocation.Removed)
                _summonedThisTurn.Add(card);
            if (_magicianPending && PromptSource() == CardId.Magician &&
                previousControler == 0 && currentControler == 0 &&
                previousLocation == (int)CardLocation.Deck && currentLocation == (int)CardLocation.Hand &&
                card.IsCode(CardId.Table, CardId.Bookmark))
            {
                _magicianSearched = true;
                Logger.DebugWriteLine("Toon Magician confirmed Spell search: " + card.Id);
            }
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        public override void OnChainSolved(int chainIndex)
        {
            ChainInfo info = Duel.GetCurrentSolvingChainInfo();
            // For multi-effect monsters require a matching public target.
            // A draw or summon trigger cannot consume the targeted negate.
            if (info != null && info.ActivatePlayer == 1 && info.Targets.Count != 0 &&
                info.ActivateLocation == CardLocation.MonsterZone && info.RelatedCard != null)
            {
                var lines = EffectLines(info.RelatedCard);
                if (lines.Any(s => s.Contains("you can only use") && s.Contains("once per turn")) &&
                    lines.Count(s => s.Contains("target ")) == 1 &&
                    lines.Any(s => QuickDisable(info.RelatedCard, s))) _mindSpent.Add(info.ActivateId);
            }
            // An equip activation targets the opponent's own monster.
            // Mark its once-per-name removal only when our card was targeted.
            if (info != null && info.ActivatePlayer == 1 && info.ActivateLocation == CardLocation.SpellZone &&
                info.RelatedCard != null && info.Targets.Any(c => c.Controller == 0))
            {
                var lines = EffectLines(info.RelatedCard);
                if (lines.Any(s => s.Contains("you can only use") && s.Contains("once per turn")) &&
                    lines.Count(s => s.Contains("target 1 card your opponent controls")) == 1)
                    _mindSpent.Add(info.ActivateId);
            }
            // The name is announced as part of activation. Higher chain links
            // resolve before it, and may remove or negate this exact copy.
            if (_mindDeclared != 0 && info != null && info.ActivatePlayer == 0 &&
                info.RelatedCard == _mindSource && info.IsActivateCode(CardId.Mind) &&
                !Duel.IsCurrentSolvingChainNegated() && MindSourceLive())
                _mindResolved = true;
            if (info != null && info.ActivatePlayer == 0 && info.IsActivateCode(CardId.Destruction) &&
                Duel.IsCurrentSolvingChainNegated())
                _destructionSearchNegated = true;
            if (info != null && info.ActivatePlayer == 0 && info.IsActivateCode(CardId.Fuwalos) &&
                !Duel.IsCurrentSolvingChainNegated()) _fuwalosResolved++;
            if (info != null && Duel.Player == 0 && _ftk)
            {
                if (info.ActivatePlayer == 0 && Duel.IsCurrentSolvingChainNegated() &&
                    info.IsActivateCode(CardId.Rabbit, CardId.Cat, CardId.Magician, CardId.Destruction, CardId.World))
                {
                    _interrupted = true;
                    Logger.DebugWriteLine("Toon burn interrupted: " + info.ActivateId + "; re-evaluate observed resources");
                    _routeChosen = false;
                }
            }
            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            _awaitingChain = false;
            if (_magicianPending && HandCount(CardId.Table) + HandCount(CardId.Bookmark) > _magicianFuelBefore)
                _magicianSearched = true;
            _magicianPending = false;
            _tableForFusion = false;
            _recoverRabbitWithEyes = false;
            _linkPair = null;
            _singleBanish = _spOwnPicked = false;
            _catLethal = false;
            _catTarget = 0;
            _boxInterruptTarget = null;
            ClearBurnPlan();
            if (!_mindResolved) ClearMindDeclaration();
            _negateOffered = _mindCatOffered = false;
            _acceptedSource = _resetTarget = _magicianMode = _eyesMode = 0;
            base.OnChainEnd();
        }

        public override void OnNewPhase()
        {
            if (_ftk && Duel.Player == 0 && Enemy.LifePoints > 0 &&
                Duel.Phase == DuelPhase.End && !_ftkReported)
            {
                _ftkReported = true;
                Logger.DebugWriteLine("Toon " + (Duel.Turn == 1 ? "FTK" : "OTK") +
                    " INCOMPLETE: enemy LP=" + Enemy.LifePoints +
                    " world searches=" + _worldSearches + " magician uses=" + _magicianUses +
                    " ultimate summons=" + _ultimateSummons + " recoveries=" + _ultimateRecoveries +
                    " hand Table=" + HandCount(CardId.Table) + " grave Table=" + GraveCount(CardId.Table));
            }
            _awaitingChain = false;
            _acceptedSource = _summonSource = _resetTarget = 0;
            _fusionRecipe = null;
            _linkPair = null;
            _materialPicks.Clear();
            ClearBurnPlan();
            base.OnNewPhase();
        }

        public override void OnNewTurn()
        {
            _routeChosen = _ftk = _interrupted = _bookmarkUsed = _normalUsed = _awaitingChain = false;
            ClearMindDeclaration();
            _mindCatOffered = false;
            _mindSpent.Clear();
            _rabbitExtra = _rabbitGrantSeen = _usedInterruption = _negateOffered = false;
            _acceptedSource = _summonSource = _resetTarget = _magicianMode = _eyesMode = 0;
            _rabbitPlacements = _worldSearches = _magicianUses = _ultimateRecoveries = _ultimateSummons = 0;
            _ftkReported = _boxSummoned = _magicianSearched = _magicianPending = _catLethal = false;
            _magicianFuelBefore = 0;
            _bifrostUsed = _eyesRevived = _catUsed = _pureLine = false;
            _catTarget = _pureBoxRecycles = 0;
            _magicianWorldBridge = false;
            _fuwalosResolved = 0;
            _singleBanish = _spOwnPicked = false;
            _tableForFusion = false;
            _recoverRabbitWithEyes = false;
            _boxInterruptTarget = null;
            _fusionRecipe = null;
            _linkPair = null;
            _summonedThisTurn.Clear();
            ClearBurnPlan();
            _guideRoute = _burnStartLp = 0;
            _lastStage = null;
            _resetNames.Clear();
            _loggedOffers.Clear();
            _materialPicks.Clear();
            base.OnNewTurn();
        }
    }
}

namespace WindBot.Game.AI.Decks
{
    // Deck-local, bounded prediction. Never changes Duel or ClientField.
    // Counts are observed at the decision boundary, not sampled hidden cards.
    public static class ToonBurnPlanner
    {
        public const int Table = 0, Book = 1, Blue = 2, World = 3, Box = 4,
            Rabbit = 5, Cat = 6, Eyes = 7, Cannon = 8, Ultimate = 9,
            Terra = 10, Bifrost = 11, One = 12, Magician = 13, Terror = 14, Count = 15;
        public const int H = 0, D = 1, G = 2, F = 3;
        public enum Kind { Table, Bookmark, Terraforming, Bifrost, OneForOne,
            WorldSearch, WorldPlace, RabbitPlace, BoxSummon, BoxRecycle,
            Recover, Fusion, EyesRecover, CatSummon, CannonSummon, CannonFinish }

        public sealed class State
        {
            public int[] Cards = new int[Count * 4];
            public int Life, OtherBodies, EnemyBodies, Extra, WorldSearches, SpareMonsterCost;
            public bool WorldUp, WorldReady, RabbitReady, BoxReady, BoxSummonUsed,
                UltimateReady, UltimateResetUsed, BoxResetUsed, BookmarkUsed, BifrostUsed,
                BifrostCost, EyesUsed, CatUsed, SearchAllowed, GraveAllowed, NormalAvailable;
            public int At(int zone, int card) { return Cards[zone * Count + card]; }
            public void Add(int zone, int card, int delta) { Cards[zone * Count + card] += delta; }
            public void Move(int from, int to, int card)
            { Add(from, card, -1); Add(to, card, 1); }
            public int Bodies
            {
                get
                {
                    // OtherBodies includes live Warlock and unrelated monsters.
                    return OtherBodies + At(F, Blue) + At(F, Box) + At(F, Rabbit) +
                        At(F, Cat) + At(F, Eyes) + At(F, Cannon) + At(F, Ultimate) + At(F, Magician);
                }
            }
            public State Copy()
            {
                State c = (State)MemberwiseClone();
                c.Cards = (int[])Cards.Clone();
                return c;
            }
            public string Key()
            {
                return string.Join(",", Cards) + "|" + Life + "," + OtherBodies + "," + EnemyBodies +
                    "," + Extra + "," + WorldSearches + "," + SpareMonsterCost + "|" +
                    string.Concat(new[] { WorldUp, WorldReady, RabbitReady, BoxReady, BoxSummonUsed,
                        UltimateReady, UltimateResetUsed, BoxResetUsed, BookmarkUsed, BifrostUsed,
                        BifrostCost, EyesUsed, CatUsed, SearchAllowed, GraveAllowed, NormalAvailable }
                        .Select(x => x ? "1" : "0"));
            }
        }
        public sealed class Step
        {
            public Kind Action;
            public int Target = -1, Tribute = -1;
            public int[] Materials, Zones;
            internal State Next;
            public override string ToString() { return Action + ":" + Target; }
        }
        public sealed class Result
        {
            public Step First;
            public bool Lethal;
            public int Nodes, Remaining, Steps;
            public string Line;
        }
        private static Step Move(State s, Kind k, int target, int from, int to, int damage)
        {
            State n = s.Copy();
            n.Move(from, to, target); n.Life -= damage;
            return new Step { Action = k, Target = target, Next = n };
        }
        private static IEnumerable<Step> Search(State s, Kind kind, int spell, int[] targets)
        {
            if (!s.SearchAllowed || s.At(H, spell) == 0) yield break;
            foreach (int id in targets)
            {
                if (s.At(D, id) == 0) continue;
                // The resolving Table cannot search itself, but another copy can.
                Step p = Move(s, kind, id, D, H, 1000);
                p.Next.Move(H, G, spell);
                if (kind == Kind.Bookmark) p.Next.BookmarkUsed = true;
                if (kind == Kind.Bifrost)
                { p.Next.BifrostUsed = true; p.Next.BifrostCost = false; p.Next.Extra--; }
                yield return p;
            }
        }
        private static readonly int[] TableTargets = { Table, Book, Blue, World, Magician, Cannon, Terror };
        private static readonly int[] BookTargets = { Box, Blue, Eyes, Cat, Rabbit, World, Cannon, Magician, Terror };
        private static readonly int[] WorldTargets = { Table, Book, Box, Blue, Eyes, Cat, Rabbit, Cannon, Magician, Terror };
        private static readonly int[] RecoveryTargets = { Table, Book, Eyes, World, Blue, Box, Cat, Rabbit, Cannon, Magician, Terror };
        private static IEnumerable<Step> Expand(State s, bool cannon)
        {
            if (s.Life <= 0) yield break;
            if (cannon && s.At(F, Cannon) > 0 && s.Life <= s.Bodies * 500)
            {
                State n = s.Copy(); n.Life = 0;
                yield return new Step { Action = Kind.CannonFinish, Next = n };
            }
            // Use the actual Normal Spells rather than a fixed six-spell quota.
            foreach (Step p in Search(s, Kind.Table, Table, TableTargets)) yield return p;
            if (!s.BookmarkUsed)
                foreach (Step p in Search(s, Kind.Bookmark, Book, BookTargets)) yield return p;
            foreach (Step p in Search(s, Kind.Terraforming, Terra, new[] { World })) yield return p;
            if (!s.BifrostUsed && s.BifrostCost && s.Extra > 0)
                foreach (Step p in Search(s, Kind.Bifrost, Bifrost, new[] { World })) yield return p;
            if (s.At(H, One) > 0 && s.SpareMonsterCost > 0 && s.Bodies < 5 && s.GraveAllowed)
                foreach (int z in new[] { D, H })
                    if (s.At(z, Cat) > 0)
                    {
                        Step p = Move(s, Kind.OneForOne, Cat, z, F, 1000);
                        p.Next.Move(H, G, One); p.Next.SpareMonsterCost--;
                        yield return p;
                    }
            if (s.WorldUp && s.WorldReady && s.WorldSearches < 3 && s.SearchAllowed)
                foreach (int id in WorldTargets)
                    if (s.At(D, id) > 0)
                    {
                        Step p = Move(s, Kind.WorldSearch, id, D, H, 0);
                        p.Next.WorldReady = false; p.Next.WorldSearches++;
                        yield return p;
                    }
            if (s.At(H, World) > 0 && (!s.WorldUp || !s.WorldReady && s.WorldSearches < 3))
            {
                Step p = Move(s, Kind.WorldPlace, World, H, F, 0);
                if (s.WorldUp) p.Next.Move(F, G, World);
                p.Next.WorldUp = p.Next.WorldReady = true;
                yield return p;
            }
            if (s.RabbitReady && s.At(F, Rabbit) > 0 && s.At(D, World) > 0 &&
                (!s.WorldUp || !s.WorldReady && s.WorldSearches < 3))
            {
                Step p = Move(s, Kind.RabbitPlace, World, D, F, 0);
                if (s.WorldUp) p.Next.Move(F, G, World);
                p.Next.RabbitReady = false; p.Next.WorldUp = p.Next.WorldReady = true;
                yield return p;
            }
            if (s.WorldUp && !s.BoxSummonUsed && s.At(H, Box) > 0 && s.Bodies < 5)
            {
                Step p = Move(s, Kind.BoxSummon, Box, H, F, 0);
                p.Next.BoxSummonUsed = p.Next.BoxReady = true;
                yield return p;
            }
            if (s.GraveAllowed && s.At(F, Ultimate) > 0 && s.UltimateReady)
                foreach (int id in RecoveryTargets)
                    if (s.At(G, id) > 0 && (id != Book || !s.BookmarkUsed))
                    {
                        Step p = Move(s, Kind.Recover, id, G, H, 0);
                        p.Next.UltimateReady = false;
                        // World returns Ultimate immediately after the effect resolves.
                        if (s.WorldUp && !s.UltimateResetUsed)
                        { p.Next.UltimateResetUsed = true; p.Next.UltimateReady = true; }
                        yield return p;
                    }
            if (s.GraveAllowed && s.At(F, Box) > 0 && s.BoxReady)
                foreach (int id in new[] { Table, World, Blue, Book, Eyes })
                    if (s.At(G, id) > 0 && (id != Book || !s.BookmarkUsed))
                    {
                        Step p = Move(s, Kind.BoxRecycle, id, G, D, 0);
                        p.Next.BoxReady = false;
                        if (s.WorldUp && !s.BoxResetUsed)
                        { p.Next.BoxResetUsed = true; p.Next.BoxReady = true; }
                        yield return p;
                    }
            if (s.GraveAllowed && !s.EyesUsed && s.At(H, Eyes) > 0 && s.Bodies < 5)
                foreach (int id in new[] { Cat, Cannon, Blue, Rabbit, Box, Magician })
                    if (s.At(G, id) > 0)
                    {
                        Step p = Move(s, Kind.EyesRecover, id, G, F, 0);
                        p.Next.Move(H, G, Eyes); p.Next.EyesUsed = true;
                        if (id == Box) p.Next.BoxReady = true;
                        if (id == Rabbit) p.Next.RabbitReady = true;
                        yield return p;
                    }
            if (!s.CatUsed && s.At(F, Cat) > 0)
                foreach (int id in new[] { Blue, Box, Rabbit, Cannon, Magician })
                    foreach (int z in new[] { H, D })
                        if (s.At(z, id) > 0 && (!cannon || id != Cannon || s.At(F, Cannon) == 0))
                        {
                            State n = s.Copy();
                            int tribute = Cat;
                            if (s.WorldUp && n.EnemyBodies > 0 && n.Bodies < 5)
                            { n.EnemyBodies--; tribute = -1; }
                            else n.Move(F, G, Cat);
                            n.Move(z, F, id); n.CatUsed = true;
                            if (id == Box) n.BoxReady = true;
                            if (id == Rabbit) n.RabbitReady = true;
                            yield return new Step { Action = Kind.CatSummon, Target = id, Tribute = tribute, Next = n };
                        }
            if (cannon && s.NormalAvailable && s.At(H, Cannon) > 0 && s.Bodies < 5)
            {
                Step p = Move(s, Kind.CannonSummon, Cannon, H, F, 0);
                p.Next.NormalAvailable = false; yield return p;
            }
            if (s.Extra <= 0) yield break;
            // Enumerate real three-material recipes, including Blue in hand/GY.
            // Rabbit, Cat and Box count as Toon only on field under Toon World.
            var pool = new List<int>();
            foreach (int z in new[] { H, G, F })
                foreach (int id in new[] { Blue, Ultimate, Rabbit, Box, Cat, Magician })
                {
                    if (z == G && !s.GraveAllowed) continue;
                    if ((id == Rabbit || id == Box || id == Cat) && (z != F || !s.WorldUp)) continue;
                    if (id == Ultimate && z != F) continue;
                    for (int i = 0; i < s.At(z, id); i++) pool.Add(z * Count + id);
                }
            var recipes = new HashSet<string>();
            for (int i = 0; i < pool.Count; i++)
                for (int j = i + 1; j < pool.Count; j++)
                    for (int k = j + 1; k < pool.Count; k++)
                    {
                        int[] m = { pool[i], pool[j], pool[k] };
                        if (!recipes.Add(string.Join(",", m))) continue;
                        if (!m.Any(x => x % Count == Blue)) continue;
                        if (s.Bodies >= 5 && !m.Any(x => x / Count == F)) continue;
                        State n = s.Copy(); n.Extra--;
                        foreach (int x in m)
                        {
                            int id = x % Count, z = x / Count;
                            n.Add(z, id, -1);
                            if (id == Ultimate) n.Extra++;
                            else n.Add(D, id, 1);
                        }
                        n.Add(F, Ultimate, 1); n.UltimateReady = true;
                        yield return new Step { Action = Kind.Fusion, Materials = m.Select(x => x % Count).ToArray(),
                            Zones = m.Select(x => x / Count).ToArray(), Next = n };
                    }
        }

        private static int TransitionPriority(State s, Step p, bool cannon)
        {
            if (p.Next.Life <= 0) return 1000000;
            int score = (s.Life - p.Next.Life) * 2;
            if (p.Action == Kind.CannonFinish) return 1000000;
            if (p.Action == Kind.Recover && p.Target == Table) score += 2100;
            if (p.Action == Kind.Recover && p.Target == Book) score += 1700;
            if (p.Target == Table && p.Action != Kind.BoxRecycle) score += 1500;
            if (p.Target == Book && !s.BookmarkUsed) score += 1000;
            int blues = s.At(H, Blue) + s.At(G, Blue) + s.At(F, Blue);
            if (p.Target == Blue && blues < 2) score += 1000;
            if (p.Target == Box && s.At(F, Box) + s.At(H, Box) == 0) score += 1050;
            if (p.Action == Kind.BoxSummon) score += 1200;
            if (p.Action == Kind.Fusion)
            {
                score += 900;
                if (s.At(G, Table) > 0 || !s.BookmarkUsed && s.At(G, Book) > 0) score += 1000;
                if (s.UltimateReady) score -= 1800;
                if (p.Materials.Contains(Cat)) score -= 200;
                if (p.Materials.Contains(Box)) score -= 150;
            }
            if (p.Action == Kind.BoxRecycle && p.Target == Table &&
                s.At(D, Table) == 0 && s.At(H, Table) == 0 && !s.UltimateReady) score += 1400;
            if (p.Action == Kind.Bifrost) score -= 500; // extra deck is real fuel
            if (cannon && p.Next.At(F, Cannon) > 0) score += 150;
            if (cannon && p.Next.Bodies * 500 >= p.Next.Life && p.Next.At(F, Cannon) > 0) score += 10000;
            return score;
        }

        // Bounded DFS; keep the best reachable remaining LP if no lethal is
        // found. Pure burn is attempted first, then mixed lethal. Both are
        // predictions: actual engine offers and LP are authoritative.
        private sealed class Searcher
        {
            public int Nodes, Budget;
            public Result Best;
            public readonly Dictionary<string, int> Seen = new Dictionary<string, int>();
            public bool Visit(State state, bool cannon, Func<Step, bool> offered,
                List<Step> path, int depth)
            {
                if (++Nodes > Budget) return false;
                if (path.Count > 0 && (Best == null || state.Life < Best.Remaining ||
                    state.Life == Best.Remaining && path.Count < Best.Steps))
                    Best = new Result { First = path[0], Remaining = Math.Max(0, state.Life),
                        Steps = path.Count, Lethal = state.Life <= 0,
                        Line = string.Join(" > ", path.Select(x => x.ToString())) };
                if (state.Life <= 0) return true;
                if (depth == 0) return false;
                string key = state.Key(); int old;
                if (Seen.TryGetValue(key, out old) && old >= depth) return false;
                Seen[key] = depth;
                foreach (Step p in Expand(state, cannon)
                    .OrderByDescending(p => TransitionPriority(state, p, cannon)))
                {
                    if (path.Count == 0 && offered != null && !offered(p)) continue;
                    path.Add(p);
                    bool success = Visit(p.Next, cannon, offered, path, depth - 1);
                    path.RemoveAt(path.Count - 1);
                    if (success) return true;
                    if (Nodes >= Budget) break;
                }
                return false;
            }
        }
        public static Result Plan(State state, Func<Step, bool> offered, int budget = 7000)
        {
            var pure = new Searcher { Budget = Math.Max(1, budget / 3) };
            pure.Visit(state, false, offered, new List<Step>(), 26);
            if (pure.Best != null && pure.Best.Lethal)
            { pure.Best.Nodes = pure.Nodes; return pure.Best; }
            var mixed = new Searcher { Budget = Math.Max(1, budget - pure.Nodes) };
            mixed.Visit(state, true, offered, new List<Step>(), 26);
            Result best = mixed.Best != null && (pure.Best == null || mixed.Best.Remaining <= pure.Best.Remaining)
                ? mixed.Best : pure.Best;
            if (best != null) best.Nodes = pure.Nodes + mixed.Nodes;
            return best;
        }
    }
}
