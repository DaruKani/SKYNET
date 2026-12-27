using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using YGOSharp.OCGWrapper;
using static WindBot.Game.AI.Decks.VampireExecutor.CardId;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Vampire", "AI_Vampire")]
    public sealed class VampireExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Ghost = 90299015; // Vampire Ghost
            public const int Familiar = 34250214; // Vampire Familiar
            public const int Retainer = 70645913; // Vampire Retainer
            public const int Grace = 40607210; // Vampire Grace
            public const int Shadow = 14212201; // Shadow Vampire
            public const int Scarlet = 79523365; // Vampire Scarlet Scourge
            public const int Voivode = 4918855; // Vampire Voivode
            public const int Fraulein = 6039967; // Vampire Fraulein
            public const int Doomking = 39185163; // Doomking Balerdroch
            public const int Banshee = 66570171; // Necroworld Banshee
            public const int UniZombie = 49959355; // Uni-Zombie
            public const int Mezuki = 92826944; // Mezuki
            public const int Bloom = 92964816; // Glow-Up Bloom
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Domain = 5795882; // Vampire's Domain
            public const int Desire = 69700783; // Vampire's Desire
            public const int World = 4064256; // Zombie World
            public const int Burial = 81439173; // Foolish Burial
            public const int OneForOne = 2295440; // One for One
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Domination = 68688135; // Vampire Domination

            // Extra Deck
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int Sucker = 37129797; // Vampire Sucker
            public const int YukiOnna = 2645637; // Yuki-Onna, the Absolute Zero Mayakashi
            public const int ZombieVampire = 73082255; // The Zombie Vampire
            public const int Sheridan = 32302078; // Dhampir Vampire Sheridan
            public const int Beatrice = 27552504; // Beatrice, Lady of the Eternal
        }

        private bool _familiarRevived;
        private bool _retainerRevived;
        private bool _ghostSummonUsed;
        private bool _usedNegate;
        private bool _usedBanish;

        public VampireExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnDisconnected;
            AddExecutor(ExecutorType.Activate, CardId.Voivode, VoivodeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Doomking, DoomkingEffect);
            AddExecutor(ExecutorType.Activate, CardId.Domination, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.YukiOnna, () => Ready()
                && Enemy.GetFaceupMonsters().Any(c => c.Attack > 0));
            AddExecutor(ExecutorType.Activate, CardId.Fraulein, FrauleinEffect);
            AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, () => Ready() && (Card.Location == CardLocation.Grave
                ? Field(CardId.Bloom) : Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack > 0));
            AddExecutor(ExecutorType.Activate, CardId.Sheridan, () => Ready()
                && (EnemyBoard() || ActivateDescription == Util.GetStringId(CardId.Sheridan, 1)));
            AddExecutor(ExecutorType.Activate, CardId.ZombieVampire, () => Ready() && Bot.Deck.Count > 4);
            AddExecutor(ExecutorType.Activate, CardId.Beatrice, () => Ready() && CanMill() && MillTarget() != 0);

            AddExecutor(ExecutorType.Activate, CardId.World, () => TryPlan(() => !WorldActive() && Ready()));
            AddExecutor(ExecutorType.Activate, CardId.Banshee, () => TryPlan(BansheeEffect));
            AddExecutor(ExecutorType.Activate, CardId.Bloom, () => Ready() && (WorldActive() || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Domain, () => TryPlan(DomainEffect));
            AddExecutor(ExecutorType.Activate, CardId.Ghost, () => TryPlan(GhostEffect));
            AddExecutor(ExecutorType.Activate, CardId.Shadow, () => Ready() && (Live(CardId.Scarlet) || Live(CardId.Voivode) || Live(CardId.Familiar)));
            // Avoid giving the opponent a free mill unless they are about to deck out.
            AddExecutor(ExecutorType.Activate, CardId.Grace, () => Ready() && (Card.Location == CardLocation.Grave
                ? Bot.LifePoints > 2500 && Bot.GetMonstersInMainZone().Count < 5 : Enemy.Deck.Count == 1));
            AddExecutor(ExecutorType.Activate, CardId.Scarlet, ScarletEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sucker, SuckerEffect);

            // Retainer first: it can trade the searched Grace for Desire.
            // Familiar then trades Ghost for the tribute summon of Shadow.
            AddExecutor(ExecutorType.Activate, CardId.Retainer, () => TryPlan(ServantEffect));
            AddExecutor(ExecutorType.Activate, CardId.Desire, () => TryPlan(DesireEffect));
            AddExecutor(ExecutorType.Activate, CardId.Familiar, () => TryPlan(ServantEffect));
            AddExecutor(ExecutorType.Summon, CardId.Ghost, () => TryPlan(() => DefaultCheckWhetherBotCanSearch()
                && (Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e)) || Field(CardId.Domain))));
            AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, () => TryPlan(LinkOne));
            AddExecutor(ExecutorType.Summon, CardId.Familiar, () => TryPlan(() => Field(CardId.Domain) && !_familiarRevived));
            AddExecutor(ExecutorType.Activate, CardId.OneForOne, () => TryPlan(() => Ready() && (Live(CardId.Familiar) || Live(CardId.Bloom))
                && Bot.Hand.Any(c => c.IsMonster() && !c.IsCode(CardId.Ghost))));
            AddExecutor(ExecutorType.Summon, CardId.UniZombie, () => TryPlan(() => true));
            AddExecutor(ExecutorType.Activate, CardId.UniZombie, () => TryPlan(UniEffect));
            AddExecutor(ExecutorType.Activate, CardId.Burial, () => TryPlan(() => Ready() && CanMill() && MillTarget() != 0));

            AddExecutor(ExecutorType.Summon, CardId.Voivode, () => TryPlan(() => EnemyTributes() > 0 || CheapBodies() >= 2));
            AddExecutor(ExecutorType.Summon, CardId.Shadow, () => TryPlan(() => CheapBodies() > 0 || EnemyTributes() > 0));
            AddExecutor(ExecutorType.Summon, CardId.Scarlet, () => TryPlan(() => Bot.LifePoints > 1000 && HasScarletTarget()
                && (EnemyTributes() > 0 || CheapBodies() > 0)));
            AddExecutor(ExecutorType.SpSummon, CardId.Sheridan, () => TryPlan(() => (EnemyBoard() || Bot.HasInSpellZone(Domination) || Hand(Domination)) && Rank(6)));
            AddExecutor(ExecutorType.SpSummon, CardId.ZombieVampire, () => TryPlan(() => Bot.Deck.Count > 4 && Rank(8)));
            AddExecutor(ExecutorType.SpSummon, CardId.Sucker, () => TryPlan(MakeSucker));
            AddExecutor(ExecutorType.SpSummon, CardId.Beatrice, () => TryPlan(() => CanMill() && MillTarget() != 0 && Rank(6)));
            AddExecutor(ExecutorType.Activate, CardId.Mezuki, () => TryPlan(() => Ready()
                && Bot.Graveyard.Any(c => c.IsMonster() && !c.IsCode(CardId.Mezuki))));
            AddExecutor(ExecutorType.SpSummon, CardId.YukiOnna, () => TryPlan(MakeYukiOnna));
            AddExecutor(ExecutorType.Summon, CardId.Banshee, () => TryPlan(() => WorldActive() || Live(CardId.World)));
            AddExecutor(ExecutorType.Summon, CardId.Retainer, () => TryPlan(() => Hand(Desire) && CanMill()));
            AddExecutor(ExecutorType.Summon, CardId.Bloom, () => TryPlan(() => Bot.HasInExtra(CardId.Linkuriboh)));
            AddExecutor(ExecutorType.Summon, CardId.Ghost, () => TryPlan(() => true));
            AddExecutor(ExecutorType.Summon, CardId.Mezuki, () => TryPlan(() => Bot.GetMonsterCount() < 2));
            AddExecutor(ExecutorType.Summon, CardId.Familiar, () => TryPlan(() => Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e))));
            AddExecutor(ExecutorType.MonsterSet, CardId.Retainer, () => Bot.GetMonsterCount() == 0);
            FinishRoutes();
        }

        // Immutable inputs are captured from this client only. Search positions contain
        // no client cards, selectors or inferred opponent cards.
        [Flags]
        private enum Use
        {
            None = 0, Normal = 1, DomainPaid = 2, ExtraNormal = 4, GhostSearch = 8, GhostSummon = 16,
            FamiliarSearch = 32, FamiliarRevive = 64, RetainerSearch = 128, RetainerRevive = 256,
            GraceRevive = 512, ScarletRevive = 1024, BloomEffect = 2048, ZombieOnly = 4096,
            UniDiscard = 8192, UniSend = 16384, ZombieAttack = 32768, BansheeEffect = 65536,
            DesireEffect = 131072, ShadowRecruit = 262144, SuckerDraw = 524288, ShadowAttack = 1048576,
            VoivodeTake = 2097152, SuckerGive = 4194304, ZombieMill = 8388608
        }

        private enum Effect
        {
            Card, Level, Revive, Discard, Mill, ExtraNormal, Trigger
        }

        private sealed class Step
        {
            public ExecutorType Kind;
            public int Source, Target, Pay, PayZone = -1, Zone = -1, Option, Life, Mill;
            public CardLocation From, PayFrom, TargetFrom;
            public Effect Mode;
            public Use Trigger;
            public int[] Materials, Tributes;

            public Step(int source, CardLocation from, Effect mode = Effect.Card, ExecutorType kind = ExecutorType.Activate)
            {
                Source = source;
                From = from;
                Mode = mode;
                Kind = kind;
            }

            public bool Matches(Step other)
            {
                return other != null && Source == other.Source && From == other.From
                    && Mode == other.Mode && Kind == other.Kind;
            }
        }

        private struct Body
        {
            public int Id, Code, Zone, Level, Power, Arrows;
            public bool FaceUp, Live, Monster, Zombie, Vampire, Attacker, BanishOnLeave, Stolen, Restricted;
        }

        private static readonly int[] Vampires = { Ghost, Familiar, Retainer, Shadow, Grace, Scarlet, Fraulein, Voivode };
        private static readonly int[] Support = { Domain, Desire, Domination };
        private static readonly int[] Links = { Sucker, YukiOnna, Linkuriboh };
        private static readonly int[] Ranks = { Beatrice, Sheridan, ZombieVampire };
        private static readonly Dictionary<int, int> MainCounts = new Dictionary<int, int>
        {
            { Ghost, 3 }, { Familiar, 3 }, { Retainer, 3 }, { Grace, 2 }, { Shadow, 2 }, { Scarlet, 2 },
            { Voivode, 1 }, { Fraulein, 1 }, { Doomking, 1 }, { Banshee, 1 }, { UniZombie, 3 }, { Mezuki, 2 },
            { Bloom, 1 }, { AshBlossomJoyousSpring, 3 }, { Domain, 2 }, { Desire, 2 }, { World, 2 },
            { Burial, 1 }, { OneForOne, 1 }, { CalledByTheGrave, 2 }, { Domination, 2 }
        };

        private sealed class Conditions
        {
            public bool Search, NoDeck, Banish, BanishSpell, Drain, NoSpecial, DarkOnly, NoGrave, Winda;
            public bool Maxx, Fuwalos, Purulia, Battle, MonsterNegate, SpellNegate, NeedsLink;
            public int EnemyLife, EnemyPower, EnemyBackrow, EnemyArrows, FreeExtra, OpposingGY;
            public readonly HashSet<int> NonDark = new HashSet<int>();
            public readonly HashSet<int> Negated = new HashSet<int>();
            public readonly HashSet<int> UnavailableNormals = new HashSet<int>();
            public readonly Dictionary<int, Body> Printed = new Dictionary<int, Body>();
            public readonly List<Step> Offers = new List<Step>();
        }

        private sealed class Position
        {
            public Conditions Rules;
            public List<int> Hand, Deck, Extra, Grave, Set;
            public List<Body> Field;
            public bool WorldActive, DomainActive, TrapSet;
            public int Summons, Specials, Tributable, OtherFaceUp, Backrow, Life, Enemies, Draws, Pressure, Risk, EnemyRemoved;
            public Use Used, Events;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Set = new List<int>(Set);
                copy.Field = new List<Body>(Field);
                return copy;
            }

            public bool Has(int id) { return Field.Any(c => c.FaceUp && c.Code == id); }
            public bool Active(int id) { return Field.Any(c => c.Live && c.Code == id); }
            public bool Spent(Use use) { return (Used & use) != 0; }
            public bool Available(int id) { return Hand.Contains(id) || Set.Contains(id); }
            public bool Room() { return Field.Count(c => c.Zone < 5) < 5; }
            public bool CanActivate(int id) { return Available(id) && (Set.Contains(id) || Backrow > 0 || id == World); }

            public bool CanSpecial(int id, CardLocation from, bool freesMainZone = false)
            {
                Body body;
                return Rules.Printed.TryGetValue(id, out body) && body.Monster
                    && !Rules.NoSpecial && !(Rules.Winda && Specials > 0) && !Rules.Negated.Contains(id)
                    && !(from == CardLocation.Deck && Rules.NoDeck)
                    && !(from == CardLocation.Grave && Rules.NoGrave)
                    && (!Spent(Use.ZombieOnly) || body.Zombie)
                    && !(Rules.DarkOnly && Rules.NonDark.Contains(id)) && (from == CardLocation.Extra || freesMainZone || Room());
            }

            public bool CanNormal(int id)
            {
                return !Spent(Use.Normal) || (Spent(Use.DomainPaid) && !Spent(Use.ExtraNormal) && Vampires.Contains(id));
            }

            public bool SaveVoivode()
            {
                return (WorldActive || Available(World)) && Hand.Contains(Voivode) && Life > 500 && !Spent(Use.GhostSummon)
                    && (Active(Sucker) && Grave.Contains(Ghost) || Has(Ghost) && Has(Familiar) && Extra.Contains(Sucker));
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
        private int _summons, _specials, _link, _paidGhost, _beforeLife;
        private MainPhase _menu;
        private Decision _decision, _pending;
        private Position _expected;
        private bool _validated, _compatible, _disconnected;
        private readonly HashSet<int> _spentNegates = new HashSet<int>();
        private readonly HashSet<ClientCard> _cannotAttack = new HashSet<ClientCard>();
        private ClientCard _shadowAttacker;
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
            _compatible = MainCounts.Keys.Concat(Links).Concat(Ranks).All(id => NamedCard.Get(id) != null)
                && Vampires.All(id => NamedCard.Get(id).Race == (int)CardRace.Zombie)
                && NamedCard.Get(Familiar).Level == 1 && NamedCard.Get(Retainer).Level == 2
                && NamedCard.Get(Ghost).Level == 3 && NamedCard.Get(Grace).Level == 6
                && NamedCard.Get(Scarlet).Level == 6 && NamedCard.Get(Voivode).Level == 8
                && Ranks.All(id => NamedCard.Get(id).HasType(CardType.Xyz))
                && Links.All(id => NamedCard.Get(id).HasType(CardType.Link))
                && Ranks.Select(id => NamedCard.Get(id).Level).SequenceEqual(new[] { 6, 6, 8 })
                && Links.Select(id => NamedCard.Get(id).Level).SequenceEqual(new[] { 2, 4, 1 });
            if (!_compatible)
                Logger.WriteErrorLine("[Vampire] Card definitions differ from the expected list. Using reactive choices.");
            var visible = Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.GetSpells())
                .Concat(Bot.Graveyard).Concat(Bot.Banished).Where(c => c != null && c.Owner != 1).ToList();
            if (!MainCounts.All(k => Bot.GetCardCountInDeck(k.Key) + visible.Count(c => c.Id == k.Key) == k.Value)
                || !Links.Concat(Ranks).Select(id => Bot.ExtraDeck.Count(c => c.Id == id)).SequenceEqual(new[] { 3, 2, 2, 3, 3, 2 }))
                Logger.DebugWriteLine("[Vampire] List differs from AI_Vampire. Using tracked resources.");
            return _compatible;
        }

        private Step Offer(ClientCard card, ExecutorType kind, int desc)
        {
            if (card == null || card.Controller != 0)
                return null;
            int id = card.Id;
            CardLocation from = card.Location;
            if (kind == ExecutorType.Summon)
                return from == CardLocation.Hand && (Vampires.Contains(id) || card.IsCode(UniZombie, Bloom, Banshee, Mezuki))
                    ? new Step(id, from, Effect.Card, kind) : null;
            if (kind == ExecutorType.SpSummon)
                return from == CardLocation.Extra && (Links.Contains(id) || Ranks.Contains(id))
                    ? new Step(id, from, Effect.Card, kind) : null;
            if (kind != ExecutorType.Activate || !OnPreActivate(card) || DefaultCheckWhetherCardIsNegated(card))
                return null;
            if (id == Domain && from == CardLocation.SpellZone && card.IsFaceup())
                return desc == Util.GetStringId(Domain, 0) || desc == -1 ? new Step(Domain, from, Effect.ExtraNormal) : null;
            if (id == UniZombie && from == CardLocation.MonsterZone)
            {
                if (desc == Util.GetStringId(UniZombie, 0)) return new Step(id, from, Effect.Discard);
                if (desc == Util.GetStringId(UniZombie, 1)) return new Step(id, from, Effect.Mill);
                return null;
            }
            if (from == CardLocation.Grave && card.IsCode(Familiar, Retainer)
                && (desc == Util.GetStringId(id, 1) || desc == -1))
                return new Step(id, from, Effect.Revive);
            if (from == CardLocation.Grave && id == Ghost && (desc == -1 || desc == 0))
                return new Step(id, from, Effect.ExtraNormal);
            if (((from == CardLocation.Grave && id == Mezuki) || (id == Banshee
                && (from == CardLocation.Grave || from == CardLocation.MonsterZone)))
                && (desc == Util.GetStringId(id, 0) || desc == -1))
                return new Step(id, from);
            if ((from == CardLocation.Hand || (from == CardLocation.SpellZone && card.IsFacedown()))
                && card.IsCode(World, Domain, Desire, Burial, OneForOne)
                && (desc == 0 || desc == -1 || desc == Util.GetStringId(id, 0))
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
                Search = DefaultCheckWhetherBotCanSearch(),
                NoDeck = Bot.HasInSpellZone(_CardId.DeckLockdown, true, true)
                    || Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                Banish = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                BanishSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                Drain = Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                Winda = live.Any(c => c.IsCode((int)Floodgate.ElShaddollWinda)),
                NoSpecial = live.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend,
                    (int)Floodgate.BarrierStatueoftheDrought, (int)Floodgate.BarrierStatueoftheHeavens,
                    (int)Floodgate.BarrierStatueoftheStormwinds, (int)Floodgate.BarrierStatueoftheTorrent, (int)Floodgate.BarrierStatueoftheInferno)
                    || (c.Controller == 1 && c.IsCode((int)Floodgate.VanitysRuler))),
                NoGrave = GraveLocked(),
                DarkOnly = live.Any(c => c.IsCode((int)Floodgate.BarrierStatueoftheAbyss)),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                MonsterNegate = enemy.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id)
                    && c.IsCode((int)Floodgate.SwordsoulGrandmaster_Chixiao, (int)Floodgate.BaronnedeFleur)),
                SpellNegate = enemy.Any(c => !c.IsDisabled() && !_spentNegates.Contains(c.Id)
                    && c.IsCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.BaronnedeFleur)),
                EnemyPower = enemy.Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)),
                EnemyLife = Enemy.LifePoints, EnemyBackrow = Enemy.GetSpellCount(),
                OpposingGY = Enemy.Graveyard.Count(c => c.IsMonster()),
                Battle = menu != null && menu.CanBattlePhase && Duel.Phase == DuelPhase.Main1,
                NeedsLink = Duel.IsNewRule,
                FreeExtra = (Enemy.MonsterZone[6] == null ? 32 : 0) | (Enemy.MonsterZone[5] == null ? 64 : 0),
                EnemyArrows = enemy.Where(c => c.Sequence >= 5).Aggregate(0, (mask, c) => mask | (c.GetLinkedZones() >> 16))
            };
            var p = new Position
            {
                Rules = rules, Used = _used, Summons = _summons, Specials = _specials,
                Tributable = enemy.Count(c => c.HasRace(CardRace.Zombie)), OtherFaceUp = enemy.Count(c => !c.HasRace(CardRace.Zombie)),
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Deck = new List<int>(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(), Set = new List<int>(),
                Life = Bot.LifePoints, Enemies = Enemy.GetMonsterCount(), Backrow = 5 - Bot.GetSpellCountWithoutField(),
                WorldActive = WorldActive(), DomainActive = Bot.HasInSpellZone(Domain, true, true),
                TrapSet = Bot.HasInSpellZone(Domination),
                Field = own.Select(c => new Body
                {
                    Id = c.Id, Code = c.CurrentCode, Zone = c.Sequence, Level = c.Level, Power = c.Attack,
                    Live = c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c), Zombie = c.HasRace(CardRace.Zombie),
                    FaceUp = c.IsFaceup(), Monster = c.IsMonster(), Vampire = c.HasSetcode(0x8e), Stolen = c.Owner == 1,
                    Attacker = c.IsAttack() && !c.Attacked, Arrows = c.IsFaceup() ? c.GetLinkedZones() & 31 : 0,
                    BanishOnLeave = _banishOnLeave.Contains(c), Restricted = _cannotAttack.Contains(c)
                        || ((_used & Use.ShadowAttack) != 0 && c != _shadowAttacker)
                }).ToList()
            };
            foreach (int id in MainCounts.Keys.Concat(Links).Concat(Ranks))
            {
                NamedCard c = NamedCard.Get(id);
                rules.Printed[id] = new Body
                {
                    Code = id, Id = id, Level = Links.Contains(id) || Ranks.Contains(id) ? 0 : c.Level,
                    Power = c.Attack, Monster = c.HasType(CardType.Monster), Zombie = c.Race == (int)CardRace.Zombie,
                    Vampire = VampireMonster(id), FaceUp = true, Attacker = true
                };
                if (c.Attribute != (int)CardAttribute.Dark)
                    rules.NonDark.Add(id);
                if (MainCounts.ContainsKey(id))
                    p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    rules.Negated.Add(id);
            }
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

        private static bool VampireMonster(int id)
        {
            return Vampires.Contains(id) || id == Sheridan || id == ZombieVampire || id == Sucker;
        }

        // Ghost and the servants can pay a Vampire Spell/Trap. Scarlet and
        // Desire can only revive a monster, including an eligible Extra Deck one.
        private static bool VampireCard(int id)
        {
            return VampireMonster(id) || Support.Contains(id);
        }

        private static IEnumerable<Step> Payments(Position p, int source, CardLocation from, Effect mode)
        {
            if (p.Rules.Banish)
                yield break;
            bool summoning = source == OneForOne;
            foreach (int id in p.Hand.Distinct())
            {
                if (summoning ? !Vampires.Contains(id) && !new[] { Doomking, Banshee, Mezuki, UniZombie, Bloom,
                    AshBlossomJoyousSpring }.Contains(id) : !VampireCard(id))
                    continue;
                if (summoning && id == Ghost && !p.Spent(Use.GhostSearch) && p.CanNormal(Ghost)
                    && p.Rules.Search && p.Hand.Count(c => c == Ghost) == 1 && p.Hand.Count(VampireCard) > 1)
                    continue;
                if (id == Voivode && p.SaveVoivode())
                    continue;
                // Keep the only live tribute monster. Sending the field Ghost
                // instead opens its graveyard summon and costs no further card.
                if (!summoning && source == Retainer && p.Has(Ghost)
                    && (id == Shadow || (id == Scarlet && p.Grave.Contains(Grace)))
                    && p.Hand.Count(c => c == id) == 1)
                    continue;
                yield return new Step(source, from, mode) { Pay = id, PayFrom = CardLocation.Hand };
            }
            if (summoning)
                yield break;
            if (p.DomainActive && !p.Rules.BanishSpell)
                yield return new Step(source, from, mode) { Pay = Domain, PayFrom = CardLocation.SpellZone };
            foreach (Body b in p.Field)
            {
                if (!b.FaceUp || !b.Vampire || b.BanishOnLeave || (source == Ghost && b.Code == Ghost))
                    continue;
                yield return new Step(source, from, mode)
                    { Pay = b.Id, PayZone = b.Zone, PayFrom = CardLocation.MonsterZone };
            }
        }

        private static Step Event(int id, Use effect, int target = 0, CardLocation location = CardLocation.Deck, int lp = 0)
        {
            return new Step(id, CardLocation.MonsterZone, Effect.Trigger)
                { Trigger = effect, Target = target, TargetFrom = location, Life = lp };
        }

        private static int GhostAdd(Position p, int payment)
        {
            bool world = p.WorldActive || p.Available(World);
            if ((payment == Grace || (world && (payment == Familiar || p.Grave.Contains(Familiar))))
                && !p.Hand.Contains(Scarlet) && p.Deck.Contains(Scarlet))
                return Scarlet;
            if ((payment == Retainer || (payment == Familiar && !p.Spent(Use.FamiliarSearch))) && p.Life > 4000 && p.Deck.Contains(Grace)
                && !p.Hand.Contains(Grace) && !p.Grave.Contains(Grace) && p.Deck.Contains(Scarlet) && !world)
                return Grace;
            return p.Deck.Contains(Shadow) ? Shadow : p.Deck.Contains(Scarlet) ? Scarlet : Voivode;
        }

        private static IEnumerable<Step> Triggers(Position p, Use e)
        {
            bool search = p.Rules.Search;
            switch (e)
            {
                case Use.GhostSearch:
                    if (!search || p.Rules.Banish)
                        break;
                    foreach (var m in Payments(p, Ghost, CardLocation.MonsterZone, Effect.Trigger))
                    {
                        m.Trigger = e;
                        m.Target = GhostAdd(p, m.Pay);
                        m.Mill = p.Spent(Use.RetainerRevive) || m.Pay == Domain || !p.Deck.Contains(Retainer) ? Familiar : Retainer;
                        if (p.Deck.Contains(m.Target) && p.Deck.Contains(m.Mill))
                            yield return m;
                    }
                    break;
                case Use.FamiliarSearch:
                    if (!search || p.Life <= 500)
                        break;
                    int monster = (p.WorldActive || p.Available(World)) && (p.Has(Ghost) || p.Has(Sucker))
                        ? Voivode : !p.Has(Ghost) && !p.Grave.Contains(Ghost) && !p.Hand.Contains(Ghost)
                            && (!p.Spent(Use.Normal) || (p.Grave.Contains(Retainer) && !p.Spent(Use.RetainerRevive)
                                && !p.Spent(Use.DomainPaid)))
                            ? Ghost : !p.Hand.Contains(Shadow) ? Shadow : Fraulein;
                    if (p.Deck.Contains(monster))
                        yield return Event(Familiar, e, monster, lp: 500);
                    if (p.Has(Linkuriboh) && p.Grave.Contains(Retainer) && p.Deck.Contains(Voivode))
                        yield return Event(Familiar, e, Voivode, lp: 500);
                    break;
                case Use.RetainerSearch:
                    if (!search || p.Life <= 500)
                        break;
                    int spell = p.Hand.Contains(Scarlet) && p.Grave.Contains(Grace) ? Domination
                        : !p.DomainActive && !p.Available(Domain) && (p.Hand.Contains(Ghost) || p.Hand.Contains(Shadow)
                            || (!p.Grave.Contains(Ghost) && p.Grave.Contains(Familiar) && !p.Spent(Use.FamiliarRevive))) ? Domain
                        : (p.Has(Ghost) || p.Has(Familiar)) && !p.Available(Desire)
                            && !p.Spent(Use.DesireEffect) ? Desire : Domination;
                    if (p.Deck.Contains(spell))
                        yield return Event(Retainer, e, spell, lp: 500);
                    break;
                case Use.ShadowRecruit:
                    foreach (int id in new[] { Scarlet, Voivode, Familiar, Retainer })
                    {
                        var from = p.Deck.Contains(id) ? CardLocation.Deck : CardLocation.Hand;
                        if ((from == CardLocation.Deck || p.Hand.Contains(id)) && p.CanSpecial(id, from))
                            yield return Event(Shadow, e, id, from);
                    }
                    break;
                case Use.ScarletRevive:
                    if (p.Life > 1000)
                        foreach (int id in p.Grave.Distinct().Where(id => VampireMonster(id) && id != Scarlet))
                            if (p.CanSpecial(id, CardLocation.Grave))
                                yield return Event(Scarlet, e, id, CardLocation.Grave, 1000);
                    break;
                case Use.GraceRevive:
                    if (p.Life > 2500 && p.Grave.Contains(Grace) && p.CanSpecial(Grace, CardLocation.Grave))
                        yield return Event(Grace, e, Grace, CardLocation.Grave, 2000);
                    break;
                case Use.BloomEffect:
                    if (!p.Grave.Contains(Bloom) || p.Rules.NoGrave)
                        break;
                    foreach (int id in new[] { Doomking, Shadow, Scarlet, Voivode })
                    {
                        if (!p.Deck.Contains(id))
                            continue;
                        if (p.WorldActive && p.CanSpecial(id, CardLocation.Deck))
                            yield return Event(Bloom, e, id);
                        if (search)
                        {
                            Step add = Event(Bloom, e, id);
                            add.Option = 1;
                            yield return add;
                        }
                    }
                    break;
            }
        }

        private static Step Spell(Position p, int id)
        {
            return new Step(id, p.Set.Contains(id) ? CardLocation.SpellZone : CardLocation.Hand);
        }

        private static IEnumerable<Step> Summons(Position p, int id, bool byGhost)
        {
            if (!p.Hand.Contains(id) || (!byGhost && !p.CanNormal(id)))
                yield break;
            int need = p.Rules.Printed[id].Level < 5 ? 0 : p.Rules.Printed[id].Level < 7 ? 1 : 2;
            // Opposing tributes and our Extra Monster Zone cannot open a
            // Main Monster Zone. Reserve a local release when all five are full.
            bool full = !p.Room();
            if (need == 0 && full)
                yield break;
            int available = p.Active(Sucker) ? p.Tributable + (p.WorldActive ? p.OtherFaceUp : 0) : 0;
            int opposing = Math.Min(need - (full ? 1 : 0), available);
            int own = need - opposing;
            var costs = p.Field.Where(b => b.Code != Doomking && b.Code != Voivode)
                .OrderBy(b => full && b.Zone >= 5)
                .ThenBy(b => b.Stolen ? 0 : b.Level == 6 ? 6 : b.Code == Retainer ? 1
                    : b.Code == Familiar ? 2 : b.Code == Sucker ? 5 : 3).ThenBy(b => b.Power).ToList();
            if (costs.Count < own || (full && costs.Take(own).All(b => b.Zone >= 5)))
                yield break;
            if (!byGhost && p.Rules.UnavailableNormals.Contains(id) && !p.Spent(Use.DomainPaid))
                yield break;
            var action = byGhost ? new Step(Ghost, CardLocation.Grave, Effect.ExtraNormal)
                { Target = id, TargetFrom = CardLocation.Hand, Life = 500 }
                : new Step(id, CardLocation.Hand, Effect.Card, ExecutorType.Summon);
            action.Tributes = costs.Take(own).Select(b => b.Zone).ToArray();
            action.Option = opposing;
            yield return action;
        }

        private static IEnumerable<int> MillTargets(Position p)
        {
            foreach (int id in new[] { Banshee, Bloom, Doomking, Mezuki, Familiar, Retainer, Ghost, Grace })
            {
                if (!p.Deck.Contains(id))
                    continue;
                if (id == Banshee && (p.WorldActive || p.Hand.Contains(World) || p.Grave.Contains(Banshee)))
                    continue;
                if (id == Bloom && p.Spent(Use.BloomEffect))
                    continue;
                if ((id == Familiar && p.Spent(Use.FamiliarRevive)) || (id == Retainer && p.Spent(Use.RetainerRevive)))
                    continue;
                yield return id;
            }
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            if (p.Events != Use.None)
            {
                Use trigger = (Use)((int)p.Events & -(int)p.Events);
                if (!p.Spent(trigger))
                    foreach (Step m in Triggers(p, trigger))
                        if (!p.Rules.Negated.Contains(m.Source))
                            yield return m;
                yield return Event(0, trigger);
                yield break;
            }
            if (p.CanActivate(World) && !p.WorldActive)
                yield return Spell(p, World);
            if (p.CanActivate(Domain) && !p.DomainActive)
                yield return Spell(p, Domain);
            if (p.DomainActive && !p.Spent(Use.DomainPaid) && p.Life > 500)
                yield return new Step(Domain, CardLocation.SpellZone, Effect.ExtraNormal) { Life = 500 };
            if (!p.WorldActive && !p.Spent(Use.BansheeEffect) && (p.Deck.Contains(World) || p.Hand.Contains(World)))
            {
                if (p.Grave.Contains(Banshee) && !p.Rules.NoGrave)
                    yield return new Step(Banshee, CardLocation.Grave);
                if (p.Active(Banshee) && !p.Hand.Contains(World)
                    && (!p.Rules.Banish || p.Field.Count > 1 || p.Grave.Contains(Doomking)))
                    yield return new Step(Banshee, CardLocation.MonsterZone);
            }
            foreach (int id in new[] { Ghost, UniZombie, Familiar, Retainer, Bloom, Banshee, Mezuki, Shadow, Scarlet, Voivode })
            {
                if (!p.Hand.Contains(id) || (p.SaveVoivode() && (id != Voivode || !p.Active(Sucker)
                    || p.Tributable + (p.WorldActive ? p.OtherFaceUp : 0) < 2)))
                    continue;
                foreach (Step m in Summons(p, id, false))
                    yield return m;
                if (Vampires.Contains(id) && !p.Spent(Use.GhostSummon) && p.Grave.Contains(Ghost)
                    && p.Life > 500 && !p.Rules.NoGrave && !p.Rules.Negated.Contains(Ghost)
                    && (!p.SaveVoivode() || (p.WorldActive && p.Enemies >= 2)))
                    foreach (Step m in Summons(p, id, true))
                        yield return m;
            }
            if (!p.SaveVoivode())
            {
                foreach (int id in new[] { Familiar, Retainer })
                {
                    if (!p.Grave.Contains(id) || p.Spent(id == Familiar ? Use.FamiliarRevive : Use.RetainerRevive))
                        continue;
                    // A spent Familiar search cannot replace its own payment.
                    // Give Retainer the field Ghost if it can still find Domain.
                    if (id == Familiar && p.Spent(Use.FamiliarSearch) && p.Has(Ghost)
                        && p.Hand.Contains(Shadow) && p.Grave.Contains(Retainer) && !p.Spent(Use.RetainerSearch)
                        && !p.Spent(Use.RetainerRevive) && p.Deck.Contains(Domain) && p.Rules.Search
                        && p.Life > 1000 && p.CanSpecial(Retainer, CardLocation.Grave))
                        continue;
                    // Familiar can immediately find the held tribute. Do not spend
                    // a second revival on Retainer just to put another card in hand.
                    if (id == Retainer && (p.WorldActive || p.Available(World)) && p.Has(Ghost)
                        && p.Grave.Contains(Familiar) && !p.Spent(Use.FamiliarRevive) && p.Hand.Contains(Scarlet)
                        && p.Deck.Contains(Voivode) && p.Life > 1000 && p.Rules.Search && p.Extra.Contains(Sucker))
                        continue;
                    foreach (Step m in Payments(p, id, CardLocation.Grave, Effect.Revive))
                        if (p.CanSpecial(id, CardLocation.Grave, m.PayZone >= 0 && m.PayZone < 5))
                            yield return m;
                }
            }
            if (p.CanActivate(OneForOne))
            {
                foreach (int id in new[] { Familiar, Bloom })
                {
                    CardLocation from = p.Deck.Contains(id) ? CardLocation.Deck : CardLocation.Hand;
                    if (!p.CanSpecial(id, from) || (from == CardLocation.Hand && !p.Hand.Contains(id)))
                        continue;
                    foreach (Step m in Payments(p, OneForOne, Spell(p, OneForOne).From, Effect.Card))
                    {
                        if (from == CardLocation.Hand && m.Pay == id && p.Hand.Count(c => c == id) == 1)
                            continue;
                        m.Target = id;
                        m.TargetFrom = from;
                        yield return m;
                    }
                }
            }
            if (p.CanActivate(Burial) && !p.Rules.Banish)
                foreach (int id in MillTargets(p))
                    yield return new Step(Burial, Spell(p, Burial).From) { Mill = id };
            if (p.Active(UniZombie) && !p.Rules.Banish)
            {
                foreach (Body b in p.Field.Where(b => b.FaceUp && b.Level > 0 && (b.Code == UniZombie || b.Level == 5)))
                {
                    if (!p.Spent(Use.UniDiscard))
                        foreach (int id in p.Hand.Distinct().Where(id => id == Mezuki || id == Banshee || id == Bloom
                            || id == Familiar || id == Retainer || id == Doomking || id == Grace))
                            yield return new Step(UniZombie, CardLocation.MonsterZone, Effect.Discard)
                                { Pay = id, PayFrom = CardLocation.Hand, Zone = b.Zone, Target = b.Id };
                    if (!p.Spent(Use.UniSend))
                        foreach (int id in MillTargets(p))
                            yield return new Step(UniZombie, CardLocation.MonsterZone, Effect.Mill)
                                { Mill = id, Zone = b.Zone, Target = b.Id };
                }
            }
            if (p.CanActivate(Desire) && !p.Spent(Use.DesireEffect) && !p.Rules.Banish)
            {
                foreach (Body b in p.Field)
                {
                    if (b.Level > 0 && b.FaceUp)
                        foreach (int id in new[] { Familiar, Retainer, Grace, Ghost, Voivode })
                            if (p.Deck.Contains(id) && p.Rules.Printed[id].Level != b.Level)
                                yield return new Step(Desire, Spell(p, Desire).From)
                                    { Target = b.Id, Zone = b.Zone, Mill = id };
                    if (b.BanishOnLeave || b.Stolen)
                        continue;
                    foreach (int id in p.Grave.Distinct().Where(id => VampireMonster(id) && p.CanSpecial(id, CardLocation.Grave, b.Zone < 5)))
                        yield return new Step(Desire, Spell(p, Desire).From)
                        {
                            Option = 1, Target = id, TargetFrom = CardLocation.Grave,
                            Pay = b.Id, PayZone = b.Zone, PayFrom = CardLocation.MonsterZone
                        };
                }
            }
            if (p.Grave.Contains(Mezuki) && !p.Rules.NoGrave)
            {
                foreach (int id in p.Grave.Distinct())
                {
                    Body body;
                    if (id != Mezuki && p.Rules.Printed.TryGetValue(id, out body) && body.Zombie
                        && p.CanSpecial(id, CardLocation.Grave))
                        yield return new Step(Mezuki, CardLocation.Grave) { Target = id, TargetFrom = CardLocation.Grave };
                }
            }
            foreach (Step m in ExtraChoices(p))
                yield return m;
        }

        private static bool LevelMatch(Body body, int xyz)
        {
            if (!body.FaceUp || body.Level <= 0)
                return false;
            if (xyz == Beatrice)
                return body.Level == 6 && body.Code != Shadow;
            return body.Stolen || body.Level == (xyz == ZombieVampire ? 8 : 6);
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
            int available = (Ranks.Contains(id) ? 31 : arrows) & ~occupied;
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

        private static IEnumerable<Step> ExtraChoices(Position p)
        {
            if (p.Field.Count == 0)
                yield break;
            foreach (int id in Links.Concat(Ranks))
            {
                if (!p.Extra.Contains(id) || !p.CanSpecial(id, CardLocation.Extra)
                    || (p.SaveVoivode() && id != Sucker))
                    continue;
                Step m;
                if (id == Linkuriboh)
                {
                    if (p.Hand.Contains(Ghost) && p.CanNormal(Ghost) && !p.Spent(Use.GhostSearch)
                        && p.Has(Familiar) && p.Rules.Search && !p.Rules.Banish)
                        continue;
                    foreach (var b in p.Field.Where(b => b.Level == 1 && b.FaceUp && b.Code != Linkuriboh))
                    {
                        m = ExtraStep(p, id, b);
                        if (m != null)
                            yield return m;
                    }
                    continue;
                }
                bool link = id == Sucker || id == YukiOnna;
                if (link && (p.Has(id) || (p.SaveVoivode() && id != Sucker)))
                    continue;
                var eligible = p.Field.Where(b => link ? b.FaceUp && (p.WorldActive || b.Zombie)
                    : LevelMatch(b, id)).Where(b => b.Code != Doomking || !p.WorldActive).ToList();
                for (int i = 0; i < eligible.Count; i++)
                {
                    for (int j = i + 1; j < eligible.Count; j++)
                    {
                        var first = eligible[i];
                        var second = eligible[j];
                        if (id == Sucker && p.SaveVoivode() && (!(first.Code == Ghost || second.Code == Ghost)
                            || !(first.Code == Familiar || second.Code == Familiar)))
                            continue;
                        if (id == YukiOnna)
                        {
                            var sucker = eligible.FirstOrDefault(b => b.Code == Sucker);
                            if (sucker.Id == 0 || first.Code == Sucker || second.Code == Sucker)
                                continue;
                            m = ExtraStep(p, id, sucker, first, second);
                        }
                        else
                            m = ExtraStep(p, id, first, second);
                        if (m != null)
                            yield return m;
                    }
                }
            }
        }

        private static void Send(Position p, int id)
        {
            if (p.Rules.Banish)
                return;
            p.Grave.Add(id);
            if (id == Bloom)
                p.Schedule(Use.BloomEffect);
        }

        private static void RemoveBody(Position p, int slot, bool material = false)
        {
            Body b = p.Field.First(c => c.Zone == slot);
            p.Field.Remove(b);
            if (!material && !b.Stolen && !b.BanishOnLeave)
                Send(p, b.Id);
        }

        private static void Spend(Position p, Step m)
        {
            if (m.PayFrom == CardLocation.Hand)
            {
                p.Hand.Remove(m.Pay);
                Send(p, m.Pay);
            }
            else if (m.PayFrom == CardLocation.MonsterZone)
                RemoveBody(p, m.PayZone);
            else if (m.PayFrom == CardLocation.SpellZone)
            {
                p.DomainActive = false;
                p.Backrow++;
                if (!p.Rules.BanishSpell)
                    p.Grave.Add(Domain);
            }
        }

        private static void Add(Position p, int id)
        {
            p.Deck.Remove(id);
            p.Hand.Add(id);
        }

        private static void Deploy(Position p, int id, CardLocation from, int zone = -1,
            bool normal = false, bool servant = false, bool byShadow = false, bool scarlet = false)
        {
            if (from == CardLocation.Hand) p.Hand.Remove(id);
            if (from == CardLocation.Deck) p.Deck.Remove(id);
            if (from == CardLocation.Extra) p.Extra.Remove(id);
            if (from == CardLocation.Grave) p.Grave.Remove(id);
            p.Summons++;
            if (!normal)
            {
                p.Specials++;
                if (p.Rules.Maxx) p.Pressure++;
                if (p.Rules.Fuwalos && (from == CardLocation.Extra || from == CardLocation.Deck)) p.Pressure++;
            }
            if (from == CardLocation.Hand && p.Rules.Purulia)
                p.Pressure++;
            var b = p.Rules.Printed[id];
            b.Zone = zone < 0 ? p.EmptyMain() : zone;
            b.Live = !p.Rules.Drain && !p.Rules.Negated.Contains(id);
            b.Restricted = scarlet || (p.Spent(Use.ShadowAttack) && !byShadow);
            b.BanishOnLeave = servant;
            if (b.Zone >= 5)
            {
                int center = b.Zone == 5 ? 1 : 3;
                if (id == Linkuriboh) b.Arrows = 1 << center;
                if (id == Sucker || id == YukiOnna) b.Arrows = 5 << (center - 1);
            }
            if (from == CardLocation.Grave && p.Active(Sucker) && (p.WorldActive || b.Zombie)
                && !p.Spent(Use.SuckerDraw) && p.Rules.Search && p.Deck.Count > 1)
            {
                p.Used |= Use.SuckerDraw;
                p.Draws++; // Unknown identity. Cannot be selected as future payment.
            }
            p.Field.Add(b);
            if (b.Live)
            {
                if (normal && id == Ghost) p.Schedule(Use.GhostSearch);
                if (normal && id == Shadow) p.Schedule(Use.ShadowRecruit);
                if (id == Scarlet) p.Schedule(Use.ScarletRevive);
                if (!normal && id == Familiar) p.Schedule(Use.FamiliarSearch);
                if (!normal && id == Retainer) p.Schedule(Use.RetainerSearch);
            }
            if (!normal && b.Level >= 5 && b.Zombie && (byShadow || scarlet) && p.Grave.Contains(Grace))
                p.Schedule(Use.GraceRevive);
        }

        private static Position Resolve(Position root, Step m)
        {
            var p = root.Copy();
            p.Events &= ~m.Trigger;
            if (m.Source == 0)
                return p;
            p.Life -= m.Life;
            p.Used |= m.Trigger;
            if (m.Kind == ExecutorType.Summon || (m.Source == Ghost && m.Mode == Effect.ExtraNormal))
            {
                int id = m.Source;
                if (m.Kind == ExecutorType.Summon)
                    p.Used |= p.Spent(Use.Normal) ? Use.ExtraNormal : Use.Normal;
                else
                {
                    if ((p.Available(Domain) || p.DomainActive) && !p.Spent(Use.ExtraNormal)
                        && !p.Rules.SpellNegate && p.Enemies == 0)
                        p.Risk += 58;
                    p.Used |= Use.GhostSummon;
                    p.Grave.Remove(Ghost);
                    id = m.Target;
                }
                foreach (int slot in m.Tributes)
                    RemoveBody(p, slot);
                int their = Math.Min(p.Tributable, m.Option);
                p.Tributable -= their;
                p.OtherFaceUp -= m.Option - their;
                p.Enemies -= m.Option;
                p.EnemyRemoved += m.Option;
                Deploy(p, id, CardLocation.Hand, normal: true);
                if (p.Rules.MonsterNegate && (id == Ghost || id == UniZombie)) p.Risk += 55;
                if (p.Available(World) && !p.WorldActive && (id == Ghost || id == UniZombie))
                    p.Risk += 12;
                if (id == Mezuki && p.Available(OneForOne) && !p.Rules.Banish)
                    p.Risk += 135;
                return p;
            }
            if (m.Kind == ExecutorType.SpSummon)
            {
                // Do not turn two live Domination bodies into one fragile
                // enabler just for Linkuriboh when a revived servant is lost
                // permanently as material and there is no immediate attacker.
                if (m.Source == Linkuriboh && p.Enemies == 0 && (p.TrapSet || p.Hand.Contains(Domination))
                    && p.Field.Count(b => b.FaceUp && b.Vampire) == 2
                    && p.Field.Any(b => b.Zone == m.Materials[0] && b.Vampire && b.BanishOnLeave))
                    p.Risk += 60;
                foreach (int zone in m.Materials)
                    RemoveBody(p, zone, Ranks.Contains(m.Source));
                Deploy(p, m.Source, CardLocation.Extra, m.Zone);
                return p;
            }
            if (m.Mode == Effect.Trigger)
            {
                switch (m.Trigger)
                {
                    case Use.GhostSearch:
                        Spend(p, m);
                        Add(p, m.Target);
                        p.Deck.Remove(m.Mill);
                        Send(p, m.Mill);
                        break;
                    case Use.FamiliarSearch:
                    case Use.RetainerSearch:
                        Add(p, m.Target);
                        break;
                    case Use.BloomEffect:
                        p.Grave.Remove(Bloom);
                        p.Used |= Use.ZombieOnly;
                        if (m.Option == 1) Add(p, m.Target);
                        else Deploy(p, m.Target, CardLocation.Deck);
                        break;
                    case Use.ShadowRecruit:
                        p.Used |= Use.ShadowAttack;
                        for (int i = 0; i < p.Field.Count; i++)
                        {
                            Body other = p.Field[i];
                            other.Restricted = true;
                            p.Field[i] = other;
                        }
                        Deploy(p, m.Target, m.TargetFrom, byShadow: true);
                        break;
                    case Use.GraceRevive:
                    case Use.ScarletRevive:
                        Deploy(p, m.Target, CardLocation.Grave, scarlet: m.Trigger == Use.ScarletRevive);
                        break;
                }
                return p;
            }
            if (m.Mode == Effect.Card && (m.Source == Domain || m.Source == World || m.Source == Burial
                || m.Source == Desire || m.Source == OneForOne))
            {
                if (m.From == CardLocation.Hand)
                    p.Hand.Remove(m.Source);
                else
                {
                    p.Set.Remove(m.Source);
                    p.Backrow++;
                }
                if (m.Source == Domain)
                    p.Backrow--;
                else if (m.Source != World && !p.Rules.BanishSpell)
                    p.Grave.Add(m.Source);
                if (p.Rules.SpellNegate)
                    p.Risk += m.Pay != 0 ? 95 : 35;
            }
            switch (m.Source)
            {
                case Domain:
                    if (m.Mode == Effect.ExtraNormal)
                        p.Used |= Use.DomainPaid;
                    else
                        p.DomainActive = true;
                    break;
                case World:
                    p.WorldActive = true;
                    break;
                case Banshee:
                    p.Used |= Use.BansheeEffect;
                    if (m.From == CardLocation.Grave) p.Grave.Remove(Banshee);
                    else p.Field.RemoveAt(p.Field.FindIndex(c => c.Code == Banshee && c.Live));
                    if (!p.Deck.Remove(World)) p.Hand.Remove(World);
                    p.WorldActive = true;
                    break;
                case Familiar:
                case Retainer:
                    if (m.Pay == Domination && p.Hand.Count(id => id == Domination) == 1 && !p.TrapSet
                        && p.Field.Any(b => b.Vampire))
                        p.Risk += 140;
                    Spend(p, m);
                    p.Used |= m.Source == Familiar ? Use.FamiliarRevive : Use.RetainerRevive;
                    Deploy(p, m.Source, CardLocation.Grave, servant: true);
                    break;
                case OneForOne:
                    // Keep a second deployable starter for the case where the
                    // normal summon pays its cost and the search is negated.
                    if (p.CanNormal(Ghost) && p.Hand.Contains(Ghost) && p.Hand.Count(VampireCard) > 1
                        && !p.Spent(Use.GhostSearch) && p.Rules.Search)
                        p.Risk += 220;
                    if (p.Available(World) && !p.WorldActive) p.Risk += 12;
                    if (m.Pay == AshBlossomJoyousSpring && (p.Hand.Contains(Mezuki) || p.Hand.Contains(Banshee)))
                        p.Risk += 95;
                    Spend(p, m);
                    Deploy(p, m.Target, m.TargetFrom);
                    break;
                case Burial:
                    // Keep the independent mill for a stopped normal summon.
                    // It can still deliver Bloom when Ghost has already paid.
                    if (p.Hand.Contains(Ghost) && p.CanNormal(Ghost) && !p.Spent(Use.GhostSearch)
                        && p.Hand.Count(VampireCard) > 1 && p.Rules.Search)
                        p.Risk += 130;
                    p.Deck.Remove(m.Mill);
                    Send(p, m.Mill);
                    break;
                case Mezuki:
                    p.Grave.Remove(Mezuki);
                    Deploy(p, m.Target, CardLocation.Grave);
                    break;
                case Desire:
                case UniZombie:
                    if (m.Source == Desire)
                    {
                        p.Used |= Use.DesireEffect;
                        if (m.Option == 1)
                        {
                            Spend(p, m);
                            Deploy(p, m.Target, CardLocation.Grave);
                            break;
                        }
                    }
                    else
                        p.Used |= m.Mode == Effect.Mill ? Use.UniSend | Use.ZombieAttack : Use.UniDiscard;
                    if (m.Source == UniZombie && m.Mode == Effect.Mill && p.Hand.Contains(Doomking)
                        && m.Mill == Mezuki && !p.Spent(Use.UniDiscard))
                        p.Risk += 18;
                    if (m.Mill != 0)
                    {
                        p.Deck.Remove(m.Mill);
                        Send(p, m.Mill);
                    }
                    else
                        Spend(p, m);
                    int index = p.Field.FindIndex(b => b.Zone == m.Zone);
                    Body body = p.Field[index];
                    body.Level = m.Source == Desire ? p.Rules.Printed[m.Mill].Level : body.Level + 1;
                    p.Field[index] = body;
                    break;
            }
            return p;
        }

        // Evaluate passing with the present board, including conditional next-turn
        // access. Ghost's opposing-turn summon is valuable but needs two legal
        // bodies, so no hypothetical tribute is counted as a removal here.
        private static int Evaluate(Position p)
        {
            int value = p.Hand.Count * 17 - p.Risk - p.Pressure * 210 + p.Draws * 92
                + 175 * p.EnemyRemoved - (p.Life < 1500 ? 145 : p.Life < 3000 ? 48 : 0);
            bool ghost = p.Grave.Contains(Ghost) && !p.Spent(Use.GhostSummon) && p.Life > 500 && !p.Rules.NoGrave;
            bool vampire = p.Field.Any(b => b.Vampire && b.FaceUp);
            bool trap = p.TrapSet || (p.Hand.Contains(Domination) && p.Backrow > 0);
            bool sucker = p.Active(Sucker);
            bool king = p.Active(Doomking);
            if (p.Hand.Contains(AshBlossomJoyousSpring)) value += 31;
            if (p.Hand.Contains(CalledByTheGrave)) value += 24;
            if (p.Hand.Contains(Fraulein) && p.Life > 1000) value += 40;
            if (p.DomainActive) value += 26;
            if (p.WorldActive) value += 84;
            if (p.WorldActive && p.Has(Banshee)) value += 32;
            if (king) value += p.WorldActive ? 415 : 130;
            if (p.Grave.Contains(Doomking) && p.WorldActive && !p.Rules.NoGrave) value += 208;
            if (p.Grave.Contains(Mezuki) && !p.Rules.NoGrave
                && p.Grave.Any(id => id == Scarlet || id == Voivode || id == Doomking || id == Sucker)) value += 63;
            if (trap && vampire)
            {
                value += 212;
                if (p.Field.Count(b => b.Vampire && b.FaceUp) >= 2)
                    value += 30; // One removal need not turn the counter trap off.
            }
            if (p.Active(Voivode)) value += 142 + 20 * Math.Min(2, p.Rules.OpposingGY);
            if (p.Active(YukiOnna)) value += 175;
            if (sucker) value += p.Spent(Use.SuckerDraw) || (!p.WorldActive && !p.Hand.Contains(Voivode)
                && !p.Grave.Contains(Mezuki) && !p.Available(Desire)) ? 38 : 84;
            if (ghost && p.Hand.Contains(Voivode))
            {
                if (p.WorldActive && sucker)
                    value += 655;
                else if (p.Field.Count >= 2)
                    value += 118;
            }
            if (p.Active(Sheridan))
                value += (p.Enemies + p.Rules.EnemyBackrow > 0 ? 251 : 72) + (trap ? 204 : 0);
            if (p.Active(ZombieVampire) && p.Deck.Count > 4)
                value += 150; // Random mills are not accessible before the real prompt.
            if (p.Active(Beatrice) && !p.Rules.Banish)
                value += p.WorldActive && !king && p.Deck.Contains(Bloom) ? 235 : 197;
            if (p.Has(Linkuriboh)) value += 68;
            if (p.Summons >= 5 && !king && !p.Active(Voivode)) value -= 67;
            if (p.Summons > 8) value -= (p.Summons - 8) * 7;
            int power = 0;
            foreach (Body b in p.Field)
            {
                value += 17 + Math.Max(0, b.Power) / 68;
                if (b.Attacker && !b.Restricted && (!p.Spent(Use.ZombieAttack) || b.Zombie || p.WorldActive))
                    power += Math.Max(0, b.Power);
            }
            if (p.Rules.Battle)
            {
                int damage = p.Enemies > 0 ? Math.Max(0, power - p.Rules.EnemyPower) : power;
                value += damage / 45;
                if (p.Enemies == 0 && damage >= p.Rules.EnemyLife)
                    value += 3500;
            }
            return value;
        }

        private static int Potential(Position p)
        {
            int value = p.Events != Use.None ? 98 : 0;
            if (p.DomainActive && p.Spent(Use.DomainPaid) && !p.Spent(Use.ExtraNormal))
                value += 80;
            if (p.Grave.Contains(Ghost) && !p.Spent(Use.GhostSummon)) value += 45;
            if (p.Grave.Contains(Familiar) && !p.Spent(Use.FamiliarRevive)) value += 40;
            if (p.Grave.Contains(Retainer) && !p.Spent(Use.RetainerRevive)) value += 40;
            if (p.Has(Ghost) && p.Has(Familiar)) value += 65;
            if (p.Has(UniZombie) && !p.Spent(Use.UniSend)) value += 70;
            if (p.Has(Sucker) && p.Available(Desire)) value += 70;
            return value;
        }

        private sealed class Node
        {
            public Position State;
            public Decision Start;
            public int Score;
        }

        private const int BudgetMs = 180;

        private static Decision Search(Position root, Stopwatch clock, CancellationToken token)
        {
            const int depthLimit = 21, width = 20, perDepth = 230, nodeLimit = 3000;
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
                        if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs || ++visited > nodeLimit)
                            return best;
                        if (depth == 0 && !root.Rules.Offers.Any(o => m.Matches(o)))
                            continue;
                        Position after = Resolve(n.State, m);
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
                    break;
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
                        Logger.DebugWriteLine(matched ? "[Vampire] Observed planned outcome." : "[Vampire] Outcome changed. Replanning.");
                        _expected = null;
                    }
                    int remaining = BudgetMs - (int)clock.ElapsedMilliseconds;
                    if (remaining <= 0 || !SearchSlots.Wait(remaining, request.Token))
                        return null;
                    entered = true;
                    Decision result = Search(root, clock, request.Token);
                    if (request.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                    {
                        Logger.DebugWriteLine("[Vampire] Search deadline reached. Reassessing the current offer.");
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
            return expected.WorldActive == observed.WorldActive && expected.DomainActive == observed.DomainActive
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
            if (Ranks.Contains(step.Source))
            {
                if (materials.Count != 2 || Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Xyz) == 0
                    || materials.Any(c => c.Level <= 0 || (step.Source == Beatrice
                        ? c.Level != 6 || c.IsCode(Shadow)
                        : c.Owner != 1 && c.Level != (step.Source == ZombieVampire ? 8 : 6))))
                    return false;
            }
            else
            {
                if (Util.GetLinkMaterials(materials, NamedCard.Get(step.Source).Level, materials.Count, materials.Count).Count == 0
                    || step.Zone < 0 || (Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Link) & (1 << step.Zone)) == 0)
                    return false;
                AI.SelectPlace(1 << step.Zone);
            }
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
            _beforeLife = Bot.LifePoints;
            _link = 0;
            if (selected.Kind != ExecutorType.Activate)
                _expected = _decision.Predicted;
            Logger.DebugWriteLine("[Vampire] Chose " + selected.Kind + " " + selected.Source + " " + selected.Mode
                + " target " + selected.Target + " mill " + selected.Mill + " payment " + selected.Pay + " from " + selected.PayFrom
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
            ResetAction();
            _expected = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                if (resolving == null || resolving.ActivatePlayer != 0 || !resolving.IsActivateCode(Ghost))
                    _used |= (_used & Use.Normal) != 0 ? Use.ExtraNormal : Use.Normal;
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
            RetireMenu();
            if (player != 0)
            {
                _expected = null;
                if (_pending != null && _pending.First.Kind == ExecutorType.Activate)
                    _pending.Predicted = null;
                return;
            }
            if (card == null)
                return;
            if (_pending != null && _pending.First.Kind == ExecutorType.Activate && _link == 0
                && card.Id == _pending.First.Source)
                _link = Duel.CurrentChain.Count + 1;
            bool grave = card.Location == CardLocation.Grave || card.Location == CardLocation.Removed;
            switch (card.Id)
            {
                case Ghost:
                    _ghostSummonUsed |= grave;
                    _used |= grave ? Use.GhostSummon : Use.GhostSearch;
                    if (!grave) _paidGhost = 0;
                    break;
                case Familiar:
                    _familiarRevived |= grave;
                    _used |= grave ? Use.FamiliarRevive : Use.FamiliarSearch;
                    break;
                case Retainer:
                    _retainerRevived |= grave;
                    _used |= grave ? Use.RetainerRevive : Use.RetainerSearch;
                    break;
                case Banshee: _used |= Use.BansheeEffect; break;
                case Bloom: _used |= Use.BloomEffect; break;
                case Grace:
                    if (grave) _used |= Use.GraceRevive;
                    break;
                case ZombieVampire: _used |= Use.ZombieMill; break;
                case UniZombie:
                    if (_pending != null && _pending.First.Source == UniZombie)
                        _used |= _pending.First.Mode == Effect.Discard ? Use.UniDiscard : Use.UniSend;
                    break;
            }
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
                if (link.IsActivateCode((int)Floodgate.SwordsoulGrandmaster_Chixiao)
                    || (link.IsActivateCode((int)Floodgate.AdamancipatorRisenDragite, (int)Floodgate.BaronnedeFleur)
                        && link.ActivateDescription == Util.GetStringId(link.ActivateId, 1)))
                    _spentNegates.Add(link.ActivateId);
                return;
            }
            bool negated = Duel.IsCurrentSolvingChainNegated();
            if (link.IsActivateCode(UniZombie))
                _used |= link.ActivateDescription == Util.GetStringId(UniZombie, 0) ? Use.UniDiscard : Use.UniSend;
            if (link.IsActivateCode(Scarlet) && link.ActivateDescription == Util.GetStringId(Scarlet, 0))
                _used |= Use.ScarletRevive;
            if (link.IsActivateCode(Sucker))
                _used |= link.ActivateDescription == Util.GetStringId(Sucker, 1) ? Use.SuckerDraw : Use.SuckerGive;
            if (!negated)
            {
                if (link.IsActivateCode(Domain) && (link.ActivateDescription == Util.GetStringId(Domain, 0)
                    || (_pending != null && _pending.First.Source == Domain && _pending.First.Mode == Effect.ExtraNormal)))
                    _used |= Use.DomainPaid;
                if (link.IsActivateCode(Desire)) _used |= Use.DesireEffect;
                if (link.IsActivateCode(Bloom)) _used |= Use.ZombieOnly;
                if (link.IsActivateCode(Shadow) && _shadowAttacker != null)
                    _used |= Use.ShadowAttack;
                if (link.IsActivateCode(UniZombie) && link.ActivateDescription == Util.GetStringId(UniZombie, 1))
                    _used |= Use.ZombieAttack;
            }
            if (_pending != null && _link == Duel.SolvingChainIndex && link.IsActivateCode(_pending.First.Source))
            {
                var m = _pending.First;
                _expected = negated ? null : _pending.Predicted;
                if (m.Pay != 0 && !_pending.CostObserved && (!negated || m.Source == OneForOne
                    || m.Source == Familiar || m.Source == Retainer))
                    Logger.DebugWriteLine("[Vampire] Expected payment absent. Recheck the next menu.");
                if (m.Life != 0 && _beforeLife - Bot.LifePoints != m.Life)
                    Logger.DebugWriteLine("[Vampire] LP changed during this chain. Recheck costs.");
                if (negated)
                    Logger.DebugWriteLine("[Vampire] Negated. Replan with observed costs.");
                ResetAction();
            }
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
            if (card == _shadowAttacker)
                _shadowAttacker = null;
            if (currentControler != 0 || previousControler != 0)
                return;
            if (_pending != null && card.Id == _pending.First.Pay && (CardLocation)previousLocation == _pending.First.PayFrom
                && (currentLocation == (int)CardLocation.Grave || currentLocation == (int)CardLocation.Removed))
            {
                _pending.CostObserved = true;
                Logger.DebugWriteLine("[Vampire] Observed payment " + card.Id + " to " + (CardLocation)currentLocation);
            }
            ChainInfo link = RouteLink();
            if (link == null)
                return;
            if (link.IsActivateCode(Ghost) && link.ActivateLocation == CardLocation.MonsterZone
                && Duel.SolvingChainIndex == 0 && currentLocation == (int)CardLocation.Grave)
                _paidGhost = card.Id;
            if (Duel.SolvingChainIndex == 0 || currentLocation != (int)CardLocation.MonsterZone)
                return;
            if (link.IsActivateCode(Familiar, Retainer) && link.ActivateId == card.Id
                && previousLocation == (int)CardLocation.Grave)
                _banishOnLeave.Add(card);
            if (link.IsActivateCode(Shadow))
                _shadowAttacker = card;
            if (link.IsActivateCode(Scarlet) && link.ActivateDescription == Util.GetStringId(Scarlet, 0))
                _cannotAttack.Add(card);
        }

        public override void OnChainEnd()
        {
            ResetAction();
            _paidGhost = 0;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            ResetAction();
            _expected = null;
            _used = Use.None;
            _paidGhost = _summons = _specials = 0;
            _familiarRevived = _retainerRevived = _ghostSummonUsed = false;
            _usedNegate = _usedBanish = false;
            _cannotAttack.Clear();
            _shadowAttacker = null;
            _spentNegates.Clear();
            if (Duel.Turn <= 1)
            {
                _validated = false;
                _banishOnLeave.Clear();
            }
            base.OnNewTurn();
        }

        private Step Pending(int source)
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
            Step m = Pending(source);
            if (m == null)
                return null;
            bool solving = Duel.SolvingChainIndex != 0;
            if (!solving && hint == HintMsg.ToGrave && (source == OneForOne || source == Familiar || source == Retainer))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Pay && c.Location == m.PayFrom
                    && (m.PayZone < 0 || c.Sequence == m.PayZone));
            if (!solving && hint == HintMsg.Faceup && (source == UniZombie || source == Desire))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Target
                    && c.Location == CardLocation.MonsterZone && c.Sequence == m.Zone);
            if (!solving && hint == HintMsg.SpSummon && (source == Mezuki || source == Desire))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Target && c.Location == CardLocation.Grave);
            if (!solving || (_pending.Predicted == null && source != Desire))
                return null;
            if (hint == HintMsg.ToGrave && m.Mill != 0)
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Mill && c.Location == CardLocation.Deck);
            if ((source == Desire && m.Option == 1 && hint == HintMsg.ToGrave)
                || (source == UniZombie && m.Mode == Effect.Discard && cards.All(c => c.Location == CardLocation.Hand)))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Pay && c.Location == m.PayFrom
                    && (m.PayZone < 0 || c.Sequence == m.PayZone));
            if ((source == Ghost && hint == HintMsg.Summon) || (source == OneForOne && hint == HintMsg.SpSummon))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Target && c.Location == m.TargetFrom);
            return null;
        }

        private bool WorldActive()
        {
            return Bot.HasInSpellZone(CardId.World, true, true) || Enemy.HasInSpellZone(CardId.World, true, true);
        }

        private bool GraveLocked()
        {
            return Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                || Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true);
        }

        private bool BansheeEffect()
        {
            if (!Ready() || WorldActive() || !Live(World))
                return false;
            if (Card.Location == CardLocation.Grave)
                return !GraveLocked();
            if (Card.Location != CardLocation.MonsterZone)
                return false;
            if (Respond() && Util.IsChainTargetOnly(Card))
                return true;
            if (Hand(World) && Duel.Player == 0)
                return false;
            // Do not remove the only blocker when Shifter has shut off both
            // Bloom and the graveyard plan. Recheck if the opponent targets it.
            return CanMill() || Bot.GetMonsterCount() > 1 || Grave(Doomking);
        }

        private bool CanMill()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
        }

        private int EnemyTributes()
        {
            if (!Bot.HasInMonstersZone(CardId.Sucker, notDisabled: true, faceUp: true))
                return 0;
            return Enemy.GetFaceupMonsters().Count(c => c.HasRace(CardRace.Zombie) || WorldActive());
        }

        private static bool Expendable(ClientCard c)
        {
            return c.Owner == 1 || c.IsCode(CardId.Linkuriboh, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.UniZombie, CardId.Banshee, CardId.Bloom, CardId.Mezuki);
        }

        private int CheapBodies()
        {
            return Bot.GetMonsters().Count(c => Expendable(c) && c.Level != 6);
        }

        // Recalculate the mill from actual resources. After a lost search,
        // Burial/Uni-Zombie may start a fresh line with either servant.
        private int MillTarget()
        {
            if (Field(CardId.Sucker) && Grave(CardId.Scarlet) && Bot.HasInDeck(CardId.Mezuki) && Duel.Player == 0)
                return CardId.Mezuki;
            if (!WorldActive() && !Hand(CardId.World) && !Grave(CardId.Banshee) && Bot.HasInDeck(CardId.Banshee) && Bot.HasInDeck(CardId.World))
                return CardId.Banshee;
            if (WorldActive() && !Field(CardId.Doomking) && !Grave(CardId.Doomking) && Bot.HasInDeck(CardId.Doomking))
                return Bot.HasInDeck(CardId.Bloom) && Bot.GetMonstersInMainZone().Count < 5 ? CardId.Bloom : CardId.Doomking;
            if (Bot.HasInDeck(CardId.Mezuki) && Bot.Graveyard.Any(c => c.IsCode(CardId.Scarlet, CardId.Doomking, CardId.Grace, CardId.Voivode, CardId.Sucker)))
                return CardId.Mezuki;
            if (!_familiarRevived && !Grave(CardId.Familiar) && Bot.HasInDeck(CardId.Familiar) && CanFeedServant())
                return CardId.Familiar;
            if (!_retainerRevived && !Grave(CardId.Retainer) && Bot.HasInDeck(CardId.Retainer) && CanFeedServant())
                return CardId.Retainer;
            if (!Grave(CardId.Ghost) && Bot.HasInDeck(CardId.Ghost) && (Hand(CardId.Shadow) || Hand(CardId.Voivode) || Hand(CardId.Scarlet)))
                return CardId.Ghost;
            if (Bot.HasInDeck(CardId.Mezuki)) return CardId.Mezuki;
            return Bot.HasInDeck(CardId.Bloom) ? CardId.Bloom : 0;
        }

        private bool DomainEffect()
        {
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Domain) && Ready();
            if (ActivateDescription == Util.GetStringId(CardId.Domain, 1))
                return true;
            return Ready() && Bot.LifePoints > 1000 && Bot.Hand.Any(c => c.IsMonster() && c.HasSetcode(0x8e));
        }

        private bool SuckerEffect()
        {
            if (!Ready() || Bot.Deck.Count == 0)
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Sucker, 1))
                return true;
            // Revive a monster on the opponent's side only with a tribute
            // lined up. Sucker itself turns that monster into a Zombie.
            return ActivateDescription == Util.GetStringId(CardId.Sucker, 0) && Duel.Player == 0
                && Grave(CardId.Ghost) && !_ghostSummonUsed && Bot.LifePoints > 500 && EnemyTributes() == 0
                && (Hand(CardId.Shadow) || Hand(CardId.Scarlet) && HasScarletTarget() || Hand(CardId.Voivode) && CheapBodies() > 0);
        }

        private bool GhostEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch() && CanMill();
            if (Card.Location != CardLocation.Grave || Bot.LifePoints <= 500 || _ghostSummonUsed || GraveLocked())
                return false;
            int opposing = EnemyTributes();
            int available = opposing + CheapBodies();
            bool canSummon = (Hand(CardId.Voivode) && available >= 2) || (available >= 1
                && (Hand(CardId.Shadow) || (Hand(CardId.Scarlet) && HasScarletTarget() && Bot.LifePoints > 1500)));
            if (Duel.Player == 1)
            {
                if (Hand(Voivode) && WorldActive() && Field(Sucker) && opposing < 2
                    && !Bot.GetFaceupMonsters().Any(c => c.IsCode(Sucker) && Util.IsChainTargetOnly(c)))
                    return false;
                return canSummon && (opposing > 0 || (Hand(CardId.Voivode) && Enemy.Graveyard.Any(c => c.IsMonster())));
            }
            // A quick-effect offer can arrive after Domain resolves but before
            // the next idle packet refreshes SummonableCards. The extra Normal
            // Summon survives even if Domain has already left the field.
            if ((_used & (Use.DomainPaid | Use.ExtraNormal)) == Use.DomainPaid)
                return false;
            if (Hand(Shadow) && !EnemyBoard() && (_used & Use.DomainPaid) == 0
                && Bot.LifePoints > 500 && (Hand(Domain) || Field(Domain)))
                return false;
            if (Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Shadow, CardId.Scarlet, CardId.Voivode)))
                return false;
            if (WorldActive() && Field(CardId.Sucker) && opposing == 0 && Hand(CardId.Voivode))
                return false;
            // A quick Normal Summon resolving in the middle of a chain
            // misses Shadow Vampire's optional "when" trigger.
            if (DefaultCheckWhetherBotCanSearch() && Bot.LifePoints > 1000
                && ((!_retainerRevived && Grave(CardId.Retainer)) || (!_familiarRevived && Grave(CardId.Familiar))) && CanFeedServant())
                return false;
            return canSummon && Duel.CurrentChain.Count == 0;
        }

        // Preserve the Ghost + Familiar pair for Sucker. Recheck the field between
        // prompts so removing Zombie World puts the ordinary Shadow route back in play.
        private bool CanPrepareSucker()
        {
            return Duel.Player == 0 && !_ghostSummonUsed && (WorldActive() || Hand(World)) && Field(CardId.Ghost)
                && !Field(CardId.Sucker) && Bot.HasInExtra(CardId.Sucker) && Bot.LifePoints > (Field(CardId.Familiar) ? 500 : 1000)
                && DefaultCheckWhetherBotCanSearch() && Live(CardId.Voivode);
        }

        private bool HoldVoivode()
        {
            return (WorldActive() || Hand(World)) && Hand(CardId.Voivode) && Bot.LifePoints > 500 && !_ghostSummonUsed
                && (Bot.HasInMonstersZone(CardId.Sucker, notDisabled: true, faceUp: true) && Grave(CardId.Ghost)
                    || Field(CardId.Ghost) && Field(CardId.Familiar) && Bot.HasInExtra(CardId.Sucker));
        }

        private bool CanFeedServant()
        {
            return !HoldVoivode() && (Bot.Hand.Any(c => c.HasSetcode(0x8e)) || Field(CardId.Ghost) || Field(CardId.Domain));
        }

        private bool ServantEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.LifePoints > 500 && DefaultCheckWhetherBotCanSearch();
            if (Card.Location != CardLocation.Grave || !CanFeedServant() || !CanMill() || GraveLocked())
                return false;
            if (Card.IsCode(CardId.Familiar) ? _familiarRevived : _retainerRevived)
                return false;
            if (Card.IsCode(CardId.Retainer) && CanPrepareSucker() && !_familiarRevived
                && Grave(CardId.Familiar) && (Hand(CardId.Scarlet) || Hand(CardId.Grace)))
                return false;
            return Bot.LifePoints > 500 && (DefaultCheckWhetherBotCanSearch() || Field(CardId.Ghost) && Hand(CardId.Shadow));
        }

        private bool HasScarletTarget()
        {
            return Bot.Graveyard.Any(c => c.IsMonster() && c.HasSetcode(0x8e) && !c.IsCode(CardId.Scarlet));
        }

        private bool ScarletEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Scarlet, 1))
                return true;
            // Keep the revive for after Mezuki brings Scarlet back with
            // Sucker present on the Domain + Familiar line.
            return Bot.LifePoints > 1000 && HasScarletTarget()
                && !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Familiar) && c.Level == 6 && Grave(CardId.Grace));
        }

        private bool VoivodeEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CheapBodies() >= 2;
            if (ActivateDescription == Util.GetStringId(CardId.Voivode, 1))
                return Respond();
            return ActivateDescription == Util.GetStringId(CardId.Voivode, 0)
                || (Duel.CurrentChain.Count == 0 && Enemy.Graveyard.Any(c => c.IsMonster()));
        }

        private bool DoomkingEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Phase == DuelPhase.Standby;
            if (Respond())
                return !_usedNegate || (!_usedBanish && (Enemy.GetMonsterCount() > 0 || Enemy.Graveyard.Any(c => c.IsMonster())));
            // A friendly Zombie can also trigger Doomking. Only chain to it
            // while the banish option remains and an opposing body exists.
            return !_usedBanish && Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null
                && Enemy.GetMonsterCount() > 0;
        }

        private int FrauleinPayment(int ours, int theirs, bool inflictsDamage)
        {
            // The script announces multiples of 100 up to 3000. Keep at least
            // one LP. Re-evaluate the actual battle at damage calculation.
            int limit = Math.Min(3000, (Bot.LifePoints - 1) / 100 * 100);
            if (limit <= 0)
                return 0;
            long deficit = (long)theirs - ours;
            if (inflictsDamage && Enemy.LifePoints > 0)
            {
                long lethal = deficit + Enemy.LifePoints;
                if (lethal <= 0)
                    return 0;
                if (lethal <= limit)
                    return (int)((lethal + 99) / 100 * 100);
            }
            return deficit >= 0 && deficit < limit ? (int)(deficit / 100 + 1) * 100 : 0;
        }

        private bool FrauleinEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || ActivateDescription == Util.GetStringId(CardId.Fraulein, 2))
                return true;
            ClientCard ours = Bot.BattlingMonster;
            ClientCard theirs = Enemy.BattlingMonster;
            if (ours == null || theirs == null || !ours.HasRace(CardRace.Zombie))
                return false;
            int payment = FrauleinPayment(ours.GetDefensePower(), theirs.GetDefensePower(), theirs.IsAttack());
            if (payment == 0)
                return false;
            AI.SelectNumber(payment);
            return true;
        }

        private bool UniEffect()
        {
            if (!Ready() || !CanMill())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.UniZombie, 0))
            {
                if (Hand(Bloom) && !WorldActive() && !Hand(Banshee) && Bot.HasInDeck(Banshee)
                    && (_used & Use.UniSend) == 0 && Live(World))
                    return false;
                return Bot.Hand.Any(c => c.IsCode(CardId.Grace, CardId.Mezuki, CardId.Banshee, CardId.Bloom,
                    CardId.Doomking, CardId.Familiar, CardId.Retainer));
            }
            return ActivateDescription == Util.GetStringId(CardId.UniZombie, 1) && MillTarget() != 0;
        }

        private bool WantLevel()
        {
            return (Field(CardId.Ghost) && !_familiarRevived && Bot.HasInDeck(CardId.Familiar))
                || (Field(CardId.Familiar) && !Grave(CardId.Grace) && Bot.HasInDeck(CardId.Grace))
                || (!_retainerRevived && Bot.HasInDeck(CardId.Retainer) && CanFeedServant());
        }

        private bool DesireEffect()
        {
            return Ready() && CanMill() && (WantLevel() || (CheapBodies() > 0
                && (Grave(CardId.Scarlet) || Grave(CardId.Voivode) || Grave(CardId.Grace) || Grave(CardId.Sucker))));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available & 31;
                foreach (int i in infiniteImpermanenceNegatedColumns)
                    if (i >= 0 && i < 5)
                        safe &= ~(1 << i);
                if (safe != 0)
                    return safe;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        // Use the current race. Zombie World may have left play or a
        // different continuous effect may override it before the attack.
        private bool CanBattleWith(ClientCard attacker)
        {
            return attacker != null && attacker.Controller == 0 && attacker.IsFaceup()
                && !_cannotAttack.Contains(attacker)
                && ((_used & Use.ShadowAttack) == 0 || attacker == _shadowAttacker)
                && ((_used & Use.ZombieAttack) == 0 || attacker.HasRace(CardRace.Zombie));
        }

        // A natural finish needs no Fraulein. Prefer the least LP spent,
        // then the most damage. Actual payment waits for damage calculation.
        private ClientCard FinishingTarget(IEnumerable<ClientCard> attackers, IList<ClientCard> defenders,
            out ClientCard best)
        {
            best = null;
            if (Enemy.LifePoints <= 0)
                return null;
            ClientCard target = null;
            int cheapest = int.MaxValue, damage = 0;
            foreach (var attacker in attackers.Where(c => c.IsAttack() && CanBattleWith(c)))
            {
                foreach (var defender in defenders.Where(c => c.IsFaceup() && c.IsAttack()))
                {
                    attacker.RealPower = attacker.GetAttackPower();
                    defender.RealPower = GetBattleTargetPower(defender);
                    if (!OnPreBattleBetween(attacker, defender))
                        continue;
                    int dealt = attacker.RealPower - defender.RealPower;
                    int cost = Math.Max(0, attacker.RealPower - attacker.GetAttackPower());
                    if (dealt < Enemy.LifePoints || cost > cheapest || (cost == cheapest && dealt <= damage))
                        continue;
                    best = attacker;
                    target = defender;
                    cheapest = cost;
                    damage = dealt;
                }
            }
            return target;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            var available = attackers.Where(c => !c.Attacked && CanBattleWith(c)).ToList();
            var direct = available.Where(c => c.CanDirectAttack && c.IsAttack() && c.Attack >= Enemy.LifePoints
                && Enemy.LifePoints > 0).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (direct != null)
                return AI.Attack(direct, null);
            // The generic empty-field fallback automatically uses the last
            // attacker. Do not let it select a restricted monster.
            if (defenders.Count == 0 && available.Count < attackers.Count)
            {
                var next = available.LastOrDefault(c => c.CanDirectAttack);
                if (next != null)
                    return AI.Attack(next, null);
                if (Duel.BattlePhase.CanMainPhaseTwo)
                    return AI.ToMainPhase2();
                if (Duel.BattlePhase.CanEndPhase)
                    return AI.ToEndPhase();
            }
            ClientCard best;
            var target = FinishingTarget(available, defenders, out best);
            return target != null ? AI.Attack(best, target) : base.OnBattle(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (!CanBattleWith(attacker))
                return null;
            // A replay continues a declared attack, even if marked spent.
            ClientCard best;
            var target = FinishingTarget(new[] { attacker }, defenders, out best);
            return target != null ? AI.Attack(attacker, target) : base.OnSelectAttackTarget(attacker, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            if (!CanBattleWith(attacker))
                return cancelable ? new List<ClientCard>() : null;
            ClientCard best;
            var target = FinishingTarget(new[] { attacker }, legalTargets, out best);
            return target != null && target != preferred ? new List<ClientCard> { target } : null;
        }

        public override bool OnSelectBattleReplay()
        {
            return CanBattleWith(Bot.BattlingMonster) && base.OnSelectBattleReplay();
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (attacker.Controller == 0 && !CanBattleWith(attacker))
                return false;
            if (!base.OnPreBattleBetween(attacker, defender))
                return false;
            if (attacker.Controller == 0 && defender.IsFaceup() && attacker.HasRace(CardRace.Zombie)
                && !defender.IsMonsterHasPreventActivationEffectInBattle()
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(Fraulein) && !DefaultCheckWhetherCardIsNegated(c)))
                attacker.RealPower += FrauleinPayment(attacker.RealPower, defender.RealPower, defender.IsAttack());
            return true;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Familiar || cardId == CardId.Retainer || cardId == CardId.Bloom)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool LinkOne()
        {
            ClientCard material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Level == 1
                && (c.IsCode(CardId.Bloom) || (c.IsCode(CardId.Familiar) && !_familiarRevived && CanFeedServant())));
            if (material == null || (_used & Use.ZombieOnly) != 0 || HoldVoivode()
                || (Hand(Ghost) && (_used & (Use.GhostSearch | Use.Normal)) == 0 && Field(Familiar)))
                return false;
            AI.SelectMaterials(material, HintMsg.LinkMaterial);
            return true;
        }

        private bool Rank(int level)
        {
            // Both Vampire Xyz monsters accept stolen monsters with a
            // Level. Beatrice needs two actual sixes.
            bool stolen = !Card.IsCode(CardId.Beatrice);
            if (!stolen && (_used & Use.ZombieOnly) != 0)
                return false;
            List<ClientCard> pair = Bot.GetFaceupMonsters()
                .Where(c => c.Level == level || (stolen && c.Owner == 1 && c.Level > 0))
                .Where(c => !c.IsCode(CardId.Shadow) || Card.IsCode(CardId.Sheridan, CardId.ZombieVampire))
                .OrderBy(c => c.Owner == 1 ? 0 : c.IsCode(CardId.Familiar, CardId.Grace) ? 1 : c.IsCode(CardId.Doomking) ? 3 : 2)
                .Take(2).ToList();
            if (pair.Count != 2 || (level == 8 && pair.Any(c => c.IsCode(CardId.Doomking)) && WorldActive()))
                return false;
            AI.SelectMaterials(pair, HintMsg.XyzMaterial);
            return true;
        }

        private bool MakeSucker()
        {
            if (Field(CardId.Sucker))
                return false;
            List<ClientCard> zombies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && (Expendable(c) || c.IsCode(CardId.Shadow, CardId.Scarlet, CardId.Grace))).ToList();
            bool domainRoute = zombies.Any(c => c.IsCode(CardId.Familiar) && c.Level == 6)
                && Field(CardId.Grace) && Field(CardId.Shadow) && Field(CardId.Scarlet);
            if (HoldVoivode())
                zombies = zombies.Where(c => c.IsCode(CardId.Ghost, CardId.Familiar)).ToList();
            else if (domainRoute)
                zombies = zombies.Where(c => c.IsCode(CardId.Shadow, CardId.Scarlet)).ToList();
            else
            {
                if (zombies.Count(c => c.Level == 6) >= 2 && Bot.HasInExtra(CardId.Beatrice))
                    zombies.RemoveAll(c => c.Level == 6);
                if (zombies.Any(c => c.IsCode(CardId.Ghost)) && !_retainerRevived && Grave(CardId.Retainer) && CanFeedServant())
                    return false;
            }
            List<ClientCard> materials = zombies.OrderBy(c => c.Attack).Take(2).ToList();
            if (materials.Count < 2)
                return false;
            AI.SelectMaterials(materials, HintMsg.LinkMaterial);
            return true;
        }

        private bool MakeYukiOnna()
        {
            if (!Field(CardId.Sucker) || (WorldActive() && Grave(CardId.Ghost) && (Hand(CardId.Shadow) || Hand(CardId.Voivode) || Hand(CardId.Scarlet))))
                return false;
            List<ClientCard> bodies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && c.IsCode(CardId.Sucker, CardId.Scarlet, CardId.Shadow, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.UniZombie, CardId.Mezuki))
                .OrderByDescending(c => c.IsCode(CardId.Sucker)).ThenBy(c => c.Attack).Take(3).ToList();
            if (bodies.Count != 3 || !bodies[0].IsCode(CardId.Sucker))
                return false;
            AI.SelectMaterials(bodies, HintMsg.LinkMaterial);
            return true;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // The core includes legal opposing Zombies only while Sucker's
            // continuous effect applies. Preserve the Level 6 made by Desire.
            bool full = Bot.MonsterZone.Take(5).All(c => c != null);
            Func<ClientCard, bool> freesZone = c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c.Sequence >= 0 && c.Sequence < 5;
            Step action = Pending(Ghost);
            if (action == null && _pending != null && _pending.First.Kind == ExecutorType.Summon)
                action = _pending.First;
            if (action != null && action.Tributes != null)
            {
                var wanted = cards.Where(c => c.Controller == 0 && action.Tributes.Contains(c.Sequence))
                    .Concat(cards.Where(c => c.Controller == 1).OrderByDescending(c => c.IsFaceup() ? c.Attack : 0)
                        .Take(action.Option)).Distinct().ToList();
                if (wanted.Count == action.Tributes.Length + action.Option && wanted.Count <= max
                    && (!full || wanted.Any(freesZone)) && AI.IsValidTributeSelection(wanted, min, max))
                    return wanted;
            }
            var ordered = cards.Distinct().OrderBy(c => c.Controller == 1 ? 0 : c.Level == 6 ? 4 :
                c.IsCode(CardId.Familiar, CardId.Retainer) ? 1 : Expendable(c) ? 2 : 3)
                .ThenBy(c => c.Controller == 1 ? (c.IsFaceup() ? -c.Attack : 0) : c.Attack).ToList();
            if (!full)
                return AI.FindTributeSelection(ordered, min, max);

            // The offered list can change after the plan. Check each release
            // using the server's actual tribute weights. All stock Normal
            // Summons use at most two bodies, including Ghost's quick summon.
            foreach (ClientCard local in ordered.Where(freesZone))
            {
                var one = new List<ClientCard> { local };
                if (AI.IsValidTributeSelection(one, min, max))
                    return one;
                if (max < 2)
                    continue;
                foreach (ClientCard other in ordered.Where(c => c != local))
                {
                    var pair = new List<ClientCard> { local, other };
                    if (AI.IsValidTributeSelection(pair, min, max))
                        return pair;
                }
            }
            return cancelable ? new List<ClientCard>() : null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                int choice = -1;
                if (link.IsActivateCode(CardId.Desire))
                {
                    var planned = Pending(Desire);
                    choice = options.IndexOf(Util.GetStringId(CardId.Desire,
                        planned == null ? (WantLevel() ? 0 : 1) : planned.Option));
                }
                if (link.IsActivateCode(CardId.Bloom))
                    choice = options.IndexOf(1152); // Special Summon instead of adding to hand.
                if (link.IsActivateCode(CardId.Doomking))
                {
                    bool friendly = Duel.SolvingChainIndex >= 2
                        && Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2].ActivatePlayer == 0;
                    int negate = options.IndexOf(Util.GetStringId(CardId.Doomking, 1));
                    int banish = options.IndexOf(Util.GetStringId(CardId.Doomking, 2));
                    choice = friendly || negate < 0 ? banish : negate;
                    if (choice >= 0)
                    {
                        if (choice == negate) _usedNegate = true;
                        if (choice == banish) _usedBanish = true;
                    }
                }
                if (choice >= 0)
                    return choice;
            }
            return base.OnSelectOption(options);
        }

        private int GhostSearch()
        {
            if (_paidGhost == Grace && Grave(Grace) && Bot.LifePoints > 2000
                && !Hand(Scarlet) && Bot.HasInDeck(Scarlet))
                return Scarlet;
            if (_paidGhost == Domain || _paidGhost == Domination || _paidGhost == Desire
                || (_paidGhost == Familiar && (_used & Use.FamiliarSearch) != 0))
                return Shadow;
            if (WorldActive() && Field(CardId.Sucker) && !Hand(CardId.Voivode))
                return CardId.Voivode;
            if (CanPrepareSucker() && !_familiarRevived && Grave(CardId.Familiar))
                return Bot.HasInDeck(CardId.Scarlet) ? CardId.Scarlet : CardId.Grace;
            return Field(CardId.Familiar) || Hand(CardId.Grace) || !Live(CardId.Scarlet) || Bot.LifePoints <= 3500 ? CardId.Shadow : CardId.Grace;
        }

        private int FamiliarSearch()
        {
            if ((WorldActive() || Hand(World)) && (Field(Sucker) || CanPrepareSucker() && Field(Familiar)))
                return Voivode;
            if (Field(Linkuriboh) && Grave(Retainer) && !_retainerRevived && Searchable(Desire)
                && Searchable(Voivode) && Bot.HasInExtra(Sucker))
                return Voivode;
            if ((_used & Use.DomainPaid) != 0 && !Hand(Ghost) && !Field(Ghost))
                return Shadow;
            if (!_ghostSummonUsed && Grave(CardId.Ghost))
                return !Hand(CardId.Shadow) ? CardId.Shadow : CardId.Voivode;
            if (!Field(CardId.Ghost) && !Hand(CardId.Ghost) && !Grave(CardId.Ghost))
                return CardId.Ghost;
            return !Hand(CardId.Shadow) ? CardId.Shadow : CardId.Fraulein;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards == null || cards.Count == 0 || min > max || max < 1 || Duel.IsCurrentSolvingChainNegated())
                return null;
            if (min <= 1)
            {
                var planned = PlannedSelection(source, cards, hint);
                if (planned != null)
                    return new List<ClientCard> { planned };
            }
            if (source == CardId.Ghost)
            {
                if (hint == HintMsg.Summon)
                    return Prefer(cards, min, max, EnemyTributes() >= 2 ? Voivode : Grave(Grace) && Hand(Scarlet)
                        && Bot.LifePoints > 1000 ? Scarlet : Shadow, Scarlet, Voivode, Ghost);
                if (hint == HintMsg.AddToHand)
                    return Prefer(cards, min, max, GhostSearch(), CardId.Shadow, CardId.Scarlet, CardId.Voivode, CardId.Fraulein);
                if (hint == HintMsg.ToGrave)
                {
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, _retainerRevived || _paidGhost == Domain ? Familiar : Retainer, Familiar, Retainer);
                    IList<ClientCard> payment;
                    if (CanPrepareSucker() && !_familiarRevived && Hand(Familiar))
                        payment = Prefer(cards, min, max, Familiar, Retainer, Grace, Ghost);
                    else if (Field(Domain) && (_used & Use.DomainPaid) != 0 && !_familiarRevived)
                        payment = Prefer(cards, min, max, Domain, Grace, Retainer, Familiar, Ghost);
                    else
                        payment = Prefer(cards, min, max, Grace, Retainer, Ghost, Familiar, Domain, Fraulein,
                            Scarlet, Voivode, Shadow, Domination, Desire);
                    if (payment != null)
                        _paidGhost = payment[0].Id;
                    return payment;
                }
            }
            if (source == CardId.Familiar || source == CardId.Retainer)
            {
                if (hint == HintMsg.ToGrave)
                {
                    if (source == CardId.Retainer)
                        return Prefer(cards, min, max, CardId.Grace, CardId.Ghost, CardId.Domain, CardId.Familiar, CardId.Fraulein, CardId.Scarlet, CardId.Domination);
                    if (CanPrepareSucker())
                        return Prefer(cards, min, max, CardId.Scarlet, CardId.Grace, CardId.Retainer, CardId.Domain, CardId.Ghost);
                    return Prefer(cards, min, max, Field(CardId.Ghost) ? CardId.Ghost : CardId.Domain, CardId.Grace, CardId.Retainer, CardId.Ghost, CardId.Fraulein, CardId.Domination);
                }
                if (hint == HintMsg.AddToHand)
                {
                    if (source == CardId.Familiar)
                        return Prefer(cards, min, max, FamiliarSearch(), CardId.Shadow, CardId.Voivode, CardId.Scarlet, CardId.Ghost, CardId.Fraulein);
                    if (Hand(Scarlet) && Grave(Grace) && Grave(Ghost))
                        return Prefer(cards, min, max, Domination, Desire, Domain);
                    if (!Field(Domain) && !Hand(Domain) && (Hand(Shadow) || (!Grave(Ghost) && !Field(Ghost)
                        && Grave(Familiar) && !_familiarRevived)))
                        return Prefer(cards, min, max, Domain, Desire, Domination);
                    if ((_used & Use.DesireEffect) != 0)
                        return Prefer(cards, min, max, Domination, Domain, Desire);
                    int spell = !Hand(CardId.Desire) && (Field(CardId.Ghost) || Field(CardId.Familiar)) ? CardId.Desire
                        : !Field(CardId.Domain) && !Hand(CardId.Domain) && Hand(CardId.Ghost) ? CardId.Domain : CardId.Domination;
                    return Prefer(cards, min, max, spell, CardId.Domination, CardId.Desire, CardId.Domain);
                }
            }
            if (source == CardId.Desire)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, CardId.Ghost, CardId.Familiar, CardId.UniZombie, CardId.Retainer);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Scarlet, CardId.Voivode, CardId.Sucker, CardId.Grace, CardId.Familiar, CardId.Retainer);
                if (hint == HintMsg.ToGrave && cards.All(c => c.Location == CardLocation.Deck))
                {
                    int mill = Field(CardId.Ghost) && !_familiarRevived ? CardId.Familiar : Field(CardId.Familiar) ? CardId.Grace : CardId.Retainer;
                    return Prefer(cards, min, max, mill, CardId.Retainer, CardId.Grace, CardId.Familiar, CardId.Ghost);
                }
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, CardId.Ghost, CardId.Linkuriboh, CardId.Retainer, CardId.Familiar, CardId.UniZombie);
            }
            if (source == CardId.Linkuriboh && hint == HintMsg.Release)
                return Prefer(cards, min, max, CardId.Bloom);
            if (source == CardId.Sucker && hint == HintMsg.SpSummon && min <= 1 && max >= 1 && cards.Count > 0)
                return cards.OrderBy(c => c.Defense).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == CardId.Shadow)
            {
                if (Hand(Voivode) && Grave(Ghost) && !_ghostSummonUsed && !_retainerRevived)
                    return Prefer(cards, min, max, Retainer, Scarlet, Familiar);
                // After Domain's extra Normal Summon, Ghost is still a live
                // graveyard effect. Paying Scarlet to revive it would spend
                // 1000 LP without triggering its normal-summon search.
                bool revive = Grave(Grace) || Grave(Sucker) || (Grave(Ghost) && (_used & Use.DomainPaid) == 0);
                return Prefer(cards, min, max, revive ? Scarlet : Voivode, Scarlet, Grace, Voivode, Familiar, Retainer);
            }
            if (source == CardId.Scarlet && cards.Any(c => c.Controller == 0))
                return Prefer(cards, min, max, (Hand(Domination) || Bot.HasInSpellZone(Domination)) ? Grace : Sucker,
                    Shadow, Voivode, Fraulein, Familiar, Retainer, Ghost, Grace);
            if (source == CardId.Mezuki)
                return Prefer(cards, min, max, CardId.Scarlet, CardId.Doomking, CardId.Voivode, CardId.Sucker, CardId.Grace, CardId.Shadow, CardId.UniZombie, CardId.Familiar);
            if (source == CardId.Bloom)
                return Prefer(cards, min, max, WorldActive() ? CardId.Doomking : CardId.Shadow, CardId.Scarlet, CardId.Voivode, CardId.Fraulein, CardId.Grace);
            if (source == CardId.OneForOne)
            {
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, CardId.Banshee, CardId.Grace, CardId.Mezuki, CardId.Doomking, CardId.Bloom, CardId.Retainer, CardId.Familiar, CardId.Scarlet);
                return Prefer(cards, min, max, WorldActive() ? CardId.Bloom : CardId.Familiar, CardId.Familiar, CardId.Bloom);
            }
            if (source == CardId.UniZombie)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, CardId.UniZombie);
                if (cards.All(c => c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, CardId.Banshee, CardId.Mezuki, CardId.Doomking, CardId.Bloom, CardId.Grace, CardId.Retainer, CardId.Familiar);
            }
            if ((source == CardId.Burial || source == CardId.Beatrice || source == CardId.UniZombie)
                && cards.All(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, MillTarget(), CardId.Banshee, CardId.Bloom, CardId.Mezuki, CardId.Ghost, CardId.Retainer, CardId.Familiar);
            if (source == CardId.Voivode && hint == HintMsg.Release)
                return Prefer(cards, min, max, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.Linkuriboh);
            if (source == CardId.Voivode && hint == HintMsg.SpSummon && max > 0)
            {
                var revivals = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave)
                    .Distinct().OrderByDescending(c => c.Level > 0).ThenByDescending(c => c.Attack).Take(max).ToList();
                return revivals.Count >= Math.Max(1, min) ? revivals : null;
            }
            if (source == CardId.ZombieVampire && hint == HintMsg.SpSummon && min <= 1 && max > 0 && cards.Count > 0)
                return cards.OrderByDescending(c => c.IsCode(CardId.Doomking, CardId.Scarlet)).ThenByDescending(c => c.Attack).Take(1).ToList();
            if (source == CardId.Sheridan || source == CardId.YukiOnna || source == CardId.Doomking || source == CardId.Fraulein || source == CardId.Scarlet)
                return Threat(cards, min, max);
            return null;
        }
    }
}
