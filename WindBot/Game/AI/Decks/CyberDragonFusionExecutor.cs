using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("CyberDragonFusion", "AI_CyberDragonFusion")]
    public class CyberDragonFusionExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Core = 23893227; // Cyber Dragon Core
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Dragon = 70095154; // Cyber Dragon
            public const int Herz = 56364287; // Cyber Dragon Herz
            public const int Nachster = 1142880; // Cyber Dragon Nachster
            public const int Luminous = 66664203; // Cyber Dragon, the Luminous Mech Dragon (Overframe 66664204)
            public const int Chimera = 5370235; // Cyberdark Chimera
            public const int Wurm = 56100345; // Cyberdark Wurm
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int Jizukiru = 63941210; // Jizukiru, the Star Destroying Kaiju
            public const int Traveler = 81101309; // Night Train Blue Traveler
            public const int Convex = 43471513; // Convex Knight
            public const int Disablaster = 58707981; // Disablaster the Negation Fortress

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Realm = 64753988; // Cyberdark Realm
            public const int Night = 84797028; // Clockwork Night
            public const int Bond = 37630732; // Power Bond
            public const int Emergency = 60600126; // Cyber Emergency
            public const int Rev = 33041277; // Cyber Revsystem
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Cyberload = 55704856; // Cyberload Fusion
            public const int Future = 92058902; // Future Fusion Nova (Overframe 92058903)
            public const int Switchyard = 76136345; // Revolving Switchyard
            public const int Repair = 86686671; // Cyber Repair Plant

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Knight = 41739381; // Clockwork Knight
            public const int Little = 29301450; // S:P Little Knight
            public const int Rampage = 84058253; // Chimeratech Rampage Dragon
            public const int Nova = 58069384; // Cyber Dragon Nova
            public const int Infinity = 10443957; // Cyber Dragon Infinity
            public const int Dawn = 8963089; // Heosvarog the Mechanical Dawn
            public const int Eternity = 82315403; // Cyber Eternity Dragon
            public const int Knuckle = 146746; // Double Headed Anger Knuckle
            public const int Gustav = 56910167; // Superdreadnought Rail Cannon Gustav Max
            public const int Rocket = 92359409; // Superdreadnought Rail Cannon Gustav Rocket
            public const int Genius = 22423493; // Qliphort Genius
            public const int Camellia = 63013339; // Sky Striker Ace - Camellia
            public const int Amatsu = 25072579; // Prototype Sky Striker Ace - Amatsu
            public const int Spectra = 23530726; // Surgical Striker - S.P.E.C.T.R.A.

            // Other card references
            public const int FinalStrike = 30275298; // Cyber End Dragon, the Final Strike Dragon
            public const int Limiter = 23171610; // Limiter Removal
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int PotOfAvarice = 67169062; // Pot of Avarice
        }

        // Only identity counts and observed values cross the planning boundary.
        // Overframe printings have already been normalized by ClientCard / ClientField.
        private static readonly int[] MainList =
        {
            CardId.Core, CardId.Core, CardId.Core, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring,
            CardId.AshBlossomJoyousSpring, CardId.EffectVeiler, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence,
            CardId.CalledByTheGrave, CardId.Dragon, CardId.Dragon, CardId.Herz, CardId.Herz, CardId.Nachster,
            CardId.Nachster, CardId.Luminous, CardId.Luminous, CardId.Chimera, CardId.Chimera, CardId.Wurm,
            CardId.Realm, CardId.Realm, CardId.Realm, CardId.Night, CardId.Regulus, CardId.Bond, CardId.Bond,
            CardId.Emergency, CardId.Emergency, CardId.Emergency, CardId.Rev, CardId.HarpiesFeatherDuster,
            CardId.Cyberload, CardId.Future, CardId.Future, CardId.Future, CardId.Jizukiru, CardId.Traveler,
            CardId.Switchyard, CardId.Convex, CardId.Repair, CardId.Disablaster
        };

        private static readonly int[] ExtraList =
        {
            CardId.Knight, CardId.Little, CardId.Rampage, CardId.Rampage, CardId.Nova, CardId.Infinity,
            CardId.Dawn, CardId.Eternity, CardId.Knuckle, CardId.Gustav, CardId.Rocket, CardId.Genius,
            CardId.Camellia, CardId.Amatsu, CardId.Spectra
        };

        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private readonly HashSet<int> futureMaterials = new HashSet<int>();
        private bool bondDamagePending;
        private bool machineOnly, extraMachineOnly, noDamage, futureLock, usedCore, usedHerz;
        private bool usedWurm, usedTraveler, usedChimera, chimeraGraveFusion, normalSpent;
        private int summonCount;
        private ClientCard kaijuTarget;
        private ChainInfo dawnCostLink, fusionLink;
        private ChainInfo avariceOffer, avariceTarget;
        private int fusionTarget, fusionMaterialCount;
        private ClientCard firstDawnCost;
        private MainPhase prepared;
        private Plan choice;
        private Step expected;
        private int emergencyTarget, repairTarget, strikeSource;
        private bool futureRail, earlyRampage, usedLuminousDisable, usedLuminousFusion, usedNachsterRevival;

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool strikeList = Bot.HasInExtra(CardId.FinalStrike);
            var mainList = MainList.Select(id => strikeList && id == CardId.EffectVeiler ? CardId.Limiter : id);
            var extraList = ExtraList.Select(id => strikeList && id == CardId.Amatsu ? CardId.FinalStrike : id);
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && mainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(extraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("CyberDragonFusion list differs or is incomplete. Planning with observed resources only.");
        }

        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck, Extra;
            public bool CanSearch, CanRecover, MachineOnly, NormalSpent, UsedCore, UsedHerz, UsedWurm, UsedTraveler, SpentEmergency, PreserveBattle;
            public bool Battle, FutureLock, DrawRisk, ActiveRealm, WurmReady, CanLink, PreparedRail, UsedLuminousFusion;
            public int Free, Fives, Summons, EnemyCount, EnemyLP, Power, Breakers, OpposingPower, SpellSpace;
            public int Exposure, Damage, Life, StrikeDamage;
            public bool EmptyColumn, RepairLive, SetFuture;

            // A set copy already occupies its column. Play it before a duplicate
            // in hand, retaining the spare and any free zone for the follow-up.
            public bool CanPlayFuture(int freeAfter)
            {
                return !FutureLock && (SetFuture ? SpellSpace >= freeAfter
                    : Hand.Contains(CardId.Future) && SpellSpace > freeAfter);
            }

            public void ActivateFuture()
            {
                if (SetFuture)
                    SetFuture = false;
                else
                {
                    Hand.Remove(CardId.Future);
                    SpellSpace--;
                }
                FutureLock = MachineOnly = true;
            }

            public Position Copy()
            {
                Position copy = (Position)MemberwiseClone();
                copy.Hand = new List<int>(Hand);
                copy.Field = new List<int>(Field);
                copy.Grave = new List<int>(Grave);
                copy.Deck = new List<int>(Deck);
                copy.Extra = new List<int>(Extra);
                return copy;
            }

            public bool Search(int id)
            {
                if (!CanSearch || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Summon(int id, bool mainZone)
            {
                if (mainZone) Free--;
                Field.Add(id);
                Summons++;
                if (DrawRisk) Exposure += 18;
                if (Summons == 5 && !Field.Contains(CardId.Regulus) && !Field.Contains(CardId.Infinity))
                    Exposure += 7;
            }
        }

        private sealed class Step
        {
            public int Id, Target;
            public ExecutorType Kind;
            public Position After;

            public Step(int id, ExecutorType kind, Position state, int target = 0)
            {
                Id = id;
                Kind = kind;
                Target = target;
                After = state;
            }
        }

        private sealed class Plan
        {
            public Step First;
            public Position Last;
            public int Score;
        }

        private sealed class Offer
        {
            public int Id, Description, Index;
            public CardLocation Location;
            public ExecutorType Kind;
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var materials = bodies.Where(c => c.IsCode(CardId.Knight, CardId.Chimera)).ToList();
            var observation = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Field = bodies.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                CanSearch = DefaultCheckWhetherBotCanSearch(),
                CanRecover = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                NormalSpent = normalSpent && !Duel.MainPhase.SummonableCards.Any(c => c.Id == CardId.Core),
                MachineOnly = machineOnly || extraMachineOnly,
                UsedCore = usedCore || DefaultCheckWhetherCardIdIsNegated(CardId.Core),
                UsedLuminousFusion = usedLuminousFusion || DefaultCheckWhetherCardIdIsNegated(CardId.Luminous),
                UsedHerz = usedHerz || DefaultCheckWhetherCardIdIsNegated(CardId.Herz),
                UsedWurm = usedWurm || DefaultCheckWhetherCardIdIsNegated(CardId.Wurm),
                UsedTraveler = usedTraveler || DefaultCheckWhetherCardIdIsNegated(CardId.Traveler),
                WurmReady = Hand(CardId.Wurm) || Grave(CardId.Wurm),
                ActiveRealm = Field(CardId.Realm),
                PreserveBattle = Monster(CardId.Core) || Hand(CardId.Core) || Hand(CardId.Realm) || Field(CardId.Realm)
                    || Hand(CardId.Emergency) && Searchable(CardId.Core) || Monster(CardId.Rampage)
                    || Hand(CardId.Bond) && Hand(CardId.Dragon) || bodies.Any(c => c.IsAttack() && c.Attack >= 2100),
                Battle = Duel.MainPhase.CanBattlePhase && !noDamage,
                FutureLock = futureLock,
                DrawRisk = enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                    || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Free = Bot.MonsterZone.Take(5).Count(c => c == null),
                SpellSpace = Bot.SpellZone.Take(5).Count(c => c == null),
                SetFuture = observedOffers != null && observedOffers.Any(o => o.Id == CardId.Future
                    && o.Location == CardLocation.SpellZone),
                CanLink = Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Link) != 0,
                EmptyColumn = Enumerable.Range(0, 5).Any(EmptyColumn),
                RepairLive = Bot.Graveyard.Any(c => c.CurrentCode == CardId.Dragon),
                Fives = bodies.Count(IsLevelFive),
                Summons = summonCount,
                EnemyCount = Enemy.GetMonsterCount(),
                EnemyLP = Enemy.LifePoints,
                Life = Bot.LifePoints,
                Power = bodies.Where(c => c.IsAttack() && !c.Attacked).Sum(c => Math.Max(0, c.Attack)),
                OpposingPower = Enemy.GetFaceupMonsters().Select(c => c.GetDefensePower()).DefaultIfEmpty().Max(),
                Breakers = Enemy.GetFaceupMonsters().Count(c => c.HasType(CardType.Effect) && !c.IsDisabled())
            };
            foreach (int id in MainList.Distinct())
                observation.Deck.AddRange(Enumerable.Repeat(id, Math.Min(3, Bot.GetCardCountInDeck(id))));
            if (observation.Extra.Contains(CardId.FinalStrike) && Bot.HasInDeck(CardId.Limiter))
                observation.Deck.Add(CardId.Limiter);
            return observation;
        }

        private bool EmptyColumn(int column)
        {
            if (Bot.MonsterZone[column] != null || Bot.SpellZone[column] != null
                || Enemy.MonsterZone[4 - column] != null || Enemy.SpellZone[4 - column] != null) return false;
            if (column == 1) return Bot.MonsterZone[5] == null && Enemy.MonsterZone[6] == null;
            if (column == 3) return Bot.MonsterZone[6] == null && Enemy.MonsterZone[5] == null;
            return true;
        }

        private static bool IsLevelFive(ClientCard card)
        {
            return card.Level == 5 && card.HasRace(CardRace.Machine) && card.HasType(CardType.Monster)
                && !card.HasType(CardType.Xyz) && !card.HasType(CardType.Link);
        }

        public CyberDragonFusionExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            // RouteExecutor normally tries hand traps first. Remove a live
            // opposing Core before it can enable a contact Fusion instead.
            Executors.Insert(0, new CardExecutor(ExecutorType.Activate, CardId.Rocket, StopContact));
            Executors.Insert(1, new CardExecutor(ExecutorType.Activate, CardId.Infinity, StopContact));
            AddExecutor(ExecutorType.Activate, CardId.FinalStrike, SearchLimiter);
            AddExecutor(ExecutorType.Activate, CardId.Limiter, DoubleStrike);
            AddExecutor(ExecutorType.GoToBattlePhase, () => DirectLethal()
                || !noDamage && Monster(CardId.FinalStrike) && Bot.GetFaceupMonsters().Any(c =>
                    c.Id == CardId.FinalStrike && c.IsAttack() && c.Attack > 4000));
            AddExecutor(ExecutorType.Activate, CardId.Bond, () => Bot.HasInExtra(CardId.FinalStrike)
                && Hand(CardId.Limiter) && LiveBattle() && Planned(false));
            AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, StopAvarice);
            AddExecutor(ExecutorType.Activate, CardId.Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dawn, () => Ready() && (AI.SelectingEffectYn || Respond()
                || ActivateDescription == Util.GetStringId(CardId.Dawn, 0)));
            AddExecutor(ExecutorType.Activate, CardId.Regulus, ProtectAttackers);
            AddExecutor(ExecutorType.Activate, CardId.Little, LittleEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Jizukiru, TributeThreat);
            AddExecutor(ExecutorType.Activate, CardId.Future, () => Planned(!Field(CardId.Future) && Bot.HasInDeck(CardId.Dragon)
                && Bot.HasInDeck(CardId.Core) && Bot.HasInDeck(CardId.Herz) && Bot.HasInExtra(CardId.Eternity) && !LiveBattle()));
            AddExecutor(ExecutorType.Activate, CardId.Eternity, () => ActivateDescription == Util.GetStringId(CardId.Eternity, 0)
                || Card.Location == CardLocation.Grave && LiveBattle() && Monster(CardId.Rampage));
            AddExecutor(ExecutorType.Activate, CardId.Emergency, EmergencyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Core, CoreBeforeDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.Dragon, () => Planned(true));
            AddExecutor(ExecutorType.SpSummon, CardId.Luminous, () => Planned(true));
            AddExecutor(ExecutorType.Summon, CardId.Core, () => Planned(true));
            AddExecutor(ExecutorType.Activate, CardId.Core, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Realm, () => Card.Location != CardLocation.Hand || Planned(!Field(CardId.Realm)));
            AddExecutor(ExecutorType.Summon, CardId.Chimera);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, () => Field(CardId.Realm) && Monster(CardId.Chimera)
                && (Searchable(CardId.Night) || Hand(CardId.Night)) && (UseMaterials(CardId.Core) || UseMaterials(CardId.Chimera)));
            AddExecutor(ExecutorType.Activate, CardId.Knight, KnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Chimera, ChimeraEffect);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DisableWindaForBond);
            AddExecutor(ExecutorType.SpSummon, CardId.Genius, LinkOffer);
            AddExecutor(ExecutorType.SpSummon, CardId.Knuckle, LinkOffer);
            AddExecutor(ExecutorType.SpSummon, CardId.Little, LinkOffer);
            AddExecutor(ExecutorType.Activate, CardId.Wurm, WurmEffect);
            AddExecutor(ExecutorType.Activate, CardId.Herz, HerzEffect);
            AddExecutor(ExecutorType.Activate, CardId.Night, NightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Traveler, TravelerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Switchyard, () => Monster(CardId.Genius)
                && (!Field(CardId.Switchyard) || !LiveBattle() && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Switchyard, 0))));
            AddExecutor(ExecutorType.Activate, CardId.Genius, () => Ready()
                && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Genius, 1)));
            // If drawn, Convex can copy Traveler instead of waiting for Switchyard.
            AddExecutor(ExecutorType.Activate, CardId.Convex, () => Card.Location == CardLocation.Hand
                && Monster(CardId.Traveler) && Bot.HasInExtra(CardId.Gustav));
            AddExecutor(ExecutorType.SpSummon, CardId.Gustav, () => UseMaterials(CardId.Traveler, CardId.Convex)
                || UseMaterials(CardId.Eternity, CardId.Jizukiru) || UseMaterials(CardId.Traveler, CardId.Eternity));
            AddExecutor(ExecutorType.Activate, CardId.Gustav, GustavEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Rocket, RankUp);
            AddExecutor(ExecutorType.Activate, CardId.Rocket, () => Respond() || Duel.Phase == DuelPhase.End);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, RegulusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bond, PowerBondEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rampage, RampageEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cyberload, () => Monster(CardId.Core) && Monster(CardId.Rampage)
                && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Rampage) == 1 && Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.Activate, CardId.Rev, () => !Monster(CardId.Nova) && !Monster(CardId.Rampage));
            AddExecutor(ExecutorType.Activate, CardId.Repair, () => Monster(CardId.Rampage) && Searchable(CardId.Disablaster));
            AddExecutor(ExecutorType.SpSummon, CardId.Disablaster, () => Monster(CardId.Rampage) && !Monster(CardId.Genius));
            AddExecutor(ExecutorType.Summon, CardId.Dragon, TributeDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.Nova, SummonNova);
            // With a third Spell for Spectra after its negate, keep Camellia
            // available for a later Link and equip Herz instead.
            AddExecutor(ExecutorType.SpSummon, CardId.Spectra, () => Monster(CardId.Nova)
                && (Bot.Graveyard.Count(c => c.HasType(CardType.Spell)) >= 3 || !Bot.HasInExtra(CardId.Camellia))
                && UseMaterials(CardId.Eternity, CardId.Knight, CardId.Genius));
            AddExecutor(ExecutorType.SpSummon, CardId.Camellia, CamelliaSummon);
            AddExecutor(ExecutorType.Activate, CardId.Camellia, CamelliaEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Spectra, () => UseMaterials(CardId.Camellia, CardId.Genius));
            AddExecutor(ExecutorType.Activate, CardId.Spectra, () => Ready() && Respond());
            AddExecutor(ExecutorType.SpSummon, CardId.Amatsu, () => UseMaterials(CardId.Camellia));
            AddExecutor(ExecutorType.Activate, CardId.Amatsu, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Nova, NovaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Luminous, FuseBeforeNachster);
            AddExecutor(ExecutorType.Activate, CardId.Nachster, NachsterEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Infinity, () => Monster(CardId.Nova) && UseMaterials(CardId.Nova));
            AddExecutor(ExecutorType.Activate, CardId.Luminous, LuminousEffect);
            AddExecutor(ExecutorType.Activate, CardId.Knuckle, ReviveKaiju);
            AddExecutor(ExecutorType.Summon, CardId.Nachster);
            AddExecutor(ExecutorType.Summon, CardId.Herz);
            // A second Level 5 is worth more than a defensive Link. Only commit
            // the Link once productive effects and the battle window have passed.
            AddExecutor(ExecutorType.Activate, CardId.Convex, () => Planned(false));
            AddExecutor(ExecutorType.Activate, CardId.Repair, () => Planned(false));
            AddExecutor(ExecutorType.SpSummon, CardId.Disablaster, () => Planned(false));
            AddExecutor(ExecutorType.Activate, CardId.Repair, RepairStarter);
            // S:P plus Regulus gives a second interruption when both links
            // are legal. Keep Knight for Machine locks and single bodies.
            AddExecutor(ExecutorType.SpSummon, CardId.Little, SalvagePair);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, PrepareRegulus);
            AddExecutor(ExecutorType.Summon, CardId.Convex, () => Bot.GetMonsterCount() == 0 && !Hand(CardId.Core));
            FinishRoutes();
        }

        // A step includes the normal, uninterrupted outcome of its immediate triggers.
        // Each successor owns its card counts. Nothing here can answer a live prompt.
        // The alternate list trades one hand trap and Amatsu for this finish.
        // Do not pay for Limiter on top of Power Bond's End Phase damage.
        private static IEnumerable<Step> StrikeLines(Position p)
        {
            if (!p.Extra.Contains(CardId.FinalStrike) || !p.Battle || p.FutureLock || p.Free == 0
                || p.Life <= 4000 || p.SpellSpace == 0) yield break;
            foreach (int spell in new[] { CardId.Future, CardId.Bond })
            {
                bool bond = spell == CardId.Bond;
                if (bond ? !p.Hand.Contains(spell) : !p.CanPlayFuture(1)) continue;
                var next = p.Copy();
                var pool = bond ? next.Hand : next.Deck;
                if (!pool.Remove(CardId.Dragon)) continue;
                var material = new[] { CardId.Dragon, CardId.Luminous, CardId.Jizukiru };
                var others = pool.Where(id => material.Contains(id)).OrderBy(id => id == CardId.Jizukiru)
                    .Take(2).ToList();
                if (others.Count != 2) continue;
                foreach (int id in others) pool.Remove(id);
                if (next.CanRecover)
                {
                    next.Grave.Add(CardId.Dragon);
                    next.Grave.AddRange(others);
                }
                next.Extra.Remove(CardId.FinalStrike);
                next.Summon(CardId.FinalStrike, true);
                if (bond)
                {
                    if (!next.Hand.Contains(CardId.Limiter)) continue;
                    next.Hand.Remove(spell);
                    next.Grave.Add(spell);
                    next.Power = 8000;
                }
                else
                {
                    next.ActivateFuture();
                    next.Power = 4000;
                    if (!next.Hand.Contains(CardId.Limiter) && !next.Search(CardId.Limiter)) continue;
                }
                next.Life -= 4000;
                if (!bond && p.Hand.Contains(CardId.Limiter)) next.Life += 4000;
                // Two boosted attacks can pierce or clear a visible blocker
                // and finish directly. Hidden defenders earn no damage credit.
                if (p.EnemyCount == 0) next.StrikeDamage = next.Power * 2;
                else if (p.EnemyCount == 1 && p.OpposingPower > 0 && p.OpposingPower < next.Power * 2)
                    next.StrikeDamage = next.Power * 4 - p.OpposingPower;
                if (next.StrikeDamage >= next.EnemyLP)
                    yield return new Step(spell, ExecutorType.Activate, next, CardId.FinalStrike);
            }
        }

        private static IEnumerable<Step> RecoverFives(Position p)
        {
            if (p.Free <= 0 || p.Fives >= 2 || !p.NormalSpent && p.Hand.Contains(CardId.Core)
                || p.Field.Contains(CardId.Genius) || !p.Extra.Contains(CardId.Nova)
                || !p.Extra.Contains(CardId.Infinity)) yield break;
            bool partner = p.Fives == 1 || p.Hand.Contains(CardId.Convex) && p.Free >= 2;
            if (partner && p.EmptyColumn && !p.Hand.Contains(CardId.Disablaster)
                && p.Hand.Contains(CardId.Repair) && p.SpellSpace > 0 && p.RepairLive)
            {
                var repair = p.Copy();
                if (repair.Search(CardId.Disablaster))
                {
                    repair.Hand.Remove(CardId.Repair);
                    repair.Grave.Add(CardId.Repair);
                    yield return new Step(CardId.Repair, ExecutorType.Activate, repair, CardId.Disablaster);
                }
            }
            if (partner && p.EmptyColumn && p.Hand.Contains(CardId.Disablaster))
            {
                var body = p.Copy();
                body.Hand.Remove(CardId.Disablaster);
                body.Summon(CardId.Disablaster, true);
                body.Fives++;
                yield return new Step(CardId.Disablaster, ExecutorType.SpSummon, body);
            }
            if (p.Fives == 1 && p.Hand.Contains(CardId.Convex))
            {
                var copy = p.Copy();
                copy.Hand.Remove(CardId.Convex);
                copy.Summon(CardId.Convex, true);
                copy.Fives++;
                yield return new Step(CardId.Convex, ExecutorType.Activate, copy);
            }
        }

        private static IEnumerable<Step> Open(Position p)
        {
            if (p.Field.Contains(CardId.FinalStrike)) yield break;
            foreach (Step strike in StrikeLines(p)) yield return strike;
            foreach (Step recovery in RecoverFives(p)) yield return recovery;
            if (p.CanPlayFuture(0) && p.Free > 0
                && p.Deck.Contains(CardId.Dragon) && p.Deck.Contains(CardId.Core)
                && p.Deck.Contains(CardId.Herz) && p.Extra.Contains(CardId.Eternity))
            {
                var next = p.Copy();
                next.ActivateFuture();
                next.Extra.Remove(CardId.Eternity);
                next.Summon(CardId.Eternity, true);
                next.Power = 2800;
                foreach (int id in new[] { CardId.Core, CardId.Herz, CardId.Dragon })
                {
                    next.Deck.Remove(id);
                    if (next.CanRecover) next.Grave.Add(id);
                }
                if (!next.UsedHerz && next.CanRecover && next.Grave.Remove(CardId.Core))
                {
                    next.UsedHerz = true;
                    next.Hand.Add(CardId.Core);
                }
                yield return new Step(CardId.Future, ExecutorType.Activate, next, CardId.Eternity);
            }

            // If Herz cannot bridge into Core, Eternity's other two materials
            // can instead establish a Level 10 pair and a live Regulus.
            if (p.CanPlayFuture(0) && p.Free >= 3
                && (!p.CanSearch || !p.Deck.Contains(CardId.Herz) || !p.Deck.Contains(CardId.Core) || p.UsedHerz)
                && p.CanRecover && !p.UsedTraveler && p.Deck.Contains(CardId.Dragon)
                && p.Deck.Contains(CardId.Traveler) && p.Deck.Contains(CardId.Regulus)
                && p.Extra.Contains(CardId.Eternity) && p.Extra.Contains(CardId.Gustav))
            {
                var next = p.Copy();
                next.ActivateFuture();
                next.Extra.Remove(CardId.Eternity);
                next.Summon(CardId.Eternity, true);
                next.Power = 2800;
                foreach (int id in new[] { CardId.Traveler, CardId.Regulus, CardId.Dragon })
                {
                    next.Deck.Remove(id);
                    next.Grave.Add(id);
                }
                yield return new Step(CardId.Future, ExecutorType.Activate, next, CardId.Traveler);
            }
            if (p.FutureLock && !p.UsedTraveler && p.Free >= 2 && p.Field.Contains(CardId.Eternity)
                && p.Grave.Contains(CardId.Traveler) && p.Grave.Contains(CardId.Regulus))
            {
                var next = p.Copy();
                next.Grave.Remove(CardId.Regulus);
                next.Grave.Remove(CardId.Traveler);
                next.Summon(CardId.Regulus, true);
                next.Summon(CardId.Traveler, true);
                next.PreparedRail = next.UsedTraveler = true;
                yield return new Step(CardId.Traveler, ExecutorType.Activate, next, CardId.Regulus);
            }

            if (p.Hand.Contains(CardId.Emergency) && p.SpellSpace > 0 && p.CanSearch
                && !p.Hand.Contains(CardId.Core) && !p.Field.Contains(CardId.Core)
                && !p.SpentEmergency)
            {
                int target = !p.NormalSpent && !p.UsedCore && p.Deck.Contains(CardId.Core) ? CardId.Core
                    : p.Field.Count == 0 && p.Deck.Contains(CardId.Luminous) ? CardId.Luminous
                    : p.Grave.Contains(CardId.Dragon) || p.Grave.Contains(CardId.Luminous) ? CardId.Nachster : 0;
                var next = p.Copy();
                if (target != 0 && next.Search(target))
                {
                    next.SpentEmergency = true;
                    next.Hand.Remove(CardId.Emergency);
                    next.Grave.Add(CardId.Emergency);
                    yield return new Step(CardId.Emergency, ExecutorType.Activate, next, target);
                }
            }

            if (p.Free == 0) yield break;
            if (p.Field.Count == 0)
            {
                foreach (int id in new[] { CardId.Luminous, CardId.Dragon })
                {
                    if (!p.Hand.Contains(id) || id == CardId.Dragon && p.EnemyCount == 0) continue;
                    var next = p.Copy();
                    next.Hand.Remove(id);
                    next.Summon(id, true);
                    next.Fives++;
                    if (!p.FutureLock) next.Power += 2100;
                    if (id == CardId.Luminous && next.Breakers > 0) next.Breakers--;
                    yield return new Step(id, ExecutorType.SpSummon, next);
                }
            }

            if (!p.UsedLuminousFusion && !p.UsedCore && !p.UsedHerz && !p.NormalSpent && p.CanRecover
                && p.Field.Contains(CardId.Luminous) && !p.Hand.Contains(CardId.Core) && !p.Hand.Contains(CardId.Realm)
                && p.Extra.Contains(CardId.Rampage) && p.Deck.Contains(CardId.Herz) && p.Deck.Contains(CardId.Core))
            {
                foreach (int material in new[] { CardId.Nachster, CardId.Herz, CardId.Dragon, CardId.Luminous })
                {
                    if (!p.Hand.Contains(material)) continue;
                    var next = p.Copy();
                    next.UsedLuminousFusion = true;
                    next.Hand.Remove(material);
                    next.Field.Remove(CardId.Luminous);
                    next.Grave.Add(material);
                    next.Grave.Add(CardId.Luminous);
                    next.Fives--;
                    next.Free++;
                    next.Extra.Remove(CardId.Rampage);
                    next.Summon(CardId.Rampage, true);
                    next.Fives++;
                    // Reserve Herz for the trigger after milling both cards.
                    next.Deck.Remove(CardId.Herz);
                    next.Deck.Remove(CardId.Core);
                    next.Grave.Add(CardId.Herz);
                    next.UsedHerz = true;
                    next.Hand.Add(CardId.Core);
                    yield return new Step(CardId.Luminous, ExecutorType.Activate, next, material);
                }
            }

            if (p.Hand.Contains(CardId.Core) && !p.NormalSpent)
            {
                var next = p.Copy();
                next.Hand.Remove(CardId.Core);
                next.Field.Add(CardId.Core);
                next.NormalSpent = true;
                next.Free--;
                next.Summons++;
                if (!next.UsedCore)
                {
                    next.UsedCore = true;
                    if (!next.Search(CardId.Realm)) next.Search(CardId.Rev);
                }
                yield return new Step(CardId.Core, ExecutorType.Summon, next);
            }

            if (p.Hand.Contains(CardId.Realm) && p.SpellSpace > 0 && !p.ActiveRealm
                && (p.NormalSpent || !p.Hand.Contains(CardId.Core) || p.UsedCore))
            {
                var next = p.Copy();
                next.Hand.Remove(CardId.Realm);
                next.ActiveRealm = true;
                next.SpellSpace--;
                if (!p.Grave.Contains(CardId.Chimera)) next.Search(CardId.Chimera);
                if (next.Hand.Contains(CardId.Chimera))
                    yield return new Step(CardId.Realm, ExecutorType.Activate, next, CardId.Chimera);
            }

            if (p.ActiveRealm && p.Hand.Contains(CardId.Chimera) && !p.Field.Contains(CardId.Chimera))
            {
                var next = p.Copy();
                next.Hand.Remove(CardId.Chimera);
                next.Field.Add(CardId.Chimera);
                next.Free--;
                next.Summons++;
                yield return new Step(CardId.Realm, ExecutorType.Activate, next, CardId.Chimera);
            }
        }

        // Compare linking the two spent bodies with keeping them. In particular a
        // live Rocket needs a real discard *after* Night, Traveler and Switchyard.
        private static IEnumerable<Step> Links(Position p)
        {
            if (!p.CanLink || !p.Field.Contains(CardId.Knight) || !p.Field.Contains(CardId.Chimera)) yield break;
            foreach (int link in new[] { CardId.Little, CardId.Knuckle, CardId.Genius })
            {
                if (!p.Extra.Contains(link) || link == CardId.Little && p.MachineOnly
                    || link == CardId.Knuckle && !p.Field.Contains(CardId.Eternity)) continue;
                var next = p.Copy();
                next.Field.Remove(CardId.Knight);
                next.Field.Remove(CardId.Chimera);
                next.Free = Math.Min(5, next.Free + 1);
                next.Extra.Remove(link);
                next.Summon(link, false);
                if (p.CanRecover)
                {
                    next.Grave.Add(CardId.Knight);
                    next.Grave.Add(CardId.Chimera);
                    if (!next.WurmReady && next.Deck.Remove(CardId.Wurm))
                    {
                        next.Grave.Add(CardId.Wurm);
                        next.WurmReady = true;
                    }
                }
                yield return new Step(link, ExecutorType.SpSummon, next);
            }
        }

        private static IEnumerable<Step> Extend(Position p)
        {
            if (p.WurmReady && !p.UsedWurm && p.Free > 0 && p.CanRecover)
            {
                var next = p.Copy();
                int cost = p.Field.Contains(CardId.Knuckle) ? CardId.Luminous
                    : p.Field.Contains(CardId.Eternity) ? CardId.Nachster : CardId.Herz;
                if (!next.Deck.Contains(cost) && !next.Hand.Contains(cost)) cost = CardId.Dragon;
                if (next.Deck.Remove(cost) || next.Hand.Remove(cost))
                {
                    next.UsedWurm = true;
                    next.Hand.Remove(CardId.Wurm);
                    next.Grave.Remove(CardId.Wurm);
                    next.Grave.Add(cost);
                    next.Summon(CardId.Wurm, true);
                    next.Fives++;
                    if (next.Grave.Remove(CardId.Realm)) next.Hand.Add(CardId.Realm);
                    if (cost == CardId.Herz && !next.UsedHerz)
                    {
                        next.UsedHerz = true;
                        next.Search(CardId.Dragon);
                    }
                    yield return new Step(CardId.Wurm, ExecutorType.Activate, next, cost);
                }
            }

            bool train = p.Field.Contains(CardId.Genius);
            int search = train ? CardId.Traveler : CardId.Regulus;
            if (p.Grave.Contains(CardId.Night) && !p.Hand.Contains(search) && !p.Field.Contains(search)
                && !p.Grave.Contains(search) && p.CanSearch && p.Deck.Contains(search))
            {
                var next = p.Copy();
                int cost = NightDiscard(next.Hand, p.Field.Contains(CardId.Knuckle));
                if (cost != 0 && next.Search(search))
                {
                    next.Hand.Remove(cost);
                    next.Grave.Add(cost);
                    next.Grave.Remove(CardId.Night);
                    yield return new Step(CardId.Night, ExecutorType.Activate, next, search);
                }
            }
            if (!train || p.UsedTraveler) yield break;
            if (p.Hand.Contains(CardId.Traveler) && !p.Hand.Contains(CardId.Switchyard))
            {
                var next = p.Copy();
                bool recover = next.Grave.Remove(CardId.Switchyard);
                if (recover || next.Search(CardId.Switchyard))
                {
                    if (recover) next.Hand.Add(CardId.Switchyard);
                    next.Hand.Remove(CardId.Traveler);
                    next.Grave.Add(CardId.Traveler);
                    yield return new Step(CardId.Traveler, ExecutorType.Activate, next, CardId.Switchyard);
                }
            }
            if (!p.Hand.Contains(CardId.Switchyard) || !p.Grave.Contains(CardId.Traveler)
                || !p.Grave.Contains(CardId.Knight) || p.Free < 3) yield break;
            var rail = p.Copy();
            rail.Hand.Remove(CardId.Switchyard);
            rail.Grave.Remove(CardId.Traveler);
            rail.Grave.Remove(CardId.Knight);
            rail.Summon(CardId.Traveler, true);
            rail.Summon(CardId.Knight, true);
            rail.UsedTraveler = rail.MachineOnly = true;
            rail.Search(CardId.Regulus);
            if (!rail.Hand.Remove(CardId.Convex))
            {
                if (!rail.Deck.Remove(CardId.Convex)) yield break;
                rail.Battle = false;
            }
            rail.Summon(CardId.Convex, true);
            rail.PreparedRail = true;
            yield return new Step(CardId.Switchyard, ExecutorType.Activate, rail, CardId.Convex);
        }

        private static IEnumerable<Step> RankUpSteps(Position p)
        {
            if (p.PreparedRail && p.Extra.Contains(CardId.Gustav))
            {
                var next = p.Copy();
                next.PreparedRail = false;
                int detach = next.Field.Contains(CardId.Convex) ? CardId.Convex : CardId.Eternity;
                next.Field.Remove(detach);
                next.Field.Remove(CardId.Traveler);
                next.Free += 2;
                next.Extra.Remove(CardId.Gustav);
                next.Summon(CardId.Gustav, true);
                next.Damage += 2000;
                next.Grave.Add(detach);
                yield return new Step(CardId.Gustav, ExecutorType.SpSummon, next);
            }
            if (!p.Field.Contains(CardId.Gustav) || !p.Extra.Contains(CardId.Rocket)) yield break;
            int discard = RocketDiscard(p.Hand);
            if (discard == 0) yield break;
            var rocket = p.Copy();
            rocket.Hand.Remove(discard);
            rocket.Grave.Add(discard);
            rocket.Field.Remove(CardId.Gustav);
            rocket.Extra.Remove(CardId.Rocket);
            rocket.Summon(CardId.Rocket, false);
            yield return new Step(CardId.Rocket, ExecutorType.SpSummon, rocket, discard);
        }

        private static int NightDiscard(List<int> hand, bool knuckle)
        {
            if (knuckle && hand.Contains(CardId.Jizukiru)) return CardId.Jizukiru;
            if (hand.Contains(CardId.Dragon)) return CardId.Dragon;
            if (hand.Contains(CardId.Realm)) return CardId.Realm;
            return hand.Where(id => id != CardId.Bond && hand.Count(c => c == id) > 1).FirstOrDefault();
        }

        private static int RocketDiscard(List<int> hand)
        {
            return hand.Where(id => id != CardId.Bond && id != CardId.Regulus && id != CardId.Repair)
                .OrderByDescending(id => hand.Count(c => c == id))
                .ThenByDescending(id => id == CardId.Realm || id == CardId.Rev).FirstOrDefault();
        }

        private static int Evaluate(Position p)
        {
            int value = p.Hand.Count * 2 - p.Exposure - p.Breakers * 8;
            if (p.Hand.Contains(CardId.Core) && !p.NormalSpent && !p.UsedCore) value += 9;
            if (p.Hand.Contains(CardId.Luminous) && p.Field.Count == 0) value += 3;
            if (p.Hand.Contains(CardId.Nachster) && (p.Grave.Contains(CardId.Luminous)
                || p.Grave.Contains(CardId.Dragon))) value += 6;
            if (p.Field.Contains(CardId.Core)) value += 12;
            if (p.ActiveRealm) value += 6;
            if (p.Field.Contains(CardId.Chimera)) value += 10;
            if (p.Field.Contains(CardId.Chimera) && p.ActiveRealm && p.Extra.Contains(CardId.Knight)
                && p.CanSearch && p.Deck.Contains(CardId.Bond) && (p.Deck.Contains(CardId.Night)
                || p.Hand.Contains(CardId.Night))) value += 16;
            if (p.Field.Contains(CardId.Eternity)) value += 21;
            if (p.Fives > 0) value += 6;
            if (p.Fives > 1 && p.Extra.Contains(CardId.Nova) && p.Extra.Contains(CardId.Infinity)) value += 14;
            if (p.Field.Contains(CardId.Little)) value += 23;
            if (p.Field.Contains(CardId.Regulus)) value += 23;
            if (p.Hand.Contains(CardId.Regulus) && p.Free > 0 && p.SpellSpace > 0
                && (p.Grave.Contains(CardId.Herz) || p.Grave.Contains(CardId.Chimera))) value += 15;
            if (p.Field.Contains(CardId.Knuckle) && p.Field.Contains(CardId.Eternity)
                && p.Extra.Contains(CardId.Gustav) && p.Extra.Contains(CardId.Rocket)
                && p.Extra.Contains(CardId.Rampage) && p.Hand.Contains(CardId.Bond)
                && (p.Grave.Contains(CardId.Jizukiru) || p.Deck.Contains(CardId.Jizukiru)))
                value += 23;
            if (p.Field.Contains(CardId.Rocket))
            {
                value += 21;
                if (p.Extra.Contains(CardId.Camellia) && p.Field.Contains(CardId.Knight)) value += 6;
            }
            if (p.StrikeDamage >= p.EnemyLP && p.StrikeDamage > 0) value += 600;
            if (p.Damage > 0) value += p.Damage >= p.EnemyLP ? 500 : 4;
            if (p.Battle)
            {
                if (p.EnemyCount == 0 && p.Power >= p.EnemyLP) value += 400;
                else if (p.FutureLock && p.PreserveBattle && p.OpposingPower < 4200) value -= 34;
                else if (p.Power > p.OpposingPower) value += 6;
            }
            return value;
        }

        // All roots are server offers. Later steps predict opportunities only. A
        // new menu always starts from a fresh observation, including after a cost.
        private static Plan Search(Position root, IList<Offer> offers, bool links, Stopwatch elapsed,
            CancellationToken stop)
        {
            const int maxNodes = 320, maxDepth = 8, maxWidth = 12, maxCandidates = 60;
            var best = new Plan { Last = root, Score = Evaluate(root) };
            var frontier = new List<Plan> { best };
            int nodes = 0;
            for (int depth = 0; depth < maxDepth && frontier.Count != 0; depth++)
            {
                var candidates = new List<Plan>();
                foreach (Plan parent in frontier)
                {
                    if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    var moves = !links ? Open(parent.Last).Concat(RankUpSteps(parent.Last)) : depth == 0 ? Links(parent.Last)
                        : Extend(parent.Last).Concat(RankUpSteps(parent.Last));
                    foreach (Step step in moves)
                    {
                        if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                        if (++nodes > maxNodes) return best;
                        if (depth == 0 && !offers.Any(o => o.Id == step.Id && o.Kind == step.Kind)) continue;
                        var child = new Plan
                        {
                            First = parent.First ?? step,
                            Last = step.After,
                            Score = Evaluate(step.After) - depth
                        };
                        // When both orders reach the same board, use the spell first
                        // so that a negation leaves the normal summon available.
                        if (child.First.Id == CardId.Future && !root.Battle) child.Score += 4;
                        if (child.First.Id == CardId.Core && root.Hand.Contains(CardId.Realm)) child.Score += 2;
                        if (links && child.Last.Field.Contains(CardId.Rocket))
                        {
                            // Without a spare card the fourth interruption comes at
                            // the expense of a different hand trap or next turn's play.
                            if (root.Battle && !root.FutureLock && !root.Hand.Contains(CardId.Convex)) child.Score -= 45;
                            if (!root.Hand.Contains(CardId.Rev) && !root.Hand.Contains(CardId.Traveler)
                                && !root.Hand.GroupBy(id => id).Any(group => group.Count() > 1))
                                child.Score -= 18;
                            else
                                child.Score += 9;
                        }
                        if (child.Score > best.Score) best = child;
                        candidates.Add(child);
                        if (candidates.Count >= maxCandidates) break;
                    }
                    if (candidates.Count >= maxCandidates) break;
                }
                frontier = candidates.OrderByDescending(c => c.Score).Take(maxWidth).ToList();
            }
            return best;
        }

        private const int DeadlineMs = 100;
        private IList<Offer> observedOffers;

        private void ObserveOffers(MainPhase menu, bool links)
        {
            observedOffers = new List<Offer>();
            if (!links)
            {
                for (int i = 0; i < menu.ActivableCards.Count; i++)
                {
                    ClientCard card = menu.ActivableCards[i];
                    int desc = menu.ActivableDescs[i];
                    bool setFuture = card.Id == CardId.Future && card.Location == CardLocation.SpellZone
                        && card.IsFacedown() && Bot.SpellZone.Take(5).Contains(card);
                    if (card.Controller != 0 || card.Location != CardLocation.Hand && !setFuture
                        || !card.IsCode(CardId.Emergency, CardId.Future, CardId.Realm, CardId.Convex, CardId.Repair)
                        && !(card.Id == CardId.Bond && Bot.HasInExtra(CardId.FinalStrike) && !bondDamagePending && !usedChimera)
                        || desc != 0 && desc != -1 && desc != Util.GetStringId(card.Id, 0)
                        || card.Id == CardId.Future && Field(CardId.Future)
                        || DefaultCheckWhetherCardIsNegated(card) || card.IsSpell() && DefaultCheckWhetherSpellActivateWillBeNegated(card))
                        continue;
                    observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                        Description = desc, Index = i, Location = card.Location });
                }
                for (int i = 0; i < menu.SummonableCards.Count; i++)
                {
                    ClientCard card = menu.SummonableCards[i];
                    if (card.Controller == 0 && card.Location == CardLocation.Hand && card.Id == CardId.Core)
                        observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
                            Description = -1, Index = i, Location = card.Location });
                }
            }
            for (int i = 0; i < menu.SpecialSummonableCards.Count; i++)
            {
                ClientCard card = menu.SpecialSummonableCards[i];
                if (card.Controller != 0) continue;
                if (links ? card.Location == CardLocation.Extra && card.IsCode(CardId.Knuckle, CardId.Genius, CardId.Little)
                    : card.Location == CardLocation.Hand && card.IsCode(CardId.Luminous, CardId.Dragon, CardId.Disablaster))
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
                    bool links = Hand(CardId.Bond) && Monster(CardId.Knight) && Monster(CardId.Chimera);
                    ObserveOffers(menu, links);
                    if (observedOffers.Count == 0 || !Bot.DeckTrackingActive) return null;
                    int remaining = DeadlineMs - (int)elapsed.ElapsedMilliseconds;
                    if (remaining <= 0 || !(entered = SearchSlots.Wait(remaining, budget.Token))) return null;
                    var root = Observe();
                    Plan plan = Search(root, observedOffers, links, elapsed, budget.Token);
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
            if (Card.Id == CardId.Future && LiveBattle() && (Monster(CardId.Core) || Field(CardId.Realm)
                || Monster(CardId.Chimera) || Monster(CardId.Knight) || Monster(CardId.Rampage) || Monster(CardId.Wurm)
                || Hand(CardId.Bond) && (usedChimera || Grave(CardId.Wurm) || Monster(CardId.Little)
                    || Hand(CardId.Dragon) || Grave(CardId.Core)))) return false;
            if (Duel.Player != 0 || menu == null || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || CurrentTiming != -1 || disconnected.IsCancellationRequested
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)) return false;
            if (!ReferenceEquals(prepared, menu))
            {
                Reconcile();
                prepared = menu;
                choice = Decide(menu);
            }
            bool link = Type == ExecutorType.SpSummon && Card.Location == CardLocation.Extra;
            if (choice == null)
                return fallback && (!link || UseMaterials(CardId.Knight, CardId.Chimera));
            Step action = choice.First;
            if (action == null || action.Id != Card.Id || action.Kind != Type) return false;
            if (action.Id == CardId.Future && observedOffers.Any(o => o.Id == CardId.Future
                && o.Location == CardLocation.SpellZone) && Card.Location != CardLocation.SpellZone) return false;
            var offered = Type == ExecutorType.Summon ? menu.SummonableCards
                : Type == ExecutorType.SpSummon ? menu.SpecialSummonableCards : menu.ActivableCards;
            if (!observedOffers.Any(o => o.Id == action.Id && o.Kind == Type && o.Description == ActivateDescription
                && o.Location == Card.Location && ReferenceEquals(offered[o.Index], Card))) return false;
            if (link && !UseMaterials(CardId.Knight, CardId.Chimera)) return false;
            if (action.Target == CardId.FinalStrike) strikeSource = action.Id;
            if (action.Id == CardId.Emergency) emergencyTarget = action.Target;
            if (action.Id == CardId.Future) futureRail = action.Target == CardId.Traveler;
            expected = action;
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.Id).OrderBy(id => id))
                || after.FutureLock != futureLock)
                Logger.DebugWriteLine("CyberDragonFusion observed a different outcome for " + expected.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
            kaijuTarget = null;
            dawnCostLink = fusionLink = null;
            firstDawnCost = null;
            fusionTarget = fusionMaterialCount = 0;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            RetireMenu();
            expected = null;
            avariceOffer = avariceTarget = null;
            futureMaterials.Clear();
            emergencyTarget = repairTarget = strikeSource = 0;
            futureRail = earlyRampage = usedLuminousDisable = usedLuminousFusion = usedNachsterRevival = false;
            machineOnly = extraMachineOnly = noDamage = futureLock = false;
            usedCore = usedHerz = usedChimera = chimeraGraveFusion = normalSpent = false;
            bondDamagePending = false;
            summonCount = 0;
            if (Duel.Turn == 1)
            {
                usedWurm = usedTraveler = false;
                CheckList();
            }
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            Reconcile();
            RetireMenu();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                if (Duel.GetCurrentSolvingChainInfo() == null) normalSpent = true;
                summonCount++;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer == 0) summonCount += Duel.LastSummonedCards.Count;
            kaijuTarget = null;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            RetireMenu();
            if (player != 0 || card == null) return;
            // "Use" limits survive an interruption, including costs already sent.
            if (card.Id == CardId.Core) usedCore = true;
            if (card.Id == CardId.Herz) usedHerz = true;
            if (card.Id == CardId.Wurm) usedWurm = true;
            if (card.Id == CardId.Chimera && card.Location == CardLocation.MonsterZone) usedChimera = true;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0) return;
            if (link.IsActivateCode(CardId.Traveler) && link.ActivateDescription == Util.GetStringId(CardId.Traveler, 1))
                usedTraveler = true;
            if (link.IsActivateCode(CardId.Luminous) && link.ActivateDescription == Util.GetStringId(CardId.Luminous, 0))
                usedLuminousDisable = true;
            if (link.IsActivateCode(CardId.Luminous) && link.ActivateDescription == Util.GetStringId(CardId.Luminous, 1))
                usedLuminousFusion = true;
            if (link.IsActivateCode(CardId.Nachster) && link.ActivateDescription == Util.GetStringId(CardId.Nachster, 1))
                usedNachsterRevival = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (expected != null && expected.Kind == ExecutorType.Activate && expected.Id == link.ActivateId)
                {
                    Logger.DebugWriteLine("CyberDragonFusion activation negated. Retiring prediction.");
                    expected = null;
                }
                return;
            }
            if (link.IsActivateCode(CardId.Chimera) && link.ActivateLocation == CardLocation.MonsterZone
                && link.ActivateDescription == Util.GetStringId(CardId.Chimera, 0))
                chimeraGraveFusion = true;
            if (link.IsActivateCode(CardId.Future)) futureLock = machineOnly = true;
            if (link.IsActivateCode(CardId.Traveler) && link.ActivateDescription == Util.GetStringId(CardId.Traveler, 1))
                extraMachineOnly = true;
            if (link.IsActivateCode(CardId.Nachster) && link.ActivateDescription == Util.GetStringId(CardId.Nachster, 1)
                || link.IsActivateCode(CardId.Herz) && link.ActivateDescription == Util.GetStringId(CardId.Herz, 0))
                machineOnly = true;
            if (link.IsActivateCode(CardId.Switchyard) && link.ActivateDescription == Util.GetStringId(CardId.Switchyard, 0))
                noDamage = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            avariceOffer = avariceTarget = null;
            RetireMenu();
            futureMaterials.Clear();
            emergencyTarget = repairTarget = strikeSource = 0;
            futureRail = false;
        }

        private bool LiveBattle()
        {
            return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase
                && !futureLock && !noDamage;
        }

        private bool DirectLethal()
        {
            return LiveBattle() && Enemy.GetMonsterCount() == 0 && Enemy.LifePoints > 0
                && Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked)
                    .Sum(c => Math.Max(0, c.Attack)) >= Enemy.LifePoints;
        }

        private bool SearchLimiter()
        {
            return Card.Location == CardLocation.MonsterZone && Ready() && Bot.LifePoints > 4000
                && !bondDamagePending && !Hand(CardId.Limiter) && Searchable(CardId.Limiter)
                && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && !noDamage
                && (Enemy.GetMonsterCount() != 0 || Enemy.LifePoints > Card.Attack)
                && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.FinalStrike, 0));
        }

        private bool DoubleStrike()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || !Duel.MainPhase.CanBattlePhase
                || noDamage || Duel.CurrentChain.Count != 0 || !Ready()) return false;
            ClientCard strike = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.FinalStrike
                && c.IsAttack() && !c.IsDisabled());
            if (strike == null) return false;
            if (Enemy.GetMonsterCount() == 0)
                return strike.Attack < Enemy.LifePoints && strike.Attack * 2 >= Enemy.LifePoints;
            if (Enemy.GetMonsterCount() != 1) return false;
            ClientCard defender = Enemy.GetFaceupMonsters().FirstOrDefault();
            return defender != null && defender.GetDefensePower() < strike.Attack * 2
                && strike.Attack * 4 - defender.GetDefensePower() >= Enemy.LifePoints;
        }

        private bool TributeThreat()
        {
            if (Card.Location != CardLocation.Hand) return false;
            var target = Enemy.GetFaceupMonsters()
                .Where(c => c.GetDefensePower() > 3300 || !c.IsDisabled() && (c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh) || c.IsFloodgate() || c.IsMonsterDangerous()))
                .OrderByDescending(c => c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh) && !c.IsDisabled())
                .ThenByDescending(c => c.IsFloodgate() && !c.IsDisabled())
                .ThenByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target == null) return false;
            kaijuTarget = target;
            return true;
        }

        // Dawn can banish either one field monster or two from the GY.
        // SelectSubGroup asks for one card at a time. Never reserve a second
        // response outside the current link or assume the next offer's order.
        private ClientCard DawnCost(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            ClientCard first = link == dawnCostLink ? firstDawnCost : null;
            dawnCostLink = null;
            firstDawnCost = null;
            if (link == null || Duel.SolvingChainIndex != 0 || link.ActivateId != CardId.Dawn ||
                link.ActivateLocation != CardLocation.MonsterZone || link.RelatedCard != Duel.GetCurrentChainCard() ||
                link.ActivateDescription != Util.GetStringId(CardId.Dawn, 1) ||
                min != 1 || max != 1 || cancelable || (hint != HintMsg.Remove && (hint != 0 || first == null)))
                return null;

            var payments = cards.Where(c => c != null && c.Controller == 0 && c.IsFaceup() &&
                c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.Machine)).Distinct().ToList();
            var grave = payments.Where(c => c.Location == CardLocation.Grave && c != first)
                .OrderBy(c => c.IsCode(CardId.Core, CardId.Eternity)).ToList();
            if (first != null) return grave.FirstOrDefault();
            if (grave.Count < 2) return payments.FirstOrDefault(c => c.Location == CardLocation.MonsterZone);
            dawnCostLink = link;
            firstDawnCost = grave[0];
            return firstDawnCost;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            // The target prompt can precede Called's own chain entry. Intersect
            // the actual offer with Pot's five instances, including duplicate names.
            ChainInfo pot = avariceTarget;
            avariceTarget = null;
            if (pot != null && hint == HintMsg.Remove && min == 1 && max == 1 && Duel.SolvingChainIndex == 0
                && Duel.CurrentChainInfo.FirstOrDefault() == pot && (Duel.CurrentChainInfo.Count == 1
                    || Duel.CurrentChainInfo.Count == 2 && Duel.CurrentChainInfo[1].ActivatePlayer == 0
                    && Duel.CurrentChainInfo[1].IsActivateCode(CardId.CalledByTheGrave)))
            {
                ClientCard target = pot.Targets.FirstOrDefault(c => cards.Contains(c) && c.Controller == 1
                    && c.Location == CardLocation.Grave && Enemy.Graveyard.Contains(c) && c.Id != CardId.Infinity);
                if (target != null) return new List<ClientCard> { target };
            }
            ClientCard cost = DawnCost(cards, min, max, hint, cancelable);
            if (cost != null) return new List<ClientCard> { cost };
            if (kaijuTarget != null && hint == HintMsg.Remove && Duel.CurrentChain.Count == 0
                && min <= 1 && max >= 1)
            {
                var wanted = kaijuTarget;
                kaijuTarget = null;
                if (cards.Contains(wanted) && wanted.Controller == 1 && wanted.Location == CardLocation.MonsterZone)
                    return new List<ClientCard> { wanted };
                return Threat(cards, min, max);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool CanDealBattleDamage(ClientCard attacker, ClientCard target, int damage)
        {
            attacker.RealPower = attacker.GetAttackPower();
            target.RealPower = GetBattleTargetPower(target);
            return OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= damage
                && attacker.Attack - target.Attack >= damage;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
            {
                var finisher = attackers.FirstOrDefault(c => c.GetAttackPower() >= Enemy.LifePoints);
                if (finisher != null) return AI.Attack(finisher, null);
            }
            else if (!noDamage && attackers.Count > 1 && attackers[0].Id == CardId.Rampage)
            {
                // Linkuriboh can zero every swing by the first attacker. Let S:P
                // clear it or draw its tribute before committing the stronger Rampage.
                ClientCard rampage = attackers[0];
                ClientCard little = attackers.FirstOrDefault(c => c.Id == CardId.Little && c.IsFaceup() && c.IsAttack());
                if (little != null && rampage.GetAttackPower() > little.GetAttackPower()
                    && !DefaultCheckWhetherCardIsNegated(little))
                {
                    var targets = defenders.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack()).ToList();
                    ClientCard kuriboh = targets.FirstOrDefault(c => c.IsCode(CardId.Linkuriboh)
                        && !DefaultCheckWhetherCardIsNegated(c) && CanDealBattleDamage(little, c, 1));
                    if (kuriboh != null && !(rampage.CanDirectAttack && rampage.GetAttackPower() >= Enemy.LifePoints)
                        && !targets.Any(c => CanDealBattleDamage(rampage, c, Enemy.LifePoints)))
                        return AI.Attack(little, kuriboh);
                }
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            if (attacker == null) return null;
            foreach (var target in legalTargets.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetDefensePower()))
            {
                if (CanDealBattleDamage(attacker, target, Enemy.LifePoints))
                    return new List<ClientCard> { target };
            }
            return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
        }

        private bool EmergencyEffect()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (Hand(CardId.Core) || !Searchable(CardId.Core) || normalSpent) return false;
                int cost = NightDiscard(Bot.Hand.Select(c => c.Id).ToList(), false);
                if (cost == 0) return false;
                AI.SelectCard(cost);
                return true;
            }
            if (Card.Location == CardLocation.SpellZone)
                return !Hand(CardId.Core) && !Monster(CardId.Core) && Searchable(CardId.Core);
            return Planned(!Hand(CardId.Core) && !Monster(CardId.Core) && Searchable(CardId.Core));
        }

        private bool LinkOffer()
        {
            if (!Hand(CardId.Bond) || !Monster(CardId.Knight) || !Monster(CardId.Chimera)
                || TributeRoute() && Hand(CardId.Dragon) && Grave(CardId.Herz) && Grave(CardId.Wurm)) return false;
            if (Card.Id == CardId.Little && (machineOnly || extraMachineOnly)) return false;
            bool conservative = Card.Id == CardId.Little || Card.Id == CardId.Knuckle && Monster(CardId.Eternity);
            return Planned(conservative);
        }

        // When the productive offers are exhausted, turn a spare Machine
        // into a legal equip target. Keep a zone for the equip card and
        // wait until the battle window has closed.
        private bool PrepareRegulus()
        {
            if (Duel.Player != 0 || LiveBattle() || !Hand(CardId.Regulus)
                || Monster(CardId.Regulus) || Monster(CardId.Genius)
                || Monster(CardId.Camellia) && Monster(CardId.Dawn)
                || Monster(CardId.Spectra) && (Hand(CardId.Disablaster) || Monster(CardId.Disablaster))
                || DefaultCheckWhetherCardIdIsNegated(CardId.Regulus)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                || !Bot.SpellZone.Take(5).Any(c => c == null)
                || Bot.Graveyard.Any(c => c.IsMonster() && c.HasRace(CardRace.Machine))) return false;

            var body = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Machine)
                && !c.HasType(CardType.Link) && c.BaseAttack <= 1000
                && (c.Id == CardId.Nachster || c.Id == CardId.Herz
                    || c.Id == CardId.Core && (usedCore || c.IsDisabled() || normalSpent)))
                .Where(c => Bot.MonsterZone.Take(5).Any(zone => zone == null || zone == c)
                    && Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard> { c }, CardType.Link) != 0)
                .OrderBy(c => c.Id == CardId.Nachster ? 0 : c.Id == CardId.Core ? 1 : 2)
                .FirstOrDefault();
            if (body == null) return false;
            AI.SelectMaterials(new List<ClientCard> { body });
            return true;
        }

        // A fusion from hand can leave a Cyber Dragon in the Graveyard
        // without using the normal summon. Restart through Core instead of
        // waiting for an unrelated Level 5 to make the extender useful.
        private bool RepairStarter()
        {
            if (Duel.Player != 0 || normalSpent || usedCore || !Ready()
                || Hand(CardId.Core) || Monster(CardId.Core) || !Searchable(CardId.Core)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Core)
                || !Bot.MonsterZone.Take(5).Any(c => c == null)
                || !Bot.Graveyard.Any(c => c.CurrentCode == CardId.Dragon
                    || c.IsCode(CardId.Core, CardId.Nachster, CardId.Herz) && !c.IsDisabled())) return false;
            repairTarget = CardId.Core;
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            if (repairTarget == CardId.Core)
            {
                int add = options.IndexOf(Util.GetStringId(CardId.Repair, 0));
                if (add >= 0) return add;
            }
            return base.OnSelectOption(options);
        }

        private bool SalvagePair()
        {
            if (!Util.IsTurn1OrMain2() || machineOnly || extraMachineOnly || Bot.GetMonsterCount() != 2) return false;
            var pair = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Effect)
                && c.IsCode(CardId.Core, CardId.Luminous, CardId.Dragon, CardId.Chimera, CardId.Wurm,
                    CardId.Nachster, CardId.Knight, CardId.Herz, CardId.Convex, CardId.Disablaster)).ToList();
            if (pair.Count != 2 || Util.GetBotAvailZonesFromExtraDeck(pair, CardType.Link) == 0) return false;
            if (Monster(CardId.Core) && Monster(CardId.Nachster) && DefaultCheckWhetherBotCanSearch()) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool SummonNova()
        {
            if (Monster(CardId.Nova)) return false;
            // Spend two *other* Level 5 Machines before combat. Save an attacking
            // Rampage for its additional swings unless damage has been locked out.
            var pairs = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 5, 2, false, IsLevelFive);
            var pair = pairs.Where(m => !LiveBattle() || !m.Any(c => c.Id == CardId.Rampage && c.IsAttack()))
                .OrderByDescending(m => m.Count(c => c.Id == CardId.Wurm || c.Id == CardId.Rampage))
                .ThenBy(m => m.Sum(c => c.Attack)).FirstOrDefault();
            if (pair == null) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool CamelliaEffect()
        {
            if (Card.Location != CardLocation.Grave || Enemy.GetMonsterCount() >= 5
                || ActivateDescription != Util.GetStringId(CardId.Camellia, 1)) return false;
            return Enemy.GetFaceupMonsters().Any(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (previousControler != 0 || currentControler != 0 || previousLocation != (int)CardLocation.Extra
                || currentLocation != (int)CardLocation.MonsterZone || card == null || card.Data == null || card.Data.Attack <= 0)
                return;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Luminous, CardId.Bond)
                && card.Id == CardId.Rampage && !normalSpent && !usedCore
                && !Monster(CardId.Little) && !Monster(CardId.Genius) && !Monster(CardId.Knuckle) && !Monster(CardId.Knight))
                earlyRampage = true;
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Bond)
                && !Duel.IsCurrentSolvingChainNegated())
                bondDamagePending = true;
        }

        private bool DisableWindaForBond()
        {
            // Once Chimera resolves, the graveyard pair can make Rampage even
            // after Knight and Chimera leave the field to make S:P.
            if (!chimeraGraveFusion || Duel.Player != 0 || Duel.MainPhase == null
                || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                || Duel.CurrentChain.Count != 0 || CurrentTiming != -1 || AI.SelectingEffectYn
                || ActivateDescription != 0 || Card.Controller != 0 || Card.Location != CardLocation.SpellZone
                || !Card.IsFacedown() || DefaultTrapWillBeNegated() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || DefaultCheckAllAvailableSpellColumnNegated()) return false;
            var windas = Enemy.GetFaceupMonsters().Where(ActiveWinda).ToList();
            if (windas.Count != 1 || windas[0].IsShouldNotBeTarget() || windas[0].IsShouldNotBeSpellTrapTarget()
                || machineOnly || extraMachineOnly || !Bot.HasInExtra(CardId.Little) || !Bot.HasInExtra(CardId.Rampage)
                || !Monster(CardId.Knight) || !Monster(CardId.Chimera) || !Hand(CardId.Bond) || !PowerBondEffect()
                || DefaultCheckWhetherCardIdIsNegated(CardId.Bond) || resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                || Enemy.HasInSpellZone(new[] { _CardId.ImperialOrder, _CardId.AntiSpellFragrance, _CardId.ImperialIronWall,
                    (int)Enums.Floodgate.Necrovalley, (int)Enums.Floodgate.VanitysEmptiness }, true, true)
                || Bot.GetGraveyardMonsters().Count(c => c.HasSetcode(0x1093) && c.HasRace(CardRace.Machine)) < 2)
                return false;
            var pair = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.Knight, CardId.Chimera)).ToList();
            if (Util.GetBotAvailZonesFromExtraDeck(pair, CardType.Link) == 0) return false;
            AI.SelectCard(windas[0]);
            return true;
        }

        private bool PowerBondEffect()
        {
            if (Card.Id == CardId.Bond && DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            // The End Phase damage survives using Rampage as Xyz material.
            // Avoid stacking it, and budget for Eternity if it is the only offer.
            if (bondDamagePending || earlyRampage && (Monster(CardId.Rampage) || usedLuminousFusion && !LiveBattle())
                || Monster(CardId.Knight) && Monster(CardId.Chimera)
                && !(TributeRoute() && Hand(CardId.Dragon) && Grave(CardId.Herz) && Grave(CardId.Wurm))
                && (!usedChimera && Searchable(CardId.Bond) || Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Genius, CardId.Knuckle, CardId.Little)))) return false;
            int risk = Bot.ExtraDeck.Where(c => c.Data != null && c.HasType(CardType.Fusion))
                .Select(c => c.Data.Attack).DefaultIfEmpty(0).Max();
            return Bot.LifePoints > risk;
        }

        // Regulus can equip the exact same cards that normally make a Link pair.
        // An equipped Chimera or Knight is no longer a usable monster.
        private bool Monster(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool UseMaterials(params int[] materials)
        {
            var bodies = Bot.GetFaceupMonsters().Where(c => materials.Contains(c.Id)).ToList();
            if (materials.Any(id => !bodies.Any(c => c.Id == id))) return false;
            AI.SelectMaterials(materials.Select(id => bodies.First(c => c.Id == id)).ToList());
            return true;
        }

        // Keep the second Rampage and the quick-play Fusion for a later chain
        // when an ordinary Tribute Summon can already supply Nova's second body.
        private bool TributeRoute()
        {
            return Monster(CardId.Knight) && !Monster(CardId.Eternity) && !Monster(CardId.Core)
                && !usedCore && Bot.HasInExtra(CardId.Nova) && Bot.HasInExtra(CardId.Infinity)
                && (Hand(CardId.Cyberload) || !Bot.HasInDeck(CardId.Cyberload))
                && (Hand(CardId.Dragon) || !usedHerz && Searchable(CardId.Dragon));
        }

        private bool TributeDragon()
        {
            return TributeRoute() && Monster(CardId.Chimera) && Monster(CardId.Rampage);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (min == 1 && max >= 1 && TributeDragon())
            {
                var spent = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                    && c.Id == CardId.Chimera);
                if (spent != null) return new List<ClientCard> { spent };
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        private bool SaveEternity()
        {
            if (!Monster(CardId.Eternity) || !Monster(CardId.Chimera) || !Grave(CardId.Core)
                || !Hand(CardId.Bond) || usedWurm || !usedChimera || !Live(CardId.Dragon)) return false;
            // Keep Eternity as a protected body when there is no Rank 10 finish,
            // or when ranking up would trade a live interruption for Rocket.
            return !Live(CardId.Jizukiru) || !Bot.HasInExtra(CardId.Knuckle)
                || !Bot.HasInExtra(CardId.Gustav) || !Bot.HasInExtra(CardId.Rocket)
                || Hand(CardId.Cyberload) && !Hand(CardId.Jizukiru) && !RailPlan();
        }

        private bool KnightEffect()
        {
            if (Ready() && ActivateDescription == Util.GetStringId(CardId.Knight, 1) && SaveEternity())
            {
                AI.SelectCard(CardId.Core);
                AI.SelectNextCard(CardId.Chimera);
                return true;
            }
            if (Ready() && ActivateDescription == Util.GetStringId(CardId.Knight, 1) && Monster(CardId.Wurm) && Grave(CardId.Chimera)
                && !Monster(CardId.Chimera) && !usedChimera && !Monster(CardId.Genius) && !Monster(CardId.Rampage))
            {
                AI.SelectCard(CardId.Chimera);
                AI.SelectNextCard(CardId.Wurm);
                return true;
            }
            if (!Ready() || !Field(CardId.Realm) || !AI.SelectingEffectYn && ActivateDescription != Util.GetStringId(CardId.Knight, 0))
                return false;
            AI.SelectCard(CardId.Realm);
            return true;
        }

        private bool ChimeraEffect()
        {
            if (Card.Location == CardLocation.Grave) return Bot.HasInDeck(CardId.Wurm);
            if (!Ready() || usedChimera || !Searchable(CardId.Bond)) return false;
            AI.SelectCard(CardId.Night, CardId.Realm, CardId.Rev, CardId.Emergency, _CardId.InfiniteImpermanence);
            return true;
        }

        private bool WurmEffect()
        {
            if (usedWurm) return false;
            int send = earlyRampage && Monster(CardId.Rampage) ? CardId.Nachster
                : TributeRoute() && Grave(CardId.Chimera) ? CardId.Herz
                : Monster(CardId.Knight) ? (RailPlan() || Monster(CardId.Eternity) ? CardId.Dragon : CardId.Luminous)
                : Monster(CardId.Knuckle) ? CardId.Luminous : Monster(CardId.Eternity) ? CardId.Nachster : CardId.Herz;
            AI.SelectCard(send, CardId.Dragon, CardId.Nachster);
            return true;
        }

        private bool NightEffect()
        {
            if (Card.Location != CardLocation.Grave) return !Monster(CardId.Chimera) && !Field(CardId.Night)
                && !(Monster(CardId.Knight) && Grave(CardId.Chimera) && !usedChimera) && EnemyBoard();
            if (TributeRoute() && Hand(CardId.Dragon) || Monster(CardId.Knight) && !Monster(CardId.Dawn)
                && !Monster(CardId.Eternity) && Grave(CardId.Chimera) && Monster(CardId.Rampage))
                return false;
            int search = Monster(CardId.Genius) ? CardId.Traveler : CardId.Regulus;
            if (!Searchable(search) || Hand(search)) return false;
            int cost = NightDiscard(Bot.Hand.Select(c => c.Id).ToList(), Monster(CardId.Knuckle) && Monster(CardId.Eternity));
            if (cost == 0) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool RailPlan()
        {
            // Ranking up costs another card. Prefer the compact line when
            // there is no redundant card to pay for the extra interruption.
            return Live(CardId.Traveler) && Searchable(CardId.Switchyard) && Live(CardId.Convex)
                && (Hand(CardId.Traveler) || Hand(CardId.Rev) || Bot.Hand.GroupBy(c => c.Id).Any(group => group.Count() > 1));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone && infiniteImpermanenceNegatedColumns.Count > 0
                && (cardId == CardId.Bond || cardId == 0 && chimeraGraveFusion && Hand(CardId.Bond)))
            {
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    available &= ~(1 << column);
                return available & Zones.SpellZones;
            }
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Wurm || cardId == CardId.Eternity) return available & 0x0a;
                var genius = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Genius);
                if (genius != null && (cardId == CardId.Knight || cardId == CardId.Traveler))
                    return available & genius.GetLinkedZones();
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool TravelerEffect()
        {
            if (Card.Location == CardLocation.Grave && !usedTraveler && Monster(CardId.Eternity)
                && Grave(CardId.Regulus) && !Monster(CardId.Genius) && Bot.HasInExtra(CardId.Gustav))
            {
                AI.SelectCard(CardId.Regulus);
                return true;
            }
            if (!Monster(CardId.Genius)) return false;
            if (Card.Location == CardLocation.Hand) return Searchable(CardId.Switchyard) || Grave(CardId.Switchyard);
            if (usedTraveler || !Field(CardId.Switchyard) || !Grave(CardId.Knight)) return false;
            AI.SelectCard(CardId.Knight);
            return true;
        }

        private bool RankUp()
        {
            if (!Monster(CardId.Gustav)) return false;
            int cost = RocketDiscard(Bot.Hand.Select(c => c.Id).ToList());
            if (cost == 0 || !UseMaterials(CardId.Gustav)) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool CamelliaSummon()
        {
            if (!Monster(CardId.Genius) || !Monster(CardId.Knight)) return false;
            if (Monster(CardId.Nova) && Monster(CardId.Eternity)) return UseMaterials(CardId.Eternity, CardId.Knight);
            if (Monster(CardId.Core) && Hand(CardId.Disablaster)) return UseMaterials(CardId.Core, CardId.Knight);
            return Monster(CardId.Dawn) && UseMaterials(CardId.Genius, CardId.Knight);
        }

        private bool ProtectAttackers()
        {
            // S:P can dodge Mirror Force itself but leaves the other attackers exposed.
            // Regulus can pay with itself and keep the rest of the board in battle.
            if (Duel.Player != 0 || Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle
                || Duel.SolvingChainIndex != 0 || !Respond() || !Ready()
                || Card.Controller != 0 || Card.Location != CardLocation.MonsterZone || !Card.IsFaceup()
                || ActivateDescription != Util.GetStringId(CardId.Regulus, 1)) return false;
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 1 && link.IsActivateCode(_CardId.MirrorForce)
                && link.ActivateLocation == CardLocation.SpellZone && link.RelatedCard == Duel.GetCurrentChainCard()
                && link.RelatedCard.IsFaceup() && !DefaultCheckWhetherCardIsNegated(link.RelatedCard)
                && !Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count)
                && Bot.GetFaceupMonsters().Count(c => c != Card && c.IsAttack()) >= 2;
        }

        private bool RegulusEffect()
        {
            if (Card.Location != CardLocation.Hand) return Ready() && Respond();
            if (Monster(CardId.Genius) || Monster(CardId.Camellia) && Monster(CardId.Dawn)) return false;
            if (Monster(CardId.Spectra) && (Hand(CardId.Disablaster) || Monster(CardId.Disablaster))) return false;
            if (Monster(CardId.Knight) && !Monster(CardId.Genius) && Grave(CardId.Chimera))
                AI.SelectCard(CardId.Chimera);
            else
                AI.SelectCard(CardId.Camellia, CardId.Herz, CardId.Knight, CardId.Chimera, CardId.Core, CardId.Nachster);
            return true;
        }

        private bool RampageEffect()
        {
            if (!Ready() || Card.Location != CardLocation.MonsterZone) return false;
            // Both effects have description zero. The Main Phase ignition mills,
            // while either trigger prompt must have an opposing card to destroy.
            if (!AI.SelectingEffectYn && CurrentTiming == -1 && Duel.CurrentChain.Count == 0
                && Duel.MainPhase != null && Duel.MainPhase.ActivableCards.Contains(Card)) return true;
            return RampageTargets().Any();
        }

        private IEnumerable<ClientCard> RampageTargets()
        {
            return Enemy.GetSpells().Concat(Enemy.GetFaceupMonsters().Where(c => c.HasType(CardType.Trap)))
                .Where(c => c.IsFacedown() || !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        private bool NovaEffect()
        {
            if (Card.Location == CardLocation.Grave) return true;
            if (!Ready() || ActivateDescription != Util.GetStringId(CardId.Nova, 0)) return false;
            if (Monster(CardId.Knight) && !Monster(CardId.Genius) && Grave(CardId.Chimera) && !Monster(CardId.Eternity))
                AI.SelectCard(CardId.Dragon, CardId.Rampage);
            else
                AI.SelectCard(CardId.Rampage, CardId.Dragon, CardId.Wurm);
            AI.SelectNextCard(CardId.Nachster, CardId.Dragon, CardId.Herz, CardId.Core);
            return true;
        }

        private bool CanSummonAndReviveWithNachster()
        {
            // Reserve a second Main Monster Zone for Nachster's follow-up.
            return !usedNachsterRevival && !DefaultCheckWhetherCardIdIsNegated(CardId.Nachster)
                && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2
                && !Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                && Bot.GetGraveyardMonsters().Any(c => c.HasRace(CardRace.Machine) && c.IsCanRevive()
                    && (c.Attack == 2100 || c.Defense == 2100));
        }

        private bool NachsterEffect()
        {
            if (Card.Location == CardLocation.Hand)
            {
                if (!Hand(CardId.Herz) && !Hand(CardId.Dragon) && !Hand(CardId.Luminous)) return false;
                AI.SelectCard(CardId.Herz, CardId.Dragon, CardId.Luminous);
                return true;
            }
            if (!Ready()) return false;
            if (earlyRampage && usedLuminousFusion)
                AI.SelectCard(CardId.Rampage, CardId.Dragon, CardId.Luminous, CardId.Nova);
            else
                AI.SelectCard(CardId.Luminous, CardId.Rampage, CardId.Dragon, CardId.Nova);
            return true;
        }

        private bool BlocksNovaRevival(ClientCard card)
        {
            if (card == null || !card.IsFaceup() || DefaultCheckWhetherCardIsNegated(card)) return false;
            if (card.Location == CardLocation.SpellZone)
            {
                const int DragonBusterDestructionSword = 76218313;
                const int RoyalPrison = 26586849, ZefraPath = 5255013, TheMonarchsErupt = 48716527;
                // Nova and its revival need two remaining summons.
                return card.IsCode((int)Enums.Floodgate.SummonLimit) && summonCount > 0
                    || card.IsCode(DragonBusterDestructionSword) && card.EquipTarget != null
                        && card.EquipTarget.Location == CardLocation.MonsterZone && card.EquipTarget.IsFaceup()
                    || card.IsCode(_CardId.SkillDrain, (int)Enums.Floodgate.Necrovalley,
                        (int)Enums.Floodgate.VanitysEmptiness, RoyalPrison, ZefraPath, TheMonarchsErupt,
                        (int)Enums.Floodgate.HollowGiants, (int)Enums.Floodgate.Lose1Turn);
            }

            const int JowgenTheSpiritualist = 41855169, AmorphageSloth = 32687071, AllyOfJusticeQuarantine = 72845813;
            // Ophion allows the Rank 5 Xyz but stops the Level 5 revival.
            if (card.IsCode((int)Enums.Floodgate.EvilswarmOphion)) return card.HasXyzMaterial();
            if (card.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir)) return card.IsDefense();
            // Both Nova and the Dragon it revives are LIGHT, so Heavens permits both.
            return card.IsCode((int)Enums.Floodgate.ElShaddollWinda, (int)Enums.Floodgate.FossilDynaPachycephalo,
                (int)Enums.Floodgate.VanitysFiend, (int)Enums.Floodgate.ArchlordKristya, (int)Enums.Floodgate.VanitysRuler,
                JowgenTheSpiritualist, (int)Enums.Floodgate.TheLastWarriorfromAnotherPlanet, (int)Enums.Floodgate.KoakiMeiruDrago,
                (int)Enums.Floodgate.BarrierStatueoftheTorrent, (int)Enums.Floodgate.BarrierStatueoftheDrought,
                (int)Enums.Floodgate.BarrierStatueoftheInferno, (int)Enums.Floodgate.BarrierStatueoftheStormwinds,
                (int)Enums.Floodgate.BarrierStatueoftheAbyss, AllyOfJusticeQuarantine, AmorphageSloth,
                _CardId.AmorphageGoliath, (int)Enums.Floodgate.NekrozofUnicore, (int)Enums.Floodgate.UrsarcticSeptentrion);
        }

        private bool ReserveDragonForNova()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                || Bot.GetMonsterCount() != 2 || !Monster(CardId.Wurm) || !Monster(CardId.Luminous)
                || !Bot.HasInExtra(CardId.Nova) || DefaultCheckWhetherCardIdIsNegated(CardId.Nova)
                || Enemy.MonsterZone.Any(BlocksNovaRevival) || Enemy.SpellZone.Any(BlocksNovaRevival)) return false;
            return Bot.Graveyard.Count(c => c.Id == CardId.Dragon && c.IsCanRevive()) == 1
                && Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 5, 2, false, IsLevelFive).Any();
        }

        private bool HerzEffect()
        {
            // With the other Dragon already drawn, taking the only graveyard
            // copy leaves Nova reviving Herz instead of a 2100 ATK attacker.
            // The native yes/no prompt can omit the description before the link is recorded.
            if (Card.Location == CardLocation.Grave && (ActivateDescription == Util.GetStringId(CardId.Herz, 2)
                || AI.SelectingEffectYn && ActivateDescription == -1)
                && Hand(CardId.Dragon) && Bot.DeckTrackingActive && !Bot.HasInDeck(CardId.Dragon)
                && ReserveDragonForNova() && !Bot.Graveyard.Any(c => c != Card
                    && c.IsCode(CardId.Core, CardId.Herz, CardId.Nachster, CardId.Wurm))) return false;

            // Herz used as the first Fusion material would add only Dragon.
            // Keep its once-per-turn retrieval for the second copy sent with Core.
            if (Card.Location == CardLocation.Grave)
                return !earlyRampage || Grave(CardId.Core) || !Bot.HasInDeck(CardId.Core)
                    || !Bot.HasInDeck(CardId.Herz) || !Monster(CardId.Rampage);
            return Monster(CardId.Wurm);
        }

        private bool RampageStarter()
        {
            return !usedCore && !normalSpent && !Hand(CardId.Core) && !Monster(CardId.Core)
                && !Hand(CardId.Realm) && !Field(CardId.Realm) && !Monster(CardId.Nachster)
                && !usedHerz && Bot.HasInDeck(CardId.Core) && Bot.HasInDeck(CardId.Herz)
                && Bot.HasInExtra(CardId.Rampage) && (Hand(CardId.Herz) || Hand(CardId.Dragon)
                    || Hand(CardId.Nachster) || Hand(CardId.Luminous));
        }

        private bool FuseBeforeNachster()
        {
            // Discarding Herz for an unsupported Nachster spends its retrieval
            // before Rampage can send Core. Use Nachster as the material instead.
            return Card.Location == CardLocation.MonsterZone && !AI.SelectingEffectYn && CurrentTiming == -1
                && ActivateDescription == Util.GetStringId(CardId.Luminous, 1) && Ready() && !usedLuminousFusion
                && Hand(CardId.Nachster) && Hand(CardId.Herz) && !CanSummonAndReviveWithNachster()
                && RampageStarter() && DefaultCheckWhetherBotCanSearch()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                && !Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Rampage)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Herz)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Core);
        }

        private bool AttackBeforeDawn()
        {
            // Dawn has no ATK. Keep the attack on a clear board, but take the
            // protection now when there is backrow or a developed board to defend.
            if (!LiveBattle() || !Bot.HasInExtra(CardId.Dawn) || Enemy.GetSpellCount() != 0
                || !Card.IsFaceup() || !Card.IsAttack() || Card.Attacked || Card.Attack <= 0
                || Bot.GetMonsters().Any(c => c != Card && !(c.IsFaceup() && c.IsCode(CardId.Herz, CardId.Nachster))))
                return false;
            return Enemy.GetMonsterCount() == 0 || Enemy.GetMonsterCount() == 1
                && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < Card.Attack
                    && (c.HasType(CardType.Normal) || c.IsDisabled()) && !c.IsMonsterInvincible());
        }

        private bool StarterNeedsSearch()
        {
            // Removing one monster cannot lift a separate restriction on searching.
            if (Duel.Player != 0 || !DefaultCheckWhetherBotCanDraw() || DefaultCheckAllAvailableSpellColumnNegated()
                || Enemy.HasInSpellZone(new[] { _CardId.Mistake, _CardId.DeckLockdown, _CardId.DoomZDestruction }, true, true)
                || !Bot.MonsterZone.Take(5).Any(c => c == null)) return false;
            if (Hand(CardId.Realm) && !Field(CardId.Realm) && !Grave(CardId.Chimera)
                && Bot.HasInDeck(CardId.Chimera)) return true;
            return !usedCore && !normalSpent && !DefaultCheckWhetherCardIdIsNegated(CardId.Core)
                && Bot.HasInDeck(CardId.Realm) && (Hand(CardId.Core) || Hand(CardId.Emergency) && Bot.HasInDeck(CardId.Core));
        }

        private bool ActiveWinda(ClientCard card)
        {
            return card.IsCode((int)Enums.Floodgate.ElShaddollWinda) && !DefaultCheckWhetherCardIsNegated(card);
        }

        private bool CoreBeforeDragon()
        {
            // Dragon would spend Winda's one summon. Core can bring out Luminous
            // to disable her and keep the offered Dragon in hand for Fusion.
            MainPhase menu = Duel.MainPhase;
            if (Duel.Player != 0 || menu == null || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                || CurrentTiming != -1 || AI.SelectingEffectYn || Duel.CurrentChain.Count != 0
                || Card.Controller != 0 || Card.Location != CardLocation.Grave || usedCore || !Ready()
                || ActivateDescription != Util.GetStringId(CardId.Core, 1) || Bot.GetMonsterCount() != 0) return false;
            return menu.SpecialSummonableCards.Any(c => c.Id == CardId.Dragon && Bot.Hand.Contains(c))
                && !menu.SpecialSummonableCards.Any(c => c.Id == CardId.Luminous && Bot.Hand.Contains(c))
                && !usedLuminousDisable && !usedLuminousFusion && Bot.HasInDeck(CardId.Luminous)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Luminous)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                && Bot.HasInExtra(new[] { CardId.Dawn, CardId.Rampage })
                && Enemy.GetFaceupMonsters().Count(ActiveWinda) == 1;
        }

        private bool LuminousPartner()
        {
            // A spare normal summon can move the intended partner out of hand before battle.
            return Monster(CardId.Nachster) || Hand(CardId.Herz) || Hand(CardId.Dragon)
                || Duel.Phase == DuelPhase.Main2 && Monster(CardId.Herz) && Bot.HasInExtra(CardId.Dawn);
        }

        private bool CanSummonAfterWinda(ClientCard luminous)
        {
            // Luminous just used the allowed summon. Only lift the limit for a live follow-up.
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                || !Bot.GetFaceupMonsters().Contains(luminous) || DefaultCheckWhetherCardIsNegated(luminous)
                || Enemy.HasInSpellZone((int)Enums.Floodgate.VanitysEmptiness, true, true)) return false;
            if (!usedLuminousFusion && Util.GetBotAvailZonesFromExtraDeck(luminous, CardType.Fusion) != 0
                && (RampageStarter() || LuminousPartner() && Bot.HasInExtra(new[] { CardId.Dawn, CardId.Rampage })))
                return true;

            // Luminous is the other Cyber Machine for Wurm. Its once-per-duel
            // summon needs a free Main Monster Zone and a cost that reaches the GY.
            if (usedWurm || DefaultCheckWhetherCardIdIsNegated(CardId.Wurm) || !luminous.HasRace(CardRace.Machine)
                || !Bot.MonsterZone.Take(5).Any(c => c == null)) return false;
            if (!Hand(CardId.Wurm) && (!Grave(CardId.Wurm) || Enemy.HasInSpellZone(
                new[] { (int)Enums.Floodgate.Necrovalley, (int)Enums.Floodgate.SoulDrain }, true, true))) return false;
            var costs = new[] { CardId.Herz, CardId.Dragon, CardId.Nachster, CardId.Core, CardId.Luminous };
            return Bot.HasInDeck(costs) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                || Bot.HasInHand(costs) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand);
        }

        private bool LuminousEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Luminous, 0))
                return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled());
            if (usedLuminousFusion || ActivateDescription != Util.GetStringId(CardId.Luminous, 1)) return false;
            if (RampageStarter()) return true;
            return LuminousPartner() && !AttackBeforeDawn();
        }

        private bool ReviveKaiju()
        {
            if (Card.Location != CardLocation.MonsterZone || !Ready() || !Monster(CardId.Dawn) || !Grave(CardId.Jizukiru)) return false;
            AI.SelectCard(CardId.Knuckle);
            AI.SelectNextCard(CardId.Jizukiru);
            return true;
        }

        private bool GustavEffect()
        {
            if (!Ready()) return false;
            AI.SelectCard(CardId.Convex, CardId.Eternity);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Convex, 2))
                return Monster(CardId.Traveler) || Bot.HasInExtra(CardId.Nova) && Bot.GetFaceupMonsters().Any(IsLevelFive);
            if (desc == Util.GetStringId(CardId.Rocket, 3)) return true;
            if (desc == Util.GetStringId(CardId.Spectra, 1)) return EnemyBoard();
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Herz && Monster(CardId.Spectra) || cardId == CardId.Nachster && earlyRampage
                || cardId == CardId.FinalStrike)
                && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        // A friendly Cyber Dragon already enables Fortress. Protect at least
        // two other Machines. Removing Core can still save them if a first
        // contact Fusion consumes the friendly name.
        private bool ExposedMachine(ClientCard card)
        {
            if (!card.HasRace(CardRace.Machine) || !card.HasType(CardType.Monster) ||
                card.HasOriginalType(CardType.Pendulum | CardType.Token) ||
                card.HasType(CardType.Pendulum | CardType.Token) ||
                card.CurrentCode == CardId.Dragon || card.Id == CardId.Dragon)
                return false;
            return !card.IsCode(CardId.Core, CardId.Herz, CardId.Nachster, CardId.Wurm) ||
                DefaultCheckWhetherCardIsNegated(card);
        }

        private bool StopContact()
        {
            if (Duel.Player != 1 || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                !Respond() || Card.Controller != 0 || !Bot.MonsterZone.Contains(Card) ||
                !Card.IsFaceup() || Card.OverlayCount == 0 || !Ready() ||
                ActivateDescription != (Card.Id == CardId.Rocket ? Util.GetStringId(CardId.Rocket, 1) : 0) ||
                Enemy.GetMonsterCount() != 1)
                return false;
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone ||
                link.ActivateId != CardId.Core || link.ActivateDescription != Util.GetStringId(CardId.Core, 0))
                return false;
            ClientCard core = link.RelatedCard;
            return core != null && core == Duel.GetCurrentChainCard() && core.Controller == 1 &&
                Enemy.MonsterZone.Contains(core) && core.IsFaceup() && !DefaultCheckWhetherCardIsNegated(core) &&
                (core.CurrentCode == CardId.Dragon || core.CurrentCode == CardId.Core) &&
                !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone) &&
                Bot.GetFaceupMonsters().Count(ExposedMachine) >= 2;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            avariceOffer = avariceTarget = null;
            if (Duel.CurrentChainInfo.Count == 1 && Duel.CurrentChainInfo[0].IsActivateCode(CardId.PotOfAvarice)
                && cards.Any(c => c.Controller == 0 && c.Id == CardId.Infinity && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c)))
                avariceOffer = Duel.CurrentChainInfo[0];
        }

        private bool StopAvarice()
        {
            // Pot needs all five targets at resolution. Remove one with Called
            // and keep Infinity for a later threat. Ash still has first priority.
            ChainInfo pot = avariceOffer;
            if (pot == null || Duel.CurrentChainInfo.Count != 1 || Duel.CurrentChainInfo[0] != pot
                || pot.ActivatePlayer != 1 || pot.ActivateLocation != CardLocation.SpellZone || !Respond()
                || pot.RelatedCard != Duel.GetCurrentChainCard() || DefaultCheckWhetherCardIsNegated(pot.RelatedCard)
                || Duel.NegatedChainIndexList.Contains(1) || ActivateDescription != 0 || Card.Controller != 0
                || Card.Location != CardLocation.SpellZone || !Card.IsFacedown() || DefaultSpellWillBeNegated()
                || DefaultCheckWhetherSpellActivateWillBeNegated(Card) || resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                || Enemy.HasInSpellZone(new[] { _CardId.ImperialIronWall, (int)Enums.Floodgate.Necrovalley }, true, true)
                || Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)) return false;
            if (pot.Targets.Count != 5 || pot.Targets.Distinct().Count() != 5
                || !pot.Targets.All(c => c != null && c.Controller == 1 && c.Location == CardLocation.Grave
                    && Enemy.Graveyard.Contains(c) && c.IsMonster())
                || !pot.Targets.Any(c => c.Id != CardId.Infinity)) return false;
            avariceTarget = pot;
            return true;
        }

        private bool InfinityEffect()
        {
            if (!Ready()) return false;
            if (Duel.CurrentChain.Count != 0) return Respond();
            ClientCard target = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeMonsterTarget()).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null && Monster(CardId.Dawn) && Monster(CardId.Regulus) && !Monster(CardId.Genius) && !LiveBattle())
                target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Knight && c.IsAttack());
            if (target == null && earlyRampage && !LiveBattle())
                target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Nachster && c.IsAttack());
            if (target == null && Monster(CardId.Spectra))
                target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Herz && c.IsAttack());
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool LittleEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Little, 0))
            {
                ClientCard target = Util.GetBestEnemyCard();
                if (target == null || !Util.IsTurn1OrMain2()) return false;
                AI.SelectCard(target);
                return true;
            }
            if (!Respond() || !Enemy.GetFaceupMonsters().Any()) return false;
            AI.SelectCard(CardId.Little);
            AI.SelectNextCard(Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).First());
            return true;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.FinalStrike && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Limiter);
            if (strikeSource != 0 && source == strikeSource)
            {
                if (hint == HintMsg.SpSummon)
                {
                    if (cards.Any(c => c.Controller == 0 && c.Id == CardId.FinalStrike))
                        return Prefer(cards, min, max, CardId.FinalStrike);
                    strikeSource = 0;
                }
                else if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Dragon, CardId.Luminous, CardId.Jizukiru);
            }
            if (source == CardId.Emergency) return Prefer(cards, min, max,
                emergencyTarget == 0 ? CardId.Core : emergencyTarget, CardId.Core, CardId.Luminous, CardId.Dragon);
            if (source == CardId.Camellia && hint == HintMsg.ToGrave) return Threat(cards, min, max);
            if (source == CardId.Core && hint == HintMsg.AddToHand) return Prefer(cards, min, max,
                Monster(CardId.Rampage) && !earlyRampage ? (Monster(CardId.Genius) ? CardId.Repair : CardId.Cyberload) : CardId.Realm,
                CardId.Emergency, CardId.Rev);
            if (source == CardId.Core && hint == HintMsg.SpSummon && min == 1 && max == 1)
            {
                // Core may already be banished as cost by the time its link is recorded.
                ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                if (link == null || !link.HasLocation(CardLocation.Grave | CardLocation.Removed)
                    || link.ActivateDescription != Util.GetStringId(CardId.Core, 1)
                    && !(link.ActivateDescription == -1 && link.ActivateLocation == CardLocation.Grave)) return null;
                var offered = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                // Core's summon consumes Winda's allowance. Luminous can disable
                // her on summon, while Nachster cannot follow with a revival.
                bool limited = Enemy.GetFaceupMonsters().Any(ActiveWinda);
                return !limited && CanSummonAndReviveWithNachster()
                    ? Prefer(offered, min, max, CardId.Nachster, CardId.Luminous, CardId.Dragon)
                    : Prefer(offered, min, max, CardId.Luminous, CardId.Dragon, CardId.Nachster);
            }
            if (source == CardId.Future)
            {
                if (hint == HintMsg.SpSummon)
                {
                    futureMaterials.Clear();
                    return Prefer(cards, min, max, CardId.Eternity);
                }
                // The core can request materials one by one. Keep the two
                // machines distinct so Herz can return Core after resolution.
                int[] route = futureRail ? new[] { CardId.Traveler, CardId.Regulus, CardId.Dragon }
                    : new[] { CardId.Core, CardId.Herz, CardId.Dragon };
                var materials = route.Where(id => !futureMaterials.Contains(id))
                    .Select(id => cards.FirstOrDefault(c => c.Id == id && c.Controller == 0))
                    .Where(c => c != null).Take(max).ToList();
                if (materials.Count < min || materials.Count == 0) return null;
                foreach (ClientCard body in materials) futureMaterials.Add(body.Id);
                return materials;
            }
            if (source == CardId.Cyberload)
                return Prefer(cards, min, max, hint == HintMsg.SpSummon ? CardId.Rampage : CardId.Core, CardId.Luminous, CardId.Wurm);
            if (source == CardId.Night) return Prefer(cards, min, max, Monster(CardId.Genius) ? CardId.Traveler : CardId.Regulus);
            if (source == CardId.Traveler) return Prefer(cards, min, max, CardId.Switchyard, CardId.Knight);
            if (source == CardId.Convex)
            {
                if (Monster(CardId.Traveler) && Bot.HasInExtra(CardId.Gustav))
                    return Prefer(cards, min, max, CardId.Traveler);
                if (min <= 1 && max >= 1)
                {
                    var copy = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                        && c.IsFaceup() && IsLevelFive(c));
                    if (copy != null) return new List<ClientCard> { copy };
                }
            }
            if (source == CardId.Switchyard) return Prefer(cards, min, max, CardId.Convex);
            if (source == CardId.Genius) return Prefer(cards, min, max, CardId.Regulus);
            if (source == CardId.Repair) return Prefer(cards, min, max,
                repairTarget == CardId.Core ? CardId.Core : CardId.Disablaster, CardId.Disablaster, CardId.Core);
            if (source == CardId.Spectra && hint == HintMsg.Remove)
                return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, CardId.Bond, CardId.Realm, CardId.Repair);
            if (source == CardId.Realm) return Prefer(cards, min, max, CardId.Chimera, CardId.Wurm);
            if (source == CardId.Chimera && hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Wurm);
            if (source == CardId.Herz)
            {
                ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                if (hint == HintMsg.AddToHand && min == 1 && max == 1 && link != null
                    && link.ActivateDescription == Util.GetStringId(CardId.Herz, 2) && ReserveDragonForNova())
                {
                    var alternate = cards.Where(c => c.Controller == 0 && (c.Location == CardLocation.Deck
                        || c.Location == CardLocation.Grave && c.Id != CardId.Dragon)).ToList();
                    var pick = Prefer(alternate, min, max, CardId.Dragon, CardId.Core, CardId.Nachster, CardId.Herz, CardId.Wurm);
                    if (pick != null) return pick;
                }
                return Prefer(cards, min, max, Grave(CardId.Core) && !Monster(CardId.Wurm)
                    ? CardId.Core : CardId.Dragon, CardId.Dragon, CardId.Core);
            }
            if (source == CardId.Wurm) return Prefer(cards, min, max, CardId.Realm, CardId.Emergency, CardId.Rev);
            if (source == CardId.Luminous && hint == HintMsg.Disable)
            {
                ChainInfo link = RouteLink();
                if (min != 1 || max != 1 || Duel.SolvingChainIndex != 0 || link == null
                    || link.ActivateLocation != CardLocation.MonsterZone || link.RelatedCard != Duel.GetCurrentChainCard()
                    || link.ActivateDescription != Util.GetStringId(CardId.Luminous, 0)) return null;
                var targets = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup() && !c.IsDisabled() && (c.HasType(CardType.Effect) || c.HasOriginalType(CardType.Effect)))
                    .ToList();
                if (targets.Count > 1 && StarterNeedsSearch())
                {
                    var locks = Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()
                        && c.IsCode(_CardId.ThunderKingRaiOh, _CardId.ThunderDragonColossus)).ToList();
                    if (locks.Count == 1 && targets.Contains(locks[0]))
                        return new List<ClientCard> { locks[0] };
                }
                if (targets.Count > 1 && targets.Any(ActiveWinda) && CanSummonAfterWinda(link.RelatedCard))
                {
                    var windas = Enemy.GetFaceupMonsters().Where(ActiveWinda).ToList();
                    if (windas.Count == 1 && targets.Contains(windas[0]))
                        return new List<ClientCard> { windas[0] };
                }
                return Threat(targets, min, max);
            }
            if (source == CardId.Rampage && hint == HintMsg.Destroy)
            {
                ChainInfo link = RouteLink();
                if (Duel.SolvingChainIndex != 0 || link == null || link.ActivateLocation != CardLocation.MonsterZone
                    || link.RelatedCard != Duel.GetCurrentChainCard()) return null;
                // The offered maximum already reflects the number of materials.
                // Face-down cards need only a public zone and controller.
                var targets = cards.Where(c => c.Controller == 1 && (c.Location == CardLocation.SpellZone
                    || c.Location == CardLocation.MonsterZone && c.IsFaceup() && c.HasType(CardType.Trap)))
                    .Distinct().OrderByDescending(c => c.IsFaceup() && !c.IsDisabled() && c.IsFloodgate())
                    .ThenByDescending(c => c.IsFaceup()).Take(max).ToList();
                return targets.Count >= min && targets.Count > 0 ? targets : null;
            }
            if (source == CardId.Rampage && hint == HintMsg.ToGrave)
            {
                if (Monster(CardId.Knuckle) && Grave(CardId.Jizukiru) && Grave(CardId.Luminous))
                    return Prefer(cards, min, max, CardId.Nachster);
                // A Realm opener uses Herz to find Core and Cyberload. The second
                // Rampage sets up Nova and Nachster, reserving a Level 10 for Knuckle.
                bool realmStart = !TributeDragon() && !Monster(CardId.Wurm) && !Monster(CardId.Eternity)
                    && !Grave(CardId.Core) && (!Grave(CardId.Herz) || earlyRampage && !usedHerz)
                    && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Rampage) == 1;
                ClientCard first = cards.FirstOrDefault(c => c.Id == (realmStart ? CardId.Herz : Monster(CardId.Knuckle) ? CardId.Jizukiru : CardId.Luminous));
                ClientCard second = cards.FirstOrDefault(c => c.Id == (realmStart || Monster(CardId.Genius) && Grave(CardId.Nachster) ? CardId.Core : CardId.Nachster));
                if (min <= 2 && max >= 2 && first != null && second != null)
                    return new List<ClientCard> { first, second };
                int count = cards.Count >= 2 && max >= 2 ? 2 : min;
                return Prefer(cards, count, max, CardId.Nachster, CardId.Luminous, CardId.Herz, CardId.Dragon);
            }
            if (source == CardId.Bond || source == CardId.Luminous || source == CardId.Nova)
            {
                if (hint == HintMsg.SpSummon)
                {
                    var fusion = Prefer(cards, min, max, source == CardId.Bond ? CardId.Rampage
                        : source == CardId.Nova ? CardId.Eternity : RampageStarter() ? CardId.Rampage : CardId.Dawn,
                        CardId.Rampage);
                    ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                    if (link != null && fusion != null && fusion.Count == 1 && fusion[0].Location == CardLocation.Extra
                        && (source == CardId.Luminous && link.ActivateLocation == CardLocation.MonsterZone
                            && link.ActivateDescription == Util.GetStringId(CardId.Luminous, 1)
                            || source == CardId.Bond && link.ActivateLocation == CardLocation.SpellZone
                            && link.ActivateDescription == 0 && fusion[0].Id == CardId.Rampage))
                    {
                        fusionLink = link;
                        fusionTarget = fusion[0].Id;
                        // Only the Luminous ignition fixes a material for Rampage in advance.
                        fusionMaterialCount = source == CardId.Luminous && fusionTarget == CardId.Rampage ? 1 : 0;
                    }
                    return fusion;
                }
                if (hint == HintMsg.FusionMaterial)
                {
                    if (source == CardId.Bond && TributeRoute() && Monster(CardId.Chimera))
                    {
                        if (min == 0 && cancelable) return new List<ClientCard>();
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(),
                            min, max, CardId.Wurm, CardId.Herz);
                    }
                    if (source == CardId.Bond && Monster(CardId.Wurm))
                    {
                        // Only the two Dragons in the GY. Save Wurm for Nova
                        // and the other Machines for the subsequent revivals.
                        if (min == 0 && cancelable) return new List<ClientCard>();
                        var pair = Prefer(cards, min, max, CardId.Core, CardId.Dragon);
                        if (pair == null && cancelable) return new List<ClientCard>();
                        return pair;
                    }
                    bool tracked = fusionLink != null && fusionLink == Duel.GetCurrentSolvingChainInfo();
                    bool rampage = tracked && fusionTarget == CardId.Rampage;
                    if (rampage && min == 0 && cancelable && (fusionMaterialCount >= RampageTargets().Count()
                        || DefaultCheckWhetherCardIdIsNegated(CardId.Rampage))) return new List<ClientCard>();
                    var materials = Prefer(cards, min, max, source == CardId.Bond ? CardId.Core : CardId.Nachster,
                        CardId.Dragon, CardId.Herz, CardId.Core, CardId.Luminous, CardId.Wurm);
                    if (materials == null) return null;
                    if (rampage && source == CardId.Bond && materials.Any(c => c.Id == CardId.Luminous
                        && c.Location == CardLocation.MonsterZone && c.IsAttack()))
                    {
                        // Chimera can make spent graveyard cards available. Keep the attacking copy.
                        materials = Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                            CardId.Core, CardId.Dragon, CardId.Herz, CardId.Luminous, CardId.Wurm, CardId.Nachster) ?? materials;
                    }
                    if (rampage) fusionMaterialCount += materials.Count;
                    if (tracked && fusionTarget == CardId.Dawn && Duel.Phase == DuelPhase.Main2
                        && materials.Count == 1 && materials[0].Id == CardId.Herz && materials[0].Location == CardLocation.Hand)
                    {
                        // Spend the exposed copy after combat and keep the other for next turn.
                        ClientCard body = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                            && c.IsFaceup() && c.Id == CardId.Herz);
                        if (body != null) materials[0] = body;
                    }
                    return materials;
                }
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return null;
        }
    }
}
