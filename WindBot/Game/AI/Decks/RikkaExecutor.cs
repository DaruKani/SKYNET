using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Rikka", "AI_Rikka")]
    public sealed class RikkaExecutor : RouteExecutor
    {
        private const int Petal = 71734607;
        private const int BlackPrincess = 78646298;
        private const int Princess = 132308;
        private const int Mudan = 71002019;
        private const int Primrose = 42651293;
        private const int Hellebore = 60880471;
        private const int Snowdrop = 33491462;
        private const int Waters = 81611932;
        private const int Glamour = 69164989;
        private const int Konkon = 76869711;
        private const int Sheet = 68941332;
        private const int Strenna = 3828844;
        private const int SacredStrenna = 20477370;
        private const int Hyperyton = 9349094;
        private const int Teardrop = 33779875;
        private const int SacredTeardrop = 94078362;

        private bool _usedBlackPrincess;
        private bool _usedKonkonTribute;
        private bool _usedWaters;
        private bool _usedGlamour;
        private bool _usedTeardrop;
        private int _petalChoice;

        public RikkaExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Hyperyton, () => Ready() &&
                (Duel.Player == 1 ? Respond() : Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null));
            AddExecutor(ExecutorType.Activate, Hellebore, () => Card.Location != CardLocation.Grave && Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Princess, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Teardrop, () => Ready() && (Effect(Teardrop, 1)
                || (Enemy.GetMonsterCount() > 0 && (Duel.Player == 0 || !Respond() || Util.IsChainTarget(Card)))));
            AddExecutor(ExecutorType.Activate, SacredTeardrop, () => Ready() &&
                (Effect(SacredTeardrop, 1) || Enemy.GetSpellCount() > 0));
            AddExecutor(ExecutorType.Activate, Sheet, UseSheet);

            // Declare Strenna first. Its tribute trigger can share the chain with
            // Sacred Strenna's trap Set and a newly searched Primrose.
            AddExecutor(ExecutorType.Activate, Strenna, () => Ready() &&
                (Card.Location != CardLocation.MonsterZone || Card.OverlayCount > 1));
            AddExecutor(ExecutorType.Activate, SacredStrenna, Ready);
            AddExecutor(ExecutorType.Activate, Mudan, () => Card.Location == CardLocation.MonsterZone
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Primrose, UsePrimrose);
            AddExecutor(ExecutorType.Summon, Petal, () => !Field(Petal));
            AddExecutor(ExecutorType.Activate, Petal, Ready);
            AddExecutor(ExecutorType.Activate, BlackPrincess, UseBlackPrincess);
            AddExecutor(ExecutorType.SpSummon, SacredStrenna, () => PlantPair(6, BlackPrincess, Mudan, Hellebore, Primrose));
            AddExecutor(ExecutorType.Activate, Hellebore, () => Ready() && Card.Location == CardLocation.Grave
                && (LoadedStrenna() || (Field(SacredStrenna) && Field(Primrose)) || CanTakeEnemy()));
            AddExecutor(ExecutorType.Activate, Mudan, () => Card.Location == CardLocation.Hand && Ready()
                && (LoadedStrenna() || Field(Petal) || Field(Princess) || CanTakeEnemy()
                    || (Field(BlackPrincess) && !Field(SacredStrenna))));
            AddExecutor(ExecutorType.Activate, Konkon, () => Ready() &&
                (Card.Location == CardLocation.SpellZone && Card.IsFaceup() || !Field(Konkon)));
            AddExecutor(ExecutorType.Activate, Waters, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Glamour, UseGlamour);
            AddExecutor(ExecutorType.Activate, Snowdrop, UseSnowdrop);
            AddExecutor(ExecutorType.SpSummon, Teardrop, () => PlantPair(8, Hellebore, BlackPrincess, Snowdrop, Primrose));
            AddExecutor(ExecutorType.SpSummon, SacredTeardrop, RankUp);
            AddExecutor(ExecutorType.Activate, Princess, () => Ready() && Card.Location == CardLocation.Hand
                && Duel.GetCurrentChainCard() == null && (Hand(Mudan) || Hand(Snowdrop) || Field(Princess) || !Bot.GetFaceupMonsters().Any()));
            AddExecutor(ExecutorType.Summon, Princess, () => Field(Princess) || Hand(Mudan) || Hand(Snowdrop));
            AddExecutor(ExecutorType.SpSummon, Strenna, () => PlantPair(4, Princess, Snowdrop));
            FinishRoutes();
        }

        private bool Effect(int id, int offset)
        {
            return ActivateDescription == Util.GetStringId(id, offset);
        }

        private bool LoadedStrenna()
        {
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(Strenna) && c.OverlayCount > 0);
        }

        private bool CanTakeEnemy()
        {
            return !_usedKonkonTribute && Bot.HasInSpellZone(Konkon, notDisabled: true, faceUp: true)
                && Enemy.GetFaceupMonsters().Any();
        }

        private bool UseBlackPrincess()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return !Field(BlackPrincess) || Field(Mudan) || Field(Petal);
            return !Field(Mudan) && (Field(Petal) || Field(Princess) || CanTakeEnemy()
                || Bot.HasInDeck(Petal) || Bot.HasInDeck(Mudan));
        }

        private bool UseGlamour()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch())
                return false;
            bool tribute = LoadedStrenna() || CanTakeEnemy()
                || (Field(Mudan) && !Field(SacredStrenna) && !Field(BlackPrincess));
            return ActivateDescription == -1 || Effect(Glamour, tribute ? 1 : 0);
        }

        private bool UseSheet()
        {
            if (!Ready() || !Enemy.GetFaceupMonsters().Any() || (Duel.Player == 1 && Duel.LastChainPlayer == 0 && Duel.CurrentChain.Count > 0))
                return false;
            bool tribute = LoadedStrenna() || Field(Petal) || Field(Princess)
                || (CanTakeEnemy() && Enemy.GetFaceupMonsters().Count > 1);
            return ActivateDescription == -1 || Effect(Sheet, tribute ? 1 : 0);
        }

        // Match existing levels before changing them. For the Waters opener,
        // lower Hellebore to 6. After Strenna, raise Black Princess to 8.
        private ClientCard LevelTarget()
        {
            var plants = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Plant) && c.Level > 0).ToList();
            var six = plants.Where(c => c.Level == 6).OrderByDescending(c => c.IsCode(BlackPrincess)).ToList();
            var eight = plants.Where(c => c.Level == 8).OrderByDescending(c => c.IsCode(Hellebore)).ToList();
            if (six.Count != 1 || eight.Count == 0)
                return null;
            return !Field(SacredStrenna) && !Field(Hyperyton) && Bot.HasInExtra(SacredStrenna)
                ? eight.First() : six.First();
        }

        private bool UsePrimrose()
        {
            if (!Ready())
                return false;
            if (Effect(Primrose, 2))
                return Field(Teardrop) && Bot.HasInExtra(SacredTeardrop) &&
                    (_usedTeardrop || (Enemy.GetSpellCount() > 0 && Enemy.GetMonsterCount() == 0));
            if (Card.Location == CardLocation.Hand)
                return Duel.Player == 0 || Effect(Primrose, 0);
            return Duel.Player == 0 && LevelTarget() != null;
        }

        private bool UseSnowdrop()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return (Field(Petal) || LoadedStrenna() || CanTakeEnemy() || Field(Princess))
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
            ClientCard queen = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Teardrop));
            if (queen == null || Enemy.GetSpellCount() == 0 || (Enemy.GetMonsterCount() > 0 && !_usedTeardrop))
                return false;
            AI.SelectMaterials(new List<ClientCard> { queen });
            return true;
        }

        private int PetalSearch()
        {
            if (!_usedBlackPrincess && !Field(BlackPrincess) && !Hand(BlackPrincess)
                && !Grave(BlackPrincess) && !Field(Primrose))
                return BlackPrincess;
            if (Field(Primrose) && Hand(Snowdrop))
                return Princess;
            if (!Field(BlackPrincess) && !Hand(Mudan) && !Field(Mudan))
                return Mudan;
            if (Hand(Mudan) && !Hand(Primrose))
                return Primrose;
            return Princess;
        }

        private IList<ClientCard> Tribute(IList<ClientCard> cards, int min, int max, int source)
        {
            if (LoadedStrenna() && cards.Any(c => c.Controller == 0 && c.IsCode(Strenna)))
                return Prefer(cards, min, max, Strenna);
            var opponent = Threat(cards, min, max);
            if (opponent != null)
            {
                _usedKonkonTribute = true;
                return opponent;
            }
            if (source == Hellebore)
                return Prefer(cards, min, max, SacredStrenna, Petal, Princess);
            return Prefer(cards, min, max, Petal, Princess, Hellebore, BlackPrincess, Mudan, SacredStrenna, Primrose);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (max < 1 || cards.Count == 0)
                return null;
            if (hint == HintMsg.Release || ((source == BlackPrincess || source == Hellebore)
                && cards.Any(c => c.Location == CardLocation.MonsterZone)))
            {
                if (source == Teardrop || source == SacredTeardrop)
                    return Threat(cards, min, max);
                if (source == BlackPrincess || source == Waters || source == Glamour || source == Mudan
                    || source == Princess || source == Hellebore || source == Snowdrop || source == Sheet)
                    return Tribute(cards, min, max, source);
            }
            switch (source)
            {
                case Petal:
                    var choice = Prefer(cards, min, max, PetalSearch(), BlackPrincess, Mudan, Primrose, Princess);
                    _petalChoice = choice == null ? 0 : choice[0].Id;
                    return choice;
                case BlackPrincess:
                    return Prefer(cards, min, max, Field(BlackPrincess) ? Mudan : Petal, Mudan, Primrose, Princess);
                case Mudan:
                    return Prefer(cards, min, max, !Field(Konkon) && !Hand(Konkon) ? Konkon : 0,
                        !_usedWaters && !Hand(Waters) ? Waters : 0, !_usedGlamour ? Glamour : 0, Sheet);
                case SacredStrenna:
                    if (hint == HintMsg.Set)
                        return Prefer(cards, min, max, Sheet);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(Hyperyton) ? Teardrop : Strenna, Hyperyton, Teardrop);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Princess, Hellebore, Petal);
                    break;
                case Strenna:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Hyperyton, Teardrop, SacredTeardrop);
                    return Prefer(cards, min, max, Mudan, Princess, Petal, BlackPrincess);
                case Konkon:
                    return Prefer(cards, min, max, !_usedWaters && !Hand(Waters) ? Waters : 0,
                        !_usedGlamour && !Hand(Glamour) ? Glamour : 0, Sheet);
                case Waters:
                    if (Field(SacredStrenna) || Field(Hyperyton) || Grave(Mudan) || Hand(Mudan))
                        return Prefer(cards, min, max, Primrose, Hellebore, Snowdrop, Mudan, BlackPrincess);
                    return Prefer(cards, min, max, Mudan, BlackPrincess, Primrose, Hellebore);
                case Glamour:
                    if (!Field(SacredStrenna) && !Field(Hyperyton) && !Grave(Mudan) && !Field(Petal) && !Hand(Petal))
                        return Prefer(cards, min, max, Petal, BlackPrincess, Primrose);
                    return Prefer(cards, min, max, Primrose, Field(SacredStrenna) ? Hellebore : Snowdrop, Hellebore, Princess);
                case Primrose:
                    if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                        return Prefer(cards, min, max, SacredTeardrop, Teardrop, SacredStrenna);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(Mudan) ? Hellebore : Hand(Snowdrop) && !Field(Hyperyton)
                            && !Field(SacredStrenna) ? Petal : BlackPrincess, Mudan, Hellebore, Snowdrop);
                    if (hint == HintMsg.Faceup && min <= 1)
                    {
                        ClientCard target = LevelTarget();
                        if (target != null && cards.Contains(target))
                            return new List<ClientCard> { target };
                    }
                    break;
                case Snowdrop:
                    return Prefer(cards, min, max, Field(Primrose) && Grave(Mudan) ? Princess : Snowdrop,
                        Mudan, Hellebore, Primrose, Princess);
                case Hyperyton:
                    return Prefer(cards, min, max, Mudan, BlackPrincess, Waters, Glamour, Sheet, Strenna);
                case SacredTeardrop:
                    if (hint == HintMsg.ToGrave)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.XyzMaterial && cards.Any(c => c.Controller == 1))
                        return Threat(cards.OrderByDescending(c => c.IsSpell() || c.IsTrap()).ToList(), min, max);
                    if (hint == HintMsg.RemoveXyz)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, Math.Min(max, Enemy.GetSpellCount()))),
                            max, Hellebore, BlackPrincess, Teardrop);
                    return Prefer(cards, min, max, Hyperyton, SacredTeardrop);
                case Sheet:
                    return Threat(cards, min, max);
            }
            return null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Petal))
            {
                int index = options.IndexOf(_petalChoice == BlackPrincess || !DefaultCheckWhetherBotCanSearch() ? 1191 : 1190);
                if (index >= 0)
                    return index;
            }
            if (link != null && link.IsActivateCode(Primrose))
            {
                ClientCard target = link.Targets.FirstOrDefault() ?? LevelTarget();
                int index = options.IndexOf(Util.GetStringId(Primrose, target != null && target.Level == 8 ? 4 : 3));
                if (index >= 0)
                    return index;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(SacredStrenna, 2) || desc == Util.GetStringId(Strenna, 2)
                || desc == Util.GetStringId(SacredTeardrop, 2))
                return true;
            if (desc == Util.GetStringId(Waters, 1))
                return LoadedStrenna() || CanTakeEnemy() || Field(Mudan) || Field(Petal);
            if (desc == Util.GetStringId(SacredTeardrop, 3))
                return Enemy.GetMonsterCount() > 0;
            return base.OnSelectYesNo(desc);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            _usedBlackPrincess |= card.IsCode(BlackPrincess);
            _usedWaters |= card.IsCode(Waters);
            _usedGlamour |= card.IsCode(Glamour);
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Teardrop)
                && link.ActivateDescription == Util.GetStringId(Teardrop, 0))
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
