using System;
using System.Threading;
using YGOSharp.OCGWrapper;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Invoked", "AI_Invoked")]
    public class InvokedExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Aleister = 86120751; // Aleister the Invoker
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Reminiscent = 57294268; // Aleister the Reminiscent
            public const int Virakam = 10673071; // Virakam, the Divine Spirit of Artifice
            public const int MaxxC = 23434538; // Maxx "C"
            public const int GhostBelleHauntedMansion = 73642296; // Ghost Belle & Haunted Mansion

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Meltdown = 47679935; // Magical Meltdown
            public const int Invocation = 74063034; // Invocation
            public const int Sword = 37432075; // Invocation - "Sword"
            public const int Law = 458748; // The Book of the Law
            public const int Terraforming = 73628505; // Terraforming
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int SolemnJudgment = 41420027; // Solemn Judgment

            // Extra Deck
            public const int Almiraj = 60303245; // Salamangreat Almiraj
            public const int Gardna = 2220237; // Secure Gardna
            public const int Sorath = 43989315; // Invoked Sorath
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int Chorozo = 66532962; // Magistus Chorozo
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int Omega = 38423248; // Invoked Magistus Omega
            public const int Mechaba = 75286621; // Invoked Mechaba
            public const int LittleKnight = 29301450; // S:P Little Knight
            public const int Baybarron = 70383419; // Invoked Baybarron
            public const int Madness = 97973962; // Aleister the Invoker of Madness
            public const int Aeon = 33166263; // Hyperinvoked Aeon
            public const int Augoeides = 97300502; // Invoked Augoeides
            public const int Raidjin = 49513164; // Invoked Raidjin
            public const int Oceanus = 6772168; // Invoked Oceanus

            // Other card references
            public const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao
            public const int MoYe = 20001443; // Swordsoul of Mo Ye
            public const int Taia = 56495147; // Swordsoul of Taia
        }

        private bool EmergencyBlock()
        {
            // Use an offered set only after the engine has declined stronger plays.
            if (Bot.GetMonsterCount() != 0 || Bot.LifePoints <= 0 || Card.Level > 4)
                return false;
            return Enemy.GetFaceupMonsters().Where(c => c.IsAttack())
                .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;
        }

        public InvokedExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            // Removing the revival target lets Baronne leave the field.
            // Negating the activation with Ghost Belle would leave it in play.
            Executors.Insert(0, new CardExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, DenyBaronneRevival));
            AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, ClearLock);
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, CardId.Mechaba, MechabaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Raidjin, RaidjinEffect);
            AddExecutor(ExecutorType.Activate, CardId.Chorozo, () => Enemy.BattlingMonster != null && Duel.Player == 1);
            AddExecutor(ExecutorType.Activate, CardId.Augoeides, () => Enemy.GetMonsterCount() > 0 && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Aeon, () => EnemyBoard() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(CardId.Aeon, 0)));
            if (AI.Game != null && AI.Game.Connection != null) AI.Game.Connection.Disconnected += Disconnect;
            AddExecutor(ExecutorType.Activate, CardId.Invocation, () => Card.Location == CardLocation.Grave &&
                Index(Card.Id, ActivateDescription) == 1 && Field(CardId.Mechaba) &&
                (enemyResolvedEffectIdList.Contains(_CardId.MaxxC) ||
                    enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) &&
                Bot.Banished.Any(c => c.IsFaceup() && c.Id == CardId.Aleister) && Ready());
            AddExecutor(ExecutorType.GoToEndPhase, () =>
            {
                Decide();
                return _stop && Duel.MainPhase != null && !Duel.MainPhase.CanBattlePhase &&
                    (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                    !Bot.Hand.Any(c => c.IsCode(CardId.CalledByTheGrave, CardId.InfiniteImpermanence, CardId.Law,
                        CardId.SolemnJudgment) && !LastSpell(c));
            });
            AddExecutor(ExecutorType.GoToBattlePhase, () => { Decide(); return _stop; });
            AddExecutor(ExecutorType.SpellSet, () => _stop && !LastSpell(Card) && Card.IsCode(CardId.CalledByTheGrave,
                CardId.InfiniteImpermanence, CardId.Law, CardId.SolemnJudgment));
            // With a resolved draw lock the graveyard recovery still works.
            // Avoid firing Sorath into Baybarron before Chorozo is available.
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => Card.Location == CardLocation.Grave &&
                LockedRecovery() && Field(CardId.Baybarron) && Grave(CardId.Reminiscent));
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => Card.Location == CardLocation.Hand &&
                LockedRecovery() && Field(CardId.Baybarron) && ReminiscentEffect());
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => LockedRecovery() &&
                UseBody(CardId.Reminiscent, CardId.Baybarron));
            AddExecutor(ExecutorType.Activate, CardId.Sorath, () => Card.Location == CardLocation.Grave &&
                LockedRecovery() && Field(CardId.Chorozo) && Grave(CardId.Baybarron));
            AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, DenySwordsoulToken);
            AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, PressureBaronne);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, ProtectAleister);
            AddExecutor(ExecutorType.Activate, TryPlan);
            AddExecutor(ExecutorType.Summon, TryPlan);
            AddExecutor(ExecutorType.SpSummon, TryPlan);
            AddExecutor(ExecutorType.Activate, CardId.Meltdown, () => !Field(CardId.Meltdown) &&
                DefaultCheckWhetherBotCanSearch() && (!Hand(CardId.Aleister) || !Hand(CardId.Reminiscent)));
            AddExecutor(ExecutorType.Activate, CardId.Aleister, AleisterEffect);
            AddExecutor(ExecutorType.Summon, CardId.Aleister);
            AddExecutor(ExecutorType.Activate, CardId.Invocation, QuickMechaba);
            AddExecutor(ExecutorType.SpSummon, CardId.Almiraj, () => Hand(CardId.Invocation) && UseBody(CardId.Aleister));
            AddExecutor(ExecutorType.SpSummon, CardId.Gardna, () => Hand(CardId.Invocation) && UseBody(CardId.Almiraj));
            // Use Sorath from the graveyard when Law is available or searchable.
            // Save Invocation to put Oceanus in the vacated Extra Monster Zone.
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => ShortOceanus()
                && Field(CardId.Virakam) && UseBody(CardId.Reminiscent, CardId.Baybarron));
            AddExecutor(ExecutorType.SpSummon, CardId.Madness, () => ShortOceanus()
                && UseBody(CardId.Chorozo, CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Sorath, () => ShortOceanus()
                && Card.Location == CardLocation.Grave && Field(CardId.Madness));
            AddExecutor(ExecutorType.Activate, CardId.Law, () => ShortOceanus()
                && Field(CardId.Aeon) && Field(CardId.Madness) && Duel.Player == 0);
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => ShortOceanus() && Card.Location == CardLocation.Grave
                && Grave(CardId.Reminiscent) && Field(CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => ShortOceanus()
                && Card.Location == CardLocation.Hand && Field(CardId.Baybarron) && Field(CardId.Virakam));
            // Convert both bodies before the set Invocation can banish Baybarron.
            // Sword returns Reminiscent, leaving three graveyard materials for Aeon.
            AddExecutor(ExecutorType.SpSummon, CardId.Madness, () => Grave(CardId.Sword) && Field(CardId.Virakam)
                && UseBody(CardId.Reminiscent, CardId.Baybarron));
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => Card.Location == CardLocation.Grave && Grave(CardId.Reminiscent)
                && Field(CardId.Virakam) && Bot.HasInMonstersZone(CardId.Madness) && !OceanusPlan());
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => Card.Location == CardLocation.Hand
                && Field(CardId.Virakam) && Field(CardId.Baronne) && !Field(CardId.Aeon));
            AddExecutor(ExecutorType.Activate, CardId.Virakam, () => Card.Location == CardLocation.Hand &&
                Field(CardId.Baybarron) && VirakamEffect());
            AddExecutor(ExecutorType.Activate, CardId.Sorath, () => Card.Location == CardLocation.Grave &&
                Field(CardId.Baronne) && Grave(CardId.Aleister) && Bot.HasInExtra(CardId.Omega) && !CannotBanish());
            // After a destroyed normal, the banished Aleister and a new
            // LIGHT cost can make Baybarron without spending live Mechaba.
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => Card.Location == CardLocation.Hand &&
                Field(CardId.Mechaba) && !Field(CardId.Baronne) && Bot.HasInExtra(CardId.Sorath) &&
                Bot.HasInExtra(CardId.Baybarron) && Bot.Banished.Any(c => c.IsFaceup() && c.Id == CardId.Aleister) &&
                Searchable(CardId.Sword) && !CannotBanish() && ReminiscentEffect());
            AddExecutor(ExecutorType.Activate, CardId.Invocation, InvocationEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sorath, SorathEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => Field(CardId.Sorath) && UseBody(CardId.Gardna, CardId.Aleister));
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Synchro(10, CardId.Chorozo, CardId.Sorath));
            AddExecutor(ExecutorType.Activate, CardId.Omega, OmegaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, ReminiscentEffect);
            AddExecutor(ExecutorType.Summon, CardId.Reminiscent);
            AddExecutor(ExecutorType.Activate, CardId.Virakam, VirakamEffect);
            AddExecutor(ExecutorType.Activate, CardId.Baybarron, () => Card.Location != CardLocation.Grave || Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Sword, SwordEffect);
            AddExecutor(ExecutorType.Activate, CardId.Madness, () => (!ShortOceanus() || !Hand(CardId.Law)) && !Field(CardId.Mechaba)
                && Bot.Hand.Count >= 2 && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Law, LawEffect);
            // On the shorter opening Virakam is the only protection for Aeon.
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => Field(CardId.Aeon) && Field(CardId.Baronne)
                && UseBody(CardId.Reminiscent, CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, () => Respond() && EnemyBoard()
                && Bot.HasInExtra(CardId.LittleKnight) && Bot.GetFaceupMonsters().Count(c => c.HasType(CardType.Effect)) > 1);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Oceanus, OceanusEffect);
            AddExecutor(ExecutorType.SpellSet, CardId.Law, () => !LastSpell(Card));
            AddExecutor(ExecutorType.Activate, _CardId.MonsterReborn, DefaultMonsterReborn);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, () => !LastSpell(Card) && !BlockedInvocation(Card) && DefaultSpellSet());
            AddExecutor(ExecutorType.MonsterSet, CardId.Virakam, EmergencyBlock);
            AddExecutor(ExecutorType.MonsterSet, EmergencyBlock);
        }

        // Each candidate is detached from the duel. A predicted material is a
        // physical source, not just a name (Invocation can spend either GY).
        private sealed class Piece
        {
            public readonly int Id, Attribute, Name, Player, Slot, Level, Type;
            public readonly bool Fusion, ExtraBody, Spellcaster, Disabled, CanAttack;
            public readonly int Attack;
            public readonly CardLocation Location;

            public Piece(int id, CardLocation from, int seat = 0, ClientCard live = null, int slot = -1, bool disabled = false)
            {
                Id = id;
                Location = from;
                Player = seat;
                Slot = slot;
                var data = NamedCard.Get(id);
                bool field = from == CardLocation.MonsterZone;
                int type = live != null && live.Type != 0 ? live.Type : data == null ? 0 : data.Type;
                int race = live != null && live.Race != 0 ? live.Race : data == null ? 0 : data.Race;
                Type = type;
                Level = live != null && live.Level > 0 ? live.Level : data == null ? 0 : data.Level;
                Attribute = live != null && live.Attribute != 0 ? live.Attribute : data == null ? 0 : data.Attribute;
                Name = live != null && live.CurrentCode != 0 ? live.CurrentCode : id;
                Disabled = disabled || field && live != null && live.IsDisabled();
                if (id == CardId.Madness && (field && !Disabled || from == CardLocation.Grave)) Name = CardId.Aleister;
                Spellcaster = race == (int)CardRace.SpellCaster;
                Fusion = (type & (int)CardType.Fusion) != 0;
                ExtraBody = Fusion || (type & (int)(CardType.Link | CardType.Synchro | CardType.Xyz)) != 0;
                Attack = live == null ? data == null ? 0 : data.Attack : live.GetAttackPower();
                CanAttack = field && !disabled && (live == null || live.IsFaceup() && live.IsAttack() && !live.Attacked);
            }

            public bool Tuner { get { return (Type & (int)CardType.Tuner) != 0; } }
            public bool Aleister { get { return Name == CardId.Aleister || Name == CardId.Reminiscent || Name == CardId.Madness; } }
            public bool Matches(ClientCard c)
            {
                return c != null && c.Controller == Player && c.Location == Location &&
                    (Location != CardLocation.Removed || c.IsFaceup()) && c.Id == Id &&
                    (Location != CardLocation.MonsterZone || Slot < 0 || Slot == c.Sequence);
            }
        }

        private sealed class Move
        {
            public ExecutorType Kind;
            public int Id, Offset, Fusion, Cost, Pickup;
            public CardLocation Location;
            public Piece[] Spent;
            public Piece Target;

            public Move(int id, CardLocation from, ExecutorType kind = ExecutorType.Activate, int offset = 0)
            {
                Id = id;
                Location = from;
                Kind = kind;
                Offset = offset;
                Spent = new Piece[0];
            }
        }

        // Freeze the idle menu once. Search does not retain ClientCard,
        // selectors, MainPhase or Duel references.
        private sealed class Offers
        {
            private readonly HashSet<string> _entries = new HashSet<string>();

            private static string Key(ExecutorType kind, int id, CardLocation from, int index)
            {
                return (int)kind + "/" + id + "/" + (int)from + "/" + index;
            }

            public Offers(MainPhase live, Func<ClientCard, bool> blocked)
            {
                foreach (ClientCard card in live.SummonableCards.Where(c => c != null && c.Controller == 0))
                    _entries.Add(Key(ExecutorType.Summon, card.Id, card.Location, 0));
                foreach (ClientCard card in live.SpecialSummonableCards.Where(c => c != null && c.Controller == 0))
                    _entries.Add(Key(ExecutorType.SpSummon, card.Id, card.Location, 0));
                for (int i = 0; i < live.ActivableCards.Count && i < live.ActivableDescs.Count; i++)
                {
                    var c = live.ActivableCards[i];
                    if (c == null || c.Controller != 0 || c.IsDisabled() || blocked(c)) continue;
                    int offset = Index(c.Id, live.ActivableDescs[i]);
                    if (offset >= 0) _entries.Add(Key(ExecutorType.Activate, c.Id, c.Location, offset));
                }
            }

            public bool Accepts(Move a)
            {
                return _entries.Contains(Key(a.Kind, a.Id, a.Location, a.Offset));
            }
        }


        private sealed class Position
        {
            public List<Piece> Cards = new List<Piece>();
            public List<int> Extra = new List<int>(), Deck = new List<int>();
            public HashSet<int> Uses = new HashSet<int>();
            public bool Normal, AlmirajReady, Search, Birth, NoBanish, NoGrave, Redirect, RedirectHand, RedirectSpell, Tax, Battle;
            public int Open, Links, Spells, EnemyCards, EnemyLife, EnemyBodies, Throws, Specials, Answers, Draws;
            public bool AllSpecials, FromExtra;
            public Move First;
            public int Depth, Grade, Risk, Exposed;
            public string Expected;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Cards = new List<Piece>(Cards);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Uses = new HashSet<int>(Uses);
                return copy;
            }

            public IEnumerable<Piece> Mine(CardLocation location)
            {
                return Cards.Where(c => c.Player == 0 && c.Location == location);
            }

            public Piece Find(int id, CardLocation from = CardLocation.MonsterZone)
            {
                return Cards.FirstOrDefault(c => c.Player == 0 && c.Location == from && c.Id == id);
            }

            public bool Active(int id)
            {
                var c = Find(id);
                return c != null && !c.Disabled;
            }

            public bool Can(int id, int offset = 0) { return !Uses.Contains(id * 16 + offset); }
            public bool Take(int id, CardLocation to)
            {
                if (!Deck.Remove(id)) return false;
                Cards.Add(new Piece(id, to));
                if (to == CardLocation.SpellZone) Spells--;
                return true;
            }

            public bool Extended
            {
                get
                {
                    return Extra.Contains(CardId.Mechaba) && Extra.Contains(CardId.Oceanus) &&
                        (Find(CardId.Law, CardLocation.Hand) != null || Mine(CardLocation.Hand).GroupBy(c => c.Id).Any(g => g.Count() >= 2));
                }
            }

            public string Seen()
            {
                return string.Join(",", Cards.Where(c => c.Location != CardLocation.SpellZone || c.Id == CardId.Invocation ||
                    c.Id == CardId.Sword || c.Id == CardId.Meltdown).Select(c =>
                        ((long)c.Id * 1024 + (int)c.Location * 2 + c.Player) * 2 + (c.Disabled ? 1 : 0)).OrderBy(v => v));
            }

            public string Key()
            {
                return Seen() + ":" + string.Join(",", Uses.OrderBy(i => i)) + ":" + string.Join(",", Deck) +
                    ":" + string.Join(",", Extra) + ":" + AlmirajReady + ":" + Normal + ":" + Open + ":" + Spells + ":" + Links + ":" + Specials + ":" + Draws +
                    ":" + string.Join(",", Mine(CardLocation.MonsterZone).Select(c => c.Slot + "/" + c.Name + "/" + c.Attribute + "/" + c.Level + "/" + c.Type + "/" + c.CanAttack));
            }
        }

        private sealed class Budget
        {
            public const int Milliseconds = 75, Limit = 820;
            public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
            public CancellationToken Token;
            public int Nodes;
            public bool Expired { get { return Token.IsCancellationRequested || Clock.ElapsedMilliseconds >= Milliseconds; } }
            public bool Full { get { return Nodes >= Limit || Expired; } }
        }

        private static readonly SemaphoreSlim Capacity = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<int> _uses = new HashSet<int>();
        private ClientCard _normalAleister;
        private MainPhase _menu;
        private Position _chosen, _committed;
        private bool _normalUsed, _responding, _stop, _noDirect;
        private int _summons;

        private static int Index(int id, int desc)
        {
            return desc <= 0 ? 0 : desc >= id * 16 && desc < id * 16 + 16 ? desc - id * 16 : -1;
        }

        private const int KashtiraBirth = 69540484;
        private bool _birthUsed, _chixiaoUsed, _baronneNegateUsed;
        private readonly HashSet<ClientCard> _spentBaronnes = new HashSet<ClientCard>();
        private ClientCard _chainingBaronne;
        private readonly Dictionary<ClientCard, int> _flippedImpermanence = new Dictionary<ClientCard, int>();
        private int _avoidColumns;

        private bool LastSpell(ClientCard card)
        {
            // A set quick-play no longer pays Mechaba. Keep one spell
            // against a board clear if the send-to-GY cost is live.
            return card != null && card.IsSpell() && Bot.Hand.Count(c => c.IsSpell()) == 1 &&
                Bot.HasInMonstersZone(CardId.Mechaba, true, false, true) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand);
        }

        private bool DrawTax()
        {
            return enemyResolvedEffectIdList.Contains(_CardId.MaxxC) ||
                enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos);
        }

        private bool LiveBirth()
        {
            return Enemy.HasInSpellZone(KashtiraBirth, true, true) &&
                Enemy.GetFaceupMonsters().Any(c => c.HasSetcode(0x189));
        }

        private bool ClearLock()
        {
            return Ready() && (LiveBirth() || Enemy.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(_CardId.ImperialIronWall, _CardId.MacroCosmos, _CardId.DeckLockdown,
                    _CardId.SkillDrain, _CardId.AntiSpellFragrance, 47355498)));
        }

        private bool CanProtectAleister()
        {
            // Summoning Aleister closes the hand trap window. Recheck both
            // offers on a fresh menu after Called by or Raigeki resolves.
            var menu = Duel.MainPhase;
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 ||
                Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn || menu == null ||
                _responding && ReferenceEquals(menu, _menu) || Card.Location != CardLocation.Hand ||
                !menu.ActivableCards.Contains(Card) || Bot.GetFieldCount() != 0 ||
                DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            return !Hand(CardId.Invocation) && Searchable(CardId.Invocation) &&
                menu.SummonableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand &&
                    c.Id == CardId.Aleister && !DefaultCheckWhetherCardIsNegated(c));
        }

        private static bool CanTargetWithImpermanence(ClientCard card)
        {
            return !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget() && !card.IsMonsterImmuneTrap();
        }

        private ClientCard ChixiaoThreat()
        {
            // A hand cost is possible, but prioritize Chixiao only with visible fuel.
            if (_chixiaoUsed || CannotBanish() || GraveLocked() ||
                !Enemy.Graveyard.Any(c => c.HasSetcode(0x16b) || c.IsMonster() && c.HasRace(CardRace.Wyrm))) return null;
            return Enemy.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Chixiao &&
                !DefaultCheckWhetherCardIsNegated(c) && CanTargetWithImpermanence(c));
        }

        private bool LiveBaronne(ClientCard card)
        {
            return card.Id == CardId.Baronne && !_baronneNegateUsed && !_spentBaronnes.Contains(card) &&
                !DefaultCheckWhetherCardIsNegated(card);
        }

        private ChainInfo LiveCalledByLink()
        {
            if (!Respond() || !Ready() || CannotBanish() || GraveLocked() ||
                DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return null;
            var link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone ||
                Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count) ||
                link.RelatedCard != Duel.GetCurrentChainCard() || !Enemy.MonsterZone.Contains(link.RelatedCard) ||
                !link.RelatedCard.IsFaceup() || DefaultCheckWhetherCardIsNegated(link.RelatedCard)) return null;
            return link;
        }

        private bool DenySwordsoulToken()
        {
            var link = LiveCalledByLink();
            if (link == null || !link.IsActivateCode(CardId.MoYe, CardId.Taia) ||
                link.ActivateDescription != Util.GetStringId(link.ActivateId, 0)) return false;
            // Taia may have banished the only matching copy to pay for this effect.
            var copies = Enemy.Graveyard.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave &&
                c.IsMonster() && c.OriginalCodeRule == link.ActivateOriginalCodeRule).ToList();
            if (copies.Count == 0) return false;
            AI.SelectCard(copies);
            return true;
        }

        private bool DenyBaronneRevival()
        {
            if (Duel.Phase != DuelPhase.Standby) return false;
            var link = LiveCalledByLink();
            if (link == null || !link.IsActivateCode(CardId.Baronne) ||
                link.ActivateDescription != Util.GetStringId(CardId.Baronne, 2) || link.Targets.Count != 1) return false;
            // Baronne returns to the Extra Deck before checking that this exact target is still there.
            var target = link.Targets[0];
            if (target == null || target.Controller != 1 || target.Location != CardLocation.Grave ||
                !target.IsMonster() || !Enemy.Graveyard.Contains(target)) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool PressureBaronne()
        {
            // Remove a revival target or draw Baronne's negate. Recheck the
            // hand trap window and Chixiao's remaining fuel on the next menu.
            if (!CanProtectAleister() || ChixiaoThreat() == null ||
                !Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand &&
                    c.Id == CardId.InfiniteImpermanence && !c.IsDisabled() && OnPreActivate(c)) ||
                !Enemy.GetFaceupMonsters().Any(LiveBaronne)) return false;
            var target = Enemy.Graveyard.Where(c => c.IsMonster() && c.IsCode(CardId.MoYe, CardId.Taia))
                .OrderByDescending(c => c.Id == CardId.MoYe).FirstOrDefault();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool ProtectAleister()
        {
            if (!CanProtectAleister()) return false;
            var target = ChixiaoThreat() ?? Enemy.GetFaceupMonsters().FirstOrDefault(c =>
                LiveBaronne(c) && CanTargetWithImpermanence(c));
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool CannotBanish()
        {
            return resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool GraveLocked()
        {
            const int necrovalley = 47355498;
            return Enemy.HasInSpellZone(necrovalley, true, true) || Bot.HasInSpellZone(necrovalley, true, true);
        }

        private Position ReadPosition()
        {
            Position p = new Position
            {
                Normal = !_normalUsed, Search = DefaultCheckWhetherBotCanSearch(), NoBanish = CannotBanish(),
                Birth = !_birthUsed && LiveBirth(),
                AlmirajReady = Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Aleister && !c.IsSpecialSummoned &&
                    c.GetAttackPower() <= 1000 && (c == _normalAleister || Duel.MainPhase.SpecialSummonableCards
                        .Any(extra => extra.Controller == 0 && extra.Id == CardId.Almiraj && extra.Location == CardLocation.Extra))),
                NoGrave = GraveLocked(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                RedirectHand = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                RedirectSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                AllSpecials = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                FromExtra = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Uses = new HashSet<int>(_uses),
                EnemyCards = Enemy.Hand.Count, EnemyLife = Enemy.LifePoints, EnemyBodies = Enemy.GetMonsterCount(),
                Battle = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase && !_noDirect,
                Spells = Enumerable.Range(0, 5).Count(i => Bot.SpellZone[i] == null &&
                    !infiniteImpermanenceNegatedColumns.Contains(i)),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList()
            };
            p.Tax = p.AllSpecials || p.FromExtra;
            for (int i = 0; i < 7; i++)
                if (Bot.MonsterZone[i] == null && (i < 5 || Enemy.MonsterZone[11 - i] == null)) p.Open |= 1 << i;
            foreach (var c in Bot.GetFaceupMonsters())
            {
                p.Links |= c.GetLinkedZones() & 31;
                p.Cards.Add(new Piece(c.Id, CardLocation.MonsterZone, 0, c, c.Sequence));
            }
            foreach (var c in Enemy.GetFaceupMonsters()) p.Links |= (c.GetLinkedZones() >> 16) & 31;
            foreach (var c in Bot.Hand) p.Cards.Add(new Piece(c.Id, CardLocation.Hand, 0, c));
            foreach (var c in Bot.GetSpells())
                if (!BlockedInvocation(c)) p.Cards.Add(new Piece(c.Id, CardLocation.SpellZone, 0, c));
            foreach (int id in new[] { CardId.Aleister, CardId.Invocation, CardId.Sword, CardId.Virakam, CardId.Reminiscent })
                p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            foreach (int player in new[] { 0, 1 })
            {
                var f = player == 0 ? Bot : Enemy;
                foreach (var c in f.Graveyard.Where(c => player == 0 || c.IsMonster()))
                    p.Cards.Add(new Piece(c.Id, CardLocation.Grave, player, c));
                foreach (var c in f.Banished.Where(c => c.IsFaceup() && (player == 0 || c.IsMonster())))
                    p.Cards.Add(new Piece(c.Id, CardLocation.Removed, player, c));
            }
            return p;
        }

        private static bool FusionMatch(int id, Piece a, Piece b)
        {
            if (id == CardId.Aeon) return a.Fusion && b.Fusion && a.Attribute != b.Attribute;
            if (!a.Aleister) return false;
            switch (id)
            {
                case CardId.Baybarron: return (b.Attribute & (int)(CardAttribute.Light | CardAttribute.Earth)) != 0;
                case CardId.Sorath: return (b.Attribute & (int)(CardAttribute.Fire | CardAttribute.Wind)) != 0;
                case CardId.Oceanus: return (b.Attribute & (int)(CardAttribute.Dark | CardAttribute.Water)) != 0;
                case CardId.Mechaba: return a.Name == CardId.Aleister && b.Attribute == (int)CardAttribute.Light;
                case CardId.Augoeides: return a.Name == CardId.Aleister && b.Fusion;
                case CardId.Omega: return a.Name == CardId.Aleister && b.ExtraBody;
                case CardId.Raidjin: return a.Name == CardId.Aleister && b.Attribute == (int)CardAttribute.Wind;
                default: return false;
            }
        }

        private static IEnumerable<Move> Fusions(Position p, Piece spell, Budget budget)
        {
            bool sword = spell.Id == CardId.Sword;
            bool sorath = spell.Id == CardId.Sorath;
            // Do not collapse opposing grave cards with our own. Consuming a
            // public LIGHT can leave Gardna and an unspent hand trap intact.
            var group = p.Cards.Where(c => c.Attribute != 0 &&
                (c.Location == CardLocation.MonsterZone && (sword || !p.NoBanish) ||
                sword && c.Location == CardLocation.Removed ||
                !sword && !p.NoBanish && !p.NoGrave && c.Location == CardLocation.Grave && (!sorath || c.Player == 0) ||
                !sword && !sorath && c.Location == CardLocation.Hand))
                .GroupBy(c => c.Player + "/" + c.Location + "/" + c.Id + "/" + c.Attribute)
                .SelectMany(g => g.Take(2)).OrderBy(c => c.Player).Take(28).ToArray();
            for (int i = 0; i < group.Length && !budget.Expired; i++)
            for (int j = i + 1; j < group.Length && !budget.Expired; j++)
            {
                Piece a = group[i], b = group[j];
                if (sorath && a != spell && b != spell) continue;
                if (!a.Aleister && !b.Aleister && !(a.Fusion && b.Fusion)) continue;
                foreach (int id in p.Extra)
                    if (FusionMatch(id, a, b) || FusionMatch(id, b, a))
                        yield return new Move(spell.Id, spell.Location, ExecutorType.Activate, sorath ? 1 : 0)
                        {
                            Fusion = id, Spent = new[] { a, b }
                        };
            }
        }

        private static bool BaronnePair(Piece tuner, Piece body)
        {
            return tuner != null && body != null && tuner.Tuner && !body.Tuner &&
                tuner.Level > 0 && body.Level > 0 && tuner.Level + body.Level == 10;
        }

        private static bool KeepBridge(Position p)
        {
            // Reminiscent can spend Sorath or its recovery prematurely, and
            // Virakam's set card creates a second competing Invocation. Keep
            // them in reserve when a clean synchro can protect both later.
            if (p.Tax || p.Redirect || p.NoBanish || p.NoGrave || !p.Extra.Contains(CardId.Baronne)) return false;
            var sorath = p.Find(CardId.Sorath);
            var chorozo = p.Find(CardId.Chorozo);
            if (BaronnePair(chorozo, sorath)) return true;
            if (!p.Extra.Contains(CardId.Chorozo)) return false;
            if (p.Active(CardId.Gardna) && sorath != null && sorath.Level == 6 &&
                p.Find(CardId.Aleister) != null && p.Find(CardId.Aleister).Spellcaster) return true;
            if (!p.Can(CardId.Sorath)) return false;
            bool gardna = p.Active(CardId.Gardna);
            if (gardna && p.Active(CardId.Sorath))
                return p.Find(CardId.Aleister) != null || p.Find(CardId.Aleister, CardLocation.Grave) != null ||
                    p.Find(CardId.Aleister, CardLocation.Hand) != null ||
                    p.Find(CardId.Aleister, CardLocation.Removed) != null && p.Can(CardId.Invocation, 1) &&
                    p.Find(CardId.Invocation, CardLocation.Grave) != null;
            if (!p.Extra.Contains(CardId.Sorath) || p.Find(CardId.Invocation, CardLocation.Hand) == null &&
                p.Find(CardId.Invocation, CardLocation.SpellZone) == null) return false;
            if (p.Birth && p.Mine(CardLocation.Grave).Count() >= 2 && p.Find(CardId.Meltdown, CardLocation.SpellZone) == null)
                return false;
            return gardna && p.Find(CardId.Aleister, CardLocation.Grave) != null &&
                    p.Find(CardId.Almiraj, CardLocation.Grave) != null ||
                p.Extra.Contains(CardId.Gardna) && (p.Active(CardId.Almiraj) && p.Find(CardId.Aleister, CardLocation.Grave) != null ||
                p.AlmirajReady && p.Extra.Contains(CardId.Almiraj));
        }

        private static IEnumerable<Move> Lines(Position p, Budget budget)
        {
            var a = p.Find(CardId.Aleister);
            var gardna = p.Find(CardId.Gardna);
            var almiraj = p.Find(CardId.Almiraj);
            var sorath = p.Find(CardId.Sorath);
            var chorozo = p.Find(CardId.Chorozo);
            var hand = p.Mine(CardLocation.Hand).ToList();
            bool canSummon = (p.Open & 31) != 0;
            bool preserve = KeepBridge(p);
            if (p.Search && p.Find(CardId.Meltdown, CardLocation.Hand) != null &&
                p.Find(CardId.Meltdown, CardLocation.SpellZone) == null && p.Deck.Contains(CardId.Aleister))
                yield return new Move(CardId.Meltdown, CardLocation.Hand) { Pickup = CardId.Aleister };

            if (p.Normal && canSummon && hand.Any(c => c.Id == CardId.Aleister))
                yield return new Move(CardId.Aleister, CardLocation.Hand, ExecutorType.Summon)
                    { Pickup = p.Search && p.Deck.Contains(CardId.Invocation) ? CardId.Invocation : 0 };
            if (canSummon && hand.Any(c => c.Id == CardId.Reminiscent))
            {
                Piece boost = p.Mine(CardLocation.MonsterZone).Where(c => c.Spellcaster || c.Fusion)
                    .OrderByDescending(c => c.CanAttack).ThenByDescending(c => c.Attack).FirstOrDefault();
                bool hedge = p.EnemyCards != 0 && !hand.Any(c => c.Id == CardId.CalledByTheGrave ||
                    c.Id == CardId.Virakam || c.Id == CardId.Invocation) && p.Extra.Contains(CardId.Chorozo) &&
                    p.Extra.Contains(CardId.Aeon) && p.Extra.Contains(CardId.Baybarron);
                int pay = (p.Extended || hedge) && p.Extra.Contains(CardId.Sorath) ? CardId.Sorath :
                    p.Extra.Contains(CardId.Mechaba) ? CardId.Mechaba : p.Extra.Contains(CardId.Sorath) ? CardId.Sorath : 0;
                int add = hand.Any(c => c.Id == CardId.Sword) && p.Deck.Contains(CardId.Invocation) ? CardId.Invocation :
                    p.Deck.Contains(CardId.Sword) ? CardId.Sword : p.Deck.Contains(CardId.Invocation) ? CardId.Invocation : 0;
                if (pay == 0 || !p.Search || p.NoBanish || !p.Can(CardId.Reminiscent, 1)) add = 0;
                if (p.Normal)
                    yield return new Move(CardId.Reminiscent, CardLocation.Hand, ExecutorType.Summon)
                        { Cost = add != 0 ? pay : 0, Pickup = add };
                if (boost != null && !preserve && p.Can(CardId.Reminiscent) &&
                    !(boost.Id == CardId.Aleister && p.AlmirajReady && hand.Any(c => c.Id == CardId.Invocation)))
                    yield return new Move(CardId.Reminiscent, CardLocation.Hand)
                        { Cost = add != 0 ? pay : 0, Pickup = add, Target = boost };
            }

            if (a != null && a.Name == CardId.Aleister && p.AlmirajReady && p.Extra.Contains(CardId.Almiraj))
                yield return new Move(CardId.Almiraj, CardLocation.Extra, ExecutorType.SpSummon) { Spent = new[] { a } };
            if (almiraj != null && p.Extra.Contains(CardId.Gardna))
                yield return new Move(CardId.Gardna, CardLocation.Extra, ExecutorType.SpSummon) { Spent = new[] { almiraj } };
            if (a != null && a.Spellcaster && gardna != null && p.Extra.Contains(CardId.Chorozo))
                yield return new Move(CardId.Chorozo, CardLocation.Extra, ExecutorType.SpSummon) { Spent = new[] { gardna, a } };
            if (BaronnePair(chorozo, sorath) && p.Extra.Contains(CardId.Baronne))
                yield return new Move(CardId.Baronne, CardLocation.Extra, ExecutorType.SpSummon) { Spent = new[] { chorozo, sorath } };

            var spent = p.Find(CardId.Aleister, CardLocation.Grave);
            var removed = p.Find(CardId.Aleister, CardLocation.Removed);
            if (removed != null && p.Find(CardId.Invocation, CardLocation.Grave) != null &&
                p.Can(CardId.Invocation, 1) && !p.NoGrave)
                yield return new Move(CardId.Invocation, CardLocation.Grave, ExecutorType.Activate, 1) { Target = removed };
            if (sorath != null && !sorath.Disabled && p.Can(CardId.Sorath) && canSummon && !p.NoGrave)
            {
                if (spent != null)
                    yield return new Move(CardId.Sorath, CardLocation.MonsterZone) { Target = spent };
                else if (hand.Any(c => c.Id == CardId.Aleister) && !p.RedirectHand && gardna != null)
                    yield return new Move(CardId.Aleister, CardLocation.Hand) { Target = sorath };
            }

            if (!preserve && p.Can(CardId.Virakam) && canSummon && hand.Any(c => c.Id == CardId.Virakam) &&
                p.Cards.Any(c => c.Player == 0 && c.Aleister &&
                    (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.Grave)))
                yield return new Move(CardId.Virakam, CardLocation.Hand)
                    { Pickup = p.Can(CardId.Virakam, 1) && p.Spells > 0 && p.Deck.Contains(CardId.Invocation) ? CardId.Invocation : 0 };
            foreach (var spell in p.Cards.Where(c => c.Player == 0 &&
                ((c.Id == CardId.Invocation || c.Id == CardId.Sword && p.Can(CardId.Sword)) &&
                (c.Location == CardLocation.Hand && p.Spells > 0 || c.Location == CardLocation.SpellZone) ||
                 c.Id == CardId.Sorath && c.Location == CardLocation.Grave && p.Can(CardId.Sorath, 1) && !p.NoBanish && !p.NoGrave))
                .GroupBy(c => new { c.Id, c.Location }).Select(g => g.First()))
                foreach (var move in Fusions(p, spell, budget)) yield return move;
        }

        private static void Leave(Position p, Piece c, CardLocation to)
        {
            p.Cards.Remove(c);
            if (c.Location == CardLocation.MonsterZone && c.Slot >= 0) p.Open |= 1 << c.Slot;
            if (c.Location == CardLocation.SpellZone) p.Spells++;
            if (to == CardLocation.Deck) p.Deck.Add(c.Id);
            else p.Cards.Add(new Piece(c.Id, to, c.Player));
        }

        private static bool Put(Position p, int id, bool extra, bool normal = false, bool disabled = false)
        {
            bool link = id == CardId.Gardna || id == CardId.Almiraj;
            bool freeExtra = !p.Mine(CardLocation.MonsterZone).Any(c => c.Slot >= 5);
            int open = link ? p.Open & (p.Links | (freeExtra ? 96 : 0)) : p.Open & 31;
            if (open == 0 || extra && !p.Extra.Remove(id)) return false;
            int slot = Enumerable.Range(0, 7).First(i => (open & (1 << i)) != 0);
            p.Open &= ~(1 << slot);
            p.Cards.Add(new Piece(id, CardLocation.MonsterZone, 0, null, slot, disabled));
            if (!normal)
            {
                p.Specials++;
                if (p.AllSpecials) p.Draws++;
                if (p.FromExtra && extra) p.Draws++;
            }
            return true;
        }

        // Failed trigger branches keep the summoned body, Extra banish and
        // paid sends. Fusion materials only leave on a successful resolution.
        private static Position Advance(Position before, Move m, bool fail)
        {
            var p = before.Copy();
            var card = p.Find(m.Id, m.Location);
            if (m.Kind == ExecutorType.SpSummon)
            {
                if (m.Id == CardId.Almiraj) p.AlmirajReady = false;
                foreach (var c in m.Spent) Leave(p, c, p.Redirect ? CardLocation.Removed : CardLocation.Grave);
                if (fail)
                {
                    p.Extra.Remove(m.Id);
                    p.Cards.Add(new Piece(m.Id, p.Redirect ? CardLocation.Removed : CardLocation.Grave));
                }
                else if (!Put(p, m.Id, true)) return null;
            }
            else if (m.Kind == ExecutorType.Summon || m.Id == CardId.Reminiscent || m.Id == CardId.Virakam)
            {
                bool normal = m.Kind == ExecutorType.Summon;
                if (normal)
                {
                    p.Normal = false;
                    p.AlmirajReady = m.Id == CardId.Aleister;
                }
                else p.Uses.Add(m.Id * 16);
                p.Cards.Remove(card);
                if (!Put(p, m.Id, false, normal)) return null;
                if (m.Pickup != 0)
                {
                    if (m.Id != CardId.Aleister) p.Uses.Add(m.Id * 16 + 1);
                    if (m.Cost != 0)
                    {
                        if (!p.Extra.Remove(m.Cost)) return null;
                        p.Cards.Add(new Piece(m.Cost, CardLocation.Removed));
                    }
                    if (!fail && !p.Take(m.Pickup, m.Id == CardId.Virakam ? CardLocation.SpellZone : CardLocation.Hand)) return null;
                }
            }
            else if (m.Id == CardId.Meltdown)
            {
                p.Cards.Remove(card);
                p.Cards.Add(new Piece(m.Id, CardLocation.SpellZone));
                if (!fail) p.Take(m.Pickup, CardLocation.Hand);
            }
            else if (m.Id == CardId.Aleister) Leave(p, card, CardLocation.Grave);
            else if (m.Id == CardId.Invocation && m.Offset == 1)
            {
                p.Uses.Add(m.Id * 16 + 1);
                if (!fail)
                {
                    Leave(p, card, CardLocation.Deck);
                    Leave(p, m.Target, CardLocation.Hand);
                }
            }
            else if (m.Id == CardId.Sorath && m.Offset == 0)
            {
                p.Uses.Add(m.Id * 16);
                if (!fail)
                {
                    p.Cards.Remove(m.Target);
                    if (!Put(p, m.Target.Id, false, false, true)) return null;
                }
            }
            else if (m.Fusion != 0)
            {
                // Consuming the only FIRE or recovery body before Gardna
                // exposes the line to an extra search and an extra spell.
                // Keep the alternative available for board breaking or lethal.
                if (m.Id == CardId.Invocation && KeepBridge(before) &&
                    (!before.Active(CardId.Gardna) || m.Fusion != CardId.Sorath ||
                     m.Spent.Any(c => c.Location == CardLocation.Hand || c.Location == CardLocation.MonsterZone)))
                    p.Exposed += before.EnemyBodies == 0 ? 980 : 280;
                if (m.Id != CardId.Invocation) p.Uses.Add(m.Id * 16 + m.Offset);
                if (m.Id != CardId.Sorath) Leave(p, card, p.RedirectSpell ? CardLocation.Removed : CardLocation.Grave);
                if (!fail)
                {
                    foreach (var c in m.Spent)
                    {
                        bool sends = m.Id == CardId.Sword || c.Location == CardLocation.Hand;
                        bool redirect = c.Location == CardLocation.Hand ? p.RedirectHand :
                            c.Location == CardLocation.MonsterZone && p.Redirect;
                        Leave(p, c, sends && !redirect ? CardLocation.Grave : CardLocation.Removed);
                        if (c.Player == 1 && c.Location == CardLocation.Grave) p.Answers++;
                        if (c.Location == CardLocation.Hand) p.Throws++;
                    }
                    if (!Put(p, m.Fusion, true)) return null;
                    if (m.Fusion == CardId.Baybarron && p.Search && p.Can(CardId.Baybarron))
                    {
                        p.Uses.Add(CardId.Baybarron * 16);
                        p.Take(CardId.Virakam, CardLocation.Hand);
                    }
                }
            }
            return p;
        }

        // The second window begins after Baronne or a live Baybarron bridge.
        // Extra costs and the Madness discard there depend on actual remaining
        // copies, set cards, offers and responses, not on a cached opening.
        private static bool Bridge(Position p)
        {
            return p.Active(CardId.Baronne) || p.Active(CardId.Aeon) || p.Active(CardId.Madness) ||
                p.Active(CardId.Mechaba) || p.Active(CardId.Oceanus) ||
                p.Active(CardId.Chorozo) && p.Active(CardId.Virakam) && p.Extra.Contains(CardId.Madness) &&
                p.Find(CardId.Sorath, CardLocation.Grave) != null && p.Can(CardId.Sorath, 1) && p.Extended ||
                p.Active(CardId.Baybarron) && (p.Active(CardId.Virakam) || p.Find(CardId.Virakam, CardLocation.Hand) != null);
        }

        private static int Evaluate(Position p)
        {
            var field = p.Mine(CardLocation.MonsterZone).ToList();
            var hand = p.Mine(CardLocation.Hand).ToList();
            int score = hand.Count * 32 - p.Throws * 68 + p.Answers * 41 - p.Specials * 7 - p.Exposed;
            if (p.Tax) score -= p.Draws * 218 + Math.Max(0, p.Draws - 3) * 1100;
            score += field.Count * 37 + field.Where(c => c.CanAttack).Sum(c => c.Attack) / 55;
            if (p.Battle && p.EnemyBodies == 0 && p.EnemyLife > 0 &&
                field.Where(c => c.CanAttack).Sum(c => c.Attack) >= p.EnemyLife) score += 2900;
            if (p.Find(CardId.Meltdown, CardLocation.SpellZone) != null) score += 104;
            if (p.Active(CardId.Mechaba))
            {
                int types = hand.Select(c => NamedCard.Get(c.Id)).Where(c => c != null).Select(c => c.Type & 7).Distinct().Count();
                bool recycle = !p.NoGrave && p.Can(CardId.Invocation, 1) &&
                    p.Find(CardId.Invocation, CardLocation.Grave) != null && p.Find(CardId.Aleister, CardLocation.Removed) != null;
                score += 490 + types * 130 + (recycle ? 65 : 0);
                if (p.Tax && types >= 2 && (recycle || hand.Any(c => c.Id == CardId.Aleister))) score += 405;
            }
            if (p.Active(CardId.Oceanus)) score += 540;
            if (p.Active(CardId.Augoeides)) score += p.EnemyBodies > 0 ? 920 : 590;
            if (p.Active(CardId.Raidjin)) score += 590;
            if (p.Active(CardId.Aeon)) score += p.EnemyBodies > 0 ? 1130 : 680;
            if (p.Active(CardId.Omega)) score += p.EnemyBodies > 0 && p.Mine(CardLocation.Grave).Any(c => c.ExtraBody) ? 765 : 275;
            if (p.Active(CardId.Baronne))
            {
                score += 1400;
                // Under a resolved tax the live menu stops at Baronne.
                // Do not credit an Omega extension that will not be taken.
                if (!p.Tax && !p.NoBanish && !p.NoGrave && p.Can(CardId.Sorath, 1) && p.Extra.Contains(CardId.Omega) &&
                    p.Find(CardId.Sorath, CardLocation.Grave) != null && p.Find(CardId.Aleister, CardLocation.Grave) != null &&
                    p.Deck.Contains(CardId.Reminiscent)) score += p.Search ? 1100 : 425;
            }
            if (p.Active(CardId.Baybarron))
            {
                score += 210;
                if ((p.Active(CardId.Virakam) || hand.Any(c => c.Id == CardId.Virakam) && p.Can(CardId.Virakam) &&
                    p.Cards.Any(c => c.Player == 0 && c.Aleister &&
                        (c.Location == CardLocation.Grave || c.Location == CardLocation.MonsterZone))) &&
                    (p.Deck.Contains(CardId.Invocation) || hand.Any(c => c.Id == CardId.Invocation)))
                {
                    score += 620;
                    if (p.Find(CardId.Sword, CardLocation.Grave) != null && !p.NoGrave &&
                        p.Mine(CardLocation.Grave).Any(c => c.Fusion && c.Attribute != (int)CardAttribute.Fire)) score += 420;
                }
            }
            if (p.Active(CardId.Virakam)) score += 155;
            if (p.Active(CardId.Sorath) && p.Find(CardId.Sorath).Level == 6)
            {
                score += 155;
                if (p.Active(CardId.Gardna) && !p.NoGrave) score += 380;
                if (p.Find(CardId.Aleister) != null || p.Active(CardId.Chorozo)) score += 440;
            }
            if (p.Active(CardId.Gardna) && hand.Any(c => c.Id == CardId.Invocation) &&
                p.Find(CardId.Almiraj, CardLocation.Grave) != null && !p.NoBanish) score += 260;
            if (p.Active(CardId.Almiraj) && hand.Any(c => c.Id == CardId.Invocation)) score += 115;
            if (p.Find(CardId.Aleister) != null && hand.Any(c => c.Id == CardId.Invocation)) score += 110;
            if (p.Active(CardId.Reminiscent) && hand.Any(c => c.Id == CardId.Sword)) score += 140;
            return score;
        }

        private static int Disruption(Position p, Move root, Budget budget)
        {
            // Birth responds after a spell effect. With three live targets,
            // evaluate the cost of losing the spent Invocation before letting
            // the successful projection depend on its graveyard recovery.
            if (p.Birth && !p.NoBanish && root.Id == CardId.Invocation && root.Fusion == CardId.Sorath &&
                p.Find(CardId.Meltdown, CardLocation.SpellZone) == null)
            {
                if (budget.Full) return 0;
                budget.Nodes++;
                var exposed = Advance(p, root, false);
                if (exposed != null && exposed.Mine(CardLocation.Grave).Count() >= 3 &&
                    exposed.Find(CardId.Invocation, CardLocation.Grave) != null &&
                    exposed.Find(CardId.Aleister, CardLocation.Hand) == null &&
                    exposed.Find(CardId.Aleister) == null && exposed.Find(CardId.Aleister, CardLocation.Grave) == null)
                    return 2050;
            }
            if (p.EnemyCards == 0 || p.Tax || root.Kind == ExecutorType.SpSummon ||
                root.Fusion != 0 && p.Find(CardId.Meltdown, CardLocation.SpellZone) != null) return 0;
            var broken = Advance(p, root, true);
            if (broken == null) return 0;
            int value = Evaluate(broken), limit = Math.Min(Budget.Limit, budget.Nodes + 9);
            foreach (var fallback in Lines(broken, budget))
            {
                if (budget.Full || budget.Nodes >= limit) break;
                budget.Nodes++;
                var retry = Advance(broken, fallback, false);
                if (retry != null) value = Math.Max(value, Evaluate(retry));
            }
            return Math.Min(130, Math.Max(0, 550 - value) / 4);
        }

        private static Position Search(Position start, Offers menu, Budget budget)
        {
            Position best = null;
            int floor = Evaluate(start);
            var active = new List<Position> { start };
            var seen = new Dictionary<string, int>();
            for (int depth = 0; depth < 12 && active.Count > 0 && !budget.Full; depth++)
            {
                var next = new List<Position>();
                foreach (var p in active)
                {
                    if (budget.Full) break;
                    foreach (var m in Lines(p, budget))
                    {
                        if (budget.Full) break;
                        if (depth == 0 && !menu.Accepts(m)) continue;
                        budget.Nodes++;
                        var n = Advance(p, m, false);
                        if (n == null) continue;
                        if (depth == 0)
                        {
                            n.First = m;
                            n.Expected = n.Seen();
                            n.Risk = Disruption(p, m, budget);
                        }
                        n.Depth = depth + 1;
                        n.Grade = Evaluate(n) - n.Risk - n.Depth * 3;
                        string key = n.Key();
                        int prior;
                        if (seen.TryGetValue(key, out prior) && prior >= n.Grade) continue;
                        seen[key] = n.Grade;
                        if (n.Grade > floor && (best == null || n.Grade > best.Grade)) best = n;
                        if (!Bridge(n)) next.Add(n);
                    }
                }
                active = next.OrderByDescending(c => c.Grade).Take(18).ToList();
            }
            return best;
        }

        private static void Trace(string message)
        {
            Logger.DebugWriteLine("[Invoked/PLAN] " + message);
        }

        private bool Decide()
        {
            MainPhase menu = Duel.MainPhase;
            if (menu == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn ||
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 || ReferenceEquals(menu, _menu)) return false;
            _menu = menu;
            _responding = _stop = false;
            _chosen = null;
            if (_lifetime.IsCancellationRequested || !Bot.DeckTrackingActive) return false;
            var budget = new Budget { Token = _lifetime.Token };
            bool entered = false;
            try
            {
                entered = Capacity.Wait(Math.Max(0, Budget.Milliseconds - (int)budget.Clock.ElapsedMilliseconds), budget.Token);
                if (!entered || budget.Expired) return false;
                Position now = ReadPosition();
                if (_committed != null)
                {
                    Trace(_committed.Expected == now.Seen() ? "prediction matched" : "replan from current cards");
                    _committed = null;
                }
                bool lethal = now.Battle && now.EnemyBodies == 0 && now.EnemyLife > 0 &&
                    now.Mine(CardLocation.MonsterZone).Where(c => c.CanAttack).Sum(c => c.Attack) >= now.EnemyLife;
                _stop = lethal || now.Tax && (now.Active(CardId.Mechaba) || now.Active(CardId.Baronne) ||
                    now.Active(CardId.Aeon) || now.Active(CardId.Raidjin));
                if (_stop || Bridge(now) || Field(CardId.Oceanus) || Field(CardId.Mechaba)) return false;
                var result = Search(now, new Offers(menu, BlockedInvocation), budget);
                if (budget.Expired) return false;
                _chosen = result;
                Trace("nodes=" + budget.Nodes + " summons=" + _summons + (result == null ? " no improvement" :
                    " value=" + result.Grade + " risk=" + result.Risk + " depth=" + result.Depth +
                    " first=" + result.First.Id + " pickup=" + result.First.Pickup + " fusion=" + result.First.Fusion));
            }
            catch (OperationCanceledException) { _chosen = null; }
            finally { if (entered) Capacity.Release(); }
            return false;
        }

        private bool TryPlan()
        {
            Decide();
            if (_responding || _chosen == null || _lifetime.IsCancellationRequested || AI.SelectingEffectYn ||
                Duel.CurrentChain.Count != 0 || !ReferenceEquals(_menu, Duel.MainPhase)) return false;
            Move a = _chosen.First;
            if (a.Kind != Type || Card == null || Card.Id != a.Id || Card.Location != a.Location || Card.Controller != 0 ||
                !new Offers(Duel.MainPhase, BlockedInvocation).Accepts(a)) return false;
            if (Type == ExecutorType.Activate && (!Ready() || Index(a.Id, ActivateDescription) != a.Offset)) return false;
            if (Type == ExecutorType.SpSummon)
            {
                var pool = Bot.GetFaceupMonsters().ToList();
                var pair = new List<ClientCard>();
                foreach (var c in a.Spent)
                {
                    var found = pool.FirstOrDefault(c.Matches);
                    if (found == null) return false;
                    pool.Remove(found);
                    pair.Add(found);
                }
                if (a.Id == CardId.Almiraj && pair.Any(c => c.GetAttackPower() > 1000 || c.IsSpecialSummoned)) return false;
                if (a.Id == CardId.Baronne)
                {
                    if (!Synchro(10, CardId.Chorozo, CardId.Sorath)) return false;
                }
                else AI.SelectMaterials(pair);
            }
            if (a.Target != null)
            {
                var target = Bot.GetFaceupMonsters().Concat(Bot.Graveyard).Concat(Bot.Banished).FirstOrDefault(a.Target.Matches);
                if (target == null) return false;
                AI.SelectCard(target);
            }
            _committed = _chosen;
            _chosen = null;
            return true;
        }

        private void Disconnect(Exception error)
        {
            _lifetime.Cancel();
            _chosen = _committed = null;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            _responding = true;
            _chosen = null;
            _menu = Duel.MainPhase;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer != 0) return;
            _normalUsed = true;
            _summons++;
            // InternalOnSummoning clears the previous result before dispatch.
            // Revalidate this in-flight body on the actual field in ReadPosition.
            _normalAleister = Duel.SummoningCards.FirstOrDefault(c => c != null && c.Id == CardId.Aleister);
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer == 0) _summons += Math.Max(1, Duel.LastSummonedCards.Count);
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card != null && (currentPosition & (int)CardPosition.FaceDown) != 0) ResetBaronne(card);
            if (card == null || card.Controller != 0 || card.Location != CardLocation.SpellZone ||
                card.Id != CardId.InfiniteImpermanence) return;
            _flippedImpermanence.Remove(card);
            if ((previousPosition & (int)CardPosition.FaceDown) != 0 && (currentPosition & (int)CardPosition.FaceUp) != 0)
                _flippedImpermanence[card] = card.Sequence;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card != null) _flippedImpermanence.Remove(card);
            if (card != null && (currentLocation != (int)CardLocation.MonsterZone || card.IsFacedown())) ResetBaronne(card);
        }

        private void ResetBaronne(ClientCard card)
        {
            _spentBaronnes.Remove(card);
            if (_chainingBaronne == card) _chainingBaronne = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            if (Duel.Turn <= 1) _spentBaronnes.Clear();
            _baronneNegateUsed = false;
            _chainingBaronne = null;
            _flippedImpermanence.Clear();
            _avoidColumns = 0;
            _uses.Clear();
            _summons = 0;
            _normalAleister = null;
            _birthUsed = _chixiaoUsed = _normalUsed = _noDirect = _responding = _stop = false;
            _chosen = _committed = null;
            _menu = null;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            // Chixiao's search and negate share one use, even on a negated link.
            if (player == 1 && card != null && card.Id == CardId.Chixiao) _chixiaoUsed = true;
            if (player == 1 && card != null && card.Id == CardId.Baronne) _chainingBaronne = card;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            var link = Duel.GetCurrentSolvingChainInfo();
            // The once-per-turn limit is shared. Only this face-up copy stays
            // spent across turns, even if its activation was negated.
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Baronne) &&
                link.ActivateDescription == Util.GetStringId(CardId.Baronne, 1))
            {
                _baronneNegateUsed = true;
                if (_chainingBaronne != null && link.RelatedCard == _chainingBaronne &&
                    _chainingBaronne.IsFaceup() && Enemy.MonsterZone.Contains(_chainingBaronne))
                    _spentBaronnes.Add(_chainingBaronne);
            }
            if (link != null && link.ActivatePlayer == 1 && link.ActivateId == KashtiraBirth &&
                Index(KashtiraBirth, link.ActivateDescription) == 2) _birthUsed = true;
            if (link == null || link.ActivatePlayer != 0) return;
            int id = link.ActivateId, offset = Index(id, link.ActivateDescription);
            if (offset >= 0 && id != CardId.Aleister && (id != CardId.Invocation || offset == 1))
                _uses.Add(id * 16 + offset);
            if (Duel.IsCurrentSolvingChainNegated())
            {
                _committed = null;
                return;
            }
            if (id == CardId.LittleKnight && offset == 0) _noDirect = true;
            if (id == CardId.InfiniteImpermanence) RememberSetColumn(link);
        }

        private void RememberSetColumn(ChainInfo link)
        {
            // The host may omit our own zone hint and refresh target status after
            // this callback. Treat the column as a placement preference only.
            ClientCard source = link.RelatedCard;
            int column;
            if (source == null || !_flippedImpermanence.TryGetValue(source, out column) ||
                column < 0 || column >= 5 || link.ActivateController != 0 || link.ActivateLocation != CardLocation.SpellZone ||
                link.ActivateSequence != column || Bot.SpellZone[column] != source || !source.IsFaceup() ||
                source.IsDisabled() || link.Targets.Count != 1) return;
            ClientCard target = link.Targets[0];
            if (target != null && Enemy.MonsterZone.Contains(target) && target.IsFaceup())
                _avoidColumns |= 1 << column;
        }

        private bool AvailableBoost(ClientCard attacker, ClientCard target)
        {
            return attacker.HasType(CardType.Fusion) && Hand(CardId.Aleister) &&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Aleister) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand) &&
                !target.IsMonsterHasPreventActivationEffectInBattle() && !attacker.IsShouldNotBeMonsterTarget();
        }

        private ClientCard Finisher(ClientCard attacker, IEnumerable<ClientCard> offered)
        {
            if (attacker == null || offered == null || Enemy.LifePoints <= 0) return null;
            foreach (var target in offered.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetAttackPower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (!OnPreBattleBetween(attacker, target)) continue;
                int damage = attacker.RealPower - target.RealPower;
                if (damage >= Enemy.LifePoints || damage + 1000 >= Enemy.LifePoints &&
                    AvailableBoost(attacker, target)) return target;
            }
            return null;
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            var lethal = attackers.FirstOrDefault(c => Finisher(c, defenders) != null);
            return lethal ?? base.OnSelectAttacker(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            var winner = Finisher(attacker, legalTargets);
            return winner == null ? null : new List<ClientCard> { winner };
        }

        public override bool OnSelectBattleReplay()
        {
            if (_noDirect && Enemy.GetMonsterCount() == 0) return false;
            return base.OnSelectBattleReplay();
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (_noDirect && defenders.Count == 0) return null;
            var target = Finisher(attacker, defenders);
            if (target != null) return AI.Attack(attacker, target);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private bool _payRem;
        private int _lawAttribute;
        private readonly List<ClientCard> _paidMaterials = new List<ClientCard>();

        private bool ReminiscentEffect()
        {
            if (Card.Location == CardLocation.Hand)
            {
                if (Field(CardId.Gardna) || Field(CardId.Sorath) || Field(CardId.Aleister) &&
                    Hand(CardId.Invocation) && Bot.HasInExtra(CardId.Almiraj)) return false;
                var boost = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Fusion) || c.HasRace(CardRace.SpellCaster))
                    .OrderByDescending(c => c.Id == CardId.Madness).ThenByDescending(c => c.GetAttackPower()).FirstOrDefault();
                if (boost == null) return false;
                AI.SelectCard(boost);
                return true;
            }
            if (!Ready() || !DefaultCheckWhetherBotCanSearch() || CannotBanish()) return false;
            _payRem = true;
            return true;
        }

        private bool VirakamEffect()
        {
            if (!Ready()) return false;
            if (Index(Card.Id, ActivateDescription) != 2) return true;
            int n = Duel.CurrentChainInfo.Count;
            if (!Respond() || n < 2 || CannotBanish()) return false;
            var prior = Duel.CurrentChainInfo[n - 2];
            if (prior.ActivatePlayer != 0) return false;
            var data = NamedCard.Get(prior.ActivateId);
            return data != null && (data.Type & (int)CardType.Fusion) != 0;
        }

        private bool MechabaEffect()
        {
            if (!Ready() || !Respond()) return false;
            var source = Duel.GetCurrentChainCard();
            var link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1) return false;
            int type = source.Type & 7;
            if (type == 0)
            {
                var data = NamedCard.Get(link.ActivateId);
                if (data == null) return false;
                type = data.Type & 7;
            }
            if (type == 0 || DefaultCheckWhetherBotWillBeBanished((CardType)type, CardLocation.Hand)) return false;
            if (type != (int)CardType.Monster && (link.ActivateLocation == CardLocation.Grave ||
                link.ActivateLocation == CardLocation.Removed)) return false;
            var payment = Bot.Hand.Where(c => (c.Type & type) != 0)
                .OrderByDescending(c => Bot.Hand.Count(other => other.Id == c.Id))
                .ThenBy(c => c.IsCode(CardId.Aleister, CardId.Reminiscent, CardId.Invocation, CardId.CalledByTheGrave))
                .ThenBy(c => c.IsCode(CardId.AshBlossomJoyousSpring, CardId.MaxxC))
                .ThenByDescending(c => c.IsCode(CardId.Sword, CardId.Meltdown, CardId.Terraforming)).FirstOrDefault();
            if (payment == null) return false;
            AI.SelectCard(payment);
            return true;
        }

        private bool RaidjinEffect()
        {
            if (!Ready() || Duel.Player != 0 && !Respond() && Enemy.BattlingMonster == null) return false;
            var target = Enemy.GetFaceupMonsters().Where(c => !c.HasType(CardType.Link) && !c.HasType(CardType.Token) &&
                !c.IsShouldNotBeMonsterTarget()).OrderByDescending(c => c == Enemy.BattlingMonster)
                .ThenByDescending(c => c == Duel.GetCurrentChainCard()).ThenByDescending(c => c.GetAttackPower()).FirstOrDefault();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool SwordEffect()
        {
            if (Card.Location == CardLocation.Grave) return !OceanusPlan() || !Field(CardId.Baronne);
            // Returning Almiraj or the banished Aleister before the recycle
            // can strand Gardna. Preserve both until Sorath has bridged into
            // Omega, or spend Sword to recover if that bridge was interrupted.
            if (Duel.Player == 0 && !Field(CardId.Baronne) && !Field(CardId.Baybarron) &&
                !Field(CardId.Reminiscent) && Bot.HasInExtra(CardId.Baronne) &&
                (Field(CardId.Sorath) && (Field(CardId.Gardna) || Field(CardId.Chorozo)) ||
                    (Field(CardId.Aleister) || Field(CardId.Almiraj) || Field(CardId.Gardna)) &&
                    Hand(CardId.Invocation) && !CannotBanish())) return false;
            return Ready();
        }

        private static bool Invoked(int id)
        {
            return id == CardId.Aeon || id == CardId.Raidjin || id == CardId.Baybarron ||
                id == CardId.Oceanus || id == CardId.Omega || id == CardId.Augoeides ||
                id == CardId.Sorath || id == CardId.Mechaba;
        }

        private bool LawEffect()
        {
            if (!Ready()) return false;
            var targets = Duel.CurrentChainInfo.LastOrDefault();
            bool battle = Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStep;
            var target = Bot.GetFaceupMonsters().Where(c => Invoked(c.Id) &&
                (Respond() && (Duel.LastChainTargets.Contains(c) || targets != null && targets.Targets.Contains(c)) ||
                    battle && c.Attacked)).OrderByDescending(c => c.IsDisabled()).ThenBy(c => c.Attack).FirstOrDefault();
            if (target == null) return false;
            var data = NamedCard.Get(target.Id);
            if (data == null) return false;
            _lawAttribute = data.Attribute;
            AI.SelectCard(target);
            return true;
        }

        private IList<ClientCard> RemCost(IList<ClientCard> cards, int min, int max)
        {
            if (min != 1 || max != 1) return null;
            var offer = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Extra && Invoked(c.Id)).ToList();
            bool longRoute = Field(CardId.Baronne) || Bot.Banished.Any(c => c.IsFaceup() && c.Id == CardId.Sorath);
            // The search can draw Droll only after this cost. With neither
            // protection nor an alternate extender, keep the grave route
            // through Chorozo available even without a projected Law.
            bool hedge = !longRoute && Enemy.Hand.Count > 0 && !Hand(CardId.CalledByTheGrave) &&
                !Hand(CardId.Virakam) && !Hand(CardId.Invocation) && Bot.HasInExtra(CardId.Chorozo) &&
                Bot.HasInExtra(CardId.Aeon) && Bot.HasInExtra(CardId.Baybarron);
            int pick = hedge && offer.Any(c => c.Id == CardId.Sorath) || OceanusPlan()
                ? longRoute ? CardId.Raidjin : CardId.Sorath : CardId.Mechaba;
            return Prefer(offer, min, max, pick, longRoute ? CardId.Raidjin : CardId.Sorath, CardId.Augoeides, CardId.Raidjin);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_payRem && hint == HintMsg.Remove && !AI.HaveSelectedCards())
            {
                var paid = RemCost(cards, min, max);
                if (paid != null)
                {
                    _payRem = false;
                    return paid;
                }
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _chainingBaronne = null;
            _flippedImpermanence.Clear();
            _payRem = false;
            _lawAttribute = 0;
            if (_committed != null && _committed.First != null) _committed.First = null;
            _paidMaterials.Clear();
            _chosen = null;
        }

        private IList<ClientCard> Intended(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            var a = _committed == null ? null : _committed.First;
            if (a == null || a.Id != source || a.Fusion == 0 || max < 1) return null;
            if (hint == HintMsg.SpSummon)
            {
                var match = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Extra && c.Id == a.Fusion);
                if (match != null && min <= 1) return new List<ClientCard> { match };
                _committed = null;
                return null;
            }
            if (hint != HintMsg.FusionMaterial) return null;
            var answer = new List<ClientCard>();
            foreach (var piece in a.Spent)
            {
                var c = cards.FirstOrDefault(x => piece.Matches(x) && !_paidMaterials.Contains(x) && !answer.Contains(x));
                if (c != null) answer.Add(c);
                if (answer.Count == Math.Max(1, min)) break;
            }
            if (answer.Count < Math.Max(1, min) || answer.Count > max)
            {
                _committed = null;
                return null;
            }
            _paidMaterials.AddRange(answer);
            return answer;
        }

        private bool BlockedInvocation(ClientCard card)
        {
            // Only a confirmed zone hint rules out activation. An inferred
            // column remains a placement preference, and the GY effect is live.
            return card.Id == CardId.Invocation &&
                (card.Location == CardLocation.Hand || card.Location == CardLocation.SpellZone) &&
                DefaultCheckWhetherSpellActivateWillBeNegated(card);
        }

        public override bool OnPreActivate(ClientCard card)
        {
            return !BlockedInvocation(card) && base.OnPreActivate(card);
        }

        protected override bool DefaultSetForDiabellze()
        {
            if (Card == null || Card.Id != CardId.Invocation || infiniteImpermanenceNegatedColumns.Count == 0)
                return base.DefaultSetForDiabellze();
            if (!OnPreActivate(Card)) return false;

            // The offered blocked copy establishes that a Fusion is available.
            // Replace it only if there is no usable set Spell to activate first.
            var offered = Duel.MainPhase.ActivableCards.Where(c =>
                c.Location == CardLocation.SpellZone && c.IsFacedown() && c.IsSpell());
            if (!offered.Any(BlockedInvocation)) return base.DefaultSetForDiabellze();
            return Enemy.HasInMonstersZone(_CardId.DiabellzeOfTheOriginalSin, true, faceUp: true) &&
                !offered.Any(c => !BlockedInvocation(c)) && (QuickMechaba() || InvocationEffect());
        }

        private bool QuickMechaba()
        {
            return Card.Location != CardLocation.Grave && DrawTax() && Field(CardId.Aleister) &&
                Hand(CardId.EffectVeiler) && Bot.HasInExtra(CardId.Mechaba) && !CannotBanish() && Ready();
        }

        private bool InvocationEffect()
        {
            return Card.Location == CardLocation.Grave
                || CanSpendInvocation() && !(Hand(CardId.Reminiscent) && !_normalUsed && !Hand(CardId.Aleister)
                    && DefaultCheckWhetherBotCanSearch() && !CannotBanish())
                && !(Field(CardId.Sorath) && Field(CardId.Gardna) && Field(CardId.Aleister) && Bot.HasInExtra(CardId.Chorozo))
                && !(Field(CardId.Sorath) && Field(CardId.Chorozo) && Bot.HasInExtra(CardId.Baronne))
                && (!Field(CardId.Aleister) || !Hand(CardId.Sword));
        }

        private bool CanSpendInvocation()
        {
            // A second Invocation is useful only if we can keep the live
            // control bodies. Virakam and Aeon alone are not free material.
            if (Field(CardId.Mechaba) && Field(CardId.Oceanus)) return false;
            if (Field(CardId.Aeon))
            {
                if (Field(CardId.Madness) && Field(CardId.Mechaba)) return Bot.HasInExtra(CardId.Oceanus);
                if (Field(CardId.Madness) && OceanusPlan()) return Grave(CardId.Aleister) &&
                    (Grave(CardId.Gardna) || Grave(CardId.Sorath));
                return false;
            }
            if (Field(CardId.Baronne) && !Field(CardId.Madness) && !Field(CardId.Baybarron) &&
                (Hand(CardId.Sword) && Field(CardId.Reminiscent) || Field(CardId.Omega))) return false;
            return true;
        }

        private bool OceanusPlan()
        {
            // Madness spends a discard to find the missing Spell. Preserve the
            // cheaper opening unless we have Law or a spare copy to discard.
            return Bot.HasInExtra(CardId.Mechaba) && Bot.HasInExtra(CardId.Oceanus)
                && (Hand(CardId.Law) || Field(CardId.Madness) && Field(CardId.Aeon)
                    || Bot.Hand.GroupBy(c => c.Id).Any(group => group.Count() > 1));
        }

        private bool LockedRecovery()
        {
            return !DefaultCheckWhetherBotCanSearch() && !CannotBanish() && !Field(CardId.Baronne) &&
                Grave(CardId.Sorath) && Bot.HasInExtra(CardId.Aeon) && !Field(CardId.Virakam);
        }

        private bool ShortOceanus()
        {
            return OceanusPlan() && !Field(CardId.Baronne)
                && (Grave(CardId.Sorath) || Field(CardId.Madness));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            // Invocation can be activated from hand or set by Virakam.
            // Prefer confirmed zone hints over our inferred placement risk.
            if (player == 0 && location == CardLocation.SpellZone &&
                (_avoidColumns != 0 || infiniteImpermanenceNegatedColumns.Count != 0))
            {
                // Traps and Quick-Play Spells wait a turn. A Normal Spell set
                // under Diabellze can still be activated in this column now.
                if (Type == ExecutorType.SpellSet && Card != null && Card.Location == CardLocation.Hand &&
                    (Card.IsTrap() || Card.HasType(CardType.QuickPlay)) && (cardId == 0 || cardId == Card.Id) &&
                    Duel.GetCurrentSolvingChainInfo() == null)
                    return base.OnSelectPlace(cardId, player, location, available);
                int offered = available & Zones.SpellZones;
                int safe = offered;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    safe &= ~(1 << column);
                int preferred = safe & ~_avoidColumns;
                if (preferred != 0 && preferred != offered) return preferred;
                if (safe != 0 && safe != offered) return safe;
            }
            if (cardId == CardId.Oceanus && player == 0 && location == CardLocation.MonsterZone)
                return (available & 0x60) != 0 ? available & 0x60 : available & 31;
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool OceanusEffect()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase != DuelPhase.Main1 || _noDirect)
                return false;
            ClientCard attacker = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Fusion) && c.IsAttack() && !c.Attacked)
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (attacker == null || !Enemy.GetMonsters().Any()) return false;
            AI.SelectCard(attacker);
            return true;
        }

        private bool LittleKnightEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.LittleKnight, 0))
            {
                ClientCard target = Util.GetBestEnemyCard();
                if (target == null || Duel.Player == 0 && Enemy.GetMonsterCount() == 0) return false;
                AI.SelectCard(target);
                return true;
            }

            ClientCard enemy = Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).FirstOrDefault();
            if (enemy == null || !Respond()) return false;
            AI.SelectCard(Card);
            AI.SelectNextCard(enemy);
            return true;
        }

        private bool UseBody(params int[] ids)
        {
            List<ClientCard> bodies = Bot.GetFaceupMonsters().Where(c => ids.Contains(c.Id)).ToList();
            if (!ids.All(id => bodies.Any(c => c.Id == id))) return false;
            AI.SelectMaterials(ids.Select(id => bodies.First(c => c.Id == id)).ToList());
            return true;
        }

        private bool AleisterEffect()
        {
            if (Card.Location != CardLocation.Hand)
                return Ready() && DefaultCheckWhetherBotCanSearch();
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)) return false;
            // The Main Phase discard sets up Sorath's revival. In battle
            // the boost belongs to the actual fighting Fusion, even when
            // Sorath and Gardna are both still on the field.
            if (Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                Bot.BattlingMonster == null && Enemy.BattlingMonster == null &&
                Field(CardId.Gardna) && !Grave(CardId.Aleister))
            {
                var sorath = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Sorath &&
                    c.HasType(CardType.Fusion) && !c.IsDisabled());
                if (sorath == null) return false;
                AI.SelectCard(sorath);
                return true;
            }
            if (Bot.BattlingMonster == null || !Bot.BattlingMonster.HasType(CardType.Fusion)) return false;
            var mine = Bot.BattlingMonster;
            var rival = Enemy.BattlingMonster;
            int own = mine.IsAttack() ? mine.GetAttackPower() : mine.GetDefensePower();
            bool visible = rival != null && rival.IsFaceup();
            int enemy = visible ? rival.IsAttack() ? rival.GetAttackPower() : rival.GetDefensePower() : 0;
            bool lethal = Duel.Player == 0 && mine.IsAttack() && (rival == null || visible && rival.IsAttack()) &&
                Enemy.LifePoints > 0 && own - enemy < Enemy.LifePoints && own + 1000 - enemy >= Enemy.LifePoints;
            bool survive = Duel.Player == 1 && mine.IsAttack() && enemy - own >= Bot.LifePoints &&
                enemy - own - 1000 < Bot.LifePoints;
            if (!lethal && !survive && (!visible || own > enemy || own + 1000 < enemy)) return false;
            AI.SelectCard(mine);
            return true;
        }

        private bool SorathEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return !ShortOceanus() || Field(CardId.Madness);
            if (!Ready() || !Grave(CardId.Aleister) && Duel.Player == 0) return false;
            AI.SelectCard(CardId.Aleister, CardId.Reminiscent, CardId.Virakam);
            return true;
        }

        private ClientCard OmegaTarget(bool beforeFusion)
        {
            int count = Enemy.GetMonsterCount();
            if (count < 1 || count > 2) return null;
            var monsters = Enemy.GetFaceupMonsters();
            var chixiao = monsters.FirstOrDefault(c => c.Id == CardId.Chixiao);
            bool spent = chixiao != null && (_chixiaoUsed || DefaultCheckWhetherCardIsNegated(chixiao));
            if (count == 1)
            {
                if (chixiao != null) return !beforeFusion || spent ? chixiao : null;
                var lockCard = monsters.FirstOrDefault(c => c.Id == _CardId.DiabellzeOfTheOriginalSin);
                if (lockCard != null) return lockCard;
            }
            else if (!spent) return null;

            // Banish Baronne before its Standby revival. If Chixiao is also
            // present, save our destruction only when both negates are spent.
            return monsters.FirstOrDefault(c => c.Id == CardId.Baronne && !LiveBaronne(c));
        }

        private bool SaveBaronneForOmega()
        {
            var target = OmegaTarget(true);
            if (target == null || target.IsShouldNotBeTarget() || target.IsShouldNotBeMonsterTarget()) return false;
            if (Duel.Player != 0 || Duel.MainPhase == null || Duel.CurrentChain.Count != 0 || DrawTax() ||
                CannotBanish() || GraveLocked() || !Grave(CardId.Aleister) || !Bot.HasInExtra(CardId.Omega) ||
                !Bot.HasInDeck(CardId.Reminiscent) || !Hand(CardId.Sword) && !Searchable(CardId.Sword) ||
                DefaultCheckWhetherCardIdIsNegated(CardId.Sorath) || DefaultCheckWhetherCardIdIsNegated(CardId.Omega) ||
                !Bot.Graveyard.Any(c => c.Id != CardId.Sorath && c.IsExtraCard())) return false;
            return new Offers(Duel.MainPhase, BlockedInvocation).Accepts(
                new Move(CardId.Sorath, CardLocation.Grave, ExecutorType.Activate, 1));
        }

        private bool OmegaEffect()
        {
            if (Card.Location != CardLocation.MonsterZone) return true;
            if (Enemy.GetMonsterCount() == 0) return false;
            if (!Field(CardId.Baronne)) return true;
            var target = OmegaTarget(false);
            if (target == null) return true;
            if (!Ready() || CannotBanish() || GraveLocked() || target.IsShouldNotBeTarget() ||
                target.IsShouldNotBeMonsterTarget()) return false;

            // Both prompts are targets. Preserve Gardna for Mechaba on the
            // Oceanus route, or Chorozo as a third Fusion for Aeon.
            int keep = OceanusPlan() ? CardId.Gardna : CardId.Chorozo;
            var grave = Bot.Graveyard.Where(c => c.IsExtraCard()).OrderBy(c => c.Id == keep)
                .ThenBy(c => c.IsCode(CardId.Gardna, CardId.Chorozo)).ToList();
            if (grave.Count == 0) return false;
            AI.SelectCard(grave);
            AI.SelectNextCard(target);
            return true;
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(CardId.Baronne, 0)) return false;
            if (Field(CardId.Omega) && Bot.HasInDeck(CardId.Reminiscent))
            {
                // If Omega's removal failed, a held Sword cannot be activated
                // the turn Diabellze forces this Quick-Play Spell to be set.
                var lockCard = Enemy.GetFaceupMonsters().FirstOrDefault(c =>
                    c.Id == _CardId.DiabellzeOfTheOriginalSin && !DefaultCheckWhetherCardIsNegated(c) &&
                    !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
                if (lockCard != null && Hand(CardId.Sword) && !_uses.Contains(CardId.Sword * 16) &&
                    !DefaultSpellMustSetFirst() && !DefaultCheckAllAvailableSpellColumnNegated())
                    AI.SelectCard(lockCard);
                else AI.SelectCard(CardId.Omega);
                return true;
            }
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null || SaveBaronneForOmega()) return false;
            AI.SelectCard(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Aeon, 2) || desc == Util.GetStringId(CardId.Omega, 2)) return false;
            if (desc == Util.GetStringId(CardId.Meltdown, 0)) return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(CardId.Baybarron, 2)) return Enemy.Graveyard.Any(c => c.IsMonster());
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            var intended = Intended(source, cards, min, max, hint);
            if (intended != null) return intended;
            if (source == CardId.Meltdown && hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Aleister);
            if (source == CardId.Invocation && hint == HintMsg.SpSummon && DrawTax() &&
                !Field(CardId.Aeon) && !Field(CardId.Madness) &&
                cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Extra && c.Id == CardId.Mechaba))
                return Prefer(cards, min, max, CardId.Mechaba);
            if (source == CardId.Aeon && hint == HintMsg.Remove)
            {
                int count = Math.Min(max, cards.Count(c => c.Controller == 1 && c.Location != CardLocation.Extra));
                if (count < min) return cancelable || min == 0 ? new List<ClientCard>() : null;
                if (count == 0) return new List<ClientCard>();
                return Threat(cards.Where(c => c.Location != CardLocation.Extra).ToList(), count, max);
            }
            if (source == CardId.Law && hint == HintMsg.SpSummon && _lawAttribute != 0)
            {
                var offered = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Extra && Invoked(c.Id) &&
                    c.Data != null && c.Data.Attribute != _lawAttribute).ToList();
                return Prefer(offered, min, max, CardId.Mechaba, CardId.Augoeides, CardId.Raidjin, CardId.Oceanus, CardId.Sorath);
            }
            if (source == CardId.Reminiscent && hint == HintMsg.Remove) return RemCost(cards, min, max);
            // A destroyed Reminiscent can still resolve its paid search.
            // Sword cannot reach that body. Invocation can use either GY.
            if (source == CardId.Reminiscent && hint == HintMsg.AddToHand && !Field(CardId.Reminiscent) &&
                Grave(CardId.Reminiscent) && !CannotBanish() && !Hand(CardId.Invocation) &&
                !Bot.Banished.Any(c => c.IsFaceup() && c.IsCode(CardId.Aleister, CardId.Reminiscent)) &&
                Bot.Graveyard.Concat(Enemy.Graveyard).Any(c => c.IsMonster() && c.Id != CardId.Reminiscent))
                return Prefer(cards, min, max, CardId.Invocation, CardId.Sword);
            if (source == CardId.Reminiscent && hint == HintMsg.AddToHand && Hand(CardId.Sword))
                return Prefer(cards, min, max, CardId.Invocation, CardId.Sword);
            if (source == CardId.Sorath && hint == HintMsg.SpSummon && (ShortOceanus() || LockedRecovery()))
                return Prefer(cards, min, max, CardId.Aeon);
            if (source == CardId.Sword && hint == HintMsg.ReturnToHand && Field(CardId.Mechaba) && Field(CardId.Madness))
                return Prefer(cards, min, max, CardId.Invocation);
            if (source == CardId.Invocation && Field(CardId.Mechaba) && Field(CardId.Madness))
            {
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Oceanus);
                if (hint == HintMsg.FusionMaterial) return Prefer(cards, min, max,
                    CardId.Madness, CardId.Reminiscent, CardId.Omega, CardId.Aleister);
            }
            if (source == CardId.Invocation && OceanusPlan() && Field(CardId.Madness) && Field(CardId.Aeon))
            {
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Mechaba);
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Aleister, CardId.Gardna, CardId.Reminiscent, CardId.Sorath);
            }
            if (source == CardId.Madness && OceanusPlan())
            {
                if (cards.Any(c => c.Location == CardLocation.Deck))
                    return Prefer(cards, min, max, ShortOceanus() ? CardId.Law : CardId.Invocation);
                if (min == 1 && max == 1)
                {
                    ClientCard spare = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                        .OrderByDescending(c => Bot.Hand.Count(other => other.Id == c.Id))
                        .ThenBy(c => c.IsCode(CardId.Law, CardId.Invocation)).FirstOrDefault();
                    if (spare != null) return new List<ClientCard> { spare };
                }
            }
            if (source == CardId.Invocation || source == CardId.Sword || source == CardId.Sorath)
            {
                if (hint == HintMsg.SpSummon)
                {
                    if (source == CardId.Sorath) return Prefer(cards, min, max, CardId.Omega, CardId.Mechaba, CardId.Aleister, CardId.Reminiscent);
                    if (source == CardId.Sword) return Prefer(cards, min, max, CardId.Baybarron, CardId.Mechaba, CardId.Sorath, CardId.Augoeides);
                    return Prefer(cards, min, max, Field(CardId.Gardna) && !Field(CardId.Sorath) ? CardId.Sorath : CardId.Aeon,
                        CardId.Mechaba, CardId.Oceanus, CardId.Baybarron, CardId.Augoeides, CardId.Sorath, CardId.Raidjin);
                }
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Almiraj, CardId.Aleister, CardId.Sorath, CardId.Mechaba, CardId.Chorozo, CardId.Baybarron, CardId.Reminiscent);
                if (hint == HintMsg.ReturnToHand) return Prefer(cards, min, max, CardId.Reminiscent, CardId.Aleister, CardId.Invocation);
            }
            if (source == CardId.Masquerena && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.LittleKnight);
            if (source == CardId.Masquerena && hint == HintMsg.LinkMaterial)
                return Prefer(cards, min, max, CardId.Masquerena, CardId.Madness, CardId.Reminiscent, CardId.Virakam, CardId.Aeon, CardId.Baronne);
            if (source == CardId.Madness && cards.Any(c => c.IsCode(CardId.Law) && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, CardId.Law, CardId.Invocation);
            if (source == CardId.Virakam && hint == HintMsg.Set)
                return Prefer(cards, min, max, CardId.Invocation, CardId.Sword);
            if (source == CardId.Reminiscent || source == CardId.Virakam || source == CardId.Madness)
                return Prefer(cards, min, max, source == CardId.Reminiscent || Hand(CardId.Invocation) ? CardId.Sword : CardId.Invocation, CardId.Invocation, CardId.Law);
            if (source == CardId.Omega && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Reminiscent, CardId.Aleister);
            if (source == CardId.Law && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Mechaba, CardId.Augoeides, CardId.Sorath);
            if (hint == HintMsg.Remove || hint == HintMsg.Destroy || source == CardId.Raidjin)
                return Threat(cards, min, max);
            return null;
        }
    }
}
