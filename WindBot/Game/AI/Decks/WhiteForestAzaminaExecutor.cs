using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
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

            // Other card references
            public const int Phantasmal = 7894706; // The Chaotic Phantasmal Sacred Beasts
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Kristya = 59509952; // Archlord Kristya
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int Necrovalley = 47355498; // Necrovalley
            public const int MaxxC = 23434538; // Maxx "C"
            public const int CrimsonGaia = 98173209; // Crimson Gaia
            public const int Abyss = 9753964; // Hot Red Dragon Archfiend Abyss
            public const int DisPater = 27572350; // Bystial Dis Pater
            public const int Quetzalcoatl = 29053656; // Crimson Dragon Quetzalcoatl
        }

        // Witch's DARK lock applies only after actually adding a monster.
        private bool _darkLocked;

        public WhiteForestAzaminaExecutor(GameAI ai, Duel duel) : base(ai, duel, false)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error =>
                {
                    _lifetime.Cancel();
                    Drop(false);
                };
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, ClearBlocker);
            AddExecutor(ExecutorType.Activate, PlanOffer);
            AddExecutor(ExecutorType.SpSummon, PlanOffer);
            AddExecutor(ExecutorType.Summon, PlanOffer);
            int start = Executors.Count;
            AddExecutor(ExecutorType.Activate, CardId.Dragoon, () => Ready() &&
                (Respond() && Bot.Hand.Count > 0 || ActivateDescription == Util.GetStringId(CardId.Dragoon, 0) &&
                    Enemy.GetMonsterCount() > 0));
            AddExecutor(ExecutorType.Activate, CardId.Ilia, () => Ready() && (Card.Location == CardLocation.MonsterZone
                ? Respond() : DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Sol, () => Ready() && (Duel.Phase == DuelPhase.Standby || EnemyBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Mu, CanSearch);
            // Dragoon cannot negate an earlier link and Nibiru tributes it
            // on resolution. Gaze can still use Magician in the graveyard.
            AddExecutor(ExecutorType.Activate, CardId.Gaze, () => Ready() && !_darkLocked && !Field(CardId.Dragoon) &&
                (Duel.Player == 1 || Duel.Turn > 1 && EnemyBoard() && !Backrow(CardId.Deception))
                && !PendingNibiru());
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
                Duel.CurrentChain.Count == 0 && Duel.Player == 0 && Ready() && CanAddWanted() && !ReserveWanted()
                && !WaitForImperm());
            AddExecutor(ExecutorType.SpSummon, CardId.BlackWitch, SummonBlackWitch);
            AddExecutor(ExecutorType.Activate, CardId.AzaminaElzette, () => Ready() &&
                Card.Location == CardLocation.MonsterZone && CanFuse());
            AddExecutor(ExecutorType.SpellSet, CardId.Gaze, () => Grave(CardId.Magician) || Field(CardId.Magician));
            LimitFallbacks(start);
            FinishRoutes();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == _spentOmni && currentLocation != (int)CardLocation.MonsterZone)
                _spentOmni = null;
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone
                && previousLocation != currentLocation && Duel.Player == 0)
                _summons++;
            if (card != null && card.Id == CardId.Morrian && (previousControler == 0 || currentControler == 0))
                _morrianReset = previousLocation == (int)CardLocation.Grave && currentLocation == (int)CardLocation.SpellZone;
            if (previousControler != 0 || currentControler != 0 || currentLocation != (int)CardLocation.Hand)
                return;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            if (previousLocation == (int)CardLocation.Deck && link.IsActivateCode(CardId.Witch))
                _darkLocked = true;
            // A hand shuffle can reassign card identities to existing slots.
            // Record the exact target while it is moving, before that shuffle.
            if (previousLocation == (int)CardLocation.Grave && link.IsActivateCode(CardId.Diabell)
                && link.ActivateLocation == CardLocation.MonsterZone && !Duel.IsCurrentSolvingChainNegated()
                && card != null && card.Id == CardId.Tales && link.Targets.Contains(card))
                _queenTalesRecovery = link;
        }

        public override void OnChainEnd()
        {
            _queenTalesRecovery = null;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            Drop(false);
            _queenTalesRecovery = null;
            _darkLocked = _spellPlayed = _witchTuner = _deceptionSpent = _fusionSpent = false;
            _normalSpent = _blackSummoned = _magicianSummoned = _vengeanceUsed = false;
            _summons = 0;
            _abyssSpent = _disPaterSpent = _quetzalcoatlSpent = false;
            if (Duel.Turn <= 1)
            {
                _morrianReset = false;
                _spentOmni = null;
            }
        }

        // The Deception line and the Magician line compete for the same
        // Illusion trigger, tribute and Hallowed payment. Keep their projected
        // inventory local to this executor; the pure deck never sees these rules.
        private static readonly int[] MainNames =
        {
            CardId.Astellar, CardId.Silvy, CardId.Elzette, CardId.Rucia, CardId.AzaminaElzette,
            CardId.Diabellze, CardId.Vengeance, CardId.AshBlossomJoyousSpring, CardId.BlackWitch,
            CardId.Witch, CardId.Tales, CardId.Filia, CardId.Spoils, CardId.Deception, CardId.Hallowed,
            CardId.Wanted, CardId.Gaze, CardId.CalledByTheGrave, CardId.Woes, CardId.Morrian,
            CardId.Curse, CardId.InfiniteImpermanence
        };
        private static readonly int[] ExtraNames =
        {
            CardId.Rciela, CardId.Silvera, CardId.Diabell, CardId.Baronne, CardId.TriEdge,
            CardId.GoldenCloudBeastMalong, CardId.Magician, CardId.Dragoon, CardId.Mu, CardId.Ilia, CardId.Sol
        };
        private static readonly int[] Reusable = { CardId.Tales, CardId.Spoils, CardId.Woes };
        private static readonly int[] SpoilsNames = { CardId.Deception, CardId.Wanted, CardId.Spoils, CardId.Morrian, CardId.Vengeance };
        private static readonly int[] Fusions = { CardId.Mu, CardId.Ilia, CardId.Sol };
        private static readonly int[] ForestNames =
        {
            CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.Rucia, CardId.AzaminaElzette,
            CardId.Diabellze, CardId.Rciela, CardId.Diabell, CardId.Silvera
        };

        private static readonly SemaphoreSlim AzaminaSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private MainPhase _packet;
        private Choice _choice;
        private Step _committed;
        private Position _expected;
        private int _searchCount, _divergences, _alternatives, _depth, _summons;
        private bool _normalSpent, _spellPlayed, _witchTuner, _deceptionSpent, _fusionSpent;
        private bool _blackSummoned, _magicianSummoned, _morrianReset, _vengeanceUsed;
        private ClientCard _spentOmni;
        private ChainInfo _queenTalesRecovery;
        private bool _abyssSpent, _disPaterSpent, _quetzalcoatlSpent;

        private struct Body
        {
            public int Id, Name, Zone, Level, Attack;
            public bool Tuner, Synchro, FaceUp, Disabled, Dark, InAttack, Caster, Illusion, LightCaster, Fiend;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, Removed, Back;
            public List<Body> Field;
            public HashSet<int> Activated, GraveUsed, Negated;
            public Dictionary<int, Body> Definitions;
            public HashSet<int> Spells, Traps;
            public bool Normal, Search, Draw, DarkLock, WitchTuner, MorrianReset, VengeanceUsed;
            public bool NoSpecial, NoSpellCost, BanishMonsters, SkillDrain, GraveLock, Battle;
            public bool Maxx, Fuwalos, Purulia, Nyalus, SpentBaronne;
            public bool SpellPlayed, DeceptionUp, TributeSpent, BlackSummoned, MagicianSummoned, FusionSpent;
            public bool GazeSet, SpoilsSet, WantedSet, DeceptionReturns;
            public bool SolCanClear, LockDisplaced;
            public int SearchBlockers;
            public int DefendingAttack;
            public int Turn, Summons, EnemyLife, EnemyCards, EnemyMonsters, FlipTargets, Life;
            public int Risk, RivalDraws, UnknownDraws, RemovedThreats;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Removed = new List<int>(Removed);
                copy.Back = new List<int>(Back);
                copy.Field = new List<Body>(Field);
                copy.Activated = new HashSet<int>(Activated);
                copy.GraveUsed = new HashSet<int>(GraveUsed);
                return copy;
            }

            public bool Has(int id) { return Field.Any(c => c.Id == id && c.FaceUp); }
            public bool Live(int id) { return Field.Any(c => c.Id == id && c.FaceUp && !c.Disabled); }
            public bool Access(int id) { return Hand.Contains(id) || Back.Contains(id); }
            public bool Fresh(int id) { return !Activated.Contains(id) && !Negated.Contains(id); }
            public bool Room { get { return Field.Count(c => c.Zone < 5) < 5; } }
            public bool BackRoom { get { return Back.Count(i => i != CardId.Witch) < 5; } }
            public bool Pressure { get { return Maxx || Fuwalos || Purulia || Nyalus; } }
            public bool CanSend(int id)
            {
                if (MorrianReset && id == CardId.Morrian)
                    return false;
                return Spells.Contains(id) || Traps.Contains(id) ? !NoSpellCost : !BanishMonsters;
            }
            public IEnumerable<int> Costs
            {
                get { return Back.Concat(Hand).Where(i => (Spells.Contains(i) || Traps.Contains(i)) && CanSend(i)); }
            }
            public bool CanHallow
            {
                get { return !DarkLock && !NoSpecial && SpoilsNames.Any(i => Access(i) && CanSend(i)); }
            }
            public bool Protected
            {
                get { return Access(CardId.CalledByTheGrave) || Live(CardId.Ilia) || Live(CardId.Baronne) && !SpentBaronne; }
            }

            public bool Matches(Position actual)
            {
                return Turn == actual.Turn && Search == actual.Search && DarkLock == actual.DarkLock
                    && Pressure == actual.Pressure && NoSpellCost == actual.NoSpellCost && EnemyCards == actual.EnemyCards
                    && Normal == actual.Normal && DeceptionUp == actual.DeceptionUp && TributeSpent == actual.TributeSpent
                    && Hand.OrderBy(i => i).SequenceEqual(actual.Hand.OrderBy(i => i))
                    && Grave.OrderBy(i => i).SequenceEqual(actual.Grave.OrderBy(i => i))
                    && Extra.OrderBy(i => i).SequenceEqual(actual.Extra.OrderBy(i => i))
                    && Deck.OrderBy(i => i).SequenceEqual(actual.Deck.OrderBy(i => i))
                    && Removed.OrderBy(i => i).SequenceEqual(actual.Removed.OrderBy(i => i))
                    && Back.OrderBy(i => i).SequenceEqual(actual.Back.OrderBy(i => i))
                    && Field.Count == actual.Field.Count && Field.All(c => actual.Field.Any(a => a.Id == c.Id
                        && a.Name == c.Name && a.Level == c.Level && a.Tuner == c.Tuner && a.Disabled == c.Disabled));
            }
        }

        private sealed class PickIntent
        {
            public int Source, Hint, Target;
            public CardLocation Location;
        }

        private sealed class Step
        {
            public readonly ExecutorType Kind;
            public readonly int Id;
            public readonly CardLocation From;
            public readonly int Description;
            public int FiliaMode;
            public int Target, Payment, Partner;
            public bool ChainWanted;
            public int[] Materials = new int[0];
            public readonly List<PickIntent> Prompts = new List<PickIntent>();

            public Step(ExecutorType kind, int id, CardLocation from, int desc = -1)
            {
                Kind = kind;
                Id = id;
                From = from;
                Description = desc;
            }

            public void Pick(int source, int hint, int id, CardLocation location)
            {
                Prompts.Add(new PickIntent { Source = source, Hint = hint, Target = id, Location = location });
            }
        }

        private sealed class Choice
        {
            public Offer Match;
            public Step First;
            public Position After;
            public int Score, Alternatives, Depth;
        }

        private static bool SearchBlocker(ClientCard card)
        {
            return card.Controller == 1 && card.Location == CardLocation.MonsterZone && card.IsFaceup()
                && !card.IsDisabled() && card.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh);
        }

        private static bool SolCanSend(ClientCard card)
        {
            return SearchBlocker(card) && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeMonsterTarget();
        }

        private bool GraveLocked()
        {
            return Enemy.HasInSpellZone(CardId.Necrovalley, true, true)
                || Bot.HasInSpellZone(CardId.Necrovalley, true, true);
        }

        private Position Observe()
        {
            if (!Bot.DeckTrackingActive || Bot.Hand.Count > 60 || Bot.ExtraDeck.Count > 15
                || Bot.Hand.Any(c => c == null || !MainNames.Contains(c.Id))
                || Bot.ExtraDeck.Any(c => c == null || !ExtraNames.Contains(c.Id)))
                return null;
            var opposing = Enemy.GetFaceupMonsters();
            var state = new Position
            {
                Turn = Duel.Turn, Life = Bot.LifePoints, EnemyLife = Enemy.LifePoints,
                EnemyCards = Enemy.GetFieldCount(), EnemyMonsters = Enemy.GetMonsterCount(),
                DefendingAttack = opposing.Where(c => c.IsAttack() && !c.IsMonsterDangerous())
                    .Select(c => c.GetAttackPower()).DefaultIfEmpty(-1).First(),
                FlipTargets = opposing.Count(c => !c.HasType(CardType.Link | CardType.Token)),
                SearchBlockers = opposing.Count(SearchBlocker), SolCanClear = opposing.Any(SolCanSend),
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Back = Bot.GetSpells().Select(c => c.Id).ToList(), Deck = new List<int>(), Field = new List<Body>(),
                Definitions = new Dictionary<int, Body>(), Spells = new HashSet<int>(), Traps = new HashSet<int>(),
                Activated = new HashSet<int>(MainNames.Concat(ExtraNames).Where(Used)), GraveUsed = new HashSet<int>(MainNames.Concat(ExtraNames).Where(UsedGrave)),
                Negated = new HashSet<int>(), Normal = !_normalSpent, Search = DefaultCheckWhetherBotCanSearch(),
                Draw = DefaultCheckWhetherBotCanDraw(), Summons = _summons, DarkLock = _darkLocked, WitchTuner = _witchTuner,
                SpentBaronne = _spentOmni != null, MorrianReset = _morrianReset, VengeanceUsed = _vengeanceUsed,
                Battle = Duel.MainPhase.CanBattlePhase,
                SpellPlayed = _spellPlayed, BlackSummoned = _blackSummoned, MagicianSummoned = _magicianSummoned,
                TributeSpent = _deceptionSpent, FusionSpent = _fusionSpent,
                DeceptionUp = Bot.HasInSpellZone(CardId.Deception, true, true),
                GazeSet = Bot.HasInSpellZone(CardId.Gaze), SpoilsSet = Bot.HasInSpellZone(CardId.Spoils),
                WantedSet = Bot.HasInSpellZone(CardId.Wanted),
                NoSpellCost = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand),
                BanishMonsters = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                GraveLock = GraveLocked(),
                SkillDrain = Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                NoSpecial = opposing.Any(c => !c.IsDisabled()
                    && c.IsCode(CardId.FossilDyna, CardId.Kristya, CardId.VanityFiend)),
                Maxx = enemyResolvedEffectIdList.Contains(CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Nyalus = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus)
            };
            foreach (int id in MainNames.Concat(ExtraNames))
            {
                var data = YGOSharp.OCGWrapper.NamedCard.Get(id);
                if (data == null)
                    return null;
                if (MainNames.Contains(id))
                {
                    int count = Bot.GetCardCountInDeck(id);
                    if (count < 0 || count > 3)
                        return null;
                    state.Deck.AddRange(Enumerable.Repeat(id, count));
                }
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    state.Negated.Add(id);
                if (data.HasType(CardType.Spell))
                    state.Spells.Add(id);
                if (data.HasType(CardType.Trap))
                    state.Traps.Add(id);
                state.Definitions[id] = new Body
                {
                    Id = id, Name = id, FaceUp = true, Level = data.Level, Attack = data.Attack,
                    Tuner = data.HasType(CardType.Tuner), Synchro = data.HasType(CardType.Synchro),
                    Dark = data.Attribute == (int)CardAttribute.Dark,
                    LightCaster = data.Attribute == (int)CardAttribute.Light && data.Race == (int)CardRace.SpellCaster,
                    Fiend = data.Race == (int)CardRace.Fiend,
                    Illusion = data.Race == (int)CardRace.Illusion,
                    Caster = data.Race == (int)CardRace.SpellCaster || data.Race == (int)CardRace.Illusion
                };
            }
            if ((Bot.Deck.Count != 0 && state.Deck.Count != Bot.Deck.Count)
                || !state.Definitions[CardId.Magician].Dark || state.Definitions[CardId.Mu].Level != 6
                || Fusions.Any(id => !state.Definitions[id].Dark || state.Definitions[id].Level / 4 != 1)
                || !state.Definitions[CardId.Rciela].Tuner || !state.Definitions[CardId.Silvy].Tuner
                || state.Definitions[CardId.TriEdge].Tuner || state.Definitions[CardId.Elzette].Level != 2)
                return null;
            for (int zone = 0; zone < Bot.MonsterZone.Length; ++zone)
            {
                var c = Bot.MonsterZone[zone];
                if (c == null)
                    continue;
                state.Field.Add(new Body
                {
                    Id = c.Id, Name = c.CurrentCode, Zone = zone, FaceUp = c.IsFaceup(), Level = c.Level,
                    Attack = c.GetAttackPower(), InAttack = c.IsAttack(), Tuner = c.IsTuner(),
                    Synchro = c.HasType(CardType.Synchro), Disabled = DefaultCheckWhetherCardIsNegated(c),
                    LightCaster = c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.SpellCaster),
                    Fiend = c.HasRace(CardRace.Fiend),
                    Illusion = c.HasRace(CardRace.Illusion),
                    Caster = c.HasRace(CardRace.SpellCaster | CardRace.Illusion), Dark = c.HasAttribute(CardAttribute.Dark)
                });
            }
            return state;
        }



        private static Step Act(int id, CardLocation from, int index = 0)
        {
            return new Step(ExecutorType.Activate, id, from, index < 0 ? 0 : id * 16 + index);
        }

        private static int Available(Position s, params int[] order)
        {
            return order.FirstOrDefault(id => s.Deck.Contains(id) && !s.Access(id) && !s.Has(id));
        }

        // A Deck search lock does not stop WANTED returning a released
        // Diabellstar from the GY. Necrovalley filters that source separately.
        private static bool CanTakeWanted(Position s, int id)
        {
            return !s.Hand.Contains(id) && !s.Has(id)
                && (s.Search && s.Deck.Contains(id) || !s.GraveLock && s.Grave.Contains(id));
        }

        private static int WantedTarget(Position s)
        {
            // WANTED may return the Black Witch just released for Deception.
            foreach (int id in new[] { CardId.BlackWitch, CardId.Vengeance })
                if (CanTakeWanted(s, id))
                    return id;
            return 0;
        }

        private static int CostPrice(Position s, int id)
        {
            if (id == CardId.Gaze || id == CardId.Hallowed || id == CardId.Deception || id == CardId.Wanted)
                return s.DarkLock ? 3 : 15;
            if (id == CardId.Tales && !s.GraveUsed.Contains(id))
                return 0;
            if (id == CardId.Morrian || id == CardId.Spoils && !s.GraveUsed.Contains(id))
                return 1;
            if (id == CardId.Witch && s.Back.Contains(id))
                return 2;
            if (id == CardId.CalledByTheGrave)
                return 12;
            return id == CardId.InfiniteImpermanence ? 7 : 4;
        }

        private static IEnumerable<Step> Refresh(Position s)
        {
            if (!s.GraveLock && !s.DarkLock && s.Grave.Contains(CardId.Hallowed)
                && !s.GraveUsed.Contains(CardId.Hallowed) && !s.Negated.Contains(CardId.Hallowed))
            {
                foreach (int id in Fusions.Concat(new[] { CardId.AzaminaElzette }))
                {
                    if (!s.Grave.Contains(id) || id == CardId.AzaminaElzette && s.Has(CardId.Mu))
                        continue;
                    Step recover = Act(CardId.Hallowed, CardLocation.Grave, 1);
                    recover.Target = id;
                    yield return recover;
                }
            }
            if (!s.NoSpecial && s.Room && !s.GraveLock)
            {
                foreach (int id in new[] { CardId.Silvy, CardId.Rucia })
                {
                    if (s.GraveUsed.Contains(id) || !s.Grave.Contains(id) || s.Negated.Contains(id))
                        continue;
                    foreach (int target in new[] { CardId.Rciela, CardId.Silvera, CardId.Diabell })
                    {
                        if (!s.Grave.Contains(target))
                            continue;
                        Step revive = Act(id, CardLocation.Grave, id == CardId.Silvy ? 1 : 2);
                        revive.Target = target;
                        yield return revive;
                    }
                }
            }
            if (s.Draw && !s.GraveLock && s.Grave.Contains(CardId.Wanted) && !s.GraveUsed.Contains(CardId.Wanted)
                && !s.Negated.Contains(CardId.Wanted) && !s.Has(CardId.Mu))
            {
                foreach (int id in new[] { CardId.Deception, CardId.Spoils, CardId.Morrian })
                {
                    if (!s.Grave.Contains(id) && !s.Removed.Contains(id))
                        continue;
                    Step cycle = Act(CardId.Wanted, CardLocation.Grave, 1);
                    cycle.Target = id;
                    yield return cycle;
                }
            }
        }

        private static IEnumerable<Body> Materials(Position s)
        {
            foreach (Body body in s.Field.Where(c => c.FaceUp))
                yield return body;
            foreach (int id in s.Hand.Distinct())
            {
                Body body = s.Definitions[id];
                body.Zone = -1;
                yield return body;
            }
        }

        private static IEnumerable<Step> FusionsFrom(Position s, int source, CardLocation zone)
        {
            // Hallowed sends Sinful Spoils at resolution. Real Fusion effects
            // instead need an Illusion and the particular race/attribute partner.
            if (s.NoSpecial || s.DarkLock || s.Negated.Contains(source))
                yield break;
            if (source == CardId.Spoils && s.Field.Any(c => c.Id == CardId.Mu && c.FaceUp && !c.Tuner && c.Level == 6)
                && s.Field.Any(c => c.FaceUp && c.Tuner && c.Level == 4) && !s.Has(CardId.Baronne)
                && s.Extra.Contains(CardId.Baronne) && !s.Battle)
                yield break;
            foreach (int fusion in Fusions)
            {
                if (!s.Extra.Contains(fusion) || s.Has(fusion) || fusion == CardId.Sol && s.EnemyCards == 0
                    || fusion == CardId.Mu && !s.Fresh(fusion))
                    continue;
                if (source == CardId.Hallowed)
                {
                    if (!s.Room || !s.CanHallow)
                        continue;
                    foreach (int payment in SpoilsNames.Where(i => s.Access(i) && s.CanSend(i)))
                    {
                        Step pay = Act(source, zone);
                        pay.Payment = payment;
                        pay.Target = fusion;
                        pay.ChainWanted = payment == CardId.Wanted && s.Hand.Contains(payment) && s.Fresh(payment)
                            && s.Back.Count(i => i != CardId.Witch) <= 3 && WantedTarget(s) != 0;
                        yield return pay;
                    }
                    continue;
                }
                List<Body> pool = Materials(s).ToList();
                foreach (Body illusion in pool.Where(c => c.Illusion))
                foreach (Body partner in pool.Where(c => fusion == CardId.Sol ? c.Fiend : c.LightCaster))
                {
                    if (!s.Room && illusion.Zone < 0 && partner.Zone < 0)
                        continue;
                    Step fuse = Act(source, zone, source == CardId.AzaminaElzette ? 1 : -1);
                    fuse.Payment = illusion.Id;
                    fuse.Partner = partner.Id;
                    fuse.Materials = new[] { illusion.Zone, partner.Zone };
                    fuse.Target = fusion;
                    yield return fuse;
                }
            }
        }

        private static IEnumerable<Step> SpoilsEngine(Position s)
        {
            bool canRecycle = !s.GraveLock && s.Grave.Contains(CardId.Hallowed)
                && !s.GraveUsed.Contains(CardId.Hallowed) && (s.Grave.Contains(CardId.Mu) || s.Has(CardId.Mu));
            bool holdWanted = !s.DarkLock && s.Extra.Contains(CardId.Ilia)
                && (canRecycle || s.Access(CardId.Hallowed));
            if (s.Hand.Contains(CardId.Wanted) && s.Fresh(CardId.Wanted) && s.BackRoom && !holdWanted)
            {
                foreach (int id in new[] { CardId.BlackWitch, CardId.Vengeance })
                {
                    if (!CanTakeWanted(s, id))
                        continue;
                    Step search = Act(CardId.Wanted, CardLocation.Hand);
                    search.Target = id;
                    yield return search;
                }
            }
            if (!s.NoSpecial && s.Room && s.Hand.Contains(CardId.BlackWitch) && !s.BlackSummoned)
            {
                var payments = s.Field.Where(c => c.FaceUp && ForestNames.Contains(c.Id) && c.Level <= 4).Select(c => c.Id)
                    .Concat(s.Hand.Where(i => i != CardId.BlackWitch && i != CardId.Gaze && i != CardId.Diabellze))
                    .Concat(s.Back).Distinct().Where(s.CanSend);
                foreach (int cost in payments.OrderBy(i => i == CardId.Elzette && s.Has(i) ? -1 :
                    i == CardId.Witch && s.Back.Contains(i) ? 0 : i == CardId.Tales ? 1 : CostPrice(s, i) + 2).Take(3))
                    yield return new Step(ExecutorType.SpSummon, CardId.BlackWitch, CardLocation.Hand) { Payment = cost };
            }
            if (!s.DarkLock && !s.NoSpecial && s.SpellPlayed && !s.MagicianSummoned
                && s.Extra.Contains(CardId.Magician) && (s.Access(CardId.Gaze) || s.Search && s.Deck.Contains(CardId.Gaze)))
            {
                foreach (Body body in s.Field.Where(c => c.FaceUp && c.Caster && !c.Illusion && c.Dark && c.Level >= 6))
                {
                    yield return new Step(ExecutorType.SpSummon, CardId.Magician, CardLocation.Extra)
                    {
                        Payment = body.Id, Materials = new[] { body.Zone }
                    };
                }
            }
            if (!s.DarkLock && !s.Negated.Contains(CardId.Deception) && s.Access(CardId.Deception))
            {
                if (!s.DeceptionUp && (s.Back.Contains(CardId.Deception) || s.BackRoom))
                    yield return Act(CardId.Deception, s.Back.Contains(CardId.Deception) ? CardLocation.SpellZone : CardLocation.Hand, -1);
                if (s.DeceptionUp && !s.TributeSpent && s.Search && !s.Access(CardId.Hallowed) && s.Deck.Contains(CardId.Hallowed))
                {
                    // Releasing a spent Synchro opens a Main Monster Zone for
                    // the later Vengeance revival and makes Silvy live. Keep
                    // hand traps if an on-field searcher has already paid off.
                    bool spent = s.Has(CardId.Magician) || s.Has(CardId.Diabell)
                        || s.Has(CardId.Rciela) && s.Grave.Contains(CardId.AzaminaElzette);
                    foreach (Body tribute in Materials(s).Where(c => c.Level > 0 && (!spent || c.Zone >= 0)
                        && (c.Id == CardId.Magician || c.Id == CardId.Rciela
                        || c.Id == CardId.Diabell || c.Id == CardId.AshBlossomJoyousSpring || ForestNames.Contains(c.Id) && c.Level <= 4))
                        .OrderBy(c => c.Id == CardId.Magician ? 0 : c.Id == CardId.Rciela ? 1 : c.Id == CardId.Diabell ? 2 : 3).Take(3))
                    {
                        Step search = Act(CardId.Deception, CardLocation.SpellZone);
                        search.Payment = tribute.Id;
                        search.Target = CardId.Hallowed;
                        search.Materials = new[] { tribute.Zone };
                        yield return search;
                    }
                }
            }
            if (s.Hand.Contains(CardId.Hallowed) && s.BackRoom)
                foreach (Step step in FusionsFrom(s, CardId.Hallowed, CardLocation.Hand))
                    yield return step;
            if (s.Live(CardId.AzaminaElzette) && !s.FusionSpent)
                foreach (Step step in FusionsFrom(s, CardId.AzaminaElzette, CardLocation.MonsterZone))
                    yield return step;
            if (s.Hand.Contains(CardId.Spoils) && s.Fresh(CardId.Spoils) && s.BackRoom
                && s.Field.Any(c => c.FaceUp && (c.Caster || c.Fiend)))
                foreach (Step step in FusionsFrom(s, CardId.Spoils, CardLocation.Hand))
                    yield return step;
            if (!s.DarkLock && !s.NoSpecial && s.Battle && s.EnemyCards > 0 && s.Hand.Contains(CardId.Gaze)
                && s.Extra.Contains(CardId.Dragoon) && s.Fresh(CardId.Gaze)
                && (s.Has(CardId.Magician) || !s.GraveLock && s.Grave.Contains(CardId.Magician) && s.Room))
                yield return Act(CardId.Gaze, CardLocation.Hand);
        }

        private static IEnumerable<Step> Plays(Position s)
        {
            bool two = s.Field.Any(c => c.FaceUp && !c.Tuner && c.Level == 2);
            bool tuner = s.Field.Any(c => c.FaceUp && c.Tuner && (c.Level == 4 || c.Level == 6));
            bool caster = s.Field.Any(c => c.FaceUp && c.Caster);
            if (!s.NoSpecial)
            {
                foreach (Body a in s.Field.Where(c => c.FaceUp && c.Tuner && c.Level > 0))
                foreach (Body b in s.Field.Where(c => c.FaceUp && !c.Tuner && c.Level > 0))
                foreach (int id in s.Extra.Distinct().Where(i => s.Definitions[i].Synchro))
                {
                    Body def = s.Definitions[id];
                    if (def.Level != a.Level + b.Level || s.Has(id) || def.Dark && s.DarkLock
                        || id == CardId.Silvera && s.FlipTargets == 0 || id == CardId.GoldenCloudBeastMalong
                        || b.Id == CardId.Ilia && s.Live(CardId.Ilia) && (s.Has(CardId.Mu) || !s.Battle))
                        continue;
                    if (id == CardId.Rciela && s.Fresh(id) && s.Search && !s.SkillDrain && s.Costs.Any())
                    {
                        int[] goals = s.DarkLock ? (b.Id == CardId.AzaminaElzette
                            ? new[] { CardId.Tales, CardId.Elzette, CardId.Woes }
                            : new[] { CardId.Diabellze, CardId.AzaminaElzette, CardId.Woes })
                            : new[] { CardId.Witch, CardId.AzaminaElzette, CardId.Diabellze, CardId.Woes };
                        foreach (int cost in s.Costs.Distinct().OrderBy(i => CostPrice(s, i)).Take(2))
                        foreach (int target in goals.Where(i => s.Deck.Contains(i) && !s.Access(i) && !s.Has(i)).Take(3))
                            yield return new Step(ExecutorType.SpSummon, id, CardLocation.Extra)
                            {
                                Materials = new[] { a.Zone, b.Zone }, Payment = cost, Target = target
                            };
                    }
                    else
                        yield return new Step(ExecutorType.SpSummon, id, CardLocation.Extra)
                        {
                            Materials = new[] { a.Zone, b.Zone }
                        };
                }
            }
            foreach (Step step in Refresh(s))
                yield return step;
            if (s.Search && s.Hand.Contains(CardId.Witch) && s.Fresh(CardId.Witch) && !s.Back.Contains(CardId.Witch))
            {
                foreach (int id in new[] { CardId.Elzette, CardId.AzaminaElzette, CardId.Diabellze, CardId.Astellar, CardId.Silvy })
                {
                    if (!s.Deck.Contains(id) || s.Has(id) || s.Hand.Contains(id) || !s.Fresh(id)
                        || id == CardId.Astellar && !s.Normal || id == CardId.Silvy && (!s.Normal || !s.Pressure))
                        continue;
                    Step step = Act(CardId.Witch, CardLocation.Hand, -1);
                    step.Target = id;
                    yield return step;
                }
            }
            if (s.Search && s.Access(CardId.Tales) && caster && s.Fresh(CardId.Tales))
            {
                foreach (int id in new[] { CardId.AzaminaElzette, CardId.Diabellze, CardId.Elzette, CardId.Rucia })
                {
                    if (!s.Deck.Contains(id) || s.Has(id) || s.Hand.Contains(id) || !s.Fresh(id))
                        continue;
                    Step step = Act(CardId.Tales, s.Back.Contains(CardId.Tales) ? CardLocation.SpellZone : CardLocation.Hand, -1);
                    step.Target = id;
                    yield return step;
                }
            }
            // Filia chooses the card before offering the mode. Summoning
            // from Deck does not require the ability to add cards to hand.
            // Both offers may coexist. Spending a set copy frees a zone and
            // keeps the other copy available as a send cost.
            foreach (CardLocation from in new[] { CardLocation.SpellZone, CardLocation.Hand })
            {
                if (!s.Fresh(CardId.Filia) || !(from == CardLocation.Hand ? s.Hand : s.Back).Contains(CardId.Filia)
                    || from == CardLocation.Hand && s.Back.Count(i => i != CardId.Witch) >= 5)
                    continue;
                int search = s.Grave.Contains(CardId.Vengeance) ? Available(s, CardId.Diabellze)
                    : Available(s, CardId.Vengeance, CardId.Diabellze);
                foreach (int target in new[] { CardId.Vengeance, CardId.Diabellze })
                {
                    if (!s.Deck.Contains(target) || s.Hand.Contains(target) || s.Has(target))
                        continue;
                    if (!s.NoSpecial && s.Field.Count == 0 && s.EnemyMonsters > 0 && s.Room)
                    {
                        Step summon = Act(CardId.Filia, from, -1);
                        summon.Target = target;
                        summon.FiliaMode = 1152;
                        yield return summon;
                    }
                    if (s.Search && search == target)
                    {
                        Step add = Act(CardId.Filia, from, -1);
                        add.Target = target;
                        add.FiliaMode = 1190;
                        yield return add;
                    }
                }
            }
            if (s.Normal && s.Room)
            {
                foreach (int id in s.Hand.Distinct().Where(ForestNames.Contains))
                {
                    if (id == CardId.Silvy || id == CardId.Astellar || s.Definitions[id].Level <= 4
                        && (s.Access(CardId.Tales) || s.Definitions[id].Tuner && two || !s.Definitions[id].Tuner && tuner))
                        yield return new Step(ExecutorType.Summon, id, CardLocation.Hand);
                }
            }
            if (!s.NoSpecial && s.Room)
            {
                if (s.Live(CardId.Astellar) && s.Fresh(CardId.Astellar))
                {
                    int target = s.Fresh(CardId.Silvy) ? Available(s, CardId.Silvy, CardId.Rucia)
                        : Available(s, CardId.Rucia, CardId.Silvy);
                    if (target != 0)
                    foreach (int cost in s.Costs.Distinct().OrderBy(i => CostPrice(s, i)).Take(2))
                    {
                        Step recruit = Act(CardId.Astellar, CardLocation.MonsterZone);
                        recruit.Target = target;
                        recruit.Payment = cost;
                        yield return recruit;
                    }
                }
                if (s.Hand.Contains(CardId.Elzette) && s.Fresh(CardId.Elzette))
                {
                    foreach (int cost in s.Costs.Distinct().OrderBy(i => CostPrice(s, i)).Take(2))
                    foreach (int id in new[] { CardId.Silvy, CardId.Diabellze, CardId.Rucia })
                    {
                        if (s.Search && (!s.Deck.Contains(id) || s.Hand.Contains(id) || s.Has(id)
                            || id == CardId.Silvy && (!s.Normal || !s.Fresh(id))))
                            continue;
                        Step summon = Act(CardId.Elzette, CardLocation.Hand);
                        summon.Payment = cost;
                        summon.Target = s.Search ? id : 0;
                        yield return summon;
                        if (!s.Search)
                            break;
                    }
                }
                if (s.Hand.Contains(CardId.AzaminaElzette) && s.Fresh(CardId.AzaminaElzette)
                    && !(s.Live(CardId.Rciela) && s.Back.Contains(CardId.Tales) && s.Fresh(CardId.Tales)
                        && s.Search && s.Deck.Contains(CardId.Diabellze) && !s.Hand.Contains(CardId.Diabellze)
                        && !s.GraveLock))
                {
                    foreach (int target in s.Hand.Distinct().Where(ForestNames.Contains))
                    {
                        Step reveal = Act(CardId.AzaminaElzette, CardLocation.Hand);
                        reveal.Target = target;
                        yield return reveal;
                    }
                }
                if (s.Hand.Contains(CardId.Rucia) && s.Fresh(CardId.Rucia) && s.Field.Any(c => c.FaceUp && ForestNames.Contains(c.Name)))
                    yield return Act(CardId.Rucia, CardLocation.Hand);
                if (s.Hand.Contains(CardId.Diabellze) && s.Fresh(CardId.Diabellze) && !s.Has(CardId.Diabellze))
                {
                    foreach (int cost in s.Costs.Distinct().OrderBy(i => CostPrice(s, i)).Take(3))
                    {
                        Step summon = Act(CardId.Diabellze, CardLocation.Hand);
                        summon.Payment = cost;
                        yield return summon;
                    }
                }
                if (!s.Has(CardId.Vengeance) && !s.VengeanceUsed && !s.Negated.Contains(CardId.Vengeance)
                    && (s.Hand.Contains(CardId.Vengeance) || !s.GraveLock && s.Grave.Contains(CardId.Vengeance)))
                {
                    IEnumerable<int> pool = s.GraveLock ? s.Hand : s.Grave.Concat(s.Hand);
                    int spell = pool.OrderByDescending(i => i == CardId.Filia).FirstOrDefault(s.Spells.Contains);
                    int trap = pool.OrderByDescending(i => i == CardId.Curse).FirstOrDefault(s.Traps.Contains);
                    if (spell != 0 && trap != 0)
                    {
                        Step revenge = Act(CardId.Vengeance,
                            s.Grave.Contains(CardId.Vengeance) ? CardLocation.Grave : CardLocation.Hand);
                        revenge.Payment = trap;
                        revenge.Target = spell;
                        yield return revenge;
                    }
                }
            }
            foreach (Step step in SpoilsEngine(s))
                yield return step;
        }
        private static bool AddFromDeck(Position s, Step play, int source, int id)
        {
            if (!s.Search || id == 0 || !s.Deck.Remove(id))
                return false;
            play.Pick(source, source == CardId.Filia ? HintMsg.OperateCard : HintMsg.AddToHand, id, CardLocation.Deck);
            s.Hand.Add(id);
            s.Activated.Add(source);
            return true;
        }

        private static void Send(Position s, Step play, int id, CardLocation from)
        {
            bool banish = s.Spells.Contains(id) || s.Traps.Contains(id) ? s.NoSpellCost : s.BanishMonsters;
            (banish ? s.Removed : s.Grave).Add(id);
            if (id == CardId.Curse && (from == CardLocation.Hand || from == CardLocation.Deck) && s.Fresh(id)
                && !s.GraveUsed.Contains(id) && AddFromDeck(s, play, id, CardId.Filia))
                s.GraveUsed.Add(id);
        }

        private static bool Pay(Position s, Step play)
        {
            int id = play.Payment;
            bool field = s.Back.Contains(id);
            if (s.NoSpellCost || !(field ? s.Back : s.Hand).Remove(id))
                return false;
            CardLocation from = field ? CardLocation.SpellZone : CardLocation.Hand;
            play.Pick(play.Id, HintMsg.ToGrave, id, from);
            Send(s, play, id, from);
            return true;
        }

        private static void Enter(Position s, Step play, int id, CardLocation from, bool disabled = false)
        {
            Body c = s.Definitions[id];
            c.Zone = Enumerable.Range(0, 5).First(i => !s.Field.Any(t => t.Zone == i));
            c.Disabled = disabled || s.Negated.Contains(id) || s.SkillDrain;
            c.InAttack = true;
            s.Field.Add(c);
            if (++s.Summons == 5 && (!s.Live(CardId.Baronne) || s.SpentBaronne))
                s.Risk += s.Hand.Count == 0 ? 22 : 13;
            if (s.Maxx && from != (CardLocation)0)
                s.RivalDraws++;
            if ((from == CardLocation.Deck || from == CardLocation.Extra) && s.Fuwalos
                || (from == CardLocation.Hand || from == (CardLocation)0) && s.Purulia
                || from == CardLocation.Grave && s.Nyalus)
                s.RivalDraws++;
            if (c.Disabled || !s.Fresh(id))
                return;
            if (id == CardId.Silvy)
            {
                bool two = s.Field.Any(t => t.FaceUp && t.Level == 2 && !t.Tuner);
                int target = s.Pressure && s.Deck.Contains(CardId.Woes) && !s.Access(CardId.Woes) ? CardId.Woes
                    : !two && !s.Costs.Any() && s.Fresh(CardId.Witch) && !s.Hand.Contains(CardId.AzaminaElzette)
                    ? Available(s, CardId.Witch, CardId.Tales, CardId.Woes)
                    : Available(s, CardId.Tales, CardId.Woes, CardId.Witch, CardId.Spoils);
                AddFromDeck(s, play, id, target);
            }
            if (id == CardId.BlackWitch && s.BackRoom)
            {
                bool tribute = !s.DarkLock && !s.TributeSpent && !s.Access(CardId.Hallowed);
                int set = tribute ? Available(s, CardId.Deception, CardId.Morrian, CardId.Spoils)
                    : Available(s, CardId.Morrian, CardId.Spoils, CardId.Deception);
                if (set != 0 && s.Deck.Remove(set))
                {
                    s.Activated.Add(id);
                    s.Back.Add(set);
                    if (set == CardId.Spoils)
                        s.SpoilsSet = true;
                    play.Pick(id, HintMsg.Set, set, CardLocation.Deck);
                }
            }
            if (id == CardId.Magician)
                AddFromDeck(s, play, id, Available(s, CardId.Gaze));
            if (id == CardId.Mu)
            {
                int target = s.Fresh(CardId.Wanted) ? Available(s, CardId.Wanted, CardId.Morrian, CardId.Deception)
                    : Available(s, CardId.Morrian, CardId.Spoils, CardId.Deception);
                AddFromDeck(s, play, id, target);
            }
            if (id == CardId.Sol && s.EnemyCards > 0)
            {
                s.RemovedThreats++;
                if (s.SearchBlockers == 1 && s.SolCanClear)
                    s.LockDisplaced = true;
            }
            if (id == CardId.Diabellze)
            {
                int target = s.Deck.Contains(CardId.Filia) && !s.Access(CardId.Filia) && !s.Access(CardId.Vengeance)
                    ? Available(s, CardId.Curse, CardId.Vengeance, CardId.Spoils)
                    : Available(s, CardId.Vengeance, CardId.Curse, CardId.Morrian);
                if (target != 0 && s.Deck.Remove(target))
                {
                    s.Activated.Add(id);
                    play.Pick(id, HintMsg.ToGrave, target, CardLocation.Deck);
                    Send(s, play, target, CardLocation.Deck);
                }
            }
        }

        private static void ResolveCosts(Position s, Step play)
        {
            // These are follow-up triggers after the chain. Live prompts and the next
            // observation still decide whether the reset and revival actually happened.
            int id = play.Payment;
            if (id != 0 && (play.Id == CardId.Diabellze || play.Id == CardId.Elzette
                || play.Id == CardId.Astellar || play.Id == CardId.Rciela))
            {
                if (Reusable.Contains(id) && !s.Negated.Contains(id) && !s.GraveUsed.Contains(id)
                    && s.Back.Count(i => i != CardId.Witch) < 5 && s.Grave.Remove(id))
                {
                    s.Back.Add(id);
                    s.GraveUsed.Add(id);
                }
                if (s.Room && !s.NoSpecial && !s.GraveLock && !s.Negated.Contains(CardId.Astellar)
                    && !s.GraveUsed.Contains(CardId.Astellar) && s.Grave.Remove(CardId.Astellar))
                {
                    s.GraveUsed.Add(CardId.Astellar);
                    Enter(s, play, CardId.Astellar, CardLocation.Grave);
                }
            }
            if (s.Field.Any(c => c.FaceUp && c.Illusion && c.Level >= 5)
                && !s.GraveLock && s.Fresh(CardId.Morrian) && !s.GraveUsed.Contains(CardId.Morrian)
                && s.Back.Count(i => i != CardId.Witch) < 5 && s.Grave.Remove(CardId.Morrian))
            {
                s.Back.Add(CardId.Morrian);
                s.MorrianReset = true;
                s.GraveUsed.Add(CardId.Morrian);
            }
        }

        private static bool Climb(Position s, Step play)
        {
            int id = play.Id;
            if (!s.Extra.Remove(id))
                return false;
            Body tuner = s.Field.First(c => c.Zone == play.Materials[0]);
            Body other = s.Field.First(c => c.Zone == play.Materials[1]);
            s.Field.Remove(tuner);
            s.Field.Remove(other);
            Send(s, play, tuner.Id, CardLocation.MonsterZone);
            Send(s, play, other.Id, CardLocation.MonsterZone);
            if (!s.Room)
                return false;
            Enter(s, play, id, CardLocation.Extra);
            if (s.Live(id))
            {
                if (id == CardId.Rciela && play.Payment != 0
                    && (!Pay(s, play) || !AddFromDeck(s, play, id, play.Target)))
                    return false;
                if (id == CardId.Diabell && tuner.Synchro && !s.GraveLock && s.Fresh(id))
                {
                    int target = s.Grave.Where(i => s.Spells.Contains(i) || s.Traps.Contains(i))
                        .OrderBy(i => i == CardId.Tales ? 0 : i == CardId.Witch ? 1 :
                            i == CardId.CalledByTheGrave ? 2 : i == CardId.Morrian ? 9 : 4).FirstOrDefault();
                    if (target != 0)
                    {
                        s.Grave.Remove(target);
                        s.Hand.Add(target);
                        play.Pick(id, HintMsg.AddToHand, target, CardLocation.Grave);
                        s.Activated.Add(id);
                    }
                }
                if (id == CardId.TriEdge && s.Draw && tuner.Level + other.Level == 6
                    && (tuner.Level == 4 || other.Level == 4) && s.Activated.Add(id))
                    s.UnknownDraws++;
                if (id == CardId.Baronne)
                    s.SpentBaronne = false;
                if (id == CardId.Silvera)
                {
                    s.RemovedThreats += s.FlipTargets;
                    s.FlipTargets = 0;
                    if (s.SearchBlockers > 0)
                        s.LockDisplaced = true;
                }
            }
            if (!s.BanishMonsters && (other.Id == CardId.AzaminaElzette || tuner.Id == CardId.AzaminaElzette)
                && !s.GraveUsed.Contains(CardId.AzaminaElzette) && !s.Negated.Contains(CardId.AzaminaElzette))
            {
                int reward;
                if (s.DarkLock)
                    reward = Available(s, CardId.Spoils, CardId.Morrian, CardId.Vengeance);
                else if (s.Access(CardId.Deception) || s.Access(CardId.Hallowed) || s.Access(CardId.Wanted)
                    || s.Hand.Contains(CardId.BlackWitch))
                    reward = Available(s, CardId.Morrian, CardId.Spoils, CardId.Wanted);
                else if (id == CardId.Diabell && s.Hand.Contains(CardId.Diabellze) && !s.Access(CardId.Witch)
                    && s.Extra.Contains(CardId.Magician) && s.Deck.Contains(CardId.BlackWitch))
                    reward = Available(s, CardId.Wanted, CardId.Deception, CardId.Spoils);
                else
                    reward = Available(s, CardId.Deception, CardId.Wanted, CardId.Spoils);
                if (AddFromDeck(s, play, CardId.AzaminaElzette, reward))
                    s.GraveUsed.Add(CardId.AzaminaElzette);
            }
            return true;
        }

        private static Position Resolve(Position before, Step play)
        {
            Position s = before.Copy();
            int id = play.Id;
            if (s.Spells.Contains(id))
                s.SpellPlayed = true;
            if (id == CardId.Hallowed || id == CardId.Deception || id == CardId.Wanted || id == CardId.Magician
                || id == CardId.BlackWitch || id == CardId.Gaze || id == CardId.Spoils
                || id == CardId.AzaminaElzette && play.From == CardLocation.MonsterZone)
            {
                if (!ResolveSpoils(s, play))
                    return null;
            }
            else if (play.Kind == ExecutorType.SpSummon)
            {
                if (!Climb(s, play))
                    return null;
            }
            else if (play.Kind == ExecutorType.Summon)
            {
                if (!s.Normal || !s.Hand.Remove(id))
                    return null;
                s.Normal = false;
                Enter(s, play, id, (CardLocation)0);
            }
            else if (id == CardId.Witch && play.From == CardLocation.SpellZone)
            {
                int index = s.Field.FindIndex(t => t.Id == play.Target && t.FaceUp && !t.Tuner);
                if (index < 0)
                    return null;
                Body c = s.Field[index];
                c.Tuner = true;
                s.Field[index] = c;
                s.WitchTuner = true;
                play.Pick(id, HintMsg.Target, c.Id, CardLocation.MonsterZone);
            }
            else if (id == CardId.Filia && play.FiliaMode == 1152)
            {
                if (s.NoSpecial || s.Field.Count != 0 || s.EnemyMonsters == 0
                    || !(play.From == CardLocation.Hand ? s.Hand : s.Back).Remove(id) || !s.Deck.Remove(play.Target))
                    return null;
                s.Activated.Add(id);
                play.Pick(id, HintMsg.OperateCard, play.Target, CardLocation.Deck);
                Enter(s, play, play.Target, CardLocation.Deck);
                Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Witch || id == CardId.Tales || id == CardId.Filia)
            {
                if (!(play.From == CardLocation.Hand ? s.Hand : s.Back).Remove(id)
                    || !AddFromDeck(s, play, id, play.Target))
                    return null;
                if (id == CardId.Witch)
                {
                    s.Back.Add(id);
                    s.DarkLock = true;
                }
                else
                    Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Astellar)
            {
                if (!Pay(s, play) || !s.Deck.Remove(play.Target))
                    return null;
                s.Activated.Add(id);
                play.Pick(id, HintMsg.SpSummon, play.Target, CardLocation.Deck);
                Enter(s, play, play.Target, CardLocation.Deck);
            }
            else if (id == CardId.Vengeance)
            {
                foreach (int cost in new[] { play.Target, play.Payment })
                {
                    CardLocation from = s.GraveLock || !s.Grave.Contains(cost) ? CardLocation.Hand : CardLocation.Grave;
                    if (!(from == CardLocation.Hand ? s.Hand : s.Grave).Remove(cost))
                        return null;
                    s.Removed.Add(cost);
                    play.Pick(id, cost == play.Target ? HintMsg.Remove : 0, cost, from);
                }
                if (!(play.From == CardLocation.Grave ? s.Grave : s.Hand).Remove(id))
                    return null;
                Enter(s, play, id, play.From);
                s.VengeanceUsed = true;
                if (play.Target == CardId.Filia)
                {
                    for (int i = 0; i < s.Field.Count; ++i)
                    {
                        Body c = s.Field[i];
                        if (c.Id == CardId.Diabell || c.Id == CardId.Diabellze || c.Id == CardId.Vengeance)
                        {
                            c.Attack += 500;
                            s.Field[i] = c;
                        }
                    }
                }
            }
            else if (play.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id) || !s.Grave.Remove(play.Target))
                    return null;
                s.GraveUsed.Add(id);
                s.Extra.Add(play.Target);
                play.Pick(id, HintMsg.ToDeck, play.Target, CardLocation.Grave);
                Enter(s, play, id, CardLocation.Grave, true);
            }
            else
            {
                if (play.Payment != 0 && !Pay(s, play))
                    return null;
                int body = id == CardId.AzaminaElzette ? play.Target : id;
                if (!s.Hand.Remove(body))
                    return null;
                if (id == CardId.AzaminaElzette)
                    play.Pick(id, HintMsg.SpSummon, body, CardLocation.Hand);
                Enter(s, play, body, CardLocation.Hand);
                s.Activated.Add(id);
                if (id == CardId.Elzette && play.Target != 0 && !AddFromDeck(s, play, id, play.Target))
                    return null;
            }
            ResolveCosts(s, play);
            return s;
        }

        private static bool TakeBody(Position s, int id, int zone)
        {
            if (zone < 0)
                return s.Hand.Remove(id);
            return s.Field.RemoveAll(c => c.Zone == zone && c.Id == id && c.FaceUp) == 1;
        }

        private static bool TakeWanted(Position s, Step play, int id)
        {
            if (!s.GraveLock && s.Grave.Remove(id))
            {
                s.Hand.Add(id);
                s.Activated.Add(CardId.Wanted);
                play.Pick(CardId.Wanted, HintMsg.AddToHand, id, CardLocation.Grave);
                return true;
            }
            return s.Search && AddFromDeck(s, play, CardId.Wanted, id);
        }

        private static bool ResolveSpoils(Position s, Step play)
        {
            int id = play.Id, target = play.Target, cost = play.Payment;
            if (id == CardId.BlackWitch)
            {
                if (!s.Hand.Remove(id) || !s.CanSend(cost))
                    return false;
                CardLocation from;
                if (s.Has(cost) && ForestNames.Contains(cost))
                {
                    if (s.Field.RemoveAll(c => c.Id == cost && c.FaceUp) != 1)
                        return false;
                    from = CardLocation.MonsterZone;
                }
                else if (s.Back.Remove(cost))
                {
                    from = CardLocation.SpellZone;
                    if (cost == CardId.Deception)
                        s.DeceptionUp = false;
                }
                else if (s.Hand.Remove(cost))
                    from = CardLocation.Hand;
                else
                    return false;
                play.Pick(id, HintMsg.ToGrave, cost, from);
                // The inherent procedure sends a card but activates no monster
                // effect. Tales and Spoils therefore do not reset from this send.
                Send(s, play, cost, from);
                s.BlackSummoned = true;
                Enter(s, play, id, CardLocation.Hand);
            }
            else if (id == CardId.Magician)
            {
                if (!s.SpellPlayed || s.DarkLock || !s.Extra.Remove(id) || !TakeBody(s, cost, play.Materials[0]) || !s.Room)
                    return false;
                s.Removed.Add(cost);
                s.MagicianSummoned = true;
                play.Pick(id, HintMsg.Remove, cost, CardLocation.MonsterZone);
                Enter(s, play, id, CardLocation.Extra);
            }
            else if (id == CardId.Gaze)
            {
                bool field = s.Has(CardId.Magician);
                if (s.DarkLock || !s.Extra.Remove(CardId.Dragoon) || !s.Hand.Remove(id)
                    || !(field ? s.Field.RemoveAll(c => c.Id == CardId.Magician) == 1 : s.Grave.Remove(CardId.Magician))
                    || !s.Room)
                    return false;
                s.Extra.Add(CardId.Magician);
                play.Pick(id, HintMsg.ToDeck, CardId.Magician, field ? CardLocation.MonsterZone : CardLocation.Grave);
                play.Pick(id, HintMsg.SpSummon, CardId.Dragoon, CardLocation.Extra);
                s.Activated.Add(id);
                Enter(s, play, CardId.Dragoon, CardLocation.Extra);
                Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Deception)
            {
                if (play.Description == 0)
                {
                    if (play.From == CardLocation.Hand)
                    {
                        if (!s.Hand.Remove(id))
                            return false;
                        s.Back.Add(id);
                    }
                    s.DeceptionUp = true;
                }
                else
                {
                    CardLocation from = play.Materials[0] < 0 ? CardLocation.Hand : CardLocation.MonsterZone;
                    if (!TakeBody(s, cost, play.Materials[0]))
                        return false;
                    Send(s, play, cost, from);
                    play.Pick(id, HintMsg.Release, cost, from);
                    s.TributeSpent = true;
                    if (!AddFromDeck(s, play, id, target))
                        return false;
                }
            }
            else if (id == CardId.Wanted && play.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id))
                    return false;
                s.Removed.Add(id);
                CardLocation from = s.Grave.Contains(target) ? CardLocation.Grave : CardLocation.Removed;
                if (!(from == CardLocation.Grave ? s.Grave : s.Removed).Remove(target))
                    return false;
                play.Pick(id, HintMsg.ToDeck, target, from);
                s.GraveUsed.Add(id);
                s.Deck.Add(target);
                if (target == CardId.Deception)
                    s.DeceptionReturns = false;
                s.UnknownDraws++;
            }
            else if (id == CardId.Wanted)
            {
                if (!s.Hand.Remove(id) || !TakeWanted(s, play, target))
                    return false;
                Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Hallowed && play.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id) || !s.Grave.Remove(target))
                    return false;
                play.Pick(id, HintMsg.ToDeck, target, CardLocation.Grave);
                (Fusions.Contains(target) ? s.Extra : s.Deck).Add(target);
                s.GraveUsed.Add(id);
                s.Hand.Add(id);
            }
            else if (id == CardId.Hallowed)
            {
                if (!s.Hand.Remove(id) || !s.CanSend(cost) || !s.Extra.Remove(target) || s.DarkLock)
                    return false;
                // WANTED resolves first as CL2. Its face-up card is still on
                // the field at CL1 and is sent only once, during resolution.
                if (play.ChainWanted)
                {
                    int wanted = WantedTarget(s);
                    if (wanted == 0 || !s.Hand.Remove(CardId.Wanted) || !TakeWanted(s, play, wanted))
                        return false;
                    s.Back.Add(CardId.Wanted);
                }
                bool field = s.Back.Contains(cost);
                if (!(field ? s.Back : s.Hand).Remove(cost) || !s.Room)
                    return false;
                if (cost == CardId.Deception && field && s.DeceptionUp)
                {
                    s.DeceptionUp = false;
                    s.DeceptionReturns = true;
                }
                CardLocation from = field ? CardLocation.SpellZone : CardLocation.Hand;
                play.Pick(id, HintMsg.SpSummon, target, CardLocation.Extra);
                play.Pick(id, HintMsg.ToGrave, cost, from);
                Send(s, play, cost, from);
                Enter(s, play, target, CardLocation.Extra);
                Send(s, play, id, CardLocation.SpellZone);
            }
            else
            {
                if (s.DarkLock || !s.Extra.Remove(target) || !TakeBody(s, cost, play.Materials[0])
                    || !TakeBody(s, play.Partner, play.Materials[1]) || !s.Room)
                    return false;
                play.Pick(id, HintMsg.SpSummon, target, CardLocation.Extra);
                for (int i = 0; i < 2; ++i)
                {
                    int material = i == 0 ? cost : play.Partner;
                    CardLocation from = play.Materials[i] < 0 ? CardLocation.Hand : CardLocation.MonsterZone;
                    play.Pick(id, HintMsg.FusionMaterial, material, from);
                    Send(s, play, material, from);
                }
                if (id == CardId.Spoils)
                {
                    if (!s.Hand.Remove(id))
                        return false;
                    s.Activated.Add(id);
                    Send(s, play, id, CardLocation.SpellZone);
                }
                else
                    s.FusionSpent = true;
                Enter(s, play, target, CardLocation.Extra);
            }
            return true;
        }

        private static int Evaluate(Position s)
        {
            int value = s.Hand.Count * 5 + s.UnknownDraws * 8 + (s.Normal ? 4 : 0);
            bool queen = s.Live(CardId.Diabell), witch = s.Live(CardId.Diabellze);
            bool revenge = s.Live(CardId.Vengeance), omni = s.Live(CardId.Baronne) && !s.SpentBaronne;
            bool partner = queen && (witch || revenge) || witch && revenge;
            int damage = 0;
            bool doubleDamage = s.Live(CardId.Ilia);
            foreach (Body body in s.Field.Where(c => c.FaceUp))
            {
                value += body.Disabled ? 2 : 5 + Math.Min(8, body.Attack / 400);
                if (body.InAttack)
                {
                    bool boosted = doubleDamage && (body.Id == CardId.Mu || body.Id == CardId.Sol || body.Id == CardId.AzaminaElzette);
                    damage += Math.Max(0, body.Attack) * (boosted ? 2 : 1);
                }
            }
            if (queen)
                value += s.Costs.Any() && !s.NoSpecial ? 52 : 26;
            // Under a resolved search and draw lock, combine exposed starters
            // into a protected Synchro rather than leaving both easy to attack.
            if (!s.Search && !s.Draw && s.Live(CardId.Rciela))
                value += 16;
            if (omni)
                value += 95;
            if (witch)
                value += partner ? 45 : 18;
            if (revenge && s.Life > 1)
                value += partner ? 79 : 41;
            if (s.Live(CardId.Ilia))
                value += 84;
            if (s.Live(CardId.Mu) && s.Grave.Contains(CardId.Rciela))
                value += 24;
            if (s.Live(CardId.Dragoon))
                value += s.Hand.Count > 0 ? 93 : 42;
            if (s.Access(CardId.Gaze) && (s.Has(CardId.Magician) || !s.GraveLock && s.Grave.Contains(CardId.Magician))
                && s.Extra.Contains(CardId.Dragoon))
                value += s.Room || s.Has(CardId.Magician) ? 58 : 26;
            if (s.Access(CardId.Morrian))
                value += 25;
            if (s.Access(CardId.Woes) && !s.NoSpecial)
                value += 36;
            if (s.Access(CardId.Spoils) && !s.NoSpecial)
                value += 23;
            if (s.Access(CardId.CalledByTheGrave))
                value += 18;
            if (s.Access(CardId.InfiniteImpermanence))
                value += 14;
            if (s.Access(CardId.Tales))
                value += 8;
            if (s.Grave.Contains(CardId.Rciela) && s.Grave.Contains(CardId.Silvy)
                && !s.GraveUsed.Contains(CardId.Silvy) && !s.GraveLock)
                value += 10;
            if (!s.Battle && s.Live(CardId.Diabellze) && s.Live(CardId.Vengeance))
                value -= 12 * s.Field.Count(c => c.Id == CardId.Silvy || c.Id == CardId.Rucia);
            if (s.DeceptionReturns)
                value += 5;
            if (!s.DarkLock && s.CanHallow && s.Access(CardId.Hallowed))
                value += 20;
            if (s.EnemyCards != 0)
                value += 37 * s.RemovedThreats + (omni ? 14 : 0) + (revenge ? 17 : 0);
            // Sol sends without destroying, while Silvera can flip multiple
            // search blockers. Do not actually allow any new search until the
            // next observed packet confirms the restriction has gone away.
            if (s.LockDisplaced && !s.Search && s.Draw)
                value += 86;
            if (s.Battle && s.EnemyMonsters == 0)
                value += damage >= s.EnemyLife ? 3000 - s.Summons : Math.Min(50, damage / 250);
            return value - s.Risk - 89 * s.RivalDraws;
        }

        // Compare lines by what can survive the next response. The extra
        // Magician/tribute window is safer with protection. Without that cover,
        // convert the spent Synchro directly and take WANTED from Mu.
        private static int Timing(Position s, Step p)
        {
            int id = p.Id;
            if (id == CardId.Filia && p.FiliaMode == 1152 && s.Battle && s.EnemyMonsters == 1
                && s.DefendingAttack >= 0 && s.Definitions[p.Target].Attack - s.DefendingAttack >= s.EnemyLife)
                return p.Target == CardId.Vengeance ? 3500 : 3000;
            if (s.Pressure)
                return 0;
            if (id == CardId.Silvera && s.FlipTargets >= 2)
                return 24 * s.FlipTargets;
            if (id == CardId.Silvy && p.Kind == ExecutorType.Summon && s.Fresh(id))
                return 48;
            if (id == CardId.Witch)
            {
                if (s.Has(CardId.Silvy) && p.Target == CardId.AzaminaElzette)
                    return 50;
                if (s.Live(CardId.Ilia) || s.Live(CardId.Baronne) && !s.Access(CardId.Hallowed))
                    return p.Target == (s.Activated.Contains(CardId.Elzette) ? CardId.Diabellze : CardId.Elzette) ? 70 : 0;
                if (s.Normal && !s.Has(CardId.Silvy) && p.Target == CardId.Elzette)
                    return 40;
                if (s.Access(CardId.Hallowed) || s.Has(CardId.Mu) || s.Access(CardId.Deception))
                    return -75;
            }
            if (id == CardId.Tales)
            {
                int follow = s.DarkLock && s.Grave.Contains(CardId.AzaminaElzette)
                    ? CardId.Elzette : s.Hand.Contains(CardId.AzaminaElzette) ? CardId.Diabellze : CardId.AzaminaElzette;
                return p.Target == follow ? 65 : 0;
            }
            if (id == CardId.Elzette && p.Kind == ExecutorType.Activate)
            {
                int value = p.Target == (s.Normal && !s.Has(CardId.Silvy) ? CardId.Silvy : CardId.Diabellze) ? 60 : 0;
                if (p.Payment == CardId.Witch && s.Back.Contains(CardId.Witch)
                    || p.Payment == CardId.Spoils && !s.GraveUsed.Contains(CardId.Spoils))
                    value += 30;
                return value - CostPrice(s, p.Payment);
            }
            if (id == CardId.AzaminaElzette && p.From == CardLocation.Hand && p.Target == id)
                return 48;
            if (id == CardId.Rciela && p.Payment != 0)
            {
                bool elzette = s.Has(CardId.Elzette);
                // After Witch, if Tales is interrupted, Diabellze needs
                // another payment. With only Tales, secure the level two
                // Illusion first and keep Queen available through that window.
                bool secureQueen = s.DarkLock && elzette && p.Payment == CardId.Tales
                    && s.Costs.Count() == 1 && !s.GraveUsed.Contains(CardId.Tales)
                    && s.Extra.Contains(CardId.Diabell) && !s.GraveLock && !s.BanishMonsters
                    && s.Fresh(CardId.AzaminaElzette) && s.Deck.Contains(CardId.AzaminaElzette);
                int target = secureQueen ? CardId.AzaminaElzette
                    : s.DarkLock ? (elzette ? CardId.Diabellze : CardId.Tales)
                    : elzette && (s.Protected || s.Access(CardId.Gaze) || s.Access(CardId.Wanted)
                        || s.Hand.Contains(CardId.BlackWitch)) ? CardId.AzaminaElzette : CardId.Witch;
                int access = p.Target == target ? 55 : 0;
                if (p.Target == CardId.AzaminaElzette && target == p.Target && !s.DarkLock && s.Protected && elzette
                    && s.Extra.Contains(CardId.Magician) && s.Extra.Contains(CardId.Dragoon)
                    && s.Deck.Contains(CardId.Wanted) && s.Deck.Contains(CardId.BlackWitch))
                    access += 54;
                return access + (p.Payment == CardId.Tales ? 12 : 0) - CostPrice(s, p.Payment);
            }
            if (id == CardId.Diabell && s.Has(CardId.Rciela) && s.Grave.Contains(CardId.Tales))
                return 58;
            if (id == CardId.Deception)
            {
                if (p.Payment == CardId.Magician)
                    return 80;
                if (s.Has(CardId.BlackWitch) && s.Extra.Contains(CardId.Magician) && s.SpellPlayed)
                    return -40;
                if (p.Payment == CardId.Rciela || p.Payment == CardId.Diabell)
                    return 48;
                if (p.Payment != 0 && ForestNames.Contains(p.Payment) && s.Field.Count <= 2)
                    return -55;
                return 12;
            }
            if (id == CardId.Hallowed)
            {
                if (p.From == CardLocation.Grave)
                    return p.Target == CardId.Mu ? 72 : 0;
                // With search blocked, exposing Deception gains no tribute
                // search and offers a removal window before Hallowed resolves.
                if (p.Target == CardId.Sol && s.SolCanClear && !s.Search && p.Payment == CardId.Deception
                    && s.Hand.Contains(CardId.Deception) && !s.Back.Contains(CardId.Deception))
                    return 36;
                if (p.Target == CardId.Mu && s.Grave.Contains(CardId.Rciela)
                    && s.Grave.Contains(CardId.Silvy) && !s.GraveUsed.Contains(CardId.Silvy))
                    return 52;
                // WANTED resolves before either Fusion. Keep its timing
                // bonus on Sol when Sol can remove the only search blocker.
                if (p.ChainWanted && !s.Search && s.Draw && !s.SkillDrain && s.SolCanClear
                    && s.SearchBlockers == 1 && s.Extra.Contains(CardId.Sol) && !s.Negated.Contains(CardId.Sol))
                    return p.Target == CardId.Sol ? 80 : 0;
                if (p.Target == CardId.Ilia && (p.ChainWanted || p.Payment == CardId.Vengeance && s.Has(CardId.Diabellze)))
                    return 80;
                if (p.Payment == CardId.Morrian && s.Hand.Contains(CardId.Diabellze))
                    return -64;
            }
            if (id == CardId.Wanted)
            {
                if (p.From == CardLocation.Hand && !s.Search && !s.GraveLock && s.Grave.Contains(p.Target))
                    return 5;
                if (p.From == CardLocation.Grave)
                    return s.Has(CardId.Vengeance) && p.Target == CardId.Deception ? 14 : -18;
                if (s.Access(CardId.Hallowed) || s.Has(CardId.Mu) || s.Grave.Contains(CardId.Hallowed)
                    && s.Grave.Contains(CardId.Mu) && !s.GraveUsed.Contains(CardId.Hallowed))
                    return -67;
                return p.Target == CardId.BlackWitch && s.Has(CardId.Diabell) ? 64 : 0;
            }
            if (id == CardId.BlackWitch)
            {
                if (s.Has(CardId.Baronne) && s.Has(CardId.Ilia))
                    return p.Payment == CardId.Elzette && s.Has(CardId.Elzette)
                        || p.Payment == CardId.Witch && s.Back.Contains(CardId.Witch) ? 62 : 0;
                if (s.Has(CardId.Diabell) && p.Payment == CardId.Tales)
                    return 68;
            }
            if (id == CardId.Magician)
                return s.TributeSpent && s.Access(CardId.Witch) ? -55 : s.Extra.Contains(CardId.Dragoon) ? 70 : 0;
            if (id == CardId.Baronne && s.Has(CardId.Mu))
                return 72;
            if (id == CardId.Silvy && p.From == CardLocation.Grave && s.Has(CardId.Mu))
                return 38;
            if (id == CardId.Diabellze)
            {
                if (!s.DarkLock && s.Grave.Contains(CardId.Hallowed) && s.Grave.Contains(CardId.Mu)
                    && !s.GraveUsed.Contains(CardId.Hallowed) && !s.GraveLock && !s.Has(CardId.Ilia))
                    return -15;
                if (s.Has(CardId.Mu) || s.Access(CardId.Wanted) && !s.Has(CardId.Baronne))
                    return -48;
                if (s.Hand.Contains(CardId.BlackWitch) && !s.BlackSummoned)
                    return -38;
                return p.Payment == CardId.Morrian ? 54 : Reusable.Contains(p.Payment)
                    && !s.GraveUsed.Contains(p.Payment) ? 36 : 0;
            }
            if (id == CardId.Vengeance && s.Access(CardId.Hallowed) && !s.Has(CardId.Ilia))
                return -60;
            return 0;
        }

        private sealed class Branch
        {
            public Position Board, FirstResult;
            public Step First;
            public int Value, Safety, Potential;
        }

        private sealed class Offer
        {
            public readonly ClientCard Card;
            public readonly CardLocation From;
            public readonly int Id, Controller, Description;
            public readonly ExecutorType Kind;

            public Offer(ClientCard card, ExecutorType kind, int description)
            {
                Card = card;
                Id = card.Id;
                Controller = card.Controller;
                From = card.Location;
                Description = description;
                Kind = kind;
            }

            // During search only frozen values participate. The live object is
            // used once when the engine visits the proposed command.
            public bool Accepts(Step action)
            {
                return Controller == 0 && action.Kind == Kind && action.Id == Id
                    && action.From == From && Description == action.Description;
            }
        }

        private List<Offer> Offers(MainPhase main)
        {
            var offers = new List<Offer>();
            foreach (ClientCard c in main.SummonableCards)
                offers.Add(new Offer(c, ExecutorType.Summon, -1));
            foreach (ClientCard c in main.SpecialSummonableCards)
                offers.Add(new Offer(c, ExecutorType.SpSummon, -1));
            for (int i = 0; i < main.ActivableCards.Count && i < main.ActivableDescs.Count; ++i)
            {
                ClientCard c = main.ActivableCards[i];
                if (!DefaultCheckWhetherCardIsNegated(c))
                    offers.Add(new Offer(c, ExecutorType.Activate, main.ActivableDescs[i]));
            }
            return offers;
        }

        private Choice Search(MainPhase main)
        {
            const int limitMs = 145, maxDepth = 22, maxNodes = 680, maxCandidates = 56, width = 8;
            Stopwatch watch = Stopwatch.StartNew();
            // A prediction belongs only to the next offer, even when waiting
            // for a planner slot exhausts that offer's budget.
            Position prior = _expected;
            _expected = null;
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
            {
                budget.CancelAfter(limitMs);
                bool acquired = false;
                try
                {
                    acquired = AzaminaSlots.Wait(Math.Max(0, limitMs - (int)watch.ElapsedMilliseconds), budget.Token);
                    if (!acquired)
                        return null;
                    Position root = Observe();
                    if (root == null)
                        return null;
                    if (prior != null && !prior.Matches(root))
                        _divergences++;
                    _searchCount++;
                    List<Offer> offers = Offers(main);
                    var best = new Choice { Score = Evaluate(root) };
                    var frontier = new List<Branch> { new Branch { Board = root } };
                    int nodes = 0;
                    for (int d = 0; d < maxDepth && frontier.Count != 0 && nodes < maxNodes; d++)
                    {
                        var next = new List<Branch>();
                        foreach (Branch branch in frontier)
                        {
                            foreach (Step play in Plays(branch.Board))
                            {
                                if (budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                                    return null;
                                if (d == 0 && !offers.Any(o => o.Accepts(play)))
                                    continue;
                                if (next.Count >= maxCandidates || ++nodes > maxNodes)
                                    break;
                                Position after = Resolve(branch.Board, play);
                                if (after == null)
                                    continue;
                                if (d == 0)
                                    best.Alternatives++;
                                var candidate = new Branch
                                {
                                    Board = after, First = branch.First ?? play, FirstResult = branch.FirstResult ?? after,
                                    Safety = d == 0 ? Timing(root, play) : branch.Safety
                                };
                                candidate.Value = Evaluate(after) + candidate.Safety;
                                candidate.Potential = candidate.Value + (d == 0 ? 0 : Timing(branch.Board, play));
                                next.Add(candidate);
                                if (candidate.Value > best.Score)
                                {
                                    best.Score = candidate.Value;
                                    best.First = candidate.First;
                                    best.After = candidate.FirstResult;
                                    best.Depth = d + 1;
                                }
                            }
                            if (next.Count >= maxCandidates || nodes >= maxNodes)
                                break;
                        }
                        frontier = next.OrderByDescending(c => c.Potential).Take(width).ToList();
                    }
                    if (best.First != null)
                        best.Match = offers.FirstOrDefault(o => o.Accepts(best.First));
                    _alternatives = best.Alternatives;
                    _depth = best.Depth;
                    return budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs ? null : best;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (acquired)
                        AzaminaSlots.Release();
                }
            }
        }

        private bool IsIdleOffer()
        {
            MainPhase main = Duel.MainPhase;
            if (main == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || AI.SelectingEffectYn || CurrentTiming != -1 || Duel.SolvingChainIndex != 0)
                return false;
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            return Type == ExecutorType.Activate && main.ActivableCards.Contains(Card);
        }

        private static bool ImpermTarget(ClientCard card)
        {
            return !card.IsDisabled() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget();
        }

        // A Quick-Play offer can precede the first idle command. Wait for
        // the actual Main Phase menu before committing WANTED into Abyss.
        private bool WaitForImperm()
        {
            return Card.Location == CardLocation.Hand && !IsIdleOffer() && !_abyssSpent && Bot.GetFieldCount() == 0
                && (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1)
                && Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.Abyss && ImpermTarget(c))
                && Bot.Hand.Any(c => c.Id == CardId.InfiniteImpermanence && !DefaultTrapWillBeNegated(c));
        }

        private bool CanReachDragoon()
        {
            return !_darkLocked && !_magicianSummoned && !Used(CardId.Gaze)
                && Bot.HasInExtra(CardId.Magician) && Bot.HasInExtra(CardId.Dragoon)
                && (Backrow(CardId.Gaze) || Searchable(CardId.Gaze))
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Magician) && !DefaultCheckWhetherCardIdIsNegated(CardId.Gaze)
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        // Magician banishes Black Witch before searching Gaze. That gives
        // Dis Pater a card to return even when neither player has one yet.
        private bool BanishForGaze()
        {
            return _spellPlayed && !Backrow(CardId.Gaze) && CanReachDragoon();
        }

        private ClientCard MonsterInterruption(IList<ClientCard> monsters, IList<ClientCard> targets, bool blackWitch)
        {
            // Dis Pater negates by returning our card, but only destroys
            // with theirs. Quetzalcoatl must give up another Synchro.
            var pater = _disPaterSpent ? null : targets.FirstOrDefault(c => c.Id == CardId.DisPater);
            if (pater != null && (Bot.Banished.Count > 0 || blackWitch && BanishForGaze()))
                return pater;
            var quetz = _quetzalcoatlSpent ? null : targets.FirstOrDefault(c => c.Id == CardId.Quetzalcoatl
                && monsters.Any(other => other != c && other.HasRace(CardRace.Dragon) && other.HasType(CardType.Synchro)));
            return quetz ?? (Enemy.Banished.Count > 0 ? pater : null);
        }

        private bool SoleElzettePayment()
        {
            MainPhase main = Duel.MainPhase;
            if (_normalSpent || Used(CardId.Elzette) || Used(CardId.Silvy) || !Searchable(CardId.Silvy)
                || DefaultCheckWhetherBotWillBeBanished(Card) || Costs().Any(c => c != Card && !DefaultCheckWhetherBotWillBeBanished(c))
                || main.SummonableCards.Any(c => c.Id == CardId.Silvy && !DefaultCheckWhetherCardIsNegated(c)))
                return false;
            Step elzette = Act(CardId.Elzette, CardLocation.Hand);
            return Offers(main).Any(o => o.Accepts(elzette));
        }

        // Imperm loses its from-hand window as soon as a starter is placed.
        // Prioritize restrictions that make both Witch and Tales unavailable.
        private bool ClearBlocker()
        {
            if (!IsIdleOffer() || !Ready() || Card.Location != CardLocation.Hand || Bot.GetFieldCount() != 0)
                return false;
            bool forest = Bot.Hand.Any(c => ForestNames.Contains(c.Id) || c.Id == CardId.Witch || c.Id == CardId.Filia);
            bool blackWitch = Duel.MainPhase.SpecialSummonableCards.Any(c => c.Controller == 0
                && c.Location == CardLocation.Hand && c.Id == CardId.BlackWitch && !DefaultCheckWhetherCardIsNegated(c))
                && BlackWitchCosts().Any(c => c != Card && !DefaultCheckWhetherBotWillBeBanished(c));
            // Abyss can negate WANTED itself. Against Dis Pater alone the
            // spell can resolve first, leaving the field empty for Imperm.
            if (!forest && !blackWitch && (_abyssSpent || !Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0
                && c.Location == CardLocation.Hand && c.Id == CardId.Wanted && !DefaultCheckWhetherCardIsNegated(c))
                || !CanAddWanted() || ReserveWanted()))
                return false;
            var monsters = Enemy.GetFaceupMonsters();
            var targets = monsters.Where(ImpermTarget).ToList();
            ClientCard target = forest ? targets.Where(c => c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh,
                CardId.Phantasmal, CardId.Kristya, CardId.FossilDyna, CardId.VanityFiend))
                .OrderBy(c => c.IsCode(CardId.Phantasmal) ? 1 : 0).FirstOrDefault() : null;
            if (target == null && !_abyssSpent)
                target = targets.FirstOrDefault(c => c.IsCode(CardId.Abyss));
            if (forest || blackWitch)
            {
                ClientCard interruption = MonsterInterruption(monsters, targets, blackWitch);
                if (target == null)
                    target = interruption;
                // Neither field-targeting negate can reach Elzette in hand.
                else if (interruption == null && !blackWitch && target.IsCode(CardId.Abyss, CardId.Phantasmal)
                    && SoleElzettePayment())
                    return false;
            }
            if (target == null)
                return false;
            AI.SelectCard(target);
            return true;
        }

        private bool PlanOffer()
        {
            if (!IsIdleOffer() || _lifetime.IsCancellationRequested)
                return false;
            if (_packet != Duel.MainPhase)
            {
                _packet = Duel.MainPhase;
                _committed = null;
                _choice = Search(_packet);
            }
            Choice choice = _choice;
            if (choice == null || choice.Match == null || _lifetime.IsCancellationRequested)
                return false;
            Offer match = choice.Match;
            Step step = choice.First;
            if (match.Card != Card || match.Id != Card.Id || match.Controller != Card.Controller
                || match.From != Card.Location || match.Description != ActivateDescription
                || match.Kind != Type || !match.Accepts(step))
                return false;
            if (step.Kind == ExecutorType.SpSummon && (step.Id == CardId.BlackWitch || step.Id == CardId.Magician))
            {
                PickIntent payment = step.Prompts.FirstOrDefault(p => p.Source == step.Id);
                if (payment == null)
                    return false;
                ClientCard cost = Bot.Hand.Concat(Bot.GetSpells()).Concat(Bot.GetFaceupMonsters())
                    .FirstOrDefault(c => c.Controller == 0 && c.Location == payment.Location && c.Id == payment.Target);
                if (cost == null || step.Id == CardId.BlackWitch && DefaultCheckWhetherBotWillBeBanished(cost))
                    return false;
                AI.SelectCard(cost);
                step.Prompts.Remove(payment);
            }
            else if (step.Kind == ExecutorType.SpSummon && step.Materials.Length > 0)
            {
                var picks = step.Materials.Select(zone => Bot.MonsterZone[zone]).ToList();
                if (picks.Any(c => c == null || c.Controller != 0 || !c.IsFaceup()) || picks.Distinct().Count() != 2
                    || !Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), Card.Level > 0 ? Card.Level : Card.Data.Level, 1, 1, false, false)
                        .Any(pair => pair.Count == 2 && picks.All(pair.Contains)))
                    return false;
                AI.SelectMaterials(picks);
            }
            _expected = choice.After;
            _committed = step;
            _packet = null;
            _choice = null;
            return true;
        }


        private bool IdleEngine(ExecutorType kind, int id)
        {
            if (kind == ExecutorType.SpSummon || kind == ExecutorType.Summon)
                return true;
            if (kind != ExecutorType.Activate)
                return false;
            if (id == CardId.Vengeance && Card.Location == CardLocation.MonsterZone || id == CardId.Baronne)
                return false;
            return ForestNames.Contains(id) || id == CardId.Deception || id == CardId.Wanted || id == CardId.Hallowed
                || id == CardId.Witch || id == CardId.Tales || id == CardId.Filia || id == CardId.Vengeance
                || id == CardId.Spoils;
        }

        // The inherited Forest routines remain the fallback for unmatched
        // commands, chains and timeouts. Do not start another line after a
        // deliberate stop under draw pressure or a complete established board.
        private void LimitFallbacks(int start)
        {
            for (int i = start; i < Executors.Count; ++i)
            {
                CardExecutor old = Executors[i];
                if (old.Type != ExecutorType.Activate && old.Type != ExecutorType.Summon && old.Type != ExecutorType.SpSummon)
                    continue;
                Executors[i] = new CardExecutor(old.Type, old.CardId, () =>
                {
                    if (_choice != null && _choice.First == null && _choice.Alternatives > 0
                        && _packet == Duel.MainPhase && IsIdleOffer() && IdleEngine(old.Type, old.CardId))
                        return false;
                    if (old.Type == ExecutorType.Activate)
                    {
                        if (old.CardId == CardId.Diabell && PreserveQueenCost())
                            return false;
                        if (old.CardId == CardId.Vengeance && Card.Location == CardLocation.MonsterZone && AnsweredMonster())
                            return false;
                        if ((old.CardId == CardId.Baronne || old.CardId == CardId.Ilia || old.CardId == CardId.Dragoon)
                            && BarePlacement())
                            return false;
                    }
                    return old.Func == null || old.Func();
                });
            }
        }

        private bool LiveNibiru(int chainIndex)
        {
            if (chainIndex < 1 || chainIndex > Duel.CurrentChainInfo.Count || Duel.NegatedChainIndexList.Contains(chainIndex))
                return false;
            ChainInfo link = Duel.CurrentChainInfo[chainIndex - 1];
            return link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.Hand
                && link.IsActivateCode(_CardId.NibiruThePrimalBeing);
        }

        private bool PendingNibiru()
        {
            return Duel.SolvingChainIndex == 0 && Enumerable.Range(1, Duel.CurrentChainInfo.Count).Any(LiveNibiru);
        }

        private bool QueenRefund(ClientCard cost)
        {
            if (UsedGrave(cost.Id) || DefaultCheckWhetherCardIdIsNegated(cost.Id) || DefaultCheckWhetherBotWillBeBanished(cost))
                return false;
            if (cost.Id == CardId.Curse)
                return cost.Location == CardLocation.Hand && Searchable(CardId.Filia);
            return Reusable.Contains(cost.Id) && !GraveLocked()
                && (cost.Location == CardLocation.SpellZone || Bot.GetSpellCountWithoutField() < 5);
        }

        private bool PreserveQueenCost()
        {
            if (Duel.Player != 0 || Card.Location != CardLocation.MonsterZone || !Respond()
                || !LiveNibiru(Duel.CurrentChainInfo.Count) || !Grave(CardId.Rciela))
                return false;
            // Nibiru tributes both Queen and her tuner. Silvy already has
            // Rciela, so pay only for a new trigger that survives the wipe.
            if (Grave(CardId.Astellar) && !UsedGrave(CardId.Astellar) && !GraveLocked()
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Astellar))
                return false;
            return !Costs().Any(QueenRefund);
        }

        private bool BarePlacement()
        {
            ChainInfo last = Duel.CurrentChainInfo.LastOrDefault();
            return last != null && last.ActivatePlayer == 1 && last.ActivateLocation == CardLocation.SpellZone
                && last.ActivateDescription == 0 && last.IsActivateCode(CardId.CrimsonGaia, CardId.Deception);
        }

        private bool AnsweredMonster()
        {
            if (Duel.Player == 0 || Respond() || Bot.UnderAttack || Duel.ChainTargets.Contains(Card)
                || Enemy.GetMonsterCount() != 1 || Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate()))
                return false;
            IList<ChainInfo> links = Duel.CurrentChainInfo;
            if (links.Count < 2)
                return false;
            ChainInfo answer = links[links.Count - 1], prior = links[links.Count - 2];
            if (answer.ActivatePlayer != 0 || prior.ActivatePlayer != 1 || prior.RelatedCard.Location != CardLocation.MonsterZone)
                return false;
            return answer.IsActivateCode(CardId.Baronne, CardId.Dragoon) ||
                answer.IsActivateCode(CardId.AshBlossomJoyousSpring, CardId.Ilia) && !prior.RelatedCard.IsFloodgate()
                && prior.RelatedCard.GetAttackPower() < 2000;
        }

        private void Drop(bool interrupted)
        {
            if (interrupted && _expected != null)
                _divergences++;
            _expected = null;
            _committed = null;
            _packet = null;
            _choice = null;
        }

        public override void OnNewPhase()
        {
            Drop(false);
            base.OnNewPhase();
        }

        public override void OnSummoning()
        {
            if (Duel.LastSummonPlayer == 0)
                _normalSpent = true;
            base.OnSummoning();
        }

        public override void OnSpSummoning()
        {
            if (Duel.LastSummonPlayer == 0)
            {
                if (Duel.SummoningCards.Any(c => c != null && c.Id == CardId.BlackWitch))
                    _blackSummoned = true;
                if (Duel.SummoningCards.Any(c => c != null && c.Id == CardId.Magician))
                    _magicianSummoned = true;
            }
            base.OnSpSummoning();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 1)
                Drop(true);
            if (card != null && card.IsSpell())
                _spellPlayed = true;
            if (player == 0 && card != null && card.Id == CardId.Vengeance && card.Location != CardLocation.MonsterZone)
                _vengeanceUsed = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone)
            {
                // These disruption effects are once per turn, even if stopped.
                if (link.IsActivateCode(CardId.Abyss) && link.ActivateDescription == Util.GetStringId(CardId.Abyss, 0))
                    _abyssSpent = true;
                if (link.IsActivateCode(CardId.Quetzalcoatl) && link.ActivateDescription == Util.GetStringId(CardId.Quetzalcoatl, 1))
                    _quetzalcoatlSpent = true;
                if (link.IsActivateCode(CardId.DisPater) && (link.ActivateDescription == Util.GetStringId(CardId.DisPater, 0)
                    || link.ActivateDescription == Util.GetStringId(CardId.DisPater, 1)))
                    _disPaterSpent = true;
            }
            if (link == null || link.ActivatePlayer != 0)
                return;
            if (link.IsActivateCode(CardId.Deception) && link.ActivateDescription == Util.GetStringId(CardId.Deception, 0))
                _deceptionSpent = true;
            if (link.IsActivateCode(CardId.AzaminaElzette) && link.ActivateLocation == CardLocation.MonsterZone)
                _fusionSpent = true;
            if (link.IsActivateCode(CardId.Witch) && link.ActivateDescription == Util.GetStringId(CardId.Witch, 2))
                _witchTuner = true;
            if (link.IsActivateCode(CardId.Baronne) && link.ActivateDescription == Util.GetStringId(CardId.Baronne, 1)
                && link.RelatedCard.Location == CardLocation.MonsterZone)
                _spentOmni = link.RelatedCard;
            if (Duel.IsCurrentSolvingChainNegated())
                Drop(true);
        }

        private IList<ClientCard> Intent(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            ChainInfo link = RouteLink();
            if (_committed == null || Duel.Player != 0 || min < 0 || max < 1 || link == null
                || link.ActivateId != source || AI.HaveSelectedCards())
                return null;
            int amount = System.Math.Max(min, 1);
            if (amount > max)
                return null;
            var intents = _committed.Prompts.Where(p => p.Source == source && p.Hint == hint
                && cards.Any(c => c.Controller == 0 && c.Location == p.Location)).ToList();
            var picks = new List<ClientCard>();
            var accepted = new List<PickIntent>();
            foreach (PickIntent p in intents)
            {
                ClientCard card = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == p.Location
                    && c.Id == p.Target && !picks.Contains(c));
                if (card == null)
                    continue;
                accepted.Add(p);
                picks.Add(card);
                if (picks.Count == amount)
                    break;
            }
            if (picks.Count != amount)
            {
                if (intents.Count > 0 && hint != HintMsg.FusionMaterial)
                    Drop(true);
                return null;
            }
            foreach (PickIntent p in accepted)
                _committed.Prompts.Remove(p);
            return picks;
        }

        private bool HoldFusion()
        {
            return Duel.Player == 1 && (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby)
                && !Respond() && !Duel.ChainTargets.Contains(Card) && !EnemyBoard();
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
            // Both Spoils modes put a monster into the pending tribute.
            // Setting Spoils from the graveyard spends no material.
            if (Card.Location != CardLocation.Grave && (PendingNibiru() || HoldFusion()))
                return false;
            if (Duel.Player == 0 && Card.Location != CardLocation.Grave && !Respond() && !Duel.ChainTargets.Contains(Card)
                && Field(CardId.Mu) && Bot.HasInExtra(CardId.Baronne) && !Field(CardId.Baronne)
                && Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), 10, 1, 1, false, false)
                    .Any(pair => pair.Any(c => c.Id == CardId.Mu && c.Level == 6 && !c.IsTuner())))
                return false;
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

        private bool CanAddWanted()
        {
            return !GraveLocked() && (Grave(CardId.BlackWitch) || Grave(CardId.Vengeance))
                || DefaultCheckWhetherBotCanSearch() && (Bot.HasInDeck(CardId.BlackWitch) || Bot.HasInDeck(CardId.Vengeance));
        }

        private bool WantedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanDraw() && !Field(CardId.Mu) &&
                    (Field(CardId.Ilia) || _darkLocked || !Backrow(CardId.Hallowed) && !Grave(CardId.Hallowed));
            // Baronne's destruction targets one card. Preserve a set WANTED
            // for Hallowed unless this particular copy is about to be lost.
            if (Card.Controller == 0 && Card.Location == CardLocation.SpellZone && Card.IsFacedown()
                && Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count != 0)
            {
                ChainInfo last = Duel.CurrentChainInfo.LastOrDefault();
                if (last != null && last.ActivatePlayer == 1 && last.ActivateLocation == CardLocation.MonsterZone
                    && last.IsActivateCode(CardId.Baronne) && last.ActivateDescription == Util.GetStringId(CardId.Baronne, 0)
                    && last.RelatedCard != null && last.RelatedCard == Duel.GetCurrentChainCard()
                    && last.RelatedCard.IsFaceup() && !last.RelatedCard.IsDisabled()
                    && last.Targets.Contains(Card) && !Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count))
                    return CanAddWanted();
            }
            // Resolve WANTED first. It remains on the field as the one Sinful
            // Spoils needed to make Ilia while Hallowed is resolving.
            if (Duel.CurrentChain.Count != 0)
                return (_committed == null || _committed.Id != CardId.Hallowed || _committed.ChainWanted)
                    && Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                    Duel.GetCurrentChainCard().IsCode(CardId.Hallowed) &&
                    Duel.GetCurrentChainCard().Location != CardLocation.Grave && CanAddWanted();
            return Duel.Player == 0 && Field(CardId.Diabell) && !ReserveWanted() && !Backrow(CardId.Deception) &&
                !Backrow(CardId.Hallowed) && !Field(CardId.Baronne) && CanAddWanted();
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

        private bool RecoverWithWanted()
        {
            ChainInfo search = Duel.GetCurrentSolvingChainInfo();
            if (_queenTalesRecovery == null || Duel.Player != 0 || search == null || search.ActivatePlayer != 0
                || !search.IsActivateCode(CardId.AzaminaElzette)
                || search.ActivateLocation != CardLocation.Grave || Duel.IsCurrentSolvingChainNegated()
                || !Bot.Hand.Any(c => c.Id == CardId.Tales && !DefaultCheckWhetherBotWillBeBanished(c))
                || Field(CardId.Diabell) || GraveLocked() || !CanReachDragoon() || Used(CardId.Magician)
                || Backrow(CardId.Wanted) || Used(CardId.Wanted) || !Searchable(CardId.Wanted)
                || Hand(CardId.BlackWitch) || _blackSummoned || Used(CardId.BlackWitch)
                || !Bot.HasInDeck(CardId.BlackWitch) && !Grave(CardId.BlackWitch)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Wanted) || DefaultCheckWhetherCardIdIsNegated(CardId.BlackWitch)
                || Backrow(CardId.Deception) || _deceptionSpent || !Bot.HasInDeck(CardId.Deception)
                || Backrow(CardId.Hallowed) || !Bot.HasInDeck(CardId.Hallowed))
                return false;

            // Nibiru took Queen, but her recovery can still supply Black
            // Witch's payment. A second Tales in hand cannot prove it resolved.
            int recovery = Duel.CurrentChainInfo.IndexOf(_queenTalesRecovery) + 1;
            if (recovery <= Duel.SolvingChainIndex || Duel.NegatedChainIndexList.Contains(recovery)
                || !Bot.Graveyard.Contains(_queenTalesRecovery.RelatedCard))
                return false;
            for (int i = recovery + 1; i <= Duel.CurrentChainInfo.Count; ++i)
                if (LiveNibiru(i))
                    return true;
            return false;
        }

        protected override int[] SearchOrder(int source)
        {
            // A draw effect may resolve after the first command was chosen.
            // Re-evaluate the live search instead of requesting a duplicate.
            bool pressure = enemyResolvedEffectIdList.Contains(CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos);
            if (pressure && source == CardId.Witch && !_normalSpent && !Hand(CardId.Silvy) && !Used(CardId.Silvy))
                return new[] { CardId.Silvy, CardId.Elzette, CardId.Astellar };
            if (pressure && source == CardId.Silvy && !Backrow(CardId.Woes))
                return new[] { CardId.Woes, CardId.Tales, CardId.Witch };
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
                if (RecoverWithWanted() || MagicianRoute() && Field(CardId.Diabell) && !Backrow(CardId.Wanted) && !Hand(CardId.BlackWitch))
                    return new[] { CardId.Wanted, CardId.Deception, CardId.Morrian };
                if (!Backrow(CardId.Deception) && !Backrow(CardId.Hallowed) && !(Field(CardId.Diabell) && MagicianRoute()))
                    return new[] { CardId.Deception, CardId.Wanted, CardId.Spoils };
                return new[] { CardId.Morrian, CardId.Wanted, CardId.Spoils, CardId.Deception };
            }
            return base.SearchOrder(source);
        }

        protected override int CostRank(int source, ClientCard c)
        {
            if (source == CardId.Diabell && Duel.Player == 0 && Grave(CardId.Rciela)
                && LiveNibiru(Duel.CurrentChainInfo.Count - 1) && QueenRefund(c))
                return -1;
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
            if (Enemy.GetFaceupMonsters().Any(SolCanSend) && DefaultCheckWhetherBotCanDraw()
                && cards.Any(c => c.Id == CardId.Sol) && !Used(CardId.Sol))
                return Prefer(cards, min, max, CardId.Sol);
            bool tuner = Bot.GetFaceupMonsters().Any(c => c.Level == 4 && c.IsTuner())
                || Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                    && (Grave(CardId.Silvy) && !UsedGrave(CardId.Silvy) || Grave(CardId.Rucia) && !UsedGrave(CardId.Rucia))
                    && (Grave(CardId.Rciela) || Grave(CardId.Diabell));
            tuner = tuner && Bot.HasInExtra(CardId.Baronne);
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
            if (source == CardId.Wanted && hint == HintMsg.AddToHand)
            {
                bool deck = DefaultCheckWhetherBotCanSearch(), grave = !GraveLocked();
                cards = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.BlackWitch, CardId.Vengeance)
                    && (deck && c.Location == CardLocation.Deck || grave && c.Location == CardLocation.Grave)).ToList();
            }
            IList<ClientCard> intent = Intent(source, cards, min, max, hint);
            if (intent != null)
                return intent;
            if (source == CardId.Vengeance && (hint == HintMsg.Remove || hint == 0) && min > 0
                && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Grave && c.IsCode(CardId.Filia, CardId.Curse)))
                return Pick(cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Grave)
                    .OrderByDescending(c => c.IsCode(CardId.Filia, CardId.Curse)), min, max);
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
            {
                var costs = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                    .Distinct().OrderBy(c => CostRank(source, c)).ToList();
                ClientCard first = costs.FirstOrDefault();
                // One Ash remains usable this turn. Break a rank tie before
                // losing the only available Witch search or Vengeance.
                if (min == 1 && max == 1 && first != null
                    && (first.Id == CardId.Witch && !Used(CardId.Witch) || first.Id == CardId.Vengeance && !_vengeanceUsed)
                    && costs.Count(c => c.Id == first.Id) == 1
                    && costs.Count(c => c.Id == CardId.AshBlossomJoyousSpring) >= 2)
                {
                    ClientCard spare = costs.First(c => c.Id == CardId.AshBlossomJoyousSpring);
                    if (CostRank(source, spare) == CostRank(source, first))
                        return new[] { spare };
                }
                return Pick(costs, min, max);
            }
            if (source == CardId.Sol && hint == HintMsg.ToGrave)
                return Threat(cards.Where(SolCanSend).ToList(), min, max) ?? Threat(cards, min, max);
            if (source == CardId.Dragoon && hint == HintMsg.Destroy)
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
                return Intent(CardId.Deception, cards, min, max, hint) ?? Pick(TributeOrder(cards), min, max);
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (_committed != null && _committed.Id == CardId.Filia && link != null && link.IsActivateCode(CardId.Filia)
                && options.Contains(_committed.FiliaMode))
                return options.IndexOf(_committed.FiliaMode);
            int fuse = options.IndexOf(Util.GetStringId(CardId.Spoils, 3));
            if (fuse >= 0 && _committed != null && _committed.Id == CardId.Spoils && _committed.Partner != 0)
                return fuse;
            if (fuse >= 0 && CanFuse() && (Duel.Player == 1 || Used(CardId.Rciela)))
                return fuse;
            return base.OnSelectOption(options);
        }
    }
}
