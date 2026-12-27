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
        public static class CardId
        {
            // Monsters
            public const int Penguin = 12975671; // First Penguin
            public const int Jellyfish = 95824983; // Electric Jellyfish
            public const int Kairyu = 23931679; // Ocean Dragon Lord - Kairyu-Shin
            public const int Atlantis = 43797906; // Warrior of Atlantis
            public const int Kraken = 69436288; // Doom Kraken
            public const int Whale = 96546575; // Mega Fortress Whale
            public const int Gagagigo = 43793530; // Giga Gagagigo
            public const int Raiho = 81275309; // General Raiho of the Ice Barrier
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Ocean = 295517; // A Legendary Ocean
            public const int SeaStealthII = 58203736; // Sea Stealth II
            public const int Sonar = 22819092; // Fish Sonar
            public const int Tachyon = 7477101; // Seventh Tachyon
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Terraforming = 73628505; // Terraforming

            // Trap Cards
            public const int StealthAttack = 19089195; // Sea Stealth Attack
            public const int Reef = 95602345; // Kairyu-Shin's Dark Reef
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Brionac = 50321796; // Brionac, Dragon of the Ice Barrier
            public const int Ark = 48739166; // Number 101: Silent Honor ARK
            public const int DarkArk = 12744567; // Number C101: Silent Honor DARK

            // Other card references
            public const int Umi = 22702055; // Umi
        }

        private ClientCard _temporaryMonster;

        public UmiExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Jellyfish, UseJellyfish);
            AddExecutor(ExecutorType.Activate, CardId.Whale, UseWhale);
            AddExecutor(ExecutorType.Activate, CardId.StealthAttack, UseStealthAttack);
            AddExecutor(ExecutorType.Activate, CardId.Reef, UseReef);
            AddExecutor(ExecutorType.Activate, CardId.Kraken, UseKraken);

            AddExecutor(ExecutorType.Activate, CardId.Atlantis, () => !Field(CardId.Ocean) && !Hand(CardId.Ocean) && Searchable(CardId.Ocean) && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Ocean, () => !Field(CardId.Ocean) && Ready());
            AddExecutor(ExecutorType.Activate, CardId.SeaStealthII, UseSeaStealthII);
            AddExecutor(ExecutorType.SpSummon, CardId.Penguin, StartPenguin);
            AddExecutor(ExecutorType.Activate, CardId.Sonar, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Penguin, SearchWithPenguin);
            AddExecutor(ExecutorType.Activate, CardId.Kairyu, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Tachyon, SearchWithTachyon);

            AddExecutor(ExecutorType.Summon, CardId.Jellyfish, () => Hand(CardId.Kairyu) && !Active(CardId.Kairyu) && CanSendUmi());
            AddExecutor(ExecutorType.Summon, CardId.Kairyu, () => !Active(CardId.Kairyu) || TributeFree());
            AddExecutor(ExecutorType.Summon, CardId.Jellyfish, () => !Active(CardId.Jellyfish) || HasUmi());
            AddExecutor(ExecutorType.Summon, CardId.Whale, () => HasUmi() && SpareTributes());
            AddExecutor(ExecutorType.Summon, CardId.Raiho, SpareTributes);
            AddExecutor(ExecutorType.Summon, CardId.Gagagigo, () => TributeFree() || SpareTributes());
            AddExecutor(ExecutorType.Summon, CardId.Atlantis, () => Field(CardId.Ocean) || !Searchable(CardId.Ocean));
            AddExecutor(ExecutorType.Summon, CardId.Kraken, () => !HasUmi() || Bot.GetMonsterCount() == 0);

            // The 101s and Brionac are primarily reveals. Spend spare bodies only for removal.
            AddExecutor(ExecutorType.SpSummon, CardId.Ark, SummonNumber);
            AddExecutor(ExecutorType.Activate, CardId.Ark, () => Ready() && (AI.SelectingEffectYn || Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.SpSummon, CardId.DarkArk, SummonNumber);
            AddExecutor(ExecutorType.Activate, CardId.DarkArk, () => Ready() &&
                (Card.Location == CardLocation.Grave ? Grave(CardId.Ark) : Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.SpSummon, CardId.Brionac, SummonBrionac);
            AddExecutor(ExecutorType.Activate, CardId.Brionac, DefaultBrionacEffect);
            AddExecutor(ExecutorType.Repos, Reposition);
            AddExecutor(ExecutorType.SpellSet, CardId.StealthAttack, () => !Bot.HasInSpellZone(CardId.StealthAttack) && DefaultSpellSet());
            // Reef can pay with Sea Stealth II and immediately free a backrow slot.
            AddExecutor(ExecutorType.SpellSet, CardId.Reef, () => DefaultSpellSet() ||
                (Bot.GetSpellCountWithoutField() == 4 && Field(CardId.SeaStealthII) && Field(CardId.StealthAttack)));
            AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(CardId.StealthAttack, CardId.Reef) && DefaultSpellSet());
        }

        // A short route is recalculated at each offer. A negated search cannot
        // contribute its intended target, and a paid Ocean cost stays in the GY.
        private bool Active(int id)
        {
            return Bot.HasInMonstersZone(id, notDisabled: true, faceUp: true);
        }

        private static bool IsUmi(ClientCard card)
        {
            return card.IsFaceup() && (card.CurrentCode == CardId.Umi ||
                (card.IsCode(CardId.SeaStealthII) && !card.IsDisabled()));
        }

        private bool HasUmi()
        {
            return Bot.GetSpells().Any(IsUmi) || Enemy.GetSpells().Any(IsUmi);
        }

        private bool CanSendUmi()
        {
            // Keep the only live Umi. Sea Stealth II has its printed name in the Deck and hand.
            return Bot.HasInDeck(CardId.Ocean) || Hand(CardId.Ocean) || Bot.GetSpells().Count(IsUmi) > 1;
        }

        private bool CanRestore()
        {
            return Grave(CardId.Ocean) || Grave(CardId.SeaStealthII) || Hand(CardId.Ocean);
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
            if (Active(CardId.Kairyu))
                return false;
            bool sonar = Hand(CardId.Sonar) && Searchable(CardId.Kairyu);
            var opening = new Opening(Hand(CardId.Kairyu), Field(CardId.Ocean), Hand(CardId.Jellyfish) && CanSendUmi(),
                sonar && HasUmi() && Bot.HasInDeck(CardId.Gagagigo), sonar);
            return opening.NeedPenguin(Bot.Hand.Count > 1 && Bot.HasInExtra(CardId.Brionac) && Searchable(CardId.Kairyu));
        }

        private bool SearchWithPenguin()
        {
            return Ready() && !Hand(CardId.Kairyu) && !Active(CardId.Kairyu) && Searchable(CardId.Kairyu)
                && Bot.Hand.Count > 0 && Bot.HasInExtra(CardId.Brionac);
        }

        private bool SearchWithTachyon()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch())
                return false;
            // The top-deck payment is compulsory. Preserve the only other half of a two-card hand.
            if (!Bot.Hand.Any(c => c != Card && KeepValue(c) < 80))
                return false;
            if (!Hand(CardId.Kairyu) && !Active(CardId.Kairyu))
                return Bot.HasInExtra(CardId.DarkArk) && Bot.HasInDeck(CardId.Kairyu);
            return Bot.HasInExtra(CardId.Ark) && ((!Hand(CardId.Jellyfish) && !Active(CardId.Jellyfish) && Bot.HasInDeck(CardId.Jellyfish))
                || (!HasUmi() && Bot.HasInDeck(CardId.Atlantis) && Bot.HasInDeck(CardId.Ocean)));
        }

        private bool UseJellyfish()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Jellyfish, 1) || (ActivateDescription == -1 && Respond()))
                return Respond() && HasUmi();
            if (Duel.CurrentChain.Count != 0 || !CanSendUmi())
                return false;
            if (!Active(CardId.Kairyu) && !Hand(CardId.Kairyu) && Searchable(CardId.Kairyu)
                && Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.Sonar, CardId.Tachyon)))
                return false;
            return Hand(CardId.Kairyu) || Hand(CardId.Whale) || Hand(CardId.Raiho) || Hand(CardId.Gagagigo)
                || (Hand(CardId.Atlantis) && HasUmi()) || (Hand(CardId.Jellyfish) && Duel.Turn > 1);
        }

        private bool UseSeaStealthII()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.SeaStealthII);
            if (Duel.Phase != DuelPhase.BattleStart)
                return false;
            return Bot.Graveyard.Any(c => c.IsCode(CardId.Kairyu, CardId.Whale, CardId.Jellyfish, CardId.Kraken, CardId.Gagagigo))
                || Hand(CardId.Whale) || Field(CardId.StealthAttack) || (Duel.Player == 1 && Bot.UnderAttack);
        }

        private bool UseStealthAttack()
        {
            if (!Ready())
                return false;
            if (Card.IsFacedown() || Card.Location == CardLocation.Hand)
                return (!Field(CardId.StealthAttack) && HasUmi()) || (!Field(CardId.Ocean) && CanRestore());
            if (ActivateDescription == Util.GetStringId(CardId.StealthAttack, 2))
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
            return Bot.GetMonsterCount() > 1 && !_temporaryMonster.IsCode(CardId.Kairyu);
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
            if (link != null && link.IsActivateCode(CardId.StealthAttack))
                return link.ActivateDescription == 0;
            if (waters.Any(DefaultOnBecomeTarget))
                return true;
            if (waters.Count >= 2)
                return !Active(CardId.Kairyu) || !Active(CardId.Jellyfish) || Duel.Phase == DuelPhase.End;
            return Duel.Player == 1 && Duel.Phase == DuelPhase.End &&
                (!Active(CardId.Kairyu) || Hand(CardId.Ocean) || Hand(CardId.SeaStealthII));
        }

        private bool UseKraken()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Duel.Player == 1 && Enemy.BattlingMonster != null;
            return HasUmi() && Enemy.GetMonsterCount() > 0 && Bot.GetFaceupMonsters().Any(c =>
                c.HasAttribute(CardAttribute.Water) && !c.IsCode(CardId.Kraken) && (DefaultOnBecomeTarget(c)
                    || c == _temporaryMonster || c.IsCode(CardId.Penguin, CardId.Atlantis, CardId.Gagagigo) || c.IsDisabled()));
        }

        private bool UseWhale()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || ActivateDescription == Util.GetStringId(CardId.Whale, 2))
                return Grave(CardId.Raiho) || Bot.HasInDeck(CardId.Raiho);
            if (Duel.Player == 1)
                return Enemy.GetFaceupMonsters().Count > 0;
            return HasUmi() && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() != 0;
        }

        private bool TributeFree()
        {
            return Card.Level > 0 ? Card.Level <= 4 : Field(CardId.Ocean);
        }

        private bool Spare(ClientCard monster)
        {
            return monster.IsDisabled() || monster.IsCode(CardId.Penguin, CardId.Atlantis, CardId.Gagagigo, CardId.Kraken)
                || (monster.IsCode(CardId.Jellyfish) && !HasUmi());
        }

        private bool SpareTributes()
        {
            int level = Card.Level > 0 ? Card.Level : Card.Data.Level - (Field(CardId.Ocean) ? 1 : 0);
            return Bot.GetMonsters().Count(Spare) >= (level >= 7 ? 2 : 1);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            return AI.FindTributeSelection(cards.OrderByDescending(Spare).ThenBy(c => c.IsCode(CardId.Kairyu))
                .ThenBy(c => c.Attack).ToList(), min, max);
        }

        private bool SummonNumber()
        {
            bool dark = Card.IsCode(CardId.DarkArk);
            if (!Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && (dark || c.IsAttack()) && !c.IsShouldNotBeTarget()))
                return false;
            // After Ocean leaves, surplus copies of Kairyu-Shin can return to Level 5.
            // Always retain a live copy for the lock and for the next search.
            var faceup = Bot.GetFaceupMonsters();
            var keeper = faceup.FirstOrDefault(c => c.IsCode(CardId.Kairyu) && !c.IsDisabled());
            var spare = faceup.Where(c => c != keeper && (Spare(c) || c.IsCode(CardId.Kairyu))).ToList();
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
            if (card.IsCode(CardId.Gagagigo, CardId.Raiho, CardId.Penguin, CardId.Tachyon))
                return 10;
            if (card.IsCode(CardId.Atlantis) && !HasUmi() && Bot.HasInDeck(CardId.Ocean))
                return 90;
            if (card.IsCode(CardId.Whale, CardId.Kraken, CardId.Atlantis))
                return 20;
            if (card.IsCode(CardId.Kairyu, CardId.Jellyfish, CardId.Sonar) || (!HasUmi() && card.IsCode(CardId.Ocean, CardId.SeaStealthII)))
                return 100;
            return card.IsCode(CardId.StealthAttack, CardId.Reef) ? 70 : 50;
        }

        private int[] FindMonster()
        {
            if (!Hand(CardId.Kairyu) && !Active(CardId.Kairyu))
                return new[] { CardId.Kairyu, CardId.Jellyfish, CardId.Kraken, CardId.Whale, CardId.Atlantis };
            if (!Hand(CardId.Jellyfish) && !Active(CardId.Jellyfish))
                return new[] { CardId.Jellyfish, CardId.Atlantis, CardId.Kraken, CardId.Whale, CardId.Kairyu };
            if (!HasUmi())
                return new[] { CardId.Atlantis, CardId.Kraken, CardId.Whale, CardId.Jellyfish, CardId.Kairyu };
            return new[] { CardId.Whale, CardId.Kraken, CardId.Jellyfish, CardId.Kairyu, CardId.Atlantis };
        }

        private int[] FindSupport()
        {
            bool haveTrap = Bot.HasInHandOrInSpellZone(CardId.StealthAttack);
            if (!HasUmi() && (!CanRestore() || haveTrap || Duel.Turn > 1))
                return new[] { CardId.Ocean, CardId.SeaStealthII, CardId.StealthAttack, CardId.Reef };
            if (!haveTrap)
                return new[] { CardId.StealthAttack, CardId.Ocean, CardId.SeaStealthII, CardId.Reef };
            if (!Bot.HasInHandOrInSpellZone(CardId.Reef))
                return new[] { CardId.Reef, CardId.SeaStealthII, CardId.Ocean, CardId.StealthAttack };
            return Field(CardId.SeaStealthII) ? new[] { CardId.Ocean, CardId.Reef, CardId.StealthAttack, CardId.SeaStealthII }
                : new[] { CardId.SeaStealthII, CardId.Ocean, CardId.Reef, CardId.StealthAttack };
        }

        private int Reinforcement(ClientCard card)
        {
            if (card.IsCode(CardId.Kairyu) && !Active(CardId.Kairyu)) return 0;
            if (card.IsCode(CardId.Jellyfish) && !Active(CardId.Jellyfish)) return 1;
            if (card.IsCode(CardId.Whale) && !Active(CardId.Whale)) return 2;
            if (card.IsCode(CardId.Kraken) && !Active(CardId.Kraken)) return 3;
            return card.IsCode(CardId.Gagagigo) ? 5 : 4;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || min > max)
                return null;
            var own = cards.Where(c => c.Controller == 0).Distinct().ToList();
            if (source == CardId.Reef && hint == HintMsg.SpSummon)
            {
                // SelectSubGroup may offer one pick per packet, including a finishable second pick.
                var picks = own.OrderBy(Reinforcement).ThenBy(c => c.Location != CardLocation.Deck)
                    .GroupBy(c => c.CurrentCode).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
                return picks.Count >= Math.Max(1, min) ? picks : null;
            }
            if (min > 1)
                return null;
            if (source == CardId.Kairyu && hint == HintMsg.AddToHand)
                return Prefer(own, min, max, FindSupport());
            if ((source == CardId.Sonar || source == CardId.Tachyon || source == CardId.Penguin) && hint == HintMsg.AddToHand)
                return Prefer(own, min, max, FindMonster());
            if (source == CardId.Sonar && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, CardId.Gagagigo);
            if (source == CardId.Penguin && hint == HintMsg.Confirm)
                return Prefer(own, min, max, CardId.Brionac);
            if (source == CardId.Tachyon && hint == HintMsg.Confirm)
                return !Hand(CardId.Kairyu) && !Active(CardId.Kairyu) ? Prefer(own, min, max, CardId.DarkArk, CardId.Ark)
                    : Prefer(own, min, max, CardId.Ark, CardId.DarkArk);
            if ((source == CardId.Penguin && (hint == HintMsg.Discard || own.All(c => c.Location == CardLocation.Hand)))
                || (source == CardId.Tachyon && hint == HintMsg.ToDeck))
                return own.Count == 0 ? null : own.OrderBy(KeepValue).Take(1).ToList();
            if ((source == CardId.Jellyfish || source == CardId.Reef) && hint == HintMsg.ToGrave)
                return own.Count == 0 ? null : own.OrderBy(c => c.Location != CardLocation.Deck)
                    .ThenBy(c => c.Location != CardLocation.Hand).ThenByDescending(DefaultOnBecomeTarget)
                    .ThenByDescending(c => c.IsCode(CardId.SeaStealthII)).Take(1).ToList();
            if (source == CardId.Jellyfish && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, Active(CardId.Kairyu) ? CardId.Whale : CardId.Kairyu, CardId.Whale, CardId.Raiho, CardId.Gagagigo, CardId.Kairyu, CardId.Atlantis, CardId.Jellyfish);
            if (source == CardId.StealthAttack && hint == HintMsg.ToField)
                return own.Count == 0 ? null : own.OrderByDescending(c => c.IsCode(CardId.Ocean) != Field(CardId.Ocean))
                    .ThenByDescending(c => c.Location == CardLocation.Grave).Take(1).ToList();
            if (source == CardId.StealthAttack && hint == HintMsg.Remove && SaveDefender() && own.Contains(Bot.BattlingMonster))
                return new[] { Bot.BattlingMonster };
            if ((source == CardId.StealthAttack && hint == HintMsg.Remove) || (source == CardId.Kraken && hint == HintMsg.ReturnToHand))
                return own.Count == 0 ? null : own.OrderByDescending(DefaultOnBecomeTarget)
                    .ThenByDescending(c => c == _temporaryMonster).ThenByDescending(Spare)
                    .ThenBy(c => c.IsCode(CardId.Kairyu)).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == CardId.SeaStealthII && hint == HintMsg.SpSummon)
                return own.Count == 0 ? null : own.OrderBy(c => c.Location != CardLocation.Grave)
                    .ThenBy(Reinforcement).Take(1).ToList();
            if (source == CardId.Whale && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, CardId.Raiho);
            if (((source == CardId.Whale || source == CardId.Kraken) && hint == HintMsg.Destroy)
                || ((source == CardId.Ark || source == CardId.DarkArk) && hint == HintMsg.XyzMaterial))
                return Threat(cards, min, max);
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(CardId.StealthAttack) && desc == Util.GetStringId(CardId.StealthAttack, 0))
                    return !Field(CardId.Ocean) || (Grave(CardId.SeaStealthII) && !Field(CardId.SeaStealthII));
                if (link.IsActivateCode(CardId.Penguin) && desc == Util.GetStringId(CardId.Penguin, 2))
                    return !Hand(CardId.Kraken);
                if ((link.IsActivateCode(CardId.Sonar) && desc == Util.GetStringId(CardId.Sonar, 0))
                    || (link.IsActivateCode(CardId.Reef) && desc == Util.GetStringId(CardId.Reef, 0))
                    || (link.IsActivateCode(CardId.Jellyfish) && desc == Util.GetStringId(CardId.Jellyfish, 2)))
                    return true;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Whale) && options.Contains(1152))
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
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.SeaStealthII)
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
                && Bot.HasInSpellZone(CardId.StealthAttack, notDisabled: true, faceUp: true) && HasUmi();
        }

        private bool Reposition()
        {
            if (Card.IsFaceup() && (StealthBattle(Card) || (Active(CardId.Whale) && HasUmi() && Duel.Phase == DuelPhase.Main1)))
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
            if (positions.Contains(CardPosition.FaceUpDefence) && (cardId == CardId.Penguin ||
                ((cardId == CardId.Jellyfish || cardId == CardId.Raiho || cardId == CardId.Kraken) && (Duel.Player == 1 || Duel.Turn == 1))))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
