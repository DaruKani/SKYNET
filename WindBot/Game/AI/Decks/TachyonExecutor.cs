using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Tachyon", "AI_Tachyon")]
    public class TachyonExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Infinity = 18294799; // Schwarzschild Infinity Dragon
            public const int Cloud = 72705654; // Tachyon Cloudragon
            public const int Seyfert = 15381421; // Starliege Seyfert
            public const int Lubellion = 32731036; // The Bystial Lubellion
            public const int Spiral = 88774734; // Galactic Spiral Dragon
            public const int Primal = 45710945; // Galaxy-Eyes Tachyon Primal
            public const int Baldrake = 72656408; // Bystial Baldrake
            public const int Magnamhut = 33854624; // Bystial Magnamhut
            public const int Druiswurm = 6637331; // Bystial Druiswurm
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Seventh = 7477101; // Seventh Tachyon
            public const int Regained = 34090915; // Branded Regained
            public const int Destruction = 71083002; // Tachyon Spiral of Destruction
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Transmigration = 8038143; // Tachyon Transmigration
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Dragluxion = 44698398; // Divine Golden Shadow Dragon Dragluxion
            public const int Tachyon = 88177324; // Number 107: Galaxy-Eyes Tachyon Dragon
            public const int Harbinger = 63767246; // Number 38: Hope Harbinger Dragon Titanic Galaxy
            public const int Draglubion = 28400508; // Number 97: Draglubion
            public const int Satellite = 92362073; // Galaxy Satellite Dragon
            public const int Neo = 68396121; // Number C107: Neo Galaxy-Eyes Tachyon Dragon
            public const int Numeron = 57314798; // Number 100: Numeron Dragon
            public const int Sentry = 49678559; // Number 102: Star Seraph Sentry

            // Other card references
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int ChaosHunter = 97940434; // Chaos Hunter
            public const int Kycoo = 88240808; // Kycoo the Ghost Destroyer
        }

        private static readonly int[] MainList =
        {
            CardId.Infinity, CardId.Infinity, CardId.Infinity, CardId.Cloud, CardId.Cloud,
            CardId.Cloud, CardId.Seyfert, CardId.Seyfert, CardId.Seyfert, CardId.Lubellion,
            CardId.Lubellion, CardId.Lubellion, CardId.Spiral, CardId.Spiral, CardId.Primal,
            CardId.Primal, CardId.Baldrake, CardId.Magnamhut, CardId.Druiswurm, CardId.AshBlossomJoyousSpring,
            CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.MaxxC, CardId.MaxxC, CardId.EffectVeiler,
            CardId.EffectVeiler, CardId.Seventh, CardId.Seventh, CardId.Seventh, CardId.Regained,
            CardId.Destruction, CardId.CalledByTheGrave, CardId.CalledByTheGrave, CardId.HarpiesFeatherDuster, CardId.Transmigration,
            CardId.Transmigration, CardId.Transmigration, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence
        };

        private static readonly int[] ExtraList =
        {
            CardId.Dragluxion, CardId.Dragluxion, CardId.Dragluxion, CardId.Tachyon, CardId.Tachyon,
            CardId.Tachyon, CardId.Harbinger, CardId.Harbinger, CardId.Draglubion, CardId.Draglubion,
            CardId.Satellite, CardId.Satellite, CardId.Neo, CardId.Numeron, CardId.Sentry
        };

        private const int DeadlineMs = 100;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private MainPhase prepared;
        private List<Offer> observedOffers;
        private Plan choice;
        private Step expected;
        private bool seyfertUsed, cloudUsed, cloudSummoned, lubellionUsed, spiralUsed, spiralLevels, primalSummoned;
        private bool locked, dragSearch, lubellionSummoned;
        private ClientCard giftedPrimal;
        private bool opposingSummonChain;
        private readonly HashSet<int> usedBystials = new HashSet<int>();

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && MainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(ExtraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("Tachyon list differs or is incomplete. Planning with observed resources only.");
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

        // Values contain only public observations or our own known resources.
        // Eights records actual levels, independent of printed identities.
        private sealed class Position
        {
            public List<int> Hand, Deck, Field, Extra, Grave, Eights, Gold, NinetySeven, Bystials;
            public bool Normal, Infinity, Seventh, Seyfert, Cloud, Fly, Lubellion, Tribute;
            public bool Spiral, Levels, Primal, TrapSearch, DragSearch, Overlay, Locked;
            public bool CanSearch, FieldGrave, HandGrave, EnemyLarge, EnemyDragonXyz;
            public bool Battle, Tax, Fuwalos, Regained, Delayed, Hidden, Direct, Linkuriboh;
            public int Room, Slots, EnemyCost, Dragons, Exposure, EnemyLP, EnemyAtk, Rank, Bodies;

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Field = new List<int>(Field);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Eights = new List<int>(Eights);
                copy.Gold = new List<int>(Gold);
                copy.NinetySeven = new List<int>(NinetySeven);
                copy.Bystials = new List<int>(Bystials);
                return copy;
            }

            public bool Add(int id)
            {
                if (!CanSearch || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Summon(int id, bool levelEight, bool special, bool fromDeck)
            {
                Room--;
                Bodies++;
                Dragons++;
                Field.Add(id);
                if (levelEight) Eights.Add(id);
                if (special && Tax) Exposure++;
                if (special && fromDeck && Fuwalos) Exposure++;
            }

            public void Release(int id)
            {
                Field.Remove(id);
                Eights.Remove(id);
                Room++;
                Bodies--;
                Dragons--;
                if (FieldGrave) Grave.Add(id);
            }

            public bool CanRecruit()
            {
                return !Cloud && (Deck.Contains(CardId.Primal) || Grave.Contains(CardId.Primal));
            }

            public bool CanDouble()
            {
                return !Locked && !Infinity && Room >= 2 && (Bodies == 0 || EnemyLarge)
                    && (Deck.Contains(CardId.Spiral) || Deck.Contains(CardId.Primal));
            }

            public bool CanStrike()
            {
                return Battle && (!Linkuriboh || Slots > 0 && Hand.Contains(CardId.Transmigration)
                    && (Field.Contains(CardId.Tachyon) || Field.Contains(CardId.Neo)));
            }

            public bool HasXyz()
            {
                return EnemyDragonXyz || Field.Any(id => id == CardId.Dragluxion || id == CardId.Tachyon
                    || id == CardId.Harbinger || id == CardId.Neo || id == CardId.Draglubion || id == CardId.Numeron);
            }
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var enemy = Enemy.GetFaceupMonsters();
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Field = bodies.Select(c => c.Id).ToList(),
                Eights = bodies.Where(c => c.Level == 8 && !c.HasType(CardType.Token)).Select(c => c.Id).ToList(),
                Gold = bodies.Where(c => c.Id == CardId.Dragluxion && !c.IsDisabled()).Take(1)
                    .SelectMany(c => c.Overlays).ToList(),
                NinetySeven = bodies.Where(c => c.Id == CardId.Draglubion && !c.IsDisabled()).Take(1)
                    .SelectMany(c => c.Overlays).ToList(),
                Bystials = new List<int>(usedBystials),
                Bodies = Bot.GetMonsterCount(),
                Dragons = bodies.Count(c => LightOrDark(c) && c.HasRace(CardRace.Dragon)),
                Room = Bot.MonsterZone.Take(5).Count(c => c == null),
                Slots = Bot.SpellZone.Take(5).Count(c => c == null),
                CanSearch = DefaultCheckWhetherBotCanSearch(),
                HandGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                FieldGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                Normal = _normalSpent && !Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Cloud, CardId.Seyfert)),
                Infinity = _infinityUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Infinity),
                Seventh = _seventhActivated,
                Seyfert = seyfertUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Seyfert),
                Cloud = cloudUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Cloud),
                Fly = cloudSummoned,
                Lubellion = lubellionUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Lubellion),
                Tribute = lubellionSummoned,
                Spiral = spiralUsed,
                Levels = spiralLevels,
                Primal = primalSummoned,
                TrapSearch = _primalSearchUsed,
                DragSearch = dragSearch || DefaultCheckWhetherCardIdIsNegated(CardId.Dragluxion),
                Overlay = _overlayUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Dragluxion),
                Locked = locked,
                Regained = Field(CardId.Regained),
                Delayed = _magnamhutPending,
                Battle = Duel.MainPhase.CanBattlePhase,
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                EnemyCost = Enemy.Graveyard.Count(LightOrDark),
                EnemyLarge = enemy.Any(c => c.Attack >= 2000),
                EnemyDragonXyz = enemy.Any(c => c.HasRace(CardRace.Dragon) && c.HasType(CardType.Xyz)),
                EnemyLP = Enemy.LifePoints,
                Linkuriboh = LiveLinkuriboh(),
                EnemyAtk = enemy.Where(c => c.IsAttack() && !UnsafeBattle(c)).Select(c => c.Attack).DefaultIfEmpty(30000).Min(),
                Rank = bodies.Concat(enemy).Sum(c => c.Rank),
                Hidden = Enemy.GetSpellCount() > 0 || enemy.Count < Enemy.GetMonsterCount(),
                Direct = Enemy.GetMonsterCount() == 0
            };
            foreach (int id in MainList.Distinct())
                for (int count = Bot.GetCardCountInDeck(id); count > 0; count--) state.Deck.Add(id);
            return state;
        }

        private static bool Minor(int id)
        {
            return id == CardId.Magnamhut || id == CardId.Druiswurm || id == CardId.Baldrake;
        }

        private static int SeventhChoice(Position p)
        {
            if (p.Extra.Contains(CardId.Tachyon) && p.CanDouble() && !p.Hand.Contains(CardId.Infinity)
                && p.Deck.Contains(CardId.Infinity)) return CardId.Infinity;
            if (p.Extra.Contains(CardId.Tachyon) && p.Eights.Count == 1 && !p.Hand.Contains(CardId.Lubellion)
                && !p.Grave.Contains(CardId.Lubellion) && p.Deck.Contains(CardId.Lubellion)) return CardId.Lubellion;
            if (!p.Normal && !p.Hand.Contains(CardId.Seyfert) && !p.Hand.Contains(CardId.Cloud)
                && !p.Field.Contains(CardId.Primal) && p.CanRecruit() && p.Deck.Contains(CardId.Seyfert)
                && p.Extra.Contains(CardId.Sentry) && !p.Seyfert) return CardId.Seyfert;
            if (p.Extra.Contains(CardId.Tachyon) && p.HasXyz() && !p.TrapSearch && !p.Hand.Contains(CardId.Primal)
                && p.Deck.Contains(CardId.Primal)) return CardId.Primal;
            return 0;
        }

        private static int PutBack(IEnumerable<int> hand, int keep, bool seyfertRecovery)
        {
            // Seventh can return the second drawn Primal to make Cloud live.
            int[] cards = hand.ToArray();
            return cards.OrderBy(c => c == keep)
                .ThenByDescending(c => c == CardId.Primal && cards.Count(x => x == c) >= 2)
                .ThenBy(c => c == CardId.Transmigration || c == CardId.CalledByTheGrave || c == CardId.Magnamhut)
                // Keeping Destruction lets 97 make Neo without giving away the recovered Primal.
                .ThenBy(c => keep == CardId.Lubellion && seyfertRecovery && c == CardId.Destruction)
                .ThenByDescending(c => cards.Count(x => x == c))
                .ThenByDescending(c => c == CardId.Spiral || c == CardId.Regained || c == CardId.Seventh || c == CardId.Infinity)
                .FirstOrDefault();
        }

        private static void PrimalSearch(Position p)
        {
            if (p.TrapSearch) return;
            p.TrapSearch = true;
            if (!p.Seventh && p.Hand.Count != 0 && !p.Hand.Contains(CardId.Seventh)
                && !p.Hand.Contains(CardId.Lubellion) && !p.Grave.Contains(CardId.Lubellion)
                && p.Eights.Count == 1 && (!p.Field.Contains(CardId.Tachyon)
                    || p.Hand.Contains(CardId.Transmigration) && !p.Grave.Contains(CardId.Seyfert) && !p.Tax && !p.Fuwalos)
                && (!p.Field.Contains(CardId.Dragluxion) || !p.Grave.Contains(CardId.Seyfert))
                && p.Deck.Contains(CardId.Lubellion) && p.Add(CardId.Seventh)) return;
            if (!p.Add(CardId.Transmigration)) p.Add(CardId.Destruction);
        }

        private static void Fly(Position p)
        {
            if (!p.Fly && p.Room > 0 && p.CanRecruit() && !p.Field.Contains(CardId.Primal) && p.Hand.Remove(CardId.Cloud))
            {
                p.Fly = true;
                p.Summon(CardId.Cloud, false, true, false);
            }
        }

        private static Step Play(Position root, Offer offer)
        {
            if (root.Locked) return null;
            int id = offer.Id;
            var p = root.Copy();
            var step = new Step { Offer = offer, After = p };
            if (offer.Kind == ExecutorType.Summon)
            {
                if (p.Normal || p.Room <= 0 || !p.Hand.Remove(id)) return null;
                if (id == CardId.Cloud && (!p.CanRecruit() || p.Field.Contains(CardId.Primal))) return null;
                if (id == CardId.Seyfert && (!p.CanSearch || p.Seyfert || !p.FieldGrave || p.Field.Contains(CardId.Primal)
                    || !p.Deck.Contains(CardId.Cloud) && !p.EnemyLarge)) return null;
                p.Normal = true;
                p.Summon(id, false, false, false);
                return step;
            }

            if (offer.Location == CardLocation.Hand && !p.Hand.Remove(id)) return null;
            if (id == CardId.Infinity)
            {
                if (!p.CanDouble()) return null;
                p.Infinity = true;
                step.Target = p.Deck.Contains(CardId.Spiral) ? CardId.Spiral : CardId.Primal;
                p.Deck.Remove(step.Target);
                // Both dragons enter together. The recruited dragon is negated.
                p.Summon(id, true, false, false);
                p.Summon(step.Target, true, true, true);
            }
            else if (id == CardId.Seventh)
            {
                if (p.Seventh || p.Hand.Count == 0 || p.Slots < 1 || !p.CanSearch) return null;
                step.Target = SeventhChoice(p);
                if (step.Target == 0) return null;
                step.Payment = PutBack(p.Hand, step.Target, p.Grave.Contains(CardId.Seyfert) && p.Field.Contains(CardId.Primal));
                p.Hand.Remove(step.Payment);
                if (!p.Add(step.Target)) return null;
                p.Deck.Add(step.Payment);
                p.Seventh = true;
            }
            else if (id == CardId.Seyfert)
            {
                if (!p.Field.Contains(id) || p.Seyfert || !p.CanSearch || !p.FieldGrave) return null;
                p.Seyfert = true;
                // With a large opposing monster, trade a stranded eight for
                // Infinity while retaining Seyfert as Spiral's second Dragon.
                int spare = new[] { CardId.Primal, CardId.Spiral }.FirstOrDefault(p.Hand.Contains);
                if (spare != 0 && p.HandGrave && p.EnemyLarge && !p.Hand.Contains(CardId.Infinity)
                    && p.CanDouble() && p.Add(CardId.Infinity))
                {
                    p.Hand.Remove(spare);
                    p.Grave.Add(spare);
                    step.Target = CardId.Infinity;
                    step.Payment = spare;
                }
                else if (!p.CanRecruit() && spare == CardId.Primal && p.HandGrave && !p.Hand.Contains(CardId.Lubellion)
                    && p.Add(CardId.Lubellion))
                {
                    p.Hand.Remove(spare);
                    p.Grave.Add(spare);
                    step.Target = CardId.Lubellion;
                    step.Payment = spare;
                }
                else
                {
                    if (!p.CanRecruit() || !p.Add(CardId.Cloud)) return null;
                    step.Target = CardId.Cloud;
                    step.Payment = id;
                    p.Release(id);
                    Fly(p);
                }
            }
            else if (id == CardId.Cloud)
            {
                if (!p.Field.Contains(id) || !p.CanRecruit() || p.Field.Contains(CardId.Primal) && p.Eights.Count > 1)
                    return null;
                p.Cloud = true;
                p.Release(id);
                bool deck = !p.Grave.Remove(CardId.Primal);
                if (deck) p.Deck.Remove(CardId.Primal);
                step.Target = CardId.Primal;
                p.Summon(step.Target, true, true, deck);
                PrimalSearch(p);
            }
            else if (id == CardId.Primal)
            {
                if (p.Primal || p.Room < 1 || !p.HasXyz() || p.TrapSearch) return null;
                p.Primal = true;
                p.Summon(id, true, true, false);
                PrimalSearch(p);
            }
            else if (id == CardId.Lubellion)
            {
                if (!p.HandGrave || p.Lubellion || !p.CanSearch) return null;
                step.Target = new[] { CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake }
                    .FirstOrDefault(c => p.Deck.Contains(c) && !p.Bystials.Contains(c));
                if (step.Target == 0 || !p.Add(step.Target)) return null;
                p.Lubellion = true;
                p.Grave.Add(id);
            }
            else if (Minor(id))
            {
                if (p.Room < 1 || p.Bystials.Contains(id)) return null;
                if (!p.Tribute && p.Grave.Contains(CardId.Lubellion) && p.Field.Any(Minor)) return null;
                if (!p.Tribute && p.Eights.Count == 1 && p.Hand.Contains(CardId.Seventh) && !p.Seventh
                    && p.Hand.Count > 1 && p.CanSearch && p.Deck.Contains(CardId.Lubellion)
                    && p.Extra.Contains(CardId.Tachyon) && p.Slots > 0) return null;
                if (p.EnemyCost != 0) p.EnemyCost--;
                else
                {
                    step.Payment = new[] { CardId.Infinity, CardId.Cloud, CardId.EffectVeiler, CardId.Dragluxion,
                        CardId.Druiswurm, CardId.Magnamhut, CardId.Baldrake, CardId.Seyfert, CardId.Spiral,
                        CardId.Primal, CardId.Lubellion }.FirstOrDefault(p.Grave.Contains);
                    if (step.Payment == 0) return null;
                    p.Grave.Remove(step.Payment);
                }
                p.Bystials.Add(id);
                p.Summon(id, false, true, false);
                if (id == CardId.Magnamhut && p.CanSearch) p.Delayed = true;
            }
            else if (id == CardId.Spiral)
            {
                if (p.Spiral || p.Dragons < 2 || p.Room < 1) return null;
                if (offer.Location == CardLocation.Grave && !p.Grave.Remove(id)) return null;
                p.Spiral = true;
                p.Summon(id, true, true, false);
            }
            else return null;
            return step;
        }

        private static IEnumerable<Step> Open(Position p, Offer offer)
        {
            var step = Play(p, offer);
            if (step != null) yield return step;
        }

        private static Position RankUp(Position p, int boss)
        {
            var next = p.Copy();
            next.Extra.Remove(boss);
            for (int i = 0; i < 2; i++)
            {
                int id = new[] { CardId.Spiral, CardId.Infinity, CardId.Primal, CardId.Lubellion }
                    .FirstOrDefault(next.Eights.Contains);
                if (id == 0) id = next.Eights[0];
                next.Eights.Remove(id);
                next.Field.Remove(id);
                if (boss == CardId.Dragluxion) next.Gold.Add(id);
                if (boss == CardId.Draglubion) next.NinetySeven.Add(id);
                next.Room++;
                next.Bodies--;
                next.Dragons--;
            }
            next.Summon(boss, false, true, true);
            next.Rank += 8;
            if (boss == CardId.Dragluxion && !next.DragSearch)
            {
                next.DragSearch = true;
                if (!next.FieldGrave && !next.TrapSearch && !next.Hand.Contains(CardId.Primal) && next.Deck.Contains(CardId.Primal))
                    next.Add(CardId.Primal);
                else if (next.Tax || next.Fuwalos || next.TrapSearch || next.Hand.Contains(CardId.Primal)
                    || next.Field.Contains(CardId.Primal)
                    || !next.Normal && (next.Hand.Contains(CardId.Cloud) || next.Hand.Contains(CardId.Seyfert)
                        || !next.Seventh && next.Hand.Contains(CardId.Seventh)))
                    next.Add(CardId.Transmigration);
                else if (next.CanRecruit() && !next.Seventh && next.Hand.Count > 0
                    && !next.Normal && !next.Hand.Contains(CardId.Lubellion) && next.Deck.Contains(CardId.Seyfert)
                    && next.Extra.Contains(CardId.Sentry) && next.Deck.Contains(CardId.Seventh)) next.Add(CardId.Seventh);
                else if (next.CanRecruit() && !next.Seventh && next.Hand.Count > 0 && next.Add(CardId.Cloud)) Fly(next);
                else next.Add(CardId.Primal);
            }
            return next;
        }

        private static IEnumerable<Position> Extend(Position p)
        {
            if (p.Locked) yield break;
            foreach (int id in p.Hand.Distinct())
            {
                if (id != CardId.Cloud && id != CardId.Seyfert && id != CardId.Infinity && id != CardId.Seventh
                    && id != CardId.Lubellion && id != CardId.Primal && id != CardId.Spiral && !Minor(id)) continue;
                var step = Play(p, new Offer { Id = id, Location = CardLocation.Hand,
                    Kind = id == CardId.Seyfert || id == CardId.Cloud ? ExecutorType.Summon : ExecutorType.Activate });
                if (step != null) yield return step.After;
            }
            foreach (var id in p.Field.Where(c => c == CardId.Seyfert || c == CardId.Cloud).Distinct())
            {
                var step = Play(p, new Offer { Id = id, Location = CardLocation.MonsterZone, Kind = ExecutorType.Activate });
                if (step != null) yield return step.After;
            }
            if (p.Grave.Contains(CardId.Spiral))
            {
                var step = Play(p, new Offer { Id = CardId.Spiral, Location = CardLocation.Grave, Kind = ExecutorType.Activate });
                if (step != null) yield return step.After;
            }
            if (!p.Levels && p.Field.Contains(CardId.Spiral) && p.Field.Any(c => Minor(c) || c == CardId.Seyfert))
            {
                var next = p.Copy();
                next.Levels = true;
                foreach (var id in p.Field.Where(c => Minor(c) || c == CardId.Seyfert || c == CardId.Cloud))
                    if (!next.Eights.Contains(id)) next.Eights.Add(id);
                yield return next;
            }
            int cost = p.Field.FirstOrDefault(Minor);
            if (!p.Tribute && cost != 0 && (p.Grave.Contains(CardId.Lubellion) || p.Hand.Contains(CardId.Lubellion)))
            {
                var next = p.Copy();
                next.Tribute = true;
                next.Release(cost);
                if (!next.Grave.Remove(CardId.Lubellion)) next.Hand.Remove(CardId.Lubellion);
                next.Summon(CardId.Lubellion, true, true, false);
                if (!next.Regained && next.Slots > 0 && next.Deck.Remove(CardId.Regained))
                {
                    next.Regained = true;
                    next.Slots--;
                }
                yield return next;
            }
            if (p.Eights.Count >= 2)
            {
                if (p.Extra.Contains(CardId.Dragluxion) && !p.Overlay && !p.Field.Contains(CardId.Dragluxion))
                    yield return RankUp(p, CardId.Dragluxion);
                if (p.Extra.Contains(CardId.Harbinger) && !p.Field.Contains(CardId.Harbinger))
                    yield return RankUp(p, CardId.Harbinger);
                if (p.Extra.Contains(CardId.Draglubion) && !p.Field.Contains(CardId.Draglubion))
                    yield return RankUp(p, CardId.Draglubion);
            }
            if (!p.Overlay && p.Field.Contains(CardId.Dragluxion) && p.Gold.Count >= 2 && p.Extra.Contains(CardId.Tachyon))
            {
                var next = p.Copy();
                next.Overlay = true;
                next.Field.Remove(CardId.Dragluxion);
                next.Field.Add(CardId.Tachyon);
                next.Extra.Remove(CardId.Tachyon);
                if (next.FieldGrave) next.Grave.AddRange(next.Gold.Take(2));
                next.Gold.Clear();
                next.Extra.Remove(CardId.Satellite);
                if (p.Tax) next.Exposure++;
                if (p.Fuwalos) next.Exposure++;
                yield return next;
            }
            if (p.Field.Contains(CardId.Draglubion) && p.NinetySeven.Count > 0 && p.Room > 0)
            {
                var next = p.Copy();
                int detach = next.NinetySeven.Contains(CardId.Primal) ? CardId.Primal : next.NinetySeven[0];
                next.NinetySeven.Remove(detach);
                if (next.FieldGrave) next.Grave.Add(detach);
                bool attack = p.CanStrike() && (p.Rank + 1) * 1000 >= p.EnemyLP + (p.Direct ? 0 : p.EnemyAtk);
                int boss = attack ? CardId.Numeron : CardId.Harbinger;
                int material = attack ? CardId.Harbinger : CardId.Numeron;
                if (next.Extra.Remove(boss) && next.Extra.Remove(material))
                {
                    next.Summon(boss, false, true, true);
                    next.Rank += attack ? 1 : 8;
                    next.Locked = true;
                    yield return next;
                }
            }
        }

        private static int Evaluate(Position p)
        {
            bool number = p.Field.Contains(CardId.Tachyon) || p.Field.Contains(CardId.Neo);
            bool counter = p.Hand.Contains(CardId.Transmigration);
            int score = p.Hand.Count * 2 + p.Field.Count * 5 + p.Eights.Count * 5;
            if (p.Field.Contains(CardId.Numeron) && p.CanStrike() && p.Rank * 1000 >= p.EnemyLP + (p.Direct ? 0 : p.EnemyAtk))
                score += p.Hidden ? 370 : 480;
            if (p.Field.Contains(CardId.Harbinger)) score += 43;
            if (number) score += counter ? 92 : 35;
            if (p.Field.Contains(CardId.Dragluxion)) score += 17;
            if (p.Field.Contains(CardId.Draglubion)) score += 18;
            if (p.Delayed) score += 23;
            if (p.Regained) score += 17;
            if (p.Grave.Contains(CardId.Primal) && p.Grave.Contains(CardId.Seyfert)) score += 10;
            if (p.Hand.Contains(CardId.Primal) && number) score += 12;
            if (p.Hand.Contains(CardId.Infinity) && !p.Infinity) score += 8;
            if (p.Hand.Contains(CardId.CalledByTheGrave)) score += 5;
            if (p.Field.Contains(CardId.Druiswurm)) score += 12;
            if (p.Field.Contains(CardId.Baldrake) && p.Dragons > 1) score += 14;
            if (p.Eights.Count >= 2 && !p.Locked) score += 22;
            if (!p.Normal) score += 4;
            int price = p.Battle ? 5 : 17;
            return score - p.Exposure * price;
        }

        private static int Preference(Position p, Step step)
        {
            int id = step.Offer.Id;
            if (id == CardId.Infinity) return 68;
            if (id == CardId.Seventh && step.Target == CardId.Infinity) return 55;
            if (id == CardId.Seventh && step.Target == CardId.Lubellion) return 47;
            if (Minor(id) && step.Payment == CardId.Seyfert && p.Normal && p.Delayed) return -52;
            if (id == CardId.Seyfert && step.Offer.Kind == ExecutorType.Activate) return 31;
            if (id == CardId.Cloud && step.Offer.Kind == ExecutorType.Activate) return 32;
            if (id == CardId.Seyfert) return 17;
            if (id == CardId.Cloud) return 14;
            if (id == CardId.Lubellion) return 12;
            if (id == CardId.Magnamhut && !p.Delayed) return 8;
            if (id == CardId.Spiral && p.Eights.Count == 1) return 12;
            if (Minor(id) && p.Bodies > 0 && !p.Battle && !p.Grave.Contains(CardId.Lubellion)) return -25;
            return 0;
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

        private void ObserveOffers(MainPhase menu)
        {
            observedOffers = new List<Offer>();
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                var card = menu.ActivableCards[i];
                int desc = menu.ActivableDescs[i];
                if (card.Controller != 0 || !Managed(card) || DefaultCheckWhetherCardIsNegated(card)
                    || card.Id == CardId.Seventh && DefaultCheckWhetherSpellActivateWillBeNegated(card)) continue;
                int index = card.Id == CardId.Cloud ? 1 : 0;
                if (desc != -1 && desc != 0 && desc != Util.GetStringId(card.Id, index)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                    Description = desc, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SummonableCards.Count; i++)
            {
                var card = menu.SummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !card.IsCode(CardId.Cloud, CardId.Seyfert))
                    continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
                    Description = -1, Index = i, Location = card.Location });
            }
        }

        private static bool Managed(ClientCard card)
        {
            if (card.Location == CardLocation.Hand)
                return Minor(card.Id) || card.IsCode(CardId.Infinity, CardId.Seventh, CardId.Lubellion, CardId.Spiral);
            if (card.Location == CardLocation.Grave) return card.Id == CardId.Spiral;
            return card.Location == CardLocation.MonsterZone && card.IsCode(CardId.Cloud, CardId.Seyfert);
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
            if (Type == ExecutorType.Activate && !Managed(Card)) return fallback;
            if (Duel.Player != 0 || menu == null || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || CurrentTiming != -1 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return fallback;
            if (!ReferenceEquals(prepared, menu))
            {
                Reconcile();
                prepared = menu;
                choice = Decide(menu);
            }
            if (locked) return false;
            if (TaxShelter() && Hand(CardId.Transmigration) && (TachyonReady() || Field(CardId.Dragluxion))) return false;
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
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.Id).OrderBy(id => id)))
                Logger.DebugWriteLine("Tachyon observed a different outcome for " + expected.Offer.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
        }

        // Only facts not recoverable from the current zones persist across prompts.
        private bool _normalSpent;
        private bool _infinityUsed;
        private bool _seventhActivated;
        private bool _primalSearchUsed;
        private bool _overlayUsed;
        private bool _magnamhutPending;
        private int _seventhKeep;

        private bool EmergencyBlock()
        {
            // Use an offered set only after the engine has declined stronger plays.
            if (Bot.GetMonsterCount() != 0 || Bot.LifePoints <= 0 || Card.Level > 4)
                return false;
            return Enemy.GetFaceupMonsters().Where(c => c.IsAttack())
                .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;
        }

        public TachyonExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            // Primal can be controlled by the opponent while searching
            // our deck. Preserve standard responses to their own copies.
            for (int i = 0; i < Executors.Count; i++)
            {
                CardExecutor item = Executors[i];
                if (item.Type != ExecutorType.Activate || item.Func == null
                    || item.CardId != CardId.AshBlossomJoyousSpring && item.CardId != CardId.InfiniteImpermanence
                        && item.CardId != CardId.EffectVeiler) continue;
                Executors[i] = new CardExecutor(item.Type, item.CardId, () => !OurSearch() && item.Func());
            }
            AddExecutor(ExecutorType.GoToBattlePhase, () => Enemy.GetMonsterCount() == 0
                && Enemy.LifePoints > 0
                && Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked
                    && (!locked || c.Id == CardId.Numeron))
                    .Sum(c => Math.Max(0, c.GetAttackPower())) >= Enemy.LifePoints);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Harbinger, HarbingerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Transmigration, () => Ready() && Respond() && !OurSearch());
            AddExecutor(ExecutorType.Activate, CardId.Destruction, SpiralOfDestruction);
            AddExecutor(ExecutorType.Activate, CardId.Satellite, SatelliteEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sentry, () => Ready() && (ActivateDescription == 96
                || Effect(0) && Enemy.GetFaceupMonsters().Count > 0));
            AddExecutor(ExecutorType.Activate, CardId.Tachyon, BattleNegate);
            AddExecutor(ExecutorType.Activate, CardId.Neo, NeoAttack);
            AddExecutor(ExecutorType.Activate, CardId.Neo, () => Ready() && Effect(0) && EnemyBoard());
            AddExecutor(ExecutorType.Activate, CardId.Numeron, NumeronEffect);
            AddExecutor(ExecutorType.Activate, CardId.Regained, RegainedEffect);

            AddExecutor(ExecutorType.Activate, CardId.Infinity, () => Planned(InfinityEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Dragluxion, DragluxionSearch);
            // Linkuriboh can stop the only attack allowed by 97. Use an offered
            // route to 107 first so it can negate at the start of battle.
            AddExecutor(ExecutorType.SpSummon, CardId.Dragluxion, () => NeedBattleNegate() && SummonDragluxion());
            AddExecutor(ExecutorType.SpSummon, CardId.Tachyon, () => NeedBattleNegate() && RankEightPair());
            AddExecutor(ExecutorType.SpSummon, CardId.Draglubion, () => NumeronAttack() && SummonDraglubion());
            AddExecutor(ExecutorType.SpSummon, CardId.Dragluxion, SummonDragluxion);
            AddExecutor(ExecutorType.Activate, CardId.Dragluxion, () => Overlay() && CounterFirst());
            AddExecutor(ExecutorType.Activate, CardId.Cloud, () => Planned(CloudEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Seyfert, SeyfertEffect);
            AddExecutor(ExecutorType.Summon, CardId.Seyfert, () => Planned(!Field(CardId.Primal)
                && !Field(CardId.Cloud) && Searchable(CardId.Cloud)));
            AddExecutor(ExecutorType.Summon, CardId.Cloud, () => Planned(!Field(CardId.Primal) && CanRecruitPrimal()));
            AddExecutor(ExecutorType.Activate, CardId.Seventh, () => Planned(SeventhEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Lubellion, () => Planned(LubellionEffect()));
            AddExecutor(ExecutorType.Activate, CardId.Magnamhut, UseBystial);
            AddExecutor(ExecutorType.Activate, CardId.Druiswurm, UseBystial);
            AddExecutor(ExecutorType.Activate, CardId.Baldrake, UseBystial);
            AddExecutor(ExecutorType.SpSummon, CardId.Lubellion, SummonLubellion);

            // Finish the first pair before spending Spiral in the GY. Draglubion
            // locks all further summons for the turn, so use it last.
            AddExecutor(ExecutorType.Activate, CardId.Dragluxion, Overlay);
            AddExecutor(ExecutorType.Activate, CardId.Primal, PrimalEffect);
            AddExecutor(ExecutorType.Activate, CardId.Spiral, () => Planned(SpiralEffect()));
            AddExecutor(ExecutorType.SpSummon, CardId.Draglubion, SummonDraglubion);
            AddExecutor(ExecutorType.SpSummon, CardId.Harbinger, () => !Field(CardId.Harbinger) && RankEightPair());
            AddExecutor(ExecutorType.SpSummon, CardId.Tachyon, () => !TachyonReady() && RankEightPair());
            AddExecutor(ExecutorType.Activate, CardId.Draglubion, () => Ready() && (Util.IsTurn1OrMain2() || NumeronAttack()));
            // Let Draglubion detach Primal before spending Seyfert on Infinity.
            // If that line fails, recover the starter for the next turn.
            AddExecutor(ExecutorType.Activate, CardId.Seyfert, () => Card.Location == CardLocation.Grave && Ready()
                && Grave(CardId.Infinity) && !Hand(CardId.Infinity) && (TachyonReady() || Bot.GetMonsterCount() == 0));
            AddExecutor(ExecutorType.SpSummon, CardId.Sentry, SummonSentry);
            AddExecutor(ExecutorType.SpSummon, CardId.Satellite, SummonSatellite);
            AddExecutor(ExecutorType.Activate, CardId.Magnamhut, () => RecoverWithMagnamhut() && Planned(true));
            AddExecutor(ExecutorType.MonsterSet, CardId.Cloud, Shelter);
            AddExecutor(ExecutorType.MonsterSet, CardId.Seyfert, Shelter);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, SetBackrow);
            AddExecutor(ExecutorType.MonsterSet, EmergencyBlock);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            if (Duel.Turn == 1) CheckList();
            RetireMenu();
            expected = null;
            seyfertUsed = cloudUsed = cloudSummoned = lubellionUsed = spiralUsed = spiralLevels = primalSummoned = false;
            locked = dragSearch = lubellionSummoned = false;
            usedBystials.Clear();
            opposingSummonChain = false;
            giftedPrimal = null;
            _normalSpent = _infinityUsed = _seventhActivated = _primalSearchUsed = _overlayUsed = _magnamhutPending = false;
            _seventhKeep = 0;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            RetireMenu();
            expected = null;
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer == 0 && Duel.LastSummonedCards.Any(c => c.Id == CardId.Lubellion))
                lubellionSummoned = true;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
                _normalSpent = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            // GameBehavior clears LastSummonPlayer after the first link, before
            // Regained can be offered alongside other triggers for that summon.
            if (Duel.CurrentChain.Count == 0)
                opposingSummonChain = SawOpposingSummon();
            if (player != 0 || card == null)
                return;
            if (card.IsCode(CardId.Seventh))
                _seventhActivated = true;
            if (card.IsCode(CardId.Infinity))
                _infinityUsed = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            bool hand = link.ActivateLocation == CardLocation.Hand;
            if (link.IsActivateCode(CardId.Seyfert) && link.ActivateLocation == CardLocation.MonsterZone) seyfertUsed = true;
            if (link.IsActivateCode(CardId.Lubellion) && hand) lubellionUsed = true;
            if (link.IsActivateCode(CardId.Cloud))
            {
                if (hand) cloudSummoned = true;
                if (link.ActivateLocation == CardLocation.MonsterZone) cloudUsed = true;
            }
            if (link.IsActivateCode(CardId.Spiral))
            {
                if (link.ActivateLocation == CardLocation.MonsterZone) spiralLevels = true;
                else spiralUsed = true;
            }
            if (link.IsActivateCode(CardId.Dragluxion)
                && link.ActivateDescription != Util.GetStringId(CardId.Dragluxion, 1)) dragSearch = true;
            if (link.IsActivateCode(CardId.Primal) && hand) primalSummoned = true;
            if (hand && Minor(link.ActivateId)) usedBystials.Add(link.ActivateId);
            if (link.IsActivateCode(CardId.Draglubion) && !Duel.IsCurrentSolvingChainNegated()) locked = true;
            if (link.IsActivateCode(CardId.Primal) && link.ActivateDescription == Util.GetStringId(CardId.Primal, 1))
                _primalSearchUsed = true;
            if (link.IsActivateCode(CardId.Dragluxion) && link.ActivateDescription == Util.GetStringId(CardId.Dragluxion, 1))
                _overlayUsed = true;
            if (link.IsActivateCode(CardId.Magnamhut) && link.ActivateLocation == CardLocation.MonsterZone
                && !Duel.IsCurrentSolvingChainNegated())
                _magnamhutPending = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            opposingSummonChain = false;
            RetireMenu();
            _seventhKeep = 0;
        }

        // Recompute the route from the surviving bodies after each effect. A
        // negated recruit or a lost material must never count as a second eight.
        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        // GameBehavior maps a generic trigger (221) to -1 in yes/no prompts
        // and 0 in chain menus. An idle zero is not a trigger.
        private bool UnlabelledTrigger()
        {
            return AI.SelectingEffectYn && ActivateDescription == -1;
        }

        private bool TimedTrigger()
        {
            return ActivateDescription == 0 && CurrentTiming != -1;
        }

        private bool TachyonReady()
        {
            return Field(CardId.Tachyon) || Field(CardId.Neo);
        }

        private int Eights()
        {
            return Bot.GetFaceupMonsters().Count(c => c.Level == 8 && !c.HasType(CardType.Token));
        }

        private bool CanRecruitPrimal()
        {
            return Grave(CardId.Primal) || Bot.HasInDeck(CardId.Primal);
        }

        private bool InfinityEffect()
        {
            return !_infinityUsed && Ready() && Card.Location == CardLocation.Hand && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                && Bot.HasInDeck(CardId.Spiral, CardId.Primal)
                && (Bot.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool CloudEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return CanRecruitPrimal() && (!Field(CardId.Primal) || Eights() == 1);
            if (Card.Location == CardLocation.Hand && (Effect(0) || UnlabelledTrigger()))
                return CanRecruitPrimal() && !Field(CardId.Primal);
            // Keep the hand starter and the graveyard cost for Magnamhut.
            return Card.Location == CardLocation.Grave && (Effect(2) || UnlabelledTrigger())
                && Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.Harbinger, CardId.Neo));
        }

        private bool SeyfertEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(CardId.Primal) && !Hand(CardId.Primal)
                    && (TachyonReady() || Field(CardId.Draglubion) || Field(CardId.Harbinger));
            if (Card.Location != CardLocation.MonsterZone || !Planned(Searchable(CardId.Cloud) && !Field(CardId.Primal)))
                return false;
            AI.SelectNumber(expected != null && expected.Offer.Id == CardId.Seyfert && expected.Payment != CardId.Seyfert ? 8 : 4);
            return true;
        }

        private bool SeventhEffect()
        {
            int spare = Bot.Hand.Count - (Card.Location == CardLocation.Hand ? 1 : 0);
            return Ready() && !_seventhActivated && spare > 0 && DefaultCheckWhetherBotCanSearch()
                && SeventhTarget() != 0;
        }

        private int SeventhTarget()
        {
            // Ash can leave our board empty after Infinity has already been
            // used. Reveal Sentry for a normal starter in that case.
            if (!_infinityUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Infinity) && Bot.GetMonsterCount() == 0
                && !Hand(CardId.Infinity) && Bot.HasInDeck(CardId.Infinity) && Bot.HasInDeck(CardId.Spiral, CardId.Primal))
                return CardId.Infinity;
            if (Field(CardId.Primal) && Eights() == 1 && !TachyonReady() && !Hand(CardId.Lubellion) && !Grave(CardId.Lubellion)
                && Bot.HasInDeck(CardId.Lubellion))
                return CardId.Lubellion;
            if (!_normalSpent && !Hand(CardId.Seyfert) && !Hand(CardId.Cloud) && !Field(CardId.Primal) && !TachyonReady()
                && Bot.HasInDeck(CardId.Seyfert) && CanRecruitPrimal())
                return CardId.Seyfert;
            if (!Hand(CardId.Primal) && !Field(CardId.Primal) && !_primalSearchUsed && Bot.HasInDeck(CardId.Primal)
                && (Field(CardId.Dragluxion) || TachyonReady() || Field(CardId.Harbinger)))
                return CardId.Primal;
            return 0;
        }

        private bool LubellionEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return !Field(CardId.Regained) && Bot.HasInDeck(CardId.Regained);
            return Card.Location == CardLocation.Hand && DefaultCheckWhetherBotCanSearch()
                && Bot.HasInDeck(CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake);
        }

        private bool SummonLubellion()
        {
            // The special summon procedure asks for a release, not Xyz materials.
            // Never trade either member of Infinity's first pair for Lubellion.
            ClientCard tribute = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Druiswurm, CardId.Magnamhut, CardId.Baldrake)
                && c.Level >= 6 && c.HasAttribute(CardAttribute.Dark));
            if (tribute == null)
                return false;
            AI.SelectCard(tribute);
            return true;
        }

        private static bool LightOrDark(ClientCard card)
        {
            return card != null && card.IsMonster() && (card.HasAttribute(CardAttribute.Light | CardAttribute.Dark)
                || card.Attribute == 0 && card.Data != null &&
                    (card.Data.Attribute & (int)(CardAttribute.Light | CardAttribute.Dark)) != 0);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (ReferenceEquals(giftedPrimal, card)) giftedPrimal = null;
            if (card != null && card.Id == CardId.Primal && previousControler == 0
                && previousLocation == (int)CardLocation.Hand && currentControler == 1
                && currentLocation == (int)CardLocation.MonsterZone) giftedPrimal = card;
        }

        private bool OurSearch()
        {
            var link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Primal)
                && link.ActivateDescription == Util.GetStringId(CardId.Primal, 1)
                && link.RelatedCard != null && (link.RelatedCard.Owner == 0 || ReferenceEquals(link.RelatedCard, giftedPrimal));
        }

        private bool Shelter()
        {
            return !_normalSpent && !locked && Bot.GetMonsterCount() == 0 && !Field(CardId.Regained)
                && (Card.Id == CardId.Cloud ? !CanRecruitPrimal() || cloudUsed : !Searchable(CardId.Cloud)
                    || seyfertUsed || !CanRecruitPrimal() || DefaultCheckWhetherBotWillBeBanished(CardType.Monster,
                        CardLocation.MonsterZone));
        }

        private bool UseBystial()
        {
            if (Card.Location != CardLocation.Hand || Duel.Player != 0 || Duel.CurrentChain.Count != 0)
                return BystialEffect();
            if (Field(CardId.Magnamhut) && Grave(CardId.Lubellion) && !lubellionSummoned
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.Id == CardId.Lubellion)) return false;
            if (Field(CardId.Dragluxion) && !_overlayUsed && Enemy.Graveyard.All(c => !LightOrDark(c))
                && Grave(CardId.Cloud) && !Grave(CardId.Infinity)
                && Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.Dragluxion)) return false;
            return Planned(BystialEffect());
        }

        // Regained and hand Bystials take their targets out of the GY only
        // at resolution. Each earlier summon needs its own target and zone.
        private HashSet<ClientCard> PendingBystialTargets()
        {
            var targets = new HashSet<ClientCard>();
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1))
                    continue;
                bool revive = link.IsActivateCode(CardId.Regained) && link.ActivateLocation == CardLocation.SpellZone
                    && link.ActivateDescription != Util.GetStringId(CardId.Regained, 0);
                if (!revive && !(Minor(link.ActivateId) && link.ActivateLocation == CardLocation.Hand))
                    continue;
                // The targeted zone distinguishes an unlabelled revival from a recycle.
                ClientCard target = link.Targets.FirstOrDefault(c => c.Location == CardLocation.Grave
                    && (!revive || c.Controller == 0 && Minor(c.Id))
                    && (c.Controller == 0 ? Bot.Graveyard : Enemy.Graveyard).Contains(c));
                if (target != null) targets.Add(target);
            }
            return targets;
        }

        private static ClientCard BystialAlternative(int source, IEnumerable<ClientCard> cards, HashSet<ClientCard> pending)
        {
            // Keep Satellite for battle and the Primal/Seyfert recovery line.
            return cards.Where(c => !pending.Contains(c) && LightOrDark(c) && (c.Controller == 1
                    || source == CardId.Baldrake && c.IsCode(CardId.Cloud, CardId.Infinity, CardId.EffectVeiler, CardId.Dragluxion,
                        CardId.Lubellion, CardId.Druiswurm, CardId.Magnamhut)))
                .OrderByDescending(c => c.Controller == 1)
                .ThenBy(c => c.IsCode(CardId.Lubellion, CardId.Magnamhut, CardId.Druiswurm))
                .FirstOrDefault();
        }

        private static readonly int[] BaldrakeTributes =
        {
            CardId.Druiswurm, CardId.Primal, CardId.Magnamhut, CardId.Cloud, CardId.Seyfert, CardId.Spiral
        };

        private bool BystialEffect()
        {
            if (!Ready())
                return false;
            if (Card.IsCode(CardId.Magnamhut) && Card.Location == CardLocation.MonsterZone)
            {
                // A spent Dragluxion can restore its Extra Deck summon search.
                // Keep Satellite in the GY and skip redundant copies.
                if (!DefaultCheckWhetherBotCanDraw() && Grave(CardId.Dragluxion) && OutOfDragluxion())
                    return true;

                // Droll still permits the End Phase add from our graveyard.
                return DefaultCheckWhetherBotCanSearch() || Bot.Graveyard.Any(c =>
                    c.CurrentCode != CardId.Magnamhut && c.IsMonster() && !c.IsExtraCard()
                    && (c.HasRace(CardRace.Dragon) || c.Race == 0 && c.Data != null
                        && (c.Data.Race & (int)CardRace.Dragon) != 0));
            }
            if (Card.IsCode(CardId.Baldrake) && Card.Location == CardLocation.MonsterZone)
            {
                // Its only field trigger merges qualifying summons across the
                // chain. The last summon alone cannot identify that event.
                return Card.IsFaceup() && (Effect(1) || UnlabelledTrigger() || TimedTrigger())
                    && Bot.GetFaceupMonsters().Any(c => c.IsCode(BaldrakeTributes) && LightOrDark(c));
            }
            if (Card.IsCode(CardId.Druiswurm) && Card.Location == CardLocation.Grave)
                return Enemy.GetMonsterCount() > 0;
            if (Card.Location != CardLocation.Hand || (Field(CardId.Magnamhut) && Duel.Player == 0))
                return false;
            bool enemyCost = Enemy.Graveyard.Any(LightOrDark);
            if (Duel.Player == 1)
            {
                var pending = PendingBystialTargets();
                if (pending.Count > 0)
                    return Enemy.GetMonsterCount() > 0 && Bot.MonsterZone.Take(5).Count(c => c == null) > pending.Count
                        && BystialAlternative(Card.Id, Enemy.Graveyard.Concat(Bot.Graveyard), pending) != null;
                return enemyCost && (Respond() || Enemy.GetMonsterCount() > 0)
                    || Card.IsCode(CardId.Baldrake) && (Grave(CardId.Cloud) || Grave(CardId.Lubellion)) && Enemy.GetMonsterCount() > 0;
            }
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Duel.CurrentChain.Count != 0 || Bot.GetMonsterCount() == 0 && Hand(CardId.Infinity))
                return false;
            bool extend = (Grave(CardId.Lubellion) || Hand(CardId.Lubellion)) && Eights() == 1;
            return (extend || enemyCost || Field(CardId.Spiral)) && (enemyCost || Grave(CardId.Cloud) || Grave(CardId.Infinity)
                || Grave(CardId.Seyfert) || Bot.Graveyard.Any(c => LightOrDark(c) && !c.IsCode(CardId.Lubellion, CardId.Primal, CardId.Spiral)));
        }

        private bool RecoverWithMagnamhut()
        {
            // After the normal and Rank 8 lines are exhausted, a stranded
            // Lubellion can still fund a body and an End Phase Dragon search.
            return Card.Location == CardLocation.Hand && Duel.Player == 0 && Duel.CurrentChain.Count == 0
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Bot.GetMonsterCount() == 0 && Grave(CardId.Lubellion) && !_magnamhutPending
                && (!Hand(CardId.Infinity) || _infinityUsed) && Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool CanExtendWithDruiswurm()
        {
            // Banish an opposing target now and leave a zone for Spiral next turn.
            return Duel.Player == 1 && Enemy.GetMonsterCount() > 0 && Enemy.Graveyard.Any(LightOrDark)
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Duel.Fields.Any(f => f.GetSpells().Any(c => c.IsFaceup() && c.Id == _CardId.ImperialIronWall && !c.IsDisabled()))
                && !Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.ChaosHunter, CardId.Kycoo) && !c.IsDisabled())
                && !usedBystials.Contains(CardId.Druiswurm) && !DefaultCheckWhetherCardIdIsNegated(CardId.Druiswurm)
                && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                && Bot.GetFaceupMonsters().Any(c => LightOrDark(c) && c.HasRace(CardRace.Dragon));
        }

        private bool OutOfDragluxion()
        {
            return Bot.ExtraDeck.All(c => c != null && c.Id != 0 && !c.IsCode(CardId.Dragluxion));
        }

        private bool CanRebuildDragluxion()
        {
            // Recover the missing Xyz while Spiral can still supply an eight
            // from the GY and raise the other material's level next turn.
            if (Duel.Player != 1 || TachyonReady() || Field(CardId.Dragluxion) || !OutOfDragluxion()
                || !Bot.MonsterZone.Take(5).Any(c => c == null)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Spiral)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Dragluxion))
                return false;
            var monsters = Bot.GetFaceupMonsters();
            return monsters.Count(c => LightOrDark(c) && c.HasRace(CardRace.Dragon)) >= 2
                && monsters.Any(c => c.Level > 0 && !c.HasType(CardType.Token) && !c.IsMonsterNotBeXyzMaterial());
        }

        private bool SawOpposingSummon()
        {
            return Duel.LastSummonPlayer == 1 && Duel.LastSummonedCards.Any(c => c != null
                && c.Controller == 1 && c.Location == CardLocation.MonsterZone && c != giftedPrimal);
        }

        private bool RegainedEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Regained);
            // A generic trigger (221) becomes -1 in a yes/no prompt or 0 in
            // a timed chain menu. Without Droll it could also be a draw.
            bool canDraw = DefaultCheckWhetherBotCanDraw();
            bool genericRevival = Card.Location == CardLocation.SpellZone && Card.IsFaceup()
                && (TimedTrigger() && (!canDraw || Bot.Deck.Count > 1) || UnlabelledTrigger() && !canDraw)
                && (opposingSummonChain || SawOpposingSummon());
            if (Effect(1) || genericRevival)
                return Bot.MonsterZone.Take(5).Any(c => c == null) && Bot.Graveyard.Any(c => Minor(c.Id));
            return (Effect(0) || UnlabelledTrigger()) && canDraw && Bot.Deck.Count > 1;
        }

        private bool RankEightPair()
        {
            return Pair(8, CardId.Spiral, CardId.Infinity, CardId.Primal, CardId.Lubellion, CardId.Magnamhut, CardId.Druiswurm);
        }

        private bool DragluxionSearch()
        {
            // Only the Extra Deck summon search can trigger in a chain menu.
            // The two-material overlay is an ignition effect.
            bool timedSearch = TimedTrigger() && !dragSearch && Card.IsFaceup()
                && (Card.LastLocation == 0 || Card.LastLocation == CardLocation.Extra);
            return Card.Location == CardLocation.MonsterZone && (Effect(0) || UnlabelledTrigger() || timedSearch)
                && Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool SummonDragluxion()
        {
            // Resolve the field placement before overlaying Lubellion.
            if (Bot.HasInMonstersZone(CardId.Lubellion, notDisabled: true, faceUp: true) && !Field(CardId.Regained)
                && Duel.MainPhase.ActivableCards.Any(c => c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Lubellion)))
                return false;
            return !_overlayUsed && !Field(CardId.Dragluxion) && !TachyonReady()
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Dragluxion) && RankEightPair();
        }

        private bool TaxShelter()
        {
            return Util.IsTurn1OrMain2() && (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool CounterFirst()
        {
            // With a counter already held, make it live before the fifth
            // summon. This does not consume the normal or the searched card.
            return !_overlayUsed && Field(CardId.Dragluxion) && Hand(CardId.Transmigration)
                && Bot.HasInExtra(CardId.Tachyon) && Duel.MainPhase != null
                && Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.Dragluxion)
                    && c.OverlayCount >= 2 && !c.IsDisabled());
        }

        private bool Overlay()
        {
            return Ready() && Effect(1) && Card.OverlayCount >= 2 && !_overlayUsed;
        }

        // The last Seyfert line uses a second copy next turn. Only give the
        // opponent a monster when the owner can search Destruction and still
        // replace Primal in the End Phase. Never depend on seeing their hand.
        private bool CanGivePrimal()
        {
            return Duel.Turn == 1 && Duel.Player == 0 && _magnamhutPending && _primalSearchUsed
                && Field(CardId.Regained) && Hand(CardId.Transmigration) && !Hand(CardId.Destruction) && Searchable(CardId.Destruction)
                && Bot.HasInDeck(CardId.Primal) && !EnemyBoard();
        }

        private bool PrimalEffect()
        {
            if (Duel.Player == 0 && TaxShelter() && TachyonReady() && Hand(CardId.Transmigration)) return false;
            if (Card.Location != CardLocation.Hand || !Ready() || !Bot.MonsterZone.Take(5).Any(c => c == null))
                return false;
            if (Duel.Player == 1)
                return !_primalSearchUsed && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Transmigration, CardId.Destruction);
            if (Duel.CurrentChain.Count > 0)
                return false;
            if (_primalSearchUsed)
                return Field(CardId.Tachyon) && CanGivePrimal();
            return TachyonReady() || Field(CardId.Harbinger) || Field(CardId.Draglubion)
                || Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Xyz) && c.HasRace(CardRace.Dragon))
                || Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Dragluxion) && c.IsDisabled());
        }

        private bool SpiralEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.GetFaceupMonsters().Any(c => c.Level > 0 && c.Level != 8);
            return Eights() == 1 || Field(CardId.Magnamhut) || Field(CardId.Druiswurm) || Field(CardId.Baldrake);
        }

        private static bool UnsafeBattle(ClientCard card)
        {
            return !card.IsDisabled() && (card.IsMonsterDangerous() || card.IsMonsterInvincible()
                || card.IsCode(_CardId.MichionTheTimelord, _CardId.GabrionTheTimelord, _CardId.HailonTheTimelord,
                    _CardId.SandaionTheTimelord, _CardId.LazionTheTimelord, _CardId.SadionTheTimelord,
                    _CardId.MetaionTheTimelord, _CardId.ZaphionTheTimelord, _CardId.KamionTheTimelord, _CardId.RaphionTheTimelord));
        }

        private ClientCard Lethal(ClientCard attacker, IList<ClientCard> legal)
        {
            foreach (var target in legal.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack() && !UnsafeBattle(c))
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
                if (attacker.GetAttackPower() < Enemy.LifePoints) continue;
                if (defenders.Count == 0) return AI.Attack(attacker, null);
                var target = Lethal(attacker, defenders);
                if (target != null) return AI.Attack(attacker, target);
            }
            // Primal must attach on a Dragon Xyz attack, even a direct one.
            // Spend its attack first if that damage is needed to finish.
            if (!locked && Duel.Player == 0 && defenders.Count == 0 && Enemy.GetMonsterCount() == 0)
            {
                var direct = attackers.Where(c => c.Controller == 0 && c.CanDirectAttack && !c.Attacked
                    && c.IsFaceup() && c.IsAttack() && c.GetAttackPower() > 0).Distinct().ToList();
                var primals = direct.Where(c => c.Id == CardId.Primal && !DefaultCheckWhetherCardIsNegated(c)).ToList();
                if (primals.Count > 0 && direct.Any(c => c.HasType(CardType.Xyz) && c.HasRace(CardRace.Dragon))
                    && direct.Sum(c => c.GetAttackPower()) >= Enemy.LifePoints
                    && direct.Except(primals).Sum(c => c.GetAttackPower()) < Enemy.LifePoints)
                    return AI.Attack(primals.OrderByDescending(c => c.GetAttackPower()).First(), null);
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

        private bool LiveLinkuriboh()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.Linkuriboh && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool NeedBattleNegate()
        {
            return !TachyonReady() && Bot.HasInExtra(CardId.Tachyon) && !DefaultCheckWhetherCardIdIsNegated(CardId.Tachyon)
                && LiveLinkuriboh() && NumeronAttack();
        }

        private bool NumeronAttack()
        {
            if (Duel.Player != 0 || Duel.Turn == 1 || Duel.Phase != DuelPhase.Main1 || !Duel.MainPhase.CanBattlePhase
                || !Bot.HasInExtra(CardId.Numeron) || locked || DefaultCheckWhetherCardIdIsNegated(CardId.Numeron)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Draglubion)
                || !Bot.HasInExtra(new[] { CardId.Harbinger, CardId.Tachyon, CardId.Neo }))
                return false;
            if (LiveLinkuriboh() && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Tachyon && c.OverlayCount > 0
                && !DefaultCheckWhetherCardIsNegated(c)) && (!Hand(CardId.Transmigration)
                    || DefaultCheckWhetherCardIdIsNegated(CardId.Transmigration) || !Bot.SpellZone.Take(5).Any(c => c == null)))
                return false;
            int power = 1000 * (1 + Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Sum(c => c.Rank));
            if (!Field(CardId.Draglubion))
                power += 8000;
            return Enemy.GetMonsterCount() == 0 ? power >= Enemy.LifePoints
                : Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && !UnsafeBattle(c) && power - c.Attack >= Enemy.LifePoints);
        }

        private bool SummonDraglubion()
        {
            return !Field(CardId.Draglubion) && (NumeronAttack() ||
                Util.IsTurn1OrMain2() && TachyonReady() && (Grave(CardId.Seyfert) || _magnamhutPending))
                && RankEightPair();
        }

        private bool HarbingerEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1))
                return Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack < Card.GetDefensePower();
            if (Effect(2))
                return true;
            return Respond() && Duel.GetCurrentChainCard().IsSpell();
        }

        // 102 normally stays in the Extra Deck to reveal for Seventh. Spend
        // three stranded fours only to answer an opposing face-up threat.
        private bool SummonSentry()
        {
            if (Enemy.GetFaceupMonsters().Count == 0 || Field(CardId.Sentry) || Hand(CardId.Seventh) && !_seventhActivated)
                return false;
            List<ClientCard> group = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 4, 3, false,
                c => c.HasAttribute(CardAttribute.Light)).FirstOrDefault();
            if (group == null)
                return false;
            AI.SelectMaterials(group);
            return true;
        }

        private bool SummonSatellite()
        {
            // Reserve the first copy for Dragluxion. Use a second as a
            // recovery Link on a later offer outside the Dragon Xyz lock.
            if (Field(CardId.Satellite) || !Util.IsTurn1OrMain2() ||
                Bot.ExtraDeck.Count(c => c.IsCode(CardId.Satellite)) < 2)
                return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasRace(CardRace.Dragon) && c.IsCode(CardId.Cloud, CardId.Seyfert)).FirstOrDefault();
            if (group == null)
                return false;
            AI.SelectMaterials(group);
            return true;
        }

        private bool NeoAttack()
        {
            if (!Ready() || !Effect(1) || !Duel.MainPhase.CanBattlePhase ||
                Enemy.GetFaceupMonsters().Count(c => c.IsAttack() && c.Attack < Card.Attack) < 2)
                return false;
            return Bot.GetFaceupMonsters().Count(TributeForNeo) >= 2;
        }

        private static bool TributeForNeo(ClientCard c)
        {
            return c.IsCode(CardId.Cloud, CardId.Seyfert, CardId.Spiral, CardId.Druiswurm, CardId.Magnamhut) && c.Attack < 3000;
        }

        private bool SatelliteEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1) || UnlabelledTrigger())
                return Duel.Player == 1 && Duel.Phase == DuelPhase.End && Bot.Deck.Count > 1;
            if (!Effect(0))
                return false;
            ClientCard battling = Bot.BattlingMonster;
            if (battling == null || !battling.IsAttack())
                return false;
            if (battling.IsCode(CardId.Harbinger))
                return Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack >= battling.Attack
                    && Enemy.BattlingMonster.Attack < 3800;
            return battling.IsCode(CardId.Tachyon, CardId.Neo) && battling.Attack < 5350;
        }

        private bool BattleNegate()
        {
            // 107 permanently negates our other monsters too. Preserve a live
            // Harbinger unless a body on the other side prevents our attacks.
            if (!Ready() || Duel.Player != 0 || Field(CardId.Numeron)) return false;
            bool protect = Bot.HasInMonstersZone(CardId.Harbinger, notDisabled: true, faceUp: true);
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && c.HasType(CardType.Effect)
                && (!protect || c.Id == CardId.Linkuriboh || c.GetDefensePower() >= Card.Attack || c.IsFloodgate()));
        }

        private bool NumeronEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Effect(0) && Card.OverlayCount > 0;
            return Card.Location == CardLocation.Grave && (Effect(2) ||
                Effect(1) && Enemy.GetMonsterCount() > Bot.GetMonsterCount());
        }

        private bool SpiralOfDestruction()
        {
            if (!Ready())
                return false;
            if (Effect(0))
                return Enemy.GetFaceupMonsters().Any(c => c.IsDisabled()) ||
                    Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsDisabled());
            if (Effect(1))
                return Grave(CardId.Transmigration) && (TachyonReady() || Duel.Player == 0)
                    || Duel.Player == 0 && !_normalSpent && Grave(CardId.Cloud) && !TachyonReady();
            if (Effect(2))
                return !TachyonReady() && (Grave(CardId.Tachyon) || Grave(CardId.Neo)) || !Field(CardId.Harbinger) && Grave(CardId.Harbinger);
            return false;
        }

        private bool SetBackrow()
        {
            if (Card.IsCode(CardId.Transmigration) && TachyonReady())
            {
                // Primal keeps a Set copy live if our only Tachyon Xyz leaves.
                // Leave the next copy in hand to split the risk of removal.
                if (Bot.HasInSpellZone(CardId.Transmigration) || !Hand(CardId.Primal)
                    || !Searchable(CardId.Transmigration) || Field(CardId.Tachyon) && Field(CardId.Neo))
                    return false;
            }
            if (Card.IsCode(CardId.Destruction) && Duel.MainPhase.CanBattlePhase && TachyonReady())
                return false;
            return DefaultSpellSet();
        }

        // Prompt routing. The Primal add is mandatory; it must work even when
        // the engine bypassed the Activate predicate. Magnamhut adds in a later
        // continuous End Phase operation with no active chain link.
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (expected != null && expected.Offer.Id == CardId.Seventh && hint == HintMsg.Confirm
                && Duel.CurrentChain.Count == 0 && cards.Count > 0 && !AI.HaveSelectedCards()
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Extra))
                return ChooseSeventh(cards, min, max, hint);
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Primal)
                && link.ActivateDescription == Util.GetStringId(CardId.Primal, 1) && hint == HintMsg.AddToHand
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, CardId.Destruction, CardId.Transmigration, CardId.Seventh);
            if (_magnamhutPending && Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0
                && hint == HintMsg.AddToHand && !AI.HaveSelectedCards()
                && cards.All(c => c.Controller == 0 && (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)))
            {
                _magnamhutPending = false;
                IList<ClientCard> preferred;
                if (Duel.Player == 0 && Field(CardId.Magnamhut) && Bot.GetMonsterCount() == 1
                    && !Hand(CardId.Seyfert) && !Hand(CardId.Cloud) && CanRecruitPrimal())
                    preferred = Prefer(cards, min, max, CardId.Seyfert, CardId.Cloud, CardId.Infinity, CardId.Baldrake);
                else if (Hand(CardId.Primal) || !TachyonReady())
                    preferred = Prefer(cards, min, max, CardId.Baldrake, CardId.Infinity, CardId.Seyfert, CardId.Cloud, CardId.Lubellion, CardId.Primal);
                else
                    preferred = Prefer(cards, min, max, CardId.Primal, CardId.Baldrake, CardId.Infinity, CardId.Seyfert, CardId.Cloud);

                // Spiral can summon itself from the GY. Recover Lubellion for its
                // hand search after Droll expires only if a Bystial remains.
                if (!DefaultCheckWhetherBotCanDraw() && cards.All(c => c.Location == CardLocation.Grave)
                    && (preferred == null || preferred[0].IsCode(CardId.Lubellion)))
                {
                    bool search = cards.Any(c => c.IsCode(CardId.Lubellion)) && !Hand(CardId.Lubellion)
                        && Bot.HasInDeck(CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake);
                    preferred = Prefer(cards, min, max, search ? CardId.Lubellion : CardId.Spiral) ?? preferred;
                    if (preferred != null && preferred[0].IsCode(CardId.Spiral) && CanExtendWithDruiswurm())
                        preferred = Prefer(cards, min, max, CardId.Druiswurm) ?? preferred;
                    if (preferred != null && preferred[0].IsCode(CardId.Spiral) && CanRebuildDragluxion())
                        preferred = Prefer(cards, min, max, CardId.Dragluxion) ?? preferred;
                    // The host can also offer Dragons that return to the Extra
                    // Deck. Take a hand card first and save Satellite for battle.
                    if (preferred == null && min == 1 && max == 1 && cards.Count > 0)
                        return cards.OrderBy(c => c.IsExtraCard())
                            .ThenByDescending(c => c.IsCode(CardId.Druiswurm, CardId.Dragluxion))
                            .ThenBy(c => c.IsCode(CardId.Satellite)).Take(1).ToList();
                }
                return preferred;
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Seyfert) && hint == HintMsg.ToGrave
                && sum == 8 && exactEqual && expected != null && expected.Offer.Id == CardId.Seyfert
                && mandatoryCards.Count == 0 && min <= 1 && max >= 1)
            {
                var spare = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && c.Id == expected.Payment && (c.OpParam1 == 8 || c.OpParam2 == 8));
                if (spare != null) return new[] { spare };
            }
            if (link != null && link.IsActivateCode(CardId.Seyfert) && hint == HintMsg.ToGrave && exactEqual
                && sum == 4 && min <= 1 && max >= 1 && mandatoryCards.Count == 0)
            {
                ClientCard cost = cards.FirstOrDefault(c => c == link.RelatedCard && c.Location == CardLocation.MonsterZone
                    && (c.OpParam1 == 4 || c.OpParam2 == 4));
                if (cost != null)
                    return new[] { cost };
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Primal))
            {
                int other = options.IndexOf(Util.GetStringId(CardId.Primal, 4));
                if (other >= 0 && CanGivePrimal() && Field(CardId.Tachyon))
                    return other;
                int own = options.IndexOf(Util.GetStringId(CardId.Primal, 3));
                if (own >= 0)
                    return own;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Dragluxion, 2))
                return Bot.HasInExtra(CardId.Satellite) || Bot.HasInExtra(CardId.Tachyon);
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == CardId.Numeron && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if ((cardId == CardId.Primal || cardId == CardId.Cloud) && Duel.Player == 1 && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            if (Minor(source) && hint == HintMsg.Remove && min <= 1 && Duel.SolvingChainIndex == 0
                && RouteLink().ActivateLocation == CardLocation.Hand && cards.All(c => c.Location == CardLocation.Grave))
            {
                var pending = PendingBystialTargets();
                if (pending.Count > 0)
                {
                    ClientCard target = BystialAlternative(source, cards, pending);
                    if (target != null) return new[] { target };
                    if (cancelable) return new ClientCard[0];
                    return new[] { cards.FirstOrDefault(c => !pending.Contains(c)) ?? cards[0] };
                }
            }
            // Detach before the summon. Recover Primal with Seyfert or Magnamhut,
            // or put Satellite in the GY before 107 declares its attack.
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == CardId.Neo)
                    return Prefer(cards, min, max, CardId.Cloud, CardId.Satellite, CardId.Dragluxion, CardId.Tachyon);
                if (source == CardId.Dragluxion || source == CardId.Draglubion || source == CardId.Harbinger || source == CardId.Tachyon)
                    return Prefer(cards, min, max, CardId.Primal, CardId.Satellite, CardId.Spiral, CardId.Infinity, CardId.Lubellion, CardId.Cloud);
                return null;
            }
            if (expected != null && source == expected.Offer.Id)
            {
                if (source == CardId.Seyfert && hint == HintMsg.AddToHand && expected.Target != 0
                    && cards.All(c => c.Location == CardLocation.Deck))
                    return Prefer(cards, min, max, expected.Target, CardId.Cloud, CardId.Lubellion);
                if (Minor(source) && expected.Payment != 0 && cards.All(c => c.Location == CardLocation.Grave))
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, expected.Payment);
            }
            switch (source)
            {
                case CardId.Infinity:
                    return Prefer(cards, min, max, CardId.Spiral, CardId.Primal);
                case CardId.Seyfert:
                    return cards.Any(c => c.Location == CardLocation.Grave)
                        ? Prefer(cards, min, max, CardId.Primal, CardId.Infinity, CardId.Lubellion, CardId.Spiral)
                        : Prefer(cards, min, max, CardId.Cloud, CardId.Infinity, CardId.Lubellion);
                case CardId.Cloud:
                    return Prefer(cards, min, max, CardId.Primal, CardId.Harbinger, CardId.Neo, CardId.Tachyon);
                case CardId.Primal:
                    // Cloud -> Primal has only one eight. Seventh bridges to
                    // Lubellion. The Seyfert extension takes the trap instead.
                    bool extend = TachyonReady() && Hand(CardId.Transmigration) && !Grave(CardId.Seyfert)
                        && !TaxShelter() && !Field(CardId.Harbinger) && !Field(CardId.Draglubion);
                    if (Duel.Player == 0 && (!TachyonReady() || extend)
                        && (!Field(CardId.Dragluxion) || !Grave(CardId.Seyfert)) && Eights() == 1
                        && !_seventhActivated && Bot.Hand.Count > 0 && !Hand(CardId.Seventh) && !Hand(CardId.Lubellion)
                        && !Grave(CardId.Lubellion) && Bot.HasInDeck(CardId.Lubellion))
                        return Prefer(cards, min, max, CardId.Seventh, CardId.Transmigration, CardId.Destruction);
                    if (Hand(CardId.Transmigration) && Grave(CardId.Transmigration))
                        return Prefer(cards, min, max, CardId.Destruction, CardId.Transmigration, CardId.Seventh);
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, CardId.Seventh);
                case CardId.Seventh:
                    return ChooseSeventh(cards, min, max, hint);
                case CardId.Lubellion:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, CardId.Regained);
                    return Hand(CardId.Magnamhut)
                        ? Prefer(cards, min, max, CardId.Druiswurm, CardId.Baldrake, CardId.Magnamhut)
                        : Prefer(cards, min, max, CardId.Magnamhut, CardId.Druiswurm, CardId.Baldrake);
                case CardId.Magnamhut:
                case CardId.Druiswurm:
                case CardId.Baldrake:
                    if (cards.Any(c => c.Location == CardLocation.MonsterZone))
                    {
                        if (source == CardId.Baldrake && cards.Any(c => c.Controller == 0))
                            return Prefer(cards, min, max, BaldrakeTributes);
                        return Threat(cards, min, max);
                    }
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Infinity, CardId.Cloud, _CardId.EffectVeiler,
                        CardId.Seyfert, CardId.Dragluxion, CardId.Druiswurm, CardId.Magnamhut, CardId.Spiral, CardId.Primal, CardId.Lubellion);
                case CardId.Regained:
                    return Prefer(cards, min, max, CardId.Magnamhut, CardId.Baldrake, CardId.Druiswurm, CardId.Seyfert, CardId.Cloud, CardId.Infinity, CardId.Primal);
                case CardId.Dragluxion:
                    return ChooseDragluxion(cards, min, max, hint);
                case CardId.Draglubion:
                    if (hint == HintMsg.XyzMaterial)
                        return TachyonReady() ? Prefer(cards, min, max, CardId.Numeron, CardId.Tachyon, CardId.Neo, CardId.Harbinger)
                            : Prefer(cards, min, max, CardId.Tachyon, CardId.Numeron, CardId.Harbinger);
                    if (NumeronAttack())
                        return Prefer(cards, min, max, CardId.Numeron, CardId.Harbinger, CardId.Tachyon);
                    return TachyonReady() ? Prefer(cards, min, max, CardId.Harbinger, CardId.Neo, CardId.Tachyon)
                        : Prefer(cards, min, max, CardId.Neo, CardId.Tachyon, CardId.Harbinger);
                case CardId.Sentry:
                    return Threat(cards, min, max);
                case CardId.Neo:
                    IList<ClientCard> cost = cards.Where(c => c.Controller == 0 && TributeForNeo(c))
                        .Distinct().OrderBy(c => c.Attack).Take(Math.Max(min, 1)).ToList();
                    return cost.Count >= min && cost.Count > 0 ? cost : null;
                case CardId.Harbinger:
                    return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger, CardId.Draglubion);
                case CardId.Satellite:
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return TachyonReady() && !Hand(CardId.Transmigration)
                            ? Prefer(cards, min, max, CardId.Transmigration, CardId.Cloud, CardId.Seyfert)
                            : Prefer(cards, min, max, CardId.Cloud, CardId.Seyfert, CardId.Lubellion, CardId.Seventh);
                    if (min <= 1 && Bot.BattlingMonster != null && cards.Contains(Bot.BattlingMonster))
                        return new[] { Bot.BattlingMonster };
                    return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger);
                case CardId.Destruction:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Tachyon, CardId.Neo, CardId.Harbinger, CardId.Draglubion);
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Cloud, CardId.Primal, CardId.Seventh);
                case CardId.Numeron:
                    return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, _CardId.InfiniteImpermanence);
            }
            return null;
        }

        private IList<ClientCard> ChooseSeventh(IList<ClientCard> cards, int min, int max, int hint)
        {
            int target = expected != null && expected.Offer.Id == CardId.Seventh ? expected.Target : SeventhTarget();
            if (hint == HintMsg.Confirm)
                return target == CardId.Seyfert ? Prefer(cards, min, max, CardId.Sentry, CardId.Tachyon)
                    : Prefer(cards, min, max, CardId.Tachyon, CardId.Sentry);
            if (hint == HintMsg.AddToHand)
            {
                IList<ClientCard> result = Prefer(cards, min, max, target, CardId.Infinity, CardId.Seyfert, CardId.Lubellion, CardId.Cloud, CardId.Primal);
                if (result != null)
                    _seventhKeep = result[0].Id;
                return result;
            }
            if (hint == HintMsg.ToDeck && min <= 1 && max >= 1)
            {
                if (expected != null && expected.Offer.Id == CardId.Seventh && _seventhKeep == expected.Target)
                {
                    var payment = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Hand
                        && c.Id == expected.Payment && c.Id != _seventhKeep);
                    if (payment != null) return new[] { payment };
                }
                var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).ToList();
                int id = PutBack(hand.Select(c => c.Id), _seventhKeep, Grave(CardId.Seyfert) && Field(CardId.Primal));
                ClientCard putBack = hand.FirstOrDefault(c => c.Id == id);
                if (putBack != null)
                    return new[] { putBack };
            }
            return null;
        }

        private IList<ClientCard> ChooseDragluxion(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.XyzMaterial)
                return Prefer(cards, min, max, CardId.Satellite, CardId.Tachyon, CardId.Harbinger, CardId.Neo);
            if (hint == HintMsg.SpSummon)
            {
                if (Hand(CardId.Transmigration) && (TaxShelter() || !Grave(CardId.Seyfert) && !_primalSearchUsed))
                    return Prefer(cards, min, max, CardId.Tachyon, CardId.Harbinger);
                // With Seyfert available to retrieve Primal, 97 can finish
                // the Bystial line by summoning C107 with 107 as material.
                if (Util.IsTurn1OrMain2() && Grave(CardId.Seyfert) && Grave(CardId.Primal) && Field(CardId.Regained)
                    && (!CanGivePrimal() || Hand(CardId.Baldrake) || Hand(CardId.Druiswurm) || Hand(CardId.Magnamhut)
                        || Hand(CardId.Lubellion) || Hand(CardId.Infinity) || Bot.Hand.Count >= 5)
                    && Bot.HasInExtra(CardId.Neo) && Bot.HasInExtra(CardId.Tachyon))
                    return Prefer(cards, min, max, CardId.Draglubion, CardId.Tachyon, CardId.Harbinger);
                if (Util.IsTurn1OrMain2() && !Hand(CardId.Transmigration) && !Hand(CardId.Primal) && !Field(CardId.Primal)
                    && !Grave(CardId.Primal) && !Field(CardId.Harbinger))
                    return Prefer(cards, min, max, CardId.Harbinger, CardId.Tachyon, CardId.Draglubion);
                return Prefer(cards, min, max, CardId.Tachyon, CardId.Harbinger, CardId.Draglubion);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            if (!_primalSearchUsed && !Hand(CardId.Primal) && DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone))
                return Prefer(cards, min, max, CardId.Primal, CardId.Transmigration, CardId.Destruction);
            if (TaxShelter())
                return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, CardId.Primal);
            if (_primalSearchUsed || Hand(CardId.Primal) || Field(CardId.Primal)
                || !_normalSpent && (Hand(CardId.Cloud) || Hand(CardId.Seyfert) || Hand(CardId.Seventh) && !_seventhActivated))
                return Prefer(cards, min, max, CardId.Transmigration, CardId.Destruction, CardId.Primal);
            if (!_seventhActivated && Bot.Hand.Count > 0 && CanRecruitPrimal()
                && (Hand(CardId.Lubellion) || _normalSpent || !Bot.HasInDeck(CardId.Seyfert)))
                return Prefer(cards, min, max, CardId.Cloud, CardId.Primal, CardId.Transmigration);
            if (!_seventhActivated && Bot.Hand.Count > 0 && CanRecruitPrimal() && !Bot.HasInExtra(CardId.Sentry))
                return Prefer(cards, min, max, CardId.Cloud, CardId.Primal, CardId.Transmigration);
            if (!_normalSpent && !_seventhActivated && Bot.Hand.Count > 0 && Bot.HasInDeck(CardId.Seyfert)
                && Bot.HasInExtra(CardId.Sentry) && CanRecruitPrimal())
                return Prefer(cards, min, max, CardId.Seventh, CardId.Cloud, CardId.Primal, CardId.Transmigration);
            return Prefer(cards, min, max, CardId.Primal, CardId.Transmigration, CardId.Cloud);
        }
    }
}
