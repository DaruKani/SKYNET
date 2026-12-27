using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Tenpai", "AI_Tenpai")]
    public class TenpaiExecutor : RouteExecutor
    {
        private const int Paidra = 39931513;
        private const int Chundra = 91810826;
        private const int Fadra = 65326118;
        private const int Genroku = 23657016;
        private const int Dora = 11590299;
        private const int Summoning = 30336082;
        private const int Kaimen = 66730191;
        private const int Bident = 82570174;
        private const int Transcendent = 18969888;
        private const int Trident = 39402797;
        private const int Kuibelt = 87837090;
        private const int Meteorburst = 80696379;
        private bool chundraRecruited;
        private bool transcendentRevived;

        public TenpaiExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.LightningStorm, EnemyBoard);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, Summoning, FieldSpell);
            AddExecutor(ExecutorType.Activate, Dora, DoraEffect);
            AddExecutor(ExecutorType.Activate, Genroku, GenrokuEffect);
            AddExecutor(ExecutorType.Activate, Kaimen, OpenGate);
            AddExecutor(ExecutorType.Activate, Bident, DragionEffect);
            AddExecutor(ExecutorType.Activate, Transcendent, DragionEffect);
            AddExecutor(ExecutorType.Activate, Trident, () => Ready() &&
                (OwnBattle() || Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase) &&
                Bot.GetMonsters().Concat(Bot.GetSpells()).Any(Fuel));
            AddExecutor(ExecutorType.Activate, Kuibelt, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone ? EnemyBoard() : Enemy.GetFaceupMonsters().Count > 0));

            // Let the tuner start the level 7 summon, leaving Paidra's quick effect for level 10.
            AddExecutor(ExecutorType.Activate, Chundra, DragonEffect);
            AddExecutor(ExecutorType.Activate, Paidra, DragonEffect);
            AddExecutor(ExecutorType.Activate, Fadra, DragonEffect);
            AddExecutor(ExecutorType.Summon, Paidra, () => !Field(Paidra));
            AddExecutor(ExecutorType.Summon, Dora, () => DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, Fadra, () => Grave(Chundra) || Grave(Paidra));
            AddExecutor(ExecutorType.Summon, Genroku);
            AddExecutor(ExecutorType.Summon, Chundra, () => !Field(Chundra));
            AddExecutor(ExecutorType.Summon, Fadra);
            AddExecutor(ExecutorType.Summon, Dora);
            AddExecutor(ExecutorType.SpSummon, Kuibelt, BreakWall);
            AddExecutor(ExecutorType.SpSummon, Bident, MainBident);
            AddExecutor(ExecutorType.SpSummon, Transcendent, () => !Field(Transcendent) &&
                Field(Bident) && Synchro(10, Bident, Paidra, Dora, Fadra));
            AddExecutor(ExecutorType.SpSummon, Trident, () => Duel.MainPhase.CanBattlePhase && Field(Bident) &&
                (Field(Transcendent) || !Bot.HasInExtra(Transcendent)) && Bot.GetSpells().Any(Fuel) &&
                Synchro(10, Bident, Dora, Paidra, Fadra));
            // Meteorburst provides the passive battle lock. This deck has no Pendulum Scales.
            AddExecutor(ExecutorType.SpSummon, Meteorburst, () => Duel.MainPhase.CanBattlePhase &&
                (!Bot.HasInExtra(Bident) || DefaultCheckWhetherCardIdIsNegated(Bident) ||
                    (!ProtectedBy(Chundra) && !Field(Dora) && Enemy.GetFaceupMonsters().Any(c => c.IsMonsterDangerous()))) &&
                !Field(Transcendent) && !Field(Meteorburst) && Synchro(7, Dora, Chundra, Paidra));
            AddExecutor(ExecutorType.Repos, () => Card.IsDefense() && Duel.MainPhase.CanBattlePhase &&
                Card.IsCode(Paidra, Chundra, Fadra, Genroku, Dora, Bident, Transcendent, Trident));
            // A set Kaimen cannot be used this Battle Phase. Keep it and Called by the Grave live.
            AddExecutor(ExecutorType.GoToBattlePhase, () => Bot.HasAttackingMonster() || Hand(Kaimen));
            AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(Kaimen) && DefaultSpellSet());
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
                return !Field(Summoning);
            return DefaultCheckWhetherBotCanSearch() && Bot.Hand.Count > 0;
        }

        private bool DoraEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Dora, 1))
                return Bot.Deck.Count > 2 && !Field(Chundra);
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
                !Field(Dora) && Enemy.GetMonsterCount() == 0)
                return false;
            return !OwnBattle() || Card.Attacked || Enemy.GetMonsterCount() != 0;
        }

        private bool OpenGate()
        {
            if (!Ready() || Duel.Player != 0 || Duel.CurrentChain.Count != 0)
                return false;
            bool canSummon = Bot.Hand.Any(c => c.IsCode(Paidra, Chundra, Fadra, Genroku, Dora));
            if (!DefaultCheckWhetherBotCanSearch() && !canSummon)
                return false;
            if (OwnBattle())
                return Bot.BattlingMonster == null;
            // Spend only the search in Main Phase if we would otherwise lack a starter.
            if (Duel.Phase != DuelPhase.Main1 || Bot.GetMonsterCount() > 0)
                return false;
            return (!Duel.MainPhase.CanBattlePhase || Bot.Hand.Count > 1) &&
                !Bot.Hand.Any(c => c.IsCode(Paidra, Genroku, Dora, Chundra));
        }

        private bool BreakWall()
        {
            if (!EnemyBoard() || Field(Bident) || Field(Transcendent))
                return false;
            bool stalled = Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() >= 3000 &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
            return (stalled && Hand(Kaimen) || !Bot.HasInExtra(Bident) ||
                DefaultCheckWhetherCardIdIsNegated(Bident)) && Synchro(7, Dora, Chundra, Paidra);
        }

        private bool MainBident()
        {
            if (Field(Bident) || Field(Transcendent) || DefaultCheckWhetherCardIdIsNegated(Bident))
                return false;
            // Dora + Chundra with Paidra left over can establish the battle lock before attacking.
            // Otherwise use the damage-step recruit before converting attackers if possible.
            return (!Duel.MainPhase.CanBattlePhase || Field(Dora) || !ProtectedBy(Chundra)) &&
                Synchro(7, Dora, Chundra, Paidra, Fadra);
        }

        private bool DragonEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return Card.IsCode(Chundra) && !Field(Chundra);
            // Paidra's script uses the generic Synchro description from Formula Synchron.
            bool synchro = Card.IsCode(Paidra)
                ? ActivateDescription == Util.GetStringId(50091196, 1) || ActivateDescription == Util.GetStringId(Paidra, 1)
                : ActivateDescription == Util.GetStringId(Card.Id, 2);
            if (!synchro)
            {
                // With Bident and Paidra on the field, wait for their level 10 Synchro.
                // Reviving just Chundra now would miss Paidra's fresh attack and Quick Effect.
                if (Card.IsCode(Fadra) && OwnBattle() && Field(Bident) && ProtectedBy(Paidra) &&
                    !Field(Transcendent) && !Grave(Paidra) && Bot.HasInExtra(Transcendent))
                    return false;
                if (ActivateDescription == Util.GetStringId(Card.Id, Card.IsCode(Chundra) ? 1 : 0))
                    return true;
                if (ActivateDescription != -1 && ActivateDescription != 0)
                    return false;
                return AI.SelectingEffectYn || !Card.IsCode(Chundra) && Duel.LastSummonedCards.Contains(Card) ||
                    !Card.IsCode(Paidra) && (Duel.Phase == DuelPhase.Damage || Duel.Phase == DuelPhase.DamageCal);
            }

            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            if (Duel.Player == 1)
                return !Field(Transcendent) && Enemy.BattlingMonster != null;
            if (Card.IsCode(Chundra) && Field(Bident) && (ProtectedBy(Paidra) || ProtectedBy(Fadra)))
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
            if (ProtectedBy(Fadra) && ProtectedBy(Paidra))
                return true;
            // Chundra can summon the missing battle protection at the start of the Damage Step.
            return ProtectedBy(Chundra) && !chundraRecruited && Bot.HasInDeck(Fadra) &&
                (ProtectedBy(Paidra) || Enemy.GetFaceupMonsters().Any(c => c.IsDefense() ||
                    c.Attack - attacker.Attack < Bot.LifePoints));
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null && card.IsCode(Transcendent) && card.Location == CardLocation.Grave)
                transcendentRevived = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Chundra) &&
                link.ActivateDescription == Util.GetStringId(Chundra, 1))
                chundraRecruited = true; // once per turn even if negated
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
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
                .Where(c => ProtectedBy(Paidra) || c.IsDefense() || c.Attack - attacker.Attack < Bot.LifePoints)
                .OrderBy(c => c.IsDefense() ? 0 : c.Attack).FirstOrDefault();
            return target == null ? null : AI.Attack(attacker, target);
        }

        private bool DragionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.CurrentChain.Count == 0 && (OwnBattle() || EnemyBoard());
            if (Card.IsCode(Transcendent))
                return Duel.Player == 0 && (Enemy.GetMonsters().Any(c => c.IsDefense()) ||
                    Bot.GetMonsters().Any(c => c.IsDefense()));
            return true;
        }

        private bool Fuel(ClientCard c)
        {
            if (c.Controller != 0)
                return false;
            if (c.IsCode(Summoning))
                return OwnBattle() || Hand(Summoning) || DefaultCheckWhetherCardIdIsNegated(Summoning);
            if (c.IsCode(Transcendent) && transcendentRevived)
                return false;
            return c.Location == CardLocation.MonsterZone &&
                c.IsCode(Paidra, Fadra, Dora, Genroku, Chundra, Transcendent) && (c.Attacked || !c.IsAttack());
        }

        private int[] StarterOrder(bool summon)
        {
            if (!Field(Paidra) && !Field(Chundra))
            {
                if (OwnBattle() && !Field(Genroku) && !Hand(Paidra))
                    return new[] { Chundra, Paidra, Genroku, Fadra };
                if (!summon && Hand(Paidra) && !Hand(Chundra))
                    return new[] { Chundra, Genroku, Fadra, Paidra };
                return new[] { Paidra, Chundra, Genroku, Fadra };
            }
            if (!Field(Chundra) && (summon || !Hand(Chundra)))
                return new[] { Chundra, Genroku, Fadra, Paidra };
            if (!Field(Paidra) && (summon || !Hand(Paidra)))
                return new[] { Paidra, Genroku, Fadra, Chundra };
            if (!summon && !OwnBattle())
                return new[] { Genroku, Fadra, Paidra, Chundra };
            return new[] { Fadra, Genroku, Paidra, Chundra };
        }

        private int DiscardCost(ClientCard c)
        {
            if (Bot.Hand.Count(h => h.Id == c.Id) > 1 || c.IsCode(Summoning, 73628505))
                return 0;
            if (c.IsCode(_CardId.LightningStorm, _CardId.Raigeki, _CardId.HarpiesFeatherDuster, Dora))
                return 1;
            if (c.IsCode(Fadra) || Field(c.Id))
                return 2;
            if (c.IsCode(Paidra, Chundra, Genroku, Kaimen))
                return 5;
            return 3;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (source == Paidra || source == Chundra || source == Fadra)
            {
                if (zone == CardLocation.Extra)
                {
                    if (Field(Bident))
                        return Prefer(cards, min, max, Field(Transcendent) ? Trident : Transcendent, Trident, Bident);
                    if (DefaultCheckWhetherCardIdIsNegated(Bident) && EnemyBoard())
                        return Prefer(cards, min, max, Kuibelt, Meteorburst, Bident);
                    return Prefer(cards, min, max, Bident, Transcendent, Trident, Kuibelt, Meteorburst);
                }
                if (zone == CardLocation.MonsterZone && hint == HintMsg.SynchroMaterial)
                    return OnSelectSynchroMaterial(cards, new List<ClientCard>(), 0, min, max);
                if (source == Paidra && zone == CardLocation.Deck)
                {
                    bool fieldFirst = Duel.Phase == DuelPhase.Main1 && !Field(Summoning) &&
                        !Hand(Summoning) && Bot.Hand.Count > 0;
                    return Prefer(cards, min, max, fieldFirst ? Summoning : Kaimen, Summoning, Kaimen);
                }
                if (source == Chundra && zone == CardLocation.Deck)
                {
                    bool protect = !ProtectedBy(Fadra) && Bot.BattlingMonster != null &&
                        Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack() &&
                        Enemy.BattlingMonster.Attack >= Bot.BattlingMonster.Attack;
                    return Prefer(cards, min, max, Field(Paidra) || protect ? Fadra : Paidra, Paidra, Fadra, Genroku);
                }
                if (source == Fadra && zone == CardLocation.Grave)
                    return Prefer(cards, min, max, Field(Bident) || Field(Transcendent) || Field(Chundra) ?
                        Paidra : Chundra, Paidra, Chundra, Genroku, Dora);
            }
            if (source == 73628505) // Terraforming
                return Prefer(cards, min, max, Summoning);
            if (source == Summoning)
            {
                if (zone == CardLocation.Hand)
                    return cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(min, 1)).ToList();
                if (zone == CardLocation.MonsterZone)
                    return Prefer(cards, min, max, Trident, Transcendent, Bident, Kuibelt, Meteorburst);
                if (zone == CardLocation.Deck)
                    return Prefer(cards, min, max, StarterOrder(false));
            }
            if (source == Dora)
                return Prefer(cards, min, max, Genroku, Chundra, Paidra, Fadra);
            if (source == Genroku && !Field(Paidra) && !Field(Chundra))
                return Prefer(cards, min, max, Paidra, Chundra, Fadra);
            if (source == Kaimen || source == Genroku)
                return Prefer(cards, min, max, StarterOrder(zone == CardLocation.Hand || source == Genroku));
            if (source == Bident && zone == CardLocation.Grave)
                return Prefer(cards, min, max, Field(Paidra) && !Field(Chundra) ? Chundra : Paidra,
                    Fadra, Paidra, Chundra, Dora);
            if (source == Bident || source == Transcendent || source == Kuibelt)
                return Threat(cards, min, max);
            if (source == Trident)
            {
                List<ClientCard> targets = cards.Where(Fuel).Distinct().OrderByDescending(c => c.IsCode(Summoning))
                    .ThenByDescending(c => c.IsCode(Transcendent)).Take(max).ToList();
                return targets.Count >= min && targets.Count > 0 ? targets : null;
            }
            return null;
        }

        public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
            IList<ClientCard> mandatoryCards, int sum, int min, int max)
        {
            ChainInfo link = RouteLink();
            if (link == null || !link.IsActivateCode(Chundra, Paidra, Fadra))
                return null;
            return Prefer(cards, min, max, Field(Bident) ? Bident : Chundra, Paidra, Dora, Fadra, Chundra);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Paidra))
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
            if (desc == Util.GetStringId(Kaimen, 1))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(Kaimen, 2))
                return OwnBattle();
            if (desc == Util.GetStringId(Genroku, 2))
                return !Field(Chundra) && (Field(Paidra) || Field(Dora) || Field(Fadra));
            if (desc == Util.GetStringId(Bident, 2))
                return Enemy.GetSpellCount() > 0;
            if (desc == Util.GetStringId(Transcendent, 3))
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
