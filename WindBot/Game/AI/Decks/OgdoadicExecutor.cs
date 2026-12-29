using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using YGOSharp.OCGWrapper;
using static WindBot.Game.AI.Decks.OgdoadicExecutor.CardId;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Re-evaluate the next step from public zones after each response. No future
    // summon, successful search or revival is assumed when accepting an offer.
    [Deck("Ogdoadic", "AI_Ogdoadic", "Normal")]
    public class OgdoadicExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Nunu = 36010310; // Nunu, the Ogdoadic Remnant
            public const int Nauya = 62405028; // Nauya, the Ogdoadic Remnant
            public const int Zohah = 35998832; // Zohah, the Ogdoadic Boundless
            public const int Keurse = 62383431; // Keurse, the Ogdoadic Light
            public const int Aron = 34172284; // Aron, the Ogdoadic King
            public const int NightSword = 20295753; // Night Sword Serpent
            public const int Habakiri = 13332685; // Ame no Habakiri no Mitsurugi
            public const int Murakumo = 19899073; // Ame no Murakumo no Mitsurugi
            public const int Futsu = 55397172; // Futsu no Mitama no Mitsurugi
            public const int Aramasa = 40543231; // Mitsurugi no Mikoto, Aramasa
            public const int Saji = 18176525; // Mitsurugi no Mikoto, Saji
            public const int Kusanagi = 82782870; // Mitsurugi no Mikoto, Kusanagi
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int SnakeRain = 17189677; // Snake Rain
            public const int Lily = 24050692; // Ogdoadic Water Lily
            public const int Daybreak = 78789356; // Ogdoadic Daybreak
            public const int Prayers = 45171524; // Mitsurugi Prayers
            public const int Ritual = 81560239; // Mitsurugi Ritual
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Purification = 17954937; // Mitsurugi Great Purification

            // Extra Deck
            public const int King = 11398059; // King of the Feral Imps
            public const int Spider = 98978921; // Link Spider
            public const int Lizardose = 9763474; // Haggard Lizardose
            public const int Unicorn = 38342335; // Knightmare Unicorn
            public const int Bao = 4731783; // A Bao A Qu, the Lightless Shadow
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int Echidna = 8602351; // Reptilianne Echidna
            public const int Knight = 29301450; // S:P Little Knight

            // Other card references
            public const int Token = 78789357; // Ogdoadic Token
            public const int PrimalToken = 27204312; // Primal Being Token
            public const int Raviel = 96345184; // Infinity of the Sacred Beasts - Raviel, Lord of Phantasms
            public const int Hamon = 50251045; // Calamity of the Sacred Beasts - Hamon, Lord of Striking Thunder
            public const int Crow = 24508238; // D.D. Crow
            public const int Released = 38776201; // Sacred Beasts Released
        }

        private int _offered;
        private CardLocation _offeredLocation;
        private bool _normalUsed, _habakiriUsed, _prayersTribute;
        private readonly Dictionary<int, CardLocation> _attempts = new Dictionary<int, CardLocation>();

        public OgdoadicExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnDisconnected;
            // Only the set trap negates. Give the direct responses to a
            // wipe their chain window before considering a grave revival.
            Offer(CardId.Purification, () => (Card.Location != CardLocation.Grave
                || KnightWipeAt(Duel.CurrentChainInfo.Count - 1) == null) && UsePurification());
            // A discard can let the wipe through. Reserve the certain
            // Murakumo negate when the opponent has no cards to discard.
            Offer(CardId.Knight, () => ActivateDescription == Util.GetStringId(Knight, 1)
                && Respond() && Enemy.Hand.Count > 0 && !CannotBanish()
                && KnightWipeAt(Duel.CurrentChainInfo.Count - 1) != null
                && Bot.GetFaceupMonsters().Count(CanReturnAtEnd) >= 2);
            Offer(CardId.Murakumo, UseMurakumo);
            Offer(CardId.Futsu, () => Card.Location == CardLocation.MonsterZone || CanSearch());
            Offer(CardId.Aron, () => Card.Location == CardLocation.MonsterZone &&
                (ActivateDescription != Util.GetStringId(CardId.Aron, 2) || CanSearch() || Bot.Graveyard.Count > 0));
            Offer(CardId.Knight, UseKnight);
            Offer(CardId.Purification, () => Card.Location == CardLocation.Grave
                && KnightWipeAt(Duel.CurrentChainInfo.Count - 1) != null && UsePurification());
            Offer(CardId.Masquerena, UseMasquerena);
            Offer(CardId.Unicorn, () => EnemyBoard() && Bot.Hand.Count > 0);
            Offer(CardId.Bao, UseBao);

            // Put recycling and the two independent tribute searches before Night Sword.
            Offer(CardId.Kusanagi, () => ActivateDescription == 96 || Bot.Graveyard.Count + Bot.Banished.Count > 0);
            Offer(CardId.Habakiri, () => Card.Location != CardLocation.Hand && CanSearch());
            Offer(CardId.Saji, () => ActivateDescription == 96 || CanSearch());
            Offer(CardId.Aramasa, () => ActivateDescription == 96 || CanSearch());
            Offer(CardId.Keurse, () => Card.Location == CardLocation.MonsterZone);
            Offer(CardId.Nauya, () => Card.Location == CardLocation.MonsterZone && CanSearch());
            Offer(CardId.NightSword, () => !LimitSummons());
            Offer(CardId.King, CanSearch);
            Offer(CardId.Echidna, () => ActivateDescription == Util.GetStringId(CardId.Echidna, 1)
                ? CanSearch() && Enemy.GetFaceupMonsters().Any(c => c.Attack == 0)
                : Enemy.GetFaceupMonsters().Any(c => c.Attack > 0) || CanSearch());
            Offer(CardId.Lizardose, () => !CannotBanish() && DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1
                && Bot.Graveyard.Any(c => c.IsCode(CardId.Nunu, CardId.Zohah, CardId.NightSword, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Keurse)));

            // Lead with Nunu. Even if the send is negated, Nunu itself is in the GY.
            Offer(CardId.Nunu, () => Card.Location == CardLocation.Hand && CanMill() && !LimitSummons()
                && Bot.HasInDeck(CardId.Zohah, CardId.Nauya, CardId.Aramasa));
            Offer(CardId.SnakeRain, () => CanMill() && !LimitSummons() && Bot.Hand.Any(c => c != Card)
                && (!Grave(CardId.Keurse) || !Grave(CardId.Nauya)) && !Field(CardId.Keurse) && !Field(CardId.Futsu));
            Offer(CardId.Nauya, MillLight);
            Offer(CardId.Zohah, UseZohah);
            Offer(CardId.Nunu, () => Card.Location == CardLocation.Grave && !LimitSummons() && !GraveLocked()
                && (LevelFours() == 1 || CanNormalFour() || Grave(CardId.Keurse) || Hand(CardId.Daybreak)));
            Summon(ExecutorType.SpSummon, CardId.King, () => CanSearch() && !LimitSummons()
                && Pair(4, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
            Offer(CardId.Keurse, ReviveKeurse);
            Offer(CardId.Daybreak, UseTokens);
            Summon(ExecutorType.SpSummon, CardId.Spider, () => !Field(CardId.Spider) && Tokens() >= 2 && !Field(CardId.Lizardose)
                && !Field(CardId.Unicorn) && Link(1, CardId.Spider, CardId.Token));
            Summon(ExecutorType.SpSummon, CardId.Lizardose, () => Link(2, CardId.Lizardose, CardId.Spider, CardId.Token));
            Summon(ExecutorType.SpSummon, CardId.Unicorn, () => Link(3, CardId.Unicorn, CardId.Lizardose, CardId.Token));
            Summon(ExecutorType.SpSummon, CardId.Bao, () => Link(4, CardId.Bao, CardId.Unicorn, CardId.Token)
                || Tokens() == 0 && Link(4, CardId.Bao, CardId.Unicorn, CardId.King));
            Offer(CardId.Daybreak, () => Card.Location == CardLocation.Grave && !CannotBanish() && !GraveLocked() && CanMill()
                && (NeedSerpent() || Field(CardId.Futsu) || Field(CardId.Murakumo)));
            Summon(ExecutorType.SpSummon, CardId.Echidna, MakeEchidna);

            // A lone Nauya gets Water Lily instead of spending its hand effect.
            Summon(ExecutorType.Summon, CardId.Nauya, () => !Used(CardId.Nauya, CardLocation.MonsterZone) || LevelFours() == 1);
            Summon(ExecutorType.Summon, CardId.Zohah, () => LevelFours() == 1 || Grave(CardId.Keurse) || Hand(CardId.Lily));
            Offer(CardId.Lily, () => CanMill() && !LimitSummons());
            // A drawn Saji cannot be summoned by Habakiri. Secure Prayers first.
            Summon(ExecutorType.Summon, CardId.Saji, () => Hand(CardId.Habakiri) && !Hand(CardId.Prayers)
                && !_habakiriUsed && !Bot.HasInDeck(CardId.Saji) && Searchable(CardId.Prayers));
            Offer(CardId.Habakiri, () => Card.Location == CardLocation.Hand && !_habakiriUsed
                && Bot.HasInDeck(CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
            Offer(CardId.Prayers, UsePrayers);
            // Leave room for both ritual monsters to return after Aron's tribute.
            Summon(ExecutorType.SpSummon, CardId.Masquerena, () => Field(CardId.Murakumo)
                && Bot.GetMonstersInMainZone().Count >= 4 && (Hand(CardId.Aron) || Grave(CardId.Aron)) && MakeMasquerena());
            Offer(CardId.Ritual, () => !LimitSummons() || !Field(CardId.Murakumo));
            Offer(CardId.Aron, ReviveAron);
            Summon(ExecutorType.Summon, CardId.Aramasa, () => CanSearch() || LevelFours() == 1);
            Summon(ExecutorType.Summon, CardId.Saji, () => CanSearch() || LevelFours() == 1);
            Summon(ExecutorType.Summon, CardId.Kusanagi, () => Grave(CardId.Ritual) || Grave(CardId.Prayers) || LevelFours() == 1 || Grave(CardId.Keurse));
            Summon(ExecutorType.Summon, CardId.NightSword, NormalExtender);
            Summon(ExecutorType.Summon, CardId.Nunu, NormalExtender);
            Summon(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            Summon(ExecutorType.SpSummon, CardId.Knight, BreakBoard);
            FinishRoutes();
        }

        private void Summon(ExecutorType kind, int id, Func<bool> tactical)
        {
            AddExecutor(kind, id, () => TryPlan(tactical));
        }

        // Capture only accepted actions, for costs that can arrive before MSG_CHAINING.
        private void Offer(int id, Func<bool> useful)
        {
            AddExecutor(ExecutorType.Activate, id, () =>
            {
                if (!Ready() || !TryPlan(useful)) return false;
                // The Mikoto destruction replacements don't start a chain.
                if (ActivateDescription == 96 && Card.IsCode(CardId.Saji, CardId.Kusanagi, CardId.Aramasa)) return true;
                _offered = id;
                _offeredDesc = ActivateDescription;
                _offeredLocation = Card.Location;
                return true;
            });
        }

        // Positions contain only independent copies of visible state. Arrays in a
        // body are immutable once installed. No client objects enter the search.
        [Flags]
        private enum Use
        {
            None = 0, Normal = 1, DarkMill = 2, LightMill = 4, Self = 8, Recover = 16, SendBoth = 32,
            KeurseRevive = 64, KeurseCall = 128, AronRevive = 256, GetSpell = 512, Night = 1024,
            Water = 2048, Dawn = 4096, Recycle = 8192, Reveal = 16384, Pray = 32768, Trap = 65536,
            FromDeck = 131072, FromHand = 262144, FindMonster = 524288, FindRitual = 1048576,
            Retrieve = 2097152, HabakiriReturn = 4194304, MurakumoReturn = 8388608, FutsuReturn = 16777216,
            Wipe = 33554432, Draw = 67108864, ShadowEffect = 134217728, ReptileExtra = 268435456,
            NoDirect = 536870912, Spin = 1073741824
        }

        private enum Effect
        {
            Card, Trigger
        }

        private struct Material
        {
            public int Id, Zone, Level;
            public CardLocation From;
        }

        private sealed class Step
        {
            public ExecutorType Kind;
            public int Source, Target, Pay, PayZone = -1, Zone = -1, Option, Life, Mill, Add, Tokens;
            public CardLocation From, PayFrom, TargetFrom;
            public Effect Mode;
            public Use Trigger;
            public int[] Materials, Batch;
            public Material[] Tributes;

            public Step(int source, CardLocation from, Effect mode = Effect.Card, ExecutorType kind = ExecutorType.Activate)
            {
                Source = source;
                From = from;
                Mode = mode;
                Kind = kind;
            }

            public bool Matches(Step other)
            {
                return other != null && Source == other.Source && From == other.From && Mode == other.Mode
                    && Kind == other.Kind && (Source != King || From != CardLocation.MonsterZone || Zone == other.Zone);
            }
        }

        private struct Body
        {
            public int Id, Code, Zone, Level, Power, Arrows;
            public bool FaceUp, Live, Reptile, Attacker, BanishOnLeave, Lock, Restricted, Exhausted, RitualSummoned, EffectMonster;
            public int[] Attached;
        }

        private static readonly int[] Remnants = { Nunu, Nauya, Zohah };
        private const int RoyalPrison = 26586849;
        private static readonly int[] Mikoto = { Saji, Aramasa, Kusanagi };
        private static readonly int[] Rituals = { Habakiri, Murakumo, Futsu };
        private static readonly int[] Mitsurugi = { Saji, Aramasa, Kusanagi, Habakiri, Murakumo, Futsu };
        private static readonly int[] Reptiles = { Nunu, Nauya, Zohah, Keurse, Aron, NightSword, Habakiri, Murakumo, Futsu, Saji, Aramasa, Kusanagi };
        private static readonly int[] Links = { Spider, Lizardose, Unicorn, Bao, Masquerena, Echidna, Knight };
        private static readonly Dictionary<int, int> MainCounts = new Dictionary<int, int>
        {
            { Nunu, 3 }, { Nauya, 3 }, { Zohah, 1 }, { Keurse, 1 }, { Aron, 1 }, { NightSword, 1 },
            { Habakiri, 3 }, { Murakumo, 1 }, { Futsu, 1 }, { Aramasa, 2 }, { Saji, 1 }, { Kusanagi, 1 },
            { AshBlossomJoyousSpring, 3 }, { MaxxC, 3 }, { SnakeRain, 3 }, { Lily, 2 }, { Daybreak, 2 },
            { Prayers, 3 }, { Ritual, 2 }, { CalledByTheGrave, 2 }, { Purification, 1 }
        };

        private sealed class Conditions
        {
            public bool Search, Draw, NoDeck, Banish, BanishSpell, Drain, NoSpecial, DarkOnly, LightOnly, NoGrave, Winda;
            public bool NoRemove, Maxx, Fuwalos, Purulia, Battle, MonsterNegate, SpellNegate, NeedsLink, OneAtOnce;
            public bool NoGraveSummon, EnemyCanDraw;
            public int WeakestVisibleAttack = int.MaxValue;
            public int Meowls, EnemyLife, EnemyPower, EnemyBackrow, EnemyArrows, FreeExtra, OpposingGY;
            public readonly HashSet<int> NonDark = new HashSet<int>();
            public readonly HashSet<int> NonLight = new HashSet<int>();
            public readonly HashSet<int> Negated = new HashSet<int>();
            public readonly HashSet<int> UnavailableNormals = new HashSet<int>();
            public readonly Dictionary<int, Body> Printed = new Dictionary<int, Body>();
            public readonly List<Step> Offers = new List<Step>();
        }

        private sealed class Position
        {
            public Conditions Rules;
            public List<int> Hand, Deck, Extra, Grave, Set, Banished, Proper;
            public List<Body> Field;
            public int Summons, Specials, Backrow, Life, Enemies, FaceUpEnemies, ZeroAttack, Draws, Pressure, Risk, EnemyRemoved;
            public bool TrapSet, PrayersSet, TemporaryBao, Root, StoppedKing;
            public Use Used, Events;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Root = false;
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Set = new List<int>(Set);
                copy.Field = new List<Body>(Field);
                copy.Banished = new List<int>(Banished);
                copy.Proper = new List<int>(Proper);
                return copy;
            }

            public bool Has(int id) { return Field.Any(c => c.FaceUp && c.Code == id); }
            public bool Active(int id) { return Field.Any(c => c.Live && c.Code == id); }
            public bool Spent(Use use) { return (Used & use) != 0; }
            public bool Available(int id) { return Hand.Contains(id) || Set.Contains(id); }
            public bool Room() { return Field.Count(c => c.Zone < 5) < 5; }
            public bool CanActivate(int id) { return Available(id) && (Set.Contains(id) || Backrow > 0); }
            public bool CanReturn(int id) { return !Rituals.Contains(id) || Proper.Contains(id); }
            public bool CanSpecial(int id, CardLocation from, bool freesMainZone = false)
            {
                if (Rules.NoSpecial || (Rules.Winda && Specials > 0) || (from == CardLocation.Deck && Rules.NoDeck)
                    || (from == CardLocation.Grave && (Rules.NoGrave || Rules.NoGraveSummon || !CanReturn(id)))
                    || (Rules.DarkOnly && Rules.NonDark.Contains(id)) || (Rules.LightOnly && Rules.NonLight.Contains(id)))
                    return false;
                if (!Rules.Printed[id].Reptile && ((from == CardLocation.Extra && Spent(Use.ReptileExtra))
                    || Field.Any(b => b.Lock && b.FaceUp)))
                    return false;
                return from == CardLocation.Extra || freesMainZone || Room();
            }

            public int EmptyMain(int allowed = 31)
            {
                foreach (Body b in Field)
                    allowed &= ~(1 << b.Zone);
                foreach (int i in new[] { 0, 4, 2, 1, 3 })
                    if ((allowed & (1 << i)) != 0)
                        return i;
                return -1;
            }

            public void Schedule(Use effect)
            {
                Events |= effect & ~Used;
            }
        }

        private sealed class Decision
        {
            public Step First;
            public Position Predicted;
            public int Score;
            public bool CostObserved;
        }

        private Use _used;
        private int _charged, _summons, _specials, _link, _offeredDesc, _beforeLife;
        private MainPhase _menu;
        private Decision _decision, _pending;
        private Position _expected;
        private bool _validated, _compatible, _disconnected;
        private readonly HashSet<int> _spentNegates = new HashSet<int>();
        private readonly HashSet<ClientCard> _cannotAttack = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _immobile = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _spentKings = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _stoppedKings = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _masquerenaLinks = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _spentHamon = new HashSet<ClientCard>();
        private ClientCard _firstWipeTarget;
        private ClientCard _purificationTribute;
        private int _ritualOption, _tokenCount;
        private readonly HashSet<ClientCard> _banishOnLeave = new HashSet<ClientCard>();
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly object _requestLock = new object();
        private CancellationTokenSource _request;

        private bool ValidateDeck()
        {
            if (!Bot.DeckTrackingActive)
                return false;
            if (_validated)
                return _compatible;
            _validated = true;
            _compatible = MainCounts.Keys.Concat(Links).Concat(new[] { King }).All(id => NamedCard.Get(id) != null)
                && Reptiles.All(id => NamedCard.Get(id).Race == (int)CardRace.Reptile)
                && Rituals.All(id => NamedCard.Get(id).HasType(CardType.Ritual) && NamedCard.Get(id).Level == 8)
                && Remnants.Concat(Mikoto).All(id => NamedCard.Get(id).Level == 4)
                && NamedCard.Get(King).HasType(CardType.Xyz) && NamedCard.Get(King).Level == 4
                && Links.All(id => NamedCard.Get(id).HasType(CardType.Link))
                && Links.Select(id => NamedCard.Get(id).Level).SequenceEqual(new[] { 1, 2, 3, 4, 2, 2, 2 });
            if (!_compatible)
                Logger.WriteErrorLine("[Ogdoadic] Card definitions differ from the expected list. Using reactive choices.");
            var visible = Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.GetSpells())
                .Concat(Bot.Graveyard).Concat(Bot.Banished).Where(c => c != null && c.Owner != 1).ToList();
            if (!MainCounts.All(k => Bot.GetCardCountInDeck(k.Key) + visible.Count(c => c.Id == k.Key) == k.Value)
                || !Links.Concat(new[] { King }).Select(id => Bot.ExtraDeck.Count(c => c.Id == id)).SequenceEqual(new[] { 2, 2, 2, 2, 1, 1, 2, 3 }))
                Logger.DebugWriteLine("[Ogdoadic] List differs from AI_Ogdoadic. Using tracked resources.");
            return _compatible;
        }

        private bool Description(int id, int desc, int offset)
        {
            return desc == -1 || desc == Util.GetStringId(id, offset) || (offset == 0 && desc == 0);
        }

        private Step Offer(ClientCard card, ExecutorType kind, int desc)
        {
            if (card == null || card.Controller != 0)
                return null;
            int id = card.Id;
            CardLocation from = card.Location;
            if (kind == ExecutorType.Summon)
                return from == CardLocation.Hand && Reptiles.Contains(id) && card.Level <= 4
                    ? new Step(id, from, Effect.Card, kind) : null;
            if (kind == ExecutorType.SpSummon)
                return from == CardLocation.Extra && (Links.Contains(id) || id == King)
                    ? new Step(id, from, Effect.Card, kind) : null;
            if (kind != ExecutorType.Activate || !OnPreActivate(card) || DefaultCheckWhetherCardIsNegated(card))
                return null;
            if (from == CardLocation.Hand && card.IsCode(Nunu, Nauya, Habakiri) && Description(id, desc, 0))
                return new Step(id, from);
            if (from == CardLocation.Grave && card.IsCode(Nunu, Zohah, Keurse, Aron, Daybreak, Purification)
                && Description(id, desc, card.IsCode(Keurse, Aron) ? 0 : 1))
                return new Step(id, from);
            if (from == CardLocation.MonsterZone && card.IsCode(King, Lizardose, Echidna, Bao)
                && Description(id, desc, id == Echidna ? 1 : 0))
                return new Step(id, from) { Zone = card.Sequence };
            if ((from == CardLocation.Hand || (from == CardLocation.SpellZone && card.IsFacedown()))
                && card.IsCode(SnakeRain, Lily, Daybreak, Prayers, Ritual) && Description(id, desc, 0)
                && !DefaultCheckWhetherSpellActivateWillBeNegated(card))
                return new Step(id, from);
            return null;
        }

        private Position Capture(MainPhase menu)
        {
            var enemy = Enemy.GetFaceupMonsters();
            var own = Bot.GetMonsters();
            var live = own.Concat(enemy).Where(c => c.IsFaceup() && !c.IsDisabled()).ToList();
            var rules = new Conditions
            {
                Search = CanSearch(), Draw = DefaultCheckWhetherBotCanDraw(),
                EnemyCanDraw = Enemy.Deck.Count > 0 && DefaultCheckWhetherEnemyCanDraw(),
                LightOnly = live.Any(c => c.IsCode((int)Floodgate.BarrierStatueoftheHeavens)),
                OneAtOnce = live.Any(c => c.IsCode(59822133)),
                NoDeck = Bot.HasInSpellZone(_CardId.DeckLockdown, true, true)
                    || Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                Banish = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                BanishSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                Drain = Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                Winda = live.Any(c => c.IsCode((int)Floodgate.ElShaddollWinda)),
                NoSpecial = live.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend,
                    (int)Floodgate.BarrierStatueoftheDrought,
                    (int)Floodgate.BarrierStatueoftheStormwinds, (int)Floodgate.BarrierStatueoftheTorrent, (int)Floodgate.BarrierStatueoftheInferno)
                    || (c.Controller == 1 && c.IsCode((int)Floodgate.VanitysRuler))),
                NoGrave = GraveLocked(),
                NoGraveSummon = Bot.HasInSpellZone(RoyalPrison, true, true)
                    || Enemy.HasInSpellZone(RoyalPrison, true, true),
                WeakestVisibleAttack = enemy.Where(c => c.IsAttack() && !c.IsMonsterDangerous())
                    .Select(c => Math.Max(0, c.Attack)).DefaultIfEmpty(int.MaxValue).Min(),
                DarkOnly = live.Any(c => c.IsCode((int)Floodgate.BarrierStatueoftheAbyss)),
                NoRemove = CannotBanish(),
                Meowls = enemyResolvedEffectIdList.Count(i => i == _CardId.MulcharmyNyalus),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                MonsterNegate = enemy.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id)
                    && c.IsCode((int)Floodgate.SwordsoulGrandmaster_Chixiao, (int)Floodgate.BaronnedeFleur)),
                SpellNegate = enemy.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id)
                    && c.IsCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.BaronnedeFleur)),
                EnemyPower = enemy.Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)),
                EnemyLife = Enemy.LifePoints, EnemyBackrow = Enemy.GetSpellCount(),
                OpposingGY = Enemy.GetMonstersInMainZone().Count == 5 ? 0 : Enemy.Graveyard.Count(c => c.IsMonster() && c.IsCanRevive()),
                Battle = menu != null && menu.CanBattlePhase && Duel.Phase == DuelPhase.Main1,
                NeedsLink = Duel.IsNewRule,
                FreeExtra = (Enemy.MonsterZone[6] == null ? 32 : 0) | (Enemy.MonsterZone[5] == null ? 64 : 0),
                EnemyArrows = enemy.Where(c => c.Sequence >= 5).Aggregate(0, (mask, c) => mask | (c.GetLinkedZones() >> 16))
            };
            var p = new Position
            {
                Root = true, Rules = rules, Used = _used, Pressure = _charged, Summons = _summons, Specials = _specials,
                FaceUpEnemies = enemy.Count, ZeroAttack = enemy.Count(c => c.Attack == 0),
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Banished = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Proper = Bot.Graveyard.Where(c => Rituals.Contains(c.Id) && c.IsCanRevive()).Select(c => c.Id).ToList(),
                Deck = new List<int>(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(), Set = new List<int>(),
                Life = Bot.LifePoints, Enemies = Enemy.GetMonsterCount(), Backrow = 5 - Bot.GetSpellCountWithoutField(),
                TrapSet = Bot.HasInSpellZone(Purification), PrayersSet = Bot.HasInSpellZone(Prayers),
                Field = own.Select(c => new Body
                {
                    // Token aliases share a name with other sources. Keep
                    // the physical token identity for the Spider ladder.
                    Id = c.Id, Code = c.HasType(CardType.Token) ? c.Id : c.CurrentCode, Zone = c.Sequence, Level = c.Level, Power = c.Attack,
                    Live = c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c), Reptile = c.HasRace(CardRace.Reptile),
                    FaceUp = c.IsFaceup(), EffectMonster = c.HasType(CardType.Effect), RitualSummoned = c.IsCanRevive(),
                    Attacker = c.IsAttack() && !c.Attacked, Arrows = c.IsFaceup() ? c.GetLinkedZones() & 31 : 0,
                    BanishOnLeave = _banishOnLeave.Contains(c), Restricted = _cannotAttack.Contains(c),
                    Lock = _immobile.Contains(c), Attached = c.Overlays.ToArray(), Exhausted = _spentKings.Contains(c)
                }).ToList()
            };
            rules.Printed[Token] = new Body { Id = Token, Code = Token, FaceUp = true, Reptile = true, Level = 2 };
            rules.NonLight.Add(Token);
            foreach (int id in MainCounts.Keys.Concat(Links).Concat(new[] { King }))
            {
                NamedCard c = NamedCard.Get(id);
                rules.Printed[id] = new Body
                {
                    Code = id, Id = id, Level = Links.Contains(id) || id == King ? 0 : c.Level,
                    Power = c.Attack, Reptile = c.Race == (int)CardRace.Reptile,
                    FaceUp = true, Attacker = true, EffectMonster = c.HasType(CardType.Effect)
                };
                if (c.Attribute != (int)CardAttribute.Light)
                    rules.NonLight.Add(id);
                if (c.Attribute != (int)CardAttribute.Dark)
                    rules.NonDark.Add(id);
                if (MainCounts.ContainsKey(id))
                    p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    rules.Negated.Add(id);
            }
            p.StoppedKing = own.Count == 1 && _stoppedKings.Contains(own[0]) && RecoverStoppedKing(p);
            if (menu == null)
                return p;
            for (int i = 0; i < menu.ActivableCards.Count && i < menu.ActivableDescs.Count; i++)
            {
                Step offer = Offer(menu.ActivableCards[i], ExecutorType.Activate, menu.ActivableDescs[i]);
                if (offer == null)
                    continue;
                rules.Offers.Add(offer);
                if (offer.From == CardLocation.SpellZone && offer.Mode == Effect.Card)
                    p.Set.Add(offer.Source);
            }
            foreach (var c in menu.SummonableCards)
                rules.Offers.Add(Offer(c, ExecutorType.Summon, -1));
            if (p.Room())
                foreach (var c in Bot.Hand.Where(c => c.IsMonster()))
                    if (!menu.SummonableCards.Any(o => o.Id == c.Id))
                        rules.UnavailableNormals.Add(c.Id);
            foreach (var c in menu.SpecialSummonableCards)
                rules.Offers.Add(Offer(c, ExecutorType.SpSummon, -1));
            return p;
        }

        private static int First(List<int> pool, params int[] order)
        {
            foreach (int id in order)
                if (id > 0 && pool.Contains(id))
                    return id;
            return 0;
        }

        private static Use TriggerOf(int id)
        {
            switch (id)
            {
                case Saji: return Use.FindRitual;
                case Aramasa: return Use.FindMonster;
                case Kusanagi: return Use.Retrieve;
                case Murakumo: return Use.MurakumoReturn;
                case Futsu: return Use.FutsuReturn;
                case Habakiri: return Use.HabakiriReturn;
                case Keurse: return Use.KeurseCall;
                case Nauya: return Use.GetSpell;
                case NightSword: return Use.Night;
                default: return Use.None;
            }
        }

        private static int SearchTarget(Position p, int source)
        {
            if (!p.Rules.Search && source != Kusanagi)
                return 0;
            switch (source)
            {
                case Nauya:
                    bool ladder = p.Has(Keurse) && !p.Available(Daybreak)
                        && (p.Spent(Use.Normal) || !p.Banished.Contains(Nunu) || !p.Deck.Contains(NightSword));
                    return First(p.Deck, ladder || p.Available(Lily) ? Daybreak : Lily, Lily, Daybreak);
                case Saji:
                    return First(p.Deck, !p.Available(Prayers) && !p.Spent(Use.Pray) ? Prayers : 0,
                        !p.Available(Ritual) ? Ritual : Purification, Purification, Prayers, Ritual);
                case Aramasa:
                    return First(p.Deck, !p.Spent(Use.Reveal) && !p.Hand.Contains(Habakiri) ? Habakiri : 0,
                        !p.Hand.Contains(Murakumo) && !p.Has(Murakumo) ? Murakumo : Futsu, Kusanagi, Saji, Habakiri);
                case Habakiri:
                    return First(p.Deck, !p.Available(Ritual) ? Ritual : 0,
                        !p.Hand.Contains(Murakumo) && !p.Has(Murakumo) ? Murakumo : Purification, Prayers, Ritual, Futsu);
                case Murakumo:
                case Futsu:
                    return First(p.Deck, !p.Available(Prayers) && !p.PrayersSet ? Prayers : Purification, Purification, Ritual, Prayers, Saji);
                case Kusanagi:
                    return First((p.Rules.NoGrave ? p.Banished : p.Grave.Concat(p.Banished).ToList()),
                        Ritual, Prayers, Purification, Murakumo, Futsu, Saji, Aramasa);
                default: return 0;
            }
        }

        private static Step FollowUp(Position p)
        {
            // Search and return are one resolving effect. Proper summoning is
            // tracked independently of the card reaching the graveyard.
            foreach (int id in new[] { Keurse, Nauya, Kusanagi, Habakiri, Saji, Aramasa, Murakumo, Futsu, NightSword })
            {
                Use trigger = TriggerOf(id);
                if ((p.Events & trigger) == 0)
                    continue;
                var m = new Step(id, CardLocation.Grave, Effect.Trigger) { Trigger = trigger };
                if (p.Rules.Negated.Contains(id))
                    return m;
                if (id == NightSword || id == Keurse)
                {
                    if (id == NightSword && !p.Rules.Maxx && p.Grave.Contains(id) && p.CanSpecial(id, CardLocation.Grave))
                        m.Target = id;
                    if (id == Keurse)
                        m.Target = new[] { Nauya, Zohah, Nunu }.FirstOrDefault(t => p.Grave.Contains(t)
                            && p.CanSpecial(t, CardLocation.Grave));
                    return m;
                }
                m.Add = SearchTarget(p, id);
                if (m.Add != 0 && Rituals.Contains(id) && p.Grave.Contains(id) && p.CanSpecial(id, CardLocation.Grave))
                    m.Target = id;
                return m;
            }
            return null;
        }

        private static int Keep(Position p, int id)
        {
            if (id == Keurse || id == Aron) return 0;
            if (p.Hand.Count(i => i == id) > 1) return 4;
            if (id == Purification || id == Zohah || id == NightSword) return 9;
            if (id == Habakiri && p.Spent(Use.Reveal) && !p.Available(Prayers)) return 12;
            if (id == AshBlossomJoyousSpring || id == MaxxC) return 16;
            if (id == CalledByTheGrave) return 21;
            if (id == Ritual || id == Prayers || id == Habakiri || id == Murakumo) return 32;
            return 24;
        }

        private static bool KeepNauyaForDaybreak(Position p)
        {
            return p.Spent(Use.Reveal) && p.Hand.Contains(Aramasa) && p.Grave.Contains(Aramasa)
                && !p.Spent(Use.Normal | Use.GetSpell | Use.Dawn) && p.Room() && p.Hand.Count(i => i == Nauya) == 1
                && !p.Rules.Drain && !p.Rules.Negated.Contains(Nauya) && !p.Available(Daybreak)
                && SearchTarget(p, Nauya) == Daybreak;
        }

        private static Step Spell(Position p, int id)
        {
            return new Step(id, p.Set.Contains(id) ? CardLocation.SpellZone : CardLocation.Hand);
        }

        private static IEnumerable<Step> Mills(Position p)
        {
            if (p.Rules.Banish)
                yield break;
            bool nunu = p.Hand.Contains(Nunu) && !p.Spent(Use.DarkMill) && !p.Rules.Negated.Contains(Nunu);
            bool nauya = p.Hand.Contains(Nauya) && !p.Spent(Use.LightMill) && !p.Rules.Negated.Contains(Nauya);
            if (nunu || nauya)
            {
                bool reserveNormal = IndependentMills(p);
                foreach (int source in new[] { Nunu, Nauya })
                {
                    if (source == Nunu ? !nunu : !nauya)
                        continue;
                    if (reserveNormal && source == Nauya && nunu && p.Deck.Contains(Zohah)
                        && (!p.Root || p.Rules.Offers.Any(o => o != null && o.Source == Nunu && o.Kind == ExecutorType.Activate)))
                        continue;
                    int[] order = source == Nunu ? new[] { Zohah, Nauya, Aramasa, Saji } : new[] { Keurse, Nunu, Aron };
                    if (reserveNormal && source == Nauya && p.Deck.Contains(Keurse)) order = new[] { Keurse };
                    // With a free partner for King, keep Nauya in the deck
                    // for its hand effect and send Zohah as recovery instead.
                    if (source == Nunu && p.Deck.Contains(Zohah) && (reserveNormal
                        || p.Field.Count == 0 && !p.Spent(Use.Self) && NormalSerpent(p)
                            && p.CanSpecial(Nunu, CardLocation.Grave) && BridgeUnused(p)))
                        order = new[] { Zohah };
                    foreach (int id in order.Where(i => p.Deck.Contains(i) && (source == Nunu
                        ? !p.Rules.NonDark.Contains(i) : !p.Rules.NonLight.Contains(i))).Take(2))
                        yield return new Step(source, CardLocation.Hand) { Mill = id, Pay = source, PayFrom = CardLocation.Hand };
                }
            }
            if ((!p.Rules.Maxx || p.Rules.Battle) && p.CanActivate(SnakeRain) && !p.Has(Keurse) && !p.Has(Futsu) && (!p.Grave.Contains(Keurse) || !p.Grave.Contains(Nauya)))
            {
                var cards = new List<int>(p.Hand);
                if (!p.Set.Contains(SnakeRain)) cards.Remove(SnakeRain);
                // Do not discard our only protection against a hand trap when
                // another copy of a once-per-turn response is expendable.
                bool duplicate = cards.Count(i => i == MaxxC) > 1 || cards.Count(i => i == AshBlossomJoyousSpring) > 1;
                foreach (int pay in cards.Distinct().Where(i => i != CalledByTheGrave || !duplicate || cards.Count(c => c == i) > 1)
                    .OrderBy(i => Keep(p, i)).Take(2))
                {
                    foreach (int extender in new[] { Zohah, NightSword })
                    {
                        var priority = new[] { Nunu, Nauya, Keurse, extender, NightSword, Zohah, Aron, Saji, Aramasa };
                        var group = priority.Distinct().Where(i => p.Deck.Contains(i) && i != pay && !p.Grave.Contains(i) && !p.Has(i))
                            .Concat(p.Deck.Where(i => Reptiles.Contains(i))).Distinct().Take(4).ToArray();
                        if (group.Length != 4)
                            continue;
                        Step m = Spell(p, SnakeRain);
                        m.Pay = pay;
                        m.PayFrom = CardLocation.Hand;
                        m.Batch = group;
                        yield return m;
                    }
                }
            }
            if (p.CanActivate(Lily) && !p.Spent(Use.Water))
            {
                int count = p.Grave.Where(i => Reptiles.Contains(i) || i == King || i == Lizardose || i == Echidna).Distinct().Count();
                foreach (int id in new[] { Nunu, NightSword, Keurse, Nauya, Aramasa, Saji, Aron, Zohah, Kusanagi })
                {
                    if (!p.Deck.Contains(id) || (p.Grave.Contains(id) && count < 5))
                        continue;
                    Step m = Spell(p, Lily);
                    m.Mill = id;
                    if (count + (p.Grave.Contains(id) ? 0 : 1) >= 5)
                    {
                        m.Target = new[] { Murakumo, Futsu, !p.Spent(Use.Reveal) ? Aramasa : Saji, Keurse, Nauya, Aron, Nunu, Zohah }
                            .FirstOrDefault(i => (p.Grave.Contains(i) || i == id) && p.CanSpecial(i, CardLocation.Grave));
                        m.TargetFrom = CardLocation.Grave;
                    }
                    yield return m;
                }
            }
            if (p.Grave.Contains(Daybreak) && !p.Rules.NoRemove && !p.Spent(Use.Recycle) && !p.Rules.NoGrave)
            {
                int back = First(p.Banished, NightSword, Kusanagi, Nunu, Zohah, Saji, Nauya, Keurse, Aron);
                if (back > 0)
                    foreach (int id in new[] { NightSword, Nunu, Aron, Keurse, Nauya }.Where(i => i == back || p.Deck.Contains(i)))
                        yield return new Step(Daybreak, CardLocation.Grave)
                        {
                            Pay = Daybreak, PayFrom = CardLocation.Grave, Target = back, TargetFrom = CardLocation.Removed, Mill = id
                        };
            }
        }

        private static Material Tribute(Body b)
        {
            return new Material { Id = b.Id, From = CardLocation.MonsterZone, Zone = b.Zone, Level = b.Level };
        }

        private static bool IndependentMills(Position p)
        {
            // When the hand can load both halves for free, keep the Normal
            // Summon for the rank-four search. Reopen costs if either send
            // failed, a remnant moved or the recovery path became unavailable.
            return p.Rules.Search && !p.Rules.Banish && !p.Rules.NoGrave && !p.Rules.NoSpecial && !p.Rules.Winda
                && !p.Rules.Maxx && !p.Rules.Drain && !p.Spent(Use.Normal) && p.Extra.Contains(King)
                && p.Deck.Contains(Saji) && p.Deck.Contains(Lily) && p.Deck.Contains(NightSword)
                && !p.Rules.Negated.Contains(Keurse) && !p.Rules.Negated.Contains(Nauya)
                && !p.Rules.Negated.Contains(Nunu) && !p.Rules.Negated.Contains(King)
                && (!p.Root || p.Rules.Offers.Any(o => o != null && o.Kind == ExecutorType.Activate && (o.Source == Nunu
                    || o.Source == Nauya || o.Source == Keurse || o.Source == Lily)))
                && (p.Grave.Contains(Nunu) && !p.Spent(Use.Self) || p.Has(Nunu) || p.Banished.Contains(Nunu)
                    || p.Hand.Contains(Nunu) && !p.Spent(Use.DarkMill))
                && (p.Hand.Contains(Nauya) && p.Deck.Contains(Keurse) && !p.Spent(Use.LightMill)
                    || p.Spent(Use.LightMill) && (p.Grave.Contains(Keurse) || p.Has(Keurse))
                        && (p.Grave.Contains(Nauya) || p.Has(Nauya)));
        }

        private static bool NormalSerpent(Position p)
        {
            return !p.Spent(Use.Normal) && p.Hand.Contains(NightSword) && !p.Rules.UnavailableNormals.Contains(NightSword)
                && !p.Hand.Contains(Keurse) && p.Rules.Search && p.Extra.Contains(King)
                && !p.Rules.Negated.Contains(King) && p.CanSpecial(King, CardLocation.Extra);
        }

        private static bool CanRaiseNunu(Position p)
        {
            return p.Grave.Contains(Nunu) && !p.Spent(Use.Self) && !p.Rules.Negated.Contains(Nunu)
                && !(p.Hand.Contains(Nauya) && !p.Spent(Use.LightMill) && IndependentMills(p))
                && p.CanSpecial(Nunu, CardLocation.Grave) && (p.Field.Count == 0
                    || p.Field.Any(b => b.FaceUp && (Remnants.Contains(b.Code) || b.Code == Keurse || b.Code == Aron || b.Code == Token)))
                && (!p.Root || p.Rules.Offers.Any(o => o != null && o.Source == Nunu && o.From == CardLocation.Grave));
        }

        private static bool CanLoadAron(Position p)
        {
            return p.Rules.Search && p.Deck.Contains(Aron) && !p.Spent(Use.AronRevive)
                && !p.Rules.Banish && !p.Rules.Maxx && !p.Rules.Winda && !p.Rules.Negated.Contains(Aron)
                && p.CanSpecial(Aron, CardLocation.Grave, true);
        }

        private static bool RecoverStoppedKing(Position p)
        {
            // Releasing King drops its remaining material before Keurse
            // chooses a target. Ash stops the search without disabling King.
            Body king = p.Field[0];
            return king.FaceUp && king.Code == King && king.Attached != null && king.Attached.Contains(Zohah)
                && p.Grave.Contains(Keurse) && !p.Grave.Contains(Nauya) && !p.Hand.Contains(Nauya)
                && !p.Spent(Use.KeurseRevive | Use.KeurseCall | Use.SendBoth)
                && !p.Rules.Drain && !p.Rules.Negated.Contains(Keurse) && !p.Rules.Negated.Contains(Zohah)
                && p.CanSpecial(Keurse, CardLocation.Grave, true) && p.CanSpecial(Zohah, CardLocation.Grave, true)
                && p.Rules.EnemyCanDraw && CanLoadAron(p);
        }

        private static IEnumerable<Step> Raise(Position p)
        {
            if (p.Rules.NoGrave)
                yield break;
            if (!p.Spent(Use.Recover | Use.Normal) && !p.Rules.Banish && p.Grave.Contains(Zohah) && !IndependentMills(p)
                && !RankSearch(p) && !p.Rules.Negated.Contains(Zohah) && (p.Grave.Contains(Nunu) || p.Grave.Contains(Keurse)
                    || p.Field.Any(b => b.FaceUp && b.Level == 4)))
                foreach (int pay in p.Hand.Distinct().OrderBy(i => Keep(p, i)).Take(2))
                    yield return new Step(Zohah, CardLocation.Grave) { PayFrom = CardLocation.Hand, Pay = pay };
            if (CanRaiseNunu(p))
                yield return new Step(Nunu, CardLocation.Grave);
            bool light = p.Grave.Contains(Keurse) && !p.Spent(Use.KeurseRevive)
                && !p.Rules.Negated.Contains(Keurse) && p.CanSpecial(Keurse, CardLocation.Grave, true);
            bool king = p.Grave.Contains(Aron) && !p.Spent(Use.AronRevive)
                && !p.Rules.Negated.Contains(Aron) && p.CanSpecial(Aron, CardLocation.Grave, true);
            if (light || king)
            {
                for (int i = 0; i < p.Field.Count; i++)
                {
                    Body a = p.Field[i];
                    if (a.Id == 0)
                        continue;
                    if (light && (p.Room() || a.Zone < 5) && (!p.Field.Any(b => b.Lock && b.FaceUp) || a.Lock || !p.Grave.Contains(Nauya)))
                        yield return new Step(Keurse, CardLocation.Grave)
                        {
                            Pay = a.Id, PayZone = a.Zone, PayFrom = CardLocation.MonsterZone, Tributes = new[] { Tribute(a) }
                        };
                    if (!king)
                        continue;
                    if (p.Field.Count(b => b.Code == King && b.FaceUp) >= 2 && p.Has(Futsu) && p.Has(Murakumo)
                        && p.Extra.Contains(Masquerena) && p.CanSpecial(Masquerena, CardLocation.Extra)
                        && p.Rules.FreeExtra != 0 && !p.Field.Any(b => b.Zone >= 5) && p.Extra.Contains(Knight)
                        && (!p.Root || p.Rules.Offers.Any(o => o != null && o.Source == Masquerena && o.From == CardLocation.Extra)))
                        continue;
                    for (int j = i + 1; j < p.Field.Count; j++)
                    {
                        Body b = p.Field[j];
                        if (b.Id == 0 || !p.Room() && a.Zone >= 5 && b.Zone >= 5)
                            continue;
                        yield return new Step(Aron, CardLocation.Grave)
                        {
                            Pay = a.Id, PayZone = a.Zone, PayFrom = CardLocation.MonsterZone,
                            Tributes = new[] { Tribute(a), Tribute(b) }
                        };
                    }
                }
            }
            if (!p.Rules.NoRemove && !p.Spent(Use.Trap) && p.Grave.Contains(Purification) && p.Room() && p.Field.Count > 0)
            {
                foreach (int id in new[] { Murakumo, Futsu, Aron, Keurse, Saji, Aramasa, Nauya })
                {
                    if (!p.Grave.Contains(id) || !p.CanSpecial(id, CardLocation.Grave))
                        continue;
                    foreach (Body b in p.Field.Where(b => b.Id > 0 && !Rituals.Contains(b.Code)).Take(2))
                        yield return new Step(Purification, CardLocation.Grave)
                        {
                            PayFrom = CardLocation.Grave, Pay = Purification, Target = id, TargetFrom = CardLocation.Grave,
                            Tributes = new[] { Tribute(b) }
                        };
                    break;
                }
            }
        }

        private static IEnumerable<Material[]> Exact(List<Material> pool, int start, int levels, int limit)
        {
            for (int i = start; i < pool.Count; i++)
            {
                Material part = pool[i];
                if (part.Level == levels)
                    yield return new[] { part };
                else if (limit > 1 && part.Level > 0 && part.Level < levels)
                    foreach (var rest in Exact(pool, i + 1, levels - part.Level, limit - 1))
                        yield return new[] { part }.Concat(rest).ToArray();
            }
        }

        private static IEnumerable<Step> Rites(Position p)
        {
            if (!p.CanActivate(Ritual))
                yield break;
            foreach (int mode in new[] { 2, 1 })
            {
                if (p.Spent(mode == 2 ? Use.FromHand : Use.FromDeck) || mode == 1 && RankSearch(p))
                    continue;
                CardLocation from = mode == 2 ? CardLocation.Hand : CardLocation.Deck;
                foreach (int target in new[] { Murakumo, Futsu, Habakiri })
                {
                    if (!(mode == 2 ? p.Hand : p.Deck).Contains(target) || !p.CanSpecial(target, from, true))
                        continue;
                    var pool = new List<Material>();
                    if (mode == 2)
                    {
                        foreach (int id in new[] { Kusanagi, !p.Spent(Use.FindRitual) ? Saji : NightSword, NightSword,
                            Aramasa, Aron, Keurse, Saji, Nunu, Nauya, Zohah, Habakiri, Futsu, Murakumo }.Distinct())
                            if (p.Deck.Contains(id))
                                pool.Add(new Material { Id = id, Level = p.Rules.Printed[id].Level, From = CardLocation.Deck, Zone = -1 });
                    }
                    var hand = new List<int>(p.Hand);
                    if (mode == 2)
                        hand.Remove(target);
                    foreach (int id in hand.Where(i => Reptiles.Contains(i)).OrderBy(i => i == Aron ? 0 : i == Keurse ? 1 : 2))
                        pool.Add(new Material { Id = id, Level = p.Rules.Printed[id].Level, From = CardLocation.Hand, Zone = -1 });
                    pool.AddRange(p.Field.Where(b => b.Reptile && b.Level > 0 && b.Id != 0).Select(Tribute));
                    foreach (Material[] group in Exact(pool, 0, p.Rules.Printed[target].Level, mode == 2 ? 2 : 5)
                        .Where(g => p.Room() || g.Any(i => i.From == CardLocation.MonsterZone && i.Zone < 5)).Take(6))
                    {
                        Step m = Spell(p, Ritual);
                        m.Option = mode;
                        m.Target = target;
                        m.TargetFrom = from;
                        m.Tributes = group;
                        yield return m;
                    }
                }
            }
        }

        private static bool KeepSajiAfterEchidna(Position p)
        {
            // Echidna's resolved search locks the Extra Deck to Reptiles.
            // Keep Saji for King if Prayers can recruit the other Level 4.
            return p.Spent(Use.ReptileExtra) && p.Has(Echidna) && p.Life > 800
                && !p.Spent(Use.Pray | Use.FindRitual | Use.FindMonster)
                && p.Rules.Search && !p.Rules.Maxx && !p.Rules.Drain && !p.Rules.Winda
                && !p.Rules.Negated.Contains(Saji) && !p.Rules.Negated.Contains(Aramasa)
                && !p.Rules.Negated.Contains(King) && !p.Rules.Negated.Contains(Prayers)
                && (p.CanActivate(Prayers) || p.Deck.Contains(Prayers) && p.Backrow > 0)
                && p.Deck.Contains(Aramasa) && p.Extra.Contains(King) && p.CanSpecial(King, CardLocation.Extra)
                && p.Field.Count(b => b.Zone < 5 && b.Code != Saji && b.Code != Echidna) <= 3;
        }

        private static IEnumerable<Step> MitsurugiPlays(Position p)
        {
            if (!p.Spent(Use.Reveal) && p.Hand.Contains(Habakiri) && !p.Rules.Negated.Contains(Habakiri))
            {
                foreach (int id in Mikoto)
                {
                    if (!p.Deck.Contains(id) || !p.CanSpecial(id, CardLocation.Deck))
                        continue;
                    bool keepSaji = id == Saji && KeepSajiAfterEchidna(p);
                    if (!keepSaji)
                        yield return new Step(Habakiri, CardLocation.Hand)
                        {
                            Target = id, TargetFrom = CardLocation.Deck,
                            Tributes = new[] { new Material { From = CardLocation.MonsterZone, Id = id, Zone = p.EmptyMain() } }
                        };
                    foreach (Body b in p.Field.Where(b => b.Code == Token || b.Code == King && b.Exhausted
                        && !p.Extra.Contains(Masquerena) || b.Code == Saji && p.Spent(Use.FindRitual)
                        || keepSaji && b.FaceUp && b.Code == Echidna))
                        yield return new Step(Habakiri, CardLocation.Hand)
                        {
                            Target = id, TargetFrom = CardLocation.Deck, Tributes = new[] { Tribute(b) }
                        };
                }
            }
            if (!p.CanActivate(Prayers) || p.Spent(Use.Pray))
                yield break;
            if (p.Rules.Search)
            {
                foreach (int target in new[] { Habakiri, Aramasa, Murakumo, Saji, Futsu, Kusanagi })
                {
                    if (!p.Deck.Contains(target) || (p.Hand.Contains(target) && target != Aramasa))
                        continue;
                    Step find = Spell(p, Prayers);
                    find.Add = target;
                    yield return find;
                }
            }
            if (p.Life <= 800)
                yield break;
            foreach (int id in new[] { Murakumo, Futsu, Saji, Aramasa, Kusanagi, Habakiri })
            {
                CardLocation from = p.Grave.Contains(id) ? CardLocation.Grave : CardLocation.Hand;
                if ((from == CardLocation.Hand && (!p.Hand.Contains(id) || Rituals.Contains(id)))
                    || !p.CanSpecial(id, from))
                    continue;
                Step m = Spell(p, Prayers);
                m.Life = 800;
                m.Target = id;
                m.TargetFrom = from;
                yield return m;
            }
            if (!p.Rules.Search)
                yield break;
            if (p.Hand.Contains(Habakiri) && p.Spent(Use.Reveal) && !p.Spent(Use.HabakiriReturn)
                && p.Deck.Contains(Murakumo) && !p.Hand.Contains(Murakumo))
            {
                Step bridge = Spell(p, Prayers);
                bridge.Add = Murakumo;
                bridge.Pay = Habakiri;
                bridge.PayFrom = CardLocation.Hand;
                bridge.Tributes = new[] { new Material { From = CardLocation.Hand, Id = Habakiri, Zone = -1 } };
                yield return bridge;
            }
            var costs = p.Hand.Where(i => Reptiles.Contains(i)).Distinct()
                .Select(i => new Material { Id = i, From = CardLocation.Hand, Zone = -1 })
                .Concat(p.Field.Where(b => b.Reptile && b.Id != 0).Select(Tribute))
                .OrderBy(t => t.Id == Habakiri && p.Spent(Use.Reveal) ? -1 : Keep(p, t.Id)).Take(3);
            foreach (Material pay in costs)
            {
                // Keep a live Normal Summon if the tribute can instead prepare
                // Keurse for recovery, including after a stopped search.
                if (pay.From == CardLocation.Hand && pay.Id == Nauya && p.Hand.Contains(Keurse)
                    && !p.Spent(Use.Normal | Use.GetSpell) && !p.Rules.Banish && !p.Rules.NoGrave)
                    continue;
                foreach (int id in new[] { Aramasa, Saji, Kusanagi })
                {
                    if (!p.Deck.Contains(id) || p.Spent(TriggerOf(id)) ||
                        !p.CanSpecial(id, CardLocation.Hand, pay.From == CardLocation.MonsterZone && pay.Zone < 5))
                        continue;
                    Step both = Spell(p, Prayers);
                    both.Add = both.Target = id;
                    both.TargetFrom = CardLocation.Hand;
                    both.Life = 800;
                    both.Pay = pay.Id;
                    both.PayFrom = pay.From;
                    both.PayZone = pay.Zone;
                    both.Tributes = new[] { pay };
                    yield return both;
                }
            }
        }

        private static bool RankSearch(Position p)
        {
            // Overlay the revived bodies while they can still be detached
            // instead of banished. A spent King can still make I:P later.
            return p.Rules.Search && !p.Rules.Maxx && !p.Rules.Fuwalos && !p.Rules.Drain
                && !p.Rules.Negated.Contains(King) && p.Enemies == 0 && p.Extra.Contains(King)
                && p.CanSpecial(King, CardLocation.Extra)
                && p.Field.Count(b => b.FaceUp && b.Level == 4 && b.Code != Token && b.Code != PrimalToken) >= 2
                && (!p.Root || p.Rules.Offers.Any(o => o != null && o.Source == King && o.From == CardLocation.Extra))
                && (p.Has(Keurse) && !p.Spent(Use.Normal) && p.Deck.Contains(Saji)
                    || p.Has(Murakumo) && !p.Spent(Use.FromDeck) && p.Available(Ritual) && p.Deck.Contains(Aron)
                    || p.Has(Nauya) && !p.Spent(Use.Reveal) && p.Deck.Contains(Habakiri));
        }

        private static bool CanClimb(Position p)
        {
            if (p.Rules.Maxx || p.Rules.Fuwalos || p.Spent(Use.ReptileExtra) || !p.Extra.Contains(Bao)
                || !p.CanSpecial(Bao, CardLocation.Extra) || !p.Rules.NeedsLink && p.Field.Count >= 5
                || p.Rules.NeedsLink && p.Rules.FreeExtra == 0)
                return false;
            int tokens = p.Field.Count(b => b.Code == Token);
            if (p.Has(Unicorn)) return tokens > 0;
            if (!p.Extra.Contains(Unicorn)) return false;
            if (p.Has(Lizardose)) return tokens >= 2;
            if (!p.Extra.Contains(Lizardose)) return false;
            if (p.Has(Spider)) return tokens >= 3;
            return tokens >= 4 && p.Extra.Contains(Spider);
        }

        private static bool SpendKeurseForBao(Position p)
        {
            // After Keurse revives Nauya and pays for Daybreak, Zohah
            // may be Bao's only Level 4 partner for the next King.
            return p.Spent(Use.KeurseRevive) && !p.Spent(Use.ShadowEffect) && p.Has(Nauya)
                && p.Grave.Contains(Daybreak) && p.Grave.Contains(Keurse) && p.Grave.Contains(Zohah)
                && !p.Grave.Any(i => i == Nunu || i == Nauya || i == NightSword || Mikoto.Contains(i))
                && p.Hand.Count > 0 && p.Extra.Contains(King) && p.CanSpecial(Zohah, CardLocation.Grave, true)
                && CanClimb(p) && p.Field.Any(b => b.FaceUp && b.Power != p.Rules.Printed[Keurse].Power);
        }

        private static bool BridgeUnused(Position p)
        {
            return !p.Spent(Use.LightMill | Use.GetSpell | Use.KeurseRevive | Use.Dawn | Use.ReptileExtra)
                && !p.Rules.Banish && !p.Rules.NoGrave && !p.Rules.Maxx && !p.Rules.Fuwalos && p.Rules.Meowls == 0
                && !p.Rules.Drain && !p.Rules.Negated.Contains(Nauya) && !p.Rules.Negated.Contains(Keurse)
                && !p.Grave.Contains(Nauya) && !p.Grave.Contains(Keurse) && !p.Hand.Contains(Nauya)
                && p.Deck.Contains(Nauya) && p.Deck.Contains(Keurse) && p.Deck.Contains(Daybreak)
                && p.CanSpecial(Keurse, CardLocation.Grave, true) && p.CanSpecial(Nauya, CardLocation.Grave, true)
                && p.Extra.Contains(Bao) && p.Extra.Contains(Spider) && p.Extra.Contains(Lizardose) && p.Extra.Contains(Unicorn);
        }

        private static IEnumerable<Step> Engines(Position p)
        {
            if (p.CanActivate(Daybreak) && !p.Spent(Use.Dawn) && p.CanSpecial(Token, CardLocation.Hand, true))
            {
                foreach (Body b in p.Field.Where(b => b.FaceUp && b.Reptile && b.Level >= 2 && b.Id != 0))
                {
                    int free = 5 - p.Field.Count(c => c.Zone < 5) + (b.Zone < 5 ? 1 : 0);
                    if (free <= 0)
                        continue;
                    Step tokens = Spell(p, Daybreak);
                    tokens.Pay = b.Id;
                    tokens.PayFrom = CardLocation.MonsterZone;
                    tokens.PayZone = b.Zone;
                    tokens.Tributes = new[] { Tribute(b) };
                    tokens.Tokens = Math.Min(p.Rules.OneAtOnce ? 1 : b.Level / 2, free);
                    yield return tokens;
                }
            }
            if (p.Active(King) && p.Rules.Search)
            {
                foreach (Body king in p.Field.Where(b => b.Code == King && b.Live && !b.Exhausted && b.Attached != null && b.Attached.Length > 0))
                {
                    int pay = First(king.Attached.ToList(), Nunu, Nauya, NightSword, Zohah, Saji, Aramasa, Kusanagi);
                    bool bridge = BridgeUnused(p) && p.Enemies == 0 && !p.Rules.OneAtOnce && !p.Rules.Winda;
                    bool rankStarter = p.Has(Keurse) && !p.Spent(Use.Normal | Use.FindRitual) && p.Deck.Contains(Saji)
                        && !p.Rules.Drain && !p.Rules.Negated.Contains(Saji) && !p.Hand.Contains(Saji) && p.Room();
                    bool aron = p.Has(Murakumo) && p.Available(Ritual) && !p.Spent(Use.FromDeck)
                        && p.Deck.Contains(Aron) && p.Deck.Contains(Futsu) && !p.Rules.NoGrave;
                    foreach (int id in new[] { Nauya, Habakiri, Aron, Saji, Kusanagi, Aramasa, Murakumo, Nunu })
                    {
                        if (!p.Deck.Contains(id) || p.Hand.Contains(id) || id == Habakiri && p.Spent(Use.Reveal))
                            continue;
                        if (rankStarter && id != Saji || !rankStarter && bridge && id != Nauya
                            || !rankStarter && !bridge && aron && id != Aron)
                            continue;
                        yield return new Step(King, CardLocation.MonsterZone)
                        {
                            Zone = king.Zone, Add = id, PayFrom = CardLocation.Overlay, Pay = pay != 0 ? pay : king.Attached[0]
                        };
                    }
                }
            }
            if (p.Active(Echidna) && p.Rules.Search && p.ZeroAttack > 0 && !p.Spent(Use.ReptileExtra))
            {
                int[] targets = new[] { Habakiri, Aron, Murakumo, Nauya, Aramasa, Saji }.Where(i =>
                    p.Deck.Contains(i) && (i != Habakiri || !p.Spent(Use.Reveal))).Take(p.ZeroAttack).ToArray();
                if (targets.Length > 0)
                    yield return new Step(Echidna, CardLocation.MonsterZone) { Batch = targets, Add = targets[0] };
            }
            if (p.Active(Lizardose) && p.Rules.Draw && !p.Rules.NoGrave && !p.Rules.NoRemove && !p.Spent(Use.Draw) && p.Deck.Count > 1)
            {
                // A drawn Night Sword can return through Daybreak even
                // after the normal summon. Keep a LIGHT/DARK target for Bao.
                int preferred = 0;
                if (!p.Spent(Use.Recycle | Use.Night) && !p.Rules.Banish && p.Grave.Contains(Daybreak)
                    && p.Grave.Contains(NightSword) && p.Field.Any(b => b.FaceUp && b.Power != p.Rules.Printed[NightSword].Power))
                    preferred = NightSword;
                else if (p.Spent(Use.Self) && p.Grave.Contains(Nunu) && p.Has(Nauya)
                    && p.Field.Any(b => b.FaceUp && b.Power != 0))
                    preferred = Nunu;
                else if (SpendKeurseForBao(p))
                    preferred = Keurse;
                foreach (int id in new[] { Nunu, Zohah, NightSword, Saji, Aramasa, Kusanagi, Nauya, Keurse })
                {
                    if (preferred != 0 && id != preferred || !p.Grave.Contains(id))
                        continue;
                    int power = p.Rules.Printed[id].Power;
                    Body target = p.Field.Where(b => b.FaceUp && b.Power != power).OrderBy(b => b.Power).FirstOrDefault();
                    if (target.Id == 0 && p.FaceUpEnemies == 0)
                        continue;
                    yield return new Step(Lizardose, CardLocation.MonsterZone)
                    {
                        Pay = id, PayFrom = CardLocation.Grave, Target = target.Id, Zone = target.Zone
                    };
                }
            }
            if (p.Active(Bao) && !p.Spent(Use.ShadowEffect) && p.Hand.Count > 0)
            {
                // Bao shuffles the hand in Standby. Break equal costs before
                // limiting the search so an extra Aramasa stays in contention.
                var payments = p.Hand.Distinct().OrderBy(i => Keep(p, i));
                if (KeepNauyaForDaybreak(p))
                    payments = payments.ThenByDescending(i => i == Aramasa);
                foreach (int pay in payments.Take(2))
                {
                    if (p.Enemies + p.Rules.EnemyBackrow > p.EnemyRemoved)
                        yield return new Step(Bao, CardLocation.MonsterZone)
                        {
                            Pay = pay, PayFrom = CardLocation.Hand, Option = 2
                        };
                    if (p.Rules.NoRemove)
                        continue;
                    foreach (int id in new[] { Nunu, Zohah, Nauya, Aramasa, Saji, Kusanagi, Murakumo, Futsu, Aron, Keurse })
                    {
                        if ((!p.Grave.Contains(id) && (id != pay || p.Rules.Banish))
                            || (p.Rules.NonLight.Contains(id) && p.Rules.NonDark.Contains(id))
                            || !p.CanSpecial(id, CardLocation.Grave, p.Field.Any(b => b.Id == Bao && b.Zone < 5)))
                            continue;
                        yield return new Step(Bao, CardLocation.MonsterZone)
                        {
                            Pay = pay, PayFrom = CardLocation.Hand, Option = 3, Target = id, TargetFrom = CardLocation.Grave
                        };
                    }
                }
            }
        }

        private static Step ExtraStep(Position p, int id, params Body[] materials)
        {
            int[] slots = materials.Select(m => m.Zone).ToArray();
            int extra = p.Rules.NeedsLink ? p.Rules.FreeExtra : 0;
            int arrows = p.Rules.NeedsLink ? p.Rules.EnemyArrows : 31;
            int occupied = 0;
            foreach (Body b in p.Field)
            {
                if (slots.Contains(b.Zone))
                    continue;
                if (b.Zone >= 5)
                    extra = 0;
                occupied |= 1 << b.Zone;
                arrows |= b.Arrows;
            }
            int available = (id == King ? 31 : arrows) & ~occupied;
            int zone = -1;
            if (Links.Contains(id))
                zone = (extra & 32) != 0 ? 5 : (extra & 64) != 0 ? 6 : -1;
            if (zone < 0)
                for (int i = 0; i < 5; i++)
                    if ((available & (1 << i)) != 0)
                    {
                        zone = i;
                        break;
                    }
            return zone < 0 ? null : new Step(id, CardLocation.Extra, Effect.Card, ExecutorType.SpSummon)
                { Zone = zone, Materials = slots };
        }

        private static bool EchidnaAfterKeurse(Position p)
        {
            // The opponent can decline Keurse's revival. Only count an
            // actual face-up zero-ATK monster for Echidna's search.
            return p.ZeroAttack > 0 && p.Field.Count == 2 && p.Spent(Use.KeurseCall) && p.Has(Keurse)
                && p.Field.Any(b => b.Code == Zohah && b.FaceUp && b.BanishOnLeave)
                && !p.Spent(Use.ReptileExtra | Use.Reveal) && p.Deck.Contains(Habakiri) && !p.Hand.Contains(Habakiri)
                && p.Rules.Search && !p.Rules.Maxx && !p.Rules.Drain && !p.Rules.Negated.Contains(Echidna)
                && p.CanSpecial(Echidna, CardLocation.Extra);
        }

        private static IEnumerable<Step> ExtraChoices(Position p)
        {
            var bodies = p.Field.Where(b => b.FaceUp && b.Id > 0).ToArray();
            if (p.Extra.Contains(Spider) && !p.Has(Spider) && p.CanSpecial(Spider, CardLocation.Extra)
                && !p.Has(Lizardose) && !p.Has(Unicorn) && bodies.Count(b => b.Code == Token) >= 2)
            {
                Step spider = ExtraStep(p, Spider, bodies.First(b => b.Code == Token));
                if (spider != null)
                    yield return spider;
            }
            foreach (int id in new[] { King, Lizardose, Unicorn, Bao, Echidna, Masquerena, Knight })
            {
                if (!p.Extra.Contains(id) || !p.CanSpecial(id, CardLocation.Extra) || id != King && p.Has(id))
                    continue;
                for (int i = 0; i < bodies.Length; i++)
                {
                    for (int j = i + 1; j < bodies.Length; j++)
                    {
                        Body a = bodies[i], b = bodies[j];
                        bool pair = a.Code == Token || b.Code == Token;
                        bool valid;
                        switch (id)
                        {
                            case King:
                                valid = !pair && a.Level == 4 && b.Level == 4 && a.Code != PrimalToken && b.Code != PrimalToken;
                                break;
                            case Lizardose:
                                valid = pair && (a.Code == Spider || b.Code == Spider);
                                break;
                            case Unicorn:
                                valid = pair && (a.Code == Lizardose || b.Code == Lizardose);
                                break;
                            case Bao:
                                valid = (a.Code == Unicorn || b.Code == Unicorn)
                                    && (pair || (!p.Has(Token) && (a.Code == King || b.Code == King)));
                                break;
                            case Echidna:
                                valid = p.FaceUpEnemies > 0 && !p.Has(Token) && (a.Reptile || b.Reptile)
                                    && !p.Spent(Use.ReptileExtra) && !Rituals.Contains(a.Code) && !Rituals.Contains(b.Code)
                                    && (a.Code == PrimalToken || b.Code == PrimalToken || a.Code == King || b.Code == King
                                        || EchidnaAfterKeurse(p));
                                break;
                            case Knight:
                                valid = !p.Rules.NoRemove && a.EffectMonster && b.EffectMonster && (p.Enemies > 0 || !p.Rules.Battle && p.Rules.EnemyBackrow > 0)
                                    && (a.Code == King || b.Code == King || Links.Contains(a.Code) || Links.Contains(b.Code))
                                    && !Rituals.Contains(a.Code) && !Rituals.Contains(b.Code);
                                break;
                            default:
                                valid = !RankSearch(p) && !Links.Contains(a.Code) && !Links.Contains(b.Code)
                                    && !Rituals.Contains(a.Code) && !Rituals.Contains(b.Code) && p.Extra.Contains(Knight)
                                    && bodies.Any(c => c.Zone != a.Zone && c.Zone != b.Zone && c.EffectMonster);
                                break;
                        }
                        if (!valid)
                            continue;
                        Step m = ExtraStep(p, id, a, b);
                        if (m != null)
                            yield return m;
                    }
                }
            }
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            if (p.Events != Use.None)
            {
                Step next = FollowUp(p);
                if (next != null)
                    yield return next;
                yield break;
            }
            if (p.Active(Lizardose) && !p.Spent(Use.Draw) && p.Rules.Draw && p.Deck.Count > 4
                && p.Enemies == 0 && p.Has(Token) && p.Grave.Contains(Daybreak) && !p.Rules.NoRemove)
            {
                bool offeredDraw = false;
                foreach (Step m in Engines(p).Where(s => s.Source == Lizardose))
                {
                    if (p.Root && !p.Rules.Offers.Any(o => m.Matches(o))) continue;
                    offeredDraw = true;
                    yield return m;
                }
                if (offeredDraw) yield break;
            }
            // The token bridge is fragile. Once a full conversion is available
            // finish it without using the graveyard recovery or the once-duel
            // recruit. The conversion competes with stopping and using Lizardose.
            if (p.Enemies == 0 && CanClimb(p))
            {
                bool offered = false;
                foreach (Step m in ExtraChoices(p).Where(s => s.Source == Spider || s.Source == Lizardose
                    || s.Source == Unicorn || s.Source == Bao))
                {
                    if (p.Root && !p.Rules.Offers.Any(o => m.Matches(o))) continue;
                    offered = true;
                    yield return m;
                }
                foreach (Step m in Engines(p).Where(s => s.Source == Lizardose))
                    yield return m;
                if (offered)
                    yield break;
            }
            // A live Rain supplies Nunu without a Normal Summon. Keep
            // Night Sword for the discard and Daybreak's later recycle.
            bool rainDiscard = p.Root && p.Field.Count == 0 && p.Enemies == 0 && p.Hand.Contains(NightSword)
                && !p.Hand.Contains(Nunu) && !p.Grave.Contains(Nunu) && p.Deck.Contains(Nunu) && p.Deck.Contains(Zohah)
                && !p.Spent(Use.Self | Use.Recycle | Use.Night | Use.Draw) && !p.Rules.NoRemove && !p.Rules.SpellNegate
                && p.CanActivate(SnakeRain) && p.Rules.Offers.Any(o => o != null && o.Source == SnakeRain)
                && p.CanSpecial(Nunu, CardLocation.Grave) && BridgeUnused(p);
            foreach (Step m in Mills(p))
            {
                if (rainDiscard && m.Source == SnakeRain && (m.Pay == AshBlossomJoyousSpring || m.Pay == MaxxC
                    || m.Pay == CalledByTheGrave) && p.Hand.Count(i => i == m.Pay) == 1)
                    continue;
                yield return m;
            }
            foreach (Step m in Raise(p)) yield return m;
            if (!p.Spent(Use.Normal) && p.Room())
                foreach (int id in new[] { Nauya, Saji, Aramasa, Zohah, Kusanagi, NightSword, Nunu })
                    if (!(rainDiscard && id == NightSword) && p.Hand.Contains(id) && !p.Rules.UnavailableNormals.Contains(id)
                        && (!(id == Nunu || id == Nauya) || !IndependentMills(p)))
                        yield return new Step(id, CardLocation.Hand, Effect.Card, ExecutorType.Summon);
            foreach (Step m in Engines(p)) yield return m;
            foreach (Step m in ExtraChoices(p)) yield return m;
            foreach (Step m in MitsurugiPlays(p)) yield return m;
            foreach (Step m in Rites(p)) yield return m;
        }

        private static void Send(Position p, int id, bool byEffect, bool tribute, bool redirect = false, bool proper = false)
        {
            if (id == Token || id == PrimalToken)
                return;
            if (!p.Rules.NoRemove && (redirect || p.Rules.Banish))
                p.Banished.Add(id);
            else
            {
                p.Grave.Add(id);
                if (id == NightSword && byEffect)
                    p.Schedule(Use.Night);
                if (proper && Rituals.Contains(id))
                    p.Proper.Add(id);
            }
            if (tribute && Mitsurugi.Contains(id))
                p.Schedule(TriggerOf(id));
        }

        private static Body Leave(Position p, int zone, bool tribute, bool effect, bool overlay = false)
        {
            Body b = p.Field.First(c => c.Zone == zone);
            p.Field.Remove(b);
            if (!overlay)
                Send(p, b.Id, effect, tribute, b.BanishOnLeave, b.RitualSummoned);
            if (b.Attached != null)
                foreach (int id in b.Attached)
                    Send(p, id, false, false);
            return b;
        }

        private static void Release(Position p, Step m)
        {
            bool effect = m.Source == Ritual || m.Source == Habakiri || m.Source == Purification;
            foreach (Material t in m.Tributes)
            {
                if (t.From == CardLocation.MonsterZone)
                    Leave(p, t.Zone, true, effect);
                else
                {
                    (t.From == CardLocation.Deck ? p.Deck : p.Hand).Remove(t.Id);
                    Send(p, t.Id, effect, true);
                }
            }
        }

        private static void Deploy(Position p, int id, CardLocation from, int source, bool normal = false,
            int zone = -1, int[] attached = null)
        {
            if (from == CardLocation.Deck) p.Deck.Remove(id);
            if (from == CardLocation.Grave) p.Grave.Remove(id);
            if (from == CardLocation.Extra) p.Extra.Remove(id);
            if (from == CardLocation.Hand && id != Token) p.Hand.Remove(id);
            bool proper = Rituals.Contains(id) && (source == Ritual || from == CardLocation.Grave && p.Proper.Remove(id));
            Body b = p.Rules.Printed[id];
            b.Zone = zone < 0 ? p.EmptyMain() : zone;
            b.Live = !p.Rules.Drain && !p.Rules.Negated.Contains(id);
            b.Attached = attached;
            b.Restricted = source == Prayers;
            b.RitualSummoned = proper;
            b.Lock = source == Nunu && id == Nunu && from == CardLocation.Grave;
            b.BanishOnLeave = b.Lock || source == Keurse && id != Keurse || source == NightSword && from == CardLocation.Grave;
            if (b.Zone >= 5)
            {
                if (id == Spider || id == Unicorn || id == Lizardose) b.Arrows = 1 << (b.Zone == 5 ? 1 : 3);
                if (id == Masquerena || id == Bao) b.Arrows = b.Zone == 5 ? 5 : 20;
                if (id == Echidna) b.Arrows = b.Zone == 5 ? 4 : 16;
            }
            p.Field.Add(b);
            p.Summons++;
            if (!normal)
            {
                p.Specials++;
                if (from == CardLocation.Grave || from == CardLocation.Removed)
                    p.Pressure += p.Rules.Meowls;
                if (p.Rules.Maxx || p.Rules.Fuwalos && (from == CardLocation.Extra || from == CardLocation.Deck)
                    || p.Rules.Purulia && from == CardLocation.Hand && id != Token)
                    p.Pressure++;
            }
            else if (p.Rules.Purulia)
                p.Pressure++;
            if (!b.Live)
                return;
            if (id == Nauya || id == Keurse || Mikoto.Contains(id))
                p.Schedule(TriggerOf(id));
            if (id == Echidna && p.FaceUpEnemies > p.ZeroAttack)
                p.ZeroAttack++;
            if (id == Knight && !p.Spent(Use.NoDirect) && (p.Enemies != 0 || p.Rules.EnemyBackrow > 0))
            {
                if (p.Enemies > 0) p.Enemies--;
                p.EnemyRemoved++;
                p.Used |= Use.NoDirect;
            }
            if (id == Murakumo && !p.Spent(Use.Wipe) && p.Enemies > 0 && !KeepBattleTarget(p))
            {
                p.EnemyRemoved += p.Enemies;
                p.Enemies = p.ZeroAttack = p.FaceUpEnemies = 0;
                p.Used |= Use.Wipe;
            }
        }

        private static bool KeepBattleTarget(Position p)
        {
            if (!p.Rules.Battle || p.Rules.EnemyLife <= 0 || p.Enemies == 0 || p.EnemyRemoved != 0
                || p.Rules.WeakestVisibleAttack == int.MaxValue)
                return false;
            var attackers = p.Field.Where(b => b.Attacker && b.FaceUp && b.Power > 0);
            bool locked = p.Spent(Use.NoDirect);
            return attackers.Any(b => (locked || b.Restricted) && b.Power - p.Rules.WeakestVisibleAttack >= p.Rules.EnemyLife)
                && (locked || attackers.Where(b => !b.Restricted).Sum(b => b.Power) < p.Rules.EnemyLife);
        }

        private static void Add(Position p, int id)
        {
            if (id != 0 && p.Deck.Remove(id))
                p.Hand.Add(id);
        }

        private static void Mill(Position p, int id)
        {
            if (id != 0 && p.Deck.Remove(id))
                Send(p, id, true, false);
        }

        private static Position Resolve(Position from, Step m)
        {
            Position p = from.Copy();
            int id = m.Source;
            if (m.Trigger != Use.None)
            {
                p.Events &= ~m.Trigger;
                if (m.Target == 0 && m.Add == 0)
                    return p;
                p.Used |= m.Trigger;
                if (id == Kusanagi)
                {
                    if (p.Rules.NoGrave || !p.Grave.Remove(m.Add)) p.Banished.Remove(m.Add);
                    p.Hand.Add(m.Add);
                }
                else
                    Add(p, m.Add);
                if (m.Target != 0)
                    Deploy(p, m.Target, CardLocation.Grave, id);
                return p;
            }
            if (m.Kind == ExecutorType.Summon)
            {
                p.Used |= Use.Normal;
                Deploy(p, id, CardLocation.Hand, id, true);
                return p;
            }
            if (m.Kind == ExecutorType.SpSummon)
            {
                var spent = m.Materials.Select(slot => Leave(p, slot, false, false, id == King).Id).ToArray();
                Deploy(p, id, CardLocation.Extra, id, false, m.Zone, id == King ? spent : null);
                return p;
            }
            if (id == SnakeRain || id == Lily || id == Ritual || id == Prayers || id == Daybreak && m.From != CardLocation.Grave)
            {
                if (m.From == CardLocation.SpellZone)
                {
                    p.Set.Remove(id);
                    p.Backrow++;
                    if (id == Prayers) p.PrayersSet = false;
                }
                else p.Hand.Remove(id);
                (p.Rules.BanishSpell ? p.Banished : p.Grave).Add(id);
            }
            if (m.PayFrom == CardLocation.Hand && m.Tributes == null)
            {
                p.Hand.Remove(m.Pay);
                Send(p, m.Pay, false, false);
            }
            if (m.PayFrom == CardLocation.Grave)
            {
                p.Grave.Remove(m.Pay);
                p.Banished.Add(m.Pay);
            }
            if (m.Tributes != null && id != Habakiri && id != Purification)
                Release(p, m);
            switch (id)
            {
                case Nunu:
                    if (m.From == CardLocation.Grave)
                    {
                        p.Used |= Use.Self;
                        Deploy(p, id, m.From, id);
                    }
                    else
                    {
                        p.Used |= Use.DarkMill;
                        Mill(p, m.Mill);
                    }
                    break;
                case Nauya:
                    p.Used |= Use.LightMill;
                    Mill(p, m.Mill);
                    break;
                case SnakeRain:
                    foreach (int reptile in m.Batch)
                        Mill(p, reptile);
                    break;
                case Lily:
                    p.Used |= Use.Water;
                    Mill(p, m.Mill);
                    if (m.Target != 0) Deploy(p, m.Target, CardLocation.Grave, id);
                    break;
                case Zohah:
                    p.Used |= Use.Recover;
                    p.Grave.Remove(id);
                    p.Hand.Add(id);
                    break;
                case Aron:
                case Keurse:
                    p.Used |= id == Aron ? Use.AronRevive : Use.KeurseRevive;
                    Deploy(p, id, m.From, id);
                    // The opponent chooses whether to revive. Count exposure,
                    // never a guaranteed target for Echidna or an attack.
                    if (id == Keurse && p.Rules.OpposingGY != 0)
                        p.Risk += 24;
                    break;
                case King:
                    int index = p.Field.FindIndex(c => c.Zone == m.Zone);
                    Body king = p.Field[index];
                    king.Exhausted = true;
                    var attached = king.Attached.ToList();
                    attached.Remove(m.Pay);
                    king.Attached = attached.ToArray();
                    p.Field[index] = king;
                    Send(p, m.Pay, false, false);
                    Add(p, m.Add);
                    break;
                case Daybreak:
                    if (m.From == CardLocation.Grave)
                    {
                        p.Used |= Use.Recycle;
                        p.Banished.Remove(m.Target);
                        p.Deck.Add(m.Target);
                        Mill(p, m.Mill);
                    }
                    else
                    {
                        p.Used |= Use.Dawn;
                        for (int i = 0; i < m.Tokens; i++)
                            Deploy(p, Token, CardLocation.Hand, id);
                        p.Specials -= m.Tokens - 1;
                        if (p.Rules.Maxx) p.Pressure -= m.Tokens - 1;
                    }
                    break;
                case Ritual:
                    p.Used |= m.Option == 2 ? Use.FromHand : Use.FromDeck;
                    Deploy(p, m.Target, m.TargetFrom, id);
                    break;
                case Habakiri:
                    p.Used |= Use.Reveal;
                    Deploy(p, m.Target, m.TargetFrom, id);
                    Release(p, m);
                    break;
                case Prayers:
                    p.Used |= Use.Pray;
                    Add(p, m.Add);
                    p.Life -= m.Life;
                    if (m.Target > 0) Deploy(p, m.Target, m.TargetFrom, id);
                    break;
                case Purification:
                    p.Used |= Use.Trap;
                    Deploy(p, m.Target, m.TargetFrom, id);
                    Release(p, m);
                    break;
                case Echidna:
                    p.Used |= Use.ReptileExtra;
                    foreach (int reptile in m.Batch)
                        Add(p, reptile);
                    break;
                case Lizardose:
                    p.Used |= Use.Draw;
                    p.Draws++;
                    if (m.Target != 0 && p.FaceUpEnemies == 0)
                    {
                        int slot = p.Field.FindIndex(c => c.Zone == m.Zone);
                        Body b = p.Field[slot];
                        b.Power = p.Rules.Printed[m.Pay].Power;
                        p.Field[slot] = b;
                    }
                    break;
                case Bao:
                    p.Used |= Use.ShadowEffect;
                    if (m.Option == 3)
                    {
                        p.Field.RemoveAt(p.Field.FindIndex(c => c.Code == Bao));
                        p.Banished.Add(id);
                        p.TemporaryBao = true;
                        Deploy(p, m.Target, CardLocation.Grave, id);
                    }
                    else
                    {
                        p.EnemyRemoved++;
                        if (p.Enemies > 0) p.Enemies--;
                    }
                    break;
            }
            return p;
        }

        // Price exposure at the point where a line gives up the alternative.
        // E.g. a material committed before King searches cannot pay a later cost.
        private static int Exposure(Position p, Step m)
        {
            if (m.Trigger != Use.None)
                return 0;
            int id = m.Source;
            int risk = 1;
            if (p.Rules.Meowls > 0 && m.From == CardLocation.Grave && (id == Nunu || id == Keurse || id == Aron))
                risk += 46;
            if (p.Rules.Fuwalos && m.From == CardLocation.Extra && id != King) risk += 48;
            if (m.PayFrom == CardLocation.Hand && id != Nunu && id != Nauya && id != Prayers)
                risk += Keep(p, m.Pay) * 2;
            if (m.Kind == ExecutorType.Summon)
            {
                if (p.Hand.Contains(Nunu) && !p.Spent(Use.DarkMill) && !p.Rules.Banish && !p.Rules.Maxx)
                    risk += 300;
                if (id == Zohah && p.Grave.Contains(Nunu) && !p.Spent(Use.Self) && !p.Rules.Maxx)
                    risk += 36;
                if (id == Nauya && !p.Rules.Banish && !p.Spent(Use.LightMill)
                    && (p.Grave.Contains(Nunu) || p.Hand.Contains(Zohah) || p.Has(King)) && p.Deck.Contains(Keurse))
                    risk += 265;
                if (id == Nunu && !p.Spent(Use.DarkMill) && !p.Rules.Banish)
                    risk += 28;
                if (p.Rules.MonsterNegate && !p.Has(Murakumo))
                    risk += 18;
                return risk;
            }
            if (m.Kind == ExecutorType.SpSummon)
            {
                if (id != King && p.Field.Any(b => b.Code == King && b.Live && !b.Exhausted && b.Attached != null && b.Attached.Length > 0))
                    risk += 140;
                if (id == Unicorn && p.Active(Lizardose) && p.Rules.Draw && !p.Spent(Use.Draw)
                    && p.Grave.Any(i => Remnants.Contains(i) || i == Keurse))
                    risk += 80;
                if (id == King && p.Has(Nunu) && p.Grave.Contains(Keurse) && p.Grave.Contains(Nauya)
                    && !p.Spent(Use.KeurseRevive) && p.Has(Zohah) && !p.Rules.NoGrave && !p.Rules.Maxx)
                    risk += 98;
                if (id == Masquerena && CanClimb(p)) risk += 420;
                if (id == Masquerena && p.Has(Nauya) && p.Has(Token) && !p.Spent(Use.Recycle)
                    && p.Grave.Contains(Daybreak) && p.Extra.Contains(Bao) && !p.Rules.NoRemove && p.Rules.Draw)
                    risk += 150;
                return risk;
            }
            if (m.From == CardLocation.Hand && p.Rules.SpellNegate && m.Pay != 0 && !Reptiles.Contains(id))
                risk += 24;
            if (p.Rules.Maxx && !p.Rules.Battle)
            {
                if (id == SnakeRain || id == Daybreak || id == Lily || id == Nauya || id == Nunu)
                    risk += 165;
                if (p.Has(Murakumo) && (id == Ritual || id == Keurse || id == Aron)) risk += 240;
            }
            if (id == Habakiri)
            {
                if (p.Field.Count == 0 && p.Grave.Contains(Keurse) && p.Grave.Contains(Nauya)
                    && p.Grave.Contains(Nunu) && !p.Spent(Use.Self) && !p.Rules.NoGrave && !p.Rules.Maxx)
                    risk += 230;
                if (m.Target == Kusanagi && p.Has(Saji) && p.Deck.Contains(Aramasa) && !p.Spent(Use.FindMonster))
                    risk += 65;
                if (p.Hand.Contains(Nauya) && !p.Spent(Use.Normal) && p.Rules.Search && p.Field.Count == 0)
                    risk += 70;
                if (p.Hand.Contains(Saji) && !p.Spent(Use.Normal) && !p.Available(Prayers))
                    risk += 270;
                if (p.Deck.Contains(Saji) && !p.Spent(Use.FindRitual) && !p.Available(Prayers) && m.Target != Saji)
                    risk += 150;
                if (p.Rules.Search && !p.Rules.Banish && !p.Rules.Maxx
                    && (p.Hand.Contains(Nunu) && !p.Spent(Use.DarkMill) || p.Available(SnakeRain)
                        && p.Hand.Count > 2 && !p.Grave.Contains(Keurse)))
                    risk += 270;
            }
            if (id == SnakeRain)
            {
                bool fast = p.Enemies > 0 || p.Spent(Use.Normal)
                    || p.Hand.Any(i => i != m.Pay && (Remnants.Contains(i) || Mikoto.Contains(i)));
                if (m.Batch.Contains(fast ? Zohah : NightSword) && !m.Batch.Contains(fast ? NightSword : Zohah))
                    risk += 70;
            }
            if ((id == Nunu || id == Zohah) && m.From == CardLocation.Grave && p.Grave.Contains(Zohah)
                && !p.Spent(Use.Recover | Use.Normal))
            {
                // Revive Nunu before normal summoning the non-Ogdoadic.
                // Paying Zohah still makes sense if it loads a drawn Keurse.
                bool normalSerpent = NormalSerpent(p);
                if (id == Nunu && !normalSerpent
                    && !p.Hand.Contains(Zohah) && p.Hand.Count > 0 && !p.Spent(Use.LightMill) && !p.Hand.Contains(Nauya))
                    risk += 83;
                if (id == Zohah && normalSerpent && (p.Has(Nunu) || CanRaiseNunu(p)))
                    risk += 83;
            }
            if (id == Nunu && m.From == CardLocation.Grave && p.Hand.Contains(Nauya) && !p.Spent(Use.LightMill)
                && p.Deck.Contains(Keurse) && !p.Grave.Contains(Keurse))
                risk += 130;
            if (id == Nunu && m.From == CardLocation.Hand && m.Mill != (p.Hand.Contains(Zohah)
                || p.Grave.Contains(Zohah) ? Nauya : Zohah))
                risk += 100;
            if (id == Nauya)
            {
                if (!p.Grave.Contains(Keurse) && m.Mill != Keurse && p.Deck.Contains(Keurse)) risk += 100;
                if (p.Hand.Contains(Nunu) && !p.Spent(Use.DarkMill)) risk += 45;
                if (p.Field.Count == 0 && !p.Grave.Contains(Nunu) && !p.Hand.Any(i => i != Nauya && (Mikoto.Contains(i) || Remnants.Contains(i))))
                    risk += 95;
            }
            if (id == Zohah && (p.Hand.Contains(Nauya) && !p.Spent(Use.LightMill) ||
                p.Spent(Use.LightMill) && (p.Grave.Contains(Keurse) || p.Has(Keurse)) && !p.Rules.NoGrave
                    && (p.Grave.Contains(Nauya) || p.Has(Nauya))))
                risk += 390;
            if (id == Keurse && p.Has(Nunu) && p.Has(Zohah) && m.Pay != Nunu)
                risk += 150;
            if (id == Keurse && Rituals.Contains(m.Pay) && p.Has(King) && p.Grave.Contains(Nauya)
                && !p.Spent(Use.GetSpell)) risk += 180;
            if (id == Keurse && m.Pay == King && p.Field.Any(b => b.Zone == m.PayZone && b.Live && !b.Exhausted && b.Attached.Length > 0))
                risk += 125;
            if (id == Lily && p.Has(Keurse) && p.Has(Nauya) && p.Banished.Contains(Nunu) && p.Deck.Contains(NightSword)
                && !p.Spent(Use.Night) && m.Mill != NightSword && m.Target == 0) risk += 150;
            if (id == Lily && !p.Spent(Use.Self) && !p.Grave.Contains(Nunu) && p.Deck.Contains(Nunu)
                && (p.Has(Nauya) || p.Has(Zohah)) && m.Target == 0 && m.Mill != Nunu)
                risk += 70;
            if (id == King && p.Rules.Search)
            {
                bool legacy = p.Has(Keurse) && !p.Spent(Use.Normal) && p.Deck.Contains(Saji) && !p.Spent(Use.FindRitual);
                bool dark = BridgeUnused(p);
                if (legacy && m.Add != Saji || !legacy && dark && m.Add != Nauya) risk += 135;
                if (!legacy && !dark && !p.Spent(Use.Reveal) && !p.Hand.Contains(Habakiri)
                    && p.Deck.Contains(Habakiri) && m.Add != Habakiri)
                    risk += 320;
                if (p.Spent(Use.Reveal | Use.GetSpell) && p.Has(Murakumo) && p.Available(Ritual)
                    && !p.Spent(Use.FromDeck) && p.Deck.Contains(Aron) && m.Add != Aron && !dark) risk += 220;
            }
            if (id == Prayers && m.Target == Aramasa && p.Hand.Contains(Habakiri) && p.Spent(Use.Reveal)
                && p.Deck.Contains(Murakumo) && p.Field.Any(b => b.FaceUp && !b.Live))
                risk += 195;
            if (id == Prayers && p.Hand.Contains(Habakiri) && !p.Spent(Use.Reveal))
                risk += 150;
            if (id == Aron && p.Has(Murakumo) && p.Has(Futsu) && p.Field.Count(b => b.Code == King) >= 2
                && p.CanSpecial(Masquerena, CardLocation.Extra) && p.Extra.Contains(Masquerena)) risk += 67;
            if (id == Ritual)
            {
                if (m.Option == 1 && p.Has(Murakumo) && p.Has(King) && p.Hand.Contains(Nauya)
                    && !p.Spent(Use.LightMill | Use.KeurseRevive) && p.Deck.Contains(Keurse) && !p.Rules.NoGrave
                    && !p.Rules.Maxx) risk += 275;
                if (m.Option == 1 && p.Has(Murakumo) && p.Rules.Search && !p.Rules.Maxx
                    && !p.Hand.Contains(Aron) && p.Deck.Contains(Aron)
                    && (p.Field.Count(b => b.FaceUp && b.Level == 4) >= 2 && p.Extra.Contains(King)
                        || p.Field.Any(b => b.Code == King && b.Live && !b.Exhausted && b.Attached.Length > 0)))
                    risk += 290;
                if (m.Option == 2 && p.Deck.Contains(NightSword) && !p.Spent(Use.Night)
                    && p.Spent(Use.FindRitual) && !m.Tributes.Any(t => t.Id == NightSword)) risk += 210;
                if (m.Target != Murakumo && !p.Has(Murakumo) && (p.Hand.Contains(Murakumo) || p.Deck.Contains(Murakumo)))
                    risk += 85;
                if (m.Option == 2 && !p.Spent(Use.Retrieve) && p.Deck.Contains(Kusanagi)
                    && !m.Tributes.Any(t => t.Id == Kusanagi)) risk += 45;
                if (m.Option == 1 && p.Hand.Contains(Aron) && !m.Tributes.Any(t => t.Id == Aron))
                    risk += 55;
            }
            if (id == Prayers && m.Add != Habakiri && !p.Spent(Use.Reveal) && p.Deck.Contains(Habakiri)
                && !p.Hand.Contains(Habakiri) && m.Tributes == null) risk += 104;
            // Once Keurse has provided the entire link ladder, keep the banished
            // name and Daybreak as insurance against losing the field. With only
            // three tokens the extra level four can instead finish the ladder.
            if (id == Daybreak && m.From == CardLocation.Grave && p.Has(Token)
                && (p.Has(Lizardose) && p.Field.Count(b => b.Code == Token) >= 2 || p.Has(Unicorn))
                && p.Extra.Contains(Bao) && !p.Spent(Use.ShadowEffect) && p.Hand.Count > 0) risk += 165;
            if (id == Daybreak && m.From == CardLocation.Grave && p.Has(Bao)
                && !p.Spent(Use.ShadowEffect) && p.Hand.Count > 0 && !p.Hand.Contains(Habakiri))
                risk += 175;
            if (id == Bao && m.Option == 3 && p.Field.Any(b => b.Level == 4) && !p.Hand.Contains(Habakiri)
                && !p.Spent(Use.Reveal) && p.Grave.Contains(Zohah) && m.Target != Zohah)
                risk += 55;
            return risk;
        }

        private static int Evaluate(Position p)
        {
            int value = p.Draws * 83 + p.EnemyRemoved * 110 - p.Risk - p.Pressure * (p.Rules.Maxx ? 85 : 54);
            // Value the live trigger, without projecting the opponent's draw
            // or putting Aron into the grave before Zohah actually resolves.
            if (p.StoppedKing && p.Spent(Use.KeurseCall) && !p.Spent(Use.SendBoth)
                && p.Active(Keurse) && p.Active(Zohah) && CanLoadAron(p))
                value += 56;
            if (p.Rules.Fuwalos || p.Rules.Meowls > 0)
                value -= Math.Max(0, p.Pressure - 2) * 114;
            int direct = 0;
            bool tribute = false;
            foreach (Body b in p.Field)
            {
                if (!b.FaceUp) continue;
                if (b.Reptile && b.Level >= 5) tribute = true;
                if (b.Attacker && !b.Restricted && b.Power > 0)
                    direct += b.Power;
                value += Math.Max(0, b.Power / 85) + (b.Code == Token ? 1 : 15);
                if (!b.Live)
                {
                    // A disabled King can release its attached Zohah for Keurse.
                    // Price the available follow-up without assuming an opposing draw.
                    if (b.Code == King && b.Attached != null && b.Attached.Contains(Zohah) && p.Grave.Contains(Keurse)
                        && !p.Spent(Use.KeurseRevive | Use.KeurseCall | Use.SendBoth) && !p.Rules.NoGrave
                        && p.Rules.Search && p.CanSpecial(Keurse, CardLocation.Grave, true))
                        value -= 32;
                    continue;
                }
                switch (b.Code)
                {
                    case Murakumo:
                        // The opponent can discard instead of accepting negation.
                        value += 204;
                        break;
                    case Futsu: value += p.Rules.NoGrave ? 18 : p.Grave.Any(i => Reptiles.Contains(i) && p.CanReturn(i)) ? 156 : 56; break;
                    case Aron: value += 128; break;
                    case Habakiri: value += 52; break;
                    case Masquerena: value += p.Extra.Contains(Knight) && p.Field.Any(c => c.Zone != b.Zone && c.EffectMonster) ? 148 : 0; break;
                    case Lizardose: value += 18; break;
                    case Unicorn: value += 36; break;
                    case Knight: value += 106; break;
                    case Bao: value += 162; break;
                    case King: value += b.Exhausted ? 2 : 21; break;
                    case Aramasa:
                    case Kusanagi:
                    case Saji:
                        if (p.Field.Count > 1) value += 9;
                        break;
                }
            }
            if (p.TemporaryBao && p.Room()) value += 165;
            if (p.Rules.Battle && p.Enemies == 0 && !p.Spent(Use.NoDirect))
            {
                value += direct / 65;
                if (p.Rules.EnemyLife > 0 && direct >= p.Rules.EnemyLife) value += 3000;
            }
            if (p.Has(Murakumo) && KeepBattleTarget(p)) value += 3000;
            if ((p.TrapSet || p.Hand.Contains(Purification) && p.Backrow > 0) && tribute) value += 142;
            if ((p.PrayersSet || p.Hand.Contains(Prayers) && p.Backrow > 0) && p.Life > 800 && tribute) value += 68;
            if (p.Life <= p.Rules.EnemyPower && p.Enemies != 0 && !p.Has(Murakumo)) value -= 50;
            if (p.Summons >= 5 && !p.Has(Murakumo) && !p.Has(Bao) && !p.Has(Masquerena)) value -= 26;
            if (!p.Spent(Use.Normal)) value += 8;
            foreach (int id in p.Hand.Distinct())
            {
                value += 8;
                if (id == MaxxC || id == AshBlossomJoyousSpring || id == CalledByTheGrave) value += 32;
                if (id == Habakiri && !p.Spent(Use.Reveal)) value += p.Deck.Contains(Saji) ? 42 : 5;
                if ((id == Murakumo || id == Futsu) && p.Available(Ritual)) value += 20;
                if (id == Ritual && !p.Spent(Use.FromDeck)) value += 18;
                if (id == Prayers || id == Lily || id == Daybreak) value += 17;
                if (id == Aron && p.Available(Ritual) && !p.Spent(Use.FromDeck)) value += 28;
            }
            if (p.Grave.Contains(Keurse) && p.Grave.Contains(Nauya) && !p.Spent(Use.KeurseRevive)) value += 35;
            if (p.Grave.Contains(Nunu) && !p.Spent(Use.Self) && !p.Rules.NoGrave) value += 9;
            if (!p.Rules.NoRemove && p.Grave.Contains(Daybreak) && p.Banished.Any(i => Reptiles.Contains(i)) && !p.Spent(Use.Recycle)) value += 12;
            return value;
        }

        private static int Potential(Position p)
        {
            int v = 0;
            if (p.Events != Use.None) v += 68;
            if (p.Active(King) && p.Field.Any(b => b.Code == King && !b.Exhausted)) v += 120;
            if (p.Has(Keurse) && p.Available(Daybreak) && !p.Spent(Use.Dawn)) v += 135;
            if (p.Has(Token) && (p.Has(Spider) || p.Has(Unicorn) || p.Has(Lizardose) || p.Has(Nauya))) v += 125;
            if (p.Active(Bao) && !p.Spent(Use.ShadowEffect) && p.Has(Nauya)) v += 90;
            if (p.Available(Ritual) && p.Hand.Any(i => Rituals.Contains(i)) && !p.Spent(Use.FromHand)) v += 105;
            if (p.Grave.Contains(Aron) && p.Has(Futsu) && p.Has(Murakumo) && !p.Spent(Use.AronRevive)) v += 156;
            if (p.Hand.Contains(Habakiri) && p.Available(Prayers) && p.Spent(Use.Reveal) && !p.Spent(Use.Pray)) v += 80;
            if (p.Field.Count(b => b.FaceUp && b.Level == 4) >= 2 && p.Rules.Search) v += 120;
            return v;
        }

        private sealed class Node
        {
            public Position State;
            public Decision Start;
            public int Score;
        }

        private const int BudgetMs = 320;

        private static Decision Search(Position root, Stopwatch clock, CancellationToken token)
        {
            const int depthLimit = 23, width = 13, perDepth = 135, nodeLimit = 1980;
            int visited = 0;
            var best = new Decision { Score = Evaluate(root) };
            var frontier = new List<Node> { new Node { State = root } };
            for (int depth = 0; depth < depthLimit && frontier.Count != 0; depth++)
            {
                var next = new List<Node>();
                foreach (Node n in frontier)
                {
                    if (next.Count >= perDepth)
                        break;
                    foreach (Step m in Expand(n.State))
                    {
                        if (token.IsCancellationRequested)
                            return null;
                        // Do not turn the initial score into a deliberate pass
                        // when the slot wait left no time to settle a branch.
                        if (clock.ElapsedMilliseconds >= BudgetMs - 20)
                            return best.First == null ? null : best;
                        if (++visited > nodeLimit)
                            return best;
                        if (depth == 0 && !root.Rules.Offers.Any(o => m.Matches(o)))
                            continue;
                        Position after = Resolve(n.State, m);
                        after.Risk += Exposure(n.State, m);
                        int score = Evaluate(after);
                        var start = n.Start ?? new Decision { First = m, Predicted = after };
                        if (after.Events == Use.None && score > best.Score)
                        {
                            best = start;
                            best.Score = score;
                        }
                        // A pending trigger extends this line only. It is not an
                        // instruction for the client and may be declined later.
                        next.Add(new Node { Start = start, State = after, Score = score + Potential(after) });
                        if (next.Count >= perDepth)
                            break;
                    }
                }
                if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                    return null;
                // Preserve alternative first actions through low-scoring material
                // steps. Otherwise a single starter can crowd out every other line.
                var ordered = next.OrderByDescending(n => n.Score).ToList();
                frontier = ordered.GroupBy(n => n.Start).Select(g => g.First()).Take(width / 2).ToList();
                frontier.AddRange(ordered.Except(frontier).Take(width - frontier.Count));
            }
            return best;
        }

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
                        Logger.DebugWriteLine(matched ? "[Ogdoadic] Observed planned outcome." : "[Ogdoadic] Outcome changed. Replanning.");
                        _expected = null;
                    }
                    int remaining = BudgetMs - (int)clock.ElapsedMilliseconds;
                    if (remaining <= 0 || !SearchSlots.Wait(remaining, request.Token))
                        return null;
                    entered = true;
                    Decision result = Search(root, clock, request.Token);
                    if (result == null || request.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                    {
                        Logger.DebugWriteLine("[Ogdoadic] Search deadline reached. Reassessing the current offer.");
                        return null;
                    }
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

        private static bool SameOutcome(Position expected, Position observed)
        {
            return expected.Banished.OrderBy(i => i).SequenceEqual(observed.Banished.OrderBy(i => i))
                && expected.Specials == observed.Specials && expected.Summons == observed.Summons
                && expected.Life == observed.Life && expected.Enemies == observed.Enemies
                && expected.Rules.Search == observed.Rules.Search && expected.Rules.Banish == observed.Rules.Banish
                && expected.Hand.OrderBy(i => i).SequenceEqual(observed.Hand.OrderBy(i => i))
                && expected.Deck.OrderBy(i => i).SequenceEqual(observed.Deck.OrderBy(i => i))
                && expected.Extra.OrderBy(i => i).SequenceEqual(observed.Extra.OrderBy(i => i))
                && expected.Grave.OrderBy(i => i).SequenceEqual(observed.Grave.OrderBy(i => i))
                && expected.Field.OrderBy(b => b.Zone).Select(b => new { b.Code, b.Level, b.Live, b.Zone })
                    .SequenceEqual(observed.Field.OrderBy(b => b.Zone).Select(b => new { b.Code, b.Level, b.Live, b.Zone }));
        }

        private bool CommitMaterials(Step step)
        {
            var materials = new List<ClientCard>();
            foreach (int slot in step.Materials)
            {
                var c = Bot.MonsterZone[slot];
                if (c == null || c.Controller != 0 || !c.IsFaceup() || materials.Contains(c))
                    return false;
                materials.Add(c);
            }
            if (step.Source == King)
            {
                if (materials.Count != 2 || materials.Any(c => c.Level != 4 || c.HasType(CardType.Token))
                    || (Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Xyz) & (1 << step.Zone)) == 0)
                    return false;
            }
            else
            {
                if (Util.GetLinkMaterials(materials, NamedCard.Get(step.Source).Level, materials.Count, materials.Count).Count == 0
                    || step.Zone < 0 || (Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Link) & (1 << step.Zone)) == 0)
                    return false;
            }
            AI.SelectPlace(1 << step.Zone);
            AI.SelectMaterials(materials, Links.Contains(step.Source) ? HintMsg.LinkMaterial : HintMsg.XyzMaterial);
            return true;
        }

        private bool TryPlan(Func<bool> tactical)
        {
            if (_disconnected || Card == null || Card.Controller != 0)
                return false;
            if (Duel.Player != 0 || Duel.CurrentChain.Count != 0 || Duel.SolvingChainIndex != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || AI.SelectingEffectYn || CurrentTiming != -1)
                return tactical();
            var menu = Duel.MainPhase;
            if (menu == null || (Type == ExecutorType.SpSummon && !menu.SpecialSummonableCards.Contains(Card))
                || (Type == ExecutorType.Summon && !menu.SummonableCards.Contains(Card))
                || (Type == ExecutorType.Activate && !menu.ActivableCards.Contains(Card)))
                return tactical();
            Step offer = Offer(Card, Type, ActivateDescription);
            if (offer == null)
                return false;
            if (_menu != menu)
            {
                _menu = menu;
                _decision = Plan(menu);
            }
            if (_decision == null)
                return !_disconnected && tactical();
            Step selected = _decision.First;
            if (selected == null || !selected.Matches(offer))
                return false;
            if (selected.Materials != null && !CommitMaterials(selected))
                return false;
            _pending = _decision;
            if (selected.Source == Ritual)
                _ritualOption = selected.Option;
            _tokenCount = 1;
            _beforeLife = Bot.LifePoints;
            _link = 0;
            if (selected.Kind != ExecutorType.Activate)
                _expected = _decision.Predicted;
            Logger.DebugWriteLine("[Ogdoadic] Chose " + selected.Kind + " " + selected.Source + " " + selected.Mode
                + " add " + selected.Add + " target " + selected.Target + " mill " + selected.Mill + " payment " + selected.Pay + " from " + selected.PayFrom
                + " score " + _decision.Score);
            RetireMenu();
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
            _offered = _offeredDesc = _ritualOption = _tokenCount = 0;
            _firstWipeTarget = null;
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
            _prayersTribute = false;
            ResetAction();
            _expected = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                _normalUsed = true;
                _used |= Use.Normal;
                _summons++;
                if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)) _charged++;
            }
            ResetAction();
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            int own = Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            _summons += own;
            if (own > 0)
            {
                _specials++;
                // Concurrent tokens are one summon event. Count only observed
                // source zones, including summons during a resolving chain.
                CardLocation origins = Duel.SummoningCards.Where(c => c != null && c.Controller == 0 && !c.HasType(CardType.Token))
                    .Aggregate((CardLocation)0, (mask, c) => mask | c.LastLocation);
                if (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)) _charged++;
                if ((origins & CardLocation.Hand) != 0 && enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)) _charged++;
                if ((origins & (CardLocation.Deck | CardLocation.Extra)) != 0 && enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) _charged++;
                if ((origins & (CardLocation.Grave | CardLocation.Removed)) != 0)
                    _charged += enemyResolvedEffectIdList.Count(i => i == _CardId.MulcharmyNyalus);
            }
            RetireMenu();
            if (_pending != null && _pending.First.Kind == ExecutorType.SpSummon)
                ResetAction();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            RetireMenu();
            if (player != 0)
            {
                _offered = 0;
                _firstWipeTarget = null;
                _expected = null;
                if (_pending != null && _pending.First.Kind == ExecutorType.Activate)
                    _pending.Predicted = null;
                return;
            }
            if (card == null)
                return;
            int id = card.Id;
            if (_pending != null && _pending.First.Kind == ExecutorType.Activate && _link == 0 && id == _pending.First.Source)
                _link = Duel.CurrentChain.Count + 1;
            CardLocation origin = _offered == id ? _offeredLocation : card.Location;
            CardLocation prior;
            _attempts.TryGetValue(id, out prior);
            _attempts[id] = prior | origin;
            bool grave = origin == CardLocation.Grave;
            switch (id)
            {
                case Habakiri:
                    if (origin == CardLocation.Hand)
                    {
                        _habakiriUsed = true;
                        _used |= Use.Reveal;
                    }
                    else _used |= Use.HabakiriReturn;
                    break;
                case Murakumo:
                    if (origin != CardLocation.MonsterZone) _used |= Use.MurakumoReturn;
                    else if (_offeredDesc == Util.GetStringId(id, 0)) _used |= Use.Wipe;
                    break;
                case Futsu:
                    if (origin != CardLocation.MonsterZone) _used |= Use.FutsuReturn;
                    break;
                case Aramasa:
                case Saji:
                case Kusanagi:
                case NightSword:
                    _used |= TriggerOf(id);
                    break;
                case Nunu: _used |= grave ? Use.Self : Use.DarkMill; break;
                case Nauya: _used |= origin == CardLocation.Hand ? Use.LightMill : Use.GetSpell; break;
                case Keurse: _used |= grave ? Use.KeurseRevive : Use.KeurseCall; break;
                case Aron:
                    if (grave) _used |= Use.AronRevive;
                    break;
                case Zohah: _used |= grave && _offeredDesc != Util.GetStringId(id, 0) ? Use.Recover : Use.SendBoth; break;
                case King: _spentKings.Add(card); break;
                case Daybreak: _used |= grave ? Use.Recycle : Use.Dawn; break;
                case Lizardose: _used |= Use.Draw; break;
                case Bao:
                    if (Duel.Phase != DuelPhase.Standby) _used |= Use.ShadowEffect;
                    break;
                case Purification: _used |= Use.Trap; break;
                case Ritual:
                    if (_ritualOption != 0) _used |= _ritualOption == 2 ? Use.FromHand : Use.FromDeck;
                    break;
            }
            _offered = _offeredDesc = 0;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            RetireMenu();
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null)
                return;
            if (link.ActivatePlayer == 1)
            {
                if (link.IsActivateCode(Hamon) && link.ActivateLocation == CardLocation.MonsterZone
                    && link.ActivateDescription == Util.GetStringId(Hamon, 1)
                    && link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup())
                    _spentHamon.Add(link.RelatedCard);
                if (link.IsActivateCode((int)Floodgate.SwordsoulGrandmaster_Chixiao)
                    || (link.IsActivateCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.BaronnedeFleur)
                        && link.ActivateDescription == Util.GetStringId(link.ActivateId, 1)))
                    _spentNegates.Add(link.ActivateId);
                return;
            }
            bool negated = Duel.IsCurrentSolvingChainNegated();
            if (negated && link.IsActivateCode(King) && _spentKings.Contains(link.RelatedCard))
                _stoppedKings.Add(link.RelatedCard);
            if (!negated)
            {
                if (link.IsActivateCode(Echidna) && link.ActivateDescription == Util.GetStringId(Echidna, 1))
                    _used |= Use.ReptileExtra;
                if (link.IsActivateCode(Knight) && link.ActivateDescription == Util.GetStringId(Knight, 0))
                    _used |= Use.NoDirect;
                if (link.IsActivateCode(Lily)) _used |= Use.Water;
                if (link.IsActivateCode(Prayers)) _used |= Use.Pray;
            }
            if (_pending != null && _link == Duel.SolvingChainIndex && link.IsActivateCode(_pending.First.Source))
            {
                var m = _pending.First;
                _expected = negated ? null : _pending.Predicted;
                if (m.Pay != 0 && !_pending.CostObserved)
                    Logger.DebugWriteLine("[Ogdoadic] Expected payment absent. Recheck the next menu.");
                if (m.Life != 0 && _beforeLife - Bot.LifePoints != m.Life)
                    Logger.DebugWriteLine("[Ogdoadic] Damage changed during this chain. Rechecking LP.");
                if (negated)
                    Logger.DebugWriteLine("[Ogdoadic] Negated. Replan with observed costs.");
                ResetAction();
            }
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0)
                _spentHamon.Remove(card);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            RetireMenu();
            if (card == null)
                return;
            _banishOnLeave.Remove(card);
            _cannotAttack.Remove(card);
            _immobile.Remove(card);
            _spentKings.Remove(card);
            _stoppedKings.Remove(card);
            if (currentLocation != (int)CardLocation.MonsterZone)
            {
                _masquerenaLinks.Remove(card);
                _spentHamon.Remove(card);
            }
            if (currentControler != 0 || previousControler != 0)
                return;
            if (_pending != null && card.Id == _pending.First.Pay && (CardLocation)previousLocation == _pending.First.PayFrom
                && (currentLocation == (int)CardLocation.Grave || currentLocation == (int)CardLocation.Removed))
            {
                _pending.CostObserved = true;
                Logger.DebugWriteLine("[Ogdoadic] Observed payment " + card.Id + " to " + (CardLocation)currentLocation);
            }
            ChainInfo link = RouteLink();
            if (Duel.SolvingChainIndex == 0 && link != null && link.IsActivateCode(Purification)
                && link.ActivateLocation == CardLocation.SpellZone && card.IsCode(Murakumo)
                && previousLocation == (int)CardLocation.MonsterZone && currentLocation == (int)CardLocation.Grave)
                _purificationTribute = card;
            if (link == null || Duel.SolvingChainIndex == 0 || currentLocation != (int)CardLocation.MonsterZone)
                return;
            // I:P is a required material for the Link Summon it performs.
            // Only the observed Link keeps protection until it leaves play.
            if (previousLocation == (int)CardLocation.Extra && card.HasType(CardType.Link)
                && link.IsActivateCode(Masquerena) && link.ActivateLocation == CardLocation.MonsterZone
                && !Duel.IsCurrentSolvingChainNegated())
                _masquerenaLinks.Add(card);
            if (previousLocation == (int)CardLocation.Grave)
            {
                if (link.IsActivateCode(Nunu) && card.IsCode(Nunu))
                    _immobile.Add(card);
                if (link.IsActivateCode(Nunu, NightSword) || link.IsActivateCode(Keurse) && !card.IsCode(Keurse))
                    _banishOnLeave.Add(card);
            }
            if (link.IsActivateCode(Prayers))
                _cannotAttack.Add(card);
        }

        public override void OnChainEnd()
        {
            ResetAction();
            _purificationTribute = null;
            _prayersTribute = false;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            ResetAction();
            _purificationTribute = null;
            _expected = null;
            _normalUsed = _prayersTribute = false;
            _charged = _summons = _specials = 0;
            _spentNegates.Clear();
            _spentKings.Clear();
            _stoppedKings.Clear();
            _spentHamon.Clear();
            _attempts.Clear();
            if (Duel.Turn <= 1)
            {
                _validated = _habakiriUsed = false;
                _banishOnLeave.Clear();
                _cannotAttack.Clear();
                _immobile.Clear();
                _masquerenaLinks.Clear();
            }
            _used = _habakiriUsed ? Use.Reveal : Use.None;
            base.OnNewTurn();
        }

        private Step Pending(int source)
        {
            if (_pending == null || _pending.First.Kind != ExecutorType.Activate || _pending.First.Source != source)
                return null;
            if (_link == 0)
                return _offered == source && Duel.SolvingChainIndex == 0 ? _pending.First : null;
            int current = Duel.SolvingChainIndex != 0 ? Duel.SolvingChainIndex : Duel.CurrentChain.Count;
            ChainInfo link = RouteLink();
            return current == _link && link != null && link.IsActivateCode(source)
                && !Duel.IsCurrentSolvingChainNegated() ? _pending.First : null;
        }

        private IList<ClientCard> PlannedSelection(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            Step m = Pending(source);
            if (m == null)
                return null;
            bool resolving = Duel.SolvingChainIndex != 0;
            var own = cards.Where(c => c.Controller == 0).Distinct().ToList();
            int amount = Math.Max(1, min);
            if (amount > max || own.Count < amount)
                return null;
            if (m.Batch != null && resolving && (source == SnakeRain && hint == HintMsg.ToGrave
                || source == Echidna && hint == HintMsg.AddToHand))
            {
                var batch = own.Where(c => c.Location == CardLocation.Deck && m.Batch.Contains(c.Id))
                    .GroupBy(c => c.Id).Select(g => g.First()).OrderBy(c => Array.IndexOf(m.Batch, c.Id)).Take(max).ToList();
                if (batch.Count >= amount)
                    return batch;
            }
            if (m.Tributes != null && (hint == HintMsg.Release || source == Daybreak && !resolving)
                && resolving == (source == Ritual || source == Habakiri || source == Purification))
            {
                var batch = new List<ClientCard>();
                foreach (Material t in m.Tributes)
                {
                    var c = own.FirstOrDefault(x => x.Id == t.Id && x.Location == t.From && !batch.Contains(x)
                        && (t.Zone < 0 || x.Sequence == t.Zone || source == Habakiri));
                    if (c != null) batch.Add(c);
                }
                if (batch.Count >= amount)
                {
                    if (source == Prayers) _prayersTribute = true;
                    return batch.Take(amount).ToList();
                }
            }
            if (amount != 1)
                return null;
            ClientCard result = null;
            if (!resolving && m.Pay != 0 && (m.PayFrom == CardLocation.Hand || m.PayFrom == CardLocation.Overlay
                || source == Lizardose && hint == HintMsg.Remove))
                result = own.FirstOrDefault(c => c.Id == m.Pay && c.Location == m.PayFrom);
            if (!resolving && source == Daybreak && hint == HintMsg.ToDeck)
                result = own.FirstOrDefault(c => c.Id == m.Target && c.Location == CardLocation.Removed);
            if (resolving && hint == HintMsg.ToGrave && m.Mill != 0)
                result = own.FirstOrDefault(c => c.Id == m.Mill && c.Location == CardLocation.Deck);
            if (resolving && hint == HintMsg.AddToHand && m.Add != 0)
                result = own.FirstOrDefault(c => c.Id == m.Add && c.Location == CardLocation.Deck);
            if ((resolving || source == Purification) && hint == HintMsg.SpSummon && m.Target != 0)
                result = own.FirstOrDefault(c => c.Id == m.Target && c.Location == m.TargetFrom);
            if (!resolving && source == Lizardose && hint == HintMsg.Target && cards.All(c => c.Controller == 0))
                result = own.FirstOrDefault(c => c.Id == m.Target && c.Location == CardLocation.MonsterZone && c.Sequence == m.Zone);
            return result == null ? null : new[] { result };
        }

        private bool Used(int id, CardLocation origin)
        {
            CardLocation attempts;
            return _attempts.TryGetValue(id, out attempts) && (attempts & origin) != 0;
        }

        private bool GraveLocked()
        {
            return Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                || Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true);
        }

        private bool CannotBanish()
        {
            return resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                || Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                || Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool CanSearch() { return DefaultCheckWhetherBotCanSearch(); }
        private bool CanMill() { return !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck); }
        private bool LimitSummons() { return Duel.Player == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC); }
        private int Tokens() { return Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Token)); }
        private int LevelFours() { return Bot.GetFaceupMonsters().Count(c => c.Level == 4 && !c.HasType(CardType.Token)); }
        private bool CanNormalFour()
        {
            return !_normalUsed && Bot.Hand.Any(c => c.IsCode(CardId.Zohah, CardId.Nauya, CardId.Aramasa, CardId.Saji, CardId.Kusanagi, CardId.NightSword, CardId.Nunu));
        }

        private bool NormalExtender()
        {
            return LevelFours() == 1 || Grave(CardId.Keurse) && Grave(CardId.Nauya) || Hand(CardId.Lily);
        }

        private bool MillLight()
        {
            if (Card.Location != CardLocation.Hand || !CanMill() || LimitSummons()) return false;
            bool tribute = Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.King, CardId.Token, CardId.Zohah, CardId.Saji, CardId.NightSword, CardId.Aramasa))
                || Grave(CardId.Nunu) || !_normalUsed && Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Saji, CardId.Zohah, CardId.Aramasa, CardId.NightSword, CardId.Kusanagi));
            return tribute && !Grave(CardId.Nauya) && (Grave(CardId.Keurse) || Bot.HasInDeck(CardId.Keurse));
        }

        private bool UseZohah()
        {
            if (ActivateDescription == Util.GetStringId(CardId.Zohah, 0) || Card.Location == CardLocation.MonsterZone)
                return CanSearch() && (Field(CardId.Aron) || !Hand(CardId.Nauya) && !Grave(CardId.Nauya));
            if (Hand(Nauya) && !Used(Nauya, CardLocation.Hand) || Used(Nauya, CardLocation.Hand)
                && (Grave(Keurse) || Field(Keurse)) && (Grave(Nauya) || Field(Nauya))) return false;
            return Card.Location == CardLocation.Grave && !_normalUsed && !LimitSummons()
                && Bot.Hand.Any(c => DiscardCost(c) < 5 || c.IsCode(CardId.Murakumo, CardId.Futsu))
                && (!CanNormalFour() || Hand(CardId.Keurse)) && (Grave(CardId.Nunu) || LevelFours() == 1 || Grave(CardId.Keurse));
        }

        private bool ReviveKeurse()
        {
            if (Card.Location != CardLocation.Grave || LimitSummons()) return false;
            if (!Grave(Nauya) && !Hand(Daybreak) && !Grave(Zohah))
                return _stoppedKings.Count > 0 && Capture(null).StoppedKing;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.King, CardId.Saji, CardId.Aramasa, CardId.Token, CardId.Nunu, CardId.Zohah, CardId.NightSword, CardId.Kusanagi));
        }

        private bool UseTokens()
        {
            // Chain to Nibiru while Keurse can still be tributed, preserving the GY send.
            bool nibiru = Respond() && Duel.GetCurrentChainCard().IsCode(_CardId.NibiruThePrimalBeing);
            return Card.Location != CardLocation.Grave && Duel.Player == 0 && (Duel.CurrentChain.Count == 0 || nibiru)
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !LimitSummons() && (Field(CardId.Keurse) || Field(CardId.Aron) && !Field(CardId.Futsu)
                    || Field(CardId.Murakumo) && !Used(CardId.Murakumo, CardLocation.Grave) && !Hand(CardId.Ritual) && CanSearch());
        }

        private bool NeedSerpent()
        {
            return LevelFours() == 1 && Field(CardId.Unicorn) && Tokens() == 0
                || !Hand(CardId.Habakiri) && !_habakiriUsed && (LevelFours() == 1 || Field(CardId.PrimalToken));
        }

        private bool MakeEchidna()
        {
            // Searching locks the Extra Deck to Reptiles. Use this bridge only
            // after losing the field or a King search, outside the token ladder.
            if (Field(CardId.Echidna) || _habakiriUsed || Hand(CardId.Habakiri) || !Searchable(CardId.Habakiri)
                || LimitSummons() || Enemy.GetFaceupMonsters().Count == 0 || Tokens() > 0) return false;
            bool recovery = KeurseAndZohah() && EchidnaAfterKeurse(Capture(null));
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => recovery || c.IsCode(CardId.PrimalToken, CardId.NightSword, CardId.Nunu, CardId.Nauya, CardId.Zohah, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.King))
                .FirstOrDefault(g => g.Any(c => c.HasRace(CardRace.Reptile)) && (recovery || g.Any(c => c.IsCode(CardId.PrimalToken, CardId.King))));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool UsePrayers()
        {
            if (Duel.Player == 1)
                return Enemy.GetMonsterCount() > 0 && (CanReviveRitual()
                    || Field(CardId.Murakumo) && CanSearch() && !Used(CardId.Murakumo, CardLocation.Grave));
            if (Duel.CurrentChain.Count != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Hand(CardId.Habakiri) && !_habakiriUsed) return false;
            return CanSearch() && Bot.HasInDeck(CardId.Habakiri, CardId.Murakumo, CardId.Aramasa, CardId.Saji, CardId.Futsu, CardId.Kusanagi)
                && (!_habakiriUsed || Hand(CardId.Habakiri) || !Field(CardId.Murakumo)) || CanReviveRitual();
        }

        private bool CanReviveRitual()
        {
            return CanPayPrayers(true);
        }

        private bool CanPayPrayers(bool requireRitual = false)
        {
            if (Bot.LifePoints <= 800 || LimitSummons())
                return false;
            // Recheck the resolved search, proper Ritual Summons, current
            // free zones and locks at the point where damage is optional.
            Position p = Capture(null);
            if (!requireRitual && Mikoto.Any(i => p.Hand.Contains(i) && p.CanSpecial(i, CardLocation.Hand)))
                return true;
            return Mitsurugi.Any(i => (!requireRitual || i == Futsu || i == Murakumo && p.Enemies > 0)
                && p.Grave.Contains(i) && p.CanSpecial(i, CardLocation.Grave));
        }

        private bool UsefulRitualInGrave()
        {
            return Bot.Graveyard.Any(c => c.IsCanRevive() && (c.IsCode(CardId.Futsu)
                || c.IsCode(CardId.Murakumo) && Enemy.GetMonsterCount() > 0));
        }

        private ClientCard PurificationRescue()
        {
            // The target prompt can precede MSG_CHAINING for Purification.
            // At resolution later links may have been added above it.
            var links = Duel.CurrentChainInfo;
            int i = Duel.SolvingChainIndex > 0 ? Duel.SolvingChainIndex - 1 : links.Count - 1;
            if (i < 0 || i >= links.Count)
                return null;
            if (links[i].ActivatePlayer == 0 && links[i].IsActivateCode(Purification))
                --i;
            if (i < 0 || Duel.NegatedChainIndexList.Contains(i + 1))
                return null;
            ChainInfo threat = links[i];
            if (threat.ActivatePlayer != 1 || threat.Targets.Count != 1 || threat.Targets[0].Controller != 0)
                return null;
            bool called = threat.IsActivateCode(CalledByTheGrave) && threat.ActivateLocation == CardLocation.SpellZone;
            ClientCard target = threat.Targets[0];
            if (target.IsCode(Aron) && (called || threat.IsActivateCode(Crow)))
                return target;
            if (!called || i == 0 || Duel.NegatedChainIndexList.Contains(i))
                return null;
            ChainInfo search = links[i - 1];
            if (search.ActivatePlayer != 0 || search.RelatedCard != target
                || !search.IsActivateCode(Murakumo) || search.ActivateLocation != CardLocation.Grave
                || search.ActivateDescription != Util.GetStringId(Murakumo, 2))
                return null;
            return target;
        }

        private bool CanReleaseHabakiri(ClientCard card)
        {
            return card.Controller == 0 && card.Location == CardLocation.MonsterZone && card.IsFaceup()
                && card.IsCode(Habakiri) && card.IsCanRevive() && (_used & Use.HabakiriReturn) == 0
                && !DefaultCheckWhetherCardIdIsNegated(Habakiri) && CanSearch()
                && Bot.HasInDeck(Ritual, Prayers, Purification, Futsu, Murakumo, Saji, Aramasa, Kusanagi);
        }

        private bool UsePurification()
        {
            if (Card.Location != CardLocation.Grave) return Respond();
            if (CannotBanish() || GraveLocked()) return false;
            // A revival above S:P can tribute one of its targets and put
            // the revived monster in the path of the pending wipe.
            for (int i = 1; i < Duel.CurrentChainInfo.Count; ++i)
            {
                ChainInfo answer = Duel.CurrentChainInfo[i];
                if (answer.ActivatePlayer == 0 && answer.IsActivateCode(Knight)
                    && answer.ActivateDescription == Util.GetStringId(Knight, 1) && KnightWipeAt(i - 1) != null)
                    return false;
            }
            bool spare = Bot.GetFaceupMonsters().Any(c => c.IsCode(King, Token, Saji, Aramasa, Zohah, NightSword));
            ClientCard rescue = Respond() ? PurificationRescue() : null;
            if (rescue != null && Bot.Graveyard.Contains(rescue) && rescue.IsCanRevive())
            {
                // Move the target before the banish resolves. The tribute
                // follows revival and can use the body that found Daybreak.
                bool tribute = rescue.IsCode(Aron) ? Field(Nauya) && Used(Nauya, CardLocation.MonsterZone)
                    : Bot.GetFaceupMonsters().Any(CanReleaseHabakiri);
                return (_used & Use.Trap) == 0 && (spare || tribute)
                    && Capture(null).CanSpecial(rescue.Id, CardLocation.Grave);
            }
            return spare && (UsefulRitualInGrave() || Grave(CardId.Aron) && Duel.Player == 1);
        }

        private bool UseMurakumo()
        {
            if (Card.Location != CardLocation.MonsterZone) return CanSearch();
            if (ActivateDescription == Util.GetStringId(CardId.Murakumo, 1)) return Respond();
            if (Duel.Player == 0 && Duel.Turn > 1 && Enemy.LifePoints > 0
                && (Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                    || Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.BattleStep))
            {
                // Prayers forbids direct damage from the revived monster.
                // Keep a public lethal defender unless clearing also wins.
                var attackers = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).ToList();
                var targets = Enemy.GetFaceupMonsters();
                if (attackers.Where(DirectAllowed).Sum(c => Math.Max(0, c.GetAttackPower())) < Enemy.LifePoints
                    && attackers.Any(c => !DirectAllowed(c) && LethalDefender(c, targets) != null))
                    return false;
            }
            return Enemy.GetMonsterCount() > 0 || ActivateDescription == -1 && Respond();
        }

        private bool ReviveAron()
        {
            if (Card.Location != CardLocation.Grave || LimitSummons()) return false;
            if (KeurseAndZohah() && (_used & Use.AronRevive) == 0 && !GraveLocked())
                return true;
            int reusable = Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Murakumo, CardId.Futsu)
                && !Used(c.Id, CardLocation.Grave) && CanSearch());
            int spare = Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.King, CardId.Token, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Zohah, CardId.NightSword));
            return reusable + spare >= 2 && (reusable > 0 || !Field(CardId.Murakumo) && !Field(CardId.Futsu));
        }

        private bool KeurseAndZohah()
        {
            return Bot.GetMonsterCount() == 2 && Field(Keurse) && Used(Keurse, CardLocation.MonsterZone)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(Zohah) && _banishOnLeave.Contains(c));
        }

        private bool SymmetricWipe(ChainInfo link)
        {
            return link.IsActivateCode(_CardId.DarkHole, _CardId.TorrentialTribute, _CardId.NibiruThePrimalBeing);
        }

        private ChainInfo KnightWipeAt(int index)
        {
            if (index < 0 || index >= Duel.CurrentChainInfo.Count || Duel.NegatedChainIndexList.Contains(index + 1))
                return null;
            ChainInfo link = Duel.CurrentChainInfo[index];
            if (link.ActivatePlayer != 1)
                return null;
            if (SymmetricWipe(link) || link.IsActivateCode(_CardId.Raigeki)
                || link.IsActivateCode(Murakumo) && link.ActivateDescription == Util.GetStringId(Murakumo, 0)
                || link.IsActivateCode(Raviel) && link.ActivateLocation == CardLocation.MonsterZone
                    && link.ActivateDescription == Util.GetStringId(Raviel, 1)
                || link.IsActivateCode(_CardId.LightningStorm) && link.HasAnnounce(Util.GetStringId(_CardId.LightningStorm, 0))
                    && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && CanReturnAtEnd(c)))
                return link;
            return null;
        }

        private static bool CanReturnAtEnd(ClientCard c)
        {
            return c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsFaceup() && !c.HasType(CardType.Token);
        }

        private bool UseMasquerena()
        {
            bool knight = Bot.HasInExtra(Knight) && Bot.GetFaceupMonsters().Any(c => c != Card && c.HasType(CardType.Effect));
            if (Duel.Player != 1 || !(knight || Bot.HasInExtra(Unicorn) && Bot.Hand.Count > 0 && Bot.GetMonsterCount() >= 2))
                return false;
            if (KnightWipeAt(Duel.CurrentChainInfo.Count - 1) != null || Duel.ChainTargets.Contains(Card))
                return true;

            // After Purification tributes Murakumo, S:P can join its search
            // on the next chain and remove Released before its grave search.
            var links = Duel.CurrentChainInfo;
            if (_purificationTribute != null && _purificationTribute.Location == CardLocation.Grave
                && links.Count == 2 && links[0].ActivatePlayer == 1 && links[0].IsActivateCode(Released)
                && links[0].ActivateLocation == CardLocation.SpellZone && knight && (_used & Use.NoDirect) == 0
                && !CannotBanish() && !GraveLocked() && CanSearch() && !Used(Murakumo, CardLocation.Grave)
                && !DefaultCheckWhetherCardIdIsNegated(Murakumo) && !DefaultCheckWhetherCardIdIsNegated(Knight)
                && Bot.HasInDeck(Ritual, Prayers, Purification, Futsu, Habakiri, Saji, Aramasa, Kusanagi))
                return true;

            // Otherwise keep the partner when only a departing Spell is present.
            return Enemy.GetMonsterCount() > 0 || Enemy.GetSpells().Any(c => !Duel.CurrentChain.Contains(c)
                || !c.IsSpell() || c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum));
        }

        private bool UseKnight()
        {
            if (CannotBanish())
                return false;
            if (ActivateDescription == Util.GetStringId(Knight, 1) || ActivateDescription == -1 && Respond())
            {
                if (!Respond())
                    return false;
                ChainInfo wipe = KnightWipeAt(Duel.CurrentChainInfo.Count - 1);
                if (wipe != null)
                {
                    if (Bot.GetFaceupMonsters().Count(CanReturnAtEnd) >= 2)
                        return true;
                    // Do not save an opposing attacker from its own Dark Hole.
                    if (SymmetricWipe(wipe))
                        return false;
                }
                return Enemy.GetFaceupMonsters().Count > 0;
            }
            // The on-summon banish also prevents every direct attack.
            if (Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null
                && Duel.MainPhase.CanBattlePhase && Enemy.GetMonsterCount() == 1
                && Bot.GetFaceupMonsters().Any(c => !c.Attacked && LethalDefender(c, Enemy.GetFaceupMonsters()) != null))
                return false;
            return Enemy.GetMonsterCount() > 0 || (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2)
                && (Enemy.GetSpellCount() > 0 || Enemy.Graveyard.Count > 0);
        }

        private ClientCard WipeAttacker(ChainInfo wipe, IList<ClientCard> cards, ClientCard second)
        {
            if (SymmetricWipe(wipe) || Duel.Player != 1 || Duel.Turn <= 1
                || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.BattleStart && Duel.Phase != DuelPhase.BattleStep)
                return null;

            // Estimate damage if S:P saves two allies. An attacker missing
            // from the second target list can still contribute to lethal.
            var attackers = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).ToList();
            ClientCard raviel = wipe.IsActivateCode(Raviel) ? wipe.RelatedCard : null;
            // Daybreak tokens are destroyed. A Link left under I:P's
            // protection gives Raviel no ATK and still blocks an attack.
            var blockers = Bot.GetFaceupMonsters().Where(c => c != _firstWipeTarget && c != second && _masquerenaLinks.Contains(c))
                .Select(c => Math.Max(0, c.Attack)).OrderBy(attack => attack).ToList();
            int exposed = Math.Max(0, Bot.GetMonsterCount() - 2 - blockers.Count);
            var power = attackers.Select(c => Math.Max(0, c.Attack) + (c == raviel ? 1000 * exposed : 0))
                .OrderByDescending(attack => attack).ToList();
            int damage = power.Select((attack, i) => Math.Max(0, attack - blockers.ElementAtOrDefault(i))).Sum();

            // Hamon triggers once per face-up copy, whether Raviel sends
            // several monsters to the grave or a protected Link falls in battle.
            if (raviel != null && Bot.GetMonsters().Any(c => c != _firstWipeTarget && c != second
                && !c.HasType(CardType.Token) && (!_masquerenaLinks.Contains(c) || power.Any(a => a > 0 && a >= c.Attack))
                && (!_banishOnLeave.Contains(c) || CannotBanish()) && !DefaultCheckWhetherBotWillBeBanished(c)))
                damage += 1000 * Enemy.GetFaceupMonsters().Count(c => c.IsCode(Hamon) && !c.IsDisabled() && !_spentHamon.Contains(c));
            if (damage < Bot.LifePoints)
                return null;

            // Saving only one ally exposes one more body. Removing the
            // activating Raviel also prevents its entire ATK gain.
            return attackers.Where(cards.Contains)
                .OrderByDescending(c => c.Attack + (c == raviel ? 1000 * (exposed + 1) : 0))
                .FirstOrDefault(c => c.Attack > 0 || c == raviel && exposed > 0);
        }

        private ClientCard KnightTarget(IList<ClientCard> cards)
        {
            // The server can report S:P's chain link before requesting
            // either target. Only inspect the opposing link it answered.
            int index = Duel.CurrentChainInfo.Count - 1;
            ChainInfo last = index >= 0 ? Duel.CurrentChainInfo[index] : null;
            bool chained = last != null && last.ActivatePlayer == 0 && last.IsActivateCode(Knight)
                && last.ActivateDescription == Util.GetStringId(Knight, 1);
            if (chained || _offered == Knight && (_offeredDesc == Util.GetStringId(Knight, 1) || _offeredDesc == -1 && Respond()))
            {
                ChainInfo wipe = KnightWipeAt(chained ? index - 1 : index);
                if (wipe == null)
                {
                    // A temporary banish must not make our earlier permanent
                    // banish lose its target when another enemy is offered.
                    for (int i = 0; i < index; ++i)
                    {
                        ChainInfo pending = Duel.CurrentChainInfo[i];
                        if (pending.ActivatePlayer != 0 || !pending.IsActivateCode(Knight)
                            || pending.ActivateDescription != Util.GetStringId(Knight, 0)
                            || Duel.NegatedChainIndexList.Contains(i + 1) || !cards.Any(pending.Targets.Contains)) continue;
                        var other = Threat(cards.Where(c => !pending.Targets.Contains(c)).ToList(), 1, 1);
                        if (other != null) return other[0];
                    }
                    return null;
                }
                // The second list excludes the first target. Keep a Mikoto
                // for its next tribute or destruction replacement if possible.
                bool attackOnly = wipe.IsActivateCode(_CardId.LightningStorm);
                bool tribute = wipe.IsActivateCode(_CardId.NibiruThePrimalBeing);
                ClientCard ally = cards.Where(CanReturnAtEnd).OrderByDescending(c => !attackOnly || c.IsAttack())
                    .ThenByDescending(c => tribute || !_masquerenaLinks.Contains(c))
                    .ThenByDescending(c => c.IsCode(Murakumo)).ThenByDescending(c => c.IsCode(Futsu))
                    .ThenByDescending(c => c.IsCode(Bao, Aron)).ThenByDescending(c => c.IsCode(Mikoto))
                    .ThenByDescending(c => c.IsCode(Knight)).ThenByDescending(c => c.Attack).FirstOrDefault();
                if (_firstWipeTarget == null && cards.All(c => c.Controller == 0))
                {
                    _firstWipeTarget = ally;
                    return ally;
                }
                return WipeAttacker(wipe, cards, ally) ?? ally;
            }
            return null;
        }

        private bool NeedsLevelFour()
        {
            return LevelFours() == 1 && Bot.HasInExtra(CardId.King) && CanSearch()
                && Bot.Graveyard.Any(c => c.IsCode(CardId.Nunu, CardId.Zohah, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
        }

        private bool UseBao()
        {
            if (Duel.Phase == DuelPhase.Standby) return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 5;
            if (Bot.Hand.Count == 0) return false;
            return Duel.Player == 0 ? Duel.CurrentChain.Count == 0 && (NeedsLevelFour() || EnemyBoard() || UsefulRitualInGrave())
                : EnemyBoard() && (Respond() || Enemy.GetMonsterCount() > 0);
        }

        // The token ladder has exactly one useful material pair at each step.
        private bool Link(int rating, int result, params int[] ids)
        {
            if (LimitSummons() || Field(result)) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), rating, ids.Length, ids.Length,
                c => c.IsCode(ids)).FirstOrDefault(g => ids.All(id => g.Any(c => c.IsCode(id))));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool MakeMasquerena()
        {
            if (Field(CardId.Masquerena) || !Bot.HasInExtra(CardId.Knight) || LimitSummons()) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(CardId.King, CardId.Token, CardId.NightSword, CardId.Zohah, CardId.Nunu, CardId.Nauya, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Keurse, CardId.Aron))
                .Where(g => Bot.GetFaceupMonsters().Any(c => !g.Contains(c) && c.HasType(CardType.Effect)))
                .OrderBy(g => g.Sum(c => c.Attack)).FirstOrDefault();
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool BreakBoard()
        {
            if (Field(CardId.Knight) || !EnemyBoard() || LimitSummons()
                || Enemy.GetMonsterCount() == 0 && Duel.Phase != DuelPhase.Main2) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasType(CardType.Effect) && c.IsCode(CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword, CardId.Zohah, CardId.Nunu, CardId.Nauya, CardId.Lizardose))
                .FirstOrDefault(g => g.Any(c => c.IsCode(CardId.King, CardId.Lizardose)));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        // Explicit prompt ownership. During resolution RouteExecutor uses the immutable
        // link even if a later effect moved a card or changed its controller.
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_offered != 0 && Duel.GetCurrentSolvingChainInfo() == null && !AI.HaveSelectedCards())
                return SelectRoute(_offered, cards, min, max, hint, cancelable);
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || min > max || max == 0) return null;
            if (min == 0 && cancelable && (hint == HintMsg.Release || hint == HintMsg.LinkMaterial))
                return new List<ClientCard>();

            // Purification selects its target at activation. A later banish
            // cancels the revival and its release, including a planned one.
            if (source == Purification && Duel.SolvingChainIndex > 0)
            {
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                if (hint == HintMsg.SpSummon || Duel.IsCurrentSolvingChainNegated()
                    || hint == HintMsg.Release && resolving != null && resolving.Targets.Count > 0
                    && resolving.Targets[0].Location != CardLocation.MonsterZone)
                    return null;
            }

            var selected = PlannedSelection(source, cards, min, max, hint);
            if (selected != null) return selected;
            if ((source == CardId.SnakeRain || source == CardId.Zohah || source == CardId.Unicorn || source == CardId.Bao)
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
            {
                var payments = cards.Distinct().OrderBy(DiscardCost);
                if (source == Bao && Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                    && KeepNauyaForDaybreak(Capture(null)))
                    payments = payments.ThenByDescending(c => c.IsCode(Aramasa));
                return payments.Take(min).ToList();
            }

            switch (source)
            {
                case CardId.Nunu:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.Zohah) || Hand(CardId.Zohah) ? CardId.Nauya : CardId.Zohah, CardId.Nauya, CardId.Zohah, CardId.Saji);
                    break;
                case CardId.Zohah:
                    if (hint == HintMsg.AddToHand && KeurseAndZohah() && CanLoadAron(Capture(null)))
                        return Prefer(cards, min, max, Aron, Nauya, Nunu, Keurse);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Nauya, CardId.Nunu, CardId.Keurse, CardId.Aron);
                    break;
                case CardId.Nauya:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.Keurse) ? CardId.Nunu : CardId.Keurse, CardId.Nunu, CardId.Aron);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, Field(CardId.Keurse) && !Hand(CardId.Daybreak) && (_normalUsed || !Bot.Banished.Any(c => c.IsCode(Nunu)) || !Bot.HasInDeck(NightSword)) || Hand(CardId.Lily) ? CardId.Daybreak : CardId.Lily, CardId.Lily, CardId.Daybreak);
                    break;
                case CardId.SnakeRain:
                    if (hint == HintMsg.ToGrave) return SnakeRainTargets(cards, min, max);
                    break;
                case CardId.Lily:
                    if (hint == HintMsg.ToGrave)
                    {
                        // The newly sent name counts toward the five-name revival threshold.
                        if (Bot.Graveyard.Where(c => c.HasRace(CardRace.Reptile)).Select(c => c.CurrentCode).Distinct().Count() == 4)
                        {
                            IList<ClientCard> fifth = Prefer(cards.Where(c => !Grave(c.Id)).ToList(), min, max,
                                CardId.NightSword, CardId.Aramasa, CardId.Saji, CardId.Keurse, CardId.Aron, CardId.Nunu, CardId.Nauya, CardId.Zohah, CardId.Kusanagi);
                            if (fifth != null) return fifth;
                        }
                        if (Grave(CardId.Nauya) && !Grave(CardId.Keurse) && !Field(CardId.Keurse) && Bot.GetMonsterCount() > 0)
                            return Prefer(cards, min, max, CardId.Keurse, CardId.NightSword, CardId.Nunu);
                        if (!Grave(CardId.Nunu) && !Used(CardId.Nunu, CardLocation.Grave)
                            && (Bot.GetMonsterCount() == 0 || Field(CardId.Nauya) || Field(CardId.Keurse) || Field(CardId.Zohah)))
                            return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Nauya);
                        return Prefer(cards, min, max, CardId.NightSword, CardId.Aramasa, CardId.Saji, CardId.Aron, CardId.Nauya);
                    }
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, !_habakiriUsed ? CardId.Aramasa : CardId.Saji,
                            CardId.Keurse, CardId.Nauya, CardId.Aron, CardId.Nunu, CardId.Zohah);
                    break;
                case CardId.King:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, KingSearch(), CardId.Aron, CardId.Aramasa, CardId.Nauya, CardId.Nunu, CardId.Habakiri);
                    if (cards.All(c => c.Location == CardLocation.Overlay))
                        return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Nauya);
                    break;
                case CardId.Keurse:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Nauya, CardId.Zohah, CardId.Nunu);
                    return Prefer(cards, min, max, CardId.King, CardId.Token, CardId.Saji, CardId.Aramasa, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Kusanagi);
                case CardId.Daybreak:
                    if (hint == HintMsg.ToDeck) return Prefer(cards, min, max, CardId.NightSword, CardId.Kusanagi, CardId.Nunu, CardId.Zohah, CardId.Saji, CardId.Nauya);
                    if (hint == HintMsg.ToGrave)
                    {
                        if (Field(CardId.Unicorn) && Field(CardId.Nauya) && !Used(CardId.Nunu, CardLocation.Grave))
                            return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Aron);
                        return Prefer(cards, min, max, NeedSerpent() ? CardId.NightSword : CardId.Aron, CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Saji);
                    }
                    return Prefer(cards, min, max, CardId.Keurse, CardId.Aron, CardId.Murakumo, CardId.NightSword, CardId.Nunu);
                case CardId.Aron:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _habakiriUsed ? CardId.Nauya : CardId.Habakiri, CardId.Nunu, CardId.Saji, CardId.Aramasa);
                    if (hint == HintMsg.Release && KeurseAndZohah())
                        return Prefer(cards, min, max, Zohah, Keurse);
                    return Prefer(cards, min, max, !Used(CardId.Futsu, CardLocation.Grave) ? CardId.Futsu : CardId.Zohah,
                        !Used(CardId.Murakumo, CardLocation.Grave) ? CardId.Murakumo : CardId.Zohah, CardId.Zohah, CardId.Token, CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword);
                case CardId.Echidna:
                    if (hint == HintMsg.Faceup) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.Habakiri, CardId.Aron, CardId.Murakumo, CardId.Nauya, CardId.Aramasa, CardId.Saji);
                    break;
                case CardId.Lizardose:
                    if (hint == HintMsg.Remove)
                    {
                        var costs = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Grave).ToList();
                        int preferred = (_used & (Use.Recycle | Use.Night)) == 0 && Grave(Daybreak) && CanMill() ? NightSword : Nunu;
                        if (costs.Any(c => c.IsCode(Keurse)) && SpendKeurseForBao(Capture(null)))
                            preferred = Keurse;
                        return Prefer(costs, min, max, preferred, Nunu, Zohah, NightSword, Saji, Aramasa, Kusanagi, Nauya, Keurse);
                    }
                    if (hint == HintMsg.Target)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Token, CardId.Nauya, CardId.Lizardose);
                    break;
                case CardId.Unicorn:
                    if (hint == HintMsg.ToDeck) return Threat(cards, min, max);
                    break;
                case CardId.Bao:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 0 && NeedsLevelFour())
                            return Prefer(cards, min, max, CardId.Nunu, CardId.Zohah, CardId.Nauya, CardId.Aramasa, CardId.Saji, CardId.Kusanagi);
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aron, CardId.Keurse, CardId.Saji, CardId.Aramasa, CardId.Kusanagi);
                    }
                    break;
                case CardId.Masquerena:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Knight, CardId.Unicorn);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, CardId.Masquerena, CardId.King, CardId.Zohah, CardId.Saji, CardId.Aramasa, CardId.NightSword,
                            CardId.Nunu, CardId.Nauya, CardId.Keurse, CardId.Lizardose, CardId.Aron, CardId.Futsu, CardId.Murakumo, CardId.Bao);
                    break;
                case CardId.Knight:
                    if (hint == HintMsg.Remove)
                    {
                        ClientCard save = min == 1 && max == 1 ? KnightTarget(cards) : null;
                        if (save != null) return new[] { save };
                        if (min == 1 && cards.All(c => c.Controller == 0))
                        {
                            ClientCard threatened = cards.FirstOrDefault(c => Duel.ChainTargets.Contains(c));
                            if (threatened != null) return new[] { threatened };
                        }
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Knight, CardId.King, CardId.Aramasa, CardId.Saji);
                    }
                    break;
                case CardId.Habakiri:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Saji, CardId.Aramasa, CardId.Kusanagi);
                    if (hint == HintMsg.Release)
                    {
                        if ((_used & Use.ReptileExtra) != 0 && cards.Any(c => c.Controller == 0 && c.IsCode(Saji))
                            && cards.Any(c => c.Controller == 0 && c.IsCode(Echidna)) && KeepSajiAfterEchidna(Capture(null)))
                            return Prefer(cards, min, max, Echidna, Saji);
                        return Prefer(cards, min, max, CardId.Saji, CardId.Token, CardId.King, CardId.Aramasa, CardId.Kusanagi);
                    }
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Ritual) ? CardId.Ritual : !Hand(CardId.Murakumo) ? CardId.Murakumo : CardId.Purification,
                            CardId.Prayers, CardId.Ritual, CardId.Purification, CardId.Futsu);
                    break;
                case CardId.Saji:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Prayers) && !PrayersUsed() ? CardId.Prayers : !Hand(CardId.Ritual)
                            ? CardId.Ritual : CardId.Purification, CardId.Prayers, CardId.Ritual, CardId.Purification);
                    break;
                case CardId.Aramasa:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !_habakiriUsed && !Hand(CardId.Habakiri) ? CardId.Habakiri :
                            !Hand(CardId.Murakumo) && !Field(CardId.Murakumo) ? CardId.Murakumo : CardId.Futsu, CardId.Murakumo, CardId.Saji, CardId.Kusanagi);
                    break;
                case CardId.Kusanagi:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Ritual, CardId.Prayers, CardId.Purification, CardId.Murakumo, CardId.Futsu);
                    break;
                case CardId.Prayers:
                    if (hint == HintMsg.Release)
                    {
                        _prayersTribute = true;
                        return Prefer(cards, min, max, Duel.Player == 1 ? CardId.Murakumo : CardId.Habakiri, CardId.Keurse,
                            CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Zohah, CardId.Kusanagi, CardId.Token, CardId.Murakumo, CardId.Futsu, CardId.Aramasa, CardId.Saji);
                    }
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, PrayersSearch(), CardId.Murakumo, CardId.Aramasa, CardId.Saji, CardId.Futsu);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aramasa, CardId.Saji, CardId.Kusanagi);
                    break;
                case CardId.Ritual:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(CardId.Murakumo) || Grave(CardId.Murakumo) ? CardId.Futsu : CardId.Murakumo,
                            CardId.Murakumo, CardId.Futsu, CardId.Habakiri);
                    if (hint == HintMsg.Release)
                    {
                        // SelectSubGroup asks one material at a time. Only the hand-summon
                        // mode offers deck tributes. Kusanagi recovers the spell for mode two.
                        if (cards.Any(c => c.Location == CardLocation.Deck))
                        {
                            bool sajiLive = CanSearch() && !Used(CardId.Saji, CardLocation.MonsterZone | CardLocation.Grave);
                            return Prefer(cards, min, max, CardId.Kusanagi, sajiLive ? CardId.Saji : CardId.NightSword, CardId.NightSword,
                                CardId.Saji, CardId.Nunu, CardId.Aramasa, CardId.Nauya, CardId.Aron);
                        }
                        return Prefer(cards, min, max, CardId.Aron, CardId.Murakumo, CardId.Habakiri, CardId.Keurse, CardId.Futsu, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.NightSword);
                    }
                    break;
                case CardId.Futsu:
                case CardId.Murakumo:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Prayers) && !Bot.HasInSpellZone(CardId.Prayers) ? CardId.Prayers :
                            CardId.Purification, CardId.Purification, CardId.Ritual, CardId.Prayers, CardId.Saji);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Aron, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Keurse, CardId.Nauya);
                    break;
                case CardId.Purification:
                    ClientCard rescue = PurificationRescue();
                    if (rescue != null && min == 1 && max == 1)
                    {
                        if (hint == HintMsg.SpSummon)
                            return rescue.Location == CardLocation.Grave && cards.Contains(rescue) ? new[] { rescue } : null;
                        if (hint == HintMsg.Release && Duel.SolvingChainIndex > 0)
                        {
                            if (Duel.IsCurrentSolvingChainNegated() || rescue.Location != CardLocation.MonsterZone)
                                return null;
                            if (rescue.IsCode(Aron) && Used(Nauya, CardLocation.MonsterZone))
                                return Prefer(cards, min, max, Nauya, Token, King, Saji, Aramasa, NightSword, Habakiri, Futsu);
                            if (rescue.IsCode(Murakumo))
                            {
                                ClientCard partner = cards.FirstOrDefault(CanReleaseHabakiri);
                                if (partner != null) return new[] { partner };
                            }
                        }
                    }
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aron, CardId.Keurse, CardId.Saji);
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, CardId.Token, CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword, CardId.Murakumo, CardId.Futsu, CardId.Habakiri, CardId.Keurse, CardId.Aron);
                    break;
            }
            return null;
        }

        private int KingSearch()
        {
            if (Field(Keurse) && !_normalUsed && Bot.HasInDeck(Saji) && (_used & Use.FindRitual) == 0) return Saji;
            if (Field(Murakumo) && Hand(Ritual) && Bot.HasInDeck(Aron) && Used(Nauya, CardLocation.MonsterZone))
                return Aron;
            if (!Used(CardId.Nauya, CardLocation.MonsterZone) && !Used(CardId.Nauya, CardLocation.Hand)
                && !Hand(CardId.Nauya) && !Grave(CardId.Nauya) && !Grave(CardId.Keurse) && Bot.HasInDeck(CardId.Keurse) && Bot.HasInDeck(CardId.Nauya))
                return CardId.Nauya;
            if (!_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Habakiri;
            if (!_normalUsed && Grave(CardId.Ritual) && !Hand(CardId.Ritual) && !Hand(CardId.Kusanagi)
                && !Used(CardId.Kusanagi, CardLocation.Grave | CardLocation.MonsterZone) && Bot.HasInDeck(CardId.Kusanagi)) return CardId.Kusanagi;
            if (!Hand(CardId.Aron) && !Grave(CardId.Aron) && !Field(CardId.Aron)) return CardId.Aron;
            return !Hand(CardId.Murakumo) && !Field(CardId.Murakumo) ? CardId.Murakumo : CardId.Aramasa;
        }

        private bool PrayersUsed()
        {
            return Used(CardId.Prayers, CardLocation.Hand) || Used(CardId.Prayers, CardLocation.SpellZone);
        }

        private int PrayersSearch()
        {
            if (_prayersTribute && Field(CardId.Saji) && !_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Aramasa;
            if (!_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Habakiri;
            if (_habakiriUsed && _prayersTribute && !Hand(Murakumo) && Bot.HasInDeck(Murakumo)
                && Bot.GetFaceupMonsters().Any(c => c.IsDisabled()))
                return Murakumo;
            if (!LimitSummons() && Bot.LifePoints > 800 && !Hand(CardId.Aramasa) && !Field(CardId.Aramasa)
                && !Used(CardId.Aramasa, CardLocation.MonsterZone) && !Used(CardId.Aramasa, CardLocation.Grave)) return CardId.Aramasa;
            return Hand(CardId.Murakumo) || Field(CardId.Murakumo) ? CardId.Futsu : CardId.Murakumo;
        }

        private int DiscardCost(ClientCard card)
        {
            if (card.IsCode(CardId.Keurse, CardId.Aron)) return 0;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1 || card.IsCode(CardId.Habakiri) && _habakiriUsed && !Hand(CardId.Prayers)) return 1;
            if (card.IsCode(CardId.NightSword, CardId.Purification, CardId.Zohah)) return 2;
            if (card.IsCode(CardId.Habakiri, CardId.Ritual, CardId.Prayers, CardId.Murakumo, CardId.Futsu)) return 5;
            if (card.IsCode(CardId.Nunu, CardId.Nauya, CardId.Lily, CardId.Daybreak, CardId.Aramasa, CardId.Saji, _CardId.CalledByTheGrave)) return 4;
            return 3;
        }

        private IList<ClientCard> SnakeRainTargets(IList<ClientCard> cards, int min, int max)
        {
            // The first push is Nunu + Zohah. Sending Nauya and Keurse together
            // leaves the second push available even if King is negated.
            int[] priority = { CardId.Nunu, CardId.Nauya, CardId.Keurse, !EnemyBoard() && !CanNormalFour() && !_normalUsed && Bot.Hand.Count > 0 ?
                CardId.Zohah : CardId.NightSword, CardId.NightSword, CardId.Zohah, CardId.Aron, CardId.Saji, CardId.Aramasa };
            List<ClientCard> own = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck).Distinct().ToList();
            if (own.Count < min || min > max) return null;
            var picks = new List<ClientCard>();
            foreach (int id in priority.Distinct())
            {
                if (Grave(id) || Field(id)) continue;
                ClientCard target = own.FirstOrDefault(c => c.IsCode(id));
                if (target != null) picks.Add(target);
            }
            return picks.Concat(own).Distinct().Take(min).ToList();
        }

        public override bool OnSelectYesNo(int desc)
        {
            // The fourth prompt follows successful damage. Lua offers
            // it only with an open zone and an eligible summon.
            if (desc == Util.GetStringId(Prayers, 4))
                return Bot.LifePoints > 0;
            Step prayers = Pending(Prayers);
            if (prayers != null)
            {
                if (desc == Util.GetStringId(Prayers, 1)) return prayers.Tributes != null;
                if (desc == Util.GetStringId(Prayers, 2)) return prayers.Add != 0 && CanSearch() || !CanPayPrayers();
                if (desc == Util.GetStringId(Prayers, 3))
                    return prayers.Target != 0 && CanPayPrayers();
            }
            Step day = Pending(Daybreak);
            if (desc == 210 && day != null && day.Tokens > 0 && _tokenCount++ >= day.Tokens)
                return false;
            if (desc == Util.GetStringId(CardId.Prayers, 1))
                return Hand(CardId.Habakiri) && _habakiriUsed || Duel.Player == 1 && Field(CardId.Murakumo) && CanSearch()
                    || Duel.Player == 0 && Field(CardId.Saji) && !_habakiriUsed && Bot.LifePoints > 800 && !LimitSummons()
                        && Searchable(CardId.Aramasa) && Bot.Hand.Any(c => c.IsCode(CardId.Keurse, CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Zohah, CardId.Kusanagi));
            // Without a tribute the search and revival are mutually exclusive.
            if (desc == Util.GetStringId(CardId.Prayers, 2))
                return !CanPayPrayers() || CanSearch() && (_prayersTribute || !CanReviveRitual());
            if (desc == Util.GetStringId(CardId.Prayers, 3))
                return CanPayPrayers();
            if (desc == Util.GetStringId(CardId.Daybreak, 2)) return CanMill();
            if (desc == Util.GetStringId(CardId.Lily, 0) || desc == Util.GetStringId(CardId.Murakumo, 4)
                || desc == Util.GetStringId(CardId.Futsu, 2) || desc == Util.GetStringId(CardId.Habakiri, 3)) return !LimitSummons();
            if (desc == Util.GetStringId(CardId.Unicorn, 1)) return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (desc == 210 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Daybreak))
                return !LimitSummons() && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 1
                    && c.IsActivateCode(_CardId.NibiruThePrimalBeing));
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            Step m = Pending(Ritual) ?? Pending(Bao);
            if (m != null && m.Option != 0)
            {
                int preferred = Util.GetStringId(m.Source, m.Option);
                if (options.Contains(preferred)) return options.IndexOf(preferred);
            }
            int ritual = Util.GetStringId(CardId.Ritual, Field(CardId.Murakumo) && Bot.HasInDeck(CardId.Futsu) ? 1 : 2);
            if (options.Contains(ritual)) return options.IndexOf(ritual);
            bool revive = !CannotBanish() && !GraveLocked() && (Duel.Player == 0 && NeedsLevelFour() || UsefulRitualInGrave()
                && (Enemy.GetMonsterCount() >= 2 || !EnemyBoard()));
            int bao = Util.GetStringId(CardId.Bao, revive ? 3 : 2);
            if (options.Contains(bao)) return options.IndexOf(bao);
            return base.OnSelectOption(options);
        }

        private bool DirectAllowed(ClientCard c)
        {
            return c != null && (_used & Use.NoDirect) == 0 && !_cannotAttack.Contains(c);
        }

        public override bool OnSelectBattleReplay()
        {
            ClientCard attacker = Bot.BattlingMonster;
            if (attacker == null || attacker.Attack <= 0 || !DirectAllowed(attacker) && Enemy.GetMonsterCount() == 0)
                return false;
            return base.OnSelectBattleReplay();
        }

        public override bool OnSelectBattleDirectAttack(ClientCard attacker, bool preselectedAnswer)
        {
            return DirectAllowed(attacker) && preselectedAnswer;
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // Use the body that cannot attack directly to clear a blocker,
            // preserving unrestricted damage for the remaining attackers.
            return attackers.Where(c => _cannotAttack.Contains(c) && defenders.Any(d => d.IsFaceup()
                && c.Attack > GetBattleTargetPower(d))).OrderBy(c => c.Attack).FirstOrDefault();
        }

        private bool WinsBattle(ClientCard attacker, ClientCard defender, int damage)
        {
            if (attacker == null || defender == null || attacker.Controller != 0 || defender.Controller != 1
                || attacker.Location != CardLocation.MonsterZone || defender.Location != CardLocation.MonsterZone
                || !attacker.IsFaceup() || !attacker.IsAttack()
                || !defender.IsFaceup() || damage > 0 && !defender.IsAttack())
                return false;
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = GetBattleTargetPower(defender);
            return OnPreBattleBetween(attacker, defender)
                && (damage > 0 ? attacker.RealPower - defender.RealPower >= damage
                    : attacker.RealPower > defender.RealPower || attacker.IsLastAttacker
                        && defender.IsAttack() && attacker.RealPower == defender.RealPower);
        }

        private ClientCard LethalDefender(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (Enemy.LifePoints <= 0)
                return null;
            return defenders.Where(c => c != null && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.Attack).FirstOrDefault(c => WinsBattle(attacker, c, Enemy.LifePoints));
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            var lethal = LethalDefender(attacker, defenders);
            return lethal != null ? AI.Attack(attacker, lethal) : base.OnSelectAttackTarget(attacker, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            // The declaration did not specify this attacker's legal defenders.
            // Recompute damage after the server narrows or changes the offer.
            var lethal = LethalDefender(attacker, legalTargets);
            if (lethal != null)
                return new List<ClientCard> { lethal };
            if (preferred != null && legalTargets.Contains(preferred) && WinsBattle(attacker, preferred, 0))
                return null;
            if (legalTargets.Any(c => !c.IsFaceup()))
                return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
            var alternate = legalTargets.Where(c => c.IsFaceup()).OrderByDescending(c => GetBattleTargetPower(c))
                .FirstOrDefault(c => WinsBattle(attacker, c, 0));
            if (alternate != null)
                return new List<ClientCard> { alternate };
            return cancelable ? new List<ClientCard>() : null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if ((_used & Use.NoDirect) == 0)
            {
                var lethal = attackers.Where(c => c.CanDirectAttack && !c.Attacked && c.Attack >= Enemy.LifePoints
                    && Enemy.LifePoints > 0 && !_cannotAttack.Contains(c)).OrderByDescending(c => c.Attack).FirstOrDefault();
                if (lethal != null) return AI.Attack(lethal, null);
            }
            foreach (var attacker in attackers.Where(c => !c.Attacked))
            {
                var target = LethalDefender(attacker, defenders);
                if (target != null)
                    return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available & 31;
                foreach (int i in infiniteImpermanenceNegatedColumns)
                    if (i >= 0 && i < 5) safe &= ~(1 << i);
                if (safe != 0) return safe;
            }
            // Keep the Extra Monster Zone free for the Spider -> Lizardose ladder.
            if (cardId == CardId.King && player == 0 && location == CardLocation.MonsterZone)
            {
                foreach (int zone in new[] { 4, 1, 16, 2, 8 })
                    if ((available & zone) != 0) return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
