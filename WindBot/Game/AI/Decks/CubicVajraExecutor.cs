using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using YGOSharp.OCGWrapper;
using C = WindBot.Game.AI.Decks.CubicVajraExecutor.CardId;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("CubicVajra", "AI_CubicVajra")]
    public sealed class CubicVajraExecutor : CubicExecutor
    {
        public new static class CardId
        {
            // Monsters
            public const int Duza = 20137754; // Duza the Meteor Cubic Vessel
            public const int Pritima = 65506471; // Pritima the Infinity Cubic Vessel
            public const int Vijam = 15610297; // Vijam the Cubic Seed
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgreSnowRabbit = 59438930; // Ghost Ogre & Snow Rabbit
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos
            public const int DrollLockBird = 94145021; // Droll & Lock Bird

            // Spell Cards
            public const int Dimension = 31878592; // Cubic Dimension
            public const int Terraforming = 73628505; // Terraforming
            public const int Bodhi = 68272637; // Cubic Bodhi
            public const int FoolishBurialGoods = 35726888; // Foolish Burial Goods
            public const int Karma = 9659580; // Cubic Karma
            public const int Dharma = 1218214; // Cubic Dharma
            public const int Wave = 35058588; // Cubic Wave
            public const int SuperPolymerization = 48130397; // Super Polymerization (Overframe 48130398)

            // Trap Cards
            public const int Unification = 34325937; // Unification of the Cubic Lords
            public const int Causality = 38606913; // Cubic Causality
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Alditia = 92990170; // Alditia Hell Blaze the Burning Cubic Lord
            public const int Infinity = 5383983; // Divine Anima Infinity the Omnific Cubic Supreme Lord
            public const int Vagrada = 28395288; // Abyss Vagrada the Abyssal Cubic Lord
            public const int MudragonOfTheSwamp = 54757758; // Mudragon of the Swamp
            public const int GaruraWingsOfResonantLife = 11765832; // Garura, Wings of Resonant Life
            public const int FavoriteHEROFlameWingman = 13243124; // Favorite HERO Flame Wingman (Overframe 13243125)
            public const int EvilswarmExcitonKnight = 46772449; // Evilswarm Exciton Knight
            public const int SuperStarslayerTYPHONSkyCrisis = 93039339; // Super Starslayer TY-PHON - Sky Crisis
            public const int DivineArsenalAAZEUSSkyThunder = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int SPLittleKnight = 29301450; // S:P Little Knight
        }

        // The prerelease printing belongs only to the optional deck file.
        // Do not alias it to an absent card in the Standard database.
        private const int Vajra = 100275004; // Cubic Vajra

        private bool _spentRevival;

        public CubicVajraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            int beforeDimension = Executors.IndexOf(Executors.First(e => e.CardId == CardId.Dimension));
            Executors.Insert(beforeDimension, new CardExecutor(ExecutorType.Activate, Vajra, UseVajra));
            AddExecutor(ExecutorType.Activate, CardId.Wave, UseWave);
            // The chosen normal summon must run before the generic spell setter.
            int beforeDuza = Executors.IndexOf(Executors.First(e => e.Type == ExecutorType.Summon && e.CardId == C.Duza));
            Executors.Insert(beforeDuza, new CardExecutor(ExecutorType.Summon, C.Pritima, () => false));
            for (int i = 0; i < Executors.Count; ++i)
            {
                var prior = Executors[i];
                if (prior.Type == ExecutorType.Summon && (prior.CardId == C.Duza || prior.CardId == C.Pritima)
                    || prior.Type == ExecutorType.Activate && new[] { C.Bodhi, C.Dimension, C.Karma,
                        C.Pritima, C.FoolishBurialGoods }.Contains(prior.CardId))
                    Executors[i] = new CardExecutor(prior.Type, prior.CardId, () => Planned(prior.Func));
            }
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnDisconnected;
        }

        // Plan the stock opening through the first contact Fusion. The actual
        // trigger chain can change its materials, so later links are tactical.
        private const int BudgetMs = 120;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private MainPhase _menu;
        private Decision _plan;
        private Position _prediction;
        private bool _normal, _called, _searched, _contact;
        private int _payment;

        private enum Play { None, NormalDuza, NormalPritima, Deploy, Dimension, Bodhi, Goods, Search, Contact }

        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck;
            public bool Normal, Called, Searched, Dimension, Bodhi, Contact, CanAdd, CanBanish, CanMill, CanRevive;
            public bool CanSpecial, Maxx, Fuwalos, Purulia, Drain, Combat, Rival;
            public int Room, Space, Tax, Risk, EnemyLife, Power, Payment;
            public Play First;

            public Position Copy()
            {
                var next = (Position)MemberwiseClone();
                next.Hand = new List<int>(Hand);
                next.Field = new List<int>(Field);
                next.Grave = new List<int>(Grave);
                next.Deck = new List<int>(Deck);
                return next;
            }

            public bool Has(int id) { return Hand.Contains(id) || Field.Contains(id); }
            public int Bodies { get { return Field.Count(IsBody) + Hand.Count(IsBody); } }
        }

        private sealed class Decision
        {
            public Play Action;
            public Position Expected;
            public int Score;
        }

        private static bool IsBody(int id)
        {
            return id == C.Duza || id == C.Pritima || id == C.Vijam;
        }

        private static readonly int[] Engine = { C.Duza, C.Pritima, C.Vijam, C.Karma, C.Dimension,
            C.Bodhi, C.Unification, C.Dharma, C.Causality, C.Wave };

        private bool Flooded(int id)
        {
            return Bot.HasInSpellZone(id, true, true) || Enemy.HasInSpellZone(id, true, true);
        }

        private Position Capture(MainPhase menu)
        {
            var locks = Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Where(c => !c.IsDisabled());
            bool valley = Flooded((int)Floodgate.Necrovalley);
            var p = new Position
            {
                Hand = Bot.Hand.OrderBy(DiscardCost).Select(c => c.Id).ToList(),
                Field = Bot.GetFaceupMonsters().Select(c => c.CurrentCode).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Deck = Engine.SelectMany(id => Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id)))).ToList(),
                Normal = _normal, Called = _called, Searched = _searched,
                Dimension = Field(C.Dimension), Bodhi = Field(C.Bodhi),
                CanAdd = DefaultCheckWhetherBotCanSearch(),
                CanBanish = !valley && !Flooded(_CardId.ImperialIronWall)
                    && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea),
                CanMill = !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck),
                CanRevive = !valley && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                CanSpecial = !Flooded((int)Floodgate.VanitysEmptiness)
                    && !locks.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend,
                        (int)Floodgate.ArchlordKristya) || c.Controller == 1 && c.IsCode((int)Floodgate.VanitysRuler)),
                Drain = Flooded(_CardId.SkillDrain), Rival = EnemyBoard(), EnemyLife = Enemy.LifePoints,
                Combat = menu.CanBattlePhase && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() == 0,
                Power = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).Sum(c => Math.Max(0, c.Attack)),
                Room = Bot.MonsterZone.Take(5).Count(c => c == null),
                Space = Bot.SpellZone.Take(5).Count(c => c == null),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)
            };
            return p;
        }

        private Play Identify(ClientCard c, ExecutorType type, int desc)
        {
            if (c == null || c.Controller != 0)
                return Play.None;
            if (type == ExecutorType.Summon && c.Location == CardLocation.Hand)
                return c.Id == C.Duza ? Play.NormalDuza : c.Id == C.Pritima ? Play.NormalPritima : Play.None;
            if (type != ExecutorType.Activate)
                return Play.None;
            if (c.Id == C.Karma && c.Location == CardLocation.Grave && desc == Util.GetStringId(C.Karma, 2))
                return Play.Search;
            if (c.Location != CardLocation.Hand || (desc != 0 && desc != -1 && desc != Util.GetStringId(c.Id, 0)))
                return Play.None;
            switch (c.Id)
            {
                case C.Pritima: return Play.Deploy;
                case C.Dimension: return Play.Dimension;
                case C.Bodhi: return Play.Bodhi;
                case C.FoolishBurialGoods: return Play.Goods;
                default: return Play.None;
            }
        }

        private static int Starter(Position p)
        {
            int[] order = !p.Has(C.Duza) ? new[] { C.Duza, C.Vijam, C.Pritima }
                : !p.Has(C.Vijam) ? new[] { C.Vijam, C.Pritima, C.Duza }
                : new[] { C.Pritima, C.Duza, C.Vijam };
            return order.FirstOrDefault(p.Deck.Contains);
        }

        private static void Send(Position p)
        {
            if (!p.CanMill)
                return;
            int id = p.Has(C.Vijam) && p.Has(C.Duza) && (p.Has(C.Bodhi) || p.Bodhi)
                && p.Deck.Contains(C.Unification) ? C.Unification : C.Karma;
            if (p.Deck.Remove(id))
                p.Grave.Add(id);
        }

        private static void Take(Position p, int id)
        {
            if (id != 0 && p.Deck.Remove(id))
                p.Hand.Add(id);
        }

        private static IEnumerable<Play> Expand(Position p)
        {
            if (p.Contact)
                yield break;
            if (p.Room > 0 && !p.Normal && p.Hand.Contains(C.Duza))
                yield return Play.NormalDuza;
            if (p.CanAdd && p.CanBanish && p.Grave.Contains(C.Karma) && Starter(p) != 0)
                yield return Play.Search;
            if (p.CanAdd && !p.Dimension && p.Hand.Contains(C.Dimension) && Starter(p) != 0)
                yield return Play.Dimension;
            // With a live Duza route the first contact can resolve before
            // Bodhi. Keep its send for a double Unification instead of
            // spending an extra Karma or fusing the first revived pair.
            bool delay = p.CanAdd && p.CanBanish && p.CanMill && p.CanSpecial && p.CanRevive
                && !p.Drain && !p.Maxx && !p.Fuwalos && p.Deck.Count(id => id == C.Unification) >= 2
                && p.Hand.Count >= 2 && !p.Field.Contains(C.Pritima)
                && (!p.Normal && p.Hand.Contains(C.Duza) && p.Room > 0 && p.Deck.Contains(C.Karma)
                    || p.Field.Contains(C.Duza) && (p.Has(C.Vijam) || p.Grave.Contains(C.Karma) && p.Deck.Contains(C.Vijam)));
            if (!delay && p.Space > 0 && !p.Bodhi && p.Hand.Contains(C.Bodhi))
                yield return Play.Bodhi;
            if (p.CanAdd && p.CanBanish && p.CanMill && p.Space > 0 && p.Hand.Contains(C.FoolishBurialGoods)
                && p.Deck.Contains(C.Karma) && Starter(p) != 0)
                yield return Play.Goods;
            if (p.Room > 0 && p.Hand.Contains(C.Pritima))
            {
                if (!p.Called && p.CanSpecial && (!p.Maxx || p.Rival) && p.Hand.Count > 1)
                    yield return Play.Deploy;
                if (!p.Normal && (p.Maxx || !p.CanSpecial || p.Called || p.Hand.Count == 1))
                    yield return Play.NormalPritima;
            }
            if (p.CanSpecial && p.CanRevive && p.Has(C.Vijam) && p.Bodies >= 2 && p.Room + p.Field.Count(IsBody) >= 2)
                yield return Play.Contact;
        }

        private static Position Resolve(Position root, Play move)
        {
            Position p = root.Copy();
            if (p.First == Play.None)
                p.First = move;
            switch (move)
            {
                case Play.Dimension:
                    p.Hand.Remove(C.Dimension);
                    p.Dimension = true;
                    Take(p, Starter(p));
                    break;
                case Play.Search:
                    p.Grave.Remove(C.Karma);
                    Take(p, Starter(p));
                    break;
                case Play.Goods:
                    p.Hand.Remove(C.FoolishBurialGoods);
                    p.Grave.Add(C.FoolishBurialGoods);
                    Send(p);
                    break;
                case Play.Bodhi:
                    p.Hand.Remove(C.Bodhi);
                    p.Bodhi = true;
                    p.Space--;
                    Send(p);
                    break;
                case Play.Contact:
                    // Estimate the exact two-body cost, but never queue
                    // materials for a future, unoffered contact procedure.
                    foreach (int id in new[] { C.Vijam, p.Has(C.Duza) ? C.Duza
                        : p.Field.Concat(p.Hand).Count(c => c == C.Vijam) > 1 ? C.Vijam : C.Pritima })
                    {
                        if (p.Field.Remove(id))
                            p.Room++;
                        else
                            p.Hand.Remove(id);
                        p.Grave.Add(id);
                    }
                    p.Field.Add(C.Alditia);
                    p.Contact = true;
                    if (p.Maxx) p.Tax++;
                    if (p.Fuwalos) p.Tax++;
                    break;
                default:
                    bool special = move == Play.Deploy;
                    int body = move == Play.NormalDuza ? C.Duza : C.Pritima;
                    p.Hand.Remove(body);
                    p.Field.Add(body);
                    p.Room--;
                    p.Normal |= !special;
                    p.Called |= special;
                    if (special && p.Maxx) p.Tax++;
                    if (p.Purulia) p.Tax++;
                    p.Power += body == C.Duza ? 1600 : 800;
                    if (p.Drain)
                        break;
                    if (body == C.Duza)
                        Send(p);
                    else if (p.CanAdd && !p.Searched && p.Hand.Count > 0)
                    {
                        var spells = new[] { C.Bodhi, C.Dimension, C.Causality, C.Karma, C.Unification, C.Dharma }
                            .Where(id => !p.Hand.Contains(id) && !(id == C.Bodhi && p.Bodhi)
                                && !(id == C.Dimension && p.Dimension) && p.Deck.Contains(id)).Take(2).ToList();
                        if (spells.Count == 0)
                            break;
                        p.Searched = true;
                        p.Payment = p.Hand[0];
                        p.Hand.RemoveAt(0);
                        if (p.CanMill) p.Grave.Add(p.Payment);
                        if (IsBody(p.Payment)) p.Risk += 55;
                        foreach (int id in spells)
                            Take(p, id);
                    }
                    break;
            }
            return p;
        }

        private static int Evaluate(Position p)
        {
            int value = p.Hand.Count * 5 + p.Field.Count(IsBody) * 21 - p.Risk - p.Tax * 94;
            if (!p.Normal) value += 9;
            if (p.Dimension) value += 24;
            if (p.Bodhi) value += 30;
            if (p.CanAdd && p.CanBanish && p.Grave.Contains(C.Karma) && Starter(p) != 0) value += 6;
            if (p.Grave.Contains(C.Unification) && p.Bodhi) value += 41;
            if (p.Has(C.Causality) && p.Field.Count > 0) value += 48;
            if (p.Has(C.Vijam) && p.Has(C.Duza) && p.CanSpecial) value += 44;
            if (p.Contact)
            {
                value += 85 + (p.CanAdd && !p.Drain ? 60 : 0);
                if (p.Bodhi && p.Grave.Contains(C.Unification)) value += 73;
            }
            if (p.Combat && !p.Contact && p.EnemyLife > 0 && p.Power >= p.EnemyLife)
                value += 900;
            return value;
        }

        private static Decision Search(Position root, HashSet<Play> offers, Stopwatch clock, CancellationToken token)
        {
            var best = new Decision { Score = Evaluate(root) };
            var beam = new List<Position> { root };
            int nodes = 0;
            for (int ply = 0; ply < 7 && beam.Count != 0; ++ply)
            {
                var next = new List<Position>();
                foreach (var before in beam)
                {
                    foreach (var move in Expand(before))
                    {
                        if (token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs)
                            return null;
                        if (++nodes > 512)
                            return best;
                        if (ply == 0 && !offers.Contains(move))
                            continue;
                        var p = Resolve(before, move);
                        int score = Evaluate(p);
                        if (score > best.Score)
                            best = new Decision { Action = p.First, Expected = Resolve(root, p.First), Score = score };
                        next.Add(p);
                    }
                }
                beam = next.OrderByDescending(Evaluate).Take(18).ToList();
            }
            return best;
        }

        private Decision Plan(MainPhase menu)
        {
            var clock = Stopwatch.StartNew();
            var token = _stop.Token;
            try
            {
                if (!SearchSlots.Wait(BudgetMs, token))
                    return null;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            try
            {
                if (!Bot.DeckTrackingActive || WithVajra() || !Bot.HasInExtra(C.Alditia)
                    || Engine.Any(id => NamedCard.Get(id) == null))
                    return null;
                Position root = Capture(menu);
                if (_prediction != null)
                {
                    bool same = root.Hand.OrderBy(i => i).SequenceEqual(_prediction.Hand.OrderBy(i => i))
                        && root.Grave.OrderBy(i => i).SequenceEqual(_prediction.Grave.OrderBy(i => i))
                        && root.Bodhi == _prediction.Bodhi && root.Dimension == _prediction.Dimension;
                    Logger.DebugWriteLine(same ? "[CubicVajra] Confirmed resources." : "[CubicVajra] Resources changed. Replanning.");
                    _prediction = null;
                }
                var offers = new HashSet<Play>(menu.SummonableCards.Select(c => Identify(c, ExecutorType.Summon, -1)));
                for (int i = 0; i < menu.ActivableCards.Count && i < menu.ActivableDescs.Count; ++i)
                {
                    var c = menu.ActivableCards[i];
                    if (!DefaultCheckWhetherCardIsNegated(c) && base.OnPreActivate(c))
                        offers.Add(Identify(c, ExecutorType.Activate, menu.ActivableDescs[i]));
                }
                var choice = Search(root, offers, clock, token);
                return token.IsCancellationRequested || clock.ElapsedMilliseconds >= BudgetMs ? null : choice;
            }
            finally
            {
                SearchSlots.Release();
            }
        }

        private void ForgetMenu()
        {
            _menu = null;
            _plan = null;
        }

        private void OnDisconnected(Exception error)
        {
            _stop.Cancel();
            ForgetMenu();
            _prediction = null;
        }

        private bool Planned(Func<bool> fallback)
        {
            if (_stop.IsCancellationRequested)
                return false;
            var menu = Duel.MainPhase;
            if (menu == null || Duel.Player != 0 || AI.SelectingEffectYn || CurrentTiming != -1
                || Duel.CurrentChain.Count != 0 || Duel.SolvingChainIndex != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || (Type == ExecutorType.Activate ? !menu.ActivableCards.Contains(Card) : !menu.SummonableCards.Contains(Card))
                || WithVajra())
                return fallback();
            Play move = Identify(Card, Type, ActivateDescription);
            if (move == Play.None)
                return fallback();
            if (move == Play.Dimension && Field(C.Duza) && Field(C.Vijam) && Field(C.Pritima)
                && !Field(C.Bodhi) && Bot.GetCardCountInDeck(C.Unification) >= 2
                && menu.ActivableCards.Any(c => c.Location == CardLocation.Hand && c.Id == C.Bodhi
                    && !DefaultCheckWhetherCardIsNegated(c) && base.OnPreActivate(c)))
                return false;
            if (_contact || Field(C.Alditia) || Field(C.Vagrada) || Field(C.Infinity))
                return fallback();
            if (_menu != menu)
            {
                _menu = menu;
                _plan = Plan(menu);
            }
            if (_plan == null)
                return !_stop.IsCancellationRequested && fallback();
            if (_plan.Action != move || Type == ExecutorType.Activate && !Ready())
                return false;
            _prediction = _plan.Expected;
            Logger.DebugWriteLine("[CubicVajra] " + move + " value " + _plan.Score);
            ForgetMenu();
            return true;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.SummoningCards.Any(c => c.Controller == 0))
                _normal = true;
            ForgetMenu();
        }

        public override void OnNewPhase()
        {
            ForgetMenu();
            base.OnNewPhase();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            ForgetMenu();
            if (card == null || previousControler != 0 || currentControler != 0)
                return;
            if (currentLocation == (int)CardLocation.MonsterZone && card.IsCode(C.Alditia, C.Vagrada, C.Infinity))
                _contact = true;
            if (previousLocation == (int)CardLocation.Hand && Duel.SolvingChainIndex == 0
                && (currentLocation == (int)CardLocation.Grave || currentLocation == (int)CardLocation.Removed))
            {
                var link = RouteLink();
                if (link != null && link.IsActivateCode(C.Pritima) && link.ActivateLocation == CardLocation.MonsterZone)
                    _payment = card.Id;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(C.Pritima))
                {
                    _called |= link.ActivateLocation == CardLocation.Hand;
                    _searched |= link.ActivateDescription == Util.GetStringId(C.Pritima, 1);
                    if (_payment != 0)
                        Logger.DebugWriteLine("[CubicVajra] Paid discard " + _payment);
                }
                if (Duel.IsCurrentSolvingChainNegated())
                    _prediction = null;
            }
            ForgetMenu();
            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            ForgetMenu();
            _payment = 0;
            base.OnChainEnd();
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // Dimension prevents battle damage when there is a battle target.
            // Save a lethal direct attack for after the last blocker leaves.
            if (defenders.Count == 1 && Flooded(C.Dimension) && Enemy.LifePoints > 0)
            {
                var blocker = defenders[0];
                var ready = attackers.Where(c => c.IsFaceup() && c.IsAttack() && !c.Attacked).ToList();
                var finish = ready.OrderByDescending(c => c.Attack).FirstOrDefault();
                if (finish != null && finish.Attack >= Enemy.LifePoints && blocker.IsFaceup()
                    && blocker.IsAttack() && !blocker.IsMonsterInvincible())
                {
                    if (finish.CanDirectAttack)
                        return AI.Attack(finish, null);
                    foreach (var other in ready.Where(c => c != finish).OrderBy(c => c.Attack))
                    {
                        other.RealPower = other.GetAttackPower();
                        blocker.RealPower = GetBattleTargetPower(blocker);
                        if (OnPreBattleBetween(other, blocker) && other.RealPower > blocker.RealPower)
                            return AI.Attack(other, blocker);
                    }
                }
            }
            return base.OnBattle(attackers, defenders);
        }

        private bool WithVajra()
        {
            return Hand(Vajra) || Grave(Vajra) || Field(Vajra) || Bot.HasInDeck(Vajra)
                || Bot.Banished.Any(c => c.IsCode(Vajra));
        }

        // Recreate legal continuations at resolution. In particular a chained
        // removal can change both the best search and the usable materials.
        private struct SearchState
        {
            public bool Bodhi, Duza, Seed, Trap, Wave, CanMillKarma, CanFindDuza, CanFindSeed;
            public bool CanContact, SaveSummons, LiveCounter, Attacker;
            public int Life;
        }

        private static int SearchValue(SearchState state, int target)
        {
            switch (target)
            {
                case CardId.Bodhi:
                    if (state.Bodhi)
                        return 2;
                    state.Bodhi = true;
                    // A Karma mill gives access to a missing half of the pair.
                    if (state.CanMillKarma)
                    {
                        if (!state.Duza && state.CanFindDuza)
                            state.Duza = true;
                        else if (!state.Seed && state.CanFindSeed)
                            state.Seed = true;
                    }
                    break;
                case CardId.Vijam:
                    if (state.Life > 0 && state.Life <= 800)
                        return 1000;
                    if (state.Seed)
                        return 5;
                    state.Seed = true;
                    break;
                case CardId.Causality:
                    return state.Trap ? 1 : state.LiveCounter || state.SaveSummons && state.Duza ? 54 : 16;
                case CardId.Wave:
                    return state.Wave ? 1 : state.Attacker ? 56 : 3;
                default:
                    return 0;
            }

            int value = target == CardId.Bodhi ? 28 : 10;
            if (state.Duza)
                value += 30;
            if (state.Duza && state.Seed && state.CanContact && !state.SaveSummons)
                value += 45;
            return value;
        }

        private int SearchTarget(IEnumerable<int> offered)
        {
            var state = new SearchState
            {
                Bodhi = Field(CardId.Bodhi) || Hand(CardId.Bodhi),
                Duza = Field(CardId.Duza) || Hand(CardId.Duza),
                Seed = Field(CardId.Vijam) || Hand(CardId.Vijam),
                Trap = Hand(CardId.Causality) || Bot.HasInSpellZone(CardId.Causality),
                Wave = Hand(CardId.Wave) || Bot.HasInSpellZone(CardId.Wave),
                CanMillKarma = Bot.HasInDeck(CardId.Karma),
                CanFindDuza = Bot.HasInDeck(CardId.Duza),
                CanFindSeed = Bot.HasInDeck(CardId.Vijam),
                CanContact = !Field(CardId.Alditia) && Bot.HasInExtra(CardId.Alditia),
                SaveSummons = HoldFusions(),
                LiveCounter = Field(CardId.Infinity) || Field(CardId.Vagrada),
                Attacker = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Enemy.GetFaceupMonsters().Any()
                    && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.IsCode(CardId.Infinity, CardId.Vagrada, CardId.Alditia)),
                Life = Enemy.LifePoints
            };
            int best = 0, score = 0;
            foreach (int id in offered.Distinct())
            {
                int next = SearchValue(state, id);
                if (next > score)
                {
                    score = next;
                    best = id;
                }
            }
            return best;
        }

        private bool MatchesVajra(int description, bool revival)
        {
            return description == -1 || description == 0 || description == Util.GetStringId(Vajra, revival ? 1 : 0);
        }

        private bool ResolvingVajra(bool revival)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0 || !link.IsActivateCode(Vajra)
                || Duel.IsCurrentSolvingChainNegated() || !MatchesVajra(link.ActivateDescription, revival))
                return false;
            return revival ? link.ActivateLocation == CardLocation.Grave
                : link.ActivateLocation == CardLocation.SpellZone || link.ActivateLocation == CardLocation.Hand;
        }

        private bool UseVajra()
        {
            if (!Ready() || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || !MatchesVajra(ActivateDescription, Card.Location == CardLocation.Grave))
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (_spentRevival || HoldFusions() || !Grave(CardId.Vijam)
                    || !Bot.MonsterZone.Take(5).Any(c => c == null))
                    return false;
                int count = Bodies().Count;
                if (Field(CardId.Infinity) && Field(CardId.Vagrada) && !EnemyBoard())
                    return false;
                if (count < 3 && Grave(CardId.Karma) && DefaultCheckWhetherBotCanSearch()
                    && Bot.HasInDeck(CardId.Pritima, CardId.Vijam, CardId.Duza))
                    return false;
                if (count < 3 && Hand(CardId.Dimension) && !Field(CardId.Dimension) && DefaultCheckWhetherBotCanSearch())
                    return false;
                // Keep the paid revival until it can extend into a real
                // Fusion or recover the contact pair after an interruption.
                return count >= 2 && Bot.HasInExtra(CardId.Vagrada)
                    || count >= 3 && Bot.HasInExtra(CardId.Infinity)
                    || count == 1 && !Field(CardId.Alditia) && Bot.HasInExtra(CardId.Alditia)
                        && !Bodies().Any(c => c.IsCode(CardId.Vijam))
                    || count == 0 && !Bot.GetFaceupMonsters().Any() && !Hand(CardId.Bodhi)
                        && !Hand(CardId.Dimension);
            }
            if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone)
                return false;
            int[] targets = { CardId.Bodhi, CardId.Vijam, CardId.Causality, CardId.Wave };
            return DefaultCheckWhetherBotCanSearch() && SearchTarget(targets.Where(id => Bot.HasInDeck(id))) != 0;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            ForgetMenu();
            if (player == 1)
                _prediction = null;
            base.OnChaining(player, card);
            // The new ChainInfo is appended after this callback. Mark the
            // offered graveyard effect on activation, even if later negated.
            if (player == 0 && card != null && card.IsCode(Vajra) && card.Location == CardLocation.Grave)
                _spentRevival = true;
        }

        public override void OnNewTurn()
        {
            ForgetMenu();
            _normal = _called = _searched = _contact = false;
            _prediction = null;
            _payment = 0;
            _spentRevival = false;
            base.OnNewTurn();
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Vajra, 2))
            {
                return ResolvingVajra(true) && Field(CardId.Vijam)
                    && !HoldFusions() && FusionGoal() != 0;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone && cardId == CardId.Infinity)
            {
                if ((available & 32) != 0)
                    return 32;
                if ((available & 64) != 0)
                    return 64;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        // Destruction does not negate an activated normal spell or trap.
        // Save Infinity when that is the only card it could remove.
        public override bool OnPreActivate(ClientCard card)
        {
            if (!base.OnPreActivate(card))
                return false;
            if (card.IsCode(CardId.Infinity) && card.Location == CardLocation.MonsterZone
                && ActivateDescription != Util.GetStringId(CardId.Infinity, 2)
                && Duel.LastChainPlayer == 1 && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 1)
            {
                var active = Duel.GetCurrentChainCard();
                if (active != null && active.Controller == 1 && active.Location == CardLocation.SpellZone
                    && active.IsFaceup() && Enemy.SpellZone.Contains(active) && (active.IsSpell() || active.IsTrap())
                    && !active.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum))
                    return false;
            }
            return true;
        }

        private bool UseWave()
        {
            if (!Ready() || !Enemy.GetFaceupMonsters().Any())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.Graveyard.Any(c => c.IsCode(CardId.Duza, CardId.Pritima))
                    && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                    && (!Field(CardId.Alditia) && !Field(CardId.Vagrada) || Bot.Graveyard.Count(c => c.IsCode(CardId.Pritima, CardId.Duza, CardId.Vijam)) > 3);
            return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack > 0 && c.IsCode(CardId.Infinity, CardId.Alditia, CardId.Vagrada, CardId.Duza));
        }

        protected override bool DelayBodhi()
        {
            // With a discard, save both Unifications for the same Fusion.
            return DefaultCheckWhetherBotCanSearch() && !Field(CardId.Infinity) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2 && Bot.Hand.Count >= 2
                && ((Field(CardId.Duza) && (Hand(CardId.Vijam) || Field(CardId.Vijam))) || Field(CardId.Alditia));
        }

        protected override int DiscardCost(ClientCard c)
        {
            return c.IsCode(CardId.Wave) ? 0 : c.IsCode(CardId.Pritima) && !Field(CardId.Infinity) ? 6 : base.DiscardCost(c);
        }

        protected override bool ShouldSendWithDuza()
        {
            if (_spentRevival && Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) == 3)
                return Bot.HasInDeck(CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma);
            if (WithVajra() && Field(CardId.Infinity) && !Grave(CardId.Dharma) && Bot.HasInDeck(CardId.Dharma)
                && (Grave(Vajra) || _spentRevival))
                return true;
            if (!_spentRevival && !Grave(Vajra) && Bot.HasInDeck(Vajra) && Field(CardId.Infinity)
                && !HoldFusions() && Grave(CardId.Vijam))
                return true;
            return !(Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Duza) >= 3
                && (Hand(CardId.Vijam) || Grave(CardId.Karma))) && base.ShouldSendWithDuza();
        }

        protected override int[] SearchOrder()
        {
            if (WithVajra() && Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Dimension)
                && Field(CardId.Duza) && Field(CardId.Vijam) && !Hand(CardId.Duza))
                return new[] { CardId.Duza, CardId.Pritima, CardId.Vijam };
            if (Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Duza) && Field(CardId.Vijam) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return base.SearchOrder();
        }

        protected override int[] MillOrder()
        {
            if (WithVajra())
            {
                if (Field(CardId.Infinity) && Hand(Vajra) && !Grave(CardId.Dharma))
                    return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
                if (!Field(CardId.Duza) && !Hand(CardId.Duza) && !Field(CardId.Infinity) && !Field(CardId.Vagrada)
                    && !Field(CardId.Alditia) && Bot.HasInDeck(CardId.Duza) && DefaultCheckWhetherBotCanSearch())
                    return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
                // On an early Vagrada, get an extender before putting the
                // second Unification behind the four-material Fusion.
                if (Field(CardId.Vagrada) && !Field(CardId.Infinity) && Bot.HasInDeck(CardId.Unification)
                    && Bot.HasInDeck(CardId.Karma) && !Grave(CardId.Karma) && !Hand(CardId.Pritima))
                    return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
                if (Field(CardId.Infinity) && (Grave(Vajra) || _spentRevival) && !Grave(CardId.Dharma))
                    return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
            }
            if (Field(CardId.Infinity) && Grave(CardId.Vijam) && !_spentRevival && !Grave(Vajra)
                && Bot.HasInDeck(Vajra) && !HoldFusions())
                return new[] { Vajra, CardId.Dharma, CardId.Karma, CardId.Vijam };
            if (_spentRevival && Field(CardId.Infinity) && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) == 3)
                return new[] { CardId.Dharma, CardId.Vijam, Vajra, CardId.Karma };
            if (Hand(CardId.Bodhi) && Hand(CardId.Pritima) && Field(CardId.Duza) && Field(CardId.Vijam) && !Field(CardId.Pritima)
                && Bot.GetCardCountInDeck(CardId.Unification) >= 2)
                return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
            if (!Field(CardId.Infinity) && Field(CardId.Bodhi) && Bodies().Count >= 3 && Bot.HasInDeck(CardId.Unification))
                return new[] { CardId.Unification, CardId.Karma, CardId.Dharma, CardId.Vijam };
            if (Field(CardId.Infinity) && Grave(CardId.Dharma) && Grave(CardId.Vijam) && Enemy.GetFaceupMonsters().Any())
                return new[] { CardId.Wave, CardId.Vijam, CardId.Karma, CardId.Unification };
            return base.MillOrder();
        }

        protected override int FusionGoal()
        {
            if (!WithVajra() && Field(C.Infinity) && !Field(C.Vagrada) && Hand(C.Vijam)
                && !HoldFusions() && Bodies().Count >= 4 && Bot.HasInExtra(C.Vagrada)
                && Grave(C.Dharma) && !Flooded((int)Floodgate.Necrovalley))
                return C.Vagrada;
            if (WithVajra() && Field(CardId.Infinity))
            {
                if (Field(CardId.Vagrada) || HoldFusions() || Bodies().Count < 3)
                    return 0;
                if (!_spentRevival && (Grave(Vajra) || Bot.HasInDeck(Vajra)) && Grave(CardId.Vijam)
                    && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Duza)) < 3
                    && Duel.Player == 0 && !EnemyBoard() && Bot.MonsterZone.Take(5).Any(c => c == null))
                    return 0;
                return Bot.HasInExtra(CardId.Vagrada) ? CardId.Vagrada : 0;
            }
            if (Field(CardId.Infinity) && !Field(CardId.Vagrada) && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Duza) >= 3
                && !HoldFusions() && Bot.HasInExtra(CardId.Vagrada))
                return CardId.Vagrada;
            // Duza can still send the second copy above Bodhi on this chain.
            if (!HoldFusions() && Bodies().Count >= 4 && !Field(CardId.Infinity) && Grave(CardId.Unification) && Bot.HasInExtra(CardId.Infinity))
                return CardId.Infinity;
            return base.FusionGoal();
        }

        protected override int[] RevivalOrder()
        {
            if (WithVajra() && Field(CardId.Infinity) && !Field(CardId.Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Unification)) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (Field(CardId.Infinity) && Hand(CardId.Pritima))
                return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
            if (Field(CardId.Infinity) && !Field(CardId.Pritima) && Duel.CurrentChainInfo.Count(c =>
                c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Unification)) >= 2)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            return new[] { CardId.Duza, CardId.Pritima, CardId.Vijam };
        }

        protected override int[] RecoverySearch(int source)
        {
            if (source == C.Vagrada && !WithVajra() && Field(C.Infinity) && Hand(C.Vijam)
                && Grave(C.Dharma) && Field(C.Bodhi) && Bot.GetFaceupMonsters().Count(c => c.Id == C.Duza) >= 3
                && !Hand(C.Causality) && !Bot.HasInSpellZone(C.Causality) && !Flooded((int)Floodgate.Necrovalley))
                return new[] { C.Causality, C.Pritima, C.Duza };
            if (source == CardId.Vagrada && WithVajra() && Field(CardId.Infinity) && Hand(CardId.Vijam)
                && !Hand(CardId.Causality) && !Bot.HasInSpellZone(CardId.Causality))
                return new[] { CardId.Causality, CardId.Pritima, CardId.Duza };
            if (source == CardId.Vagrada && WithVajra() && !Field(CardId.Infinity) && Field(CardId.Bodhi)
                && Field(CardId.Pritima) && Bodies().Count >= 4)
                return Grave(Vajra) || Hand(Vajra)
                    ? new[] { CardId.Vijam, CardId.Causality, CardId.Duza }
                    : new[] { Vajra, CardId.Vijam, CardId.Causality };
            if (source == CardId.Alditia && Hand(CardId.Bodhi) && !Field(CardId.Pritima) && !Hand(CardId.Pritima))
                return new[] { CardId.Pritima, CardId.Karma, CardId.Dimension, CardId.Causality };
            if (source == CardId.Vagrada && Field(CardId.Infinity) && (Hand(CardId.Vijam) || Grave(CardId.Karma)))
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (Field(CardId.Infinity) && (Hand(CardId.Causality) || Bot.HasInSpellZone(CardId.Causality)) && EnemyBoard())
                return new[] { CardId.Wave, CardId.Vijam, CardId.Duza, CardId.Karma };
            return base.RecoverySearch(source);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min,
            int max, int hint, bool cancelable)
        {
            if (source == Vajra)
            {
                if (!ResolvingVajra(hint != HintMsg.AddToHand))
                    return null;
                if (hint == HintMsg.AddToHand)
                {
                    var offered = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck).ToList();
                    int pick = SearchTarget(offered.Select(c => c.Id));
                    return pick == 0 ? null : Prefer(offered, min, max, pick);
                }
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Grave))
                    return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, CardId.Vijam);
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Prefer(cards, min, max, FusionGoal(), CardId.Vagrada, CardId.Infinity);
                if (hint == HintMsg.FusionMaterial)
                {
                    var bodies = cards.Where(c => c.Controller == 0 && c.IsCode(CardId.Vijam, CardId.Duza, CardId.Pritima))
                        .OrderBy(c => c.Location == CardLocation.Hand).ThenBy(c => c.IsCode(CardId.Vijam)).Distinct().Take(Math.Max(1, min)).ToList();
                    if (bodies.Count == Math.Max(1, min) && bodies.Count <= max)
                        return bodies;
                    if (cancelable)
                        return new List<ClientCard>();
                }
                return null;
            }
            if (source != CardId.Wave)
                return base.SelectRoute(source, cards, min, max, hint, cancelable);
            if (hint == HintMsg.Self)
                return Prefer(cards, min, max, CardId.Infinity, CardId.Vagrada, CardId.Alditia, CardId.Duza, CardId.Pritima);
            if (hint == HintMsg.Remove)
            {
                int count = Math.Min(max, cards.Count(c => c.Controller == 0 && c.IsCode(CardId.Duza, CardId.Pritima)));
                return Prefer(cards, Math.Max(min, count), max, CardId.Pritima, CardId.Duza, CardId.Vijam);
            }
            return Threat(cards, min, max);
        }
    }
}
