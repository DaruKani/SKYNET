using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks.MikankoSupport;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    /// <summary>
    /// First/second Mikanko executor for the updated Diviner/Dogmatika MDPro4 list.
    ///
    /// The installed cards.cdb and script.zip are authoritative.  This executor
    /// compares every currently offered Main Phase action, replans after every
    /// observed move/chain, and keeps prompt choices tied to the accepted action
    /// or immutable chain context.  It never reads hidden opponent identities.
    /// </summary>
    [Deck("Mikanko", "AI_Mikanko")]
    public sealed class MikankoExecutor : DefaultExecutor
    {
        public static class CardId
        {
            public const int Nibiru = 27204311;
            public const int PhoenixEnforcer = 60461804;
            public const int CyberSlash = 63261835;
            public const int Jizukiru = 63941210;
            public const int ThunderKing = 48770333;
            public const int LavaGolem = 102380;
            public const int Diviner = 92919429;
            public const int ArcLight = 79606837;
            public const int Nadir = 1984618;
            public const int Maximus = 95679145;
            public const int Nini = 54862960;
            public const int Ash = 14558127;
            public const int CalledBy = 24224830;
            public const int Reboot = 23002292;
            public const int Spiritwalk = 53174748;
            public const int Promise = 42705243;
            public const int Kagura = 16310544;
            public const int Ring = 40678060;
            public const int Garura = 11765832;
            public const int Ntss = 80532587;
            public const int Ferrijit = 26847978;
            public const int BreakSword = 62709239;
            public const int LocustKing = 4997565;
            public const int Sanaki = 11161666;
            public const int HaRe = 18377261;
            public const int HuLi = 6327734;
            public const int MaxxC = 23434538;
            public const int Ohime = 81260679;
            public const int FeatherDuster = 18144506;
            public const int ThreateningRoar = 36361633;
            public const int LightningStorm = 14532163;
            public const int PotOfSloth = 98476659;
            public const int TripleTacticsThrust = 35269904;
            public const int HiddenArmory = 52105192;
            public const int PreparationOfRites = 96729612;
            public const int ReflectionRondo = 79912449;
            public const int TripleTacticsTalent = 25311006;
            public const int DoubleEdgedSword = 41927278;
            public const int GreatCeremony = 44649322;
            public const int NobleTwins = 84550369;
            public const int FireDance = 80044027;
            public const int WaterArabesque = 43527730;
            public const int Mayowashidori = 57736667;
            public const int Rivalry = 78199891;

            public const int Uzuhime = 57566760;
            public const int Zeus = 90448279;
            public const int TyPhon = 93039339;
            public const int FortuneTune = 16259549;
            public const int DownerdMagician = 72167543;
            public const int Hiita = 48815792;
            public const int LittleKnight = 29301450;
            public const int Almiraj = 60303245;
            public const int Masquerena = 65741786;
            public const int KnightmarePhoenix = 2857636;
            public const int Accesscode = 86066372;
            public const int KnightmareUnicorn = 38342335;
            public const int Selene = 45819647;
        }

        private const int MikankoSetcode = 0x18d;
        private const int SystemSet = 1153;
        private const int SystemAddToHand = 1190;

        private static readonly Dictionary<int, int> MainDeckList = new Dictionary<int, int>
        {
            { 1984618, 3 },
            { 6327734, 2 },
            { 11161666, 2 },
            { 14558127, 2 },
            { 16310544, 1 },
            { 18377261, 1 },
            { 23002292, 2 },
            { 23434538, 1 },
            { 24224830, 1 },
            { 40678060, 1 },
            { 41927278, 1 },
            { 42705243, 1 },
            { 43527730, 3 },
            { 44649322, 2 },
            { 53174748, 1 },
            { 54862960, 1 },
            { 57736667, 1 },
            { 78199891, 1 },
            { 79912449, 1 },
            { 80044027, 2 },
            { 81260679, 3 },
            { 84550369, 3 },
            { 92919429, 3 },
            { 95679145, 1 }
        };

        private static readonly Dictionary<int, int> ExtraDeckList = new Dictionary<int, int>
        {
            { 2857636, 1 },
            { 4997565, 1 },
            { 11765832, 1 },
            { 26847978, 1 },
            { 29301450, 1 },
            { 57566760, 3 },
            { 62709239, 1 },
            { 65741786, 1 },
            { 72167543, 1 },
            { 79606837, 1 },
            { 80532587, 1 },
            { 90448279, 1 },
            { 93039339, 1 }
        };

        private sealed class Decision
        {
            public ExecutorType Type;
            public ClientCard Card;
            public int Description;
            public int Score;
            public string Reason;

            public override string ToString()
            {
                return Type + ":" + (Card == null ? 0 : Card.Id) + "/" + Description +
                    " score=" + Score + " " + Reason;
            }
        }

        private readonly OpponentAwareness _opponent = new OpponentAwareness();
        private readonly HashSet<string> _acceptedThisTurn = new HashSet<string>();
        private readonly HashSet<string> _resolvedThisTurn = new HashSet<string>();
        private int _acceptedId;
        private int _acceptedDescription = -1;
        private int _selectedEquipId;
        private string _lastCoverageKey;
        private bool _deckValidated;
        private bool _opponentMaxxCResolved;
        private int _ownSummonsThisTurn;
        private readonly HashSet<int> _enemyFieldEffectsThisTurn = new HashSet<int>();
        private bool _nobleStarter;
        private int _nobleMillId;
        private bool _normalCommitted;
        private bool _armoryNormalLock;
        private bool _extraDeckLocked;
        private bool _mikankoExtraOnly;
        private bool _waterIgnitionAttempted;
        private bool _tyPhonSummonPending;
        private bool _allSummonsLocked;
        private bool _attacksBlocked;
        private ClientCard _repeatAttacker;
        private string _routeLog;
        private MainPhase _evaluatedMain;
        private ContinuationResult _mainOhime;
        private ContinuationResult _mainNoble;
        private bool _mainNobleEvaluated;
        private Decision _mainArmory;

        private static readonly int[] StarterBodies =
            { CardId.HaRe, CardId.HuLi, CardId.Nini, CardId.Sanaki };
        private static readonly int[] ContinuationCards =
        {
            CardId.Ohime, CardId.NobleTwins, CardId.GreatCeremony, CardId.WaterArabesque,
            CardId.FireDance, CardId.Mayowashidori, CardId.DoubleEdgedSword, CardId.ReflectionRondo,
            CardId.Rivalry, CardId.Spiritwalk, CardId.Ring, CardId.Promise, CardId.Kagura,
            CardId.Sanaki, CardId.HaRe, CardId.HuLi, CardId.Nini
        };

        // Small script-derived model for choosing which engine to keep and commit.
        // Only the first action/prompt answer is sent to the engine.
        private sealed class Continuation
        {
            public List<int> Hand, Deck, Grave, Ready, Bodies, Equipped;
            public Dictionary<int, int> MaterialHosts;
            public List<ClientCard> Enemies;
            public int FreeMonster, FreeSpell, Materials, Removed, Damage;
            public int NobleMill, NobleSet;
            public bool Normal, Summons, Xyz, Ohime, Noble, Ceremony, Mill, Fire, Water, Mayowashidori;
            public bool RedirectsToBanished, RemovalSpent, Interaction, Battle, ExtraOnly, HandSpells;
            public bool DpeCanLeaveField, CyberSlashReady;
            public string Steps = "";

            public Continuation Copy(string step)
            {
                Continuation copy = (Continuation)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Deck = new List<int>(Deck);
                copy.Grave = new List<int>(Grave);
                copy.Ready = new List<int>(Ready);
                copy.Bodies = new List<int>(Bodies);
                copy.Equipped = new List<int>(Equipped);
                copy.Enemies = new List<ClientCard>(Enemies);
                copy.MaterialHosts = new Dictionary<int, int>(MaterialHosts);
                copy.Steps = Steps.Length == 0 ? step : Steps + " -> " + step;
                return copy;
            }

            public bool Has(int id)
            {
                return Hand.Contains(id) || Ready.Contains(id);
            }

            public bool CanUse(int id)
            {
                return Ready.Contains(id) || HandSpells && FreeSpell > 0 && Hand.Contains(id);
            }

            public void Send(int id)
            {
                if (!RedirectsToBanished)
                    Grave.Add(id);
            }

            public void UseSpell(int id, bool stays)
            {
                if (Ready.Remove(id))
                {
                    if (!stays) FreeSpell++;
                }
                else
                {
                    Hand.Remove(id);
                    if (stays) FreeSpell--;
                }
                if (!stays) Send(id);
            }

            public void Summon(int id, List<int> origin, bool equipped)
            {
                origin.Remove(id);
                Bodies.Add(id);
                FreeMonster--;
                if (equipped) Equipped.Add(id);
            }

            public bool Reflector
            {
                get { return Bodies.Contains(CardId.Ohime) || Bodies.Contains(CardId.Uzuhime) ||
                    Equipped.Any(IsReflectorId); }
            }
        }

        private sealed class ContinuationResult
        {
            public Continuation End;
            public int Value;

            public override string ToString()
            {
                return (End.Steps.Length == 0 ? "hold" : End.Steps) +
                    " [bodies=" + string.Join(",", End.Bodies) + " equipped=" + string.Join(",", End.Equipped) +
                    " overlay=" + End.Materials + " damage=" + End.Damage + " interaction=" + End.Interaction +
                    " hand=" + End.Hand.Count + " normal=" + End.Normal + " MikankoExtraOnly=" + End.ExtraOnly + "]";
            }
        }

        private sealed class SearchChoice
        {
            public int Add, Discard;
            public ContinuationResult Line;
        }

        private int _plannedNobleSet;

        public MikankoExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            // Fast effects and optional triggers are evaluated before own-turn planning.
            AddExecutor(ExecutorType.Activate, CardId.Ash, DefaultAshBlossomAndJoyousSpring);
            AddExecutor(ExecutorType.Activate, CardId.CalledBy, DefaultCalledByTheGrave);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, NibiruEffect);
            AddExecutor(ExecutorType.Activate, TacticalActivation);

            // A lethal reflection line may deliberately enter Battle before using
            // optional extenders.  Otherwise the bounded offered-action comparison runs.
            AddExecutor(ExecutorType.GoToBattlePhase, EnterBattlePhase);
            AddExecutor(ExecutorType.Activate, PlannedMainAction);
            AddExecutor(ExecutorType.SpSummon, PlannedMainAction);
            AddExecutor(ExecutorType.Summon, PlannedMainAction);
            AddExecutor(ExecutorType.SpellSet, PlannedMainAction);
            AddExecutor(ExecutorType.Repos, MonsterRepos);
            AddExecutor(ExecutorType.GoToEndPhase, EndWithoutPointlessBattle);
        }

        public override bool OnSelectHand()
        {
            // Diviner, Noble Twins and the Dogmatika package support a first-turn board.
            return true;
        }

        private int EffectIndex(int id, int description)
        {
            for (int i = 0; i < 16; i++)
            {
                if (description == Util.GetStringId(id, i))
                    return i;
            }
            return -1;
        }

        // Choose from visible resources, not from a fixed opening hand script.
        // The Noble route intent is set by its actual mill choice, then each
        // remaining step checks current zones and legal offers independently.
        private bool CanStartNobleAlone()
        {
            return !_allSummonsLocked && !_extraDeckLocked && !_normalCommitted && !Bot.GetMonsters().Any(c => c.IsFaceup()) &&
                (Bot.HasInDeck(CardId.HaRe) || Bot.Graveyard.Any(c => c.Id == CardId.HaRe) ||
                 Bot.HasInHand(CardId.HaRe) && Bot.HasInDeck(CardId.Sanaki)) &&
                (Bot.HasInDeck(CardId.FireDance) || Bot.HasInHandOrInSpellZone(CardId.FireDance));
        }

        private bool NobleOpening()
        {
            return !_allSummonsLocked && !_extraDeckLocked && _nobleStarter && !Bot.HasInMonstersZone(CardId.Uzuhime);
        }

        private Continuation ObserveContinuation()
        {
            List<ClientCard> monsters = Bot.GetFaceupMonsters().Where(c => !c.IsDisabled()).ToList();
            return new Continuation
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Deck = ContinuationCards.SelectMany(id => Enumerable.Repeat(id, Bot.GetCardCountInDeck(id))).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Ready = Bot.GetSpells().Where(c => c.IsFacedown())
                    .Where(c => c.Id != CardId.GreatCeremony || Duel.MainPhase.ActivableCards.Contains(c))
                    .Select(c => c.Id).ToList(),
                Bodies = monsters.Select(c => c.Id).ToList(),
                Equipped = monsters.Where(c => c.EquipCards.Count > 0).Select(c => c.Id).ToList(),
                Enemies = Enemy.GetFaceupMonsters(),
                FreeMonster = Bot.MonsterZone.Take(5).Count(c => c == null),
                FreeSpell = FreeSpellSlots(),
                Materials = Bot.GetMonsters().Sum(c => c.Overlays.Count),
                MaterialHosts = Bot.GetMonsters().Where(c => c.Overlays.Count > 0)
                    .GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Sum(c => c.Overlays.Count)),
                Normal = !_normalCommitted && !_armoryNormalLock,
                Summons = !_allSummonsLocked,
                Xyz = !_extraDeckLocked && Bot.ExtraDeck.Any(c => c.Id == CardId.Uzuhime),
                Ohime = !Used(CardId.Ohime, 1),
                Noble = !Used(CardId.NobleTwins, 0) && !Used(CardId.NobleTwins, 1),
                Ceremony = !Used(CardId.GreatCeremony, 0),
                Mill = !Used(CardId.GreatCeremony, 1),
                Fire = !Used(CardId.FireDance, 0),
                Water = !_waterIgnitionAttempted,
                Mayowashidori = !Used(CardId.Mayowashidori, 1),
                RedirectsToBanished = DefaultCheckWhetherBotWillBeBanished(),
                RemovalSpent = !HasLiveEquipRemoval(),
                DpeCanLeaveField = Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.PhoenixEnforcer && !c.IsDisabled()),
                CyberSlashReady = HasLiveCyberSlash(),
                Interaction = HasBankedInteraction(),
                Battle = OwnBattleWindow(),
                ExtraOnly = _mikankoExtraOnly,
                HandSpells = !Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true, true) &&
                    !Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true, true)
            };
        }

        private bool HasLiveEquipRemoval()
        {
            // The public DPE effect can destroy an Equip before it resolves.
            // A named HOPT may already be spent even if DPE changed zones.
            return !_enemyFieldEffectsThisTurn.Contains(CardId.PhoenixEnforcer) &&
                Enemy.GetFaceupMonsters().Any(c => c.Id == CardId.PhoenixEnforcer && !c.IsDisabled());
        }

        private bool IsLiveCyberSlash(ClientCard card)
        {
            return card != null && card.Controller == 1 && card.IsCode(CardId.CyberSlash) &&
                card.IsFaceup() && !card.IsDisabled() && !_enemyFieldEffectsThisTurn.Contains(CardId.CyberSlash);
        }

        private bool HasLiveCyberSlash()
        {
            return Enemy.GetFaceupMonsters().Any(IsLiveCyberSlash);
        }

        private bool NadirCanClearCyberSlash()
        {
            return HasLiveCyberSlash() && Bot.ExtraDeck.Any(c => c.Id == CardId.Ntss) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra);
        }

        private bool CyberSlashCanBounceWaterHost(ClientCard card)
        {
            if (card == null) return true;
            if (card.Controller == 1) return card.HasSetcode(0x64) || IsLiveCyberSlash(card);
            return !card.HasSetcode(MikankoSetcode) || !Bot.GetMonsters().Any(c =>
                c.Id == CardId.HuLi && IsLiveReflector(c));
        }

        private bool IsMikankoSearchCard(int id, CardType type = 0)
        {
            NamedCard card = NamedCard.Get(id);
            return card != null && card.HasSetcode(MikankoSetcode) &&
                (type == 0 || (card.Type & (int)type) != 0);
        }

        private IEnumerable<Continuation> ProjectNoble(Continuation state)
        {
            if (!state.Noble || !state.CanUse(CardId.NobleTwins) || state.RedirectsToBanished ||
                state.FreeSpell < (state.Ready.Contains(CardId.NobleTwins) ? 1 : 2)) yield break;
            int[] mills = { CardId.HaRe, CardId.HuLi, CardId.Sanaki, CardId.GreatCeremony, CardId.Mayowashidori };
            int[] sets = { CardId.FireDance, CardId.GreatCeremony, CardId.WaterArabesque, CardId.Rivalry };
            foreach (int mill in mills.Where(state.Deck.Contains))
                foreach (int set in sets.Where(id => state.Deck.Count(c => c == id) > (id == mill ? 1 : 0)))
                {
                    if (state.Has(set)) continue;
                    Continuation next = state.Copy("Noble Twins sends " + CardName(mill) + ", Sets " + CardName(set));
                    next.UseSpell(CardId.NobleTwins, false);
                    next.Noble = false;
                    next.NobleMill = mill;
                    next.NobleSet = set;
                    next.ExtraOnly = true;
                    next.Deck.Remove(mill);
                    next.Send(mill);
                    next.Deck.Remove(set);
                    // A Quick-Play Spell or Trap just Set by Noble cannot activate this turn.
                    if (set == CardId.GreatCeremony || set == CardId.Rivalry)
                        next.Interaction |= set == CardId.GreatCeremony && next.Hand.Contains(CardId.Ohime);
                    else
                        next.Ready.Add(set);
                    next.FreeSpell--;
                    yield return next;
                }
        }

        private static string CardName(int id)
        {
            NamedCard card = NamedCard.Get(id);
            return card == null ? id.ToString() : card.Name;
        }

        private IEnumerable<Continuation> ProjectWater(Continuation state, bool fromGrave)
        {
            if (!state.Water || !state.Summons || state.FreeMonster == 0) yield break;
            IEnumerable<int> reachable = StarterBodies.Where(id => state.Hand.Contains(id) || state.Deck.Contains(id));
            if (!reachable.Any()) yield break;
            var targets = state.Enemies.Where(c => !c.IsShouldNotBeSpellTrapTarget()).Select(c => new
            {
                Enemy = c, Id = c.Id
            }).Concat(state.Bodies.Distinct().Select(id => new { Enemy = (ClientCard)null, Id = id }));
            foreach (var target in targets)
                foreach (int recruit in reachable.Where(id => id != target.Id))
                {
                    // Water's ignition is a Spell effect even when Ohime
                    // equipped it from GY. Do not count a lost host as extension.
                    if (state.CyberSlashReady && (target.Enemy == null
                        ? !state.Equipped.Contains(CardId.HuLi) || !IsMikankoSearchCard(target.Id)
                        : target.Enemy.HasSetcode(0x64) || IsLiveCyberSlash(target.Enemy)))
                        continue;
                    bool interrupted = !state.RemovalSpent;
                    string equip = (fromGrave ? "Ohime equips Water from GY to " : "Water targets ") + CardName(target.Id);
                    Continuation next = state.Copy(equip + (interrupted ?
                        " -> live DPE can destroy Water before ignition" : " -> recruit " + CardName(recruit)));
                    if (fromGrave)
                    {
                        next.Ohime = false;
                        next.Grave.Remove(CardId.WaterArabesque);
                        if (!interrupted) next.FreeSpell--;
                    }
                    else
                        next.UseSpell(CardId.WaterArabesque, !interrupted);
                    if (interrupted)
                    {
                        if (fromGrave) next.Send(CardId.WaterArabesque);
                        next.RemovalSpent = true;
                        // DPE can always choose itself. Never reserve it as a
                        // damage target in the branch where it spends removal.
                        next.Enemies.RemoveAll(c => c.Id == CardId.PhoenixEnforcer);
                        next.DpeCanLeaveField = false;
                        yield return next;
                        break;
                    }
                    next.Water = false;
                    next.Summon(recruit, next.Deck.Contains(recruit) ? next.Deck : next.Hand, true);
                    if (target.Enemy != null)
                    {
                        next.Enemies.Remove(target.Enemy);
                        next.Removed++;
                    }
                    else
                    {
                        next.Bodies.Remove(target.Id);
                        next.FreeMonster++;
                        next.Equipped.Remove(target.Id); // No credit for an untracked Equip leaving.
                        NamedCard original = NamedCard.Get(target.Id);
                        if (original != null && (original.Type &
                            (int)(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link | CardType.Token)) == 0)
                            next.Hand.Add(target.Id);
                        int materialCount;
                        if (next.MaterialHosts.TryGetValue(target.Id, out materialCount))
                        {
                            next.Materials -= materialCount;
                            next.MaterialHosts.Remove(target.Id);
                        }
                    }
                    yield return next;
                }
        }

        private IEnumerable<Continuation> ProjectEngine(Continuation state)
        {
            foreach (Continuation noble in ProjectNoble(state)) yield return noble;
            if (state.Summons && state.FreeMonster > 0)
            {
                if (state.Normal)
                    foreach (int id in StarterBodies.Where(state.Hand.Contains))
                    {
                        Continuation next = state.Copy("Normal Summon " + CardName(id));
                        next.Normal = false;
                        next.Summon(id, next.Hand, false);
                        yield return next;
                    }
                if (state.Ceremony && state.CanUse(CardId.GreatCeremony))
                    foreach (int id in StarterBodies.Concat(new[] { CardId.Ohime }).Where(state.Hand.Contains))
                    {
                        Continuation next = state.Copy("Ceremony summons " + CardName(id));
                        next.Ceremony = false;
                        next.UseSpell(CardId.GreatCeremony, false);
                        next.Summon(id, next.Hand, false);
                        yield return next;
                    }
                if (state.Fire && state.CanUse(CardId.FireDance))
                    foreach (int id in StarterBodies.Where(id => state.Hand.Contains(id) || state.Grave.Contains(id)))
                    {
                        Continuation next = state.Copy("Fire Dance summons and equips " + CardName(id));
                        next.Fire = false;
                        next.UseSpell(CardId.FireDance, true);
                        next.Summon(id, next.Grave.Contains(id) ? next.Grave : next.Hand, true);
                        // Fire Dance's summon still resolves if DPE destroys
                        // the spell in the chain. Its Equip step then fails.
                        if (!state.RemovalSpent)
                        {
                            next.Steps += " (DPE can leave the recruit unequipped)";
                            next.Equipped.Remove(id);
                            next.Send(CardId.FireDance);
                            next.FreeSpell++;
                            next.Enemies.RemoveAll(c => c.Id == CardId.PhoenixEnforcer);
                            next.DpeCanLeaveField = false;
                            next.RemovalSpent = true;
                        }
                        yield return next;
                    }
                if (state.Noble && state.Materials > 0 && state.Grave.Contains(CardId.NobleTwins) &&
                    !state.Bodies.Contains(CardId.Ohime) && (state.Hand.Contains(CardId.Ohime) || state.Deck.Contains(CardId.Ohime)))
                {
                    Continuation next = state.Copy("banish Noble Twins + detach 1 -> summon Ohime");
                    next.Noble = false;
                    next.Grave.Remove(CardId.NobleTwins);
                    next.Materials--;
                    int host = next.MaterialHosts.First(p => p.Value > 0).Key;
                    next.MaterialHosts[host]--;
                    next.Summon(CardId.Ohime, next.Deck.Contains(CardId.Ohime) ? next.Deck : next.Hand, false);
                    yield return next;
                }
                if (state.Mayowashidori && state.FreeSpell > 0 && state.Grave.Contains(CardId.Mayowashidori))
                    foreach (int id in StarterBodies.Where(state.Grave.Contains))
                    {
                        Continuation next = state.Copy("Mayowashidori revives and equips " + CardName(id));
                        next.Mayowashidori = false;
                        next.Grave.Remove(CardId.Mayowashidori);
                        next.FreeSpell--;
                        next.Summon(id, next.Grave, true);
                        yield return next;
                    }
            }
            int[] materials = state.Bodies.Where(id => StarterBodies.Contains(id) && !state.Equipped.Contains(id))
                .Take(2).ToArray();
            if (state.Summons && state.Xyz && materials.Length == 2 && !state.Bodies.Contains(CardId.Uzuhime))
            {
                Continuation next = state.Copy("Xyz Summon Uzuhime using two unequipped Level 3 Mikanko");
                next.Xyz = false;
                foreach (int id in materials) next.Bodies.Remove(id);
                next.FreeMonster++;
                next.Bodies.Add(CardId.Uzuhime);
                next.Materials += 2;
                next.MaterialHosts[CardId.Uzuhime] = 2;
                yield return next;
            }
            if (state.CanUse(CardId.WaterArabesque))
                foreach (Continuation next in ProjectWater(state, false)) yield return next;

            if (state.Mill && !state.RedirectsToBanished && state.Grave.Contains(CardId.GreatCeremony))
                foreach (int id in new[] { CardId.Mayowashidori, CardId.WaterArabesque }
                    .Where(state.Deck.Contains))
                {
                    Continuation next = state.Copy("banish Ceremony -> send " + CardName(id));
                    next.Mill = false;
                    next.Grave.Remove(CardId.GreatCeremony);
                    next.Deck.Remove(id);
                    next.Send(id);
                    yield return next;
                }

            if (state.Ohime && state.FreeSpell > 0 && state.Bodies.Contains(CardId.Ohime) &&
                state.Grave.Contains(CardId.WaterArabesque))
                foreach (Continuation next in ProjectWater(state, true)) yield return next;

            foreach (Continuation next in ProjectEquipment(state)) yield return next;
        }

        private IEnumerable<Continuation> ProjectEquipment(Continuation state)
        {
            bool ohime = state.Ohime && state.Bodies.Contains(CardId.Ohime) && state.FreeSpell > 0;
            foreach (int equip in new[] { CardId.Mayowashidori, CardId.DoubleEdgedSword, CardId.Ring })
            {
                bool fromGrave = !state.CanUse(equip) && ohime && state.Grave.Contains(equip);
                if (!fromGrave && !state.CanUse(equip)) continue;
                foreach (int body in state.Bodies.Distinct().Where(id => StarterBodies.Contains(id) &&
                    IsReflectorId(id) && !state.Equipped.Contains(id)))
                {
                    Continuation next = state.Copy((fromGrave ? "Ohime equips " : "equip ") + CardName(equip) +
                        " to " + CardName(body));
                    if (fromGrave)
                    {
                        next.Ohime = false;
                        next.Grave.Remove(equip);
                        next.FreeSpell--;
                    }
                    else next.UseSpell(equip, true);
                    if (!state.RemovalSpent)
                    {
                        next.RemovalSpent = true;
                        next.Send(equip);
                        next.FreeSpell++;
                        next.Enemies.RemoveAll(c => c.Id == CardId.PhoenixEnforcer);
                        next.DpeCanLeaveField = false;
                    }
                    else
                        next.Equipped.Add(body);
                    yield return next;
                }
                if (equip != CardId.DoubleEdgedSword || !state.Reflector || !state.Battle ||
                    !state.RemovalSpent || HasLiveBattleStopper() || NightmarePainActive()) continue;
                int damage = state.Enemies.Where(c => c.IsAttack() && !c.IsShouldNotBeSpellTrapTarget() &&
                    (!state.DpeCanLeaveField || c.Id != CardId.PhoenixEnforcer) &&
                    SwordEscapeRisk(c, state.RemovalSpent) == 0)
                    .Select(c => 2 * (Math.Max(0, c.Attack) + 2000))
                    .DefaultIfEmpty(0).Max();
                if (damage <= state.Damage) continue;
                Continuation attack = state.Copy("Sword on stable opposing target -> " + damage + " reflected damage");
                if (fromGrave)
                {
                    attack.Ohime = false;
                    attack.Grave.Remove(equip);
                    attack.FreeSpell--;
                }
                else attack.UseSpell(equip, true);
                attack.Damage = damage;
                yield return attack;
            }
        }

        private int EndPositionValue(Continuation state)
        {
            if (state.Damage >= Enemy.LifePoints && Enemy.LifePoints > 0) return 10000;
            // Compare outcomes. Access and held resources break ties between comparable boards.
            int bodies = state.Reflector ? 110 : state.Bodies.Count > 0 ? 18 : 0;
            int protection = state.Equipped.Contains(CardId.HuLi) ? 24 : 0;
            return bodies + protection + Math.Min(state.Bodies.Count, 3) * 7 +
                Math.Min(state.Materials, 2) * 9 + Math.Min(state.Removed, 2) * 22 +
                (state.Interaction ? 12 : 0) + Math.Min(state.Damage / 200, 35) +
                Math.Min(state.Hand.Count, 7) * 2 + (state.Normal ? 2 : 0);
        }

        private ContinuationResult FindContinuation(Continuation start, Stopwatch clock)
        {
            const int depth = 5;
            const int width = 6;
            const int maxNodes = 72;
            int nodes = 0;
            var best = new ContinuationResult { End = start, Value = EndPositionValue(start) };
            var frontier = new List<Continuation> { start };
            for (int layer = 0; layer < depth && frontier.Count > 0 && clock.ElapsedMilliseconds < 32; layer++)
            {
                var candidates = new List<ContinuationResult>();
                foreach (Continuation parent in frontier)
                    foreach (Continuation next in ProjectEngine(parent))
                    {
                        if (++nodes > maxNodes || clock.ElapsedMilliseconds >= 32) return best;
                        var result = new ContinuationResult { End = next, Value = EndPositionValue(next) };
                        if (result.Value > best.Value) best = result;
                        candidates.Add(result);
                    }
                frontier = candidates.OrderByDescending(c => c.Value).Take(width).Select(c => c.End).ToList();
            }
            return best;
        }

        private List<SearchChoice> EvaluateOhime(IEnumerable<int> searches, IEnumerable<int> discards, bool alreadyAdded)
        {
            var clock = Stopwatch.StartNew();
            Continuation start = ObserveContinuation();
            var choices = new List<SearchChoice>();
            int[] availableDiscards = discards.Distinct().ToArray();
            // Give each search target one pass before testing additional discards.
            // A deadline cannot silently reserve all work for the first search.
            int[] adds = searches.Distinct().ToArray();
            for (int pass = 0; pass <= availableDiscards.Length; pass++)
                foreach (int add in adds)
                {
                    int[] options = alreadyAdded ? availableDiscards : availableDiscards.Concat(new[] { add }).Distinct().ToArray();
                    if (pass >= options.Length) continue;
                    int discard = options[pass];
                    if (clock.ElapsedMilliseconds >= 32) return choices;
                    Continuation state = start.Copy(alreadyAdded ? "discard " + CardName(discard) :
                        "Ohime adds " + CardName(add) + ", discards " + CardName(discard));
                    if (!alreadyAdded)
                    {
                        state.Deck.Remove(add);
                        state.Hand.Add(add);
                    }
                    if (!state.Hand.Remove(discard)) continue;
                    state.Send(discard);
                    choices.Add(new SearchChoice { Add = add, Discard = discard, Line = FindContinuation(state, clock) });
                }
            return choices;
        }

        private ContinuationResult ArmoryContinuation(Continuation start, int id, bool grave, Stopwatch clock)
        {
            Continuation next = start.Copy("Hidden Armory adds " + CardName(id) + " (Normal Summon/Set barred)");
            next.UseSpell(CardId.HiddenArmory, false);
            next.Normal = false;
            (grave ? next.Grave : next.Deck).Remove(id);
            next.Hand.Add(id);
            // The unknown top card can change this line. The search callback
            // evaluates the actual post-cost offer again.
            return FindContinuation(next, clock);
        }

        private SearchChoice SelectOhimePair(IEnumerable<int> searches, IEnumerable<int> discards, bool alreadyAdded)
        {
            List<SearchChoice> choices = EvaluateOhime(searches, discards, alreadyAdded);
            SearchChoice best = choices.OrderByDescending(c => c.Line.Value).FirstOrDefault();
            if (best != null)
            {
                SearchChoice lostNoble = choices.Where(c => c.Discard == CardId.NobleTwins)
                    .OrderByDescending(c => c.Line.Value).FirstOrDefault();
                Logger.DebugWriteLine("[Mikanko] Ohime continuation: " + best.Line +
                    (lostNoble == null ? "" : " | best discard-Noble branch (" + lostNoble.Line.Value +
                        " vs " + best.Line.Value + "): " + lostNoble.Line) +
                    " | compared " + choices.Count + " search/discard pairs");
            }
            return best;
        }

        private int ScoreArmory(out string reason)
        {
            RefreshContinuationOffers();
            if (_mainArmory == null)
            {
                string explanation;
                int score = EvaluateArmory(out explanation);
                _mainArmory = new Decision { Score = score, Reason = explanation };
            }
            reason = _mainArmory.Reason;
            return _mainArmory.Score;
        }

        private int EvaluateArmory(out string reason)
        {
            if (_normalCommitted || _armoryNormalLock)
            {
                reason = "Armory conflicts with an already committed Normal Summon or Set";
                return 0;
            }
            Continuation start = ObserveContinuation();
            var clock = Stopwatch.StartNew();
            ContinuationResult hold = FindContinuation(start, clock);
            ContinuationResult best = start.Grave.Concat(start.Deck).Distinct()
                .Where(id => { NamedCard c = NamedCard.Get(id); return c != null && (c.Type & (int)CardType.Equip) != 0; })
                .Select(id => ArmoryContinuation(start, id, start.Grave.Contains(id), clock))
                .OrderByDescending(c => c.Value).FirstOrDefault();
            if (best == null || best.Value <= hold.Value)
            {
                reason = "hold Armory: equip search with Normal Summon/Set barred lacks an improved continuation";
                return 0;
            }
            reason = best.ToString();
            return best.End.Damage >= Enemy.LifePoints ? 12800 : 9000;
        }

        private ContinuationResult ProjectOhimeOffer()
        {
            RefreshContinuationOffers();
            if (_mainOhime == null)
            {
                Continuation state = ObserveContinuation();
                int[] adds = state.Deck.Distinct().Where(id => id != CardId.Ohime && IsMikankoSearchCard(id)).ToArray();
                SearchChoice best = SelectOhimePair(adds, Bot.Hand.OrderBy(DiscardCost).Select(c => c.Id), false);
                _mainOhime = best == null ? null : best.Line;
            }
            return _mainOhime;
        }

        private ContinuationResult ProjectNobleOffer()
        {
            RefreshContinuationOffers();
            if (!_mainNobleEvaluated)
            {
                _mainNobleEvaluated = true;
                Continuation state = ObserveContinuation();
                var clock = Stopwatch.StartNew();
                _mainNoble = ProjectNoble(state).Select(next => FindContinuation(next, clock))
                    .OrderByDescending(c => c.Value).FirstOrDefault();
            }
            return _mainNoble;
        }

        private void RefreshContinuationOffers()
        {
            if (ReferenceEquals(_evaluatedMain, Duel.MainPhase)) return;
            _evaluatedMain = Duel.MainPhase;
            _mainOhime = null;
            _mainNoble = null;
            _mainNobleEvaluated = false;
            _mainArmory = null;
        }

        private bool DivinerMillPayoff()
        {
            return !Used(CardId.Diviner, 0) &&
                (Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight) &&
                    (!Bot.HasInHand(CardId.Ohime) && Bot.HasInDeck(CardId.Ohime) ||
                     Bot.HasInHand(CardId.Ohime) && !Bot.HasInHand(CardId.Kagura) && Bot.HasInDeck(CardId.Kagura)) ||
                 Bot.ExtraDeck.Any(c => c.Id == CardId.Ntss) &&
                    Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0);
        }

        private bool HasUnusedWaterStarter()
        {
            return !_allSummonsLocked && FreeSpellSlots() > 0 && !_waterIgnitionAttempted &&
                Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) &&
                Bot.HasInDeck(CardId.Sanaki) && !Used(CardId.Sanaki, 1);
        }

        private bool HasUsableOwnEquip()
        {
            return FreeSpellSlots() > 0 && Bot.Hand.Any(c =>
                c.Id == CardId.WaterArabesque || c.Id == CardId.Mayowashidori ||
                c.Id == CardId.DoubleEdgedSword && !HasReflector());
        }

        private bool HasFaceUpMikanko()
        {
            // Rondo and Rivalry check face-up archetype membership, not reflection.
            return Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasSetcode(MikankoSetcode));
        }

        private bool RondoTargetSafe(ClientCard c)
        {
            // A Sword-equipped opponent is our damage source. Taking control
            // of it reverses the liability and can expose us to double damage.
            return c != null && c.Controller == 1 && c.IsFaceup() && !HasLiveSword(c);
        }

        private int ReservedInteractionSlots()
        {
            // Spiritwalk/Rivalry need a destination for the new Equip even
            // while the Trap itself is still resolving.
            if (Bot.Hand.Any(c => c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry)) return 2;
            if (Bot.GetSpells().Any(c => !c.IsFaceup() &&
                (c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry))) return 1;
            if (Bot.HasInHand(CardId.Promise)) return 1;
            return 0;
        }

        private bool CanSpendOptionalEquipSlot(int slots)
        {
            return FreeSpellSlots() >= slots + ReservedInteractionSlots();
        }

        private bool RondoControlUseful()
        {
            var targets = Enemy.GetMonsters().Where(RondoTargetSafe).ToList();
            if (targets.Count == 0 || !Bot.MonsterZone.Take(5).Any(c => c == null))
                return false;
            if (OwnBattleWindow() && HasReflector() &&
                EstimatedReflectionDamage() >= Enemy.LifePoints) return false;
            // Keep the only good battle target rather than stealing it for no
            // improvement. On a defensive board take a real threat, not filler.
            if (HasReflector())
            {
                if (OwnBattleWindow() && Enemy.GetMonsterCount() == 1 && !CriticalEnemyBoard())
                    return false;
                return targets.Any(c => !c.IsDisabled() &&
                    (c.IsFloodgate() || c.IsMonsterDangerous() || c.Attack >= 2300 ||
                     Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 1 && x.RelatedCard == c)));
            }
            return true;
        }

        private bool RondoBridgeAvailable()
        {
            int slots = Bot.HasInHand(CardId.ReflectionRondo) ? 1 :
                Bot.GetSpells().Any(c => c.Id == CardId.ReflectionRondo && !c.IsFaceup()) ? 0 : 1;
            return CanSpendOptionalEquipSlot(slots) &&
                Bot.HasInHandOrInSpellZone(CardId.ReflectionRondo) &&
                !Bot.GetSpells().Any(c => c.Id == CardId.ReflectionRondo && c.IsFaceup()) &&
                RondoControlUseful();
        }

        private bool SanakiRecruitAvailable()
        {
            return !_allSummonsLocked && !Used(CardId.Sanaki, 1) &&
                (Bot.HasInDeck(CardId.HaRe) || Bot.HasInDeck(CardId.HuLi) || Bot.HasInDeck(CardId.Nini));
        }

        private bool CeremonySanakiMillReady()
        {
            return SanakiRecruitAvailable() && !Used(CardId.Sanaki, 2) &&
                Bot.HasInDeck(CardId.Sanaki) && FreeSpellSlots() >= 1 &&
                Bot.MonsterZone.Take(5).Any(c => c == null) &&
                Bot.GetMonsters().Any(c => c.Id == CardId.Sanaki && c.IsFaceup() && !c.IsDisabled());
        }

        private bool CeremonySanakiStartAvailable()
        {
            return !HasReflector() && SanakiRecruitAvailable() && !Used(CardId.Sanaki, 2) &&
                !Used(CardId.GreatCeremony, 1) && Bot.HasInHand(CardId.Sanaki) &&
                Bot.HasInDeck(CardId.Sanaki) && FreeSpellSlots() >= 1 &&
                Bot.MonsterZone.Take(5).Count(c => c == null) >= 2;
        }

        private bool RivalryBridgeAvailable()
        {
            return FreeSpellSlots() >= (Bot.HasInHand(CardId.Rivalry) ? 2 : 1) &&
                Bot.HasInHandOrInSpellZone(CardId.Rivalry) &&
                (Bot.HasInDeck(CardId.WaterArabesque) || Bot.HasInDeck(CardId.Mayowashidori) ||
                    Bot.HasInDeck(CardId.DoubleEdgedSword));
        }

        private bool HasBankedInteraction()
        {
            return Bot.GetSpells().Any(c => !c.IsFaceup() &&
                (c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry || c.Id == CardId.Promise)) &&
                FreeSpellSlots() >= 1 ||
                FreeSpellSlots() >= 2 && Bot.Hand.Any(c =>
                    c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry || c.Id == CardId.Promise);
        }

        // Do not blindly stop every one-card combo at four summons. Stop when
        // a real defensive alternative exists, including a banked equip/interaction.
        private bool NibiruSafeStop()
        {
            return Duel.Player == 0 && !OwnBattleWindow() && _ownSummonsThisTurn >= 4 &&
                !(_enemyFieldEffectsThisTurn.Contains(CardId.Nibiru)) &&
                !CriticalEnemyBoard() && ProtectedControl() &&
                Bot.GetMonsters().Any(c => c.Id == CardId.HuLi && IsLiveReflector(c)) &&
                HasBankedInteraction() && (Bot.GetMonsters().Count(IsLiveReflector) >= 2 ||
                    FreeSpellSlots() >= 3 && Bot.HasInHand(CardId.Mayowashidori) &&
                    Bot.GetMonsters().Any(c => c.Id == CardId.HaRe && c.IsFaceup() && c.EquipCards.Count == 0));
        }

        // Public escape effects only. Cartesia can use another monster as
        // Fusion material during the Main Phase; S:P can remove another target.
        // Unknown hands and set cards are not assumed to contain an answer.
        private int SwordEscapeRisk(ClientCard target)
        {
            return SwordEscapeRisk(target, false);
        }

        private int SwordEscapeRisk(ClientCard target, bool dpeSpent)
        {
            if (target == null || target.Controller != 1 || !target.IsFaceup()) return 0;
            if (HasLiveBattleStopper() || NightmarePainActive()) return 4;
            if (!dpeSpent && HasLiveEquipRemoval()) return 3;
            if (target.Id == 59822133 && !target.IsDisabled()) return 3; // Blue-Eyes Spirit Dragon
            if (Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                (c.Id == 95515789 && !_enemyFieldEffectsThisTurn.Contains(95515789) ||
                 c.Id == CardId.LittleKnight && !_enemyFieldEffectsThisTurn.Contains(CardId.LittleKnight))))
                return 2;
            return 0;
        }

        private int SwordEnemyHit(ClientCard target)
        {
            if (target == null || !target.IsFaceup() || !target.IsAttack() ||
                !IsPublicBattleTarget(target)) return 0;
            return Bot.GetMonsters().Where(c => IsLiveReflector(c) && c.IsAttack())
                .Select(c => 2 * Math.Max(0, target.Attack + 2000 - c.Attack)).DefaultIfEmpty(0).Max();
        }

        private bool HasStableSwordTarget()
        {
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() &&
                SwordEscapeRisk(c) == 0 && SwordEnemyHit(c) > 0);
        }

        private bool HoldRiskySword()
        {
            if (NightmarePainActive() || HasLiveBattleStopper() && HasReflector()) return true;
            return Enemy.GetMonsterCount() > 0 && !HasStableSwordTarget() &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && SwordEscapeRisk(c) > 0) &&
                (HasBankedInteraction() || EstimatedReflectionDamage() > 0 &&
                 Enemy.GetMonsters().Any(c => SwordEscapeRisk(c) > 0 && SwordEnemyHit(c) < Enemy.LifePoints));
        }

        private bool SwordCanStartOwnBody()
        {
            return !HasReflector() && FreeSpellSlots() > 0 &&
                Bot.GetMonsters().Any(c => NeedsEquipTrigger(c) &&
                    c.EquipCards.Count == 0 &&
                    (IsReflectorId(c.Id) || c.Id == CardId.Sanaki && !_allSummonsLocked &&
                        !Used(CardId.Sanaki, 1) && (Bot.HasInDeck(CardId.HaRe) ||
                            Bot.HasInDeck(CardId.HuLi) || Bot.HasInDeck(CardId.Nini))));
        }

        // Before Water spends its single ignition, keep the best attack target
        // available if Sword + Sanaki -> Ha-Re can produce a reflected finish.
        // This is a conservative route estimate, not a guaranteed resolution.
        private bool WaterSwordRouteAvailable()
        {
            return !_allSummonsLocked && !_waterIgnitionAttempted && OwnBattleWindow() &&
                FreeSpellSlots() >= 2 && Bot.HasInHand(CardId.DoubleEdgedSword) &&
                !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) &&
                Bot.HasInDeck(CardId.Sanaki) && Bot.HasInDeck(CardId.HaRe) &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() &&
                    2L * (Math.Max(0, c.Attack) + 2000) >= Enemy.LifePoints);
        }

        // A bounded lookahead over the current legal offers, not over hidden
        // opponent cards. Never score Nadir/Maximus/TY-PHON recursively here.
        // Reject terminal summon locks while a productive engine action remains.
        private string ReachableEngineStep()
        {
            if (_allSummonsLocked || Duel.MainPhase == null) return null;
            MainPhase main = Duel.MainPhase;
            for (int i = 0; i < main.ActivableCards.Count; ++i)
            {
                ClientCard c = main.ActivableCards[i];
                if (c == null || c.Controller != 0 || DefaultCheckWhetherCardIsNegated(c)) continue;
                bool engine = c.Id == CardId.WaterArabesque || c.Id == CardId.FireDance ||
                    c.Id == CardId.NobleTwins || c.Id == CardId.GreatCeremony ||
                    c.Id == CardId.Ohime || c.Id == CardId.PreparationOfRites ||
                    c.Id == CardId.Mayowashidori || c.Id == CardId.Sanaki ||
                    c.Id == CardId.Promise || c.Id == CardId.Spiritwalk ||
                    c.Id == CardId.Kagura || c.Id == CardId.Rivalry ||
                    c.Id == CardId.DoubleEdgedSword || c.Id == CardId.ReflectionRondo;
                if (!engine) continue;
                string reason;
                if (ScoreActivation(c, main.ActivableDescs[i], out reason) > 0)
                    return c.Id + ": " + reason;
            }
            if (!_normalCommitted)
                foreach (ClientCard c in main.SummonableCards)
                {
                    string reason;
                    if (ScoreNormalSummon(c, out reason) > 0) return c.Id + ": " + reason;
                }
            if (!_extraDeckLocked && main.SpecialSummonableCards.Any(c => c.Id == CardId.Uzuhime) &&
                CanBuildUzuhime()) return "Uzuhime materials and equip search";
            return null;
        }

        private bool NeedsInteractionSpace()
        {
            return Bot.GetSpells().Any(c => c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry) ||
                Bot.Hand.Any(c => c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry);
        }

        private bool OpposingBoardPressure()
        {
            return CriticalEnemyBoard() || Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                !c.IsDisabled() && c.Attack >= 2500) ||
                Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack())
                    .Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;
        }

        private bool NeedsEquipTrigger(ClientCard c)
        {
            if (c == null || !c.IsFaceup() || c.IsDisabled()) return false;
            if (c.Id == CardId.Sanaki) return !Used(CardId.Sanaki, 1);
            if (c.Id == CardId.HaRe || c.Id == CardId.HuLi)
                return c.EquipCards.Count == 0 || !Used(c.Id, 0);
            return c.Id == CardId.Nini && c.EquipCards.Count == 0;
        }

        private bool IsOwnMainPhase()
        {
            return Duel.Player == 0 &&
                (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                Duel.MainPhase != null;
        }

        private bool MaxxCEffect()
        {
            return Duel.Player == 1 && !DefaultCheckWhetherCardIsNegated(Card) &&
                !_resolvedThisTurn.Contains(CardId.MaxxC + ":0");
        }

        private bool NibiruEffect()
        {
            if (Duel.Player != 1 || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            List<ClientCard> monsters = Enemy.GetMonsters().Where(c => c.IsFaceup()).ToList();
            bool urgent = monsters.Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints ||
                monsters.Any(c => c.IsFloodgate() || c.IsMonsterDangerous() || c.IsMonsterInvincible());
            bool accept = monsters.Count >= 2 || urgent;
            if (accept)
            {
                Logger.DebugWriteLine("[Mikanko] Nibiru now: bodies=" + monsters.Count +
                    " attack=" + monsters.Sum(c => Math.Max(0, c.Attack)) +
                    " urgent=" + urgent + "; engine already verified the five-summon condition");
            }
            return accept;
        }

        private bool TacticalActivation()
        {
            if (Card == null || Card.Controller != 0)
                return false;

            int effect = EffectIndex(Card.Id, ActivateDescription);
            int equipIntent = 0;
            bool accept = false;
            string reason = null;

            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Id == CardId.Diviner && Card.Location == CardLocation.MonsterZone)
            {
                accept = Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight &&
                    (Bot.HasInDeck(CardId.Ohime) || Bot.HasInDeck(CardId.Kagura)) ||
                    c.Id == CardId.Ntss && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0) ||
                    Bot.HasInHand(CardId.Kagura) && Bot.HasInHand(CardId.Ohime);
                reason = "Diviner mills only for ritual search, removal or a ritual tribute";
            }
            else if (Card.Id == CardId.Diviner || Card.Id == CardId.Garura ||
                (Card.Id == CardId.Ferrijit && Card.Location == CardLocation.Grave) ||
                (Card.Id == CardId.ArcLight && Card.Location == CardLocation.Grave))
            {
                accept = true;
                reason = "resolve a Fairy/Extra Deck value trigger";
            }
            else if (Card.Id == CardId.ArcLight || Card.Id == CardId.LocustKing)
            {
                accept = Duel.LastChainPlayer == 1;
                reason = "negate an opposing legal chain";
            }
            else if (Card.Id == CardId.Ntss && Card.Location == CardLocation.Grave)
            {
                accept = Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
                reason = "destroy an opponent card, not our own board";
            }
            else if (Card.Id == CardId.Nini || (Card.Id == CardId.Spiritwalk && Card.Location != CardLocation.Grave))
            {
                accept = Card.Id == CardId.Spiritwalk && SpiritwalkBurnLethal() ||
                    (Duel.Player == 1 || EstimatedReflectionDamage() < Enemy.LifePoints) &&
                    (Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                        (c.IsFloodgate() || c.IsMonsterDangerous())) ||
                    Duel.Player == 1 && (Enemy.GetMonsterCount() >= 2 ||
                        Duel.LastChainPlayer == 1 && Duel.CurrentChainInfo.Any(x =>
                            x.Targets.Any(c => c.Controller == 0))));
                reason = "reserve control/equip removal for a meaningful public target";
            }
            else if (Card.Id == CardId.Promise || (Card.Id == CardId.Spiritwalk && Card.Location == CardLocation.Grave))
            {
                bool incomingWipe = Duel.LastChainPlayer == 1 && Duel.CurrentChainInfo.Any(x =>
                    x.ActivatePlayer == 1 && (x.ActivateId == 18144506 ||
                    x.ActivateId == 14532163));
                accept = Duel.Player == 1 && (!HasReflector() ||
                    !Bot.HasInMonstersZone(CardId.HuLi) ||
                    Card.Id == CardId.Promise && incomingWipe && !Bot.HasInMonstersZone(CardId.Ohime) ||
                    Duel.CurrentChainInfo.Any(x => x.Targets.Any(c => c.Controller == 0 && c.IsMonster())));
                reason = "replace threatened board or recruit missing protection";
            }
            else if (Card.Id == CardId.Reboot)
            {
                accept = Duel.LastChainPlayer == 1 && (Duel.Player == 0 ||
                    Duel.CurrentChainInfo.Any(x => x.Targets.Any(c => c.Controller == 0)));
                reason = "stop a trap during our combo or protect a targeted board";
            }
            else if (Card.Id == CardId.HaRe)
            {
                accept = true;
                reason = "equip trigger searches an Equip Spell";
            }
            else if (Card.Id == CardId.HuLi)
            {
                accept = true;
                reason = "equip trigger searches Spiritwalk, Promise or Rivalry";
            }
            else if (Card.Id == CardId.Sanaki && Card.Location == CardLocation.MonsterZone &&
                (effect == 1 || (effect < 0 && (AI.SelectingEffectYn || Card.EquipCards.Count > 0))) &&
                !Used(CardId.Sanaki, 1))
            {
                accept = !NibiruSafeStop();
                reason = accept ? "equip trigger recruits a non-Illusion Mikanko" :
                    "hold optional recruit: preserve existing control (summons=" + _ownSummonsThisTurn + ")";
            }
            else if (Card.Id == CardId.Sanaki && Card.Location == CardLocation.Grave &&
                (effect == 2 || effect < 0))
            {
                accept = !Used(CardId.Sanaki, 2) && FreeSpellSlots() > 0 &&
                    Bot.GetMonsters().Any(c => NeedsEquipTrigger(c) &&
                        (FreeSpellSlots() >= 2 || c.EquipCards.Count == 0));
                reason = "Sanaki GY trigger: restore reflection or obtain independent unused equip trigger";
            }
            else if (Card.Id == CardId.Uzuhime && (effect == 0 || effect == 2 || effect < 0))
            {
                bool battle = effect == 2 || (effect < 0 &&
                    (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2));
                accept = battle ? !_attacksBlocked && Duel.Player == 0 && Card.Overlays.Count > 0 &&
                    (Enemy.GetMonsterCount() == 0 && DirectHit(Card) > 0 ||
                     Enemy.GetMonsters().Any(c => c.IsFaceup() && ReflectedDamage(Card, c) > 0))
                    : !Used(CardId.Uzuhime, 0);
                reason = battle ? "detach for profitable direct or reflected follow-up attack" : "Xyz summon equip search";
            }
            else if (Card.Id == CardId.Mayowashidori && Card.Location == CardLocation.SpellZone &&
                Card.IsFaceup() && Card.EquipTarget != null &&
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
            {
                // Damage-step triggers precede the next legal attack offer. Preserve
                // every possible reflection target, including after the last detach.
                bool preserve = Duel.Player == 0 && Enemy.GetMonsters().Any() && HasReflector();
                accept = !preserve && (Enemy.GetSpells().Any() || Enemy.GetMonsters().Any());
                reason = "bounce only outside our live reflection window";
            }
            else if (Card.Id == CardId.Rivalry && Card.Location == CardLocation.Grave)
            {
                accept = Bot.Graveyard.Any(c => c.IsSpell() && c.HasType(CardType.Equip));
                reason = "recover a spent Equip Spell";
            }
            else if (Card.Id == CardId.Ohime && Card.Location == CardLocation.MonsterZone && effect == 1)
            {
                equipIntent = PreferredEquipId(Bot.Graveyard.Where(c => c.IsSpell() && c.HasType(CardType.Equip)));
                accept = equipIntent != 0 &&
                    (Duel.Player == 1 || equipIntent == CardId.DoubleEdgedSword ||
                    equipIntent == CardId.Mayowashidori || equipIntent == CardId.WaterArabesque ||
                    Enemy.GetMonsters().Any(c => c.IsFloodgate() || c.IsMonsterDangerous()));
                reason = "quick-equip from GY: " + equipIntent;
            }
            else if (Card.Id == CardId.Rivalry && Duel.Player == 1 && Card.Location == CardLocation.SpellZone)
            {
                equipIntent = PreferredEquipIdFromDeck();
                accept = HasFaceUpMikanko() && (Enemy.GetMonsters().Any(c => c.IsFaceup()) ||
                    !HasReflector() && Bot.GetMonsters().Any(c => NeedsEquipTrigger(c) && c.EquipCards.Count == 0) ||
                    (equipIntent == CardId.Ring && Bot.GetMonsters().Any(c => c.EquipCards.Count > 0)));
                reason = "opponent-turn equip for control or spell protection";
            }
            else if (Card.Id == CardId.GreatCeremony && Duel.Player == 1 &&
                Card.Location != CardLocation.Grave)
            {
                accept = !HasReflector() || Bot.HasInHand(CardId.Ohime);
                reason = "opponent-turn summon supplies a reflector or enables recovery";
            }
            else if (Card.Id == CardId.Masquerena && Duel.Player == 1)
            {
                accept = SpareLinkBodies().Count >= 2 &&
                    (Enemy.GetMonsters().Any(c => c.IsFloodgate() || c.IsMonsterDangerous()) ||
                    Enemy.GetMonsterCount() >= 2);
                reason = "I:P converts public bodies into a reactive Link";
            }
            else if (Card.Id == CardId.LittleKnight && effect == 1 && Duel.LastChainPlayer == 1)
            {
                accept = Enemy.GetMonsters().Any(c => c.IsFaceup());
                reason = "temporary banish interrupts a live opponent chain";
            }
            else if (Card.Id == CardId.LittleKnight && effect == 0)
            {
                accept = Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any() &&
                    !(Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 &&
                        Enemy.GetMonsterCount() == 0 && DirectDamage() > 0 && !CriticalEnemyBoard());
                reason = "Link summon removal only if not blocking direct lethal";
            }
            else if (Card.Id == CardId.Zeus && effect == 1)
            {
                int enemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount();
                int ownOtherCards = Bot.GetMonsterCount() + Bot.GetSpellCount() - 1;
                accept = enemyCards >= 2 && enemyCards > ownOtherCards;
                reason = "Zeus wipe gains observable card advantage";
            }
            else if (Card.Id == CardId.Zeus && effect == 2)
            {
                accept = true;
                reason = "optional material recovery";
            }
            else if (Card.Id == CardId.KnightmarePhoenix || Card.Id == CardId.KnightmareUnicorn)
            {
                accept = Bot.Hand.Count > 0 && Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any();
                reason = "Link summon removal trigger";
            }
            else if (Card.Id == CardId.Accesscode && effect == 0)
            {
                accept = true;
                reason = "Link summon ATK gain";
            }
            else if (Card.Id == CardId.Hiita)
            {
                accept = true;
                reason = "verified Hiita summon/search trigger";
            }
            else if (Card.Id == CardId.FortuneTune || Card.Id == CardId.DownerdMagician)
            {
                accept = true;
                reason = "optional Xyz value/replacement effect";
            }
            else if (Card.Id == CardId.Almiraj && Duel.LastChainPlayer == 1)
            {
                accept = Duel.CurrentChainInfo.LastOrDefault() != null &&
                    Duel.CurrentChainInfo.Last().Targets.Any(c => c.Controller == 0 && c.IsMonster());
                reason = "protect a monster actually targeted by the current chain";
            }
            else if (Card.Id == CardId.Selene && effect == 1 && Duel.Player == 1)
            {
                accept = true;
                reason = "opponent-turn Spellcaster revive";
            }

            if (!accept)
                return false;

            if (equipIntent != 0)
                _selectedEquipId = equipIntent;
            Accept(Card.Id, ActivateDescription, reason);
            return true;
        }

        private bool EnterBattlePhase()
        {
            if (!OwnBattleWindow()) return false;
            if (NightmarePainActive())
            {
                // The card only forces attacks during Battle, not entry
                // into Battle. Clear the continuous Spell before attacking.
                return false;
            }
            if (HasLiveBattleStopper())
            {
                // Prefer productive legal Main Phase offers while Blazar
                // is live. If there are none, an attack can still force it
                // to banish itself and open a Main Phase 2 window.
                if (BestMainDecision(false) != null) return false;
                if (RawReflectionDamage() > 0)
                {
                    Logger.DebugWriteLine("[Mikanko] Battle bait only: live Cosmic Blazar can skip Battle; replan Main2");
                    return true;
                }
                return false;
            }
            int damage = Enemy.GetMonsterCount() == 0 ? DirectDamage() : EstimatedReflectionDamage();
            if (damage >= Enemy.LifePoints && Enemy.LifePoints > 0)
            {
                // A multi-hit estimate can fail if the repeat attack is lost,
                // the target changes, or a battle effect interrupts it. Prefer
                // a reachable Sword finish over spending every Xyz material.
                if (Enemy.GetMonsterCount() > 0 && ShouldCompleteSwordBridge())
                    return false;
                // Prefer a legal Sword setup if it converts a multi-hit estimate
                // into a single reflected lethal attack. Never require it if
                // the current board already has a single-hit finish.
                if (Enemy.GetMonsterCount() > 0 && FreeSpellSlots() > 0 &&
                    Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()) &&
                    !Bot.GetSpells().Any(c => c.Id == CardId.DoubleEdgedSword && c.IsFaceup()))
                {
                    var reflectors = Bot.GetMonsters().Where(c => IsLiveReflector(c) && c.IsAttack()).ToList();
                    int single = reflectors.SelectMany(a => Enemy.GetMonsters().Where(d => d.IsFaceup())
                        .Select(d => ReflectedDamage(a, d))).DefaultIfEmpty(0).Max();
                    int swordHit = reflectors.SelectMany(a => Enemy.GetMonsters().Where(d => d.IsFaceup() && d.IsAttack())
                        .Select(d => 2 * Math.Max(0, d.Attack + 2000 - a.Attack))).DefaultIfEmpty(0).Max();
                    if (single < Enemy.LifePoints && swordHit >= Enemy.LifePoints &&
                        CurrentMainDecisions().Any(d => d.Type == ExecutorType.Activate && d.Score > 0 &&
                            (d.Card.Id == CardId.DoubleEdgedSword ||
                             d.Card.Id == CardId.Ohime && d.Card.Location == CardLocation.MonsterZone &&
                             PreferredEquipId(Bot.Graveyard.Where(c => c.IsSpell() && c.HasType(CardType.Equip))) == CardId.DoubleEdgedSword)))
                        return false;
                }
                Logger.DebugWriteLine("[Mikanko] enter Battle: projected " +
                    (Enemy.GetMonsterCount() == 0 ? "direct" : "reflected") + " damage=" +
                    damage + " enemyLP=" + Enemy.LifePoints +
                    "; recompute from actual attack offers after every battle");
                return true;
            }
            Decision best = BestMainDecision(false);
            return best == null && (damage > 0 || Bot.GetMonsters().Any(c => c.IsFaceup() &&
                c.IsAttack() && c.Attack > 0));
        }

        private bool EndWithoutPointlessBattle()
        {
            if (!IsOwnMainPhase() || BestMainDecision(true) != null) return false;
            bool end = !Duel.MainPhase.CanBattlePhase || Duel.Phase == DuelPhase.Main2 ||
                _attacksBlocked || NightmarePainActive() ||
                Enemy.GetMonsterCount() == 0 && DirectDamage() == 0;
            if (end)
                Logger.DebugWriteLine("[Mikanko] end audit: no improving offered action; reflector=" + HasReflector() +
                    " normal=" + (!_normalCommitted && !_armoryNormalLock) +
                    " overlay=" + Bot.GetMonsters().Sum(c => c.Overlays.Count) +
                    " live equip removal=" + HasLiveEquipRemoval() +
                    " hand=" + string.Join(",", Bot.Hand.Select(c => c.Name)));
            return end;
        }

        // Bounded pre-battle bridge: Diviner -> Arc Light -> Ohime ->
        // Ceremony -> Sword from GY (or Rivalry's GY recovery). Only defer
        // battle when the first step is a legal offer and a better hit exists.
        private bool ShouldCompleteSwordBridge()
        {
            if (!OwnBattleWindow() || FreeSpellSlots() == 0 || HoldRiskySword() ||
                Bot.GetSpells().Any(c => c.Id == CardId.DoubleEdgedSword && c.IsFaceup()) ||
                !Bot.Graveyard.Any(c => c.Id == CardId.DoubleEdgedSword)) return false;
            var reflectors = Bot.GetMonsters().Where(c => IsLiveReflector(c) && c.IsAttack()).ToList();
            var targets = Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack()).ToList();
            int single = reflectors.SelectMany(a => targets.Select(d => ReflectedDamage(a, d)))
                .DefaultIfEmpty(0).Max();
            int swordHit = reflectors.SelectMany(a => targets.Select(d =>
                2 * Math.Max(0, d.Attack + 2000 - a.Attack))).DefaultIfEmpty(0).Max();
            if (single >= Enemy.LifePoints || swordHit < Enemy.LifePoints) return false;
            bool ohimeLive = Bot.GetMonsters().Any(c => c.Id == CardId.Ohime &&
                c.IsFaceup() && !c.IsDisabled() && !Used(CardId.Ohime, 1));
            bool ceremonyLive = !_allSummonsLocked &&
                Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) &&
                !Used(CardId.GreatCeremony, 0);
            foreach (Decision d in CurrentMainDecisions().Where(d => d.Score > 0))
            {
                bool recovery = d.Type == ExecutorType.Activate &&
                    (d.Card.Id == CardId.Rivalry && d.Card.Location == CardLocation.Grave ||
                     d.Card.Id == CardId.Ohime && d.Card.Location == CardLocation.MonsterZone && ohimeLive ||
                     d.Card.Id == CardId.GreatCeremony && d.Card.Location != CardLocation.Grave &&
                        ceremonyLive && Bot.HasInHand(CardId.Ohime));
                bool diviner = d.Type == ExecutorType.Summon && d.Card.Id == CardId.Diviner &&
                    ceremonyLive && !Bot.HasInHand(CardId.Ohime) &&
                    Bot.HasInDeck(CardId.Ohime) && Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight);
                if (recovery || diviner)
                {
                    Logger.DebugWriteLine("[Mikanko] defer Battle: live Sword bridge via " + d.Card.Id +
                        ", projected single hit=" + swordHit);
                    return true;
                }
            }
            return false;
        }

        private bool PlannedMainAction()
        {
            if (!IsOwnMainPhase() || AI.SelectingEffectYn || Duel.CurrentChainInfo.Count > 0)
                return false;
            ValidateDeckListOnce();
            Decision best = BestMainDecision(true);
            if (best == null || best.Type != Type || !ReferenceEquals(best.Card, Card) ||
                (Type == ExecutorType.Activate && best.Description != ActivateDescription))
                return false;

            PreparePromptIntent(best);
            if (best.Type == ExecutorType.Summon) _normalCommitted = true;
            if (best.Type == ExecutorType.SpSummon && best.Card.Id == CardId.TyPhon)
                _tyPhonSummonPending = true;
            Accept(best.Card.Id, best.Description, best.Reason);
            Logger.DebugWriteLine("[Mikanko] choose " + best);
            return true;
        }

        private Decision BestMainDecision(bool logCoverage)
        {
            List<Decision> decisions = CurrentMainDecisions();
            if (logCoverage)
                LogCoverage(decisions);
            return decisions.Where(d => d.Score > 0)
                .OrderByDescending(d => d.Score)
                .ThenBy(d => TypeTieBreak(d.Type))
                .FirstOrDefault();
        }

        private List<Decision> CurrentMainDecisions()
        {
            List<Decision> result = new List<Decision>();
            MainPhase main = Duel.MainPhase;
            if (main == null)
                return result;

            for (int i = 0; i < main.ActivableCards.Count; i++)
            {
                string reason;
                int score = ScoreActivation(main.ActivableCards[i], main.ActivableDescs[i], out reason);
                result.Add(new Decision { Type = ExecutorType.Activate, Card = main.ActivableCards[i],
                    Description = main.ActivableDescs[i], Score = score, Reason = reason });
            }
            foreach (ClientCard card in main.SpecialSummonableCards)
            {
                string reason;
                result.Add(new Decision { Type = ExecutorType.SpSummon, Card = card, Description = -1,
                    Score = ScoreSpecialSummon(card, out reason), Reason = reason });
            }
            foreach (ClientCard card in main.SummonableCards)
            {
                string reason;
                result.Add(new Decision { Type = ExecutorType.Summon, Card = card, Description = -1,
                    Score = ScoreNormalSummon(card, out reason), Reason = reason });
            }
            foreach (ClientCard card in main.SpellSetableCards)
            {
                string reason;
                result.Add(new Decision { Type = ExecutorType.SpellSet, Card = card, Description = -1,
                    Score = ScoreSet(card, out reason), Reason = reason });
            }
            return result;
        }

        private static int TypeTieBreak(ExecutorType type)
        {
            if (type == ExecutorType.Activate) return 0;
            if (type == ExecutorType.SpSummon) return 1;
            if (type == ExecutorType.Summon) return 2;
            return 3;
        }

        private int ScoreActivation(ClientCard card, int description, out string reason)
        {
            reason = "intentionally rejected: unsupported or no positive public consequence";
            if (card == null || card.Controller != 0 || DefaultCheckWhetherCardIsNegated(card))
                return 0;

            int effect = EffectIndex(card.Id, description);
            int enemyMonsters = Enemy.GetMonsterCount();
            int enemySpells = Enemy.GetSpellCount();
            int enemyCards = enemyMonsters + enemySpells;
            bool reflector = HasReflector();
            if (_allSummonsLocked && (card.Id == CardId.FireDance ||
                card.Id == CardId.Kagura || card.Id == CardId.Promise ||
                card.Id == CardId.GreatCeremony && card.Location != CardLocation.Grave ||
                card.Id == CardId.NobleTwins && card.Location == CardLocation.Grave ||
                card.Id == CardId.Spiritwalk && card.Location == CardLocation.Grave ||
                card.Id == CardId.Mayowashidori && card.Location == CardLocation.Grave))
            {
                reason = "reject: TY-PHON summon lock";
                return 0;
            }
            bool drawTax = _opponentMaxxCResolved && Duel.Turn == 1 && reflector &&
                Bot.HasInMonstersZone(CardId.HuLi);

            switch (card.Id)
            {
                case CardId.Nadir:
                    if (NadirCanClearCyberSlash() && !Used(CardId.Nadir, 0) && !HasSwordSingleHitOffer() &&
                        (Bot.GetMonsters().Any(c => !c.HasSetcode(MikankoSetcode)) ||
                         Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) ||
                         Bot.HasInHand(CardId.Ohime) && Bot.HasInHandOrInSpellZone(CardId.GreatCeremony)))
                    {
                        reason = "Nadir sends N'tss to clear Cyber Slash before exposing the Equip route";
                        return 12500;
                    }
                    if (CanNadirRemoveNightmarePain())
                    {
                        reason = "Nadir sends Ntss to clear mandatory attack restriction before committing Battle";
                        return 12500;
                    }
                    if (HoldEstablishedBoard() || NibiruSafeStop() || HasSwordSingleHitOffer())
                    {
                        reason = "hold Nadir: established control or immediate Sword finish";
                        return 0;
                    }
                    string nadirStep = !_extraDeckLocked ? ReachableEngineStep() : null;
                    if (nadirStep != null)
                    {
                        reason = "defer Extra Deck lock: " + nadirStep;
                        return 0;
                    }
                    reason = "Nadir after Xyz, or rescue a failed starter through the Dogmatika engine";
                    return Bot.HasInHand(CardId.Maximus) || Bot.HasInMonstersZone(CardId.Maximus) ? 0 :
                        Bot.ExtraDeck.Any(c => c.Id == CardId.Garura || c.Id == CardId.Ntss ||
                            c.Id == CardId.Ferrijit) ? 2400 : 0;
                case CardId.Maximus:
                    reason = "late Dogmatika extension; avoid feeding opposing GY without a payoff";
                    if (card.Location == CardLocation.Hand && (effect == 0 || effect < 0))
                    {
                        if (drawTax || _allSummonsLocked || HoldEstablishedBoard() || NibiruSafeStop() || HasSwordSingleHitOffer())
                        {
                            reason = "hold Maximus: avoid unnecessary exposed body";
                            return 0;
                        }
                        bool millPayoff = !Used(CardId.Maximus, 1) &&
                            ((!reflector && !Bot.HasInHand(CardId.Ohime) &&
                                Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight)) ||
                             CriticalEnemyBoard() && Bot.ExtraDeck.Any(c => c.Id == CardId.Ntss));
                        bool ritualPayoff = !reflector && Bot.HasInHand(CardId.Ohime) &&
                            Bot.HasInHand(CardId.Kagura);
                        reason = millPayoff ? "Maximus enables useful Extra Deck mill" :
                            ritualPayoff ? "Maximus supplies ritual tribute" :
                            "Maximus only for a useful wall or direct finish";
                        return millPayoff || ritualPayoff || MaximusWallUseful() ? 2200 : 0;
                    }
                    if (HoldEstablishedBoard() || HasSwordSingleHitOffer()) return 0;
                    string maximusStep = !_extraDeckLocked ? ReachableEngineStep() : null;
                    if (maximusStep != null)
                    {
                        reason = "defer Maximus Extra Deck lock: " + maximusStep;
                        return 0;
                    }
                    return card.Location == CardLocation.MonsterZone && effect == 1 && !drawTax &&
                        ((!reflector && !Bot.HasInHand(CardId.Ohime) && Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight)) ||
                        (enemyCards > 0 && Bot.ExtraDeck.Any(c => c.Id == CardId.Ntss))) ? 2100 : 0;
                case CardId.Ring:
                    reason = "keep automatic spell-effect negate on an equipped body";
                    if (card.Location == CardLocation.SpellZone && card.IsFaceup())
                    {
                        // The separate ignition destroys Ring, heals 500
                        // and grants its host protection against targeting.
                        // Only trade the spell negate when a jammed backrow
                        // prevents a real removal/recovery action.
                        if (effect == 1 && NightmarePainActive() && FreeSpellSlots() == 0 &&
                            card.EquipTarget != null && IsLiveReflector(card.EquipTarget) &&
                            card.EquipTarget.EquipCards.Count >= 2 &&
                            (Bot.HasInHand(CardId.Nadir) && CanNadirRemoveNightmarePain() ||
                             Bot.HasInHand(CardId.FeatherDuster) || Bot.HasInHand(CardId.LightningStorm) &&
                                !Bot.GetMonsters().Any(c => c.IsFaceup())))
                        {
                            reason = "Ring ignition frees jammed spell zone for live removal/recovery";
                            return 11300;
                        }
                        return 0;
                    }
                    if (!CanSpendOptionalEquipSlot(card.Location == CardLocation.Hand ? 1 : 0))
                    {
                        reason = "hold Ring: reserve room to set and resolve Spiritwalk/Rivalry";
                        return 0;
                    }
                    if (!HasReflector() && Bot.HasInMonstersZone(CardId.Sanaki) &&
                        !Bot.HasInMonstersZone(CardId.Uzuhime) &&
                        Bot.GetMonsters().Any(c => c.Id == CardId.HaRe && c.IsFaceup()) &&
                        !_extraDeckLocked && Bot.ExtraDeck.Any(c => c.Id == CardId.Uzuhime))
                    {
                        reason = "hold Ring: avoid locking the Sanaki recovery Xyz materials";
                        return 0;
                    }
                    return 9900;
                case CardId.Kagura:
                    if (HoldEstablishedBoard() || NibiruSafeStop()) return 0;
                    reason = "ritual summon only when it supplies removal or an otherwise missing body";
                    return !Bot.HasInMonstersZone(CardId.Ohime) &&
                        (Bot.Hand.Any(c => c.Id == CardId.Maximus) ||
                         !HasReflector() || CriticalEnemyBoard() &&
                         Bot.Hand.Where(c => c.IsMonster() && c.Id != CardId.Ohime)
                            .Sum(c => Math.Max(0, c.Level)) >= 6) ? 6900 : 0;
                case CardId.Spiritwalk:
                    reason = "equip-remove a meaningful enemy or recover a missing body from GY";
                    if (card.Location == CardLocation.Grave)
                        return !drawTax && !NibiruSafeStop() && (!HasReflector() || !Bot.HasInMonstersZone(CardId.HuLi) ||
                            Bot.HasInHand(CardId.Sanaki) && FreeSpellSlots() > 1) ? 7400 : 0;
                    return enemyMonsters > 0 && HasReflector() &&
                        (SpiritwalkBurnLethal() || EstimatedReflectionDamage() < Enemy.LifePoints &&
                        (enemyMonsters > 1 || CriticalEnemyBoard())) ? 9700 : 0;
                case CardId.Promise:
                    reason = "recruit a missing Mikanko from a legal trap offer";
                    return !NibiruSafeStop() && (!HasReflector() || !Bot.HasInMonstersZone(CardId.HuLi)) ? 8300 : 0;
                case CardId.BreakSword:
                    reason = "trade expendable own card for opposing threat";
                    return effect == 0 && enemyCards > 0 ? 8900 : 0;
                case CardId.FeatherDuster:
                    reason = "remove observable opponent backrow before committing a face-up card";
                    return enemySpells == 0 ? 0 : 11800 + enemySpells * 300;
                case CardId.LightningStorm:
                    reason = "choose the larger observable monster/backrow clear";
                    return enemyCards == 0 ? 0 : 11600 + Math.Max(enemySpells,
                        Enemy.GetMonsters().Count(c => c.IsAttack())) * 250;
                case CardId.PotOfSloth:
                    reason = "net one card while bottoming the lowest-value drawn resources";
                    return enemyCards == 0 ? 0 : 10500 + Math.Min(enemyCards, 6) * 80;
                case CardId.TripleTacticsThrust:
                    reason = "opponent monster effect unlocked a board-breaker or engine spell";
                    return 11100;
                case CardId.TripleTacticsTalent:
                    reason = "opponent monster effect unlocked draw/control for the OTK";
                    return 10900;
                case CardId.PreparationOfRites:
                    reason = "search Ohime without consuming the Normal Summon";
                    return Bot.HasInHand(CardId.Ohime) ? 5200 : 9800;
                case CardId.HiddenArmory:
                    return ScoreArmory(out reason);
                case CardId.Ohime:
                    if (card.Location == CardLocation.Hand && (effect == 0 || effect < 0))
                    {
                        reason = "hold Ohime: the search/discard pair does not improve development";
                        if (HoldEstablishedBoard() &&
                            (Bot.HasInHand(CardId.DoubleEdgedSword) ||
                             Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) ||
                             Bot.Graveyard.Any(c => c.Id == CardId.NobleTwins) &&
                             Bot.GetMonsters().Any(c => c.Overlays.Count > 0)))
                        {
                            reason = "hold Ohime search: established board and banked follow-up";
                            return 0;
                        }
                        if (Used(CardId.Ohime, 0) || Bot.Hand.Count == 1 && ProtectedControl()) return 0;
                        ContinuationResult ohimeLine = ProjectOhimeOffer();
                        if (ohimeLine != null && ohimeLine.End.Steps.Contains(" -> "))
                        {
                            reason = ohimeLine.ToString();
                            return 10100;
                        }
                        // Preserve the reviewed Diviner and ritual routes outside the small model.
                        if (Bot.HasInMonstersZone(CardId.Diviner) || Bot.HasInHand(CardId.Kagura))
                        {
                            reason = "search for the Diviner or Kagura ritual bridge";
                            return 10100;
                        }
                        return 0;
                    }
                    if (card.Location == CardLocation.MonsterZone && effect == 1)
                    {
                        int equip = PreferredEquipId(Bot.Graveyard.Where(c => c.IsSpell() && c.HasType(CardType.Equip)));
                        reason = "equip from GY to convert a real public target into pressure";
                        return equip == 0 ? 0 : (equip == CardId.DoubleEdgedSword ? 11200 : 8200);
                    }
                    return 0;
                case CardId.NobleTwins:
                    if (card.Location == CardLocation.Grave && (effect == 1 || effect < 0))
                    {
                        reason = "banish and detach an offered material to summon Ohime";
                        if (HoldEstablishedBoard() || NibiruSafeStop()) return 0;
                        return !Bot.HasInMonstersZone(CardId.Ohime) &&
                            (Bot.HasInHand(CardId.Ohime) || Bot.HasInDeck(CardId.Ohime)) &&
                            !Used(CardId.NobleTwins, 0) && !Used(CardId.NobleTwins, 1) &&
                            Bot.GetMonsters().Count(c => c != null) < 5 &&
                            (FreeSpellSlots() > 0 || !HasReflector()) &&
                            (Duel.Phase != DuelPhase.Main1 || EstimatedReflectionDamage() < Enemy.LifePoints) ? 9600 : 0;
                    }
                    if (card.Location == CardLocation.Grave) return 0;
                    reason = "send a Mikanko card and set follow-up; accept the verified Extra Deck lock";
                    if (HoldEstablishedBoard()) return 0;
                    if (DefaultCheckWhetherBotWillBeBanished())
                    {
                        reason = "hold Noble: the mill would be banished and the Set would fail";
                        return 0;
                    }
                    if (HasLiveEquipRemoval() && !HasReflector())
                    {
                        ContinuationResult nobleLine = ProjectNobleOffer();
                        if (nobleLine != null)
                        {
                            reason = nobleLine.ToString();
                            // A line that needs a search first should compare as a whole.
                            ContinuationResult searchLine = Bot.HasInHand(CardId.Ohime) && !Used(CardId.Ohime, 0)
                                ? ProjectOhimeOffer() : null;
                            return searchLine != null && searchLine.Value > nobleLine.Value ? 9900 : 11900;
                        }
                    }
                    if (ProtectedControl() && Bot.HasInMonstersZone(CardId.Uzuhime) &&
                        Bot.HasInHandOrInSpellZone(CardId.Spiritwalk) &&
                        Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                        !CriticalEnemyBoard()) return 0;
                    return FreeSpellSlots() >= 2 ?
                        (Bot.HasInMonstersZone(CardId.Diviner) ? 11000 :
                        CanStartNobleAlone() ? 11900 : 8800) : 0;
                case CardId.GreatCeremony:
                    reason = card.Location == CardLocation.Grave ?
                        "send an Equip Spell for Ohime/Mayowashidori recovery" :
                        "Special Summon Ohime or a missing Mikanko body";
                    if (card.Location == CardLocation.Grave && CeremonySanakiMillReady() &&
                        !HoldEstablishedBoard() && !NibiruSafeStop())
                    {
                        reason = "Ceremony Sanaki bridge: mill second Sanaki to equip and recruit";
                        return 12350;
                    }
                    if (card.Location == CardLocation.Grave)
                        return HoldEstablishedBoard() ? 0 : Bot.HasInDeck(CardId.Mayowashidori) &&
                            Bot.Graveyard.Any(c => c.Id == CardId.HuLi || c.Id == CardId.HaRe ||
                                c.Id == CardId.Sanaki || c.Id == CardId.Uzuhime) ? 7900 :
                            Bot.HasInMonstersZone(CardId.Ohime) ? 7200 : 0;
                    if (drawTax || _allSummonsLocked || HoldEstablishedBoard() || NibiruSafeStop()) return 0;
                    if (Bot.HasInHand(CardId.Ohime) && !Bot.HasInMonstersZone(CardId.Ohime))
                        return _extraDeckLocked ? 12400 : 9700;
                    if (CeremonySanakiStartAvailable() && !Bot.HasInMonstersZone(CardId.Sanaki))
                    {
                        reason = "Ceremony Sanaki bridge: summon first Sanaki, mill second, recruit from Deck";
                        return 11200;
                    }
                    if (!HasFaceUpMikanko() && Bot.Hand.Any(c => c.IsMonster() && c.HasSetcode(MikankoSetcode)) &&
                        (RondoBridgeAvailable() || RivalryBridgeAvailable() || HasUsableOwnEquip()))
                    {
                        reason = "Ceremony provides a missing Mikanko anchor when Normal Summon is unavailable";
                        return 8800;
                    }
                    return 0;
                case CardId.WaterArabesque:
                    if (_allSummonsLocked)
                    {
                        // Water's continuous destruction protection can still
                        // matter even though its summon effect is unavailable.
                        reason = "TY-PHON lock: equip only for live destruction protection";
                        return !(card.Location == CardLocation.SpellZone && card.IsFaceup()) &&
                            Bot.GetMonsters().Any(c => c.Id == CardId.TyPhon &&
                                c.IsFaceup() && c.EquipCards.Count == 0) && FreeSpellSlots() > 0 ? 5500 : 0;
                    }
                    if (HoldEstablishedBoard())
                    {
                        reason = "retain Water: control board already established";
                        return 0;
                    }
                    if (HasLiveCyberSlash())
                    {
                        bool equippedWater = card.Location == CardLocation.SpellZone && card.IsFaceup();
                        if (equippedWater ? CyberSlashCanBounceWaterHost(card.EquipTarget) :
                            !Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters()).Any(c =>
                                !c.IsShouldNotBeSpellTrapTarget() && !CyberSlashCanBounceWaterHost(c)))
                        {
                            reason = "hold Water: Cyber Slash can bounce every usable Equip host";
                            return 0;
                        }
                    }
                    if (card.Location == CardLocation.SpellZone && card.IsFaceup())
                    {
                        reason = "summon a different Mikanko and bounce the equipped public threat";
                        ClientCard target = card.EquipTarget;
                        if (target == null || _waterIgnitionAttempted || NibiruSafeStop()) return 0;
                        if (target.Controller == 1 && IsLiveBattleStopper(target))
                        {
                            reason = "force the public Battle Phase stopper to leave or respond";
                            return 12800;
                        }
                        if (target.Controller == 1)
                            return EstimatedReflectionDamage() >= Enemy.LifePoints ? 0 :
                                (Enemy.GetMonsterCount() == 1 && HasReflector() &&
                                    ReflectedDamage(Bot.GetMonsters().First(IsLiveReflector), target) > 0 &&
                                    !target.IsFloodgate() && !target.IsMonsterDangerous() ? 0 : 10700);
                        if (NobleOpening() && target.Id == CardId.HaRe &&
                            !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) &&
                            Bot.HasInDeck(CardId.Sanaki)) return 12300;
                        if (target.Id == CardId.Diviner || !IsLiveReflector(target) &&
                            target.Id != CardId.Sanaki && !IsProtectedBody(target)) return 10200;
                        if (target.Id == CardId.Sanaki)
                            return !Used(CardId.Sanaki, 1) && !target.IsDisabled() ? 0 :
                                (!HasReflector() || target.IsDisabled()) &&
                                (Bot.HasInDeck(CardId.HuLi) || Bot.HasInDeck(CardId.HaRe)) ? 10100 : 0;
                        // A newly equipped starter is not an established control board.
                        if ((!ProtectedControl() || Bot.GetMonsterCount() == 1 && target.Id == CardId.HuLi) &&
                            !Bot.HasInMonstersZone(CardId.Uzuhime) &&
                            !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) &&
                            Bot.HasInDeck(CardId.Sanaki) &&
                            (target.Id == CardId.Nini || target.Id == CardId.HaRe || target.Id == CardId.HuLi) &&
                            !target.EquipCards.Any(e => e.Id == CardId.Ring) &&
                            (target.Id != CardId.HuLi || Bot.HasInDeck(CardId.HaRe) &&
                                (Bot.HasInDeck(CardId.FireDance) || Bot.HasInHand(CardId.FireDance))))
                            return 10200;
                        return IsProtectedBody(target) ? 0 : 7000;
                    }
                    reason = enemyMonsters > 0 ?
                        "equip a strategic target before Arabesque summons and bounces it" :
                        "equip an own body to start the Mikanko route";
                    if (HasLiveEquipRemoval() && !HasReflector() && !HasBankedInteraction() &&
                        !Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) &&
                        !Bot.GetMonsters().Any(c => c.IsFaceup() && c.Id == CardId.Sanaki && c.EquipCards.Count > 0))
                    {
                        reason = "hold Water: live DPE can destroy it on activation and leave no fallback board";
                        return 0;
                    }
                    if (HasLiveBattleStopper() && !_waterIgnitionAttempted &&
                        Bot.MonsterZone.Take(5).Any(c => c == null) &&
                        (Bot.HasInDeck(CardId.Sanaki) || Bot.HasInDeck(CardId.HaRe) ||
                         Bot.HasInDeck(CardId.HuLi) || Bot.HasInDeck(CardId.Nini)) &&
                        CanSpendOptionalEquipSlot(card.Location == CardLocation.Hand ? 1 : 0))
                    {
                        reason = "Water forces a public Battle Phase stopper to respond before Battle";
                        return 11800;
                    }
                    if (WaterSwordRouteAvailable() && Bot.GetMonsters().Any(c => c.IsFaceup() &&
                        !c.IsDisabled() && c.Id != CardId.HuLi && c.Id != CardId.Ohime &&
                        c.Id != CardId.Uzuhime && !c.EquipCards.Any(e => e.Id == CardId.Ring)))
                    {
                        reason = "Water to Sanaki/Ha-Re with Sword lethal candidate; retain enemy target";
                        return 12400;
                    }
                    if (NobleOpening() && Bot.GetMonsters().Any(c =>
                        c.Id == CardId.HaRe && !Bot.HasInMonstersZone(CardId.Sanaki) ||
                        c.Id == CardId.HuLi && c.EquipCards.Count == 0)) return 12300;
                    if (!ProtectedControl() && !Bot.HasInMonstersZone(CardId.Uzuhime) &&
                        !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) &&
                        Bot.HasInDeck(CardId.Sanaki) &&
                        Bot.GetMonsters().Any(c => c.Id == CardId.HaRe && c.EquipCards.Count > 0 &&
                            !c.EquipCards.Any(e => e.Id == CardId.Ring))) return 11700;
                    if (card.Location == CardLocation.Hand && FreeSpellSlots() <= 1 &&
                        ProtectedControl()) return 0;
                    if (ProtectedControl() && Bot.GetSpells().Any(c => c.Id == CardId.WaterArabesque &&
                        c.IsFaceup()) && !Bot.GetMonsters().Any(c => c.Id == CardId.HaRe &&
                        c.EquipCards.Count == 0 && !Used(CardId.HaRe, 0))) return 0;
                    if (Bot.GetMonsters().Any(c => c.Id == CardId.HaRe && c.EquipCards.Count == 0) &&
                        !Used(CardId.HaRe, 0)) return 11600;
                    if (Bot.GetMonsters().Any(c => c.Id == CardId.Diviner || c.Id == CardId.Sanaki &&
                        c.EquipCards.Count == 0 || c.Id == CardId.HuLi && c.EquipCards.Count == 0 ||
                        c.Id == CardId.Nini && c.EquipCards.Count == 0)) return 9200;
                    if (!HasReflector() || enemyMonsters > 0 && EstimatedReflectionDamage() < Enemy.LifePoints) return 8500;
                    return 0;
                case CardId.FireDance:
                    reason = "revive/summon a Mikanko and optionally create a disabled battle target";
                    if (HoldEstablishedBoard() || NibiruSafeStop()) return 0;
                    // An equipped Hu-Li is not a reason to stop if Fire Dance
                    // supplies the second material for an empty-board Sword OTK.
                    if (!drawTax && !_extraDeckLocked && OwnBattleWindow() &&
                        Enemy.GetMonsterCount() == 0 && FreeSpellSlots() >= 1 &&
                        !Bot.HasInMonstersZone(CardId.Uzuhime) &&
                        Bot.ExtraDeck.Any(c => c.Id == CardId.Uzuhime) &&
                        (Bot.HasInHand(CardId.DoubleEdgedSword) ||
                         Bot.HasInDeck(CardId.DoubleEdgedSword) ||
                         Bot.Graveyard.Any(c => c.Id == CardId.DoubleEdgedSword)) &&
                        Bot.GetMonsters().Any(c => c.IsFaceup() && c.Level == 3 &&
                            c.HasSetcode(MikankoSetcode) && c.Id != CardId.HuLi &&
                            !(c.Id == CardId.Nini && c.EquipCards.Count > 0) &&
                            !c.EquipCards.Any(e => e.Id == CardId.Ring)) &&
                        Bot.Hand.Concat(Bot.Graveyard).Any(c =>
                            c.Id == CardId.HaRe || c.Id == CardId.Sanaki || c.Id == CardId.Nini))
                    {
                        reason = "Fire Dance supplies missing Uzuhime material for direct Sword lethal";
                        return 11500;
                    }
                    return !drawTax && OwnMikankoInHandOrGrave() &&
                        (!HasReflector() || !Bot.HasInMonstersZone(CardId.HuLi) ||
                        (OwnBattleWindow() && enemyMonsters == 0 &&
                        Enemy.Graveyard.Any(c => c.IsMonster() && c.Attack > 0) &&
                        FreeSpellSlots() >= 2) ||
                        OwnBattleWindow() &&
                        EstimatedReflectionDamage() < Enemy.LifePoints && enemyMonsters > 0) ?
                        (NobleOpening() && Bot.GetMonsterCount() == 0 ? 12500 :
                         Bot.HasInMonstersZone(CardId.Uzuhime) && !Bot.HasInMonstersZone(CardId.HuLi) ? 11400 : 8200) : 0;
                case CardId.Mayowashidori:
                    reason = card.Location == CardLocation.Grave ?
                        "revive a Mikanko and re-equip from GY" : "protect a reflector and enable post-battle bounce";
                    return card.Location == CardLocation.Grave ? (drawTax || HoldEstablishedBoard() || NibiruSafeStop() || FreeSpellSlots() == 0 ||
                        ProtectedControl() && (enemyMonsters == 0 ||
                            EstimatedReflectionDamage() >= Enemy.LifePoints) ? 0 : 8000) :
                        (FreeSpellSlots() > (NeedsInteractionSpace() ? 2 : 1) &&
                        Bot.GetMonsters().Any(c => c.HasSetcode(MikankoSetcode) && NeedsEquipTrigger(c) &&
                            c.EquipCards.Count == 0) ? 6500 : 0);
                case CardId.ReflectionRondo:
                    reason = "Rondo: seize a meaningful safe target without consuming interaction space";
                    if (card.Location == CardLocation.SpellZone && card.IsFaceup()) return 0;
                    if (!RondoBridgeAvailable())
                    {
                        reason = "hold Rondo: preserve Sword target, control slots or existing battle plan";
                        return 0;
                    }
                    return HasFaceUpMikanko() ? (reflector ? 8400 : 10600) : 0;
                case CardId.DoubleEdgedSword:
                    if (HasLiveEquipRemoval() && HasReflector())
                    {
                        reason = "hold Sword: live DPE can destroy it or remove the attack target";
                        return 0;
                    }
                    if (NightmarePainActive() && HasReflector())
                    {
                        reason = "hold Sword: Nightmare Pain forces Yubel targets and reflects battle damage";
                        return 0;
                    }
                    if (OwnBattleWindow() && BestDirectSwordGain() > 0)
                    {
                        bool lethalDirect = DirectDamage() + BestDirectSwordGain() >= Enemy.LifePoints;
                        reason = lethalDirect ? "Sword on own Mikanko: direct lethal" :
                            "Sword on own Mikanko: meaningful direct pressure";
                        return lethalDirect ? 14000 : 10400;
                    }
                    if (reflector && Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()) &&
                        OwnBattleWindow())
                    {
                        if (HoldRiskySword())
                        {
                            reason = "hold Sword: public escape effect can remove all attack targets; bank interaction";
                            return 0;
                        }
                        if (HasStableSwordTarget())
                        {
                            reason = "double reflected damage on a stable target before volatile ones";
                            return Enemy.GetMonsters().Any(c => SwordEscapeRisk(c) == 0 &&
                                SwordEnemyHit(c) >= Enemy.LifePoints) ? 14000 : 12000;
                        }
                        reason = "Sword fallback: no stable target; accept risk only without a safe alternative";
                        return 6900;
                    }
                    reason = "brick recovery: enable an unequipped Mikanko's effect with Sword";
                    return SwordCanStartOwnBody() &&
                        !Bot.Hand.Any(c => c.Id == CardId.WaterArabesque || c.Id == CardId.Mayowashidori) ? 9400 : 0;
                case CardId.Rivalry:
                    reason = card.Location == CardLocation.Grave ?
                        "recover an Equip Spell sent to GY" : "equip the best legal card directly from the Deck";
                    return card.Location == CardLocation.Grave ? 5800 :
                        (OwnBattleWindow() && !HoldRiskySword() && reflector && Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()) &&
                         Bot.HasInDeck(CardId.DoubleEdgedSword) &&
                         !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) ? 11900 :
                         OwnBattleWindow() && BestDirectSwordGain() > 0 &&
                         Bot.HasInDeck(CardId.DoubleEdgedSword) &&
                         !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) ? 11900 :
                         reflector && enemyMonsters > 0 ? 9000 : 6500);
                case CardId.Sanaki:
                    if (effect == 0)
                    {
                        reason = "return a reusable Mikanko card to hand without ending the route";
                        if (FreeSpellSlots() <= 1 && Bot.GetSpells().Any(IsRecyclableEquip))
                        {
                            reason = "free spell zone for live interaction or next-turn engine";
                            return 12100;
                        }
                        return Bot.GetSpells().Any(c => c.Id == CardId.WaterArabesque && c.IsFaceup() &&
                            c.EquipTarget != null && c.EquipTarget.Id == CardId.Sanaki) &&
                            Bot.GetMonsters().Any(c => (c.Id == CardId.HaRe || c.Id == CardId.HuLi) &&
                                c.EquipCards.Count == 0 && !Used(c.Id, 0)) ? 11900 : 0;
                    }
                    return 0;
                case CardId.HaRe:
                case CardId.HuLi:
                    reason = "mandatory-value equip trigger";
                    return 7600;
                case CardId.Uzuhime:
                    reason = effect == 0 ? "search an Equip Spell on Xyz Summon" :
                        "detach to continue attacking";
                    return 9200;
                case CardId.Zeus:
                    if (effect == 1)
                    {
                        reason = "send the larger observable opponent board to GY";
                        return enemyCards >= 2 && enemyCards > Bot.GetMonsterCount() + Bot.GetSpellCount() - 1 ? 10600 : 0;
                    }
                    reason = "attach a replacement material";
                    return 4200;
                case CardId.TyPhon:
                    reason = "detach to bounce the highest-value visible monster";
                    return enemyMonsters > 0 ? 9300 : 0;
                case CardId.KnightmarePhoenix:
                    reason = "discard the lowest-value card to destroy backrow";
                    return enemySpells > 0 && Bot.Hand.Count > 0 ? 8100 : 0;
                case CardId.KnightmareUnicorn:
                    reason = "discard the lowest-value card to shuffle a public threat";
                    return enemyCards > 0 && Bot.Hand.Count > 0 ? 8500 : 0;
                case CardId.Accesscode:
                    reason = effect == 0 ? "take verified Link-material ATK gain" : "banish a Link to destroy a public threat";
                    return effect == 0 ? 7800 : (enemyCards > 0 ? 9000 : 0);
                case CardId.LittleKnight:
                    reason = "banish a strategic public threat";
                    return enemyCards > 0 ? 8700 : 0;
                case CardId.Hiita:
                    reason = "revive an observed FIRE monster or take the destruction search";
                    return 6000;
                case CardId.Masquerena:
                    reason = "save I:P for the opponent Main Phase";
                    return Duel.Player == 1 ? 7800 : 0;
                case CardId.Selene:
                    reason = "revive a Spellcaster into a linked zone";
                    return Bot.Graveyard.Any(c => c.HasRace(CardRace.SpellCaster)) ? 5900 : 0;
                case CardId.FortuneTune:
                    reason = "take verified Xyz recovery/LP value";
                    return 2600;
                case CardId.DownerdMagician:
                    reason = "verified post-battle material effect";
                    return 1800;
                case CardId.Almiraj:
                    reason = "hold destruction protection for an observed target";
                    return 0;
            }
            return 0;
        }

        // Goal hierarchy: reflected lethal > protected archetype board > safe direct damage.
        // Reject destructive conversions before comparing the remaining action scores.
        private int FreeSpellSlots()
        {
            return Bot.SpellZone.Take(5).Count(c => c == null);
        }

        private bool IsRecyclableEquip(ClientCard c)
        {
            if (c == null || c.Location != CardLocation.SpellZone || !c.IsFaceup()) return false;
            ClientCard target = c.EquipTarget;
            if (c.Id == CardId.Sanaki)
                return target != null && target.EquipCards.Count >= 2;
            if (c.Id != CardId.WaterArabesque || target == null) return false;
            return target.EquipCards.Count >= 2 ||
                (target.Id == CardId.Ohime || target.Id == CardId.Uzuhime) &&
                Bot.GetSpells().Any(e => e != c && e.Id == CardId.WaterArabesque && e.IsFaceup());
        }

        private bool Used(int id, int effect)
        {
            return _acceptedThisTurn.Contains(id + ":" + effect) ||
                _acceptedThisTurn.Contains(id + ":-1");
        }

        private bool IsProtectedBody(ClientCard c)
        {
            return c != null && (c.Id == CardId.HuLi || c.Id == CardId.Ohime ||
                c.Id == CardId.Uzuhime || c.Id == CardId.LittleKnight || c.Id == CardId.Zeus ||
                c.Id == CardId.Nini && c.EquipCards.Count > 0 ||
                c.EquipCards.Any(e => e.Id == CardId.Ring) || IsLiveReflector(c));
        }

        private bool ProtectedControl()
        {
            return HasReflector() && Bot.GetMonsters().Any(c => c.Id == CardId.HuLi &&
                c.IsFaceup() && !c.IsDisabled()) && Bot.GetSpells().Any(c =>
                    c.IsFaceup() && (c.HasType(CardType.Equip) || c.EquipTarget != null));
        }

        // A finished control board has an active Mikanko core, real interaction
        // and enough space to resolve it. Recompute after each action; never
        // latch a finished-board flag that survives disruption.
        private bool EstablishedControl()
        {
            if (!ProtectedControl() || CriticalEnemyBoard() ||
                !Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                    (c.Id == CardId.Uzuhime || c.Id == CardId.Ohime)) ||
                !Bot.GetMonsters().Any(c => c.Id == CardId.HuLi && IsLiveReflector(c)))
                return false;
            int free = FreeSpellSlots();
            bool interaction = Bot.GetMonsters().Any(c => c.Id == CardId.Nini && IsLiveReflector(c)) ||
                Bot.GetSpells().Any(c => c.Id == CardId.Ring && c.IsFaceup() && !c.IsDisabled()) ||
                Bot.GetSpells().Any(c => (c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry) &&
                    !c.IsFaceup() && free >= 1) ||
                Bot.Hand.Any(c => c.Id == CardId.Spiritwalk || c.Id == CardId.Rivalry) && free >= 2;
            return interaction;
        }

        private bool HoldEstablishedBoard()
        {
            return Duel.Player == 0 && !OwnBattleWindow() && EstablishedControl();
        }

        // Prefer a legal immediate one-hit Sword finish to redundant searches.
        // This forecast is conditional on Sword resolving and reflection staying live.
        private bool HasSwordSingleHitOffer()
        {
            if (!OwnBattleWindow() || HasLiveBattleStopper() || NightmarePainActive() || FreeSpellSlots() == 0 ||
                !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) ||
                !Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.DoubleEdgedSword &&
                    !DefaultCheckWhetherCardIsNegated(c))) return false;
            if (Enemy.GetMonsterCount() == 0)
                return BestDirectSwordGain() > 0 &&
                    DirectDamage() + BestDirectSwordGain() >= Enemy.LifePoints;
            return Bot.GetMonsters().Any(a => IsLiveReflector(a) && a.IsAttack() &&
                Enemy.GetMonsters().Any(d => d.IsFaceup() && d.IsAttack() &&
                    IsPublicBattleTarget(d) && SwordEscapeRisk(d) == 0 &&
                    2L * Math.Max(0, d.Attack + 2000 - a.Attack) >= Enemy.LifePoints));
        }

        private bool MaximusWallUseful()
        {
            if (OwnBattleWindow() && Enemy.GetMonsterCount() == 0 &&
                DirectDamage() < Enemy.LifePoints && DirectDamage() + 1500 >= Enemy.LifePoints)
                return true;
            return !HasReflector() &&
                !Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && c.Attack > 3000);
        }

        private List<ClientCard> SpareLinkBodies()
        {
            return Bot.GetMonsters().Where(IsSpareLinkBody).OrderBy(MaterialCost).ToList();
        }

        private bool IsSpareLinkBody(ClientCard c)
        {
            if (c == null || !c.IsFaceup() || IsProtectedBody(c)) return false;
            if (c.Id == CardId.Sanaki)
                return Used(CardId.Sanaki, 1) && (c.EquipCards.Count == 0 ||
                    Enemy.GetMonsterCount() == 0 && ProtectedControl() &&
                    c.EquipCards.All(e => e.Id == CardId.WaterArabesque));
            return c.EquipCards.Count == 0;
        }

        private bool SpiritwalkBurnLethal()
        {
            return FreeSpellSlots() > 0 && Bot.GetMonsters().Any(c => c.Id == CardId.Ohime && c.IsFaceup()) &&
                Bot.GetSpells().Count(c => c.IsFaceup() && c.HasType(CardType.Equip)) * 500 >= Enemy.LifePoints &&
                Enemy.LifePoints > 0 && Enemy.GetMonsters().Any(c => c.IsFaceup());
        }

        // Cosmic Blazar's attack-announcement effect banishes itself as
        // cost, negates the attack and skips the entire Battle Phase. A large
        // damage forecast against another monster does not bypass that effect.
        private bool IsLiveBattleStopper(ClientCard c)
        {
            if (c == null || c.Controller != 1 || c.Id != 21123811 ||
                !c.IsFaceup() || c.IsDisabled()) return false;
            // TY-PHON prevents activation by monsters with 3000+ ATK.
            return c.Attack < 3000 || !Bot.GetMonsters().Concat(Enemy.GetMonsters()).Any(x =>
                x.Id == CardId.TyPhon && x.IsFaceup() && !x.IsDisabled());
        }

        private bool HasLiveBattleStopper()
        {
            return Enemy.GetMonsters().Any(IsLiveBattleStopper);
        }

        private bool NightmarePainActive()
        {
            return Enemy.GetSpells().Any(c => c.Id == 65261141 && c.IsFaceup() && !c.IsDisabled()) &&
                Enemy.GetMonsters().Any(IsYubelTarget);
        }

        private bool CanNadirRemoveNightmarePain()
        {
            return NightmarePainActive() && !Used(CardId.Nadir, 0) &&
                Bot.ExtraDeck.Any(c => c.Id == CardId.Ntss) &&
                (Bot.HasInDeck(CardId.Maximus) || Bot.Graveyard.Any(c => c.Id == CardId.Maximus));
        }

        private bool IsYubelTarget(ClientCard card)
        {
            return card != null && card.Controller == 1 && card.IsFaceup() && card.HasSetcode(0x1a5);
        }

        private bool IsPublicBattleTarget(ClientCard card)
        {
            // Nightmare Pain forces attacks against face-up Yubel monsters.
            // This restriction does not depend on the Yubel's own effects.
            if (NightmarePainActive() && !IsYubelTarget(card)) return false;
            // Dupe Frog's continuous effect forbids every other defender.
            // This is only a public pre-battle estimate; the actual offer
            // is still checked for all cards and all deck matchups.
            return !Enemy.GetMonsters().Any(c => c.Id == 46239604 && c.IsFaceup() &&
                !c.IsDisabled() && !ReferenceEquals(c, card));
        }

        private bool CriticalEnemyBoard()
        {
            return NightmarePainActive() || HasLiveBattleStopper() || Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                (c.IsFloodgate() || c.IsMonsterDangerous())) ||
                Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate());
        }

        private bool OwnBattleWindow()
        {
            return !_attacksBlocked && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 &&
                Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase;
        }

        private bool HasLiveSword(ClientCard card)
        {
            return card != null && card.EquipCards.Any(e =>
                e.Id == CardId.DoubleEdgedSword && !e.IsDisabled());
        }

        private int DirectHit(ClientCard attacker)
        {
            if (attacker == null || !attacker.IsFaceup() || !attacker.IsAttack()) return 0;
            return Math.Max(0, attacker.Attack) *
                (HasLiveSword(attacker) && IsLiveReflector(attacker) ? 2 : 1);
        }

        private int DirectAttackCount(ClientCard attacker)
        {
            return attacker.Id == CardId.Uzuhime && IsLiveReflector(attacker) ?
                1 + attacker.Overlays.Count : 1;
        }

        private int DirectDamage()
        {
            return Bot.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack())
                .Sum(c => DirectHit(c) * DirectAttackCount(c));
        }

        // Forecast direct damage on an empty monster zone. Actual attacks and
        // extra attacks must still be offered by the engine.
        private bool CanReceiveDirectSword(ClientCard c)
        {
            return c != null && c.Controller == 0 && c.IsFaceup() && c.IsAttack() &&
                !c.IsDisabled() && IsReflectorId(c.Id);
        }

        private int SwordDirectGain(ClientCard c)
        {
            if (!CanReceiveDirectSword(c) || HasLiveSword(c)) return 0;
            int hits = c.Id == CardId.Uzuhime ? 1 + c.Overlays.Count : 1;
            return 2 * (Math.Max(0, c.Attack) + 2000) * hits - DirectHit(c) * DirectAttackCount(c);
        }

        private int BestDirectSwordGain()
        {
            if (Enemy.GetMonsterCount() != 0 || FreeSpellSlots() == 0 ||
                Bot.GetSpells().Any(c => c.Id == CardId.DoubleEdgedSword && c.IsFaceup())) return 0;
            return Bot.GetMonsters().Select(SwordDirectGain).DefaultIfEmpty(0).Max();
        }

        private bool CanBuildUzuhime()
        {
            bool existingUzuhime = Bot.HasInMonstersZone(CardId.Uzuhime);
            var bodies = Bot.GetMonsters().Where(c => c.IsFaceup() && c.Level == 3 &&
                c.HasSetcode(MikankoSetcode)).ToList();
            // Game8: Sanaki + Ha-Re, after Ha-Re searches Fire Dance.
            // An equipped Hu-Li is never fodder. A live Ni-Ni/Ring is retained too.
            var usable = bodies.Where(c => c.Id != CardId.HuLi &&
                !(c.Id == CardId.Nini && c.EquipCards.Count > 0) &&
                !c.EquipCards.Any(e => e.Id == CardId.Ring)).ToList();
            if (usable.Count < 2) return false;
            if (existingUzuhime)
            {
                // A second copy must open a new lethal line rather than consume resources.
                if (!OwnBattleWindow() || Enemy.GetMonsterCount() == 0) return false;
                var pair = usable.OrderBy(MaterialCost).Take(2).ToList();
                int damagePerAttack = Enemy.GetMonsters().Where(c => c.IsFaceup())
                    .Select(ProjectedBattleDamage).DefaultIfEmpty(0).Max();
                int lostAttacks = pair.Count(c => IsLiveReflector(c) && c.IsAttack());
                int currentDamage = EstimatedReflectionDamage();
                if (damagePerAttack == 0 || currentDamage >= Enemy.LifePoints ||
                    currentDamage + (3 - lostAttacks) * damagePerAttack < Enemy.LifePoints) return false;
            }
            if (usable.Any(c => c.Id == CardId.Sanaki && c.EquipCards.Count > 0 &&
                !c.IsDisabled() && !Used(CardId.Sanaki, 1))) return false;
            if (usable.Any(c => c.Id == CardId.HaRe && !Used(CardId.HaRe, 0) &&
                (c.EquipCards.Count > 0 || Bot.HasInHand(CardId.WaterArabesque))) &&
                !(NobleOpening() && Bot.HasInMonstersZone(CardId.HuLi))) return false;
            return true;
        }

        private int ScoreSpecialSummon(ClientCard card, out string reason)
        {
            reason = "reject: material cost exceeds board/OTK benefit";
            if (card == null) return 0;
            if (_allSummonsLocked)
            {
                reason = "reject: TY-PHON locks all summons";
                return 0;
            }
            if (_extraDeckLocked && card.Location == CardLocation.Extra) {
                reason = "reject: resolved Dogmatika Extra Deck lock";
                return 0;
            }
            if (_mikankoExtraOnly && card.Location == CardLocation.Extra && !card.HasSetcode(MikankoSetcode)) {
                reason = "reject: Mikanko-only Extra Deck lock";
                return 0;
            }
            if (NibiruSafeStop())
            {
                reason = _ownSummonsThisTurn == 4 ? "hold fifth summon: preserve protected control against Nibiru" :
                    "hold additional summon: control already sufficient after threshold";
                return 0;
            }
            if (_opponentMaxxCResolved && Duel.Turn == 1 && ProtectedControl()) return 0;
            if (HoldEstablishedBoard() && card.Location == CardLocation.Extra)
            {
                reason = "hold extra deck: established control board";
                return 0;
            }
            int enemyMonsters = Enemy.GetMonsterCount(), enemySpells = Enemy.GetSpellCount();
            var spare = SpareLinkBodies();
            bool battle = OwnBattleWindow();
            bool lethal = battle && (enemyMonsters > 0 ? EstimatedReflectionDamage() : DirectDamage()) >= Enemy.LifePoints;
            bool pressure = enemyMonsters == 0 && battle;
            bool urgent = CriticalEnemyBoard();
            switch (card.Id)
            {
                case CardId.Uzuhime:
                    reason = "guide route: consume spare Level 3 bodies only; preserve Hu-Li and Ring";
                    return !lethal && CanBuildUzuhime() ? 10500 : 0;
                case CardId.BreakSword:
                    reason = "Rank 3 emergency removal with no protected reflector";
                    return urgent && !HasReflector() && spare.Count(c => c.Level == 3) >= 2 ? 7700 : 0;
                case CardId.LocustKing:
                    reason = "Rank 3 negate fallback from two spare Level 3 bodies";
                    return !HasReflector() && spare.Count(c => c.Level == 3) >= 2 ? 6800 : 0;
                case CardId.TyPhon:
                    string nextStep = ReachableEngineStep();
                    if (nextStep != null)
                    {
                        reason = "reject TY-PHON: blocks reachable Mikanko action " + nextStep;
                        return 0;
                    }
                    reason = "last resort: no productive Mikanko continuation; bounce threat";
                    return OpposingBoardPressure() && !HasReflector() && spare.Count > 0 &&
                        !Bot.GetMonsters().Any(c => c.Attack > spare.Max(x => x.Attack)) ? 1900 : 0;
                case CardId.Zeus:
                    reason = "emergency Xyz conversion only against a threatening board";
                    return Duel.Phase == DuelPhase.Main2 && urgent &&
                        enemyMonsters + enemySpells >= 2 && !ProtectedControl() &&
                        Bot.GetMonsters().Any(c => c.HasType(CardType.Xyz) &&
                            (c.Id == CardId.DownerdMagician || c.Overlays.Count >= 1)) ? 9700 : 0;
                case CardId.DownerdMagician:
                    reason = "only add material for a justified Zeus wipe";
                    return Duel.Phase == DuelPhase.Main2 && urgent &&
                        enemyMonsters + enemySpells >= 2 && !ProtectedControl() &&
                        Bot.ExtraDeck.Any(c => c.Id == CardId.Zeus) && Bot.GetMonsters().Any(c => c.HasType(CardType.Xyz)) ? 9800 : 0;
                case CardId.LittleKnight:
                    reason = "use spare bodies for relevant removal or empty-board pressure";
                    return !lethal && spare.Count >= 2 && (urgent || pressure &&
                        DirectDamage() + 1600 - spare.Take(2).Sum(c => Math.Max(0, c.Attack)) > DirectDamage()) ? 7600 : 0;
                case CardId.KnightmarePhoenix:
                    reason = "backrow removal only from spare bodies and a disposable hand card";
                    return !lethal && spare.Count >= 2 && enemySpells > 0 &&
                        Bot.Hand.Any(c => DiscardCost(c) <= 35) && (urgent || pressure) ? 7800 : 0;
                case CardId.Masquerena:
                    reason = "extra interaction from two spare non-Link bodies";
                    return !lethal && spare.Count(c => !c.HasType(CardType.Link)) >= 2 &&
                        (!battle || enemyMonsters > 0) ? 4200 : 0;
            }
            return 0;
        }

        private int ScoreNormalSummon(ClientCard card, out string reason)
        {
            reason = "intentionally rejected: preserve the Normal Summon";
            if (_allSummonsLocked) return 0;
            if (card == null)
                return 0;
            if (NibiruSafeStop())
            {
                reason = _ownSummonsThisTurn == 4 ? "hold fifth summon: live Hu-Li, interaction and recovery alternative" :
                    "hold additional Normal Summon: preserve existing control";
                return 0;
            }
            if (NobleOpening() && !_normalCommitted && Bot.HasInMonstersZone(CardId.Sanaki) &&
                Bot.HasInMonstersZone(CardId.HuLi) && !Bot.HasInMonstersZone(CardId.HaRe) && card.Id == CardId.HaRe)
            {
                reason = "Noble one-card route: Normal Summon returned Ha-Re for Uzuhime";
                return Bot.GetMonsters().Any(c => c.Id == CardId.HuLi && c.EquipCards.Count > 0) ? 12000 : 8800;
            }
            if (NobleOpening() && !_normalCommitted && Bot.HasInHand(CardId.HaRe) &&
                Bot.HasInMonstersZone(CardId.Sanaki))
            {
                // If Sanaki's recruit was negated, Ha-Re still enables an Xyz.
                if (card.Id == CardId.HaRe && Used(CardId.Sanaki, 1) &&
                    !Bot.HasInMonstersZone(CardId.HuLi)) return 9700;
                return 0;
            }
            if (NobleOpening() && !_normalCommitted && Bot.GetMonsterCount() == 0 &&
                Bot.HasInHandOrInSpellZone(CardId.FireDance)) return 0;
            if (HoldEstablishedBoard())
            {
                reason = "hold Normal Summon: live control board and interaction already available";
                return 0;
            }
            if (card.Id == CardId.Diviner)
            {
                if (HasSwordSingleHitOffer())
                {
                    reason = "defer Diviner: immediate Sword finish available";
                    return 0;
                }
                reason = "Diviner sends Arc Light for a ritual search and becomes an Arabesque target";
                if (DivinerMillPayoff())
                    return Bot.ExtraDeck.Any(c => c.Id == CardId.ArcLight) ? 12200 : 7100;
                if (HasUnusedWaterStarter() && !HasReflector() && Bot.GetMonsterCount() == 0)
                {
                    reason = "Diviner provides the missing legal Water starter target";
                    return 9200;
                }
                reason = "hold Diviner: no reachable mill, starter or ritual payoff";
                return 0;
            }
            if (!card.HasSetcode(MikankoSetcode))
                return 0;
            bool usableEquip = HasUsableOwnEquip();
            bool spareXyz = !_extraDeckLocked && card.Level == 3 &&
                Bot.ExtraDeck.Any(c => c.Id == CardId.Uzuhime) &&
                !Bot.HasInMonstersZone(CardId.Uzuhime) &&
                Bot.GetMonsters().Any(c => c.IsFaceup() && c.Level == 3 && c.HasSetcode(MikankoSetcode) &&
                    c.Id != CardId.HuLi && !IsProtectedBody(c));
            if (!HasFaceUpMikanko() && !usableEquip && (RondoBridgeAvailable() || RivalryBridgeAvailable()))
            {
                reason = "Normal Summon Mikanko anchor for Rondo control or Rivalry equip";
                return card.Id == CardId.Sanaki && RivalryBridgeAvailable() ? 10400 :
                    card.Id == CardId.HuLi ? 10300 : card.Id == CardId.HaRe ? 10200 : 10100;
            }
            if (card.Id == CardId.Sanaki && !HasReflector() && CeremonySanakiStartAvailable() &&
                Bot.Graveyard.Any(c => c.Id == CardId.GreatCeremony))
            {
                reason = "Normal Summon Sanaki to enable Ceremony GY equip/recruit";
                return 10800;
            }
            if (!usableEquip && !spareXyz)
            {
                reason = "hold monster: no accessible Equip or useful Xyz follow-up";
                return 0;
            }
            if (card.Id == CardId.Nini)
            {
                reason = "equipped Ni-Ni is a reflector and opponent-turn interaction";
                return Bot.GetMonsterCount() == 0 && usableEquip ? 10000 :
                    !Bot.HasInMonstersZone(CardId.Nini) && usableEquip ? 6100 : spareXyz ? 6000 : 0;
            }
            if (card.Id == CardId.Sanaki)
            {
                reason = "Sanaki is the best Arabesque/equip trigger body";
                return Bot.GetMonsterCount() == 0 && usableEquip ? 10100 :
                    !ProtectedControl() && usableEquip ? 6500 : spareXyz ? 7000 : 0;
            }
            if (card.Id == CardId.HaRe)
            {
                reason = "Ha-Re becomes a reflector and searches an Equip Spell when equipped";
                return Bot.GetMonsterCount() == 0 && usableEquip ? 10200 :
                    !Used(CardId.HaRe, 0) && usableEquip ? 6200 : spareXyz ? 7000 : 0;
            }
            if (card.Id == CardId.HuLi)
            {
                reason = "Hu-Li supplies targeting protection and Rivalry access";
                return !Bot.HasInMonstersZone(CardId.HuLi) &&
                    (Bot.GetMonsterCount() == 0 || Bot.Hand.Any(c => c.HasType(CardType.Equip))) ?
                    (Bot.GetMonsterCount() == 0 ? 9900 : 9400) : 0;
            }
            return 0;
        }

        private int ScoreSet(ClientCard card, out string reason)
        {
            reason = "hold live engine cards; set interaction before passing";
            if (card == null) return 0;
            if (card.Id == CardId.Reboot)
                return Bot.LifePoints <= 2000 && FreeSpellSlots() >= 2 ? 1400 : 0;
            if (card.Id == CardId.Spiritwalk || card.Id == CardId.Rivalry)
                return FreeSpellSlots() >= 2 ? 1850 : 0;
            if (card.Id == CardId.Promise || card.Id == CardId.CalledBy)
                return FreeSpellSlots() >= (NeedsInteractionSpace() ? 2 : 1) ? 1700 : 0;
            if (card.Id == CardId.GreatCeremony && FreeSpellSlots() >= (NeedsInteractionSpace() ? 2 : 1) &&
                (Duel.Phase == DuelPhase.Main2 || _attacksBlocked ||
                Duel.MainPhase != null && !Duel.MainPhase.CanBattlePhase) &&
                Bot.Hand.Any(c => c.Id == CardId.Ohime || c.Id == CardId.HuLi))
                return 1200;
            return 0;
        }

        private void PreparePromptIntent(Decision decision)
        {
            if (decision.Card.Id == CardId.NobleTwins && decision.Card.Location != CardLocation.Grave &&
                HasLiveEquipRemoval() && !HasReflector())
            {
                ContinuationResult line = ProjectNobleOffer();
                if (line != null)
                {
                    _plannedNobleSet = line.End.NobleSet;
                    _nobleMillId = line.End.NobleMill;
                }
            }
            _selectedEquipId = 0;
            if (decision.Card.Id == CardId.DoubleEdgedSword || decision.Card.Id == CardId.ReflectionRondo ||
                decision.Card.Id == CardId.WaterArabesque || decision.Card.Id == CardId.Mayowashidori)
                _selectedEquipId = decision.Card.Id;
            if (decision.Card.Id == CardId.Rivalry)
                _selectedEquipId = PreferredEquipIdFromDeck();
            if (decision.Card.Id == CardId.Ohime && decision.Card.Location == CardLocation.MonsterZone)
                _selectedEquipId = PreferredEquipId(Bot.Graveyard.Where(c => c.IsSpell() && c.HasType(CardType.Equip)));
        }

        private void Accept(int id, int description, string reason)
        {
            _acceptedId = id;
            _acceptedDescription = description;
            if (Type == ExecutorType.Activate)
            {
                if (id == CardId.HiddenArmory) _armoryNormalLock = true;
                int effect = EffectIndex(id, description);
                // Water's activation and ignition have the same description on
                // this host. Only its already-equipped ignition spends the HOPT.
                if (id == CardId.WaterArabesque && Card != null &&
                    Card.Location == CardLocation.SpellZone && Card.IsFaceup() &&
                    Card.EquipTarget != null) _waterIgnitionAttempted = true;
                if (effect < 0 && id == CardId.Sanaki && Card != null)
                    effect = Card.Location == CardLocation.Grave ? 2 : 1;
                if (effect < 0 && id == CardId.Uzuhime)
                    effect = Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2 ? 0 : 2;
                _acceptedThisTurn.Add(id + ":" + effect);
            }
            Logger.DebugWriteLine("[Mikanko] accept " + id + "/" + description + " reason=" + reason);
        }

        private void LogCoverage(IList<Decision> decisions)
        {
            string key = Duel.Turn + ":" + Duel.Phase + ":" + Bot.Hand.Count + ":" +
                Bot.GetMonsterCount() + ":" + Bot.GetSpellCount() + ":" + Enemy.GetMonsterCount() +
                ":" + Enemy.GetSpellCount() + "|" + string.Join(",", decisions.Select(d =>
                    d.Type + "/" + d.Card.Id + "/" + d.Description + "/" + d.Score));
            string route = NibiruSafeStop() && _ownSummonsThisTurn == 4 ?
                "four-summon control: avoid fifth summon" :
                NibiruSafeStop() ? "post-threshold control: avoid needless extension" :
                CeremonySanakiMillReady() && Bot.Graveyard.Any(c => c.Id == CardId.GreatCeremony) ?
                "Ceremony Sanaki recovery" :
                HoldEstablishedBoard() ? "control secured: preserve hand / set interaction" :
                _attacksBlocked ? "attacks blocked: preserve resources / control" :
                _allSummonsLocked ? "TY-PHON locked: battle / interaction only" :
                _extraDeckLocked ? "Dogmatika locked: main-deck control / recovery" :
                NobleOpening() ? "Noble Twins one-card" :
                Bot.HasInMonstersZone(CardId.Diviner) ? "Diviner" :
                Bot.HasInMonstersZone(CardId.Uzuhime) && Bot.Graveyard.Any(c => c.Id == CardId.NobleTwins) ?
                    "Noble Twins follow-up / control" :
                Bot.HasInHand(CardId.Ohime) ? "Ohime search" :
                Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) ? "Arabesque" : "recovery / pressure";
            if (_routeLog != route)
            {
                _routeLog = route;
                Logger.DebugWriteLine("[Mikanko] route=" + route + " freeST=" + FreeSpellSlots() +
                    " projectedReflection=" + EstimatedReflectionDamage() +
                    " ownSummons=" + _ownSummonsThisTurn);
            }
            if (key == _lastCoverageKey)
                return;
            _lastCoverageKey = key;
            Decision best = decisions.Where(d => d.Score > 0).OrderByDescending(d => d.Score).FirstOrDefault();
            Logger.DebugWriteLine("[Mikanko] Action Coverage Audit offered=" + decisions.Count +
                " supported=" + decisions.Count(d => d.Score > 0) +
                " rejected=" + decisions.Count(d => d.Score <= 0) +
                " chosen=" + (best == null ? "pass" : best.ToString()) +
                " alternatives=[" + string.Join(" | ", decisions.OrderByDescending(d => d.Score).Take(8)) + "]");
        }

        private int PromptSource()
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            if (solving != null)
                return solving.ActivatePlayer == 0 ? solving.ActivateId : 0;
            if (_acceptedId != 0)
                return _acceptedId;
            ClientCard current = Duel.GetCurrentChainCard();
            return current != null && current.Controller == 0 ? current.Id : 0;
        }

        private IList<ClientCard> Pick(IList<ClientCard> offered, IEnumerable<ClientCard> ordered,
            int min, int max, bool cancelable, bool many)
        {
            List<ClientCard> result = ordered.Where(c => c != null && offered.Contains(c))
                .Distinct().Take(many ? max : Math.Max(1, min)).ToList();
            if (result.Count < min)
            {
                if (cancelable)
                    return new List<ClientCard>();
                result.AddRange(offered.Where(c => !result.Contains(c)).Take(min - result.Count));
            }
            return result;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (cards == null || cards.Count == 0)
                return base.OnSelectCard(cards, min, max, hint, cancelable);

            int source = PromptSource();
            if (hint == HintMsg.Release &&
                (source == CardId.LavaGolem || source == CardId.Jizukiru || source == CardId.ThunderKing))
            {
                IEnumerable<ClientCard> releases = source == CardId.LavaGolem ?
                    cards.Where(c => !IsKaijuId(c.Id)).OrderByDescending(ThreatScore)
                        .Concat(cards.Where(c => IsKaijuId(c.Id)).OrderByDescending(ThreatScore)) :
                    cards.OrderByDescending(ThreatScore);
                return Pick(cards, releases, min, max, cancelable, true);
            }

            if (hint == HintMsg.Discard)
            {
                if (source == CardId.Ohime)
                {
                    SearchChoice pair = SelectOhimePair(new[] { 0 },
                        cards.OrderBy(DiscardCost).Select(c => c.Id), true);
                    if (pair != null)
                        return Pick(cards, cards.OrderByDescending(c => c.Id == pair.Discard),
                            min, max, cancelable, false);
                }
                return Pick(cards, cards.OrderBy(DiscardCost), min, max, cancelable, false);
            }

            if (source == CardId.Diviner && hint == HintMsg.ToGrave)
                return Pick(cards, cards.OrderByDescending(c =>
                    c.Id == CardId.Ntss && NightmarePainActive() ? 2000 :
                    c.Id == CardId.ArcLight && !Bot.HasInHand(CardId.Ohime) ? 1000 :
                    c.Id == CardId.Ntss && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ? 900 :
                    c.Id == CardId.ArcLight ? 800 : 0), min, max, cancelable, false);
            if (source == CardId.ArcLight && hint == HintMsg.AddToHand)
                return Pick(cards, cards.OrderByDescending(c => c.Id == CardId.Ohime && !Bot.HasInHand(CardId.Ohime) ? 1000 :
                    c.Id == CardId.Kagura && !Bot.HasInHand(CardId.Kagura) ? 900 : 0), min, max, cancelable, false);
            if (source == CardId.Nadir)
                return Pick(cards, cards.OrderByDescending(c =>
                    c.Id == CardId.Ntss && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ? 1200 :
                    c.Id == CardId.Garura ? 1100 : c.Id == CardId.Maximus ? 1000 :
                    c.Id == CardId.Ferrijit ? 800 : 0), min, max, cancelable, false);
            if (source == CardId.Maximus)
                return Pick(cards, cards.OrderByDescending(c =>
                    c.Id == CardId.Ntss && c.Location == CardLocation.Extra && NightmarePainActive() ? 2000 :
                    c.Id == CardId.ArcLight && c.Location == CardLocation.Extra && !Bot.HasInHand(CardId.Ohime) ? 1200 :
                    c.Id == CardId.Ntss && c.Location == CardLocation.Extra && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ? 1100 :
                    c.Id == CardId.Garura ? 1000 : c.Id == CardId.Ferrijit ? 900 :
                    c.Id == CardId.ArcLight ? 800 : 0).GroupBy(c => c.Id).Select(g => g.First()), min, max, cancelable, false);
            if (source == CardId.Ferrijit && hint == HintMsg.ToDeck)
                return Pick(cards, cards.OrderBy(DiscardCost), min, max, cancelable, false);
            if (source == CardId.Ntss || source == CardId.Nini ||
                (source == CardId.LocustKing && cards.Any(c => c.Controller == 1)))
                return Pick(cards, cards.Where(c => c.Controller == 1)
                    .OrderByDescending(c => source == CardId.Ntss && c.IsCode(CardId.CyberSlash) && !c.IsDisabled())
                    .ThenByDescending(ThreatScore), min, max, cancelable, false);
            if (source == CardId.BreakSword)
                return Pick(cards, cards.Any(c => c.Controller == 1) ?
                    cards.Where(c => c.Controller == 1).OrderByDescending(ThreatScore) :
                    cards.OrderBy(c => c.Id == CardId.BreakSword ? 0 : MaterialCost(c) + 100),
                    min, max, cancelable, false);
            if (source == CardId.Kagura && hint == HintMsg.Destroy)
                return Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(ThreatScore),
                    min, max, cancelable, true);
            if (source == CardId.Spiritwalk)
            {
                if (hint == HintMsg.SpSummon)
                    return Pick(cards, MikankoSummonOrder(cards), min, max, cancelable, false);
                return Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(ThreatScore)
                    .Concat(cards.Where(c => c.Controller == 0).OrderByDescending(c => c.Id == CardId.HuLi)
                        .ThenByDescending(IsLiveReflector)), min, max, cancelable, false);
            }
            if (source == CardId.Promise)
            {
                if (hint == HintMsg.SpSummon)
                    return Pick(cards, MikankoSummonOrder(cards), min, max, cancelable, false);
                if (hint == HintMsg.Equip)
                    return Pick(cards, EquipSearchOrder(cards), min, max, cancelable, false);
            }
            if (source == CardId.Ring)
                return Pick(cards, cards.OrderByDescending(c => c.Id == CardId.Uzuhime)
                    .ThenByDescending(IsLiveReflector), min, max, cancelable, false);

            if (hint == HintMsg.ToDeck && source == CardId.PotOfSloth)
                return Pick(cards, cards.OrderBy(DiscardCost), min, max, cancelable, true);

            if (hint == HintMsg.XyzMaterial || hint == HintMsg.LinkMaterial ||
                hint == HintMsg.FusionMaterial || hint == HintMsg.SynchroMaterial)
                return Pick(cards, hint == HintMsg.LinkMaterial ? cards.OrderBy(LinkMaterialCost) :
                    cards.OrderBy(MaterialCost), min, max, cancelable, false);

            if (hint == HintMsg.RemoveXyz)
                return Pick(cards, cards.OrderBy(c =>
                    c.Id == CardId.Sanaki && !Used(CardId.Sanaki, 2) && FreeSpellSlots() > 0 &&
                    Bot.GetMonsters().Any(NeedsEquipTrigger) ? 0 :
                    c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) ? 1 :
                    c.Id == CardId.Sanaki ? 2 : c.Id == CardId.HaRe ? 3 : 10),
                    min, max, cancelable, false);

            if (source == CardId.Ohime)
            {
                if (hint == HintMsg.AddToHand)
                {
                    IEnumerable<ClientCard> order = OhimeSearchOrder(cards);
                    // The maintained Diviner -> Water -> Sanaki route includes
                    // equip triggers that this smaller continuation model omits.
                    if (DivinerOhimeBridge())
                        return Pick(cards, order, min, max, cancelable, false);
                    SearchChoice pair = SelectOhimePair(order.Select(c => c.Id),
                        Bot.Hand.OrderBy(DiscardCost).Select(c => c.Id), false);
                    if (pair != null && pair.Line.End.Steps.Contains(" -> "))
                        order = order.OrderByDescending(c => c.Id == pair.Add);
                    return Pick(cards, order, min, max, cancelable, false);
                }
                if (cards.All(c => c.Location == CardLocation.Grave && c.HasType(CardType.Equip)))
                {
                    IList<ClientCard> selected = Pick(cards, EquipSearchOrder(cards)
                        .OrderByDescending(c => c.Id == _selectedEquipId), min, max, cancelable, false);
                    if (selected.Count > 0) _selectedEquipId = selected[0].Id;
                    return selected;
                }
                if (cards.Any(c => c.IsMonster() && c.IsFaceup()))
                    return Pick(cards, EquipTargetOrder(cards, _selectedEquipId), min, max, cancelable, false);
            }

            if (source == CardId.PreparationOfRites)
                return Pick(cards, cards.OrderByDescending(c => c.Id == CardId.Ohime), min, max, cancelable, false);

            if (source == CardId.HaRe)
            {
                // Ha-Re cannot search Sword/Ring. After Fire Dance starts the
                // Konami line, Water is mandatory; Diviner's line needs Fire Dance.
                IEnumerable<ClientCard> ordered = EquipSearchOrder(cards.Where(c => c.HasSetcode(MikankoSetcode)));
                if (NobleOpening() && !Bot.HasInMonstersZone(CardId.Sanaki) &&
                    !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque))
                    ordered = ordered.OrderByDescending(c => c.Id == CardId.WaterArabesque);
                else if (!Bot.HasInMonstersZone(CardId.HuLi) && Bot.Graveyard.Any(c => c.Id == CardId.HuLi) &&
                    !Bot.HasInHandOrInSpellZone(CardId.FireDance))
                    ordered = ordered.OrderByDescending(c => c.Id == CardId.FireDance);
                return Pick(cards, ordered, min, max, cancelable, false);
            }
            if (source == CardId.HiddenArmory)
            {
                var clock = Stopwatch.StartNew();
                Continuation start = ObserveContinuation();
                // The cost has already resolved and these copies are still offered.
                return Pick(cards, EquipSearchOrder(cards)
                    .OrderByDescending(c =>
                    {
                        Continuation next = start.Copy("Armory adds " + CardName(c.Id));
                        (c.Location == CardLocation.Grave ? next.Grave : next.Deck).Remove(c.Id);
                        next.Hand.Add(c.Id);
                        next.Normal = false;
                        return FindContinuation(next, clock).Value;
                    }),
                    min, max, cancelable, false);
            }
            if (source == CardId.Uzuhime)
                return Pick(cards, EquipSearchOrder(cards), min, max, cancelable, false);

            if (source == CardId.HuLi)
                return Pick(cards, cards.OrderByDescending(c =>
                    c.Id == CardId.Rivalry && !Bot.HasInHandOrInSpellZone(CardId.Rivalry) &&
                    !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) && Bot.HasInDeck(CardId.DoubleEdgedSword) &&
                    Bot.HasInMonstersZone(CardId.Uzuhime) && Bot.HasInHandOrInSpellZone(CardId.Spiritwalk) ? 1500 :
                    c.Id == CardId.Spiritwalk && !Bot.HasInHandOrInSpellZone(CardId.Spiritwalk) ? 1200 :
                    c.Id == CardId.Promise && !Bot.HasInHandOrInSpellZone(CardId.Promise) ? 1100 :
                    c.Id == CardId.Rivalry ? 1000 : 0), min, max, cancelable, false);

            if (source == CardId.NobleTwins)
            {
                if (hint == HintMsg.ToGrave)
                {
                    bool solo = CanStartNobleAlone();
                    IList<ClientCard> picked = Pick(cards, NobleTwinsMillOrder(cards)
                        .OrderByDescending(c => _plannedNobleSet != 0 && c.Id == _nobleMillId),
                        min, max, cancelable, false);
                    if (picked.Count > 0)
                    {
                        _nobleMillId = picked[0].Id;
                        _nobleStarter = solo && (_nobleMillId == CardId.HaRe || _nobleMillId == CardId.Sanaki ||
                            Bot.Graveyard.Any(c => c.Id == CardId.HaRe));
                        Logger.DebugWriteLine("[Mikanko] Noble mill=" + _nobleMillId + " standalone=" + _nobleStarter);
                    }
                    return picked;
                }
                if (hint == HintMsg.Set)
                    return Pick(cards, MikankoSetOrder(cards).OrderByDescending(c => c.Id == _plannedNobleSet),
                        min, max, cancelable, false);
                if (hint == HintMsg.SpSummon)
                    return Pick(cards, cards.OrderByDescending(c => c.Id == CardId.Ohime), min, max, cancelable, false);
            }

            if (source == CardId.GreatCeremony)
            {
                if (hint == HintMsg.SpSummon)
                    return Pick(cards, MikankoSummonOrder(cards)
                        .OrderByDescending(c => c.Id == CardId.Ohime && !Bot.HasInMonstersZone(CardId.Ohime))
                        .ThenByDescending(c => c.Id == CardId.Sanaki && CeremonySanakiStartAvailable() &&
                            !Bot.HasInMonstersZone(CardId.Sanaki)),
                        min, max, cancelable, false);
                if (hint == HintMsg.ToGrave)
                    return Pick(cards, CeremonyMillOrder(cards), min, max, cancelable, false);
            }

            if (source == CardId.WaterArabesque && hint == HintMsg.SpSummon)
                return Pick(cards, ArabesqueSummonOrder(cards), min, max, cancelable, false);

            if (source == CardId.FireDance && hint == HintMsg.SpSummon)
            {
                bool opponentCards = cards.Any(c => c.Controller == 1);
                return opponentCards ?
                    Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(c => c.Attack),
                        min, max, cancelable, false) :
                    Pick(cards, cards.OrderByDescending(c => NobleOpening() && Bot.GetMonsterCount() == 0 &&
                        c.Id == _nobleMillId)
                        .ThenByDescending(c => c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi))
                        .ThenByDescending(c => c.Id == CardId.Sanaki && !Bot.HasInMonstersZone(CardId.Sanaki))
                        .ThenByDescending(c => c.Id == CardId.HaRe)
                        .ThenByDescending(c => c.Location == CardLocation.Grave), min, max, cancelable, false);
            }

            if (source == CardId.Sanaki)
            {
                if (hint == HintMsg.ReturnToHand || cards.Any(c => c.Id == CardId.WaterArabesque &&
                    c.Location == CardLocation.SpellZone) && cards.All(c => c.Controller == 0))
                    return Pick(cards, cards.OrderBy(SanakiReturnCost), min, max, cancelable, false);
                if (hint == HintMsg.SpSummon)
                    return Pick(cards, cards.OrderByDescending(c =>
                        c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) &&
                            (NobleOpening() || Bot.HasInHand(CardId.HaRe) ||
                             !Bot.HasInDeck(CardId.HaRe) || Used(CardId.HaRe, 0)) ? 2000 :
                        c.Id == CardId.HaRe && !Bot.HasInMonstersZone(CardId.HaRe) && !Used(CardId.HaRe, 0) ? 1800 :
                        c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) ? 1600 :
                        c.Id == CardId.Nini && !Bot.HasInMonstersZone(CardId.Nini) ? 1500 : 100),
                        min, max, cancelable, false);
                if (hint == HintMsg.Equip || hint == HintMsg.Target || hint == HintMsg.Faceup)
                    return Pick(cards, EquipTargetOrder(cards, CardId.Sanaki), min, max, cancelable, false);
            }

            if (source == CardId.Mayowashidori)
            {
                if (hint == HintMsg.SpSummon || cards.All(c => c.Location == CardLocation.Grave && c.IsMonster()))
                    return Pick(cards, MikankoSummonOrder(cards), min, max, cancelable, false);
                if (hint == HintMsg.ReturnToHand)
                    return Pick(cards, cards.Where(c => c.Controller == 1)
                        .OrderByDescending(c => Duel.Player == 0 && Enemy.GetMonsterCount() == 1 && c.IsSpell())
                        .ThenByDescending(ThreatScore)
                        .Concat(cards.Where(c => c.Controller == 0).OrderBy(DiscardCost)),
                        min, max, cancelable, false);
                return Pick(cards, EquipTargetOrder(cards, CardId.Mayowashidori), min, max, cancelable, false);
            }

            if (source == CardId.Rivalry)
            {
                if (cards.All(c => c.HasType(CardType.Equip)))
                {
                    // Rivalry's target is selected before the Equip. Use the legal resolution offers
                    // and the actual target context instead of guessing that any Equip is usable.
                    ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                    ClientCard target = resolving == null ? null : resolving.Targets.FirstOrDefault();
                    IEnumerable<ClientCard> ordered = EquipSearchOrder(cards);
                    if (target != null && target.Controller == 1 && Duel.Player == 1)
                        ordered = cards.OrderByDescending(c => c.Id == _selectedEquipId &&
                                (c.Id != CardId.ReflectionRondo || RondoTargetSafe(target)))
                            .ThenByDescending(c => c.Id == CardId.ReflectionRondo && RondoTargetSafe(target))
                            .ThenBy(c => c.Id == CardId.ReflectionRondo && !RondoTargetSafe(target));
                    else if (target != null && target.Controller == 1 && Duel.Player == 0)
                        ordered = EquipSearchOrder(cards).OrderByDescending(c => c.Id == _selectedEquipId);
                    else if (target != null && target.Controller == 0)
                        ordered = cards.OrderByDescending(c => c.Id == _selectedEquipId)
                            .ThenByDescending(c => c.Id == CardId.Ring && target.EquipCards.Count > 0 &&
                                CanSpendOptionalEquipSlot(1))
                            .ThenByDescending(c => c.Id == CardId.Mayowashidori);
                    IList<ClientCard> selected = Pick(cards, ordered, min, max, cancelable, false);
                    if (selected.Count > 0) _selectedEquipId = selected[0].Id;
                    return selected;
                }
                if (hint == HintMsg.AddToHand)
                    return Pick(cards, EquipSearchOrder(cards), min, max, cancelable, false);
                if (!HasReflector() && (_selectedEquipId == CardId.WaterArabesque ||
                    _selectedEquipId == CardId.Mayowashidori || _selectedEquipId == CardId.DoubleEdgedSword))
                    return Pick(cards, cards.OrderByDescending(c => c.Controller == 0 &&
                        c.EquipCards.Count == 0 && NeedsEquipTrigger(c))
                        .ThenByDescending(c => c.Controller == 0 && c.Id == CardId.Sanaki)
                        .ThenByDescending(c => c.Controller == 0 && c.Id == CardId.HuLi),
                        min, max, cancelable, false);
                return Pick(cards, EquipTargetOrder(cards, _selectedEquipId), min, max, cancelable, false);
            }

            if (source == CardId.DoubleEdgedSword || source == CardId.ReflectionRondo ||
                source == CardId.WaterArabesque)
                return Pick(cards, EquipTargetOrder(cards, source), min, max, cancelable, false);

            if (source == CardId.TripleTacticsTalent && hint == HintMsg.Control)
                return Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(ThreatScore),
                    min, max, cancelable, false);

            if (source == CardId.TripleTacticsThrust && hint == HintMsg.OperateCard)
                return Pick(cards, ThrustSearchOrder(cards), min, max, cancelable, false);

            if (source == CardId.LightningStorm)
                return base.OnSelectCard(cards, min, max, hint, cancelable);

            if (source == CardId.KnightmarePhoenix)
                return Pick(cards, cards.Where(c => c.Controller == 1 && c.IsSpell())
                    .OrderByDescending(ThreatScore), min, max, cancelable, false);

            if (source == CardId.KnightmareUnicorn || source == CardId.TyPhon ||
                source == CardId.LittleKnight || source == CardId.Accesscode)
                return Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(ThreatScore)
                    .Concat(cards.Where(c => c.Controller == 0).OrderBy(MaterialCost)),
                    min, max, cancelable, false);

            if (source == CardId.Zeus && hint == HintMsg.XyzMaterial)
                return Pick(cards, cards.OrderBy(MaterialCost), min, max, cancelable, false);

            if (source == CardId.Hiita && hint == HintMsg.SpSummon)
                return Pick(cards, cards.OrderByDescending(c => c.Attack), min, max, cancelable, false);

            if (source == CardId.Selene && hint == HintMsg.SpSummon)
                return Pick(cards, cards.OrderByDescending(c => c.Id == CardId.Ohime)
                    .ThenByDescending(c => c.Attack), min, max, cancelable, false);

            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectRitualTribute(IList<ClientCard> cards,
            IList<ClientCard> mandatoryCards, int sum, int min, int max, bool exactEqual)
        {
            if (PromptSource() != CardId.Kagura)
                return base.OnSelectRitualTribute(cards, mandatoryCards, sum, min, max, exactEqual);
            // The shared solver checks actual OpParam values (including alternate contributions)
            // and OCGCore's minimal-set rule. Prioritize a spare high-Level body over live protection.
            List<ClientCard> ordered = cards.OrderBy(c =>
                c.Id == CardId.Maximus ? 0 :
                c.Id == CardId.Ohime && c.Location == CardLocation.Hand ? 10 :
                c.Location == CardLocation.Hand ? 100 + DiscardCost(c) :
                IsLiveReflector(c) ? 1000 + MaterialCost(c) : 200 + MaterialCost(c))
                .ThenByDescending(c => Math.Max(c.OpParam1, c.OpParam2)).ToList();
            return AI.FindSumSelection(ordered, mandatoryCards, sum, min, max, exactEqual);
        }

        public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
        {
            return Pick(cards, cards.OrderBy(MaterialCost), min, max, false, false);
        }

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            return Pick(cards, cards.OrderBy(LinkMaterialCost), min, max, false, false);
        }

        private int LinkMaterialCost(ClientCard card)
        {
            return MaterialCost(card) + (card.Controller == 0 && !IsSpareLinkBody(card) ? 5000 : 0);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int source = PromptSource();
            if (source == CardId.LightningStorm)
            {
                int monster = options.IndexOf(Util.GetStringId(CardId.LightningStorm, 0));
                int spells = options.IndexOf(Util.GetStringId(CardId.LightningStorm, 1));
                int attackMonsters = Enemy.GetMonsters().Count(c => c.IsAttack());
                if (spells >= 0 && Enemy.GetSpellCount() >= attackMonsters) return spells;
                if (monster >= 0) return monster;
                if (spells >= 0) return spells;
            }
            if (source == CardId.TripleTacticsTalent)
            {
                int draw = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 0));
                int control = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 1));
                if (control >= 0 && Enemy.GetMonsters().Any() &&
                    (HasReflector() || Enemy.GetMonsters().Max(c => c.Attack) >= 2500)) return control;
                if (draw >= 0) return draw;
                int shuffle = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 2));
                if (shuffle >= 0) return shuffle;
            }
            if (source == CardId.TripleTacticsThrust)
            {
                int add = options.IndexOf(SystemAddToHand);
                if (add >= 0) return add;
                int set = options.IndexOf(SystemSet);
                if (set >= 0) return set;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            int source = PromptSource();
            if (desc == Util.GetStringId(CardId.NobleTwins, 2) ||
                desc == Util.GetStringId(CardId.Promise, 0) ||
                desc == Util.GetStringId(CardId.Spiritwalk, 2) ||
                desc == Util.GetStringId(CardId.Kagura, 0))
                return true;
            if (desc == Util.GetStringId(CardId.Reboot, 1))
                return Duel.Player == 0 || Bot.LifePoints > 4000;
            if (desc == Util.GetStringId(CardId.FireDance, 1))
            {
                int fieldPower = Enemy.GetMonsters().Select(c => Math.Max(c.Attack, c.Defense))
                    .DefaultIfEmpty(0).Max();
                int gravePower = Enemy.Graveyard.Where(c => c.IsMonster())
                    .Select(c => Math.Max(c.Attack, c.Defense)).DefaultIfEmpty(0).Max();
                return OwnBattleWindow() &&
                    HasReflector() && (Enemy.GetMonsterCount() == 0 || gravePower > fieldPower);
            }
            if (source == CardId.PreparationOfRites)
                return false;
            if (source == CardId.KnightmarePhoenix || source == CardId.KnightmareUnicorn)
                return true;
            if (source == CardId.Zeus || source == CardId.DownerdMagician || source == CardId.TyPhon)
                return true;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0)
                return base.OnSelectPlace(cardId, player, location, available);
            if (location == CardLocation.MonsterZone)
            {
                int[] zones = { 2, 1, 3, 0, 4, 5, 6 };
                foreach (int zone in zones)
                    if ((available & (1 << zone)) != 0) return 1 << zone;
            }
            if (location == CardLocation.SpellZone)
            {
                int[] zones = { 0, 4, 1, 3, 2, 5 };
                foreach (int zone in zones)
                    if ((available & (1 << zone)) != 0) return 1 << zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (IsReflectorId(cardId) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if (cardId == CardId.Maximus)
            {
                bool directFinish = OwnBattleWindow() && Enemy.GetMonsterCount() == 0 &&
                    DirectDamage() < Enemy.LifePoints && DirectDamage() + 1500 >= Enemy.LifePoints;
                if (!directFinish && positions.Contains(CardPosition.FaceUpDefence))
                    return CardPosition.FaceUpDefence;
                if (positions.Contains(CardPosition.FaceUpAttack)) return CardPosition.FaceUpAttack;
            }
            if ((cardId == CardId.Zeus || cardId == CardId.TyPhon) &&
                positions.Contains(CardPosition.FaceUpAttack)) return CardPosition.FaceUpAttack;
            if ((cardId == CardId.Sanaki || cardId == CardId.Diviner) &&
                positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            bool enemyFieldEmpty = defenders.Count == 0;
            defenders = defenders.Where(IsPublicBattleTarget).ToList();
            if (_attacksBlocked || NightmarePainActive())
            {
                if (Duel.BattlePhase != null && Duel.BattlePhase.CanMainPhaseTwo) return AI.ToMainPhase2();
                if (Duel.BattlePhase != null && Duel.BattlePhase.CanEndPhase) return AI.ToEndPhase();
                if (NightmarePainActive())
                {
                    // Already in a forced battle (e.g. Pain resolved after entry).
                    // Prefer an offered reflector with the lowest ATK to limit
                    // Yubel's effect damage. The server still validates targets.
                    ClientCard forced = attackers.OrderByDescending(IsLiveReflector)
                        .ThenBy(c => Math.Max(0, c.Attack)).FirstOrDefault();
                    ClientCard forcedTarget = defenders.OrderBy(c =>
                        c.Id == 90829280 || c.IsDisabled() ? 0 : 1).FirstOrDefault();
                    if (forced != null && forcedTarget != null) return AI.Attack(forced, forcedTarget);
                }
            }
            // ChainAttack belongs to this particular monster. Do not spend a
            // different attack first and accidentally forfeit that continuation.
            ClientCard repeat = _repeatAttacker;
            _repeatAttacker = null;
            if (repeat != null && attackers.Contains(repeat) && IsLiveReflector(repeat))
            {
                ClientCard target = defenders.Where(c => c.IsFaceup() && ReflectedDamage(repeat, c) > 0)
                    .OrderByDescending(c => ReflectedDamage(repeat, c)).FirstOrDefault();
                if (target != null) return AI.Attack(repeat, target);
                if (enemyFieldEmpty && repeat.CanDirectAttack && DirectHit(repeat) > 0)
                    return AI.Attack(repeat, null);
            }
            else if (repeat != null)
                Logger.DebugWriteLine("[Mikanko] resolved repeat attacker not in legal attack offers; replan");
            var pair = (from a in attackers.Where(IsLiveReflector)
                        from d in defenders.Where(c => c.IsFaceup())
                        let damage = ReflectedDamage(a, d)
                        where damage > 0
                        orderby damage descending, (a.Id == CardId.Uzuhime ? a.Overlays.Count : 0) descending
                        select new { Attacker = a, Defender = d, Damage = damage }).FirstOrDefault();
            if (pair != null)
            {
                Logger.DebugWriteLine("[Mikanko] reflected attack damage=" + pair.Damage +
                    " attacker=" + pair.Attacker.Id + " target=" + pair.Defender.Id);
                return AI.Attack(pair.Attacker, pair.Defender);
            }
            ClientCard hidden = defenders.FirstOrDefault(c => c.IsFacedown());
            ClientCard safeScout = attackers.FirstOrDefault(IsLiveReflector);
            if (hidden != null && safeScout != null) return AI.Attack(safeScout, hidden);
            if (enemyFieldEmpty)
            {
                ClientCard direct = attackers.Where(c => c.CanDirectAttack && c.Attack > 0 &&
                    (!HasLiveSword(c) || IsLiveReflector(c) || c.Attack < Bot.LifePoints))
                    .OrderByDescending(DirectHit).ThenByDescending(DirectAttackCount).FirstOrDefault();
                if (direct != null)
                {
                    Logger.DebugWriteLine("[Mikanko] direct attack damage=" + DirectHit(direct) +
                        " attacker=" + direct.Id);
                    return AI.Attack(direct, null);
                }
                // Returning null lets GameAI attack with a 0-ATK monster by default.
                if (Duel.BattlePhase != null && Duel.BattlePhase.CanMainPhaseTwo) return AI.ToMainPhase2();
                if (Duel.BattlePhase != null && Duel.BattlePhase.CanEndPhase) return AI.ToEndPhase();
            }
            return null;
        }

        // The Engine may offer only a subset of the public field (e.g. Dupe
        // Frog, attack protection or newly resolved continuous effects).
        // Never synthesize a target or reuse the old unvalidated target.
        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            if (attacker == null || legalTargets == null || legalTargets.Count == 0)
                return cancelable ? new List<ClientCard>() : null;

            bool reflector = IsLiveReflector(attacker);
            var ranked = legalTargets.Where(c => c != null)
                .OrderBy(c => BattleSelfLoss(attacker, c) >= Bot.LifePoints)
                .ThenByDescending(c => ActualOfferedAttackValue(attacker, c))
                .ThenBy(c => BattleSelfLoss(attacker, c))
                .ThenByDescending(c => ReferenceEquals(c, preferred))
                .ToList();

            ClientCard target = ranked.FirstOrDefault(c => !_attacksBlocked &&
                !NightmarePainActive() && BattleSelfLoss(attacker, c) < Bot.LifePoints &&
                (reflector ? OfferedReflectionDamage(attacker, c) > 0 || c.IsFacedown() :
                    ActualOfferedAttackValue(attacker, c) > 0));
            if (target == null && cancelable)
            {
                Logger.DebugWriteLine("[Mikanko] legal attack canceled: no profitable safe target for " + attacker.Id);
                return new List<ClientCard>();
            }
            // When cancellation is not permitted, select the least harmful
            // offered target. The engine is authoritative even if a local
            // prediction is stale. Prefer lower self-loss before damage.
            if (target == null)
                target = ranked.OrderBy(c => BattleSelfLoss(attacker, c))
                    .ThenByDescending(c => ActualOfferedAttackValue(attacker, c)).FirstOrDefault();
            if (target == null) return null;
            if (!ReferenceEquals(target, preferred))
                Logger.DebugWriteLine("[Mikanko] legal attack replanned: attacker=" + attacker.Id +
                    " preferred=" + (preferred == null ? 0 : preferred.Id) +
                    " selected=" + target.Id + " offered=" + legalTargets.Count);
            return new List<ClientCard> { target };
        }

        private int BattleSelfLoss(ClientCard attacker, ClientCard defender)
        {
            if (attacker == null || defender == null || !defender.IsFaceup()) return 0;
            int attack = Math.Max(0, attacker.Attack);
            int power = Math.Max(0, defender.IsAttack() ? defender.Attack : defender.Defense);
            if (IsYubelTarget(defender))
            {
                if (NightmarePainActive()) return Math.Max(attack, Math.Abs(power - attack));
                if (!defender.IsDisabled() && (defender.Id == 78371393 ||
                    defender.Id == 4779091 || defender.Id == 31764700)) return attack;
            }
            if (IsLiveReflector(attacker)) return 0;
            if ((HasLiveSword(defender) || HasLiveSword(attacker)) && defender.IsAttack())
                return Math.Abs(power - attack);
            return Math.Max(0, power - attack);
        }

        private int ActualOfferedAttackValue(ClientCard attacker, ClientCard defender)
        {
            if (attacker == null || defender == null || BattleSelfLoss(attacker, defender) >= Bot.LifePoints)
                return -100000;
            if (IsLiveReflector(attacker))
                return OfferedReflectionDamage(attacker, defender);
            if (!defender.IsFaceup() || IsYubelTarget(defender) && !defender.IsDisabled()) return 0;
            int power = defender.IsAttack() ? defender.Attack : defender.Defense;
            if (attacker.Attack <= power) return 0;
            // Positive value for defeating a smaller monster. Avoid taking
            // even nonlethal Sword damage if the trade is not worthwhile.
            int gain = defender.IsAttack() ? attacker.Attack - power : 0;
            int loss = BattleSelfLoss(attacker, defender);
            return loss > 0 ? gain - loss : 1 + gain;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            defenders = defenders.Where(IsPublicBattleTarget).ToList();
            if (IsLiveReflector(attacker))
            {
                ClientCard target = defenders.Where(c => c.IsFaceup() && ReflectedDamage(attacker, c) > 0)
                    .OrderByDescending(c => ReflectedDamage(attacker, c)).FirstOrDefault();
                if (target != null) return AI.Attack(attacker, target);
                ClientCard hidden = defenders.FirstOrDefault(c => c.IsFacedown());
                return hidden == null ? null : AI.Attack(attacker, hidden);
            }
            if (attacker.Attack <= 0 || _attacksBlocked || NightmarePainActive()) return null;
            // Ordinary bodies do not reflect. Never allow known lethal self-damage,
            // including the equal damage caused by either monster's Sword.
            var safe = defenders.Where(c =>
            {
                if (!c.IsFaceup()) return true;
                int power = c.IsAttack() ? c.Attack : c.Defense;
                int loss = Math.Max(0, power - attacker.Attack);
                if ((HasLiveSword(c) || HasLiveSword(attacker)) && c.IsAttack())
                    loss = Math.Abs(power - attacker.Attack);
                return loss < Bot.LifePoints;
            }).ToList();
            if (safe.Count == 0) return null;
            return base.OnSelectAttackTarget(attacker, safe);
        }

        private bool DivinerOhimeBridge()
        {
            return !_allSummonsLocked && !_extraDeckLocked && !_waterIgnitionAttempted &&
                !HasLiveCyberSlash() &&
                !HasReflector() && Bot.GetMonsters().Any(x => x.Id == CardId.Diviner && x.IsFaceup()) &&
                SanakiRecruitAvailable() && Bot.HasInDeck(CardId.Sanaki) &&
                (Bot.HasInDeck(CardId.WaterArabesque) || Bot.HasInHandOrInSpellZone(CardId.WaterArabesque)) &&
                (Bot.HasInDeck(CardId.FireDance) || Bot.HasInHandOrInSpellZone(CardId.FireDance)) &&
                FreeSpellSlots() >= 2;
        }

        private IEnumerable<ClientCard> OhimeSearchOrder(IEnumerable<ClientCard> cards)
        {
            bool hasArabesque = Bot.HasInHandOrInSpellZone(CardId.WaterArabesque);
            bool hasCeremony = Bot.HasInHandOrInSpellZone(CardId.GreatCeremony);
            bool hasNoble = Bot.HasInHandOrInSpellZone(CardId.NobleTwins);
            bool divinerBridge = DivinerOhimeBridge();
            return cards.OrderByDescending(c =>
                c.Id == CardId.NobleTwins && divinerBridge && !hasNoble &&
                    !Used(CardId.NobleTwins, 0) && !Used(CardId.NobleTwins, 1) ? 2800 :
                c.Id == CardId.WaterArabesque && divinerBridge && hasNoble && !hasArabesque ? 2600 :
                c.Id == CardId.GreatCeremony && _extraDeckLocked && !hasCeremony &&
                    !Bot.HasInMonstersZone(CardId.Ohime) ? 2500 :
                c.Id == CardId.GreatCeremony && !hasCeremony && !Bot.HasInMonstersZone(CardId.Ohime) &&
                    Bot.Hand.Count > 1 && (ProtectedControl() || Bot.HasInMonstersZone(CardId.Uzuhime) ||
                        !CanStartNobleAlone() && !hasNoble && !hasArabesque) ? 1500 :
                c.Id == CardId.NobleTwins && !hasNoble && !Used(CardId.NobleTwins, 0) &&
                    CanStartNobleAlone() ? 1800 :
                c.Id == CardId.NobleTwins && !hasNoble && !Used(CardId.NobleTwins, 0) && (Bot.GetMonsterCount() > 0 ||
                    Bot.HasInHand(CardId.Diviner) || Bot.Hand.Any(x => x.Id == CardId.Sanaki ||
                        x.Id == CardId.HaRe || x.Id == CardId.HuLi || x.Id == CardId.Nini)) ? 1300 :
                c.Id == CardId.WaterArabesque && !hasArabesque ? 1000 :
                c.Id == CardId.GreatCeremony && !hasCeremony ? 950 :
                c.Id == CardId.NobleTwins && !hasNoble ? 900 :
                c.Id == CardId.FireDance && Bot.Graveyard.Any(x => x.HasSetcode(MikankoSetcode) && x.IsMonster()) ? 850 :
                c.Id == CardId.Rivalry && !Bot.HasInHandOrInSpellZone(CardId.Rivalry) &&
                    Bot.HasInDeck(CardId.DoubleEdgedSword) &&
                    !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                    (Bot.HasInMonstersZone(CardId.Uzuhime) || ProtectedControl()) ? 1450 :
                c.Id == CardId.Rivalry ? 700 : c.Id == CardId.Mayowashidori ? 650 :
                c.Id == CardId.ReflectionRondo && Enemy.GetMonsterCount() > 0 ? 600 : 100);
        }

        private IEnumerable<ClientCard> EquipSearchOrder(IEnumerable<ClientCard> cards)
        {
            return cards.OrderByDescending(c =>
                c.Id == CardId.ReflectionRondo && Duel.Player == 1 && HasReflector() &&
                    Enemy.GetMonsters().Any(x => x.IsFaceup()) ? 1800 :
                c.Id == CardId.Ring && Duel.Player == 1 && Bot.GetMonsters().Any(x => x.EquipCards.Count > 0) ? 1700 :
                c.Id == CardId.DoubleEdgedSword && OwnBattleWindow() &&
                    !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                    BestDirectSwordGain() > 0 &&
                    DirectDamage() + BestDirectSwordGain() >= Enemy.LifePoints ? 3000 :
                c.Id == CardId.DoubleEdgedSword && OwnBattleWindow() && HasReflector() && !HasLiveBattleStopper() && !NightmarePainActive() &&
                    !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                    Enemy.GetMonsters().Any(x => x.IsFaceup() && x.IsAttack()) ? 2400 :
                c.Id == CardId.FireDance && !Bot.HasInMonstersZone(CardId.HuLi) &&
                    Bot.Hand.Concat(Bot.Graveyard).Any(x => x.Id == CardId.HuLi) &&
                    !Bot.HasInHandOrInSpellZone(CardId.FireDance) ? 2200 :
                // Once the Hu-Li recovery line is secured, Uzuhime should bank the
                // finishing equip for next turn, even against an empty enemy field.
                c.Id == CardId.WaterArabesque && Bot.GetMonsters().Any(x => x.Id == CardId.HuLi &&
                    x.EquipCards.Count == 0) && !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) ? 2300 :
                c.Id == CardId.WaterArabesque && !Bot.HasInMonstersZone(CardId.HuLi) &&
                    Bot.HasInHandOrInSpellZone(CardId.Promise) &&
                    !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) &&
                    !OwnBattleWindow() ? 2250 :
                c.Id == CardId.DoubleEdgedSword && Duel.Player == 0 &&
                    !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                    (Bot.HasInMonstersZone(CardId.Uzuhime) || ProtectedControl()) ? 2100 :
                c.Id == CardId.Mayowashidori && Bot.GetMonsters().Any(x => x.Id == CardId.Uzuhime &&
                    x.EquipCards.Count == 0) && !Bot.HasInHandOrInSpellZone(CardId.Mayowashidori) ? 1600 :
                c.Id == CardId.Ring && Bot.GetMonsters().Any(x => x.EquipCards.Count > 0) &&
                    !Bot.HasInHandOrInSpellZone(CardId.Ring) ? 1400 :
                c.Id == CardId.WaterArabesque && !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) ? 1100 :
                c.Id == CardId.Mayowashidori && Bot.Graveyard.Any(x => x.HasSetcode(MikankoSetcode) && x.IsMonster()) ? 950 :
                c.Id == CardId.ReflectionRondo && HasFaceUpMikanko() && Enemy.GetMonsterCount() > 0 ? 900 :
                c.Id == CardId.FireDance ? 800 : c.Id == CardId.DoubleEdgedSword ? 700 : 100);
        }

        private IEnumerable<ClientCard> NobleTwinsMillOrder(IEnumerable<ClientCard> cards)
        {
            bool solo = CanStartNobleAlone() && (!HasLiveEquipRemoval() || !Bot.HasInHand(CardId.Ohime));
            return cards.OrderByDescending(c =>
                HasLiveEquipRemoval() && Bot.HasInHand(CardId.Ohime) &&
                    Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) && c.Id == CardId.WaterArabesque &&
                    !Bot.Graveyard.Any(x => x.Id == CardId.WaterArabesque) ? 3100 :
                solo && c.Id == CardId.HaRe && !Bot.Graveyard.Any(x => x.Id == CardId.HaRe) ? 3000 :
                solo && c.Id == CardId.Sanaki && (Bot.Graveyard.Any(x => x.Id == CardId.HaRe) ||
                    Bot.HasInHand(CardId.HaRe)) ? 2700 :
                c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) &&
                    !Bot.Graveyard.Any(x => x.Id == CardId.HuLi) ? 1500 :
                c.Id == CardId.GreatCeremony ? 1000 :
                c.Id == CardId.Mayowashidori && Bot.Graveyard.Any(x => x.HasSetcode(MikankoSetcode) && x.IsMonster()) ? 950 :
                c.Id == CardId.FireDance && Bot.Graveyard.Any(x => x.HasSetcode(MikankoSetcode) && x.IsMonster()) ? 900 :
                100);
        }

        private IEnumerable<ClientCard> CeremonyMillOrder(IEnumerable<ClientCard> cards)
        {
            return cards.OrderByDescending(c =>
                // Ceremony mills Mikanko cards only, not Double-Edged Sword.
                c.Id == CardId.Sanaki && CeremonySanakiMillReady() ? 3000 :
                c.Id == CardId.Sanaki && Bot.GetMonsters().Any(NeedsEquipTrigger) &&
                    !Used(CardId.Sanaki, 2) ? 1600 :
                c.Id == CardId.Mayowashidori && Bot.Graveyard.Any(x => x.HasSetcode(MikankoSetcode) && x.IsMonster()) ? 1050 :
                c.Id == CardId.Mayowashidori ? 850 :
                c.Id == CardId.WaterArabesque && Bot.HasInMonstersZone(CardId.Ohime) ? 800 :
                c.Id == CardId.FireDance ? 100 : 200);
        }

        private IEnumerable<ClientCard> MikankoSetOrder(IEnumerable<ClientCard> cards)
        {
            bool summonOhime = Bot.HasInHand(CardId.Ohime) && !Bot.HasInMonstersZone(CardId.Ohime);
            return cards.OrderByDescending(c =>
                HasLiveEquipRemoval() && summonOhime && !Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) &&
                    c.Id == CardId.GreatCeremony ? 3100 :
                NobleOpening() && Bot.GetMonsterCount() == 0 && c.Id == CardId.FireDance &&
                    !Bot.HasInHandOrInSpellZone(CardId.FireDance) ? 3000 :
                NobleOpening() && Bot.GetMonsterCount() == 0 && c.Id == CardId.WaterArabesque &&
                    !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) &&
                    Bot.HasInHandOrInSpellZone(CardId.FireDance) ? 2800 :
                c.Id == CardId.FireDance && !Bot.HasInMonstersZone(CardId.HuLi) &&
                    Bot.Hand.Concat(Bot.Graveyard).Any(x => x.Id == CardId.HuLi) &&
                    !Bot.HasInHandOrInSpellZone(CardId.FireDance) &&
                    Bot.HasInMonstersZone(CardId.Uzuhime) ? 1800 :
                c.Id == CardId.Rivalry && ProtectedControl() && !Bot.HasInHandOrInSpellZone(CardId.Rivalry) ? 1700 :
                c.Id == CardId.WaterArabesque && (Bot.GetMonsterCount() > 0 || Enemy.GetMonsterCount() > 0) &&
                    !Bot.HasInHandOrInSpellZone(CardId.WaterArabesque) ? 1500 :
                c.Id == CardId.FireDance && Bot.Graveyard.Any(x => x.Id == CardId.HuLi) &&
                    !Bot.HasInHandOrInSpellZone(CardId.FireDance) ? 1400 :
                c.Id == CardId.GreatCeremony && summonOhime ? 1100 :
                c.Id == CardId.Rivalry ? 1000 : c.Id == CardId.FireDance ? 850 :
                c.Id == CardId.WaterArabesque ? 700 : c.Id == CardId.Mayowashidori ? 650 : 100);
        }

        private IEnumerable<ClientCard> MikankoSummonOrder(IEnumerable<ClientCard> cards)
        {
            return cards.OrderByDescending(c =>
                c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) ? 1500 :
                c.Id == CardId.Ohime && !Bot.HasInMonstersZone(CardId.Ohime) ? 1400 :
                c.Id == CardId.HaRe && !Used(CardId.HaRe, 0) ? 1300 :
                c.Id == CardId.Nini && !Bot.HasInMonstersZone(CardId.Nini) ? 1200 :
                c.Id == CardId.Sanaki && !Used(CardId.Sanaki, 1) ? 1100 : 100);
        }

        private IEnumerable<ClientCard> ArabesqueSummonOrder(IEnumerable<ClientCard> cards)
        {
            bool needEquip = !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) &&
                !Bot.Graveyard.Any(c => c.Id == CardId.DoubleEdgedSword);
            return cards.OrderByDescending(c =>
                c.Id == CardId.Sanaki && !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) ? 1500 :
                c.Id == CardId.HaRe && needEquip ? 1200 :
                c.Id == CardId.Sanaki && !Bot.HasInMonstersZone(CardId.Sanaki) ? 1100 :
                c.Id == CardId.HuLi && !Bot.HasInMonstersZone(CardId.HuLi) ? 1000 :
                c.Id == CardId.HaRe ? 900 : 100);
        }

        private IEnumerable<ClientCard> EquipTargetOrder(IEnumerable<ClientCard> cards, int equipId)
        {
            IEnumerable<ClientCard> enemies = cards.Where(c => c.Controller == 1 && c.IsFaceup());
            IEnumerable<ClientCard> own = cards.Where(c => c.Controller == 0 && c.IsFaceup());
            if (equipId == CardId.WaterArabesque && HasLiveCyberSlash())
            {
                List<ClientCard> safe = own.Concat(enemies).Where(c => !CyberSlashCanBounceWaterHost(c)).ToList();
                if (safe.Count > 0)
                    return safe.OrderByDescending(c => c.Controller == 1).ThenByDescending(ThreatScore)
                        .Concat(own).Concat(enemies).Distinct();
            }
            if (equipId == CardId.DoubleEdgedSword)
            {
                if (Enemy.GetMonsterCount() == 0 && OwnBattleWindow() &&
                    own.Any(CanReceiveDirectSword))
                    return own.OrderByDescending(SwordDirectGain)
                        .ThenByDescending(c => c.Id == CardId.Uzuhime).Concat(enemies);
                if (!HasReflector() && own.Any(c => NeedsEquipTrigger(c) && c.EquipCards.Count == 0))
                    return own.OrderByDescending(c => NeedsEquipTrigger(c) && c.EquipCards.Count == 0)
                        .ThenByDescending(c => c.Id == CardId.Nini)
                        .ThenByDescending(c => c.Id == CardId.HuLi).Concat(enemies);
                return enemies.OrderByDescending(IsPublicBattleTarget).ThenByDescending(c => c.IsAttack())
                    .ThenBy(c => SwordEscapeRisk(c)).ThenByDescending(SwordEnemyHit)
                    .ThenByDescending(c => c.Attack).ThenByDescending(ThreatScore)
                    .Concat(own.OrderByDescending(c => IsLiveReflector(c)));
            }
            if (equipId == CardId.WaterArabesque && !_allSummonsLocked && !_waterIgnitionAttempted &&
                HasLiveBattleStopper() && enemies.Any(IsLiveBattleStopper))
                return enemies.OrderByDescending(IsLiveBattleStopper).ThenByDescending(ThreatScore).Concat(own);
            if (equipId == CardId.WaterArabesque && _allSummonsLocked)
                return own.OrderByDescending(c => c.Id == CardId.TyPhon && c.EquipCards.Count == 0)
                    .Concat(enemies);
            if (equipId == CardId.WaterArabesque && WaterSwordRouteAvailable())
            {
                var expendable = own.Where(c => !c.IsDisabled() && c.Id != CardId.HuLi &&
                    c.Id != CardId.Ohime && c.Id != CardId.Uzuhime &&
                    !c.EquipCards.Any(e => e.Id == CardId.Ring))
                    .OrderBy(c => MaterialCost(c)).ToList();
                if (expendable.Count > 0)
                    return expendable.Concat(own).Concat(enemies).Distinct();
                // If Water must bounce an opponent's monster, choose the one
                // whose removal still leaves a profitable Sword attack target.
                var removable = enemies.Where(c => enemies.Any(other => other != c &&
                    other.IsAttack() && 2L * (Math.Max(0, other.Attack) + 2000) >= Enemy.LifePoints))
                    .OrderByDescending(ThreatScore).ToList();
                if (removable.Count > 0)
                    return removable.Concat(own).Concat(enemies).Distinct();
            }
            if (equipId == CardId.WaterArabesque && NobleOpening())
            {
                ClientCard hu = own.FirstOrDefault(c => c.Id == CardId.HuLi && c.EquipCards.Count == 0);
                if (hu != null && Bot.HasInMonstersZone(CardId.Sanaki))
                    return own.OrderByDescending(c => c == hu).Concat(enemies);
                ClientCard ha = own.FirstOrDefault(c => c.Id == CardId.HaRe);
                if (ha != null && !Bot.HasInMonstersZone(CardId.Sanaki))
                    return own.OrderByDescending(c => c == ha).Concat(enemies);
            }
            if (equipId == CardId.WaterArabesque && Bot.HasInMonstersZone(CardId.HaRe) &&
                Bot.HasInMonstersZone(CardId.Sanaki) && own.Any(c => c.Id == CardId.HaRe && c.EquipCards.Count == 0))
                return own.OrderByDescending(c => c.Id == CardId.HaRe).Concat(enemies.OrderByDescending(ThreatScore));
            if (equipId == CardId.WaterArabesque && !_waterIgnitionAttempted && Bot.HasInMonstersZone(CardId.Diviner))
                return own.OrderByDescending(c => c.Id == CardId.Diviner).Concat(enemies.OrderByDescending(ThreatScore));
            if (equipId == CardId.WaterArabesque && !ProtectedControl() &&
                !Bot.HasInMonstersZone(CardId.Sanaki) && !Used(CardId.Sanaki, 1) &&
                Bot.HasInDeck(CardId.Sanaki) && own.Any(c => c.Id == CardId.HaRe && c.EquipCards.Count > 0))
                return own.OrderByDescending(c => c.Id == CardId.HaRe).Concat(enemies.OrderByDescending(ThreatScore));
            if (equipId == CardId.ReflectionRondo)
                return enemies.OrderByDescending(RondoTargetSafe).ThenByDescending(ThreatScore).Concat(own);
            if (equipId == CardId.WaterArabesque)
                return own.Where(c => c.Id == CardId.Sanaki && c.EquipCards.Count == 0 && !Used(CardId.Sanaki, 1))
                    .Concat(own.Where(c => c.Id == CardId.HaRe && c.EquipCards.Count == 0 && !Used(CardId.HaRe, 0)))
                    .Concat(enemies.Where(c => c.IsFloodgate() || c.IsMonsterDangerous()).OrderByDescending(ThreatScore))
                    .Concat(own.OrderByDescending(c => c.EquipCards.Count == 0 && c.Id == CardId.HuLi)
                        .ThenByDescending(c => c.EquipCards.Count == 0 && c.Id == CardId.Nini)
                        .ThenBy(c => MaterialCost(c))).Concat(enemies.OrderByDescending(ThreatScore)).Distinct();
            if (equipId == CardId.Ring)
                return own.OrderByDescending(c => c.EquipCards.Count > 0)
                    .ThenByDescending(c => c.Id == CardId.HuLi).Concat(enemies);
            if (equipId == CardId.Mayowashidori)
                return own.OrderByDescending(c => NibiruSafeStop() && c.Id == CardId.HaRe &&
                    c.EquipCards.Count == 0)
                    .ThenByDescending(c => NeedsEquipTrigger(c) && c.EquipCards.Count == 0)
                    .ThenByDescending(c => c.Id == CardId.Sanaki && !Used(CardId.Sanaki, 1))
                    .ThenByDescending(c => c.Id == CardId.HuLi).Concat(enemies);
            if (equipId == CardId.Sanaki)
                return own.OrderByDescending(c =>
                    c.Id == CardId.Sanaki && !HasReflector() && SanakiRecruitAvailable() &&
                        !c.IsDisabled() ? 7 :
                    c.Id == CardId.HuLi && c.EquipCards.Count == 0 ? 6 :
                    c.Id == CardId.Nini && c.EquipCards.Count == 0 ? 5 :
                    c.Id == CardId.Sanaki && !Used(CardId.Sanaki, 1) ? 4 :
                    c.Id == CardId.HaRe && c.EquipCards.Count == 0 ? 3 :
                    c.Id == CardId.HuLi && !Used(CardId.HuLi, 0) ? 2 :
                    c.Id == CardId.HaRe && !Used(CardId.HaRe, 0) ? 1 : 0)
                    .Concat(enemies.OrderByDescending(ThreatScore));
            return own.OrderByDescending(c => c.Id == CardId.Uzuhime && c.EquipCards.Count == 0)
                .ThenByDescending(c => c.Id == CardId.HuLi && c.EquipCards.Count == 0)
                .ThenByDescending(c => c.Id == CardId.HaRe && c.EquipCards.Count == 0)
                .ThenByDescending(IsLiveReflector)
                .Concat(enemies.OrderByDescending(ThreatScore));
        }

        private IEnumerable<ClientCard> ThrustSearchOrder(IEnumerable<ClientCard> cards)
        {
            return cards.OrderByDescending(c =>
                c.Id == CardId.FeatherDuster && Enemy.GetSpellCount() >= 2 ? 1200 :
                c.Id == CardId.LightningStorm && Enemy.GetMonsterCount() + Enemy.GetSpellCount() >= 2 ? 1150 :
                c.Id == CardId.TripleTacticsTalent ? 1050 :
                c.Id == CardId.PreparationOfRites && !Bot.HasInHand(CardId.Ohime) ? 1000 :
                c.Id == CardId.HiddenArmory ? 900 : c.Id == CardId.NobleTwins ? 850 : 100);
        }

        private int PreferredEquipId(IEnumerable<ClientCard> cards)
        {
            // Ohime equips only; it does not resolve Fire Dance's revival.
            var useful = cards.Where(c => FreeSpellSlots() > 0 &&
                (c.Id == CardId.DoubleEdgedSword && OwnBattleWindow() && !HoldRiskySword() &&
                    (BestDirectSwordGain() > 0 ||
                     Enemy.GetMonsters().Any(e => e.IsFaceup() && e.IsAttack()) && HasReflector()) ||
                 c.Id == CardId.ReflectionRondo && Duel.Player == 1 &&
                    RondoControlUseful() && CanSpendOptionalEquipSlot(1) && HasFaceUpMikanko() ||
                 c.Id == CardId.Ring && CanSpendOptionalEquipSlot(1) && !Bot.HasInHandOrInSpellZone(CardId.Ring) &&
                    Bot.GetMonsters().Any(e => e.EquipCards.Count > 0) ||
                 FreeSpellSlots() >= 2 && Bot.GetMonsters().Any(e => e.IsFaceup() &&
                    (e.Id == CardId.HuLi || e.Id == CardId.HaRe || e.Id == CardId.Nini ||
                     e.Id == CardId.Sanaki || e.Id == CardId.Uzuhime || e.Id == CardId.Ohime) &&
                    e.EquipCards.Count == 0) &&
                    (c.Id == CardId.WaterArabesque || c.Id == CardId.Mayowashidori)));
            ClientCard preferred = EquipSearchOrder(useful).FirstOrDefault();
            return preferred == null ? 0 : preferred.Id;
        }

        private int PreferredEquipIdFromDeck()
        {
            if (!HasReflector() && HasFaceUpMikanko() &&
                Bot.GetMonsters().Any(c => c.EquipCards.Count == 0 && NeedsEquipTrigger(c)))
            {
                if (Bot.HasInDeck(CardId.WaterArabesque)) return CardId.WaterArabesque;
                if (Bot.HasInDeck(CardId.Mayowashidori)) return CardId.Mayowashidori;
                if (Bot.HasInDeck(CardId.DoubleEdgedSword)) return CardId.DoubleEdgedSword;
            }
            if (Duel.Player == 1 && HasFaceUpMikanko() && RondoControlUseful() && CanSpendOptionalEquipSlot(1) &&
                Bot.HasInDeck(CardId.ReflectionRondo) && !Bot.HasInHandOrInSpellZone(CardId.ReflectionRondo))
                return CardId.ReflectionRondo;
            if (Duel.Player == 1 && CanSpendOptionalEquipSlot(1) && Bot.GetMonsters().Any(c => c.EquipCards.Count > 0) &&
                Bot.HasInDeck(CardId.Ring) && !Bot.HasInHandOrInSpellZone(CardId.Ring))
                return CardId.Ring;
            if (OwnBattleWindow() && !HoldRiskySword() &&
                (BestDirectSwordGain() > 0 ||
                 HasReflector() && Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack())) &&
                !Bot.HasInHandOrInSpellZone(CardId.DoubleEdgedSword) && Bot.HasInDeck(CardId.DoubleEdgedSword))
                return CardId.DoubleEdgedSword;
            if (Enemy.GetMonsterCount() > 0 && Bot.HasInDeck(CardId.WaterArabesque))
                return CardId.WaterArabesque;
            if (HasFaceUpMikanko() && RondoControlUseful() && CanSpendOptionalEquipSlot(1) && Bot.HasInDeck(CardId.ReflectionRondo))
                return CardId.ReflectionRondo;
            if (Bot.HasInDeck(CardId.Mayowashidori))
                return CardId.Mayowashidori;
            return CardId.FireDance;
        }

        private int DiscardCost(ClientCard card)
        {
            if (card == null) return 10000;
            if (card.Id == CardId.NobleTwins && Bot.Hand.Count(c => c.Id == CardId.NobleTwins) == 1)
                return !Used(CardId.NobleTwins, 0) && !Used(CardId.NobleTwins, 1) ? 300 : 80;
            if (card.Id == CardId.Diviner && Bot.Hand.Count(c => c.Id == CardId.Diviner) == 1 &&
                !Bot.HasInMonstersZone(CardId.Uzuhime))
                return DivinerMillPayoff() || HasUnusedWaterStarter() && !_extraDeckLocked ? 145 : 35;
            if (card.Id == CardId.FireDance && Bot.Graveyard.Any(c => c.Id == CardId.HuLi) &&
                Bot.Hand.Count(c => c.Id == CardId.FireDance) == 1) return 140;
            if (card.Id == CardId.Sanaki && CeremonySanakiStartAvailable() &&
                Bot.HasInHandOrInSpellZone(CardId.GreatCeremony) &&
                Bot.Hand.Count(c => c.Id == CardId.Sanaki) == 1) return 230;
            if (card.Id == CardId.HaRe || card.Id == CardId.HuLi || card.Id == CardId.Sanaki)
                return Bot.Hand.Count(c => c.Id == card.Id) > 1 ? 25 : 100;
            if (card.Id == CardId.Ash || card.Id == CardId.CalledBy || card.Id == CardId.Spiritwalk) return 120;
            if (card.Id == CardId.GreatCeremony)
                return Bot.HasInHand(CardId.Ohime) && !Bot.HasInMonstersZone(CardId.Ohime) &&
                    Bot.Hand.Count(c => c.Id == CardId.GreatCeremony) == 1 ? 290 : 0;
            if (card.Id == CardId.Mayowashidori) return 5;
            if (card.Id == CardId.NobleTwins) return 10;
            if (card.Id == CardId.FireDance)
                return !Used(CardId.FireDance, 0) && Bot.Hand.Count(c => c.Id == CardId.FireDance) == 1 &&
                    (!HasReflector() || !Bot.HasInMonstersZone(CardId.HuLi)) ? 170 : 15;
            if (card.Id == CardId.PreparationOfRites && Bot.HasInHand(CardId.Ohime)) return 20;
            if (card.Id == CardId.PotOfSloth) return 25;
            if (card.Id == CardId.TripleTacticsThrust || card.Id == CardId.TripleTacticsTalent) return 30;
            if (card.Id == CardId.LightningStorm || card.Id == CardId.FeatherDuster) return Enemy.GetSpellCount() == 0 ? 35 : 90;
            if (card.Id == CardId.Nibiru || card.Id == CardId.MaxxC) return Duel.Player == 0 ? 40 : 120;
            if (card.Id == CardId.Ohime) return Bot.Hand.Count(c => c.Id == CardId.Ohime) > 1 ? 45 :
                Bot.Hand.Count == 2 && Bot.HasInHand(CardId.NobleTwins) && !HasReflector() ? 50 : 180;
            if (card.Id == CardId.ReflectionRondo && RondoBridgeAvailable() && !HasReflector()) return 190;
            if (card.Id == CardId.DoubleEdgedSword) return 250;
            if (card.Id == CardId.Promise) return HasReflector() ? 75 : 130;
            if (card.Id == CardId.Maximus && _extraDeckLocked &&
                _resolvedThisTurn.Any(x => x.StartsWith(CardId.Maximus + ":"))) return 25;
            if (card.Id == CardId.WaterArabesque) return 110;
            return 60;
        }

        private int MaterialCost(ClientCard card)
        {
            if (card == null) return 10000;
            if (card.Controller == 1) return -1000 - ThreatScore(card);
            int equipLoss = card.EquipCards.Count * 150 +
                card.EquipCards.Count(e => e.Id == CardId.Ring) * 1000;
            if (card.Id == CardId.HuLi) return 2000 + equipLoss;
            if (card.Id == CardId.Ohime || card.Id == CardId.Uzuhime ||
                card.Id == CardId.LittleKnight || card.Id == CardId.Zeus)
                return 1500 + equipLoss + card.Overlays.Count * 100;
            if (card.Id == CardId.Nini) return 100 + equipLoss + (IsLiveReflector(card) ? 1000 : 0);
            if (card.Id == CardId.Sanaki) return equipLoss + (Used(CardId.Sanaki, 1) ? 0 : 60);
            if (card.Id == CardId.HaRe) return 10 + equipLoss + (Used(CardId.HaRe, 0) ? 0 : 80);
            return 50 + Math.Max(0, card.Attack / 200) + equipLoss;
        }

        private int SanakiReturnCost(ClientCard card)
        {
            if (card == null) return 10000;
            if (FreeSpellSlots() <= 1 && IsRecyclableEquip(card)) return -1000;
            if (card.Id == CardId.WaterArabesque) return 0;
            if (card.Id == CardId.FireDance || card.Id == CardId.Mayowashidori) return 1500;
            if (card.Id == CardId.Rivalry) return 10;
            if (card.Id == CardId.Sanaki) return 20;
            return 100;
        }

        private int ThreatScore(ClientCard card)
        {
            if (card == null) return 0;
            HashSet<int> negated = new HashSet<int>(Duel.NegatedChainIndexList.Select(i => i - 1));
            OpponentThreat assessment = _opponent.Assess(card, Duel.CurrentChainInfo, negated,
                card.IsDisabled(), Duel.Player == card.Controller);
            int score = (int)Math.Round(assessment.Removal * 100);
            if (IsLiveBattleStopper(card)) score += 9000;
            if (card.Controller == 1 && card.Id == 65261141 && NightmarePainActive()) score += 12000;
            if (card.IsFloodgate()) score += 5000;
            if (card.IsMonsterDangerous()) score += 3000;
            if (card.IsMonsterInvincible()) score += 2000;
            if (card.IsFaceup()) score += Math.Max(0, card.Attack) / 2;
            return score;
        }

        private int BestThreatScore()
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Select(ThreatScore).DefaultIfEmpty(0).Max();
        }

        private static bool IsKaijuId(int id)
        {
            return id == CardId.Jizukiru || id == CardId.ThunderKing;
        }

        private bool EnemyHasKaiju()
        {
            return Enemy.GetMonsters().Any(c => IsKaijuId(c.Id));
        }

        private static bool IsReflectorId(int id)
        {
            return id == CardId.HaRe || id == CardId.HuLi || id == CardId.Nini || id == CardId.Ohime || id == CardId.Uzuhime;
        }

        private bool IsLiveReflector(ClientCard card)
        {
            if (card == null || card.Controller != 0 || !card.IsFaceup() || card.IsDisabled())
                return false;
            if (card.Id == CardId.Ohime || card.Id == CardId.Uzuhime)
                return true;
            return (card.Id == CardId.HaRe || card.Id == CardId.HuLi || card.Id == CardId.Nini) && card.EquipCards.Count > 0;
        }

        private bool HasReflector()
        {
            return Bot.GetMonsters().Any(IsLiveReflector);
        }

        private bool OwnMikankoInHandOrGrave()
        {
            return Bot.Hand.Concat(Bot.Graveyard).Any(c => c.IsMonster() && c.HasSetcode(MikankoSetcode));
        }

        private int ProjectedBattleDamage(ClientCard defender)
        {
            if (defender == null || !defender.IsFaceup())
                return 0;
            int power = defender.IsAttack() ? Math.Max(0, defender.Attack) : Math.Max(0, defender.Defense);
            bool doubleEdged = defender.EquipCards.Any(c => c.Id == CardId.DoubleEdgedSword && !c.IsDisabled());
            return power * (doubleEdged ? 2 : 1);
        }

        private int ReflectedDamage(ClientCard attacker, ClientCard defender)
        {
            return IsPublicBattleTarget(defender) ? OfferedReflectionDamage(attacker, defender) : 0;
        }

        private int OfferedReflectionDamage(ClientCard attacker, ClientCard defender)
        {
            if (!IsLiveReflector(attacker) || defender == null || !defender.IsFaceup()) return 0;
            // Yubel's own battle-damage prevention and Nightmare Pain's
            // reflection are not ordinary ATK/DEF comparisons.
            if (IsYubelTarget(defender) && (NightmarePainActive() ||
                !defender.IsDisabled() && (defender.Id == 78371393 ||
                    defender.Id == 4779091 || defender.Id == 31764700 || defender.Id == 90829280)))
                return 0;
            // Attacking a Defense Position monster does not inflict ordinary battle
            // damage on the defender's controller; the attacker can reflect its shortfall.
            int power = defender.IsAttack() ? defender.Attack : defender.Defense;
            int difference = Math.Max(0, power - Math.Max(0, attacker.Attack));
            bool sword = defender.EquipCards.Any(e => e.Id == CardId.DoubleEdgedSword && !e.IsDisabled()) ||
                attacker.EquipCards.Any(e => e.Id == CardId.DoubleEdgedSword && !e.IsDisabled());
            return difference * (sword ? 2 : 1);
        }

        private int EstimatedReflectionDamage()
        {
            // Current-turn damage is not available after a resolved attack
            // prohibition or once our Battle Phase has already ended.
            if (_attacksBlocked || Duel.Player == 0 && Duel.Phase == DuelPhase.Main2) return 0;
            if (Duel.Player == 0 && (HasLiveBattleStopper() || NightmarePainActive())) return 0;
            return RawReflectionDamage();
        }

        private int RawReflectionDamage()
        {
            var defenders = Enemy.GetMonsters().Where(c => c.IsFaceup()).ToList();
            if (defenders.Count == 0) return 0;
            return Bot.GetMonsters().Where(c => IsLiveReflector(c) && c.IsAttack()).Sum(c =>
                defenders.Max(d => ReflectedDamage(c, d)) *
                (c.Id == CardId.Uzuhime ? 1 + c.Overlays.Count : 1));
        }

        private bool MonsterRepos()
        {
            if (IsReflectorId(Card.Id))
                return Card.IsDefense() && (IsLiveReflector(Card) ||
                    Bot.Hand.Any(c => c.HasType(CardType.Equip)));
            if (Card.Id == CardId.Maximus)
            {
                bool directFinish = OwnBattleWindow() && Enemy.GetMonsterCount() == 0 &&
                    DirectDamage() < Enemy.LifePoints &&
                    DirectDamage() + Math.Max(0, Card.Attack) >= Enemy.LifePoints;
                return directFinish ? Card.IsDefense() :
                    Card.IsAttack() && (!OwnBattleWindow() || Enemy.GetMonsters().Any());
            }
            if (Card.Id == CardId.Sanaki || Card.Id == CardId.Diviner)
                return Card.IsAttack() && (!OwnBattleWindow() ||
                    Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && c.Attack > Card.Attack));
            return DefaultMonsterRepos();
        }

        private void ValidateDeckListOnce()
        {
            if (_deckValidated)
                return;
            _deckValidated = true;
            List<string> drift = new List<string>();
            foreach (KeyValuePair<int, int> entry in MainDeckList)
            {
                int visible = Bot.GetCardCountInDeck(entry.Key) +
                    Bot.Hand.Count(c => c.Id == entry.Key) +
                    Bot.GetMonsters().Count(c => c.Id == entry.Key) +
                    Bot.GetSpells().Count(c => c.Id == entry.Key) +
                    Bot.Graveyard.Count(c => c.Id == entry.Key) +
                    Bot.Banished.Count(c => c.Id == entry.Key);
                if (visible != entry.Value)
                    drift.Add(entry.Key + " expected=" + entry.Value + " observed=" + visible);
            }
            foreach (KeyValuePair<int, int> entry in ExtraDeckList)
            {
                int visible = Bot.ExtraDeck.Count(c => c.Id == entry.Key);
                if (visible != entry.Value)
                    drift.Add("extra " + entry.Key + " expected=" + entry.Value + " observed=" + visible);
            }
            Logger.DebugWriteLine("[Mikanko] deck validation main=" + MainDeckList.Values.Sum() +
                " extra=" + ExtraDeckList.Values.Sum() + " drift=" +
                (drift.Count == 0 ? "none" : string.Join("; ", drift)));
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            _lastCoverageKey = null;
            base.OnSelectChain(cards);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            _opponent.Observe(Duel.CurrentChainInfo);
            if (player == 1 && card != null)
            {
                ChainInfo chain = Duel.CurrentChainInfo.LastOrDefault();
                if (card.Id == CardId.Nibiru ||
                    card.Id == CardId.PhoenixEnforcer && card.Location == CardLocation.MonsterZone &&
                        chain != null && EffectIndex(card.Id, chain.ActivateDescription) != 1 ||
                    card.Location == CardLocation.MonsterZone && card.Id == 95515789 ||
                    card.Id == CardId.LittleKnight && chain != null &&
                        EffectIndex(card.Id, chain.ActivateDescription) == 1)
                    _enemyFieldEffectsThisTurn.Add(card.Id);
                if (card.Location == CardLocation.MonsterZone && card.IsCode(CardId.CyberSlash))
                    _enemyFieldEffectsThisTurn.Add(CardId.CyberSlash);
            }
            _acceptedId = 0;
            _acceptedDescription = -1;
            _lastCoverageKey = null;
            base.OnChaining(player, card);
        }

        public override void OnChainSolved(int chainIndex)
        {
            bool negated = Duel.NegatedChainIndexList.Contains(chainIndex);
            _opponent.Solved(Duel.CurrentChainInfo, chainIndex, negated);
            ChainInfo info = Duel.GetCurrentSolvingChainInfo();
            if (info != null && !negated)
            {
                if (info.ActivatePlayer == 0)
                {
                    int effect = EffectIndex(info.ActivateId, info.ActivateDescription);
                    _resolvedThisTurn.Add(info.ActivateId + ":" + effect);
                    if (info.ActivateId == CardId.Nadir ||
                        info.ActivateId == CardId.Maximus && info.ActivateLocation == CardLocation.MonsterZone)
                    {
                        _extraDeckLocked = true;
                        Logger.DebugWriteLine("[Mikanko] restriction=all Extra Deck summons locked until end of turn");
                    }
                    if (info.ActivateId == CardId.NobleTwins && info.ActivateLocation != CardLocation.Grave ||
                        info.ActivateId == CardId.Sanaki && info.ActivateLocation == CardLocation.MonsterZone &&
                        (effect == 1 || effect < 0))
                        _mikankoExtraOnly = true;
                }
                else if (info.ActivateId == CardId.MaxxC)
                    _opponentMaxxCResolved = true;
                else if (info.ActivateId == 21123811 && Duel.Player == 0 &&
                    EffectIndex(info.ActivateId, info.ActivateDescription) == 2)
                {
                    _attacksBlocked = true;
                    Logger.DebugWriteLine("[Mikanko] restriction=Cosmic Blazar skipped Battle; replan remaining Main Phase");
                }
                else if (info.ActivateId == CardId.ThreateningRoar && Duel.Player == 0)
                {
                    _attacksBlocked = true;
                    Logger.DebugWriteLine("[Mikanko] restriction=Threatening Roar prevents attack declarations this turn");
                }
                if (info.ActivatePlayer == 0 && info.ActivateId == CardId.Uzuhime &&
                    (EffectIndex(info.ActivateId, info.ActivateDescription) == 2 ||
                     EffectIndex(info.ActivateId, info.ActivateDescription) < 0 &&
                     Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2))
                    _repeatAttacker = info.RelatedCard;
            }
            _lastCoverageKey = null;
            base.OnChainSolved(chainIndex);
        }

        public override void OnChainEnd()
        {
            _opponent.Observe(Duel.CurrentChainInfo);
            _opponent.EndChain();
            _acceptedId = 0;
            _acceptedDescription = -1;
            _selectedEquipId = 0;
            _plannedNobleSet = 0;
            _lastCoverageKey = null;
            base.OnChainEnd();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            _opponent.Observe(Duel.CurrentChainInfo);
            if (previousLocation != currentLocation)
                _opponent.ResetInstance(card);
            _lastCoverageKey = null;
            _evaluatedMain = null;
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        public override void OnSpSummoned()
        {
            _ownSummonsThisTurn += Duel.LastSummonedCards.Count(c => c.Controller == 0);
            if (_tyPhonSummonPending && Bot.HasInMonstersZone(CardId.TyPhon))
            {
                // In this list TY-PHON is summoned via its alternate Xyz procedure.
                _allSummonsLocked = true;
                Logger.DebugWriteLine("[Mikanko] restriction=TY-PHON locks Normal/Special Summons for this turn");
            }
            _tyPhonSummonPending = false;
            _acceptedId = 0;
            _acceptedDescription = -1;
            _lastCoverageKey = null;
            base.OnSpSummoned();
        }

        public override void OnSummoning()
        {
            // The protocol exposes the normal-summon attempt, not a separate
            // executor success callback. Count it conservatively for Nibiru.
            _ownSummonsThisTurn += Duel.SummoningCards.Count(c => c.Controller == 0);
            _acceptedId = 0;
            _acceptedDescription = -1;
            _lastCoverageKey = null;
            base.OnSummoning();
        }

        public override void OnNewPhase()
        {
            _acceptedId = 0;
            _acceptedDescription = -1;
            _lastCoverageKey = null;
            base.OnNewPhase();
        }

        public override void OnNewTurn()
        {
            _opponent.NewTurn();
            _ownSummonsThisTurn = 0;
            _enemyFieldEffectsThisTurn.Clear();
            _opponentMaxxCResolved = false;
            _nobleStarter = false;
            _nobleMillId = 0;
            _plannedNobleSet = 0;
            _normalCommitted = false;
            _armoryNormalLock = false;
            _evaluatedMain = null;
            _mainOhime = null;
            _mainNoble = null;
            _mainNobleEvaluated = false;
            _extraDeckLocked = false;
            _mikankoExtraOnly = false;
            _waterIgnitionAttempted = false;
            _tyPhonSummonPending = false;
            _allSummonsLocked = false;
            _attacksBlocked = false;
            _repeatAttacker = null;
            _routeLog = null;
            _acceptedThisTurn.Clear();
            _resolvedThisTurn.Clear();
            _acceptedId = 0;
            _acceptedDescription = -1;
            _selectedEquipId = 0;
            _lastCoverageKey = null;
            base.OnNewTurn();
        }
    }
}

// Deck-local copy of the public-state threat model used by the tested Mikanko revision.
namespace WindBot.Game.AI.Decks.MikankoSupport
{
    [Flags]
    internal enum OpponentOutcome
    {
        None = 0, Search = 1, Summon = 2, Send = 4, Destroy = 8,
        Negate = 16, Control = 32, Set = 64, Recover = 128, Draw = 256
    }

    [Flags]
    internal enum OpponentResponse { None = 0, FieldMonster = 1, HandGraveMonster = 2, Spell = 4, ConditionalFieldMonster = 8 }
    internal enum OpponentWindow { Activation, Ignition, Quick, Summoned, Destroyed }
    internal enum OpponentLimit { NameTurn, InstanceTurn, UnknownActivation, None }

    // Reviewed semantics, not card-name priorities. Weights below are shared outcome
    // utilities, not probabilities or a prediction of private resources/legal offers.
    internal sealed class OpponentEffect
    {
        public int CardId, Offset, Group, RequiredOverlay;
        public string Name;
        public CardLocation Location;
        public OpponentWindow Window;
        public OpponentLimit Limit = OpponentLimit.NameTurn;
        public OpponentOutcome Outcome;
        public OpponentResponse RespondsTo;
        public bool RequiresFaceup, HiddenCost, OverlayCost, OnePerChain;
        public double Units = 1;

        public double Utility
        {
            get
            {
                double value = 0;
                if ((Outcome & (OpponentOutcome.Search | OpponentOutcome.Draw | OpponentOutcome.Recover | OpponentOutcome.Set)) != 0) value += 8;
                if ((Outcome & OpponentOutcome.Summon) != 0) value += 10;
                if ((Outcome & OpponentOutcome.Send) != 0) value += 8;
                if ((Outcome & (OpponentOutcome.Destroy | OpponentOutcome.Negate)) != 0) value += 12;
                if ((Outcome & OpponentOutcome.Control) != 0) value += 18;
                return value * Units;
            }
        }
    }

    internal sealed class OpponentEffectUse
    {
        public int Activated, Resolved, NegatedOrDisabled, Unidentified;
        // Protocol currently combines activation-negated and effect-disabled. An
        // activation-only oath's remaining availability cannot always be established.
        public bool ConsumptionUncertain;
    }

    internal sealed class OpponentThreat
    {
        public double Body, Future, PreventedResolution, DestructionBenefit, NegateNow;
        public bool Supported;
        public readonly List<string> Effects = new List<string>();
        public double Removal { get { return Body + Future + PreventedResolution - DestructionBenefit; } }
        public string Explain()
        {
            return "body=" + Body.ToString("0.0") + " future=" + Future.ToString("0.0") +
                " prevents-resolution=" + PreventedResolution.ToString("0.0") +
                " destruction-followup=" + DestructionBenefit.ToString("0.0") +
                " negate-now=" + NegateNow.ToString("0.0") + " confidence=" +
                (Supported ? "reviewed-semantics/conditional-resources" : "unknown-effect/bounded-reserve") +
                " effects=[" + string.Join(";", Effects.Take(6)) + "]";
        }
    }

    internal sealed class OpponentAwareness
    {
        private sealed class Entry
        {
            public OpponentEffect Effect;
            public OpponentEffectUse Use;
            public bool Finished;
        }

        private readonly List<OpponentEffect> _effects;
        private readonly Dictionary<string, OpponentEffectUse> _usage = new Dictionary<string, OpponentEffectUse>();
        private readonly Dictionary<ClientCard, int> _instances = new Dictionary<ClientCard, int>();
        private readonly Dictionary<ChainInfo, Entry> _links = new Dictionary<ChainInfo, Entry>();
        private int _serial;

        public OpponentAwareness(IEnumerable<OpponentEffect> effects = null)
        {
            _effects = (effects ?? VerifiedEffects()).ToList();
        }

        public void NewTurn()
        {
            _usage.Clear(); _links.Clear(); _instances.Clear(); _serial = 0;
        }

        public void ResetInstance(ClientCard card)
        {
            if (card != null) _instances.Remove(card);
        }

        private string Key(OpponentEffect effect, ClientCard card, int player)
        {
            int instance = 0;
            if (effect.Limit == OpponentLimit.InstanceTurn && card != null && !_instances.TryGetValue(card, out instance))
            { instance = ++_serial; _instances[card] = instance; }
            return player + ":" + effect.CardId + ":" + effect.Group + ":" + instance;
        }

        public OpponentEffectUse Usage(OpponentEffect effect, ClientCard card, int player)
        {
            OpponentEffectUse result;
            return _usage.TryGetValue(Key(effect, card, player), out result) ? result : new OpponentEffectUse();
        }

        public OpponentEffect Identify(ChainInfo link)
        {
            List<OpponentEffect> candidates = _effects.Where(e => e.CardId == link.ActivateId &&
                (e.Location & link.ActivateLocation) != 0).ToList();
            OpponentEffect exact = candidates.FirstOrDefault(e => link.ActivateDescription == e.CardId * 16 + e.Offset);
            if (exact != null) return exact;
            // 0/-1 carry no effect identity. Infer only if the location is unambiguous.
            return (link.ActivateDescription == 0 || link.ActivateDescription == -1) && candidates.Count == 1 ? candidates[0] : null;
        }

        public void Observe(IList<ChainInfo> chain)
        {
            foreach (ChainInfo link in chain)
            {
                if (_links.ContainsKey(link)) continue;
                OpponentEffect effect = Identify(link);
                Entry entry = new Entry { Effect = effect };
                if (effect != null)
                {
                    string key = Key(effect, link.RelatedCard, link.ActivatePlayer);
                    if (!_usage.TryGetValue(key, out entry.Use)) _usage[key] = entry.Use = new OpponentEffectUse();
                    entry.Use.Activated++;
                }
                else if (link.ActivateDescription == 0 || link.ActivateDescription == -1)
                {
                    // An ambiguous notification is evidence of activity, not proof
                    // that every mode was used (nor that every mode remains unused).
                    foreach (OpponentEffect candidate in _effects.Where(e => e.CardId == link.ActivateId &&
                        (e.Location & link.ActivateLocation) != 0).GroupBy(e => e.Group).Select(g => g.First()))
                    {
                        string key = Key(candidate, link.RelatedCard, link.ActivatePlayer);
                        OpponentEffectUse uncertain;
                        if (!_usage.TryGetValue(key, out uncertain)) _usage[key] = uncertain = new OpponentEffectUse();
                        uncertain.Unidentified++;
                    }
                }
                _links.Add(link, entry);
            }
        }

        public void Solved(IList<ChainInfo> chain, int index, bool negated)
        {
            Observe(chain);
            if (index < 1 || index > chain.Count) return;
            Entry entry = _links[chain[index - 1]];
            if (entry.Finished) return;
            entry.Finished = true;
            if (entry.Use == null) return;
            if (negated) entry.Use.NegatedOrDisabled++; else entry.Use.Resolved++;
            if (negated && entry.Effect.Limit == OpponentLimit.UnknownActivation) entry.Use.ConsumptionUncertain = true;
        }

        public void EndChain() { _links.Clear(); }

        private bool Available(OpponentEffect effect, ClientCard card)
        {
            if (effect.OnePerChain && _links.Any(p => p.Key.ActivateId == effect.CardId &&
                p.Key.ActivatePlayer == card.Controller)) return false;
            OpponentEffectUse use = Usage(effect, card, card.Controller);
            return effect.Limit == OpponentLimit.None || use.Activated == 0 || use.ConsumptionUncertain;
        }

        private static bool PublicCondition(OpponentEffect effect, ClientCard card)
        {
            return (!effect.OverlayCost || card.Overlays.Count > 0) &&
                (effect.RequiredOverlay == 0 || card.Overlays.Contains(effect.RequiredOverlay));
        }

        public OpponentThreat Assess(ClientCard card, IList<ChainInfo> chain, ISet<int> negatedZeroBased,
            bool projectedDisabled, bool ownerTurn)
        {
            Observe(chain);
            OpponentThreat result = new OpponentThreat();
            if (card == null || card.Id == 0 || card.IsFacedown())
            { result.Body = 2; result.Future = 3; return result; }
            result.Body = card.IsMonster() ? 2 + Math.Min(3, Math.Max(0, card.Attack) / 1500.0) : 1;
            List<OpponentEffect> effects = _effects.Where(e => e.CardId == card.Id).ToList();
            result.Supported = effects.Count > 0;
            if (!result.Supported) { result.Future = card.IsDisabled() || projectedDisabled ? 0 : 4; return result; }
            Dictionary<int, double> future = new Dictionary<int, double>();
            foreach (OpponentEffect effect in effects)
            {
                OpponentEffectUse used = Usage(effect, card, card.Controller);
                bool live = !card.IsDisabled() && !projectedDisabled;
                string status = used.Activated > 0 ? "committed/used" : "not-observed-used";
                if (used.ConsumptionUncertain) status += "/oath-uncertain";
                if (used.Unidentified > 0) status += "/unidentified-activation-availability-uncertain";
                result.Effects.Add(effect.Name + ":" + status + "/resolved=" + used.Resolved +
                    "/negated-or-disabled=" + used.NegatedOrDisabled + (effect.HiddenCost ? "/hidden-cost-unknown" : ""));
                if (effect.Window == OpponentWindow.Destroyed && Available(effect, card) &&
                    card.Location == CardLocation.SpellZone)
                    result.DestructionBenefit += effect.Utility * .75; // target in hidden Deck is not guaranteed
                if ((effect.Location & card.Location) == 0 || !PublicCondition(effect, card)) continue;
                if (live && Available(effect, card) &&
                    (effect.Window == OpponentWindow.Quick || effect.Window == OpponentWindow.Ignition))
                {
                    double confidence = effect.HiddenCost ? .35 : .75;
                    if (used.Unidentified > 0) confidence *= .5;
                    double value = effect.Utility * confidence * (effect.Window == OpponentWindow.Ignition && !ownerTurn ? .4 : 1);
                    double prior; future.TryGetValue(effect.Group, out prior);
                    future[effect.Group] = Math.Max(prior, value); // alternate modes share one use
                }
                for (int i = 0; i < chain.Count; i++)
                {
                    ChainInfo link = chain[i];
                    if (!ReferenceEquals(link.RelatedCard, card) || Identify(link) != effect ||
                        negatedZeroBased.Contains(i) || !live) continue;
                    // A committed activation establishes its costs/conditions. Removal
                    // stops it only for a reviewed field-presence dependency.
                    if (effect.RequiresFaceup) result.PreventedResolution += effect.Utility;
                    result.NegateNow += effect.Utility;
                }
            }
            result.Future = future.Values.Sum();
            return result;
        }

        public OpponentResponse VisibleResponses(IEnumerable<ClientCard> cards)
        {
            OpponentResponse result = OpponentResponse.None;
            foreach (ClientCard card in cards.Where(c => c.IsFaceup() && !c.IsDisabled()))
                foreach (OpponentEffect effect in _effects.Where(e => e.CardId == card.Id && (e.Location & card.Location) != 0))
                    if (Available(effect, card) && PublicCondition(effect, card) &&
                        (!effect.HiddenCost || effect.RespondsTo == OpponentResponse.ConditionalFieldMonster))
                        result |= effect.RespondsTo;
            return result;
        }

        private static OpponentEffect E(int id, int offset, int group, string name, CardLocation location,
            OpponentWindow window, OpponentOutcome outcome)
        {
            return new OpponentEffect { CardId = id, Offset = offset, Group = group, Name = name,
                Location = location, Window = window, Outcome = outcome };
        }

        public static IEnumerable<OpponentEffect> VerifiedEffects()
        {
            // Provenance: configured MDPro4 script.zip, reviewed 2026-11-08; hashes
            // and native receipts in README. No downloaded text is executed here.
            OpponentEffect box = E(2606417, 1, 1, "counter + coin + hidden Deck summon -> disable surviving target / ATK0", CardLocation.SpellZone,
                OpponentWindow.Quick, OpponentOutcome.Summon | OpponentOutcome.Negate);
            box.Limit = OpponentLimit.None; box.HiddenCost = true; box.RequiresFaceup = true;
            box.RespondsTo = OpponentResponse.ConditionalFieldMonster;
            yield return box;
            OpponentEffect counters = E(2606417, 0, 0, "Standby die -> public counters (client does not retain quantity)", CardLocation.SpellZone,
                OpponentWindow.Summoned, OpponentOutcome.None);
            counters.Limit = OpponentLimit.InstanceTurn; yield return counters;
            yield return E(28642461, 1, 0, "reveal two Level5 -> summon pair", CardLocation.Hand, OpponentWindow.Ignition, OpponentOutcome.Summon);
            yield return E(28642461, 2, 1, "non-Aqua K9 search", CardLocation.MonsterZone, OpponentWindow.Ignition, OpponentOutcome.Search);
            yield return E(92248362, 1, 0, "conditional hand summon", CardLocation.Hand, OpponentWindow.Quick, OpponentOutcome.Summon);
            yield return E(92248362, 2, 1, "on-summon K9 send", CardLocation.MonsterZone, OpponentWindow.Summoned, OpponentOutcome.Send);
            OpponentEffect caseSearch = E(80181649, 0, 0, "activation-only K9 search", CardLocation.SpellZone, OpponentWindow.Activation, OpponentOutcome.Search);
            caseSearch.RequiresFaceup = true; caseSearch.Limit = OpponentLimit.UnknownActivation;
            yield return caseSearch;
            yield return E(80181649, 2, 1, "destroyed in S/T zone -> set K9 Quick-Play", CardLocation.Grave | CardLocation.Removed,
                OpponentWindow.Destroyed, OpponentOutcome.Set);
            OpponentEffect hand = E(93156774, 0, 0, "reveal VS -> hand summon", CardLocation.Hand, OpponentWindow.Quick, OpponentOutcome.Summon);
            hand.OnePerChain = true; yield return hand;
            OpponentEffect control = E(93156774, 1, 1, "EARTH+DARK reveal -> lowest ATK control", CardLocation.MonsterZone, OpponentWindow.Quick, OpponentOutcome.Control);
            control.HiddenCost = true; control.OnePerChain = true; yield return control;
            OpponentEffect summon = E(93156774, 2, 1, "FIRE+DARK reveal -> non-Psychic VS summon", CardLocation.MonsterZone, OpponentWindow.Quick, OpponentOutcome.Summon);
            summon.HiddenCost = true; summon.OnePerChain = true; yield return summon;
            OpponentEffect c104 = E(49456901, 1, 1, "Number104 material -> negate field monster / optional random send", CardLocation.MonsterZone,
                OpponentWindow.Quick, OpponentOutcome.Negate | OpponentOutcome.Send);
            c104.RequiredOverlay = 2061963; c104.OverlayCost = true; c104.Limit = OpponentLimit.InstanceTurn;
            c104.RespondsTo = OpponentResponse.FieldMonster; yield return c104;
            OpponentEffect onSummon = E(49456901, 0, 0, "on-summon S/T destruction", CardLocation.MonsterZone, OpponentWindow.Summoned, OpponentOutcome.Destroy);
            onSummon.Limit = OpponentLimit.None; yield return onSummon;
            OpponentEffect jacks = E(67515699, 0, 0, "Xyz summon or hostile hand/GY monster -> destroy", CardLocation.MonsterZone,
                OpponentWindow.Quick, OpponentOutcome.Destroy);
            jacks.OverlayCost = true; jacks.RespondsTo = OpponentResponse.HandGraveMonster; yield return jacks;
        }
    }
}
