using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.LunalightExecutor.CardId;

namespace WindBot.Game.AI.Decks
{
    [Deck("Lunalight", "AI_Lunalight")]
    public class LunalightExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int GoldLeo = 8379983; // Lunalight Gold Leo
            public const int Chick = 35618217; // Lunalight Kaleido Chick
            public const int Sheep = 11317977; // Lunalight Black Sheep
            public const int Hound = 35763582; // Lunalight Silver Hound
            public const int Marten = 50546208; // Lunalight Yellow Marten
            public const int Tiger = 83190280; // Lunalight Tiger
            public const int Wolf = 47705572; // Lunalight Wolf
            public const int Bird = 14152693; // Lunalight Emerald Bird
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Masquerade = 2344618; // Lunalight Masquerade
            public const int Burial = 81439173; // Foolish Burial
            public const int Tenki = 57103969; // Fire Formation - Tenki
            public const int Poly = 24094653; // Polymerization
            public const int Perfume = 48444114; // Luna Light Perfume
            public const int Fusion = 87931906; // Lunalight Fusion
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Liger = 54701958; // Lunalight Liger Dancer
            public const int Dancer = 81196066; // Lunalight Perfume Dancer
            public const int LeoDancer = 24550676; // Lunalight Leo Dancer
            public const int Sabre = 88753594; // Lunalight Sabre Dancer
            public const int Cat = 51777272; // Lunalight Cat Dancer
            public const int Panther = 97165977; // Lunalight Panther Dancer
            public const int Granite = 32530043; // Gallant Granite
        }

        // Re-evaluate the short route on each offer. Keep only facts the field does
        // not show, including Chick's extra fusion name (it does not change CurrentCode).
        private readonly Dictionary<ClientCard, int> _fusionNames = new Dictionary<ClientCard, int>();
        private int _sentName;
        private bool _usedHound;
        private ClientCard _summonedLeo;
        private bool _usedMasquerade;
        private bool _usedRecovery;
        private bool _graveMaterial;
        private bool _madeLiger;
        private int _fusionTarget;

        public LunalightExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, C.Hound, SilverHound);
            AddExecutor(ExecutorType.Activate, C.Liger, Sweep);
            AddExecutor(ExecutorType.Activate, C.Nibiru, Nibiru);
            AddExecutor(ExecutorType.Activate, C.LeoDancer, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, C.Sabre, () => Ready() && CanAttackThisTurn()
                && (Field(C.Liger) || Field(C.LeoDancer) || Field(C.Panther) || Field(C.Cat)));
            AddExecutor(ExecutorType.Activate, C.Panther, () => Ready() && CanAttackThisTurn() && MultipleAttacks());
            AddExecutor(ExecutorType.Activate, C.Cat, CatDancer);

            // Put Perfume Dancer on chain first. Masquerade recycles the first
            // Polymerization, leaving Chick's once-per-turn recovery for Liger.
            AddExecutor(ExecutorType.Activate, C.Dancer, () => (Effect(0) || OptionalTrigger(CardLocation.MonsterZone))
                && Ready() && Searchable(C.Perfume));
            AddExecutor(ExecutorType.Activate, C.Marten, () => (Effect(1) || OptionalTrigger(CardLocation.Grave))
                && Ready() && DefaultCheckWhetherBotCanSearch());
            // The detach is part of the Granite line. Make Chick available
            // to the next Fusion instead of spending the returned Gold Leo.
            AddExecutor(ExecutorType.Activate, C.Granite, () => Effect(0) && Ready() && Searchable(C.Nibiru));
            if (AI.Game != null && AI.Game.Connection != null) AI.Game.Connection.Disconnected += Disconnect;
            AddExecutor(ExecutorType.GoToBattlePhase, () => { Decide(); return _finish; });
            AddExecutor(ExecutorType.SpellSet, () => _finish && Card.IsCode(C.InfiniteImpermanence, C.CalledByTheGrave)
                && Bot.GetSpellCountWithoutField() < 5);
            AddExecutor(ExecutorType.GoToEndPhase, () =>
            {
                Decide();
                return _finish && Duel.MainPhase != null && !Duel.MainPhase.CanBattlePhase &&
                    !Bot.Hand.Any(c => c.IsCode(C.InfiniteImpermanence, C.CalledByTheGrave));
            });
            AddExecutor(ExecutorType.Activate, TryPlan);
            AddExecutor(ExecutorType.Summon, TryPlan);
            AddExecutor(ExecutorType.SpSummon, TryPlan);
            AddExecutor(ExecutorType.Activate, C.GoldLeo, GoldLeo);
            AddExecutor(ExecutorType.Summon, C.GoldLeo, () => !Field(C.GoldLeo) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Masquerade, Masquerade);
            AddExecutor(ExecutorType.Activate, C.Burial, FoolishBurial);
            AddExecutor(ExecutorType.Activate, C.Tenki, () => Ready() && DefaultCheckWhetherBotCanSearch() && !_madeLiger);
            AddExecutor(ExecutorType.Summon, C.Chick, () => !Field(C.Chick) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Chick, KaleidoChick);
            AddExecutor(ExecutorType.Activate, C.Sheep, BlackSheep);
            AddExecutor(ExecutorType.Activate, C.Bird, EmeraldBird);
            AddExecutor(ExecutorType.Summon, C.Bird, () => Hand(C.Hound) || Hand(C.Marten) || Hand(C.Poly));

            AddExecutor(ExecutorType.Activate, C.Poly, () => Ready() && Field(C.GoldLeo) && Field(C.Chick)
                && !Field(C.Dancer) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Perfume, LunaLightPerfume);
            AddExecutor(ExecutorType.Activate, C.Tiger, Tiger);
            AddExecutor(ExecutorType.Activate, C.Dancer, PerfumeDancer);
            AddExecutor(ExecutorType.SpSummon, C.Granite, () => !HoundLocked() && !TaxedDuplicate() &&
                Field(C.Liger) && Field(C.Marten)
                && Field(C.Chick) && Searchable(C.Nibiru));
            AddExecutor(ExecutorType.Activate, C.Marten, ResetTiger);
            AddExecutor(ExecutorType.SpSummon, C.Tiger, Pendulum);
            AddExecutor(ExecutorType.SpSummon, C.Wolf, Pendulum);
            AddExecutor(ExecutorType.Activate, C.Fusion, () => Ready() && ForecastFusion(C.Fusion) == C.Liger
                && ForecastFusion(C.Poly) != C.Liger);
            AddExecutor(ExecutorType.Activate, C.Poly, Fuse);
            AddExecutor(ExecutorType.Activate, C.Fusion, Fuse);
            AddExecutor(ExecutorType.Activate, C.Wolf, Wolf);
            FinishRoutes();
        }

        // The extra restriction belongs to the actual body Hound brought
        // out. It survives the turn, but not a flip, control change or leave.
        private ClientCard _houndBody;
        private readonly HashSet<ClientCard> _paidChicks = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _usedScales = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _tigerCalls = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _masquerades = new HashSet<ClientCard>();
        private readonly HashSet<int> _uses = new HashSet<int>();
        private bool _normal, _responding, _finish;
        private ClientCard _chickPayer;
        private MainPhase _observed;
        private Node _best;
        private Move _accepted;
        private List<ClientCard> _pieces;
        private string _expected;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private static readonly SemaphoreSlim Capacity = new SemaphoreSlim(2, 2);

        private sealed class Budget
        {
            public const int Limit = 1600, Milliseconds = 125;
            public CancellationToken Token;
            public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
            public int Nodes;
            public bool Expired { get { return Token.IsCancellationRequested || Clock.ElapsedMilliseconds >= Milliseconds; } }
            public bool Full { get { return Nodes >= Limit || Expired; } }
        }

        private static bool Member(int id)
        {
            return id == C.GoldLeo || id == C.Chick || id == C.Bird || id == C.Hound || id == C.Marten ||
                id == C.Sheep || id == C.Tiger || id == C.Wolf || ExtraCat(id);
        }

        private static bool ExtraCat(int id)
        {
            return id == C.Liger || id == C.LeoDancer || id == C.Sabre || id == C.Dancer ||
                id == C.Cat || id == C.Panther;
        }

        private static bool Scale(int id) { return id == C.Tiger || id == C.Wolf; }

        private static int Offset(int id, int desc)
        {
            if (desc == 1160 && Scale(id)) return 0;
            return desc <= 0 ? 0 : desc >= id * 16 && desc < id * 16 + 16 ? desc - id * 16 : -1;
        }

        private sealed class Body
        {
            public readonly int Id, Copy, Slot, Attack, Level;
            public readonly bool Disabled, Paid, HoundLock, Attackable;
            public readonly CardLocation From;

            public Body(int id, CardLocation from, int slot = -1, int copy = 0, bool paid = false, bool disabled = false,
                bool bound = false, bool attack = false, int power = -1, int level = 0)
            {
                Id = id;
                From = from;
                Slot = slot;
                Copy = copy;
                Paid = paid;
                Disabled = disabled;
                HoundLock = bound;
                Attackable = attack;
                var data = from == CardLocation.MonsterZone ? NamedCard.Get(id) : null;
                Attack = power >= 0 ? power : data == null ? 0 : data.Attack;
                Level = level > 0 ? level : data == null ? 0 : data.Level;
            }

            public bool Named(int id) { return Id == id || Copy == id && !Disabled; }
        }

        private sealed class Move
        {
            public readonly int Id, Index, Pick, Pay;
            public readonly CardLocation From;
            public readonly ExecutorType Kind;
            public readonly Body[] Materials;
            public Move(int id, CardLocation from = CardLocation.Hand, int index = 0, int pick = 0,
                int pay = 0, ExecutorType kind = ExecutorType.Activate, params Body[] materials)
            {
                Id = id;
                From = from;
                Index = index;
                Pick = pick;
                Pay = pay;
                Kind = kind;
                Materials = materials;
            }
        }

        // Snapshot the shared dispatcher's offers. Descriptions for the scale
        // activation differ from the ignition while that scale is in play.
        private sealed class Offers
        {
            private readonly HashSet<string> _keys = new HashSet<string>();
            private static string Key(ExecutorType kind, int id, CardLocation from, int index)
            {
                return kind + "/" + id + "/" + (int)from + "/" + index;
            }
            public Offers(MainPhase live)
            {
                foreach (var c in live.SummonableCards.Where(c => c != null && c.Controller == 0))
                    _keys.Add(Key(ExecutorType.Summon, c.Id, c.Location, 0));
                foreach (var c in live.SpecialSummonableCards.Where(c => c != null && c.Controller == 0))
                    _keys.Add(Key(ExecutorType.SpSummon, c.Id, c.Location, 0));
                for (int i = 0; i < live.ActivableCards.Count && i < live.ActivableDescs.Count; i++)
                {
                    var c = live.ActivableCards[i];
                    if (c == null || c.Controller != 0 || c.IsDisabled() && c.Id != C.Chick) continue;
                    int index = Offset(c.Id, live.ActivableDescs[i]);
                    if (index >= 0) _keys.Add(Key(ExecutorType.Activate, c.Id, c.Location, index));
                }
            }
            public bool Contains(Move m) { return _keys.Contains(Key(m.Kind, m.Id, m.From, m.Index)); }
        }

        private sealed class Node
        {
            public List<int> Hand = new List<int>(), Grave = new List<int>(), Back = new List<int>();
            public List<int> Deck = new List<int>(), Extra = new List<int>();
            public List<Body> Field = new List<Body>();
            public HashSet<int> Effects = new HashSet<int>();
            public bool Normal, Search, Draw, Tax, Fuwalos, Redirect, RedirectDeck, RedirectHand, RedirectSpell;
            public bool GraveLock, NoBanish, DeckLock, GraveFusion, Battle, ExtraEnemy, ReadyMask;
            public bool Tiger, Wolf, TigerUsed, WolfUsed, Mask, Granite;
            public int Open, Zones, Scales, Life, Enemies, Taxed, Drawn, Depth, Value, Risk;
            public Move First;
            public string Expect;

            public Node Copy()
            {
                var n = (Node)MemberwiseClone();
                n.Hand = new List<int>(Hand);
                n.Grave = new List<int>(Grave);
                n.Back = new List<int>(Back);
                n.Deck = new List<int>(Deck);
                n.Extra = new List<int>(Extra);
                n.Field = new List<Body>(Field);
                n.Effects = new HashSet<int>(Effects);
                return n;
            }

            public bool Can(int id, int index = 0) { return !Effects.Contains(id * 16 + index); }
            public bool Use(int id, int index = 0) { return Effects.Add(id * 16 + index); }
            public bool Has(int id) { return Field.Any(c => c.Id == id); }
            public bool Live(int id) { return Field.Any(c => c.Id == id && !c.Disabled); }
            public bool Spell(int id) { return Back.Contains(id) || Zones > 0 && Hand.Contains(id); }
            public bool Take(int id)
            {
                if (!Search || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }
            public bool Put(int id, bool special, bool taxed = false, bool disabled = false, bool bound = false)
            {
                if (Open == 0) return false;
                int slot = Enumerable.Range(0, 5).First(i => (Open & 1 << i) != 0);
                Open &= ~(1 << slot);
                Field.Add(new Body(id, CardLocation.MonsterZone, slot, disabled: disabled, bound: bound,
                    attack: !disabled && (ExtraCat(id) || id == C.Granite || id == C.Bird)));
                if (special && Tax) Taxed++;
                if (special && taxed && Fuwalos) Taxed++;
                return true;
            }
            public void Leave(Body c)
            {
                Field.Remove(c);
                if (c.Slot < 5) Open |= 1 << c.Slot;
            }
            private static string Sorted(IEnumerable<int> ids) { return string.Join(",", ids.OrderBy(c => c)); }
            public string Position()
            {
                return Sorted(Hand) + "/" + Sorted(Grave) + "/" + Sorted(Field.Select(c => c.Id)) + "/" +
                    Sorted(Back) + "/" + Tiger + "/" + Wolf + "/" + Mask + "/" + Normal + "/" + GraveFusion;
            }
            public string Key()
            {
                return Position() + "/" + Sorted(Extra) + "/" + Sorted(Deck) + "/" + Sorted(Effects) + "/" +
                    Open + "/" + Zones + "/" + Scales + "/" + Drawn + "/" + Taxed + "/" + TigerUsed + "/" +
                    WolfUsed + "/" + ReadyMask + "/" + Granite + "/" + string.Join(",", Field.Select(c =>
                        c.Slot + "-" + c.Copy + "-" + c.Paid + "-" + c.Disabled + "-" + c.HoundLock +
                        "-" + c.Level + "-" + c.Attackable + "-" + c.Attack));
            }
        }

        private readonly HashSet<ClientCard> _extraArrivals = new HashSet<ClientCard>();

        private bool ExtraEnemy()
        {
            // Fusion checks where it was summoned from, not its printed
            // type. A publicly observed face-down Extra arrival also counts.
            return Enemy.MonsterZone.Any(c => c != null && c.IsSpecialSummoned &&
                (c.LastLocation == CardLocation.Extra || _extraArrivals.Contains(c)));
        }

        private bool NoBanish()
        {
            const int chaosHunter = 97940434;
            return resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInMonstersZone(chaosHunter, true, false, true);
        }

        private bool GraveLocked()
        {
            const int necrovalley = 47355498;
            return Enemy.HasInSpellZone(necrovalley, true, true) || Bot.HasInSpellZone(necrovalley, true, true);
        }

        private Node ReadNode()
        {
            var n = new Node
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Where(c => !Scale(c.Id)).Select(c => c.Id).ToList(),
                Back = Bot.GetSpells().Where(c => c.IsFacedown()).Select(c => c.Id).ToList(),
                Effects = new HashSet<int>(_uses), Normal = !_normal,
                Search = DefaultCheckWhetherBotCanSearch(), Draw = DefaultCheckWhetherBotCanDraw(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                RedirectDeck = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck),
                RedirectHand = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                RedirectSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                NoBanish = NoBanish(), GraveLock = GraveLocked(), GraveFusion = _graveMaterial,
                DeckLock = Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                ExtraEnemy = ExtraEnemy(), Enemies = Enemy.GetMonsterCount(), Life = Enemy.LifePoints,
                Battle = Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase
            };
            foreach (int id in new[] { C.Chick, C.GoldLeo, C.Hound, C.Marten, C.Sheep, C.Tiger, C.Wolf,
                C.Bird, C.Masquerade, C.Fusion, C.Perfume, C.Poly, C.Nibiru })
                n.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            if (_usedHound) n.Use(C.Hound);
            if (_usedMasquerade) n.Use(C.Masquerade);
            if (_usedRecovery) n.Use(C.Masquerade, 1);
            for (int i = 0; i < Bot.MonsterZone.Length; i++)
            {
                var c = Bot.MonsterZone[i];
                if (c == null && i < 5) n.Open |= 1 << i;
                if (c == null || !c.IsFaceup()) continue;
                int name;
                _fusionNames.TryGetValue(c, out name);
                n.Field.Add(new Body(c.Id, CardLocation.MonsterZone, i, name, _paidChicks.Contains(c),
                    c.IsDisabled(), c == _houndBody, !c.Attacked && c.IsAttack() && !_tigerCalls.Contains(c),
                    c.GetAttackPower(), c.Level));
            }
            for (int i = 0; i < 5; i++)
            {
                var c = Bot.SpellZone[i];
                if (c == null)
                {
                    n.Zones++;
                    if (i == 0 || i == 4) n.Scales++;
                }
                else if (c.IsFaceup() && !c.IsDisabled())
                {
                    if (c.Id == C.Tiger) { n.Tiger = true; n.TigerUsed = _usedScales.Contains(c); }
                    if (c.Id == C.Wolf) { n.Wolf = true; n.WolfUsed = _usedScales.Contains(c); }
                    if (c.Id == C.Masquerade) { n.Mask = true; n.ReadyMask = _masquerades.Contains(c); }
                }
            }
            return n;
        }

        private static int Cheap(Node p, int id)
        {
            if (p.Hand.Count(c => c == id) > 1) return 0;
            if (id == C.Tenki || id == C.Burial || id == C.Masquerade && p.Mask) return 5;
            if (id == C.GoldLeo && (p.Has(id) || p.Grave.Contains(id))) return 10;
            if (id == C.Perfume && p.Has(C.Chick)) return 15;
            if (id == C.Marten || id == C.Hound || id == C.Bird) return 20;
            if (id == C.CalledByTheGrave) return 58;
            if (id == C.Nibiru && (p.Tax || p.Fuwalos)) return 65;
            if (id == C.InfiniteImpermanence) return 52;
            if (id == C.Poly || id == C.Tiger || id == C.Chick && !p.Has(id) || id == C.Masquerade) return 100;
            if (id == C.Wolf || id == C.Perfume || id == C.Sheep && !p.Hand.Contains(C.Poly)) return 80;
            return 40;
        }

        private static int DiscardPick(Node p, bool effect)
        {
            if (effect && !p.RedirectHand)
            {
                if (p.Can(C.Hound) && p.Hand.Contains(C.Hound) && !p.Has(C.Chick) &&
                    (p.Mask || p.Spell(C.Masquerade) || p.Spell(C.Burial)) &&
                    (p.Hand.Contains(C.Wolf) || p.Hand.Contains(C.Poly) || p.Hand.Contains(C.Fusion))) return C.Hound;
                if (p.Can(C.Marten, 1) && p.Hand.Contains(C.Marten)) return C.Marten;
                if (p.Can(C.Hound) && p.Hand.Contains(C.Hound)) return C.Hound;
            }
            return p.Hand.OrderBy(c => Cheap(p, c)).FirstOrDefault();
        }

        private static int LeoPick(Node p)
        {
            // With a held Fusion or a scale, Hound's summon remains live
            // if the opponent closes deck searches after this resolution.
            if (p.Can(C.Hound) && !p.RedirectHand && !p.DeckLock && !p.Has(C.Chick) &&
                p.Deck.Contains(C.Chick) && p.Deck.Contains(C.Hound) && !p.Hand.Contains(C.Hound) &&
                (p.Hand.Contains(C.Wolf) || p.Hand.Contains(C.Poly) || p.Hand.Contains(C.Fusion)) &&
                (p.Mask || p.Spell(C.Masquerade) || p.Spell(C.Burial) || !p.Deck.Contains(C.Marten)))
                return C.Hound;
            if (p.Can(C.Marten, 1) && !p.Hand.Contains(C.Marten) && !p.Grave.Contains(C.Marten) &&
                p.Can(C.Hound) && !p.Has(C.Chick) && p.Deck.Contains(C.Marten)) return C.Marten;
            if (!p.Has(C.Chick) && !p.Hand.Contains(C.Chick) && p.Normal && p.Deck.Contains(C.Chick)) return C.Chick;
            if (!p.Hand.Contains(C.Poly) && !p.Hand.Contains(C.Sheep) && p.Deck.Contains(C.Sheep) &&
                (!p.Has(C.Chick) || !p.Can(C.GoldLeo, 1))) return C.Sheep;
            return new[] { C.Chick, C.Marten, C.Tiger, C.Sheep, C.Wolf }.FirstOrDefault(c =>
                p.Deck.Contains(c) && !p.Hand.Contains(c) && !p.Has(c) && !p.Grave.Contains(c));
        }

        private static void Summoned(Node p, int id)
        {
            if (id == C.GoldLeo && p.Search && p.Use(id))
            {
                int add = LeoPick(p);
                if (add == 0 || !p.Take(add)) return;
                int pay = DiscardPick(p, true);
                if (p.Hand.Remove(pay) && !p.RedirectHand) Sent(p, pay, true);
            }
            if (id == C.Bird && p.Draw && p.Can(id))
            {
                int send = p.Hand.Contains(C.Marten) && p.Can(C.Marten, 1) ? C.Marten :
                    p.Hand.Contains(C.Hound) && p.Can(C.Hound) ? C.Hound : 0;
                if (send != 0 && p.Hand.Remove(send))
                {
                    p.Use(id);
                    p.Drawn++;
                    if (!p.RedirectHand) Sent(p, send, true);
                }
            }
        }

        private static void Sent(Node p, int id, bool effect)
        {
            p.Grave.Add(id);
            if (!effect) return;
            if (id == C.Hound && !p.DeckLock && p.Open != 0 && p.Use(C.Hound))
            {
                int summon = p.Has(C.GoldLeo) ? C.Chick : C.GoldLeo;
                if (!p.Deck.Contains(summon)) summon = C.Chick;
                if (p.Deck.Remove(summon) && p.Put(summon, true, true, false, true)) Summoned(p, summon);
            }
            if (id == C.Marten && p.Search && p.Use(id, 1))
            {
                if (p.Mask || p.Hand.Contains(C.Masquerade) || !p.Take(C.Masquerade)) p.Take(C.Fusion);
            }
            if (id == C.Bird && p.Open != 0 && !p.GraveLock && p.Use(id, 1))
            {
                int revive = new[] { C.Chick, C.Sheep, C.GoldLeo, C.Marten }.FirstOrDefault(p.Grave.Contains);
                if (revive != 0 && p.Grave.Remove(revive)) p.Put(revive, true, false, true);
            }
        }

        private static Move Cast(Node p, int id, int pick = 0, params Body[] materials)
        {
            CardLocation from = p.Back.Contains(id) ? CardLocation.SpellZone : CardLocation.Hand;
            return new Move(id, from, 0, pick, 0, ExecutorType.Activate, materials);
        }

        private static IEnumerable<Move> Steps(Node p, Budget budget)
        {
            if (p.Normal && p.Open != 0)
            {
                foreach (int id in new[] { C.GoldLeo, C.Chick, C.Bird, C.Hound, C.Marten, C.Sheep })
                {
                    if (!p.Hand.Contains(id) || p.Has(id)) continue;
                    // Sheep is a legal Fusion material in hand. Save the
                    // normal for a Chick obtained after an interrupted Gold.
                    if (id == C.Sheep && !p.Has(C.Liger) && (p.Spell(C.Masquerade) ||
                        p.ReadyMask || p.Has(C.GoldLeo)) && p.Spell(C.Poly)) continue;
                    if (id != C.GoldLeo && id != C.Chick && id != C.Bird && !p.Spell(C.Poly) &&
                        !p.Spell(C.Fusion) && !p.Wolf) continue;
                    yield return new Move(id, kind: ExecutorType.Summon);
                }
            }
            if (p.Search && p.Can(C.Tenki) && p.Spell(C.Tenki))
            {
                int[] targets = p.Normal && !p.Has(C.GoldLeo) && !p.Hand.Contains(C.GoldLeo)
                    ? new[] { C.GoldLeo, C.Chick } : new[] { C.Chick, C.Tiger, C.Sheep };
                foreach (int id in targets.Where(id => p.Deck.Contains(id) && !p.Hand.Contains(id) && !p.Has(id)))
                    yield return Cast(p, C.Tenki, id);
            }
            if (!p.Mask && p.Spell(C.Masquerade) && !p.RedirectDeck && p.Can(C.Masquerade))
                yield return Cast(p, C.Masquerade);
            if (!p.RedirectDeck && (p.Spell(C.Burial) || p.ReadyMask && p.Can(C.Masquerade)))
            {
                foreach (int id in new[] { C.Marten, C.Hound, C.Bird })
                {
                    if (!p.Deck.Contains(id) || id == C.Marten && (!p.Can(id, 1) || !p.Search) ||
                        id == C.Hound && (!p.Can(id) || p.DeckLock || p.Open == 0) ||
                        id == C.Bird && (p.GraveLock || !p.Grave.Contains(C.Chick) || !p.Can(id, 1))) continue;
                    if (p.ReadyMask && p.Can(C.Masquerade)) yield return new Move(C.Masquerade, CardLocation.SpellZone, pick: id);
                    if (p.Spell(C.Burial)) yield return Cast(p, C.Burial, id);
                }
            }
            if (!p.RedirectDeck)
            {
                foreach (var chick in p.Field.Where(c => c.Id == C.Chick && !c.Paid))
                {
                    // Perfume, unlike Tiger, revives Gold with the search
                    // enabled. A second Chick can pay Sheep afterwards.
                    if (p.Spell(C.Perfume) && !p.Has(C.GoldLeo) && !p.Has(C.Dancer) && !p.Has(C.Liger) &&
                        !p.GraveLock && p.Open != 0 && p.Search && p.Can(C.GoldLeo) &&
                        p.Deck.Contains(C.GoldLeo) && !p.Grave.Contains(C.GoldLeo))
                        yield return new Move(C.Chick, CardLocation.MonsterZone, pick: C.GoldLeo, materials: new[] { chick });
                    if (p.Live(C.GoldLeo) && p.Can(C.GoldLeo, 1) && (p.Search || p.Spell(C.Poly)) && p.Deck.Contains(C.Sheep) &&
                        !p.Hand.Contains(C.Sheep) && !p.Has(C.Dancer) && !p.Has(C.Liger))
                        yield return new Move(C.Chick, CardLocation.MonsterZone, pick: C.Sheep, materials: new[] { chick });
                    if (!p.Has(C.GoldLeo) && !p.Has(C.Dancer) && !p.Has(C.Liger) && p.Can(C.Marten) &&
                        !p.GraveLock && !p.Grave.Contains(C.Marten) && p.Deck.Contains(C.Marten) &&
                        (p.Spell(C.Poly) || p.Hand.Contains(C.Sheep)))
                        yield return new Move(C.Chick, CardLocation.MonsterZone, pick: C.Marten, materials: new[] { chick });
                    foreach (int id in new[] { C.LeoDancer, C.Panther, C.Cat })
                        if (p.Extra.Contains(id) && (id == C.LeoDancer || !p.Has(C.Dancer) && !p.Has(C.Liger)))
                            yield return new Move(C.Chick, CardLocation.MonsterZone, pick: id, materials: new[] { chick });
                }
            }
            if (p.Hand.Contains(C.Sheep))
            {
                if (p.Search && p.Deck.Contains(C.Poly) && !p.Hand.Contains(C.Poly))
                    yield return new Move(C.Sheep, index: 1, pick: C.Poly);
                if (!p.GraveLock)
                    foreach (int id in new[] { C.Wolf, C.Tiger, C.Chick, C.GoldLeo, C.Marten })
                        if (p.Grave.Contains(id) && !p.Hand.Contains(id) && !p.Has(id) &&
                            (Scale(id) || p.Normal || p.Spell(C.Poly)))
                            yield return new Move(C.Sheep, pick: id);
            }
            if (p.Open != 0 && !p.GraveLock && p.Spell(C.Perfume))
            {
                foreach (int id in new[] { C.Chick, C.GoldLeo, C.Bird, C.Sheep })
                    if (p.Grave.Contains(id) && (!p.Has(id) || id == C.Chick))
                        yield return Cast(p, C.Perfume, id);
            }
            if (p.Grave.Contains(C.Perfume) && p.Search && !p.GraveLock && !p.NoBanish)
            {
                int pay = DiscardPick(p, false);
                if (pay != 0 && Cheap(p, pay) < 80)
                    foreach (int id in new[] { C.Tiger, C.Wolf, C.GoldLeo, C.Sheep, C.Chick })
                        if (!p.Hand.Contains(id) && p.Deck.Contains(id) && (id == C.Tiger && !p.Tiger ||
                            id == C.Wolf && !p.Wolf && !p.GraveFusion || id == C.GoldLeo && (p.Normal || p.Has(C.Dancer) && p.Has(C.Chick)) ||
                            id == C.Chick && p.Has(C.Dancer) && (p.Has(C.GoldLeo) || p.Has(C.Sheep)) ||
                            id == C.Sheep && !p.Spell(C.Poly)))
                            yield return new Move(C.Perfume, CardLocation.Grave, 1, id, pay);
            }
            if (!p.Tiger && p.Hand.Contains(C.Tiger) && p.Scales > 0 && p.Grave.Any(Member))
                yield return new Move(C.Tiger);
            if (!p.Wolf && p.Hand.Contains(C.Wolf) && p.Scales > 0 && !p.NoBanish && p.Grave.Any(Member))
                yield return new Move(C.Wolf);
            if (p.Tiger && !p.TigerUsed && !p.GraveLock && p.Open != 0)
            {
                int[] targets = p.Has(C.Chick) ? new[] { C.Sheep, C.GoldLeo, C.Bird, C.Marten, C.Hound } :
                    new[] { C.Chick, C.Sheep, C.GoldLeo, C.Bird, C.Marten };
                foreach (int id in targets.Where(p.Grave.Contains).Take(2))
                    yield return new Move(C.Tiger, CardLocation.SpellZone, pick: id);
            }
            if (p.Live(C.Dancer) && p.Can(C.Dancer, 1))
            {
                if (p.Tiger && p.TigerUsed)
                    yield return new Move(C.Dancer, CardLocation.MonsterZone, pick: C.Tiger);
                if (!p.Tiger && !p.Has(C.Liger))
                {
                    if (!p.Normal && p.Hand.Contains(C.Chick) && !p.Has(C.Chick))
                    {
                        if (p.Has(C.GoldLeo))
                            yield return new Move(C.Dancer, CardLocation.MonsterZone, pick: C.GoldLeo, pay: C.Chick);
                        else if (p.Has(C.Sheep))
                            yield return new Move(C.Dancer, CardLocation.MonsterZone, pick: C.Sheep, pay: C.Chick);
                    }
                    if (p.Has(C.Chick) && p.Hand.Contains(C.GoldLeo) && p.Can(C.GoldLeo))
                        yield return new Move(C.Dancer, CardLocation.MonsterZone, pick: C.Chick, pay: C.GoldLeo);
                }
            }
            if (p.Can(C.Marten) && (p.Hand.Contains(C.Marten) || !p.GraveLock && p.Grave.Contains(C.Marten)))
            {
                var from = p.Grave.Contains(C.Marten) && !p.GraveLock ? CardLocation.Grave : CardLocation.Hand;
                // Spend the four live bodies before bringing back Marten.
                // The replayed Tiger then revives Chick for Granite.
                if (p.Tiger && p.TigerUsed && p.Open != 0 &&
                    !(p.Has(C.Dancer) && !p.Has(C.Liger) && p.Field.Count(c => Member(c.Id)) >= 4 &&
                    (p.Spell(C.Poly) || p.Spell(C.Fusion))))
                    yield return new Move(C.Marten, from, pick: C.Tiger);
                if (!p.Has(C.Dancer) && !p.Has(C.Liger) && p.Has(C.Chick) && !p.Has(C.GoldLeo) &&
                    (p.Spell(C.Poly) || p.Hand.Contains(C.Sheep)))
                    yield return new Move(C.Marten, from, pick: C.Chick);
            }
            if (p.Has(C.Liger) && !p.Field.Any(c => c.HoundLock) && p.Extra.Contains(C.Granite) &&
                p.Search && p.Deck.Contains(C.Nibiru) && !p.Has(C.Granite) &&
                !((p.Tax || p.Fuwalos) && p.Hand.Contains(C.Nibiru)))
            {
                var a = p.Field.FirstOrDefault(c => c.Id == C.Chick && c.Level == 4);
                var b = p.Field.FirstOrDefault(c => c.Id == C.Marten && c.Level == 4);
                if (a != null && b != null && (a.Paid || !p.Extra.Contains(C.LeoDancer) || p.RedirectDeck))
                    yield return new Move(C.Granite, CardLocation.Extra, kind: ExecutorType.SpSummon, materials: new[] { a, b });
            }
            if (p.Spell(C.Poly) || p.Spell(C.Fusion) || p.Wolf && !p.WolfUsed)
                foreach (var m in Fusions(p, budget)) yield return m;
        }

        private static int MaterialOrder(Body c, int target)
        {
            if (c.From == CardLocation.MonsterZone)
            {
                if (c.Id == C.Chick) return 1;
                if (c.Id == C.GoldLeo) return 2;
                if (c.Id == C.Sheep) return 3;
                if (c.Id == C.Dancer) return 4;
                return 5;
            }
            if (c.From == CardLocation.Extra) return 6;
            if (c.From == CardLocation.Deck) return 7;
            if (c.From == CardLocation.Grave)
            {
                if (c.Id == C.Hound) return 100;
                if (c.Id == C.Dancer) return 60;
                if (c.Id == C.LeoDancer) return 11;
                if (c.Id == C.Chick) return 12;
                if (c.Id == C.Sheep) return 13;
                return 15;
            }
            if (Scale(c.Id)) return 45;
            if (c.Id == C.GoldLeo && target == C.Liger) return 16;
            return 9;
        }

        private static IEnumerable<Move> Fusions(Node p, Budget budget)
        {
            foreach (int spell in new[] { C.Poly, C.Fusion, C.Wolf })
            {
                bool wolf = spell == C.Wolf;
                if (wolf ? !p.Wolf || p.WolfUsed || p.NoBanish : !p.Spell(spell)) continue;
                if (spell == C.Fusion && !p.Can(spell)) continue;
                var pool = p.Field.Where(c => Member(c.Id) && c.Id != C.Liger && c.Id != C.LeoDancer &&
                    c.Id != C.Sabre).ToList();
                if (!wolf) pool.AddRange(p.Hand.Where(Member).Select(id => new Body(id, CardLocation.Hand)));
                if (!p.NoBanish && !p.GraveLock && (wolf || p.GraveFusion))
                    pool.AddRange(p.Grave.Where(Member).Select(id => new Body(id, CardLocation.Grave)));
                // This is a shared one-card allowance, never one from
                // the Main Deck and an additional one from the Extra.
                if (spell == C.Fusion && p.ExtraEnemy && !p.RedirectDeck)
                {
                    pool.AddRange(p.Extra.Distinct().Where(ExtraCat).Select(id => new Body(id, CardLocation.Extra)));
                    pool.AddRange(p.Deck.Distinct().Where(Member).Select(id => new Body(id, CardLocation.Deck)));
                }
                if (pool.Count < 2) continue;
                foreach (int target in new[] { C.Liger, C.Dancer, C.LeoDancer, C.Sabre, C.Panther, C.Cat })
                {
                    if (budget.Expired) yield break;
                    if (!p.Extra.Contains(target) || target != C.Liger && p.Has(C.Liger) ||
                        target == C.Dancer && (p.Has(target) || !p.Can(target)) ||
                        target == C.Cat && p.Extra.Contains(C.Dancer) && p.Search) continue;
                    int count = target == C.Liger ? 4 : target == C.LeoDancer || target == C.Sabre ? 3 : 2;
                    if (pool.Count < count) continue;
                    int required = target == C.Liger ? C.LeoDancer : target == C.LeoDancer ? C.Panther :
                        target == C.Panther ? C.Cat : 0;
                    var ordered = pool.Where(c => c.From != CardLocation.Extra || c.Id == required)
                        .OrderBy(c => MaterialOrder(c, target)).ToList();
                    var used = new List<Body>();
                    if (required != 0)
                    {
                        var named = ordered.FirstOrDefault(c => c.Named(required));
                        if (named == null) continue;
                        used.Add(named);
                    }
                    bool reserved = used.Any(c => c.From == CardLocation.Extra);
                    foreach (var c in ordered)
                    {
                        if (used.Contains(c)) continue;
                        if (c.From == CardLocation.Deck || c.From == CardLocation.Extra)
                        {
                            if (reserved) continue;
                            reserved = true;
                        }
                        used.Add(c);
                        if (used.Count == count) break;
                    }
                    if (used.Count != count || p.Open == 0 && !used.Any(c => c.From == CardLocation.MonsterZone)) continue;
                    var pieces = used.ToArray();
                    yield return wolf ? new Move(C.Wolf, CardLocation.SpellZone, pick: target, materials: pieces) :
                        Cast(p, spell, target, pieces);
                    if (target == C.Liger) break;
                }
            }
        }

        private static bool FinishFusion(Node n, Move m)
        {
            if (!n.Extra.Remove(m.Pick)) return false;
            var sent = new List<int>();
            foreach (var c in m.Materials)
            {
                bool grave;
                switch (c.From)
                {
                    case CardLocation.MonsterZone:
                        if (!n.Field.Contains(c)) return false;
                        n.Leave(c);
                        grave = !n.Redirect && !Scale(c.Id) && !(c.Id == C.Marten && !n.Can(C.Marten));
                        break;
                    case CardLocation.Hand:
                        if (!n.Hand.Remove(c.Id)) return false;
                        grave = !n.RedirectHand;
                        break;
                    case CardLocation.Grave:
                        if (!n.Grave.Remove(c.Id)) return false;
                        if (m.Id != C.Wolf) n.GraveFusion = false;
                        grave = false;
                        break;
                    case CardLocation.Deck:
                        if (!n.Deck.Remove(c.Id)) return false;
                        grave = !n.RedirectDeck;
                        break;
                    case CardLocation.Extra:
                        if (!n.Extra.Remove(c.Id)) return false;
                        grave = !n.RedirectDeck;
                        break;
                    default: return false;
                }
                if (grave && m.Id != C.Wolf) sent.Add(c.Id);
            }
            if (!n.Put(m.Pick, true, true)) return false;
            foreach (int id in sent) Sent(n, id, true);
            if (n.Mask && n.Can(C.Masquerade, 1) && !n.GraveLock && n.Grave.Remove(C.Poly))
            {
                n.Use(C.Masquerade, 1);
                n.Hand.Add(C.Poly);
                int cost = DiscardPick(n, true);
                if (cost != 0 && Cheap(n, cost) < 80 && n.Hand.Remove(cost))
                {
                    n.GraveFusion = true;
                    if (!n.RedirectHand) Sent(n, cost, true);
                }
            }
            else if (sent.Contains(C.Chick) && n.Can(C.Chick, 1) && !n.GraveLock && n.Grave.Remove(C.Poly))
            {
                n.Use(C.Chick, 1);
                n.Hand.Add(C.Poly);
            }
            if (m.Pick == C.Dancer && n.Use(C.Dancer)) n.Take(C.Perfume);
            if (sent.Contains(C.Sheep) && !n.GraveLock)
            {
                int take = new[] { C.Wolf, C.Tiger, C.GoldLeo, C.Bird, C.Chick }.FirstOrDefault(n.Grave.Contains);
                if (take != 0 && n.Grave.Remove(take)) n.Hand.Add(take);
            }
            return true;
        }

        // Costs are applied before the interrupted branch. Fusion materials,
        // mills, draws and the Masquerade discard move only on resolution.
        private static Node Apply(Node p, Move m, bool interrupted)
        {
            var n = p.Copy();
            if (m.Kind == ExecutorType.Summon)
            {
                if (!n.Hand.Remove(m.Id) || !n.Put(m.Id, false)) return null;
                n.Normal = false;
                if (!interrupted) Summoned(n, m.Id);
                else n.Use(m.Id);
                return n;
            }
            if (m.Kind == ExecutorType.SpSummon)
            {
                if (!n.Extra.Remove(C.Granite)) return null;
                foreach (var b in m.Materials) n.Leave(b);
                if (!n.Put(C.Granite, true, true)) return null;
                if (!n.Redirect) n.Grave.Add(C.Chick);
                if (!interrupted) n.Take(C.Nibiru);
                n.Granite = true;
                return n;
            }
            if (m.Id == C.Chick)
            {
                var old = m.Materials[0];
                if (!(ExtraCat(m.Pick) ? n.Extra : n.Deck).Remove(m.Pick)) return null;
                n.Field[n.Field.IndexOf(old)] = new Body(old.Id, old.From, old.Slot, old.Disabled || interrupted ? 0 :
                    m.Pick, true, old.Disabled, old.HoundLock, old.Attackable, old.Attack, old.Level);
                Sent(n, m.Pick, false);
                if (m.Pick == C.Sheep && n.Live(C.GoldLeo) && !n.GraveLock && n.Use(C.GoldLeo, 1) &&
                    n.Grave.Remove(C.Sheep)) n.Hand.Add(C.Sheep);
                return n;
            }
            if (m.Id == C.Sheep || m.Id == C.Perfume && m.From == CardLocation.Grave)
            {
                if (m.From == CardLocation.Grave && !n.Grave.Remove(m.Id)) return null;
                int cost = m.Id == C.Sheep ? m.Id : m.Pay;
                if (!n.Hand.Remove(cost)) return null;
                if (!n.RedirectHand) Sent(n, cost, false);
                if (interrupted) return n;
                if (m.Id == C.Sheep && m.Index == 0)
                {
                    if (!n.Grave.Remove(m.Pick)) return null;
                    n.Hand.Add(m.Pick);
                }
                else if (!n.Take(m.Pick)) return null;
                return n;
            }
            if (m.Id == C.Dancer || m.Id == C.Marten)
            {
                n.Use(m.Id, m.Id == C.Dancer ? 1 : 0);
                if (interrupted) return n;
                if (m.Pick == C.Tiger)
                {
                    n.Tiger = n.TigerUsed = false;
                    n.Scales++;
                    n.Zones++;
                }
                else
                {
                    var bounce = n.Field.FirstOrDefault(c => c.Id == m.Pick);
                    if (bounce == null) return null;
                    n.Leave(bounce);
                }
                n.Hand.Add(m.Pick);
                if (m.Id == C.Marten)
                {
                    if (!(m.From == CardLocation.Hand ? n.Hand : n.Grave).Remove(m.Id) || !n.Put(m.Id, true)) return null;
                }
                else if (m.Pay != 0)
                {
                    if (!n.Hand.Remove(m.Pay) || !n.Put(m.Pay, true)) return null;
                    Summoned(n, m.Pay);
                }
                return n;
            }
            if (Scale(m.Id))
            {
                if (m.From == CardLocation.Hand)
                {
                    if (!n.Hand.Remove(m.Id)) return null;
                    if (interrupted) return n;
                    n.Scales--;
                    n.Zones--;
                    if (m.Id == C.Tiger) n.Tiger = true;
                    else n.Wolf = true;
                    return n;
                }
                if (m.Id == C.Tiger) n.TigerUsed = true;
                else n.WolfUsed = true;
                if (interrupted) return n;
                if (m.Id == C.Tiger) return n.Grave.Remove(m.Pick) && n.Put(m.Pick, true, false, true) ? n : null;
                return FinishFusion(n, m) ? n : null;
            }
            if (m.Id == C.Masquerade && m.Pick != 0)
            {
                n.Use(C.Masquerade);
                if (interrupted) return n;
                if (!n.Deck.Remove(m.Pick)) return null;
                Sent(n, m.Pick, true);
                return n;
            }
            bool permanent = m.Id == C.Masquerade || m.Id == C.Tenki;
            if (m.From == CardLocation.SpellZone)
            {
                if (!n.Back.Remove(m.Id)) return null;
                if (!permanent) n.Zones++;
            }
            else
            {
                if (!n.Hand.Remove(m.Id)) return null;
                if (permanent) n.Zones--;
            }
            if (m.Id == C.Fusion || m.Id == C.Tenki) n.Use(m.Id);
            if (!permanent && !n.RedirectSpell) n.Grave.Add(m.Id);
            if (interrupted) return n;
            switch (m.Id)
            {
                case C.Masquerade: n.Mask = n.ReadyMask = true; break;
                case C.Tenki: if (!n.Take(m.Pick)) return null; break;
                case C.Burial:
                    if (!n.Deck.Remove(m.Pick)) return null;
                    Sent(n, m.Pick, true);
                    break;
                case C.Perfume:
                    if (!n.Grave.Remove(m.Pick) || !n.Put(m.Pick, true)) return null;
                    Summoned(n, m.Pick);
                    break;
                case C.Poly:
                case C.Fusion: return FinishFusion(n, m) ? n : null;
            }
            return n;
        }

        private static int Damage(Node p)
        {
            return p.Field.Where(c => c.Attackable).Sum(c => c.Attack *
                (!c.Disabled && (c.Id == C.Liger || c.Id == C.LeoDancer) ? 2 : 1));
        }

        private static int Score(Node p)
        {
            int value = p.Hand.Count * 28 + p.Drawn * 25 + p.Field.Count * 38 +
                Damage(p) / 55 - 160 * p.Taxed - Math.Max(0, p.Taxed - 2) * 100;
            if (p.Battle && p.Enemies == 0 && p.Life > 0 && Damage(p) >= p.Life) value += 4800;
            int ligers = p.Field.Count(c => c.Id == C.Liger && !c.Disabled);
            value += ligers * 1620;
            if (p.Live(C.LeoDancer)) value += 690;
            if (p.Live(C.Sabre)) value += 440;
            if (p.Live(C.Panther)) value += 325;
            if (p.Live(C.Cat)) value += 140;
            if (p.Live(C.Granite)) value += 275;
            if (p.Hand.Contains(C.Nibiru)) value += 220;
            if (p.Grave.Contains(C.Hound) && !p.NoBanish && !p.GraveLock && p.Can(C.Hound, 1))
            {
                value += 75;
                if (p.Grave.Any(ExtraCat)) value += 300;
            }
            if (p.Live(C.Dancer))
            {
                value += 245;
                if (p.Can(C.Dancer, 1) && p.Tiger && p.TigerUsed) value += 85;
            }
            if (p.Has(C.GoldLeo) && p.Has(C.Chick) && !p.Has(C.Dancer)) value += 100;
            if (p.Has(C.Chick) && p.Can(C.GoldLeo, 1) && p.Live(C.GoldLeo) && p.Deck.Contains(C.Sheep)) value += 105;
            if (p.Field.Any(c => c.Id == C.Chick && c.Named(C.LeoDancer))) value += 120;
            if ((p.GraveFusion || p.Wolf) && p.Grave.Contains(C.LeoDancer)) value += 90;
            if (p.Mask) value += p.ReadyMask && p.Can(C.Masquerade) ? 115 : 60;
            if (p.Tiger) value += p.TigerUsed ? 68 : 90;
            if (p.Wolf) value += p.WolfUsed ? 38 : 65;
            if (p.GraveFusion && !p.NoBanish && !p.GraveLock) value += 160;
            if (p.Normal && p.Hand.Contains(C.GoldLeo)) value += 125;
            if (p.Normal && p.Hand.Contains(C.Chick) && p.Live(C.GoldLeo)) value += 90;
            if (p.Hand.Contains(C.Sheep) && p.Search && p.Deck.Contains(C.Poly)) value += 68;
            if (p.Spell(C.Poly) || p.Spell(C.Fusion)) value += 105;
            if (p.Spell(C.Perfume) && p.Grave.Contains(C.Chick)) value += 145;
            if (p.Hand.Contains(C.Masquerade) && !p.Mask) value += 68;
            if (p.Hand.Contains(C.Tiger) && !p.Tiger && p.Grave.Any(Member)) value += 65;
            if (p.Hand.Contains(C.AshBlossomJoyousSpring)) value += 42;
            if (p.Hand.Contains(C.InfiniteImpermanence)) value += 52;
            if (p.Hand.Contains(C.CalledByTheGrave)) value += 58;
            return value;
        }

        private static int Interrupt(Node p, Move m, Budget budget)
        {
            if (budget.Full || m.Id == C.Chick || m.Kind == ExecutorType.Summon && m.Id != C.GoldLeo) return 0;
            budget.Nodes++;
            var stopped = Apply(p, m, true);
            if (stopped == null) return 100;
            int retry = Score(stopped), used = 0;
            foreach (var a in Steps(stopped, budget))
            {
                if (budget.Full || used++ == 7) break;
                budget.Nodes++;
                var n = Apply(stopped, a, false);
                if (n != null) retry = Math.Max(retry, Score(n));
            }
            return Math.Min(120, Math.Max(0, Score(p) + 60 - retry));
        }

        private static Node Search(Node start, Offers offers, Budget budget)
        {
            var beam = new List<Node> { start };
            var seen = new Dictionary<string, int>();
            Node best = null;
            int high = Score(start);
            for (int d = 1; d <= 14 && !budget.Full && beam.Count != 0; d++)
            {
                var next = new List<Node>();
                foreach (var p in beam)
                {
                    if (budget.Full) break;
                    foreach (var m in Steps(p, budget))
                    {
                        if (budget.Full) break;
                        if (d == 1 && !offers.Contains(m)) continue;
                        budget.Nodes++;
                        Node n = Apply(p, m, false);
                        if (n == null) continue;
                        n.Depth = d;
                        if (d == 1)
                        {
                            n.First = m;
                            n.Expect = n.Position();
                            n.Risk = Interrupt(start, m, budget);
                        }
                        n.Value = Score(n) - 3 * d - n.Risk;
                        string key = n.Key();
                        int old;
                        if (seen.TryGetValue(key, out old) && old >= n.Value) continue;
                        seen[key] = n.Value;
                        if (n.Value > high) { high = n.Value; best = n; }
                        next.Add(n);
                    }
                }
                beam = next.OrderByDescending(c => c.Value).Take(20).ToList();
            }
            return best;
        }

        private static void Trace(string message) { Logger.DebugWriteLine("[Lunalight/PLAN] " + message); }

        private void Disconnect(Exception error)
        {
            _lifetime.Cancel();
            _accepted = null;
            _best = null;
            _pieces = null;
            _expected = null;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            _observed = Duel.MainPhase;
            _responding = true;
            _best = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) _normal = true;
        }

        private void Decide()
        {
            var menu = Duel.MainPhase;
            if (menu == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn ||
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 ||
                ReferenceEquals(_observed, menu)) return;
            _observed = menu;
            _responding = _finish = false;
            _best = null;
            _accepted = null;
            _pieces = null;
            if (!Bot.DeckTrackingActive || _lifetime.IsCancellationRequested) return;
            var budget = new Budget { Token = _lifetime.Token };
            bool held = false;
            try
            {
                held = Capacity.Wait(Math.Max(0, Budget.Milliseconds - (int)budget.Clock.ElapsedMilliseconds), budget.Token);
                if (!held || budget.Expired) return;
                var state = ReadNode();
                if (_expected != null)
                {
                    Trace(_expected == state.Position() ? "prediction matched" : "replan from current resources");
                    _expected = null;
                }
                _finish = state.Battle && state.Enemies == 0 && state.Life > 0 && Damage(state) >= state.Life;
                if (_finish) return;
                var best = Search(state, new Offers(menu), budget);
                if (budget.Expired) return;
                _best = best;
                if (best == null && state.Tax && state.Live(C.Liger) && !state.Battle)
                    _finish = true;
                Trace("nodes=" + budget.Nodes + (best == null ? " no improvement" : " value=" + best.Value +
                    " risk=" + best.Risk + " depth=" + best.Depth + " first=" + best.First.Id +
                    " pick=" + best.First.Pick + " pay=" + best.First.Pay));
            }
            catch (OperationCanceledException) { _best = null; }
            finally { if (held) Capacity.Release(); }
        }

        private List<ClientCard> Bind(Move m)
        {
            var chosen = new List<ClientCard>();
            foreach (var b in m.Materials)
            {
                if (b.From == CardLocation.Deck)
                {
                    if (!Bot.HasInDeck(b.Id) || !ExtraEnemy()) return null;
                    continue;
                }
                ClientCard card;
                if (b.From == CardLocation.MonsterZone)
                {
                    card = Bot.MonsterZone[b.Slot];
                    if (card == null || card.Id != b.Id || !card.IsFaceup() || card.IsDisabled() != b.Disabled ||
                        b.Copy != 0 && !b.Disabled && !FusionName(card, b.Copy)) return null;
                }
                else
                {
                    IEnumerable<ClientCard> source = b.From == CardLocation.Hand ? Bot.Hand :
                        b.From == CardLocation.Grave ? Bot.Graveyard : Bot.ExtraDeck;
                    card = source.FirstOrDefault(c => c.Id == b.Id && !chosen.Contains(c));
                }
                if (card == null || card.Controller != 0 || card.Location != b.From || chosen.Contains(card)) return null;
                if (b.From == CardLocation.Extra && !ExtraEnemy()) return null;
                if (b.From == CardLocation.Grave && (NoBanish() || GraveLocked() || m.Id != C.Wolf && !_graveMaterial))
                    return null;
                chosen.Add(card);
            }
            return chosen;
        }

        private bool TryPlan()
        {
            Decide();
            if (_best == null || _responding || _lifetime.IsCancellationRequested || AI.SelectingEffectYn ||
                Duel.CurrentChain.Count != 0 || !ReferenceEquals(_observed, Duel.MainPhase)) return false;
            var m = _best.First;
            if (Type != m.Kind || Card == null || Card.Id != m.Id || Card.Location != m.From || Card.Controller != 0 ||
                !new Offers(Duel.MainPhase).Contains(m)) return false;
            if (Type == ExecutorType.Activate && (Offset(m.Id, ActivateDescription) != m.Index ||
                m.Id != C.Chick && !Ready())) return false;
            var materials = Bind(m);
            if (materials == null || m.Id == C.Chick && Type == ExecutorType.Activate && materials[0] != Card)
                return false;
            if (m.Id == C.Granite)
            {
                if (HoundLocked() || !Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 4, 2)
                    .Any(pair => pair.Count == 2 && materials.All(pair.Contains))) return false;
                AI.SelectMaterials(materials.OrderByDescending(c => c.Id == C.Marten).ToList());
            }
            if (m.Id == C.Chick && Type == ExecutorType.Activate) _chickPayer = Card;
            _accepted = m;
            _expected = _best.Expect;
            _best = null;
            return true;
        }

        private bool TaxedDuplicate()
        {
            return Hand(C.Nibiru) && (enemyResolvedEffectIdList.Contains(_CardId.MaxxC) ||
                enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool HoundLocked()
        {
            return _houndBody != null && _houndBody.Controller == 0 &&
                _houndBody.Location == CardLocation.MonsterZone && _houndBody.IsFaceup() &&
                Bot.MonsterZone.Contains(_houndBody);
        }

        private IList<ClientCard> PlannedPick(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            if (_accepted == null || _accepted.Id != source || _accepted.Kind != ExecutorType.Activate ||
                min > 1 || max < 1) return null;
            var m = _accepted;
            int id = m.Pick;
            if (id == 0) return null;
            if (source == C.Poly || source == C.Fusion || source == C.Wolf)
            {
                if (hint != HintMsg.SpSummon || !cards.All(c => c.Location == CardLocation.Extra)) return null;
                var actual = cards.FirstOrDefault(c => c.Controller == 0 && c.Id == m.Pick);
                if (actual == null) return null;
                _pieces = Bind(m);
                if (_pieces == null) return null;
                _fusionTarget = actual.Id;
                return new[] { actual };
            }
            if (source == C.Perfume && cards.All(c => c.Location == CardLocation.Hand)) id = m.Pay;
            if (source == C.Dancer && hint == HintMsg.SpSummon) id = m.Pay;
            if (source == C.Masquerade && hint != HintMsg.ToGrave ||
                source == C.Chick && hint != HintMsg.ToGrave ||
                source == C.Marten && hint != HintMsg.ReturnToHand) return null;
            return id == 0 ? null : Prefer(cards, min, max, id);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // These are paid before OnChaining. Do not bind a stale card
            // reference or treat a cost as a card sent by an effect.
            if (_chickPayer != null && _accepted == null && RouteLink() == null &&
                hint == HintMsg.ToGrave && !AI.HaveSelectedCards())
            {
                var cost = Prefer(cards, min, max, ChickCost(), C.LeoDancer, C.Panther, C.Marten);
                if (cost != null) return cost;
            }
            if (RouteLink() == null && !AI.HaveSelectedCards() && _accepted != null &&
                (_accepted.Id == C.Chick && hint == HintMsg.ToGrave || _accepted.Id == C.Perfume &&
                    _accepted.From == CardLocation.Grave && hint == HintMsg.Discard))
            {
                var pick = PlannedPick(_accepted.Id, cards, min, max, hint);
                if (pick != null) return pick;
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _fusionNames.Clear();
            _uses.Clear();
            _masquerades.Clear();
            _usedScales.Clear();
            _paidChicks.Clear();
            _normal = _responding = _finish = false;
            _chickPayer = null;
            _observed = null;
            _best = null;
            _accepted = null;
            _expected = null;
            _pieces = null;
            _summonedLeo = null;
            _usedHound = _usedMasquerade = _usedRecovery = _graveMaterial = _madeLiger = false;
            _sentName = 0;
            _fusionTarget = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _chickPayer = null;
            _accepted = null;
            _pieces = null;
            _best = null;
            _sentName = 0;
            _fusionTarget = 0;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card != null && card.IsFacedown())
            {
                _fusionNames.Remove(card);
                _paidChicks.Remove(card);
                _usedScales.Remove(card);
                _tigerCalls.Remove(card);
                _masquerades.Remove(card);
                if (card == _houndBody) _houndBody = null;
            }
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null) return;
            _best = null;
            if (currentLocation == (int)CardLocation.MonsterZone && previousLocation == (int)CardLocation.Extra)
                _extraArrivals.Add(card);
            else if (currentLocation != (int)CardLocation.MonsterZone) _extraArrivals.Remove(card);
            if (previousLocation == (int)CardLocation.MonsterZone &&
                (currentLocation != previousLocation || previousControler != currentControler))
            {
                _fusionNames.Remove(card);
                _paidChicks.Remove(card);
                _tigerCalls.Remove(card);
                if (card == _houndBody) _houndBody = null;
            }
            if (previousLocation == (int)CardLocation.SpellZone && currentLocation != previousLocation)
            {
                _usedScales.Remove(card);
                _masquerades.Remove(card);
            }
            if (previousControler != 0 || currentControler != 0) return;
            // Gold Leo has two optional triggers. A later Lunalight sent to the
            // graveyard opens the recovery window, even if the search was skipped.
            if (card.IsCode(C.GoldLeo) && currentLocation == (int)CardLocation.MonsterZone
                && previousLocation != currentLocation)
                _summonedLeo = card;
            if (currentLocation == (int)CardLocation.Grave && Lunalight(card))
                _summonedLeo = null;
            if (card.IsCode(C.Liger) && previousLocation == (int)CardLocation.Extra
                && currentLocation == (int)CardLocation.MonsterZone)
                _madeLiger = true;
            // The core can report the cost movement before OnChaining.
            // Observe the actual sent card, never just the proposed name.
            if (_chickPayer != null && previousLocation == (int)CardLocation.Extra &&
                currentLocation == (int)CardLocation.Grave && card.IsCode(C.LeoDancer, C.Panther, C.Cat))
                _sentName = card.Id;
            ChainInfo link = RouteLink();
            if (link == null) return;

            if (link.IsActivateCode(C.Hound) && previousLocation == (int)CardLocation.Deck
                && currentLocation == (int)CardLocation.MonsterZone)
            {
                _usedHound = true;
                _houndBody = card;
            }
            if (link.IsActivateCode(C.Tiger) && previousLocation == (int)CardLocation.Grave &&
                currentLocation == (int)CardLocation.MonsterZone && link.ActivateLocation == CardLocation.SpellZone)
                _tigerCalls.Add(card);
            if (link.IsActivateCode(C.Chick) && card.IsCode(C.LeoDancer, C.Panther, C.Cat)
                && previousLocation == (int)CardLocation.Extra && currentLocation == (int)CardLocation.Grave)
                _sentName = card.Id;
            if (link.IsActivateCode(C.Masquerade))
            {
                if (card.IsCode(C.Poly) && currentLocation == (int)CardLocation.Hand)
                    _usedRecovery = true;
                if (previousLocation == (int)CardLocation.Hand &&
                    (currentLocation == (int)CardLocation.Grave || currentLocation == (int)CardLocation.Removed))
                    _graveMaterial = true;
            }
            if (link.IsActivateCode(C.Poly, C.Fusion) && previousLocation == (int)CardLocation.Grave
                && currentLocation == (int)CardLocation.Removed)
                _graveMaterial = false;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0) return;
            int id = link.ActivateId;
            int index = Offset(id, link.ActivateDescription);
            bool negated = Duel.IsCurrentSolvingChainNegated();
            if (id == C.GoldLeo || id == C.Hound || id == C.Marten || id == C.Bird ||
                id == C.Dancer || id == C.Fusion || id == C.Tenki ||
                id == C.Chick && link.ActivateLocation == CardLocation.Grave)
            {
                if (id == C.Marten && link.ActivateLocation == CardLocation.Grave &&
                    link.ActivateDescription != Util.GetStringId(C.Marten, 0)) index = 1;
                if (id == C.Dancer && (link.ActivateDescription == 0 ||
                    _accepted != null && _accepted.Id == C.Dancer)) index = 1;
                if (id == C.Chick) index = 1;
                if (index >= 0) _uses.Add(id * 16 + index);
            }
            if (Scale(id) && link.RelatedCard != null && link.ActivateLocation == CardLocation.SpellZone &&
                link.ActivateDescription != 1160 && link.RelatedCard.Location == CardLocation.SpellZone)
                _usedScales.Add(link.RelatedCard);
            if (id == C.Chick && link.RelatedCard != null && link.ActivateLocation == CardLocation.MonsterZone)
            {
                _paidChicks.Add(link.RelatedCard);
            }
            if (id == C.Masquerade && !negated)
            {
                if (link.RelatedCard != null && link.ActivateDescription == 0 &&
                    link.RelatedCard.Location == CardLocation.SpellZone) _masquerades.Add(link.RelatedCard);
            }
            if (negated)
            {
                _accepted = null;
                Trace("interrupted " + id + " after payment");
            }
            if (link.IsActivateCode(C.Hound) && link.ActivateDescription == Util.GetStringId(C.Hound, 0))
                _usedHound = true;
            if (link.IsActivateCode(C.Masquerade) && link.ActivateDescription == Util.GetStringId(C.Masquerade, 0))
                _usedMasquerade = true;
            if (link.IsActivateCode(C.Masquerade) && link.ActivateDescription != Util.GetStringId(C.Masquerade, 0)
                && _usedMasquerade && Bot.HasInGraveyardOrInBanished(C.Poly))
                _usedRecovery = true;
            if (link.IsActivateCode(C.Chick) && link.ActivateLocation == CardLocation.MonsterZone && _sentName != 0
                && link.RelatedCard != null && (_chickPayer == null || _chickPayer == link.RelatedCard)
                && !Duel.IsCurrentSolvingChainNegated() && link.RelatedCard.Location == CardLocation.MonsterZone
                && link.RelatedCard.IsFaceup() && !link.RelatedCard.IsDisabled())
                _fusionNames[link.RelatedCard] = _sentName;
        }

        // Evaluate just the next Fusion. The actual list may change before
        // resolution, so the engine's offered Fusion Monsters still decide.
        private static bool Lunalight(ClientCard c)
        {
            return c.IsCode(C.GoldLeo, C.Chick, C.Marten, C.Hound, C.Bird, C.Sheep, C.Tiger, C.Wolf,
                C.Dancer, C.LeoDancer, C.Sabre, C.Cat, C.Panther, C.Liger);
        }

        private bool FusionName(ClientCard card, int name)
        {
            int copied;
            return card.CurrentCode == name || !card.IsDisabled() &&
                _fusionNames.TryGetValue(card, out copied) && copied == name;
        }

        private int ForecastFusion(int source)
        {
            var material = Bot.GetFaceupMonsters().Where(c => Lunalight(c) && !c.IsCode(C.Liger, C.LeoDancer, C.Sabre)).ToList();
            if (source != C.Wolf)
                material.AddRange(Bot.Hand.Where(Lunalight));
            if (source == C.Wolf && NoBanish()) return 0;
            if ((source == C.Wolf || _graveMaterial) && !NoBanish() && !GraveLocked())
                material.AddRange(Bot.Graveyard.Where(Lunalight));
            bool extra = source == C.Fusion && ExtraEnemy() &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            int count = material.Count + (extra ? 1 : 0);
            if (count >= 4 && Bot.HasInExtra(C.Liger) && (material.Any(c => FusionName(c, C.LeoDancer))
                || extra && Bot.HasInExtra(C.LeoDancer))) return C.Liger;
            if (_madeLiger) return 0;
            if (count >= 3 && Bot.HasInExtra(C.LeoDancer) && (material.Any(c => FusionName(c, C.Panther))
                || extra && Bot.HasInExtra(C.Panther))) return C.LeoDancer;
            if (count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Dancer)
                && (Searchable(C.Perfume) || Hand(C.Perfume) || Field(C.Tiger) || Hand(C.Tiger)))
                return C.Dancer;
            if (count >= 2 && Bot.HasInExtra(C.Panther) && (material.Any(c => FusionName(c, C.Cat))
                || extra && Bot.HasInExtra(C.Cat))) return C.Panther;
            if (count >= 3 && Bot.HasInExtra(C.Sabre)) return C.Sabre;
            if (count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Cat)) return C.Cat;
            return count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Dancer) ? C.Dancer : 0;
        }

        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        // The client normalizes generic single-effect confirmations to -1.
        // Idle effects such as Perfume Dancer's bounce can also lack a description.
        private bool OptionalTrigger(CardLocation location)
        {
            return AI.SelectingEffectYn && ActivateDescription == -1 && Card.Location == location;
        }

        private bool CanAttackThisTurn()
        {
            return Duel.Turn > 1 && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1;
        }

        private bool MultipleAttacks()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < Card.Attack);
        }

        private bool CatDancer()
        {
            if (Effect(1)) return true;
            return Ready() && CanAttackThisTurn() && MultipleAttacks()
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(C.Sheep, C.GoldLeo, C.Marten, C.Bird, C.Chick));
        }

        private bool SilverHound()
        {
            if (!Ready()) return false;
            if (Effect(0) || OptionalTrigger(CardLocation.Grave) && !Respond())
                return !_usedHound && (!_madeLiger || !Field(C.Chick) && Hand(C.Poly));
            return Effect(1) && Respond();
        }

        private bool Sweep()
        {
            if (!Ready() || Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && link.IsActivateCode(C.Liger, C.Nibiru))) return false;
            // The Lua offer already requires a Special Summoned enemy. A lone
            // extender can wait until it activates, attacks or leaves Main Phase.
            var monsters = Enemy.GetFaceupMonsters();
            return Duel.Player == 0 || Respond() || Duel.Phase != DuelPhase.Main1
                || monsters.Count >= 2 || monsters.Any(c => c.Attack >= 2400);
        }

        private bool Nibiru()
        {
            return Duel.Player == 1 && Ready() && Enemy.GetFaceupMonsters().Count >= 2
                && !Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(C.Liger))
                && Bot.GetFaceupMonsters().All(c => !c.IsCode(C.LeoDancer, C.Sabre));
        }

        private bool GoldLeo()
        {
            if (!Ready()) return false;
            bool generic = OptionalTrigger(CardLocation.MonsterZone);
            if (Effect(0) || generic && Card == _summonedLeo)
            {
                _summonedLeo = null;
                return DefaultCheckWhetherBotCanSearch();
            }
            // The first two sends can offer this trigger early. Marten and
            // Hound belong in the GY. Save the recycle for Chick's paid cost.
            return (Effect(1) || generic) && Bot.Graveyard.LastOrDefault(Lunalight)?.Id == C.Sheep;
        }

        private bool Masquerade()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !_usedMasquerade && !_madeLiger && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            if (Effect(0)) return !_usedMasquerade && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            return Bot.HasInGraveyardOrInBanished(C.Poly);
        }

        private bool FoolishBurial()
        {
            if (!Ready() || _madeLiger || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                return false;
            return (!Grave(C.Marten) && Bot.HasInDeck(C.Marten) && DefaultCheckWhetherBotCanSearch())
                || (!_usedHound && Bot.HasInDeck(C.Hound))
                || (Grave(C.Chick) && !Field(C.Chick) && Bot.HasInDeck(C.Bird));
        }

        private bool KaleidoChick()
        {
            if (Card.Location == CardLocation.Grave)
                return Ready() && Grave(C.Poly) && (_usedRecovery ||
                    !Bot.HasInSpellZone(C.Masquerade, notDisabled: true, faceUp: true));
            if (Card.Location == CardLocation.Removed)
                return Ready() && Duel.Player == 0;
            // A Tiger-revived Chick is negated. Sending Leo Dancer for cost
            // still provides the named material for the second fusion.
            if (Card.Location != CardLocation.MonsterZone || _paidChicks.Contains(Card) ||
                !(NeedSheep() || Bot.HasInExtra(C.LeoDancer) || Bot.HasInExtra(C.Panther))) return false;
            _chickPayer = Card;
            return true;
        }

        private bool NeedSheep()
        {
            return Bot.HasInMonstersZone(C.GoldLeo, notDisabled: true, faceUp: true)
                && !Field(C.Dancer) && !_madeLiger && !Grave(C.Sheep)
                && Bot.HasInDeck(C.Sheep) && !Hand(C.Sheep);
        }

        private int ChickCost()
        {
            if (NeedSheep()) return C.Sheep;
            if (Hand(C.Perfume) && !Field(C.GoldLeo) && !Field(C.Dancer) && !_madeLiger &&
                !Grave(C.GoldLeo) && Searchable(C.GoldLeo) && !GraveLocked() &&
                !_uses.Contains(C.GoldLeo * 16)) return C.GoldLeo;
            if (!Field(C.GoldLeo) && !Field(C.Dancer) && !_madeLiger && !Grave(C.Marten) &&
                !GraveLocked() && Bot.HasInDeck(C.Marten) && !_uses.Contains(C.Marten * 16) &&
                (Hand(C.Poly) || Hand(C.Sheep))) return C.Marten;
            // With search locked and no reviver, three bodies can still
            // make the double-attacking Leo Dancer by copying Panther.
            if (!_madeLiger && !Field(C.Dancer) && !Hand(C.Perfume) && !Hand(C.Tiger) && !Field(C.Tiger)
                && !Searchable(C.Perfume) && !Hand(C.Wolf) && !Field(C.Wolf) && !_graveMaterial
                && Bot.GetFaceupMonsters().Count(Lunalight) + Bot.Hand.Count(Lunalight) == 3)
                return C.Panther;
            return C.LeoDancer;
        }

        private bool BlackSheep()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            if (Card.Location != CardLocation.Hand) return false;
            if (Effect(1)) return Searchable(C.Poly) && (!Hand(C.Poly) || !Grave(C.Sheep) && !Field(C.Dancer));
            return Effect(0) && (Grave(C.Wolf) && !Field(C.Wolf) && !Hand(C.Wolf)
                || Grave(C.Tiger) && !Field(C.Tiger) && !Hand(C.Tiger)
                || Grave(C.Chick) && !Hand(C.Chick) && !Field(C.Chick) && Hand(C.Poly));
        }

        private bool EmeraldBird()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            return DefaultCheckWhetherBotCanDraw() && (Hand(C.Marten) || !_usedHound && Hand(C.Hound));
        }

        private bool LunaLightPerfume()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.Grave)
                return !Field(C.Chick) && Grave(C.Chick) || !_madeLiger && (!Field(C.Dancer) || CanAttackThisTurn());
            if (!DefaultCheckWhetherBotCanSearch() || !Bot.Hand.Any(c => DiscardCost(c) < 80))
                return false;
            return !Hand(C.Tiger) && !Field(C.Tiger) && Searchable(C.Tiger)
                || !Hand(C.Wolf) && !Field(C.Wolf) && Searchable(C.Wolf) && !_graveMaterial;
        }

        private bool Tiger()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(C.Tiger) && (Bot.Graveyard.Any(Lunalight) || Hand(C.Wolf) || Field(C.Wolf));
            if (Card.Location != CardLocation.SpellZone) return true;
            if (_madeLiger) return Field(C.Marten) && Grave(C.Chick);
            return Grave(C.Chick) || Grave(C.GoldLeo) || Grave(C.Sheep) || Grave(C.Marten);
        }

        private bool PerfumeDancer()
        {
            if (!Ready() || Effect(0) || OptionalTrigger(CardLocation.MonsterZone)) return false;
            if (Card.Location == CardLocation.Grave)
                return CanAttackThisTurn() && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.BaseDefense > 0)
                    && (!Grave(C.Hound) || Bot.Graveyard.Count(c => c.IsCode(C.Dancer, C.LeoDancer, C.Sabre, C.Panther)) > 1);
            return Bot.HasInSpellZone(C.Tiger, faceUp: true) && Bot.Graveyard.Any(Lunalight);
        }

        private bool ResetTiger()
        {
            if (!Effect(0) || !Ready()) return false;
            if (!Bot.HasInSpellZone(C.Tiger, faceUp: true))
                return !_usedMasquerade && !_madeLiger && Bot.HasInSpellZone(C.Masquerade, faceUp: true);
            if (_madeLiger)
                return Grave(C.Chick) && Searchable(C.Nibiru) && !TaxedDuplicate() && !Field(C.Granite);
            return !Field(C.Dancer) || Bot.GetFaceupMonsters().Count(Lunalight) < 4;
        }

        private bool Fuse()
        {
            if (!Ready()) return false;
            int target = ForecastFusion(Card.Id);
            // Do not settle for a smaller Fusion if a live Wolf can make Liger.
            return target == C.Liger || target != 0 && (!(Hand(C.Wolf) || Field(C.Wolf))
                || ForecastFusion(C.Wolf) != C.Liger);
        }

        private bool Wolf()
        {
            if (!Ready() || NoBanish() || Card.Location == CardLocation.Hand && Field(C.Wolf)) return false;
            return ForecastFusion(C.Wolf) != 0 || Card.Location == CardLocation.Hand && Field(C.Tiger)
                && Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Bird, C.Sheep));
        }

        private bool Pendulum()
        {
            return Card.Location == CardLocation.SpellZone && Field(C.Tiger) && Field(C.Wolf)
                && !_madeLiger && Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Bird, C.Sheep));
        }

        public override IList<ClientCard> OnSelectPendulumSummon(IList<ClientCard> cards, int min, int max)
        {
            return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Bird, C.Sheep, C.Marten, C.Hound);
        }

        // Higher scores preserve the card. The cost of Perfume does not trigger
        // Hound or Marten, unlike discarding by Gold Leo or Masquerade's effect.
        private int DiscardCost(ClientCard card)
        {
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1) return 0;
            if (card.IsCode(C.Tenki, C.Burial) || card.IsCode(C.Masquerade) && Field(C.Masquerade)) return 5;
            if (card.IsCode(C.GoldLeo) && (Field(C.GoldLeo) || Grave(C.GoldLeo))) return 10;
            if (card.IsCode(C.Perfume) && Field(C.Chick)) return 15;
            if (card.IsCode(C.Wolf) && _graveMaterial) return 30;
            if (card.IsCode(C.Poly, C.Tiger) || card.IsCode(C.Chick) && !Field(C.Chick)
                || card.IsCode(C.Masquerade) && !Field(C.Masquerade)) return 100;
            if (card.IsCode(C.Wolf, C.Perfume) || card.IsCode(C.Sheep) && !Hand(C.Poly)) return 80;
            if (card.IsCode(C.Marten, C.Hound, C.Bird)) return 20;
            if (card.IsCode(C.CalledByTheGrave)) return 58;
            if (card.Id == C.Nibiru && TaxedDuplicate()) return 65;
            if (card.IsCode(C.InfiniteImpermanence)) return 52;
            return 40;
        }

        private IList<ClientCard> Discard(IList<ClientCard> cards, int min, int max, bool byEffect)
        {
            var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).Distinct().ToList();
            int amount = Math.Max(1, min);
            if (amount > max || hand.Count < amount) return null;
            if (byEffect)
            {
                if (!_usedHound && hand.Any(c => c.Id == C.Hound) && !Field(C.Chick) &&
                    (Field(C.Masquerade) || Hand(C.Masquerade) || Hand(C.Burial)) &&
                    (Hand(C.Wolf) || Hand(C.Poly) || Hand(C.Fusion)))
                    return Prefer(hand, min, max, C.Hound);
                if (!Grave(C.Marten) && !Field(C.Marten) && hand.Any(c => c.IsCode(C.Marten)))
                    return Prefer(hand, min, max, C.Marten);
                if (!_usedHound && hand.Any(c => c.IsCode(C.Hound)))
                    return Prefer(hand, min, max, C.Hound);
            }
            return hand.OrderBy(DiscardCost).Take(amount).ToList();
        }

        private IList<ClientCard> SendFromDeck(IList<ClientCard> cards, int min, int max)
        {
            if (!Hand(C.Masquerade) && !Field(C.Masquerade) && !Grave(C.Marten) && Searchable(C.Masquerade))
                return Prefer(cards, min, max, C.Marten, C.Hound, C.Bird);
            if (!_usedHound)
                return Prefer(cards, min, max, C.Hound, C.Marten, C.Bird);
            return Grave(C.Chick) && !Field(C.Chick)
                ? Prefer(cards, min, max, C.Bird, C.Marten, C.Sheep)
                : Prefer(cards, min, max, C.Marten, C.Bird, C.Sheep);
        }

        private IList<ClientCard> LeoSearch(IList<ClientCard> cards, int min, int max)
        {
            if (!_usedHound && !Field(C.Chick) && !Hand(C.Hound) && Bot.HasInDeck(C.Chick) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand) &&
                !Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true) &&
                (Hand(C.Wolf) || Hand(C.Poly) || Hand(C.Fusion)) &&
                (Field(C.Masquerade) || Hand(C.Masquerade) || Hand(C.Burial) || !Bot.HasInDeck(C.Marten)) &&
                cards.Any(c => c.Id == C.Hound))
                return Prefer(cards, min, max, C.Hound);
            if (_usedHound && !Field(C.Chick) && !Hand(C.Chick) && _normal &&
                !Hand(C.Poly) && !Hand(C.Sheep) && cards.Any(c => c.Id == C.Sheep))
                return Prefer(cards, min, max, C.Sheep);
            if (!_usedHound && !Field(C.Chick) && !Hand(C.Marten) && !Grave(C.Marten))
                return Prefer(cards, min, max, C.Marten, C.Hound, C.Chick, C.Sheep);
            if (!Field(C.Chick) && !Hand(C.Chick))
                return Prefer(cards, min, max, C.Chick, C.Sheep, C.Tiger);
            if (!Grave(C.Marten) && !Hand(C.Marten))
                return Prefer(cards, min, max, C.Marten, C.Sheep, C.Tiger);
            return Prefer(cards, min, max, C.Tiger, C.Wolf, C.Sheep);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            var planned = PlannedPick(source, cards, min, max, hint);
            if (planned != null) return planned;
            switch (source)
            {
                case C.GoldLeo:
                    if (hint == HintMsg.Discard) return Discard(cards, min, max, true);
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, C.Sheep, C.Chick, C.Tiger);
                    if (hint == HintMsg.AddToHand) return LeoSearch(cards, min, max);
                    break;
                case C.Tenki:
                    if (!Field(C.GoldLeo) && !Hand(C.GoldLeo))
                        return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Sheep);
                    if (!Field(C.Chick) && !Hand(C.Chick))
                        return Prefer(cards, min, max, C.Chick, C.Sheep, C.Tiger);
                    return Prefer(cards, min, max, !Hand(C.Tiger) ? C.Tiger : C.Sheep, C.Marten, C.Bird);
                case C.Marten:
                    if (hint == HintMsg.ReturnToHand) return Prefer(cards, min, max, C.Tiger, C.Masquerade);
                    return !Field(C.Masquerade) && !Hand(C.Masquerade)
                        ? Prefer(cards, min, max, C.Masquerade, C.Fusion)
                        : Prefer(cards, min, max, C.Fusion, C.Masquerade);
                case C.Masquerade:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Poly);
                    if (hint == HintMsg.Discard) return Discard(cards, min, max, true);
                    if (hint == HintMsg.ToGrave) return SendFromDeck(cards, min, max);
                    break;
                case C.Burial:
                    return SendFromDeck(cards, min, max);
                case C.Hound:
                    if (hint == HintMsg.Remove) return Prefer(cards, min, max, C.Cat, C.Panther, C.Sabre, C.Dancer, C.LeoDancer);
                    if (Field(C.GoldLeo)) return Prefer(cards, min, max, C.Chick, C.Bird, C.Sheep);
                    return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Bird);
                case C.Chick:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Poly);
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, ChickCost(), C.LeoDancer, C.Panther, C.Marten);
                    break;
                case C.Sheep:
                    if (cards.Any(c => c.Location == CardLocation.Deck)) return Prefer(cards, min, max, C.Poly);
                    if (RouteLink().ActivateDescription == Util.GetStringId(C.Sheep, 0))
                        return Prefer(cards, min, max, C.Wolf, C.Tiger, C.Chick, C.GoldLeo);
                    return Prefer(cards, min, max, C.Wolf, C.Tiger, C.GoldLeo, C.Bird, C.Chick);
                case C.Bird:
                    if (hint == HintMsg.ToGrave) return Discard(cards, min, max, true);
                    return Prefer(cards, min, max, C.Chick, C.Sheep, C.GoldLeo, C.Marten);
                case C.Dancer:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Perfume);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, C.Chick, C.GoldLeo, C.Bird, C.Sheep);
                    return Prefer(cards, min, max, C.Tiger);
                case C.Perfume:
                    if (cards.All(c => c.Location == CardLocation.Hand)) return Discard(cards, min, max, false);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(C.Tiger) && !Field(C.Tiger) ? C.Tiger : C.Wolf, C.Wolf, C.Sheep);
                    return Prefer(cards, min, max, C.Chick, C.GoldLeo, C.Sheep, C.Bird);
                case C.Tiger:
                    if (Field(C.Chick)) return Prefer(cards, min, max, C.Sheep, C.GoldLeo, C.Bird, C.Marten);
                    return Prefer(cards, min, max, C.Chick, C.Sheep, C.GoldLeo, C.Bird);
                case C.Granite:
                    return Prefer(cards, min, max, C.Chick, C.Nibiru, C.Marten);
                case C.Poly:
                case C.Fusion:
                case C.Wolf:
                    if (hint == HintMsg.FusionMaterial) return SelectMaterials(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                    {
                        bool opening = source == C.Poly && !_madeLiger && Field(C.Chick) && Field(C.GoldLeo)
                            && Field(C.Masquerade) && !Field(C.Dancer) && Searchable(C.Perfume);
                        var selected = Prefer(cards, min, max, opening ? C.Dancer : C.Liger, C.Liger,
                            ForecastFusion(source), C.LeoDancer, C.Dancer, C.Sabre, C.Panther, C.Cat);
                        if (selected != null) _fusionTarget = selected[0].Id;
                        return selected;
                    }
                    break;
                case C.Liger:
                    return Prefer(cards, min, max, C.Sabre, C.Panther, C.Cat, C.Dancer, C.LeoDancer, C.Liger);
                case C.Sabre:
                    return Prefer(cards, min, max, C.Liger, C.LeoDancer, C.Panther, C.Cat, C.Sabre, C.Dancer);
                case C.Cat:
                    return Prefer(cards, min, max, C.Sheep, C.GoldLeo, C.Marten, C.Bird, C.Chick);
            }
            return null;
        }

        private IList<ClientCard> SelectMaterials(IList<ClientCard> cards, int min, int max)
        {
            // Fusion procedures can ask one card at a time. Never spend the
            // graveyard allowance on the first Liger when the four bodies live.
            int amount = Math.Max(1, min);
            if (amount > max) return null;
            var ordered = cards.Where(c => c.Controller == 0).Distinct().OrderBy(MaterialCost).ToList();
            if (_pieces != null && _accepted != null && _accepted.Pick == _fusionTarget)
            {
                var wanted = _pieces.Where(cards.Contains).Distinct().Take(amount).ToList();
                var deck = _accepted.Materials.FirstOrDefault(b => b.From == CardLocation.Deck);
                if (deck != null && wanted.Count < amount)
                {
                    var offered = ordered.FirstOrDefault(c => c.Location == CardLocation.Deck && c.Id == deck.Id);
                    if (offered != null) wanted.Add(offered);
                }
                if (wanted.Count == amount)
                {
                    _pieces.RemoveAll(wanted.Contains);
                    return wanted;
                }
            }
            int name = _fusionTarget == C.Liger ? C.LeoDancer
                : _fusionTarget == C.LeoDancer ? C.Panther : _fusionTarget == C.Panther ? C.Cat : 0;
            if (name != 0 && amount > 1)
            {
                var required = ordered.FirstOrDefault(c => FusionName(c, name));
                if (required != null)
                {
                    ordered.Remove(required);
                    ordered.Insert(0, required);
                }
            }
            ordered = ordered.Take(amount).ToList();
            return ordered.Count == amount ? ordered : null;
        }

        private int MaterialCost(ClientCard c)
        {
            if (c.Location == CardLocation.MonsterZone)
            {
                if (c.IsCode(C.Liger, C.Sabre, C.LeoDancer)) return 200;
                if (c.IsCode(C.Chick)) return 0;
                if (c.IsCode(C.GoldLeo)) return 1;
                if (c.IsCode(C.Sheep)) return 2;
                if (c.IsCode(C.Dancer)) return 3;
                return 4;
            }
            if (c.Location == CardLocation.Extra && (c.IsCode(C.LeoDancer) && _fusionTarget == C.Liger
                || c.IsCode(C.Panther) && _fusionTarget == C.LeoDancer || c.IsCode(C.Cat) && _fusionTarget == C.Panther))
                return 5;
            if (c.Location == CardLocation.Deck && c.IsCode(C.Hound) && !_usedHound) return 6;
            if (c.Location == CardLocation.Hand && !c.IsCode(C.Tiger, C.Wolf))
            {
                if (c.IsCode(C.Hound) && !_usedHound || c.IsCode(C.Marten) && !Grave(C.Marten)) return 7;
                if (c.IsCode(C.GoldLeo) && Field(C.Liger)) return 50;
                return 8;
            }
            if (c.Location == CardLocation.Grave)
            {
                if (c.IsCode(C.LeoDancer) && _fusionTarget == C.Liger) return 10;
                if (c.IsCode(C.Chick)) return 11;
                if (c.IsCode(C.Hound)) return 100;
                if (c.IsCode(C.Dancer)) return 60;
                return 12;
            }
            return 70;
        }

        public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
        {
            // Granite is the only Xyz in this list. Its detach sends Chick
            // back to the graveyard for the second Polymerization.
            return Duel.CurrentChain.Count == 0 ? Prefer(cards, min, max, C.Marten, C.Chick) : null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(C.Masquerade) && desc == Util.GetStringId(C.Masquerade, 2))
                    return Bot.Hand.Any(c => DiscardCost(c) < 80);
                if (link.IsActivateCode(C.Dancer) && desc == Util.GetStringId(C.Dancer, 3))
                    return _accepted != null && _accepted.Id == C.Dancer && _accepted.Pay != 0
                        ? Hand(_accepted.Pay) : Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Sheep, C.Bird));
                if (link.IsActivateCode(C.Tenki) && desc == Util.GetStringId(C.Tenki, 0))
                    return DefaultCheckWhetherBotCanSearch();
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    safe &= ~(1 << column);
                int mask = safe & (cardId == C.Tiger || cardId == C.Wolf
                    ? Zones.z0 | Zones.z4 : Zones.z1 | Zones.z2 | Zones.z3);
                if (mask != 0) return mask;
                if (safe != 0) return safe;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == C.Nibiru + 1 || cardId == C.Chick || cardId == C.GoldLeo || cardId == C.Sheep)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
