using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("MagnetWarrior", "AI_MagnetWarrior")]
    public class MagnetWarriorExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Linear = 44839512; // Conduction Warrior Linear Magnum Plus Minus
            public const int Beta = 79418928; // Beta The Electromagnet Warrior
            public const int SigmaMinus = 87814728; // Magnet Warrior Sigma Minus
            public const int SigmaPlus = 51826619; // Magnet Warrior Sigma Plus
            public const int Epsilon = 52566270; // Epsilon The Magnet Warrior
            public const int Omega = 86289475; // Magnet Warrior Omega Plus
            public const int Tellusion = 24431911; // Tellusion the Magna Warrior
            public const int Block = 94689206; // Block Dragon
            public const int Researcher = 85914562; // Adamancipator Researcher
            public const int Cartorhyn = 94076521; // Cartorhyn the Hidden Gem of the Seafront
            public const int MaxxC = 23434538; // Maxx "C"
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Bonding = 65514302; // Magnet Bonding
            public const int Induction = 54734082; // Magnet Induction
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Raigeki = 12580477; // Raigeki
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int DragonsMind = 85442146; // Dragon's Mind
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Plasma = 47247792; // Conduction Warrior Plasma Magnum
            public const int Flux = 21861412; // Flux Ochsenfeld
            public const int Granite = 32530043; // Gallant Granite
            public const int Reprodocus = 34989413; // Reprodocus
            public const int Curious = 98095162; // Curious, the Lightsworn Dominion
            public const int Sheep = 50277355; // Cross-Sheep
            public const int Dogurad = 42021064; // Dogurad, the Stonetrooper
            public const int Beast = 33198837; // Naturia Beast
            public const int Baronne = 84815190; // Baronne de Fleur

            // Other card references
            public const int Engraver = 60764609; // Fiendsmith Engraver
            public const int Canceller = 84636823; // Spell Canceller
            public const int Succession = 99674361; // World Legacy Succession
            public const int Moon = 71818935; // Moon of the Closed Heaven
            public const int Requiem = 2463794; // Fiendsmith's Requiem
            public const int Sequence = 49867899; // Fiendsmith's Sequence
            public const int Lacrima = 46640168; // Fiendsmith's Lacrima
            public const int Caesar = 79559912; // D/D/D Wave High King Caesar
            public const int Ib = 94677445; // Ib the World Chalice Justiciar
            public const int Riser = 68431965; // Shooting Riser Dragon
            public const int Drought = 19740112; // Barrier Statue of the Drought
            public const int Winda = 94977269; // El Shaddoll Winda
            public const int Waboku = 12607053; // Waboku
            public const int ThreateningRoar = 36361633; // Threatening Roar
        }

        // Explore a fresh copy for each edge. Only the root menu belongs to the
        // engine. Projected activations are never entered into selection queues.
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _disconnect = new CancellationTokenSource();
        private const int BudgetMilliseconds = 210;
        private MainPhase _window;
        private Forecast _decision;
        private Position _prediction;
        private ClientCard _source;
        private Step _committed;
        private bool _stock, _variant, _fiendsmith, _extraNormal;
        private enum Path { Standard, Linear, Bonding, SmithLinear, SmithBeta }
        private Path _path;
        private int _lastTurn, _specials, _normalCount, _linearFirst, _linearSecond;
        private readonly HashSet<int> _used = new HashSet<int>();
        private static readonly int[] MainList =
        {
            CardId.Linear, CardId.Linear, CardId.Linear, CardId.Beta, CardId.Beta,
            CardId.Beta, CardId.SigmaMinus, CardId.SigmaMinus, CardId.SigmaMinus, CardId.SigmaPlus,
            CardId.SigmaPlus, CardId.Epsilon, CardId.Epsilon, CardId.Omega, CardId.Omega,
            CardId.Tellusion, CardId.Tellusion, CardId.Block, CardId.Block, CardId.Researcher,
            CardId.Researcher, CardId.Cartorhyn, CardId.MaxxC, CardId.MaxxC, CardId.MaxxC,
            CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.Bonding, CardId.Bonding,
            CardId.Bonding, CardId.Induction, CardId.Induction, CardId.CalledByTheGrave, CardId.CalledByTheGrave,
            CardId.Raigeki, CardId.HarpiesFeatherDuster, CardId.DragonsMind, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence
        };
        private static readonly int[] ExtraList =
        {
            CardId.Plasma, CardId.Plasma, CardId.Flux, CardId.Flux, CardId.Granite,
            CardId.Granite, CardId.Reprodocus, CardId.Curious, CardId.Sheep, CardId.Sheep,
            CardId.Dogurad, CardId.Dogurad, CardId.Beast, CardId.Beast, CardId.Baronne
        };
        private static readonly int[] SmithExtra =
        {
            CardId.Plasma, CardId.Flux, CardId.Granite, CardId.Sheep, CardId.Dogurad, CardId.Beast, CardId.Beast, CardId.Baronne,
            CardId.Moon, CardId.Requiem, CardId.Sequence, CardId.Lacrima, CardId.Caesar, CardId.Ib, CardId.Riser
        };
        private static readonly int[] Warriors = { CardId.Beta, CardId.SigmaMinus, CardId.SigmaPlus, CardId.Epsilon, CardId.Omega };
        private static readonly int[] Rocks = { CardId.Beta, CardId.SigmaMinus, CardId.SigmaPlus, CardId.Epsilon, CardId.Omega, CardId.Linear, CardId.Tellusion, CardId.Block, CardId.Researcher, CardId.Granite, CardId.Dogurad, CardId.Plasma, CardId.Flux, CardId.Drought };
        private static readonly int[] Fuel = { CardId.Granite, CardId.Linear, CardId.Epsilon, CardId.Sheep, CardId.Plasma, CardId.Reprodocus, CardId.Beta, CardId.SigmaMinus,
            CardId.SigmaPlus, CardId.Omega, CardId.Researcher, CardId.Tellusion, CardId.Beast, CardId.Dogurad, CardId.Flux, CardId.Block };
        private static readonly int[] Minors = { CardId.SigmaMinus, CardId.Epsilon, CardId.Omega, CardId.SigmaPlus };

        private bool ValidateList()
        {
            _variant = _fiendsmith = false;
            bool smith = Bot.HasInExtra(CardId.Moon);
            int[] extra = smith ? SmithExtra : ExtraList;
            if (!Bot.DeckTrackingActive || Bot.Hand.Count + Bot.Deck.Count != MainList.Length ||
                extra.Length != Bot.ExtraDeck.Count || extra.Any(id =>
                Bot.ExtraDeck.Count(c => c.Id == id) != extra.Count(x => x == id)))
                return false;
            bool drought = Bot.HasInDeck(CardId.Drought) || Hand(CardId.Drought);
            int[] expected = smith ? MainList.Select(id => id == CardId.HarpiesFeatherDuster ? CardId.Succession :
                id == CardId.Raigeki ? CardId.Engraver : id == CardId.DragonsMind ? CardId.Canceller : id).ToArray() :
                drought ? MainList.Select(id => id == CardId.Raigeki ? CardId.Drought : id).ToArray() : MainList;
            if (!expected.Distinct().All(id => Bot.GetCardCountInDeck(id) + Bot.Hand.Count(c => c.Id == id)
                == expected.Count(x => x == id)))
                return false;
            _variant = drought;
            _fiendsmith = smith;
            return !drought && !smith;
        }

        private struct Body
        {
            public int Id, Name, Level, Race, Attack, Attribute, Links;
            public bool Live, Tuner, Redirect, Spent, NoXyz;
        }

        private static Body Project(int id)
        {
            Body result = new Body { Id = id, Name = id, Race = (int)CardRace.Rock,
                Attribute = (int)CardAttribute.Earth, Live = true, Level = 4 };
            switch (id)
            {
                case CardId.Cartorhyn: result.Level = 2; result.Attack = 500; result.Attribute = (int)CardAttribute.Water; break;
                case CardId.Canceller: result.Level = 5; result.Attack = 1800; result.Race = (int)CardRace.Machine;
                    result.Attribute = (int)CardAttribute.Wind; break;
                case CardId.Ib: result.Level = 5; result.Attack = 1800; result.Race = (int)CardRace.SpellCaster;
                    result.Attribute = (int)CardAttribute.Water; result.Tuner = true; break;
                case CardId.Riser: result.Level = 7; result.Attack = 2100; result.Race = (int)CardRace.Dragon;
                    result.Attribute = (int)CardAttribute.Light; result.Tuner = true; break;
                case CardId.Caesar: result.Level = 0; result.Attack = 2800; result.Race = (int)CardRace.Fiend;
                    result.Attribute = (int)CardAttribute.Water; break;
                case CardId.Moon:
                case CardId.Requiem:
                case CardId.Sequence:
                case CardId.Engraver:
                case CardId.Lacrima:
                    result.Level = id == CardId.Lacrima || id == CardId.Engraver ? 6 : 0;
                    result.Attack = id == CardId.Lacrima ? 2400 : id == CardId.Engraver ? 1800 : id == CardId.Requiem ? 600 : 1200;
                    result.Race = (int)CardRace.Fiend;
                    result.Attribute = (int)CardAttribute.Light;
                    break;
                case CardId.Linear: result.Level = 7; result.Attack = 2700; break;
                case CardId.Tellusion:
                case CardId.Block: result.Level = 8; result.Attack = 2500; break;
                case CardId.Beta: result.Level = 3; result.Attack = 1500; break;
                case CardId.Researcher: result.Level = 2; result.Attack = 100; result.Tuner = true; break;
                case CardId.Epsilon: result.Attack = 1300; break;
                case CardId.SigmaMinus: result.Attack = 1500; break;
                case CardId.SigmaPlus: result.Attack = 1800; break;
                case CardId.Omega: result.Attack = 800; break;
                case CardId.Granite: result.Level = 0; result.Attack = 2300; break;
                case CardId.Plasma: result.Level = 7; result.Attack = 2300; break;
                case CardId.Flux: result.Level = 7; result.Attack = 2600; break;
                case CardId.Drought: result.Attack = 1000; break;
                case CardId.Reprodocus: result.Level = 0; result.Attack = 800; result.Race = (int)CardRace.Dinosaur; break;
                case CardId.Curious: result.Level = 0; result.Attack = 2400; result.Race = (int)CardRace.Warrior;
                    result.Attribute = (int)CardAttribute.Light; break;
                case CardId.Dogurad: result.Level = 0; result.Attack = 1000; break;
                case CardId.Sheep: result.Level = 0; result.Attack = 700; result.Race = (int)CardRace.Beast; break;
                case CardId.Beast: result.Level = 5; result.Attack = 2200; result.Race = (int)CardRace.Beast; break;
                case CardId.Baronne: result.Level = 10; result.Attack = 3000; result.Race = (int)CardRace.Warrior;
                    result.Attribute = (int)CardAttribute.Wind; break;
            }
            return result;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, Removed, Overlay;
            public Body[] Board = new Body[7];
            public HashSet<int> Used;
            public bool Search, Redirect, Banish, EarthOnly, PlasmaFirst, Mind, Protected, DrawPending, Direct;
            public int Normal, Free, Back, Remaining, Special, Tax, HandTax, DeckTax, Paid, HiddenMills;
            public Path Route;
            public bool Smith { get { return Route == Path.SmithLinear || Route == Path.SmithBeta; } }
            public int Threats, Life, OwnLife, Blocked, Exposure;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Removed = new List<int>(Removed);
                copy.Overlay = new List<int>(Overlay);
                copy.Board = (Body[])Board.Clone();
                copy.Used = new HashSet<int>(Used);
                return copy;
            }

            public int Slot(int id)
            {
                for (int i = 0; i < Board.Length; i++)
                    if (Board[i].Id == id)
                        return i;
                return -1;
            }

            public bool Has(int id) { return Slot(id) >= 0; }
            public bool Active(int id) { return Board.Any(c => c.Id == id && c.Live); }
            public bool Access(int id) { return Hand.Contains(id) || Deck.Contains(id); }
            public bool FromGrave(int id) { return Grave.Contains(id) || Removed.Contains(id); }
            public int Links(int id)
            {
                int slot = Slot(id);
                return slot < 0 ? 0 : Board[slot].Links;
            }

            public bool Fetch(int id)
            {
                if (!Search || !Deck.Remove(id))
                    return false;
                Hand.Add(id);
                return true;
            }

            public void Send(int id)
            {
                (Redirect ? Removed : Grave).Add(id);
            }

            public bool Mill(int id)
            {
                if (!Deck.Remove(id))
                    return false;
                Send(id);
                return true;
            }

            public bool Cost(int id)
            {
                if (Deck.Remove(id) || Hand.Remove(id))
                {
                    Send(id);
                    return true;
                }
                return false;
            }

            public void Pay(int slot, bool attach = false)
            {
                Body body = Board[slot];
                Board[slot] = default(Body);
                if (slot < 5) ++Free;
                if (attach) Overlay.Add(body.Id);
                else if (body.Redirect) Removed.Add(body.Id);
                else Send(body.Id);
                if (body.Id == CardId.Granite)
                {
                    foreach (int id in Overlay) Send(id);
                    Overlay.Clear();
                }
            }

            public int Place(int id, bool normal = false, bool fromHand = false, bool deck = false)
            {
                Body body = Project(id);
                if (EarthOnly && body.Attribute != (int)CardAttribute.Earth)
                    return -1;
                bool link = id == CardId.Moon || id == CardId.Requiem || id == CardId.Sequence ||
                    id == CardId.Reprodocus || id == CardId.Curious || id == CardId.Sheep || id == CardId.Dogurad;
                int available = 0;
                for (int i = 0; i < Board.Length; i++)
                    if (Board[i].Id == 0 && (Blocked & (1 << i)) == 0)
                        available |= 1 << i;
                if (link)
                {
                    int linked = Board.Aggregate(0, (m, b) => m | b.Links) & Zones.MainMonsterZones;
                    available &= (Board[5].Id == 0 && Board[6].Id == 0 ? Zones.ExtraMonsterZones : 0) | linked;
                }
                else available &= Zones.MainMonsterZones;
                int slot = PreferredZone(id, available, Links(CardId.Reprodocus), Links(CardId.Sheep), Slot(CardId.Curious), Route);
                if (slot < 0)
                    return -1;
                if (slot < 5) --Free;
                if (id == CardId.Reprodocus) body.Links = slot == 5 ? Zones.z1 : slot == 6 ? Zones.z3 : 0;
                if (id == CardId.Sheep) body.Links = slot == 5 ? Zones.z0 | Zones.z2 : slot == 6 ? Zones.z2 | Zones.z4 : 0;
                if (id == CardId.Dogurad) body.Links = slot == 5 ? Zones.z0 | Zones.z2 : slot == 6 ? Zones.z2 | Zones.z4 : 0;
                Board[slot] = body;
                if (id == CardId.Drought) EarthOnly = true;
                if (normal)
                    Paid += HandTax;
                else
                {
                    Special++;
                    Remaining--;
                    Paid += Tax + (fromHand ? HandTax : deck || ExtraList.Contains(id) || Smith && SmithExtra.Contains(id) ? DeckTax : 0);
                    if (Special >= 5 && !Active(CardId.Baronne))
                        Exposure++;
                }
                return slot;
            }
        }

        private static int PreferredZone(int id, int available, int repro, int sheep, int curious, Path path)
        {
            // Keep both Sheep arrows available for Lacrima and the second
            // Engraver. Succession needs the shared center arrow after Dogurad.
            if (path == Path.SmithLinear || path == Path.SmithBeta)
            {
                bool beta = path == Path.SmithBeta;
                int goal;
                switch (id)
                {
                    case CardId.Moon:
                    case CardId.Requiem:
                    case CardId.Sequence:
                    case CardId.Dogurad: goal = 5; break;
                    case CardId.Sheep: goal = beta ? 6 : 5; break;
                    case CardId.Lacrima: goal = beta ? 2 : 0; break;
                    case CardId.Engraver: goal = sheep == 0 ? 1 : beta ? 4 : 2; break;
                    case CardId.Caesar: goal = 4; break;
                    case CardId.Beta:
                    case CardId.SigmaMinus: goal = sheep == 0 ? 1 : id == CardId.SigmaMinus ? 2 : 1; break;
                    case CardId.Ib:
                    case CardId.Riser: goal = beta ? 1 : 0; break;
                    case CardId.Plasma: goal = beta ? 2 : 1; break;
                    case CardId.Linear:
                    case CardId.Baronne: goal = 0; break;
                    case CardId.Flux: goal = 3; break;
                    case CardId.Tellusion: goal = beta ? 3 : 1; break;
                    case CardId.Canceller: goal = 2; break;
                    default: goal = 3; break;
                }
                if ((available & (1 << goal)) != 0)
                    return goal;
                if (id == CardId.Moon || id == CardId.Requiem || id == CardId.Sequence)
                    if ((available & Zones.z6) != 0) return 6;
            }
            int main = available & Zones.MainMonsterZones;
            int choices = main;
            if (id == CardId.Reprodocus || id == CardId.Curious || id == CardId.Sheep || id == CardId.Dogurad)
                choices = available & Zones.ExtraMonsterZones;
            else if (path == Path.Linear && id == CardId.Beta && sheep == 0 ||
                path == Path.Bonding && id == CardId.Linear)
                choices &= Zones.z1 | Zones.z3;
            else if (path == Path.Bonding && id == CardId.Beast)
                choices &= Zones.z4;
            else if (path == Path.Bonding && id == CardId.Researcher && sheep != 0)
                choices &= ~sheep;
            else if (repro != 0)
                choices &= id == CardId.Block && path == Path.Standard ? repro : ~repro;
            else if (sheep != 0 && (id == CardId.Researcher || id == CardId.Flux || id == CardId.Baronne))
                choices &= sheep;
            else if (id == CardId.Plasma)
                choices &= Zones.z2;
            else if (id == CardId.Beast && curious >= 5)
                choices &= curious == 5 ? Zones.z0 : Zones.z4;
            if (choices == 0) choices = main != 0 ? main : available;
            foreach (int zone in new[] { 5, 6, 0, 4, 1, 3, 2 })
                if ((choices & (1 << zone)) != 0)
                    return zone;
            return -1;
        }

        private Position Capture()
        {
            bool winda = Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c => c.Id == CardId.Winda && !c.IsDisabled());
            var p = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Route = _path,
                Deck = MainList.Concat(new[] { CardId.Drought, CardId.Engraver, CardId.Succession, CardId.Canceller }).Distinct().SelectMany(id => Enumerable.Repeat(id, Math.Max(0,
                    Math.Min(3, Bot.GetCardCountInDeck(id))))).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Overlay = Bot.GetFaceupMonsters().Where(c => c.Id == CardId.Granite).SelectMany(c => c.Overlays).ToList(),
                Used = new HashSet<int>(_used), Normal = Math.Max(0, 1 + (_extraNormal ? 1 : 0) - _normalCount),
                Free = Bot.MonsterZone.Take(5).Count(c => c == null), Back = Bot.SpellZone.Take(5).Count(c => c == null),
                Blocked = (Enemy.MonsterZone[6] != null ? Zones.z5 : 0) | (Enemy.MonsterZone[5] != null ? Zones.z6 : 0),
                Mind = Bot.HasInSpellZone(CardId.DragonsMind),
                EarthOnly = Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c => c.Id == CardId.Drought && !c.IsDisabled()),
                Search = DefaultCheckWhetherBotCanSearch(), Life = Enemy.LifePoints, OwnLife = Bot.LifePoints,
                Redirect = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                Banish = !resolvedEffectIdList.Contains(_CardId.ArtifactLancea) &&
                    !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true),
                Direct = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase &&
                    Enemy.GetMonsterCount() == 0 && !enemyResolvedEffectIdList.Contains(CardId.Waboku) &&
                    !enemyResolvedEffectIdList.Contains(CardId.ThreateningRoar),
                Threats = Enemy.GetFieldCount(), PlasmaFirst = _plasmaFirst,
                Special = _specials, Remaining = winda ? Math.Max(0, 1 - _specials) : 25,
                Tax = enemyResolvedEffectIdList.Contains(CardId.MaxxC) ? 1 : 0,
                DeckTax = enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyFuwalos),
                HandTax = enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyPurulia)
            };
            for (int i = 0; i < Bot.MonsterZone.Length; ++i)
            {
                ClientCard c = Bot.MonsterZone[i];
                if (c == null)
                    continue;
                if (!c.IsFaceup())
                {
                    p.Blocked |= 1 << i;
                    continue;
                }
                p.Board[i] = new Body
                {
                    Id = c.Id, Name = c.CurrentCode, Level = c.Level, Race = c.Race, Attribute = c.Attribute,
                    Attack = Math.Max(0, c.Attack), Live = !c.IsDisabled(), Tuner = c.HasType(CardType.Tuner),
                    Links = c.GetLinkedZones() & Zones.MainMonsterZones, Spent = c.Attacked || !c.IsAttack(),
                    Redirect = c.Id == CardId.Omega && p.Used.Contains(CardId.Omega) ||
                        c.Id == CardId.Cartorhyn && p.Used.Contains(-CardId.Cartorhyn), NoXyz = c.IsMonsterNotBeXyzMaterial()
                };
            }
            if (_linearAttempted) p.Used.Add(CardId.Linear);
            if (_bondingSearchTarget != 0) p.Used.Add(CardId.Bonding);
            if (_bondingFusionUsed) p.Used.Add(-CardId.Bonding);
            return p;
        }

        private struct Step
        {
            public int Source, Pick, Cost, Second;
            public ExecutorType Kind;
            public long Key { get { return OfferKey(Kind, Source); } }
            public Step(int source, int pick = 0, int cost = 0, int second = 0,
                ExecutorType kind = ExecutorType.Activate)
            {
                Source = source;
                Pick = pick;
                Cost = cost;
                Second = second;
                Kind = kind;
            }
        }

        private sealed class Forecast
        {
            public Step First;
            public Position After, Last;
            public int Score, Rank;
        }

        private static int[] BlockPayment(Position p)
        {
            if (!p.Banish || p.Has(CardId.Block) || !(p.Grave.Contains(CardId.Block) || p.Hand.Contains(CardId.Block)))
                return null;
            if (p.Smith)
            {
                int[] fuel = p.Has(CardId.Dogurad) ?
                    new[] { CardId.Sheep, p.Route == Path.SmithBeta ? CardId.Linear : CardId.Plasma, CardId.Beta } :
                    new[] { CardId.Granite, p.Route == Path.SmithBeta ? CardId.Plasma : CardId.Linear, CardId.Epsilon };
                if (fuel.All(p.Grave.Contains)) return fuel;
            }
            if (p.Route == Path.Standard && p.Has(CardId.Beast))
            {
                if (p.Has(CardId.Sheep) && p.Has(CardId.Plasma) && p.Grave.Contains(CardId.Beta) &&
                    p.Grave.Contains(CardId.Reprodocus) && p.Grave.Count(id => id == CardId.SigmaMinus) >= 2)
                    return new[] { CardId.Beta, CardId.SigmaMinus, CardId.Reprodocus };
                if (p.Has(CardId.Dogurad) && p.Grave.Contains(CardId.Sheep) && p.Grave.Contains(CardId.Plasma) && p.Grave.Contains(CardId.Reprodocus))
                    return new[] { CardId.Sheep, CardId.Plasma, CardId.Reprodocus };
            }
            if (p.Route == Path.Bonding || p.Route == Path.Linear)
            {
                // Omega banishes itself when it leaves the field, so the first
                // Bonding payment spends Epsilon rather than the vanished Omega.
                int[] payment = null;
                if (p.Has(CardId.Reprodocus))
                    payment = p.Route == Path.Linear ? new[] { CardId.Linear, CardId.Epsilon, CardId.Granite } : new[] { CardId.Granite, CardId.SigmaPlus, CardId.Epsilon };
                else if (p.Route == Path.Linear && p.Has(CardId.Curious))
                    payment = new[] { CardId.SigmaPlus, CardId.Tellusion, CardId.Reprodocus };
                else if (p.Route == Path.Linear && p.Has(CardId.Dogurad))
                    payment = new[] { CardId.Sheep, CardId.Plasma, CardId.Researcher };
                else if (p.Route == Path.Bonding && p.Has(CardId.Sheep))
                    payment = p.Has(CardId.Baronne) ? new[] { CardId.SigmaMinus, CardId.Linear, CardId.Researcher } : new[] { CardId.Plasma, CardId.Researcher, CardId.Beta };
                if (payment != null && payment.All(p.Grave.Contains))
                    return payment;
            }
            var pool = new List<int>(p.Grave);
            pool.Remove(CardId.Block);
            if (!p.Has(CardId.Tellusion) && (p.Route == Path.Standard || p.Smith))
            {
                pool.Remove(CardId.SigmaMinus);
                pool.Remove(CardId.SigmaPlus);
                pool.Remove(CardId.Tellusion);
            }
            if (p.Has(CardId.Sheep) && !p.Has(CardId.Beast))
                pool.Remove(CardId.Beta);
            if (p.Has(CardId.Sheep) && p.Has(CardId.Beast) && !p.Has(CardId.Flux) && p.Hand.Contains(CardId.Bonding))
                pool.Remove(CardId.Plasma);
            var paid = new List<int>();
            foreach (int id in Fuel)
                while (paid.Count < 3 && pool.Remove(id))
                    paid.Add(id);
            if (paid.Count == 2 && p.Has(CardId.Reprodocus))
            {
                int spare = p.Hand.FirstOrDefault(id => id == CardId.Linear || id == CardId.Epsilon || id == CardId.Omega || id == CardId.Tellusion);
                if (spare != 0) paid.Add(-spare);
            }
            return paid.Count == 3 ? paid.ToArray() : null;
        }

        private static bool CanLinkCurious(Position p, int a, int b, int c)
        {
            if (a < 0 || b < 0 || c < 0 || a == b || a == c || b == c || p.EarthOnly)
                return false;
            Body x = p.Board[a], y = p.Board[b], z = p.Board[c];
            return (p.Active(CardId.Plasma) || x.Attribute != 0 && x.Attribute == y.Attribute && y.Attribute == z.Attribute)
                && x.Race != 0 && y.Race != 0 && z.Race != 0 && x.Race != y.Race && x.Race != z.Race && y.Race != z.Race;
        }

        private static bool Tune(Position p, int other, int level)
        {
            int a = p.Slot(CardId.Researcher), b = p.Slot(other);
            if (a < 0 || b < 0)
                return false;
            Body x = p.Board[a], y = p.Board[b];
            return x.Tuner && !y.Tuner && x.Level + y.Level == level &&
                (level == 10 ? !p.EarthOnly : p.Active(CardId.Plasma) ||
                    x.Attribute == (int)CardAttribute.Earth && y.Attribute == (int)CardAttribute.Earth);
        }

        private static bool Levels(Position p, int tuner, int other, int sum)
        {
            int a = p.Slot(tuner), b = p.Slot(other);
            return a >= 0 && b >= 0 && p.Board[a].Tuner && !p.Board[b].Tuner &&
                p.Board[a].Level + p.Board[b].Level == sum;
        }

        // This package spends Granite on a LIGHT Fiend. Plasma changes every
        // monster to EARTH, so it must leave before Moon can become Requiem.
        private static IEnumerable<Step> SmithPlays(Position p)
        {
            if (p.Hand.Contains(CardId.Cartorhyn) && p.Normal > 0 && !p.Used.Contains(CardId.Cartorhyn) && p.Has(CardId.Ib))
                yield return new Step(CardId.Cartorhyn);
            if (p.Remaining <= 0 || p.EarthOnly)
                yield break;
            bool room = p.Free > 0;
            bool linear = p.Route == Path.SmithLinear;
            int mate = linear ? CardId.Linear : CardId.Plasma;
            if (p.Extra.Contains(CardId.Moon) && p.Has(CardId.Granite) && p.Has(mate) &&
                p.Used.Contains(CardId.Granite) && !p.Redirect && p.Access(CardId.Engraver))
                yield return new Step(CardId.Moon, CardId.Granite, mate, kind: ExecutorType.SpSummon);
            if (p.Extra.Contains(CardId.Requiem) && p.Has(CardId.Moon) && !p.Active(CardId.Plasma) && p.Access(CardId.Engraver) &&
                (p.Has(CardId.Block) || BlockPayment(p) == null))
                yield return new Step(CardId.Requiem, CardId.Moon, kind: ExecutorType.SpSummon);
            if (room && p.Active(CardId.Requiem) && p.Access(CardId.Engraver) && !p.Used.Contains(CardId.Requiem))
                yield return new Step(CardId.Requiem, CardId.Engraver);
            if (p.Has(CardId.Block) && p.Has(CardId.Engraver) && !p.Active(CardId.Plasma) && p.Extra.Contains(CardId.Sequence))
                yield return new Step(CardId.Sequence, CardId.Block, CardId.Engraver, kind: ExecutorType.SpSummon);
            if (room && p.Active(CardId.Sequence) && p.Extra.Contains(CardId.Lacrima) && !p.Used.Contains(CardId.Sequence) &&
                p.Grave.Contains(CardId.Moon) && p.Grave.Contains(CardId.Requiem))
                yield return new Step(CardId.Sequence, CardId.Lacrima, CardId.Moon, CardId.Requiem);
            if (p.Has(CardId.Sequence) && p.Has(CardId.Engraver) && p.Has(CardId.Lacrima) && p.Extra.Contains(CardId.Sheep))
                yield return new Step(CardId.Sheep, CardId.Sequence, CardId.Engraver, kind: ExecutorType.SpSummon);
            if (room && p.Grave.Contains(CardId.Engraver) && p.Grave.Contains(CardId.Sequence) && !p.Used.Contains(CardId.Engraver))
                yield return new Step(CardId.Engraver, CardId.Sequence);
            if (p.Has(CardId.Lacrima) && p.Has(CardId.Engraver) && p.Extra.Contains(CardId.Caesar) &&
                p.Board.Where(x => x.Id == CardId.Lacrima || x.Id == CardId.Engraver).All(x => x.Level == 6 && !x.NoXyz))
                yield return new Step(CardId.Caesar, CardId.Engraver, CardId.Lacrima, kind: ExecutorType.SpSummon);
            if (p.Extra.Contains(CardId.Ib) && Tune(p, CardId.Beta, 5) && p.Deck.Contains(CardId.Canceller))
                yield return new Step(CardId.Ib, CardId.Researcher, CardId.Beta, kind: ExecutorType.SpSummon);
            if (room && p.Grave.Contains(CardId.Cartorhyn) && !p.Used.Contains(-CardId.Cartorhyn) && !p.Active(CardId.Plasma) &&
                p.Board.Any(x => x.Attribute == (int)CardAttribute.Water) && p.Board.Any(x => x.Attribute == (int)CardAttribute.Earth))
                yield return new Step(-CardId.Cartorhyn);
            if (p.Extra.Contains(CardId.Riser) && Levels(p, CardId.Ib, CardId.Cartorhyn, 7) && p.Deck.Contains(CardId.Canceller) && !p.Redirect)
                yield return new Step(CardId.Riser, CardId.Ib, CardId.Cartorhyn, kind: ExecutorType.SpSummon);
            if (p.Has(CardId.Sheep) && p.Extra.Contains(CardId.Dogurad))
            {
                if (linear && p.Has(CardId.Plasma) && p.Has(CardId.SigmaMinus) && p.Has(CardId.Flux))
                    yield return new Step(CardId.Dogurad, CardId.Sheep, CardId.Plasma, CardId.SigmaMinus, ExecutorType.SpSummon);
                if (!linear && p.Has(CardId.Linear))
                    yield return new Step(CardId.Dogurad, CardId.Sheep, CardId.Linear, kind: ExecutorType.SpSummon);
            }
            if (p.Extra.Contains(CardId.Baronne) && Levels(p, CardId.Riser, CardId.Block, 10))
                yield return new Step(CardId.Baronne, CardId.Riser, CardId.Block, kind: ExecutorType.SpSummon);
            if (room && p.Back > 0 && p.Hand.Contains(CardId.Succession) && p.Grave.Contains(CardId.Canceller) && !p.Used.Contains(CardId.Succession) &&
                (p.Links(CardId.Dogurad) & Zones.z2) != 0 && p.Board[2].Id == 0)
                yield return new Step(CardId.Succession, CardId.Canceller);
        }

        private static IEnumerable<Step> Expand(Position p)
        {
            bool room = p.Free > 0;
            bool special = p.Remaining > 0;
            if (p.Smith)
                foreach (Step smith in SmithPlays(p))
                    yield return smith;
            bool linear = !p.Redirect && !p.Used.Contains(CardId.Linear) && p.Access(CardId.SigmaPlus) && p.Access(CardId.Epsilon);
            bool bond = p.Back > 0 && p.Hand.Contains(CardId.Bonding);
            if (bond && p.Search && !p.Used.Contains(CardId.Bonding))
            {
                if (p.Route == Path.Linear && p.Has(CardId.Plasma) && p.Deck.Contains(CardId.Epsilon) && !p.Hand.Contains(CardId.Epsilon))
                    yield return new Step(CardId.Bonding, CardId.Epsilon);
                if (linear && !p.Hand.Contains(CardId.Linear) && p.Deck.Contains(CardId.Linear))
                    yield return new Step(CardId.Bonding, CardId.Linear);
                if (!p.Hand.Contains(CardId.SigmaMinus) && p.Has(CardId.Beta) && p.Deck.Contains(CardId.SigmaMinus))
                    yield return new Step(CardId.Bonding, CardId.SigmaMinus);
                if (p.Normal > 0 && !p.Hand.Contains(CardId.Beta) && !p.Has(CardId.Beta) && p.Deck.Contains(CardId.Beta) && !p.Used.Contains(CardId.Beta))
                    yield return new Step(CardId.Bonding, CardId.Beta);
            }
            // The Linear route needs the used Sigma and Tellusion as Block fuel before
            // Researcher can use the Sheep arrow. Keep this reserve only while live.
            bool waitingSheep = p.Has(CardId.Curious) && p.Active(CardId.Plasma) && p.Hand.Contains(CardId.Researcher) &&
                p.Extra.Contains(CardId.Sheep) && p.Route == Path.Linear && (p.Has(CardId.Block) || BlockPayment(p) != null) && p.Grave.Contains(CardId.Beta);
            if (room && p.Normal > 0)
            {
                if (p.Hand.Contains(CardId.Drought) && !p.Has(CardId.Drought) && (p.Has(CardId.Dogurad) || p.Has(CardId.Baronne) ||
                    (!p.Search && !p.Has(CardId.Reprodocus) && !p.Has(CardId.Sheep))))
                    yield return new Step(CardId.Drought, kind: ExecutorType.Summon);
                foreach (int id in new[] { CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.SigmaPlus, CardId.Omega, CardId.Researcher })
                    if ((!waitingSheep || id != CardId.Researcher) && (!p.Smith || !p.Has(CardId.Sequence) && !p.Has(CardId.Sheep) &&
                        !p.Has(CardId.Moon) && !p.Has(CardId.Lacrima)) && p.Hand.Contains(id) && !p.Has(id) &&
                        (id == CardId.Beta || id == CardId.Epsilon || id == CardId.Researcher || !p.Hand.Contains(CardId.Beta)))
                        yield return new Step(id, kind: ExecutorType.Summon);
            }
            if ((!p.Smith || p.Has(CardId.Ib)) && p.Hand.Contains(CardId.Cartorhyn) && p.Normal == 0 && !p.Used.Contains(CardId.Cartorhyn) &&
                p.Hand.Any(id => Warriors.Contains(id) || id == CardId.Researcher || id == CardId.Drought))
                yield return new Step(CardId.Cartorhyn);
            if (p.Has(CardId.Granite) && p.Active(CardId.Granite) && p.Overlay.Count > 0 && !p.Used.Contains(CardId.Granite) && p.Search)
            {
                int cost = (p.PlasmaFirst || p.Smith) && p.Overlay.Contains(CardId.Epsilon) ? CardId.Epsilon :
                    p.Overlay.Contains(CardId.SigmaPlus) ? CardId.SigmaPlus : p.Overlay[0];
                int pick = !p.Hand.Contains(CardId.Block) && !p.Grave.Contains(CardId.Block) ? CardId.Block :
                    !p.Hand.Contains(CardId.Omega) && !p.Grave.Contains(CardId.Omega) ? CardId.Omega :
                    !p.Hand.Contains(CardId.Beta) && p.Normal > 0 ? CardId.Beta : CardId.Researcher;
                if (p.Deck.Contains(pick))
                    yield return new Step(CardId.Granite, pick, cost);
            }
            if (!p.Smith && p.Active(CardId.Plasma) && !p.Used.Contains(-CardId.Plasma) && !p.Redirect && p.Deck.Contains(CardId.Tellusion) && room)
            {
                int pick = (p.Route == Path.Linear ? new[] { CardId.Epsilon, CardId.SigmaMinus, CardId.Beta, CardId.SigmaPlus, CardId.Omega } :
                    p.PlasmaFirst ? new[] { CardId.SigmaMinus, CardId.Epsilon, CardId.Beta, CardId.SigmaPlus, CardId.Omega } : Warriors).FirstOrDefault(p.Hand.Contains);
                if (pick != 0)
                    yield return new Step(CardId.Plasma, pick, CardId.Tellusion);
            }
            int linked = p.Route == Path.Linear ? CardId.Beta : p.Route == Path.Bonding ? CardId.Linear : CardId.Block;
            if (p.Active(CardId.Reprodocus) && !p.Used.Contains(CardId.Reprodocus) && p.Has(linked) &&
                (p.Links(CardId.Reprodocus) & (1 << p.Slot(linked))) != 0 &&
                (p.Route == Path.Linear || p.Has(CardId.Block) && (p.Route == Path.Bonding || p.Has(CardId.Omega))))
                yield return new Step(CardId.Reprodocus, linked);
            if (p.OwnLife > 2500 && p.Back > 0 && p.Grave.Contains(CardId.DragonsMind) && !p.Used.Contains(CardId.DragonsMind) &&
                !p.Mind && (p.Has(CardId.Tellusion) || p.Has(CardId.Block) && !p.Has(CardId.Reprodocus) && !p.Has(CardId.Sheep) && !p.Has(CardId.Researcher)))
                yield return new Step(CardId.DragonsMind);
            if (p.Direct && p.Active(CardId.Linear) && !p.Used.Contains(-CardId.Linear))
            {
                Body target = p.Board.Where(x => x.Id != 0 && x.Id != CardId.Linear &&
                    (x.Attribute == (int)CardAttribute.Earth || p.Active(CardId.Plasma))).OrderByDescending(x => x.Attack).FirstOrDefault();
                if (target.Attack > 0)
                    yield return new Step(CardId.Linear, target.Id);
            }
            if (!special)
                yield break;
            if (room && p.Hand.Contains(CardId.Linear) && !p.Used.Contains(CardId.Linear) && !p.Redirect && p.Access(CardId.SigmaPlus))
            {
                if (linear)
                    yield return new Step(CardId.Linear, CardId.Epsilon, CardId.SigmaPlus, kind: ExecutorType.SpSummon);
                if (p.Access(CardId.Beta) && (!p.Smith && p.Route != Path.Standard || !p.Access(CardId.Epsilon) || !p.Search || p.Tax > 0 || p.Remaining < 3))
                    yield return new Step(CardId.Linear, CardId.Beta, CardId.SigmaPlus, kind: ExecutorType.SpSummon);
            }
            if (p.Hand.Contains(CardId.SigmaMinus) && !p.Used.Contains(CardId.SigmaMinus) && p.Extra.Contains(CardId.Plasma) && !p.Has(CardId.Plasma))
            {
                if (p.Has(CardId.Beta))
                    yield return new Step(CardId.SigmaMinus, CardId.Plasma, CardId.Beta, 1);
                if (p.Route == Path.Linear && p.Has(CardId.Linear))
                    yield return new Step(CardId.SigmaMinus, CardId.Plasma, CardId.Linear, 1);
                if (room && p.Hand.Contains(CardId.Researcher) && (p.Route == Path.Bonding && p.Has(CardId.Beast) ||
                    p.Has(CardId.Beta) && p.Hand.Count(id => id == CardId.Researcher) >= 2))
                    yield return new Step(CardId.SigmaMinus, CardId.Plasma, CardId.Researcher);
                int spare = new[] { CardId.SigmaPlus, CardId.Epsilon, CardId.Omega, CardId.Tellusion, CardId.Beta, CardId.SigmaMinus }.FirstOrDefault(id =>
                    p.Hand.Count(x => x == id) > (id == CardId.SigmaMinus ? 1 : 0));
                if (room && spare != 0 && (!p.Has(CardId.Beta) || spare == CardId.SigmaPlus))
                    yield return new Step(CardId.SigmaMinus, CardId.Plasma, spare);
            }
            if (p.Back > 0 && room && p.Hand.Contains(CardId.Induction) && !p.Used.Contains(CardId.Induction) &&
                p.Board.Any(c => Warriors.Contains(c.Id)))
            {
                foreach (int id in new[] { CardId.Epsilon, CardId.Beta, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega }.Where(id => p.Deck.Contains(id) &&
                    !p.Board.Any(c => c.Name == id) && (!p.Used.Contains(id) || id == CardId.SigmaPlus)).Take(2))
                    yield return new Step(CardId.Induction, id);
            }
            if (p.Extra.Contains(CardId.Granite) && !p.Has(CardId.Granite) && p.Search && !p.Used.Contains(CardId.Granite))
            {
                int[] four = new[] { CardId.Epsilon, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega }.Where(id =>
                    p.Board.Any(c => c.Id == id && c.Level == 4 && !c.NoXyz)).Take(2).ToArray();
                if (four.Length == 2)
                    yield return new Step(CardId.Granite, four[0], four[1], kind: ExecutorType.SpSummon);
            }
            if (p.Route != Path.Standard && p.Extra.Contains(CardId.Reprodocus) && p.Has(CardId.Granite) && p.Has(CardId.Omega) &&
                p.Grave.Contains(CardId.Block) && p.Banish && p.Search && !p.Redirect && !p.EarthOnly)
                yield return new Step(CardId.Reprodocus, CardId.Granite, CardId.Omega, kind: ExecutorType.SpSummon);
            if (p.Route == Path.Standard && p.Extra.Contains(CardId.Reprodocus) && p.Has(CardId.Granite) && p.Has(CardId.Linear) && p.Hand.Contains(CardId.Block) &&
                (p.Grave.Contains(CardId.Omega) || p.Hand.Contains(CardId.Omega)) && p.Extra.Contains(CardId.Curious) &&
                p.Banish && p.Search && !p.Redirect && !p.EarthOnly)
                yield return new Step(CardId.Reprodocus, CardId.Linear, CardId.Granite, kind: ExecutorType.SpSummon);
            if (room && (!p.Smith || !p.Has(CardId.Granite) && !p.Extra.Contains(CardId.Sequence)) && !p.Has(CardId.Omega) && !p.Used.Contains(CardId.Omega) && (p.Grave.Contains(CardId.Omega) || p.Hand.Contains(CardId.Omega)) &&
                p.Hand.Contains(CardId.Block) && !p.Redirect && !p.Has(CardId.Block))
                yield return new Step(CardId.Omega, CardId.Block);
            if (room && !p.Has(CardId.Block) && (!p.Smith || p.Has(CardId.Moon) || p.Has(CardId.Dogurad) ||
                p.Has(CardId.Engraver) && p.Extra.Contains(CardId.Sequence)) && (p.Route != Path.Standard || !p.Has(CardId.Reprodocus) || p.Has(CardId.Omega)) &&
                (!p.Has(CardId.Sheep) || p.Has(CardId.Beast) || !p.Hand.Contains(CardId.Researcher)) &&
                (p.Route != Path.Standard || !p.Has(CardId.Curious) || !p.Has(CardId.Plasma) && !p.Hand.Contains(CardId.Beta)))
            {
                int[] fuel = BlockPayment(p);
                if (fuel != null)
                    yield return new Step(CardId.Block, fuel[0], fuel[1], fuel[2], ExecutorType.SpSummon);
            }
            int third = p.Route == Path.Standard ? CardId.Omega : linked;
            if (p.Extra.Contains(CardId.Curious) && CanLinkCurious(p, p.Slot(CardId.Reprodocus), p.Slot(CardId.Block), p.Slot(third)))
                yield return new Step(CardId.Curious, CardId.Reprodocus, CardId.Block, third, ExecutorType.SpSummon);
            if (p.Route == Path.Linear && p.Has(CardId.Block) && p.Has(CardId.Curious) && p.Extra.Contains(CardId.Sheep))
                yield return new Step(CardId.Sheep, CardId.Curious, CardId.Block, kind: ExecutorType.SpSummon);
            if (p.Extra.Contains(CardId.Sheep) && p.Has(CardId.Curious) && p.Has(CardId.Plasma))
            {
                if (p.PlasmaFirst && p.Route != Path.Bonding)
                {
                    int mat = new[] { CardId.SigmaMinus, CardId.Epsilon, CardId.Beta }.FirstOrDefault(p.Has);
                    if (mat != 0 && p.Hand.Contains(CardId.Researcher))
                        yield return new Step(CardId.Sheep, CardId.Curious, mat, kind: ExecutorType.SpSummon);
                }
                else if (p.Has(CardId.Beast) && bond)
                    yield return new Step(CardId.Sheep, CardId.Curious, CardId.Plasma, kind: ExecutorType.SpSummon);
            }
            if (!waitingSheep && (!p.Smith || p.Has(CardId.Beta) || !p.Has(CardId.Sheep) && !p.Has(CardId.Sequence)) && room && p.Hand.Contains(CardId.Researcher) && !p.Used.Contains(CardId.Researcher) && !p.Has(CardId.Researcher) &&
                p.Board.Any(c => c.Id != CardId.Researcher && c.Race == (int)CardRace.Rock))
                yield return new Step(CardId.Researcher);
            if (p.Extra.Contains(CardId.Beast) && !p.Has(CardId.Beast) && Tune(p, CardId.Beta, 5) &&
                (!p.Smith || !p.Deck.Contains(CardId.Canceller) || !p.Hand.Contains(CardId.Cartorhyn) || !p.Extra.Contains(CardId.Ib)))
                yield return new Step(CardId.Beast, CardId.Researcher, CardId.Beta, kind: ExecutorType.SpSummon);
            if (p.Route == Path.SmithLinear && room && bond && !p.Used.Contains(-CardId.Bonding) && p.Extra.Contains(CardId.Flux) &&
                p.Has(CardId.Plasma) && p.FromGrave(CardId.Linear) && p.FromGrave(CardId.Cartorhyn))
                yield return new Step(CardId.Bonding, CardId.Flux, CardId.Linear, CardId.Cartorhyn);
            if ((!p.Smith || !p.Has(CardId.Sheep)) && bond && !p.Used.Contains(-CardId.Bonding) && p.Extra.Contains(CardId.Flux) && !p.Has(CardId.Flux) && room &&
                (p.Has(CardId.Sheep) || !p.Has(CardId.Curious) && !p.Has(CardId.Reprodocus) && !p.Hand.Contains(CardId.Beta)))
            {
                int big = (p.Route == Path.Bonding ? new[] { CardId.Plasma, CardId.Linear } : new[] { CardId.Linear, CardId.Plasma, CardId.Tellusion }).FirstOrDefault(p.FromGrave);
                int small = (p.Route == Path.Bonding ? new[] { CardId.SigmaPlus, CardId.Epsilon } :
                    new[] { CardId.Beta, CardId.Epsilon, CardId.Granite, CardId.Omega }).FirstOrDefault(p.FromGrave);
                if (big != 0 && small != 0)
                    yield return new Step(CardId.Bonding, CardId.Flux, big, small);
            }
            if (!p.Smith && p.Extra.Contains(CardId.Dogurad) && p.Has(CardId.Sheep))
            {
                if (p.Has(CardId.Plasma) && (p.Has(CardId.Flux) || p.Route == Path.Linear && p.Has(CardId.Beast)))
                    yield return new Step(CardId.Dogurad, CardId.Sheep, CardId.Plasma, kind: ExecutorType.SpSummon);
                if (p.Has(CardId.Block) && (!p.Has(CardId.Flux) || !p.Has(CardId.Researcher)))
                    yield return new Step(CardId.Dogurad, CardId.Sheep, CardId.Block, kind: ExecutorType.SpSummon);
            }
            if (p.Extra.Contains(CardId.Baronne) && Tune(p, CardId.Block, 10))
                yield return new Step(CardId.Baronne, CardId.Researcher, CardId.Block, kind: ExecutorType.SpSummon);
            if (!waitingSheep && room && p.Banish && p.Grave.Contains(CardId.Tellusion) && !p.Has(CardId.Tellusion) &&
                (p.Hand.Contains(CardId.SigmaPlus) || p.Grave.Contains(CardId.SigmaPlus)) && (p.Hand.Contains(CardId.SigmaMinus) || p.Grave.Contains(CardId.SigmaMinus)))
                yield return new Step(CardId.Tellusion, CardId.SigmaPlus, CardId.SigmaMinus, kind: ExecutorType.SpSummon);
            if (room && p.Active(CardId.Researcher) && !p.Used.Contains(-CardId.Researcher) && p.Deck.Count >= 5)
                yield return new Step(-CardId.Researcher);
        }

        private static void ResolveWarrior(Position p, int id)
        {
            if (id == CardId.Beta && p.Search && p.Used.Add(CardId.Beta))
            {
                int next = (p.Route == Path.SmithLinear && p.Has(CardId.Sheep) ? new[] { CardId.Omega, CardId.SigmaMinus, CardId.Epsilon } :
                    p.Route == Path.Bonding ? new[] { CardId.Epsilon, CardId.SigmaMinus, CardId.Omega, CardId.SigmaPlus } :
                    new[] { CardId.SigmaMinus, CardId.Epsilon, CardId.Omega, CardId.SigmaPlus }).FirstOrDefault(p.Deck.Contains);
                if (next != 0) p.Fetch(next);
            }
            if (id == CardId.SigmaMinus && !p.Grave.Contains(CardId.Tellusion) && !p.Redirect && p.Used.Add(-CardId.SigmaMinus))
                p.Mill(CardId.Tellusion);
            if (id != CardId.Epsilon || p.Redirect || !p.Used.Add(CardId.Epsilon))
                return;
            int sent = new[] { p.Route == Path.SmithLinear ? CardId.Beta : p.Grave.Contains(CardId.SigmaPlus) ? CardId.Omega : CardId.SigmaPlus, CardId.Omega, CardId.SigmaMinus }.FirstOrDefault(p.Deck.Contains);
            if (sent == 0 || !p.Mill(sent))
                return;
            p.Board[p.Slot(CardId.Epsilon)].Name = sent;
            if (p.Free == 0 || p.Remaining == 0)
                return;
            int revive = (p.Route == Path.Linear ? new[] { CardId.SigmaMinus, CardId.SigmaPlus, CardId.Beta, CardId.Omega } :
                new[] { CardId.SigmaPlus, CardId.Beta, CardId.SigmaMinus, CardId.Omega }).FirstOrDefault(x => p.Grave.Contains(x) &&
                !p.Board.Any(c => c.Name == x));
            if (revive != 0 && p.Place(revive) >= 0)
            {
                p.Grave.Remove(revive);
                ResolveWarrior(p, revive);
            }
        }

        private static bool Recover(Position p, int id)
        {
            if (p.Free <= 0 || p.Remaining == 0 || !p.Grave.Contains(id) || p.Place(id) < 0)
                return false;
            p.Grave.Remove(id);
            if (Warriors.Contains(id))
                ResolveWarrior(p, id);
            return true;
        }

        private static IEnumerable<int[]> Packets(bool plasma, Path path, bool spentBeta)
        {
            if (path == Path.SmithLinear || path == Path.SmithBeta)
                yield return new[] { CardId.SigmaMinus, CardId.Researcher, CardId.Cartorhyn };
            if (path == Path.Standard && !plasma && spentBeta)
                yield return new[] { CardId.SigmaMinus, CardId.Researcher, CardId.Researcher };
            if (path == Path.Linear)
                yield return new[] { CardId.Drought, CardId.Researcher, CardId.Cartorhyn };
            if (path == Path.Bonding)
                yield return new[] { CardId.SigmaMinus, CardId.Researcher, CardId.Researcher };
            int[] linear = { CardId.Beta, CardId.Beta, CardId.Researcher };
            int[] beta = { CardId.SigmaMinus, CardId.Researcher, CardId.Cartorhyn };
            yield return plasma ? beta : linear;
            yield return new[] { CardId.SigmaMinus, CardId.Researcher, CardId.Researcher };
            yield return plasma ? linear : beta;
            yield return new[] { CardId.Epsilon, CardId.Researcher, CardId.Cartorhyn };
            yield return new[] { CardId.SigmaMinus, CardId.Epsilon };
        }

        private static void BlockTrigger(Position p)
        {
            if (p.Redirect || !p.Search || !p.Used.Add(CardId.Block))
                return;
            foreach (int[] packet in Packets(p.Has(CardId.Plasma), p.Route, p.Has(CardId.Beta) && p.Normal == 0))
            {
                if (!packet.All(id => p.Deck.Count(x => x == id) >= packet.Count(x => x == id)))
                    continue;
                foreach (int id in packet) p.Fetch(id);
                break;
            }
        }

        private static bool RemoveCost(Position p, int id)
        {
            if (!(id < 0 ? p.Hand.Remove(-id) : p.Grave.Remove(id)))
                return false;
            p.Removed.Add(Math.Abs(id));
            return true;
        }

        private static Position Apply(Position initial, Step step)
        {
            var p = initial.Copy();
            int id = step.Source;
            if (step.Kind == ExecutorType.Summon)
            {
                if (!p.Hand.Remove(id) || p.Place(id, normal: true) < 0)
                    return null;
                p.Normal--;
                ResolveWarrior(p, id);
                return p;
            }
            if (step.Kind == ExecutorType.SpSummon)
            {
                int slot;
                switch (id)
                {
                    case CardId.Linear:
                        if (!p.Hand.Remove(id) || !p.Cost(step.Pick) || !p.Cost(step.Cost) ||
                            p.Place(id, fromHand: true) < 0)
                            return null;
                        p.Used.Add(id);
                        p.PlasmaFirst = p.Has(CardId.Plasma);
                        if (p.Used.Add(CardId.SigmaPlus))
                            Recover(p, step.Pick);
                        return p;
                    case CardId.Block:
                        bool fromHand = !p.Grave.Remove(CardId.Block);
                        if (fromHand && !p.Hand.Remove(CardId.Block) || !RemoveCost(p, step.Pick) ||
                            !RemoveCost(p, step.Cost) || !RemoveCost(p, step.Second) ||
                            p.Place(id, fromHand: fromHand) < 0)
                            return null;
                        return p;
                    case CardId.Tellusion:
                        if (!p.Grave.Remove(id) || !RemoveCost(p, p.Grave.Contains(CardId.SigmaPlus) ? CardId.SigmaPlus : -CardId.SigmaPlus) ||
                            !RemoveCost(p, p.Grave.Contains(CardId.SigmaMinus) ? CardId.SigmaMinus : -CardId.SigmaMinus) || p.Place(id) < 0)
                            return null;
                        return p;
                    default:
                        foreach (int mat in new[] { step.Pick, step.Cost, step.Second })
                        {
                            if (mat == 0) continue;
                            slot = p.Slot(mat);
                            if (slot < 0) return null;
                            p.Pay(slot, id == CardId.Granite || id == CardId.Caesar);
                        }
                        if (!p.Extra.Remove(id) || (slot = p.Place(id)) < 0)
                            return null;
                        if (id == CardId.Ib && p.Used.Add(id)) p.Fetch(CardId.Succession);
                        if (id == CardId.Riser && !p.Redirect && p.Used.Add(id) && p.Mill(CardId.Canceller))
                            p.Board[slot].Level -= Project(CardId.Canceller).Level;
                        if (id == CardId.Curious && !p.Redirect && p.Used.Add(CardId.Curious))
                        {
                            // Block is CL1. Only the chosen send is known, never
                            // assume that any particular card will be in the next three.
                            if (p.Route != Path.Bonding || !p.Mill(CardId.Drought))
                                if (!p.Mill(CardId.DragonsMind)) p.Mill(CardId.Tellusion);
                            p.HiddenMills += 3;
                        }
                        if (step.Pick == CardId.Block || step.Cost == CardId.Block)
                            BlockTrigger(p);
                        if (id == CardId.Baronne && p.Route == Path.Bonding && p.Active(CardId.Sheep) && p.Has(CardId.Flux) &&
                            (p.Links(CardId.Sheep) & (1 << slot)) != 0 && (p.Links(CardId.Sheep) & (1 << p.Slot(CardId.Flux))) != 0 &&
                            p.Used.Add(CardId.Sheep))
                            Recover(p, CardId.Drought);
                        if (id == CardId.Dogurad && !p.Redirect && p.Used.Add(CardId.Dogurad))
                        {
                            int boost = new[] { CardId.Block, CardId.Tellusion, CardId.Plasma, CardId.Granite }.FirstOrDefault(p.Grave.Contains);
                            if (boost != 0) p.Board[slot].Attack += Project(boost).Attack;
                        }
                        return p;
                }
            }

            switch (id)
            {
                case CardId.Requiem:
                    p.Pay(p.Slot(id));
                    bool deck = p.Deck.Remove(CardId.Engraver);
                    if (!deck && !p.Hand.Remove(CardId.Engraver) || p.Place(CardId.Engraver, fromHand: !deck, deck: deck) < 0)
                        return null;
                    p.Used.Add(id);
                    break;
                case CardId.Sequence:
                    if (!p.Extra.Remove(CardId.Lacrima) || !p.Grave.Remove(step.Cost) || !p.Grave.Remove(step.Second) ||
                        p.Place(CardId.Lacrima) < 0) return null;
                    p.Extra.Add(step.Cost);
                    p.Extra.Add(step.Second);
                    p.Used.Add(id);
                    if (p.Used.Add(CardId.Lacrima)) Recover(p, CardId.Engraver);
                    break;
                case CardId.Engraver:
                    if (!p.Grave.Remove(step.Pick) || !Recover(p, id)) return null;
                    p.Extra.Add(step.Pick);
                    p.Used.Add(id);
                    if (p.Active(CardId.Sheep) && p.Has(CardId.Lacrima) && (p.Links(CardId.Sheep) & (1 << p.Slot(CardId.Lacrima))) != 0 &&
                        (p.Links(CardId.Sheep) & (1 << p.Slot(id))) != 0 && p.Used.Add(CardId.Sheep))
                        Recover(p, CardId.Beta);
                    break;
                case -CardId.Cartorhyn:
                    if (!Recover(p, CardId.Cartorhyn)) return null;
                    p.Board[p.Slot(CardId.Cartorhyn)].Redirect = true;
                    p.Used.Add(id);
                    break;
                case CardId.Succession:
                    if (!p.Hand.Remove(id) || !Recover(p, step.Pick)) return null;
                    p.Send(id);
                    p.Used.Add(id);
                    break;
                case CardId.Bonding:
                    if (!p.Hand.Remove(id)) return null;
                    p.Send(id);
                    if (step.Pick != CardId.Flux)
                    {
                        if (!p.Fetch(step.Pick)) return null;
                        p.Used.Add(id);
                        break;
                    }
                    p.Used.Add(-id);
                    foreach (int mat in new[] { step.Cost, step.Second })
                    {
                        if (!p.Removed.Remove(mat) && !p.Grave.Remove(mat)) return null;
                        (ExtraList.Contains(mat) ? p.Extra : p.Deck).Add(mat);
                    }
                    if (!p.Extra.Remove(CardId.Flux)) return null;
                    int flux = p.Place(CardId.Flux);
                    if (flux < 0) return null;
                    if (p.Route != Path.Bonding && (p.Links(CardId.Sheep) & (1 << flux)) != 0 && p.Active(CardId.Sheep) && p.Used.Add(CardId.Sheep))
                        Recover(p, CardId.Researcher);
                    if (p.Route == Path.SmithLinear && p.Used.Add(CardId.Flux)) Recover(p, CardId.SigmaMinus);
                    else if (p.Used.Add(CardId.Flux) && (p.Route == Path.Bonding || !Recover(p, CardId.Plasma))) Recover(p, CardId.Researcher);
                    break;
                case CardId.Induction:
                    if (!p.Hand.Remove(id) || !p.Deck.Remove(step.Pick) || p.Place(step.Pick, deck: true) < 0)
                        return null;
                    p.Send(id);
                    p.Used.Add(id);
                    p.Protected = true;
                    ResolveWarrior(p, step.Pick);
                    break;
                case CardId.Granite:
                    if (!p.Overlay.Remove(step.Cost) || !p.Fetch(step.Pick)) return null;
                    p.Send(step.Cost);
                    p.Used.Add(id);
                    break;
                case CardId.Omega:
                    bool hand = !p.Grave.Remove(id);
                    if (hand && !p.Hand.Remove(id) || !p.Hand.Remove(step.Pick)) return null;
                    p.Send(step.Pick);
                    int omega = p.Place(id, fromHand: hand);
                    if (omega < 0) return null;
                    p.Board[omega].Redirect = true;
                    p.Used.Add(id);
                    break;
                case CardId.Reprodocus:
                    p.Used.Add(id);
                    for (int i = 0; i < 5; i++)
                        if (p.Board[i].Id != 0 && (p.Links(id) & (1 << i)) != 0)
                            p.Board[i].Race = (int)CardRace.CreatorGod;
                    break;
                case CardId.SigmaMinus:
                    if (!p.Hand.Remove(id) || !p.Extra.Remove(CardId.Plasma)) return null;
                    p.Send(id);
                    if (step.Second == 1) p.Pay(p.Slot(step.Cost));
                    else
                    {
                        if (!p.Hand.Remove(step.Cost)) return null;
                        p.Send(step.Cost);
                    }
                    if (p.Place(CardId.Plasma) < 0) return null;
                    p.Used.Add(id);
                    if (p.Used.Add(CardId.Plasma) && !p.Fetch(CardId.Bonding)) p.Fetch(CardId.Induction);
                    if (step.Cost == CardId.SigmaPlus && !p.Redirect && p.Used.Add(CardId.SigmaPlus))
                        Recover(p, CardId.SigmaMinus);
                    break;
                case CardId.Plasma:
                    if (!p.Mill(CardId.Tellusion) || !p.Hand.Remove(step.Pick) || p.Place(step.Pick, normal: true) < 0)
                        return null;
                    p.Used.Add(-CardId.Plasma);
                    ResolveWarrior(p, step.Pick);
                    break;
                case CardId.Researcher:
                    int researcher = p.Place(id, fromHand: true);
                    if (researcher < 0 || !p.Hand.Remove(id)) return null;
                    p.Used.Add(id);
                    if (p.Has(CardId.Plasma) && p.Active(CardId.Sheep) && (p.Links(CardId.Sheep) & (1 << researcher)) != 0 &&
                        (p.Links(CardId.Sheep) & (1 << p.Slot(CardId.Plasma))) != 0 && p.Used.Add(CardId.Sheep))
                        Recover(p, CardId.Beta);
                    break;
                case -CardId.Researcher:
                    p.Used.Add(id);
                    p.DrawPending = true;
                    break;
                case CardId.Cartorhyn:
                    if (!p.Hand.Remove(id)) return null;
                    p.Send(id);
                    p.Used.Add(id);
                    p.Normal++;
                    break;
                case CardId.DragonsMind:
                    if (!p.Grave.Remove(id)) return null;
                    p.Back--;
                    p.OwnLife -= 2500;
                    p.Used.Add(id);
                    p.Mind = true;
                    break;
                case CardId.Linear:
                    p.Board[p.Slot(CardId.Linear)].Attack += p.Board[p.Slot(step.Pick)].Attack / 2;
                    p.Used.Add(-CardId.Linear);
                    break;
                default:
                    return null;
            }
            return p;
        }

        private static int Evaluate(Position p)
        {
            // Against Fuwalos on the opening board, prefer hand and graveyard
            // extensions to trading several draws for an extra interruption.
            int drawCost = p.DeckTax > 0 && p.Threats == 0 && !p.Direct && p.Route == Path.Standard ? 135 : 56;
            int value = p.Hand.Count * 5 - p.Paid * drawCost - p.Exposure * 2;
            if (p.Active(CardId.Tellusion)) value += 103 + (p.Active(CardId.Plasma) ? 18 : 0);
            if (p.Active(CardId.Drought)) value += 134;
            if (p.Smith)
            {
                if (p.Active(CardId.Caesar)) value += 145;
                if (p.Active(CardId.Canceller)) value += 126;
                if (p.Active(CardId.Riser) && p.Grave.Contains(CardId.Canceller)) value += 40;
                if (p.Active(CardId.Lacrima)) value += 28;
                if (p.Active(CardId.Sequence)) value += 17;
                if (p.Hand.Contains(CardId.Succession) && p.Grave.Contains(CardId.Canceller)) value += 24;
            }
            if (p.Active(CardId.Baronne)) value += 127;
            if (p.Active(CardId.Beast)) value += 110;
            if (p.Active(CardId.Dogurad)) value += 81;
            if (p.Active(CardId.Flux)) value += 103;
            if (p.Active(CardId.Omega)) value += 38;
            if (p.Active(CardId.Plasma)) value += 28;
            if (p.Active(CardId.Block)) value += 30;
            if (p.Active(CardId.Curious)) value += 33;
            if (p.Active(CardId.Sheep)) value += 14;
            if (p.Active(CardId.Reprodocus) && p.Has(CardId.Block)) value += 18;
            if (p.Active(CardId.Granite)) value += p.Used.Contains(CardId.Granite) ? 13 : 20;
            if (p.Active(CardId.Beta)) value += 16;
            if (p.Mind && (p.Has(CardId.Tellusion) || p.Has(CardId.Block))) value += 66;
            if (p.Protected) value += 6;
            if (p.DrawPending) value += 7;
            if (p.Hand.Contains(CardId.Block) && !p.Redirect) value += 14;
            if (p.Hand.Contains(CardId.Bonding)) value += 10;
            if (p.Grave.Contains(CardId.Tellusion) && p.Banish) value += 9;
            if (p.Hand.Contains(CardId.Researcher) && !p.Used.Contains(CardId.Researcher)) value += 10;
            if (p.Deck.Count - p.HiddenMills < 4) value -= 67;
            if (p.Threats > 0) value += (p.Active(CardId.Baronne) ? 37 : 0) + (p.Active(CardId.Flux) ? 22 : 0);
            int damage = p.Board.Where(x => x.Id != 0 && !x.Spent).Sum(x => x.Attack);
            value += Math.Min(75, damage / 180);
            if (p.Direct && damage >= p.Life)
                value += 1000;
            return value;
        }

        private static int Priority(Position p, Step step)
        {
            int id = step.Source;
            if (p.Tax > 0 || p.DeckTax > 0)
                return step.Kind == ExecutorType.Summon && id == CardId.Beta ? 18 : 0;
            // Keep the normal summon for after Curious. Block can still
            // search two Betas and Researcher while the first Beta is held.
            if (p.Route == Path.Standard && !p.PlasmaFirst && !p.Direct && p.Search && !p.Redirect &&
                p.Banish && !p.EarthOnly && p.Remaining >= 4 && !p.Has(CardId.Plasma) &&
                p.Extra.Contains(CardId.Plasma) && p.Deck.Contains(CardId.Tellusion))
            {
                if (id == CardId.Beta && step.Kind == ExecutorType.Summon && p.Extra.Contains(CardId.Curious) &&
                    p.Deck.Count(x => x == CardId.Beta) >= 2 && p.Deck.Contains(CardId.Researcher) &&
                    (p.Deck.Contains(CardId.Block) || p.Hand.Contains(CardId.Block) || p.Has(CardId.Block)) &&
                    (p.Has(CardId.Reprodocus) || p.Has(CardId.Linear) && p.Extra.Contains(CardId.Reprodocus) &&
                    (p.Has(CardId.Granite) || p.Extra.Contains(CardId.Granite) && p.Has(CardId.Epsilon) && p.Has(CardId.SigmaPlus))))
                    return -90;
                if (p.Has(CardId.Curious) && p.Has(CardId.Beta) && id == CardId.SigmaMinus &&
                    step.Kind == ExecutorType.Activate && step.Cost == CardId.Beta)
                    return 100;
            }
            if (p.Smith)
            {
                // Both packages still admit a short Beast line if a search,
                // the Fiend link or the Riser send has been interrupted.
                bool beta = p.Route == Path.SmithBeta;
                if (id == CardId.Linear && step.Kind == ExecutorType.SpSummon) return step.Pick == CardId.Epsilon ? 95 : 0;
                if (id == CardId.Beta && beta) return 86;
                if (id == CardId.Bonding && step.Pick == CardId.Linear) return 70;
                if (id == CardId.Bonding && step.Pick == CardId.Flux) return p.Has(CardId.Riser) ? 76 : 0;
                if (id == CardId.Granite) return 88;
                if (id == CardId.Moon || id == CardId.Sequence || id == CardId.Sheep) return 95;
                if (id == CardId.Block && p.Has(CardId.Moon)) return 96;
                if (id == CardId.Block && p.Has(CardId.Dogurad)) return 90;
                if (id == CardId.Requiem || id == CardId.Engraver || id == CardId.Caesar) return 76;
                if (id == CardId.Researcher && step.Kind == ExecutorType.Activate && p.Has(CardId.Caesar)) return 80;
                if (id == CardId.Ib) return 92;
                if (id == CardId.Cartorhyn || id == -CardId.Cartorhyn) return p.Has(CardId.Ib) ? 71 : 0;
                if (id == CardId.Riser) return 80;
                if (id == CardId.Dogurad) return p.Has(CardId.Riser) ? 77 : -12;
                if (id == CardId.SigmaMinus && step.Kind == ExecutorType.Activate)
                    return beta && step.Cost == CardId.Beta || !beta && step.Cost == CardId.Omega && p.Has(CardId.Riser) ? 80 : -22;
                if (id == CardId.Baronne) return 74;
                if (id == CardId.SigmaMinus && beta && p.Has(CardId.Baronne)) return 72;
                if (id == CardId.Tellusion && p.Has(CardId.Baronne)) return 68;
                if (id == CardId.Succession && p.Has(CardId.Tellusion)) return 66;
                if (id == CardId.Beast && p.Deck.Contains(CardId.Canceller) && p.Hand.Contains(CardId.Cartorhyn)) return -25;
            }
            if (p.Route == Path.Linear || p.Route == Path.Bonding)
            {
                if (id == CardId.Linear && step.Kind == ExecutorType.SpSummon) return step.Pick == CardId.Beta ? 100 : 0;
                if (id == CardId.Omega && p.Has(CardId.Granite)) return 65;
                if (id == CardId.Reprodocus && step.Kind == ExecutorType.Activate && p.Route == Path.Linear) return 69;
                if (id == CardId.Curious) return 72;
                if (id == CardId.Sheep && p.Has(CardId.Curious) && p.Has(CardId.Block)) return 70;
                if (id == CardId.Block && p.Route == Path.Linear && p.Has(CardId.Curious)) return 96;
                if (p.Route == Path.Linear && p.Has(CardId.Curious) && p.Has(CardId.Plasma) && p.Has(CardId.Block) &&
                    p.Hand.Contains(CardId.Researcher) && id == CardId.Researcher) return -65;
                if (id == CardId.Drought) return 67;
                if (id == CardId.SigmaMinus && step.Kind == ExecutorType.Activate) return step.Cost == CardId.Linear || step.Cost == CardId.Researcher ? 71 : 0;
                if (id == CardId.Bonding && step.Pick == CardId.Epsilon) return 65;
                if (p.Route == Path.Bonding)
                {
                    if (id == CardId.Epsilon && !p.Has(CardId.Granite)) return 60;
                    if (id == CardId.Researcher && p.Has(CardId.Curious) && p.Has(CardId.Beta)) return 75;
                    if (id == CardId.Block && p.Has(CardId.Sheep)) return 68;
                    if (id == CardId.Dogurad && !p.Has(CardId.Baronne)) return -60;
                }
            }
            if (step.Kind == ExecutorType.Summon)
                return id == CardId.Beta ? 46 : id == CardId.Epsilon ? 9 : id == CardId.Researcher ? 5 : 2;
            if (step.Kind == ExecutorType.SpSummon)
            {
                switch (id)
                {
                    case CardId.Linear: return step.Pick == CardId.Epsilon ? 56 : 18;
                    case CardId.Granite: return 41;
                    case CardId.Reprodocus: return 48;
                    case CardId.Curious: return 69;
                    case CardId.Sheep: return 57;
                    case CardId.Beast: return 60;
                    case CardId.Dogurad: return 50;
                    case CardId.Baronne: return 48;
                    case CardId.Tellusion: return 12;
                    case CardId.Block: return p.Has(CardId.Reprodocus) ? 39 : p.Has(CardId.Sheep) && p.Has(CardId.Beast) && p.Has(CardId.Plasma) ? 36 :
                    p.Has(CardId.Dogurad) && p.Has(CardId.Researcher) ? 38 : 6;
                }
            }
            switch (id)
            {
                case CardId.Bonding: return step.Pick == CardId.Linear ? 35 : step.Pick == CardId.Flux && p.Has(CardId.Sheep) ? 42 : 13;
                case CardId.Granite: return 49;
                case CardId.Reprodocus: return 46;
                case CardId.SigmaMinus: return step.Cost == CardId.Beta ? 43 : 24;
                case CardId.Plasma: return p.Hand.Contains(CardId.Linear) && !p.Used.Contains(CardId.Linear) ? -14 : 45;
                case CardId.Omega: return p.Has(CardId.Reprodocus) ? 58 : 2;
                case CardId.Researcher: return p.Has(CardId.Beta) || p.Has(CardId.Sheep) ? 31 : 1;
                case CardId.DragonsMind: return 21;
                case CardId.Induction: return 11;
                case CardId.Linear: return 4;
                default: return 0;
            }
        }

        private static long OfferKey(ExecutorType kind, int source)
        {
            return ((long)kind << 32) | (uint)source;
        }

        private static Forecast Search(Position root, HashSet<long> offers, Stopwatch clock, CancellationToken token)
        {
            const int width = 10, nodeLimit = 780;
            int depthLimit = root.Smith ? 32 : 23;
            var frontier = new List<Forecast> { new Forecast { Last = root } };
            var best = new Forecast { Score = Evaluate(root), Last = root };
            bool matched = false;
            int nodes = 0;
            for (int depth = 0; depth < depthLimit && frontier.Count != 0; ++depth)
            {
                var next = new List<Forecast>();
                foreach (Forecast parent in frontier)
                {
                    if (parent.Last.DrawPending) continue;
                    foreach (Step step in Expand(parent.Last))
                    {
                        if (depth == 0 && !offers.Contains(step.Key))
                            continue;
                        if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMilliseconds)
                            return null;
                        if (++nodes > nodeLimit)
                            return best;
                        matched = true;
                        Position after = Apply(parent.Last, step);
                        if (after == null || after.Free < 0 || after.Remaining < 0 || after.Back < 0)
                            continue;
                        var line = new Forecast
                        {
                            First = depth == 0 ? step : parent.First, Last = after, After = depth == 0 ? after : parent.After,
                            Rank = depth == 0 ? Priority(root, step) : parent.Rank
                        };
                        line.Score = Evaluate(after) - depth + line.Rank;
                        if (line.Score > best.Score)
                            best = line;
                        int index = next.FindIndex(x => x.Score < line.Score);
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
            if (card.Location == CardLocation.Hand && Bot.Hand.Contains(card))
            {
                if (type == ExecutorType.Summon && (Warriors.Contains(id) || id == CardId.Researcher || _variant && id == CardId.Drought))
                    return id;
                if (type == ExecutorType.SpSummon && (id == CardId.Linear || id == CardId.Block && !Grave(CardId.Block)))
                    return id;
                if (type == ExecutorType.Activate && (((id == CardId.Induction || _fiendsmith && id == CardId.Succession) && desc == 0) ||
                    card.IsCode(CardId.SigmaMinus, CardId.Researcher, CardId.Bonding, CardId.Cartorhyn, CardId.Omega) && desc == Util.GetStringId(id, 0) &&
                    (id != CardId.Omega || !Grave(CardId.Omega))))
                    return id;
            }
            if (card.Location == CardLocation.Extra && Bot.ExtraDeck.Contains(card) &&
                type == ExecutorType.SpSummon && (card.IsCode(CardId.Granite, CardId.Reprodocus, CardId.Curious, CardId.Sheep, CardId.Beast, CardId.Baronne, CardId.Dogurad) ||
                _fiendsmith && card.IsCode(CardId.Moon, CardId.Requiem, CardId.Sequence, CardId.Caesar, CardId.Ib, CardId.Riser)))
                return id;
            if (card.Location == CardLocation.Grave && Bot.Graveyard.Contains(card))
            {
                if (_fiendsmith && type == ExecutorType.Activate)
                {
                    if (id == CardId.Cartorhyn && desc == Util.GetStringId(id, 1)) return -id;
                    if (id == CardId.Engraver && desc == Util.GetStringId(id, 2)) return id;
                }
                if (type == ExecutorType.SpSummon && card.IsCode(CardId.Tellusion, CardId.Block))
                    return id;
                if (type == ExecutorType.Activate && (id == CardId.Omega && desc == Util.GetStringId(id, 0) ||
                    id == CardId.DragonsMind && (desc == 0 || desc == Util.GetStringId(id, 1))))
                    return id;
            }
            if (type == ExecutorType.Activate && card.Location == CardLocation.MonsterZone &&
                Bot.MonsterZone.Contains(card) && card.IsFaceup())
            {
                if (_fiendsmith && card.IsCode(CardId.Requiem, CardId.Sequence) && desc == Util.GetStringId(id, 0)) return id;
                if (card.IsCode(CardId.Linear, CardId.Granite, CardId.Reprodocus) && desc == Util.GetStringId(id, 0)) return id;
                if (card.IsCode(CardId.Plasma, CardId.Researcher) && desc == Util.GetStringId(id, 1)) return id == CardId.Researcher ? -id : id;
            }
            return 0;
        }

        private static bool AsExpected(Position expected, Position observed)
        {
            return expected.Normal == observed.Normal && expected.Search == observed.Search &&
                expected.Banish == observed.Banish && expected.Redirect == observed.Redirect &&
                expected.Free == observed.Free && expected.Back == observed.Back && expected.Tax == observed.Tax &&
                expected.HandTax == observed.HandTax && expected.DeckTax == observed.DeckTax &&
                expected.OwnLife == observed.OwnLife && expected.Life == observed.Life &&
                expected.Board.Select(c => c.Id).SequenceEqual(observed.Board.Select(c => c.Id)) &&
                expected.Board.Select(c => c.Race).SequenceEqual(observed.Board.Select(c => c.Race)) &&
                expected.Hand.OrderBy(id => id).SequenceEqual(observed.Hand.OrderBy(id => id)) &&
                expected.Grave.OrderBy(id => id).SequenceEqual(observed.Grave.OrderBy(id => id)) &&
                expected.Removed.OrderBy(id => id).SequenceEqual(observed.Removed.OrderBy(id => id));
        }

        private bool Usable(ClientCard card)
        {
            return !DefaultCheckWhetherCardIsNegated(card) && (!card.IsSpell() || card.Location == CardLocation.Grave
                || !DefaultCheckWhetherSpellActivateWillBeNegated(card));
        }

        private void AddOffer(HashSet<long> offers, ExecutorType kind, ClientCard card)
        {
            int id = Describe(kind, card, 0);
            if (id != 0)
                offers.Add(OfferKey(kind, id));
        }

        private Forecast ChooseLine(MainPhase main)
        {
            var clock = Stopwatch.StartNew();
            // A new menu supersedes all previous selections even if the
            // shared search gate times out before a position is captured.
            Position expected = _prediction;
            _prediction = null;
            _source = null;
            _committed = default(Step);
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_disconnect.Token))
            {
                budget.CancelAfter(BudgetMilliseconds);
                bool entered = false;
                try
                {
                    entered = SearchSlots.Wait(Math.Max(0, BudgetMilliseconds - (int)clock.ElapsedMilliseconds), budget.Token);
                    if (!entered || clock.ElapsedMilliseconds >= BudgetMilliseconds)
                        return null;
                    var offers = new HashSet<long>();
                    foreach (var card in main.SummonableCards)
                        AddOffer(offers, ExecutorType.Summon, card);
                    foreach (var card in main.SpecialSummonableCards)
                        AddOffer(offers, ExecutorType.SpSummon, card);
                    for (int i = 0; i < main.ActivableCards.Count; ++i)
                    {
                        ClientCard card = main.ActivableCards[i];
                        int source = Describe(ExecutorType.Activate, card, main.ActivableDescs[i]);
                        if (source != 0 && Usable(card))
                            offers.Add(OfferKey(ExecutorType.Activate, source));
                    }
                    offers.Remove(0);
                    Position root = Capture();
                    if (expected != null && !AsExpected(expected, root))
                        Logger.DebugWriteLine("MagnetWarrior: observed result changed, rebuilding from current offers.");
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

        private bool IsIdleMenu()
        {
            return (_stock || _variant || _fiendsmith) && Duel.MainPhase != null && Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                Duel.CurrentChain.Count == 0 && CurrentTiming == -1 && Duel.SolvingChainIndex == 0 &&
                !AI.SelectingEffectYn && Bot.DeckTrackingActive && !_disconnect.IsCancellationRequested;
        }

        private bool PlannerPass()
        {
            return _window != null && _decision != null && _decision.First.Source == 0 &&
                _window == Duel.MainPhase && IsIdleMenu();
        }

        private bool RunPlanner()
        {
            if (!IsIdleMenu())
                return false;
            int id = Describe(Type, Card, ActivateDescription);
            MainPhase main = Duel.MainPhase;
            if (id == 0 || !OfferedNow(main))
                return false;
            if (_window != main)
            {
                _window = main;
                _decision = ChooseLine(main);
            }
            if (_decision == null || _disconnect.IsCancellationRequested)
                return false;
            Step step = _decision.First;
            if (step.Source != id || Type != step.Kind || Type == ExecutorType.Activate && !Usable(Card))
                return false;
            if (!Commit(step))
                return false;
            _committed = step;
            _prediction = _decision.After;
            _source = Card;
            Logger.DebugWriteLine("MagnetWarrior: chose " + id + " " + Type + " target " + step.Pick +
                " cost " + step.Cost + " score " + _decision.Score);
            return true;
        }

        private bool Commit(Step step)
        {
            int id = step.Source;
            if (step.Kind == ExecutorType.Summon)
            {
                ++_normalCount;
                return true;
            }
            if (step.Kind == ExecutorType.SpSummon)
            {
                if (id == CardId.Linear)
                {
                    if (!_fiendsmith && step.Pick != CardId.Beta)
                        _path = Path.Standard;
                    _linearAttempted = true;
                    _plasmaFirst = Field(CardId.Plasma);
                    _linearFirst = step.Pick;
                    _linearSecond = step.Cost;
                    _linearCost = step.Pick;
                    return true;
                }
                if (id == CardId.Tellusion)
                    return SummonTellusion();
                var costs = new List<ClientCard>();
                foreach (int wanted in new[] { step.Pick, step.Cost, step.Second })
                {
                    if (wanted == 0) continue;
                    IEnumerable<ClientCard> pool = Bot.GetFaceupMonsters();
                    if (id == CardId.Block)
                        pool = wanted < 0 ? Bot.Hand : Bot.Graveyard;
                    ClientCard cost = pool.FirstOrDefault(c => c != Card && !costs.Contains(c) && c.Id == Math.Abs(wanted));
                    if (cost == null) return false;
                    costs.Add(cost);
                }
                if (id == CardId.Block)
                {
                    AI.SelectMaterials(costs, HintMsg.Remove);
                    return true;
                }
                CardType kind = id == CardId.Granite || id == CardId.Caesar ? CardType.Xyz :
                    id == CardId.Beast || id == CardId.Baronne || id == CardId.Riser || id == CardId.Ib ? CardType.Synchro : CardType.Link;
                if (Util.GetBotAvailZonesFromExtraDeck(costs, kind) == 0)
                    return false;
                AI.SelectMaterials(costs, kind == CardType.Xyz ? HintMsg.XyzMaterial :
                    kind == CardType.Synchro ? HintMsg.SynchroMaterial : HintMsg.LinkMaterial);
                return true;
            }
            if (id == CardId.Reprodocus) AI.SelectRace(CardRace.CreatorGod);
            if (id == CardId.Granite) AI.SelectCard(step.Cost);
            if (id == CardId.Engraver || id == CardId.Succession) AI.SelectCard(step.Pick);
            if (id == CardId.Bonding)
            {
                if (step.Pick == CardId.Flux) _bondingFusionUsed = true;
                else _bondingSearchTarget = step.Pick;
            }
            return true;
        }

        private bool ActivePlan(int id)
        {
            ChainInfo link = RouteLink();
            return _source != null && link != null && link.RelatedCard == _source && link.IsActivateCode(id) &&
                _committed.Kind == ExecutorType.Activate && _committed.Source == id;
        }

        private void RetireForecast()
        {
            _source = null;
            _decision = null;
            _window = null;
            _prediction = null;
            _committed = default(Step);
        }

        private void OnDisconnected(Exception error)
        {
            _disconnect.Cancel();
            RetireForecast();
        }

        public override void OnSpSummoned()
        {
            _specials += Duel.SummoningCards.Count(c => c != null && c.Controller == 0);
            base.OnSpSummoned();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            if (player != 0)
                RetireForecast();
            else if (card != null)
            {
                int id = card.Id;
                ChainInfo info = Duel.CurrentChainInfo.LastOrDefault();
                int desc = info != null && info.RelatedCard == card ? info.ActivateDescription : -1;
                if (id == CardId.Plasma || id == CardId.Researcher || id == CardId.SigmaMinus || id == CardId.Omega || id == CardId.Cartorhyn)
                    _used.Add(desc == Util.GetStringId(id, 1) ? -id : id);
                else if (_fiendsmith && card.IsCode(CardId.Sequence, CardId.Requiem, CardId.Engraver, CardId.Succession, CardId.Ib, CardId.Riser, CardId.Lacrima))
                    _used.Add(id);
                else if (card.IsCode(CardId.Beta, CardId.Epsilon, CardId.Granite, CardId.SigmaPlus, CardId.Induction, CardId.Cartorhyn, CardId.Reprodocus, CardId.Block, CardId.Curious, CardId.Sheep, CardId.Flux, CardId.Dogurad, CardId.DragonsMind))
                    _used.Add(id);
                else if (id == CardId.Linear)
                    _used.Add(-id);
            }
            base.OnChaining(player, card);
        }

        public override void OnChainSolved(int chainIndex)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (Duel.IsCurrentSolvingChainNegated())
                RetireForecast();
            else if (link != null)
            {
                if (link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Cartorhyn) && link.ActivateLocation == CardLocation.Hand)
                    _extraNormal = true;
                if (link.RelatedCard == _source)
                    _source = null;
            }
            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            _source = null;
            _window = null;
            _decision = null;
            base.OnChainEnd();
        }

        private ClientCard LethalTarget(ClientCard attacker, IList<ClientCard> choices)
        {
            if (attacker == null || attacker.Controller != 0 || !attacker.IsFaceup() || !attacker.IsAttack() ||
                Enemy.LifePoints <= 0 || enemyResolvedEffectIdList.Contains(CardId.Waboku))
                return null;
            foreach (ClientCard target in choices.Where(c => c != null && c.Controller == 1 &&
                c.Location == CardLocation.MonsterZone && c.IsFaceup() && c.IsAttack() &&
                c.Attack >= 0 && attacker.GetAttackPower() - c.Attack >= Enemy.LifePoints).OrderBy(c => c.Attack))
            {
                int a = attacker.RealPower, b = target.RealPower;
                try
                {
                    attacker.RealPower = attacker.GetAttackPower();
                    target.RealPower = target.GetDefensePower();
                    if (OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                        return target;
                }
                finally
                {
                    attacker.RealPower = a;
                    target.RealPower = b;
                }
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            foreach (ClientCard attacker in attackers)
            {
                ClientCard target = LethalTarget(attacker, defenders);
                if (target != null) return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            ClientCard target = LethalTarget(attacker, defenders);
            return target == null ? base.OnSelectAttackTarget(attacker, defenders) : AI.Attack(attacker, target);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            ClientCard target = LethalTarget(attacker, legalTargets);
            return target == null ? base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable) :
                new[] { target };
        }


        private bool _linearAttempted;
        private int _bondingSearchTarget;
        private bool _bondingFusionUsed;
        private bool _plasmaFirst;
        private int _linearCost;

        public MagnetWarriorExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Beast, () => Ready() && Respond() && Bot.Deck.Count > 2);
            AddExecutor(ExecutorType.Activate, CardId.DragonsMind, DragonsMindEffect);
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, CardId.Tellusion, TellusionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dogurad, DoguradEffect);
            AddExecutor(ExecutorType.Activate, CardId.Flux, FluxEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sheep, () => Ready() &&
                (_path != Path.Bonding || Field(CardId.Baronne) || !Grave(CardId.Drought) || !Bot.HasInExtra(CardId.Baronne)));

            AddExecutor(ExecutorType.Activate, CardId.Caesar, () => _fiendsmith && Ready() && Effect(0) && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Ib, () => _fiendsmith && Card.Location == CardLocation.MonsterZone && CanSearch() && Bot.HasInDeck(CardId.Succession));
            AddExecutor(ExecutorType.Activate, CardId.Riser, () => _fiendsmith && Ready() && (Effect(0) || AI.SelectingEffectYn) && Bot.HasInDeck(CardId.Canceller));
            AddExecutor(ExecutorType.Activate, CardId.Lacrima, ReviveEngraver);

            // Choose Block as CL1 when both triggers are offered, then mill with Curious.
            AddExecutor(ExecutorType.Activate, CardId.Block, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Curious, () => Ready() && (Card.Location != CardLocation.MonsterZone || Bot.Deck.Count > 5));
            AddExecutor(ExecutorType.Activate, CardId.SigmaPlus, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, CardId.Epsilon, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Beta, () => Effect(1) ? Duel.Player == 1 : CanSearch());

            if (ai.Game != null && ai.Game.Connection != null)
                ai.Game.Connection.Disconnected += OnDisconnected;
            AddExecutor(ExecutorType.Summon, RunPlanner);
            AddExecutor(ExecutorType.SpSummon, RunPlanner);
            AddExecutor(ExecutorType.Activate, RunPlanner);

            AddExecutor(ExecutorType.Activate, CardId.Requiem, () => _fiendsmith && Ready() && Effect(0) &&
                Card.Location == CardLocation.MonsterZone && Live(CardId.Engraver) && !PlannerPass());
            AddExecutor(ExecutorType.SpSummon, CardId.Linear, SummonLinear);
            AddExecutor(ExecutorType.Activate, CardId.Bonding, () => CanBond() && BondingSearch() != 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Granite, () => !PlannerPass() && !Field(CardId.Granite) && DefaultCheckWhetherBotCanSearch()
                && Pair(4, CardId.Epsilon, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega));
            AddExecutor(ExecutorType.Activate, CardId.Granite, () => Effect(0) && CanSearch());
            AddExecutor(ExecutorType.SpSummon, CardId.Reprodocus, () => DefaultCheckWhetherBotCanSearch()
                && Hand(CardId.Block) && (Grave(CardId.Omega) || Hand(CardId.Omega))
                && Bot.HasInExtra(CardId.Curious) && UseMaterials(CardId.Linear, CardId.Granite));
            AddExecutor(ExecutorType.Activate, CardId.Omega, OmegaEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Block, () => Field(CardId.Reprodocus) && Field(CardId.Omega) && SummonBlock());
            AddExecutor(ExecutorType.Activate, CardId.Reprodocus, ChangeBlockType);
            AddExecutor(ExecutorType.SpSummon, CardId.Curious, () => DefaultCheckWhetherBotCanSearch()
                && UseMaterials(CardId.Reprodocus, CardId.Block, CardId.Omega));

            AddExecutor(ExecutorType.Summon, CardId.Beta, () => !Field(CardId.Beta));
            AddExecutor(ExecutorType.Activate, CardId.SigmaMinus, SigmaMinusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Plasma, () => Ready() && (Effect(1) ? Bot.HasInDeck(CardId.Tellusion) : CanSearch()));
            AddExecutor(ExecutorType.SpSummon, CardId.Sheep, SummonSheep);
            AddExecutor(ExecutorType.Activate, CardId.Researcher, () => !PlannerPass() && Ready() && Card.Location == CardLocation.Hand &&
                !(_path == Path.Linear && Field(CardId.Curious) && Field(CardId.Plasma) && Grave(CardId.Beta) &&
                    Bot.HasInExtra(CardId.Sheep) && (Field(CardId.Block) || Grave(CardId.Block))));
            AddExecutor(ExecutorType.SpSummon, CardId.Beast, () => !Field(CardId.Beast) && Field(CardId.Beta) && Field(CardId.Researcher)
                && Synchro(5, CardId.Researcher, CardId.Beta));
            AddExecutor(ExecutorType.Activate, CardId.Bonding, () => CanBond() && CanFuseFlux());
            AddExecutor(ExecutorType.SpSummon, CardId.Dogurad, SummonDogurad);
            AddExecutor(ExecutorType.SpSummon, CardId.Block, SummonBlock);
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Field(CardId.Researcher) && Field(CardId.Block)
                && Synchro(10, CardId.Researcher, CardId.Block));
            AddExecutor(ExecutorType.SpSummon, CardId.Tellusion, SummonTellusion);

            // Missing search or interrupted link. Re-evaluate the remaining bodies.
            AddExecutor(ExecutorType.Activate, CardId.Induction, () => !PlannerPass() && Ready() && Bot.GetMonstersInMainZone().Count < 4);
            AddExecutor(ExecutorType.Activate, CardId.Researcher, () => Ready() && Card.Location == CardLocation.MonsterZone
                && Bot.GetMonstersInMainZone().Count < 5);
            AddExecutor(ExecutorType.Activate, CardId.Cartorhyn, () => Ready() && (Card.Location == CardLocation.Grave
                || Hand(CardId.Beta) || Hand(CardId.Epsilon) || (Hand(CardId.SigmaMinus) && !Grave(CardId.Tellusion))));
            AddExecutor(ExecutorType.Summon, CardId.Epsilon);
            AddExecutor(ExecutorType.Summon, CardId.SigmaMinus, () => !Grave(CardId.Tellusion) || Hand(CardId.Induction));
            AddExecutor(ExecutorType.Summon, CardId.Omega);
            AddExecutor(ExecutorType.Summon, CardId.SigmaPlus);
            AddExecutor(ExecutorType.Summon, CardId.Researcher, () => !Field(CardId.Researcher) &&
                !(_path == Path.Linear && Field(CardId.Curious) && Field(CardId.Plasma) && Grave(CardId.Beta) &&
                    Bot.HasInExtra(CardId.Sheep) && (Field(CardId.Block) || Grave(CardId.Block))));
            AddExecutor(ExecutorType.Activate, CardId.Linear, () => Ready() && (Card.Location == CardLocation.Grave || !Util.IsTurn1OrMain2()));
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            RetireForecast();
            _used.Clear();
            _specials = _normalCount = 0;
            _extraNormal = false;
            _path = Path.Standard;
            if (_lastTurn == 0 || Duel.Turn <= _lastTurn)
            {
                _stock = ValidateList();
                Logger.DebugWriteLine("MagnetWarrior: stock " + _stock + " drought " + _variant + " fiendsmith " + _fiendsmith);
            }
            if (_variant && Duel.Player == 0 && Bot.HasInDeck(CardId.Drought) && Live(CardId.Epsilon) && Live(CardId.Beta) &&
                Bot.HasInDeck(CardId.Omega) && Bot.HasInDeck(CardId.SigmaMinus) && Bot.HasInDeck(CardId.Researcher) &&
                Bot.HasInExtra(CardId.Curious) && Bot.GetMonsterCount() == 0)
                _path = Hand(CardId.Linear) ? Path.Linear : Hand(CardId.Bonding) && !Hand(CardId.Beta) ? Path.Bonding : Path.Standard;
            if (_fiendsmith)
                _path = !Hand(CardId.Linear) && (Hand(CardId.Beta) || Field(CardId.Linear)) ? Path.SmithBeta : Path.SmithLinear;
            _lastTurn = Duel.Turn;
            _linearFirst = CardId.Epsilon;
            _linearSecond = CardId.SigmaPlus;
            _linearAttempted = _bondingFusionUsed = _plasmaFirst = false;
            _bondingSearchTarget = 0;
            _linearCost = 0;
        }

        public override void OnSpSummoning()
        {
            _linearCost = 0;
            base.OnSpSummoning();
        }

        public override void OnNewPhase()
        {
            _linearCost = 0;
            RetireForecast();
            base.OnNewPhase();
        }

        private bool ReviveEngraver()
        {
            if (!_fiendsmith || !Ready() || Card.Location != CardLocation.MonsterZone || !Grave(CardId.Engraver))
                return false;
            // Lacrima selects its target before the optional trigger is put
            // on the chain. RouteLink can still refer to the prior activation.
            AI.SelectCard(CardId.Engraver);
            return true;
        }

        private bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool Effect(int offset)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, offset);
        }

        private bool OnSummon()
        {
            return Effect(0) || (ActivateDescription <= 0 && Duel.LastSummonedCards.Contains(Card));
        }

        // Fallback for live choices outside a modeled idle window.
        private int BondingSearch()
        {
            if (_bondingSearchTarget != 0 || !DefaultCheckWhetherBotCanSearch())
                return 0;
            if (!_linearAttempted && !Hand(CardId.Linear) && Bot.HasInDeck(CardId.Linear) && Live(CardId.SigmaPlus) && Live(CardId.Epsilon))
                return CardId.Linear;
            if (!Field(CardId.Plasma) && !Field(CardId.Sheep) && !Grave(CardId.Plasma) && !Hand(CardId.SigmaMinus) && Field(CardId.Beta)
                && Bot.HasInDeck(CardId.SigmaMinus))
                return CardId.SigmaMinus;
            if (!Hand(CardId.Linear) && !Hand(CardId.Beta) && !Field(CardId.Beta) && !Field(CardId.Plasma) && !Field(CardId.Sheep)
                && !Field(CardId.Reprodocus) && !Field(CardId.Curious) && !Field(CardId.Linear) && Bot.HasInDeck(CardId.Beta))
                return CardId.Beta;
            return 0;
        }

        private bool CanBond()
        {
            return Ready() && (Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (CurrentTiming == -1 || !_stock && !_variant && !_fiendsmith || Duel.ChainTargetOnly.Contains(Card))
                || Duel.Player == 1 && Respond() && Duel.ChainTargetOnly.Contains(Card));
        }

        private bool CanFuseFlux()
        {
            // Wait for Cross-Sheep to be pointing at the future Fusion.
            return !_bondingFusionUsed && !Field(CardId.Flux) && Bot.HasInExtra(CardId.Flux)
                && Bot.HasInGraveyardOrInBanished(CardId.Linear)
                && (Grave(CardId.Beta) || Bot.HasInGraveyardOrInBanished(CardId.Epsilon))
                && (Field(CardId.Sheep) || (!Field(CardId.Curious) && !Field(CardId.Reprodocus) && !Hand(CardId.Beta)));
        }

        private bool SummonLinear()
        {
            if (PlannerPass() || _linearAttempted || !Live(CardId.SigmaPlus) || !Live(CardId.Epsilon))
                return false;
            _linearAttempted = true;
            _plasmaFirst = Field(CardId.Plasma);
            _linearFirst = CardId.Epsilon;
            _linearSecond = CardId.SigmaPlus;
            _linearCost = CardId.Epsilon;
            return true;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Linear uses SelectSubGroup for two non-chain picks. Save copies in
            // hand for follow-up whenever the same name is offered from the deck.
            if (_linearCost != 0 && Duel.CurrentChain.Count == 0 && hint == HintMsg.ToGrave && min == 1 && max == 1)
            {
                ClientCard pick = cards.Where(c => c.Controller == 0 && c.Id == _linearCost)
                    .OrderByDescending(c => c.Location == CardLocation.Deck).FirstOrDefault();
                _linearCost = _linearCost == _linearFirst ? _linearSecond : 0;
                if (pick != null)
                    return new[] { pick };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool UseMaterials(params int[] names)
        {
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            List<ClientCard> selected = new List<ClientCard>();
            foreach (int name in names)
            {
                ClientCard card = monsters.FirstOrDefault(c => c.Id == name && !selected.Contains(c));
                if (card == null)
                    return false;
                selected.Add(card);
            }
            AI.SelectMaterials(selected);
            return true;
        }

        private bool OmegaEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Respond() && Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link) && !c.HasType(CardType.Token));
            return !PlannerPass() && Hand(CardId.Block) && !Field(CardId.Omega) && (Field(CardId.Reprodocus)
                || (!Field(CardId.Linear) && !Hand(CardId.Beta) && !Field(CardId.Beta) && !Field(CardId.Plasma)));
        }

        private bool ChangeBlockType()
        {
            if (!Ready() || !Effect(0) || !Field(CardId.Omega)
                || !Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Block && ((1 << c.Sequence) & Card.GetLinkedZones()) != 0))
                return false;
            AI.SelectRace(CardRace.CreatorGod);
            return true;
        }

        private bool SummonBlock()
        {
            if (PlannerPass() || Field(CardId.Block) || (Field(CardId.Curious) && (Field(CardId.Plasma) || Hand(CardId.Beta)))
                || (Field(CardId.Sheep) && !Field(CardId.Beast) && Hand(CardId.Researcher))
                || (Field(CardId.Dogurad) && !Field(CardId.Researcher) && !Field(CardId.Tellusion)))
                return false;
            List<ClientCard> fuel = Bot.Graveyard.Where(c => c != Card && c.IsMonster()
                && (c.HasAttribute(CardAttribute.Earth) || (c.Attribute == 0 && c.Data?.Attribute == (int)CardAttribute.Earth)))
                .ToList();
            // Reserve Tellusion itself as well as both Sigmas. A second Block
            // summon after Dogurad must not banish the only copy in the grave.
            if (!Field(CardId.Tellusion))
            {
                foreach (int id in new[] { CardId.SigmaPlus, CardId.SigmaMinus, CardId.Tellusion })
                    fuel.Remove(fuel.FirstOrDefault(c => c.CurrentCode == id));
            }
            // Replace one lost graveyard material with a spent starter or spare
            // Rock from hand only when it completes the Curious setup.
            if (fuel.Count == 2 && Field(CardId.Reprodocus) && Field(CardId.Omega))
            {
                ClientCard spare = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Linear, CardId.Epsilon, CardId.Omega, CardId.Tellusion));
                if (spare != null)
                    fuel.Add(spare);
            }
            if (fuel.Count < 3)
                return false;
            AI.SelectMaterials(fuel.OrderByDescending(c => c.IsCode(CardId.Linear, CardId.Granite, CardId.Epsilon, CardId.Reprodocus, CardId.Plasma, CardId.Sheep))
                .ThenBy(c => c.IsCode(CardId.Researcher, CardId.Tellusion, CardId.Block)).Take(3).ToList(), HintMsg.Remove);
            return true;
        }

        private bool SigmaMinusEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !PlannerPass() && !Field(CardId.Plasma) && Bot.HasInExtra(CardId.Plasma) && (Field(CardId.Beta)
                    || Bot.Hand.Any(c => c != Card && c.IsCode(CardId.SigmaPlus, CardId.Epsilon, CardId.Omega, CardId.Tellusion, CardId.SigmaMinus)));
            if (Effect(2) || Duel.Phase == DuelPhase.BattleStep)
                return Duel.Player == 1;
            return !Grave(CardId.Tellusion) && Bot.HasInDeck(CardId.Tellusion);
        }

        private bool SummonSheep()
        {
            if (!Field(CardId.Curious) || !Field(CardId.Plasma))
                return false;
            if (_path == Path.Linear && Field(CardId.Block) && Hand(CardId.Researcher))
                return UseMaterials(CardId.Curious, CardId.Block);
            if (_plasmaFirst)
                return UseMaterials(CardId.Curious, CardId.SigmaMinus) || UseMaterials(CardId.Curious, CardId.Epsilon)
                    || (Hand(CardId.Researcher) && UseMaterials(CardId.Curious, CardId.Beta));
            return Field(CardId.Beast) && Bot.HasInHandOrInSpellZone(CardId.Bonding) && UseMaterials(CardId.Curious, CardId.Plasma);
        }

        private bool SummonDogurad()
        {
            if (Field(CardId.Dogurad) || !Field(CardId.Sheep))
                return false;
            if (Field(CardId.Flux))
                return UseMaterials(CardId.Sheep, CardId.Plasma);
            return UseMaterials(CardId.Sheep, CardId.Block);
        }

        private bool SummonTellusion()
        {
            if (PlannerPass() || Field(CardId.Tellusion) || _path == Path.Linear && Field(CardId.Curious) &&
                Field(CardId.Plasma) && Hand(CardId.Researcher) && Bot.HasInExtra(CardId.Sheep) && Grave(CardId.Block))
                return false;
            List<ClientCard> sigmas = Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetFaceupMonsters())
                .Where(c => c.CurrentCode == CardId.SigmaPlus || c.CurrentCode == CardId.SigmaMinus)
                .GroupBy(c => c.CurrentCode).Select(group => group.First()).ToList();
            if (sigmas.Count != 2)
                return false;
            AI.SelectMaterials(sigmas, HintMsg.Remove);
            return true;
        }

        private bool DragonsMindEffect()
        {
            if (Card.Location != CardLocation.Grave)
                return Respond() && Ready();
            return Duel.Player == 0 && Bot.LifePoints > 2500 && Duel.CurrentChain.Count == 0
                && !Bot.HasInSpellZone(CardId.DragonsMind) && (Field(CardId.Tellusion)
                    || (Field(CardId.Block) && !Field(CardId.Reprodocus) && !Field(CardId.Researcher) && !Field(CardId.Sheep)));
        }

        private bool BaronneEffect()
        {
            return Ready() && ((Effect(0) && EnemyBoard()) || (Effect(1) && Respond()));
        }

        private bool TellusionEffect()
        {
            if (Effect(2))
                return Respond() && Duel.ChainTargetOnly.Contains(Card);
            return Ready() && Respond() && Enemy.GetMonsterCount() > 0;
        }

        private bool DoguradEffect()
        {
            return Ready() && (OnSummon() || (Effect(1) && Duel.LastChainPlayer != 0
                && Enemy.GetFaceupMonsters().Any(c => c.Attack > 0 && c.Attack <= Card.Attack)));
        }

        private bool FluxEffect()
        {
            if (!Ready())
                return false;
            if (OnSummon())
                return true;
            return Effect(1) && Duel.LastChainPlayer != 0 && EnemyBoard()
                && (Respond() || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000 || c.IsExtraCard()));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone)
                return base.OnSelectPlace(cardId, player, location, available);
            ClientCard repro = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Reprodocus);
            ClientCard sheep = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Sheep);
            ClientCard curious = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Curious);
            int zone = PreferredZone(cardId, available, repro == null ? 0 : repro.GetLinkedZones(),
                sheep == null ? 0 : sheep.GetLinkedZones(), curious == null ? -1 : curious.Sequence, _path);
            return zone < 0 ? base.OnSelectPlace(cardId, player, location, available) : 1 << zone;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && (link.IsActivateCode(CardId.SigmaPlus) || _fiendsmith && link.IsActivateCode(CardId.Lacrima)) && options.Contains(1152))
                return options.IndexOf(1152);
            if (link != null && link.IsActivateCode(CardId.Bonding))
            {
                int search = options.IndexOf(Util.GetStringId(CardId.Bonding, 1));
                int fusion = options.IndexOf(Util.GetStringId(CardId.Bonding, 3));
                if (ActivePlan(CardId.Bonding))
                {
                    if (_committed.Pick == CardId.Flux && fusion >= 0)
                        return fusion;
                    if (_committed.Pick != CardId.Flux && search >= 0)
                        return search;
                }
                if (search >= 0 && (BondingSearch() != 0 || fusion < 0))
                {
                    _bondingSearchTarget = BondingSearch();
                    if (_bondingSearchTarget == 0)
                        _bondingSearchTarget = CardId.Linear;
                    return search;
                }
                if (fusion >= 0)
                {
                    _bondingFusionUsed = true;
                    return fusion;
                }
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Tellusion)
                && desc == Util.GetStringId(CardId.Tellusion, 3))
                return Bot.GetMonstersInMainZone().Count < 5;
            return base.OnSelectYesNo(desc);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Block)
                && hint == HintMsg.AddToHand && exactEqual && sum == 8 && mandatoryCards.Count == 0)
            {
                // Linear needs two Betas, one for each normal summon. With Plasma
                // already established, fetch a Level 4 for Cross-Sheep instead.
                foreach (int[] package in Packets(Field(CardId.Plasma), _path, Field(CardId.Beta) && _normalCount > 0))
                {
                    if (package.Length < min || package.Length > max)
                        continue;
                    List<ClientCard> selected = new List<ClientCard>();
                    foreach (int id in package)
                    {
                        ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck
                            && c.Id == id && !selected.Contains(c));
                        if (pick != null)
                            selected.Add(pick);
                    }
                    if (selected.Count == package.Length && selected.Sum(c => c.OpParam1) == sum)
                        return selected;
                }
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (ActivePlan(source))
            {
                if (source == CardId.Plasma && hint == HintMsg.Summon || source == CardId.Induction && hint == HintMsg.SpSummon ||
                    source == CardId.Granite && hint == HintMsg.AddToHand || source == CardId.Omega && hint == HintMsg.Destroy)
                    return Prefer(cards, min, max, _committed.Pick);
                if (source == CardId.Bonding && hint == HintMsg.FusionMaterial)
                {
                    ClientCard cost = cards.Where(c => c.Controller == 0 &&
                        (c.Location == CardLocation.Grave || c.Location == CardLocation.Removed) &&
                        (c.Id == _committed.Cost || c.Id == _committed.Second))
                        .OrderBy(c => c.Id == _committed.Second ? 0 : 1)
                        .ThenByDescending(c => c.Location == CardLocation.Removed).FirstOrDefault();
                    if (cost != null && min <= 1 && max >= 1)
                        return new[] { cost };
                }
            }
            if (_fiendsmith)
            {
                switch (source)
                {
                    case CardId.Requiem: return Prefer(cards, min, max, CardId.Engraver);
                    case CardId.Sequence:
                        if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Lacrima);
                        return Prefer(cards, min, max, CardId.Moon, CardId.Requiem);
                    case CardId.Lacrima: return Prefer(cards, min, max, CardId.Engraver);
                    case CardId.Engraver: return Prefer(cards, min, max, CardId.Sequence);
                    case CardId.Caesar: return Prefer(cards, min, max, CardId.Engraver, CardId.Lacrima);
                    case CardId.Ib: return Prefer(cards, min, max, CardId.Succession);
                    case CardId.Succession:
                    case CardId.Riser: return Prefer(cards, min, max, CardId.Canceller);
                    case CardId.Sheep: return Prefer(cards, min, max, CardId.Beta, CardId.Researcher);
                    case CardId.Beta:
                        if (_path == Path.SmithLinear && Field(CardId.Sheep) && hint == HintMsg.AddToHand)
                            return Prefer(cards, min, max, CardId.Omega, CardId.SigmaMinus, CardId.Epsilon);
                        break;
                    case CardId.Flux:
                        if (hint == HintMsg.SpSummon)
                            return Prefer(cards, min, max, CardId.SigmaMinus, CardId.Researcher, CardId.Beta);
                        break;
                    case CardId.Epsilon:
                        if (_path == Path.SmithLinear && hint == HintMsg.ToGrave)
                            return Prefer(cards, min, max, CardId.Beta, CardId.Omega);
                        break;
                }
            }
            switch (source)
            {
                case CardId.SigmaPlus:
                    if (_path == Path.Linear || _path == Path.Bonding)
                        return Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                    return Prefer(cards, min, max, CardId.Epsilon, CardId.Beta, CardId.SigmaMinus, CardId.Omega);
                case CardId.Epsilon:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.SigmaPlus) ? CardId.Omega : CardId.SigmaPlus, CardId.Omega, CardId.SigmaMinus);
                    if (_path == Path.Linear)
                        return Prefer(cards, min, max, CardId.SigmaMinus, CardId.SigmaPlus, CardId.Beta, CardId.Omega);
                    return Prefer(cards, min, max, CardId.SigmaPlus, CardId.Beta, CardId.SigmaMinus, CardId.Omega);
                case CardId.Granite:
                    if (hint == HintMsg.AddToHand)
                    {
                        int target = !Hand(CardId.Block) ? CardId.Block : !Grave(CardId.Omega) && !Hand(CardId.Omega) ? CardId.Omega : CardId.Beta;
                        return Prefer(cards, min, max, target, CardId.Beta, CardId.Researcher, CardId.SigmaMinus, CardId.Block);
                    }
                    return Prefer(cards, min, max, _fiendsmith || _plasmaFirst ? CardId.Epsilon : CardId.SigmaPlus);
                case CardId.Omega:
                    return hint == HintMsg.Destroy ? Prefer(cards, min, max, CardId.Block, CardId.SigmaPlus, CardId.Tellusion) : Threat(cards, min, max);
                case CardId.Curious:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, _path == Path.Bonding ? CardId.Drought : CardId.DragonsMind, CardId.DragonsMind, CardId.Tellusion, CardId.SigmaPlus);
                    return Prefer(cards, min, max, CardId.Bonding, CardId.Linear, CardId.Beta, CardId.Researcher);
                case CardId.Beta:
                    if (_path == Path.Bonding && hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                    return hint == HintMsg.AddToHand ? Prefer(cards, min, max, CardId.SigmaMinus, CardId.Epsilon, CardId.Omega)
                        : Prefer(cards, min, max, CardId.Epsilon, CardId.Omega, CardId.SigmaMinus);
                case CardId.SigmaMinus:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Plasma, CardId.Flux);
                    if (hint == HintMsg.FusionMaterial)
                    {
                        if (ActivePlan(CardId.SigmaMinus) && min <= 1 && max >= 1)
                        {
                            ClientCard chosen = cards.FirstOrDefault(c => c.Controller == 0 && c.Id == _committed.Cost &&
                                c.Location == (_committed.Second == 1 ? CardLocation.MonsterZone : CardLocation.Hand));
                            if (chosen != null) return new[] { chosen };
                        }
                        ClientCard beta = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.Id == CardId.Beta);
                        if (min == 1 && max >= 1 && beta != null)
                            return new[] { beta };
                        return Prefer(cards, min, max, CardId.Beta, CardId.SigmaPlus, CardId.Tellusion, CardId.Epsilon, CardId.Omega, CardId.SigmaMinus);
                    }
                    return Prefer(cards, min, max, CardId.Tellusion);
                case CardId.Plasma:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.Bonding, CardId.Induction);
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, CardId.Tellusion);
                    return Prefer(cards, min, max, _plasmaFirst ? CardId.SigmaMinus : CardId.Beta, CardId.Beta, CardId.SigmaMinus, CardId.Epsilon);
                case CardId.Bonding:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _bondingSearchTarget, CardId.Linear, CardId.SigmaMinus, CardId.Beta, CardId.Epsilon, CardId.Tellusion);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Flux, CardId.Plasma);
                    if (hint == HintMsg.FusionMaterial)
                    {
                        ClientCard mate = cards.Where(c => c.Controller == 0 &&
                            (c.Location == CardLocation.Grave || c.Location == CardLocation.Removed) &&
                            c.IsCode(CardId.Linear, CardId.Beta, CardId.Epsilon, CardId.Granite, CardId.Omega))
                            .OrderByDescending(c => c.Id == CardId.Beta || c.Id == CardId.Linear && c.Location == CardLocation.Removed)
                            .ThenByDescending(c => c.Id == CardId.Beta).FirstOrDefault();
                        if (mate != null && min <= 1 && max >= 1) return new[] { mate };
                    }
                    break;
                case CardId.Induction:
                    if (Field(CardId.Linear) && Bot.GetFaceupMonsters().Count(c => c.Level == 4) == 1)
                        return Prefer(cards, min, max, CardId.Epsilon, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega);
                    return Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                case CardId.Researcher:
                    return Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                case CardId.Sheep:
                    if (_path == Path.Bonding && Field(CardId.Baronne))
                        return Prefer(cards, min, max, CardId.Drought, CardId.Researcher, CardId.Beta);
                    return Prefer(cards, min, max, Field(CardId.Researcher) ? CardId.Beta : CardId.Researcher, CardId.Beta, CardId.Epsilon);
                case CardId.Flux:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, _path == Path.Bonding ? CardId.Researcher : CardId.Plasma, CardId.Plasma, CardId.Researcher, CardId.Beta, CardId.Epsilon, CardId.Linear);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.Linear, CardId.SigmaMinus, CardId.Flux);
                case CardId.Dogurad:
                    if (hint == HintMsg.Target)
                        return Prefer(cards, min, max, CardId.Block, CardId.Tellusion, CardId.Plasma, CardId.Granite);
                    return Threat(cards, min, max);
                case CardId.Tellusion:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.SigmaPlus, CardId.SigmaMinus);
                    return Threat(cards, min, max);
                case CardId.Baronne:
                    return Threat(cards, min, max);
                case CardId.Linear:
                    if (min == 1 && max >= 1)
                        return cards.OrderByDescending(c => c.Attack).Take(1).ToList();
                    break;
            }
            return null;
        }
    }
}
