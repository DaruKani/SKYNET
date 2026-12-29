using System;
using System.Threading;
using YGOSharp.OCGWrapper;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Big-Winged Berfomet's search
    // locks the Extra Deck to Fusions, so make Lars before tributing a revived Mirror.
    [Deck("Chimera", "AI_Chimera", "Normal")]
    public class ChimeraExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Mirror = 28954097; // Mirror Swordknight
            public const int Gazelle = 23076639; // Gazelle the King of Mythical Claws
            public const int Wing = 55461744; // Big-Winged Berfomet
            public const int Coatl = 92565383; // Cornfield Coatl
            public const int Apprentice = 58143852; // Nightmare Apprentice
            public const int Tao = 34541543; // Master Tao the Chanter
            public const int Abyss = 84478195; // Barrier Statue of the Abyss
            public const int Imp = 61173621; // Edge Imp Chain
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Fusion = 63136489; // Chimera Fusion
            public const int Patchwork = 34773082; // Frightfur Patchwork
            public const int Poly = 24094653; // Polymerization
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int King = 1769875; // Chimera the King of Phantom Beasts
            public const int Berfomet = 69601012; // Berfomet the Mythical King of Phantom Beasts
            public const int Guardian = 11321089; // Guardian Chimera
            public const int Lars = 35103106; // Evolzar Lars
            public const int IllusionBeast = 38264974; // Chimera the Illusion Beast
            public const int Dragostapelia = 69946549; // Predaplant Dragostapelia

            // Other card references
            public const int Kristya = 59509952; // Archlord Kristya
            public const int Dyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Jowgen = 41855169; // Jowgen the Spiritualist
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int VanityRuler = 72634965; // Vanity's Ruler
            public const int VanityTrap = 5851097; // Vanity's Emptiness
            public const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao
            public const int Taia = 56495147; // Swordsoul of Taia
            public const int MoYe = 20001443; // Swordsoul of Mo Ye
            public const int Baxia = 83755611; // Baxia, Brightness of the Yang Zing
            public const int Draco = 5041348; // Draco Berserker of the Tenyi
        }

        private const int FlyingBeast = 4796100; // Chimera the Flying Mythical Beast

        // Activation observations guide subsequent searches. Actual resources and
        // the available summons are always read again, even after a negated link.
        private readonly HashSet<int> _fieldEffects = new HashSet<int>();
        private bool _coatlDiscarded;
        private ChainInfo _materialLink;
        private List<ClientCard> _materials;

        public ChimeraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Spend a threatened set copy before the inherited Ash response.
            // The later revival keeps the usual hand trap priority.
            Executors.Insert(0, new CardExecutor(ExecutorType.Activate, CardId.CalledByTheGrave,
                () => Duel.CurrentChainInfo.Count == 2 && AnswerBaxia()));
            AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, () => Duel.CurrentChainInfo.Count == 1 && AnswerBaxia());
            AddExecutor(ExecutorType.Activate, CardId.Coatl, () => Card.Location != CardLocation.Hand && Respond() && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Mirror, MirrorNegate);
            AddExecutor(ExecutorType.Activate, CardId.Dragostapelia, () => NegateOnField(true));
            AddExecutor(ExecutorType.Activate, CardId.Lars, () => NegateOnField(false));
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() == 1
                && (Hand(CardId.Gazelle) || Hand(CardId.Mirror) || !DefaultCheckWhetherBotCanSearch()));

            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, UnlockStarter);

            // Chain order for King is Gazelle, Wing/Imp, then King. Berfomet
            // instead starts the chain before Gazelle on the Tao line.
            AddExecutor(ExecutorType.Activate, CardId.Berfomet, () => Card.Location == CardLocation.MonsterZone && Ready()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck));
            AddExecutor(ExecutorType.Activate, CardId.Gazelle, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Wing, WingEffect);
            AddExecutor(ExecutorType.Activate, CardId.Imp, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.King, () => Card.Location == CardLocation.MonsterZone && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Guardian, () => Ready() && EnemyBoard() && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.IllusionBeast, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Tao, () => Ready() && !UnderMaxxC());
            AddExecutor(ExecutorType.Activate, CardId.Apprentice, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, () => Card.Location == CardLocation.Grave && Ready());
            if (AI.Game != null && AI.Game.Connection != null) AI.Game.Connection.Disconnected += Disconnect;
            AddExecutor(ExecutorType.GoToEndPhase, () =>
            {
                Decide();
                return _stop && Duel.MainPhase != null && !Duel.MainPhase.CanBattlePhase &&
                    (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                    !Bot.Hand.Any(c => c.IsCode(CardId.Fusion, CardId.CalledByTheGrave, CardId.InfiniteImpermanence));
            });
            AddExecutor(ExecutorType.GoToBattlePhase, () => { Decide(); return _stop; });
            AddExecutor(ExecutorType.SpellSet, () => _stop && Card.IsCode(CardId.Fusion,
                CardId.CalledByTheGrave, CardId.InfiniteImpermanence) && Bot.GetSpellCountWithoutField() < 5 &&
                !ExposeSecondCalled());
            AddExecutor(ExecutorType.Activate, TryPlan);
            AddExecutor(ExecutorType.Summon, TryPlan);
            AddExecutor(ExecutorType.SpSummon, TryPlan);
            AddExecutor(ExecutorType.Activate, CardId.Coatl, () => Card.Location == CardLocation.Hand &&
                !_coatlDiscarded && CanSearch());

            AddExecutor(ExecutorType.Summon, CardId.Gazelle, () => !Hand(CardId.Mirror) || !UnderMaxxC() && CanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Mirror);
            AddExecutor(ExecutorType.Activate, CardId.Patchwork, CanSearch);
            AddExecutor(ExecutorType.SpSummon, CardId.Apprentice, SummonApprentice);
            AddExecutor(ExecutorType.SpSummon, CardId.Lars, SummonLars);
            AddExecutor(ExecutorType.Activate, CardId.Mirror, TributeMirror);
            AddExecutor(ExecutorType.Activate, CardId.King, ReviveFromGrave);
            AddExecutor(ExecutorType.Activate, CardId.Berfomet, ReviveBanished);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, Fuse);
            AddExecutor(ExecutorType.Activate, CardId.Poly, Fuse);

            AddExecutor(ExecutorType.Summon, CardId.Wing, TributeForWing);
            AddExecutor(ExecutorType.Summon, CardId.Abyss, () => !Field(CardId.Abyss) && !Hand(CardId.Fusion));
            AddExecutor(ExecutorType.Summon, CardId.Imp, () => !Hand(CardId.Fusion) && !Hand(CardId.Poly));
            foreach (int id in GuardianBodies)
                AddExecutor(ExecutorType.Summon, id, () => Duel.MainPhase != null &&
                    !_lifetime.IsCancellationRequested && GuardianNormal(Snapshot()));
            AddExecutor(ExecutorType.MonsterSet, CardId.Tao);
            AddExecutor(ExecutorType.MonsterSet, CardId.Coatl);
            AddExecutor(ExecutorType.MonsterSet, CardId.Imp, SetChain);
            AddExecutor(ExecutorType.MonsterSet, CardId.MaxxC, EmergencyBlock);
            AddExecutor(ExecutorType.MonsterSet, CardId.AshBlossomJoyousSpring, EmergencyBlock);
            AddExecutor(ExecutorType.SpellSet, CardId.Fusion, () => Bot.GetSpellCountWithoutField() < 5);
            AddExecutor(ExecutorType.Activate, _CardId.MonsterReborn, DefaultMonsterReborn);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, () => DefaultSpellSet() && !ExposeSecondCalled());
        }

        private bool ExposeSecondCalled()
        {
            // Blackout needs two targets. With Polymerization in the graveyard,
            // each active Guardian leaves the first set copy as the only target.
            if (Card.Id != CardId.CalledByTheGrave || Bot.GetSpellCount() != 1 ||
                !Bot.GetSpells().Any(c => c.Id == CardId.CalledByTheGrave && c.IsFacedown())) return false;
            if (Bot.GetMonsterCount() != 0 && (!Grave(CardId.Poly) ||
                Bot.GetMonsters().Any(c => !c.IsFaceup() || c.Id != CardId.Guardian || DefaultCheckWhetherCardIsNegated(c))))
                return false;
            return Enemy.GetFaceupMonsters().Any(c => Race(c, CardRace.Wyrm)) &&
                Enemy.SpellZone.Take(5).Any(c => c != null && c.IsFacedown());
        }

        public override bool OnPreActivate(ClientCard card)
        {
            if (!base.OnPreActivate(card)) return false;
            if (card.Id == CardId.CalledByTheGrave && Duel.LastChainPlayer == 1)
            {
                if (BaxiaTarget(card) != null) return true;
                // A redirected discard may leave an unrelated legal target.
                // Any copy of the activating monster's original name suffices.
                var link = Duel.CurrentChainInfo.LastOrDefault();
                return link != null && link.ActivatePlayer == 1 && link.ActivateOriginalCodeRule > 0 &&
                    Enemy.Graveyard.Any(c => c.Controller == 1 && c.Location == CardLocation.Grave &&
                        c.IsMonster() && c.OriginalCodeRule == link.ActivateOriginalCodeRule);
            }
            return card.Id != CardId.AshBlossomJoyousSpring || card.Location != CardLocation.Hand || !SaveAshForGuardian();
        }

        private ClientCard BaxiaTarget(ClientCard called)
        {
            if (called.Location != CardLocation.SpellZone || !called.IsFacedown()) return null;
            var links = Duel.CurrentChainInfo;
            if (links.Count == 1)
            {
                // Removing the exact revival target prevents the summon even
                // when Baxia can still destroy its other target.
                var revive = links[0];
                if (revive.ActivatePlayer != 1 || !revive.IsActivateCode(CardId.Baxia) ||
                    revive.ActivateLocation != CardLocation.MonsterZone || revive.ActivateDescription != Util.GetStringId(CardId.Baxia, 1) ||
                    DefaultCheckWhetherCardIsNegated(revive.RelatedCard) || revive.Targets.Count != 2 ||
                    !revive.Targets.Any(c => c.Controller == 1 && c.IsOnField())) return null;
                return revive.Targets.FirstOrDefault(c => c.Controller == 1 && c.Location == CardLocation.Grave &&
                    c.IsMonster() && Enemy.Graveyard.Contains(c));
            }

            // Both triggers can be ordered either way. Spend only the set copy
            // Baxia will shuffle, leaving the other copy available for a revival.
            if (links.Count != 2) return null;
            int index = links[0].IsActivateCode(CardId.Baxia) ? 0 : 1;
            var shuffle = links[index];
            var draw = links[1 - index];
            if (shuffle.ActivatePlayer != 1 || !shuffle.IsActivateCode(CardId.Baxia) ||
                shuffle.ActivateLocation != CardLocation.MonsterZone || shuffle.ActivateDescription != Util.GetStringId(CardId.Baxia, 0) ||
                DefaultCheckWhetherCardIsNegated(shuffle.RelatedCard) ||
                !shuffle.Targets.Contains(called) || draw.ActivatePlayer != 1 || !draw.IsActivateCode(CardId.MoYe) ||
                draw.ActivateLocation != CardLocation.Grave || DefaultCheckWhetherCardIdIsNegated(CardId.MoYe)) return null;
            var target = draw.RelatedCard;
            return target.Controller == 1 && target.Location == CardLocation.Grave && Enemy.Graveyard.Contains(target) &&
                target.OriginalCodeRule == draw.ActivateOriginalCodeRule ? target : null;
        }

        private bool AnswerBaxia()
        {
            if (!Respond() || !UniqueFaceupSpell()) return false;
            var target = BaxiaTarget(Card);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool SaveAshForGuardian()
        {
            // Ash can stop Taia's send here, but the lower search still resolves.
            var links = Duel.CurrentChainInfo;
            if (Duel.Player != 1 || links.Count < 2) return false;
            var send = links[links.Count - 1];
            var search = links[links.Count - 2];
            if (send.ActivatePlayer != 1 || !send.IsActivateCode(CardId.Taia) || send.ActivateLocation != CardLocation.Grave ||
                search.ActivatePlayer != 1 || !search.IsActivateCode(CardId.Chixiao) ||
                search.ActivateLocation != CardLocation.MonsterZone || search.ActivateDescription != Util.GetStringId(CardId.Chixiao, 0))
                return false;

            if (Bot.GetMonsterCount() != 0 || !Bot.HasInExtra(CardId.Guardian) ||
                Hand(CardId.Gazelle) || Hand(CardId.Mirror) || Hand(CardId.Coatl) || Hand(CardId.Apprentice)) return false;
            var bodies = Bot.Hand.Where(c => c.IsMonster()).ToList();
            if (bodies.Count(c => c.Id == CardId.AshBlossomJoyousSpring) != 1) return false;
            int names = bodies.Select(c => c.CurrentCode).Distinct().Count();
            // Patchwork can supply Poly and at most one new name. The actual
            // Guardian setup still waits for the search to resolve.
            if (Hand(CardId.Patchwork) && Bot.HasInDeck(CardId.Imp) && Bot.HasInDeck(CardId.Poly))
            {
                int afterPatchwork = names + (Hand(CardId.Imp) ? 0 : 1);
                if (afterPatchwork >= 3) return afterPatchwork == 3;
            }
            return names >= 2 && names <= 3 && (Hand(CardId.Poly) || Hand(CardId.Fusion) &&
                bodies.Any(c => Race(c, CardRace.Beast | CardRace.Fiend)));
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.MonsterZone)
                _fieldEffects.Add(card.Id);
            if (card.IsCode(CardId.Coatl) && card.Location == CardLocation.Hand)
                _coatlDiscarded = true;
        }

        public override void OnChainEnd()
        {
            _materialLink = null;
            _materials = null;
            _negateTarget = null;
            _illusionChoice = false;
            if (_beast == null) _beastMaterials = 0;
            _accepted = null;
            _chosen = null;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _uses.Clear();
            _illusionChoice = false;
            if (_beast != null && !Bot.MonsterZone.Contains(_beast)) { _beast = null; _beastMaterials = 0; }
            _normal = _procedure = _fusionOnly = _graveIllusions = _rip = _response = _stop = false;
            _accepted = null;
            _chosen = null;
            _prediction = null;
            _negateTarget = null;
            _menu = null;
            _fieldEffects.Clear();
            _coatlDiscarded = false;
            _materialLink = null;
            _materials = null;
            base.OnNewTurn();
        }

        // Search uses only copied public facts and our own ledger. A body
        // keeps its original ID, current name and actual field slot separate.
        private sealed class Body
        {
            public readonly int Id, Name, Slot, Level, Attribute, Race, Type, Attack;
            public readonly bool Disabled, CanAttack;
            public Body(int id, int slot = -1, ClientCard card = null, bool defence = false)
            {
                var data = NamedCard.Get(id);
                Id = id;
                Slot = slot;
                Disabled = card != null && card.IsDisabled();
                Name = card != null && card.CurrentCode > 0 ? card.CurrentCode : id;
                if (card == null && slot >= 0 && Flying(id)) Name = FlyingBeast;
                Level = card != null && card.Level > 0 ? card.Level : data == null ? 0 : data.Level;
                Attribute = card != null && card.Attribute > 0 ? card.Attribute : data == null ? 0 : data.Attribute;
                Race = card != null && card.Race > 0 ? card.Race : data == null ? 0 : data.Race;
                Type = card != null && card.Type > 0 ? card.Type : data == null ? 0 : data.Type;
                Attack = card != null ? card.GetAttackPower() : data == null ? 0 : data.Attack;
                CanAttack = !defence && (card == null || !card.Attacked && card.IsAttack());
            }

            public bool Field { get { return Slot >= 0; } }
            public bool Is(CardRace race) { return (Race & (int)race) != 0; }
            public bool Is(CardType type) { return (Type & (int)type) != 0; }
            public bool Matches(ClientCard c)
            {
                return c != null && c.Controller == 0 && c.Id == Id &&
                    (!Field ? c.Location == CardLocation.Hand : c.Location == CardLocation.MonsterZone &&
                    c.IsFaceup() && (c.Sequence == Slot || c.CurrentCode == Name));
            }
        }

        private sealed class Move
        {
            public readonly int Id, Offset;
            public readonly ExecutorType Kind;
            public readonly CardLocation Location;
            public int Pay, Target, Search, Send;
            public Body[] Pair = new Body[0];

            public Move(int id, CardLocation from = CardLocation.Hand, ExecutorType kind = ExecutorType.Activate, int offset = 0)
            {
                Id = id;
                Location = from;
                Kind = kind;
                Offset = offset;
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

            public Offers(MainPhase live)
            {
                foreach (ClientCard card in live.SummonableCards.Where(c => c != null && c.Controller == 0))
                    _entries.Add(Key(ExecutorType.Summon, card.Id, card.Location, 0));
                foreach (ClientCard card in live.SpecialSummonableCards.Where(c => c != null && c.Controller == 0))
                    _entries.Add(Key(ExecutorType.SpSummon, card.Id, card.Location, 0));
                for (int i = 0; i < live.ActivableCards.Count && i < live.ActivableDescs.Count; i++)
                {
                    var c = live.ActivableCards[i];
                    if (c == null || c.Controller != 0 || c.IsDisabled()) continue;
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
            public List<int> Hand = new List<int>(), Deck = new List<int>(), Extra = new List<int>();
            public List<int> Grave = new List<int>(), Back = new List<int>();
            public List<Body> Field = new List<Body>();
            public HashSet<int> Uses = new HashSet<int>();
            public int Open, Zones, EnemyCards, EnemyHand, EnemyLife, Weakest, EnemyCount, Specials, Draws;
            public bool Normal, FusionOnly, GraveIllusions, DarkOnly, CanSearch, CanDraw, DeckLock;
            public bool Redirect, RedirectHand, RedirectDeck, RedirectSpell, NoBanish, Battle, Maxx, Fuwalos;
            public bool Rip, Procedure, GuardianBlocked, PreserveGazelle;
            public int PendingDraws, Removed, Depth, Value, Risk, Attacks;
            public Move First;
            public string Expected;

            public Position Copy()
            {
                var p = (Position)MemberwiseClone();
                p.Hand = new List<int>(Hand);
                p.Deck = new List<int>(Deck);
                p.Extra = new List<int>(Extra);
                p.Grave = new List<int>(Grave);
                p.Back = new List<int>(Back);
                p.Field = new List<Body>(Field);
                p.Uses = new HashSet<int>(Uses);
                return p;
            }

            public bool Has(int id) { return Field.Any(c => c.Id == id); }
            public bool Active(int id) { return Field.Any(c => c.Id == id && !c.Disabled); }
            public bool Can(int id, int effect = 0) { return !Uses.Contains(id * 16 + effect); }
            public bool Use(int id, int effect = 0) { return Uses.Add(id * 16 + effect); }
            public bool Tax { get { return Maxx || Fuwalos; } }
            public bool Lock { get { return DarkOnly || Active(CardId.Abyss); } }
            public bool Chimera { get { return Field.Any(c => c.Name == FlyingBeast); } }
            public bool Quick { get { return Back.Contains(CardId.Fusion) || Zones > 0 && Hand.Contains(CardId.Fusion); } }

            public bool Fetch(int id)
            {
                if (!CanSearch || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public bool Put(int id, bool special, bool taxed = false, bool defence = false)
            {
                if (Open == 0 || special && Lock && !IsDark(id)) return false;
                int slot = Enumerable.Range(0, 5).First(i => (Open & (1 << i)) != 0);
                Open &= ~(1 << slot);
                Field.Add(new Body(id, slot, null, defence));
                if (special)
                {
                    Specials++;
                    if (Maxx) Draws++;
                    if (taxed && Fuwalos) Draws++;
                }
                return true;
            }

            public bool Spend(Body c, bool overlay = false)
            {
                if (c.Field)
                {
                    if (!Field.Remove(c)) return false;
                    if (c.Slot < 5) Open |= 1 << c.Slot;
                }
                else if (!Hand.Remove(c.Id)) return false;
                if (!overlay && !(c.Field ? Redirect : RedirectHand)) Grave.Add(c.Id);
                return true;
            }

            private static string Names(IEnumerable<int> cards) { return string.Join(",", cards.OrderBy(i => i)); }
            public string Seen()
            {
                return Names(Hand) + "/" + Names(Grave) + "/" + Names(Field.Select(c => c.Id)) + "/" +
                    Names(Back) + "/" + FusionOnly + "/" + GraveIllusions + "/" + Normal + "/" + Rip;
            }

            public string Key()
            {
                return Seen() + "/" + Names(Extra) + "/" + Names(Deck) + "/" + Names(Uses) + "/" + Procedure +
                    "/" + Draws + "/" + Open + "/" + Zones + "/" + PendingDraws + "/" + Removed + "/" + Attacks +
                    "/" + EnemyCards + "/" + Weakest + "/" + string.Join(",", Field.Select(c => c.Slot + "-" + c.Name + "-" + c.Level + "-" + c.Race +
                        "-" + c.Type + "-" + c.Attribute + "-" + c.Attack + "-" + c.Disabled + "-" + c.CanAttack));
            }
        }

        private sealed class Budget
        {
            public const int Milliseconds = 125, Limit = 1600;
            public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
            public CancellationToken Token;
            public int Nodes;
            public bool Expired { get { return Token.IsCancellationRequested || Clock.ElapsedMilliseconds >= Milliseconds; } }
            public bool Full { get { return Nodes >= Limit || Expired; } }
        }

        private static readonly SemaphoreSlim Capacity = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<int> _uses = new HashSet<int>();
        private MainPhase _menu;
        private Position _chosen;
        private Move _accepted;
        private string _prediction;
        private bool _normal, _procedure, _fusionOnly, _graveIllusions, _rip, _response, _stop;

        private static int Index(int id, int desc)
        {
            return desc <= 0 ? 0 : desc >= id * 16 && desc < id * 16 + 16 ? desc - id * 16 : -1;
        }

        private static bool IsDark(int id)
        {
            var data = NamedCard.Get(id);
            return data != null && data.Attribute == (int)CardAttribute.Dark;
        }

        private static bool Flying(int id)
        {
            return id == CardId.King || id == CardId.Berfomet || id == CardId.IllusionBeast;
        }

        private static readonly int[] Engine =
        {
            CardId.Mirror, CardId.Gazelle, CardId.Wing, CardId.Apprentice, CardId.Coatl, CardId.Tao, CardId.Abyss,
            CardId.Fusion, CardId.Imp, CardId.Patchwork, CardId.Poly
        };

        private Position Snapshot(ClientCard proposedNegate = null)
        {
            var p = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Back = Bot.GetSpells().Where(c => c.IsCode(CardId.Fusion, CardId.Poly, CardId.Patchwork) &&
                    c.IsFacedown()).Select(c => c.Id).ToList(),
                Normal = !_normal, Procedure = _procedure, FusionOnly = _fusionOnly, GraveIllusions = _graveIllusions,
                Uses = new HashSet<int>(_uses), Rip = _rip,
                CanSearch = DefaultCheckWhetherBotCanSearch(), CanDraw = DefaultCheckWhetherBotCanDraw(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                RedirectHand = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                RedirectDeck = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck),
                RedirectSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                NoBanish = resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                    Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                    Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                DarkOnly = Enemy.HasInMonstersZone(CardId.Abyss, true, false, true),
                DeckLock = Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                GuardianBlocked = Enemy.GetFaceupMonsters().Any(c => c != proposedNegate && BlocksSpecialSummons(c)) ||
                    Enemy.GetSpells().Concat(Bot.GetSpells()).Any(c => c.IsFaceup() && !c.IsDisabled() &&
                        c.IsCode(CardId.VanityTrap, _CardId.ImperialOrder)) ||
                    DefaultSpellMustSetFirst() && !Bot.HasInSpellZone(CardId.Poly),
                EnemyHand = Enemy.Hand.Count, EnemyLife = Enemy.LifePoints,
                EnemyCount = Enemy.GetMonsterCount(), EnemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount(),
                Weakest = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsMonsterDangerous() &&
                    !c.IsMonsterHasPreventActivationEffectInBattle()).Select(c => c.GetAttackPower()).DefaultIfEmpty(-1).Min(),
                Battle = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase,
                Zones = Enumerable.Range(0, 5).Count(i => Bot.SpellZone[i] == null)
            };
            for (int i = 0; i < Bot.MonsterZone.Length; i++)
            {
                var card = Bot.MonsterZone[i];
                if (card == null && i < 5) p.Open |= 1 << i;
                if (card != null && card.IsFaceup()) p.Field.Add(new Body(card.Id, i, card));
            }
            foreach (int id in Engine) p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            return p;
        }

        private bool KeepGazelleInHand(Position p, Offers offers)
        {
            if (!p.Normal || p.Open == 0 || p.Zones == 0 || p.Tax || p.NoBanish || p.Lock || p.DeckLock ||
                p.GuardianBlocked || !p.CanSearch || !p.Can(CardId.Draco) || !p.Can(CardId.Mirror) || !p.Can(CardId.Wing) ||
                !offers.Accepts(SummonMove(CardId.Gazelle)) || !offers.Accepts(SummonMove(CardId.Mirror)) ||
                !Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.Draco && !DefaultCheckWhetherCardIsNegated(c))) return false;
            if (offers.Accepts(new Move(CardId.Apprentice, CardLocation.Hand, ExecutorType.SpSummon)) ||
                Duel.MainPhase.ActivableCards.Any(c => c != null && c.Controller == 0 && !DefaultCheckWhetherCardIsNegated(c) &&
                    c.IsCode(CardId.Coatl, CardId.Patchwork, CardId.Fusion, CardId.Poly))) return false;

            // Mirror leaves as cost. Even if Draco banishes Wing, its search
            // leaves the only Beast and a spare Illusion to fuse for Berfomet.
            return Bot.GetMonsterCount() == 0 && Bot.Hand.Count(c => Race(c, CardRace.Beast | CardRace.Fiend)) == 1 &&
                Bot.Hand.Count(c => Race(c, CardRace.Illusion)) >= 2 && p.Deck.Contains(CardId.Wing) &&
                p.Deck.Contains(CardId.Fusion) && p.Extra.Contains(CardId.Berfomet) &&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Mirror) && !DefaultCheckWhetherCardIdIsNegated(CardId.Wing) &&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Fusion);
        }

        private static Move SummonMove(int id, int add = 0)
        {
            return new Move(id, CardLocation.Hand, ExecutorType.Summon) { Search = add };
        }

        private static int GazellePick(Position p)
        {
            if (!p.CanSearch || !p.Can(CardId.Gazelle)) return 0;
            if (p.Quick && !p.Hand.Contains(CardId.Wing) && p.Deck.Contains(CardId.Wing)) return CardId.Wing;
            return p.Deck.Contains(CardId.Fusion) ? CardId.Fusion : p.Deck.Contains(CardId.Wing) ? CardId.Wing : 0;
        }

        private static int FindIllusion(Position p, bool gazelle)
        {
            if (!p.CanSearch) return 0;
            if (gazelle && !p.Tax && !p.Procedure && p.Can(CardId.Apprentice) &&
                !p.Hand.Contains(CardId.Apprentice) && p.Deck.Contains(CardId.Apprentice) &&
                (p.Has(CardId.Berfomet) || p.Has(CardId.King) && !p.Has(CardId.Mirror) &&
                (p.Hand.Contains(CardId.Poly) || p.Hand.Contains(CardId.Patchwork)))) return CardId.Apprentice;
            if (p.Can(CardId.Coatl) && !p.Grave.Contains(CardId.Coatl) && !p.Hand.Contains(CardId.Coatl)
                && p.Deck.Contains(CardId.Coatl)) return CardId.Coatl;
            if (p.Deck.Contains(CardId.Mirror)) return CardId.Mirror;
            return gazelle && p.Deck.Contains(CardId.Apprentice) ? CardId.Apprentice : 0;
        }

        private static int Discard(Position p, int id)
        {
            if (id == CardId.Imp && p.Can(CardId.Imp) && p.Deck.Contains(CardId.Patchwork) &&
                !p.RedirectHand && p.CanSearch) return 0;
            if (id == CardId.Abyss || id == CardId.Tao && p.Grave.Contains(CardId.Mirror)) return 1;
            if (p.Hand.Count(v => v == id) > 1) return 2;
            if (id == CardId.Patchwork && (!p.Can(id) || !p.Deck.Contains(CardId.Poly))) return 3;
            if (id == CardId.Imp || id == CardId.HarpiesFeatherDuster && p.EnemyCards == 0) return 4;
            if (id == CardId.Tao || id == CardId.InfiniteImpermanence) return 5;
            if (id == CardId.Fusion || id == CardId.Poly || id == CardId.Gazelle || id == CardId.Mirror) return 11;
            return 7;
        }

        // Prefer Chain. If the Fiend is in hand, a spare hand trap can
        // supply Guardian's field material. Keep Ash live if the spell fails.
        private static readonly int[] GuardianBodies = { CardId.Imp, CardId.MaxxC, CardId.AshBlossomJoyousSpring };

        private static bool GuardianNormal(Position p)
        {
            if (!p.Normal || p.Open == 0 || p.Field.Count != 0 ||
                p.EnemyCount == 0 || p.GuardianBlocked || !p.CanDraw || !p.Can(CardId.Guardian) ||
                p.Tax || !p.Extra.Contains(CardId.Guardian)) return false;
            bool poly = p.Back.Contains(CardId.Poly) || p.Zones > 0 && p.Hand.Contains(CardId.Poly);
            if (!poly && (p.Zones == 0 || !p.Hand.Contains(CardId.Fusion))) return false;
            if (p.Hand.Contains(CardId.Gazelle) || p.Hand.Contains(CardId.Mirror) ||
                p.Hand.Contains(CardId.Apprentice) || p.Hand.Contains(CardId.Coatl)) return false;
            var names = p.Hand.Distinct().Select(id => new Body(id)).Where(c => c.Is(CardType.Monster)).ToList();
            return names.Count >= 3 && (poly || names.Any(c => c.Is(CardRace.Beast | CardRace.Fiend)));
        }

        private bool EmergencyBlock()
        {
            if (_lifetime.IsCancellationRequested || Duel.Player != 0 || Duel.MainPhase == null ||
                Duel.CurrentChain.Count != 0 || Bot.GetMonsterCount() != 0 || Bot.LifePoints <= 0 ||
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            return Enemy.GetFaceupMonsters().Where(c => c.IsAttack())
                .Sum(c => Math.Max(0, c.GetAttackPower())) >= Bot.LifePoints;
        }

        private bool SetChain()
        {
            if (EmergencyBlock()) return true;
            // A stranded Fiend can still replace itself when sent from
            // the field. Do not rely on the trigger through a redirect.
            return !_lifetime.IsCancellationRequested && Duel.Player == 0 && Duel.MainPhase != null &&
                Duel.CurrentChain.Count == 0 && Bot.GetMonsterCount() == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone) &&
                DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Patchwork) &&
                Bot.HasInDeck(CardId.Imp) && Bot.HasInDeck(CardId.Poly);
        }

        private static IEnumerable<Move> Lines(Position p, Budget budget)
        {
            bool mirror = p.Hand.Contains(CardId.Mirror);
            bool gazelle = p.Hand.Contains(CardId.Gazelle);
            if (GuardianNormal(p))
            {
                foreach (int id in GuardianBodies)
                    if (p.Hand.Contains(id)) yield return SummonMove(id);
            }
            if (p.Open != 0 && p.Normal && gazelle && !p.PreserveGazelle) yield return SummonMove(CardId.Gazelle, GazellePick(p));
            // A safe Gazelle Normal keeps Mirror as material and avoids
            // Wing's Extra Deck restriction.
            if (p.Open != 0 && p.Normal && mirror && (p.PreserveGazelle || !gazelle || !p.CanSearch ||
                !p.Can(CardId.Gazelle) || p.Tax || !p.Deck.Contains(CardId.Fusion)))
                yield return SummonMove(CardId.Mirror);
            if (p.CanSearch && p.Hand.Contains(CardId.Coatl) && p.Can(CardId.Coatl))
            {
                bool pure = gazelle && p.Normal && !p.FusionOnly && !p.Lock && !p.Tax &&
                    p.Deck.Contains(CardId.Mirror) && p.Deck.Contains(CardId.Tao) && p.Can(CardId.Tao) &&
                    p.Extra.Contains(CardId.Lars) && p.Extra.Contains(CardId.Berfomet) &&
                    p.Hand.Count >= 3 && !p.RedirectDeck && !p.RedirectHand && !p.Redirect;
                foreach (int id in new[] { CardId.Gazelle, CardId.Mirror, CardId.Wing })
                    if (p.Deck.Contains(id) && (!p.Hand.Contains(id) || p.Chimera) &&
                        !(pure && id == CardId.Wing && !mirror))
                        yield return new Move(CardId.Coatl) { Search = id };
            }
            bool patch = p.CanSearch && p.Can(CardId.Patchwork) && p.Deck.Contains(CardId.Poly) &&
                p.Deck.Contains(CardId.Imp) && (p.Hand.Contains(CardId.Patchwork) && p.Zones > 0 ||
                    p.Back.Contains(CardId.Patchwork));
            if (patch)
            {
                if (p.Hand.Contains(CardId.Patchwork) && p.Zones > 0) yield return new Move(CardId.Patchwork);
                if (p.Back.Contains(CardId.Patchwork)) yield return new Move(CardId.Patchwork, CardLocation.SpellZone);
            }
            // A spent Chain can be replaced via Patchwork before paying
            // Apprentice. Keep the remaining interaction in hand.
            bool spare = patch && !p.Can(CardId.Imp) && p.Active(CardId.King) &&
                !p.Hand.Contains(CardId.Imp) && !p.Tax && p.EnemyCards == 0;
            if (!spare && p.Open != 0 && !p.Procedure && p.Hand.Contains(CardId.Apprentice) &&
                (!p.Tax || p.Hand.Count > 1 && !p.Chimera && !mirror && !gazelle))
            {
                var costs = new List<int>(p.Hand);
                costs.Remove(CardId.Apprentice);
                bool replace = costs.Contains(CardId.Imp) && Discard(p, CardId.Imp) == 0 &&
                    !p.Has(CardId.Gazelle) && p.Can(CardId.Patchwork) && p.Deck.Contains(CardId.Poly);
                foreach (int id in costs.Distinct().OrderBy(v => Discard(p, v)).Take(2))
                    if (Discard(p, id) < 10 && (!replace || id == CardId.Imp) &&
                        (!p.Active(CardId.King) || !costs.Contains(CardId.Imp) || id == CardId.Imp ||
                            Discard(p, id) < Discard(p, CardId.Imp)))
                        yield return new Move(CardId.Apprentice, CardLocation.Hand, ExecutorType.SpSummon)
                            { Pay = id, Search = FindIllusion(p, false) };
            }

            if (p.Normal && p.Hand.Contains(CardId.Wing) && p.Can(CardId.Wing) && p.CanSearch)
            {
                var tribute = p.Field.FirstOrDefault(c => c.Id == CardId.Imp || c.Id == CardId.Tao ||
                    c.Id == CardId.Apprentice || c.Id == CardId.Coatl);
                if (tribute != null && !gazelle && !mirror)
                    yield return new Move(CardId.Wing, CardLocation.Hand, ExecutorType.Summon) { Pair = new[] { tribute } };
            }

            if (!p.FusionOnly && !p.Lock && p.Extra.Contains(CardId.Lars) && !p.Has(CardId.Lars))
            {
                var bodies = p.Field.Where(c => c.Level == 6 && !c.Is(CardType.Link | CardType.Xyz) &&
                    (c.Id == CardId.Berfomet || c.Id == CardId.Apprentice || c.Id == CardId.King)).ToArray();
                for (int i = 0; i < bodies.Length; i++)
                for (int j = i + 1; j < bodies.Length; j++)
                {
                    if (bodies[i].Id == CardId.King || bodies[j].Id == CardId.King)
                    {
                        if (p.Has(CardId.Berfomet) || p.Quick && p.Extra.Contains(CardId.Berfomet)) continue;
                    }
                    yield return new Move(CardId.Lars, CardLocation.Extra, ExecutorType.SpSummon)
                        { Pair = new[] { bodies[i], bodies[j] } };
                }
            }

            if (p.Active(CardId.Mirror) && p.Can(CardId.Mirror) && !p.DeckLock &&
                (!p.Maxx || !p.Chimera) && (p.CanSearch || p.Quick || p.Hand.Contains(CardId.Poly)))
            {
                foreach (int id in new[] { CardId.Wing, CardId.Gazelle, CardId.Coatl })
                {
                    if (!p.Deck.Contains(id) || p.Lock && !IsDark(id)) continue;
                    if (id == CardId.Coatl && p.Deck.Contains(CardId.Wing)) continue;
                    yield return new Move(CardId.Mirror, CardLocation.MonsterZone)
                    {
                        Target = id, Search = id == CardId.Gazelle ? GazellePick(p) : 0
                    };
                }
            }

            if (p.Grave.Contains(CardId.Fusion) && p.Can(CardId.Fusion, 1) &&
                (p.Chimera || p.Grave.Any(Flying)))
                yield return new Move(CardId.Fusion, CardLocation.Grave, ExecutorType.Activate, 1);

            if (p.Quick || p.Hand.Contains(CardId.Poly) || p.Back.Contains(CardId.Poly))
                foreach (var m in FusionMoves(p, budget)) yield return m;
        }

        private static IEnumerable<Move> FusionMoves(Position p, Budget budget)
        {
            var pool = p.Field.Where(c => c.Id != CardId.Lars && c.Id != CardId.Guardian &&
                c.Id != CardId.Dragostapelia && c.Id != CardId.IllusionBeast && c.Id != CardId.Abyss)
                .Concat(p.Hand.Distinct().Select(c => new Body(c)).Where(c => c.Is(CardType.Monster))).ToList();
            foreach (int spell in new[] { CardId.Fusion, CardId.Poly })
            {
                CardLocation from = p.Back.Contains(spell) ? CardLocation.SpellZone : CardLocation.Hand;
                if (from == CardLocation.Hand && (p.Zones == 0 || !p.Hand.Contains(spell))) continue;
                bool quick = spell == CardId.Fusion;
                if (quick && p.EnemyCards == 0 && p.Active(CardId.King) && !p.Can(CardId.Fusion, 1) &&
                    p.Active(CardId.Apprentice) && p.Hand.Contains(CardId.Mirror) &&
                    (p.Hand.Contains(CardId.Poly) || p.Back.Contains(CardId.Poly))) continue;
                if (p.EnemyCards == 0 && p.Active(CardId.King) && p.Active(CardId.Mirror) && p.Quick &&
                    p.Back.Count(c => c == CardId.Fusion) + p.Hand.Count(c => c == CardId.Fusion) == 1 && quick &&
                    !p.Can(CardId.Fusion, 1)) continue;
                for (int i = 0; i < pool.Count && !budget.Expired; i++)
                for (int j = i + 1; j < pool.Count && !budget.Expired; j++)
                {
                    Body a = pool[i], b = pool[j];
                    var pair = new[] { a, b };
                    bool valid = pair.Any(c => c.Is(CardRace.Beast | CardRace.Fiend));
                    if (!p.Lock && valid)
                    {
                        if (p.Extra.Contains(CardId.King) && p.Can(CardId.King) && !p.Has(CardId.King) &&
                            pair.Any(c => c.Is(CardRace.Beast)) && pair.Any(c => c.Is(CardRace.Fiend)))
                            yield return new Move(spell, from) { Target = CardId.King, Pair = pair };
                        // Chain lets Gazelle form King and recover Patchwork.
                        // Preserve the separate Berfomet send for Tao or the
                        // Statue rather than overlapping those triggers now.
                        bool kingPair = p.Can(CardId.King) && p.Extra.Contains(CardId.King) &&
                            pair.Any(c => c.Id == CardId.Gazelle) && pair.Any(c => c.Id == CardId.Imp) &&
                            p.Deck.Contains(CardId.Patchwork) && p.CanSearch && !p.Redirect;
                        bool preserveKing = p.Has(CardId.King) && pool.Any(c => c.Id == CardId.Mirror) &&
                            p.Can(CardId.Tao) && p.Deck.Contains(CardId.Tao);
                        // An extra spell and Coatl let Berfomet send Statue
                        // before the opponent's Main Phase. Keep Mirror on
                        // the field and the second quick-play available.
                        bool statue = !p.Tax && !p.NoBanish && !p.Redirect && !p.RedirectHand &&
                            !p.RedirectDeck && !p.GraveIllusions && p.Active(CardId.Mirror) &&
                            p.Deck.Contains(CardId.Abyss) && p.Quick && p.EnemyCards == 0 &&
                            pair.Any(c => c.Id == CardId.King && c.Field) &&
                            pair.Any(c => c.Id == CardId.Coatl && !c.Field) &&
                            (!quick || p.Back.Count(c => c == spell) + p.Hand.Count(c => c == spell) > 1);
                        if (!kingPair && (!preserveKing || statue || pair.Any(c => c.Id == CardId.King) &&
                            pair.Any(c => c.Id == CardId.Mirror)) &&
                            p.Extra.Contains(CardId.Berfomet) && !p.Has(CardId.Berfomet) && p.Can(CardId.Berfomet) &&
                            a.Race != b.Race && pair.All(c => c.Is(CardRace.Beast | CardRace.Fiend | CardRace.Illusion)))
                        {
                            bool revive = !statue && p.Deck.Contains(CardId.Tao) && !p.Tax && p.Can(CardId.Tao) &&
                                (p.Grave.Contains(CardId.Mirror) || pair.Any(c => c.Id == CardId.Mirror));
                            int send = revive ? CardId.Tao : p.Grave.Contains(CardId.King) || pair.Any(c => c.Id == CardId.King)
                                ? CardId.Abyss : p.Grave.Contains(CardId.Mirror) ? CardId.Coatl : CardId.Mirror;
                            if (!p.Deck.Contains(send)) send = p.Deck.Contains(CardId.Coatl) ? CardId.Coatl : 0;
                            yield return new Move(spell, from) { Target = CardId.Berfomet, Pair = pair, Send = send };
                        }
                    }
                    if (p.EnemyCards > 0 && !p.Has(CardId.Dragostapelia) && p.Extra.Contains(CardId.Dragostapelia) &&
                        (!quick || valid) && (a.Is(CardType.Fusion) && b.Attribute == (int)CardAttribute.Dark ||
                        b.Is(CardType.Fusion) && a.Attribute == (int)CardAttribute.Dark))
                        yield return new Move(spell, from) { Target = CardId.Dragostapelia, Pair = pair };
                    if (!p.CanDraw || !p.Can(CardId.Guardian) || !p.Extra.Contains(CardId.Guardian) || p.EnemyCards == 0) continue;
                    for (int k = j + 1; k < pool.Count && !budget.Expired; k++)
                    {
                        var triple = new[] { a, b, pool[k] };
                        int field = triple.Count(c => c.Field);
                        if (field == 0 || field == 3 || field > p.EnemyCards || triple.Select(c => c.Name).Distinct().Count() != 3 ||
                            quick && !valid && !pool[k].Is(CardRace.Beast | CardRace.Fiend)) continue;
                        yield return new Move(spell, from) { Target = CardId.Guardian, Pair = triple };
                    }
                }
                if (!p.Battle || p.Weakest < 0 || p.Active(CardId.IllusionBeast) ||
                    !p.Extra.Contains(CardId.IllusionBeast)) continue;
                var chimera = pool.FirstOrDefault(c => c.Name == FlyingBeast);
                if (chimera == null) continue;
                // Guardian needs different names, but Illusion Beast can
                // use each physical copy. Bind chooses a distinct instance.
                var illusions = p.Hand.Select(id => new Body(id)).Concat(pool.Where(c => c.Field && c != chimera))
                    .Where(c => c.Is(CardRace.Illusion)).Take(4).ToList();
                for (int i = 1; i <= illusions.Count; i++)
                {
                    var pair = new[] { chimera }.Concat(illusions.Take(i)).ToArray();
                    if (quick && !pair.Any(c => c.Is(CardRace.Beast | CardRace.Fiend))) continue;
                    yield return new Move(spell, from) { Target = CardId.IllusionBeast, Pair = pair };
                }
            }
        }

        private static void SearchOnSummon(Position p, int id, int choice, bool fail)
        {
            if (!p.CanSearch || !p.Can(id)) return;
            if (id == CardId.Wing)
            {
                if (!p.Deck.Contains(CardId.Gazelle) && !p.Deck.Contains(CardId.Fusion)) return;
                p.Use(id);
                if (fail) return;
                p.Fetch(CardId.Gazelle);
                p.Fetch(CardId.Fusion);
                p.FusionOnly = true;
            }
            else if ((id == CardId.Gazelle || id == CardId.Apprentice) && choice != 0 && p.Use(id) && !fail)
                p.Fetch(choice);
        }

        private static void Revive(Position p, bool tao)
        {
            int id = tao ? CardId.Tao : CardId.Wing;
            int offset = tao ? 0 : 1;
            if (p.Open == 0 || p.Maxx || !p.Can(id, offset)) return;
            int target = new[] { CardId.Mirror, CardId.Apprentice, CardId.Coatl, CardId.IllusionBeast }
                .FirstOrDefault(c => p.Grave.Contains(c) && (!p.Lock || IsDark(c)));
            if (target == 0 || !p.Put(target, true, false, tao)) return;
            p.Grave.Remove(target);
            p.Use(id, offset);
            if (tao) p.GraveIllusions = true;
            if (target == CardId.Apprentice) SearchOnSummon(p, target, FindIllusion(p, false), false);
        }

        private static void Sent(Position p, int id)
        {
            if (id == CardId.Imp && p.CanSearch && p.Deck.Contains(CardId.Patchwork) && p.Use(id))
                p.Fetch(CardId.Patchwork);
            if (id == CardId.Tao) Revive(p, true);
        }

        private static bool ResolveFusion(Position p, Move m)
        {
            if (!p.Extra.Remove(m.Target)) return false;
            var sent = new List<int>();
            foreach (var c in m.Pair)
            {
                if (!p.Spend(c)) return false;
                if (!(c.Field ? p.Redirect : p.RedirectHand)) sent.Add(c.Id);
            }
            if (!p.Put(m.Target, true, true)) return false;
            if (m.Target == CardId.King && p.Use(CardId.King)) p.Rip = p.EnemyHand != 0;
            if (m.Target == CardId.Guardian && p.Use(CardId.Guardian))
            {
                // No unknown draw identity enters the predicted hand.
                p.PendingDraws += m.Pair.Count(c => !c.Field);
                int hits = m.Pair.Count(c => c.Field);
                p.Removed += hits;
                p.EnemyCards = Math.Max(0, p.EnemyCards - hits);
                // Guardian might take our only attack target. Re-evaluate
                // lethal from the actual board after its trigger resolves.
                p.Weakest = -1;
            }
            if (m.Target == CardId.IllusionBeast) p.Attacks = m.Pair.Length;
            if (sent.Contains(CardId.Wing)) Revive(p, false);
            foreach (var id in sent) Sent(p, id);
            if (sent.Contains(CardId.Gazelle) && p.CanSearch && p.Use(CardId.Gazelle, 1))
            {
                int find = FindIllusion(p, true);
                if (find != 0) p.Fetch(find);
            }
            if (m.Target == CardId.Berfomet && !p.RedirectDeck && m.Send != 0 &&
                p.Use(CardId.Berfomet) && p.Deck.Remove(m.Send))
            {
                p.Grave.Add(m.Send);
                Sent(p, m.Send);
            }
            return true;
        }

        // Failed activations keep paid costs, including Coatl, Mirror, the
        // Apprentice discard and the physical spell. Fusion materials only
        // move on resolution. Wing locks the Extra only after its effect.
        private static Position Advance(Position before, Move m, bool fail)
        {
            var p = before.Copy();
            if (m.Kind == ExecutorType.Summon)
            {
                if (!p.Hand.Remove(m.Id)) return null;
                if (m.Pair.Length > 0 && !p.Spend(m.Pair[0])) return null;
                if (!p.Put(m.Id, false)) return null;
                p.Normal = false;
                SearchOnSummon(p, m.Id, m.Search, fail);
                if (m.Pair.Length > 0 && !p.Redirect) Sent(p, m.Pair[0].Id);
            }
            else if (m.Kind == ExecutorType.SpSummon)
            {
                if (m.Id == CardId.Apprentice)
                {
                    if (!p.Hand.Remove(m.Id) || !p.Hand.Remove(m.Pay)) return null;
                    p.Procedure = true;
                    if (!p.RedirectHand) p.Grave.Add(m.Pay);
                    if (!p.Put(m.Id, true)) return null;
                    if (!p.RedirectHand) Sent(p, m.Pay);
                    SearchOnSummon(p, m.Id, m.Search, fail);
                }
                else
                {
                    if (p.FusionOnly || !p.Extra.Remove(m.Id)) return null;
                    foreach (var c in m.Pair) if (!p.Spend(c, true)) return null;
                    if (!p.Put(m.Id, true, true)) return null;
                }
            }
            else if (m.Id == CardId.Coatl)
            {
                if (!p.Use(m.Id) || !p.Hand.Remove(m.Id)) return null;
                if (!p.RedirectHand) p.Grave.Add(m.Id);
                if (!fail && !p.Fetch(m.Search)) return null;
            }
            else if (m.Id == CardId.Mirror)
            {
                if (!p.Use(m.Id) || !p.Spend(p.Field.First(c => c.Id == m.Id && !c.Disabled))) return null;
                if (!fail)
                {
                    if (!p.Deck.Remove(m.Target) || !p.Put(m.Target, true, true)) return null;
                    SearchOnSummon(p, m.Target, m.Search, false);
                }
            }
            else if (m.Location == CardLocation.Grave)
            {
                if (!p.Use(m.Id, 1)) return null;
                if (!fail && p.Grave.Remove(m.Id)) p.Hand.Add(m.Id);
            }
            else
            {
                if (m.Location == CardLocation.SpellZone)
                {
                    if (!p.Back.Remove(m.Id)) return null;
                    p.Zones++;
                }
                else if (!p.Hand.Remove(m.Id)) return null;
                if (!p.RedirectSpell) p.Grave.Add(m.Id);
                if (m.Id == CardId.Patchwork)
                {
                    p.Use(m.Id);
                    if (!fail && (!p.Fetch(CardId.Imp) || !p.Fetch(CardId.Poly))) return null;
                }
                else if (!fail && !ResolveFusion(p, m)) return null;
            }
            return p;
        }

        private static int RepeatDamage(Position p)
        {
            if (!p.Battle || p.Weakest < 0 || p.Attacks < 2) return 0;
            var beast = p.Field.FirstOrDefault(c => c.Id == CardId.IllusionBeast && !c.Disabled && c.CanAttack);
            return beast != null && beast.Attack > p.Weakest ? beast.Attack * p.Attacks - p.Weakest : 0;
        }

        private static int Grade(Position p)
        {
            int score = p.Hand.Count * 28 + p.PendingDraws * 112 + p.Removed * 345 - p.Specials * 8 -
                p.Draws * 170 - Math.Max(0, p.Draws - 2) * 195;
            score += p.Field.Count * 50 + p.Field.Where(c => c.CanAttack).Sum(c => c.Attack) / 65;
            if (p.Rip) score += 290;
            if (p.Quick && (p.Chimera || p.Has(CardId.Wing))) score += 225;
            if (p.Active(CardId.King)) score += 225;
            if (p.Active(CardId.Berfomet)) score += 230;
            if (p.Active(CardId.Lars)) score += 895;
            if (p.Active(CardId.Dragostapelia)) score += 485;
            if (p.Active(CardId.Guardian)) score += p.Grave.Contains(CardId.Poly) ? 250 : 125;
            if (p.Active(CardId.Abyss)) score += 425;
            if (p.Chimera && !p.NoBanish)
            {
                if (p.Grave.Contains(CardId.Mirror) || p.Active(CardId.Mirror)) score += 300;
                if (p.Grave.Contains(CardId.Coatl) || p.Active(CardId.Coatl)) score += 285;
            }
            if (p.Grave.Contains(CardId.King) && !p.NoBanish)
            {
                score += 90;
                if (p.Grave.Contains(CardId.Abyss))
                {
                    score += 385;
                    if (p.Active(CardId.Mirror) && p.Active(CardId.Berfomet) && p.Quick &&
                        p.Grave.Contains(CardId.Coatl) && p.Can(CardId.King, 1)) score += 155;
                }
                if (p.Quick && p.Has(CardId.Wing) && p.Hand.Contains(CardId.Gazelle) &&
                    p.Deck.Contains(CardId.Abyss) && p.Extra.Contains(CardId.Berfomet)) score += 430;
            }
            if (p.Active(CardId.Mirror) && p.Quick && p.Chimera) score += 190;
            if (p.Active(CardId.King) && p.Active(CardId.Mirror) && p.Quick &&
                p.Extra.Contains(CardId.Berfomet) && p.Deck.Contains(CardId.Abyss)) score += 315;
            if (p.Hand.Contains(CardId.InfiniteImpermanence)) score += 58;
            if (p.Hand.Contains(CardId.AshBlossomJoyousSpring)) score += 50;
            if (p.Chimera && p.Hand.Contains(CardId.Mirror) && !p.Normal && !p.Maxx) score += 34;
            if (p.Active(CardId.Mirror) && p.Can(CardId.Mirror) && p.Deck.Contains(CardId.Wing) && p.CanSearch)
                score += 115;
            if (p.Active(CardId.Berfomet) && !p.FusionOnly && p.Active(CardId.Apprentice) && p.Extra.Contains(CardId.Lars))
                score += 235;
            if (p.Active(CardId.Gazelle) && p.Quick) score += 115;
            if (p.Has(CardId.Wing) && p.Quick && p.Hand.Contains(CardId.Gazelle)) score += 180;
            if (p.Hand.Contains(CardId.Patchwork) && p.Can(CardId.Patchwork) && p.CanSearch && p.Deck.Contains(CardId.Imp)
                && p.Deck.Contains(CardId.Poly)) score += 45;
            if (p.Normal && (p.Hand.Contains(CardId.Mirror) || p.Hand.Contains(CardId.Gazelle))) score += 65;
            if (p.Hand.Contains(CardId.Coatl) && p.Can(CardId.Coatl) && p.CanSearch) score += 65;
            if (p.Grave.Contains(CardId.Fusion) && p.Can(CardId.Fusion, 1) && p.Chimera) score += 122;
            if (p.Grave.Contains(CardId.King) && p.Has(CardId.Lars) && p.Has(CardId.Wing) &&
                p.Hand.Contains(CardId.Gazelle) && p.Quick && !p.NoBanish) score += 210;
            int damage = RepeatDamage(p);
            score += damage > 0 && damage >= p.EnemyLife ? 4200 : damage / 8;
            if (p.Battle && p.EnemyCount == 0 && p.EnemyLife > 0 &&
                p.Field.Where(c => c.CanAttack).Sum(c => c.Attack) >= p.EnemyLife) score += 3300;
            return score;
        }

        private static int Recovery(Position p, Move first, Budget budget)
        {
            if (p.EnemyHand == 0 || first.Id == CardId.Lars ||
                first.Kind == ExecutorType.Summon && first.Id == CardId.Mirror) return 0;
            var failed = Advance(p, first, true);
            if (failed == null) return 0;
            int value = Grade(failed), limit = Math.Min(Budget.Limit, budget.Nodes + 12);
            foreach (var alternative in Lines(failed, budget))
            {
                if (budget.Full || budget.Nodes >= limit) break;
                budget.Nodes++;
                var follow = Advance(failed, alternative, false);
                if (follow != null) value = Math.Max(value, Grade(follow));
            }
            return Math.Max(0, 660 - value) / 5;
        }

        private static Position Search(Position start, Offers offer, Budget budget)
        {
            int bestScore = Grade(start);
            Position best = null;
            var beam = new List<Position> { start };
            var seen = new Dictionary<string, int>();
            for (int depth = 1; depth <= 13 && !budget.Full && beam.Count > 0; depth++)
            {
                var next = new List<Position>();
                foreach (var p in beam)
                {
                    if (budget.Full) break;
                    foreach (var move in Lines(p, budget))
                    {
                        if (budget.Full) break;
                        if (depth == 1 && !offer.Accepts(move)) continue;
                        budget.Nodes++;
                        var n = Advance(p, move, false);
                        if (n == null) continue;
                        n.Depth = depth;
                        if (depth == 1)
                        {
                            n.First = move;
                            n.Expected = n.Seen();
                            n.Risk = Recovery(start, move, budget);
                        }
                        n.Value = Grade(n) - n.Depth * 3 - n.Risk;
                        // Do not exchange a current fusion for a route that
                        // needs another search, revival or activation to
                        // produce the same attacks. The core will still
                        // offer each attack and its legal targets separately.
                        if (depth == 1 && move.Target == CardId.IllusionBeast &&
                            n.EnemyLife > 0 && RepeatDamage(n) >= n.EnemyLife) return n;
                        int old;
                        string key = n.Key();
                        if (seen.TryGetValue(key, out old) && old >= n.Value) continue;
                        seen[key] = n.Value;
                        if (n.Value > bestScore)
                        {
                            best = n;
                            bestScore = n.Value;
                        }
                        next.Add(n);
                    }
                }
                beam = next.OrderByDescending(c => c.Value).Take(24).ToList();
            }
            return best;
        }

        private static void Trace(string message)
        {
            Logger.DebugWriteLine("[Chimera/PLAN] " + message);
        }

        private bool Decide()
        {
            MainPhase menu = Duel.MainPhase;
            if (menu == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn ||
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 || ReferenceEquals(menu, _menu)) return false;
            _menu = menu;
            _chosen = null;
            _accepted = null;
            _response = _stop = false;
            if (_lifetime.IsCancellationRequested || !Bot.DeckTrackingActive) return false;
            var budget = new Budget { Token = _lifetime.Token };
            bool entered = false;
            try
            {
                entered = Capacity.Wait(Math.Max(0, Budget.Milliseconds - (int)budget.Clock.ElapsedMilliseconds), budget.Token);
                if (!entered || budget.Expired) return false;
                Position observed = Snapshot();
                if (_prediction != null)
                {
                    Trace(_prediction == observed.Seen() ? "prediction matched" : "replan from current resources");
                    _prediction = null;
                }
                bool direct = observed.Battle && observed.EnemyCount == 0 && observed.EnemyLife > 0 &&
                    observed.Field.Where(c => c.CanAttack).Sum(c => c.Attack) >= observed.EnemyLife;
                _stop = direct || observed.Battle && BeastLethal() || observed.Tax && observed.Chimera && observed.Quick &&
                    (!observed.Can(CardId.Coatl) || !Hand(CardId.Coatl) || !observed.CanSearch);
                if (_stop) return false;
                var offers = new Offers(menu);
                observed.PreserveGazelle = KeepGazelleInHand(observed, offers);
                var result = Search(observed, offers, budget);
                if (budget.Expired) return false;
                _chosen = result;
                Trace("nodes=" + budget.Nodes + " locks=" + _fusionOnly + "/" + _graveIllusions +
                    (result == null ? " no improvement" : " value=" + result.Value + " risk=" + result.Risk +
                    " depth=" + result.Depth + " first=" + result.First.Id + " target=" + result.First.Target +
                    " add=" + result.First.Search + " cost=" + result.First.Pay));
            }
            catch (OperationCanceledException) { _chosen = null; }
            finally { if (entered) Capacity.Release(); }
            return false;
        }

        private List<ClientCard> Bind(Body[] pieces)
        {
            var selected = new List<ClientCard>();
            foreach (var piece in pieces)
            {
                var card = piece.Field ? Bot.MonsterZone[piece.Slot] :
                    Bot.Hand.FirstOrDefault(c => c.Id == piece.Id && !selected.Contains(c));
                if (!piece.Matches(card) || selected.Contains(card)) return null;
                var current = new Body(card.Id, piece.Slot, card);
                if (current.Name != piece.Name || current.Race != piece.Race || current.Attribute != piece.Attribute ||
                    current.Level != piece.Level || current.Type != piece.Type) return null;
                selected.Add(card);
            }
            return selected;
        }

        private bool TryPlan()
        {
            Decide();
            if (_chosen == null || _response || _lifetime.IsCancellationRequested || AI.SelectingEffectYn ||
                Duel.CurrentChain.Count != 0 || !ReferenceEquals(_menu, Duel.MainPhase)) return false;
            var m = _chosen.First;
            if (m.Kind != Type || Card == null || Card.Id != m.Id || Card.Location != m.Location ||
                Card.Controller != 0 || !new Offers(Duel.MainPhase).Accepts(m)) return false;
            if (Type == ExecutorType.Activate && (!Ready() || Index(m.Id, ActivateDescription) != m.Offset)) return false;
            // Let the earlier Patchwork fallback fetch Chain before committing
            // a hand trap. If the search is interrupted, the Normal is still free.
            if (Type == ExecutorType.Summon && Card.IsCode(CardId.MaxxC, CardId.AshBlossomJoyousSpring) &&
                DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Imp) && Bot.HasInDeck(CardId.Poly) &&
                Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.Id == CardId.Patchwork &&
                    !DefaultSpellWillBeNegated(c))) return false;
            var materials = Bind(m.Pair);
            if (materials == null) return false;
            if (m.Id == CardId.Lars)
            {
                if (_fusionOnly || !Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 6, 2)
                    .Any(pair => pair.Count == 2 && materials.All(pair.Contains))) return false;
                AI.SelectMaterials(materials);
            }
            if (m.Id == CardId.Apprentice)
            {
                var cost = Bot.Hand.FirstOrDefault(c => c != Card && c.Id == m.Pay);
                if (cost == null || _procedure) return false;
                AI.SelectCard(cost);
            }
            if (m.Kind == ExecutorType.Summon && m.Id == CardId.Wing)
                AI.SelectCard(materials[0]);
            _accepted = m;
            _prediction = _chosen.Expected;
            _chosen = null;
            return true;
        }

        private void Disconnect(Exception error)
        {
            _lifetime.Cancel();
            _accepted = null;
            _prediction = null;
            _chosen = null;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            _response = true;
            _menu = Duel.MainPhase;
            _chosen = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) _normal = true;
        }

        public override void OnSpSummoning()
        {
            base.OnSpSummoning();
            if (Duel.LastSummonPlayer == 0 && Duel.CurrentChain.Count == 0 &&
                Duel.SummoningCards.Any(c => c != null && c.Id == CardId.Apprentice)) _procedure = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Draco) &&
                link.ActivateDescription == Util.GetStringId(CardId.Draco, 0))
                _uses.Add(CardId.Draco * 16);
            if (link != null && link.IsActivateCode(_CardId.MistakenArrest) && !Duel.IsCurrentSolvingChainNegated())
                _arrestThrough = Duel.Turn + 1;
            if (link == null || link.ActivatePlayer != 0) return;
            int id = link.ActivateId, offset = Index(id, link.ActivateDescription);
            if (offset < 0) return;
            if (id == CardId.Imp) offset = 0;
            if (id != CardId.Poly && (id != CardId.Fusion || offset == 1)) _uses.Add(id * 16 + offset);
            if (id == CardId.Coatl && offset == 0) _coatlDiscarded = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                _accepted = null;
                Trace("interrupted " + id + " after payment");
                return;
            }
            if (id == CardId.Wing && offset == 0) _fusionOnly = true;
            if (id == CardId.Tao) _graveIllusions = true;
            if (id == CardId.King && offset == 0) _rip = true;
        }

        private ClientCard _negateTarget;

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_negateTarget != null && (hint == HintMsg.Disable || hint == HintMsg.Faceup) &&
                min <= 1 && max >= 1 && cards.Contains(_negateTarget) && _negateTarget.Controller == 1 &&
                _negateTarget.IsFaceup() && !AI.HaveSelectedCards())
            {
                var target = _negateTarget;
                _negateTarget = null;
                return new[] { target };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool ReviveBanished()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 1 || !Ready()) return false;
            if (Duel.CurrentChain.Count == 0) return true;
            // King's banish has already been paid. Return that WIND body
            // before a lower King link puts the DARK-only Statue on field.
            var link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 0 && link.ActivateId == CardId.King &&
                Bot.Banished.Any(c => c.IsFaceup() && c.Id == CardId.King) &&
                !Bot.HasInMonstersZone(CardId.Abyss, true, false, true);
        }

        private int _arrestThrough = -1;

        private static bool BlocksSpecialSummons(ClientCard card)
        {
            return !card.IsDisabled() && card.IsCode(CardId.Kristya, CardId.Dyna, CardId.Jowgen,
                CardId.VanityFiend, CardId.VanityRuler);
        }

        private bool NegateLock(ClientCard target)
        {
            if (target.IsShouldNotBeTarget() || target.IsShouldNotBeSpellTrapTarget()) return false;
            _negateTarget = target;
            return true;
        }

        private bool UnlockStarter()
        {
            MainPhase menu = Duel.MainPhase;
            if (Duel.Player != 0 || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || menu == null || ReferenceEquals(menu, _menu) || CurrentTiming != -1 || Duel.CurrentChain.Count != 0
                || AI.SelectingEffectYn || _lifetime.IsCancellationRequested
                || Card.Location != CardLocation.Hand || !menu.ActivableCards.Contains(Card) || DefaultTrapWillBeNegated()
                || Bot.GetMonsterCount() != 0 || Bot.GetSpellCount() != 0 || !Bot.DeckTrackingActive
                || !DefaultCheckWhetherBotCanDraw()) return false;

            var faceup = Enemy.GetFaceupMonsters();
            var summons = faceup.Where(BlocksSpecialSummons).ToList();
            var normals = menu.SummonableCards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                .Select(c => c.Id).ToList();
            // Guardian needs no Deck search. Discount only the proposed target,
            // then recheck the actual board and offers after the trap resolves.
            if (summons.Count == 1 && GuardianBodies.Any(normals.Contains) && GuardianNormal(Snapshot(summons[0])))
                return NegateLock(summons[0]);

            if (Duel.Turn <= _arrestThrough || Enemy.HasInSpellZone(_CardId.Mistake, true, true)
                || Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true)
                || Enemy.HasInSpellZone(_CardId.DoomZDestruction, true, true)) return false;
            var locks = faceup.Where(c => !c.IsDisabled()
                && c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh)).ToList();
            // Coatl's discard cannot be offered until the search lock clears.
            bool coatl = locks.Count == 1 && !_normal && !_coatlDiscarded && normals.Contains(CardId.Coatl)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Coatl);
            bool gazelle = !_uses.Contains(CardId.Gazelle * 16) && Bot.HasInDeck(CardId.Wing, CardId.Fusion);
            bool direct = gazelle && (normals.Contains(CardId.Gazelle) || coatl && Bot.HasInDeck(CardId.Gazelle));
            // Gazelle can search on Normal Summon. Mirror needs a legal Special
            // Summon from the Deck before it can even pay its tribute.
            if (!direct || locks.Count == 0)
            {
                if (UnderMaxxC() || Enemy.HasInSpellZone(CardId.VanityTrap, true, true)) return false;
                bool wing = !_uses.Contains(CardId.Wing * 16) && Bot.HasInDeck(CardId.Gazelle, CardId.Fusion);
                bool mirror = !_uses.Contains(CardId.Mirror * 16) &&
                    (normals.Contains(CardId.Mirror) || coatl && Bot.HasInDeck(CardId.Mirror)) &&
                    (wing && Bot.HasInDeck(CardId.Wing) || gazelle && Bot.HasInDeck(CardId.Gazelle) &&
                        !Enemy.HasInMonstersZone(CardId.Abyss, true, false, true));
                if (!mirror && (locks.Count == 0 || _procedure || _uses.Contains(CardId.Apprentice * 16)
                    || !Bot.HasInDeck(CardId.Mirror, CardId.Coatl, CardId.Tao)
                    || !menu.SpecialSummonableCards.Any(c => c.Id == CardId.Apprentice && c.Controller == 0
                        && c.Location == CardLocation.Hand && Bot.Hand.Any(d => d != c && d != Card && DiscardRank(d) < 100))))
                    return false;
                locks.AddRange(summons);
            }

            return locks.Count == 1 && NegateLock(locks[0]);
        }

        private bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool UnderMaxxC()
        {
            return Duel.Player == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
        }

        private bool WingEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Ready() && !UnderMaxxC();
            return CanSearch();
        }

        private bool MirrorNegate()
        {
            ChainInfo enemy = Duel.CurrentChainInfo.LastOrDefault();
            return Respond() && Ready() && enemy != null && enemy.ActivateLocation == CardLocation.MonsterZone
                && (Card.Location == CardLocation.Grave
                || ActivateDescription == Util.GetStringId(CardId.Mirror, 1));
        }

        private bool NegateOnField(bool monstersOnly)
        {
            ClientCard active = Duel.GetCurrentChainCard();
            bool answer = Respond() && Ready() && active.Controller == 1 && active.IsFaceup()
                && !active.IsDisabled() && !active.IsShouldNotBeTarget()
                && (active.Location == CardLocation.MonsterZone
                    || !monstersOnly && active.Location == CardLocation.SpellZone);
            if (answer) _negateTarget = active;
            return answer;
        }

        private int _beastMaterials;
        private bool _illusionChoice;
        private ClientCard _beast;

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer != 0 || _beastMaterials < 2) return;
            var beast = Duel.LastSummonedCards.FirstOrDefault(c => c != null && c.Id == CardId.IllusionBeast);
            if (beast != null) _beast = beast;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            _chosen = null;
            if (card == null) return;
            if (card == _beast && (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone))
            {
                _beast = null;
                _beastMaterials = 0;
            }
        }

        private bool BeastLethal()
        {
            if (_beast == null || _beastMaterials < 2 || _beast.IsDisabled() || !_beast.IsFaceup() ||
                !_beast.IsAttack() || _beast.Attacked || Enemy.LifePoints <= 0 ||
                !Bot.MonsterZone.Contains(_beast)) return false;
            int attack = _beast.GetAttackPower();
            return Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && !c.IsMonsterDangerous() &&
                !c.IsMonsterHasPreventActivationEffectInBattle() && c.GetAttackPower() < attack &&
                attack * _beastMaterials - c.GetAttackPower() >= Enemy.LifePoints);
        }

        private bool TributeMirror()
        {
            if (Card.Location != CardLocation.MonsterZone || !Ready()
                || ActivateDescription == Util.GetStringId(CardId.Mirror, 1))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            if (Duel.Player == 1)
                return Bot.HasInDeck(CardId.Wing, CardId.Gazelle, CardId.Coatl);
            if (!DefaultCheckWhetherBotCanSearch() && !Hand(CardId.Fusion) && !Hand(CardId.Poly))
                return false;
            // A free-chain prompt can precede the idle menu for Apprentice or Lars.
            if (CurrentTiming != -1 && Field(CardId.Berfomet) && !UnderMaxxC()
                && (Field(CardId.Apprentice) || Hand(CardId.Apprentice)) && Bot.HasInExtra(CardId.Lars))
                return false;
            return !UnderMaxxC() || !Field(CardId.King) && !Field(CardId.Berfomet);
        }

        private bool TributeForWing()
        {
            // After a stopped Apprentice, trade the lone spent body for a new
            // search. There is only one possible tribute and no queued choice.
            if (!CanSearch() || _fieldEffects.Contains(CardId.Wing) || Bot.GetMonsterCount() != 1
                || !Live(CardId.Gazelle) || !(Live(CardId.Fusion) || Hand(CardId.Poly)))
                return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Apprentice, CardId.Imp, CardId.Tao, CardId.Coatl));
        }

        private bool ReviveFromGrave()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 1 || !Ready())
                return false;
            if (Duel.CurrentChain.Count > 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            // Leave King available until Berfomet sends the Statue. Mirror is
            // LIGHT, so use its tag-out before imposing the DARK summon lock.
            if (Grave(CardId.Abyss))
                return true;
            if (Field(CardId.Wing) && Hand(CardId.Gazelle) && Bot.HasInSpellZone(CardId.Fusion)
                && !_fieldEffects.Contains(CardId.Berfomet) && Bot.HasInDeck(CardId.Abyss) && Bot.HasInExtra(CardId.Berfomet))
                return false;
            return Grave(CardId.Mirror) || Grave(CardId.Wing) || Grave(CardId.Gazelle) || Grave(CardId.Berfomet)
                || Grave(CardId.Apprentice) || Enemy.HasAttackingMonster();
        }

        private bool SummonApprentice()
        {
            if (UnderMaxxC() || _procedure || Card.Location != CardLocation.Hand)
                return false;
            if (Field(CardId.King) && (Field(CardId.Mirror) || !Hand(CardId.Poly)) && !EnemyBoard())
                return false;
            if (!DefaultCheckWhetherBotCanSearch() && !Field(CardId.Berfomet) && !Hand(CardId.Fusion) && !Hand(CardId.Poly))
                return false;
            if (Field(CardId.Gazelle) && (Hand(CardId.Imp) || Hand(CardId.Wing)) && (Hand(CardId.Fusion) || Hand(CardId.Poly)))
                return false;
            ClientCard discard = Bot.Hand.Where(c => c != Card)
                .OrderBy(DiscardRank).FirstOrDefault();
            if (discard == null || DiscardRank(discard) >= 100)
                return false;
            // The summon procedure discards once, outside any chain.
            AI.SelectCard(discard);
            return true;
        }

        private int DiscardRank(ClientCard card)
        {
            if (card.IsCode(CardId.Patchwork, CardId.Abyss))
                return 0;
            if (card.IsCode(CardId.Imp) && (!Field(CardId.Gazelle) || !Hand(CardId.Poly) && !Hand(CardId.Fusion)))
                return 1;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1)
                return 2;
            if (card.IsCode(CardId.Tao) && Grave(CardId.Mirror))
                return 3;
            if (card.IsCode(CardId.Fusion, CardId.Mirror, CardId.Gazelle) || card.IsCode(CardId.Poly) && Field(CardId.King))
                return 100;
            if (card.IsCode(CardId.Wing, CardId.Coatl, CardId.Poly))
                return 6;
            return 5;
        }

        private bool SummonLars()
        {
            if (_fusionOnly || UnderMaxxC() || !Field(CardId.Apprentice)) return false;
            int partner = Field(CardId.Berfomet) ? CardId.Berfomet : CardId.King;
            if (partner == CardId.King && Bot.HasInExtra(CardId.Berfomet) &&
                (Hand(CardId.Fusion) || Hand(CardId.Poly) || Bot.HasInSpellZone(CardId.Fusion))) return false;
            List<ClientCard> pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 6, 2)
                .FirstOrDefault(p => p.Any(c => c.IsCode(CardId.Apprentice)) && p.Any(c => c.IsCode(partner)));
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        // A one-step prediction for the current spell. Rebuild at resolution
        // with the actual Extra Deck offer, since a chained removal can change it.
        private sealed class FusionLine
        {
            internal readonly int Result;
            internal readonly ClientCard[] Materials;

            internal FusionLine(int result, params ClientCard[] materials)
            {
                Result = result;
                Materials = materials;
            }
        }

        private static bool Race(ClientCard card, CardRace race)
        {
            int current = card.Race != 0 ? card.Race : card.Data?.Race ?? 0;
            return (current & (int)race) != 0;
        }

        private static bool Dark(ClientCard card)
        {
            int current = card.Attribute != 0 ? card.Attribute : card.Data?.Attribute ?? 0;
            return (current & (int)CardAttribute.Dark) != 0;
        }

        private bool Fuse()
        {
            if (Card.Location == CardLocation.Grave || !Ready())
                return false;
            if (Duel.CurrentChain.Count != 0 && !Respond())
                return false;
            // An optional fast-effect window can occur before the idle menu for
            // the normal summon, Coatl, Patchwork or Lars. Preserve their order.
            if (Duel.Player == 0 && CurrentTiming != -1 && Duel.CurrentChain.Count == 0)
                return false;
            if (Duel.Player == 0 && Respond() && !Duel.ChainTargets.Any(c => c == Card
                || c.Controller == 0 && c.Location == CardLocation.MonsterZone))
                return false;
            return PredictFusion(Card.Id, Bot.ExtraDeck) != null;
        }

        private FusionLine PredictFusion(int spell, IList<ClientCard> extra)
        {
            List<ClientCard> pool = Bot.GetFaceupMonsters().Concat(Bot.Hand.Where(c => c.IsMonster())).ToList();
            bool locked = Field(CardId.Abyss) && Bot.HasInMonstersZone(CardId.Abyss, notDisabled: true, faceUp: true);
            HashSet<int> results = new HashSet<int>(extra.Where(c => c != null && c.Controller == 0
                && (!locked || Dark(c))).Select(c => c.Id));
            foreach (FusionLine line in Routes(pool, spell))
            {
                if (!results.Contains(line.Result) || line.Materials.Any(c => c == null))
                    continue;
                if (spell == CardId.Fusion && !line.Materials.Any(c => Race(c, CardRace.Beast | CardRace.Fiend)))
                    continue;
                return line;
            }
            return null;
        }

        private IEnumerable<FusionLine> Routes(List<ClientCard> pool, int spell)
        {
            ClientCard gazelle = pool.FirstOrDefault(c => c.IsCode(CardId.Gazelle) && Race(c, CardRace.Beast));
            ClientCard wing = pool.FirstOrDefault(c => c.IsCode(CardId.Wing) && Race(c, CardRace.Fiend));
            ClientCard imp = pool.FirstOrDefault(c => c.IsCode(CardId.Imp) && Race(c, CardRace.Fiend));
            ClientCard mirror = pool.FirstOrDefault(c => c.IsCode(CardId.Mirror) && Race(c, CardRace.Illusion));
            ClientCard king = pool.FirstOrDefault(c => c.IsCode(CardId.King) && Race(c, CardRace.Beast));
            ClientCard chimera = pool.FirstOrDefault(c => c.CurrentCode == FlyingBeast && !c.IsCode(CardId.IllusionBeast));
            ClientCard illusion = pool.FirstOrDefault(c => c != chimera && Race(c, CardRace.Illusion));
            bool canSend = !_fieldEffects.Contains(CardId.Berfomet)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            bool canRip = !_fieldEffects.Contains(CardId.King);
            int enemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount();

            if (Duel.Player == 1 && canSend && king != null && mirror != null &&
                !Grave(CardId.Abyss) && Bot.HasInDeck(CardId.Abyss) && enemyCards == 0)
                yield return new FusionLine(CardId.Berfomet, king, mirror);
            if (Duel.Player == 1 && canSend && Grave(CardId.King) && !Grave(CardId.Abyss) && Bot.HasInDeck(CardId.Abyss))
                yield return new FusionLine(CardId.Berfomet, wing, gazelle);

            if (Duel.Player == 0 && !Field(CardId.King) && !Field(CardId.Berfomet) && canRip)
            {
                if (wing != null && wing.Location == CardLocation.MonsterZone)
                    yield return new FusionLine(CardId.King, wing, gazelle);
                if (UnderMaxxC() && canSend && !Grave(CardId.Mirror))
                    yield return new FusionLine(CardId.Berfomet, gazelle, mirror ?? imp ?? wing ?? illusion);
                yield return new FusionLine(CardId.King, gazelle, imp);
                if (canSend && !UnderMaxxC() && Bot.HasInDeck(CardId.Tao))
                    yield return new FusionLine(CardId.Berfomet, gazelle, mirror);
                yield return new FusionLine(CardId.King, gazelle, wing);
                yield return new FusionLine(CardId.King, gazelle, pool.FirstOrDefault(c => c.IsCode(CardId.Abyss)
                    && c.Location == CardLocation.Hand && Race(c, CardRace.Fiend)));
            }

            if (Duel.Player == 0 && !UnderMaxxC())
            {
                // Patchwork line. Spend Poly here and retain the recovered quick-play.
                if (spell == CardId.Poly && canSend && !Field(CardId.Mirror) && Bot.HasInDeck(CardId.Tao))
                    yield return new FusionLine(CardId.Berfomet, king, mirror);
                if (canRip && !Field(CardId.King))
                    yield return new FusionLine(CardId.King, wing, gazelle);
                if (!Field(CardId.King) && canSend && !Field(CardId.Berfomet))
                {
                    yield return new FusionLine(CardId.Berfomet, gazelle, illusion);
                    yield return new FusionLine(CardId.Berfomet, wing ?? imp, mirror ?? illusion);
                }
                if (Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 && !Field(CardId.IllusionBeast)
                    && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < 3100))
                {
                    ClientCard[] attackers = pool.Where(c => c != chimera && Race(c, CardRace.Illusion))
                        .OrderByDescending(c => c.Location == CardLocation.Hand).Take(3).ToArray();
                    if (attackers.Length > 0)
                        yield return new FusionLine(CardId.IllusionBeast, new[] { chimera }.Concat(attackers).ToArray());
                }
            }

            if (enemyCards > 0 && !_fieldEffects.Contains(CardId.Guardian) && !UnderMaxxC()
                && DefaultCheckWhetherBotCanDraw())
            {
                // Do not count a resolving Normal/Quick-Play spell as a second
                // permanent for Guardian's exact destruction requirement.
                if (Duel.CurrentChain.Any(c => c.Controller == 1 && c.Location == CardLocation.SpellZone
                    && !c.HasType(CardType.Continuous | CardType.Field | CardType.Equip)))
                    enemyCards--;
                if (enemyCards >= 2)
                    foreach (FusionLine line in GuardianLines(pool, 2, spell))
                        yield return line;
                if (enemyCards >= 1)
                    foreach (FusionLine line in GuardianLines(pool, 1, spell))
                        yield return line;
            }
            if (Duel.Player == 1 && canRip && !Field(CardId.King) && !Field(CardId.Berfomet))
                yield return new FusionLine(CardId.King, wing ?? imp, gazelle);
            if (enemyCards > 0 && !Field(CardId.Dragostapelia) && !UnderMaxxC()
                && (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2))
            {
                ClientCard fusion = pool.FirstOrDefault(c => c.IsCode(CardId.King, CardId.Berfomet) && c.HasType(CardType.Fusion));
                ClientCard dark = pool.FirstOrDefault(c => c != fusion && Dark(c) && c.IsCode(CardId.Wing, CardId.Imp, CardId.Apprentice));
                yield return new FusionLine(CardId.Dragostapelia, fusion, dark);
            }
        }

        private static IEnumerable<FusionLine> GuardianLines(List<ClientCard> pool, int onField, int spell)
        {
            // Restrict the choices to the current field and one copy per hand
            // name. Guardian requires three different *current* names.
            List<ClientCard> field = pool.Where(c => c.Location == CardLocation.MonsterZone
                && !c.IsCode(CardId.Abyss, CardId.Lars, CardId.Guardian, CardId.Dragostapelia, CardId.IllusionBeast))
                .OrderByDescending(c => c.IsCode(CardId.Wing, CardId.Gazelle)).ToList();
            List<ClientCard> hand = pool.Where(c => c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(CardId.Gazelle, CardId.Wing, CardId.Imp))
                .GroupBy(c => c.CurrentCode).Select(g => g.First()).ToList();
            List<ClientCard> pair = onField == 2 ? field : hand;
            foreach (ClientCard first in onField == 2 ? hand : field)
            {
                for (int i = 0; i < pair.Count; ++i)
                {
                    if (pair[i].CurrentCode == first.CurrentCode)
                        continue;
                    ClientCard third = pair.Skip(i + 1).FirstOrDefault(c => c.CurrentCode != first.CurrentCode
                        && c.CurrentCode != pair[i].CurrentCode && (spell == CardId.Poly || Race(first, CardRace.Beast | CardRace.Fiend)
                            || Race(pair[i], CardRace.Beast | CardRace.Fiend) || Race(c, CardRace.Beast | CardRace.Fiend)));
                    if (third != null)
                        yield return new FusionLine(CardId.Guardian, first, pair[i], third);
                }
            }
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (link == null || max < 1 || min > max)
                return null;
            bool resolving = Duel.GetCurrentSolvingChainInfo() == link;
            if (!resolving)
            {
                if (hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Grave))
                {
                    if (source == CardId.Tao || source == CardId.Wing)
                        return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl, CardId.IllusionBeast);
                    if (source == CardId.King && _graveIllusions)
                        return Prefer(cards.Where(c => Race(c, CardRace.Illusion)).ToList(), min, max,
                            CardId.Mirror, CardId.Apprentice, CardId.Coatl, CardId.IllusionBeast);
                    if (source == CardId.King)
                        return Prefer(cards, min, max, CardId.Abyss, CardId.Mirror, CardId.Berfomet, CardId.Wing, CardId.Apprentice, CardId.Gazelle);
                }
                if (source == CardId.Berfomet && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Removed))
                    return Prefer(cards, min, max, CardId.King, CardId.Mirror, CardId.Coatl, CardId.Apprentice, CardId.Gazelle);
                if (source == CardId.Lars && hint == HintMsg.Disable || source == CardId.Dragostapelia && hint == HintMsg.Faceup)
                {
                    ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
                    if (previous != null && previous.ActivatePlayer == 1 && cards.Contains(previous.RelatedCard) && min <= 1)
                        return new[] { previous.RelatedCard };
                    return Threat(cards, min, max);
                }
                return null;
            }

            if (source == CardId.Fusion || source == CardId.Poly)
                return FusionPrompt(link, cards, min, max, hint, cancelable);
            if (source == CardId.Guardian && hint == HintMsg.Destroy)
                return Threat(cards, min, max);
            if (!cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return null;
            // A summon lock can survive the search negate or appear on a
            // higher link. Take the live Normal Summon over a stranded Mirror.
            if (source == CardId.Coatl && hint == HintMsg.AddToHand && !_normal &&
                !_uses.Contains(CardId.Gazelle * 16) && !DefaultCheckWhetherCardIdIsNegated(CardId.Gazelle) &&
                Bot.HasInDeck(CardId.Wing, CardId.Fusion) && cards.Any(c => c.Id == CardId.Gazelle) &&
                (Enemy.GetFaceupMonsters().Any(BlocksSpecialSummons) || Enemy.HasInSpellZone(CardId.VanityTrap, true, true)))
                return Prefer(cards, min, max, CardId.Gazelle);
            if (source == CardId.Coatl && UnderMaxxC() && (Field(CardId.King) || Field(CardId.Berfomet)) &&
                hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror, CardId.Wing);
            if (_accepted != null && _accepted.Id == source && (source == CardId.Mirror && hint == HintMsg.SpSummon ||
                source == CardId.Coatl && hint == HintMsg.AddToHand || source == CardId.Gazelle && hint == HintMsg.AddToHand &&
                    link.ActivateLocation != CardLocation.Grave || source == CardId.Apprentice && hint == HintMsg.AddToHand))
            {
                int pick = source == CardId.Mirror ? _accepted.Target : _accepted.Search;
                if (pick != 0 && cards.Any(c => c.Id == pick)) return Prefer(cards, min, max, pick);
            }
            if (source == CardId.Mirror && hint == HintMsg.SpSummon)
            {
                if (!Hand(CardId.Gazelle) && (Hand(CardId.Wing) || Hand(CardId.Imp)) && (Hand(CardId.Fusion) || Hand(CardId.Poly))
                    && (_fieldEffects.Contains(CardId.Wing) || !DefaultCheckWhetherBotCanSearch()))
                    return Prefer(cards, min, max, CardId.Gazelle, CardId.Wing, CardId.Coatl);
                return Prefer(cards, min, max, CardId.Wing, CardId.Gazelle, CardId.Coatl);
            }
            if (source == CardId.Berfomet && hint == HintMsg.ToGrave)
            {
                if (Duel.Player == 1 && Grave(CardId.King) && !Grave(CardId.Abyss))
                    return Prefer(cards, min, max, CardId.Abyss, CardId.Mirror, CardId.Coatl);
                if (Grave(CardId.King) && Field(CardId.Mirror) && !Grave(CardId.Abyss))
                    return Prefer(cards, min, max, CardId.Abyss, CardId.Coatl, CardId.Tao);
                if (Grave(CardId.Mirror) && !UnderMaxxC() && !Field(CardId.Mirror) && Duel.Player == 0)
                    return Prefer(cards, min, max, CardId.Tao, CardId.Coatl, CardId.Abyss);
                return Grave(CardId.Mirror) ? Prefer(cards, min, max, CardId.Coatl, CardId.Abyss, CardId.Tao)
                    : Prefer(cards, min, max, CardId.Mirror, CardId.Coatl, CardId.Abyss);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            switch (source)
            {
                case CardId.Wing:
                    // SelectSubGroup may offer 1..2 together or repeat with
                    // min=0 after one pick. Always take both different names.
                    List<ClientCard> pair = cards.Where(c => c.IsCode(CardId.Gazelle, CardId.Fusion))
                        .GroupBy(c => c.Id).Select(g => g.First())
                        .OrderByDescending(c => c.IsCode(Hand(CardId.Fusion) ? CardId.Gazelle : CardId.Fusion)).Take(max).ToList();
                    return pair.Count > 0 && pair.Count >= min ? pair : null;
                case CardId.Gazelle:
                    if (link.ActivateLocation != CardLocation.Grave)
                        return Hand(CardId.Fusion) && !Hand(CardId.Wing) ? Prefer(cards, min, max, CardId.Wing, CardId.Fusion)
                            : Prefer(cards, min, max, CardId.Fusion, CardId.Wing);
                    if (Duel.Player == 1)
                        return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl);
                    if (!UnderMaxxC() && !_fieldEffects.Contains(CardId.Apprentice) && !Hand(CardId.Apprentice)
                        && (Field(CardId.Berfomet) || Field(CardId.King) && !Field(CardId.Mirror) && (Hand(CardId.Poly) || Hand(CardId.Patchwork))))
                        return Prefer(cards, min, max, CardId.Apprentice, CardId.Coatl, CardId.Mirror);
                    return IllusionSearch(cards, min, max);
                case CardId.Apprentice:
                    return IllusionSearch(cards, min, max);
                case CardId.Coatl:
                    if (Hand(CardId.Fusion) && !Hand(CardId.Gazelle) && !_normal && !_fusionOnly && !UnderMaxxC() &&
                        !Field(CardId.King) && !Field(CardId.Berfomet) && Bot.HasInDeck(CardId.Wing))
                        return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror);
                    if (UnderMaxxC() && (Field(CardId.King) || Field(CardId.Berfomet)))
                        return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror, CardId.Wing);
                    if (!Hand(CardId.Gazelle) && !Field(CardId.Gazelle) && !Field(CardId.King) && !Field(CardId.Berfomet)
                        && (Hand(CardId.Mirror) || Hand(CardId.Imp) || Hand(CardId.Patchwork)))
                        return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror, CardId.Wing);
                    if (Field(CardId.Gazelle) && !Hand(CardId.Fusion) && Hand(CardId.Poly) && !Hand(CardId.Imp))
                        return Prefer(cards, min, max, CardId.Wing, CardId.Mirror, CardId.Gazelle);
                    return Prefer(cards, min, max, CardId.Mirror, CardId.Gazelle, CardId.Wing);
                case CardId.Patchwork:
                    return Prefer(cards, min, max, CardId.Poly, CardId.Imp);
                case CardId.Imp:
                    return Prefer(cards, min, max, CardId.Patchwork, CardId.Imp);
            }
            return null;
        }

        private IList<ClientCard> IllusionSearch(IList<ClientCard> cards, int min, int max)
        {
            if (!_coatlDiscarded && !Hand(CardId.Coatl) && !Grave(CardId.Coatl))
                return Prefer(cards, min, max, CardId.Coatl, CardId.Mirror, CardId.Apprentice);
            return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl);
        }

        private IList<ClientCard> FusionPrompt(ChainInfo link, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SpSummon && min <= 1 && cards.All(c => c.Location == CardLocation.Extra))
            {
                FusionLine line = null;
                if (_accepted != null && _accepted.Id == link.ActivateId && _accepted.Target != 0 &&
                    cards.Any(c => c.Id == _accepted.Target && c.Controller == 0))
                {
                    var pair = Bind(_accepted.Pair);
                    if (pair != null) line = new FusionLine(_accepted.Target, pair.ToArray());
                }
                if (line == null) line = PredictFusion(link.ActivateId, cards);
                _materialLink = link;
                _materials = line == null ? null : line.Materials.ToList();
                _illusionChoice = line != null && line.Result == CardId.IllusionBeast;
                if (_illusionChoice)
                {
                    _beast = null;
                    _beastMaterials = 0;
                }
                if (line != null)
                    return Prefer(cards, min, max, line.Result);
                // The original pair was interrupted. Only rank actual legal
                // alternatives and let the core constrain the remaining picks.
                return Prefer(cards, min, max, CardId.King, CardId.Berfomet, CardId.Guardian, CardId.Dragostapelia, CardId.IllusionBeast);
            }
            if (hint != HintMsg.FusionMaterial || _materialLink != link || _materials == null)
                return null;
            List<ClientCard> selected = _materials.Where(cards.Contains).Distinct().Take(max).ToList();
            if (selected.Count == 0 && cancelable && min == 0)
                return selected;
            if (selected.Count == 0 || selected.Count < min)
                return null;
            if (_beast == null && _materialLink == link && _illusionChoice) _beastMaterials += selected.Count;
            _materials.RemoveAll(selected.Contains);
            return selected;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Fusion) && link.ActivateLocation == CardLocation.Grave)
            {
                int recover = options.IndexOf(Util.GetStringId(CardId.Fusion, 2));
                if (recover >= 0)
                    return recover;
            }
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Wing || cardId == CardId.Abyss || Duel.Player == 1 && cardId == CardId.Mirror)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private ClientCard WinningTarget(ClientCard attacker, IList<ClientCard> targets)
        {
            if (attacker == null || Enemy.LifePoints <= 0)
                return null;
            foreach (var target in targets.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetAttackPower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                    return target;
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            foreach (var attacker in attackers)
            {
                var target = WinningTarget(attacker, defenders);
                if (target != null)
                    return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            return attackers.FirstOrDefault(c => c.IsCode(CardId.IllusionBeast) && !c.IsDisabled())
                ?? base.OnSelectAttacker(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            var winner = WinningTarget(attacker, legalTargets);
            if (winner != null)
                return new[] { winner };
            if (attacker == null || attacker.Id != CardId.IllusionBeast || attacker.IsDisabled()) return null;
            foreach (var target in legalTargets.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetAttackPower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (OnPreBattleBetween(attacker, target) && attacker.RealPower > target.RealPower)
                    return new[] { target };
            }
            return null;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.IsCode(CardId.IllusionBeast) && !attacker.IsDisabled())
            {
                // The first hit leaves the target at 0 ATK for the repeat attacks.
                return base.OnSelectAttackTarget(attacker, defenders.OrderByDescending(c => c.IsAttack())
                    .ThenBy(c => c.IsFaceup() ? c.Attack : int.MaxValue).ToList());
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }
    }
}
