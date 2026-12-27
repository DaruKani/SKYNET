using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("DarkTimeWizard", "AI_DarkTimeWizard", "NotFinished")]
    public sealed class DarkTimeWizardExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Wizard = 71625222; // Time Wizard
            public const int Rocket = 4040906; // Invincible Rocket Warrior
            public const int Panther = 77482666; // Swiftwind Panther Warrior
            public const int Knight = 4881365; // Alligator's Dragon Knight
            public const int Fisherman = 76660178; // Fisherman of Legend
            public const int Jinzo = 40275470; // Jinzo - Energy Shocker
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Deployment = 6498706; // Fusion Deployment
            public const int Instant = 1845204; // Instant Fusion
            public const int Dark = 40235813; // Dark Time Wizard
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Robber = 65118318; // Foolish Graverobber
            public const int Box = 2606417; // Reversal Box
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Tomorrow = 26273196; // Time Wizard of Tomorrow
            public const int Exceed = 17242022; // Red-Eyes Black Dragon Exceed (Overframe 17242023)
        }

        // Dark Time Wizard registers each mode separately when its option is selected.
        private bool _searched;
        private bool _returnDark;
        private bool _flipped;
        private bool _knightSearch;

        public DarkTimeWizardExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Box, OpenBox);
            AddExecutor(ExecutorType.Activate, CardId.Fisherman, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Jinzo, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Robber, UseRobber);
            AddExecutor(ExecutorType.Activate, CardId.Exceed, () => Ready() && Bot.GetMonsterCount() < 5);
            AddExecutor(ExecutorType.SpSummon, CardId.Exceed, TributeForExceed);

            // Reveal the partner before it leaves the hand. Dark is often
            // Knight's only legal reveal, and can still be activated afterwards.
            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Ready() && Card.Location == CardLocation.Hand
                && (Hand(CardId.Dark) || Hand(CardId.Rocket)) && !Hand(CardId.Deployment));
            // Rocket normally survives each wipe and can be tributed for Exceed afterwards.
            AddExecutor(ExecutorType.Activate, CardId.Rocket, () => Ready() &&
                (Card.Location == CardLocation.Hand || DefaultCheckWhetherBotCanSearch()));
            // Take the cheap, one-sided gamble before risking the whole board.
            AddExecutor(ExecutorType.Activate, CardId.Wizard, () => Ready() && Observe().TryWizard(false));
            AddExecutor(ExecutorType.Activate, CardId.Tomorrow, () => Ready() && Observe().TryTomorrow(false));
            AddExecutor(ExecutorType.Activate, CardId.Deployment, () => Ready() && Bot.HasInExtra(CardId.Tomorrow)
                && Live(CardId.Wizard) && !Field(CardId.Wizard) && Observe().TryWizard(true));
            AddExecutor(ExecutorType.Summon, CardId.Wizard, () => !Field(CardId.Wizard) && Observe().TryWizard(true));
            AddExecutor(ExecutorType.Activate, CardId.Dark, UseDark);
            AddExecutor(ExecutorType.Activate, CardId.Instant, () => Ready() && Bot.HasInExtra(CardId.Tomorrow)
                && Observe().TryTomorrow(true));

            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Ready() &&
                (Card.Location == CardLocation.Hand || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Panther, PantherRecruit);
            AddExecutor(ExecutorType.Summon, CardId.Panther, () => Bot.Hand.Any(c => c != Card && c.IsMonster())
                || Bot.GetMonsterCount() != 0);
            AddExecutor(ExecutorType.Summon, CardId.Rocket, () => !Field(CardId.Rocket));
            AddExecutor(ExecutorType.Summon, CardId.Fisherman, () => !Field(CardId.Panther) && !Field(CardId.Rocket) && !Field(CardId.Knight));
            AddExecutor(ExecutorType.Summon, CardId.Knight, () => Field(CardId.Wizard) && !_knightSearch);
            AddExecutor(ExecutorType.Summon, CardId.Wizard, () => Duel.Turn > 1 && Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => c.Attack) + Card.Attack >= Enemy.LifePoints);
            FinishRoutes();
        }

        public override bool OnSelectHand()
        {
            return false;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _searched = _returnDark = _flipped = _knightSearch = false;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null && card.IsCode(CardId.Knight) && card.Location == CardLocation.MonsterZone)
                _knightSearch = true;
        }

        // Recompute the downside from public information after every response. Today's
        // Wizard uses the previous on-field ATK. Tomorrow burns for printed ATK and
        // clears both sides regardless of the call. Rocket normally survives both.
        private sealed class Board
        {
            public int Life, EnemyCount, EnemyPower, RiskCount, RiskPower, BurnPower;

            public bool TryWizard(bool summon)
            {
                int risk = RiskPower + (summon ? 500 : 0);
                return EnemyCount > 0 && Life > risk / 2 &&
                    (RiskCount + (summon ? 1 : 0) <= EnemyCount || EnemyPower > risk);
            }

            public bool TryTomorrow(bool instant)
            {
                int burn = (BurnPower + (instant ? 2000 : 0) + 1) / 2;
                return EnemyCount > 0 && Life > burn + (instant ? 1000 : 0)
                    && (EnemyCount >= RiskCount + (instant ? 1 : 0) || EnemyPower > RiskPower);
            }

            public bool TryDark()
            {
                return EnemyCount > 0 && (RiskCount <= 1 || EnemyCount >= RiskCount || EnemyPower >= RiskPower);
            }
        }

        private Board Observe()
        {
            var board = new Board { Life = Bot.LifePoints, EnemyCount = Enemy.GetMonsterCount() };
            foreach (ClientCard monster in Bot.GetMonsters())
            {
                if (monster.IsFaceup() && monster.IsCode(CardId.Rocket) && !monster.IsDisabled())
                    continue;
                board.RiskCount++;
                if (!monster.IsFaceup()) continue;
                board.RiskPower += Math.Max(0, monster.Attack);
                board.BurnPower += Math.Max(0, monster.Data == null ? monster.BaseAttack : monster.Data.Attack);
            }
            foreach (ClientCard monster in Enemy.GetFaceupMonsters())
            {
                board.EnemyPower += Math.Max(0, monster.Attack);
                board.BurnPower += Math.Max(0, monster.Data == null ? monster.BaseAttack : monster.Data.Attack);
            }
            return board;
        }

        private bool WantFlip(bool answering = false)
        {
            if (_flipped || !Observe().TryDark()) return false;
            if (Duel.Player == 0 && !_searched && !_knightSearch && Hand(CardId.Panther) && !Hand(CardId.Knight)
                && Searchable(CardId.Knight) && Bot.HasInDeck(CardId.Box) && Bot.HasInDeck(CardId.Robber)) return false;
            if (Duel.Player == 0 && !_searched && Field(CardId.Knight) && Grave(CardId.Robber) &&
                !Field(CardId.Rocket) && !Hand(CardId.Rocket) && Searchable(CardId.Rocket)) return false;
            return Duel.Player == 0 || Enemy.GetMonsterCount() >= 2 || answering || Respond() ||
                Duel.Phase >= DuelPhase.BattleStart;
        }

        private bool UseDark()
        {
            if (!Ready() || Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.Dark))) return false;
            if (Duel.Player == 0 && Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                Duel.GetCurrentChainCard().IsCode(CardId.Knight)) return false;
            if (Duel.Player == 0 && Duel.Phase < DuelPhase.Main1 && !Respond()) return false;
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.End && _returnDark && !Respond()) return false;
            if (Duel.Player == 0 && Hand(CardId.Knight) && Card.Location == CardLocation.Hand && CurrentTiming != -1 &&
                Duel.CurrentChain.Count == 0 && Duel.Phase == DuelPhase.Main1) return false;
            if (WantFlip()) return true;
            return !_searched && Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Knight, CardId.Panther, CardId.Rocket, CardId.Fisherman, CardId.Box, CardId.Robber, CardId.Jinzo);
        }

        private bool OpenBox()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Box, 1))
                return Enemy.GetMonsterCount() > 0;
            return Card.IsFacedown() || Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Draw;
        }

        private bool PantherRecruit()
        {
            if (!Ready() || Duel.LastChainPlayer == 0) return false;
            if (Duel.Player == 1 && Enemy.GetMonsterCount() == 0 && !Respond()) return false;
            return Live(CardId.Knight) || Live(CardId.Rocket) || Live(CardId.Jinzo) || Live(CardId.Fisherman);
        }

        private static bool RecoverableBackrow(ClientCard c)
        {
            return c.Location == CardLocation.Grave && c.Controller == 1 &&
                c.IsCode(_CardId.HarpiesFeatherDuster, _CardId.Raigeki, _CardId.InfiniteImpermanence,
                    _CardId.CalledByTheGrave, _CardId.MonsterReborn, _CardId.SolemnJudgment);
        }

        private bool UseRobber()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.GetSpellCountWithoutField() < 5 &&
                    (CanSetDark() || (Grave(CardId.Box) && !Field(CardId.Box)) || Enemy.Graveyard.Any(RecoverableBackrow));
            return Enemy.GetMonsterCount() > 0 || (Duel.Player == 1 && Duel.Phase == DuelPhase.End);
        }

        private bool CanSetDark()
        {
            // The search returns a copy in the End Phase. Leave it in the
            // grave so Rocket can send Reversal Box for Graverobber instead.
            return Bot.Graveyard.Count(c => c.IsCode(CardId.Dark)) > (_returnDark ? 1 : 0);
        }

        private bool TributeForExceed()
        {
            var choices = Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack)
                .Concat(Bot.GetFaceupMonsters().OrderBy(c => c.Attack)).ToList();
            if (choices.Count == 0) return false;
            AI.SelectMaterials(choices, HintMsg.Release);
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Dark))
            {
                int flip = options.IndexOf(Util.GetStringId(CardId.Dark, 2));
                int search = options.IndexOf(Util.GetStringId(CardId.Dark, 1));
                // Our link is already on the chain when the script asks which mode to use.
                int index = Duel.CurrentChainInfo.IndexOf(link);
                bool answering = index > 0 && Duel.CurrentChainInfo[index - 1].ActivatePlayer == 1;
                if (flip >= 0 && (search < 0 || WantFlip(answering)))
                {
                    _flipped = true;
                    return flip;
                }
                if (search >= 0)
                {
                    _searched = true;
                    return search;
                }
            }
            if (link != null && link.IsActivateCode(CardId.Panther))
            {
                int summon = options.IndexOf(Util.GetStringId(CardId.Panther, 2));
                if (summon >= 0) return summon;
            }
            // AnnounceCoin has no knowable outcome. Use the first offered side.
            if (link != null && link.IsActivateCode(CardId.Wizard, CardId.Tomorrow, CardId.Dark, CardId.Box) &&
                Duel.GetCurrentSolvingChainInfo() != null && options.Count == 2)
                return 0;
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(CardId.Rocket) && desc == Util.GetStringId(CardId.Rocket, 3))
                    return Enemy.GetFaceupMonsters().Any(c => c.Attack > 0);
                if (link.IsActivateCode(CardId.Robber) && desc == Util.GetStringId(CardId.Robber, 2))
                    return Bot.GetMonsterCount() < 5;
            }
            return base.OnSelectYesNo(desc);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.IsCode(CardId.Knight) && attacker.CanDirectAttack && attacker.Attack >= Enemy.LifePoints)
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private int[] Recruits()
        {
            if (Duel.Player == 1 && Enemy.GetMonsterCount() > 0)
                return new[] { CardId.Fisherman, CardId.Knight, CardId.Jinzo, CardId.Rocket, CardId.Panther };
            if (!_knightSearch && DefaultCheckWhetherBotCanSearch())
                return new[] { CardId.Knight, CardId.Jinzo, CardId.Rocket, CardId.Fisherman, CardId.Panther };
            return new[] { CardId.Jinzo, CardId.Fisherman, CardId.Rocket, CardId.Knight, CardId.Panther };
        }

        private bool KnightTraps()
        {
            return _returnDark && Hand(CardId.Panther) && !Field(CardId.Panther) && !Hand(CardId.Rocket) && !Field(CardId.Rocket);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case CardId.Deployment:
                    if (hint == HintMsg.Confirm) return Prefer(cards, min, max, CardId.Tomorrow);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards.OrderByDescending(c => c.Location == CardLocation.Deck).ToList(),
                            min, max, CardId.Wizard);
                    break;
                case CardId.Instant:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Tomorrow);
                    break;
                case CardId.Panther:
                    if (hint == HintMsg.Release)
                        return Prefer(cards, min, max, CardId.Wizard, CardId.Jinzo, _CardId.MaxxC, _CardId.AshBlossom,
                            CardId.Fisherman, CardId.Knight, CardId.Rocket);
                    if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Robber, CardId.Box, CardId.Dark);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
                case CardId.Knight:
                    if (hint == HintMsg.Confirm) return Prefer(cards, min, max, CardId.Rocket, CardId.Robber, CardId.Panther, CardId.Dark, CardId.Fisherman, CardId.Box, CardId.Knight, CardId.Jinzo);
                    if (hint == HintMsg.AddToHand)
                    {
                        // SelectSubGroup can ask one card at a time. Take a second distinct name.
                        var order = (Hand(CardId.Dark) && !_searched) || KnightTraps()
                            ? new[] { CardId.Robber, CardId.Box, CardId.Dark } : new[] { CardId.Dark, CardId.Robber, CardId.Box };
                        var picks = order.Select(id => cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id)))
                            .Where(c => c != null).Take(Math.Min(max, 2)).ToList();
                        if (picks.Count > 0 && picks.Count >= min) return picks;
                    }
                    if (hint == HintMsg.Discard)
                    {
                        if (KnightTraps() && Hand(CardId.Robber) && Hand(CardId.Box)) return Prefer(cards, min, max, CardId.Panther);
                        var duplicate = cards.FirstOrDefault(c => c.Controller == 0 && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
                        return Prefer(cards, min, max, CardId.Robber, duplicate == null ? CardId.Jinzo : duplicate.Id,
                            CardId.Jinzo, CardId.Box, CardId.Instant, CardId.Wizard, CardId.Fisherman, CardId.Panther, CardId.Rocket);
                    }
                    break;
                case CardId.Dark:
                    if (hint == HintMsg.AddToHand)
                    {
                        // The core can skip SELECT_OPTION when only search is legal.
                        _searched = _returnDark = true;
                        if (Field(CardId.Rocket) && !Field(CardId.Panther) && !Hand(CardId.Panther))
                            return Prefer(cards, min, max, CardId.Panther, CardId.Fisherman, CardId.Knight);
                        if (Field(CardId.Rocket)) return Prefer(cards, min, max, CardId.Fisherman, CardId.Box, CardId.Jinzo);
                        if (Hand(CardId.Knight) && !Hand(CardId.Rocket)) return Prefer(cards, min, max, CardId.Rocket, CardId.Panther, CardId.Fisherman);
                        if (!Hand(CardId.Knight) && !_knightSearch && Bot.Hand.Any(c => c.IsCode(CardId.Rocket, CardId.Robber, CardId.Box, CardId.Fisherman, CardId.Panther, CardId.Jinzo)))
                            return Prefer(cards, min, max, CardId.Knight, CardId.Rocket, CardId.Panther, CardId.Fisherman);
                        return Prefer(cards, min, max, CardId.Rocket, CardId.Panther, CardId.Fisherman, CardId.Box, CardId.Robber, CardId.Knight);
                    }
                    break;
                case CardId.Rocket:
                    if (hint == HintMsg.ToGrave)
                    {
                        if (Grave(CardId.Robber) && (Hand(CardId.Box) || Field(CardId.Box))) return Prefer(cards, min, max, CardId.Dark, CardId.Box, CardId.Robber);
                        return Grave(CardId.Robber) ? Prefer(cards, min, max, CardId.Box, CardId.Dark, CardId.Robber)
                            : Prefer(cards, min, max, CardId.Robber, CardId.Box, CardId.Dark);
                    }
                    if (hint == HintMsg.Faceup) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fisherman, CardId.Panther, CardId.Rocket);
                    break;
                case CardId.Fisherman:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    break;
                case CardId.Robber:
                    if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, Recruits());
                    if (hint == HintMsg.Set)
                    {
                        var own = _returnDark && !CanSetDark() ? Prefer(cards, min, max, CardId.Box)
                            : Prefer(cards, min, max, CardId.Dark, CardId.Box);
                        if (own != null) return own;
                        return Threat(cards.Where(RecoverableBackrow).ToList(), min, max);
                    }
                    if (hint == HintMsg.SpSummon)
                    {
                        var pick = Prefer(cards, min, max, Recruits());
                        if (pick != null) return pick;
                        if (min == 1 && max >= 1 && cards.Count > 0)
                            return cards.OrderByDescending(c => c.Data == null ? 0 : c.Data.Attack).Take(1).ToList();
                    }
                    break;
                case CardId.Exceed:
                    if (hint == HintMsg.SpSummon && Observe().TryWizard(true) && Grave(CardId.Wizard))
                        return Prefer(cards, min, max, CardId.Wizard, CardId.Jinzo, CardId.Fisherman);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
                case CardId.Box:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
            }
            return null;
        }
    }
}
