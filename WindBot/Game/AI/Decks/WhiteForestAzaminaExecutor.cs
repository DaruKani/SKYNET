using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("WhiteForestAzamina", "AI_WhiteForestAzamina")]
    public sealed class WhiteForestAzaminaExecutor : WhiteForestExecutor
    {
        private const int Deception = 66328392;
        private const int Hallowed = 94845588;
        private const int Wanted = 80845034;
        private const int BlackWitch = 72270339;
        private const int Mu = 73391962;
        private const int Ilia = 46396218;
        private const int Sol = 9785661;
        private const int Magician = 59400890;
        private const int Gaze = 22283204;
        private const int Dragoon = 37818794;

        // Witch's DARK lock applies only after actually adding a monster.
        private bool _darkLocked;

        public WhiteForestAzaminaExecutor(GameAI ai, Duel duel) : base(ai, duel, false)
        {
            AddExecutor(ExecutorType.Activate, Dragoon, () => Ready() &&
                (Respond() && Bot.Hand.Count > 0 || ActivateDescription == Util.GetStringId(Dragoon, 0) &&
                    Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.Activate, Ilia, () => Ready() && (Card.Location == CardLocation.MonsterZone
                ? Respond() : DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, Sol, () => Ready() && (Duel.Phase == DuelPhase.Standby || EnemyBoard()));
            AddExecutor(ExecutorType.Activate, Mu, CanSearch);
            AddExecutor(ExecutorType.Activate, Gaze, () => Ready() && !_darkLocked && !Field(Dragoon) &&
                (Duel.Player == 1 || Duel.Turn > 1 && EnemyBoard() && !Backrow(Deception)));
            AddExecutor(ExecutorType.Activate, Magician, () => CanSearch() && Bot.HasInDeck(Gaze));
            AddExecutor(ExecutorType.SpSummon, Magician, SummonMagician);
            AddExecutor(ExecutorType.Activate, BlackWitch, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || BlackWitchCosts().Any()));
            AddExecutor(ExecutorType.Activate, Deception, DeceptionEffect);
            AddExecutor(ExecutorType.Activate, Hallowed, HallowedEffect);
            AddExecutor(ExecutorType.Activate, Wanted, WantedEffect);
            AddExecutor(ExecutorType.SpSummon, BlackWitch, () =>
                (Field(Elzette) && Field(Baronne) || Field(Diabell) && !Backrow(Deception)) && SummonBlackWitch());
            AddExecutor(ExecutorType.Summon, Silvy, () => !Used(Silvy) && !_darkLocked && Costs().Any());
            RegisterForest();

            // Fallback when no normal Forest route is available or the engine
            // was interrupted. Only spend unused starters after trying them.
            AddExecutor(ExecutorType.Activate, Wanted, () => Card.Location != CardLocation.Grave &&
                Duel.CurrentChain.Count == 0 && Duel.Player == 0 && CanSearch());
            AddExecutor(ExecutorType.SpSummon, BlackWitch, SummonBlackWitch);
            AddExecutor(ExecutorType.Activate, AzaminaElzette, () => Ready() &&
                Card.Location == CardLocation.MonsterZone && CanFuse());
            AddExecutor(ExecutorType.SpellSet, Gaze, () => Grave(Magician) || Field(Magician));
            FinishRoutes();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (previousControler != 0 || currentControler != 0 || previousLocation != (int)CardLocation.Deck ||
                currentLocation != (int)CardLocation.Hand)
                return;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Witch))
                _darkLocked = true;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _darkLocked = false;
        }

        private bool CanFuse()
        {
            if (_darkLocked)
                return false;
            IEnumerable<ClientCard> available = Bot.Hand.Concat(Bot.GetFaceupMonsters());
            if (!available.Any(c => c.IsCode(AzaminaElzette, Diabellze)))
                return false;
            if (EnemyBoard() && Bot.HasInExtra(Sol) && Hand(Vengeance))
                return true;
            return available.Any(c => c.IsCode(Silvy, Rucia, Astellar, Elzette)) &&
                (!Field(Ilia) && Bot.HasInExtra(Ilia) || !Used(Mu) && Bot.HasInExtra(Mu) &&
                DefaultCheckWhetherBotCanSearch());
        }

        protected override bool SpoilsEffect()
        {
            return base.SpoilsEffect() || Ready() && Card.Location != CardLocation.Grave &&
                CanFuse() && (Duel.Player == 1 || Used(Rciela));
        }

        protected override bool SummonBaronne()
        {
            if (Field(Mu) && !Field(Baronne))
                return Synchro(10, Mu, Silvy, Rucia);
            if (Field(Ilia) && !Field(TriEdge) && !Field(Elzette))
                return false;
            return base.SummonBaronne();
        }

        protected override bool WitchEffect()
        {
            if (Card.IsFaceup() && Card.Location == CardLocation.SpellZone)
                return base.WitchEffect();
            if (!_darkLocked && !Field(Ilia) && !UsedGrave(Hallowed))
            {
                if (Field(Silvy) && (Backrow(Tales) || Hand(AzaminaElzette)) ||
                    Field(Rciela) && (Backrow(Tales) || Hand(AzaminaElzette) || Field(AzaminaElzette)) ||
                    Field(Mu) || Backrow(Hallowed) && CanPayHallowed())
                    return false;
            }
            return base.WitchEffect();
        }

        private bool CanPayHallowed()
        {
            return Backrow(Deception) || Backrow(Spoils) || Backrow(Wanted) || Backrow(Morrian) || Hand(Vengeance);
        }

        private bool HallowedEffect()
        {
            if (!Ready() || _darkLocked)
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(Mu) || Grave(Ilia) || Grave(Sol) ||
                    Grave(AzaminaElzette) && !Field(Mu) && CanPayHallowed();
            // In the Magician line Morrian pays for Diabellze. Filia then
            // supplies Vengeance for Hallowed, which can revive from the GY.
            if (Field(Baronne) && Hand(Diabellze) && Backrow(Morrian) && !Hand(Vengeance) &&
                !Backrow(Wanted) && !Backrow(Deception) && Bot.HasInDeck(Curse) && Bot.HasInDeck(Filia))
                return false;
            if (Backrow(Filia) && !Hand(Vengeance) && !Backrow(Wanted) && !Backrow(Deception) &&
                Searchable(Vengeance))
                return false;
            return !Field(Mu) && CanPayHallowed() && (!Field(Ilia) || EnemyBoard());
        }

        private bool WantedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanDraw() && !Field(Mu) &&
                    (Field(Ilia) || _darkLocked || !Backrow(Hallowed) && !Grave(Hallowed));
            // Resolve WANTED first. It remains on the field as the one Sinful
            // Spoils needed to make Ilia while Hallowed is resolving.
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                    Duel.GetCurrentChainCard().IsCode(Hallowed) && DefaultCheckWhetherBotCanSearch();
            return Duel.Player == 0 && Field(Diabell) && !Backrow(Deception) &&
                !Backrow(Hallowed) && !Field(Baronne) && DefaultCheckWhetherBotCanSearch();
        }

        private bool SummonMagician()
        {
            if (_darkLocked || !Field(BlackWitch) || !Backrow(Gaze) && !Searchable(Gaze))
                return false;
            AI.SelectCard(BlackWitch);
            return true;
        }

        private IEnumerable<ClientCard> BlackWitchCosts()
        {
            return Bot.GetFaceupMonsters().Where(c => c.IsCode(Elzette, Astellar, Rucia, Silvy))
                .Concat(Bot.Hand.Where(c => c.Id != BlackWitch && !c.IsCode(Gaze, Diabellze, Hallowed, Deception))
                    .OrderBy(c => c.IsCode(Tales, Wanted, Curse, Morrian) ? 0 : 1))
                .Concat(Bot.GetSpells().Where(c => c.IsCode(Witch, Tales, Spoils)));
        }

        private bool SummonBlackWitch()
        {
            ClientCard cost = BlackWitchCosts().FirstOrDefault();
            if (cost == null || Field(BlackWitch))
                return false;
            // Black Witch's inherent summon has no chain link.
            AI.SelectCard(cost);
            return true;
        }

        private IEnumerable<ClientCard> TributeOrder(IEnumerable<ClientCard> offered)
        {
            return offered.Where(c => c.Controller == 0 && c.IsMonster() &&
                !c.IsCode(Ilia, Dragoon, Baronne, Diabellze, Vengeance, Mu))
                .OrderBy(c => c.Id == Magician ? 0 : c.Id == Rciela ? 1 :
                    c.Id == Diabell ? 2 : c.Location == CardLocation.Hand ? 3 : 4)
                .ThenBy(c => c.Attack);
        }

        private bool DeceptionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || ActivateDescription == Util.GetStringId(Deception, 1))
                return true;
            if (_darkLocked || Backrow(Hallowed) || !DefaultCheckWhetherBotCanSearch() ||
                !Bot.HasInDeck(Hallowed) || Field(BlackWitch) && Bot.HasInExtra(Magician) && Live(Gaze))
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Deception);
            if (Field(Silvy) && (Field(AzaminaElzette) || Field(Elzette) || Field(Astellar)) ||
                Field(Rciela) && !Grave(AzaminaElzette) && (Hand(AzaminaElzette) || Field(AzaminaElzette) ||
                    Backrow(Tales)))
                return false;
            if (Field(Magician) || Field(Diabell) || Field(Rciela) && Grave(AzaminaElzette))
                return true;
            return TributeOrder(Bot.Hand.Concat(Bot.GetFaceupMonsters())).Any(c =>
                !c.IsCode(Astellar, Elzette, Silvy, AzaminaElzette) || Used(c.Id));
        }

        private bool MagicianRoute()
        {
            return !_darkLocked && (Hand(BlackWitch) || Backrow(Wanted) || Hand(Diabellze)) &&
                (Live(Gaze) || Bot.HasInSpellZone(Gaze)) && !Used(Magician);
        }

        protected override int[] SearchOrder(int source)
        {
            if (source == Silvy && !_darkLocked && !Used(Tales) && !Backrow(Tales) &&
                (Costs().Any() || Field(Elzette) || Field(Astellar)))
                return new[] { Tales, Witch, Woes };
            if (source == Tales && !_darkLocked && !Used(AzaminaElzette) && !Hand(AzaminaElzette) &&
                (Field(Silvy) || Field(Rciela)))
                return new[] { AzaminaElzette, Elzette, Rucia };
            if (source == Tales && Hand(AzaminaElzette) && Field(Rciela))
                return new[] { Diabellze, Rucia, Elzette };
            if (source == Witch)
            {
                if (Field(Baronne) || Field(Ilia))
                    return Used(Elzette) ? new[] { Diabellze, Rucia, Silvy } :
                        new[] { Elzette, Diabellze, Rucia };
                if (!Field(Silvy) && !Hand(Silvy) && !Hand(Elzette))
                    return new[] { Elzette, Astellar, Silvy };
            }
            if (source == Rciela && !_darkLocked && (Grave(AzaminaElzette) || Used(Elzette)))
            {
                if (MagicianRoute() && !Grave(AzaminaElzette) && !Hand(AzaminaElzette))
                    return new[] { AzaminaElzette, Witch, Woes, Diabellze };
                if (!Backrow(Witch))
                    return new[] { Witch, Tales, Elzette, Woes };
                return new[] { Diabellze, Woes, Elzette };
            }
            if (source == AzaminaElzette)
            {
                if (_darkLocked)
                    return new[] { Spoils, Morrian, Vengeance };
                if (MagicianRoute() && Field(Diabell) && !Backrow(Wanted) && !Hand(BlackWitch))
                    return new[] { Wanted, Deception, Morrian };
                if (!Backrow(Deception) && !Backrow(Hallowed) && !(Field(Diabell) && MagicianRoute()))
                    return new[] { Deception, Wanted, Spoils };
                return new[] { Morrian, Wanted, Spoils, Deception };
            }
            return base.SearchOrder(source);
        }

        protected override int CostRank(int source, ClientCard c)
        {
            if (source == Diabellze && c.Id == Morrian)
                return -1;
            if (source == Elzette && c.Id == Witch && Field(Witch) && Field(Baronne))
                return -1;
            if (c.IsCode(Hallowed, Gaze) || !_darkLocked && c.IsCode(Wanted, Deception))
                return 12;
            return base.CostRank(source, c);
        }

        private IList<ClientCard> SelectFusion(IList<ClientCard> cards, int min, int max)
        {
            bool tuner = Field(Silvy) || Field(Rucia) || Grave(Silvy) && !UsedGrave(Silvy) &&
                (Grave(Rciela) || Grave(Diabell));
            if (tuner && !Used(Mu) && !Field(Baronne) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, Mu, Ilia, Sol);
            if (EnemyBoard() && (Field(Ilia) || Enemy.GetMonsterCount() > 1))
                return Prefer(cards, min, max, Sol, Ilia, Mu);
            return Prefer(cards, min, max, Ilia, Mu, Sol);
        }

        private IList<ClientCard> FusionMaterials(IList<ClientCard> cards, int min, int max)
        {
            if (min < 2)
                return Prefer(cards, min, max, AzaminaElzette, Vengeance, Astellar, Elzette, Silvy, Rucia, Diabellze);
            if (min != 2 || max < 2)
                return null;
            // A joint two-card offer needs one Illusion and one partner.
            // Keep Diabellze and a live Synchro if a smaller Illusion is legal.
            var own = cards.Where(c => c.Controller == 0).Distinct().ToList();
            var illusion = own.Where(c => c.HasRace(CardRace.Illusion) ||
                c.Race == 0 && c.Data != null && c.Data.Race == (int)CardRace.Illusion)
                .OrderByDescending(c => c.Id == AzaminaElzette).ThenBy(c => c.Attack).FirstOrDefault();
            var partner = own.Where(c => c != illusion && c.IsCode(Vengeance, Astellar, Elzette,
                Silvy, Rucia, Silvera, Rciela)).OrderBy(c => c.IsExtraCard()).ThenBy(c => c.Attack).FirstOrDefault();
            return illusion != null && partner != null ? new[] { illusion, partner } : null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Deception && hint == HintMsg.Release)
                return Pick(TributeOrder(cards), min, max);
            if (source == Hallowed)
            {
                if (hint == HintMsg.ToDeck)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                        Mu, Ilia, Sol, AzaminaElzette);
                if (hint == HintMsg.SpSummon)
                    return SelectFusion(cards, min, max);
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, Deception, Wanted, Spoils, Vengeance, Morrian);
            }
            if (source == Wanted && hint == HintMsg.ToDeck)
                return Prefer(cards, min, max, Deception, Spoils, Morrian);
            if (source == Gaze)
            {
                if (hint == HintMsg.ToDeck)
                    return Prefer(cards, min, max, Magician);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Dragoon);
            }
            if (source == Spoils || source == AzaminaElzette)
            {
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Field(Ilia) && EnemyBoard() ? Prefer(cards, min, max, Sol, Mu, Ilia) :
                        Prefer(cards, min, max, Ilia, Mu, Sol);
                if (hint == HintMsg.FusionMaterial)
                    return FusionMaterials(cards, min, max);
            }
            if (source == BlackWitch && hint == HintMsg.Set)
                return !_darkLocked && !Used(Hallowed) && !Backrow(Deception)
                    ? Prefer(cards, min, max, Deception, Morrian, Spoils) : Prefer(cards, min, max, Morrian, Spoils, Deception);
            if (source == BlackWitch && hint == HintMsg.ToGrave)
                return Pick(BlackWitchCosts().Where(cards.Contains), min, max);
            if (source == Dragoon && hint == HintMsg.Discard)
                return Pick(cards.Where(c => c.Controller == 0).OrderBy(c => CostRank(Dragoon, c)), min, max);
            if (source == Sol && hint == HintMsg.ToGrave || source == Dragoon && hint == HintMsg.Destroy)
                return Threat(cards, min, max);
            if (hint == HintMsg.AddToHand)
            {
                switch (source)
                {
                    case Magician:
                        return Prefer(cards, min, max, Gaze);
                    case Deception:
                        return Prefer(cards, min, max, Hallowed, AzaminaElzette);
                    case Mu:
                        return Used(Wanted) || Backrow(Wanted) ? Prefer(cards, min, max, Morrian, Spoils, Deception) :
                            Prefer(cards, min, max, Wanted, Morrian, Deception);
                    case Wanted:
                        return Hand(BlackWitch) ? Prefer(cards, min, max, Vengeance, BlackWitch) :
                            Prefer(cards, min, max, BlackWitch, Vengeance);
                    case Ilia:
                        return Prefer(cards, min, max, Morrian);
                    case Sol:
                        return Prefer(cards, min, max, Hallowed, Deception, Wanted, Morrian);
                }
            }
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Deception) && hint == HintMsg.Release)
                return Pick(TributeOrder(cards), min, max);
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int fuse = options.IndexOf(Util.GetStringId(Spoils, 3));
            if (fuse >= 0 && CanFuse() && (Duel.Player == 1 || Used(Rciela)))
                return fuse;
            return base.OnSelectOption(options);
        }
    }
}
