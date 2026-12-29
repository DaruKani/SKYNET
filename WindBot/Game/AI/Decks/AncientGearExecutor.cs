using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("AncientGear", "AI_AncientGear")]
    public class AncientGearExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Statue = 32762201; // Ancient Gear Statue
            public const int Wyvern = 17663375; // Ancient Gear Wyvern
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int Tanker = 91098230; // Ancient Gear Tanker
            public const int Dark = 64603182; // Ancient Gear Dark Golem
            public const int Golem = 83104731; // Ancient Gear Golem
            public const int Box = 60953949; // Ancient Gear Box
            public const int Hound = 42878636; // Ancient Gear Hunting Hound
            public const int Babel = 45116390; // Heavy Armored Knight Babeldecker

            // Spell Cards
            public const int Fortress = 70147689; // Ancient Gear Fortress
            public const int Advance = 4064925; // Ancient Gear Advance
            public const int Catapult = 44052074; // Ancient Gear Catapult
            public const int Fusion = 64061284; // Ancient Gear Fusion
            public const int Town = 37694547; // Geartown
            public const int Urgent = 25274141; // Urgent Schedule
            public const int Exceptional = 52782439; // Exceptional Schedule
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Giant = 51788412; // Chaos Ancient Gear Giant
            public const int Ultimate = 12652643; // Ultimate Ancient Gear Golem
            public const int Megaton = 37663536; // Ancient Gear Megaton Golem
            public const int Howitzer = 87182127; // Ancient Gear Howitzer
            public const int Ballista = 10547580; // Ancient Gear Ballista
            public const int Knight = 41739381; // Clockwork Knight
            public const int Gigant = 28912357; // Gear Gigant X
        }

        private static readonly int[] MainList =
        {
            CardId.Statue, CardId.Wyvern, CardId.Fortress, CardId.AshBlossomJoyousSpring, CardId.InfiniteImpermanence,
            CardId.Statue, CardId.Statue, CardId.Wyvern, CardId.Wyvern, CardId.Fortress,
            CardId.Tanker, CardId.Tanker, CardId.Dark, CardId.Dark, CardId.Golem,
            CardId.Box, CardId.Hound, CardId.Hound, CardId.Advance, CardId.Advance,
            CardId.Advance, CardId.Catapult, CardId.Catapult, CardId.Catapult, CardId.Fusion,
            CardId.Fusion, CardId.Town, CardId.Town, CardId.Urgent, CardId.Urgent,
            CardId.Urgent, CardId.Exceptional, CardId.Exceptional, CardId.Babel, CardId.AshBlossomJoyousSpring,
            CardId.AshBlossomJoyousSpring, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence, CardId.CalledByTheGrave, CardId.HarpiesFeatherDuster
        };

        private static readonly int[] ExtraList =
        {
            CardId.Giant, CardId.Giant, CardId.Giant, CardId.Ultimate, CardId.Ultimate,
            CardId.Megaton, CardId.Megaton, CardId.Howitzer, CardId.Howitzer, CardId.Ballista,
            CardId.Ballista, CardId.Knight, CardId.Knight, CardId.Gigant, CardId.Gigant
        };

        private static readonly int[] Gears =
        {
            CardId.Box, CardId.Hound, CardId.Wyvern, CardId.Statue, CardId.Tanker, CardId.Dark, CardId.Golem
        };

        private const int DeadlineMs = 100;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private MainPhase prepared;
        private List<Offer> observedOffers;
        private Plan choice;
        private Step expected;
        private bool _normalUsed, statueUsed, statueSpecial, catapultUsed, darkUsed, wyvernUsed, tankerUsed;
        private bool advanceUsed, freeGolem, urgentUsed, gearOnly, machineAttacks, setLocked, noAdvance, boostUsed;
        private int summons, fusionTarget, fusionSource;
        private ClientCard ballistaTarget, doubleAttacker;
        private MegatonPayment payment;
        private ChainInfo giantFusion;
        private ClientCard giantGolem;
        private ClientCard handImpermanence, handNegateTarget;
        private ClientCard finishingSource;
        private bool chixiaoUsed;
        private int searchLockedThrough;

        private sealed class MegatonPayment
        {
            public ChainInfo Link;
            public ClientCard Dark;
            public bool SentDark, SentGolem;
            public int Materials;
        }

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && MainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(ExtraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("AncientGear list differs or is incomplete. Planning with observed resources only.");
        }

        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck, Extra, Spells;
            public bool Normal, Statue, StatueSpecial, Catapult, Advance, FreeGolem, Dark, Wyvern, Tanker;
            public bool CanSearch, CanDraw, DeckToGrave, FieldToGrave, GearOnly, SetLocked, NoAdvance;
            public bool TownToGrave, TownRevive, GiantReady;
            public bool Urgent, Pair, MachineAttacks, CanLink, Battle, Tax, Fuwalos, GolemName;
            public int Free, Slots, Enemies, Backrow, EnemyLP, Defense, Piercing, MinPower;
            public int Power, Summons, Exposure, Burn, Draws, Protected, Fusion, Hits, Pop;
            public bool Cleared, ClearAtZero, Unknown, Zero, Boost, OpposingEffects, SingleAttackTarget, DoubleStrike;

            public Position Copy()
            {
                var p = (Position)MemberwiseClone();
                p.Hand = new List<int>(Hand);
                p.Field = new List<int>(Field);
                p.Grave = new List<int>(Grave);
                p.Deck = new List<int>(Deck);
                p.Extra = new List<int>(Extra);
                p.Spells = new List<int>(Spells);
                return p;
            }

            public bool Add(int id)
            {
                if (!CanSearch || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Summon(int id, bool special, bool fromDeck)
            {
                Field.Add(id);
                if (id != CardId.Knight && id != CardId.Ballista) Free--;
                Summons++;
                Power += Attack(id);
                if (special && Tax) Exposure++;
                if (special && fromDeck && Fuwalos) Exposure++;
                if (Spells.Contains(CardId.Fortress) && Gears.Contains(id)) Protected++;
            }

            public void Leave(int id)
            {
                Field.Remove(id);
                Power -= Attack(id);
                if (id != CardId.Knight && id != CardId.Ballista) Free++;
                if (FieldToGrave) Grave.Add(id);
                if (id == CardId.Golem || id == CardId.Dark)
                    GolemName = Field.Contains(CardId.Golem) || Field.Contains(CardId.Dark);
            }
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
            public int Target;
            public Position After;
        }

        private sealed class Plan
        {
            public Step First;
            public Position State;
            public int Score, Preference;
        }

        private static int Attack(int id)
        {
            switch (id)
            {
                case CardId.Wyvern: return 1700;
                case CardId.Tanker: return 1300;
                case CardId.Ballista: return 1500;
                case CardId.Golem:
                case CardId.Dark: return 3000;
                case CardId.Hound:
                case CardId.Howitzer: return 1000;
                case CardId.Statue:
                case CardId.Box:
                case CardId.Babel:
                case CardId.Knight: return 500;
                case CardId.Giant: return 4500;
                case CardId.Ultimate: return 4400;
                case CardId.Megaton: return 3300;
                default: return 0;
            }
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var enemy = Enemy.GetFaceupMonsters();
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Field = bodies.Select(c => c.Id).ToList(),
                Spells = Bot.SpellZone.Where(c => c != null && c.IsFaceup()).Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                Normal = _normalUsed && !Duel.MainPhase.SummonableCards.Any(c => Gears.Contains(c.Id)),
                Statue = statueUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Statue),
                StatueSpecial = statueSpecial,
                Catapult = catapultUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Catapult),
                Dark = darkUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Dark),
                Tanker = tankerUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Tanker),
                Boost = boostUsed,
                Wyvern = wyvernUsed || DefaultCheckWhetherCardIdIsNegated(CardId.Wyvern),
                Advance = advanceUsed,
                FreeGolem = freeGolem,
                NoAdvance = noAdvance,
                SetLocked = setLocked,
                GearOnly = gearOnly,
                MachineAttacks = machineAttacks,
                Urgent = urgentUsed,
                CanLink = Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard>(), CardType.Link) != 0,
                GolemName = bodies.Any(c => c.CurrentCode == CardId.Golem),
                CanSearch = DefaultCheckWhetherBotCanSearch(),
                CanDraw = DefaultCheckWhetherBotCanDraw(),
                DeckToGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck),
                FieldToGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                TownToGrave = TownCanTrigger(),
                TownRevive = TownCanRevive(),
                GiantReady = bodies.Any(ActiveGiant),
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Free = Bot.MonsterZone.Take(5).Count(c => c == null),
                Slots = Bot.SpellZone.Take(5).Count(c => c == null),
                Summons = summons,
                Battle = Duel.MainPhase.CanBattlePhase,
                Power = bodies.Where(c => c.IsAttack() && !c.Attacked && (!machineAttacks || c.HasRace(CardRace.Machine)))
                    .Sum(c => Math.Max(0, c.Attack)),
                Defense = enemy.Select(c => c.GetDefensePower()).DefaultIfEmpty().Max(),
                MinPower = enemy.Select(c => c.GetDefensePower()).DefaultIfEmpty().Min(),
                Enemies = Enemy.GetMonsterCount(),
                Unknown = enemy.Count() != Enemy.GetMonsterCount(),
                EnemyLP = Enemy.LifePoints,
                SingleAttackTarget = OpenAttackTarget() != null,
                Piercing = enemy.Sum(c => Math.Max(0, 4500 - c.GetDefensePower())),
                Cleared = enemy.All(c => c.GetDefensePower() < 4500 && CanClear(c, true)),
                ClearAtZero = enemy.All(c => CanClear(c, true)),
                Zero = enemy.Any(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()),
                OpposingEffects = enemy.Any(c => c.HasType(CardType.Effect) && !c.IsDisabled()),
                Backrow = Enemy.GetSpellCount()
            };
            foreach (int id in MainList.Distinct())
                state.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            return state;
        }

        private static int[] TankerTargets(bool useStatue, bool haveFusion)
        {
            if (!useStatue)
                return new[] { CardId.Dark, CardId.Golem, CardId.Wyvern, CardId.Statue, CardId.Hound, CardId.Box };
            // Original Golem enables a held Fusion but cannot search for one.
            return new[] { CardId.Dark, haveFusion ? CardId.Golem : CardId.Statue,
                haveFusion ? CardId.Statue : CardId.Golem, CardId.Wyvern, CardId.Hound, CardId.Box };
        }

        // Resolve trigger searches in their own snapshot. No draw is inserted
        // into the modeled hand and an interrupted effect never changes reality.
        private static void Arrive(Position p, int id, bool special, bool fromDeck)
        {
            p.Summon(id, special, fromDeck);
            if (id == CardId.Golem || id == CardId.Dark) p.GolemName = true;
            if (id == CardId.Dark && !p.Dark && p.CanSearch)
            {
                p.Dark = true;
                p.SetLocked = true;
                bool tanker = !p.Normal && p.Enemies > 0 && !p.Tanker && p.FieldToGrave && !p.Field.Contains(CardId.Ballista);
                bool statue = p.Normal && p.Battle && p.Field.Count == 1 && p.Enemies > 1 && !p.Statue && !p.StatueSpecial
                    && !p.Tanker && p.FieldToGrave && p.DeckToGrave && p.TownRevive && p.Spells.Contains(CardId.Fortress)
                    && p.Hand.Count > 0 && !p.Hand.Contains(CardId.Statue) && !p.Hand.Contains(CardId.Fusion)
                    && p.Deck.Contains(CardId.Fusion) && p.Deck.Contains(CardId.Statue) && p.Deck.Contains(CardId.Tanker)
                    && p.Deck.Count(c => c != CardId.Tanker && Gears.Contains(c)) >= 4 && p.Extra.Contains(CardId.Giant)
                    && !p.Unknown && p.Cleared && p.Backrow <= 1 && StatueDamageCloses(p.Piercing, p.EnemyLP, p.Boost);
                int added = 0;
                int follow = p.Hand.Contains(CardId.Fusion) && (!p.OpposingEffects || p.Spells.Contains(CardId.Fortress))
                    && (p.Deck.Contains(CardId.Statue) || p.Deck.Contains(CardId.Babel))
                    ? CardId.Box : CardId.Advance;
                foreach (int search in new[] { CardId.Fusion, tanker ? CardId.Tanker : statue ? CardId.Statue : CardId.Fortress,
                    CardId.Fortress, follow, CardId.Advance, CardId.Tanker, CardId.Wyvern, CardId.Box })
                {
                    if (p.Hand.Contains(search) || p.Spells.Contains(search) || !p.Add(search)) continue;
                    if (++added == 2) break;
                }
                if (added > 0)
                {
                    bool keepStatue = p.Normal && p.Battle && p.Enemies > 1 && !p.Statue && !p.StatueSpecial
                        && !p.Tanker && p.FieldToGrave && p.TownRevive && p.Hand.Count(c => c == CardId.Statue) == 1;
                    int discard = p.Hand.OrderBy(c => c == CardId.Fusion).ThenBy(c => keepStatue && c == CardId.Statue)
                        .ThenBy(c => c == CardId.Fortress
                        || c == CardId.Tanker || c == CardId.Advance || c == CardId.Box).ThenByDescending(c => p.Hand.Count(h => h == c)).First();
                    p.Hand.Remove(discard);
                    p.Grave.Add(discard);
                }
            }
            if (id == CardId.Wyvern && !p.Wyvern && p.CanSearch)
            {
                p.Wyvern = true;
                p.SetLocked = true;
                if (p.GolemName && !p.Hand.Contains(CardId.Fusion)) p.Add(CardId.Fusion);
                else if (p.GolemName && !p.Spells.Contains(CardId.Fortress) && !p.Hand.Contains(CardId.Fortress)) p.Add(CardId.Fortress);
                else if (p.NoAdvance || p.Advance || p.Hand.Contains(CardId.Advance) || !p.Add(CardId.Advance))
                    p.Add(CardId.Statue);
            }
            if (id == CardId.Hound && !special) p.Burn += 600;
            if (id == CardId.Tanker && !p.Tanker && p.Free > 0)
            {
                bool town = !p.Boost && p.Free >= 2 && p.TownToGrave && p.Spells.Contains(CardId.Town);
                bool statue = !town && !p.GolemName && !p.Statue && p.Deck.Contains(CardId.Dark) && p.Slots > 0
                    && (p.Hand.Contains(CardId.Fusion) || !p.Dark && p.CanSearch && p.Deck.Contains(CardId.Fusion));
                var targets = TankerTargets(statue, p.Hand.Contains(CardId.Fusion));
                int target = targets.FirstOrDefault(c => p.Hand.Contains(c) || p.Enemies > 0 && p.Grave.Contains(c));
                if (target != 0)
                {
                    p.Tanker = true;
                    if (p.Enemies == 0 || !p.Grave.Remove(target)) p.Hand.Remove(target);
                    Arrive(p, target, true, false);
                }
            }
        }

        private static int Fuel(Position p)
        {
            if (p.Spells.Contains(CardId.Town)) return CardId.Town;
            if (p.Spells.Contains(CardId.Advance)) return CardId.Advance;
            return p.Spells.Contains(CardId.Fortress) ? CardId.Fortress : 0;
        }

        private static IEnumerable<Step> Open(Position p, Offer offer)
        {
            int id = offer.Id;
            if (!p.Hand.Contains(id)) yield break;
            var next = p.Copy();
            next.Hand.Remove(id);
            if (offer.Kind == ExecutorType.Summon)
            {
                if (p.Normal || p.Free <= 0 || id == CardId.Dark && !p.FreeGolem) yield break;
                next.Normal = true;
                Arrive(next, id, false, false);
                if (id == CardId.Babel && next.Free > 0)
                {
                    int partner = new[] { CardId.Dark, CardId.Statue, CardId.Wyvern, CardId.Tanker,
                        CardId.Hound, CardId.Box }.FirstOrDefault(next.Hand.Contains);
                    if (partner == 0) yield break;
                    next.Hand.Remove(partner);
                    Arrive(next, partner, true, false);
                }
                yield return new Step { Offer = offer, After = next };
                yield break;
            }
            if (offer.Kind == ExecutorType.SpSummon)
            {
                if (id != CardId.Statue || p.StatueSpecial || p.Free <= 0 || p.Enemies <= p.Field.Count) yield break;
                next.StatueSpecial = true;
                Arrive(next, id, true, false);
                yield return new Step { Offer = offer, After = next };
                yield break;
            }
            if (p.Slots <= 0 || offer.Kind != ExecutorType.Activate) yield break;
            if (id == CardId.Advance && !p.Advance && !p.NoAdvance && p.CanSearch)
            {
                int[] targets = p.GolemName
                    ? new[] { CardId.Fusion, CardId.Fortress }
                    : new[] { CardId.Catapult, CardId.Fortress, CardId.Fusion };
                foreach (int target in targets)
                {
                    if (p.Hand.Contains(target) || p.Spells.Contains(target)) continue;
                    var add = next.Copy();
                    if (!add.Add(target)) continue;
                    add.Spells.Add(id);
                    add.Slots--;
                    add.SetLocked = add.Advance = true;
                    yield return new Step { Offer = offer, Target = target, After = add };
                }
            }
            if (id == CardId.Catapult && !p.Catapult && p.Field.Count == 0 && p.Free > 0)
            {
                int target = Fuel(p);
                if (target == 0) yield break;
                bool tankerFirst = target == CardId.Advance && p.Spells.Contains(CardId.Fortress) && p.Normal && p.Battle
                    && p.Enemies == 1 && !p.Unknown && p.Cleared && p.Backrow == 0 && !p.Boost
                    && p.Hand.Contains(CardId.Statue) && !p.Hand.Contains(CardId.Town) && !p.Statue && !p.StatueSpecial
                    && p.Deck.Contains(CardId.Dark) && p.Deck.Count(c => c != CardId.Tanker && Gears.Contains(c)) >= 4
                    && !p.Grave.Contains(CardId.Dark) && p.TownRevive && p.FieldToGrave && p.DeckToGrave
                    && p.Extra.Contains(CardId.Giant) && (p.Hand.Contains(CardId.Fusion)
                        ? !p.Hand.Contains(CardId.Golem) && !p.Grave.Contains(CardId.Golem)
                        : !p.Dark && p.CanSearch && p.Deck.Contains(CardId.Fusion))
                    && StatueDamageCloses(p.Piercing, p.EnemyLP, false);
                int monster = (p.Hand.Contains(CardId.Dark) || tankerFirst) && !p.Tanker && p.Free >= 2 && p.Deck.Contains(CardId.Tanker)
                    ? CardId.Tanker : new[] { CardId.Dark, CardId.Golem, CardId.Wyvern, CardId.Statue }.FirstOrDefault(p.Deck.Contains);
                if (monster == 0) yield break;
                next.Catapult = true;
                next.Spells.Remove(target);
                if (target != CardId.Town) next.Slots++;
                next.Grave.AddRange(new[] { target, id });
                next.Deck.Remove(monster);
                Arrive(next, monster, true, true);
                if (target == CardId.Town && next.Free > 0 && next.Deck.Remove(CardId.Wyvern))
                    Arrive(next, CardId.Wyvern, true, true);
                yield return new Step { Offer = offer, Target = target, After = next };
            }
            if (id == CardId.Exceptional && !p.GearOnly && !p.Urgent && next.Add(CardId.Urgent))
            {
                next.Grave.Add(id);
                if (next.Enemies == next.Field.Count && next.Enemies < 5)
                {
                    next.Enemies++;
                    next.Piercing += 1500;
                    next.Defense = Math.Max(3000, next.Defense);
                    next.Zero = true;
                }
                yield return new Step { Offer = offer, Target = CardId.Urgent, After = next };
            }
            if (id == CardId.Urgent && !p.Urgent && !p.GearOnly && p.Enemies > p.Field.Count && p.Free >= 2)
            {
                int low = new[] { CardId.Statue, CardId.Wyvern, CardId.Box, CardId.Tanker, CardId.Hound }.FirstOrDefault(p.Deck.Contains);
                int high = p.Deck.Contains(CardId.Babel) ? CardId.Babel : CardId.Dark;
                if (low == 0 || !next.Deck.Remove(high)) yield break;
                next.Deck.Remove(low);
                next.Urgent = next.Pair = next.MachineAttacks = true;
                next.Grave.Add(id);
                next.Summon(low, true, true);
                next.Summon(high, true, true);
                next.Power -= Attack(low) + Attack(high);
                // Both bodies arrive together in Defense Position, effects disabled.
                next.Exposure -= (next.Tax ? 1 : 0) + (next.Fuwalos ? 1 : 0);
                yield return new Step { Offer = offer, Target = low, After = next };
            }
        }

        private static IEnumerable<Position> Fuse(Position p)
        {
            bool deck = p.GolemName && p.Hand.Contains(CardId.Fusion) && p.Slots > 0 && p.DeckToGrave;
            bool hound = p.Field.Contains(CardId.Hound) && !p.Pair;
            if (!deck && !hound && (!p.Hand.Contains(CardId.Fusion) || p.Slots == 0)) yield break;
            foreach (int fusion in new[] { CardId.Giant, CardId.Megaton, CardId.Ultimate, CardId.Howitzer })
            {
                if (!p.Extra.Contains(fusion)) continue;
                int amount = fusion == CardId.Giant ? 4 : fusion == CardId.Howitzer ? 2 : 3;
                var next = p.Copy();
                int golems = 0;
                if (deck)
                {
                    int catalyst = p.Field.Contains(CardId.Dark) ? CardId.Dark : CardId.Golem;
                    next.Leave(catalyst);
                    golems++;
                    amount--;
                }
                if (deck || !hound)
                {
                    next.Hand.Remove(CardId.Fusion);
                    next.Grave.Add(CardId.Fusion);
                }
                foreach (int id in next.Deck.Where(Gears.Contains).OrderByDescending(c => c == CardId.Golem && fusion == CardId.Megaton)
                    .ThenBy(c => c == CardId.Dark || c == CardId.Tanker).ToList())
                {
                    if (!deck || amount == 0) break;
                    next.Deck.Remove(id);
                    next.Grave.Add(id);
                    if (id == CardId.Golem) golems++;
                    amount--;
                }
                foreach (int id in next.Field.Where(Gears.Contains).OrderBy(c => Attack(c)).ToList())
                {
                    if (amount == 0) break;
                    if (id == CardId.Golem || id == CardId.Dark && p.GolemName) golems++;
                    next.Leave(id);
                    amount--;
                }
                foreach (int id in next.Hand.Where(Gears.Contains).OrderBy(c => c == CardId.Tanker).ToList())
                {
                    if (amount == 0) break;
                    next.Hand.Remove(id);
                    if (next.FieldToGrave) next.Grave.Add(id);
                    if (id == CardId.Golem) golems++;
                    amount--;
                }
                if (amount != 0 || next.Free <= 0 || fusion == CardId.Ultimate && golems == 0) continue;
                next.Extra.Remove(fusion);
                next.Fusion = fusion;
                next.Hits = fusion == CardId.Megaton ? Math.Max(1, golems) : 1;
                next.DoubleStrike = fusion == CardId.Megaton && deck && p.FieldToGrave && p.Field.Contains(CardId.Dark)
                    && p.Deck.Contains(CardId.Golem) && p.Deck.Count(Gears.Contains) >= 2 && golems >= 2;
                next.Summon(fusion, true, true);
                if (fusion == CardId.Howitzer) next.Burn += 1000;
                yield return next;
            }
        }

        private static IEnumerable<Position> Extend(Position p)
        {
            if (!p.Statue && p.Field.Contains(CardId.Statue) && !p.Pair)
            {
                bool revive = p.Battle && (p.GiantReady || p.Fusion == CardId.Giant)
                    && p.Enemies > 0 && p.TownRevive && p.Grave.Contains(CardId.Dark);
                int monster = (p.Hand.Contains(CardId.Dark) || revive) && !p.Tanker && p.Free >= 1
                    && (p.Deck.Contains(CardId.Tanker) || p.Hand.Contains(CardId.Tanker))
                    ? CardId.Tanker : new[] { CardId.Dark, CardId.Golem }.FirstOrDefault(id => p.Hand.Contains(id) || p.Deck.Contains(id));
                if (monster != 0)
                {
                    var next = p.Copy();
                    next.Statue = true;
                    next.Leave(CardId.Statue);
                    bool fromDeck = !next.Hand.Remove(monster);
                    if (fromDeck) next.Deck.Remove(monster);
                    Arrive(next, monster, true, fromDeck);
                    yield return next;
                }
            }
            if (p.Slots > 0 && p.Hand.Contains(CardId.Fortress) && !p.Spells.Contains(CardId.Fortress))
            {
                var protect = p.Copy();
                protect.Hand.Remove(CardId.Fortress);
                protect.Spells.Add(CardId.Fortress);
                protect.Slots--;
                yield return protect;
            }
            if (p.Spells.Contains(CardId.Advance) && !p.FreeGolem && p.CanDraw && p.Field.Count == 1
                && (p.Field.Contains(CardId.Wyvern) || p.Field.Contains(CardId.Tanker) || p.Field.Contains(CardId.Box)))
            {
                var draw = p.Copy();
                draw.Leave(p.Field[0]);
                draw.Draws++;
                draw.FreeGolem = true;
                yield return draw;
            }
            if (p.Field.Contains(CardId.Tanker) && !p.Pair && !p.Boost && p.Free > 0 && p.TownToGrave
                && p.Spells.Contains(CardId.Town) && (p.Deck.Contains(CardId.Dark) || p.Hand.Contains(CardId.Dark)))
            {
                var town = p.Copy();
                town.Boost = true;
                town.Spells.Remove(CardId.Town);
                town.Grave.Add(CardId.Town);
                town.Power += 600;
                bool fromDeck = !town.Hand.Remove(CardId.Dark);
                if (fromDeck) town.Deck.Remove(CardId.Dark);
                Arrive(town, CardId.Dark, true, fromDeck);
                yield return town;
            }
            if (p.Pair && p.CanLink && p.Field.Contains(CardId.Statue) && p.Field.Contains(CardId.Babel)
                && p.Extra.Contains(CardId.Knight) && p.FieldToGrave && !p.GearOnly)
            {
                var knight = p.Copy();
                knight.Pair = knight.CanLink = false;
                knight.Leave(CardId.Statue);
                knight.Leave(CardId.Babel);
                knight.Power += Attack(CardId.Statue) + Attack(CardId.Babel);
                knight.Extra.Remove(CardId.Knight);
                knight.Summon(CardId.Knight, true, true);
                knight.Grave.Remove(CardId.Statue);
                knight.Summon(CardId.Statue, true, false);
                // The recovered Statue is in defense. Its follow-up releases it.
                yield return knight;
            }
            if (p.CanLink && p.Extra.Contains(CardId.Ballista) && p.Zero && p.CanSearch && p.Deck.Contains(CardId.Town))
            {
                var pair = p.Field.Where(id => Gears.Contains(id) || id == CardId.Babel).OrderBy(Attack).Take(2).ToList();
                if (pair.Count == 2 && !pair.Any(c => c == CardId.Dark && !p.Pair))
                {
                    var link = p.Copy();
                    foreach (int material in pair) link.Leave(material);
                    if (p.Pair) link.Power += pair.Sum(id => Attack(id));
                    link.Extra.Remove(CardId.Ballista);
                    link.Pair = link.CanLink = false;
                    link.Summon(CardId.Ballista, true, true);
                    link.Deck.Remove(CardId.Town);
                    link.Grave.Add(CardId.Town);
                    link.Piercing += Math.Min(4500, link.Defense);
                    link.Pop++;
                    if (link.Enemies == 1) link.Cleared = link.ClearAtZero;
                    if (link.Free > 0 && link.TownToGrave && (link.Deck.Contains(CardId.Dark)
                        || link.Hand.Contains(CardId.Dark) || link.TownRevive && link.Grave.Contains(CardId.Dark)))
                    {
                        bool fromDeck = !(link.TownRevive && link.Grave.Remove(CardId.Dark)) && !link.Hand.Remove(CardId.Dark);
                        if (fromDeck) link.Deck.Remove(CardId.Dark);
                        Arrive(link, CardId.Dark, true, fromDeck);
                    }
                    yield return link;
                }
            }
            if (p.Fusion == 0)
                foreach (Position fusion in Fuse(p)) yield return fusion;
            foreach (int id in p.Hand.Distinct())
            {
                if (id == CardId.Statue && !p.StatueSpecial)
                    foreach (Step step in Open(p, new Offer { Id = id, Kind = ExecutorType.SpSummon })) yield return step.After;
                ExecutorType kind = StarterKind(id);
                if (kind == ExecutorType.Activate && !IsSpellStarter(id)) continue;
                foreach (Step step in Open(p, new Offer { Id = id, Kind = kind })) yield return step.After;
            }
        }

        private static bool IsSpellStarter(int id)
        {
            return id == CardId.Advance || id == CardId.Catapult || id == CardId.Exceptional || id == CardId.Urgent;
        }

        private static ExecutorType StarterKind(int id)
        {
            return id == CardId.Statue || id == CardId.Wyvern || id == CardId.Babel || id == CardId.Tanker
                || id == CardId.Hound || id == CardId.Dark ? ExecutorType.Summon : ExecutorType.Activate;
        }

        private static int Evaluate(Position p)
        {
            int score = p.Hand.Count * 2 + p.Draws * 2 + p.Protected * 2 + p.Pop * 6
                + (p.Normal ? 0 : 6) + Math.Max(0, p.Power) / 400 + p.Burn / 300;
            if (p.Field.Count == 0) score -= 12;
            if (p.Spells.Contains(CardId.Fortress)) score += 12 + p.Backrow * 2;
            if (!p.SetLocked && p.Hand.Contains(CardId.InfiniteImpermanence)) score += 4;
            if (p.GolemName && p.Hand.Contains(CardId.Fusion) && p.DeckToGrave) score += 9;
            if (p.Fusion == CardId.Giant) score += 32;
            else if (p.Fusion == CardId.Megaton) score += 14 + p.Hits * 3;
            else if (p.Fusion == CardId.Ultimate) score += 15;
            else if (p.Fusion == CardId.Howitzer) score += p.Battle ? 7 : 20;
            if (p.Hand.Contains(CardId.Statue) && !p.Statue) score += 4;
            if (p.Hand.Contains(CardId.Tanker) && p.Grave.Contains(CardId.Dark)) score += 3;
            int damage = p.Burn;
            if (p.Battle && !p.Unknown)
            {
                if (p.Enemies == 0)
                    damage += p.Power + (p.Fusion == CardId.Megaton ? 3300 * (p.Hits - 1) : 0);
                else if (p.Fusion == CardId.Giant)
                    damage += p.Piercing + (p.Cleared ? Math.Max(0, p.Power - 4500) : 0);
                else if (p.DoubleStrike && p.SingleAttackTarget && p.Enemies == 1 && p.MinPower < 3300)
                    damage += p.Power + 3300 - p.MinPower;
                else if (p.Fusion == CardId.Ultimate)
                    damage += Math.Max(0, 4400 - p.MinPower);
            }
            if (damage >= p.EnemyLP) score += 300;
            score += Math.Min(damage, p.EnemyLP) / 700;
            return score - p.Exposure * 7 - (p.Summons >= 5 && p.Fusion == 0 ? 6 : 0);
        }

        private static int Preference(Position p, Step step)
        {
            int id = step.Offer.Id;
            if (id == CardId.Dark && p.FreeGolem && !p.Dark) return 21;
            if (id == CardId.Catapult && step.Target == CardId.Town) return 16;
            if (id == CardId.Advance && step.Target == CardId.Fortress && p.Hand.Contains(CardId.Catapult)
                && p.Field.Count == 0 && p.Deck.Contains(CardId.Dark) && (p.Enemies > 0 || p.Backrow > 0))
                return 38;
            if (id == CardId.Statue && step.Offer.Kind == ExecutorType.SpSummon) return 15;
            if (id == CardId.Advance && step.Target == CardId.Catapult && !p.GolemName
                && p.Field.Count == 0 && p.Deck.Contains(CardId.Dark)) return 16;
            if (id == CardId.Advance && step.Target == CardId.Fortress && p.Hand.Contains(CardId.Catapult)) return 14;
            if (id == CardId.Babel && !p.Hand.Contains(CardId.Wyvern)) return 10;
            if (id == CardId.Tanker && p.Spells.Contains(CardId.Town) && !p.Tanker && p.Deck.Contains(CardId.Dark))
                return 14;
            if (id == CardId.Tanker && (p.Hand.Contains(CardId.Dark) || p.Grave.Contains(CardId.Dark) && p.Enemies > 0)) return 11;
            if (id == CardId.Statue && !p.Statue) return 8;
            if (id == CardId.Wyvern && p.CanSearch) return 5;
            if (id == CardId.Urgent && p.Battle) return 7;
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
                ClientCard card = menu.ActivableCards[i];
                int desc = menu.ActivableDescs[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !IsSpellStarter(card.Id)
                    || desc != 0 && desc != -1 && desc != Util.GetStringId(card.Id, 0)
                    || DefaultCheckWhetherCardIsNegated(card) || DefaultCheckWhetherSpellActivateWillBeNegated(card)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                    Description = desc, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SummonableCards.Count; i++)
            {
                ClientCard card = menu.SummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !card.IsMonster()
                    || StarterKind(card.Id) != ExecutorType.Summon || card.Level > 4
                        && card.Id != CardId.Babel && !(card.Id == CardId.Dark && freeGolem)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
                    Description = -1, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SpecialSummonableCards.Count; i++)
            {
                ClientCard card = menu.SpecialSummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || card.Id != CardId.Statue) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.SpSummon, Id = card.Id,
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
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.Id).OrderBy(id => id)))
                Logger.DebugWriteLine("AncientGear observed a different outcome for " + expected.Offer.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _normalUsed = statueUsed = statueSpecial = catapultUsed = darkUsed = wyvernUsed = tankerUsed = false;
            advanceUsed = freeGolem = urgentUsed = gearOnly = machineAttacks = setLocked = noAdvance = boostUsed = false;
            summons = fusionTarget = fusionSource = 0;
            payment = null;
            giantFusion = null;
            giantGolem = null;
            handImpermanence = handNegateTarget = null;
            finishingSource = null;
            chixiaoUsed = false;
            if (Duel.Turn == 1) searchLockedThrough = 0;
            doubleAttacker = null;
            ballistaTarget = null;
            expected = null;
            RetireMenu();
            if (Duel.Turn == 1) CheckList();
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            if (Duel.Phase != DuelPhase.Main1) doubleAttacker = null;
            Reconcile();
            RetireMenu();
            fusionTarget = fusionSource = 0;
            payment = null;
            giantFusion = null;
            giantGolem = null;
            handImpermanence = handNegateTarget = null;
            finishingSource = null;
            ballistaTarget = null;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                _normalUsed = true;
                summons++;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer != 0) return;
            summons += Duel.LastSummonedCards.Count;
            if (payment != null && payment.Link == Duel.GetCurrentSolvingChainInfo() && !Duel.IsCurrentSolvingChainNegated()
                && payment.SentDark && payment.SentGolem && payment.Materials == 3)
                doubleAttacker = Duel.LastSummonedCards.FirstOrDefault(c => c.Id == CardId.Megaton && c.Controller == 0);
            if (Duel.GetCurrentSolvingChainInfo() == null && Duel.LastSummonedCards.Any(c => c.Id == CardId.Statue))
                statueSpecial = true;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card != null && card == doubleAttacker && previousLocation == (int)CardLocation.MonsterZone)
                doubleAttacker = null;
            // Bind the field name to the selected card before it moves. Dark
            // also has the Golem name in the GY, even when sent from the Deck.
            if (card != null && payment != null && payment.Link == Duel.GetCurrentSolvingChainInfo()
                && previousControler == 0 && currentControler == 0 && currentLocation == (int)CardLocation.Grave
                && Gears.Contains(card.Id))
            {
                if (previousLocation == (int)CardLocation.MonsterZone && card == payment.Dark) payment.SentDark = true;
                if (previousLocation == (int)CardLocation.Deck && card.Id == CardId.Golem) payment.SentGolem = true;
                payment.Materials++;
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.SpellZone
                && card != null && card.IsFacedown()) noAdvance = true;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == doubleAttacker && (currentPosition & (int)CardPosition.FaceDown) != 0)
                doubleAttacker = null;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            RetireMenu();
            if (player != 0 || card != handImpermanence) handImpermanence = handNegateTarget = null;
            if (player != 0 || card != finishingSource) finishingSource = null;
            // Both Chixiao effects share a use limit, even if the link is negated.
            if (player == 1 && card != null && card.IsCode((int)Enums.Floodgate.SwordsoulGrandmaster_Chixiao))
                chixiaoUsed = true;
            if (player != 0 || card == null) return;
            if (card.Id == CardId.Catapult) catapultUsed = true;
            if (card.Id == CardId.Statue) statueUsed = true;
            if (card.Id == CardId.Dark) darkUsed = true;
            if (card.Id == CardId.Wyvern) wyvernUsed = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.IsActivateCode(_CardId.MistakenArrest) && !Duel.IsCurrentSolvingChainNegated())
                searchLockedThrough = Duel.Turn + 1;
            if (link == null || link.ActivatePlayer != 0) return;
            if (link.IsActivateCode(CardId.Tanker) && link.ActivateDescription == Util.GetStringId(CardId.Tanker, 0))
                tankerUsed = true;
            if (link.IsActivateCode(CardId.Tanker) && link.ActivateDescription == Util.GetStringId(CardId.Tanker, 1))
                boostUsed = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (expected != null && expected.Offer.Id == link.ActivateId) expected = null;
                return;
            }
            if (link.IsActivateCode(CardId.Advance))
            {
                if (link.ActivateDescription == Util.GetStringId(CardId.Advance, 0)) freeGolem = true;
                else advanceUsed = setLocked = true;
            }
            if (link.IsActivateCode(CardId.Dark) || link.IsActivateCode(CardId.Wyvern)) setLocked = true;
            if (link.IsActivateCode(CardId.Fortress) && link.ActivateLocation == CardLocation.Grave) gearOnly = true;
            if (link.IsActivateCode(CardId.Urgent) && link.ActivateLocation != CardLocation.Grave)
                urgentUsed = machineAttacks = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            RetireMenu();
            ballistaTarget = null;
            payment = null;
            giantFusion = null;
            giantGolem = null;
            handImpermanence = handNegateTarget = null;
            finishingSource = null;
            fusionTarget = fusionSource = 0;
        }

        public AncientGearExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            AddExecutor(ExecutorType.GoToBattlePhase, HasLethal);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, UnlockSearch);
            AddExecutor(ExecutorType.Activate, CardId.Dark, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Wyvern, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Box, () => DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Fortress, FortressEffect);
            AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, ClearBeforeStarter);
            AddExecutor(ExecutorType.Activate, CardId.Howitzer);
            AddExecutor(ExecutorType.Activate, CardId.Megaton);
            AddExecutor(ExecutorType.Activate, CardId.Ultimate);
            AddExecutor(ExecutorType.Activate, CardId.Town, () => Card.Location == CardLocation.Grave || !Field(CardId.Town));
            AddExecutor(ExecutorType.Activate, CardId.Ballista, BallistaEffect);
            AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, ClearBeforeBoost);
            AddExecutor(ExecutorType.Activate, CardId.Tanker, TankerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Statue, () => Ready() && (Live(CardId.Dark) || Live(CardId.Golem)
                || Live(CardId.Tanker) && StatueRevival() && Bot.MonsterZone.Take(5).Any(c => c == null)));
            AddExecutor(ExecutorType.Activate, CardId.Advance, () => (Field(CardId.Dark) || Field(CardId.Golem))
                && Hand(CardId.Fusion) && !Field(CardId.Fortress) && Searchable(CardId.Fortress) && AdvanceEffect());
            AddExecutor(ExecutorType.Activate, CardId.Fusion, () => (Field(CardId.Golem) || Field(CardId.Dark)) && FuseNow());
            AddExecutor(ExecutorType.SpSummon, CardId.Statue, ProtectedStatue);
            AddExecutor(ExecutorType.Activate, CardId.Catapult, CatapultEffect);
            AddExecutor(ExecutorType.Activate, CardId.Advance, AdvanceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Exceptional, UseExceptional);
            AddExecutor(ExecutorType.SpSummon, CardId.Statue, () => Planned(true));
            AddExecutor(ExecutorType.Activate, CardId.Urgent, UrgentEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Ballista, ScheduleBallista);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, RecoverStatue);
            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Grave(CardId.Statue) && (Field(CardId.Babel) || SpentDark()));
            AddExecutor(ExecutorType.Summon, CardId.Tanker, TankerAfterGiant);
            AddExecutor(ExecutorType.Summon, CardId.Babel, () => Planned(BabelSummon()));
            AddExecutor(ExecutorType.Activate, CardId.Babel, () => Ready() && !Card.IsDisabled()
                && Card.Location == CardLocation.MonsterZone && ActivateDescription != Util.GetStringId(CardId.Babel, 2)
                && BabelPartner());
            AddExecutor(ExecutorType.Summon, CardId.Dark, () => Planned(Bot.GetMonsterCount() == 0));
            AddExecutor(ExecutorType.Summon, CardId.Tanker, () => Planned(Hand(CardId.Dark) || Enemy.GetMonsterCount() > 0 && Grave(CardId.Dark)));
            AddExecutor(ExecutorType.Summon, CardId.Wyvern, () => Planned(true));
            AddExecutor(ExecutorType.Summon, CardId.Statue, () => Planned(true));
            AddExecutor(ExecutorType.Summon, CardId.Tanker, () => Planned(true));
            AddExecutor(ExecutorType.Summon, CardId.Hound, () => Planned(true));
            AddExecutor(ExecutorType.Activate, CardId.Hound, FuseNow);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, FuseNow);
            AddExecutor(ExecutorType.SpSummon, CardId.Ballista, BallistaSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.Gigant, () => Pair(4, CardId.Box, CardId.Tanker, CardId.Wyvern));
            AddExecutor(ExecutorType.Activate, CardId.Gigant, () => DefaultCheckWhetherBotCanSearch());
            FinishRoutes();
        }

        public override bool OnSelectHand() { return false; }

        private bool SearchStarter(MainPhase menu)
        {
            bool gearSpell = Bot.HasInDeck(CardId.Fusion) || Bot.HasInDeck(CardId.Fortress)
                || Bot.HasInDeck(CardId.Catapult);
            if (!gearSpell) return false;
            if (!wyvernUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Wyvern)
                && menu.SummonableCards.Any(c => c.Id == CardId.Wyvern)) return true;
            if (darkUsed || !Live(CardId.Dark) || DefaultCheckWhetherCardIdIsNegated(CardId.Dark)) return false;
            return !statueUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Statue)
                && (menu.SpecialSummonableCards.Any(c => c.Id == CardId.Statue)
                    || menu.SummonableCards.Any(c => c.Id == CardId.Statue));
        }

        private static bool ActiveColossus(ClientCard card)
        {
            return card != null && card.Controller == 1 && card.Location == CardLocation.MonsterZone
                && card.IsFaceup() && card.Id == _CardId.ThunderDragonColossus && !card.IsDisabled();
        }

        private bool ActiveChixiao(ClientCard card)
        {
            if (chixiaoUsed || card == null || card.Controller != 1 || card.Location != CardLocation.MonsterZone
                || !card.IsFaceup() || !card.IsCode((int)Enums.Floodgate.SwordsoulGrandmaster_Chixiao)
                || DefaultCheckWhetherCardIsNegated(card) || resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                || Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                || Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                || Enemy.HasInSpellZone((int)Enums.Floodgate.LightImprisoningMirror, true, true)) return false;
            // The hand is private. Only a public Swordsoul card or Wyrm monster
            // in the opposing graveyard establishes a visible banish cost.
            return Enemy.Graveyard.Any(c => c.Id > 0 && (c.HasSetcode(0x16b) || c.IsMonster()
                && (c.HasRace(CardRace.Wyrm) || c.Race == 0 && c.Data != null && c.Data.Race == (int)CardRace.Wyrm)));
        }

        private bool CanExtendPastChixiao(MainPhase menu)
        {
            // A disabled special-summoned Statue still makes Ballista with
            // Tanker. Keep the normal summon for Tanker and Wyvern's search.
            if (_normalUsed || statueSpecial || statueUsed || tankerUsed || wyvernUsed || darkUsed
                || !menu.SpecialSummonableCards.Any(c => c.Id == CardId.Statue && c.Location == CardLocation.Hand)
                || !menu.SummonableCards.Any(c => c.Id == CardId.Tanker && c.Location == CardLocation.Hand)
                || !Hand(CardId.Wyvern) && !(Grave(CardId.Wyvern) && TownCanRevive())
                || DefaultCheckWhetherCardIdIsNegated(CardId.Tanker) || DefaultCheckWhetherCardIdIsNegated(CardId.Wyvern)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Statue) || DefaultCheckWhetherCardIdIsNegated(CardId.Dark)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Ballista)) return false;
            return !noAdvance && !advanceUsed && Live(CardId.Advance) && Searchable(CardId.Fortress)
                && Bot.HasInExtra(CardId.Ballista) && Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard>(), CardType.Link) != 0
                && TownTarget() && TownCanTrigger() && Bot.HasInDeck(CardId.Dark) && Live(CardId.Fusion);
        }

        // Once we commit a starter, Impermanence can no longer be played from hand.
        private bool UnlockSearch()
        {
            MainPhase menu = Duel.MainPhase;
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || menu == null || CurrentTiming != -1
                || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn || Card.Location != CardLocation.Hand
                || !menu.ActivableCards.Contains(Card) || !Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || Bot.GetMonsterCount() != 0 || Bot.GetSpellCount() != 0 || !Bot.DeckTrackingActive
                || Duel.Turn <= searchLockedThrough || resolvedEffectIdList.Contains(_CardId.LockBird)
                || Enemy.HasInMonstersZone(_CardId.ThunderKingRaiOh, notDisabled: true, faceUp: true)
                || Enemy.HasInSpellZone(_CardId.DeckLockdown, notDisabled: true, faceUp: true)
                || Enemy.HasInSpellZone(_CardId.Mistake, notDisabled: true, faceUp: true)
                || Enemy.HasInSpellZone(_CardId.DoomZDestruction, notDisabled: true, faceUp: true)) return false;
            var locks = Enemy.GetFaceupMonsters().Where(ActiveColossus).ToList();
            if (locks.Count > 1 || !SearchStarter(menu)) return false;
            if (locks.Count == 0)
            {
                if (!DefaultCheckWhetherBotCanSearch() || menu.ActivableCards.Any(c => c.Id == CardId.Fortress
                    && c.Location == CardLocation.Hand && !DefaultSpellWillBeNegated(c))) return false;
                locks = Enemy.GetFaceupMonsters().Where(ActiveChixiao).ToList();
                if (locks.Count == 1 && CanExtendPastChixiao(menu)) return false;
            }
            if (locks.Count != 1 || locks[0].IsShouldNotBeTarget() || locks[0].IsShouldNotBeSpellTrapTarget()) return false;
            handImpermanence = Card;
            handNegateTarget = locks[0];
            return true;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Targets can be requested before the first link is appended.
            if (finishingSource != null && hint == HintMsg.Destroy && min == 1 && max == 1
                && Duel.GetCurrentSolvingChainInfo() == null
                && (Duel.CurrentChain.Count == 0 || Duel.GetCurrentChainCard() == finishingSource))
            {
                finishingSource = null;
                var fuel = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.SpellZone && c.IsFaceup()).ToList();
                var target = Prefer(fuel, min, max, CardId.Advance, CardId.Fortress);
                if (target != null) return target;
            }
            if (handImpermanence != null && hint == HintMsg.Disable && min == 1 && max == 1
                && Duel.GetCurrentSolvingChainInfo() == null
                && (Duel.CurrentChain.Count == 0 || Duel.GetCurrentChainCard() == handImpermanence))
            {
                ClientCard target = handNegateTarget;
                handImpermanence = handNegateTarget = null;
                if (target != null && cards.Contains(target) && (ActiveColossus(target) || ActiveChixiao(target))
                    && !target.IsShouldNotBeTarget() && !target.IsShouldNotBeSpellTrapTarget())
                    return new List<ClientCard> { target };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool LiveBattle()
        {
            return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase;
        }

        private bool OfferSpell(bool fallback)
        {
            if (!Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            if (Card.Location == CardLocation.SpellZone) return fallback && !Card.IsFaceup();
            return Card.Location == CardLocation.Hand && Planned(fallback);
        }

        private bool UseExceptional()
        {
            if (Card.Location != CardLocation.Grave)
                return !gearOnly && OfferSpell(Searchable(CardId.Urgent) && !urgentUsed);
            if (gearOnly || !Grave(CardId.Babel) || !BabelPartner()) return false;
            return Field(CardId.Advance) || Field(CardId.Knight) || Field(CardId.Town);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Exceptional, 2))
                return !gearOnly && !urgentUsed && Hand(CardId.Urgent)
                    && Enemy.GetMonsterCount() == Bot.GetMonsterCount()
                    && (Bot.HasInDeck(CardId.Babel) || Bot.HasInDeck(CardId.Dark))
                    && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2;
            return base.OnSelectYesNo(desc);
        }

        private bool UrgentEffect()
        {
            if (Card.Location == CardLocation.Grave) return Searchable(CardId.Babel);
            if (gearOnly || urgentUsed || Field(CardId.Dark) || !Ready()) return false;
            if (Card.Location != CardLocation.Hand) return true;
            if (Duel.Phase == DuelPhase.Standby || Duel.Player == 1) return true;
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            // Advance can draw this Quick-Play before the next idle menu.
            // Decline this window and recheck the actual Catapult offer there.
            const int drawAfterChain = 0x10000 | 0x8000;
            if (CurrentTiming != -1 && (CurrentTiming & drawAfterChain) == drawAfterChain && Duel.CurrentChain.Count == 0
                && freeGolem && !catapultUsed && Field(CardId.Advance) && Hand(CardId.Catapult)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Catapult) && !DefaultCheckAllAvailableSpellColumnNegated()
                && CatapultCanFuse() && StatueCanFinish() && CatapultBeforeSchedule()) return false;
            return Planned(true);
        }

        private static bool ActiveGiant(ClientCard card)
        {
            return card.Id == CardId.Giant && card.Location == CardLocation.MonsterZone
                && card.IsFaceup() && card.IsAttack() && !card.Attacked && card.Attack >= 4500 && !card.IsDisabled();
        }

        private bool HoundCanKeepGiant()
        {
            if (!Bot.GetFaceupMonsters().Any(ActiveGiant)) return true;
            if (Enemy.LifePoints <= 1000 && Bot.HasInExtra(CardId.Howitzer)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Howitzer)) return true;
            // Hound can only pay with hand and field cards. Count our own
            // face-down materials too, then let the actual offers decide.
            int needed = Bot.HasInExtra(CardId.Giant) ? 4
                : Bot.HasInExtra(CardId.Megaton) || Bot.HasInExtra(CardId.Ultimate) ? 3 : 2;
            return Bot.Hand.Concat(Bot.GetMonsters()).Count(c => c.IsMonster() && c.HasSetcode(0x7)
                && !ActiveGiant(c)) >= needed;
        }

        private bool FuseNow()
        {
            if (!Ready()) return false;
            if (Card.Id == CardId.Hound && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Hound, 0)))
                return true;
            if (Card.Id == CardId.Hound && LiveBattle() && !HoundCanKeepGiant()) return false;
            if (Card.Id == CardId.Fusion && DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            if (!LiveBattle() && Field(CardId.Giant) && Enemy.LifePoints > 1000) return false;
            fusionSource = Card.Id;
            fusionTarget = 0;
            return true;
        }

        private bool ProtectedColossus(ClientCard target)
        {
            return ActiveColossus(target) && Enemy.Graveyard.Any(c => c.HasRace(CardRace.Thunder));
        }

        // These two threats activate at battle start. Limit the exception to
        // an exposed defender so other attack restrictions still use the base checks.
        private bool GiantStopsTrigger(ClientCard target)
        {
            return target.Controller == 1 && target.IsFaceup() && target.Location == CardLocation.MonsterZone
                && target.IsCode(_CardId.EaterOfMillions, _CardId.ElShaddollConstruct) && target.GetDefensePower() >= 0
                && target.EquipCards.Count == 0 && target.OwnTargets.Count == 0
                && Enemy.GetMonsterCount() == 1 && !Enemy.SpellZone.Any(c => c != null && c.IsFaceup());
        }

        private bool CanClear(ClientCard target, bool giant = false)
        {
            if (target == null || target.IsMonsterInvincible() || target.IsShouldNotBeTarget()
                || target.IsMonsterDangerous() && !(giant && GiantStopsTrigger(target))) return false;
            return !ProtectedColossus(target);
        }

        private int GiantDamage(int attack, int followUp)
        {
            int piercing = 0;
            foreach (ClientCard target in Enemy.GetMonsters())
            {
                if (!target.IsFaceup() || target.GetDefensePower() < 0 || target.GetDefensePower() >= attack) return 0;
                // Colossus can replace destruction after taking battle damage.
                // This does not activate a monster effect, even under Giant.
                if (ProtectedColossus(target)) followUp = 0;
                else if (!CanClear(target, true)) return 0;
                piercing += attack - target.GetDefensePower();
            }
            return piercing + followUp;
        }

        // The extra attack only converts to a direct hit if the first
        // battle can clear the sole opposing monster. Megaton cannot pierce.
        private ClientCard OpenAttackTarget()
        {
            if (Enemy.GetMonsterCount() != 1 || Enemy.GetSpellCount() != 0
                || DefaultCheckWhetherCardIdIsNegated(CardId.Megaton)) return null;
            ClientCard target = Enemy.GetFaceupMonsters().FirstOrDefault();
            if (!CanClear(target) || !target.IsAttack() || target.Attack < 0 || target.Attack >= 3300) return null;
            if (Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < Math.Max(c.BaseAttack, Attack(c.Id))))
                return null;
            return target;
        }

        private bool MegatonCloses(int spare)
        {
            ClientCard target = OpenAttackTarget();
            if (target == null || !Bot.DeckTrackingActive || Gears.Sum(id => Bot.GetCardCountInDeck(id)) < 2
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)) return false;
            ClientCard dark = Bot.GetFaceupMonsters().FirstOrDefault(c =>
                c.Id == CardId.Dark && c.CurrentCode == CardId.Golem && !c.IsDisabled());
            if (dark == null || Util.GetBotAvailZonesFromExtraDeck(dark, CardType.Fusion) == 0) return false;
            int needed = Enemy.LifePoints + target.Attack - spare;
            return needed > 4500 && needed <= 6600;
        }

        private int ChooseFusion(IList<ClientCard> cards)
        {
            bool deck = fusionSource == CardId.Fusion && Bot.GetFaceupMonsters().Any(c => c.CurrentCode == CardId.Golem)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            var reserve = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.CurrentCode != CardId.Golem
                && (!machineAttacks || c.HasRace(CardRace.Machine)));
            int spare = reserve.Sum(c => Math.Max(0, c.Attack));
            bool boost = !boostUsed && reserve.Any(c => c.Id == CardId.Tanker && !c.IsDisabled())
                && (Field(CardId.Town) || Field(CardId.Fortress));
            if (Enemy.LifePoints <= 1000 && cards.Any(c => c.Id == CardId.Howitzer))
                return CardId.Howitzer;
            // Megaton counts materials with a live Golem name. A second Dark
            // from the Deck does not qualify as another copy of the original.
            if (LiveBattle() && deck && Bot.HasInDeck(CardId.Golem)
                && cards.Any(c => c.Controller == 0 && c.Id == CardId.Megaton)
                && (Enemy.GetMonsterCount() == 0 && Enemy.LifePoints > 4500 + spare
                    && Enemy.LifePoints <= 6600 + spare + (boost ? 1800 : 0) || MegatonCloses(spare)))
                return CardId.Megaton;
            if (!LiveBattle() && !deck && cards.Any(c => c.Id == CardId.Howitzer)
                && !cards.Any(c => c.Id == CardId.Giant)) return CardId.Howitzer;
            return CardId.Giant;
        }

        private bool BallistaEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Ballista, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (!Field(CardId.Town) && !Field(CardId.Advance)
                && !(Field(CardId.Fortress) && (Grave(CardId.Dark) || Hand(CardId.Dark)
                    || LiveBattle() && Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() >= 4500)
                    && (Grave(CardId.Wyvern) || Grave(CardId.Tanker))))) return false;
            ballistaTarget = Enemy.GetFaceupMonsters()
                .Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            return ballistaTarget != null;
        }

        private bool HasLethal()
        {
            if (!LiveBattle() || Hand(CardId.Fortress) && !Field(CardId.Fortress) && Enemy.GetSpellCount() > 0) return false;
            var attackers = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.Attack > 0
                && (!machineAttacks || c.HasRace(CardRace.Machine))).ToList();
            int power = attackers.Sum(c => c.Attack);
            bool extra = doubleAttacker != null && attackers.Contains(doubleAttacker) && !doubleAttacker.IsDisabled()
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Megaton) && Enemy.GetSpellCount() == 0;
            // Direct attack flags are first supplied by the battle command.
            // This estimate is used only to preserve the bodies in Main Phase 1.
            if (Enemy.GetMonsterCount() == 0)
                return power + (extra ? doubleAttacker.Attack : 0) >= Enemy.LifePoints;
            // Preserve the remaining attackers instead of overlaying for Gigant.
            if (extra)
            {
                ClientCard target = OpenAttackTarget();
                if (target != null && doubleAttacker.Attack > target.Attack
                    && power + doubleAttacker.Attack - target.Attack >= Enemy.LifePoints) return true;
            }
            ClientCard giant = attackers.FirstOrDefault(c => c.Id == CardId.Giant && !c.IsDisabled());
            if (giant == null) return false;
            return GiantDamage(giant.Attack, power - giant.Attack) >= Enemy.LifePoints;
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (attacker.Controller == 0 && attacker.Id == CardId.Giant && attacker.IsFaceup() && !attacker.IsDisabled()
                && GiantStopsTrigger(defender) && attacker.GetAttackPower() > defender.GetDefensePower()) return true;
            return base.OnPreBattleBetween(attacker, defender);
        }

        private ClientCard BestVictim(ClientCard attacker, IList<ClientCard> legal)
        {
            bool piercing = !attacker.IsDisabled() && attacker.IsCode(CardId.Giant, CardId.Golem, CardId.Ultimate);
            foreach (var target in legal.Where(c => c.Controller == 1 && c.IsFaceup() && (c.IsAttack() || piercing))
                .OrderBy(c => c.GetDefensePower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (attacker.RealPower <= target.RealPower || !OnPreBattleBetween(attacker, target)) continue;
                if (attacker.RealPower > target.RealPower && (piercing || attacker.RealPower - target.RealPower >= Enemy.LifePoints))
                    return target;
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
            {
                var direct = attackers.Where(c => c.CanDirectAttack && (!machineAttacks || c.HasRace(CardRace.Machine))).ToList();
                var finisher = direct.FirstOrDefault(c => c.GetAttackPower() >= Enemy.LifePoints);
                // Giant stops monster activations throughout battle. These attackers
                // also close the Spell/Trap activation window during their attack.
                if (Enemy.GetSpellCount() > 0)
                {
                    var protectedHit = direct.FirstOrDefault(c => !c.IsDisabled()
                        && c.IsCode(CardId.Dark, CardId.Golem, CardId.Hound, CardId.Ultimate, CardId.Megaton)
                        && (finisher == null || c.GetAttackPower() >= Enemy.LifePoints));
                    if (protectedHit != null) return AI.Attack(protectedHit, null);
                }
                if (finisher != null) return AI.Attack(finisher, null);
                if (direct.Count > 0) return AI.Attack(direct.Last(), null);
                if (Duel.BattlePhase.CanMainPhaseTwo) return AI.ToMainPhase2();
                if (Duel.BattlePhase.CanEndPhase) return AI.ToEndPhase();
                return base.OnBattle(attackers, defenders);
            }
            foreach (var attacker in attackers.OrderByDescending(c => c.Id == CardId.Giant))
            {
                var defender = BestVictim(attacker, defenders);
                if (defender != null) return AI.Attack(attacker, defender);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            var target = attacker == null ? null : BestVictim(attacker, legalTargets);
            if (target == null && cancelable && attacker != null && attacker.Id == CardId.Giant
                && preferred != null && legalTargets.Contains(preferred) && preferred.IsFaceup()
                && preferred.IsCode(_CardId.EaterOfMillions, _CardId.ElShaddollConstruct)) return new List<ClientCard>();
            return target == null ? base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable)
                : new List<ClientCard> { target };
        }

        private bool FortressEffect()
        {
            if (Card.Location != CardLocation.Grave) return !Field(CardId.Fortress);
            // Recheck actual power after the boost before offering the opponent
            // another response or a Maxx "C" draw for an unnecessary revival.
            return !boostUsed || !Bot.GetFaceupMonsters().Any(ActiveGiant) || !HasLethal();
        }

        private bool ClearBeforeStarter()
        {
            // A face-up Wyrm can pay for Blackout even when disabled. Clear the
            // unknown set while Duster itself would be our only target.
            MainPhase menu = Duel.MainPhase;
            if (!LiveBattle() || CurrentTiming != -1 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || Card.Location != CardLocation.Hand || !menu.ActivableCards.Contains(Card)
                || DefaultSpellWillBeNegated(Card) || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || Bot.GetMonsterCount() != 0 || Bot.GetSpellCount() != 0 || !Bot.DeckTrackingActive
                || Enemy.GetSpellCount() != 1 || !Enemy.SpellZone.Any(c => c != null && c.IsFacedown())
                || !Enemy.GetFaceupMonsters().Any(c => c.HasRace(CardRace.Wyrm))) return false;
            return DefaultCheckWhetherBotCanSearch() && SearchStarter(menu) && !CanExtendPastChixiao(menu);
        }

        private bool ClearBeforeBoost()
        {
            // Clear a lone set while Fortress still protects our attackers.
            // If another Spell can pay for Tanker, keep that protection instead.
            MainPhase menu = Duel.MainPhase;
            if (!LiveBattle() || CurrentTiming != -1 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || Card.Location != CardLocation.Hand || !menu.ActivableCards.Contains(Card)
                || DefaultSpellWillBeNegated(Card) || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || Enemy.GetSpellCount() != 1 || !Enemy.SpellZone.Any(c => c != null && c.IsFacedown())
                || Field(CardId.Town) || Field(CardId.Advance)) return false;
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                ClientCard tanker = menu.ActivableCards[i];
                if (tanker.Id == CardId.Tanker && menu.ActivableDescs[i] == Util.GetStringId(CardId.Tanker, 1)
                    && TankerBoostCloses(tanker)) return true;
            }
            return false;
        }

        private bool TankerBoostCloses(ClientCard tanker)
        {
            if (boostUsed || !LiveBattle() || !Duel.MainPhase.ActivableCards.Contains(tanker)
                || DefaultCheckWhetherCardIsNegated(tanker)
                || !Bot.HasInSpellZone(CardId.Fortress, true, true) || Enemy.GetSpellCount() > 2
                || Enemy.SpellZone.Any(c => c != null && c.IsFaceup())) return false;
            // Against two sets, clear them first if possible. Otherwise risk
            // Fortress only if Giant has a single defender to clear for lethal.
            if (Enemy.GetSpellCount() == 2 && (Enemy.GetMonsterCount() != 1
                || Enemy.SpellZone.Count(c => c != null && c.IsFacedown()) != 2
                || Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.HarpiesFeatherDuster
                    && !DefaultSpellWillBeNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c)))) return false;
            var attackers = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.Attack > 0
                && (!machineAttacks || c.HasRace(CardRace.Machine))).ToList();
            var giant = attackers.FirstOrDefault(ActiveGiant);
            if (giant == null || !attackers.Contains(tanker)
                || !attackers.Any(c => c.CurrentCode == CardId.Golem && !c.IsDisabled())
                || Enemy.GetMonsters().Any(c => !c.IsFaceup() || !CanClear(c, true))) return false;
            // Tanker lists Golem, and the second attacker has its current name.
            // Count 600 each only when Giant can clear the way for both.
            int damage = GiantDamage(giant.Attack, attackers.Sum(c => c.Attack) - giant.Attack);
            return damage > 0 && damage < Enemy.LifePoints && damage + 1200 >= Enemy.LifePoints;
        }

        private bool TankerEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Tanker, 1))
            {
                if (Field(CardId.Town)) return true;
                if (TankerBoostCloses(Card) || LiveBattle() && Enemy.GetMonsterCount() == 1 && Enemy.GetSpellCount() == 0
                    && !Field(CardId.Advance) && Field(CardId.Fortress) && Grave(CardId.Dark) && TownCanRevive()
                    && Bot.GetFaceupMonsters().Any(ActiveGiant))
                {
                    finishingSource = Card;
                    return true;
                }
                // With a remaining normal and no battle a spent Tanker
                // need not trade our continuous protection for another body.
                if (!_normalUsed && !LiveBattle() && Field(CardId.Giant)) return false;
                return Field(CardId.Fortress) && (Grave(CardId.Dark) || Hand(CardId.Dark));
            }
            return true;
        }

        private bool ProtectedStatue()
        {
            // Catapult's fallback would destroy our only protection before
            // Dark can search. Statue leaves Fortress active for both effects.
            MainPhase menu = Duel.MainPhase;
            if (disconnected.IsCancellationRequested || !LiveBattle() || CurrentTiming != -1 || Duel.CurrentChain.Count != 0
                || Card.Location != CardLocation.Hand || !menu.SpecialSummonableCards.Contains(Card)
                || statueSpecial || statueUsed || !Ready() || darkUsed || !Live(CardId.Dark)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Dark) || !Hand(CardId.Fusion) && !Searchable(CardId.Fusion)
                || Bot.GetMonsterCount() != 0 || !Bot.HasInSpellZone(CardId.Fortress, true, true)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Fortress)
                || Bot.SpellZone.Count(c => c != null && c.IsFaceup()) != 1) return false;
            if (!menu.ActivableCards.Any(c => c.Id == CardId.Catapult && c.Location == CardLocation.Hand)) return false;
            if (Enemy.GetFaceupMonsters().Any(ActiveChixiao)) return true;

            // Save the normal summon for Tanker and the only Fortress for
            // its boost. Catapult itself can pay Dark's discard after searching.
            if (_normalUsed || !menu.SummonableCards.Contains(Card) || tankerUsed || boostUsed || catapultUsed
                || Enemy.GetMonsterCount() != 1 || Enemy.GetSpellCount() != 2
                || Enemy.SpellZone.Count(c => c != null && c.IsFacedown()) != 2
                || Hand(CardId.Town) || Hand(CardId.Advance) || !CatapultCanFuse() || !Searchable(CardId.Tanker)
                || !Bot.HasInExtra(CardId.Giant) || !TownCanRevive() || DefaultCheckAllAvailableSpellColumnNegated()
                || DefaultCheckWhetherCardIdIsNegated(CardId.Tanker) || DefaultCheckWhetherCardIdIsNegated(CardId.Fusion)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Giant)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                || !CanClear(Enemy.GetFaceupMonsters().FirstOrDefault(), true)) return false;
            int damage = GiantDamage(Attack(CardId.Giant), Attack(CardId.Tanker) + Attack(CardId.Dark));
            return damage > 0 && damage < Enemy.LifePoints && damage + 1200 >= Enemy.LifePoints;
        }

        private static bool StatueDamageCloses(int damage, int life, bool spentBoost)
        {
            return damage > 0 && damage < life
                && damage + Attack(CardId.Tanker) + Attack(CardId.Dark) + (spentBoost ? 0 : 1200) >= life;
        }

        private bool StatueCanFinish(bool tankerFirst = false)
        {
            // With one defender, Tanker must bring out Statue before Giant.
            // With two, Statue can special summon itself afterwards.
            if (tankerFirst ? Enemy.GetMonsterCount() != 1 || Enemy.GetSpellCount() != 0 || boostUsed
                : Enemy.GetMonsterCount() < 2 || Enemy.GetSpellCount() > 1) return false;
            if (!LiveBattle() || !_normalUsed || statueSpecial || statueUsed || tankerUsed || !Live(CardId.Tanker)
                || !Bot.HasInExtra(CardId.Giant) || !Bot.HasInSpellZone(CardId.Fortress, true, true)
                || Enemy.SpellZone.Any(c => c != null && c.IsFaceup()) || !TownCanRevive()
                || DefaultCheckWhetherCardIdIsNegated(CardId.Statue) || DefaultCheckWhetherCardIdIsNegated(CardId.Tanker)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Fusion) || DefaultCheckWhetherCardIdIsNegated(CardId.Dark)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Fortress) || DefaultCheckWhetherCardIdIsNegated(CardId.Giant)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                || Enemy.GetMonsters().Any(c => !c.IsFaceup() || !CanClear(c, true))) return false;
            return StatueDamageCloses(GiantDamage(Attack(CardId.Giant), 0), Enemy.LifePoints, boostUsed);
        }

        private bool CatapultBeforeSchedule()
        {
            // Ballista removes one defender's stats, but its body also stops
            // Statue from joining Giant against two monsters.
            if (Enemy.GetMonsterCount() != 2 || urgentUsed || gearOnly || darkUsed
                || Hand(CardId.Fusion) || Hand(CardId.Statue) || Bot.Hand.Count < 2
                || !Searchable(CardId.Statue) || !Bot.HasInDeck(CardId.Tanker)
                || Gears.Where(id => id != CardId.Tanker).Sum(id => Bot.GetCardCountInDeck(id)) < 5) return false;
            int zero = Enemy.GetFaceupMonsters().Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .Select(c => c.GetDefensePower()).DefaultIfEmpty().Max();
            return GiantDamage(Attack(CardId.Giant), Attack(CardId.Ballista)) + zero < Enemy.LifePoints;
        }

        private bool CatapultCanFuse()
        {
            return Bot.GetMonsterCount() == 0 && !Field(CardId.Town) && Bot.DeckTrackingActive
                && Bot.HasInDeck(CardId.Dark) && !Hand(CardId.Dark)
                && Gears.Where(id => id != CardId.Tanker).Sum(id => Bot.GetCardCountInDeck(id)) >= 4
                && (Hand(CardId.Fusion) || !darkUsed && Searchable(CardId.Fusion));
        }

        private bool CatapultForTanker()
        {
            // Tanker summons the held Statue. After Fusion, destroying Fortress
            // both boosts Tanker and lets Fortress revive the spent Dark.
            return Hand(CardId.Statue) && CatapultCanFuse() && !Hand(CardId.Town) && !Grave(CardId.Dark)
                && Bot.HasInDeck(CardId.Tanker) && (!Hand(CardId.Fusion) || !Hand(CardId.Golem) && !Grave(CardId.Golem))
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone) && StatueCanFinish(true);
        }

        private bool CatapultForStatue()
        {
            MainPhase menu = Duel.MainPhase;
            return !disconnected.IsCancellationRequested && CurrentTiming == -1 && Duel.CurrentChain.Count == 0
                && !AI.SelectingEffectYn && menu != null && menu.ActivableCards.Contains(Card)
                && !catapultUsed && Ready() && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                && Field(CardId.Advance) && CatapultCanFuse()
                && (menu.SpecialSummonableCards.Any(c => c.Id == CardId.Statue && c.Location == CardLocation.Hand)
                    ? StatueCanFinish() || CatapultForTanker()
                    : menu.ActivableCards.Any(c => c.Id == CardId.Urgent && c.Location == CardLocation.Hand
                        && !DefaultCheckWhetherCardIsNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c))
                        && StatueCanFinish() && CatapultBeforeSchedule());
        }

        private bool CatapultEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Field(CardId.Town) && !Field(CardId.Dark) && (LiveBattle() || !Field(CardId.Giant));
            if (Card.Location == CardLocation.Hand && CatapultForStatue())
            {
                finishingSource = Card;
                return true;
            }
            return OfferSpell(Field(CardId.Town) || Field(CardId.Advance) || Field(CardId.Fortress));
        }

        private bool AdvanceEffect()
        {
            if (Card.Location == CardLocation.Hand || !Card.IsFaceup() || ActivateDescription != Util.GetStringId(CardId.Advance, 0))
                return OfferSpell(!Field(CardId.Advance) && DefaultCheckWhetherBotCanSearch());
            if (Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Statue && c.IsDisabled()) && DefaultCheckWhetherBotCanDraw())
            {
                if (!_normalUsed && Hand(CardId.Dark)) return true;
                // Release the disabled body for Advance. Only a later idle
                // offer can confirm that Catapult is legal on the empty field.
                if (Bot.GetMonsterCount() == 1 && Ready() && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                    && !catapultUsed && Hand(CardId.Catapult) && !DefaultCheckWhetherCardIdIsNegated(CardId.Catapult)
                    && Bot.HasInDeck(CardId.Dark) && (Hand(CardId.Fusion) || !darkUsed
                        && !DefaultCheckWhetherCardIdIsNegated(CardId.Dark) && Searchable(CardId.Fusion))) return true;
            }
            // The Wyvern line clears our only body so Catapult becomes legal.
            return Bot.GetMonsterCount() == 1 && (Field(CardId.Wyvern) || Field(CardId.Box) || Field(CardId.Tanker))
                && (Hand(CardId.Catapult) || Hand(CardId.Dark) || Hand(CardId.Golem)) && DefaultCheckWhetherBotCanDraw();
        }

        private bool TownTarget()
        {
            return (Hand(CardId.Town) || Field(CardId.Town) || Searchable(CardId.Town))
                && Enemy.GetFaceupMonsters().Any(c => (c.Attack > 0 || c.Defense > 0)
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        private bool SpentDark()
        {
            return Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Dark && c.IsDisabled());
        }

        private bool TownCanTrigger()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Town)
                && (!Field(CardId.Town) || Bot.HasInSpellZone(CardId.Town, true, true));
        }

        private bool TownCanRevive()
        {
            return !Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true);
        }

        private bool ScheduleBallista()
        {
            if (!TownTarget() || !TownCanTrigger()) return false;
            var spent = Bot.GetFaceupMonsters().Where(c => c.IsDisabled() && c.HasRace(CardRace.Machine)
                && c.HasAttribute(CardAttribute.Earth)).ToList();
            var low = spent.Where(c => c.IsCode(CardId.Statue, CardId.Wyvern, CardId.Tanker, CardId.Box, CardId.Hound))
                .OrderByDescending(c => c.Id == CardId.Statue).FirstOrDefault();
            var high = spent.FirstOrDefault(c => c.IsCode(CardId.Babel, CardId.Dark));
            if (low == null || high == null) return false;
            // Knight can recover Statue, but Statue only recruits from hand or
            // Deck. Geartown can also revive the Dark just used for Ballista.
            if (Live(CardId.Dark))
            {
                if (low.Id == CardId.Statue && Grave(CardId.Exceptional) && !LiveBattle()) return false;
            }
            else if (!TownCanRevive() || !Grave(CardId.Dark)
                && (high.Id != CardId.Dark || DefaultCheckWhetherBotWillBeBanished(high))) return false;
            AI.SelectMaterials(new[] { low, high });
            return true;
        }

        private bool BabelPartner()
        {
            return Hand(CardId.Dark) || Hand(CardId.Statue) && Live(CardId.Dark)
                || Bot.HasInExtra(CardId.Ballista) && (TownTarget() || Searchable(CardId.Box) && Bot.HasInDeck(CardId.Statue))
                    && (Hand(CardId.Wyvern) || Hand(CardId.Box) || Hand(CardId.Hound) || Hand(CardId.Tanker));
        }

        private bool BabelSummon()
        {
            // Babeldecker uses the Normal Summon. A lone 500 ATK body cannot extend.
            return Bot.GetMonsterCount() == 0 && !Hand(CardId.Wyvern) && BabelPartner();
        }

        private bool RecoverStatue()
        {
            ClientCard spent = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Statue) && c.IsDisabled());
            if (spent == null || !Field(CardId.Babel) && !SpentDark() || gearOnly) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private bool BallistaSummon()
        {
            List<ClientCard> spent = Bot.GetFaceupMonsters()
                .Where(c => c.IsCode(CardId.Box, CardId.Wyvern, CardId.Tanker, CardId.Statue, CardId.Hound, CardId.Babel))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (spent.Count < 2 || DefaultCanDealMoreDamageSeparately(spent)) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private bool StatueRevival()
        {
            // After Fusion, Statue can recruit Tanker for two follow-up
            // attackers. Recheck the opposing monster after paying the tribute.
            return LiveBattle() && Bot.GetFaceupMonsters().Any(ActiveGiant) && Enemy.GetMonsterCount() > 0
                && Grave(CardId.Dark) && TownCanRevive() && !tankerUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Tanker);
        }

        private bool TankerAfterGiant()
        {
            // The Giant is already on board. Convert the remaining normal
            // summon into two direct attackers before considering another Fusion.
            if (!LiveBattle() || _normalUsed || tankerUsed || !Ready() || Card.Location != CardLocation.Hand
                || !Duel.MainPhase.SummonableCards.Contains(Card) || !Grave(CardId.Dark)
                || Bot.GetMonsterCount() != 1 || Enemy.GetMonsterCount() != 1 || Enemy.GetSpellCount() != 0
                || Bot.MonsterZone.Take(5).Count(c => c == null) < 2) return false;
            ClientCard giant = Bot.GetFaceupMonsters().FirstOrDefault(ActiveGiant);
            ClientCard target = Enemy.GetFaceupMonsters().FirstOrDefault();
            if (giant == null || !CanClear(target, true) || target.GetDefensePower() < 0
                || giant.Attack <= target.GetDefensePower()) return false;
            int first = giant.Attack - target.GetDefensePower();
            return first < Enemy.LifePoints && first + Attack(CardId.Tanker) + Attack(CardId.Dark) >= Enemy.LifePoints;
        }

        private bool TankerFinish()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.Turn == 1
                || !Bot.HasInExtra(CardId.Giant) || !Live(CardId.Tanker) || Enemy.GetSpellCount() != 0) return false;
            return GiantDamage(Attack(CardId.Giant), Attack(CardId.Tanker) + Attack(CardId.Dark)) >= Enemy.LifePoints;
        }

        private IList<ClientCard> GolemSearch(IList<ClientCard> cards, int min, int max)
        {
            // Reserve a discard, Statue and Tanker as well as three Deck
            // materials. A second body would block Statue against two monsters.
            if (max >= 2 && Bot.Hand.Count > 0 && !Hand(CardId.Fusion) && !Hand(CardId.Statue)
                && Bot.GetMonsterCount() == 1 && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Dark
                    && c.CurrentCode == CardId.Golem && !c.IsDisabled())
                && Bot.DeckTrackingActive && Bot.HasInDeck(CardId.Tanker)
                && Gears.Where(id => id != CardId.Tanker).Sum(id => Bot.GetCardCountInDeck(id)) >= 4
                && !DefaultCheckAllAvailableSpellColumnNegated() && StatueCanFinish())
            {
                var pair = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck
                    && c.IsCode(CardId.Fusion, CardId.Statue)).GroupBy(c => c.Id).Select(g => g.First()).ToList();
                if (pair.Count == 2) return pair;
            }
            // A normal-summoned Tanker needs an opposing monster to revive Dark.
            // Preserve Fortress behind Ballista. With Knight, check for lethal first.
            bool revive = !_normalUsed && Enemy.GetMonsterCount() > 0 && !Field(CardId.Ballista)
                && (!Field(CardId.Knight) || TankerFinish());
            bool protectDirectly = Grave(CardId.Dark) && !Grave(CardId.Exceptional);
            int second = revive ? CardId.Tanker : Field(CardId.Knight) && !protectDirectly ? CardId.Advance : CardId.Fortress;
            // A searched Fortress cannot protect Box until we activate it.
            // Avoid inviting a monster response before securing the Fusion.
            bool safeBox = Field(CardId.Fortress) || !Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Effect) && !c.IsDisabled());
            int follow = safeBox && Hand(CardId.Fusion) && !Hand(CardId.Box)
                && (Bot.HasInDeck(CardId.Statue) || Bot.HasInDeck(CardId.Babel)) ? CardId.Box : CardId.Advance;
            int[] priorities = { CardId.Fusion, second, CardId.Fortress, follow, CardId.Advance,
                CardId.Tanker, CardId.Town, CardId.Wyvern, CardId.Box };
            List<ClientCard> result = cards.Where(c => c.Controller == 0 && priorities.Contains(c.Id))
                .OrderBy(c => Hand(c.Id) || Field(c.Id)).ThenBy(c => Array.IndexOf(priorities, c.Id))
                .GroupBy(c => c.Id).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
            return result.Count >= min && result.Count > 0 ? result : null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Exceptional && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Urgent);
            if (source == CardId.Exceptional && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Babel);
            if (source == CardId.Exceptional && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, CardId.Advance, CardId.Knight, CardId.Town);
            if (source == CardId.Advance && hint == HintMsg.Release)
                return Prefer(cards, min, max, CardId.Statue, CardId.Wyvern, CardId.Box, CardId.Tanker);
            if (source == CardId.Dark && hint == HintMsg.AddToHand)
                return GolemSearch(cards, min, max);
            if (source == CardId.Dark && hint == HintMsg.Discard)
            {
                bool keepStatue = Field(CardId.Dark) && Hand(CardId.Fusion)
                    && Bot.Hand.Count(c => c.Id == CardId.Statue) == 1 && StatueCanFinish();
                List<ClientCard> spare = cards.Where(c => c.Controller == 0).OrderBy(c => c.IsCode(CardId.Fusion))
                    .ThenBy(c => keepStatue && c.Id == CardId.Statue)
                    .ThenBy(c => c.IsCode(CardId.Advance, CardId.Fortress, CardId.Tanker, CardId.Box))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return spare.Count == min ? spare : null;
            }
            if (source == CardId.Advance && hint == HintMsg.AddToHand)
            {
                if (expected != null && expected.Offer.Id == source && expected.Target != 0)
                {
                    var pick = Prefer(cards, min, max, expected.Target);
                    if (pick != null) return pick;
                }
                bool golem = Field(CardId.Dark) || Field(CardId.Golem);
                if (golem && !Hand(CardId.Fusion))
                    return Prefer(cards, min, max, CardId.Fusion, CardId.Fortress, CardId.Catapult);
                return Prefer(cards, min, max, golem || Hand(CardId.Catapult) ? CardId.Fortress : CardId.Catapult,
                    CardId.Fusion, CardId.Catapult);
            }
            if (source == CardId.Wyvern && Field(CardId.Dark) && Hand(CardId.Fusion))
                return Prefer(cards, min, max, !Field(CardId.Fortress) && !Hand(CardId.Fortress) ? CardId.Fortress
                    : !Hand(CardId.Box) ? CardId.Box : CardId.Tanker, CardId.Box, CardId.Tanker, CardId.Statue);
            if (source == CardId.Wyvern || source == CardId.Gigant || source == CardId.Box)
                return Prefer(cards, min, max, Field(CardId.Dark) && !Hand(CardId.Fusion) ? CardId.Fusion
                    : !advanceUsed && !Hand(CardId.Advance) && !Field(CardId.Advance) ? CardId.Advance : CardId.Statue,
                    CardId.Statue, CardId.Tanker, CardId.Box, CardId.Babel);
            if (source == CardId.Ballista && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Field(CardId.Town) || Hand(CardId.Town)
                    || !TownTarget() && Bot.HasInDeck(CardId.Statue) ? CardId.Box : CardId.Town,
                    CardId.Tanker, CardId.Wyvern, CardId.Box);
            if (source == CardId.Ballista && cards.Any(c => c.Controller == 1))
            {
                if (ballistaTarget != null && cards.Contains(ballistaTarget) && min <= 1 && max >= 1)
                    return new List<ClientCard> { ballistaTarget };
                return Threat(cards, min, max);
            }
            if ((source == CardId.Catapult || source == CardId.Tanker || source == CardId.Ballista) && hint != HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Town, CardId.Advance, CardId.Fortress);
            if (source == CardId.Babel)
                return Prefer(cards, min, max, CardId.Dark, CardId.Statue, CardId.Wyvern, CardId.Tanker, CardId.Hound, CardId.Box);
            if (source == CardId.Urgent && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Babel);
            if (source == CardId.Knight && hint != HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Babel, CardId.Dark, CardId.Statue);
            if (source == CardId.Urgent || source == CardId.Knight)
                return Prefer(cards, min, max, CardId.Statue, CardId.Babel, CardId.Dark, CardId.Wyvern, CardId.Golem);
            if (source == CardId.Town && Field(CardId.Dark))
                return Prefer(cards, min, max, !wyvernUsed && DefaultCheckWhetherBotCanSearch()
                    ? CardId.Wyvern : CardId.Tanker, CardId.Wyvern, CardId.Dark);
            if (source == CardId.Town && hint == HintMsg.SpSummon && min == 1 && max == 1 && TownCanRevive())
            {
                var dark = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Grave && c.Id == CardId.Dark);
                if (dark != null) return new List<ClientCard> { dark };
            }
            // Wyvern and Tanker together cannot clear the field for Catapult
            // with one Advance tribute. Statue trades its own zone for Dark.
            if (source == CardId.Tanker && hint == HintMsg.SpSummon && min == 1 && max == 1
                && !statueUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Statue)
                && !Bot.GetFaceupMonsters().Any(c => c.CurrentCode == CardId.Golem)
                && Bot.MonsterZone.Take(5).Any(c => c == null) && Bot.HasInDeck(CardId.Dark)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Dark) && !DefaultCheckAllAvailableSpellColumnNegated()
                && (Hand(CardId.Fusion) || !darkUsed && Searchable(CardId.Fusion)))
            {
                // With a second free zone Tanker can destroy Geartown for Dark,
                // preserving Wyvern's search and both bodies for Ballista.
                bool town = !boostUsed && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                    && Bot.HasInMonstersZone(CardId.Tanker, notDisabled: true, faceUp: true)
                    && !DefaultCheckWhetherCardIdIsNegated(CardId.Tanker) && Field(CardId.Town) && TownCanTrigger();
                return Prefer(cards, min, max, TankerTargets(!town, Hand(CardId.Fusion)));
            }
            if ((source == CardId.Statue || source == CardId.Catapult) && hint == HintMsg.SpSummon
                && (Hand(CardId.Dark) && !tankerUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Tanker)
                    || source == CardId.Statue && StatueRevival() || source == CardId.Catapult && CatapultForTanker())
                && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2)
                return Prefer(cards, min, max, CardId.Tanker, CardId.Dark);
            if (source == CardId.Statue || source == CardId.Catapult || source == CardId.Tanker || source == CardId.Town
                || source == CardId.Fortress || source == CardId.Howitzer)
                return Prefer(cards, min, max, CardId.Dark, CardId.Golem, CardId.Wyvern, CardId.Tanker);
            if (source == CardId.Hound || source == CardId.Fusion || source == CardId.Megaton)
            {
                if (hint == HintMsg.SpSummon)
                {
                    fusionTarget = ChooseFusion(cards);
                    var selected = Prefer(cards, min, max, fusionTarget, CardId.Giant, CardId.Ultimate, CardId.Megaton, CardId.Howitzer);
                    ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                    if (selected != null && selected.Count == 1 && selected[0].Id == CardId.Giant
                        && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Fusion))
                    {
                        giantFusion = link;
                        giantGolem = null;
                    }
                    if (selected != null && selected.Count == 1 && selected[0].Id == CardId.Megaton
                        && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Fusion))
                        payment = new MegatonPayment { Link = link };
                    return selected;
                }
                // Fusion needs an on-field Golem to unlock deck materials. Leave the
                // Tanker in hand for the follow-up summon after the Fusion resolves.
                if (hint == HintMsg.FusionMaterial)
                {
                    // A single field Golem unlocks Deck materials for the entire
                    // group, including when the server asks for one card at a time.
                    bool giant = giantFusion != null && giantFusion == Duel.GetCurrentSolvingChainInfo();
                    ClientCard first = null;
                    if (giant && (giantGolem == null || cards.Contains(giantGolem)))
                        first = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                            && c.CurrentCode == CardId.Golem).OrderByDescending(c => c.Id == CardId.Dark).FirstOrDefault();
                    List<ClientCard> materials = cards.Where(c => c.Controller == 0).Distinct()
                        .OrderByDescending(c => giant ? c == first : c.Location == CardLocation.MonsterZone && c.CurrentCode == CardId.Golem)
                        .ThenByDescending(c => fusionTarget == CardId.Megaton && c.Id == CardId.Golem)
                        .ThenByDescending(c => c.Location == CardLocation.Deck)
                        .ThenBy(c => source == CardId.Hound && ActiveGiant(c))
                        .ThenBy(c => c.IsCode(CardId.Tanker, CardId.Dark))
                        .ThenByDescending(c => c.IsCode(CardId.Box))
                        .ThenByDescending(c => c.IsCode(CardId.Statue, CardId.Wyvern))
                        // Spread the Deck cost across the available starters.
                        .ThenByDescending(c => cards.Count(other => other.Id == c.Id))
                        .ThenByDescending(c => Grave(c.Id))
                        .ThenBy(c => c.Attack).Take(Math.Max(1, min)).ToList();
                    if (materials.Count < min || materials.Count > max) return null;
                    if (first != null && materials.Contains(first)) giantGolem = first;
                    if (payment != null && payment.Link == Duel.GetCurrentSolvingChainInfo() && payment.Dark == null)
                        payment.Dark = materials.FirstOrDefault(c => c.Location == CardLocation.MonsterZone
                            && c.Id == CardId.Dark && c.CurrentCode == CardId.Golem && !c.IsDisabled());
                    return materials;
                }
            }
            return null;
        }
    }
}
