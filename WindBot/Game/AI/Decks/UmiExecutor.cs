using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // First Penguin can also reveal Brionac, find Kairyu-Shin and supply its tribute.
    [Deck("Umi", "AI_Umi")]
    public class UmiExecutor : RouteExecutor
    {
        private const int Umi = 22702055;
        private const int Ocean = 295517;
        private const int SeaStealthII = 58203736;
        private const int StealthAttack = 19089195;
        private const int Reef = 95602345;
        private const int Sonar = 22819092;
        private const int Tachyon = 7477101;
        private const int Kairyu = 23931679;
        private const int Jellyfish = 95824983;
        private const int Penguin = 12975671;
        private const int Atlantis = 43797906;
        private const int Whale = 96546575;
        private const int Kraken = 69436288;
        private const int Gagagigo = 43793530;
        private const int Raiho = 81275309;
        private const int Brionac = 50321796;
        private const int Ark = 48739166;
        private const int DarkArk = 12744567;

        private ClientCard _temporaryMonster;

        public UmiExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Jellyfish, UseJellyfish);
            AddExecutor(ExecutorType.Activate, Whale, UseWhale);
            AddExecutor(ExecutorType.Activate, StealthAttack, UseStealthAttack);
            AddExecutor(ExecutorType.Activate, Reef, UseReef);
            AddExecutor(ExecutorType.Activate, Kraken, UseKraken);

            AddExecutor(ExecutorType.Activate, Atlantis, () => !Field(Ocean) && !Hand(Ocean) && Searchable(Ocean) && Ready());
            AddExecutor(ExecutorType.Activate, Ocean, () => !Field(Ocean) && Ready());
            AddExecutor(ExecutorType.Activate, SeaStealthII, UseSeaStealthII);
            AddExecutor(ExecutorType.SpSummon, Penguin, StartPenguin);
            AddExecutor(ExecutorType.Activate, Sonar, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Penguin, SearchWithPenguin);
            AddExecutor(ExecutorType.Activate, Kairyu, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Tachyon, SearchWithTachyon);

            AddExecutor(ExecutorType.Summon, Jellyfish, () => Hand(Kairyu) && !Active(Kairyu) && CanSendUmi());
            AddExecutor(ExecutorType.Summon, Kairyu, () => !Active(Kairyu) || TributeFree());
            AddExecutor(ExecutorType.Summon, Jellyfish, () => !Active(Jellyfish) || HasUmi());
            AddExecutor(ExecutorType.Summon, Whale, () => HasUmi() && SpareTributes());
            AddExecutor(ExecutorType.Summon, Raiho, SpareTributes);
            AddExecutor(ExecutorType.Summon, Gagagigo, () => TributeFree() || SpareTributes());
            AddExecutor(ExecutorType.Summon, Atlantis, () => Field(Ocean) || !Searchable(Ocean));
            AddExecutor(ExecutorType.Summon, Kraken, () => !HasUmi() || Bot.GetMonsterCount() == 0);

            // The 101s and Brionac are primarily reveals. Spend spare bodies only for removal.
            AddExecutor(ExecutorType.SpSummon, Ark, SummonNumber);
            AddExecutor(ExecutorType.Activate, Ark, () => Ready() && (AI.SelectingEffectYn || Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.SpSummon, DarkArk, SummonNumber);
            AddExecutor(ExecutorType.Activate, DarkArk, () => Ready() &&
                (Card.Location == CardLocation.Grave ? Grave(Ark) : Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.SpSummon, Brionac, SummonBrionac);
            AddExecutor(ExecutorType.Activate, Brionac, DefaultBrionacEffect);
            AddExecutor(ExecutorType.Repos, Reposition);
            AddExecutor(ExecutorType.SpellSet, StealthAttack, () => !Bot.HasInSpellZone(StealthAttack) && DefaultSpellSet());
            // Reef can pay with Sea Stealth II and immediately free a backrow slot.
            AddExecutor(ExecutorType.SpellSet, Reef, () => DefaultSpellSet() ||
                (Bot.GetSpellCountWithoutField() == 4 && Field(SeaStealthII) && Field(StealthAttack)));
            AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(StealthAttack, Reef) && DefaultSpellSet());
        }

        // A short route is recalculated at each offer. A negated search cannot
        // contribute its intended target, and a paid Ocean cost stays in the GY.
        private bool Active(int id)
        {
            return Bot.HasInMonstersZone(id, notDisabled: true, faceUp: true);
        }

        private static bool IsUmi(ClientCard card)
        {
            return card.IsFaceup() && (card.CurrentCode == Umi ||
                (card.IsCode(SeaStealthII) && !card.IsDisabled()));
        }

        private bool HasUmi()
        {
            return Bot.GetSpells().Any(IsUmi) || Enemy.GetSpells().Any(IsUmi);
        }

        private bool CanSendUmi()
        {
            // Keep the only live Umi. Sea Stealth II has its printed name in the Deck and hand.
            return Bot.HasInDeck(Ocean) || Hand(Ocean) || Bot.GetSpells().Count(IsUmi) > 1;
        }

        private bool CanRestore()
        {
            return Grave(Ocean) || Grave(SeaStealthII) || Hand(Ocean);
        }

        // Model the available normal-summon routes before spending Penguin's discard.
        // Recreate this snapshot for every offer, including after a failed Sonar.
        private sealed class Opening
        {
            private readonly bool _haveDragon;
            private readonly bool _canDeploy;
            private readonly bool _canSearch;

            public Opening(bool dragon, bool ocean, bool jellyfish, bool fodder, bool search)
            {
                _haveDragon = dragon;
                _canDeploy = ocean || jellyfish || fodder;
                _canSearch = search;
            }

            public bool NeedPenguin(bool canDiscard)
            {
                if (_haveDragon || _canSearch)
                    return !_canDeploy;
                return canDiscard;
            }
        }

        private bool StartPenguin()
        {
            if (Active(Kairyu))
                return false;
            bool sonar = Hand(Sonar) && Searchable(Kairyu);
            var opening = new Opening(Hand(Kairyu), Field(Ocean), Hand(Jellyfish) && CanSendUmi(),
                sonar && HasUmi() && Bot.HasInDeck(Gagagigo), sonar);
            return opening.NeedPenguin(Bot.Hand.Count > 1 && Bot.HasInExtra(Brionac) && Searchable(Kairyu));
        }

        private bool SearchWithPenguin()
        {
            return Ready() && !Hand(Kairyu) && !Active(Kairyu) && Searchable(Kairyu)
                && Bot.Hand.Count > 0 && Bot.HasInExtra(Brionac);
        }

        private bool SearchWithTachyon()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch())
                return false;
            // The top-deck payment is compulsory. Preserve the only other half of a two-card hand.
            if (!Bot.Hand.Any(c => c != Card && KeepValue(c) < 80))
                return false;
            if (!Hand(Kairyu) && !Active(Kairyu))
                return Bot.HasInExtra(DarkArk) && Bot.HasInDeck(Kairyu);
            return Bot.HasInExtra(Ark) && ((!Hand(Jellyfish) && !Active(Jellyfish) && Bot.HasInDeck(Jellyfish))
                || (!HasUmi() && Bot.HasInDeck(Atlantis) && Bot.HasInDeck(Ocean)));
        }

        private bool UseJellyfish()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Jellyfish, 1) || (ActivateDescription == -1 && Respond()))
                return Respond() && HasUmi();
            if (Duel.CurrentChain.Count != 0 || !CanSendUmi())
                return false;
            if (!Active(Kairyu) && !Hand(Kairyu) && Searchable(Kairyu)
                && Duel.MainPhase.ActivableCards.Any(c => c.IsCode(Sonar, Tachyon)))
                return false;
            return Hand(Kairyu) || Hand(Whale) || Hand(Raiho) || Hand(Gagagigo)
                || (Hand(Atlantis) && HasUmi()) || (Hand(Jellyfish) && Duel.Turn > 1);
        }

        private bool UseSeaStealthII()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(SeaStealthII);
            if (Duel.Phase != DuelPhase.BattleStart)
                return false;
            return Bot.Graveyard.Any(c => c.IsCode(Kairyu, Whale, Jellyfish, Kraken, Gagagigo))
                || Hand(Whale) || Field(StealthAttack) || (Duel.Player == 1 && Bot.UnderAttack);
        }

        private bool UseStealthAttack()
        {
            if (!Ready())
                return false;
            if (Card.IsFacedown() || Card.Location == CardLocation.Hand)
                return (!Field(StealthAttack) && HasUmi()) || (!Field(Ocean) && CanRestore());
            if (ActivateDescription == Util.GetStringId(StealthAttack, 2))
                return true; // Mandatory start-of-Damage-Step destruction.
            if (!HasUmi())
                return false;
            // The core can advance directly from BattleStart to Main2. Protect the
            // temporary body on a real battle prompt, before its end-of-battle destruction.
            if (SaveRevival() || SaveDefender())
                return true;
            return Respond() && (Bot.GetFaceupMonsters().Any(c => c.HasAttribute(CardAttribute.Water)
                && DefaultOnBecomeTarget(c)) || Bot.GetSpells().Any(c => c.IsFaceup() && DefaultOnBecomeTarget(c)));
        }

        private bool SaveRevival()
        {
            if (_temporaryMonster == null || !_temporaryMonster.IsFaceup() ||
                Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle)
                return false;
            if (Duel.Player == 0 || Duel.Phase == DuelPhase.Battle || Enemy.GetMonsterCount() == 0)
                return true;
            // Never remove our only blocker or switch off the Dragon lock before an attack.
            return Bot.GetMonsterCount() > 1 && !_temporaryMonster.IsCode(Kairyu);
        }

        private bool SaveDefender()
        {
            ClientCard defender = Bot.BattlingMonster;
            ClientCard attacker = Enemy.BattlingMonster;
            if (!Bot.UnderAttack || Duel.Player != 1 || defender == null || attacker == null ||
                !defender.IsFaceup() || !defender.HasAttribute(CardAttribute.Water) || StealthBattle(defender))
                return false;
            int power = attacker.GetAttackPower();
            if (Bot.GetMonsterCount() <= 1 && Bot.LifePoints <= power)
                return false;
            return power > defender.GetDefensePower() || (defender.IsAttack() && power == defender.Attack && power > 0);
        }

        private bool UseReef()
        {
            if (!Ready())
                return false;
            var waters = Bot.GetSpells().Where(IsUmi).ToList();
            if (waters.Count == 0)
                return false;
            // Chain to the trap activation, never its temporary banish. Reef resolves
            // first, then Stealth Attack can activate the Umi just sent as cost.
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(StealthAttack))
                return link.ActivateDescription == 0;
            if (waters.Any(DefaultOnBecomeTarget))
                return true;
            if (waters.Count >= 2)
                return !Active(Kairyu) || !Active(Jellyfish) || Duel.Phase == DuelPhase.End;
            return Duel.Player == 1 && Duel.Phase == DuelPhase.End &&
                (!Active(Kairyu) || Hand(Ocean) || Hand(SeaStealthII));
        }

        private bool UseKraken()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Duel.Player == 1 && Enemy.BattlingMonster != null;
            return HasUmi() && Enemy.GetMonsterCount() > 0 && Bot.GetFaceupMonsters().Any(c =>
                c.HasAttribute(CardAttribute.Water) && !c.IsCode(Kraken) && (DefaultOnBecomeTarget(c)
                    || c == _temporaryMonster || c.IsCode(Penguin, Atlantis, Gagagigo) || c.IsDisabled()));
        }

        private bool UseWhale()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || ActivateDescription == Util.GetStringId(Whale, 2))
                return Grave(Raiho) || Bot.HasInDeck(Raiho);
            if (Duel.Player == 1)
                return Enemy.GetFaceupMonsters().Count > 0;
            return HasUmi() && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() != 0;
        }

        private bool TributeFree()
        {
            return Card.Level > 0 ? Card.Level <= 4 : Field(Ocean);
        }

        private bool Spare(ClientCard monster)
        {
            return monster.IsDisabled() || monster.IsCode(Penguin, Atlantis, Gagagigo, Kraken)
                || (monster.IsCode(Jellyfish) && !HasUmi());
        }

        private bool SpareTributes()
        {
            int level = Card.Level > 0 ? Card.Level : Card.Data.Level - (Field(Ocean) ? 1 : 0);
            return Bot.GetMonsters().Count(Spare) >= (level >= 7 ? 2 : 1);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            return AI.FindTributeSelection(cards.OrderByDescending(Spare).ThenBy(c => c.IsCode(Kairyu))
                .ThenBy(c => c.Attack).ToList(), min, max);
        }

        private bool SummonNumber()
        {
            bool dark = Card.IsCode(DarkArk);
            if (!Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && (dark || c.IsAttack()) && !c.IsShouldNotBeTarget()))
                return false;
            // After Ocean leaves, surplus copies of Kairyu-Shin can return to Level 5.
            // Always retain a live copy for the lock and for the next search.
            var faceup = Bot.GetFaceupMonsters();
            var keeper = faceup.FirstOrDefault(c => c.IsCode(Kairyu) && !c.IsDisabled());
            var spare = faceup.Where(c => c != keeper && (Spare(c) || c.IsCode(Kairyu))).ToList();
            var materials = Util.GetXyzMaterials(spare, dark ? 5 : 4, dark ? 3 : 2).FirstOrDefault();
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private bool SummonBrionac()
        {
            if (!EnemyBoard() || Bot.Hand.Count == 0)
                return false;
            var pair = Util.GetSynchroMaterials(Bot.GetFaceupMonsters().Where(Spare).ToList(), 6, 1, 1, false, false)
                .FirstOrDefault();
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        // Lower values are preferred for First Penguin's discard and Seventh Tachyon's top-deck cost.
        private int KeepValue(ClientCard card)
        {
            if (Bot.Hand.Count(c => c.Id == card.Id) > 1 || Field(card.Id))
                return 0;
            if (card.IsCode(Gagagigo, Raiho, Penguin, Tachyon))
                return 10;
            if (card.IsCode(Atlantis) && !HasUmi() && Bot.HasInDeck(Ocean))
                return 90;
            if (card.IsCode(Whale, Kraken, Atlantis))
                return 20;
            if (card.IsCode(Kairyu, Jellyfish, Sonar) || (!HasUmi() && card.IsCode(Ocean, SeaStealthII)))
                return 100;
            return card.IsCode(StealthAttack, Reef) ? 70 : 50;
        }

        private int[] FindMonster()
        {
            if (!Hand(Kairyu) && !Active(Kairyu))
                return new[] { Kairyu, Jellyfish, Kraken, Whale, Atlantis };
            if (!Hand(Jellyfish) && !Active(Jellyfish))
                return new[] { Jellyfish, Atlantis, Kraken, Whale, Kairyu };
            if (!HasUmi())
                return new[] { Atlantis, Kraken, Whale, Jellyfish, Kairyu };
            return new[] { Whale, Kraken, Jellyfish, Kairyu, Atlantis };
        }

        private int[] FindSupport()
        {
            bool haveTrap = Bot.HasInHandOrInSpellZone(StealthAttack);
            if (!HasUmi() && (!CanRestore() || haveTrap || Duel.Turn > 1))
                return new[] { Ocean, SeaStealthII, StealthAttack, Reef };
            if (!haveTrap)
                return new[] { StealthAttack, Ocean, SeaStealthII, Reef };
            if (!Bot.HasInHandOrInSpellZone(Reef))
                return new[] { Reef, SeaStealthII, Ocean, StealthAttack };
            return Field(SeaStealthII) ? new[] { Ocean, Reef, StealthAttack, SeaStealthII }
                : new[] { SeaStealthII, Ocean, Reef, StealthAttack };
        }

        private int Reinforcement(ClientCard card)
        {
            if (card.IsCode(Kairyu) && !Active(Kairyu)) return 0;
            if (card.IsCode(Jellyfish) && !Active(Jellyfish)) return 1;
            if (card.IsCode(Whale) && !Active(Whale)) return 2;
            if (card.IsCode(Kraken) && !Active(Kraken)) return 3;
            return card.IsCode(Gagagigo) ? 5 : 4;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || min > max)
                return null;
            var own = cards.Where(c => c.Controller == 0).Distinct().ToList();
            if (source == Reef && hint == HintMsg.SpSummon)
            {
                // SelectSubGroup may offer one pick per packet, including a finishable second pick.
                var picks = own.OrderBy(Reinforcement).ThenBy(c => c.Location != CardLocation.Deck)
                    .GroupBy(c => c.CurrentCode).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
                return picks.Count >= Math.Max(1, min) ? picks : null;
            }
            if (min > 1)
                return null;
            if (source == Kairyu && hint == HintMsg.AddToHand)
                return Prefer(own, min, max, FindSupport());
            if ((source == Sonar || source == Tachyon || source == Penguin) && hint == HintMsg.AddToHand)
                return Prefer(own, min, max, FindMonster());
            if (source == Sonar && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, Gagagigo);
            if (source == Penguin && hint == HintMsg.Confirm)
                return Prefer(own, min, max, Brionac);
            if (source == Tachyon && hint == HintMsg.Confirm)
                return !Hand(Kairyu) && !Active(Kairyu) ? Prefer(own, min, max, DarkArk, Ark)
                    : Prefer(own, min, max, Ark, DarkArk);
            if ((source == Penguin && (hint == HintMsg.Discard || own.All(c => c.Location == CardLocation.Hand)))
                || (source == Tachyon && hint == HintMsg.ToDeck))
                return own.Count == 0 ? null : own.OrderBy(KeepValue).Take(1).ToList();
            if ((source == Jellyfish || source == Reef) && hint == HintMsg.ToGrave)
                return own.Count == 0 ? null : own.OrderBy(c => c.Location != CardLocation.Deck)
                    .ThenBy(c => c.Location != CardLocation.Hand).ThenByDescending(DefaultOnBecomeTarget)
                    .ThenByDescending(c => c.IsCode(SeaStealthII)).Take(1).ToList();
            if (source == Jellyfish && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, Active(Kairyu) ? Whale : Kairyu, Whale, Raiho, Gagagigo, Kairyu, Atlantis, Jellyfish);
            if (source == StealthAttack && hint == HintMsg.ToField)
                return own.Count == 0 ? null : own.OrderByDescending(c => c.IsCode(Ocean) != Field(Ocean))
                    .ThenByDescending(c => c.Location == CardLocation.Grave).Take(1).ToList();
            if (source == StealthAttack && hint == HintMsg.Remove && SaveDefender() && own.Contains(Bot.BattlingMonster))
                return new[] { Bot.BattlingMonster };
            if ((source == StealthAttack && hint == HintMsg.Remove) || (source == Kraken && hint == HintMsg.ReturnToHand))
                return own.Count == 0 ? null : own.OrderByDescending(DefaultOnBecomeTarget)
                    .ThenByDescending(c => c == _temporaryMonster).ThenByDescending(Spare)
                    .ThenBy(c => c.IsCode(Kairyu)).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == SeaStealthII && hint == HintMsg.SpSummon)
                return own.Count == 0 ? null : own.OrderBy(c => c.Location != CardLocation.Grave)
                    .ThenBy(Reinforcement).Take(1).ToList();
            if (source == Whale && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, Raiho);
            if (((source == Whale || source == Kraken) && hint == HintMsg.Destroy)
                || ((source == Ark || source == DarkArk) && hint == HintMsg.XyzMaterial))
                return Threat(cards, min, max);
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(StealthAttack) && desc == Util.GetStringId(StealthAttack, 0))
                    return !Field(Ocean) || (Grave(SeaStealthII) && !Field(SeaStealthII));
                if (link.IsActivateCode(Penguin) && desc == Util.GetStringId(Penguin, 2))
                    return !Hand(Kraken);
                if ((link.IsActivateCode(Sonar) && desc == Util.GetStringId(Sonar, 0))
                    || (link.IsActivateCode(Reef) && desc == Util.GetStringId(Reef, 0))
                    || (link.IsActivateCode(Jellyfish) && desc == Util.GetStringId(Jellyfish, 2)))
                    return true;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Whale) && options.Contains(1152))
                return options.IndexOf(1152); // Special Summon Raiho instead of taking it into the hand.
            return base.OnSelectOption(options);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == _temporaryMonster)
                _temporaryMonster = null;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(SeaStealthII)
                && currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone
                && (previousLocation == (int)CardLocation.Hand || previousLocation == (int)CardLocation.Grave))
                _temporaryMonster = card;
        }

        public override void OnNewTurn()
        {
            _temporaryMonster = null;
            base.OnNewTurn();
        }

        private bool StealthBattle(ClientCard monster)
        {
            // The script checks printed Level, including Kairyu-Shin reduced to Level 4 by Ocean.
            return monster.Data != null && monster.Data.Level >= 5 && monster.HasAttribute(CardAttribute.Water)
                && Bot.HasInSpellZone(StealthAttack, notDisabled: true, faceUp: true) && HasUmi();
        }

        private bool Reposition()
        {
            if (Card.IsFaceup() && (StealthBattle(Card) || (Active(Whale) && HasUmi() && Duel.Phase == DuelPhase.Main1)))
                return Card.IsDefense() && Card.Attack > 0;
            return DefaultMonsterRepos();
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (!base.OnPreBattleBetween(attacker, defender))
                return false;
            if (StealthBattle(attacker) && !defender.IsMonsterHasPreventActivationEffectInBattle()
                && !defender.IsMonsterInvincible())
                attacker.RealPower = Math.Max(attacker.RealPower, defender.RealPower + 1);
            return true;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.CanDirectAttack && attacker.HasAttribute(CardAttribute.Water))
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (positions.Contains(CardPosition.FaceUpDefence) && (cardId == Penguin ||
                ((cardId == Jellyfish || cardId == Raiho || cardId == Kraken) && (Duel.Player == 1 || Duel.Turn == 1))))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
