using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Replan every idle menu and bind accepted searches to the resolving link.
    [Deck("Kairyu-Shin", "AI_Kairyu-Shin")]
    public class KairyuShinExecutor : RouteExecutor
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
            public const int Chengying = 96633955; // Swordsoul Supreme Sovereign - Chengying
            public const int Necrovalley = 47355498; // Necrovalley
            public const int Chaotic = 7894706; // The Chaotic Phantasmal Sacred Beasts
            public const int RaigekiBreak = 4178474; // Raigeki Break
            public const int CyberTwinDragon = 74157028; // Cyber Twin Dragon
            public const int Mataza = 22609617; // Mataza the Zapper
            public const int Hayabusa = 21015833; // Hayabusa Knight
            public const int CyberEndDragon = 1546123; // Cyber End Dragon
            public const int SpearDragon = 31553716; // Spear Dragon
            public const int AncientGearGolem = 83104731; // Ancient Gear Golem
            public const int TwinSwordMarauder = 40225398; // Twin-Sword Marauder
            public const int OjamaToken = 29843092; // Ojama Token
        }

        private ClientCard _temporaryMonster;

        public KairyuShinExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnDisconnected;
            // Terraforming in RouteExecutor accepts the first offer unconditionally
            // under an open search window. Compare it with the other starters here.
            var terraforming = Executors.FirstOrDefault(e => e.Type == ExecutorType.Activate && e.CardId == CardId.Terraforming);
            if (terraforming != null)
                Executors.Remove(terraforming);

            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, BreakBoard);
            AddExecutor(ExecutorType.Activate, CardId.Jellyfish, () => TryPlan(UseJellyfish));
            AddExecutor(ExecutorType.Activate, CardId.Whale, UseWhale);
            AddExecutor(ExecutorType.Activate, CardId.StealthAttack, UseStealthAttack);
            AddExecutor(ExecutorType.Activate, CardId.Reef, UseReef);
            AddExecutor(ExecutorType.Activate, CardId.Kraken, UseKraken);

            AddExecutor(ExecutorType.Activate, CardId.Terraforming, () => TryPlan(() => Ready() && Searchable(CardId.Ocean)));
            AddExecutor(ExecutorType.Activate, CardId.Atlantis, () => TryPlan(() => !Field(CardId.Ocean)
                && !Hand(CardId.Ocean) && Searchable(CardId.Ocean) && Ready()));
            AddExecutor(ExecutorType.Activate, CardId.Ocean, () => TryPlan(() => !Field(CardId.Ocean) && Ready()));
            AddExecutor(ExecutorType.Activate, CardId.SeaStealthII, () => Card.Location == CardLocation.SpellZone
                && Card.IsFaceup() ? UseSeaStealthII() : TryPlan(UseSeaStealthII));
            AddExecutor(ExecutorType.SpSummon, CardId.Penguin, () => TryPlan(() =>
                !Active(CardId.Kairyu) && (Hand(CardId.Kairyu) || Searchable(CardId.Kairyu))));
            AddExecutor(ExecutorType.Activate, CardId.Sonar, () => TryPlan(() => Ready() && DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Penguin, () => TryPlan(SearchWithPenguin));
            AddExecutor(ExecutorType.Activate, CardId.Kairyu, UseDragon);
            AddExecutor(ExecutorType.Activate, CardId.Tachyon, () => TryPlan(SearchWithTachyon));

            AddExecutor(ExecutorType.Summon, CardId.Jellyfish, () => TryPlan(() => !Active(CardId.Jellyfish) || HasUmi()));
            AddExecutor(ExecutorType.Summon, CardId.Kairyu, () => TryPlan(() => !Active(CardId.Kairyu) || TributeFree()));
            AddExecutor(ExecutorType.Summon, CardId.Whale, () => TryPlan(() => HasUmi() && SpareTributes()));
            AddExecutor(ExecutorType.Summon, CardId.Raiho, () => TryPlan(SpareTributes));
            AddExecutor(ExecutorType.Summon, CardId.Gagagigo, () => TryPlan(() => TributeFree() || SpareTributes()));
            AddExecutor(ExecutorType.Summon, CardId.Atlantis, () => TryPlan(() => Field(CardId.Ocean) || !Searchable(CardId.Ocean)));
            AddExecutor(ExecutorType.Summon, CardId.Kraken, () => TryPlan(() => !HasUmi() || Bot.GetMonsterCount() == 0));
            // First Penguin can search after a Normal Summon. Only its own Special Summon makes it a Tuner.
            AddExecutor(ExecutorType.Summon, CardId.Penguin, () => TryPlan(() => Bot.GetMonsterCount() == 0));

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
            // After exhausting the live starters, keep a blocker against
            // visible lethal on an otherwise empty field.
            AddExecutor(ExecutorType.MonsterSet, CardId.AshBlossomJoyousSpring, () => Bot.GetMonsterCount() == 0
                && Bot.LifePoints > 0 && Enemy.GetFaceupMonsters().Where(c => c.IsAttack())
                    .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints);
        }

        // The modeled pool comes from the registered Standard list. Counts in a position
        // always come from tracking. A depleted search target is never put back by a plan.
        private static readonly int[] Waters =
        {
            CardId.Kairyu, CardId.Jellyfish, CardId.Kraken, CardId.Whale, CardId.Gagagigo,
            CardId.Raiho, CardId.Atlantis, CardId.Penguin
        };

        private static readonly int[] SonarTargets =
        {
            CardId.Kairyu, CardId.Jellyfish, CardId.Kraken, CardId.Whale, CardId.Gagagigo
        };

        private static readonly int[] Support =
        {
            CardId.StealthAttack, CardId.Ocean, CardId.Reef, CardId.SeaStealthII
        };

        private static readonly int[] Spells =
        {
            CardId.Ocean, CardId.SeaStealthII, CardId.Sonar, CardId.Tachyon, CardId.Terraforming
        };

        private static readonly Dictionary<int, int> MainCounts = new Dictionary<int, int>
        {
            { CardId.Penguin, 3 }, { CardId.Jellyfish, 3 }, { CardId.Kairyu, 3 }, { CardId.Atlantis, 3 },
            { CardId.Kraken, 1 }, { CardId.Whale, 1 }, { CardId.Gagagigo, 1 }, { CardId.Raiho, 1 },
            { CardId.AshBlossomJoyousSpring, 3 }, { CardId.Ocean, 3 }, { CardId.SeaStealthII, 2 },
            { CardId.Sonar, 3 }, { CardId.Tachyon, 3 }, { CardId.CalledByTheGrave, 2 },
            { CardId.HarpiesFeatherDuster, 1 }, { CardId.Terraforming, 1 },
            { CardId.StealthAttack, 2 }, { CardId.Reef, 1 }, { CardId.InfiniteImpermanence, 3 }
        };

        [Flags]
        private enum Use
        {
            None = 0, Normal = 1, Sonar = 2, Tachyon = 4, Penguin = 8, Jellyfish = 16,
            Kairyu = 32, WaterExtra = 64, XyzExtra = 128, Negate = 256, Kraken = 512
        }

        // A root offer has no references into the protocol state. The effect and
        // candidate location are rechecked when the dispatcher reaches this choice.
        private sealed class Move
        {
            public readonly ExecutorType Kind;
            public readonly int Source;
            public readonly CardLocation From;
            public int Target, Payment, Reveal, SecondTribute;
            public CardLocation PayFrom;
            public bool SummonNormal, SetPenguin;

            public Move(ExecutorType kind, int source, CardLocation from)
            {
                Kind = kind;
                Source = source;
                From = from;
            }

            public Move(int source, CardLocation from, int target = 0)
                : this(ExecutorType.Activate, source, from)
            {
                Target = target;
            }

            public bool Matches(ExecutorType kind, int source, CardLocation from)
            {
                return Kind == kind && Source == source && From == from;
            }
        }

        private struct Body
        {
            public int Id, Code, Level, Type, Power;
            public bool Live, Water, FaceUp, Main, CanAttack;
        }

        // Shared by descendants, never mutated once capture is complete.
        private sealed class Conditions
        {
            public readonly List<Move> Offers = new List<Move>();
            public readonly Dictionary<int, NamedCard> Printed = new Dictionary<int, NamedCard>();
            public readonly Dictionary<int, int> Levels = new Dictionary<int, int>();
            public readonly HashSet<int> NonWater = new HashSet<int>();
            public readonly HashSet<int> Negated = new HashSet<int>();
            public bool Search, Brionac, Ark, DarkArk, BanishSpell, BanishMonster, Drain, Necrovalley;
            public bool First, Battle, Maxx, Fuwalos, Purulia, OpposingUmi, OwnAttack, OwnReef;
            public bool Winda, NoSpecial, WaterOnly, NoDeckSummon, MonsterNegate, SpellNegate;
            public int EnemyLife, Life, EnemyPower, EnemyCount, NonWaterCount, EnemySets;
            public int InitialOceans, DisabledColumns;
        }

        private sealed class Position
        {
            public Conditions Rules;
            public List<int> Hand, Deck, Grave, Set;
            public List<Body> Bodies;
            public Use Used;
            public int Spaces, Backrow, Summons, Specials, Exposure;
            public bool Ocean, Sea, OtherUmi;

            public bool Umi { get { return Ocean || Sea || OtherUmi || Rules.OpposingUmi; } }
            public bool CanSpecial { get { return !Rules.NoSpecial && (!Rules.Winda || Specials == 0) && Spaces > 0; } }
            public bool CanSummonKraken
            {
                get
                {
                    return CanSpecial && Available(Use.Kraken) && Ready(CardId.Kraken)
                        && (!Rules.WaterOnly || !Rules.NonWater.Contains(CardId.Kraken));
                }
            }

            public bool Available(Use use) { return (Used & use) == 0; }
            public bool Live(int id) { return Bodies.Any(m => m.Live && m.Id == id); }
            public bool Have(int id) { return Hand.Contains(id) || Set.Contains(id); }
            public bool Ready(int id) { return !Rules.Negated.Contains(id); }

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Grave = new List<int>(Grave);
                copy.Set = new List<int>(Set);
                copy.Bodies = new List<Body>(Bodies);
                return copy;
            }

            public int Level(int id)
            {
                int level;
                if (Rules.Levels.TryGetValue(id, out level))
                    return Math.Max(1, level + Rules.InitialOceans - (Ocean ? 1 : 0));
                return Math.Max(1, Rules.Printed[id].Level - (Ocean ? 1 : 0));
            }

            public bool CanUseSpell(int id)
            {
                return Ready(id) && (Set.Contains(id) || (Hand.Contains(id) &&
                    (id == CardId.Ocean || Backrow > Rules.DisabledColumns)));
            }
        }

        private sealed class Decision
        {
            public Move First;
            public Position Predicted;
            public int Score;
            public bool CostObserved;
        }

        // The menu is a fresh object for each MSG_SELECT_IDLECMD. This cache lasts
        // only for the dispatcher's traversal of candidates within that one packet.
        private MainPhase _menu;
        private Decision _decision;
        private Decision _pending;
        private Position _expected;
        private int _link, _summons, _specials, _reefTurns;
        private Use _used;
        private bool _validated, _compatible;
        private bool _directAttack, _stealthUsed;
        private readonly HashSet<int> _spentNegates = new HashSet<int>();
        private readonly Dictionary<ClientCard, int> _declaredAttacks = new Dictionary<ClientCard, int>();
        private ClientCard _observedAttacker;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly object _requestLock = new object();
        private CancellationTokenSource _request;
        private bool _disconnected;

        private bool ValidateDeck()
        {
            if (!Bot.DeckTrackingActive)
                return false;
            if (_validated)
                return _compatible;
            _validated = true;
            var known = Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.GetSpells())
                .Concat(Bot.Graveyard).Concat(Bot.Banished).Where(c => c != null && c.Owner != 1).ToList();
            _compatible = MainCounts.Keys.All(id => NamedCard.Get(id) != null)
                && NamedCard.Get(CardId.Ocean).Alias == CardId.Umi
                && NamedCard.Get(CardId.Kairyu).Level == 5
                && Waters.All(id => NamedCard.Get(id).Attribute == (int)CardAttribute.Water)
                && NamedCard.Get(CardId.Gagagigo).HasType(CardType.Normal)
                && ValidReveal(CardId.Brionac, CardType.Synchro, 6)
                && NamedCard.Get(CardId.Brionac).Race == NamedCard.Get(CardId.Kairyu).Race
                && ValidReveal(CardId.Ark, CardType.Xyz, 4)
                && ValidReveal(CardId.DarkArk, CardType.Xyz, 5);
            if (!_compatible)
                Logger.WriteErrorLine("[Kairyu-Shin] Model card definitions differ from the loaded database.");
            if (!MainCounts.All(entry => Bot.GetCardCountInDeck(entry.Key)
                + known.Count(c => c.Id == entry.Key) == entry.Value)
                || Bot.ExtraDeck.Count != 3 || !Bot.HasInExtra(CardId.Brionac)
                || !Bot.HasInExtra(CardId.Ark) || !Bot.HasInExtra(CardId.DarkArk))
                Logger.DebugWriteLine("[Kairyu-Shin] Tracked list differs from AI_Kairyu-Shin. Only observed resources will be used.");
            return _compatible;
        }

        private static bool ValidReveal(int id, CardType type, int level)
        {
            NamedCard card = NamedCard.Get(id);
            return card != null && card.HasType(type) && card.Level == level && card.Attribute == (int)CardAttribute.Water;
        }

        private bool MainEffect(ClientCard card, int desc)
        {
            if (card == null || card.Controller != 0 || !OnPreActivate(card) || DefaultCheckWhetherCardIsNegated(card))
                return false;
            if (card.Location == CardLocation.MonsterZone && card.IsFaceup())
            {
                if (card.IsCode(CardId.Jellyfish))
                    return desc == Util.GetStringId(CardId.Jellyfish, 0) || (desc == -1 && Duel.CurrentChain.Count == 0);
                if (card.IsCode(CardId.Penguin))
                    return desc == Util.GetStringId(CardId.Penguin, 1) || desc == -1;
                return card.IsCode(CardId.Kairyu) && (desc == 0 || desc == -1);
            }
            if (card.Location == CardLocation.Hand && card.IsCode(CardId.Atlantis))
                return desc == Util.GetStringId(CardId.Atlantis, 0) || desc == -1;
            return (card.Location == CardLocation.Hand || (card.Location == CardLocation.SpellZone && card.IsFacedown()))
                && Spells.Contains(card.Id) && (desc == 0 || desc == -1)
                && (card.IsCode(CardId.Ocean) || !DefaultCheckWhetherSpellActivateWillBeNegated(card));
        }

        private Position Capture(MainPhase menu)
        {
            var enemies = Enemy.GetFaceupMonsters();
            var own = Bot.GetMonsters();
            var live = own.Concat(enemies).Where(c => c.IsFaceup() && !c.IsDisabled()).ToList();
            var rules = new Conditions
            {
                MonsterNegate = enemies.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id) && Disruption(c) >= 3),
                SpellNegate = enemies.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id)
                    && (Disruption(c) == 2 || Disruption(c) == 4)),
                First = Duel.Turn == 1, Battle = menu.CanBattlePhase && Duel.Phase == DuelPhase.Main1,
                Life = Bot.LifePoints, EnemyLife = Enemy.LifePoints,
                EnemyCount = Enemy.GetMonsterCount(),
                EnemyPower = enemies.Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)),
                NonWaterCount = enemies.Count(c => c.Attribute != 0 && !c.HasAttribute(CardAttribute.Water)),
                EnemySets = Enemy.GetSpells().Count(c => c.IsFacedown()),
                Search = DefaultCheckWhetherBotCanSearch(),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Brionac = Bot.HasInExtra(CardId.Brionac), Ark = Bot.HasInExtra(CardId.Ark),
                DarkArk = Bot.HasInExtra(CardId.DarkArk), OpposingUmi = Enemy.GetSpells().Any(IsUmi),
                OwnAttack = Bot.HasInSpellZone(CardId.StealthAttack), OwnReef = Bot.HasInSpellZone(CardId.Reef),
                BanishSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck),
                BanishMonster = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                Drain = Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                Necrovalley = NecrovalleyActive(),
                Winda = live.Any(c => c.IsCode((int)Floodgate.ElShaddollWinda)),
                NoSpecial = live.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend,
                    (int)Floodgate.BarrierStatueoftheDrought, (int)Floodgate.BarrierStatueoftheHeavens,
                    (int)Floodgate.BarrierStatueoftheInferno, (int)Floodgate.BarrierStatueoftheStormwinds,
                    (int)Floodgate.BarrierStatueoftheAbyss) || (c.Controller == 1 && c.IsCode((int)Floodgate.VanitysRuler))),
                NoDeckSummon = Bot.HasInSpellZone(_CardId.DeckLockdown, true, true)
                    || Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                WaterOnly = _reefTurns > 0,
                DisabledColumns = Enumerable.Range(0, 5).Count(i => Bot.SpellZone[i] == null
                    && infiniteImpermanenceNegatedColumns.Contains(i))
            };
            var position = new Position
            {
                Rules = rules, Used = _used, Summons = _summons, Specials = _specials,
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Deck = new List<int>(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(), Set = new List<int>(),
                Spaces = Bot.MonsterZone.Take(5).Count(c => c == null),
                Backrow = 5 - Bot.GetSpellCountWithoutField(),
                Ocean = Bot.HasInSpellZone(CardId.Ocean, true, true),
                Sea = Bot.HasInSpellZone(CardId.SeaStealthII, true, true),
                OtherUmi = Bot.GetSpells().Any(c => IsUmi(c) && !c.IsCode(CardId.SeaStealthII)
                    && (!c.IsCode(CardId.Ocean) || c.IsDisabled())),
                Bodies = own.Select(c => new Body
                {
                    Id = c.Id, Code = c.CurrentCode, Type = c.Type, Level = c.Level, Power = c.Attack,
                    Live = c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c), Main = c.Sequence < 5,
                    FaceUp = c.IsFaceup(), Water = c.HasAttribute(CardAttribute.Water),
                    CanAttack = c.IsAttack() && !c.Attacked
                }).ToList()
            };
            rules.InitialOceans = position.Ocean ? 1 : 0;
            foreach (int id in MainCounts.Keys)
            {
                rules.Printed[id] = NamedCard.Get(id);
                position.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    rules.Negated.Add(id);
            }
            foreach (var card in Bot.Hand.Where(c => Waters.Contains(c.Id)))
            {
                if (card.Level > 0)
                    rules.Levels[card.Id] = card.Level;
                if (card.Attribute != 0 && !card.HasAttribute(CardAttribute.Water))
                    rules.NonWater.Add(card.Id);
            }
            for (int i = 0; i < menu.ActivableCards.Count && i < menu.ActivableDescs.Count; i++)
            {
                ClientCard card = menu.ActivableCards[i];
                if (!MainEffect(card, menu.ActivableDescs[i]))
                    continue;
                rules.Offers.Add(new Move(card.Id, card.Location));
                if (card.Location == CardLocation.SpellZone)
                    position.Set.Add(card.Id);
            }
            foreach (ClientCard card in menu.SummonableCards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                rules.Offers.Add(new Move(ExecutorType.Summon, card.Id, card.Location));
            foreach (ClientCard card in menu.SpecialSummonableCards.Where(c => c.Controller == 0 && c.IsCode(CardId.Penguin)))
                rules.Offers.Add(new Move(ExecutorType.SpSummon, card.Id, card.Location));
            return position;
        }

        // Generate alternatives only from isolated facts. Future moves are hypotheses.
        // The first step also has to occur in the engine's current idle menu.
        private static IEnumerable<Move> Expand(Position p, CancellationToken token)
        {
            Conditions r = p.Rules;
            bool search = r.Search;
            bool dragon = p.Live(CardId.Kairyu);
            bool jelly = p.Live(CardId.Jellyfish);
            if (!p.Ocean && p.CanUseSpell(CardId.Ocean))
                yield return Spell(p, CardId.Ocean);
            if (!p.Sea && p.CanUseSpell(CardId.SeaStealthII))
                yield return Spell(p, CardId.SeaStealthII);
            if (search && !p.Ocean && !p.Have(CardId.Ocean) && p.Deck.Contains(CardId.Ocean))
            {
                if (p.CanUseSpell(CardId.Terraforming))
                    yield return Spell(p, CardId.Terraforming, CardId.Ocean);
                if (p.Hand.Contains(CardId.Atlantis) && p.Ready(CardId.Atlantis) && !r.BanishMonster)
                    yield return new Move(CardId.Atlantis, CardLocation.Hand, CardId.Ocean);
            }
            if (search && dragon && p.Available(Use.Kairyu))
            {
                foreach (int id in Support)
                {
                    if (p.Deck.Contains(id))
                        yield return new Move(CardId.Kairyu, CardLocation.MonsterZone, id);
                }
            }
            if (search && p.CanUseSpell(CardId.Sonar) && p.Available(Use.Sonar))
            {
                foreach (int id in SonarTargets)
                {
                    if (!p.Deck.Contains(id))
                        continue;
                    if (p.Umi && p.CanSpecial && !r.NoDeckSummon && p.Deck.Contains(CardId.Gagagigo)
                        && id != CardId.Gagagigo)
                    {
                        Move sonar = Spell(p, CardId.Sonar, id);
                        sonar.SummonNormal = true;
                        yield return sonar;
                    }
                    yield return Spell(p, CardId.Sonar, id);
                }
            }
            if (p.CanSpecial && p.Hand.Contains(CardId.Penguin) && !p.Bodies.Any(m => m.FaceUp)
                && (!r.WaterOnly || !r.NonWater.Contains(CardId.Penguin)))
                yield return new Move(ExecutorType.SpSummon, CardId.Penguin, CardLocation.Hand);
            if (search && !dragon && !p.Hand.Contains(CardId.Kairyu) && p.Deck.Contains(CardId.Kairyu)
                && p.Live(CardId.Penguin) && p.Available(Use.Penguin) && r.Brionac)
            {
                foreach (int pay in p.Hand.Distinct())
                {
                    bool keepFaceUp = p.CanSummonKraken && p.Hand.Contains(CardId.Kraken) && pay != CardId.Kraken
                        || (p.Umi && r.OwnAttack && p.Bodies.Count == 1);
                    yield return new Move(CardId.Penguin, CardLocation.MonsterZone, CardId.Kairyu)
                    {
                        Payment = pay, PayFrom = CardLocation.Hand, Reveal = CardId.Brionac, SetPenguin = !keepFaceUp
                    };
                }
            }
            if (search && p.CanUseSpell(CardId.Tachyon) && p.Available(Use.Tachyon))
            {
                foreach (int id in Waters)
                {
                    int level = r.Printed[id].Level;
                    int reveal = level == 4 && r.Ark ? CardId.Ark : level == 5 && r.DarkArk ? CardId.DarkArk : 0;
                    if (reveal == 0 || !p.Deck.Contains(id))
                        continue;
                    foreach (int pay in p.Hand.Distinct())
                    {
                        if (token.IsCancellationRequested)
                            yield break;
                        if (pay == id || (pay == CardId.Tachyon && !p.Set.Contains(pay) && p.Hand.Count(c => c == pay) < 2))
                            continue;
                        Move tachyon = Spell(p, CardId.Tachyon, id);
                        tachyon.Payment = pay;
                        tachyon.PayFrom = CardLocation.Hand;
                        tachyon.Reveal = reveal;
                        yield return tachyon;
                    }
                }
            }
            if (jelly && p.Available(Use.Jellyfish) && p.CanSpecial && !r.BanishSpell)
            {
                foreach (int id in Waters)
                {
                    if (!p.Hand.Contains(id) || r.NonWater.Contains(id))
                        continue;
                    if (p.Deck.Contains(CardId.Ocean))
                        yield return SendUmi(id, CardId.Ocean, CardLocation.Deck);
                    if (p.Hand.Contains(CardId.Ocean))
                        yield return SendUmi(id, CardId.Ocean, CardLocation.Hand);
                    if (p.Ocean && p.Sea)
                    {
                        yield return SendUmi(id, CardId.Ocean, CardLocation.SpellZone);
                        yield return SendUmi(id, CardId.SeaStealthII, CardLocation.SpellZone);
                    }
                    else if (id == CardId.Kairyu && CanReplaceLastUmi(p))
                        yield return SendUmi(id, p.Ocean ? CardId.Ocean : CardId.SeaStealthII, CardLocation.SpellZone);
                }
            }
            if (!p.Available(Use.Normal))
                yield break;
            foreach (int id in Waters)
            {
                if (!p.Hand.Contains(id) || token.IsCancellationRequested)
                    continue;
                int level = p.Level(id);
                int needed = level > 6 ? 2 : level > 4 ? 1 : 0;
                var summon = new Move(ExecutorType.Summon, id, CardLocation.Hand);
                if (needed == 0)
                {
                    if (p.Spaces > 0)
                        yield return summon;
                    continue;
                }
                // Do not assume a live lock or unused negate is expendable.
                var spare = p.Bodies.Where(m => m.Main && m.Id != 0 && (!m.Live || m.Id == CardId.Penguin
                    || m.Id == CardId.Gagagigo || m.Id == CardId.Atlantis || m.Id == CardId.Kraken
                    || (m.Id == CardId.Jellyfish && !p.Umi)))
                    .OrderBy(m => m.Live).ThenBy(m => m.Power).Take(needed).ToList();
                if (spare.Count < needed)
                    continue;
                summon.Payment = spare[0].Id;
                summon.SecondTribute = needed == 2 ? spare[1].Id : 0;
                summon.PayFrom = CardLocation.MonsterZone;
                yield return summon;
            }
        }

        private static Move Spell(Position p, int source, int target = 0)
        {
            return new Move(source, p.Set.Contains(source) ? CardLocation.SpellZone : CardLocation.Hand, target);
        }

        private static bool CanReplaceLastUmi(Position p)
        {
            // Only risk the field after the Normal Summon and cheaper Ocean payments are gone.
            if ((!p.Ocean && !p.Sea) || p.Available(Use.Normal) || p.Live(CardId.Kairyu)
                || p.Deck.Contains(CardId.Ocean) || p.Have(CardId.Ocean) || !p.Ready(CardId.Kairyu)
                || !p.Ready(CardId.SeaStealthII) || p.Rules.Drain || p.Rules.MonsterNegate || p.Rules.SpellNegate)
                return false;
            // Sea Stealth II is Umi on the field. Sending it opens its own replacement slot.
            if (p.Set.Contains(CardId.SeaStealthII))
                return true;
            if (!p.Sea && p.Backrow <= p.Rules.DisabledColumns)
                return false;
            return p.Hand.Contains(CardId.SeaStealthII) || (p.Rules.Search && p.Available(Use.Kairyu)
                && p.Deck.Contains(CardId.SeaStealthII));
        }

        private static Move SendUmi(int target, int payment, CardLocation location)
        {
            return new Move(CardId.Jellyfish, CardLocation.MonsterZone, target)
            {
                Payment = payment, PayFrom = location
            };
        }

        private static void Deploy(Position p, int id, bool special, bool fromDeck)
        {
            var r = p.Rules;
            NamedCard card = r.Printed[id];
            bool water = fromDeck || !r.NonWater.Contains(id);
            if (fromDeck)
                p.Deck.Remove(id);
            else
                p.Hand.Remove(id);
            bool tuner = special && id == CardId.Penguin && p.Bodies.All(m => !m.FaceUp);
            p.Bodies.Add(new Body
            {
                Id = id, Code = id, Type = card.Type | (tuner ? (int)CardType.Tuner : 0),
                Level = p.Level(id), Power = card.Attack + (p.Ocean && water ? 200 : 0),
                Live = !r.Drain && p.Ready(id), Main = true, FaceUp = true, Water = water,
                CanAttack = id != CardId.Penguin
            });
            p.Spaces--;
            p.Summons++;
            if (special)
                p.Specials++;
            if ((special && r.Maxx) || (fromDeck && r.Fuwalos) || (!fromDeck && r.Purulia))
            {
                // A direct reduced summon keeps the same lock without a draw.
                // Further give-aways are less attractive behind an existing lock.
                p.Exposure += (p.Ocean || p.Have(CardId.Ocean)) && (p.Live(CardId.Kairyu)
                    || p.Hand.Contains(CardId.Kairyu)) ? 280 : 115;
            }
            if (p.Summons >= 5 && !(p.Live(CardId.Jellyfish) && p.Umi && p.Available(Use.Negate)))
                p.Exposure += 135;
        }

        private static void PayTribute(Position p, int id)
        {
            if (id == 0)
                return;
            int index = p.Bodies.FindIndex(m => m.Main && m.Id == id && !m.Live);
            if (index < 0)
                index = p.Bodies.FindIndex(m => m.Main && m.Id == id);
            p.Bodies.RemoveAt(index);
            p.Spaces++;
            if (!p.Rules.BanishMonster)
                p.Grave.Add(id);
        }

        private static void SetOcean(Position p, bool enabled)
        {
            p.Ocean = enabled;
            int change = enabled ? 1 : -1;
            for (int i = 0; i < p.Bodies.Count; i++)
            {
                Body body = p.Bodies[i];
                if (!body.Water || !body.FaceUp)
                    continue;
                if (body.Level > 0 && (body.Type & (int)(CardType.Xyz | CardType.Link)) == 0)
                    body.Level = Math.Max(1, body.Level - change);
                body.Power += 200 * change;
                p.Bodies[i] = body;
            }
        }

        // Apply costs before the expected benefit. No prediction is ever written to Duel.
        private static Position Resolve(Position original, Move move)
        {
            Position p = original.Copy();
            int id = move.Source;
            p.Exposure += 2;
            if (move.Kind == ExecutorType.Summon || move.Kind == ExecutorType.SpSummon)
            {
                if (move.Kind == ExecutorType.Summon)
                {
                    if (id == CardId.Jellyfish && (p.Ocean || p.Have(CardId.Ocean))
                        && p.Hand.Contains(CardId.Kairyu) && p.Rules.MonsterNegate)
                        p.Exposure += 325;
                    p.Used |= Use.Normal;
                    PayTribute(p, move.Payment);
                    PayTribute(p, move.SecondTribute);
                    if (id == CardId.Jellyfish && (!p.Hand.Contains(CardId.Kairyu) || p.Hand.Contains(CardId.Ocean)))
                        p.Exposure += 8;
                }
                Deploy(p, id, move.Kind == ExecutorType.SpSummon, false);
                return p;
            }
            if (move.From == CardLocation.Hand)
                p.Hand.Remove(id);
            if (move.From == CardLocation.SpellZone)
            {
                p.Set.Remove(id);
                p.Backrow++;
            }
            if (id == CardId.Ocean)
            {
                // A spare search can draw a visible spell negate before the only
                // field spell. Preserve the normal summon for a reduced Dragon.
                if (p.Rules.SpellNegate && p.Hand.Contains(CardId.Kairyu) && p.Rules.Search
                    && p.Available(Use.Sonar) && p.CanUseSpell(CardId.Sonar) && SonarTargets.Any(p.Deck.Contains))
                    p.Exposure += 170;
                SetOcean(p, true);
                return p;
            }
            if (id == CardId.SeaStealthII)
            {
                p.Sea = true;
                p.Backrow--;
                return p;
            }
            if (id == CardId.Jellyfish)
            {
                p.Used |= Use.Jellyfish;
                if (move.PayFrom == CardLocation.Deck)
                    p.Deck.Remove(move.Payment);
                else if (move.PayFrom == CardLocation.Hand)
                    p.Hand.Remove(move.Payment);
                else if (move.Payment == CardId.Ocean)
                    SetOcean(p, false);
                else
                {
                    p.Sea = false;
                    p.Backrow++;
                }
                p.Grave.Add(move.Payment);
                Deploy(p, move.Target, true, false);
                return p;
            }
            if (id == CardId.Penguin)
            {
                p.Used |= Use.Penguin | Use.WaterExtra;
                p.Hand.Remove(move.Payment);
                if (move.SetPenguin)
                {
                    int slot = p.Bodies.FindIndex(m => m.Live && m.Id == CardId.Penguin);
                    Body penguin = p.Bodies[slot];
                    penguin.Live = penguin.FaceUp = penguin.CanAttack = false;
                    penguin.Type = p.Rules.Printed[CardId.Penguin].Type;
                    p.Bodies[slot] = penguin;
                }
                bool spell = p.Rules.Printed.ContainsKey(move.Payment)
                    && p.Rules.Printed[move.Payment].HasType(CardType.Spell | CardType.Trap);
                if (spell ? !p.Rules.BanishSpell : !p.Rules.BanishMonster)
                    p.Grave.Add(move.Payment);
            }
            else if (id == CardId.Kairyu)
                p.Used |= Use.Kairyu;
            else if (id == CardId.Atlantis || !p.Rules.BanishSpell)
                p.Grave.Add(id);
            p.Deck.Remove(move.Target);
            p.Hand.Add(move.Target);
            if (id == CardId.Tachyon)
            {
                // Top-decking is part of resolution. Never credit an unknown next draw.
                p.Used |= Use.Tachyon | Use.XyzExtra;
                // If we can already deploy a searched Dragon, avoid relying on an
                // unprotected discard effect to find it after our search is gone.
                if (p.Ocean && !p.Live(CardId.Kairyu) && !p.Hand.Contains(CardId.Kairyu)
                    && p.Deck.Contains(CardId.Kairyu) && p.Rules.DarkArk && p.Available(Use.Normal)
                    && (p.Hand.Contains(CardId.Penguin) || p.Live(CardId.Penguin)))
                    p.Exposure += 260;
                p.Hand.Remove(move.Payment);
                p.Deck.Add(move.Payment);
            }
            if (id == CardId.Sonar)
            {
                p.Used |= Use.Sonar;
                if (!p.Hand.Contains(CardId.Kairyu) && !p.Live(CardId.Kairyu) && p.Live(CardId.Penguin)
                    && p.Available(Use.Penguin) && p.Rules.Brionac && p.Deck.Contains(CardId.Kairyu))
                    p.Exposure += 90;
                if (move.SummonNormal)
                    Deploy(p, CardId.Gagagigo, true, true);
            }
            return p;
        }

        // Score stopping here at every depth. The protection line has an exposed
        // window until the opposing turn. Discount it unless we can actually set
        // a second response, have a recoverable Umi and expect an empty board.
        private static int Evaluate(Position p)
        {
            Conditions r = p.Rules;
            bool dragon = p.Live(CardId.Kairyu);
            bool jelly = p.Live(CardId.Jellyfish);
            bool whale = p.Live(CardId.Whale);
            int slots = p.Backrow;
            bool attack = r.OwnAttack || (p.Hand.Contains(CardId.StealthAttack) && slots-- > 0);
            bool cover = slots > 0 && (p.Hand.Contains(CardId.InfiniteImpermanence)
                || (p.Hand.Contains(CardId.CalledByTheGrave) && !r.BanishMonster));
            bool recover = !p.Umi && attack && !r.Necrovalley && (p.Grave.Contains(CardId.Ocean)
                || (p.Grave.Contains(CardId.SeaStealthII) && slots > 0));
            bool protectedStart = recover && cover && r.First && r.EnemyCount == 0 && r.EnemySets == 0;
            bool reef = r.OwnReef || (p.Hand.Contains(CardId.Reef) && slots > 0);
            int score = -p.Exposure;
            if (dragon)
            {
                score += 200;
                if (p.Umi)
                    score += 510 + 95 * Math.Max(0, r.NonWaterCount - 1);
                else if (recover)
                    score += protectedStart ? 480 : 325;
            }
            if (jelly)
            {
                score += 68;
                if (p.Available(Use.Negate))
                    score += p.Umi ? 190 : protectedStart ? 164 : recover ? 100 : 0;
            }
            if (p.Ocean)
                score += 52;
            if (p.Sea)
                score += 34 + (p.Bodies.Count > 0 ? 10 : 0);
            if (attack && (p.Umi || recover))
                score += 110 + (p.Bodies.Any(m => m.Water && m.FaceUp && r.Printed.ContainsKey(m.Id)
                    && r.Printed[m.Id].Level >= 5) ? 42 : 0);
            if (reef && !r.NoSpecial && !r.BanishSpell && p.Spaces > 0 && p.Umi)
            {
                int extensions = SonarTargets.Count(id => !p.Live(id) && (p.Deck.Contains(id) || p.Hand.Contains(id)));
                if (attack || (p.Ocean && p.Sea))
                    score += 92 * Math.Min(Math.Min(2, extensions), p.Spaces);
                else
                    score += 18;
            }
            if (whale)
                score += 98;
            if (p.Live(CardId.Raiho))
                score += 88;
            if (p.Live(CardId.Kraken))
                score += 42;
            int power = 0;
            foreach (Body body in p.Bodies)
            {
                if (body.FaceUp)
                    score += Math.Max(0, body.Power) / 42;
                if (body.CanAttack && body.Water)
                    power += Math.Max(0, body.Power);
            }
            if (r.Battle && (r.EnemyCount == 0 || (whale && p.Umi)))
            {
                score += power / 65;
                if (r.EnemyLife > 0 && power >= r.EnemyLife)
                    score += 2500;
            }
            if (r.EnemyPower >= r.Life && r.Life > 0 && p.Bodies.Count == 0)
                score -= 190;
            // Keep card advantage and live interruptions instead of blindly using
            // every once-per-turn effect. Duplicate starters have less follow-up.
            foreach (int id in p.Hand.Distinct())
            {
                if (id == CardId.AshBlossomJoyousSpring || id == CardId.InfiniteImpermanence
                    || id == CardId.CalledByTheGrave)
                    score += 74;
                else if (id == CardId.Kraken && p.Umi && p.CanSummonKraken
                    && p.Bodies.Any(m => m.FaceUp && m.Water
                    && m.Code != CardId.Kraken && (!m.Live || (m.Id != CardId.Kairyu && m.Id != CardId.Jellyfish))))
                    score += r.EnemyCount > 0 ? 105 : 59;
                else if (id == CardId.Kairyu || id == CardId.Jellyfish || id == CardId.Sonar)
                    score += 36;
                else if (id == CardId.Gagagigo || id == CardId.Raiho)
                    score += 3;
                else if (id == CardId.Atlantis && !p.Umi && p.Deck.Contains(CardId.Ocean))
                    score += 34;
                else
                    score += 13;
            }
            score += p.Hand.Count * 5;
            if (p.Available(Use.Normal))
                score += 7;
            return score;
        }

        private sealed class Node
        {
            public Position State;
            public Decision Start;
            public int Score;
        }

        private static Decision Search(Position root, Stopwatch clock, CancellationToken token)
        {
            const int depthLimit = 10, width = 32, perDepth = 384, nodeLimit = 2600;
            int visited = 0;
            var best = new Decision { Score = Evaluate(root) };
            var frontier = new List<Node> { new Node { State = root } };
            for (int depth = 0; depth < depthLimit && frontier.Count != 0; depth++)
            {
                var next = new List<Node>();
                foreach (var node in frontier)
                {
                    if (next.Count >= perDepth)
                        break;
                    foreach (var move in Expand(node.State, token))
                    {
                        if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs || ++visited > nodeLimit)
                            return best;
                        if (depth == 0 && !root.Rules.Offers.Any(o => o.Matches(move.Kind, move.Source, move.From)))
                            continue;
                        Position after = Resolve(node.State, move);
                        int score = Evaluate(after);
                        var start = node.Start ?? new Decision { First = move, Predicted = after };
                        if (score > best.Score)
                        {
                            best = start;
                            best.Score = score;
                        }
                        next.Add(new Node { Start = start, State = after, Score = score });
                        if (next.Count >= perDepth)
                            break;
                    }
                }
                if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                    break;
                frontier = next.OrderByDescending(n => n.Score).Take(width).ToList();
            }
            return best;
        }

        private const int BudgetMs = 180;

        private Decision Plan(MainPhase menu)
        {
            var clock = Stopwatch.StartNew();
            using (var request = new CancellationTokenSource())
            {
                lock (_requestLock)
                {
                    if (_disconnected)
                        return null;
                    _request = request;
                }
                bool entered = false;
                try
                {
                    request.CancelAfter(BudgetMs);
                    if (!ValidateDeck())
                        return null;
                    Position root = Capture(menu);
                    if (_expected != null)
                    {
                        bool matched = SameOutcome(_expected, root);
                        Logger.DebugWriteLine(matched ? "[Kairyu-Shin] Observed planned outcome." : "[Kairyu-Shin] Outcome changed. Replanning.");
                        _expected = null;
                    }
                    int remaining = BudgetMs - (int)clock.ElapsedMilliseconds;
                    if (remaining <= 0 || !SearchSlots.Wait(remaining, request.Token))
                        return null;
                    entered = true;
                    Decision result = Search(root, clock, request.Token);
                    if (request.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                        return null;
                    return result;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered)
                        SearchSlots.Release();
                    lock (_requestLock)
                        _request = null;
                }
            }
        }

        private static bool SameOutcome(Position predicted, Position observed)
        {
            return predicted.Ocean == observed.Ocean && predicted.Sea == observed.Sea
                && predicted.Spaces == observed.Spaces && predicted.Backrow == observed.Backrow
                && predicted.Rules.Search == observed.Rules.Search
                && predicted.Hand.OrderBy(i => i).SequenceEqual(observed.Hand.OrderBy(i => i))
                && predicted.Deck.OrderBy(i => i).SequenceEqual(observed.Deck.OrderBy(i => i))
                && predicted.Grave.OrderBy(i => i).SequenceEqual(observed.Grave.OrderBy(i => i))
                && predicted.Bodies.Select(m => m.Live ? m.Id : -m.Id).OrderBy(i => i)
                    .SequenceEqual(observed.Bodies.Select(m => m.Live ? m.Id : -m.Id).OrderBy(i => i));
        }

        private bool TryPlan(Func<bool> fallback)
        {
            if (_disconnected || Card == null || Card.Controller != 0)
                return false;
            if (Duel.Player != 0 || Duel.CurrentChain.Count != 0 || Duel.SolvingChainIndex != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || AI.SelectingEffectYn || CurrentTiming != -1)
                return fallback();
            if (Type == ExecutorType.Activate && !MainEffect(Card, ActivateDescription))
                return false;
            if (_menu != Duel.MainPhase)
            {
                _menu = Duel.MainPhase;
                _decision = Plan(_menu);
            }
            if (_decision == null)
                return !_disconnected && fallback();
            Move move = _decision.First;
            if (move == null || !move.Matches(Type, Card.Id, Card.Location))
                return false;
            // No speculative queues. Keep the payment and search target only for
            // the accepted action, then bind them to its actual chain index.
            _pending = _decision;
            _link = 0;
            if (move.Kind != ExecutorType.Activate)
                _expected = _decision.Predicted;
            Logger.DebugWriteLine("[Kairyu-Shin] Chose " + move.Kind + " " + move.Source + " target " + move.Target
                + " payment " + move.Payment + " from " + move.PayFrom + " score " + _decision.Score);
            _decision = null;
            _menu = null;
            return true;
        }

        private void RetireMenu()
        {
            lock (_requestLock)
            {
                if (_request != null)
                    _request.Cancel();
                _menu = null;
                _decision = null;
            }
        }

        private void ResetAction()
        {
            RetireMenu();
            _pending = null;
            _link = 0;
        }

        private void OnDisconnected(Exception error)
        {
            lock (_requestLock)
                _disconnected = true;
            ResetAction();
            _expected = null;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            if (Duel.Phase == DuelPhase.BattleStart)
                ResetAttacks();
            ResetAction();
            _expected = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                _used |= Use.Normal;
                _summons++;
            }
            ResetAction();
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            int own = Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            _summons += own;
            if (own > 0)
                _specials++;
            RetireMenu();
            if (_pending != null && _pending.First.Kind == ExecutorType.SpSummon)
                ResetAction();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            ObserveAttack();
            RetireMenu();
            if (player != 0 || card == null)
                return;
            if (_pending != null && _pending.First.Kind == ExecutorType.Activate && _link == 0
                && _pending.First.Source == card.Id)
                _link = Duel.CurrentChain.Count + 1;
            if (card.IsCode(CardId.Kairyu))
                _used |= Use.Kairyu;
            if (card.IsCode(CardId.Penguin))
                _used |= Use.Penguin;
            if (card.IsCode(CardId.Kraken) && card.Location == CardLocation.Hand)
                _used |= Use.Kraken;
            if (card.IsCode(CardId.Jellyfish))
                _used |= Duel.CurrentChain.Count == 0 ? Use.Jellyfish : Use.Negate;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            RetireMenu();
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null)
                return;
            if (link.ActivatePlayer != 0)
            {
                // Chixiao's search and negate share the same usage limit.
                if (link.IsActivateCode((int)Floodgate.SwordsoulGrandmaster_Chixiao)
                    || (link.IsActivateCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.BaronnedeFleur)
                        && link.ActivateDescription == Util.GetStringId(link.ActivateId, 1)))
                    _spentNegates.Add(link.ActivateId);
                return;
            }
            if (link.IsActivateCode(CardId.StealthAttack)
                && link.ActivateDescription == Util.GetStringId(CardId.StealthAttack, 1))
                _stealthUsed = true;
            bool negated = Duel.IsCurrentSolvingChainNegated();
            if (!negated)
            {
                if (link.IsActivateCode(CardId.Tachyon))
                    _used |= Use.Tachyon | Use.XyzExtra;
                if (link.IsActivateCode(CardId.Sonar))
                    _used |= Use.Sonar;
                if (link.IsActivateCode(CardId.Penguin))
                    _used |= Use.WaterExtra;
                if (link.IsActivateCode(CardId.Reef))
                    _reefTurns = Duel.Player == 0 ? 3 : 2;
                if (link.IsActivateCode(CardId.Whale) && link.ActivateDescription == Util.GetStringId(CardId.Whale, 0))
                    _directAttack = true;
            }
            if (_pending != null && _link == Duel.SolvingChainIndex && link.IsActivateCode(_pending.First.Source))
            {
                _expected = negated ? null : _pending.Predicted;
                if ((_pending.First.Source == CardId.Jellyfish || _pending.First.Source == CardId.Penguin)
                    && !_pending.CostObserved)
                    Logger.DebugWriteLine("[Kairyu-Shin] Expected payment not observed. Recheck the next menu.");
                if (negated)
                    Logger.DebugWriteLine("[Kairyu-Shin] Effect negated. Replan with observed costs.");
                ResetAction();
            }
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            ResetAction();
        }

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

        private bool NecrovalleyActive()
        {
            return Bot.HasInSpellZone(CardId.Necrovalley, true, true)
                || Enemy.HasInSpellZone(CardId.Necrovalley, true, true);
        }

        private bool CanRestore()
        {
            return Hand(CardId.Ocean) || (!NecrovalleyActive() && (Grave(CardId.Ocean)
                || (Grave(CardId.SeaStealthII) && Bot.GetSpellCountWithoutField() < 5)));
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

        // Skill Drain disables a face-up body. Sea Stealth Attack can remove
        // that exact body as cost before the resolving Dragon checks the field.
        private bool CanEvadeDrain(ClientCard dragon)
        {
            return dragon != null && dragon.Controller == 0 && dragon.IsCode(CardId.Kairyu)
                && dragon.Location == CardLocation.MonsterZone && dragon.IsFaceup() && dragon.IsDisabled()
                && dragon.HasAttribute(CardAttribute.Water) && !DefaultCheckWhetherCardIdIsNegated(CardId.Kairyu)
                && (Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true))
                && !_stealthUsed && HasUmi() && Bot.HasInSpellZone(CardId.StealthAttack, true, true)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.StealthAttack)
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private ClientCard DrainTarget()
        {
            if (Duel.SolvingChainIndex != 0)
                return null;
            var link = Duel.CurrentChainInfo.LastOrDefault(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Kairyu));
            return link != null && CanEvadeDrain(link.RelatedCard) ? link.RelatedCard : null;
        }

        private bool UseDragon()
        {
            if (Card.IsDisabled())
                return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                    && Duel.CurrentChain.Count == 0 && (ActivateDescription == 0 || ActivateDescription == -1)
                    && (_used & Use.Kairyu) == 0 && CanEvadeDrain(Card) && DefaultCheckWhetherBotCanSearch()
                    && Support.Any(id => Bot.HasInDeck(id));
            return TryPlan(() => Ready() && DefaultCheckWhetherBotCanSearch());
        }

        private static int Disruption(ClientCard monster)
        {
            if (monster.IsCode((int)Floodgate.BaronnedeFleur, (int)Floodgate.CyberDragonInfinity))
                return 4;
            if (monster.IsCode((int)Floodgate.SwordsoulGrandmaster_Chixiao))
                return 3;
            if (monster.IsCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.NaturiaBeast,
                (int)Floodgate.NaturiaExterio))
                return 2;
            return monster.IsFloodgate() ? 1 : 0;
        }

        private bool BreakBoard()
        {
            // Imperm loses its hand activation as soon as Ocean is played.
            return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.CurrentChain.Count == 0
                && Card.Location == CardLocation.Hand && Bot.GetFieldCount() == 0 && Ready()
                && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && Disruption(c) > 0
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget());
        }

        private bool UseJellyfish()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Jellyfish, 1) || (ActivateDescription == -1 && Respond()))
                return Respond() && HasUmi();
            if (Duel.CurrentChain.Count != 0 || !CanSendUmi()
                || DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck))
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
            if (!NecrovalleyActive() && Bot.Graveyard.Any(c => SonarTargets.Contains(c.Id)))
                return true;
            if (!Bot.Hand.Any(c => SonarTargets.Contains(c.Id)))
                return false;
            // This trigger precedes the attack declaration. Spend a hand monster
            // for one turn of defense if the current blockers leave lethal damage.
            return Hand(CardId.Whale) || Field(CardId.StealthAttack)
                || (Duel.Player == 1 && (Hand(CardId.Kraken) || Bot.UnderAttack || LethalAtBattleStart()));
        }

        private ClientCard PendingKraken(out ClientCard rescue)
        {
            // Kraken must reach the hand on resolution to negate the attack.
            rescue = null;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.MonsterZone
                    && link.IsActivateCode(CardId.Kraken) && link.ActivateDescription == Util.GetStringId(CardId.Kraken, 1)
                    && !Duel.NegatedChainIndexList.Contains(i + 1) && link.RelatedCard != null
                    && link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.Controller == 0)
                {
                    for (int j = Duel.CurrentChainInfo.Count - 1; j > i; --j)
                    {
                        ChainInfo reply = Duel.CurrentChainInfo[j];
                        if (reply.ActivatePlayer != 1 || Duel.NegatedChainIndexList.Contains(j + 1))
                            continue;
                        // Banish a different WATER before Break can destroy it.
                        // A negate targeting that ally alone does not warrant this.
                        if (reply.IsActivateCode(CardId.RaigekiBreak))
                        {
                            ClientCard target = Bot.GetFaceupMonsters().FirstOrDefault(c => c != link.RelatedCard
                                && c.HasAttribute(CardAttribute.Water) && reply.Targets.Contains(c));
                            if (target != null)
                            {
                                rescue = target;
                                break;
                            }
                            // Stealth also shields face-up backrow on resolution.
                            // Let a direct threat to a WATER take priority if both are in the chain.
                            if (rescue == null && Bot.GetSpells().Any(c => reply.Targets.Contains(c) && !CycloneTargets(c)
                                && (IsUmi(c) || (c.IsFaceup() && c.IsCode(CardId.StealthAttack)))))
                                rescue = Bot.GetFaceupMonsters().Where(c => c != link.RelatedCard
                                    && c.HasAttribute(CardAttribute.Water))
                                    .OrderByDescending(c => c == _temporaryMonster).ThenByDescending(Spare)
                                    .ThenBy(c => c.IsCode(CardId.Kairyu)).ThenBy(c => c.Attack)
                                    .FirstOrDefault(c => SafeShieldPayment(link.RelatedCard, c));
                        }
                        // A higher link targeting Kraken can stop the return.
                        if (reply.Targets.Contains(link.RelatedCard) && Bot.BattlingMonster != link.RelatedCard
                            && SaveDefender())
                            rescue = Bot.BattlingMonster;
                    }
                    return link.RelatedCard;
                }
            }
            return null;
        }

        private void ResetAttacks()
        {
            _declaredAttacks.Clear();
            _observedAttacker = null;
        }

        private void ObserveAttack()
        {
            // The battle menu only updates Attacked for our monsters. Observe the
            // opponent's public attacker once across chain prompts and target replays.
            if (Duel.Player != 1 || Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle)
                return;
            ClientCard attacker = Enemy.BattlingMonster;
            if (attacker == _observedAttacker)
                return;
            _observedAttacker = attacker;
            if (attacker == null || attacker.Controller != 1 || attacker.Location != CardLocation.MonsterZone || !attacker.IsFaceup())
                return;
            int spent;
            _declaredAttacks.TryGetValue(attacker, out spent);
            _declaredAttacks[attacker] = spent + 1;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            ObserveAttack();
        }

        private static bool HasExtraAttack(ClientCard attacker)
        {
            return !attacker.IsDisabled() && attacker.IsCode(CardId.CyberTwinDragon, CardId.Mataza, CardId.Hayabusa);
        }

        private IEnumerable<ClientCard> VisibleAttacks(bool remainingOnly)
        {
            // Kraken negates one attack. A public, unconditional second attack
            // can still hit directly after the last blocker leaves.
            foreach (ClientCard attacker in Enemy.GetFaceupMonsters())
            {
                if (!attacker.IsAttack() || attacker.Attack <= 0)
                    continue;
                int attacks = HasExtraAttack(attacker) ? 2 : 1;
                if (remainingOnly)
                {
                    int spent;
                    _declaredAttacks.TryGetValue(attacker, out spent);
                    if (attacker == Enemy.BattlingMonster || attacker.Attacked)
                        spent = Math.Max(1, spent);
                    attacks -= spent;
                }
                for (int i = 0; i < attacks; ++i)
                    yield return attacker;
            }
        }

        private bool SafeShieldPayment(ClientCard kraken, ClientCard payment)
        {
            var blockers = Bot.GetMonsters().Where(c => c != kraken && c != payment).ToList();
            return Bot.LifePoints <= 0 || BattleDamageEstimate(VisibleAttacks(true), blockers) < Bot.LifePoints;
        }

        private ClientCard PreventLethalTarget(IList<ClientCard> cards)
        {
            if (Duel.Player != 1 || Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle
                || Bot.LifePoints <= 0 || cards.Count < 2)
                return null;
            var attacks = VisibleAttacks(true).ToList();
            // AttackDisabled clears both fields after Kraken's successful negate.
            ClientCard current = Enemy.BattlingMonster;
            if (Bot.UnderAttack && current != null && Enemy.GetFaceupMonsters().Contains(current))
                attacks.Add(current);
            var blockers = Bot.GetMonsters();
            if (BattleDamageEstimate(attacks, blockers) < Bot.LifePoints)
                return null;
            // Recheck each offered attacker once, removing all strikes of this instance.
            return attacks.Distinct().Where(c => cards.Contains(c) && !CanSurviveDestruction(c))
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault(c => BattleDamageEstimate(attacks.Where(other => other != c), blockers) < Bot.LifePoints);
        }

        private static int PiercingMultiplier(ClientCard attacker)
        {
            if (attacker.IsDisabled())
                return 0;
            if (attacker.IsCode(_CardId.BlueEyesChaosMAXDragon))
                return 2;
            return attacker.IsCode(CardId.CyberEndDragon, CardId.SpearDragon, CardId.AncientGearGolem,
                _CardId.UltimateAncientGearGolem, CardId.TwinSwordMarauder) ? 1 : 0;
        }

        private static int DamageOnDestruction(ClientCard attacker, ClientCard blocker, int pierce)
        {
            int margin = attacker.Attack - Math.Max(0, blocker.GetDefensePower());
            if (margin < 0 || (margin == 0 && !blocker.IsAttack()))
                return -1;
            int loss = margin * (blocker.IsAttack() ? 1 : pierce);
            return blocker.IsCode(CardId.OjamaToken) ? loss + 300 : loss;
        }

        private static void RecordBattle(int[] blocked, int[] withDirect, int[] lastStrike, int mask, int next, int loss)
        {
            blocked[next] = Math.Max(blocked[next], blocked[mask] + loss);
            withDirect[next] = Math.Max(withDirect[next], withDirect[mask] + loss);
            if (lastStrike[mask] >= 0)
                lastStrike[next] = Math.Max(lastStrike[next], lastStrike[mask] + loss);
        }

        private static int BattleDamageEstimate(IEnumerable<ClientCard> attackers, IList<ClientCard> blockers)
        {
            // Each mask records which of at most seven blockers can be destroyed.
            // Track damage both with and without reserving unused attacks for direct hits.
            int[] withDirect = Enumerable.Repeat(-1, 1 << blockers.Count).ToArray();
            int[] blocked = new int[withDirect.Length];
            // Only one Marauder can clear the final defender and immediately hit directly.
            int[] lastStrike = Enumerable.Repeat(-1, withDirect.Length).ToArray();
            withDirect[0] = 0;
            foreach (ClientCard attacker in attackers)
            {
                int pierce = PiercingMultiplier(attacker);
                bool marauder = pierce > 0 && attacker.IsCode(CardId.TwinSwordMarauder);
                for (int mask = withDirect.Length - 1; mask >= 0; --mask)
                {
                    if (withDirect[mask] < 0)
                        continue;
                    for (int i = 0; i < blockers.Count; ++i)
                    {
                        int next = mask | (1 << i);
                        if (next == mask)
                            continue;
                        ClientCard blocker = blockers[i];
                        int loss = DamageOnDestruction(attacker, blocker, pierce);
                        if (loss < 0)
                            continue;
                        RecordBattle(blocked, withDirect, lastStrike, mask, next, loss);
                        // A surviving defense target takes no damage and still blocks direct attacks.
                        // Hitting another target after it is already covered by the single-hit choices.
                        if (!marauder || !blocker.IsDefense())
                            continue;
                        lastStrike[next] = Math.Max(lastStrike[next], withDirect[mask] + loss + attacker.Attack);
                        for (int j = 0; j < blockers.Count; ++j)
                        {
                            int second = next | (1 << j);
                            if (second == next)
                                continue;
                            int followUp = DamageOnDestruction(attacker, blockers[j], pierce);
                            if (followUp >= 0)
                                RecordBattle(blocked, withDirect, lastStrike, mask, second, loss + followUp);
                        }
                    }
                    withDirect[mask] += attacker.Attack;
                    if (lastStrike[mask] >= 0)
                        lastStrike[mask] += attacker.Attack;
                }
            }
            int clear = withDirect.Length - 1;
            return Math.Max(blocked.Max(), Math.Max(withDirect[clear], lastStrike[clear]));
        }

        private int PendingNibiru()
        {
            if (Duel.SolvingChainIndex != 0)
                return -1;
            for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.Hand
                    && link.IsActivateCode(_CardId.NibiruThePrimalBeing) && !Duel.NegatedChainIndexList.Contains(i + 1))
                    return i;
            }
            return -1;
        }

        private bool NeedsNibiruRescue()
        {
            int index = PendingNibiru();
            if (index < 0)
                return false;
            // Jellyfish can only negate the immediately preceding link.
            if (index + 1 == Duel.CurrentChainInfo.Count)
                return true;
            ChainInfo reply = Duel.CurrentChainInfo[index + 1];
            if (reply.ActivatePlayer != 0 || !reply.IsActivateCode(CardId.Jellyfish)
                || reply.ActivateDescription != Util.GetStringId(CardId.Jellyfish, 1)
                || Duel.NegatedChainIndexList.Contains(index + 2))
                return true;
            // Called by the Grave negates Jellyfish by name even if the field copy leaves.
            for (int i = index + 2; i < Duel.CurrentChainInfo.Count; ++i)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer == 1 && link.IsActivateCode(CardId.CalledByTheGrave)
                    && !Duel.NegatedChainIndexList.Contains(i + 1) && link.Targets.Any(c =>
                        c.Controller == 0 && c.Location == CardLocation.Grave && c.IsCode(CardId.Jellyfish)))
                    return true;
            }
            return false;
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
            ClientCard rescue;
            if (PendingKraken(out rescue) != null)
                return rescue != null;
            if (ActivateDescription == Util.GetStringId(CardId.StealthAttack, 1)
                && (DrainTarget() != null || (NeedsNibiruRescue() && Bot.GetFaceupMonsters().Any(c =>
                    c.HasAttribute(CardAttribute.Water) && !c.HasType(CardType.Token)))))
                return true;
            // The core can advance directly from BattleStart to Main2. Protect the
            // temporary body on a real battle prompt, before its end-of-battle destruction.
            if (SaveRevival() || SaveDefender())
                return true;
            return Respond() && (Bot.GetFaceupMonsters().Any(c => c.HasAttribute(CardAttribute.Water)
                && DefaultOnBecomeTarget(c)) || Bot.GetSpells().Any(c => c.IsFaceup()
                    && DefaultOnBecomeTarget(c) && !CycloneTargets(c)));
        }

        private bool CycloneTargets(ClientCard card)
        {
            // Stealth prevents destruction only. A different target in the same chain may still need it.
            return Duel.CurrentChainInfo.Where((link, index) => link.ActivatePlayer == 1
                && link.IsActivateCode(_CardId.CosmicCyclone) && !Duel.NegatedChainIndexList.Contains(index + 1))
                .Any(link => link.Targets.Contains(card));
        }

        private bool SaveRevival()
        {
            if (_temporaryMonster == null || !_temporaryMonster.IsFaceup() ||
                Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle)
                return false;
            if (Duel.Player == 1 && _temporaryMonster.IsCode(CardId.Kraken) && Enemy.GetMonsterCount() != 0)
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
            if (power < defender.GetDefensePower() || (power == defender.GetDefensePower() && (!defender.IsAttack() || power <= 0)))
                return false;
            // Removing the defender allows the current attack to replay, including
            // against a weaker defense target. Count later attacks only once.
            if (DamageOnDestruction(attacker, defender, PiercingMultiplier(attacker)) >= Bot.LifePoints)
                return true;
            var blockers = Bot.GetMonsters().Where(c => c != defender).ToList();
            var replay = new[] { attacker }.Concat(VisibleAttacks(true));
            return BattleDamageEstimate(replay, blockers) < Bot.LifePoints;
        }

        private bool UseReef()
        {
            // Wait for the tribute or its negate to resolve before deploying new bodies.
            if (!Ready() || PendingNibiru() >= 0)
                return false;
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone))
                return false;
            // Sea Stealth II has not become Umi while its card activation is pending.
            // Its later Battle Phase effect uses a different description.
            var waters = Bot.GetSpells().Where(c => IsUmi(c) && !Duel.CurrentChainInfo.Any(pending =>
                pending.ActivatePlayer == 0 && pending.RelatedCard == c && pending.IsActivateCode(CardId.SeaStealthII)
                && pending.ActivateDescription == 0)).ToList();
            if (waters.Count == 0)
                return false;
            // Chain to the trap activation, never its temporary banish. Reef resolves
            // first, then Stealth Attack can activate the Umi just sent as cost.
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.StealthAttack))
            {
                if (link.ActivateDescription != 0)
                    return false;
                // Necrovalley excludes the paid Umi from Stealth's graveyard choices.
                // Without a second Umi, only pay for an independent reason below.
                if (waters.Count > 1 || Hand(CardId.Ocean) || !NecrovalleyActive())
                    return true;
            }
            if (waters.Any(DefaultOnBecomeTarget))
                return true;
            if (waters.Count >= 2)
                return BattleEmergency() || !Active(CardId.Kairyu) || !Active(CardId.Jellyfish) || Duel.Phase == DuelPhase.End;
            // Spend the last Umi for blockers against plausible lethal damage
            // when no live lock or battle protection needs it.
            if (ReefEmergency() && !Active(CardId.Kairyu) && !Active(CardId.Jellyfish)
                && !Active(CardId.Whale) && !Active(CardId.Kraken) && !Bot.GetFaceupMonsters().Any(StealthBattle))
                return true;
            return Duel.Player == 1 && Duel.Phase == DuelPhase.End &&
                (!Active(CardId.Kairyu) || Hand(CardId.Ocean) || Hand(CardId.SeaStealthII));
        }

        private bool ReefEmergency()
        {
            // The phase can still be BattleStart after damage. Only our
            // attackers have an updated Attacked flag in the battle menu.
            const int battleStart = 0x8, attackDeclaration = 0x1000;
            if (Duel.Player != 1 || CurrentTiming == -1 || Bot.LifePoints <= 0)
                return false;
            if ((CurrentTiming & battleStart) != 0 && Duel.Phase == DuelPhase.BattleStart)
                return LethalAtBattleStart();
            ClientCard attacker = Enemy.BattlingMonster;
            return (CurrentTiming & attackDeclaration) != 0 && Bot.UnderAttack && Bot.BattlingMonster == null
                && Bot.GetMonsterCount() == 0 && attacker != null && attacker.GetAttackPower() >= Bot.LifePoints;
        }

        private bool LethalAtBattleStart()
        {
            var attackers = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && c.Attack > 0).ToList();
            if (attackers.Any(c => HasExtraAttack(c) || PiercingMultiplier(c) > 0))
                return Bot.LifePoints > 0 && BattleDamageEstimate(VisibleAttacks(false), Bot.GetMonsters()) >= Bot.LifePoints;

            // Upper estimate for ordinary combat. Charge the weakest attacks
            // to blockers, leaving the strongest hits available for direct
            // damage. A defense-position blocker absorbs one whole attack.
            var hits = attackers.Select(c => c.Attack).OrderBy(a => a).ToList();
            var blocks = Bot.GetMonsters().Select(c => c.IsAttack() ? Math.Max(0, c.Attack) : int.MaxValue)
                .OrderBy(a => a).Take(hits.Count).Reverse().ToList();
            int damage = hits.Sum();
            for (int i = 0; i < blocks.Count; ++i)
                damage -= Math.Min(hits[i], blocks[i]);
            return Bot.LifePoints > 0 && damage >= Bot.LifePoints;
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
            Move move = _pending != null && _pending.First.Kind == ExecutorType.Summon ? _pending.First : null;
            return AI.FindTributeSelection(cards.Distinct().OrderByDescending(c => move != null
                && (c.Id == move.Payment || c.Id == move.SecondTribute)).ThenByDescending(Spare)
                .ThenBy(c => c.IsCode(CardId.Kairyu))
                .ThenBy(c => c.Attack).ToList(), min, max);
        }

        private bool ExtraAllowed()
        {
            if ((_used & Use.XyzExtra) != 0 && !Card.HasType(CardType.Xyz))
                return false;
            if ((_used & Use.WaterExtra) != 0 || _reefTurns > 0)
                return Card.Attribute != 0 ? Card.HasAttribute(CardAttribute.Water)
                    : Card.Data != null && Card.Data.Attribute == (int)CardAttribute.Water;
            return true;
        }

        private bool SummonNumber()
        {
            if (!ExtraAllowed())
                return false;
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
            if (!ExtraAllowed() || !EnemyBoard() || Bot.Hand.Count == 0)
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
            if (card.IsCode(CardId.Tachyon) && !Hand(CardId.Kairyu) && !Active(CardId.Kairyu))
                return 65;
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

        private bool BattleEmergency()
        {
            if (Duel.Player != 1 || Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle || Bot.LifePoints <= 0)
                return false;
            var threats = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).ToList();
            if (threats.Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints)
                return true;
            // More bodies cannot stop a lethal piercing attack through an existing defender.
            var blockers = Bot.GetMonsters();
            return blockers.Any(c => c.IsDefense()) && threats.Any(c => PiercingMultiplier(c) > 0)
                && BattleDamageEstimate(VisibleAttacks(false), blockers) >= Bot.LifePoints;
        }

        private int Reinforcement(ClientCard card, bool emergency)
        {
            if (emergency)
            {
                if (card.IsCode(CardId.Whale) && !Active(CardId.Whale)) return -2;
                if (card.IsCode(CardId.Kraken) && !Active(CardId.Kraken)) return -1;
            }
            if (card.IsCode(CardId.Kairyu) && !Active(CardId.Kairyu)) return 0;
            if (card.IsCode(CardId.Jellyfish) && !Active(CardId.Jellyfish)) return 1;
            if (card.IsCode(CardId.Whale) && !Active(CardId.Whale)) return 2;
            if (card.IsCode(CardId.Kraken) && !Active(CardId.Kraken)) return 3;
            return card.IsCode(CardId.Gagagigo) ? 5 : 4;
        }

        private Move PendingMove(int source)
        {
            if (_pending == null || _link <= 0 || _pending.First.Source != source)
                return null;
            int current = Duel.SolvingChainIndex != 0 ? Duel.SolvingChainIndex : Duel.CurrentChain.Count;
            ChainInfo link = RouteLink();
            return current == _link && link != null && link.IsActivateCode(source)
                && !Duel.IsCurrentSolvingChainNegated() ? _pending.First : null;
        }

        private ClientCard PlannedSelection(int source, IList<ClientCard> cards, int hint)
        {
            Move move = PendingMove(source);
            if (move == null)
                return null;
            bool solving = Duel.SolvingChainIndex != 0;
            if (!solving && hint == HintMsg.Confirm && move.Reveal != 0)
                return cards.FirstOrDefault(c => c.Location == CardLocation.Extra && c.Id == move.Reveal);
            if (solving && hint == HintMsg.AddToHand && move.Target != 0 && source != CardId.Jellyfish)
                return cards.FirstOrDefault(c => c.Location == CardLocation.Deck && c.Id == move.Target);
            if (solving && hint == HintMsg.SpSummon && source == CardId.Jellyfish)
                return cards.FirstOrDefault(c => c.Location == CardLocation.Hand && c.Id == move.Target);
            if ((!solving && source == CardId.Penguin && (hint == HintMsg.Discard || cards.All(c => c.Location == CardLocation.Hand)))
                || (!solving && source == CardId.Jellyfish && hint == HintMsg.ToGrave)
                || (solving && source == CardId.Tachyon && hint == HintMsg.ToDeck))
                return cards.FirstOrDefault(c => c.Location == move.PayFrom && c.Id == move.Payment);
            return null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || min > max)
                return null;
            var own = cards.Where(c => c != null && c.Controller == 0).Distinct().ToList();
            if (source == CardId.InfiniteImpermanence && hint == HintMsg.Disable && min <= 1 && Duel.SolvingChainIndex == 0)
            {
                var target = cards.Where(c => c != null && c.Controller == 1 && c.IsFaceup() && c.Location == CardLocation.MonsterZone)
                    .OrderByDescending(Disruption).ThenByDescending(c => c.Attack).FirstOrDefault();
                return target != null ? new[] { target } : null;
            }
            ClientCard planned = min <= 1 ? PlannedSelection(source, own, hint) : null;
            if (planned != null)
                return new[] { planned };
            if (source == CardId.Reef && hint == HintMsg.SpSummon)
            {
                // SelectSubGroup may offer one pick per packet, including a finishable second pick.
                bool emergency = BattleEmergency();
                var picks = own.OrderBy(c => Reinforcement(c, emergency)).ThenBy(c => c.Location != CardLocation.Deck)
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
            if (source == CardId.StealthAttack && hint == HintMsg.Remove)
            {
                ClientCard rescue;
                ClientCard pending = PendingKraken(out rescue);
                if (pending != null)
                {
                    own.Remove(pending);
                    if (rescue != null && own.Contains(rescue))
                        return new[] { rescue };
                }
                ClientCard dragon = DrainTarget();
                if (dragon != null && own.Contains(dragon))
                    return new[] { dragon };
                if (NeedsNibiruRescue())
                {
                    // Nibiru tributes on resolution. Preserve the lock for the End Phase return.
                    return Prefer(own.Where(c => c.Location == CardLocation.MonsterZone && c.IsFaceup()
                        && c.HasAttribute(CardAttribute.Water) && !c.HasType(CardType.Token)).ToList(),
                        min, max, CardId.Kairyu, CardId.Jellyfish, CardId.Whale, CardId.Kraken,
                        CardId.Raiho, CardId.Gagagigo, CardId.Atlantis, CardId.Penguin);
                }
            }
            if (source == CardId.StealthAttack && hint == HintMsg.Remove && SaveDefender() && own.Contains(Bot.BattlingMonster))
                return new[] { Bot.BattlingMonster };
            if ((source == CardId.StealthAttack && hint == HintMsg.Remove) || (source == CardId.Kraken && hint == HintMsg.ReturnToHand))
                return own.Count == 0 ? null : own.OrderByDescending(DefaultOnBecomeTarget)
                    .ThenByDescending(c => c == _temporaryMonster).ThenByDescending(Spare)
                    .ThenBy(c => c.IsCode(CardId.Kairyu)).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == CardId.SeaStealthII && hint == HintMsg.SpSummon)
            {
                bool emergency = BattleEmergency();
                return own.Count == 0 ? null : own.OrderByDescending(c => Duel.Player == 1
                    && c.IsCode(CardId.Kraken) && !Active(CardId.Kraken) && Enemy.GetMonsterCount() > 0)
                    .ThenBy(c => c.Location != CardLocation.Grave).ThenBy(c => Reinforcement(c, emergency)).Take(1).ToList();
            }
            if (source == CardId.Whale && hint == HintMsg.SpSummon)
                return Prefer(own, min, max, CardId.Raiho);
            if ((source == CardId.Whale || source == CardId.Kraken) && hint == HintMsg.Destroy)
            {
                ClientCard target = PreventLethalTarget(cards);
                return target != null ? new[] { target } : Threat(cards, min, max);
            }
            if ((source == CardId.Ark || source == CardId.DarkArk) && hint == HintMsg.XyzMaterial)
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
                {
                    Move move = PendingMove(CardId.Penguin);
                    return move == null ? !Hand(CardId.Kraken) : move.SetPenguin;
                }
                if (link.IsActivateCode(CardId.Sonar) && desc == Util.GetStringId(CardId.Sonar, 0))
                {
                    Move move = PendingMove(CardId.Sonar);
                    return move == null || move.SummonNormal;
                }
                if ((link.IsActivateCode(CardId.Reef) && desc == Util.GetStringId(CardId.Reef, 0))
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
            ObserveAttack();
            if (card != null && previousLocation == (int)CardLocation.MonsterZone
                && currentLocation != (int)CardLocation.MonsterZone)
                _declaredAttacks.Remove(card);
            RetireMenu();
            if (_pending != null && card != null && previousControler == 0 && currentControler == 0
                && card.Id == _pending.First.Payment && (CardLocation)previousLocation == _pending.First.PayFrom
                && (currentLocation == (int)CardLocation.Grave || currentLocation == (int)CardLocation.Removed))
            {
                _pending.CostObserved = true;
                Logger.DebugWriteLine("[Kairyu-Shin] Observed cost " + card.Id + " to " + (CardLocation)currentLocation);
            }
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
            ResetAction();
            _expected = null;
            _temporaryMonster = null;
            _directAttack = false;
            _stealthUsed = false;
            _spentNegates.Clear();
            ResetAttacks();
            _used = Use.None;
            _summons = _specials = 0;
            _reefTurns = Duel.Turn <= 1 ? 0 : Math.Max(0, _reefTurns - 1);
            if (Duel.Turn <= 1)
                _validated = false;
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

        private bool CanSurviveDestruction(ClientCard defender)
        {
            if (!defender.IsFaceup() || defender.IsDisabled())
                return false;
            // Chaos MAX resists effect destruction. Do not assume both of
            // Chaotic's protections have been spent.
            if (defender.IsCode(CardId.Chaotic) || defender.IsCode(_CardId.BlueEyesChaosMAXDragon))
                return true;
            // Chengying can banish a graveyard card instead.
            return defender.IsCode(CardId.Chengying) && Enemy.Graveyard.Count > 0
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !NecrovalleyActive();
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (!base.OnPreBattleBetween(attacker, defender))
                return false;
            if (StealthBattle(attacker) && !defender.IsMonsterHasPreventActivationEffectInBattle()
                && !defender.IsMonsterInvincible() && !CanSurviveDestruction(defender))
                attacker.RealPower = Math.Max(attacker.RealPower, defender.RealPower + 1);
            return true;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.SpellZone || (available & Zones.SpellZones) == 0)
                return base.OnSelectPlace(cardId, player, location, available);
            // Avoid an observed negated column, then avoid opposing set cards
            // without making assumptions about their hidden identity.
            int column = Enumerable.Range(0, 5).Where(i => (available & (1 << i)) != 0)
                .OrderBy(i => infiniteImpermanenceNegatedColumns.Contains(i))
                .ThenBy(i => Enemy.SpellZone[4 - i] != null && Enemy.SpellZone[4 - i].IsFacedown())
                .First();
            return 1 << column;
        }

        public override bool OnSelectBattleReplay()
        {
            var attacker = Bot.BattlingMonster;
            return (_directAttack && attacker != null && attacker.HasAttribute(CardAttribute.Water)
                && attacker.Attack > 0) || base.OnSelectBattleReplay();
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            var lethal = attackers.Where(c => c.CanDirectAttack && Enemy.LifePoints > 0 && c.Attack >= Enemy.LifePoints)
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            return lethal != null ? AI.Attack(lethal, null) : base.OnBattle(attackers, defenders);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
                return null;
            var direct = attackers.Where(c => c.CanDirectAttack && c.HasAttribute(CardAttribute.Water))
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (direct != null)
                return direct;
            // Break the largest wall at the start of damage so weaker attackers
            // can still connect. Prefer the lowest-power eligible attacker.
            return attackers.Where(StealthBattle).OrderBy(c => c.Attack).FirstOrDefault();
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
