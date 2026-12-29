using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("RaiseMoon", "AI_RaiseMoon")]
    public class RaiseMoonExecutor : DefaultExecutor
    {
        // The optional list requires these two cards outside the Standard database.
        private static class ExpansionCardId
        {
            public const int Twinkling = 101308064; // The Twinkling Lights of Raise Moon
            public const int Showdown = 101308041; // Cielo, the Night Sky of Raise Moon - Showdown!
        }

        public class CardId
        {
            // Monsters
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int Sharna = 74212164; // Sharna, the Blade of Raise Moon
            public const int Kulshe = 10611873; // Kulshe, the Beacon of Raise Moon
            public const int Cielo = 75934716; // Cielo, the Veil of Raise Moon
            public const int Carol = 11333460; // Carol, the Elegance of Raise Moon
            public const int Lapi = 47828069; // Lapi, the Wings of Raise Moon
            public const int Squeeze = 47605577; // Squeeze, the New Moon of Raise Moon
            public const int AshBlossom = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgre = 59438930; // Ghost Ogre & Snow Rabbit
            public const int Veiler = 97268402; // Effect Veiler
            public const int WhitePhantomBeast = 30397786; // Blue-Eyes White Dragon, the White Phantom Beast (Overframe 30397787)

            // Spell Cards
            public const int PotOfDesires = 35261759; // Pot of Desires
            public const int SacredSwordOfSevenStars = 45725480; // Sacred Sword of Seven Stars
            public const int FoolishBurialGoods = 35726888; // Foolish Burial Goods
            public const int Stars = 46983930; // Stars of Raise Moon
            public const int FallenVirtuous = 30271097; // The Fallen & The Virtuous
            public const int City = 72978038; // Raise Moon - The City that Never Sleeps

            // Trap Cards
            public const int BrightLights = 9362643; // The Bright Lights of Raise Moon

            // Extra Deck
            public const int Albion = 87746184; // Albion the Branded Dragon
            public const int Ecclesia = 78397661; // Ecclesia and the Dark Dragon
            public const int Zeus = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int PhotonHowling = 28331069; // Neo Galaxy-Eyes Photon Dragon - Photon Howling (Overframe 28331070)
            public const int FullArmor = 39030163; // Galaxy-Eyes Full Armor Photon Dragon
            public const int Irisfil = 64626565; // Dark Ceruvim Irisfil
            public const int AriseHeart = 48626373; // Kashtira Arise-Heart
            public const int Ptolemy = 6195332; // Exstellarknight Constellar Ptolemy Ω7
            public const int Gradielle = 92015800; // Number 76: Harmonizer Gradielle
            public const int NoMoreBets = 73090586; // Cielo, the Night Sky of Raise Moon - No More Bets!
            public const int Jackpot = 9484285; // Squeeze, the Full Moon of Raise Moon - JACKPOT!

            // Other card references
            public const int Antimatter = 92517928; // Galaxy-Eyes Antimatter Dragon
            public const int OneDayOfPeace = 33782437; // One Day of Peace
            public const int Waboku = 12607053; // Waboku
            public const int Hypernova = 30698243; // Red Hypernova Dragon
            public const int Destorbim = 94641726; // Storm-Bane Dragon Destorbim
            public const int RedDragon = 70902743; // Red Dragon Archfiend
            public const int KingsResonance = 17269895; // King's Resonance
            public const int UltimateFalcon = 86221741; // Raidraptor - Ultimate Falcon
            public const int RisingRebellionFalcon = 71222868; // Raidraptor - Rising Rebellion Falcon
            public const int FullArmorMaster = 54082269; // Blackwing Full Armor Master
            public const int ArrivalCyberse = 11738489; // The Arrival Cyberse @Ignister
            public const int Howitzer = 87182127; // Ancient Gear Howitzer
            public const int CyberdarkEnd = 37542782; // Cyberdark End Dragon
            public const int FinalSigma = 42632209; // Geomathmech Final Sigma
            public const int Noir = 83827392; // Expurrely Noir
            public const int GBHunter = 4130270; // G.B. Hunter
            public const int InfiniteLight = 72883039; // Infinite Light
            public const int XyzVeil = 96457619; // Xyz Veil
            public const int WitchcrafterHaine = 84523092; // Witchcrafter Haine
            public const int SprightElf = 27381364; // Spright Elf
            public const int Mudragon = 54757758; // Mudragon of the Swamp
            public const int Lupis = 91025875; // K9-ØØ Lupis
            public const int DragonKnight = 41721210; // Dark Magician the Dragon Knight
            public const int SacredBeasts = 7894706; // The Chaotic Phantasmal Sacred Beasts
            public const int SecretVillage = 68462976; // Secret Village of the Spellcasters
            public const int MindDrain = 68937720; // Mind Drain
            public const int DenkoSekka = 13974207; // Denko Sekka
            public const int SpellCanceller = 84636823; // Spell Canceller
            public const int LightningRodLord = 40672993; // Lightning Rod Lord
            public const int DisPater = 27572350; // Bystial Dis Pater
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int Dragite = 9464441; // Adamancipator Risen - Dragite
            public const int Infinity = 10443957; // Cyber Dragon Infinity
            public const int Herald = 79606837; // Herald of the Arc Light
            public const int Purulia = 84192580; // Mulcharmy Purulia
            public const int Ophion = 91279700; // Evilswarm Ophion
            public const int RunickTip = 31562086; // Runick Tip
            public const int SageWithEyesOfBlue = 8240199; // Sage with Eyes of Blue
            public const int Terraforming = 73628505; // Terraforming
            public const int CardOfTheSoul = 7044562; // Card of the Soul
            public const int WishesForEyesOfBlue = 80326401; // Wishes for Eyes of Blue
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int VanitysFiend = 47084486; // Vanity's Fiend
            public const int VanitysEmptiness = 5851097; // Vanity's Emptiness
            public const int Kristya = 59509952; // Archlord Kristya
            public const int Winda = 94977269; // El Shaddoll Winda
            public const int MaxxC = 23434538; // Maxx "C"
        }

        private static readonly int[] MoonMonsters =
        {
            CardId.Sharna, CardId.Kulshe, CardId.Cielo, CardId.Carol, CardId.Lapi, CardId.Squeeze
        };

        // Usage limits and resolution effects have different lifetimes. An
        // interrupted draw spends the activation but never applies its lock.
        private readonly HashSet<int> _stackedNames = new HashSet<int>();
        private readonly HashSet<ClientCard> _usedXyz = new HashSet<ClientCard>();
        private bool _maxxC;
        private bool _lightXyzOnly;
        private bool _continuousSqueeze;
        private bool _usedSqueeze;
        private bool _searchSqueezeUsed;
        private bool _usedLightsDraw;
        private int _puruliaCount;
        private int _rankSevenUntil;
        private int _knownTop;
        private int _carolRefusedAt = -1;
        private bool _carolSummon;
        private bool _cityReturnTop;
        private bool _squeezeSearchMode;
        private bool _reviveWithFallen;
        private bool _fallenActivated;
        private readonly HashSet<ClientCard> _setThisTurn = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _setUnderFragrance = new HashSet<ClientCard>();
        private readonly Dictionary<ClientCard, int> _lightsSummons = new Dictionary<ClientCard, int>();
        private int _nibiruPower;
        private ClientCard _spentCielo;
        private ClientCard _dodgeTarget;
        private ChainInfo _lapiJackpot;
        private bool _sentAlbion;

        private bool _enemyMonsterEffect, _addedWithoutDraw, _twinklingOath;
        private int _noBattleDamageUntil, _peaceDraws;
        private bool DamagePrevented { get { return _noBattleDamageUntil > 0 && Duel.Turn <= _noBattleDamageUntil; } }
        private int _resonanceUntil;
        private readonly HashSet<ClientCard> _spentHypernova = new HashSet<ClientCard>();
        private bool _usedDragite, _usedBaronne, _usedDisPater;
        private readonly HashSet<ClientCard> _spentBaronnes = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _spentInfinities = new HashSet<ClientCard>();
        private readonly Dictionary<ClientCard, int> _beastsUses = new Dictionary<ClientCard, int>();
        private int _twinklingSpent, _twinklingMode, _detachMode;
        private readonly List<int> _selectedDetach = new List<int>();
        private readonly HashSet<ClientCard> _showdownsUsed = new HashSet<ClientCard>();

        public RaiseMoonExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (ai.Game != null && ai.Game.Connection != null)
                ai.Game.Connection.Disconnected += OnDisconnected;

            // Commit a visible finish before any set, discard or redraw can
            // spend the two cards needed at the start of the Battle Phase.
            AddExecutor(ExecutorType.GoToBattlePhase, TakeShowdownWin);
            AddExecutor(ExecutorType.Repos, ExpansionCardId.Showdown, FaceShowdownForWin);
            AddExecutor(ExecutorType.Activate, TryMoonPlan);
            AddExecutor(ExecutorType.Summon, TryMoonPlan);
            AddExecutor(ExecutorType.SpSummon, TryMoonPlan);

            // Reserve real removal for threats that the search replacement
            // cannot answer. Resolve hand triggers before spending a draw.
            AddExecutor(ExecutorType.Activate, ExpansionCardId.Showdown, ShowdownEffect);
            AddExecutor(ExecutorType.Activate, ExpansionCardId.Twinkling, TwinklingEffect);
            AddExecutor(ExecutorType.Activate, CardId.NoMoreBets, NoMoreBetsEffect);
            // Put the summon draw below JACKPOT's simultaneous return.
            // A card drawn mid-chain can miss its optional draw trigger.
            AddExecutor(ExecutorType.Activate, CardId.Lapi, () => OpenChain && OnField() && Effect(1) && HasJackpot && LapiEffect());
            AddExecutor(ExecutorType.Activate, CardId.Carol, () => OpenChain && OnField() && Effect(2) && HasJackpot && CarolEffect());
            // Reserve the targeted return before deciding how many other
            // cards are worth detaching for, including none at all.
            AddExecutor(ExecutorType.Activate, CardId.Sharna, () => OnField() && Effect(1) && HasJackpot && ReturnOrDraw());
            AddExecutor(ExecutorType.Activate, CardId.Kulshe, () => OnField() && Effect(1) && HasJackpot && ReturnOrDraw());
            AddExecutor(ExecutorType.Activate, CardId.Jackpot, JackpotEffect);
            AddExecutor(ExecutorType.Activate, CardId.WhitePhantomBeast, WhitePhantomBeastEffect);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, AshEffect);
            AddExecutor(ExecutorType.Activate, CardId.Veiler, VeilerEffect);
            AddExecutor(ExecutorType.Activate, CardId.GhostOgre, OgreEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, NibiruEffect);
            AddExecutor(ExecutorType.Activate, CardId.AriseHeart, AriseHeartEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ptolemy, PtolemyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Gradielle, GradielleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Zeus, ZeusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Albion, AlbionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ecclesia, EcclesiaEffect);
            AddExecutor(ExecutorType.Activate, CardId.FallenVirtuous, FallenEffect);
            AddExecutor(ExecutorType.Activate, CardId.BrightLights, BrightLightsEffect);

            // Thin the deck before placing a known card on top. Resolve Stars
            // in the grave before a second copy can bury that card.
            AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, DesiresBeforeStars);
            AddExecutor(ExecutorType.Activate, CardId.FoolishBurialGoods, BurialEffect);
            AddExecutor(ExecutorType.Summon, CardId.Carol, () => _knownTop != 0 && SummonCarol());
            AddExecutor(ExecutorType.Activate, CardId.Stars, StarsDraw);
            AddExecutor(ExecutorType.Activate, CardId.Stars, StarsStack);
            AddExecutor(ExecutorType.Activate, CardId.City, CityRemoval);
            AddExecutor(ExecutorType.Activate, CardId.Sharna, PreferReturnTrigger);
            AddExecutor(ExecutorType.Activate, CardId.Kulshe, PreferReturnTrigger);
            AddExecutor(ExecutorType.Activate, CardId.Lapi, PreferDrawTrigger);
            AddExecutor(ExecutorType.Activate, CardId.Carol, PreferDrawTrigger);
            AddExecutor(ExecutorType.Activate, CardId.Sharna, ReturnOrDraw);
            AddExecutor(ExecutorType.Activate, CardId.Kulshe, ReturnOrDraw);
            AddExecutor(ExecutorType.Activate, CardId.SacredSwordOfSevenStars, SevenStarsDraw);
            AddExecutor(ExecutorType.Activate, CardId.Cielo, CieloEffect);
            AddExecutor(ExecutorType.Activate, CardId.Lapi, () => Card.Location == CardLocation.Hand && Effect(0) &&
                SaveCarolForNormal() && LapiEffect());
            AddExecutor(ExecutorType.Activate, CardId.Carol, CarolEffect);
            AddExecutor(ExecutorType.Activate, CardId.Lapi, LapiEffect);
            AddExecutor(ExecutorType.Activate, CardId.City, CityEffect);
            AddExecutor(ExecutorType.Summon, CardId.Carol, SummonCarol);
            AddExecutor(ExecutorType.Activate, CardId.Squeeze, SqueezeEffect);

            // Recheck the zone and material requirements after each draw.
            // Carol and Lapi can lock the Extra Deck to LIGHT Xyz monsters.
            AddExecutor(ExecutorType.SpSummon, ExpansionCardId.Showdown, SummonShowdown);
            AddExecutor(ExecutorType.SpSummon, CardId.AriseHeart, SummonAriseHeart);
            AddExecutor(ExecutorType.SpSummon, CardId.NoMoreBets, SummonNoMoreBets);
            AddExecutor(ExecutorType.SpSummon, CardId.Ptolemy, SummonPtolemy);
            AddExecutor(ExecutorType.SpSummon, CardId.Jackpot, SummonJackpot);
            AddExecutor(ExecutorType.SpSummon, CardId.Gradielle, SummonGradielle);
            AddExecutor(ExecutorType.Activate, CardId.Irisfil, () => OnField() && Ready());
            AddExecutor(ExecutorType.SpSummon, CardId.Irisfil, SummonIrisfil);
            AddExecutor(ExecutorType.SpSummon, CardId.PhotonHowling, SummonHowling);
            AddExecutor(ExecutorType.Activate, CardId.PhotonHowling, HowlingEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.FullArmor, SummonFullArmor);
            AddExecutor(ExecutorType.Activate, CardId.FullArmor, FullArmorEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Antimatter, SummonAntimatter);
            AddExecutor(ExecutorType.SpSummon, CardId.Zeus, SummonZeus);

            AddExecutor(ExecutorType.SpellSet, CardId.BrightLights, SetLights);
            AddExecutor(ExecutorType.SpellSet, CardId.FallenVirtuous, SetFallen);
            AddExecutor(ExecutorType.MonsterSet, CardId.GhostOgre, SetShield);
            AddExecutor(ExecutorType.MonsterSet, CardId.Veiler, SetShield);
            AddExecutor(ExecutorType.MonsterSet, CardId.AshBlossom, SetShield);
            AddExecutor(ExecutorType.Repos, Reposition);
        }

        // A main-phase request covers one complete set of server offers. Only
        // the first step is committed. A fresh request observes each real draw,
        // summon and payment before it can extend the line.
        private enum MoonAction
        {
            Hold, Stack, Reserve, StarsDraw, Goods, LightsDraw, Normal, City, Redraw, Exchange,
            Cielo, FieldDraw, Discard, Sword, Desires, Overlay, Detach, Twinkle, SetTwinkle, BattleStart
        }

        private struct Move
        {
            public readonly MoonAction Action;
            public readonly int Source;
            public readonly int Choice;
            public readonly int Materials;

            public Move(MoonAction action, int source, int choice = 0, int materials = 0)
            {
                Action = action;
                Source = source;
                Choice = choice;
                Materials = materials;
            }
        }

        private struct Body
        {
            public int Id;
            public int Attack;
            public bool Seven;
            public bool Moon;
            public bool Live;
            public bool Caster;
            public int Materials;
        }

        // No ClientCard, AI, queue or mutable duel reference crosses this boundary.
        // List sizes are bounded by the validated deck and the seven field slots.
        private sealed class Position
        {
            public List<int> Hand, Targets, Extra;
            public Body[] Field;
            public int Deck, Top, Stars, Lights, Unknown, Stacked, Negated;
            public int Monsters, Backrow, Life, Summons, SpecialLeft, Exposure;
            public int HandTax, NormalTax, ExtraTax, FreeSpells, Used;
            public bool LightOnly, RankOnly, Emz, Battle, Wipe, CanDraw, CanBanish, Redirect;
            public bool City, CitySpent, Normal, NormalUsed, Trap, Negate, Urgent, GraveTarget, ReserveFallen;
            public bool Climb, OneSided, Protected, DrawReady, DrawLocked, JackpotUsed, Reserved;
            public bool TwinklingLive, ShowdownSpent, Settled;
            public int TwinklingUsed, ReturnZone, FinishScore, HostIndex;
            public int SpecialsAfterReturn, SetTwinkling, SpellAnswers;
            public int Untargetable, ProtectedFromEffects;
            public bool LiveSweep, NoBattleDamage, FieldReturnsBlocked, DragonKnight, Village;
            public int[] ProtectedPower;
            public bool NegateAfterReturn;
            public bool DisPater, DisPaterAfterReturn, OwnBanished;
            // Immutable snapshots. Zero in an overlay array is a blind attachment.
            public int[] Attached, Defenders;

            public Position Copy()
            {
                Position next = (Position)MemberwiseClone();
                next.Hand = new List<int>(Hand);
                next.Targets = new List<int>(Targets);
                next.Extra = new List<int>(Extra);
                next.Field = (Body[])Field.Clone();
                return next;
            }

            public bool Has(int id)
            {
                return Hand.Contains(id);
            }

            public bool Controls(int id)
            {
                for (int i = 0; i < Field.Length; ++i)
                    if (Field[i].Id == id)
                        return true;
                return false;
            }

            public int Space()
            {
                for (int i = 0; i < 5; ++i)
                    if (Field[i].Id == 0)
                        return i;
                return -1;
            }

            public bool Available(int id)
            {
                return ((Used | Negated) & Bit(id)) == 0;
            }

            public bool Draw
            {
                get { return CanDraw && Deck > 1; }
            }

            public bool CanReturnBackrow
            {
                get { return Backrow > 0 && !FieldReturnsBlocked && (!DragonKnight || Monsters == 0); }
            }

            public bool Save
            {
                get { return HandTax > 0 && (Trap || Has(CardId.BrightLights) || Protected || HandTax > 1); }
            }

            // c30397786 applies until End Phase, including to monsters
            // summoned later. No simulated main-deck or Xyz extension here
            // belongs to Blue-Eyes. Existing bodies use the live set code.
            public int ProjectedAttack(int attack)
            {
                return Battle && !Wipe ? attack : 0;
            }

            public int Attack()
            {
                int value = 0;
                foreach (Body body in Field)
                    value += body.Attack;
                return value;
            }
        }

        private sealed class Forecast
        {
            public Move First;
            public Position After;
            public Position End;
            public int Score;
        }

        private static readonly int[] Engine =
        {
            CardId.Cielo, CardId.Lapi, CardId.Carol, CardId.Sharna, CardId.Kulshe, CardId.BrightLights,
            CardId.Squeeze, CardId.City, CardId.Stars, CardId.SacredSwordOfSevenStars, CardId.PotOfDesires,
            CardId.FoolishBurialGoods, CardId.NoMoreBets, CardId.Jackpot, CardId.AriseHeart, CardId.Ptolemy,
            CardId.Gradielle, ExpansionCardId.Twinkling, ExpansionCardId.Showdown
        };

        private static int Bit(int id)
        {
            int index = Array.IndexOf(Engine, id);
            return index < 0 ? 0 : 1 << index;
        }

        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _disconnect = new CancellationTokenSource();
        private MainPhase _window;
        private Forecast _decision;
        private Position _prediction;
        private ClientCard _pendingSource;
        private Move _pendingMove;
        private int _drawUses, _summons, _specials, _lastTurn;
        private bool _normalUsed, _modelReady, _wipe, _reservedTop;
        private bool _stockMoon;
        private readonly HashSet<ClientCard> _cityUsed = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _betsDrawn = new HashSet<ClientCard>();

        private bool ValidateMoonList()
        {
            if (!Bot.DeckTrackingActive || Bot.Deck.Count + Bot.Hand.Count != 40 || Bot.ExtraDeck.Count != 15)
                return false;
            // Count effective identities, including the two Overframe printings.
            int[] singles = { CardId.Nibiru, CardId.WhitePhantomBeast, CardId.FoolishBurialGoods, CardId.SacredSwordOfSevenStars };
            int[] pairs = { CardId.AshBlossom, CardId.GhostOgre, CardId.Veiler, CardId.PotOfDesires, CardId.FallenVirtuous, CardId.City };
            // A variant replaces one to three stock slots with the Normal
            // Spell. Reject any unrelated names or increases to stock counts.
            int twinkling = Bot.GetCardCountInDeck(ExpansionCardId.Twinkling) + Bot.Hand.Count(c => c.IsCode(ExpansionCardId.Twinkling));
            if (twinkling > 3)
                return false;
            int missing = 0;
            foreach (int id in singles.Concat(pairs).Concat(MoonMonsters).Concat(new[] { CardId.Stars, CardId.BrightLights }))
            {
                int count = Bot.GetCardCountInDeck(id) + Bot.Hand.Count(c => c.IsCode(id));
                int stock = singles.Contains(id) ? 1 : pairs.Contains(id) ? 2 : 3;
                if (count > stock)
                    return false;
                missing += stock - count;
            }
            if (missing != twinkling)
                return false;
            // Some hosts have not revealed our Extra Deck at the first new turn.
            // Lookahead still requires the live copy to be present in Capture.
            if (Bot.ExtraDeck.Any(c => c.Id == 0))
                return true;
            int[] extra = { CardId.Albion, CardId.Ecclesia, CardId.Zeus, CardId.PhotonHowling, CardId.FullArmor,
                CardId.Irisfil, CardId.AriseHeart, CardId.Ptolemy, CardId.Gradielle, CardId.NoMoreBets, CardId.Jackpot };
            int antimatter = Bot.ExtraDeck.Count(c => c.IsCode(CardId.Antimatter));
            int showdown = Bot.ExtraDeck.Count(c => c.IsCode(ExpansionCardId.Showdown));
            if (showdown >= 1 && showdown <= 2 && antimatter <= 1)
                return Bot.ExtraDeck.All(c => extra.Contains(c.Id) || c.IsCode(ExpansionCardId.Showdown, CardId.Antimatter)) &&
                    extra.All(id => Bot.ExtraDeck.Count(c => c.IsCode(id)) <=
                        (id == CardId.NoMoreBets ? 3 : id == CardId.Jackpot ? 3 - antimatter : 1));
            return antimatter <= 1 && extra.All(id => Bot.ExtraDeck.Count(c => c.IsCode(id)) ==
                (id == CardId.NoMoreBets ? 3 : id == CardId.Jackpot ? 3 - antimatter : 1));
        }

        private bool KingsProtection(ClientCard card)
        {
            // c17269895 applies to the whole field through the end of the
            // activating player's next applicable turn, including new RDA.
            return _resonanceUntil > 0 && Duel.Turn <= _resonanceUntil && card.Controller == 1 &&
                card.Location == CardLocation.MonsterZone && card.IsFaceup() && card.CurrentCode == CardId.RedDragon;
        }

        private bool DragonKnightActive
        {
            get
            {
                return Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.DragonKnight) &&
                    !DefaultCheckWhetherCardIsNegated(c));
            }
        }

        private bool BlocksTargeting(ClientCard card)
        {
            // Both effects include Set cards. Consult only the zone and
            // public protector, even if a hidden slot once had a known ID.
            if (card.Controller == 1 && card.Location == CardLocation.SpellZone && DragonKnightActive)
                return true;
            if (!card.IsFaceup())
                return card.Controller == 1 && card.Location == CardLocation.MonsterZone &&
                    Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.SprightElf) &&
                        !DefaultCheckWhetherCardIsNegated(c) && (c.GetLinkedZones() & (1 << card.Sequence)) != 0);
            // The generic list includes Bets in every zone. Outside the
            // EMZ, Sharna and Fallen must still respect other protection.
            if (card.Controller == 1 && card.Location == CardLocation.MonsterZone && card.IsCode(CardId.NoMoreBets))
                return ImmuneToReturn(card) || BetsProtectedFromTarget(card);
            // c94641726 protects only its own face-up monster. Jackpot
            // chooses on resolution without targeting and can still return it.
            return card.IsShouldNotBeTarget() || card.Controller == 1 && card.Location == CardLocation.MonsterZone &&
                !card.IsDisabled() && card.IsCode(CardId.Destorbim);
        }

        private bool ImmuneToReturn(ClientCard card)
        {
            if (card.Controller != 1 || card.Location != CardLocation.MonsterZone || !card.IsFaceup())
                return false;
            if (KingsProtection(card))
                return true;
            if (DefaultCheckWhetherCardIsNegated(card))
                return false;
            // JACKPOT does not target. These effects still prevent its return,
            // with zone and material conditions checked again at resolution.
            if (card.IsCode(CardId.NoMoreBets, CardId.FinalSigma))
                return card.Sequence > 4;
            if (card.IsCode(CardId.Noir))
                return card.OverlayCount >= 5;
            return card.IsCode(CardId.UltimateFalcon, CardId.RisingRebellionFalcon, CardId.FullArmorMaster,
                CardId.ArrivalCyberse, CardId.Howitzer, CardId.CyberdarkEnd);
        }

        private bool FieldReturnsBlocked
        {
            get
            {
                return Enemy.MonsterZone.Concat(Bot.MonsterZone).Any(c => c != null && c.IsFaceup() &&
                    c.IsCode(CardId.GBHunter) && !DefaultCheckWhetherCardIsNegated(c));
            }
        }

        private bool CannotReturn(ClientCard card)
        {
            // These player restrictions also apply to non-targeting returns.
            // Infinite Light remains removable even while it protects Timelords.
            return FieldReturnsBlocked || ImmuneToReturn(card) ||
                card.Location == CardLocation.MonsterZone && card.IsFaceup() && card.HasSetcode(0x4a) &&
                Enemy.SpellZone.Concat(Bot.SpellZone).Any(c => c != null && c.IsFaceup() &&
                    c.IsCode(CardId.InfiniteLight) && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool CanReturnByTarget(ClientCard card)
        {
            return !CannotReturn(card) && !BlocksTargeting(card) && (!card.IsFaceup() || !card.IsShouldNotBeMonsterTarget());
        }

        private bool BetsProtectedFromTarget(ClientCard bets)
        {
            if (bets.HasXyzMaterial() && (Enemy.SpellZone.Concat(Bot.SpellZone).Any(c => c != null && c.IsFaceup() &&
                c.IsCode(CardId.XyzVeil) && !DefaultCheckWhetherCardIsNegated(c)) ||
                !DefaultCheckWhetherCardIsNegated(bets) && bets.Overlays.Contains(CardId.Lupis)))
                return true;
            var monsters = Enemy.GetFaceupMonsters();
            if (ProtectedByEnemyMudragon(bets.Attribute) || monsters.Any(c => !DefaultCheckWhetherCardIsNegated(c) &&
                (c.IsCode(CardId.WitchcrafterHaine) && bets.HasRace(CardRace.SpellCaster) ||
                c.IsCode(CardId.SprightElf) && (c.GetLinkedZones() & (1 << bets.Sequence)) != 0)))
                return true;
            return bets.HasAttribute(CardAttribute.Light) && Enemy.SpellZone.Any(c => c != null && c.IsFaceup() &&
                c.IsCode(_CardId.BarrierOfTheVoicelessVoice) && !DefaultCheckWhetherCardIsNegated(c)) &&
                monsters.Any(c => c.HasType(CardType.Ritual) && c.HasAttribute(CardAttribute.Light)) &&
                monsters.Concat(Enemy.GetSpells()).Any(c => c.IsFaceup() && c.CurrentCode == _CardId.LoThePrayersOfTheVoicelessVoice);
        }

        private bool LiveHypernova()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Hypernova) && !c.IsDisabled() &&
                !_spentHypernova.Contains(c)) && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool ReadyDisPater(ClientCard card)
        {
            return !_usedDisPater && card.IsCode(CardId.DisPater) && !DefaultCheckWhetherCardIsNegated(card);
        }

        private bool BeastsDisable(ChainInfo link)
        {
            return link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone &&
                link.IsActivateCode(CardId.SacredBeasts) && link.ActivateDescription == Util.GetStringId(CardId.SacredBeasts, 0);
        }

        private bool ReadyBeasts(ClientCard card)
        {
            int uses;
            if (!_beastsUses.TryGetValue(card, out uses))
                return true;
            // Lapi can resolve above the third use. JACKPOT will trigger on
            // the next chain, after that pending link has spent its use.
            if (uses == 2 && Duel.SolvingChainIndex > 1 && Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1)
                .Any(link => link.RelatedCard == card && BeastsDisable(link)))
                return false;
            return uses < 3;
        }

        private bool OtherJackpotNegate(IEnumerable<ClientCard> monsters)
        {
            bool targeted = false, stopsFallen = false;
            foreach (ClientCard card in monsters)
            {
                if (card.IsCode(CardId.DisPater) || DefaultCheckWhetherCardIsNegated(card))
                    continue;
                // Leaving the field defeats a targeted disable, not a negate
                // of JACKPOT's activation. Check each remaining responder.
                if (card.IsCode(CardId.Baronne, CardId.Infinity, CardId.Herald))
                {
                    if (AnswersTwinkling(card))
                        return true;
                }
                else if (card.IsCode(CardId.Dragite))
                    stopsFallen |= AnswersTwinkling(card);
                else if (card.IsCode(CardId.SacredBeasts))
                    targeted |= ReadyBeasts(card);
                // Spell Canceller's negate applies only to Spells.
                else if (!card.IsCode(CardId.SpellCanceller) && ScriptHints.Negates(card.Id))
                    return true;
            }
            return targeted && (stopsFallen || !CanDodgeWithFallen());
        }

        private bool ProtectedByEnemyMudragon(int attribute)
        {
            // Their Mudragon prevents our effects targeting either side.
            // Their own Beasts can still target our matching monster.
            return Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Mudragon) &&
                !DefaultCheckWhetherCardIsNegated(c) && (c.Attribute & attribute) != 0);
        }

        private bool LiveSpellLock(int id)
        {
            return Enemy.SpellZone.Concat(Bot.SpellZone).Any(c => c != null && c.IsFaceup() &&
                c.IsCode(id) && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool CanDodgeWithFallen()
        {
            if (_fallenActivated || !CanSendExtraCost() || ProtectedByEnemyMudragon((int)CardAttribute.Light) ||
                LiveSpellLock(_CardId.ImperialOrder))
                return false;
            bool blockHand = !OwnTurn, blockSet = false;
            foreach (ClientCard card in Enemy.GetFaceupMonsters().Concat(Bot.GetFaceupMonsters()))
            {
                if (DefaultCheckWhetherCardIsNegated(card))
                    continue;
                if (card.IsCode(CardId.SpellCanceller) || card.IsCode(CardId.LightningRodLord) && Duel.Phase == DuelPhase.Main1)
                    return false;
                if (card.Controller == 1 && card.IsCode(_CardId.DiabellzeOfTheOriginalSin))
                    blockHand = true;
                // Denko checks its controller's face-down back row by position.
                if (card.IsCode(CardId.DenkoSekka) && !Duel.Fields[card.Controller].SpellZone.Any(c => c != null && c.IsFacedown()))
                    blockSet = true;
            }
            // Fragrance marks only cards Set while it applies. Removing
            // the Trap suspends its restriction without erasing the mark.
            bool fragrance = LiveSpellLock(_CardId.AntiSpellFragrance);
            if (!blockSet && Bot.SpellZone.Any(c => c != null && c.IsFacedown() && c.IsCode(CardId.FallenVirtuous) &&
                !_setThisTurn.Contains(c) && (!fragrance || !_setUnderFragrance.Contains(c)) && Usable(c)))
                return true;
            return !blockHand && Bot.GetSpellCountWithoutField() < 5 && !fragrance &&
                Bot.Hand.Any(c => c.IsCode(CardId.FallenVirtuous) && Usable(c));
        }

        private bool NegatedFallenActivation(int index, ChainInfo answer)
        {
            // ChainNegated and ChainDisabled share one client list. Restore
            // the activation only for a known, successful direct answer.
            if (index < 2 || answer.ActivatePlayer != 1 || Duel.NegatedChainIndexList.Contains(index) ||
                !Duel.NegatedChainIndexList.Contains(index - 1))
                return false;
            ChainInfo previous = Duel.CurrentChainInfo[index - 2];
            if (previous.ActivatePlayer != 0 || !previous.IsActivateCode(CardId.FallenVirtuous))
                return false;
            if (answer.ActivateLocation == CardLocation.SpellZone)
                return answer.IsActivateCode(_CardId.SolemnJudgment, _CardId.SolemnWarning);
            if (answer.ActivateLocation != CardLocation.MonsterZone)
                return false;
            // Infinity's ignition cannot be chained and has no separate ID.
            return answer.IsActivateCode(CardId.Infinity) ||
                answer.IsActivateCode(CardId.Baronne, CardId.Dragite) && answer.ActivateDescription == Util.GetStringId(answer.ActivateId, 1) ||
                answer.IsActivateCode(CardId.Herald) && answer.ActivateDescription == Util.GetStringId(CardId.Herald, 0);
        }

        private bool ActiveVillage(ClientCard field)
        {
            return field != null && field.IsFaceup() && field.IsCode(CardId.SecretVillage) &&
                !DefaultCheckWhetherCardIsNegated(field);
        }

        private bool VillageLimitsFallen()
        {
            // Village checks face-up races even on disabled monsters.
            if (!_stockMoon || !(ActiveVillage(Bot.GetFieldSpellCard()) ||
                ActiveVillage(Enemy.GetFieldSpellCard()) && Enemy.GetFaceupMonsters().Any(c => c.HasRace(CardRace.SpellCaster))))
                return false;
            return Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.SacredBeasts) &&
                !DefaultCheckWhetherCardIsNegated(c) && ReadyBeasts(c));
        }

        private ClientCard VillageCasterToKeep()
        {
            // JACKPOT is a Machine. A non-material caster already keeps
            // Fallen live. With three Sevens we can spare one of them.
            var sevens = LevelSevens();
            var other = Bot.GetFaceupMonsters().FirstOrDefault(c => c.HasRace(CardRace.SpellCaster) && !sevens.Contains(c));
            return other ?? (sevens.Count > 2 ? sevens.LastOrDefault(c => c.HasRace(CardRace.SpellCaster)) : null);
        }

        private bool CanNegateJackpot(bool allowVeiler = false)
        {
            var threats = Enemy.GetFaceupMonsters();
            if (Bot.Banished.Count != 0 && threats.Any(ReadyDisPater))
                return true;
            if (!OtherJackpotNegate(threats) && (!VillageLimitsFallen() || VillageCasterToKeep() != null))
                return false;
            // After Lapi resolves, Veiler can answer one Beasts on the
            // next chain even when a Spell lock stops Fallen.
            if (!allowVeiler || OwnTurn || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                LiveSpellLock(CardId.MindDrain) || !Bot.Hand.Any(c => c.IsCode(CardId.Veiler) && Usable(c)) ||
                DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand))
                return true;
            var ready = threats.Where(c => c.IsCode(CardId.SacredBeasts) &&
                !DefaultCheckWhetherCardIsNegated(c) && ReadyBeasts(c)).ToList();
            return ready.Count != 1 || BlocksTargeting(ready[0]) || ready[0].IsShouldNotBeMonsterTarget() ||
                OtherJackpotNegate(threats.Where(c => c != ready[0]));
        }

        private ClientCard KeepCasterForFallen()
        {
            return VillageLimitsFallen() && CanDodgeWithFallen() ? VillageCasterToKeep() : null;
        }

        private Position Capture()
        {
            var cities = Bot.SpellZone.Where(c => c != null && c.IsFaceup() && c.IsCode(CardId.City)).ToList();
            var threats = Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()).ToList();
            var active = threats.Concat(Bot.GetFaceupMonsters().Where(c => !c.IsDisabled())).ToList();
            bool forbid = active.Any(c => c.IsCode(CardId.FossilDyna, CardId.VanitysFiend, CardId.Kristya)) ||
                Enemy.HasInSpellZone(CardId.VanitysEmptiness, true, true) ||
                Bot.HasInSpellZone(CardId.VanitysEmptiness, true, true);
            int special = forbid ? 0 : active.Any(c => c.IsCode(CardId.Winda)) ? Math.Max(0, 1 - _specials) : 20;
            int tax = _maxxC ? 1 : 0;
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Field = new Body[7],
                Targets = new List<int>(),
                Deck = Bot.Deck.Count,
                Top = _knownTop,
                Reserved = _reservedTop && _knownTop != 0,
                Used = _drawUses,
                Stars = Bot.Graveyard.Count(c => c.IsCode(CardId.Stars)),
                Lights = Bot.Graveyard.Count(c => c.IsCode(CardId.BrightLights)),
                Trap = Bot.HasInSpellZone(CardId.BrightLights),
                ReserveFallen = Bot.HasInHandOrInSpellZone(CardId.FallenVirtuous),
                Emz = ExtraZoneOpen,
                FreeSpells = 5 - Bot.GetSpellCountWithoutField(),
                City = cities.Count != 0,
                DrawReady = cities.Any(c => !DefaultCheckWhetherCardIsNegated(c) && !_cityUsed.Contains(c)),
                CitySpent = cities.Any(c => _cityUsed.Contains(c)),
                Normal = !_normalUsed && _carolRefusedAt != Bot.GetMonsterCount(),
                NormalUsed = _normalUsed,
                Summons = _summons,
                SpecialLeft = special,
                HandTax = tax + _puruliaCount,
                NormalTax = _puruliaCount,
                ExtraTax = tax + enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyFuwalos),
                RankOnly = RankSevenOnly,
                LightOnly = _lightXyzOnly,
                Battle = CanAttack,
                Wipe = _wipe,
                Climb = CanClimb(),
                CanDraw = DefaultCheckWhetherBotCanDraw(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                CanBanish = !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                    !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                GraveTarget = Enemy.Graveyard.Any(c => c.IsMonster()),
                Monsters = Enemy.GetMonsterCount(),
                Backrow = Enemy.GetSpellCount(),
                Life = Enemy.LifePoints,
                Urgent = UrgentRemoval(),
                Negate = OtherJackpotNegate(threats),
                Village = VillageLimitsFallen(),
                DisPater = threats.Any(ReadyDisPater),
                OwnBanished = Bot.Banished.Count != 0,
                FieldReturnsBlocked = FieldReturnsBlocked,
                DragonKnight = DragonKnightActive,
                JackpotUsed = (_drawUses & Bit(CardId.Jackpot)) != 0
            };
            var protectedBodies = Enemy.GetMonsters().Where(c => !CanReturnByTarget(c)).ToList();
            state.Untargetable = protectedBodies.Count;
            state.ProtectedFromEffects = protectedBodies.Count(CannotReturn);
            state.LiveSweep = LiveHypernova();
            state.NoBattleDamage = DamagePrevented;
            state.ProtectedPower = protectedBodies.Select(DefenderPower).ToArray();
            state.TwinklingUsed = _twinklingSpent;
            state.SetTwinkling = Bot.SpellZone.Count(c => c != null && c.IsFacedown() && c.IsCode(ExpansionCardId.Twinkling));
            state.TwinklingLive = _enemyMonsterEffect && !_addedWithoutDraw && (state.SetTwinkling > 0 ||
                state.Has(ExpansionCardId.Twinkling) || Bot.HasInDeck(ExpansionCardId.Twinkling));
            if (state.TwinklingLive)
            {
                state.SpellAnswers = PublicSpellAnswers();
                ClientCard target = TwinklingTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
                if (target != null)
                {
                    state.ReturnZone = target.Location == CardLocation.MonsterZone ? 1 : 2;
                    bool forbids = active.Any(c => c != target && c.IsCode(CardId.FossilDyna, CardId.VanitysFiend, CardId.Kristya))
                        || Bot.GetSpells().Concat(Enemy.GetSpells()).Any(c => c != target && c.IsFaceup() &&
                            c.IsCode(CardId.VanitysEmptiness) && !c.IsDisabled());
                    if (special <= 1)
                        state.SpecialsAfterReturn = forbids ? 0 : active.Any(c => c != target && c.IsCode(CardId.Winda))
                            ? Math.Max(0, 1 - _specials) : 20;
                    state.NegateAfterReturn = OtherJackpotNegate(threats.Where(c => c != target));
                    state.DisPaterAfterReturn = threats.Any(c => c != target && ReadyDisPater(c));
                }
            }
            if (state.Extra.Contains(ExpansionCardId.Showdown) || Bot.HasInMonstersZone(ExpansionCardId.Showdown))
                state.Defenders = VisibleDefenders();
            foreach (int id in Engine)
            {
                if (_stackedNames.Contains(id))
                    state.Stacked |= Bit(id);
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    state.Negated |= Bit(id);
                if (id == CardId.Stars || id == CardId.BrightLights || id == CardId.City || id == ExpansionCardId.Twinkling || MoonMonsters.Contains(id))
                    for (int copies = Bot.GetCardCountInDeck(id); copies > 0; --copies)
                        state.Targets.Add(id);
            }
            for (int i = 0; i < state.Field.Length; ++i)
            {
                ClientCard c = Bot.MonsterZone[i];
                if (c == null)
                    continue;
                bool face = c.IsFaceup();
                bool moon = face && (c.HasSetcode(0x1ec) || MoonMonsters.Contains(c.CurrentCode));
                bool live = face && !DefaultCheckWhetherCardIsNegated(c);
                state.Field[i] = new Body
                {
                    Id = face && c.Id != 0 ? c.Id : -1,
                    Seven = face && c.Level == 7 && c.IsMonster() && !c.HasType(CardType.Xyz | CardType.Token),
                    Moon = moon,
                    Live = live,
                    Attack = face && c.IsAttack() && !c.Attacked && (!_wipe || c.IsCode(CardId.WhitePhantomBeast) || c.HasSetcode(0xdd))
                        ? Math.Max(0, c.Attack) : 0,
                    Caster = face && c.HasRace(CardRace.SpellCaster),
                    Materials = c.OverlayCount
                };
                state.OneSided |= moon && c.HasType(CardType.Xyz) && state.Field[i].Caster;
                // Each copy has its own effect. Price one activation at a
                // time so two hosts never claim the same pair of hand cards.
                if (live && c.IsCode(ExpansionCardId.Showdown) && !_showdownsUsed.Contains(c) &&
                    (state.Attached == null || state.Field[i].Attack > state.Field[state.HostIndex].Attack ||
                    state.Field[i].Attack == state.Field[state.HostIndex].Attack && c.OverlayCount > state.Attached.Length))
                {
                    state.HostIndex = i;
                    state.Attached = c.Overlays.ToArray();
                }
                if (live && i >= 5 && c.IsCode(CardId.NoMoreBets))
                {
                    state.Protected = true;
                    state.DrawLocked = _betsDrawn.Contains(c);
                }
            }
            return state;
        }

        // Track the known top only. A blind draw increases hand value but is
        // never spendable in a later step. Desires removes unknown targets too.
        private static void DrawOne(Position state)
        {
            int id = state.Top;
            state.Top = 0;
            --state.Deck;
            if (id == 0)
            {
                ++state.Unknown;
                return;
            }
            state.Targets.Remove(id);
            if (!MoonMonsters.Contains(id) || id == CardId.Squeeze || state.Space() < 0 ||
                state.SpecialLeft == 0 || state.Save || (state.Negated & Bit(id)) != 0)
            {
                state.Hand.Add(id);
                return;
            }
            SummonBody(state, id, false);
        }

        private static void SummonBody(Position state, int id, bool normal)
        {
            int attack = id == CardId.Cielo ? 2100 : id == CardId.Lapi || normal ? 700 :
                id == CardId.Carol ? 1400 : 2800;
            bool live = (state.Negated & Bit(id)) == 0;
            state.Field[state.Space()] = new Body
            {
                Id = id, Seven = true, Moon = true, Live = live, Caster = id == CardId.Cielo, Attack = state.ProjectedAttack(attack)
            };
            ++state.Summons;
            state.Exposure += (normal ? state.NormalTax : state.HandTax) * 36;
            if (state.Summons >= 5 && !state.Protected)
                state.Exposure += 40;
            if (!normal)
                --state.SpecialLeft;
            if (!live)
                return;
            if (id == CardId.Sharna && state.Monsters > state.Untargetable)
            {
                --state.Monsters;
                if (state.Monsters == 0)
                    state.DisPater = false;
                if (state.ReturnZone == 1)
                    state.ReturnZone = 0;
            }
            if (id == CardId.Kulshe && state.CanReturnBackrow)
            {
                --state.Backrow;
                if (state.ReturnZone == 2)
                    state.ReturnZone = 0;
            }
            if ((id == CardId.Carol || id == CardId.Lapi) && state.Draw &&
                !(state.Save && state.Top != 0) && !SaveForArise(state))
            {
                state.LightOnly = true;
                DrawOne(state);
            }
        }

        private static bool SaveForArise(Position state)
        {
            // Giving up a live draw only pays off when the third body can
            // immediately convert and the redirect does not strand our engine.
            return !state.LightOnly && state.SpecialLeft > 0 && !state.Battle && !state.Urgent &&
                !state.Emz && state.GraveTarget && !state.ReserveFallen && !state.Redirect &&
                state.Top == 0 && state.Stars == 0 && state.Lights == 0 && state.ExtraTax == 0 &&
                state.Extra.Contains(CardId.AriseHeart) && !state.Controls(CardId.AriseHeart) &&
                state.Available(CardId.AriseHeart) && state.Field.Count(b => b.Seven) >= 3;
        }

        private static bool ReserveLapi(Position state)
        {
            // Keep the delayed Xyz only when the Trap can independently
            // cover a search. City would shuffle away the grave follow-up.
            return !state.Battle && state.Monsters + state.Backrow == 0 && state.Emz && state.Stars > 0 &&
                !state.City && !state.Has(CardId.City) && !state.Protected && state.Top == 0 &&
                (state.Trap || state.FreeSpells > 0 && state.Has(CardId.BrightLights)) &&
                state.Field.Any(b => b.Live && b.Seven && b.Id == CardId.Lapi) &&
                state.Field.Count(b => b.Seven) == 2 && state.Extra.Contains(CardId.NoMoreBets) &&
                state.Extra.Contains(CardId.Jackpot);
        }

        private static bool CanRedraw(Position state, int id)
        {
            return MoonMonsters.Contains(id) && id != CardId.Squeeze && state.SpecialLeft > 0 &&
                state.Space() >= 0 && !state.Save && (state.Negated & Bit(id)) == 0;
        }

        private static IEnumerable<Move> Expand(Position state)
        {
            if (state.Settled)
                yield break;
            // Battle is a terminal continuation of a main-phase plan. Never
            // spend its new materials or take a second main action in this line.
            if (state.Battle && state.Attached != null && !state.ShowdownSpent && state.Hand.Count + state.Deck >= 2)
                yield return new Move(MoonAction.BattleStart, ExpansionCardId.Showdown);
            if (state.TwinklingLive && state.Draw && (state.SetTwinkling > 0 || state.FreeSpells > 0 && state.Has(ExpansionCardId.Twinkling)))
            {
                foreach (MoonAction source in new[] { MoonAction.SetTwinkle, MoonAction.Twinkle })
                {
                    if (source == MoonAction.SetTwinkle ? state.SetTwinkling == 0 : state.FreeSpells == 0 || !state.Has(ExpansionCardId.Twinkling))
                        continue;
                    if ((state.TwinklingUsed & 2) == 0 &&
                        (state.ReturnZone == 1 && state.Monsters > 0 || state.ReturnZone == 2 && state.Backrow > 0))
                        yield return new Move(source, ExpansionCardId.Twinkling, 2, state.ReturnZone);
                    if ((state.TwinklingUsed & 1) == 0 && state.Deck > 2)
                        yield return new Move(source, ExpansionCardId.Twinkling, 1);
                }
            }
            if (state.Reserved || ReserveLapi(state))
                yield break;
            bool space = state.Space() >= 0;
            bool holdTop = state.Save && state.Top != 0;
            bool useSpell = state.FreeSpells > 0;
            bool draw = state.Draw && !holdTop;
            if (useSpell && draw && state.Top == 0)
            {
                if (state.Has(CardId.FoolishBurialGoods) && !state.Redirect && state.CanBanish)
                {
                    if (state.Targets.Contains(CardId.BrightLights) && state.Available(CardId.BrightLights) && state.Lights == 0)
                        yield return new Move(MoonAction.Goods, CardId.FoolishBurialGoods, CardId.BrightLights);
                    if (state.OneSided && state.Targets.Contains(CardId.Stars))
                        yield return new Move(MoonAction.Goods, CardId.FoolishBurialGoods, CardId.Stars);
                }
                if (state.Has(CardId.Stars))
                {
                    bool cover = state.Save && state.Emz && state.Extra.Contains(CardId.NoMoreBets) &&
                        (state.Trap || state.Has(CardId.BrightLights));
                    bool bets = state.Protected && state.Field.Skip(5).Any(b => b.Id == CardId.NoMoreBets && b.Materials > 0);
                    bool cielo = state.Field.Any(b => b.Live && b.Id == CardId.Cielo) && !state.Available(CardId.Cielo);
                    bool prepare = !state.Battle && !state.City && state.Monsters + state.Backrow == 0 &&
                        (cover || bets && state.DrawLocked || cielo && state.Protected);
                    foreach (int id in state.Targets.Distinct())
                    {
                        if (prepare && (state.Stacked & Bit(id)) == 0 && (state.Negated & Bit(id)) == 0 &&
                            (id == CardId.Sharna && (cover || bets) || id == CardId.Kulshe && cielo))
                            yield return new Move(MoonAction.Reserve, CardId.Stars, id);
                        if (id != CardId.Stars && (state.Stacked & Bit(id)) == 0 &&
                            (id == CardId.BrightLights && !state.Trap && !state.Has(id) ||
                            id == ExpansionCardId.Twinkling && state.TwinklingLive && state.TwinklingUsed != 3 && !state.Has(id) ||
                            CanRedraw(state, id) || state.Save && !state.City && id == CardId.Lapi))
                            yield return new Move(MoonAction.Stack, CardId.Stars, id);
                    }
                }
            }

            // Each continuous City has its own ignition. Spend the spare only
            // when the first copy has drawn and a second free draw is live.
            if (useSpell && state.Has(CardId.City) && (!state.City ||
                CanPlaySecondCity(state.CitySpent, state.DrawReady, state.OneSided, state.FreeSpells,
                    state.Deck, state.CanDraw, state.HandTax > 0, state.Top)))
                yield return new Move(MoonAction.City, CardId.City);
            if (draw && state.DrawReady)
            {
                if (state.OneSided)
                    yield return new Move(MoonAction.Redraw, CardId.City);
                foreach (int id in state.Hand.Distinct())
                {
                    if (CanRedraw(state, id) && !(id == CardId.Carol && state.Normal))
                        yield return new Move(MoonAction.Redraw, CardId.City, id);
                    else if (!state.OneSided && (state.Hand.Count(c => c == id) > 1 || id == CardId.City ||
                        (id == CardId.BrightLights && state.Trap)))
                        yield return new Move(MoonAction.Exchange, CardId.City, id);
                }
            }

            if (space && state.Normal && state.Has(CardId.Carol) && !state.Save)
                yield return new Move(MoonAction.Normal, CardId.Carol);

            if (draw)
            {
                if (state.CanBanish && state.Lights > 0 && state.Available(CardId.BrightLights))
                    yield return new Move(MoonAction.LightsDraw, CardId.BrightLights);
                if (state.Available(CardId.Cielo) && state.Field.Any(b => b.Id == CardId.Cielo && b.Live))
                    yield return new Move(MoonAction.FieldDraw, CardId.Cielo);
                if (state.CanBanish && state.Stars > 0 && (state.OneSided ||
                    !state.Save && !(state.Lights > 0 && state.Available(CardId.BrightLights))))
                    yield return new Move(MoonAction.StarsDraw, CardId.Stars);
                if (state.Protected && !state.DrawLocked && state.Field.Skip(5).Any(b => b.Id == CardId.NoMoreBets && b.Materials > 0))
                    yield return new Move(MoonAction.Detach, CardId.NoMoreBets);
                if (!state.Save)
                {
                    foreach (int id in new[] { CardId.Sharna, CardId.Kulshe, CardId.Squeeze })
                        if (state.Has(id) && state.Available(id))
                            yield return new Move(MoonAction.Discard, id);
                }
                if (useSpell && state.CanBanish && state.Has(CardId.SacredSwordOfSevenStars) && state.Deck >= 4)
                {
                    foreach (int id in state.Hand.Distinct().Where(id => MoonMonsters.Contains(id)))
                        if (state.Hand.Count(c => c == id) > 1 || (id == CardId.Lapi && !state.City && !state.Has(CardId.City)))
                            yield return new Move(MoonAction.Sword, CardId.SacredSwordOfSevenStars, id);
                    for (int i = 0; i < state.Field.Length; ++i)
                        if (state.Field[i].Seven && !state.Field[i].Live)
                            yield return new Move(MoonAction.Sword, CardId.SacredSwordOfSevenStars, state.Field[i].Id, 1 << i);
                }
                if (useSpell && state.CanBanish && state.Top == 0 && state.Deck > 15 && state.Has(CardId.PotOfDesires) &&
                    state.Available(CardId.PotOfDesires) && state.HandTax == 0)
                    yield return new Move(MoonAction.Desires, CardId.PotOfDesires);
            }

            if (state.SpecialLeft <= 0)
                yield break;
            if (space && state.Has(CardId.Cielo) && !state.Save && !state.DrawReady && !state.Has(CardId.City))
            {
                // After a spent Normal Summon, the last Carol in hand can
                // pay for Cielo to complete a Rank 7 even if the draw failed.
                // Refusing a tribute prompt alone does not spend the Normal.
                bool spareCarol = state.NormalUsed && state.SpecialLeft >= 2 && state.Field.Count(b => b.Seven) == 1 &&
                    (state.Emz && !state.Protected && state.Field.Any(b => b.Seven && b.Moon) && state.Extra.Contains(CardId.NoMoreBets) ||
                    !state.Controls(CardId.Jackpot) && state.Extra.Contains(CardId.Jackpot));
                foreach (int id in state.Hand.Distinct())
                {
                    if (state.Hand.Count(c => c == id) > 1 || id == CardId.Carol && spareCarol ||
                        (id != CardId.Cielo && id != CardId.Carol &&
                        id != CardId.Stars && id != CardId.BrightLights && id != CardId.FallenVirtuous))
                        yield return new Move(MoonAction.Cielo, CardId.Cielo, id);
                }
            }

            int sevens = 0;
            int moons = 0;
            for (int i = 0; i < state.Field.Length; ++i)
            {
                if (!state.Field[i].Seven)
                    continue;
                sevens |= 1 << i;
                if (state.Field[i].Moon)
                    moons |= 1 << i;
            }
            if (sevens == 0)
                yield break;
            // Each subset competes separately. A live Cielo or Lapi left behind
            // can be more valuable than keeping the highest printed ATK.
            for (int mask = sevens; mask > 0; mask = (mask - 1) & sevens)
            {
                int count = 0;
                for (int bits = mask; bits != 0; bits &= bits - 1)
                    ++count;
                // Showdown permits 2+ materials. A third distinct name can
                // make five with two known attachments. A third copy can
                // instead supply immediate LP loss. Compare every subset.
                if (count >= 2 && state.Extra.Contains(ExpansionCardId.Showdown))
                    yield return new Move(MoonAction.Overlay, ExpansionCardId.Showdown, 0, mask);
                if (count == 2)
                {
                    if (state.Emz && !state.Protected && (mask & moons) == mask && state.Extra.Contains(CardId.NoMoreBets))
                        yield return new Move(MoonAction.Overlay, CardId.NoMoreBets, 0, mask);
                    if (state.Extra.Contains(CardId.Jackpot) && !state.Controls(CardId.Jackpot))
                        yield return new Move(MoonAction.Overlay, CardId.Jackpot, 0, mask);
                    if ((state.GraveTarget || state.Climb && state.Monsters == 0) && state.Extra.Contains(CardId.Gradielle))
                        yield return new Move(MoonAction.Overlay, CardId.Gradielle, 0, mask);
                }
                if (count == 3)
                {
                    if (!state.LightOnly && state.Extra.Contains(CardId.AriseHeart) && !state.Controls(CardId.AriseHeart))
                        yield return new Move(MoonAction.Overlay, CardId.AriseHeart, 0, mask);
                    if (state.Monsters >= 3 && state.Extra.Contains(CardId.Ptolemy))
                        yield return new Move(MoonAction.Overlay, CardId.Ptolemy, 0, mask);
                }
            }
        }

        private static void OverlayMoon(Position state, Move move)
        {
            int id = move.Source;
            if (id == ExpansionCardId.Showdown)
                state.Attached = state.Field.Where((b, i) => (move.Materials & (1 << i)) != 0).Select(b => b.Id).ToArray();
            int count = 0;
            for (int i = 0; i < state.Field.Length; ++i)
                if ((move.Materials & (1 << i)) != 0)
                {
                    state.Field[i] = new Body();
                    ++count;
                }
            int slot = state.Space();
            int attack = 2700;
            bool live = (state.Negated & Bit(id)) == 0;
            if (id == ExpansionCardId.Showdown)
            {
                attack = 2100;
                state.OneSided = true;
                state.ShowdownSpent = !live;
                state.HostIndex = slot;
            }
            if (id == CardId.NoMoreBets)
            {
                slot = 5;
                state.Emz = false;
                state.OneSided = true;
                state.Protected = live;
                state.DrawLocked = false;
                attack = 2100;
            }
            if (id == CardId.Jackpot)
            {
                attack = state.Monsters > 0 ? 0 : 1400;
                if (live && !state.JackpotUsed && !state.FieldReturnsBlocked &&
                    state.Monsters + state.Backrow > state.ProtectedFromEffects)
                {
                    int detach = state.Attack() + state.ProjectedAttack(attack) >= state.Life ||
                        (state.Battle && state.Monsters == 0 && state.Backrow == 2) ? 2 : 1;
                    // JACKPOT chooses on resolution without targeting. It
                    // can return Hypernova, but cannot bypass an active
                    // immunity to activated effects.
                    int exposed = state.Monsters - state.ProtectedFromEffects;
                    detach = Math.Min(detach, exposed + state.Backrow);
                    state.JackpotUsed = true;
                    count -= detach;
                    // Dis Pater negates the link by returning our banished
                    // card. Removing JACKPOT with Fallen cannot dodge it.
                    // Returning their own card only destroys the monster.
                    // This material mask has already left the field. Only a
                    // remaining Spellcaster keeps Fallen live under Village.
                    bool village = state.Village && state.Monsters > 0 && !state.Field.Any(b => b.Caster);
                    if (state.Negate || village || state.DisPater && state.OwnBanished)
                    {
                        if (!state.Negate && !village)
                            state.DisPater = false;
                        state.Exposure += 100;
                        detach = 0;
                    }
                    int removed = Math.Min(detach, exposed);
                    state.Monsters -= removed;
                    state.Untargetable = Math.Max(state.ProtectedFromEffects, state.Untargetable - removed);
                    state.Backrow -= detach - removed;
                    if (state.ReturnZone == 1 && removed > 0 || state.ReturnZone == 2 && detach > removed)
                        state.ReturnZone = 0;
                }
                else if (state.Climb && !state.RankOnly && state.SpecialLeft >= 3 && state.Monsters == 0)
                {
                    // A fresh Xyz can carry Irisfil's battle boost to Howling.
                    // Only price the extension here. The first step remains Jackpot.
                    if (state.Attack() + state.ProjectedAttack(5300) >= state.Life)
                        state.Exposure -= 150;
                }
            }
            if (id == CardId.Gradielle && state.Climb && !state.RankOnly && state.SpecialLeft >= 3 &&
                state.Monsters + state.Backrow == 0 && state.ExtraTax == 0)
            {
                // With no opposing target, spend the fresh Rank 7 on the
                // Photon ladder and keep Jackpot available for a later break.
                state.Climb = false;
                state.Exposure -= state.Attack() + state.ProjectedAttack(5300) >= state.Life ? 180 : 62;
            }
            if (id == CardId.AriseHeart)
            {
                attack = 3000;
                state.Redirect |= live;
            }
            if (id == CardId.Ptolemy && live)
            {
                // Ptolemy targets exactly as many monsters as it detaches.
                // Keep both the unspent material and the real blocker.
                int detach = Math.Min(count, Math.Max(0, state.Monsters - state.Untargetable));
                if (state.ReturnZone == 1 && detach > 0)
                    state.ReturnZone = 0;
                state.Monsters -= detach;
                count -= detach;
                if (state.Monsters == state.Untargetable && state.Untargetable == state.ProtectedPower.Length)
                    state.Defenders = state.ProtectedPower;
            }
            state.Field[slot] = new Body
            {
                Id = id, Attack = state.ProjectedAttack(attack), Materials = count, Live = live, Caster = id == CardId.NoMoreBets || id == ExpansionCardId.Showdown
            };
            state.Extra.Remove(id);
            ++state.Summons;
            --state.SpecialLeft;
            state.Exposure += 36 * state.ExtraTax;
        }

        private static Position Resolve(Position source, Move move)
        {
            Position state = source.Copy();
            int id = move.Source;
            if (move.Action == MoonAction.StarsDraw || move.Action == MoonAction.LightsDraw ||
                move.Action == MoonAction.Sword || move.Action == MoonAction.Desires)
                state.OwnBanished = true;
            switch (move.Action)
            {
                case MoonAction.BattleStart:
                    ProjectBattle(state);
                    break;
                case MoonAction.SetTwinkle:
                case MoonAction.Twinkle:
                    if (move.Action == MoonAction.SetTwinkle)
                    {
                        --state.SetTwinkling;
                        ++state.FreeSpells;
                    }
                    else
                        state.Hand.Remove(id);
                    state.TwinklingUsed |= move.Choice;
                    // A protected target cannot respond, but a second
                    // independent negate can. Forecast that exchange without
                    // awarding a draw or removal, then reobserve the chain.
                    if (state.SpellAnswers == 2 && state.ReturnZone != 0 &&
                        (state.SetTwinkling > 0 || state.Has(ExpansionCardId.Twinkling)))
                    {
                        --state.SpellAnswers;
                        break;
                    }
                    if (move.Choice == 2)
                    {
                        if (move.Materials == 1)
                            --state.Monsters;
                        else
                            --state.Backrow;
                        // Removing an active summon restriction happens
                        // before the draw, so its reveal can now be live.
                        state.SpecialLeft = Math.Max(state.SpecialLeft, state.SpecialsAfterReturn);
                        state.Negate = state.NegateAfterReturn;
                        state.DisPater = state.DisPaterAfterReturn;
                        state.ReturnZone = 0;
                    }
                    else
                    {
                        --state.Deck;
                        ++state.Unknown;
                    }
                    DrawOne(state);
                    break;
                case MoonAction.Overlay:
                    OverlayMoon(state, move);
                    break;
                case MoonAction.Normal:
                    state.Hand.Remove(id);
                    state.Normal = false;
                    state.NormalUsed = true;
                    SummonBody(state, id, true);
                    break;
                case MoonAction.Cielo:
                    state.Hand.Remove(id);
                    state.Hand.Remove(move.Choice);
                    ++state.Deck;
                    if (MoonMonsters.Contains(move.Choice))
                        state.Targets.Add(move.Choice);
                    SummonBody(state, id, false);
                    break;
                case MoonAction.City:
                    state.Hand.Remove(id);
                    state.City = state.DrawReady = true;
                    --state.FreeSpells;
                    break;
                case MoonAction.Exchange:
                case MoonAction.Redraw:
                    state.DrawReady = false;
                    state.CitySpent = true;
                    if (move.Choice != 0)
                    {
                        state.Hand.Remove(move.Choice);
                        if (move.Action == MoonAction.Redraw)
                        {
                            SummonBody(state, move.Choice, false);
                            break;
                        }
                        ++state.Deck;
                    }
                    DrawOne(state);
                    break;
                case MoonAction.Goods:
                    state.Hand.Remove(id);
                    --state.Deck;
                    state.Targets.Remove(move.Choice);
                    if (move.Choice == CardId.BrightLights)
                        ++state.Lights;
                    else
                        ++state.Stars;
                    break;
                case MoonAction.Reserve:
                case MoonAction.Stack:
                    state.Reserved = move.Action == MoonAction.Reserve;
                    state.Hand.Remove(id);
                    state.Stacked |= Bit(move.Choice);
                    state.Top = move.Choice;
                    if (!state.Redirect)
                        ++state.Stars;
                    break;
                case MoonAction.StarsDraw:
                    --state.Stars;
                    if (!state.OneSided)
                        state.Exposure += 6;
                    DrawOne(state);
                    break;
                case MoonAction.LightsDraw:
                case MoonAction.FieldDraw:
                case MoonAction.Discard:
                    if (move.Action == MoonAction.LightsDraw)
                        --state.Lights;
                    if (move.Action == MoonAction.Discard)
                        state.Hand.Remove(id);
                    state.Used |= Bit(id);
                    DrawOne(state);
                    break;
                case MoonAction.Detach:
                    for (int i = 5; i < state.Field.Length; ++i)
                        if (state.Field[i].Id == id)
                            --state.Field[i].Materials;
                    state.DrawLocked = true;
                    DrawOne(state);
                    break;
                case MoonAction.Sword:
                    state.Hand.Remove(id);
                    if (move.Materials == 0)
                        state.Hand.Remove(move.Choice);
                    else
                        for (int i = 0; i < state.Field.Length; ++i)
                            if (move.Materials == 1 << i)
                                state.Field[i] = new Body();
                    DrawOne(state);
                    DrawOne(state);
                    break;
                case MoonAction.Desires:
                    state.Hand.Remove(id);
                    state.Used |= Bit(id);
                    state.Deck -= 10;
                    state.Targets.Clear();
                    DrawOne(state);
                    DrawOne(state);
                    break;
            }
            return state;
        }

        private static int Evaluate(Position state)
        {
            // Score stopping at every depth, including the root. Unknown cards
            // have hand value only. A reserved Lapi pair is a live interruption.
            int score = state.Unknown * 8 + (state.City ? 11 : 0) + (state.Trap ? 14 : 0);
            foreach (int id in state.Hand)
            {
                if (id == CardId.BrightLights || id == CardId.FallenVirtuous)
                    score += 14;
                else if (id == CardId.Nibiru)
                    score += state.Monsters >= 2 ? 14 : 8;
                else if (id == CardId.AshBlossom || id == CardId.Veiler || id == CardId.GhostOgre)
                    score += 10;
                else if (id == CardId.Carol || id == CardId.Stars || id == CardId.Cielo)
                    score += 6;
                else if (id == CardId.Squeeze)
                    score += state.Protected ? 10 : 5;
                else
                    score += 3;
            }
            int sevens = 0;
            bool lapi = false;
            foreach (Body b in state.Field)
            {
                if (b.Seven)
                {
                    ++sevens;
                    score += b.Live ? 11 : 5;
                    if (b.Live && b.Id == CardId.Cielo)
                        score += state.Available(CardId.Cielo) && state.Draw ? 6 : 1;
                    if (b.Live && b.Id == CardId.Lapi)
                        lapi = true;
                }
                if (!b.Live)
                    continue;
                if (b.Id == CardId.NoMoreBets)
                    score += state.Protected ? 65 + b.Materials * 2 : 14;
                if (b.Id == ExpansionCardId.Showdown)
                    score += 21 + b.Materials * 2;
                if (b.Id == CardId.Jackpot)
                    score += 28 + b.Materials * 5;
                if (b.Id == CardId.AriseHeart)
                    score += state.Urgent ? 50 : 81;
                if (b.Id == CardId.Ptolemy)
                    score += 31;
                if (b.Id == CardId.Gradielle)
                    score += state.GraveTarget ? 32 : 20;
            }
            if (lapi && sevens >= 2 && state.Extra.Contains(CardId.Jackpot))
                score += ReserveLapi(state) ? 67 : 20;
            if (state.Lights > 0 && state.Available(CardId.BrightLights) && state.CanBanish)
                score += 5;
            if (state.Stars > 0 && state.OneSided && state.CanBanish)
                score += 3;
            if (state.Top != 0 && !state.City)
                score += state.Reserved ? 31 : 4;
            int attack = state.Battle ? state.Attack() : 0;
            if (state.Settled)
                score += state.FinishScore;
            else if (state.Monsters == 0 && state.Battle)
            {
                score += attack / 350;
                if (attack >= state.Life && state.Life > 0 && !state.LiveSweep && !state.NoBattleDamage)
                    score += 1000;
            }
            int blocker = state.Urgent ? 46 : 13;
            score -= state.Monsters * blocker + state.Backrow * (state.Urgent ? 34 : 11);
            if (state.Summons >= 5 && !state.Protected)
                score -= 11;
            if (state.Deck <= 3)
                score -= 14 * (4 - state.Deck);
            return score - state.Exposure;
        }

        // Break equivalent end boards in favor of a free, interruptible action
        // before a paid one. City can put a held Lapi on top without a discard.
        private static int OrderValue(Position root, Move step)
        {
            if (step.Source == ExpansionCardId.Twinkling)
            {
                if (root.SpellAnswers == 2 && root.TwinklingUsed == 0 && root.ReturnZone != 0 &&
                    root.SetTwinkling + root.Hand.Count(id => id == ExpansionCardId.Twinkling) >= 2 && root.Deck > 2)
                    return step.Choice == 1 ? 17 : -8;
                return step.Choice == 2 ? 9 : 2;
            }
            if (step.Action == MoonAction.Goods && root.Has(CardId.Stars) && step.Choice == CardId.BrightLights)
                return 16;
            if (step.Action == MoonAction.LightsDraw && root.Top != 0 && !root.OneSided)
                return 11;
            if (step.Action == MoonAction.Overlay && step.Source == CardId.NoMoreBets && root.Summons >= 2 &&
                !root.Urgent && (!root.Battle || root.Monsters > 0) && !root.Protected)
                return 22;
            if (step.Action == MoonAction.Sword && root.Top == 0 && root.Hand.Count(c => c == step.Choice) > 1)
                return 7;
            if (step.Action == MoonAction.City || (step.Action == MoonAction.Redraw && step.Choice != 0))
                return 5;
            if (step.Action == MoonAction.Stack)
            {
                if (root.Monsters > root.Untargetable && step.Choice == CardId.Sharna ||
                    root.CanReturnBackrow && step.Choice == CardId.Kulshe)
                    return 8;
                if (root.Protected && !root.Trap && !root.Has(CardId.BrightLights) && step.Choice == CardId.BrightLights)
                    return 7;
                if (step.Choice == CardId.Lapi && (root.Has(CardId.Cielo) || !root.Available(CardId.Cielo)))
                    return 7;
                if (step.Choice == CardId.Cielo && !root.Controls(CardId.Cielo))
                    return 6;
                return 4;
            }
            if (step.Action == MoonAction.Normal)
                return root.Top == 0 ? 2 : 5;
            if (step.Action == MoonAction.FieldDraw || step.Action == MoonAction.LightsDraw)
                return 3;
            if (step.Action == MoonAction.Cielo || step.Action == MoonAction.Discard)
                return -1;
            return 0;
        }

        // Showdown only sees the identities already attached, hand cards and
        // a top card placed there by our own Stars. The second top card is
        // always unknown until the engine actually overlays it.
        private sealed class BattleWindow
        {
            public int Life, Attack, OtherAttack, Top, Deck;
            public bool Own, NoBattleDamage;
            public int[] Defenders, Attached;
        }

        private struct BattleChoice
        {
            public int Mode, First, Second, Cost, Value, Damage;
            public int HandCount { get { return Second != 0 ? 2 : First != 0 ? 1 : 0; } }
        }

        // Positive = attack position, negative = defence. Zero is unknown.
        // Shift printed values by one so that zero ATK is still public.
        private static int DefenderPower(ClientCard c)
        {
            return !c.IsFaceup() ? 0 : c.IsAttack() ? 1 + Math.Max(0, c.Attack) : -1 - Math.Max(0, c.Defense);
        }

        private int[] VisibleDefenders()
        {
            return Enemy.GetMonsters().Select(DefenderPower)
                .OrderBy(v => v == 0 ? int.MaxValue : v < 0 ? 100000 + Math.Abs(v) : v).ToArray();
        }

        private static bool MoonName(int id)
        {
            return MoonMonsters.Contains(id) || id == CardId.BrightLights || id == ExpansionCardId.Twinkling ||
                id == CardId.Stars || id == CardId.City || id == ExpansionCardId.Showdown ||
                id == CardId.Jackpot || id == CardId.NoMoreBets;
        }

        private static bool PrintedSeven(int id)
        {
            if (MoonMonsters.Contains(id))
                return true;
            if (id <= 0 || MoonName(id))
                return false;
            var data = YGOSharp.OCGWrapper.NamedCard.Get(id);
            return data != null && data.Level == 7 && data.HasType(CardType.Monster) &&
                !data.HasType(CardType.Xyz | CardType.Link);
        }

        private static int DetachModes(IList<int> cards)
        {
            int mask = 0, levels = 0, names = 0;
            for (int i = 0; i < cards.Count; ++i)
            {
                int id = cards[i];
                if (id <= 0)
                    continue;
                if (levels < 2 && PrintedSeven(id) && ++levels == 2)
                    mask |= 1;
                int copies = 1;
                for (int j = 0; j < i; ++j)
                    if (cards[j] == id)
                        ++copies;
                if (copies == 3)
                    mask |= 2;
                if (copies == 1 && MoonName(id) && ++names == 5)
                    mask |= 4;
            }
            return mask;
        }

        private static BattleChoice CompareModes(BattleWindow board, int mask)
        {
            var best = new BattleChoice { Value = int.MinValue };
            for (int mode = 0; mode <= 5; ++mode)
            {
                if (mode == 1 || mode == 2 || mode >= 3 && (mask & (1 << (mode - 3))) == 0)
                    continue;
                int power = board.Attack <= 0 ? 0 : mode == 5 ? 5000 : mode == 3 ? 2 * board.Attack : board.Attack;
                int attacks = power == 0 || !board.Own || board.NoBattleDamage ? 0 : mode == 5 ? 5 : 1;
                // The three-of-a-kind effect uses Duel.SetLP, so damage
                // prevention changes only the contribution from attacks.
                int damage = mode == 4 ? 3000 : 0;
                int cleared = 0;
                bool protects = false;
                foreach (int defender in board.Defenders)
                {
                    if (!board.Own && defender > board.Attack && defender <= power && board.Attack > 0)
                        protects = true;
                    if (attacks == 0 || defender == 0 || Math.Abs(defender) > power)
                        continue;
                    if (defender > 0)
                        damage += power + 1 - defender;
                    --attacks;
                    ++cleared;
                }
                if (board.Own && !board.NoBattleDamage && cleared == board.Defenders.Length)
                    damage += power * attacks + board.OtherAttack;
                bool win = board.Life > 0 && damage >= board.Life;
                int value = (win ? 1100 : damage / 70) + cleared * 30 + (protects ? 70 : 0);
                if (mode == 4 && board.Life > 0 && board.Life <= 3000)
                    value += 90;
                if (mode == 3 && board.Own && !board.NoBattleDamage && power > 0 && !win)
                    value += 5;
                value -= mode == 5 ? 5 : mode == 4 ? 3 : mode == 3 ? 2 : 0;
                if (value > best.Value)
                    best = new BattleChoice { Mode = mode, Value = value, Damage = damage };
            }
            return best;
        }

        private static int HandCost(int id, IList<int> hand)
        {
            if (hand.Count(other => other == id) > 1)
                return 6;
            if (id == CardId.BrightLights || id == CardId.Stars || id == ExpansionCardId.Twinkling || id == CardId.Carol)
                return 16;
            return id == CardId.Lapi || id == CardId.City ? 8 : 11;
        }

        private static BattleChoice AttachPlan(BattleWindow board, IList<int> hand, int min, int max)
        {
            var best = new BattleChoice { Value = int.MinValue };
            var pool = new List<int>(board.Attached);
            int start = pool.Count;
            pool.Add(0);
            pool.Add(0);
            // -1 represents a deck attachment. With one hand card, only
            // the first deck attachment is needed. Avoid symmetric pairs.
            for (int i = -1; i < hand.Count; ++i)
            {
                for (int j = i; j < hand.Count; ++j)
                {
                    if (i >= 0 && i == j)
                        continue;
                    int count = i >= 0 ? 2 : j >= 0 ? 1 : 0;
                    if (count < min || count > max || board.Deck < 2 - count)
                        continue;
                    pool[start] = i >= 0 ? hand[i] : board.Top;
                    pool[start + 1] = j >= 0 ? hand[j] : 0;
                    BattleChoice move = CompareModes(board, DetachModes(pool));
                    move.First = i >= 0 ? hand[i] : j >= 0 ? hand[j] : 0;
                    move.Second = i >= 0 ? hand[j] : 0;
                    if (move.First != 0)
                        move.Cost += HandCost(move.First, hand);
                    if (move.Second != 0)
                        move.Cost += HandCost(move.Second, hand);
                    if (board.Deck == 2 - count && (move.Damage < board.Life || board.Life <= 0))
                        move.Cost += 180;
                    if (move.Value - move.Cost > best.Value - best.Cost)
                        best = move;
                }
            }
            return best;
        }

        private BattleWindow CurrentBattle(ClientCard host)
        {
            return new BattleWindow
            {
                Own = OwnTurn, NoBattleDamage = DamagePrevented, Attack = host.IsAttack() && !_wipe ? Math.Max(0, host.Attack) : 0,
                OtherAttack = _wipe ? 0 : Bot.GetFaceupMonsters().Where(c => c != host && c.IsAttack() && !c.Attacked)
                    .Sum(c => Math.Max(0, c.Attack)),
                Defenders = VisibleDefenders(), Life = Enemy.LifePoints,
                Top = _knownTop, Deck = Bot.Deck.Count, Attached = host.Overlays.ToArray()
            };
        }

        private static void ProjectBattle(Position state)
        {
            int index = state.HostIndex;
            Body host = state.Field[index];
            var board = new BattleWindow
            {
                Own = true, Life = state.Life, NoBattleDamage = state.NoBattleDamage, Attack = state.Wipe ? 0 : host.Attack,
                OtherAttack = state.Attack() - host.Attack, Deck = state.Deck, Top = state.Top,
                Attached = state.Attached,
                // Removal may have changed the field. Retain the strongest
                // blockers when a future target is not yet known.
                Defenders = state.Defenders.Skip(Math.Max(0, state.Defenders.Length - state.Monsters)).ToArray()
            };
            BattleChoice move = AttachPlan(board, state.Hand, 0, 2);
            state.Settled = true;
            state.ShowdownSpent = true;
            if (move.Value - move.Cost <= 0)
                return;
            var pool = new List<int>(state.Attached);
            if (move.HandCount < 2)
            {
                state.Deck -= 2 - move.HandCount;
                pool.Add(state.Top);
                state.Top = 0;
                if (move.HandCount == 0)
                    pool.Add(0);
            }
            if (move.HandCount > 0)
            {
                state.Hand.Remove(move.First);
                pool.Add(move.First);
            }
            if (move.HandCount == 2)
            {
                state.Hand.Remove(move.Second);
                pool.Add(move.Second);
            }
            if (move.Mode == 3)
                host.Attack *= 2;
            if (move.Mode == 4)
                state.Life = Math.Max(0, state.Life - 3000);
            if (move.Mode == 5)
                host.Attack = 5000;
            foreach (int id in DetachNames(pool, move.Mode))
            {
                pool.Remove(id);
                if (!state.Redirect && id == CardId.Stars)
                    ++state.Stars;
                if (!state.Redirect && id == CardId.BrightLights)
                    ++state.Lights;
            }
            state.Attached = pool.ToArray();
            host.Materials = pool.Count;
            state.Field[index] = host;
            // The sweep is still live until an actual resolution or move
            // confirms otherwise. A hoped-for removal is not free damage.
            state.FinishScore = state.LiveSweep ? Math.Min(30, move.Value) : move.Value;
        }

        // Spend expendable pairs and send draw spells to the GY first.
        // Leave other names and duplicate trios intact for later Battle Phases.
        private static int DetachPriority(int id)
        {
            if (id == CardId.BrightLights)
                return 0;
            if (id == CardId.Stars)
                return 1;
            return PrintedSeven(id) ? 4 : 2;
        }

        private static List<int> DetachNames(IList<int> pool, int mode)
        {
            IEnumerable<int> ordered = pool.OrderBy(DetachPriority);
            if (mode == 3)
                return ordered.Where(PrintedSeven).OrderBy(id => pool.Count(other => other == id) >= 3)
                    .ThenByDescending(id => pool.Count(other => other == id)).Take(2).ToList();
            if (mode == 4)
                return ordered.GroupBy(id => id).Where(g => g.Key > 0 && g.Count() >= 3)
                    .SelectMany(g => g.Take(3)).Take(3).ToList();
            if (mode == 5)
                return ordered.Where(MoonName).Distinct().Take(5).ToList();
            return new List<int>();
        }

        private bool ShowdownWins(ClientCard host, bool turnToAttack)
        {
            if (!host.IsFaceup() || _showdownsUsed.Contains(host) || DefaultCheckWhetherCardIsNegated(host) ||
                Bot.Hand.Count + Bot.Deck.Count < 2 || Enemy.LifePoints <= 0 || LiveHypernova())
                return false;
            BattleWindow board = CurrentBattle(host);
            if (turnToAttack && !_wipe)
                board.Attack = Math.Max(0, host.Attack);
            BattleChoice line = AttachPlan(board, Bot.Hand.Select(c => c.Id).ToList(), 0, 2);
            return line.Mode != 0 && line.Damage >= board.Life;
        }

        private bool TakeShowdownWin()
        {
            return CanAttack && OpenChain && Bot.GetFaceupMonsters().Any(c => c.IsCode(ExpansionCardId.Showdown) && ShowdownWins(c, false));
        }

        private bool FaceShowdownForWin()
        {
            return CanAttack && Card.IsDefense() && ShowdownWins(Card, true);
        }

        private bool SummonShowdown()
        {
            if (HoldEngine() || !CanAttack || _wipe || !Bot.HasInExtra(ExpansionCardId.Showdown) || Card.IsDisabled())
                return false;
            var bodies = LevelSevens().Where(c => !c.HasType(CardType.Token)).ToList();
            if (bodies.Count < 2 || Bot.Hand.Count + Bot.Deck.Count < 2)
                return false;
            // Keep the bounded search's material choice when available. This
            // branch is for a late decision, disconnected tracking or timeout.
            var board = new BattleWindow
            {
                Own = true, Life = Enemy.LifePoints, NoBattleDamage = DamagePrevented, Attack = 2100, Deck = Bot.Deck.Count,
                Top = _knownTop, Defenders = VisibleDefenders(), Attached = bodies.Take(2).Select(c => c.Id).ToArray()
            };
            BattleChoice line = AttachPlan(board, Bot.Hand.Select(c => c.Id).ToList(), 0, 2);
            if (line.Mode == 0 || line.Damage < board.Life && (DrawPenalty || board.Defenders.Length > 1 ||
                bodies.Take(2).Where(c => c.IsAttack()).Sum(c => c.Attack) >= 4200))
                return false;
            AI.SelectMaterials(bodies.Take(2).ToList(), HintMsg.XyzMaterial);
            return true;
        }

        private bool ShowdownEffect()
        {
            if (Duel.Phase != DuelPhase.BattleStart || !OnField() || !Card.IsFaceup() || !Ready() ||
                _showdownsUsed.Contains(Card) || Bot.Hand.Count + Bot.Deck.Count < 2)
                return false;
            BattleChoice plan = AttachPlan(CurrentBattle(Card), Bot.Hand.Select(c => c.Id).ToList(), 0, 2);
            // Free attachments on either turn can set up five names later.
            // Avoid blind milling the last card or spending a hand card just
            // to accrue materials when no payoff is available.
            return plan.Value >= plan.Cost && (plan.Mode != 0 || plan.HandCount == 0 && Bot.Deck.Count > 2);
        }

        private ClientCard SolvingShowdown()
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            return link != null && link.ActivatePlayer == 0 && link.IsActivateCode(ExpansionCardId.Showdown)
                ? link.RelatedCard : null;
        }

        private IList<ClientCard> SelectAttachments(ClientCard host, IList<ClientCard> cards, int min, int max)
        {
            var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).Distinct().ToList();
            var choice = AttachPlan(CurrentBattle(host), hand.Select(c => c.Id).ToList(), min, Math.Min(2, max));
            var selected = new List<ClientCard>();
            foreach (int id in new[] { choice.First, choice.Second })
            {
                ClientCard picked = hand.FirstOrDefault(c => id != 0 && c.Id == id && !selected.Contains(c));
                if (picked != null)
                    selected.Add(picked);
            }
            return selected.Count >= min && selected.Count <= max ? selected : null;
        }

        private IList<ClientCard> SelectDetach(ClientCard host, IList<ClientCard> cards, int min, int max)
        {
            // The core can skip the option when only one cost is legal and
            // presents SelectSubGroup as a succession of one-card choices.
            var pool = host.Overlays.ToList();
            if (_detachMode == 0)
                _detachMode = CompareModes(CurrentBattle(host), DetachModes(pool)).Mode;
            int mode = _detachMode;
            int needed = mode == 3 ? 2 : mode == 4 ? 3 : mode == 5 ? 5 : 0;
            if (needed == 0)
                return null;
            var order = DetachNames(pool, mode);
            foreach (int id in _selectedDetach)
                order.Remove(id);
            var selected = new List<ClientCard>();
            var names = new List<int>(_selectedDetach);
            foreach (ClientCard card in cards.Distinct().OrderBy(c => !order.Contains(c.Id)).ThenBy(c => DetachPriority(c.Id)))
            {
                if (names.Count >= needed || selected.Count >= max)
                    break;
                if (mode == 3 && !PrintedSeven(card.Id) ||
                    mode == 4 && (names.Count > 0 ? names[0] != card.Id : pool.Count(id => id == card.Id) < 3) ||
                    mode == 5 && (!MoonName(card.Id) || names.Contains(card.Id)))
                    continue;
                names.Add(card.Id);
                selected.Add(card);
            }
            if (selected.Count < min)
                return null;
            _selectedDetach.AddRange(selected.Select(c => c.Id));
            return selected;
        }

        // Chixiao and similar monster-only negates cannot answer this
        // Normal Spell. Only count public, independent activation negates.
        private bool AnswersTwinkling(ClientCard card)
        {
            if (card.Location != CardLocation.MonsterZone || !card.IsFaceup() || DefaultCheckWhetherCardIsNegated(card))
                return false;
            if (card.IsCode(CardId.Baronne))
                return !_usedBaronne && !_spentBaronnes.Contains(card);
            if (card.IsCode(CardId.Dragite))
                return !_usedDragite && Enemy.Graveyard.Any(c => c.IsFaceup() &&
                    (c.HasAttribute(CardAttribute.Water) || c.Attribute == 0 && c.Data != null &&
                    (c.Data.Attribute & (int)CardAttribute.Water) != 0));
            if (card.IsCode(CardId.Infinity))
                return card.OverlayCount > 0 && !_spentInfinities.Contains(card);
            return card.IsCode(CardId.Herald);
        }

        private int PublicSpellAnswers()
        {
            // Baronne and Dragite each share a name limit. Infinity uses
            // each individual copy, and Herald tributes itself as its cost.
            return Enemy.GetFaceupMonsters().Where(AnswersTwinkling).GroupBy(c => c.Id)
                .Sum(g => g.Key == CardId.Baronne || g.Key == CardId.Dragite ? 1 : g.Count());
        }

        private ClientCard TwinklingTarget(IEnumerable<ClientCard> cards)
        {
            // A face-down opponent card is only an occupied zone. Rank its
            // location without consulting any identity or printed property.
            return Unreserved(cards).Where(c => c.Controller == 1 && c.IsOnField() &&
                (!c.IsFaceup() || !c.HasType(CardType.Token) && !BlocksTargeting(c) && !c.IsShouldNotBeSpellTrapTarget()))
                .OrderByDescending(AnswersTwinkling).ThenByDescending(ThreatValue).FirstOrDefault();
        }

        private int TwinklingMode()
        {
            bool canReturn = (_twinklingSpent & 2) == 0 && Bot.Deck.Count > 0 &&
                TwinklingTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null;
            if (canReturn && _twinklingSpent == 0 && Bot.Deck.Count > 2 && PublicSpellAnswers() == 2 &&
                Bot.Hand.Count(c => c.IsCode(ExpansionCardId.Twinkling)) +
                Bot.GetSpells().Count(c => c.IsFacedown() && c.IsCode(ExpansionCardId.Twinkling)) >= 2)
                return 1;
            return canReturn ? 2 : (_twinklingSpent & 1) == 0 && Bot.Deck.Count >= 2 ? 1 : 0;
        }

        private bool TwinklingEffect()
        {
            if (!Ready() || !OwnTurn || !OpenChain || !_enemyMonsterEffect || _addedWithoutDraw ||
                !DefaultCheckWhetherBotCanDraw() || Card.Location != CardLocation.Hand &&
                !(Card.Location == CardLocation.SpellZone && Card.IsFacedown()))
                return false;
            _twinklingMode = TwinklingMode();
            return _twinklingMode > 0 && Bot.Deck.Count > (_twinklingMode == 2 ? 1 : 2);
        }

        private bool IdleWindow()
        {
            return _modelReady && Bot.DeckTrackingActive && OwnTurn && OpenChain &&
                Duel.SolvingChainIndex == 0 && !AI.SelectingEffectYn && CurrentTiming == -1 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) && Duel.MainPhase != null;
        }

        private MoonAction Describe(ExecutorType type, ClientCard card, int desc)
        {
            if (card == null || card.Controller != 0)
                return MoonAction.Hold;
            bool hand = card.Location == CardLocation.Hand;
            bool grave = card.Location == CardLocation.Grave;
            bool spell = card.Location == CardLocation.SpellZone;
            bool monster = card.Location == CardLocation.MonsterZone;
            if (type == ExecutorType.Summon)
                return hand && card.IsCode(CardId.Carol) ? MoonAction.Normal : MoonAction.Hold;
            if (type == ExecutorType.SpSummon)
                return card.Location == CardLocation.Extra && card.IsCode(CardId.NoMoreBets, CardId.Jackpot,
                    CardId.Ptolemy, CardId.Gradielle, CardId.AriseHeart, ExpansionCardId.Showdown) ? MoonAction.Overlay : MoonAction.Hold;
            if (type != ExecutorType.Activate)
                return MoonAction.Hold;
            int id = card.Id;
            if (id == ExpansionCardId.Twinkling && (desc == 0 || desc == -1 || desc == Util.GetStringId(id, 0)))
                return hand ? MoonAction.Twinkle : spell && card.IsFacedown() ? MoonAction.SetTwinkle : MoonAction.Hold;
            if (id == CardId.Cielo)
            {
                if (hand && desc == Util.GetStringId(id, 1))
                    return MoonAction.Cielo;
                if (monster && desc == Util.GetStringId(id, 2))
                    return MoonAction.FieldDraw;
            }
            if (monster && id == CardId.NoMoreBets && desc == Util.GetStringId(id, 2))
                return MoonAction.Detach;
            if (hand && card.IsCode(CardId.Sharna, CardId.Kulshe) && desc == Util.GetStringId(id, 2))
                return MoonAction.Discard;
            if (hand && id == CardId.Squeeze && desc == Util.GetStringId(id, 0))
                return MoonAction.Discard;
            if (grave && id == CardId.BrightLights && desc == Util.GetStringId(id, 1))
                return MoonAction.LightsDraw;
            if (id == CardId.Stars)
            {
                if (grave && desc == Util.GetStringId(id, 1))
                    return MoonAction.StarsDraw;
                if ((hand || spell) && desc == Util.GetStringId(id, 0))
                    return MoonAction.Stack;
            }
            if (spell && card.IsFaceup() && id == CardId.City && desc == Util.GetStringId(id, 0))
                return MoonAction.Redraw;
            if ((hand || spell && card.IsFacedown()) && (desc == 0 || desc == -1))
            {
                if (id == CardId.City)
                    return MoonAction.City;
                if (id == CardId.SacredSwordOfSevenStars)
                    return MoonAction.Sword;
                if (id == CardId.FoolishBurialGoods)
                    return MoonAction.Goods;
                if (id == CardId.PotOfDesires)
                    return MoonAction.Desires;
            }
            return MoonAction.Hold;
        }

        private static long Key(MoonAction action, int id)
        {
            if (action == MoonAction.Exchange)
                action = MoonAction.Redraw;
            if (action == MoonAction.Reserve)
                action = MoonAction.Stack;
            return ((long)action << 32) | (uint)id;
        }

        private bool Usable(ClientCard card)
        {
            return !DefaultCheckWhetherCardIsNegated(card) &&
                (!(card.IsSpell() || card.IsTrap()) || card.Location == CardLocation.Grave ||
                    !DefaultCheckWhetherSpellActivateWillBeNegated(card));
        }

        private HashSet<long> Offers(MainPhase main)
        {
            var result = new HashSet<long>();
            for (int i = 0; i < main.ActivableCards.Count; ++i)
            {
                ClientCard card = main.ActivableCards[i];
                MoonAction kind = Describe(ExecutorType.Activate, card, main.ActivableDescs[i]);
                if (kind != MoonAction.Hold && Usable(card) && OnPreActivate(card))
                    result.Add(Key(kind, card.Id));
            }
            foreach (ClientCard card in main.SummonableCards)
                if (Describe(ExecutorType.Summon, card, -1) == MoonAction.Normal)
                    result.Add(Key(MoonAction.Normal, card.Id));
            foreach (ClientCard card in main.SpecialSummonableCards)
                if (Describe(ExecutorType.SpSummon, card, -1) == MoonAction.Overlay)
                    result.Add(Key(MoonAction.Overlay, card.Id));
            return result;
        }

        private static Forecast Search(Position root, HashSet<long> offers, Stopwatch clock, CancellationToken token)
        {
            const int maxNodes = 720;
            const int depthLimit = 6;
            const int width = 18;
            const int candidateLimit = 144;
            var best = new Forecast { Score = Evaluate(root), End = root };
            if (root.Battle && root.Monsters + root.Backrow == 0 && root.Life > 0 && root.Attack() >= root.Life)
                return best;
            var frontier = new List<Forecast> { best };
            int generated = 0;
            for (int depth = 0; depth < depthLimit && frontier.Count > 0; ++depth)
            {
                var candidates = new List<Forecast>(candidateLimit);
                foreach (Forecast node in frontier)
                {
                    if (candidates.Count >= candidateLimit)
                        break;
                    foreach (Move step in Expand(node.End))
                    {
                        if (clock.ElapsedMilliseconds >= SearchMilliseconds || generated >= maxNodes || token.IsCancellationRequested)
                            return token.IsCancellationRequested || generated == 0 ? null : best;
                        if (depth == 0 && !offers.Contains(Key(step.Action, step.Source)))
                            continue;
                        if ((node.End.Negated & Bit(step.Source)) != 0 && step.Action != MoonAction.Normal && step.Action != MoonAction.Overlay)
                            continue;
                        Position end = Resolve(node.End, step);
                        ++generated;
                        Move first = depth == 0 ? step : node.First;
                        int value = Evaluate(end) + OrderValue(root, first) - depth;
                        var candidate = new Forecast
                        {
                            First = first, After = depth == 0 ? end : node.After, End = end, Score = value
                        };
                        if (value > best.Score)
                            best = candidate;
                        candidates.Add(candidate);
                        if (candidates.Count >= candidateLimit)
                            break;
                    }
                }
                // Nodes retain just the first outcome and the frontier state.
                if (clock.ElapsedMilliseconds >= SearchMilliseconds || generated >= maxNodes || token.IsCancellationRequested)
                    break;
                frontier = candidates.OrderByDescending(c => c.Score).Take(width).ToList();
            }
            if (generated == 0 && clock.ElapsedMilliseconds >= SearchMilliseconds)
                return null;
            return token.IsCancellationRequested ? null : best;
        }

        private const int SearchMilliseconds = 80;

        private Forecast ChooseLine(MainPhase main)
        {
            var clock = Stopwatch.StartNew();
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_disconnect.Token))
            {
                budget.CancelAfter(SearchMilliseconds);
                bool entered = false;
                try
                {
                    entered = SearchSlots.Wait(Math.Max(0, SearchMilliseconds - (int)clock.ElapsedMilliseconds), budget.Token);
                    if (!entered || clock.ElapsedMilliseconds >= SearchMilliseconds)
                        return null;
                    Position root = Capture();
                    if (_prediction != null && !AsExpected(_prediction, root))
                        Logger.DebugWriteLine("RaiseMoon: observed position changed, rebuilding from the current offers.");
                    _prediction = null;
                    _pendingSource = null;
                    HashSet<long> offers = Offers(main);
                    if (offers.Count == 0 || clock.ElapsedMilliseconds >= SearchMilliseconds)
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
            return expected.Wipe == observed.Wipe && expected.Top == observed.Top && expected.Deck == observed.Deck &&
                expected.Stars == observed.Stars && expected.Lights == observed.Lights &&
                expected.LightOnly == observed.LightOnly && expected.RankOnly == observed.RankOnly &&
                expected.Hand.Count + expected.Unknown == observed.Hand.Count &&
                expected.Hand.GroupBy(id => id).All(g => observed.Hand.Count(id => id == g.Key) >= g.Count()) &&
                expected.Monsters == observed.Monsters && expected.Backrow == observed.Backrow &&
                expected.City == observed.City && expected.Protected == observed.Protected &&
                expected.Field.Select(b => b.Id).OrderBy(id => id).SequenceEqual(observed.Field.Select(b => b.Id).OrderBy(id => id));
        }

        private bool OfferedNow()
        {
            MainPhase main = Duel.MainPhase;
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            for (int i = 0; i < main.ActivableCards.Count; ++i)
                if (main.ActivableCards[i] == Card && main.ActivableDescs[i] == ActivateDescription)
                    return true;
            return false;
        }

        private bool TryMoonPlan()
        {
            if (!IdleWindow() || _disconnect.IsCancellationRequested)
                return false;
            MoonAction action = Describe(Type, Card, ActivateDescription);
            if (action == MoonAction.Hold || !OfferedNow())
                return false;
            if (_window != Duel.MainPhase)
            {
                _window = Duel.MainPhase;
                _decision = ChooseLine(_window);
            }
            if (_decision == null || _disconnect.IsCancellationRequested)
                return false;
            Move chosen = _decision.First;
            if (Key(action, Card.Id) != Key(chosen.Action, chosen.Source) || Type == ExecutorType.Activate && !Usable(Card))
                return false;
            if (action == MoonAction.Overlay)
            {
                var materials = new List<ClientCard>();
                for (int i = 0; i < Bot.MonsterZone.Length; ++i)
                {
                    if ((chosen.Materials & (1 << i)) == 0)
                        continue;
                    ClientCard material = Bot.MonsterZone[i];
                    if (material == null || material.Level != 7 || !material.IsFaceup() ||
                        material.HasType(CardType.Token | CardType.Xyz))
                        return false;
                    materials.Add(material);
                }
                AI.SelectMaterials(materials, HintMsg.XyzMaterial);
            }
            if (action == MoonAction.Twinkle || action == MoonAction.SetTwinkle)
                _twinklingMode = chosen.Choice;
            if (action == MoonAction.Normal)
                _carolSummon = true;
            if (action == MoonAction.Discard && chosen.Source == CardId.Squeeze)
                _squeezeSearchMode = false;
            _pendingSource = Card;
            _pendingMove = chosen;
            _prediction = _decision.After;
            Logger.DebugWriteLine("RaiseMoon: " + chosen.Action + " from " + chosen.Source + " choice " +
                chosen.Choice + " materials " + chosen.Materials + " score " + _decision.Score);
            return true;
        }

        private bool HoldEngine()
        {
            return _decision != null && _window == Duel.MainPhase && IdleWindow() &&
                Describe(Type, Card, ActivateDescription) != MoonAction.Hold && OfferedNow();
        }

        private void RetireForecast()
        {
            _prediction = null;
            _decision = null;
            _pendingSource = null;
            _window = null;
        }

        private void OnDisconnected(Exception error)
        {
            _disconnect.Cancel();
            RetireForecast();
        }

        private bool OnField()
        {
            return Card.Location == CardLocation.MonsterZone;
        }

        private bool Ready()
        {
            return !HoldEngine() && Usable(Card);
        }

        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        private bool OwnTurn { get { return Duel.Player == 0; } }
        private bool OpenChain { get { return Duel.CurrentChain.Count == 0; } }
        private bool OpponentLink { get { return !OpenChain && Duel.LastChainPlayer == 1; } }
        private bool CanDraw { get { return Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw(); } }
        private bool CanAttack { get { return OwnTurn && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1; } }
        private int FreeZones { get { return Bot.MonsterZone.Take(5).Count(c => c == null); } }
        private bool ExtraZoneOpen { get { return (Util.GetBotAvailZonesFromExtraDeck(CardType.Xyz) & Zones.ExtraMonsterZones) != 0; } }
        private bool HasBets { get { return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.NoMoreBets)); } }
        private bool ProtectedBets { get { return Bot.MonsterZone.Skip(5).Any(c => c != null && c.IsCode(CardId.NoMoreBets) && c.IsFaceup()); } }
        private bool HasMoonCaster { get { return HasBets || Bot.HasInMonstersZone(ExpansionCardId.Showdown, faceUp: true); } }
        private bool HasJackpot { get { return Bot.HasInMonstersZone(CardId.Jackpot, faceUp: true); } }
        private bool DrawPenalty { get { return OwnTurn && (_maxxC || _puruliaCount > 0); } }
        private bool SaveForOpponent { get { return DrawPenalty && Bot.HasInHandOrInSpellZone(CardId.BrightLights); } }
        private bool HoldStack
        {
            get
            {
                if (_knownTop == 0)
                    return false;
                if (DrawPenalty && (SaveForOpponent || ProtectedBets))
                    return true;
                if (!_reservedTop)
                    return false;
                // Draw on a fresh link when the summon can actually return a
                // card. Do not lose the planned top to a premature free draw.
                if (OwnTurn)
                    return true;
                return Duel.Phase != DuelPhase.End &&
                    (_knownTop == CardId.Sharna && !Enemy.GetMonsters().Any(CanReturnByTarget) ||
                    _knownTop == CardId.Kulshe && !Enemy.GetSpells().Any(CanReturnByTarget));
            }
        }
        private bool RankSevenOnly { get { return _rankSevenUntil > 0 && Duel.Turn <= _rankSevenUntil; } }

        private bool StopHandSummons()
        {
            // An optional fifth summon into a live board wipe is avoidable.
            // Hold the drawn card and first put the protected Xyz in the EMZ.
            if (OwnTurn && _summons == 4 && !ProtectedBets && ExtraZoneOpen && Bot.HasInExtra(CardId.NoMoreBets) &&
                LevelSevens().Count(c => c.HasSetcode(0x1ec) || c.IsCode(MoonMonsters)) >= 2)
                return true;
            return FreeZones == 0 || (DrawPenalty && (SaveForOpponent || _puruliaCount > 1 ||
                ProtectedBets || LevelSevens().Count >= 2 || (_maxxC && Bot.GetMonsterCount() == 0 && Bot.HasInHand(CardId.Carol))));
        }

        private bool EnemyDeployed()
        {
            return Enemy.GetMonsterCount() > 0 || Enemy.GetSpells().Any(c => c.IsFaceup());
        }

        private bool Threatened()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return Util.IsChainTarget(Card) || last.IsCode(53129443, 12580477, 53582587, CardId.Zeus) ||
                (Card.Location == CardLocation.SpellZone && last.IsCode(18144506, 19613556));
        }

        private bool IsSearch()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return last.IsCode(CardId.RunickTip, CardId.SageWithEyesOfBlue, _CardId.ReinforcementOfTheArmy,
                CardId.Terraforming, CardId.CardOfTheSoul, CardId.WishesForEyesOfBlue) || ScriptHints.Searches(last.Id);
        }

        private bool CanSet(int id)
        {
            return Bot.GetSpellCountWithoutField() < 5 && !Bot.HasInSpellZone(id) &&
                (!CanAttack || !Bot.HasAttackingMonster());
        }

        private bool SetLights()
        {
            return !TakeShowdownWin() && CanSet(CardId.BrightLights) && (Bot.HasInExtra(CardId.NoMoreBets) || Bot.HasInExtra(CardId.Jackpot) ||
                Bot.HasInExtra(ExpansionCardId.Showdown));
        }

        private bool SetFallen()
        {
            return !TakeShowdownWin() && CanSet(CardId.FallenVirtuous) && (CanSendExtraCost() || Bot.HasInGraveyard(CardId.Ecclesia));
        }

        private bool SetShield()
        {
            return Bot.GetMonsterCount() == 0 && !Bot.HasInHandOrInSpellZone(CardId.BrightLights) &&
                !Bot.HasInHand(CardId.Carol) && Bot.LifePoints <= 3000 && Bot.Hand.Count > 1;
        }

        // Keep the normal summon available if the server offered a tribute
        // procedure instead. Retry only after the number of bodies changes.
        private bool SummonCarol()
        {
            if (HoldEngine() || FreeZones == 0 || _carolRefusedAt == Bot.GetMonsterCount() ||
                (DrawPenalty && (ProtectedBets || LevelSevens().Count >= 2)))
                return false;
            _carolSummon = true;
            return true;
        }

        private bool DrawWindow()
        {
            // A draw in the middle of a chain can miss the optional "when
            // drawn" summon. Cash a threatened effect before it disappears.
            return CanDraw && (Threatened() || (OpenChain && !HoldStack && (OwnTurn || EnemyDeployed())));
        }

        private bool PreferReturnTrigger()
        {
            // A simultaneous draw can offer only one reveal. Prefer the
            // monster whose return matches an actual opposing card.
            return Card.Location == CardLocation.Hand && Effect(0) && HasReturnTarget() && Ready() && !StopHandSummons();
        }

        private bool SaveCarolForNormal()
        {
            return OwnTurn && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                !_normalUsed && !DrawPenalty && FreeZones >= 2 && _carolRefusedAt != Bot.GetMonsterCount() &&
                Bot.Hand.Count(c => c.IsCode(CardId.Carol)) == 1;
        }

        private bool PreferDrawTrigger()
        {
            // Let another offered reveal make the first Level 7. Carol can
            // still summon herself below if no other hand trigger is usable.
            if (Card.IsCode(CardId.Carol) && SaveCarolForNormal())
                return false;
            // Preserve an unlocked third material for Arise-Heart before
            // taking a LIGHT-only draw.
            if (Card.Location != CardLocation.Hand || !Effect(0) ||
                !CanDraw || HoldStack || !Ready() || StopHandSummons())
                return false;
            return _lightXyzOnly || LevelSevens().Count < 2 || !Bot.HasInExtra(CardId.AriseHeart);
        }

        private bool HasReturnTarget()
        {
            return (Card.IsCode(CardId.Sharna) ? Enemy.GetMonsters() : Enemy.GetSpells()).Any(CanReturnByTarget);
        }

        private bool ReturnOrDraw()
        {
            if (!Ready())
                return false;
            bool target = HasReturnTarget();
            if (OnField())
                return target;
            if (Card.Location != CardLocation.Hand)
                return false;
            if (Effect(0) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return !StopHandSummons() && (OwnTurn || target || HasJackpot);
            if (OwnTurn && OpenChain && target && FreeZones > 0 &&
                (Bot.HasInHand(CardId.City) || Bot.SpellZone.Any(c => c != null && c.IsFaceup() &&
                c.IsCode(CardId.City) && !_cityUsed.Contains(c) && !c.IsDisabled())))
                return false;
            return DrawWindow() && !SaveForOpponent;
        }

        private bool CieloEffect()
        {
            if (!Ready())
                return false;
            if (OnField())
                return DrawWindow();
            if (Card.Location != CardLocation.Hand || StopHandSummons())
                return false;
            if (Effect(1) && Bot.HasInHand(CardId.City) &&
                !Bot.HasInSpellZone(CardId.City) && Bot.GetSpellCountWithoutField() < 5)
                return false;
            if (Effect(1))
                return Bot.Hand.Any(c => c != Card && !c.IsCode(CardId.Carol)) ||
                    Bot.Hand.Count(c => c.IsCode(CardId.Carol)) > 1 ||
                    (Bot.Hand.Any(c => c != Card) && LevelSevens().Count == 1);
            return true;
        }

        private bool CanPreserveArise()
        {
            // The next idle window will supply the actual Xyz offers.
            // A denied earlier draw leaves both bodies and no LIGHT lock.
            return OwnTurn && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                _modelReady && Bot.DeckTrackingActive && LevelSevens().Count >= 3 && SaveForArise(Capture());
        }

        private bool CarolEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !StopHandSummons();
            return OnField() && CanDraw && !HoldStack && !CanPreserveArise();
        }

        private bool IsLapiSearch(ChainInfo link)
        {
            switch (link.ActivateId)
            {
                // Sage searches on Normal Summon. Its hand ignition sends
                // a monster and Special Summons instead. Neither has a description.
                case CardId.SageWithEyesOfBlue:
                    return link.ActivateLocation == CardLocation.MonsterZone;
                case CardId.Ophion:
                    return link.ActivateLocation == CardLocation.MonsterZone &&
                        link.ActivateDescription == Util.GetStringId(link.ActivateId, 0);
                case _CardId.ReinforcementOfTheArmy:
                case CardId.Terraforming:
                case CardId.CardOfTheSoul:
                    return link.ActivateLocation == CardLocation.SpellZone;
                // Runick Tip can summon instead, and Wishes can equip from
                // the graveyard. A script-wide search hint cannot tell which.
                case CardId.RunickTip:
                case CardId.WishesForEyesOfBlue:
                    return link.ActivateLocation == CardLocation.SpellZone &&
                        link.ActivateDescription == Util.GetStringId(link.ActivateId, 0);
                default:
                    return ScriptHints.Searches(link.ActivateId);
            }
        }

        private bool PendingLapiSearch()
        {
            // While building the chain all links are pending. Once Lapi
            // resolves, only lower links can still be replaced by Bets.
            int count = Duel.SolvingChainIndex > 0 ? Duel.SolvingChainIndex - 1 : Duel.CurrentChainInfo.Count;
            for (int i = 0; i < count; ++i)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer == 1 && !Duel.NegatedChainIndexList.Contains(i + 1) && IsLapiSearch(link))
                    return true;
            }
            return false;
        }

        private bool LapiEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !StopHandSummons();
            if (!OnField())
                return false;
            if (Effect(1) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return CanDraw && !HoldStack && !CanPreserveArise();
            if (OwnTurn || LevelSevens().Count < 2)
                return false;
            if (!ProtectedBets && ExtraZoneOpen && Bot.HasInExtra(CardId.NoMoreBets) && (PendingLapiSearch() || Threatened()))
                return true;
            if (!OpenChain && !Threatened())
                return false;
            return Threatened() || (EnemyDeployed() && (Enemy.GetFieldCount() >= 2 ||
                Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End));
        }

        private bool BurialEffect()
        {
            return Ready() && CanDraw && _knownTop == 0 &&
                ((Bot.HasInDeck(CardId.BrightLights) && !_usedLightsDraw && !Bot.HasInGraveyard(CardId.BrightLights))
                || (Bot.HasInDeck(CardId.Stars) && HasMoonCaster));
        }

        private bool StarsStack()
        {
            return Card.Location != CardLocation.Grave && Ready() && CanDraw && _knownTop == 0;
        }

        private bool StarsDraw()
        {
            if (Card.Location != CardLocation.Grave || !Ready() || !CanDraw || HoldStack)
                return false;
            // Spend a free draw before giving the other player a card.
            if (!HasMoonCaster && _knownTop != 0 && Duel.MainPhase.ActivableCards.Any(c =>
                (c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Cielo)) ||
                (c.Location == CardLocation.Grave && c.IsCode(CardId.BrightLights))))
                return false;
            // Wait for the one-sided draw if the Xyz pair is already present.
            return HasMoonCaster || (!SaveForOpponent && !(ExtraZoneOpen && LevelSevens().Count >= 2 &&
                Bot.HasInExtra(CardId.NoMoreBets)) && (_knownTop != 0 || !Bot.HasInHand(CardId.Stars)));
        }

        private ClientCard StackChoice(IList<ClientCard> cards)
        {
            var names = new List<int>();
            if (HasBets || HasJackpot || DrawPenalty || Enemy.GetFieldCount() > 0)
            {
                if (Enemy.GetSpells().Any(CanReturnByTarget))
                    names.Add(CardId.Kulshe);
                if (Enemy.GetMonsters().Any(CanReturnByTarget))
                    names.Add(CardId.Sharna);
                if (HasBets && !Bot.HasInHandOrInSpellZone(CardId.BrightLights))
                    names.Add(CardId.BrightLights);
                if (DrawPenalty && SaveForOpponent)
                    names.Add(CardId.Lapi);
            }
            // Match the opening Stack preference when no plan survived.
            // Only Cielo's draw is shared across copies for the turn.
            if (_stockMoon && CanDraw && Bot.Deck.Count > 2 && !StopHandSummons() && !LiveSpellLock(CardId.MindDrain))
            {
                bool cieloDraw = (_drawUses & Bit(CardId.Cielo)) == 0 && !DefaultCheckWhetherCardIdIsNegated(CardId.Cielo);
                if ((!cieloDraw || Bot.HasInHand(CardId.Cielo)) && !DefaultCheckWhetherCardIdIsNegated(CardId.Lapi))
                    names.Add(CardId.Lapi);
                if (!cieloDraw && !DefaultCheckWhetherCardIdIsNegated(CardId.Carol))
                    names.Add(CardId.Carol);
            }
            if (!Bot.HasInMonstersZone(CardId.Cielo))
                names.Add(CardId.Cielo);
            if (_enemyMonsterEffect && !_addedWithoutDraw && _twinklingSpent != 3 && !Bot.HasInHand(ExpansionCardId.Twinkling))
                names.Add(ExpansionCardId.Twinkling);
            names.AddRange(new[] { CardId.Carol, CardId.Lapi, CardId.Cielo, CardId.Sharna, CardId.Kulshe,
                CardId.BrightLights, CardId.Squeeze, CardId.City });
            foreach (int name in names)
            {
                if (_stackedNames.Contains(name))
                    continue;
                ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck && c.IsCode(name));
                if (pick != null)
                    return pick;
            }
            return null;
        }

        private bool CityRemoval()
        {
            return OwnTurn && OpenChain && CanDraw && (Bot.HasInHand(CardId.Sharna) && Enemy.GetMonsters().Any(CanReturnByTarget) ||
                Bot.HasInHand(CardId.Kulshe) && Enemy.GetSpells().Any(CanReturnByTarget)) && CityEffect();
        }

        private static bool CanPlaySecondCity(bool spent, bool ready, bool caster, int freeSpells,
            int deck, bool canDraw, bool conserve, int top)
        {
            // Reserve a slot for follow-up spells and keep a prepared top card.
            return spent && !ready && caster && freeSpells > 1 && deck > 4 && canDraw && !conserve && top == 0;
        }

        private bool CityEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
            {
                var old = Bot.SpellZone.FirstOrDefault(c => c != null && c != Card && c.IsFaceup() && c.IsCode(CardId.City));
                if (old == null)
                    return true;
                int free = 5 - Bot.GetSpellCountWithoutField() + (Card.Location == CardLocation.Hand ? 0 : 1);
                bool caster = Bot.GetFaceupMonsters().Any(c => c.HasSetcode(0x1ec) &&
                    c.HasType(CardType.Xyz) && c.HasRace(CardRace.SpellCaster));
                return CanPlaySecondCity(_cityUsed.Contains(old), !_cityUsed.Contains(old), caster, free,
                    Bot.Deck.Count, CanDraw, DrawPenalty, _knownTop);
            }
            if (Effect(3))
                return true;
            if (_cityUsed.Contains(Card) || !CanDraw)
                return false;
            if (HasMoonCaster)
                return !HoldStack;
            if (ExtraZoneOpen && LevelSevens().Count >= 2 && Bot.HasInExtra(CardId.NoMoreBets))
                return false;
            return Bot.Hand.Any(c => !c.IsCode(CardId.Carol) && (!HoldStack || CanDrawSummon(c)));
        }

        private bool CanDrawSummon(ClientCard c)
        {
            return c.IsCode(CardId.Lapi, CardId.Cielo, CardId.Carol, CardId.Sharna, CardId.Kulshe) && !StopHandSummons();
        }

        private int HandValue(ClientCard c)
        {
            if (c.Location != CardLocation.Hand)
                return 100;
            if (Bot.Hand.Count(other => other.IsCode(c.Id)) > 1)
                return 0;
            if (c.IsCode(CardId.City) && Bot.HasInSpellZone(CardId.City))
                return 1;
            if (c.IsCode(CardId.Lapi) && !Bot.HasInHandOrInSpellZone(CardId.City))
                return 2;
            if (c.IsCode(CardId.BrightLights, CardId.Carol, CardId.Stars))
                return 20;
            if (c.IsCode(CardId.Sharna, CardId.Kulshe, CardId.Squeeze, CardId.Cielo))
                return 15;
            return 5;
        }

        private ClientCard CityReturn(IList<ClientCard> cards)
        {
            var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).ToList();
            ClientCard summon = hand.Where(CanDrawSummon)
                .OrderByDescending(c => c.IsCode(CardId.Sharna) && Enemy.GetMonsters().Any(CanReturnByTarget))
                .ThenByDescending(c => c.IsCode(CardId.Kulshe) && Enemy.GetSpells().Any(CanReturnByTarget))
                .ThenByDescending(c => c.IsCode(CardId.Lapi))
                .ThenByDescending(c => c.IsCode(CardId.Cielo))
                .ThenByDescending(c => c.IsCode(CardId.Carol) && Bot.GetMonsterCount() > 0)
                .FirstOrDefault(c => !c.IsCode(CardId.Carol) || Bot.GetMonsterCount() > 0 || hand.Count == 1);
            _cityReturnTop = summon != null;
            return summon ?? hand.OrderBy(HandValue).FirstOrDefault();
        }

        private bool SqueezeEffect()
        {
            if (Card.Location != CardLocation.Hand || !Ready() || !CanDraw || HoldStack)
                return false;
            // The search mode lasts through their turn and locks our next
            // Extra Deck. Do not precommit it over a replacement or a climb.
            bool needClimb = (HasJackpot || LevelSevens().Count >= 2) &&
                Bot.HasInExtra(CardId.Irisfil) && Bot.HasInExtra(CardId.PhotonHowling);
            if (!OwnTurn && OpenChain && Duel.Phase == DuelPhase.Draw && !_usedSqueeze &&
                Bot.Hand.Count(c => c.IsCode(CardId.Squeeze)) > 1 && Bot.Hand.Count > 2)
            {
                _squeezeSearchMode = false;
                return true;
            }
            bool setup = OpenChain && !OwnTurn && Duel.Phase == DuelPhase.Standby && !ProtectedBets &&
                !Bot.HasInSpellZone(CardId.BrightLights) && Bot.Hand.Count > 1;
            if (!_searchSqueezeUsed && !needClimb && (setup || OpponentLink && !OwnTurn && IsSearch() &&
                (!ProtectedBets || Bot.Hand.Count <= 2)))
            {
                _squeezeSearchMode = true;
                return true;
            }
            if (_usedSqueeze || !OpenChain || SaveForOpponent)
                return false;
            if (!OwnTurn && Duel.Phase != DuelPhase.End && (Duel.Turn == 1 || !EnemyDeployed()))
                return false;
            _squeezeSearchMode = false;
            return true;
        }

        private bool DesiresBeforeStars()
        {
            return DefaultPotOfDesires() && CanDraw && Ready() && _knownTop == 0 && !DrawPenalty;
        }

        private bool SevenStarsDraw()
        {
            if (!CanDraw || !Ready() || Bot.Deck.Count < 4 || HoldStack)
                return false;

            var bodies = LevelSevens();
            ClientCard cost = Bot.Hand.FirstOrDefault(c => c.IsCode(MoonMonsters) && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
            if (cost == null && (bodies.Count > 2 || bodies.Count == 1 || HasBets))
                cost = bodies.FirstOrDefault(c => c.IsDisabled() || (c == _spentCielo && (bodies.Count > 2 || HasBets)));
            if (cost == null && !Bot.HasInHandOrInSpellZone(CardId.City))
                cost = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Lapi));
            if (cost == null)
                return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool WhitePhantomBeastEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return FreeZones > 0 && (OwnTurn || Enemy.GetMonsterCount() > 0);
            if (!OnField())
                return false;
            if (Effect(2))
            {
                if (!OpponentLink || !Util.IsChainTarget(Card) || Bot.Hand.Count == 0)
                    return false;
                AI.SelectCard(Bot.Hand.OrderByDescending(c => c.IsCode(CardId.BrightLights)).ThenBy(HandValue).First());
                return true;
            }
            if (!Effect(1) && !(ActivateDescription == -1 && Duel.LastSummonedCards.Contains(Card)))
                return false;
            var enemies = Enemy.GetMonsters();
            // The wipe prevents direct attacks with the rest of the board.
            return enemies.Count > 0 && !(CanAttack && enemies.Count == 1 && enemies[0].IsFaceup() &&
                enemies[0].IsAttack() && Card.IsAttack() && Card.Attack > enemies[0].Attack &&
                Enemy.LifePoints > Card.Attack && TotalAttack() - enemies[0].Attack >= Enemy.LifePoints);
        }

        private bool SaveLightsFromZeus()
        {
            // The trap will be sent by our own wipe. Only Bets in an Extra
            // Monster Zone can keep itself and the attached trap through it.
            ChainInfo last = Duel.CurrentChainInfo.LastOrDefault();
            return !OwnTurn && last != null && last.ActivatePlayer == 0 && last.IsActivateCode(CardId.Zeus) &&
                last.ActivateDescription == Util.GetStringId(CardId.Zeus, 1) &&
                !last.RelatedCard.IsDisabled() && !Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count);
        }

        private bool LightsSearch()
        {
            // Recognize the public ignition after the search cost, even
            // without loose scripts. Restrict this to deploying Lights so
            // a later search does not change Ash or Veiler priorities.
            if (!_stockMoon || !OpponentLink || !Duel.GetCurrentChainCard().IsCode(CardId.Ophion))
                return IsSearch();
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Ophion) &&
                link.ActivateDescription == Util.GetStringId(CardId.Ophion, 0);
        }

        private bool BrightLightsEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (!CanDraw || HoldStack || _usedLightsDraw || !OpenChain)
                    return false;
                if (OwnTurn && _knownTop == 0 && Bot.HasInHand(CardId.Stars))
                    return false;
                return OwnTurn || EnemyDeployed() || (Duel.Phase == DuelPhase.End && Bot.HasInSpellZone(CardId.City));
            }
            if (Card.Location != CardLocation.SpellZone || (OwnTurn && SaveForOpponent && !Threatened()))
                return false;
            bool emergency = Threatened();
            bool search = LightsSearch();
            bool handSummon = OpponentLink && ScriptHints.SummonsFromHand(Duel.GetCurrentChainCard().Id);
            bool bets = ExtraZoneOpen && !ProtectedBets && Bot.HasInExtra(CardId.NoMoreBets);
            bool jackpot = !HasJackpot && FreeZones > 0 && Bot.HasInExtra(CardId.Jackpot);
            if (!emergency && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.BrightLights)))
                return false;
            // With only Ophion committed, wait for the next body or battle.
            // A search, hand summon or removal still gets its own response.
            if (OpenChain && bets && jackpot && Enemy.GetMonsterCount() == 1 &&
                (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1) &&
                ShieldAgainstOphion(Bot.ExtraDeck))
                return false;
            // Bright Lights contributes itself as one attachment. A pair
            // in hand can complete the three-name LP finish without a draw.
            bool showdown = Bot.HasInExtra(ExpansionCardId.Showdown) && FreeZones > 0;
            if (showdown && Enemy.LifePoints <= 3000 && Bot.Hand.Count(c => c.IsCode(CardId.BrightLights)) >= 2 &&
                Duel.Phase == DuelPhase.Main1)
                _lightsSummons[Card] = ExpansionCardId.Showdown;
            else if (showdown && !bets && !jackpot && emergency)
                _lightsSummons[Card] = ExpansionCardId.Showdown;
            else if (bets && (emergency || search || (!OwnTurn && OpenChain && Enemy.GetFieldCount() > 0) ||
                (_stockMoon && SaveLightsFromZeus())))
                _lightsSummons[Card] = CardId.NoMoreBets;
            else if (jackpot && (emergency || handSummon || (OpenChain && ProtectedBets && EnemyDeployed() &&
                (Bot.HasInHand(CardId.Sharna) || Bot.HasInHand(CardId.Kulshe) || CanAttack))))
                _lightsSummons[Card] = CardId.Jackpot;
            else
                return false;
            return true;
        }

        private bool NoMoreBetsEffect()
        {
            if (Card.Location == CardLocation.Grave || Effect(3))
                return CanDraw;
            if (!OnField() || !Ready() || !ProtectedBets)
                return false;
            if (Effect(1))
            {
                // The replacement is offered while the opponent's link is
                // resolving. Leave a search intact if Squeeze is drawing off it.
                return !_continuousSqueeze && !Duel.IsCurrentSolvingChainNegated() &&
                    !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.AshBlossom, CardId.Veiler));
            }
            return Effect(2) && Card.HasXyzMaterial(1) && OpenChain && DrawWindow();
        }

        private bool JackpotEffect()
        {
            if (!OnField() || !Ready())
                return false;
            if (Effect(2))
                return true; // Optional attachment spends no material.
            return Card.HasXyzMaterial(1) && Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Any() &&
                !(CanClimb() && LadderDamage() >= Enemy.LifePoints && !_usedXyz.Contains(Card));
        }

        private int MaterialPriority(ClientCard c)
        {
            if (c.IsDisabled())
                return 0;
            if (c.IsCode(CardId.Lapi))
                return 3;
            return c.IsCode(CardId.Cielo) && c != _spentCielo ? 2 : 1;
        }

        private List<ClientCard> LevelSevens()
        {
            return Bot.GetFaceupMonsters().Where(c => c.Level == 7 && c.IsMonster() && !c.HasType(CardType.Xyz | CardType.Token))
                .OrderBy(MaterialPriority).ToList();
        }

        private bool UseSevens(int count, bool archetype = false, ClientCard keep = null)
        {
            if (HoldEngine())
                return false;
            var picked = LevelSevens().Where(c => !archetype || c.HasSetcode(0x1ec) || c.IsCode(MoonMonsters))
                .OrderBy(c => c == keep).Take(count).ToList();
            if (picked.Count != count)
                return false;
            AI.SelectMaterials(picked, HintMsg.XyzMaterial);
            return true;
        }

        private bool SummonAriseHeart()
        {
            // Also honor a preserved Main Phase 2 conversion going second.
            return OwnTurn && !_lightXyzOnly && !DrawPenalty && !UrgentRemoval() &&
                !Bot.HasInMonstersZone(CardId.AriseHeart) && (Duel.Turn % 2 == 1 || CanPreserveArise()) && UseSevens(3);
        }

        private bool UrgentRemoval()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.IsExtraCard() || c.Attack >= 2100 || c.IsFloodgate())
                || Enemy.GetSpellCount() >= 2 || Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate());
        }

        private bool SummonNoMoreBets()
        {
            if (!ExtraZoneOpen || ProtectedBets || (DrawPenalty && (SaveForOpponent || _maxxC)))
                return false;
            // Keep the protected EMZ body against a live multi-negate. An
            // exposed Jackpot can lose its material without clearing anything.
            bool multipleNegates = CanNegateJackpot();
            if (!multipleNegates && UrgentRemoval() && Bot.HasInExtra(CardId.Jackpot) && !HasJackpot &&
                Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Any())
                return false;
            var pair = LevelSevens().Take(2).ToList();
            if (CanAttack && !_wipe && !multipleNegates && Enemy.GetMonsterCount() == 0 && FreeZones > 0 &&
                pair.Where(c => c.IsAttack()).Sum(c => c.Attack) > 2100)
                return false;
            return UseSevens(2, true);
        }

        private bool SummonPtolemy()
        {
            return !DrawPenalty && Enemy.GetMonsterCount() >= 3 && !Bot.HasInMonstersZone(CardId.Ptolemy) && UseSevens(3);
        }

        private bool SummonJackpot()
        {
            if (HasJackpot || (DrawPenalty && (_maxxC || SaveForOpponent)))
                return false;
            var pair = LevelSevens();
            if (pair.Count < 2)
                return false;
            if (CanAttack && !_wipe && Enemy.GetMonsterCount() == 0 && FreeZones > 0 &&
                (!CanClimb() || TotalAttack() >= Enemy.LifePoints))
                return false;
            if (!UrgentRemoval() && ProtectedBets && pair.Count == 2 && pair.Any(c => c.IsCode(CardId.Lapi)) &&
                !CanClimb() && !Bot.HasInHandOrInSpellZone(CardId.BrightLights))
                return false;
            return UseSevens(2, keep: KeepCasterForFallen());
        }

        private bool SummonGradielle()
        {
            return !DrawPenalty && !Bot.HasInMonstersZone(CardId.Gradielle) &&
                Enemy.Graveyard.Any(c => c.IsMonster()) && (HasJackpot || !Bot.HasInExtra(CardId.Jackpot)) && UseSevens(2);
        }

        private bool CanClimb()
        {
            return CanAttack && !_wipe && !RankSevenOnly && !DrawPenalty &&
                !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && Bot.HasInExtra(CardId.Irisfil) &&
                Bot.HasInExtra(CardId.PhotonHowling) && !Enemy.GetFaceupMonsters().Any(c => c.Attack >= 5300);
        }

        private int TotalAttack()
        {
            return Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked &&
                (!_wipe || c.IsCode(CardId.WhitePhantomBeast) || c.HasSetcode(0xdd))).Sum(c => Math.Max(0, c.Attack));
        }

        private int LadderDamage()
        {
            if (_wipe || Enemy.GetMonsters().Any(c => !c.IsFaceup() || c.IsDefense()))
                return 0;
            var attacks = Bot.GetFaceupMonsters().Where(c => !c.IsCode(CardId.Jackpot) && c.IsAttack() && !c.Attacked)
                .Select(c => Math.Max(0, c.Attack)).Concat(new[] { 5300 }).OrderByDescending(a => a).ToList();
            var blockers = Enemy.GetFaceupMonsters().Select(c => Math.Max(0, c.Attack)).OrderByDescending(a => a).ToList();
            if (blockers.Count > attacks.Count || blockers.Where((power, i) => power >= attacks[i]).Any())
                return 0;
            return attacks.Sum() - blockers.Sum();
        }

        private bool Overlay(ClientCard material)
        {
            if (material == null)
                return false;
            AI.SelectMaterials(material, HintMsg.XyzMaterial);
            return true;
        }

        private bool SummonIrisfil()
        {
            // Irisfil requires an Xyz whose field effect has not resolved.
            if (!CanClimb() || Enemy.GetMonsterCount() == 0 && TotalAttack() >= Enemy.LifePoints)
                return false;
            ClientCard material = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Xyz) &&
                c.IsCode(CardId.Jackpot, CardId.Gradielle) && !_usedXyz.Contains(c))
                .OrderByDescending(c => c.IsCode(CardId.Jackpot)).FirstOrDefault();
            return Overlay(material);
        }

        private bool SummonHowling()
        {
            return CanAttack && !RankSevenOnly && Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Irisfil)));
        }

        private bool SummonFullArmor()
        {
            // Dropping from 5300 to 4800 during battle is worthwhile only
            // when the destruction will clear a blocker.
            bool stack = Duel.Phase == DuelPhase.Main2 && Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Zeus));
            bool remove = (Duel.Phase == DuelPhase.Main2 || UrgentRemoval()) &&
                DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null;
            return !RankSevenOnly && (stack || remove) &&
                Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.PhotonHowling)));
        }

        private bool SummonAntimatter()
        {
            // Optional Extra Deck. Avoid halving battle damage or paying a
            // detach before transferring the complete stack to ZEUS.
            return Duel.Phase == DuelPhase.Main2 && !RankSevenOnly &&
                Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Zeus)) &&
                Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.FullArmor) &&
                    c.HasType(CardType.Xyz) && c.HasXyzMaterial(3)));
        }

        private bool SummonZeus()
        {
            if (RankSevenOnly || Bot.HasInMonstersZone(CardId.Zeus) || Duel.Phase != DuelPhase.Main2 ||
                (Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.FullArmor) && !_usedXyz.Contains(c) && c.HasXyzMaterial(1))
                && DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null))
                return false;
            ClientCard material = Bot.GetFaceupMonsters()
                .Where(c => c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets, CardId.AriseHeart)
                    && c.HasXyzMaterial(1))
                .OrderByDescending(c => c.OverlayCount).FirstOrDefault();
            return Overlay(material);
        }

        private bool AriseHeartEffect()
        {
            if (!Ready() || !OnField())
                return false;
            if (Effect(1))
                return true;
            return Card.HasXyzMaterial(3) && Enemy.GetFieldCount() > 0 &&
                (OwnTurn || OpponentLink || Threatened() || EnemyDeployed());
        }

        private bool PtolemyEffect()
        {
            return Ready() && OnField() && Card.HasXyzMaterial(1) &&
                Enemy.GetMonsters().Any(CanReturnByTarget);
        }

        private bool GradielleEffect()
        {
            if (!Ready() || !OnField() || !Card.HasXyzMaterial(1) || !Enemy.Graveyard.Any(c => c.IsMonster()))
                return false;
            return (OpponentLink && (Duel.GetCurrentChainCard().Location == CardLocation.Grave ||
                Duel.ChainTargets.Any(c => c.Location == CardLocation.Grave && c.Controller == 1))) ||
                Threatened() || (OpenChain && Duel.Phase == DuelPhase.End);
        }

        private bool HowlingEffect()
        {
            // There are no Photon monsters in the Main Deck. This is the
            // quick negate, which also turns off our own exposed cards.
            return Ready() && OnField() && Card.HasXyzMaterial(3) && OpponentLink &&
                Duel.GetCurrentChainCard().IsOnField() && Bot.GetFaceupMonsters().Any(c => c != Card &&
                    c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets, CardId.AriseHeart));
        }

        private bool FullArmorEffect()
        {
            return Ready() && OnField() && (Effect(1) ? Card.EquipCards.Count > 0 :
                Card.HasXyzMaterial(1) && DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null);
        }

        private bool ZeusEffect()
        {
            if (!Ready() || !OnField())
                return false;
            if (Effect(2))
                return true;
            if (!Card.HasXyzMaterial(2) || Enemy.GetFieldCount() == 0)
                return false;
            // Saving our set Lights above a pending wipe does not justify
            // paying for that same board again. Recheck after a response.
            int index = Duel.CurrentChainInfo.Count;
            ChainInfo last = Duel.CurrentChainInfo.LastOrDefault();
            if (_stockMoon && index > 1 && last.ActivatePlayer == 0 && last.IsActivateCode(CardId.BrightLights) &&
                last.ActivateDescription == Util.GetStringId(CardId.BrightLights, 0))
            {
                index--;
                last = Duel.CurrentChainInfo[index - 1];
            }
            if (last != null && last.ActivatePlayer == 0 && last.RelatedCard == Card &&
                last.ActivateDescription == Util.GetStringId(CardId.Zeus, 1) &&
                !Duel.NegatedChainIndexList.Contains(index))
                return false;
            int losses = Bot.GetMonsters().Count(c => c != Card && !(c.IsCode(CardId.NoMoreBets) && ProtectedBets))
                + Bot.GetSpellCount();
            return Threatened() || (Enemy.GetFieldCount() > losses && (OpponentLink ||
                Enemy.GetFieldCount() >= 2 || Enemy.GetFaceupMonsters().Any(c => c.IsFloodgate() || c.Attack > 3000)));
        }

        private bool CanSendExtraCost()
        {
            return (Bot.HasInExtra(CardId.Albion) || Bot.HasInExtra(CardId.Ecclesia)) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster | CardType.Fusion, CardLocation.Extra);
        }

        private ClientCard DodgeNegation()
        {
            if (!OpponentLink || !Duel.GetCurrentChainCard().IsCode(CardId.Veiler, 10045474, CardId.SacredBeasts))
                return null;
            // The targeted copy has to leave before the negate resolves.
            // City could prevent a Level 7 from leaving, so use only Jackpot.
            var link = Duel.CurrentChainInfo.LastOrDefault();
            var targets = link != null && link.Targets.Count > 0 ? link.Targets : Duel.ChainTargets;
            return targets.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup() &&
                c.IsCode(CardId.Jackpot) && Duel.CurrentChain.Contains(c) &&
                !ProtectedByEnemyMudragon(c.Attribute != 0 ? c.Attribute : (int)CardAttribute.Light));
        }

        private bool ProtectedFromDestruction(ClientCard card)
        {
            // Beasts' two destruction saves are separate from its three
            // disables. A spent disable does not prove either save is gone.
            if (!card.IsMonster())
                return false;
            return card.IsCode(CardId.SacredBeasts) ? !DefaultCheckWhetherCardIsNegated(card) :
                ScriptHints.DestroyProtected(card.Id);
        }

        private ClientCard DestroyTarget(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c != null && c.Controller == 1 && c.IsOnField() && c.IsFaceup() &&
                !BlocksTargeting(c) && !ProtectedFromDestruction(c))
                .OrderByDescending(c => c.IsFloodgate())
                .ThenByDescending(c => c.IsSpell() || c.IsTrap())
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool FallenEffect()
        {
            if (!Ready())
                return false;
            // First take any optional summon from this draw. Starting a
            // Quick-Play chain here can give the opponent a free dodge.
            if (OpenChain && OwnTurn && Duel.Phase == DuelPhase.Draw)
                return false;
            ClientCard target = DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
            ClientCard dodge = DodgeNegation();
            // A resolving Quick-Play Spell or Trap will still work after
            // destruction. Respond to a permanent or save the interruption.
            bool permanent = OpponentLink && Duel.GetCurrentChainCard().IsOnField() &&
                Duel.GetCurrentChainCard().HasType(CardType.Field | CardType.Continuous | CardType.Equip);
            if (CanSendExtraCost() && (dodge != null || (target != null &&
                (permanent || Threatened() || (OpenChain && (target.IsFloodgate() || target.IsExtraCard() ||
                target.Attack >= 3000 || Duel.Phase == DuelPhase.BattleStart))))))
            {
                _reviveWithFallen = false;
                _dodgeTarget = dodge;
                return true;
            }
            if (!OpenChain || !OwnTurn || FreeZones == 0 || !Bot.HasInMonstersZoneOrInGraveyard(CardId.Ecclesia) ||
                !Bot.Graveyard.Concat(Enemy.Graveyard).Any(c => c.IsMonster() && c.Attack > 0 && !c.IsCode(CardId.Ecclesia)))
                return false;
            _reviveWithFallen = true;
            return true;
        }

        private bool AlbionEffect()
        {
            return Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End &&
                Bot.HasInDeck(CardId.FallenVirtuous) && Bot.GetSpellCountWithoutField() < 5 && Ready();
        }

        private bool EcclesiaEffect()
        {
            if (!OwnTurn || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                Card.Location != CardLocation.Grave || !Ready() || Enemy.GetFieldCount() == 0)
                return false;
            // Do not recycle this turn's Albion before it has set Fallen.
            return (Bot.HasInGraveyard(CardId.Albion) && !_sentAlbion) ||
                Bot.Banished.Any(c => c.IsFaceup() && c.IsCode(CardId.Albion));
        }

        private bool AshEffect()
        {
            return OpponentLink && !(ProtectedBets && IsSearch() && !_continuousSqueeze)
                && DefaultAshBlossomAndJoyousSpring();
        }

        private bool VeilerEffect()
        {
            if (!OpponentLink || !Ready() || (ProtectedBets && IsSearch() && !_continuousSqueeze))
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            if (last.Location != CardLocation.MonsterZone || !last.IsFaceup() || last.IsDisabled() ||
                BlocksTargeting(last) || last.IsShouldNotBeMonsterTarget())
                return false;
            AI.SelectCard(last);
            return true;
        }

        private bool OgreEffect()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return last.IsOnField() && last.IsFaceup() && !ProtectedFromDestruction(last) &&
                DefaultGhostOgreAndSnowRabbit();
        }

        private bool NibiruEffect()
        {
            if (!Ready() || Card.Location != CardLocation.Hand || (!OpenChain && !OpponentLink))
                return false;
            var enemies = Enemy.GetFaceupMonsters();
            var own = Bot.GetFaceupMonsters().Where(c => !(c.IsCode(CardId.NoMoreBets) && ProtectedBets)).ToList();
            if (enemies.Count < 2 || enemies.Count <= own.Count ||
                (enemies.Count < 3 && !enemies.Any(c => c.IsExtraCard() || c.Attack >= 2500)))
                return false;
            _nibiruPower = enemies.Concat(own).Sum(c => Math.Max(0, c.Data == null ? c.Attack : c.Data.Attack));
            return true;
        }

        private IEnumerable<ClientCard> Unreserved(IEnumerable<ClientCard> cards)
        {
            // Sharna and Kulshe target at activation. Giving Jackpot the same
            // sole target wastes a material and its once-per-turn removal.
            var reserved = Duel.CurrentChainInfo.Where(link => link.ActivatePlayer == 0 &&
                link.IsActivateCode(CardId.Sharna, CardId.Kulshe)).SelectMany(link => link.Targets);
            return cards.Except(reserved).Where(c => !CannotReturn(c));
        }

        private static int ThreatValue(ClientCard c)
        {
            if (!c.IsFaceup())
                return c.Location == CardLocation.MonsterZone ? 1100 : 2100;
            if (c.IsCode(CardId.Hypernova) && !c.IsDisabled())
                return 15000;
            if (c.IsFloodgate())
                return 12000;
            if (c.Location != CardLocation.MonsterZone)
                return c.HasType(CardType.Field) || c.HasType(CardType.Continuous) ? 3400 : 1300;
            return 1800 + Math.Max(0, c.Attack) + (c.IsExtraCard() ? 800 : 0);
        }

        private bool ShieldAgainstOphion(IList<ClientCard> extra)
        {
            // A standalone Lights on their turn cannot trigger JACKPOT's
            // Xyz Summon effect. Its attack restriction can protect our
            // field until it can become Irisfil, even under Ophion.
            if (!_stockMoon || OwnTurn || Duel.Phase == DuelPhase.Main2 || Duel.Phase == DuelPhase.End ||
                RankSevenOnly || HasJackpot || FreeZones == 0 || !Bot.HasInExtra(CardId.Irisfil) ||
                !Bot.HasInExtra(CardId.PhotonHowling) || LevelSevens().Count >= 2)
                return false;
            ClientCard bets = extra.FirstOrDefault(c => c.IsCode(CardId.NoMoreBets));
            ClientCard jackpot = extra.FirstOrDefault(c => c.IsCode(CardId.Jackpot));
            if (bets == null || bets.Data == null || jackpot == null || jackpot.Data == null)
                return false;
            ClientCard ophion = Enemy.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Ophion) &&
                c.IsAttack() && !c.IsDisabled() && c.HasXyzMaterial(1) && c.Attack > bets.Data.Defense &&
                c.Attack <= jackpot.Data.Defense);
            // Another effect monster or a pair of bodies can change the
            // attack or enable an overlay. Keep Bets and its draws then.
            return ophion != null && Enemy.GetMonsterCount() <= 2 && Enemy.GetMonsters().All(c => c == ophion ||
                c.IsFaceup() && c.HasType(CardType.Normal) && c.IsAttack() && c.Attack <= jackpot.Data.Defense);
        }

        private bool HasJackpotReturnOnBeasts(IList<ClientCard> extra)
        {
            if (!_stockMoon || HasJackpot || (_drawUses & Bit(CardId.Jackpot)) != 0 ||
                !extra.Any(c => c.IsCode(CardId.Jackpot) && !DefaultCheckWhetherCardIsNegated(c)))
                return false;
            // A lower return already spends the shared use, even if its
            // source has left the field before Lapi resolves.
            if (Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Jackpot) &&
                link.ActivateDescription == Util.GetStringId(CardId.Jackpot, 1)))
                return false;
            return Unreserved(Enemy.GetFaceupMonsters()).Any(c => c.IsCode(CardId.SacredBeasts));
        }

        private ClientCard ChooseXyz(IEnumerable<ClientCard> cards, bool lights)
        {
            var extra = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Extra).ToList();
            bool canBets = ExtraZoneOpen && !ProtectedBets;
            int planned;
            bool needBets = lights ? !_lightsSummons.TryGetValue(Duel.GetCurrentSolvingChainCard(), out planned) ||
                planned == CardId.NoMoreBets : !EnemyDeployed() || PendingLapiSearch();
            bool returnBeasts = !lights && HasJackpotReturnOnBeasts(extra);
            bool negate = !lights && _stockMoon && CanNegateJackpot(returnBeasts);
            // Recheck Lapi's actual Extra Deck list after any higher links.
            // Keep the protected draw if JACKPOT cannot clear a single card.
            if (!lights && _stockMoon && canBets && !needBets && extra.Any(c => c.IsCode(CardId.NoMoreBets)) &&
                extra.Any(c => c.IsCode(CardId.Jackpot)))
                needBets = negate || !Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Any();
            var order = new List<int>();
            if (lights && _lightsSummons.TryGetValue(Duel.GetCurrentSolvingChainCard(), out planned) && planned == ExpansionCardId.Showdown)
                order.Add(ExpansionCardId.Showdown);
            if (!lights && !needBets && Enemy.LifePoints <= 3000 && Duel.Phase == DuelPhase.Main1 &&
                LevelSevens().Concat(Bot.Hand).GroupBy(c => c.Id).Any(g => g.Count() >= 3 && g.Any(c => c.Location == CardLocation.MonsterZone)))
                order.Add(ExpansionCardId.Showdown);
            if (lights && canBets && needBets && Duel.SolvingChainIndex == 1 &&
                Duel.CurrentChainInfo.Count == 1 && ShieldAgainstOphion(extra))
                order.Add(CardId.Jackpot);
            if (canBets && needBets)
                order.Add(CardId.NoMoreBets);
            if (!lights && Enemy.GetMonsterCount() >= 3)
                order.Add(CardId.Ptolemy);
            // A large Graveyard alone does not let Gradielle survive
            // Beasts. Keep the immediate return when it can resolve.
            if (!lights && Enemy.Graveyard.Count(c => c.IsMonster()) >= 4 && (!returnBeasts || negate))
                order.Add(CardId.Gradielle);
            if (!HasJackpot)
                order.Add(CardId.Jackpot);
            if (canBets)
                order.Add(CardId.NoMoreBets);
            if (!lights)
                order.AddRange(new[] { CardId.Gradielle, CardId.Ptolemy });
            order.Add(CardId.Jackpot);
            order.Add(ExpansionCardId.Showdown);
            ClientCard choice = order.Select(id => extra.FirstOrDefault(c => c.IsCode(id))).FirstOrDefault(c => c != null);
            _lapiJackpot = !lights && choice != null && choice.IsCode(CardId.Jackpot) ? Duel.GetCurrentSolvingChainInfo() : null;
            return choice;
        }

        private IList<ClientCard> ChooseMaterials(IList<ClientCard> cards, int min, int max, bool lapiJackpot)
        {
            if (max == 0)
                return min == 0 ? new List<ClientCard>() : null;
            if (min <= 1)
            {
                ClientCard xyz = cards.FirstOrDefault(c => c.Location == CardLocation.MonsterZone &&
                    c.IsFaceup() && c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets));
                if (xyz != null)
                    return new[] { xyz };
            }
            int count = Math.Min(max, Math.Max(min, 2));
            ClientCard keep = lapiJackpot ? KeepCasterForFallen() : null;
            List<ClientCard> choices = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.Level == 7)
                .OrderBy(c => c == keep).ThenBy(MaterialPriority)
                .Take(count).ToList();
            return choices.Count >= min ? choices : null;
        }

        public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            // Lapi requests materials after MSG_CHAIN_SOLVED, even after
            // MSG_CHAIN_END at link one. Consume the pending choice once.
            bool lapiJackpot = _lapiJackpot != null && (_lapiJackpot == link || Duel.CurrentChainInfo.Count == 0);
            _lapiJackpot = null;
            if (SolvingShowdown() != null && cards.All(c => c.Location == CardLocation.Hand))
                return SelectAttachments(link.RelatedCard, cards, min, max);
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.AriseHeart) &&
                min == 1 && max == 1)
            {
                // Arise-Heart uses the summoning hint to attach exactly one
                // banished card. Neither a name nor a level is needed.
                ClientCard attach = cards.Where(c => c.Location == CardLocation.Removed)
                    .OrderByDescending(c => c.Controller == 1 && c.IsFaceup())
                    .ThenByDescending(c => c.Controller == 0 && c.IsFacedown()).FirstOrDefault();
                return attach == null ? null : new[] { attach };
            }
            return ChooseMaterials(cards, min, max, lapiJackpot);
        }

        private ClientCard ActivationChoice(ClientCard source, IList<ClientCard> cards, int hint)
        {
            if (source == _pendingSource && _pendingMove.Choice != 0 &&
                ((source.IsCode(CardId.Cielo) && hint == HintMsg.ToDeck) ||
                (source.IsCode(CardId.SacredSwordOfSevenStars) && hint == HintMsg.Remove)))
            {
                ClientCard cost = cards.FirstOrDefault(c => c.Controller == 0 && c != source && c.IsCode(_pendingMove.Choice) &&
                    (_pendingMove.Materials == 0 ? c.Location == CardLocation.Hand :
                    c.Location == CardLocation.MonsterZone && (1 << c.Sequence) == _pendingMove.Materials));
                if (cost != null)
                    return cost;
                _prediction = null;
            }
            if (source.IsCode(CardId.Cielo) && hint == HintMsg.ToDeck)
                return cards.Where(c => c.Controller == 0 && c != source).OrderBy(HandValue).FirstOrDefault();
            if (source.IsCode(CardId.FallenVirtuous))
            {
                if (hint == HintMsg.ToGrave)
                    return cards.FirstOrDefault(c => c.IsCode(CardId.Albion))
                        ?? cards.FirstOrDefault(c => c.IsCode(CardId.Ecclesia));
                if (hint == HintMsg.Destroy)
                    return cards.FirstOrDefault(c => c == _dodgeTarget) ?? DestroyTarget(cards);
                if (hint == HintMsg.SpSummon)
                    return cards.Where(c => c.Location == CardLocation.Grave).OrderByDescending(c => c.Attack).FirstOrDefault();
            }
            if (source.IsCode(CardId.Ecclesia) && hint == HintMsg.ToDeck)
                return cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Albion) &&
                    (c.Location == CardLocation.Grave || c.Location == CardLocation.Removed))
                    ?? cards.Where(c => c.Controller == 1 && c.IsOnField()).OrderByDescending(ThreatValue).FirstOrDefault();
            if (source.IsCode(CardId.FullArmor) && hint == HintMsg.Destroy)
                return DestroyTarget(cards);
            if ((source.IsCode(CardId.AriseHeart) && hint == HintMsg.Remove) ||
                (source.IsCode(CardId.Sharna, CardId.Kulshe) && hint == HintMsg.ToDeck))
                return cards.Where(c => c.Controller == 1 && c.IsOnField() &&
                    (hint == HintMsg.Remove ? !ImmuneToReturn(c) : CanReturnByTarget(c)))
                    .OrderByDescending(ThreatValue).FirstOrDefault();
            if (source.IsCode(CardId.Gradielle) && hint == HintMsg.XyzMaterial)
                return cards.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave)
                    .OrderByDescending(c => Duel.CurrentChain.Contains(c) || Duel.ChainTargets.Contains(c))
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
            return null;
        }

        private ClientCard ResolutionChoice(ChainInfo link, IList<ClientCard> cards, int hint)
        {
            bool planned = link.RelatedCard == _pendingSource && link.IsActivateCode(_pendingMove.Source);
            if (link.IsActivateCode(CardId.Stars) && hint == Util.GetStringId(CardId.Stars, 2))
            {
                ClientCard stack = planned && (_pendingMove.Action == MoonAction.Stack || _pendingMove.Action == MoonAction.Reserve)
                    ? cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck &&
                        c.IsCode(_pendingMove.Choice) && !_stackedNames.Contains(c.Id)) : null;
                if (stack == null)
                    stack = StackChoice(cards);
                if (stack != null)
                {
                    _knownTop = stack.Id;
                    _reservedTop = planned && _pendingMove.Action == MoonAction.Reserve && _pendingMove.Choice == stack.Id;
                    _stackedNames.Add(stack.Id);
                }
                return stack;
            }
            if (link.IsActivateCode(CardId.City) && hint == HintMsg.ToDeck)
            {
                ClientCard pick = planned ? cards.FirstOrDefault(c => c.Controller == 0 &&
                    c.Location == CardLocation.Hand && c.IsCode(_pendingMove.Choice)) : null;
                if (pick == null)
                    return CityReturn(cards);
                _cityReturnTop = _pendingMove.Action == MoonAction.Redraw;
                return pick;
            }
            if (link.IsActivateCode(CardId.FoolishBurialGoods) && hint == HintMsg.ToGrave)
            {
                var deck = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck);
                return (planned ? deck.FirstOrDefault(c => c.IsCode(_pendingMove.Choice)) : null)
                    ?? deck.FirstOrDefault(c => c.IsCode(CardId.BrightLights))
                    ?? deck.FirstOrDefault(c => c.IsCode(CardId.Stars));
            }
            if (link.IsActivateCode(CardId.BrightLights, CardId.Lapi) && hint == HintMsg.SpSummon)
                return ChooseXyz(cards, link.IsActivateCode(CardId.BrightLights));
            if (link.IsActivateCode(CardId.Albion) && hint == HintMsg.OperateCard)
                return cards.FirstOrDefault(c => c.IsCode(CardId.FallenVirtuous));
            if (link.IsActivateCode(CardId.PhotonHowling) && hint == HintMsg.Release)
                return cards.Where(c => c.Controller == 0 && c != link.RelatedCard && c.HasType(CardType.Xyz))
                    .OrderBy(c => c.IsCode(CardId.NoMoreBets, CardId.AriseHeart))
                    .ThenBy(c => c.OverlayCount).ThenBy(c => c.Attack).FirstOrDefault();
            if (link.IsActivateCode(CardId.Zeus) && hint == HintMsg.XyzMaterial)
                return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.IsCode(CardId.BrightLights))
                    .ThenByDescending(c => c.IsCode(CardId.Stars))
                    .ThenByDescending(c => c.Location == CardLocation.Deck).FirstOrDefault();
            return null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (hint != HintMsg.XyzMaterial)
                _lapiJackpot = null;
            if (max < 1 || cards.Count < min)
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            ClientCard source = Duel.GetCurrentChainCard();
            bool activating = source != null && source.Controller == 0;
            bool resolving = link != null && link.ActivatePlayer == 0;

            if (resolving && link.IsActivateCode(ExpansionCardId.Showdown))
            {
                if (hint == HintMsg.XyzMaterial && cards.All(c => c.Location == CardLocation.Hand))
                    return SelectAttachments(link.RelatedCard, cards, min, max);
                if (cards.All(c => c.Location == CardLocation.Overlay))
                    return SelectDetach(link.RelatedCard, cards, min, max);
            }
            // Normal Spell targets are selected before MSG_CHAINING. When
            // there is only one available mode, Lua skips SELECT_OPTION.
            if (hint == HintMsg.ToDeck && min == 1 && max == 1 && !resolving &&
                (_twinklingMode > 0 && (source == null || source.IsCode(ExpansionCardId.Twinkling)) ||
                    activating && source.IsCode(ExpansionCardId.Twinkling)))
            {
                ClientCard target = TwinklingTarget(cards);
                if (target != null)
                {
                    _twinklingMode = 2;
                    return new[] { target };
                }
            }

            if (activating && source.IsCode(CardId.Jackpot, CardId.Ptolemy) && cards.All(c => c.Location == CardLocation.Overlay))
            {
                bool jackpot = source.IsCode(CardId.Jackpot);
                int demand = jackpot ? Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Count()
                    : Enemy.GetMonsters().Count(CanReturnByTarget);
                // With a clear monster zone the remaining two cards are
                // the battle risk. Else reserve one material for the next turn.
                bool clearBackrow = CanAttack && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 2 &&
                    demand == 2 && Duel.CurrentChain.Count == 1;
                if (jackpot && OwnTurn && !clearBackrow && source.OverlayCount > 1 && TotalAttack() < Enemy.LifePoints)
                    demand = Math.Min(demand, source.OverlayCount - 1);
                int count = Math.Max(min, Math.Min(max, demand));
                return cards.OrderByDescending(c => c.IsCode(CardId.BrightLights)).Take(count).ToList();
            }

            // Ptolemy targets immediately. Jackpot chooses on resolution.
            // In both cases the number is fixed by the actual overlay cost.
            if (hint == HintMsg.ToDeck && min > 0 && cards.All(c => c.Controller == 1 && c.IsOnField()) &&
                ((activating && source.IsCode(CardId.Ptolemy)) || (resolving && link.IsActivateCode(CardId.Jackpot))))
            {
                var priority = Unreserved(cards).OrderByDescending(ThreatValue);
                var selected = priority.Concat(cards.OrderBy(CannotReturn).ThenByDescending(ThreatValue))
                    .Distinct().Take(min).ToList();
                return selected.Count == min ? selected : null;
            }
            if (min == 1 && max == 1)
            {
                ClientCard picked = activating ? ActivationChoice(source, cards, hint)
                    : resolving ? ResolutionChoice(link, cards, hint) : null;
                if (picked != null)
                    return new[] { picked };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int draw = options.IndexOf(Util.GetStringId(ExpansionCardId.Twinkling, 1));
            int returnCard = options.IndexOf(Util.GetStringId(ExpansionCardId.Twinkling, 2));
            if (draw >= 0 || returnCard >= 0)
            {
                int choice = _twinklingMode != 0 ? _twinklingMode : TwinklingMode();
                _twinklingMode = returnCard >= 0 && (draw < 0 || choice == 2) ? 2 : 1;
                return _twinklingMode == 2 ? returnCard : draw;
            }
            ClientCard host = SolvingShowdown();
            if (host != null)
            {
                int available = 0;
                for (int mode = 3; mode <= 5; ++mode)
                    if (options.Contains(Util.GetStringId(ExpansionCardId.Showdown, mode)))
                        available |= 1 << (mode - 3);
                if (available != 0)
                {
                    _detachMode = CompareModes(CurrentBattle(host), available).Mode;
                    if (_detachMode == 0)
                        _detachMode = (available & 1) != 0 ? 3 : (available & 2) != 0 ? 4 : 5;
                    return options.IndexOf(Util.GetStringId(ExpansionCardId.Showdown, _detachMode));
                }
            }
            int[] preferred =
            {
                Util.GetStringId(CardId.Squeeze, _squeezeSearchMode ? 1 : 2),
                Util.GetStringId(CardId.FallenVirtuous, _reviveWithFallen ? 2 : 1),
                Util.GetStringId(CardId.City, HasMoonCaster && !(_pendingSource != null &&
                    _pendingMove.Source == CardId.City && _pendingMove.Choice != 0) ? 2 : 1),
                Util.GetStringId(CardId.City, _cityReturnTop ? 4 : 5),
                Util.GetStringId(CardId.Stars, HasMoonCaster ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc))
                    return options.IndexOf(desc);
            int noTribute = Util.GetStringId(CardId.Carol, 1);
            if (_carolSummon && options.Contains(noTribute))
                return options.IndexOf(noTribute);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Albion)
                && (_twinklingOath || Bot.GetSpellCountWithoutField() < 5) && options.Contains(1153))
                return options.IndexOf(1153);
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ClientCard host = SolvingShowdown();
            if (host != null && desc == Util.GetStringId(ExpansionCardId.Showdown, 1))
                return AttachPlan(CurrentBattle(host), Bot.Hand.Select(c => c.Id).ToList(), 0, 2).HandCount > 0;
            if (host != null && desc == Util.GetStringId(ExpansionCardId.Showdown, 2))
            {
                // Both cards are attached now. Choose again using these real
                // identities rather than the earlier pessimistic projection.
                _selectedDetach.Clear();
                _detachMode = CompareModes(CurrentBattle(host), DetachModes(host.Overlays.ToList())).Mode;
                return _detachMode != 0;
            }
            if (desc == Util.GetStringId(CardId.BrightLights, 2))
                return _knownTop == 0 && (_usedLightsDraw || !Bot.HasInGraveyard(CardId.BrightLights));
            return base.OnSelectYesNo(desc);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_carolSummon)
            {
                _carolSummon = false;
                if (cancelable || min == 0)
                {
                    RetireForecast();
                    _carolRefusedAt = Bot.GetMonsterCount();
                    return new List<ClientCard>();
                }
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            if (_carolSummon)
            {
                _carolSummon = false;
                if (sum == 0 && min == 0 && mandatoryCards.Count == 0)
                    return new List<ClientCard>();
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Carol)
                    _carolSummon = false;
                // Reserve the EMZ for No More Bets. Return one bit even if
                // the server permits both zones.
                int mask = available & (cardId == CardId.NoMoreBets ? Zones.ExtraMonsterZones : 31);
                if (mask != 0)
                    return mask & -mask;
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

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            bool attack = CanAttack;
            if (cardId == CardId.Nibiru && _nibiruPower > 3000)
                attack = false;
            if (cardId == CardId.WhitePhantomBeast || cardId == CardId.PhotonHowling || cardId == CardId.FullArmor)
                attack = true;
            if (cardId == CardId.Jackpot && Enemy.GetMonsterCount() > 0 && LadderDamage() < Enemy.LifePoints)
                attack = false;
            CardPosition preferred = attack ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence;
            return positions.Contains(preferred) ? preferred : base.OnSelectPosition(cardId, positions);
        }

        private bool Reposition()
        {
            if (!OnField() || !Card.IsFaceup())
                return false;
            if (Card.IsCode(ExpansionCardId.Showdown) && CanAttack && Card.IsDefense() && !Card.IsDisabled() &&
                Bot.Hand.Count + Bot.Deck.Count >= 2 && Card.Overlays.Count(PrintedSeven) >= 2 && !_wipe)
                return Enemy.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() < 2 * Card.Attack);
            if (CanAttack && Card.IsDefense() && Card.Attack > 0 &&
                (Enemy.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() < Card.Attack)))
                return true;
            if (Card.IsCode(CardId.Jackpot) && Card.IsDefense())
                return false;
            return DefaultMonsterRepos();
        }

        private ClientCard BattleFinish(ClientCard attacker, IEnumerable<ClientCard> defenders)
        {
            bool showdown = attacker.IsCode(ExpansionCardId.Showdown);
            if (DamagePrevented || (!showdown && (!_stockMoon || !OwnTurn || Enemy.LifePoints <= 0 ||
                attacker.Controller != 0 || !attacker.IsFaceup() || !attacker.IsAttack())))
                return null;
            foreach (ClientCard target in defenders.Where(c => c.IsFaceup() && c.IsAttack()).OrderBy(c => c.Attack))
            {
                // A battle advantage such as indestructibility can inflate
                // RealPower. Require enough actual attack for the damage too.
                if (!showdown && (target.Controller != 1 || target.Attack < 0 ||
                    attacker.Attack - target.Attack < Enemy.LifePoints))
                    continue;
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = target.GetDefensePower();
                if (OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                    return target;
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // The core offers Showdown again after each extra attack. Use
            // that offer, never a locally decremented counter or guessed target.
            foreach (ClientCard attacker in attackers.Where(c => c.IsCode(ExpansionCardId.Showdown)))
            {
                if (!DamagePrevented && defenders.Count == 0 && attacker.CanDirectAttack && attacker.Attack >= Enemy.LifePoints)
                    return AI.Attack(attacker, null);
                ClientCard lethal = BattleFinish(attacker, defenders);
                if (lethal != null)
                    return AI.Attack(attacker, lethal);
            }
            // Prefer a single lethal hit over the usual small-body lead.
            if (_stockMoon && defenders.Count > 0)
            {
                foreach (ClientCard attacker in attackers)
                {
                    ClientCard lethal = BattleFinish(attacker, defenders);
                    if (lethal != null)
                        return AI.Attack(attacker, lethal);
                }
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard planned,
            IList<ClientCard> cards, bool cancelable)
        {
            ClientCard lethal = BattleFinish(attacker, cards);
            if (lethal != null)
                return new[] { lethal };
            return base.OnSelectLegalAttackTarget(attacker, planned, cards, cancelable);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // Lead with a smaller body when it can already clear a blocker.
            if (defenders != null && defenders.Count > 0)
            {
                ClientCard first = attackers.Where(c => defenders.Any(d => d.IsFaceup() && c.GetAttackPower() > d.GetDefensePower()))
                    .OrderBy(c => c.GetAttackPower()).FirstOrDefault();
                if (first != null)
                    return first;
            }
            return base.OnSelectAttacker(attackers, defenders);
        }

        private void ClearPromptState()
        {
            _lightsSummons.Clear();
            _selectedDetach.Clear();
            _twinklingMode = _detachMode = 0;
            _peaceDraws = 0;
            _cityReturnTop = false;
            _squeezeSearchMode = false;
            _reviveWithFallen = false;
            _dodgeTarget = null;
        }

        public override void OnNewPhase()
        {
            RetireForecast();
            _carolSummon = false;
            _lapiJackpot = null;
            base.OnNewPhase();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                _normalUsed = true;
                ++_summons;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            int own = Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            if (own > 0)
            {
                ++_specials;
                _summons += own;
            }
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _lapiJackpot = null;
            RetireForecast();
            if (OwnTurn || _lastTurn == 0 || Duel.Turn <= _lastTurn)
                _setUnderFragrance.Clear();
            if (_lastTurn == 0 || Duel.Turn <= _lastTurn)
            {
                _knownTop = _rankSevenUntil = 0;
                _addedWithoutDraw = _twinklingOath = false;
                _noBattleDamageUntil = _peaceDraws = 0;
                _resonanceUntil = 0;
                _spentBaronnes.Clear();
                _modelReady = ValidateMoonList();
                _stockMoon = _modelReady && !Bot.HasInExtra(ExpansionCardId.Showdown) &&
                    !Bot.HasInDeck(ExpansionCardId.Twinkling) && !Bot.HasInHand(ExpansionCardId.Twinkling);
                Logger.DebugWriteLine("RaiseMoon: validated main and extra " + _modelReady);
            }
            if (OwnTurn || _knownTop == 0)
                _reservedTop = false;
            _lastTurn = Duel.Turn;
            _drawUses = _summons = _specials = 0;
            _normalUsed = _wipe = false;
            _fallenActivated = false;
            _setThisTurn.Clear();
            _cityUsed.Clear();
            _betsDrawn.Clear();
            _usedXyz.Clear();
            _showdownsUsed.Clear();
            _usedBaronne = _usedDragite = _usedDisPater = false;
            _spentHypernova.Clear();
            _spentInfinities.Clear();
            _beastsUses.Clear();
            _spentBaronnes.RemoveWhere(c => !c.IsFaceup() || c.Location != CardLocation.MonsterZone);
            _twinklingSpent = 0;
            _enemyMonsterEffect = false;
            _stackedNames.Clear();
            _maxxC = _lightXyzOnly = _continuousSqueeze = _usedSqueeze = _usedLightsDraw = false;
            _sentAlbion = _carolSummon = _searchSqueezeUsed = false;
            _spentCielo = null;
            _puruliaCount = _nibiruPower = 0;
            _carolRefusedAt = -1;
            ClearPromptState();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            _lapiJackpot = null;
            _decision = null;
            if (player != 0)
            {
                // Register the instance before its cost or a response can
                // move it. Only the subsequent public disable link counts.
                if (card != null && card.Location == CardLocation.MonsterZone && card.IsCode(CardId.SacredBeasts) &&
                    !_beastsUses.ContainsKey(card))
                    _beastsUses.Add(card, 0);
                if (card != null && card.Location == CardLocation.MonsterZone && card.IsCode(CardId.Hypernova))
                    _spentHypernova.Add(card);
                // OnChaining arrives before CurrentChainInfo.Add. A monster
                // activation counts even if its effect is later negated.
                if (card != null && card.Location != CardLocation.SpellZone &&
                    (card.IsMonster() || card.Data != null && card.Data.HasType(CardType.Monster)))
                    _enemyMonsterEffect = true;
                // A response invalidates the outcome. Keep only the original
                // link's prompt choices until its own resolution or negation.
                _prediction = null;
                return;
            }
            if (card.IsCode(CardId.FallenVirtuous))
                _fallenActivated = true;
            if (card.IsCode(ExpansionCardId.Showdown))
            {
                _selectedDetach.Clear();
                _detachMode = 0;
                _showdownsUsed.Add(card);
            }
            if (card.IsCode(ExpansionCardId.Twinkling))
            {
                _twinklingSpent |= _twinklingMode != 0 ? _twinklingMode : TwinklingMode();
                _twinklingOath = true;
            }
            if (card.IsCode(CardId.City) && card.Location == CardLocation.SpellZone &&
                _pendingSource == card && _pendingMove.Action != MoonAction.City)
                _cityUsed.Add(card);
            if (card.IsCode(CardId.Cielo) && card.Location == CardLocation.MonsterZone ||
                card.IsCode(CardId.BrightLights) && card.Location == CardLocation.Grave ||
                card.IsCode(CardId.PotOfDesires) || card.IsCode(CardId.Squeeze) && !_squeezeSearchMode ||
                card.IsCode(CardId.Kulshe, CardId.Sharna) && card.Location == CardLocation.Hand && card == _pendingSource &&
                _pendingMove.Action == MoonAction.Discard)
                _drawUses |= Bit(card.Id);
            if (card.IsCode(CardId.NoMoreBets) && card.Location == CardLocation.MonsterZone)
                _betsDrawn.Add(card);
            if (card.IsCode(CardId.Squeeze))
            {
                if (_squeezeSearchMode)
                    _searchSqueezeUsed = true;
                else
                    _usedSqueeze = true;
            }
            if (card.IsCode(CardId.BrightLights) && card.Location == CardLocation.Grave)
                _usedLightsDraw = true;
            if (card.IsCode(CardId.Cielo) && card.Location == CardLocation.MonsterZone)
                _spentCielo = card;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            // The description is available only after MSG_CHAINING. These
            // are use limits even when the answer itself was negated.
            if (chainIndex > 0 && chainIndex <= Duel.CurrentChainInfo.Count)
            {
                ChainInfo answer = Duel.CurrentChainInfo[chainIndex - 1];
                if (_fallenActivated && NegatedFallenActivation(chainIndex, answer))
                    _fallenActivated = false;
                if (answer.ActivatePlayer == 1 && answer.ActivateLocation == CardLocation.MonsterZone)
                {
                    if (BeastsDisable(answer) && _beastsUses.ContainsKey(answer.RelatedCard))
                        ++_beastsUses[answer.RelatedCard];
                    // Both responses share a use, including a negated one.
                    // The separate revival ignition has no description.
                    if (answer.IsActivateCode(CardId.DisPater) &&
                        (answer.ActivateDescription == Util.GetStringId(CardId.DisPater, 0) ||
                        answer.ActivateDescription == Util.GetStringId(CardId.DisPater, 1)))
                        _usedDisPater = true;
                    if (answer.IsActivateCode(CardId.Baronne) && answer.ActivateDescription == Util.GetStringId(CardId.Baronne, 1))
                    {
                        _usedBaronne = true;
                        if (answer.RelatedCard.Location == CardLocation.MonsterZone)
                            _spentBaronnes.Add(answer.RelatedCard);
                    }
                    if (answer.IsActivateCode(CardId.Dragite) && answer.ActivateDescription == Util.GetStringId(CardId.Dragite, 1))
                        _usedDragite = true;
                    // Infinity's ignition and negate have no description.
                    if (answer.IsActivateCode(CardId.Infinity) && chainIndex > 1)
                        _spentInfinities.Add(answer.RelatedCard);
                }
            }
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null)
                return;
            if (link.ActivatePlayer == 0)
            {
                // A negated use still spends these limits. The extra-deck
                // locks and the attack restriction apply on resolution only.
                if (link.IsActivateCode(CardId.Sharna, CardId.Kulshe) &&
                    link.ActivateDescription == Util.GetStringId(link.ActivateId, 2) ||
                    link.IsActivateCode(CardId.Jackpot) && link.ActivateDescription == Util.GetStringId(CardId.Jackpot, 1))
                    _drawUses |= Bit(link.ActivateId);
                if (link.IsActivateCode(CardId.City) && link.ActivateDescription == Util.GetStringId(CardId.City, 0))
                    _cityUsed.Add(link.RelatedCard);
            }
            if (Duel.IsCurrentSolvingChainNegated())
            {
                _prediction = null;
                if (link.RelatedCard == _pendingSource)
                    _pendingSource = null;
                return;
            }
            if (link.IsActivateCode(CardId.OneDayOfPeace) && _peaceDraws == 3)
                _noBattleDamageUntil = Duel.Turn + 1;
            if (link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Waboku))
                _noBattleDamageUntil = Math.Max(Duel.Turn, _noBattleDamageUntil);
            if (link.ActivatePlayer == 1)
            {
                // Count public Special Summon events, not individual bodies.
                // Negated links returned above and never grant protection.
                if (link.IsActivateCode(CardId.KingsResonance) && _specials >= 3)
                    _resonanceUntil = Duel.Turn + (OwnTurn ? 1 : 0);
                if (link.IsActivateCode(CardId.Purulia))
                    ++_puruliaCount;
                if (link.IsActivateCode(CardId.MaxxC))
                    _maxxC = true;
                return;
            }
            if (link.IsActivateCode(CardId.WhitePhantomBeast) &&
                link.ActivateDescription == Util.GetStringId(CardId.WhitePhantomBeast, 1))
                _wipe = true;
            if (link.IsActivateCode(CardId.Squeeze) && _squeezeSearchMode)
            {
                _continuousSqueeze = true;
                _rankSevenUntil = Duel.Turn + 1;
            }
            if (link.ActivateLocation == CardLocation.MonsterZone)
            {
                if ((link.IsActivateCode(CardId.Carol) && link.ActivateDescription == Util.GetStringId(CardId.Carol, 2)) ||
                    (link.IsActivateCode(CardId.Lapi) && link.ActivateDescription == Util.GetStringId(CardId.Lapi, 1)))
                    _lightXyzOnly = true;
                if (link.RelatedCard.HasType(CardType.Xyz))
                    _usedXyz.Add(link.RelatedCard);
            }
        }

        public override void OnDraw(int player)
        {
            base.OnDraw(player);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.IsActivateCode(CardId.OneDayOfPeace))
                _peaceDraws |= 1 << player;
            if (player == 0)
            {
                _reservedTop = false;
                _knownTop = 0;
            }
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null)
                return;
            // Moving a Set between columns keeps its original Set turn.
            if (currentLocation != (int)CardLocation.SpellZone)
            {
                _setThisTurn.Remove(card);
                _setUnderFragrance.Remove(card);
            }
            else if (currentControler == 0 && previousLocation != (int)CardLocation.SpellZone && card.IsFacedown())
            {
                _setThisTurn.Add(card);
                if (LiveSpellLock(_CardId.AntiSpellFragrance))
                    _setUnderFragrance.Add(card);
            }
            if (previousLocation == (int)CardLocation.MonsterZone && currentLocation != previousLocation)
            {
                _spentHypernova.Remove(card);
                _spentBaronnes.Remove(card);
                _spentInfinities.Remove(card);
                _beastsUses.Remove(card);
            }
            // MSG_DRAW has its own callback. An actual MSG_MOVE from our
            // deck into our hand is a non-draw addition and outlives turns.
            if (previousControler == 0 && previousLocation == (int)CardLocation.Deck &&
                currentControler == 0 && currentLocation == (int)CardLocation.Hand)
                _addedWithoutDraw = true;
            if (currentControler == 0 && currentLocation == (int)CardLocation.Grave && card.IsCode(CardId.Albion))
                _sentAlbion = true;
            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone)
            {
                _showdownsUsed.Remove(card);
                _usedXyz.Remove(card);
                _betsDrawn.Remove(card);
                if (_spentCielo == card)
                    _spentCielo = null;
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone && card.IsCode(CardId.Carol))
                _carolSummon = false;
            if (previousControler == 0 && previousLocation == (int)CardLocation.SpellZone)
                _cityUsed.Remove(card);
            if (_knownTop != 0 && (previousControler == 0 && previousLocation == (int)CardLocation.Deck &&
                currentLocation != previousLocation || currentControler == 0 && currentLocation == (int)CardLocation.Deck &&
                previousLocation != currentLocation && !(_pendingSource != null && _pendingMove.Action == MoonAction.Cielo)))
                _knownTop = 0;
        }

        public override void OnChainEnd()
        {
            _pendingSource = null;
            _decision = null;
            if (_lapiJackpot != Duel.CurrentChainInfo.FirstOrDefault())
                _lapiJackpot = null;
            ClearPromptState();
            base.OnChainEnd();
        }

        // Optional hints about a publicly activated card. Cache only the
        // classification, never duel state. Missing scripts are inconclusive.
        private static class ScriptHints
        {
            [Flags]
            private enum Hint
            {
                None = 0,
                Search = 1,
                HandSummon = 2,
                Negation = 4,
                Protected = 8
            }

            private static readonly ConcurrentDictionary<int, Hint> Cache = new ConcurrentDictionary<int, Hint>();
            private static readonly string DirectoryPath = Environment.GetEnvironmentVariable("SHENGYUE_SCRIPT_DIR");

            private static Hint Read(int id)
            {
                if (id <= 0)
                    return Hint.None;
                try
                {
                    string directory = string.IsNullOrWhiteSpace(DirectoryPath)
                        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "script") : DirectoryPath;
                    string path = Path.Combine(directory, "c" + id + ".lua");
                    if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
                        return Hint.None;
                    string lua = File.ReadAllText(path);
                    Hint result = Hint.None;
                    if (lua.Contains("CATEGORY_SEARCH") || (lua.Contains("Duel.SendtoHand") && lua.Contains("LOCATION_DECK")))
                        result |= Hint.Search;
                    if (lua.Contains("Duel.SpecialSummon") && lua.Contains("LOCATION_HAND"))
                        result |= Hint.HandSummon;
                    if (lua.Contains("Duel.NegateActivation") || lua.Contains("Duel.NegateEffect"))
                        result |= Hint.Negation;
                    if (lua.Contains("EFFECT_INDESTRUCTABLE_EFFECT") || lua.Contains("EFFECT_INDESTRUCTABLE_COUNT"))
                        result |= Hint.Protected;
                    return result;
                }
                catch (IOException) { return Hint.None; }
                catch (UnauthorizedAccessException) { return Hint.None; }
                catch (ArgumentException) { return Hint.None; }
                catch (NotSupportedException) { return Hint.None; }
            }

            private static bool Has(int id, Hint hint)
            {
                return id > 0 && (Cache.GetOrAdd(id, Read) & hint) != 0;
            }

            public static bool Searches(int id) { return Has(id, Hint.Search); }
            public static bool SummonsFromHand(int id) { return Has(id, Hint.HandSummon); }
            public static bool Negates(int id) { return Has(id, Hint.Negation); }
            public static bool DestroyProtected(int id) { return Has(id, Hint.Protected); }
        }
    }
}
