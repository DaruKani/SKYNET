using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("DoomZ", "AI_DoomZ")]
    public class DoomZExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Elara = 54265980; // DoomZ VII Seven - Elara
            public const int Amalthe = 28877382; // DoomZ V Five - Amalthe
            public const int Drastea = 92472273; // DoomZ XII Zero - Drastea
            public const int Patron = 81650695; // Power Patron DoomZ
            public const int Jupredo = 43871165; // Jupredo the Shademachine Power Patron
            public const int Medius = 97556336; // Medius the Pure
            public const int Vidolium = 70488851; // Vidolium the Unstable Power Patron of Unity
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Change = 38007649; // DoomZ Change
            public const int Raiders = 32442017; // DoomZ Raiders
            public const int Adrasteia = 84054556; // DoomZ Command "A.D.R.A.S.T.E.I.A."
            public const int Doomdurg = 68831625; // DoomZ Command "D.O.O.M.D.U.R.G."
            public const int Terminus = 25661743; // Prohibited Power Patron Portal - Terminus
            public const int Vidolia = 51669847; // Plundered Power Patron Plane - Vidolia
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Destruction = 80320877; // DoomZ Destruction
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Diactorus = 31010081; // DoomZ Break - Diactorus
            public const int Graflareio = 65848113; // DoomZ XIII Over - Graflareio
            public const int Drastrius = 95626382; // DoomZ XII End - Drastrius
            public const int Merrymaker = 48285768; // Springans Merrymaker
            public const int Champion = 11132674; // Gigantic "Champion" Sargas
            public const int Jupiter = 68231287; // Jupiter the Power Patron of Destruction
            public const int Knight = 41739381; // Clockwork Knight
            public const int Varudras = 70636044; // Varudras, the Final Bringer of the End Times

            // Other card references
            public const int Kristya = 59509952; // Archlord Kristya
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int Winda = 94977269; // El Shaddoll Winda
            public const int VanityEmptiness = 5851097; // Vanity's Emptiness
        }

        private static readonly int[] MainList =
        {
            CardId.Elara, CardId.Elara, CardId.Elara, CardId.Amalthe, CardId.Amalthe,
            CardId.Amalthe, CardId.Drastea, CardId.Drastea, CardId.Patron, CardId.Patron,
            CardId.Jupredo, CardId.Jupredo, CardId.Jupredo, CardId.Medius, CardId.Medius,
            CardId.Vidolium, CardId.Regulus, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring,
            CardId.Change, CardId.Change, CardId.Change, CardId.Raiders, CardId.Raiders,
            CardId.Raiders, CardId.Adrasteia, CardId.Adrasteia, CardId.Doomdurg, CardId.Doomdurg,
            CardId.Destruction, CardId.Terminus, CardId.Terminus, CardId.Terminus, CardId.Vidolia,
            CardId.CalledByTheGrave, CardId.CalledByTheGrave, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence
        };

        private static readonly int[] ExtraList =
        {
            CardId.Diactorus, CardId.Diactorus, CardId.Graflareio, CardId.Graflareio, CardId.Drastrius,
            CardId.Drastrius, CardId.Merrymaker, CardId.Merrymaker, CardId.Champion, CardId.Champion,
            CardId.Jupiter, CardId.Jupiter, CardId.Knight, CardId.Varudras, CardId.Varudras
        };

        private const int DeadlineMs = 100;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private MainPhase prepared;
        private List<Offer> observedOffers;
        private Plan choice;
        private Step expected;
        private bool normalSpent, changeSpent, patronOnly, xyzOnly, afterBattle;
        private ClientCard commandTarget;
        private ClientCard raidersStarter;
        private ClientCard stoppedGraflareio;
        private int pendingSearch;

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && MainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(ExtraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("DoomZ list differs or is incomplete. Planning with observed resources only.");
        }

        private sealed class Offer
        {
            public ExecutorType Kind;
            public int Id, Description, Index;
            public CardLocation Location;
        }

        private sealed class Step
        {
            public Offer Offer;
            public int Target, Payment;
            public Position After;
        }

        private sealed class Plan
        {
            public Step First;
            public Position State;
            public int Score, Preference;
        }


        // One independent position per successor. The material list belongs
        // to the current DoomZ stack, never to an unrelated Rank on the field.
        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck, Extra, Spells, Stack, Fours;
            public HashSet<int> Spent;
            public bool Normal, Search, GraveLive, XyzOnly, PatronOnly, Battle, Direct, RecoveryBlocked;
            public bool Tax, Fuwalos, Purulia, Hidden, SetTrap, Shield, LinkRoom;
            public int Room, Slots, LP, EnemyLP, EnemyPower, Threats, Broken, Exposed;
            public int Host, Equip, Equipped, Power, Pendulum;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Field = new List<int>(Field);
                copy.Spells = new List<int>(Spells);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Stack = new List<int>(Stack);
                copy.Fours = new List<int>(Fours);
                copy.Spent = new HashSet<int>(Spent);
                return copy;
            }

            public bool Add(int id)
            {
                if (!Search || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Send(int id)
            {
                if (GraveLive) Grave.Add(id);
            }

            public void Body(int id, bool special, bool deck, bool defense)
            {
                Room--;
                Field.Add(id);
                if (IsFour(id)) Fours.Add(id);
                if (!defense && (!PatronOnly || PowerPatron(id))) Power += Attack(id);
                if (special && Tax) Exposed++;
                if (special && deck && Fuwalos) Exposed++;
                if (special && !deck && Purulia && !defense) Exposed++;
            }

            public void Remove(int id)
            {
                Field.Remove(id);
                Fours.Remove(id);
                Room++;
                if (!PatronOnly || PowerPatron(id)) Power = Math.Max(0, Power - Attack(id));
            }

            public void Break(int id)
            {
                Remove(id);
                Send(id);
                if (Host == id)
                {
                    if (GraveLive) Grave.AddRange(Stack);
                    Stack.Clear();
                    Host = 0;
                }
                if (Equipped == id)
                {
                    Spells.Remove(Equip);
                    Slots++;
                    Send(Equip);
                    Equip = Equipped = 0;
                }
            }

            public bool Set(int id)
            {
                if (Slots <= 0 || !Deck.Remove(id)) return false;
                Slots--;
                Spells.Add(id);
                if (id == CardId.Destruction) SetTrap = true;
                return true;
            }
        }

        private static bool IsFour(int id)
        {
            return id == CardId.Elara || id == CardId.Amalthe || id == CardId.Medius;
        }

        private static bool PowerPatron(int id)
        {
            return id == CardId.Jupiter || id == CardId.Jupredo || id == CardId.Patron || id == CardId.Vidolium;
        }

        private static int Attack(int id)
        {
            switch (id)
            {
                case CardId.Elara: return 1400;
                case CardId.Amalthe: return 1600;
                case CardId.Medius: return 1800;
                case CardId.Jupiter: return 3500;
                case CardId.Varudras: return 3000;
                case CardId.Regulus:
                case CardId.Champion: return 2800;
                case CardId.Drastrius: return 2700;
                case CardId.Diactorus:
                case CardId.Drastea:
                case CardId.Graflareio: return 2400;
                case CardId.Merrymaker: return 1100;
                case CardId.Patron:
                case CardId.Jupredo: return 300;
                default: return 0;
            }
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var enemy = Enemy.GetFaceupMonsters();
            var host = bodies.FirstOrDefault(c => c.IsCode(CardId.Graflareio, CardId.Drastrius, CardId.Diactorus));
            var equip = Bot.GetSpells().FirstOrDefault(c => c.IsFaceup() && c.EquipTarget != null
                && c.IsCode(CardId.Adrasteia, CardId.Doomdurg, CardId.Patron));
            var p = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Field = bodies.Select(c => c.Id).ToList(),
                Fours = bodies.Where(c => c.Level == 4 && !c.HasType(CardType.Token | CardType.Link | CardType.Xyz)
                    && !c.IsMonsterNotBeXyzMaterial()).Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Spells = Bot.GetSpells().Where(c => c.IsFaceup() || c.IsCode(CardId.Destruction)).Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                Extra = Bot.ExtraDeck.Where(c => !c.HasType(CardType.Pendulum)).Select(c => c.Id).ToList(),
                Host = host == null ? 0 : host.Id,
                Stack = host == null ? new List<int>() : host.Overlays.ToList(),
                Equip = equip == null ? 0 : equip.Id,
                Equipped = equip == null ? 0 : equip.EquipTarget.Id,
                SetTrap = Accessible(CardId.Destruction),
                Spent = new HashSet<int>(),
                Normal = normalSpent && Duel.MainPhase.SummonableCards.Count == 0,
                Search = DefaultCheckWhetherBotCanSearch(),
                GraveLive = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                RecoveryBlocked = RecoveryBlocked(),
                LinkRoom = Util.GetBotAvailZonesFromExtraDeck(CardType.Link) != 0,
                XyzOnly = xyzOnly,
                PatronOnly = patronOnly,
                Room = Bot.MonsterZone.Take(5).Count(c => c == null),
                Slots = Bot.SpellZone.Take(5).Count(c => c == null),
                Pendulum = (Bot.SpellZone[0] == null ? 1 : 0) + (Bot.SpellZone[4] == null ? 1 : 0),
                Battle = Duel.MainPhase.CanBattlePhase,
                Direct = Enemy.GetMonsterCount() == 0,
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                LP = Bot.LifePoints,
                EnemyLP = Enemy.LifePoints,
                Power = bodies.Where(c => c.IsAttack() && !c.Attacked && (!patronOnly || PowerPatron(c.Id)))
                    .Sum(c => Math.Max(0, c.GetAttackPower())),
                EnemyPower = enemy.Select(c => c.GetDefensePower()).DefaultIfEmpty().Max(),
                Threats = Enemy.GetMonsterCount() + Enemy.GetSpellCount(),
                Hidden = Enemy.GetSpellCount() > 0 || Enemy.GetMonsterCount() > enemy.Count
            };
            foreach (int id in MainList.Distinct())
                p.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            foreach (int id in new[] { CardId.Elara, CardId.Amalthe, CardId.Drastea, CardId.Medius,
                CardId.Raiders, CardId.Terminus, CardId.Vidolium, CardId.Patron })
                if (Used(id, 0) || DefaultCheckWhetherCardIdIsNegated(id)) p.Spent.Add(id);
            if (changeSpent) p.Spent.Add(CardId.Change);
            if (Used(CardId.Graflareio, 1)) p.Spent.Add(CardId.Graflareio);
            if (Used(CardId.Patron, 1)) p.Spent.Add(-CardId.Patron);
            if (Used(CardId.Adrasteia, 1)) p.Spent.Add(-CardId.Adrasteia);
            if (Used(CardId.Adrasteia, 0)) p.Spent.Add(CardId.Adrasteia);
            return p;
        }


        private static void Trigger(Position p, int id)
        {
            if (id == CardId.Elara && p.Spent.Add(id))
            {
                if (p.Tax && p.Hand.Contains(CardId.Drastea) && !p.SetTrap && p.Set(CardId.Destruction)) return;
                if (!p.Spells.Contains(CardId.Adrasteia) && !p.Hand.Contains(CardId.Adrasteia)
                    && p.Set(CardId.Adrasteia)) return;
                if (!p.SetTrap && p.Set(CardId.Destruction)) return;
                p.Set(CardId.Raiders);
            }
            if (id == CardId.Amalthe && p.Spent.Add(id))
            {
                if (p.Grave.Contains(CardId.Change) && p.Field.Count == 0 && p.Add(CardId.Elara)) return;
                if (!p.Hand.Contains(CardId.Drastea) && p.Add(CardId.Drastea)) return;
                if (!p.Add(CardId.Jupredo)) p.Add(CardId.Elara);
            }
            if (id == CardId.Patron && p.Spent.Add(-id))
            {
                if (p.Field.Count == 0 && p.Add(CardId.Elara)) return;
                if (p.Host == CardId.Graflareio && p.Add(CardId.Raiders)) return;
                if (!p.Add(CardId.Change)) p.Add(CardId.Destruction);
            }
            if (id == CardId.Medius && p.Spent.Add(id))
            {
                if (p.Grave.Contains(CardId.Patron) && p.Add(CardId.Vidolium)) return;
                if (p.Room > 0 && p.Deck.Remove(CardId.Patron)) p.Body(CardId.Patron, true, true, false);
            }
        }

        private static Step Play(Position root, Offer offer, int target)
        {
            int id = offer.Id;
            var p = root.Copy();
            var step = new Step { Offer = offer, Target = target, After = p };
            if (offer.Location == CardLocation.Hand && !p.Hand.Remove(id)) return null;
            if (offer.Kind == ExecutorType.Summon)
            {
                if (p.Normal || p.Room <= 0 || p.Field.Contains(id)) return null;
                p.Normal = true;
                p.Body(id, false, false, false);
                Trigger(p, id);
                return step;
            }

            if (id == CardId.Drastea)
            {
                if (!p.Spent.Add(id)) return null;
                if (target == CardId.Raiders && p.Room > 0 && p.Spells.Remove(target))
                {
                    p.Slots++;
                    p.Send(target);
                }
                else if (target == CardId.Jupredo && p.Room > 0 && p.Spells.Remove(target))
                {
                    p.Slots++;
                    p.Pendulum++;
                    if (!p.Add(CardId.Terminus)) p.Add(CardId.Change);
                }
                else if (p.Field.Contains(target)) p.Break(target);
                else return null;
                p.Body(id, true, false, false);
                int equip = target == CardId.Amalthe ? CardId.Adrasteia : CardId.Doomdurg;
                if (p.Set(equip))
                {
                    p.Equip = equip;
                    p.Equipped = id;
                }
                Trigger(p, target);
                return step;
            }
            if (id == CardId.Jupredo)
            {
                if (p.Slots < 1 || p.Pendulum < 1 || p.Spells.Contains(id)) return null;
                if (!p.Hand.Contains(CardId.Drastea) && !p.Hand.Contains(CardId.Patron) && !p.Hand.Contains(CardId.Amalthe)
                    && !p.Hand.Contains(CardId.Elara) && !p.Hand.Contains(CardId.Raiders) && !p.Spells.Contains(CardId.Raiders))
                    return null;
                p.Spells.Add(id);
                p.Slots--;
                p.Pendulum--;
                return step;
            }
            if (id == CardId.Raiders && offer.Location == CardLocation.SpellZone)
            {
                if (!p.Spent.Add(id) || !p.Spells.Contains(id)) return null;
                if (p.Hand.Remove(target)) p.Send(target);
                else if (p.Field.Contains(target)) p.Break(target);
                else return null;
                if (p.Room < 1) return null;
                int recruit = target == CardId.Drastea || target == CardId.Amalthe || p.Grave.Contains(CardId.Medius)
                    ? CardId.Elara : CardId.Amalthe;
                if (!p.Deck.Remove(recruit)) return null;
                p.Body(recruit, true, true, false);
                p.XyzOnly = true;
                Trigger(p, recruit);
                Trigger(p, target);
                if (target == CardId.Graflareio && p.Room > 0 && p.Deck.Remove(CardId.Patron))
                    p.Body(CardId.Patron, true, true, false);
                return step;
            }
            // An already set Command can be activated in the last occupied slot.
            if (p.Slots <= 0 && (offer.Location != CardLocation.SpellZone
                || id != CardId.Adrasteia && id != CardId.Doomdurg)) return null;
            if (id == CardId.Raiders)
            {
                if (p.Spells.Contains(id)) return null;
                p.Slots--;
                p.Spells.Add(id);
                return step;
            }
            if (id == CardId.Adrasteia || id == CardId.Doomdurg)
            {
                if (p.Equip != 0 || !p.Field.Contains(target)) return null;
                p.Equip = id;
                p.Equipped = target;
                if (offer.Location == CardLocation.Hand)
                {
                    p.Slots--;
                    p.Spells.Add(id);
                }
                return step;
            }
            if (!p.Spent.Add(id)) return null;
            if (id == CardId.Change)
            {
                if (!p.Deck.Remove(target)) return null;
                p.Send(target);
                p.Send(id);
                Trigger(p, target);
                if (target == CardId.Destruction && p.Field.Count > 0 && p.Set(CardId.Jupredo))
                    p.Shield = true;
                return step;
            }
            if (id == CardId.Terminus)
            {
                if (!p.GraveLive || !p.Deck.Remove(target)) return null;
                p.Grave.Add(target);
                p.Send(id);
                if (target == CardId.Patron && !p.Normal && p.Add(CardId.Medius)) step.Payment = CardId.Medius;
                else if (p.Add(CardId.Vidolium)) step.Payment = CardId.Vidolium;
                else if (p.Add(CardId.Medius)) step.Payment = CardId.Medius;
                p.PatronOnly = true;
                p.Power = p.Field.Where(PowerPatron).Sum(Attack);
                return step;
            }
            return null;
        }

        private static IEnumerable<Step> Open(Position p, Offer offer)
        {
            int[] targets = { 0 };
            if (offer.Id == CardId.Change)
            {
                bool elara = p.Search && !p.Normal && p.Deck.Contains(CardId.Elara);
                bool clock = elara && p.Hand.Count > 1 && p.Extra.Contains(CardId.Knight)
                    && p.LinkRoom && !p.XyzOnly && !p.Tax && !p.Fuwalos && p.GraveLive
                    && p.Deck.Contains(CardId.Amalthe) && !p.Spent.Contains(CardId.Amalthe)
                    && p.Deck.Contains(CardId.Jupredo) && p.Deck.Contains(CardId.Patron)
                    && (p.Deck.Contains(CardId.Vidolia) || p.Hand.Contains(CardId.Vidolia));
                // Using Patron as the search would consume its later
                // Destruction search and leave no Amalthe to revive.
                targets = clock ? new[] { CardId.Amalthe }
                    : elara && p.Deck.Contains(CardId.Patron) && !p.Spent.Contains(-CardId.Patron)
                    ? new[] { CardId.Patron } : new[] { CardId.Elara, CardId.Destruction };
            }
            else if (offer.Id == CardId.Terminus)
                targets = !p.Normal && p.Deck.Contains(CardId.Patron)
                    && (p.Deck.Contains(CardId.Medius) || p.Hand.Contains(CardId.Medius))
                    ? new[] { CardId.Patron } : new[] { CardId.Jupredo, CardId.Patron };
            else if (offer.Id == CardId.Raiders && offer.Location == CardLocation.SpellZone)
                targets = RaidersStarter(p) ? new[] { CardId.Drastea }
                    : new[] { CardId.Graflareio, CardId.Patron, CardId.Amalthe, CardId.Elara, CardId.Destruction, CardId.Raiders };
            else if (offer.Id == CardId.Drastea)
                targets = RecoverDrastea(p) ? new[] { CardId.Raiders }
                    : new[] { CardId.Patron, CardId.Jupredo, CardId.Amalthe, CardId.Elara };
            else if (offer.Id == CardId.Adrasteia || offer.Id == CardId.Doomdurg)
                targets = new[] { CardId.Elara, CardId.Drastea, CardId.Amalthe };
            foreach (int id in targets)
            {
                var step = Play(p, offer, id);
                if (step != null) yield return step;
            }
        }

        private static bool Managed(int id)
        {
            return IsFour(id) || id == CardId.Jupredo || id == CardId.Change || id == CardId.Terminus || id == CardId.Raiders
                || id == CardId.Drastea || id == CardId.Adrasteia || id == CardId.Doomdurg;
        }

        private static IEnumerable<Position> Extend(Position p)
        {
            foreach (int id in p.Hand.Distinct().Where(Managed))
            {
                var next = new Offer { Id = id, Location = CardLocation.Hand,
                    Kind = IsFour(id) ? ExecutorType.Summon : ExecutorType.Activate };
                foreach (Step step in Open(p, next)) yield return step.After;
            }
            foreach (int id in p.Spells.Distinct().Where(c => c == CardId.Raiders || c == CardId.Adrasteia))
            {
                var next = new Offer { Id = id, Location = CardLocation.SpellZone, Kind = ExecutorType.Activate };
                foreach (Step step in Open(p, next)) yield return step.After;
            }
            if (p.Spells.Contains(CardId.Jupredo) && !p.Spent.Contains(CardId.Jupredo))
            {
                foreach (int id in p.Hand.Where(c => c == CardId.Patron || c == CardId.Elara || c == CardId.Amalthe).Distinct())
                {
                    var q = p.Copy();
                    q.Hand.Remove(id);
                    q.Send(id);
                    q.Spells.Remove(CardId.Jupredo);
                    q.Pendulum++;
                    q.Slots++;
                    q.Spent.Add(CardId.Jupredo);
                    if (q.Threats > q.Broken) q.Broken++;
                    Trigger(q, id);
                    if (!q.Add(CardId.Change)) q.Add(CardId.Destruction);
                    yield return q;
                }
            }
            if (p.Equipped != 0 && p.Field.Contains(p.Equipped) && p.Host == 0)
            {
                int boss = p.Equipped == CardId.Drastea ? CardId.Drastrius : CardId.Diactorus;
                if (p.Extra.Contains(boss) && p.Room > 0 && !p.Spent.Contains(-p.Equipped))
                {
                    var q = p.Copy();
                    q.Spent.Add(-q.Equipped);
                    q.Remove(q.Equipped);
                    q.Stack.Add(q.Equipped);
                    q.Spells.Remove(q.Equip);
                    q.Stack.Add(q.Equip);
                    q.Slots++;
                    q.Equip = q.Equipped = 0;
                    q.Host = boss;
                    q.Extra.Remove(boss);
                    q.Body(boss, true, true, false);
                    yield return q;
                }
            }

            if (p.Field.Contains(CardId.Patron) && !p.Spent.Contains(CardId.Patron) && p.Slots > 0 && p.Host == 0)
            {
                int target = p.Field.Contains(CardId.Jupredo) ? CardId.Jupredo : p.Fours.FirstOrDefault();
                int boss = target == CardId.Jupredo ? CardId.Jupiter : CardId.Diactorus;
                if (target != 0 && p.Extra.Contains(boss))
                {
                    var q = p.Copy();
                    q.Spent.Add(CardId.Patron);
                    q.Remove(target);
                    q.Stack.Add(target);
                    q.Remove(CardId.Patron);
                    q.Spells.Add(CardId.Patron);
                    q.Slots--;
                    q.Equip = CardId.Patron;
                    q.Equipped = q.Host = boss;
                    q.Extra.Remove(boss);
                    q.Body(boss, true, true, false);
                    yield return q;
                }
            }

            if ((p.Host == CardId.Diactorus || p.Host == CardId.Drastrius) && p.Extra.Contains(CardId.Graflareio)
                && !p.Spent.Contains(CardId.Graflareio) && p.Search)
            {
                var q = p.Copy();
                q.Remove(q.Host);
                q.Stack.Add(q.Host);
                q.Host = CardId.Graflareio;
                q.Extra.Remove(q.Host);
                q.Body(q.Host, true, true, false);
                if (q.Equip != 0)
                {
                    q.Spells.Remove(q.Equip);
                    q.Send(q.Equip);
                    q.Slots++;
                    q.Equip = q.Equipped = 0;
                }
                yield return q;
            }
            if (p.Host == CardId.Graflareio && p.Stack.Count > 0 && p.Search && !p.Spent.Contains(p.Host))
            {
                var q = p.Copy();
                q.Spent.Add(q.Host);
                int cost = q.Stack.Contains(CardId.Adrasteia) ? CardId.Adrasteia : q.Stack[0];
                q.Stack.Remove(cost);
                q.Send(cost);
                int add = q.Stack.Contains(CardId.Drastrius) || q.Spells.Contains(CardId.Raiders)
                    ? CardId.Change : CardId.Raiders;
                if (q.Add(add))
                {
                    yield return q;
                    if (q.Threats > q.Broken)
                    {
                        var answer = q.Copy();
                        answer.Broken++;
                        yield return answer;
                    }
                    if (q.Deck.Contains(CardId.Patron))
                    {
                        var answer = q.Copy();
                        answer.Break(CardId.Graflareio);
                        answer.Deck.Remove(CardId.Patron);
                        answer.Body(CardId.Patron, true, true, false);
                        yield return answer;
                    }
                }
            }

            if (p.Equip == 0 && p.Slots > 0 && p.Grave.Contains(CardId.Adrasteia) && !p.Spent.Contains(-CardId.Adrasteia))
            {
                foreach (int id in p.Field.Where(c => c == CardId.Patron || c == CardId.Graflareio || c == CardId.Jupredo))
                {
                    int damage = id == CardId.Patron ? 100 : id == CardId.Graflareio ? 500 : 1000;
                    if (p.LP <= damage) continue;
                    var q = p.Copy();
                    q.LP -= damage;
                    q.Grave.Remove(CardId.Adrasteia);
                    q.Spent.Add(-CardId.Adrasteia);
                    q.Equip = CardId.Adrasteia;
                    q.Equipped = id;
                    q.Spells.Add(q.Equip);
                    q.Slots--;
                    yield return q;
                }
            }
            if (p.Equip == CardId.Adrasteia && p.Equipped != 0 && !p.Spent.Contains(CardId.Adrasteia))
            {
                foreach (int id in p.Grave.Concat(p.Hand).Where(IsFour).Where(c => c != CardId.Medius).Distinct())
                {
                    // Destroy the actual host, then recover a different copy.
                    var q = p.Copy();
                    if (!q.Grave.Remove(id)) q.Hand.Remove(id);
                    int old = q.Equipped;
                    q.Break(old);
                    q.Spent.Add(CardId.Adrasteia);
                    q.Body(id, true, false, true);
                    Trigger(q, id);
                    Trigger(q, old);
                    if (old == CardId.Graflareio && q.Room > 0 && q.Deck.Remove(CardId.Jupredo))
                        q.Body(CardId.Jupredo, true, true, false);
                    yield return q;
                }
            }
            if (p.Fours.Count >= 2 && p.Extra.Contains(CardId.Merrymaker) && p.Extra.Contains(CardId.Champion)
                && !p.Field.Contains(CardId.Champion))
            {
                var q = p.Copy();
                q.Remove(q.Fours[0]);
                q.Remove(q.Fours[0]);
                q.Extra.Remove(CardId.Merrymaker);
                q.Extra.Remove(CardId.Champion);
                q.Body(CardId.Merrymaker, true, true, false);
                q.Remove(CardId.Merrymaker);
                q.Body(CardId.Champion, true, true, false);
                q.Add(CardId.Regulus);
                yield return q;
            }
            if (p.Hand.Contains(CardId.Regulus) && p.Slots > 0 && p.Room > 0 && !p.Field.Contains(CardId.Regulus))
            {
                int cost = p.Grave.FirstOrDefault(c => c == CardId.Patron || c == CardId.Graflareio || c == CardId.Diactorus);
                if (cost != 0)
                {
                    var q = p.Copy();
                    q.Hand.Remove(CardId.Regulus);
                    q.Grave.Remove(cost);
                    q.Spells.Add(cost);
                    q.Slots--;
                    q.Body(CardId.Regulus, true, false, false);
                    yield return q;
                }
            }
            if (!p.Spent.Contains(CardId.Vidolium) && p.Pendulum > 0 && p.Slots > 0 && p.Room > 0
                && p.Hand.Contains(CardId.Vidolium))
            {
                int id = p.Grave.FirstOrDefault(c => c == CardId.Patron || c == CardId.Jupredo);
                if (id != 0)
                {
                    var q = p.Copy();
                    q.Spent.Add(CardId.Vidolium);
                    q.Hand.Remove(CardId.Vidolium);
                    q.Grave.Remove(id);
                    q.Body(id, true, false, true);
                    if (!q.Add(CardId.Vidolia)) q.Add(CardId.Jupredo);
                    yield return q;
                }
            }
            if (p.Hand.Contains(CardId.Vidolia) && p.Hand.Count > 1 && p.Room > 0 && p.Extra.Contains(CardId.Jupiter)
                && p.Deck.Contains(CardId.Jupredo) && !p.Spent.Contains(CardId.Vidolia))
            {
                var q = p.Copy();
                q.Hand.Remove(CardId.Vidolia);
                int pay = q.Hand.OrderBy(Keep).First();
                q.Hand.Remove(pay);
                q.Spent.Add(CardId.Vidolia);
                q.Deck.Remove(CardId.Jupredo);
                q.Body(CardId.Jupredo, true, true, false);
                yield return q;
            }
            if (p.Field.Contains(CardId.Jupredo) && !p.XyzOnly && !p.Field.Contains(CardId.Patron)
                && p.Extra.Contains(CardId.Knight) && p.LinkRoom)
            {
                var q = p.Copy();
                q.Remove(CardId.Jupredo);
                q.Extra.Remove(CardId.Knight);
                q.Body(CardId.Knight, true, true, false);
                q.Room++;
                q.LinkRoom = false;
                q.Add(CardId.Terminus);
                yield return q;
            }
            if (p.Field.Count(c => c == CardId.Jupredo) >= 2 && p.Extra.Contains(CardId.Varudras))
            {
                var q = p.Copy();
                q.Remove(CardId.Jupredo);
                q.Remove(CardId.Jupredo);
                q.Extra.Remove(CardId.Varudras);
                q.Body(CardId.Varudras, true, true, false);
                yield return q;
            }
        }


        private static int Keep(int id)
        {
            if (id == CardId.CalledByTheGrave || id == CardId.Destruction || id == CardId.Regulus) return 8;
            if (id == CardId.AshBlossomJoyousSpring || id == CardId.InfiniteImpermanence) return 7;
            if (id == CardId.Drastea || id == CardId.Change) return 5;
            return 2;
        }

        private static int Evaluate(Position p)
        {
            int value = p.Hand.Sum(Keep) + p.Field.Count * 5 + p.Power / 500;
            if (p.Field.Contains(CardId.Drastrius) && p.Stack.Count > 0) value += 58;
            if (p.SetTrap && p.Host != 0) value += 47;
            if (p.Field.Contains(CardId.Regulus)) value += 55;
            if (p.Field.Contains(CardId.Champion)) value += 31;
            if (p.Field.Contains(CardId.Varudras)) value += 70;
            if (p.Field.Contains(CardId.Jupiter)) value += 32;
            if (p.Field.Contains(CardId.Graflareio)) value += 17;
            if (p.Field.Contains(CardId.Knight) && p.Hand.Contains(CardId.Terminus)) value += 26;
            if (p.Field.Contains(CardId.Drastea) && p.Equipped == CardId.Drastea) value += 38;
            if (p.Equip != 0 || p.Shield) value += 8;
            if (!p.Normal) value += 6;
            if (p.LP <= 500) value -= 35;
            if (p.Fours.Count >= 2 && p.Extra.Contains(CardId.Merrymaker)) value += 16;
            if (p.Battle && p.Direct && p.Power >= p.EnemyLP) value += p.Hidden ? 120 : 320;
            if (p.Battle && p.Broken > 0 && p.EnemyPower >= 2500) value += 23;
            value += p.Broken * 29;
            value -= p.Exposed * (p.Battle ? 6 : 15);
            return value;
        }

        private static int Preference(Position p, Step step)
        {
            int id = step.Offer.Id;
            if (id == CardId.Elara)
                return p.Spent.Contains(id) ? 1 : p.Hand.Contains(CardId.Amalthe) && p.Slots > 0 ? 108 : 68;
            if (id == CardId.Amalthe) return !p.Search || p.Spent.Contains(id) ? 5 : 42;
            if (id == CardId.Change)
            {
                if (!p.Search && step.Target == CardId.Elara) return 36;
                if (step.Target == CardId.Amalthe && p.Hand.Count > 1 && p.Extra.Contains(CardId.Knight)
                    && !p.XyzOnly && !p.Tax && !p.Fuwalos) return 43;
                return step.Target == CardId.Patron ? 24 : 0;
            }
            if (id == CardId.Medius) return p.Search && !p.Spent.Contains(id) ? 17 : 6;
            if (id == CardId.Terminus)
                return step.Target != CardId.Patron ? 0 : p.Hand.Contains(CardId.Medius) && !p.Normal ? 68 : 22;
            if (id == CardId.Raiders) return 9;
            if (id == CardId.Jupredo && p.Hand.Contains(CardId.Drastea)) return 18;
            return 4;
        }

        private static Plan Search(Position root, IList<Offer> offers, Stopwatch elapsed, CancellationToken stop)
        {
            const int nodeLimit = 384, width = 16, depthLimit = 9, layerLimit = 72;
            var best = new Plan { State = root, Score = Evaluate(root) };
            var layer = new List<Plan>();
            int nodes = 0;
            foreach (Offer offer in offers)
            {
                foreach (Step step in Open(root, offer))
                {
                    if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    int bonus = Preference(root, step);
                    var plan = new Plan { First = step, State = step.After,
                        Preference = bonus, Score = Evaluate(step.After) + bonus };
                    if (plan.Score > best.Score) best = plan;
                    layer.Add(plan);
                    nodes++;
                    if (layer.Count >= layerLimit) break;
                }
                if (layer.Count >= layerLimit) break;
            }
            for (int depth = 1; depth < depthLimit && layer.Count > 0 && nodes < nodeLimit; depth++)
            {
                var next = new List<Plan>();
                foreach (Plan line in layer.OrderByDescending(c => c.Score).Take(width))
                {
                    if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    foreach (Position state in Extend(line.State))
                    {
                        if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                        var child = new Plan { First = line.First, State = state,
                            Preference = line.Preference, Score = Evaluate(state) + line.Preference };
                        if (child.Score > best.Score) best = child;
                        next.Add(child);
                        if (++nodes >= nodeLimit || next.Count >= layerLimit) break;
                    }
                    if (nodes >= nodeLimit || next.Count >= layerLimit) break;
                }
                layer = next;
            }
            return best;
        }


        private bool Window()
        {
            if (Monster(CardId.Merrymaker) || Monster(CardId.Champion) || Monster(CardId.Drastrius) || Monster(CardId.Graflareio)
                || Monster(CardId.Knight) || Monster(CardId.Jupiter) || Monster(CardId.Diactorus)
                || Monster(CardId.Drastea) || Monster(CardId.Patron)) return false;
            return !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Elara, CardId.Amalthe, CardId.Medius)
                && !c.IsDisabled());
        }

        private void ObserveOffers(MainPhase menu)
        {
            observedOffers = new List<Offer>();
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                ClientCard card = menu.ActivableCards[i];
                int desc = menu.ActivableDescs[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !Managed(card.Id) || IsFour(card.Id)
                    || desc != -1 && desc != 0 && desc != Util.GetStringId(card.Id, 0) && !(card.Id == CardId.Jupredo && desc == 1160)
                    || DefaultCheckWhetherCardIsNegated(card) || card.IsSpell() && DefaultCheckWhetherSpellActivateWillBeNegated(card))
                    continue;
                if (card.Id == CardId.Terminus && menu.CanBattlePhase && Bot.HasAttackingMonster()) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                    Description = desc, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SummonableCards.Count; i++)
            {
                var card = menu.SummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !IsFour(card.Id)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
                    Description = -1, Index = i, Location = card.Location });
            }
        }

        private Plan Decide(MainPhase menu)
        {
            var elapsed = Stopwatch.StartNew();
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(disconnected.Token))
            {
                budget.CancelAfter(DeadlineMs);
                bool entered = false;
                try
                {
                    ObserveOffers(menu);
                    if (observedOffers.Count == 0 || !Bot.DeckTrackingActive) return null;
                    int remaining = DeadlineMs - (int)elapsed.ElapsedMilliseconds;
                    if (remaining <= 0 || !(entered = SearchSlots.Wait(remaining, budget.Token))) return null;
                    var root = Observe();
                    Plan plan = Search(root, observedOffers, elapsed, budget.Token);
                    if (budget.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    return plan;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered) SearchSlots.Release();
                }
            }
        }

        private bool Planned(bool fallback)
        {
            MainPhase menu = Duel.MainPhase;
            if (disconnected.IsCancellationRequested) return false;
            if (Card.Location != CardLocation.Hand || !Window()) return fallback;
            if (Duel.Player != 0 || menu == null || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || CurrentTiming != -1 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return fallback;
            if (!ReferenceEquals(prepared, menu))
            {
                Reconcile();
                prepared = menu;
                choice = Decide(menu);
            }
            if (choice == null) return fallback;
            Step step = choice.First;
            if (step == null) return false;
            Offer offer = step.Offer;
            if (offer.Id != Card.Id || offer.Kind != Type || offer.Location != Card.Location
                || offer.Description != ActivateDescription) return false;
            IList<ClientCard> cards = Type == ExecutorType.Summon ? menu.SummonableCards
                : Type == ExecutorType.SpSummon ? menu.SpecialSummonableCards : menu.ActivableCards;
            if (offer.Index >= cards.Count || !ReferenceEquals(cards[offer.Index], Card)) return false;
            expected = step;
            pendingSearch = step.Payment;
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.Id).OrderBy(id => id)))
                Logger.DebugWriteLine("DoomZ observed a different outcome for " + expected.Offer.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
        }

        // Track the actual use of once-per-turn effects even if a link was
        // negated. Success (equips, bodies and searches) is read from the field.
        private readonly HashSet<int> usedDescriptions = new HashSet<int>();

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0) return;
            if (raidersStarter != null && link.RelatedCard == raidersStarter)
            {
                raidersStarter = link.IsActivateCode(CardId.Raiders) && !Duel.IsCurrentSolvingChainNegated()
                    && Grave(CardId.Drastea) ? Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Elara)) : null;
            }
            if (link.IsActivateCode(CardId.Graflareio) && link.HasLocation(CardLocation.MonsterZone)
                && link.ActivateDescription == Util.GetStringId(CardId.Graflareio, 1))
                stoppedGraflareio = Duel.IsCurrentSolvingChainNegated() ? link.RelatedCard : null;
            if (link.ActivateDescription > 0) usedDescriptions.Add(link.ActivateDescription);
            if (link.IsActivateCode(CardId.Change) && !link.HasLocation(CardLocation.Grave)) changeSpent = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (expected != null && expected.Offer.Id == link.ActivateId) expected = null;
                return;
            }
            if (link.IsActivateCode(CardId.Terminus) && !link.HasLocation(CardLocation.Grave)) patronOnly = true;
            if (link.IsActivateCode(CardId.Raiders) && link.ActivateDescription == Util.GetStringId(CardId.Raiders, 0))
                xyzOnly = true;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            if (Duel.Turn == 1) CheckList();
            usedDescriptions.Clear();
            stoppedGraflareio = null;
            raidersStarter = null;
            normalSpent = patronOnly = changeSpent = xyzOnly = afterBattle = false;
            commandTarget = null;
            pendingSearch = 0;
            expected = null;
            RetireMenu();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) normalSpent = true;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            raidersStarter = null;
            if (Duel.Phase == DuelPhase.Main2) afterBattle = true;
            Reconcile();
            RetireMenu();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            if (Duel.CurrentChain.Count == 0 && card != raidersStarter) raidersStarter = null;
            base.OnChaining(player, card);
            RetireMenu();
        }

        public override void OnChainEnd()
        {
            if (raidersStarter != null && !raidersStarter.IsCode(CardId.Elara)) raidersStarter = null;
            base.OnChainEnd();
            pendingSearch = 0;
            commandTarget = null;
            RetireMenu();
        }

        private bool Used(int id, int offset)
        {
            return usedDescriptions.Contains(Util.GetStringId(id, offset));
        }

        private bool Monster(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool Accessible(int id)
        {
            return Hand(id) || Bot.HasInSpellZone(id);
        }

        private bool ChangeInChain()
        {
            return Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Change)
                && !c.HasLocation(CardLocation.Grave));
        }

        private bool EnemyMonster()
        {
            return Enemy.GetFaceupMonsters().Count > 0;
        }

        public DoomZExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            AddExecutor(ExecutorType.GoToBattlePhase, () => Enemy.GetMonsterCount() == 0 && DirectWin()
                || Bot.GetFaceupMonsters().Any(c => c.IsAttack() && !c.Attacked && (!patronOnly || PowerPatron(c.Id))
                    && c.GetAttackPower() >= Enemy.LifePoints && Lethal(c, Enemy.GetFaceupMonsters()) != null)
                || Bot.GetFaceupMonsters().Any(c => c.CanDirectAttack && c.IsAttack() && !c.Attacked
                    && c.GetAttackPower() >= Enemy.LifePoints && (!patronOnly || PowerPatron(c.Id))));
            AddExecutor(ExecutorType.Activate, CardId.Drastrius, DrastriusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Drastea, () => Ready() && ChangeInChain()
                && ActivateDescription == Util.GetStringId(CardId.Drastea, 1) && DrasteaEffect());
            AddExecutor(ExecutorType.Activate, CardId.Varudras, () => Ready() && (Respond()
                || (Card.Location == CardLocation.Grave || Bot.BattlingMonster == Card) && EnemyBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Destruction, UseDestruction);

            AddExecutor(ExecutorType.Summon, CardId.Elara, () => Planned(!Monster(CardId.Elara)));
            AddExecutor(ExecutorType.Summon, CardId.Amalthe, () => Planned(!Monster(CardId.Amalthe) && !Monster(CardId.Elara)));
            AddExecutor(ExecutorType.Activate, CardId.Elara, SmallDragon);
            AddExecutor(ExecutorType.Activate, CardId.Amalthe, SmallDragon);
            AddExecutor(ExecutorType.Activate, CardId.Diactorus, () => Ready() && (Card.Location == CardLocation.Grave
                || EnemyMonster() && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Jupredo))));
            AddExecutor(ExecutorType.SpSummon, CardId.Graflareio, OverlayGraflareio);
            AddExecutor(ExecutorType.Activate, CardId.Graflareio, () => Ready() && (Card.Location == CardLocation.Grave
                || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Adrasteia, () => Planned(UseAdrasteia()));
            AddExecutor(ExecutorType.Activate, CardId.Patron, PatronEffect);
            AddExecutor(ExecutorType.Activate, CardId.Medius, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, () => (ClockworkLine() || VidoliaBridge()) && !xyzOnly && !Monster(CardId.Patron)
                && !Used(CardId.Raiders, 0) && Overlay(CardId.Jupredo));
            AddExecutor(ExecutorType.Activate, CardId.Jupredo, () => Planned(JupredoEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Vidolium, VidoliumEffect);
            AddExecutor(ExecutorType.Activate, CardId.Raiders, () => Planned(UseRaiders()));
            AddExecutor(ExecutorType.Activate, CardId.Doomdurg, () => Ready() && CommandPair() && Card.IsFacedown());
            AddExecutor(ExecutorType.Activate, CardId.Change, () => CommandPair() && Field(CardId.Doomdurg) && UseChange());
            AddExecutor(ExecutorType.SpSummon, CardId.Diactorus, () => !DefaultCheckWhetherBotCanSearch()
                && Accessible(CardId.Destruction) && !Monster(CardId.Diactorus) && !Monster(CardId.Drastrius)
                && Pair(4, CardId.Medius, CardId.Elara, CardId.Amalthe));
            AddExecutor(ExecutorType.SpSummon, CardId.Merrymaker, () => !Monster(CardId.Champion) && Pair(4, CardId.Elara, CardId.Amalthe, CardId.Medius));
            AddExecutor(ExecutorType.Activate, CardId.Merrymaker, () => Ready() && Duel.Player == 1
                && ActivateDescription == Util.GetStringId(CardId.Merrymaker, 1) && (Util.IsChainTarget(Card) || EnemyMonster()));
            AddExecutor(ExecutorType.SpSummon, CardId.Champion, () => Overlay(CardId.Merrymaker));
            AddExecutor(ExecutorType.Activate, CardId.Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Monster(CardId.Regulus) && !Monster(CardId.Patron) && !Monster(CardId.Graflareio));
            AddExecutor(ExecutorType.Activate, CardId.Drastea, () => Planned(DrasteaEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Doomdurg, () => Ready() && (Card.Location == CardLocation.Hand || Card.IsFacedown())
                && (Monster(CardId.Drastea) || Monster(CardId.Drastrius)));
            AddExecutor(ExecutorType.Activate, CardId.Change, () => Planned(UseChange()));

            AddExecutor(ExecutorType.Activate, CardId.Terminus, () => Planned(UseTerminus()));
            AddExecutor(ExecutorType.Summon, CardId.Medius, () => Planned(!Monster(CardId.Medius)));
            AddExecutor(ExecutorType.Activate, CardId.Vidolia, UseVidolia);
            AddExecutor(ExecutorType.SpSummon, CardId.Varudras, () => Pair(10, CardId.Jupredo));
            AddExecutor(ExecutorType.Activate, CardId.Jupiter, () => Ready() && (ActivateDescription == Util.GetStringId(CardId.Jupiter, 1)
                || Card.Overlays.Contains(CardId.Drastea) || Grave(CardId.Drastea) || Grave(CardId.Elara)
                || Grave(CardId.Amalthe) || EnemyBoard()));
            AddExecutor(ExecutorType.SpSummon, CardId.Jupiter, JupiterOverlay);
            AddExecutor(ExecutorType.Activate, CardId.Medius, () => Ready() && Card.Location == CardLocation.Grave
                && !Monster(CardId.Champion) && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Patron))
                && Bot.Hand.Any(c => c.IsCode(CardId.Patron, CardId.Jupredo, CardId.Vidolium, CardId.Medius)));
            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Ready() && ActivateDescription == Util.GetStringId(CardId.Knight, 1)
                && Monster(CardId.Patron) && Grave(CardId.Jupredo) && Monster(CardId.Jupredo) && !Monster(CardId.Varudras));
            AddExecutor(ExecutorType.Summon, CardId.Patron, () => !Monster(CardId.Patron) && (PatronWithJupredo(true)
                || Monster(CardId.Medius) || Monster(CardId.Elara)
                || Monster(CardId.Amalthe) || Hand(CardId.Drastea)));
            AddExecutor(ExecutorType.SpSummon, CardId.Diactorus, () => !Used(CardId.Graflareio, 1) && Pair(4, CardId.Medius, CardId.Elara, CardId.Amalthe));
            AddExecutor(ExecutorType.SpellSet, CardId.Destruction, () => !Bot.HasInSpellZone(CardId.Destruction));
            AddExecutor(ExecutorType.MonsterSet, CardId.Patron, () => !normalSpent && Bot.GetMonsterCount() == 0
                && !Hand(CardId.Drastea) && !Hand(CardId.Raiders)
                && (EnemyMonster() || Bot.Hand.Count(c => c.IsCode(CardId.AshBlossomJoyousSpring,
                    CardId.CalledByTheGrave, CardId.InfiniteImpermanence))
                    + Bot.GetSpells().Count(c => c.IsCode(CardId.CalledByTheGrave, CardId.InfiniteImpermanence)) < 2));
            AddExecutor(ExecutorType.SpellSet, CardId.InfiniteImpermanence, FifthZone);
            FinishRoutes();
        }

        // Destruction equips from its existing slot. Drastea can take the
        // Command as material, freeing space when the Xyz summon resolves.
        private bool FifthZone()
        {
            return Util.IsTurn1OrMain2() && Bot.GetSpellCountWithoutField() == 4
                && Bot.GetSpells().Any(c => c.IsCode(CardId.Destruction) && c.IsFacedown())
                && !Bot.HasInSpellZone(CardId.InfiniteImpermanence) && !RecoveryBlocked()
                && !Monster(CardId.Drastrius) && Bot.HasInExtra(CardId.Drastrius) && !Used(CardId.Drastea, 1)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Drastea) && !c.IsDisabled()
                    && c.Level == 8 && c.EquipCards.Any(e => e.IsCode(CardId.Doomdurg)
                        && e.Controller == 0 && e.IsFaceup() && e.Location == CardLocation.SpellZone));
        }

        private bool DrawPressure()
        {
            return Util.IsTurn1OrMain2() && (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool ShortLine()
        {
            return enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                || Bot.DeckTrackingActive && !Accessible(CardId.Vidolia) && !Bot.HasInDeck(CardId.Vidolia);
        }

        private bool DirectWin()
        {
            return Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && (!patronOnly || PowerPatron(c.Id)))
                .Sum(c => Math.Max(0, c.GetAttackPower())) >= Enemy.LifePoints;
        }

        private ClientCard Lethal(ClientCard attacker, IList<ClientCard> legal)
        {
            foreach (var target in legal.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.Attack))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (attacker.RealPower - target.RealPower >= Enemy.LifePoints && OnPreBattleBetween(attacker, target)
                    && attacker.RealPower - target.RealPower >= Enemy.LifePoints) return target;
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            foreach (var attacker in attackers.OrderByDescending(c => c.GetAttackPower()))
            {
                if (attacker.GetAttackPower() < Enemy.LifePoints || patronOnly && !PowerPatron(attacker.Id)) continue;
                if (defenders.Count == 0 || attacker.CanDirectAttack) return AI.Attack(attacker, null);
                var target = Lethal(attacker, defenders);
                if (target != null) return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            var target = attacker == null ? null : Lethal(attacker, legalTargets);
            return target == null ? base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable)
                : new List<ClientCard> { target };
        }

        // A second detach spends next turn's negate and the attack trigger.
        // Do not pay for a card already leaving after its activation was negated.
        private ClientCard VarudrasTarget(IEnumerable<ClientCard> cards)
        {
            int index = Duel.SolvingChainIndex - 2;
            var negated = index >= 0 && index < Duel.CurrentChainInfo.Count ? Duel.CurrentChainInfo[index].RelatedCard : null;
            return cards.Where(c => c != null && c.Controller == 1 && c.IsFaceup() &&
                (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone
                    && c != negated && c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum)))
                .OrderByDescending(c => !c.IsDisabled() && c.IsFloodgate())
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone && c.IsExtraCard())
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone && c.Attack >= 2000)
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        // Recompute the route for each offer. An equipped Dragon has two
        // competing quick effects if D.O.O.M.D.U.R.G. is attached.
        private bool SmallDragon()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (ActivateDescription != Util.GetStringId(Card.Id, 1))
                return Card.IsCode(CardId.Elara) || DefaultCheckWhetherBotCanSearch();
            return Card.EquipCards.Count > 0 && (Duel.Player == 1 || !Used(CardId.Graflareio, 1)
                && Bot.GetFaceupMonsters().Count(c => c.Level == 4) < 2);
        }

        private bool Overlay(int id)
        {
            ClientCard material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.CurrentCode == id);
            if (material == null) return false;
            AI.SelectMaterials(material);
            return true;
        }

        private bool OverlayGraflareio()
        {
            if (DrawPressure() && (Monster(CardId.Drastrius) || Accessible(CardId.Destruction))) return false;
            if (Used(CardId.Graflareio, 1) || Monster(CardId.Graflareio) || !DefaultCheckWhetherBotCanSearch()) return false;
            return Overlay(CardId.Diactorus) || (Grave(CardId.Amalthe) && !Monster(CardId.Champion)
                && !Accessible(CardId.Destruction) && Overlay(CardId.Drastrius));
        }

        // Change + one spare: keep Raiders unused until Jupredo has
        // become Clockwork Knight. Its Xyz-only lock would prevent the Link.
        private bool ClockworkLine()
        {
            return Grave(CardId.Change) && Used(CardId.Amalthe, 0) && !Grave(CardId.Drastea) && !Used(CardId.Patron, 1)
                && !Monster(CardId.Knight) && Bot.HasInExtra(CardId.Knight) && Bot.Hand.Any(c => !c.IsCode(CardId.Raiders, CardId.Drastea));
        }

        // Detaching A.D.R.A.S.T.E.I.A. from the Drastrius stack lets it
        // destroy Graflareio, recover Amalthe and trigger Elara from Deck.
        private bool AmaltheBridge()
        {
            return Grave(CardId.Amalthe) && Grave(CardId.Adrasteia) && !Grave(CardId.Change)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Graflareio) && c.Overlays.Contains(CardId.Drastrius))
                && Bot.LifePoints > 500 && Searchable(CardId.Elara);
        }

        private bool EquippedDrastea()
        {
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Drastea)
                && c.EquipCards.Any(e => e.IsCode(CardId.Doomdurg))
                && c.EquipCards.Any(e => e.IsCode(CardId.Jupredo)));
        }

        private bool CommandPair()
        {
            return Monster(CardId.Elara) && Monster(CardId.Amalthe) && Grave(CardId.Drastea)
                && Accessible(CardId.Doomdurg) && !Accessible(CardId.Destruction);
        }

        private bool UseAdrasteia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave && EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter))
                return Bot.LifePoints > 800;
            if (Card.Location == CardLocation.Grave && AmaltheBridge())
                return !DrawPressure() && (!Accessible(CardId.Raiders) || Hand(CardId.Change));
            if (Card.Location == CardLocation.Grave && ClockworkLine() && Monster(CardId.Graflareio))
                return Bot.LifePoints > 500 && Grave(CardId.Amalthe);
            if (Card.Location == CardLocation.Grave)
                return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Patron, CardId.Jupredo) &&
                    Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank))
                    && (Grave(CardId.Elara) || Grave(CardId.Drastea) || Grave(CardId.Amalthe));
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Card.EquipTarget != null && Card.EquipTarget.IsCode(CardId.Patron, CardId.Jupredo, CardId.Graflareio)
                    && (Grave(CardId.Elara) || Grave(CardId.Drastea) || Grave(CardId.Amalthe) || Hand(CardId.Elara) || Hand(CardId.Amalthe));
            return !Field(CardId.Adrasteia) && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Patron) || Monster(CardId.Drastea));
        }

        private bool PatronEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed)
                return DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.MonsterZone && PatronWithJupredo(false)) return true;
            // After the Vidolia Link, Medius is the body the revived Patron
            // can convert. Jupredo has already moved to the Extra Deck.
            if (Card.Location == CardLocation.MonsterZone && Monster(CardId.Knight) && Monster(CardId.Medius)
                && Field(CardId.Vidolia) && Used(CardId.Vidolia, 1) && Used(CardId.Jupredo, 2)
                && Used(CardId.Terminus, 0) && !Monster(CardId.Jupredo) && !DrawPressure()
                && !RecoveryBlocked() && Bot.HasInExtra(CardId.Diactorus)) return true;
            if (Monster(CardId.Knight) || Monster(CardId.Champion)) return Monster(CardId.Jupredo);
            return Monster(CardId.Medius) || !Monster(CardId.Graflareio) && !Grave(CardId.Adrasteia)
                && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Drastea));
        }

        private bool RecoveryBlocked()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() &&
                    c.IsCode(CardId.Kristya, CardId.FossilDyna, CardId.VanityFiend, CardId.Winda))
                || Enemy.HasInSpellZone(CardId.VanityEmptiness, true, true)
                || Enemy.HasInSpellZone(_CardId.ImperialOrder, true, true)
                || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true);
        }

        private static bool OtherStarter(int id)
        {
            return IsFour(id) || id == CardId.Patron || id == CardId.Jupredo || id == CardId.Change
                || id == CardId.Terminus || id == CardId.Vidolia || id == CardId.Raiders || id == CardId.Destruction;
        }

        // A stranded Drastea is a legal destruction at resolution. Elara sets
        // the equip from Deck, so leave a regular S/T zone after placing Raiders.
        private static bool RaidersStarter(Position p)
        {
            return p.Field.Count == 0 && p.Room == 5 && p.Slots > 0 && p.Spells.Contains(CardId.Raiders)
                && p.Hand.Contains(CardId.Drastea) && !p.Hand.Any(OtherStarter)
                && !p.Tax && !p.Fuwalos && p.Search && p.GraveLive && !p.RecoveryBlocked
                && !p.Spent.Contains(CardId.Elara) && !p.Spent.Contains(CardId.Graflareio)
                && !p.Spent.Contains(CardId.Raiders) && p.Deck.Contains(CardId.Elara)
                && !p.Spells.Contains(CardId.Adrasteia) && p.Deck.Contains(CardId.Adrasteia)
                && p.Extra.Contains(CardId.Diactorus) && p.Extra.Contains(CardId.Graflareio);
        }

        // If Vidolia supplied our only monster, convert it before any Xyz
        // restriction. The face-up Extra Deck trigger can then find Terminus.
        private bool VidoliaBridge()
        {
            bool depleted = DepletedPatronLine() && !changeSpent && Searchable(CardId.Change)
                && Bot.HasInDeck(CardId.Amalthe) && !DefaultCheckWhetherCardIdIsNegated(CardId.Change);
            return !disconnected.IsCancellationRequested && Util.IsTurn1OrMain2()
                && Bot.GetMonsterCount() == 1 && Monster(CardId.Jupredo) && Field(CardId.Vidolia)
                && Used(CardId.Vidolia, 1) && !Used(CardId.Jupredo, 2) && !Used(CardId.Terminus, 0)
                && !Used(CardId.Medius, 0) && !normalSpent && !DrawPressure() && !RecoveryBlocked()
                && !Bot.Hand.Any(c => OtherStarter(c.Id) && !(depleted && c.IsCode(CardId.Patron, CardId.Destruction)))
                && Bot.SpellZone.Take(5).Any(c => c == null)
                && !DefaultSpellMustSetFirst() && !DefaultCheckWhetherCardIdIsNegated(CardId.Jupredo)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                && (depleted || Searchable(CardId.Terminus) && Bot.HasInDeck(CardId.Medius) && Bot.HasInDeck(CardId.Patron));
        }

        // Jupiter alone cannot equip Destruction. If Vidolia spent one
        // Patron and the last is in hand, Terminus cannot send another.
        // Jupredo can find Change instead. Amalthe then searches Elara.
        private bool DepletedPatronLine()
        {
            return !normalSpent && Bot.DeckTrackingActive && Field(CardId.Vidolia) && Used(CardId.Vidolia, 1)
                && Hand(CardId.Patron) && !Bot.HasInDeck(CardId.Patron) && !Grave(CardId.Patron)
                && Accessible(CardId.Destruction) && !Used(CardId.Amalthe, 0) && !Used(CardId.Elara, 0)
                && Searchable(CardId.Elara) && Bot.HasInDeck(CardId.Adrasteia) && Bot.HasInExtra(CardId.Diactorus)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Amalthe) && !DefaultCheckWhetherCardIdIsNegated(CardId.Elara)
                && !DrawPressure() && !RecoveryBlocked();
        }

        private bool PatronWithJupredo(bool summon)
        {
            if (disconnected.IsCancellationRequested || !Util.IsTurn1OrMain2() || !Field(CardId.Vidolia) || !Used(CardId.Vidolia, 1)
                || Used(CardId.Patron, 0) || Bot.HasInDeck(CardId.Patron) || !Bot.DeckTrackingActive
                || DrawPressure() || RecoveryBlocked() || DefaultCheckWhetherCardIdIsNegated(CardId.Patron)
                || !Bot.HasInExtra(CardId.Jupiter) || !Bot.SpellZone.Take(5).Any(c => c == null)
                || Bot.GetMonsterCount() != (summon ? 1 : 2) || summon && normalSpent) return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Jupredo) && c.Level == 10
                && !c.IsMonsterNotBeXyzMaterial());
        }

        // A stopped Raiders ignition leaves the face-up Spell in place.
        // Destroy it with Drastea, but do not grant its shared trigger again.
        private static bool RecoverDrastea(Position p)
        {
            return p.Room == 5 && p.Field.Count == 0 && p.Spells.Contains(CardId.Raiders)
                && p.Spent.Contains(CardId.Raiders) && !p.Spent.Contains(CardId.Drastea)
                && !p.Tax && !p.Fuwalos && !p.RecoveryBlocked && p.Deck.Contains(CardId.Doomdurg)
                && p.Extra.Contains(CardId.Drastrius);
        }

        private bool UseRaiders()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return EnemyMonster();
            if (DrawPressure() && (Monster(CardId.Graflareio) || Monster(CardId.Drastrius) || Monster(CardId.Diactorus)))
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(CardId.Raiders);
            if (Hand(CardId.Drastea) && Bot.GetMonsterCount() == 0 && Card.Location == CardLocation.SpellZone
                && Bot.DeckTrackingActive && Util.IsTurn1OrMain2() && !DefaultSpellMustSetFirst()
                && ActivateDescription == Util.GetStringId(CardId.Raiders, 0) && Duel.Player == 0
                && Duel.MainPhase != null && Duel.CurrentChain.Count == 0 && CurrentTiming == -1
                && !AI.SelectingEffectYn && !disconnected.IsCancellationRequested && RaidersStarter(Observe()))
            {
                raidersStarter = Card;
                return true;
            }
            if (Monster(CardId.Knight)) return Monster(CardId.Jupiter) && Field(CardId.Patron);
            if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo) && Field(CardId.Graflareio))
                return !Field(CardId.Patron) && Bot.HasInDeck(CardId.Jupredo);
            if (Monster(CardId.Graflareio) || Field(CardId.Jupredo) || Hand(CardId.Jupredo)) return true;
            if (Monster(CardId.Champion) || Monster(CardId.Drastrius) || Monster(CardId.Drastea)) return false;
            return Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara) || Hand(CardId.Destruction)
                || Hand(CardId.Raiders) && Bot.GetMonsterCount() == 0
                || Monster(CardId.Elara) && !Accessible(CardId.Adrasteia) && !Hand(CardId.Drastea)
                || Monster(CardId.Amalthe) && !Hand(CardId.Drastea);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Champion, 2))
                return EnemyBoard() || Monster(CardId.Jupiter) && Monster(CardId.Drastea) && Field(CardId.Doomdurg);
            return Searchable(CardId.Regulus);
        }

        private bool DrasteaEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (Card.Location == CardLocation.Hand && Monster(CardId.Knight) && Monster(CardId.Jupiter)
                && Monster(CardId.Amalthe) && !Monster(CardId.Champion) && Grave(CardId.Elara)) return false;
            if (Card.Location == CardLocation.Hand)
                return Bot.GetSpells().Any(c => c.IsFaceup() && c.IsCode(CardId.Patron, CardId.Jupredo, CardId.Diactorus, CardId.Graflareio))
                    || Monster(CardId.Amalthe) || Monster(CardId.Patron) || Monster(CardId.Elara) && !Accessible(CardId.Adrasteia)
                    || Monster(CardId.Graflareio) && !Accessible(CardId.Raiders) || Field(CardId.Raiders) && !Monster(CardId.Drastrius);
            if (Card.EquipCards.Count == 0 || Monster(CardId.Drastrius)) return false;
            if (Duel.Player == 0 && Monster(CardId.Elara) && Grave(CardId.Amalthe) && Grave(CardId.Drastrius)
                && Accessible(CardId.Destruction) && !EnemyMonster()) return false;
            if (Duel.Player == 1) return EnemyMonster() || Respond() || Duel.Phase == DuelPhase.End;
            if (EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter) && (Card.EquipCards.Count >= 3
                || Grave(CardId.Adrasteia) && Bot.LifePoints > 800 && !Used(CardId.Adrasteia, 1))) return false;
            if (Card.EquipCards.Any(c => c.IsCode(CardId.Adrasteia))) return true;
            // Save Drastea for Jupiter when Change can summon Jupredo.
            // D.O.O.M.D.U.R.G. can still chain to destroy Change itself.
            if (ChangeInChain() && Hand(CardId.Jupredo) && Grave(CardId.Adrasteia)
                && Bot.HasInExtra(CardId.Jupiter) && Bot.LifePoints > 800 && !EnemyMonster()) return false;
            // Stack the command above the Xyz effect and the Change activation.
            if (ChangeInChain()) return Bot.Hand.Count > 0 && !Used(CardId.Jupredo, 2) && Bot.HasInDeck(CardId.Jupredo);
            return EnemyMonster() || Accessible(CardId.Destruction) && !Used(CardId.Jupredo, 2);
        }

        private bool FireCommand()
        {
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 && Duel.MainPhase.CanBattlePhase
                && !patronOnly && Card.IsAttack() && !Card.Attacked && !Card.IsDisabled()
                && Card.GetAttackPower() + 100 * Math.Max(Card.Level, Card.Rank) >= Enemy.LifePoints)
            {
                commandTarget = Bot.GetSpells().Where(c => c.IsFaceup() && c.EquipTarget != Card)
                    .OrderByDescending(c => c.Id == CardId.Raiders || c.Id == CardId.Jupredo).FirstOrDefault();
                if (commandTarget != null) return true;
            }
            if (ChangeInChain()) return true;
            if (Duel.Player == 0 && EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter)) return false;
            if (Duel.Player == 1) return Field(CardId.Raiders) && !Used(CardId.Raiders, 0) && EnemyMonster();
            return Bot.GetSpells().Any(c => c.IsCode(CardId.Jupredo) && c.IsFaceup()) && !Used(CardId.Jupredo, 2);
        }

        private bool DrastriusEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (ActivateDescription == Util.GetStringId(CardId.Drastrius, 1)) return Respond();
            return EnemyMonster();
        }

        private bool UseDestruction()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Monster(CardId.Drastea) || Monster(CardId.Drastrius)
                || Monster(CardId.Jupiter) || Monster(CardId.Elara) && Monster(CardId.Amalthe) && Grave(CardId.Drastea);
            return Duel.Player == 1 && (Monster(CardId.Drastrius) || Monster(CardId.Diactorus) || Monster(CardId.Graflareio));
        }

        // A stopped search has already paid Adrasteia. Destroy Patron
        // from the Deck to find Raiders, which can destroy the spent Xyz on resolution.
        private bool RecoverGraflareio()
        {
            return stoppedGraflareio != null && Bot.GetMonsterCount() == 1 && Bot.GetFaceupMonsters().Contains(stoppedGraflareio)
                && Grave(CardId.Adrasteia) && !Used(CardId.Patron, 1) && !Used(CardId.Raiders, 0)
                && !Accessible(CardId.Raiders) && Searchable(CardId.Raiders) && Bot.HasInDeck(CardId.Patron)
                && Bot.HasInDeck(CardId.Amalthe) && !DefaultCheckWhetherCardIdIsNegated(CardId.Patron)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Raiders) && !DefaultSpellMustSetFirst()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                && !RecoveryBlocked() && !DrawPressure();
        }

        private bool UseChange()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            if (Duel.Player == 1 || Duel.GetCurrentChainCard() != null) return false;
            if (CommandPair()) return true;
            if (!changeSpent && Card.Location == CardLocation.Hand && Util.IsTurn1OrMain2() && RecoverGraflareio()) return true;
            if (Monster(CardId.Drastea) || Monster(CardId.Drastrius))
                return (Field(CardId.Doomdurg) || Bot.GetFaceupMonsters().Any(c => c.Overlays.Contains(CardId.Doomdurg)))
                    && !Accessible(CardId.Destruction);
            return !Monster(CardId.Elara) && !Monster(CardId.Amalthe) && !Monster(CardId.Graflareio)
                && !Monster(CardId.Champion) && !Hand(CardId.Elara) && !Hand(CardId.Amalthe);
        }

        private bool UseTerminus()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Enemy.BattlingMonster != null;
            if (!DefaultCheckWhetherBotCanSearch() || !afterBattle && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.HasAttackingMonster()) return false;
            return Bot.GetMonsterCount() == 0 || Bot.ExtraDeck.Any(c => c.IsCode(CardId.Jupredo) && c.IsFaceup());
        }

        private bool VidoliumEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            return Grave(CardId.Patron) && (Monster(CardId.Medius) || Monster(CardId.Knight) || Monster(CardId.Champion)) || Grave(CardId.Jupredo) || Hand(CardId.Jupredo) || Hand(CardId.Patron);
        }

        private bool UseVidolia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(CardId.Vidolia);
            return Bot.Hand.Any(c => !c.IsCode(CardId.Destruction, CardId.Drastea)) && Bot.HasInDeck(CardId.Jupredo)
                && (Monster(CardId.Jupredo) || !Monster(CardId.Varudras));
        }

        private bool JupredoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
                return !Field(CardId.Jupredo) && !Monster(CardId.Graflareio) && (Accessible(CardId.Raiders) && !Used(CardId.Raiders, 0)
                    || Bot.GetMonsterCount() == 0 && (Hand(CardId.Drastea) || Hand(CardId.Patron))
                    || EnemyBoard() && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara)) && !Monster(CardId.Champion));
            if (Card.Location == CardLocation.SpellZone)
                return !Accessible(CardId.Raiders) && (EnemyBoard() || Bot.GetMonsterCount() == 0 && !normalSpent)
                    && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara));
            if (Card.Location == CardLocation.MonsterZone)
                return !Monster(CardId.Knight) && !EquippedDrastea() && Bot.GetFaceupMonsters().Count(c => c.Level == 10) < 2 && !Grave(CardId.Adrasteia)
                    && !Accessible(CardId.Vidolia) && Bot.Deck.Count > 5;
            return false;
        }

        private bool JupiterOverlay()
        {
            ClientCard target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.EquipCards.Count >= 3
                && c.IsCode(CardId.Drastea, CardId.Jupiter) && !c.EquipCards.Any(x => x.IsCode(CardId.Destruction)));
            if (target == null) return false;
            AI.SelectMaterials(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = RouteLink();
            if (desc == Util.GetStringId(CardId.Varudras, 3) && link == null) return false;
            if (link != null)
            {
                if (desc == Util.GetStringId(CardId.Graflareio, 3))
                {
                    // With a spare card, Raiders should break Graflareio and
                    // summon a second body. Elara alone needs Patron first.
                    if (DrawPressure() && Accessible(CardId.Destruction)) return false;
                    bool shortElara = Grave(CardId.Adrasteia) && !Grave(CardId.Amalthe) && !Grave(CardId.Patron)
                        && (ShortLine() || Bot.Hand.All(c => c.IsCode(CardId.Raiders)));
                    if (AmaltheBridge() && Hand(CardId.Change) && !EnemyBoard()) return false;
                    return EnemyBoard() || shortElara || !Accessible(CardId.Raiders) || Used(CardId.Raiders, 0);
                }
                if (desc == Util.GetStringId(CardId.Jupredo, 3)) return EnemyBoard();
                if (desc == Util.GetStringId(CardId.Varudras, 3))
                    return link.IsActivateCode(CardId.Varudras)
                        && VarudrasTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null;
                if (desc == Util.GetStringId(CardId.Jupiter, 3))
                    return EnemyBoard();
                if (desc == Util.GetStringId(CardId.Diactorus, 2) || desc == Util.GetStringId(CardId.Drastrius, 2))
                    return EnemyMonster();
                if (desc == Util.GetStringId(CardId.Drastea, 2)) return true;
                if (desc == Util.GetStringId(CardId.Change, 2))
                    return Hand(CardId.Elara) || Hand(CardId.Amalthe) || Hand(CardId.Drastea) && !Monster(CardId.Drastea)
                        || Hand(CardId.Jupredo) && Monster(CardId.Drastea) && Grave(CardId.Adrasteia);
                if (desc == Util.GetStringId(CardId.Terminus, 2)) return DefaultCheckWhetherBotCanSearch();
                if (desc == Util.GetStringId(CardId.Jupredo, 4))
                    return Bot.Hand.Any(c => !c.IsCode(CardId.Destruction, CardId.Drastea, CardId.Regulus));
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(CardId.Raiders) && Monster(CardId.Knight) && Monster(CardId.Jupiter) && options.Contains(1190))
                    return options.IndexOf(1190);
                if (link.IsActivateCode(CardId.Raiders, CardId.Medius, CardId.Vidolia) && options.Contains(1152))
                    return options.IndexOf(1152);
                if (link.IsActivateCode(CardId.Vidolium) && options.Contains(Util.GetStringId(CardId.Vidolium, 1)))
                    return options.IndexOf(Util.GetStringId(CardId.Vidolium, 1));
                if (link.IsActivateCode(CardId.Champion) && options.Contains(Util.GetStringId(CardId.Champion, 4)))
                    return options.IndexOf(Util.GetStringId(CardId.Champion, 4));
                if (link.IsActivateCode(CardId.Diactorus) && options.Contains(1190)) return options.IndexOf(1190);
            }
            return base.OnSelectOption(options);
        }

        // Prompt ownership follows the real activation / solving link. This
        // also handles a destroyed equipped Patron and granted Command effects.
        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return null;
            if (source == CardId.Change && hint == HintMsg.Destroy && expected != null
                && expected.Offer.Id == source && expected.Target != 0)
            {
                var target = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck
                    && c.Id == expected.Target);
                if (target != null && min <= 1 && max >= 1) return new[] { target };
            }
            if (source == CardId.Terminus && expected != null && expected.Offer.Id == source)
            {
                int id = hint == HintMsg.AddToHand ? pendingSearch : expected.Target;
                if (id > 0 && cards.Any(c => c.Controller == 0 && c.Id == id)) return Prefer(cards, min, max, id);
            }
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == CardId.Graflareio) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Medius, CardId.Diactorus);
                if (source == CardId.Drastrius) return Prefer(cards, min, max, CardId.Drastea, CardId.Adrasteia, CardId.Jupredo);
                if (source == CardId.Jupiter) return Prefer(cards, min, max, CardId.Drastea, CardId.Jupredo, CardId.Jupiter);
                return null;
            }
            ChainInfo link = RouteLink();
            if (link != null && link.ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1) && hint == HintMsg.Destroy)
                return commandTarget != null && cards.Contains(commandTarget) && min <= 1 && max >= 1
                    ? new[] { commandTarget } : Duel.Player == 1 ? Prefer(cards, min, max, CardId.Raiders, CardId.Jupredo, CardId.Patron)
                    : Prefer(cards, min, max, CardId.Change, CardId.Jupredo, CardId.Raiders, CardId.Patron);

            switch (source)
            {
                case CardId.Elara:
                    if (hint == HintMsg.Set)
                    {
                        if (raidersStarter != null && link != null && link.RelatedCard == raidersStarter
                            && Monster(CardId.Elara) && Grave(CardId.Drastea) && !Accessible(CardId.Adrasteia))
                            return Prefer(cards, min, max, CardId.Adrasteia, CardId.Doomdurg, CardId.Destruction);
                        if (Grave(CardId.Drastea) && !Accessible(CardId.Doomdurg)) return Prefer(cards, min, max, CardId.Doomdurg, CardId.Destruction);
                        if (!Accessible(CardId.Adrasteia)) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Raiders, CardId.Destruction);
                        return Prefer(cards, min, max, CardId.Destruction, CardId.Raiders, CardId.Change);
                    }
                    return Prefer(cards, min, max, CardId.Diactorus);
                case CardId.Amalthe:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Diactorus);
                    if (link != null && link.HasLocation(CardLocation.Grave) && Grave(CardId.Change)
                        && (Bot.GetMonsterCount() == 0 || Monster(CardId.Knight) && DepletedPatronLine())) return Prefer(cards, min, max, CardId.Elara, CardId.Drastea);
                    if (Hand(CardId.Drastea)) return Prefer(cards, min, max, CardId.Jupredo, CardId.Elara, CardId.Patron);
                    return Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Jupredo);
                case CardId.Drastea:
                    if (hint == HintMsg.Destroy && Used(CardId.Raiders, 0) && Bot.GetMonsterCount() == 0
                        && Field(CardId.Raiders) && cards.Any(c => c.IsCode(CardId.Raiders) && c.IsFaceup()))
                        return Prefer(cards.Where(c => c.IsFaceup()).ToList(), min, max, CardId.Raiders);
                    if (hint == HintMsg.Destroy && Monster(CardId.Knight) && Monster(CardId.Jupiter))
                        return Prefer(cards, min, max, CardId.Adrasteia, CardId.Patron, CardId.Graflareio);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, CardId.Patron, CardId.Graflareio, CardId.Jupredo, CardId.Diactorus, CardId.Amalthe, CardId.Elara, CardId.Raiders);
                    if (hint == HintMsg.Equip)
                        return !Monster(CardId.Champion) && !Used(CardId.Graflareio, 1) && Grave(CardId.Amalthe)
                            ? Prefer(cards, min, max, CardId.Adrasteia, CardId.Doomdurg)
                            : Prefer(cards, min, max, CardId.Doomdurg, CardId.Adrasteia);
                    return Prefer(cards, min, max, CardId.Drastrius);
                case CardId.Diactorus:
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Doomdurg);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                case CardId.Graflareio:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Graflareio);
                    if (hint == HintMsg.AddToHand && DrawPressure() && !Accessible(CardId.Destruction))
                        return Prefer(cards, min, max, CardId.Destruction, CardId.Raiders);
                    if (hint == HintMsg.AddToHand && Bot.Hand.Count > 0 && !ShortLine() && AmaltheBridge() && !Accessible(CardId.Change))
                        return Prefer(cards, min, max, CardId.Change, CardId.Raiders);
                    if (hint == HintMsg.AddToHand)
                        return Accessible(CardId.Raiders) ? Prefer(cards, min, max, CardId.Change, CardId.Destruction, CardId.Doomdurg)
                            : Prefer(cards, min, max, CardId.Raiders, CardId.Change, CardId.Destruction);
                    if (Monster(CardId.Amalthe) && Grave(CardId.Drastea) && Hand(CardId.Change))
                        return Prefer(cards, min, max, CardId.Elara, CardId.Patron);
                    if (Monster(CardId.Elara) && Grave(CardId.Medius)) return Prefer(cards, min, max, CardId.Amalthe, CardId.Patron);
                    if (Used(CardId.Patron, 1) || ClockworkLine()) return Prefer(cards, min, max, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                    return Prefer(cards, min, max, CardId.Patron, CardId.Jupredo, CardId.Elara, CardId.Amalthe);
                case CardId.Adrasteia:
                    if (hint == HintMsg.SpSummon && Field(CardId.Raiders) && Used(CardId.Raiders, 0)
                        && Used(CardId.Elara, 0) && !Used(CardId.Patron, 1) && Hand(CardId.Change)
                        && Grave(CardId.Graflareio) && Grave(CardId.Drastea) && Grave(CardId.Patron)
                        && !Grave(CardId.Amalthe) && Bot.HasInExtra(CardId.Drastrius)
                        && (Accessible(CardId.Doomdurg) || Searchable(CardId.Doomdurg)))
                        return Prefer(cards, min, max, CardId.Drastea, CardId.Elara);
                    if (hint == HintMsg.SpSummon && (ClockworkLine() || Grave(CardId.Graflareio) && Grave(CardId.Drastea)
                        && Hand(CardId.Change) && !Monster(CardId.Elara))) return Prefer(cards, min, max, CardId.Amalthe, CardId.Elara);
                    if (hint == HintMsg.SpSummon)
                        return Grave(CardId.Drastea) ? Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Amalthe)
                            : Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Drastea);
                    if (link != null && link.HasLocation(CardLocation.Grave))
                    {
                        var safe = cards.Where(c => c.Controller == 0 &&
                            Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank)).ToList();
                        if (EquippedDrastea()) return Prefer(safe, min, max, CardId.Drastea);
                        if (ClockworkLine() || AmaltheBridge()) return Prefer(safe, min, max, CardId.Graflareio, CardId.Patron, CardId.Jupredo);
                        return Prefer(safe, min, max, CardId.Patron, CardId.Jupredo);
                    }
                    return Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Patron, CardId.Drastea);
                case CardId.Doomdurg:
                    return Prefer(cards, min, max, CardId.Drastea, CardId.Drastrius, CardId.Elara);
                case CardId.Patron:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Medius, CardId.Jupredo, CardId.Elara, CardId.Amalthe, CardId.Drastea);
                    if (hint == HintMsg.AddToHand && Monster(CardId.Drastea) && Hand(CardId.Change)
                        && Field(CardId.Raiders) && Used(CardId.Raiders, 0) && Used(CardId.Elara, 0)
                        && Grave(CardId.Graflareio) && !Grave(CardId.Amalthe) && !Accessible(CardId.Doomdurg))
                        return Prefer(cards, min, max, CardId.Doomdurg, CardId.Destruction);
                    if (Monster(CardId.Knight) && hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Destruction, CardId.Change);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Diactorus, CardId.Drastrius, CardId.Jupiter);
                    if (Monster(CardId.Graflareio) || Monster(CardId.Jupiter) && Monster(CardId.Jupredo))
                        return Prefer(cards, min, max, CardId.Raiders, CardId.Change);
                    if (!Monster(CardId.Elara) && !Monster(CardId.Drastea) && !Monster(CardId.Amalthe))
                        return Prefer(cards, min, max, CardId.Elara, CardId.Amalthe);
                    if (Accessible(CardId.Raiders) && !Used(CardId.Raiders, 0) && !Hand(CardId.Jupredo))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Change);
                    return Prefer(cards, min, max, CardId.Change, CardId.Destruction, CardId.Drastea);
                case CardId.Raiders:
                    if (link != null && link.HasLocation(CardLocation.Grave)) return Threat(cards, min, max);
                    if (raidersStarter != null && link != null && link.RelatedCard == raidersStarter)
                    {
                        if (hint == HintMsg.Destroy)
                            return Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(), min, max, CardId.Drastea);
                        if (hint == HintMsg.OperateCard && Grave(CardId.Drastea))
                            return Prefer(cards, min, max, CardId.Elara, CardId.Amalthe);
                    }
                    if (hint == HintMsg.Destroy && Monster(CardId.Knight) && Monster(CardId.Jupiter))
                        return Prefer(cards.Where(c => c.Location == CardLocation.SpellZone).ToList(), min, max, CardId.Patron);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, CardId.Graflareio, CardId.Jupredo, CardId.Patron, CardId.Destruction, CardId.Amalthe, CardId.Elara, CardId.Raiders);
                    if (Monster(CardId.Knight) && Monster(CardId.Jupiter)) return Prefer(cards, min, max, CardId.Drastea, CardId.Elara);
                    if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo)) return Prefer(cards, min, max, CardId.Jupredo);
                    return Grave(CardId.Amalthe) || Grave(CardId.Medius) ? Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Jupredo)
                        : Prefer(cards, min, max, CardId.Amalthe, CardId.Elara, CardId.Jupredo);
                case CardId.Change:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Destruction, CardId.Drastea, CardId.Raiders);
                    if (hint == HintMsg.SpSummon && Monster(CardId.Drastea) && Grave(CardId.Adrasteia))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Amalthe, CardId.Elara, CardId.Drastea);
                    var deck = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck).ToList();
                    if (hint == HintMsg.Destroy && RecoverGraflareio() && deck.Any(c => c.IsCode(CardId.Patron)))
                        return Prefer(deck, min, max, CardId.Patron);
                    if (hint == HintMsg.Destroy && Monster(CardId.Knight) && DepletedPatronLine()
                        && deck.Any(c => c.IsCode(CardId.Amalthe)))
                        return Prefer(deck, min, max, CardId.Amalthe);
                    int[] order = Monster(CardId.Drastea) || Monster(CardId.Drastrius) || CommandPair()
                        ? new[] { CardId.Destruction, CardId.Patron, CardId.Elara, CardId.Amalthe } : new[] { CardId.Patron, CardId.Amalthe, CardId.Elara };
                    if (!CommandPair() && !Monster(CardId.Drastea) && !Monster(CardId.Drastrius) && Bot.Hand.Count > 0 && Bot.HasInExtra(CardId.Knight)
                        && Searchable(CardId.Elara) && !Used(CardId.Amalthe, 0))
                        order = new[] { CardId.Amalthe, CardId.Patron, CardId.Elara };
                    return Prefer(deck, min, max, order) ?? Prefer(cards, min, max, order);
                case CardId.Destruction:
                    if (cards.Any(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Patron, CardId.Elara);
                    if (Monster(CardId.Drastea) && Monster(CardId.Elara) && Grave(CardId.Amalthe)
                        && (ShortLine() || Grave(CardId.Drastrius)))
                        return Prefer(cards, min, max, CardId.Elara, CardId.Drastea);
                    return Prefer(cards, min, max, CardId.Drastrius, CardId.Drastea, CardId.Diactorus, CardId.Graflareio, CardId.Jupiter, CardId.Elara);
                case CardId.Regulus:
                    return Prefer(cards, min, max, CardId.Patron, CardId.Graflareio, CardId.Diactorus, CardId.Jupredo, CardId.Regulus);
                case CardId.Champion:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Regulus);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Doomdurg);
                case CardId.Terminus:
                    if (hint == HintMsg.AddToHand && !normalSpent && Monster(CardId.Knight) && Field(CardId.Vidolia)
                        && Used(CardId.Vidolia, 1) && Used(CardId.Jupredo, 2) && Grave(CardId.Patron)
                        && !Used(CardId.Medius, 0) && !Hand(CardId.Medius))
                        return Prefer(cards, min, max, CardId.Medius, CardId.Vidolium);
                    if (hint == HintMsg.AddToHand)
                        return Grave(CardId.Jupredo) || Monster(CardId.Knight) || Monster(CardId.Champion) ? Prefer(cards, min, max, CardId.Vidolium, CardId.Medius)
                            : Prefer(cards, min, max, CardId.Medius, CardId.Vidolium);
                    if (Monster(CardId.Knight) || Monster(CardId.Champion) && Grave(CardId.Drastea))
                        return Prefer(cards, min, max, CardId.Patron, CardId.Jupredo);
                    return Prefer(cards.Where(c => c.Location == CardLocation.Extra).ToList(), min, max, CardId.Jupredo)
                        ?? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo);
                case CardId.Knight:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, CardId.Jupredo) : Prefer(cards, min, max, CardId.Patron);
                case CardId.Medius:
                    if (hint == HintMsg.ToDeck) return Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(),
                        min, max, CardId.Vidolium, CardId.Medius, CardId.Patron, CardId.Jupredo);
                    return Grave(CardId.Patron) ? Prefer(cards, min, max, CardId.Vidolium, CardId.Patron) : Prefer(cards, min, max, CardId.Patron);
                case CardId.Vidolium:
                    if (hint == HintMsg.SpSummon)
                        return Monster(CardId.Medius) || Monster(CardId.Knight) ? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo) : Prefer(cards, min, max, CardId.Jupredo, CardId.Patron);
                    return Monster(CardId.Jupredo) || Monster(CardId.Knight) || Monster(CardId.Champion) ? Prefer(cards, min, max, CardId.Vidolia, CardId.Jupredo) : Prefer(cards, min, max, CardId.Jupredo, CardId.Vidolia);
                case CardId.Vidolia:
                case CardId.Jupredo:
                    if (source == CardId.Jupredo && hint == HintMsg.AddToHand && link != null && link.HasLocation(CardLocation.Extra)
                        && Monster(CardId.Knight) && !changeSpent && DepletedPatronLine() && Bot.HasInDeck(CardId.Amalthe))
                        return Prefer(cards, min, max, CardId.Change, CardId.Terminus);
                    if (hint == HintMsg.Confirm || hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Jupiter);
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, CardId.Jupredo, CardId.Patron);
                    if (hint == HintMsg.Remove || hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia, CardId.Patron, CardId.Amalthe, CardId.Elara, CardId.Adrasteia, CardId.Raiders,
                            CardId.Jupredo, CardId.Medius, CardId.Change, CardId.Doomdurg, _CardId.AshBlossom, _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max)
                        ?? Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(), min, max, CardId.Patron, CardId.Amalthe, CardId.Elara);
                    if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo))
                        return Prefer(cards, min, max, CardId.Vidolia, CardId.Terminus);
                    if (!Grave(CardId.Change) && !Accessible(CardId.Change) && Used(CardId.Patron, 1)
                        && Field(CardId.Raiders) && Monster(CardId.Elara))
                        return Prefer(cards, min, max, CardId.Change, CardId.Destruction);
                    if (Monster(CardId.Knight) || Grave(CardId.Drastea) && Accessible(CardId.Destruction))
                        return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia);
                    if (!Used(CardId.Raiders, 0) || !Monster(CardId.Drastrius))
                        return Prefer(cards, min, max, Used(CardId.Patron, 1) ? CardId.Destruction : CardId.Change, CardId.Destruction, CardId.Terminus);
                    return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia, CardId.Destruction);
                case CardId.Jupiter:
                    if (hint == HintMsg.Equip)
                    {
                        int equips = cards.Count(c => c.Controller == 0 && c.IsCode(CardId.Doomdurg, CardId.Adrasteia));
                        return Prefer(cards, Math.Max(min, Math.Min(max, equips)), max, CardId.Doomdurg, CardId.Adrasteia);
                    }
                    if (hint == HintMsg.SpSummon && Field(CardId.Patron) && Field(CardId.Graflareio))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Drastea);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Amalthe, CardId.Patron);
                    return Threat(cards, min, max);
                case CardId.Varudras:
                    ClientCard victim = VarudrasTarget(cards);
                    return victim != null && min <= 1 && max >= 1 ? new[] { victim } : Threat(cards, min, max);
                case CardId.Drastrius:
                    return Threat(cards, min, max);
            }
            return null;
        }
    }
}
