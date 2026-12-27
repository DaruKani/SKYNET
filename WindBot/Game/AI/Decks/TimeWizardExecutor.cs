using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("TimeWizard", "AI_TimeWizard")]
    public sealed class TimeWizardExecutor : RouteExecutor
    {
        private const int Wizard = 71625222, Tomorrow = 26273196, Deployment = 6498706, Instant = 1845204;
        private const int Dark = 40235813, Exceed = 17242022, Rocket = 4040906, Panther = 77482666;
        private const int Knight = 4881365, Fisherman = 76660178, Jinzo = 40275470;
        private const int Box = 2606417, Robber = 65118318;

        // Dark Time Wizard registers each mode separately when its option is selected.
        private bool _searched;
        private bool _returnDark;
        private bool _flipped;
        private bool _knightSearch;

        public TimeWizardExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, Box, OpenBox);
            AddExecutor(ExecutorType.Activate, Fisherman, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, Jinzo, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, Robber, UseRobber);
            AddExecutor(ExecutorType.Activate, Exceed, () => Ready() && Bot.GetMonsterCount() < 5);
            AddExecutor(ExecutorType.SpSummon, Exceed, TributeForExceed);

            // Reveal the partner before it leaves the hand. Dark is often
            // Knight's only legal reveal, and can still be activated afterwards.
            AddExecutor(ExecutorType.Activate, Knight, () => Ready() && Card.Location == CardLocation.Hand
                && (Hand(Dark) || Hand(Rocket)) && !Hand(Deployment));
            // Rocket normally survives each wipe and can be tributed for Exceed afterwards.
            AddExecutor(ExecutorType.Activate, Rocket, () => Ready() &&
                (Card.Location == CardLocation.Hand || DefaultCheckWhetherBotCanSearch()));
            // Take the cheap, one-sided gamble before risking the whole board.
            AddExecutor(ExecutorType.Activate, Wizard, () => Ready() && Observe().TryWizard(false));
            AddExecutor(ExecutorType.Activate, Tomorrow, () => Ready() && Observe().TryTomorrow(false));
            AddExecutor(ExecutorType.Activate, Deployment, () => Ready() && Bot.HasInExtra(Tomorrow)
                && Live(Wizard) && !Field(Wizard) && Observe().TryWizard(true));
            AddExecutor(ExecutorType.Summon, Wizard, () => !Field(Wizard) && Observe().TryWizard(true));
            AddExecutor(ExecutorType.Activate, Dark, UseDark);
            AddExecutor(ExecutorType.Activate, Instant, () => Ready() && Bot.HasInExtra(Tomorrow)
                && Observe().TryTomorrow(true));

            AddExecutor(ExecutorType.Activate, Knight, () => Ready() &&
                (Card.Location == CardLocation.Hand || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, Panther, PantherRecruit);
            AddExecutor(ExecutorType.Summon, Panther, () => Bot.Hand.Any(c => c != Card && c.IsMonster())
                || Bot.GetMonsterCount() != 0);
            AddExecutor(ExecutorType.Summon, Rocket, () => !Field(Rocket));
            AddExecutor(ExecutorType.Summon, Fisherman, () => !Field(Panther) && !Field(Rocket) && !Field(Knight));
            AddExecutor(ExecutorType.Summon, Knight, () => Field(Wizard) && !_knightSearch);
            AddExecutor(ExecutorType.Summon, Wizard, () => Duel.Turn > 1 && Enemy.GetMonsterCount() == 0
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
            if (player == 0 && card != null && card.IsCode(Knight) && card.Location == CardLocation.MonsterZone)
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
                if (monster.IsFaceup() && monster.IsCode(Rocket) && !monster.IsDisabled())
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
            if (Duel.Player == 0 && !_searched && !_knightSearch && Hand(Panther) && !Hand(Knight)
                && Searchable(Knight) && Bot.HasInDeck(Box) && Bot.HasInDeck(Robber)) return false;
            if (Duel.Player == 0 && !_searched && Field(Knight) && Grave(Robber) &&
                !Field(Rocket) && !Hand(Rocket) && Searchable(Rocket)) return false;
            return Duel.Player == 0 || Enemy.GetMonsterCount() >= 2 || answering || Respond() ||
                Duel.Phase >= DuelPhase.BattleStart;
        }

        private bool UseDark()
        {
            if (!Ready() || Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(Dark))) return false;
            if (Duel.Player == 0 && Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                Duel.GetCurrentChainCard().IsCode(Knight)) return false;
            if (Duel.Player == 0 && Duel.Phase < DuelPhase.Main1 && !Respond()) return false;
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.End && _returnDark && !Respond()) return false;
            if (Duel.Player == 0 && Hand(Knight) && Card.Location == CardLocation.Hand && CurrentTiming != -1 &&
                Duel.CurrentChain.Count == 0 && Duel.Phase == DuelPhase.Main1) return false;
            if (WantFlip()) return true;
            return !_searched && Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(Knight, Panther, Rocket, Fisherman, Box, Robber, Jinzo);
        }

        private bool OpenBox()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Box, 1))
                return Enemy.GetMonsterCount() > 0;
            return Card.IsFacedown() || Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Draw;
        }

        private bool PantherRecruit()
        {
            if (!Ready() || Duel.LastChainPlayer == 0) return false;
            if (Duel.Player == 1 && Enemy.GetMonsterCount() == 0 && !Respond()) return false;
            return Live(Knight) || Live(Rocket) || Live(Jinzo) || Live(Fisherman);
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
                    (CanSetDark() || (Grave(Box) && !Field(Box)) || Enemy.Graveyard.Any(RecoverableBackrow));
            return Enemy.GetMonsterCount() > 0 || (Duel.Player == 1 && Duel.Phase == DuelPhase.End);
        }

        private bool CanSetDark()
        {
            // The search returns a copy in the End Phase. Leave it in the
            // grave so Rocket can send Reversal Box for Graverobber instead.
            return Bot.Graveyard.Count(c => c.IsCode(Dark)) > (_returnDark ? 1 : 0);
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
            if (link != null && link.IsActivateCode(Dark))
            {
                int flip = options.IndexOf(Util.GetStringId(Dark, 2));
                int search = options.IndexOf(Util.GetStringId(Dark, 1));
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
            if (link != null && link.IsActivateCode(Panther))
            {
                int summon = options.IndexOf(Util.GetStringId(Panther, 2));
                if (summon >= 0) return summon;
            }
            // AnnounceCoin has no knowable outcome. Use the first offered side.
            if (link != null && link.IsActivateCode(Wizard, Tomorrow, Dark, Box) &&
                Duel.GetCurrentSolvingChainInfo() != null && options.Count == 2)
                return 0;
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(Rocket) && desc == Util.GetStringId(Rocket, 3))
                    return Enemy.GetFaceupMonsters().Any(c => c.Attack > 0);
                if (link.IsActivateCode(Robber) && desc == Util.GetStringId(Robber, 2))
                    return Bot.GetMonsterCount() < 5;
            }
            return base.OnSelectYesNo(desc);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.IsCode(Knight) && attacker.CanDirectAttack && attacker.Attack >= Enemy.LifePoints)
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private int[] Recruits()
        {
            if (Duel.Player == 1 && Enemy.GetMonsterCount() > 0)
                return new[] { Fisherman, Knight, Jinzo, Rocket, Panther };
            if (!_knightSearch && DefaultCheckWhetherBotCanSearch())
                return new[] { Knight, Jinzo, Rocket, Fisherman, Panther };
            return new[] { Jinzo, Fisherman, Rocket, Knight, Panther };
        }

        private bool KnightTraps()
        {
            return _returnDark && Hand(Panther) && !Field(Panther) && !Hand(Rocket) && !Field(Rocket);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case Deployment:
                    if (hint == HintMsg.Confirm) return Prefer(cards, min, max, Tomorrow);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards.OrderByDescending(c => c.Location == CardLocation.Deck).ToList(),
                            min, max, Wizard);
                    break;
                case Instant:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Tomorrow);
                    break;
                case Panther:
                    if (hint == HintMsg.Release)
                        return Prefer(cards, min, max, Wizard, Jinzo, _CardId.MaxxC, _CardId.AshBlossom,
                            Fisherman, Knight, Rocket);
                    if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, Robber, Box, Dark);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
                case Knight:
                    if (hint == HintMsg.Confirm) return Prefer(cards, min, max, Rocket, Robber, Panther, Dark, Fisherman, Box, Knight, Jinzo);
                    if (hint == HintMsg.AddToHand)
                    {
                        // SelectSubGroup can ask one card at a time. Take a second distinct name.
                        var order = (Hand(Dark) && !_searched) || KnightTraps()
                            ? new[] { Robber, Box, Dark } : new[] { Dark, Robber, Box };
                        var picks = order.Select(id => cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id)))
                            .Where(c => c != null).Take(Math.Min(max, 2)).ToList();
                        if (picks.Count > 0 && picks.Count >= min) return picks;
                    }
                    if (hint == HintMsg.Discard)
                    {
                        if (KnightTraps() && Hand(Robber) && Hand(Box)) return Prefer(cards, min, max, Panther);
                        var duplicate = cards.FirstOrDefault(c => c.Controller == 0 && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
                        return Prefer(cards, min, max, Robber, duplicate == null ? Jinzo : duplicate.Id,
                            Jinzo, Box, Instant, Wizard, Fisherman, Panther, Rocket);
                    }
                    break;
                case Dark:
                    if (hint == HintMsg.AddToHand)
                    {
                        // The core can skip SELECT_OPTION when only search is legal.
                        _searched = _returnDark = true;
                        if (Field(Rocket) && !Field(Panther) && !Hand(Panther))
                            return Prefer(cards, min, max, Panther, Fisherman, Knight);
                        if (Field(Rocket)) return Prefer(cards, min, max, Fisherman, Box, Jinzo);
                        if (Hand(Knight) && !Hand(Rocket)) return Prefer(cards, min, max, Rocket, Panther, Fisherman);
                        if (!Hand(Knight) && !_knightSearch && Bot.Hand.Any(c => c.IsCode(Rocket, Robber, Box, Fisherman, Panther, Jinzo)))
                            return Prefer(cards, min, max, Knight, Rocket, Panther, Fisherman);
                        return Prefer(cards, min, max, Rocket, Panther, Fisherman, Box, Robber, Knight);
                    }
                    break;
                case Rocket:
                    if (hint == HintMsg.ToGrave)
                    {
                        if (Grave(Robber) && (Hand(Box) || Field(Box))) return Prefer(cards, min, max, Dark, Box, Robber);
                        return Grave(Robber) ? Prefer(cards, min, max, Box, Dark, Robber)
                            : Prefer(cards, min, max, Robber, Box, Dark);
                    }
                    if (hint == HintMsg.Faceup) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Fisherman, Panther, Rocket);
                    break;
                case Fisherman:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    break;
                case Robber:
                    if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, Recruits());
                    if (hint == HintMsg.Set)
                    {
                        var own = _returnDark && !CanSetDark() ? Prefer(cards, min, max, Box)
                            : Prefer(cards, min, max, Dark, Box);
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
                case Exceed:
                    if (hint == HintMsg.SpSummon && Observe().TryWizard(true) && Grave(Wizard))
                        return Prefer(cards, min, max, Wizard, Jinzo, Fisherman);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
                case Box:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Recruits());
                    break;
            }
            return null;
        }
    }
}
