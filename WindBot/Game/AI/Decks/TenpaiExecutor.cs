using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Tenpai", "AI_Tenpai")]
    public class TenpaiExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Paidra = 39931513; // Tenpai Dragon Paidra
            public const int Chundra = 91810826; // Tenpai Dragon Chundra
            public const int Fadra = 65326118; // Tenpai Dragon Fadra
            public const int Genroku = 23657016; // Tenpai Dragon Genroku
            public const int Dora = 11590299; // Dora Dora
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Summoning = 30336082; // Sangen Summoning
            public const int Kaimen = 66730191; // Sangen Kaimen
            public const int Terraforming = 73628505; // Terraforming
            public const int LightningStorm = 14532163; // Lightning Storm
            public const int Raigeki = 12580477; // Raigeki
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Bident = 82570174; // Sangenpai Bident Dragion
            public const int Transcendent = 18969888; // Sangenpai Transcendent Dragion
            public const int Trident = 39402797; // Trident Dragion
            public const int Kuibelt = 87837090; // Kuibelt the Blade Dragon
            public const int Meteorburst = 80696379; // Odd-Eyes Meteorburst Dragon
        }

        private bool chundraRecruited;
        private bool transcendentRevived;
        private ClientCard quickSynchroSource;

        public TenpaiExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.LightningStorm, EnemyBoard);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Summoning, FieldSpell);
            AddExecutor(ExecutorType.Activate, CardId.Dora, DoraEffect);
            AddExecutor(ExecutorType.Activate, CardId.Genroku, GenrokuEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kaimen, OpenGate);
            AddExecutor(ExecutorType.Activate, CardId.Bident, DragionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Transcendent, DragionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Trident, () => Ready() &&
                (OwnBattle() || Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase) &&
                Bot.GetMonsters().Concat(Bot.GetSpells()).Any(Fuel));
            AddExecutor(ExecutorType.Activate, CardId.Kuibelt, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone ? EnemyBoard() : Enemy.GetFaceupMonsters().Count > 0));

            // Let the tuner start the level 7 summon, leaving Paidra's quick effect for level 10.
            AddExecutor(ExecutorType.Activate, CardId.Chundra, DragonEffect);
            AddExecutor(ExecutorType.Activate, CardId.Paidra, DragonEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fadra, DragonEffect);
            AddExecutor(ExecutorType.Summon, CardId.Paidra, () => !Field(CardId.Paidra));
            AddExecutor(ExecutorType.Summon, CardId.Dora, () => DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Fadra, () => Grave(CardId.Chundra) || Grave(CardId.Paidra));
            AddExecutor(ExecutorType.Summon, CardId.Genroku);
            AddExecutor(ExecutorType.Summon, CardId.Chundra, () => !Field(CardId.Chundra));
            AddExecutor(ExecutorType.Summon, CardId.Fadra);
            AddExecutor(ExecutorType.Summon, CardId.Dora);
            AddExecutor(ExecutorType.SpSummon, CardId.Kuibelt, BreakWall);
            AddExecutor(ExecutorType.SpSummon, CardId.Bident, MainBident);
            AddExecutor(ExecutorType.SpSummon, CardId.Transcendent, () => !Field(CardId.Transcendent) &&
                Field(CardId.Bident) && Synchro(10, CardId.Bident, CardId.Paidra, CardId.Dora, CardId.Fadra));
            AddExecutor(ExecutorType.SpSummon, CardId.Trident, () => Duel.MainPhase.CanBattlePhase && Field(CardId.Bident) &&
                (Field(CardId.Transcendent) || !Bot.HasInExtra(CardId.Transcendent)) && Bot.GetSpells().Any(Fuel) &&
                Synchro(10, CardId.Bident, CardId.Dora, CardId.Paidra, CardId.Fadra));
            // Meteorburst provides the passive battle lock. This deck has no Pendulum Scales.
            AddExecutor(ExecutorType.SpSummon, CardId.Meteorburst, () => Duel.MainPhase.CanBattlePhase &&
                (!Bot.HasInExtra(CardId.Bident) || DefaultCheckWhetherCardIdIsNegated(CardId.Bident) ||
                    (!ProtectedBy(CardId.Chundra) && !Field(CardId.Dora) && Enemy.GetFaceupMonsters().Any(c => c.IsMonsterDangerous()))) &&
                !Field(CardId.Transcendent) && !Field(CardId.Meteorburst) && Synchro(7, CardId.Dora, CardId.Chundra, CardId.Paidra));
            AddExecutor(ExecutorType.Repos, () => Card.IsDefense() && Duel.MainPhase.CanBattlePhase &&
                Card.IsCode(CardId.Paidra, CardId.Chundra, CardId.Fadra, CardId.Genroku, CardId.Dora, CardId.Bident, CardId.Transcendent, CardId.Trident));
            // A set Kaimen cannot be used this Battle Phase. Keep it and Called by the Grave live.
            AddExecutor(ExecutorType.GoToBattlePhase, () => Bot.HasAttackingMonster() || Hand(CardId.Kaimen));
            AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(CardId.Kaimen) && DefaultSpellSet());
        }

        public override bool OnSelectHand()
        {
            return false;
        }

        private bool OwnBattle()
        {
            return Duel.Player == 0 && Duel.Phase >= DuelPhase.BattleStart && Duel.Phase <= DuelPhase.Battle;
        }

        private bool ProtectedBy(int id)
        {
            return Bot.HasInMonstersZone(id, notDisabled: true, faceUp: true);
        }

        private bool FieldSpell()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed)
                return OwnBattle();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Summoning);
            return DefaultCheckWhetherBotCanSearch() && Bot.Hand.Count > 0;
        }

        private bool DoraEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Dora, 1))
                return Bot.Deck.Count > 2 && !Field(CardId.Chundra);
            return DefaultCheckWhetherBotCanSearch();
        }

        private bool GenrokuEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return true;
            if (Duel.Player == 1)
                return Duel.ChainTargets.Contains(Card) || Enemy.BattlingMonster != null;
            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            // Genroku alone can contribute an attack declaration before it tags out.
            if (Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase &&
                !Field(CardId.Dora) && Enemy.GetMonsterCount() == 0)
                return false;
            return !OwnBattle() || Card.Attacked || Enemy.GetMonsterCount() != 0;
        }

        private bool OpenGate()
        {
            if (!Ready() || Duel.Player != 0 || Duel.CurrentChain.Count != 0)
                return false;
            bool canSummon = Bot.Hand.Any(c => c.IsCode(CardId.Paidra, CardId.Chundra, CardId.Fadra, CardId.Genroku, CardId.Dora));
            if (!DefaultCheckWhetherBotCanSearch() && !canSummon)
                return false;
            if (OwnBattle())
                return Bot.BattlingMonster == null;
            // Spend only the search in Main Phase if we would otherwise lack a starter.
            if (Duel.Phase != DuelPhase.Main1 || Bot.GetMonsterCount() > 0)
                return false;
            return (!Duel.MainPhase.CanBattlePhase || Bot.Hand.Count > 1) &&
                !Bot.Hand.Any(c => c.IsCode(CardId.Paidra, CardId.Genroku, CardId.Dora, CardId.Chundra));
        }

        private bool BreakWall()
        {
            if (!EnemyBoard() || Field(CardId.Bident) || Field(CardId.Transcendent))
                return false;
            bool stalled = Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() >= 3000 &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
            return (stalled && Hand(CardId.Kaimen) || !Bot.HasInExtra(CardId.Bident) ||
                DefaultCheckWhetherCardIdIsNegated(CardId.Bident)) && Synchro(7, CardId.Dora, CardId.Chundra, CardId.Paidra);
        }

        private bool MainBident()
        {
            if (Field(CardId.Bident) || Field(CardId.Transcendent) || DefaultCheckWhetherCardIdIsNegated(CardId.Bident))
                return false;
            // Dora + Chundra with Paidra left over can establish the battle lock before attacking.
            // Otherwise use the damage-step recruit before converting attackers if possible.
            return (!Duel.MainPhase.CanBattlePhase || Field(CardId.Dora) || !ProtectedBy(CardId.Chundra)) &&
                Synchro(7, CardId.Dora, CardId.Chundra, CardId.Paidra, CardId.Fadra);
        }

        private bool DragonEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return Card.IsCode(CardId.Chundra) && !Field(CardId.Chundra);
            // Paidra's script uses the generic Synchro description from Formula Synchron.
            bool synchro = Card.IsCode(CardId.Paidra)
                ? ActivateDescription == Util.GetStringId(50091196, 1) || ActivateDescription == Util.GetStringId(CardId.Paidra, 1)
                : ActivateDescription == Util.GetStringId(Card.Id, 2);
            if (!synchro)
            {
                // Save Fadra's single revival for Paidra after the level 10 summon.
                // Spending it on Genroku first leaves no fresh non-Tuner for Trident.
                bool climbing = Field(CardId.Bident) || ProtectedBy(CardId.Chundra) &&
                    Bot.HasInExtra(CardId.Bident) && !DefaultCheckWhetherCardIdIsNegated(CardId.Bident);
                if (Card.IsCode(CardId.Fadra) && OwnBattle() && climbing && ProtectedBy(CardId.Paidra) &&
                    !Field(CardId.Transcendent) && !Grave(CardId.Paidra) && Bot.HasInExtra(CardId.Transcendent))
                    return false;
                if (ActivateDescription == Util.GetStringId(Card.Id, Card.IsCode(CardId.Chundra) ? 1 : 0))
                    return true;
                if (ActivateDescription != -1 && ActivateDescription != 0)
                    return false;
                return AI.SelectingEffectYn || !Card.IsCode(CardId.Chundra) && Duel.LastSummonedCards.Contains(Card) ||
                    !Card.IsCode(CardId.Paidra) && (Duel.Phase == DuelPhase.Damage || Duel.Phase == DuelPhase.DamageCal);
            }

            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            if (Duel.Player == 1)
                return !Field(CardId.Transcendent) && Enemy.BattlingMonster != null;
            if (Card.IsCode(CardId.Chundra) && Field(CardId.Bident) && (ProtectedBy(CardId.Paidra) || ProtectedBy(CardId.Fadra)))
                return false;

            // Re-evaluate the live attack offer each time. Do not interrupt a battle in progress.
            if (!OwnBattle() || Bot.BattlingMonster != null || Duel.Phase == DuelPhase.BattleStart &&
                !Duel.BattlePhase.ActivableCards.Contains(Card))
                return false;
            if ((Duel.Phase != DuelPhase.Battle || Duel.BattlePhase.AttackableCards.Count != 0) &&
                Bot.GetFaceupMonsters().Any(PendingAttack))
                return false;
            return true;
        }

        private bool PendingAttack(ClientCard monster)
        {
            if (monster.Attacked || !monster.IsAttack() || !monster.HasRace(CardRace.Dragon))
                return false;
            if (monster.CanDirectAttack || Enemy.GetMonsterCount() == 0)
                return true;
            return Enemy.GetMonsters().Any(c => c.IsFacedown() || monster.Attack > c.GetDefensePower()) ||
                CanFightUp(monster);
        }

        private bool CanFightUp(ClientCard attacker)
        {
            if (!attacker.HasRace(CardRace.Dragon) || !attacker.HasAttribute(CardAttribute.Fire))
                return false;
            if (!Enemy.GetFaceupMonsters().Any(c => !c.IsMonsterHasPreventActivationEffectInBattle()))
                return false;
            if (ProtectedBy(CardId.Fadra) && ProtectedBy(CardId.Paidra))
                return true;
            // Chundra can summon the missing battle protection at the start of the Damage Step.
            return ProtectedBy(CardId.Chundra) && !chundraRecruited && Bot.HasInDeck(CardId.Fadra) &&
                (ProtectedBy(CardId.Paidra) || Enemy.GetFaceupMonsters().Any(c => c.IsDefense() ||
                    c.Attack - attacker.Attack < Bot.LifePoints));
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            quickSynchroSource = null;
            if (player == 0 && card != null && card.IsCode(CardId.Transcendent) && card.Location == CardLocation.Grave)
                transcendentRevived = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Chundra) &&
                link.ActivateDescription == Util.GetStringId(CardId.Chundra, 1))
                chundraRecruited = true; // once per turn even if negated
        }

        public override void OnSpSummoning()
        {
            quickSynchroSource = null;
            base.OnSpSummoning();
        }

        public override void OnNewPhase()
        {
            quickSynchroSource = null;
            base.OnNewPhase();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            quickSynchroSource = null;
            chundraRecruited = false;
            if (Duel.Turn <= 1)
                transcendentRevived = false;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            BattlePhaseAction normal = base.OnSelectAttackTarget(attacker, defenders);
            if (normal != null || !CanFightUp(attacker))
                return normal;
            ClientCard target = defenders.Where(c => c.IsFaceup() && !c.IsMonsterHasPreventActivationEffectInBattle())
                .Where(c => ProtectedBy(CardId.Paidra) || c.IsDefense() || c.Attack - attacker.Attack < Bot.LifePoints)
                .OrderBy(c => c.IsDefense() ? 0 : c.Attack).FirstOrDefault();
            return target == null ? null : AI.Attack(attacker, target);
        }

        private bool DragionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.CurrentChain.Count == 0 && (OwnBattle() || EnemyBoard());
            if (Card.IsCode(CardId.Transcendent))
                return Duel.Player == 0 && (Enemy.GetMonsters().Any(c => c.IsDefense()) ||
                    Bot.GetMonsters().Any(c => c.IsDefense()));
            return true;
        }

        private bool Fuel(ClientCard c)
        {
            if (c.Controller != 0)
                return false;
            if (c.IsCode(CardId.Summoning))
                return OwnBattle() || Hand(CardId.Summoning) || DefaultCheckWhetherCardIdIsNegated(CardId.Summoning);
            if (c.IsCode(CardId.Transcendent) && transcendentRevived)
                return false;
            return c.Location == CardLocation.MonsterZone &&
                c.IsCode(CardId.Paidra, CardId.Fadra, CardId.Dora, CardId.Genroku, CardId.Chundra, CardId.Transcendent) && (c.Attacked || !c.IsAttack());
        }

        private int[] StarterOrder(bool summon)
        {
            if (!Field(CardId.Paidra) && !Field(CardId.Chundra))
            {
                if (OwnBattle() && !Field(CardId.Genroku) && !Hand(CardId.Paidra))
                    return new[] { CardId.Chundra, CardId.Paidra, CardId.Genroku, CardId.Fadra };
                if (!summon && Hand(CardId.Paidra) && !Hand(CardId.Chundra))
                    return new[] { CardId.Chundra, CardId.Genroku, CardId.Fadra, CardId.Paidra };
                return new[] { CardId.Paidra, CardId.Chundra, CardId.Genroku, CardId.Fadra };
            }
            if (!Field(CardId.Chundra) && (summon || !Hand(CardId.Chundra)))
                return new[] { CardId.Chundra, CardId.Genroku, CardId.Fadra, CardId.Paidra };
            if (!Field(CardId.Paidra) && (summon || !Hand(CardId.Paidra)))
                return new[] { CardId.Paidra, CardId.Genroku, CardId.Fadra, CardId.Chundra };
            if (!summon && !OwnBattle())
                return new[] { CardId.Genroku, CardId.Fadra, CardId.Paidra, CardId.Chundra };
            return new[] { CardId.Fadra, CardId.Genroku, CardId.Paidra, CardId.Chundra };
        }

        private int DiscardCost(ClientCard c)
        {
            if (Bot.Hand.Count(h => h.Id == c.Id) > 1 || c.IsCode(CardId.Summoning, CardId.Terraforming))
                return 0;
            if (c.IsCode(_CardId.LightningStorm, _CardId.Raigeki, _CardId.HarpiesFeatherDuster, CardId.Dora))
                return 1;
            if (c.IsCode(CardId.Fadra) || Field(c.Id))
                return 2;
            if (c.IsCode(CardId.Paidra, CardId.Chundra, CardId.Genroku, CardId.Kaimen))
                return 5;
            return 3;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (source == CardId.Paidra || source == CardId.Chundra || source == CardId.Fadra)
            {
                if (zone == CardLocation.Extra)
                {
                    // SynchroSummon at chain link 1 can request materials after ChainEnd.
                    // Keep the initiating monster only until the summon starts.
                    ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                    if (Duel.SolvingChainIndex == 1 && link != null && link.ActivatePlayer == 0 &&
                        hint == HintMsg.SpSummon && cards.Any(c => c.Controller == 0 && c.HasType(CardType.Synchro)))
                        quickSynchroSource = link.RelatedCard;
                    if (Field(CardId.Bident))
                        return Prefer(cards, min, max, Field(CardId.Transcendent) ? CardId.Trident : CardId.Transcendent, CardId.Trident, CardId.Bident);
                    if (DefaultCheckWhetherCardIdIsNegated(CardId.Bident) && EnemyBoard())
                        return Prefer(cards, min, max, CardId.Kuibelt, CardId.Meteorburst, CardId.Bident);
                    return Prefer(cards, min, max, CardId.Bident, CardId.Transcendent, CardId.Trident, CardId.Kuibelt, CardId.Meteorburst);
                }
                if (zone == CardLocation.MonsterZone && hint == HintMsg.SynchroMaterial)
                    return OnSelectSynchroMaterial(cards, new List<ClientCard>(), 0, min, max);
                if (source == CardId.Paidra && zone == CardLocation.Deck)
                {
                    bool fieldFirst = Duel.Phase == DuelPhase.Main1 && !Field(CardId.Summoning) &&
                        !Hand(CardId.Summoning) && Bot.Hand.Count > 0;
                    return Prefer(cards, min, max, fieldFirst ? CardId.Summoning : CardId.Kaimen, CardId.Summoning, CardId.Kaimen);
                }
                if (source == CardId.Chundra && zone == CardLocation.Deck)
                {
                    if (ProtectedBy(CardId.Paidra) && ProtectedBy(CardId.Fadra))
                        return Prefer(cards, min, max, CardId.Genroku, CardId.Paidra, CardId.Fadra);
                    bool protect = !ProtectedBy(CardId.Fadra) && Bot.BattlingMonster != null &&
                        Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack() &&
                        Enemy.BattlingMonster.Attack >= Bot.BattlingMonster.Attack;
                    return Prefer(cards, min, max, Field(CardId.Paidra) || protect ? CardId.Fadra : CardId.Paidra, CardId.Paidra, CardId.Fadra, CardId.Genroku);
                }
                if (source == CardId.Fadra && zone == CardLocation.Grave)
                    return Prefer(cards, min, max, Field(CardId.Bident) || Field(CardId.Transcendent) || Field(CardId.Chundra) ?
                        CardId.Paidra : CardId.Chundra, CardId.Paidra, CardId.Chundra, CardId.Genroku, CardId.Dora);
            }
            if (source == CardId.Terraforming) // Terraforming
                return Prefer(cards, min, max, CardId.Summoning);
            if (source == CardId.Summoning)
            {
                if (zone == CardLocation.Hand)
                    return cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(min, 1)).ToList();
                if (zone == CardLocation.MonsterZone)
                    return Prefer(cards, min, max, CardId.Trident, CardId.Transcendent, CardId.Bident, CardId.Kuibelt, CardId.Meteorburst);
                if (zone == CardLocation.Deck)
                    return Prefer(cards, min, max, StarterOrder(false));
            }
            if (source == CardId.Dora)
                return Prefer(cards, min, max, CardId.Genroku, CardId.Chundra, CardId.Paidra, CardId.Fadra);
            if (source == CardId.Genroku && !Field(CardId.Paidra) && !Field(CardId.Chundra))
                return Prefer(cards, min, max, CardId.Paidra, CardId.Chundra, CardId.Fadra);
            if (source == CardId.Kaimen || source == CardId.Genroku)
                return Prefer(cards, min, max, StarterOrder(zone == CardLocation.Hand || source == CardId.Genroku));
            if (source == CardId.Bident && zone == CardLocation.Grave)
                return Prefer(cards, min, max, Field(CardId.Paidra) && !Field(CardId.Chundra) ? CardId.Chundra : CardId.Paidra,
                    CardId.Fadra, CardId.Paidra, CardId.Chundra, CardId.Dora);
            if (source == CardId.Bident || source == CardId.Transcendent || source == CardId.Kuibelt)
                return Threat(cards, min, max);
            if (source == CardId.Trident)
            {
                List<ClientCard> targets = cards.Where(Fuel).Distinct().OrderByDescending(c => c.IsCode(CardId.Summoning))
                    .ThenByDescending(c => c.IsCode(CardId.Transcendent)).Take(max).ToList();
                return targets.Count >= min && targets.Count > 0 ? targets : null;
            }
            return null;
        }

        public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
            IList<ClientCard> mandatoryCards, int sum, int min, int max)
        {
            ChainInfo link = RouteLink();
            if (link == null)
            {
                if (Duel.CurrentChain.Count != 0 || quickSynchroSource == null || !OwnBattle() ||
                    !Bot.GetFaceupMonsters().Contains(quickSynchroSource))
                    return null;
            }
            else if (!link.IsActivateCode(CardId.Chundra, CardId.Paidra, CardId.Fadra))
                return null;
            return Prefer(cards, min, max, Field(CardId.Bident) ? CardId.Bident : CardId.Chundra, CardId.Paidra, CardId.Dora, CardId.Fadra, CardId.Chundra);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Paidra))
            {
                int choice = options.IndexOf(DefaultCheckWhetherBotCanSearch() ? 1190 : 1153);
                if (choice >= 0)
                    return choice;
            }
            int monsters = options.IndexOf(Util.GetStringId(_CardId.LightningStorm, 0));
            int spells = options.IndexOf(Util.GetStringId(_CardId.LightningStorm, 1));
            if (monsters >= 0 && spells >= 0)
                return Enemy.GetSpellCount() >= Enemy.GetMonsters().Count(c => c.IsAttack()) ? spells : monsters;
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Kaimen, 1))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(CardId.Kaimen, 2))
                return OwnBattle();
            if (desc == Util.GetStringId(CardId.Genroku, 2))
                return !Field(CardId.Chundra) && (Field(CardId.Paidra) || Field(CardId.Dora) || Field(CardId.Fadra));
            if (desc == Util.GetStringId(CardId.Bident, 2))
                return Enemy.GetSpellCount() > 0;
            if (desc == Util.GetStringId(CardId.Transcendent, 3))
                return EnemyBoard();
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (Duel.Player == 0 && Duel.Phase < DuelPhase.Main2 && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
