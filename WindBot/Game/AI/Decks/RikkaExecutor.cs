using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Rikka", "AI_Rikka")]
    public sealed class RikkaExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Petal = 71734607; // Rikka Petal
            public const int BlackPrincess = 78646298; // Rikka Black Princess
            public const int Mudan = 71002019; // Mudan the Rikka Fairy
            public const int Primrose = 42651293; // Primrose the Rikka Fairy Duo
            public const int Princess = 132308; // Rikka Princess
            public const int Hellebore = 60880471; // Hellebore the Rikka Fairy
            public const int Snowdrop = 33491462; // Snowdrop the Rikka Fairy
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Waters = 81611932; // Rikka Moonlit Waters
            public const int Glamour = 69164989; // Rikka Glamour
            public const int Konkon = 76869711; // Rikka Konkon
            public const int Terraforming = 73628505; // Terraforming
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Sheet = 68941332; // Rikka Sheet
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int SacredStrenna = 20477370; // Rikka Sacred Queen Strenna
            public const int Strenna = 3828844; // Rikka Queen Strenna
            public const int Teardrop = 33779875; // Teardrop the Rikka Queen
            public const int SacredTeardrop = 94078362; // Teardrop the Rikka Sacred Queen
            public const int Hyperyton = 9349094; // Sacred Tree Beast, Hyperyton
        }

        private bool _usedBlackPrincess;
        private bool _usedKonkonTribute;
        private bool _usedWaters;
        private bool _usedGlamour;
        private bool _usedTeardrop;
        private int _petalChoice;

        public RikkaExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Hyperyton, UseHyperyton);
            AddExecutor(ExecutorType.Activate, CardId.Hellebore, () => Card.Location != CardLocation.Grave && Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Princess, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Teardrop, () => Ready() && (Effect(CardId.Teardrop, 1)
                || (Enemy.GetMonsterCount() > 0 && (Duel.Player == 0 || !Respond() || Util.IsChainTarget(Card)))));
            AddExecutor(ExecutorType.Activate, CardId.SacredTeardrop, () => Ready() &&
                (Effect(CardId.SacredTeardrop, 1) || Enemy.GetSpellCount() > 0));
            AddExecutor(ExecutorType.Activate, CardId.Sheet, UseSheet);

            // Declare Strenna first. Its tribute trigger can share the chain with
            // Sacred Strenna's trap Set and a newly searched Primrose.
            AddExecutor(ExecutorType.Activate, CardId.Strenna, () => Ready() &&
                (Card.Location != CardLocation.MonsterZone || Card.OverlayCount > 1));
            AddExecutor(ExecutorType.Activate, CardId.SacredStrenna, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Mudan, () => Card.Location == CardLocation.MonsterZone
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Primrose, UsePrimrose);
            AddExecutor(ExecutorType.Summon, CardId.Petal, () => !Field(CardId.Petal));
            AddExecutor(ExecutorType.Activate, CardId.Petal, Ready);
            AddExecutor(ExecutorType.Activate, CardId.BlackPrincess, UseBlackPrincess);
            AddExecutor(ExecutorType.SpSummon, CardId.SacredStrenna, () => PlantPair(6, CardId.BlackPrincess, CardId.Mudan, CardId.Hellebore, CardId.Primrose));
            // A legal Rank 8 pair keeps Sacred Strenna and leaves Hellebore available for recovery.
            AddExecutor(ExecutorType.SpSummon, CardId.Teardrop, () => _usedGlamour
                && Field(CardId.SacredStrenna) && Field(CardId.Primrose) && Field(CardId.BlackPrincess)
                && PlantPair(8, CardId.BlackPrincess, CardId.Primrose));
            AddExecutor(ExecutorType.Activate, CardId.Hellebore, () => Ready() && Card.Location == CardLocation.Grave
                && (LoadedStrenna() || (Field(CardId.SacredStrenna) && Field(CardId.Primrose)) || CanTakeEnemy()));
            AddExecutor(ExecutorType.Activate, CardId.Mudan, () => Card.Location == CardLocation.Hand && Ready()
                && (LoadedStrenna() || Field(CardId.Petal) || Field(CardId.Princess) || CanTakeEnemy()
                    || (Field(CardId.BlackPrincess) && !Field(CardId.SacredStrenna))));
            AddExecutor(ExecutorType.Activate, CardId.Konkon, () => Ready() &&
                (Card.Location == CardLocation.SpellZone && Card.IsFaceup() || !Field(CardId.Konkon)));
            AddExecutor(ExecutorType.Activate, CardId.Waters, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Glamour, UseGlamour);
            AddExecutor(ExecutorType.Activate, CardId.Snowdrop, UseSnowdrop);
            AddExecutor(ExecutorType.SpSummon, CardId.Teardrop, () => PlantPair(8, CardId.Hellebore, CardId.BlackPrincess, CardId.Snowdrop, CardId.Primrose));
            AddExecutor(ExecutorType.SpSummon, CardId.SacredTeardrop, RankUp);
            AddExecutor(ExecutorType.Activate, CardId.Princess, () => Ready() && Card.Location == CardLocation.Hand
                && Duel.GetCurrentChainCard() == null && (Hand(CardId.Mudan) || Hand(CardId.Snowdrop) || Field(CardId.Princess) || !Bot.GetFaceupMonsters().Any()));
            AddExecutor(ExecutorType.Summon, CardId.Princess, () => Field(CardId.Princess) || Hand(CardId.Mudan) || Hand(CardId.Snowdrop));
            AddExecutor(ExecutorType.SpSummon, CardId.Strenna, () => PlantPair(4, CardId.Princess, CardId.Snowdrop));
            FinishRoutes();
        }

        private bool Effect(int id, int offset)
        {
            return ActivateDescription == Util.GetStringId(id, offset);
        }

        private bool LoadedStrenna()
        {
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Strenna) && c.OverlayCount > 0);
        }

        private bool CanTakeEnemy()
        {
            return !_usedKonkonTribute && Bot.HasInSpellZone(CardId.Konkon, notDisabled: true, faceUp: true)
                && Enemy.GetFaceupMonsters().Any();
        }

        private bool UseBlackPrincess()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return !Field(CardId.BlackPrincess) || Field(CardId.Mudan) || Field(CardId.Petal);
            return !Field(CardId.Mudan) && (Field(CardId.Petal) || Field(CardId.Princess) || CanTakeEnemy()
                || Bot.HasInDeck(CardId.Petal) || Bot.HasInDeck(CardId.Mudan));
        }

        private bool CanBridgeWithSnowdrop()
        {
            return !_usedGlamour && !_usedWaters && !Hand(CardId.Waters) && DefaultCheckWhetherBotCanSearch()
                && (Hand(CardId.Glamour) || Bot.HasInDeck(CardId.Glamour))
                && Bot.HasInDeck(CardId.Petal) && Bot.HasInDeck(CardId.Primrose)
                && Bot.HasInDeck(CardId.Snowdrop) && Bot.HasInDeck(CardId.Princess)
                && Bot.HasInExtra(CardId.Strenna) && Bot.HasInExtra(CardId.SacredStrenna);
        }

        private bool UseGlamour()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch())
                return false;
            bool tribute = LoadedStrenna() || CanTakeEnemy()
                || (Field(CardId.Mudan) && !Field(CardId.SacredStrenna) && !Field(CardId.BlackPrincess));
            return ActivateDescription == -1 || Effect(CardId.Glamour, tribute ? 1 : 0);
        }

        private bool UseHyperyton()
        {
            if (!Ready())
                return false;
            if (Duel.Player == 1)
                return Respond();
            ClientCard chain = Duel.GetCurrentChainCard();
            if (Duel.LastChainPlayer != 0 || chain == null)
                return false;
            // Keep Princess's negate and Petal's revival live when Strenna already covers monsters.
            if (chain.IsMonster() && Card.Overlays.Contains(CardId.Strenna))
                return Bot.Graveyard.Any(c => c.IsMonster() && !c.IsCode(CardId.Princess) && !c.IsCode(CardId.Petal))
                    && !Hand(CardId.Glamour) && !Hand(CardId.Waters);
            return true;
        }

        private bool UseSheet()
        {
            if (!Ready() || !Enemy.GetFaceupMonsters().Any() || (Duel.Player == 1 && Duel.LastChainPlayer == 0 && Duel.CurrentChain.Count > 0))
                return false;
            bool tribute = LoadedStrenna() || Field(CardId.Petal) || Field(CardId.Princess)
                || (CanTakeEnemy() && Enemy.GetFaceupMonsters().Count > 1);
            // The basic effect prevents later activations. It cannot stop a resolving chain.
            if (!tribute && Duel.CurrentChain.Count > 0 && !Util.IsChainTarget(Card))
                return false;
            return ActivateDescription == -1 || Effect(CardId.Sheet, tribute ? 1 : 0);
        }

        // Match existing levels before changing them. For the Waters opener,
        // lower Hellebore to 6. After Strenna, raise Black Princess to 8.
        private ClientCard LevelTarget()
        {
            var plants = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Plant) && c.Level > 0).ToList();
            var six = plants.Where(c => c.Level == 6).OrderByDescending(c => c.IsCode(CardId.BlackPrincess)).ToList();
            var eight = plants.Where(c => c.Level == 8).OrderByDescending(c => c.IsCode(CardId.Hellebore)).ToList();
            // Snowdrop matched the Level 4 pair. Restore a second Level 6 after Mudan returns.
            if (six.Count == 1 && Field(CardId.Hyperyton) && Field(CardId.Mudan)
                && !Field(CardId.SacredStrenna) && Bot.HasInExtra(CardId.SacredStrenna))
                return plants.FirstOrDefault(c => c.Level == 4 && c.IsCode(CardId.Primrose));
            if (six.Count != 1 || eight.Count == 0)
                return null;
            return !Field(CardId.SacredStrenna) && !Field(CardId.Hyperyton) && Bot.HasInExtra(CardId.SacredStrenna)
                ? eight.First() : six.First();
        }

        private bool UsePrimrose()
        {
            if (!Ready())
                return false;
            if (Effect(CardId.Primrose, 2))
                return Field(CardId.Teardrop) && Bot.HasInExtra(CardId.SacredTeardrop) &&
                    (_usedTeardrop || (Enemy.GetSpellCount() > 0 && Enemy.GetMonsterCount() == 0));
            if (Card.Location == CardLocation.Hand)
                return Duel.Player == 0 || Effect(CardId.Primrose, 0);
            return Duel.Player == 0 && LevelTarget() != null;
        }

        private bool UseSnowdrop()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return (Field(CardId.Petal) || LoadedStrenna() || CanTakeEnemy() || Field(CardId.Princess))
                    && Bot.Hand.Any(c => c != Card && c.HasRace(CardRace.Plant));
            return Bot.GetFaceupMonsters().Any(c => c.HasRace(CardRace.Plant)
                && c.Level > 0 && c.Level != 8);
        }

        private bool PlantPair(int level, params int[] order)
        {
            var materials = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), level, 2,
                materialFilter: c => c.HasRace(CardRace.Plant))
                .OrderBy(p => p.Sum(c => order.Contains(c.Id) ? Array.IndexOf(order, c.Id) : order.Length))
                .FirstOrDefault();
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private bool RankUp()
        {
            ClientCard queen = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Teardrop));
            if (queen == null || Enemy.GetSpellCount() == 0 || (Enemy.GetMonsterCount() > 0 && !_usedTeardrop))
                return false;
            AI.SelectMaterials(new List<ClientCard> { queen });
            return true;
        }

        private int PetalSearch()
        {
            if (!_usedBlackPrincess && !Field(CardId.BlackPrincess) && !Hand(CardId.BlackPrincess)
                && !Grave(CardId.BlackPrincess) && !Field(CardId.Primrose))
                return CardId.BlackPrincess;
            if (Field(CardId.Primrose) && Hand(CardId.Snowdrop))
                return CardId.Princess;
            if (!Field(CardId.BlackPrincess) && !Hand(CardId.Mudan) && !Field(CardId.Mudan))
                return CardId.Mudan;
            if (Hand(CardId.Mudan) && !Hand(CardId.Primrose))
                return CardId.Primrose;
            return CardId.Princess;
        }

        private IList<ClientCard> Tribute(IList<ClientCard> cards, int min, int max, int source)
        {
            if (LoadedStrenna() && cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Strenna)))
                return Prefer(cards, min, max, CardId.Strenna);
            var opponent = Threat(cards, min, max);
            if (opponent != null)
            {
                _usedKonkonTribute = true;
                return opponent;
            }
            if (source == CardId.Hellebore)
                return Prefer(cards, min, max, CardId.SacredStrenna, CardId.Petal, CardId.Princess);
            return Prefer(cards, min, max, CardId.Petal, CardId.Princess, CardId.Hellebore, CardId.BlackPrincess, CardId.Mudan, CardId.SacredStrenna, CardId.Primrose);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (max < 1 || cards.Count == 0)
                return null;
            if (hint == HintMsg.Release || ((source == CardId.BlackPrincess || source == CardId.Hellebore)
                && cards.Any(c => c.Location == CardLocation.MonsterZone)))
            {
                if (source == CardId.Teardrop || source == CardId.SacredTeardrop)
                    return Threat(cards, min, max);
                if (source == CardId.BlackPrincess || source == CardId.Waters || source == CardId.Glamour || source == CardId.Mudan
                    || source == CardId.Princess || source == CardId.Hellebore || source == CardId.Snowdrop || source == CardId.Sheet)
                    return Tribute(cards, min, max, source);
            }
            switch (source)
            {
                case CardId.Petal:
                    var choice = Prefer(cards, min, max, PetalSearch(), CardId.BlackPrincess, CardId.Mudan, CardId.Primrose, CardId.Princess);
                    _petalChoice = choice == null ? 0 : choice[0].Id;
                    return choice;
                case CardId.BlackPrincess:
                    return Prefer(cards, min, max, Field(CardId.BlackPrincess) || CanBridgeWithSnowdrop()
                        ? CardId.Mudan : CardId.Petal, CardId.Mudan, CardId.Primrose, CardId.Princess);
                case CardId.Mudan:
                    if ((Hand(CardId.Konkon) || Field(CardId.Konkon)) && CanBridgeWithSnowdrop() && !Hand(CardId.Glamour))
                        return Prefer(cards, min, max, CardId.Glamour, CardId.Waters, CardId.Sheet);
                    return Prefer(cards, min, max, !Field(CardId.Konkon) && !Hand(CardId.Konkon) ? CardId.Konkon : 0,
                        !_usedWaters && !Hand(CardId.Waters) ? CardId.Waters : 0, !_usedGlamour ? CardId.Glamour : 0, CardId.Sheet);
                case CardId.SacredStrenna:
                    if (hint == HintMsg.Set)
                        return Prefer(cards, min, max, CardId.Sheet);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(CardId.Hyperyton) ? CardId.Teardrop : CardId.Strenna, CardId.Hyperyton, CardId.Teardrop);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Field(CardId.Hyperyton) && Grave(CardId.Princess)
                            ? CardId.BlackPrincess : CardId.Princess, CardId.Princess, CardId.Hellebore, CardId.Petal);
                    break;
                case CardId.Strenna:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Hyperyton, CardId.Teardrop, CardId.SacredTeardrop);
                    return Prefer(cards, min, max, CardId.Mudan, CardId.Princess, CardId.Petal, CardId.BlackPrincess);
                case CardId.Konkon:
                    if (!DefaultCheckWhetherBotCanSearch())
                        return Prefer(cards, min, max, CardId.Sheet);
                    if (!_usedGlamour && !Hand(CardId.Glamour) && !Hand(CardId.Waters)
                        && ((LoadedStrenna() && Field(CardId.SacredStrenna) && Bot.HasInDeck(CardId.Hellebore))
                            || (Field(CardId.Mudan) && CanBridgeWithSnowdrop())))
                        return Prefer(cards, min, max, CardId.Glamour, CardId.Waters, CardId.Sheet);
                    return Prefer(cards, min, max, !_usedWaters && !Hand(CardId.Waters) ? CardId.Waters : 0,
                        !_usedGlamour && !Hand(CardId.Glamour) ? CardId.Glamour : 0, CardId.Sheet);
                case CardId.Waters:
                    if (Field(CardId.SacredStrenna) || Field(CardId.Hyperyton) || Grave(CardId.Mudan) || Hand(CardId.Mudan))
                        return Prefer(cards, min, max, CardId.Primrose, CardId.Hellebore, CardId.Snowdrop, CardId.Mudan, CardId.BlackPrincess);
                    return Prefer(cards, min, max, CardId.Mudan, CardId.BlackPrincess, CardId.Primrose, CardId.Hellebore);
                case CardId.Glamour:
                    if (!Field(CardId.SacredStrenna) && !Field(CardId.Hyperyton) && !Grave(CardId.Mudan) && !Field(CardId.Petal) && !Hand(CardId.Petal))
                        return Prefer(cards, min, max, CardId.Petal, CardId.BlackPrincess, CardId.Primrose);
                    return Prefer(cards, min, max, CardId.Primrose, Field(CardId.SacredStrenna) ? CardId.Hellebore : CardId.Snowdrop, CardId.Hellebore, CardId.Princess);
                case CardId.Primrose:
                    if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                        return Prefer(cards, min, max, CardId.SacredTeardrop, CardId.Teardrop, CardId.SacredStrenna);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(CardId.Mudan) ? CardId.Hellebore : Hand(CardId.Snowdrop) && !Field(CardId.Hyperyton)
                            && !Field(CardId.SacredStrenna) && !Grave(CardId.Hellebore) ? CardId.Petal : CardId.BlackPrincess, CardId.Mudan, CardId.Hellebore, CardId.Snowdrop);
                    if (hint == HintMsg.Faceup && min <= 1)
                    {
                        ClientCard target = LevelTarget();
                        if (target != null && cards.Contains(target))
                            return new List<ClientCard> { target };
                    }
                    break;
                case CardId.Snowdrop:
                    return Prefer(cards, min, max, Field(CardId.Primrose) && Grave(CardId.Mudan) ? CardId.Princess : CardId.Snowdrop,
                        CardId.Mudan, CardId.Hellebore, CardId.Primrose, CardId.Princess);
                case CardId.Hyperyton:
                    return Prefer(cards, min, max, CardId.Mudan, CardId.BlackPrincess, CardId.Waters, CardId.Glamour,
                        CardId.Sheet, CardId.Strenna, CardId.Snowdrop, CardId.Hellebore, CardId.Primrose);
                case CardId.SacredTeardrop:
                    if (hint == HintMsg.ToGrave)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.XyzMaterial && cards.Any(c => c.Controller == 1))
                        return Threat(cards.OrderByDescending(c => c.IsSpell() || c.IsTrap()).ToList(), min, max);
                    if (hint == HintMsg.RemoveXyz)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, Math.Min(max, Enemy.GetSpellCount()))),
                            max, CardId.Hellebore, CardId.BlackPrincess, CardId.Teardrop);
                    return Prefer(cards, min, max, CardId.Hyperyton, CardId.SacredTeardrop);
                case CardId.Sheet:
                    return Threat(cards, min, max);
            }
            return null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Petal))
            {
                int index = options.IndexOf(_petalChoice == CardId.BlackPrincess || !DefaultCheckWhetherBotCanSearch() ? 1191 : 1190);
                if (index >= 0)
                    return index;
            }
            if (link != null && link.IsActivateCode(CardId.Primrose))
            {
                ClientCard target = link.Targets.FirstOrDefault() ?? LevelTarget();
                int index = options.IndexOf(Util.GetStringId(CardId.Primrose, target != null && target.Level == 8 ? 4 : 3));
                if (index >= 0)
                    return index;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.SacredStrenna, 2) || desc == Util.GetStringId(CardId.Strenna, 2)
                || desc == Util.GetStringId(CardId.SacredTeardrop, 2))
                return true;
            if (desc == Util.GetStringId(CardId.Waters, 1))
                return LoadedStrenna() || CanTakeEnemy() || Field(CardId.Mudan) || Field(CardId.Petal);
            if (desc == Util.GetStringId(CardId.SacredTeardrop, 3))
                return Enemy.GetMonsterCount() > 0;
            return base.OnSelectYesNo(desc);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            _usedBlackPrincess |= card.IsCode(CardId.BlackPrincess);
            _usedWaters |= card.IsCode(CardId.Waters);
            _usedGlamour |= card.IsCode(CardId.Glamour);
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Teardrop)
                && link.ActivateDescription == Util.GetStringId(CardId.Teardrop, 0))
                _usedTeardrop = true;
            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            _petalChoice = 0;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _usedBlackPrincess = _usedKonkonTribute = false;
            _usedWaters = _usedGlamour = _usedTeardrop = false;
            _petalChoice = 0;
            base.OnNewTurn();
        }
    }
}
