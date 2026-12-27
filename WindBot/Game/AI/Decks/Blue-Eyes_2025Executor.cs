using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.Network.Enums;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Blue-Eyes_2025", "AI_Blue-Eyes_2025")]
    class BlueEyes_2025Executor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int BlueEyesWhiteDragon = 89631139; // Blue-Eyes White Dragon
            public const int DeepEyes = 67886895; // Deep-Eyes White Dragon, the Blue Abyss (Overframe 67886896)
            public const int BlueEyesJetDragon = 30576089; // Blue-Eyes Jet Dragon
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int KaibamanTheLegend = 67768675; // Kaibaman the Legend
            public const int DrollLockBird = 94145021; // Droll & Lock Bird
            public const int MaidenOfWhite = 17947697; // Maiden of White
            public const int SageWithEyesOfBlue = 8240199; // Sage with Eyes of Blue
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int BlueEyesChaosMAXDragon = 55410871; // Blue-Eyes Chaos MAX Dragon

            // Spell Cards
            public const int MausoleumOfWhite = 24382602; // Mausoleum of White
            public const int Wishes = 80326401; // Wishes for Eyes of Blue
            public const int RoarOfTheBlueEyedDragons = 17725109; // Roar of the Blue-Eyed Dragons
            public const int UltimateFusion = 71143015; // Ultimate Fusion
            public const int SynchroRumble = 88901994; // Synchro Rumble
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int CrossoutDesignator = 65681983; // Crossout Designator
            public const int Gogo = 93437091; // Bingo Machine, Go!!!

            // Trap Cards
            public const int MajestyOfTheWhiteDragons = 43219114; // Majesty of the White Dragons
            public const int TrueLight = 62089826; // True Light
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int BlueEyesUltimateDragon = 23995346; // Blue-Eyes Ultimate Dragon
            public const int DragonMasterMagia = 12381100; // Dragon Master Magia (Overframe 12381101)
            public const int NeoBlueEyesUltimateDragon = 56532353; // Neo Blue-Eyes Ultimate Dragon
            public const int BlueEyesTyrantDragon = 11443677; // Blue-Eyes Tyrant Dragon
            public const int CosmicBlazar = 21123811; // Cosmic Blazar Dragon
            public const int StardustSifrDivineDragon = 26268488; // Stardust Sifr Divine Dragon
            public const int BlueEyesUltimateSpiritDragon = 89604813; // Blue-Eyes Ultimate Spirit Dragon
            public const int CrimsonDragon = 63436931; // Crimson Dragon
            public const int BlueEyesSpiritDragon = 59822133; // Blue-Eyes Spirit Dragon
            public const int SpiritWithEyesOfBlue = 42097666; // Spirit with Eyes of Blue

            // Side Deck
            public const int NeoKaiserSeaHorse = 54332792; // Neo Kaiser Sea Horse
            public const int PrimiteDragonEtherBeryl = 63198739; // Primite Dragon Ether Beryl
            public const int AncientFairyLifeDragon = 43321985; // Ancient Fairy Life Dragon
            public const int LightstromDragon = 10515412; // Lightstorm Dragon
            public const int IndigoEyesSilverDragon = 16699558; // Indigo-Eyes Silver Dragon
            public const int HieraticSealOfTheHeavenlySpheres = 24361622; // Hieratic Seal of the Heavenly Spheres
            public const int PrimiteLordlyLode = 56506740; // Primite Lordly Lode
            public const int PrimiteDrillbeam = 29095457; // Primite Drillbeam

            // Other card references
            public const int Waboku = 12607053; // Waboku
            public const int OneDayOfPeace = 33782437; // One Day of Peace
            public const int ThreateningRoar = 36361633; // Threatening Roar
            public const int ChaosAngel = 22850702; // Chaos Angel
            public const int BaronneDeFleur = 84815190; // Baronne de Fleur
            public const int Lancea = 34267821; // Artifact Lancea
            public const int NaturalExterio = 99916754; // Naturia Exterio
            public const int NaturalBeast = 33198837; // Naturia Beast
            public const int ImperialOrder = 61740673; // Imperial Order
            public const int SwordsmanLV7 = 37267041; // Silent Swordsman LV7
            public const int RoyalDecree = 51452091; // Royal Decree
            public const int Number41BagooskatheTerriblyTiredTapir = 90590303; // Number 41: Bagooska the Terribly Tired Tapir
            public const int InspectorBoarder = 15397015; // Inspector Boarder
            public const int SkillDrain = 82732705; // Skill Drain
            public const int DivineArsenalAAZEUS_SkyThunder = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int DimensionShifter = 91800273; // Dimension Shifter
            public const int MacroCosmos = 30241314; // Macro Cosmos
            public const int DimensionalFissure = 81674782; // Dimensional Fissure
            public const int BanisheroftheRadiance = 94853057; // Banisher of the Radiance
            public const int BanisheroftheLight = 61528025; // Banisher of the Light
            public const int KashtiraAriseHeart = 48626373; // Kashtira Arise-Heart
            public const int GhostMournerMoonlitChill = 52038441; // Ghost Mourner & Moonlit Chill
            public const int CrimsonDragonQuetzalcoatl = 29053656; // Crimson Dragon Quetzalcoatl
            public const int ElShaddollWinda = 94977269; // El Shaddoll Winda
            public const int NibiruThePrimalBeing = 27204311; // Nibiru, the Primal Being
            public const int AmeNoMurakumoNoMitsurugi = 19899073; // Ame no Murakumo no Mitsurugi
        }

        private static readonly int[] PreferDiscard =
        {
            CardId.TrueLight,
            CardId.MulcharmyFuwalos,
            CardId.NibiruThePrimalBeing,
            CardId.BlueEyesChaosMAXDragon,
            CardId.BlueEyesJetDragon,
            CardId.BlueEyesWhiteDragon,
            CardId.Gogo,
            CardId.MaidenOfWhite,
            CardId.DeepEyes,
            _CardId.InfiniteImpermanence,
            CardId.EffectVeiler,
            _CardId.AshBlossom,
            _CardId.CrossoutDesignator,
            _CardId.CalledByTheGrave,
            _CardId.MaxxC
        };

        const int SetcodeMaliss = 0x1bf;
        const int SetcodeTimeLord = 0x4a;
        const int SetcodePhantom = 0xdb;
        const int SetcodeOrcust = 0x11b;
        const int SetcodeHorus = 0x19d;
        const int SetcodeDarkWorld = 0x6;
        const int SetcodeSkyStriker = 0x115;

        List<int> notToNegateIdList = new List<int> { 58699500, 20343502, 19403423 };
        List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };

        //Flags
        int myTurnCount = 0;
        int normalSummon = 0;
        bool useDeepEyes = false;
        bool useMaidenSearch = false;
        bool useWishes = false;
        bool needBE = false;
        bool nsSage = false;
        bool ActivateSpiritWithEyesOfBlue = false;
        bool SSMaiden = false;
        bool maidenRebornThisTurn = false;


        List<int> infiniteImpermanenceList = new List<int>();
        List<ClientCard> currentNegateCardList = new List<ClientCard>();
        List<ClientCard> currentDestroyCardList = new List<ClientCard>();
        List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();

        public BlueEyes_2025Executor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (ai.Game != null && ai.Game.Connection != null)
                ai.Game.Connection.Disconnected += OnDisconnected;

            // ===== Generic counters =====
            AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
            AddExecutor(ExecutorType.Activate, CardId.MulcharmyFuwalos, MaxxCActivate);
            AddExecutor(ExecutorType.Activate, CardId.StardustSifrDivineDragon, StardustEff);
            AddExecutor(ExecutorType.Activate, CardId.BlueEyesUltimateSpiritDragon, UltimateSpiritEff);
            AddExecutor(ExecutorType.Activate, CardId.NeoBlueEyesUltimateDragon, DontSelfNG);
            AddExecutor(ExecutorType.Activate, CardId.CosmicBlazar, DontSelfNG);
            AddExecutor(ExecutorType.Activate, CardId.DragonMasterMagia, MagiaEff);
            AddExecutor(ExecutorType.Activate, CardId.MajestyOfTheWhiteDragons, MajestyEff);
            AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultEffectVeiler);
            AddExecutor(ExecutorType.Activate, _CardId.LockBird, LockBirdActivate);
            AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
            AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
            AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
            AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);

            AddExecutor(ExecutorType.Activate, CardId.CrimsonDragonQuetzalcoatl, QuetzalcoatlEffect);
            AddExecutor(ExecutorType.Activate, CardId.HieraticSealOfTheHeavenlySpheres, SealEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.HieraticSealOfTheHeavenlySpheres, () => _sora && Planned() == true);
            AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesUltimateSpiritDragon, () => _sora && Planned() == true);
            AddExecutor(ExecutorType.Activate, CardId.PrimiteDrillbeam, DrillbeamEffect);
            AddExecutor(ExecutorType.Activate, CardId.PrimiteLordlyLode, LordlyLodeSearch);
            AddExecutor(ExecutorType.Summon, CardId.PrimiteDragonEtherBeryl, BerylSummon);
            AddExecutor(ExecutorType.Activate, CardId.PrimiteDragonEtherBeryl, BerylEffect);
            AddExecutor(ExecutorType.Summon, CardId.MaidenOfWhite, EmergencyMaidenNS);
            AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenGY);
            AddExecutor(ExecutorType.Activate, CardId.DeepEyes, DeepEyes);
            AddExecutor(ExecutorType.Activate, CardId.Wishes, WishesEff);
            // After Rumble, target Maiden before the Synchro offer can spend Tyrant.
            AddExecutor(ExecutorType.Activate, CardId.MausoleumOfWhite, () => !maidenRebornThisTurn
                && Card.Location == CardLocation.SpellZone && Card.IsFaceup()
                && Bot.HasInMonstersZone(CardId.BlueEyesTyrantDragon, faceUp: true)
                && Bot.HasInMonstersZone(CardId.MaidenOfWhite, notDisabled: true, faceUp: true)
                && !Bot.HasInMonstersZone(CardId.BlueEyesWhiteDragon) && MausoleumOfWhiteEff());
            AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonSummon);
            AddExecutor(ExecutorType.Activate, CardId.MausoleumOfWhite, FieldSpellFromHandOnly);
            AddExecutor(ExecutorType.Activate, CardId.RoarOfTheBlueEyedDragons, RoarBeforeMausoleum);
            AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesTyrantDragon, () => Planned() ??
                Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, notDisabled: true, faceUp: true)
                && Bot.HasInSpellZone(CardId.NeoBlueEyesUltimateDragon, faceUp: true));
            AddExecutor(ExecutorType.Activate, CardId.MausoleumOfWhite, MausoleumOfWhiteEff);
            AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenSearch);
            AddExecutor(ExecutorType.Summon, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.SpiritWithEyesOfBlue, SpSpiritWithEyesOfBlue);
            AddExecutor(ExecutorType.Summon, CardId.KaibamanTheLegend, KaibamanTheLegendSummon);
            AddExecutor(ExecutorType.Activate, CardId.KaibamanTheLegend, KaibamanTheLegend);
            AddExecutor(ExecutorType.Activate, CardId.SpiritWithEyesOfBlue, SpiritWithEyesOfBlueEffect);
            AddExecutor(ExecutorType.Activate, CardId.TrueLight, TrueLightEff);
            AddExecutor(ExecutorType.Activate, CardId.UltimateFusion, UltimateFusionEff);

            AddExecutor(ExecutorType.Activate, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonEffect);
            AddExecutor(ExecutorType.Activate, CardId.CrimsonDragon, CrimsonDragonEffect);

            AddExecutor(ExecutorType.Activate, CardId.RoarOfTheBlueEyedDragons, RoarOfTheBlueEyedDragonsEff);
            AddExecutor(ExecutorType.Activate, CardId.SynchroRumble, SynchroRumbleEff);

            AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenRebornEff);

            AddExecutor(ExecutorType.Activate, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueEffect);

            AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonSummon);
            AddExecutor(ExecutorType.Activate, CardId.BlueEyesJetDragon, JetEff);

            AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesTyrantDragon, () => Planned() ?? true);
            AddExecutor(ExecutorType.Activate, CardId.BlueEyesTyrantDragon, TyrantEffect);

            // if we don't have other things to do...
            AddExecutor(ExecutorType.Repos, Repos);
            AddExecutor(ExecutorType.Activate, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueEffectInHand);
            AddExecutor(ExecutorType.Summon, CardId.EffectVeiler, Nscount); //no option
            AddExecutor(ExecutorType.Activate, CardId.Gogo, GogoEff); //no option
            // The summon locks the effects of Special Summoned monsters for the rest of the turn.
            AddExecutor(ExecutorType.Activate, CardId.PrimiteLordlyLode, LordlyLodeSummon);
            AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
        }
        // Idle-phase search. All branches use integer resources and value-type bodies.
        // The server's chain windows still own optional triggers and emergency answers.
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _disconnect = new CancellationTokenSource();
        private const int BudgetMilliseconds = 230;
        private MainPhase _window;
        private Forecast _decision;
        private Position _prediction;
        private ClientCard _source;
        private Step _committed;
        private int _specials;
        private bool _sora, _quetzLock, _stock, _variant, _extraPending, _synchroOnly, _dragonOnly, _lodeLock;
        private readonly HashSet<int> _used = new HashSet<int>();

        private static readonly int[] Triples = { CardId.BlueEyesWhiteDragon, CardId.DeepEyes, CardId.MulcharmyFuwalos, CardId.MaidenOfWhite, CardId.SageWithEyesOfBlue, CardId.Wishes };
        private static readonly int[] Pairs = { CardId.AshBlossomJoyousSpring, CardId.EffectVeiler, CardId.InfiniteImpermanence };
        private static readonly int[] Singles = { CardId.BlueEyesJetDragon, CardId.MaxxC, CardId.KaibamanTheLegend, CardId.DrollLockBird, CardId.BlueEyesChaosMAXDragon, CardId.MausoleumOfWhite, CardId.RoarOfTheBlueEyedDragons, CardId.UltimateFusion,
            CardId.SynchroRumble, CardId.CalledByTheGrave, CardId.CrossoutDesignator, CardId.MajestyOfTheWhiteDragons, CardId.TrueLight };
        private static readonly int[] Primite = { CardId.PrimiteDragonEtherBeryl, CardId.PrimiteLordlyLode, CardId.PrimiteDrillbeam };
        private static readonly int[] ExtraIds = { CardId.BlueEyesUltimateDragon, CardId.DragonMasterMagia, CardId.NeoBlueEyesUltimateDragon, CardId.BlueEyesTyrantDragon, CardId.CosmicBlazar, CardId.StardustSifrDivineDragon, CardId.BlueEyesUltimateSpiritDragon, CardId.CrimsonDragon,
            CardId.BlueEyesSpiritDragon, CardId.SpiritWithEyesOfBlue };

        private static IEnumerable<int> MainIds(bool primite)
        {
            return Triples.Concat(Pairs).Concat(Singles).Concat(primite ? Primite : new[] { CardId.Gogo });
        }

        private bool MatchesExtra()
        {
            bool sora = Bot.HasInExtra(CardId.CrimsonDragonQuetzalcoatl);
            if (sora && (_variant || Bot.ExtraDeck.Count(c => c.IsCode(CardId.CrimsonDragonQuetzalcoatl)) != 1 ||
                Bot.ExtraDeck.Count(c => c.IsCode(CardId.HieraticSealOfTheHeavenlySpheres)) != 1))
                return false;
            if (Bot.ExtraDeck.Count != 15 || !ExtraIds.All(id => Bot.ExtraDeck.Count(c => c.IsCode(id)) ==
                (id == CardId.BlueEyesUltimateSpiritDragon || id == CardId.BlueEyesSpiritDragon ? sora ? 2 : 3 : id == CardId.SpiritWithEyesOfBlue ? 2 : 1)))
                return false;
            _sora = sora;
            if (sora) _stock = false;
            return true;
        }

        private void ValidateBlueEyesList()
        {
            _sora = _stock = _variant = _extraPending = false;
            if (!Bot.DeckTrackingActive || Bot.Hand.Count + Bot.Deck.Count != 40 || Bot.ExtraDeck.Count != 15)
                return;
            bool primite = Bot.HasInDeck(CardId.PrimiteDragonEtherBeryl) || Bot.HasInHand(CardId.PrimiteDragonEtherBeryl);
            foreach (int id in MainIds(primite))
                if (Bot.GetCardCountInDeck(id) + Bot.Hand.Count(c => c.IsCode(id)) !=
                    (Triples.Contains(id) || id == CardId.Gogo ? 3 : Pairs.Contains(id) ? 2 : 1))
                    return;
            _extraPending = Bot.ExtraDeck.Any(c => c.Id == 0);
            _stock = !primite;
            _variant = primite;
            if (!_extraPending && !MatchesExtra())
                _stock = _variant = false;
        }

        private struct Body
        {
            public int Id, Code, Level, Attack;
            public bool Live, Main, Tuner, Dragon, Synchro;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave;
            public List<Body> Field;
            public HashSet<int> Used;
            public int Normal, Slots, Backrow, Summons, SpecialLeft, Threats, EnemyCards, Life, Damage, Equip;
            public int SpecialTax, DeckTax, HandTax, Paid, Exposed, BanishedDragons;
            public bool RoarTarget
            {
                get
                {
                    return Deck.Contains(CardId.BlueEyesWhiteDragon) || BanishedDragons > 0 ||
                        !Valley && Grave.Contains(CardId.BlueEyesWhiteDragon);
                }
            }
            public bool Attack, Search, Banish, Redirect, SpellRedirect, LinkZone, DragonOnly, SynchroOnly, LodeLock, ExposedLethal;
            public bool Valley, Stock, Sora, SetBingo, SetLight, Light, FieldSpell, SetWishes, Lode, SetLode, Beam, Majesty, SetRoar;
            public bool Live(int id)
            {
                return Field.Any(m => m.Code == id && m.Live);
            }
            public Position Copy()
            {
                Position p = (Position)MemberwiseClone();
                p.Hand = new List<int>(Hand);
                p.Grave = new List<int>(Grave);
                p.Deck = new List<int>(Deck);
                p.Extra = new List<int>(Extra);
                p.Used = new HashSet<int>(Used);
                p.Field = new List<Body>(Field);
                return p;
            }
            public void Fetch(int id)
            {
                if (Search && id != 0 && Deck.Remove(id))
                    Hand.Add(id);
            }
            public void Send(int id, bool spell = false)
            {
                if (!(spell ? SpellRedirect : Redirect))
                    Grave.Add(id);
            }
            public void Release(int id)
            {
                int i = Field.FindIndex(body => body.Id == id);
                if (i < 0)
                    return;
                Body m = Field[i];
                Field.RemoveAt(i);
                if (m.Main)
                    Slots++;
                else
                    LinkZone = true;
                Send(id);
                Damage -= m.Attack;
                if (id == CardId.BlueEyesWhiteDragon && Equip != 0)
                {
                    Send(Equip, true);
                    Equip = 0;
                    Backrow++;
                }
            }
            public void Summon(int id, int attack, bool normal = false, bool fromDeck = false, bool fromHand = false)
            {
                bool link = id == CardId.SpiritWithEyesOfBlue || id == CardId.HieraticSealOfTheHeavenlySpheres;
                if (link)
                    LinkZone = false;
                else
                    Slots--;
                if (normal)
                    Normal++;
                else
                {
                    SpecialLeft--;
                    Paid += SpecialTax + (fromDeck ? DeckTax : 0);
                }
                if (normal || fromHand)
                    Paid += HandTax;
                Summons++;
                if (Summons >= 5 && !Live(CardId.DragonMasterMagia) && !Live(CardId.StardustSifrDivineDragon) && !Live(CardId.CosmicBlazar))
                    Exposed++;
                bool tuner = id == CardId.MaidenOfWhite || id == CardId.SageWithEyesOfBlue || id == CardId.KaibamanTheLegend || id == CardId.EffectVeiler;
                Field.Add(new Body { Id = id, Code = id, Attack = attack, Main = !link, Live = true,
                    Dragon = !tuner, Tuner = tuner, Level = tuner ? 1 : id == CardId.BlueEyesSpiritDragon ? 9 : id == CardId.BlueEyesWhiteDragon ? 8 : 0,
                    Synchro = id == CardId.BlueEyesSpiritDragon || id == CardId.BlueEyesUltimateSpiritDragon || id == CardId.CrimsonDragon || id == CardId.StardustSifrDivineDragon || id == CardId.CosmicBlazar });
                Damage += attack;
            }
        }

        private Position Capture()
        {
            var field = Bot.GetFaceupMonsters().Select(c => new Body
            {
                Id = c.Id, Code = c.CurrentCode, Level = c.Level == 0 && c.Type == 0 && c.Data != null ?
                    c.Data.Level & 255 : c.Level, Attack = c.IsAttack() ? Math.Max(0, c.Attack) : 0,
                Main = c.Sequence < 5, Live = !c.IsDisabled(), Tuner = c.IsTuner(),
                Dragon = c.HasRace(CardRace.Dragon), Synchro = c.HasType(CardType.Synchro)
            }).ToList();
            bool canDraw = DefaultCheckWhetherEnemyCanDraw();
            bool valley = ValleyActive();
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = MainIds(_variant).SelectMany(id =>
                    Enumerable.Repeat(id, Math.Max(0, Math.Min(3, Bot.GetCardCountInDeck(id))))).ToList(),
                Stock = _stock, Sora = _sora, SetBingo = Bot.HasInSpellZone(CardId.Gogo), Field = field, Used = new HashSet<int>(_used), Normal = normalSummon,
                Slots = Bot.MonsterZone.Take(5).Count(c => c == null),
                LinkZone = Bot.MonsterZone.Skip(5).All(c => c == null) && Enemy.MonsterZone.Skip(5).Any(c => c == null),
                Backrow = 5 - Bot.GetSpellCountWithoutField(), EnemyCards = Enemy.GetFieldCount(),
                Threats = Enemy.GetMonsterCount(), Life = Enemy.LifePoints, Damage = field.Sum(c => c.Attack),
                Attack = Duel.Turn > 1 && Duel.Turn > _damagePreventedThrough && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase,
                ExposedLethal = Bot.LifePoints > 0 && Bot.GetMonsterCount() == 0 && _damagePreventedThrough <= Duel.Turn &&
                    Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints,
                BanishedDragons = Bot.Banished.Count(c => c.IsFaceup() && c.CurrentCode == CardId.BlueEyesWhiteDragon),
                Search = DefaultCheckWhetherBotCanSearch(), SynchroOnly = _synchroOnly, DragonOnly = _dragonOnly,
                LodeLock = _lodeLock, FieldSpell = Bot.HasInSpellZone(CardId.MausoleumOfWhite, true, true),
                SetLight = Bot.GetSpells().Any(c => c.Id == CardId.TrueLight && c.IsFacedown()),
                Valley = valley, Light = Bot.HasInSpellZone(CardId.TrueLight, true, true), Lode = Bot.HasInSpellZone(CardId.PrimiteLordlyLode, true, true),
                SetWishes = Bot.HasInSpellZone(CardId.Wishes), SetLode = Bot.GetSpells().Any(c => c.Id == CardId.PrimiteLordlyLode && c.IsFacedown()),
                Majesty = Bot.HasInSpellZone(CardId.MajestyOfTheWhiteDragons), Beam = Bot.HasInSpellZone(CardId.PrimiteDrillbeam), SetRoar = Bot.HasInSpellZone(CardId.RoarOfTheBlueEyedDragons),
                Equip = Bot.HasInSpellZone(CardId.BlueEyesUltimateDragon) ? CardId.BlueEyesUltimateDragon : Bot.HasInSpellZone(CardId.NeoBlueEyesUltimateDragon) ? CardId.NeoBlueEyesUltimateDragon : 0,
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                SpellRedirect = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                Banish = !valley && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                    !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                SpecialLeft = _quetzLock ? 0 : Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c =>
                    c.IsCode(CardId.ElShaddollWinda) && !c.IsDisabled()) ? Math.Max(0, 1 - _specials) : 24,
                Summons = _specials + normalSummon,
                SpecialTax = canDraw && enemyResolvedEffectIdList.Contains(CardId.MaxxC) ? 1 : 0,
                DeckTax = canDraw ? enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyFuwalos) : 0,
                HandTax = canDraw ? enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyPurulia) : 0
            };
            if (useMaidenSearch) state.Used.Add(CardId.MaidenOfWhite);
            if (SSMaiden) state.Used.Add(-CardId.MaidenOfWhite);
            if (useDeepEyes) state.Used.Add(CardId.DeepEyes);
            if (useWishes) state.Used.Add(CardId.Wishes);
            if (maidenRebornThisTurn) state.Used.Add(-CardId.MausoleumOfWhite);
            if (ActivateSpiritWithEyesOfBlue) state.Used.Add(-CardId.SpiritWithEyesOfBlue);
            return state;
        }

        private struct Step
        {
            public int Source, Pick, Next, Cost;
            public Step(int source, int pick = 0, int next = 0, int cost = 0)
            {
                Source = source;
                Pick = pick;
                Next = next;
                Cost = cost;
            }
        }

        private sealed class Forecast
        {
            public Step First;
            public Position After, Last;
            public int Score, Rank, Potential;
        }

        private static int DiscardValue(Position p, int id)
        {
            if (id == CardId.PrimiteDrillbeam && p.Live(CardId.PrimiteDragonEtherBeryl)) return -4;
            if (id == CardId.BlueEyesChaosMAXDragon || id == CardId.BlueEyesJetDragon || id == CardId.TrueLight || id == CardId.BlueEyesWhiteDragon) return 0;
            if (p.Hand.Count(c => c == id) >= 2 && id != CardId.Wishes) return 1;
            if (id == CardId.MulcharmyFuwalos || id == CardId.Gogo) return 2;
            if (id == CardId.DeepEyes && p.Used.Contains(id) || id == CardId.MaidenOfWhite && p.Used.Contains(id)) return 3;
            if (id == CardId.EffectVeiler || id == CardId.InfiniteImpermanence || id == CardId.AshBlossomJoyousSpring || id == CardId.DrollLockBird) return 5;
            if (id == CardId.CrossoutDesignator || id == CardId.CalledByTheGrave || id == CardId.MaxxC) return 7;
            return 9;
        }

        private static bool CanKaiba(Position p)
        {
            return !p.Used.Contains(CardId.KaibamanTheLegend) && p.Deck.Count(c => c == CardId.BlueEyesWhiteDragon) +
                p.Hand.Count(c => c == CardId.BlueEyesWhiteDragon) + p.Field.Count(c => c.Code == CardId.BlueEyesWhiteDragon) + p.Grave.Count(c => c == CardId.BlueEyesWhiteDragon) >= 3;
        }

        private static bool PreserveResponses(Position p)
        {
            return p.Stock && p.SpecialTax == 0 && p.DeckTax == 1 && p.Hand.Count >= 3 &&
                p.Hand.Distinct().Count() == p.Hand.Count && p.Hand.All(id => id == CardId.AshBlossomJoyousSpring ||
                    id == CardId.MaxxC || id == CardId.DrollLockBird || id == CardId.EffectVeiler || id == CardId.InfiniteImpermanence);
        }

        private static bool CanSetRoar(Position p)
        {
            return p.SpecialLeft > 0 && p.Slots > 0 && p.Backrow > 0 && !p.Hand.Contains(CardId.BlueEyesWhiteDragon) &&
                !p.Field.Any(m => m.Code == CardId.BlueEyesWhiteDragon) && (p.Valley || !p.Grave.Contains(CardId.BlueEyesWhiteDragon)) &&
                p.RoarTarget && p.Deck.Contains(CardId.RoarOfTheBlueEyedDragons) &&
                !p.Used.Contains(CardId.RoarOfTheBlueEyedDragons) && !p.SetRoar &&
                !p.Hand.Contains(CardId.RoarOfTheBlueEyedDragons) && !p.Grave.Contains(CardId.RoarOfTheBlueEyedDragons);
        }

        private static bool DirectRoar(Position p)
        {
            // Droll or Colossus shuts off Wishes. Maiden needs no further
            // discard when Roar brings a Dragon from the Deck in defense.
            return p.Threats > 0 && p.Field.Count == 0 && (!p.Search || p.ExposedLethal) ||
                p.Stock && !p.Valley && p.Grave.Contains(CardId.MaidenOfWhite) && !p.Used.Contains(-CardId.MaidenOfWhite) &&
                p.Field.All(c => c.Tuner) && (!p.Search || p.Hand.Count == 0 || PreserveResponses(p));
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            bool link = p.Live(CardId.SpiritWithEyesOfBlue);
            bool room = p.Slots > 0;
            bool extraNormal = p.Normal == 1 && p.FieldSpell;
            bool normal = room && (p.Normal == 0 || extraNormal);
            bool special = p.SpecialLeft > 0;
            bool revival = !p.Valley && p.Grave.Contains(CardId.BlueEyesWhiteDragon) || p.Hand.Contains(CardId.BlueEyesWhiteDragon);
            bool dragon = p.Field.Any(m => m.Code == CardId.BlueEyesWhiteDragon && m.Level == 8);
            bool canMagia = p.Hand.Contains(CardId.UltimateFusion) && !p.SynchroOnly;
            bool primite = p.Live(CardId.PrimiteDragonEtherBeryl) || p.Grave.Contains(CardId.PrimiteDragonEtherBeryl);
            bool saveBeam = p.Live(CardId.PrimiteDragonEtherBeryl) && !p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Search &&
                !p.Used.Contains(CardId.Wishes) && (p.Hand.Contains(CardId.PrimiteDrillbeam) || p.SetLode) &&
                (p.Hand.Contains(CardId.MaidenOfWhite) || p.Hand.Contains(CardId.Wishes) || p.SetWishes);
            bool linkFirst = !link && p.LinkZone && !p.Used.Contains(CardId.SpiritWithEyesOfBlue) && p.Extra.Contains(CardId.SpiritWithEyesOfBlue) &&
                p.Deck.Contains(CardId.MausoleumOfWhite) && p.Search && !p.SynchroOnly && p.Field.Any(m => m.Id == CardId.SageWithEyesOfBlue) &&
                (p.Grave.Contains(CardId.MaidenOfWhite) || p.Hand.Contains(CardId.MaidenOfWhite)) && !p.Used.Contains(-CardId.MaidenOfWhite);
            if (normal && p.Hand.Contains(CardId.PrimiteDragonEtherBeryl) && !extraNormal && p.Backrow > 0)
            {
                yield return new Step(CardId.PrimiteDragonEtherBeryl, p.Hand.Contains(CardId.PrimiteLordlyLode) || !p.Search ? CardId.PrimiteDrillbeam : CardId.PrimiteLordlyLode);
                // Beryl is the only Normal here that cannot take Mausoleum's extra summon.
                // Preserve both starters while exactly this deployment is still possible.
                if (p.Search && p.Backrow >= 3 && !p.SynchroOnly && p.LinkZone && p.Extra.Contains(CardId.SpiritWithEyesOfBlue)
                    && p.Deck.Contains(CardId.MausoleumOfWhite) && p.Deck.Contains(CardId.PrimiteLordlyLode) && p.Deck.Contains(CardId.PrimiteDrillbeam)
                    && (p.Hand.Contains(CardId.SageWithEyesOfBlue) || p.Hand.Contains(CardId.MaidenOfWhite) || p.Hand.Contains(CardId.Wishes)))
                    yield break;
            }
            if (normal && p.Hand.Contains(CardId.SageWithEyesOfBlue))
            {
                bool kaiba = !p.Sora && !primite && p.Hand.Contains(CardId.UltimateFusion) && !p.Light &&
                    p.Used.Contains(CardId.Wishes) && !p.Hand.Contains(CardId.MaidenOfWhite) && !p.Hand.Contains(CardId.KaibamanTheLegend) &&
                    p.Deck.Contains(CardId.KaibamanTheLegend) && CanKaiba(p);
                int pick = kaiba ? CardId.KaibamanTheLegend : !p.Used.Contains(CardId.MaidenOfWhite) && !p.Hand.Contains(CardId.MaidenOfWhite) && p.Deck.Contains(CardId.MaidenOfWhite) ?
                    CardId.MaidenOfWhite : p.Normal == 0 && !p.Hand.Contains(CardId.KaibamanTheLegend) && p.Deck.Contains(CardId.KaibamanTheLegend) ?
                    CardId.KaibamanTheLegend : CardId.EffectVeiler;
                yield return new Step(CardId.SageWithEyesOfBlue, pick);
            }
            // A disabled Kaibaman cannot fetch a Dragon, but Sage can still
            // discard itself and send that body on resolution. Only a Dragon
            // from the Deck can start this recovery.
            if (special && !p.Redirect && !p.Used.Contains(-CardId.SageWithEyesOfBlue) &&
                p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Deck.Contains(CardId.BlueEyesWhiteDragon) &&
                p.Field.Any(m => m.Id == CardId.KaibamanTheLegend && !m.Live))
                yield return new Step(-CardId.SageWithEyesOfBlue, CardId.BlueEyesWhiteDragon, 0, CardId.KaibamanTheLegend);
            if (normal && p.Hand.Contains(CardId.KaibamanTheLegend) && (CanKaiba(p) || dragon || !link))
                yield return new Step(CardId.KaibamanTheLegend);
            if (normal && !link && p.Hand.Contains(CardId.EffectVeiler) && !p.Hand.Contains(CardId.SageWithEyesOfBlue) &&
                !p.Field.Any(m => m.Tuner && m.Level == 1) && !p.Hand.Contains(CardId.SynchroRumble) && (dragon ||
                !p.SynchroOnly && p.Extra.Contains(CardId.SpiritWithEyesOfBlue) && p.Deck.Contains(CardId.MausoleumOfWhite) &&
                (revival || p.Grave.Contains(CardId.MaidenOfWhite) || p.Hand.Contains(CardId.KaibamanTheLegend))))
                yield return new Step(CardId.EffectVeiler);
            if (p.Sora && p.Search && !p.Used.Contains(CardId.Gogo) && p.Deck.Count(c => c == CardId.DeepEyes) == 3 &&
                (p.SetBingo || p.Hand.Contains(CardId.Gogo) && p.Backrow > 0) && !p.Used.Contains(CardId.DeepEyes))
                yield return new Step(CardId.Gogo, CardId.DeepEyes);
            if (p.Search && p.Hand.Contains(CardId.DeepEyes) && !p.Used.Contains(CardId.DeepEyes))
            {
                if (!p.Used.Contains(CardId.MaidenOfWhite) && !p.Hand.Contains(CardId.MaidenOfWhite) && p.Deck.Contains(CardId.MaidenOfWhite))
                    yield return new Step(CardId.DeepEyes, CardId.MaidenOfWhite);
                if (normal && !p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Deck.Contains(CardId.SageWithEyesOfBlue))
                    yield return new Step(CardId.DeepEyes, CardId.SageWithEyesOfBlue);
                if ((normal || p.Sora && p.Live(CardId.SageWithEyesOfBlue)) && CanKaiba(p) && p.Deck.Contains(CardId.KaibamanTheLegend))
                    yield return new Step(CardId.DeepEyes, CardId.KaibamanTheLegend);
                if (p.Deck.Contains(CardId.EffectVeiler))
                    yield return new Step(CardId.DeepEyes, CardId.EffectVeiler);
            }
            // If Majesty is already available, the extra Normal can supply the
            // first tuner. Maiden can return after the Link tributes itself.
            bool keepMaiden = !p.Sora && !primite && p.Hand.Contains(CardId.MaidenOfWhite) &&
                (p.Hand.Contains(CardId.MajestyOfTheWhiteDragons) || p.Majesty) && (p.Hand.Contains(CardId.RoarOfTheBlueEyedDragons) || p.SetRoar) &&
                p.Used.Contains(CardId.Wishes) && !p.Hand.Contains(CardId.KaibamanTheLegend) && p.Normal == 1 &&
                (link || p.Live(CardId.SageWithEyesOfBlue) && p.Extra.Contains(CardId.SpiritWithEyesOfBlue) && p.LinkZone && p.Deck.Contains(CardId.MausoleumOfWhite));
            if (keepMaiden && normal && link)
                yield return new Step(-CardId.MaidenOfWhite);
            if (!keepMaiden && p.Backrow > 0 && p.Hand.Contains(CardId.MaidenOfWhite) && !p.Used.Contains(CardId.MaidenOfWhite) && !p.Redirect &&
                (p.Deck.Contains(CardId.TrueLight) || p.Hand.Contains(CardId.TrueLight) || !p.Valley && p.Grave.Contains(CardId.TrueLight)))
                yield return new Step(CardId.MaidenOfWhite);
            // Colossus shuts off Wishes but does not stop setting a Normal
            // Spell. Activating a set True Light and using its effect are
            // separate chain links, with a new offer required after the flip.
            bool recover = CanSetRoar(p);
            bool direct = recover && DirectRoar(p);
            bool canRevive = special && room && revival && (!link || dragon);
            if ((direct || canRevive && p.Field.Count == 0) && p.SetLight && !p.Light &&
                !p.Used.Contains(-CardId.TrueLight) && !p.Used.Contains(CardId.TrueLight))
                yield return new Step(-CardId.TrueLight);
            if (p.Light && !p.Used.Contains(CardId.TrueLight))
            {
                if (!direct && p.Backrow > 0 && p.Search && !p.Hand.Contains(CardId.Wishes) && !p.Used.Contains(CardId.Wishes) &&
                    p.Deck.Contains(CardId.Wishes) && !p.Grave.Contains(CardId.Wishes) && !p.SetWishes && p.Hand.Count > 0)
                    yield return new Step(CardId.TrueLight, CardId.Wishes);
                if (canRevive)
                    yield return new Step(CardId.TrueLight, CardId.BlueEyesWhiteDragon);
                // A stopped Spirit Link search can strand Maiden and Wishes in the GY.
                // True Light sets the Normal Spell directly, even with no revival target.
                if (recover && (direct || !p.FieldSpell && p.Used.Contains(CardId.SpiritWithEyesOfBlue) &&
                    !p.Hand.Contains(CardId.MausoleumOfWhite) && p.Grave.Contains(CardId.MaidenOfWhite) &&
                    !p.Used.Contains(-CardId.MaidenOfWhite)))
                    yield return new Step(CardId.TrueLight, CardId.RoarOfTheBlueEyedDragons);
                if (p.Sora && p.Backrow > 0 && p.Search && p.Deck.Contains(CardId.Gogo) &&
                    p.Deck.Count(c => c == CardId.DeepEyes) == 3 && !p.Used.Contains(CardId.DeepEyes) &&
                    p.Used.Contains(CardId.Wishes) && p.Hand.Contains(CardId.UltimateFusion) && !p.Hand.Contains(CardId.KaibamanTheLegend))
                    yield return new Step(CardId.TrueLight, CardId.Gogo);
                if (p.Backrow > 0 && p.Deck.Contains(CardId.MajestyOfTheWhiteDragons) && (dragon || revival ||
                    primite && link && p.Hand.Contains(CardId.RoarOfTheBlueEyedDragons) && p.Backrow >= 2))
                    yield return new Step(CardId.TrueLight, CardId.MajestyOfTheWhiteDragons);
            }
            if (!(saveBeam && p.SetLode) && p.Search && (p.SetWishes || p.Hand.Contains(CardId.Wishes) && p.Backrow > 0) && !p.Used.Contains(CardId.Wishes))
            {
                var costs = new List<int>(p.Hand);
                if (!p.SetWishes) costs.Remove(CardId.Wishes);
                if (costs.Count > 0)
                {
                    int cost = costs.OrderBy(id => DiscardValue(p, id)).First();
                    int tuner = (p.Normal == 0 || p.Live(CardId.PrimiteDragonEtherBeryl)) && !p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Deck.Contains(CardId.SageWithEyesOfBlue) ? CardId.SageWithEyesOfBlue :
                        !p.Used.Contains(CardId.MaidenOfWhite) && !p.Hand.Contains(CardId.MaidenOfWhite) && p.Deck.Contains(CardId.MaidenOfWhite) ? CardId.MaidenOfWhite :
                        !p.Hand.Contains(CardId.KaibamanTheLegend) && p.Deck.Contains(CardId.KaibamanTheLegend) && p.Normal < 2 ? CardId.KaibamanTheLegend : CardId.EffectVeiler;
                    if (p.Deck.Contains(tuner))
                    {
                        if (p.Deck.Contains(CardId.UltimateFusion) && !p.SynchroOnly && (tuner == CardId.KaibamanTheLegend ||
                            tuner == CardId.SageWithEyesOfBlue && !primite && (p.Light || p.Sora) && p.Deck.Contains(CardId.KaibamanTheLegend) ||
                            p.Hand.Contains(CardId.KaibamanTheLegend) || p.Grave.Contains(CardId.KaibamanTheLegend) || p.Live(CardId.KaibamanTheLegend) || p.Hand.Contains(CardId.BlueEyesChaosMAXDragon)))
                            yield return new Step(CardId.Wishes, CardId.UltimateFusion, tuner, cost);
                        if (p.Deck.Contains(CardId.RoarOfTheBlueEyedDragons))
                            yield return new Step(CardId.Wishes, CardId.RoarOfTheBlueEyedDragons, tuner, cost);
                        if (!p.Deck.Contains(CardId.RoarOfTheBlueEyedDragons) && p.Deck.Contains(CardId.MajestyOfTheWhiteDragons))
                            yield return new Step(CardId.Wishes, CardId.MajestyOfTheWhiteDragons, tuner, cost);
                    }
                }
            }
            if (!p.FieldSpell && p.Hand.Contains(CardId.MausoleumOfWhite))
                yield return new Step(CardId.MausoleumOfWhite);
            if (p.FieldSpell && !p.Used.Contains(CardId.MausoleumOfWhite) && (p.Deck.Contains(CardId.BlueEyesWhiteDragon) || p.Hand.Contains(CardId.BlueEyesWhiteDragon)))
            {
                if (!p.Valley && p.Live(CardId.MaidenOfWhite) && !p.Used.Contains(-CardId.MausoleumOfWhite) && (p.Grave.Contains(CardId.BlueEyesWhiteDragon) ||
                    p.Sora && p.Live(CardId.DeepEyes) && dragon && p.Grave.Contains(CardId.SageWithEyesOfBlue)))
                    yield return new Step(-CardId.MausoleumOfWhite, CardId.MaidenOfWhite);
                else if (link && !revival && !(p.Hand.Contains(CardId.KaibamanTheLegend) && CanKaiba(p)) &&
                    !(p.Grave.Contains(CardId.Wishes) && p.Hand.Contains(CardId.RoarOfTheBlueEyedDragons)))
                    yield return new Step(-CardId.MausoleumOfWhite, CardId.SpiritWithEyesOfBlue);
            }
            if (p.Search && (p.SetLode || p.Hand.Contains(CardId.PrimiteLordlyLode) && p.Backrow > 0) && !p.Used.Contains(CardId.PrimiteLordlyLode))
                yield return new Step(CardId.PrimiteLordlyLode, p.Normal == 0 && p.Deck.Contains(CardId.PrimiteDragonEtherBeryl) ? CardId.PrimiteDragonEtherBeryl : CardId.PrimiteDrillbeam);
            if (!p.Valley && p.Live(CardId.PrimiteDragonEtherBeryl) && p.Grave.Contains(CardId.PrimiteDrillbeam) && p.Backrow > 0 && !p.Used.Contains(-CardId.PrimiteDrillbeam))
                yield return new Step(-CardId.PrimiteDrillbeam);
            if (!special)
                yield break;
            if (p.Sora && !p.SynchroOnly && p.Live(CardId.DragonMasterMagia) && p.Live(CardId.BlueEyesSpiritDragon) && dragon &&
                !p.Live(CardId.DeepEyes) && p.Extra.Contains(CardId.HieraticSealOfTheHeavenlySpheres))
            {
                if (p.Live(CardId.MaidenOfWhite) && !link && p.LinkZone && p.Extra.Contains(CardId.SpiritWithEyesOfBlue))
                    yield return new Step(CardId.SpiritWithEyesOfBlue, CardId.MaidenOfWhite);
                if (link)
                    yield return new Step(CardId.HieraticSealOfTheHeavenlySpheres, CardId.SpiritWithEyesOfBlue, CardId.BlueEyesWhiteDragon);
            }
            if (p.Sora && p.Live(CardId.DeepEyes) && p.Live(CardId.MaidenOfWhite) && p.Extra.Contains(CardId.BlueEyesUltimateSpiritDragon))
            {
                Body second = p.Field.FirstOrDefault(m => m.Tuner && m.Level == 1 && m.Id != CardId.MaidenOfWhite);
                if (second.Id != 0)
                    yield return new Step(CardId.BlueEyesUltimateSpiritDragon, CardId.DeepEyes, CardId.MaidenOfWhite, second.Id);
            }
            if (!saveBeam && !p.SynchroOnly && p.LinkZone && !link && p.Extra.Contains(CardId.SpiritWithEyesOfBlue) && !p.Used.Contains(-CardId.SpiritWithEyesOfBlue))
            {
                foreach (Body m in p.Field)
                    if ((m.Id == CardId.PrimiteDragonEtherBeryl && !p.Grave.Contains(CardId.PrimiteDrillbeam) || m.Level == 1 && m.Tuner) &&
                        (!p.LodeLock || !m.Live) && (!p.Used.Contains(CardId.SpiritWithEyesOfBlue) && p.Deck.Contains(CardId.MausoleumOfWhite) || revival))
                        yield return new Step(CardId.SpiritWithEyesOfBlue, m.Id);
            }
            if (link && revival && !p.Used.Contains(-CardId.SpiritWithEyesOfBlue) && room && !p.LodeLock)
                yield return new Step(-CardId.SpiritWithEyesOfBlue, CardId.BlueEyesWhiteDragon);
            // With a live equip, putting the only vanilla into the Grave
            // early costs a second revival and can force a Tyrant detour.
            bool equipFirst = !p.Sora && !primite && !p.Light && link && dragon && p.Equip == 0 &&
                p.Banish && p.Backrow > 0 && p.Grave.Contains(CardId.Wishes) && !p.Used.Contains(-CardId.Wishes) &&
                (p.Live(CardId.KaibamanTheLegend) && canMagia && p.Extra.Contains(CardId.BlueEyesUltimateDragon) ||
                    p.Live(CardId.MaidenOfWhite) && p.Extra.Contains(CardId.NeoBlueEyesUltimateDragon) && (p.Majesty || p.Hand.Contains(CardId.MajestyOfTheWhiteDragons)));
            bool reserveRoar = !p.Sora && !primite && !p.Light && p.Search &&
                (normal && p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Hand.Contains(CardId.MajestyOfTheWhiteDragons) ||
                canMagia && (p.Live(CardId.KaibamanTheLegend) || p.Hand.Contains(CardId.KaibamanTheLegend) && CanKaiba(p)));
            if (!p.Sora && !primite && p.Normal == 0 && p.Search && !p.Used.Contains(CardId.Wishes) &&
                p.Hand.Contains(CardId.Wishes) && p.Hand.Count > 2 && p.Deck.Contains(CardId.SageWithEyesOfBlue) && p.Deck.Contains(CardId.MajestyOfTheWhiteDragons))
                reserveRoar = true;
            if (room && !linkFirst && !keepMaiden && !saveBeam && !reserveRoar && (p.SetRoar || p.Hand.Contains(CardId.RoarOfTheBlueEyedDragons) && p.Backrow > 0) && !p.Used.Contains(CardId.RoarOfTheBlueEyedDragons) &&
                p.RoarTarget)
                yield return new Step(CardId.RoarOfTheBlueEyedDragons, CardId.BlueEyesWhiteDragon);
            if (dragon && p.Backrow > 0 && p.Grave.Contains(CardId.Wishes) && !p.Used.Contains(-CardId.Wishes) && p.Banish)
            {
                if (canMagia && p.Extra.Contains(CardId.BlueEyesUltimateDragon))
                    yield return new Step(-CardId.Wishes, CardId.BlueEyesUltimateDragon);
                if (p.Extra.Contains(CardId.NeoBlueEyesUltimateDragon) && (!canMagia || !p.Extra.Contains(CardId.BlueEyesUltimateDragon) ||
                    !p.Hand.Contains(CardId.BlueEyesChaosMAXDragon) && !p.Grave.Contains(CardId.BlueEyesChaosMAXDragon) && !p.Live(CardId.KaibamanTheLegend) &&
                    !p.Grave.Contains(CardId.KaibamanTheLegend)))
                    yield return new Step(-CardId.Wishes, CardId.NeoBlueEyesUltimateDragon);
            }
            if (!p.SynchroOnly && p.Equip != 0 && !(primite && p.Live(CardId.SageWithEyesOfBlue)) &&
                !(link && !p.Light && p.Live(CardId.MaidenOfWhite) && (p.Majesty || p.Hand.Contains(CardId.MajestyOfTheWhiteDragons))) && !(p.Equip == CardId.BlueEyesUltimateDragon && p.Live(CardId.KaibamanTheLegend)) && dragon && p.Extra.Contains(CardId.BlueEyesTyrantDragon))
                yield return new Step(CardId.BlueEyesTyrantDragon, CardId.BlueEyesWhiteDragon);
            if (dragon && !equipFirst && p.Extra.Contains(CardId.BlueEyesSpiritDragon))
                foreach (Body m in p.Field)
                    if (m.Tuner && m.Level == 1)
                        yield return new Step(CardId.BlueEyesSpiritDragon, m.Id, CardId.BlueEyesWhiteDragon);
            if (p.Live(CardId.BlueEyesSpiritDragon) && !p.LodeLock && !(p.Sora && p.Live(CardId.BlueEyesUltimateSpiritDragon) && p.Live(CardId.CrimsonDragon) &&
                !p.Live(CardId.HieraticSealOfTheHeavenlySpheres) && p.Extra.Contains(CardId.CrimsonDragonQuetzalcoatl)) && !(primite && link && revival) && !(p.Sora && !p.Live(CardId.BlueEyesUltimateSpiritDragon) && !p.Live(CardId.HieraticSealOfTheHeavenlySpheres) &&
                (p.Live(CardId.DeepEyes) || p.Live(CardId.SpiritWithEyesOfBlue) && p.Grave.Contains(CardId.KaibamanTheLegend) ||
                p.Live(CardId.DragonMasterMagia) && (p.Live(CardId.MaidenOfWhite) || p.Live(CardId.SpiritWithEyesOfBlue)))))
            {
                if (!p.Live(CardId.CrimsonDragon) && !p.Live(CardId.StardustSifrDivineDragon) && p.Extra.Contains(CardId.CrimsonDragon))
                    yield return new Step(-CardId.BlueEyesSpiritDragon, CardId.CrimsonDragon);
                if (!p.Live(CardId.BlueEyesUltimateSpiritDragon) && p.Extra.Contains(CardId.BlueEyesUltimateSpiritDragon))
                    yield return new Step(-CardId.BlueEyesSpiritDragon, CardId.BlueEyesUltimateSpiritDragon);
            }
            if (!p.Used.Contains(-CardId.CrimsonDragon) && p.Live(CardId.CrimsonDragon) && p.Live(CardId.BlueEyesUltimateSpiritDragon) && !p.LodeLock &&
                !(p.Sora && !p.Live(CardId.HieraticSealOfTheHeavenlySpheres) && !p.Live(CardId.BlueEyesSpiritDragon) && dragon && p.Extra.Contains(CardId.BlueEyesSpiritDragon) &&
                    p.Extra.Contains(CardId.CrimsonDragonQuetzalcoatl) && (p.Field.Any(m => m.Tuner && m.Level == 1) ||
                        p.Hand.Contains(CardId.SynchroRumble) && p.Grave.Contains(CardId.MaidenOfWhite))) &&
                (p.Extra.Contains(CardId.StardustSifrDivineDragon) || p.Extra.Contains(CardId.CosmicBlazar)))
                yield return new Step(-CardId.CrimsonDragon, p.Sora && p.Live(CardId.BlueEyesSpiritDragon) && p.Grave.Contains(CardId.BlueEyesSpiritDragon) &&
                    p.Extra.Contains(CardId.CrimsonDragonQuetzalcoatl) && !p.Live(CardId.HieraticSealOfTheHeavenlySpheres) ? CardId.CrimsonDragonQuetzalcoatl : p.Extra.Contains(CardId.StardustSifrDivineDragon) ? CardId.StardustSifrDivineDragon : CardId.CosmicBlazar);
            bool pairedRevival = !p.Sora && !primite && link && !p.Light && p.Live(CardId.BlueEyesSpiritDragon) &&
                p.Grave.Contains(CardId.KaibamanTheLegend) && p.Grave.Contains(CardId.SageWithEyesOfBlue) && !p.Grave.Contains(CardId.MaidenOfWhite) &&
                p.Extra.Contains(CardId.CrimsonDragon);
            if (!p.Valley && !pairedRevival && room && canMagia && p.Backrow > 0 && p.Extra.Contains(CardId.DragonMasterMagia) &&
                (p.Hand.Contains(CardId.BlueEyesChaosMAXDragon) || p.Grave.Contains(CardId.BlueEyesChaosMAXDragon)) && p.Grave.Contains(CardId.BlueEyesUltimateDragon))
                yield return new Step(CardId.UltimateFusion, CardId.DragonMasterMagia);
            if (!p.Valley && room && !link && p.Hand.Contains(CardId.SynchroRumble) && p.Backrow > 0 && !p.Used.Contains(CardId.SynchroRumble))
            {
                if (p.Grave.Contains(CardId.MaidenOfWhite) && (!p.Used.Contains(-CardId.MausoleumOfWhite) || p.Sora && dragon))
                    yield return new Step(CardId.SynchroRumble, CardId.MaidenOfWhite);
                if ((dragon || p.ExposedLethal && p.Field.Count == 0) && p.Grave.Contains(CardId.SageWithEyesOfBlue))
                    yield return new Step(CardId.SynchroRumble, CardId.SageWithEyesOfBlue);
                else if (p.ExposedLethal && p.Field.Count == 0 && p.Grave.Contains(CardId.EffectVeiler))
                    yield return new Step(CardId.SynchroRumble, CardId.EffectVeiler);
            }
            if (room && p.Lode && !p.LodeLock && !link && !p.Live(CardId.CrimsonDragon) &&
                !(p.Hand.Contains(CardId.SynchroRumble) && p.Grave.Contains(CardId.MaidenOfWhite)) &&
                !(p.Live(CardId.MaidenOfWhite) && p.Grave.Contains(CardId.BlueEyesWhiteDragon) && p.FieldSpell && !p.Used.Contains(CardId.MausoleumOfWhite)) &&
                (revival || p.Deck.Contains(CardId.BlueEyesWhiteDragon)))
                yield return new Step(-CardId.PrimiteLordlyLode, CardId.BlueEyesWhiteDragon);
        }

        private static void BringDragon(Position p, bool deck, bool defense)
        {
            // Only Roar summons in fixed Defense. It can recover a face-up
            // banished Dragon, never a hand copy. Avoid a Fuwalos draw if possible.
            bool recover = defense && (p.DeckTax > 0 || !p.Deck.Contains(CardId.BlueEyesWhiteDragon)) &&
                (p.BanishedDragons > 0 || !p.Valley && p.Grave.Contains(CardId.BlueEyesWhiteDragon));
            bool fromDeck = deck && !recover && p.Deck.Remove(CardId.BlueEyesWhiteDragon);
            bool fromHand = false;
            if (!fromDeck)
            {
                if (defense && p.BanishedDragons > 0)
                    p.BanishedDragons--;
                else if (p.Valley || !p.Grave.Remove(CardId.BlueEyesWhiteDragon))
                {
                    if (defense || !p.Hand.Remove(CardId.BlueEyesWhiteDragon))
                        return;
                    fromHand = true;
                }
            }
            p.Summon(CardId.BlueEyesWhiteDragon, defense ? 0 : 3000, false, fromDeck, fromHand);
            if (p.Search && p.Banish && p.Grave.Contains(CardId.KaibamanTheLegend) && p.Used.Add(-CardId.KaibamanTheLegend))
            {
                p.Grave.Remove(CardId.KaibamanTheLegend);
                p.Fetch(p.Grave.Contains(CardId.BlueEyesUltimateDragon) && !p.Hand.Contains(CardId.BlueEyesChaosMAXDragon) && !p.Grave.Contains(CardId.BlueEyesChaosMAXDragon)
                    ? CardId.BlueEyesChaosMAXDragon : !p.Used.Contains(CardId.DeepEyes) ? CardId.DeepEyes : CardId.BlueEyesJetDragon);
            }
            bool roarRecovery = defense && p.Used.Contains(CardId.RoarOfTheBlueEyedDragons) &&
                p.Used.Contains(CardId.SpiritWithEyesOfBlue) && !p.FieldSpell && !p.Hand.Contains(CardId.MausoleumOfWhite);
            if (!p.Valley && (!p.Live(CardId.SpiritWithEyesOfBlue) || roarRecovery) && p.Slots > 0 && p.SpecialLeft > 0 &&
                p.Grave.Contains(CardId.MaidenOfWhite) && p.Used.Add(-CardId.MaidenOfWhite))
            {
                p.Grave.Remove(CardId.MaidenOfWhite);
                p.Summon(CardId.MaidenOfWhite, 0);
            }
        }

        private static Position Apply(Position initial, Step s)
        {
            Position p = initial.Copy();
            int id = s.Source;
            switch (id)
            {
                case -CardId.SageWithEyesOfBlue:
                    p.Used.Add(id);
                    p.Hand.Remove(CardId.SageWithEyesOfBlue);
                    p.Send(CardId.SageWithEyesOfBlue);
                    p.Release(s.Cost);
                    BringDragon(p, true, false);
                    break;
                case -CardId.MaidenOfWhite:
                    p.Hand.Remove(CardId.MaidenOfWhite);
                    p.Summon(CardId.MaidenOfWhite, 0, true);
                    break;
                case CardId.SageWithEyesOfBlue:
                case CardId.KaibamanTheLegend:
                case CardId.EffectVeiler:
                case CardId.PrimiteDragonEtherBeryl:
                    p.Hand.Remove(id);
                    p.Summon(id, 0, true);
                    if (id == CardId.SageWithEyesOfBlue)
                        p.Fetch(s.Pick);
                    if (id == CardId.PrimiteDragonEtherBeryl && p.Deck.Remove(s.Pick))
                    {
                        p.Backrow--;
                        if (s.Pick == CardId.PrimiteLordlyLode) p.SetLode = true;
                        else p.Beam = true;
                    }
                    if (id == CardId.KaibamanTheLegend && CanKaiba(p) && p.Slots > 0 && p.SpecialLeft > 0)
                    {
                        p.Used.Add(id);
                        BringDragon(p, true, false);
                    }
                    break;
                case CardId.Gogo:
                    if (p.SetBingo) p.Backrow++;
                    else p.Hand.Remove(id);
                    p.SetBingo = false;
                    p.Used.Add(id);
                    p.Send(id, true);
                    p.Fetch(CardId.DeepEyes);
                    break;
                case CardId.DeepEyes:
                    p.Hand.Remove(id);
                    p.Send(id);
                    p.Used.Add(id);
                    p.Fetch(s.Pick);
                    break;
                case CardId.MaidenOfWhite:
                    p.Hand.Remove(id);
                    p.Send(id);
                    p.Used.Add(id);
                    if (!p.Deck.Remove(CardId.TrueLight) && !p.Hand.Remove(CardId.TrueLight))
                        p.Grave.Remove(CardId.TrueLight);
                    p.Light = true;
                    p.Backrow--;
                    break;
                case -CardId.TrueLight:
                    p.Used.Add(id);
                    p.SetLight = false;
                    p.Light = true;
                    break;
                case CardId.TrueLight:
                    p.Used.Add(id);
                    if (s.Pick == CardId.BlueEyesWhiteDragon)
                        BringDragon(p, false, false);
                    else
                    {
                        p.Deck.Remove(s.Pick);
                        p.Backrow--;
                        if (s.Pick == CardId.Wishes) p.SetWishes = true;
                        else if (s.Pick == CardId.Gogo) p.SetBingo = true;
                        else if (s.Pick == CardId.RoarOfTheBlueEyedDragons) p.SetRoar = true;
                        else p.Majesty = true;
                    }
                    break;
                case CardId.Wishes:
                    p.Used.Add(id);
                    if (p.SetWishes) p.Backrow++;
                    else p.Hand.Remove(id);
                    p.SetWishes = false;
                    p.Hand.Remove(s.Cost);
                    p.Send(s.Cost);
                    p.Fetch(s.Pick);
                    p.Fetch(s.Next);
                    p.Send(id, true);
                    break;
                case -CardId.Wishes:
                    p.Used.Add(id);
                    p.Grave.Remove(CardId.Wishes);
                    p.Extra.Remove(s.Pick);
                    p.Equip = s.Pick;
                    p.Backrow--;
                    break;
                case CardId.MausoleumOfWhite:
                    p.Hand.Remove(id);
                    p.FieldSpell = true;
                    break;
                case -CardId.MausoleumOfWhite:
                    p.Used.Add(CardId.MausoleumOfWhite);
                    if (s.Pick == CardId.MaidenOfWhite && p.Sora && p.Live(CardId.DeepEyes) && p.Live(CardId.BlueEyesWhiteDragon) && p.Grave.Contains(CardId.SageWithEyesOfBlue) &&
                        p.Slots > 0 && p.SpecialLeft > 0)
                    {
                        p.Used.Add(-CardId.MausoleumOfWhite);
                        p.Grave.Remove(CardId.SageWithEyesOfBlue);
                        p.Summon(CardId.SageWithEyesOfBlue, 0);
                    }
                    else if (s.Pick == CardId.MaidenOfWhite && p.Grave.Contains(CardId.BlueEyesWhiteDragon) && p.SpecialLeft > 0 && p.Slots > 0)
                    {
                        p.Used.Add(-CardId.MausoleumOfWhite);
                        BringDragon(p, false, false);
                    }
                    if (!p.Deck.Remove(CardId.BlueEyesWhiteDragon))
                        p.Hand.Remove(CardId.BlueEyesWhiteDragon);
                    p.Send(CardId.BlueEyesWhiteDragon);
                    break;
                case CardId.PrimiteLordlyLode:
                    if (!p.SetLode)
                    {
                        p.Hand.Remove(id);
                        p.Backrow--;
                    }
                    p.SetLode = false;
                    p.Lode = true;
                    p.Used.Add(id);
                    p.Fetch(s.Pick);
                    break;
                case -CardId.PrimiteLordlyLode:
                    p.LodeLock = true;
                    BringDragon(p, true, false);
                    break;
                case -CardId.PrimiteDrillbeam:
                    p.Used.Add(id);
                    p.Grave.Remove(CardId.PrimiteDrillbeam);
                    p.Beam = true;
                    p.Backrow--;
                    break;
                case CardId.SpiritWithEyesOfBlue:
                    p.Release(s.Pick);
                    p.Extra.Remove(id);
                    p.Summon(id, 300, false, true);
                    if (p.Used.Add(id) && !p.LodeLock)
                        p.Fetch(CardId.MausoleumOfWhite);
                    break;
                case -CardId.SpiritWithEyesOfBlue:
                    p.Used.Add(id);
                    p.Release(CardId.SpiritWithEyesOfBlue);
                    BringDragon(p, false, false);
                    break;
                case CardId.RoarOfTheBlueEyedDragons:
                    p.Used.Add(id);
                    if (p.SetRoar) p.Backrow++;
                    else p.Hand.Remove(id);
                    p.SetRoar = false;
                    p.Send(id, true);
                    p.DragonOnly = true;
                    BringDragon(p, true, true);
                    break;
                case CardId.HieraticSealOfTheHeavenlySpheres:
                    p.Release(s.Pick);
                    p.Release(s.Next);
                    p.Extra.Remove(id);
                    p.Summon(id, 0, false, true);
                    break;
                case CardId.BlueEyesUltimateSpiritDragon:
                    p.Release(s.Pick);
                    p.Release(s.Next);
                    p.Release(s.Cost);
                    p.Extra.Remove(id);
                    p.Summon(id, 3500, false, true);
                    break;
                case CardId.BlueEyesTyrantDragon:
                case CardId.BlueEyesSpiritDragon:
                    p.Release(s.Pick);
                    if (s.Next != 0) p.Release(s.Next);
                    p.Extra.Remove(id);
                    p.Summon(id, id == CardId.BlueEyesSpiritDragon ? 2500 : 3400, false, true);
                    if (!p.Valley && id == CardId.BlueEyesSpiritDragon && p.Sora && p.Grave.Contains(CardId.DeepEyes) && p.Grave.Contains(CardId.BlueEyesWhiteDragon) &&
                        p.Slots > 0 && p.SpecialLeft > 0 && p.Used.Add(-CardId.DeepEyes))
                    {
                        p.Grave.Remove(CardId.DeepEyes);
                        p.Summon(CardId.DeepEyes, 0);
                    }
                    break;
                case -CardId.BlueEyesSpiritDragon:
                    p.Release(CardId.BlueEyesSpiritDragon);
                    p.Extra.Remove(s.Pick);
                    p.Summon(s.Pick, 0, false, true);
                    if (s.Pick == CardId.CrimsonDragon)
                        p.Fetch(CardId.SynchroRumble);
                    break;
                case -CardId.CrimsonDragon:
                    p.Release(CardId.CrimsonDragon);
                    p.Grave.Remove(CardId.CrimsonDragon);
                    p.Extra.Add(CardId.CrimsonDragon);
                    p.Extra.Remove(s.Pick);
                    p.Summon(s.Pick, s.Pick == CardId.CrimsonDragonQuetzalcoatl ? 0 : 4000, false, true);
                    if (!p.Valley && s.Pick == CardId.CrimsonDragonQuetzalcoatl && p.Slots > 0 && p.SpecialLeft > 0 && p.Grave.Remove(CardId.BlueEyesSpiritDragon))
                    {
                        p.Summon(CardId.BlueEyesSpiritDragon, 2500);
                        p.SpecialLeft = 0;
                    }
                    p.Used.Add(id);
                    break;
                case CardId.UltimateFusion:
                    p.Grave.Remove(CardId.BlueEyesUltimateDragon);
                    p.Extra.Add(CardId.BlueEyesUltimateDragon);
                    if (!p.Grave.Remove(CardId.BlueEyesChaosMAXDragon)) p.Hand.Remove(CardId.BlueEyesChaosMAXDragon);
                    p.Deck.Add(CardId.BlueEyesChaosMAXDragon);
                    p.Hand.Remove(id);
                    p.Send(id, true);
                    p.Extra.Remove(CardId.DragonMasterMagia);
                    p.Summon(CardId.DragonMasterMagia, 5000, false, true);
                    break;
                case CardId.SynchroRumble:
                    p.Hand.Remove(id);
                    p.Send(id, true);
                    p.Grave.Remove(s.Pick);
                    p.Summon(s.Pick, 0);
                    p.Used.Add(id);
                    p.SynchroOnly = true;
                    break;
            }
            return p;
        }

        private static int Evaluate(Position p)
        {
            int value = p.Hand.Count * 5 + (p.Light ? 27 : 0) + (p.FieldSpell ? 9 : 0) +
                (p.Beam || p.Hand.Contains(CardId.PrimiteDrillbeam) ? 30 : 0) + (p.Lode ? 11 : 0) + (p.Majesty ? 16 : 0);
            bool protectedField = p.Live(CardId.StardustSifrDivineDragon);
            foreach (Body b in p.Field)
            {
                if (!b.Live)
                    continue;
                switch (b.Code)
                {
                    case CardId.HieraticSealOfTheHeavenlySpheres: value += 162; break;
                    case CardId.CrimsonDragonQuetzalcoatl: value += 183; break;
                    case CardId.DragonMasterMagia: value += 190; break;
                    case CardId.StardustSifrDivineDragon: value += 155; break;
                    case CardId.CosmicBlazar: value += 118; break;
                    case CardId.BlueEyesUltimateSpiritDragon: value += protectedField ? 108 : 56; break;
                    case CardId.CrimsonDragon: value += p.Live(CardId.BlueEyesUltimateSpiritDragon) ? 80 : 49; break;
                    case CardId.BlueEyesSpiritDragon: value += 57; break;
                    case CardId.BlueEyesTyrantDragon: value += 52 + Math.Min(3, p.Threats) * 13; break;
                    case CardId.BlueEyesWhiteDragon: value += 19; break;
                    case CardId.SpiritWithEyesOfBlue: value += p.Used.Contains(-CardId.SpiritWithEyesOfBlue) ? 1 : 8; break;
                    default: value += b.Tuner ? 8 : 6; break;
                }
            }
            if (p.Equip != 0) value += p.Equip == CardId.BlueEyesUltimateDragon ? 24 : 13;
            if (p.Grave.Contains(CardId.SynchroRumble) && p.Used.Contains(-CardId.MausoleumOfWhite)) value += 7;
            if (p.Hand.Contains(CardId.SynchroRumble) && !p.Live(CardId.SpiritWithEyesOfBlue)) value += 8;
            if (p.Hand.Contains(CardId.EffectVeiler)) value += 8;
            if (p.Used.Contains(CardId.Wishes) && p.Grave.Contains(CardId.Wishes)) value += 6;
            if (p.SetWishes) value += 10;
            if (p.FieldSpell && p.Normal < 2 && p.Hand.Contains(CardId.KaibamanTheLegend)) value += 20;
            if (p.Hand.Contains(CardId.UltimateFusion) && p.Grave.Contains(CardId.BlueEyesUltimateDragon)) value += 24;
            if (p.Grave.Contains(CardId.MaidenOfWhite) && !p.Used.Contains(-CardId.MaidenOfWhite)) value += 6;
            if (p.Attack && p.Threats == 0)
                value += p.Damage >= p.Life ? 1200 : Math.Min(60, p.Damage / 180);
            if (p.Attack && p.Threats > 0)
                value += Math.Min(40, p.Damage / 240);
            // Do not preserve Rumble for a turn the visible attackers can deny.
            if (p.ExposedLethal && p.Field.Count > 0)
                value += 18;
            // The compact Spirit board retains its hand and can use the
            // refreshed True Light on their turn. Charge both Fuwalos draws.
            bool compact = p.Light && p.Live(CardId.BlueEyesSpiritDragon) &&
                p.Used.Contains(CardId.RoarOfTheBlueEyedDragons) && PreserveResponses(p);
            return value - p.Paid * (p.ExposedLethal ? 4 : compact ? 19 : 42) - Math.Min(16, p.Exposed * 3);
        }

        private static int Priority(Position p, Step s)
        {
            if (p.Sora && s.Source == CardId.DeepEyes && s.Pick == CardId.SageWithEyesOfBlue && p.Normal == 0) return 55;
            if (p.Sora && s.Source == CardId.SynchroRumble && p.Live(CardId.CrimsonDragon) && p.Live(CardId.BlueEyesUltimateSpiritDragon))
                return s.Pick == CardId.MaidenOfWhite ? 120 : 112;
            if (p.Sora && s.Source == CardId.Wishes && s.Pick == CardId.UltimateFusion) return 55;
            if (p.Sora && s.Source == CardId.DeepEyes && s.Pick == CardId.KaibamanTheLegend && p.Normal == 1) return 55;
            if (p.Sora && s.Source == CardId.Gogo) return 42;
            if (p.Sora && s.Source == CardId.SpiritWithEyesOfBlue && s.Pick == CardId.MaidenOfWhite && p.Live(CardId.DragonMasterMagia)) return 120;
            if (p.Sora && s.Source == CardId.BlueEyesUltimateSpiritDragon) return 80;
            if (s.Source == CardId.PrimiteDragonEtherBeryl || s.Source == -CardId.PrimiteDrillbeam) return 14;
            if (s.Source == CardId.PrimiteLordlyLode && p.SetLode) return 13;
            if (s.Source == CardId.Wishes && s.Cost == CardId.PrimiteDrillbeam) return 12;
            if (s.Source == CardId.SageWithEyesOfBlue || s.Source == CardId.UltimateFusion) return 11;
            if (s.Source == -CardId.MausoleumOfWhite && s.Pick == CardId.MaidenOfWhite) return 19;
            if (s.Source == -CardId.Wishes && p.Live(CardId.SpiritWithEyesOfBlue) && p.Live(CardId.SageWithEyesOfBlue) && p.Grave.Contains(CardId.PrimiteDragonEtherBeryl))
                return 38;
            if (s.Source == -CardId.SpiritWithEyesOfBlue && p.Grave.Contains(CardId.MaidenOfWhite)) return 18;
            if (s.Source == CardId.MaidenOfWhite || s.Source == -CardId.Wishes) return 10;
            if (s.Source == CardId.TrueLight && s.Pick == CardId.Wishes) return 9;
            if (s.Source == CardId.Wishes) return s.Pick == CardId.UltimateFusion ? 9 : 8;
            if (s.Source == CardId.BlueEyesTyrantDragon || s.Source == CardId.SpiritWithEyesOfBlue) return 7;
            if (s.Source == CardId.MausoleumOfWhite || s.Source == CardId.KaibamanTheLegend) return 6;
            if (s.Source == -CardId.PrimiteLordlyLode) return -1;
            return 0;
        }

        // A live equip, Kaibaman and an unused revival are worth preserving
        // during pruning. Only completed interactions count in the final score.
        private static int Potential(Position p)
        {
            if (p.SpecialLeft == 0 || p.LodeLock || p.Valley)
                return 0;
            int value = 0;
            if (p.Hand.Contains(CardId.UltimateFusion) && !p.SynchroOnly && p.Extra.Contains(CardId.DragonMasterMagia) &&
                (p.Equip == CardId.BlueEyesUltimateDragon || p.Grave.Contains(CardId.BlueEyesUltimateDragon) ||
                    p.Grave.Contains(CardId.Wishes) && p.Banish && p.Extra.Contains(CardId.BlueEyesUltimateDragon)) &&
                (p.Grave.Contains(CardId.BlueEyesChaosMAXDragon) || p.Hand.Contains(CardId.BlueEyesChaosMAXDragon) || p.Search && p.Banish &&
                    (p.Live(CardId.KaibamanTheLegend) || p.Hand.Contains(CardId.KaibamanTheLegend) || p.Grave.Contains(CardId.KaibamanTheLegend) ||
                        p.Hand.Contains(CardId.SageWithEyesOfBlue) && p.Deck.Contains(CardId.KaibamanTheLegend))))
                value += 124;
            if (p.Live(CardId.SpiritWithEyesOfBlue) && p.Grave.Contains(CardId.MaidenOfWhite) && !p.Used.Contains(-CardId.MaidenOfWhite))
                value += 30;
            if (p.Live(CardId.PrimiteDragonEtherBeryl) && p.Grave.Contains(CardId.PrimiteDrillbeam)) value += 32;
            if (p.FieldSpell && !p.Used.Contains(CardId.MausoleumOfWhite) && !p.Used.Contains(-CardId.MausoleumOfWhite) &&
                p.Grave.Contains(CardId.BlueEyesWhiteDragon) && p.Grave.Contains(CardId.MaidenOfWhite) && p.Hand.Contains(CardId.SynchroRumble))
                value += 37;
            return value;
        }

        private static Forecast Search(Position root, HashSet<int> offers, Stopwatch clock, CancellationToken token)
        {
            const int width = 12, depthLimit = 19, nodeLimit = 800;
            var frontier = new List<Forecast> { new Forecast { Last = root } };
            var best = new Forecast { Score = Evaluate(root), Last = root };
            bool matched = false;
            int nodes = 0;
            for (int depth = 0; depth < depthLimit && frontier.Count != 0; ++depth)
            {
                var next = new List<Forecast>();
                foreach (Forecast parent in frontier)
                {
                    foreach (Step step in Expand(parent.Last))
                    {
                        if (depth == 0 && !offers.Contains(step.Source))
                            continue;
                        if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMilliseconds)
                            return null;
                        if (++nodes > nodeLimit)
                            return best;
                        matched = true;
                        Position after = Apply(parent.Last, step);
                        if (after.Slots < 0 || after.SpecialLeft < 0 || after.Backrow < 0)
                            continue;
                        var line = new Forecast
                        {
                            First = depth == 0 ? step : parent.First, Last = after, After = depth == 0 ? after : parent.After,
                            Rank = depth == 0 ? Priority(root, step) : parent.Rank
                        };
                        line.Score = Evaluate(after) - depth + line.Rank;
                        if (line.Score > best.Score)
                            best = line;
                        line.Potential = Potential(after);
                        int index = next.FindIndex(x => x.Score + x.Potential < line.Score + line.Potential);
                        if (index < 0) index = next.Count;
                        if (index < width)
                        {
                            next.Insert(index, line);
                            if (next.Count > width) next.RemoveAt(width);
                        }
                    }
                }
                frontier = next;
            }
            return matched && !token.IsCancellationRequested && clock.ElapsedMilliseconds < BudgetMilliseconds ?
                best : null;
        }

        private int Describe(ExecutorType type, ClientCard card, int desc)
        {
            if (card == null || card.Controller != 0)
                return 0;
            int id = card.Id;
            if (type == ExecutorType.Summon && card.Location == CardLocation.Hand && Bot.Hand.Contains(card))
                return id == CardId.MaidenOfWhite ? -id : card.IsCode(CardId.SageWithEyesOfBlue, CardId.KaibamanTheLegend, CardId.PrimiteDragonEtherBeryl, CardId.EffectVeiler) ? id : 0;
            if (type == ExecutorType.SpSummon && card.Location == CardLocation.Extra && Bot.ExtraDeck.Contains(card))
                return card.IsCode(CardId.SpiritWithEyesOfBlue, CardId.BlueEyesSpiritDragon, CardId.BlueEyesTyrantDragon) ||
                    _sora && card.IsCode(CardId.HieraticSealOfTheHeavenlySpheres, CardId.BlueEyesUltimateSpiritDragon) ? id : 0;
            if (type != ExecutorType.Activate)
                return 0;
            if (card.Location == CardLocation.Grave && Bot.Graveyard.Contains(card))
                return card.IsCode(CardId.Wishes, CardId.PrimiteDrillbeam) && desc == Util.GetStringId(id, 1) ? -id : 0;
            if (card.Location == CardLocation.MonsterZone && Bot.MonsterZone.Contains(card))
                return (id == CardId.SpiritWithEyesOfBlue && desc == Util.GetStringId(id, 2) ||
                    card.IsCode(CardId.BlueEyesSpiritDragon, CardId.CrimsonDragon) && desc == Util.GetStringId(id, 1)) ? -id : 0;
            if (card.Location == CardLocation.SpellZone && Bot.SpellZone.Contains(card) && card.IsFacedown() &&
                id == CardId.TrueLight && desc == 0)
                return -id;
            if (card.Location == CardLocation.SpellZone && Bot.SpellZone.Contains(card) && card.IsFaceup())
            {
                if (id == CardId.TrueLight && desc == Util.GetStringId(id, 0))
                    return id;
                return card.IsCode(CardId.MausoleumOfWhite, CardId.PrimiteLordlyLode) && desc == 0 ? -id : 0;
            }
            if (card.Location != CardLocation.Hand && card.Location != CardLocation.SpellZone ||
                card.Location == CardLocation.Hand && !Bot.Hand.Contains(card) ||
                card.Location == CardLocation.SpellZone && !Bot.SpellZone.Contains(card))
                return 0;
            if (id == CardId.SageWithEyesOfBlue && desc == 0 && card.Location == CardLocation.Hand &&
                Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.KaibamanTheLegend) && c.IsDisabled()))
                return -id;
            if (card.IsCode(CardId.MausoleumOfWhite, CardId.UltimateFusion, CardId.PrimiteLordlyLode) || _sora && id == CardId.Gogo)
                return desc == 0 ? id : 0;
            return card.IsCode(CardId.Wishes, CardId.RoarOfTheBlueEyedDragons, CardId.SynchroRumble, CardId.DeepEyes, CardId.MaidenOfWhite) && desc == Util.GetStringId(id, 0) ? id : 0;
        }

        private static bool AsExpected(Position expected, Position observed)
        {
            return expected.Normal == observed.Normal && expected.Light == observed.Light && expected.SetLight == observed.SetLight &&
                expected.Valley == observed.Valley && expected.Search == observed.Search && expected.Banish == observed.Banish &&
                expected.BanishedDragons == observed.BanishedDragons && expected.SpecialTax == observed.SpecialTax &&
                expected.DeckTax == observed.DeckTax && expected.HandTax == observed.HandTax &&
                expected.Slots == observed.Slots && expected.Backrow == observed.Backrow &&
                expected.Extra.OrderBy(id => id).SequenceEqual(observed.Extra.OrderBy(id => id)) &&
                expected.FieldSpell == observed.FieldSpell && expected.SynchroOnly == observed.SynchroOnly &&
                expected.DragonOnly == observed.DragonOnly && expected.EnemyCards == observed.EnemyCards &&
                expected.Hand.OrderBy(id => id).SequenceEqual(observed.Hand.OrderBy(id => id)) &&
                expected.Grave.OrderBy(id => id).SequenceEqual(observed.Grave.OrderBy(id => id)) &&
                expected.Field.Select(m => m.Code).OrderBy(id => id)
                    .SequenceEqual(observed.Field.Select(m => m.Code).OrderBy(id => id));
        }

        private bool Usable(ClientCard card)
        {
            return !DefaultCheckWhetherCardIsNegated(card) && (!card.IsSpell() || card.Location == CardLocation.Grave
                || !DefaultCheckWhetherSpellActivateWillBeNegated(card));
        }

        private Forecast ChooseLine(MainPhase main)
        {
            var clock = Stopwatch.StartNew();
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_disconnect.Token))
            {
                budget.CancelAfter(BudgetMilliseconds);
                bool entered = false;
                try
                {
                    entered = SearchSlots.Wait(Math.Max(0, BudgetMilliseconds - (int)clock.ElapsedMilliseconds), budget.Token);
                    if (!entered || clock.ElapsedMilliseconds >= BudgetMilliseconds)
                        return null;
                    var offers = new HashSet<int>();
                    foreach (var card in main.SummonableCards)
                        offers.Add(Describe(ExecutorType.Summon, card, 0));
                    foreach (var card in main.SpecialSummonableCards)
                        offers.Add(Describe(ExecutorType.SpSummon, card, 0));
                    for (int i = 0; i < main.ActivableCards.Count; ++i)
                    {
                        ClientCard card = main.ActivableCards[i];
                        int source = Describe(ExecutorType.Activate, card, main.ActivableDescs[i]);
                        if (source != 0 && Usable(card))
                            offers.Add(source);
                    }
                    offers.Remove(0);
                    Position root = Capture();
                    if (_prediction != null && !AsExpected(_prediction, root))
                        Logger.DebugWriteLine("Blue-Eyes_2025: observed result changed, rebuilding from current offers.");
                    _prediction = null;
                    _source = null;
                    if (offers.Count == 0 || clock.ElapsedMilliseconds >= BudgetMilliseconds)
                        return null;
                    return Search(root, offers, clock, budget.Token);
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered)
                        SearchSlots.Release();
                }
            }
        }

        private bool OfferedNow(MainPhase main)
        {
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            for (int i = 0; i < main.ActivableCards.Count; ++i)
                if (main.ActivableCards[i] == Card && main.ActivableDescs[i] == ActivateDescription)
                    return true;
            return false;
        }


        private bool? Planned()
        {
            MainPhase main = Duel.MainPhase;
            if (!_stock && !_variant && !_sora || main == null || Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 &&
                Duel.Phase != DuelPhase.Main2 || Duel.CurrentChain.Count != 0 || CurrentTiming != -1 ||
                Duel.SolvingChainIndex != 0 || AI.SelectingEffectYn || !Bot.DeckTrackingActive ||
                _disconnect.IsCancellationRequested || Bot.Deck.Count + Bot.Hand.Count > 40)
                return null;
            if (_extraPending)
            {
                if (Bot.ExtraDeck.Any(c => c.Id == 0)) return null;
                _extraPending = false;
                if (!MatchesExtra())
                {
                    _stock = _variant = false;
                    return null;
                }
            }
            int source = Describe(Type, Card, ActivateDescription);
            if (source == 0 || !OfferedNow(main))
                return null;
            if (_window != main)
            {
                _window = main;
                _decision = ChooseLine(main);
            }
            Forecast decision = _decision;
            if (decision == null || _disconnect.IsCancellationRequested)
            {
                if (source == CardId.Wishes && normalSummon == 0 &&
                    main.SummonableCards.Any(c => c.IsCode(CardId.SageWithEyesOfBlue, CardId.PrimiteDragonEtherBeryl)))
                    return false;
                return null;
            }
            Step step = decision.First;
            if (source != step.Source || Type == ExecutorType.Activate && !Usable(Card))
                return false;
            if (Type == ExecutorType.Summon)
            {
                normalSummon++;
                if (source == CardId.SageWithEyesOfBlue) nsSage = true;
            }
            if (source == CardId.HieraticSealOfTheHeavenlySpheres || source == CardId.BlueEyesUltimateSpiritDragon)
            {
                var field = Bot.GetFaceupMonsters();
                ClientCard first = field.FirstOrDefault(c => c.Id == step.Pick);
                ClientCard second = field.FirstOrDefault(c => c.Id == step.Next);
                ClientCard third = field.FirstOrDefault(c => c.Id == step.Cost);
                if (first == null || second == null || source == CardId.BlueEyesUltimateSpiritDragon && third == null)
                    return null;
                if (source == CardId.HieraticSealOfTheHeavenlySpheres)
                    AI.SelectMaterials(new[] { first, second }, HintMsg.LinkMaterial);
                else
                    AI.SelectMaterials(new[] { first, second, third }, HintMsg.SynchroMaterial);
            }
            if (source == CardId.SpiritWithEyesOfBlue || source == CardId.BlueEyesSpiritDragon)
            {
                ClientCard first = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == step.Pick);
                if (first == null) return null;
                if (source == CardId.SpiritWithEyesOfBlue)
                    AI.SelectMaterials(first, HintMsg.LinkMaterial);
                else
                {
                    ClientCard second = Bot.GetFaceupMonsters().FirstOrDefault(c => c.CurrentCode == step.Next);
                    if (second == null) return null;
                    AI.SelectMaterials(new[] { first, second }, HintMsg.SynchroMaterial);
                    if (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                        AI.SelectPosition(CardPosition.FaceUpDefence);
                    needBE = false;
                }
            }
            if (source == -CardId.SageWithEyesOfBlue)
            {
                ClientCard target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(step.Cost) && c.IsDisabled() &&
                    c.HasType(CardType.Effect) && CheckCanBeTargeted(c, true, CardType.Monster) &&
                    (c.Sequence < 5 || Bot.MonsterZone.Take(5).Any(m => m == null)));
                if (target == null)
                    return false;
                AI.SelectCard(target);
            }
            if (source == CardId.Wishes)
            {
                ClientCard cost = Bot.Hand.FirstOrDefault(c => c != Card && c.Id == step.Cost);
                if (cost == null) return null;
                AI.SelectCard(cost);
                useWishes = true;
            }
            if (source == CardId.DeepEyes) useDeepEyes = true;
            if (source == CardId.MaidenOfWhite) useMaidenSearch = true;
            if (source == -CardId.SpiritWithEyesOfBlue) ActivateSpiritWithEyesOfBlue = true;
            if (source == -CardId.MausoleumOfWhite || source == -CardId.Wishes || source == CardId.SynchroRumble)
            {
                ClientCard target = (source == CardId.SynchroRumble ? Bot.Graveyard.AsEnumerable() : Bot.GetFaceupMonsters())
                    .FirstOrDefault(c => c.CurrentCode == (source == -CardId.Wishes ? CardId.BlueEyesWhiteDragon : step.Pick));
                if (target == null) return null;
                AI.SelectCard(target);
            }
            if (source == CardId.TrueLight)
                AI.SelectOption(step.Pick == CardId.BlueEyesWhiteDragon ? 0 : 1);
            if (source == CardId.UltimateFusion)
            {
                AI.SelectCard(CardId.DragonMasterMagia);
                AI.SelectNextCard(CardId.BlueEyesChaosMAXDragon);
                AI.SelectNextCard(CardId.BlueEyesUltimateDragon);
            }
            if (Card.IsSpell() && Card.Location == CardLocation.Hand && source != CardId.MausoleumOfWhite)
                SelectSTPlace(null, true);
            _source = Card;
            _committed = step;
            _prediction = decision.After;
            Logger.DebugWriteLine("Blue-Eyes_2025: chose " + source + " target " + step.Pick + " next " +
                step.Next + " cost " + step.Cost + " score " + decision.Score);
            return true;
        }

        private ClientCard ResolvePick(ChainInfo link, IList<ClientCard> cards, int hint)
        {
            if (link == null || link.ActivatePlayer != 0 || link.RelatedCard == null)
                return null;
            if (link.IsActivateCode(CardId.SageWithEyesOfBlue) && hint == HintMsg.AddToHand)
            {
                bool kaiba = _stock && useWishes && !Bot.HasInSpellZone(CardId.TrueLight) && Bot.HasInHand(CardId.UltimateFusion) &&
                    !Bot.HasInHand(CardId.MaidenOfWhite) && !Bot.HasInHand(CardId.KaibamanTheLegend) && Bot.HasInDeck(CardId.KaibamanTheLegend) &&
                    Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.GetFaceupMonsters()).Count(c => c.CurrentCode == CardId.BlueEyesWhiteDragon) +
                        Bot.GetCardCountInDeck(CardId.BlueEyesWhiteDragon) >= 3;
                int wanted = kaiba ? CardId.KaibamanTheLegend : !useMaidenSearch && !Bot.HasInHand(CardId.MaidenOfWhite) ? CardId.MaidenOfWhite :
                    normalSummon < 2 && !Bot.HasInHand(CardId.KaibamanTheLegend) ? CardId.KaibamanTheLegend : CardId.EffectVeiler;
                return cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(wanted));
            }
            if (_source != link.RelatedCard || !link.IsActivateCode(Math.Abs(_committed.Source)))
                return null;
            int id = _committed.Source;
            if (hint == HintMsg.SpSummon && id == -CardId.SageWithEyesOfBlue)
                return cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck &&
                    c.CurrentCode == CardId.BlueEyesWhiteDragon);
            if (hint == HintMsg.SpSummon && id == CardId.RoarOfTheBlueEyedDragons)
            {
                bool avoidDeck = DefaultCheckWhetherEnemyCanDraw() && enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos);
                return cards.Where(c => c.Controller == 0 && c.CurrentCode == CardId.BlueEyesWhiteDragon &&
                    (c.Location == CardLocation.Deck || c.Location == CardLocation.Removed && c.IsFaceup() ||
                    c.Location == CardLocation.Grave && !ValleyActive()))
                    .OrderByDescending(c => (c.Location == CardLocation.Deck) != avoidDeck)
                    .ThenByDescending(c => c.Location == CardLocation.Removed).FirstOrDefault();
            }
            if (hint == HintMsg.AddToHand && id == CardId.Wishes)
                return cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(_committed.Pick, _committed.Next));
            if (hint == HintMsg.AddToHand && id == CardId.DeepEyes ||
                hint == HintMsg.Set && id == CardId.TrueLight ||
                hint == HintMsg.SpSummon && (id == -CardId.BlueEyesSpiritDragon || id == -CardId.CrimsonDragon) ||
                id == -CardId.Wishes && cards.All(c => c.Location == CardLocation.Extra))
                return cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(_committed.Pick));
            return null;
        }

        private void RetireForecast(bool keepResolving = false)
        {
            _prediction = null;
            _decision = null;
            _window = null;
            // A reply invalidates future steps. The already paid effect can
            // still resolve after Crossout, including its own search prompt.
            if (!keepResolving || _source == null || !Duel.CurrentChainInfo.Any(link =>
                link.ActivatePlayer == 0 && link.RelatedCard == _source && link.IsActivateCode(Math.Abs(_committed.Source))))
            {
                _source = null;
                _committed = default(Step);
            }
        }

        public override void OnChainEnd()
        {
            _source = null;
            _committed = default(Step);
            _flippingLight = null;
            base.OnChainEnd();
        }

        private void OnDisconnected(Exception error)
        {
            _disconnect.Cancel();
            RetireForecast();
        }

        public override void OnNewPhase()
        {
            RetireForecast();
            base.OnNewPhase();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0)
            {
                RetireForecast(true);
                return;
            }
            if (card == null) return;
            if (card == _source && _committed.Source != 0 && _committed.Source != CardId.MausoleumOfWhite)
                _used.Add(_committed.Source == -CardId.MausoleumOfWhite ? CardId.MausoleumOfWhite : _committed.Source);
            else if (card.IsCode(CardId.SageWithEyesOfBlue) && card.Location != CardLocation.MonsterZone)
                _used.Add(-CardId.SageWithEyesOfBlue);
            else if (card.IsCode(CardId.TrueLight))
            {
                // In MSG_CHAINING the card is already face up. Use the
                // accepted activation descriptor rather than its position.
                if (card == _flippingLight)
                    _used.Add(-CardId.TrueLight);
                else
                    _used.Add(CardId.TrueLight);
                _flippingLight = null;
            }
            else if (card.IsCode(CardId.RoarOfTheBlueEyedDragons, CardId.SynchroRumble, CardId.SpiritWithEyesOfBlue, CardId.KaibamanTheLegend))
                _used.Add(card.Id);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            ObserveDamagePrevention(link);
            if (Duel.IsCurrentSolvingChainNegated())
            {
                RetireForecast(link != null && link.RelatedCard != _source);
                return;
            }
            if (link == null || link.ActivatePlayer != 0)
                return;
            if (_sora && link.IsActivateCode(CardId.CrimsonDragonQuetzalcoatl) && link.ActivateDescription == Util.GetStringId(CardId.CrimsonDragonQuetzalcoatl, 0))
                _quetzLock = true;
            if (link.IsActivateCode(CardId.TrueLight) && link.RelatedCard == _source && _committed.Source == CardId.TrueLight &&
                _committed.Pick == CardId.RoarOfTheBlueEyedDragons && Bot.HasInSpellZone(CardId.RoarOfTheBlueEyedDragons))
                _recoveryTurn = Duel.Turn;
            if (link.IsActivateCode(CardId.SynchroRumble)) _synchroOnly = true;
            if (link.IsActivateCode(CardId.RoarOfTheBlueEyedDragons) && link.ActivateDescription == Util.GetStringId(CardId.RoarOfTheBlueEyedDragons, 0))
                _dragonOnly = true;
            if (link.IsActivateCode(CardId.PrimiteLordlyLode) && _committed.Source == -CardId.PrimiteLordlyLode)
                _lodeLock = true;
            if (link.RelatedCard == _source)
                _source = null;
        }

        private int _lastTurn, _recoveryTurn;
        private ClientCard _revivedSpirit, _flippingLight;

        private bool QuetzalcoatlEffect()
        {
            if (!_sora || Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.CrimsonDragonQuetzalcoatl, 1))
                return Duel.LastChainPlayer == 1 && Bot.GetFaceupMonsters().Any(c =>
                    c != Card && c.HasRace(CardRace.Dragon) && c.HasType(CardType.Synchro));
            if (ValleyActive())
                return false;
            return ActivateDescription == Util.GetStringId(CardId.CrimsonDragonQuetzalcoatl, 0) ||
                ActivateDescription == -1 && Duel.LastSummonedCards.Contains(Card);
        }

        private bool SealEffect()
        {
            if (!_sora || Card.Location != CardLocation.MonsterZone || Card.Sequence < 5 || Duel.Player != 1 ||
                DefaultCheckWhetherCardIsNegated(Card) || !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => c.IsFaceup()))
                return false;
            AI.SelectCard(Card);
            return true;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            // Quetzalcoatl gains the other Synchros' ATK but has zero DEF.
            if (_sora && cardId == CardId.CrimsonDragonQuetzalcoatl && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (_sora && player == 0 && location == CardLocation.MonsterZone)
            {
                int id = CardIdentity.GetNonAltartCode(cardId);
                int extra = available & Zones.ExtraMonsterZones;
                int main = available & 31;
                if (extra != 0 && (id == CardId.HieraticSealOfTheHeavenlySpheres || id == CardId.DragonMasterMagia &&
                    Bot.HasInMonstersZone(CardId.DeepEyes, faceUp: true)))
                    return extra & -extra;
                if (main != 0 && id != CardId.SpiritWithEyesOfBlue && id != CardId.HieraticSealOfTheHeavenlySpheres)
                    return main & -main;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }


        #region Default
        public override void OnNewTurn()
        {
            RetireForecast();
            if (_lastTurn == 0 || Duel.Turn <= _lastTurn)
            {
                _revivedSpirit = null;
                _recoveryTurn = 0;
                _damagePreventedThrough = 0;
                ValidateBlueEyesList();
                myTurnCount = 0;
                Logger.DebugWriteLine("Blue-Eyes_2025: validated stock " + _stock + ", Primite " + _variant + ", Sora " + _sora);
            }
            _lastTurn = Duel.Turn;
            _used.Clear();
            _flippingLight = null;
            _specials = 0;
            _quetzLock = _synchroOnly = _dragonOnly = _lodeLock = false;
            if (Duel.Player == 0)
            {
                myTurnCount++;
            }
            // reset
            normalSummon = 0;

            useDeepEyes = false;
            useMaidenSearch = false;
            useWishes = false;
            needBE = false;
            nsSage = false;
            ActivateSpiritWithEyesOfBlue = false;
            SSMaiden = false;
            maidenRebornThisTurn = false;

            infiniteImpermanenceList.Clear();
            currentNegateCardList.Clear();
            currentDestroyCardList.Clear();
            enemyPlaceThisTurn.Clear();

            base.OnNewTurn();
        }
        public override bool OnSelectYesNo(int desc)
        {
            // Drillbeam asks only if the field condition can replace the reveal.
            if (desc == Util.GetStringId(CardId.PrimiteDrillbeam, 0))
                return false;
            if (desc == Util.GetStringId(CardId.AmeNoMurakumoNoMitsurugi, 3))
            {
                bool shouldDiscard = Bot.Hand.Count >= 2;
                Logger.DebugWriteLine($"[MURAKUMO] Blue-Eyes_2025 choose discard={shouldDiscard}, hand={Bot.Hand.Count}");
                return shouldDiscard;
            }

            return base.OnSelectYesNo(desc);
        }
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            Logger.DebugWriteLine(
                $"OnSelectCard count={cards?.Count ?? 0}, " +
                $"min={min}, max={max}, hint={hint}");

            if (_sora && solving != null && solving.ActivatePlayer == 0 && cards != null && cards.Count > 0)
            {
                if (solving.IsActivateCode(CardId.Gogo) && hint == HintMsg.AddToHand && min == 3 && max == 3)
                {
                    var deep = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.DeepEyes)).Take(3).ToList();
                    if (deep.Count == 3 && !useDeepEyes && !Bot.HasInHand(CardId.DeepEyes))
                        return deep;
                }
                if (solving.IsActivateCode(CardId.CrimsonDragonQuetzalcoatl))
                {
                    if (hint == HintMsg.SpSummon)
                        return Util.CheckSelectCount(cards.OrderByDescending(c => c.Id == CardId.BlueEyesSpiritDragon).ToList(), cards, min, max);
                    if (hint == HintMsg.ToDeck && min == 1 && max == 1)
                        return new[] { cards.OrderByDescending(c => c == _revivedSpirit)
                            .ThenByDescending(c => c.Id == CardId.BlueEyesSpiritDragon).First() };
                }
                if (solving.IsActivateCode(CardId.HieraticSealOfTheHeavenlySpheres) && min == 1 && max == 1)
                {
                    if (hint == HintMsg.ReturnToHand)
                        return new[] { cards.OrderByDescending(c => c.Controller == 1)
                            .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).First() };
                    if (hint == HintMsg.SpSummon)
                        return new[] { cards.OrderByDescending(c => c.Id == CardId.BlueEyesJetDragon)
                            .ThenByDescending(c => c.Id == CardId.BlueEyesWhiteDragon).First() };
                }
            }
            if (min == 1 && max == 1 && cards != null && cards.Count > 0)
            {
                ClientCard picked = ResolvePick(solving, cards, hint);
                if (picked != null)
                    return new[] { picked };
            }

            if (solving != null && solving.ActivatePlayer == 1 && solving.IsActivateCode(CardId.AmeNoMurakumoNoMitsurugi)
                && cards != null && cards.Count > 0 && (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
                && cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand))
            {
                List<ClientCard> discardOrder = cards.OrderBy(ScoreMurakumoDiscard).ToList();

                ClientCard pick = discardOrder.FirstOrDefault();

                return Util.CheckSelectCount(discardOrder, cards, min, max);
            }

            if (solving != null && solving.ActivatePlayer == 0 &&
                solving.IsActivateCode(CardId.SpiritWithEyesOfBlue) && hint == HintMsg.SpSummon)
            {
                // An Effect Monster revived from the GY has its effects negated and cannot attack.
                var ordered = cards.OrderByDescending(c => c.CurrentCode == CardId.BlueEyesWhiteDragon)
                    .ThenByDescending(c => c.CurrentCode == CardId.BlueEyesWhiteDragon
                        ? c.Location == CardLocation.Grave : c.Location == CardLocation.Hand)
                    .ThenByDescending(c => c.Attack).ToList();
                return Util.CheckSelectCount(ordered, cards, min, max);
            }
            ClientCard activating = solving == null ? Duel.GetCurrentChainCard() : null;
            if (activating != null && activating.Controller == 0 && activating.IsCode(CardId.BlueEyesTyrantDragon) &&
                hint == HintMsg.Set && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave && c.IsTrap()))
                return Util.CheckSelectCount(cards.OrderBy(ScoreTyrantReturn).ToList(), cards, min, max);

            if (min == 1 && max == 1)
            {
                if (activating != null && activating.Controller == 0 && activating.IsCode(CardId.PrimiteDrillbeam))
                {
                    if (hint == HintMsg.Confirm)
                    {
                        ClientCard reveal = cards.FirstOrDefault(c => c.Controller == 0 &&
                            c.Location == CardLocation.Hand && DrillbeamReveal(c));
                        if (reveal != null)
                            return new[] { reveal };
                    }
                    if (hint == HintMsg.Faceup)
                    {
                        ClientCard target = DrillbeamTarget(cards);
                        if (target != null)
                            return new[] { target };
                    }
                }
                if (activating != null && activating.Controller == 0 &&
                    activating.IsCode(CardId.CrimsonDragon) && hint == HintMsg.Faceup)
                {
                    ClientCard target = CrimsonTarget(cards);
                    if (target != null)
                        return new List<ClientCard> { target };
                }
                if (solving != null && solving.ActivatePlayer == 0)
                {
                    // Sifr destroys without targeting, after the negation succeeds.
                    if (solving.IsActivateCode(CardId.StardustSifrDivineDragon) && hint == HintMsg.Destroy)
                    {
                        ClientCard victim = cards.Where(c => c.Controller == 1)
                            .OrderByDescending(c => c.IsFaceup() ? c.Attack + 1 : 0).FirstOrDefault()
                            ?? cards.FirstOrDefault(c => c.IsCode(CardId.StardustSifrDivineDragon));
                        if (victim != null)
                            return new List<ClientCard> { victim };
                    }
                    IEnumerable<int> priority = null;
                    if (solving.IsActivateCode(CardId.PrimiteDragonEtherBeryl))
                    {
                        if (hint == HintMsg.Set)
                            priority = Bot.HasInHandOrInSpellZone(CardId.PrimiteLordlyLode) || !DefaultCheckWhetherBotCanSearch()
                                ? new[] { CardId.PrimiteDrillbeam, CardId.PrimiteLordlyLode }
                                : new[] { CardId.PrimiteLordlyLode, CardId.PrimiteDrillbeam };
                        if (hint == HintMsg.ToGrave)
                            priority = new[] { CardId.BlueEyesWhiteDragon };
                    }
                    if (solving.IsActivateCode(CardId.PrimiteLordlyLode))
                    {
                        if (hint == HintMsg.AddToHand)
                            priority = normalSummon == 0 && !Bot.HasInHandOrHasInMonstersZone(CardId.PrimiteDragonEtherBeryl)
                                ? new[] { CardId.PrimiteDragonEtherBeryl, CardId.PrimiteDrillbeam }
                                : new[] { CardId.PrimiteDrillbeam, CardId.PrimiteDragonEtherBeryl };
                        if (hint == HintMsg.SpSummon)
                        {
                            ClientCard dragon = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.BlueEyesWhiteDragon))
                                .OrderByDescending(c => c.Location == CardLocation.Deck)
                                .ThenByDescending(c => c.Location == CardLocation.Grave).FirstOrDefault();
                            if (dragon != null)
                                return new[] { dragon };
                        }
                    }
                    if (solving.IsActivateCode(CardId.CrimsonDragon))
                    {
                        if (hint == HintMsg.AddToHand)
                            priority = new[] { CardId.SynchroRumble };
                        if (hint == HintMsg.SpSummon)
                            priority = CrimsonSummons();
                    }
                    if (solving.IsActivateCode(CardId.Wishes) && hint == HintMsg.AddToHand)
                        priority = WishesSpells().Concat(WishesTuners());

                    if (priority != null)
                    {
                        foreach (int id in priority)
                        {
                            ClientCard chosen = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id));
                            if (chosen != null)
                                return new List<ClientCard> { chosen };
                        }
                    }
                }
            }

            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }
        public override void OnSpSummoned()
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (_sora && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.CrimsonDragonQuetzalcoatl))
                _revivedSpirit = Duel.SummoningCards.FirstOrDefault(c => c.Controller == 0 && c.Id == CardId.BlueEyesSpiritDragon);
            _specials += Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            base.OnSpSummoned();
        }
        public bool CheckAtAdvantage()
        {
            if (GetProblematicEnemyMonster() == null && Bot.GetMonsters().Any(card => card.IsFaceup()))
            {
                return true;
            }
            return false;
        }
        public bool LockBirdActivate()
        {
            return Duel.Player == 1 && !CheckWhetherNegated();
        }

        public bool AshBlossomActivate()
        {
            if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
            if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC))
            {
                if (CheckAtAdvantage() && Duel.Turn > 1)
                {
                    return false;
                }
            }
            return DefaultAshBlossomAndJoyousSpring();
        }
        public bool MaxxCActivate()
        {
            if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0) return false;
            return DefaultMaxxC();
        }
        public bool CrossoutDesignatorActivate()
        {
            if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
            if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
            {
                ClientCard last = Util.GetLastChainCard();
                int code = Duel.CurrentChainInfo.Last().ActivateOriginalCodeRule;
                if (last.IsMonster() && (last.HasType(CardType.Fusion) || last.HasType(CardType.Synchro) || last.HasType(CardType.Xyz) || last.HasType(CardType.Link)))
                {
                    return false;
                }
                if (code == 0) return false;
                if (DefaultCheckWhetherCardIdIsNegated(code)) return false;
                if (Bot.HasInDeckByOriginalCodeRule(code))
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectAnnounceID(code);
                    currentNegateCardList.AddRange(Enemy.MonsterZone.Where(c => c != null && c.IsFaceup() && c.OriginalCodeRule == code));
                    return true;
                }
            }
            return false;
        }
        public bool InfiniteImpermanenceActivate()
        {
            if (CheckWhetherNegated()) return false;
            foreach (ClientCard m in Enemy.GetMonsters())
            {
                if (m.IsMonsterShouldBeDisabledBeforeItUseEffect() && !m.IsDisabled() && Duel.LastChainPlayer != 0)
                {
                    if (Card.Location == CardLocation.SpellZone)
                    {
                        for (int i = 0; i < 5; ++i)
                        {
                            if (Bot.SpellZone[i] == Card)
                            {
                                infiniteImpermanenceList.Add(i);
                                break;
                            }
                        }
                    }
                    if (Card.Location == CardLocation.Hand)
                    {
                        SelectSTPlace(Card, true);
                    }
                    AI.SelectCard(m);
                    return true;
                }
            }
            ClientCard LastChainCard = Util.GetLastChainCard();
            if (Card.Location == CardLocation.SpellZone)
            {
                int this_seq = -1;
                int that_seq = -1;
                for (int i = 0; i < 5; ++i)
                {
                    if (Bot.SpellZone[i] == Card) this_seq = i;
                    if (LastChainCard != null
                        && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone && Enemy.SpellZone[i] == LastChainCard) that_seq = i;
                    else if (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null
                        && Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFloodgate()) that_seq = i;
                }
                if ((this_seq * that_seq >= 0 && this_seq + that_seq == 4)
                    || (Util.IsChainTarget(Card))
                    || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
                {
                    ClientCard target = GetProblematicEnemyMonster(canBeTarget: true);
                    List<ClientCard> enemyMonsters = Enemy.GetMonsters();
                    AI.SelectCard(target);
                    infiniteImpermanenceList.Add(this_seq);
                    return true;
                }
            }
            if ((LastChainCard == null || LastChainCard.Controller != 1 || LastChainCard.Location != CardLocation.MonsterZone
                || LastChainCard.IsDisabled() || LastChainCard.IsShouldNotBeTarget() || LastChainCard.IsShouldNotBeSpellTrapTarget()))
                return false;

            if (Card.Location == CardLocation.SpellZone)
            {
                for (int i = 0; i < 5; ++i)
                {
                    if (Bot.SpellZone[i] == Card)
                    {
                        infiniteImpermanenceList.Add(i);
                        break;
                    }
                }
            }
            if (Card.Location == CardLocation.Hand)
            {
                SelectSTPlace(Card, true);
            }
            if (LastChainCard != null) AI.SelectCard(LastChainCard);
            else
            {
                List<ClientCard> enemyMonsters = Enemy.GetMonsters();
                enemyMonsters.Sort(CardContainer.CompareCardAttack);
                enemyMonsters.Reverse();
                foreach (ClientCard card in enemyMonsters)
                {
                    if (card.IsFaceup() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget())
                    {
                        AI.SelectCard(card);
                        return true;
                    }
                }
            }
            return true;
        }
        public bool CalledbytheGraveActivate()
        {
            if (CheckWhetherNegated() || !CheckLastChainShouldNegated())
            {
                return false;
            }
            if (Duel.LastChainPlayer == 1)
            {
                if (Util.GetLastChainCard().IsMonster())
                {
                    int code = Duel.CurrentChainInfo.Last().ActivateOriginalCodeRule;
                    if (code == 0) return false;
                    if (DefaultCheckWhetherCardIdIsNegated(code)) return false;
                    if (Util.GetLastChainCard().IsCode(_CardId.MaxxC) && CheckAtAdvantage() && Duel.Turn > 1)
                    {
                        return false;
                    }
                    ClientCard graveTarget = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.OriginalCodeRule == code);
                    if (graveTarget != null)
                    {
                        if (!(Card.Location == CardLocation.SpellZone))
                        {
                            SelectSTPlace(null, true);
                        }
                        AI.SelectCard(graveTarget);
                        currentDestroyCardList.Add(graveTarget);
                        return true;
                    }
                }
                foreach (ClientCard graveCard in Enemy.Graveyard)
                {
                    if (Duel.ChainTargets.Contains(graveCard) && graveCard.IsMonster())
                    {
                        if (!(Card.Location == CardLocation.SpellZone))
                        {
                            SelectSTPlace(null, true);
                        }
                        int code = graveCard.Id;
                        AI.SelectCard(graveCard);
                        currentDestroyCardList.Add(graveCard);
                        return true;
                    }
                }
                if (Duel.ChainTargets.Contains(Card))
                {
                    List<ClientCard> enemyMonsters = Enemy.Graveyard.GetMatchingCards(card => card.IsMonster()).ToList();
                    if (enemyMonsters.Count > 0)
                    {
                        enemyMonsters.Sort(CardContainer.CompareCardAttack);
                        enemyMonsters.Reverse();
                        int code = enemyMonsters[0].Id;
                        AI.SelectCard(code);
                        currentDestroyCardList.Add(enemyMonsters[0]);
                        return true;
                    }
                }
            }
            if (Duel.LastChainPlayer == 1) return false;
            List<ClientCard> targets = GetDangerousCardinEnemyGrave(true);
            if (targets.Count > 0)
            {
                int code = targets[0].Id;
                if (!(Card.Location == CardLocation.SpellZone))
                {
                    SelectSTPlace(null, true);
                }
                AI.SelectCard(code);
                currentDestroyCardList.Add(targets[0]);
                return true;
            }
            return false;
        }
        public bool SpellSetCheck()
        {
            if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
            List<int> onlyOneSetList = new List<int> { };
            if (onlyOneSetList.Contains(Card.Id) && Bot.HasInSpellZone(Card.Id))
            {
                return false;
            }
            if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
            {

                List<int> avoid_list = new List<int>();
                int setFornfiniteImpermanence = 0;
                for (int i = 0; i < 5; ++i)
                {
                    if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                    {
                        avoid_list.Add(4 - i);
                        setFornfiniteImpermanence += (int)System.Math.Pow(2, 4 - i);
                    }
                }
                if (Bot.HasInHand(_CardId.InfiniteImpermanence))
                {
                    if (Card.IsCode(_CardId.InfiniteImpermanence))
                    {
                        AI.SelectPlace(setFornfiniteImpermanence);
                        return true;
                    }
                    else
                    {
                        SelectSTPlace(Card, false, avoid_list);
                        return true;
                    }
                }
                else
                {
                    SelectSTPlace();
                }
                return true;
            }
            return false;
        }
        public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
        {
            List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
                (!onlyMonster || card.IsMonster()) && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantom) || card.HasSetcode(SetcodeHorus) || card.HasSetcode(SetcodeDarkWorld) || card.HasSetcode(SetcodeSkyStriker))).ToList();
            List<int> dangerMonsterIdList = new List<int> { 99937011, 63542003, 9411399, 28954097, 30680659, 32731036 };
            result.AddRange(Enemy.Graveyard.GetMatchingCards(card => dangerMonsterIdList.Contains(card.Id)));
            return result;
        }
        public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0)
        {
            bool isMonster = type == 0 && Card.IsMonster();
            isMonster |= ((int)type & (int)CardType.Monster) != 0;
            bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
            isSpellOrTrap |= (((int)type & (int)CardType.Spell) != 0) || (((int)type & (int)CardType.Trap) != 0);
            bool isCounter = ((int)type & (int)CardType.Counter) != 0;
            if (isSpellOrTrap && toFieldCheck && CheckSpellWillBeNegate(isCounter))
                return true;
            if (DefaultCheckWhetherCardIsNegated(Card)) return true;
            if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
            {
                if ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense())
                {
                    if (DefaultCheckWhetherNumber41IsActive()) return true;
                }
                if (Enemy.HasInSpellZone(CardId.SkillDrain, true)) return true;
            }
            if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
            return false;
        }
        public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
        {
            if (card == null) card = Card;
            List<int> list = new List<int>();
            for (int seq = 0; seq < 5; ++seq)
            {
                if (Bot.SpellZone[seq] == null)
                {
                    if (avoidImpermanence && infiniteImpermanenceList.Contains(seq)) continue;
                    //if (card != null && card.Location == CardLocation.Hand && avoidImpermanence && infiniteImpermanenceList.Contains(seq)) continue;
                    if (avoidList != null && avoidList.Contains(seq)) continue;
                    list.Add(seq);
                }
            }
            Util.ShuffleListInPlace(list);
            if (avoidImpermanence && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled()))
            {
                foreach (int seq in list)
                {
                    ClientCard enemySpell = Enemy.SpellZone[4 - seq];
                    if (enemySpell != null && enemySpell.IsFacedown()) continue;
                    int zone = (int)System.Math.Pow(2, seq);
                    AI.SelectPlace(zone);
                    return;
                }
            }
            foreach (int seq in list)
            {
                int zone = (int)System.Math.Pow(2, seq);
                AI.SelectPlace(zone);
                return;
            }
            AI.SelectPlace(0);
        }
        public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
        {
            if (target == null) target = Card;
            if (target.Location != CardLocation.SpellZone && target.Location != CardLocation.Hand) return false;

            if (Enemy.HasInMonstersZone(CardId.NaturalExterio, true) && !isCounter) return true;
            if (target.IsSpell())
            {
                if (Enemy.HasInMonstersZone(CardId.NaturalBeast, true)) return true;
                if (Enemy.HasInSpellZone(CardId.ImperialOrder, true) || Bot.HasInSpellZone(CardId.ImperialOrder, true)) return true;
                if (Enemy.HasInMonstersZone(CardId.SwordsmanLV7, true) || Bot.HasInMonstersZone(CardId.SwordsmanLV7, true)) return true;
            }
            if (target.IsTrap() && (Enemy.HasInSpellZone(CardId.RoyalDecree, true) || Bot.HasInSpellZone(CardId.RoyalDecree, true))) return true;
            if (target.Location == CardLocation.SpellZone && (target.IsSpell() || target.IsTrap()))
            {
                int selfSeq = -1;
                for (int i = 0; i < 5; ++i)
                {
                    if (Bot.SpellZone[i] == Card) selfSeq = i;
                }
                if (infiniteImpermanenceList.Contains(selfSeq)) return true;
            }
            return false;
        }
        public bool CheckLastChainShouldNegated()
        {
            ClientCard lastcard = Util.GetLastChainCard();
            if (lastcard == null || lastcard.Controller != 1) return false;
            if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
            if (notToNegateIdList.Contains(lastcard.Id)) return false;
            if (DefaultCheckWhetherCardIsNegated(lastcard)) return false;
            if (Duel.Turn == 1 && lastcard.IsCode(_CardId.MaxxC)) return false;

            return true;
        }
        public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
        {
            ClientCard floodagateCard = Enemy.GetMonsters().Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
                && c.IsFloodgate() && c.IsFaceup()
                && CheckCanBeTargeted(c, canBeTarget, selfType)
                && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (floodagateCard != null) return floodagateCard;

            ClientCard dangerCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
                && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
                && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (dangerCard != null) return dangerCard;

            ClientCard invincibleCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
                && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
                && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (invincibleCard != null) return invincibleCard;

            ClientCard equippedCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
                && c.EquipCards.Count > 0 && CheckCanBeTargeted(c, canBeTarget, selfType)
                && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (equippedCard != null) return equippedCard;

            ClientCard enemyExtraMonster = Enemy.MonsterZone.Where(c => c != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
                && (c.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz) || (c.HasType(CardType.Link) && c.LinkCount >= 2))
                && CheckCanBeTargeted(c, canBeTarget, selfType) && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (enemyExtraMonster != null) return enemyExtraMonster;

            if (attack >= 0)
            {
                if (attack == 0)
                    attack = Util.GetBestAttack(Bot);
                ClientCard betterCard = Enemy.MonsterZone.Where(card => card != null
                    && card.GetDefensePower() >= attack && card.GetDefensePower() > 0 && card.IsAttack() && CheckCanBeTargeted(card, canBeTarget, selfType)
                    && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).OrderByDescending(card => card.Attack).FirstOrDefault();
                if (betterCard != null) return betterCard;
            }
            return null;
        }
        public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
        {
            if (card == null) return true;
            if (canBeTarget)
            {
                if (card.IsShouldNotBeTarget()) return false;
                if (((int)selfType & (int)CardType.Monster) > 0 && card.IsShouldNotBeMonsterTarget()) return false;
                if (((int)selfType & (int)CardType.Spell) > 0 && card.IsShouldNotBeSpellTrapTarget()) return false;
                if (((int)selfType & (int)CardType.Trap) > 0 && (card.IsShouldNotBeSpellTrapTarget() && !card.IsDisabled())) return false;
            }
            return true;
        }
        public bool CheckShouldNotIgnore(ClientCard cards)
        {
            return !currentDestroyCardList.Contains(cards) && !currentNegateCardList.Contains(cards);
        }
        public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
        {
            List<ClientCard> resultList = new List<ClientCard>();

            List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c?.Data != null && !currentDestroyCardList.Contains(c)
                && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
            if (floodagateList.Count > 0) resultList.AddRange(floodagateList);

            List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
                && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
            if (problemEnemySpellList.Count > 0) resultList.AddRange(Util.ShuffleList(problemEnemySpellList));

            List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
                && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
            if (dangerList.Count > 0 && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

            List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
                && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
            if (invincibleList.Count > 0) resultList.AddRange(invincibleList);

            List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c)).OrderByDescending(card => card.Attack).ToList();
            if (enemyMonsters.Count > 0)
            {
                foreach (ClientCard target in enemyMonsters)
                {
                    if ((target.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                            || (target.HasType(CardType.Link) && target.LinkCount >= 2))
                        && !resultList.Contains(target) && CheckCanBeTargeted(target, canBeTarget, selfType))
                    {
                        resultList.Add(target);
                    }
                }
            }

            List<ClientCard> spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !currentDestroyCardList.Contains(c)
                && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous) && CheckCanBeTargeted(c, canBeTarget, selfType)
                && !notToDestroySpellTrap.Contains(c.Id)).ToList();
            if (spells.Count > 0 && !ignoreSpells) resultList.AddRange(Util.ShuffleList(spells));

            return resultList;
        }
        public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = false, CardType selfType = 0)
        {
            List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget, selfType: selfType);
            List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
                && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList();
            enemyMonster.Sort(CardContainer.CompareCardAttack);
            enemyMonster.Reverse();
            targetList.AddRange(enemyMonster);
            targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && enemyPlaceThisTurn.Contains(card)).ToList()));
            targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && !enemyPlaceThisTurn.Contains(card)).ToList()));
            targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown() && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList()));

            return targetList;
        }
        public List<ClientCard> GetMonsterListForTargetNegate(bool canBeTarget = false, CardType selfType = 0)
        {
            List<ClientCard> resultList = new List<ClientCard>();
            if (CheckWhetherNegated())
            {
                return resultList;
            }

            ClientCard target = Enemy.MonsterZone.FirstOrDefault(card => card?.Data != null
                    && card.IsMonsterShouldBeDisabledBeforeItUseEffect() && card.IsFaceup() && !card.IsShouldNotBeTarget()
                    && CheckCanBeTargeted(card, canBeTarget, selfType)
                    && !currentNegateCardList.Contains(card));
            if (target != null)
            {
                resultList.Add(target);
            }

            foreach (ClientCard chainingCard in Duel.CurrentChain)
            {
                if (chainingCard.Location == CardLocation.MonsterZone && chainingCard.Controller == 1 && !chainingCard.IsDisabled()
                && CheckCanBeTargeted(chainingCard, canBeTarget, selfType) && !currentNegateCardList.Contains(chainingCard))
                {
                    resultList.Add(chainingCard);
                }
            }

            return resultList;
        }
        public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false)
        {
            ClientCard card = GetProblematicEnemyMonster(0, canBeTarget);
            if (card != null) return card;
            card = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
            if (card != null) return card;
            List<ClientCard> monsters = Enemy.GetMonsters().Where(c => !canBeTarget || !c.IsShouldNotBeTarget()).ToList();
            if (monsters.Count > 0 && !onlyFaceup) return Util.ShuffleList(monsters)[0];
            return null;
        }
        public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false)
        {
            List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null
                && c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
            if (problemEnemySpellList.Count > 0)
            {
                return Util.ShuffleList(problemEnemySpellList)[0];
            }

            List<ClientCard> spells = Enemy.GetSpells().Where(card => !(card.IsFaceup() && card.IsCode(_CardId.EvenlyMatched))).ToList();

            List<ClientCard> faceUpList = spells.Where(ecard => ecard.IsFaceup() && (ecard.HasType(CardType.Continuous) || ecard.HasType(CardType.Field) || ecard.HasType(CardType.Pendulum))).ToList();
            if (faceUpList.Count > 0)
            {
                return Util.ShuffleList(faceUpList)[0];
            }

            if (spells.Count > 0 && !onlyFaceup)
            {
                return Util.ShuffleList(spells)[0];
            }

            return null;
        }
        public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false)
        {
            ClientCard card = GetBestEnemyMonster(onlyFaceup, canBeTarget);
            if (card != null) return card;

            card = GetBestEnemySpell(onlyFaceup, canBeTarget);
            if (card != null) return card;

            if (checkGrave && Enemy.Graveyard.Count > 0)
            {
                List<ClientCard> graveMonsterList = Enemy.Graveyard.GetMatchingCards(c => c.IsMonster()).ToList();
                if (graveMonsterList.Count > 0)
                {
                    graveMonsterList.Sort(CardContainer.CompareCardAttack);
                    graveMonsterList.Reverse();
                    return graveMonsterList[0];
                }
                return Util.ShuffleList(Enemy.Graveyard.ToList())[0];
            }
            return null;
        }
        private bool Repos()
        {
            bool enemyBetter = Util.IsAllEnemyBetter(true);

            if (Card.IsAttack() && enemyBetter)
                return true;
            if (Card.IsFacedown())
                return true;
            if (Card.IsDefense() && !enemyBetter && Card.Attack >= Card.Defense)
                return true;
            if (Card.IsDefense() && Card.IsCode(CardId.BlueEyesSpiritDragon, CardId.StardustSifrDivineDragon, CardId.BlueEyesUltimateSpiritDragon, CardId.CosmicBlazar))
                return true;
            if (Card.IsAttack() && Card.IsCode(CardId.SageWithEyesOfBlue, CardId.KaibamanTheLegend, CardId.MaidenOfWhite))
                return true;
            return false;
        }
        private bool DontSelfNG() { return Duel.LastChainPlayer != 0; }
        #endregion

        #region WorkSpace
        private bool BerylSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Duel.Player != 0 || normalSummon != 0 || Bot.GetSpellCountWithoutField() >= 5 ||
                !(Bot.HasInDeck(CardId.PrimiteLordlyLode) || Bot.HasInDeck(CardId.PrimiteDrillbeam)))
                return false;
            ++normalSummon;
            return true;
        }

        private bool BerylEffect()
        {
            if (CheckWhetherNegated())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Player == 0 && Duel.Phase == DuelPhase.Standby &&
                    (Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon) || ControlsBlueEyes());
            if (Card.Location != CardLocation.MonsterZone)
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.PrimiteDragonEtherBeryl, 0)
                || (ActivateDescription == -1 && Duel.LastSummonedCards.Contains(Card)))
                return Bot.GetSpellCountWithoutField() < 5 &&
                    (Bot.HasInDeck(CardId.PrimiteLordlyLode) || Bot.HasInDeck(CardId.PrimiteDrillbeam));

            // Keep the Link material for Spirit and keep the Primite body for Drillbeam's reset.
            return ActivateDescription == Util.GetStringId(CardId.PrimiteDragonEtherBeryl, 1)
                && !Bot.HasInGraveyard(CardId.PrimiteDrillbeam) && Bot.HasInDeck(CardId.BlueEyesWhiteDragon)
                && !Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon)
                && !Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.SpiritWithEyesOfBlue))
                && (Bot.HasInSpellZone(CardId.TrueLight) || Bot.HasInGraveyard(CardId.PrimiteDragonEtherBeryl));
        }

        private bool ControlsBlueEyes()
        {
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.BlueEyesWhiteDragon));
        }

        private bool LordlyLodeSearch()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            return (Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.IsFacedown()))
                && DefaultCheckWhetherBotCanSearch() && !CheckWhetherNegated(true, true)
                && (Bot.HasInDeck(CardId.PrimiteDrillbeam) || Bot.HasInDeck(CardId.PrimiteDragonEtherBeryl));
        }

        private bool LordlyLodeSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup() || Duel.Player != 0 ||
                Duel.CurrentChain.Count != 0 || !Bot.MonsterZone.Take(5).Any(c => c == null) ||
                CheckWhetherNegated(true, true))
                return false;
            if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) &&
                Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon))
                return false;
            return Bot.HasInDeck(CardId.BlueEyesWhiteDragon) || Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon);
        }

        public override int OnAnnounceCard(IList<int> avail)
        {
            ClientCard source = Duel.GetCurrentChainCard();
            if (source != null && source.Controller == 0 && source.IsCode(CardId.PrimiteLordlyLode))
            {
                foreach (int id in avail)
                    if (CardIdentity.GetNonAltartCode(id) == CardId.BlueEyesWhiteDragon)
                        return id;
            }
            return base.OnAnnounceCard(avail);
        }

        private bool DrillbeamReveal(ClientCard c)
        {
            return c.IsCode(CardId.BlueEyesWhiteDragon, CardId.PrimiteLordlyLode, CardId.PrimiteDragonEtherBeryl);
        }

        private ClientCard DrillbeamTarget(IEnumerable<ClientCard> cards)
        {
            ChainInfo opponent = Duel.CurrentChainInfo.LastOrDefault(link => link.ActivatePlayer == 1);
            return cards.Where(c => c != null && c.Controller == 1 && c.IsFaceup() &&
                    (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone || c.Location == CardLocation.FieldZone)
                    && !c.IsDisabled() && !c.HasType(CardType.Normal) && CheckCanBeTargeted(c, true, CardType.Spell))
                .OrderByDescending(c => opponent != null && c == opponent.RelatedCard)
                .ThenByDescending(c => c.IsFloodgate()).ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool DrillbeamEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Card.Location == CardLocation.Grave)
                return Duel.Player == 0 && Bot.GetSpellCountWithoutField() < 5 &&
                    Bot.HasInMonstersZone(CardId.PrimiteDragonEtherBeryl, faceUp: true) &&
                    !DefaultCheckWhetherCardIsNegated(Card);
            if (CheckWhetherNegated(true, true) || (!ControlsBlueEyes() && !Bot.Hand.Any(DrillbeamReveal)))
                return false;
            ClientCard target = DrillbeamTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
            if (target == null)
                return false;
            if (Duel.CurrentChain.Count > 0)
                return Duel.LastChainPlayer == 1 && (Duel.GetCurrentChainCard() == target || Util.IsChainTarget(Card));
            return Duel.Player == 0 || target.IsFloodgate() || Enemy.BattlingMonster == target;
        }

        private bool MaidenSearch()
        {
            if (ValleyActive() && Bot.HasInGraveyard(CardId.TrueLight) && !Bot.HasInHand(CardId.TrueLight) &&
                !Bot.HasInDeck(CardId.TrueLight))
                return false;
            if (_stock && Card.Location == CardLocation.MonsterZone &&
                (Bot.HasInHandOrInSpellZone(CardId.RoarOfTheBlueEyedDragons) || ControlsBlueEyes()) &&
                Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, faceUp: true))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (ActivateDescription != Util.GetStringId(CardId.MaidenOfWhite, 0))
            {
                return false;
            }
            if (Card.Location != CardLocation.Hand && !Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInBanished(CardId.TrueLight))
            {
                SelectSTPlace(null, true);
                useMaidenSearch = true;
                return true;
            }
            else if (Card.Location != CardLocation.MonsterZone && !Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInBanished(CardId.TrueLight))
            {
                SelectSTPlace(null, true);
                useMaidenSearch = true;
                return true;
            }
            else
            {
                return false;
            }
        }
        private bool MaidenGY()
        {
            if (Card.Location == CardLocation.Grave && !ValleyActive())
            {
                SSMaiden = true;
                return true;
            }
            else return false;
        }
        private bool DeepEyes()
        {
            if (_sora && !ValleyActive() && Card.Location == CardLocation.Grave && Duel.Player == 0 &&
                (ActivateDescription == Util.GetStringId(CardId.DeepEyes, 1) || ActivateDescription == -1) &&
                Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon) && Bot.HasInMonstersZone(CardId.BlueEyesSpiritDragon, faceUp: true))
                return true;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Card.Location != CardLocation.Hand) return false;
            if (useDeepEyes) return false;

            if (!Bot.HasInHand(CardId.MaidenOfWhite) && !useMaidenSearch && Bot.HasInDeck(CardId.MaidenOfWhite))
            {
                AI.SelectCard(CardId.MaidenOfWhite);
                useDeepEyes = true;
                return true;
            }
            else if (!Bot.HasInHand(CardId.SageWithEyesOfBlue) && !nsSage && Bot.HasInDeck(CardId.SageWithEyesOfBlue))
            {
                AI.SelectCard(CardId.SageWithEyesOfBlue);
                useDeepEyes = true;
                return true;
            }
            else if (!Bot.HasInHand(CardId.KaibamanTheLegend) && normalSummon < 2 && nsSage && Bot.HasInDeck(CardId.KaibamanTheLegend))
            {
                AI.SelectCard(CardId.KaibamanTheLegend);
                useDeepEyes = true;
                return true;
            }
            else if (Bot.HasInDeck(CardId.EffectVeiler))
            {
                AI.SelectCard(CardId.EffectVeiler);
                useDeepEyes = true;
                return true;
            }
            else
            {
                return false;
            }
        }
        private bool MaidenRebornEff()
        {
            if (ValleyActive() || ActivateDescription != Util.GetStringId(CardId.MaidenOfWhite, 2))
                return false;

            if (Card.Location != CardLocation.MonsterZone) return false;
            if (!Bot.MonsterZone.Take(5).Any(c => c == null)) return false;

            var gy = Bot.Graveyard.ToList();

            var be = gy.FirstOrDefault(c => c.CurrentCode == CardId.BlueEyesWhiteDragon);

            var tuner = gy.Where(c => c.Level == 1 && c.IsTuner() && c.HasAttribute(CardAttribute.Light))
                .OrderByDescending(c => _sora && c.Id == CardId.SageWithEyesOfBlue).FirstOrDefault();

            if (be == null && tuner == null) return false;

            if (!Bot.MonsterZone.Any(c => c?.CurrentCode == CardId.BlueEyesWhiteDragon))
                AI.SelectCard(be ?? tuner);
            else
                AI.SelectCard(tuner ?? be);
            maidenRebornThisTurn = true;
            return true;
        }
        private bool SageWithEyesOfBlueSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            bool extraNormal = Bot.HasInGraveyard(CardId.PrimiteDragonEtherBeryl) &&
                Bot.HasInSpellZone(CardId.MausoleumOfWhite) && normalSummon == 1;
            if ((!extraNormal && Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue)) || Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue))
            {
                return false;
            }
            if ((Duel.Turn == 1 || Duel.Turn == 2) && Duel.Player == 0)
            {
                normalSummon += 1;
                nsSage = true;
                return true;
            }
            else if (Duel.Turn > 2 && Duel.Player == 0 && (Bot.HasInDeck(CardId.KaibamanTheLegend) || Bot.HasInDeck(CardId.EffectVeiler)))
            {
                normalSummon += 1;
                nsSage = true;
                return true;
            }
            else
            { return false; }
        }
        private bool KaibamanTheLegendSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            /*if (Bot.HasInSpellZone(CardId.MausoleumOfWhite) && normalSummon < 2)
            {
                normalSummon += 1;
                return true;
            }
            return false;*/
            normalSummon += 1;
            return true;
        }
        private bool KaibamanTheLegend()
        {
            if (Card.Location == CardLocation.MonsterZone) { return true; }
            else if (Card.Location == CardLocation.Grave)
            {
                if (!Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInGraveyard(CardId.MaidenOfWhite) && useDeepEyes == false &&
                    Bot.HasInDeck(CardId.DeepEyes) && !(Bot.HasInHand(CardId.UltimateFusion) && Bot.HasInGraveyard(CardId.BlueEyesUltimateDragon) &&
                        !Bot.HasInHandOrInGraveyard(CardId.BlueEyesChaosMAXDragon) && Bot.HasInDeck(CardId.BlueEyesChaosMAXDragon)))
                {
                    AI.SelectCard(CardId.DeepEyes);
                    return true;
                }
                else if (!Bot.HasInHand(CardId.BlueEyesChaosMAXDragon) && !Bot.HasInGraveyard(CardId.BlueEyesChaosMAXDragon) &&
                         Bot.HasInDeck(CardId.BlueEyesChaosMAXDragon) && !Bot.HasInMonstersZone(CardId.DragonMasterMagia) &&
                         Bot.HasInGraveyard(CardId.BlueEyesUltimateDragon))
                {
                    AI.SelectCard(CardId.BlueEyesChaosMAXDragon);
                    return true;
                }
                if (useDeepEyes == false && Bot.HasInDeck(CardId.DeepEyes))
                {
                    AI.SelectCard(CardId.DeepEyes);
                    return true;
                }
                else if (!Bot.HasInHand(CardId.BlueEyesJetDragon) && !Bot.HasInGraveyard(CardId.BlueEyesJetDragon) && Bot.HasInDeck(CardId.BlueEyesJetDragon))
                {
                    AI.SelectCard(CardId.BlueEyesJetDragon);
                    return true;
                }
                else
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }
        private bool SageWithEyesOfBlueEffect()
        {
            // Search only on resolution. A chained Crossout owns its own banish prompt.
            return Card.Location == CardLocation.MonsterZone && DefaultCheckWhetherBotCanSearch() &&
                (Bot.HasInDeck(CardId.MaidenOfWhite) || Bot.HasInDeck(CardId.KaibamanTheLegend) ||
                    Bot.HasInDeck(CardId.EffectVeiler));
        }
        private bool SageWithEyesOfBlueEffectInHand()
        {
            if (Card.Location != CardLocation.Hand || _used.Contains(-CardId.SageWithEyesOfBlue) ||
                DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!Bot.HasInMonstersZone(new[]
                {
                    CardId.MaidenOfWhite,
                    CardId.SpiritWithEyesOfBlue,
                    CardId.DeepEyes
                }))
            {
                return false;
            }
            AI.SelectCard(CardId.MaidenOfWhite, CardId.SpiritWithEyesOfBlue, CardId.DeepEyes);
            if (Bot.Graveyard.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon))
            {
                AI.SelectNextCard(CardId.BlueEyesJetDragon);
            }
            else
            {
                AI.SelectNextCard(CardId.BlueEyesWhiteDragon);
            }
            return true;
        }
        private bool BlueEyesSpiritDragonEffect()
        {
            // After recovering from a stopped Link, a lone Spirit has no Sifr
            // protection. Keep it through the End Phase and tag on their turn.
            if (_recoveryTurn > 0 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1) &&
                !Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon, notDisabled: true, faceUp: true) &&
                !Bot.HasInMonstersZone(CardId.CrimsonDragon, notDisabled: true, faceUp: true) &&
                !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon, faceUp: true) &&
                Bot.GetFaceupMonsters().Count(c => c.Id == CardId.BlueEyesSpiritDragon) == 1 &&
                !Util.IsChainTarget(Card))
            {
                if (Duel.Player == 0 && Duel.Turn == _recoveryTurn)
                    return false;
                if (Duel.Player == 1 && Duel.Turn == _recoveryTurn + 1 && Duel.CurrentChain.Count == 0 &&
                    (Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1) &&
                    Bot.HasInExtra(CardId.BlueEyesUltimateSpiritDragon))
                {
                    AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                    return true;
                }
            }
            if (_sora && Duel.Player == 1 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1) &&
                Bot.HasInMonstersZone(CardId.CrimsonDragonQuetzalcoatl, faceUp: true) && Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon, faceUp: true) &&
                Bot.HasInExtra(CardId.CrimsonDragon) && Bot.HasInExtra(CardId.StardustSifrDivineDragon) &&
                (Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1) && Duel.CurrentChain.Count == 0)
            {
                AI.SelectCard(CardId.CrimsonDragon);
                return true;
            }
            // The second Spirit must stay on the field as Crimson resolves.
            // Releasing it now strands Quetzalcoatl's revival behind its own lock.
            if (_sora && Duel.Player == 0 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1) &&
                Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon, faceUp: true) &&
                Bot.HasInMonstersZone(CardId.CrimsonDragon, notDisabled: true, faceUp: true) &&
                Bot.HasInGraveyard(CardId.BlueEyesSpiritDragon) && Bot.HasInExtra(CardId.CrimsonDragonQuetzalcoatl) &&
                !Bot.HasInMonstersZone(CardId.HieraticSealOfTheHeavenlySpheres) && !Util.IsChainTarget(Card))
                return false;
            bool paired = _variant && Bot.HasInGraveyard(CardId.PrimiteDragonEtherBeryl) ||
                _stock && !Bot.HasInSpellZone(CardId.TrueLight) &&
                (Bot.HasInGraveyard(CardId.MaidenOfWhite) && Bot.HasInHandOrInSpellZone(CardId.MajestyOfTheWhiteDragons) ||
                    Bot.HasInGraveyard(CardId.KaibamanTheLegend) && Bot.HasInGraveyard(CardId.BlueEyesUltimateDragon) && Bot.HasInHand(CardId.UltimateFusion));
            if (paired && Duel.Player == 0 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1) &&
                !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && !Bot.HasInMonstersZone(CardId.CrimsonDragon) &&
                Bot.HasInExtra(CardId.CrimsonDragon) && !Util.IsChainTarget(Card))
            {
                if (Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null &&
                    Duel.GetCurrentChainCard().IsCode(CardId.SpiritWithEyesOfBlue))
                {
                    AI.SelectCard(CardId.CrimsonDragon);
                    return true;
                }
                if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, notDisabled: true, faceUp: true) &&
                    Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon) && !ActivateSpiritWithEyesOfBlue)
                    return false;
            }
            // Reserve the first Synchro for Crimson after Seal or the natural
            // Ultimate Spirit. Tagging it on summon also loses Deep-Eyes' level.
            if (_sora && Duel.Player == 0 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1) &&
                !Util.IsChainTarget(Card) && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && !Bot.HasInMonstersZone(CardId.HieraticSealOfTheHeavenlySpheres) &&
                (Bot.HasInMonstersZone(CardId.DeepEyes) || Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) && Bot.HasInGraveyard(CardId.KaibamanTheLegend) ||
                Bot.HasInMonstersZone(CardId.DragonMasterMagia) && (Bot.HasInMonstersZone(CardId.MaidenOfWhite) || Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!DontSelfNG()) return false;
            if (Duel.Player == 0 && ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 1))
            {
                if (Bot.HasInMonstersZone(CardId.CrimsonDragon, faceUp: true) && Bot.HasInExtra(CardId.BlueEyesUltimateSpiritDragon) &&
                    !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon, faceUp: true))
                {
                    AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                    return true;
                }
                if (_stock && Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, faceUp: true) && Bot.HasInGraveyard(CardId.KaibamanTheLegend) &&
                    Bot.HasInGraveyard(CardId.BlueEyesUltimateDragon) && Bot.HasInHand(CardId.UltimateFusion) && Bot.HasInExtra(CardId.CrimsonDragon) &&
                    !Bot.HasInGraveyard(CardId.MaidenOfWhite) && Bot.HasInGraveyard(CardId.SageWithEyesOfBlue))
                {
                    AI.SelectCard(CardId.CrimsonDragon);
                    return true;
                }
            }
            ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
            if ((ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 0)) &&
                ((Duel.LastChainPlayer == 1) || (Duel.LastChainPlayer == 0 && currentChain != null && currentChain.IsActivateCode(CardId.TrueLight))))
            {
                Logger.DebugWriteLine("Spirit 1 negate");
                return true;
            }
            else if (Duel.Player == 1 && Util.IsChainTarget(Card))
            {
                Logger.DebugWriteLine("Spirit 2");
                AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                return true;
            }
            else if (Duel.Player == 1 && Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) &&
                     Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon) &&
                     (Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.End))

            {
                Logger.DebugWriteLine("Spirit 3");
                AI.SelectCard(CardId.CrimsonDragon);
                return true;
            }
            else if (Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
            {
                Logger.DebugWriteLine("Spirit 4");
                AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                return true;
            }
            else if (Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) &&
                     (Bot.HasInGraveyard(CardId.MaidenOfWhite) || Bot.HasInGraveyard(CardId.SageWithEyesOfBlue) || Bot.HasInGraveyard(CardId.EffectVeiler)))
            {
                Logger.DebugWriteLine("Spirit 5");
                AI.SelectCard(CardId.CrimsonDragon);
                return true;
            }
            else if (Duel.Player == 0 && Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && !Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon))
            {
                Logger.DebugWriteLine("Spirit 6");
                AI.SelectCard(CardId.CrimsonDragon);
                return true;
            }
            else
            {
                if (Util.IsChainTarget(Card))
                {
                    Logger.DebugWriteLine("Spirit 7");
                    AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                    return true;
                }
                return false;
            }
        }
        // A Level 12 on the board is not enough. Crimson cannot target
        // itself, and the intended Synchro may have been used or removed.
        private ClientCard CrimsonTarget(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c != null && c.IsFaceup() && c.Location == CardLocation.MonsterZone &&
                c.Level == 12 && c.HasType(CardType.Synchro) && c.CurrentCode != CardId.CrimsonDragon)
                .OrderBy(c => c.Controller)
                .ThenByDescending(c => c.IsCode(CardId.BlueEyesUltimateSpiritDragon)).FirstOrDefault();
        }

        private IEnumerable<int> CrimsonSummons()
        {
            if (_sora && !Bot.HasInMonstersZone(CardId.HieraticSealOfTheHeavenlySpheres) && Bot.HasInMonstersZone(CardId.BlueEyesSpiritDragon) &&
                Bot.HasInGraveyard(CardId.BlueEyesSpiritDragon) && Duel.Player == 0)
                yield return CardId.CrimsonDragonQuetzalcoatl;
            if (!Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon))
                yield return CardId.StardustSifrDivineDragon;
            if (!Bot.HasInMonstersZone(CardId.CosmicBlazar))
                yield return CardId.CosmicBlazar;
            if (!Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon))
                yield return CardId.BlueEyesUltimateSpiritDragon;
        }

        private bool CrimsonDragonEffect()
        {
            if (_sora && Duel.Player == 0 && ActivateDescription == Util.GetStringId(CardId.CrimsonDragon, 1) &&
                !Bot.HasInMonstersZone(CardId.HieraticSealOfTheHeavenlySpheres) && !Bot.HasInMonstersZone(CardId.BlueEyesSpiritDragon) &&
                Bot.HasInMonstersZone(CardId.BlueEyesWhiteDragon) && Bot.HasInExtra(CardId.BlueEyesSpiritDragon) &&
                Bot.HasInExtra(CardId.CrimsonDragonQuetzalcoatl) && !Util.IsChainTarget(Card) &&
                (Bot.HasInHandOrInSpellZone(CardId.SynchroRumble) || Bot.HasInDeck(CardId.SynchroRumble) && DefaultCheckWhetherBotCanSearch() ||
                    Bot.GetFaceupMonsters().Any(m => m.IsTuner() && m.Level == 1)))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;

            // The on-summon search does not target a monster. It can arrive
            // as a generic optional trigger, before the second Spirit tags out.
            if (ActivateDescription == Util.GetStringId(CardId.CrimsonDragon, 0) ||
                (ActivateDescription == -1 && Duel.LastSummonedCards.Contains(Card)))
                return DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.SynchroRumble);

            return ActivateDescription == Util.GetStringId(CardId.CrimsonDragon, 1) &&
                CrimsonTarget(Bot.MonsterZone.Concat(Enemy.MonsterZone)) != null &&
                CrimsonSummons().Any(id => Bot.HasInExtra(id));
        }

        private bool BlueEyesSpiritDragonSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if ((Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Bot.HasInMonstersZone(CardId.BlueEyesTyrantDragon, faceUp: true))
            {
                var pair = Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), 9, 1, 1, false, false,
                    c => c.Level == 1, c => c.CurrentCode == CardId.BlueEyesWhiteDragon).FirstOrDefault();
                if (pair != null)
                    AI.SelectMaterials(pair, HintMsg.SynchroMaterial);
            }
            if (Duel.Phase == DuelPhase.Main1)
            {
                if (Duel.Turn == 1)
                {
                    AI.SelectPosition(CardPosition.FaceUpDefence);
                    needBE = false;
                    return true;
                }
                else
                {
                    needBE = false;
                    return true;
                }
            }
            if (Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
                needBE = false;
                return true;
            }
            if (useWishes && (
                Bot.HasInMonstersZone(CardId.EffectVeiler) ||
                Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue) ||
                //(Bot.HasInMonstersZone(CardId.KaibamanTheLegend) && ) ||
                Bot.HasInMonstersZoneOrInGraveyard(CardId.MaidenOfWhite)

                ))
            {
                needBE = true;
            }
            return false;
        }
        private bool FieldSpellFromHandOnly()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Card.Location != CardLocation.Hand)
                return false;
            return true;
        }
        private bool MausoleumOfWhiteEff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            bool canNormal = Bot.HasInHandOrInSpellZone(CardId.MausoleumOfWhite) ? normalSummon < 2 : normalSummon < 1;
            if (Bot.HasInMonstersZone(CardId.MaidenOfWhite) && Bot.Graveyard.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon))
            {
                AI.SelectCard(CardId.MaidenOfWhite);
                return true;
            }
            else if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) && Bot.HasInGraveyard(CardId.MaidenOfWhite))
            {
                if (Bot.Hand.Concat(Bot.Graveyard).Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon) ||
                    (canNormal && Bot.HasInHand(CardId.KaibamanTheLegend)))
                    return false;
                AI.SelectCard(CardId.SpiritWithEyesOfBlue);
                return true;
            }
            return false;
        }
        private int _damagePreventedThrough;

        private void ObserveDamagePrevention(ChainInfo link)
        {
            if (link == null || Duel.IsCurrentSolvingChainNegated())
                return;
            if (link.IsActivateCode(CardId.OneDayOfPeace))
                _damagePreventedThrough = Duel.Turn + 1;
            else if (link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Waboku, CardId.ThreateningRoar))
                _damagePreventedThrough = Math.Max(_damagePreventedThrough, Duel.Turn);
        }

        // At declaration the defenders are just the public board. The core
        // supplies the legal subset later and can change it during a replay.
        private ClientCard LethalTarget(ClientCard attacker, IList<ClientCard> targets)
        {
            if (Duel.Player != 0 || Duel.Turn <= _damagePreventedThrough || Enemy.LifePoints <= 0 ||
                attacker == null || attacker.Controller != 0 || !attacker.IsFaceup() || !attacker.IsAttack() ||
                attacker.Location != CardLocation.MonsterZone || targets == null)
                return null;
            foreach (ClientCard target in targets)
            {
                if (target == null || target.Controller != 1 || target.Location != CardLocation.MonsterZone ||
                    !target.IsFaceup() || !target.IsAttack() || target.Attack < 0 ||
                    attacker.Attack - target.Attack < Enemy.LifePoints)
                    continue;
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (OnPreBattleBetween(attacker, target) &&
                    attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                    return target;
            }
            return null;
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            ClientCard target = LethalTarget(attacker, legalTargets);
            return target == null ? null : new List<ClientCard> { target };
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            foreach (ClientCard attacker in attackers)
            {
                ClientCard target = LethalTarget(attacker, defenders);
                if (target != null)
                    return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        private bool ValleyActive()
        {
            return Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true) ||
                Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true);
        }

        private bool TrueLightEff()
        {
            _flippingLight = Card.Location == CardLocation.SpellZone && Card.IsFacedown() &&
                ActivateDescription == 0 ? Card : null;
            // True Light offers the revival mode before the graveyard filter
            // runs. A hand copy remains legal under either player's field.
            bool graveDragon = Bot.Graveyard.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon);
            bool bewdInHandOrGY = Bot.Hand.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon) ||
                graveDragon && !ValleyActive();
            // The recovered board has no second Synchro. Use the refreshed
            // Trap on their turn to restore the missing body before battle.
            if (_recoveryTurn > 0 && Duel.Player == 1 && Duel.Turn == _recoveryTurn + 1 &&
                (Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1) && Duel.CurrentChain.Count == 0 &&
                Card.IsFaceup() && ActivateDescription == Util.GetStringId(CardId.TrueLight, 0) &&
                !DefaultCheckWhetherCardIsNegated(Card) && !_used.Contains(CardId.TrueLight) &&
                !enemyResolvedEffectIdList.Contains(CardId.MaxxC) && Bot.MonsterZone.Take(5).Any(c => c == null) &&
                !Bot.HasInMonstersZone(CardId.BlueEyesWhiteDragon, faceUp: true) &&
                graveDragon && bewdInHandOrGY)
            {
                AI.SelectOption(0);
                AI.SelectCard(CardId.BlueEyesWhiteDragon);
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            // With the Primite backrow already live, Mausoleum can revive the
            // third Dragon. Reserve the remaining column for Roar and the equip.
            if (_variant && Duel.Player == 0 && Duel.LastChainPlayer != 0 && useWishes &&
                Bot.HasInGraveyard(CardId.PrimiteDragonEtherBeryl) && Bot.HasInHand(CardId.RoarOfTheBlueEyedDragons) && Bot.HasInDeck(CardId.MajestyOfTheWhiteDragons) &&
                Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, faceUp: true) && Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue, faceUp: true) &&
                Bot.HasInSpellZone(CardId.MausoleumOfWhite, true, true) && Bot.GetSpellCountWithoutField() <= 3 &&
                !DefaultCheckWhetherCardIsNegated(Card))
            {
                AI.SelectOption(1);
                AI.SelectCard(CardId.MajestyOfTheWhiteDragons);
                return true;
            }
            if (_sora && Duel.Player == 0 && useWishes && !useDeepEyes && Bot.HasInHand(CardId.UltimateFusion) &&
                !Bot.HasInHand(CardId.KaibamanTheLegend) && !Bot.HasInHand(CardId.DeepEyes) && Bot.HasInDeck(CardId.Gogo) &&
                Bot.GetCardCountInDeck(CardId.DeepEyes) == 3 && DefaultCheckWhetherBotCanSearch() &&
                !DefaultCheckWhetherCardIsNegated(Card) && Duel.LastChainPlayer != 0)
            {
                AI.SelectOption(1);
                AI.SelectCard(CardId.Gogo);
                return true;
            }
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!DontSelfNG()) return false;
            if (Card.IsFaceup() && ActivateDescription == Util.GetStringId(CardId.TrueLight, 0) &&
                (_used.Contains(CardId.TrueLight) || DefaultCheckWhetherCardIsNegated(Card)))
                return false;
            // Responses outside the idle command have no forecast. Bind
            // this choice to Light's own resolving link, even below a reply.
            if (_stock && Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                Card.IsFaceup() && ActivateDescription == Util.GetStringId(CardId.TrueLight, 0) && _source == null)
            {
                Position p = Capture();
                if (CanSetRoar(p) && DirectRoar(p))
                {
                    AI.SelectOption(1);
                    SelectSTPlace(null, true);
                    _source = Card;
                    _committed = new Step(CardId.TrueLight, CardId.RoarOfTheBlueEyedDragons);
                    return true;
                }
            }

            if (DefaultCheckWhetherBotCanSearch() && !Bot.HasInHand(CardId.Wishes) && !Bot.HasInGraveyard(CardId.Wishes) && !useWishes &&
                Duel.Player == 0 && Bot.HasInDeck(CardId.Wishes))
            {
                Logger.DebugWriteLine("TrueLight Search Wishes");
                AI.SelectOption(1);
                SelectSTPlace(null, true);
                AI.SelectCard(CardId.Wishes);
                return true;
            }
            if (useWishes && needBE && !_used.Contains(CardId.RoarOfTheBlueEyedDragons) &&
                Duel.Player == 0 && !Bot.HasInGraveyard(CardId.RoarOfTheBlueEyedDragons) &&
                Bot.HasInDeck(CardId.RoarOfTheBlueEyedDragons))
            {
                Logger.DebugWriteLine("TrueLight Search Roar");
                AI.SelectOption(1);
                SelectSTPlace(null, true);
                AI.SelectCard(CardId.RoarOfTheBlueEyedDragons);
                return true;
            }
            else if (bewdInHandOrGY && Bot.HasInMonstersZoneOrInGraveyard(CardId.MaidenOfWhite) &&
                Bot.HasInHand(CardId.SynchroRumble) && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
            {
                Logger.DebugWriteLine("TrueLight SSBE with rumble");
                AI.SelectOption(0);
                return true;
            }
            else if (Bot.Graveyard.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon) && Bot.HasInDeck(CardId.MajestyOfTheWhiteDragons) &&
                     Bot.GetMonsterCount() >= 2 && Bot.HasInGraveyard(CardId.SpiritWithEyesOfBlue))
            {
                Logger.DebugWriteLine("TrueLight Search Majesty");
                AI.SelectOption(1);
                SelectSTPlace(null, true);
                AI.SelectCard(CardId.MajestyOfTheWhiteDragons);
                return true;
            }
            else if (needBE && bewdInHandOrGY && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
            {
                Logger.DebugWriteLine("TrueLight SSBE");
                AI.SelectOption(0);
                return true;
            }
            else if (bewdInHandOrGY && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) &&
                     Bot.HasInHandOrHasInMonstersZone(CardId.MaidenOfWhite) && !Bot.HasInGraveyard(CardId.MaidenOfWhite) &&
                     !Bot.MonsterZone.Any(c => c?.CurrentCode == CardId.BlueEyesWhiteDragon))
            {
                Logger.DebugWriteLine("TrueLight Emergency SSBE");
                AI.SelectOption(0);
                return true;
            }
            Logger.DebugWriteLine("TrueLight Do Nothing");
            return false;
        }
        private IEnumerable<int> WishesSpells()
        {
            if (Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInMonstersZoneOrInGraveyard(CardId.PrimiteDragonEtherBeryl))
                yield return CardId.UltimateFusion;
            yield return CardId.RoarOfTheBlueEyedDragons;
            yield return CardId.MajestyOfTheWhiteDragons;
        }

        private IEnumerable<int> WishesTuners()
        {
            if (!nsSage && !Bot.HasInHand(CardId.SageWithEyesOfBlue))
                yield return CardId.SageWithEyesOfBlue;
            if (!useMaidenSearch && !Bot.HasInHand(CardId.MaidenOfWhite))
                yield return CardId.MaidenOfWhite;
            if (normalSummon < 2)
                yield return CardId.KaibamanTheLegend;
            yield return CardId.EffectVeiler;
        }

        private bool WishesEff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (ActivateDescription == Util.GetStringId(CardId.Wishes, 0))
            {
                // Commit only the cost once both searches make sense. The
                // two AddToHand prompts occur on resolution, after any Ash.
                if (!DefaultCheckWhetherBotCanSearch() || DefaultCheckWhetherCardIsNegated(Card) ||
                    !WishesSpells().Any(id => Bot.HasInDeck(id)) ||
                    !WishesTuners().Any(id => Bot.HasInDeck(id)))
                    return false;
                ClientCard discard = null;
                if (Bot.HasInMonstersZone(CardId.PrimiteDragonEtherBeryl, faceUp: true))
                    discard = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.PrimiteDrillbeam));
                discard = discard ?? PreferDiscard.Select(id => Bot.Hand.FirstOrDefault(c => c != null && c.Id == id))
                    .FirstOrDefault(c => c != null);
                if (discard != null)
                    AI.SelectCard(discard);
                SelectSTPlace(null, true);
                useWishes = true;
                return true;
            }
            if (ActivateDescription == Util.GetStringId(CardId.Wishes, 1))
            {
                Logger.DebugWriteLine("Wishes GY");
                if (Card.Location != CardLocation.Grave) return false;
                ClientCard be = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.CurrentCode == CardId.BlueEyesWhiteDragon);
                if (be == null) return false;
                if (Bot.GetSpellCount() >= 5) return false;
                if (Bot.HasInHandOrInSpellZone(CardId.UltimateFusion) && Bot.HasInExtra(CardId.BlueEyesUltimateDragon) && Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.KaibamanTheLegend))
                {
                    Logger.DebugWriteLine("Magia");
                    AI.SelectCard(be);
                    AI.SelectNextCard(CardId.BlueEyesUltimateDragon);
                }
                else if (!Bot.HasInHandOrInSpellZone(CardId.UltimateFusion) && Bot.HasInExtra(CardId.NeoBlueEyesUltimateDragon))
                {
                    Logger.DebugWriteLine("No Magia");
                    AI.SelectCard(be);
                    AI.SelectNextCard(CardId.NeoBlueEyesUltimateDragon);
                }
                else
                {
                    return false;
                }
                return true;
            }
            return false;
        }
        private bool SpSpiritWithEyesOfBlue()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) || ActivateSpiritWithEyesOfBlue)
                return false;
            ClientCard beryl = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.PrimiteDragonEtherBeryl));
            if (beryl != null)
            {
                if (Bot.HasInHand(CardId.PrimiteDrillbeam) && !useWishes && !Bot.HasInHand(CardId.SageWithEyesOfBlue)
                    && Bot.HasInDeck(CardId.Wishes) && Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.TrueLight)))
                    return false;
                AI.SelectMaterials(beryl, HintMsg.LinkMaterial);
            }
            return true;
        }
        private bool SpiritWithEyesOfBlueEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SpiritWithEyesOfBlue, 0))
            {
                Logger.DebugWriteLine("Link1 on Summon");
                if (!Bot.HasInDeck(CardId.MausoleumOfWhite))
                    return false;
                AI.SelectOption(0);
                return true;
            }
            if (ActivateDescription == Util.GetStringId(CardId.SpiritWithEyesOfBlue, 2))
            {
                // The engine checks zone availability after tributing Spirit and offers the legal summons at resolution.
                if (!Bot.Hand.Concat(Bot.Graveyard).Any(c => c.IsMonster() && c.HasSetcode(0xdd) &&
                    (c.Location == CardLocation.Hand || !ValleyActive()))) return false;
                ActivateSpiritWithEyesOfBlue = true;
                return true;
            }
            return false;
        }
        private bool UltimateFusionEff()
        {
            if (ValleyActive() && (!Bot.HasInHandOrHasInMonstersZone(CardId.BlueEyesChaosMAXDragon) ||
                !Bot.HasInMonstersZone(CardId.BlueEyesUltimateDragon)))
                return false;
            // Chaos MAX can already be in the Grave as Wishes' cost. Spending
            // Fusion now removes Kaibaman's follow-up before the paired tag.
            if (_stock && Duel.Player == 0 && !Util.IsChainTarget(Card) &&
                !Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInGraveyard(CardId.MaidenOfWhite) &&
                Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, notDisabled: true, faceUp: true) &&
                Bot.HasInMonstersZone(CardId.BlueEyesSpiritDragon, notDisabled: true, faceUp: true) &&
                Bot.HasInGraveyard(CardId.KaibamanTheLegend) && Bot.HasInGraveyard(CardId.SageWithEyesOfBlue) &&
                Bot.HasInExtra(CardId.CrimsonDragon) && Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!DontSelfNG()) return false;
            if (Bot.GetMonsterCount() >= 5) return false;
            int targetFusionId = CardId.DragonMasterMagia;
            if (!Bot.HasInExtra(targetFusionId)) return false;
            if (Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.BlueEyesChaosMAXDragon) && Bot.HasInMonstersZoneOrInGraveyard(CardId.BlueEyesUltimateDragon))
            {
                if (ValleyActive())
                {
                    ClientCard chaos = Bot.Hand.Concat(Bot.GetMonsters()).FirstOrDefault(c => c.IsCode(CardId.BlueEyesChaosMAXDragon));
                    ClientCard ultimate = Bot.GetMonsters().FirstOrDefault(c => c.IsCode(CardId.BlueEyesUltimateDragon));
                    if (chaos == null || ultimate == null)
                        return false;
                    AI.SelectCard(targetFusionId);
                    AI.SelectNextCard(chaos);
                    AI.SelectNextCard(ultimate);
                }
                else
                {
                    AI.SelectCard(targetFusionId);
                    AI.SelectNextCard(CardId.BlueEyesChaosMAXDragon);
                    AI.SelectNextCard(CardId.BlueEyesUltimateDragon);
                }
                SelectSTPlace(Card, true);
                return true;
            }
            return false;
        }
        // The Link prevents Maiden from returning on the first summon. Equip
        // that Dragon with Wishes and tribute it for Tyrant. The Link can now
        // revive it with Maiden, leaving Mausoleum available after Rumble.
        private bool RoarBeforeMausoleum()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Card.Location != CardLocation.Hand
                || SSMaiden || ActivateSpiritWithEyesOfBlue || DefaultCheckWhetherCardIsNegated(Card)
                || !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue, notDisabled: true, faceUp: true)
                || !Bot.HasInSpellZone(CardId.MausoleumOfWhite, notDisabled: true, faceUp: true)
                || !Bot.HasInSpellZone(CardId.TrueLight, notDisabled: true, faceUp: true)
                || !Bot.HasInGraveyard(CardId.MaidenOfWhite) || !Bot.HasInGraveyard(CardId.Wishes)
                || !Bot.HasInDeck(CardId.BlueEyesWhiteDragon) || Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.BlueEyesWhiteDragon)
                || Bot.HasInHandOrInSpellZone(CardId.UltimateFusion) || Bot.GetSpellCountWithoutField() >= 4
                || !Bot.HasInExtra(CardId.BlueEyesTyrantDragon) || !Bot.HasInExtra(CardId.NeoBlueEyesUltimateDragon)
                || Bot.MonsterZone.Take(5).Count(c => c == null) < 3)
                return false;
            AI.SelectCard(CardId.BlueEyesWhiteDragon);
            SelectSTPlace(null, true);
            return true;
        }

        private bool RoarOfTheBlueEyedDragonsEff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.GetMonsterCount() >= 5) return false;
            if (Card.Location == CardLocation.Grave) return false;
            if (Bot.HasInGraveyard(CardId.MaidenOfWhite) && SSMaiden == false &&
                Bot.HasInDeck(CardId.BlueEyesWhiteDragon) && (!Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) ||
                    (Bot.HasInGraveyard(CardId.PrimiteDragonEtherBeryl) && Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue))))
            {
                AI.SelectCard(CardId.BlueEyesWhiteDragon);
                SelectSTPlace(null, true);
                return true;
            }
            return false;
        }
        private bool SynchroRumbleEff()
        {
            if (ValleyActive())
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.HasInGraveyard(CardId.MaidenOfWhite) && Bot.MonsterZone.Concat(Bot.Graveyard).Any(c => c?.CurrentCode == CardId.BlueEyesWhiteDragon)
                && maidenRebornThisTurn == false && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
            {
                AI.SelectCard(CardId.MaidenOfWhite);
                SelectSTPlace(null, true);
                return true;
            }
            return false;
        }
        public bool StardustEff()
        {
            // This list has no Level 8 or lower Stardust revival target.
            return Card.Location == CardLocation.MonsterZone && Duel.LastChainPlayer == 1 &&
                Duel.GetCurrentChainCard() != null && !CheckWhetherNegated(true, true, 0);
        }
        public bool Nscount()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.GetMonsterCount() == 0 && Bot.GetMonstersExtraZoneCount() == 0)
            {
                normalSummon += 1;
                return true;
            }
            else
            {
                return false;
            }
        }
        private void AddGogoPick(List<int> picks, int cardId, int want = 1)
        {
            int remain = Bot.GetCardCountInDeck(cardId);
            int already = picks.Count(x => x == cardId);
            int canAdd = Math.Max(0, Math.Min(want, remain - already));

            for (int i = 0; i < canAdd; ++i)
                picks.Add(cardId);
        }
        public bool GogoEff()
        {
            if (_sora)
            {
                bool? planned = Planned();
                if (planned.HasValue)
                    return planned.Value;
            }
            SelectSTPlace(null, true);
            List<int> picks = new List<int>();
            bool noStarterInHand = !Bot.HasInHand(CardId.SageWithEyesOfBlue) && !Bot.HasInHand(CardId.MaidenOfWhite);

            if (!useDeepEyes && !Bot.HasInHand(CardId.DeepEyes) && noStarterInHand)
            {
                AddGogoPick(picks, CardId.DeepEyes, 3);
            }
            else if (!useWishes && !Bot.HasInHand(CardId.Wishes) && noStarterInHand)
            {
                AddGogoPick(picks, CardId.Wishes, 3);
            }
            else
            {
                if (!Bot.HasInHand(CardId.MajestyOfTheWhiteDragons))
                    AddGogoPick(picks, CardId.MajestyOfTheWhiteDragons);
                if (!Bot.HasInHand(CardId.RoarOfTheBlueEyedDragons))
                    AddGogoPick(picks, CardId.RoarOfTheBlueEyedDragons);
                if (!Bot.HasInHand(CardId.UltimateFusion))
                    AddGogoPick(picks, CardId.UltimateFusion);
                if (picks.Count < 3 &&
                    !useDeepEyes &&
                    !Bot.HasInHand(CardId.DeepEyes) &&
                    !Bot.HasInHand(CardId.EffectVeiler))
                {
                    AddGogoPick(picks, CardId.DeepEyes, 3 - picks.Count);
                }
            }
            if (picks.Count < 3) AddGogoPick(picks, CardId.Wishes, 3 - picks.Count);
            if (picks.Count < 3) AddGogoPick(picks, CardId.MajestyOfTheWhiteDragons, 3 - picks.Count);
            if (picks.Count < 3) AddGogoPick(picks, CardId.RoarOfTheBlueEyedDragons, 3 - picks.Count);
            if (picks.Count < 3) AddGogoPick(picks, CardId.UltimateFusion, 3 - picks.Count);
            if (picks.Count < 3) AddGogoPick(picks, CardId.DeepEyes, 3 - picks.Count);

            if (picks.Count >= 3)
                AI.SelectCard(picks.Take(3).ToArray());
            return true;
        }
        public bool MajestyEff()
        {
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0) return false;
            if (CheckWhetherNegated(true, true, CardType.Trap)) return false;

            List<ClientCard> revealCards = new List<ClientCard>();
            revealCards.AddRange(Bot.Graveyard.Where(c => c != null && c.CurrentCode == CardId.BlueEyesWhiteDragon));
            revealCards.AddRange(Bot.GetMonsters().Where(c => c != null && c.IsFaceup() && c.CurrentCode == CardId.BlueEyesWhiteDragon));
            revealCards.AddRange(Bot.Hand.Where(c => c != null && c.CurrentCode == CardId.BlueEyesWhiteDragon));

            int ct = Math.Min(3, Math.Min(revealCards.Count, Enemy.GetFieldCount()));
            if (ct == 0) return false;

            List<ClientCard> targets = GetNormalEnemyTargetList(canBeTarget: false, ignoreCurrentDestroy: false)
                .Where(c => c != null)
                .Distinct()
                .Take(ct)
                .ToList();

            if (targets.Count < ct) return false;

            AI.SelectCard(revealCards.Take(ct).ToArray());
            AI.SelectNextCard(targets);
            return true;
        }
        private bool MagiaEff()
        {
            if (ActivateDescription == Util.GetStringId(CardId.DragonMasterMagia, 1))
            {
                return true;
            }
            if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.DragonMasterMagia, 2))
            {
                ClientCard target = GetUltimateDragonMagiaFloatTarget();
                if (target == null)
                    return false;
                AI.SelectCard(target);
                return true;
            }
            return false;

        }
        private ClientCard GetUltimateDragonMagiaFloatTarget()
        {
            List<ClientCard> candidates = new List<ClientCard>();

            foreach (ClientCard card in Bot.Graveyard)
            {
                if (card != null && UltimateDragonMagiaFloatPriority.Contains(card.Id))
                    candidates.Add(card);
            }

            foreach (ClientCard card in Bot.ExtraDeck)
            {
                if (card != null && UltimateDragonMagiaFloatPriority.Contains(card.Id))
                    candidates.Add(card);
            }

            if (candidates.Count == 0)
                return null;

            foreach (int id in UltimateDragonMagiaFloatPriority)
            {
                ClientCard pick = candidates.FirstOrDefault(c => c.Id == id);
                if (pick != null)
                    return pick;
            }

            return candidates.FirstOrDefault();
        }
        private readonly int[] UltimateDragonMagiaFloatPriority =
        {
            CardId.BlueEyesUltimateSpiritDragon,
            CardId.BlueEyesWhiteDragon,
            CardId.BlueEyesChaosMAXDragon,
            CardId.BlueEyesJetDragon
        };
        private bool UltimateSpiritEff()
        {
            if (ActivateDescription == Util.GetStringId(CardId.BlueEyesUltimateSpiritDragon, 1))
            {
                if (CheckWhetherNegated()) return false;
                if (Duel.LastChainPlayer != 1) return false;
                return true;
            }
            else if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BlueEyesUltimateSpiritDragon, 2))
            {
                return true;
            }
            return false;
        }
        private bool JetEff()
        {
            if (ActivateDescription == Util.GetStringId(CardId.BlueEyesJetDragon, 1)
                || (ActivateDescription == -1 && Card.Location == CardLocation.MonsterZone))
            {
                ClientCard target = GetBestEnemyCard(false, true, false);
                if (target == null) return false;
                AI.SelectCard(target);
                return true;
            }
            else
            {
                return true;
            }
        }
        private bool EmergencyMaidenNS()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            Logger.DebugWriteLine("CheckAtAdvantage: " + CheckAtAdvantage().ToString());
            if (myTurnCount >= 2 && CheckAtAdvantage() == false &&
                (Bot.HasInSpellZone(CardId.TrueLight) || Bot.HasInBanished(CardId.TrueLight)))
            {
                return true;
            }
            return false;
        }

        private bool TyrantEffect()
        {
            return Bot.GetSpellCountWithoutField() < 5;
        }

        private int ScoreTyrantReturn(ClientCard card)
        {
            if (card.IsCode(CardId.TrueLight)) return Bot.HasInSpellZone(CardId.TrueLight) ? 4 : 0;
            if (card.IsCode(CardId.MajestyOfTheWhiteDragons))
            {
                bool hasBEWD = Bot.Hand.Any(c => c.CurrentCode == CardId.BlueEyesWhiteDragon) ||
                               Bot.MonsterZone.Any(c => c != null && c.CurrentCode == CardId.BlueEyesWhiteDragon) ||
                               Bot.Graveyard.Any(c => c != null && c.CurrentCode == CardId.BlueEyesWhiteDragon);
                return hasBEWD ? 1 : 5;
            }
            if (card.IsCode(_CardId.InfiniteImpermanence)) return 2;
            return int.MaxValue;
        }

        private int ScoreMurakumoDiscard(ClientCard card)
        {
            if (card == null)
                return int.MaxValue;

            int score = 10000;

            int copiesInHand = Bot.Hand.Count(c =>
                c != null && c.IsCode(card.Id));

            if (copiesInHand > 1)
                score -= 5000;

            int priorityIndex =
                Array.IndexOf(PreferDiscard, card.Id);

            if (priorityIndex >= 0)
                score += priorityIndex;
            else
                score += PreferDiscard.Length + 100;

            return score;
        }
        #endregion

    }
}
