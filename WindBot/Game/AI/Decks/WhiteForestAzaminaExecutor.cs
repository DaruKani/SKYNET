using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("WhiteForestAzamina", "AI_WhiteForestAzamina")]
    public sealed class WhiteForestAzaminaExecutor : WhiteForestExecutor
    {
        public new static class CardId
        {
            // Monsters
            public const int Astellar = 25592142; // Astellar of the White Forest
            public const int Silvy = 98385955; // Silvy of the White Forest
            public const int Elzette = 61980241; // Elzette of the White Forest
            public const int Rucia = 24779554; // Rucia of the White Forest
            public const int AzaminaElzette = 38648860; // Elzette, Azamina of the White Forest
            public const int Diabellze = 60145298; // Diabellze the White Witch
            public const int Vengeance = 23151193; // Diabellstar Vengeance
            public const int BlackWitch = 72270339; // Diabellstar the Black Witch
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Witch = 4398189; // Witch of the White Forest
            public const int Tales = 99289828; // Tales of the White Forest
            public const int Filia = 78293584; // Filia Diabell
            public const int Spoils = 3496543; // Sinful Spoils of the White Forest
            public const int Deception = 66328392; // Deception of the Sinful Spoils
            public const int Hallowed = 94845588; // The Hallowed Azamina
            public const int Wanted = 80845034; // WANTED: Seeker of Sinful Spoils
            public const int Gaze = 22283204; // The Gaze of Timaeus
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Woes = 62995268; // Woes of the White Forest
            public const int Morrian = 53329234; // Sinful Spoils of Slumber - Morrian
            public const int Curse = 64998567; // Curse of Diabell
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Rciela = 77313225; // Rciela, Sinister Soul of the White Forest
            public const int Silvera = 41924516; // Silvera, Wolf Tamer of the White Forest
            public const int Diabell = 14307929; // Diabell, Queen of the White Forest
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int TriEdge = 52445243; // Tri-Edge Master
            public const int GoldenCloudBeastMalong = 93125329; // Golden Cloud Beast - Malong
            public const int Magician = 59400890; // Dark Magician of Destruction
            public const int Dragoon = 37818794; // Red-Eyes Dark Dragoon (Overframe 37818795)
            public const int Mu = 73391962; // Azamina Mu Rcielago
            public const int Ilia = 46396218; // Azamina Ilia Silvia
            public const int Sol = 9785661; // Azamina Sol Erysichthon
        }

        // Witch's DARK lock applies only after actually adding a monster.
        private bool _darkLocked;

        public WhiteForestAzaminaExecutor(GameAI ai, Duel duel) : base(ai, duel, false)
        {
            AddExecutor(ExecutorType.Activate, CardId.Dragoon, () => Ready() &&
                (Respond() && Bot.Hand.Count > 0 || ActivateDescription == Util.GetStringId(CardId.Dragoon, 0) &&
                    Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.Activate, CardId.Ilia, () => Ready() && (Card.Location == CardLocation.MonsterZone
                ? Respond() : DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Sol, () => Ready() && (Duel.Phase == DuelPhase.Standby || EnemyBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Mu, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Gaze, () => Ready() && !_darkLocked && !Field(CardId.Dragoon) &&
                (Duel.Player == 1 || Duel.Turn > 1 && EnemyBoard() && !Backrow(CardId.Deception)));
            AddExecutor(ExecutorType.Activate, CardId.Magician, () => CanSearch() && Bot.HasInDeck(CardId.Gaze));
            AddExecutor(ExecutorType.SpSummon, CardId.Magician, SummonMagician);
            AddExecutor(ExecutorType.Activate, CardId.BlackWitch, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || BlackWitchCosts().Any()));
            AddExecutor(ExecutorType.Activate, CardId.Deception, DeceptionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Hallowed, HallowedEffect);
            AddExecutor(ExecutorType.Activate, CardId.Wanted, WantedEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.BlackWitch, () =>
                (Field(CardId.Elzette) && Field(CardId.Baronne) || Field(CardId.Diabell) && !Backrow(CardId.Deception)) && SummonBlackWitch());
            AddExecutor(ExecutorType.Summon, CardId.Silvy, () => !Used(CardId.Silvy) && !_darkLocked && Costs().Any());
            RegisterForest();

            // Fallback when no normal Forest route is available or the engine
            // was interrupted. Only spend unused starters after trying them.
            AddExecutor(ExecutorType.Activate, CardId.Wanted, () => Card.Location != CardLocation.Grave &&
                Duel.CurrentChain.Count == 0 && Duel.Player == 0 && CanSearch() && !ReserveWanted());
            AddExecutor(ExecutorType.SpSummon, CardId.BlackWitch, SummonBlackWitch);
            AddExecutor(ExecutorType.Activate, CardId.AzaminaElzette, () => Ready() &&
                Card.Location == CardLocation.MonsterZone && CanFuse());
            AddExecutor(ExecutorType.SpellSet, CardId.Gaze, () => Grave(CardId.Magician) || Field(CardId.Magician));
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
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Witch))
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
            if (!available.Any(c => c.IsCode(CardId.AzaminaElzette, CardId.Diabellze)))
                return false;
            if (EnemyBoard() && Bot.HasInExtra(CardId.Sol) && Hand(CardId.Vengeance))
                return true;
            return available.Any(c => c.IsCode(CardId.Silvy, CardId.Rucia, CardId.Astellar, CardId.Elzette)) &&
                (!Field(CardId.Ilia) && Bot.HasInExtra(CardId.Ilia) || !Used(CardId.Mu) && Bot.HasInExtra(CardId.Mu) &&
                DefaultCheckWhetherBotCanSearch());
        }

        protected override bool SpoilsEffect()
        {
            // Diabellze can send Spoils as her own summon cost. Its GY
            // trigger then sets it again for an opponent-turn Fusion.
            if (Duel.Player == 0 && Hand(CardId.Diabellze) && !Used(CardId.Diabellze) &&
                Card.Location != CardLocation.Grave && !UsedGrave(CardId.Spoils) &&
                !DefaultCheckWhetherBotWillBeBanished(Card))
                return false;
            return base.SpoilsEffect() || Ready() && Card.Location != CardLocation.Grave &&
                CanFuse() && (Duel.Player == 1 || Used(CardId.Rciela));
        }

        protected override bool SummonBaronne()
        {
            if (Field(CardId.Mu) && !Field(CardId.Baronne))
                return Synchro(10, CardId.Mu, CardId.Silvy, CardId.Rucia);
            if (Field(CardId.Ilia) && !Field(CardId.TriEdge) && !Field(CardId.Elzette))
                return false;
            return base.SummonBaronne();
        }

        protected override bool WitchEffect()
        {
            if (Card.IsFaceup() && Card.Location == CardLocation.SpellZone)
                return base.WitchEffect();
            if (!_darkLocked && !Field(CardId.Ilia) && !UsedGrave(CardId.Hallowed))
            {
                if (Field(CardId.Silvy) && (Backrow(CardId.Tales) || Hand(CardId.AzaminaElzette)) ||
                    Field(CardId.Rciela) && (Backrow(CardId.Tales) || Hand(CardId.AzaminaElzette) || Field(CardId.AzaminaElzette)) ||
                    Field(CardId.Mu) || Backrow(CardId.Hallowed) && CanPayHallowed())
                    return false;
            }
            return base.WitchEffect();
        }

        private bool CanPayHallowed()
        {
            // The chosen Sinful Spoils must actually reach the GY. A
            // monster-only redirect still permits the Spell/Trap payments.
            return Costs().Any(c => c.IsCode(CardId.Deception, CardId.Spoils, CardId.Wanted, CardId.Morrian) &&
                !DefaultCheckWhetherBotWillBeBanished(c)) ||
                Bot.Hand.Any(c => c.IsCode(CardId.Vengeance) && !DefaultCheckWhetherBotWillBeBanished(c));
        }

        private bool ReserveWanted()
        {
            if (_darkLocked || Field(CardId.Ilia) || !Bot.HasInExtra(CardId.Ilia) || !CanPayHallowed())
                return false;
            if (Backrow(CardId.Hallowed))
                return true;
            if (UsedGrave(CardId.Hallowed) || !Grave(CardId.Hallowed))
                return false;
            // Do not spend WANTED in the free-chain window after Silvy's
            // revival. Mu becomes Hallowed's GY target on the next Synchro.
            return Grave(CardId.Mu) || Grave(CardId.Ilia) || Grave(CardId.Sol) ||
                Field(CardId.Mu) && Bot.HasInExtra(CardId.Baronne) && !Field(CardId.Baronne) &&
                (Field(CardId.Silvy) || Field(CardId.Rucia) ||
                    Grave(CardId.Rciela) && (Grave(CardId.Silvy) && !UsedGrave(CardId.Silvy) ||
                        Grave(CardId.Rucia) && !UsedGrave(CardId.Rucia)));
        }

        private bool HallowedEffect()
        {
            if (!Ready() || _darkLocked)
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(CardId.Mu) || Grave(CardId.Ilia) || Grave(CardId.Sol) ||
                    Grave(CardId.AzaminaElzette) && !Field(CardId.Mu) && CanPayHallowed();
            // In the Magician line Morrian pays for Diabellze. Filia then
            // supplies Vengeance for Hallowed, which can revive from the GY.
            if (Field(CardId.Baronne) && Hand(CardId.Diabellze) && Backrow(CardId.Morrian) && !Hand(CardId.Vengeance) &&
                !Backrow(CardId.Wanted) && !Backrow(CardId.Deception) && Bot.HasInDeck(CardId.Curse) && Bot.HasInDeck(CardId.Filia))
                return false;
            if (Backrow(CardId.Filia) && !Hand(CardId.Vengeance) && !Backrow(CardId.Wanted) && !Backrow(CardId.Deception) &&
                Searchable(CardId.Vengeance))
                return false;
            return !Field(CardId.Mu) && CanPayHallowed() && (!Field(CardId.Ilia) || EnemyBoard());
        }

        private bool WantedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanDraw() && !Field(CardId.Mu) &&
                    (Field(CardId.Ilia) || _darkLocked || !Backrow(CardId.Hallowed) && !Grave(CardId.Hallowed));
            // Resolve WANTED first. It remains on the field as the one Sinful
            // Spoils needed to make Ilia while Hallowed is resolving.
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                    Duel.GetCurrentChainCard().IsCode(CardId.Hallowed) &&
                    Duel.GetCurrentChainCard().Location != CardLocation.Grave && DefaultCheckWhetherBotCanSearch();
            return Duel.Player == 0 && Field(CardId.Diabell) && !ReserveWanted() && !Backrow(CardId.Deception) &&
                !Backrow(CardId.Hallowed) && !Field(CardId.Baronne) && DefaultCheckWhetherBotCanSearch();
        }

        private bool SummonMagician()
        {
            if (_darkLocked || !Field(CardId.BlackWitch) || !Backrow(CardId.Gaze) && !Searchable(CardId.Gaze))
                return false;
            AI.SelectCard(CardId.BlackWitch);
            return true;
        }

        private IEnumerable<ClientCard> BlackWitchCosts()
        {
            return Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.Elzette, CardId.Astellar, CardId.Rucia, CardId.Silvy))
                .Concat(Bot.Hand.Where(c => c.Id != CardId.BlackWitch && !c.IsCode(CardId.Gaze, CardId.Diabellze, CardId.Hallowed, CardId.Deception))
                    .OrderBy(c => c.IsCode(CardId.Tales, CardId.Wanted, CardId.Curse, CardId.Morrian) ? 0 : 1))
                .Concat(Bot.GetSpells().Where(c => c.IsCode(CardId.Witch, CardId.Tales, CardId.Spoils)));
        }

        private bool SummonBlackWitch()
        {
            ClientCard cost = BlackWitchCosts().FirstOrDefault();
            if (cost == null || Field(CardId.BlackWitch))
                return false;
            // Black Witch's inherent summon has no chain link.
            AI.SelectCard(cost);
            return true;
        }

        private IEnumerable<ClientCard> TributeOrder(IEnumerable<ClientCard> offered)
        {
            return offered.Where(c => c.Controller == 0 && c.IsMonster() &&
                !c.IsCode(CardId.Ilia, CardId.Dragoon, CardId.Baronne, CardId.Diabellze, CardId.Vengeance, CardId.Mu))
                .OrderBy(c => c.Id == CardId.Magician ? 0 : c.Id == CardId.Rciela ? 1 :
                    c.Id == CardId.Diabell ? 2 : c.Location == CardLocation.Hand ? 3 : 4)
                .ThenBy(c => c.Attack);
        }

        private bool DeceptionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || ActivateDescription == Util.GetStringId(CardId.Deception, 1))
                return true;
            if (_darkLocked || Backrow(CardId.Hallowed) || !DefaultCheckWhetherBotCanSearch() ||
                !Bot.HasInDeck(CardId.Hallowed) || Field(CardId.BlackWitch) && Bot.HasInExtra(CardId.Magician) && Live(CardId.Gaze))
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Deception);
            if (Field(CardId.Silvy) && (Field(CardId.AzaminaElzette) || Field(CardId.Elzette) || Field(CardId.Astellar)) ||
                Field(CardId.Rciela) && !Grave(CardId.AzaminaElzette) && (Hand(CardId.AzaminaElzette) || Field(CardId.AzaminaElzette) ||
                    Backrow(CardId.Tales)))
                return false;
            if (Field(CardId.Magician) || Field(CardId.Diabell) || Field(CardId.Rciela) && Grave(CardId.AzaminaElzette))
                return true;
            return TributeOrder(Bot.Hand.Concat(Bot.GetFaceupMonsters())).Any(c =>
                !c.IsCode(CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.AzaminaElzette) || Used(c.Id));
        }

        private bool MagicianRoute()
        {
            return !_darkLocked && (Hand(CardId.BlackWitch) || Backrow(CardId.Wanted) || Hand(CardId.Diabellze)) &&
                (Live(CardId.Gaze) || Bot.HasInSpellZone(CardId.Gaze)) && !Used(CardId.Magician);
        }

        protected override int[] SearchOrder(int source)
        {
            if (source == CardId.Silvy && !_darkLocked && !Used(CardId.Tales) && !Backrow(CardId.Tales) &&
                (Costs().Any() || Field(CardId.Elzette) || Field(CardId.Astellar)))
                return new[] { CardId.Tales, CardId.Witch, CardId.Woes };
            if (source == CardId.Tales && !_darkLocked && !Used(CardId.AzaminaElzette) && !Hand(CardId.AzaminaElzette) &&
                (Field(CardId.Silvy) || Field(CardId.Rciela)))
                return new[] { CardId.AzaminaElzette, CardId.Elzette, CardId.Rucia };
            if (source == CardId.Tales && Hand(CardId.AzaminaElzette) && Field(CardId.Rciela))
                return new[] { CardId.Diabellze, CardId.Rucia, CardId.Elzette };
            if (source == CardId.Witch)
            {
                if (Field(CardId.Baronne) || Field(CardId.Ilia))
                    return Used(CardId.Elzette) ? new[] { CardId.Diabellze, CardId.Rucia, CardId.Silvy } :
                        new[] { CardId.Elzette, CardId.Diabellze, CardId.Rucia };
                if (!Field(CardId.Silvy) && !Hand(CardId.Silvy) && !Hand(CardId.Elzette))
                    return new[] { CardId.Elzette, CardId.Astellar, CardId.Silvy };
            }
            if (source == CardId.Rciela && !_darkLocked && (Grave(CardId.AzaminaElzette) || Used(CardId.Elzette)))
            {
                if (MagicianRoute() && !Grave(CardId.AzaminaElzette) && !Hand(CardId.AzaminaElzette))
                    return new[] { CardId.AzaminaElzette, CardId.Witch, CardId.Woes, CardId.Diabellze };
                if (!Backrow(CardId.Witch))
                    return new[] { CardId.Witch, CardId.Tales, CardId.Elzette, CardId.Woes };
                return new[] { CardId.Diabellze, CardId.Woes, CardId.Elzette };
            }
            if (source == CardId.AzaminaElzette)
            {
                if (_darkLocked)
                    return new[] { CardId.Spoils, CardId.Morrian, CardId.Vengeance };
                if (MagicianRoute() && Field(CardId.Diabell) && !Backrow(CardId.Wanted) && !Hand(CardId.BlackWitch))
                    return new[] { CardId.Wanted, CardId.Deception, CardId.Morrian };
                if (!Backrow(CardId.Deception) && !Backrow(CardId.Hallowed) && !(Field(CardId.Diabell) && MagicianRoute()))
                    return new[] { CardId.Deception, CardId.Wanted, CardId.Spoils };
                return new[] { CardId.Morrian, CardId.Wanted, CardId.Spoils, CardId.Deception };
            }
            return base.SearchOrder(source);
        }

        protected override int CostRank(int source, ClientCard c)
        {
            if (source == CardId.Diabellze && c.Id == CardId.Spoils && !UsedGrave(CardId.Spoils))
                return -2;
            if (source == CardId.Diabellze && c.Id == CardId.Morrian)
                return -1;
            if (source == CardId.Elzette && c.Id == CardId.Witch && Field(CardId.Witch) && Field(CardId.Baronne))
                return -1;
            if (c.IsCode(CardId.Hallowed, CardId.Gaze) || !_darkLocked && c.IsCode(CardId.Wanted, CardId.Deception))
                return 12;
            return base.CostRank(source, c);
        }

        private IList<ClientCard> SelectFusion(IList<ClientCard> cards, int min, int max)
        {
            bool tuner = Field(CardId.Silvy) || Field(CardId.Rucia) || Grave(CardId.Silvy) && !UsedGrave(CardId.Silvy) &&
                (Grave(CardId.Rciela) || Grave(CardId.Diabell));
            if (tuner && !Used(CardId.Mu) && !Field(CardId.Baronne) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, CardId.Mu, CardId.Ilia, CardId.Sol);
            if (EnemyBoard() && (Field(CardId.Ilia) || Enemy.GetMonsterCount() > 1))
                return Prefer(cards, min, max, CardId.Sol, CardId.Ilia, CardId.Mu);
            return Prefer(cards, min, max, CardId.Ilia, CardId.Mu, CardId.Sol);
        }

        private IList<ClientCard> FusionMaterials(IList<ClientCard> cards, int min, int max)
        {
            if (min < 2)
                return Prefer(cards, min, max, CardId.AzaminaElzette, CardId.Vengeance, CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.Rucia, CardId.Diabellze);
            if (min != 2 || max < 2)
                return null;
            // A joint two-card offer needs one Illusion and one partner.
            // Keep Diabellze and a live Synchro if a smaller Illusion is legal.
            var own = cards.Where(c => c.Controller == 0).Distinct().ToList();
            var illusion = own.Where(c => c.HasRace(CardRace.Illusion) ||
                c.Race == 0 && c.Data != null && c.Data.Race == (int)CardRace.Illusion)
                .OrderByDescending(c => c.Id == CardId.AzaminaElzette).ThenBy(c => c.Attack).FirstOrDefault();
            var partner = own.Where(c => c != illusion && c.IsCode(CardId.Vengeance, CardId.Astellar, CardId.Elzette,
                CardId.Silvy, CardId.Rucia, CardId.Silvera, CardId.Rciela)).OrderBy(c => c.IsExtraCard()).ThenBy(c => c.Attack).FirstOrDefault();
            return illusion != null && partner != null ? new[] { illusion, partner } : null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Deception && hint == HintMsg.Release)
                return Pick(TributeOrder(cards), min, max);
            if (source == CardId.Hallowed)
            {
                if (hint == HintMsg.ToDeck)
                    return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                        CardId.Mu, CardId.Ilia, CardId.Sol, CardId.AzaminaElzette);
                if (hint == HintMsg.SpSummon)
                    return SelectFusion(cards, min, max);
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards.Where(c => c.Controller == 0 && !DefaultCheckWhetherBotWillBeBanished(c)).ToList(),
                        min, max, CardId.Deception, CardId.Wanted, CardId.Spoils, CardId.Vengeance, CardId.Morrian);
            }
            if (source == CardId.Wanted && hint == HintMsg.ToDeck)
                return Prefer(cards, min, max, CardId.Deception, CardId.Spoils, CardId.Morrian);
            if (source == CardId.Gaze)
            {
                if (hint == HintMsg.ToDeck)
                    return Prefer(cards, min, max, CardId.Magician);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Dragoon);
            }
            if (source == CardId.Spoils || source == CardId.AzaminaElzette)
            {
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Field(CardId.Ilia) && EnemyBoard() ? Prefer(cards, min, max, CardId.Sol, CardId.Mu, CardId.Ilia) :
                        Prefer(cards, min, max, CardId.Ilia, CardId.Mu, CardId.Sol);
                if (hint == HintMsg.FusionMaterial)
                    return FusionMaterials(cards, min, max);
            }
            if (source == CardId.BlackWitch && hint == HintMsg.Set)
                return !_darkLocked && !Used(CardId.Hallowed) && !Backrow(CardId.Deception)
                    ? Prefer(cards, min, max, CardId.Deception, CardId.Morrian, CardId.Spoils) : Prefer(cards, min, max, CardId.Morrian, CardId.Spoils, CardId.Deception);
            if (source == CardId.BlackWitch && hint == HintMsg.ToGrave)
                return Pick(BlackWitchCosts().Where(cards.Contains), min, max);
            if (source == CardId.Dragoon && hint == HintMsg.Discard)
                return Pick(cards.Where(c => c.Controller == 0).OrderBy(c => CostRank(CardId.Dragoon, c)), min, max);
            if (source == CardId.Sol && hint == HintMsg.ToGrave || source == CardId.Dragoon && hint == HintMsg.Destroy)
                return Threat(cards, min, max);
            if (hint == HintMsg.AddToHand)
            {
                switch (source)
                {
                    case CardId.Magician:
                        return Prefer(cards, min, max, CardId.Gaze);
                    case CardId.Deception:
                        return Prefer(cards, min, max, CardId.Hallowed, CardId.AzaminaElzette);
                    case CardId.Mu:
                        return Used(CardId.Wanted) || Backrow(CardId.Wanted) ? Prefer(cards, min, max, CardId.Morrian, CardId.Spoils, CardId.Deception) :
                            Prefer(cards, min, max, CardId.Wanted, CardId.Morrian, CardId.Deception);
                    case CardId.Wanted:
                        return Hand(CardId.BlackWitch) ? Prefer(cards, min, max, CardId.Vengeance, CardId.BlackWitch) :
                            Prefer(cards, min, max, CardId.BlackWitch, CardId.Vengeance);
                    case CardId.Ilia:
                        return Prefer(cards, min, max, CardId.Morrian);
                    case CardId.Sol:
                        return Prefer(cards, min, max, CardId.Hallowed, CardId.Deception, CardId.Wanted, CardId.Morrian);
                }
            }
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Deception) && hint == HintMsg.Release)
                return Pick(TributeOrder(cards), min, max);
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int fuse = options.IndexOf(Util.GetStringId(CardId.Spoils, 3));
            if (fuse >= 0 && CanFuse() && (Duel.Player == 1 || Used(CardId.Rciela)))
                return fuse;
            return base.OnSelectOption(options);
        }
    }
}
