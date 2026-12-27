using System;
using System.Diagnostics;
using System.Threading;
using YGOSharp.OCGWrapper.Enums;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    [Deck("DarkMagician", "AI_DarkMagician")]
    public class DarkMagicianExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int DarkMagician = 46986414; // Dark Magician
            public const int ApprenticeLllusionMagician = 30603688; // Apprentice Illusion Magician
            public const int WindwitchGlassBell = 71007216; // Windwitch - Glass Bell
            public const int PharaohsServant = 88570003; // Dark Magician, the Pharaoh's Servant (Overframe 88570004)
            public const int MagiciansRod = 7084129; // Magician's Rod
            public const int WindwitchIceBell = 43722862; // Windwitch - Ice Bell
            public const int AshBlossom = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int WindwitchSnowBell = 70117860; // Windwitch - Snow Bell

            // Spell Cards
            public const int DarkMagicalCurtain = 41350417; // Dark Magical Curtain (Overframe 41350418)
            public const int GazeOfTimaeus = 22283204; // The Gaze of Timaeus
            public const int SoulServant = 23020408; // Soul Servant
            public const int DarkMagicAttack = 2314238; // Dark Magic Attack
            public const int UpstartGoblin = 70368879; // Upstart Goblin
            public const int LllusionMagic = 73616671; // Illusion Magic
            public const int DarkMagicalCircle = 47222536; // Dark Magical Circle

            // Trap Cards
            public const int MagicianNavigation = 7922915; // Magician Navigation
            public const int EternalSoul = 48680970; // Eternal Soul
            public const int SolemnStrike = 40605147; // Solemn Strike

            // Extra Deck
            public const int DarkMagicianOfDestruction = 59400890; // Dark Magician of Destruction
            public const int RedEyesDarkDragoon = 37818794; // Red-Eyes Dark Dragoon (Overframe 37818795)
            public const int DarkMagicianTheDragonKnight = 41721210; // Dark Magician the Dragon Knight
            public const int CrystalWingSynchroDragon = 50954680; // Crystal Wing Synchro Dragon
            public const int OddEyesWingDragon = 58074177; // Odd-Eyes Wing Dragon
            public const int ClearWingFastDragon = 90036274; // Clear Wing Fast Dragon
            public const int WindwitchWinterBell = 14577226; // Windwitch - Winter Bell
            public const int OddEyesAbsoluteDragon = 16691074; // Odd-Eyes Absolute Dragon
            public const int Dracossack = 22110647; // Mecha Phantom Beast Dracossack
            public const int BigEye = 80117527; // Number 11: Big Eye
            public const int ApprenticeWitchling = 71384012; // Wee Witch's Apprentice
            public const int VentriloauistsClaraAndLucika = 1482001; // Clara & Rushka, the Ventriloduo
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight

            // Other card references
            public const int ArchfiendsChains = 92936364; // Red Dragon Archfiend's Chains
            public const int DivineAnimaInfinity = 5383983; // Divine Anima Infinity the Omnific Cubic Supreme Lord
            public const int CrimsonNova = 30270176; // Crimson Nova the Dark Cubic Lord
            public const int MagiciansSouls = 97631303; // Magicians' Souls
            public const int Diabellstar = 72270339; // Diabellstar the Black Witch
            public const int Deception = 66328392; // Deception of the Sinful Spoils
            public const int Hallowed = 94845588; // The Hallowed Azamina
            public const int Morrian = 53329234; // Sinful Spoils of Slumber - Morrian
            public const int IllusionOfChaos = 12266229; // Illusion of Chaos
            public const int CrossSheep = 50277355; // Cross-Sheep
            public const int Artemis = 34755994; // Artemis, the Magistus Moon Maiden
            public const int Protectcode = 58036229; // Protectcode Talker
            public const int MuRcielago = 73391962; // Azamina Mu Rcielago
            public const int CharmerQuartet = 27519978; // Charmer Quartet in Bloom
            public const int Zealantis = 45112597; // Worldsea Dragon Zealantis
            public const int Azalea = 98462037; // Sky Striker Ace - Azalea
            public const int FancyBall = 4993187; // W:P Fancy Ball
            public const int IliaSilvia = 46396218; // Azamina Ilia Silvia
            public const int GrinderGolem = 75732622; // Grinder Golem
            public const int MagicianOfLllusion = 35191415; // Magician of Dark Illusion
            public const int SpellbookMagicianOfProphecy = 14824019; // Spellbook Magician of Prophecy
            public const int TheEyeOfTimaeus = 1784686; // The Eye of Timaeus
            public const int SpellbookOfKnowledge = 23314220; // Spellbook of Knowledge
            public const int SpellbookOfSecrets = 89739383; // Spellbook of Secrets
            public const int DarkMagicInheritance = 41735184; // Dark Magic Inheritance
            public const int WonderWand = 67775894; // Wonder Wand
            public const int TroymarePhoenix = 2857636; // Knightmare Phoenix
            public const int TroymareCerberus = 75452921; // Knightmare Cerberus
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int ElShaddollWinda = 94977269; // El Shaddoll Winda
            public const int Waboku = 12607053; // Waboku
            public const int ThreateningRoar = 36361633; // Threatening Roar
            public const int OneDayOfPeace = 33782437; // One Day of Peace
            public const int DarkHole = 53129443; // Dark Hole
            public const int Ultimate = 86221741; // Raidraptor - Ultimate Falcon
            public const int LockBird = 94145021; // Droll & Lock Bird
            public const int Ghost = 59438930; // Ghost Ogre & Snow Rabbit
            public const int GiantRex = 80280944; // Giant Rex
            public const int UltimateConductorTytanno = 18940556; // Ultimate Conductor Tyranno
            public const int SummonSorceress = 61665245; // Summon Sorceress
            public const int CrystronNeedlefiber = 50588353; // Crystron Halqifibrax
            public const int FirewallDragon = 5043010; // Firewall Dragon
            public const int JackKnightOfTheLavenderDust = 28692962; // Mekk-Knight Purple Nightfall
            public const int JackKnightOfTheCobaltDepths = 92204263; // Mekk-Knight Indigo Eclipse
            public const int JackKnightOfTheCrimsonLotus = 56809158; // Mekk-Knight Red Moon
            public const int JackKnightOfTheGoldenBlossom = 29415459; // Mekk-Knight Yellow Star
            public const int JackKnightOfTheVerdantGale = 66022706; // Mekk-Knight Green Horizon
            public const int JackKnightOfTheAmberShade = 93020401; // Mekk-Knight Orange Sunset
            public const int JackKnightOfTheAzureSky = 20537097; // Mekk-Knight Blue Sky
            public const int MekkKnightMorningStar = 72006609; // Mekk-Knight of the Morning Star
            public const int JackKnightOfTheWorldScar = 38502358; // Mekk-Knight Spectrum Supreme
            public const int WhisperOfTheWorldLegacy = 62530723; // World Legacy Whispers
            public const int TrueDepthsOfTheWorldLegacy = 98935722; // World Legacy's Secret
            public const int KeyToTheWorldLegacy = 2930675; // World Legacy Key
        }

        public DarkMagicianExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (ai.Game != null && ai.Game.Connection != null)
                ai.Game.Connection.Disconnected += OnDisconnected;

            //counter
            AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, SolemnStrikeeff);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, ChainEnemy);
            AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCeff);
            //AddExecutor(ExecutorType.Activate, CardId.Scapegoat,Scapegoateff);

            // Use the DARK Extra Deck route before the Windwitch summon lock.
            AddExecutor(ExecutorType.Activate, CardId.GazeOfTimaeus, EvadeChains);
            AddExecutor(ExecutorType.Activate, CardId.RedEyesDarkDragoon, DragoonEffect);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, AzaminaAction);
            AddExecutor(ExecutorType.SpSummon, AzaminaAction);
            AddExecutor(ExecutorType.Summon, CardId.MagiciansRod, MagiciansRodsummon);
            AddExecutor(ExecutorType.Activate, CardId.MagiciansRod, MagiciansRodeff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCircle, OpeningCircle);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCurtain, CurtainEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.DarkMagicianOfDestruction, DestructionSummon);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicianOfDestruction, DestructionSearch);
            // Curtain first links before Soul. Rod first draws before linking.
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => curtainOpened && MasquerenaSummon());
            AddExecutor(ExecutorType.Activate, CardId.SoulServant, SoulServantEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => !curtainOpened && MasquerenaSummon());
            AddExecutor(ExecutorType.Activate, CardId.PharaohsServant, PharaohsServantEffect);
            AddExecutor(ExecutorType.Activate, CardId.GazeOfTimaeus, GazeEffect);
            AddExecutor(ExecutorType.SpellSet, CardId.GazeOfTimaeus, SetGaze);

            //first do
            AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin, UpstartGoblineff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCircle, DarkMagicalCircleeff);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookOfSecrets, SpellbookOfSecreteff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicInheritance, DarkMagicInheritanceeff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicAttack, DarkMagicAttackeff);
            //trap set
            AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike, SetStrike);
            AddExecutor(ExecutorType.SpellSet, CardId.MagicianNavigation, MagicianNavigationset);
            AddExecutor(ExecutorType.SpellSet, CardId.EternalSoul, EternalSoulset);
            /*AddExecutor(ExecutorType.SpellSet, CardId.Scapegoat, Scapegoatset);            
            //sheep
            AddExecutor(ExecutorType.SpSummon, CardId.Hidaruma, Hidarumasp);
            AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
            AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
            AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, Linkuribohsp);
            AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonsp);
            AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragoneff);*/
            //plan A             
            AddExecutor(ExecutorType.Activate, CardId.WindwitchIceBell, WindwitchIceBelleff);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchGlassBell, WindwitchGlassBelleff);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchSnowBell, WindwitchSnowBellsp);
            AddExecutor(ExecutorType.SpSummon, CardId.WindwitchWinterBell, WindwitchWinterBellsp);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchWinterBell, WindwitchWinterBelleff);

            AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragonsp);
            // if fail
            AddExecutor(ExecutorType.SpSummon, CardId.ClearWingFastDragon, ClearWingFastDragonsp);
            AddExecutor(ExecutorType.Activate, CardId.ClearWingFastDragon, ClearWingFastDragoneff);
            // plan B
            //AddExecutor(ExecutorType.Activate, CardId.GrinderGolem, GrinderGolemeff);
            // AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
            //AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpidersp);
            //AddExecutor(ExecutorType.SpSummon, CardId.AkashicMagician);
            //plan C
            AddExecutor(ExecutorType.SpSummon, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragonsp);
            AddExecutor(ExecutorType.Activate, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragoneff);
            AddExecutor(ExecutorType.Activate, CardId.OddEyesWingDragon, OddEyesWingEffect);
            //summon
            AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummonfirst);
            AddExecutor(ExecutorType.Summon, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecysummon);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecyeff);
            AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummon);
            //activate
            AddExecutor(ExecutorType.Activate, CardId.LllusionMagic, LllusionMagiceff);
            AddExecutor(ExecutorType.SpellSet, CardId.LllusionMagic, LllusionMagicset);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookOfKnowledge, SpellbookOfKnowledgeeff);
            AddExecutor(ExecutorType.Activate, CardId.WonderWand, WonderWandeff);
            AddExecutor(ExecutorType.Activate, CardId.TheEyeOfTimaeus, TheEyeOfTimaeuseff);
            AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagiciansp);
            AddExecutor(ExecutorType.Activate, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagicianeff);
            //other thing                     
            AddExecutor(ExecutorType.Activate, CardId.MagicianOfLllusion);
            AddExecutor(ExecutorType.Activate, CardId.MagicianNavigation, MagicianNavigationeff);
            AddExecutor(ExecutorType.Activate, CardId.EternalSoul, EternalSouleff);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, LittleKnightSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.BigEye, BigEyesp);
            AddExecutor(ExecutorType.Activate, CardId.BigEye, BigEyeeff);
            AddExecutor(ExecutorType.SpSummon, CardId.Dracossack, Dracossacksp);
            AddExecutor(ExecutorType.Activate, CardId.Dracossack, Dracossackeff);
            AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeWitchling, ApprenticeWitchlingsp);
            AddExecutor(ExecutorType.Activate, CardId.ApprenticeWitchling, ApprenticeWitchlingeff);
            AddExecutor(ExecutorType.SpSummon, CardId.VentriloauistsClaraAndLucika, VentriloauistsClaraAndLucikasp);
            AddExecutor(ExecutorType.SpellSet, CardId.SoulServant, SetSoulServant);
            AddExecutor(ExecutorType.Repos, MonsterRepos);
            AddExecutor(ExecutorType.MonsterSet, EmergencySet);
        }

        // Idle-command search. The only live objects retained across protocol messages
        // are the current window and the source of a prompt we actually accepted.
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _disconnect = new CancellationTokenSource();
        private const int BudgetMilliseconds = 140;
        private MainPhase _window;
        private Forecast _decision;
        private Position _prediction;
        private ClientCard _source, _directServant;
        private int _directLife, _peaceThrough;
        private bool _noDirectAttack, _battleGaze;
        private int _pick, _stackChoice, _knownTop, _lastTurn, _specials, _summons;
        private bool _ready, _spell, _windExtra, _windOnly, _darkExtra, _destruction, _servant, _gaze, _circleUsed;

        private static readonly int[] Triples = { CardId.DarkMagician, CardId.MagiciansRod, CardId.DarkMagicalCurtain,
            CardId.DarkMagicalCircle, CardId.GazeOfTimaeus, CardId.MagicianNavigation, CardId.EternalSoul };
        private static readonly int[] Pairs = { CardId.ApprenticeLllusionMagician, CardId.WindwitchGlassBell,
            CardId.WindwitchIceBell, CardId.AshBlossom, CardId.SoulServant, CardId.UpstartGoblin, CardId.SolemnStrike };
        private static readonly int[] Singles = { CardId.PharaohsServant, CardId.WindwitchSnowBell, CardId.MaxxC,
            CardId.DarkMagicAttack, CardId.LllusionMagic };
        private static readonly int[] Extra = { CardId.DarkMagicianOfDestruction, CardId.RedEyesDarkDragoon,
            CardId.DarkMagicianTheDragonKnight, CardId.CrystalWingSynchroDragon, CardId.OddEyesWingDragon,
            CardId.ClearWingFastDragon, CardId.WindwitchWinterBell, CardId.OddEyesAbsoluteDragon, CardId.Dracossack,
            CardId.BigEye, CardId.ApprenticeWitchling, CardId.VentriloauistsClaraAndLucika, CardId.Masquerena, CardId.LittleKnight };

        // The Azamina branch is isolated by both loaded lists. Stock Windwitch
        // cards and all Extra Deck copies must match their respective builds.
        private static readonly int[] AzaminaMain = { CardId.MagiciansSouls, CardId.Diabellstar, CardId.Deception, CardId.Hallowed,
            CardId.Morrian, CardId.IllusionOfChaos };
        private static readonly int[] AzaminaLinks = { CardId.CrossSheep, CardId.Artemis, CardId.Protectcode, CardId.FirewallDragon,
            CardId.CharmerQuartet, CardId.Zealantis, CardId.Azalea, CardId.FancyBall };
        private static readonly int[] AzaminaExtra = AzaminaLinks.Concat(new[] { CardId.DarkMagicianOfDestruction,
            CardId.RedEyesDarkDragoon, CardId.LittleKnight, CardId.Masquerena, CardId.MuRcielago, CardId.IliaSilvia }).ToArray();

        private bool _variant, _azPending, _witchRoute, _quartetLock, _zealantisReset, _talkerReturned;
        private readonly HashSet<int> _azUsed = new HashSet<int>();

        private static IEnumerable<int> MainIds(bool azamina)
        {
            var cards = Triples.Concat(Pairs).Concat(Singles);
            if (!azamina)
                return cards;
            return cards.Where(id => id != CardId.WindwitchIceBell && id != CardId.WindwitchSnowBell &&
                id != CardId.WindwitchGlassBell && id != CardId.DarkMagicAttack).Concat(AzaminaMain);
        }

        private bool MatchesExtra(bool azamina)
        {
            return Bot.ExtraDeck.Count == 15 && (azamina ? AzaminaExtra : Extra).All(id =>
                Bot.ExtraDeck.Count(c => c.IsCode(id)) == (id == CardId.RedEyesDarkDragoon ? 2 : 1));
        }

        private bool ValidateMagicianList()
        {
            _variant = _azPending = false;
            if (!Bot.DeckTrackingActive || Bot.Hand.Count + Bot.Deck.Count != 40 || Bot.ExtraDeck.Count != 15)
                return false;
            bool azamina = Bot.HasInDeck(CardId.Diabellstar) || Bot.HasInHand(CardId.Diabellstar);
            foreach (int id in MainIds(azamina))
                if (Bot.GetCardCountInDeck(id) + Bot.Hand.Count(c => c.IsCode(id)) !=
                    (Triples.Contains(id) ? 3 : Pairs.Contains(id) ? 2 : 1))
                    return false;
            if (Bot.ExtraDeck.Any(c => c.Id == 0))
            {
                _azPending = azamina;
                return !azamina;
            }
            if (!MatchesExtra(azamina))
                return false;
            _variant = azamina;
            return true;
        }

        private static bool CanReachSouls(Position p)
        {
            return p.Variant && !p.Redirect && !p.GraveLocked && !p.WitchRoute && p.Banish && p.Search && p.SpecialTax + p.DeckTax == 0 &&
                p.Extra.Contains(CardId.CrossSheep) && p.Extra.Contains(CardId.Protectcode) && p.Extra.Contains(CardId.FirewallDragon)
                && p.Deck.Contains(CardId.Diabellstar) && (p.Deck.Contains(CardId.MagiciansSouls) || p.Hand.Contains(CardId.MagiciansSouls));
        }

        // When the Witch is unavailable as a Souls send, Pharaoh already
        // in hand makes the shorter route live. Keep the name to pay for
        // Destruction, then link it so Gaze can bring out Dragoon in an arrow.
        private static bool ShortRoute(Position p)
        {
            if (!p.Variant || p.WitchRoute || p.Redirect || p.GraveLocked || !p.LinkZone || !p.Gaze ||
                !p.Hand.Contains(CardId.GazeOfTimaeus) || p.Hand.Contains(CardId.MagiciansSouls) ||
                p.Deck.Contains(CardId.Diabellstar) || !p.Extra.Contains(CardId.CrossSheep) ||
                !p.Extra.Contains(CardId.FancyBall) || !p.Extra.Contains(CardId.RedEyesDarkDragoon))
                return false;
            if (p.Has(CardId.MagiciansRod) && p.Has(CardId.DarkMagicianOfDestruction))
                return p.SpecialLeft >= 3 && (p.Has(CardId.PharaohsServant) ||
                    p.Servant && p.Hand.Contains(CardId.PharaohsServant) && p.Slots > 0);
            if (!p.Normal || !p.Servant || !p.Hand.Contains(CardId.PharaohsServant) || p.Slots < 2)
                return false;
            if (p.Has(CardId.DarkMagicianOfDestruction))
                return p.SpecialLeft >= 4 && p.Hand.Contains(CardId.MagiciansRod);
            return p.SpecialLeft >= 5 && p.Has(CardId.DarkMagician) && p.Banish && p.Spell && p.Destruction &&
                p.Extra.Contains(CardId.DarkMagicianOfDestruction) &&
                (p.Hand.Contains(CardId.MagiciansRod) || p.Search && p.Deck.Contains(CardId.MagiciansRod));
        }

        private static bool CanLink(Position p, int id)
        {
            return p.SpecialLeft > 0 && !p.WindExtra && !p.WindOnly && p.Extra.Contains(id);
        }

        private static IEnumerable<Step> AzaminaSteps(Position p)
        {
            bool rod = p.Has(CardId.MagiciansRod);
            bool sheep = p.Ready(CardId.CrossSheep);
            bool souls = p.Has(CardId.MagiciansSouls) || p.Hand.Contains(CardId.MagiciansSouls);
            bool gaze = p.Hand.Contains(CardId.GazeOfTimaeus) && p.Gaze && p.Backrow > 0;
            if (CanLink(p, CardId.CrossSheep) && p.LinkZone && !p.Redirect && rod && gaze)
            {
                if (p.WitchRoute && p.Has(CardId.DarkMagician) && p.Has(CardId.MuRcielago))
                    yield return new Step(CardId.CrossSheep, CardId.DarkMagician, CardId.MuRcielago);
                if (!p.WitchRoute && p.Has(CardId.DarkMagicianOfDestruction) && (souls ||
                    p.Has(CardId.PharaohsServant) && (!p.Extra.Contains(CardId.FancyBall) ||
                        p.Hand.Any(id => id != CardId.GazeOfTimaeus && RevealSpell(id)))))
                    yield return new Step(CardId.CrossSheep, CardId.MagiciansRod, CardId.DarkMagicianOfDestruction);
            }
            if (CanLink(p, CardId.Artemis) && sheep && rod && (p.WitchRoute || souls) &&
                (p.WitchRoute && gaze || !p.WitchRoute && p.Has(CardId.RedEyesDarkDragoon)))
                yield return new Step(CardId.Artemis, CardId.MagiciansRod);
            if (CanLink(p, CardId.Protectcode) && sheep && p.Has(CardId.Artemis) && p.Has(CardId.RedEyesDarkDragoon)
                && (p.WitchRoute && rod || !p.WitchRoute && souls))
                yield return new Step(CardId.Protectcode, CardId.CrossSheep, CardId.Artemis);
            if (CanLink(p, CardId.FirewallDragon) && p.Has(CardId.Protectcode) && (p.WitchRoute ? rod : p.Has(CardId.MagiciansSouls)))
                yield return new Step(CardId.FirewallDragon, CardId.Protectcode, p.WitchRoute ? CardId.MagiciansRod : CardId.MagiciansSouls);
            if (p.Hand.Contains(CardId.MagiciansSouls) && p.Slots > 0 && !p.Redirect && p.SpecialLeft > 0 &&
                !p.Uses.Contains(CardId.MagiciansSouls) && (p.Has(CardId.Protectcode) || p.Has(CardId.Artemis) ||
                    !sheep && !p.Has(CardId.DarkMagician) && !p.Has(CardId.DarkMagicianOfDestruction) &&
                        !p.Hand.Contains(CardId.MagiciansRod) && !p.Hand.Contains(CardId.DarkMagicalCurtain)))
            {
                int send = p.WitchRoute || !p.Deck.Contains(CardId.Diabellstar) ? CardId.DarkMagician : CardId.Diabellstar;
                if (p.Deck.Contains(send))
                    yield return new Step(CardId.MagiciansSouls, 0, send);
            }
            if (!p.GraveLocked && p.Ready(CardId.FirewallDragon) && !p.Uses.Contains(-CardId.Protectcode) && p.Banish && p.SpecialLeft > 0 &&
                p.Slots > 0 && p.Grave.Contains(CardId.CrossSheep) && p.Grave.Contains(CardId.Artemis) && p.Grave.Contains(CardId.Protectcode))
                yield return new Step(-CardId.Protectcode, CardId.CrossSheep, CardId.Artemis);
            if (!p.GraveLocked && p.Ready(CardId.FirewallDragon) && !p.Uses.Contains(-CardId.FirewallDragon) && p.Has(CardId.Protectcode) && p.Revived)
            {
                int target = p.WitchRoute ? CardId.IllusionOfChaos : CardId.Diabellstar;
                if (p.Grave.Contains(target))
                    yield return new Step(-CardId.FirewallDragon, target);
            }
            if (CanLink(p, CardId.FancyBall) && p.Has(CardId.PharaohsServant) && rod)
            {
                if (sheep && p.Has(CardId.RedEyesDarkDragoon))
                    yield return new Step(CardId.FancyBall, CardId.CrossSheep, CardId.MagiciansRod);
                if (p.LinkZone && p.Has(CardId.DarkMagicianOfDestruction) && gaze && !p.Hand.Any(id => id != CardId.GazeOfTimaeus && RevealSpell(id)))
                    yield return new Step(CardId.FancyBall, CardId.MagiciansRod, CardId.DarkMagicianOfDestruction, CardId.PharaohsServant);
            }
            if (!ShortRoute(p) && p.Hand.Contains(CardId.Diabellstar) && !p.Uses.Contains(CardId.Diabellstar) && p.Slots > 0 && p.SpecialLeft > 0 && !p.Redirect
                && !(p.Has(CardId.MagiciansRod) && p.Hand.Contains(CardId.GazeOfTimaeus) && p.Has(CardId.DarkMagicianOfDestruction)))
            {
                foreach (int cost in p.Hand.Where(id => id != CardId.Diabellstar).Distinct()
                    .OrderByDescending(id => p.Hand.Count(c => c == id) > 1)
                    .ThenBy(id => id == CardId.MagiciansRod || id == CardId.DarkMagicalCurtain || id == CardId.GazeOfTimaeus ||
                        id == CardId.Hallowed || id == CardId.Morrian || id == CardId.Deception).Take(2))
                    yield return new Step(CardId.Diabellstar, p.Deck.Contains(CardId.Deception) ? CardId.Deception : 0, cost);
            }
            if (!p.Deception && (p.SetDeception || p.Backrow > 0 && p.Hand.Contains(CardId.Deception)))
                yield return new Step(CardId.Deception);
            if (p.Hand.Contains(CardId.IllusionOfChaos) && !p.Uses.Contains(CardId.IllusionOfChaos) && p.Search &&
                p.Deck.Contains(CardId.MagiciansRod) && p.Normal)
            {
                int put = p.Hand.FirstOrDefault(id => id != CardId.IllusionOfChaos && id != CardId.MagiciansRod &&
                    id != CardId.DarkMagicalCurtain && id != CardId.GazeOfTimaeus && id != CardId.Hallowed);
                yield return new Step(CardId.IllusionOfChaos, CardId.MagiciansRod, put == 0 ? CardId.IllusionOfChaos : put);
            }
            if (p.Deception && !p.Uses.Contains(-CardId.Deception) && p.Search && p.Deck.Contains(CardId.Hallowed))
            {
                if (p.Has(CardId.Diabellstar) && (!p.WitchRoute || !p.Destruction || !p.Banish))
                    yield return new Step(-CardId.Deception, CardId.Hallowed, CardId.Diabellstar);
                else if (p.Hand.Contains(CardId.IllusionOfChaos) && (!p.Normal || !p.Deck.Contains(CardId.MagiciansRod)))
                    yield return new Step(-CardId.Deception, CardId.Hallowed, CardId.IllusionOfChaos);
            }
            if (p.Hand.Contains(CardId.Hallowed) && p.Backrow > 0 && p.Slots > 0 && p.SpecialLeft > 0 && !p.Redirect)
            {
                if (p.Deception && p.Extra.Contains(CardId.MuRcielago))
                    yield return new Step(CardId.Hallowed, CardId.MuRcielago, CardId.Deception);
                if (p.Hand.Contains(CardId.Morrian) && p.Extra.Contains(CardId.IliaSilvia))
                    yield return new Step(CardId.Hallowed, CardId.IliaSilvia, CardId.Morrian);
            }
            if (!p.GraveLocked && p.Grave.Contains(CardId.Hallowed) && !p.Uses.Contains(-CardId.Hallowed) && p.Grave.Contains(CardId.MuRcielago) &&
                p.Hand.Contains(CardId.Morrian) && !p.Locked && (p.Reset || !p.Has(CardId.CharmerQuartet)
                    && !(p.WitchRoute && p.Extra.Contains(CardId.CharmerQuartet) &&
                        p.Has(CardId.DarkMagicianOfDestruction) && (p.Has(CardId.CrossSheep) ||
                            p.Has(CardId.Protectcode) || p.Has(CardId.FirewallDragon)))))
                yield return new Step(-CardId.Hallowed, CardId.MuRcielago);
            if (CanLink(p, CardId.CharmerQuartet) && p.Has(CardId.FirewallDragon) && p.Has(CardId.Protectcode) && p.Revived)
            {
                int partner = p.WitchRoute ? CardId.DarkMagicianOfDestruction : CardId.MuRcielago;
                if (p.Has(partner) && (!p.WitchRoute || !p.Grave.Contains(CardId.IllusionOfChaos) ||
                    p.Uses.Contains(-CardId.FirewallDragon) || !p.Ready(CardId.FirewallDragon)))
                    yield return new Step(CardId.CharmerQuartet, CardId.Protectcode, partner);
            }
            if (CanLink(p, CardId.Zealantis) && p.Has(CardId.CharmerQuartet) && p.Has(CardId.FirewallDragon) && p.Banish)
                yield return new Step(CardId.Zealantis, CardId.FirewallDragon);
            int caster = p.WitchRoute ? CardId.MagiciansRod : CardId.MagiciansSouls;
            if (!p.GraveLocked && p.Ready(CardId.CharmerQuartet) && !p.Uses.Contains(-CardId.CharmerQuartet) && p.Slots >= 2 &&
                p.SpecialLeft > 1 && p.Grave.Contains(CardId.MuRcielago) && p.Grave.Contains(caster))
                yield return new Step(-CardId.CharmerQuartet, CardId.MuRcielago, caster);
            if (p.Ready(CardId.Zealantis) && !p.Uses.Contains(-CardId.Zealantis) && p.Locked && p.Banish &&
                (p.Field.Count <= 5 || p.Field.Count == 6 && p.Has(CardId.Diabellstar))
                && p.SpecialLeft >= Math.Min(5, p.Field.Count))
                yield return new Step(-CardId.Zealantis);
            if (p.Reset && !p.Locked && p.Has(CardId.Zealantis) && p.Has(CardId.MuRcielago) && p.Has(caster))
            {
                if (!p.WitchRoute && CanLink(p, CardId.Azalea))
                    yield return new Step(CardId.Azalea, CardId.MuRcielago, caster);
                if (p.WitchRoute && CanLink(p, CardId.FancyBall))
                    yield return new Step(CardId.FancyBall, CardId.Zealantis, CardId.MuRcielago, caster);
            }
            if (CanLink(p, CardId.FancyBall) && p.Has(CardId.Zealantis) && p.Has(CardId.Azalea))
                yield return new Step(CardId.FancyBall, CardId.Zealantis, CardId.Azalea);
        }

        private static void ResolveAzamina(Position p, Step step)
        {
            int id = step.Source;
            p.Uses.Add(id);
            if (AzaminaLinks.Contains(id))
            {
                p.Extra.Remove(id);
                foreach (int material in new[] { step.Pick, step.Cost, step.Third }.Where(x => x != 0))
                    p.Remove(material, material != CardId.Protectcode || !p.Revived);
                int attack = id == CardId.CrossSheep ? 700 : id == CardId.Artemis ? 800 : id == CardId.Protectcode ? 2300 :
                    id == CardId.FancyBall ? 2400 : id == CardId.Azalea ? 1500 : id == CardId.CharmerQuartet ? 1850 : 2500;
                p.Summon(id, 0, attack, p.DeckTax);
                p.DarkExtra = true;
                return;
            }
            switch (id)
            {
                case CardId.MagiciansSouls:
                    p.Hand.Remove(id);
                    p.Deck.Remove(step.Cost);
                    p.Grave.Add(step.Cost);
                    p.Top = 0;
                    p.Summon(id, 1, 0, p.HandTax);
                    break;
                case -CardId.Protectcode:
                    p.Grave.Remove(CardId.CrossSheep);
                    p.Grave.Remove(CardId.Artemis);
                    p.Grave.Remove(CardId.Protectcode);
                    p.Summon(CardId.Protectcode, 0, 2300, 0);
                    p.Revived = true;
                    break;
                case -CardId.FirewallDragon:
                    p.Grave.Remove(step.Pick);
                    p.Hand.Add(step.Pick);
                    p.Value += 6;
                    break;
                case CardId.Diabellstar:
                    p.WitchRoute = !p.Has(CardId.FirewallDragon);
                    p.Hand.Remove(id);
                    p.Hand.Remove(step.Cost);
                    p.Grave.Add(step.Cost);
                    p.Summon(id, 7, 2500, p.HandTax);
                    if (step.Pick != 0 && p.Backrow > 0 && p.Deck.Remove(step.Pick))
                    {
                        p.SetDeception = true;
                        p.Top = 0;
                        --p.Backrow;
                    }
                    break;
                case CardId.Deception:
                    if (!p.SetDeception)
                    {
                        p.Hand.Remove(id);
                        --p.Backrow;
                    }
                    p.SetDeception = false;
                    p.Spell = p.Deception = true;
                    break;
                case CardId.IllusionOfChaos:
                    p.Fetch(step.Pick);
                    p.Hand.Remove(step.Cost);
                    p.Top = step.Cost;
                    p.Deck.Add(step.Cost);
                    break;
                case -CardId.Deception:
                    if (step.Cost == CardId.Diabellstar)
                        p.Remove(step.Cost, true);
                    else
                    {
                        p.Hand.Remove(step.Cost);
                        p.Grave.Add(step.Cost);
                    }
                    p.Fetch(step.Pick);
                    break;
                case CardId.Hallowed:
                    p.Hand.Remove(id);
                    p.Grave.Add(id);
                    if (step.Cost == CardId.Deception)
                    {
                        ++p.Backrow;
                        p.Deception = false;
                    }
                    else
                        p.Hand.Remove(step.Cost);
                    p.Grave.Add(step.Cost);
                    p.Extra.Remove(step.Pick);
                    p.Summon(step.Pick, 6, step.Pick == CardId.MuRcielago ? 2000 : 1900, p.DeckTax);
                    if (step.Pick == CardId.MuRcielago && p.Search)
                        p.Fetch(CardId.Morrian);
                    p.Spell = p.DarkExtra = true;
                    break;
                case -CardId.Hallowed:
                    p.Grave.Remove(CardId.Hallowed);
                    p.Hand.Add(CardId.Hallowed);
                    p.Grave.Remove(step.Pick);
                    p.Extra.Add(step.Pick);
                    break;
                case -CardId.CharmerQuartet:
                    p.Grave.Remove(step.Pick);
                    p.Grave.Remove(step.Cost);
                    p.Summon(step.Pick, 6, 2000, 0);
                    p.Summon(step.Cost, p.WitchRoute ? 3 : 1, p.WitchRoute ? 1600 : 0, 0);
                    p.Locked = true;
                    break;
                case -CardId.Zealantis:
                    // With Hallowed drawn there was no search to tribute the
                    // Witch for. Six can leave, but only five Main Zones return.
                    if (p.Field.Count == 6)
                        p.Remove(CardId.Diabellstar, false);
                    for (int i = 0; i < p.Field.Count; ++i)
                    {
                        Body body = p.Field[i];
                        body.Main = true;
                        p.Field[i] = body;
                    }
                    p.LinkZone = true;
                    p.Slots = 5 - p.Field.Count;
                    p.Risk += p.SpecialTax * p.Field.Count;
                    p.SpecialLeft -= p.Field.Count;
                    p.Locked = false;
                    p.Reset = true;
                    break;
            }
        }

        private static int AzaminaValue(Position p)
        {
            int score = 0;
            if (p.Has(CardId.Diabellstar))
                score += 21;
            if (p.Deception || p.SetDeception)
                score += 20;
            if (p.WitchRoute && p.Hand.Contains(CardId.IllusionOfChaos))
                score += 12;
            if (p.Has(CardId.MagiciansSouls))
                score += 21;
            if (p.Has(CardId.MuRcielago))
                score += 36;
            if (p.Has(CardId.IliaSilvia))
                score += 122;
            if (p.Has(CardId.CrossSheep))
                score += 28;
            if (p.Has(CardId.Artemis))
                score += 24;
            if (p.Has(CardId.Protectcode))
                score += p.Revived ? 41 : 78;
            if (p.Has(CardId.FirewallDragon))
                score += 126;
            if (p.Has(CardId.CharmerQuartet))
                score += 101;
            if (p.Has(CardId.Zealantis))
                score += p.Reset ? 167 : 130;
            if (p.Has(CardId.Azalea))
                score += 63;
            if (p.Has(CardId.FancyBall))
                score += p.Reset ? 245 : 98;
            if (p.Locked)
                score += 5;
            if (p.Has(CardId.RedEyesDarkDragoon) && p.Has(CardId.CrossSheep) && p.Has(CardId.MagiciansRod))
                score += 15;
            return score;
        }

        private static int AzaminaPriority(Position p, Step step)
        {
            if (step.Source == CardId.Artemis)
                return 22;
            if (step.Source == CardId.CrossSheep)
                return 17;
            if (step.Source == CardId.MagiciansSouls)
                return p.CurtainFirst ? 13 : 16;
            if (step.Source == CardId.Protectcode)
                return 15;
            if (step.Source == -CardId.FirewallDragon)
                return 16;
            if (step.Source == -CardId.CharmerQuartet)
                return p.CurtainFirst || p.WitchRoute ? 15 : 12;
            if (step.Source == CardId.Zealantis)
                return 14;
            if (step.Source == CardId.FancyBall)
                return 13;
            return 0;
        }

        private int DescribeAzamina(ExecutorType type, ClientCard card, int desc)
        {
            int id = card.Id;
            if (type == ExecutorType.SpSummon)
            {
                if (card.Location == CardLocation.Extra && Bot.ExtraDeck.Contains(card) && AzaminaLinks.Contains(id))
                    return id;
                if (id == CardId.Diabellstar && card.Location == CardLocation.Hand && Bot.Hand.Contains(card))
                    return id;
            }
            if (type != ExecutorType.Activate)
                return 0;
            if (card.Location == CardLocation.Hand && Bot.Hand.Contains(card) &&
                (card.IsCode(CardId.MagiciansSouls, CardId.Deception) && desc == 0 ||
                    card.IsCode(CardId.IllusionOfChaos, CardId.Hallowed) && desc == Util.GetStringId(id, 0)))
                return id;
            if (card.Location == CardLocation.Grave && Bot.Graveyard.Contains(card) &&
                (id == CardId.Protectcode && desc == Util.GetStringId(id, 0) || id == CardId.Hallowed && desc == Util.GetStringId(id, 1)))
                return -id;
            if (card.Location == CardLocation.SpellZone && id == CardId.Deception)
            {
                if (card.IsFacedown() && desc == 0)
                    return id;
                if (card.IsFaceup() && desc == Util.GetStringId(id, 0))
                    return -id;
            }
            if (card.Location == CardLocation.MonsterZone && card.IsCode(CardId.FirewallDragon, CardId.CharmerQuartet, CardId.Zealantis)
                && desc == Util.GetStringId(id, 0))
                return -id;
            return 0;
        }

        private bool CommitAzamina(Step step)
        {
            if (AzaminaLinks.Contains(step.Source))
            {
                var monsters = Bot.GetFaceupMonsters();
                var costs = new List<ClientCard>();
                foreach (int id in new[] { step.Pick, step.Cost, step.Third }.Where(x => x > 0))
                {
                    var cost = monsters.FirstOrDefault(c => c.Id == id && !costs.Contains(c));
                    if (cost == null)
                        return false;
                    costs.Add(cost);
                }
                AI.SelectMaterials(costs, HintMsg.LinkMaterial);
            }
            if (step.Source == CardId.Diabellstar)
            {
                ClientCard cost = Bot.Hand.FirstOrDefault(c => c != Card && c.Id == step.Cost);
                if (cost == null)
                    return false;
                AI.SelectCard(cost);
            }
            _azCost = step.Cost;
            return true;
        }

        private int _azCost;

        private bool AzaminaAction()
        {
            if (!_variant && !_azPending)
                return false;
            if (!AzaminaMain.Contains(Card.Id) && !AzaminaLinks.Contains(Card.Id) && !Card.IsCode(CardId.MuRcielago, CardId.IliaSilvia))
                return false;
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!_variant || Type != ExecutorType.Activate || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.IsCode(CardId.CrossSheep))
                return !ValleyActive() && Bot.HasInGraveyard(CardId.MagiciansRod) && Bot.MonsterZone.Take(5).Any(c => c == null);
            if (Card.IsCode(CardId.Diabellstar))
                return Card.Location == CardLocation.MonsterZone && Bot.HasInDeck(CardId.Deception);
            if (Card.IsCode(CardId.MuRcielago))
                return DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Morrian);
            if (Card.IsCode(CardId.Morrian))
                return Card.Location == CardLocation.Grave ? Bot.HasInMonstersZone(CardId.IliaSilvia)
                    : Duel.Player == 1 && Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && !c.HasType(CardType.Link));
            if (Card.IsCode(CardId.Deception))
                return Card.Location == CardLocation.Grave || ActivateDescription == Util.GetStringId(Card.Id, 1);
            if (Card.IsCode(CardId.IliaSilvia))
                return Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count != 0;
            if (Card.IsCode(CardId.FancyBall))
                return ActivateDescription == Util.GetStringId(Card.Id, 0) ? Duel.LastChainPlayer == 1 :
                    Duel.Player == 1 && Bot.HasInExtra(CardId.CharmerQuartet) && Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon) &&
                    (spentDragoons.Count > 0 || Util.IsChainTarget(Card) || CurrentTiming >= 0 && (CurrentTiming & 4) != 0);
            if (Card.IsCode(CardId.CharmerQuartet))
                return Duel.Player == 1 && !ValleyActive() && Bot.HasInGraveyard(CardId.FancyBall) && Bot.HasInGraveyard(CardId.RedEyesDarkDragoon)
                    && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2;
            if (Card.IsCode(CardId.FirewallDragon))
                return Duel.Player == 1 && ActivateDescription == Util.GetStringId(Card.Id, 0) && Enemy.GetMonsterCount() > 0;
            return Card.IsCode(CardId.Zealantis) && ActivateDescription == Util.GetStringId(Card.Id, 1) && Enemy.GetFieldCount() > 0;
        }

        private IList<ClientCard> AzaminaChoice(ClientCard source, IList<ClientCard> cards, int min, int max, int hint)
        {
            if (!_variant || source == null || source.Controller != 0 || min > max || max < 1)
                return null;
            int id = source.Id;
            bool same = source == _source;
            if (id == CardId.Zealantis && hint == HintMsg.SpSummon && cards.Count > max &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Removed))
            {
                int[] order = { CardId.RedEyesDarkDragoon, CardId.CharmerQuartet, CardId.Zealantis,
                    CardId.MuRcielago, _witchRoute ? CardId.MagiciansRod : CardId.MagiciansSouls };
                return cards.Distinct().OrderByDescending(c => order.Contains(c.Id)).ThenBy(c => c.Id == CardId.Diabellstar)
                    .Take(max).ToList();
            }
            if (id == CardId.Protectcode && hint == HintMsg.Remove || id == CardId.CharmerQuartet && hint == HintMsg.SpSummon ||
                id == CardId.FancyBall && hint == HintMsg.LinkMaterial)
            {
                int[] pair = id == CardId.Protectcode ? new[] { CardId.CrossSheep, CardId.Artemis } :
                    id == CardId.FancyBall || Duel.Player == 1 ? new[] { CardId.FancyBall, CardId.RedEyesDarkDragoon } :
                    new[] { CardId.MuRcielago, _witchRoute ? CardId.MagiciansRod : CardId.MagiciansSouls };
                var selected = pair.Select(x => cards.FirstOrDefault(c => c.Id == x && c.Controller == 0)).Where(c => c != null)
                    .Distinct().Take(max).ToList();
                if (selected.Count >= min && selected.Count > 0)
                    return selected;
            }
            if (min > 1)
                return null;
            ClientCard choice = null;
            if (id == CardId.CrossSheep && hint == HintMsg.SpSummon)
                choice = cards.FirstOrDefault(c => c.Id == CardId.MagiciansRod);
            if (id == CardId.MagiciansSouls && hint == HintMsg.ToGrave)
                choice = Prefer(cards, same ? _azCost : CardId.Diabellstar, CardId.DarkMagician);
            if (id == CardId.Diabellstar && hint == HintMsg.Set)
                choice = Prefer(cards, CardId.Deception);
            if (id == CardId.Deception && hint == HintMsg.Release)
                choice = Prefer(cards, same ? _azCost : CardId.IllusionOfChaos, CardId.Diabellstar);
            if (id == CardId.Deception && hint == HintMsg.AddToHand)
                choice = Prefer(cards, CardId.Hallowed);
            if (id == CardId.IllusionOfChaos && hint == HintMsg.AddToHand)
                choice = Prefer(cards, CardId.MagiciansRod, CardId.MagiciansSouls);
            if (id == CardId.IllusionOfChaos && hint == HintMsg.ToDeck)
                choice = Prefer(cards, same ? _azCost : CardId.IllusionOfChaos);
            if (id == CardId.Hallowed && hint == HintMsg.SpSummon)
                choice = Prefer(cards, same ? _pick : CardId.MuRcielago, CardId.IliaSilvia);
            if (id == CardId.Hallowed && hint == HintMsg.ToGrave)
                choice = Prefer(cards, same ? _azCost : CardId.Deception, CardId.Morrian);
            if (id == CardId.Hallowed && hint == HintMsg.ToDeck)
                choice = Prefer(cards, CardId.MuRcielago);
            if (id == CardId.MuRcielago && hint == HintMsg.AddToHand)
                choice = Prefer(cards, CardId.Morrian);
            if (id == CardId.FirewallDragon && hint == HintMsg.ReturnToHand)
                choice = Duel.Player == 0 ? cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Grave &&
                    c.Id == (_witchRoute ? CardId.IllusionOfChaos : CardId.Diabellstar)) : cards.FirstOrDefault(c => c.Controller == 1 && c.IsOnField());
            if (id == CardId.Morrian && hint == HintMsg.Faceup || id == CardId.Zealantis && hint == HintMsg.Destroy)
                choice = cards.Where(c => c.Controller == 1).OrderByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault();
            if (id == CardId.FancyBall && hint == HintMsg.SpSummon)
                choice = cards.FirstOrDefault(c => c.Id == CardId.CharmerQuartet);
            return choice == null ? null : new[] { choice };
        }

        private int AzaminaPlace(int id, int available)
        {
            var sheep = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.CrossSheep);
            bool right = sheep != null && sheep.Sequence == 6;
            int slot = -1;
            if (id == CardId.CrossSheep)
                slot = _witchRoute ? 6 : 5;
            else if (id == CardId.Artemis)
                slot = 2;
            else if (id == CardId.FirewallDragon || id == CardId.Protectcode && !Bot.HasInMonstersZone(CardId.FirewallDragon) ||
                id == CardId.FancyBall || id == CardId.Azalea || id == CardId.Zealantis && !_quartetLock)
                slot = 5;
            else if (id == CardId.RedEyesDarkDragoon && sheep != null)
            {
                // Both EMZ arrows include the central Main Monster Zone.
                // Pharaoh can still occupy the outer arrow in the short line.
                int outside = right ? 4 : 0;
                slot = (available & (1 << outside)) != 0 ? outside : 2;
            }
            else if (id == CardId.Diabellstar || id == CardId.DarkMagicianOfDestruction)
                slot = _witchRoute && !Bot.HasInMonstersZone(CardId.FirewallDragon) ? 0 : 2;
            else if (id == CardId.MagiciansRod || id == CardId.MagiciansSouls || id == CardId.Protectcode || id == CardId.CharmerQuartet)
                slot = 1;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.IsActivateCode(CardId.Zealantis))
                slot = id == CardId.Zealantis ? 4 : id == CardId.CharmerQuartet ? 3 : id == CardId.RedEyesDarkDragoon ? 2 :
                    id == CardId.MuRcielago ? 1 : 0;
            // In the shorter Pharaoh line the outside arrow may already
            // be occupied. Leave the other one free until Gaze resolves.
            if (sheep != null && id != CardId.RedEyesDarkDragoon && Bot.HasInMonstersZone(CardId.PharaohsServant)
                && Bot.HasInHand(CardId.GazeOfTimaeus) && Bot.HasInGraveyard(CardId.MagiciansRod))
            {
                int unlinked = available & 31 & ~((1 << 2) | (1 << (right ? 4 : 0)));
                if (unlinked != 0)
                    return unlinked & -unlinked;
            }
            if (slot >= 0 && (available & (1 << slot)) != 0)
                return 1 << slot;
            int other = available & (id == CardId.CrossSheep || id == CardId.FirewallDragon ? Zones.ExtraMonsterZones : 31);
            return other & -other;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (_variant && link != null && link.IsActivateCode(CardId.Zealantis) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private struct Body
        {
            public int Id, Code, Level, Attack;
            public bool Live, Banishable, Main;
        }

        private sealed class Position
        {
            public List<int> Hand, Grave, Deck, Extra;
            public HashSet<int> Uses;
            public bool Variant, WitchRoute, SetDeception, Deception, Revived, Locked, Reset;
            public List<Body> Field;
            public int Slots, Backrow, Enemies, Life, Top, SpecialLeft, Unknown, Risk, Value;
            public int SpecialTax, DeckTax, HandTax, Summons, ApprenticeCost;
            public bool CurtainFirst, Normal, Curtain, Destruction, Gaze, Servant, Stack, Draw, Spell, Circle, Banish, Redirect;
            public bool SoulShield, Search, DrawAllowed, WindExtra, WindOnly, DarkExtra, LinkZone, Attack, ReserveGaze, CanCircle;
            public bool GraveLocked, PreventDamage, CanPayStrike, StrikeSet, FacingLethal, SetApprentice;
            public bool Name { get { return Field.Any(b => b.Code == CardId.DarkMagician) || Grave.Any(IsMagician); } }
            public bool GazeTarget { get { return GraveLocked ? Field.Any(b => b.Code == CardId.DarkMagician) : Name; } }
            public bool ProtectedGaze
            {
                get
                {
                    return ReserveGaze && SpecialTax > 0 && !Attack && Enemies == 0 && Gaze && GazeTarget &&
                        CanPayStrike && (StrikeSet || Backrow > 0 && Hand.Contains(CardId.SolemnStrike)) &&
                        Extra.Contains(CardId.RedEyesDarkDragoon);
                }
            }
            public bool Has(int id) { return Field.Any(b => b.Id == id); }
            public bool Ready(int id) { return Field.Any(b => b.Id == id && b.Live); }

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Grave = new List<int>(Grave);
                copy.Extra = new List<int>(Extra);
                copy.Field = new List<Body>(Field);
                if (Variant)
                    copy.Uses = new HashSet<int>(Uses);
                return copy;
            }

            public void Summon(int id, int level, int attack, int tax, bool normal = false)
            {
                bool main = id != CardId.Masquerena && (!Variant || !AzaminaLinks.Contains(id) ||
                    id == CardId.Artemis || id == CardId.CharmerQuartet || id == CardId.Protectcode && Has(CardId.FirewallDragon));
                if (main)
                    Slots--;
                else
                    LinkZone = false;
                if (normal)
                    Normal = false;
                else
                    SpecialLeft--;
                if (++Summons == 5 && id != CardId.RedEyesDarkDragoon && !Ready(CardId.RedEyesDarkDragoon))
                    Value -= 41;
                Risk += tax + (normal ? 0 : SpecialTax);
                Field.Add(new Body { Id = id, Level = level, Attack = attack, Main = main,
                    Code = IsMagician(id) ? CardId.DarkMagician : id, Live = true,
                    Banishable = id == CardId.Diabellstar || id == CardId.DarkMagician || id == CardId.PharaohsServant || id == CardId.ApprenticeLllusionMagician });
                if (IsMagician(id) && Circle && CanCircle && Banish && Enemies > 0)
                {
                    Enemies--;
                    Value += 79;
                    CanCircle = false;
                }
            }

            public void Remove(int id, bool grave)
            {
                int i = Field.FindIndex(b => b.Id == id);
                if (Field[i].Main)
                    Slots++;
                else if (Variant)
                    LinkZone = true;
                Field.RemoveAt(i);
                if (grave && !Redirect)
                    Grave.Add(id);
            }

            public void Fetch(int id)
            {
                if (id > 0 && Deck.Remove(id))
                {
                    Hand.Add(id);
                    Top = 0;
                }
            }

            public void DrawOne()
            {
                if (Top == 0)
                    Unknown++;
                else
                    Fetch(Top);
            }
        }

        private static bool IsMagician(int id)
        {
            return id == CardId.DarkMagician || id == CardId.PharaohsServant || id == CardId.DarkMagicianOfDestruction ||
                id == CardId.DarkMagicianTheDragonKnight;
        }

        private static bool RevealSpell(int id)
        {
            return id == CardId.GazeOfTimaeus || id == CardId.SoulServant || id == CardId.DarkMagicalCurtain ||
                id == CardId.DarkMagicalCircle || id == CardId.UpstartGoblin || id == CardId.DarkMagicAttack || id == CardId.LllusionMagic;
        }

        private bool ValleyActive()
        {
            return Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true) ||
                Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true);
        }

        private int DrawsPerSummon(int id)
        {
            return DefaultCheckWhetherEnemyCanDraw() ? enemyResolvedEffectIdList.Count(effect => effect == id) : 0;
        }

        private int IncomingAttack()
        {
            return _peaceThrough > Duel.Turn ? 0 :
                Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack));
        }

        private bool FacingLethal()
        {
            // Until the Synchro is established, two low-DEF Windwitches can
            // still be removed before battle. Keep the rescue line affordable
            // across the new idle windows after Ice, Glass and Winter Bell.
            return Bot.LifePoints > 0 && IncomingAttack() >= Bot.LifePoints &&
                Bot.GetMonsters().All(c => c.IsCode(CardId.WindwitchIceBell, CardId.WindwitchGlassBell,
                    CardId.WindwitchSnowBell, CardId.WindwitchWinterBell));
        }

        private Position Capture()
        {
            var field = Bot.GetFaceupMonsters().Select(c => new Body
            {
                Id = c.Id, Code = c.CurrentCode, Level = c.Level == 0 && c.Type == 0 && c.Data != null
                    ? c.Data.Level & 255 : c.Level, Attack = c.IsAttack() ? c.Attack : 0,
                Main = c.Sequence < 5, Live = !c.IsDisabled(),
                Banishable = c.Level >= 6 && c.HasRace(CardRace.SpellCaster) && c.HasAttribute(CardAttribute.Dark)
            }).ToList();
            var state = new Position
            {
                Variant = _variant, WitchRoute = _witchRoute, Revived = _talkerReturned,
                Locked = _quartetLock, Reset = _zealantisReset, Uses = _variant ? new HashSet<int>(_azUsed) : null,
                Deception = _variant && Bot.HasInSpellZone(CardId.Deception, true, true),
                SetDeception = _variant && Bot.GetSpells().Any(c => c.Id == CardId.Deception && c.IsFacedown()),
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = MainIds(_variant).SelectMany(id =>
                    Enumerable.Repeat(id, Math.Max(0, Math.Min(3, Bot.GetCardCountInDeck(id))))).ToList(),
                Field = field, Slots = Bot.MonsterZone.Take(5).Count(c => c == null),
                Backrow = 5 - Bot.GetSpellCountWithoutField(), Enemies = Enemy.GetFieldCount(),
                Life = Enemy.LifePoints, Top = _knownTop,
                LinkZone = Bot.MonsterZone.Skip(5).All(c => c == null) && Enemy.MonsterZone.Skip(5).Any(c => c == null),
                Attack = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase &&
                    !_noDirectAttack && _peaceThrough < Duel.Turn,
                PreventDamage = _peaceThrough >= Duel.Turn,
                GraveLocked = ValleyActive(),
                CanPayStrike = Bot.LifePoints > 1500,
                StrikeSet = Bot.HasInSpellZone(CardId.SolemnStrike),
                FacingLethal = FacingLethal(),
                CurtainFirst = curtainOpened, Normal = !normalSummonAttempted, Curtain = !curtainActivated, Destruction = !_destruction,
                Gaze = !_gaze, Servant = !_servant, Stack = !soulStacked, Draw = !soulDrawAttempted,
                Spell = _spell, WindOnly = _windOnly, WindExtra = _windExtra, DarkExtra = _darkExtra,
                SoulShield = ActiveSoul(),
                Circle = Bot.HasInSpellZone(CardId.DarkMagicalCircle, true, true), CanCircle = !_circleUsed,
                ReserveGaze = Bot.HasInSpellZone(CardId.GazeOfTimaeus),
                DrawAllowed = DefaultCheckWhetherBotCanDraw(), Search = DefaultCheckWhetherBotCanSearch(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                Banish = !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                    !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                SpecialLeft = Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c =>
                    c.IsCode(CardId.ElShaddollWinda) && !c.IsDisabled()) ? Math.Max(0, 1 - _specials) : 20,
                Summons = _summons,
                SpecialTax = DrawsPerSummon(CardId.MaxxC),
                DeckTax = DrawsPerSummon(_CardId.MulcharmyFuwalos),
                HandTax = DrawsPerSummon(_CardId.MulcharmyPurulia)
            };
            if (!state.Deck.Contains(state.Top))
                state.Top = 0;
            return state;
        }

        // Only value a follow-up that the current offers support. Recheck
        // both traps after the summon and search, including any interruptions.
        private int ApprenticeFollowup(Position p, MainPhase main)
        {
            if (!p.Search || p.WindOnly || p.SpecialLeft < 2 || p.Slots < 3 || Bot.GetMonsterCount() != 0 ||
                !p.Deck.Contains(CardId.DarkMagician) || p.Hand.Contains(CardId.DarkMagician) ||
                !p.Hand.Contains(CardId.MagicianNavigation) || !main.SpecialSummonableCards.Any(c =>
                    c.IsCode(CardId.ApprenticeLllusionMagician) && c.Location == CardLocation.Hand))
                return 0;
            // Spend one draw to leave Navigation plus Gaze instead of an
            // empty field. Keep a second DARK Spellcaster available in Deck.
            if (p.SpecialTax == 1 && p.HandTax == 0 && !p.Attack && p.Enemies == 0 && !p.Name &&
                p.Backrow >= 2 && p.Gaze && p.Extra.Contains(CardId.RedEyesDarkDragoon) &&
                p.Hand.Contains(CardId.DarkMagicAttack) && p.Hand.Contains(CardId.GazeOfTimaeus) &&
                main.SpellSetableCards.Any(c => c.IsCode(CardId.MagicianNavigation)) &&
                main.SpellSetableCards.Any(c => c.IsCode(CardId.GazeOfTimaeus)) &&
                (p.Deck.Count(id => id == CardId.DarkMagician) > 1 || p.Deck.Any(id =>
                    id == CardId.ApprenticeLllusionMagician || id == CardId.MagiciansRod || id == CardId.PharaohsServant)))
                return CardId.DarkMagicAttack;
            // A live Soul can deploy the searched name. Even if Circle
            // misses, the two attacks can finish over a small attack target.
            if (p.Attack && p.Hand.Count == 2 && !soul_used && p.Circle && p.CanCircle && p.Banish &&
                p.Enemies == 1 && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack >= 0 &&
                    c.Attack < 2000 && 4500 - c.Attack >= p.Life) &&
                main.ActivableCards.Any(c => c.IsCode(CardId.EternalSoul) && c.Location == CardLocation.SpellZone &&
                    !DefaultTrapWillBeNegated(c)))
                return CardId.MagicianNavigation;
            return 0;
        }

        // Negative Soul is the grave effect. Negative Gaze is the set action.
        private struct Step
        {
            public int Source, Pick, Cost, Third;
            public Step(int source, int pick = 0, int cost = 0, int third = 0)
            {
                Source = source;
                Pick = pick;
                Cost = cost;
                Third = third;
            }
        }

        private static IEnumerable<int> Searches(Position p, int source)
        {
            var order = new List<int>();
            if (p.Variant && p.WitchRoute && source == CardId.DarkMagicianOfDestruction && p.Normal &&
                p.Search && p.Deck.Contains(CardId.IllusionOfChaos) && p.Deck.Contains(CardId.MagiciansRod))
                return new[] { CardId.IllusionOfChaos };
            if (source == CardId.DarkMagicianOfDestruction && p.Normal && !p.Hand.Contains(CardId.MagiciansRod))
                order.Add(CardId.MagiciansRod);
            if (source != CardId.DarkMagicalCurtain && p.Curtain && !p.Hand.Contains(CardId.DarkMagicalCurtain)
                && (p.Deck.Contains(CardId.DarkMagician) || p.Hand.Contains(CardId.DarkMagician)))
                order.Add(CardId.DarkMagicalCurtain);
            if (!p.ProtectedGaze && !p.Hand.Contains(CardId.GazeOfTimaeus) && (p.Name || source != CardId.MagiciansRod || p.Hand.Contains(CardId.DarkMagicalCurtain)))
                order.Add(CardId.GazeOfTimaeus);
            if (p.Servant && !p.Hand.Contains(CardId.PharaohsServant) && !p.Has(CardId.PharaohsServant))
            {
                if (!(p.Variant && p.Hand.Contains(CardId.MagiciansSouls)) && p.Stack && p.Draw && p.DrawAllowed && !p.Redirect && p.Banish && !p.Hand.Contains(CardId.SoulServant)
                    && p.Deck.Contains(CardId.PharaohsServant))
                    order.Add(CardId.SoulServant);
                // Keep the grave draw when both of its costs are live. Under
                // a redirect, locked draw, or exhausted Soul, add Pharaoh directly.
                if (source == CardId.DarkMagicianOfDestruction &&
                    !(p.Normal && p.LinkZone && p.Deck.Contains(CardId.MagiciansRod) && p.Hand.Contains(CardId.GazeOfTimaeus)
                        && p.Extra.Contains(CardId.Masquerena) && !p.Redirect) && (!p.Banish || !p.Draw || !p.DrawAllowed ||
                    p.Redirect || !p.Stack || !p.Hand.Contains(CardId.SoulServant) && !p.Deck.Contains(CardId.SoulServant)))
                    order.Add(CardId.PharaohsServant);
            }
            if (!p.Circle && !p.Hand.Contains(CardId.DarkMagicalCircle))
                order.Add(CardId.DarkMagicalCircle);
            order.Add(p.Hand.Contains(CardId.DarkMagician) ? CardId.MagicianNavigation : CardId.EternalSoul);
            return p.Search ? order.Where(p.Deck.Contains).Take(2).DefaultIfEmpty() : new[] { 0 };
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            if (p.Variant)
                foreach (Step step in AzaminaSteps(p))
                    yield return step;
            if (p.Normal && p.Slots > 0 && p.Hand.Contains(CardId.WindwitchGlassBell) && p.Has(CardId.WindwitchIceBell)
                && !p.Has(CardId.WindwitchGlassBell))
                yield return new Step(CardId.WindwitchGlassBell);
            if (p.Normal && p.Slots > 0 && p.Hand.Contains(CardId.MagiciansRod) && (p.Search ||
                p.Name && p.Gaze && p.Hand.Contains(CardId.GazeOfTimaeus) && p.LinkZone && !p.Redirect))
                foreach (int pick in Searches(p, CardId.MagiciansRod))
                    yield return new Step(CardId.MagiciansRod, pick);
            if (p.Backrow > 0 && !p.Circle && p.Hand.Contains(CardId.DarkMagicalCircle) && p.CanCircle && p.Deck.Count - p.Unknown >= 3)
                yield return new Step(CardId.DarkMagicalCircle);
            bool dark = !p.WindOnly && p.SpecialLeft > 0;
            bool extra = dark && !p.WindExtra;
            if (dark && p.Curtain && p.Backrow > 0 && p.Slots > 0 && p.Hand.Contains(CardId.DarkMagicalCurtain)
                && (p.Deck.Contains(CardId.DarkMagician) || p.Hand.Contains(CardId.DarkMagician)))
                foreach (int pick in Searches(p, CardId.DarkMagicalCurtain))
                    yield return new Step(CardId.DarkMagicalCurtain, pick);
            if (extra && p.Destruction && p.Banish && p.Spell && p.Extra.Contains(CardId.DarkMagicianOfDestruction))
            {
                // A set Apprentice still pays this banish. It cannot attack,
                // supply a face-up name or become ordinary Link Material.
                if (p.SetApprentice && p.Search)
                {
                    if (p.Gaze && p.Backrow > 0 && p.Deck.Contains(CardId.GazeOfTimaeus) &&
                        !p.Hand.Contains(CardId.GazeOfTimaeus) && p.Extra.Contains(CardId.RedEyesDarkDragoon))
                        yield return new Step(CardId.DarkMagicianOfDestruction, CardId.GazeOfTimaeus, CardId.ApprenticeLllusionMagician);
                    foreach (int pick in Searches(p, CardId.DarkMagicianOfDestruction).Where(id => id != CardId.GazeOfTimaeus))
                        yield return new Step(CardId.DarkMagicianOfDestruction, pick, CardId.ApprenticeLllusionMagician);
                }
                foreach (Body b in p.Field.Where(b => b.Banishable && b.Level >= 6 &&
                    (p.Search || b.Code != CardId.DarkMagician) &&
                    b.Id != CardId.RedEyesDarkDragoon && b.Id != CardId.DarkMagicianTheDragonKnight &&
                    (b.Id != CardId.PharaohsServant || p.Normal && p.Curtain && !p.Hand.Contains(CardId.MagiciansRod))))
                    foreach (int pick in Searches(p, CardId.DarkMagicianOfDestruction))
                        yield return new Step(CardId.DarkMagicianOfDestruction, pick, b.Id);
            }
            if ((!p.Variant || !p.Extra.Contains(CardId.CrossSheep) ||
                !p.WitchRoute && !CanReachSouls(p) && !p.Hand.Contains(CardId.MagiciansSouls) && !p.Has(CardId.PharaohsServant))
                && !(p.Variant && p.Extra.Contains(CardId.CrossSheep) && p.Hand.Contains(CardId.PharaohsServant) && p.Servant)
                && extra && p.LinkZone && !p.Redirect && !p.GraveLocked && p.Has(CardId.MagiciansRod) && p.Extra.Contains(CardId.Masquerena)
                && p.Extra.Contains(CardId.LittleKnight) && (p.Hand.Contains(CardId.GazeOfTimaeus) || p.ReserveGaze))
                foreach (Body b in p.Field.Where(b => b.Id == CardId.DarkMagicianOfDestruction ||
                    b.Id == CardId.DarkMagician && (!p.Spell || !p.Search || !p.Banish || !p.Destruction ||
                        !p.Extra.Contains(CardId.DarkMagicianOfDestruction))))
                    yield return new Step(CardId.Masquerena, 0, b.Id);
            if (p.Stack && p.DrawAllowed && p.Backrow > 0 && p.Hand.Contains(CardId.SoulServant)
                && (p.Name || p.Has(CardId.ApprenticeLllusionMagician) || p.Hand.Contains(CardId.UpstartGoblin)
                    || (!p.Circle && p.Hand.Contains(CardId.DarkMagicalCircle))))
            {
                var options = new List<int>();
                if (CanReachSouls(p) && p.Hand.Contains(CardId.GazeOfTimaeus) && !p.Hand.Contains(CardId.MagiciansSouls))
                    options.Add(CardId.MagiciansSouls);
                if (!p.Hand.Contains(CardId.DarkMagicalCurtain) && (p.ProtectedGaze ||
                    p.Curtain && (!p.Name || p.Has(CardId.PharaohsServant))))
                    options.Add(CardId.DarkMagicalCurtain);
                if (!p.ProtectedGaze && !p.Hand.Contains(CardId.GazeOfTimaeus))
                    options.Add(CardId.GazeOfTimaeus);
                if (!(p.Variant && (p.Hand.Contains(CardId.MagiciansSouls) || p.Has(CardId.MagiciansSouls))) &&
                    !CanReachSouls(p) && p.Servant && !p.Hand.Contains(CardId.PharaohsServant) && !p.Has(CardId.PharaohsServant))
                    options.Add(CardId.PharaohsServant);
                options.Add(!p.Circle ? CardId.DarkMagicalCircle : CardId.EternalSoul);
                foreach (int pick in options.Where(id => p.Deck.Contains(id) || !p.GraveLocked && p.Grave.Contains(id)).Take(2))
                    yield return new Step(CardId.SoulServant, pick);
            }
            if (p.Draw && p.DrawAllowed && p.Name && !p.GraveLocked && p.Banish && p.Grave.Contains(CardId.SoulServant) && p.Deck.Count > p.Unknown)
                yield return new Step(-CardId.SoulServant);
            if (p.DrawAllowed && p.Hand.Contains(CardId.UpstartGoblin) && p.Backrow > 0 && p.Deck.Count > p.Unknown)
                yield return new Step(CardId.UpstartGoblin);
            if (dark && p.Servant && p.Slots > 0 && p.Hand.Contains(CardId.PharaohsServant) && p.Hand.Any(RevealSpell)
                && (!ShortRoute(p) || p.Has(CardId.MagiciansRod)))
                yield return new Step(CardId.PharaohsServant, p.Backrow <= 0 ? 0 :
                    new[] { CardId.GazeOfTimaeus, CardId.EternalSoul, CardId.DarkMagicalCircle }.FirstOrDefault(p.Deck.Contains));
            // With Maxx "C" covering every extension, Strike can protect the
            // first response. Delay Gaze so Dragoon also lasts through our attack.
            if (p.SpecialTax > 0 && !p.Attack && p.Enemies == 0 && p.Gaze && p.GazeTarget && !p.ReserveGaze &&
                p.Backrow > 0 && p.CanPayStrike && (p.StrikeSet || p.Backrow >= 2 && p.Hand.Contains(CardId.SolemnStrike)) &&
                p.Hand.Contains(CardId.GazeOfTimaeus) && p.Extra.Contains(CardId.RedEyesDarkDragoon))
                yield return new Step(-CardId.GazeOfTimaeus);
            if (!ShortRoute(p) && (!p.Variant || !p.Extra.Contains(CardId.CrossSheep) || !p.Search ||
                !p.Has(CardId.MagiciansRod) && !p.Normal || !p.WitchRoute && !CanReachSouls(p) &&
                    !p.Hand.Contains(CardId.MagiciansSouls) && !p.Has(CardId.PharaohsServant))
                && (!p.Variant || !p.WitchRoute || !p.Has(CardId.CrossSheep) || !p.Has(CardId.MagiciansRod))
                && !(p.Variant && p.Has(CardId.MagiciansRod) && p.Has(CardId.DarkMagicianOfDestruction) &&
                    p.Extra.Contains(CardId.CrossSheep) && p.Hand.Contains(CardId.PharaohsServant) && p.Servant)
                && extra && p.Gaze && p.Backrow > 0 && p.Hand.Contains(CardId.GazeOfTimaeus) && p.GazeTarget)
            {
                bool shield = p.SoulShield && p.Hand.Count + p.Unknown == 1 && p.Extra.Contains(CardId.DarkMagicianTheDragonKnight);
                int fusion = !shield && p.Extra.Contains(CardId.RedEyesDarkDragoon)
                    ? CardId.RedEyesDarkDragoon : CardId.DarkMagicianTheDragonKnight;
                int grave = p.GraveLocked ? 0 : p.Grave.FirstOrDefault(IsMagician);
                int material = grave != 0 ? grave : p.Field.Where(b => b.Code == CardId.DarkMagician)
                    .OrderByDescending(b => b.Id == CardId.DarkMagicianOfDestruction).Select(b => b.Id).FirstOrDefault();
                // Keep the sole Servant and a live spell discard for the
                // opponent's Main Phase. Its own set Gaze covers the conversion.
                bool reserve = !p.Attack && p.Enemies == 0 && p.ReserveGaze && grave == 0 &&
                    material == CardId.PharaohsServant && p.Ready(material) &&
                    p.Hand.Any(c => c != CardId.GazeOfTimaeus && RevealSpell(c));
                if (!reserve && p.Extra.Contains(fusion) && (grave == 0 || p.Slots > 0))
                    yield return new Step(CardId.GazeOfTimaeus, fusion, material);
            }
            if (dark && p.Slots > 0 && p.Hand.Contains(CardId.ApprenticeLllusionMagician) && !p.Has(CardId.ApprenticeLllusionMagician)
                && (p.Attack || !p.Search || !(p.Curtain && p.Hand.Contains(CardId.DarkMagicalCurtain)
                    || p.Normal && p.Hand.Contains(CardId.MagiciansRod) || p.Name && (p.Destruction && p.Banish ||
                        p.Hand.Contains(CardId.GazeOfTimaeus) && p.Gaze))))
            {
                var costs = new List<int>(p.Hand);
                costs.Remove(CardId.ApprenticeLllusionMagician);
                foreach (int cost in costs.Distinct().OrderByDescending(id => id == p.ApprenticeCost)
                    .ThenByDescending(id => id == CardId.DarkMagician || id == CardId.SoulServant)
                    .ThenByDescending(id => p.Hand.Count(c => c == id) > 1).ThenBy(id => id == CardId.GazeOfTimaeus ||
                    id == CardId.DarkMagicalCurtain || id == CardId.AshBlossom || id == CardId.MagiciansRod).Take(2))
                    yield return new Step(CardId.ApprenticeLllusionMagician, 0, cost);
            }
            if (p.SpecialLeft <= 0)
                yield break;
            if (!p.DarkExtra && !p.WindExtra && p.Slots == 5 && p.Field.Count == 0 &&
                p.Hand.Contains(CardId.WindwitchIceBell))
            {
                if (p.SpecialLeft >= 2 && p.Deck.Contains(CardId.WindwitchGlassBell))
                    yield return new Step(CardId.WindwitchIceBell, CardId.WindwitchGlassBell);
                else if (p.SpecialLeft >= 2 && p.Deck.Contains(CardId.WindwitchSnowBell) && p.Normal && p.Hand.Contains(CardId.WindwitchGlassBell))
                    yield return new Step(CardId.WindwitchIceBell, CardId.WindwitchSnowBell);
                // Ice need not recruit. Reserve the Normal Summon for the last Glass
                // and use Snow in hand even when an opposing Colossus forbids searches.
                // With only one Special Summon available the burn must end the duel.
                else if (p.Life <= 500 || (p.SpecialLeft >= 4 && p.Normal &&
                    p.Hand.Contains(CardId.WindwitchGlassBell) && p.Hand.Contains(CardId.WindwitchSnowBell) &&
                    p.Extra.Contains(CardId.WindwitchWinterBell) && p.Extra.Contains(CardId.CrystalWingSynchroDragon)))
                    yield return new Step(CardId.WindwitchIceBell);
            }
            bool pair = p.Has(CardId.WindwitchIceBell) && p.Has(CardId.WindwitchGlassBell);
            if (pair && p.Slots > 0 && p.Hand.Contains(CardId.WindwitchSnowBell) &&
                p.Field.All(b => b.Id == CardId.WindwitchIceBell || b.Id == CardId.WindwitchGlassBell))
                yield return new Step(CardId.WindwitchSnowBell);
            if (pair && p.Field.Any(b => b.Id == CardId.WindwitchIceBell && b.Level == 3)
                && p.Field.Any(b => b.Id == CardId.WindwitchGlassBell && b.Level == 4))
            {
                if (p.Has(CardId.WindwitchSnowBell) && p.Extra.Contains(CardId.WindwitchWinterBell))
                    yield return new Step(CardId.WindwitchWinterBell);
                if (p.Extra.Contains(CardId.ClearWingFastDragon))
                    yield return new Step(CardId.ClearWingFastDragon);
            }
            if (p.Field.Any(b => b.Id == CardId.WindwitchWinterBell && b.Level == 7) &&
                p.Field.Any(b => b.Id == CardId.WindwitchSnowBell && b.Level == 1) && p.Extra.Contains(CardId.CrystalWingSynchroDragon))
                yield return new Step(CardId.CrystalWingSynchroDragon);
        }

        private static void ResolveFusion(Position p, int material, int fusion)
        {
            if (p.GraveLocked || !p.Grave.Remove(material))
                p.Remove(material, false);
            if (Extra.Contains(material))
                p.Extra.Add(material);
            else
            {
                p.Deck.Add(material);
                p.Top = 0;
            }
            p.Gaze = false;
            p.Spell = p.DarkExtra = true;
            p.Extra.Remove(fusion);
            p.Summon(fusion, 8, 3000, p.DeckTax);
            if (p.Variant && !p.GraveLocked && p.Ready(CardId.CrossSheep) && p.Slots > 0 && p.SpecialLeft > 0 &&
                p.Grave.Remove(CardId.MagiciansRod))
                p.Summon(CardId.MagiciansRod, 3, 1600, 0);
            if (!p.Redirect)
                p.Grave.Add(CardId.GazeOfTimaeus);
        }

        private static Position Apply(Position before, Step step)
        {
            Position p = before.Copy();
            int id = step.Source;
            p.ApprenticeCost = 0;
            p.SetApprentice = false;
            if (p.Variant && p.Has(CardId.PharaohsServant) && p.Ready(CardId.CrossSheep)
                && p.Extra.Contains(CardId.FancyBall) && p.SpecialLeft > 0)
            {
                // Commit the arrow while it is free. Another extender can
                // cost both the revival and the ensuing W:P interaction.
                if (p.Gaze && p.Slots >= 2 && p.Backrow > 0 && p.SpecialLeft >= 2 &&
                    p.Hand.Contains(CardId.GazeOfTimaeus) && p.Grave.Contains(CardId.MagiciansRod) &&
                    p.Grave.Any(IsMagician) && p.Extra.Contains(CardId.RedEyesDarkDragoon) &&
                    id != CardId.GazeOfTimaeus)
                    p.Value -= 50;
                if (p.Has(CardId.RedEyesDarkDragoon) && p.Has(CardId.MagiciansRod) && id != CardId.FancyBall)
                    p.Value -= 32;
            }
            if (p.Variant && (AzaminaMain.Contains(Math.Abs(id)) || AzaminaLinks.Contains(Math.Abs(id))))
            {
                ResolveAzamina(p, step);
                return p;
            }
            // Once Gaze is live, an extra summon before the first negate also
            // exposes the remaining line to the opponent's newly drawn card.
            if ((id == CardId.DarkMagicianOfDestruction || id == CardId.Masquerena) &&
                p.SpecialTax + p.DeckTax > 0 && !p.Ready(CardId.RedEyesDarkDragoon) && p.Gaze && p.GazeTarget &&
                p.Hand.Contains(CardId.GazeOfTimaeus) && p.Extra.Contains(CardId.RedEyesDarkDragoon) && p.Backrow > 0)
                p.Value -= 22;
            if (Extra.Contains(id))
                p.Extra.Remove(id);
            else if (id > 0)
                p.Hand.Remove(id);
            if (RevealSpell(id))
            {
                p.Spell = true;
                if (!p.Redirect && id != CardId.DarkMagicalCircle && id != CardId.GazeOfTimaeus)
                    p.Grave.Add(id);
            }
            switch (id)
            {
                case CardId.MagiciansRod:
                    // Present the expendable search first. If it is stopped,
                    // the hard-drawn Curtain still deploys its monster.
                    if (p.Search && p.Curtain && p.Hand.Contains(CardId.DarkMagicalCurtain))
                        p.Value += 18;
                    p.Summon(id, 3, 1600, p.HandTax, true);
                    p.Fetch(step.Pick);
                    break;
                case CardId.DarkMagicalCurtain:
                    p.CurtainFirst = p.Normal;
                    p.Curtain = false;
                    // The hand copy earns the same search while avoiding Fuwalos.
                    bool deck = (p.DeckTax <= p.HandTax || !p.Hand.Contains(CardId.DarkMagician))
                        && p.Deck.Remove(CardId.DarkMagician);
                    if (deck)
                        p.Top = 0;
                    else
                        p.Hand.Remove(CardId.DarkMagician);
                    p.Summon(CardId.DarkMagician, 7, 2500, deck ? p.DeckTax : p.HandTax);
                    p.Fetch(step.Pick);
                    break;
                case CardId.DarkMagicianOfDestruction:
                    if (before.SetApprentice)
                        p.Slots++;
                    else
                        p.Remove(step.Cost, false);
                    p.Destruction = false;
                    p.DarkExtra = true;
                    p.Summon(id, 8, 2800, p.DeckTax);
                    p.Fetch(step.Pick);
                    break;
                case CardId.Masquerena:
                    p.Remove(CardId.MagiciansRod, true);
                    p.Remove(step.Cost, true);
                    p.DarkExtra = true;
                    if (!p.Search && step.Cost == CardId.DarkMagician)
                        p.Value += 13;
                    p.Summon(id, 0, 800, p.DeckTax);
                    break;
                case CardId.SoulServant:
                    p.Stack = false;
                    if (!p.Deck.Contains(step.Pick) && p.Grave.Remove(step.Pick))
                        p.Deck.Add(step.Pick);
                    p.Top = step.Pick;
                    break;
                case -CardId.SoulServant:
                    // Cash a prepared stack before other Deck accesses can
                    // shuffle it. Direct search remains available under redirects.
                    if (p.Top != 0)
                        p.Value += 5;
                    p.Draw = false;
                    p.Spell = true;
                    p.Grave.Remove(CardId.SoulServant);
                    p.DrawOne();
                    break;
                case CardId.UpstartGoblin:
                    p.Life += 1000;
                    p.DrawOne();
                    // An extra thousand LP can turn a two-turn clock into three.
                    if (p.Life > 2 * p.Field.Sum(b => b.Attack))
                        p.Value += 4;
                    break;
                case CardId.DarkMagicalCircle:
                    p.Circle = true;
                    p.Backrow--;
                    // Only an observed stack is guaranteed. Unknown excavations
                    // never supply a starter or a named cost to the beam.
                    if (p.Search && p.Top != 0 && (RevealSpell(p.Top) || p.Top == CardId.DarkMagician ||
                        p.Top == CardId.EternalSoul || p.Top == CardId.MagicianNavigation))
                        p.Fetch(p.Top);
                    p.Top = 0;
                    break;
                case CardId.GazeOfTimaeus:
                    ResolveFusion(p, step.Cost, step.Pick);
                    break;
                case -CardId.GazeOfTimaeus:
                    p.Hand.Remove(CardId.GazeOfTimaeus);
                    p.ReserveGaze = true;
                    p.Backrow--;
                    break;
                case CardId.PharaohsServant:
                    p.Servant = false;
                    // CL1 reveal, CL2 shuffle Destruction. Dragoon is available
                    // before the sixth summon, including against Nibiru.
                    if ((!p.Variant || !p.Has(CardId.MagiciansRod)) && !p.GraveLocked && p.Gaze && p.Backrow > 0 && p.Slots > 1 && p.SpecialLeft > 1 && !p.WindExtra &&
                        p.Hand.Contains(CardId.GazeOfTimaeus) && p.Extra.Contains(CardId.RedEyesDarkDragoon) && p.Grave.Any(IsMagician))
                    {
                        p.Hand.Remove(CardId.GazeOfTimaeus);
                        ResolveFusion(p, p.Grave.First(IsMagician), CardId.RedEyesDarkDragoon);
                        p.Value += 6;
                    }
                    p.Summon(id, 7, 2500, p.HandTax);
                    if (step.Pick > 0 && p.Deck.Remove(step.Pick))
                    {
                        p.Backrow--;
                        p.Top = 0;
                        p.ReserveGaze |= step.Pick == CardId.GazeOfTimaeus;
                        p.Value += 9;
                    }
                    break;
                case CardId.ApprenticeLllusionMagician:
                    if (before.ApprenticeCost != 0 && step.Cost == before.ApprenticeCost)
                        p.Value += 66;
                    p.Hand.Remove(step.Cost);
                    if (!p.Redirect)
                        p.Grave.Add(step.Cost);
                    p.Summon(id, 6, 2000, p.HandTax);
                    if (p.Search)
                        p.Fetch(CardId.DarkMagician);
                    break;
                case CardId.WindwitchIceBell:
                    p.WindExtra = true;
                    p.Summon(id, 3, 0, p.HandTax);
                    if (!p.PreventDamage)
                        p.Life -= 500;
                    if (step.Pick == 0)
                        break;
                    p.Deck.Remove(step.Pick);
                    if (step.Pick == CardId.WindwitchSnowBell)
                    {
                        p.Top = 0;
                        p.Summon(CardId.WindwitchSnowBell, 1, 0, p.DeckTax);
                        break;
                    }
                    p.Top = 0;
                    p.Summon(CardId.WindwitchGlassBell, 4, 0, p.DeckTax);
                    if (p.Search && p.Deck.Contains(CardId.WindwitchSnowBell))
                    {
                        p.Fetch(CardId.WindwitchSnowBell);
                        p.WindOnly = true;
                    }
                    break;
                case CardId.WindwitchGlassBell:
                    p.Summon(id, 4, 1500, p.HandTax, true);
                    if (p.Search && p.Deck.Contains(CardId.WindwitchIceBell))
                    {
                        p.Fetch(CardId.WindwitchIceBell);
                        p.WindOnly = true;
                    }
                    break;
                case CardId.WindwitchSnowBell:
                    p.Summon(id, 1, 0, p.HandTax);
                    break;
                case CardId.WindwitchWinterBell:
                case CardId.ClearWingFastDragon:
                    p.Remove(CardId.WindwitchIceBell, true);
                    p.Remove(CardId.WindwitchGlassBell, true);
                    p.Summon(id, 7, id == CardId.WindwitchWinterBell ? 2400 : 2500, p.DeckTax);
                    break;
                case CardId.CrystalWingSynchroDragon:
                    p.Remove(CardId.WindwitchSnowBell, true);
                    p.Remove(CardId.WindwitchWinterBell, true);
                    p.Summon(id, 8, 3000, p.DeckTax);
                    break;
            }
            return p;
        }

        private static bool Lethal(Position p)
        {
            return p.Life <= 0 || p.Attack && p.Enemies == 0 && p.Field.Sum(b => b.Attack) >= p.Life;
        }

        private static int Evaluate(Position p)
        {
            int attack = p.Field.Sum(b => b.Attack);
            // Price each draw, including stacked effects. Keep a lethal finish
            // ahead of a defensive stop even when several draws are conceded.
            // On an exposed board, refusing every summon to deny a draw can
            // leave lethal on the table. Still prefer fewer draws for equal boards.
            int drawCost = p.FacingLethal ? 3 : 66;
            int score = (p.Variant ? AzaminaValue(p) : 0) + p.Value + 7 * (p.Hand.Count + p.Unknown) - p.Risk * drawCost;
            if (Lethal(p))
                return score + 5000;
            if (p.Attack)
                score += attack / 280;
            if (!p.Gaze && p.Hand.Contains(CardId.MagiciansRod) && p.Normal && p.Search && !p.Name)
                score -= 20;
            if (p.Ready(CardId.RedEyesDarkDragoon))
                score += p.Hand.Count + p.Unknown > 0 ? 168 : 93;
            if (p.Ready(CardId.DarkMagicianTheDragonKnight))
                score += p.SoulShield ? 123 : p.Circle ? 98 : 61;
            if (p.Ready(CardId.PharaohsServant))
                score += p.Hand.Any(RevealSpell) ? 58 : 40;
            if (p.Ready(CardId.Masquerena))
                score += !p.Extra.Contains(CardId.LittleKnight) || p.Field.Count < 2 ? 17 :
                    p.Field.Count == 2 && p.Ready(CardId.RedEyesDarkDragoon) ? 78 : 81;
            if (p.Ready(CardId.CrystalWingSynchroDragon))
                score += 132;
            if (p.Ready(CardId.ClearWingFastDragon))
                score += 76;
            if (p.Has(CardId.WindwitchWinterBell))
                score += 34;
            if (p.Has(CardId.WindwitchGlassBell))
                score += 16;
            if (p.Has(CardId.WindwitchSnowBell))
                score += 12;
            if (p.Has(CardId.MagiciansRod))
                score += 10;
            if (p.Has(CardId.DarkMagicianOfDestruction))
                score += 27;
            if (p.Has(CardId.DarkMagician))
                score += p.Search ? 12 : 21;
            if (p.Has(CardId.ApprenticeLllusionMagician))
                score += 4;
            if (p.Circle)
                score += 17;
            if (p.ReserveGaze && p.GazeTarget && p.Extra.Contains(CardId.RedEyesDarkDragoon))
                score += 30;
            // Re-evaluate the protection after each search. Awarding it only
            // when setting Gaze lets a fresh forecast spend the sole name again.
            if (p.ProtectedGaze)
                score += p.Hand.Contains(CardId.DarkMagicalCurtain) ? 96 : 78;
            if (p.Hand.Contains(CardId.MagicianNavigation) && p.Hand.Contains(CardId.DarkMagician))
                score += 17;
            if (p.Hand.Contains(CardId.EternalSoul) && (p.Grave.Any(IsMagician) || p.Hand.Contains(CardId.DarkMagician)))
                score += 14;
            if (p.Hand.Contains(CardId.GazeOfTimaeus) && p.GazeTarget && p.Gaze)
                score += 17;
            if (p.Normal && p.Hand.Contains(CardId.MagiciansRod) && p.Name && p.Gaze && p.LinkZone && !p.Redirect)
                score += 12;
            if (p.Search && p.Hand.Contains(CardId.DarkMagicalCurtain) && p.Curtain && !p.WindOnly)
                score += 13;
            if (p.Hand.Contains(CardId.MagiciansRod) && p.Normal && p.Search)
                score += 10;
            if (p.Top != 0 && (p.Hand.Contains(CardId.UpstartGoblin) || p.Draw && p.Name && p.Grave.Contains(CardId.SoulServant)))
                score += 10;
            if (p.Hand.Contains(CardId.AshBlossom) || p.Hand.Contains(CardId.MaxxC))
                score += 7;
            return score;
        }

        private sealed class Forecast
        {
            public Position After, End;
            public Step First;
            public int Score, Preference, Frontier;
        }

        // Compare finished boards using Evaluate alone. For pruning, also
        // reserve room for slower routes while the payoff is still in the Deck.
        // Otherwise an immediate Dragoon crowds out both the I:P line and
        // recovery after an interrupted summon.
        private static int Potential(Position p)
        {
            if (p.SpecialLeft == 0 || p.WindOnly || p.WindExtra)
                return 0;
            int value = 0;
            bool gaze = p.Gaze && p.Hand.Contains(CardId.GazeOfTimaeus) && p.Extra.Contains(CardId.RedEyesDarkDragoon);
            if (ShortRoute(p))
                value += 68;
            if (p.Variant && p.Has(CardId.CrossSheep))
                value += 50;
            if (p.Search && p.Destruction && p.Banish && p.Spell && p.Has(CardId.PharaohsServant) && p.Curtain && p.Normal)
                value += 58;
            if (p.Search && p.Destruction && p.Banish && p.Spell && p.Has(CardId.DarkMagician) &&
                p.Extra.Contains(CardId.DarkMagicianOfDestruction))
                value += 48;
            if (gaze && p.GazeTarget)
            {
                value += 147;
                if (p.LinkZone && !p.Redirect && !p.GraveLocked && (p.Has(CardId.MagiciansRod) ||
                    p.Normal && p.Hand.Contains(CardId.MagiciansRod)))
                    value += 57;
                if (p.Servant && (p.Hand.Contains(CardId.PharaohsServant) ||
                    p.DrawAllowed && p.Draw && p.Banish && !p.Redirect &&
                    (p.Hand.Contains(CardId.SoulServant) && p.Stack ||
                        p.Top == CardId.PharaohsServant && p.Grave.Contains(CardId.SoulServant))))
                    value += 47;
            }
            return value;
        }

        private static Forecast Search(Position root, HashSet<int> offers, Stopwatch clock, CancellationToken token)
        {
            const int width = 16, depth = 11, nodes = 800;
            var best = new Forecast { End = root, Score = Evaluate(root) };
            var beam = new List<Forecast> { best };
            int generated = 0;
            for (int ply = 0; ply < depth && beam.Count > 0; ++ply)
            {
                var next = new List<Forecast>();
                foreach (Forecast line in beam)
                {
                    if (Lethal(line.End))
                        continue;
                    foreach (Step step in Expand(line.End))
                    {
                        if (clock.ElapsedMilliseconds >= BudgetMilliseconds || token.IsCancellationRequested)
                            return null;
                        if (ply == 0 && !offers.Contains(step.Source))
                            continue;
                        if (++generated > nodes)
                            return best;
                        Position result = Apply(line.End, step);
                        var child = new Forecast
                        {
                            First = ply == 0 ? step : line.First,
                            After = ply == 0 ? result : line.After,
                            End = result,
                            Score = Evaluate(result) - ply - 1,
                            Frontier = Potential(result),
                            Preference = ply == 0 ? Priority(root, step) : line.Preference
                        };
                        if (child.Score > best.Score || child.Score == best.Score && child.Preference > best.Preference)
                            best = child;
                        next.Add(child);
                    }
                }
                // Keep one candidate per opener while paths are developing.
                // A quick Fusion must not crowd every Rod continuation out.
                var ordered = next.OrderByDescending(c => c.Score + c.Frontier).ThenByDescending(c => c.Preference).ToList();
                var heads = ordered.GroupBy(c => c.First.Source).Select(g => g.First());
                beam = heads.Concat(ordered).Distinct().Take(width).ToList();
            }
            return token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMilliseconds ? null : best;
        }

        private static int Priority(Position root, Step step)
        {
            if (root.Variant && AzaminaPriority(root, step) != 0)
                return AzaminaPriority(root, step);
            // Stable ties reserve Circle's banish and avoid shuffling a known top.
            if (root.Top != 0 && (step.Source == -CardId.SoulServant || step.Source == CardId.UpstartGoblin))
                return 12;
            if (step.Source == CardId.MagiciansRod)
                return root.Enemies > 0 && root.Hand.Contains(CardId.DarkMagicalCircle) ? 9 : 11;
            if (step.Source == CardId.UpstartGoblin && !root.Name && root.Hand.Contains(CardId.PharaohsServant)
                && root.Hand.Contains(CardId.GazeOfTimaeus))
                return 10;
            if (step.Source == CardId.DarkMagicalCircle && (root.Enemies > 0 ||
                root.Hand.Contains(CardId.PharaohsServant) && !root.Hand.Contains(CardId.DarkMagicalCurtain)))
                return 10;
            if (step.Source == CardId.DarkMagicalCurtain)
                return step.Pick == CardId.GazeOfTimaeus ? 9 : 8;
            if (step.Source == CardId.DarkMagicianOfDestruction)
                return step.Pick == CardId.MagiciansRod || step.Pick == CardId.SoulServant ? 7 : 6;
            if (step.Source == CardId.Masquerena)
                return root.CurtainFirst ? 5 : 3;
            if (step.Source == CardId.SoulServant)
                return 4;
            return 1;
        }

        private bool Usable(ClientCard card)
        {
            return !DefaultCheckWhetherCardIsNegated(card) && (!card.IsSpell() || card.Location == CardLocation.Grave
                || !DefaultCheckWhetherSpellActivateWillBeNegated(card));
        }

        private int Describe(ExecutorType type, ClientCard card, int desc)
        {
            if (card == null || card.Controller != 0)
                return 0;
            int id = card.Id;
            if (_variant && (AzaminaMain.Contains(id) || AzaminaLinks.Contains(id)))
                return DescribeAzamina(type, card, desc);
            if (type == ExecutorType.SpSummon && card.Location == CardLocation.Extra && Bot.ExtraDeck.Contains(card)
                && card.IsCode(CardId.DarkMagicianOfDestruction, CardId.Masquerena, CardId.WindwitchWinterBell,
                    CardId.ClearWingFastDragon, CardId.CrystalWingSynchroDragon))
                return id;
            if (type == ExecutorType.Activate && id == CardId.SoulServant && card.Location == CardLocation.Grave &&
                Bot.Graveyard.Contains(card) && desc == Util.GetStringId(id, 1))
                return -id;
            if (card.Location != CardLocation.Hand || !Bot.Hand.Contains(card))
                return 0;
            if (type == ExecutorType.SpellSet && id == CardId.GazeOfTimaeus)
                return -id;
            if (type == ExecutorType.Summon && (id == CardId.MagiciansRod ||
                id == CardId.WindwitchGlassBell && Bot.HasInMonstersZone(CardId.WindwitchIceBell)) ||
                type == ExecutorType.SpSummon && id == CardId.ApprenticeLllusionMagician)
                return id;
            if (type != ExecutorType.Activate)
                return 0;
            if (id == CardId.UpstartGoblin || id == CardId.DarkMagicalCircle)
                return desc == 0 ? id : 0;
            return card.IsCode(CardId.DarkMagicalCurtain, CardId.PharaohsServant, CardId.SoulServant, CardId.GazeOfTimaeus,
                CardId.WindwitchIceBell, CardId.WindwitchSnowBell) && desc == Util.GetStringId(id, 0) ? id : 0;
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
                    foreach (var card in main.SpellSetableCards)
                        offers.Add(Describe(ExecutorType.SpellSet, card, 0));
                    for (int i = 0; i < main.ActivableCards.Count; ++i)
                    {
                        ClientCard card = main.ActivableCards[i];
                        int source = Describe(ExecutorType.Activate, card, main.ActivableDescs[i]);
                        if (source != 0 && Usable(card))
                            offers.Add(source);
                    }
                    offers.Remove(0);
                    Position root = Capture();
                    // Only model the concealed body in the observed summon
                    // window. No inference about an opposing face-down card.
                    root.SetApprentice = !root.Variant && offers.Contains(CardId.DarkMagicianOfDestruction) &&
                        Bot.GetMonsterCount() == 1 && Bot.MonsterZone.Take(5).Any(c => c != null &&
                            c.IsFacedown() && c.IsCode(CardId.ApprenticeLllusionMagician));
                    if (offers.Contains(CardId.ApprenticeLllusionMagician))
                        root.ApprenticeCost = ApprenticeFollowup(root, main);
                    if (_prediction != null && !AsExpected(_prediction, root))
                        Logger.DebugWriteLine("DarkMagician: observed result changed, rebuilding from current offers.");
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

        private static bool AsExpected(Position expected, Position observed)
        {
            return expected.Top == observed.Top && expected.Curtain == observed.Curtain &&
                expected.Normal == observed.Normal && expected.Gaze == observed.Gaze &&
                expected.Draw == observed.Draw && expected.WindExtra == observed.WindExtra &&
                expected.WindOnly == observed.WindOnly && expected.Enemies == observed.Enemies &&
                expected.GraveLocked == observed.GraveLocked && expected.FacingLethal == observed.FacingLethal &&
                expected.SpecialTax == observed.SpecialTax &&
                expected.DeckTax == observed.DeckTax && expected.HandTax == observed.HandTax &&
                expected.Hand.Count + expected.Unknown == observed.Hand.Count &&
                expected.Hand.GroupBy(id => id).All(g => observed.Hand.Count(id => id == g.Key) >= g.Count()) &&
                expected.Field.Select(b => b.Code).OrderBy(id => id)
                    .SequenceEqual(observed.Field.Select(b => b.Code).OrderBy(id => id));
        }

        private bool OfferedNow(MainPhase main)
        {
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            if (Type == ExecutorType.SpellSet)
                return main.SpellSetableCards.Contains(Card);
            for (int i = 0; i < main.ActivableCards.Count; ++i)
                if (main.ActivableCards[i] == Card && main.ActivableDescs[i] == ActivateDescription)
                    return true;
            return false;
        }

        // A null result delegates unmodelled windows and partial observations to
        // their tactical handler. False means this exact offer lost to a better line.
        private bool? Planned()
        {
            MainPhase main = Duel.MainPhase;
            if (_azPending && !Bot.ExtraDeck.Any(c => c.Id == 0))
            {
                _variant = _ready = MatchesExtra(true);
                _azPending = false;
            }
            if (!_ready || main == null || !OpenMainPhase() || Duel.SolvingChainIndex != 0 || AI.SelectingEffectYn ||
                !Bot.DeckTrackingActive || _disconnect.IsCancellationRequested || Bot.Deck.Count + Bot.Hand.Count > 40)
                return null;
            int source = Describe(Type, Card, ActivateDescription);
            // The lone Glass normal is a fallback. Check an offered
            // Apprentice discard line before Glass commits us to WIND.
            bool fallbackGlass = source == 0 && !_variant && Type == ExecutorType.Summon &&
                Card.IsCode(CardId.WindwitchGlassBell) && Bot.HasInHand(CardId.DarkMagician) &&
                Bot.HasInHand(CardId.GazeOfTimaeus) && main.SpecialSummonableCards.Any(c =>
                    c.IsCode(CardId.ApprenticeLllusionMagician) && c.Location == CardLocation.Hand);
            if (source == 0 && !fallbackGlass || !OfferedNow(main))
                return null;
            if (_window != main)
            {
                _window = main;
                _decision = ChooseLine(main);
            }
            Forecast decision = _decision;
            if (fallbackGlass || decision == null || _disconnect.IsCancellationRequested)
                return null;
            Step step = decision.First;
            if (source != step.Source || Type == ExecutorType.Activate && !Usable(Card))
                return false;
            if (source == CardId.Masquerena || source == CardId.DarkMagicianOfDestruction)
            {
                var field = Bot.GetFaceupMonsters();
                var material = field.FirstOrDefault(c => c.Id == step.Cost);
                if (material == null && source == CardId.DarkMagicianOfDestruction &&
                    step.Cost == CardId.ApprenticeLllusionMagician && Bot.GetMonsterCount() == 1)
                    material = Bot.MonsterZone.Take(5).FirstOrDefault(c => c != null && c.IsFacedown() && c.IsCode(step.Cost));
                if (material == null)
                    return null;
                if (source == CardId.Masquerena)
                {
                    var rod = field.FirstOrDefault(c => c.IsCode(CardId.MagiciansRod));
                    if (rod == null)
                        return null;
                    AI.SelectMaterials(new[] { material, rod });
                }
                else
                    AI.SelectCard(material);
            }
            if (source == CardId.ApprenticeLllusionMagician)
            {
                var cost = Bot.Hand.FirstOrDefault(c => c != Card && c.IsCode(step.Cost));
                if (cost == null)
                    return null;
                AI.SelectCard(cost);
                AI.SelectPosition(FacingLethal() && Enemy.GetFaceupMonsters().All(c => c.GetDefensePower() >= Card.Attack)
                    ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack);
            }
            if (source == CardId.WindwitchSnowBell || source == CardId.WindwitchIceBell)
                AI.SelectPosition(CardPosition.FaceUpDefence);
            if (source == CardId.WindwitchWinterBell || source == CardId.ClearWingFastDragon || source == CardId.CrystalWingSynchroDragon)
            {
                int first = source == CardId.CrystalWingSynchroDragon ? CardId.WindwitchSnowBell : CardId.WindwitchIceBell;
                int second = source == CardId.CrystalWingSynchroDragon ? CardId.WindwitchWinterBell : CardId.WindwitchGlassBell;
                var field = Bot.GetFaceupMonsters();
                var a = field.FirstOrDefault(c => c.Id == first);
                var b = field.FirstOrDefault(c => c.Id == second);
                if (a == null || b == null)
                    return null;
                AI.SelectMaterials(new[] { a, b });
                AI.SelectPosition(CardPosition.FaceUpAttack);
                plan_A = source == CardId.CrystalWingSynchroDragon;
            }
            if (_variant && !CommitAzamina(step))
                return false;
            _source = Card;
            _pick = step.Pick;
            _prediction = decision.After;
            Logger.DebugWriteLine("DarkMagician: chose " + source + " target " + step.Pick + " cost " +
                step.Cost + " score " + decision.Score);
            return true;
        }

        private void RetireForecast()
        {
            _source = null;
            _prediction = null;
            _decision = null;
            _window = null;
            _pick = 0;
        }

        private void OnDisconnected(Exception error)
        {
            _disconnect.Cancel();
            RetireForecast();
        }

        public override void OnDraw(int player)
        {
            if (player == 0)
                _knownTop = 0;
            base.OnDraw(player);
        }

        private readonly Dictionary<ClientCard, int> _expires = new Dictionary<ClientCard, int>();

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null)
                return;
            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone)
            {
                if (card == _directServant)
                    _directServant = null;
                _expires.Remove(card);
                spentDragoons.Remove(card);
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                card.IsCode(CardId.RedEyesDarkDragoon, CardId.DarkMagicianTheDragonKnight))
            {
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                if (resolving != null && resolving.ActivatePlayer == 0 && resolving.IsActivateCode(CardId.GazeOfTimaeus))
                    _expires[card] = Duel.Turn + 1;
            }
            if ((previousControler == 0 && previousLocation == (int)CardLocation.Deck) ||
                (currentControler == 0 && currentLocation == (int)CardLocation.Deck))
                _knownTop = 0;
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            var summoned = Duel.SummoningCards.Where(c => c != null && c.Controller == 0).ToList();
            if (summoned.Count == 0)
                return;
            ++_specials;
            _summons += summoned.Count;
            foreach (ClientCard card in summoned)
            {
                if (_variant && card.Id == CardId.Diabellstar)
                {
                    _witchRoute = !Bot.HasInMonstersZone(CardId.FirewallDragon);
                    _azUsed.Add(CardId.Diabellstar);
                }
                if (card.IsCode(CardId.DarkMagicianOfDestruction))
                    _destruction = true;
                if (card.HasType(CardType.Fusion | CardType.Link | CardType.Xyz))
                    _darkExtra = true;
            }
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (_variant && player == 0 && location == CardLocation.MonsterZone)
            {
                int zone = AzaminaPlace(cardId, available);
                if (zone != 0)
                    return zone;
            }
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    if (column >= 0 && column < 5)
                        safe &= ~(1 << column);
                if (safe != 0 && safe != available)
                    return safe & -safe;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        // Both openers converge once Destruction and Rod can be linked.
        // Observe the actual attempts, field and grave again after every chain.
        private ClientCard pendingMasquerena;
        private bool normalSummonAttempted;
        private bool curtainActivated;
        private bool curtainOpened;
        private bool soulStacked;
        private bool soulDrawAttempted;
        private readonly HashSet<ClientCard> spentDragoons = new HashSet<ClientCard>();

        public override void OnSpSummoning()
        {
            pendingMasquerena = null;
            base.OnSpSummoning();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                ++_summons;
                normalSummonAttempted = true;
            }
        }

        public override void OnChaining(int player, ClientCard card)
        {
            pendingMasquerena = null;
            base.OnChaining(player, card);
            if (player != 0)
                RetireForecast();
            if (card != null && card.IsSpell())
                _spell = true;
            if (player != 0 || card == null)
                return;
            if (_variant)
            {
                if (card.IsCode(CardId.IllusionOfChaos, CardId.MagiciansSouls))
                    _azUsed.Add(card.Id);
                if (card.IsCode(CardId.Protectcode, CardId.FirewallDragon, CardId.CharmerQuartet, CardId.Zealantis)
                    || card.Id == CardId.Hallowed && card.Location == CardLocation.Grave)
                    _azUsed.Add(-card.Id);
            }
            if (card.IsCode(CardId.GazeOfTimaeus))
                _gaze = true;
            if (card.IsCode(CardId.PharaohsServant) && card.Location == CardLocation.Hand)
                _servant = true;
            if (card.IsCode(CardId.WindwitchIceBell) && card.Location == CardLocation.Hand)
                _windExtra = true;
            if (card.IsCode(CardId.DarkMagicalCurtain))
            {
                curtainActivated = true;
                curtainOpened = !normalSummonAttempted;
            }
            if (card.IsCode(CardId.SoulServant) && card.Location == CardLocation.Grave)
                soulDrawAttempted = true;
            if (card.IsCode(CardId.WindwitchGlassBell))
                WindwitchGlassBelleff_used = true;
            if (card.IsCode(CardId.RedEyesDarkDragoon) && Duel.LastChainPlayer == 1)
                spentDragoons.Add(card);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (Duel.IsCurrentSolvingChainNegated())
            {
                RetireForecast();
                _stackChoice = 0;
                return;
            }
            if (link != null && link.IsActivateCode(CardId.OneDayOfPeace))
                _peaceThrough = Duel.Turn + 1;
            if (link != null && link.ActivatePlayer == 1 &&
                (link.IsActivateCode(CardId.Waboku) || link.IsActivateCode(CardId.ThreateningRoar)))
                _noDirectAttack = true;
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(CardId.LittleKnight) &&
                    link.ActivateDescription == Util.GetStringId(CardId.LittleKnight, 0))
                    _noDirectAttack = true;
                if (_variant)
                {
                    if (link.IsActivateCode(CardId.Protectcode))
                        _talkerReturned = true;
                    if (link.IsActivateCode(CardId.CharmerQuartet))
                        _quartetLock = true;
                    if (link.IsActivateCode(CardId.Zealantis) && link.ActivateDescription == Util.GetStringId(CardId.Zealantis, 0))
                    {
                        _quartetLock = false;
                        _zealantisReset = true;
                    }
                    if (link.IsActivateCode(CardId.Deception) && link.ActivateDescription == Util.GetStringId(CardId.Deception, 0))
                        _azUsed.Add(-CardId.Deception);
                }
                if (link.IsActivateCode(CardId.WindwitchGlassBell))
                    _windOnly = true;
                if (link.IsActivateCode(CardId.DarkMagicalCircle))
                {
                    if (link.ActivateDescription == Util.GetStringId(CardId.DarkMagicalCircle, 1))
                        _circleUsed = true;
                    else
                        _knownTop = 0;
                }
            }
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.SoulServant)
                && link.ActivateLocation != CardLocation.Grave)
            {
                soulStacked = true;
                _knownTop = _stackChoice;
                _stackChoice = 0;
            }
        }

        private bool OpenMainPhase()
        {
            // Free-chain prompts after Curtain and Destruction precede the idle
            // command that can actually perform the next Extra Deck summon.
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.CurrentChain.Count == 0 && CurrentTiming == -1;
        }

        private bool ActiveSoul()
        {
            return Bot.GetSpells().Any(c => c.IsCode(CardId.EternalSoul) && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool CanUseMagician()
        {
            return Bot.GetFaceupMonsters().Any(c => c.CurrentCode == CardId.DarkMagician) ||
                !ValleyActive() && Bot.Graveyard.Any(c => c.CurrentCode == CardId.DarkMagician);
        }

        private bool OpeningCircle()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            // Resolve Circle before Curtain so the summon can remove an opposing card.
            return OpenMainPhase() && Card.Location == CardLocation.Hand && Enemy.GetFieldCount() != 0
                && Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCurtain) && UniqueFaceupSpell();
        }

        private bool CurtainEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            return OpenMainPhase() && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                && (Bot.HasInHand(CardId.DarkMagician) || Bot.HasInDeck(CardId.DarkMagician))
                && Bot.MonsterZone.Take(5).Any(c => c == null);
        }

        private bool DestructionSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (TaxedFusionAvailable())
                return false;
            ClientCard material = Bot.GetFaceupMonsters()
                .Where(c => c.IsCode(CardId.DarkMagician, CardId.ApprenticeLllusionMagician))
                .OrderByDescending(c => c.IsCode(CardId.DarkMagician)).FirstOrDefault();
            // With no Rod or Curtain, a Spell followed by Servant can still reach
            // Destruction's search. Keep Servant if the main route is already live.
            if (material == null && !normalSummonAttempted && !curtainActivated
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.MagiciansRod))
                material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.PharaohsServant));
            if (material == null || (!DefaultCheckWhetherBotCanSearch() && material.CurrentCode == CardId.DarkMagician))
                return false;
            // c59400890 uses SelectUnselect with HINTMSG_REMOVE, not a FusionMaterial prompt.
            AI.SelectCard(material);
            return true;
        }

        private bool DestructionSearch()
        {
            return DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIsNegated(Card);
        }

        private bool MissingStarter()
        {
            return !Bot.HasInHand(CardId.DarkMagicalCurtain) && !Bot.HasInHand(CardId.MagiciansRod)
                && (Bot.HasInDeck(CardId.DarkMagicalCurtain) || Bot.HasInGraveyard(CardId.DarkMagicalCurtain))
                && (Bot.HasInDeck(CardId.DarkMagician) || Bot.HasInHand(CardId.DarkMagician));
        }

        private bool SetSoulServant()
        {
            // A WIND fallback or a failed search can leave the grave draw offline.
            // Set the Quick-Play for the opponent's End Phase and the next natural draw.
            return MissingStarter() && !CanUseMagician() && !Bot.HasInSpellZone(CardId.SoulServant)
                && (!Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon) || Bot.Hand.Count > 1);
        }

        private bool SoulServantEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Duel.Player == 1 && Card.Location == CardLocation.SpellZone)
            {
                bool end = Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0;
                bool threatened = Duel.LastChainPlayer == 1 && Util.IsChainTarget(Card) &&
                    Card.IsFacedown() && Util.ChainCountPlayer(0) == 0;
                return (end || threatened) && !soulStacked && MissingStarter() &&
                    (Bot.HasInDeck(CardId.DarkMagicalCurtain) || !ValleyActive()) &&
                    !DefaultCheckWhetherSpellActivateWillBeNegated(Card);
            }
            if (!OpenMainPhase() || !DefaultCheckWhetherBotCanDraw() || soulDrawAttempted)
                return false;
            if (Card.Location == CardLocation.Grave)
                return !ValleyActive();
            if (soulStacked || DefaultCheckWhetherSpellActivateWillBeNegated(Card))
                return false;
            // Circle or Upstart can take a stacked Curtain even without a Magician.
            return CanUseMagician() || Bot.HasInHand(CardId.UpstartGoblin)
                || (Bot.HasInHand(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle))
                || (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician)
                    && Bot.HasInExtra(CardId.DarkMagicianOfDestruction));
        }

        private bool TaxedFusionAvailable()
        {
            return !_gaze && Bot.HasInHand(CardId.GazeOfTimaeus) && Bot.HasInExtra(CardId.RedEyesDarkDragoon)
                && (DrawsPerSummon(CardId.MaxxC) + DrawsPerSummon(_CardId.MulcharmyFuwalos) > 0) && CanUseMagician();
        }

        private bool MasquerenaSummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (ValleyActive() || TaxedFusionAvailable())
                return false;
            var monsters = Bot.GetFaceupMonsters();
            ClientCard rod = monsters.FirstOrDefault(c => c.IsCode(CardId.MagiciansRod));
            ClientCard magician = monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagicianOfDestruction))
                ?? monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagician));
            if (rod == null || magician == null || !Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus)
                || !Bot.HasInExtra(CardId.LittleKnight))
                return false;
            AI.SelectMaterials(new[] { magician, rod });
            return true;
        }

        private bool PharaohsServantEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.Hand)
            {
                if (!OpenMainPhase() || !Bot.Hand.Any(c => c.IsSpell()))
                    return false;
                // With Gaze but no material, dig for a starter and enable the
                // alternate summon first. Keep Gaze in hand for the reveal.
                if (!CanUseMagician() && Bot.HasInHand(CardId.GazeOfTimaeus) && !curtainActivated
                    && Duel.MainPhase.ActivableCards.Any(c => (c.IsCode(CardId.UpstartGoblin)
                        || (c.IsCode(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle)))
                        && !DefaultSpellWillBeNegated(c)))
                    return false;
                return true;
            }
            if (Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer == 0)
                return false;
            if (OpenMainPhase() && Bot.HasInHand(CardId.DarkMagicAttack))
                return false;
            // Do not pay a spell to clear the first blind set during setup.
            // Retain the option through the opponent's last Main Phase window.
            if (Duel.Player == 1 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !Util.IsChainTarget(Card) && (CurrentTiming < 0 || (CurrentTiming & 4) == 0)
                && Enemy.GetSpellCount() == 1 && Enemy.GetSpells().Any(c => c.IsFacedown()))
                return false;
            // A resolving Normal Spell will leave anyway. Sweep persistent cards and sets.
            return Enemy.GetSpells().Any(c => c.IsFacedown() || c.HasType(CardType.Continuous)
                || c.HasType(CardType.Field) || c.HasType(CardType.Equip) || c.HasType(CardType.Pendulum));
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // GameAI attacks with the last sorted attacker against an empty field.
            // Attacked alone also marks monsters that could never attack.
            ClientCard next = attackers.LastOrDefault();
            if (defenders.Count == 0 && next != null && next.CanDirectAttack && next.IsCode(CardId.PharaohsServant))
            {
                _directServant = next;
                _directLife = Enemy.LifePoints;
            }
            return base.OnBattle(attackers, defenders);
        }

        private bool BattleGaze()
        {
            if (_gaze || _noDirectAttack || _peaceThrough >= Duel.Turn || _windExtra || _windOnly || _quartetLock ||
                Duel.CurrentChain.Count != 0 || Duel.SolvingChainIndex != 0 || Duel.BattlePhase == null ||
                Enemy.GetFieldCount() != 0 || Enemy.LifePoints <= 0 || Enemy.LifePoints > 3000 ||
                !Bot.HasInExtra(CardId.RedEyesDarkDragoon) || _directServant == null ||
                !_directServant.Attacked || Enemy.LifePoints >= _directLife ||
                !Bot.GetFaceupMonsters().Contains(_directServant) || _directServant.CurrentCode != CardId.DarkMagician)
                return false;
            int remaining = Duel.BattlePhase.AttackableCards.Where(c => c.CanDirectAttack && !c.Attacked &&
                c.IsAttack() && c.Controller == 0).Sum(c => Math.Max(0, c.Attack));
            return remaining < Enemy.LifePoints;
        }

        // A temporary Fusion does not solve a board that Servant already beats.
        // Keep the permanent attacker until an actual threat or a finishing hit.
        private bool KeepServant(ClientCard gaze)
        {
            if (gaze.Location != CardLocation.SpellZone || Duel.CurrentChain.Count != 0 ||
                Enemy.GetSpellCount() != 0 || Enemy.GetMonsterCount() == 0 || spentDragoons.Count != 0 ||
                !ValleyActive() && Bot.Graveyard.Any(c => c.CurrentCode == CardId.DarkMagician))
                return false;
            var names = Bot.GetFaceupMonsters().Where(c => c.CurrentCode == CardId.DarkMagician).ToList();
            if (names.Count != 1 || !names[0].IsCode(CardId.PharaohsServant) || !names[0].IsAttack())
                return false;
            var targets = Enemy.GetFaceupMonsters();
            int count = Enemy.GetMonsterCount();
            // A lone set defender cannot attack. Preserve the attacker for
            // the next combat without inferring the identity of the set card.
            if (targets.Count == 0)
                return count == 1 && Enemy.GetMonsters().Any(c => c.IsFacedown() && c.IsDefense());
            int power = names[0].Attack;
            if (targets.Count != count || count > 2 ||
                targets.Any(c => !c.HasType(CardType.Normal) || c.GetDefensePower() >= power))
                return false;
            var allies = Bot.GetFaceupMonsters().Where(c => c != names[0] && c.IsAttack()).ToList();
            // Only project a pair if both attackers can beat either target.
            if (count == 2 && (allies.Count != 1 || targets.Any(c => !c.IsAttack() || c.Attack >= allies[0].Attack)))
                return false;
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null ||
                !Duel.MainPhase.CanBattlePhase || _peaceThrough >= Duel.Turn || !targets.All(c => c.IsAttack()))
                return true;
            int others = _noDirectAttack && count == 1 ? 0 : allies.Sum(c => c.Attack);
            int damage = power + others - targets.Sum(c => c.Attack);
            return damage >= Enemy.LifePoints || damage + 3000 - power < Enemy.LifePoints;
        }

        private bool GazeEffect()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (DefaultCheckWhetherSpellActivateWillBeNegated(Card) || !CanUseMagician())
                return false;
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStart && Duel.CurrentChain.Count == 0)
            {
                _battleGaze = BattleGaze();
                return _battleGaze;
            }
            ChainInfo latest = Duel.CurrentChainInfo.LastOrDefault();
            if (latest != null && latest.ActivatePlayer == 0)
            {
                if (_variant && Bot.HasInExtra(CardId.CrossSheep) && Bot.HasInMonstersZone(CardId.MagiciansRod) &&
                    Bot.HasInMonstersZone(CardId.DarkMagicianOfDestruction))
                    return false;
                // Reveal Gaze for the hand effect, then chain that same Quick-Play.
                return latest.IsActivateCode(CardId.PharaohsServant) && latest.ActivateLocation == CardLocation.Hand;
            }
            if (Util.IsChainTarget(Card) || Duel.ChainTargets.Any(c => c.Controller == 0
                && c.CurrentCode == CardId.DarkMagician))
                return true;
            if (KeepServant(Card))
                return false;
            if (Bot.HasInSpellZone(CardId.GazeOfTimaeus) && Bot.HasInMonstersZone(CardId.PharaohsServant, true, faceUp: true)
                && !Bot.Graveyard.Any(c => c.CurrentCode == CardId.DarkMagician)
                && Bot.Hand.Any(c => c.IsSpell() && !c.IsCode(CardId.GazeOfTimaeus)) &&
                (Duel.Player == 0 && Duel.Turn == 1 && Enemy.GetFieldCount() == 0 ||
                    Duel.Player == 1 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() == 0))
                return false;
            // A set Gaze is live on the next turn. Do not trade a permanent
            // attacker for a timed Fusion after S:P already cleared the field.
            if (Card.Location == CardLocation.SpellZone && Enemy.GetFieldCount() == 0 &&
                Bot.HasInMonstersZone(CardId.PharaohsServant) && !Bot.Graveyard.Any(c => c.CurrentCode == CardId.DarkMagician))
            {
                if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1)
                    return false;
                int attack = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsCode(CardId.PharaohsServant))
                    .Sum(c => c.Attack);
                if (attack + 3000 < Enemy.LifePoints || attack + 2500 >= Enemy.LifePoints)
                    return false;
            }
            if (Duel.Player == 0)
                return OpenMainPhase();
            if (Duel.CurrentChain.Count == 0 && Bot.GetFaceupMonsters().Any(LeavesTonight) &&
                Bot.HasInMonstersZone(CardId.Masquerena) && Bot.HasInExtra(CardId.LittleKnight) &&
                (CurrentTiming & 4) != 0 && CurrentTiming >= 0)
                return false;
            // The first Dragoon can negate before the set Gaze spends the Servant.
            return Duel.CurrentChain.Count == 0 && (!Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon)
                || spentDragoons.Count > 0 || Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End);
        }

        private bool SetGaze()
        {
            if (_window == Duel.MainPhase && _decision != null && _decision.First.Source != 0)
                return _decision.First.Source == -CardId.GazeOfTimaeus && Planned() == true;
            return !Bot.HasInSpellZone(CardId.GazeOfTimaeus) && !Bot.HasInHand(CardId.PharaohsServant)
                && (CanUseMagician() || Bot.HasInSpellZone(CardId.MagicianNavigation)
                    || Bot.HasInSpellZone(CardId.EternalSoul));
        }

        private static bool MonsterEffectReaches(ClientCard source, ClientCard target)
        {
            // This is immunity to activated monster effects, separate from
            // targeting protection. Circle and the other spells remain live.
            if (source == null || target.Location != CardLocation.MonsterZone || !target.IsFaceup() || target.IsDisabled())
                return true;
            if (target.IsCode(CardId.DivineAnimaInfinity))
            {
                // The live handler uses current ATK. The proposed Extra Deck
                // body and a departed handler use their printed value.
                int attack = source.Location == CardLocation.MonsterZone && source.IsFaceup() ? source.Attack :
                    source.Data != null ? source.Data.Attack : source.Attack;
                return attack < 0 || attack >= target.Attack;
            }
            if (target.IsCode(CardId.CrimsonNova))
            {
                // Crimson Nova checks original ATK, including the 3000 boundary.
                // A Dragoon buff alone never crosses this threshold.
                int attack = source.BaseAttack != 0 || source.Data == null ? source.BaseAttack : source.Data.Attack;
                return attack < 0 || attack > 3000;
            }
            return true;
        }

        private ClientCard RemovalTarget(ClientCard source)
        {
            ClientCard preferred = Util.GetBestEnemyCard(false, true);
            if (preferred != null && MonsterEffectReaches(source, preferred))
                return preferred;
            return Enemy.GetMonsters().Where(c => MonsterEffectReaches(source, c) &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .OrderByDescending(c => c.IsFaceup() && c.IsFloodgate())
                .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault() ?? Util.GetBestEnemySpell(false, true);
        }

        private bool EvadeChains()
        {
            // Moving Chains' only target makes it destroy itself. Keep both
            // the discard and Dragoon's negate for the next opposing effect.
            if (Duel.Player != 1 || Duel.LastChainPlayer != 1 || Duel.CurrentChainInfo.Count != 1 ||
                !Duel.CurrentChainInfo[0].IsActivateCode(CardId.ArchfiendsChains) || Duel.ChainTargets.Count != 1 ||
                !Bot.HasInExtra(CardId.RedEyesDarkDragoon) || !Bot.GetFaceupMonsters().Any(c =>
                    c.IsCode(CardId.RedEyesDarkDragoon) && !c.IsDisabled() && !spentDragoons.Contains(c)))
                return false;
            ClientCard target = Duel.ChainTargets[0];
            return target.Controller == 0 && target.Location == CardLocation.MonsterZone && target.IsFaceup() &&
                target.IsCode(CardId.PharaohsServant) && target.CurrentCode == CardId.DarkMagician && GazeEffect();
        }

        private bool DragoonEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 1 && Bot.Hand.Count > 0
                    && ActivateDescription != Util.GetStringId(CardId.RedEyesDarkDragoon, 0);
            return OpenMainPhase() && Enemy.GetMonsters().Any(c => MonsterEffectReaches(Card, c))
                && ActivateDescription != Util.GetStringId(CardId.RedEyesDarkDragoon, 1);
        }

        private bool LeavesTonight(ClientCard card)
        {
            int due;
            return _expires.TryGetValue(card, out due) && due == Duel.Turn;
        }

        private bool MasquerenaEffect()
        {
            if (Duel.Player != 1 || DefaultCheckWhetherCardIsNegated(Card)
                || !Bot.HasInExtra(CardId.LittleKnight) || Duel.LastChainPlayer == 0)
                return false;
            bool threatened = Util.IsChainTarget(Card);
            if (!threatened && RemovalTarget(Bot.ExtraDeck.FirstOrDefault(c => c.Id == CardId.LittleKnight)) == null)
                return false;
            // At the last main-phase window convert a temporary Fusion into
            // S:P instead of losing both the Fusion and an exposed I:P.
            bool lastWindow = CurrentTiming >= 0 && (CurrentTiming & 4) != 0;
            return Bot.GetFaceupMonsters().Any(c => c != Card && (spentDragoons.Contains(c)
                || (LeavesTonight(c) && (lastWindow || threatened))
                || c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician)
                || (c.IsCode(CardId.PharaohsServant) && (!Bot.HasInSpellZone(CardId.GazeOfTimaeus) || threatened))
                || (c.IsCode(CardId.RedEyesDarkDragoon) && Bot.GetHandCount() == 0)));
        }

        private bool LittleKnightSummon()
        {
            // Recover from a stopped search without spending a live Gaze target.
            if (Duel.Phase != DuelPhase.Main2 && Util.GetProblematicEnemyMonster(0, true) == null
                && Util.GetProblematicEnemySpell() == null)
                return false;
            if (RemovalTarget(Card) == null)
                return false;
            var monsters = Bot.GetFaceupMonsters();
            ClientCard first = monsters.FirstOrDefault(c => c.IsCode(CardId.ApprenticeWitchling,
                CardId.Masquerena, CardId.VentriloauistsClaraAndLucika))
                ?? monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagicianOfDestruction)
                    && !Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus));
            ClientCard other = monsters.FirstOrDefault(c => c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician));
            if (first == null || other == null)
                return false;
            AI.SelectMaterials(new[] { first, other });
            return true;
        }

        private bool LittleKnightEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.LittleKnight, 1)
                || (ActivateDescription == -1 && Duel.LastChainPlayer == 1))
            {
                return Duel.LastChainPlayer == 1
                    && Enemy.GetFaceupMonsters().Any(c => MonsterEffectReaches(Card, c) &&
                        !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
            }
            return RemovalTarget(Card) != null || Enemy.Graveyard.Count > 0;
        }

        // All the following costs, targets and resolution prompts are single-card choices.
        // Prefer a Deck copy when both sources would concede the same draws.
        private static ClientCard Prefer(IEnumerable<ClientCard> cards, params int[] ids)
        {
            foreach (int id in ids)
            {
                ClientCard card = cards.FirstOrDefault(c => c.IsCode(id));
                if (card != null)
                    return card;
            }
            return cards.FirstOrDefault();
        }

        private ClientCard SearchMagicianCard(IList<ClientCard> cards, int source)
        {
            var order = new List<int>();
            bool rodAvailable = Bot.HasInHandOrHasInMonstersZone(CardId.MagiciansRod);
            // A Gaze just set by Servant cannot be activated this turn.
            bool haveGaze = Bot.HasInHand(CardId.GazeOfTimaeus)
                || (Bot.HasInSpellZone(CardId.GazeOfTimaeus) && !Bot.HasInMonstersZone(CardId.PharaohsServant));
            if (source == CardId.DarkMagicianOfDestruction && !normalSummonAttempted && !rodAvailable)
                order.Add(CardId.MagiciansRod);
            if (!curtainActivated && !Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCurtain)
                && (Bot.HasInHand(CardId.DarkMagician) || Bot.HasInDeck(CardId.DarkMagician)))
                order.Add(CardId.DarkMagicalCurtain);
            if (!haveGaze && (source == CardId.DarkMagicalCurtain || CanUseMagician()))
                order.Add(CardId.GazeOfTimaeus);
            if (!Bot.HasInHandOrInSpellZone(CardId.SoulServant) && !soulStacked && !soulDrawAttempted
                && !Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                order.Add(CardId.SoulServant);
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                order.Add(CardId.PharaohsServant);
            if (!haveGaze)
                order.Add(CardId.GazeOfTimaeus);
            if (!Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                order.Add(CardId.DarkMagicalCircle);
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation))
                order.Add(CardId.MagicianNavigation);
            if (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul))
                order.Add(CardId.EternalSoul);
            order.AddRange(new[] { CardId.LllusionMagic, CardId.MagicianNavigation, CardId.DarkMagicAttack });
            return Prefer(cards, order.ToArray());
        }

        private ClientCard StackSoulServant(IList<ClientCard> cards)
        {
            var pool = cards.Where(c => c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)
                .OrderByDescending(c => c.Location == CardLocation.Deck);
            if (Duel.Player == 0 && DrawsPerSummon(CardId.MaxxC) > 0 && Enemy.GetFieldCount() == 0 &&
                Bot.HasInSpellZone(CardId.GazeOfTimaeus) && Bot.HasInHandOrInSpellZone(CardId.SolemnStrike) &&
                Bot.LifePoints > 1500 && !Bot.HasInHand(CardId.DarkMagicalCurtain))
                return Prefer(pool, CardId.DarkMagicalCurtain, CardId.MagiciansRod, CardId.DarkMagicalCircle);
            if (!curtainActivated && (!CanUseMagician() || Duel.Player == 1
                || (Bot.HasInMonstersZone(CardId.PharaohsServant) && MissingStarter())))
                return Prefer(pool, CardId.DarkMagicalCurtain, CardId.MagiciansRod, CardId.GazeOfTimaeus, CardId.DarkMagicalCircle);
            if (!Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus))
                return Prefer(pool, CardId.GazeOfTimaeus, CardId.PharaohsServant, CardId.DarkMagicalCircle);
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                return Prefer(pool, CardId.PharaohsServant, CardId.MagiciansRod, CardId.DarkMagicalCircle);
            return Prefer(pool, CardId.DarkMagicalCircle, CardId.EternalSoul, CardId.DarkMagicAttack);
        }

        private ClientCard DiscardCost(IList<ClientCard> cards)
        {
            return cards.OrderByDescending(c => Bot.Hand.Count(hand => hand.IsCode(c.Id)) > 1)
                .ThenByDescending(c => c.IsCode(CardId.DarkMagician, CardId.SoulServant, CardId.MagicianNavigation))
                .ThenBy(c => c.IsCode(CardId.GazeOfTimaeus, CardId.DarkMagicalCurtain, CardId.AshBlossom))
                .FirstOrDefault();
        }

        private ClientCard MasquerenaMaterial(IList<ClientCard> cards)
        {
            return cards.OrderByDescending(c => c.IsCode(CardId.Masquerena))
                .ThenByDescending(c => spentDragoons.Contains(c))
                .ThenByDescending(LeavesTonight)
                .ThenByDescending(c => c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician))
                .ThenBy(c => c.IsCode(CardId.PharaohsServant)).FirstOrDefault();
        }

        private ClientCard ResolveMagicianCard(ChainInfo link, IList<ClientCard> cards, int hint)
        {
            if (link.IsActivateCode(CardId.DarkMagicalCurtain) && hint == HintMsg.SpSummon)
            {
                // A draw effect may have resolved above Curtain in this very chain.
                CardLocation preferred = DrawsPerSummon(_CardId.MulcharmyFuwalos) > DrawsPerSummon(_CardId.MulcharmyPurulia)
                    ? CardLocation.Hand : CardLocation.Deck;
                return Prefer(cards.OrderByDescending(c => c.Location == preferred),
                    CardId.DarkMagician, CardId.ApprenticeLllusionMagician, CardId.PharaohsServant);
            }
            if (link.ActivatePlayer != 0)
                return null;
            if (link.IsActivateCode(CardId.EternalSoul) && hint == HintMsg.SpSummon)
                return Prefer(cards.OrderByDescending(c => c.Location == CardLocation.Grave),
                    CardId.DarkMagicianTheDragonKnight, CardId.PharaohsServant, CardId.DarkMagician);
            if (link.IsActivateCode(CardId.EternalSoul) && hint == HintMsg.AddToHand)
                return Prefer(cards, CardId.DarkMagicAttack);
            if (link.IsActivateCode(CardId.WindwitchIceBell) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.WindwitchGlassBell, CardId.WindwitchSnowBell);
            if (link.IsActivateCode(CardId.WindwitchGlassBell) && hint == HintMsg.AddToHand)
                return Bot.HasInMonstersZone(CardId.WindwitchIceBell) && !Bot.HasInHand(CardId.WindwitchSnowBell)
                    ? Prefer(cards, CardId.WindwitchSnowBell, CardId.WindwitchIceBell)
                    : Prefer(cards, CardId.WindwitchIceBell, CardId.WindwitchSnowBell);
            if (link.IsActivateCode(CardId.WindwitchWinterBell) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.ApprenticeLllusionMagician, CardId.DarkMagician,
                    CardId.PharaohsServant, CardId.WindwitchGlassBell);
            if (link.IsActivateCode(CardId.MagicianNavigation) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.ApprenticeLllusionMagician, CardId.DarkMagician,
                    CardId.PharaohsServant, CardId.MagicianOfLllusion);
            if (hint == HintMsg.AddToHand && link.IsActivateCode(CardId.MagiciansRod, CardId.DarkMagicalCurtain,
                CardId.DarkMagicianOfDestruction, CardId.DarkMagicalCircle))
            {
                ClientCard picked = link.RelatedCard == _source && _pick > 0
                    ? cards.FirstOrDefault(c => c.IsCode(_pick)) : null;
                return picked ?? SearchMagicianCard(cards, link.ActivateId);
            }
            if (link.IsActivateCode(CardId.SoulServant) && link.ActivateLocation != CardLocation.Grave
                && hint == Util.GetStringId(CardId.SoulServant, 2))
            {
                ClientCard picked = link.RelatedCard == _source && _pick > 0
                    ? cards.Where(c => c.IsCode(_pick) && (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave))
                        .OrderByDescending(c => c.Location == CardLocation.Deck).FirstOrDefault() : null;
                picked = picked ?? StackSoulServant(cards);
                _stackChoice = picked != null ? picked.Id : 0;
                return picked;
            }
            if (link.IsActivateCode(CardId.PharaohsServant) && hint == HintMsg.Set)
                return Prefer(cards, CardId.GazeOfTimaeus, CardId.EternalSoul, CardId.DarkMagicalCircle);
            if (link.IsActivateCode(CardId.GazeOfTimaeus) && hint == HintMsg.SpSummon)
            {
                // Dragon Knight becomes Dark Magician on the field. A live
                // Eternal Soul shields it and its effect protects our backrow.
                if (_battleGaze && Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStart)
                    return Prefer(cards, CardId.RedEyesDarkDragoon, CardId.DarkMagicianTheDragonKnight);
                if (Bot.Hand.Count == 0 && ActiveSoul())
                    return Prefer(cards, CardId.DarkMagicianTheDragonKnight, CardId.RedEyesDarkDragoon);
                return Prefer(cards, CardId.RedEyesDarkDragoon, CardId.DarkMagicianTheDragonKnight);
            }
            if (link.IsActivateCode(CardId.RedEyesDarkDragoon) && hint == HintMsg.Destroy)
                return cards.Where(c => MonsterEffectReaches(link.RelatedCard, c))
                    .OrderByDescending(c => c.IsFaceup() && (c.Data?.Attack ?? 0) >= Enemy.LifePoints)
                    .ThenByDescending(c => c.IsFaceup() && c.IsFloodgate()).ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault();
            if (link.IsActivateCode(CardId.Masquerena))
            {
                if (hint == HintMsg.SpSummon)
                {
                    ClientCard choice = Prefer(cards, CardId.LittleKnight);
                    // At CL1 the engine may end the chain before it sends the
                    // two Link material choices. Bind those to this exact I:P.
                    if (choice.IsCode(CardId.LittleKnight) && Duel.SolvingChainIndex == 1)
                        pendingMasquerena = link.RelatedCard;
                    return choice;
                }
                if (hint == HintMsg.LinkMaterial)
                    return MasquerenaMaterial(cards);
            }
            return null;
        }

        private ClientCard ActivationChoice(ClientCard chain, IList<ClientCard> cards, int hint)
        {
            if (chain.IsCode(CardId.WindwitchWinterBell) && hint == HintMsg.Target)
                return cards.OrderByDescending(c => c.Level).First();
            if (chain.IsCode(CardId.OddEyesWingDragon, CardId.ClearWingFastDragon) && hint == HintMsg.Disable)
                return cards.OrderByDescending(c => Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                    && link.RelatedCard == c)).ThenByDescending(c => c.IsFloodgate())
                    .ThenByDescending(c => c.Attack).First();
            if (chain.IsCode(CardId.PharaohsServant) && hint == HintMsg.Confirm)
                return Prefer(cards, CardId.GazeOfTimaeus, CardId.SoulServant);
            if (chain.IsCode(CardId.RedEyesDarkDragoon, CardId.PharaohsServant) && hint == HintMsg.Discard)
                return DiscardCost(cards);
            if (chain.IsCode(CardId.GazeOfTimaeus) && hint == HintMsg.ToDeck && _battleGaze &&
                Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStart && cards.Contains(_directServant))
                return _directServant;
            if (chain.IsCode(CardId.GazeOfTimaeus) && hint == HintMsg.ToDeck)
            {
                bool locked = ValleyActive();
                return cards.OrderBy(c => locked && c.Location == CardLocation.Grave)
                    .ThenByDescending(c => Util.IsChainTarget(c))
                    .ThenByDescending(c => c.Location == CardLocation.Grave)
                    .ThenByDescending(c => c.IsCode(CardId.DarkMagicianOfDestruction))
                    .ThenByDescending(c => c.IsCode(CardId.DarkMagician)).FirstOrDefault();
            }
            if (chain.IsCode(CardId.LittleKnight, CardId.DarkMagicalCircle) && hint == HintMsg.Remove)
            {
                // S:P asks first for an ally, then for a different monster.
                var enemies = cards.Where(c => c.Controller == 1 &&
                    (chain.Id != CardId.LittleKnight || MonsterEffectReaches(chain, c)));
                return enemies.OrderByDescending(c => c.IsOnField())
                    .ThenByDescending(c => c.IsFaceup() && c.IsFloodgate()).ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault()
                    ?? cards.Where(c => c.Controller == 0).OrderByDescending(c => Util.IsChainTarget(c))
                        .ThenByDescending(c => c.IsCode(CardId.LittleKnight)).FirstOrDefault();
            }
            return null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
            if (_variant && cards.Count > 0)
            {
                // Revealing the added card reshuffles the hand. The same
                // hand slot can now carry Rod instead of Illusion of Chaos.
                if (resolving != null && resolving.ActivatePlayer == 0 && resolving.IsActivateCode(CardId.IllusionOfChaos) &&
                    hint == HintMsg.ToDeck && min <= 1 && max == 1)
                {
                    int cost = resolving.RelatedCard == _source && _azCost != 0 ? _azCost : CardId.IllusionOfChaos;
                    ClientCard put = Prefer(cards, cost, CardId.IllusionOfChaos);
                    if (put != null)
                        return new[] { put };
                }
                ClientCard source = resolving != null ? resolving.RelatedCard : Duel.GetCurrentChainCard();
                IList<ClientCard> selected = AzaminaChoice(source, cards, min, max, hint);
                if (selected != null)
                    return selected;
            }
            if (pendingMasquerena != null && resolving == null)
            {
                if (Duel.CurrentChain.Count == 0 && Duel.Player == 1 && hint == HintMsg.LinkMaterial
                    && min <= 1 && max == 1 && cards.Count > 0 && Bot.GetFaceupMonsters().Contains(pendingMasquerena))
                    return new[] { MasquerenaMaterial(cards) };
                pendingMasquerena = null;
            }
            if (resolving != null && resolving.ActivatePlayer == 0 && resolving.IsActivateCode(CardId.LllusionMagic)
                && hint == HintMsg.AddToHand && min == 1 && cards.Count > 0)
                return cards.Distinct().OrderByDescending(c => c.IsCode(CardId.DarkMagician))
                    .ThenByDescending(c => c.Location == CardLocation.Deck).Take(max).ToList();
            if (min <= 1 && max == 1 && cards.Count > 0)
            {
                ClientCard chain = Duel.GetCurrentChainCard();
                ClientCard choice = null;
                if (resolving != null)
                    choice = ResolveMagicianCard(resolving, cards, hint);
                else if (chain != null && chain.Controller == 0)
                    choice = ActivationChoice(chain, cards, hint);
                if (choice != null)
                    return new[] { choice };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ClientCard chain = Duel.GetCurrentChainCard();
            if (_variant && chain != null && chain.Controller == 0 && chain.Id == CardId.MagiciansSouls &&
                options.Contains(Util.GetStringId(CardId.MagiciansSouls, 0)))
                return options.IndexOf(Util.GetStringId(CardId.MagiciansSouls, 0));
            if (chain != null && chain.Controller == 0 && chain.IsCode(CardId.EternalSoul))
            {
                int summon = options.IndexOf(Util.GetStringId(CardId.EternalSoul, 1));
                int search = options.IndexOf(Util.GetStringId(CardId.EternalSoul, 2));
                if (search >= 0 && ValleyActive() && !Bot.HasInHand(CardId.DarkMagician))
                    return search;
                if (summon >= 0)
                    return summon;
                if (search >= 0)
                    return search;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.WindwitchIceBell) &&
                desc == Util.GetStringId(CardId.WindwitchIceBell, 1) &&
                (_source == link.RelatedCard && _pick == 0 ||
                Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true) ||
                Bot.DeckTrackingActive && !Bot.HasInDeck(CardId.WindwitchGlassBell, CardId.WindwitchSnowBell) &&
                Bot.HasInHand(CardId.WindwitchGlassBell) && Bot.HasInHand(CardId.WindwitchSnowBell)))
                return false;
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.DarkMagicalCircle)
                && desc == Util.GetStringId(CardId.DarkMagicalCircle, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (link != null && link.IsActivateCode(CardId.DarkMagicalCurtain))
            {
                if (desc == Util.GetStringId(CardId.DarkMagicalCurtain, 1))
                    return true;
                if (desc == Util.GetStringId(CardId.DarkMagicalCurtain, 2))
                    return DefaultCheckWhetherBotCanSearch();
            }
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.PharaohsServant)
                && desc == Util.GetStringId(CardId.PharaohsServant, 2))
                return Bot.GetSpellCountWithoutField() < 5;
            return base.OnSelectYesNo(desc);
        }


        private void EternalSoulSelect()
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            /*
            if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
            {
                int MekkKnightZone = 0;
                int BotZone = 0;
                for (int i = 0; i <= 6; i++)
                {
                    if (Enemy.MonsterZone[i] != null && Enemy.MonsterZone[i].IsCode(CardId.MekkKnightMorningStar))
                    {
                        MekkKnightZone = i;
                        break;
                    }
                }
                if (Bot.MonsterZone[GetReverseColumnMainZone(MekkKnightZone)] == null)
                {
                    BotZone = GetReverseColumnMainZone(MekkKnightZone);
                    AI.SelectPlace(ReverseZoneTo16bit(BotZone));
                }
                else
                {
                    for (int i = 0; i <= 6; i++)
                    {
                        if (!NoJackKnightColumn(i))
                        {
                            if (Bot.MonsterZone[GetReverseColumnMainZone(i)] == null)
                            {
                                AI.SelectPlace(ReverseZoneTo16bit(GetReverseColumnMainZone(i)));
                                break;
                            }
                        }
                    }
                }                
                Logger.DebugWriteLine("******************MekkKnightMorningStar");
            }
            else
            {
                for (int i = 0; i <= 6; i++)
                {
                    if (!NoJackKnightColumn(i))
                    {
                        if (Bot.MonsterZone[GetReverseColumnMainZone(i)] == null)
                        {
                            AI.SelectPlace(ReverseZoneTo16bit(GetReverseColumnMainZone(i)));
                            break;
                        } 
                    }
                }
            }
            */
        }
        bool Secret_used = false;
        bool plan_A = false;
        bool plan_C = false;
        bool maxxc_used = false;
        bool lockbird_used = false;
        bool WindwitchGlassBelleff_used = false;
        bool Spellbook_summon = false;
        bool Rod_summon = false;
        bool GlassBell_summon = false;
        bool soul_used = false;
        bool big_attack = false;
        bool big_attack_used = false;
        bool CrystalWingSynchroDragon_used = false;
        public override void OnNewPhase()
        {
            RetireForecast();
            pendingMasquerena = null;
            //Util.UpdateLinkedZone();
            //Logger.DebugWriteLine("Zones.CheckLinkedPointZones= " + Zones.CheckLinkedPointZones);
            //Logger.DebugWriteLine("Zones.CheckMutualEnemyZoneCount= " + Zones.CheckMutualEnemyZoneCount);
            plan_C = false;
            foreach (ClientCard dangerous in Enemy.GetFaceupMonsters())
            {
                if (dangerous != null && dangerous.IsShouldNotBeTarget() && dangerous.Attack > 2500 &&
                    !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
                {
                    plan_C = true;
                    Logger.DebugWriteLine("*********dangerous = " + dangerous.Id);
                }
            }
            if (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
              Bot.HasInHand(CardId.MagiciansRod) &&
              Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (Bot.HasInHand(CardId.SpellbookOfKnowledge) ||
                    Bot.HasInHand(CardId.WonderWand))
                    Rod_summon = true;
                else
                    Spellbook_summon = true;
            }
            else if
                 (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
                 Bot.HasInHand(CardId.MagiciansRod))
            {
                if (Bot.HasInSpellZone(CardId.EternalSoul) &&
                    !(Bot.HasInHand(CardId.DarkMagician) || Bot.HasInHand(CardId.DarkMagician)))
                    Rod_summon = true;
                else if (Bot.HasInHand(CardId.SpellbookOfKnowledge) ||
                    Bot.HasInHand(CardId.WonderWand))
                    Rod_summon = true;
                else
                    Spellbook_summon = true;
            }
            else if
                  (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
                 Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (plan_A)
                    Rod_summon = true;
                else
                    GlassBell_summon = true;
            }
            else if
                  (Bot.HasInHand(CardId.MagiciansRod) &&
                 Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (plan_A)
                    Rod_summon = true;
                else
                    GlassBell_summon = true;
            }
            else
            {
                Spellbook_summon = true;
                Rod_summon = true;
                GlassBell_summon = true;
            }
            base.OnNewPhase();
        }
        public override void OnNewTurn()
        {
            pendingMasquerena = null;
            RetireForecast();
            if (_lastTurn == 0 || Duel.Turn <= _lastTurn)
            {
                _ready = ValidateMagicianList();
                Logger.DebugWriteLine("DarkMagician: validated main and extra " + _ready + ", Azamina " + _variant);
                _expires.Clear();
                _peaceThrough = 0;
                _knownTop = 0;
            }
            _lastTurn = Duel.Turn;
            _azUsed.Clear();
            _witchRoute = _quartetLock = _zealantisReset = _talkerReturned = false;
            _directServant = null;
            _noDirectAttack = _battleGaze = false;
            _summons = _specials = _stackChoice = 0;
            _spell = _windExtra = _windOnly = _darkExtra = _destruction = _servant = _gaze = _circleUsed = false;
            normalSummonAttempted = false;
            curtainActivated = false;
            curtainOpened = false;
            soulStacked = false;
            soulDrawAttempted = false;
            spentDragoons.Clear();
            CrystalWingSynchroDragon_used = false;
            Secret_used = false;
            maxxc_used = false;
            lockbird_used = false;
            WindwitchGlassBelleff_used = false;
            Spellbook_summon = false;
            Rod_summon = false;
            GlassBell_summon = false;
            big_attack = false;
            big_attack_used = false;
            soul_used = false;
            base.OnNewTurn();
        }
        public int GetTotalATK(IList<ClientCard> list)
        {

            int atk = 0;
            foreach (ClientCard c in list)
            {
                if (c == null) continue;
                atk += c.Attack;
            }
            return atk;
        }

        private bool WindwitchIceBelleff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return true; // Damage trigger has no summon or search prompt.
            if (Card.Location == CardLocation.Hand && Enemy.LifePoints <= 500 && _peaceThrough < Duel.Turn && !_darkExtra && !_windExtra &&
                Bot.GetMonsterCount() == 0 && (_specials == 0 || !Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true)))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            if (Card.Location == CardLocation.Hand && Bot.DeckTrackingActive &&
                !Bot.HasInDeck(CardId.WindwitchGlassBell, CardId.WindwitchSnowBell))
            {
                if (normalSummonAttempted || _windExtra || _darkExtra || Bot.GetMonsterCount() != 0 ||
                    !Bot.HasInHand(CardId.WindwitchGlassBell) || !Bot.HasInHand(CardId.WindwitchSnowBell) ||
                    !Bot.HasInExtra(CardId.WindwitchWinterBell) || !Bot.HasInExtra(CardId.CrystalWingSynchroDragon) ||
                    Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true) ||
                    enemyResolvedEffectIdList.Any(id => id == CardId.MaxxC || id == _CardId.MulcharmyPurulia ||
                        id == _CardId.MulcharmyFuwalos))
                    return false;
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            if (Card.Location != CardLocation.Hand || lockbird_used || maxxc_used || WindwitchGlassBelleff_used
                || Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true))
                return false;
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }

        private bool WindwitchGlassBelleff()
        {
            return DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIsNegated(Card);
        }

        private bool WindwitchSnowBellsp()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (maxxc_used) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            return false;
        }

        private bool WindwitchWinterBellsp()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (maxxc_used) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                 Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
                 Bot.HasInMonstersZone(CardId.WindwitchSnowBell))
            {
                //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
                AI.SelectMaterials(new[] { CardId.WindwitchIceBell, CardId.WindwitchGlassBell });
                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }

            return false;
        }

        private bool WindwitchWinterBelleff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                return true;
            return !maxxc_used && Bot.Hand.Any(c => c.IsCode(CardId.DarkMagician, CardId.PharaohsServant,
                CardId.ApprenticeLllusionMagician, CardId.WindwitchGlassBell));
        }

        private bool ClearWingFastDragonsp()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            {

                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }

            return false;
        }

        private bool ClearWingFastDragoneff()
        {
            if (ActivateDescription == Util.GetStringId(CardId.ClearWingFastDragon, 2))
                return Bot.GetSpellCountWithoutField() < 4;
            if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            return Duel.LastChainPlayer == 1 || Duel.Player == 0 || Enemy.BattlingMonster != null
                || Duel.Phase == DuelPhase.BattleStart || Util.IsChainTarget(Card);
        }

        private bool CrystalWingSynchroDragonsp()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell) && Bot.HasInMonstersZone(CardId.WindwitchWinterBell))
            {
                //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
                AI.SelectMaterials(new[] { CardId.WindwitchSnowBell, CardId.WindwitchWinterBell });
                plan_A = true;
                return true;
            }
            return false;
        }

        /* private bool GrinderGolemeff()
         {

             if (plan_A) return false;
             AI.SelectPosition(CardPosition.FaceUpDefence);
             if (Bot.GetMonstersExtraZoneCount() == 0)
                 return true;
             if (Bot.HasInMonstersZone(CardId.AkashicMagician) ||
                 Bot.HasInMonstersZone(CardId.SecurityDragon))
                 return true;
             return false;
         }*/

        /*  private bool Linkuribohsp()
          {
              if (Bot.HasInMonstersZone(CardId.GrinderGolem + 1))
              {
                  AI.SelectCard(CardId.GrinderGolem + 1);
                  return true;
              }
              return false;
          }

          private bool LinkSpidersp()
          {
              if(Bot.HasInMonstersZone(CardId.GrinderGolem+1))
              {
                  AI.SelectCard(CardId.GrinderGolem + 1);
                  return true;
              }
              return false;
          }*/

        private bool ChooseRankSevenMaterials()
        {
            var pair = Bot.GetFaceupMonsters().Where(c => c.Level == 7
                && !(c.IsCode(CardId.PharaohsServant) && Bot.HasInSpellZone(CardId.GazeOfTimaeus)))
                .OrderByDescending(c => c.IsCode(CardId.DarkMagician)).ThenBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool OddEyesAbsoluteDragonsp()
        {
            return plan_C && ChooseRankSevenMaterials();
        }

        private bool OddEyesAbsoluteDragoneff()
        {
            if (Card.Location == CardLocation.MonsterZone)
                return Duel.Player == 1 && !DefaultCheckWhetherCardIsNegated(Card);
            if (Card.Location != CardLocation.Grave || !Bot.HasInExtra(CardId.OddEyesWingDragon))
                return false;
            AI.SelectCard(CardId.OddEyesWingDragon);
            return true;
        }

        private bool OddEyesWingEffect()
        {
            if (ActivateDescription == Util.GetStringId(CardId.OddEyesWingDragon, 3))
                return true;
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.SpellZone)
                return Bot.BattlingMonster != null && Enemy.BattlingMonster != null;
            return Card.Location == CardLocation.MonsterZone && Enemy.GetFaceupMonsters().Count > 0;
        }

        private bool SetStrike()
        {
            // A second set copy can strand both the negate and its discard.
            return Bot.Hand.Count > 1 || !Bot.HasInSpellZone(CardId.SolemnStrike) ||
                !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.RedEyesDarkDragoon) && !c.IsDisabled() &&
                    !spentDragoons.Contains(c));
        }

        private bool SolemnStrikeeff()
        {
            if (Bot.LifePoints <= 1500 || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 1;
            return Duel.LastSummonPlayer == 1 && !DefaultOnlyHorusSpSummoning();
        }

        private bool ChainEnemy()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Util.GetLastChainCard() != null &&
                Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
                return false;
            return Duel.LastChainPlayer == 1;
        }

        private bool CrystalWingSynchroDragoneff()
        {
            if (Duel.LastChainPlayer == 1)
            {
                CrystalWingSynchroDragon_used = true;
                return true;
            }
            return false;
        }

        private bool MaxxCeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            return Duel.Player == 1;
        }
        /*
        private bool Scapegoatset()
        {
            if (Bot.HasInSpellZone(CardId.Scapegoat)) return false;
            return (Bot.GetMonsterCount() - Bot.GetMonstersExtraZoneCount()) < 2;
        }

        public bool Scapegoateff()
        {
            if (Duel.Player == 0) return false;           
            if (DefaultOnBecomeTarget() && !Enemy.HasInMonstersZone(CardId.UltimateConductorTytanno))
            {
                Logger.DebugWriteLine("*************************sheepeff");
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon)) return false;     
            if(Duel.Phase == DuelPhase.End)
            {
                Logger.DebugWriteLine("*************************sheepeff");
                return true;
            }
            if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            {
                
                int total_atk = 0;
                List<ClientCard> enemy_monster = Enemy.GetMonsters();
                foreach (ClientCard m in enemy_monster)
                {
                    if (m.IsAttack() && !m.Attacked) total_atk += m.Attack;
                }
                if (total_atk >= Bot.LifePoints && !Enemy.HasInMonstersZone(CardId.UltimateConductorTytanno)) return true;
            }
            return false;
        }
        
        private bool Hidarumasp()
        {
            if (!Bot.HasInMonstersZone(CardId.Scapegoat + 1)) return false;
            if(Bot.MonsterZone[5]==null)
            {
                AI.SelectCard(new[] { CardId.Scapegoat + 1, CardId.Scapegoat + 1 });               
                return true;
            }
            if (Bot.MonsterZone[6] == null)
            {
                AI.SelectCard(new[] { CardId.Scapegoat + 1, CardId.Scapegoat + 1 });                
                return true;
            }
            return false;

        }

        private bool Linkuribohsp()
        {
            foreach (ClientCard c in Bot.GetMonsters())
            {
                if (!c.IsCode(CardId.WindwitchSnowBell) && c.Level == 1 && !c.IsCode(CardId.LinkSpider) && !c.IsCode(CardId.Linkuriboh))
                {
                    AI.SelectCard(c);
                    return true;
                }
            }
            return false;
        }


        private bool Linkuriboheff()
        {
            if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard().IsCode(CardId.Linkuriboh)) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell)) return false;
            return true;
        }
        private bool BorreloadDragonsp()
        {
            if(Bot.HasInMonstersZone(CardId.Hidaruma)&&
                Bot.HasInMonstersZone(CardId.Linkuriboh))
            {
                AI.SelectCard(new[] { CardId.Hidaruma, CardId.Linkuriboh, CardId.LinkSpider ,CardId.Linkuriboh});
                return true;
            }
            
            return false;
        }

       
        private bool BorreloadDragoneff()
        {
            if (ActivateDescription == -1)
            {
                ClientCard enemy_monster = Enemy.BattlingMonster;
                if (enemy_monster != null && enemy_monster.HasPosition(CardPosition.Attack))
                {
                    return enemy_monster.Attack > 2000;
                }
                return true;
            };
            ClientCard BestEnemy = Util.GetBestEnemyMonster(true,true);            
            if (BestEnemy == null || BestEnemy.HasPosition(CardPosition.FaceDown)) return false;
            AI.SelectCard(BestEnemy);
            return true;  
        }*/
        private bool EternalSoulset()
        {
            if (Bot.GetHandCount() > 6) return true;
            if (!Bot.HasInSpellZone(CardId.EternalSoul))
                return true;
            return false;
        }

        private bool EternalSouleff()
        {
            bool locked = ValleyActive();
            List<ClientCard> magician = Bot.Graveyard.Where(c => !locked && c.CurrentCode == CardId.DarkMagician && c.IsCanRevive()).ToList();
            bool hasMagician = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.CurrentCode == CardId.DarkMagician);
            if (Util.IsChainTarget(Card) && Bot.GetMonsterCount() == 0)
            {
                AI.SelectYesNo(false);
                return true;
            }
            if (Util.ChainCountPlayer(0) > 0) return false;

            if (Card.IsFacedown() && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                && link.IsActivateCode(CardId.HarpiesFeatherDuster)))
                return false;

            if (Card.IsFacedown() && Duel.ChainTargets.Any(target => target.Controller == 0
                && target.Location == CardLocation.MonsterZone && target.IsFaceup() && target.CurrentCode == CardId.DarkMagician))
            {
                AI.SelectYesNo(false);
                return true;
            }

            if (Card.IsFacedown() && hasMagician && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                && link.IsActivateCode(CardId.DarkHole)))
            {
                AI.SelectYesNo(false);
                return true;
            }
            if (magician.Any(c => c.IsCode(CardId.DarkMagicianTheDragonKnight)) &&
                !Bot.HasInMonstersZone(CardId.DarkMagicianTheDragonKnight) && !plan_C)
            {
                EternalSoulSelect();
                return true;
            }
            if (Duel.Player == 1 && !_circleUsed && Bot.HasInSpellZone(CardId.DarkMagicalCircle, true, true)
                && (magician.Count > 0 || Bot.HasInHand(CardId.DarkMagician)) && Util.GetBestEnemyCard(false, true) != null)
            {
                soul_used = true;
                EternalSoulSelect();
                return true;
            }
            // Use this turn's search before the next turn's summon. With a
            // live revival, keep the choice available for the defensive body.
            bool searchAttack = magician.Count == 0 && !Bot.HasInHand(CardId.DarkMagician)
                && Enemy.GetSpellCount() > 0 && Bot.HasInDeck(CardId.DarkMagicAttack)
                && DefaultCheckWhetherBotCanSearch();
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.End && searchAttack)
                return true;
            // Navigation can already have supplied the defender. Exposing Soul
            // now risks losing the whole board to a single removal next turn.
            if (Duel.Player == 1 && hasMagician && (Duel.Phase == DuelPhase.End ||
                Duel.Phase == DuelPhase.BattleStart && Enemy.GetMonsters().All(c => !c.IsFaceup() || !c.IsAttack() ||
                    Bot.GetFaceupMonsters().Any(m => m.CurrentCode == CardId.DarkMagician && m.GetDefensePower() > c.Attack))))
                return false;
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Enemy.GetMonsterCount() > 0)
            {
                if (Card.IsFacedown() && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika))
                {
                    AI.SelectYesNo(false);
                    return true;
                }
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
            }
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1)
            {
                if (hasMagician && searchAttack)
                    return true;
                if (Bot.HasInHand(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle))
                    return false;
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
            }
            if (Duel.Phase == DuelPhase.End)
            {
                if (Card.IsFacedown() && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika))
                {
                    AI.SelectYesNo(false);
                    return true;
                }
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                return false;
            }
            return false;
        }

        private bool MagicianNavigationset()
        {
            if (Bot.Hand.Count == 2 && Bot.HasInHand(CardId.ApprenticeLllusionMagician) && Bot.DeckTrackingActive &&
                Duel.MainPhase != null && OpenMainPhase() && ApprenticeFollowup(Capture(), Duel.MainPhase) == CardId.MagicianNavigation)
                return false;
            if (Bot.GetHandCount() > 6) return true;
            if (Bot.HasInSpellZone(CardId.LllusionMagic)) return true;
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
                return true;
            return false;
        }

        private bool MagicianNavigationeff()
        {
            if (Card.Location == CardLocation.Grave)
            {
                ClientCard spell = Duel.GetCurrentChainCard();
                if (spell == null || Duel.LastChainPlayer != 1 || !Enemy.GetSpells().Contains(spell))
                    return false;
                AI.SelectCard(spell);
                return true;
            }
            if (Card.Location != CardLocation.SpellZone || !UniqueFaceupSpell())
                return false;
            bool threatened = Util.IsChainTarget(Card) || (DefaultOnBecomeTarget()
                && !Bot.HasInSpellZone(CardId.EternalSoul, faceUp: true));
            bool banish = !_circleUsed && Bot.HasInSpellZone(CardId.DarkMagicalCircle, true, true)
                && Util.GetBestEnemyCard(false, true) != null;
            bool deploy = Duel.Player == 0 || (Enemy.GetFieldCount() > 0
                && (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End));
            if (!threatened && !banish && !(deploy && !maxxc_used))
                return false;
            AI.SelectPlace(Zones.z0 | Zones.z4);
            return true;
        }

        private bool DarkMagicalCircleeff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return Bot.LifePoints <= 4000 || UniqueFaceupSpell();
            return !DefaultCheckWhetherCardIsNegated(Card) && Enemy.GetFieldCount() != 0;
        }

        private bool LllusionMagicset()
        {
            // With Servant reserved for Gaze and no spare tribute, keep
            // the second discard for the next Dragoon.
            if (Bot.Hand.Count == 2 && Bot.GetMonsterCount() == 2 && Bot.HasInExtra(CardId.RedEyesDarkDragoon) &&
                Bot.GetSpells().Any(c => c.IsCode(CardId.GazeOfTimaeus) && c.IsFacedown()) &&
                Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.PharaohsServant) && c.CurrentCode == CardId.DarkMagician) &&
                Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.RedEyesDarkDragoon) && !c.IsDisabled() &&
                    !spentDragoons.Contains(c)))
                return false;
            if (Bot.GetMonsterCount() >= 1 &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon)) &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.ClearWingFastDragon)) &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika)))
                return true;
            return false;
        }
        private bool LllusionMagiceff()
        {
            if (lockbird_used || Duel.LastChainPlayer == 0)
                return false;
            bool recovery = !Bot.HasInHand(CardId.DarkMagician)
                && (Bot.HasInSpellZone(CardId.MagicianNavigation)
                    || (!soul_used && Bot.HasInSpellZone(CardId.EternalSoul)));
            // Keep Servant for Gaze and Dragoon for its negate. Cash in a targeted
            // Rod in response to Veiler or Impermanence so the search can resolve.
            var costs = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.MagiciansRod,
                CardId.SpellbookMagicianOfProphecy, CardId.WindwitchGlassBell, CardId.WindwitchIceBell,
                CardId.WindwitchSnowBell, CardId.ApprenticeLllusionMagician, CardId.VentriloauistsClaraAndLucika))
                .Where(c => Util.IsChainTarget(c) || (recovery && (Duel.Player == 1 || OpenMainPhase())))
                .OrderByDescending(c => Util.IsChainTarget(c)).ThenBy(c => c.Attack).ToList();
            if (costs.Count == 0)
                return false;
            AI.SelectCard(costs);
            return true;
        }

        private bool SpellbookMagicianOfProphecyeff()
        {
            Logger.DebugWriteLine("*********Secret_used= " + Secret_used);
            if (Secret_used)
                AI.SelectCard(CardId.SpellbookOfKnowledge);
            else
                AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
            return true;
        }

        private bool TheEyeOfTimaeuseff()
        {
            //AI.SelectPlace(Zones.z2, 2);
            return true;
        }

        private bool UpstartGoblineff()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            //AI.SelectPlace(Zones.z2, 2);
            return true;
        }
        private bool SpellbookOfSecreteff()
        {
            if (lockbird_used) return false;
            //AI.SelectPlace(Zones.z2, 2);
            Secret_used = true;
            if (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy))
                AI.SelectCard(CardId.SpellbookOfKnowledge);
            else
                AI.SelectCard(CardId.SpellbookMagicianOfProphecy);
            return true;
        }

        private bool SpellbookOfKnowledgeeff()
        {
            int count = 0;
            foreach (ClientCard check in Bot.GetMonsters())
            {
                if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                    count++;
            }
            Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
            if (lockbird_used) return false;
            if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
                return false;
            //AI.SelectPlace(Zones.z2, 2);
            if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
                Bot.HasInMonstersZone(CardId.MagiciansRod) ||
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
                Bot.HasInMonstersZone(CardId.WindwitchIceBell))
            {
                AI.SelectCard(CardId.SpellbookMagicianOfProphecy, CardId.MagiciansRod, CardId.WindwitchGlassBell);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.ApprenticeLllusionMagician);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                    Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.DarkMagician);
                return true;
            }
            return false;
        }

        private bool WonderWandeff()
        {
            if (lockbird_used) return false;
            int count = 0;
            foreach (ClientCard check in Bot.GetMonsters())
            {
                if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                    count++;
            }
            Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
            if (Card.Location == CardLocation.Hand)
            {
                if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
                    return false;
                //AI.SelectPlace(Zones.z2, 2);
                if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
                Bot.HasInMonstersZone(CardId.MagiciansRod) ||
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
                Bot.HasInMonstersZone(CardId.WindwitchIceBell))
                {
                    AI.SelectCard(
                        CardId.SpellbookMagicianOfProphecy,
                        CardId.MagiciansRod,
                        CardId.WindwitchGlassBell,
                        CardId.WindwitchIceBell
                        );
                    return UniqueFaceupSpell();
                }

                if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                    Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.DarkMagician);
                    return UniqueFaceupSpell();
                }
                if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.ApprenticeLllusionMagician);
                    return UniqueFaceupSpell();
                }
                if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetHandCount() <= 3 && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.ApprenticeLllusionMagician);
                    return UniqueFaceupSpell();
                }
            }
            else
            {
                if (Duel.Turn != 1)
                {
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                    Util.GetBestEnemyMonster(true, true) == null)
                        return false;
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                        Util.GetBestEnemyMonster().IsFacedown())
                        return true;
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                        Util.GetBestBotMonster(true) != null &&
                        Util.GetBestBotMonster(true).Attack > Util.GetBestEnemyMonster(true).Attack)
                        return false;
                }
                return true;
            }
            return false;
        }

        private bool ApprenticeLllusionMagiciansp()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (Bot.GetHandCount() < 2 || (Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon) && Bot.GetHandCount() <= 2))
                return false;
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
            {
                if (Bot.HasInDeck(CardId.DarkMagician))
                {
                    AI.SelectCard(CardId.DarkMagician);
                    AI.SelectPosition(CardPosition.FaceUpAttack);
                    return true;
                }
                return false;
            }
            if ((Bot.HasInHand(CardId.SpellbookOfSecrets) ||
                  Bot.HasInHand(CardId.DarkMagicAttack)))
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(CardId.SpellbookOfSecrets, CardId.DarkMagicAttack);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician))
                return false;
            int count = 0;
            foreach (ClientCard check in Bot.Hand)
            {
                if (check.IsCode(CardId.WonderWand))
                    count++;
            }
            if (count >= 2)
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(CardId.WonderWand);
                return true;
            }
            if(!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
                Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)&&
                !Bot.HasInHand(CardId.DarkMagician) && Bot.GetHandCount()>2&&
                Bot.GetMonsterCount()==0)
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(DiscardCost(Bot.Hand.Where(c => c != Card).ToList()));
                return true;
            }
            if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician))
            {
                if (Bot.HasInHandOrInSpellZone(CardId.LllusionMagic) && Bot.GetMonsterCount() >= 1)
                    return false;
                AI.SelectPosition(CardPosition.FaceUpAttack);
                int Navigation_count = 0;
                foreach (ClientCard Navigation in Bot.Hand)
                {
                    if (Navigation.IsCode(CardId.MagicianNavigation))
                        Navigation_count++;
                }
                if (Navigation_count >= 2)
                {
                    AI.SelectCard(CardId.MagicianNavigation);
                    return true;
                }
                AI.SelectCard(DiscardCost(Bot.Hand.Where(c => c != Card).ToList()));
                return true;
            }
            return false;
        }
        private bool ApprenticeLllusionMagicianeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card) || Util.ChainContainsCard(CardId.ApprenticeLllusionMagician))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.ApprenticeLllusionMagician, 0)
                || (Duel.Phase != DuelPhase.DamageCal && ActivateDescription != Util.GetStringId(CardId.ApprenticeLllusionMagician, 1)))
                return DefaultCheckWhetherBotCanSearch();
            if (Bot.BattlingMonster == null || Enemy.BattlingMonster == null)
                return false;
            int own = Bot.BattlingMonster.GetDefensePower();
            int enemy = Enemy.BattlingMonster.GetDefensePower();
            return (own <= enemy && own + 2000 >= enemy)
                || (Duel.Player == 0 && Enemy.BattlingMonster.IsAttack() && own - enemy + 2000 >= Enemy.LifePoints);
        }

        private bool SpellbookMagicianOfProphecysummon()
        {
            //AI.SelectPlace(Zones.z2, 1);
            if (lockbird_used) return false;
            if (Spellbook_summon)
            {
                if (Secret_used)
                    AI.SelectCard(CardId.SpellbookOfKnowledge);
                else
                    AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
                return true;
            }
            return false;
        }
        private bool MagiciansRodsummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!DefaultCheckWhetherBotCanSearch())
                return Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus) && CanUseMagician();
            return Rod_summon || Bot.HasInDeck(CardId.DarkMagicalCurtain)
                || Bot.HasInDeck(CardId.SoulServant) || !Bot.HasInHand(CardId.SpellbookMagicianOfProphecy);
        }

        private bool DarkMagicAttackeff()
        {
            //AI.SelectPlace(Zones.z1, 2);
            return Enemy.GetSpellCount() > 0;
        }
        private bool DarkMagicInheritanceeff()
        {
            if (lockbird_used) return false;
            IList<ClientCard> grave = Bot.Graveyard;
            IList<ClientCard> spell = new List<ClientCard>();
            int count = 0;
            foreach (ClientCard check in grave)
            {
                if (Card.HasType(CardType.Spell))
                {
                    spell.Add(check);
                    count++;
                }
            }
            if (count >= 2)
            {
                //AI.SelectPlace(Zones.z2, 2);
                AI.SelectCard(spell);
                if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                    if (Bot.GetCardCountInDeck(CardId.DarkMagician) >= 2 && !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
                    {
                        AI.SelectNextCard(CardId.LllusionMagic);
                        return true;
                    }

                if (Bot.HasInHand(CardId.ApprenticeLllusionMagician) &&
                  (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || !Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)))
                {
                    AI.SelectNextCard(CardId.MagicianNavigation);
                    return true;
                }
                if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician) &&
                    !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
                {
                    AI.SelectNextCard(CardId.LllusionMagic);
                    return true;
                }

                if (Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation) &&
                    !Bot.HasInHand(CardId.DarkMagician) &&
                    !Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
                    Bot.HasInDeck(CardId.LllusionMagic))
                {
                    AI.SelectNextCard(CardId.LllusionMagic);
                    return true;
                }

                if ((Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)) &&
                    !Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                {
                    AI.SelectNextCard(CardId.DarkMagicalCircle);
                    return true;
                }
                if (Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                {
                    if (Bot.HasInGraveyard(CardId.MagicianNavigation))
                    {
                        AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                    }
                    else
                        AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                    return true;
                }
                if (Bot.HasInGraveyard(CardId.MagicianNavigation))
                {
                    AI.SelectNextCard(CardId.EternalSoul, CardId.DarkMagicalCircle, CardId.MagicianNavigation);
                }
                else
                    AI.SelectNextCard(CardId.MagicianNavigation, CardId.DarkMagicalCircle, CardId.EternalSoul);
                return true;
            }
            return false;
        }
        private bool MagiciansRodeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch();

            // Do not trade the second Gaze target or Dragoon for next turn's Rod.
            if (Card.Location != CardLocation.Grave || Bot.HasInHand(CardId.MagiciansRod) || ValleyActive())
                return false;
            var costs = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.VentriloauistsClaraAndLucika,
                CardId.SpellbookMagicianOfProphecy, CardId.WindwitchGlassBell, CardId.WindwitchIceBell,
                CardId.MagiciansRod, CardId.ApprenticeWitchling)).OrderBy(c => c.Attack).ToList();
            if (costs.Count == 0 || (Bot.GetMonsterCount() == 1 && Duel.Phase != DuelPhase.End))
                return false;
            AI.SelectCard(costs);
            return true;
        }

        private bool WindwitchGlassBellsummonfirst()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (!normalSummonAttempted && Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                (Bot.HasInMonstersZone(CardId.WindwitchSnowBell) || Bot.HasInHand(CardId.WindwitchSnowBell) &&
                    _windExtra && !Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true)) &&
                !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
                return true;
            return false;
        }
        private bool WindwitchGlassBellsummon()
        {
            bool? planned = Planned();
            if (planned.HasValue)
                return planned.Value;
            if (_window == Duel.MainPhase && _decision != null && _decision.First.Source != 0)
                return false;
            if (!_windExtra && !curtainActivated && Duel.MainPhase != null &&
                Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.DarkMagicalCurtain && Usable(c)))
                return false;
            if (lockbird_used) return false;
            if (!plan_A && (Bot.HasInGraveyard(CardId.WindwitchGlassBell) || Bot.HasInMonstersZone(CardId.WindwitchGlassBell)))
                return false;
            //AI.SelectPlace(Zones.z2, 1);
            if (GlassBell_summon && Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
                return true;
            if (WindwitchGlassBelleff_used) return false;
            if (GlassBell_summon) return true;
            return false;
        }
        private ClientCard BigEyeTarget()
        {
            return Enemy.GetFaceupMonsters().Where(c => MonsterEffectReaches(Card, c) &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .Where(c => c.Attack >= 2500 || c.IsFloodgate())
                .OrderByDescending(c => c.IsFloodgate()).ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool ApprenticeBoost(ClientCard fighter)
        {
            if (!fighter.HasRace(CardRace.SpellCaster) || !fighter.HasAttribute(CardAttribute.Dark))
                return false;
            return Bot.Hand.Concat(Bot.GetFaceupMonsters()).Any(c => c != fighter &&
                c.IsCode(CardId.ApprenticeLllusionMagician) && !DefaultCheckWhetherCardIsNegated(c)
                && !DefaultCheckWhetherBotWillBeBanished(c));
        }

        private bool BigEyesp()
        {
            var target = BigEyeTarget();
            if (target == null || plan_C)
                return false;
            // Big Eye cannot attack after stealing. Preserve both sevens when a
            // payable Apprentice boost beats the threat without spending them.
            if (!target.IsFloodgate() && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase &&
                Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack + (ApprenticeBoost(c) ? 2000 : 0)
                    > target.GetDefensePower()))
                return false;
            return ChooseRankSevenMaterials();
        }

        private bool BigEyeeff()
        {
            ClientCard target = BigEyeTarget();
            if (target == null || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            AI.SelectCard(CardId.DarkMagician);
            AI.SelectNextCard(target);
            return true;
        }

        private bool Dracossacksp()
        {
            return !plan_C && (Util.GetProblematicEnemySpell() != null || Enemy.GetFaceupMonsters()
                .Any(c => c.GetDefensePower() > 2500 && MonsterEffectReaches(Card, c)))
                && !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician) && ChooseRankSevenMaterials();
        }

        private bool Dracossackeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Dracossack, 0))
            {
                AI.SelectCard(CardId.DarkMagician);
                return true;
            }
            if (ActivateDescription != Util.GetStringId(CardId.Dracossack, 1)
                || !Bot.HasInMonstersZone(CardId.Dracossack + 1))
                return false;
            ClientCard target = RemovalTarget(Card);
            if (target != null)
            {
                AI.SelectCard(CardId.Dracossack + 1);
                AI.SelectNextCard(target);
                return true;
            }
            return false;
        }

        private bool ApprenticeWitchlingsp()
        {
            var monsters = Bot.GetFaceupMonsters();
            var rods = monsters.Where(c => c.IsCode(CardId.MagiciansRod)).ToList();
            if (rods.Count >= 2)
            {
                AI.SelectMaterials(rods.Take(2).ToList());
                return true;
            }
            if (rods.Count == 0 || Duel.Phase != DuelPhase.Main2)
                return false;
            var partner = monsters.FirstOrDefault(c => (c.IsCode(CardId.DarkMagician)
                && (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.GetMonsterCount() >= 4))
                || (c.IsCode(CardId.ApprenticeLllusionMagician)
                    && (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation))));
            if (partner == null)
                return false;
            AI.SelectMaterials(new[] { rods[0], partner });
            return true;
        }

        private bool ApprenticeWitchlingeff()
        {
            AI.SelectCard(CardId.MagiciansRod, CardId.DarkMagician, CardId.ApprenticeLllusionMagician);
            return true;
        }
        private bool VentriloauistsClaraAndLucikasp()
        {
            if (Bot.HasInSpellZone(CardId.LllusionMagic)) return false;
            if (Bot.HasInMonstersZone(CardId.MagiciansRod) && !Bot.HasInGraveyard(CardId.MagiciansRod) &&
                (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation)))
            {
                AI.SelectCard(CardId.MagiciansRod);
                return true;
            }
            return false;
        }
        public override void OnChainEnd()
        {
            _source = null;
            _window = null;
            _decision = null;
            _stackChoice = 0;
            // The base executor records resolved interruptions, excluding negated links.
            maxxc_used = enemyResolvedEffectIdList.Contains(CardId.MaxxC);
            lockbird_used = !DefaultCheckWhetherBotCanDraw();
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician)
                && Enemy.GetFaceupMonsters().Any(c => c.IsShouldNotBeTarget() && (c.Attack > 2500 || c.Defense > 2500)))
                plan_C = true;
            base.OnChainEnd();
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            /*
            if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
            {
                attackerzone = -1;
                defenderzone = -1;
                for (int a = 0; a <= 6; a++)
                    for (int b = 0; b <= 6; b++)
                    {
                        if (Bot.MonsterZone[a] != null && Enemy.MonsterZone[b] != null &&
                            SameMonsterColumn(a, b) &&
                            Bot.MonsterZone[a].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                        {
                            attackerzone = a;
                            defenderzone = b;
                        }
                    }
                Logger.DebugWriteLine("**********attack_zone= " + attackerzone + "  defender_zone= " + defenderzone);
                if (!SameMonsterColumn(attackerzone, defenderzone) && IsJackKnightMonster(defenderzone))
                {
                    Logger.DebugWriteLine("**********cant attack ");
                    return false;
                }
            }
            */
            if (Bot.HasInSpellZone(CardId.OddEyesWingDragon))
                big_attack = true;
            if (Duel.Player == 0 && Bot.GetMonsterCount() >= 2 && plan_C)
            {
                Logger.DebugWriteLine("*********dangerous********************* ");
                if (attacker.IsCode(CardId.OddEyesAbsoluteDragon, CardId.OddEyesWingDragon))
                    attacker.RealPower = 9999;
            }
            if (ApprenticeBoost(attacker))
                attacker.RealPower += 2000;
            if (attacker.IsCode(CardId.CrystalWingSynchroDragon))
            {
                if (defender.Level >= 5)
                    attacker.RealPower = 9999;
                if (CrystalWingSynchroDragon_used == false)
                    return true;
            }
            if (!big_attack_used && big_attack)
            {
                attacker.RealPower = 9999;
                big_attack_used = true;
                return true;
            }
            if (attacker.IsCode(CardId.ApprenticeLllusionMagician))
                Logger.DebugWriteLine("@@@@@@@@@@@@@@@@@@@ApprenticeLllusionMagician= " + attacker.RealPower);
            return base.OnPreBattleBetween(attacker, defender);
        }
        /*
        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            for (int i = 0; i < defenders.Count; ++i)
            {
                ClientCard defender = defenders[i];
                if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
                {
                    for (int b = 0; b <= 6; b++)
                    {
                        if (Enemy.MonsterZone[b] != null &&
                            SameMonsterColumn(attackerzone, b) &&
                            Bot.MonsterZone[attackerzone].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                        {
                            defenderzone = b;
                        }
                    }
                    if (defenderzone == -1)
                    {
                        Logger.DebugWriteLine("**********firstattackerzone= " + attackerzone + "  firstTargetzone= " + defenderzone);

                        return null;
                    }
                }
            }
            defenderzone = -1;
            return base.OnSelectAttackTarget(attacker,defenders);
        }
        */
        /*
        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {            
            for (int i = 0; i < attackers.Count; ++i)
            {                
                ClientCard attacker = attackers[i];
                for(int j = 0;j < defenders.Count;++j)
                {
                    ClientCard defender = defenders[j];
                    if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
                    {
                        attackerzone = -1;
                        defenderzone = -1;
                        for(int a = 0;a <= 6;a++)
                            for(int b = 0;b <= 6;b++)
                            {
                                if (Bot.MonsterZone[a] != null && Enemy.MonsterZone[b]!=null &&
                                    SameMonsterColumn(a,b) && 
                                    Bot.MonsterZone[a].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                                {
                                    attackerzone = a;
                                    defenderzone = b;
                                }
                            }
                           
                        if (defenderzone != -1)                            
                            {                                
                                Logger.DebugWriteLine("**********firstattackerzone= " + attackerzone + "  firstdefenderzone= " + defenderzone);
                                return attacker;
                            }                       
                    }
                }                
            }
            return base.OnSelectAttacker(attackers,defenders);
        }
        */
        private bool EmergencySet()
        {
            // Only after better plays have declined. Preserve the hand traps
            // if an unused small monster can absorb the same visible attack.
            if (Duel.Player != 0 || Duel.MainPhase == null || normalSummonAttempted ||
                Bot.GetMonsterCount() != 0 || Bot.LifePoints <= 0)
                return false;
            int attack = IncomingAttack();
            if (attack < Bot.LifePoints)
            {
                // Once all tuners are spent, a spare Ice can block an attack
                // now without sacrificing a future Windwitch opening.
                return attack > 0 && Card.IsCode(CardId.WindwitchIceBell) && Card.Location == CardLocation.Hand &&
                    Duel.MainPhase.MonsterSetableCards.Contains(Card) && Bot.DeckTrackingActive &&
                    !Bot.HasInDeck(CardId.WindwitchGlassBell, CardId.WindwitchSnowBell) &&
                    !Bot.HasInHand(CardId.WindwitchGlassBell) && !Bot.HasInHand(CardId.WindwitchSnowBell);
            }
            return Card == Duel.MainPhase.MonsterSetableCards.Where(c => c.Location == CardLocation.Hand &&
                    c.Controller == 0 && (c.Level > 0 ? c.Level : ((c.Data?.Level ?? 0) & 255)) <= 4 && Bot.Hand.Contains(c))
                .OrderBy(c => c.IsCode(CardId.AshBlossom, CardId.MaxxC))
                .ThenByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)))
                .ThenByDescending(c => c.Defense).FirstOrDefault();
        }

        public bool MonsterRepos()
        {
            if (Bot.HasInMonstersZone(CardId.OddEyesWingDragon) || 
                Bot.HasInSpellZone(CardId.OddEyesWingDragon) || 
                Bot.HasInMonstersZone(CardId.OddEyesAbsoluteDragon))
            {
                if (Card.IsAttack())
                    return false;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) || (Bot.HasInHand(CardId.ApprenticeLllusionMagician)))
            {
                if (Card.IsAttack())
                    return false;
            }
            if (Card.IsFacedown())
                return true;
            return base.DefaultMonsterRepos();
        }

    }
}
