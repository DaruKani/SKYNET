using System;
using System.Diagnostics;
using System.Threading;
using YGOSharp.OCGWrapper;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The host offers Synchros both as monsters
    // and as Continuous Spells. A placement must never count as a material.
    [Deck("Angelechy", "AI_Angelechy")]
    public sealed class AngelechyExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgreSnowRabbit = 59438930; // Ghost Ogre & Snow Rabbit
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int DrollLockBird = 94145021; // Droll & Lock Bird
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos

            // Spell Cards
            public const int Problem = 17782288; // Angelechy Problem
            public const int Opposition = 86457955; // Angelechy Opposition
            public const int Score = 13068112; // Angelechy Strategy Score
            public const int Goods = 35726888; // Foolish Burial Goods
            public const int Terraforming = 73628505; // Terraforming
            public const int Brilliant = 59062857; // Angelechy Brilliant Move
            public const int Endgame = 12845564; // Angelechy Endgame Problem

            // Trap Cards
            public const int E4 = 80565021; // Angelechy Opening to e4
            public const int Disturbance = 54171327; // Angelechy Disturbance
            public const int Verdict = 48340269; // Angelechy Verdict
            public const int Purge = 97045737; // Dominus Purge (Overframe 97045738)
            public const int Impulse = 40366667; // Dominus Impulse (Overframe 40366668)

            // Extra Deck
            public const int Hyperion = 63101468; // Masterflare Hyperion
            public const int AssaultDragon = 73218989; // Black-Winged Assault Dragon
            public const int Castellan = 50284408; // Angelechy Castellan
            public const int Bastion = 28904860; // Angelechy Bastion
            public const int Shatranga = 42410161; // Angelechy Shatranga
            public const int Destrier = 55393975; // Angelechy Destrier
            public const int Enlisted = 81797573; // Angelechy Enlisted
            public const int Seneschal = 86673403; // Angelechy Seneschal
            public const int ChaosAngel = 22850702; // Chaos Angel (Overframe 22850703)
            public const int Kusanagi = 31114334; // Assault Blackwing - Kusanagi the Gathering Storm
            public const int Legatia = 15982593; // Centur-Ion Legatia

            // Other card references
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Kristya = 59509952; // Archlord Kristya
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int Necrovalley = 47355498; // Necrovalley
            public const int IronWall = 30459350; // Imperial Iron Wall
            public const int ChaosMax = 55410871; // Blue-Eyes Chaos MAX Dragon
            public const int Destorbim = 94641726; // Storm-Bane Dragon Destorbim
        }

        private readonly HashSet<int> _started = new HashSet<int>();

        public AngelechyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.MulcharmyFuwalos, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, _CardId.GhostOgreAndSnowRabbit, DefaultGhostOgreAndSnowRabbit);
            AddExecutor(ExecutorType.Activate, _CardId.LockBird, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Purge, () => Respond() && Ready());
            // Impulse from hand locks out our LIGHT monster effects for the duel.
            AddExecutor(ExecutorType.Activate, CardId.Hyperion, () => Ready() && Respond()
                && Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(HyperionTarget));
            AddExecutor(ExecutorType.Activate, CardId.Impulse, () => Respond() && Ready()
                && (Card.Location == CardLocation.SpellZone || Placed(CardId.Castellan) && Pieces() >= 3 && !Body(CardId.Hyperion)));
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error =>
                {
                    _lifetime.Cancel();
                    Drop(false);
                };
            // RouteExecutor registers Terraforming ahead of deck callbacks.
            // Compare that search with the direct no-search openers as well.
            CardExecutor terraform = Executors.FirstOrDefault(e => e.CardId == CardId.Terraforming);
            if (terraform != null)
                Executors.Remove(terraform);
            AddExecutor(ExecutorType.Activate, PlanOffer);
            AddExecutor(ExecutorType.SpSummon, PlanOffer);
            int start = Executors.Count;
            if (terraform != null)
                Executors.Add(terraform);
            AddExecutor(ExecutorType.Activate, CardId.E4, () => Ready() && (Duel.Player == 1 || Card.Location != CardLocation.Hand));
            AddExecutor(ExecutorType.Activate, CardId.Verdict, UseVerdict);
            AddExecutor(ExecutorType.Activate, CardId.Disturbance, Disturb);
            AddExecutor(ExecutorType.Activate, CardId.Endgame, UseEndgame);

            AddExecutor(ExecutorType.Activate, CardId.Destrier, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Castellan, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bastion, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Shatranga, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.ChaosAngel, () => Ready() && HasBanishTarget());
            AddExecutor(ExecutorType.Activate, CardId.Legatia, () => Ready() && Bot.Deck.Count > 0 && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.AssaultDragon, () => Enemy.GetMonsterCount() > Bot.GetMonsterCount() + 1
                && Pieces() < 2);

            AddExecutor(ExecutorType.Activate, CardId.Goods, () => Ready() && CanSendSpell()
                && (Searchable(CardId.Disturbance) || (!Grave(CardId.Verdict) && Bot.HasInDeck(CardId.Verdict) && Field(CardId.Problem))));
            AddExecutor(ExecutorType.Activate, CardId.Problem, UseProblem);
            AddExecutor(ExecutorType.Activate, CardId.Score, () => Card.Location != CardLocation.Grave
                && !(_pairedStarters && Placed(CardId.Destrier) && (Body(CardId.Enlisted) || Body(CardId.Hyperion))
                    && (Hand(CardId.Opposition) || Placed(CardId.Castellan)))
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Opposition, () => Card.Location != CardLocation.Grave
                && Ready() && Bot.HasInExtra(CardId.Seneschal));

            AddExecutor(ExecutorType.SpSummon, CardId.Kusanagi, () => Duel.Turn > 1 && Enemy.GetMonsterCount() > 0 && MakeWith(CardId.Destrier));
            AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel, () => HasBanishTarget() && MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.SpSummon, CardId.Hyperion, () => MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.SpSummon, CardId.Legatia, () => MakeWith(CardId.Shatranga));
            AddExecutor(ExecutorType.SpSummon, CardId.AssaultDragon, () => MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.Activate, CardId.Enlisted, () => Ready() && Enemy.GetMonsters().Any(c =>
                (!c.IsFaceup() || !c.IsCode(CardId.Seneschal)) && Math.Abs(Column(c) - Column(Card)) == 1));
            AddExecutor(ExecutorType.Activate, CardId.Score, () => Card.Location == CardLocation.Grave && Ready() && BreakBoard());
            AddExecutor(ExecutorType.Activate, CardId.Brilliant, () => Ready() && BreakBoard()
                && (Card.Location != CardLocation.Grave || Hand(CardId.Disturbance) || Field(CardId.Problem)));
            AddExecutor(ExecutorType.Activate, CardId.Opposition, () => Card.Location == CardLocation.Grave
                && Ready() && OppositionReturns(Bot.Graveyard.Concat(Bot.Banished)).Count > 0);

            // Four Continuous Spells leave one trap slot. The solo Opposition
            // line needs a second free slot to resolve e4 during the Draw Phase.
            AddExecutor(ExecutorType.SpellSet, CardId.Verdict, () => Pieces() > 0 && !Bot.HasInSpellZone(CardId.Verdict)
                && Bot.GetSpellCountWithoutField() < 5);
            AddExecutor(ExecutorType.SpellSet, CardId.E4, () => Bot.GetSpellCountWithoutField() <= 3 && DefaultSpellSet());
            AddExecutor(ExecutorType.SpellSet, CardId.Impulse, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, CardId.Purge, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, CardId.Disturbance, SpareSlot);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            LimitFallbacks(start);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 1 && (card == null || !card.IsCode(CardId.Seneschal)))
                Drop(true);
            if (player == 0 && card != null)
            {
                // OnChaining fires before GameBehavior appends this link.
                // Its descriptor becomes authoritative at OnChainSolved.
                // Save the origin on this link. Chained removal can move a
                // face-up Trap again without negating its activation.
                if (card.IsCode(CardId.Purge, CardId.Impulse) && _fromHand.Remove(card))
                    _handDominusLinks.Add(Duel.CurrentChainInfo.Count + 1);
                if (card.Id == CardId.Opposition && card.Location == CardLocation.SpellZone)
                    _oppositionLed = !Body(CardId.Enlisted) && !Field(CardId.Problem);
                if (card.Id == CardId.Problem && _committed != null && _committed.Payment != 0
                    && _committed.Id == card.Id)
                {
                    _problemUsed = true;
                    _pairedStarters = Hand(CardId.Opposition) && _committed.Payment != CardId.Opposition;
                }
            }
            if (player == 0 && card != null && card.IsCode(CardId.Score, CardId.Opposition)
                && card.Location != CardLocation.Grave && card.Location != CardLocation.Removed)
                _started.Add(card.Id);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _started.Clear();
            _used.Clear();
            _newScores.Clear();
            _problemUsed = false;
            _discardedTrap = false;
            _oppositionLed = false;
            _discardedDisturbance = false;
            _pairedStarters = false;
            _fromHand.Clear();
            _handDominusLinks.Clear();
            Drop(false);
        }

        #region Angelechy planning

        // A placed monster, an active body, and a Seneschal loan have
        // different uses even when all three have the same printed name.
        private static readonly int[] MainPool =
        {
            CardId.Problem, CardId.Opposition, CardId.Score, CardId.Goods, CardId.Terraforming,
            CardId.Brilliant, CardId.Endgame, CardId.E4, CardId.Disturbance, CardId.Verdict, CardId.Purge,
            CardId.Impulse, CardId.AshBlossomJoyousSpring, CardId.GhostOgreSnowRabbit, CardId.EffectVeiler,
            CardId.DrollLockBird, CardId.MulcharmyFuwalos
        };
        private static readonly int[] PiecesPool =
        {
            CardId.Destrier, CardId.Castellan, CardId.Bastion, CardId.Shatranga, CardId.Enlisted, CardId.Seneschal
        };
        private static readonly int[] Finishers =
        {
            CardId.Hyperion, CardId.AssaultDragon, CardId.ChaosAngel, CardId.Kusanagi, CardId.Legatia
        };
        private static readonly int[] EngineSpells =
        {
            CardId.Problem, CardId.Endgame, CardId.Score, CardId.Opposition, CardId.Brilliant
        };
        private static readonly int[] EngineTraps = { CardId.Verdict, CardId.E4, CardId.Disturbance };
        private static readonly SemaphoreSlim PlannerSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<ClientCard> _loans = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _newScores = new HashSet<ClientCard>();
        private readonly HashSet<int> _used = new HashSet<int>();
        private bool _lightLocked, _darkLocked, _problemUsed, _discardedTrap, _oppositionLed;
        private bool _discardedDisturbance, _pairedStarters;
        private readonly HashSet<ClientCard> _fromHand = new HashSet<ClientCard>();
        private readonly HashSet<int> _handDominusLinks = new HashSet<int>();
        private int _searchCount, _depth, _alternatives, _divergences;
        private Choice _choice;
        private MainPhase _packet;
        private Step _committed;
        private Position _expected;

        private struct Unit
        {
            public int Id, Level, Zone, Attack;
            public bool Active, Tuner, Synchro, Fairy, Loan, FaceUp, Attacking;
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, Removed, Placed, Back;
            public HashSet<int> Used, Negated;
            public List<Unit> Field;
            public Dictionary<int, Unit> Printed;
            public bool Search, Draw, SetBackrow, NoSend, NoSpecial, GraveLock, NoBanish, LightLock, DarkLock, SkillDrain;
            public bool ProblemUsed, DiscardedTrap, OldScore, Battle, Maxx, Fuwalos, OppositionLed, PaidDisturbance, Paired;
            public int Turn, FieldSpell, SpellSpace, EnemyMonsters, EnemyCards, EnemyLife, EnemyPieces, Gift, EnemySlots;
            public int Draws, Tax, Cleared, Cost, Biggest, Attackers, KnownTargets, LostAttacks;
            public int BanishMonsters, BanishSpells;
            public bool LegatiaVictim, LegatiaTargetable;
            public bool BanishTarget { get { return BanishMonsters + BanishSpells > 0; } }
            public bool Room { get { return Field.Count(c => c.Zone < 5) < 5; } }
            public bool Pressure { get { return Maxx || Fuwalos; } }
            public bool Has(int id) { return Field.Any(c => c.Id == id && c.FaceUp); }
            public bool Live(int id) { return Field.Any(c => c.Id == id && c.Active && c.FaceUp); }
            public bool Access(int id) { return FieldSpell == id || Hand.Contains(id) || Back.Contains(id); }
            public bool Fresh(int key) { return !Used.Contains(key) && !Negated.Contains(key); }
            public int Count
            {
                get { return Placed.Count + Field.Count(c => c.FaceUp && PiecesPool.Contains(c.Id)) + EnemyPieces; }
            }
            public Position Copy()
            {
                var copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                copy.Grave = new List<int>(Grave);
                copy.Removed = new List<int>(Removed);
                copy.Placed = new List<int>(Placed);
                copy.Back = new List<int>(Back);
                copy.Field = new List<Unit>(Field);
                copy.Used = new HashSet<int>(Used);
                return copy;
            }
            public bool Match(Position other)
            {
                return Turn == other.Turn && FieldSpell == other.FieldSpell && ProblemUsed == other.ProblemUsed
                    && SpellSpace == other.SpellSpace && Search == other.Search && EnemyCards == other.EnemyCards
                    && BanishMonsters == other.BanishMonsters && BanishSpells == other.BanishSpells
                    && EnemyPieces == other.EnemyPieces && LightLock == other.LightLock && DarkLock == other.DarkLock
                    && Pressure == other.Pressure && NoSend == other.NoSend && GraveLock == other.GraveLock
                    && Field.Count == other.Field.Count && Field.All(c => other.Field.Any(a => a.Id == c.Id
                        && a.Level == c.Level && a.Tuner == c.Tuner && a.Active == c.Active && a.Loan == c.Loan))
                    && Hand.OrderBy(i => i).SequenceEqual(other.Hand.OrderBy(i => i))
                    && Placed.OrderBy(i => i).SequenceEqual(other.Placed.OrderBy(i => i))
                    && Back.OrderBy(i => i).SequenceEqual(other.Back.OrderBy(i => i))
                    && Extra.OrderBy(i => i).SequenceEqual(other.Extra.OrderBy(i => i))
                    && Grave.OrderBy(i => i).SequenceEqual(other.Grave.OrderBy(i => i))
                    && Removed.OrderBy(i => i).SequenceEqual(other.Removed.OrderBy(i => i))
                    && Deck.OrderBy(i => i).SequenceEqual(other.Deck.OrderBy(i => i));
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
            public int Target, Payment, Placement, Borrowed, Usage;
            public CardLocation PaymentLocation;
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
                || Bot.ExtraDeck.Any(c => c == null || !PiecesPool.Contains(c.Id) && !Finishers.Contains(c.Id)))
                return null;
            var s = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = new List<int>(), Field = new List<Unit>(), Printed = new Dictionary<int, Unit>(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Placed = Bot.GetSpells().Where(Piece).Select(c => c.Id).ToList(),
                Back = Bot.SpellZone.Take(5).Where(c => c != null && !Piece(c)).Select(c => c.Id).ToList(),
                SpellSpace = Bot.SpellZone.Take(5).Count(c => c == null),
                FieldSpell = Field(CardId.Problem) ? CardId.Problem : Field(CardId.Endgame) ? CardId.Endgame : 0,
                Turn = Duel.Turn, EnemyLife = Enemy.LifePoints, EnemyCards = Enemy.GetFieldCount(),
                SetBackrow = Enemy.SpellZone.Take(5).Any(c => c != null && c.IsFacedown()),
                EnemyMonsters = Enemy.GetMonsterCount(), EnemySlots = Enemy.MonsterZone.Take(5).Count(c => c == null),
                EnemyPieces = Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece),
                Gift = Enemy.GetFaceupMonsters().Count(c => c.Id == CardId.Seneschal),
                BanishMonsters = Enemy.GetMonsters().Count(BanishTarget),
                BanishSpells = Enemy.GetSpells().Count(BanishTarget),
                Search = DefaultCheckWhetherBotCanSearch(), Draw = DefaultCheckWhetherBotCanDraw(),
                NoSend = !CanSendSpell(), Battle = Duel.MainPhase.CanBattlePhase,
                LightLock = _lightLocked, DarkLock = _darkLocked, ProblemUsed = _problemUsed, DiscardedTrap = _discardedTrap,
                OppositionLed = _oppositionLed, PaidDisturbance = _discardedDisturbance, Paired = _pairedStarters,
                OldScore = Bot.Graveyard.Any(c => c.Id == CardId.Score && !_newScores.Contains(c)),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                GraveLock = Enemy.HasInSpellZone(CardId.Necrovalley, true, true),
                SkillDrain = Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                NoBanish = Enemy.HasInSpellZone(CardId.IronWall, true, true),
                NoSpecial = Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()
                    && c.IsCode(CardId.FossilDyna, CardId.Kristya, CardId.VanityFiend)),
                Negated = new HashSet<int>(), Used = new HashSet<int>(_used)
            };
            foreach (int id in MainPool.Concat(PiecesPool).Concat(Finishers))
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
                    Id = id, Level = data.Level, Attack = data.Attack, Tuner = data.HasType(CardType.Tuner),
                    Synchro = data.HasType(CardType.Synchro), Fairy = data.Race == (int)CardRace.Fairy,
                    FaceUp = true, Attacking = true
                };
            }
            if (Bot.Deck.Count != 0 && s.Deck.Count != Bot.Deck.Count || !s.Printed[CardId.Enlisted].Tuner
                || s.Printed[CardId.Enlisted].Level != 2 || s.Printed[CardId.Bastion].Level != 8)
                return null;
            for (int zone = 0; zone < Bot.MonsterZone.Length; ++zone)
            {
                ClientCard c = Bot.MonsterZone[zone];
                if (c == null)
                    continue;
                s.Field.Add(new Unit
                {
                    Id = c.Id, Level = c.Level, Tuner = c.IsTuner(), Synchro = c.HasType(CardType.Synchro),
                    Zone = zone, Active = !DefaultCheckWhetherCardIsNegated(c), Loan = _loans.Contains(c),
                    FaceUp = c.IsFaceup(), Fairy = Fairy(c), Attack = c.GetAttackPower(), Attacking = c.IsAttack()
                });
            }
            // Legatia destroys a highest-ATK face-up monster without targeting.
            // Obelisk can be destroyed this way. An active Chaos MAX cannot.
            var visible = Enemy.GetFaceupMonsters();
            int highest = visible.Count == 0 ? 0 : visible.Max(c => c.Attack);
            foreach (ClientCard c in visible)
            {
                if (c.Attack == highest && !c.IsCode(CardId.Seneschal)
                    && (!c.IsCode(CardId.ChaosMax) || c.IsDisabled()))
                {
                    s.LegatiaVictim = true;
                    if (BanishTarget(c)) s.LegatiaTargetable = true;
                }
                if (c.IsMonsterDangerous() || c.IsMonsterInvincible())
                    continue;
                int power = Math.Max(0, c.IsAttack() ? c.GetAttackPower() : c.GetDefensePower());
                s.Biggest = Math.Max(s.Biggest, power);
                if (c.IsAttack())
                    ++s.Attackers;
                ++s.KnownTargets;
                s.LostAttacks += power;
            }
            return s;
        }

        private static Step Act(int id, CardLocation from, int offset)
        {
            return new Step(ExecutorType.Activate, id, from, offset < 0 ? 0 : id * 16 + offset)
            {
                Usage = from == CardLocation.Grave ? id + 1 : id
            };
        }

        private static bool SpellTrap(int id)
        {
            return EngineSpells.Contains(id) || EngineTraps.Contains(id) || id == CardId.Goods
                || id == CardId.Terraforming || id == CardId.Purge || id == CardId.Impulse;
        }

        private static bool CanPlace(Position s, int id)
        {
            return s.SpellSpace > 0 && !s.Placed.Contains(id) && s.Extra.Contains(id);
        }

        private static bool CanBanish(Position s, int id)
        {
            return !s.NoBanish && !s.GraveLock && s.Grave.Contains(id) && s.Fresh(id + 1);
        }

        private static int[] PlaceOrder(Position s)
        {
            if (s.Search && !s.Used.Contains(CardId.Destrier + 1))
                return new[] { CardId.Destrier, CardId.Castellan, CardId.Bastion };
            return new[] { CardId.Castellan, CardId.Bastion, CardId.Destrier };
        }

        private static bool LegalFinish(int id, Unit tuner, Unit other)
        {
            if (id == CardId.Hyperion)
                return other.Fairy;
            if (id == CardId.AssaultDragon)
                return tuner.Synchro;
            // The alternate LIGHT/DARK material procedure and other
            // multi-material recipes are left to the actual legal offer.
            return id != CardId.ChaosAngel || PiecesPool.Contains(other.Id);
        }

        private static IEnumerable<Step> Plays(Position s)
        {
            if (!s.NoSpecial)
            {
                foreach (Unit tuner in s.Field.Where(c => c.FaceUp && c.Tuner && c.Level > 0))
                {
                    foreach (Unit body in s.Field.Where(c => c.FaceUp && !c.Tuner && c.Level > 0))
                    {
                        foreach (int id in Finishers)
                        {
                            if (!s.Extra.Contains(id) || s.Printed[id].Level != tuner.Level + body.Level
                                || !LegalFinish(id, tuner, body))
                                continue;
                            yield return new Step(ExecutorType.SpSummon, id, CardLocation.Extra)
                            {
                                Materials = new[] { tuner.Zone, body.Zone }
                            };
                        }
                    }
                }
                if (s.FieldSpell == CardId.Problem && !s.ProblemUsed && s.Room && s.Extra.Contains(CardId.Enlisted)
                    && !s.Negated.Contains(CardId.Problem))
                {
                    foreach (int cost in s.Hand.Distinct().Where(SpellTrap))
                    {
                        foreach (int placement in PlaceOrder(s))
                        {
                            if (!CanPlace(s, placement))
                                continue;
                            Step play = Act(CardId.Problem, CardLocation.SpellZone, -1);
                            play.Usage = 0;
                            play.Payment = cost;
                            play.Placement = placement;
                            yield return play;
                        }
                    }
                }
                if (s.FieldSpell == CardId.Endgame && s.Placed.Count >= 5 && s.Room && s.Fresh(CardId.Endgame + 5))
                {
                    foreach (int piece in s.Extra.Where(PiecesPool.Contains).Distinct().Where(id => id != CardId.Seneschal))
                    {
                        Step play = Act(CardId.Endgame, CardLocation.SpellZone, 5);
                        play.Target = piece;
                        play.Usage = CardId.Endgame + 5;
                        yield return play;
                    }
                }
                if (s.OldScore && CanBanish(s, CardId.Score) && s.Room)
                {
                    foreach (int id in s.Placed)
                    {
                        Step swap = Act(CardId.Score, CardLocation.Grave, 1);
                        swap.Target = id;
                        yield return swap;
                    }
                }
                if (CanBanish(s, CardId.Brilliant) && !s.NoSend && s.Room
                    && !(s.Live(CardId.AssaultDragon) && s.Access(CardId.E4) && !s.Battle && s.EnemyCards <= s.Gift))
                {
                    foreach (int cost in s.Hand.Distinct().Where(c => EngineTraps.Contains(c) || EngineSpells.Contains(c)))
                    {
                        foreach (int piece in new[] { CardId.Shatranga, CardId.Destrier, CardId.Enlisted, CardId.Bastion })
                        {
                            if (!s.Extra.Contains(piece))
                                continue;
                            Step summon = Act(CardId.Brilliant, CardLocation.Grave, 1);
                            summon.Payment = cost;
                            summon.Target = piece;
                            yield return summon;
                        }
                    }
                }
            }
            bool buildForE4 = s.OppositionLed && s.PaidDisturbance && !s.Pressure && s.FieldSpell == CardId.Problem
                && s.Grave.Contains(CardId.Disturbance) && s.Placed.Contains(CardId.Castellan)
                && (s.Has(CardId.AssaultDragon) || s.Has(CardId.Enlisted) && s.Has(CardId.Bastion)
                    && s.Extra.Contains(CardId.AssaultDragon));
            if (s.Search && CanBanish(s, CardId.Disturbance) && !buildForE4)
            {
                foreach (int target in SearchTargets(s, CardId.Disturbance))
                {
                    Step find = Act(CardId.Disturbance, CardLocation.Grave, 1);
                    find.Target = target;
                    yield return find;
                }
            }
            // Once Droll has resolved, keep the first Verdict in the GY
            // until Castellan has sent the second. Shatranga can still take
            // the remaining copy from the GY after the first banishes itself.
            bool waitingForMill = !s.Search && s.Grave.Count(i => i == CardId.Verdict) == 1
                && s.Deck.Contains(CardId.Verdict) && s.Hand.Contains(CardId.Opposition)
                && s.Fresh(CardId.Opposition) && !s.NoSpecial && s.EnemySlots > 0 && s.SpellSpace >= 2
                && s.Extra.Contains(CardId.Seneschal) && CanPlace(s, CardId.Castellan) && s.Fresh(CardId.Castellan + 1);
            if (!s.NoSend && CanBanish(s, CardId.Verdict) && !waitingForMill && (!buildForE4 || s.Has(CardId.AssaultDragon)))
            {
                foreach (int cost in s.Hand.Distinct().Concat(new[] { s.FieldSpell }).Concat(s.Placed).Distinct())
                {
                    if (!EngineSpells.Contains(cost) && !EngineTraps.Contains(cost) && !s.Placed.Contains(cost))
                        continue;
                    foreach (int placement in new[] { CardId.Bastion, CardId.Castellan, CardId.Destrier })
                    {
                        if (!s.Extra.Contains(placement) || s.Placed.Contains(placement)
                            || s.SpellSpace == 0 && !s.Placed.Contains(cost))
                            continue;
                        Step set = Act(CardId.Verdict, CardLocation.Grave, 1);
                        set.Payment = cost;
                        set.PaymentLocation = cost == s.FieldSpell || s.Placed.Contains(cost) ? CardLocation.SpellZone : CardLocation.Hand;
                        set.Placement = placement;
                        yield return set;
                    }
                }
            }
            foreach (int id in s.Hand.Concat(s.Back).Distinct())
            {
                if (!SpellTrap(id) || s.Negated.Contains(id))
                    continue;
                CardLocation from = s.Back.Contains(id) ? CardLocation.SpellZone : CardLocation.Hand;
                if (id == CardId.Problem || id == CardId.Endgame)
                {
                    if (s.FieldSpell == id || id == CardId.Problem && (s.NoSpecial
                        || !s.Hand.Any(i => i != id && SpellTrap(i)) && s.Hand.Count(i => i == id) < 2)
                        || id == CardId.Endgame && s.Placed.Count == 0)
                        continue;
                    Step field = Act(id, from, -1);
                    field.Usage = 0;
                    yield return field;
                    continue;
                }
                if (!s.Fresh(id) || from == CardLocation.Hand && s.SpellSpace <= 0)
                    continue;
                if (id == CardId.Goods && !s.NoSend)
                {
                    foreach (int target in new[] { CardId.Disturbance, CardId.Verdict, CardId.Brilliant })
                    {
                        if (!s.Deck.Contains(target) || !s.Fresh(target + 1) || s.Grave.Contains(target))
                            continue;
                        Step send = Act(id, from, -1);
                        send.Target = target;
                        yield return send;
                    }
                }
                if (id == CardId.Score && s.Paired && (s.Has(CardId.Enlisted) || s.Has(CardId.Hyperion)) && s.Placed.Contains(CardId.Destrier)
                    && (s.Hand.Contains(CardId.Opposition) || s.Placed.Contains(CardId.Castellan)))
                    continue;
                if ((id == CardId.Score || id == CardId.Terraforming) && s.Search)
                {
                    foreach (int target in SearchTargets(s, id))
                    {
                        Step find = Act(id, from, id == CardId.Score ? 0 : -1);
                        find.Target = target;
                        yield return find;
                    }
                }
                if (id == CardId.Opposition && !s.NoSpecial && s.EnemySlots > 0 && s.Extra.Contains(CardId.Seneschal)
                    && !s.Placed.Contains(CardId.Seneschal) && s.SpellSpace >= (from == CardLocation.Hand ? 2 : 1))
                {
                    foreach (int placement in PlaceOrder(s))
                    {
                        if (!CanPlace(s, placement))
                            continue;
                        foreach (int borrowed in new[] { CardId.Bastion, CardId.Destrier, CardId.Shatranga, 0 })
                        {
                            if (borrowed != 0 && (!s.Room || !s.Extra.Contains(borrowed)
                                || placement == borrowed && s.Extra.Count(i => i == borrowed) < 2))
                                continue;
                            Step gift = Act(id, from, 0);
                            gift.Placement = placement;
                            gift.Borrowed = borrowed;
                            yield return gift;
                        }
                    }
                }
                if (id == CardId.Brilliant && !s.NoSpecial && s.Room
                    && !(s.Live(CardId.AssaultDragon) && s.Access(CardId.E4) && !s.Battle && s.EnemyCards <= s.Gift))
                {
                    foreach (int piece in s.Placed)
                    {
                        Step swap = Act(id, from, 0);
                        swap.Target = piece;
                        yield return swap;
                    }
                }
            }
        }

        private static IEnumerable<int> SearchTargets(Position s, int source)
        {
            int[] targets = source == CardId.Terraforming ? new[] { CardId.Problem, CardId.Endgame }
                : new[] { CardId.Opposition, CardId.Problem, CardId.Endgame, CardId.Verdict, CardId.E4, CardId.Brilliant };
            foreach (int target in targets)
            {
                if (s.Deck.Contains(target) && !s.Access(target) && (target != CardId.Opposition || s.Fresh(target)))
                    yield return target;
            }
        }

        private static void Send(Position s, int id)
        {
            (s.NoSend ? s.Removed : s.Grave).Add(id);
        }

        private static bool Add(Position s, Step p, int source, int target, bool fromGrave = false)
        {
            if (fromGrave ? s.GraveLock : !s.Search)
                return false;
            if (!(fromGrave ? s.Grave : s.Deck).Remove(target))
                return false;
            s.Hand.Add(target);
            p.Pick(source, HintMsg.AddToHand, target, fromGrave ? CardLocation.Grave : CardLocation.Deck);
            return true;
        }

        private static int DestrierSearch(Position s)
        {
            bool spare = s.Hand.Any(SpellTrap);
            if (!s.Has(CardId.Enlisted) && s.FieldSpell != CardId.Problem && !s.Hand.Contains(CardId.Problem)
                && spare && s.Deck.Contains(CardId.Problem))
                return CardId.Problem;
            bool needOpposition = s.Fresh(CardId.Opposition) && !s.Hand.Contains(CardId.Opposition)
                && s.Extra.Contains(CardId.Seneschal) && s.Deck.Contains(CardId.Opposition);
            // With a trap already in the GY, add the second starter directly.
            // A live Disturbance instead supplies it and keeps Score available.
            if (needOpposition && (s.DiscardedTrap && !CanBanish(s, CardId.Disturbance)
                || !s.Deck.Contains(CardId.Score) || s.Hand.Contains(CardId.Score) || !s.Fresh(CardId.Score)))
                return CardId.Opposition;
            if (s.Fresh(CardId.Score) && !s.Hand.Contains(CardId.Score) && s.Deck.Contains(CardId.Score))
                return CardId.Score;
            return needOpposition ? CardId.Opposition : SearchTargets(s, CardId.Destrier)
                .FirstOrDefault(i => EngineSpells.Contains(i));
        }

        private static bool Place(Position s, Step play, int source, int id)
        {
            if (!CanPlace(s, id) || !s.Extra.Remove(id))
                return false;
            s.Placed.Add(id);
            --s.SpellSpace;
            play.Pick(source, source == CardId.Opposition ? HintMsg.Select : HintMsg.ToField, id, CardLocation.Extra);
            if (!s.Fresh(id + 1) || s.Negated.Contains(id))
                return true;
            if (id == CardId.Destrier && s.Search && Add(s, play, id, DestrierSearch(s)))
                s.Used.Add(id + 1);
            if (id == CardId.Castellan && !s.NoSend)
            {
                int send = (!s.Grave.Contains(CardId.Verdict) || !s.Search) && s.Fresh(CardId.Verdict + 1)
                    ? CardId.Verdict : CardId.Disturbance;
                if (s.Deck.Remove(send))
                {
                    play.Pick(id, HintMsg.ToGrave, send, CardLocation.Deck);
                    Send(s, send);
                    s.Used.Add(id + 1);
                }
            }
            if (id == CardId.Bastion && CanPlace(s, CardId.Shatranga))
            {
                s.Used.Add(id + 1);
                return Place(s, play, id, CardId.Shatranga);
            }
            if (id == CardId.Shatranga)
            {
                // Opposition still needs a placement. e4 needs both its own
                // activation slot and a free slot after that placement.
                bool reserve = s.Fresh(CardId.Opposition) && s.Access(CardId.Opposition)
                    && s.Extra.Contains(CardId.Seneschal) && s.EnemySlots > 0;
                bool opening = s.SpellSpace > (reserve ? 2 : 1) && !s.Access(CardId.E4)
                    && (!s.Has(CardId.Enlisted) || !s.Placed.Contains(CardId.Castellan));
                foreach (int target in opening ? new[] { CardId.E4, CardId.Verdict, CardId.Disturbance } : EngineTraps)
                {
                    if (!s.Access(target) && (Add(s, play, id, target, true) || Add(s, play, id, target)))
                    {
                        s.Used.Add(id + 1);
                        break;
                    }
                }
            }
            return true;
        }

        private static bool Summon(Position s, Step play, int source, int id, bool borrowed = false)
        {
            if (s.NoSpecial || !s.Room || !s.Extra.Remove(id))
                return false;
            Unit unit = s.Printed[id];
            unit.Zone = Enumerable.Range(0, 5).FirstOrDefault(z => !s.Field.Any(c => c.Zone == z));
            unit.Loan = borrowed;
            unit.Active = !borrowed && !s.SkillDrain && !s.Negated.Contains(id);
            if (source != 0)
                play.Pick(source, HintMsg.SpSummon, id, CardLocation.Extra);
            if (s.Maxx) ++s.Tax;
            if (s.Fuwalos) ++s.Tax;
            if (id == CardId.Enlisted)
                unit.Attacking = false;
            // The material ATK gain, all-target attacks and piercing do not
            // activate, so the DARK activation restriction does not apply.
            if (id == CardId.Kusanagi && unit.Active && source == 0)
                unit.Attack += play.Payment;
            s.Field.Add(unit);
            if (unit.Active && id == CardId.Legatia && s.Draw && !s.LightLock && s.Deck.Count > 1)
            {
                ++s.Draws;
                if (s.LegatiaVictim && s.EnemyMonsters > s.Gift)
                {
                    --s.EnemyMonsters;
                    --s.EnemyCards;
                    if (s.LegatiaTargetable && s.BanishMonsters > 0) --s.BanishMonsters;
                    s.LegatiaVictim = false;
                    ++s.Cleared;
                }
            }
            if (unit.Active && id == CardId.ChaosAngel && !s.DarkLock && !s.NoBanish && s.BanishTarget)
            {
                ++s.Cleared;
                --s.EnemyCards;
                // A legal backrow target does not clear a protected blocker.
                if (s.BanishMonsters > 0)
                {
                    --s.BanishMonsters;
                    --s.EnemyMonsters;
                    if (s.LegatiaTargetable) s.LegatiaVictim = false;
                }
                else
                    --s.BanishSpells;
            }
            return true;
        }

        private static Position Resolve(Position root, Step play)
        {
            Position s = root.Copy();
            int id = play.Id;
            if (play.Usage > 0 && !s.Used.Add(play.Usage))
                return null;
            if (play.Kind == ExecutorType.SpSummon)
            {
                var pair = s.Field.Where(c => play.Materials.Contains(c.Zone)).ToList();
                if (pair.Count != 2 || pair.Count(c => c.Tuner) != 1
                    || pair.Sum(c => c.Level) != s.Printed[id].Level)
                    return null;
                foreach (Unit body in pair)
                {
                    if (body.Synchro && s.Printed.ContainsKey(body.Id))
                        play.Payment += s.Printed[body.Id].Attack;
                    s.Field.Remove(body);
                    if (body.Loan)
                        s.Extra.Add(body.Id);
                    else
                        Send(s, body.Id);
                }
                return Summon(s, play, 0, id) ? s : null;
            }
            if (play.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id))
                    return null;
                s.Removed.Add(id);
                if (id == CardId.Disturbance)
                    return Add(s, play, id, play.Target) ? s : null;
                if (id == CardId.Verdict)
                {
                    if (play.PaymentLocation == CardLocation.Hand)
                    {
                        if (!s.Hand.Remove(play.Payment))
                            return null;
                    }
                    else if (s.FieldSpell == play.Payment)
                        s.FieldSpell = 0;
                    else if (s.Placed.Remove(play.Payment))
                        ++s.SpellSpace;
                    else
                        return null;
                    Send(s, play.Payment);
                    play.Pick(id, HintMsg.ToGrave, play.Payment, play.PaymentLocation);
                    return Place(s, play, id, play.Placement) ? s : null;
                }
                if (id == CardId.Brilliant)
                {
                    if (!s.Hand.Remove(play.Payment))
                        return null;
                    play.Pick(id, HintMsg.ToGrave, play.Payment, CardLocation.Hand);
                    Send(s, play.Payment);
                    return Summon(s, play, id, play.Target) ? s : null;
                }
            }
            else if (id == CardId.Problem && play.From == CardLocation.SpellZone && play.Payment != 0)
            {
                if (!s.Hand.Remove(play.Payment))
                    return null;
                s.DiscardedTrap = EngineTraps.Contains(play.Payment);
                s.PaidDisturbance = play.Payment == CardId.Disturbance;
                s.Paired = s.Hand.Contains(CardId.Opposition);
                s.ProblemUsed = true;
                play.Pick(id, HintMsg.Discard, play.Payment, CardLocation.Hand);
                Send(s, play.Payment);
                if (play.Payment == CardId.Opposition && !s.Hand.Contains(CardId.Opposition)
                    && s.Extra.Contains(CardId.Seneschal))
                    s.Cost += 45;
                if (!Summon(s, play, id, CardId.Enlisted) || !Place(s, play, id, play.Placement))
                    return null;
                return s;
            }
            else if (id == CardId.Endgame && play.From == CardLocation.SpellZone && play.Target != 0)
                return Summon(s, play, id, play.Target) ? s : null;
            else
            {
                if (!(play.From == CardLocation.Hand ? s.Hand : s.Back).Remove(id))
                    return null;
                if (play.From == CardLocation.SpellZone)
                    ++s.SpellSpace;
                if (id == CardId.Problem || id == CardId.Endgame)
                {
                    if (s.FieldSpell != 0)
                        Send(s, s.FieldSpell);
                    s.FieldSpell = id;
                    s.ProblemUsed = false;
                    return s;
                }
                Send(s, id);
                if (id == CardId.Score || id == CardId.Terraforming)
                    return Add(s, play, id, play.Target) ? s : null;
                if (id == CardId.Goods)
                {
                    if (!s.Deck.Remove(play.Target))
                        return null;
                    play.Pick(id, HintMsg.ToGrave, play.Target, CardLocation.Deck);
                    Send(s, play.Target);
                    return s;
                }
                if (id == CardId.Opposition)
                {
                    if (!s.Extra.Remove(CardId.Seneschal) || s.EnemySlots < 1)
                        return null;
                    s.OppositionLed = !s.Has(CardId.Enlisted) && s.FieldSpell != CardId.Problem;
                    ++s.EnemyPieces;
                    ++s.EnemyCards;
                    ++s.EnemyMonsters;
                    ++s.Gift;
                    ++s.KnownTargets; // Seneschal enters in Defense Position with 0 DEF.
                    --s.EnemySlots;
                    if (s.Maxx) ++s.Tax;
                    if (s.Fuwalos) ++s.Tax;
                    play.Pick(id, HintMsg.Select, CardId.Seneschal, CardLocation.Extra);
                    if (!Place(s, play, id, play.Placement))
                        return null;
                    play.Pick(id, HintMsg.SpSummon, CardId.Seneschal, CardLocation.Extra);
                    if (play.Borrowed != 0 && !Summon(s, play, CardId.Seneschal, play.Borrowed, true))
                        return null;
                    return s;
                }
            }
            if (!s.Placed.Remove(play.Target))
                return null;
            s.Extra.Add(play.Target);
            ++s.SpellSpace;
            play.Pick(id, HintMsg.ToDeck, play.Target, CardLocation.SpellZone);
            return Summon(s, play, 0, play.Target) ? s : null;
        }

        private static bool HasFairy(Position s)
        {
            return s.Hand.Any(i => s.Printed.ContainsKey(i) && s.Printed[i].Fairy)
                || !s.GraveLock && s.Grave.Any(i => s.Printed.ContainsKey(i) && s.Printed[i].Fairy);
        }

        private static int Evaluate(Position s)
        {
            int value = 6 * s.Hand.Count + 13 * s.Draws - s.Cost + 44 * s.Cleared;
            bool verdict = s.Access(CardId.Verdict) && (s.SpellSpace > 0 || s.Back.Contains(CardId.Verdict));
            if (s.Placed.Contains(CardId.Castellan))
                value += 34;
            if (s.Placed.Contains(CardId.Bastion))
                value += s.Placed.Count > 1 ? 34 : 11;
            if (s.Placed.Contains(CardId.Shatranga))
                value += 42;
            if (s.Placed.Contains(CardId.Destrier))
                value += s.EnemyLife <= 1500 ? 34 : 19;
            if (s.FieldSpell == CardId.Endgame)
                value += (s.Placed.Count > 0 && s.Draw && s.Deck.Count > 3 ? 9 : 0) + (s.Placed.Count >= 4 ? 65 : 0);
            if (s.FieldSpell == CardId.Problem)
                value += s.ProblemUsed ? 4 : 9;
            if (verdict && s.Count > 0)
                value += s.Count >= 5 && !s.NoBanish ? 108 : 35;
            if (s.Access(CardId.E4) && s.SpellSpace >= (s.Back.Contains(CardId.E4) ? 1 : 2)
                && s.Field.All(c => c.Zone < 5) && !s.NoSpecial)
                value += 43;
            if (s.Hand.Contains(CardId.Disturbance) && s.Has(CardId.Enlisted))
                value += 9;
            if (s.Live(CardId.Hyperion) && !s.NoBanish && !s.LightLock && HasFairy(s))
                value += 84;
            if (s.Live(CardId.AssaultDragon))
                value += s.Placed.Contains(CardId.Destrier) ? 68 : 40;
            if (s.Live(CardId.ChaosAngel))
                value += s.EnemyCards > 0 ? 49 : 23;
            if (s.Live(CardId.Legatia))
                value += 23;
            if (s.Live(CardId.Kusanagi) && s.EnemyMonsters > 0)
                value += 38;
            int damage = 0;
            foreach (Unit unit in s.Field)
            {
                if (!unit.FaceUp)
                    continue;
                value += unit.Active ? 5 + Math.Min(10, Math.Max(0, unit.Attack) / 400) : 3;
                if (!s.Battle || !unit.Attacking)
                    continue;
                if (unit.Id == CardId.Kusanagi && unit.Active && s.EnemyMonsters != 0)
                {
                    if (s.Cleared == 0 && s.EnemyMonsters == s.KnownTargets && unit.Attack > s.Biggest)
                        damage += Math.Max(0, unit.Attack * s.EnemyMonsters - s.LostAttacks);
                    else
                        value += unit.Attack / 110;
                }
                else if (s.EnemyMonsters == 0)
                    damage += Math.Max(0, unit.Attack);
                else if (s.EnemyMonsters == 1 && s.Attackers == 1)
                    damage += Math.Max(0, unit.Attack - s.Biggest);
            }
            if (damage > 0)
                value += damage >= s.EnemyLife ? 2500 : Math.Min(66, damage / 160);
            if (s.EnemyCards > s.Gift && s.Battle && s.Field.Count(c => c.Attacking) >= 2)
                value += 37;
            return value - s.Tax * (s.Maxx ? 60 : 39);
        }

        private static int Timing(Position s, Step p)
        {
            int id = p.Id;
            if (id == CardId.Problem && p.Payment == 0 && s.Field.Count == 0)
            {
                bool spare = s.Hand.Any(i => i != CardId.Problem && i != CardId.Opposition && SpellTrap(i));
                if (spare || s.Hand.Count(i => i == CardId.Problem) >= 2)
                    return s.Hand.Contains(CardId.Opposition) ? 225 : 110;
                // The Field Spell can draw a response before any discard.
                // Keep the only other spell intact until we see that result.
                if (s.Hand.Contains(CardId.Opposition))
                    return s.SetBackrow && s.EnemyMonsters > s.Gift && s.FieldSpell == 0
                        && s.Fresh(CardId.Opposition) && s.Extra.Contains(CardId.Seneschal)
                        && s.EnemySlots > 0 && s.SpellSpace >= 2 ? 305 : -70;
            }
            if (id == CardId.Problem && p.Payment != 0)
            {
                bool first = !s.Placed.Contains(CardId.Destrier) && s.Search && s.Fresh(CardId.Destrier + 1);
                int bonus = first && p.Placement == CardId.Destrier || !first && p.Placement == CardId.Castellan ? 116 : 0;
                if (s.Hand.Contains(CardId.Opposition) && p.Payment != CardId.Opposition)
                    bonus += 148;
                if (p.Payment == CardId.Disturbance || p.Payment == CardId.Verdict)
                    bonus += 74;
                else if (p.Payment == CardId.E4 || p.Payment == CardId.Impulse)
                    bonus += 34;
                return bonus;
            }
            if (id == CardId.Opposition)
            {
                bool otherSpell = s.Hand.Any(i => i != CardId.Opposition && SpellTrap(i));
                bool refill = !otherSpell && s.FieldSpell == CardId.Problem && !s.ProblemUsed
                    && s.Search && s.Fresh(CardId.Destrier + 1) && CanPlace(s, CardId.Destrier)
                    && s.Extra.Contains(CardId.Enlisted) && s.Deck.Contains(CardId.Score);
                bool starter = !s.Has(CardId.Enlisted) && (s.FieldSpell != CardId.Problem || refill);
                bool solo = starter && !otherSpell && !refill;
                int bonus = p.Placement == (solo ? CardId.Bastion : starter && s.Search ? CardId.Destrier : CardId.Castellan)
                    ? 88 : 0;
                if (starter && !solo && p.Placement == CardId.Destrier && s.Search && !s.Hand.Contains(CardId.Problem))
                    bonus += 108;
                if (p.Borrowed == 0 && s.Pressure)
                    bonus += 106;
                if (p.Borrowed == CardId.Bastion && !s.Pressure)
                    bonus += 37;
                if (p.Borrowed == CardId.Destrier && s.Battle && s.EnemyMonsters > s.Gift)
                    bonus += 129;
                return bonus;
            }
            if (id == CardId.Goods && p.Target == CardId.Verdict && s.Pressure
                && s.Hand.Any(i => EngineSpells.Contains(i) || EngineTraps.Contains(i)))
                return 130;
            if (id == CardId.Goods && p.Target == CardId.Disturbance && s.Search)
                return 52;
            if (id == CardId.Score || id == CardId.Disturbance)
            {
                if (p.Target == CardId.Brilliant && s.Has(CardId.AssaultDragon) && s.FieldSpell == CardId.Problem
                    && s.Placed.Count == 3 && s.Access(CardId.E4))
                    return 155;
                if (p.Target == CardId.Opposition && !s.Hand.Contains(CardId.Opposition))
                    return 60;
                if (p.Target == CardId.Endgame && s.Placed.Count >= 3)
                    return 65;
            }
            if (s.OppositionLed && s.PaidDisturbance && s.Grave.Contains(CardId.Disturbance) && !s.Pressure
                && s.FieldSpell == CardId.Problem && s.Placed.Contains(CardId.Castellan))
            {
                if (id == CardId.AssaultDragon && s.Grave.Contains(CardId.Verdict))
                    return 245;
                if (id == CardId.Verdict && p.Placement == CardId.Bastion && p.Payment == CardId.Castellan
                    && s.Has(CardId.AssaultDragon))
                    return 260;
            }
            if (id == CardId.Verdict && p.Payment == CardId.Problem && p.Placement == CardId.Bastion)
                return s.DiscardedTrap && s.Hand.Contains(CardId.Opposition) ? 196 : 97;
            if (id == CardId.Hyperion && !s.LightLock && !s.NoBanish && !s.NoSend && !s.GraveLock && !s.Pressure)
                return 61;
            if (id == CardId.Kusanagi && s.Battle && s.EnemyMonsters > s.Gift)
                return 145;
            if (id == CardId.ChaosAngel && s.BanishTarget && !s.NoBanish && !s.DarkLock)
                return 59;
            if (id == CardId.AssaultDragon && (s.LightLock || s.GraveLock || s.NoSend || s.NoBanish || s.Hand.Contains(CardId.E4)))
                return 66;
            if (id == CardId.Terraforming && p.Target == CardId.Problem)
                return 20;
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
                if (!DefaultCheckWhetherCardIsNegated(c))
                    offers.Add(new Offer(c, ExecutorType.Activate, main.ActivableDescs[i]));
            }
            return offers;
        }

        private Choice Search(MainPhase main)
        {
            const int limitMs = 225, maxDepth = 14, maxNodes = 680, maxCandidates = 56, width = 8;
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
                var picks = step.Materials.Select(zone => Bot.MonsterZone[zone]).ToList();
                if (picks.Any(c => c == null || c.Controller != 0 || !c.IsFaceup()) || picks.Distinct().Count() != 2
                    || !Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), Card.Level > 0 ? Card.Level : Card.Data.Level, 1, 1, false, false)
                        .Any(pair => pair.Count == 2 && picks.All(pair.Contains)))
                    return false;
                AI.SelectMaterials(picks);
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
                if (old.Type != ExecutorType.Activate && old.Type != ExecutorType.SpSummon)
                    continue;
                Executors[i] = new CardExecutor(old.Type, old.CardId, () =>
                {
                    if (_choice != null && _choice.First == null && _choice.Alternatives > 0
                        && _packet == Duel.MainPhase && IsIdleOffer() && (old.Type == ExecutorType.SpSummon
                            || old.CardId == CardId.Goods || old.CardId == CardId.Terraforming
                            || EngineSpells.Contains(old.CardId) && Card.Location != CardLocation.Grave))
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

        private IList<ClientCard> SelectPlan(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (_committed == null || cards == null || min > 1 || max < 1 || AI.HaveSelectedCards())
                return null;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo() ?? Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 0 && !link.IsActivateCode(CardId.Seneschal))
                return null;
            Intent pending = _committed.Prompts.FirstOrDefault(p => p.Hint == hint && link.IsActivateCode(p.Source));
            if (pending == null)
                return null;
            ClientCard offered = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == pending.Location
                && c.Id == pending.Target);
            if (offered == null)
            {
                Drop(true);
                return null;
            }
            _committed.Prompts.Remove(pending);
            return new[] { offered };
        }

        public override void OnChainEnd()
        {
            _handDominusLinks.Clear();
            base.OnChainEnd();
        }

        public override void OnNewPhase()
        {
            Drop(false);
            _fromHand.Clear();
            _handDominusLinks.Clear();
            base.OnNewPhase();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            if (card != null && previousControler == 0)
            {
                _fromHand.Remove(card);
                if (currentLocation != (int)CardLocation.MonsterZone || currentControler != 0)
                    _loans.Remove(card);
            }
            if (card != null && currentControler == 0)
            {
                if (previousControler == 0 && previousLocation == (int)CardLocation.Hand
                    && currentLocation == (int)CardLocation.SpellZone && card.IsFaceup()
                    && card.IsCode(CardId.Purge, CardId.Impulse))
                    _fromHand.Add(card);
                if (card.Id == CardId.Problem && currentLocation == (int)CardLocation.SpellZone
                    && previousLocation != currentLocation)
                    _problemUsed = false;
                if (card.Id == CardId.Score && currentLocation == (int)CardLocation.Grave)
                    _newScores.Add(card);
                if (previousControler == 0 && currentLocation == (int)CardLocation.Grave && previousLocation == (int)CardLocation.Hand
                    && EngineTraps.Contains(card.Id) && Field(CardId.Problem))
                {
                    _discardedTrap = true;
                    _discardedDisturbance = card.Id == CardId.Disturbance;
                }
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                if (currentLocation == (int)CardLocation.MonsterZone
                    && previousLocation == (int)CardLocation.Extra && resolving != null
                    && resolving.IsActivateCode(CardId.Seneschal))
                    _loans.Add(card);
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
            if (id == CardId.Goods || id == CardId.Terraforming || id == CardId.Score
                || id == CardId.Opposition || id == CardId.Verdict || id == CardId.Disturbance
                || id == CardId.Brilliant || PiecesPool.Contains(id))
                _used.Add(id + (link.ActivateDescription == Util.GetStringId(id, 1) ? 1 : 0));
            if (id == CardId.Endgame && link.ActivateDescription == Util.GetStringId(id, 5))
                _used.Add(id + 5);
            bool handTrap = _handDominusLinks.Remove(chainIndex) || link.ActivateLocation == CardLocation.Hand;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                Drop(true);
                return;
            }
            if (handTrap && link.IsActivateCode(CardId.Impulse))
                _lightLocked = true;
            if (handTrap && link.IsActivateCode(CardId.Purge))
                _darkLocked = true;
        }

        private bool DoubleOpening()
        {
            return Duel.Turn == 1 && Duel.Player == 1 && Duel.Phase == DuelPhase.Standby
                && (Bot.HasInGraveyard(CardId.MulcharmyFuwalos) || Hand(CardId.E4));
        }

        #endregion

        private bool SpareSlot()
        {
            return !Bot.HasInSpellZone(CardId.E4) && Bot.GetSpellCountWithoutField() < 4 && DefaultSpellSet();
        }

        private bool CanSendSpell()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck);
        }

        private static bool Piece(ClientCard c)
        {
            return c.IsFaceup() && c.IsCode(CardId.Enlisted, CardId.Seneschal, CardId.Bastion, CardId.Shatranga, CardId.Destrier, CardId.Castellan);
        }

        private int Pieces()
        {
            return Bot.GetSpells().Count(Piece);
        }

        private bool Placed(int id)
        {
            return Bot.HasInSpellZone(id, faceUp: true);
        }

        private bool Body(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool HasThreat()
        {
            return Enemy.GetMonsters().Any(c => !c.IsFaceup() || !c.IsCode(CardId.Seneschal)) || Enemy.GetSpellCount() > 0;
        }

        private static bool BanishTarget(ClientCard card)
        {
            return card != null && card.Controller == 1
                && (card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone)
                && (!card.IsFaceup() || !card.IsCode(CardId.Seneschal))
                && !(card.Location == CardLocation.MonsterZone && card.IsFaceup()
                    && card.IsCode(CardId.Destorbim) && !card.IsDisabled())
                && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeMonsterTarget();
        }

        private bool HasBanishTarget()
        {
            return Enemy.GetMonsters().Any(BanishTarget) || Enemy.GetSpells().Any(BanishTarget);
        }

        private bool HyperionTarget(ClientCard card)
        {
            if (!BanishTarget(card)) return false;
            // Banishing a resolving Normal Spell or Trap does not negate it.
            return card.Location != CardLocation.SpellZone || !Duel.CurrentChain.Contains(card)
                || card.HasType(CardType.Field | CardType.Continuous | CardType.Equip | CardType.Pendulum);
        }

        private bool MakeWith(int partner)
        {
            List<ClientCard> bodies = Bot.GetFaceupMonsters();
            ClientCard tuner = bodies.FirstOrDefault(c => c.IsCode(CardId.Enlisted) && c.HasType(CardType.Tuner));
            ClientCard other = bodies.FirstOrDefault(c => c.IsCode(partner));
            if (tuner == null || other == null || tuner.Level + other.Level != Card.Data.Level)
                return false;
            AI.SelectMaterials(new[] { tuner, other }, HintMsg.SynchroMaterial);
            return true;
        }

        // Re-evaluate the remaining half of the two-starter route after each
        // actual search. An attempted Score cannot search again after Ash.
        private int MissingStarter()
        {
            if (!Hand(CardId.Opposition) && !_started.Contains(CardId.Opposition) && Bot.HasInExtra(CardId.Seneschal))
                return CardId.Opposition;
            if (!Field(CardId.Problem) && !Hand(CardId.Problem) && !Body(CardId.Enlisted) && !Placed(CardId.Castellan)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()))
                return CardId.Problem;
            if (!Hand(CardId.Endgame) && !Field(CardId.Endgame) && (Pieces() >= 2 || Field(CardId.Problem)))
                return CardId.Endgame;
            return !Hand(CardId.Verdict) && !Bot.HasInSpellZone(CardId.Verdict) ? CardId.Verdict : CardId.E4;
        }

        private int Placement(int source)
        {
            if (source == CardId.E4)
                return !Placed(CardId.Castellan) ? CardId.Castellan : CardId.Destrier;
            if (source == CardId.Verdict)
                return !Placed(CardId.Bastion) ? CardId.Bastion : CardId.Destrier;
            if (source == CardId.Opposition && !Body(CardId.Enlisted) && !Placed(CardId.Destrier)
                && !Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()) && !Field(CardId.Problem))
                return CardId.Bastion;
            if (!Placed(CardId.Destrier) && !Placed(CardId.Castellan) && DefaultCheckWhetherBotCanSearch())
                return CardId.Destrier;
            return !Placed(CardId.Castellan) ? CardId.Castellan : CardId.Bastion;
        }

        private static bool Fairy(ClientCard card)
        {
            return card != null && (card.HasRace(CardRace.Fairy)
                || card.Race == 0 && card.Data != null && (card.Data.Race & (int)CardRace.Fairy) != 0);
        }

        private List<ClientCard> OppositionReturns(IEnumerable<ClientCard> candidates)
        {
            List<ClientCard> recover = candidates.Where(c => c != null && c.Controller == 0
                && !c.IsCode(CardId.Opposition) && c.HasSetcode(0x1e2)
                && ((c.Location == CardLocation.Grave && c.IsMonster())
                    || (c.Location == CardLocation.Removed && c.IsFaceup())))
                .Distinct().OrderByDescending(c => c.IsMonster()).ToList();

            // Seneschal sends its material back to the Extra Deck. Enlisted can be
            // the only Fairy left to pay Hyperion's banish on the opponent's turn.
            if (Body(CardId.AssaultDragon) && Field(CardId.Problem) && (Hand(CardId.E4) || Bot.HasInSpellZone(CardId.E4)))
                recover = recover.Where(c => c.Id == CardId.Castellan || c.Id == CardId.Verdict).ToList();
            if (Body(CardId.Hyperion) && !Bot.Hand.Any(Fairy)
                && !Bot.Graveyard.Any(c => Fairy(c) && !recover.Contains(c)))
            {
                ClientCard reserve = recover.Where(c => c.Location == CardLocation.Grave && Fairy(c))
                    .OrderByDescending(c => c.IsCode(CardId.Enlisted)).FirstOrDefault();
                if (reserve != null) recover.Remove(reserve);
            }
            return recover;
        }

        private bool UseProblem()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Problem) && !Field(CardId.Endgame)
                    && Bot.Hand.Any(c => c != Card && (c.IsSpell() || c.IsTrap()));
            if (ActivateDescription == Util.GetStringId(CardId.Problem, 0))
                return Pieces() > 0;
            return Bot.HasInExtra(CardId.Enlisted) && !Body(CardId.Enlisted)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool UseEndgame()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Endgame) && !Field(CardId.Problem) && Pieces() > 0;
            return ActivateDescription == Util.GetStringId(CardId.Endgame, 4)
                || ActivateDescription == Util.GetStringId(CardId.Endgame, 5)
                || (Duel.Player == 1 && Duel.Phase == DuelPhase.Standby
                    && Bot.Deck.Count > 3 && DefaultCheckWhetherBotCanDraw());
        }

        private bool PreserveProblem()
        {
            return _oppositionLed && _discardedDisturbance && Duel.Player == 0 && Field(CardId.Problem)
                && Grave(CardId.Disturbance) && Placed(CardId.Castellan)
                && (Body(CardId.AssaultDragon) || Body(CardId.Enlisted) && Body(CardId.Bastion)
                    && Bot.HasInExtra(CardId.AssaultDragon))
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
        }

        private bool Disturb()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return !PreserveProblem() && DefaultCheckWhetherBotCanSearch() && Duel.CurrentChain.Count == 0
                    && (Duel.Player == 0 || !Hand(CardId.E4));
            return Respond() && Body(CardId.Enlisted) && Enemy.GetFaceupMonsters().Count > 0;
        }

        private bool UseVerdict()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (Duel.CurrentChain.Count > 0 || Bot.GetSpellCountWithoutField() >= 5
                    || !Bot.ExtraDeck.Any(c => c != null && c.HasSetcode(0x1e2) && !Placed(c.Id)))
                    return false;
                // Wait out the fast response window after the first add.
                // Otherwise Droll can chain directly to Verdict and strand
                // Shatranga without a trap to retrieve.
                if (Duel.Player == 0 && Hand(CardId.Opposition) && !_started.Contains(CardId.Opposition)
                    && Bot.HasInDeck(CardId.Verdict) && Bot.HasInExtra(CardId.Castellan)
                    && Bot.HasInExtra(CardId.Seneschal) && !Placed(CardId.Castellan)
                    && Bot.GetSpellCountWithoutField() <= 3 && Enemy.GetMonstersInMainZone().Count < 5
                    && (!IsIdleOffer() || !DefaultCheckWhetherBotCanSearch()
                        && Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.Opposition)))
                    return false;
                if (PreserveProblem() && !Body(CardId.AssaultDragon))
                    return false;
                if (Placed(CardId.Bastion))
                    return Body(CardId.Destrier) && !Placed(CardId.Destrier) && Placed(CardId.Castellan);
                if (!Placed(CardId.Castellan) && Hand(CardId.Opposition) && !_started.Contains(CardId.Opposition)
                    && !(_discardedTrap && Body(CardId.Enlisted)))
                    return false;
                // Wait for the second half of Opposition + Problem before
                // sending Problem. On the first e4, free the EMZ instead.
                return (Field(CardId.Problem) && (Body(CardId.Enlisted) || Body(CardId.Destrier) || Placed(CardId.Castellan)))
                    || Hand(CardId.Disturbance) || (Placed(CardId.Castellan) && Hand(CardId.Brilliant));
            }
            if (!HasThreat())
                return false;
            int count = Pieces() + Bot.GetFaceupMonsters().Count(Piece)
                + Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece);
            if (count >= 5)
                return Enemy.GetMonsterCount() >= 2 || Respond() || Duel.Player == 0;
            ClientCard link = Duel.GetCurrentChainCard();
            return count > 0 && ((Respond() && link != null && link.IsFaceup()
                && (link.Location & CardLocation.Onfield) != 0) || (Duel.Player == 0 && Enemy.GetFaceupMonsters().Count > 0));
        }

        private bool BreakBoard()
        {
            return Duel.Player == 0 && HasThreat() && Pieces() > 0 && !Bot.HasInSpellZone(CardId.Verdict);
        }

        private static int Column(ClientCard card)
        {
            int seq = card.Sequence == 5 ? 1 : card.Sequence == 6 ? 3 : card.Sequence;
            return card.Controller == 0 ? seq : 4 - seq;
        }

        private bool PieceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.SpellZone)
            {
                if (Card.IsCode(CardId.Shatranga) && (Grave(CardId.Verdict) || Grave(CardId.E4) || Grave(CardId.Disturbance)))
                    return true;
                if (Card.IsCode(CardId.Destrier, CardId.Shatranga))
                    return DefaultCheckWhetherBotCanSearch();
                return (Card.IsCode(CardId.Castellan) && CanSendSpell()) || (Card.IsCode(CardId.Bastion) && !Placed(CardId.Shatranga));
            }
            // The donated Seneschal counts toward Verdict even on the opposite field.
            bool keepSeneschal = (Hand(CardId.Verdict) || Bot.HasInSpellZone(CardId.Verdict))
                && Pieces() + Bot.GetFaceupMonsters().Count(Piece)
                    + Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece) == 5;
            IEnumerable<ClientCard> monsters = Enemy.GetMonsters().Where(c =>
                !keepSeneschal || !c.IsFaceup() || !c.IsCode(CardId.Seneschal));
            IEnumerable<ClientCard> spells = Enemy.GetSpells().Where(c => c.Sequence < 5);
            if (Card.IsCode(CardId.Bastion))
                return monsters.Concat(spells).Any(c => Column(c) == Column(Card));
            if (Card.IsCode(CardId.Destrier))
                return monsters.Any(c => Column(c) != Column(Card));
            if (Card.IsCode(CardId.Castellan))
                return monsters.Any(c => Math.Abs(Column(c) - Column(Card)) == 1)
                    || spells.Any(c => Math.Abs(Column(c) - Column(Card)) == 2);
            return monsters.Any();
        }

        // Seneschal changes sides before its mandatory trigger. The owner
        // of the resolving chain need not be the player choosing a Fairy.
        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Seneschal, 3))
            {
                if (_committed != null && _committed.Id == CardId.Opposition && _committed.From != CardLocation.Grave
                    && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC))
                    return _committed.Borrowed != 0;
                return !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
            }
            return base.OnSelectYesNo(desc);
        }

        private ClientCard WinningTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker == null || Enemy.LifePoints <= 0)
                return null;
            bool piercing = attacker.IsCode(CardId.Kusanagi) && !attacker.IsDisabled();
            int power = attacker.GetAttackPower();
            foreach (ClientCard defender in defenders)
            {
                if (!defender.IsFaceup() || !defender.IsAttack() && !piercing)
                    continue;
                int resistance = GetBattleTargetPower(defender);
                if (power - resistance < Enemy.LifePoints)
                    continue;
                attacker.RealPower = power;
                defender.RealPower = resistance;
                // Shared battle checks account for attack restrictions and
                // combat boosts. Virtual invincibility is not extra damage.
                if (OnPreBattleBetween(attacker, defender)
                    && Math.Min(power, attacker.RealPower) - Math.Max(resistance, defender.RealPower) >= Enemy.LifePoints)
                    return defender;
            }
            return null;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            ClientCard target = WinningTarget(attacker, defenders);
            return target != null ? AI.Attack(attacker, target) : base.OnSelectAttackTarget(attacker, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            ClientCard target = WinningTarget(attacker, legalTargets);
            return target != null ? new[] { target } : null;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Seneschal || cardId == CardId.Enlisted) && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // If all five zones are full, a normal draw cannot be played.
            // Use an actual end-phase discard to unlock next turn's GY play.
            if (hint == HintMsg.Discard && Duel.Phase == DuelPhase.End && Duel.CurrentChain.Count == 0
                && Duel.Player == 0 && Bot.GetSpellCountWithoutField() == 5 && Pieces() > 0
                && min > 0 && max >= min && !AI.HaveSelectedCards() && cards.All(c => c.Controller == 0
                    && c.Location == CardLocation.Hand) && CanSendSpell()
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true)
                && !Enemy.HasInSpellZone(CardId.IronWall, true, true))
            {
                IList<ClientCard> release = Prefer(cards, min, max, CardId.Score, CardId.Brilliant);
                if (release != null)
                    return release;
            }
            IList<ClientCard> planned = SelectPlan(cards, min, max, hint);
            if (planned != null)
                return planned;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Extra))
            {
                if (link.IsActivateCode(CardId.Seneschal))
                    return Prefer(cards, min, max, CardId.Bastion, CardId.Shatranga, CardId.Destrier);
                if (link.IsActivateCode(CardId.Enlisted))
                    return Prefer(cards, min, max, CardId.Shatranga, CardId.Destrier, CardId.Bastion);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.Remove || hint == HintMsg.Disable || hint == HintMsg.Destroy)
            {
                if (source == CardId.Hyperion && cards.All(c => c.Location == CardLocation.Grave || c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, CardId.Enlisted, CardId.Bastion, CardId.Destrier);
                if (source == CardId.Hyperion || source == CardId.ChaosAngel)
                {
                    IEnumerable<ClientCard> targets = source == CardId.Hyperion
                        ? cards.Where(HyperionTarget) : cards.Where(BanishTarget);
                    return Threat(targets.ToList(), min, max) ?? Threat(cards, min, max);
                }
                if (source == CardId.Verdict && Duel.SolvingChainIndex >= 2 && min <= 1 && max >= 1)
                {
                    ChainInfo prior = Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2];
                    if (prior.ActivatePlayer == 1 && cards.Contains(prior.RelatedCard))
                        return new[] { prior.RelatedCard };
                }
                if (source == CardId.Destrier || source == CardId.Bastion || source == CardId.Shatranga || source == CardId.Castellan
                    || source == CardId.Enlisted || source == CardId.Verdict || source == CardId.Legatia)
                {
                    // The gifted Seneschal supplies Verdict's fifth piece.
                    var others = cards.Where(c => c.Controller == 1 && (!c.IsFaceup() || !c.IsCode(CardId.Seneschal))).ToList();
                    return Threat(others, min, max) ?? Threat(cards, min, max);
                }
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == CardId.Terraforming)
                    return Prefer(cards, min, max, Hand(CardId.Problem) || Field(CardId.Problem) ? CardId.Endgame : CardId.Problem, CardId.Problem);
                if (source == CardId.Disturbance && Body(CardId.AssaultDragon) && Field(CardId.Problem)
                    && Hand(CardId.E4) && Pieces() == 3)
                    return Prefer(cards, min, max, CardId.Brilliant, CardId.Endgame);
                if (source == CardId.Score || source == CardId.Disturbance)
                    return Prefer(cards, min, max, MissingStarter(), CardId.Verdict, CardId.Endgame, CardId.Problem, CardId.E4, CardId.Opposition);
                if (source == CardId.Destrier)
                {
                    if (Duel.Player == 1 && Field(CardId.Endgame) && Pieces() >= 4
                        && (DoubleOpening() || Grave(CardId.Enlisted)))
                        return Prefer(cards, min, max, CardId.Opposition, CardId.Score, CardId.Brilliant);
                    int first = !_started.Contains(CardId.Score) && !Hand(CardId.Score) ? CardId.Score : MissingStarter();
                    return Prefer(cards, min, max, first, MissingStarter(), CardId.Endgame, CardId.Brilliant);
                }
                if (source == CardId.Shatranga)
                {
                    if (Duel.Player == 1 && Duel.Turn == 1 && Duel.Phase == DuelPhase.Standby
                        && Grave(CardId.Destrier) && !Grave(CardId.Enlisted) && !Hand(CardId.E4))
                    {
                        ClientCard reuse = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Grave
                            && c.Id == CardId.E4);
                        if (reuse != null && min <= 1 && max >= 1)
                            return new[] { reuse };
                    }
                    if (!DefaultCheckWhetherBotCanSearch())
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(),
                            min, max, CardId.Verdict, CardId.E4, CardId.Disturbance);
                    bool opening = !Hand(CardId.E4) && !Body(CardId.Enlisted) && !Field(CardId.Endgame)
                        && (!Placed(CardId.Castellan) || (Duel.Player == 1 && Duel.Turn == 1));
                    return Prefer(cards, min, max, opening ? CardId.E4 : CardId.Verdict, CardId.Verdict, CardId.E4, CardId.Disturbance);
                }
            }
            if (source == CardId.Opposition)
            {
                if (hint == HintMsg.Select)
                    return Prefer(cards, min, max, CardId.Seneschal, Placement(source), CardId.Bastion, CardId.Castellan, CardId.Destrier);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Seneschal);
                if (hint == HintMsg.ToDeck)
                {
                    List<ClientCard> recover = OppositionReturns(cards).Take(max).ToList();
                    // A chain can remove every other choice after activation. Satisfy
                    // a mandatory minimum with a spell before giving up the Fairy.
                    if (recover.Count < min)
                        recover.AddRange(cards.Where(c => c.Controller == 0 && !recover.Contains(c))
                            .Distinct().OrderBy(Fairy).Take(min - recover.Count));
                    if (recover.Count >= min && recover.Count <= max)
                        return recover;
                }
            }
            if (source == CardId.Problem && cards.All(c => c.Location == CardLocation.Hand))
                return Prefer(cards, min, max, CardId.Disturbance, CardId.Verdict, CardId.Impulse, CardId.Purge, CardId.Brilliant, CardId.Goods, CardId.E4, CardId.Score, CardId.Problem, CardId.Opposition);
            if (hint == HintMsg.ToGrave)
            {
                if (source == CardId.Goods)
                    return Prefer(cards, min, max, DefaultCheckWhetherBotCanSearch() ? CardId.Disturbance : CardId.Verdict, CardId.Verdict, CardId.Brilliant);
                if (source == CardId.Castellan)
                    return Prefer(cards, min, max, (Grave(CardId.Verdict) || _used.Contains(CardId.Verdict + 1)) && DefaultCheckWhetherBotCanSearch()
                        ? CardId.Disturbance : CardId.Verdict, CardId.Verdict, CardId.Disturbance, CardId.Brilliant);
                if (source == CardId.Verdict || source == CardId.Brilliant)
                {
                    if (source == CardId.Verdict && PreserveProblem() && Body(CardId.AssaultDragon))
                        return Prefer(cards, min, max, CardId.Castellan, CardId.Problem);
                    if (Body(CardId.Enlisted) && DoubleOpening() && !Placed(CardId.Bastion))
                    {
                        ClientCard first = cards.FirstOrDefault(c => c.Controller == 0 && c.Id == CardId.Enlisted
                            && c.Location == CardLocation.MonsterZone && c.Sequence >= 5);
                        if (first != null && min <= 1 && max >= 1)
                            return new[] { first };
                    }
                    if (Body(CardId.Destrier) && Duel.Player == 1)
                    {
                        ClientCard body = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Destrier)
                            && c.Location == CardLocation.MonsterZone);
                        if (body != null && min <= 1 && max >= 1)
                            return new[] { body };
                    }
                    return Prefer(cards, min, max, CardId.Problem, CardId.Disturbance, CardId.Brilliant, CardId.Score, CardId.E4);
                }
            }
            if (hint == HintMsg.ToDeck && (source == CardId.Score || source == CardId.Brilliant || source == CardId.Problem))
                return Prefer(cards, min, max, Enemy.GetMonsterCount() > 0 ? CardId.Shatranga : CardId.Bastion, CardId.Destrier, CardId.Shatranga, CardId.Bastion);
            if (hint == HintMsg.ToField)
            {
                if (source == CardId.E4 && cards.Any(c => c.IsCode(CardId.Problem, CardId.Endgame)))
                    return Prefer(cards, min, max, Pieces() >= 2 ? CardId.Endgame : CardId.Problem, CardId.Problem, CardId.Endgame);
                if (source == CardId.Bastion)
                    return Prefer(cards, min, max, CardId.Shatranga);
                if (source == CardId.Problem || source == CardId.Verdict || source == CardId.E4)
                    return Prefer(cards, min, max, Placement(source), CardId.Destrier, CardId.Castellan, CardId.Bastion, CardId.Shatranga);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.E4)
                    return Prefer(cards, min, max, Placed(CardId.Castellan) || DoubleOpening()
                        ? CardId.Enlisted : CardId.Destrier, CardId.Enlisted, CardId.Destrier);
                if (source == CardId.Problem)
                    return Prefer(cards, min, max, CardId.Enlisted);
                if (source == CardId.Endgame || source == CardId.Brilliant)
                    return Prefer(cards, min, max, CardId.Shatranga, CardId.Destrier, CardId.Enlisted, CardId.Bastion);
            }
            if (source == CardId.Disturbance && hint == HintMsg.Control)
                return Prefer(cards, min, max, CardId.Enlisted, CardId.Bastion);
            return null;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 1 && location == CardLocation.MonsterZone && cardId == CardId.Seneschal && Duel.Player == 0)
            {
                ClientCard ourTuner = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Enlisted);
                int middle = ourTuner == null ? 2 : 4 - Column(ourTuner);
                foreach (int candidate in new[] { 2, 1, 3, 0, 4 })
                    if ((available & (1 << candidate)) != 0 && (ourTuner == null || Math.Abs(candidate - middle) == 1))
                        return 1 << candidate;
            }
            if (player == 1 && location == CardLocation.MonsterZone && Field(CardId.Endgame))
            {
                // Endgame lets us place opposing summons in a column a live
                // piece can banish on our next turn.
                foreach (ClientCard piece in Bot.GetFaceupMonsters().Where(c => !c.IsDisabled()))
                {
                    for (int seq = 0; seq < 5; seq++)
                    {
                        int distance = Math.Abs(Column(piece) - (4 - seq));
                        if ((available & (1 << seq)) != 0 && ((piece.IsCode(CardId.Bastion) && distance == 0)
                            || (piece.IsCode(CardId.Destrier) && distance > 0)
                            || (piece.IsCode(CardId.Castellan, CardId.Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            if (location == CardLocation.MonsterZone && player == 0)
            {
                if (cardId == CardId.AssaultDragon && _oppositionLed && _discardedDisturbance)
                {
                    foreach (int candidate in new[] { 2, 0, 4, 1, 3 })
                        if ((available & (1 << candidate)) != 0)
                            return 1 << candidate;
                }
                if (cardId == CardId.Hyperion && (available & Zones.ExtraMonsterZones) != 0)
                    return (available & Zones.z5) != 0 ? Zones.z5 : Zones.z6;
                foreach (ClientCard target in Enemy.GetMonsters().OrderByDescending(c => c.IsFaceup() ? c.Attack : 0))
                {
                    for (int seq = 0; seq < 7; seq++)
                    {
                        int column = seq == 5 ? 1 : seq == 6 ? 3 : seq;
                        int distance = Math.Abs(column - Column(target));
                        if ((available & (1 << seq)) != 0 && ((cardId == CardId.Bastion && distance == 0)
                            || (cardId == CardId.Destrier && distance > 0)
                            || ((cardId == CardId.Castellan || cardId == CardId.Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
