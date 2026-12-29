using System;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    [Deck("Pumpking", "AI_Pumpking")]
    public class PumpkingExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int PumpkingTheKingOfGraveGhosts = 81684048; // Pumpking the King of Grave Ghosts
            public const int EldlichTheGoldenLord = 95440946; // Eldlich the Golden Lord
            public const int DoomkingBalerdroch = 39185163; // Doomking Balerdroch
            public const int ArmyOfTheHaunted = 18078153; // Army of the Haunted
            public const int GreatMammothOfTheNetherworld = 80461466; // Great Mammoth of the Netherworld
            public const int ChangshiTheSpiridao = 76352503; // Changshi the Spiridao
            public const int VampireGrace = 40607210; // Vampire Grace
            public const int OfficiatingReverie = 49828011; // Officiating Reverie
            public const int StareOfTheSnakeHair = 54077752; // Stare of the Snake Hair
            public const int UniZombie = 49959355; // Uni-Zombie
            public const int Hublot = 29081251; // Hubrow, Founder of the Ominous Observers
            public const int Mezuki = 92826944; // Mezuki
            public const int GlowUpBloom = 92964816; // Glow-Up Bloom
            public const int GhostBelle = 73642296; // Ghost Belle & Haunted Mansion
            public const int AshBlossom = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int FoolishBurial = 81439173; // Foolish Burial
            public const int Terraforming = 73628505; // Terraforming
            public const int EctoplasmicFortification = 16734927; // Ectoplasmic Fortification
            public const int CallOfTheForgotten = 80749819; // Call of the Forgotten
            public const int DeltaOfInvitation = 3129133; // Delta of Invitation
            public const int VortexOfTime = 42138622; // Vortex of Time

            // Trap Cards
            public const int CallOfTheHaunted = 97077563; // Call of the Haunted
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int DominusImpulse = 40366667; // Dominus Impulse (Overframe 40366668)

            // Extra Deck
            public const int EldlichTheMadGoldenLord = 74889525; // Eldlich the Mad Golden Lord
            public const int FallenAngelOfTheGoldenLand = 43143567; // Fallen Angel of the Golden Land
            public const int Varudras = 70636044; // Varudras, the Final Bringer of the End Times
            public const int TheUndyingLegion = 43355214; // The Undying Legion
            public const int DhampirVampireSheridan = 32302078; // Dhampir Vampire Sheridan
            public const int EvolzarLars = 35103106; // Evolzar Lars
            public const int WollowFounderOfTheDrudgeDragons = 45935145; // Wollow, Founder of the Drudge Dragons
            public const int PumpkingTheGreatGhostKing = 17856505; // Pumpking the Great Ghost King
            public const int OfficiatorOfDoomSamuel = 76213610; // Officiator of Doom Samuel
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int FlyingMary = 95784714; // Flying Mary, the Wandering Ghost Ship

            // Other card references
            public const int UpstartGoblin = 70368879; // Upstart Goblin
            public const int VampireSucker = 37129797; // Vampire Sucker
            public const int GravityController = 23656668; // Gravity Controller
            public const int CrystalWingSynchroDragon = 50954680; // Crystal Wing Synchro Dragon
            public const int DarkMagician = 46986414; // Dark Magician
            public const int EternalSoul = 48680970; // Eternal Soul
        }

        // Open-state search. Client references stay in the dispatcher. Positions
        // own their card counts, occupied zones and overlay groups. The opponent
        // contributes only public pressure and target counts.
        private const int Pumpkin = CardId.PumpkingTheKingOfGraveGhosts, Lord = CardId.EldlichTheGoldenLord,
            King = CardId.DoomkingBalerdroch, Army = CardId.ArmyOfTheHaunted, Mammoth = CardId.GreatMammothOfTheNetherworld,
            Changshi = CardId.ChangshiTheSpiridao, Grace = CardId.VampireGrace, Reverie = CardId.OfficiatingReverie,
            Stare = CardId.StareOfTheSnakeHair, Uni = CardId.UniZombie, Hubrow = CardId.Hublot, Mezuki = CardId.Mezuki,
            Bloom = CardId.GlowUpBloom, Belle = CardId.GhostBelle, Ash = CardId.AshBlossom,
            Burial = CardId.FoolishBurial, Terra = CardId.Terraforming, Fort = CardId.EctoplasmicFortification,
            Forgotten = CardId.CallOfTheForgotten, Delta = CardId.DeltaOfInvitation, Vortex = CardId.VortexOfTime,
            Haunted = CardId.CallOfTheHaunted, Mad = CardId.EldlichTheMadGoldenLord, Angel = CardId.FallenAngelOfTheGoldenLand,
            Varudras = CardId.Varudras, Legion = CardId.TheUndyingLegion, Sheridan = CardId.DhampirVampireSheridan,
            Lars = CardId.EvolzarLars, Wollow = CardId.WollowFounderOfTheDrudgeDragons, Great = CardId.PumpkingTheGreatGhostKing,
            Samuel = CardId.OfficiatorOfDoomSamuel, LinkOne = CardId.Linkuriboh, Mary = CardId.FlyingMary, DeltaToken = 3129134;
        private const CardLocation Hand = CardLocation.Hand, Grave = CardLocation.Grave, DrawPile = CardLocation.Deck,
            Monster = CardLocation.MonsterZone, Spell = CardLocation.SpellZone, Extra = CardLocation.Extra;

        private static readonly Dictionary<int, int> MainCounts = new Dictionary<int, int>
        {
            { Pumpkin, 3 }, { Lord, 1 }, { King, 1 }, { Army, 1 }, { Mammoth, 1 }, { Changshi, 1 }, { Grace, 1 },
            { Reverie, 1 }, { Stare, 3 }, { Uni, 1 }, { Hubrow, 2 }, { Mezuki, 1 }, { Bloom, 2 }, { Belle, 2 },
            { Ash, 2 }, { CardId.MaxxC, 1 }, { Burial, 1 }, { Terra, 1 }, { Fort, 3 }, { Forgotten, 1 },
            { Delta, 3 }, { Vortex, 1 }, { Haunted, 3 }, { CardId.InfiniteImpermanence, 2 }, { 40366668, 1 }
        };
        private static readonly int[] Extras = { Mad, Angel, Varudras, Legion, Sheridan, Lars, Wollow, Great, Samuel, LinkOne, Mary };
        private static readonly int[] Normals = { Hubrow, Uni, Bloom, Mezuki, Ash, Belle };
        private static readonly int[] Revivals = { Pumpkin, Changshi, Hubrow, Stare, Mammoth, Army, Reverie, Grace,
            Lord, King, Mezuki, Ash, Great, Samuel, Legion, Sheridan, Wollow };
        private static readonly int[] NoCards = new int[0];

        [Flags]
        private enum Use : long
        {
            None = 0, Normal = 1, PumpkinHand = 2, Recruit = 4, StareHand = 8, Fortify = 16, Mill = 32,
            SendArmy = 64, ArmySummon = 128, Find = 256, Bounce = 512, SamuelRevive = 1024, Climb = 2048,
            HubrowMill = 4096, BloomEffect = 8192, GraceRevive = 16384, UniSend = 32768, UniDiscard = 65536,
            DeltaField = 131072, MakeToken = 262144, DeltaRecover = 524288, MaryRevive = 1048576,
            LordHand = 2097152, LordGrave = 4194304, AngelSummon = 8388608, AngelRecruit = 16777216,
            ReverieHand = 33554432, ReverieGrave = 67108864, ForgottenField = 134217728, ForgottenSend = 268435456,
            ZombieLock = 536870912, GraveLock = 1073741824, ZombieAttack = 1L << 31, XyzRemoval = 1L << 32,
            SkullBreak = 1L << 33, HairDisable = 1L << 34, MaryBreak = 1L << 35, SetLock = 1L << 36
        }

        private sealed class Step
        {
            public int Source, Target, Pay, Zone = -1, PayZone = -1, Slot = -1;
            public CardLocation From, TargetFrom, PayFrom;
            public ExecutorType Kind;
            public Use Effect;
            public bool Trigger;
            public int[] Materials;

            public Step(int source, CardLocation from, Use effect = Use.None, int target = 0,
                CardLocation targetFrom = 0, ExecutorType kind = ExecutorType.Activate)
            {
                Source = source;
                From = from;
                Effect = effect;
                Target = target;
                TargetFrom = targetFrom;
                Kind = kind;
            }

            public bool DiscardsOnResolution
            {
                get { return Effect == Use.UniDiscard || Effect == Use.PumpkinHand; }
            }

            public bool Matches(Step offer)
            {
                return offer != null && Source == offer.Source && From == offer.From && Kind == offer.Kind
                    && Effect == offer.Effect && (From != Monster || Slot < 0 || Slot == offer.Slot);
            }
        }

        private struct Body
        {
            public int Id, Level, Code, Power, Zone, Arrows, Attribute;
            public bool Zombie, Dark, FaceUp, Live, Attack, Xyz, Linked, Stolen, IsMonster;
            public int[] Materials;
        }

        private sealed class Conditions
        {
            public bool Search, Draw, NoDeck, NoGrave, Banish, BanishSpell, NoRemove, Drain, NoSpecial, DarkOnly, Winda;
            public bool Maxx, Fuwalos, Purulia, Meowls, Battle, Impulse, EnemyZombie, EnemyField, BreakLock, NeedLinks;
            public int Attributes = -1;
            public int EnemyLife, EnemyPower, EnemyBackrow, EnemyArrows, FreeExtra, OpposingGY, EnemyTargets, Negates;
            public readonly HashSet<int> NonRevive = new HashSet<int>();
            public readonly HashSet<int> Negated = new HashSet<int>();
            public readonly HashSet<int> OtherAttribute = new HashSet<int>();
            public readonly Dictionary<int, Body> Printed = new Dictionary<int, Body>();
            public readonly List<Step> Offers = new List<Step>();
        }

        private sealed class Position
        {
            public Conditions Rules;
            public Use Used, Events;
            public List<int> Hand, Deck, Extra, Grave, Removed, Set;
            public List<Body> Field;
            public bool DeltaActive, ForgottenActive, MarySpell, CanSpendDelta;
            public int Calls, ReadyCalls, SetCalls, Backrow, Life, Enemies, RemovedEnemies, Summons, Specials, Draws, Pressure, Risk;
            public int EmergencyCost, EmergencyZone = -1;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Removed = new List<int>(Removed);
                copy.Set = new List<int>(Set);
                copy.Field = new List<Body>(Field);
                return copy;
            }

            public bool Has(int id) { return Field.Any(b => b.FaceUp && b.Id == id); }
            public bool Active(int id) { return Field.Any(b => b.Live && b.Id == id); }
            public bool Spent(Use use) { return (Used & use) != 0; }
            public bool Available(int id) { return Hand.Contains(id) || Set.Contains(id); }
            public bool CanActivate(int id) { return !Rules.Negated.Contains(id) && (Set.Contains(id)
                || (Hand.Contains(id) && (Backrow > 0 || id == Delta || id == Forgotten))); }
            public bool Room() { return Field.Count(b => b.Zone < 5) < 5; }
            public int OrphanCalls() { return Calls - Field.Count(b => b.Linked); }
            public int Settable() { return Deck.Count(i => i == Haunted) + (Rules.NoGrave ? 0 : Grave.Count(i => i == Haunted)); }
            public bool CanUse(int id)
            {
                return !Rules.Negated.Contains(id) && !(Rules.Impulse && Rules.OtherAttribute.Contains(id));
            }

            public bool CanSpecial(int id, CardLocation from, bool freesMainZone = false)
            {
                Body body;
                if (!Rules.Printed.TryGetValue(id, out body) || !body.IsMonster || Rules.NoSpecial
                    || (Rules.Winda && Specials > 0) || (Rules.DarkOnly && !body.Dark)
                    || (Rules.Attributes != -1 && (Rules.Attributes & body.Attribute) == 0)
                    || (from == CardLocation.Deck && Rules.NoDeck)
                    || (from == CardLocation.Grave && (Rules.NoGrave || Rules.NonRevive.Contains(id))))
                    return false;
                if (!body.Zombie && (Spent(Use.ZombieLock) || (Spent(Use.SetLock) && from != CardLocation.Grave)
                    || (Spent(Use.GraveLock) && (from == CardLocation.Hand || from == CardLocation.Grave))))
                    return false;
                return from == CardLocation.Extra || freesMainZone || Room();
            }

            public int MainZone()
            {
                for (int i = 0; i < 5; i++)
                    if (!Field.Any(b => b.Zone == i))
                        return i;
                return -1;
            }

            public void Schedule(Use trigger) { Events |= trigger & ~Used; }
        }

        private sealed class Decision
        {
            public Step First;
            public Position Predicted;
            public int Score;
            public bool CostObserved;
        }

        private MainPhase _menu;
        private Decision _decision, _pending;
        private Position _expected;
        private Use _used;
        private int _link, _summons, _specials, _forgottenThrough, _setAtActivation;
        private ClientCard _forgottenSend, _armySet;
        private bool _validated, _compatible, _disconnected;
        private readonly object _requestLock = new object();
        private CancellationTokenSource _request;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);

        private bool ValidateDeck()
        {
            if (!Bot.DeckTrackingActive)
                return false;
            if (_validated)
                return _compatible;
            _validated = true;
            _compatible = MainCounts.Keys.Concat(Extras).Concat(new[] { DeltaToken }).All(id => NamedCard.Get(id) != null)
                && NamedCard.Get(Pumpkin).Level == 6 && NamedCard.Get(Pumpkin).Attack == 1950
                && NamedCard.Get(Great).HasType(CardType.Xyz) && NamedCard.Get(Samuel).Level == 6
                && NamedCard.Get(DeltaToken).HasType(CardType.Token) && NamedCard.Get(Mary).HasType(CardType.Link)
                && NamedCard.Get(Lord).Level == 10 && NamedCard.Get(Hubrow).Race == (int)CardRace.Zombie;
            var known = Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.GetSpells()).Concat(Bot.Graveyard)
                .Concat(Bot.Banished).Where(c => c.Owner != 1).Select(c => c.Id)
                .Concat(Bot.GetMonsters().SelectMany(c => c.Overlays)).ToList();
            if (!MainCounts.All(k => Bot.GetCardCountInDeck(k.Key) + known.Count(id => id == k.Key) == k.Value)
                || !Extras.Select(id => Bot.ExtraDeck.Count(c => c.Id == id)).SequenceEqual(new[] { 1, 1, 1, 2, 1, 1, 1, 3, 1, 1, 2 }))
                Logger.DebugWriteLine("[Pumpking] List differs from stock. Using tracked resources.");
            return _compatible;
        }

        private Use UniEffect(int description)
        {
            // Both effects target a face-up monster. The description identifies
            // which one was offered, including when both are still available.
            if (description == Util.GetStringId(Uni, 0))
                return Use.UniDiscard;
            if (description == Util.GetStringId(Uni, 1))
                return Use.UniSend;
            return Use.None;
        }

        private Step Offer(ClientCard card, ExecutorType kind, int desc)
        {
            if (card == null || card.Controller != 0)
                return null;
            int id = card.Id;
            CardLocation from = card.Location;
            if (kind == ExecutorType.Summon)
                return from == Hand && Normals.Contains(id) ? new Step(id, Hand, Use.Normal, kind: kind) : null;
            if (kind == ExecutorType.SpSummon)
                return from == Extra && id != Mad && Extras.Contains(id) ? new Step(id, Extra, kind: kind) : null;
            if (kind != ExecutorType.Activate || !OnPreActivate(card) || DefaultCheckWhetherCardIsNegated(card))
                return null;
            bool first = desc == -1 || desc == 0 || desc == Util.GetStringId(id, 0);
            bool second = desc == Util.GetStringId(id, 1);
            if (from == Hand && first)
            {
                if (id == Pumpkin) return new Step(id, Hand, Use.PumpkinHand);
                if (id == Stare) return new Step(id, Hand, Use.StareHand);
                if (id == Reverie) return new Step(id, Hand, Use.ReverieHand);
                if (id == Lord) return new Step(id, Hand, Use.LordHand);
            }
            if (from == Grave)
            {
                if (id == Lord && (first || second)) return new Step(id, Grave, Use.LordGrave);
                if (id == Mezuki && first) return new Step(id, Grave);
            }
            if ((from == Grave || from == Hand) && id == Army && first)
                return new Step(id, from, Use.ArmySummon);
            if (from == Monster && card.IsFaceup())
            {
                if (id == Uni)
                {
                    Use effect = UniEffect(desc);
                    return effect == Use.None ? null : new Step(id, Monster, effect) { Slot = card.Sequence };
                }
                if (id == Great && desc == Util.GetStringId(id, 2))
                    return new Step(id, Monster, Use.Bounce) { Slot = card.Sequence };
                if (first && card.IsCode(Samuel, Changshi, Sheridan, Mary))
                    return new Step(id, Monster, id == Samuel ? Use.SamuelRevive : id == Changshi ? Use.Mill
                        : id == Sheridan ? Use.XyzRemoval : Use.MaryRevive) { Slot = card.Sequence };
            }
            if (from == Spell && card.IsFaceup())
            {
                if (id == Delta && second) return new Step(id, Spell, Use.MakeToken);
                return null;
            }
            if ((from == Hand || from == Spell) && first && !DefaultCheckWhetherSpellActivateWillBeNegated(card))
            {
                if (id == Haunted && from == Spell) return new Step(id, Spell);
                if (card.IsCode(Burial, Terra, Fort, Delta, Forgotten))
                    return new Step(id, from, id == Delta ? Use.DeltaField : id == Fort ? Use.Fortify
                        : id == Forgotten ? Use.ForgottenField : Use.None);
            }
            return null;
        }

        private Position Capture(MainPhase menu)
        {
            var enemy = Enemy.GetFaceupMonsters();
            var own = Bot.GetMonsters();
            var live = own.Concat(enemy).Where(c => c.IsFaceup() && !c.IsDisabled()).ToList();
            var rules = new Conditions
            {
                Search = DefaultCheckWhetherBotCanSearch(), Draw = DefaultCheckWhetherBotCanDraw(),
                NoGrave = Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                    || Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true),
                NoDeck = Bot.HasInSpellZone(_CardId.DeckLockdown, true, true)
                    || Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                Banish = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, DrawPile),
                BanishSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, Spell),
                NoRemove = resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                    || Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                    || Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                Drain = Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                Winda = live.Any(c => c.IsCode((int)Floodgate.ElShaddollWinda)),
                NoSpecial = live.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend)
                    || (c.Controller == 1 && c.IsCode((int)Floodgate.VanitysRuler))),
                DarkOnly = live.Any(c => c.IsCode((int)Floodgate.BarrierStatueoftheAbyss)),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Meowls = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus),
                EnemyPower = enemy.Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)),
                EnemyLife = Enemy.LifePoints, EnemyBackrow = Enemy.GetSpellCount(), OpposingGY = Enemy.Graveyard.Count,
                EnemyZombie = enemy.Any(IsZombie), EnemyField = Enemy.SpellZone[5] != null && Enemy.SpellZone[5].IsFaceup(),
                EnemyTargets = enemy.Count(c => !c.IsShouldNotBeTarget()) + Enemy.GetMonsters().Count(c => c.IsFacedown()),
                Negates = enemy.Count(c => !c.IsDisabled() && IsKnownLiveNegateMonster(c)),
                Impulse = dominusImpulseHandLock, BreakLock = CanBreakSearchLockWithDelta(),
                Battle = menu != null && menu.CanBattlePhase && Duel.Phase == DuelPhase.Main1,
                NeedLinks = Duel.IsNewRule && !Duel.IsNewRule2020,
                FreeExtra = (Enemy.MonsterZone[6] == null ? 32 : 0) | (Enemy.MonsterZone[5] == null ? 64 : 0),
                EnemyArrows = enemy.Where(c => c.Sequence >= 5).Aggregate(0, (mask, c) => mask | (c.GetLinkedZones() >> 16))
            };
            foreach (var statue in live)
            {
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheAbyss)) rules.Attributes &= (int)CardAttribute.Dark;
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheTorrent)) rules.Attributes &= (int)CardAttribute.Water;
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheDrought)) rules.Attributes &= (int)CardAttribute.Earth;
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheHeavens)) rules.Attributes &= (int)CardAttribute.Light;
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheInferno)) rules.Attributes &= (int)CardAttribute.Fire;
                if (statue.IsCode((int)Floodgate.BarrierStatueoftheStormwinds)) rules.Attributes &= (int)CardAttribute.Wind;
            }
            var p = new Position
            {
                Rules = rules, Used = _used, Summons = _summons, Specials = _specials,
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Deck = new List<int>(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(), Set = new List<int>(),
                Life = Bot.LifePoints, Enemies = Enemy.GetMonsterCount(), Backrow = 5 - Bot.GetSpellCountWithoutField(),
                DeltaActive = Bot.HasInSpellZone(Delta, true, true), ForgottenActive = Bot.HasInSpellZone(Forgotten, true, true),
                MarySpell = Bot.HasInSpellZone(Mary, true, true), CanSpendDelta = spentDeltaFieldInstance != null || rules.BreakLock,
                Calls = Bot.GetSpells().Count(c => c.IsCode(Haunted) && c.IsFaceup()),
                SetCalls = Bot.GetSpells().Count(c => c.IsCode(Haunted) && c.IsFacedown()),
                Field = own.Select(c => new Body
                {
                    Id = IsDeltaToken(c) ? DeltaToken : c.Id, Code = c.CurrentCode, Zone = c.Sequence,
                    Level = c.HasType(CardType.Link | CardType.Xyz) ? 0 : c.Level, Power = c.Attack,
                    Live = c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c), Zombie = IsZombie(c),
                    FaceUp = c.IsFaceup(), IsMonster = true, Dark = c.HasAttribute(CardAttribute.Dark),
                    Attack = c.IsAttack() && !c.Attacked, Arrows = c.IsFaceup() ? c.GetLinkedZones() & 31 : 0,
                    Stolen = c.Owner == 1, Xyz = c.HasType(CardType.Xyz), Materials = c.Overlays.ToArray(),
                    Linked = Bot.GetSpells().Any(t => GetCallLinkedMonster(t) == c)
                }).ToList()
            };
            if (summonCount <= 0) p.Used |= Use.Normal;
            if (zombieLockedThisTurn) p.Used |= Use.ZombieLock;
            if (_forgottenThrough >= Duel.Turn) p.Used |= Use.SetLock;
            if (pumpkingHandEffectAttempted) p.Used |= Use.PumpkinHand;
            if (pumpkingSummonEffectAttempted) p.Used |= Use.Recruit;
            if (changshiMillAttempted) p.Used |= Use.Mill;
            if (samuelFieldEffectCommittedThisTurn) p.Used |= Use.SamuelRevive;
            if (greatPumpkingBounceAttempted) p.Used |= Use.Bounce;
            if (armySpecialSummonEffectCommittedThisTurn) p.Used |= Use.ArmySummon;
            if (vampireGraceReviveCommittedThisTurn) p.Used |= Use.GraceRevive;
            foreach (int id in MainCounts.Keys.Concat(Extras).Concat(new[] { DeltaToken, CardId.DominusImpulse }))
            {
                NamedCard c = NamedCard.Get(id);
                rules.Printed[id] = new Body
                {
                    Code = id, Id = id, Attribute = c.Attribute, Level = c.HasType(CardType.Xyz | CardType.Link) ? 0 : c.Level, Power = c.Attack,
                    IsMonster = c.HasType(CardType.Monster), Dark = c.Attribute == (int)CardAttribute.Dark,
                    Zombie = c.Race == (int)CardRace.Zombie, FaceUp = true, Xyz = c.HasType(CardType.Xyz),
                    Attack = true, Materials = NoCards
                };
                if (c.Attribute == (int)CardAttribute.Light || c.Attribute == (int)CardAttribute.Earth
                    || c.Attribute == (int)CardAttribute.Wind)
                    rules.OtherAttribute.Add(id);
                if (MainCounts.ContainsKey(id))
                    p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    rules.Negated.Add(id);
            }
            foreach (var c in Bot.Graveyard.Where(c => c.IsMonster() && !c.IsCanRevive()))
                if (!Bot.Graveyard.Any(g => g.Id == c.Id && g.IsCanRevive()))
                    rules.NonRevive.Add(c.Id);
            if (menu == null)
                return p;
            for (int i = 0; i < menu.ActivableCards.Count && i < menu.ActivableDescs.Count; i++)
            {
                var m = Offer(menu.ActivableCards[i], ExecutorType.Activate, menu.ActivableDescs[i]);
                if (m == null)
                    continue;
                rules.Offers.Add(m);
                if (m.Source == Haunted)
                    p.ReadyCalls++;
                else if (m.From == Spell && menu.ActivableCards[i].IsFacedown())
                    p.Set.Add(m.Source);
            }
            if (p.Field.Count == 0 && p.Life > 0 && rules.EnemyPower >= p.Life
                && p.CanSpecial(Lord, Hand) && rules.Offers.Any(o => o.Effect == Use.LordGrave))
            {
                // Capture a specific set card, including a trap that cannot
                // itself be activated. The model never reads live field slots.
                ClientCard cost = GetBestEldlichGraveFieldCost();
                if (cost != null)
                {
                    p.EmergencyCost = cost.Id;
                    p.EmergencyZone = cost.Sequence;
                }
            }
            foreach (var c in menu.SummonableCards)
                rules.Offers.Add(Offer(c, ExecutorType.Summon, -1));
            foreach (var c in menu.SpecialSummonableCards)
                rules.Offers.Add(Offer(c, ExecutorType.SpSummon, -1));
            return p;
        }

        // Optional triggers belong to this hypothetical branch only. Each
        // offered menu is rebuilt after the server reports the actual chain.
        private static readonly Use[] TriggerOrder = { Use.Recruit, Use.HubrowMill, Use.BloomEffect, Use.SendArmy,
            Use.AngelRecruit, Use.GraceRevive, Use.Find, Use.DeltaRecover, Use.ReverieGrave, Use.SkullBreak, Use.HairDisable };

        private static Step Event(int id, Use effect, int target = 0, CardLocation from = DrawPile)
        {
            return new Step(id, Monster, effect, target, from) { Trigger = true };
        }

        private static IEnumerable<Step> Triggers(Position p, Use e)
        {
            switch (e)
            {
                case Use.Recruit:
                    foreach (int id in new[] { Changshi, Hubrow, Army, Mammoth, Stare })
                        if (p.Deck.Contains(id) && p.CanSpecial(id, DrawPile))
                            yield return Event(Pumpkin, e, id);
                    break;
                case Use.HubrowMill:
                    if (p.Rules.Banish)
                        break;
                    if (GraceSetup(p))
                    {
                        yield return new Step(Hubrow, Monster, e, 0, Grave)
                            { Trigger = true, Pay = Grace, PayFrom = DrawPile };
                        break;
                    }
                    foreach (int id in new[] { Pumpkin, Grace, Reverie, Lord, Army, King })
                    {
                        if (!p.Deck.Contains(id))
                            continue;
                        int take = 0;
                        if (!p.Rules.NoGrave)
                        {
                            if (!p.Spent(Use.PumpkinHand) && !p.Hand.Contains(Pumpkin)
                                && (p.Grave.Contains(Pumpkin) || id == Pumpkin))
                                take = Pumpkin;
                            else if (id == Reverie && p.Hand.Contains(Changshi))
                                take = Reverie;
                        }
                        yield return new Step(Hubrow, Monster, e, take, Grave) { Trigger = true, Pay = id, PayFrom = DrawPile };
                    }
                    break;
                case Use.BloomEffect:
                    if (p.Rules.Search && p.Grave.Contains(Bloom) && !p.Rules.NoRemove && !p.Rules.NoGrave)
                    {
                        int id = !p.Spent(Use.PumpkinHand) && !p.Hand.Contains(Pumpkin) ? Pumpkin : Stare;
                        if (p.Deck.Contains(id))
                            yield return Event(Bloom, e, id);
                    }
                    break;
                case Use.SendArmy:
                    if (p.Backrow > 0 && !p.Rules.NoGrave && p.Grave.Contains(Haunted))
                        yield return Event(Army, e, Haunted, Grave);
                    break;
                case Use.Find:
                    if (p.Rules.Search)
                    {
                        int id = !p.Spent(Use.PumpkinHand) && !p.Hand.Contains(Pumpkin) ? Pumpkin
                            : !p.Spent(Use.ArmySummon) && p.Calls > 0 && !p.Has(Samuel)
                                && p.Field.Any(b => b.FaceUp && b.Level == 6) && p.Deck.Contains(Army) ? Army
                            : p.Hand.Contains(Stare) && !p.Spent(Use.StareHand) && p.Deck.Contains(Vortex)
                                && !p.Available(Vortex) && p.Deck.Contains(Forgotten) ? Vortex
                            : !p.ForgottenActive && !p.Available(Forgotten) && p.Deck.Contains(Forgotten)
                                ? (!p.Spent(Use.StareHand) && !p.Hand.Contains(Stare) && p.Deck.Contains(Stare)
                                    ? Stare : Forgotten) : Vortex;
                        if (p.Deck.Contains(id))
                            yield return Event(Great, e, id);
                    }
                    break;
                case Use.AngelRecruit:
                    if (p.Extra.Contains(Mad) && p.CanSpecial(Mad, Extra) && p.Room())
                        yield return Event(Angel, e, Mad, Extra);
                    if (p.Grave.Contains(Lord) && p.CanSpecial(Lord, Grave))
                        yield return Event(Angel, e, Lord, Grave);
                    break;
                case Use.GraceRevive:
                    if (p.Life > 2000 && p.Grave.Contains(Grace) && p.CanSpecial(Grace, Grave))
                        yield return Event(Grace, e, Grace, Grave);
                    break;
                case Use.DeltaRecover:
                    if (p.Grave.Contains(Delta) && !p.Rules.NoGrave)
                        yield return Event(Delta, e, Delta, Grave);
                    break;
                case Use.ReverieGrave:
                    if (!p.Rules.NoRemove && !p.Rules.NoGrave && p.Grave.Contains(Reverie))
                        foreach (int id in Revivals.Where(i => i != Reverie && p.Grave.Contains(i) && p.CanSpecial(i, Grave)))
                            yield return Event(Reverie, e, id, Grave);
                    break;
                case Use.SkullBreak:
                    if (p.Enemies > 0 && (p.Calls > 0 || p.Field.Any(b => b.FaceUp && b.Zombie && b.Id != Mammoth)))
                        yield return Event(Mammoth, e);
                    break;
                case Use.HairDisable:
                    if (p.Enemies > 0 && p.Rules.EnemyPower > 0)
                        yield return Event(Stare, e);
                    break;
            }
        }

        private static Step SpellAction(Position p, int source, Use effect = Use.None, int target = 0)
        {
            return new Step(source, p.Set.Contains(source) ? Spell : Hand, effect, target, DrawPile);
        }

        private static IEnumerable<int> Mills(Position p, int source)
        {
            if (p.Rules.Banish)
                yield break;
            if (source == Changshi && p.Has(Hubrow) && p.Has(Pumpkin) && p.Calls > 0
                && p.Deck.Contains(Ash) && p.Deck.Contains(Army) && !p.Spent(Use.ArmySummon)
                && p.Extra.Contains(Samuel) && !p.Rules.NoGrave && p.Rules.Search && p.CanUse(Samuel))
                yield return Ash;
            if (source != Delta && !p.Spent(Use.BloomEffect) && p.Rules.Search && p.Deck.Contains(Bloom)
                && !p.Rules.NoRemove && !p.Rules.NoGrave && (!p.Spent(Use.PumpkinHand) || !p.Spent(Use.StareHand)))
                yield return Bloom;
            if (p.Calls > 0 && !p.Spent(Use.ArmySummon) && p.Deck.Contains(Army))
                yield return Army;
            if (p.Deck.Contains(Grace) && !p.Spent(Use.GraceRevive) && p.Life > 2000
                && (!p.Spent(Use.Recruit) || p.Has(Samuel) || p.Extra.Contains(Samuel)))
                yield return Grace;
            if (p.Deck.Contains(Lord) && p.CanUse(Lord) && !p.Spent(Use.LordGrave)
                && (p.Calls > 0 || p.DeltaActive || source == Delta || p.MarySpell))
                yield return Lord;
            if (p.Deck.Contains(King) && (p.DeltaActive || p.ForgottenActive || p.Available(Forgotten)
                || p.Rules.EnemyField || source == Delta || p.Calls > 0))
                yield return King;
            if (source != Delta && p.Deck.Contains(Mezuki) && p.CanUse(Mezuki) && !p.Rules.NoRemove
                && p.Grave.Any(id => Revivals.Contains(id)))
                yield return Mezuki;
            if (p.Deck.Contains(Pumpkin) && !p.Grave.Contains(Pumpkin) && p.ReadyCalls > 0)
                yield return Pumpkin;
            if (p.Deck.Contains(Stare) && !p.Grave.Contains(Stare) && p.SetCalls > 0 && !p.Rules.Search)
                yield return Stare;
        }

        private static bool CanDiscardBloomForPumpking(Position p)
        {
            return p.Hand.Contains(Bloom) && !p.Spent(Use.UniDiscard | Use.BloomEffect | Use.PumpkinHand)
                && p.Rules.Search && !p.Rules.Drain && !p.Rules.Banish && !p.Rules.NoRemove
                && p.CanUse(Uni) && p.CanUse(Bloom) && p.CanUse(Pumpkin) && p.CanUse(Haunted)
                && !p.Hand.Contains(Pumpkin) && p.Deck.Contains(Pumpkin)
                && p.Backrow > 0 && p.Settable() > 0 && p.CanSpecial(Pumpkin, Grave);
        }

        private static bool CanRecoverUni(Position p)
        {
            // After a negated mill, the separate discard can still send a
            // drawn Bloom. Save the Call if neither effect can advance play.
            return p.Field.Count == 0 && p.Grave.Contains(Uni) && !p.Rules.Drain
                && p.CanUse(Uni) && p.CanSpecial(Uni, Grave) && p.CanUse(Haunted)
                && !p.Grave.Any(id => Revivals.Contains(id) && p.CanSpecial(id, Grave))
                && (p.Spent(Use.UniSend) ? !p.Rules.Winda && CanDiscardBloomForPumpking(p)
                    : Mills(p, Uni).Any());
        }

        private static bool CanDefendWithForgotten(Position p)
        {
            // A stopped mill leaves Uni on the field, so Fortification cannot
            // search. A drawn Bloom can still start Pumpking via the discard.
            bool exposed = p.Field.Count == 0 && p.Spent(Use.Fortify)
                && p.Life > 0 && p.Rules.EnemyPower >= p.Life;
            bool stopped = p.Field.Count == 1 && p.Has(Uni) && p.Spent(Use.UniSend)
                && (!p.Spent(Use.ZombieAttack) || (p.Spent(Use.BloomEffect) && !p.Spent(Use.ZombieLock)));
            if (!p.Spent(Use.Normal) || (!exposed && !stopped))
                return false;
            if (stopped && p.Active(Uni) && CanDiscardBloomForPumpking(p))
                return false;
            return p.Calls == 0 && CanSupportStare(p);
        }

        private static bool CanSupportStare(Position p)
        {
            return (p.SetCalls > 0 || (p.Backrow > 0 && (p.Hand.Contains(Haunted) || p.Settable() > 0)))
                && !p.Spent(Use.ForgottenField) && !p.DeltaActive
                && p.CanUse(Forgotten) && p.CanUse(Haunted) && p.CanSpecial(Stare, Grave);
        }

        private static bool CanUseForgotten(Position p)
        {
            // Its Set is optional. Forgotten can also support a Call set
            // normally from hand, without imposing a new summon restriction.
            if (p.Backrow > 0 && p.Settable() > 0)
                return true;
            if (!p.Grave.Contains(Stare))
                return false;
            return CanDefendWithForgotten(p)
                || (p.Spent(Use.PumpkinHand) && p.Has(Samuel) && (p.Has(Great) || p.Has(Legion))
                    && p.Calls == 0 && CanSupportStare(p));
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            if (p.Events != Use.None)
            {
                Use e = TriggerOrder.First(t => (p.Events & t) != 0);
                if (!p.Spent(e))
                    foreach (var m in Triggers(p, e))
                        if (p.CanUse(m.Source))
                            yield return m;
                yield return Event(0, e);
                yield break;
            }
            if (!p.Spent(Use.PumpkinHand) && p.Hand.Contains(Pumpkin) && p.CanUse(Pumpkin)
                && p.Backrow > 0 && p.Settable() > 0 && !p.Rules.NoGrave && !p.Rules.Banish && p.Room())
                yield return new Step(Pumpkin, Hand, Use.PumpkinHand, Haunted, p.Grave.Contains(Haunted) ? Grave : DrawPile)
                    { Pay = Pumpkin, PayFrom = Hand };
            bool recoverUni = p.ReadyCalls > 0 && CanRecoverUni(p);
            if (p.ReadyCalls > 0 && !p.Rules.Negated.Contains(Haunted))
            {
                foreach (int id in Revivals)
                    if (p.Grave.Contains(id) && p.CanSpecial(id, Grave) && (id == Pumpkin || p.Enemies > 0
                        || !p.Spent(Use.ArmySummon) || !p.Has(Legion)))
                        yield return new Step(Haunted, Spell, Use.None, id, Grave);
                if (recoverUni)
                    yield return new Step(Haunted, Spell, Use.None, Uni, Grave);
            }
            if (p.Rules.Search)
            {
                if (!p.Spent(Use.StareHand) && p.Hand.Contains(Stare) && p.CanUse(Stare))
                {
                    if (p.Field.Count == 0 && !p.Spent(Use.Fortify) && !p.Hand.Contains(Pumpkin) && !p.Available(Fort)
                        && p.Deck.Contains(Fort) && !p.Spent(Use.PumpkinHand))
                        yield return new Step(Stare, Hand, Use.StareHand, Fort, DrawPile) { Pay = Stare, PayFrom = Hand };
                    if (!p.Available(Forgotten) && !p.ForgottenActive && p.Deck.Contains(Forgotten)
                        && (p.Spent(Use.PumpkinHand) || p.Hand.Contains(Pumpkin) || p.Has(Great)
                            || (!p.Rules.Banish && CanDefendWithForgotten(p))))
                        yield return new Step(Stare, Hand, Use.StareHand, Forgotten, DrawPile) { Pay = Stare, PayFrom = Hand };
                }
                if (p.CanActivate(Terra))
                {
                    if (!p.Available(Delta) && !p.DeltaActive && p.Deck.Contains(Delta))
                        yield return SpellAction(p, Terra, Use.None, Delta);
                    if (!p.Available(Forgotten) && !p.ForgottenActive && p.Deck.Contains(Forgotten) && p.Available(Delta))
                        yield return SpellAction(p, Terra, Use.None, Forgotten);
                }
                if (p.Field.Count == 0 && p.CanActivate(Fort) && !p.Spent(Use.Fortify))
                    foreach (int id in new[] { Pumpkin, Hubrow, Reverie })
                        if (!p.Hand.Contains(id) && p.Deck.Contains(id) && (id != Pumpkin || !p.Spent(Use.PumpkinHand)))
                            yield return SpellAction(p, Fort, Use.Fortify, id);
            }
            if (p.CanActivate(Fort) && !p.Spent(Use.Fortify) && p.Field.Any(b => b.Zombie && b.FaceUp)
                && (p.Calls > 0 || p.Rules.Battle))
                yield return SpellAction(p, Fort, Use.Fortify);
            if (!p.Spent(Use.Normal) && p.Room())
                foreach (int id in Normals)
                    if (p.Hand.Contains(id) && (id == Hubrow || id == Uni || id == Bloom
                        || ((p.Available(Delta) || p.DeltaActive) && !p.Field.Any(b => b.FaceUp && b.Zombie)
                            && (id != Ash && id != Belle || !PumpkinOffered(p)))))
                        yield return new Step(id, Hand, Use.Normal, kind: ExecutorType.Summon);
            if (p.CanActivate(Burial))
                foreach (int id in Mills(p, Burial))
                    yield return SpellAction(p, Burial, Use.None, id);
            if (p.CanActivate(Delta) && !p.DeltaActive && !p.Spent(Use.DeltaField) && !p.ForgottenActive)
                foreach (int id in Mills(p, Delta))
                    yield return SpellAction(p, Delta, Use.DeltaField, id);
            if (p.DeltaActive && !p.Spent(Use.MakeToken) && p.CanSpecial(DeltaToken, 0)
                && (p.Rules.EnemyZombie || p.Field.Any(b => b.FaceUp && b.Zombie)))
                yield return new Step(Delta, Spell, Use.MakeToken, DeltaToken);
            if (p.CanActivate(Forgotten) && !p.Spent(Use.ForgottenField) && !p.ForgottenActive
                && !p.Has(Angel) && !(p.Has(Mary) && RankTenOpen(p))
                && CanUseForgotten(p) && (p.Spent(Use.PumpkinHand)
                    || (!p.Hand.Contains(Pumpkin) && (recoverUni || p.Grave.Any(id => Revivals.Contains(id))))))
                yield return SpellAction(p, Forgotten, Use.ForgottenField);
            if (p.Calls > 0 && !p.Spent(Use.ArmySummon) && p.CanUse(Army))
                foreach (var from in new[] { Hand, Grave })
                    if ((from == Hand ? p.Hand : p.Grave).Contains(Army) && p.CanSpecial(Army, from))
                        yield return new Step(Army, from, Use.ArmySummon, Army, from);
            if (p.Hand.Contains(Reverie) && !p.Spent(Use.ReverieHand) && p.CanUse(Reverie) && p.CanSpecial(Reverie, Hand))
                foreach (int id in p.Hand.Distinct().Where(i => i != Reverie).OrderBy(i => DiscardLoss(p, i)).Take(2))
                    yield return new Step(Reverie, Hand, Use.ReverieHand) { Pay = id, PayFrom = Hand };
            if (!p.Rules.NoRemove && p.Grave.Contains(Mezuki) && p.CanUse(Mezuki) && !p.Rules.NoGrave)
                foreach (int id in Revivals)
                    if (id != Mezuki && p.Grave.Contains(id) && p.CanSpecial(id, Grave))
                        yield return new Step(Mezuki, Grave, Use.None, id, Grave) { Pay = Mezuki, PayFrom = Grave };
            foreach (var m in LordChoices(p))
                yield return m;
            foreach (var b in p.Field.Where(b => b.Live))
                foreach (var m in FieldChoices(p, b))
                    yield return m;
            foreach (var m in ExtraChoices(p))
                yield return m;
        }

        private static bool PumpkinOffered(Position p)
        {
            // Reserve a hand trap when the offered starter can itself put
            // a Zombie on the field for Delta. Reconsider after any denial.
            if (!p.CanUse(Haunted) || !p.CanSpecial(Pumpkin, Grave))
                return false;
            if (p.ReadyCalls > 0 && p.Grave.Contains(Pumpkin))
                return true;
            return p.Hand.Contains(Pumpkin) && p.CanUse(Pumpkin) && !p.Spent(Use.PumpkinHand)
                && p.Backrow > 0 && p.Settable() > 0 && !p.Rules.Banish
                && p.Rules.Offers.Any(o => o != null && o.Effect == Use.PumpkinHand);
        }

        private static int DiscardLoss(Position p, int id)
        {
            if (id == Changshi && p.Has(Hubrow) && !p.Rules.NoGrave && !p.Rules.Banish
                && !p.Spent(Use.SamuelRevive) && p.CanUse(Samuel) && p.Extra.Contains(Samuel))
                return -39;
            if (id == CardId.InfiniteImpermanence && p.Hand.Count(i => i == id) == 1) return 98;
            if (id == Grace || id == Army || id == Mezuki || id == Lord || id == King) return 0;
            if (p.Hand.Count(i => i == id) > 1 || id == Haunted) return 8;
            if (id == Pumpkin && !p.Spent(Use.PumpkinHand)) return 180;
            if (id == Stare && !p.Spent(Use.StareHand)) return 95;
            return 45;
        }

        private static IEnumerable<Step> LordChoices(Position p)
        {
            if (!p.CanUse(Lord) || p.Rules.BanishSpell)
                yield break;
            if (!p.Spent(Use.LordHand) && p.Hand.Contains(Lord) && !p.Rules.Banish && p.Enemies > 0)
                foreach (int id in p.Hand.Distinct().Where(i => p.Rules.Printed.ContainsKey(i) && !p.Rules.Printed[i].IsMonster)
                    .OrderBy(i => DiscardLoss(p, i)).Take(2))
                    yield return new Step(Lord, Hand, Use.LordHand) { Pay = id, PayFrom = Hand };
            if (!p.Grave.Contains(Lord) || p.Spent(Use.LordGrave) || !p.CanSpecial(Lord, Hand)
                || p.Rules.NoGrave || p.Rules.Banish)
                yield break;
            bool spendDelta = p.DeltaActive && (p.CanSpendDelta || p.Spent(Use.MakeToken) || p.Rules.BreakLock);
            bool spendCall = p.OrphanCalls() > 0 || (p.SetCalls > 0 && p.ReadyCalls == 0);
            if (p.MarySpell)
                yield return new Step(Lord, Grave, Use.LordGrave, Lord, Hand) { Pay = Mary, PayFrom = Spell };
            if (spendDelta)
                yield return new Step(Lord, Grave, Use.LordGrave, Lord, Hand) { Pay = Delta, PayFrom = Spell };
            if (spendCall)
                yield return new Step(Lord, Grave, Use.LordGrave, Lord, Hand) { Pay = Haunted, PayFrom = Spell };
            if (!p.MarySpell && !spendDelta && !spendCall && p.EmergencyCost != 0
                && p.RemovedEnemies == 0 && p.Field.Count == 0 && (p.EmergencyCost != Delta || p.DeltaActive))
                yield return new Step(Lord, Grave, Use.LordGrave, Lord, Hand)
                    { Pay = p.EmergencyCost, PayFrom = Spell, PayZone = p.EmergencyZone };
        }

        // The extra Rank 6 costs a further summon from the GY and Extra
        // Deck. Use the shorter Vortex branch under draw pressure, or when
        // the additional Spell/Trap can fuel a stranded Eldlich.
        private static bool ArmyBridgeAvailable(Position p, bool allowHubrow = false)
        {
            return p.Calls > 0 && p.Has(Pumpkin) && p.Has(Changshi) && !p.Has(Samuel)
                && p.Extra.Contains(Samuel) && p.Extra.Contains(Great)
                && p.CanUse(Samuel) && p.CanUse(Army) && !p.Spent(Use.ArmySummon | Use.SamuelRevive)
                && !p.Rules.Banish && !p.Rules.NoGrave && !p.Rules.Drain && !p.Rules.Winda
                && (p.Grave.Contains(Army) || p.Deck.Contains(Army)) && !p.Hand.Contains(Army)
                && (allowHubrow || !p.Has(Hubrow))
                && !p.Field.Any(b => b.Level == 6 && b.Id != Pumpkin && b.Id != Changshi
                    && !(allowHubrow && b.Id == Hubrow));
        }

        private static bool PreferBloomForVortex(Position p)
        {
            return (p.Hand.Contains(Lord) || p.Hand.Contains(Pumpkin))
                && !p.Available(Vortex) && p.Deck.Contains(Vortex) && !p.Hand.Contains(Stare)
                && p.Deck.Contains(Stare) && !p.Available(Forgotten) && p.Deck.Contains(Forgotten)
                && !p.Spent(Use.BloomEffect | Use.StareHand) && p.Deck.Contains(Bloom)
                && p.Rules.Search && p.CanUse(Bloom) && !p.Rules.NoRemove && !RankTenOpen(p);
        }

        // Give Grace a trigger only if there are enough open zones and
        // enough LP for both the payment and a reasonable recovery margin.
        private static bool GraceSetup(Position p)
        {
            return p.Life > 4500 && p.Deck.Contains(Grace) && p.Deck.Contains(Lord)
                && p.Deck.Contains(Changshi) && !p.Spent(Use.PumpkinHand | Use.Recruit | Use.GraceRevive)
                && p.Hand.Contains(Pumpkin) && p.Backrow > 0 && p.Settable() > 0
                && p.Field.Count(b => b.Zone < 5) <= 2 && p.CanUse(Grace) && p.CanUse(Pumpkin)
                && p.CanUse(Hubrow) && p.CanUse(Lord) && p.CanSpecial(Grace, Grave)
                && p.CanSpecial(Changshi, DrawPile) && p.Extra.Contains(Great) && p.Extra.Contains(Samuel)
                && !p.Rules.Maxx && !p.Rules.Meowls && !p.Rules.Fuwalos && !p.Rules.Purulia
                && !p.Rules.Winda && !p.Rules.Banish && !p.Rules.Drain && p.Rules.Search;
        }

        private static bool CanReachVarudras(Position p)
        {
            return !p.Rules.NoGrave && !p.Rules.Banish && !p.Rules.Drain && !p.Rules.Winda && !p.Rules.DarkOnly
                && p.Extra.Contains(Varudras) && p.CanUse(Lord) && p.CanSpecial(Varudras, Extra)
                && !p.Has(Varudras) && p.CanSpecial(Lord, Grave, true);
        }

        private static bool RankTenOpen(Position p)
        {
            if (!CanReachVarudras(p))
                return false;
            if (p.Has(Mad) || p.Has(Angel) || p.Has(Lord) || p.Active(Mary) && p.Grave.Contains(Lord))
                return true;
            if (!p.Extra.Contains(Angel) || !p.Extra.Contains(Mary) || !p.Extra.Contains(Mad)
                || p.Spent(Use.AngelSummon | Use.MaryRevive) || !p.CanUse(Angel) || !p.CanUse(Mary))
                return false;
            // An expended field spell is a payment, never a second mill.
            if (p.Grave.Contains(Lord))
                return !p.Spent(Use.LordGrave) && (p.OrphanCalls() > 0 || p.DeltaActive || p.MarySpell
                    || p.Available(Delta) || p.SetCalls > 0);
            return p.Deck.Contains(Lord) && !p.Spent(Use.LordGrave)
                && ((p.CanActivate(Delta) && !p.Spent(Use.DeltaField) && !p.DeltaActive)
                    || (p.DeltaActive && p.Active(Changshi) && !p.Spent(Use.Mill)));
        }

        private static IEnumerable<Step> FieldChoices(Position p, Body b)
        {
            if (!p.CanUse(b.Id))
                yield break;
            if (b.Id == Uni || b.Id == Changshi)
            {
                Use e = b.Id == Uni ? Use.UniSend : Use.Mill;
                if (!p.Spent(e))
                    foreach (int id in Mills(p, b.Id))
                        yield return new Step(b.Id, Monster, e, id, DrawPile) { Slot = b.Zone };
                if (b.Id == Uni && !p.Spent(Use.UniDiscard) && !p.Rules.Banish)
                {
                    // With no Call left in the Deck or GY, discarding one on
                    // resolution makes it available to Pumpking's set effect.
                    if (p.Hand.Contains(Haunted) && p.Hand.Contains(Pumpkin) && p.Settable() == 0
                        && !p.Spent(Use.PumpkinHand) && !p.Rules.BanishSpell && p.Backrow > 0
                        && p.CanUse(Pumpkin) && p.CanUse(Haunted) && p.CanSpecial(Pumpkin, Grave))
                        yield return new Step(Uni, Monster, Use.UniDiscard) { Pay = Haunted, PayFrom = Hand, Slot = b.Zone };
                    foreach (int id in p.Hand.Distinct().Where(i => i == Bloom || i == Mezuki || i == King
                        || i == Lord || i == Grace || (i == Army && p.Calls > 0)))
                        yield return new Step(Uni, Monster, Use.UniDiscard) { Pay = id, PayFrom = Hand, Slot = b.Zone };
                }
            }
            if (b.Id == Mary && !p.Spent(Use.MaryRevive) && p.Backrow > 0)
                foreach (int id in Revivals.Where(i => p.Rules.Printed[i].Level >= 5))
                    foreach (var from in new[] { Grave, CardLocation.Removed })
                        if ((from == Grave ? p.Grave : p.Removed).Contains(id) && p.CanSpecial(id, from, b.Zone < 5))
                            yield return new Step(Mary, Monster, Use.MaryRevive, id, from) { Slot = b.Zone };
            if (b.Materials.Length == 0)
                yield break;
            // Any revivable Zombie, including Belle, Uni or Bloom, can enable
            // Samuel. Apply preferences only after accounting for the detach.
            if (b.Id == Samuel && !p.Spent(Use.SamuelRevive) && p.Room() && !p.Rules.NoGrave
                && p.Grave.Any(i => p.CanSpecial(i, Grave) && p.Rules.Printed[i].Zombie))
            {
                foreach (int pay in b.Materials.Distinct())
                    foreach (int id in Revivals)
                        if ((p.Grave.Contains(id) || (pay == id && !p.Rules.Banish)) && p.CanSpecial(id, Grave))
                            yield return new Step(Samuel, Monster, Use.SamuelRevive, id, Grave)
                                { Pay = pay, PayFrom = CardLocation.Overlay, Slot = b.Zone };
            }
            if (b.Id == Great && !p.Spent(Use.Bounce) && (p.OrphanCalls() > 0 || p.Enemies > 0 || p.Has(Ash)))
            {
                int pay = b.Materials.OrderBy(i => i == Pumpkin ? 0 : i == Mammoth ? 3 : 1).First();
                int own = p.OrphanCalls() > 0 && p.Enemies < 2 ? Haunted : 0;
                yield return new Step(Great, Monster, Use.Bounce, own, Spell)
                    { Pay = pay, PayFrom = CardLocation.Overlay, Slot = b.Zone };
            }
            if (b.Id == Sheridan && !p.Spent(Use.XyzRemoval) && p.Enemies > 0)
                yield return new Step(Sheridan, Monster, Use.XyzRemoval)
                    { Pay = b.Materials[0], PayFrom = CardLocation.Overlay, Slot = b.Zone };
        }

        private static Step ExtraStep(Position p, int id, params Body[] materials)
        {
            if (!p.Extra.Contains(id) || !p.CanSpecial(id, Extra))
                return null;
            int occupied = 0, arrows = p.Rules.EnemyArrows;
            foreach (Body b in p.Field)
            {
                if (materials.Any(m => m.Zone == b.Zone))
                    continue;
                occupied |= 1 << b.Zone;
                arrows |= b.Arrows;
            }
            int zones = 31;
            if (p.Rules.NeedLinks || id == Mary || id == LinkOne)
                zones = arrows;
            if ((occupied & 96) == 0)
                zones |= p.Rules.FreeExtra;
            zones &= ~occupied;
            if (zones == 0)
                return null;
            int[] order = id == Mary || id == LinkOne ? new[] { 5, 6, 0, 4, 2, 1, 3 } : new[] { 0, 4, 2, 1, 3, 5, 6 };
            return new Step(id, Extra, kind: ExecutorType.SpSummon)
            {
                Materials = materials.Select(m => m.Zone).ToArray(),
                Zone = order.First(i => (zones & (1 << i)) != 0)
            };
        }

        private static IEnumerable<Step> ExtraChoices(Position p)
        {
            if (p.Field.Count == 0 || p.Rules.NoSpecial)
                yield break;
            var bodies = p.Field.Where(b => b.FaceUp && b.Id != 0).ToArray();
            for (int i = 0; i < bodies.Length; i++)
            {
                Body a = bodies[i];
                Step m;
                if (a.Id == Bloom && a.Level == 1 && !p.Spent(Use.BloomEffect) && !p.Rules.Banish
                    && !p.Rules.NoRemove && p.Rules.Search)
                {
                    m = ExtraStep(p, LinkOne, a);
                    if (m != null) yield return m;
                }
                if (a.Id == Lord && !p.Spent(Use.AngelSummon) && a.Zombie && !p.Rules.Banish)
                {
                    m = ExtraStep(p, Angel, a);
                    if (m != null) yield return m;
                }
                if (a.Xyz && a.Zombie && !p.Spent(Use.Climb) && (a.Id == Great || a.Id == Samuel
                    || a.Id == Sheridan || a.Id == Wollow))
                {
                    m = ExtraStep(p, Legion, a);
                    if (m != null) yield return m;
                }
                for (int j = i + 1; j < bodies.Length; j++)
                {
                    Body b = bodies[j];
                    if (a.Level == 6 && b.Level == 6)
                    {
                        foreach (int id in new[] { Samuel, Great, Lars, Wollow, Sheridan })
                        {
                            if (id == Great && (!a.Zombie || !b.Zombie || p.Has(Great)))
                                continue;
                            if (id == Sheridan && p.Enemies == 0)
                                continue;
                            m = ExtraStep(p, id, a, b);
                            if (m != null) yield return m;
                        }
                    }
                    if (a.Level == 10 && b.Level == 10 && !p.Has(Varudras))
                    {
                        m = ExtraStep(p, Varudras, a, b);
                        if (m != null) yield return m;
                    }
                    if (a.Zombie && b.Zombie && !p.Spent(Use.MaryRevive) && p.Backrow > 0 && !p.Rules.Banish
                        && a.Id != Legion && b.Id != Legion && (a.Id == Angel || b.Id == Angel
                            || a.Id == DeltaToken || b.Id == DeltaToken || p.Grave.Contains(Lord)
                            || p.Grave.Contains(Pumpkin) || a.Materials.Length == 0 && a.Xyz || b.Materials.Length == 0 && b.Xyz))
                    {
                        m = ExtraStep(p, Mary, a, b);
                        if (m != null) yield return m;
                    }
                }
            }
        }

        private static void Send(Position p, int id, bool fromField = false)
        {
            if (id == DeltaToken || id == 0)
                return;
            Body b;
            bool monster = p.Rules.Printed.TryGetValue(id, out b) && b.IsMonster;
            if (monster ? p.Rules.Banish : p.Rules.BanishSpell)
            {
                p.Removed.Add(id);
                return;
            }
            p.Grave.Add(id);
            if (id == Bloom) p.Schedule(Use.BloomEffect);
            if (id == Army) p.Schedule(Use.SendArmy);
            if (id == Angel && fromField) p.Schedule(Use.AngelRecruit);
            if (b.Xyz && p.Grave.Contains(Reverie)) p.Schedule(Use.ReverieGrave);
        }

        private static void Spend(Position p, Step m)
        {
            if (m.PayFrom == Hand) p.Hand.Remove(m.Pay);
            if (m.PayFrom == DrawPile) p.Deck.Remove(m.Pay);
            if (m.PayFrom == Spell)
            {
                if (m.PayZone == p.EmergencyZone && m.PayZone >= 0)
                {
                    p.EmergencyCost = 0;
                    p.EmergencyZone = -1;
                }
                if (m.Pay == Haunted)
                {
                    if (p.OrphanCalls() > 0) p.Calls--;
                    else p.SetCalls--;
                }
                if (m.Pay == Mary) p.MarySpell = false;
                if (m.Pay == Delta) p.DeltaActive = false;
                else p.Backrow++;
            }
            if (m.PayFrom == CardLocation.Overlay)
            {
                int i = p.Field.FindIndex(c => c.Zone == m.Slot);
                Body b = p.Field[i];
                var remaining = b.Materials.ToList();
                remaining.Remove(m.Pay);
                b.Materials = remaining.ToArray();
                if (m.Pay == Mammoth && b.Live && b.Zombie)
                    b.Power -= 1000;
                p.Field[i] = b;
            }
            Send(p, m.Pay);
        }

        private static void Deploy(Position p, int id, CardLocation from, int zone = -1, bool zombieEffect = false,
            bool normal = false, int[] materials = null, bool linked = false)
        {
            if (from == Hand) p.Hand.Remove(id);
            if (from == Grave) p.Grave.Remove(id);
            if (from == DrawPile) p.Deck.Remove(id);
            if (from == Extra) p.Extra.Remove(id);
            if (from == CardLocation.Removed) p.Removed.Remove(id);
            p.Summons++;
            if (!normal)
            {
                p.Specials++;
                if (p.Rules.Maxx) p.Pressure++;
                if (p.Rules.Fuwalos && (from == DrawPile || from == Extra)) p.Pressure++;
                if (p.Rules.Meowls && (from == Grave || from == CardLocation.Removed)) p.Pressure++;
            }
            if (p.Rules.Purulia && from == Hand) p.Pressure++;
            Body b = p.Rules.Printed[id];
            b.Zone = zone < 0 ? p.MainZone() : zone;
            b.Live = !p.Rules.Drain && p.CanUse(id);
            b.Linked = linked;
            b.Materials = materials ?? NoCards;
            if (b.Zone >= 5 && (id == Mary || id == LinkOne))
                b.Arrows = (id == Mary ? 5 : 2) << (b.Zone == 5 ? 0 : 2);
            if (b.Live && b.Zombie && b.Xyz && b.Materials.Contains(Mammoth)) b.Power += 1000;
            p.Field.Add(b);
            if (!normal && zombieEffect && b.Zombie && b.Level >= 5 && p.Grave.Contains(Grace))
                p.Schedule(Use.GraceRevive);
            if (!b.Live)
                return;
            if (id == Hubrow) p.Schedule(Use.HubrowMill);
            if (id == Great) p.Schedule(Use.Find);
            if (!normal && id == Pumpkin) p.Schedule(Use.Recruit);
            if (!normal && id == Stare) p.Schedule(Use.HairDisable);
            if (!normal && id == Mammoth) p.Schedule(Use.SkullBreak);
        }

        private static void Add(Position p, int id, CardLocation from = DrawPile)
        {
            if (from == DrawPile) p.Deck.Remove(id);
            else p.Grave.Remove(id);
            p.Hand.Add(id);
            if (from == Grave && p.Grave.Contains(Delta)) p.Schedule(Use.DeltaRecover);
        }

        private static void SetCall(Position p, bool ready)
        {
            if (p.Rules.NoGrave || !p.Grave.Remove(Haunted))
                p.Deck.Remove(Haunted);
            p.Backrow--;
            p.SetCalls++;
            if (ready) p.ReadyCalls++;
        }

        private static void RemoveEnemy(Position p)
        {
            if (p.Enemies > 0 && p.RemovedEnemies < p.Rules.EnemyTargets)
            {
                p.Enemies--;
                p.RemovedEnemies++;
            }
        }

        private static Position Resolve(Position root, Step m)
        {
            var p = root.Copy();
            if (m.Trigger) p.Events &= ~m.Effect;
            if (m.Source == 0)
                return p;
            p.Used |= m.Effect;
            // Stare can draw a response before committing the Normal Summon
            // or Pumpking itself, and leaves a legal revival target on denial.
            if ((m.Effect == Use.PumpkinHand || m.Kind == ExecutorType.Summon)
                && p.Hand.Contains(Stare) && !p.Spent(Use.StareHand) && p.CanUse(Stare) && p.Rules.Search
                && (p.Hand.Contains(Pumpkin) ? p.Deck.Contains(Forgotten) && !p.Available(Forgotten)
                    : p.Field.Count == 0 && p.Deck.Contains(Fort) && !p.Available(Fort) && !p.Spent(Use.Fortify)))
                p.Risk += 195;
            // With a starter in hand, Hubrow can instead load Grace
            // before a Zombie effect summons the first Level 6 from Deck.
            if (m.Effect == Use.PumpkinHand && root.Hand.Contains(Hubrow) && GraceSetup(root)
                && !root.Spent(Use.Normal | Use.HubrowMill) && root.Field.Count < 2)
                p.Risk += 258;
            if (m.Kind == ExecutorType.Summon)
            {
                if (p.Field.Count == 0 && p.Available(Fort) && !p.Spent(Use.Fortify)
                    && !p.Hand.Contains(Pumpkin) && p.Rules.Search) p.Risk += 130;
                if (m.Source == Ash || m.Source == Belle)
                {
                    bool access = p.Hand.Contains(Pumpkin) && !p.Spent(Use.PumpkinHand) && p.Settable() > 0
                        && p.CanUse(Pumpkin) && !p.Rules.NoGrave && !p.Rules.Banish && p.Backrow > 0;
                    p.Risk += access ? 246 : 48;
                }
                Deploy(p, m.Source, Hand, normal: true);
                return p;
            }
            if (m.Kind == ExecutorType.SpSummon)
            {
                if (p.Active(Changshi) && !p.Spent(Use.Mill) && !p.Rules.Banish
                    && m.Materials.Any(z => p.Field.Any(b => b.Zone == z && b.Id == Changshi))
                    && Mills(p, Changshi).Any())
                {
                    p.Risk += 260;
                    // Spending the only mill loses Army before the second
                    // Rank 6 can be made. Delta already supplied the Lord.
                    if (p.DeltaActive && p.Grave.Contains(Lord) && ArmyBridgeAvailable(p)
                        && p.Deck.Contains(Army) && RankTenOpen(p) && !p.Rules.Fuwalos
                        && !p.Rules.Meowls && !p.Rules.Maxx && p.Rules.Negates == 0)
                        p.Risk += 185;
                }
                // Reserve the live pair when Delta can still provide a
                // token as Mary's second material alongside Fallen Angel.
                if (m.Source == Mary && p.DeltaActive && !p.Spent(Use.MakeToken | Use.Mill)
                    && p.Grave.Contains(Lord) && p.Active(Changshi) && p.Has(Pumpkin)
                    && p.Has(Hubrow) && p.CanSpecial(DeltaToken, 0) && RankTenOpen(p)
                    && !p.Rules.Maxx && !p.Rules.Meowls && !p.Rules.Fuwalos
                    && m.Materials.All(z => p.Field.Any(b => b.Zone == z && b.Level == 6)))
                    p.Risk += 195;
                if (p.Grave.Contains(Ash) && p.Has(Changshi) && p.Has(Hubrow) && p.Has(Pumpkin)
                    && p.Spent(Use.Mill) && !p.Spent(Use.Find | Use.ArmySummon | Use.SamuelRevive)
                    && p.Extra.Contains(Great) && p.Extra.Contains(Samuel) && p.Deck.Contains(Army)
                    && !p.Rules.NoGrave && p.Rules.Search && p.Calls > 0 && !p.Has(Grace)
                    && (m.Source != Great || m.Materials.Contains(p.Field.First(b => b.Id == Changshi).Zone)))
                    p.Risk += 222;
                if (ArmyBridgeAvailable(p) && p.Grave.Contains(Army) && m.Source != Samuel)
                    p.Risk += 285;
                if (m.Source == Legion && p.Has(Great) && !p.Spent(Use.Bounce) && p.OrphanCalls() > 0
                    && !RankTenOpen(p)) p.Risk += 105;
                var attached = new List<int>();
                foreach (int zone in m.Materials)
                {
                    Body b = p.Field.First(c => c.Zone == zone);
                    p.Field.Remove(b);
                    if (m.Source == Mary || m.Source == LinkOne || m.Source == Angel)
                    {
                        if (!b.Stolen) Send(p, b.Id, true);
                        foreach (int item in b.Materials) Send(p, item);
                    }
                    else
                    {
                        if (m.Source == Legion)
                        {
                            p.Used |= Use.Climb;
                            attached.AddRange(b.Materials);
                            if (b.Id == Samuel && b.Materials.Length > 0) p.Risk += 85;
                        }
                        attached.Add(b.Id);
                    }
                }
                if (m.Source == Angel) p.Used |= Use.AngelSummon;
                if (m.Source == Great && p.Calls > 0 && p.Has(Army) && !p.Has(Samuel)
                    && p.Grave.Contains(Grace) && !p.Spent(Use.GraceRevive)) p.Risk += 45;
                Deploy(p, m.Source, Extra, m.Zone, materials: attached.ToArray());
                return p;
            }
            if (m.Trigger)
            {
                switch (m.Effect)
                {
                    case Use.BloomEffect:
                        p.Grave.Remove(Bloom);
                        p.Removed.Add(Bloom);
                        p.Used |= Use.ZombieLock;
                        Add(p, m.Target);
                        break;
                    case Use.HubrowMill:
                        Spend(p, m);
                        if (m.Target != 0) Add(p, m.Target, Grave);
                        break;
                    case Use.Find: Add(p, m.Target); break;
                    case Use.DeltaRecover: Add(p, Delta, Grave); break;
                    case Use.SendArmy: SetCall(p, false); break;
                    case Use.SkullBreak: RemoveEnemy(p); break;
                    case Use.HairDisable: p.Risk -= 40; break;
                    default:
                        if (m.Effect == Use.ReverieGrave)
                        {
                            p.Grave.Remove(Reverie);
                            p.Removed.Add(Reverie);
                        }
                        if (m.Effect == Use.GraceRevive) p.Life -= 2000;
                        if (m.Effect == Use.Recruit) p.Used |= Use.GraveLock;
                        Deploy(p, m.Target, m.TargetFrom, zombieEffect: true);
                        break;
                }
                return p;
            }
            if (m.Source == Haunted)
            {
                p.SetCalls--;
                p.ReadyCalls--;
                p.Calls++;
                Deploy(p, m.Target, Grave, linked: true);
                if (p.ForgottenActive && !p.Spent(Use.ForgottenSend) && p.Enemies > 0)
                {
                    p.Used |= Use.ForgottenSend;
                    RemoveEnemy(p);
                }
                return p;
            }
            if (m.Source == Mezuki)
            {
                p.Grave.Remove(Mezuki);
                p.Removed.Add(Mezuki);
                Deploy(p, m.Target, Grave, zombieEffect: true);
                return p;
            }
            if (m.Source == Fort || m.Source == Terra || m.Source == Burial
                || m.Effect == Use.DeltaField || m.Effect == Use.ForgottenField)
            {
                if (m.From == Hand) p.Hand.Remove(m.Source);
                else
                {
                    p.Set.Remove(m.Source);
                    if (m.Source != Delta && m.Source != Forgotten) p.Backrow++;
                }
                if (m.Source == Fort && m.Target != 0 && m.Target != Pumpkin && !p.Spent(Use.PumpkinHand)
                    && p.Deck.Contains(Pumpkin) && p.CanUse(Pumpkin) && p.Settable() > 0 && !p.Rules.NoGrave
                    && (p.Spent(Use.StareHand) || p.Rules.Fuwalos || p.Rules.Maxx || p.Rules.Meowls))
                    // A spent Stare has already supplied the discard. Using
                    // Hubrow here adds another interruption and consumes the
                    // Normal for no extra starter.
                    p.Risk += p.Spent(Use.StareHand) ? 370 : 205;
                if (m.Source == Forgotten && RankTenOpen(p)) p.Risk += 490;
                if (m.Source == Delta && m.Target != Lord && p.Deck.Contains(Lord) && p.CanUse(Lord)
                    && !p.Spent(Use.ZombieLock | Use.SetLock) && !p.Rules.NoGrave && p.Extra.Contains(Varudras)
                    && !p.Rules.Drain && !p.Rules.Maxx && !p.Rules.Fuwalos && !p.Rules.Meowls
                    && p.CanSpecial(Varudras, Extra) && p.CanSpecial(Lord, Grave, true)
                    && (p.Field.Any(b => b.FaceUp && b.Zombie)
                        || p.Hand.Contains(Pumpkin) && !p.Spent(Use.PumpkinHand) && p.Settable() > 0
                        || p.ReadyCalls > 0 && p.Grave.Contains(Pumpkin)))
                    p.Risk += 315;
                if (m.Source == Forgotten || m.Source == Delta)
                {
                    if (p.DeltaActive) Send(p, Delta);
                    p.DeltaActive = m.Source == Delta;
                    p.ForgottenActive = m.Source == Forgotten;
                }
                else Send(p, m.Source);
                if (m.Source == Terra || (m.Source == Fort && m.Target != 0))
                    Add(p, m.Target);
                else if (m.Source == Fort)
                {
                    for (int i = 0; i < p.Field.Count; i++)
                    {
                        Body b = p.Field[i];
                        if (b.Zombie && b.FaceUp) b.Power += 400;
                        p.Field[i] = b;
                    }
                    if (p.Rules.Draw && p.Deck.Count > p.Calls + p.Draws)
                        p.Draws += p.Calls; // Never assume an identity for a draw.
                }
                else if (m.Source == Forgotten)
                {
                    int count = Math.Min(3, Math.Min(p.Settable(), p.Backrow));
                    for (int i = 0; i < count; i++) SetCall(p, false);
                    if (count > 0) p.Used |= Use.SetLock;
                }
                else
                {
                    p.Deck.Remove(m.Target);
                    Send(p, m.Target);
                }
                return p;
            }
            switch (m.Effect)
            {
                case Use.PumpkinHand:
                    SetCall(p, true);
                    Spend(p, m); // Discard happens only on successful resolution.
                    break;
                case Use.StareHand:
                    Spend(p, m);
                    Add(p, m.Target);
                    break;
                case Use.UniSend:
                case Use.UniDiscard:
                case Use.Mill:
                    if (m.Effect == Use.Mill && p.Calls > 0 && p.Has(Pumpkin) && p.Has(Changshi)
                        && !p.Rules.NoGrave && !p.Rules.Drain && !p.Rules.Maxx && p.Rules.Search
                        && !p.Has(Samuel) && !p.Has(Great) && p.Extra.Contains(Great)
                        && !p.Spent(Use.Find) && !RankTenOpen(p))
                    {
                        // With only one pair and no Samuel, Mary would have to
                        // consume our one Rank 6. Preserve Legion and find Vortex.
                        if (p.Field.Count == 2 && !p.Extra.Contains(Samuel)
                            && p.Deck.Contains(Bloom) && p.Deck.Contains(Stare) && !p.Hand.Contains(Stare)
                            && p.Deck.Contains(Vortex) && !p.Available(Vortex) && p.Deck.Contains(Forgotten)
                            && !p.Rules.NoRemove && p.CanUse(Bloom) && !p.Spent(Use.StareHand | Use.BloomEffect)
                            && !p.Grave.Contains(Lord) && m.Target != Bloom)
                            p.Risk += 264;
                        // With a spare body, Samuel can revive a freshly milled
                        // Ash and Great can return it along with the spent Call.
                        if (p.Has(Hubrow) && !p.Hand.Contains(Ash) && p.Deck.Contains(Ash)
                            && p.Deck.Contains(Army) && p.Extra.Contains(Samuel) && p.CanUse(Samuel)
                            && !p.Spent(Use.SamuelRevive | Use.ArmySummon) && !p.Has(Grace)
                            && !p.Rules.Fuwalos && !p.Rules.Meowls && !p.Rules.Winda
                            && !p.Grave.Contains(Lord) && m.Target != Ash)
                            p.Risk += 220;
                    }
                    if (m.Effect == Use.Mill && ArmyBridgeAvailable(p) && p.Deck.Contains(Army)
                        && !p.Rules.Fuwalos && !p.Rules.Maxx && !p.Rules.Meowls)
                    {
                        if (m.Target != (PreferBloomForVortex(p) ? Bloom : Army)) p.Risk += 235;
                    }
                    if (m.Effect == Use.Mill && m.Target == Bloom && RankTenOpen(p)) p.Risk += 320;
                    if (m.Effect != Use.Mill)
                    {
                        int i = p.Field.FindIndex(c => c.Zone == m.Slot);
                        Body b = p.Field[i];
                        b.Level++;
                        p.Field[i] = b;
                    }
                    if (m.Effect == Use.UniSend) p.Used |= Use.ZombieAttack;
                    if (m.Effect == Use.UniDiscard) Spend(p, m);
                    else
                    {
                        p.Deck.Remove(m.Target);
                        Send(p, m.Target);
                    }
                    break;
                case Use.ReverieHand:
                    // Keep the delayed Xyz recovery or the live interruption
                    // when Changshi is otherwise stuck in hand.
                    if (m.Pay != Changshi && p.Hand.Contains(Changshi) && DiscardLoss(p, Changshi) < 0)
                        p.Risk += 235;
                    if (p.Hand.Contains(Pumpkin) && !p.Spent(Use.PumpkinHand) && p.Settable() > 0
                        && p.Hand.Contains(Changshi) && (p.Rules.Fuwalos || p.Rules.Purulia || p.Rules.Maxx))
                        p.Risk += 198;
                    p.Risk += DiscardLoss(p, m.Pay);
                    Spend(p, m);
                    Deploy(p, Reverie, Hand, zombieEffect: true);
                    break;
                case Use.ArmySummon:
                    // Keep the GY target available for Samuel's activation.
                    if (p.Has(Pumpkin) && p.Has(Changshi) && !p.Has(Samuel) && p.Extra.Contains(Samuel))
                        p.Risk += 125;
                    Deploy(p, Army, m.From, zombieEffect: true);
                    break;
                case Use.SamuelRevive:
                    if (p.Has(Great) && !p.Spent(Use.Bounce) && p.Grave.Contains(Ash)
                        && p.Calls > 0 && !p.Hand.Contains(Ash) && !RankTenOpen(p) && m.Target != Ash)
                        p.Risk += 172;
                    Spend(p, m);
                    Deploy(p, m.Target, Grave, zombieEffect: true);
                    break;
                case Use.Bounce:
                    if (p.Grave.Contains(Ash) && p.Calls > 0 && !p.Hand.Contains(Ash)
                        && p.Spent(Use.Mill) && !p.Spent(Use.SamuelRevive) && p.Enemies == 0
                        && (p.Has(Samuel) || p.Field.Count(b => b.Level == 6) >= 2
                            || p.Has(Changshi) && p.Hand.Contains(Army)) && !RankTenOpen(p))
                        p.Risk += 202;
                    Spend(p, m);
                    if (m.Target == Haunted)
                    {
                        if (RankTenOpen(p) && p.Grave.Contains(Lord) && !p.CanSpendDelta && !p.MarySpell)
                            p.Risk += 192;
                        p.Calls--;
                        p.Backrow++;
                        p.Hand.Add(Haunted);
                    }
                    if (p.Enemies > 0)
                    {
                        RemoveEnemy(p);
                        if (m.Target == 0) RemoveEnemy(p);
                    }
                    else
                    {
                        int id = p.Has(Ash) ? Ash : Uni;
                        int index = p.Field.FindIndex(b => b.Id == id && b.FaceUp && !b.Linked);
                        if (index >= 0)
                        {
                            p.Field.RemoveAt(index);
                            p.Hand.Add(id);
                        }
                    }
                    break;
                case Use.XyzRemoval:
                    Spend(p, m);
                    RemoveEnemy(p);
                    break;
                case Use.MakeToken:
                    p.CanSpendDelta = true;
                    Deploy(p, DeltaToken, 0);
                    break;
                case Use.MaryRevive:
                    p.Field.RemoveAll(b => b.Zone == m.Slot);
                    p.MarySpell = true;
                    p.Backrow--;
                    Deploy(p, m.Target, m.TargetFrom, zombieEffect: true);
                    break;
                case Use.LordGrave:
                    Spend(p, m);
                    Add(p, Lord, Grave);
                    Deploy(p, Lord, Hand, zombieEffect: true);
                    Body lord = p.Field.Last();
                    lord.Power += 1000;
                    p.Field[p.Field.Count - 1] = lord;
                    break;
                case Use.LordHand:
                    p.Risk += DiscardLoss(p, m.Pay);
                    Spend(p, m);
                    p.Hand.Remove(Lord);
                    Send(p, Lord);
                    RemoveEnemy(p);
                    break;
            }
            return p;
        }

        // Every settled position competes against stopping now. Unresolved
        // searches, on-summon triggers and future draws are not playable cards.
        private static int Evaluate(Position p)
        {
            int value = p.Hand.Count * 17 - p.Risk - p.Pressure * 151 + p.Draws * 64
                + p.RemovedEnemies * 198 - (p.Summons >= 5 && !p.Active(Varudras) ? 42 : 0);
            bool interaction = !p.Rules.NoGrave && !p.Rules.NoSpecial && p.Grave.Any(i => i == Pumpkin || i == Stare
                || i == Mammoth || i == King || i == Lord || i == Changshi);
            int calls = p.SetCalls + Math.Min(p.Backrow, p.Hand.Count(i => i == Haunted));
            if (p.Hand.Contains(Ash)) value += 56;
            if (p.Hand.Contains(Belle)) value += 41;
            if (p.Hand.Contains(CardId.MaxxC)) value += 56;
            if (p.Hand.Contains(Uni) && p.Spent(Use.UniSend)) value += 34;
            if (p.Hand.Contains(Pumpkin) && !p.Spent(Use.PumpkinHand)) value += 16;
            if (p.Hand.Contains(Stare) && !p.Spent(Use.StareHand)) value += 18;
            if (p.Available(Forgotten) && !p.ForgottenActive) value += 24;
            if (p.Available(Delta) && !p.DeltaActive) value += 15;
            if (p.DeltaActive) value += 26;
            if (p.ForgottenActive) value += calls > 0 && interaction ? 140 : 20;
            if ((p.DeltaActive || p.ForgottenActive || p.Rules.EnemyField) && p.Grave.Contains(King)
                && !p.Rules.NoGrave && !p.Rules.NoSpecial && p.CanUse(King)) value += 110;
            if (interaction && calls > 0)
            {
                value += 61 + calls * 16;
                if (p.Grave.Contains(Pumpkin) && (p.Deck.Contains(Stare) || p.Deck.Contains(Mammoth))) value += 39;
                if (p.Grave.Contains(Stare)) value += 33;
                if (p.Grave.Contains(Mammoth)) value += 25;
            }
            if (p.Calls > 0 && p.Grave.Contains(Army) && !p.Spent(Use.ArmySummon)) value += 19;
            if (p.Available(Vortex) && (p.Calls > 0 || calls > 0 && interaction)
                && p.Field.Any(b => b.FaceUp && b.Zombie)) value += 74;
            int power = 0;
            foreach (Body b in p.Field)
            {
                if (b.Id == DeltaToken)
                    continue;
                value += 15 + Math.Max(0, b.Power) / 115;
                if (b.Attack && (b.Zombie || !p.Spent(Use.ZombieAttack))) power += Math.Max(0, b.Power);
                if (!b.Live) continue;
                int count = b.Materials.Length;
                if (b.Id == Legion && (count >= 2 || count == 1 && Extras.Contains(b.Materials[0])))
                    value += 258;
                if (b.Id == Great && (p.Calls > 0 || calls > 0)) value += 54;
                if (b.Zombie && count > 0 && b.Materials.Contains(Mammoth)) value += 42;
                if (b.Id == Samuel && count > 0 && !p.Rules.NoGrave && !p.Rules.NoSpecial)
                    value += p.Room() ? (interaction ? 218 : 79) : 50;
                if (b.Id == Lars && count >= 2) value += 123;
                if (b.Id == Varudras && count >= 1) value += count > 1 ? 332 : 225;
                if (b.Id == Wollow && count > 0) value += Math.Min(120, p.Rules.OpposingGY * 15);
                if (b.Id == King) value += 118;
            }
            if (p.Rules.Battle)
            {
                int damage = p.Enemies > 0 ? Math.Max(0, power - p.Rules.EnemyPower) : power;
                value += damage / 45;
                if (p.Enemies == 0 && damage >= p.Rules.EnemyLife) value += 3800;
            }
            if (p.Life <= 2000) value -= 65;
            return value;
        }

        private static int Potential(Position p)
        {
            int value = 0;
            if ((p.Events & (Use.Recruit | Use.Find | Use.BloomEffect | Use.HubrowMill)) != 0) value += 130;
            if ((p.Events & (Use.GraceRevive | Use.AngelRecruit | Use.ReverieGrave)) != 0) value += 100;
            if (p.Hand.Contains(Pumpkin) && !p.Spent(Use.PumpkinHand)) value += 77;
            if (p.ReadyCalls > 0 && p.Grave.Contains(Pumpkin)) value += 80;
            if (p.Has(Changshi) && !p.Spent(Use.Mill)) value += 62;
            if (p.Has(Samuel) && p.Grave.Contains(Army) && !p.Spent(Use.ArmySummon)) value += 305;
            if (p.Has(Samuel) && p.Has(Pumpkin) && p.Has(Army)) value += 195;
            if (p.Field.Count > 0 && p.Grave.Contains(Army) && p.Calls > 0 && !p.Spent(Use.ArmySummon)) value += 65;
            if (RankTenOpen(p))
            {
                if (p.DeltaActive && p.Grave.Contains(Lord))
                {
                    value += 112;
                    if (p.Grave.Contains(Army) && p.Calls > 0 && !p.Spent(Use.ArmySummon)
                        && !p.Rules.Maxx && !p.Rules.Meowls && !p.Rules.Fuwalos)
                        value += 158;
                }
                if (p.Has(Lord)) value += 168;
                if (p.Has(Angel) || p.Has(Mary) && p.Grave.Contains(Lord)) value += 255;
                if (p.Has(Mad) && p.Has(Lord)) value += 310;
                if (p.Has(DeltaToken) && (p.Grave.Contains(Lord) || p.Has(Lord))) value += 130;
            }
            if (p.Field.Count(b => b.Level == 6) >= 2) value += 72;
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
            const int depthLimit = 26, width = 21, perDepth = 230, nodeLimit = 3200;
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

        // After Great finds Army, keep the linked pair for Samuel and the
        // spent Call for Eldlich. Recheck a single step on each busy menu.
        private static Decision RankTenFallback(Position p)
        {
            if (!p.Spent(Use.Find) || p.Spent(Use.ArmySummon | Use.LordGrave | Use.AngelSummon)
                || p.Enemies != 0 || p.Rules.EnemyBackrow != 0
                || p.Rules.Maxx || p.Rules.Fuwalos || p.Rules.Meowls || p.Rules.Purulia
                || p.Calls == 0 || !p.Hand.Contains(Army) || !p.CanUse(Army) || !p.CanSpecial(Army, Hand, true)
                || !CanReachVarudras(p) || !p.CanUse(Legion) || !p.CanUse(Samuel)
                || !p.Extra.Contains(Angel) || !p.Extra.Contains(Mad) || !p.CanUse(Angel))
                return null;

            Step step = null;
            if (p.Has(Samuel))
            {
                if (!p.Has(Legion) || !p.Spent(Use.Mill) || p.OrphanCalls() <= 0)
                    return null;
                if (p.Grave.Contains(Lord) && !p.Spent(Use.SamuelRevive))
                    step = p.Field.Where(b => b.Id == Samuel && b.Live).SelectMany(b => FieldChoices(p, b))
                        .FirstOrDefault(m => m.Effect == Use.SamuelRevive && m.Pay == Pumpkin && m.Target == Lord);
                else if (p.Has(Lord) && p.Spent(Use.SamuelRevive) && p.CanSpecial(Army, Hand))
                    step = new Step(Army, Hand, Use.ArmySummon, Army, Hand);
            }
            else
            {
                var pumpkin = p.Field.FirstOrDefault(b => b.Id == Pumpkin && b.FaceUp && b.Level == 6);
                var changshi = p.Field.FirstOrDefault(b => b.Id == Changshi && b.Live && b.Level == 6);
                if (pumpkin.Id == 0 || changshi.Id == 0 || p.Spent(Use.SamuelRevive)
                    || !p.Extra.Contains(Samuel) || !p.CanSpecial(Samuel, Extra))
                    return null;
                if (p.Spent(Use.Mill) && p.Has(Legion) && p.Grave.Contains(Lord))
                    step = ExtraStep(p, Samuel, pumpkin, changshi);
                else if (!p.Spent(Use.Climb | Use.Mill) && p.Deck.Contains(Lord)
                    && p.Rules.Offers.Any(o => o != null && o.Effect == Use.Mill))
                {
                    var great = p.Field.FirstOrDefault(b => b.Id == Great && b.FaceUp && b.Xyz && b.Zombie
                        && b.Materials.Length > 0);
                    if (great.Id == Great)
                        step = ExtraStep(p, Legion, great);
                }
            }
            return step != null && p.Rules.Offers.Any(step.Matches) ? new Decision { First = step } : null;
        }

        private Decision Plan(MainPhase menu, out Position root)
        {
            root = null;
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
                    root = Capture(menu);
                    if (_expected != null)
                    {
                        bool matched = SameOutcome(_expected, root);
                        Logger.DebugWriteLine(matched ? "[Pumpking] Observed planned outcome." : "[Pumpking] Outcome changed. Replanning.");
                        _expected = null;
                    }
                    int remaining = BudgetMs - (int)clock.ElapsedMilliseconds;
                    if (remaining <= 0 || !SearchSlots.Wait(remaining, request.Token))
                        return null;
                    entered = true;
                    Decision result = Search(root, clock, request.Token);
                    if (request.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                    {
                        Logger.DebugWriteLine("[Pumpking] Search deadline reached. Reassessing the current offer.");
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
            return expected.DeltaActive == observed.DeltaActive && expected.ForgottenActive == observed.ForgottenActive
                && expected.Calls == observed.Calls && expected.SetCalls == observed.SetCalls
                && expected.Life == observed.Life && expected.Enemies == observed.Enemies
                && expected.Rules.Search == observed.Rules.Search && expected.Rules.Banish == observed.Rules.Banish
                && expected.Hand.OrderBy(i => i).SequenceEqual(observed.Hand.OrderBy(i => i))
                && expected.Deck.OrderBy(i => i).SequenceEqual(observed.Deck.OrderBy(i => i))
                && expected.Extra.OrderBy(i => i).SequenceEqual(observed.Extra.OrderBy(i => i))
                && expected.Grave.OrderBy(i => i).SequenceEqual(observed.Grave.OrderBy(i => i))
                && expected.Field.OrderBy(b => b.Zone).Select(b => new { b.Id, b.Level, b.Live, b.Zone, OverlayCount = b.Materials.Length })
                    .SequenceEqual(observed.Field.OrderBy(b => b.Zone).Select(b => new { b.Id, b.Level, b.Live, b.Zone, OverlayCount = b.Materials.Length }));
        }

        private bool CommitMaterials(Step m)
        {
            var materials = new List<ClientCard>();
            foreach (int slot in m.Materials)
            {
                ClientCard card = Bot.MonsterZone[slot];
                if (card == null || !card.IsFaceup() || materials.Contains(card) || card.Controller != 0)
                    return false;
                materials.Add(card);
            }
            if (m.Source == Angel)
            {
                if (materials.Count != 1 || !materials[0].IsCode(Lord))
                    return false;
                AI.SelectMaterials(materials, HintMsg.Release);
                eldlichRouteActive = true;
                return true;
            }
            if (m.Source == LinkOne || m.Source == Mary)
            {
                int zones = Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Link);
                if (zones == 0 || !Util.GetLinkMaterials(materials, NamedCard.Get(m.Source).Level,
                        materials.Count, materials.Count).Any())
                    return false;
                AI.SelectPlace((zones & (1 << m.Zone)) != 0 ? 1 << m.Zone : zones);
            }
            else if (m.Source == Legion && materials.Count == 1)
            {
                if (!IsKnownRank6ZombieXyz(materials[0]))
                    return false;
            }
            else if (!Util.GetXyzMaterials(materials, m.Source == Varudras ? 10 : 6, 2).Any(pair => pair.Count == 2))
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private void RegisterMain(ExecutorType kind, int id, Func<bool> tactical)
        {
            AddExecutor(kind, id, () => TryPlan(tactical));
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
            Step offered = Offer(Card, Type, ActivateDescription);
            if (offered == null)
                return tactical();
            if (_menu != menu)
            {
                _menu = menu;
                Position root;
                _decision = Plan(menu, out root);
                if (_decision == null && root != null && _menu == menu && !_disconnected)
                    _decision = RankTenFallback(root);
            }
            if (_decision == null)
            {
                if (_disconnected)
                    return false;
                if (offered.Effect == Use.UniDiscard)
                {
                    if ((_used & Use.UniSend) == 0 || Card.Level <= 0 || !CanDiscardBloomForPumpking(Capture(null)))
                        return false;
                }
                else if (!tactical())
                    return false;
                // Reverie's cost can arrive before OnChaining. Choose from
                // that prompt, while Uni discards only on resolution.
                if (offered.Effect == Use.StareHand || offered.Effect == Use.UniDiscard
                    || offered.Effect == Use.ReverieHand)
                {
                    if (offered.Effect != Use.ReverieHand)
                        offered.Pay = offered.Effect == Use.StareHand ? Stare : Bloom;
                    offered.PayFrom = Hand;
                    _pending = new Decision { First = offered };
                    _link = 0;
                    RetireMenu();
                }
                return true;
            }
            Step m = _decision.First;
            if (m == null || !m.Matches(offered))
                return false;
            if (m.Materials != null && !CommitMaterials(m))
                return false;
            if (m.Source == Haunted)
            {
                plannedCallReviveId = m.Target;
                callReviveSelectionPending = true;
            }
            if (m.Source == Burial) selectedFoolishBurialSendId = m.Target;
            if (m.Source == Mezuki && m.From == Grave) mezukiReviveSelectionPending = true;
            switch (m.Effect)
            {
                case Use.PumpkinHand:
                    pumpkingHandEffectAttempted = pumpkingHandSelectionPending = true;
                    pumpkingCallPromptCompleted = false;
                    pumpkingDiscardSelfRequired = true;
                    pendingPumpkingHandCard = Card;
                    break;
                case Use.SamuelRevive:
                    plannedSamuelReviveId = m.Target;
                    samuelOwnTurnValueRevivePending = samuelReviveSelectionPending = samuelFieldEffectCommittedThisTurn = true;
                    break;
                case Use.Mill:
                    changshiMillAttempted = true;
                    selectedChangshiMillId = m.Target;
                    break;
                case Use.ArmySummon: armySpecialSummonEffectCommittedThisTurn = true; break;
                case Use.Bounce: greatPumpkingBounceAttempted = true; break;
                case Use.XyzRemoval: sheridanRemovalAttemptedThisTurn = true; break;
                case Use.DeltaField: selectedDeltaSendId = m.Target; break;
                case Use.MakeToken: pendingDeltaTokenFieldInstance = Card; break;
                case Use.LordHand:
                    eldlichHandSelectionPending = true;
                    eldlichHandCostPromptCompleted = false;
                    break;
                case Use.LordGrave:
                    pendingEldlichGraveFieldCost = Bot.GetSpells().FirstOrDefault(c => c.IsCode(m.Pay)
                        && (m.PayZone < 0 || c.Sequence == m.PayZone && GetEldlichGraveFieldCostScore(c) < int.MaxValue)
                        && (m.Pay != Haunted || c.IsFacedown() || IsUnlinkedFaceupCall(c)));
                    if (pendingEldlichGraveFieldCost == null)
                        return false;
                    break;
                case Use.MaryRevive:
                    flyingMaryEldlichReviveSelectionPending = m.Target == Lord;
                    flyingMaryComebackPumpkingPending = m.Target == Pumpkin;
                    break;
            }
            if (m.Kind == ExecutorType.Activate && Card.IsSpell() && m.From == Hand)
                SelectSTPlace(Card, true);
            _pending = _decision;
            _link = 0;
            if (m.Kind != ExecutorType.Activate)
                _expected = _decision.Predicted;
            Logger.DebugWriteLine("[Pumpking] Chose " + m.Kind + " " + m.Source + " " + m.Effect
                + " target " + m.Target + (m.DiscardsOnResolution ? " resolution discard " : " payment ")
                + m.Pay + " from " + m.PayFrom + " score " + _decision.Score);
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
            _forgottenSend = null;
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
                _used |= Use.Normal;
                _summons++;
                summonCount = 0;
            }
            ResetAction();
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            int own = Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            _summons += own;
            if (own > 0) _specials++;
            RetireMenu();
            if (_pending != null && _pending.First.Kind == ExecutorType.SpSummon)
            {
                if (_pending.First.Source == Legion) _used |= Use.Climb;
                if (_pending.First.Source == Angel) _used |= Use.AngelSummon;
                ResetAction();
            }
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            RetireMenu();
            if (player != 0)
            {
                if (IsLiveEnemyMonster(card))
                    enemyMonstersActivatedThisTurn.Add(card);
                _expected = null;
                if (_pending != null)
                    _pending.Predicted = null;
                return;
            }
            if (card == null)
                return;
            if (_pending != null && _pending.First.Kind == ExecutorType.Activate && _link == 0
                && card.Id == _pending.First.Source)
            {
                _link = Duel.CurrentChain.Count + 1;
                _used |= _pending.First.Effect;
            }
            if (card.IsCode(Forgotten))
                _setAtActivation = Bot.GetSpells().Count(c => c.IsCode(Haunted) && c.IsFacedown());
        }

        private void RecordResolution(ChainInfo chain, bool negated)
        {
            RetireMenu();
            if (chain == null || chain.ActivatePlayer != 0)
                return;
            int id = chain.ActivateId;
            bool field = chain.ActivateLocation == Monster;
            bool grave = chain.ActivateLocation == Grave;
            int desc = chain.ActivateDescription;
            // "Use" effects remain spent when negated. Only resolved effects
            // impose summon restrictions. Actual movements own every payment.
            if (id == Pumpkin)
            {
                _used |= field ? Use.Recruit : Use.PumpkinHand;
                if (field && !negated) _used |= Use.GraveLock;
            }
            if (id == Stare) _used |= field ? Use.HairDisable : Use.StareHand;
            if (id == Lord) _used |= grave ? Use.LordGrave : Use.LordHand;
            if (id == Changshi && field) _used |= Use.Mill;
            if (id == Reverie && !field) _used |= grave ? Use.ReverieGrave : Use.ReverieHand;
            if (id == Samuel && field) _used |= Use.SamuelRevive;
            if (id == Army)
            {
                if (desc == Util.GetStringId(Army, 1) || (grave && chain.RelatedCard == _armySet))
                    _used |= Use.SendArmy;
                else if (desc == Util.GetStringId(Army, 0) || armySpecialSummonEffectCommittedThisTurn)
                    _used |= Use.ArmySummon;
            }
            if (id == Hubrow && desc != Util.GetStringId(Hubrow, 2)) _used |= Use.HubrowMill;
            if (id == Grace && grave) _used |= Use.GraceRevive;
            if (id == Great) _used |= desc == Util.GetStringId(Great, 2) ? Use.Bounce : Use.Find;
            if (id == Angel && grave) _used |= Use.AngelRecruit;
            if (id == Mary) _used |= field ? Use.MaryRevive : Use.MaryBreak;
            if (id == Mammoth) _used |= Use.SkullBreak;
            if (id == Fort && !negated) _used |= Use.Fortify;
            if (id == Bloom)
            {
                _used |= Use.BloomEffect;
                if (!negated) _used |= Use.ZombieLock;
            }
            if (id == Uni && field)
            {
                Use effect = UniEffect(desc);
                _used |= effect;
                // The mill imposes the attack restriction even if its target
                // has left the field. A negated link never runs that operation.
                if (effect == Use.UniSend && !negated)
                    _used |= Use.ZombieAttack;
                Logger.DebugWriteLine("[Pumpking] Uni-Zombie " + effect + " negated " + negated
                    + " Zombie-only attacks " + ((_used & Use.ZombieAttack) != 0));
            }
            if (id == Delta)
            {
                if (grave) _used |= Use.DeltaRecover;
                else if (desc == Util.GetStringId(Delta, 1)) _used |= Use.MakeToken;
                else if (!negated) _used |= Use.DeltaField;
            }
            if (id == Forgotten)
            {
                if (desc == Util.GetStringId(Forgotten, 1)
                    || (desc == -1 && _forgottenSend != null && chain.RelatedCard == _forgottenSend))
                    _used |= Use.ForgottenSend;
                else if (!negated)
                {
                    _used |= Use.ForgottenField;
                    if (Bot.GetSpells().Count(c => c.IsCode(Haunted) && c.IsFacedown()) > _setAtActivation)
                    {
                        _used |= Use.SetLock;
                        _forgottenThrough = Duel.Turn + (Duel.Player == 0 ? 1 : 0);
                    }
                }
            }
            if (_pending != null && _link == Duel.SolvingChainIndex && chain.IsActivateCode(_pending.First.Source))
            {
                _expected = negated ? null : _pending.Predicted;
                if (negated)
                    Logger.DebugWriteLine("[Pumpking] Negated. Replan with observed costs.");
                ResetAction();
            }
        }

        private Step Pending()
        {
            if (_pending == null || _pending.First.Kind != ExecutorType.Activate)
                return null;
            bool resolving = Duel.SolvingChainIndex != 0;
            if (_link == 0)
                return !resolving && Duel.CurrentChain.Count == 0 ? _pending.First : null;
            ChainInfo link = resolving ? Duel.GetCurrentSolvingChainInfo() : Duel.CurrentChainInfo.LastOrDefault();
            return _link == (resolving ? Duel.SolvingChainIndex : Duel.CurrentChain.Count)
                && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(_pending.First.Source)
                && (_pending.First.Source != Uni || UniEffect(link.ActivateDescription) == _pending.First.Effect)
                && !Duel.IsCurrentSolvingChainNegated() ? _pending.First : null;
        }

        private IList<ClientCard> SelectPlanned(IList<ClientCard> cards, int min, int max, int hint)
        {
            Step m = Pending();
            if (m == null || cards == null || min > 1 || max < 1 || AI.HaveSelectedCards())
                return null;
            bool solving = Duel.SolvingChainIndex > 0;
            ClientCard result = null;
            if (!solving && m.Effect == Use.Bounce && hint == HintMsg.ReturnToHand)
            {
                var picks = GetGreatPumpkingEnemyBouncePriority(cards).Where(c => c != null && c.Controller == 1)
                    .Distinct().Take(Math.Min(2, max)).ToList();
                var call = cards.FirstOrDefault(IsUnlinkedFaceupCall);
                if (call != null && m.Target == Haunted && picks.Count < max && picks.Count < 2)
                    picks.Add(call);
                var recyclable = cards.Where(c => c.Controller == 0 && c.Location == Monster && c.IsFaceup()
                    && (c.IsCode(Ash) || c.IsCode(Uni) && (_used & Use.UniSend) != 0)
                    && !Bot.GetSpells().Any(t => GetCallLinkedMonster(t) == c))
                    .OrderByDescending(c => c.IsCode(Ash)).FirstOrDefault();
                if (recyclable != null && picks.Count < max && picks.Count < 2)
                    picks.Add(recyclable);
                if (picks.Count >= min && picks.Count > 0)
                    return picks;
            }
            if (!solving && m.PayFrom == CardLocation.Overlay
                && (hint == HintMsg.RemoveXyz || hint == HintMsg.DeattachFrom || cards.All(c => c.Location == CardLocation.Overlay)))
                result = cards.FirstOrDefault(c => c.Id == m.Pay);
            if (!solving && (m.Effect == Use.ReverieHand || m.Effect == Use.LordHand)
                && (hint == HintMsg.Discard || hint == HintMsg.ToGrave))
            {
                result = cards.FirstOrDefault(c => c.Id == m.Pay && c.Controller == 0 && c.Location == Hand);
                if (result != null && m.Effect == Use.LordHand) eldlichHandCostPromptCompleted = true;
            }
            if (!solving && m.Effect == Use.LordGrave && hint == HintMsg.ToGrave)
            {
                result = FindMatchingCandidate(cards, pendingEldlichGraveFieldCost);
                if (result != null)
                    pendingEldlichGraveFieldCost = null;
            }
            if (!solving && m.Source == Uni && hint == HintMsg.Faceup)
                result = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == Monster && c.Sequence == m.Slot);
            if (!solving && (m.Source == Haunted || m.Source == Mary || m.Source == Samuel || m.Source == Mezuki)
                && (hint == HintMsg.Target || hint == HintMsg.SpSummon))
            {
                result = cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Target && c.Location == m.TargetFrom);
                if (result != null && m.Source == Samuel) selectedSamuelReviveId = result.Id;
            }
            // An opposing response invalidates the simulated board, even when
            // Stare still resolves. Recheck the live defense before searching.
            if (solving && _pending.Predicted == null && m.Effect == Use.StareHand
                && hint == HintMsg.AddToHand && _pending.CostObserved && !HasForgotten()
                && Bot.Graveyard.Any(c => c.IsCode(Stare)) && CanDefendWithForgotten(Capture(null)))
                result = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == DrawPile && c.Id == Forgotten);
            if (solving && _pending.Predicted != null && m.TargetFrom == DrawPile
                && ((hint == HintMsg.ToGrave && (m.Source == Changshi || m.Source == Uni || m.Source == Burial || m.Source == Delta))
                    || (hint == HintMsg.AddToHand && (m.Source == Terra || m.Source == Stare || m.Source == Fort))))
                result = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == DrawPile && c.Id == m.Target);
            if (solving && m.Effect == Use.UniDiscard && (hint == HintMsg.Discard || cards.All(c => c.Location == Hand)))
                result = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == Hand && c.Id == m.Pay);
            return result == null ? null : new List<ClientCard> { result };
        }

        private readonly HashSet<int> activatedThisTurn = new HashSet<int>();
        private readonly List<ClientCard> currentNegateCardList = new List<ClientCard>();


        private bool dominusImpulseHandLock = false;

        private const int PumpkingHandMarker = CardId.PumpkingTheKingOfGraveGhosts + 1000;

        private enum PumpkingComboState
        {
            None,
            PreparingPumpking,
            HublotSummoned,
            HublotResolved,
            PumpkingReady,
            CallReady,
            PumpkingRevived,
            ChangshiSummoned,
            SamuelSummoned,
            SamuelRevived,
            GreatPumpkingSummoned,
            UndyingSummoned
        }


        private enum StrategicGoal
        {
            None,
            SecurePumpking,
            ProduceLevel6Bodies,
            CompleteNormalPumpkingRoute,
            CompleteUraraRoute,
            CompleteEldlichRoute,
            NegateImmediateThreat,
            RemoveImmediateThreat,
            BuildVarudras,
            EnableEldlichWithNormalZombie,
            PreserveEndboard
        }

        private enum ComboRoute
        {
            None,
            NormalPumpking,
            UraraRecovery,
            EldlichRank10,
            VarudrasExtension,
            BrickEldlich,
            PumpkingRecoveryLoop
        }

        private enum InterruptMode
        {
            Hold,
            SamuelReactiveNegate,
            SamuelReactiveReviveBeforeControl,
            SamuelPreemptNegate,
            SamuelPreemptSnakehair,
            SamuelPreemptMammoth,
            VarudrasHardNegate
        }

        private enum VarudrasDestroyMode
        {
            None,
            TriggeredEnemyRemoval,
            PostNegateRemoval
        }

        private enum SurplusRank6Plan
        {
            None,
            SheridanRemoval,
            LarsNegate,
            WollowPower
        }

        private sealed class InterruptPlan
        {
            public InterruptMode Mode;
            public ClientCard ChainSource;


            public ClientCard EnemyTarget;
            public ClientCard SamuelReviveTarget;
            public ClientCard SamuelDisableTarget;
            public ClientCard FollowUpTarget;
            public string Reason;
        }

        private PumpkingComboState pumpkingComboState = PumpkingComboState.None;
        private StrategicGoal currentStrategicGoal = StrategicGoal.None;
        private ComboRoute currentComboRoute = ComboRoute.None;
        private InterruptMode pendingInterruptMode = InterruptMode.Hold;
        private int plannedSamuelReviveId = 0;
        private bool plannedSamuelReviveResolved = false;
        private ClientCard freshEnemyMonster = null;
        private ClientCard freshEnemyFaceupCard = null;
        private bool enemyCommitmentWindow = false;
        private int enemyCommitmentTurn = -1;
        private ClientCard pendingSnakehairDisableTarget = null;
        private readonly HashSet<ClientCard> enemyMonstersActivatedThisTurn = new HashSet<ClientCard>();
        private ClientCard pendingMammothDestroyTarget = null;
        private bool ectoplasmicSearchUsed = false;
        private bool pumpkingSearchSucceeded = false;
        private bool callSetByPumpking = false;
        private bool pumpkingHandEffectAttempted = false;


        private bool pumpkingHandSelectionPending = false;
        private bool pumpkingCallPromptCompleted = false;
        private bool pumpkingDiscardSelfRequired = false;
        private ClientCard pendingPumpkingHandCard = null;
        private bool pumpkingSummonEffectAttempted = false;
        private bool pumpkingSummonEffectResolved = false;
        private bool changshiMillAttempted = false;
        private bool changshiMillResolved = false;
        private bool samuelReviveResolved = false;
        private bool greatPumpkingSearchAttempted = false;
        private bool greatPumpkingSearchResolved = false;


        private bool greatPumpkingSearchWindowPending = false;
        private int selectedGreatPumpkingSearchId = 0;
        private bool greatPumpkingBounceAttempted = false;
        private bool greatPumpkingBounceResolved = false;


        private bool sheridanRemovalAttemptedThisTurn = false;
        private bool vampireGraceRouteActive = false;
        private bool vampireGraceReviveCommittedThisTurn = false;
        private bool zombieLockedThisTurn = false;


        private bool doomkingOptionPending = false;
        private bool doomkingPreferNegate = false;
        private VarudrasDestroyMode pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
        private ClientCard pendingVarudrasDestroyTarget = null;
        private ClientCard varudrasNegatedChainSource = null;
        private bool varudrasNegatedSourceWasAlreadyFaceup = false;


        private readonly List<ClientCard> opponentFaceupBeforeCurrentChain =
            new List<ClientCard>();


        private bool samuelReviveSelectionPending = false;


        private bool samuelOwnTurnValueRevivePending = false;


        private bool reverieOverlaySelectionPending = false;


        private bool samuelFieldEffectCommittedThisTurn = false;


        private bool samuelOpponentNegatePending = false;
        private ClientCard samuelNegateTarget = null;


        private bool mezukiReviveSelectionPending = false;


        private bool mezukiLevel6ExtensionPending = false;


        private bool armySpecialSummonEffectCommittedThisTurn = false;


        private bool eldlichHandSelectionPending = false;
        private bool eldlichHandCostPromptCompleted = false;


        private ClientCard pendingEldlichGraveFieldCost = null;


        private ClientCard freshSetCallByPumpkingInstance = null;


        private ClientCard spentDeltaFieldInstance = null;


        private ClientCard pendingDeltaTokenFieldInstance = null;


        private bool changshiHandRescueRouteActive = false;
        private bool changshiHandRescueEldlichLoaded = false;


        private bool ashReplayLineActive = false;


        private bool eldlichRouteActive = false;
        private bool eldlichRouteMarySummoned = false;


        private bool eldlichRouteRank10CommitPending = false;


        private bool flyingMaryEldlichReviveSelectionPending = false;


        private bool flyingMaryComebackPumpkingPending = false;


        private bool callReviveSelectionPending = false;
        private int plannedCallReviveId = 0;


        private ClientCard pendingInfiniteImpermanenceTarget = null;

        private bool samuelGraveRecycleSelectionPending = false;


        private ClientCard pendingUndyingTarget = null;


        private string lastSuckerMaterialPlanLog = null;


        private bool pumpkingStarterSeenThisDuel = false;

        private int selectedHublotSendId = 0;
        private int selectedHublotRecoverId = 0;
        private bool selectedHublotRecover = false;
        private int selectedHublotXyzId = 0;
        private int selectedChangshiMillId = 0;
        private int selectedDeltaSendId = 0;
        private int selectedFoolishBurialSendId = 0;
        private int selectedSamuelReviveId = 0;
        private int samuelRevivedCardId = 0;
        private int summonCount = 1;

        public PumpkingExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {


            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnDisconnected;
            AddExecutor(ExecutorType.Activate, CardId.GhostBelle, GhostBelleActivate);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCActivate);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, () => InfiniteImpermanenceActivate(earlierLink: false));
            AddExecutor(ExecutorType.Activate, CardId.DominusImpulse, DominusImpulseActivate);
            AddExecutor(ExecutorType.Activate, CardId.VortexOfTime, VortexOfTimeActivate);
            AddExecutor(ExecutorType.Activate, CardId.DoomkingBalerdroch, DoomkingBalerdrochActivate);


            RegisterMain(ExecutorType.Activate, CardId.OfficiatorOfDoomSamuel, OfficiatorOfDoomSamuelActivate);
            RegisterMain(ExecutorType.Activate, CardId.Varudras, VarudrasActivate);
            RegisterMain(ExecutorType.Activate, CardId.EvolzarLars, EvolzarLarsActivate);
            RegisterMain(ExecutorType.Activate, CardId.TheUndyingLegion, TheUndyingLegionActivate);
            RegisterMain(ExecutorType.Activate, CardId.PumpkingTheGreatGhostKing, PumpkingGreatGhostKingActivate);


            RegisterMain(ExecutorType.Activate, CardId.Terraforming, TerraformingActivate);
            RegisterMain(ExecutorType.Activate, CardId.StareOfTheSnakeHair, StareOfTheSnakeHairHandActivate);
            RegisterMain(ExecutorType.Activate, CardId.EctoplasmicFortification, EctoplasmicFortificationActivate);


            RegisterMain(ExecutorType.Summon, CardId.Hublot, HublotSummon);


            RegisterMain(ExecutorType.Summon, CardId.UniZombie, () => UniZombieSend() != 0);
            RegisterMain(ExecutorType.Activate, CardId.UniZombie, () => !IsCardEffectNegated()
                && ActivateDescription == Util.GetStringId(CardId.UniZombie, 1)
                && UniZombieSend() != 0);
            RegisterMain(ExecutorType.Summon, CardId.GlowUpBloom, () => (CanOpenWithBloom() || CanExtendWithBloom())
                && Bot.HasInExtra(CardId.Linkuriboh));
            RegisterMain(ExecutorType.SpSummon, CardId.Linkuriboh, LinkBloom);
            RegisterMain(ExecutorType.Activate, CardId.Linkuriboh, () => Card.Location == CardLocation.MonsterZone
                && !IsCardEffectNegated() && Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack > 0);
            RegisterMain(ExecutorType.Activate, CardId.GlowUpBloom, () => Card.Location == CardLocation.Grave
                && !IsCardEffectNegated() && DefaultCheckWhetherBotCanSearch());

            RegisterMain(ExecutorType.Summon, CardId.Mezuki, BrickZombieNormalSummon);
            RegisterMain(ExecutorType.Summon, CardId.AshBlossom, BrickZombieNormalSummon);
            RegisterMain(ExecutorType.Summon, CardId.GhostBelle, () => false);
            RegisterMain(ExecutorType.Activate, CardId.Hublot, HublotActivate);
            RegisterMain(ExecutorType.Activate, CardId.PumpkingTheKingOfGraveGhosts, PumpkingHandActivate);
            RegisterMain(ExecutorType.Activate, CardId.CallOfTheHaunted, CallOfTheHauntedActivate);
            RegisterMain(ExecutorType.Activate, CardId.PumpkingTheKingOfGraveGhosts, PumpkingSummonActivate);
            RegisterMain(ExecutorType.Activate, CardId.ChangshiTheSpiridao, ChangshiTheSpiridaoActivate);


            RegisterMain(ExecutorType.Activate, CardId.OfficiatingReverie, OfficiatingReverieActivate);


            RegisterMain(ExecutorType.Activate, CardId.DeltaOfInvitation, DeltaOfInvitationActivate);


            RegisterMain(ExecutorType.Activate, CardId.EldlichTheGoldenLord, EldlichTheGoldenLordActivate);
            RegisterMain(ExecutorType.Activate, CardId.ArmyOfTheHaunted, ArmyOfTheHauntedActivate);
            RegisterMain(ExecutorType.Activate, CardId.Mezuki, MezukiActivate);
            AddExecutor(ExecutorType.Activate, CardId.VampireGrace, VampireGraceActivate);
            AddExecutor(ExecutorType.Activate, CardId.DeltaOfInvitation, RecoverDelta);
            RegisterMain(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialActivate);
            AddExecutor(ExecutorType.Activate, CardId.GreatMammothOfTheNetherworld, GreatMammothActivate);
            RegisterMain(ExecutorType.Activate, CardId.StareOfTheSnakeHair, StareOfTheSnakeHairFieldActivate);


            RegisterMain(ExecutorType.SpSummon, CardId.Varudras, VarudrasSummon);


            RegisterMain(ExecutorType.SpSummon, CardId.FallenAngelOfTheGoldenLand, FallenAngelSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.FlyingMary, FlyingMaryEldlichRouteSummon);

            RegisterMain(ExecutorType.SpSummon, CardId.OfficiatorOfDoomSamuel, OfficiatorOfDoomSamuelSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.PumpkingTheGreatGhostKing, PumpkingGreatGhostKingSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.DhampirVampireSheridan, DhampirVampireSheridanSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.EvolzarLars, EvolzarLarsSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.WollowFounderOfTheDrudgeDragons, WollowSummon);
            RegisterMain(ExecutorType.SpSummon, CardId.TheUndyingLegion, TheUndyingLegionSummon);


            RegisterMain(ExecutorType.SpSummon, CardId.FlyingMary, FlyingMarySummon);


            RegisterMain(ExecutorType.Activate, CardId.CallOfTheForgotten, ForgottenActivate);
            RegisterMain(ExecutorType.Activate, CardId.DhampirVampireSheridan, DhampirVampireSheridanActivate);
            RegisterMain(ExecutorType.Activate, CardId.WollowFounderOfTheDrudgeDragons, WollowActivate);
            RegisterMain(ExecutorType.Activate, CardId.FallenAngelOfTheGoldenLand, FallenAngelActivate);
            AddExecutor(ExecutorType.Activate, CardId.EldlichTheMadGoldenLord, EldlichTheMadGoldenLordActivate);
            RegisterMain(ExecutorType.Activate, CardId.FlyingMary, FlyingMaryActivate);
            // Let direct responses to the latest link take priority.
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, () => InfiniteImpermanenceActivate(earlierLink: true));

            AddExecutor(ExecutorType.Summon, Changshi, TributeArmyForChangshi);
            AddExecutor(ExecutorType.Repos, MonsterRepos);
            AddExecutor(ExecutorType.SpellSet, SpellSet);
            // Preserve a stranded Mezuki for later costs unless the public
            // attack-position monsters already threaten lethal damage.
            AddExecutor(ExecutorType.MonsterSet, Mezuki, () => !_disconnected && Duel.Player == 0
                && Card.Controller == 0 && Card.Location == Hand && Bot.GetMonsterCount() == 0
                && summonCount > 0 && (_used & Use.Normal) == 0 && Bot.LifePoints > 0
                && Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack())
                    .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints);
        }


        private bool IsHublot(ClientCard card)
        {
            return card != null && card.IsCode(CardId.Hublot);
        }

        private bool IsHublotId(int id)
        {
            return id == CardId.Hublot;
        }

        [System.Diagnostics.Conditional("PUMPKING_DEBUG")]
        private void DebugRoute(string message)
        {
        }

        [System.Diagnostics.Conditional("PUMPKING_DEBUG")]
        private void DebugCards(string label, IEnumerable<ClientCard> cards)
        {
        }

        private void SetStrategicPlan(
            StrategicGoal goal,
            ComboRoute route,
            string reason)
        {
            if (goal != currentStrategicGoal || route != currentComboRoute)
            {
                DebugRoute("PLAN goal=" + goal + " route=" + route
                    + " reason=" + reason);
            }

            currentStrategicGoal = goal;
            currentComboRoute = route;
        }

        private bool HasCorePumpkingEndboard()
        {
            return Bot.HasInMonstersZone(CardId.TheUndyingLegion, faceUp: true)
                && Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true);
        }

        private bool IsLaterTurnRecoveryState()
        {


            return Duel.Player == 0
                && Duel.Turn > 2
                && !HasCorePumpkingEndboard()
                && !HasConfirmedOpenStateBattleLethal()
                && !changshiHandRescueRouteActive
                && !eldlichRouteRank10CommitPending;
        }

        private bool CanBuildSurplusVarudras()
        {
            if (zombieLockedThisTurn || !Bot.HasInExtra(CardId.Varudras))
                return false;
            if (GetRank10Materials().Count != 2)
                return false;


            return eldlichRouteRank10CommitPending
                || eldlichRouteMarySummoned
                || HasCorePumpkingEndboard();
        }

        private bool CanEnableEldlichWithNormalZombie()
        {
            if (Duel.Player != 0 || summonCount <= 0 || zombieLockedThisTurn
                || dominusImpulseHandLock || !HasOpenMainMonsterZone())
            {
                return false;
            }
            if (HasDirectPumpkingLineAvailable())
                return false;
            if (!HasEldlichRouteExtraDeck())
                return false;

            bool fieldAccess = HasFaceupFieldSpell()
                || Bot.HasInHand(CardId.DeltaOfInvitation)
                || Bot.HasInHand(CardId.Terraforming);
            bool eldlichAccess = Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                || Bot.HasInDeck(CardId.EldlichTheGoldenLord);
            return fieldAccess && eldlichAccess;
        }

        private void RecalculateStrategicPlan(string reason)
        {
            ObservePumpkingStarterState();

            if (Duel.Player == 1)
            {
                if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 1)
                {
                    SetStrategicPlan(StrategicGoal.NegateImmediateThreat,
                        currentComboRoute, reason);
                    return;
                }

                if (enemyCommitmentWindow)
                {
                    SetStrategicPlan(StrategicGoal.RemoveImmediateThreat,
                        currentComboRoute, reason);
                    return;
                }

                SetStrategicPlan(StrategicGoal.PreserveEndboard,
                    currentComboRoute, reason);
                return;
            }

            if (ashReplayLineActive)
            {
                SetStrategicPlan(StrategicGoal.CompleteUraraRoute,
                    ComboRoute.UraraRecovery, reason);
                return;
            }


            if (eldlichRouteRank10CommitPending)
            {
                SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
                    ComboRoute.EldlichRank10, reason);
                return;
            }


            if (IsPumpkingComboInProgress())
            {
                int requiredLevel6Bodies = HasSamuelOnField() ? 2 : 3;
                StrategicGoal goal = CountFreeLevel6ForGreatPumpking()
                        < requiredLevel6Bodies
                    ? StrategicGoal.ProduceLevel6Bodies
                    : StrategicGoal.CompleteNormalPumpkingRoute;
                SetStrategicPlan(goal, ComboRoute.NormalPumpking, reason);
                return;
            }

            if (eldlichRouteActive || eldlichRouteMarySummoned)
            {
                SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
                    ComboRoute.EldlichRank10, reason);
                return;
            }

            if (CanBuildSurplusVarudras())
            {
                SetStrategicPlan(StrategicGoal.BuildVarudras,
                    ComboRoute.VarudrasExtension, reason);
                return;
            }

            if (HasCorePumpkingEndboard())
            {
                SetStrategicPlan(StrategicGoal.PreserveEndboard,
                    ComboRoute.PumpkingRecoveryLoop, reason);
                return;
            }

            if (HasDirectPumpkingLineAvailable())
            {
                SetStrategicPlan(StrategicGoal.SecurePumpking,
                    ComboRoute.NormalPumpking, reason);
                return;
            }

            if (CanEnableEldlichWithNormalZombie())
            {
                SetStrategicPlan(StrategicGoal.EnableEldlichWithNormalZombie,
                    ComboRoute.BrickEldlich, reason);
                return;
            }

            SetStrategicPlan(StrategicGoal.None, ComboRoute.None, reason);
        }

        private bool MatchesCard(ClientCard left, ClientCard right)
        {
            if (left == null || right == null)
                return false;
            return left == right
                || (left.Controller == right.Controller
                    && left.Location == right.Location
                    && left.Sequence == right.Sequence
                    && left.Id == right.Id);
        }

        private ClientCard FindMatchingCandidate(
            IEnumerable<ClientCard> cards,
            ClientCard target)
        {
            if (cards == null || target == null)
                return null;
            return cards.FirstOrDefault(c => MatchesCard(c, target));
        }

        private void ClearEnemyCommitment(string reason)
        {
            if (enemyCommitmentWindow)
                DebugRoute("COMMITMENT clear reason=" + reason);
            freshEnemyMonster = null;
            freshEnemyFaceupCard = null;
            enemyCommitmentWindow = false;
            enemyCommitmentTurn = -1;
        }

        private bool IsLiveEnemyFieldCard(ClientCard card)
        {
            return card != null && card.Controller == 1 && card.IsOnField();
        }

        private bool IsLiveEnemyMonster(ClientCard card)
        {
            return IsLiveEnemyFieldCard(card)
                && card.Location == CardLocation.MonsterZone
                && card.IsFaceup();
        }

        private bool IsSamuelReactiveSource(ClientCard source)
        {
            return source != null
                && source.Controller == 1
                && source.Location == CardLocation.MonsterZone
                && source.IsFaceup()
                && !source.IsDisabled()
                && IsOpponentChainWorthNegating(source);
        }

        private bool ShouldPreemptWithSnakehair(ClientCard monster)
        {
            if (!IsLiveEnemyMonster(monster) || !monster.IsAttack()
                || monster.IsShouldNotBeTarget() || monster.IsDisabled())
            {
                return false;
            }

            return monster.IsCode(CardId.EldlichTheMadGoldenLord)
                || IsKnownLiveNegateMonster(monster)
                || monster.IsMonsterShouldBeDisabledBeforeItUseEffect()
                || monster.IsFloodgate()
                || monster.IsMonsterDangerous()
                || monster.IsMonsterInvincible();
        }

        private ClientCard GetMammothPreemptTarget()
        {
            ClientCard fresh = freshEnemyFaceupCard;
            if (CanMammothDestroyTarget(fresh))
            {
                bool continuousProblem = fresh.IsMonster()
                    ? fresh.IsFloodgate() || fresh.IsMonsterDangerous()
                        || fresh.IsMonsterInvincible()
                        || fresh.IsMonsterShouldBeDisabledBeforeItUseEffect()
                    : fresh.HasType(CardType.Field | CardType.Continuous | CardType.Equip)
                        || fresh.IsFloodgate();
                if (continuousProblem)
                    return fresh;
            }

            ClientCard publicThreat = GetEnemyFieldPriority()
                .FirstOrDefault(c => CanMammothDestroyTarget(c)
                    && (c.IsFloodgate()
                        || (c.IsMonster()
                            && (c.IsMonsterDangerous()
                                || c.IsMonsterShouldBeDisabledBeforeItUseEffect()))));
            if (publicThreat != null)
                return publicThreat;


            ClientCard setBackrow = Enemy.GetSpells()
                .Where(c => c != null && c.IsFacedown()
                    && CanMammothDestroyTarget(c))
                .OrderBy(c => c.Sequence)
                .FirstOrDefault();
            if (setBackrow != null)
                return setBackrow;

            return Enemy.GetSpells()
                .Where(CanMammothDestroyTarget)
                .OrderBy(c => c.Sequence)
                .FirstOrDefault();
        }

        private ClientCard GetSamuelPumpkingBridgeTarget(
            IEnumerable<ClientCard> reviveTargets,
            int deckFollowUpId)
        {
            if (reviveTargets == null
                || pumpkingSummonEffectAttempted
                || pumpkingSummonEffectResolved
                || GetOpenMainMonsterZoneCount() < 2
                || !Bot.HasInDeck(deckFollowUpId))
            {
                return null;
            }

            return reviveTargets.FirstOrDefault(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && IsZombie(c)
                && c.IsCanRevive());
        }

        private ClientCard GetMadGoldenControlTarget()
        {
            if (Duel.CurrentChain.Count == 0 || Duel.LastChainPlayer != 1)
                return null;

            ClientCard source = Util.GetLastChainCard();
            if (source == null
                || !source.IsCode(CardId.EldlichTheMadGoldenLord)
                || source.Controller != 1
                || source.Location != CardLocation.MonsterZone)
            {
                return null;
            }


            return Duel.ChainTargets.LastOrDefault(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup());
        }

        private ClientCard GetSamuelEmergencyReviveBeforeControlCandidate(
            IEnumerable<ClientCard> cards)
        {
            if (cards == null)
                return null;

            List<ClientCard> legal = cards
                .Where(c => c != null && IsZombie(c) && c.IsCanRevive())
                .ToList();
            if (legal.Count == 0)
                return null;


            ClientCard pumpking = legal.FirstOrDefault(c =>
                c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking != null)
                return pumpking;

            int[] priority =
            {
                CardId.PumpkingTheGreatGhostKing,
                CardId.OfficiatingReverie,
                CardId.VampireGrace,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.Hublot,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao
            };

            foreach (int id in priority)
            {
                ClientCard target = legal.FirstOrDefault(c => c.IsCode(id));
                if (target != null)
                    return target;
            }

            return legal.OrderByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool IsWorthDisablingWithSamuel(
            ClientCard monster,
            bool isCurrentChainSource)
        {
            if (!IsLiveEnemyMonster(monster) || monster.IsDisabled())
                return false;


            if (isCurrentChainSource)
                return IsOpponentChainWorthNegating(monster);

            return monster.IsCode(CardId.EldlichTheMadGoldenLord)
                || IsKnownLiveNegateMonster(monster)
                || monster.IsMonsterShouldBeDisabledBeforeItUseEffect()
                || monster.IsFloodgate()
                || monster.IsMonsterInvincible();
        }

        private int ScoreSamuelDisableTarget(
            ClientCard monster,
            ClientCard preferredChainSource)
        {
            if (monster == null)
                return int.MinValue;

            int score = 0;
            if (MatchesCard(monster, preferredChainSource))
                score += 10000;
            if (IsKnownLiveNegateMonster(monster))
                score += 5000;
            if (monster.IsMonsterShouldBeDisabledBeforeItUseEffect())
                score += 3600;
            if (monster.IsFloodgate())
                score += 3200;
            if (monster.IsMonsterInvincible())
                score += 2600;
            if (monster.IsCode(CardId.EldlichTheMadGoldenLord))
                score += 2200;
            score += Math.Max(0, monster.Attack);
            return score;
        }

        private ClientCard GetSamuelOptionalDisableTargetForRevive(
            ClientCard reviveTarget,
            ClientCard preferredChainSource)
        {
            if (reviveTarget == null)
                return null;

            int coveredAttack = Math.Max(0, reviveTarget.Attack);
            return Enemy.GetMonsters()
                .Where(c => c != null
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && Math.Max(0, c.Attack) <= coveredAttack
                    && IsWorthDisablingWithSamuel(
                        c,
                        MatchesCard(c, preferredChainSource)))
                .OrderByDescending(c => ScoreSamuelDisableTarget(
                    c, preferredChainSource))
                .FirstOrDefault();
        }

        private ClientCard GetBestSamuelDirectDisableTarget(
            IEnumerable<ClientCard> reviveTargets,
            ClientCard preferredChainSource,
            out ClientCard selectedRevive)
        {
            selectedRevive = null;
            if (reviveTargets == null)
                return null;

            List<ClientCard> orderedTargets = Enemy.GetMonsters()
                .Where(c => c != null
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && IsWorthDisablingWithSamuel(
                        c,
                        MatchesCard(c, preferredChainSource)))
                .OrderByDescending(c => ScoreSamuelDisableTarget(
                    c, preferredChainSource))
                .ToList();

            foreach (ClientCard target in orderedTargets)
            {
                ClientCard revive = GetSamuelOpponentTurnReviveCandidate(
                    reviveTargets, target);
                if (revive == null)
                    continue;

                selectedRevive = revive;
                return target;
            }

            return null;
        }

        private ClientCard GetSamuelSnakehairInteractionTarget(
            ClientCard preferredChainSource)
        {
            bool chainTargetsEnemyGraveMonster = Duel.CurrentChain.Count > 0
                && Duel.LastChainPlayer == 1
                && Duel.ChainTargets.Any(c => c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.Grave
                    && c.IsMonster());

            if (IsLiveEnemyMonster(preferredChainSource)
                && preferredChainSource.IsAttack()
                && !preferredChainSource.IsShouldNotBeTarget()
                && (IsWorthDisablingWithSamuel(preferredChainSource, true)
                    || chainTargetsEnemyGraveMonster))
            {
                return preferredChainSource;
            }

            return Enemy.GetMonsters()
                .Where(c => c != null
                    && c.IsFaceup()
                    && c.IsAttack()
                    && !c.IsDisabled()
                    && !c.IsShouldNotBeTarget()
                    && IsWorthDisablingWithSamuel(c, false))
                .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
                .FirstOrDefault();
        }

        private bool IsWorthSamuelMammothTarget(ClientCard card)
        {
            if (!CanMammothDestroyTarget(card))
                return false;

            if (card.IsMonster())
            {
                return IsKnownLiveNegateMonster(card)
                    || card.IsMonsterShouldBeDisabledBeforeItUseEffect()
                    || card.IsFloodgate()
                    || card.IsMonsterDangerous();
            }

            if (card.IsFacedown() && card.Location == CardLocation.SpellZone)
                return true;

            return card.IsFaceup()
                && (card.IsFloodgate()
                    || card.HasType(
                        CardType.Field | CardType.Continuous | CardType.Equip));
        }

        private ClientCard GetSamuelMammothInteractionTarget(
            ClientCard preferredChainSource)
        {
            if (IsWorthSamuelMammothTarget(preferredChainSource))
                return preferredChainSource;

            if (IsWorthSamuelMammothTarget(freshEnemyFaceupCard))
                return freshEnemyFaceupCard;

            return Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Where(IsWorthSamuelMammothTarget)
                .OrderBy(c => c.IsMonster() && IsKnownLiveNegateMonster(c) ? 0 : 1)
                .ThenBy(c => c.IsMonster()
                    && c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
                .ThenByDescending(c => c.IsMonster() ? c.GetDefensePower() : 0)
                .FirstOrDefault();
        }

        private ClientCard GetSamuelBridgeReviveTarget(
            IEnumerable<ClientCard> reviveTargets,
            int directReviveId,
            int pumpkingDeckFollowUpId)
        {
            if (reviveTargets == null)
                return null;

            if (!activatedThisTurn.Contains(directReviveId))
            {
                ClientCard direct = reviveTargets.FirstOrDefault(c => c != null
                    && c.IsCode(directReviveId)
                    && IsZombie(c)
                    && c.IsCanRevive());
                if (direct != null)
                    return direct;
            }

            return GetSamuelPumpkingBridgeTarget(
                reviveTargets, pumpkingDeckFollowUpId);
        }

        private InterruptPlan BuildSamuelBridgePlan(
            IEnumerable<ClientCard> reviveTargets,
            ClientCard chainSource)
        {
            ClientCard snakehairTarget = GetSamuelSnakehairInteractionTarget(
                chainSource);
            if (snakehairTarget != null)
            {
                ClientCard revive = GetSamuelBridgeReviveTarget(
                    reviveTargets,
                    CardId.StareOfTheSnakeHair,
                    CardId.StareOfTheSnakeHair);
                if (revive != null)
                {
                    return new InterruptPlan
                    {
                        Mode = InterruptMode.SamuelPreemptSnakehair,
                        ChainSource = chainSource,
                        EnemyTarget = snakehairTarget,
                        FollowUpTarget = snakehairTarget,
                        SamuelReviveTarget = revive,
                        SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                            revive, chainSource),
                        Reason = revive.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                            ? "revive Pumpking to fetch Snakehair for a threat Samuel cannot directly cover"
                            : "revive Snakehair to stop a meaningful attack-position threat"
                    };
                }
            }

            ClientCard mammothTarget = GetSamuelMammothInteractionTarget(
                chainSource);
            if (mammothTarget != null
                && !activatedThisTurn.Contains(CardId.GreatMammothOfTheNetherworld))
            {
                ClientCard revive = GetSamuelBridgeReviveTarget(
                    reviveTargets,
                    CardId.GreatMammothOfTheNetherworld,
                    CardId.GreatMammothOfTheNetherworld);
                if (revive != null)
                {
                    return new InterruptPlan
                    {
                        Mode = InterruptMode.SamuelPreemptMammoth,
                        ChainSource = chainSource,
                        EnemyTarget = mammothTarget,
                        FollowUpTarget = mammothTarget,
                        SamuelReviveTarget = revive,
                        SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                            revive, chainSource),
                        Reason = revive.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                            ? "revive Pumpking to fetch Mammoth for a field threat Samuel cannot directly cover"
                            : "revive Mammoth to remove a meaningful field threat"
                    };
                }
            }

            return null;
        }

        private InterruptPlan BuildSamuelOpponentPlan()
        {
            if (Duel.Player != 1
                || IsFriendlyChainInProgress()
                || (Duel.Phase != DuelPhase.Main1
                    && Duel.Phase != DuelPhase.Main2)
                || !HasSamuelOnField()
                || samuelFieldEffectCommittedThisTurn
                || !HasOpenMainMonsterZone())
            {
                return null;
            }

            ClientCard samuel = Bot.GetMonsters().FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.OfficiatorOfDoomSamuel));
            if (samuel == null || samuel.IsDisabled()
                || IsCardEffectNegated(samuel)
                || samuel.OverlayCount <= 0)
            {
                return null;
            }

            List<ClientCard> reviveTargets = Bot.Graveyard
                .Where(c => c != null && c != samuel && IsZombie(c) && c.IsCanRevive())
                .ToList();
            if (reviveTargets.Count == 0)
                return null;

            ClientCard chainSource = Duel.CurrentChain.Count > 0
                && Duel.LastChainPlayer == 1
                    ? Util.GetLastChainCard() : null;

            if (chainSource != null)
            {
                ClientCard madGoldenControlTarget = GetMadGoldenControlTarget();
                if (madGoldenControlTarget != null)
                {
                    ClientCard emergencyRevive =
                        GetSamuelEmergencyReviveBeforeControlCandidate(reviveTargets);
                    if (emergencyRevive != null)
                    {
                        return new InterruptPlan
                        {
                            Mode = InterruptMode.SamuelReactiveReviveBeforeControl,
                            ChainSource = chainSource,
                            EnemyTarget = madGoldenControlTarget,
                            SamuelReviveTarget = emergencyRevive,
                            SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                                emergencyRevive, chainSource),
                            Reason = "Mad Golden targeted our field monster; spend Samuel and revive value before control changes"
                        };
                    }
                }


                if (IsSamuelReactiveSource(chainSource))
                {
                    ClientCard directRevive = GetSamuelOpponentTurnReviveCandidate(
                        reviveTargets, chainSource);
                    if (directRevive != null)
                    {
                        return new InterruptPlan
                        {
                            Mode = InterruptMode.SamuelReactiveNegate,
                            ChainSource = chainSource,
                            EnemyTarget = chainSource,
                            SamuelReviveTarget = directRevive,
                            SamuelDisableTarget = chainSource,
                            Reason = "revive a Zombie whose ATK covers the current monster chain source"
                        };
                    }
                }


                InterruptPlan bridge = BuildSamuelBridgePlan(
                    reviveTargets, chainSource);
                if (bridge != null)
                    return bridge;


                ClientCard otherRevive;
                ClientCard otherTarget = GetBestSamuelDirectDisableTarget(
                    reviveTargets, null, out otherRevive);
                if (otherTarget != null && otherRevive != null)
                {
                    return new InterruptPlan
                    {
                        Mode = InterruptMode.SamuelPreemptNegate,
                        ChainSource = chainSource,
                        EnemyTarget = otherTarget,
                        SamuelReviveTarget = otherRevive,
                        SamuelDisableTarget = otherTarget,
                        Reason = "current source is not coverable; revive value and disable another live field threat"
                    };
                }

                return null;
            }

            if (!enemyCommitmentWindow || enemyCommitmentTurn != Duel.Turn)
                return null;


            ClientCard selectedRevive;
            ClientCard disableTarget = GetBestSamuelDirectDisableTarget(
                reviveTargets, null, out selectedRevive);
            if (disableTarget != null && selectedRevive != null)
            {
                return new InterruptPlan
                {
                    Mode = InterruptMode.SamuelPreemptNegate,
                    EnemyTarget = disableTarget,
                    SamuelReviveTarget = selectedRevive,
                    SamuelDisableTarget = disableTarget,
                    Reason = "revive a sufficient-ATK Zombie and disable the best live field threat"
                };
            }


            return BuildSamuelBridgePlan(reviveTargets, null);
        }

        private void CommitSamuelInterruptPlan(InterruptPlan plan)
        {
            pendingInterruptMode = plan != null ? plan.Mode : InterruptMode.Hold;
            plannedSamuelReviveId = plan != null && plan.SamuelReviveTarget != null
                ? plan.SamuelReviveTarget.Id : 0;
            samuelNegateTarget = plan != null
                ? plan.SamuelDisableTarget : null;


            samuelOpponentNegatePending = plan != null
                && samuelNegateTarget != null
                && samuelNegateTarget.IsMonster()
                && plan.SamuelReviveTarget != null
                && plan.SamuelReviveTarget.Attack
                    >= Math.Max(0, samuelNegateTarget.Attack);

            if (plan != null && plan.Mode == InterruptMode.SamuelPreemptSnakehair)
                pendingSnakehairDisableTarget = plan.FollowUpTarget;
            if (plan != null && plan.Mode == InterruptMode.SamuelPreemptMammoth)
                pendingMammothDestroyTarget = plan.FollowUpTarget;

            samuelReviveSelectionPending = plan != null;
            samuelFieldEffectCommittedThisTurn = plan != null;
            plannedSamuelReviveResolved = false;
            selectedSamuelReviveId = 0;
            if (plan != null)
            {
                SetStrategicPlan(
                    plan.Mode == InterruptMode.SamuelReactiveNegate
                        || plan.Mode == InterruptMode.SamuelPreemptNegate
                        || plan.Mode == InterruptMode.SamuelPreemptSnakehair
                        ? StrategicGoal.NegateImmediateThreat
                        : plan.Mode == InterruptMode.SamuelReactiveReviveBeforeControl
                            ? StrategicGoal.PreserveEndboard
                            : StrategicGoal.RemoveImmediateThreat,
                    currentComboRoute,
                    plan.Reason);
                DebugRoute("INTERRUPT mode=" + plan.Mode
                    + " revive=" + plannedSamuelReviveId
                    + " target=" + (plan.EnemyTarget != null
                        ? plan.EnemyTarget.Id.ToString() : "0")
                    + " reason=" + plan.Reason);
                ClearEnemyCommitment("Samuel plan committed");
            }
        }

        private void ClearSamuelInterruptPlan()
        {
            pendingInterruptMode = InterruptMode.Hold;
            plannedSamuelReviveId = 0;
            plannedSamuelReviveResolved = false;
            samuelReviveSelectionPending = false;
            samuelOwnTurnValueRevivePending = false;
            samuelOpponentNegatePending = false;
            samuelNegateTarget = null;
        }

        private bool CanVarudrasNegateCurrentChain()
        {
            if (Duel.LastChainPlayer != 1 || Duel.CurrentChain.Count == 0)
                return false;
            ClientCard last = Util.GetLastChainCard();
            if (!IsOpponentChainWorthNegating(last))
                return false;
            if (last.IsCode(CardId.UpstartGoblin))
            {
                DebugRoute("HOLD Varudras: do not spend material on Upstart Goblin");
                return false;
            }

            InterruptPlan samuelPlan = BuildSamuelOpponentPlan();
            return samuelPlan == null
                || samuelPlan.Mode != InterruptMode.SamuelReactiveNegate;
        }

        private void RefreshOpponentFaceupBeforeChainSnapshot()
        {
            opponentFaceupBeforeCurrentChain.Clear();
            opponentFaceupBeforeCurrentChain.AddRange(
                Enemy.GetMonsters().Concat(Enemy.GetSpells())
                    .Where(c => c != null && c.IsOnField() && c.IsFaceup()));
        }

        private void TrackOpponentFaceupMonsterAtOpenState(ClientCard card)
        {
            if (card == null || Duel.CurrentChain.Count > 0)
                return;

            opponentFaceupBeforeCurrentChain.RemoveAll(c => MatchesCard(c, card));
            if (card.Controller == 1
                && card.Location == CardLocation.MonsterZone
                && card.IsFaceup())
            {
                opponentFaceupBeforeCurrentChain.Add(card);
            }
        }

        private bool WasAlreadyFaceupBeforeCurrentChain(ClientCard card)
        {
            return card != null
                && opponentFaceupBeforeCurrentChain.Any(c => MatchesCard(c, card));
        }

        private void ClearVarudrasDestroyPlan()
        {
            pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
            pendingVarudrasDestroyTarget = null;
            varudrasNegatedChainSource = null;
            varudrasNegatedSourceWasAlreadyFaceup = false;
        }

        private bool IsLiveVarudrasEnemyTarget(ClientCard card)
        {
            return card != null
                && card.Controller == 1
                && card.IsOnField();
        }

        private ClientCard GetPersistentVarudrasNegatedSource(
            IEnumerable<ClientCard> source = null)
        {
            if (!varudrasNegatedSourceWasAlreadyFaceup
                || varudrasNegatedChainSource == null)
            {
                return null;
            }

            IEnumerable<ClientCard> pool = source
                ?? Enemy.GetMonsters().Concat(Enemy.GetSpells());
            return pool.FirstOrDefault(c => IsLiveVarudrasEnemyTarget(c)
                && MatchesCard(c, varudrasNegatedChainSource));
        }

        private ClientCard FindOtherVarudrasEnemyTarget(
            IEnumerable<ClientCard> source = null)
        {
            List<ClientCard> pool = (source
                    ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
                .Where(IsLiveVarudrasEnemyTarget)
                .Where(c => !MatchesCard(c, varudrasNegatedChainSource))
                .ToList();

            return GetEnemyFieldPriority(pool, false)
                .FirstOrDefault(IsLiveVarudrasEnemyTarget);
        }


        private bool NeedsNonZombieExtraDeckSummon()
        {
            return !zombieLockedThisTurn && !CanAcceptZombieLock();
        }

        private bool HasVampireGraceInRouteState()
        {
            if (Bot.HasInGraveyard(CardId.VampireGrace)
                || Bot.HasInMonstersZone(CardId.VampireGrace, faceUp: true))
            {
                return true;
            }


            return Bot.GetMonsters().Any(xyz => xyz != null
                && xyz.Overlays.Contains(CardId.VampireGrace));
        }

        private bool IsVampireGraceRouteLive()
        {
            return vampireGraceRouteActive && HasVampireGraceInRouteState();
        }

        private bool IsUnlinkedFaceupCall(ClientCard card)
        {
            return card != null
                && card.Controller == 0
                && card.Location == CardLocation.SpellZone
                && card.IsFaceup()
                && card.IsCode(CardId.CallOfTheHaunted)
                && GetCallLinkedMonster(card) == null;
        }

        private ClientCard GetCallLinkedMonster(ClientCard call)
        {
            if (call == null
                || !call.IsCode(CardId.CallOfTheHaunted)
                || call.TargetCards == null)
            {
                return null;
            }


            return Bot.GetMonsters().FirstOrDefault(monster => monster != null
                && monster.Controller == 0
                && monster.Location == CardLocation.MonsterZone
                && call.TargetCards.Any(target => MatchesCard(monster, target)));
        }

        private bool CanCommitFreshSetCallToEldlichRoute()
        {
            return Duel.Player == 0
                && callSetByPumpking
                && !zombieLockedThisTurn
                && !dominusImpulseHandLock
                && HasEldlichRouteExtraDeck()
                && HasEldlichLinkSeedOnField()
                && HasOpenMainMonsterZone()
                && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord);
        }

        private bool IsFreshSetCallForEldlich(ClientCard card)
        {
            return card != null
                && card.Controller == 0
                && card.Location == CardLocation.SpellZone
                && card.IsFacedown()
                && card.IsCode(CardId.CallOfTheHaunted)
                && MatchesCard(card, freshSetCallByPumpkingInstance)
                && CanCommitFreshSetCallToEldlichRoute();
        }

        private bool IsSpentDeltaFieldCost(ClientCard card)
        {
            return card != null
                && card.Controller == 0
                && card.Location == CardLocation.SpellZone
                && card.IsFaceup()
                && card.IsCode(CardId.DeltaOfInvitation)
                && MatchesCard(card, spentDeltaFieldInstance);
        }

        private int GetEldlichGraveFieldCostScore(ClientCard card)
        {
            if (card == null
                || card.Controller != 0
                || card.Location != CardLocation.SpellZone)
            {
                return int.MaxValue;
            }


            if (IsUnlinkedFaceupCall(card))
                return 0;
            if (IsSpentDeltaFieldCost(card) || (card.IsCode(CardId.DeltaOfInvitation)
                && card.IsFaceup() && ((Bot.GetMonsterCount() == 0 && !Enemy.GetFaceupMonsters().Any(IsZombie))
                    || CanBreakSearchLockWithDelta())))
                return 10;
            if (card.IsCode(CardId.FlyingMary))
                return 20;
            if (card.IsFacedown() && card.IsCode(CardId.VortexOfTime))
                return 30;
            if (IsFreshSetCallForEldlich(card))
                return 40;
            // Keep a live interruption unless the visible attackers can end
            // the duel and the Golden Lord is needed to defend an empty board.
            if (card.IsFacedown() && card.IsCode(CardId.InfiniteImpermanence)
                && Duel.Player == 0 && Bot.GetMonsterCount() == 0 && Bot.LifePoints > 0
                && Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints
                && !Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                && !Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, Spell))
                return 50;

            return int.MaxValue;
        }

        private ClientCard GetBestEldlichGraveFieldCost(
            IEnumerable<ClientCard> source = null)
        {
            IEnumerable<ClientCard> pool = source ?? Bot.GetSpells();
            return pool
                .Where(c => GetEldlichGraveFieldCostScore(c) < int.MaxValue)
                .OrderBy(GetEldlichGraveFieldCostScore)
                .ThenBy(c => c.Sequence)
                .FirstOrDefault();
        }

        private bool HasSafeEldlichGraveFieldCost()
        {
            return GetBestEldlichGraveFieldCost() != null;
        }

        private bool PlanVarudrasPostNegateDestroy()
        {
            pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
            pendingVarudrasDestroyTarget = null;


            ClientCard persistentSource = GetPersistentVarudrasNegatedSource();
            if (persistentSource != null)
            {
                pendingVarudrasDestroyMode =
                    VarudrasDestroyMode.PostNegateRemoval;
                pendingVarudrasDestroyTarget = persistentSource;
                DebugRoute("VARUDRAS post-negate plan=source target="
                    + persistentSource.Id
                    + " reason=source was already face-up before Chain");
                return true;
            }


            ClientCard otherEnemyTarget = FindOtherVarudrasEnemyTarget();
            if (otherEnemyTarget != null)
            {
                pendingVarudrasDestroyMode =
                    VarudrasDestroyMode.PostNegateRemoval;
                pendingVarudrasDestroyTarget = otherEnemyTarget;
                DebugRoute("VARUDRAS post-negate plan=other enemy target="
                    + otherEnemyTarget.Id
                    + " reason=negated source will not remain");
                return true;
            }

            DebugRoute("VARUDRAS post-negate destroy=False reason="
                + "negated source will leave and no other enemy field card");
            return false;
        }

        private ClientCard FindBestVarudrasTargetFromPrompt(
            IList<ClientCard> cards)
        {
            if (cards == null)
                return null;

            ClientCard persistentSource =
                GetPersistentVarudrasNegatedSource(cards);
            if (persistentSource != null)
                return persistentSource;

            return FindOtherVarudrasEnemyTarget(cards);
        }

        private IList<ClientCard> SelectVarudrasDestroyTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || cards.Count == 0)
            {
                ClearVarudrasDestroyPlan();
                return null;
            }

            ClientCard planned =
                FindMatchingCandidate(cards, pendingVarudrasDestroyTarget);
            if (IsLiveVarudrasEnemyTarget(planned))
            {
                string targetStage = pendingVarudrasDestroyMode
                    == VarudrasDestroyMode.TriggeredEnemyRemoval
                    ? "triggered" : "post-negate";
                DebugRoute("VARUDRAS " + targetStage + " target="
                    + planned.Id
                    + " mode=" + pendingVarudrasDestroyMode);
                ClearVarudrasDestroyPlan();
                return Util.CheckSelectCount(
                    new List<ClientCard> { planned }, cards, min, max);
            }


            ClientCard recalculated = FindBestVarudrasTargetFromPrompt(cards);
            if (recalculated != null)
            {
                DebugRoute("VARUDRAS recalculated enemy target="
                    + recalculated.Id
                    + " mode=" + pendingVarudrasDestroyMode);
                ClearVarudrasDestroyPlan();
                return Util.CheckSelectCount(
                    new List<ClientCard> { recalculated }, cards, min, max);
            }

            DebugRoute("ERROR Varudras destroy prompt has no enemy target; refuse friendly fallback");
            ClearVarudrasDestroyPlan();
            return null;
        }

        private bool HasSmallPumpkingOnField()
        {
            return Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true);
        }

        private bool IsFriendlyChainInProgress()
        {
            return Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0;
        }

        private bool HasChangshiOnField()
        {
            return Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true);
        }

        private bool HasSamuelOnField()
        {
            return Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true);
        }

        private bool HasGreatPumpkingOnField()
        {
            return Bot.HasInMonstersZone(CardId.PumpkingTheGreatGhostKing, faceUp: true);
        }

        private bool HasSettableCallForPumpking()
        {
            return Bot.HasInDeck(CardId.CallOfTheHaunted)
                || Bot.Graveyard.Any(c => c != null
                    && c.IsCode(CardId.CallOfTheHaunted));
        }

        private bool HasPumpkingDeckSummonTargetInDeck()
        {
            return Bot.HasInDeck(
                CardId.Hublot,
                CardId.GreatMammothOfTheNetherworld,
                CardId.ChangshiTheSpiridao,
                CardId.StareOfTheSnakeHair,
                CardId.OfficiatingReverie,
                CardId.ArmyOfTheHaunted,
                CardId.VampireGrace
            );
        }

        private bool CanUsePumpkingHandEffectNow()
        {
            return Duel.Player == 0
                && HasPumpkingInHand()
                && !pumpkingHandEffectAttempted
                && HasSettableCallForPumpking()
                && HasPumpkingDeckSummonTargetInDeck()
                && HasOpenSpellZone()
                && GetOpenMainMonsterZoneCount() >= 2;
        }

        private bool CanRecoverPumpkingFromHublotNow()
        {


            return Duel.Player == 0
                && !HasPumpkingInHand()
                && !pumpkingHandEffectAttempted
                && HasSettableCallForPumpking()
                && HasPumpkingDeckSummonTargetInDeck()
                && HasOpenSpellZone()
                && GetOpenMainMonsterZoneCount() >= 2;
        }

        private bool HasImmediatePumpkingActionPending()
        {
            if (CanUsePumpkingHandEffectNow())
                return true;


            bool unusedSetCallAvailable = callSetByPumpking
                && Bot.GetSpells().Any(c => c != null
                    && c.IsCode(CardId.CallOfTheHaunted)
                    && c.IsFacedown());
            if (unusedSetCallAvailable
                && HasPumpkingInGrave()
                && !pumpkingSummonEffectAttempted
                && GetOpenMainMonsterZoneCount() >= 2
                && HasPumpkingDeckSummonTargetInDeck())
            {
                return true;
            }

            if (HasSmallPumpkingOnField()
                && !HasChangshiOnField()
                && !pumpkingSummonEffectAttempted
                && HasOpenMainMonsterZone()
                && HasPumpkingDeckSummonTargetInDeck())
            {
                return true;
            }
            if (HasChangshiOnField() && !changshiMillAttempted)
                return true;
            return false;
        }
        private bool CanTakeProductivePumpkingMainDeckStepNow()
        {
            if (Duel.Player != 0)
                return false;


            if (summonCount > 0
                && HasOpenMainMonsterZone()
                && HasHublotInHand())
            {
                return true;
            }

            return HasImmediatePumpkingActionPending();
        }

        private bool CanTakeProductivePumpkingActionNow()
        {
            return CanTakeProductivePumpkingMainDeckStepNow()
                || CanTakeProductivePumpkingExtraDeckStep();
        }

        private bool HasSafeGreatPumpkingBounceTarget()
        {
            if (!HasGreatPumpkingOnField())
                return false;


            if (GetEnemyFieldPriority().Count > 0)
                return true;


            return GetGreatPumpkingOwnUtilityBounceTarget(
                Bot.GetMonsters().Concat(Bot.GetSpells())) != null;
        }

        private ClientCard GetGreatPumpkingOwnUtilityBounceTarget(
            IEnumerable<ClientCard> source)
        {
            if (source == null)
                return null;

            ClientCard ash = source.FirstOrDefault(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()
                && c.IsCode(CardId.AshBlossom));
            if (ash != null)
                return ash;

            ClientCard gravityController = source.FirstOrDefault(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()
                && c.IsCode(CardId.GravityController));
            if (gravityController != null)
                return gravityController;

            List<ClientCard> faceupCalls = source.Where(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.SpellZone
                    && c.IsFaceup()
                    && c.IsCode(CardId.CallOfTheHaunted))
                .ToList();
            if (faceupCalls.Count >= 2 || !ArmyBridge() && !SaveCallForEldlich() && (HasForgotten()
                || Bot.HasInHand(CardId.StareOfTheSnakeHair) && Bot.HasInDeck(CardId.CallOfTheForgotten)))
            {


                return faceupCalls.FirstOrDefault(c => GetCallLinkedMonster(c) == null);
            }

            return null;
        }

        private bool HasFaceupCall()
        {
            return Bot.HasInSpellZone(CardId.CallOfTheHaunted, notDisabled: true, faceUp: true);
        }

        private bool HasAnyCall()
        {
            return Bot.HasInHand(CardId.CallOfTheHaunted)
                || Bot.HasInSpellZone(CardId.CallOfTheHaunted)
                || Bot.HasInGraveyard(CardId.CallOfTheHaunted);
        }

        private bool HasFaceupFieldSpell()
        {
            return Bot.SpellZone[5] != null && Bot.SpellZone[5].IsFaceup();
        }

        private bool HasOpenMainMonsterZone()
        {
            return Bot.MonsterZone.Take(5).Any(c => c == null);
        }

        private int GetOpenMainMonsterZoneCount()
        {
            return Bot.MonsterZone.Take(5).Count(c => c == null);
        }

        private bool HasOpenSpellZone()
        {
            return Bot.GetSpellCountWithoutField() < 5;
        }

        private bool IsZombie(ClientCard card)
        {
            return card != null && card.IsMonster() && card.HasRace(CardRace.Zombie);
        }

        private bool IsLevel6Zombie(ClientCard card)
        {
            return IsZombie(card)
                && card.Level == 6
                && !card.HasType(CardType.Xyz | CardType.Link);
        }

        private bool IsKnownRank6ZombieXyz(ClientCard card)
        {


            return card != null
                && card.IsFaceup()
                && IsZombie(card)
                && card.HasType(CardType.Xyz)
                && card.IsCode(
                    CardId.OfficiatorOfDoomSamuel,
                    CardId.PumpkingTheGreatGhostKing,
                    CardId.DhampirVampireSheridan,
                    CardId.WollowFounderOfTheDrudgeDragons);
        }

        private List<ClientCard> GetUndyingOverlayBases()
        {
            return Bot.GetMonsters()
                .Where(c => IsKnownRank6ZombieXyz(c)
                    && c.OverlayCount >= 1)
                .ToList();
        }

        private bool CanMammothDestroyTarget(ClientCard card)
        {
            if (!IsLiveEnemyFieldCard(card) || card.IsShouldNotBeTarget())
                return false;


            if (card.Location == CardLocation.MonsterZone)
            {
                return card.IsFaceup()
                    && !card.IsMonsterInvincible();
            }

            return card.Location == CardLocation.SpellZone;
        }

        private bool CanUseEarthMonsterEffects()
        {
            return !dominusImpulseHandLock;
        }

        private bool CanUseWindMonsterEffects()
        {
            return !dominusImpulseHandLock;
        }

        private bool CanUseLightMonsterEffects()
        {
            return !dominusImpulseHandLock;
        }

        private bool IsCardEffectNegated(ClientCard card = null)
        {
            return DefaultCheckWhetherCardIsNegated(card ?? Card);
        }

        private bool IsOpponentChainWorthNegating(ClientCard card)
        {
            if (card == null || card.Controller != 1 || card.IsDisabled())
                return false;
            if (currentNegateCardList.Contains(card))
                return false;


            return true;
        }

        private List<ClientCard> GetEnemyFieldPriority(IEnumerable<ClientCard> source = null, bool targetableOnly = true)
        {
            List<ClientCard> pool = (source ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
                .Where(c => c != null && c.Controller == 1 && c.IsOnField())
                .ToList();

            if (targetableOnly)
                pool.RemoveAll(c => c.IsShouldNotBeTarget());

            List<ClientCard> result = new List<ClientCard>();
            ClientCard last = Util.GetLastChainCard();
            if (last != null && pool.Contains(last) && !last.IsDisabled())
                result.Add(last);

            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup() && !c.IsDisabled()
                    && c.IsMonsterShouldBeDisabledBeforeItUseEffect())
                .OrderByDescending(c => c.GetDefensePower()));

            result.AddRange(pool.Where(c => c.IsSpell() || c.IsTrap())
                .Where(c => c.IsFaceup() && c.HasType(CardType.Field | CardType.Continuous | CardType.Equip)));

            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
                .OrderByDescending(c => c.GetDefensePower()));
            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap()) && c.IsFacedown()));
            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
            result.AddRange(pool);

            return result.Distinct().ToList();
        }

        private List<ClientCard> GetGreatPumpkingEnemyBouncePriority(
            IEnumerable<ClientCard> source = null)
        {
            List<ClientCard> pool = (source
                    ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
                .Where(c => c != null
                    && c.Controller == 1
                    && c.IsOnField()
                    && !c.IsShouldNotBeTarget())
                .ToList();

            List<ClientCard> result = new List<ClientCard>();


            result.AddRange(pool.Where(c => c.IsMonster()
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && (IsKnownLiveNegateMonster(c)
                        || c.IsFloodgate()
                        || c.IsMonsterDangerous()
                        || c.IsMonsterInvincible()
                        || c.IsMonsterShouldBeDisabledBeforeItUseEffect()))
                .OrderByDescending(c => IsKnownLiveNegateMonster(c))
                .ThenByDescending(c => c.IsFloodgate())
                .ThenByDescending(c => c.GetDefensePower()));


            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
                && c.IsFaceup()
                && c.IsFloodgate()));


            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
                && c.IsFacedown()));


            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
                .OrderByDescending(c => c.GetDefensePower()));
            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
                && c.IsFaceup()));
            result.AddRange(pool);

            return result.Distinct().ToList();
        }

        private bool IsKnownLiveNegateMonster(ClientCard card)
        {
            return card != null
                && card.Controller == 1
                && card.Location == CardLocation.MonsterZone
                && card.IsFaceup()
                && !card.IsDisabled()
                && card.IsCode(
                    CardId.Varudras,
                    CardId.EvolzarLars,
                    CardId.OfficiatorOfDoomSamuel,
                    CardId.DoomkingBalerdroch,
                    CardId.CrystalWingSynchroDragon);
        }

        private List<ClientCard> GetEldlichHandTargetPriority(
            IEnumerable<ClientCard> source)
        {
            List<ClientCard> pool = (source ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
                .Where(c => c != null
                    && c.Controller == 1
                    && c.IsOnField()
                    && !c.IsShouldNotBeTarget())
                .ToList();

            List<ClientCard> result = new List<ClientCard>();
            ClientCard last = Util.GetLastChainCard();
            if (last != null && pool.Contains(last) && last.IsMonster()
                && last.IsFaceup() && !last.IsDisabled())
            {
                result.Add(last);
            }


            result.AddRange(pool.Where(IsKnownLiveNegateMonster)
                .OrderByDescending(c => c.GetDefensePower()));
            result.AddRange(pool.Where(c => c.IsMonster()
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && (c.IsMonsterShouldBeDisabledBeforeItUseEffect()
                        || c.IsFloodgate()
                        || c.IsMonsterDangerous()
                        || c.IsMonsterInvincible()))
                .OrderByDescending(c => c.GetDefensePower()));

            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
                && c.IsFaceup()
                && (c.IsFloodgate()
                    || c.HasType(CardType.Field | CardType.Continuous | CardType.Equip))));
            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
                .OrderByDescending(c => c.GetDefensePower()));
            result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap()) && c.IsFacedown()));
            result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
            result.AddRange(pool);

            return result.Distinct().ToList();
        }

        private IList<ClientCard> SelectEldlichHandFieldTarget(
            IList<ClientCard> cards, int min, int max)
        {
            if (cards == null || min <= 0)
                return null;

            List<ClientCard> result = GetEldlichHandTargetPriority(cards)
                .Where(cards.Contains)
                .ToList();
            if (result.Count < min)
                return null;

            int take = Math.Min(min, Math.Min(max, result.Count));
            return result.Take(take).ToList();
        }

        private List<ClientCard> GetEnemyGravePriority(IEnumerable<ClientCard> source = null)
        {
            List<ClientCard> pool = (source ?? Enemy.Graveyard)
                .Where(c => c != null && c.Controller == 1 && c.Location == CardLocation.Grave)
                .ToList();

            ClientCard chainTarget = Duel.ChainTargets.LastOrDefault(c => c != null && pool.Contains(c));
            List<ClientCard> result = new List<ClientCard>();
            if (chainTarget != null)
                result.Add(chainTarget);

            result.AddRange(pool.Where(c => c.IsMonster() && c.HasType(CardType.Effect))
                .OrderByDescending(c => c.Attack));
            result.AddRange(pool.Where(c => c.IsSpell() || c.IsTrap()));
            result.AddRange(pool);
            return result.Distinct().ToList();
        }

        private IList<ClientCard> SelectByIdPriority(
            IList<ClientCard> cards,
            int min,
            int max,
            params int[] ids)
        {
            List<ClientCard> result = new List<ClientCard>();
            foreach (int id in ids)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsCode(id));
                if (target != null && !result.Contains(target))
                    result.Add(target);
                if (result.Count >= max)
                    break;
            }
            return Util.CheckSelectCount(result, cards, min, max);
        }

        private IList<ClientCard> SelectHublotXyzTarget(
            IList<ClientCard> cards,
            int min,
            int max,
            params int[] ids)
        {
            IList<ClientCard> selected = SelectByIdPriority(cards, min, max, ids);
            ClientCard target = selected != null ? selected.FirstOrDefault() : null;
            selectedHublotXyzId = target != null ? target.Id : 0;
            return selected;
        }

        private IList<ClientCard> SelectEnemyField(
            IList<ClientCard> cards,
            int min,
            int max,
            bool targetableOnly = true)
        {
            List<ClientCard> result = GetEnemyFieldPriority(cards, targetableOnly)
                .Where(cards.Contains)
                .Take(max)
                .ToList();
            return Util.CheckSelectCount(result, cards, min, max);
        }

        private IList<ClientCard> SelectEnemyGrave(IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> result = GetEnemyGravePriority(cards)
                .Where(cards.Contains)
                .Take(max)
                .ToList();
            return Util.CheckSelectCount(result, cards, min, max);
        }



        private bool HasPumpkingInHand()
        {
            return Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts);
        }

        private bool HasPumpkingInGrave()
        {
            return Bot.HasInGraveyard(CardId.PumpkingTheKingOfGraveGhosts);
        }

        private bool HasPumpkingAccessible()
        {
            return HasPumpkingInHand() || HasPumpkingInGrave()
                || Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true);
        }

        private bool HasHublotOnField()
        {
            return Bot.GetMonsters().Any(c => IsHublot(c) && c.IsFaceup());
        }

        private bool HasHublotInHand()
        {


            return Bot.Hand.Any(IsHublot);
        }

        private int GetEctoplasmicSearchTargetId()
        {


            if (!HasPumpkingInHand() && !HasDeltaAccess() && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts)
                && Bot.HasInGraveyard(CardId.StareOfTheSnakeHair))
                return CardId.PumpkingTheKingOfGraveGhosts;

            if (!HasHublotInHand())
            {
                if (Bot.HasInDeck(CardId.Hublot))
                    return CardId.Hublot;

                if (!HasPumpkingInHand()
                    && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts))
                {
                    return CardId.PumpkingTheKingOfGraveGhosts;
                }

                return 0;
            }

            if (!HasPumpkingInHand()
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts))
            {
                return CardId.PumpkingTheKingOfGraveGhosts;
            }

            return 0;
        }

        private bool CanPlanVampireSuckerBridge()
        {
            if (Duel.Player != 0 || Duel.Turn <= 1
                || !Bot.HasInExtra(CardId.VampireSucker)
                || !Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
            {
                return false;
            }


            if (Bot.HasInMonstersZone(CardId.FallenAngelOfTheGoldenLand, faceUp: true))
                return false;

            return Bot.Hand.Any(c => c.IsSpell() || c.IsTrap())
                || Bot.GetSpells().Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool IsSpentZombieXyz(ClientCard card)
        {
            return card != null && card.IsFaceup() && IsZombie(card)
                && card.HasType(CardType.Xyz)
                && card.OverlayCount == 0;
        }

        private bool IsExpendableZombieLinkMaterial(ClientCard card)
        {
            return IsDeltaToken(card) || IsSpentZombieXyz(card);
        }

        private bool IsInExtraMonsterZone(ClientCard card)
        {
            return card != null && card.Location == CardLocation.MonsterZone
                && card.Sequence >= 5;
        }

        private bool IsVampireSuckerCandidateMaterial(ClientCard card)
        {
            return card != null && card.IsFaceup() && IsZombie(card)
                && !card.HasType(CardType.Link);
        }

        private ClientCard GetNonLinkEmzOccupant()
        {
            return Bot.GetMonsters().FirstOrDefault(c => c != null
                && c.IsFaceup() && IsInExtraMonsterZone(c)
                && !c.HasType(CardType.Link));
        }

        private ClientCard GetMandatoryVampireSuckerEmzMaterial()
        {


            bool existingLink = Bot.GetMonsters().Any(c => c != null
                && c.IsFaceup() && c.HasType(CardType.Link));
            if (existingLink)
                return null;

            ClientCard occupant = GetNonLinkEmzOccupant();
            return IsVampireSuckerCandidateMaterial(occupant) ? occupant : null;
        }

        private bool HasUnusableVampireSuckerEmzBlocker()
        {
            bool existingLink = Bot.GetMonsters().Any(c => c != null
                && c.IsFaceup() && c.HasType(CardType.Link));
            if (existingLink)
                return false;

            ClientCard occupant = GetNonLinkEmzOccupant();
            return occupant != null && !IsVampireSuckerCandidateMaterial(occupant);
        }

        private int GetVampireSuckerMaterialLoss(ClientCard card)
        {
            if (card == null)
                return 9999;
            if (IsDeltaToken(card))
                return 0;

            if (card.HasType(CardType.Xyz))
            {
                int overlays = card.OverlayCount;
                if (overlays == 0)
                    return 2;


                int baseLoss;
                if (card.IsCode(CardId.TheUndyingLegion))
                    baseLoss = 260;
                else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
                    baseLoss = 220;
                else if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
                    baseLoss = 210;
                else if (card.IsCode(CardId.DhampirVampireSheridan))
                    baseLoss = GetEnemyFieldPriority().Count > 0 ? 210 : 170;
                else if (card.IsCode(CardId.WollowFounderOfTheDrudgeDragons))
                    baseLoss = 140 + Enemy.Graveyard.Count * 10;
                else
                    baseLoss = 170;

                return baseLoss + overlays * 45;
            }


            return 45 + GetZombieLinkMaterialValue(card) * 4;
        }

        private int GetVampireSuckerBridgeValue(ClientCard mandatoryEmz)
        {


            int value = 150;
            if (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
                value += 45;
            if (GetOpenMainMonsterZoneCount() <= 1)
                value += 35;
            if (mandatoryEmz != null && IsSpentZombieXyz(mandatoryEmz))
                value += 35;
            return value;
        }

        private List<ClientCard> GetVampireSuckerMaterialPlan()
        {
            if (HasUnusableVampireSuckerEmzBlocker())
            {
                DebugRoute("HOLD Sucker: non-Zombie/non-material monster blocks the EMZ");
                return new List<ClientCard>();
            }

            List<ClientCard> candidates = Bot.GetMonsters()
                .Where(IsVampireSuckerCandidateMaterial)
                .OrderBy(GetVampireSuckerMaterialLoss)
                .ThenBy(GetZombieLinkMaterialValue)
                .ThenBy(c => c.Attack)
                .ToList();
            if (candidates.Count < 2)
                return new List<ClientCard>();

            ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
            List<ClientCard> plan = new List<ClientCard>();
            if (mandatoryEmz != null)
            {
                plan.Add(mandatoryEmz);
                ClientCard partner = candidates.FirstOrDefault(c => c != mandatoryEmz);
                if (partner == null)
                    return new List<ClientCard>();
                plan.Add(partner);
            }
            else
            {
                plan.AddRange(candidates.Take(2));
            }

            int loss = plan.Sum(GetVampireSuckerMaterialLoss);
            int bridgeValue = GetVampireSuckerBridgeValue(mandatoryEmz);
            string planLog = "SUCKER material plan="
                + string.Join(",", plan.Select(c => c.Id + "#" + c.Sequence
                    + "(mat=" + c.OverlayCount + ")").ToArray())
                + " loss=" + loss + " value=" + bridgeValue
                + " mandatoryEmz=" + (mandatoryEmz == null ? 0 : mandatoryEmz.Id);
            if (planLog != lastSuckerMaterialPlanLog)
            {
                DebugRoute(planLog);
                lastSuckerMaterialPlanLog = planLog;
            }

            return loss <= bridgeValue ? plan : new List<ClientCard>();
        }

        private ClientCard GetVampireSuckerTokenPartner()
        {
            if (HasUnusableVampireSuckerEmzBlocker())
                return null;

            List<ClientCard> candidates = Bot.GetMonsters()
                .Where(IsVampireSuckerCandidateMaterial)
                .OrderBy(GetVampireSuckerMaterialLoss)
                .ThenBy(GetZombieLinkMaterialValue)
                .ThenBy(c => c.Attack)
                .ToList();
            if (candidates.Count == 0)
                return null;

            ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
            return mandatoryEmz ?? candidates.First();
        }

        private bool IsVampireSuckerTokenPlanWorthwhile(out int tokenLoss)
        {
            tokenLoss = int.MaxValue;
            ClientCard partner = GetVampireSuckerTokenPartner();
            if (partner == null)
                return false;

            ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
            tokenLoss = GetVampireSuckerMaterialLoss(partner);
            int bridgeValue = GetVampireSuckerBridgeValue(mandatoryEmz);
            DebugRoute("SUCKER token plan partner=" + partner.Id + "#" + partner.Sequence
                + " mat=" + partner.OverlayCount
                + " loss=" + tokenLoss + " value=" + bridgeValue
                + " mandatoryEmz=" + (mandatoryEmz == null ? 0 : mandatoryEmz.Id));
            return tokenLoss <= bridgeValue;
        }

        private bool HasFaceupFallenAngel()
        {
            return Bot.HasInMonstersZone(CardId.FallenAngelOfTheGoldenLand, faceUp: true);
        }

        private bool HasDedicatedFlyingMaryRank10ExtraDeck()
        {
            return Bot.HasInExtra(CardId.FlyingMary)
                && Bot.HasInExtra(CardId.Varudras);
        }

        private bool HasRecoverableEldlichForFlyingMary()
        {
            return Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                || Bot.Banished.Any(c => c != null
                    && c.IsCode(CardId.EldlichTheGoldenLord));
        }

        private int GetFlyingMaryPartnerLoss(ClientCard card)
        {
            if (card == null)
                return 9999;
            if (IsDeltaToken(card))
                return 0;
            if (IsSpentZombieXyz(card))
                return 5;
            if (card.HasType(CardType.Xyz))
                return GetVampireSuckerMaterialLoss(card);


            if (card.Level < 5)
                return 35;
            if (card.IsCode(CardId.Hublot))
                return 95;
            if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
                return 150;
            return 110 + GetZombieLinkMaterialValue(card) * 2;
        }

        private bool ShouldCreateDeltaTokenForFlyingMaryRank10()
        {
            if (!HasDedicatedFlyingMaryRank10ExtraDeck()
                || Bot.GetMonsters().Any(IsDeltaToken))
            {
                return false;
            }

            bool routeAvailable = eldlichRouteActive
                || eldlichRouteMarySummoned
                || currentComboRoute == ComboRoute.EldlichRank10
                || currentComboRoute == ComboRoute.BrickEldlich;
            if (!routeAvailable)
                return false;

            bool fallenAlreadyPresent = HasFaceupFallenAngel();
            if (!fallenAlreadyPresent
                && !Bot.HasInExtra(CardId.FallenAngelOfTheGoldenLand))
            {
                return false;
            }

            bool eldlichOnField = Bot.HasInMonstersZone(
                CardId.EldlichTheGoldenLord, faceUp: true);
            bool eldlichReady = HasRecoverableEldlichForFlyingMary()
                || eldlichOnField;
            if (!eldlichReady)
                return false;


            int requiredOpenZones = (fallenAlreadyPresent || eldlichOnField) ? 1 : 2;
            if (GetOpenMainMonsterZoneCount() < requiredOpenZones)
                return false;

            List<ClientCard> partners = Bot.GetMonsters()
                .Where(c => c != null
                    && c.IsFaceup()
                    && !c.IsCode(CardId.EldlichTheGoldenLord)
                    && !c.IsCode(CardId.FallenAngelOfTheGoldenLand)
                    && IsAllowedZombieLinkMaterial(c))
                .OrderBy(GetFlyingMaryPartnerLoss)
                .ThenBy(GetZombieLinkMaterialValue)
                .ToList();

            if (partners.Count == 0)
            {
                DebugRoute("Delta Token value: supplies missing Flying Mary partner");
                return true;
            }

            ClientCard cheapest = partners[0];
            int loss = GetFlyingMaryPartnerLoss(cheapest);
            if (loss >= 80)
            {
                DebugRoute("Delta Token value: preserve Flying Mary partner="
                    + cheapest.Id + " loss=" + loss);
                return true;
            }

            DebugRoute("HOLD Delta Token: cheap Flying Mary partner already exists id="
                + cheapest.Id + " loss=" + loss);
            return false;
        }

        private bool CanAssemblePersistentFlyingMaryRoute()
        {
            if (Bot.HasInMonstersZone(CardId.FlyingMary, faceUp: true))
                return HasRecoverableEldlichForFlyingMary();
            if (!HasFaceupFallenAngel()
                || !HasRecoverableEldlichForFlyingMary()
                || !Bot.HasInExtra(CardId.FlyingMary))
            {
                return false;
            }

            List<ClientCard> materials = GetFlyingMaryEldlichMaterials();
            if (materials.Count == 2)
                return HasFlyingMaryRank10FollowupZoneCapacity(materials);


            return Bot.HasInSpellZone(CardId.DeltaOfInvitation, faceUp: true)
                && HasOpenMainMonsterZone();
        }

        private void RestorePersistentEldlichRouteState()
        {
            bool rank10AlreadyMade = Bot.HasInMonstersZone(CardId.Varudras, faceUp: true);
            if (rank10AlreadyMade)
                return;

            bool maryOnField = Bot.HasInMonstersZone(CardId.FlyingMary, faceUp: true);
            bool fallenOnField = HasFaceupFallenAngel();
            bool eldlichRecoverable = HasRecoverableEldlichForFlyingMary();

            if (maryOnField && eldlichRecoverable)
            {
                eldlichRouteActive = true;
                eldlichRouteMarySummoned = true;
                eldlichRouteRank10CommitPending = true;
                DebugRoute("RESTORE Flying Mary Rank 10 commit from persistent board");
                return;
            }

            if (fallenOnField && eldlichRecoverable
                && Bot.HasInExtra(CardId.FlyingMary)
                && CanAssemblePersistentFlyingMaryRoute())
            {
                eldlichRouteActive = true;
                eldlichRouteRank10CommitPending = true;
                DebugRoute("RESTORE Fallen Angel -> Flying Mary Rank 10 commit");
            }
        }

        private bool ShouldCreateDeltaTokenNow()
        {
            if (Duel.Player != 0 || !HasOpenMainMonsterZone())
                return false;


            if (HasImmediatePumpkingActionPending()
                || IsPumpkingComboInProgress()
                || currentComboRoute == ComboRoute.NormalPumpking
                || currentComboRoute == ComboRoute.UraraRecovery
                || currentStrategicGoal == StrategicGoal.SecurePumpking
                || currentStrategicGoal == StrategicGoal.ProduceLevel6Bodies
                || currentStrategicGoal == StrategicGoal.CompleteNormalPumpkingRoute
                || currentStrategicGoal == StrategicGoal.CompleteUraraRoute)
            {
                return false;
            }

            bool eldlichLinkRoute = currentComboRoute == ComboRoute.EldlichRank10
                || currentComboRoute == ComboRoute.BrickEldlich
                || eldlichRouteActive;
            if (!eldlichLinkRoute || Bot.GetMonsters().Any(IsDeltaToken))
                return false;


            if (ShouldCreateDeltaTokenForFlyingMaryRank10())
                return true;

            if (!CanPlanVampireSuckerBridge())
                return false;

            int tokenLoss;
            if (!IsVampireSuckerTokenPlanWorthwhile(out tokenLoss))
            {
                DebugRoute("HOLD Delta Token: mandatory EMZ/live material costs more than Sucker draw");
                return false;
            }

            List<ClientCard> noTokenPlan = GetVampireSuckerMaterialPlan();
            if (noTokenPlan.Count < 2)
            {
                DebugRoute("Delta Token value: creates the only profitable legal Sucker pair");
                return true;
            }

            int noTokenLoss = noTokenPlan.Sum(GetVampireSuckerMaterialLoss);


            if (tokenLoss + 30 < noTokenLoss)
            {
                DebugRoute("Delta Token value: lowers Sucker material loss from "
                    + noTokenLoss + " to " + tokenLoss);
                return true;
            }

            DebugRoute("HOLD Delta Token: existing Sucker pair is already efficient");
            return false;
        }

        private bool ShouldPreferVampireSuckerOverFlyingMary()
        {
            if (!Bot.HasInExtra(CardId.VampireSucker))
                return false;

            if (eldlichRouteRank10CommitPending
                || eldlichRouteMarySummoned
                || (eldlichRouteActive && HasFaceupFallenAngel()))
            {
                return false;
            }

            List<ClientCard> plan = GetVampireSuckerMaterialPlan();
            if (!CanPlanVampireSuckerBridge() || plan.Count != 2)
                return false;


            bool surplusDrawBridge = HasCorePumpkingEndboard()
                && plan.All(c => IsDeltaToken(c) || IsSpentZombieXyz(c))
                && plan.Sum(GetVampireSuckerMaterialLoss) <= 10;


            bool recoveryDrawBridge = IsLaterTurnRecoveryState()
                && GetFlyingMaryPumpkingResetMaterials().Count == 2
                && plan.Sum(GetVampireSuckerMaterialLoss) <= 400;

            return surplusDrawBridge || recoveryDrawBridge;
        }

        private bool ShouldFlyingMaryRevivePumpkingForComeback()
        {


            if (Duel.Player != 0 || Duel.Turn <= 2
                || pumpkingSummonEffectAttempted
                || pumpkingSummonEffectResolved)
            {
                return false;
            }

            return Bot.Graveyard.Any(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                    && IsZombie(c)
                    && c.Level >= 5
                    && c.IsCanRevive())
                || Bot.Banished.Any(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                    && IsZombie(c)
                    && c.Level >= 5);
        }

        private bool CanSnakehairReachPumpkingBeforeHublot()
        {


            bool ectoplasmicHasStarterTarget =
                (!HasHublotInHand() && Bot.HasInDeck(CardId.Hublot))
                || (HasHublotInHand() && !HasPumpkingInHand()
                    && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts));

            return Bot.GetMonsterCount() == 0
                && !ectoplasmicSearchUsed
                && !Bot.HasInHand(CardId.EctoplasmicFortification)
                && Bot.HasInHand(CardId.StareOfTheSnakeHair)
                && Bot.HasInDeck(CardId.EctoplasmicFortification)
                && ectoplasmicHasStarterTarget
                && DefaultCheckWhetherBotCanSearch();
        }

        private bool CanEctoplasmicReachPumpkingBeforeHublot()
        {
            return !ectoplasmicSearchUsed
                && !HasPumpkingInHand()
                && Bot.GetMonsterCount() == 0
                && Bot.HasInHand(CardId.EctoplasmicFortification)
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts)
                && DefaultCheckWhetherBotCanSearch();
        }

        private bool ShouldDelayHublotForPumpkingSearch()
        {
            return CanSnakehairReachPumpkingBeforeHublot()
                || CanEctoplasmicReachPumpkingBeforeHublot();
        }

        private bool HasUsefulEldlichCost()
        {
            return Bot.Hand.Any(c => c != null && (c.IsSpell() || c.IsTrap()))
                || Bot.GetSpells().Any(c => c != null);
        }

        private bool HasSeriousEnemyProblem()
        {
            return Enemy.GetMonsters().Any(c => c != null && c.IsFaceup()
                    && (c.IsFloodgate() || c.IsMonsterDangerous() || c.IsMonsterInvincible()))
                || Enemy.GetSpells().Any(c => c != null && c.IsFaceup() && c.IsFloodgate());
        }

        private bool ShouldRecoverEldlichFromHublot()
        {
            return HasSeriousEnemyProblem() && HasUsefulEldlichCost() && CanUseLightMonsterEffects();
        }

        private bool CanPayVampireGraceCost()
        {
            return Bot.LifePoints > 2000;
        }

        private bool HasVampireGraceRank6Payoff()
        {
            return Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                || Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                || Bot.HasInExtra(CardId.DhampirVampireSheridan)
                || Bot.HasInExtra(CardId.EvolzarLars)
                || Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons);
        }

        private bool CanPrimeVampireGraceFromHublot(IList<ClientCard> cards)
        {
            return Duel.Player == 0
                && !changshiHandRescueRouteActive
                && CanPayVampireGraceCost()
                && HasVampireGraceRank6Payoff()
                && HasPumpkingInHand()
                && !pumpkingHandEffectAttempted
                && HasSettableCallForPumpking()
                && HasOpenSpellZone()
                && GetOpenMainMonsterZoneCount() >= 3
                && Bot.HasInDeck(CardId.EldlichTheGoldenLord)
                && cards != null
                && cards.Any(c => c != null && c.IsCode(CardId.VampireGrace));
        }

        private bool CanPrimeVampireGraceFromChangshi()
        {
            if (Duel.Player != 0
                || !CanPayVampireGraceCost()
                || !HasVampireGraceRank6Payoff()
                || GetOpenMainMonsterZoneCount() < 2
                || Bot.HasInGraveyard(CardId.VampireGrace)
                || Bot.HasInMonstersZone(CardId.VampireGrace, faceUp: true))
            {
                return false;
            }

            bool armyTrigger = HasFaceupCall()
                && !armySpecialSummonEffectCommittedThisTurn
                && (Bot.HasInHand(CardId.ArmyOfTheHaunted)
                    || Bot.Graveyard.Any(c => c != null
                        && c.IsCode(CardId.ArmyOfTheHaunted)
                        && c.IsCanRevive()));
            bool reverieTrigger = Bot.HasInHand(CardId.OfficiatingReverie)
                && Bot.Hand.Count > 1;
            return armyTrigger || reverieTrigger;
        }

        private bool CanDiscardVampireGraceForReverie()
        {
            return Duel.Player == 0
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && CanPayVampireGraceCost()
                && HasVampireGraceRank6Payoff()
                && GetOpenMainMonsterZoneCount() >= 2;
        }

        private bool CanStartChangshiHandRescueRoute(IList<ClientCard> cards)
        {
            if (Duel.Player != 0 || changshiHandRescueRouteActive
                || !Bot.HasInHand(CardId.ChangshiTheSpiridao)
                || Bot.HasInHand(CardId.OfficiatingReverie))
            {
                return false;
            }


            bool hublotAccessible = HasHublotInHand()
                || Bot.HasInMonstersZone(CardId.Hublot, faceUp: true)
                || Bot.HasInDeck(CardId.Hublot)
                || (cards != null && cards.Any(c => c != null && IsHublot(c)));
            bool reverieAvailable = Bot.HasInDeck(CardId.OfficiatingReverie)
                || (cards != null && cards.Any(c => c != null
                    && c.Location == CardLocation.Deck
                    && c.IsCode(CardId.OfficiatingReverie)));
            bool pumpkingAvailable = HasPumpkingAccessible()
                || Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts);
            bool callAvailable = HasAnyCall() || HasSettableCallForPumpking();

            return hublotAccessible
                && reverieAvailable
                && pumpkingAvailable
                && callAvailable
                && Bot.HasInDeck(CardId.ArmyOfTheHaunted)
                && Bot.HasInDeck(CardId.EldlichTheGoldenLord)
                && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                && Bot.HasInExtra(CardId.TheUndyingLegion)
                && HasEldlichRouteExtraDeck();
        }

        private bool CanContinueChangshiHandRescueBeforeUndying()
        {
            if (!changshiHandRescueRouteActive
                || changshiHandRescueEldlichLoaded
                || Duel.Player != 0)
            {
                return false;
            }

            if (HasChangshiOnField()
                && !changshiMillAttempted
                && Bot.HasInDeck(CardId.EldlichTheGoldenLord))
            {
                return true;
            }

            ClientCard samuel = Bot.GetMonsters().FirstOrDefault(c => c != null
                && c.IsCode(CardId.OfficiatorOfDoomSamuel)
                && c.IsFaceup());
            if (samuel != null
                && samuel.OverlayCount > 0
                && !samuelFieldEffectCommittedThisTurn
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
            {
                return true;
            }

            if (HasGreatPumpkingOnField())
            {
                if (CanUsePumpkingHandEffectNow()
                    || HasImmediatePumpkingActionPending())
                {
                    return true;
                }

                List<ClientCard> materials = GetSamuelMaterials();
                if (!HasSamuelOnField()
                    && materials.Count == 2
                    && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
                {
                    return true;
                }
            }

            bool hublotAndReverieReady = Bot.GetMonsters().Any(c => c != null
                    && c.IsFaceup() && IsHublot(c))
                && Bot.HasInMonstersZone(CardId.OfficiatingReverie, faceUp: true);
            if (!HasGreatPumpkingOnField() && hublotAndReverieReady)
                return true;

            return Bot.HasInHand(CardId.OfficiatingReverie)
                && Bot.HasInHand(CardId.ChangshiTheSpiridao);
        }

        private int GetHublotSendTargetId(IList<ClientCard> cards)
        {
            if (changshiHandRescueRouteActive
                && Bot.HasInHand(CardId.ChangshiTheSpiridao)
                && cards.Any(c => c != null
                    && c.IsCode(CardId.OfficiatingReverie)))
            {
                DebugRoute("Hublot rescue send: Reverie for Changshi discard");
                return CardId.OfficiatingReverie;
            }

            if (CanStartChangshiHandRescueRoute(cards))
            {
                changshiHandRescueRouteActive = true;
                changshiHandRescueEldlichLoaded = false;
                DebugRoute("START Changshi-hand rescue: Hublot send/recover Reverie");
                return CardId.OfficiatingReverie;
            }

            if (CanPrimeVampireGraceFromHublot(cards))
            {
                vampireGraceRouteActive = true;
                DebugRoute("START Vampire Grace route: Hublot loads Grace before Pumpking/Changshi");
                return CardId.VampireGrace;
            }

            bool pumpkingReady = HasPumpkingInHand() || HasPumpkingInGrave()
                || pumpkingSearchSucceeded;

            if (!pumpkingReady)
            {
                ClientCard pumpking = cards.FirstOrDefault(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                if (pumpking != null)
                    return CardId.PumpkingTheKingOfGraveGhosts;
            }

            if (!Bot.HasInGraveyard(CardId.OfficiatingReverie)
                && cards.Any(c => c.IsCode(CardId.OfficiatingReverie)))
            {
                return CardId.OfficiatingReverie;
            }

            if (!Bot.HasInGraveyard(CardId.ArmyOfTheHaunted)
                && cards.Any(c => c.IsCode(CardId.ArmyOfTheHaunted)))
            {
                return CardId.ArmyOfTheHaunted;
            }


            if (!HasFaceupFieldSpell()
                && !Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                && cards.Any(c => c.IsCode(CardId.EldlichTheGoldenLord)))
            {
                return CardId.EldlichTheGoldenLord;
            }

            if (HasFaceupFieldSpell()
                && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
                && cards.Any(c => c.IsCode(CardId.DoomkingBalerdroch)))
            {
                return CardId.DoomkingBalerdroch;
            }

            if (cards.Any(c => c.IsCode(CardId.Mezuki)))
                return CardId.Mezuki;
            if (cards.Any(c => c.IsCode(CardId.ChangshiTheSpiridao)))
                return CardId.ChangshiTheSpiridao;
            if (cards.Any(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
                return CardId.PumpkingTheKingOfGraveGhosts;

            return cards.FirstOrDefault()?.Id ?? 0;
        }

        private bool CanAcceptZombieLock()
        {
            if (zombieLockedThisTurn)
                return true;


            if (Bot.HasInExtra(CardId.Varudras)
                && Bot.GetMonsters().Count(c => c.IsFaceup() && c.Level == 10
                    && !c.HasType(CardType.Xyz | CardType.Link)) >= 2)
            {
                return false;
            }

            return true;
        }
        private static readonly int[] ChangshiKnownDeckTargets =
        {
            CardId.VampireGrace,
            CardId.AshBlossom,
            CardId.Mezuki,
            CardId.Hublot,
            CardId.PumpkingTheKingOfGraveGhosts,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair,
            CardId.ArmyOfTheHaunted,
            CardId.DoomkingBalerdroch,
            CardId.EldlichTheGoldenLord,
            CardId.OfficiatingReverie
        };

        private bool HasChangshiDeckTargetAvailable()
        {


            return GetChangshiMillTargetId(null, false) != 0;
        }

        private int GetChangshiMillTargetId(
            IList<ClientCard> cards,
            bool logDecision = true)
        {


            List<ClientCard> deckCards = cards == null
                ? new List<ClientCard>()
                : cards.Where(c => c != null && c.Location == CardLocation.Deck).ToList();
            Func<int, bool> available = id => cards == null
                ? Bot.HasInDeck(id)
                : deckCards.Any(c => c.IsCode(id));

            if (changshiHandRescueRouteActive
                && HasSamuelOnField()
                && available(CardId.EldlichTheGoldenLord))
            {
                if (logDecision)
                    DebugRoute("Changshi rescue target: Eldlich from Deck");
                return CardId.EldlichTheGoldenLord;
            }

            if (IsVampireGraceRouteLive()
                && available(CardId.EldlichTheGoldenLord))
            {
                if (logDecision)
                    DebugRoute("Changshi Grace route target: Eldlich from Deck");
                return CardId.EldlichTheGoldenLord;
            }

            // After a timeout or response, keep Samuel's revival available.
            // With Ash already in hand, Hubrow need not recover a second copy.
            if (available(Army) && HasFaceupCall() && !HasGreatPumpkingOnField())
            {
                Position p = Capture(null);
                bool keepAsh = p.Has(Hubrow) && p.Hand.Contains(Ash) && !RankTenOpen(p);
                if (ArmyBridgeAvailable(p, keepAsh) && p.CanSpecial(Samuel, Extra)
                    && p.CanSpecial(Great, Extra) && p.CanSpecial(Army, Grave, true)
                    && !p.Rules.Maxx && !p.Rules.Fuwalos && !p.Rules.Meowls && !PreferBloomForVortex(p))
                    return Army;
            }

            if (!HasHublotOnField() && HasSmallPumpkingOnField() && HasFaceupCall()
                && !HasGreatPumpkingOnField() && !HasSamuelOnField())
            {
                if (!HasDeltaAccess() && !Bot.HasInGraveyard(CardId.StareOfTheSnakeHair) && !Bot.HasInBanished(CardId.GlowUpBloom)
                    && DefaultCheckWhetherBotCanSearch() && available(CardId.GlowUpBloom)
                    && Bot.HasInDeck(CardId.StareOfTheSnakeHair))
                    return CardId.GlowUpBloom;
                if (available(CardId.ArmyOfTheHaunted))
                    return CardId.ArmyOfTheHaunted;
            }

            if (ShouldStartAshReplayLine(available(CardId.AshBlossom)))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Ash Blossom from Deck (Urara route)");
                return CardId.AshBlossom;
            }

            bool hasLevel6ReviveTarget = Bot.Graveyard.Any(c => IsLevel6Zombie(c) && c.IsCanRevive()
                && !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));

            if (available(CardId.VampireGrace)
                && CanPrimeVampireGraceFromChangshi())
            {
                vampireGraceRouteActive = true;
                if (logDecision)
                    DebugRoute("Changshi target: Vampire Grace with guaranteed Army/Reverie trigger");
                return CardId.VampireGrace;
            }


            if (Bot.HasInHand(CardId.OfficiatingReverie)
                && available(CardId.ArmyOfTheHaunted))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Army from Deck; preserve hand Reverie extender");
                return CardId.ArmyOfTheHaunted;
            }


            if (!hasLevel6ReviveTarget
                && available(CardId.OfficiatingReverie))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Reverie from Deck for Samuel revive");
                return CardId.OfficiatingReverie;
            }


            if (Duel.Turn >= 2
                && Bot.Graveyard.Any(c => IsZombie(c) && c.IsCanRevive())
                && available(CardId.Mezuki))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Mezuki from Deck (turn 2+ extender)");
                return CardId.Mezuki;
            }


            if (HasFaceupFieldSpell()
                && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
                && !Bot.HasInMonstersZone(CardId.DoomkingBalerdroch, faceUp: true)
                && available(CardId.DoomkingBalerdroch))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Doomking from Deck for self-revive");
                return CardId.DoomkingBalerdroch;
            }

            if (available(CardId.ArmyOfTheHaunted))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Army from Deck fallback");
                return CardId.ArmyOfTheHaunted;
            }
            if (available(CardId.EldlichTheGoldenLord))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Eldlich from Deck fallback");
                return CardId.EldlichTheGoldenLord;
            }
            if (available(CardId.Mezuki))
            {
                if (logDecision)
                    DebugRoute("Changshi target: Mezuki from Deck fallback");
                return CardId.Mezuki;
            }
            if (available(CardId.OfficiatingReverie))
                return CardId.OfficiatingReverie;
            if (available(CardId.GreatMammothOfTheNetherworld))
                return CardId.GreatMammothOfTheNetherworld;
            if (available(CardId.PumpkingTheKingOfGraveGhosts))
                return CardId.PumpkingTheKingOfGraveGhosts;
            if (available(CardId.Hublot))
                return CardId.Hublot;
            if (available(CardId.StareOfTheSnakeHair))
                return CardId.StareOfTheSnakeHair;


            if (logDecision)
                DebugRoute("HOLD Changshi mill: no profitable Deck target");
            return 0;
        }

        private IList<ClientCard> SelectPumpkingDeckSummonTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (Duel.Player == 1)
            {


                if (pendingSnakehairDisableTarget != null
                    && IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                    && pendingSnakehairDisableTarget.IsAttack()
                    && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
                {
                    DebugRoute("Pumpking opponent-turn bridge: fetch Snakehair target="
                        + pendingSnakehairDisableTarget.Id);
                    return SelectByIdPriority(cards, min, max,
                        CardId.StareOfTheSnakeHair);
                }

                if (pendingMammothDestroyTarget != null
                    && IsLiveEnemyFieldCard(pendingMammothDestroyTarget)
                    && !pendingMammothDestroyTarget.IsShouldNotBeTarget()
                    && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
                {
                    DebugRoute("Pumpking opponent-turn bridge: fetch Mammoth target="
                        + pendingMammothDestroyTarget.Id);
                    return SelectByIdPriority(cards, min, max,
                        CardId.GreatMammothOfTheNetherworld);
                }

                ClientCard dangerousAttack = Enemy.GetMonsters()
                    .Where(ShouldPreemptWithSnakehair)
                    .OrderByDescending(c => c.IsMonsterDangerous())
                    .ThenByDescending(c => c.Attack)
                    .FirstOrDefault();
                if (dangerousAttack != null
                    && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
                {
                    pendingSnakehairDisableTarget = dangerousAttack;
                    DebugRoute("Pumpking opponent-turn summon: Snakehair target="
                        + dangerousAttack.Id);
                    return SelectByIdPriority(cards, min, max,
                        CardId.StareOfTheSnakeHair);
                }

                ClientCard mammothTarget = GetMammothPreemptTarget();
                if (mammothTarget != null
                    && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
                {
                    pendingMammothDestroyTarget = mammothTarget;
                    DebugRoute("Pumpking opponent-turn summon: Mammoth target="
                        + mammothTarget.Id);
                    return SelectByIdPriority(cards, min, max,
                        CardId.GreatMammothOfTheNetherworld);
                }


                DebugRoute("Pumpking opponent-turn target disappeared: forced recovery body");
                return SelectByIdPriority(cards, min, max,
                    CardId.ArmyOfTheHaunted,
                    CardId.OfficiatingReverie,
                    CardId.ChangshiTheSpiridao,
                    CardId.StareOfTheSnakeHair,
                    CardId.GreatMammothOfTheNetherworld,
                    CardId.Hublot);
            }

            // Under hand/deck draw taxes, the +1000 Xyz material avoids
            // spending both the discard and a further summon on the rescue.
            if (Bot.HasInHand(Changshi) && !cards.Any(c => c.IsCode(Changshi))
                && cards.Any(c => c.IsCode(Mammoth)) && Bot.HasInExtra(Great)
                && (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)
                    || enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                    || Bot.HasInHand(Reverie) && !Bot.HasInDeck(Reverie)))
                return SelectByIdPriority(cards, min, max, Mammoth);

            if (!changshiHandRescueRouteActive
                && CanStartChangshiHandRescueRoute(cards)
                && cards.Any(c => c != null && IsHublot(c)))
            {
                changshiHandRescueRouteActive = true;
                changshiHandRescueEldlichLoaded = false;
                DebugRoute("START Changshi-hand rescue: Pumpking fetch Hublot");
                return SelectByIdPriority(cards, min, max, CardId.Hublot);
            }

            if (changshiHandRescueRouteActive
                && Bot.HasInHand(CardId.ChangshiTheSpiridao)
                && cards.Any(c => c != null && IsHublot(c)))
            {
                DebugRoute("Pumpking rescue summon target: Hublot; convert Changshi hand brick");
                return SelectByIdPriority(cards, min, max, CardId.Hublot);
            }

            if (changshiHandRescueRouteActive
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
                && cards.Any(c => c != null && c.IsCode(CardId.ArmyOfTheHaunted)))
            {
                DebugRoute("Pumpking rescue summon target: Army; preserve Changshi for Samuel");
                return SelectByIdPriority(cards, min, max,
                    CardId.ArmyOfTheHaunted);
            }

            return SelectByIdPriority(cards, min, max,
                CardId.ChangshiTheSpiridao,
                CardId.ArmyOfTheHaunted,
                CardId.OfficiatingReverie,
                CardId.VampireGrace,
                CardId.Hublot,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair);
        }

        private IList<ClientCard> SelectChangshiDeckTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            List<ClientCard> deckCards = cards
                .Where(c => c != null && c.Location == CardLocation.Deck)
                .ToList();
            selectedChangshiMillId = GetChangshiMillTargetId(deckCards);

            ClientCard target = selectedChangshiMillId == 0
                ? null
                : deckCards.FirstOrDefault(c => c.IsCode(selectedChangshiMillId));
            if (target == null)
            {
                DebugRoute("BLOCK Changshi selection: no profitable Deck candidate; never spend a hand card");
                return null;
            }

            selectedChangshiMillId = target.Id;
            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
        }

        private bool IsPumpkingComboInProgress()
        {
            return pumpkingComboState != PumpkingComboState.None
                && pumpkingComboState != PumpkingComboState.UndyingSummoned;
        }

        private bool CanContinueCorePumpkingExtraDeckLineNow()
        {
            if (Duel.Player != 0 || zombieLockedThisTurn)
                return false;


            if (HasImmediatePumpkingActionPending())
                return true;

            if (ashReplayLineActive)
            {
                if (!HasGreatPumpkingOnField()
                    && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                    && GetGreatPumpkingMaterials().Count == 2)
                {
                    return true;
                }

                if (HasGreatPumpkingOnField()
                    && !HasSamuelOnField()
                    && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                    && GetSamuelMaterials().Count == 2)
                {
                    return true;
                }
            }
            else
            {


                if (!HasGreatPumpkingOnField()
                    && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                    && GetRank6Materials(true).Count >= 2)
                {
                    return true;
                }

                if (!HasSamuelOnField()
                    && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel))
                {
                    List<ClientCard> samuelMaterials = GetSamuelMaterials();
                    if (samuelMaterials.Count == 2
                        && CanNormalSamuelFirstReachGreatPumpking(samuelMaterials))
                    {
                        return true;
                    }
                }
            }


            if (Bot.HasInExtra(CardId.TheUndyingLegion)
                && GetUndyingOverlayBases().Count > 0)
            {
                return true;
            }

            return false;
        }

        private bool ShouldHoldGenericRank6ForPumpkingCombo()
        {
            if (!IsPumpkingComboInProgress())
                return false;

            if (CanContinueCorePumpkingExtraDeckLineNow())
                return true;


            DebugRoute("RELEASE stale Pumpking combo state=" + pumpkingComboState
                + ": no executable Great Pumpking/Samuel/Undying step; allow generic Rank 6");
            pumpkingComboState = PumpkingComboState.None;
            if (currentComboRoute == ComboRoute.NormalPumpking
                || currentComboRoute == ComboRoute.UraraRecovery)
            {
                currentComboRoute = ComboRoute.None;
            }
            return false;
        }

        private int CountFreeLevel6ForGreatPumpking()
        {
            return Bot.GetMonsters().Count(c => IsLevel6Zombie(c));
        }

        private bool CanMakeLink2WithoutGreatPumpking()
        {
            int otherZombieCount = Bot.GetMonsters().Count(c => c.IsFaceup() && IsZombie(c)
                && !c.IsCode(CardId.PumpkingTheGreatGhostKing));
            return otherZombieCount >= 2
                && (Bot.HasInExtra(CardId.FlyingMary) || Bot.HasInExtra(CardId.VampireSucker));
        }

        private bool CanTakeProductivePumpkingExtraDeckStep()
        {
            if (Duel.Player != 0 || zombieLockedThisTurn)
                return false;


            bool liveGreatPumpkingSearch = Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                && !HasGreatPumpkingOnField()
                && !greatPumpkingSearchAttempted
                && !greatPumpkingSearchResolved
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts)
                && DefaultCheckWhetherBotCanSearch();
            if (liveGreatPumpkingSearch && GetRank6Materials(true).Count >= 2)
                return true;


            if (HasGreatPumpkingOnField() && !HasSamuelOnField())
            {
                if (Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                    && GetRank6Materials(false).Count >= 2)
                {
                    return true;
                }

                if (HasUnusedArmySpecialSummonAvailable()
                    && NeedsAdditionalLevel6BodyForCurrentPlan())
                {
                    return true;
                }
            }


            if (HasGreatPumpkingOnField() && HasSamuelOnField()
                && Bot.HasInExtra(CardId.TheUndyingLegion))
            {
                return true;
            }


            return HasImmediatePumpkingActionPending();
        }

        private bool ShouldHoldRank6ForFlyingMaryRank10()
        {
            if (!eldlichRouteRank10CommitPending)
                return false;


            return !Bot.HasInMonstersZone(CardId.Varudras, faceUp: true);
        }

        private bool ShouldContinueEldlichLine()
        {
            if (zombieLockedThisTurn || dominusImpulseHandLock)
                return false;

            bool eldlichAvailable = Bot.HasInHand(CardId.EldlichTheGoldenLord)
                || Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                || Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true);
            bool fieldAvailable = HasFaceupFieldSpell()
                || Bot.HasInHand(CardId.DeltaOfInvitation)
                || Bot.HasInHand(CardId.Terraforming);
            return eldlichAvailable || fieldAvailable;
        }

        private bool HasDirectPumpkingLineAvailable()
        {
            return HasPumpkingAccessible()
                || HasHublotInHand()
                || CanSnakehairReachPumpkingBeforeHublot()
                || CanEctoplasmicReachPumpkingBeforeHublot();
        }

        private void ObservePumpkingStarterState()
        {
            if (pumpkingStarterSeenThisDuel)
                return;

            bool snakehairBridge = Bot.HasInHand(CardId.StareOfTheSnakeHair)
                && (Bot.HasInHand(CardId.EctoplasmicFortification)
                    || Bot.HasInDeck(CardId.EctoplasmicFortification));
            if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts)
                || HasHublotInHand()
                || Bot.HasInHand(CardId.EctoplasmicFortification)
                || snakehairBridge
                || pumpkingComboState != PumpkingComboState.None)
            {
                pumpkingStarterSeenThisDuel = true;
            }
        }

        private bool HasEldlichLinkSeedOnField()
        {
            return Bot.GetMonsters().Any(c => c.IsFaceup() && IsZombie(c)
                && !c.IsCode(CardId.EldlichTheGoldenLord)
                && !c.HasType(CardType.Link));
        }

        private bool HasEldlichRouteExtraDeck()
        {
            return Bot.HasInExtra(CardId.FallenAngelOfTheGoldenLand)
                && Bot.HasInExtra(CardId.FlyingMary)
                && Bot.HasInExtra(CardId.EldlichTheMadGoldenLord)
                && Bot.HasInExtra(CardId.Varudras);
        }

        private bool HasEldlichCostBesidesDelta()
        {
            return Bot.Hand.Any(c => c != null
                    && !c.IsCode(CardId.DeltaOfInvitation)
                    && (c.IsSpell() || c.IsTrap()))
                || Bot.GetSpells().Any(c => c != null
                    && !c.IsCode(CardId.DeltaOfInvitation));
        }

        private bool CanBreakSearchLockWithDelta()
        {
            // A face-down Zombie cannot enable Delta's Token. Spend Delta on a 3500 ATK
            // Eldlich instead, then use the saved search in Main Phase 2.
            return Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && !Bot.GetFaceupMonsters().Any(IsZombie) && !Enemy.GetFaceupMonsters().Any(IsZombie)
                && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()
                    && c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh)
                    && c.GetDefensePower() < 3500);
        }

        private bool CanStartEldlichRoute()
        {
            if (zombieLockedThisTurn || dominusImpulseHandLock
                || !HasEldlichRouteExtraDeck() || !HasOpenMainMonsterZone())
            {
                return false;
            }

            bool eldlichCanReachGrave = Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                || Bot.HasInDeck(CardId.EldlichTheGoldenLord);
            if (!eldlichCanReachGrave)
                return false;


            return HasEldlichLinkSeedOnField() || HasEldlichCostBesidesDelta() || CanBreakSearchLockWithDelta();
        }

        private bool CanContinueEldlichRouteFromCurrentBoard()
        {
            if (zombieLockedThisTurn || dominusImpulseHandLock || !HasEldlichRouteExtraDeck())
                return false;
            if (!HasEldlichLinkSeedOnField())
                return false;

            if (Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
                return true;


            return Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                && HasUsefulEldlichCost()
                && HasOpenMainMonsterZone();
        }

        private bool ShouldStartAshReplayLine(bool ashAvailable)
        {


            if (Duel.Turn != 1 || !HasFaceupCall() || !HasHublotOnField())
                return false;
            if (!Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true)
                || !Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true))
                return false;
            bool armyAvailable = Bot.HasInHand(CardId.ArmyOfTheHaunted)
                || Bot.HasInGraveyard(CardId.ArmyOfTheHaunted)
                || Bot.HasInDeck(CardId.ArmyOfTheHaunted);
            if (!ashAvailable || !armyAvailable)
                return false;
            if (!Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                || !Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                || !Bot.HasInExtra(CardId.TheUndyingLegion))
                return false;


            return !CanContinueEldlichRouteFromCurrentBoard();
        }

        private IList<ClientCard> SelectPumpkingDiscard(IList<ClientCard> cards, int min, int max)
        {
            if (!HasPumpkingInGrave())
            {
                ClientCard self = cards.FirstOrDefault(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                if (self != null)
                {
                    DebugRoute("Pumpking discard target: self");
                    return Util.CheckSelectCount(new List<ClientCard> { self }, cards, min, max);
                }
            }

            List<ClientCard> nonPumpking = cards
                .Where(c => !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
                .ToList();
            DebugRoute("Pumpking discard target: preserve Pumpking already in GY");
            if (nonPumpking.Count > 0)
                return SelectDiscard(nonPumpking, min, Math.Min(max, nonPumpking.Count));
            return SelectDiscard(cards, min, max);
        }

        private ClientCard GetSamuelOwnTurnValueReviveTarget(
            IEnumerable<ClientCard> source,
            bool commitFollowUpTarget = false)
        {
            if (source == null
                || Duel.Player != 0
                || samuelFieldEffectCommittedThisTurn
                || HasConfirmedOpenStateBattleLethal()
                || ShouldHoldRank6ForFlyingMaryRank10()
                || eldlichRouteRank10CommitPending)
            {
                return null;
            }

            List<ClientCard> pool = source
                .Where(c => c != null
                    && IsZombie(c)
                    && c.IsCanRevive())
                .ToList();
            if (pool.Count == 0)
                return null;


            bool hasPumpkingDeckFollowUp = Bot.HasInDeck(
                CardId.ChangshiTheSpiridao,
                CardId.ArmyOfTheHaunted,
                CardId.OfficiatingReverie,
                CardId.Hublot,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair
            );
            if (!pumpkingSummonEffectAttempted
                && !pumpkingSummonEffectResolved
                && GetOpenMainMonsterZoneCount() >= 2
                && hasPumpkingDeckFollowUp)
            {
                ClientCard pumpking = pool.FirstOrDefault(c =>
                    c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                if (pumpking != null)
                    return pumpking;
            }


            if (!greatPumpkingSearchAttempted && !greatPumpkingSearchResolved)
            {
                ClientCard great = pool.FirstOrDefault(c =>
                    c.IsCode(CardId.PumpkingTheGreatGhostKing));
                if (great != null)
                    return great;
            }


            ClientCard mammothTarget = GetMammothPreemptTarget();
            if (mammothTarget != null)
            {
                ClientCard mammoth = pool.FirstOrDefault(c =>
                    c.IsCode(CardId.GreatMammothOfTheNetherworld));
                if (mammoth != null)
                {
                    if (commitFollowUpTarget)
                        pendingMammothDestroyTarget = mammothTarget;
                    return mammoth;
                }
            }

            ClientCard snakehairTarget = Enemy.GetMonsters()
                .Where(ShouldPreemptWithSnakehair)
                .OrderByDescending(c => IsKnownLiveNegateMonster(c))
                .ThenByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.Attack)
                .FirstOrDefault();
            if (snakehairTarget != null)
            {
                ClientCard snakehair = pool.FirstOrDefault(c =>
                    c.IsCode(CardId.StareOfTheSnakeHair));
                if (snakehair != null)
                {
                    if (commitFollowUpTarget)
                        pendingSnakehairDisableTarget = snakehairTarget;
                    return snakehair;
                }
            }


            bool hasExistingLevel6Partner = Bot.GetMonsters().Any(c =>
                c != null
                && c != Card
                && c.IsFaceup()
                && !c.HasType(CardType.Xyz | CardType.Link)
                && IsLevel6Zombie(c));
            if (!hasExistingLevel6Partner)
                return null;

            int[] priority =
            {
                CardId.OfficiatingReverie,
                CardId.VampireGrace,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.Hublot,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.PumpkingTheKingOfGraveGhosts
            };
            foreach (int id in priority)
            {
                ClientCard target = pool.FirstOrDefault(c =>
                    c.IsCode(id) && IsLevel6Zombie(c));
                if (target != null)
                    return target;
            }

            return pool.FirstOrDefault(IsLevel6Zombie);
        }

        private IList<ClientCard> SelectSamuelReviveTarget(IList<ClientCard> cards, int min, int max)
        {
            ClientCard target = null;

            if (pendingInterruptMode != InterruptMode.Hold)
            {
                target = cards.FirstOrDefault(c => c != null
                    && c.IsCode(plannedSamuelReviveId));
                if (target == null)
                {
                    DebugRoute("ERROR Samuel planned revive target unavailable mode="
                        + pendingInterruptMode + " id=" + plannedSamuelReviveId);
                    return null;
                }
            }
            else if (samuelOwnTurnValueRevivePending
                && plannedSamuelReviveId != 0)
            {
                target = cards.FirstOrDefault(c => c != null
                    && c.IsCode(plannedSamuelReviveId));
                if (target == null)
                {
                    DebugRoute("ERROR Samuel own-turn value target unavailable id="
                        + plannedSamuelReviveId);
                    samuelOwnTurnValueRevivePending = false;
                    return null;
                }
                samuelOwnTurnValueRevivePending = false;
            }
            else if (ashReplayLineActive)
            {


                target = cards.FirstOrDefault(c => c.IsCode(CardId.AshBlossom));
                if (target == null)
                {
                    DebugRoute("ERROR Samuel Urara target prompt has no Ash Blossom");
                    return null;
                }
            }
            else
            {


                List<ClientCard> level6Targets = cards
                    .Where(c => c != null && IsLevel6Zombie(c)
                        && !c.IsCode(CardId.AshBlossom))
                    .ToList();
                if (level6Targets.Count < min)
                {
                    DebugRoute("HOLD Samuel revive: no legal Level 6 continuation");
                    return null;
                }

                int[] priority =
                {
                    CardId.OfficiatingReverie,
                    CardId.GreatMammothOfTheNetherworld,
                    CardId.StareOfTheSnakeHair,
                    CardId.Hublot,
                    CardId.ArmyOfTheHaunted,
                    CardId.ChangshiTheSpiridao,
                    CardId.PumpkingTheKingOfGraveGhosts
                };

                foreach (int id in priority)
                {
                    target = level6Targets.FirstOrDefault(c => c.IsCode(id));
                    if (target != null)
                        break;
                }

                if (target == null)
                    target = level6Targets.FirstOrDefault();
            }

            selectedSamuelReviveId = target != null ? target.Id : 0;
            DebugRoute("Samuel revive target=" + selectedSamuelReviveId
                + (pendingInterruptMode != InterruptMode.Hold
                    ? " mode=" + pendingInterruptMode : string.Empty));
            if (target == null)
                return null;

            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
        }

        private IList<ClientCard> SelectGreatPumpkingSearchTarget(
            IList<ClientCard> cards, int min, int max)
        {
            List<int> priority = new List<int>();
            bool handSpent = pumpkingHandEffectAttempted || (_used & Use.PumpkinHand) != 0;

            if (changshiHandRescueRouteActive
                && !handSpent
                && cards.Any(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
            {
                priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
                DebugRoute("Great Pumpking rescue search: small Pumpking first");
            }


            bool needSmallPumpkingStarter = !handSpent
                && !HasPumpkingAccessible()
                && cards.Any(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (needSmallPumpkingStarter)
            {
                priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
                DebugRoute("Great Pumpking search: recover route with small Pumpking first");
            }

            bool armyMakesImmediateSamuel = cards.Any(c => c != null
                    && c.IsCode(CardId.ArmyOfTheHaunted))
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                && !HasSamuelOnField()
                && !armySpecialSummonEffectCommittedThisTurn
                && HasOpenMainMonsterZone()
                && Bot.GetMonsters().Any(c => c != null
                    && c.IsFaceup()
                    && !c.HasType(CardType.Xyz | CardType.Link)
                    && IsLevel6Zombie(c));
            if (armyMakesImmediateSamuel)
            {
                priority.Add(CardId.ArmyOfTheHaunted);
                DebugRoute("Great Pumpking search: Army first for immediate Samuel");
            }

            // A response can remove the orphaned Call before this search.
            // Forgotten can still set copies from the Deck or GY. If Stare
            // has already paid for the starter, find the Field Spell directly.
            if (!HasFaceupCall() && handSpent && HasSamuelOnField() && !HasForgotten()
                && cards.Any(c => c.Controller == 0 && c.Location == DrawPile && c.IsCode(Forgotten)))
            {
                Position p = Capture(null);
                if (CanSupportStare(p))
                {
                    if (!p.Spent(Use.StareHand) && !p.Hand.Contains(Stare) && !p.Rules.Banish
                        && p.Rules.Search && p.CanUse(Stare))
                        priority.Add(Stare);
                    if (p.Grave.Contains(Stare))
                        priority.Add(Forgotten);
                }
            }

            if (HasFaceupCall() && !HasHublotOnField() && pumpkingSummonEffectAttempted)
            {
                if (!HasForgotten() && ((_used & Use.StareHand) != 0
                    || !Bot.HasInDeck(Stare) && !Bot.HasInHand(Stare)))
                    priority.Add(CardId.CallOfTheForgotten);
                if (!HasForgotten() && !Bot.HasInHand(CardId.StareOfTheSnakeHair)
                    && Bot.HasInDeck(CardId.CallOfTheForgotten))
                    priority.Add(CardId.StareOfTheSnakeHair);
                if (!Bot.HasInHand(CardId.VortexOfTime) && !Bot.HasInSpellZone(CardId.VortexOfTime))
                    priority.Add(CardId.VortexOfTime);
                priority.Add(CardId.CallOfTheForgotten);
            }

            if (Duel.Turn == 1)
            {
                priority.Add(CardId.ArmyOfTheHaunted);
            }
            else
            {
                if (!activatedThisTurn.Contains(CardId.StareOfTheSnakeHair))
                    priority.Add(CardId.StareOfTheSnakeHair);
                priority.Add(CardId.EctoplasmicFortification);
            }

            if (!HasAnyCall())
                priority.Add(CardId.CallOfTheHaunted);
            if (HasFaceupCall() && !Bot.HasInHand(CardId.VortexOfTime)
                && !Bot.HasInSpellZone(CardId.VortexOfTime))
            {
                priority.Add(CardId.VortexOfTime);
            }
            priority.AddRange(new[]
            {
                CardId.ArmyOfTheHaunted,
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.StareOfTheSnakeHair,
                CardId.EctoplasmicFortification,
                CardId.VortexOfTime,
                CardId.CallOfTheHaunted
            });

            IList<ClientCard> selected = SelectByIdPriority(
                cards, min, max, priority.ToArray());
            ClientCard target = selected != null ? selected.FirstOrDefault() : null;
            selectedGreatPumpkingSearchId = target != null ? target.Id : 0;
            DebugRoute("Great Pumpking search priority="
                + string.Join(",", priority.Select(id => id.ToString()).ToArray())
                + " selected=" + selectedGreatPumpkingSearchId);
            return selected;
        }

        private bool CanRecoverCallWithAsh()
        {
            // Once Great climbs into Legion it no longer protects Zombies.
            // Keep Call face-up if another effect still depends on it.
            if (Enemy.GetMonsterCount() != 0 || Enemy.GetSpellCount() != 0
                || Bot.HasInHandOrInSpellZone(Vortex) || SaveCallForEldlich() || !ValidateDeck())
                return false;
            Position p = Capture(null);
            return !p.Spent(Use.Climb) && !p.Rules.Maxx && !p.Rules.Fuwalos
                && (p.Spent(Use.ArmySummon) || !p.Hand.Contains(Army) && !p.Grave.Contains(Army))
                && p.Grave.Any(id => Revivals.Contains(id) && p.CanSpecial(id, Grave, true))
                && p.Field.Any(b => b.Id == Great && b.Live && b.Xyz && b.Zombie
                    && b.Materials.Length > 0 && ExtraStep(p, Legion, b) != null);
        }

        private IList<ClientCard> SelectGreatPumpkingBounceTargets(
            IList<ClientCard> cards, int min, int max)
        {
            if (cards == null || cards.Count == 0)
                return null;

            List<ClientCard> enemies = GetGreatPumpkingEnemyBouncePriority(cards)
                .Where(c => c != null && c.Controller == 1)
                .Distinct()
                .Take(max)
                .ToList();

            List<ClientCard> result = new List<ClientCard>();


            if (enemies.Count >= 2)
            {
                result.AddRange(enemies.Take(2));
            }
            else if (enemies.Count == 1)
            {
                result.Add(enemies[0]);
                if (result.Count < max)
                {
                    ClientCard ownUtility =
                        GetGreatPumpkingOwnUtilityBounceTarget(cards);
                    if (ownUtility != null)
                        result.Add(ownUtility);
                }
            }
            else
            {
                ClientCard ownUtility = GetGreatPumpkingOwnUtilityBounceTarget(cards);
                if (ownUtility != null)
                    result.Add(ownUtility);
                if (max >= 2 && ownUtility != null && ownUtility.IsCode(Ash))
                {
                    ClientCard call = cards.FirstOrDefault(IsUnlinkedFaceupCall);
                    if (call != null && CanRecoverCallWithAsh())
                        result.Add(call);
                }
            }

            if (result.Count < max && result.Any(c => c.Controller == 0 && c.IsCode(CardId.CallOfTheHaunted)))
            {
                var tuner = cards.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup() && c.IsCode(CardId.UniZombie));
                if (tuner != null)
                    result.Add(tuner);
            }

            if (result.Count < min)
            {
                DebugRoute("BLOCK Great Pumpking bounce selection: no profitable target");
                return null;
            }

            DebugRoute("Great Pumpking bounce targets: "
                + string.Join(",", result.Select(c => c.Id.ToString()).ToArray()));
            return Util.CheckSelectCount(result, cards, min, max);
        }

        private IList<ClientCard> SelectXyzDetachMaterial(
            IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> ordered = new List<ClientCard>();


            bool reverieInGrave = Bot.HasInGraveyard(CardId.OfficiatingReverie);
            if (reverieInGrave)
            {
                ordered.AddRange(cards.Where(c => c != null
                    && c.HasType(CardType.Xyz)
                    && !ordered.Contains(c)));
            }


            bool pumpkingInGrave = HasPumpkingInGrave();
            if (!pumpkingInGrave)
            {
                ordered.AddRange(cards.Where(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                    && !ordered.Contains(c)));
            }

            int[] namedPriority =
            {
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.OfficiatingReverie,
                CardId.GreatMammothOfTheNetherworld
            };
            foreach (int id in namedPriority)
            {
                ordered.AddRange(cards.Where(c => c != null
                    && c.IsCode(id)
                    && !ordered.Contains(c)));
            }


            ordered.AddRange(cards.Where(c => c != null && !ordered.Contains(c))
                .OrderBy(GetMaterialValue)
                .ThenBy(c => c.Attack));

            IList<ClientCard> selected = Util.CheckSelectCount(ordered, cards, min, max);
            if (selected != null)
            {
                DebugRoute("XYZ DETACH priority="
                    + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray())
                    + "; reverieInGY=" + reverieInGrave
                    + "; pumpkingInGY=" + pumpkingInGrave);
            }
            return selected;
        }

        private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int min, int max)
        {


            int[] priority =
            {
                CardId.DoomkingBalerdroch,
                CardId.Mezuki,
                CardId.VampireGrace,
                CardId.OfficiatingReverie,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.EldlichTheGoldenLord,
                CardId.GreatMammothOfTheNetherworld,
                CardId.DeltaOfInvitation,
                CardId.StareOfTheSnakeHair,
                CardId.Hublot,
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.CallOfTheHaunted,
                CardId.EctoplasmicFortification,
                CardId.VortexOfTime,
                CardId.GhostBelle,
                CardId.MaxxC,
                CardId.AshBlossom,
                CardId.InfiniteImpermanence,
                CardId.DominusImpulse
            };
            return SelectByIdPriority(cards, min, max, priority);
        }

        private int GetReverieDiscardScore(
            ClientCard card,
            IList<ClientCard> candidates)
        {
            if (card == null)
                return int.MaxValue;

            int score = 500;
            int copies = candidates.Count(c => c != null && c.IsCode(card.Id));


            if (card.IsCode(CardId.Mezuki))
                return 0;


            if (card.IsCode(CardId.DoomkingBalerdroch))
                score = HasFaceupFieldSpell() ? 10 : 110;
            else if (card.IsCode(CardId.ArmyOfTheHaunted))
                score = HasFaceupCall() ? 15 : 105;
            else if (card.IsCode(CardId.EldlichTheGoldenLord))
                score = HasFaceupFieldSpell() ? 20 : 115;
            else if (card.IsCode(CardId.VampireGrace))
                score = CanDiscardVampireGraceForReverie() ? 5 : 170;
            else if (card.IsCode(CardId.GreatMammothOfTheNetherworld))
                score = 55;
            else if (card.IsCode(CardId.ChangshiTheSpiridao))
                score = 70;
            else if (IsGenericHandTrap(card))
            {


                score = activatedThisTurn.Contains(card.Id) ? 30 : 80;
            }
            else
            {
                score = GetGenericHandDispositionScore(card, candidates);
            }


            if (copies > 1)
                score -= 45 + Math.Min(copies - 1, 3) * 10;


            if (card.IsCode(CardId.Hublot,
                    CardId.StareOfTheSnakeHair,
                    CardId.EctoplasmicFortification))
            {
                score += 260;
            }
            if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && !HasPumpkingInGrave())
            {
                score += 220;
            }
            if (card.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall())
                score += 190;
            if (card.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell())
                score += 170;

            return score;
        }

        private IList<ClientCard> SelectReverieDiscard(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || cards.Count < min)
                return null;

            if (changshiHandRescueRouteActive)
            {
                ClientCard changshi = cards.FirstOrDefault(c => c != null
                    && c.IsCode(CardId.ChangshiTheSpiridao));
                if (changshi != null)
                {
                    DebugRoute("REVERIE RESCUE DISCARD Changshi");
                    return Util.CheckSelectCount(
                        new List<ClientCard> { changshi }, cards, min, max);
                }

                DebugRoute("ABORT Changshi-hand rescue: Reverie prompt has no Changshi");
                changshiHandRescueRouteActive = false;
            }

            List<ClientCard> ordered = cards
                .Where(c => c != null)
                .OrderBy(c => GetReverieDiscardScore(c, cards))
                .ThenByDescending(c => cards.Count(x => x != null && x.IsCode(c.Id)))
                .ThenBy(c => c.IsCode(Belle) ? 0 : c.IsCode(CardId.InfiniteImpermanence) ? 2 : 1)
                .ThenBy(c => c.Id)
                .ToList();

            IList<ClientCard> selected = Util.CheckSelectCount(ordered, cards, min, max);
            if (selected != null)
            {
                if (selected.Any(c => c != null && c.IsCode(CardId.VampireGrace)))
                {
                    vampireGraceRouteActive = true;
                    DebugRoute("REVERIE DISCARD Vampire Grace: Reverie summon will open Grace trigger");
                }
                DebugRoute("REVERIE DISCARD selected="
                    + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
            }
            return selected;
        }

        private bool IsGenericHandTrap(ClientCard card)
        {
            return card != null && card.IsCode(
                CardId.GhostBelle,
                CardId.MaxxC,
                CardId.AshBlossom,
                CardId.InfiniteImpermanence,
                CardId.DominusImpulse);
        }

        private bool HasGenericGraveyardValue(ClientCard card)
        {
            if (card == null)
                return false;
            if (card.IsCode(CardId.VampireGrace))
                return CanDiscardVampireGraceForReverie();

            return card.IsCode(
                CardId.DoomkingBalerdroch,
                CardId.Mezuki,
                CardId.OfficiatingReverie,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.EldlichTheGoldenLord,
                CardId.GreatMammothOfTheNetherworld);
        }

        private int GetGenericHandDispositionScore(
            ClientCard card,
            IList<ClientCard> handCandidates)
        {
            if (card == null)
                return int.MaxValue;

            int score = 500;
            int copies = handCandidates.Count(c => c != null && c.IsCode(card.Id));


            if (copies > 1)
                score -= 500 + Math.Min(copies - 1, 3) * 20;


            if (IsGenericHandTrap(card) && activatedThisTurn.Contains(card.Id))
                score -= 400;


            if (HasGenericGraveyardValue(card))
                score -= 180;


            if (IsGenericHandTrap(card))
                score -= 40;
            if (card.IsCode(CardId.Terraforming)
                && (HasFaceupFieldSpell()
                    || Bot.HasInHand(CardId.DeltaOfInvitation)))
            {
                score -= 140;
            }
            if (card.IsCode(CardId.CallOfTheHaunted) && HasFaceupCall())
                score -= 100;


            if (card.IsCode(CardId.Hublot,
                    CardId.StareOfTheSnakeHair,
                    CardId.EctoplasmicFortification))
            {
                score += 320;
            }
            if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
            {
                score += HasPumpkingInGrave() ? 80 : 260;
                if (HasFaceupCall())
                    score -= 120;
            }
            if (card.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell())
                score += 180;
            if (card.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall())
                score += 160;

            return score;
        }

        private IList<ClientCard> SelectGenericHandDisposition(
            IList<ClientCard> cards,
            int min,
            int max,
            int hint)
        {
            if (cards == null || min <= 0)
                return null;

            List<ClientCard> hand = cards
                .Where(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Hand)
                .ToList();
            if (hand.Count != cards.Count || hand.Count < min)
                return null;

            List<ClientCard> ordered = hand
                .OrderBy(c => GetGenericHandDispositionScore(c, hand))
                .ThenByDescending(c => hand.Count(x => x != null && x.IsCode(c.Id)))
                .ThenBy(c => c.Id)
                .ToList();


            int take = Math.Min(Math.Max(min, 1), Math.Min(max, ordered.Count));
            List<ClientCard> selected = ordered.Take(take).ToList();
            DebugRoute("GENERIC HAND DISPOSITION hint=" + hint
                + " selected="
                + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
            return Util.CheckSelectCount(selected, cards, min, max);
        }

        private IList<ClientCard> SelectEldlichHandSpellTrapCost(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            List<ClientCard> costs = cards
                .Where(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Hand
                    && (c.IsSpell() || c.IsTrap()))
                .OrderBy(c => activatedThisTurn.Contains(c.Id) ? 0 : 1)
                .ThenByDescending(c => cards.Count(x => x != null && x.IsCode(c.Id)))
                .ThenBy(c => c.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall() ? 1 : 0)
                .ThenBy(c => c.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell() ? 1 : 0)
                .ThenBy(c => GetGenericHandDispositionScore(c, cards))
                .ThenBy(c => c.Id)
                .ToList();

            if (costs.Count < min)
                return null;

            int take = Math.Min(min, Math.Min(max, costs.Count));
            List<ClientCard> selected = costs.Take(take).ToList();
            DebugRoute("ELDLICH HAND COST selected="
                + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
            return selected;
        }

        private IList<ClientCard> SelectStrictEnemyTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            List<ClientCard> result = new List<ClientCard>();
            result.AddRange(GetEnemyFieldPriority(cards, false).Where(cards.Contains));
            result.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
            result.AddRange(cards.Where(c => c != null && c.Controller == 1));
            result = result.Distinct().ToList();

            if (result.Count < min)
                return null;


            int take = Math.Min(min, Math.Min(max, result.Count));
            return result.Take(take).ToList();
        }

        private bool HoldImpermanenceOnSoldier(ClientCard card)
        {
            return card.IsCode(_CardId.GalaxySoldier) && Enemy.Hand.Count >= 3;
        }

        private ClientCard GetPendingImpermanenceTarget()
        {
            // A GY trigger above a field effect does not prevent Impermanence
            // from negating the earlier link. Only the activating copy counts.
            var links = Duel.CurrentChainInfo;
            if (Duel.Player != 1 || Duel.SolvingChainIndex != 0 || links.Count < 2
                || links[links.Count - 1].ActivatePlayer != 1 || DefaultCheckWhetherSpellActivateWillBeNegated(Card))
                return null;
            for (int i = links.Count - 2; i >= 0; --i)
            {
                var link = links[i];
                var target = link.RelatedCard;
                if (link.ActivatePlayer != 1 || link.ActivateLocation != Monster
                    || Duel.NegatedChainIndexList.Contains(i + 1) || !IsLiveEnemyMonster(target)
                    || HoldImpermanenceOnSoldier(target)
                    || !Enemy.MonsterZone.Contains(target) || !IsOpponentChainWorthNegating(target)
                    || DefaultCheckWhetherCardIsNegated(target) || target.IsMonsterImmuneTrap()
                    || target.IsShouldNotBeTarget() || target.IsShouldNotBeSpellTrapTarget()
                    || HasPendingTarget(target, Stare, Monster)
                    || HasPendingTarget(target, CardId.InfiniteImpermanence, Spell | Hand))
                    continue;
                var response = links[i + 1];
                if (response.ActivatePlayer == 0 && response.IsActivateCode(Ash, Belle, Varudras, CardId.DominusImpulse)
                    && !Duel.NegatedChainIndexList.Contains(i + 2))
                    continue;
                return target;
            }
            return null;
        }

        private ClientCard GetBestInfiniteImpermanenceTarget(bool earlierLink)
        {
            if (Duel.Player == 0 && Duel.CurrentChain.Count == 0
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Bot.HasInHand(new[] { CardId.UniZombie, CardId.GlowUpBloom, CardId.EctoplasmicFortification,
                    CardId.StareOfTheSnakeHair, CardId.Terraforming, CardId.PumpkingTheKingOfGraveGhosts }))
            {
                ClientCard blocker = Enemy.GetFaceupMonsters().FirstOrDefault(c =>
                    c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh)
                    && !c.IsDisabled() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget());
                if (blocker != null)
                    return blocker;
            }
            ClientCard last = Util.GetLastChainCard();
            if (last != null && (HoldImpermanenceOnSoldier(last)
                || last.IsCode(_CardId.EffectVeiler, _CardId.InfiniteImpermanence)))
                return null;
            if (earlierLink)
                return GetPendingImpermanenceTarget();
            if (DefaultGetDisableMonsterTarget() == null)
                return null;
            if (last != null
                && last.Controller == 1
                && last.Location == CardLocation.MonsterZone
                && last.IsFaceup()
                && !last.IsDisabled()
                && !last.IsShouldNotBeTarget() && !last.IsShouldNotBeSpellTrapTarget())
            {
                return last;
            }

            return Enemy.GetMonsters()
                .Where(c => c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && !c.IsShouldNotBeTarget()
                    && !c.IsShouldNotBeSpellTrapTarget() && !currentNegateCardList.Contains(c))
                .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
                .ThenBy(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
                .ThenByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.GetDefensePower())
                .FirstOrDefault();
        }

        private IList<ClientCard> SelectInfiniteImpermanenceTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            ClientCard exact = FindMatchingCandidate(
                cards, pendingInfiniteImpermanenceTarget);
            if (exact != null)
            {
                pendingInfiniteImpermanenceTarget = null;
                DebugRoute("Infinite Impermanence target=" + exact.Id);
                return Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
            }

            List<ClientCard> legal = cards
                .Where(c => c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup()
                    && !c.IsDisabled())
                .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
                .ThenBy(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
                .ThenByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.GetDefensePower())
                .ToList();

            pendingInfiniteImpermanenceTarget = null;
            if (legal.Count > 0)
            {
                DebugRoute("Infinite Impermanence fallback target=" + legal[0].Id);
                return Util.CheckSelectCount(legal, cards, min, max);
            }
            return null;
        }

        private ClientCard GetOpponentTurnCallReviveTarget(
            IEnumerable<ClientCard> revivable)
        {
            if (revivable == null
                || Duel.CurrentChain.Count == 0
                || Duel.LastChainPlayer != 1)
            {
                return null;
            }

            List<ClientCard> pool = revivable.Where(c => c != null).ToList();
            ClientCard chainSource = Util.GetLastChainCard();


            bool chainTargetsEnemyGraveMonster = Duel.ChainTargets.Any(c =>
                c != null
                && c.Controller == 1
                && c.Location == CardLocation.Grave
                && c.IsMonster());

            ClientCard snakehairTarget = null;
            if (IsLiveEnemyMonster(chainSource)
                && chainSource.IsAttack()
                && !chainSource.IsDisabled()
                && !chainSource.IsShouldNotBeTarget()
                && (ShouldPreemptWithSnakehair(chainSource)
                    || chainTargetsEnemyGraveMonster))
            {
                snakehairTarget = chainSource;
            }

            if (snakehairTarget == null)
            {
                snakehairTarget = Enemy.GetMonsters()
                    .Where(ShouldPreemptWithSnakehair)
                    .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
                    .ThenByDescending(c => c.IsMonsterDangerous())
                    .ThenByDescending(c => c.Attack)
                    .FirstOrDefault();
            }

            ClientCard mammothTarget = GetMammothPreemptTarget();


            ClientCard pumpking = pool.FirstOrDefault(c => c.IsCode(
                CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking != null && !pumpkingSummonEffectAttempted)
            {
                if (snakehairTarget != null
                    && Bot.HasInDeck(CardId.StareOfTheSnakeHair))
                {
                    pendingSnakehairDisableTarget = snakehairTarget;
                    pendingMammothDestroyTarget = null;
                    DebugRoute("Call plan: Pumpking -> Snakehair target="
                        + snakehairTarget.Id);
                    return pumpking;
                }

                if (mammothTarget != null
                    && Bot.HasInDeck(CardId.GreatMammothOfTheNetherworld))
                {
                    pendingMammothDestroyTarget = mammothTarget;
                    pendingSnakehairDisableTarget = null;
                    DebugRoute("Call plan: Pumpking -> Mammoth target="
                        + mammothTarget.Id);
                    return pumpking;
                }
            }

            ClientCard snakehair = pool.FirstOrDefault(c => c.IsCode(
                CardId.StareOfTheSnakeHair));
            if (snakehair != null && snakehairTarget != null)
            {
                pendingSnakehairDisableTarget = snakehairTarget;
                pendingMammothDestroyTarget = null;
                DebugRoute("Call plan: revive Snakehair target="
                    + snakehairTarget.Id);
                return snakehair;
            }

            ClientCard mammoth = pool.FirstOrDefault(c => c.IsCode(
                CardId.GreatMammothOfTheNetherworld));
            if (mammoth != null && mammothTarget != null)
            {
                pendingMammothDestroyTarget = mammothTarget;
                pendingSnakehairDisableTarget = null;
                DebugRoute("Call plan: revive Mammoth target="
                    + mammothTarget.Id);
                return mammoth;
            }

            return null;
        }

        private bool IsAvailableOwnTurnCallTarget(ClientCard card)
        {
            if (card == null)
                return false;


            return !card.IsCode(CardId.ArmyOfTheHaunted)
                || armySpecialSummonEffectCommittedThisTurn;
        }

        private bool HasConfirmedOpenStateBattleLethal()
        {
            return Duel.CurrentChain.Count == 0
                && HasConfirmedLethalWithoutRank6Overlay();
        }

        private ClientCard GetOwnTurnCallLethalTarget(
            IEnumerable<ClientCard> revivable)
        {
            if (revivable == null
                || Duel.CurrentChain.Count > 0
                || !BattlePhaseIsAvailableThisTurn()
                || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
            {
                return null;
            }

            int currentAttack = GetPotentialDirectBattleDamage();
            int missingDamage = Enemy.LifePoints - currentAttack;
            if (missingDamage <= 0)
                return null;

            return revivable
                .Where(c => c != null
                    && c.Attack > 0
                    && CanAttackAfterUni(c)
                    && IsAvailableOwnTurnCallTarget(c))
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault(c => c.Attack >= missingDamage);
        }

        private IList<ClientCard> SelectCallReviveTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            ClientCard target = plannedCallReviveId != 0
                ? cards.FirstOrDefault(c => c != null
                    && c.IsCode(plannedCallReviveId))
                : null;
            if (target == null)
            {
                target = Duel.Player == 1
                    ? GetOpponentTurnCallReviveTarget(cards)
                    : cards.FirstOrDefault(c => c.IsCode(
                        CardId.PumpkingTheKingOfGraveGhosts));
            }

            if (Duel.Player == 0
                && target != null
                && !IsAvailableOwnTurnCallTarget(target))
            {
                target = null;
            }

            callReviveSelectionPending = false;
            plannedCallReviveId = 0;
            if (target == null)
                return null;

            DebugRoute("Call revive target=" + target.Id);
            return Util.CheckSelectCount(
                new List<ClientCard> { target }, cards, min, max);
        }

        private IList<ClientCard> SelectSamuelGraveRecycleTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            List<ClientCard> own = cards.Where(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Grave
                    && c.IsMonster())
                .ToList();

            List<ClientCard> priority = new List<ClientCard>();
            priority.AddRange(own.Where(c => c.IsCode(CardId.ChangshiTheSpiridao)));
            priority.AddRange(own.Where(c => c.HasType(
                    CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
                .OrderBy(c => c.IsCode(CardId.OfficiatorOfDoomSamuel) ? 0 : 1)
                .ThenBy(c => c.IsCode(CardId.PumpkingTheGreatGhostKing) ? 0 : 1)
                .ThenBy(c => c.IsCode(CardId.TheUndyingLegion) ? 0 : 1));


            priority.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
            priority.AddRange(own);
            priority = priority.Distinct().ToList();

            samuelGraveRecycleSelectionPending = false;
            if (priority.Count == 0)
                return null;

            DebugRoute("Samuel GY recycle target=" + priority[0].Id
                + " controller=" + priority[0].Controller);
            return Util.CheckSelectCount(priority, cards, min, max);
        }

        private int ScoreUndyingFieldRemovalTarget(ClientCard card)
        {
            if (card == null
                || card.Controller != 1
                || card.Location != CardLocation.MonsterZone
                || !card.IsFaceup()
                || !card.IsAttack()
                || card.IsShouldNotBeTarget())
            {
                return int.MinValue;
            }

            int score = card.GetDefensePower();
            if (IsKnownLiveNegateMonster(card))
                score += 5000;
            if (card.IsMonsterShouldBeDisabledBeforeItUseEffect())
                score += 3000;
            if (card.IsFloodgate())
                score += 2600;
            if (card.IsMonsterDangerous())
                score += 2200;
            if (card.IsMonsterInvincible())
                score += 1800;
            if (card.HasType(CardType.Xyz))
            {
                int materials = card.OverlayCount;
                score += 700 + materials * 500;
            }
            return score;
        }

        private ClientCard GetUndyingOpenStateFieldTarget()
        {
            var priority = Enemy.GetMonsters()
                .Where(c => c != null
                    && c.IsFaceup()
                    && c.IsAttack()
                    && !c.IsShouldNotBeTarget()
                    && !c.IsShouldNotBeMonsterTarget()
                    && (IsKnownLiveNegateMonster(c)
                        || c.IsMonsterShouldBeDisabledBeforeItUseEffect()
                        || c.IsFloodgate()
                        || c.IsMonsterDangerous()
                        || c.IsMonsterInvincible()
                        || (c.HasType(CardType.Xyz)
                            && c.OverlayCount > 0)))
                .OrderByDescending(ScoreUndyingFieldRemovalTarget)
                .FirstOrDefault();
            if (priority != null || Duel.Phase != DuelPhase.Main1 || Bot.GetMonsterCount() != 1
                || !Card.IsFaceup() || Bot.LifePoints <= 0)
                return priority;

            // Legion cannot respond in battle. If it is the only blocker,
            // remove the attacker that would let the others finish the duel.
            var attackers = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.Attack > 0).ToList();
            var breaker = attackers.Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()
                    && (Card.IsAttack() ? c.Attack >= Card.Attack : c.Attack > Card.Defense))
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (breaker == null)
                return null;
            // In Defense Position the smallest winning attacker can clear
            // Legion without damage, leaving the stronger ones to attack directly.
            int blocked = Card.IsAttack() ? Card.Attack : attackers.Where(c => c.Attack > Card.Defense).Min(c => c.Attack);
            int damage = attackers.Sum(c => c.Attack) - blocked;
            return damage >= Bot.LifePoints ? breaker : null;
        }

        private ClientCard GetUndyingSelfRevivalTarget()
        {
            // Both GY revivals require the activating copy to remain related
            // to its effect, even beneath later chain links.
            const int fonix = 85315450, varuroon = 53927851;
            if (Duel.SolvingChainIndex != 0 || Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                || Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true))
                return null;
            var links = Duel.CurrentChainInfo;
            for (int i = links.Count - 1; i >= 0; --i)
            {
                var link = links[i];
                var source = link.RelatedCard;
                if (link.ActivatePlayer != 1 || link.ActivateLocation != Grave || !link.IsActivateCode(fonix, varuroon)
                    || link.ActivateDescription != Util.GetStringId(link.ActivateId, 2) || Duel.NegatedChainIndexList.Contains(i + 1)
                    || !IsOpponentChainWorthNegating(source) || source.Location != Grave
                    || !Enemy.Graveyard.Contains(source) || DefaultCheckWhetherCardIsNegated(source))
                    continue;
                if (i + 1 < links.Count && links[i + 1].ActivatePlayer == 0
                    && links[i + 1].IsActivateCode(Belle, Varudras, CardId.DominusImpulse)
                    && !Duel.NegatedChainIndexList.Contains(i + 2))
                    continue;
                return source;
            }
            return null;
        }

        private ClientCard GetUndyingReactiveTarget()
        {
            if (Duel.Player != 1
                || (Duel.Phase != DuelPhase.Main1
                    && Duel.Phase != DuelPhase.Main2))
            {
                return null;
            }

            if (IsFriendlyChainInProgress())
                return null;

            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 1)
            {
                ClientCard last = Util.GetLastChainCard();
                if (last == null)
                    return null;


                ClientCard announcedGraveTarget = Duel.ChainTargets.LastOrDefault(c =>
                    c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.Grave
                    && c.IsMonster());
                if (announcedGraveTarget != null)
                {
                    DebugRoute("Undying intercept opposing GY target="
                        + announcedGraveTarget.Id + " source=" + last.Id);
                    return announcedGraveTarget;
                }

                if (last.IsCode(CardId.CallOfTheHaunted))
                {
                    ClientCard reviveTarget = Enemy.Graveyard
                        .Where(c => c != null && c.IsMonster())
                        .OrderBy(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts) ? 0 : 1)
                        .ThenByDescending(c => c.IsMonsterDangerous())
                        .ThenByDescending(c => c.Attack)
                        .FirstOrDefault();
                    if (reviveTarget != null)
                        return reviveTarget;
                }

                ClientCard selfRevival = GetUndyingSelfRevivalTarget();
                if (selfRevival != null)
                    return selfRevival;

                if (last.Controller == 1
                    && last.Location == CardLocation.Grave
                    && last.IsMonster())
                {
                    DebugRoute("HOLD Undying: absorbing activated GY source does not stop effect id="
                        + last.Id);
                    return null;
                }

                if (last.Controller == 1
                    && last.Location == CardLocation.MonsterZone
                    && last.IsFaceup()
                    && last.IsAttack()
                    && !last.IsShouldNotBeTarget()
                    && (ShouldPreemptWithSnakehair(last)
                        || IsKnownLiveNegateMonster(last)))
                {
                    return last;
                }


                ClientCard fieldTarget = GetUndyingOpenStateFieldTarget();
                if (fieldTarget != null)
                {
                    DebugRoute("Undying chain-window field removal target="
                        + fieldTarget.Id);
                    return fieldTarget;
                }

                return null;
            }

            ClientCard openStateTarget = GetUndyingOpenStateFieldTarget();
            if (openStateTarget != null)
            {
                DebugRoute("Undying open-state field removal target="
                    + openStateTarget.Id);
            }
            return openStateTarget;
        }

        private IList<ClientCard> SelectUndyingReactiveTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            ClientCard exact = FindMatchingCandidate(cards, pendingUndyingTarget);
            pendingUndyingTarget = null;
            if (exact != null)
            {
                DebugRoute("Undying reactive target=" + exact.Id
                    + " location=" + exact.Location);
                return Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
            }

            List<ClientCard> fallback = new List<ClientCard>();
            fallback.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
            fallback.AddRange(GetEnemyFieldPriority(cards, false).Where(cards.Contains));
            fallback = fallback.Distinct().ToList();
            return Util.CheckSelectCount(fallback, cards, min, max);
        }

        private bool IsHostileTargetHint(int hint)
        {
            return hint == HintMsg.Destroy
                || hint == HintMsg.ToGrave
                || hint == HintMsg.ReturnToHand
                || hint == HintMsg.Remove
                || hint == HintMsg.Disable;
        }

        private bool CanMammothTriggerAfterReverieRevive()
        {


            return HasFaceupCall() || Bot.GetMonsters().Any(c => c != null
                && c.IsFaceup() && IsZombie(c)
                && !c.IsCode(CardId.GreatMammothOfTheNetherworld));
        }

        private ClientCard GetReverieSnakehairTarget()
        {
            ClientCard chainSource = Util.GetLastChainCard();
            if (chainSource != null && chainSource.Controller == 1
                && IsLiveEnemyMonster(chainSource) && chainSource.IsAttack()
                && !chainSource.IsDisabled() && !chainSource.IsShouldNotBeTarget())
            {
                return chainSource;
            }

            return Enemy.GetMonsters()
                .Where(ShouldPreemptWithSnakehair)
                .OrderByDescending(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect())
                .ThenByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.Attack)
                .FirstOrDefault();
        }

        private int GetReverieZombieXyzScore(ClientCard card)
        {
            if (card == null || !card.HasType(CardType.Xyz) || !IsZombie(card))
                return int.MinValue;


            if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
            {
                bool searchStillLive = !greatPumpkingSearchAttempted
                    && !greatPumpkingSearchResolved;
                int searchValue = searchStillLive ? 180 : 0;
                int callProtection = HasFaceupCall() ? 40 : 0;
                return 300 + searchValue + callProtection;
            }

            if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
            {
                bool usefulRecycleExists = Bot.Graveyard.Any(c => c != null
                    && (c.IsCode(CardId.ChangshiTheSpiridao)
                        || c.HasType(CardType.Fusion | CardType.Synchro
                            | CardType.Xyz | CardType.Link)));
                return 340 + (usefulRecycleExists ? 40 : 0);
            }

            return int.MinValue;
        }

        private IList<ClientCard> SelectReverieReviveTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;


            ClientCard snakehairTarget = GetReverieSnakehairTarget();
            if (snakehairTarget != null
                && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
            {
                pendingSnakehairDisableTarget = snakehairTarget;
                DebugRoute("Reverie revive target=Snakehair interaction target="
                    + snakehairTarget.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.StareOfTheSnakeHair);
            }

            ClientCard mammothTarget = GetMammothPreemptTarget()
                ?? GetEnemyFieldPriority().FirstOrDefault(c =>
                    c != null && !c.IsShouldNotBeTarget());
            if (mammothTarget != null && CanMammothTriggerAfterReverieRevive()
                && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
            {
                pendingMammothDestroyTarget = mammothTarget;
                DebugRoute("Reverie revive target=Mammoth interaction target="
                    + mammothTarget.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.GreatMammothOfTheNetherworld);
            }


            ClientCard xyzTarget = cards
                .Where(c => GetReverieZombieXyzScore(c) > int.MinValue)
                .OrderByDescending(GetReverieZombieXyzScore)
                .ThenByDescending(c => c.Defense)
                .FirstOrDefault();
            if (xyzTarget != null)
            {
                DebugRoute("Reverie revive target=Xyz " + xyzTarget.Id
                    + " score=" + GetReverieZombieXyzScore(xyzTarget));
                return Util.CheckSelectCount(
                    new List<ClientCard> { xyzTarget }, cards, min, max);
            }

            DebugRoute("Reverie revive fallback: no interaction or Zombie Xyz candidate");
            return SelectZombieToRevive(cards, min, max);
        }

        private IList<ClientCard> SelectZombieToRevive(IList<ClientCard> cards, int min, int max)
        {


            IList<ClientCard> selectable = cards;
            if (HasFaceupFieldSpell())
            {
                selectable = cards
                    .Where(c => !c.IsCode(CardId.DoomkingBalerdroch))
                    .ToList();
                if (selectable.Count < min)
                    return null;
            }

            bool enemyHasFieldCard = Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
            bool enemyHasAttackMonster = Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack());

            List<int> priority = new List<int>();
            if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
                priority.Add(CardId.GreatMammothOfTheNetherworld);
            if (enemyHasAttackMonster)
                priority.Add(CardId.StareOfTheSnakeHair);

            priority.AddRange(new[]
            {
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.Hublot,
                CardId.DoomkingBalerdroch,
                CardId.EldlichTheGoldenLord,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.OfficiatingReverie,
                CardId.VampireGrace,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair
            });


            if (!enemyHasFieldCard)
                priority.Remove(CardId.GreatMammothOfTheNetherworld);

            return SelectByIdPriority(selectable, min, max, priority.ToArray());
        }

        private bool IsWorthwhileMezukiReviveTarget(ClientCard card)
        {
            if (card == null || !IsZombie(card) || !card.IsCanRevive()
                || card.IsCode(CardId.AshBlossom))
            {
                return false;
            }

            if (HasFaceupFieldSpell() && card.IsCode(CardId.DoomkingBalerdroch))
                return false;

            return true;
        }

        private IList<ClientCard> SelectMezukiReviveTarget(
            IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> selectable = cards
                .Where(IsWorthwhileMezukiReviveTarget)
                .Where(c => !mezukiLevel6ExtensionPending
                    || CanMezukiReviveCreateImmediateFollowUp(c))
                .ToList();
            if (selectable.Count < min)
            {
                DebugRoute("ERROR Mezuki target prompt has no planned Level 6 Zombie");
                mezukiLevel6ExtensionPending = false;
                return null;
            }

            List<int> priority = new List<int>();
            if (!HasSmallPumpkingOnField())
                priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
            if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
                priority.Add(CardId.GreatMammothOfTheNetherworld);
            if (Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()))
                priority.Add(CardId.StareOfTheSnakeHair);

            priority.AddRange(new[]
            {
                CardId.Hublot,
                CardId.ChangshiTheSpiridao,
                CardId.ArmyOfTheHaunted,
                CardId.OfficiatingReverie,
                CardId.EldlichTheGoldenLord,
                CardId.DoomkingBalerdroch,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.PumpkingTheKingOfGraveGhosts
            });

            IList<ClientCard> selected = SelectByIdPriority(
                selectable, min, max, priority.ToArray());
            if (selected != null)
            {
                DebugRoute("Mezuki Level 6 revive target="
                    + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
            }
            mezukiLevel6ExtensionPending = false;
            return selected;
        }

        private ClientCard GetSamuelOpponentTurnReviveCandidate(
            IEnumerable<ClientCard> cards, ClientCard negateTarget)
        {
            if (cards == null || negateTarget == null)
                return null;

            int requiredAttack = Math.Max(0, negateTarget.Attack);
            List<ClientCard> legal = cards
                .Where(c => c != null
                    && IsZombie(c)
                    && c.IsCanRevive()
                    && Math.Max(0, c.Attack) >= requiredAttack)
                .ToList();
            if (legal.Count == 0)
                return null;


            int[] priority =
            {
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.Hublot,
                CardId.DoomkingBalerdroch,
                CardId.EldlichTheGoldenLord,
                CardId.EldlichTheMadGoldenLord,
                CardId.PumpkingTheGreatGhostKing,
                CardId.OfficiatingReverie
            };

            foreach (int id in priority)
            {
                ClientCard target = legal.FirstOrDefault(c => c.IsCode(id));
                if (target != null)
                    return target;
            }

            return legal
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
        }

        private int GetMaterialValue(ClientCard card)
        {
            if (card == null) return 999;
            if (card.IsCode(CardId.GreatMammothOfTheNetherworld)) return 0;
            if (card.IsCode(CardId.StareOfTheSnakeHair)) return 1;
            if (card.IsCode(CardId.ArmyOfTheHaunted)) return 2;
            if (card.IsCode(CardId.VampireGrace)) return 3;
            if (card.IsCode(CardId.ChangshiTheSpiridao)) return 3;
            if (card.IsCode(CardId.OfficiatingReverie)) return 4;
            if (IsHublot(card)) return 5;
            if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)) return 6;
            if (card.IsCode(CardId.DoomkingBalerdroch)) return 20;
            if (card.IsCode(CardId.EldlichTheGoldenLord)) return 21;
            return 10;
        }

        private List<ClientCard> GetRank6Materials(bool zombiesOnly)
        {
            return Bot.GetMonsters()
                .Where(c => c.IsFaceup() && c.Level == 6 && !c.HasType(CardType.Xyz | CardType.Link)
                    && (!zombiesOnly || IsZombie(c)))
                .OrderBy(GetMaterialValue)
                .ThenBy(c => c.Attack)
                .ToList();
        }

        private bool SelectRank6Materials(bool zombiesOnly)
        {
            List<ClientCard> materials = GetRank6Materials(zombiesOnly);
            if (materials.Count < 2)
                return false;
            AI.SelectMaterials(materials.Take(2).ToList());
            return true;
        }

        private ClientCard GetCallLinkedLevel6(
            IEnumerable<ClientCard> candidates)
        {
            if (candidates == null)
                return null;

            List<ClientCard> legal = candidates
                .Where(c => c != null && c.IsFaceup() && c.Level == 6
                    && !c.HasType(CardType.Xyz | CardType.Link))
                .ToList();
            foreach (ClientCard call in Bot.GetSpells().Where(c => c != null
                && c.IsFaceup() && c.IsCode(CardId.CallOfTheHaunted)))
            {
                ClientCard linked = GetCallLinkedMonster(call);
                ClientCard match = legal.FirstOrDefault(c => MatchesCard(c, linked));
                if (match != null)
                    return match;
            }
            return null;
        }

        private int GetChangshiRescueMaterialRoleScore(ClientCard card)
        {
            if (card == null)
                return 999;
            if (GetCallLinkedLevel6(new[] { card }) != null)
                return 0;


            if (card.IsCode(CardId.VampireGrace))
                return 5;
            if (card.IsDisabled())
                return 10;
            if (IsHublot(card))
                return 15;
            if (card.IsCode(CardId.ChangshiTheSpiridao)
                && !changshiMillResolved)
            {
                return 100;
            }
            return 20;
        }

        private List<ClientCard> GetChangshiRescueRank6Materials(
            IEnumerable<ClientCard> candidates)
        {
            List<ClientCard> legal = (candidates ?? Enumerable.Empty<ClientCard>())
                .Where(c => c != null && c.IsFaceup() && c.Level == 6
                    && !c.HasType(CardType.Xyz | CardType.Link)
                    && IsZombie(c))
                .ToList();
            if (legal.Count < 2)
                return new List<ClientCard>();

            List<ClientCard> selected = new List<ClientCard>();
            ClientCard linked = GetCallLinkedLevel6(legal);
            if (linked != null)
                selected.Add(linked);

            selected.AddRange(legal
                .Where(c => !selected.Contains(c))
                .OrderBy(GetChangshiRescueMaterialRoleScore)
                .ThenBy(c => c.Attack)
                .ThenBy(c => c.Sequence)
                .Take(2 - selected.Count));

            return selected.Count == 2
                ? selected
                : new List<ClientCard>();
        }

        private List<ClientCard> GetSamuelMaterials()
        {
            if (IsVampireGraceRouteLive())
            {


                if (!HasGreatPumpkingOnField())
                    return new List<ClientCard>();
                return GetChangshiRescueRank6Materials(Bot.GetMonsters());
            }

            if (changshiHandRescueRouteActive
                && HasGreatPumpkingOnField()
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
            {


                return GetChangshiRescueRank6Materials(Bot.GetMonsters());
            }

            if (ashReplayLineActive)
            {


                List<ClientCard> ashMaterials = Bot.GetMonsters()
                    .Where(c => c.IsFaceup() && c.Level == 6
                        && !c.HasType(CardType.Xyz | CardType.Link))
                    .OrderBy(c => c.IsCode(CardId.ArmyOfTheHaunted) ? 0
                        : c.IsCode(CardId.ChangshiTheSpiridao) ? 1
                        : c.IsCode(CardId.OfficiatingReverie) ? 2
                        : c.IsCode(CardId.GreatMammothOfTheNetherworld) ? 3
                        : IsHublot(c) ? 9 : 5)
                    .ThenBy(GetMaterialValue)
                    .ToList();

                ClientCard army = ashMaterials.FirstOrDefault(c =>
                    c.IsCode(CardId.ArmyOfTheHaunted));
                ClientCard changshi = ashMaterials.FirstOrDefault(c =>
                    c.IsCode(CardId.ChangshiTheSpiridao));
                if (army != null && changshi != null)
                    return new List<ClientCard> { army, changshi };

                if (changshi != null)
                {
                    ClientCard second = ashMaterials.FirstOrDefault(c => c != changshi);
                    if (second != null)
                        return new List<ClientCard> { changshi, second };
                }

                return ashMaterials.Take(2).ToList();
            }

            ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                && c.Level == 6 && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking == null)
                return new List<ClientCard>();

            ClientCard secondNormal = Bot.GetMonsters()
                .Where(c => c != pumpking && c.IsFaceup() && c.Level == 6
                    && !c.HasType(CardType.Xyz | CardType.Link))
                .OrderBy(c => c.IsCode(CardId.ChangshiTheSpiridao) ? 0 : 1)
                .ThenBy(c => IsHublot(c) ? 10 : GetMaterialValue(c))
                .FirstOrDefault();
            if (secondNormal == null)
                return new List<ClientCard>();

            // A spare Level 6 lets Samuel revive Army directly. Keep the
            // linked Pumpking for Great so its detach loads a fresh Call target.
            if (secondNormal.IsCode(Changshi) && !HasSamuelOnField() && !HasGreatPumpkingOnField()
                && Bot.HasInExtra(Great) && Bot.HasInGraveyard(Army)
                && GetCallLinkedLevel6(new[] { pumpking }) != null)
            {
                var spare = GetRank6Materials(true).FirstOrDefault(c => c.IsCode(Hubrow, Reverie));
                if (spare != null)
                {
                    Position p = Capture(null);
                    if (p.Spent(Use.Mill) && !p.Spent(Use.SamuelRevive | Use.ArmySummon)
                        && !p.Rules.Drain && !p.Rules.Winda && !p.Rules.Banish && p.CanUse(Samuel)
                        && p.CanSpecial(Army, Grave, true) && p.CanSpecial(Great, Extra))
                        return new List<ClientCard> { spare, secondNormal };
                }
            }

            return new List<ClientCard> { pumpking, secondNormal };
        }

        private bool CanNormalSamuelFirstReachGreatPumpking(
            IList<ClientCard> materials)
        {
            if (ashReplayLineActive || materials == null || materials.Count != 2)
                return ashReplayLineActive;

            if (ArmyBridge() && materials.Any(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
                return true;

            int remainingLevel6 = Bot.GetMonsters().Count(c =>
                IsLevel6Zombie(c) && !materials.Contains(c));
            if (remainingLevel6 <= 0)
                return false;

            return Bot.Graveyard.Any(c => c != null
                && IsLevel6Zombie(c)
                && c.IsCanRevive()
                && !c.IsCode(CardId.AshBlossom));
        }

        private List<ClientCard> GetGreatPumpkingMaterials()
        {
            if (IsVampireGraceRouteLive()
                && !HasGreatPumpkingOnField()
                && GetRank6Materials(true).Count >= 4)
            {


                return GetChangshiRescueRank6Materials(Bot.GetMonsters());
            }

            if (changshiHandRescueRouteActive
                && !HasGreatPumpkingOnField()
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
            {


                return GetChangshiRescueRank6Materials(Bot.GetMonsters());
            }

            if (ashReplayLineActive)
            {
                ClientCard ashLineHublot = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                    && c.Level == 6 && IsHublot(c));
                ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                    && c.Level == 6 && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                bool hasChangshi = Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true);
                if (ashLineHublot != null && pumpking != null && hasChangshi)
                    return new List<ClientCard> { ashLineHublot, pumpking };
                return new List<ClientCard>();
            }

            if (!Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true)
                || !HasPumpkingInGrave())
            {
                return new List<ClientCard>();
            }

            ClientCard hublot = Bot.GetMonsters().FirstOrDefault(c =>
                c.IsFaceup() && c.Level == 6 && IsHublot(c));
            ClientCard revived = Bot.GetMonsters().FirstOrDefault(c =>
                c.IsFaceup() && c.Level == 6 && c.IsCode(samuelRevivedCardId));
            if (hublot != null && revived != null && hublot != revived)
                return new List<ClientCard> { hublot, revived };


            List<ClientCard> fallback = GetRank6Materials(true)
                .Where(c => !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
                .OrderBy(c => IsHublot(c) ? 0 : 1)
                .ThenBy(c => c.IsCode(samuelRevivedCardId) ? 0 : 1)
                .ThenBy(GetMaterialValue)
                .Take(2)
                .ToList();
            return fallback.Count == 2 ? fallback : new List<ClientCard>();
        }

        private List<ClientCard> GetRank10Materials()
        {
            List<ClientCard> materials = Bot.GetMonsters()
                .Where(c => c.IsFaceup() && c.Level == 10
                    && !c.HasType(CardType.Xyz | CardType.Link))
                .OrderBy(c => c.IsCode(CardId.EldlichTheMadGoldenLord) ? 0
                    : c.IsCode(CardId.EldlichTheGoldenLord) ? 1 : 2)
                .ThenBy(c => c.Attack)
                .Take(2)
                .ToList();
            return materials.Count == 2 ? materials : new List<ClientCard>();
        }

        private bool IsDeltaToken(ClientCard card)
        {
            return card != null && card.HasType(CardType.Token) && IsZombie(card);
        }

        private bool IsReverieRecoverableXyz(ClientCard card)
        {


            return IsSpentZombieXyz(card);
        }

        private bool IsAllowedZombieLinkMaterial(ClientCard card)
        {
            if (card == null || !card.IsFaceup() || !IsZombie(card)
                || card.HasType(CardType.Link))
            {
                return false;
            }


            if (card.HasType(CardType.Xyz))
                return IsSpentZombieXyz(card);

            return true;
        }

        private int GetZombieLinkMaterialValue(ClientCard card)
        {
            if (IsDeltaToken(card)) return 0;


            if (IsSpentZombieXyz(card)) return 1;
            if (card != null && card.Level != 6 && !card.HasType(CardType.Xyz)) return 2;
            if (card != null && card.IsCode(CardId.GreatMammothOfTheNetherworld)) return 10;
            if (card != null && card.IsCode(CardId.OfficiatingReverie)) return 11;
            if (card != null && card.IsCode(CardId.ChangshiTheSpiridao)) return 12;
            if (card != null && card.IsCode(CardId.ArmyOfTheHaunted)) return 13;
            if (card != null && IsHublot(card)) return 14;
            if (card != null && card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)) return 15;
            return 20;
        }

        private List<ClientCard> GetPreferredZombieLinkMaterials(ClientCard required, int total)
        {
            List<ClientCard> result = new List<ClientCard>();
            if (required != null)
                result.Add(required);

            result.AddRange(Bot.GetMonsters()
                .Where(c => c != required && IsAllowedZombieLinkMaterial(c))
                .OrderBy(GetZombieLinkMaterialValue)
                .ThenBy(GetMaterialValue)
                .ThenBy(c => c.Attack)
                .Take(Math.Max(0, total - result.Count)));

            return result.Count == total ? result : new List<ClientCard>();
        }

        private List<ClientCard> GetFlyingMaryEldlichMaterials()
        {
            ClientCard fallen = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                && c.IsCode(CardId.FallenAngelOfTheGoldenLand));
            if (fallen == null)
                return new List<ClientCard>();


            return GetPreferredZombieLinkMaterials(fallen, 2);
        }

        private List<ClientCard> GetLinkZombieMaterials()
        {
            return Bot.GetMonsters()
                .Where(IsAllowedZombieLinkMaterial)
                .OrderBy(GetZombieLinkMaterialValue)
                .ThenBy(GetMaterialValue)
                .ThenBy(c => c.Attack)
                .ToList();
        }

        private void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = true)
        {
            card = card ?? Card;
            if (card != null && card.Location == CardLocation.SpellZone)
                return;

            List<int> zones = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                if (Bot.SpellZone[i] != null)
                    continue;
                if (avoidImpermanence && infiniteImpermanenceNegatedColumns.Contains(i))
                    continue;
                zones.Add(i);
            }


            foreach (int zoneId in zones)
            {
                ClientCard opposite = Enemy.SpellZone[4 - zoneId];
                if (opposite != null && opposite.IsFacedown())
                    continue;
                AI.SelectPlace(1 << zoneId);
                return;
            }

            if (zones.Count > 0)
            {
                AI.SelectPlace(1 << zones[Program.Rand.Next(zones.Count)]);
                return;
            }

            AI.SelectPlace(0);
        }


        private bool GhostBelleActivate()
        {
            if (!CanUseEarthMonsterEffects() || IsCardEffectNegated())
                return false;
            return DefaultGhostBelleAndHauntedMansion();
        }

        private bool MaxxCActivate()
        {
            if (!CanUseEarthMonsterEffects())
                return false;
            return DefaultMaxxC();
        }

        private bool InfiniteImpermanenceActivate(bool earlierLink)
        {
            if (IsCardEffectNegated())
                return false;

            ClientCard target = GetBestInfiniteImpermanenceTarget(earlierLink);
            if (target == null)
                return false;

            pendingInfiniteImpermanenceTarget = target;
            currentNegateCardList.Add(target);
            DebugRoute("ACCEPT Infinite Impermanence target=" + target.Id);
            SelectSTPlace(Card, true);
            return true;
        }

        private bool DominusImpulseActivate()
        {
            if (IsCardEffectNegated())
                return false;


            if (Card.Location == CardLocation.Hand)
            {
                DebugRoute("HOLD Dominus in hand: preserve LIGHT/EARTH/WIND engine; Set it first");
                return false;
            }

            ClientCard last = Util.GetLastChainCard();
            if (!IsOpponentChainWorthNegating(last))
                return false;

            currentNegateCardList.Add(last);
            SelectSTPlace(Card, true);
            DebugRoute("ACCEPT set Dominus negate id=" + last.Id);
            return true;
        }

        private bool VortexOfTimeActivate()
        {
            if (IsCardEffectNegated() || Duel.LastChainPlayer != 1)
                return false;
            if (!HasFaceupCall() || !Bot.GetMonsters().Any(IsZombie))
                return false;

            ClientCard last = Util.GetLastChainCard();
            if (last == null || last.IsDisabled())
                return false;

            int ourZombieCount = Bot.GetMonsters().Count(IsZombie);
            bool emergency = last.IsMonsterShouldBeDisabledBeforeItUseEffect()
                || GetEnemyFieldPriority().Count > ourZombieCount
                || Enemy.GetMonsters().Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;


            return ourZombieCount <= 1 || emergency;
        }

        private bool DoomkingBalerdrochActivate()
        {
            if (IsCardEffectNegated())
                return false;


            if (Card.Location == CardLocation.Grave)
                return DoomkingField() && HasOpenMainMonsterZone();

            ClientCard last = Util.GetLastChainCard();
            if (last == null || last.IsCode(CardId.DoomkingBalerdroch))
                return false;


            if (Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count > 0 && !last.IsDisabled())
            {
                doomkingOptionPending = true;
                doomkingPreferNegate = true;
                currentNegateCardList.Add(last);
                DebugRoute("ACCEPT Doomking: prefer NEGATE opponent chain id=" + last.Id
                    + " location=" + last.Location);
                return true;
            }

            if (IsFriendlyChainInProgress())
                DebugRoute("HOLD Doomking: do not chain to our own Zombie effect");

            return false;
        }

        private bool VarudrasActivate()
        {
            if (IsCardEffectNegated())
                return false;
            if (IsFriendlyChainInProgress())
            {
                DebugRoute("HOLD Varudras: do not chain to our own effect");
                return false;
            }

            int negateOrBattleDesc = Util.GetStringId(CardId.Varudras, 1);
            int destroyedDesc = Util.GetStringId(CardId.Varudras, 2);
            bool hasEnemyFieldCard = Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Any(c => c != null && c.IsOnField());

            DebugRoute("Varudras desc=" + ActivateDescription
                + " chainPlayer=" + Duel.LastChainPlayer
                + " chainCount=" + Duel.CurrentChain.Count
                + " enemyField=" + hasEnemyFieldCard);


            bool opponentChain = Duel.LastChainPlayer == 1
                && Duel.CurrentChain.Count > 0;
            if (opponentChain
                && (ActivateDescription == negateOrBattleDesc
                    || ActivateDescription == -1))
            {
                ClientCard last = Util.GetLastChainCard();
                if (!CanVarudrasNegateCurrentChain())
                {
                    DebugRoute("HOLD Varudras: Samuel or another narrower answer covers chain id="
                        + (last != null ? last.Id : 0));
                    return false;
                }

                currentNegateCardList.Add(last);
                pendingInterruptMode = InterruptMode.VarudrasHardNegate;
                bool sourceWasAlreadyFaceup =
                    WasAlreadyFaceupBeforeCurrentChain(last);
                ClearVarudrasDestroyPlan();
                varudrasNegatedChainSource = last;
                varudrasNegatedSourceWasAlreadyFaceup =
                    sourceWasAlreadyFaceup;
                SetStrategicPlan(StrategicGoal.NegateImmediateThreat,
                    currentComboRoute, "Varudras hard negate");
                ClearEnemyCommitment("opponent chain started");
                DebugRoute("ACCEPT Varudras hard negate id="
                    + (last != null ? last.Id : 0)
                    + " sourceAlreadyFaceup="
                    + varudrasNegatedSourceWasAlreadyFaceup);
                return true;
            }


            if (!opponentChain
                && (ActivateDescription == negateOrBattleDesc
                    || ActivateDescription == destroyedDesc
                    || ActivateDescription == -1))
            {
                ClearVarudrasDestroyPlan();
                ClientCard enemyTarget = GetEnemyFieldPriority(
                        Enemy.GetMonsters().Concat(Enemy.GetSpells()).ToList(),
                        false)
                    .FirstOrDefault(c => c != null
                        && c.Controller == 1
                        && c.IsOnField());
                if (enemyTarget == null)
                {
                    DebugRoute("DECLINE Varudras destroy: no enemy field card");
                    return false;
                }

                pendingVarudrasDestroyMode =
                    VarudrasDestroyMode.TriggeredEnemyRemoval;
                pendingVarudrasDestroyTarget = enemyTarget;
                DebugRoute("ACCEPT Varudras destroy: enemy target="
                    + enemyTarget.Id);
                return true;
            }

            return false;
        }

        private bool EvolzarLarsActivate()
        {
            if (IsCardEffectNegated() || Duel.LastChainPlayer != 1)
                return false;
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeTarget())
                || Enemy.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeTarget());
        }


        // Living Dead openings use the same Pumpking/Call engine.
        // Leave the Hublot and Eldlich continuations to their own planners.
        private bool CanOpenWithBloom()
        {
            return Duel.Player == 0 && !pumpkingHandEffectAttempted && !HasPumpkingInHand()
                && !HasHublotInHand() && !HasSmallPumpkingOnField() && HasSettableCallForPumpking()
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts);
        }

        private bool DoomkingField()
        {
            return HasFaceupFieldSpell() || (Enemy.SpellZone[5] != null && Enemy.SpellZone[5].IsFaceup());
        }

        private bool HasDeltaAccess()
        {
            return !zombieLockedThisTurn && !dominusImpulseHandLock
                && Bot.HasInHandOrInSpellZone(CardId.DeltaOfInvitation)
                && HasEldlichRouteExtraDeck() && (Bot.HasInDeck(CardId.EldlichTheGoldenLord)
                    || Bot.HasInGraveyard(CardId.EldlichTheGoldenLord));
        }

        private bool SaveCallForEldlich()
        {
            return HasDeltaAccess() || (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                && CanUseLightMonsterEffects() && !activatedThisTurn.Contains(CardId.EldlichTheGoldenLord));
        }

        private bool CanExtendWithBloom()
        {
            return Duel.Player == 0 && HasCorePumpkingEndboard() && !zombieLockedThisTurn
                && !HasDeltaAccess() && !eldlichRouteRank10CommitPending && DefaultCheckWhetherBotCanSearch()
                && !activatedThisTurn.Contains(CardId.GlowUpBloom) && Bot.GetMonstersInExtraZone().Count == 0
                && Bot.HasInDeck(CardId.StareOfTheSnakeHair);
        }

        private int UniZombieSend()
        {
            if (CanOpenWithBloom() && Bot.HasInDeck(CardId.GlowUpBloom))
                return CardId.GlowUpBloom;
            if (Duel.Player != 0 || HasImmediatePumpkingActionPending())
                return 0;
            if (HasCorePumpkingEndboard() && HasForgotten() && !HasDeltaAccess()
                && Bot.HasInDeck(CardId.DoomkingBalerdroch))
                return CardId.DoomkingBalerdroch;
            if (!DefaultCheckWhetherBotCanSearch())
            {
                if (DoomkingField() && Bot.HasInDeck(CardId.DoomkingBalerdroch))
                    return CardId.DoomkingBalerdroch;
                if (Bot.HasInHandOrInSpellZone(CardId.CallOfTheHaunted) && Bot.HasInDeck(CardId.StareOfTheSnakeHair))
                    return CardId.StareOfTheSnakeHair;
            }
            return 0;
        }

        private bool LinkBloom()
        {
            ClientCard bloom = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.GlowUpBloom)
                && c.Level == 1);
            if (bloom == null || !(CanOpenWithBloom() || CanExtendWithBloom()))
                return false;
            AI.SelectMaterials(new List<ClientCard> { bloom });
            return true;
        }

        private bool HasForgotten()
        {
            return Bot.HasInHand(CardId.CallOfTheForgotten) || Bot.HasInSpellZone(CardId.CallOfTheForgotten);
        }

        private bool ForgottenActivate()
        {
            if (IsCardEffectNegated())
                return false;
            if (ActivateDescription == Util.GetStringId(Forgotten, 1)
                || (AI.SelectingEffectYn && ActivateDescription == -1))
            {
                // A face-up Field Spell offered here can only be responding
                // to Call of the Haunted. The initial setting effect is separate.
                if (Card.Controller != 0 || Card.Location != Spell || !Card.IsFaceup()
                    || Bot.SpellZone[5] != Card || Enemy.GetMonsterCount() == 0)
                    return false;
                _forgottenSend = Card;
                return true;
            }
            if (Bot.HasInSpellZone(CardId.CallOfTheForgotten, faceUp: true))
                return false;
            if (eldlichRouteRank10CommitPending || (Bot.HasInSpellZone(CardId.DeltaOfInvitation, faceUp: true)
                && CanContinueEldlichRouteFromCurrentBoard()))
                return false;
            if (!HasOpenSpellZone() || !HasSettableCallForPumpking())
                return CanUseForgotten(Capture(null));
            // Do not set every copy before the hand effect can set its live Call.
            return pumpkingHandEffectAttempted || HasGreatPumpkingOnField()
                || Bot.HasInMonstersZone(CardId.TheUndyingLegion, faceUp: true)
                || (!HasPumpkingInHand() && Bot.Graveyard.Any(c => IsZombie(c) && c.IsCanRevive()));
        }

        private bool ArmyBridge()
        {
            return HasFaceupCall() && !HasHublotOnField() && !ashReplayLineActive
                && !armySpecialSummonEffectCommittedThisTurn && Bot.HasInGraveyard(CardId.ArmyOfTheHaunted)
                && !HasGreatPumpkingOnField() && pumpkingSummonEffectAttempted;
        }

        private bool TerraformingActivate()
        {
            if (IsCardEffectNegated() || !DefaultCheckWhetherBotCanSearch())
                return false;
            if ((Bot.HasInHand(CardId.DeltaOfInvitation)
                || Bot.HasInSpellZone(CardId.DeltaOfInvitation, faceUp: true))
                && (HasForgotten() || !Bot.HasInDeck(CardId.CallOfTheForgotten)
                    || !HasPumpkingInHand() && !HasFaceupCall()))
            {
                return false;
            }
            SelectSTPlace(Card, true);
            return true;
        }

        // Let Grace start the chain when both triggers follow Eldlich.
        // Returning Delta from the GY does not require another Eldlich line.
        private bool RecoverDelta()
        {
            return Card.Controller == 0 && Card.Location == Grave
                && (ActivateDescription == Util.GetStringId(Delta, 2)
                    || ActivateDescription == 0 || ActivateDescription == -1)
                && (_used & Use.DeltaRecover) == 0 && !IsCardEffectNegated()
                && !Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                && !Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true);
        }

        private bool DeltaOfInvitationActivate()
        {
            if (Card.Location == Grave || IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
            {
                bool createToken = ShouldCreateDeltaTokenNow();
                pendingDeltaTokenFieldInstance = createToken ? Card : null;
                DebugRoute(createToken
                    ? "ACCEPT Delta Token: planned Flying Mary/Sucker Link material"
                    : "HOLD Delta Token: preserve Main Monster Zone");
                return createToken;
            }


            if (CanTakeProductivePumpkingActionNow())
            {
                DebugRoute("HOLD Delta activation: complete available Hublot/Pumpking action first");
                return false;
            }


            if (!CanStartEldlichRoute())
            {
                DebugRoute("HOLD Delta activation: no complete Eldlich/Flying Mary route available");
                return false;
            }


            SelectSTPlace(Card, true);
            return true;
        }

        private bool EctoplasmicFortificationActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Bot.GetMonsterCount() == 0 && DefaultCheckWhetherBotCanSearch())
            {
                int searchTarget = GetEctoplasmicSearchTargetId();
                if (searchTarget != 0)
                {
                    DebugRoute("ACCEPT Ectoplasmic search target=" + searchTarget
                        + "; hublotInHand=" + HasHublotInHand());
                    SelectSTPlace(Card, true);
                    return true;
                }
            }

            if (Bot.GetMonsters().Any(IsZombie) && HasFaceupCall())
            {
                SelectSTPlace(Card, true);
                return true;
            }

            return false;
        }

        private bool StareOfTheSnakeHairHandActivate()
        {
            if (Card.Location != CardLocation.Hand || IsCardEffectNegated())
                return false;


            if ((HasPumpkingInHand() || pumpkingHandEffectAttempted || HasGreatPumpkingOnField())
                && !HasForgotten() && Bot.HasInDeck(CardId.CallOfTheForgotten))
                return DefaultCheckWhetherBotCanSearch();

            if ((_used & Use.UniSend) != 0 && Bot.HasInMonstersZone(Uni, faceUp: true))
                return !HasForgotten() && Bot.HasInDeck(Forgotten) && DefaultCheckWhetherBotCanSearch()
                    && !DefaultCheckWhetherBotWillBeBanished(Card) && CanDefendWithForgotten(Capture(null));

            if (ectoplasmicSearchUsed
                || Bot.HasInHand(CardId.EctoplasmicFortification)
                || !Bot.HasInDeck(CardId.EctoplasmicFortification))
            {
                return false;
            }

            bool ectoplasmicHasStarterTarget =
                (!HasHublotInHand() && Bot.HasInDeck(CardId.Hublot))
                || (HasHublotInHand() && !HasPumpkingInHand()
                    && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts));
            if (!ectoplasmicHasStarterTarget)
                return false;

            DebugRoute("ACCEPT Snakehair hand effect: search Ectoplasmic first");
            return DefaultCheckWhetherBotCanSearch();
        }

        private bool HasPendingTarget(ClientCard target, int source, CardLocation from)
        {
            for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
            {
                var link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer == 0 && link.IsActivateCode(source) && link.HasLocation(from)
                    && link.Targets.Contains(target) && !Duel.NegatedChainIndexList.Contains(i + 1)
                    && !DefaultCheckWhetherCardIsNegated(link.RelatedCard))
                    return true;
            }
            return false;
        }

        private IList<ClientCard> SelectSnakehairTarget(IList<ClientCard> cards)
        {
            // A revival plan can predate the opponent's summon triggers. Stare can
            // still negate a pending field effect, even though its source has activated.
            ClientCard target = GetEnemyFieldPriority(cards, false)
                .Where(c => IsLiveEnemyMonster(c) && c.IsAttack())
                .OrderBy(c => c.IsDisabled() || c.IsShouldNotBeTarget())
                .ThenByDescending(c => Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                    && link.ActivateLocation == Monster && link.RelatedCard == c))
                .ThenBy(c => HasPendingTarget(c, Forgotten, Spell))
                .ThenByDescending(c => c.HasType(CardType.Effect) && !enemyMonstersActivatedThisTurn.Contains(c))
                .ThenByDescending(c => c == pendingSnakehairDisableTarget)
                .FirstOrDefault();
            pendingSnakehairDisableTarget = null;
            return target == null ? null : new[] { target };
        }

        private bool StareOfTheSnakeHairFieldActivate()
        {
            if (Card.Location != CardLocation.MonsterZone || IsCardEffectNegated())
                return false;

            if (pendingSnakehairDisableTarget != null)
            {
                if (IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                    && pendingSnakehairDisableTarget.IsAttack()
                    && !pendingSnakehairDisableTarget.IsShouldNotBeTarget())
                {
                    DebugRoute("ACCEPT Snakehair pre-emptive trigger target="
                        + pendingSnakehairDisableTarget.Id);
                    return true;
                }
                pendingSnakehairDisableTarget = null;
            }

            return Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()
                && !c.IsDisabled() && !c.IsShouldNotBeTarget());
        }
        private bool PumpkingHandActivate()
        {
            if (Card.Location != CardLocation.Hand
                || IsCardEffectNegated()
                || HasConfirmedOpenStateBattleLethal())
            {
                return false;
            }
            if (!HasOpenSpellZone()
                || !HasSettableCallForPumpking()
                || !HasPumpkingDeckSummonTargetInDeck()
                || pumpkingHandEffectAttempted)
            {
                return false;
            }


            if (Duel.Player == 0 && GetOpenMainMonsterZoneCount() < 2)
            {
                DebugRoute("HOLD Pumpking hand effect: need two open Main Monster Zones for Call + Deck summon");
                return false;
            }


            if (summonCount > 0
                && !HasHublotOnField()
                && HasHublotInHand()
                && HasOpenMainMonsterZone())
            {
                return false;
            }

            pumpkingHandEffectAttempted = true;
            pumpkingHandSelectionPending = true;
            pumpkingCallPromptCompleted = false;
            pumpkingDiscardSelfRequired = !HasPumpkingInGrave();
            pendingPumpkingHandCard = Card;
            DebugRoute("ACCEPT Pumpking hand effect: Set Call; discard self="
                + pumpkingDiscardSelfRequired + "; hublotInHand=" + HasHublotInHand());
            DebugCards("HAND WHEN PUMPKING ACCEPTED", Bot.Hand);
            return true;
        }
        private bool PumpkingSummonActivate()
        {
            if (Card.Location != CardLocation.MonsterZone || IsCardEffectNegated())
                return false;
            if (!HasOpenMainMonsterZone() || pumpkingSummonEffectAttempted)
                return false;

            if (Duel.Player == 1)
            {
                bool hasSnakehairLine = Bot.HasInDeck(CardId.StareOfTheSnakeHair)
                    && ((pendingSnakehairDisableTarget != null
                            && IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                            && pendingSnakehairDisableTarget.IsAttack())
                        || Enemy.GetMonsters().Any(ShouldPreemptWithSnakehair));
                bool hasMammothLine = Bot.HasInDeck(CardId.GreatMammothOfTheNetherworld)
                    && ((pendingMammothDestroyTarget != null
                            && CanMammothDestroyTarget(pendingMammothDestroyTarget))
                        || GetMammothPreemptTarget() != null);


                if (!hasSnakehairLine && !hasMammothLine)
                {
                    DebugRoute("HOLD opponent-turn Pumpking: no live Snakehair/Mammoth interaction");
                    return false;
                }

                pumpkingSummonEffectAttempted = true;
                DebugRoute("ACCEPT opponent-turn Pumpking: live interaction available");
                return true;
            }

            pumpkingSummonEffectAttempted = true;
            DebugRoute("ACCEPT revived Pumpking trigger: summon Changshi");
            return true;
        }
        private bool ShouldDelayFoolishForGreatPumpkingSearch()
        {


            if (greatPumpkingSearchWindowPending
                || (greatPumpkingSearchAttempted && !greatPumpkingSearchResolved)
                || (HasGreatPumpkingOnField() && !greatPumpkingSearchResolved))
            {
                return true;
            }


            if (CanTakeProductivePumpkingExtraDeckStep())
                return true;


            return ashReplayLineActive
                && !greatPumpkingSearchResolved
                && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                && GetGreatPumpkingMaterials().Count == 2;
        }

        private bool IsFoolishCandidateAvailable(
            int cardId,
            IEnumerable<ClientCard> candidates = null)
        {
            return candidates == null
                ? Bot.HasInDeck(cardId)
                : candidates.Any(c => c != null && c.IsCode(cardId));
        }

        private bool CanUseFoolishForMissingMezukiBody()
        {
            if (!CanUseEarthMonsterEffects() || !HasOpenMainMonsterZone())
                return false;

            bool hasImmediateLevel6Revive = Bot.Graveyard.Any(c =>
                IsWorthwhileMezukiReviveTarget(c) && IsLevel6Zombie(c));
            if (!hasImmediateLevel6Revive)
                return false;

            return currentStrategicGoal == StrategicGoal.ProduceLevel6Bodies
                || NeedsAdditionalLevel6BodyForCurrentPlan()
                || (IsPumpkingComboInProgress()
                    && !CanTakeProductivePumpkingActionNow());
        }

        private bool CanUseFoolishForMissingEldlich()
        {
            if (!CanUseLightMonsterEffects()
                || !HasOpenMainMonsterZone()
                || !HasUsefulEldlichCost()
                || Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                || Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
            {
                return false;
            }

            return CanStartEldlichRoute() || HasSeriousEnemyProblem();
        }


        private bool CanUseFoolishForDoomkingValue()
        {


            return HasFaceupFieldSpell()
                && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
                && !Bot.HasInMonstersZone(CardId.DoomkingBalerdroch, faceUp: true);
        }

        private bool CanUseFoolishForVampireGrace()
        {
            if (!CanPayVampireGraceCost()
                || !HasVampireGraceRank6Payoff()
                || GetOpenMainMonsterZoneCount() < 2
                || Bot.HasInGraveyard(CardId.VampireGrace)
                || Bot.HasInMonstersZone(CardId.VampireGrace, faceUp: true))
            {
                return false;
            }


            bool armyTrigger = HasFaceupCall()
                && !armySpecialSummonEffectCommittedThisTurn
                && (Bot.HasInHand(CardId.ArmyOfTheHaunted)
                    || Bot.Graveyard.Any(c => c != null
                        && c.IsCode(CardId.ArmyOfTheHaunted)
                        && c.IsCanRevive()));
            bool reverieTrigger = Bot.HasInHand(CardId.OfficiatingReverie)
                && Bot.Hand.Count > 1;
            bool pumpkingTrigger = HasSmallPumpkingOnField()
                && !pumpkingSummonEffectAttempted
                && HasPumpkingDeckSummonTargetInDeck();
            return armyTrigger || reverieTrigger || pumpkingTrigger;
        }

        private int GetFoolishBurialPlannedTargetId(
            IEnumerable<ClientCard> candidates = null)
        {

            if (CanOpenWithBloom() && IsFoolishCandidateAvailable(Bloom, candidates)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, DrawPile)
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea))
                return Bloom;
            if (IsFoolishCandidateAvailable(CardId.Mezuki, candidates)
                && CanUseFoolishForMissingMezukiBody())
            {
                return CardId.Mezuki;
            }

            if (IsFoolishCandidateAvailable(CardId.EldlichTheGoldenLord, candidates)
                && CanUseFoolishForMissingEldlich())
            {
                return CardId.EldlichTheGoldenLord;
            }


            if (IsFoolishCandidateAvailable(CardId.DoomkingBalerdroch, candidates)
                && CanUseFoolishForDoomkingValue())
            {
                return CardId.DoomkingBalerdroch;
            }


            if (IsFoolishCandidateAvailable(CardId.VampireGrace, candidates)
                && CanUseFoolishForVampireGrace())
            {
                return CardId.VampireGrace;
            }

            return 0;
        }

        private string GetFoolishBurialPlanReason(int targetId)
        {
            if (targetId == CardId.Mezuki)
                return "supply missing Level 6 extender";
            if (targetId == CardId.EldlichTheGoldenLord)
                return "supply missing Eldlich route piece";
            if (targetId == CardId.DoomkingBalerdroch)
                return "prepare Doomking self-revive under Field Spell";
            if (targetId == CardId.VampireGrace)
                return "low-priority Grace extender with guaranteed trigger";
            return "no profitable target";
        }

        private bool FoolishBurialActivate()
        {
            if (IsCardEffectNegated() || HasImmediatePumpkingActionPending()
                || eldlichRouteRank10CommitPending)
                return false;

            if (HasConfirmedOpenStateBattleLethal())
            {
                DebugRoute("HOLD Foolish Burial: current open-state board is already lethal");
                return false;
            }

            if (ShouldDelayFoolishForGreatPumpkingSearch())
            {
                DebugRoute("HOLD Foolish Burial: finish Great Pumpking/Army core line first");
                return false;
            }


            if (summonCount > 0 && HasHublotInHand()
                && HasOpenMainMonsterZone() && !ShouldDelayHublotForPumpkingSearch())
            {
                return false;
            }

            selectedFoolishBurialSendId = GetFoolishBurialPlannedTargetId();
            if (selectedFoolishBurialSendId == 0)
            {
                DebugRoute("HOLD Foolish Burial: no missing piece or profitable GY target");
                return false;
            }

            SelectSTPlace(Card, true);
            DebugRoute("ACCEPT Foolish Burial target=" + selectedFoolishBurialSendId
                + " reason=" + GetFoolishBurialPlanReason(selectedFoolishBurialSendId));
            return true;
        }
        private bool HublotSummon()
        {
            if (IsCardEffectNegated() || !HasOpenMainMonsterZone() || summonCount <= 0)
                return false;
            if (ShouldDelayHublotForPumpkingSearch())
                return false;

            RecalculateStrategicPlan("evaluate Hublot Normal Summon");
            if (currentComboRoute != ComboRoute.NormalPumpking)
                return false;

            DebugRoute("ACCEPT Normal Summon Hublot for goal="
                + currentStrategicGoal);
            return true;
        }
        private bool BrickZombieNormalSummon()
        {
            if (Card == null || !IsZombie(Card) || summonCount <= 0
                || !HasOpenMainMonsterZone())
            {
                return false;
            }

            RecalculateStrategicPlan("brick Zombie Normal Summon");
            if (currentStrategicGoal != StrategicGoal.EnableEldlichWithNormalZombie
                || currentComboRoute != ComboRoute.BrickEldlich)
            {
                return false;
            }


            if (!Card.IsCode(CardId.Mezuki, CardId.AshBlossom))
                return false;

            DebugRoute("ACCEPT brick Zombie Normal Summon id=" + Card.Id
                + " to seed Eldlich/Flying Mary");
            return true;
        }

        private bool HublotActivate()
        {
            if (IsCardEffectNegated())
                return false;

            int xyzDescription = Util.GetStringId(Card.Id, 2);
            if (ActivateDescription != xyzDescription)
            {
                DebugRoute("ACCEPT Hublot mill/recover effect");
                return true;
            }


            if (Duel.Player == 1)
            {
                DebugRoute("ACCEPT Hublot opponent-turn Xyz trigger");
                return true;
            }


            SurplusRank6Plan recoveryRank6Plan = GetSurplusRank6Plan();
            if (IsLaterTurnRecoveryState()
                && (recoveryRank6Plan == SurplusRank6Plan.LarsNegate
                    || recoveryRank6Plan == SurplusRank6Plan.SheridanRemoval))
            {
                DebugRoute("HOLD Hublot Xyz trigger: preserve Level 6 pair for generic recovery Rank 6="
                    + recoveryRank6Plan);
                return false;
            }


            if (samuelReviveResolved && HasSamuelOnField()
                && CountFreeLevel6ForGreatPumpking() >= 2)
            {
                DebugRoute("ACCEPT Hublot Xyz trigger after Samuel revive");
                return true;
            }

            if (HasSmallPumpkingOnField() || IsPumpkingComboInProgress())
                return false;

            bool useFallback = Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0
                && CountFreeLevel6ForGreatPumpking() >= 2;
            if (useFallback)
                DebugRoute("ACCEPT Hublot fallback Xyz trigger");
            return useFallback;
        }
        private int GetReverieOverlayReloadScore(ClientCard card)
        {
            if (card == null || card.Controller != 0 || !card.IsFaceup()
                || !card.IsOnField() || !IsZombie(card)
                || !card.HasType(CardType.Xyz))
            {
                return int.MinValue;
            }

            int materials = card.OverlayCount;


            int score = materials == 0 ? 10000 : -materials * 1000;


            if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
                score += Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ? 520 : 360;
            else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
                score += HasOpenMainMonsterZone()
                    && Bot.Graveyard.Any(c => c != null && IsZombie(c) && c.IsCanRevive())
                        ? 500 : 340;
            else if (card.IsCode(CardId.DhampirVampireSheridan))
                score += Enemy.GetMonsterCount() > 0 ? 430 : 220;
            else if (card.IsCode(CardId.WollowFounderOfTheDrudgeDragons))
                score += Enemy.Graveyard.Count > 0 ? 400 : 210;
            else if (card.IsCode(CardId.TheUndyingLegion))
                score += 40;
            else
                score += 180;

            return score;
        }

        private IList<ClientCard> SelectReverieOverlayReloadTarget(
            IList<ClientCard> cards,
            int min,
            int max)
        {
            if (cards == null || min <= 0)
                return null;

            ClientCard target = cards
                .Where(c => GetReverieOverlayReloadScore(c) > int.MinValue)
                .OrderByDescending(GetReverieOverlayReloadScore)
                .ThenBy(c => c.OverlayCount)
                .ThenByDescending(c => c.Attack)
                .FirstOrDefault();
            if (target == null)
                return null;

            int materials = target.OverlayCount;
            DebugRoute("Reverie banished reload target=" + target.Id
                + " materials=" + materials
                + " score=" + GetReverieOverlayReloadScore(target));
            reverieOverlaySelectionPending = false;
            return Util.CheckSelectCount(
                new List<ClientCard> { target }, cards, min, max);
        }

        private int GetCommittedRank10ReservedMainMonsterZones()
        {
            if (!eldlichRouteRank10CommitPending)
                return 0;

            int reserved = 0;
            if (!Bot.HasInMonstersZone(CardId.EldlichTheMadGoldenLord, faceUp: true))
                reserved++;
            if (!Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
                reserved++;
            return reserved;
        }

        private int GetFriendlyChainReservedMainMonsterZones()
        {
            if (!IsFriendlyChainInProgress())
                return 0;

            ClientCard source = Util.GetLastChainCard();
            if (source == null)
                return 0;

            if (source.IsCode(CardId.FallenAngelOfTheGoldenLand))
                return 2;
            if (source.IsCode(CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.CallOfTheHaunted,
                    CardId.ArmyOfTheHaunted,
                    CardId.Mezuki,
                    CardId.EldlichTheGoldenLord,
                    CardId.FlyingMary))
            {
                return 1;
            }

            return 0;
        }

        private int GetReservedMainMonsterZonesForPriorityRoute()
        {
            return Math.Max(GetCommittedRank10ReservedMainMonsterZones(),
                GetFriendlyChainReservedMainMonsterZones());
        }

        private bool HasSurplusMainMonsterZoneForReverie()
        {
            int freeZones = GetOpenMainMonsterZoneCount();
            int reservedZones = GetReservedMainMonsterZonesForPriorityRoute();
            bool available = freeZones - reservedZones > 0;
            if (!available)
            {
                DebugRoute("HOLD Reverie: free MZ=" + freeZones
                    + " reserved for priority route=" + reservedZones);
            }
            return available;
        }

        private bool OfficiatingReverieActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.Hand)
            {
                if (Duel.Player != 0
                    || HasImmediatePumpkingActionPending()
                    || HasConfirmedOpenStateBattleLethal())
                {
                    return false;
                }


                if (Bot.Hand.Count <= 1 || !HasSurplusMainMonsterZoneForReverie())
                    return false;

                if (changshiHandRescueRouteActive
                    && Bot.HasInHand(CardId.ChangshiTheSpiridao))
                {
                    DebugRoute("ACCEPT Reverie rescue: discard Changshi and Special Summon");
                    return true;
                }

                bool pumpkingLineExtender = HasSmallPumpkingOnField()
                    && HasChangshiOnField()
                    && !HasSamuelOnField()
                    && !HasGreatPumpkingOnField();
                if (pumpkingLineExtender)
                {
                    DebugRoute("ACCEPT Reverie from hand after Pumpking/Changshi setup");
                    return true;
                }

                return true;
            }

            if (Card.Location == CardLocation.Grave)
            {
                if (HasConfirmedOpenStateBattleLethal()
                    || !HasSurplusMainMonsterZoneForReverie())
                {
                    return false;
                }

                return Bot.Graveyard.Any(c => c != Card
                    && IsZombie(c)
                    && c.IsCanRevive());
            }

            if (Card.Location == CardLocation.Removed)
            {
                bool canReload = Bot.GetMonsters().Any(c => c.IsFaceup()
                    && IsZombie(c) && c.HasType(CardType.Xyz));
                reverieOverlaySelectionPending = canReload;
                if (canReload)
                    DebugRoute("ACCEPT Reverie banished effect: reload spent Zombie Xyz");
                return canReload;
            }

            return false;
        }
        private bool ArmyOfTheHauntedActivate()
        {
            if (IsCardEffectNegated())
                return false;
            if (eldlichRouteRank10CommitPending)
            {
                DebugRoute("HOLD Army: finish committed Rank 10 first");
                return false;
            }

            // Only the Set effect is a trigger. Some hosts omit its
            // description in an effect-confirmation or chain window.
            bool trigger = ActivateDescription == Util.GetStringId(Army, 1)
                || (ActivateDescription <= 0 && (AI.SelectingEffectYn || CurrentTiming != -1));
            if (trigger)
            {
                if (Card.Location != Grave || (_used & Use.SendArmy) != 0
                    || !HasOpenSpellZone() || !Bot.HasInGraveyard(Haunted)
                    || Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                    || Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true))
                    return false;
                _armySet = Card;
                return true;
            }

            if ((ActivateDescription > 0 && ActivateDescription != Util.GetStringId(Army, 0))
                || (Card.Location != Hand && Card.Location != Grave)
                || !HasUnusedArmySpecialSummonAvailable())
                return false;
            armySpecialSummonEffectCommittedThisTurn = true;
            DebugRoute("ACCEPT Army Special Summon before considering Mezuki");
            return true;
        }

        private bool HasUnusedArmySpecialSummonAvailable()
        {
            if (armySpecialSummonEffectCommittedThisTurn || (_used & Use.ArmySummon) != 0
                || !HasFaceupCall()
                || !HasOpenMainMonsterZone())
            {
                return false;
            }

            bool armyAvailable = Bot.Hand.Any(c => c != null
                    && c.IsCode(CardId.ArmyOfTheHaunted))
                || Bot.Graveyard.Any(c => c != null
                    && c.IsCode(CardId.ArmyOfTheHaunted)
                    && c.IsCanRevive());
            if (!armyAvailable)
                return false;


            if (ashReplayLineActive)
            {
                return HasGreatPumpkingOnField()
                    && greatPumpkingSearchResolved
                    && NeedsAdditionalLevel6BodyForCurrentPlan();
            }

            // Samuel needs a Zombie in the GY before paying the detach cost.
            if (ArmyBridge() && HasSmallPumpkingOnField() && HasChangshiOnField() && !HasSamuelOnField()
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel))
                return false;
            return !HasImmediatePumpkingActionPending()
                && NeedsAdditionalLevel6BodyForCurrentPlan();
        }

        private bool CallOfTheHauntedActivate()
        {
            if (IsCardEffectNegated() || !HasOpenMainMonsterZone())
                return false;
            if (Duel.Player == 0 && Enemy.GetMonsterCount() == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC))
                return false;
            if (Duel.Player == 1 && IsFriendlyChainInProgress())
            {
                DebugRoute("HOLD Call: do not chain to our own effect");
                return false;
            }

            // The core retains BattleStart through damage and the end of the
            // Battle Step. Only count the whole board at the opening window.
            const int battleStart = 0x8, attackDeclaration = 0x1000;
            bool opening = CurrentTiming >= 0 && (CurrentTiming & battleStart) != 0;
            bool declared = CurrentTiming >= 0 && (CurrentTiming & attackDeclaration) != 0;
            bool defend = Duel.Player == 1 && Duel.CurrentChain.Count == 0
                && (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.BattleStep)
                && Card.Location == Spell && Card.IsFacedown() && Bot.GetMonsterCount() == 0
                && Bot.LifePoints > 0
                && ((opening && Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack())
                        .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints)
                    || (declared && Enemy.BattlingMonster != null
                        && Enemy.BattlingMonster.Attack >= Bot.LifePoints));
            List<ClientCard> revivable = Bot.Graveyard
                .Where(c => c.IsMonster() && c.IsCanRevive())
                .Where(c => defend || !HasFaceupFieldSpell()
                    || !c.IsCode(CardId.DoomkingBalerdroch))
                .ToList();
            if (revivable.Count == 0)
            {
                if (HasFaceupFieldSpell()
                    && Bot.HasInGraveyard(CardId.DoomkingBalerdroch))
                {
                    DebugRoute("HOLD Call of the Haunted: Doomking will self-revive under Field Spell");
                }
                return false;
            }

            // Necrovalley can negate the revival after a legal activation.
            // Keep the independent Forgotten response available below.
            if (defend && !Bot.HasInSpellZone((int)Floodgate.Necrovalley, true, true)
                && !Enemy.HasInSpellZone((int)Floodgate.Necrovalley, true, true))
            {
                bool canStopAttack = (_used & Use.HairDisable) == 0
                    && !Bot.HasInSpellZone(_CardId.SkillDrain, true, true)
                    && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                    && !DefaultCheckWhetherCardIdIsNegated(Stare)
                    && Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()
                        && !c.IsDisabled() && !c.IsShouldNotBeTarget());
                ClientCard blocker = revivable.Where(c => c.Attack > 0)
                    .OrderByDescending(c => canStopAttack && c.IsCode(Stare))
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
                if (blocker != null)
                {
                    plannedCallReviveId = blocker.Id;
                    callReviveSelectionPending = true;
                    DebugRoute("ACCEPT Call against direct lethal, revive=" + blocker.Id);
                    return true;
                }
            }

            if (Duel.Player == 0)
            {


                bool pumpkingComboRevive = (callSetByPumpking || (Duel.CurrentChain.Count == 0
                    && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)))
                    && Card.IsFacedown()
                    && HasPumpkingInGrave()
                    && !pumpkingSummonEffectAttempted
                    && GetOpenMainMonsterZoneCount() >= 2
                    && HasPumpkingDeckSummonTargetInDeck();
                if (pumpkingComboRevive)
                {
                    plannedCallReviveId = CardId.PumpkingTheKingOfGraveGhosts;
                    callReviveSelectionPending = true;
                    DebugRoute("ACCEPT Call of the Haunted immediately: revive Pumpking");
                    return true;
                }


                if (Duel.CurrentChain.Count > 0)
                {
                    DebugRoute("HOLD Call lethal/extender: wait for open state");
                    return false;
                }

                ClientCard lethalTarget = GetOwnTurnCallLethalTarget(revivable);
                if (lethalTarget != null)
                {
                    plannedCallReviveId = lethalTarget.Id;
                    callReviveSelectionPending = true;
                    DebugRoute("ACCEPT Call for lethal: revive=" + lethalTarget.Id
                        + " atk=" + lethalTarget.Attack
                        + " enemyLP=" + Enemy.LifePoints);
                    return true;
                }

                if ((_used & Use.UniSend) != 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                    && Card.IsFacedown() && revivable.Any(c => c.IsCode(Uni)) && CanRecoverUni(Capture(null)))
                {
                    plannedCallReviveId = Uni;
                    callReviveSelectionPending = true;
                    return true;
                }

                return false;
            }


            if (Bot.HasInSpellZone(CardId.CallOfTheForgotten, notDisabled: true, faceUp: true)
                && Enemy.GetMonsterCount() > 0 && !activatedThisTurn.Contains(CardId.CallOfTheForgotten))
            {
                ClientCard revive = revivable.OrderByDescending(c => c.IsCode(CardId.StareOfTheSnakeHair)
                    && Enemy.GetFaceupMonsters().Any(m => m.IsAttack())).ThenByDescending(c =>
                    c.IsCode(CardId.GreatMammothOfTheNetherworld)).ThenByDescending(c => c.Attack).First();
                plannedCallReviveId = revive.Id;
                callReviveSelectionPending = true;
                return true;
            }

            if (Duel.CurrentChain.Count == 0 || Duel.LastChainPlayer != 1)
            {
                DebugRoute("HOLD Call: wait for opposing chain");
                return false;
            }

            ClientCard target = GetOpponentTurnCallReviveTarget(revivable);
            if (target == null)
            {
                DebugRoute("HOLD Call: no concrete Snakehair/Mammoth interaction target");
                return false;
            }

            plannedCallReviveId = target.Id;
            callReviveSelectionPending = true;
            DebugRoute("ACCEPT Call on opponent chain: planned revive=" + target.Id);
            return true;
        }
        private bool NeedsAdditionalLevel6BodyForCurrentPlan()
        {
            if (Duel.Player != 0 || HasCorePumpkingEndboard())
                return false;

            int requiredBodies = 0;


            if (ashReplayLineActive || currentComboRoute == ComboRoute.UraraRecovery)
            {
                if (!HasGreatPumpkingOnField() || HasSamuelOnField())
                    return false;

                requiredBodies = 2;
            }
            else if (HasGreatPumpkingOnField() && !HasSamuelOnField())
            {
                requiredBodies = 2;
            }
            else if (HasSamuelOnField() && !HasGreatPumpkingOnField())
            {
                requiredBodies = 2;
            }
            else if (!HasSamuelOnField() && !HasGreatPumpkingOnField()
                && (IsPumpkingComboInProgress()
                    || currentComboRoute == ComboRoute.NormalPumpking))
            {
                requiredBodies = 3;
            }

            if (requiredBodies > 0
                && CountFreeLevel6ForGreatPumpking() < requiredBodies)
            {
                return true;
            }


            return !HasSmallPumpkingOnField()
                && !pumpkingSummonEffectAttempted
                && Bot.Graveyard.Any(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                    && c.IsCanRevive());
        }

        private bool CanMezukiReviveCreateImmediateFollowUp(ClientCard target)
        {
            if (!IsWorthwhileMezukiReviveTarget(target) || !IsLevel6Zombie(target))
                return false;


            if (target.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && !pumpkingSummonEffectAttempted
                && GetOpenMainMonsterZoneCount() >= 2
                && HasPumpkingDeckSummonTargetInDeck())
            {
                return true;
            }


            int resultingFreeLevel6 = CountFreeLevel6ForGreatPumpking() + 1;
            if (resultingFreeLevel6 < 2)
                return false;

            if (HasGreatPumpkingOnField() && !HasSamuelOnField()
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel))
            {
                return true;
            }

            if (HasSamuelOnField() && !HasGreatPumpkingOnField()
                && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing))
            {
                return true;
            }

            return Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                || Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                || Bot.HasInExtra(CardId.DhampirVampireSheridan)
                || Bot.HasInExtra(CardId.EvolzarLars)
                || Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons);
        }

        private bool MezukiActivate()
        {
            if (!CanUseEarthMonsterEffects() || IsCardEffectNegated()
                || eldlichRouteRank10CommitPending)
                return false;
            if (Card.Location != CardLocation.Grave || !HasOpenMainMonsterZone())
                return false;
            if (HasImmediatePumpkingActionPending())
                return false;


            if (HasUnusedArmySpecialSummonAvailable())
            {
                DebugRoute("HOLD Mezuki: unused Army Special Summon must resolve first");
                return false;
            }

            RecalculateStrategicPlan("evaluate Mezuki Level 6 extension");
            if (!NeedsAdditionalLevel6BodyForCurrentPlan())
            {
                DebugRoute("HOLD Mezuki: current plan does not need another Level 6 body");
                return false;
            }

            bool hasLevel6Target = Bot.Graveyard.Any(c => c != Card
                && CanMezukiReviveCreateImmediateFollowUp(c));
            if (!hasLevel6Target)
            {
                DebugRoute("HOLD Mezuki: no revive target has an immediate follow-up");
                return false;
            }

            mezukiReviveSelectionPending = true;
            mezukiLevel6ExtensionPending = true;
            DebugRoute("ACCEPT Mezuki: revive completes an executable follow-up");
            return true;
        }

        private bool VampireGraceActivate()
        {
            if (eldlichRouteRank10CommitPending)
                return false;


            if (IsCardEffectNegated()
                || Card.Location != CardLocation.Grave
                || vampireGraceReviveCommittedThisTurn
                || Duel.Player != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || !CanPayVampireGraceCost()
                || !HasOpenMainMonsterZone()
                || !HasVampireGraceRank6Payoff())
            {
                return false;
            }


            if (CountFreeLevel6ForGreatPumpking() < 1)
            {
                DebugRoute("HOLD Vampire Grace: paid revive has no immediate Rank 6 partner");
                return false;
            }

            vampireGraceReviveCommittedThisTurn = true;
            vampireGraceRouteActive = true;
            DebugRoute("ACCEPT Vampire Grace GY revive: immediate Level 6 pair available");
            return true;
        }
        private bool TributeArmyForChangshi()
        {
            // With Army as the only tribute, the normal tribute prompt needs
            // no queued selection. Its GY Set and self-revival are independent.
            if (_disconnected || Duel.Player != 0 || Card.Controller != 0 || Card.Location != Hand
                || Bot.GetMonsterCount() != 1 || !Bot.HasInMonstersZone(Army, faceUp: true)
                || !HasFaceupCall() || HasConfirmedOpenStateBattleLethal() || !ValidateDeck())
                return false;
            Position p = Capture(null);
            return !p.Field[0].Stolen && !p.Spent(Use.Normal | Use.Mill | Use.ArmySummon)
                && !p.Rules.Banish && !p.Rules.Drain && !p.Rules.Winda
                && !p.Rules.Maxx && !p.Rules.Purulia && !p.Rules.Meowls && !p.Rules.Fuwalos
                && p.CanUse(Army) && p.CanSpecial(Army, Grave) && p.CanUse(Changshi) && Mills(p, Changshi).Any()
                && (p.Extra.Contains(Great) && p.CanSpecial(Great, Extra)
                    || p.Extra.Contains(Samuel) && p.CanSpecial(Samuel, Extra));
        }

        private bool ChangshiTheSpiridaoActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.MonsterZone)
            {
                if (Duel.Player != 0 || changshiMillAttempted)
                    return false;
                if (!HasChangshiDeckTargetAvailable())
                {
                    DebugRoute("HOLD Changshi mill: no known Zombie remains in Deck; preserve hand");
                    return false;
                }
                changshiMillAttempted = true;
                DebugRoute("ACCEPT Changshi mill from Deck only");
                return true;
            }

            if (Card.Location == CardLocation.Removed)
                return HasOpenMainMonsterZone() && Bot.Graveyard.Any(c => IsZombie(c));

            return false;
        }

        private bool EldlichTheGoldenLordActivate()
        {
            if (!CanUseLightMonsterEffects() || IsCardEffectNegated())
                return false;

            bool hasHandSpellTrapCost = Bot.Hand.Any(c => c != Card
                && (c.IsSpell() || c.IsTrap()));

            if (Card.Location == CardLocation.Hand)
            {
                if (HasConfirmedOpenStateBattleLethal())
                    return false;

                bool canActivate = hasHandSpellTrapCost
                    && GetEnemyFieldPriority().Count > 0;
                if (!canActivate)
                    return false;

                eldlichHandSelectionPending = true;
                eldlichHandCostPromptCompleted = false;
                DebugRoute("ACCEPT Eldlich hand effect: enemy-only field target");
                return true;
            }

            if (Card.Location == CardLocation.Grave)
            {
                if (HasConfirmedOpenStateBattleLethal())
                {
                    DebugRoute("HOLD Eldlich GY effect: current board is already lethal");
                    return false;
                }

                if (CanTakeProductivePumpkingActionNow())
                {
                    DebugRoute("HOLD Eldlich GY effect: finish available Hublot/Pumpking action first");
                    return false;
                }


                ClientCard exactCost = GetBestEldlichGraveFieldCost();
                // The tactical fallback also needs a legal summon from hand
                // before spending the last interruption on recovery.
                if (exactCost != null && exactCost.IsCode(CardId.InfiniteImpermanence)
                    && !Capture(null).CanSpecial(Lord, Hand))
                    exactCost = null;
                if (!HasOpenMainMonsterZone() || exactCost == null)
                {
                    pendingEldlichGraveFieldCost = null;
                    DebugRoute("HOLD Eldlich GY effect: no whitelisted field cost");
                    return false;
                }

                pendingEldlichGraveFieldCost = exactCost;
                DebugRoute("COMMIT Eldlich GY cost instance=" + exactCost.Id
                    + " seq=" + exactCost.Sequence);
                return true;
            }

            return false;
        }

        private bool GreatMammothActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (pendingMammothDestroyTarget != null)
            {
                if (CanMammothDestroyTarget(pendingMammothDestroyTarget))
                {
                    DebugRoute("ACCEPT Mammoth pre-emptive trigger target="
                        + pendingMammothDestroyTarget.Id);
                    return true;
                }
                DebugRoute("CANCEL Mammoth target: protected, untargetable, or left field");
                pendingMammothDestroyTarget = null;
            }

            ClientCard target = GetMammothPreemptTarget();
            if (target == null)
            {
                DebugRoute("HOLD Mammoth: no destructible meaningful target");
                return false;
            }

            pendingMammothDestroyTarget = target;
            DebugRoute(Duel.Player == 1
                ? "ACCEPT Mammoth opponent-turn trigger target=" + target.Id
                : "ACCEPT Mammoth own-turn trigger target=" + target.Id);
            return true;
        }


        private bool PumpkingGreatGhostKingSummon()
        {

            if (ShouldHoldRank6ForFlyingMaryRank10())
            {
                DebugRoute("HOLD Great Pumpking: finish Flying Mary Rank 10 line first");
                return false;
            }

            RecalculateStrategicPlan("evaluate Great Pumpking Xyz");

            if (ashReplayLineActive)
            {
                if (!Bot.HasInGraveyard(CardId.AshBlossom) || HasGreatPumpkingOnField())
                    return false;

                List<ClientCard> replayMaterials = GetGreatPumpkingMaterials();
                if (replayMaterials.Count != 2)
                    return false;

                AI.SelectMaterials(replayMaterials);
                DebugRoute("ACCEPT Urara-route Great Pumpking: Hublot + small Pumpking");
                return true;
            }


            List<ClientCard> comboMaterials = GetGreatPumpkingMaterials();
            if (comboMaterials.Count == 2)
            {
                AI.SelectMaterials(comboMaterials);
                DebugRoute(changshiHandRescueRouteActive
                    ? "ACCEPT rescue Great Pumpking: linked Level 6 + Level 6"
                    : IsVampireGraceRouteLive()
                        ? "ACCEPT Vampire Grace route Great Pumpking: linked Level 6 + Level 6"
                        : "ACCEPT normal-route Great Pumpking after Samuel revive");
                return true;
            }


            List<ClientCard> plannedSamuelMaterials = GetSamuelMaterials();
            bool samuelRouteAvailable = plannedSamuelMaterials.Count == 2
                && CanNormalSamuelFirstReachGreatPumpking(plannedSamuelMaterials);
            if (samuelRouteAvailable && !HasSamuelOnField())
                return false;

            List<ClientCard> fallback = GetRank6Materials(true).Take(2).ToList();
            if (fallback.Count != 2)
                return false;

            AI.SelectMaterials(fallback);
            DebugRoute("ACCEPT fallback Great Pumpking; prevent end-phase pass");
            return true;
        }

        private bool CanAttackAfterUni(ClientCard card)
        {
            return (_used & Use.ZombieAttack) == 0 || IsZombie(card);
        }

        private int GetPotentialAttackContribution(ClientCard card)
        {
            if (card == null || !card.IsFaceup() || card.Attacked || card.Attack <= 0 || !CanAttackAfterUni(card))
                return 0;
            if (card.IsAttack())
                return card.Attack;

            // Newly summoned defenders cannot normally change position. Count
            // a defender only when the current menu offers that exact card.
            return card.IsDefense() && BattlePhaseIsAvailableThisTurn() && Duel.MainPhase != null
                && Duel.MainPhase.ReposableCards.Contains(card) ? card.Attack : 0;
        }

        private int GetPotentialDirectBattleDamage(
            IEnumerable<ClientCard> excluded = null)
        {
            HashSet<ClientCard> excludedSet = excluded == null
                ? new HashSet<ClientCard>()
                : new HashSet<ClientCard>(excluded.Where(c => c != null));
            return Bot.GetMonsters()
                .Where(c => c != null && !excludedSet.Contains(c))
                .Sum(GetPotentialAttackContribution);
        }

        private bool HasConfirmedLethalWithoutRank6Overlay()
        {
            return BattlePhaseIsAvailableThisTurn()
                && Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0
                && GetPotentialDirectBattleDamage() >= Enemy.LifePoints;
        }

        private ClientCard GetSheridanSurplusRemovalTarget()
        {
            return GetEnemyFieldPriority(
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).ToList(),
                    true)
                .FirstOrDefault(c => c != null
                    && c.Controller == 1
                    && c.IsOnField()
                    && c.IsFaceup());
        }

        private bool WouldWollowPowerMatter(List<ClientCard> materials)
        {
            if (materials == null || materials.Count != 2
                || Enemy.Graveyard.Count <= 0)
            {
                return false;
            }

            NamedCard wollowData = NamedCard.Get(
                CardId.WollowFounderOfTheDrudgeDragons);
            int wollowBaseAttack = wollowData == null ? 0 : wollowData.Attack;
            int boost = Enemy.Graveyard.Count * 100;
            List<ClientCard> remainingAttackers = Bot.GetMonsters()
                .Where(c => c != null
                    && !materials.Contains(c)
                    && GetPotentialAttackContribution(c) > 0)
                .ToList();

            int currentDamage = GetPotentialDirectBattleDamage();
            int materialDamage = materials.Sum(GetPotentialAttackContribution);
            int projectedDamage = currentDamage - materialDamage
                + wollowBaseAttack
                + boost * (remainingAttackers.Count + 1);


            if (BattlePhaseIsAvailableThisTurn()
                && Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0
                && currentDamage < Enemy.LifePoints
                && projectedDamage >= Enemy.LifePoints)
            {
                return true;
            }


            int enemyPower = Enemy.GetMonsters()
                .Where(c => c != null && c.IsFaceup())
                .Select(c => c.GetDefensePower())
                .DefaultIfEmpty(0)
                .Max();
            int currentPower = Bot.GetMonsters()
                .Where(c => c != null)
                .Select(GetPotentialAttackContribution)
                .DefaultIfEmpty(0)
                .Max();
            int projectedPower = Math.Max(
                wollowBaseAttack + boost,
                remainingAttackers
                    .Select(c => c.Attack + boost)
                    .DefaultIfEmpty(0)
                    .Max());
            return enemyPower > 0
                && currentPower <= enemyPower
                && projectedPower > enemyPower;
        }

        private SurplusRank6Plan GetSurplusRank6Plan()
        {
            List<ClientCard> materials = GetRank6Materials(false)
                .Take(2)
                .ToList();
            if (materials.Count != 2)
                return SurplusRank6Plan.None;


            if (HasConfirmedLethalWithoutRank6Overlay())
                return SurplusRank6Plan.None;


            if (Bot.HasInExtra(CardId.DhampirVampireSheridan)
                && GetSheridanSurplusRemovalTarget() != null)
            {
                return SurplusRank6Plan.SheridanRemoval;
            }


            if (IsLaterTurnRecoveryState()
                && Bot.HasInExtra(CardId.EvolzarLars))
            {
                return SurplusRank6Plan.LarsNegate;
            }


            if (Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons)
                && WouldWollowPowerMatter(materials))
            {
                return SurplusRank6Plan.WollowPower;
            }


            return Bot.HasInExtra(CardId.EvolzarLars)
                ? SurplusRank6Plan.LarsNegate
                : SurplusRank6Plan.None;
        }

        private bool DhampirVampireSheridanSummon()
        {

            if (ShouldHoldRank6ForFlyingMaryRank10()
                || ShouldHoldGenericRank6ForPumpkingCombo()
                || GetSurplusRank6Plan() != SurplusRank6Plan.SheridanRemoval)
            {
                return false;
            }

            ClientCard target = GetSheridanSurplusRemovalTarget();
            if (target == null || !SelectRank6Materials(zombiesOnly: false))
                return false;

            DebugRoute("ACCEPT surplus Rank 6 Sheridan: remove enemy card id="
                + target.Id);
            return true;
        }

        private bool OfficiatorOfDoomSamuelSummon()
        {

            if (ShouldHoldRank6ForFlyingMaryRank10())
                return false;

            RecalculateStrategicPlan("evaluate Samuel Xyz");
            if (ashReplayLineActive
                && currentComboRoute != ComboRoute.UraraRecovery)
            {
                return false;
            }
            if (!ashReplayLineActive
                && currentComboRoute != ComboRoute.NormalPumpking)
            {
                return false;
            }

            if (ashReplayLineActive)
            {
                if (!HasGreatPumpkingOnField() || !Bot.HasInGraveyard(CardId.AshBlossom))
                    return false;
            }
            else if (!IsVampireGraceRouteLive()
                && !Bot.Graveyard.Any(c => IsZombie(c) && c.IsCanRevive()))
            {
                return false;
            }

            List<ClientCard> materials = GetSamuelMaterials();
            if (materials.Count != 2)
                return false;

            bool changshiRescueSamuel = changshiHandRescueRouteActive
                && HasGreatPumpkingOnField()
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
                && materials.Count == 2;
            bool vampireGraceSamuel = IsVampireGraceRouteLive()
                && HasGreatPumpkingOnField()
                && materials.Count == 2;

            if (!ashReplayLineActive
                && !changshiRescueSamuel
                && !vampireGraceSamuel
                && !CanNormalSamuelFirstReachGreatPumpking(materials))
            {
                DebugRoute("HOLD Samuel summon: would leave fewer than two Level 6 bodies for Great Pumpking");
                return false;
            }

            AI.SelectMaterials(materials);
            DebugRoute(changshiRescueSamuel
                ? "ACCEPT rescue Samuel: remaining Level 6 + Level 6; revive Changshi next"
                : vampireGraceSamuel
                    ? "ACCEPT Vampire Grace route Samuel: remaining Level 6 + Level 6"
                    : "ACCEPT Xyz Samuel with " + materials[0].Id + "," + materials[1].Id);
            return true;
        }

        private bool EvolzarLarsSummon()
        {
            if (ShouldHoldRank6ForFlyingMaryRank10()
                || ShouldHoldGenericRank6ForPumpkingCombo()
                || GetSurplusRank6Plan() != SurplusRank6Plan.LarsNegate)
            {
                return false;
            }

            if (!SelectRank6Materials(zombiesOnly: false))
                return false;

            DebugRoute("ACCEPT surplus Rank 6 Lars: non-lethal board needs next-turn negate");
            return true;
        }

        private bool WollowSummon()
        {

            if (ShouldHoldRank6ForFlyingMaryRank10()
                || ShouldHoldGenericRank6ForPumpkingCombo()
                || GetSurplusRank6Plan() != SurplusRank6Plan.WollowPower)
            {
                return false;
            }

            if (!SelectRank6Materials(zombiesOnly: false))
                return false;

            DebugRoute("ACCEPT surplus Rank 6 Wollow: graveyard boost changes battle math");
            return true;
        }

        private bool TheUndyingLegionSummon()
        {
            if (ShouldHoldRank6ForFlyingMaryRank10())
                return false;

            if (changshiHandRescueRouteActive
                && !changshiHandRescueEldlichLoaded)
            {
                if (CanContinueChangshiHandRescueBeforeUndying())
                {
                    DebugRoute("HOLD Undying: finish Samuel -> Changshi -> Eldlich rescue line");
                    return false;
                }

                DebugRoute("RELEASE Changshi-hand rescue: no executable pre-Undying step remains");
                changshiHandRescueRouteActive = false;
            }

            List<ClientCard> bases = GetUndyingOverlayBases();
            if (bases.Count == 0)
            {
                DebugRoute("HOLD Undying summon: no legal Rank 6 Zombie Xyz base with material");
                return false;
            }

            ClientCard samuel = bases.FirstOrDefault(c =>
                c.IsCode(CardId.OfficiatorOfDoomSamuel));
            if (samuel != null
                && !samuelFieldEffectCommittedThisTurn)
            {
                ClientCard valueTarget = GetSamuelOwnTurnValueReviveTarget(
                    Bot.Graveyard.Where(c => c != samuel));
                if (valueTarget != null)
                {
                    DebugRoute("HOLD Undying: Samuel still has profitable revive target="
                        + valueTarget.Id);
                    return false;
                }
            }

            ClientCard sheridan = bases.FirstOrDefault(c =>
                c.IsCode(CardId.DhampirVampireSheridan));
            if (sheridan != null
                && !sheridanRemovalAttemptedThisTurn
                && GetSheridanSurplusRemovalTarget() != null)
            {
                DebugRoute("HOLD Undying: Sheridan still has a live removal target");
                return false;
            }

            ClientCard greatPumpking = bases.FirstOrDefault(c =>
                c.IsCode(CardId.PumpkingTheGreatGhostKing));
            if (greatPumpking != null
                && HasSafeGreatPumpkingBounceTarget()
                && !greatPumpkingBounceAttempted)
            {


                return false;
            }

            if (ashReplayLineActive
                && !Bot.HasInHand(CardId.AshBlossom)
                && !greatPumpkingBounceAttempted)
            {
                return false;
            }

            ClientCard baseXyz = greatPumpking ?? bases
                .Where(c => !c.IsCode(CardId.PumpkingTheGreatGhostKing)
                    || greatPumpkingBounceAttempted
                    || !HasSafeGreatPumpkingBounceTarget())
                .OrderBy(c => c.OverlayCount)
                .ThenBy(GetMaterialValue)
                .FirstOrDefault();
            if (baseXyz == null)
                return false;

            AI.SelectMaterials(new List<ClientCard> { baseXyz });
            DebugRoute("ACCEPT overlay Undying on loaded Rank 6 base="
                + baseXyz.Id + " materials=" + baseXyz.OverlayCount);
            return true;
        }

        private bool VarudrasSummon()
        {
            if (!eldlichRouteRank10CommitPending)
                RecalculateStrategicPlan("evaluate Varudras extension");

            if (zombieLockedThisTurn || !Bot.HasInExtra(CardId.Varudras))
                return false;

            List<ClientCard> materials = GetRank10Materials();
            if (materials.Count != 2)
            {
                if (eldlichRouteRank10CommitPending)
                    DebugRoute("HOLD committed Rank 10: waiting for second Level 10 body");
                return false;
            }

            if (!eldlichRouteRank10CommitPending && !CanBuildSurplusVarudras())
                return false;

            AI.SelectMaterials(materials);
            DebugRoute("ACCEPT Varudras: consume ready Level 10 pair before any other action");
            return true;
        }

        private bool FallenAngelSummon()
        {

            if (zombieLockedThisTurn
                || !CanUseLightMonsterEffects()
                || HasConfirmedOpenStateBattleLethal())
            {
                return false;
            }
            if (CanTakeProductivePumpkingExtraDeckStep())
            {
                DebugRoute("HOLD Fallen Angel: complete available Great Pumpking/Pumpking action first");
                return false;
            }
            if (!HasEldlichRouteExtraDeck() || !HasEldlichLinkSeedOnField())
                return false;


            ClientCard eldlich = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                && c.IsCode(CardId.EldlichTheGoldenLord));
            if (eldlich == null)
                return false;

            AI.SelectMaterials(new List<ClientCard> { eldlich }, HintMsg.Release);
            eldlichRouteActive = true;
            SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
                ComboRoute.EldlichRank10, "Fallen Angel accepted");
            DebugRoute("ACCEPT Fallen Angel: reserve board for Flying Mary Rank 10 route");
            return true;
        }

        private int GetProjectedOpenMainMonsterZonesAfterFlyingMary(
            IList<ClientCard> materials)
        {
            int projected = GetOpenMainMonsterZoneCount();
            if (materials != null)
            {
                projected += materials.Count(c => c != null
                    && c.Location == CardLocation.MonsterZone
                    && c.Sequence < 5);
            }

            ClientCard emzOccupant = Bot.GetMonsters().FirstOrDefault(IsInExtraMonsterZone);
            bool maryCanUseEmz = emzOccupant == null
                || (materials != null && materials.Contains(emzOccupant));
            if (!maryCanUseEmz)
                projected--;

            return projected;
        }

        private bool HasFlyingMaryRank10FollowupZoneCapacity(
            IList<ClientCard> materials)
        {
            int projected = GetProjectedOpenMainMonsterZonesAfterFlyingMary(materials);
            if (projected >= 2)
                return true;

            DebugRoute("HOLD Flying Mary Rank 10 commit: projected free MZ="
                + projected + " need=2 for Mad Golden + Eldlich");
            return false;
        }

        private bool FlyingMaryEldlichRouteSummon()
        {

            if (!eldlichRouteActive || !HasRecoverableEldlichForFlyingMary())
                return false;

            List<ClientCard> materials = GetFlyingMaryEldlichMaterials();
            if (materials.Count != 2
                || !HasFlyingMaryRank10FollowupZoneCapacity(materials)
                || HasConfirmedOpenStateBattleLethal())
            {
                return false;
            }

            AI.SelectMaterials(materials);
            eldlichRouteRank10CommitPending = true;
            DebugRoute("ACCEPT Flying Mary Eldlich route: hard-lock Rank 10 finish");
            return true;
        }

        private List<ClientCard> GetFlyingMaryPumpkingResetMaterials()
        {


            if (Duel.Player != 0 || Duel.Turn <= 2
                || pumpkingSummonEffectAttempted || pumpkingSummonEffectResolved
                || !HasOpenSpellZone())
            {
                return new List<ClientCard>();
            }

            ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && IsZombie(c));
            if (pumpking == null)
                return new List<ClientCard>();

            ClientCard spentPartner = Bot.GetMonsters()
                .Where(c => c != null && c != pumpking
                    && IsAllowedZombieLinkMaterial(c)
                    && (IsSpentZombieXyz(c) || IsDeltaToken(c)))
                .OrderBy(GetZombieLinkMaterialValue)
                .ThenBy(GetMaterialValue)
                .ThenBy(c => c.Attack)
                .FirstOrDefault();
            if (spentPartner == null)
                return new List<ClientCard>();

            return new List<ClientCard> { spentPartner, pumpking };
        }

        private bool FlyingMarySummon()
        {

            if (eldlichRouteRank10CommitPending)
            {
                DebugRoute("HOLD generic Flying Mary: finish committed Rank 10 first");
                return false;
            }

            if (HasConfirmedOpenStateBattleLethal())
                return false;

            if (!eldlichRouteRank10CommitPending
                && ShouldPreferVampireSuckerOverFlyingMary())
            {
                DebugRoute("HOLD Flying Mary: Vampire Sucker should precede Eldlich revival");
                return false;
            }

            List<ClientCard> pumpkingResetMaterials =
                GetFlyingMaryPumpkingResetMaterials();
            if (pumpkingResetMaterials.Count == 2)
            {
                AI.SelectMaterials(pumpkingResetMaterials);
                DebugRoute("ACCEPT Flying Mary board reset: spent Zombie Xyz + Pumpking");
                return true;
            }


            if (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
            {
                List<ClientCard> eldlichMaterials = GetFlyingMaryEldlichMaterials();
                if (eldlichMaterials.Count == 2)
                {
                    AI.SelectMaterials(eldlichMaterials);
                    return true;
                }
            }


            if (Duel.Turn >= 2 && Bot.HasInGraveyard(CardId.PumpkingTheKingOfGraveGhosts))
            {
                List<ClientCard> materials = GetLinkZombieMaterials()
                    .Take(2)
                    .ToList();
                if (materials.Count == 2)
                {
                    AI.SelectMaterials(materials);
                    return true;
                }
            }

            return false;
        }

        private bool VampireSuckerSummon()
        {
            if (ShouldHoldRank6ForFlyingMaryRank10())
            {
                DebugRoute("HOLD Vampire Sucker: finish committed Flying Mary Rank 10 line");
                return false;
            }


            if (!ShouldPreferVampireSuckerOverFlyingMary())
            {
                DebugRoute("HOLD Vampire Sucker: no safe draw/recovery bridge");
                return false;
            }

            List<ClientCard> drawMaterials = GetVampireSuckerMaterialPlan();
            if (drawMaterials.Count != 2)
                return false;

            AI.SelectMaterials(drawMaterials);
            DebugRoute(IsLaterTurnRecoveryState()
                ? "ACCEPT Vampire Sucker: recovery draw bridge before generic Flying Mary"
                : "ACCEPT Vampire Sucker: protected board plus disposable materials");
            return true;
        }


        private bool PumpkingGreatGhostKingActivate()
        {
            if (IsCardEffectNegated())
                return false;

            int searchDescription = Util.GetStringId(CardId.PumpkingTheGreatGhostKing, 1);
            int bounceDescription = Util.GetStringId(CardId.PumpkingTheGreatGhostKing, 2);
            bool explicitBounce = ActivateDescription == bounceDescription;
            bool searchWindow = ActivateDescription == searchDescription
                || (greatPumpkingSearchWindowPending && !explicitBounce);


            if (searchWindow && !greatPumpkingSearchAttempted
                && !greatPumpkingSearchResolved)
            {
                greatPumpkingSearchAttempted = true;
                greatPumpkingSearchWindowPending = false;
                DebugRoute("ACCEPT Great Pumpking on-summon search; desc="
                    + ActivateDescription);
                return true;
            }

            if (explicitBounce)
            {


                if (ashReplayLineActive
                    && !Bot.HasInMonstersZone(CardId.AshBlossom, faceUp: true))
                {
                    return false;
                }
                if (greatPumpkingBounceAttempted || !HasSafeGreatPumpkingBounceTarget())
                    return false;
                greatPumpkingBounceAttempted = true;
                DebugRoute("ACCEPT Great Pumpking bounce");
                return true;
            }

            return false;
        }

        private bool DhampirVampireSheridanActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.MonsterZone
                && Card.OverlayCount > 0
                && GetSheridanSurplusRemovalTarget() != null)
            {
                sheridanRemovalAttemptedThisTurn = true;
                DebugRoute("ACCEPT Sheridan removal before any Undying overlay");
                return true;
            }


            return Card.Location == CardLocation.Grave
                && HasOpenMainMonsterZone()
                && Enemy.Graveyard.Any(c => c.IsMonster());
        }

        private bool OfficiatorOfDoomSamuelActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.Grave)
            {
                bool hasRecycleTarget = Bot.Graveyard.Any(c => c.IsMonster())
                    || Enemy.Graveyard.Any(c => c.IsMonster());
                samuelGraveRecycleSelectionPending = hasRecycleTarget;
                return hasRecycleTarget;
            }

            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Card.OverlayCount <= 0 || !HasOpenMainMonsterZone())
                return false;

            List<ClientCard> reviveTargets = Bot.Graveyard
                .Where(c => c != Card && IsZombie(c) && c.IsCanRevive())
                .ToList();
            if (reviveTargets.Count == 0)
                return false;

            if (Duel.Player == 1)
            {
                InterruptPlan plan = BuildSamuelOpponentPlan();
                if (plan == null)
                {
                    DebugRoute("HOLD Samuel: no reactive/pre-emptive plan");
                    return false;
                }

                CommitSamuelInterruptPlan(plan);
                return true;
            }

            ClientCard ownTurnValueTarget = null;

            if (ArmyBridge() && Card.Overlays.Contains(CardId.PumpkingTheKingOfGraveGhosts))
            {
                plannedSamuelReviveId = CardId.PumpkingTheKingOfGraveGhosts;
                samuelOwnTurnValueRevivePending = true;
                samuelReviveSelectionPending = true;
                samuelFieldEffectCommittedThisTurn = true;
                return true;
            }

            if (changshiHandRescueRouteActive
                && !changshiHandRescueEldlichLoaded)
            {
                ownTurnValueTarget = reviveTargets.FirstOrDefault(c => c != null
                    && c.IsCode(CardId.ChangshiTheSpiridao));
                if (ownTurnValueTarget == null)
                {
                    DebugRoute("HOLD rescue Samuel: Changshi is not a legal revive target");
                    return false;
                }
            }


            else if (ashReplayLineActive)
            {
                if (!reviveTargets.Any(c => c.IsCode(CardId.AshBlossom)))
                {
                    DebugRoute("HOLD Samuel revive: Urara route has no legal Ash target");
                    return false;
                }
            }
            else
            {
                bool completesGreatPumpking = CountFreeLevel6ForGreatPumpking() >= 1
                    && reviveTargets.Any(c => IsLevel6Zombie(c)
                        && !c.IsCode(CardId.AshBlossom));
                if (!completesGreatPumpking)
                {
                    ownTurnValueTarget = GetSamuelOwnTurnValueReviveTarget(
                        reviveTargets, commitFollowUpTarget: true);
                    if (ownTurnValueTarget == null)
                    {
                        DebugRoute("HOLD Samuel revive: no profitable own-turn value target");
                        return false;
                    }
                }
            }

            pendingInterruptMode = InterruptMode.Hold;
            plannedSamuelReviveId = ownTurnValueTarget != null
                ? ownTurnValueTarget.Id : 0;
            plannedSamuelReviveResolved = false;
            samuelOpponentNegatePending = false;
            samuelNegateTarget = null;
            samuelReviveSelectionPending = true;
            samuelOwnTurnValueRevivePending = ownTurnValueTarget != null;
            samuelFieldEffectCommittedThisTurn = true;
            selectedSamuelReviveId = 0;
            DebugRoute(changshiHandRescueRouteActive
                && ownTurnValueTarget != null
                && ownTurnValueTarget.IsCode(CardId.ChangshiTheSpiridao)
                    ? "ACCEPT rescue Samuel revive: lock Changshi target"
                : ashReplayLineActive
                    ? "ACCEPT Samuel revive: lock Ash Blossom target"
                    : ownTurnValueTarget != null
                        ? "ACCEPT Samuel revive before Undying: value target="
                            + ownTurnValueTarget.Id
                        : "ACCEPT Samuel revive: Level 6 continuation");
            return true;
        }

        private bool WollowActivate()
        {
            if (IsCardEffectNegated() || Enemy.Graveyard.Count == 0
                || IsFriendlyChainInProgress())
            {
                return false;
            }

            int desc = ActivateDescription;
            bool shuffleEffect = desc == Util.GetStringId(
                CardId.WollowFounderOfTheDrudgeDragons, 0);
            bool summonOrSetEffect = desc == Util.GetStringId(
                CardId.WollowFounderOfTheDrudgeDragons, 1);

            if (shuffleEffect && Card.OverlayCount < 1)
                return false;
            if (summonOrSetEffect
                && (Card.OverlayCount < 2 || !HasOpenMainMonsterZone()))
            {
                return false;
            }

            ClientCard lastChainCard = Duel.CurrentChain.Count > 0
                && Duel.LastChainPlayer == 1
                ? Util.GetLastChainCard()
                : null;
            bool chainTargetsEnemyGraveMonster = Duel.CurrentChain.Count > 0
                && Duel.LastChainPlayer == 1
                && Duel.ChainTargets.Any(c => c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.Grave
                    && c.IsMonster());
            bool reactingToEnemyGrave = lastChainCard != null
                && (lastChainCard.Location == CardLocation.Grave
                    || lastChainCard.Location == CardLocation.Removed
                    || chainTargetsEnemyGraveMonster);
            bool lateWindow = Duel.Phase >= DuelPhase.Main2;


            if (chainTargetsEnemyGraveMonster && summonOrSetEffect)
            {
                DebugRoute("HOLD Wollow summon/set mode: wait for graveyard-interrupt option");
                return false;
            }


            bool shouldActivate = reactingToEnemyGrave || lateWindow;
            DebugRoute(shouldActivate
                ? chainTargetsEnemyGraveMonster
                    ? "ACCEPT Wollow: intercept announced enemy GY revival target"
                    : "ACCEPT Wollow at reactive/late window"
                : "HOLD Wollow: preserve Quick Effect for meaningful timing");
            return shouldActivate;
        }

        private bool TheUndyingLegionActivate()
        {
            if (IsCardEffectNegated() || Duel.Player != 1 || Card.OverlayCount == 0
                || Card.OverlayCount == 1 && NamedCard.Get(Card.Overlays.First())?.HasType(CardType.Xyz) != true)
                return false;
            if (IsFriendlyChainInProgress())
            {
                DebugRoute("HOLD Undying: do not chain to our own effect");
                return false;
            }
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;

            ClientCard target = GetUndyingReactiveTarget();
            if (target == null)
            {
                DebugRoute("HOLD Undying: wait for a meaningful opposing chain");
                return false;
            }

            pendingUndyingTarget = target;
            DebugRoute("ACCEPT Undying reactive attach target=" + target.Id
                + " location=" + target.Location);
            return true;
        }


        private bool FallenAngelActivate()
        {
            bool activate = Card.Location == CardLocation.Grave && !IsCardEffectNegated();
            if (activate && eldlichRouteRank10CommitPending)
                DebugRoute("ACCEPT Fallen Angel GY trigger: summon Mad Golden for Rank 10 line");
            return activate;
        }

        private bool IsMadGoldenControlTargetSafe(ClientCard target)
        {
            if (target == null
                || target.Controller != 1
                || target.Location != CardLocation.MonsterZone
                || !target.IsFaceup()
                || target.IsShouldNotBeTarget()
                || target.IsMonsterInvincible())
            {
                return false;
            }


            bool protectedDarkMagician = target.CurrentCode == CardId.DarkMagician
                && Enemy.GetSpells().Any(c => c != null
                    && c.IsFaceup()
                    && !c.IsDisabled()
                    && c.IsCode(CardId.EternalSoul));
            return !protectedDarkMagician;
        }

        private ClientCard GetMadGoldenSafeControlTarget(
            IEnumerable<ClientCard> source = null)
        {
            return (source ?? Enemy.GetMonsters())
                .Where(IsMadGoldenControlTargetSafe)
                .OrderByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.IsFloodgate())
                .ThenByDescending(c => c.GetDefensePower())
                .FirstOrDefault();
        }

        private bool EldlichTheMadGoldenLordActivate()
        {
            if (IsCardEffectNegated() || eldlichRouteRank10CommitPending)
                return false;
            return Bot.GetMonsters().Any(c => c != Card && IsZombie(c))
                && GetMadGoldenSafeControlTarget() != null;
        }

        private bool FlyingMaryActivate()
        {
            if (IsCardEffectNegated())
                return false;

            if (Card.Location == CardLocation.MonsterZone)
            {
                if (eldlichRouteRank10CommitPending
                    && (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                        || Bot.Banished.Any(c => c != null && c.IsCode(CardId.EldlichTheGoldenLord))))
                {
                    flyingMaryComebackPumpkingPending = false;
                    flyingMaryEldlichReviveSelectionPending = true;
                    DebugRoute("ACCEPT Flying Mary Eldlich revive: lock Eldlich target for Rank 10 line");
                    return true;
                }

                if (ShouldFlyingMaryRevivePumpkingForComeback())
                {
                    flyingMaryComebackPumpkingPending = true;
                    DebugRoute("ACCEPT Flying Mary comeback: revive Pumpking; "
                        + "turn=" + Duel.Turn
                        + " pumpkingSummonEffectUsed="
                        + pumpkingSummonEffectAttempted);
                    return true;
                }

                flyingMaryComebackPumpkingPending = false;
                return Bot.Graveyard.Any(c => IsZombie(c) && c.Level >= 5 && c.IsCanRevive())
                    || Bot.Banished.Any(c => IsZombie(c) && c.Level >= 5);
            }

            if (Card.Location == CardLocation.SpellZone)
            {
                int highestZombieAttack = Bot.GetMonsters()
                    .Where(c => IsZombie(c) && c.Level >= 5)
                    .Select(c => c.Attack)
                    .DefaultIfEmpty(0)
                    .Max();
                return Enemy.GetMonsters().Any(c => c.Attack <= highestZombieAttack && !c.IsShouldNotBeTarget());
            }

            return false;
        }

        private bool VampireSuckerActivate()
        {
            if (IsCardEffectNegated())
                return false;


            if (ActivateDescription == Util.GetStringId(CardId.VampireSucker, 0))
            {
                DebugRoute("HOLD Vampire Sucker opponent-GY revive effect");
                return false;
            }

            return true;
        }


        public override IList<ClientCard> OnSelectCard(
            IList<ClientCard> cards,
            int min,
            int max,
            int hint,
            bool cancelable)
        {
            IList<ClientCard> planned = SelectPlanned(cards, min, max, hint);
            if (planned != null)
                return planned;
            // 黄金狂在连锁建立时就要解放怪兽并选择控制权转移的对象。
            ClientCard current = Duel.GetCurrentChainCard();
            if (current != null && current.Controller == 0 && current.IsCode(CardId.EldlichTheMadGoldenLord))
            {
                if (hint == HintMsg.Release)
                {
                    List<ClientCard> tribute = cards.Where(c => c.Controller == 0 && IsZombie(c) && !c.IsCode(CardId.EldlichTheMadGoldenLord))
                        .OrderBy(GetMaterialValue).ToList();
                    return Util.CheckSelectCount(tribute, cards, min, max);
                }
                if (hint == HintMsg.Control)
                {
                    ClientCard target = GetMadGoldenSafeControlTarget(cards);
                    if (target == null) return null;
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }

            ChainInfo chain = Duel.GetCurrentSolvingChainInfo();
            int activateId = chain != null ? chain.ActivateId : 0;

            int source = chain == null
                ? (current != null && current.Controller == 0 ? current.Id : 0)
                : (chain.ActivatePlayer == 0 ? chain.ActivateId : 0);
            if (chain == null && (source == Reverie || current == null && Pending()?.Effect == Use.ReverieHand)
                && (hint == HintMsg.Discard || hint == HintMsg.ToGrave) && min == 1 && max == 1
                && cards.All(c => c.Controller == 0 && c.Location == Hand))
                return SelectReverieDiscard(cards, min, max);
            if (source == Stare && hint == HintMsg.Disable && min == 1 && max == 1)
                return SelectSnakehairTarget(cards);
            // Both the negate cost and the optional destruction can put Eldlich back in the GY.
            if (source == Varudras && min == 1 && max == 1)
            {
                ClientCard lord = cards.FirstOrDefault(c => c.Location == CardLocation.Overlay && c.IsCode(Lord));
                if (lord != null)
                    return new[] { lord };
            }
            if (chain == null && _armySet != null && (current == null || current == _armySet)
                && hint == HintMsg.Set && min == 1 && max == 1)
            {
                var call = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == Grave && c.IsCode(Haunted));
                return call == null ? null : new[] { call };
            }
            if (source == CardId.CallOfTheForgotten && hint == HintMsg.Set)
            {
                var calls = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.CallOfTheHaunted))
                    .Distinct().OrderByDescending(c => c.Location == CardLocation.Grave)
                    .Take(Math.Min(3, max)).ToList();
                return calls.Count >= Math.Max(1, min) ? calls : null;
            }
            if (source == CardId.CallOfTheForgotten && hint == HintMsg.ToGrave)
            {
                // Stare still needs its target on the field when it resolves.
                if (min == 1 && max == 1)
                {
                    var other = GetEnemyFieldPriority(cards).FirstOrDefault(c => !HasPendingTarget(c, Stare, Monster));
                    if (other != null)
                        return new[] { other };
                }
                return SelectEnemyField(cards, min, max);
            }
            if (source == CardId.UniZombie && hint == HintMsg.Faceup)
                return SelectByIdPriority(cards, min, max, CardId.UniZombie);
            if (source == CardId.UniZombie && hint == HintMsg.ToGrave)
                return SelectByIdPriority(cards, min, max, UniZombieSend(), CardId.Mezuki, CardId.GlowUpBloom);
            if (source == CardId.GlowUpBloom && hint == HintMsg.AddToHand)
                return SelectByIdPriority(cards, min, max, pumpkingHandEffectAttempted
                    || (_used & Use.PumpkinHand) != 0 || HasPumpkingInHand()
                    ? CardId.StareOfTheSnakeHair : CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.PumpkingTheKingOfGraveGhosts, CardId.StareOfTheSnakeHair, CardId.ArmyOfTheHaunted);
            if (source == CardId.Terraforming && hint == HintMsg.AddToHand)
                return SelectByIdPriority(cards, min, max, HasDeltaAccess()
                    ? CardId.CallOfTheForgotten : CardId.DeltaOfInvitation, CardId.CallOfTheForgotten);

            bool keyPrompt = pumpkingHandSelectionPending
                || eldlichHandSelectionPending
                || pendingEldlichGraveFieldCost != null
                || samuelReviveSelectionPending
                || reverieOverlaySelectionPending
                || samuelGraveRecycleSelectionPending
                || mezukiReviveSelectionPending
                || flyingMaryEldlichReviveSelectionPending
                || flyingMaryComebackPumpkingPending
                || callReviveSelectionPending
                || pendingInfiniteImpermanenceTarget != null
                || pendingUndyingTarget != null
                || eldlichRouteRank10CommitPending
                || activateId == CardId.PumpkingTheKingOfGraveGhosts
                || IsHublotId(activateId)
                || activateId == CardId.ChangshiTheSpiridao
                || activateId == CardId.OfficiatorOfDoomSamuel
                || activateId == CardId.PumpkingTheGreatGhostKing
                || activateId == CardId.FoolishBurial;
            if (keyPrompt)
            {
                DebugRoute("SELECT prompt activateRawId=" + (chain?.ActivateRawId ?? 0)
                    + " hint=" + hint + " min=" + min + " max=" + max
                    + " pendingPump=" + pumpkingHandSelectionPending);
                DebugCards("CANDIDATES", cards);
            }


            if (pendingEldlichGraveFieldCost != null
                && hint == HintMsg.ToGrave
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.SpellZone
                    && (c.IsSpell() || c.IsTrap())))
            {
                ClientCard selectedCost = FindMatchingCandidate(
                    cards, pendingEldlichGraveFieldCost);


                if (selectedCost == null
                    || GetEldlichGraveFieldCostScore(selectedCost) == int.MaxValue)
                {
                    selectedCost = cards
                        .Where(c => GetEldlichGraveFieldCostScore(c) < int.MaxValue)
                        .OrderBy(GetEldlichGraveFieldCostScore)
                        .ThenBy(c => c.Sequence)
                        .FirstOrDefault();
                }

                pendingEldlichGraveFieldCost = null;
                if (selectedCost == null)
                {
                    DebugRoute("ERROR Eldlich GY exact cost vanished; no whitelist fallback");
                    return null;
                }

                ClientCard linked = GetCallLinkedMonster(selectedCost);
                DebugRoute("LOCK Eldlich GY cost instance=" + selectedCost.Id
                    + " seq=" + selectedCost.Sequence
                    + " linkedMonster=" + (linked == null ? 0 : linked.Id)
                    + " score=" + GetEldlichGraveFieldCostScore(selectedCost));
                return Util.CheckSelectCount(
                    new List<ClientCard> { selectedCost }, cards, min, max);
            }


            bool reverieOverlayPrompt = reverieOverlaySelectionPending
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.IsOnField()
                    && c.IsFaceup()
                    && IsZombie(c)
                    && c.HasType(CardType.Xyz));
            if (reverieOverlayPrompt)
            {
                IList<ClientCard> reload = SelectReverieOverlayReloadTarget(
                    cards, min, max);
                if (reload != null)
                    return reload;
            }


            if (eldlichRouteRank10CommitPending
                && hint == HintMsg.SpSummon
                && cards != null
                && cards.Count > 0)
            {
                ClientCard mad = cards.FirstOrDefault(c => c != null
                    && c.IsCode(CardId.EldlichTheMadGoldenLord));
                if (mad != null)
                {
                    DebugRoute("Fallen Angel target fallback: Mad Golden for committed Rank 10 line");
                    return Util.CheckSelectCount(
                        new List<ClientCard> { mad }, cards, min, max);
                }
            }


            if (hint == HintMsg.RemoveXyz)
                return SelectXyzDetachMaterial(cards, min, max);

            if (callReviveSelectionPending
                && hint == HintMsg.SpSummon
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Grave))
            {
                IList<ClientCard> target = SelectCallReviveTarget(cards, min, max);
                if (target != null)
                    return target;
            }

            if (pendingInfiniteImpermanenceTarget != null
                && hint == HintMsg.Disable)
            {
                IList<ClientCard> target = SelectInfiniteImpermanenceTarget(
                    cards, min, max);
                if (target != null)
                    return target;
            }

            if (samuelGraveRecycleSelectionPending
                && hint == HintMsg.ToDeck
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Location == CardLocation.Grave))
            {
                IList<ClientCard> target = SelectSamuelGraveRecycleTarget(
                    cards, min, max);
                if (target != null)
                    return target;
            }

            if (pendingUndyingTarget != null
                && hint == HintMsg.XyzMaterial)
            {
                IList<ClientCard> target = SelectUndyingReactiveTarget(
                    cards, min, max);
                if (target != null)
                    return target;
            }


            if (samuelReviveSelectionPending
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Grave)
                && (hint == HintMsg.SpSummon
                    || (ashReplayLineActive
                        && cards.Any(c => c.IsCode(CardId.AshBlossom)))))
            {
                IList<ClientCard> target = SelectSamuelReviveTarget(cards, min, max);
                if (target != null)
                {
                    samuelReviveSelectionPending = false;
                    return target;
                }
            }

            if (mezukiReviveSelectionPending
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Grave)
                && hint == HintMsg.SpSummon)
            {
                IList<ClientCard> target = SelectMezukiReviveTarget(cards, min, max);
                mezukiReviveSelectionPending = false;
                if (target != null)
                    return target;
            }


            if (flyingMaryEldlichReviveSelectionPending
                && hint == HintMsg.Target
                && cards != null
                && cards.Count > 0)
            {
                ClientCard eldlich = cards.FirstOrDefault(c => c != null
                    && c.Controller == 0
                    && c.IsCode(CardId.EldlichTheGoldenLord)
                    && (c.Location == CardLocation.Grave
                        || c.Location == CardLocation.Removed));
                if (eldlich != null)
                {
                    flyingMaryEldlichReviveSelectionPending = false;
                    DebugRoute("Flying Mary committed target: Eldlich");
                    return Util.CheckSelectCount(
                        new List<ClientCard> { eldlich }, cards, min, max);
                }

                DebugRoute("ABORT Flying Mary Rank 10 target lock: Eldlich is no longer legal");
                flyingMaryEldlichReviveSelectionPending = false;
            }


            if (flyingMaryComebackPumpkingPending
                && hint == HintMsg.SpSummon
                && cards != null
                && cards.Count > 0)
            {
                ClientCard pumpking = cards.FirstOrDefault(c => c != null
                    && c.Controller == 0
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                if (pumpking != null)
                {
                    flyingMaryComebackPumpkingPending = false;
                    DebugRoute("Flying Mary comeback target: Pumpking");
                    return Util.CheckSelectCount(
                        new List<ClientCard> { pumpking }, cards, min, max);
                }
            }

            if (samuelOpponentNegatePending
                && hint == HintMsg.Disable
                && cards != null
                && cards.Count > 0)
            {
                ClientCard exact = cards.FirstOrDefault(c =>
                    c == samuelNegateTarget
                    || (c != null && samuelNegateTarget != null
                        && c.Controller == samuelNegateTarget.Controller
                        && c.Location == samuelNegateTarget.Location
                        && c.Sequence == samuelNegateTarget.Sequence
                        && c.Id == samuelNegateTarget.Id));
                if (exact != null)
                {
                    samuelOpponentNegatePending = false;
                    DebugRoute("Samuel negate target=" + exact.Id);
                    return Util.CheckSelectCount(
                        new List<ClientCard> { exact }, cards, min, max);
                }
            }

            if (pendingMammothDestroyTarget != null
                && hint == HintMsg.Destroy
                && cards != null
                && cards.Count > 0)
            {
                ClientCard exact = FindMatchingCandidate(
                    cards, pendingMammothDestroyTarget);
                if (exact != null)
                {
                    DebugRoute("Mammoth destroy target=" + exact.Id);
                    pendingMammothDestroyTarget = null;
                    return Util.CheckSelectCount(
                        new List<ClientCard> { exact }, cards, min, max);
                }
            }


            if (pumpkingHandSelectionPending)
            {


                if (!pumpkingCallPromptCompleted
                    && cards.Any(c => c.IsCode(CardId.CallOfTheHaunted))
                    && (hint == HintMsg.Set
                        || cards.All(c => c.Location != CardLocation.Hand)))
                {
                    pumpkingCallPromptCompleted = true;
                    DebugRoute("PENDING Pumpking prompt 1/2: select Call of the Haunted");
                    return SelectByIdPriority(cards, min, max, CardId.CallOfTheHaunted);
                }

                bool handDiscardPrompt = pumpkingCallPromptCompleted
                    && cards.Count > 0
                    && cards.All(c => c.Location == CardLocation.Hand);
                if (handDiscardPrompt
                    || hint == HintMsg.Discard
                    || hint == HintMsg.ToGrave)
                {
                    IList<ClientCard> discard;
                    if (pumpkingDiscardSelfRequired)
                    {
                        ClientCard self = cards.FirstOrDefault(c =>
                            pendingPumpkingHandCard != null && c == pendingPumpkingHandCard);
                        if (self == null)
                        {
                            self = cards.FirstOrDefault(c =>
                                c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                        }
                        if (self != null)
                        {
                            discard = Util.CheckSelectCount(
                                new List<ClientCard> { self }, cards, min, max);
                            DebugRoute("PENDING Pumpking prompt 2/2: forced Pumpking discard; hint=" + hint);
                            pumpkingHandSelectionPending = false;
                            pumpkingCallPromptCompleted = false;
                            pendingPumpkingHandCard = null;
                            return discard;
                        }
                    }

                    discard = SelectPumpkingDiscard(cards, min, max);
                    DebugRoute("PENDING Pumpking prompt 2/2: contextual discard; hint=" + hint);
                    pumpkingHandSelectionPending = false;
                    pumpkingCallPromptCompleted = false;
                    pendingPumpkingHandCard = null;
                    return discard;
                }
            }


            if (greatPumpkingBounceAttempted
                && !greatPumpkingBounceResolved
                && hint == HintMsg.ReturnToHand)
            {
                return SelectGreatPumpkingBounceTargets(cards, min, max);
            }


            if (eldlichHandSelectionPending && hint == HintMsg.ToGrave)
            {
                bool allOurHand = cards != null
                    && cards.Count > 0
                    && cards.All(c => c != null
                        && c.Controller == 0
                        && c.Location == CardLocation.Hand);
                if (!eldlichHandCostPromptCompleted && allOurHand)
                {
                    IList<ClientCard> cost = SelectEldlichHandSpellTrapCost(cards, min, max);
                    if (cost != null)
                    {
                        eldlichHandCostPromptCompleted = true;
                        return cost;
                    }
                }

                bool fieldTargetPrompt = eldlichHandCostPromptCompleted
                    && cards != null
                    && cards.Any(c => c != null && c.IsOnField());
                if (fieldTargetPrompt)
                {
                    IList<ClientCard> enemyTarget = SelectEldlichHandFieldTarget(cards, min, max);
                    if (enemyTarget != null)
                    {
                        DebugRoute("ELDLICH HAND TARGET priority enemy="
                            + string.Join(",", enemyTarget.Select(c => c.Id.ToString()).ToArray()));
                        eldlichHandSelectionPending = false;
                        eldlichHandCostPromptCompleted = false;
                        return enemyTarget;
                    }

                    DebugRoute("ERROR Eldlich target prompt contained no enemy card; refusing self target");
                    eldlichHandSelectionPending = false;
                    eldlichHandCostPromptCompleted = false;
                    return null;
                }
            }

            bool varudrasFieldDestroyPrompt = cards != null
                && cards.Count > 0
                && cards.All(c => c != null && c.IsOnField())
                && (pendingVarudrasDestroyMode != VarudrasDestroyMode.None
                    || (activateId == CardId.Varudras
                        && hint == HintMsg.Destroy));
            if (varudrasFieldDestroyPrompt)
            {
                return SelectVarudrasDestroyTarget(cards, min, max);
            }

            if (IsHublotId(activateId))
            {
                if (hint == HintMsg.ToGrave)
                {
                    selectedHublotSendId = GetHublotSendTargetId(cards);
                    selectedHublotRecoverId = 0;
                    if (changshiHandRescueRouteActive
                        && selectedHublotSendId == CardId.OfficiatingReverie)
                    {
                        selectedHublotRecoverId = CardId.OfficiatingReverie;
                        DebugRoute("Hublot rescue recover: Reverie to discard Changshi");
                    }
                    else if (CanRecoverPumpkingFromHublotNow()
                        && (HasPumpkingInGrave()
                            || selectedHublotSendId == CardId.PumpkingTheKingOfGraveGhosts))
                    {
                        selectedHublotRecoverId = CardId.PumpkingTheKingOfGraveGhosts;
                    }
                    else if ((HasPumpkingInGrave()
                            || selectedHublotSendId == CardId.PumpkingTheKingOfGraveGhosts)
                        && !HasPumpkingInHand())
                    {
                        DebugRoute("Hublot skip Pumpking recovery: no executable Call line");
                    }
                    else if (selectedHublotSendId == CardId.EldlichTheGoldenLord
                        && ShouldRecoverEldlichFromHublot())
                    {
                        selectedHublotRecoverId = CardId.EldlichTheGoldenLord;
                    }
                    selectedHublotRecover = selectedHublotRecoverId != 0;
                    DebugRoute("Hublot send=" + selectedHublotSendId
                        + " recover=" + selectedHublotRecoverId);
                    return SelectByIdPriority(cards, min, max, selectedHublotSendId);
                }

                if (hint == HintMsg.AddToHand)
                {
                    return SelectByIdPriority(cards, min, max,
                        selectedHublotRecoverId,
                        CardId.PumpkingTheKingOfGraveGhosts,
                        CardId.EldlichTheGoldenLord,
                        selectedHublotSendId);
                }

                if (hint == HintMsg.SpSummon)
                {
                    if (changshiHandRescueRouteActive
                        && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
                        && !HasGreatPumpkingOnField())
                    {
                        DebugRoute("Hublot rescue Xyz target: Great Pumpking first");
                        return SelectHublotXyzTarget(cards, min, max,
                            CardId.PumpkingTheGreatGhostKing,
                            CardId.OfficiatorOfDoomSamuel);
                    }

                    if (IsVampireGraceRouteLive()
                        && !HasGreatPumpkingOnField())
                    {
                        DebugRoute("Hublot Grace Xyz target: Great Pumpking first to release Call");
                        return SelectHublotXyzTarget(cards, min, max,
                            CardId.PumpkingTheGreatGhostKing,
                            CardId.OfficiatorOfDoomSamuel);
                    }

                    if (Duel.Player == 1)
                    {
                        if (!Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true))
                        {
                            return SelectHublotXyzTarget(cards, min, max,
                                CardId.OfficiatorOfDoomSamuel,
                                HasFaceupCall() ? CardId.PumpkingTheGreatGhostKing : 0,
                                CardId.WollowFounderOfTheDrudgeDragons);
                        }
                        if (HasFaceupCall())
                        {
                            return SelectHublotXyzTarget(cards, min, max,
                                CardId.PumpkingTheGreatGhostKing,
                                CardId.WollowFounderOfTheDrudgeDragons);
                        }
                    }

                    if (samuelReviveResolved)
                    {
                        return SelectHublotXyzTarget(cards, min, max,
                            CardId.PumpkingTheGreatGhostKing,
                            CardId.OfficiatorOfDoomSamuel,
                            CardId.DhampirVampireSheridan,
                            CardId.WollowFounderOfTheDrudgeDragons);
                    }

                    return SelectHublotXyzTarget(cards, min, max,
                        CardId.OfficiatorOfDoomSamuel,
                        CardId.PumpkingTheGreatGhostKing,
                        CardId.DhampirVampireSheridan,
                        CardId.WollowFounderOfTheDrudgeDragons);
                }
            }

            switch (activateId)
            {
                case CardId.PumpkingTheKingOfGraveGhosts:
                    if (hint == HintMsg.Set)
                        return SelectByIdPriority(cards, min, max, CardId.CallOfTheHaunted);
                    if (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
                        return SelectPumpkingDiscard(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                        return SelectPumpkingDeckSummonTarget(cards, min, max);
                    break;

                case CardId.StareOfTheSnakeHair:
                    if (hint == HintMsg.AddToHand)
                    {


                        if ((HasPumpkingInHand() || pumpkingHandEffectAttempted || HasGreatPumpkingOnField())
                            && !HasForgotten())
                            return SelectByIdPriority(cards, min, max, CardId.CallOfTheForgotten,
                                CardId.EctoplasmicFortification, CardId.VortexOfTime);
                        DebugRoute("Snakehair search target: Ectoplasmic first");
                        return SelectByIdPriority(cards, min, max,
                            CardId.EctoplasmicFortification,
                            CardId.CallOfTheHaunted,
                            CardId.VortexOfTime);
                    }
                    return SelectEnemyField(cards, min, max);

                case CardId.EctoplasmicFortification:
                    if (hint == HintMsg.AddToHand)
                    {
                        int searchTarget = GetEctoplasmicSearchTargetId();
                        if (searchTarget == CardId.Hublot)
                        {
                            DebugRoute("Ectoplasmic search target: Hublot (no Hublot in hand)");
                            return SelectByIdPriority(cards, min, max,
                                CardId.Hublot,
                                CardId.PumpkingTheKingOfGraveGhosts,
                                CardId.ArmyOfTheHaunted,
                                CardId.ChangshiTheSpiridao,
                                CardId.OfficiatingReverie);
                        }

                        DebugRoute("Ectoplasmic search target: Pumpking (Hublot already in hand)");
                        return SelectByIdPriority(cards, min, max,
                            CardId.PumpkingTheKingOfGraveGhosts,
                            CardId.Hublot,
                            CardId.ArmyOfTheHaunted,
                            CardId.ChangshiTheSpiridao,
                            CardId.OfficiatingReverie);
                    }
                    break;

                case CardId.DeltaOfInvitation:
                    if (hint == HintMsg.ToGrave)
                    {
                        if (CanStartEldlichRoute()
                            && cards.Any(c => c.IsCode(CardId.EldlichTheGoldenLord)))
                        {
                            selectedDeltaSendId = CardId.EldlichTheGoldenLord;
                            return SelectByIdPriority(cards, min, max,
                                CardId.EldlichTheGoldenLord);
                        }


                        selectedDeltaSendId = cards.Any(c => c.IsCode(CardId.DoomkingBalerdroch))
                            ? CardId.DoomkingBalerdroch
                            : CardId.EldlichTheGoldenLord;
                        return SelectByIdPriority(cards, min, max,
                            selectedDeltaSendId);
                    }
                    break;

                case CardId.FoolishBurial:
                    if (hint == HintMsg.ToGrave)
                    {
                        int plannedTarget = selectedFoolishBurialSendId;
                        if (plannedTarget == 0
                            || !cards.Any(c => c != null && c.IsCode(plannedTarget)))
                        {
                            plannedTarget = GetFoolishBurialPlannedTargetId(cards);
                        }

                        if (plannedTarget == 0)
                        {
                            DebugRoute("ERROR Foolish prompt lost its profitable planned target");
                            return null;
                        }

                        selectedFoolishBurialSendId = plannedTarget;
                        DebugRoute("Foolish committed target=" + plannedTarget
                            + " reason=" + GetFoolishBurialPlanReason(plannedTarget));
                        return SelectByIdPriority(cards, min, max, plannedTarget);
                    }
                    break;

                case CardId.OfficiatingReverie:
                    if (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
                        return SelectReverieDiscard(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                        return SelectReverieReviveTarget(cards, min, max);
                    if (hint == HintMsg.XyzMaterial)
                        return SelectReverieOverlayReloadTarget(cards, min, max);
                    break;

                case CardId.CallOfTheHaunted:
                    if (hint == HintMsg.SpSummon)
                        return SelectCallReviveTarget(cards, min, max);
                    break;

                case CardId.Mezuki:
                    if (hint == HintMsg.SpSummon)
                        return SelectMezukiReviveTarget(cards, min, max);
                    break;


                case CardId.ChangshiTheSpiridao:
                    if (hint == HintMsg.ToGrave)
                        return SelectChangshiDeckTarget(cards, min, max);
                    if (hint == HintMsg.Remove)
                    {
                        return SelectByIdPriority(cards, min, max,
                            CardId.VampireGrace,
                            CardId.Mezuki,
                            CardId.ArmyOfTheHaunted,
                            CardId.GreatMammothOfTheNetherworld,
                            CardId.StareOfTheSnakeHair,
                            CardId.DoomkingBalerdroch,
                            CardId.PumpkingTheKingOfGraveGhosts);
                    }
                    break;

                case CardId.GreatMammothOfTheNetherworld:
                    if (hint == HintMsg.Destroy)
                    {
                        if (pendingMammothDestroyTarget != null)
                        {
                            ClientCard exact = FindMatchingCandidate(
                                cards, pendingMammothDestroyTarget);
                            if (exact != null)
                            {
                                pendingMammothDestroyTarget = null;
                                return Util.CheckSelectCount(
                                    new List<ClientCard> { exact }, cards, min, max);
                            }
                        }
                        return SelectEnemyField(cards, min, max);
                    }
                    break;

                case CardId.EldlichTheGoldenLord:
                    if (hint == HintMsg.SpSummon)
                    {
                        DebugRoute("Eldlich GY effect summon target: Eldlich");
                        return SelectByIdPriority(cards, min, max,
                            CardId.EldlichTheGoldenLord,
                            CardId.EldlichTheMadGoldenLord,
                            CardId.DoomkingBalerdroch);
                    }
                    if (hint == HintMsg.ToGrave)
                    {
                        if (chain != null && chain.ActivateLocation == CardLocation.Hand)
                        {
                            bool handCostPrompt = cards.All(c => c.Location == CardLocation.Hand);
                            if (handCostPrompt)
                            {
                                List<ClientCard> handCosts = cards
                                    .Where(c => c.Controller == 0 && (c.IsSpell() || c.IsTrap()))
                                    .OrderBy(c => c.IsCode(CardId.FoolishBurial) ? 0 : 1)
                                    .ThenBy(c => c.IsCode(CardId.Terraforming) ? 0 : 1)
                                    .ThenBy(c => c.IsCode(CardId.DeltaOfInvitation) ? 1 : 2)
                                    .ThenBy(c => c.IsCode(CardId.CallOfTheHaunted) ? 10 : 1)
                                    .ToList();
                                return Util.CheckSelectCount(handCosts, cards, min, max);
                            }
                            return SelectEnemyField(cards, min, max);
                        }


                        ClientCard selectedCost = FindMatchingCandidate(
                            cards, pendingEldlichGraveFieldCost);
                        if (selectedCost == null
                            || GetEldlichGraveFieldCostScore(selectedCost) == int.MaxValue)
                        {
                            selectedCost = cards
                                .Where(c => GetEldlichGraveFieldCostScore(c) < int.MaxValue)
                                .OrderBy(GetEldlichGraveFieldCostScore)
                                .ThenBy(c => c.Sequence)
                                .FirstOrDefault();
                        }
                        pendingEldlichGraveFieldCost = null;
                        if (selectedCost == null)
                        {
                            DebugRoute("ERROR Eldlich GY cost prompt has no committed safe instance");
                            return null;
                        }

                        ClientCard linked = GetCallLinkedMonster(selectedCost);
                        DebugRoute("Eldlich GY cost instance=" + selectedCost.Id
                            + " seq=" + selectedCost.Sequence
                            + " linkedMonster=" + (linked == null ? 0 : linked.Id)
                            + " score=" + GetEldlichGraveFieldCostScore(selectedCost));
                        return Util.CheckSelectCount(
                            new List<ClientCard> { selectedCost }, cards, min, max);
                    }
                    break;

                case CardId.DoomkingBalerdroch:
                    if (hint == HintMsg.Remove)
                    {
                        List<ClientCard> field = GetEnemyFieldPriority(cards).Where(cards.Contains).ToList();
                        if (field.Count > 0)
                            return Util.CheckSelectCount(field, cards, min, max);
                        return SelectEnemyGrave(cards, min, max);
                    }
                    break;

                case CardId.PumpkingTheGreatGhostKing:
                    // A negated search stays spent, but cannot own a later
                    // add-to-hand prompt from Stare or another effect.
                    if (hint == HintMsg.AddToHand && min == 1 && max == 1
                        && chain.ActivatePlayer == 0 && chain.ActivateLocation == Monster
                        && !Duel.IsCurrentSolvingChainNegated()
                        && cards.All(c => c.Controller == 0 && c.Location == DrawPile))
                        return SelectGreatPumpkingSearchTarget(cards, min, max);
                    if (hint == HintMsg.ReturnToHand)
                        return SelectGreatPumpkingBounceTargets(cards, min, max);
                    break;

                case CardId.DhampirVampireSheridan:
                    if (hint == HintMsg.ToGrave)
                        return SelectEnemyField(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                        return SelectEnemyGrave(cards, min, max);
                    break;

                case CardId.OfficiatorOfDoomSamuel:
                    if (hint == HintMsg.SpSummon)
                        return SelectSamuelReviveTarget(cards, min, max);
                    if (hint == HintMsg.Disable)
                    {
                        if (samuelOpponentNegatePending && samuelNegateTarget != null)
                        {
                            ClientCard exact = FindMatchingCandidate(
                                cards, samuelNegateTarget);
                            if (exact != null)
                            {
                                samuelOpponentNegatePending = false;
                                samuelNegateTarget = null;
                                DebugRoute("Samuel negate target=" + exact.Id);
                                return Util.CheckSelectCount(
                                    new List<ClientCard> { exact }, cards, min, max);
                            }
                        }


                        List<ClientCard> meaningful = cards
                            .Where(c => IsWorthDisablingWithSamuel(c, false))
                            .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
                            .ToList();
                        samuelOpponentNegatePending = false;
                        samuelNegateTarget = null;
                        if (meaningful.Count > 0)
                        {
                            DebugRoute("Samuel negate fallback target="
                                + meaningful[0].Id);
                            return Util.CheckSelectCount(
                                meaningful, cards, min, max);
                        }

                        DebugRoute("ERROR Samuel disable prompt lost planned meaningful target");
                        return null;
                    }
                    if (cards.All(c => c.Location == CardLocation.Grave))
                        return SelectSamuelGraveRecycleTarget(cards, min, max);
                    break;

                case CardId.WollowFounderOfTheDrudgeDragons:
                    if (cards.Any(c => c.Location == CardLocation.Grave))
                        return SelectEnemyGrave(cards, min, max);
                    return SelectEnemyField(cards, min, max);

                case CardId.TheUndyingLegion:
                    return SelectUndyingReactiveTarget(cards, min, max);

                case CardId.EvolzarLars:
                    return SelectEnemyField(cards, min, max);


                case CardId.FallenAngelOfTheGoldenLand:
                    if (hint == HintMsg.SpSummon)
                    {
                        ClientCard mad = cards.FirstOrDefault(c => c != null
                            && c.IsCode(CardId.EldlichTheMadGoldenLord));
                        if (mad != null)
                        {
                            DebugRoute("Fallen Angel target: Mad Golden for committed Rank 10 line");
                            return Util.CheckSelectCount(
                                new List<ClientCard> { mad }, cards, min, max);
                        }
                        if (eldlichRouteRank10CommitPending)
                        {
                            DebugRoute("ABORT Flying Mary Rank 10 commit: Mad Golden is not a legal Fallen Angel target");
                            eldlichRouteRank10CommitPending = false;
                        }
                        return SelectByIdPriority(cards, min, max,
                            CardId.EldlichTheGoldenLord,
                            CardId.FallenAngelOfTheGoldenLand);
                    }
                    break;

                case CardId.FlyingMary:
                    if (hint == HintMsg.Target)
                    {
                        if (eldlichRouteRank10CommitPending
                            && cards.Any(c => c != null
                                && c.IsCode(CardId.EldlichTheGoldenLord)))
                        {
                            flyingMaryEldlichReviveSelectionPending = false;
                            DebugRoute("Flying Mary target priority: committed Eldlich");
                            return SelectByIdPriority(cards, min, max,
                                CardId.EldlichTheGoldenLord,
                                CardId.PumpkingTheKingOfGraveGhosts,
                                CardId.DoomkingBalerdroch);
                        }

                        if (ShouldFlyingMaryRevivePumpkingForComeback()
                            && cards.Any(c => c != null
                                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
                        {
                            flyingMaryComebackPumpkingPending = false;
                            DebugRoute("Flying Mary target priority: Pumpking comeback");
                            return SelectByIdPriority(cards, min, max,
                                CardId.PumpkingTheKingOfGraveGhosts,
                                CardId.EldlichTheGoldenLord,
                                CardId.DoomkingBalerdroch);
                        }

                        if (eldlichRouteActive || eldlichRouteMarySummoned)
                        {
                            return SelectByIdPriority(cards, min, max,
                                CardId.EldlichTheGoldenLord,
                                CardId.PumpkingTheKingOfGraveGhosts);
                        }
                        return SelectByIdPriority(cards, min, max,
                            CardId.PumpkingTheKingOfGraveGhosts,
                            CardId.EldlichTheGoldenLord,
                            CardId.DoomkingBalerdroch);
                    }
                    if (hint == HintMsg.Destroy)
                        return SelectEnemyField(cards, min, max);
                    break;

                case CardId.VampireSucker:
                    if (hint == HintMsg.SpSummon)
                        return SelectEnemyGrave(cards, min, max);
                    break;

                case CardId.InfiniteImpermanence:
                    return SelectInfiniteImpermanenceTarget(cards, min, max);
            }


            if (IsHostileTargetHint(hint)
                && cards != null
                && cards.Any(c => c != null && c.Controller == 1))
            {
                IList<ClientCard> enemyTarget = SelectStrictEnemyTarget(cards, min, max);
                if (enemyTarget != null)
                {
                    DebugRoute("GENERIC ENEMY TARGET SAFETY hint=" + hint
                        + " selected="
                        + string.Join(",", enemyTarget.Select(c => c.Id.ToString()).ToArray()));
                    return enemyTarget;
                }
            }


            if (!pumpkingHandSelectionPending
                && (hint == HintMsg.ToDeck
                    || hint == HintMsg.ToGrave
                    || hint == HintMsg.Discard)
                && cards != null
                && cards.Count > 0
                && cards.All(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.Hand))
            {
                IList<ClientCard> genericHandSelection =
                    SelectGenericHandDisposition(cards, min, max, hint);
                if (genericHandSelection != null)
                    return genericHandSelection;
            }

            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectXyzMaterial(
            IList<ClientCard> cards, int min, int max)
        {
            if (selectedHublotXyzId != 0)
            {
                if ((changshiHandRescueRouteActive || IsVampireGraceRouteLive())
                    && (selectedHublotXyzId == CardId.PumpkingTheGreatGhostKing
                        || selectedHublotXyzId == CardId.OfficiatorOfDoomSamuel))
                {
                    List<ClientCard> roleMaterials =
                        GetChangshiRescueRank6Materials(cards);
                    if (roleMaterials.Count == 2)
                    {
                        DebugRoute("XYZ rescue materials: "
                            + (GetCallLinkedLevel6(roleMaterials) != null
                                ? "linked Level 6 + Level 6"
                                : "Level 6 + Level 6"));
                        return Util.CheckSelectCount(roleMaterials, cards, min, max);
                    }
                }

                List<ClientCard> selected = new List<ClientCard>();
                ClientCard hublot = cards.FirstOrDefault(IsHublot);

                if (selectedHublotXyzId == CardId.OfficiatorOfDoomSamuel)
                {


                    ClientCard pumpking = cards.FirstOrDefault(c =>
                        c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                    if (pumpking != null)
                        selected.Add(pumpking);
                    if (hublot != null && !selected.Contains(hublot))
                        selected.Add(hublot);
                }
                else if (selectedHublotXyzId == CardId.PumpkingTheGreatGhostKing)
                {
                    if (hublot != null)
                        selected.Add(hublot);

                    ClientCard second = cards
                        .Where(c => c != hublot)
                        .OrderBy(c => c.IsCode(samuelRevivedCardId) ? 0 : 1)
                        .ThenBy(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                            && HasPumpkingInGrave() ? 100 : GetMaterialValue(c))
                        .ThenBy(c => c.Attack)
                        .FirstOrDefault();
                    if (second != null)
                        selected.Add(second);
                }
                else
                {
                    if (hublot != null)
                        selected.Add(hublot);
                    selected.AddRange(cards
                        .Where(c => !selected.Contains(c))
                        .OrderBy(GetMaterialValue)
                        .ThenBy(c => c.Attack)
                        .Take(Math.Max(0, max - selected.Count)));
                }

                if (selected.Count < max)
                {
                    selected.AddRange(cards
                        .Where(c => !selected.Contains(c))
                        .OrderBy(GetMaterialValue)
                        .ThenBy(c => c.Attack)
                        .Take(max - selected.Count));
                }

                return Util.CheckSelectCount(selected, cards, min, max);
            }

            return base.OnSelectXyzMaterial(cards, min, max);
        }

        public override IList<ClientCard> OnSelectLinkMaterial(
            IList<ClientCard> cards, int min, int max)
        {
            ClientCard liveUndying = cards.FirstOrDefault(c =>
                c.IsCode(CardId.TheUndyingLegion)
                && c.OverlayCount > 0);
            if (liveUndying != null)
            {
                List<ClientCard> safeMaterials = cards
                    .Where(c => c != liveUndying)
                    .OrderBy(GetZombieLinkMaterialValue)
                    .ThenBy(GetMaterialValue)
                    .ThenBy(c => c.Attack)
                    .Take(max)
                    .ToList();
                if (safeMaterials.Count >= min)
                {
                    DebugRoute("LINK MATERIAL SAFETY: preserve live-material Undying");
                    return Util.CheckSelectCount(safeMaterials, cards, min, max);
                }
            }

            return base.OnSelectLinkMaterial(cards, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {


            int hublotNoTribute = options.IndexOf(
                Util.GetStringId(CardId.Hublot, 0));
            if (Duel.Player == 0 && HasHublotInHand() && hublotNoTribute >= 0)
            {
                DebugRoute("HUBLOT SUMMON OPTION: choose no-Tribute procedure index="
                    + hublotNoTribute);
                return hublotNoTribute;
            }

            ChainInfo chain = Duel.GetCurrentSolvingChainInfo();
            if (doomkingOptionPending
                || (chain != null && chain.ActivateController == 0))
            {
                if (doomkingOptionPending
                    || (chain != null && chain.ActivateId == CardId.DoomkingBalerdroch))
                {


                    int negate = options.IndexOf(Util.GetStringId(CardId.DoomkingBalerdroch, 1));
                    int banish = options.IndexOf(Util.GetStringId(CardId.DoomkingBalerdroch, 2));
                    DebugRoute("DOOMKING OPTION preferNegate=" + doomkingPreferNegate
                        + " negateIndex=" + negate + " banishIndex=" + banish
                        + " optionCount=" + options.Count);

                    int selected = -1;
                    if (doomkingPreferNegate)
                    {
                        selected = negate >= 0 ? negate : (options.Count > 0 ? 0 : -1);
                    }
                    else
                    {
                        selected = banish >= 0 ? banish
                            : (options.Count > 1 ? 1 : (options.Count > 0 ? 0 : -1));
                    }

                    doomkingOptionPending = false;
                    doomkingPreferNegate = false;
                    if (selected >= 0)
                        return selected;
                }

                if (chain != null && chain.ActivateId == CardId.EctoplasmicFortification)
                {
                    int search = options.IndexOf(Util.GetStringId(CardId.EctoplasmicFortification, 1));
                    int boost = options.IndexOf(Util.GetStringId(CardId.EctoplasmicFortification, 2));
                    if (Bot.GetMonsterCount() == 0 && search >= 0)
                        return search;
                    if (boost >= 0)
                        return boost;
                    if (search >= 0)
                        return search;
                    if (options.Count > 0)
                        return 0;
                }
            }

            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Fort, 3))
                return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > Bot.GetSpells().Count(c => c.IsFaceup() && c.IsCode(Haunted));
            if (desc == Util.GetStringId(CardId.CallOfTheForgotten, 2))
                return HasOpenSpellZone() && HasSettableCallForPumpking();

            if (desc == Util.GetStringId(CardId.DeltaOfInvitation, 3))
            {
                Step step = Pending();
                return (step != null && step.Effect == Use.DeltaField && Bot.HasInDeck(step.Target))
                    || Bot.HasInDeck(CardId.EldlichTheGoldenLord) || Bot.HasInDeck(CardId.DoomkingBalerdroch);
            }

            if (desc == Util.GetStringId(CardId.Hublot, 3))
            {
                return selectedHublotRecover;
            }

            if (desc == Util.GetStringId(CardId.OfficiatorOfDoomSamuel, 2))
            {
                bool negate = samuelOpponentNegatePending
                    && samuelNegateTarget != null
                    && samuelNegateTarget.Controller == 1
                    && samuelNegateTarget.Location == CardLocation.MonsterZone
                    && samuelNegateTarget.IsFaceup()
                    && !samuelNegateTarget.IsDisabled();
                if (!negate && Duel.Player == 0)
                {


                    ClientCard ownTurnTarget = Enemy.GetMonsters()
                        .Where(c => c != null
                            && c.IsFaceup()
                            && !c.IsDisabled()
                            && IsWorthDisablingWithSamuel(c, false))
                        .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
                        .FirstOrDefault();
                    samuelNegateTarget = ownTurnTarget;
                    negate = ownTurnTarget != null;
                }
                DebugRoute("Samuel optional negate=" + negate
                    + " target=" + (samuelNegateTarget != null
                        ? samuelNegateTarget.Id.ToString() : "0"));
                return negate;
            }

            if (desc == Util.GetStringId(CardId.Varudras, 3))
            {
                bool acceptDestroy = PlanVarudrasPostNegateDestroy();
                DebugRoute("VARUDRAS post-negate destroy=" + acceptDestroy);
                return acceptDestroy;
            }

            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                List<int> order = new List<int>();

                if (cardId == CardId.TheUndyingLegion)
                {
                    if (ShouldContinueEldlichLine())
                        order.AddRange(new[] { 0, 2, 4, 1, 3, 5, 6 });
                    else
                        order.AddRange(new[] { 5, 6, 0, 2, 4, 1, 3 });
                }
                else
                {
                    order.AddRange(new[] { 0, 2, 4, 1, 3, 5, 6 });
                }

                foreach (int zoneId in order)
                {
                    int zone = 1 << zoneId;
                    if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                        return zone;
                }
            }

            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool BattlePhaseIsAvailableThisTurn()
        {


            return Duel.Player == 0
                && Duel.Turn > 1
                && Duel.Phase == DuelPhase.Main1;
        }

        private bool ShouldUseSamuelAttackForConfirmedLethal(
            ClientCard existingSamuel = null)
        {
            if (!BattlePhaseIsAvailableThisTurn()
                || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
            {
                return false;
            }

            if (existingSamuel != null && (existingSamuel.Attacked || !CanAttackAfterUni(existingSamuel)))
                return false;

            int samuelAttack = existingSamuel != null
                ? existingSamuel.Attack
                : (NamedCard.Get(CardId.OfficiatorOfDoomSamuel) == null
                    ? 0
                    : NamedCard.Get(CardId.OfficiatorOfDoomSamuel).Attack);
            int otherDamage = Bot.GetMonsters()
                .Where(c => c != null
                    && c != existingSamuel
                    && !c.IsCode(CardId.OfficiatorOfDoomSamuel))
                .Sum(GetPotentialAttackContribution);


            return otherDamage < Enemy.LifePoints
                && otherDamage + samuelAttack >= Enemy.LifePoints;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (Enemy.LifePoints <= 0)
                return null;
            foreach (var attacker in attackers.Where(c => !c.Attacked && c.Attack > 0
                && CanAttackAfterUni(c)).OrderByDescending(c => c.Attack))
            {
                if (attacker.CanDirectAttack && attacker.Attack >= Enemy.LifePoints)
                    return AI.Attack(attacker, null);
                foreach (var defender in defenders.Where(c => c.IsFaceup() && c.IsAttack())
                    .OrderBy(c => c.Attack))
                {
                    if (attacker.Attack - defender.Attack < Enemy.LifePoints)
                        continue;
                    attacker.RealPower = attacker.GetAttackPower();
                    defender.RealPower = GetBattleTargetPower(defender);
                    if (OnPreBattleBetween(attacker, defender) && attacker.RealPower - defender.RealPower >= Enemy.LifePoints)
                        return AI.Attack(attacker, defender);
                }
            }
            return base.OnBattle(attackers, defenders);
        }

        public override bool OnSelectBattleReplay()
        {
            var attacker = Bot.BattlingMonster;
            return attacker != null && attacker.Controller == 0 && attacker.IsFaceup() && attacker.IsAttack()
                && CanAttackAfterUni(attacker) && base.OnSelectBattleReplay();
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            bool canAttack = positions.Contains(CardPosition.FaceUpAttack);
            bool canDefend = positions.Contains(CardPosition.FaceUpDefence);
            if (!canAttack || !canDefend)
                return base.OnSelectPosition(cardId, positions);

            NamedCard data = NamedCard.Get(cardId);


            if (cardId == CardId.TheUndyingLegion)
            {
                DebugRoute("POSITION Undying: Attack; DEF is 0");
                return CardPosition.FaceUpAttack;
            }


            if (cardId == CardId.OfficiatorOfDoomSamuel)
            {
                if (ShouldUseSamuelAttackForConfirmedLethal())
                {
                    DebugRoute("POSITION Samuel: Attack for confirmed lethal");
                    return CardPosition.FaceUpAttack;
                }

                DebugRoute("POSITION Samuel: Defence; preserve interaction body");
                return CardPosition.FaceUpDefence;
            }


            if (Duel.Player == 1)
            {
                DebugRoute("POSITION " + cardId + ": Defence on opponent turn");
                return CardPosition.FaceUpDefence;
            }


            if (Duel.Turn == 1)
            {
                DebugRoute("POSITION " + cardId + ": Defence on first turn; no Battle Phase");
                return CardPosition.FaceUpDefence;
            }


            if (cardId == CardId.Varudras)
            {
                // Varudras has equal ATK and DEF. At the position prompt its
                // field race is not yet available, so check Zombie World.
                if ((_used & Use.ZombieAttack) != 0
                    && !Bot.HasInSpellZone((int)Floodgate.ZombieWorld, true, true)
                    && !Enemy.HasInSpellZone((int)Floodgate.ZombieWorld, true, true))
                    return CardPosition.FaceUpDefence;
                if (BattlePhaseIsAvailableThisTurn())
                {
                    DebugRoute("POSITION Varudras: Attack; Battle Phase available");
                    return CardPosition.FaceUpAttack;
                }

                DebugRoute("POSITION Varudras: Defence; no Battle Phase available");
                return CardPosition.FaceUpDefence;
            }


            if (BattlePhaseIsAvailableThisTurn()
                && data != null
                && data.Attack > 0)
            {
                return CardPosition.FaceUpAttack;
            }


            if (Duel.Phase >= DuelPhase.Main2
                || data == null
                || data.Defense >= data.Attack)
            {
                return CardPosition.FaceUpDefence;
            }

            return CardPosition.FaceUpAttack;
        }

        private bool MonsterRepos()
        {
            if (Card == null || !Card.IsMonster() || Duel.Player != 0)
                return false;


            if (Duel.Turn == 1)
                return false;

            if (Duel.Phase == DuelPhase.Main1)
            {
                if (Card.IsFaceup() && Card.IsDefense() && !CanAttackAfterUni(Card))
                    return false;

                if (Card.IsCode(CardId.OfficiatorOfDoomSamuel))
                {
                    if (Card.IsDefense()
                        && ShouldUseSamuelAttackForConfirmedLethal(Card))
                    {
                        DebugRoute("REPOS Samuel: Defence -> Attack for confirmed lethal");
                        return true;
                    }
                    return false;
                }


                if (Card.IsCode(CardId.Varudras))
                {
                    if (Card.IsDefense())
                    {
                        DebugRoute("REPOS Varudras: Defence -> Attack before Battle Phase");
                        return true;
                    }
                    return false;
                }


                return Card.IsDefense() && Card.Attack > 0;
            }


            if (Duel.Phase >= DuelPhase.Main2
                && !Card.IsCode(CardId.Varudras))
            {
                if (Card.IsCode(CardId.OfficiatorOfDoomSamuel))
                    return Card.IsAttack();
                return Card.IsAttack() && Card.Defense > Card.Attack;
            }

            return false;
        }

        private bool SpellSet()
        {
            if (Card == null || !HasOpenSpellZone())
                return false;

            if (Card.IsTrap())
            {


                SelectSTPlace(Card, true);
                return true;
            }

            if (Card.HasType(CardType.QuickPlay))
            {
                SelectSTPlace(Card, true);
                return true;
            }

            return false;
        }


        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            RetireMenu();
            if (_pending != null && card != null && previousControler == 0 && currentControler == 0
                && _pending.First.Pay != 0 && card.Id == _pending.First.Pay
                && (previousLocation & (int)_pending.First.PayFrom) != 0
                && (currentLocation == (int)Grave || currentLocation == (int)CardLocation.Removed))
            {
                if (_pending.First.DiscardsOnResolution)
                {
                    if (Duel.SolvingChainIndex > 0 && Pending() != null)
                        Logger.DebugWriteLine("[Pumpking] Observed resolution discard " + card.Id + " to " + (CardLocation)currentLocation);
                }
                else if (Duel.SolvingChainIndex == 0 && Duel.CurrentChain.Count == _link)
                {
                    _pending.CostObserved = true;
                    Logger.DebugWriteLine("[Pumpking] Observed payment " + card.Id + " to " + (CardLocation)currentLocation);
                }
            }
            if (card != null)
            {
                bool movedToOurMonsterZone = currentControler == 0
                    && (currentLocation & (int)CardLocation.MonsterZone) != 0;
                bool movedToOurSpellZone = currentControler == 0
                    && (currentLocation & (int)CardLocation.SpellZone) != 0;
                bool movedFromOurSpellZone = previousControler == 0
                    && (previousLocation & (int)CardLocation.SpellZone) != 0;
                bool movedFromOurHand = previousControler == 0
                    && (previousLocation & (int)CardLocation.Hand) != 0;
                bool movedToOurHand = currentControler == 0
                    && (currentLocation & (int)CardLocation.Hand) != 0;
                bool movedToEnemyMonsterZone = currentControler == 1
                    && (currentLocation & (int)CardLocation.MonsterZone) != 0;
                bool movedToEnemySpellZone = currentControler == 1
                    && (currentLocation & (int)CardLocation.SpellZone) != 0;

                bool remainsOnEnemyFieldForSnapshot = currentControler == 1
                    && ((currentLocation & (int)CardLocation.MonsterZone) != 0
                        || (currentLocation & (int)CardLocation.SpellZone) != 0);
                if (!remainsOnEnemyFieldForSnapshot || !card.IsFaceup())
                {
                    opponentFaceupBeforeCurrentChain.RemoveAll(c =>
                        MatchesCard(c, card));
                }
                else if (movedToEnemyMonsterZone)
                {


                    TrackOpponentFaceupMonsterAtOpenState(card);
                }

                if (card.IsCode(CardId.CallOfTheHaunted))
                {
                    if (movedToOurSpellZone
                        && card.IsFacedown()
                        && pumpkingHandSelectionPending)
                    {
                        freshSetCallByPumpkingInstance = card;
                    }
                    else if (MatchesCard(card, freshSetCallByPumpkingInstance)
                        && (!movedToOurSpellZone || !card.IsFacedown()))
                    {
                        freshSetCallByPumpkingInstance = null;
                    }
                }

                if (card.IsCode(CardId.DeltaOfInvitation))
                {
                    if (movedToOurSpellZone && !movedFromOurSpellZone)
                        spentDeltaFieldInstance = null;
                    else if (movedFromOurSpellZone && !movedToOurSpellZone)
                    {
                        if (MatchesCard(card, spentDeltaFieldInstance))
                            spentDeltaFieldInstance = null;
                        if (MatchesCard(card, pendingDeltaTokenFieldInstance))
                            pendingDeltaTokenFieldInstance = null;
                    }
                }

                if (movedToOurMonsterZone && IsDeltaToken(card))
                {
                    spentDeltaFieldInstance = Bot.GetSpells().FirstOrDefault(c => c != null
                        && c.IsCode(CardId.DeltaOfInvitation)
                        && c.IsFaceup());
                    if (spentDeltaFieldInstance != null)
                    {
                        DebugRoute("MARK Delta field spent after Token instance seq="
                            + spentDeltaFieldInstance.Sequence);
                    }
                }


                if (Duel.Player == 1 && movedToEnemyMonsterZone && card.IsFaceup())
                {
                    freshEnemyMonster = card;
                    freshEnemyFaceupCard = card;
                    enemyCommitmentWindow = true;
                    enemyCommitmentTurn = Duel.Turn;
                    DebugRoute("COMMITMENT enemy monster=" + card.Id
                        + " atk=" + card.Attack);
                    RecalculateStrategicPlan("enemy monster entered field");
                }
                else if (Duel.Player == 1 && movedToEnemySpellZone && card.IsFaceup())
                {
                    freshEnemyFaceupCard = card;
                    enemyCommitmentWindow = true;
                    enemyCommitmentTurn = Duel.Turn;
                    DebugRoute("COMMITMENT enemy face-up S/T=" + card.Id);
                    RecalculateStrategicPlan("enemy face-up S/T entered field");
                }

                bool remainsOnEnemyField = currentControler == 1
                    && ((currentLocation & (int)CardLocation.MonsterZone) != 0
                        || (currentLocation & (int)CardLocation.SpellZone) != 0);
                if ((MatchesCard(card, freshEnemyMonster)
                        || MatchesCard(card, freshEnemyFaceupCard))
                    && !remainsOnEnemyField)
                {
                    ClearEnemyCommitment("tracked card left opponent field");
                }
                if (!movedToEnemyMonsterZone)
                    enemyMonstersActivatedThisTurn.Remove(card);
                if (MatchesCard(card, pendingSnakehairDisableTarget)
                    && !remainsOnEnemyField)
                {
                    pendingSnakehairDisableTarget = null;
                }
                if (MatchesCard(card, pendingMammothDestroyTarget)
                    && !remainsOnEnemyField)
                {
                    pendingMammothDestroyTarget = null;
                }

                if (movedToOurHand)
                {
                    if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts,
                        CardId.Hublot,
                        CardId.EctoplasmicFortification))
                    {
                        pumpkingStarterSeenThisDuel = true;
                    }

                    if (greatPumpkingSearchAttempted
                        && selectedGreatPumpkingSearchId != 0
                        && card.IsCode(selectedGreatPumpkingSearchId)
                        && (previousLocation & (int)CardLocation.Deck) != 0)
                    {
                        greatPumpkingSearchResolved = true;
                        greatPumpkingSearchWindowPending = false;
                        DebugRoute("RESOLVED Great Pumpking search by move id=" + card.Id);
                    }

                    if (ashReplayLineActive
                        && card.IsCode(CardId.AshBlossom)
                        && (previousLocation & (int)CardLocation.MonsterZone) != 0)
                    {
                        ashReplayLineActive = false;
                    }
                }

                if (movedToOurMonsterZone)
                {
                    // OnMove precedes the Special Summon notification. A face-up
                    // arrival uses the Normal Summon only when OnSummoning fires.
                    if (movedFromOurHand && card.IsFacedown())
                        summonCount = 0;

                    if ((previousLocation & (int)CardLocation.Grave) != 0
                        && selectedSamuelReviveId != 0
                        && card.IsCode(selectedSamuelReviveId))
                    {
                        samuelRevivedCardId = card.Id;
                        samuelReviveResolved = true;
                        plannedSamuelReviveResolved = pendingInterruptMode != InterruptMode.Hold;
                        samuelReviveSelectionPending = false;
                        pumpkingComboState = PumpkingComboState.SamuelRevived;
                        DebugRoute("RESOLVED Samuel revive by move id=" + card.Id);
                    }

                    if (IsHublot(card))
                    {
                        pumpkingStarterSeenThisDuel = true;
                        pumpkingComboState = PumpkingComboState.HublotSummoned;
                    }
                    else if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
                    {
                        if ((previousLocation & (int)CardLocation.Grave) != 0)
                            pumpkingComboState = PumpkingComboState.PumpkingRevived;
                    }
                    else if (card.IsCode(CardId.ChangshiTheSpiridao))
                    {
                        pumpkingComboState = PumpkingComboState.ChangshiSummoned;
                    }
                    else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
                    {
                        pumpkingComboState = PumpkingComboState.SamuelSummoned;
                    }
                    else if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
                    {
                        pumpkingComboState = PumpkingComboState.GreatPumpkingSummoned;
                        greatPumpkingSearchWindowPending = true;
                        DebugRoute("OPEN Great Pumpking on-summon search window");
                    }
                    else if (card.IsCode(CardId.TheUndyingLegion))
                    {
                        pumpkingComboState = PumpkingComboState.UndyingSummoned;
                    }
                    else if (card.IsCode(CardId.FallenAngelOfTheGoldenLand))
                    {
                        eldlichRouteActive = true;
                        if (HasRecoverableEldlichForFlyingMary()
                            && Bot.HasInExtra(CardId.FlyingMary)
                            && CanAssemblePersistentFlyingMaryRoute())
                        {
                            eldlichRouteRank10CommitPending = true;
                            DebugRoute("COMMIT Fallen Angel route: Flying Mary then Rank 10 before generic fallback");
                        }
                    }
                    else if (card.IsCode(CardId.FlyingMary))
                    {
                        eldlichRouteMarySummoned = true;
                        if (eldlichRouteActive
                            || HasRecoverableEldlichForFlyingMary())
                        {
                            eldlichRouteActive = true;
                            eldlichRouteRank10CommitPending = true;
                            DebugRoute("COMMIT Flying Mary route: finish Level 10 Xyz before Rank 6 fallback");
                        }
                    }
                    else if (card.IsCode(CardId.Varudras))
                    {
                        if (eldlichRouteRank10CommitPending)
                            DebugRoute("RESOLVED Flying Mary Rank 10 line with Xyz=" + card.Id);
                        eldlichRouteRank10CommitPending = false;
                        eldlichRouteActive = false;
                        eldlichRouteMarySummoned = false;
                        flyingMaryEldlichReviveSelectionPending = false;
                    }
                }

                if (Duel.Turn > 0 && (movedToOurMonsterZone || movedToOurHand))
                    RecalculateStrategicPlan("our visible state changed");
            }

            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        public override void OnDraw(int player)
        {
            RetireMenu();
            base.OnDraw(player);
            if (player == 0)
            {
                ObservePumpkingStarterState();
                RecalculateStrategicPlan("draw");
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            ChainInfo chain = Duel.GetCurrentSolvingChainInfo();
            bool solvingChainNegated = Duel.IsCurrentSolvingChainNegated();
            RecordResolution(chain, solvingChainNegated);
            if (chain != null
                && chain.ActivateId == CardId.DeltaOfInvitation
                && solvingChainNegated)
            {
                pendingDeltaTokenFieldInstance = null;
            }
            if (chain != null && chain.ActivateController == 0 && !solvingChainNegated)
            {
                activatedThisTurn.Add(chain.ActivateId);
                if (chain.IsActivateCode(CardId.GlowUpBloom))
                    zombieLockedThisTurn = true;

                if (chain.ActivateId == CardId.StareOfTheSnakeHair
                    && chain.ActivateLocation == CardLocation.MonsterZone)
                {
                    pendingSnakehairDisableTarget = null;
                    DebugRoute("RESOLVED Snakehair pre-emptive disable");
                }

                if (chain.ActivateId == CardId.GreatMammothOfTheNetherworld)
                {
                    pendingMammothDestroyTarget = null;
                    DebugRoute("RESOLVED Mammoth pre-emptive destroy");
                }

                if (chain.ActivateId == CardId.DominusImpulse
                    && chain.ActivateLocation == CardLocation.Hand)
                {
                    dominusImpulseHandLock = true;
                }

                if (chain.ActivateId == CardId.StareOfTheSnakeHair
                    && chain.ActivateLocation == CardLocation.Hand)
                {
                    pumpkingComboState = PumpkingComboState.PreparingPumpking;
                }

                if (chain.ActivateId == CardId.EctoplasmicFortification)
                {
                    ectoplasmicSearchUsed = true;
                    if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts))
                    {
                        pumpkingSearchSucceeded = true;
                        pumpkingComboState = PumpkingComboState.PumpkingReady;
                    }
                    else if (HasHublotInHand())
                    {
                        pumpkingStarterSeenThisDuel = true;
                        pumpkingComboState = PumpkingComboState.PreparingPumpking;
                    }
                }

                if (chain.ActivateId == CardId.DeltaOfInvitation)
                {
                    if (pendingDeltaTokenFieldInstance != null)
                    {
                        spentDeltaFieldInstance = Bot.GetSpells().FirstOrDefault(c => c != null
                            && c.IsCode(CardId.DeltaOfInvitation)
                            && c.IsFaceup()
                            && MatchesCard(c, pendingDeltaTokenFieldInstance))
                            ?? Bot.GetSpells().FirstOrDefault(c => c != null
                                && c.IsCode(CardId.DeltaOfInvitation)
                                && c.IsFaceup());
                        pendingDeltaTokenFieldInstance = null;
                        if (spentDeltaFieldInstance != null)
                        {
                            DebugRoute("MARK Delta field spent after resolved Token effect seq="
                                + spentDeltaFieldInstance.Sequence);
                        }
                    }

                    if (selectedDeltaSendId == CardId.EldlichTheGoldenLord
                        && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
                    {
                        eldlichRouteActive = true;
                    }
                    else if (selectedDeltaSendId == CardId.DoomkingBalerdroch)
                    {
                        eldlichRouteActive = false;
                    }
                }

                if (IsHublotId(chain.ActivateId))
                {
                    if (chain.ActivateDescription == Util.GetStringId(chain.ActivateId, 1))
                    {
                        if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts))
                            pumpkingSearchSucceeded = true;
                        pumpkingComboState = PumpkingComboState.HublotResolved;
                    }
                }

                if (chain.ActivateId == CardId.EldlichTheGoldenLord
                    && chain.ActivateLocation == CardLocation.Hand)
                {
                    eldlichHandSelectionPending = false;
                    eldlichHandCostPromptCompleted = false;
                }

                if (chain.ActivateId == CardId.PumpkingTheKingOfGraveGhosts)
                {
                    if (chain.ActivateLocation == CardLocation.Hand
                        && pumpkingHandEffectAttempted
                        && !activatedThisTurn.Contains(PumpkingHandMarker))
                    {
                        activatedThisTurn.Add(PumpkingHandMarker);
                        pumpkingHandSelectionPending = false;
                        pumpkingCallPromptCompleted = false;
                        pendingPumpkingHandCard = null;
                        callSetByPumpking = Bot.HasInSpellZone(CardId.CallOfTheHaunted);
                        if (callSetByPumpking && freshSetCallByPumpkingInstance == null)
                        {
                            List<ClientCard> setCalls = Bot.GetSpells()
                                .Where(c => c != null
                                    && c.IsCode(CardId.CallOfTheHaunted)
                                    && c.IsFacedown())
                                .ToList();
                            if (setCalls.Count == 1)
                                freshSetCallByPumpkingInstance = setCalls[0];
                        }
                        pumpkingStarterSeenThisDuel = true;

                        if (callSetByPumpking && HasPumpkingInGrave())
                        {
                            pumpkingComboState = PumpkingComboState.CallReady;
                            DebugRoute("RESOLVED Pumpking hand effect: Call set and Pumpking in GY");
                        }
                        else
                        {
                            DebugRoute("RESOLVED Pumpking hand effect INCOMPLETE: callSet="
                                + callSetByPumpking + " pumpInGY=" + HasPumpkingInGrave());
                            DebugCards("HAND AFTER PUMPKING", Bot.Hand);
                            DebugCards("GY AFTER PUMPKING", Bot.Graveyard);
                        }
                    }
                    else if (chain.ActivateLocation == CardLocation.MonsterZone)
                    {
                        pumpkingSummonEffectResolved = true;
                        pumpkingComboState = PumpkingComboState.ChangshiSummoned;
                        DebugRoute("RESOLVED Pumpking summon effect");
                    }
                }

                if (chain.ActivateId == CardId.CallOfTheHaunted
                    && Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true))
                {
                    pumpkingComboState = PumpkingComboState.PumpkingRevived;
                }

                if (chain.ActivateId == CardId.FoolishBurial
                    && selectedFoolishBurialSendId == CardId.VampireGrace
                    && Bot.HasInGraveyard(CardId.VampireGrace))
                {
                    vampireGraceRouteActive = true;
                    DebugRoute("RESOLVED Foolish Grace setup: wait for guaranteed Zombie summon trigger");
                }

                if (chain.ActivateId == CardId.ChangshiTheSpiridao)
                {
                    changshiMillResolved = true;
                    DebugRoute("RESOLVED Changshi mill=" + selectedChangshiMillId);
                    if (changshiHandRescueRouteActive
                        && selectedChangshiMillId == CardId.EldlichTheGoldenLord
                        && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
                    {
                        changshiHandRescueEldlichLoaded = true;
                        eldlichRouteActive = true;
                        DebugRoute("RESOLVED Changshi-hand rescue: Eldlich loaded; Undying then Rank 10");
                    }
                    if (selectedChangshiMillId == CardId.AshBlossom
                        && Bot.HasInGraveyard(CardId.AshBlossom))
                    {
                        ashReplayLineActive = true;
                    }
                }

                if (chain.ActivateId == CardId.OfficiatorOfDoomSamuel
                    && selectedSamuelReviveId != 0)
                {


                    if (Bot.HasInMonstersZone(selectedSamuelReviveId, faceUp: true))
                    {
                        samuelReviveResolved = true;
                        plannedSamuelReviveResolved = pendingInterruptMode != InterruptMode.Hold;
                        samuelRevivedCardId = selectedSamuelReviveId;
                        pumpkingComboState = PumpkingComboState.SamuelRevived;
                        DebugRoute("RESOLVED Samuel revive by chain id="
                            + selectedSamuelReviveId + "; desc="
                            + chain.ActivateDescription);
                    }
                    else
                    {
                        DebugRoute("Samuel revive did not place selected target; id="
                            + selectedSamuelReviveId + "; desc="
                            + chain.ActivateDescription);
                    }
                    samuelReviveSelectionPending = false;
                }

                if (chain.ActivateId == CardId.PumpkingTheGreatGhostKing)
                {
                    int bounceDescription = Util.GetStringId(
                        CardId.PumpkingTheGreatGhostKing, 2);
                    if (chain.ActivateDescription == bounceDescription)
                    {
                        greatPumpkingBounceResolved = true;
                        DebugRoute("RESOLVED Great Pumpking bounce");
                        if (ashReplayLineActive && Bot.HasInHand(CardId.AshBlossom))
                        {
                            ashReplayLineActive = false;
                        }
                    }
                    else if (greatPumpkingSearchAttempted)
                    {


                        greatPumpkingSearchResolved = true;
                        greatPumpkingSearchWindowPending = false;
                        DebugRoute("RESOLVED Great Pumpking search; desc="
                            + chain.ActivateDescription);
                    }
                }


                RecalculateStrategicPlan("chain solved id=" + chain.ActivateRawId);
            }

            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            ResetAction();
            _armySet = null;
            currentNegateCardList.Clear();
            selectedHublotXyzId = 0;
            selectedChangshiMillId = 0;
            selectedDeltaSendId = 0;
            pendingDeltaTokenFieldInstance = null;
            selectedFoolishBurialSendId = 0;
            selectedSamuelReviveId = 0;
            pumpkingHandSelectionPending = false;
            pumpkingCallPromptCompleted = false;
            pumpkingDiscardSelfRequired = false;
            pendingPumpkingHandCard = null;
            doomkingOptionPending = false;
            doomkingPreferNegate = false;
            ClearVarudrasDestroyPlan();
            if ((pendingInterruptMode == InterruptMode.SamuelPreemptSnakehair
                    || pendingInterruptMode == InterruptMode.SamuelPreemptMammoth)
                && plannedSamuelReviveId != 0
                && !plannedSamuelReviveResolved)
            {
                pendingSnakehairDisableTarget = null;
                pendingMammothDestroyTarget = null;
                DebugRoute("CANCEL pre-emptive follow-up: Samuel revive failed");
            }
            ClearSamuelInterruptPlan();
            mezukiReviveSelectionPending = false;
            reverieOverlaySelectionPending = false;
            mezukiLevel6ExtensionPending = false;
            eldlichHandSelectionPending = false;
            eldlichHandCostPromptCompleted = false;
            pendingEldlichGraveFieldCost = null;
            flyingMaryComebackPumpkingPending = false;
            callReviveSelectionPending = false;
            plannedCallReviveId = 0;
            pendingInfiniteImpermanenceTarget = null;
            samuelGraveRecycleSelectionPending = false;
            pendingUndyingTarget = null;
            if (vampireGraceRouteActive && !IsVampireGraceRouteLive())
            {
                vampireGraceRouteActive = false;
                DebugRoute("CLEAR Vampire Grace route: Grace no longer exists in field/GY/overlay route state");
            }
            base.OnChainEnd();
            RefreshOpponentFaceupBeforeChainSnapshot();
        }

        public override void OnNewTurn()
        {
            ResetAction();
            _armySet = null;
            _expected = null;
            _used = Use.None;
            _summons = _specials = 0;
            if (Duel.Turn <= 1)
            {
                _validated = false;
                _forgottenThrough = 0;
                dominusImpulseHandLock = false;
            }
            activatedThisTurn.Clear();
            enemyMonstersActivatedThisTurn.Clear();
            currentNegateCardList.Clear();
            pumpkingComboState = PumpkingComboState.None;
            pumpkingHandEffectAttempted = false;
            pumpkingHandSelectionPending = false;
            pumpkingCallPromptCompleted = false;
            pumpkingDiscardSelfRequired = false;
            pendingPumpkingHandCard = null;
            doomkingOptionPending = false;
            doomkingPreferNegate = false;
            ClearVarudrasDestroyPlan();
            ClearSamuelInterruptPlan();
            samuelFieldEffectCommittedThisTurn = false;
            pendingSnakehairDisableTarget = null;
            pendingMammothDestroyTarget = null;
            ClearEnemyCommitment("new turn");
            currentStrategicGoal = StrategicGoal.None;
            currentComboRoute = ComboRoute.None;
            mezukiReviveSelectionPending = false;
            reverieOverlaySelectionPending = false;
            mezukiLevel6ExtensionPending = false;
            armySpecialSummonEffectCommittedThisTurn = false;
            eldlichHandSelectionPending = false;
            eldlichHandCostPromptCompleted = false;
            pendingEldlichGraveFieldCost = null;
            pumpkingSummonEffectAttempted = false;
            pumpkingSummonEffectResolved = false;
            changshiMillAttempted = false;
            changshiMillResolved = false;
            greatPumpkingSearchAttempted = false;
            greatPumpkingSearchWindowPending = false;
            selectedGreatPumpkingSearchId = 0;
            greatPumpkingBounceAttempted = false;
            sheridanRemovalAttemptedThisTurn = false;
            ectoplasmicSearchUsed = false;
            pumpkingSearchSucceeded = false;
            callSetByPumpking = false;
            freshSetCallByPumpkingInstance = null;
            samuelReviveResolved = false;
            greatPumpkingSearchResolved = false;
            greatPumpkingBounceResolved = false;
            vampireGraceRouteActive = false;
            vampireGraceReviveCommittedThisTurn = false;
            zombieLockedThisTurn = false;
            changshiHandRescueRouteActive = false;
            changshiHandRescueEldlichLoaded = false;
            ashReplayLineActive = false;
            eldlichRouteActive = false;
            eldlichRouteMarySummoned = false;
            eldlichRouteRank10CommitPending = false;
            flyingMaryEldlichReviveSelectionPending = false;
            flyingMaryComebackPumpkingPending = false;
            callReviveSelectionPending = false;
            plannedCallReviveId = 0;
            pendingInfiniteImpermanenceTarget = null;
            samuelGraveRecycleSelectionPending = false;
            pendingUndyingTarget = null;
            lastSuckerMaterialPlanLog = null;
            selectedHublotSendId = 0;
            selectedHublotRecoverId = 0;
            selectedHublotRecover = false;
            selectedHublotXyzId = 0;
            selectedChangshiMillId = 0;
            selectedDeltaSendId = 0;
            pendingDeltaTokenFieldInstance = null;
            selectedFoolishBurialSendId = 0;
            selectedSamuelReviveId = 0;
            samuelRevivedCardId = 0;
            summonCount = 1;
            base.OnNewTurn();
            RefreshOpponentFaceupBeforeChainSnapshot();
            RestorePersistentEldlichRouteState();
            ObservePumpkingStarterState();
            RecalculateStrategicPlan("new turn");
            DebugRoute("NEW TURN " + Duel.Turn + " starterSeen=" + pumpkingStarterSeenThisDuel
                + " goal=" + currentStrategicGoal + " route=" + currentComboRoute);
            DebugCards("HAND", Bot.Hand);
        }
    }
}
