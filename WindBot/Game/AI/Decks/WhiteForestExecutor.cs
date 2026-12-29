using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The Azamina variant reuses these Forest prompts but starts its own Fusion
    // priorities before registering the common Synchro lines.
    [Deck("WhiteForest", "AI_WhiteForest")]
    public class WhiteForestExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Astellar = 25592142; // Astellar of the White Forest
            public const int Silvy = 98385955; // Silvy of the White Forest
            public const int Elzette = 61980241; // Elzette of the White Forest
            public const int Rucia = 24779554; // Rucia of the White Forest
            public const int AzaminaElzette = 38648860; // Elzette, Azamina of the White Forest
            public const int Diabellze = 60145298; // Diabellze the White Witch
            public const int Vengeance = 23151193; // Diabellstar Vengeance
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int Witch = 4398189; // Witch of the White Forest
            public const int Tales = 99289828; // Tales of the White Forest
            public const int Filia = 78293584; // Filia Diabell
            public const int Spoils = 3496543; // Sinful Spoils of the White Forest
            public const int Terraforming = 73628505; // Terraforming
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Woes = 62995268; // Woes of the White Forest
            public const int Morrian = 53329234; // Sinful Spoils of Slumber - Morrian
            public const int Curse = 64998567; // Curse of Diabell
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Rciela = 77313225; // Rciela, Sinister Soul of the White Forest
            public const int Silvera = 41924516; // Silvera, Wolf Tamer of the White Forest
            public const int Diabell = 14307929; // Diabell, Queen of the White Forest
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int TriEdge = 52445243; // Tri-Edge Master
            public const int Malong = 93125329; // Golden Cloud Beast - Malong
            public const int Coral = 42566602; // Coral Dragon

            // Other card references
            public const int Phantasmal = 7894706; // The Chaotic Phantasmal Sacred Beasts
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Kristya = 59509952; // Archlord Kristya
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int Necrovalley = 47355498; // Necrovalley
            public const int UltimateFalcon = 86221741; // Raidraptor - Ultimate Falcon
            public const int RisingRebellionFalcon = 71222868; // Raidraptor - Rising Rebellion Falcon
            public const int FullArmorMaster = 54082269; // Blackwing Full Armor Master
            public const int Howitzer = 87182127; // Ancient Gear Howitzer
            public const int IndependentNightingale = 76815942; // Lyrilusc - Independent Nightingale
            public const int ExodiaIncarnate = 58604027; // The Legendary Exodia Incarnate
        }

        // A paid cost can trigger Astellar and the reset even if the search is
        // negated. Only observed links count as uses. Recheck the zones for results.
        private readonly HashSet<int> _started = new HashSet<int>();
        private readonly HashSet<int> _graveEffects = new HashSet<int>();
        private ClientCard _spentBaronne;
        private ClientCard _answeredBody;
        private ClientCard _materialTrigger;
        private ClientCard _silvyBeforeWoes;
        private WoesRecovery _woesRecovery;
        private ClientCard _talesSilvy;
        private ClientCard _spoilsSilvy;
        private ChainInfo _rcielaSearch;
        private ClientCard _rcielaTales;

        public WhiteForestExecutor(GameAI ai, Duel duel) : this(ai, duel, true)
        {
        }

        protected WhiteForestExecutor(GameAI ai, Duel duel, bool pure) : base(ai, duel)
        {
            _pure = pure;
            if (pure)
            {
                if (AI.Game != null && AI.Game.Connection != null)
                    AI.Game.Connection.Disconnected += error =>
                    {
                        _lifetime.Cancel();
                        Retire(false);
                    };
                AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, ClearBlocker);
                AddExecutor(ExecutorType.Activate, CardId.Tales, ProtectResetTales);
                AddExecutor(ExecutorType.Activate, PlanOffer);
                AddExecutor(ExecutorType.SpSummon, PlanOffer);
                AddExecutor(ExecutorType.Summon, PlanOffer);
                RegisterForest();
                FinishRoutes();
                AddExecutor(ExecutorType.MonsterSet, EmergencySet);
            }
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            _silvyBeforeWoes = null;
            if (_pure && Duel.Player == 1 && Duel.CurrentChain.Count == 0
                && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.SpellZone
                    && c.Id == CardId.Woes && c.IsFacedown() && !c.IsDisabled()))
                _silvyBeforeWoes = cards.FirstOrDefault(c => c.Controller == 0
                    && c.Location == CardLocation.Grave && c.Id == CardId.Silvy);
            _materialTrigger = null;
            // Put the material search below Queen's graveyard recovery or
            // Silvera's flip. Rciela retains her own search priority.
            if (Duel.CurrentChain.Count == 0 && cards.Any(c => c.Controller == 0
                && c.Location == CardLocation.MonsterZone && (c.Id == CardId.Diabell || _pure && c.Id == CardId.Silvera)))
                _materialTrigger = cards.FirstOrDefault(c => c.Controller == 0
                    && c.Location == CardLocation.Grave && c.Id == CardId.AzaminaElzette);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            _silvyBeforeWoes = null;
            _materialTrigger = null;
            if (_pure && player == 1)
            {
                _answeredBody = null;
                Retire(true);
            }
            if (_pure && player == 0 && card != null && card.Id == CardId.Vengeance
                && card.Location != CardLocation.MonsterZone)
                _vengeanceUsed = true;
            if (player == 0 && card != null)
            {
                if (card.Location == CardLocation.Grave)
                    _graveEffects.Add(card.Id);
                else
                    _started.Add(card.Id);
            }
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            Retire(false);
            _silvyBeforeWoes = null;
            _rcielaSearch = null;
            _rcielaTales = null;
            _spoilsSilvy = null;
            _normalSpent = _darkLock = _witchTuner = _vengeanceUsed = false;
            _summons = 0;
            _answeredBody = null;
            if (Duel.Turn <= 1)
                _morrianReset = false;
            _started.Clear();
            _graveEffects.Clear();
            if (Duel.Turn <= 1)
                _spentBaronne = null;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (_pure && link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(CardId.Witch) && link.ActivateDescription == Util.GetStringId(CardId.Witch, 2))
                    _witchTuner = true;
                if (Duel.IsCurrentSolvingChainNegated())
                    Retire(true);
                else if (link.IsActivateCode(CardId.AshBlossomJoyousSpring) && Duel.SolvingChainIndex >= 2)
                {
                    ChainInfo prior = Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2];
                    if (prior.ActivatePlayer == 1 && prior.ActivateLocation == CardLocation.MonsterZone
                        && prior.RelatedCard.Location == CardLocation.MonsterZone && prior.RelatedCard.Controller == 1)
                        _answeredBody = prior.RelatedCard;
                }
            }
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Baronne) &&
                link.ActivateDescription == Util.GetStringId(CardId.Baronne, 1) &&
                link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup())
                _spentBaronne = link.RelatedCard;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (_pure && card != null)
            {
                if (card == _talesSilvy)
                    _talesSilvy = null;
                if (card == _spoilsSilvy)
                    _spoilsSilvy = null;
                if (card.Id == CardId.Silvy && previousControler == 0 && currentControler == 0
                    && previousLocation == (int)CardLocation.Hand && currentLocation == (int)CardLocation.MonsterZone)
                {
                    ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                    if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Spoils))
                        _spoilsSilvy = card;
                }
                // Rciela sends one Spell/Trap while building its link. A
                // previous Tales in the graveyard has no pending reset.
                if (card == _rcielaTales)
                {
                    _rcielaTales = null;
                    _rcielaSearch = null;
                }
                if (card.Id == CardId.Tales && previousControler == 0 && currentControler == 0
                    && (previousLocation == (int)CardLocation.Hand || previousLocation == (int)CardLocation.SpellZone)
                    && currentLocation == (int)CardLocation.Grave && Duel.SolvingChainIndex == 0)
                {
                    ChainInfo link = RouteLink();
                    if (link != null && link.ActivateLocation == CardLocation.MonsterZone
                        && link.IsActivateCode(CardId.Rciela) && link.ActivateDescription == Util.GetStringId(CardId.Rciela, 0))
                    {
                        _rcielaSearch = link;
                        _rcielaTales = card;
                    }
                }
                if (_woesRecovery != null)
                {
                    if (card == _woesRecovery.Recruit || card == _woesRecovery.Silvera
                        || !_woesRecovery.ChoseSilvera && _woesRecovery.Pair.Contains(card))
                        _woesRecovery = null;
                    else if (Duel.GetCurrentSolvingChainInfo() == _woesRecovery.Link && previousControler == 0
                        && currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone)
                    {
                        if (previousLocation == (int)_woesRecovery.RecruitFrom && card.Id == CardId.Silvy)
                            _woesRecovery.Recruit = card;
                        if (previousLocation == (int)CardLocation.Extra && card.Id == CardId.Silvera && _woesRecovery.ChoseSilvera)
                            _woesRecovery.Silvera = card;
                    }
                }
                if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone
                    && previousLocation != currentLocation && Duel.Player == 0)
                    _summons++;
                if (currentControler == 0 && currentLocation == (int)CardLocation.Hand
                    && previousLocation == (int)CardLocation.Deck)
                {
                    ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                    if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Witch)
                        && link.ActivateDescription != Util.GetStringId(CardId.Witch, 2))
                        _darkLock = true;
                }
                if (card.Id == CardId.Morrian && (previousControler == 0 || currentControler == 0))
                    _morrianReset = currentLocation == (int)CardLocation.SpellZone && previousLocation == (int)CardLocation.Grave;
            }
            if (card == _answeredBody)
                _answeredBody = null;
            if (card == _spentBaronne && currentLocation != (int)CardLocation.MonsterZone)
                _spentBaronne = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card != null && (currentPosition & (int)CardPosition.FaceDown) != 0)
            {
                if (card == _talesSilvy)
                    _talesSilvy = null;
                if (_woesRecovery != null && (card == _woesRecovery.Recruit || card == _woesRecovery.Silvera))
                    _woesRecovery = null;
            }
            if (card == _answeredBody)
                _answeredBody = null;
            if (card == _spentBaronne && (currentPosition & (int)CardPosition.FaceDown) != 0)
                _spentBaronne = null;
        }

        protected bool Used(int id)
        {
            return _started.Contains(id);
        }

        protected bool UsedGrave(int id)
        {
            return _graveEffects.Contains(id);
        }

        protected bool Backrow(int id)
        {
            return Bot.HasInHandOrInSpellZone(id);
        }

        protected IEnumerable<ClientCard> Costs()
        {
            // Morrian's own reset banishes it when it leaves the field, so it
            // cannot be sent to the GY to activate a monster effect.
            return Bot.GetSpells().Where(c => !_pure || !_morrianReset || c.Id != CardId.Morrian)
                .Concat(Bot.Hand.Where(c => c.IsSpell() || c.IsTrap()));
        }

        private bool CanReset(ClientCard c)
        {
            return c.IsCode(CardId.Tales, CardId.Woes, CardId.Spoils) && !UsedGrave(c.Id);
        }

        private bool HasLevel(int level, bool tuner)
        {
            return Bot.GetFaceupMonsters().Any(c => c.Level == level && c.IsTuner() == tuner);
        }

        private bool CanSilveraFlip(ClientCard monster)
        {
            if (monster.HasType(CardType.Link | CardType.Token))
                return false;
            // Silvera does not target. Only exclude known immunity to other
            // cards' effects while the monster's continuous effect is live.
            return !_pure || monster.IsDisabled() || !monster.IsCode(CardId.UltimateFalcon,
                CardId.RisingRebellionFalcon, CardId.FullArmorMaster, CardId.Howitzer,
                CardId.IndependentNightingale, CardId.ExodiaIncarnate);
        }

        private bool CanFlip()
        {
            return Enemy.GetFaceupMonsters().Any(CanSilveraFlip);
        }

        private bool SilveraEnabled()
        {
            return !DefaultCheckWhetherCardIdIsNegated(CardId.Silvera)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true);
        }

        protected bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        // The pure Forest has no Fusion package. Its model is installed only by
        // the pure constructor. The Azamina executor owns its own opening policy.
        private static readonly int[] ForestMain =
        {
            CardId.Astellar, CardId.Silvy, CardId.Elzette, CardId.Rucia, CardId.AzaminaElzette,
            CardId.Diabellze, CardId.Vengeance, CardId.AshBlossomJoyousSpring, CardId.MaxxC,
            CardId.EffectVeiler, CardId.Witch, CardId.Tales, CardId.Filia, CardId.Spoils, CardId.Terraforming,
            CardId.CalledByTheGrave, CardId.Woes, CardId.Morrian, CardId.Curse, CardId.InfiniteImpermanence
        };
        private static readonly int[] ForestExtra =
        {
            CardId.Rciela, CardId.Silvera, CardId.Diabell, CardId.Baronne, CardId.TriEdge, CardId.Malong, CardId.Coral
        };
        private static readonly int[] Resettable = { CardId.Tales, CardId.Spoils, CardId.Woes };
        private static readonly SemaphoreSlim ForestSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly bool _pure;
        private MainPhase _packet;
        private Choice _choice;
        private Step _committed;
        private Position _expected;
        private int _searchCount, _divergences, _alternatives, _depth, _summons;
        private int _elapsedMs, _queueMs, _completedDepth, _nodes, _timeouts;
        private bool _normalSpent, _darkLock, _witchTuner, _morrianReset, _vengeanceUsed;

        private struct Body
        {
            public int Id, Name, Zone, Level, Attack;
            public bool Tuner, Synchro, FaceUp, Disabled, Dark, InAttack, Caster, Illusion;
        }

        // Every member consumed by the rules is a value or an isolated collection.
        // No ClientCard, Duel, selection queues or hidden deck slots enter a branch.
        private sealed class Position
        {
            public List<int> Hand, Deck, Extra, Grave, Removed, Back;
            public List<Body> Field;
            public HashSet<int> Activated, GraveUsed, Negated;
            public Dictionary<int, Body> Definitions;
            public HashSet<int> Spells, Traps;
            public bool Normal, Search, Draw, DarkLock, WitchTuner, MorrianReset, VengeanceUsed;
            public bool NoSpecial, NoSpellCost, BanishMonsters, SkillDrain, GraveLock, Battle;
            public bool Maxx, Fuwalos, Purulia, Nyalus, SpentBaronne;
            public int DefendingAttack;
            public int Turn, Summons, EnemyLife, EnemyCards, EnemyMonsters, FlipTargets, Life;
            public int Risk, RivalDraws, UnknownDraws, RemovedThreats;

            public Position Copy()
            {
                var next = (Position)MemberwiseClone();
                next.Hand = new List<int>(Hand);
                next.Deck = new List<int>(Deck);
                next.Extra = new List<int>(Extra);
                next.Grave = new List<int>(Grave);
                next.Removed = new List<int>(Removed);
                next.Back = new List<int>(Back);
                next.Field = new List<Body>(Field);
                next.Activated = new HashSet<int>(Activated);
                next.GraveUsed = new HashSet<int>(GraveUsed);
                // The card definitions and name negations are read-only during a search.
                return next;
            }

            public bool Has(int id)
            {
                foreach (Body c in Field)
                    if (c.Id == id && c.FaceUp)
                        return true;
                return false;
            }

            public bool Live(int id)
            {
                foreach (Body c in Field)
                    if (c.Id == id && c.FaceUp && !c.Disabled)
                        return true;
                return false;
            }

            public bool Access(int id)
            {
                return Hand.Contains(id) || Back.Contains(id);
            }

            public bool Fresh(int id)
            {
                return !Activated.Contains(id) && !Negated.Contains(id);
            }

            public bool HasCost
            {
                get
                {
                    return !NoSpellCost && (Back.Any(i => i != CardId.Morrian || !MorrianReset)
                        || Hand.Any(i => Spells.Contains(i) || Traps.Contains(i)));
                }
            }

            public bool Room { get { return Field.Count(c => c.Zone < 5) < 5; } }

            public bool Matches(Position actual)
            {
                return Turn == actual.Turn && Search == actual.Search && DarkLock == actual.DarkLock
                    && Maxx == actual.Maxx && Fuwalos == actual.Fuwalos && Purulia == actual.Purulia && Nyalus == actual.Nyalus
                    && NoSpellCost == actual.NoSpellCost && NoSpecial == actual.NoSpecial && GraveLock == actual.GraveLock
                    && Normal == actual.Normal && WitchTuner == actual.WitchTuner && MorrianReset == actual.MorrianReset
                    && EnemyCards == actual.EnemyCards && EnemyMonsters == actual.EnemyMonsters
                    && Removed.OrderBy(i => i).SequenceEqual(actual.Removed.OrderBy(i => i))
                    && Hand.OrderBy(i => i).SequenceEqual(actual.Hand.OrderBy(i => i))
                    && Grave.OrderBy(i => i).SequenceEqual(actual.Grave.OrderBy(i => i))
                    && Extra.OrderBy(i => i).SequenceEqual(actual.Extra.OrderBy(i => i))
                    && Deck.OrderBy(i => i).SequenceEqual(actual.Deck.OrderBy(i => i))
                    && Back.OrderBy(i => i).SequenceEqual(actual.Back.OrderBy(i => i))
                    && Field.Count == actual.Field.Count && Field.All(c => actual.Field.Any(a => a.Id == c.Id
                        && a.Name == c.Name && a.Level == c.Level && a.Tuner == c.Tuner && a.Disabled == c.Disabled));
            }
        }

        private sealed class PickIntent
        {
            public int Source, Hint, Target;
            public CardLocation Location;
        }

        private sealed class Step
        {
            public readonly ExecutorType Kind;
            public readonly int Id;
            public readonly CardLocation From;
            public readonly int Description;
            public int FiliaMode;
            public int Target, Payment;
            public int[] Materials = new int[0];
            public List<PickIntent> Prompts;

            public Step(ExecutorType kind, int id, CardLocation from, int desc = -1)
            {
                Kind = kind;
                Id = id;
                From = from;
                Description = desc;
            }

            public void Pick(int source, int hint, int id, CardLocation location)
            {
                // Only the first transition can own a live prompt.
                if (Prompts != null)
                    Prompts.Add(new PickIntent { Source = source, Hint = hint, Target = id, Location = location });
            }
        }

        private sealed class Choice
        {
            public Offer Match;
            public Step First;
            public Position After;
            public int Score, Alternatives, Depth;
        }

        private Position Observe()
        {
            if (!Bot.DeckTrackingActive || Bot.Hand.Count > 60 || Bot.ExtraDeck.Count > 15
                || Bot.Hand.Any(c => c == null || !ForestMain.Contains(c.Id))
                || Bot.ExtraDeck.Any(c => c == null || !ForestExtra.Contains(c.Id)))
                return null;
            var state = new Position
            {
                Turn = Duel.Turn, Life = Bot.LifePoints, EnemyLife = Enemy.LifePoints,
                EnemyCards = Enemy.GetFieldCount(), EnemyMonsters = Enemy.GetMonsterCount(),
                DefendingAttack = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsMonsterDangerous())
                    .Select(c => c.GetAttackPower()).DefaultIfEmpty(-1).First(),
                FlipTargets = Enemy.GetFaceupMonsters().Count(CanSilveraFlip),
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Back = Bot.GetSpells().Select(c => c.Id).ToList(), Deck = new List<int>(), Field = new List<Body>(),
                Definitions = new Dictionary<int, Body>(), Spells = new HashSet<int>(), Traps = new HashSet<int>(),
                Activated = new HashSet<int>(_started), GraveUsed = new HashSet<int>(_graveEffects),
                Negated = new HashSet<int>(), Normal = !_normalSpent, Search = DefaultCheckWhetherBotCanSearch(),
                Draw = DefaultCheckWhetherBotCanDraw(), Summons = _summons, DarkLock = _darkLock, WitchTuner = _witchTuner,
                SpentBaronne = _spentBaronne != null, MorrianReset = _morrianReset, VengeanceUsed = _vengeanceUsed,
                Battle = Duel.MainPhase.CanBattlePhase,
                NoSpellCost = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand),
                BanishMonsters = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                GraveLock = Enemy.HasInSpellZone(CardId.Necrovalley, true, true),
                SkillDrain = Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                NoSpecial = Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()
                    && c.IsCode(CardId.FossilDyna, CardId.Kristya, CardId.VanityFiend)),
                Maxx = enemyResolvedEffectIdList.Contains(CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Nyalus = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus)
            };
            foreach (int id in ForestMain.Concat(ForestExtra))
            {
                var data = YGOSharp.OCGWrapper.NamedCard.Get(id);
                if (data == null)
                    return null;
                if (ForestMain.Contains(id))
                {
                    int count = Bot.GetCardCountInDeck(id);
                    if (count < 0 || count > 3)
                        return null;
                    state.Deck.AddRange(Enumerable.Repeat(id, count));
                }
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    state.Negated.Add(id);
                if (data.HasType(CardType.Spell))
                    state.Spells.Add(id);
                if (data.HasType(CardType.Trap))
                    state.Traps.Add(id);
                state.Definitions[id] = new Body
                {
                    Id = id, Name = id, FaceUp = true, Level = data.Level, Attack = data.Attack,
                    Tuner = data.HasType(CardType.Tuner), Synchro = data.HasType(CardType.Synchro),
                    Dark = data.Attribute == (int)CardAttribute.Dark,
                    Illusion = data.Race == (int)CardRace.Illusion,
                    Caster = data.Race == (int)CardRace.SpellCaster || data.Race == (int)CardRace.Illusion
                };
            }
            if ((Bot.Deck.Count != 0 && state.Deck.Count != Bot.Deck.Count)
                || !state.Definitions[CardId.Rciela].Tuner || !state.Definitions[CardId.Silvy].Tuner
                || state.Definitions[CardId.TriEdge].Tuner || state.Definitions[CardId.Elzette].Level != 2)
                return null;
            for (int zone = 0; zone < Bot.MonsterZone.Length; ++zone)
            {
                var c = Bot.MonsterZone[zone];
                if (c == null)
                    continue;
                state.Field.Add(new Body
                {
                    Id = c.Id, Name = c.CurrentCode, Zone = zone, FaceUp = c.IsFaceup(), Level = c.Level,
                    Attack = c.GetAttackPower(), InAttack = c.IsAttack(), Tuner = c.IsTuner(),
                    Synchro = c.HasType(CardType.Synchro), Disabled = DefaultCheckWhetherCardIsNegated(c),
                    Illusion = c.HasRace(CardRace.Illusion),
                    Caster = c.HasRace(CardRace.SpellCaster | CardRace.Illusion), Dark = c.HasAttribute(CardAttribute.Dark)
                });
            }
            return state;
        }


        private static readonly int[] SearchMonsters =
        {
            CardId.Astellar, CardId.Elzette, CardId.AzaminaElzette, CardId.Silvy, CardId.Rucia, CardId.Diabellze
        };

        private static readonly int[] ForestSynchros = { CardId.Rciela, CardId.Silvera, CardId.Diabell };

        private static bool IsForest(int id)
        {
            return SearchMonsters.Contains(id) || ForestSynchros.Contains(id);
        }

        private static Step Activate(int id, CardLocation from, int index = 0)
        {
            return new Step(ExecutorType.Activate, id, from, index < 0 ? 0 : id * 16 + index);
        }

        private static int CostValue(Position s, int source, int id)
        {
            if (id == CardId.Tales && source == CardId.Rciela && !s.GraveUsed.Contains(id))
                return 0;
            if (id == CardId.Woes && source == CardId.Elzette && !s.GraveUsed.Contains(id))
                return 0;
            if (id == CardId.Morrian && !s.GraveUsed.Contains(id))
                return 1;
            if (Resettable.Contains(id) && !s.GraveUsed.Contains(id))
                return 2;
            if (id == CardId.Witch && s.Back.Contains(id))
                return source == CardId.Astellar && !s.WitchTuner ? 12 : 3;
            if (id == CardId.Tales && s.Activated.Contains(id))
                return 3;
            if (id == CardId.CalledByTheGrave || id == CardId.Woes || id == CardId.Morrian)
                return 10;
            return id == CardId.InfiniteImpermanence ? 8 : 5;
        }

        private static IEnumerable<int> Payments(Position s, int source)
        {
            if (s.NoSpellCost)
                yield break;
            foreach (int id in s.Back.Concat(s.Hand).Distinct()
                .Where(i => (s.Spells.Contains(i) || s.Traps.Contains(i)) && !(s.MorrianReset && i == CardId.Morrian))
                .OrderBy(i => CostValue(s, source, i)).Take(3))
                yield return id;
        }

        private static int FirstAvailable(Position s, params int[] ids)
        {
            return ids.FirstOrDefault(id => s.Deck.Contains(id) && !s.Access(id) && !s.Has(id));
        }

        private static IEnumerable<Step> Plays(Position s)
        {
            bool two = s.Field.Any(c => c.FaceUp && c.Level == 2 && !c.Tuner);
            bool tuner = s.Field.Any(c => c.FaceUp && c.Level >= 4 && c.Tuner);
            bool caster = s.Field.Any(c => c.FaceUp && c.Caster);
            if (!s.NoSpecial)
            {
                foreach (Body a in s.Field.Where(c => c.FaceUp && c.Tuner && c.Level > 0))
                foreach (Body b in s.Field.Where(c => c.FaceUp && !c.Tuner && c.Level > 0))
                foreach (int id in s.Extra.Distinct())
                {
                    Body def = s.Definitions[id];
                    // Each new Silvera can flip a fresh board, even with the
                    // previous copy still face-up. Climb consumes the targets.
                    if (def.Level != a.Level + b.Level || (def.Dark && s.DarkLock)
                        || (id == CardId.Silvera ? s.FlipTargets == 0 || s.SkillDrain || s.Negated.Contains(id) : s.Has(id))
                        || id == CardId.Coral || id == CardId.Malong)
                        continue;
                    if (id == CardId.Rciela && s.Fresh(id) && s.Search && !s.SkillDrain && s.HasCost)
                    {
                        bool revive = b.Id == CardId.Astellar || s.Grave.Contains(CardId.Astellar);
                        int best = a.Id == CardId.Rucia && b.Id == CardId.Astellar && s.Fresh(CardId.Astellar)
                            && s.Fresh(CardId.Tales) && !s.Access(CardId.Tales) && s.Deck.Contains(CardId.Tales)
                            ? CardId.Tales : FirstAvailable(s, CardId.Woes, CardId.Tales, CardId.AzaminaElzette);
                        int extension = FirstAvailable(s, CardId.Elzette, CardId.AzaminaElzette, CardId.Diabellze);
                        if (s.Activated.Contains(CardId.Elzette))
                            extension = FirstAvailable(s, CardId.Diabellze, CardId.AzaminaElzette);
                        foreach (int cost in Payments(s, id).Take(2))
                        foreach (int target in (revive ? new[] { best, extension } : new[] { extension, best }).Distinct())
                        {
                            if (target != 0)
                                yield return new Step(ExecutorType.SpSummon, id, CardLocation.Extra)
                                {
                                    Materials = new[] { a.Zone, b.Zone }, Payment = cost, Target = target
                                };
                        }
                    }
                    else
                        yield return new Step(ExecutorType.SpSummon, id, CardLocation.Extra)
                        {
                            Materials = new[] { a.Zone, b.Zone }
                        };
                }
            }

            if (s.Search && s.Hand.Contains(CardId.Witch) && s.Fresh(CardId.Witch) && !s.Back.Contains(CardId.Witch))
            {
                foreach (int id in SearchMonsters)
                {
                    if (!s.Deck.Contains(id) || s.Has(id) || s.Hand.Contains(id) || !s.Fresh(id)
                        || !s.Normal && id == CardId.Astellar || id == CardId.Diabellze && !s.HasCost
                        || id == CardId.Rucia && !caster && !two && !(s.Normal && s.Hand.Contains(CardId.Astellar)))
                        continue;
                    Step step = Activate(CardId.Witch, CardLocation.Hand, -1);
                    step.Target = id;
                    yield return step;
                }
            }
            if (s.Back.Contains(CardId.Witch) && !s.WitchTuner && two && s.Has(CardId.Diabell)
                && !s.Has(CardId.Baronne) && s.Extra.Contains(CardId.Baronne))
            {
                Step grant = Activate(CardId.Witch, CardLocation.SpellZone, 2);
                grant.Target = s.Field.First(c => c.FaceUp && c.Level == 2 && !c.Tuner).Id;
                if (IsForest(grant.Target))
                    yield return grant;
            }
            if (s.Search && s.Access(CardId.Tales) && caster && s.Fresh(CardId.Tales))
            {
                foreach (int id in SearchMonsters.Where(i => s.Deck.Contains(i) && !s.Has(i) && !s.Hand.Contains(i) && s.Fresh(i)))
                {
                    if (id == CardId.Astellar && !s.Normal || id == CardId.Silvy && !s.Normal
                        || id == CardId.Rucia && !two && !s.Hand.Contains(CardId.Elzette))
                        continue;
                    Step step = Activate(CardId.Tales,
                        s.Back.Contains(CardId.Tales) ? CardLocation.SpellZone : CardLocation.Hand, -1);
                    step.Target = id;
                    yield return step;
                }
            }
            // Filia chooses the card before offering the mode. Summoning
            // from Deck does not require the ability to add cards to hand.
            // Both offers may coexist. Spending a set copy frees a zone and
            // keeps the other copy available as a send cost.
            foreach (CardLocation from in new[] { CardLocation.SpellZone, CardLocation.Hand })
            {
                if (!s.Fresh(CardId.Filia) || !(from == CardLocation.Hand ? s.Hand : s.Back).Contains(CardId.Filia)
                    || from == CardLocation.Hand && s.Back.Count(i => i != CardId.Witch) >= 5)
                    continue;
                int search = s.Grave.Contains(CardId.Vengeance) ? FirstAvailable(s, CardId.Diabellze)
                    : FirstAvailable(s, CardId.Vengeance, CardId.Diabellze);
                foreach (int target in new[] { CardId.Vengeance, CardId.Diabellze })
                {
                    if (!s.Deck.Contains(target))
                        continue;
                    if (!s.NoSpecial && s.Field.Count == 0 && s.EnemyMonsters > 0 && s.Room)
                    {
                        Step summon = Activate(CardId.Filia, from, -1);
                        summon.Target = target;
                        summon.FiliaMode = 1152;
                        yield return summon;
                    }
                    if (s.Search && search == target && !s.Hand.Contains(target) && !s.Has(target))
                    {
                        Step add = Activate(CardId.Filia, from, -1);
                        add.Target = target;
                        add.FiliaMode = 1190;
                        yield return add;
                    }
                }
            }
            if (s.Normal && s.Room)
            {
                foreach (int id in s.Hand.Distinct().Where(i => SearchMonsters.Contains(i) && i != CardId.Diabellze))
                {
                    if (id == CardId.Silvy || id == CardId.Astellar || s.Access(CardId.Tales)
                        || s.Definitions[id].Tuner && two || !s.Definitions[id].Tuner && tuner)
                        yield return new Step(ExecutorType.Summon, id, CardLocation.Hand);
                }
            }
            if (!s.Room || s.NoSpecial)
                yield break;
            if (s.Live(CardId.Astellar) && s.Fresh(CardId.Astellar))
            {
                int target = s.Fresh(CardId.Silvy) && s.Deck.Contains(CardId.Silvy)
                    ? CardId.Silvy : FirstAvailable(s, CardId.Rucia, CardId.Silvy, CardId.EffectVeiler);
                if (target != 0)
                foreach (int cost in Payments(s, CardId.Astellar))
                {
                    Step recruit = Activate(CardId.Astellar, CardLocation.MonsterZone);
                    recruit.Target = target;
                    recruit.Payment = cost;
                    yield return recruit;
                }
            }
            // Elzette needs an addable monster to start. A restriction imposed
            // after payment can still leave the summoned body for the next menu.
            if (s.Search && s.Hand.Contains(CardId.Elzette) && s.Fresh(CardId.Elzette))
            {
                foreach (int cost in Payments(s, CardId.Elzette).Take(2))
                foreach (int id in new[] { CardId.Silvy, CardId.Rucia, CardId.Diabellze, CardId.AzaminaElzette })
                {
                    if (!s.Deck.Contains(id) || s.Hand.Contains(id) || s.Has(id)
                        || id == CardId.Silvy && (!s.Normal || !s.Fresh(id))
                        || id == CardId.Rucia && !s.Fresh(id) || id == CardId.AzaminaElzette && !tuner)
                        continue;
                    Step summon = Activate(CardId.Elzette, CardLocation.Hand);
                    summon.Payment = cost;
                    summon.Target = id;
                    yield return summon;
                }
            }
            if (s.Hand.Contains(CardId.AzaminaElzette) && s.Fresh(CardId.AzaminaElzette))
            {
                foreach (int target in s.Hand.Distinct().Where(IsForest))
                {
                    Step reveal = Activate(CardId.AzaminaElzette, CardLocation.Hand);
                    reveal.Target = target;
                    yield return reveal;
                }
            }
            if (s.Hand.Contains(CardId.Rucia) && s.Fresh(CardId.Rucia)
                && s.Field.Any(c => c.FaceUp && IsForest(c.Name)))
                yield return Activate(CardId.Rucia, CardLocation.Hand);
            if (s.Hand.Contains(CardId.Diabellze) && s.Fresh(CardId.Diabellze) && !s.Has(CardId.Diabellze))
            {
                foreach (int cost in Payments(s, CardId.Diabellze))
                {
                    Step summon = Activate(CardId.Diabellze, CardLocation.Hand);
                    summon.Payment = cost;
                    yield return summon;
                }
            }
            if (!s.GraveLock)
            {
                foreach (int id in new[] { CardId.Silvy, CardId.Rucia })
                {
                    if (s.GraveUsed.Contains(id) || !s.Grave.Contains(id) || s.Negated.Contains(id)
                        || s.Has(CardId.Diabell) && two && s.Back.Contains(CardId.Witch) && !s.WitchTuner
                            && s.Hand.Contains(CardId.Diabellze) && s.Extra.Contains(CardId.Baronne))
                        continue;
                    foreach (int synchro in s.Grave.Distinct().Where(ForestSynchros.Contains))
                    {
                        Step revive = Activate(id, CardLocation.Grave, id == CardId.Silvy ? 1 : 2);
                        revive.Target = synchro;
                        yield return revive;
                    }
                }
            }
            if (!s.Has(CardId.Vengeance) && !s.VengeanceUsed && !s.Negated.Contains(CardId.Vengeance)
                && (s.Hand.Contains(CardId.Vengeance) || !s.GraveLock && s.Grave.Contains(CardId.Vengeance)))
            {
                IEnumerable<int> pool = s.GraveLock ? s.Hand : s.Grave.Concat(s.Hand);
                int spell = pool.OrderByDescending(i => i == CardId.Filia).FirstOrDefault(s.Spells.Contains);
                int trap = pool.OrderByDescending(i => i == CardId.Curse).FirstOrDefault(s.Traps.Contains);
                if (spell != 0 && trap != 0)
                {
                    Step revenge = Activate(CardId.Vengeance,
                        s.Grave.Contains(CardId.Vengeance) ? CardLocation.Grave : CardLocation.Hand);
                    revenge.Payment = trap;
                    revenge.Target = spell;
                    yield return revenge;
                }
            }
        }

        private static bool AddFromDeck(Position s, Step play, int source, int id)
        {
            if (!s.Search || id == 0 || !s.Deck.Remove(id))
                return false;
            play.Pick(source, source == CardId.Filia ? HintMsg.OperateCard : HintMsg.AddToHand, id, CardLocation.Deck);
            s.Hand.Add(id);
            s.Activated.Add(source);
            return true;
        }

        private static void Send(Position s, Step play, int id, CardLocation from)
        {
            bool banish = s.Spells.Contains(id) || s.Traps.Contains(id) ? s.NoSpellCost : s.BanishMonsters;
            (banish ? s.Removed : s.Grave).Add(id);
            if (id == CardId.Curse && (from == CardLocation.Hand || from == CardLocation.Deck) && s.Fresh(id)
                && !s.GraveUsed.Contains(id) && AddFromDeck(s, play, id, CardId.Filia))
                s.GraveUsed.Add(id);
        }

        private static bool Pay(Position s, Step play)
        {
            int id = play.Payment;
            bool field = s.Back.Contains(id);
            if (s.NoSpellCost || !(field ? s.Back : s.Hand).Remove(id))
                return false;
            CardLocation from = field ? CardLocation.SpellZone : CardLocation.Hand;
            play.Pick(play.Id, HintMsg.ToGrave, id, from);
            Send(s, play, id, from);
            return true;
        }

        // With Witch still available, Silvy can secure a trap before a second
        // search is needed. A resolved draw effect makes that short line useful
        // even with other starters. Purulia also taxes the Normal Summon.
        private static bool SecureWoes(Position s)
        {
            if (s.Battle || s.EnemyCards != 0 || !s.Search || s.NoSpecial || s.SkillDrain || s.Purulia
                || !s.Fresh(CardId.Silvy) || !s.Deck.Contains(CardId.Woes) || s.Access(CardId.Woes)
                || s.Negated.Contains(CardId.Woes))
                return false;
            return s.Maxx || s.Fuwalos || s.Hand.Contains(CardId.Witch) && s.Fresh(CardId.Witch)
                && !s.Hand.Any(i => i != CardId.Witch && i != CardId.Silvy
                    && (IsForest(i) || s.Spells.Contains(i) || s.Traps.Contains(i)));
        }

        private static void Enter(Position s, Step play, int id, CardLocation from, bool disabled = false)
        {
            Body c = s.Definitions[id];
            c.Zone = Enumerable.Range(0, 5).First(i => !s.Field.Any(t => t.Zone == i));
            c.Disabled = disabled || s.Negated.Contains(id) || s.SkillDrain;
            c.InAttack = true;
            s.Field.Add(c);
            if (++s.Summons == 5 && (!s.Live(CardId.Baronne) || s.SpentBaronne))
                s.Risk += s.Hand.Count == 0 ? 22 : 13;
            if (s.Maxx && from != (CardLocation)0)
                s.RivalDraws++;
            if ((from == CardLocation.Deck || from == CardLocation.Extra) && s.Fuwalos
                || (from == CardLocation.Hand || from == (CardLocation)0) && s.Purulia
                || from == CardLocation.Grave && s.Nyalus)
                s.RivalDraws++;
            if (c.Disabled || !s.Fresh(id))
                return;
            if (id == CardId.Silvy)
            {
                if ((s.Field.Count == 1 && from == (CardLocation)0
                    || from == CardLocation.Deck && (s.Maxx || s.Fuwalos)) && SecureWoes(s))
                {
                    AddFromDeck(s, play, id, CardId.Woes);
                    return;
                }
                bool two = s.Field.Any(t => t.FaceUp && t.Level == 2 && !t.Tuner);
                int target = !two && s.Fresh(CardId.Witch) && !s.Hand.Contains(CardId.AzaminaElzette)
                    ? FirstAvailable(s, CardId.Witch, CardId.Tales, CardId.Woes)
                    : FirstAvailable(s, CardId.Tales, CardId.Woes, CardId.Witch, CardId.Spoils);
                AddFromDeck(s, play, id, target);
            }
            if (id == CardId.Diabellze)
            {
                int target = s.Deck.Contains(CardId.Filia) && !s.Access(CardId.Filia) && !s.Access(CardId.Vengeance)
                    ? FirstAvailable(s, CardId.Curse, CardId.Vengeance, CardId.Spoils)
                    : FirstAvailable(s, CardId.Vengeance, CardId.Curse, CardId.Morrian);
                if (target != 0 && s.Deck.Remove(target))
                {
                    s.Activated.Add(id);
                    play.Pick(id, HintMsg.ToGrave, target, CardLocation.Deck);
                    Send(s, play, target, CardLocation.Deck);
                }
            }
        }

        private static void ResolveCosts(Position s, Step play)
        {
            // These are follow-up triggers after the chain. Live prompts and the next
            // observation still decide whether the reset and revival actually happened.
            int id = play.Payment;
            if (id != 0 && play.Id != CardId.Vengeance)
            {
                if (Resettable.Contains(id) && !s.Negated.Contains(id) && !s.GraveUsed.Contains(id)
                    && s.Back.Count(i => i != CardId.Witch) < 5 && s.Grave.Remove(id))
                {
                    s.Back.Add(id);
                    s.GraveUsed.Add(id);
                }
                if (s.Room && !s.NoSpecial && !s.GraveLock && !s.Negated.Contains(CardId.Astellar)
                    && !s.GraveUsed.Contains(CardId.Astellar) && s.Grave.Remove(CardId.Astellar))
                {
                    s.GraveUsed.Add(CardId.Astellar);
                    Enter(s, play, CardId.Astellar, CardLocation.Grave);
                }
            }
            if (s.Field.Any(c => c.FaceUp && c.Illusion && c.Level >= 5)
                && !s.GraveLock && s.Fresh(CardId.Morrian) && !s.GraveUsed.Contains(CardId.Morrian)
                && s.Back.Count(i => i != CardId.Witch) < 5 && s.Grave.Remove(CardId.Morrian))
            {
                s.Back.Add(CardId.Morrian);
                s.MorrianReset = true;
                s.GraveUsed.Add(CardId.Morrian);
            }
        }

        private static bool Climb(Position s, Step play)
        {
            int id = play.Id;
            if (!s.Extra.Remove(id))
                return false;
            Body tuner = s.Field.First(c => c.Zone == play.Materials[0]);
            Body other = s.Field.First(c => c.Zone == play.Materials[1]);
            s.Field.Remove(tuner);
            s.Field.Remove(other);
            Send(s, play, tuner.Id, CardLocation.MonsterZone);
            Send(s, play, other.Id, CardLocation.MonsterZone);
            if (!s.Room)
                return false;
            Enter(s, play, id, CardLocation.Extra);
            if (s.Live(id))
            {
                if (id == CardId.Rciela && play.Payment != 0
                    && (!Pay(s, play) || !AddFromDeck(s, play, id, play.Target)))
                    return false;
                if (id == CardId.Diabell && tuner.Synchro && !s.GraveLock && s.Fresh(id))
                {
                    int target = s.Grave.Where(i => s.Spells.Contains(i) || s.Traps.Contains(i))
                        .OrderBy(i => i == CardId.Tales ? 0 : i == CardId.Witch ? 1 :
                            i == CardId.CalledByTheGrave ? 2 : i == CardId.Morrian ? 9 : 4).FirstOrDefault();
                    if (target != 0)
                    {
                        s.Grave.Remove(target);
                        s.Hand.Add(target);
                        play.Pick(id, HintMsg.AddToHand, target, CardLocation.Grave);
                        s.Activated.Add(id);
                    }
                }
                if (id == CardId.TriEdge && s.Draw && tuner.Level + other.Level == 6
                    && (tuner.Level == 4 || other.Level == 4) && s.Activated.Add(id))
                    s.UnknownDraws++;
                if (id == CardId.Baronne)
                    s.SpentBaronne = false;
                if (id == CardId.Silvera)
                {
                    s.RemovedThreats += s.FlipTargets;
                    s.FlipTargets = 0;
                }
            }
            if (!s.BanishMonsters && (other.Id == CardId.AzaminaElzette || tuner.Id == CardId.AzaminaElzette)
                && !s.GraveUsed.Contains(CardId.AzaminaElzette) && !s.Negated.Contains(CardId.AzaminaElzette))
            {
                int reward = FirstAvailable(s, CardId.Morrian, CardId.Spoils, CardId.Vengeance);
                if (AddFromDeck(s, play, CardId.AzaminaElzette, reward))
                    s.GraveUsed.Add(CardId.AzaminaElzette);
            }
            return true;
        }

        private static Position Resolve(Position before, Step play)
        {
            Position s = before.Copy();
            int id = play.Id;
            if (play.Kind == ExecutorType.SpSummon)
            {
                if (!Climb(s, play))
                    return null;
            }
            else if (play.Kind == ExecutorType.Summon)
            {
                if (!s.Normal || !s.Hand.Remove(id))
                    return null;
                s.Normal = false;
                Enter(s, play, id, (CardLocation)0);
            }
            else if (id == CardId.Witch && play.From == CardLocation.SpellZone)
            {
                int index = s.Field.FindIndex(t => t.Id == play.Target && t.FaceUp && !t.Tuner);
                if (index < 0)
                    return null;
                Body c = s.Field[index];
                c.Tuner = true;
                s.Field[index] = c;
                s.WitchTuner = true;
                play.Pick(id, HintMsg.Target, c.Id, CardLocation.MonsterZone);
            }
            else if (id == CardId.Filia && play.FiliaMode == 1152)
            {
                if (s.NoSpecial || s.Field.Count != 0 || s.EnemyMonsters == 0
                    || !(play.From == CardLocation.Hand ? s.Hand : s.Back).Remove(id) || !s.Deck.Remove(play.Target))
                    return null;
                s.Activated.Add(id);
                play.Pick(id, HintMsg.OperateCard, play.Target, CardLocation.Deck);
                Enter(s, play, play.Target, CardLocation.Deck);
                Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Witch || id == CardId.Tales || id == CardId.Filia)
            {
                if (!(play.From == CardLocation.Hand ? s.Hand : s.Back).Remove(id)
                    || !AddFromDeck(s, play, id, play.Target))
                    return null;
                if (id == CardId.Witch)
                {
                    s.Back.Add(id);
                    s.DarkLock = true;
                }
                else
                    Send(s, play, id, CardLocation.SpellZone);
            }
            else if (id == CardId.Astellar)
            {
                if (!Pay(s, play) || !s.Deck.Remove(play.Target))
                    return null;
                s.Activated.Add(id);
                play.Pick(id, HintMsg.SpSummon, play.Target, CardLocation.Deck);
                Enter(s, play, play.Target, CardLocation.Deck);
            }
            else if (id == CardId.Vengeance)
            {
                foreach (int cost in new[] { play.Target, play.Payment })
                {
                    CardLocation from = s.GraveLock || !s.Grave.Contains(cost) ? CardLocation.Hand : CardLocation.Grave;
                    if (!(from == CardLocation.Hand ? s.Hand : s.Grave).Remove(cost))
                        return null;
                    s.Removed.Add(cost);
                    play.Pick(id, cost == play.Target ? HintMsg.Remove : 0, cost, from);
                }
                if (!(play.From == CardLocation.Grave ? s.Grave : s.Hand).Remove(id))
                    return null;
                Enter(s, play, id, play.From);
                s.VengeanceUsed = true;
                if (play.Target == CardId.Filia)
                {
                    for (int i = 0; i < s.Field.Count; ++i)
                    {
                        Body c = s.Field[i];
                        if (c.Id == CardId.Diabell || c.Id == CardId.Diabellze || c.Id == CardId.Vengeance)
                        {
                            c.Attack += 500;
                            s.Field[i] = c;
                        }
                    }
                }
            }
            else if (play.From == CardLocation.Grave)
            {
                if (!s.Grave.Remove(id) || !s.Grave.Remove(play.Target))
                    return null;
                s.GraveUsed.Add(id);
                s.Extra.Add(play.Target);
                play.Pick(id, HintMsg.ToDeck, play.Target, CardLocation.Grave);
                Enter(s, play, id, CardLocation.Grave, true);
            }
            else
            {
                if (play.Payment != 0 && !Pay(s, play))
                    return null;
                int body = id == CardId.AzaminaElzette ? play.Target : id;
                if (!s.Hand.Remove(body))
                    return null;
                if (id == CardId.AzaminaElzette)
                    play.Pick(id, HintMsg.SpSummon, body, CardLocation.Hand);
                Enter(s, play, body, CardLocation.Hand);
                s.Activated.Add(id);
                if (id == CardId.Elzette && !AddFromDeck(s, play, id, play.Target))
                    return null;
            }
            ResolveCosts(s, play);
            return s;
        }

        private static bool CanCoverWithTraps(Position s)
        {
            // With several distinct immediate answers we can hold the engine for
            // the next turn. Woes still works after a monster wipe and can recruit
            // even when a search has since been shut off.
            return !s.Battle && !s.GraveLock && !s.NoSpecial && !s.BanishMonsters
                && s.Activated.Contains(CardId.Elzette) && s.Deck.Contains(CardId.Silvy)
                && s.Hand.Distinct().Count(i => i == CardId.CalledByTheGrave || i == CardId.InfiniteImpermanence
                    || i == CardId.EffectVeiler || i == CardId.MaxxC || i == CardId.AshBlossomJoyousSpring) >= 3;
        }

        private static int Evaluate(Position s)
        {
            // Reserve Woes, a Queen payment and a second Diabell. Bare bodies and
            // unknown draws never count as a future interruption by themselves.
            int score = s.Hand.Count * 5 + s.UnknownDraws * 9 + (s.Normal ? 4 : 0);
            bool queen = s.Live(CardId.Diabell), witch = s.Live(CardId.Diabellze);
            bool revenge = s.Live(CardId.Vengeance), omni = s.Live(CardId.Baronne) && !s.SpentBaronne;
            int partners = (queen ? 1 : 0) + (witch ? 1 : 0) + (revenge ? 1 : 0);
            int damage = 0;
            foreach (Body body in s.Field)
            {
                if (!body.FaceUp)
                    continue;
                score += body.Disabled ? 2 : 5 + Math.Min(8, body.Attack / 400);
                if (body.InAttack)
                    damage += Math.Max(0, body.Attack);
                if (body.Id == CardId.Rciela && !body.Disabled)
                    score += s.HasCost ? 12 : 4;
            }
            if (queen)
                score += s.HasCost && (s.Extra.Contains(CardId.Silvera) || s.Extra.Contains(CardId.Rciela)) ? 62 : 34;
            if (omni)
                score += 90;
            if (witch)
                score += partners >= 2 ? 40 : 14;
            if (revenge && s.Life > 1)
                score += partners >= 2 ? 76 : 42;
            if (s.Access(CardId.Morrian))
                score += 27;
            if (CanCoverWithTraps(s) && queen && s.Access(CardId.Woes) && s.Access(CardId.Morrian))
            {
                // Keep both traps live if Queen takes the first hit. A hand-set
                // Morrian can also be sent as cost and recovered later.
                score += 42;
                if (s.Extra.Contains(CardId.Silvera) && s.HasCost)
                    score += 42;
                if (!s.GraveUsed.Contains(CardId.Morrian))
                    score += 30;
            }
            if (s.Access(CardId.Woes) && !s.NoSpecial)
            {
                score += 42;
                // A single draw can buy an opposing-turn Synchro while both
                // materials are live. Do not subsidize further summons.
                if (s.RivalDraws == 1 && !s.Battle && s.EnemyCards == 0 && (s.Maxx || s.Fuwalos)
                    && s.Live(CardId.Silvy) && s.Live(CardId.Astellar) && s.Extra.Contains(CardId.Silvera)
                    && !s.Negated.Contains(CardId.Woes) && s.Room && s.Deck.Any(IsForest))
                    score += 52;
            }
            if (s.Access(CardId.InfiniteImpermanence))
                score += 17;
            if (s.Access(CardId.CalledByTheGrave))
                score += 23;
            if (s.Back.Contains(CardId.Witch))
                score += s.WitchTuner ? 6 : 10;
            if (s.Access(CardId.Tales) && !s.NoSpellCost)
                score += 8;
            if (s.Hand.Contains(CardId.Elzette) && s.HasCost && s.Fresh(CardId.Elzette))
                score += 7;
            if (!s.GraveLock && s.Grave.Any(ForestSynchros.Contains)
                && s.Grave.Any(i => (i == CardId.Silvy || i == CardId.Rucia) && !s.GraveUsed.Contains(i)))
                score += 7;
            if (s.EnemyCards != 0)
                score += 27 * s.RemovedThreats + (omni ? 16 : 0) + (revenge ? 18 : 0);
            if (s.Battle && s.EnemyMonsters == 0)
                score += damage >= s.EnemyLife ? 3000 - s.Summons : Math.Min(50, damage / 250);
            return score - s.Risk - 85 * s.RivalDraws;
        }

        private static bool PreferElzette(IEnumerable<int> hand, bool sparePayment)
        {
            return !sparePayment && hand.Distinct().Count(i => i == CardId.EffectVeiler
                || i == CardId.AshBlossomJoyousSpring || i == CardId.MaxxC || i == CardId.InfiniteImpermanence) < 3;
        }

        // Value timing as well as the final board. Keep a Normal Summon available
        // through a hand activation if our defensive options are narrow. Astellar
        // otherwise recruits without searching again, useful after Droll.
        private static int Timing(Position s, Step play)
        {
            int id = play.Id;
            if (id == CardId.Filia && play.FiliaMode == 1152 && s.Battle && s.EnemyMonsters == 1
                && s.DefendingAttack >= 0 && s.Definitions[play.Target].Attack - s.DefendingAttack >= s.EnemyLife)
                return play.Target == CardId.Vengeance ? 3500 : 3000;
            // With Witch as the only payment, get a tuner before committing
            // Astellar. Rucia can recycle Rciela if its search is targeted.
            if (!s.Battle && s.EnemyCards == 0 && !s.Maxx && !s.Fuwalos && !s.Purulia && !s.Nyalus
                && s.Search && !s.NoSpecial && !s.GraveLock && !s.BanishMonsters && !s.SkillDrain
                && s.Fresh(CardId.Astellar) && s.Fresh(CardId.Rciela) && s.Extra.Contains(CardId.Rciela)
                && s.Access(CardId.Witch) && Payments(s, CardId.Rciela).SequenceEqual(new[] { CardId.Witch }))
            {
                if (id == CardId.Witch && play.Target == CardId.Rucia && s.Normal && s.Field.Count == 0
                    && s.Hand.Contains(CardId.Astellar) && !s.Hand.Contains(CardId.Silvy))
                    return 75;
                if (id == CardId.Rucia && play.From == CardLocation.Hand && s.Live(CardId.Astellar))
                    return 65;
                if (id == CardId.Rciela && play.Target == CardId.Tales && play.Payment == CardId.Witch
                    && s.Live(CardId.Astellar) && s.Live(CardId.Rucia))
                    return 65;
            }
            if (id == CardId.Witch && play.From == CardLocation.Hand)
            {
                if (s.Has(CardId.Silvy) && play.Target == CardId.AzaminaElzette)
                    return 35;
                if (s.Field.Count == 0 && s.Normal)
                {
                    if (SecureWoes(s) && (s.Hand.Contains(CardId.Silvy)
                        || (s.Maxx || s.Fuwalos) && s.Deck.Contains(CardId.Silvy)))
                        return play.Target == CardId.Silvy ? 22 : 0;
                    bool keepNormal = PreferElzette(s.Hand, s.HasCost && s.Hand.Any(i => i != CardId.Witch
                        && (s.Spells.Contains(i) || s.Traps.Contains(i))));
                    if (play.Target == CardId.Elzette && keepNormal)
                        return 65;
                    if (play.Target == CardId.Astellar && !keepNormal)
                        return 55;
                }
            }
            if (id == CardId.Silvy && play.Kind == ExecutorType.Summon && s.Fresh(id))
            {
                if (s.Field.Count == 0 && SecureWoes(s))
                    return 42;
                if (s.Search)
                    return 22;
                // Under a resolved search lock, Witch can still protect a
                // Normal Summon in battle without spending another resource.
                if (s.Field.Count == 0 && !s.Purulia && s.Back.Contains(CardId.Witch))
                    return 8;
            }
            if (id == CardId.TriEdge && s.Draw && !s.HasCost && s.Fresh(id))
                return 12;
            if (id == CardId.Witch && play.From == CardLocation.SpellZone && s.Live(CardId.Diabell)
                && s.Hand.Contains(CardId.Diabellze) && !s.WitchTuner)
                return 42;
            if (id == CardId.Rciela && play.Payment != 0)
            {
                if (play.Payment == CardId.Tales && !s.GraveUsed.Contains(CardId.Tales))
                {
                    // Without field protection or an Astellar revival, prefer an
                    // independent Woes line with a live recruit for the other turn.
                    if (play.Target == CardId.Woes && CanCoverWithTraps(s))
                        return 30;
                    return play.Target == CardId.Woes && (!s.Activated.Contains(CardId.Witch)
                        || s.Has(CardId.Astellar)) ? 48 : 25;
                }
                if (play.Payment == CardId.Witch && play.Target == CardId.Elzette)
                    return 36;
            }
            if (id == CardId.Astellar && play.From == CardLocation.MonsterZone && play.Payment != CardId.Witch)
                return 20;
            if (id == CardId.Diabell && s.Has(CardId.Rciela))
                return s.Back.Contains(CardId.Tales) && s.Fresh(CardId.Tales) && s.Search ? -25 : 15;
            if (id == CardId.Elzette && play.Kind == ExecutorType.Activate)
            {
                if (s.Normal && play.Target == CardId.Silvy)
                    return 35;
                if (s.Live(CardId.Diabell) && play.Payment == CardId.Woes)
                    return play.Target == (s.Back.Contains(CardId.Witch) ? CardId.Diabellze : CardId.Rucia) ? 58 : 10;
            }
            if (id == CardId.Tales && s.GraveUsed.Contains(id))
                return play.Target == (s.Activated.Contains(CardId.Elzette) ? CardId.AzaminaElzette : CardId.Elzette) ? 28 : 0;
            if (id == CardId.Silvy && play.From == CardLocation.Grave && s.Has(CardId.Elzette)
                && s.Has(CardId.Rucia) && s.Extra.Contains(CardId.Baronne))
                return 12;
            if (id == CardId.Rucia && play.From == CardLocation.Hand && s.Has(CardId.Elzette))
                return 10;
            if (id == CardId.Baronne)
            {
                // Establish the omni-negate before committing Diabellze, then
                // keep her protection online alongside Vengeance. Queen has
                // already recovered her spell before giving up this material.
                if (s.WitchTuner && s.Field.Any(c => c.Zone == play.Materials[1] && c.Id == CardId.Diabell)
                    && (s.Hand.Contains(CardId.Diabellze) || s.Live(CardId.Diabellze)))
                    return 64;
                return s.Summons <= 4 || s.WitchTuner ? 38 : 10;
            }
            if (id == CardId.TriEdge && play.Materials.Length > 0
                && s.Field.Any(c => c.Zone == play.Materials[0] && c.Id == CardId.Rucia))
                return 8;
            if (id == CardId.Diabellze && play.Payment == CardId.Tales && s.Activated.Contains(CardId.Tales)
                && s.Back.Contains(CardId.Witch))
                return 22;
            if (id == CardId.Diabellze && (play.Payment == CardId.Morrian || play.Payment == CardId.Witch
                && s.Activated.Contains(CardId.Witch) && !s.Back.Contains(CardId.Witch)))
                return 18;
            return 0;
        }

        private sealed class Branch
        {
            public Position Board, FirstResult;
            public Step First;
            public Offer Match;
            public int Value, Safety;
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

        private Choice Timeout(Choice completed)
        {
            if (_lifetime.IsCancellationRequested)
                return null;
            _timeouts++;
            // An unfinished layer cannot overrule the last fully compared move.
            // Witch can see an immediate payoff several layers before the
            // starter reaches its Synchro. Use the live search priorities when
            // the comparison ends early rather than committing a short line.
            if (completed == null || completed.First == null || completed.First.Id == CardId.Witch
                && completed.First.From == CardLocation.Hand)
                return null;
            return completed;
        }

        private bool CanWaitForSilvera(MainPhase main)
        {
            if (!enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) || enemyResolvedEffectIdList.Contains(CardId.MaxxC)
                || main.CanBattlePhase || EnemyBoard() || !SilveraEnabled() || Bot.MonsterZone.Take(5).All(c => c != null)
                || !Bot.HasInExtra(CardId.Silvera) || DefaultCheckWhetherCardIdIsNegated(CardId.Woes)
                || !Bot.HasInDeck(SearchMonsters) && !Bot.Hand.Any(c => IsForest(c.Id)))
                return false;
            bool ready = Bot.GetSpells().Any(c => c.Id == CardId.Woes && c.IsFacedown() && !c.IsDisabled())
                || main.SpellSetableCards.Any(c => c.Id == CardId.Woes && c.Location == CardLocation.Hand
                    && c.Controller == 0 && Bot.Hand.Contains(c) && Bot.GetSpellCountWithoutField() < 4);
            return ready && SilveraPair(Bot.GetFaceupMonsters()) != null;
        }

        private List<ClientCard> SilveraPair(IList<ClientCard> bodies)
        {
            return Util.GetSynchroMaterials(bodies, 6, 1, 1, false, false,
                c => c.Id == CardId.Silvy && c.Level == 4 && !DefaultCheckWhetherCardIsNegated(c),
                c => c.IsCode(CardId.Astellar, CardId.Elzette) && c.Level == 2 && !DefaultCheckWhetherCardIsNegated(c)).FirstOrDefault();
        }

        private Choice Search(MainPhase main)
        {
            const int limitMs = 135, maxDepth = 16, maxNodes = 600, maxCandidates = 64, width = 8;
            Stopwatch watch = Stopwatch.StartNew();
            // The previous prediction belongs only to this packet, even when
            // queue admission or capture times out before a comparison.
            Position prior = _expected;
            _expected = null;
            CancellationToken retirement = _lifetime.Token;
            _alternatives = _depth = _completedDepth = _nodes = _queueMs = 0;
            bool acquired = false;
            try
            {
                // Capacity, capture and expansion all spend the same clock.
                int remaining = limitMs - (int)watch.ElapsedMilliseconds;
                acquired = remaining > 0 && ForestSlots.Wait(remaining, retirement);
                _queueMs = (int)watch.ElapsedMilliseconds;
                if (!acquired || _queueMs >= limitMs || retirement.IsCancellationRequested)
                    return Timeout(null);
                Position root = Observe();
                if (root == null)
                    return null;
                if (watch.ElapsedMilliseconds >= limitMs || retirement.IsCancellationRequested)
                    return Timeout(null);
                if (prior != null && !prior.Matches(root))
                    _divergences++;
                _searchCount++;
                List<Offer> offers = Offers(main);
                var best = new Choice { Score = Evaluate(root) };
                // RivalDraws counts only future draws. Keep the one-draw Woes
                // payoff when the recruited pair is already on the board.
                if (CanWaitForSilvera(main))
                    best.Score += 52;
                var frontier = new List<Branch> { new Branch { Board = root } };
                for (int d = 0; d < maxDepth && frontier.Count != 0 && _nodes < maxNodes; d++)
                {
                    var next = new List<Branch>(width);
                    int generated = 0;
                    foreach (Branch branch in frontier)
                    {
                        if (retirement.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                            return Timeout(best);
                        foreach (Step play in Plays(branch.Board))
                        {
                            if (retirement.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                                return Timeout(best);
                            Offer match = branch.Match;
                            if (d == 0)
                            {
                                match = offers.FirstOrDefault(o => o.Accepts(play));
                                if (match == null)
                                    continue;
                                play.Prompts = new List<PickIntent>();
                            }
                            _nodes++;
                            Position after = Resolve(branch.Board, play);
                            if (after != null)
                            {
                                int safety = d == 0 ? Timing(root, play) : branch.Safety;
                                int value = Evaluate(after) + safety;
                                // A small stable beam avoids sorting and retaining
                                // every successor. Ties keep generation order.
                                int index = next.Count;
                                while (index > 0 && next[index - 1].Value < value)
                                    index--;
                                if (index < width)
                                {
                                    if (next.Count == width)
                                        next.RemoveAt(width - 1);
                                    next.Insert(index, new Branch
                                    {
                                        Board = after, First = branch.First ?? play, Match = match,
                                        FirstResult = branch.FirstResult ?? after, Safety = safety, Value = value
                                    });
                                }
                                generated++;
                            }
                            if (generated >= maxCandidates || _nodes >= maxNodes)
                                break;
                        }
                        if (generated >= maxCandidates || _nodes >= maxNodes)
                            break;
                    }
                    if (retirement.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                        return Timeout(best);
                    if (d == 0)
                        _alternatives = best.Alternatives = generated;
                    if (next.Count == 0)
                        break;
                    _completedDepth = d + 1;
                    Branch leader = next[0];
                    if (leader.Value > best.Score)
                    {
                        best.Score = leader.Value;
                        best.First = leader.First;
                        best.Match = leader.Match;
                        best.After = leader.FirstResult;
                        _depth = best.Depth = d + 1;
                    }
                    frontier = next;
                }
                return retirement.IsCancellationRequested ? null : best;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            finally
            {
                if (acquired)
                    ForestSlots.Release();
                _elapsedMs = (int)watch.ElapsedMilliseconds;
            }
        }

        private bool IsIdleOffer()
        {
            MainPhase main = Duel.MainPhase;
            if (!_pure || main == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || AI.SelectingEffectYn || CurrentTiming != -1 || Duel.SolvingChainIndex != 0)
                return false;
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            return Type == ExecutorType.Activate && main.ActivableCards.Contains(Card);
        }

        // Imperm loses its from-hand window as soon as a starter is placed.
        // Prioritize restrictions that make both Witch and Tales unavailable.
        private bool ClearBlocker()
        {
            if (!IsIdleOffer() || !Ready() || Card.Location != CardLocation.Hand || Bot.GetFieldCount() != 0
                || !Bot.Hand.Any(c => IsForest(c.Id) || c.Id == CardId.Witch || c.Id == CardId.Filia))
                return false;
            ClientCard target = Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()
                && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget()
                && c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh, CardId.Phantasmal,
                    CardId.Kristya, CardId.FossilDyna, CardId.VanityFiend))
                .OrderBy(c => c.IsCode(CardId.Phantasmal) ? 1 : 0).FirstOrDefault();
            if (target == null)
                return false;
            // Phantasmal targets a monster on the field. Elzette's hand
            // activation can still resolve, but needs our only sendable trap.
            if (target.Id == CardId.Phantasmal && !Costs().Any(c => c != Card)
                && DefaultCheckWhetherBotCanSearch())
            {
                MainPhase main = Duel.MainPhase;
                for (int i = 0; i < main.ActivableCards.Count && i < main.ActivableDescs.Count; ++i)
                {
                    ClientCard starter = main.ActivableCards[i];
                    if (starter.Controller == 0 && starter.Location == CardLocation.Hand && starter.Id == CardId.Elzette
                        && main.ActivableDescs[i] == Util.GetStringId(CardId.Elzette, 0)
                        && !DefaultCheckWhetherCardIsNegated(starter))
                        return false;
                }
            }
            AI.SelectCard(target);
            return true;
        }

        // Phantasmal can negate Astellar on the field. A reset Tales has
        // already spent its grave effect, so search the hand extender first.
        private bool ProtectResetTales()
        {
            return IsIdleOffer() && Card.Location == CardLocation.SpellZone && UsedGrave(CardId.Tales)
                && !Used(CardId.Tales) && CanSearch() && !Costs().Any(c => c != Card)
                && Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.Astellar && c.Location == CardLocation.MonsterZone)
                && CanExtendWithRucia();
        }

        private bool CanExtendWithRucia()
        {
            return _pure && HasLevel(2, false) && !HasLevel(4, true) && !Hand(CardId.Rucia) && !Used(CardId.Rucia)
                && Bot.HasInDeck(CardId.Rucia) && !DefaultCheckWhetherCardIdIsNegated(CardId.Rucia)
                && Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.Phantasmal && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool EmergencySet()
        {
            // Last resort after all engine actions. Count only visible attack
            // positions where one defender could change the damage race.
            MainPhase main = Duel.MainPhase;
            if (main == null || Duel.Player != 0 || _normalSpent || Bot.GetMonsterCount() != 0
                || Card == null || Card.Controller != 0 || Card.Location != CardLocation.Hand
                || !IsForest(Card.Id) || !main.MonsterSetableCards.Contains(Card))
                return false;
            long total = 0;
            int strongest = 0;
            foreach (ClientCard attacker in Enemy.GetFaceupMonsters())
            {
                if (!attacker.IsAttack())
                    continue;
                int attack = Math.Max(0, attacker.GetAttackPower());
                total += attack;
                strongest = Math.Max(strongest, attack);
            }
            return total >= Bot.LifePoints && total - strongest < Bot.LifePoints;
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
            if (step.Materials.Length > 0)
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

        private void RegisterAction(ExecutorType kind, int id, Func<bool> tactical)
        {
            if (!_pure)
            {
                AddExecutor(kind, id, tactical);
                return;
            }
            AddExecutor(kind, id, () =>
            {
                // A planner timeout must not turn a ready Woes pair into an
                // extra Fuwalos draw. Only hold the pair on an empty board.
                if (kind == ExecutorType.SpSummon && _choice == null && _packet == Duel.MainPhase && IsIdleOffer()
                    && Bot.GetMonsterCount() == 2 && CanWaitForSilvera(_packet))
                    return false;
                if (_choice != null && _packet == Duel.MainPhase && _choice.First == null
                    && _choice.Alternatives > 0 && IsIdleOffer() && kind != ExecutorType.SpellSet
                    && id != CardId.Baronne && !(id == CardId.Vengeance && Card.Location == CardLocation.MonsterZone))
                    return false;
                return tactical();
            });
        }

        private void Retire(bool interrupted)
        {
            if (interrupted && _expected != null)
                _divergences++;
            _packet = null;
            _choice = null;
            _materialTrigger = null;
            // The Woes summons are observations, independent of the idle plan.
            // Another link can be negated while the recruit still resolves.
            if (!interrupted)
            {
                _woesRecovery = null;
                _talesSilvy = null;
            }
            _committed = null;
            _expected = null;
        }

        public override void OnSummoning()
        {
            if (_pure && Duel.LastSummonPlayer == 0)
                _normalSpent = true;
            base.OnSummoning();
        }

        public override void OnNewPhase()
        {
            _answeredBody = null;
            Retire(false);
            base.OnNewPhase();
        }

        private IList<ClientCard> PlannedPicks(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            if (_committed == null || min < 0 || min > 1 || max < 1 || Duel.Player != 0 || AI.HaveSelectedCards())
                return null;
            ChainInfo link = RouteLink();
            if (link == null || link.ActivateId != source)
                return null;
            PickIntent intent = _committed.Prompts.FirstOrDefault(p => p.Source == source && p.Hint == hint
                && cards.Any(c => c != null && c.Controller == 0 && c.Location == p.Location));
            if (intent == null)
                return null;
            ClientCard match = cards.FirstOrDefault(c => c != null && c.Controller == 0
                && c.Id == intent.Target && c.Location == intent.Location);
            if (match == null)
            {
                Retire(true);
                return null;
            }
            _committed.Prompts.Remove(intent);
            return new[] { match };
        }

        protected void RegisterForest()
        {
            RegisterAction(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            RegisterAction(ExecutorType.Activate, CardId.Vengeance, VengeanceEffect);
            // After Woes, put the surviving recruit's search below Silvera's
            // flip so Ash cannot chain directly to Silvy.
            if (_pure)
                RegisterAction(ExecutorType.Activate, CardId.Silvy, () => Card == _talesSilvy && Duel.CurrentChain.Count == 0
                    && ActivateDescription == Util.GetStringId(CardId.Silvy, 0) && LiveSummon(Card) && CanTakeTales());
            Func<bool> materialSearch = () => !AI.SelectingEffectYn && Card == _materialTrigger
                && Card.Location == CardLocation.Grave
                && ActivateDescription == Util.GetStringId(CardId.AzaminaElzette, 2) && CanSearch();
            if (_pure)
                RegisterAction(ExecutorType.Activate, CardId.AzaminaElzette, materialSearch);
            RegisterAction(ExecutorType.Activate, CardId.Silvera, () => Ready() && CanFlip());
            if (!_pure)
                RegisterAction(ExecutorType.Activate, CardId.AzaminaElzette, materialSearch);
            RegisterAction(ExecutorType.Activate, CardId.Diabell, QueenEffect);
            RegisterAction(ExecutorType.Activate, CardId.Morrian, MorrianEffect);
            RegisterAction(ExecutorType.Activate, CardId.Curse, CurseEffect);
            if (_pure)
                RegisterAction(ExecutorType.Activate, CardId.Silvy, RecycleBeforeWoes);
            RegisterAction(ExecutorType.Activate, CardId.Woes, WoesEffect);
            RegisterAction(ExecutorType.Activate, CardId.Rciela, () => CanSearch() && Costs().Any());
            RegisterAction(ExecutorType.Activate, CardId.TriEdge, () => Ready() && DefaultCheckWhetherBotCanDraw());
            RegisterAction(ExecutorType.Activate, CardId.Malong, () => Ready() && (Card.Location == CardLocation.Grave
                ? EnemyBoard() : MalongAdjustment(Card) != 0));
            RegisterAction(ExecutorType.Activate, CardId.Coral, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanDraw() : EnemyBoard() && Bot.Hand.Count > 0));

            // First turn an existing pair into Rciela before spending Tales.
            // Her cost resets Tales and can revive the Astellar just used.
            RegisterAction(ExecutorType.Activate, CardId.Astellar, AstellarEffect);
            RegisterAction(ExecutorType.Activate, CardId.Silvy, SilvyEffect);
            RegisterAction(ExecutorType.SpSummon, CardId.Baronne, SummonBaronne);
            RegisterAction(ExecutorType.SpSummon, CardId.Rciela, () => !Used(CardId.Rciela) && Costs().Any() &&
                DefaultCheckWhetherBotCanSearch() && Synchro(6, CardId.Astellar, CardId.AzaminaElzette, CardId.Silvy, CardId.Elzette, CardId.Rucia));

            RegisterAction(ExecutorType.Activate, CardId.Witch, WitchEffect);
            RegisterAction(ExecutorType.Summon, CardId.Astellar, () => !Used(CardId.Astellar) && Costs().Any() &&
                Bot.HasInDeck(CardId.Silvy, CardId.Rucia));
            RegisterAction(ExecutorType.Summon, CardId.Silvy, () => !Used(CardId.Silvy) || HasLevel(2, false));
            RegisterAction(ExecutorType.Activate, CardId.Tales, () => Ready() && (Card.Location == CardLocation.Grave ||
                DefaultCheckWhetherBotCanSearch()));
            RegisterAction(ExecutorType.SpSummon, CardId.Diabell, () => !Field(CardId.Diabell) && Synchro(8,
                CardId.Rciela, CardId.Astellar, CardId.AzaminaElzette, CardId.Elzette, CardId.Silvera, CardId.Coral, CardId.Malong));
            RegisterAction(ExecutorType.Activate, CardId.AzaminaElzette, AzaminaElzetteEffect);
            RegisterAction(ExecutorType.Activate, CardId.Elzette, () => Ready() && (Card.Location == CardLocation.Grave ||
                Costs().Any() && (DefaultCheckWhetherBotCanSearch() || HasLevel(4, true) || HasLevel(6, true))));
            RegisterAction(ExecutorType.Activate, CardId.Rucia, RuciaEffect);
            // Rucia is a Spellcaster and can make Tales live on an empty field.
            RegisterAction(ExecutorType.Summon, CardId.Rucia, () => HasLevel(2, false) || HasLevel(6, false) ||
                Bot.GetMonsterCount() == 0 && Backrow(CardId.Tales) && !Used(CardId.Tales) &&
                DefaultCheckWhetherBotCanSearch());
            RegisterAction(ExecutorType.Summon, CardId.AzaminaElzette, CanNormalTwo);
            RegisterAction(ExecutorType.Summon, CardId.Elzette, CanNormalTwo);
            RegisterAction(ExecutorType.Summon, CardId.Astellar, CanNormalTwo);

            RegisterAction(ExecutorType.Activate, CardId.Filia, () => Ready() && (Card.Location == CardLocation.Removed ||
                DefaultCheckWhetherBotCanSearch() || Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0));
            RegisterAction(ExecutorType.Activate, CardId.Diabellze, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || Costs().Any()));
            RegisterAction(ExecutorType.Activate, CardId.Spoils, SpoilsEffect);
            // Clear a face-up search restriction before trying to draw or
            // search. Silvera turns those monsters face-down without targeting.
            RegisterAction(ExecutorType.SpSummon, CardId.Silvera, () => CanFlipSearchBlocker() && (!_pure || SilveraEnabled()) &&
                Synchro(6, CardId.Elzette, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            RegisterAction(ExecutorType.SpSummon, CardId.TriEdge, () => !Used(CardId.TriEdge) && !Field(CardId.TriEdge) &&
                (HasLevel(4, true) && (Field(CardId.Diabell) || Used(CardId.Rciela) || CanReviveTuner() ||
                Bot.GetFaceupMonsters().Count(c => c.IsTuner() && c.Level == 4) > 1 ||
                // A 2+4 pair still draws when Rciela cannot pay for a search.
                !Costs().Any() && !CanFlip() && HasLevel(2, false) && DefaultCheckWhetherBotCanDraw())) &&
                Synchro(6, CardId.Elzette, CardId.Rucia, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar));
            RegisterAction(ExecutorType.SpSummon, CardId.Silvera, () => CanFlip() &&
                (_pure ? SilveraEnabled() : !Field(CardId.Silvera)) &&
                Synchro(6, CardId.Elzette, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            RegisterAction(ExecutorType.SpSummon, CardId.Coral, () => EnemyBoard() && Bot.Hand.Count > 0 &&
                !Field(CardId.Coral) && Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.Rucia));
            RegisterAction(ExecutorType.SpSummon, CardId.Malong, () => EnemyBoard() && Bot.GetMonsterCount() >= 3 &&
                Synchro(6, CardId.Elzette, CardId.Silvy, CardId.Astellar, CardId.Rucia));
            RegisterAction(ExecutorType.SpSummon, CardId.Rciela, () => !Field(CardId.Rciela) &&
                Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.Rucia));
            RegisterAction(ExecutorType.SpellSet, CardId.Woes, DefaultSpellSet);
            RegisterAction(ExecutorType.SpellSet, CardId.Morrian, DefaultSpellSet);
        }

        // Use the live ATK (already includes Silvera's boost). Never read a
        // face-down defender's identity, printed stats or previous position here.
        private int Piercing(ClientCard attacker, ClientCard defender)
        {
            if (!_pure || attacker == null || !attacker.IsFaceup() || !attacker.HasType(CardType.Synchro)
                || !attacker.HasRace(CardRace.Illusion | CardRace.SpellCaster)
                || defender == null || !defender.IsFaceup() || !defender.IsDefense()
                || !Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Silvera && !DefaultCheckWhetherCardIsNegated(c)))
                return 0;
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = GetBattleTargetPower(defender);
            if (!OnPreBattleBetween(attacker, defender))
                return 0;
            return 2 * Math.Max(0, attacker.RealPower - defender.RealPower);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (_pure)
            {
                foreach (ClientCard attacker in attackers.OrderByDescending(c => c.GetAttackPower()))
                {
                    if (defenders.Count == 0 && attacker.GetAttackPower() >= Enemy.LifePoints
                        || defenders.Any(c => Piercing(attacker, c) >= Enemy.LifePoints))
                        return attacker;
                }
            }
            return base.OnSelectAttacker(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (_pure)
            {
                ClientCard target = null;
                int best = 0;
                foreach (ClientCard defender in defenders)
                {
                    int damage = Piercing(attacker, defender);
                    if (damage > best)
                    {
                        target = defender;
                        best = damage;
                    }
                }
                if (target != null && (best >= Enemy.LifePoints || !defenders.Any(c => c.IsFaceup()
                    && c.IsAttack() && attacker.GetAttackPower() - c.GetAttackPower() > best)))
                    return AI.Attack(attacker, target);
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        private bool CanNormalTwo()
        {
            return HasLevel(4, true) || HasLevel(6, true) || Backrow(CardId.Tales) || Hand(CardId.Rucia);
        }

        protected virtual bool SummonBaronne()
        {
            return !Field(CardId.Baronne) && Synchro(10, CardId.TriEdge, CardId.Silvy, CardId.Rucia, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabell);
        }

        private bool BaronneEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 2) ||
                ActivateDescription == -1 && Duel.Phase == DuelPhase.Standby && !Respond())
                return Card == _spentBaronne && (Grave(CardId.Vengeance) || Grave(CardId.Diabell) && Costs().Any() ||
                    Grave(CardId.Silvera) && CanFlip() || Grave(CardId.Diabellze) && !Field(CardId.Diabellze));
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1))
                return Respond();
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 0))
                return EnemyBoard();
            return ActivateDescription == -1 && (Respond() ||
                Duel.Player == 0 && Duel.CurrentChain.Count == 0 && EnemyBoard());
        }

        // Keep level 6 for the usual climb unless a changed level or an
        // unusual non-Tuner would enable an immediate level 8 or 10 instead.
        private int MalongAdjustment(ClientCard malong)
        {
            if (malong == null || malong.Location != CardLocation.MonsterZone || Duel.Player != 0)
                return 0;
            foreach (int target in new[] { CardId.Baronne, CardId.Diabell })
            {
                if (!Bot.HasInExtra(target) || Field(target))
                    continue;
                int gap = (target == CardId.Baronne ? 10 : 8) - malong.Level;
                if (HasLevel(gap, false))
                    return 0;
                if (HasLevel(gap - 1, false))
                    return 1;
                if (HasLevel(gap + 1, false))
                    return -1;
            }
            return 0;
        }

        private bool LastingTarget(ClientCard target)
        {
            // Destroying an activated Normal or Quick-Play Spell does not
            // negate it. Keep Vengeance's half-LP cost for a lasting target.
            return target.Controller == 1 && target.IsOnField() &&
                (target.Location != CardLocation.SpellZone || !target.IsFaceup() ||
                !Duel.CurrentChain.Contains(target) ||
                target.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum));
        }

        // A search negate answers the effect, not the body. Wait for another
        // material or activation before committing half our LP or the trap to
        // the same small starter. A threatened card can still be cashed in.
        private bool AlreadyAnswered()
        {
            if (!_pure || Duel.Player != 1 || Bot.UnderAttack || Duel.ChainTargets.Contains(Card)
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || Enemy.GetMonsterCount() != 1 || Respond())
                return false;
            ClientCard body = Enemy.GetFaceupMonsters().FirstOrDefault();
            if (body == null)
                return false;
            IList<ChainInfo> links = Duel.CurrentChainInfo;
            ChainInfo last = links.LastOrDefault();
            if (last != null && last.ActivatePlayer == 0)
            {
                // Baronne negates the preceding activation and can destroy its
                // source. Wait for the result before paying half LP for it too.
                if (last.IsActivateCode(CardId.Baronne) && last.ActivateLocation == CardLocation.MonsterZone
                    && last.ActivateDescription == Util.GetStringId(CardId.Baronne, 1) && links.Count >= 2)
                {
                    ChainInfo prior = links[links.Count - 2];
                    if (prior.ActivatePlayer == 1 && prior.ActivateLocation == CardLocation.MonsterZone
                        && prior.RelatedCard == body)
                        return true;
                }
                if (last.IsActivateCode(CardId.Morrian) && last.ActivateLocation == CardLocation.SpellZone
                    && last.Targets.Contains(body))
                    return true;
                if (last.IsActivateCode(CardId.Vengeance) && last.ActivateLocation == CardLocation.MonsterZone
                    && (last.Targets.Contains(body) || Duel.ChainTargets.Contains(body)))
                    return true;
            }
            if (body.GetAttackPower() >= 2000 || body.IsFloodgate() || body.IsMonsterDangerous()
                || Enemy.GetSpells().Any(c => c.IsFaceup() && LastingTarget(c)))
                return false;
            if (body == _answeredBody)
                return true;
            return links.Count >= 2 && last.ActivatePlayer == 0 && last.IsActivateCode(CardId.AshBlossomJoyousSpring)
                && links[links.Count - 2].ActivatePlayer == 1 && links[links.Count - 2].RelatedCard == body;
        }

        private bool VengeanceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return !Field(CardId.Vengeance) && (Grave(CardId.Curse) || Hand(CardId.Curse) || Bot.Graveyard.Any(c => c.IsTrap()) ||
                    !Hand(CardId.Woes) && !Hand(CardId.Morrian));
            return !AlreadyAnswered() &&
                (Duel.Player == 0 || Respond() || Enemy.GetMonsterCount() > 0 || Duel.Phase == DuelPhase.End) &&
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(LastingTarget);
        }

        private bool QueenEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Diabell, 1) || Respond())
            {
                if (!Respond() || !Costs().Any())
                    return false;
                if (CanFlip() || Duel.ChainTargets.Contains(Card))
                    return true;
                // With no immediate Silvera target, keep the only Filia for
                // Vengeance when Rciela would have no follow-up cost.
                if (Duel.Player == 0 && Hand(CardId.Filia) && Searchable(CardId.Vengeance) &&
                    Costs().Count() == 1 && !Hand(CardId.Vengeance) && !Grave(CardId.Vengeance))
                    return false;
                return !Field(CardId.Rciela);
            }
            return Bot.Graveyard.Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool PendingBackrowWipe()
        {
            return Duel.CurrentChainInfo.Where((link, index) => link.ActivatePlayer == 1
                && (link.IsActivateCode(_CardId.HarpiesFeatherDuster, _CardId.HeavyStorm, _CardId.DarkMagicAttack)
                    || link.IsActivateCode(_CardId.LightningStorm) && link.HasAnnounce(Util.GetStringId(_CardId.LightningStorm, 1)))
                && !Duel.NegatedChainIndexList.Contains(index + 1)).Any();
        }

        private bool MorrianEffect()
        {
            if (!Ready())
                return false;
            // Resetting before the wipe would immediately banish Morrian.
            // Its graveyard effect can wait for the next free chain.
            if (Card.Location == CardLocation.Grave)
                return Bot.GetSpellCountWithoutField() < 5 && (!_pure || !PendingBackrowWipe());
            return Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && !c.HasType(CardType.Link) &&
                !c.HasType(CardType.Token)) && (Duel.Player == 0 || Respond() || Bot.UnderAttack ||
                    Enemy.GetMonsterCount() > 1 || Duel.ChainTargets.Contains(Card));
        }

        private bool CurseEffect()
        {
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed)
                return CanSearch() && Bot.HasInDeck(CardId.Filia);
            int threats = Enemy.GetFaceupMonsters().Count + Enemy.GetSpells().Count(c => c.IsFaceup());
            return Ready() && (threats >= 2 || threats == 1 && (Bot.UnderAttack || Duel.ChainTargets.Contains(Card)));
        }

        // With only Queen, Woes cannot make Silvera on its own. Recycle a
        // graveyard Synchro for Silvy first, then recruit a level two.
        private bool RecycleBeforeWoes()
        {
            return Card == _silvyBeforeWoes && !AI.SelectingEffectYn && Card.Location == CardLocation.Grave
                && ActivateDescription == Util.GetStringId(CardId.Silvy, 1) && Ready()
                && Field(CardId.Diabell) && Bot.GetMonsterCount() == 1 && CanFlip() && !AlreadyAnswered()
                && CanReviveTuner() && !UsedGrave(CardId.Silvy) && SilveraEnabled() && Bot.HasInExtra(CardId.Silvera)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Woes)
                && !enemyResolvedEffectIdList.Contains(CardId.MaxxC)
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus)
                && (Bot.HasInDeck(CardId.Astellar, CardId.Elzette, CardId.AzaminaElzette)
                    || Hand(CardId.Astellar) || Hand(CardId.Elzette) || Hand(CardId.AzaminaElzette));
        }

        private bool BaronneAnsweredFirstLink()
        {
            if (Duel.CurrentChainInfo.Count != 2)
                return false;
            ChainInfo answer = Duel.CurrentChainInfo[1];
            return answer.ActivatePlayer == 0 && answer.ActivateLocation == CardLocation.MonsterZone
                && answer.IsActivateCode(CardId.Baronne)
                && answer.ActivateDescription == Util.GetStringId(CardId.Baronne, 1)
                && !Duel.NegatedChainIndexList.Contains(2) && !DefaultCheckWhetherCardIsNegated(answer.RelatedCard);
        }

        private bool WoesEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave || Duel.Player == 0 || Duel.ChainTargets.Contains(Card)
                || Duel.Phase == DuelPhase.End)
                return true;
            // With no target to flip, save Woes when our last link already
            // negates the wipe. Recheck if the opponent chains again.
            if (_pure && !CanFlip() && BaronneAnsweredFirstLink() && PendingBackrowWipe())
                return false;
            // Queen can be above a non-targeting back-row wipe. Woes must
            // resolve before that earlier link even if Silvera is on its way.
            if (_pure && (DefaultOnBecomeTarget(Card) || PendingBackrowWipe()))
                return true;
            if (!CanFlip() || AlreadyAnswered())
                return false;
            // The recycled tuner has to reach the field before Woes resolves.
            if (_pure && Duel.LastChainPlayer == 0 && Duel.CurrentChainInfo.Count == 1
                && Duel.CurrentChainInfo[0].IsActivateCode(CardId.Silvy)
                && Duel.CurrentChainInfo[0].ActivateLocation == CardLocation.Grave
                && !Duel.NegatedChainIndexList.Contains(1))
                return false;
            // Rciela and Astellar can trigger together after Queen pays.
            // Wait for the level two before Woes recruits the level four.
            if (_pure && Duel.LastChainPlayer == 0 && !HasLevel(2, false) && HasLevel(6, true)
                && SilveraEnabled() && Bot.HasInExtra(CardId.Silvera)
                && Duel.CurrentChainInfo.Where((link, index) => link.ActivatePlayer == 0
                    && link.ActivateLocation == CardLocation.Grave && link.IsActivateCode(CardId.Astellar)
                    && !Duel.NegatedChainIndexList.Contains(index + 1)).Any())
                return false;
            // Do not spend Woes above our pending flip. Let Queen recruit
            // Silvera and let Astellar revive from the payment first.
            if (_pure && Duel.LastChainPlayer == 0 && SilveraEnabled()
                && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.MonsterZone
                    && !DefaultCheckWhetherCardIsNegated(link.RelatedCard)
                    && (link.IsActivateCode(CardId.Silvera) || link.IsActivateCode(CardId.Diabell)
                        && link.ActivateDescription == Util.GetStringId(CardId.Diabell, 1) && Bot.HasInExtra(CardId.Silvera))))
                return false;
            return true;
        }

        private bool AstellarEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ||
                Costs().Any() && Bot.HasInDeck(CardId.Silvy, CardId.Rucia, _CardId.EffectVeiler));
        }

        private bool CanReviveTuner()
        {
            return (Grave(CardId.Silvy) && !UsedGrave(CardId.Silvy) || Grave(CardId.Rucia) && !UsedGrave(CardId.Rucia)) &&
                Bot.HasInGraveyard(new[] { CardId.Rciela, CardId.Silvera, CardId.Diabell });
        }

        private bool RecycleSynchro()
        {
            if (Respond() && Duel.ChainTargets.Any(c => c.Controller == 0 && c.IsFaceup() &&
                c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Rciela, CardId.Silvera, CardId.Diabell)))
                return true;
            if (_pure && Duel.Player == 0 && !Respond() && Field(CardId.Diabell) && HasLevel(2, false)
                && (Field(CardId.Witch) && !_witchTuner && Hand(CardId.Diabellze)
                    || Hand(CardId.Rucia) && !Used(CardId.Rucia)))
                return false;
            if (!CanReviveTuner() || Duel.CurrentChain.Count != 0)
                return false;
            if (Duel.Player == 1)
                return Grave(CardId.Elzette) && !UsedGrave(CardId.Elzette) && Duel.Phase == DuelPhase.End;
            return (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                (HasLevel(6, false) || HasLevel(2, false) && !HasLevel(4, true) && !HasLevel(6, true));
        }

        private bool SilvyEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave ? RecycleSynchro() :
                DefaultCheckWhetherBotCanSearch());
        }

        private bool RuciaEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return RecycleSynchro();
            if (Card.Location == CardLocation.Hand)
                return HasLevel(2, false) || HasLevel(6, false) || Hand(CardId.Elzette) || Costs().Any(CanReset);
            return DefaultCheckWhetherBotCanDraw() && Costs().Any(CanReset);
        }

        protected virtual bool AzaminaElzetteEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return CanSearch();
            return Ready() && Card.Location == CardLocation.Hand &&
                (HasLevel(4, true) || HasLevel(6, true) || Hand(CardId.Astellar) || Hand(CardId.Silvy) ||
                Hand(CardId.Rucia) || Backrow(CardId.Tales) || Hand(CardId.Diabellze));
        }

        protected virtual bool WitchEffect()
        {
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Ready() && Field(CardId.Diabell) && !Field(CardId.Baronne) && HasLevel(2, false) &&
                    !HasLevel(2, true) && (Hand(CardId.Diabellze) || Field(CardId.Diabellze)) && Bot.HasInExtra(CardId.Baronne);
            return CanSearch() && !Field(CardId.Witch);
        }

        private bool CanFlipSearchBlocker()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() &&
                c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh));
        }

        private bool NeedElzetteForSilvera()
        {
            return HasLevel(4, true) && !HasLevel(2, false) && Hand(CardId.Elzette) &&
                Bot.HasInExtra(CardId.Silvera) && CanFlipSearchBlocker();
        }

        private bool SilvyCanSearch()
        {
            return !Used(CardId.Silvy) && !DefaultCheckWhetherCardIdIsNegated(CardId.Silvy)
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Witch, CardId.Tales, CardId.Woes);
        }

        protected virtual bool SpoilsEffect()
        {
            // A threatened Quick-Play can still earn a summon trigger. Leave
            // Veiler in hand and keep Spoils if Baronne is stopping the removal.
            if (_pure && Duel.Player == 1 && Card.Location == CardLocation.SpellZone)
                return Ready() && (PendingBackrowWipe() || Duel.ChainTargets.Contains(Card))
                    && !BaronneAnsweredFirstLink()
                    && (Hand(CardId.Diabellze) || Hand(CardId.Silvy) && SilvyCanSearch());
            return Ready() && (Card.Location == CardLocation.Grave ||
                Duel.Player == 0 && Duel.CurrentChain.Count == 0 &&
                (NeedElzetteForSilvera() || Hand(CardId.Diabellze) || Hand(CardId.Astellar) && Costs().Any(c => c != Card) ||
                Hand(CardId.Silvy) && !Used(CardId.Silvy) || Hand(CardId.Rucia) && HasLevel(2, false)));
        }

        // A draw effect may have resolved after accepting Witch or Silvy. The
        // committed prompt is then retired, so reconsider the shorter line.
        private bool DrawPressure()
        {
            return _pure && Duel.Player == 0 && Duel.MainPhase != null && !Duel.MainPhase.CanBattlePhase && !EnemyBoard()
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)
                && (enemyResolvedEffectIdList.Contains(CardId.MaxxC)
                    || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos))
                && !Backrow(CardId.Woes) && Searchable(CardId.Woes);
        }

        // Recompute the next search from the live board. Having paid Tales is
        // different from having already used its search, including after Ash.
        protected virtual int[] SearchOrder(int source)
        {
            switch (source)
            {
                case CardId.Silvy:
                    // A draw effect chained to Astellar or Silvy retires the
                    // planned search. Keep Woes for the live Synchro pair.
                    if (DrawPressure() && (Bot.GetMonsterCount() == 1
                        || Bot.GetMonsterCount() == 2 && Bot.HasInMonstersZone(CardId.Astellar, faceUp: true)
                        && Bot.HasInMonstersZone(CardId.Silvy, faceUp: true)))
                        return new[] { CardId.Woes, CardId.Tales, CardId.Witch, CardId.Spoils };
                    if (!HasLevel(2, false) && !Backrow(CardId.Witch) && !Used(CardId.Witch) && !Hand(CardId.AzaminaElzette))
                        return new[] { CardId.Witch, CardId.Tales, CardId.Woes, CardId.Spoils };
                    if (!Used(CardId.Tales) && !Backrow(CardId.Tales))
                        return new[] { CardId.Tales, CardId.Woes, CardId.Witch, CardId.Spoils };
                    return new[] { CardId.Woes, CardId.Spoils, CardId.Witch, CardId.Tales };
                case CardId.Witch:
                    if (!_normalSpent && Bot.GetMonsterCount() == 0 && !Used(CardId.Silvy) && !Hand(CardId.Silvy)
                        && DrawPressure())
                        return new[] { CardId.Silvy, CardId.Astellar, CardId.Elzette, CardId.AzaminaElzette };
                    if (Field(CardId.Silvy) && !HasLevel(2, false))
                        return new[] { CardId.AzaminaElzette, CardId.Elzette, CardId.Astellar, CardId.Diabellze };
                    // A saturated search gate must not spend our Normal Summon
                    // before a hand starter when Witch is the only payment.
                    if (_pure && !_normalSpent && Bot.GetMonsterCount() == 0 && !Used(CardId.Elzette)
                        && !Hand(CardId.Elzette) && !Hand(CardId.Astellar) && !Used(CardId.Silvy)
                        && PreferElzette(Bot.Hand.Select(c => c.Id), Costs().Any(c => c.Id != CardId.Witch)))
                        return new[] { CardId.Elzette, CardId.Astellar, CardId.Silvy, CardId.AzaminaElzette };
                    if (!Used(CardId.Astellar) && !Hand(CardId.Astellar) && !Used(CardId.Silvy) && !Field(CardId.Silvy))
                        return new[] { CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.AzaminaElzette };
                    if (Hand(CardId.Astellar) && !Used(CardId.Astellar))
                        return new[] { CardId.Elzette, CardId.AzaminaElzette, CardId.Rucia, CardId.Diabellze };
                    return new[] { CardId.Elzette, CardId.Diabellze, CardId.AzaminaElzette, CardId.Silvy };
                case CardId.Elzette:
                    if (!Used(CardId.Silvy) && !Field(CardId.Silvy) && !Hand(CardId.Silvy))
                        return new[] { CardId.Silvy, CardId.Rucia, CardId.AzaminaElzette, CardId.Diabellze };
                    if (Field(CardId.Diabell) && !Field(CardId.Witch) && !Hand(CardId.Rucia))
                        return new[] { CardId.Rucia, CardId.Diabellze, CardId.AzaminaElzette, CardId.Silvy };
                    return new[] { CardId.Diabellze, CardId.Rucia, CardId.AzaminaElzette, CardId.Silvy };
                case CardId.Rciela:
                    if (Grave(CardId.AzaminaElzette) && !Used(CardId.Tales) && !Backrow(CardId.Tales))
                        return Backrow(CardId.Morrian) && !Used(CardId.Elzette) && !Hand(CardId.Elzette)
                            ? new[] { CardId.Elzette, CardId.Tales, CardId.Woes, CardId.Diabellze } : new[] { CardId.Tales, CardId.Elzette, CardId.Woes, CardId.Diabellze };
                    if (Used(CardId.Elzette) && Used(CardId.Witch) && !Hand(CardId.Diabellze))
                        return new[] { CardId.Diabellze, CardId.Woes, CardId.AzaminaElzette, CardId.Tales };
                    if (!Backrow(CardId.Woes) && (Grave(CardId.Astellar) || Grave(CardId.Tales) || Backrow(CardId.Tales) || Hand(CardId.AzaminaElzette)))
                        return new[] { CardId.Woes, CardId.Tales, CardId.Elzette, CardId.AzaminaElzette };
                    if (!Used(CardId.Elzette) && !Hand(CardId.Elzette) && Costs().Any())
                        return new[] { CardId.Elzette, CardId.Woes, CardId.AzaminaElzette, CardId.Diabellze };
                    return new[] { CardId.AzaminaElzette, CardId.Diabellze, CardId.Woes, CardId.Tales };
                case CardId.Tales:
                    if (UsedGrave(CardId.Tales) && CanExtendWithRucia())
                        return new[] { CardId.Rucia, CardId.AzaminaElzette, CardId.Silvy, CardId.Elzette };
                    if (Used(CardId.Elzette) && !Used(CardId.AzaminaElzette) && !Hand(CardId.AzaminaElzette))
                        return new[] { CardId.AzaminaElzette, CardId.Rucia, CardId.Diabellze, CardId.Astellar };
                    if (!Used(CardId.Elzette) && !Hand(CardId.Elzette) && (Costs().Any(c => c.Id != CardId.Tales) ||
                        Field(CardId.Diabell) || Field(CardId.Rciela)))
                        return new[] { CardId.Elzette, CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia };
                    if (HasLevel(2, false) && !HasLevel(4, true) && !HasLevel(6, true))
                        return new[] { CardId.Rucia, CardId.Silvy, CardId.AzaminaElzette, CardId.Astellar };
                    return new[] { CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia, CardId.Silvy };
                case CardId.AzaminaElzette:
                    return new[] { CardId.Morrian, CardId.Spoils, CardId.Vengeance };
                case CardId.Curse:
                    return new[] { CardId.Filia };
                default:
                    return null;
            }
        }

        protected virtual int CostRank(int source, ClientCard c)
        {
            if (source == CardId.Rciela && c.Id == CardId.Tales && CanReset(c))
                return 0;
            if (source == CardId.Elzette && c.Id == CardId.Woes && CanReset(c))
                return 0;
            if (source == CardId.Diabellze && c.Id == CardId.Tales && CanReset(c))
                return 0;
            // Spend a doomed set copy before the same resource in hand.
            // With no opposing monster, set Impermanence has no other use
            // before a wipe. Save Woes to resolve above Queen.
            if (_pure && source == CardId.Diabell && Duel.Player == 1 && c.Location == CardLocation.SpellZone
                && c.IsFacedown() && c.Id != CardId.Woes && PendingBackrowWipe()
                && (CanReset(c) || c.Id == CardId.InfiniteImpermanence && Enemy.GetFaceupMonsters().Count == 0))
                return 0;
            // A second payment for Rciela must not trade the live Woes
            // for a reset that cannot answer this turn's Synchro materials.
            if (_pure && source == CardId.Rciela && Duel.Player == 1 && c.Id == CardId.Woes
                && c.Location == CardLocation.SpellZone && c.IsFacedown() && !c.IsDisabled()
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Woes) && !DefaultOnBecomeTarget(c)
                && !PendingBackrowWipe() && (Grave(CardId.Astellar) || HasLevel(2, false))
                && Bot.HasInExtra(CardId.Silvera) && SilveraEnabled())
                return 7;
            // Paying a live set Woes resets it too late to chain this turn.
            // Keep it behind other renewable payments for Queen.
            if (_pure && source == CardId.Diabell && Duel.Player == 1 && c.Id == CardId.Woes
                && c.Location == CardLocation.SpellZone && c.IsFacedown() && CanReset(c))
                return 3;
            if (c.Id == CardId.Morrian && !UsedGrave(CardId.Morrian))
                return 1;
            if (CanReset(c))
                return 2;
            if (c.Id == CardId.Curse && c.Location == CardLocation.Hand && Bot.HasInDeck(CardId.Filia))
                return 3;
            if (c.Id == CardId.Witch && Field(CardId.Witch) && (source == CardId.Elzette || Costs().Count() == 1))
                return 4;
            if (c.Id == CardId.Witch && Field(CardId.Witch))
                return 10;
            if (c.IsCode(CardId.Woes, CardId.Tales, CardId.Filia, _CardId.CalledByTheGrave))
                return 8;
            return 5;
        }

        protected static IList<ClientCard> Pick(IEnumerable<ClientCard> preferred, int min, int max)
        {
            int need = Math.Max(1, min);
            if (max < need)
                return null;
            List<ClientCard> picks = preferred.Distinct().Take(need).ToList();
            return picks.Count == need ? picks : null;
        }

        // Woes can use the existing pair. The newly summoned Silvy must stay
        // on the field for its delayed search in the immediately following chain.
        private sealed class WoesRecovery
        {
            public ChainInfo Link;
            public List<ClientCard> Pair;
            public CardLocation RecruitFrom;
            public ClientCard Recruit, Silvera;
            public bool ChoseSilvera;
        }

        private bool CanTakeTales()
        {
            return !Backrow(CardId.Tales) && Searchable(CardId.Tales) && !DefaultCheckWhetherCardIdIsNegated(CardId.Tales)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true);
        }

        private bool LiveSummon(ClientCard card)
        {
            return card != null && card.Controller == 0 && card.Location == CardLocation.MonsterZone
                && card.IsSpecialSummoned && Bot.GetFaceupMonsters().Contains(card)
                && !DefaultCheckWhetherCardIsNegated(card);
        }

        private bool CanUseOriginalPair(WoesRecovery route)
        {
            return route != null && Duel.GetCurrentSolvingChainInfo() == route.Link && !Duel.IsCurrentSolvingChainNegated()
                && LiveSummon(route.Recruit) && !route.Pair.Contains(route.Recruit)
                && route.Pair.All(Bot.GetFaceupMonsters().Contains) && SilveraPair(route.Pair) != null;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _rcielaSearch = null;
            _rcielaTales = null;
            _spoilsSilvy = null;
            _talesSilvy = _woesRecovery != null && LiveSummon(_woesRecovery.Recruit) && LiveSummon(_woesRecovery.Silvera)
                && !_woesRecovery.Pair.Any(c => Bot.MonsterZone.Contains(c)) ? _woesRecovery.Recruit : null;
            _woesRecovery = null;
        }

        public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
            IList<ClientCard> mandatoryCards, int sum, int min, int max)
        {
            WoesRecovery route = _woesRecovery;
            if (route != null && route.ChoseSilvera && CanUseOriginalPair(route) && mandatoryCards.All(route.Pair.Contains))
            {
                var picks = route.Pair.Where(c => cards.Contains(c) && !mandatoryCards.Contains(c))
                    .OrderByDescending(c => c.Id == CardId.Silvy).Take(max).ToList();
                if (picks.Count >= min && picks.Count > 0)
                    return picks;
            }
            return base.OnSelectSynchroMaterial(cards, mandatoryCards, sum, min, max);
        }

        private ClientCard WoesTuner(IList<ClientCard> cards, bool forMaterial)
        {
            // Keep the hand card unless summoning from Deck gives the opponent
            // an extra draw on this turn. Save Silvy's search if consumed now.
            bool preferHand = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && DefaultCheckWhetherEnemyCanDraw();
            return cards.Where(c => c.Controller == 0 && (c.Id == CardId.Silvy || forMaterial && c.Id == CardId.Rucia)
                && !c.IsDisabled() && (c.Location == CardLocation.Deck && Bot.HasInDeck(c.Id)
                    || c.Location == CardLocation.Hand && Bot.Hand.Contains(c)))
                .OrderByDescending(c => c.Location == (preferHand ? CardLocation.Hand : CardLocation.Deck))
                .ThenByDescending(c => c.Id == CardId.Rucia).FirstOrDefault();
        }

        private bool KeepSpoilsSilvy()
        {
            // Spoils resolved above Woes. Its Silvy must still be on the
            // field after the Synchro to search on the next chain.
            if (!_pure || Duel.Player != 1 || !LiveSummon(_spoilsSilvy) || !SilvyCanSearch())
                return false;
            var pair = Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), 6, 1, 1, false, false,
                c => c != _spoilsSilvy && c.IsCode(CardId.Silvy, CardId.Rucia) && c.Level == 4,
                c => c.IsCode(CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette) && c.Level == 2)
                .OrderByDescending(p => p.Any(c => c.Id == CardId.AzaminaElzette)).FirstOrDefault();
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private IList<ClientCard> ChooseWoes(IList<ClientCard> cards, int min, int max)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (_pure && Duel.Player == 1 && min == 1 && max == 1 && link != null && link.ActivatePlayer == 0
                && link.IsActivateCode(CardId.Woes) && !Duel.IsCurrentSolvingChainNegated() && CanFlip() && SilveraEnabled())
            {
                // After Queen pays for a first Silvera, a revived Astellar
                // needs a level-four tuner to answer a new threat with a second.
                if (HasLevel(6, true) && HasLevel(2, false) && !HasLevel(4, true) && Bot.HasInExtra(CardId.Silvera))
                {
                    ClientCard tuner = WoesTuner(cards, true);
                    if (tuner != null)
                        return new[] { tuner };
                }
                ClientCard recruit = !Used(CardId.Silvy) && CanTakeTales() ? WoesTuner(cards, false) : null;
                // An earlier Silvera can stay on the field. Only the original
                // material pair needs to be available for the next Synchro.
                if (recruit != null && Bot.HasInExtra(CardId.Silvera))
                {
                    var pair = SilveraPair(Bot.GetFaceupMonsters());
                    if (pair != null)
                    {
                        _woesRecovery = new WoesRecovery { Link = link, Pair = pair, RecruitFrom = recruit.Location };
                        return new[] { recruit };
                    }
                }
                ClientCard silvera = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Extra
                    && c.Id == CardId.Silvera);
                if (silvera != null && !Used(CardId.Silvy) && CanTakeTales() && CanUseOriginalPair(_woesRecovery))
                {
                    _woesRecovery.ChoseSilvera = true;
                    return new[] { silvera };
                }
            }
            _woesRecovery = null;
            if (cards.Any(c => c.Location == CardLocation.Extra))
            {
                IList<ClientCard> target = CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Diabell, CardId.Rciela) :
                    Prefer(cards, min, max, CardId.Diabell, CardId.Rciela, CardId.Silvera);
                if (target != null && target.Count == 1)
                {
                    if (target[0].Id == CardId.Diabell)
                        Synchro(8, CardId.Rciela, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Silvera);
                    else if (!KeepSpoilsSilvy())
                        Synchro(6, CardId.AzaminaElzette, CardId.Silvy, CardId.Astellar, CardId.Rucia, CardId.Elzette);
                }
                return target;
            }
            if (HasLevel(6, true) || HasLevel(4, true))
                return Prefer(cards, min, max, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Diabellze);
            if (HasLevel(2, false) || !Used(CardId.Silvy) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, CardId.Silvy, CardId.Rucia, CardId.Diabellze);
            return Prefer(cards, min, max, CardId.Diabellze, CardId.Silvy, CardId.Astellar, CardId.Elzette);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            IList<ClientCard> plan = PlannedPicks(source, cards, min, max, hint);
            if (plan != null)
                return plan;
            if (hint == HintMsg.SynchroMaterial || hint == HintMsg.FusionMaterial)
                return null;
            if (source == CardId.Vengeance && hint == HintMsg.Destroy)
                return Threat(cards.Where(LastingTarget).ToList(), min, max) ?? Threat(cards, min, max);
            if (hint == HintMsg.Destroy && (source == CardId.Baronne || source == CardId.Coral ||
                source == CardId.TriEdge) || source == CardId.Malong && hint == HintMsg.ReturnToHand ||
                source == CardId.Morrian && hint == HintMsg.Faceup)
                return Threat(cards, min, max);

            IEnumerable<ClientCard> own = cards.Where(c => c.Controller == 0);
            if (hint == HintMsg.ToGrave || hint == HintMsg.Discard && source == CardId.Coral)
            {
                if (source == CardId.Diabellze && cards.Any(c => c.Location == CardLocation.Deck))
                {
                    if (Bot.HasInDeck(CardId.Filia) && !Hand(CardId.Filia) && !Hand(CardId.Vengeance))
                        return Prefer(cards, min, max, CardId.Curse, CardId.Vengeance, CardId.Morrian, CardId.Spoils);
                    return Prefer(cards, min, max, CardId.Vengeance, CardId.Morrian, CardId.Curse, CardId.Spoils);
                }
                if (source == CardId.Curse)
                    return Prefer(cards, min, max, CardId.Astellar, CardId.Elzette, CardId.Silvy, CardId.Rucia, CardId.Malong, CardId.AzaminaElzette, CardId.Rciela);
                if (source == CardId.Astellar || source == CardId.Elzette || source == CardId.Rciela || source == CardId.Diabellze ||
                    source == CardId.Diabell || source == CardId.Rucia || source == CardId.Coral)
                    return Pick(own.OrderBy(c => CostRank(source, c)), min, max);
            }
            if (source == CardId.Witch && hint == HintMsg.Target)
                return Prefer(cards, min, max, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette);
            if (source == CardId.Vengeance && hint == HintMsg.Remove)
                return Pick(own.OrderByDescending(c => c.IsCode(CardId.Filia, CardId.Curse))
                    .ThenByDescending(c => c.Location == CardLocation.Grave), min, max);
            if (source == CardId.Filia && hint == HintMsg.OperateCard)
                return Hand(CardId.Vengeance) || Grave(CardId.Vengeance) ? Prefer(cards, min, max, CardId.Diabellze, CardId.Vengeance) :
                    Prefer(cards, min, max, CardId.Vengeance, CardId.Diabellze);
            if ((source == CardId.Silvy || source == CardId.Rucia) && hint == HintMsg.ToDeck)
            {
                IList<ClientCard> rescue = Pick(own.Where(c => c.Location == CardLocation.MonsterZone &&
                    Duel.ChainTargets.Contains(c)), min, max);
                if (rescue != null)
                    return rescue;
                return Prefer(own.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                    CardId.Rciela, CardId.Silvera, CardId.Diabell);
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == CardId.Silvy && _talesSilvy != null && Duel.Player == 1 && min == 1 && max == 1
                    && Duel.GetCurrentSolvingChainInfo()?.RelatedCard == _talesSilvy && !Duel.IsCurrentSolvingChainNegated()
                    && LiveSummon(_talesSilvy) && CanTakeTales())
                {
                    _talesSilvy = null;
                    ClientCard tales = own.FirstOrDefault(c => c.Location == CardLocation.Deck && c.Id == CardId.Tales);
                    if (tales != null)
                        return new[] { tales };
                }
                // Rciela can search a LIGHT Spellcaster. When Tales can
                // reset after this chain, take an interruption for this Main
                // Phase instead of searching a second copy of the payment.
                if (_pure && source == CardId.Rciela && Duel.Player == 1
                    && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                    && _rcielaSearch != null && Duel.GetCurrentSolvingChainInfo() == _rcielaSearch
                    && !Duel.IsCurrentSolvingChainNegated() && Bot.Graveyard.Contains(_rcielaTales)
                    && !UsedGrave(CardId.Tales) && Bot.GetSpellCountWithoutField() < 5
                    && !DefaultCheckWhetherCardIdIsNegated(CardId.Tales)
                    && !DefaultCheckWhetherCardIdIsNegated(CardId.EffectVeiler)
                    && min == 1 && max == 1)
                {
                    ClientCard veiler = own.FirstOrDefault(c => c.Id == CardId.EffectVeiler && c.Location == CardLocation.Deck);
                    if (veiler != null)
                        return new[] { veiler };
                }
                if (source == CardId.Diabell)
                    return Prefer(cards, min, max, CardId.Tales, _CardId.CalledByTheGrave, CardId.Woes, CardId.Witch, CardId.Spoils, CardId.Filia);
                int[] targets = SearchOrder(source);
                if (targets != null)
                    return Prefer(cards, min, max, targets);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.Baronne)
                    return CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Vengeance, CardId.Diabell, CardId.Diabellze) :
                        Prefer(cards, min, max, CardId.Vengeance, CardId.Diabell, CardId.Diabellze, CardId.Rciela, CardId.Silvy);
                if (source == CardId.Astellar)
                    return Used(CardId.Silvy) ? Prefer(cards, min, max, CardId.Rucia, CardId.Silvy) : Prefer(cards, min, max, CardId.Silvy, CardId.Rucia);
                if (source == CardId.AzaminaElzette)
                    return HasLevel(4, true) || HasLevel(6, true)
                        ? Prefer(cards, min, max, CardId.AzaminaElzette, CardId.Astellar, CardId.Elzette, CardId.Diabellze)
                        : Prefer(cards, min, max, CardId.Silvy, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabellze, CardId.Rucia);
                if (source == CardId.Woes)
                    return ChooseWoes(cards, min, max);
                if (_pure && source == CardId.Spoils && Duel.Player == 1)
                    return SilvyCanSearch() ? Prefer(cards, min, max, CardId.Silvy, CardId.Diabellze)
                        : Prefer(cards, min, max, CardId.Diabellze, CardId.Silvy);
                if (source == CardId.Spoils && NeedElzetteForSilvera())
                    return Prefer(cards, min, max, CardId.Elzette, CardId.Astellar, CardId.AzaminaElzette, CardId.Diabellze);
                if (source == CardId.Spoils)
                    return Prefer(cards, min, max, CardId.Diabellze, CardId.Astellar, CardId.Silvy, CardId.Rucia, CardId.AzaminaElzette);
                if (source == CardId.Diabell || source == CardId.Vengeance)
                    return CanFlip() ? Prefer(cards, min, max, CardId.Silvera, CardId.Rciela, CardId.Malong, CardId.Coral) :
                        Prefer(cards, min, max, CardId.Rciela, CardId.Silvera, CardId.Coral, CardId.Malong);
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Witch, 3))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(CardId.Woes, 2))
                return CanFlip() || !Field(CardId.Diabell) || !Field(CardId.Rciela);
            if (desc == Util.GetStringId(CardId.Vengeance, 2))
                return CanFlip() || !Field(CardId.Rciela) || Duel.Player == 0;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int summon = options.IndexOf(Util.GetStringId(CardId.Spoils, 2));
            if (summon >= 0)
                return summon;
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Malong))
            {
                int adjust = MalongAdjustment(link.RelatedCard);
                int index = options.IndexOf(Util.GetStringId(CardId.Malong, adjust < 0 ? 3 : 2));
                if (index >= 0)
                    return index;
            }
            if (link != null && link.IsActivateCode(CardId.Filia))
            {
                if (_committed != null && _committed.Id == CardId.Filia && options.Contains(_committed.FiliaMode))
                    return options.IndexOf(_committed.FiliaMode);
                if (options.Contains(1152))
                    return options.IndexOf(1152);
            }
            return base.OnSelectOption(options);
        }
    }
}
