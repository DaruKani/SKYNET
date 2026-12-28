using System;
using System.Diagnostics;
using System.Threading;
using YGOSharp.OCGWrapper;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("ClownCrew", "AI_ClownCrew")]
    public class ClownCrewExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Cappello = 19491080; // Clown Crew Cappello
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Flair = 42759961; // Clown Crew Flair
            public const int Bianco = 82159583; // Clown Crew Biancaviso
            public const int Poissonniere = 46485778; // Poissonniere de Nouvelles
            public const int MaxxC = 23434538; // Maxx "C"
            public const int GhostBelleHauntedMansion = 73642296; // Ghost Belle & Haunted Mansion

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Rehearsal = 20448151; // Clown Crew Rehearsal
            public const int Malabarisme = 83232904; // Clown Crew Malabarisme
            public const int Matinee = 57847269; // Clown Crew Matinee Operatics
            public const int Cuisine = 14283055; // Concours de Cuisine (Culinary Confrontation)
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Soiree = 70058649; // Clown Crew Soiree Operations
            public const int Finale = 84031736; // Clown Crew Finale
            public const int NewFace = 6547248; // Clown Crew New Face
            public const int SolemnJudgment = 41420027; // Solemn Judgment

            // Extra Deck
            public const int Fiends = 91237821; // Clown Crew Fiends
            public const int Meteor = 93172951; // Clown Crew Meteor
            public const int Diabolo = 31533473; // Clown Crew Diabolo
            public const int Dristy = 30109445; // Clown Crew Dristy
            public const int Kuriboh = 41999284; // Linkuriboh
            public const int Couverture = 26435595; // Patissciel Couverture
        }

        private int _deckEffectsLockedThrough = -1;

        public ClownCrewExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error =>
                {
                    _lifetime.Cancel();
                    Drop(false);
                };
            AddExecutor(ExecutorType.Activate, PlanOffer);
            AddExecutor(ExecutorType.Summon, PlanOffer);
            AddExecutor(ExecutorType.SpSummon, PlanOffer);
            int start = Executors.Count;
            AddExecutor(ExecutorType.Activate, CardId.Bianco, () => Ready()
                && (ActivateDescription != Util.GetStringId(CardId.Bianco, 2)
                    || !TributePending() && (Hand(CardId.Bianco) || Hand(CardId.Cappello))
                        && (!LastBianco() || Bot.HasInSpellZone(CardId.Soiree) || Bot.HasInSpellZone(CardId.Malabarisme))));
            AddExecutor(ExecutorType.Activate, CardId.Meteor, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Diabolo, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Fiends, FiendsEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dristy, () => Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, CardId.Poissonniere, PoissonniereEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cuisine, CuisineEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cappello, () => Card.Location != CardLocation.Hand
                || ((!_used.Contains(CardId.Cappello) || Bot.GetSpellCountWithoutField() < 4)
                    && !Bot.HasInSpellZone(CardId.Cappello)
                    && !PreparingRitual() && !EstablishedBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Finale, FinaleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Flair, () => Card.Location == CardLocation.Hand
                ? Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanSearch()
                : Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, CardId.Rehearsal, RehearsalEffect);
            AddExecutor(ExecutorType.Activate, CardId.Matinee, MatineeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Malabarisme, MalabarismeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Soiree, SoireeEffect);
            AddExecutor(ExecutorType.Activate, CardId.NewFace, NewFaceEffect);
            AddExecutor(ExecutorType.Summon, CardId.Bianco);
            AddExecutor(ExecutorType.Summon, CardId.Cappello, () => Bot.GetMonsterCount() > 0 && !Hand(CardId.Bianco));
            AddExecutor(ExecutorType.Summon, CardId.Poissonniere, () => Searchable(CardId.Flair)
                && !Hand(CardId.Flair) && !Hand(CardId.Cappello) && !Field(CardId.Bianco));
            AddExecutor(ExecutorType.SpSummon, CardId.Kuriboh, LinkKuriboh);
            AddExecutor(ExecutorType.Activate, CardId.Kuriboh, LinkuribohDefense);
            AddExecutor(ExecutorType.SpellSet, CardId.Malabarisme, () => Field(CardId.Bianco)
                && !Bot.HasInSpellZone(CardId.Malabarisme) && DefaultSpellSet());
            LimitFallbacks(start);
            FinishRoutes();
        }

        #region Clown Crew planning

        // A release may recover a trap after Biancaviso is already on the
        // field. Keep that separate from the resources needed to get there.
        private static readonly int[] MainPool =
        {
            CardId.Cappello, CardId.Flair, CardId.Bianco, CardId.Poissonniere, CardId.Rehearsal,
            CardId.Malabarisme, CardId.Matinee, CardId.Cuisine, CardId.Finale, CardId.Soiree, CardId.NewFace,
            CardId.AshBlossomJoyousSpring, CardId.MaxxC, CardId.EffectVeiler, CardId.GhostBelleHauntedMansion,
            CardId.CalledByTheGrave, CardId.InfiniteImpermanence, CardId.SolemnJudgment,
            CardId.HarpiesFeatherDuster, CardId.Raigeki
        };
        private static readonly int[] ExtraPool =
        {
            CardId.Fiends, CardId.Diabolo, CardId.Meteor, CardId.Dristy, CardId.Kuriboh, CardId.Couverture
        };
        private static readonly int[] Engine =
        {
            CardId.Cappello, CardId.Flair, CardId.Bianco, CardId.Poissonniere, CardId.Rehearsal,
            CardId.Malabarisme, CardId.Matinee, CardId.Cuisine, CardId.Finale, CardId.Soiree, CardId.NewFace
        };
        private static readonly int[] Recruits =
        {
            CardId.Meteor, CardId.Fiends, CardId.Diabolo, CardId.Flair, CardId.Dristy, CardId.Cappello
        };
        private static readonly SemaphoreSlim PlannerSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<int> _used = new HashSet<int>();
        private readonly HashSet<ClientCard> _paid = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _tributeSummons = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _newMalabarisme = new HashSet<ClientCard>();
        private bool _normal, _culinary;
        private int _types, _searchCount, _depth, _alternatives, _divergences;
        private MainPhase _packet;
        private Choice _choice;
        private Step _committed;
        private Position _expected;

        private static int ReleaseKind(int id)
        {
            if (id == CardId.Meteor) return 1;
            if (id == CardId.Fiends) return 2;
            if (id == CardId.Diabolo) return 4;
            if (id == CardId.Flair) return 8;
            if (id == CardId.Cappello || id == CardId.Poissonniere) return 16;
            if (id == CardId.Kuriboh || id == CardId.Dristy) return 32;
            return id == CardId.Couverture ? 20 : 0;
        }

        private static int ReleaseTypeCount(int mask)
        {
            int total = 0;
            for (; mask > 0; mask &= mask - 1) ++total;
            return total;
        }

        private struct Unit
        {
            public int Id, Zone, Level, Attack;
            public bool Live, FaceUp, Attacking, Tribute;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, FaceUpExtra, Set;
            public List<Unit> Field;
            public Dictionary<int, Unit> Printed;
            public HashSet<int> Used, Negated;
            public bool Normal, Culinary, Locked, Search, Draw, Burial, GraveLock, NoBanish;
            public bool Matinee, NoSpecial, SkillDrain, Battle, Maxx, Fuwalos, OldMalabarisme;
            public CardLocation BounceLocation;
            public int BounceZone;
            public int Types, FreeSpell, FreeScale, FreeExtra, EnemyMonsters, EnemySpace, EnemyLife;
            public int AttackerCount, DefenseCount, MinAtk, MinDef, Threats, Draws, Answered, Tax, Expense;
            public bool Have(int id) { return Field.Any(c => c.Id == id && c.FaceUp); }
            public bool Has(int id) { return Hand.Contains(id) || Set.Contains(id); }
            public bool Fresh(int key) { return !Used.Contains(key) && !Negated.Contains(key); }
            public bool Banish(int id) { return !NoBanish && !GraveLock && Grave.Contains(id) && Fresh(id + 1); }
            public bool AccessMatinee { get { return Matinee || Has(CardId.Matinee); } }
            public bool Open { get { return Field.Count(c => c.Zone < 5) < 5; } }
            public bool Pressure { get { return Maxx || Fuwalos; } }
            public int Colors { get { return ReleaseTypeCount(Types); } }

            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.FaceUpExtra = new List<int>(FaceUpExtra);
                copy.Set = new List<int>(Set);
                copy.Field = new List<Unit>(Field);
                copy.Used = new HashSet<int>(Used);
                return copy;
            }

            private static bool Same(List<int> first, List<int> second)
            {
                return first.Count == second.Count && first.OrderBy(x => x).SequenceEqual(second.OrderBy(x => x));
            }

            public bool Match(Position other)
            {
                return Matinee == other.Matinee && Search == other.Search && Draw == other.Draw
                    && Locked == other.Locked && Culinary == other.Culinary && FreeSpell == other.FreeSpell
                    && EnemyMonsters == other.EnemyMonsters && Pressure == other.Pressure && Types == other.Types
                    && Same(Hand, other.Hand) && Same(Grave, other.Grave) && Same(Set, other.Set)
                    && Same(Deck, other.Deck) && Same(Extra, other.Extra) && Same(FaceUpExtra, other.FaceUpExtra)
                    && Field.Count == other.Field.Count && Field.All(c => other.Field.Any(a => c.Id == a.Id
                        && c.Level == a.Level && c.FaceUp == a.FaceUp && c.Tribute == a.Tribute));
            }
        }


        private sealed class Intent
        {
            public int Source, Target, Hint;
            public CardLocation Location;
        }

        private sealed class Step
        {
            public readonly ExecutorType Kind;
            public readonly int Id, Description;
            public readonly CardLocation From;
            public int Target, Second, Payment, Partner, Zone = -1, OtherZone = -1, Usage;
            public CardLocation PaymentLocation, TargetLocation;
            public bool Refill;
            public int TargetZone;
            public int[] Materials = new int[0];
            public readonly List<Intent> Prompts = new List<Intent>();
            public Step(ExecutorType kind, int id, CardLocation from, int desc = -1)
            {
                Kind = kind;
                Id = id;
                From = from;
                Description = desc;
            }
            public void Pick(int source, int hint, int id, CardLocation location)
            {
                Prompts.Add(new Intent { Source = source, Target = id, Hint = hint, Location = location });
            }
        }

        private sealed class Choice
        {
            public Step First;
            public Position After;
            public Offer Match;
            public int Score, Depth, Alternatives;
        }


        private Position Observe()
        {
            if (!Bot.DeckTrackingActive || Bot.Hand.Count > 60 || Bot.Hand.Any(c => c == null || !MainPool.Contains(c.Id))
                || Bot.ExtraDeck.Any(c => c == null || !ExtraPool.Contains(c.Id)
                    && c.Id != CardId.Cappello && c.Id != CardId.Poissonniere))
                return null;
            var s = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Deck = new List<int>(), Field = new List<Unit>(), Printed = new Dictionary<int, Unit>(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Where(c => ExtraPool.Contains(c.Id)).Select(c => c.Id).ToList(),
                FaceUpExtra = Bot.ExtraDeck.Where(c => !ExtraPool.Contains(c.Id)).Select(c => c.Id).ToList(),
                Set = Bot.SpellZone.Where(c => c != null && !(c.Id == CardId.Matinee && c.IsFaceup()))
                    .Select(c => c.Id).ToList(),
                FreeSpell = Bot.SpellZone.Take(5).Count(c => c == null),
                FreeScale = (Util.GetPZone(0, 0) == null ? 1 : 0) + (Util.GetPZone(0, 1) == null ? 1 : 0),
                FreeExtra = Util.GetBotAvailZonesFromExtraDeck(CardType.Link),
                Search = DefaultCheckWhetherBotCanSearch(), Draw = DefaultCheckWhetherBotCanDraw(),
                Burial = !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck),
                OldMalabarisme = Bot.Graveyard.Any(c => c.Id == CardId.Malabarisme && !_newMalabarisme.Contains(c)),
                Matinee = Bot.HasInSpellZone(CardId.Matinee, faceUp: true), Battle = Duel.MainPhase.CanBattlePhase,
                Normal = _normal, Culinary = _culinary, Locked = Duel.Turn <= _deckEffectsLockedThrough, Types = _types,
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                GraveLock = Enemy.HasInSpellZone(47355498, true, true),
                SkillDrain = Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                NoBanish = Enemy.HasInSpellZone(30459350, true, true),
                NoSpecial = Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && c.IsCode(42009836, 59509952, 47084486)),
                EnemyMonsters = Enemy.GetMonsterCount(), EnemyLife = Enemy.LifePoints,
                EnemySpace = Enemy.MonsterZone.Take(5).Count(c => c == null),
                MinAtk = int.MaxValue, MinDef = int.MaxValue,
                Used = new HashSet<int>(_used), Negated = new HashSet<int>()
            };
            if (s.OldMalabarisme && !HasWinningAttack())
            {
                ClientCard target = BounceTargets(Enemy.GetMonsters().Concat(Enemy.GetSpells())).FirstOrDefault();
                if (target != null)
                {
                    s.BounceLocation = target.Location;
                    s.BounceZone = target.Sequence;
                }
            }
            foreach (int id in MainPool.Concat(ExtraPool))
            {
                NamedCard data = NamedCard.Get(id);
                if (data == null)
                    return null;
                if (MainPool.Contains(id))
                {
                    int count = Bot.GetCardCountInDeck(id);
                    if (count < 0 || count > 3)
                        return null;
                    s.Deck.AddRange(Enumerable.Repeat(id, count));
                }
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    s.Negated.Add(id);
                s.Printed[id] = new Unit
                {
                    Id = id, Level = data.HasType(CardType.Xyz | CardType.Link) ? 0 : data.Level,
                    Attack = data.Attack, FaceUp = true, Attacking = true
                };
            }
            if (Bot.Deck.Count != 0 && s.Deck.Count != Bot.Deck.Count || s.Printed[CardId.Flair].Level != 1)
                return null;
            foreach (ClientCard c in Bot.GetMonsters())
                s.Field.Add(new Unit
                {
                    Id = c.Id, Zone = c.Sequence, Level = c.HasType(CardType.Xyz | CardType.Link) ? 0 : c.Level,
                    Attack = c.GetAttackPower(), Attacking = c.IsAttack(), FaceUp = c.IsFaceup(),
                    Live = c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c), Tribute = _tributeSummons.Contains(c)
                });
            foreach (ClientCard c in Enemy.GetFaceupMonsters())
            {
                if (!c.IsDisabled() && c.HasType(CardType.Effect) && c.Id != CardId.Couverture)
                    ++s.Threats;
                if (c.IsMonsterDangerous() || c.IsMonsterInvincible())
                    continue;
                if (c.IsAttack())
                {
                    ++s.AttackerCount;
                    s.MinAtk = Math.Min(s.MinAtk, Math.Max(0, c.GetAttackPower()));
                }
                else
                {
                    ++s.DefenseCount;
                    s.MinDef = Math.Min(s.MinDef, Math.Max(0, c.GetDefensePower()));
                }
            }
            return s;
        }

        private static Step Act(int id, CardLocation from, int offset)
        {
            return new Step(ExecutorType.Activate, id, from, offset < 0 ? 0 : id * 16 + offset)
            {
                Usage = offset < 0 ? 0 : id + offset
            };
        }

        private static bool Recruitable(Position s, int id)
        {
            return ExtraPool.Contains(id) ? s.Extra.Contains(id) && (id != CardId.Dristy || s.FreeExtra != 0)
                : s.Deck.Contains(id);
        }

        private static IEnumerable<Step> Plays(Position s)
        {
            if (s.Hand.Contains(CardId.Bianco) && !s.Normal)
            {
                foreach (Unit first in s.Field.Where(c => c.Zone >= 0))
                {
                    if (ReleaseKind(first.Id) != 0)
                        yield return new Step(ExecutorType.Summon, CardId.Bianco, CardLocation.Hand)
                        {
                            Payment = first.Id, Zone = first.Zone
                        };
                    foreach (Unit second in s.Field.Where(c => c.Zone > first.Zone))
                        yield return new Step(ExecutorType.Summon, CardId.Bianco, CardLocation.Hand)
                        {
                            Payment = first.Id, Partner = second.Id, Zone = first.Zone, OtherZone = second.Zone
                        };
                }
            }
            if (!s.Normal && s.Open && s.Hand.Contains(CardId.Poissonniere))
                yield return new Step(ExecutorType.Summon, CardId.Poissonniere, CardLocation.Hand);
            if (!s.NoSpecial && !s.Have(CardId.Kuriboh) && s.Extra.Contains(CardId.Kuriboh))
            {
                foreach (Unit c in s.Field.Where(c => c.Level == 1 && c.FaceUp
                    && (c.Id == CardId.Poissonniere || !s.Culinary && c.Id == CardId.Flair)))
                {
                    // A locked Linkuriboh is worth making here when a live
                    // release converts the Link into a new type for Matinee.
                    if (c.Id == CardId.Flair && s.Locked
                        && !(s.Hand.Contains(CardId.Bianco) && !s.Normal)
                        && !(s.Has(CardId.Rehearsal) && s.Fresh(CardId.Rehearsal) && s.Search)
                        && !(s.Banish(CardId.Finale) && s.Search))
                        continue;
                    if (c.Id == CardId.Flair && s.Have(CardId.Bianco) && s.AccessMatinee && !s.Battle)
                        continue;
                    // After Matinee has already supplied the Ritual body,
                    // two other profitable releases leave it live next turn.
                    if (c.Id == CardId.Flair && s.Have(CardId.Diabolo) && s.Have(CardId.Meteor)
                        && !s.Hand.Contains(CardId.Flair) && s.Have(CardId.Flair))
                        continue;
                    if (s.FreeExtra != 0 || c.Zone >= 5)
                        yield return new Step(ExecutorType.SpSummon, CardId.Kuriboh, CardLocation.Extra)
                        {
                            Payment = c.Id, Zone = c.Zone, Materials = new[] { c.Zone }
                        };
                }
            }
            bool established = s.Have(CardId.Bianco) && s.AccessMatinee
                && (s.Have(CardId.Flair) || s.Has(CardId.Soiree))
                && !s.Battle;
            if (!established && !s.NoSpecial && s.Open && s.Hand.Contains(CardId.Cappello)
                && s.FreeSpell > 0 && s.FreeScale > 0 && s.Fresh(CardId.Cappello) && !s.Set.Contains(CardId.Cappello))
                yield return new Step(ExecutorType.Activate, CardId.Cappello, CardLocation.Hand, 1160);
            if (!s.NoSpecial && s.Set.Contains(CardId.Cappello) && s.Open && s.Burial && s.Fresh(CardId.Cappello))
            {
                foreach (int id in new[] { CardId.Finale, CardId.NewFace, CardId.Soiree })
                {
                    if (!s.Deck.Contains(id))
                        continue;
                    Step scale = Act(CardId.Cappello, CardLocation.SpellZone, 0);
                    scale.Target = id;
                    yield return scale;
                }
            }
            if (!established && s.Banish(CardId.Finale))
            {
                foreach (Unit c in s.Field.Where(c => c.FaceUp && ReleaseKind(c.Id) != 0))
                {
                    foreach (int id in new[] { CardId.Flair, CardId.Bianco, CardId.Cappello })
                    {
                        int value = c.Id == CardId.Fiends ? 3 : c.Id == CardId.Dristy ? 2 : s.Printed[c.Id].Level;
                        if (s.Printed[id].Level == value || !s.Grave.Contains(id) && !(s.Search && s.Deck.Contains(id)))
                            continue;
                        Step convert = Act(CardId.Finale, CardLocation.Grave, 1);
                        convert.Target = id;
                        convert.Zone = c.Zone;
                        convert.Payment = c.Id;
                        convert.PaymentLocation = CardLocation.MonsterZone;
                        yield return convert;
                    }
                }
            }
            // Flair must add and then discard. It cannot replace the last
            // card in the Deck before the next Draw Phase.
            if (s.Deck.Count > 1 && s.Hand.Contains(CardId.Flair) && s.Fresh(CardId.Flair) && s.Search)
            {
                foreach (int target in new[] { CardId.Rehearsal, CardId.Malabarisme, CardId.Matinee, CardId.Bianco })
                {
                    if (!s.Deck.Contains(target) || s.Has(target) || target == CardId.Matinee && s.Matinee)
                        continue;
                    foreach (int cost in s.Hand.Distinct())
                    {
                        Step add = Act(CardId.Flair, CardLocation.Hand, 0);
                        add.Target = target;
                        add.Payment = cost;
                        yield return add;
                    }
                }
            }
            if (s.Has(CardId.Rehearsal) && s.Search && s.Deck.Contains(CardId.Bianco)
                && s.Fresh(CardId.Rehearsal) && (s.FreeSpell > 0 || s.Set.Contains(CardId.Rehearsal)))
            {
                foreach (int target in new[] { CardId.Malabarisme, CardId.Matinee, CardId.Soiree })
                {
                    if (!s.Deck.Contains(target) || s.Has(target) || target == CardId.Matinee && s.Matinee)
                        continue;
                    CardLocation from = s.Set.Contains(CardId.Rehearsal) ? CardLocation.SpellZone : CardLocation.Hand;
                    foreach (Unit c in s.Field)
                    {
                        Step pay = Act(CardId.Rehearsal, from, 0);
                        pay.Zone = c.Zone;
                        pay.Payment = c.Id;
                        pay.PaymentLocation = CardLocation.MonsterZone;
                        pay.Target = target;
                        yield return pay;
                    }
                    foreach (int id in s.Hand.Distinct().Where(i => s.Printed[i].Level > 0))
                    {
                        Step pay = Act(CardId.Rehearsal, from, 0);
                        pay.Payment = id;
                        pay.PaymentLocation = CardLocation.Hand;
                        pay.Target = target;
                        yield return pay;
                    }
                }
            }
            if (s.BounceLocation != 0 && s.OldMalabarisme && s.Banish(CardId.Malabarisme))
            {
                foreach (Unit body in s.Field.Where(c => c.Id != CardId.Bianco && !c.Tribute))
                {
                    Step bounce = Act(CardId.Malabarisme, CardLocation.Grave, 1);
                    bounce.TargetLocation = s.BounceLocation;
                    bounce.TargetZone = s.BounceZone;
                    bounce.Payment = body.Id;
                    bounce.PaymentLocation = CardLocation.MonsterZone;
                    bounce.Zone = body.Zone;
                    yield return bounce;
                }
                foreach (int id in s.Hand.Distinct().Where(i => i != CardId.Bianco && s.Printed[i].Level > 0
                    && (ReleaseKind(i) != 0 || s.Hand.Count(h => h == i) > 1)))
                {
                    Step bounce = Act(CardId.Malabarisme, CardLocation.Grave, 1);
                    bounce.TargetLocation = s.BounceLocation;
                    bounce.TargetZone = s.BounceZone;
                    bounce.Payment = id;
                    bounce.PaymentLocation = CardLocation.Hand;
                    yield return bounce;
                }
            }
            if (s.Has(CardId.Matinee) && !s.Matinee && (s.Set.Contains(CardId.Matinee) || s.FreeSpell > 0))
                yield return Act(CardId.Matinee, s.Set.Contains(CardId.Matinee) ? CardLocation.SpellZone : CardLocation.Hand, -1);

            if (s.NoSpecial)
                yield break;
            if (s.Banish(CardId.Rehearsal) && s.Hand.Contains(CardId.Flair))
            {
                // A Rank or Link Rating cannot contribute to a Ritual Level.
                foreach (Unit c in s.Field.Where(c => c.Level > 0 && (c.Zone < 5 || s.Open)))
                {
                    Step pay = Act(CardId.Rehearsal, CardLocation.Grave, 1);
                    pay.Payment = c.Id;
                    pay.Zone = c.Zone;
                    pay.PaymentLocation = CardLocation.MonsterZone;
                    yield return pay;
                }
                if (s.Open)
                {
                    foreach (int id in s.Hand.Distinct().Where(i => s.Printed[i].Level > 0
                        && (i != CardId.Flair || s.Hand.Count(h => h == i) > 1)))
                    {
                        Step pay = Act(CardId.Rehearsal, CardLocation.Grave, 1);
                        pay.Payment = id;
                        pay.PaymentLocation = CardLocation.Hand;
                        yield return pay;
                    }
                }
            }
            if (!s.Open)
                yield break;
            if (!established && s.Has(CardId.Cuisine) && s.Fresh(CardId.Cuisine) && s.Extra.Contains(CardId.Couverture)
                && s.EnemySpace > 0 && (s.FreeSpell > 0 || s.Set.Contains(CardId.Cuisine)))
            {
                foreach (CardLocation from in new[] { CardLocation.Hand, CardLocation.Deck })
                {
                    if (!(from == CardLocation.Hand ? s.Hand : s.Deck).Contains(CardId.Poissonniere)
                        || from == CardLocation.Deck && s.Locked)
                        continue;
                    Step cook = Act(CardId.Cuisine, s.Set.Contains(CardId.Cuisine) ? CardLocation.SpellZone : CardLocation.Hand, 0);
                    cook.PaymentLocation = from;
                    yield return cook;
                }
            }
            if (s.Set.Contains(CardId.Poissonniere) && s.Fresh(CardId.Poissonniere) && s.Have(CardId.Flair))
                yield return Act(CardId.Poissonniere, CardLocation.SpellZone, 0);
            if (s.Matinee && s.Fresh(CardId.Matinee))
            {
                foreach (int target in Recruits.Where(i => Recruitable(s, i)))
                {
                    Step play = Act(CardId.Matinee, CardLocation.SpellZone, 0);
                    play.Target = target;
                    yield return play;
                }
            }
            if (s.Has(CardId.Malabarisme) && s.Fresh(CardId.Malabarisme)
                && (s.FreeSpell > 0 || s.Set.Contains(CardId.Malabarisme)))
            {
                bool two = s.Field.Count(c => c.Zone < 5) <= 3;
                foreach (int first in Recruits.Where(i => Recruitable(s, i)))
                {
                    foreach (int second in Recruits.Skip(Array.IndexOf(Recruits, first) + 1).Concat(new[] { 0 }))
                    {
                        if (second != 0 && (!two || !Recruitable(s, second)))
                            continue;
                        Step pair = Act(CardId.Malabarisme, s.Set.Contains(CardId.Malabarisme)
                            ? CardLocation.SpellZone : CardLocation.Hand, 0);
                        pair.Target = first;
                        pair.Second = second;
                        yield return pair;
                    }
                }
            }
        }

        private static bool Take(Position s, Step p, int source, int id, bool grave = false)
        {
            if (grave ? s.GraveLock || !s.Grave.Remove(id) : !s.Search || !s.Deck.Remove(id))
                return false;
            p.Pick(source, source == CardId.Meteor ? HintMsg.ReturnToHand : HintMsg.AddToHand, id,
                grave ? CardLocation.Grave : CardLocation.Deck);
            s.Hand.Add(id);
            return true;
        }

        private static bool BodyInZone(Position s, int id, bool special, bool fromDeck, bool tribute = false)
        {
            if (special && s.NoSpecial)
                return false;
            Unit c = s.Printed[id];
            bool link = id == CardId.Kuriboh || id == CardId.Dristy;
            if (link)
            {
                if (s.FreeExtra == 0)
                    return false;
                int zone = new[] { 5, 6, 0, 1, 2, 3, 4 }.FirstOrDefault(i =>
                    (s.FreeExtra & (1 << i)) != 0 && !s.Field.Any(a => a.Zone == i));
                if ((s.FreeExtra & (1 << zone)) == 0 || s.Field.Any(a => a.Zone == zone))
                    return false;
                c.Zone = zone;
                s.FreeExtra &= ~(1 << zone);
                if (zone >= 5)
                    s.FreeExtra &= ~Zones.ExtraMonsterZones;
            }
            else
            {
                if (!s.Open)
                    return false;
                c.Zone = Enumerable.Range(0, 5).First(i => !s.Field.Any(a => a.Zone == i));
                s.FreeExtra &= ~(1 << c.Zone);
            }
            c.Live = !s.SkillDrain && !s.Negated.Contains(id);
            c.Tribute = tribute;
            c.Attacking = link || tribute || c.Attack >= 1500 || s.Battle && s.EnemyMonsters == 0;
            s.Field.Add(c);
            if (special && s.Maxx) ++s.Tax;
            if (special && fromDeck && s.Fuwalos) ++s.Tax;
            return true;
        }

        private static bool Recruit(Position s, Step p, int source, int id)
        {
            bool extra = ExtraPool.Contains(id);
            if (!(extra ? s.Extra : s.Deck).Remove(id) || !BodyInZone(s, id, true, true))
                return false;
            p.Pick(source, HintMsg.SpSummon, id, extra ? CardLocation.Extra : CardLocation.Deck);
            return true;
        }

        private static int HoldValue(Position s, int id)
        {
            if (s.Hand.Count(c => c == id) > 1)
                return 1;
            if (id == CardId.NewFace || id == CardId.Soiree || id == CardId.Finale)
                return 3;
            if (id == CardId.Raigeki || id == CardId.HarpiesFeatherDuster)
                return s.Battle ? 19 : 4;
            if (id == CardId.Flair)
                return 12;
            if (id == CardId.CalledByTheGrave || id == CardId.MaxxC)
                return 32;
            return Engine.Contains(id) ? 18 : 23;
        }

        private static bool Pay(Position s, int id, int zone, bool tribute)
        {
            if (zone < 0)
            {
                s.Expense += HoldValue(s, id);
                if (!s.Hand.Remove(id)) return false;
            }
            else
            {
                int index = s.Field.FindIndex(c => c.Id == id && c.Zone == zone);
                if (index < 0) return false;
                if (s.Field[index].Tribute)
                    s.Expense += 125;
                s.Field.RemoveAt(index);
                if (zone >= 5)
                    s.FreeExtra |= 1 << zone;
            }
            if (tribute)
                s.Types |= ReleaseKind(id);
            if (zone >= 0 && (ReleaseKind(id) & 16) != 0)
                s.FaceUpExtra.Add(id);
            else if (s.Burial)
                s.Grave.Add(id);
            return true;
        }

        private static bool SetFromDeck(Position s, Step p, int source, int id)
        {
            if (s.FreeSpell < 1 || s.Has(id) || !s.Deck.Remove(id))
                return false;
            --s.FreeSpell;
            s.Set.Add(id);
            p.Pick(source, HintMsg.Set, id, CardLocation.Deck);
            return true;
        }

        private static void AfterTribute(Position s, Step p, int id)
        {
            // The deck/Extra Deck restriction applies on the monster field.
            // These released cards trigger from their new locations.
            if (id == 0 || s.Negated.Contains(id) || !s.Fresh(id + 10))
                return;
            bool fired = false;
            if (id == CardId.Fiends)
            {
                int spell = s.AccessMatinee ? CardId.Malabarisme : CardId.Matinee;
                fired = p.Refill && SetFromDeck(s, p, id, CardId.Rehearsal)
                    || SetFromDeck(s, p, id, spell) || SetFromDeck(s, p, id, CardId.Rehearsal);
            }
            else if (id == CardId.Diabolo)
                fired = SetFromDeck(s, p, id, CardId.Soiree) || SetFromDeck(s, p, id, CardId.Finale);
            else if (id == CardId.Meteor)
            {
                bool ritual = !s.Have(CardId.Flair) && !s.Hand.Contains(CardId.Flair)
                    && s.Banish(CardId.Rehearsal) && s.Grave.Contains(CardId.Flair) && !s.NoSpecial;
                bool reveal = !s.AccessMatinee && !s.Hand.Contains(CardId.Flair)
                    && s.Search && s.Fresh(CardId.Flair) && s.Grave.Contains(CardId.Flair);
                if (ritual || reveal)
                    fired = Take(s, p, id, CardId.Flair, true);
                if (!fired && !s.Has(CardId.Malabarisme))
                    fired = Take(s, p, id, CardId.Malabarisme, true);
                if (!fired && !s.Banish(CardId.Rehearsal))
                    fired = Take(s, p, id, CardId.Rehearsal, true);
            }
            else if (id == CardId.Cappello && s.Open && !s.NoSpecial)
            {
                int body = s.AccessMatinee || p.Refill || s.Have(CardId.Bianco) && s.Set.Contains(CardId.Rehearsal)
                    ? CardId.Flair : CardId.Fiends;
                fired = Recruit(s, p, id, body);
            }
            else if (id == CardId.Poissonniere && s.FaceUpExtra.Contains(id) && s.FreeScale > 0 && s.FreeSpell > 0)
            {
                s.FaceUpExtra.Remove(id);
                s.Set.Add(id);
                --s.FreeScale;
                --s.FreeSpell;
                fired = true;
            }
            else if (id == CardId.Flair && s.Threats > 0)
            {
                ++s.Answered;
                --s.Threats;
                fired = true;
            }
            if (fired) s.Used.Add(id + 10);
        }

        private static void CookSearch(Position s, Step p)
        {
            if (s.Fresh(CardId.Poissonniere + 2) && !s.SkillDrain && !s.Negated.Contains(CardId.Poissonniere)
                && Take(s, p, CardId.Poissonniere, CardId.Flair))
                s.Used.Add(CardId.Poissonniere + 2);
        }

        private static Position Resolve(Position parent, Step p)
        {
            Position s = parent.Copy();
            int id = p.Id;
            if (p.Usage > 0 && !s.Used.Add(p.Usage))
                return null;
            if (p.Kind == ExecutorType.SpSummon)
            {
                if (!Pay(s, p.Payment, p.Zone, false) || !s.Extra.Remove(id)
                    || !BodyInZone(s, id, true, true))
                    return null;
                return s;
            }
            if (p.Kind == ExecutorType.Summon)
            {
                if (!s.Hand.Remove(id))
                    return null;
                s.Normal = true;
                if (id == CardId.Poissonniere)
                {
                    if (!BodyInZone(s, id, false, false)) return null;
                    CookSearch(s, p);
                    return s;
                }
                if (!Pay(s, p.Payment, p.Zone, true)
                    || p.Partner != 0 && !Pay(s, p.Partner, p.OtherZone, true)
                    || !BodyInZone(s, id, false, false, true))
                    return null;
                int number = p.Partner == 0 ? 1 : 2;
                if (!s.SkillDrain && s.Fresh(id))
                {
                    if (s.Threats >= number)
                    {
                        s.Answered += number;
                        s.Threats -= number;
                    }
                    else if (s.Draw && s.Deck.Count > number)
                        s.Draws += number;
                }
                // The first Tribute Summon can expose two independent triggers.
                // If all search pieces still exist, one recruits a payment and
                // the other sets Rehearsal. Otherwise take Matinee directly.
                p.Refill = p.Kind == ExecutorType.Summon && p.Id == CardId.Bianco
                    && (p.Payment == CardId.Fiends && p.Partner == CardId.Cappello
                        || p.Partner == CardId.Fiends && p.Payment == CardId.Cappello)
                    && !s.AccessMatinee && !s.Has(CardId.Rehearsal) && s.Fresh(CardId.Rehearsal)
                    && !s.Pressure && s.Search && !s.NoSpecial && s.Deck.Contains(CardId.Rehearsal)
                    && s.Deck.Contains(CardId.Bianco) && s.Deck.Contains(CardId.Matinee)
                    && s.Deck.Contains(CardId.Flair) && s.Fresh(CardId.Cappello + 10)
                    && s.Fresh(CardId.Fiends + 10);
                AfterTribute(s, p, p.Payment);
                AfterTribute(s, p, p.Partner);
                return s;
            }
            if (id == CardId.Flair)
            {
                s.Expense += HoldValue(s, p.Payment);
                if (!Take(s, p, id, p.Target) || !s.Hand.Remove(p.Payment))
                    return null;
                p.Pick(id, HintMsg.Discard, p.Payment, CardLocation.Hand);
                if (s.Burial) s.Grave.Add(p.Payment);
                return s;
            }
            if (id == CardId.Cappello || id == CardId.Poissonniere)
            {
                if (p.From == CardLocation.Hand)
                {
                    if (!s.Hand.Remove(id)) return null;
                    s.Set.Add(id);
                    --s.FreeScale;
                    --s.FreeSpell;
                    return s;
                }
                if (!s.Set.Remove(id)) return null;
                ++s.FreeScale;
                ++s.FreeSpell;
                if (id == CardId.Cappello)
                {
                    if (!s.Deck.Remove(p.Target)) return null;
                    p.Pick(id, HintMsg.ToGrave, p.Target, CardLocation.Deck);
                    s.Grave.Add(p.Target);
                    s.Locked = true;
                }
                else
                    p.Pick(id, HintMsg.PosChange, CardId.Flair, CardLocation.MonsterZone);
                return BodyInZone(s, id, true, false) ? s : null;
            }
            if (p.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id)) return null;
                if (id == CardId.Malabarisme)
                {
                    if (!Pay(s, p.Payment, p.Zone, true)) return null;
                    p.Pick(id, HintMsg.Release, p.Payment, p.PaymentLocation);
                    s.OldMalabarisme = false;
                    ++s.Answered;
                    if (p.TargetLocation == CardLocation.MonsterZone)
                    {
                        --s.EnemyMonsters;
                        // The weakest known target may have left the field.
                        s.AttackerCount = s.DefenseCount = 0;
                    }
                    AfterTribute(s, p, p.Payment);
                    return s;
                }
                if (id == CardId.Finale)
                {
                    if (!Pay(s, p.Payment, p.Zone, true)) return null;
                    p.Pick(id, HintMsg.Release, p.Payment, p.PaymentLocation);
                    if (!Take(s, p, id, p.Target, s.Grave.Contains(p.Target))) return null;
                    AfterTribute(s, p, p.Payment);
                    return s;
                }
                if (!s.Hand.Remove(CardId.Flair) || !Pay(s, p.Payment, p.Zone, true)
                    || !BodyInZone(s, CardId.Flair, true, false))
                    return null;
                p.Pick(id, HintMsg.SpSummon, CardId.Flair, CardLocation.Hand);
                p.Pick(id, HintMsg.Release, p.Payment, p.PaymentLocation);
                AfterTribute(s, p, p.Payment);
                return s;
            }
            if (id == CardId.Matinee && p.Target != 0)
            {
                s.Locked = true;
                return Recruit(s, p, id, p.Target) ? s : null;
            }
            if (p.From == CardLocation.Hand)
            {
                if (!s.Hand.Remove(id) || s.FreeSpell == 0) return null;
            }
            else
            {
                if (!s.Set.Remove(id)) return null;
                ++s.FreeSpell;
            }
            if (id == CardId.Matinee)
            {
                --s.FreeSpell;
                s.Matinee = true;
                return s;
            }
            if (s.Burial) s.Grave.Add(id);
            if (id == CardId.Rehearsal)
            {
                if (!Pay(s, p.Payment, p.Zone, true)) return null;
                p.Pick(id, HintMsg.Release, p.Payment, p.PaymentLocation);
                if (!Take(s, p, id, CardId.Bianco) || !Take(s, p, id, p.Target)) return null;
                AfterTribute(s, p, p.Payment);
                return s;
            }
            if (id == CardId.Cuisine)
            {
                if (!(p.PaymentLocation == CardLocation.Hand ? s.Hand : s.Deck).Remove(CardId.Poissonniere)
                    || !s.Extra.Remove(CardId.Couverture) || !BodyInZone(s, CardId.Poissonniere, true,
                        p.PaymentLocation == CardLocation.Deck))
                    return null;
                p.Pick(id, id * 16 + 2, CardId.Poissonniere, p.PaymentLocation);
                p.Pick(id, id * 16 + 3, CardId.Couverture, CardLocation.Extra);
                s.Culinary = true;
                ++s.EnemyMonsters;
                --s.EnemySpace;
                CookSearch(s, p);
                return s;
            }
            if (id == CardId.Malabarisme)
            {
                s.Locked = true;
                if (!Recruit(s, p, id, p.Target) || p.Second != 0 && !Recruit(s, p, id, p.Second))
                    return null;
                if (p.Second == 0) p.Pick(id, HintMsg.SpSummon, 0, CardLocation.Extra);
                return s;
            }
            return null;
        }

        private static bool DoubleDiscard(Position s)
        {
            return s.Grave.Any(i => s.Hand.Contains(i) && !Engine.Contains(i) && s.Printed.ContainsKey(i)
                && s.Printed[i].Level > 0);
        }

        private static bool ExtraDiscard(Position s)
        {
            return s.Hand.Any(i => i != CardId.Bianco && i != CardId.Malabarisme && HoldValue(s, i) <= 4);
        }

        private static int Damage(Position s)
        {
            if (!s.Battle)
                return 0;
            int direct = 0, attack = 0, pierce = 0;
            bool extra = s.Field.Any(c => c.Id == CardId.Dristy && c.Live);
            bool doublePierce = s.Field.Any(c => c.Id == CardId.Diabolo && c.Live);
            foreach (Unit unit in s.Field.Where(c => c.FaceUp && c.Attacking))
            {
                int power = unit.Attack;
                if (unit.Tribute && unit.Attack == s.Printed[CardId.Bianco].Attack)
                    power += 1000 * s.Field.Count(c => c.Id == CardId.Fiends && c.Live);
                direct += Math.Max(0, power) * (unit.Tribute && extra ? 2 : 1);
                if (s.AttackerCount > 0)
                    attack = Math.Max(attack, power - s.MinAtk);
                if (unit.Tribute && doublePierce && s.DefenseCount > 0)
                    pierce = Math.Max(pierce, (power - s.MinDef) * 2);
            }
            return s.EnemyMonsters == 0 ? direct : Math.Max(attack, pierce);
        }

        private static int Evaluate(Position s)
        {
            int value = 5 * s.Hand.Count + 13 * s.Draws + 51 * s.Answered - s.Expense;
            if (s.Matinee)
            {
                value += 30;
                if (s.Draw && s.Colors < s.Deck.Count)
                    value += 16 * s.Colors;
            }
            else if (s.AccessMatinee)
                value += 14;
            if (s.Has(CardId.Soiree))
                value += s.Have(CardId.Bianco) ? 86 : 41;
            if (s.Has(CardId.Malabarisme))
                value += s.Have(CardId.Bianco) && !s.Fresh(CardId.Malabarisme) ? 74 : 19;
            if (s.Has(CardId.Finale) && s.Field.Any(c => c.Tribute) && s.Hand.Count >= 2)
                value += 37;
            if (s.Has(CardId.NewFace))
                value += 18;
            if (s.Banish(CardId.Rehearsal) && s.Hand.Contains(CardId.Flair))
                value += 18;
            if (s.Set.Contains(CardId.Poissonniere))
                value += 12;
            foreach (Unit c in s.Field.Where(c => c.FaceUp))
            {
                if (c.Tribute)
                    value += c.Live ? 118 : 76;
                else if (c.Id == CardId.Flair)
                    value += s.Have(CardId.Bianco) ? 42 : 18;
                else if (c.Id == CardId.Kuriboh)
                    value += s.Locked ? 19 : 32;
                else if (c.Id == CardId.Meteor && s.Has(CardId.Soiree))
                    value += 32;
                else
                    value += 8 + Math.Max(0, c.Attack) / 300;
            }
            int damage = Damage(s);
            if (damage > 0)
                value += damage >= s.EnemyLife ? 2300 : Math.Min(92, damage / 90);
            return value - s.Tax * (s.Maxx ? 64 : 48);
        }

        // Compare positions first. Within comparable lines, value the order
        // that preserves scarce costs, opens the next trigger or avoids a tax.
        private static int Timing(Position s, Step p)
        {
            int id = p.Id;
            bool bianco = s.Have(CardId.Bianco);
            bool inHand = s.Hand.Contains(CardId.Flair);
            bool material = s.Have(CardId.Fiends) || s.Have(CardId.Poissonniere);
            bool paid = s.Grave.Contains(CardId.Flair);
            bool setup = s.AccessMatinee && !bianco && s.Hand.Contains(CardId.Bianco);
            bool first = !s.Normal && !s.Pressure && s.Search;
            if (id == CardId.Cappello && first && !bianco && !material && !s.AccessMatinee && s.Burial
                && !s.NoBanish && s.Fresh(CardId.Finale + 1) && s.Deck.Contains(CardId.Finale))
                return p.From == CardLocation.Hand || p.Target == CardId.Finale ? 160 : 10;
            if (id == CardId.Finale && p.Payment == CardId.Cappello)
                return p.Target == (inHand && s.Hand.Contains(CardId.Rehearsal)
                    ? CardId.Bianco : CardId.Flair) ? 168 : 38;
            if (id == CardId.Cuisine)
                return first && !inHand && !bianco && !s.Has(CardId.Rehearsal) ? 117 : -14;
            if (id == CardId.Flair)
            {
                int target = s.Has(CardId.Rehearsal) ? CardId.Malabarisme
                    : bianco && !s.AccessMatinee ? CardId.Matinee : CardId.Rehearsal;
                int value = p.Target == target ? 91 : 0;
                if (material)
                {
                    bool conserve = s.Have(CardId.Poissonniere) || !ExtraDiscard(s);
                    if (p.Payment == CardId.Flair && conserve) value += 124;
                    if (p.Payment != CardId.Flair && HoldValue(s, p.Payment) <= 4 && !conserve) value += 135;
                }
                else if (p.Payment != CardId.Flair && p.Payment != CardId.Bianco)
                    value += 61 - HoldValue(s, p.Payment);
                return value;
            }
            if (id == CardId.Rehearsal && p.From != CardLocation.Grave)
            {
                bool field = s.Has(CardId.Malabarisme) || bianco && !s.AccessMatinee;
                int value = p.Target == (field ? CardId.Matinee : CardId.Malabarisme) ? 84 : 0;
                if (p.PaymentLocation == CardLocation.MonsterZone)
                {
                    if (p.Payment == CardId.Flair && bianco && field && s.Deck.Contains(CardId.Flair))
                        value += 140;
                    if (p.Payment == CardId.Fiends || p.Payment == CardId.Poissonniere)
                        value += 116;
                }
                else if (inHand && !material)
                {
                    if (p.Payment == CardId.Flair)
                        value += s.Pressure || s.Hand.Count(i => s.Printed[i].Level > 0 && i != CardId.Flair) == 0 ? 123 : 1;
                    else if (!s.Pressure && p.Payment != CardId.Bianco)
                        value += 47 - HoldValue(s, p.Payment);
                }
                return value;
            }
            if (id == CardId.Matinee)
            {
                if (p.Target == 0)
                    return setup || bianco ? 147 : 26;
                if (setup && s.Has(CardId.Malabarisme))
                    return p.Target == (inHand && s.Banish(CardId.Rehearsal) ? CardId.Diabolo : CardId.Flair) ? 202 : 0;
                if (bianco && inHand && s.Banish(CardId.Rehearsal) && !s.Has(CardId.Soiree))
                    return p.Target == CardId.Diabolo ? 152 : 0;
                if (bianco && paid && !inHand && !s.Have(CardId.Flair) && s.Hand.Contains(CardId.Bianco)
                    && !s.Has(CardId.Soiree) && !s.Pressure)
                    return p.Target == CardId.Flair ? 130 : 0;
                if (bianco && s.Has(CardId.Soiree))
                {
                    if (s.Maxx) return -96;
                    int keep = s.Fuwalos || paid && !inHand ? CardId.Flair : CardId.Meteor;
                    return p.Target == keep ? 118 : 0;
                }
                if (!bianco && s.Hand.Contains(CardId.Bianco))
                    return p.Target == CardId.Fiends ? 64 : 0;
            }
            if (id == CardId.Malabarisme && p.From == CardLocation.Grave)
                return ReleaseKind(p.Payment) != 0 && s.Fresh(p.Payment + 10) ? 36 : 0;
            if (id == CardId.Malabarisme)
            {
                if (setup && s.Fresh(CardId.Matinee))
                    return -64;
                bool earlyPair = s.Have(CardId.Diabolo) && inHand && DoubleDiscard(s) && !s.Have(CardId.Flair);
                if (setup && inHand && s.Have(CardId.Diabolo) && !earlyPair)
                    return -43;
                if (setup && s.Have(CardId.Flair) && !s.Have(CardId.Kuriboh) && !s.Culinary
                    && !s.Grave.Contains(CardId.Rehearsal) && s.FreeExtra != 0 && s.Extra.Contains(CardId.Kuriboh))
                    return -55;
                int a = CardId.Meteor, b = CardId.Fiends;
                if (setup)
                    b = s.Have(CardId.Kuriboh) || earlyPair ? CardId.Flair : CardId.Diabolo;
                else if (s.Pressure || !inHand && !paid)
                {
                    if (!s.Pressure && s.Fresh(CardId.Flair) && !s.Culinary && s.Search && ExtraDiscard(s)
                        && s.Hand.Any(i => i != CardId.HarpiesFeatherDuster && HoldValue(s, i) <= 4)
                        && s.Extra.Contains(CardId.Kuriboh) && s.FreeExtra != 0)
                        b = CardId.Flair;
                    else
                    {
                        a = CardId.Fiends;
                        b = s.Banish(CardId.Rehearsal) ? CardId.Diabolo : CardId.Cappello;
                    }
                }
                if (p.Target == a && p.Second == b || p.Target == b && p.Second == a)
                    return 145;
                return p.Second != 0 ? 15 : -12;
            }
            if (id == CardId.Kuriboh)
            {
                if (p.Payment == CardId.Poissonniere && bianco && s.Have(CardId.Flair))
                    return 83;
                if (!s.Culinary && s.Hand.Contains(CardId.Bianco) && p.Payment == CardId.Flair
                    && (s.Have(CardId.Meteor) || s.Has(CardId.Malabarisme) && !s.Grave.Contains(CardId.Rehearsal)))
                    return 206;
            }
            if (id == CardId.Rehearsal && p.From == CardLocation.Grave)
            {
                if (p.Payment == CardId.Diabolo && (bianco || setup && !DoubleDiscard(s)))
                    return 190;
                if (p.Payment == CardId.Meteor && setup && s.Have(CardId.Kuriboh) && s.Have(CardId.Diabolo))
                    return 205;
                if (p.PaymentLocation == CardLocation.Hand)
                    return -103;
                return -26;
            }
            if (id == CardId.Bianco)
            {
                if (setup && s.Has(CardId.Malabarisme))
                    return -84;
                if (p.Partner != 0)
                {
                    if (p.Payment == CardId.Flair || p.Partner == CardId.Flair)
                        return -46;
                    return 89;
                }
            }
            if (id == CardId.Poissonniere && p.From == CardLocation.SpellZone && bianco)
                return 99;
            return 0;
        }

        private sealed class Branch
        {
            public Position Board, FirstResult;
            public Step First;
            public int Value, Safety, Potential;
        }

        private sealed class Offer
        {
            public readonly ClientCard Card;
            public readonly CardLocation From;
            public readonly int Id, Controller, Description;
            public readonly ExecutorType Kind;

            public Offer(ClientCard card, ExecutorType kind, int description)
            {
                Card = card;
                Id = card.Id;
                Controller = card.Controller;
                From = card.Location;
                Description = description;
                Kind = kind;
            }

            // During search only frozen values participate. The live object is
            // used once when the engine visits the proposed command.
            public bool Accepts(Step action)
            {
                return Controller == 0 && action.Kind == Kind && action.Id == Id
                    && action.From == From && Description == action.Description;
            }
        }

        private List<Offer> Offers(MainPhase main)
        {
            var offers = new List<Offer>();
            foreach (ClientCard c in main.SummonableCards)
                offers.Add(new Offer(c, ExecutorType.Summon, -1));
            foreach (ClientCard c in main.SpecialSummonableCards)
                offers.Add(new Offer(c, ExecutorType.SpSummon, -1));
            for (int i = 0; i < main.ActivableCards.Count && i < main.ActivableDescs.Count; ++i)
            {
                ClientCard c = main.ActivableCards[i];
                if (!DefaultCheckWhetherCardIsNegated(c)
                    && !(c.Id == CardId.Malabarisme && c.Location == CardLocation.Grave && _newMalabarisme.Contains(c)))
                    offers.Add(new Offer(c, ExecutorType.Activate, main.ActivableDescs[i]));
            }
            return offers;
        }

        private Choice Search(MainPhase main)
        {
            const int limitMs = 225, maxDepth = 15, maxNodes = 980, maxCandidates = 84, width = 10;
            Stopwatch watch = Stopwatch.StartNew();
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
            {
                budget.CancelAfter(limitMs);
                bool acquired = false;
                try
                {
                    acquired = PlannerSlots.Wait(Math.Max(0, limitMs - (int)watch.ElapsedMilliseconds), budget.Token);
                    if (!acquired)
                        return null;
                    Position root = Observe();
                    if (root == null)
                        return null;
                    if (_expected != null && !_expected.Match(root))
                        _divergences++;
                    _expected = null;
                    _searchCount++;
                    List<Offer> offers = Offers(main);
                    var best = new Choice { Score = Evaluate(root) };
                    var frontier = new List<Branch> { new Branch { Board = root } };
                    int nodes = 0;
                    for (int d = 0; d < maxDepth && frontier.Count != 0 && nodes < maxNodes; d++)
                    {
                        var next = new List<Branch>();
                        foreach (Branch branch in frontier)
                        {
                            foreach (Step play in Plays(branch.Board))
                            {
                                if (budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                                    return null;
                                if (d == 0 && !offers.Any(o => o.Accepts(play)))
                                    continue;
                                if (next.Count >= maxCandidates || ++nodes > maxNodes)
                                    break;
                                Position after = Resolve(branch.Board, play);
                                if (after == null)
                                    continue;
                                if (d == 0)
                                    best.Alternatives++;
                                var candidate = new Branch
                                {
                                    Board = after, First = branch.First ?? play, FirstResult = branch.FirstResult ?? after,
                                    Safety = d == 0 ? Timing(root, play) : branch.Safety
                                };
                                candidate.Value = Evaluate(after) + candidate.Safety;
                                candidate.Potential = candidate.Value + (d == 0 ? 0 : Timing(branch.Board, play));
                                next.Add(candidate);
                                if (candidate.Value > best.Score)
                                {
                                    best.Score = candidate.Value;
                                    best.First = candidate.First;
                                    best.After = candidate.FirstResult;
                                    best.Depth = d + 1;
                                }
                            }
                            if (next.Count >= maxCandidates || nodes >= maxNodes)
                                break;
                        }
                        if (d >= 1 && best.First != null && watch.ElapsedMilliseconds >= 100)
                            break;
                        frontier = next.OrderByDescending(c => c.Potential).Take(width).ToList();
                    }
                    if (best.First != null)
                        best.Match = offers.FirstOrDefault(o => o.Accepts(best.First));
                    _alternatives = best.Alternatives;
                    _depth = best.Depth;
                    return budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs ? null : best;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (acquired)
                        PlannerSlots.Release();
                }
            }
        }

        private bool IsIdleOffer()
        {
            MainPhase main = Duel.MainPhase;
            if (main == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || AI.SelectingEffectYn || CurrentTiming != -1 || Duel.SolvingChainIndex != 0)
                return false;
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            return Type == ExecutorType.Activate && main.ActivableCards.Contains(Card);
        }

        private bool PlanOffer()
        {
            if (!IsIdleOffer() || _lifetime.IsCancellationRequested)
                return false;
            if (_packet != Duel.MainPhase)
            {
                _packet = Duel.MainPhase;
                _committed = null;
                _choice = Search(_packet);
            }
            Choice choice = _choice;
            if (choice == null || choice.Match == null || _lifetime.IsCancellationRequested)
                return false;
            Offer match = choice.Match;
            Step step = choice.First;
            if (match.Card != Card || match.Id != Card.Id || match.Controller != Card.Controller
                || match.From != Card.Location || match.Description != ActivateDescription
                || match.Kind != Type || !match.Accepts(step))
                return false;
            if (step.Kind == ExecutorType.SpSummon && step.Materials.Length > 0)
            {
                ClientCard piece = Bot.MonsterZone[step.Zone];
                if (piece == null || !piece.IsFaceup() || piece.Controller != 0 || piece.Level != 1
                    || piece.Id != step.Payment || _culinary && piece.Id != CardId.Poissonniere)
                    return false;
                AI.SelectMaterials(new[] { piece });
            }
            _expected = choice.After;
            _committed = step;
            _packet = null;
            _choice = null;
            return true;
        }

        private void LimitFallbacks(int start)
        {
            for (int i = start; i < Executors.Count; ++i)
            {
                CardExecutor old = Executors[i];
                if (old.Type != ExecutorType.Activate && old.Type != ExecutorType.SpSummon && old.Type != ExecutorType.Summon)
                    continue;
                Executors[i] = new CardExecutor(old.Type, old.CardId, () =>
                {
                    if (_choice != null && _choice.First == null && _choice.Alternatives > 0
                        && _packet == Duel.MainPhase && IsIdleOffer()
                        && (old.Type != ExecutorType.Activate || Engine.Contains(old.CardId)
                            && old.CardId != CardId.Soiree && old.CardId != CardId.NewFace
                            && !(old.CardId == CardId.Malabarisme && Card.Location == CardLocation.Grave)))
                        return false;
                    return old.Func == null || old.Func();
                });
            }
        }

        private void Drop(bool changed)
        {
            if (changed && _expected != null)
                ++_divergences;
            _expected = null;
            _committed = null;
            _packet = null;
            _choice = null;
        }

        private IList<ClientCard> SelectPlan(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            if (_committed == null || cards == null || max < 1 || AI.HaveSelectedCards())
                return null;
            List<Intent> pending = _committed.Prompts.Where(p => p.Source == source && p.Hint == hint).ToList();
            if (pending.Count == 0 || pending.Count < min)
                return null;
            var picks = new List<ClientCard>();
            foreach (Intent wanted in pending.Take(max))
            {
                if (wanted.Target == 0)
                {
                    if (min == 0 && picks.Count == 0)
                    {
                        _committed.Prompts.Remove(wanted);
                        return picks;
                    }
                    break;
                }
                ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == wanted.Location
                    && c.Id == wanted.Target && !picks.Contains(c));
                if (pick == null)
                {
                    Drop(true);
                    return null;
                }
                picks.Add(pick);
                _committed.Prompts.Remove(wanted);
            }
            return picks.Count >= min && picks.Count <= max ? picks : null;
        }

        private IList<ClientCard> MarkPayment(IList<ClientCard> picks)
        {
            if (picks != null)
                foreach (ClientCard c in picks.Where(c => c.Controller == 0)) _paid.Add(c);
            return picks;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // The hand limit comes after Matinee and any optional set. Keep
            // a distinct follow-up and the live responses in the other slots.
            // Never intercept Flair's resolving discard or another card's cost.
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0
                && Duel.SolvingChainIndex == 0 && hint == HintMsg.Discard && min > 0 && min == max
                && !cancelable && !AI.HaveSelectedCards() && cards.Count >= min
                && cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand))
            {
                List<ClientCard> surplus = cards.GroupBy(c => c.Id)
                    .OrderByDescending(group => Engine.Contains(group.Key))
                    .SelectMany(group => group.Skip(1)).Distinct().ToList();
                if (surplus.Count > 0)
                {
                    List<ClientCard> limit = surplus.Concat(cards.Where(c => !surplus.Contains(c))
                        .OrderBy(c => c.Id == CardId.NewFace ? 0
                            : c.Id == CardId.Flair && Field(CardId.Flair) ? 1
                            : Engine.Contains(c.Id) && c.Id != CardId.Bianco ? 2 : 3))
                        .Distinct().Take(min).ToList();
                    if (limit.Count == min) return limit;
                }
            }

            // Release costs can precede the creation of the chain link. Never
            // claim an unrelated selection after an interruption.
            bool cost = hint == HintMsg.Release || hint == HintMsg.Tribute;
            if (cost && _committed != null && Duel.CurrentChain.Count == 0 && Duel.Player == 0
                && (_committed.Id == CardId.Rehearsal || _committed.Id == CardId.Finale
                    || _committed.Id == CardId.Malabarisme && _committed.From == CardLocation.Grave))
            {
                IList<ClientCard> chosen = SelectPlan(_committed.Id, cards, min, max, hint);
                if (chosen != null) return MarkPayment(chosen);
            }
            IList<ClientCard> result = base.OnSelectCard(cards, min, max, hint, cancelable);
            return cost ? MarkPayment(result) : result;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.Player == 0 && Duel.LastSummonPlayer == 0)
                _normal = true;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _types = 0;
            _normal = false;
            _culinary = false;
            _newMalabarisme.Clear();
            _used.Clear();
            _paid.Clear();
            Drop(false);
        }

        public override void OnNewPhase()
        {
            Drop(false);
            _paid.Clear();
            base.OnNewPhase();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 1) Drop(true);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            if (card != null && previousControler == 0)
            {
                if (_paid.Remove(card) && (previousLocation == (int)CardLocation.Hand
                    || previousLocation == (int)CardLocation.MonsterZone))
                    _types |= ReleaseKind(card.Id);
                if (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone)
                    _tributeSummons.Remove(card);
            }
            if (card != null && currentControler == 0)
            {
                if (card.Id == CardId.Malabarisme && currentLocation == (int)CardLocation.Grave)
                    _newMalabarisme.Add(card);
                if (card.Id == CardId.Bianco && previousLocation == (int)CardLocation.Hand
                    && currentLocation == (int)CardLocation.MonsterZone)
                    _tributeSummons.Add(card);
            }
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            int id = link.ActivateId;
            int desc = link.ActivateDescription;
            if (id == CardId.Meteor || id == CardId.Fiends || id == CardId.Diabolo
                || id == CardId.Cappello && !link.HasLocation(CardLocation.SpellZone)
                || id == CardId.Poissonniere && link.HasLocation(CardLocation.Extra))
                _used.Add(id + 10);
            else if (Engine.Contains(id) && desc >= id * 16 && desc <= id * 16 + 4)
                _used.Add(id + desc - id * 16);
            if (Duel.IsCurrentSolvingChainNegated())
            {
                Drop(true);
                return;
            }
            if (link.HasLocation(CardLocation.SpellZone))
            {
                if (id == CardId.Cuisine)
                    _culinary = true;
                if (id == CardId.Malabarisme || id == CardId.Soiree
                    || (id == CardId.Cappello || id == CardId.Matinee) && desc == Util.GetStringId(id, 0))
                    _deckEffectsLockedThrough = Duel.Turn + 1;
            }
        }

        // Quick-Play spells are offered after each chain, often before the
        // next idle packet. Leave our own Main Phase ordering to the search.
        private bool TributePending()
        {
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && (link.IsActivateCode(CardId.Bianco) && link.ActivateDescription == Util.GetStringId(CardId.Bianco, 2)
                    || link.IsActivateCode(CardId.Soiree) && link.HasLocation(CardLocation.Grave)));
        }

        private bool BodiesPending()
        {
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && link.IsActivateCode(CardId.Malabarisme, CardId.Soiree)
                && !link.HasLocation(CardLocation.Grave));
        }

        private bool ReadyReleases()
        {
            return Bot.GetFaceupMonsters().Count(c => c.Id != CardId.Bianco && ReleaseKind(c.Id) != 0) >= 2;
        }

        private bool MalabarismeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return ActivateDescription == Util.GetStringId(CardId.Malabarisme, 1)
                    && !_newMalabarisme.Contains(Card) && !HasWinningAttack()
                    && BounceTargets(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Any()
                    && BouncePayments(Bot.Hand.Concat(Bot.GetMonsters())).Any();
            if (Duel.Player == 1)
            {
                if (Duel.LastChainTargets.Contains(Card)) return true;
                if (BodiesPending() || ReadyReleases()) return false;
                return TributePending() || Respond() || (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                    && Hand(CardId.Bianco);
            }
            return IsIdleOffer() && !Bot.HasInSpellZone(CardId.Matinee)
                && (!Hand(CardId.Cappello) || Field(CardId.Bianco));
        }

        private bool HasWinningAttack()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || !Duel.MainPhase.CanBattlePhase)
                return false;
            IList<ClientCard> attackers = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).ToList();
            if (Enemy.GetMonsterCount() == 0)
                return attackers.Sum(c => Math.Max(0, c.Attack)) >= Enemy.LifePoints;
            return attackers.Any(a => Enemy.GetFaceupMonsters().Any(d => WinningCombat(a, d)));
        }

        private static IEnumerable<ClientCard> BounceTargets(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c != null && c.Controller == 1
                    && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone)
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget())
                .OrderByDescending(c => c.IsFaceup() && (c.IsFloodgate() || c.IsMonsterDangerous()))
                .ThenByDescending(c => c.IsFaceup() && c.Location == CardLocation.MonsterZone)
                .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0);
        }

        private IEnumerable<ClientCard> BouncePayments(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c != null && c.Controller == 0 && c.IsMonster()
                    && c.Id != CardId.Bianco && !_tributeSummons.Contains(c)
                    && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.Hand
                        && (ReleaseKind(c.Id) != 0 || Bot.Hand.Count(h => h.Id == c.Id) > 1)))
                .OrderByDescending(c => ReleaseKind(c.Id) != 0 && !_used.Contains(c.Id + 10))
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone)
                .ThenBy(c => c.Attack);
        }

        private bool HasRitualFollowUp()
        {
            return !Bot.HasInMonstersZone(CardId.Flair, faceUp: true) && !Hand(CardId.Flair)
                && Grave(CardId.Flair) && Grave(CardId.Rehearsal) && !_used.Contains(CardId.Rehearsal + 1)
                && !Enemy.HasInSpellZone(47355498, true, true) && !Enemy.HasInSpellZone(30459350, true, true);
        }

        #endregion

        // Diabolo doubles piercing for Tribute Summons. Treat the damage as
        // guaranteed only against a visible target that passes battle checks.
        private bool WinningCombat(ClientCard attacker, ClientCard defender)
        {
            if (Duel.Player != 0 || Enemy.LifePoints <= 0 || attacker == null || defender == null
                || attacker.Controller != 0 || defender.Controller != 1
                || attacker.Location != CardLocation.MonsterZone || defender.Location != CardLocation.MonsterZone
                || !attacker.IsFaceup() || !attacker.IsAttack() || !defender.IsFaceup() || defender.Data == null
                || defender.IsMonsterDangerous() || defender.IsMonsterInvincible())
                return false;
            bool piercing = defender.IsDefense() && _tributeSummons.Contains(attacker)
                && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Diabolo && !DefaultCheckWhetherCardIsNegated(c));
            if (!defender.IsAttack() && !piercing) return false;
            int strength = defender.IsAttack() ? defender.Attack : defender.Defense;
            long factor = piercing ? 2L : 1L;
            if (strength < 0 || (attacker.Attack - strength) * factor < Enemy.LifePoints)
                return false;
            int oldAttacker = attacker.RealPower;
            int oldDefender = defender.RealPower;
            try
            {
                attacker.RealPower = attacker.Attack;
                defender.RealPower = strength;
                return OnPreBattleBetween(attacker, defender)
                    && (Math.Min(attacker.RealPower, attacker.Attack)
                        - Math.Max(defender.RealPower, strength)) * factor >= Enemy.LifePoints;
            }
            finally
            {
                attacker.RealPower = oldAttacker;
                defender.RealPower = oldDefender;
            }
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders != null)
            {
                foreach (ClientCard attacker in attackers)
                {
                    ClientCard hit = defenders.FirstOrDefault(c => WinningCombat(attacker, c));
                    if (hit != null) return AI.Attack(attacker, hit);
                }
            }
            return base.OnBattle(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            ClientCard hit = defenders.FirstOrDefault(c => WinningCombat(attacker, c));
            return hit == null ? base.OnSelectAttackTarget(attacker, defenders) : AI.Attack(attacker, hit);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            ClientCard hit = legalTargets.FirstOrDefault(c => WinningCombat(attacker, c));
            if (hit != null) return new[] { hit };
            return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
        }

        // Preserve the intended release for Diabolo.
        private bool PreparingRitual()
        {
            return Field(CardId.Bianco) && Hand(CardId.Flair) && Grave(CardId.Rehearsal)
                && Duel.MainPhase != null && Duel.MainPhase.ActivableCards.Any(c => c != null
                    && (c.IsCode(CardId.Matinee) || c.IsCode(CardId.Rehearsal) && c.Location == CardLocation.Grave && Field(CardId.Diabolo)));
        }

        private bool EstablishedBoard()
        {
            return Field(CardId.Bianco) && Bot.HasInSpellZone(CardId.Matinee)
                && (Field(CardId.Flair) || Bot.HasInSpellZone(CardId.Soiree))
                && (Duel.MainPhase == null || !Duel.MainPhase.CanBattlePhase);
        }

        private bool CuisineEffect()
        {
            if (Duel.Player != 0 || !Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Turn > 1 && Bot.GetFaceupMonsters().Any(c => c.IsAttack());
            return (IsIdleOffer() || AI.SelectingEffectYn) && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.GetCurrentChainCard() == null && Live(CardId.Poissonniere) && Bot.HasInExtra(CardId.Couverture)
                && Searchable(CardId.Flair) && !Hand(CardId.Flair) && !Hand(CardId.Cappello)
                && !Field(CardId.Bianco) && (Hand(CardId.Poissonniere) || Duel.Turn > _deckEffectsLockedThrough);
        }

        private bool PoissonniereEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra)
                return true;
            if (Card.Location == CardLocation.SpellZone)
                return Bot.HasInMonstersZone(CardId.Flair, faceUp: true);
            return Card.Location == CardLocation.MonsterZone && Searchable(CardId.Flair);
        }

        private bool LinkKuriboh()
        {
            if (!Bot.HasInMonstersZone(CardId.Flair, faceUp: true) || Field(CardId.Kuriboh)) return false;
            ClientCard cook = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Poissonniere));
            // Cuisine restricts Link materials for this turn. Leave the Ritual on the field.
            // Keep the Ritual for a second Tribute Summon. Linkuriboh's monster
            // effect is unavailable under the restriction from Matinee or Malabarisme.
            if (cook == null)
                return !Field(CardId.Bianco) && !Hand(CardId.Bianco) && Duel.Turn > _deckEffectsLockedThrough;
            AI.SelectMaterials(new[] { cook });
            return true;
        }

        private bool LinkuribohDefense()
        {
            if (Card.Location != CardLocation.MonsterZone || Enemy.BattlingMonster == null)
                return false;
            // The attack effect releases itself without a selection prompt.
            // Count its type only when the payment moves, even if negated.
            _paid.Add(Card);
            return true;
        }

        private bool LiveMatinee()
        {
            return Bot.HasInSpellZone(CardId.Matinee, notDisabled: true, faceUp: true);
        }

        private bool MatineeEffect()
        {
            // Both effects are once per name. A duplicate cannot recruit again
            // and can block next turn's removal even after the planner stops.
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !LiveMatinee();
            if (ActivateDescription == Util.GetStringId(CardId.Matinee, 1)
                || ActivateDescription == 0 && Duel.Phase == DuelPhase.End)
            {
                // Leave a card for our next Draw Phase. The trigger proves at
                // least one type. Other releases can exceed our tracked payments.
                int draws = Math.Max(1, ReleaseTypeCount(_types));
                return Bot.Deck.Count > draws && DefaultCheckWhetherBotCanDraw();
            }
            return true;
        }

        private bool RedundantFiendsSet()
        {
            return Bot.GetSpellCountWithoutField() >= 4 && LiveMatinee()
                && !Bot.HasInDeck(CardId.Malabarisme) && !Bot.HasInDeck(CardId.Rehearsal);
        }

        private bool FiendsEffect()
        {
            return Ready() && (!RedundantFiendsSet() || Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Xyz)));
        }

        private bool NewFaceEffect()
        {
            // A face-up post-tribute trigger can have a zero description.
            // Destruction requires at least one other target. Keep the
            // Standby recycle and the placement from the grave independent.
            if (ActivateDescription == Util.GetStringId(CardId.NewFace, 1)
                || ActivateDescription == 0 && Card.Location == CardLocation.SpellZone
                    && Card.IsFaceup() && Duel.Phase != DuelPhase.Standby && AI.SelectingEffectYn)
                return BounceTargets(Enemy.GetSpells()).Any();
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Matinee, 2) && LiveMatinee()
                && Bot.GetSpellCountWithoutField() >= 4
                && !Bot.Hand.Any(c => (c.IsSpell() || c.IsTrap()) && c.Id != CardId.Matinee))
                return false;
            return base.OnSelectYesNo(desc);
        }

        private bool LastBianco()
        {
            return Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.Bianco, faceUp: true);
        }

        private bool SoireeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Hand(CardId.Bianco) && !TributePending() && !LastBianco()
                    && !Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Bianco));
            if (Respond() && Duel.LastChainTargets.Contains(Card)) return true;
            if (BodiesPending() || Hand(CardId.Bianco) && ReadyReleases()) return false;
            // Keep the two branches available until we can also use the graveyard
            // Tribute Summon. Choose between the search and extra bodies with the current field in view.
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            return Duel.Player == 1 || !Field(CardId.Bianco);
        }

        private bool FinaleEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return (Duel.Player == 1 || IsIdleOffer() || Duel.LastChainTargets.Contains(Card))
                    && DefaultCheckWhetherBotCanSearch() && (Field(CardId.Cappello) || Field(CardId.Meteor)
                    || Field(CardId.Fiends) || Field(CardId.Diabolo) || Hand(CardId.Flair));
            return Enemy.GetFaceupMonsters().Any() || Enemy.GetSpells().Any(c => c.IsFaceup());
        }

        private bool RehearsalEffect()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (!Hand(CardId.Flair) || !Field(CardId.Bianco)) return false;
                if (Field(CardId.Diabolo)) return true;
                // Fiends has a Rank and cannot pay a Ritual's Level. Keep Meteor
                // for a Tribute Summon when Soiree is already available.
                if (Bot.HasInSpellZone(CardId.Soiree) && Field(CardId.Meteor)) return false;
                return (Field(CardId.Cappello) || Field(CardId.Meteor))
                    && (Duel.MainPhase == null
                        || !Duel.MainPhase.ActivableCards.Any(c => c != null && c.IsCode(CardId.Matinee)));
            }
            return Searchable(CardId.Bianco) && (Bot.Hand.Any(c => c.IsMonster()) || Bot.GetMonsterCount() > 0);
        }

        public override int OnSelectOption(IList<int> options)
        {
            if (options.Contains(Util.GetStringId(CardId.Fiends, 1)) && RedundantFiendsSet())
                return options.IndexOf(Util.GetStringId(CardId.Fiends, 1));
            // The tribute triggers have two branches. Match descriptions, since the
            // core removes an unavailable branch instead of reserving its index.
            int[] preferred =
            {
                Util.GetStringId(CardId.Poissonniere, 3), Util.GetStringId(CardId.Cappello, 3), Util.GetStringId(CardId.Fiends, 2),
                Util.GetStringId(CardId.Meteor, 2), Util.GetStringId(CardId.Diabolo, 2),
                Util.GetStringId(CardId.Flair, 3), Util.GetStringId(CardId.Soiree, Hand(CardId.Bianco) ? 2 : 3),
                Util.GetStringId(CardId.Bianco, Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && !c.IsCode(CardId.Couverture)) ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc)) return options.IndexOf(desc);
            return base.OnSelectOption(options);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Rehearsal) && sum == 1 && !exactEqual
                && mandatoryCards.Count == 0)
            {
                IList<ClientCard> selected = SelectPlan(CardId.Rehearsal, cards, 1, 1, HintMsg.Release);
                return MarkPayment(selected ?? Prefer(cards, 1, 1, CardId.Diabolo, CardId.Cappello, CardId.Meteor));
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_committed != null && _committed.Kind == ExecutorType.Summon && _committed.Id == CardId.Bianco)
            {
                Step play = _committed;
                List<ClientCard> pair = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                    && (c.Id == play.Payment && c.Sequence == play.Zone
                        || c.Id == play.Partner && c.Sequence == play.OtherZone)).ToList();
                if (pair.Count == (play.Partner == 0 ? 1 : 2))
                {
                    IList<ClientCard> selected = AI.FindTributeSelection(pair, min, max, true);
                    if (selected != null && selected.Count == pair.Count)
                        return MarkPayment(selected);
                }
                Drop(true);
            }
            int[] triggers = { CardId.Meteor, Field(CardId.Matinee) ? CardId.Diabolo : CardId.Fiends, CardId.Diabolo, CardId.Fiends, CardId.Kuriboh, CardId.Cappello, CardId.Flair };
            List<ClientCard> ordered = cards.Where(c => c.Controller == 0)
                .OrderBy(c => triggers.Contains(c.Id) ? Array.IndexOf(triggers, c.Id) : triggers.Length)
                .ThenBy(c => c.Attack).ToList();
            return MarkPayment(AI.FindTributeSelection(ordered, min, max));
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            IList<ClientCard> selected = SelectPlan(source, cards, min, max, hint);
            if (selected != null)
                return selected;
            if (source == CardId.Malabarisme && RouteLink().HasLocation(CardLocation.Grave))
            {
                if (hint == HintMsg.Release || hint == HintMsg.Tribute)
                {
                    ClientCard cost = BouncePayments(cards).FirstOrDefault();
                    if (cost != null && min <= 1 && max >= 1)
                        return new[] { cost };
                }
                if (hint == HintMsg.ReturnToHand && min <= 1 && max >= 1)
                {
                    var choices = BounceTargets(cards).ToList();
                    ClientCard target = _committed != null && _committed.Id == source
                        ? choices.FirstOrDefault(c => c.Location == _committed.TargetLocation
                            && c.Sequence == _committed.TargetZone) : null;
                    if (target == null) target = choices.FirstOrDefault();
                    if (target != null) return new[] { target };
                }
            }
            if (source == CardId.Cuisine)
            {
                if (RouteLink().HasLocation(CardLocation.Grave))
                    return cards.Where(c => c.Controller == 0 && c.IsFaceup() && c.IsAttack())
                        .OrderByDescending(c => c.Attack).Take(min).ToList();
                // The first selection goes to our field, the second to the opponent.
                return hint == Util.GetStringId(CardId.Cuisine, 3) ? Prefer(cards, min, max, CardId.Couverture)
                    : Prefer(cards, min, max, CardId.Poissonniere, CardId.Couverture);
            }
            if (source == CardId.Poissonniere)
                return Prefer(cards, min, max, CardId.Flair);
            if (source == CardId.Cappello)
                return hint == HintMsg.ToGrave ? Prefer(cards, min, max, CardId.Finale, CardId.NewFace)
                    : Prefer(cards, min, max, CardId.Fiends, CardId.Meteor, CardId.Diabolo);
            if (source == CardId.Finale && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Rehearsal) ? CardId.Bianco : CardId.Flair, CardId.Cappello, CardId.Bianco);
            if (source == CardId.Flair && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Rehearsal) ? CardId.Cappello : CardId.Rehearsal, CardId.Malabarisme, CardId.Matinee);
            if (source == CardId.Flair && hint == HintMsg.Discard)
            {
                if (Bot.HasInMonstersZone(CardId.Poissonniere) && Hand(CardId.Rehearsal) && Bot.HasInExtra(CardId.Meteor)
                    && cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Flair)))
                    return Prefer(cards, min, max, CardId.Flair);
                // With Fiends in play it can pay Rehearsal. Otherwise retain Flair
                // as the release in hand and pitch a duplicate or graveyard utility.
                List<ClientCard> costs = cards.Where(c => c.Controller == 0)
                    .OrderBy(c => c.IsCode(CardId.Rehearsal)).ThenBy(c => !Field(CardId.Fiends) && c.IsCode(CardId.Flair))
                    .ThenByDescending(c => c.IsCode(CardId.NewFace, CardId.Finale, CardId.Soiree))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return costs.Count == min ? costs : null;
            }
            if (source == CardId.Rehearsal && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Bianco, Hand(CardId.Malabarisme) ? CardId.Matinee : CardId.Malabarisme, CardId.Soiree);
            if (source == CardId.Rehearsal && RouteLink().HasLocation(CardLocation.Grave))
                return Prefer(cards, min, max, CardId.Diabolo, CardId.Flair, CardId.Cappello, CardId.Meteor);
            if (source == CardId.Rehearsal && Bot.HasInMonstersZone(CardId.Poissonniere)
                && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Poissonniere)))
                return Prefer(cards, min, max, CardId.Poissonniere);
            // Keep Flair in hand for Rehearsal's Ritual effect when an extra monster
            // can pay the first release. Fiends and Poissonniere have better triggers.
            if (source == CardId.Rehearsal && Hand(CardId.Flair) && !Field(CardId.Fiends)
                && (hint == HintMsg.Release || hint == HintMsg.Tribute) && min == 1 && max >= 1)
            {
                ClientCard spare = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && c.IsMonster() && !c.IsCode(CardId.Flair, CardId.Bianco, CardId.Cappello))
                    .OrderByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).ThenBy(c => c.Attack).FirstOrDefault();
                if (spare != null) return new[] { spare };
            }
            if (source == CardId.Rehearsal || (source == CardId.Finale && hint != HintMsg.Destroy && hint != HintMsg.Discard))
                return Prefer(cards, min, max, CardId.Fiends, CardId.Cappello, CardId.Diabolo, CardId.Meteor, CardId.Flair);
            if (source == CardId.Fiends)
                return Prefer(cards, min, max, Field(CardId.Matinee) || Hand(CardId.Matinee) ? CardId.Malabarisme : CardId.Matinee, CardId.Rehearsal);
            if (source == CardId.Diabolo)
                return Prefer(cards, min, max, CardId.Soiree, CardId.Finale, CardId.NewFace);
            if (source == CardId.Matinee)
            {
                // Only the optional set after drawing can select from our hand.
                if (hint == HintMsg.Set || Duel.Phase == DuelPhase.End && cards.All(c => c.Location == CardLocation.Hand))
                {
                    var useful = cards.Where(c => c.Controller == 0 && c.Id != CardId.Matinee).ToList();
                    if (useful.Count >= min)
                        return Prefer(useful, min, max, CardId.Soiree, CardId.Finale, CardId.Malabarisme)
                            ?? useful.Take(min).ToList();
                    return null;
                }
                // After Diabolo has set Soiree, prepare Meteor for the next Tribute Summon.
                if (Field(CardId.Bianco) && Grave(CardId.Diabolo) && Bot.HasInSpellZone(CardId.Soiree))
                    return Prefer(cards, min, max, CardId.Meteor, CardId.Fiends, CardId.Diabolo);
                return Prefer(cards, min, max, Field(CardId.Bianco) ? CardId.Diabolo : CardId.Flair, CardId.Fiends, CardId.Meteor);
            }
            if ((source == CardId.Malabarisme || source == CardId.Soiree) && hint == HintMsg.SpSummon)
            {
                int count = Math.Min(2, Math.Min(cards.Count, max));
                // SelectSubGroup offers one item at a time. Once the first
                // choice can stand, diversify the tribute types for Matinee.
                int second = Field(CardId.Matinee) || Bot.HasInSpellZone(CardId.Matinee) ? CardId.Diabolo : CardId.Fiends;
                if (min == 0)
                    return Prefer(cards, min, max, second, CardId.Diabolo, CardId.Fiends, CardId.Flair);
                // Without a Flair to recover, Diabolo and Fiends set both back-row pieces.
                if (source == CardId.Malabarisme && Hand(CardId.Bianco) && Grave(CardId.Rehearsal) && !Grave(CardId.Flair)
                    && !Hand(CardId.Flair) && !Bot.HasInSpellZone(CardId.Matinee) && !Hand(CardId.Matinee))
                    return Prefer(cards, Math.Max(min, count), max, CardId.Diabolo, CardId.Fiends, CardId.Meteor, CardId.Flair);
                return Prefer(cards, Math.Max(min, count), max, CardId.Meteor, second, CardId.Diabolo, CardId.Flair);
            }
            if (source == CardId.Meteor)
            {
                if (Field(CardId.Bianco) && HasRitualFollowUp())
                    return Prefer(cards, min, max, CardId.Flair, CardId.Malabarisme, CardId.Rehearsal, CardId.Cappello);
                return Prefer(cards, min, max, CardId.Malabarisme, CardId.Rehearsal, CardId.Cappello, CardId.Flair);
            }
            if (source == CardId.Soiree || (source == CardId.Bianco && hint == HintMsg.Summon))
                return Prefer(cards, min, max, CardId.Bianco, CardId.Cappello);
            if (source == CardId.Bianco || source == CardId.Flair || source == CardId.Malabarisme
                || source == CardId.NewFace || source == CardId.Finale)
                return Threat(cards, min, max);
            return null;
        }
    }
}
