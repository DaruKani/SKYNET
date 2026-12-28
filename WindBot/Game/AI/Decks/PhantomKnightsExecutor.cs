using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The opening determines Cherubini's cost and which pair makes Scythe.
    // Re-evaluate the next transition from live material and chain observations.
    [Deck("PhantomKnights", "AI_PhantomKnights")]
    public class PhantomKnightsExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Eldam = 54143349; // Radiant Typhoon Eldam
            public const int Swen = 80538047; // Radiant Typhoon Swen
            public const int Decayed = 46072770; // The Phantom Knights of Decayed Cloak
            public const int Soleret = 83566725; // The Phantom Knights of Doomed Soleret
            public const int Scales = 25538345; // The Phantom Knights of Torn Scales
            public const int Boots = 36426778; // The Phantom Knights of Silent Boots
            public const int Ancient = 90432163; // The Phantom Knights of Ancient Cloak
            public const int Greaves = 88544390; // The Phantom Knights of Stained Greaves
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Reinforcement = 32807846; // Reinforcement of the Army
            public const int Foolish = 81439173; // Foolish Burial
            public const int RankUp = 62104532; // The Phantom Knights' Rank-Up-Magic Requiem
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Typhoon = 5318639; // Mystical Space Typhoon
            public const int Raigeki = 12580477; // Raigeki
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Fog = 25542642; // Phantom Knights' Fog Blade
            public const int Veil = 85257384; // The Phantom Knights of Umbrage Veil
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Cherubini = 58699500; // Cherubini, Ebon Angel of the Burning Abyss
            public const int Bardiche = 26692769; // The Phantom Knights of Rusty Bardiche
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight
            public const int Scythe = 78449284; // The Phantom Knights of Malevolent Scythe
            public const int Shaman = 16237004; // Shamanite Shamanknight
            public const int BreakSword = 62709239; // The Phantom Knights of Break Sword
            public const int Rebellion = 16195942; // Dark Rebellion Xyz Dragon
            public const int Requiem = 1621413; // Dark Requiem Xyz Dragon
            public const int FourDragons = 90091224; // Dark Rebellion Xyz Dragon, Four Heavenly Dragons (Overframe 90091225)
            public const int Karmael = 77675029; // Exosister Karmael
            public const int Ophion = 91279700; // Evilswarm Ophion

            // Other card references
            public const int Winda = 94977269; // El Shaddoll Winda
            public const int Necrovalley = 47355498; // Necrovalley
        }

        private static readonly int[] Knights = { CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Boots, CardId.Ancient, CardId.Greaves };
        private static readonly int[] Revival = { CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Ancient, CardId.Greaves, CardId.Boots };
        private static readonly int[] SpentBodies = { CardId.Shaman, CardId.BreakSword, CardId.Scythe, CardId.Greaves, CardId.Soleret, CardId.Boots, CardId.Ancient, CardId.Decayed, CardId.Scales };
        private readonly HashSet<int> _graveUses = new HashSet<int>();
        private bool _veilActivated;
        private bool _scalesDiscard;
        private bool _cherubiniUsed;
        private bool _scytheUsed;
        private bool _madeRequiem;
        private bool _fourSelectedOwn;
        private ClientCard _rankAsLevel;
        private int _summon;

        private static readonly int[] MainList =
        {
            CardId.Eldam, CardId.Eldam, CardId.Eldam, CardId.Swen, CardId.Decayed, CardId.Decayed, CardId.Decayed, CardId.Soleret, CardId.Soleret, CardId.Soleret,
            CardId.Scales, CardId.Scales, CardId.Scales, CardId.Boots, CardId.Boots, CardId.Ancient, CardId.Ancient, CardId.Greaves, CardId.Greaves,
            CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.MaxxC, CardId.MaxxC,
            CardId.Reinforcement, CardId.Reinforcement, CardId.Foolish, CardId.RankUp, CardId.CalledByTheGrave, CardId.CalledByTheGrave, CardId.Typhoon, CardId.Raigeki,
            CardId.HarpiesFeatherDuster, CardId.Fog, CardId.Fog, CardId.Fog, CardId.Veil, CardId.Veil, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence
        };
        private static readonly int[] ExtraList =
        {
            CardId.Cherubini, CardId.Cherubini, CardId.Bardiche, CardId.Masquerena, CardId.LittleKnight, CardId.Scythe, CardId.Scythe, CardId.Shaman,
            CardId.BreakSword, CardId.BreakSword, CardId.Rebellion, CardId.Requiem, CardId.FourDragons, CardId.Karmael, CardId.Ophion
        };
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private const int BudgetMilliseconds = 210;
        private readonly CancellationTokenSource _disconnect = new CancellationTokenSource();
        private readonly HashSet<int> _used = new HashSet<int>();
        private MainPhase _window;
        private ClientCard _source;
        private Forecast _decision;
        private Step _committed;
        private bool _stock, _normal, _darkOnly;
        private int _lastTurn, _specials;

        private bool ValidateList()
        {
            if (!Bot.DeckTrackingActive || Bot.Hand.Count + Bot.Deck.Count != MainList.Length ||
                ExtraList.Length != Bot.ExtraDeck.Count || ExtraList.Distinct().Any(id =>
                Bot.ExtraDeck.Count(c => c.IsCode(id)) != ExtraList.Count(x => x == id)))
                return false;
            return MainList.Distinct().All(id => Bot.GetCardCountInDeck(id) + Bot.Hand.Count(c => c.Id == id)
                == MainList.Count(x => x == id));
        }

        private struct Body
        {
            public int Id, Level, Rank, Attack, Links;
            public bool Live, Dark, Redirect, Spent, NoXyz;
            // Each overlay stack is immutable. Payments replace the array on
            // this copy only. Fog Blade must leave the banished pool to attach.
            public int[] Overlay;
        }

        private static int Power(int id)
        {
            switch (id)
            {
                case CardId.Decayed: return 1000;
                case CardId.Soleret: return 400;
                case CardId.Scales: return 600;
                case CardId.Boots: return 200;
                case CardId.Ancient: return 800;
                case CardId.Greaves: return 1200;
                case CardId.Eldam: return 1300;
                case CardId.Swen: return 1600;
                case CardId.Cherubini: return 500;
                case CardId.Bardiche: return 2100;
                case CardId.Masquerena: return 800;
                case CardId.Scythe: return 1900;
                case CardId.Shaman: return 1700;
                case CardId.Rebellion:
                case CardId.FourDragons: return 2500;
                case CardId.Requiem: return 3000;
                case CardId.BreakSword: return 2000;
                default: return 0;
            }
        }

        private static bool Member(int id)
        {
            return Knights.Contains(id) || id == CardId.Veil || id == CardId.Bardiche || id == CardId.Scythe || id == CardId.BreakSword || id == CardId.FourDragons;
        }

        private static bool Link(int id)
        {
            return id == CardId.Cherubini || id == CardId.Bardiche || id == CardId.LittleKnight || id == CardId.Masquerena;
        }

        private static int PreferredZone(int id, int available, int arrows, bool shamanPresent)
        {
            int main = available & Zones.MainMonsterZones;
            int choices = main;
            if (id == CardId.Cherubini || id == CardId.Bardiche)
                choices = available & Zones.ExtraMonsterZones;
            else if (arrows != 0 && (id == CardId.BreakSword || id == CardId.Shaman || id == CardId.Masquerena))
                choices &= arrows;
            else if (id == CardId.Scythe) choices &= Zones.z0;
            else if (id == CardId.Rebellion || id == CardId.Requiem || id == CardId.Shaman) choices &= Zones.z1;
            else if (id == CardId.Ancient && shamanPresent) choices &= Zones.z2;
            else if (id == CardId.Greaves && shamanPresent) choices &= Zones.z3;
            else if (arrows != 0 && id != CardId.Soleret) choices &= ~arrows;
            if (choices == 0) choices = main != 0 ? main : available;
            foreach (int i in new[] { 5, 6, 0, 1, 2, 3, 4 })
                if ((choices & (1 << i)) != 0) return i;
            return -1;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, Removed, Back;
            public HashSet<int> Used;
            public Body[] Board = new Body[7];
            public bool Normal, Search, Banish, Redirect, DarkOnly, Wind, UnderPressure, Valley, Recruit;
            public int Free, Blocked, Special, Remaining, Threats, Tax, DeckTax, HandTax, GraveTax, Paid, Exposed;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Removed = new List<int>(Removed);
                copy.Back = new List<int>(Back);
                copy.Board = (Body[])Board.Clone();
                copy.Used = new HashSet<int>(Used);
                return copy;
            }

            public int Slot(int id, int skip = -1)
            {
                for (int i = 0; i < Board.Length; i++)
                    if (i != skip && Board[i].Id == id)
                        return i;
                return -1;
            }

            public bool Has(int id) { return Slot(id) >= 0; }
            public bool Active(int id) { return Board.Any(c => c.Id == id && c.Live); }
            public bool Access(int id) { return Hand.Contains(id) || Back.Contains(id); }
            public bool Gone(int id) { return Grave.Contains(id) || Removed.Contains(id); }
            public bool Open(int id) { return !Used.Contains(id); }

            public bool Add(int id)
            {
                if (!Search || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Send(int id) { (Redirect ? Removed : Grave).Add(id); }

            public bool Mill(int id)
            {
                if (!Deck.Remove(id)) return false;
                Send(id);
                return true;
            }

            public bool Set(int id)
            {
                if (Back.Count >= 5 || !Deck.Remove(id)) return false;
                Back.Add(id);
                return true;
            }

            public void Pay(int slot, bool attach = false)
            {
                Body body = Board[slot];
                Board[slot] = default(Body);
                if (slot < 5) ++Free;
                if (!attach)
                {
                    if (body.Redirect) Removed.Add(body.Id);
                    else Send(body.Id);
                }
                if (body.Overlay != null)
                    foreach (int id in body.Overlay) Send(id);
            }

            public int Place(int id, CardLocation from, int level = 3, bool normal = false)
            {
                bool dark = id != CardId.Eldam && id != CardId.Swen;
                if (!normal && (Remaining <= 0 || !dark && DarkOnly)) return -1;
                int available = 0;
                for (int i = 0; i < Board.Length; ++i)
                    if (Board[i].Id == 0 && (Blocked & (1 << i)) == 0) available |= 1 << i;
                if (Link(id) && from == CardLocation.Extra)
                {
                    int linked = Board.Aggregate(0, (m, b) => m | b.Links) & Zones.MainMonsterZones;
                    available &= (Board[5].Id == 0 && Board[6].Id == 0 ? Zones.ExtraMonsterZones : 0) | linked;
                }
                else available &= Zones.MainMonsterZones;
                int arrows = Has(CardId.Bardiche) ? Board[Slot(CardId.Bardiche)].Links : 0;
                int slot = PreferredZone(id, available, arrows, Has(CardId.Shaman));
                if (slot < 0) return -1;
                bool extra = ExtraList.Contains(id);
                Board[slot] = new Body
                {
                    Id = id, Dark = dark, Live = true, Level = extra ? 0 : level, Attack = Power(id),
                    Rank = !extra || Link(id) ? 0 : id == CardId.Requiem ? 5 : id == CardId.Rebellion || id == CardId.FourDragons ? 4 : 3,
                    Links = !Link(id) ? 0 : slot == 5 ? Zones.z0 | Zones.z2 : slot == 6 ? Zones.z2 | Zones.z4 : 0,
                    Spent = id == CardId.Veil, Overlay = new int[0]
                };
                if (slot < 5) --Free;
                if (from == CardLocation.Hand) Paid += HandTax;
                if (!normal)
                {
                    --Remaining;
                    ++Special;
                    Paid += Tax + (from == CardLocation.Deck || from == CardLocation.Extra ? DeckTax :
                        from == CardLocation.Grave || from == CardLocation.Removed ? GraveTax : 0);
                    if (Special >= 5 && !Active(CardId.Requiem)) ++Exposed;
                }
                return slot;
            }
        }

        private Position Capture()
        {
            bool winda = Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c => c.Id == CardId.Winda && !c.IsDisabled());
            var p = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Deck = MainList.Distinct().SelectMany(id => Enumerable.Repeat(id, Math.Max(0,
                    Math.Min(3, Bot.GetCardCountInDeck(id))))).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.IsCode(CardId.FourDragons) ? CardId.FourDragons : c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Back = Bot.SpellZone.Take(5).Where(c => c != null).Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Used = new HashSet<int>(_used), Normal = !_normal,
                Wind = Enemy.GetSpellCount() == 0 || Grave(CardId.Typhoon),
                Free = Bot.MonsterZone.Take(5).Count(c => c == null),
                Blocked = (Enemy.MonsterZone[6] != null ? Zones.z5 : 0) | (Enemy.MonsterZone[5] != null ? Zones.z6 : 0),
                DarkOnly = _darkOnly, Search = DefaultCheckWhetherBotCanSearch(),
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                Valley = Bot.HasInSpellZone(CardId.Necrovalley, true, true) || Enemy.HasInSpellZone(CardId.Necrovalley, true, true),
                Recruit = !Bot.HasInSpellZone(_CardId.DeckLockdown, true, true) && !Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                Banish = !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                    !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                Threats = Enemy.GetFieldCount(), Special = _specials,
                Remaining = winda ? Math.Max(0, 1 - _specials) : 26,
                Tax = enemyResolvedEffectIdList.Contains(CardId.MaxxC) ? 1 : 0,
                DeckTax = enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyFuwalos),
                HandTax = enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyPurulia),
                GraveTax = enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyNyalus)
            };
            p.Banish &= !p.Valley;
            p.UnderPressure = p.Tax + p.DeckTax + p.GraveTax + p.HandTax != 0;
            for (int i = 0; i < Bot.MonsterZone.Length; ++i)
            {
                ClientCard c = Bot.MonsterZone[i];
                if (c == null) continue;
                if (!c.IsFaceup())
                {
                    p.Blocked |= 1 << i;
                    continue;
                }
                p.Board[i] = new Body
                {
                    Id = c.IsCode(CardId.FourDragons) ? CardId.FourDragons : c.Id, Rank = c.Rank,
                    Level = c == _rankAsLevel ? c.Rank : c.HasType(CardType.Xyz | CardType.Link) ? 0 : c.Level,
                    Attack = Math.Max(0, c.Attack), Live = !c.IsDisabled(), Dark = c.HasAttribute(CardAttribute.Dark),
                    Links = c.GetLinkedZones() & Zones.MainMonsterZones, Spent = c.Attacked || !c.IsAttack(),
                    Overlay = c.Overlays.ToArray(), NoXyz = c.IsMonsterNotBeXyzMaterial()
                };
            }
            if (_cherubiniUsed) p.Used.Add(CardId.Cherubini);
            if (_scytheUsed) p.Used.Add(CardId.Scythe);
            if (_veilActivated) p.Used.Add(CardId.Veil);
            if (_scalesDiscard) p.Used.Add(CardId.Scales);
            foreach (int id in _graveUses) p.Used.Add(-id);
            return p;
        }

        // Positive keys track field effects, negative keys track grave effects.
        // Hand summons and on-summon effects have independent limits.
        private const int HandUse = 100000000;
        private const int Trigger = 200000000;
        private const int Width = 8, MaxNodes = 1800, MaxDepth = 23;

        private struct Step
        {
            public ExecutorType Type;
            public CardLocation Zone;
            public int Id, A, B;

            public Step(int id, CardLocation zone, int a = 0, int b = 0, ExecutorType type = ExecutorType.Activate)
            {
                Id = id;
                Zone = zone;
                A = a;
                B = b;
                Type = type;
            }
        }

        private sealed class Forecast
        {
            public int Roots, Nodes, Depth, Score;
            public bool TimedOut, Stop;
            public Step Choice;
            public int Description;
        }

        private sealed class Path
        {
            public Position State;
            public Step First;
            public int Value, Bias;
        }

        private static int Available(Position p, params int[] ids)
        {
            return ids.FirstOrDefault(id => p.Deck.Contains(id));
        }

        private static int[] Levels(Position p, int level, bool dark = true)
        {
            return Enumerable.Range(0, 7).Where(i => p.Board[i].Level == level && p.Board[i].Rank == 0
                && (!dark || p.Board[i].Dark) && !p.Board[i].NoXyz).ToArray();
        }

        private static bool CanBanish(Position p, int id)
        {
            return p.Banish && p.Grave.Contains(id) && p.Open(-id);
        }

        private static bool CanRevive(Position p, int id)
        {
            return p.Free > 0 && p.Grave.Contains(id) && p.Open(-id) && p.Remaining > 0 && !p.Valley;
        }

        private static int DiscardValue(Position p, int id)
        {
            if (id == CardId.Fog && p.Banish && p.Open(-id)) return 0;
            if (p.Hand.Count(c => c == id) > 1) return 1;
            if (id == CardId.Greaves || id == CardId.Ancient) return 2;
            if (id == CardId.Fog || id == CardId.Boots || id == CardId.Veil || id == CardId.Decayed || id == CardId.RankUp) return 6;
            if (id == CardId.CalledByTheGrave || id == CardId.AshBlossomJoyousSpring || id == CardId.InfiniteImpermanence) return 5;
            return 3;
        }

        private static IEnumerable<Step> Moves(Position p)
        {
            int[] three = Levels(p, 3), four = Levels(p, 4);
            bool cherub = p.Has(CardId.Cherubini);
            bool scythe = p.Has(CardId.Scythe);
            bool bard = p.Has(CardId.Bardiche);
            bool shaman = p.Has(CardId.Shaman);
            bool rank = p.Access(CardId.RankUp);
            bool typhoon = p.Grave.Contains(CardId.Eldam) && p.Grave.Contains(CardId.Swen);
            bool room = p.Back.Count < 5;
            bool empty = p.Board.All(b => b.Id == 0) && (p.Blocked & Zones.MainMonsterZones) == 0;
            if (p.Has(CardId.Requiem)) yield break;
            if (rank && p.Has(CardId.Rebellion) && p.Open(CardId.RankUp) && p.Extra.Contains(CardId.Requiem))
            {
                int target = (shaman ? new[] { CardId.Greaves, CardId.Soleret, CardId.Decayed } : Revival.OrderByDescending(c => c == CardId.Soleret).ToArray())
                    .FirstOrDefault(c => (p.Grave.Contains(c) && !p.Valley) || p.Removed.Contains(c));
                if (target != 0 && p.Free > 0 && p.Remaining >= 2)
                {
                    if (p.Back.Contains(CardId.RankUp)) yield return new Step(CardId.RankUp, CardLocation.SpellZone, target);
                    if (room && p.Hand.Contains(CardId.RankUp)) yield return new Step(CardId.RankUp, CardLocation.Hand, target);
                }
            }

            if (cherub && p.Open(CardId.Cherubini) && !p.Redirect)
            {
                int mill = p.Grave.Contains(CardId.Scales) ? Available(p, CardId.Greaves, CardId.Ancient, CardId.Boots)
                    : p.Grave.Contains(CardId.Boots) ? Available(p, CardId.Scales, CardId.Ancient, CardId.Greaves)
                    : Available(p, CardId.Ancient, CardId.Boots, CardId.Scales);
                if (mill != 0) yield return new Step(CardId.Cherubini, CardLocation.MonsterZone, mill);
            }
            if (p.Active(CardId.Scythe) && p.Open(CardId.Scythe) && p.Free > 0 && p.Recruit)
            {
                int[] stack = p.Board[p.Slot(CardId.Scythe)].Overlay;
                int detach = new[] { CardId.Boots, CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Veil, CardId.Ancient, CardId.Greaves }
                    .FirstOrDefault(id => stack.Contains(id));
                int target = typhoon || (!p.Open(CardId.Veil) && p.Grave.Contains(CardId.Soleret))
                    ? Available(p, CardId.Scales, CardId.Soleret, CardId.Decayed)
                    : p.Open(CardId.Veil) ? Available(p, CardId.Soleret, CardId.Decayed, CardId.Scales)
                    : Available(p, CardId.Decayed, CardId.Soleret, CardId.Scales);
                if (detach != 0 && target != 0)
                    yield return new Step(CardId.Scythe, CardLocation.MonsterZone, detach, target);
            }
            if (p.Active(CardId.Shaman) && p.Open(CardId.Shaman) && p.Free > 0)
            {
                int[] stack = p.Board[p.Slot(CardId.Shaman)].Overlay;
                if (stack.Length == 3)
                {
                    int target = new[] { CardId.Ancient, CardId.Boots, CardId.Scales, CardId.Decayed, CardId.Greaves, CardId.Soleret }
                        .FirstOrDefault(id => p.Removed.Contains(id) || (!p.Valley && (p.Grave.Contains(id) || stack.Contains(id))));
                    if (target != 0) yield return new Step(CardId.Shaman, CardLocation.MonsterZone, target);
                }
            }
            if (p.Active(CardId.Bardiche) && p.Open(CardId.Bardiche) && room && !p.Redirect)
            {
                int mill = typhoon ? Available(p, CardId.Greaves, CardId.Scales, CardId.Decayed)
                    : !scythe ? Available(p, CardId.Soleret, CardId.Scales, CardId.Boots)
                    : p.Grave.Contains(CardId.Scales) && p.Open(-CardId.Scales) && p.Grave.Contains(CardId.Decayed)
                    ? Available(p, CardId.Scales, CardId.Decayed, CardId.Boots)
                    : Available(p, CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Boots);
                int set = Available(p, CardId.Fog, CardId.Veil, CardId.RankUp);
                if (mill != 0 && set != 0) yield return new Step(CardId.Bardiche, CardLocation.MonsterZone, mill, set);
            }
            if (p.Active(CardId.Scales) && p.Open(CardId.Scales) && p.Hand.Count > 0 && !p.Redirect)
            {
                foreach (int discard in p.Hand.Distinct().OrderBy(id => DiscardValue(p, id)).Take(2))
                {
                    int mill = typhoon ? Available(p, CardId.Soleret, CardId.Decayed, CardId.Ancient)
                        : !p.Open(-CardId.Ancient) || p.Grave.Contains(CardId.Ancient) || discard == CardId.Ancient
                        ? Available(p, CardId.Decayed, CardId.Soleret, CardId.Fog)
                        : Available(p, CardId.Ancient, CardId.Decayed, CardId.Boots);
                    if (mill != 0) yield return new Step(CardId.Scales, CardLocation.MonsterZone, discard, mill);
                }
            }

            if (p.Search && CanBanish(p, CardId.Boots))
            {
                int trap = !p.Open(CardId.Scales) && p.Open(CardId.Veil) && !p.Access(CardId.Veil)
                    ? Available(p, CardId.Veil, CardId.Fog, CardId.RankUp) : Available(p, CardId.Fog, CardId.RankUp, CardId.Veil);
                if (trap != 0) yield return new Step(CardId.Boots, CardLocation.Grave, trap);
            }
            if (p.Search && CanBanish(p, CardId.Ancient))
            {
                int target = cherub && p.Has(CardId.Scales) ? Available(p, CardId.Greaves, CardId.Decayed, CardId.Soleret)
                    : three.Length > 0 && !p.Access(CardId.Boots) && !p.Has(CardId.Boots) ? Available(p, CardId.Boots, CardId.Decayed)
                    : Available(p, CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Boots);
                if (target != 0) yield return new Step(CardId.Ancient, CardLocation.Grave, target);
            }
            if (CanBanish(p, CardId.Fog) && !p.Valley && p.Free > 0 && three.Length <= 1
                && (!shaman || (bard && !scythe)) && (!cherub || p.Has(CardId.Scales)))
            {
                int target = (shaman ? new[] { CardId.Scales, CardId.Decayed, CardId.Soleret }
                    : scythe ? new[] { CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient, CardId.Boots }
                    : Revival).FirstOrDefault(id => p.Grave.Contains(id));
                if (target != 0) yield return new Step(CardId.Fog, CardLocation.Grave, target);
            }
            if (CanBanish(p, CardId.Greaves) && p.Free > 0 && (p.Hand.Contains(CardId.Soleret) || three.Length == 1))
            {
                int target = new[] { CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient, CardId.Boots }.FirstOrDefault(id => p.Hand.Contains(id));
                if (target != 0) yield return new Step(CardId.Greaves, CardLocation.Grave, target);
            }
            if (CanBanish(p, CardId.Decayed) && scythe && bard && three.Length == 1 && CanRevive(p, CardId.Scales))
                yield return new Step(CardId.Decayed, CardLocation.Grave, CardId.Scythe);
            if (CanBanish(p, CardId.Soleret) && three.Length > 0 && four.Length < 2 && three.Length + four.Length >= 2
                && (!cherub || !shaman) && (bard || scythe || shaman || rank))
                yield return new Step(CardId.Soleret, CardLocation.Grave, three[0], four.Length == 0 ? three[1] : -1);

            if (p.Free > 0 && three.Length < 2 && !p.Has(CardId.Rebellion))
            {
                if (empty && p.Hand.Contains(CardId.Soleret) && p.Open(HandUse + CardId.Soleret))
                    yield return new Step(CardId.Soleret, CardLocation.Hand, type: ExecutorType.SpSummon);
                if (p.Wind && !p.DarkOnly)
                {
                    foreach (int id in new[] { CardId.Eldam, CardId.Swen })
                        if (p.Hand.Contains(id) && p.Open(HandUse + id) && (!cherub && !scythe || p.Has(CardId.Eldam)))
                            yield return new Step(id, CardLocation.Hand, type: ExecutorType.SpSummon);
                }
                if (p.Hand.Contains(CardId.Boots) && p.Open(HandUse + CardId.Boots) && three.Length == 1 && p.Board.Any(b => Member(b.Id)))
                    yield return new Step(CardId.Boots, CardLocation.Hand, type: ExecutorType.SpSummon);
                if (three.Length == 1 && p.Open(CardId.Veil) && !(cherub && shaman))
                {
                    if (p.Back.Contains(CardId.Veil) && (p.Board.Any(b => Member(b.Id)) || p.Grave.Any(Member)))
                        yield return new Step(CardId.Veil, CardLocation.SpellZone);
                    else if (p.Hand.Contains(CardId.Veil) && room)
                        yield return new Step(CardId.Veil, CardLocation.Hand, type: ExecutorType.SpellSet);
                }
                if (p.Normal)
                    foreach (int id in Knights)
                        if (p.Hand.Contains(id))
                            yield return new Step(id, CardLocation.Hand, type: ExecutorType.Summon);
                if (p.Hand.Contains(CardId.Decayed) && p.Open(HandUse + CardId.Decayed))
                {
                    int reveal = new[] { CardId.Boots, CardId.Soleret, CardId.Ancient, CardId.Veil, CardId.Greaves, CardId.Scales, CardId.RankUp, CardId.Decayed }
                        .FirstOrDefault(id => p.Hand.Count(c => c == id) > (id == CardId.Decayed ? 1 : 0));
                    if (reveal != 0) yield return new Step(CardId.Decayed, CardLocation.Hand, reveal);
                }
            }
            if (room && three.Length < 2 && !p.Has(CardId.Rebellion))
            {
                if (p.Hand.Contains(CardId.Reinforcement) && p.Search)
                {
                    int id = three.Length == 1 && !p.Hand.Contains(CardId.Boots) ? Available(p, CardId.Boots, CardId.Decayed)
                        : cherub || p.Hand.Contains(CardId.Soleret) ? Available(p, CardId.Decayed, CardId.Scales) : Available(p, CardId.Soleret, CardId.Decayed);
                    if (id != 0) yield return new Step(CardId.Reinforcement, CardLocation.Hand, id);
                }
                if (p.Hand.Contains(CardId.Foolish) && !p.Redirect)
                {
                    int id = p.Grave.Contains(CardId.Boots) || p.Grave.Contains(CardId.Ancient)
                        ? Available(p, CardId.Scales, CardId.Greaves) : Available(p, CardId.Ancient, CardId.Boots);
                    if (id != 0) yield return new Step(CardId.Foolish, CardLocation.Hand, id);
                }
            }
            foreach (Step extra in ExtraMoves(p, three, four))
                yield return extra;
        }

        private static IEnumerable<Step> ExtraMoves(Position p, int[] three, int[] four)
        {
            if (p.Remaining == 0) yield break;
            bool cherub = p.Has(CardId.Cherubini);
            bool bard = p.Has(CardId.Bardiche);
            bool scythe = p.Has(CardId.Scythe);
            bool shaman = p.Has(CardId.Shaman);
            int[] all = Levels(p, 3, false);
            if (all.Length >= 2 && !cherub && !bard && !scythe && p.Open(CardId.Cherubini) && (p.Search || three.Length < 2))
                yield return PairStep(CardId.Cherubini, all[0], all[1]);
            if (three.Length >= 2 && !scythe && !shaman && p.Open(CardId.Scythe))
                yield return PairStep(CardId.Scythe, three[0], three[1]);
            if (three.Length >= 2 && !shaman && (p.Removed.Contains(CardId.Fog) || bard && p.Back.Contains(CardId.Fog)))
                yield return PairStep(CardId.Shaman, three[0], three[1]);
            if (cherub && !bard)
            {
                if (shaman) yield return PairStep(CardId.Bardiche, p.Slot(CardId.Cherubini), p.Slot(CardId.Shaman));
                else if (scythe && (p.Access(CardId.RankUp) && three.Length >= 2
                    || three.Length == 0 && (!p.Open(CardId.Scythe) || !p.Active(CardId.Scythe))))
                    yield return PairStep(CardId.Bardiche, p.Slot(CardId.Cherubini), p.Slot(CardId.Scythe));
                else if (!scythe && three.Length == 1 && !p.Hand.Contains(CardId.Decayed))
                    yield return PairStep(CardId.Bardiche, p.Slot(CardId.Cherubini), three[0]);
            }
            if (four.Length >= 2 && !p.Has(CardId.Rebellion) && (scythe || p.Access(CardId.RankUp)))
                yield return PairStep(CardId.Rebellion, four[0], four[1]);
        }

        private static Step PairStep(int id, int a, int b)
        {
            return new Step(id, CardLocation.Extra, a, b, ExecutorType.SpSummon);
        }

        // Optional summons are projected only on the triggering transition.
        // Each live trigger is still answered by the tactical handlers.
        private static bool Summon(Position p, int id, CardLocation from, bool normal = false)
        {
            int slot = p.Place(id, from, normal: normal);
            if (slot < 0) return false;
            if (from == CardLocation.Grave) p.Board[slot].Redirect = true;
            if (p.Used.Add(Trigger + id))
            {
                if (id == CardId.Decayed)
                {
                    int target = p.Has(CardId.Scythe) && p.Grave.Contains(CardId.Greaves) ? Available(p, CardId.Soleret, CardId.Boots)
                        : p.Hand.Contains(CardId.Boots) ? Available(p, CardId.Greaves, CardId.Soleret) : Available(p, CardId.Boots, CardId.Greaves);
                    p.Add(target);
                }
                if (id == CardId.Soleret)
                    p.Set(!p.Open(CardId.Veil) || p.Access(CardId.Veil) ? Available(p, CardId.RankUp, CardId.Veil) : Available(p, CardId.Veil, CardId.RankUp));
                if (id == CardId.Eldam) p.Add(p.Hand.Contains(CardId.Swen) ? CardId.Typhoon : Available(p, CardId.Swen, CardId.Typhoon));
                if (id == CardId.Swen) p.Add(CardId.Typhoon);
            }
            return true;
        }

        private static void AttachFog(Position p)
        {
            if (p.Active(CardId.Shaman) && p.Removed.Contains(CardId.Fog) && p.Used.Add(Trigger + CardId.Shaman))
            {
                int slot = p.Slot(CardId.Shaman);
                p.Removed.Remove(CardId.Fog);
                p.Board[slot].Overlay = p.Board[slot].Overlay.Concat(new[] { CardId.Fog }).ToArray();
            }
        }

        private static bool Apply(Position p, Step s)
        {
            int id = s.Id;
            if (s.Zone == CardLocation.Extra)
            {
                if (!p.Extra.Remove(id)) return false;
                int[] stack = { p.Board[s.A].Id, p.Board[s.B].Id };
                p.Pay(s.A, !Link(id));
                p.Pay(s.B, !Link(id));
                int slot = p.Place(id, CardLocation.Extra);
                if (slot < 0) return false;
                if (!Link(id)) p.Board[slot].Overlay = stack;
                if (id == CardId.Rebellion && p.Active(CardId.Scythe) && !p.Access(CardId.RankUp)) p.Add(CardId.RankUp);
                if (id == CardId.Shaman)
                {
                    if (p.Active(CardId.Bardiche) && !p.Has(CardId.Scythe) && !p.Grave.Contains(CardId.Fog)
                        && p.Grave.Contains(CardId.Scales) && (p.Board[p.Slot(CardId.Bardiche)].Links & (1 << slot)) != 0
                        && p.Open(Trigger + CardId.Bardiche) && p.Back.Remove(CardId.Fog))
                    {
                        p.Used.Add(Trigger + CardId.Bardiche);
                        p.Send(CardId.Fog);
                    }
                    AttachFog(p);
                }
                return true;
            }
            if (s.Zone == CardLocation.MonsterZone)
            {
                p.Used.Add(id);
                int slot = p.Slot(id);
                if (id == CardId.Cherubini) return p.Mill(s.A);
                if (id == CardId.Bardiche) return p.Mill(s.A) && p.Set(s.B);
                if (id == CardId.Scales)
                {
                    if (!p.Hand.Remove(s.A)) return false;
                    p.Send(s.A);
                    return p.Mill(s.B);
                }
                if (id == CardId.Scythe)
                {
                    var stack = p.Board[slot].Overlay.ToList();
                    if (!stack.Remove(s.A)) return false;
                    p.Board[slot].Overlay = stack.ToArray();
                    p.Send(s.A);
                    return p.Deck.Remove(s.B) && Summon(p, s.B, CardLocation.Deck);
                }
                if (id != CardId.Shaman) return false;
                foreach (int material in p.Board[slot].Overlay) p.Send(material);
                p.Board[slot].Overlay = new int[0];
                bool fromRemoved = p.Removed.Remove(s.A);
                if (!fromRemoved && !p.Grave.Remove(s.A)) return false;
                if (!Summon(p, s.A, fromRemoved ? CardLocation.Removed : CardLocation.Grave)) return false;
                p.Board[p.Slot(s.A)].Redirect = false;
                if (p.Open(HandUse + CardId.Greaves) && p.Free > 0 && p.Remaining > 0 && p.Hand.Remove(CardId.Greaves))
                {
                    p.Used.Add(HandUse + CardId.Greaves);
                    return Summon(p, CardId.Greaves, CardLocation.Hand);
                }
                return true;
            }
            if (s.Zone == CardLocation.Grave)
            {
                if (!p.Grave.Remove(id)) return false;
                p.Removed.Add(id);
                p.Used.Add(-id);
                if (id == CardId.Ancient || id == CardId.Boots)
                {
                    if (!p.Add(s.A)) return false;
                }
                if (id == CardId.Soleret)
                {
                    ++p.Board[s.A].Level;
                    if (s.B >= 0) ++p.Board[s.B].Level;
                }
                if (id == CardId.Greaves && (!p.Hand.Remove(s.A) || !Summon(p, s.A, CardLocation.Hand))) return false;
                if (id == CardId.Fog)
                {
                    if (!p.Grave.Remove(s.A) || !Summon(p, s.A, CardLocation.Grave)) return false;
                    AttachFog(p);
                }
                if (CanRevive(p, CardId.Scales) && (!p.Has(CardId.Shaman) || p.Has(CardId.Bardiche)))
                {
                    p.Grave.Remove(CardId.Scales);
                    p.Used.Add(-CardId.Scales);
                    return Summon(p, CardId.Scales, CardLocation.Grave);
                }
                return true;
            }
            if (!(s.Zone == CardLocation.Hand ? p.Hand : p.Back).Remove(id)) return false;
            if (s.Type == ExecutorType.SpellSet)
            {
                p.Back.Add(id);
                return true;
            }
            if (id == CardId.Veil)
            {
                p.Used.Add(id);
                return Summon(p, id, CardLocation.SpellZone);
            }
            if (id == CardId.Reinforcement || id == CardId.Foolish || id == CardId.RankUp)
            {
                p.Send(id);
                if (id == CardId.Reinforcement) return p.Add(s.A);
                if (id == CardId.Foolish) return p.Mill(s.A);
                int baseSlot = p.Slot(CardId.Rebellion);
                bool removed = p.Removed.Remove(s.A);
                if (!removed && !p.Grave.Remove(s.A)) return false;
                int revived = p.Place(s.A, removed ? CardLocation.Removed : CardLocation.Grave);
                if (revived < 0 || !p.Extra.Remove(CardId.Requiem)) return false;
                p.Board[revived].Live = false;
                int[] stack = p.Board[baseSlot].Overlay.Concat(new[] { CardId.Rebellion }).ToArray();
                p.Board[baseSlot].Overlay = new int[0];
                p.Pay(baseSlot, true);
                int slot = p.Place(CardId.Requiem, CardLocation.Extra);
                if (slot < 0) return false;
                p.Board[slot].Overlay = stack;
                return true;
            }
            bool normal = s.Type == ExecutorType.Summon;
            if (normal) p.Normal = false;
            else p.Used.Add(HandUse + id);
            return Summon(p, id, CardLocation.Hand, normal);
        }

        private static int Evaluate(Position p)
        {
            int damage = p.Board.Where(b => !b.Spent).Sum(b => b.Attack);
            int score = p.Hand.Count * 28 + p.Back.Count * 35 + (p.Normal ? 10 : 0);
            score += p.Board.Count(b => b.Id != 0) * 55 + damage / 80;
            if (p.Active(CardId.Requiem)) score += 1900;
            if (p.Active(CardId.Bardiche)) score += 375;
            if (p.Active(CardId.Scythe)) score += 235;
            if (p.Active(CardId.Shaman)) score += 140;
            if (p.Active(CardId.Cherubini)) score += 160;
            if (p.Active(CardId.Rebellion) && p.Access(CardId.RankUp)) score += 440;
            if (p.Access(CardId.Fog)) score += 135;
            if (p.Access(CardId.Veil)) score += 30;
            if (p.Grave.Contains(CardId.Scales) && p.Open(-CardId.Scales)) score += 42;
            if (p.Grave.Contains(CardId.Ancient) && p.Open(-CardId.Ancient)) score += 50;
            if (p.Grave.Contains(CardId.Boots) && p.Open(-CardId.Boots)) score += 55;
            return score - p.Paid * (p.Threats > 0 ? 135 : 340) - p.Exposed * 3;
        }

        private ClientCard Offered(Step move, out int desc)
        {
            desc = -1;
            if (move.Type == ExecutorType.Activate)
            {
                for (int i = 0; i < _window.ActivableCards.Count && i < _window.ActivableDescs.Count; ++i)
                {
                    ClientCard card = _window.ActivableCards[i];
                    if (card.Id != move.Id || card.Location != move.Zone || card.Controller != 0) continue;
                    int d = _window.ActivableDescs[i];
                    if (move.Id == CardId.Cherubini ? d == 96 : DefaultCheckWhetherCardIsNegated(card)) continue;
                    if ((move.Id == CardId.Scythe && d == Util.GetStringId(move.Id, 1))
                        || (move.Id == CardId.Shaman && d == Util.GetStringId(move.Id, 0))
                        || (move.Id == CardId.Bardiche && d == Util.GetStringId(move.Id, 0))) continue;
                    desc = d;
                    return card;
                }
                return null;
            }
            var offers = move.Type == ExecutorType.SpSummon ? _window.SpecialSummonableCards
                : move.Type == ExecutorType.Summon ? _window.SummonableCards : _window.SpellSetableCards;
            return offers.FirstOrDefault(c => c.Controller == 0 && c.Id == move.Id && c.Location == move.Zone);
        }

        private bool Expired(Stopwatch watch)
        {
            return watch.ElapsedMilliseconds >= BudgetMilliseconds || _disconnect.IsCancellationRequested;
        }

        private void Search(Position start, Stopwatch watch)
        {
            _decision.Score = Evaluate(start);
            _decision.Stop = start.UnderPressure;
            if (Complete()) return;
            var frontier = new List<Path> { new Path { State = start } };
            for (int depth = 1; depth <= MaxDepth && frontier.Count > 0; ++depth)
            {
                var next = new List<Path>();
                foreach (Path parent in frontier)
                {
                    foreach (Step move in Moves(parent.State))
                    {
                        if (Expired(watch) || _decision.Nodes >= MaxNodes) return;
                        int desc;
                        if (depth == 1 && Offered(move, out desc) == null) continue;
                        Position state = parent.State.Copy();
                        ++_decision.Nodes;
                        if (!Apply(state, move)) continue;
                        if (depth == 1) ++_decision.Roots;
                        _decision.Depth = depth;
                        int bias = parent.Bias - 1;
                        if (move.Id == CardId.Scales && move.Zone == CardLocation.MonsterZone)
                            bias -= DiscardValue(parent.State, move.A) * 30;
                        if (move.Id == CardId.Scythe && move.Zone == CardLocation.Extra
                            && state.Search && state.Open(CardId.Cherubini) && !state.Has(CardId.Cherubini)) bias -= 250;
                        var path = new Path { State = state, Value = Evaluate(state) + bias, Bias = bias,
                            First = depth == 1 ? move : parent.First };
                        if (path.Value > _decision.Score)
                        {
                            _decision.Score = path.Value;
                            _decision.Choice = path.First;
                            _decision.Stop = false;
                        }
                        next.Add(path);
                    }
                }
                frontier = next.OrderByDescending(n => n.Value).Take(Width).ToList();
            }
        }

        // Compare openers which can preserve the Normal Summon, and replan
        // when a draw tax or Droll changes the value of the remaining line.
        // Leave established boards and going-second combat to the tactical
        // handlers. Their material and removal choices use the live opponent.
        private bool NeedsOpeningSearch()
        {
            if (Duel.Turn != 1 || Duel.Phase != DuelPhase.Main1 || Duel.CurrentChain.Count != 0
                || Duel.SolvingChainIndex != 0 || AI.SelectingEffectYn || Complete())
                return false;
            if (enemyResolvedEffectIdList.Contains(CardId.MaxxC) || resolvedEffectIdList.Contains(_CardId.LockBird))
                return true;
            if (Bot.GetMonsterCount() == 0 && !_normal)
                return Hand(CardId.Foolish) || Hand(CardId.Soleret);
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Soleret) && c.IsDisabled());
        }

        // GameBehavior creates a fresh MainPhase for each idle prompt. A
        // projected suffix never survives to compete with the next live menu.
        private bool Prepare()
        {
            if (_window == Duel.MainPhase || !OwnMain()) return false;
            _window = Duel.MainPhase;
            _source = null;
            _committed = default(Step);
            _decision = new Forecast();
            if (_window == null || !_stock || !Bot.DeckTrackingActive || _disconnect.IsCancellationRequested
                || !NeedsOpeningSearch()) return false;
            var watch = Stopwatch.StartNew();
            bool entered = false;
            try
            {
                entered = SearchSlots.Wait(BudgetMilliseconds, _disconnect.Token);
                if (entered && !Expired(watch)) Search(Capture(), watch);
                if (!entered || Expired(watch))
                {
                    _decision.TimedOut = true;
                    _decision.Stop = false;
                }
                else if (_decision.Choice.Id != 0)
                    _source = Offered(_decision.Choice, out _decision.Description);
            }
            catch (OperationCanceledException)
            {
                _decision.Stop = false;
                _decision.TimedOut = true;
            }
            finally
            {
                if (entered) SearchSlots.Release();
            }
            return false;
        }

        private bool Commit()
        {
            if (_source == null || _source != Card || _window != Duel.MainPhase || AI.SelectingEffectYn
                || CurrentTiming != -1 || Duel.CurrentChain.Count != 0 || _disconnect.IsCancellationRequested) return false;
            Step s = _decision.Choice;
            if (s.Type != Type || s.Zone != Card.Location || s.Id != Card.Id || ActivateDescription != _decision.Description) return false;
            if (s.Zone == CardLocation.Extra)
            {
                ClientCard a = Bot.MonsterZone[s.A], b = Bot.MonsterZone[s.B];
                if (a == null || b == null || a == b || !a.IsFaceup() || !b.IsFaceup()) return false;
                AI.SelectMaterials(new[] { a, b });
                _summon = s.Id;
            }
            if (s.Id == CardId.Shaman && Type == ExecutorType.Activate) AI.SelectNumber(3);
            _committed = s;
            _source = null;
            return true;
        }

        private bool Hold()
        {
            return OwnMain() && _window == Duel.MainPhase && _decision != null && _decision.Stop && !_disconnect.IsCancellationRequested;
        }

        private static ClientCard PlannedPick(Step s, IList<ClientCard> cards, CardLocation zone, int hint)
        {
            int id = 0;
            if (s.Id == CardId.Scales) id = zone == CardLocation.Hand ? s.A : zone == CardLocation.Deck ? s.B : 0;
            else if (s.Id == CardId.Scythe) id = zone == CardLocation.Overlay ? s.A : zone == CardLocation.Deck ? s.B : 0;
            else if (s.Id == CardId.Bardiche && zone == CardLocation.Deck) id = hint == HintMsg.Set ? s.B : s.A;
            else if (s.Id == CardId.Shaman || s.Id == CardId.RankUp)
                id = zone == CardLocation.Grave || zone == CardLocation.Removed ? s.A : 0;
            else if (s.Id != CardId.Soleret && s.Id != CardId.Veil) id = s.A;
            return id == 0 ? null : cards.FirstOrDefault(c => c.Controller == 0 && c.Id == id);
        }

        public PhantomKnightsExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Requiem, RequiemEffect);
            AddExecutor(ExecutorType.Activate, CardId.Karmael, () => Ready() && Respond() && !Effect(0));
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.FourDragons, FourDragonsEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bardiche, BardicheEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Typhoon, DefaultMysticalSpaceTyphoon);
            AddExecutor(ExecutorType.Activate, CardId.Typhoon, ClearForEldam);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, ClearForEldam);
            if (AI != null && AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => _disconnect.Cancel();
            // Sending Greaves is a cost. Pay it before banishing Boots so
            // that Scales can revive and Decayed finds Soleret on the new board.
            AddExecutor(ExecutorType.Activate, CardId.Cherubini, () => OwnMain() && Card.Location == CardLocation.MonsterZone
                && Grave(CardId.Scales) && Grave(CardId.Boots) && Bot.HasInDeck(CardId.Greaves) && CherubiniCost());
            AddExecutor(ExecutorType.GoToEndPhase, Prepare);
            AddExecutor(ExecutorType.GoToBattlePhase, Prepare);
            AddExecutor(ExecutorType.Activate, Commit);
            AddExecutor(ExecutorType.Summon, Commit);
            AddExecutor(ExecutorType.SpSummon, Commit);
            AddExecutor(ExecutorType.SpellSet, Commit);
            AddExecutor(ExecutorType.SpellSet, () => Hold() && DefaultSpellSet());
            AddExecutor(ExecutorType.GoToBattlePhase, Hold);
            AddExecutor(ExecutorType.GoToEndPhase, Hold);

            AddExecutor(ExecutorType.Activate, CardId.Eldam, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Swen, () => Ready() && Searchable(CardId.Typhoon));

            AddExecutor(ExecutorType.Activate, CardId.Cherubini, CherubiniCost);
            AddExecutor(ExecutorType.Activate, CardId.Scythe, ScytheEffect);
            AddExecutor(ExecutorType.Activate, CardId.Shaman, ShamanEffect);
            AddExecutor(ExecutorType.Activate, CardId.Boots, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Scales, ScalesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ancient, () => InGrave() && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Decayed, CloakEffect);
            AddExecutor(ExecutorType.Activate, CardId.Greaves, GreavesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fog, FogEffect);
            AddExecutor(ExecutorType.Activate, CardId.Veil, VeilEffect);
            AddExecutor(ExecutorType.Activate, CardId.Soleret, SoleretEffect);
            AddExecutor(ExecutorType.Activate, CardId.RankUp, RankUpEffect);
            AddExecutor(ExecutorType.Activate, CardId.BreakSword, BreakSwordEffect);

            AddExecutor(ExecutorType.SpSummon, CardId.Soleret, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Eldam, () => Bot.GetMonsterCount() == 0 && (Live(CardId.Swen) || Hand(CardId.Decayed)));
            AddExecutor(ExecutorType.SpSummon, CardId.Swen, () => Field(CardId.Eldam) || (!_cherubiniUsed && !Hand(CardId.Boots) && Bodies(3).Count == 1));
            AddExecutor(ExecutorType.SpSummon, CardId.Boots, () => !Complete() && Bodies(3).Count == 1);
            AddExecutor(ExecutorType.SpellSet, CardId.Veil, () => NeedVeil() && !Bot.HasInSpellZone(CardId.Veil));
            foreach (int id in new[] { CardId.Rebellion, CardId.Cherubini, CardId.Scythe, CardId.Bardiche, CardId.Shaman, CardId.Masquerena, CardId.BreakSword, CardId.FourDragons })
                AddExecutor(ExecutorType.SpSummon, id, NextSummon);

            AddExecutor(ExecutorType.Activate, CardId.Reinforcement, ReinforcementEffect);
            AddExecutor(ExecutorType.Summon, CardId.Decayed, NormalSummon);
            AddExecutor(ExecutorType.Summon, CardId.Scales, () => Bot.Hand.Count > 1 && NormalSummon());
            AddExecutor(ExecutorType.Activate, CardId.Foolish, () => Ready() && !Complete() && Bodies(3).Count < 2
                && (DefaultCheckWhetherBotCanSearch() || Grave(CardId.Boots) || Grave(CardId.Ancient)));
            AddExecutor(ExecutorType.Activate, CardId.Decayed, () => Card.Location == CardLocation.Hand && Ready() && NormalSummon());
            foreach (int id in new[] { CardId.Soleret, CardId.Ancient, CardId.Greaves, CardId.Boots })
                AddExecutor(ExecutorType.Summon, id, NormalSummon);
            AddExecutor(ExecutorType.Summon, CardId.Scales, () => Bot.Hand.Count == 1 && NormalSummon());
            AddExecutor(ExecutorType.Summon, CardId.Eldam, () => NormalSummon() && Hand(CardId.Swen) && Searchable(CardId.Typhoon));
            AddExecutor(ExecutorType.Summon, CardId.Swen, () => NormalSummon() && Hand(CardId.Eldam) && Searchable(CardId.Typhoon));
            AddExecutor(ExecutorType.Activate, CardId.Ancient, () => !InGrave() && Ready() && Field(CardId.Requiem) && Duel.Turn > 1);
            AddExecutor(ExecutorType.Activate, CardId.Rebellion, () => Ready() && !HasRankUp() && !Field(CardId.Scythe));
            FinishRoutes();
        }

        // An activation can spend an effect without adding a card to our board.
        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.Grave)
                _graveUses.Add(card.Id);
            if (card.Location == CardLocation.Hand)
                _used.Add(HandUse + card.Id);
            if (card.Location == CardLocation.MonsterZone)
            {
                if (card.IsCode(CardId.Eldam, CardId.Swen, CardId.Soleret, CardId.Decayed))
                    _used.Add(Trigger + card.Id);
                else if (card.IsCode(CardId.Bardiche, CardId.Shaman))
                    _used.Add(_committed.Id == card.Id && _committed.Type == ExecutorType.Activate
                        || card.IsCode(CardId.Shaman) && card.OverlayCount >= 3 ? card.Id : Trigger + card.Id);
            }
            if (card.IsCode(CardId.Veil) && card.Location == CardLocation.SpellZone)
                _veilActivated = true;
            if (card.IsCode(CardId.Scales) && card.Location == CardLocation.MonsterZone)
                _scalesDiscard = true;
            if (card.IsCode(CardId.Cherubini))
                _cherubiniUsed = true;
            if (card.IsCode(CardId.Scythe) && card.Location == CardLocation.MonsterZone)
                _scytheUsed = true;
            if (card.IsCode(CardId.FourDragons))
                _fourSelectedOwn = false;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && !Duel.IsCurrentSolvingChainNegated())
            {
                if (link.ActivatePlayer == 0 && link.IsActivateCode(CardId.BreakSword) && link.ActivateLocation == CardLocation.Grave)
                    _darkOnly = true;
            }
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Decayed)
                && link.ActivateLocation == CardLocation.Grave && !Duel.IsCurrentSolvingChainNegated())
                _rankAsLevel = link.Targets.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup()
                    && c.Location == CardLocation.MonsterZone && c.HasType(CardType.Xyz));
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card != null && card.IsCode(CardId.Requiem) && currentControler == 0
                && currentLocation == (int)CardLocation.MonsterZone && previousLocation == (int)CardLocation.Extra)
                _madeRequiem = true;
            if (card == _rankAsLevel && (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone))
                _rankAsLevel = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == _rankAsLevel && card != null && card.IsFacedown())
                _rankAsLevel = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            if (_lastTurn == 0 || Duel.Turn <= _lastTurn) _stock = ValidateList();
            _lastTurn = Duel.Turn;
            _window = null;
            _source = null;
            _decision = null;
            _committed = default(Step);
            _normal = _darkOnly = false;
            _specials = 0;
            _used.Clear();
            _graveUses.Clear();
            _veilActivated = _scalesDiscard = _cherubiniUsed = _scytheUsed = _fourSelectedOwn = _madeRequiem = false;
            _rankAsLevel = null;
            _summon = 0;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) _normal = true;
        }

        public override void OnSpSummoning()
        {
            base.OnSpSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                ++_specials;
                if (Duel.CurrentChain.Count == 0)
                    foreach (ClientCard c in Duel.SummoningCards)
                        if (c != null && c.IsCode(CardId.Eldam, CardId.Swen, CardId.Soleret, CardId.Boots))
                            _used.Add(HandUse + c.Id);
            }
            if (_committed.Type == ExecutorType.SpSummon) _committed = default(Step);
            _summon = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _committed = default(Step);
            _fourSelectedOwn = false;
            _summon = 0;
        }

        private bool Effect(int offset) { return ActivateDescription == Util.GetStringId(Card.Id, offset); }
        private bool InGrave() { return Card.Location == CardLocation.Grave; }
        private bool HasRankUp() { return Hand(CardId.RankUp) || Bot.HasInSpellZone(CardId.RankUp); }
        private bool OwnMain() { return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2); }
        private bool Complete() { return Field(CardId.Requiem) && (_madeRequiem || Duel.Turn == 1); }

        private bool NeedVeil()
        {
            return !_veilActivated && !Complete() && Bodies(3).Count == 1
                && !(Field(CardId.Cherubini) && Field(CardId.Shaman));
        }

        private bool TyphoonOpening() { return _cherubiniUsed && Grave(CardId.Eldam) && Grave(CardId.Swen); }

        private List<ClientCard> Bodies(int level)
        {
            return Bot.GetFaceupMonsters().Where(c => c.Level == level && !c.HasType(CardType.Xyz | CardType.Link | CardType.Token)
                && c.HasAttribute(CardAttribute.Dark)).ToList();
        }

        private bool TornBranch()
        {
            return _veilActivated && !_graveUses.Contains(CardId.Fog) && Field(CardId.Decayed) && Field(CardId.Soleret) && Field(CardId.Scythe);
        }

        private bool NeedFogInGrave()
        {
            return OwnMain() && Field(CardId.Shaman) && !Field(CardId.Scythe) && !Field(CardId.Requiem)
                && !_graveUses.Contains(CardId.Fog) && !Grave(CardId.Fog) && Bot.HasInSpellZone(CardId.Fog) && Grave(CardId.Scales);
        }

        private bool CanRecycleSword()
        {
            ClientCard sword = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.BreakSword));
            return sword != null && sword.OverlayCount > 0
                && Bot.Graveyard.Count(c => c.IsCode(Knights)) + sword.Overlays.Count(id => Knights.Contains(id)) >= 2;
        }

        // Fixed one-step material model. A failed or interrupted offer leaves no plan behind.
        private IList<ClientCard> PlanMaterials(int id)
        {
            List<ClientCard> threes = Bodies(3);
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            switch (id)
            {
                case CardId.Cherubini:
                    if (_cherubiniUsed || Field(CardId.Cherubini) || Field(CardId.Scythe) || Field(CardId.Bardiche) || Field(CardId.Requiem))
                        return null;
                    // Under Droll, Boots and Ancient cannot start the graveyard loop.
                    // Go directly to Scythe for a deck summon and Soleret's set instead.
                    if (threes.Count >= 2 && Bot.HasInExtra(CardId.Scythe) && !DefaultCheckWhetherBotCanSearch())
                        return null;
                    return Prefer(monsters.Where(c => c.Level == 3).ToList(), 2, 2, CardId.Eldam, CardId.Swen, CardId.Boots, CardId.Soleret, CardId.Veil, CardId.Scales, CardId.Decayed, CardId.Ancient);
                case CardId.Scythe:
                    if (_scytheUsed || Field(CardId.Scythe) || Field(CardId.Shaman) || Field(CardId.Requiem))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Boots, CardId.Scales, CardId.Decayed, CardId.Veil, CardId.Soleret);
                case CardId.Bardiche:
                    if (Field(CardId.Bardiche))
                        return null;
                    if (!Field(CardId.Cherubini))
                    {
                        if (Field(CardId.Scythe) && !DefaultCheckWhetherBotCanSearch() && !HasRankUp())
                            return Prefer(monsters.Where(c => c.IsCode(CardId.Scythe) || threes.Contains(c)).ToList(),
                                3, 3, CardId.Scythe, CardId.Veil, CardId.Soleret);
                        return null;
                    }
                    // Keep Scythe for its Rank-Up search except when Soleret already set the spell.
                    if (Field(CardId.Shaman))
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Shaman);
                    if (TornBranch() && HasRankUp())
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Scythe);
                    // If Scythe was negated before it could recruit, keep the Fog Blade set.
                    if (Field(CardId.Scythe) && !Field(CardId.Rebellion) && !Field(CardId.Requiem) && threes.Count == 0
                        && (_scytheUsed || !Bot.HasInMonstersZone(CardId.Scythe, notDisabled: true, faceUp: true)))
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Scythe);
                    if (threes.Count == 1 && !Field(CardId.Scythe) && !Field(CardId.Requiem) && !Hand(CardId.Decayed))
                        return new[] { monsters.First(c => c.IsCode(CardId.Cherubini)), threes[0] };
                    return null;
                case CardId.Shaman:
                    if (Field(CardId.Shaman) || Field(CardId.Requiem) || (!Bot.HasInBanished(CardId.Fog) && !(Field(CardId.Bardiche) && Bot.HasInSpellZone(CardId.Fog))))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Soleret, CardId.Veil, CardId.Scales, CardId.Decayed);
                case CardId.Rebellion:
                    if (Field(CardId.Requiem) || !(Field(CardId.Scythe) || HasRankUp() || Duel.Turn > 1))
                        return null;
                    return Prefer(Bodies(4), 2, 2, CardId.Ancient, CardId.Greaves, CardId.Scales, CardId.Soleret, CardId.Decayed);
                case CardId.BreakSword:
                    if (Field(CardId.BreakSword) || (!EnemyBoard() && !Field(CardId.Bardiche)))
                        return null;
                    if (_rankAsLevel != null && _rankAsLevel.Rank == 3 && monsters.Contains(_rankAsLevel)
                        && threes.Count > 0 && Field(CardId.Requiem))
                        return new[] { _rankAsLevel, threes.OrderBy(c => c.Id != CardId.Soleret).First() };
                    if (Field(CardId.Scythe) && !Field(CardId.Requiem))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Soleret, CardId.Decayed, CardId.Boots, CardId.Ancient);
                case CardId.Masquerena:
                    if (!Field(CardId.Requiem) || !Field(CardId.Shaman) || threes.Count == 0 || Field(CardId.Masquerena))
                        return null;
                    return new[] { monsters.First(c => c.IsCode(CardId.Shaman)), threes.OrderBy(c => c.Id != CardId.Greaves).First() };
                case CardId.FourDragons:
                    if (Field(CardId.FourDragons) || (Complete() && (Duel.Turn == 1 || !EnemyBoard())))
                        return null;
                    return Prefer(Bodies(4), 2, 2, CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient);
                default:
                    return null;
            }
        }

        private bool NextSummon()
        {
            IList<ClientCard> materials = PlanMaterials(Card.Id);
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            _summon = Card.Id;
            return true;
        }

        private bool NormalSummon()
        {
            return !Complete() && Bodies(3).Count < 2 && !Field(CardId.Rebellion);
        }

        private bool ClearForEldam()
        {
            return Ready() && OwnMain() && (Hand(CardId.Eldam) || (Field(CardId.Eldam) && Hand(CardId.Swen)))
                && !Grave(CardId.Typhoon) && Enemy.GetSpellCount() > 0;
        }

        private bool ReinforcementEffect()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch() || Complete() || Bodies(3).Count >= 2)
                return false;
            return Bodies(3).Count == 0 ? !Hand(CardId.Decayed) && !Hand(CardId.Soleret) : !Hand(CardId.Boots) && !Field(CardId.Boots);
        }

        private bool CherubiniCost()
        {
            // The mill is a cost even through Veiler. Decline the separate destruction substitution.
            return ActivateDescription != 96 && !_cherubiniUsed && Bot.HasInDeck(Knights);
        }

        private bool ScytheEffect()
        {
            if (!Ready())
                return false;
            if (InGrave() || Effect(2))
                return true;
            if (Effect(1) || Field(CardId.Rebellion))
                return DefaultCheckWhetherBotCanSearch() && !HasRankUp();
            return Card.OverlayCount > 0;
        }

        private bool ScalesEffect()
        {
            if (!Ready() || Complete() || (InGrave() && (Bot.HasInSpellZone(CardId.Necrovalley, true, true)
                || Enemy.HasInSpellZone(CardId.Necrovalley, true, true))))
                return false;
            if (InGrave())
                return !Field(CardId.Shaman) || Field(CardId.Bardiche);
            return Bot.Hand.Count > 0 && !_scalesDiscard;
        }

        private bool CloakEffect()
        {
            if (!Ready() || Card.Location == CardLocation.Hand)
                return false;
            if (!InGrave())
                return DefaultCheckWhetherBotCanSearch();
            return Field(CardId.Scythe) && (Field(CardId.Requiem) || (Field(CardId.Bardiche) && Grave(CardId.Scales)
                && !_graveUses.Contains(CardId.Scales) && Bodies(3).Count == 1));
        }

        private bool GreavesEffect()
        {
            if (!Ready() || Complete())
                return false;
            if (InGrave())
                return Hand(CardId.Soleret) || (Field(CardId.Scythe) && !Field(CardId.Shaman) && Bodies(3).Count == 1);
            return Field(CardId.Shaman) || (Bodies(3).Count == 1 && !Field(CardId.Scythe) && !Hand(CardId.Boots)
                && !Field(CardId.Soleret) && !Field(CardId.Decayed) && !Field(CardId.Scales));
        }

        private bool SoleretEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
                return true;
            if ((Field(CardId.Cherubini) && Field(CardId.Shaman) && Bot.HasInExtra(CardId.Bardiche))
                || (!Field(CardId.Bardiche) && !Field(CardId.Scythe) && !Field(CardId.Shaman))
                || (Field(CardId.Bardiche) && !Field(CardId.Shaman) && Field(CardId.Decayed) && Field(CardId.Soleret) && Bot.HasInSpellZone(CardId.Fog)))
                return false;
            int count = Bodies(3).Count;
            return !Field(CardId.Requiem) && !Field(CardId.Rebellion)
                && (count >= 2 || (count == 1 && Bodies(4).Count == 1));
        }

        private bool ShamanEffect()
        {
            if (!Ready())
                return false;
            if (Effect(0) || (Card.OverlayCount < 3 && Bot.HasInBanished(CardId.Fog)))
                return true;
            if (Card.OverlayCount < 3)
                return false;
            AI.SelectNumber(3);
            return true;
        }

        private bool BardicheEffect()
        {
            if (!Ready())
                return false;
            if (!OwnMain() || Effect(0) || AI.SelectingEffectYn || CurrentTiming != -1)
                return EnemyBoard() || NeedFogInGrave() || (OwnMain() && CanRecycleSword());
            return Bot.GetSpellCountWithoutField() < 5;
        }

        private bool RankUpEffect()
        {
            return Ready() && !Field(CardId.Requiem) && Bot.HasInExtra(CardId.Requiem)
                && (Field(CardId.Rebellion) || Grave(CardId.Rebellion) || Bot.HasInBanished(CardId.Rebellion));
        }

        private bool BreakSwordEffect()
        {
            if (InGrave() || Effect(1))
                return Ready();
            return Ready() && EnemyBoard() && (CanRecycleSword() || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool RequiemEffect()
        {
            if (!Ready() || !Card.Overlays.Contains(CardId.Rebellion))
                return false;
            if (Respond())
                return !Effect(0) && Duel.GetCurrentChainCard().IsMonster();
            return OwnMain() && Duel.Turn > 1 && !Effect(1) && Card.OverlayCount > 1
                && Enemy.GetFaceupMonsters().Any(c => c.Attack >= 1500);
        }

        private bool FogEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
            {
                ClientCard opponent = Respond() ? Duel.GetCurrentChainCard() : Enemy.BattlingMonster;
                return opponent != null && opponent.Controller == 1 && opponent.Location == CardLocation.MonsterZone
                    && !opponent.IsShouldNotBeTarget() && !opponent.IsShouldNotBeSpellTrapTarget()
                    && opponent.IsFaceup() && opponent.HasType(CardType.Effect) && !opponent.IsDisabled();
            }
            if (Duel.LastChainPlayer == 0 || Bot.HasInSpellZone(CardId.Necrovalley, true, true)
                || Enemy.HasInSpellZone(CardId.Necrovalley, true, true))
                return false;
            if (Duel.Player == 1)
                return EnemyBoard() && ((Field(CardId.Bardiche) && (Grave(CardId.BreakSword) || Grave(CardId.Scythe))) || Grave(CardId.Bardiche));
            if (!OwnMain() || Field(CardId.Requiem) || Duel.CurrentChain.Count != 0)
                return false;
            if (Field(CardId.Shaman))
                return Field(CardId.Bardiche) && !Field(CardId.Scythe) && Grave(CardId.Scales);
            if (Field(CardId.Scales) && Bodies(3).Count == 1)
                return Field(CardId.Scythe) ? Grave(CardId.Soleret) : Field(CardId.Cherubini) && _scalesDiscard && Grave(CardId.Decayed);
            return !Field(CardId.Cherubini) && Bodies(3).Count <= 1 && Bot.Graveyard.Any(c => c.IsCode(Knights));
        }

        private bool VeilEffect()
        {
            if (!Ready() || Duel.LastChainPlayer == 0)
                return false;
            if (!InGrave())
                return (OwnMain() && NeedVeil()) || (Duel.Player == 1 && Enemy.BattlingMonster != null);
            return Duel.Player == 1 && EnemyBoard() && Bodies(4).Count >= 2 && Bot.HasInExtra(CardId.FourDragons);
        }

        private bool FourDragonsEffect()
        {
            if (!Ready())
                return false;
            if (Respond() && !Effect(0))
                return Bot.HasInExtra(CardId.Karmael) || Bot.HasInExtra(CardId.Ophion);
            return EnemyBoard() && (Bot.HasInSpellZone(CardId.Fog) || Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies)));
        }

        private bool MasquerenaEffect()
        {
            return Ready() && Duel.Player == 1 && EnemyBoard() && Bot.HasInExtra(CardId.LittleKnight)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies) && c.HasType(CardType.Effect));
        }

        private bool LittleKnightEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1) || Respond())
                return Enemy.GetFaceupMonsters().Count > 0;
            return EnemyBoard() || Enemy.Graveyard.Count > 0;
        }

        private int[] StarterTargets()
        {
            if (Bodies(3).Count > 0 && !Hand(CardId.Boots) && !Field(CardId.Boots))
                return new[] { CardId.Boots, CardId.Decayed, CardId.Greaves };
            if (Field(CardId.Cherubini) || Hand(CardId.Soleret))
                return new[] { CardId.Decayed, CardId.Scales, CardId.Boots };
            return new[] { CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Boots };
        }

        private int[] CherubiniTargets()
        {
            if (Grave(CardId.Scales))
                return new[] { CardId.Greaves, CardId.Ancient, CardId.Boots };
            if (Grave(CardId.Boots))
                return new[] { CardId.Scales, CardId.Ancient, CardId.Greaves };
            return new[] { CardId.Ancient, CardId.Boots, CardId.Scales };
        }

        private int[] ScytheTargets()
        {
            if (TyphoonOpening())
                return new[] { CardId.Scales, CardId.Soleret, CardId.Decayed };
            if (!_veilActivated)
                return new[] { CardId.Soleret, CardId.Decayed, CardId.Scales };
            if (Grave(CardId.Soleret))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Soleret };
            return new[] { CardId.Decayed, CardId.Soleret, CardId.Scales };
        }

        private int[] BardicheTargets()
        {
            if (TyphoonOpening())
                return new[] { CardId.Greaves, CardId.Scales, CardId.Decayed };
            if (!Field(CardId.Scythe))
                return new[] { CardId.Soleret, CardId.Scales, CardId.Boots };
            if (Grave(CardId.Scales) && !_graveUses.Contains(CardId.Scales) && Grave(CardId.Decayed))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Boots };
            return new[] { CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Boots };
        }

        private int[] FogTargets()
        {
            if (Duel.Player == 1)
                return Field(CardId.Bardiche) ? new[] { CardId.BreakSword, CardId.Scythe, CardId.Bardiche } : new[] { CardId.Bardiche, CardId.Scythe, CardId.BreakSword };
            if (Field(CardId.Shaman))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Soleret };
            return Field(CardId.Scythe) ? new[] { CardId.Soleret, CardId.Decayed, CardId.Scales } : new[] { CardId.Decayed, CardId.Scales, CardId.Soleret };
        }

        private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int min, int max)
        {
            if (min > 1 || max < 1)
                return null;
            ClientCard choice = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(CardId.Fog))
                .ThenByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                .ThenByDescending(c => c.IsCode(CardId.Ancient, CardId.Greaves))
                .ThenBy(c => c.IsCode(CardId.Boots, CardId.Veil, CardId.Decayed, CardId.RankUp))
                .FirstOrDefault();
            return choice == null ? null : new[] { choice };
        }

        private IList<ClientCard> SelectFogTarget(IList<ClientCard> cards, int min, int max)
        {
            // The latest link is Fog itself. The monster we answered can have moved by now.
            ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
            ClientCard target = previous != null && previous.ActivatePlayer == 1 ? previous.RelatedCard : Enemy.BattlingMonster;
            if (target != null && target.Controller == 1 && cards.Contains(target) && min <= 1 && max >= 1)
                return new[] { target };
            return Threat(cards, min, max);
        }

        private IList<ClientCard> SelectFourTargets(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // aux.SelectSameCount offers both fields repeatedly. Stop after the first balanced exchange.
            if (min == 0 && cancelable)
                return new List<ClientCard>();
            if (!_fourSelectedOwn)
            {
                IList<ClientCard> cost = Prefer(cards, min, max, CardId.Fog, CardId.Shaman, CardId.BreakSword, CardId.Greaves, CardId.Soleret, CardId.Boots,
                    CardId.Ancient, CardId.Decayed, CardId.Scales, CardId.Scythe, CardId.FourDragons);
                if (cost != null)
                {
                    _fourSelectedOwn = true;
                    return cost;
                }
            }
            return Threat(cards, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (_committed.Id == source && _committed.Type == ExecutorType.Activate && min <= 1)
            {
                ClientCard pick = PlannedPick(_committed, cards, zone, hint);
                if (pick != null) return new[] { pick };
            }
            if (zone == CardLocation.Overlay)
            {
                if (source == CardId.Scythe)
                    return Prefer(cards, min, max, CardId.Boots, CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Veil);
                if (source == CardId.Requiem && min <= 1)
                    return cards.OrderBy(c => c.CurrentCode == CardId.Rebellion).ThenByDescending(c => c.IsCode(CardId.Veil)).Take(1).ToList();
                return null;
            }

            switch (source)
            {
                case CardId.Typhoon:
                    return Threat(cards, min, max);
                case CardId.Eldam:
                    return Hand(CardId.Swen) ? Prefer(cards, min, max, CardId.Typhoon, CardId.Swen) : Prefer(cards, min, max, CardId.Swen, CardId.Typhoon);
                case CardId.Swen:
                    return Prefer(cards, min, max, CardId.Typhoon);
                case CardId.Reinforcement:
                    return Prefer(cards, min, max, StarterTargets());
                case CardId.Foolish:
                    if (Grave(CardId.Boots) || Grave(CardId.Ancient))
                        return Prefer(cards, min, max, CardId.Scales, CardId.Greaves);
                    return Prefer(cards, min, max, CardId.Ancient, CardId.Boots, CardId.Scales);
                case CardId.Cherubini:
                    if (zone == CardLocation.Deck)
                        return Prefer(cards, min, max, CherubiniTargets());
                    if (hint == HintMsg.Faceup)
                        return Prefer(cards, min, max, CardId.Cherubini);
                    break;
                case CardId.Decayed:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, CardId.Scythe, CardId.Shaman);
                    if (zone == CardLocation.Hand)
                        return Prefer(cards, min, max, CardId.Boots, CardId.Soleret, CardId.Ancient, CardId.Veil, CardId.Greaves);
                    if (Field(CardId.Scythe) && Grave(CardId.Greaves))
                        return Prefer(cards, min, max, CardId.Soleret, CardId.Boots, CardId.Greaves);
                    if (Hand(CardId.Boots))
                        return Prefer(cards, min, max, CardId.Greaves, CardId.Soleret, CardId.Scales);
                    return Prefer(cards, min, max, CardId.Boots, CardId.Greaves, CardId.Scales);
                case CardId.Soleret:
                    if (zone == CardLocation.Deck)
                        return _veilActivated || Hand(CardId.Veil) || Bot.HasInSpellZone(CardId.Veil)
                            ? Prefer(cards, min, max, CardId.RankUp, CardId.Veil) : Prefer(cards, min, max, CardId.Veil, CardId.RankUp);
                    if (hint == HintMsg.Target)
                    {
                        // Raising Scythe's Rank instead of a second Level 3 strands Dark Rebellion.
                        IList<ClientCard> levels = cards.Where(c => c.Level == 3 && !c.HasType(CardType.Xyz)).ToList();
                        int count = Math.Min(2 - Bodies(4).Count, Math.Min(max, levels.Count));
                        if (count >= min && count > 0)
                            return Prefer(levels, count, max, CardId.Ancient, CardId.Greaves, CardId.Scales, CardId.Decayed, CardId.Soleret, CardId.Boots, CardId.Veil);
                    }
                    break;
                case CardId.Scales:
                    if (zone == CardLocation.Hand)
                        return SelectDiscard(cards, min, max);
                    if (zone == CardLocation.Deck && TyphoonOpening())
                        return Prefer(cards, min, max, CardId.Soleret, CardId.Decayed, CardId.Ancient);
                    if (zone == CardLocation.Deck)
                        return _graveUses.Contains(CardId.Ancient) || Grave(CardId.Ancient)
                            ? Prefer(cards, min, max, CardId.Decayed, CardId.Soleret, CardId.Fog)
                            : Prefer(cards, min, max, CardId.Ancient, CardId.Decayed, CardId.Boots);
                    break;
                case CardId.Ancient:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, CardId.Requiem, CardId.Rebellion, CardId.Bardiche);
                    if (Field(CardId.Cherubini) && Field(CardId.Scales))
                        return Prefer(cards, min, max, CardId.Greaves, CardId.Decayed, CardId.Soleret);
                    return Prefer(cards, min, max, StarterTargets());
                case CardId.Boots:
                    if (_scalesDiscard && !_veilActivated && !Hand(CardId.Veil))
                        return Prefer(cards, min, max, CardId.Veil, CardId.Fog, CardId.RankUp);
                    return Prefer(cards, min, max, CardId.Fog, CardId.RankUp, CardId.Veil);
                case CardId.Greaves:
                    return Prefer(cards, min, max, CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient, CardId.Boots);
                case CardId.Fog:
                    if (zone == CardLocation.Grave)
                        return Prefer(cards, min, max, FogTargets());
                    if (hint == HintMsg.Faceup)
                        return SelectFogTarget(cards, min, max);
                    break;
                case CardId.Veil:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.FourDragons, CardId.Rebellion);
                    if (hint == HintMsg.PosChange)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Revival);
                    break;
                case CardId.Scythe:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.RankUp, CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Boots);
                    return Prefer(cards, min, max, ScytheTargets());
                case CardId.Shaman:
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Fog, CardId.Veil, _CardId.InfiniteImpermanence);
                    return Prefer(cards, min, max, CardId.Ancient, CardId.Boots, CardId.Scales, CardId.Decayed, CardId.Greaves);
                case CardId.Bardiche:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, BardicheTargets());
                    if (hint == HintMsg.Set)
                        return Prefer(cards, min, max, CardId.Fog, CardId.Veil, CardId.RankUp);
                    if (hint == HintMsg.Destroy)
                    {
                        if (NeedFogInGrave())
                            return Prefer(cards, min, max, CardId.Fog) ?? Threat(cards, min, max);
                        if (OwnMain() && CanRecycleSword())
                            return Prefer(cards, min, max, CardId.BreakSword) ?? Threat(cards, min, max);
                        return Threat(cards, min, max);
                    }
                    break;
                case CardId.RankUp:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.Requiem, CardId.FourDragons, CardId.Rebellion);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Rebellion, CardId.FourDragons, CardId.Scythe);
                    if (!Field(CardId.Rebellion))
                        return Prefer(cards, min, max, CardId.Rebellion);
                    return Field(CardId.Shaman) ? Prefer(cards, min, max, CardId.Greaves, CardId.Soleret, CardId.Decayed)
                        : Prefer(cards, min, max, CardId.Soleret, CardId.Greaves, CardId.Decayed, CardId.Boots);
                case CardId.Rebellion:
                case CardId.Requiem:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Shaman, CardId.BreakSword, CardId.Scythe, CardId.Rebellion);
                    if (hint == HintMsg.Faceup)
                        return Threat(cards, min, max);
                    break;
                case CardId.BreakSword:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Revival);
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.BreakSword, CardId.Fog);
                    break;
                case CardId.FourDragons:
                    if (hint == HintMsg.Destroy)
                        return SelectFourTargets(cards, min, max, cancelable);
                    if (zone == CardLocation.Extra)
                    {
                        // Ophion has a passive lock. Karmael needs a card in our GY.
                        ChainInfo previous = Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1).LastOrDefault();
                        bool highLevel = previous != null && previous.ActivatePlayer == 1 && previous.ActivateLevel >= 5
                            && previous.HasLocation(CardLocation.Hand | CardLocation.Grave);
                        return highLevel || Bot.Graveyard.Count == 0 ? Prefer(cards, min, max, CardId.Ophion, CardId.Karmael)
                            : Prefer(cards, min, max, CardId.Karmael, CardId.Ophion);
                    }
                    break;
                case CardId.Masquerena:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.LittleKnight);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, SpentBodies);
                    break;
                case CardId.LittleKnight:
                    if (hint == HintMsg.Remove)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight, CardId.Shaman, CardId.BreakSword, CardId.Scythe);
                    break;
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Greaves, 2))
                return Bodies(4).Count == 1 && !Grave(CardId.Soleret);
            if (desc == Util.GetStringId(CardId.Veil, 2))
                return Duel.Player == 1;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone)
                return base.OnSelectPlace(cardId, player, location, available);
            // Some cores send only a material hint for the non-chain placement.
            int summon = _summon != 0 ? _summon : cardId;
            if ((summon == CardId.Cherubini || summon == CardId.Bardiche) && (available & Zones.ExtraMonsterZones) != 0)
                return available & Zones.ExtraMonsterZones;
            ClientCard rusty = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Bardiche));
            if (rusty == null)
                return base.OnSelectPlace(cardId, player, location, available);
            int arrows = rusty.GetLinkedZones() & Zones.MainMonsterZones;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            bool revive = Duel.Player == 1 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Fog, CardId.Requiem, CardId.Veil);
            bool useArrows = revive || summon == CardId.BreakSword || summon == CardId.Shaman || summon == CardId.FourDragons || summon == CardId.Masquerena;
            int preferred = available & Zones.MainMonsterZones & (useArrows ? arrows : ~arrows);
            return preferred != 0 ? preferred : available;
        }
    }
}
