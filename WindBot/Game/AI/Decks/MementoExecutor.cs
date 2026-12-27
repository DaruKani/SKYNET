using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Memento", "AI_Memento")]
    public sealed class MementoExecutor : RouteExecutor
    {
        private const int Witch = 54550967, Tatsu = 81677154, Goblin = 17943271, Blade = 18165869;
        private const int Mace = 81945676, Sheep = 50042011, Ghattic = 52918032, Aki = 54207171;
        private const int Horn = 55272555, Combined = 23288411, King = 14529511, Twin = 19181420;
        private const int Party = 80722024, Fusion = 66518509, Mictlan = 43338320, Burst = 79600447;
        private const int Breakout = 29111045, Fuwalos = 42141493, Proxy = 12450071;
        private const int Mixousia = 80843006, Aeon = 33166263, Chimera = 11321089, LittleKnight = 29301450;

        private readonly HashSet<int> _attempts = new HashSet<int>();
        private ChainInfo _fusionLink;
        private int _fusionProduct;
        private ChainInfo _tradeLink;
        private bool _pickedOwn;

        public MementoExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, Fuwalos, () => Ready() && Duel.Player == 1 && Duel.Phase <= DuelPhase.Main1);
            AddExecutor(ExecutorType.Activate, Burst, UseBurst);
            AddExecutor(ExecutorType.Activate, Combined, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, Horn, () => Ready() && Enemy.GetFaceupMonsters().Count +
                Enemy.GetSpells().Count(c => c.IsFaceup()) >= 2 && Bot.GetFaceupMonsters().Any(Expendable));
            AddExecutor(ExecutorType.Activate, Chimera, () => Ready() && EnemyBoard() && Bot.Deck.Count >= 2);
            AddExecutor(ExecutorType.Activate, Aeon, () => Ready() && Effect(Aeon, 0) && (EnemyBoard() || Enemy.Graveyard.Count > 0));
            AddExecutor(ExecutorType.Activate, Mixousia, () => Ready() && Effect(Mixousia, 1)
                && Duel.Player == 1 && Bot.HasInExtra(Aeon) && (Grave(Twin) || Grave(King)) && EnemyBoard());
            AddExecutor(ExecutorType.Activate, LittleKnight, () => Ready() && Effect(LittleKnight, 1) &&
                Respond() && Enemy.GetFaceupMonsters().Count != 0);

            AddExecutor(ExecutorType.Activate, Mictlan, () => Ready() && (Card.Location == CardLocation.Hand
                ? !Field(Mictlan) : Card.IsFacedown() || Effect(Mictlan, 0) || Effect(Mictlan, 1)));
            AddExecutor(ExecutorType.Activate, King, UseKing);
            AddExecutor(ExecutorType.Activate, Aki, () => Ready() && (Card.Location != CardLocation.MonsterZone
                || (Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1)));
            AddExecutor(ExecutorType.Activate, Ghattic, () => Ready() && (Card.Location == CardLocation.Grave
                || Bot.Graveyard.Any(c => c.HasSetcode(0x1a1) && !c.IsCode(Ghattic))));
            AddExecutor(ExecutorType.Activate, Twin, () => Ready() && (Card.Location == CardLocation.Grave
                || DefaultCheckWhetherBotCanSearch()));

            AddExecutor(ExecutorType.Summon, Witch, () => !Used(Witch, 0) && !Field(Witch));
            AddExecutor(ExecutorType.Summon, Blade, () => !Used(Blade, 1) && !Field(Witch));
            AddExecutor(ExecutorType.Activate, Blade, UseBlade);
            // The Goblin route needs Tatsu in hand as the third Creation King material.
            AddExecutor(ExecutorType.Activate, Sheep, () => Card.Location == CardLocation.Hand &&
                Grave(Twin) && Field(Ghattic) && Hand(Tatsu) && UseSheep());
            AddExecutor(ExecutorType.Activate, Tatsu, () => Ready() && (Card.Location == CardLocation.Hand
                ? !Field(Tatsu) && !Field(Combined) : Card.Location == CardLocation.MonsterZone));
            AddExecutor(ExecutorType.Activate, Witch, UseWitch);
            AddExecutor(ExecutorType.Summon, Mace, () => !Used(Mace, 1) && (Grave(Tatsu) || !Hand(Goblin)));
            AddExecutor(ExecutorType.Activate, Mace, () => Ready() && (Card.Location == CardLocation.Hand
                ? Field(Combined) && Enemy.GetFaceupMonsters().Count != 0 : DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Summon, Goblin, () => !Used(Goblin, 1) && !Field(Goblin));
            AddExecutor(ExecutorType.Activate, Goblin, () => Ready() && (Card.Location == CardLocation.Hand
                ? Field(Combined) && Duel.Player == 1 : !Field(Combined) && !Field(King)));

            AddExecutor(ExecutorType.Activate, Fusion, UseFusion);
            AddExecutor(ExecutorType.Activate, Sheep, UseSheep);
            AddExecutor(ExecutorType.Activate, Party, UseParty);
            AddExecutor(ExecutorType.Summon, Ghattic, () => Grave(Fusion) || Grave(Mace) || Grave(Sheep));
            AddExecutor(ExecutorType.Summon, Sheep, () => Bot.Hand.Any(c => c != Card && EngineMonster(c)));
            AddExecutor(ExecutorType.Activate, Breakout, UseBreakout);
            AddExecutor(ExecutorType.Summon, Fuwalos, BreakoutStarter);
            AddExecutor(ExecutorType.Summon, _CardId.AshBlossom, BreakoutStarter);
            AddExecutor(ExecutorType.SpSummon, Horn, () => !Field(Horn) && !Field(Combined));
            AddExecutor(ExecutorType.SpSummon, Proxy, MakeProxy);
            AddExecutor(ExecutorType.Activate, Proxy, () => Ready() && Effect(Proxy, 0) &&
                Field(Witch) && Bot.HasInExtra(Mixousia));
            AddExecutor(ExecutorType.SpSummon, LittleKnight, MakeLittleKnight);
            AddExecutor(ExecutorType.SpSummon, Combined, MakeCombined);
            FinishRoutes();
        }

        // Record uses even on negation, but never treat a missing search or body as resolved.
        public override void OnChainEnd()
        {
            foreach (ChainInfo link in Duel.CurrentChainInfo.Where(l => l.ActivatePlayer == 0))
            {
                if (link.ActivateDescription > 0) _attempts.Add(link.ActivateDescription);
            }
            ClearPrompts();
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _attempts.Clear();
            ClearPrompts();
        }

        private void ClearPrompts()
        {
            _tradeLink = _fusionLink = null;
            _fusionProduct = 0;
            _pickedOwn = false;
        }

        private bool Effect(int id, int index)
        {
            return ActivateDescription == Util.GetStringId(id, index);
        }

        private bool Used(int id, int index)
        {
            return _attempts.Contains(Util.GetStringId(id, index));
        }

        private static bool EngineMonster(ClientCard c)
        {
            return c != null && c.IsMonster() && c.HasSetcode(0x1a1);
        }

        private static bool Expendable(ClientCard c)
        {
            return c.IsCode(Aki, Sheep, Horn, Twin, Ghattic, Goblin, Blade, Witch, Mace, Tatsu);
        }

        private bool Idle()
        {
            return Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            // Akihiron can grant direct attacks to both Level 9+ bosses.
            if (attacker.IsCode(Combined, King) && attacker.CanDirectAttack &&
                (attacker.Attack >= Enemy.LifePoints || Bot.GetMonsterCount() > 1))
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private bool UseWitch()
        {
            if (!Ready()) return false;
            if (Effect(Witch, 0) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return DefaultCheckWhetherBotCanSearch();
            if (Field(King) && Grave(Twin) && Field(Sheep) && Grave(Mace)) return true;
            return (Grave(Mace) && !Used(Mace, 1)) || (Grave(Goblin) && !Used(Goblin, 1) && !Field(King))
                || (Grave(Ghattic) && !Field(King));
        }

        private bool UseBlade()
        {
            if (!Ready()) return false;
            if (Effect(Blade, 0) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return Enemy.GetSpellCount() > 0 && Bot.Hand.Any(c => c.IsCode(Combined, Aki, Ghattic)
                    || (c.HasSetcode(0x1a1) && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1));
            return Bot.HasInDeck(Witch, Goblin, Mace, Ghattic, Sheep);
        }

        private bool UseKing()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (Hand(Party) && Field(Mace) && Grave(Fusion) && !Used(Fusion, 1)) return false;
                return !Field(Mictlan) && !Hand(Mictlan) && Searchable(Mictlan);
            }
            if (Effect(King, 0)) return true;
            if (!Effect(King, 1) || !EnemyBoard()) return false;
            if (Duel.LastChainPlayer == 0) return false;
            if (Duel.Player == 0 && !Field(Combined) && !Field(Horn) && !Duel.LastChainTargets.Contains(Card)
                && (Field(Ghattic) || Field(Sheep) || Field(Witch) || Field(Aki))) return false;
            return (Duel.Player == 1 || Idle()) && (Bot.GetFaceupMonsters().Any(Expendable)
                || Duel.LastChainTargets.Contains(Card) || (Duel.Player == 1 && Field(Combined)));
        }

        private bool UseBurst()
        {
            if (!Ready()) return false;
            if (Card.IsFacedown() && !Effect(Burst, 0))
                return Field(Combined) && Duel.Player == 1 && Duel.CurrentChain.Count == 0;
            return Respond() && Bot.GetFaceupMonsters().Any(c => c.IsCode(Combined) && c.Attack >= 1000 && c.Defense >= 1000);
        }

        private bool BreakoutStarter()
        {
            return Hand(Breakout) && Bot.HasInDeck(Goblin) && !Used(Goblin, 1) && Bot.GetMonsterCount() == 0;
        }

        private bool UseBreakout()
        {
            return Ready() && Card.Location != CardLocation.Grave && Bot.HasInDeck(Goblin) && !Used(Goblin, 1)
                && ((Idle() && (Field(Fuwalos) || Field(_CardId.AshBlossom) ||
                    (Field(Witch) && Used(Witch, 0) && !Hand(Tatsu) && !Grave(Mace) && !Field(King))))
                    || (Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0 && Expendable(c))));
        }

        private bool UseSheep()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Bot.HasInDeck(Combined, Fusion, Ghattic, Aki, Goblin);
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.Hand.Concat(Bot.GetFaceupMonsters()).Any(c => c != Card && Expendable(c));
            if (!Idle()) return false;
            if (Used(Sheep, 1))
                return Field(Witch) && Field(King) && Grave(Mace) && !Used(Witch, 1) && Grave(Twin);
            if (Hand(Party) && !Used(Party, 0) && !Field(King) && !Grave(Twin) && !Field(Ghattic)) return false;
            if (Field(Witch) && Grave(Mace) && !Used(Witch, 1)) return false;
            return Field(Ghattic) || Field(Blade) || (Field(King) && Bot.Hand.Any(c => c != Card && Expendable(c)))
                || (!Hand(Fusion) && Bot.Hand.Any(c => c != Card && Expendable(c)));
        }

        private bool UseParty()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsters().Any(c => c.IsDefense())
                    && Bot.GetFaceupMonsters().Any(c => EngineMonster(c) && c.Attack >= 2800);
            if (Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0 && Expendable(c))) return true;
            if (Duel.Player == 1)
                return EnemyBoard() && (Field(Horn) || Field(Aki) || Field(Sheep));
            if (!Idle()) return false;
            if (Field(King) || Grave(Twin)) return Field(Sheep) || Hand(Sheep) || Field(Aki) || Hand(Aki);
            return Hand(Sheep) || Hand(Mace) || Hand(Aki) || Hand(Combined)
                || (Field(Witch) && !Hand(Tatsu) && !Grave(Mace)) || Bot.GetFaceupMonsters().Any(c => Expendable(c) && c.IsDisabled());
        }

        private bool UseFusion()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (!Idle() || !DefaultCheckWhetherBotCanSearch()) return false;
                return Field(Aki) || (Field(Mace) && Field(King) && Grave(Sheep)) || (Field(Ghattic) && !Hand(Sheep) && Field(King)) ||
                    (Field(King) && Grave(Twin) && Grave(Aki) && Grave(Combined) && !Field(Sheep) && !Hand(Party));
            }
            if (Duel.Player == 1)
                return EnemyBoard() && Duel.LastChainPlayer != 0 && CanMakeChimera();
            if (!Idle() || Field(King)) return false;
            if (Field(Mace) && !Used(Mace, 1) && DefaultCheckWhetherBotCanSearch()) return false;
            if (Field(Ghattic) && Hand(Sheep) && Grave(Twin) && !Used(Sheep, 1)) return false;
            if (Field(Witch) && Grave(Mace) && !Used(Witch, 1)) return false;
            return Bot.Graveyard.Count(EngineMonster) >= 2 || Bot.Hand.Concat(Bot.GetFaceupMonsters()).Count(EngineMonster) >= 2;
        }

        private bool CanMakeChimera()
        {
            // Guardian Chimera requires at least one monster each from hand and
            // field. Avoid spending a live King or Combined Creation as the third.
            if (!Bot.HasInExtra(Chimera)) return false;
            var hand = Bot.Hand.Where(c => c.IsMonster() && !c.IsCode(Combined)).ToList();
            var field = Bot.GetFaceupMonsters().Where(ExpendableOrSpentKing).ToList();
            return hand.Count > 0 && field.Count > 0 && hand.Concat(field).Select(c => c.CurrentCode).Distinct().Count() >= 3;
        }

        private bool ExpendableOrSpentKing(ClientCard c)
        {
            return Expendable(c) || (c.IsCode(King) && Used(King, 1));
        }

        // Select only the actual bodies we can spare. Do this before recycling the
        // graveyard so that the Link and its Fusion put five usable names there.
        private bool MakeProxy()
        {
            if (!Field(Witch) || !Grave(Twin) || !Bot.HasInExtra(Mixousia) || Used(Proxy, 0)) return false;
            var pair = Bot.GetFaceupMonsters().Where(c => c.IsCode(Goblin, Blade, Ghattic, Tatsu, Horn, Mace))
                .OrderBy(c => c.IsCode(Horn)).ThenBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool MakeLittleKnight()
        {
            if (Field(Proxy) || Field(Mixousia) || !Grave(Twin)) return false;
            bool shortMaceLine = !Field(King) && !Grave(King) && Hand(Combined) && Grave(Mace);
            var pair = Bot.GetFaceupMonsters().Where(c => c.IsCode(Witch, Blade, Goblin, Ghattic, Sheep, Tatsu)
                || (shortMaceLine && c.IsCode(Horn)))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2 || (Field(Witch) && Field(Horn) && Bot.HasInExtra(Proxy))) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool MakeCombined()
        {
            if (Field(Combined)) return false;
            var pool = Bot.Graveyard.Concat(Bot.Hand).Where(c => EngineMonster(c) && !c.IsCode(Combined))
                .OrderBy(c => c.Location == CardLocation.Hand)
                .ThenBy(c => c.IsCode(Horn, King) || (Field(Mixousia) && c.IsCode(Twin)))
                .ThenBy(c => c.IsCode(Aki, Twin)).GroupBy(c => c.CurrentCode).Select(g => g.First()).ToList();
            if (pool.Count < 5) return false;
            AI.SelectMaterials(pool, HintMsg.ToDeck);
            return true;
        }

        private sealed class FusionPlan
        {
            private readonly bool _kingUp;
            private readonly bool _goblinStart;
            private readonly bool _onDefense;

            internal FusionPlan(bool kingUp, bool goblinStart, bool onDefense)
            {
                _kingUp = kingUp;
                _goblinStart = goblinStart;
                _onDefense = onDefense;
            }

            internal int[] Products(int source)
            {
                if (source == Proxy) return new[] { Mixousia };
                if (source == Mixousia) return new[] { Aeon };
                if (_onDefense && source == Fusion) return new[] { Chimera, King, Twin };
                if (_kingUp || _goblinStart) return new[] { Twin, King, Chimera, Mixousia };
                return new[] { King, Twin, Chimera, Mixousia };
            }

            internal static int MaterialCost(ClientCard c, int product)
            {
                if (product == Mixousia) return c.IsCode(Proxy, Witch) ? 0 : 20;
                if (product == Aeon) return c.IsCode(Mixousia, Twin) ? 0 : c.Location == CardLocation.Grave ? 1 : 20;
                if (c.IsCode(Combined, Mixousia, Aeon)) return 100;
                if (product == Chimera)
                {
                    if (c.Location == CardLocation.Hand) return c.IsCode(Mace, Goblin) ? 0 : 3;
                    return c.IsCode(Horn) ? 1 : 2;
                }
                if (c.IsCode(King, Horn)) return 60;
                int zone = c.Location == CardLocation.Grave ? 0 : c.Location == CardLocation.Hand ? 20 : 10;
                if (product == Twin) return zone + (c.IsCode(Ghattic, Sheep, Goblin) ? 0 : 3);
                if (c.IsCode(Tatsu, Witch, Mace)) return zone;
                return zone + (c.IsCode(Goblin, Ghattic, Sheep) ? 3 : 6);
            }
        }

        private IList<ClientCard> SelectFusion(ChainInfo link, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
            {
                var plan = new FusionPlan(Field(King), link.IsActivateCode(Fusion) &&
                    Grave(Goblin) && Field(Ghattic) && !Grave(Tatsu) && !Grave(Twin), Duel.Player == 1);
                var result = Prefer(cards, min, max, plan.Products(link.ActivateId));
                if (result != null)
                {
                    _fusionLink = link;
                    _fusionProduct = result[0].Id;
                }
                return result;
            }
            if (hint != HintMsg.FusionMaterial || _fusionLink != link) return null;
            // Aeon can take additional materials. Keep the spare Creation King in the
            // grave and stop as soon as the core accepts Mixousia and Twin Dragon.
            if (_fusionProduct == Aeon && min == 0 && cancelable) return new List<ClientCard>();
            int count = Math.Max(1, min);
            if (count > max) return null;
            var selected = cards.Where(c => c.Controller == 0).Distinct()
                .OrderBy(c => _fusionProduct == Chimera && c.Location == CardLocation.MonsterZone && !ExpendableOrSpentKing(c))
                .ThenBy(c => FusionPlan.MaterialCost(c, _fusionProduct)).ThenBy(c => c.Attack).Take(count).ToList();
            return selected.Count == count ? selected : null;
        }

        private static IList<ClientCard> Names(IList<ClientCard> cards, int min, int max, int limit, params int[] order)
        {
            var result = order.Distinct().Select(id => cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id)))
                .Where(c => c != null).Distinct().Take(Math.Min(max, limit)).ToList();
            return result.Count >= Math.Max(1, min) ? result : null;
        }

        // aux.SelectSameCount asks for one object at a time from the union. One
        // friendly target followed by one enemy makes the next prompt finishable.
        private IList<ClientCard> Trade(ChainInfo link, IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            if (min == 0 && cancelable) return new List<ClientCard>();
            if (_tradeLink != link)
            {
                _tradeLink = link;
                _pickedOwn = false;
            }
            if (_pickedOwn) return Threat(cards, min, max);
            var own = Prefer(cards, min, max, Horn, Aki, Sheep, Twin, Ghattic, Goblin, Blade, Witch, Mace, Tatsu, King, Combined);
            if (own != null) _pickedOwn = true;
            return own ?? Threat(cards, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Party))
            {
                int summon = options.IndexOf(1152);
                if (summon >= 0) return summon;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Aeon, 2)) return false;
            return base.OnSelectYesNo(desc);
        }

        private IList<ClientCard> OpeningPrompt(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            switch (source)
            {
                case Witch:
                    if (hint == HintMsg.AddToHand)
                    {
                        if (Field(King) && Grave(Twin) && Grave(Mace) && Hand(Horn) && !Used(Witch, 1))
                            return Prefer(cards, min, max, Sheep, Goblin, Mace);
                        if (Used(Tatsu, 1) || Field(King) || Grave(Twin)) return Prefer(cards, min, max, Horn, Goblin, Mace, Sheep);
                        if (Hand(Tatsu) || Field(Tatsu)) return Prefer(cards, min, max, Goblin, Sheep, Horn);
                        return Prefer(cards, min, max, Tatsu, Goblin, Sheep, Horn);
                    }
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Mace, Goblin, Ghattic);
                    if (hint == HintMsg.Destroy)
                        return Field(King) && Grave(Twin) ? Prefer(cards, min, max, Sheep, Ghattic, Witch)
                            : Prefer(cards, min, max, Ghattic, Witch, Goblin, Sheep);
                    break;
                case Tatsu:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Tatsu, Blade, Witch, Ghattic);
                    if (hint == HintMsg.ToGrave)
                    {
                        // SelectSubGroup removes each chosen name and enforces the Level budget.
                        if (Field(Witch) && Hand(Sheep) && !Used(Witch, 1))
                            return Names(cards, min, max, 3, Mace, Goblin, Ghattic, Sheep);
                        if (Field(Witch) && !Used(Witch, 1))
                            return Names(cards, min, max, 3, Mace, Sheep, Goblin, Ghattic);
                        if (Used(Mace, 1))
                            return Names(cards, min, max, 2, Ghattic, Sheep, Goblin);
                        return Names(cards, min, max, 3, Ghattic, Mace, Goblin, Sheep, Witch);
                    }
                    break;
                case Blade:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, Sheep, Blade, Aki, Ghattic);
                    if (hint == HintMsg.Discard || cards.All(c => c.Location == CardLocation.Hand))
                    {
                        var spare = cards.FirstOrDefault(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
                        return Prefer(cards, min, max, Combined, Ghattic, Aki, spare == null ? Goblin : spare.Id);
                    }
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Witch, Goblin, Mace, Sheep, Ghattic);
                    break;
                case Mace:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Ghattic, Mace, Aki, Goblin);
                    if (hint == HintMsg.Control) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand)
                    {
                        if (!Used(Tatsu, 1) && !Hand(Tatsu) && !Grave(Tatsu))
                            return Prefer(cards, min, max, Tatsu, Party, Fusion);
                        return Hand(Fusion) ? Prefer(cards, min, max, Mictlan, Party, Burst)
                            : Prefer(cards, min, max, Fusion, Party, Mictlan, Burst);
                    }
                    break;
                case Goblin:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Goblin, Aki, Sheep);
                    if (hint == HintMsg.ToGrave)
                        return Hand(Fusion) ? Names(cards, min, max, 2, Ghattic, Sheep, Combined)
                            : Names(cards, min, max, 2, Fusion, Ghattic, Sheep, Combined);
                    break;
                case Breakout:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Goblin);
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, Fuwalos, _CardId.AshBlossom, Witch, Blade, Ghattic);
                    break;
                case Ghattic:
                    if (hint == HintMsg.AddToHand)
                    {
                        if (Grave(Fusion) && !Hand(Fusion) && !Used(Fusion, 0)) return Prefer(cards, min, max, Fusion);
                        if (Field(Witch) && Hand(Sheep)) return Prefer(cards, min, max, Goblin, Mace, Sheep);
                        if (!Field(King) && !Used(Mace, 1) && !Hand(Mace)) return Prefer(cards, min, max, Mace, Sheep, Goblin);
                        return Hand(Sheep) ? Prefer(cards, min, max, Goblin, Mace, Fusion, Sheep)
                            : Prefer(cards, min, max, Sheep, Goblin, Mace, Fusion);
                    }
                    break;
            }
            return null;
        }

        private IList<ClientCard> PartyPrompt(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.Faceup && min == 1 && max >= 1)
                return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.Attack).Take(1).ToList();
            if (hint == HintMsg.Destroy)
            {
                var dodging = Duel.LastChainTargets.FirstOrDefault(c => c.Controller == 0 && cards.Contains(c) && Expendable(c));
                if (dodging != null && min == 1 && max == 1) return new[] { dodging };
                if (Duel.Player == 1) return Prefer(cards, min, max, Horn, Aki, Sheep, Twin);
                if (Grave(King) && !Field(King) && Field(Aki)) return Prefer(cards, min, max, Aki, Sheep, Ghattic);
                if (Field(King) || Grave(Twin)) return Prefer(cards, min, max, Sheep, Aki, Blade, Ghattic);
                return Prefer(cards, min, max, Sheep, Aki, Mace, Combined, Witch, Blade, Goblin);
            }
            if (hint == HintMsg.OperateCard)
            {
                if (Duel.Player == 1) return Prefer(cards, min, max, Blade, Witch, Ghattic, Sheep);
                if (Field(King) || Grave(Twin)) return Prefer(cards, min, max, Blade, Witch, Sheep, Ghattic);
                if (Used(Witch, 0) || Field(Witch)) return Prefer(cards, min, max, Goblin, Mace, Ghattic);
                return Prefer(cards, min, max, Witch, Goblin, Blade, Mace);
            }
            return null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            var link = RouteLink();
            if (link == null || cards.Count == 0 || max < 1) return null;
            if (link.IsActivateCode(Sheep, Fusion, Proxy, Mixousia) &&
                (hint == HintMsg.FusionMaterial || hint == HintMsg.SpSummon))
                return SelectFusion(link, cards, min, max, hint, cancelable);
            switch (source)
            {
                case Party:
                    return PartyPrompt(cards, min, max, hint);
                case King:
                    if (hint == HintMsg.Destroy) return Trade(link, cards, min, max, cancelable);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Mictlan);
                    if (hint == HintMsg.ToGrave)
                    {
                        // When Ghattic was already spent on the Goblin line, put
                        // Combined Creation in the grave directly instead.
                        if (Field(Mace) && Used(Mace, 1))
                            return Names(cards, min, max, 3, King, Aki, Sheep, Combined, Goblin, Blade);
                        if ((Field(Witch) && Hand(Sheep)) || !Bot.HasInDeck(Ghattic))
                            return Names(cards, min, max, 3, King, Aki, Combined, Sheep, Goblin, Blade, Witch, Tatsu, Mace);
                        return Names(cards, min, max, 3, King, Aki, Ghattic, Combined, Sheep, Goblin, Blade, Witch);
                    }
                    break;
                case Sheep:
                    if (hint == HintMsg.ToGrave)
                        return Field(Witch) && !Used(Tatsu, 1) && !Field(King)
                            ? Prefer(cards, min, max, Ghattic, Combined, Fusion)
                            : Prefer(cards, min, max, Combined, Fusion, Ghattic, Aki, Goblin, Witch);
                    break;
                case Twin:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Twin, Sheep, Aki, Ghattic);
                    if (hint == HintMsg.AddToHand)
                    {
                        if (!Field(King) && Grave(Goblin) && !Used(Tatsu, 1))
                            return Names(cards, min, max, 2, Sheep, Tatsu, Mace, Horn, Combined);
                        if (!Field(King)) return Names(cards, min, max, 2, Horn, Combined, Goblin, Witch);
                        return Names(cards, min, max, 2, Horn, Mace, Goblin, Sheep, Tatsu);
                    }
                    if (hint == HintMsg.SpSummon && Field(King) && Grave(Mace) && !Used(Blade, 1))
                        return Prefer(cards, min, max, Blade, Sheep, Ghattic, Witch);
                    if (hint == HintMsg.SpSummon)
                        return Field(King) ? Prefer(cards, min, max, Sheep, Blade, Ghattic, Witch)
                            : Prefer(cards, min, max, Ghattic, Sheep, Blade, Witch);
                    break;
                case Mictlan:
                    if (hint == HintMsg.Target && min == 1)
                        return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.Level).Take(1).ToList();
                    if (hint == HintMsg.SpSummon && Field(Blade) && Grave(Sheep) && !Used(Sheep, 1))
                        return Prefer(cards, min, max, Sheep, Goblin, Ghattic);
                    if (hint == HintMsg.SpSummon)
                        return Field(King) ? Prefer(cards, min, max, Goblin, Blade, Witch, Ghattic, Sheep)
                            : Prefer(cards, min, max, Sheep, Blade, Goblin, Witch, Ghattic);
                    if (hint == HintMsg.Set) return Prefer(cards, min, max, Party, Fusion, Burst);
                    break;
                case Fusion:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Aki, Mace, Ghattic, Sheep, Twin, King);
                    if (hint == HintMsg.AddToHand && Hand(Party) && !Field(Mictlan) && !Hand(Mictlan))
                        return Prefer(cards, min, max, Mictlan, Burst, Party);
                    if (hint == HintMsg.AddToHand)
                        return Hand(Party) ? Prefer(cards, min, max, Burst, Mictlan, Party)
                            : Prefer(cards, min, max, Party, Burst, Mictlan);
                    break;
                case Aki:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Fusion, Party, Mace, Goblin, Witch);
                    break;
                case Combined:
                    if (hint == HintMsg.SpSummon)
                        return Field(King) ? Prefer(cards, min, max, Horn, Twin, Blade, Witch, Aki)
                            : Prefer(cards, min, max, King, Horn, Twin, Blade, Witch);
                    break;
                case Burst:
                    if (hint == HintMsg.Faceup) return Prefer(cards, min, max, Combined);
                    break;
                case Horn:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, Aki, Sheep, Twin, Goblin, Ghattic, Witch, Blade, Mictlan);
                    break;
                case Chimera:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    break;
                case LittleKnight:
                    if (hint == HintMsg.Remove)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, LittleKnight, Ghattic, Witch, Blade);
                    break;
                case Aeon:
                    if (hint == HintMsg.Remove)
                    {
                        var picks = cards.Where(c => c.Controller == 1 && (c.IsOnField() || c.Location == CardLocation.Grave))
                            .Distinct().OrderByDescending(c => c.IsOnField())
                            .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).Take(max).ToList();
                        if (picks.Count >= Math.Max(1, min)) return picks;
                    }
                    break;
                default:
                    return OpeningPrompt(source, cards, min, max, hint);
            }
            return null;
        }
    }
}
