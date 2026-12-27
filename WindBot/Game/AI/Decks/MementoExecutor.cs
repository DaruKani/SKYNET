using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Memento", "AI_Memento")]
    public sealed class MementoExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Witch = 54550967; // Mementotlan Angwitch
            public const int Tatsu = 81677154; // Mementotlan Tatsunootoshigo
            public const int Goblin = 17943271; // Mementotlan Goblin
            public const int Blade = 18165869; // Mementotlan Dark Blade
            public const int Mace = 81945676; // Mementotlan Mace
            public const int Sheep = 50042011; // Mementotlan Shleepy
            public const int Ghattic = 52918032; // Mementotlan Ghattic
            public const int Aki = 54207171; // Mementotlan Akihiron
            public const int Horn = 55272555; // Mementotlan-Horned Dragon
            public const int Combined = 23288411; // Mementoal Tecuhtlica - Combined Creation
            public const int Fuwalos = 42141493; // Mulcharmy Fuwalos
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Breakout = 29111045; // Goblin Biker Grand Breakout
            public const int Fusion = 66518509; // Mementotlan Fusion
            public const int Party = 80722024; // Mementotlan Bone Party
            public const int Mictlan = 43338320; // Mementomictlan
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Burst = 79600447; // Mementotlan Cranium Burst
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int King = 14529511; // Mementomictlan Tecuhtlica - Creation King
            public const int Twin = 19181420; // Mementotlan Twin Dragon
            public const int Proxy = 12450071; // Proxy F Magician
            public const int Mixousia = 80843006; // Mixousia the Confounder
            public const int Aeon = 33166263; // Hyperinvoked Aeon
            public const int Chimera = 11321089; // Guardian Chimera
            public const int LittleKnight = 29301450; // S:P Little Knight
        }

        private readonly HashSet<int> _attempts = new HashSet<int>();
        private ChainInfo _fusionLink;
        private int _fusionProduct;
        private ChainInfo _tradeLink;
        private bool _pickedOwn;

        public MementoExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Fuwalos, () => Ready() && Duel.Player == 1 && Duel.Phase <= DuelPhase.Main1);
            AddExecutor(ExecutorType.Activate, CardId.Burst, UseBurst);
            AddExecutor(ExecutorType.Activate, CardId.Combined, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, CardId.Horn, () => Ready() && Enemy.GetFaceupMonsters().Count +
                Enemy.GetSpells().Count(c => c.IsFaceup()) >= 2 && Bot.GetFaceupMonsters().Any(Expendable));
            AddExecutor(ExecutorType.Activate, CardId.Chimera, () => Ready() && EnemyBoard() && Bot.Deck.Count >= 2);
            AddExecutor(ExecutorType.Activate, CardId.Aeon, () => Ready() && Trigger(CardId.Aeon, 0) && (EnemyBoard() || Enemy.Graveyard.Count > 0));
            AddExecutor(ExecutorType.Activate, CardId.Mixousia, () => Ready() && Effect(CardId.Mixousia, 1)
                && Duel.Player == 1 && Bot.HasInExtra(CardId.Aeon) && (Grave(CardId.Twin) || Grave(CardId.King)) && EnemyBoard());
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, () => Ready() && Effect(CardId.LittleKnight, 1) &&
                Respond() && Enemy.GetFaceupMonsters().Count != 0);

            AddExecutor(ExecutorType.Activate, CardId.Mictlan, UseMictlan);
            AddExecutor(ExecutorType.Activate, CardId.King, UseKing);
            AddExecutor(ExecutorType.Activate, CardId.Aki, () => Ready() && (Card.Location != CardLocation.MonsterZone
                || (Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1)));
            AddExecutor(ExecutorType.Activate, CardId.Ghattic, () => Ready() && (Card.Location == CardLocation.Grave
                || Bot.Graveyard.Any(c => c.HasSetcode(0x1a1) && !c.IsCode(CardId.Ghattic))));
            AddExecutor(ExecutorType.Activate, CardId.Twin, () => Ready() && (Card.Location == CardLocation.Grave
                || DefaultCheckWhetherBotCanSearch()));

            AddExecutor(ExecutorType.Summon, CardId.Witch, () => !Field(CardId.Witch) && (!Used(CardId.Witch, 0)
                || (Field(CardId.King) && Grave(CardId.Twin) && Bot.HasInExtra(CardId.Proxy) && !Field(CardId.Mixousia))));
            AddExecutor(ExecutorType.Summon, CardId.Blade, () => !Used(CardId.Blade, 1) && !Field(CardId.Witch));
            AddExecutor(ExecutorType.Activate, CardId.Blade, UseBlade);
            // The Goblin route needs Tatsu in hand as the third Creation King material.
            AddExecutor(ExecutorType.Activate, CardId.Sheep, () => Card.Location == CardLocation.Hand &&
                Grave(CardId.Twin) && Field(CardId.Ghattic) && Hand(CardId.Tatsu) && UseSheep());
            AddExecutor(ExecutorType.Summon, CardId.Goblin, () => Hand(CardId.Tatsu) && !Field(CardId.Witch) && !Used(CardId.Goblin, 1));
            AddExecutor(ExecutorType.Activate, CardId.Goblin, () => Card.Location == CardLocation.MonsterZone &&
                Ready() && (!Field(CardId.King) || NeedCombined()) && !Field(CardId.Combined));
            AddExecutor(ExecutorType.Activate, CardId.Tatsu, () => Ready() && (Card.Location == CardLocation.Hand
                ? !Field(CardId.Tatsu) && !Field(CardId.Combined) && !(Field(CardId.Ghattic) && Hand(CardId.Fusion) && Grave(CardId.Goblin))
                : Card.Location == CardLocation.MonsterZone));
            AddExecutor(ExecutorType.Activate, CardId.Witch, UseWitch);
            AddExecutor(ExecutorType.Activate, CardId.Party, () => Card.Location == CardLocation.Hand &&
                Hand(CardId.Mace) && !Hand(CardId.Goblin) && !Used(CardId.Tatsu, 1) && Bot.GetMonsterCount() == 0 && UseParty());
            AddExecutor(ExecutorType.Summon, CardId.Mace, () => !Used(CardId.Mace, 1) && (Grave(CardId.Tatsu) || !Hand(CardId.Goblin)));
            AddExecutor(ExecutorType.Activate, CardId.Mace, () => Ready() && (Card.Location == CardLocation.Hand
                ? Field(CardId.Combined) && Enemy.GetFaceupMonsters().Count != 0 : DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Summon, CardId.Goblin, () => !Used(CardId.Goblin, 1) && !Field(CardId.Goblin));
            AddExecutor(ExecutorType.Activate, CardId.Goblin, () => Ready() && Card.Location == CardLocation.Hand
                && Field(CardId.Combined) && Duel.Player == 1);

            AddExecutor(ExecutorType.Activate, CardId.Fusion, UseFusion);
            AddExecutor(ExecutorType.Activate, CardId.Sheep, UseSheep);
            AddExecutor(ExecutorType.Activate, CardId.Party, UseParty);
            AddExecutor(ExecutorType.Summon, CardId.Ghattic, () => Grave(CardId.Fusion) || Grave(CardId.Mace) || Grave(CardId.Sheep));
            AddExecutor(ExecutorType.Summon, CardId.Sheep, () => Bot.Hand.Any(c => c != Card && EngineMonster(c)));
            AddExecutor(ExecutorType.Activate, CardId.Breakout, UseBreakout);
            AddExecutor(ExecutorType.Summon, CardId.Fuwalos, BreakoutStarter);
            AddExecutor(ExecutorType.Summon, _CardId.AshBlossom, BreakoutStarter);
            AddExecutor(ExecutorType.SpSummon, CardId.Horn, () => !Field(CardId.Horn) && !Field(CardId.Combined));
            AddExecutor(ExecutorType.SpSummon, CardId.Proxy, MakeProxy);
            AddExecutor(ExecutorType.Activate, CardId.Proxy, () => Ready() && Effect(CardId.Proxy, 0) &&
                Field(CardId.Witch) && Bot.HasInExtra(CardId.Mixousia));
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, MakeLittleKnight);
            AddExecutor(ExecutorType.SpSummon, CardId.Combined, MakeCombined);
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

        // A single optional trigger can arrive as SELECT_EFFECTYN with the
        // generic description 221, normalized to -1 by GameBehavior.
        private bool Trigger(int id, int index)
        {
            return Effect(id, index) || (ActivateDescription == -1 && AI.SelectingEffectYn);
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
            return c.IsCode(CardId.Aki, CardId.Sheep, CardId.Horn, CardId.Twin, CardId.Ghattic, CardId.Goblin, CardId.Blade, CardId.Witch, CardId.Mace, CardId.Tatsu);
        }

        private bool Idle()
        {
            return CurrentTiming == -1 && Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            // Akihiron can grant direct attacks to both Level 9+ bosses.
            if (attacker.IsCode(CardId.Combined, CardId.King) && attacker.CanDirectAttack &&
                (attacker.Attack >= Enemy.LifePoints || Bot.GetMonsterCount() > 1))
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private bool UseWitch()
        {
            if (!Ready()) return false;
            if (Trigger(CardId.Witch, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (Field(CardId.Blade) && Grave(CardId.Twin) && Grave(CardId.King) && !Field(CardId.King) && Grave(CardId.Combined)) return false;
            if (Field(CardId.King) && Grave(CardId.Twin) && Field(CardId.Sheep) && Grave(CardId.Mace)) return true;
            return (Grave(CardId.Mace) && !Used(CardId.Mace, 1)) || (Grave(CardId.Goblin) && !Used(CardId.Goblin, 1) && !Field(CardId.King))
                || (Grave(CardId.Ghattic) && !Field(CardId.King));
        }

        private bool NeedCombined()
        {
            return Used(CardId.Party, 0) && Field(CardId.King) && Field(CardId.Aki) && Grave(CardId.Twin)
                && !Grave(CardId.Combined) && !Hand(CardId.Combined);
        }

        private bool UseBlade()
        {
            if (!Ready()) return false;
            if (Trigger(CardId.Blade, 0))
                return Enemy.GetSpellCount() > 0 && Bot.Hand.Any(c => c.IsCode(CardId.Combined, CardId.Aki, CardId.Ghattic)
                    || (c.HasSetcode(0x1a1) && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1));
            if (Field(CardId.King) && Field(CardId.Witch) && Field(CardId.Goblin) && Grave(CardId.Twin)) return false;
            return Bot.HasInDeck(CardId.Witch, CardId.Goblin, CardId.Mace, CardId.Ghattic, CardId.Sheep);
        }

        private bool UseKing()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (Hand(CardId.Party) && Field(CardId.Mace) && Grave(CardId.Fusion) && !Used(CardId.Fusion, 1)) return false;
                return !Field(CardId.Mictlan) && !Hand(CardId.Mictlan) && Searchable(CardId.Mictlan);
            }
            if (Trigger(CardId.King, 0)) return true;
            if (!Effect(CardId.King, 1) || !EnemyBoard()) return false;
            if (Duel.LastChainPlayer == 0) return false;
            if (Duel.Player == 0 && !Field(CardId.Combined) && !Field(CardId.Horn) && !Duel.LastChainTargets.Contains(Card)
                && (Field(CardId.Ghattic) || Field(CardId.Sheep) || Field(CardId.Witch) || Field(CardId.Aki))) return false;
            return (Duel.Player == 1 || Idle()) && (Bot.GetFaceupMonsters().Any(Expendable)
                || Duel.LastChainTargets.Contains(Card) || (Duel.Player == 1 && Field(CardId.Combined)));
        }

        private bool UseMictlan()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand) return !Field(CardId.Mictlan);
            if (Card.IsFacedown() || Effect(CardId.Mictlan, 1)) return true;
            if (!Trigger(CardId.Mictlan, 0)) return false;
            // On the Goblin route let Akihiron revive first. Destroying it
            // with Party brings back Shleepy alongside the newly recruited Blade.
            return !(Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Grave(CardId.King) && !Field(CardId.King) &&
                Grave(CardId.Combined) && Grave(CardId.Aki) && Grave(CardId.Sheep) && Hand(CardId.Party) && !Used(CardId.Party, 0));
        }

        private bool UseBurst()
        {
            if (!Ready()) return false;
            if (Card.IsFacedown() && !Effect(CardId.Burst, 0))
                return Field(CardId.Combined) && Duel.Player == 1 && Duel.CurrentChain.Count == 0;
            return Respond() && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Combined) && c.Attack >= 1000 && c.Defense >= 1000);
        }

        private bool BreakoutStarter()
        {
            return Hand(CardId.Breakout) && Bot.HasInDeck(CardId.Goblin) && !Used(CardId.Goblin, 1) && Bot.GetMonsterCount() == 0;
        }

        private bool UseBreakout()
        {
            return Ready() && Card.Location != CardLocation.Grave && Bot.HasInDeck(CardId.Goblin) && !Used(CardId.Goblin, 1)
                && ((Idle() && (Field(CardId.Fuwalos) || Field(_CardId.AshBlossom) ||
                    (Field(CardId.Witch) && Used(CardId.Witch, 0) && !Hand(CardId.Tatsu) && !Grave(CardId.Mace) && !Field(CardId.King))))
                    || (Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0 && Expendable(c))));
        }

        private bool UseSheep()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Bot.HasInDeck(CardId.Combined, CardId.Fusion, CardId.Ghattic, CardId.Aki, CardId.Goblin);
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.Hand.Concat(Bot.GetFaceupMonsters()).Any(c => c != Card && Expendable(c));
            if (!Idle()) return false;
            if (Used(CardId.Sheep, 1))
                return Field(CardId.Witch) && Field(CardId.King) && Grave(CardId.Mace) && !Used(CardId.Witch, 1) && Grave(CardId.Twin);
            if (Hand(CardId.Party) && !Used(CardId.Party, 0) && !Field(CardId.King) && !Grave(CardId.Twin) && !Field(CardId.Ghattic)) return false;
            if (Field(CardId.Witch) && Grave(CardId.Mace) && !Used(CardId.Witch, 1)) return false;
            return Field(CardId.Ghattic) || Field(CardId.Blade) || (Field(CardId.King) && Bot.Hand.Any(c => c != Card && Expendable(c)))
                || (!Hand(CardId.Fusion) && Bot.Hand.Any(c => c != Card && Expendable(c)));
        }

        private bool UseParty()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsters().Any(c => c.IsDefense())
                    && Bot.GetFaceupMonsters().Any(c => EngineMonster(c) && c.Attack >= 2800);
            if (Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0 && Expendable(c))) return true;
            if (Duel.Player == 1)
                return EnemyBoard() && (Field(CardId.Horn) || Field(CardId.Aki) || Field(CardId.Sheep));
            if (!Idle()) return false;
            if (Field(CardId.King) || Grave(CardId.Twin)) return Field(CardId.Sheep) || Hand(CardId.Sheep) || Field(CardId.Aki) || Hand(CardId.Aki);
            return Hand(CardId.Sheep) || Hand(CardId.Mace) || Hand(CardId.Aki) || Hand(CardId.Combined)
                || (Field(CardId.Witch) && !Hand(CardId.Tatsu) && !Grave(CardId.Mace)) || Bot.GetFaceupMonsters().Any(c => Expendable(c) && c.IsDisabled());
        }

        private bool UseFusion()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (!Idle() || !DefaultCheckWhetherBotCanSearch()) return false;
                if (Field(CardId.Aki) && Field(CardId.Sheep) && Hand(CardId.Party) && !Used(CardId.Party, 0) && Grave(CardId.Twin)) return false;
                return Field(CardId.Aki) || (Field(CardId.Mace) && Field(CardId.King) && Grave(CardId.Sheep)) || (Field(CardId.Ghattic) && !Hand(CardId.Sheep) && Field(CardId.King)) ||
                    (Field(CardId.King) && Grave(CardId.Twin) && Grave(CardId.Aki) && Grave(CardId.Combined) && !Field(CardId.Sheep) && !Hand(CardId.Party));
            }
            if (Duel.Player == 1)
                return EnemyBoard() && Duel.LastChainPlayer != 0 && CanMakeChimera();
            if (!Idle() || Field(CardId.King)) return false;
            if (Field(CardId.Mace) && !Used(CardId.Mace, 1) && DefaultCheckWhetherBotCanSearch()) return false;
            if (Field(CardId.Ghattic) && Hand(CardId.Sheep) && Grave(CardId.Twin) && !Used(CardId.Sheep, 1)) return false;
            if (Field(CardId.Witch) && Grave(CardId.Mace) && !Used(CardId.Witch, 1)) return false;
            // After Goblin destroys itself, the two Twin Dragon materials
            // are in separate zones. The core offers Fusion only when legal.
            return Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetFaceupMonsters()).Count(EngineMonster) >= 2;
        }

        private bool CanMakeChimera()
        {
            // Guardian Chimera requires at least one monster each from hand and
            // field. Avoid spending a live King or Combined Creation as the third.
            if (!Bot.HasInExtra(CardId.Chimera)) return false;
            var hand = Bot.Hand.Where(c => c.IsMonster() && !c.IsCode(CardId.Combined)).ToList();
            var field = Bot.GetFaceupMonsters().Where(ExpendableOrSpentKing).ToList();
            return hand.Count > 0 && field.Count > 0 && hand.Concat(field).Select(c => c.CurrentCode).Distinct().Count() >= 3;
        }

        private bool ExpendableOrSpentKing(ClientCard c)
        {
            return Expendable(c) || (c.IsCode(CardId.King) && Used(CardId.King, 1));
        }

        // Select only the actual bodies we can spare. Do this before recycling the
        // graveyard so that the Link and its Fusion put five usable names there.
        private bool MakeProxy()
        {
            if (!Field(CardId.Witch) || !Grave(CardId.Twin) || !Bot.HasInExtra(CardId.Mixousia) || Used(CardId.Proxy, 0)) return false;
            if (!Field(CardId.King) && Grave(CardId.King) && Grave(CardId.Combined)) return false;
            var pair = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.Goblin, CardId.Blade, CardId.Ghattic, CardId.Tatsu, CardId.Horn, CardId.Mace, CardId.Sheep))
                .OrderBy(c => c.IsCode(CardId.Horn)).ThenBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool MakeLittleKnight()
        {
            if (Field(CardId.Proxy) || Field(CardId.Mixousia) || !Grave(CardId.Twin)) return false;
            bool shortMaceLine = !Field(CardId.King) && !Grave(CardId.King) && Hand(CardId.Combined) && Grave(CardId.Mace);
            var pair = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.Witch, CardId.Blade, CardId.Goblin, CardId.Ghattic, CardId.Sheep, CardId.Tatsu)
                || (shortMaceLine && c.IsCode(CardId.Horn)))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2 || (Field(CardId.King) && Field(CardId.Witch) && Field(CardId.Horn) && Bot.HasInExtra(CardId.Proxy))) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool MakeCombined()
        {
            if (Field(CardId.Combined)) return false;
            var pool = Bot.Graveyard.Concat(Bot.Hand).Where(c => EngineMonster(c) && !c.IsCode(CardId.Combined))
                .OrderBy(c => c.Location == CardLocation.Hand)
                .ThenBy(c => c.IsCode(CardId.Horn, CardId.King) || (Field(CardId.Mixousia) && c.IsCode(CardId.Twin)))
                .ThenBy(c => c.IsCode(CardId.Aki, CardId.Twin)).GroupBy(c => c.CurrentCode).Select(g => g.First()).ToList();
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
                if (source == CardId.Proxy) return new[] { CardId.Mixousia };
                if (source == CardId.Mixousia) return new[] { CardId.Aeon };
                if (_onDefense && source == CardId.Fusion) return new[] { CardId.Chimera, CardId.King, CardId.Twin };
                if (_kingUp || _goblinStart) return new[] { CardId.Twin, CardId.King, CardId.Chimera, CardId.Mixousia };
                return new[] { CardId.King, CardId.Twin, CardId.Chimera, CardId.Mixousia };
            }

            internal static int MaterialCost(ClientCard c, int product)
            {
                if (product == CardId.Mixousia) return c.IsCode(CardId.Proxy, CardId.Witch) ? 0 : 20;
                if (product == CardId.Aeon) return c.IsCode(CardId.Mixousia, CardId.Twin) ? 0 : c.Location == CardLocation.Grave ? 1 : 20;
                if (c.IsCode(CardId.Combined, CardId.Mixousia, CardId.Aeon)) return 100;
                if (product == CardId.Chimera)
                {
                    if (c.Location == CardLocation.Hand) return c.IsCode(CardId.Mace, CardId.Goblin) ? 0 : 3;
                    return c.IsCode(CardId.Horn) ? 1 : 2;
                }
                if (c.IsCode(CardId.King, CardId.Horn)) return 60;
                int zone = c.Location == CardLocation.Grave ? 0 : c.Location == CardLocation.Hand ? 20 : 10;
                if (product == CardId.Twin) return zone + (c.IsCode(CardId.Ghattic, CardId.Sheep, CardId.Goblin) ? 0 : 3);
                if (c.IsCode(CardId.Tatsu, CardId.Witch, CardId.Mace)) return zone;
                return zone + (c.IsCode(CardId.Goblin, CardId.Ghattic, CardId.Sheep) ? 3 : 6);
            }
        }

        private IList<ClientCard> SelectFusion(ChainInfo link, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
            {
                var plan = new FusionPlan(Field(CardId.King), link.IsActivateCode(CardId.Fusion) &&
                    Grave(CardId.Goblin) && Field(CardId.Ghattic) && !Grave(CardId.Tatsu) && !Grave(CardId.Twin), Duel.Player == 1);
                var result = Prefer(cards, min, max, plan.Products(link.ActivateId));
                if (result != null)
                {
                    _fusionLink = link;
                    _fusionProduct = result[0].Id;
                }
                return result;
            }
            if (hint != HintMsg.FusionMaterial || _fusionLink != link) return null;
            // Only use the spare King if the third banish can matter.
            if (_fusionProduct == CardId.Aeon && min == 0 && cancelable)
            {
                if (Field(CardId.King) && Enemy.GetMonsterCount() + Enemy.GetSpellCount() + Enemy.Graveyard.Count > 2)
                {
                    var spare = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.King) && c.Location == CardLocation.Grave);
                    if (spare != null) return new[] { spare };
                }
                return new List<ClientCard>();
            }
            int count = Math.Max(1, min);
            if (count > max) return null;
            var selected = cards.Where(c => c.Controller == 0).Distinct()
                .OrderBy(c => _fusionProduct == CardId.Chimera && c.Location == CardLocation.MonsterZone && !ExpendableOrSpentKing(c))
                .ThenBy(MaterialCost).ThenBy(c => c.Attack).Take(count).ToList();
            return selected.Count == count ? selected : null;
        }

        private int MaterialCost(ClientCard c)
        {
            if (_fusionProduct == CardId.Twin && c.IsCode(CardId.Sheep) && c.Location == CardLocation.MonsterZone)
                return -2;
            if (_fusionProduct == CardId.Twin && Field(CardId.King) && c.Location == CardLocation.Hand && c.IsCode(CardId.Goblin, CardId.Witch, CardId.Tatsu))
                return -1;
            if (_fusionProduct == CardId.King && Grave(CardId.Twin) && c.IsCode(CardId.Tatsu)) return -1;
            if (_fusionProduct == CardId.King && Used(CardId.Party, 0) && Used(CardId.Sheep, 2))
            {
                if (c.IsCode(CardId.Witch)) return 30;
                if (c.IsCode(CardId.Sheep) && c.Location == CardLocation.Grave) return -1;
            }
            return FusionPlan.MaterialCost(c, _fusionProduct);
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
            var own = Prefer(cards, min, max, CardId.Horn, CardId.Aki, CardId.Sheep, CardId.Twin, CardId.Ghattic, CardId.Goblin, CardId.Blade, CardId.Witch, CardId.Mace, CardId.Tatsu, CardId.King, CardId.Combined);
            if (own != null) _pickedOwn = true;
            return own ?? Threat(cards, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Party))
            {
                int summon = options.IndexOf(1152);
                if (summon >= 0) return summon;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Aeon, 2)) return false;
            return base.OnSelectYesNo(desc);
        }

        private IList<ClientCard> OpeningPrompt(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            switch (source)
            {
                case CardId.Witch:
                    if (hint == HintMsg.AddToHand)
                    {
                        if (Field(CardId.King) && Grave(CardId.Twin) && Grave(CardId.Mace) && Hand(CardId.Horn) && !Used(CardId.Witch, 1))
                            return Prefer(cards, min, max, CardId.Sheep, CardId.Goblin, CardId.Mace);
                        if (Used(CardId.Tatsu, 1) || Field(CardId.King) || Grave(CardId.Twin)) return Prefer(cards, min, max, CardId.Horn, CardId.Goblin, CardId.Mace, CardId.Sheep);
                        if (Hand(CardId.Tatsu) || Field(CardId.Tatsu)) return Prefer(cards, min, max, CardId.Goblin, CardId.Sheep, CardId.Horn);
                        return Prefer(cards, min, max, CardId.Tatsu, CardId.Goblin, CardId.Sheep, CardId.Horn);
                    }
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Mace, CardId.Goblin, CardId.Ghattic);
                    if (hint == HintMsg.Destroy)
                    {
                        if (Used(CardId.Party, 0) && Used(CardId.Sheep, 2) && !Field(CardId.King))
                            return Prefer(cards, min, max, CardId.Witch, CardId.Ghattic);
                        return Field(CardId.King) && Grave(CardId.Twin) ? Prefer(cards, min, max, CardId.Sheep, CardId.Ghattic, CardId.Witch)
                            : Prefer(cards, min, max, CardId.Ghattic, CardId.Witch, CardId.Goblin, CardId.Sheep);
                    }
                    break;
                case CardId.Tatsu:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Tatsu, CardId.Blade, CardId.Witch, CardId.Ghattic);
                    if (hint == HintMsg.ToGrave)
                    {
                        // SelectSubGroup removes each chosen name and enforces the Level budget.
                        if (Field(CardId.Witch) && Hand(CardId.Sheep) && !Used(CardId.Witch, 1))
                            return Names(cards, min, max, 3, CardId.Mace, CardId.Goblin, CardId.Ghattic, CardId.Sheep);
                        if (Field(CardId.Witch) && !Used(CardId.Witch, 1))
                            return Names(cards, min, max, 3, CardId.Mace, CardId.Sheep, CardId.Goblin, CardId.Ghattic);
                        if (Used(CardId.Mace, 1))
                            return Names(cards, min, max, 2, CardId.Ghattic, CardId.Sheep, CardId.Goblin);
                        return Names(cards, min, max, 3, CardId.Ghattic, CardId.Mace, CardId.Goblin, CardId.Sheep, CardId.Witch);
                    }
                    break;
                case CardId.Blade:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Sheep, CardId.Blade, CardId.Aki, CardId.Ghattic);
                    if (hint == HintMsg.Discard || cards.All(c => c.Location == CardLocation.Hand))
                    {
                        var spare = cards.FirstOrDefault(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
                        return Prefer(cards, min, max, CardId.Combined, CardId.Ghattic, CardId.Aki, spare == null ? CardId.Goblin : spare.Id);
                    }
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Witch, CardId.Goblin, CardId.Mace, CardId.Sheep, CardId.Ghattic);
                    break;
                case CardId.Mace:
                    if (hint == HintMsg.Destroy && Used(CardId.Party, 0) && Used(CardId.Sheep, 2))
                        return Prefer(cards, min, max, CardId.Mace, CardId.Ghattic);
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Ghattic, CardId.Mace, CardId.Aki, CardId.Goblin);
                    if (hint == HintMsg.Control) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand)
                    {
                        if (!Used(CardId.Tatsu, 1) && !Hand(CardId.Tatsu) && !Grave(CardId.Tatsu))
                            return Prefer(cards, min, max, CardId.Tatsu, CardId.Party, CardId.Fusion);
                        return Hand(CardId.Fusion) ? Prefer(cards, min, max, CardId.Mictlan, CardId.Party, CardId.Burst)
                            : Prefer(cards, min, max, CardId.Fusion, CardId.Party, CardId.Mictlan, CardId.Burst);
                    }
                    break;
                case CardId.Goblin:
                    if (hint == HintMsg.Destroy && NeedCombined()) return Prefer(cards, min, max, CardId.Aki, CardId.Goblin);
                    if (hint == HintMsg.ToGrave && Field(CardId.King) && !Grave(CardId.Combined))
                        return Names(cards, min, max, 2, CardId.Combined, CardId.Tatsu, CardId.Witch);
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Goblin, CardId.Aki, CardId.Sheep);
                    if (hint == HintMsg.ToGrave)
                        return Hand(CardId.Fusion) ? Names(cards, min, max, 2, CardId.Ghattic, CardId.Sheep, CardId.Combined)
                            : Names(cards, min, max, 2, CardId.Fusion, CardId.Ghattic, CardId.Sheep, CardId.Combined);
                    break;
                case CardId.Breakout:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Goblin);
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, CardId.Fuwalos, _CardId.AshBlossom, CardId.Witch, CardId.Blade, CardId.Ghattic);
                    break;
                case CardId.Ghattic:
                    if (hint == HintMsg.AddToHand)
                    {
                        if (Grave(CardId.Fusion) && !Hand(CardId.Fusion) && !Used(CardId.Fusion, 0)) return Prefer(cards, min, max, CardId.Fusion);
                        if (Field(CardId.Witch) && Hand(CardId.Sheep)) return Prefer(cards, min, max, CardId.Goblin, CardId.Mace, CardId.Sheep);
                        if (!Field(CardId.King) && !Used(CardId.Mace, 1) && !Hand(CardId.Mace)) return Prefer(cards, min, max, CardId.Mace, CardId.Sheep, CardId.Goblin);
                        return Hand(CardId.Sheep) ? Prefer(cards, min, max, CardId.Goblin, CardId.Mace, CardId.Fusion, CardId.Sheep)
                            : Prefer(cards, min, max, CardId.Sheep, CardId.Goblin, CardId.Mace, CardId.Fusion);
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
                if (Duel.Player == 1) return Prefer(cards, min, max, CardId.Horn, CardId.Aki, CardId.Sheep, CardId.Twin);
                if (Field(CardId.Aki) && Grave(CardId.Twin) && Grave(CardId.Fusion)) return Prefer(cards, min, max, CardId.Aki, CardId.Sheep, CardId.Ghattic);
                if (Grave(CardId.King) && !Field(CardId.King) && Field(CardId.Aki)) return Prefer(cards, min, max, CardId.Aki, CardId.Sheep, CardId.Ghattic);
                if (Field(CardId.King) || Grave(CardId.Twin)) return Prefer(cards, min, max, CardId.Sheep, CardId.Aki, CardId.Blade, CardId.Ghattic);
                return Prefer(cards, min, max, CardId.Sheep, CardId.Aki, CardId.Mace, CardId.Combined, CardId.Witch, CardId.Blade, CardId.Goblin);
            }
            if (hint == HintMsg.OperateCard)
            {
                if (Duel.Player == 1) return Prefer(cards, min, max, CardId.Blade, CardId.Witch, CardId.Ghattic, CardId.Sheep);
                if (Field(CardId.King) || Grave(CardId.Twin)) return Prefer(cards, min, max, CardId.Blade, CardId.Witch, CardId.Sheep, CardId.Ghattic);
                if (Used(CardId.Witch, 0) || Field(CardId.Witch)) return Prefer(cards, min, max, CardId.Goblin, CardId.Mace, CardId.Ghattic);
                return Prefer(cards, min, max, CardId.Witch, CardId.Goblin, CardId.Blade, CardId.Mace);
            }
            return null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            var link = RouteLink();
            if (link == null || cards.Count == 0 || max < 1) return null;
            if (link.IsActivateCode(CardId.Sheep, CardId.Fusion, CardId.Proxy, CardId.Mixousia) &&
                (hint == HintMsg.FusionMaterial || hint == HintMsg.SpSummon))
                return SelectFusion(link, cards, min, max, hint, cancelable);
            switch (source)
            {
                case CardId.Party:
                    return PartyPrompt(cards, min, max, hint);
                case CardId.King:
                    if (hint == HintMsg.Destroy) return Trade(link, cards, min, max, cancelable);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Mictlan);
                    if (hint == HintMsg.ToGrave)
                    {
                        // When Ghattic was already spent on the Goblin line, put
                        // Combined Creation in the grave directly instead.
                        if (Field(CardId.Mace) && Used(CardId.Mace, 1))
                            return Names(cards, min, max, 3, CardId.King, CardId.Aki, CardId.Sheep, CardId.Combined, CardId.Goblin, CardId.Blade);
                        if ((Field(CardId.Witch) && Hand(CardId.Sheep)) || !Bot.HasInDeck(CardId.Ghattic))
                            return Names(cards, min, max, 3, CardId.King, CardId.Aki, CardId.Combined, CardId.Sheep, CardId.Goblin, CardId.Blade, CardId.Witch, CardId.Tatsu, CardId.Mace);
                        return Names(cards, min, max, 3, CardId.King, CardId.Aki, CardId.Ghattic, CardId.Combined, CardId.Sheep, CardId.Goblin, CardId.Blade, CardId.Witch);
                    }
                    break;
                case CardId.Sheep:
                    if (hint == HintMsg.ToGrave && Grave(CardId.Combined) && Field(CardId.Witch) && Field(CardId.King))
                        return Prefer(cards, min, max, CardId.Tatsu, CardId.Fusion, CardId.Ghattic);
                    if (hint == HintMsg.ToGrave)
                        return Field(CardId.Witch) && !Used(CardId.Tatsu, 1) && !Field(CardId.King)
                            ? Prefer(cards, min, max, CardId.Ghattic, CardId.Combined, CardId.Fusion)
                            : Prefer(cards, min, max, CardId.Combined, CardId.Fusion, CardId.Ghattic, CardId.Aki, CardId.Goblin, CardId.Witch);
                    break;
                case CardId.Twin:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Twin, CardId.Sheep, CardId.Aki, CardId.Ghattic);
                    if (hint == HintMsg.AddToHand)
                    {
                        // Fusion has already returned the spent Goblin to the Deck here.
                        if (!Field(CardId.King) && (Used(CardId.Goblin, 1) || Grave(CardId.Goblin)) && !Used(CardId.Tatsu, 1))
                        {
                            if (Hand(CardId.Tatsu)) return Names(cards, min, max, 2, CardId.Sheep, CardId.Mace, CardId.Horn);
                            if (Hand(CardId.Sheep)) return Names(cards, min, max, 2, CardId.Tatsu, CardId.Mace, CardId.Horn);
                            return Names(cards, min, max, 2, CardId.Sheep, CardId.Tatsu, CardId.Mace, CardId.Horn, CardId.Combined);
                        }
                        if (!Field(CardId.King)) return Names(cards, min, max, 2, CardId.Horn, CardId.Combined, CardId.Goblin, CardId.Witch);
                        return Names(cards, min, max, 2, CardId.Horn, CardId.Mace, CardId.Goblin, CardId.Sheep, CardId.Tatsu);
                    }
                    if (hint == HintMsg.SpSummon && Field(CardId.King) && Grave(CardId.Mace) && !Used(CardId.Blade, 1))
                        return Prefer(cards, min, max, CardId.Blade, CardId.Sheep, CardId.Ghattic, CardId.Witch);
                    if (hint == HintMsg.SpSummon)
                        return Field(CardId.King) ? Prefer(cards, min, max, CardId.Sheep, CardId.Blade, CardId.Ghattic, CardId.Witch)
                            : Prefer(cards, min, max, CardId.Ghattic, CardId.Sheep, CardId.Blade, CardId.Witch);
                    break;
                case CardId.Mictlan:
                    if (hint == HintMsg.Target && min == 1)
                        return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.Level).Take(1).ToList();
                    if (hint == HintMsg.SpSummon && Field(CardId.Blade) && Grave(CardId.Sheep) && !Used(CardId.Sheep, 1))
                        return Prefer(cards, min, max, CardId.Sheep, CardId.Goblin, CardId.Ghattic);
                    if (hint == HintMsg.SpSummon)
                        return Field(CardId.King) ? Prefer(cards, min, max, CardId.Goblin, CardId.Blade, CardId.Witch, CardId.Ghattic, CardId.Sheep)
                            : Prefer(cards, min, max, CardId.Sheep, CardId.Blade, CardId.Goblin, CardId.Witch, CardId.Ghattic);
                    if (hint == HintMsg.Set) return Prefer(cards, min, max, CardId.Party, CardId.Fusion, CardId.Burst);
                    break;
                case CardId.Fusion:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Aki, CardId.Mace, CardId.Ghattic, CardId.Sheep, CardId.Twin, CardId.King);
                    if (hint == HintMsg.AddToHand && Hand(CardId.Party) && !Field(CardId.Mictlan) && !Hand(CardId.Mictlan))
                        return Prefer(cards, min, max, CardId.Mictlan, CardId.Burst, CardId.Party);
                    if (hint == HintMsg.AddToHand && Used(CardId.Party, 0)) return Prefer(cards, min, max, CardId.Burst, CardId.Party);
                    if (hint == HintMsg.AddToHand)
                        return Hand(CardId.Party) ? Prefer(cards, min, max, CardId.Burst, CardId.Mictlan, CardId.Party)
                            : Prefer(cards, min, max, CardId.Party, CardId.Burst, CardId.Mictlan);
                    break;
                case CardId.Aki:
                    if (hint == HintMsg.AddToHand && Used(CardId.Party, 0) && Used(CardId.Sheep, 2) && !Field(CardId.Witch) && Grave(CardId.Witch))
                        return Prefer(cards, min, max, CardId.Witch, CardId.Fusion, CardId.Goblin);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fusion, CardId.Party, CardId.Mace, CardId.Goblin, CardId.Witch);
                    break;
                case CardId.Combined:
                    if (hint == HintMsg.SpSummon)
                        return Field(CardId.King) ? Prefer(cards, min, max, CardId.Horn, CardId.Twin, CardId.Blade, CardId.Witch, CardId.Aki)
                            : Prefer(cards, min, max, CardId.King, CardId.Horn, CardId.Twin, CardId.Blade, CardId.Witch);
                    break;
                case CardId.Burst:
                    if (hint == HintMsg.Faceup) return Prefer(cards, min, max, CardId.Combined);
                    break;
                case CardId.Horn:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Aki, CardId.Sheep, CardId.Twin, CardId.Goblin, CardId.Ghattic, CardId.Witch, CardId.Blade, CardId.Mictlan);
                    break;
                case CardId.Chimera:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    break;
                case CardId.LittleKnight:
                    if (hint == HintMsg.Remove)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight, CardId.Ghattic, CardId.Witch, CardId.Blade);
                    break;
                case CardId.Aeon:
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
