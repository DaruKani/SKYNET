using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("SkyStriker2026", "AI_SkyStriker2026")]
    public class SkyStriker2026Executor : DefaultExecutor
    {
        public class CardId
        {
            public const int Raye = 26077387, Roze = 37351133, Token = 52340445;
            public const int Zero = 76072561, Kagari = 63288573, Hayate = 8491308;
            public const int Shizuku = 90673288, Amatsu = 25072579, Zeke = 75147529;
            public const int Camellia = 63013339, Azalea = 98462037;
            public const int Engage = 63166095, Linkage = 9726840, Lemnisgate = 34433770;
            public const int HornetDrones = 52340444, WidowAnchor = 98338152;
            public const int AshBlossom = 14558127, MaxxC = 23434538, DrollLockBird = 94145021;
            public const int GhostBelle = 73642296, Crossout = 65681983, Rota = 32807846, Fuwalos = 42141493;
            public const int PotOfDesires = 35261759, Upstart = 70368879, Talent = 25311006;
            public const int Vision = 20508881, Fallen = 30271097, Droplet = 24299458, Crown = 98829635;
            public const int Albion = 87746184, Ecclesia = 78397661, Typhon = 93039339;
        }

        private const int AmazonessRescue = 5059914, DominusPurge = 97045738, K9Izuna = 92248362;
        private bool rescueUsed, purgeUsed;
        private const int HarpieSistersTx = 27533198, K9Ripper = 27420823, Georgius = 70522875;
        private bool ripperNegateUsed;
        private readonly HashSet<ClientCard> backrowWipeUsed = new HashSet<ClientCard>();
        private readonly HashSet<int> summonedLinks = new HashSet<int>();
        private bool zeroSpent, rayeTagSpent, zeroJustSummoned, enemySearched, linkageLock, shizukuSearchResolved, albionSentThisTurn;
        private int linkageTarget, tagTarget, recycleClicks, recyclePairs, announceId;
        private ClientCard linkageFuel;
        private bool stealAnchor;
        private int dropletCount;
        private readonly HashSet<ClientCard> crownProtected = new HashSet<ClientCard>();
        private readonly Dictionary<int, ClientCard> crownSelections = new Dictionary<int, ClientCard>();
        private bool rulkallosUsed;
        private readonly HashSet<ClientCard> setThisTurn = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> borrowedMonsters = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> revivedEnemyMonsters = new HashSet<ClientCard>();
        private ClientCard pendingCrown, pendingDropletTarget, pendingAnchor;
        private int pendingCrossoutLink;
        private bool rayeReviveSpent, fallenSpent, normalUsed, rozeHandSpent,rozeGraveSpent;
        private int plannedDropletCount;
        private bool probedSetThisTurn;
        private int probeLifePoints, observedSetDefense;
        private readonly HashSet<ClientCard> spellNegateUsed = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> baronneUsed = new HashSet<ClientCard>();

        public SkyStriker2026Executor(GameAI ai, Duel duel) : base(ai, duel)
        {
            Logger.DebugWriteLine("[SkyStriker2026] rebuild v14-dev (find a starter before setting)");
            LoadKnowledge();
            InitializeScriptRoot();
            // The dispatcher visits every offered activation for each executor.
            // Collect the real prompt first without activating anything.
            AddExecutor(ExecutorType.Activate, () =>
            {
                if (AI.SelectingEffectYn)
                    StartDecision(DecisionKey());
                return false;
            });
            var collector=Executors[Executors.Count-1];
            Executors.RemoveAt(Executors.Count-1);Executors.Insert(0,collector);
            AddExecutor(ExecutorType.Activate,TryOpponentResponse);
            var reaction=Executors[Executors.Count-1];
            Executors.RemoveAt(Executors.Count-1);Executors.Insert(1,reaction);
            Register(ExecutorType.Activate, CardId.AshBlossom, AshStrategic);
            Register(ExecutorType.Activate, CardId.MaxxC, MaxxStrategic);
            Register(ExecutorType.Activate, CardId.GhostBelle, BelleStrategic);
            Register(ExecutorType.Activate, CardId.DrollLockBird, Droll);
            Register(ExecutorType.Activate, CardId.Crossout, Crossout);
            // Native command adapters execute the selected plan step; they
            // must not speculate about effects that have not resolved.
            // Take an already available lethal before spending Main1 resources.
            AddExecutor(ExecutorType.GoToBattlePhase,()=>EvaluateOffer(ExecutorType.GoToBattlePhase,0,EarlyBattleLethal));
            for(int rank=0;rank<RouteDispatchLimit;rank++)
            {
                int slot=rank;
                AddExecutor(ExecutorType.Activate,()=>TryRankedOffer(slot,ExecutorType.Activate));
                AddExecutor(ExecutorType.Summon,()=>TryRankedOffer(slot,ExecutorType.Summon));
                AddExecutor(ExecutorType.SpSummon,()=>TryRankedOffer(slot,ExecutorType.SpSummon));
                AddExecutor(ExecutorType.SpellSet,()=>TryRankedOffer(slot,ExecutorType.SpellSet));
                AddExecutor(ExecutorType.MonsterSet,()=>TryRankedOffer(slot,ExecutorType.MonsterSet));
                AddExecutor(ExecutorType.Repos,()=>TryRankedOffer(slot,ExecutorType.Repos));
            }
            Register(ExecutorType.Activate, CardId.Amatsu, Amatsu);
            Register(ExecutorType.Activate, CardId.WidowAnchor, Anchor);
            Register(ExecutorType.Activate, CardId.Crown, Crown);
            Register(ExecutorType.Activate, CardId.Droplet, Droplet);
            Register(ExecutorType.Activate, CardId.Fallen, Fallen);
            Register(ExecutorType.Activate, CardId.Ecclesia, Ecclesia);
            Register(ExecutorType.Activate, CardId.Albion, Albion);
            Register(ExecutorType.Activate, CardId.Raye, Raye);
            Register(ExecutorType.Activate, CardId.Zero, Zero);
            Register(ExecutorType.Activate, CardId.Kagari, Kagari);
            Register(ExecutorType.Activate, CardId.Hayate, Hayate);
            Register(ExecutorType.Activate, CardId.Shizuku, Shizuku);
            Register(ExecutorType.Activate, CardId.Roze, Roze);
            Register(ExecutorType.Activate, CardId.Linkage, Linkage);
            Register(ExecutorType.Activate, CardId.Lemnisgate, Lemnisgate);
            Register(ExecutorType.Activate, CardId.Zeke, Zeke);
            Register(ExecutorType.Activate, CardId.Camellia, Camellia);
            Register(ExecutorType.Activate, CardId.Azalea, Azalea);
            Register(ExecutorType.Activate, CardId.Typhon, Typhon);

            Register(ExecutorType.Activate, CardId.Engage, Engage);
            Register(ExecutorType.Activate, CardId.Rota, Rota);
            Register(ExecutorType.Activate, CardId.Talent, DrawTalent);
            Register(ExecutorType.Activate, CardId.Vision, DrawVision);
            Register(ExecutorType.Activate, CardId.PotOfDesires, DrawDesires);
            Register(ExecutorType.Activate, CardId.Upstart, DrawUpstart);

            // A Linkage-only opener must set fuel before entering battle.
            Register(ExecutorType.SpellSet, SetBattleFuel);
            Register(ExecutorType.GoToBattlePhase, StartBattle);
            Register(ExecutorType.Activate, CardId.HornetDrones, Drones);
            Register(ExecutorType.Summon, CardId.Raye, NormalAce);
            Register(ExecutorType.Summon, CardId.Roze, NormalAce);
            // Situational Link-2 removal must be considered before consuming
            // Zero or converting one of the two available materials to Link-1.
            Register(ExecutorType.SpSummon, CardId.Azalea, SummonAzalea);
            Register(ExecutorType.SpSummon, CardId.Camellia, SummonCamellia);
            Register(ExecutorType.SpSummon, CardId.Zeke, SummonZeke);
            Register(ExecutorType.SpSummon, CardId.Zero, SummonZero);
            Register(ExecutorType.SpSummon, CardId.Kagari, SummonKagari);
            Register(ExecutorType.SpSummon, CardId.Hayate, SummonHayate);
            Register(ExecutorType.SpSummon, CardId.Shizuku, SummonShizuku);
            Register(ExecutorType.SpSummon, CardId.Amatsu, SummonAmatsu);
            Register(ExecutorType.SpSummon, CardId.Typhon, SummonTyphon);
            // Only an immediate lethal receives early battle priority.
            Register(ExecutorType.GoToBattlePhase, FallbackBattle);
            Register(ExecutorType.SpellSet, SetDefense);
            Register(ExecutorType.Repos, DefaultMonsterRepos);
        }

        // Executor-local forward search. Its state is a projection of
        // public cards and our own inventory, not a second duel engine.
        private const int RouteDepth=90, RouteNodeLimit=32000, RouteEdgeLimit=120000, RouteDispatchLimit=128;
        // One monotonic clock per native decision. Reserve the last half-second
        // for comparing completed plans, binding prompts and returning to GameAI.
        private const int DecisionLimitMs = 25000;
        private const int DispatchReserveMs = 500;
        private const int SearchLimitMs = DecisionLimitMs - DispatchReserveMs;
        private sealed class SearchBudget
        {
            public Stopwatch Clock;
            public bool TimedOut, SampledPayments;
            public int SearchUntilMs = SearchLimitMs;
            public readonly Dictionary<string,FinishPlan> Combat=new Dictionary<string,FinishPlan>();
            public int Nodes, Edges;
            public long FinishWork, Preparations, NextProgress=500;
            public long ExpandedPreparations, DuplicatePreparations, CombatHits;
            public bool Limited;
        }
        private SearchBudget searchBudget;
        private object decisionPrompt;
        private Stopwatch decisionClock;

        private void StartDecision(object prompt)
        {
            decisionPrompt = prompt;
            decisionClock = Stopwatch.StartNew();
        }

        private object DecisionKey()
        {
            if (IsIdlePrompt)
                return Duel.MainPhase;
            return Battle ? (object)Duel.BattlePhase : chainPromptMain;
        }

        private bool EnterSearch()
        {
            if (searchBudget != null)
                return false;
            // GameBehavior creates a new command object for each idle/battle
            // packet. Rejected first actions and repeated handlers share time.
            object prompt = DecisionKey();
            if (decisionClock == null || !ReferenceEquals(decisionPrompt, prompt))
                StartDecision(prompt);
            searchBudget = new SearchBudget { Clock = decisionClock };
            // Keep lethal witnesses first, but do not spend a full deadline
            // rebuilding the same losing board after every response.
            if (UnderBoardPressure())
            {
                searchBudget.SearchUntilMs = 1500;
                Audit("board pressure: short lethal and recovery search, budgetMs=1500");
            }
            return true;
        }

        private bool SearchExpired()
        {
            var budget = searchBudget;
            if (budget == null)
                return false;
            if (budget.TimedOut)
                return true;
            if (budget.Clock.ElapsedMilliseconds < budget.SearchUntilMs)
                return false;
            budget.TimedOut = true;
            Audit("decision deadline reached; search incomplete; using best completed plan");
            return true;
        }

        private void LeaveSearch(bool owner)
        {
            if(!owner)return;
            var b=searchBudget;
            searchBudget=null;
            Audit("search budget elapsedMs="+b.Clock.ElapsedMilliseconds+" nodes="+b.Nodes+
                " edges="+b.Edges+" combatWork="+b.FinishWork+" combatCache="+b.Combat.Count+" preparations="+b.Preparations+
                " expanded="+b.ExpandedPreparations+" duplicates="+b.DuplicatePreparations+
                " combatHits="+b.CombatHits+" limited="+b.Limited+" timeout="+b.TimedOut);
        }
        private void SearchProgress(int depth)
        {
            var b=searchBudget;
            if(b==null||b.Clock.ElapsedMilliseconds<b.NextProgress)return;
            b.NextProgress=b.Clock.ElapsedMilliseconds+500;
            Audit("search progress elapsedMs="+b.Clock.ElapsedMilliseconds+" depth="+depth+
                " nodes="+b.Nodes+" edges="+b.Edges+" combatWork="+b.FinishWork+" preparations="+b.Preparations+
                " expanded="+b.ExpandedPreparations+" duplicates="+b.DuplicatePreparations+" combatHits="+b.CombatHits);
        }
        private int decisionNumber, auditedPhaseTurn=-1, auditedPhase=-1;
        private readonly HashSet<string> rejectedOffers=new HashSet<string>();
        private readonly Dictionary<int,DecisionAudit> chainAudit=new Dictionary<int,DecisionAudit>();
        private DecisionAudit pendingDecision;
        private sealed class DecisionAudit
        {
            public int Number, CardId, ExpectedLink, Search, BeforeHand, BeforeMonsters;
            public string Action, Handler, Before;
            public ClientCard Target;
            public bool ExpectRemoval, ExpectNegation;
        }
        private static string AuditCard(ClientCard c)
        {
            if(c==null)return "-";
            // Never reveal a face-down opposing card, even if a previous
            // client packet happened to attach an ID to it.
            return (c.Controller==1 && (!c.IsFaceup() || c.Location==CardLocation.Hand)?"unknown":c.Id.ToString())+
                "@"+c.Location+":"+c.Sequence;
        }
        private string AuditState()
        {
            return "turn="+Duel.Turn+" phase="+Duel.Phase+" lp="+Bot.LifePoints+"/"+Enemy.LifePoints+
                " hand="+string.Join(",",Bot.Hand.Select(c=>c.Id))+
                " field="+string.Join(",",Bot.GetMonsters().Select(AuditCard))+
                " backrow="+string.Join(",",Bot.GetSpells().Select(AuditCard))+
                " gy="+string.Join(",",Bot.Graveyard.Select(c=>c.Id))+
                " extra="+string.Join(",",Bot.ExtraDeck.Select(c=>c.Id))+
                " enemy="+string.Join(",",Enemy.GetMonsters().Concat(Enemy.GetSpells()).Select(AuditCard))+
                " enemyHandCount="+Enemy.Hand.Count+" spells="+Spells+" open="+Open+
                " normalAvailable="+!normalUsed+" tagAvailable="+!rayeTagSpent+" splitAvailable="+CanSplit+
                " redirectSpell="+GraveRedirect(false)+" redirectMonster="+GraveRedirect(true)+
                " chain="+string.Join(",",Duel.CurrentChainInfo.Select(x=>x.ActivatePlayer+":"+x.ActivateId));
        }
        private void Audit(string message)
        { Logger.DebugWriteLine("[SkyStriker2026:decision] "+message); }
        private RouteChoice pendingSearchRoute;
        private int pendingSearchSource;
        private void Register(ExecutorType type,int id,Func<bool> handler)
        {
            AddExecutor(type,id,()=>{
                // A managed chain response is decided by the portfolio, including Pass.
                // Legacy per-card predicates cannot overrule that decision.
                if(type==ExecutorType.Activate&&ManagedReaction(Card,ActivateDescription)&&
                    (IsReactionPrompt||AI.SelectingEffectYn&&(!Own||EnemyChain!=null)))return false;
                if(IsIdlePrompt && !DirectLethal() && (RankedHandler(type,id)!=null||Main1&&Duel.Turn==1))
                {
                    var routes=MainRoutes();
                    if(routeHoldOutcome!=null)return false;
                }
                if(type==ExecutorType.Activate&&Main1&&Quiet&&activePlan!=null&&activePlan.OpeningContract&&
                    id==CardId.Raye&&Card.Location==CardLocation.MonsterZone)return false;
                if(type==ExecutorType.Activate&&HoldQuietMainReaction(id))return false;
                return EvaluateOffer(type,id,handler);
            });
        }
        private void Register(ExecutorType type,Func<bool> handler)
        {
            AddExecutor(type,()=>{
                if(IsIdlePrompt && Card!=null && (type==ExecutorType.SpellSet||type==ExecutorType.Repos||type==ExecutorType.MonsterSet))
                {
                    var routes=MainRoutes();
                    if(routeHoldOutcome!=null)return false;
                }
                return EvaluateOffer(type,type==ExecutorType.GoToBattlePhase||Card==null?0:Card.Id,handler);
            });
        }
        private Func<bool> RankedHandler(ExecutorType type,int id)
        {
            if(type==ExecutorType.SpellSet && Card!=null && Card.IsSpell())return SetBattleFuel;
            if(type==ExecutorType.MonsterSet && (id==CardId.Raye||id==CardId.Roze))return ()=>true;
            if(type==ExecutorType.Repos && Card!=null && (IsAce(Card)||borrowedMonsters.Contains(Card)))return DefaultMonsterRepos;
            if(type==ExecutorType.Activate && Card!=null && Card.Location==CardLocation.MonsterZone)
            {
                if(id==CardId.Zero && Desc(CardId.Zero,1))return Zero;
                if(id==CardId.Raye && Desc(CardId.Raye,0))return Raye;
                if(id==CardId.Zeke && Desc(CardId.Zeke,1))return Zeke;
                if(id==CardId.Camellia && Desc(CardId.Camellia,0))return Camellia;
                if(id==CardId.Typhon)return Typhon;
            }
            if(type==ExecutorType.Summon && (id==CardId.Raye || id==CardId.Roze))return NormalAce;
            if(type==ExecutorType.SpSummon)
            {
                switch(id)
                {
                    case CardId.Zero:return SummonZero;
                    case CardId.Kagari:return SummonKagari;
                    case CardId.Hayate:return SummonHayate;
                    case CardId.Shizuku:return SummonShizuku;
                    case CardId.Zeke:return SummonZeke;
                    case CardId.Azalea:return SummonAzalea;
                    case CardId.Amatsu:return SummonAmatsu;
                    case CardId.Camellia:return SummonCamellia;
                    case CardId.Typhon:return SummonTyphon;
                }
            }
            if(type==ExecutorType.Activate && Card!=null &&
                (Card.Location==CardLocation.Hand || Card.Location==CardLocation.SpellZone))
            {
                switch(id)
                {
                    case CardId.Engage:return Engage;
                    case CardId.Rota:return Rota;
                    case CardId.HornetDrones:return Drones;
                    case CardId.Linkage:return Linkage;
                    case CardId.Upstart:return DrawUpstart;
                    case CardId.Vision:return DrawVision;
                    case CardId.Fallen:return Fallen;
                    case CardId.Droplet:return Droplet;
                    case CardId.WidowAnchor:return Anchor;
                    case CardId.Crown:return Crown;
                    case CardId.Lemnisgate:return Lemnisgate;
                    case CardId.Talent:return DrawTalent;
                    case CardId.PotOfDesires:return DrawDesires;
                }
            }
            if(type==ExecutorType.Activate && Card!=null && Card.Location==CardLocation.Grave && id==CardId.Ecclesia)return Ecclesia;
            return null;
        }
        // Quiet fast-effect windows between Main Phase commands must not
        // independently spend breakers ahead of the ranked Main decision.
        // Real hostile chains and mandatory/optional summon triggers remain.
        private bool HoldQuietMainReaction(int id)
        {
            if (id == CardId.Vision && VisionResetOffer())
                return false;
            return Main && Quiet && !AI.SelectingEffectYn && !IsIdlePrompt &&
                (id==CardId.Crown||id==CardId.Droplet||id==CardId.WidowAnchor||id==CardId.Vision||id==CardId.Linkage||id==CardId.Fallen||id==CardId.HornetDrones);
        }
        private bool IsIdlePrompt
        {
            get{return Main && Quiet && !AI.SelectingEffectYn && Duel.MainPhase!=null &&
                !ReferenceEquals(chainPromptMain,Duel.MainPhase);}
        }
        private sealed class OfferedReaction
        {
            public ClientCard Card;
            public int Description;
            public bool Allowed;
        }
        // Reaction search uses the same native legal offers as the main planner.
        // No handler is invoked to score a candidate: selection state is written
        // once, after comparing all candidates against Pass.
        private sealed class ReactionPlan
        {
            public OfferedReaction Offer;
            public ClientCard Target,Cost;
            public bool Steal;
            public int Next,Survival,StopEffect,DenyMaterial,PreserveEngine;
            public double Benefit,ResourceCost,ResponseRisk;
            public List<ClientCard> Costs,Targets,Recycle;
            public string Reason;
            public double Value {get{return Survival*10000+StopEffect*220+Benefit+DenyMaterial*40-ResourceCost-ResponseRisk;}}
        }
        private readonly List<OfferedReaction> reactionOffers=new List<OfferedReaction>();
        private bool reactionPrompt,reactionEvaluated;
        private ReactionPlan reactionPlan;
        private int pendingResponseLink;
        private readonly Dictionary<int,int> reactionStops=new Dictionary<int,int>();
        private ClientCard plannedReactionCost;
        private List<ClientCard> plannedDropletCosts,plannedDropletTargets;
        private bool IsReactionPrompt
        {
            get{return reactionPrompt&&(!Own||EnemyChain!=null)&&!AI.SelectingEffectYn&&ReferenceEquals(chainPromptMain,Duel.MainPhase);}
        }
        private void ResetReaction(bool resolvingDroplet = false)
        {
            reactionPrompt=reactionEvaluated=false;reactionOffers.Clear();reactionPlan=null;plannedReactionCost=null;plannedDropletCosts=null;
            if (!resolvingDroplet)
                plannedDropletTargets = null;
        }
        private bool ManagedReaction(ClientCard c,int desc)
        {
            if(c==null)return false;
            if(c.IsCode(CardId.Zero))return desc==StringId(CardId.Zero,1);
            if(c.IsCode(CardId.Amatsu))return desc==StringId(CardId.Amatsu,0);
            if(c.IsCode(CardId.Raye))return c.Location==CardLocation.MonsterZone;
            if(c.IsCode(CardId.Lemnisgate))return c.Location!=CardLocation.Grave;
            return c.IsCode(CardId.AshBlossom,CardId.GhostBelle,CardId.MaxxC,CardId.DrollLockBird,
                CardId.Crossout,CardId.Crown,CardId.WidowAnchor,CardId.Droplet,CardId.Fallen,CardId.Linkage);
        }
        private static bool BetterReactionValue(double candidate,double current)
        {return candidate>current+0.001;}
        private double ReactionResource(ClientCard c)
        {
            if(c==null)return 0;
            if(IsSpentActivation(c))return 0;
            if(Threatened(c))return 8;
            if(c.IsCode(CardId.Zero,CardId.Raye,CardId.Roze,CardId.Engage,CardId.Linkage)&&
                !Bot.Hand.Any(x=>x!=c&&x.Id==c.Id))return 125;
            if(c.Location==CardLocation.MonsterZone&&IsAceLink(c))return 100;
            if(c.IsCode(CardId.WidowAnchor,CardId.Fallen,CardId.Droplet,CardId.Crown,CardId.Lemnisgate,CardId.Crossout))return 75;
            return CanSpendCard(c)?20:50;
        }
        private double ReactionThreat(ClientCard c)
        {
            if(c==null)return 0;
            if(ActiveRuleThreat(c))return 160;
            if(EngineHub(c)||RecurringEngine(c))return 110;
            if(SpellNegator(c)||SpecialSummonNegator(c))return 95;
            return c.IsMonster()?40:25;
        }
        private double ReactionRisk(OfferedReaction offer,ClientCard target,IEnumerable<ClientCard> costs=null)
        {
            if(!offer.Card.IsSpell())return 0;
            bool blockMonster=offer.Card.IsCode(CardId.Crown)||offer.Card.IsCode(CardId.Droplet)&&costs!=null&&costs.Any(c=>c.IsMonster());
            return (blockMonster?0:Enemy.GetMonsters().Count(c=>SpellNegator(c)&&!PendingNegation(c))*95)+
                KnownCounterTraps()*65;
        }
        // SS-RL-055: Game8's opponent-turn continuation is conditional on
        // public commitments and actual legal offers, never a blind script.
        private bool Game8MaterialThreat(ClientCard c)
        {
            return c!=null&&c.Controller==1&&c.IsFaceup()&&
                c.Location==CardLocation.MonsterZone&&!AlreadyCovered(c)&&
                (ActiveRuleThreat(c)||LiveDisruptor(c)||RecurringEngine(c)||
                 EngineHub(c)&&(!c.IsDisabled()||MeaningfulHostileEffect(c)));
        }
        private bool Game8SplitFollowup()
        {
            if(Own||!CanSplit||GraveRedirect(true)||GraveRedirect(false)||
                !HasLiveQuick(CardId.Lemnisgate)||lemnisgateUsed)return false;
            int monsters=Bot.Graveyard.Count(IsAce)+1-
                (Bot.HasInGraveyard(CardId.Raye)?1:0)-(Bot.HasInGraveyard(CardId.Roze)?1:0);
            return monsters>=2&&Bot.Graveyard.Count(SkySpell)>=2;
        }
        private bool Game8Pilots()
        {
            return !Own&&Bot.HasInMonstersZone(CardId.Raye,true,false,true)&&
                Bot.HasInMonstersZone(CardId.Roze,false,false,true);
        }
        private bool Game8OpponentMain() { return !Own&&(Duel.Phase==DuelPhase.Main1||Duel.Phase==DuelPhase.Main2); }
        private bool Game8HoldLemnisgateForRevive()
        {
            return !Own&&Bot.HasInMonstersZone(CardId.Amatsu,true,false,true)&&
                Bot.HasInMonstersZone(CardId.Roze,false,false,true)&&
                Bot.HasInGraveyard(CardId.Raye)&&!rayeReviveSpent&&!SurvivalRisk();
        }
        private bool Game8AmatsuWindow()
        {
            // The tag must resolve BEFORE the monster effect to be replaced;
            // a tag chained to that same effect cannot retroactively answer it.
            return Game8OpponentMain()&&Quiet&&Game8Pilots()&&!rayeTagSpent&&
                !rayeReviveSpent&&!typhonSummonLocked&&Ready(CardId.Amatsu)&&
                Bot.GetMonstersInExtraZone().Count==0&&
                Bot.HasInGraveyard(CardId.Lemnisgate)&&lemnisgateUsed&&!lemnisgateGraveUsed&&
                !GraveRedirect(true)&&
                (Enemy.Hand.Count>0||Enemy.GetMonsters().Any(x=>Threat(x)&&x.Attack>=2000)||
                 Enemy.Graveyard.Any(PublicRecursion));
        }
        private IEnumerable<ReactionPlan> ReactionCandidates(OfferedReaction offer)
        {
            var c=offer.Card;
            if(!offer.Allowed||!ManagedReaction(c,offer.Description)||c.IsDisabled()||DefaultCheckWhetherCardIdIsNegated(c.Id)||
                (c.IsSpell()||c.IsTrap())&&c.Location!=CardLocation.Grave&&DefaultCheckWhetherSpellActivateWillBeNegated(c))yield break;
            if(c.Location==CardLocation.SpellZone&&infiniteImpermanenceNegatedColumns.Contains(c.Sequence))yield break;
            var active=EnemyChain;
            var attack=Enemy.BattlingMonster;
            bool hostile=active!=null&&WorthHandInterruption(active)&&!PendingNegation(active);
            bool danger=DangerousAttacker(attack);
            bool directLethal=danger&&Bot.BattlingMonster==null&&CurrentAttackLethal(attack);
            bool battleLethal=danger&&CurrentAttackLethal(attack);
            bool futureEngine=Enemy.Hand.Count>0||Enemy.GetMonsters().Any(EngineHub)||Enemy.Graveyard.Any(PublicRecursion);
            double cost=ReactionResource(c);
            if(c.IsCode(CardId.MaxxC))
            {
                if (MaxxWindow())
                    yield return new ReactionPlan { Offer = offer, Benefit = 150, ResourceCost = cost,
                        Reason = "pending special summon or visible materials" };
                yield break;
            }
            if(c.IsCode(CardId.DrollLockBird))
            {
                if(!Own&&Duel.Phase!=DuelPhase.Draw&&futureEngine&&!GraveRedirect(true))
                    yield return new ReactionPlan{Offer=offer,Benefit=130,ResourceCost=cost,Reason="deny later Deck additions"};
                yield break;
            }
            if(c.IsCode(CardId.AshBlossom,CardId.GhostBelle,CardId.Crossout))
            {
                if(hostile&&(!c.IsCode(CardId.Crossout)||active.Id!=0&&Bot.HasInDeck(active.Id))&&
                    (!c.IsCode(CardId.AshBlossom)||!active.IsCode(CardId.Upstart,30241314)))
                    yield return new ReactionPlan{Offer=offer,Target=active,StopEffect=1,Benefit=ReactionThreat(active),
                        ResourceCost=cost,ResponseRisk=ReactionRisk(offer,active),Reason="stop offered hostile chain effect"};
                yield break;
            }
            bool persistent=hostile&&active.Location==CardLocation.SpellZone&&PersistentSpellTrap(active)&&PendingEnemyFieldEffect(active);
            // Do not layer a discretionary bounce or destruction over our
            // own removal. A new opposing link or a threatened card can
            // still require a separate response.
            if (c.IsCode(CardId.Fallen, CardId.Lemnisgate, CardId.Zero) && AwaitingOwnRemoval() &&
                !Threatened(c) && !danger && !(c.IsCode(CardId.Lemnisgate) && Bot.GetSpells().Any(RescueBackrow)))
                yield break;
            if(c.IsCode(CardId.Fallen))
            {
                var revive=FallenReviveRecoveryTarget(c);
                if(revive!=null)
                    yield return new ReactionPlan{Offer=offer,Target=revive,Next=2,
                        Benefit=ReactionResource(revive)+100,ResourceCost=cost,
                        ResponseRisk=ReactionRisk(offer,revive),Reason="Fallen: restore known pilot before next turn"};
                var victim=FallenReactionTarget(c);
                if(victim!=null)
                {
                    bool stops=persistent&&victim==active;
                    bool defends=danger&&victim==attack;
                    bool losingFallen = PendingBackrowLoss(c);
                    // A possible counter is less costly than losing this set
                    // for free. Keep the Extra Deck payment in the score.
                    double risk = ReactionRisk(offer, victim);
                    // Removing a normal monster does not negate its already activated effect.
                    yield return new ReactionPlan{Offer=offer,Target=victim,Survival=battleLethal&&defends?1:0,
                        StopEffect=stops?1:0,DenyMaterial=1,Benefit=ReactionThreat(victim)+(defends?140:0),
                        ResourceCost=cost+20,ResponseRisk=losingFallen ? Math.Min(25, risk) : risk,
                        Reason=losingFallen ? "use threatened Fallen before removal" : "remove committed threat"};
                }
                yield break;
            }
            if(c.IsCode(CardId.Zero))
            {
                if(zeroSpent||!CanSplit||SplitLocksLiveAnchor()||KnownLiveTributeNegate())yield break;
                var victim=persistent&&ZeroDestroyTarget(active)?active:danger&&ZeroDestroyTarget(attack)?attack:null;
                bool escape=PendingBoardRemoval(c);
                bool followup=Game8SplitFollowup();
                if(victim==null&&followup&&Game8OpponentMain()&&
                    (Quiet||active!=null&&active.Location==CardLocation.MonsterZone))
                    victim=Enemy.GetMonsters().Where(x=>Game8MaterialThreat(x)&&ZeroDestroyTarget(x)&&
                        PublicLeaveEvents(x)==Departure.None)
                        .OrderByDescending(ReactionThreat).FirstOrDefault();
                if(victim==null&&escape)
                    victim=Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(ZeroDestroyTarget)
                        .Where(MustAddressThreat).OrderByDescending(ReactionThreat).FirstOrDefault();
                if(victim!=null&&victim.HasType(CardType.Fusion)&&Enemy.Graveyard.Any(PublicDestructionReplacement))victim=null;
                if(victim!=null||escape)
                    yield return new ReactionPlan{Offer=offer,Target=victim,Survival=directLethal&&victim==attack?1:0,
                        StopEffect=persistent&&victim==active?1:0,DenyMaterial=victim!=null?1:0,
                        Benefit=(escape?180:0)+(victim==attack&&danger?140:0)+ReactionThreat(victim)+(followup&&victim!=null?45:0),
                        ResourceCost=65+(Open&&HasLiveQuick(CardId.WidowAnchor)?80:0),Reason="split for removal or rescue"};
                yield break;
            }
            if(c.IsCode(CardId.Raye))
            {
                if(rayeTagSpent||typhonSummonLocked)yield break;
                bool mirror=Battle&&c.IsAttack()&&!rayeReviveSpent&&active!=null&&active.IsCode(44095762);
                bool escape=Threatened(c)&&!PendingNonTargetMonsterEffect();
                bool defensiveTag=UnderLosingAttack(c)&&!AlreadyCovered(attack);
                bool end=!Own&&Quiet&&Duel.Phase==DuelPhase.End;
                bool game8=Game8AmatsuWindow();
                if(!mirror&&!escape&&!defensiveTag&&!end&&!game8)yield break;
                int next=game8&&!escape&&!defensiveTag?CardId.Amatsu:defensiveTag?DefensiveTag():end&&Ready(CardId.Shizuku)?CardId.Shizuku:
                    !Own&&Ready(CardId.Amatsu)?CardId.Amatsu:
                    Ready(CardId.Kagari)&&Bot.Graveyard.Any(SkySpell)?CardId.Kagari:
                    Ready(CardId.Shizuku)?CardId.Shizuku:BestFinalLink();
                if(next!=0)yield return new ReactionPlan{Offer=offer,Next=next,Benefit=game8?150:end?80:190,ResourceCost=30,Reason=game8?"SS-RL-055 Amatsu before next hostile effect":end?"End Phase engine recovery":"defensive tag or escape"};
                yield break;
            }
            if(c.IsCode(CardId.Linkage))
            {
                if(!Open||typhonSummonLocked||Duel.CurrentChainInfo.Any(x=>x.ActivatePlayer==0&&x.IsActivateCode(CardId.Linkage)))yield break;
                var ace=Ace;
                var fuel=ace!=null&&ace.Sequence>=5?ace:Bot.GetSpells().Where(x=>x!=c&&!CannotReachGrave(x))
                    .OrderBy(ReactionResource).FirstOrDefault();
                if(fuel==null||CannotReachGrave(fuel))yield break;
                bool escape=ace!=null&&Threatened(ace)&&!PendingNonTargetMonsterEffect();
                bool defensiveLinkage=!Own&&danger&&(ace==null||UnderLosingAttack(ace));
                if(!escape&&!defensiveLinkage)yield break;
                int next=Ready(CardId.Zero)&&!zeroSpent&&CanSplit?CardId.Zero:
                    Ready(CardId.Kagari)&&Bot.Graveyard.Any(SkySpell)?CardId.Kagari:
                    Ready(CardId.Shizuku)?CardId.Shizuku:BestFinalLink();
                if(next!=0)yield return new ReactionPlan{Offer=offer,Cost=fuel,Next=next,
                    Benefit=(escape?200:0)+(defensiveLinkage?180:0),ResourceCost=cost+ReactionResource(fuel),
                    ResponseRisk=ReactionRisk(offer,active),Reason="Linkage rescue or defensive replacement"};
                yield break;
            }
            if(c.IsCode(CardId.Amatsu))
            {
                if(hostile&&active.Location==CardLocation.MonsterZone&&active.Attack>=2000&&
                    Bot.GetMonsters().Any(IsAceLink))
                {
                    bool preserve=Bot.GetMonsters().Where(IsAceLink).All(EffectDestructionProtected);
                    bool recovery=Bot.HasInGraveyard(CardId.Raye)&&!rayeReviveSpent;
                    yield return new ReactionPlan{Offer=offer,Target=active,StopEffect=1,Benefit=ReactionThreat(active),
                        ResourceCost=preserve?0:recovery?90:170,Reason="replace hostile operation, account for own link loss"};
                }
                yield break;
            }
            if(c.IsCode(CardId.Lemnisgate))
            {
                if(lemnisgateUsed||Bot.GetSpells().Concat(Enemy.GetSpells()).Any(x=>x.IsCode(47355498)&&x.IsFaceup()&&!x.IsDisabled()))yield break;
                var monsters=Bot.Graveyard.Where(IsAce).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).ToList();
                var spells=Bot.Graveyard.Where(SkySpell).OrderByDescending(CanRecycleWithoutLosingAccess).ToList();
                bool game8=Game8Pilots()&&!lemnisgateGraveUsed;
                var targets=Bot.GetSpells().Where(RescueBackrow).Concat(Enemy.GetMonsters().Concat(Enemy.GetSpells())
                    .Where(x=>CompatibleRemoval(x,RemovalMethod.Bounce,false,false)&&!AlreadyCovered(x)&&
                        (x==active&&persistent||x==attack&&danger||ActiveRuleThreat(x)||
                         game8&&Game8OpponentMain()&&Game8MaterialThreat(x)&&PublicLeaveEvents(x)==Departure.None)))
                    .Distinct().OrderByDescending(x=>x==attack&&directLethal).ThenByDescending(x=>x==active&&persistent)
                    .ThenByDescending(RescueBackrow).ThenByDescending(ReactionThreat).ToList();
                for(int pairs=2;pairs<=Math.Min(monsters.Count,spells.Count);pairs++)
                {
                    var bounce=targets.Take(RouteBounceLimit(pairs*2)).ToList();if(bounce.Count==0)continue;
                    var recycle=monsters.Take(pairs).Concat(spells.Take(pairs)).ToList();
                    yield return new ReactionPlan{Offer=offer,Targets=bounce,Recycle=recycle,
                        Survival=directLethal&&bounce.Contains(attack)?1:0,StopEffect=persistent&&bounce.Contains(active)?1:0,
                        Benefit=bounce.Sum(x=>RescueBackrow(x)?145:ReactionThreat(x)+(x==attack&&danger?140:0)),
                        ResourceCost=cost+recycle.Count(x=>!CanRecycleWithoutLosingAccess(x))*65+(pairs-2)*12,
                        ResponseRisk=ReactionRisk(offer,active),Reason="recycle and answer live threats"};
                }
                yield break;
            }
            var target=hostile&&Threat(active)&&active.Location==CardLocation.MonsterZone?active:danger?attack:null;
            if(target==null||PendingNegation(target)||!Threat(target))yield break;
            bool stop=hostile&&target==active,defend=danger&&target==attack;
            if(c.IsCode(CardId.Crown)&&CompatibleRemoval(target,RemovalMethod.Negate,false,false))
                yield return new ReactionPlan{Offer=offer,Target=target,Survival=directLethal&&defend?1:0,
                    StopEffect=stop?1:0,Benefit=ReactionThreat(target)+(defend?130:0),ResourceCost=cost,
                    ResponseRisk=ReactionRisk(offer,target),Reason="block effects and attack without monster response"};
            if(c.IsCode(CardId.WidowAnchor)&&Open&&CanAnchor(target))
            {
                if(stop)yield return new ReactionPlan{Offer=offer,Target=target,StopEffect=1,Benefit=ReactionThreat(target),
                    ResourceCost=cost,ResponseRisk=ReactionRisk(offer,target),Reason="negate without blocking own spell zones"};
                if(ShouldTakeAnchor(target))
                    yield return new ReactionPlan{Offer=offer,Target=target,Steal=true,Survival=directLethal&&defend?1:0,
                        StopEffect=stop?1:0,DenyMaterial=1,Benefit=ReactionThreat(target)+(defend?140:0),
                        ResourceCost=cost+(Bot.GetSpells().Any(x=>x!=c&&x.IsCode(CardId.WidowAnchor))?65:0),
                        ResponseRisk=ReactionRisk(offer,target),Reason="negate and deny attacker/material"};
            }
            if(c.IsCode(CardId.Droplet)&&CompatibleRemoval(target,RemovalMethod.Negate,false,false))
            {
                var pool=Bot.Hand.Concat(Bot.GetSpells()).Concat(Bot.GetMonsters())
                    .Where(k=>k!=null&&k!=c&&!k.IsCode(CardId.Token)&&!CannotReachGrave(k))
                    .OrderBy(ReactionResource).ToList();
                var additional=Enemy.GetMonsters().Where(x=>x!=target&&LiveDisruptor(x)&&!AlreadyCovered(x)&&
                    CompatibleRemoval(x,RemovalMethod.Negate,false,false)).OrderByDescending(ReactionThreat).ToList();
                foreach(var first in pool)
                for(int count=1;count<=Math.Min(pool.Count,1+additional.Count);count++)
                {
                    var costs=new[]{first}.Concat(pool.Where(x=>x!=first).Take(count-1)).ToList();
                    var chosen=new[]{target}.Concat(additional.Take(count-1)).ToList();
                    bool preventsLethal=directLethal&&target.GetAttackPower()/2<Bot.LifePoints;
                    bool savesBody=defend&&Bot.BattlingMonster!=null&&target.GetAttackPower()/2<Power(Bot.BattlingMonster);
                    if(!stop&&!preventsLethal&&!savesBody)continue;
                    yield return new ReactionPlan{Offer=offer,Target=target,Cost=first,Costs=costs,Targets=chosen,
                        Survival=preventsLethal?1:0,StopEffect=stop?1:0,
                        Benefit=chosen.Sum(ReactionThreat)+(savesBody?130:0),ResourceCost=cost+costs.Sum(ReactionResource),
                        ResponseRisk=ReactionRisk(offer,target,costs),Reason="joint suppression with typed response lock"};
                }
            }
        }
        private bool TryOpponentResponse()
        {
            bool single=AI.SelectingEffectYn&&(!Own||EnemyChain!=null)&&ManagedReaction(Card,ActivateDescription);
            if(!IsReactionPrompt&&!single)return false;
            if(single||!reactionEvaluated)
            {
                reactionEvaluated=true;
                var offers=single?new[]{new OfferedReaction{Card=Card,Description=ActivateDescription,Allowed=true}}:reactionOffers.ToArray();
                var candidates=offers.SelectMany(ReactionCandidates).OrderByDescending(x=>x.Value).ToList();
                reactionPlan=candidates.FirstOrDefault(x=>BetterReactionValue(x.Value,0));
                Audit("reaction portfolio candidates="+candidates.Count+" selected="+
                    (reactionPlan==null?"PASS":AuditCard(reactionPlan.Offer.Card)+" value="+reactionPlan.Value.ToString("F1")+" "+reactionPlan.Reason));
            }
            var plan=reactionPlan;
            if(plan==null||Card!=plan.Offer.Card||ActivateDescription!=plan.Offer.Description)return false;
            return EvaluateOffer(ExecutorType.Activate,Card.Id,()=>{
                if(Card.IsCode(CardId.Crossout)){pendingCrossoutLink=Duel.CurrentChainInfo.Count;announceId=plan.Target.Id;}
                else if(Card.IsCode(CardId.Crown))pendingCrown=plan.Target;
                else if(Card.IsCode(CardId.WidowAnchor)){pendingAnchor=plan.Target;stealAnchor=plan.Steal;}
                else if(Card.IsCode(CardId.Droplet)){pendingDropletTarget=plan.Target;plannedDropletCount=plan.Costs.Count;plannedDropletCosts=plan.Costs;plannedDropletTargets=plan.Targets;plannedReactionCost=null;}
                else if(Card.IsCode(CardId.Fallen))
                {
                    if(plan.Next==2)
                    {
                        if(FallenReviveRecoveryTarget(Card)!=plan.Target)return false;
                        plannedOption=StringId(CardId.Fallen,2);plannedRevive=plan.Target.Id;
                        plannedFallenReviveTarget=plan.Target;plannedFallenExtra=0;plannedFallenTarget=null;
                    }
                    else if(!PlanFallenReaction(plan.Target))return false;
                }
                else if(Card.IsCode(CardId.Zero)){plannedSplitTarget=plan.Target;plannedSplitDecision=true;plannedSplitSelf=0;plannedSplitSources=-1;plannedClearRoze=false;}
                else if(Card.IsCode(CardId.Raye))tagTarget=plan.Next;
                else if(Card.IsCode(CardId.Linkage)){linkageFuel=plan.Cost;linkageTarget=plan.Next;}
                else if(Card.IsCode(CardId.Lemnisgate)){plannedRecycle=plan.Recycle.Select(x=>x.Id).ToList();plannedBounce=plan.Targets;recyclePairs=plan.Recycle.Count/2;recycleClicks=0;}
                if(plan.StopEffect>0&&Duel.CurrentChainInfo.Count>0)pendingResponseLink=Duel.CurrentChainInfo.Count;
                return true;
            });
        }
        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            // A later chain prompt can arrive between payment and resolution.
            ResetReaction(Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Droplet)));
            reactionPrompt = true;
            chainPromptMain=Duel.MainPhase;observedChainOffers.Clear();InvalidateRoute();
            StartDecision(DecisionKey());
            Audit("chain legal candidates="+string.Join(",",cards.Select(AuditCard)));
        }
        public override bool OnPreActivate(ClientCard card)
        {
            if (IsIdlePrompt && !ReferenceEquals(decisionPrompt, Duel.MainPhase))
                StartDecision(Duel.MainPhase);
            bool allowed=base.OnPreActivate(card);
            if(card!=null&&IsReactionPrompt&&!reactionEvaluated&&
                !reactionOffers.Any(o=>o.Card==card&&o.Description==ActivateDescription))
                reactionOffers.Add(new OfferedReaction{Card=card,Description=ActivateDescription,Allowed=allowed});
            if(card!=null && (!IsIdlePrompt || AI.SelectingEffectYn))
            {
                string key=AuditCard(card)+":"+ActivateDescription;
                if(observedChainOffers.Add(key))
                    Audit("chain legal activation "+key+" profile="+Profile(card.Id).Found);
            }
            return allowed;
        }
        private bool MatchesRoot(RouteChoice a,ClientCard c,ExecutorType type,int description)
        {
            if(c==null || a.Id!=c.Id || a.Type!=type || a.Source!=0&&c.Location!=a.Source)return false;
            if(type!=ExecutorType.Activate)return true;
            if(c.Location==CardLocation.SpellZone&&infiniteImpermanenceNegatedColumns.Contains(c.Sequence))return false;
            if(a.Id==CardId.Raye)return c.Location==CardLocation.MonsterZone&&description==StringId(a.Id,0)||c.Location==CardLocation.Grave&&description==StringId(a.Id,1);
            if(a.Id==CardId.Roze)return c.Location==CardLocation.Hand&&description==StringId(a.Id,0)||c.Location==CardLocation.Grave&&description==StringId(a.Id,1);
            if(a.Id==CardId.Zero)return c.Location==CardLocation.MonsterZone&&description==StringId(a.Id,1);
            if(a.Id==CardId.Zeke||a.Id==CardId.Ecclesia||a.Id==CardId.Typhon)return description==StringId(a.Id,1);
            if(a.Id==CardId.Camellia)return c.Location==CardLocation.MonsterZone&&description==StringId(a.Id,0);
            if(a.Id==CardId.Lemnisgate&&a.Source==CardLocation.Grave)return description==StringId(a.Id,1);
            return c.Location==CardLocation.Hand||c.Location==CardLocation.SpellZone;
        }
        private bool RootOffered(RouteChoice a)
        {
            var main=Duel.MainPhase;
            if(a.Type==ExecutorType.Activate)
                return Enumerable.Range(0,main.ActivableCards.Count).Any(i=>MatchesRoot(a,main.ActivableCards[i],a.Type,main.ActivableDescs[i]));
            if(a.Type==ExecutorType.Summon)return main.SummonableCards.Any(c=>MatchesRoot(a,c,a.Type,-1));
            if(a.Type==ExecutorType.SpSummon)return main.SpecialSummonableCards.Any(c=>MatchesRoot(a,c,a.Type,-1));
            if(a.Type==ExecutorType.SpellSet)return main.SpellSetableCards.Any(c=>MatchesRoot(a,c,a.Type,-1));
            if(a.Type==ExecutorType.MonsterSet)return main.MonsterSetableCards.Any(c=>MatchesRoot(a,c,a.Type,-1));
            if(a.Type==ExecutorType.Repos)return main.ReposableCards.Any(c=>MatchesRoot(a,c,a.Type,-1));
            return false;
        }
        private string RootCoverageReason(ExecutorType type,ClientCard c,int desc)
        {
            if (type == ExecutorType.SpellSet && c.IsCode(CardId.Droplet) && routeInitialState != null &&
                ExposesDroplet(routeInitialState, new RouteChoice { Type = type, Id = c.Id }))
                return "keep-droplet-live-against-public-disruption";
            if(type==ExecutorType.Activate)
            {
                if(DefaultCheckWhetherCardIdIsNegated(c.Id))return "negated-card";
                if(c.Location==CardLocation.SpellZone&&infiniteImpermanenceNegatedColumns.Contains(c.Sequence))return "negated-column";
                if(c.IsCode(CardId.PotOfDesires)&&routeInitialState!=null&&
                    (HasIndependentStarter(routeInitialState)||CountRecovery(routeInitialState,true)>0))return "preserve-deck-with-engine";
                if(c.IsCode(CardId.Camellia)&&c.Location==CardLocation.MonsterZone&&desc==StringId(c.Id,0)&&Spells>=4)return "mill-condition";
                if(c.IsCode(CardId.Vision)&&desc==StringId(c.Id,0)&&!Bot.Hand.Any(x=>x!=c&&x.HasType(CardType.QuickPlay)))return "no-guaranteed-eligible-discard-after-draw";
                if(c.IsCode(CardId.Crossout)&&EnemyChain==null)return "reserve-crossout-for-relevant-effect";
                if(c.IsCode(CardId.Ecclesia)&&c.Location==CardLocation.Grave&&
                    !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(x=>CompatibleRemoval(x,RemovalMethod.Bounce,true,true)))
                    return "hold-ecclesia-no-opposing-recycle-target";
            }
            return "unsupported";
        }
        private void AuditRootCoverage(List<RouteChoice> roots)
        {
            var main=Duel.MainPhase;
            int missing=0,total=0;
            Action<ExecutorType,ClientCard,int> check=(type,c,desc)=>{
                if(c==null)return;total++;
                if(!roots.Any(a=>MatchesRoot(a,c,type,desc)))
                {
                    missing++;
                    string reason=RootCoverageReason(type,c,desc);
                    Audit((reason=="unsupported"?"UNMODELED_ROOT ":"PRUNED_ROOT ")+type+" card="+c.Id+
                        " desc="+desc+" location="+c.Location+" reason="+reason);
                }
            };
            for(int i=0;i<main.ActivableCards.Count;i++)check(ExecutorType.Activate,main.ActivableCards[i],main.ActivableDescs[i]);
            foreach(var c in main.SummonableCards)check(ExecutorType.Summon,c,-1);
            foreach(var c in main.SpecialSummonableCards)check(ExecutorType.SpSummon,c,-1);
            foreach(var c in main.SpellSetableCards)check(ExecutorType.SpellSet,c,-1);
            foreach(var c in main.MonsterSetableCards)check(ExecutorType.MonsterSet,c,-1);
            foreach(var c in main.ReposableCards)check(ExecutorType.Repos,c,-1);
            Audit("root coverage="+(total-missing)+"/"+total+" battle="+main.CanBattlePhase+" end="+main.CanEndPhase);
        }
        private bool TryRankedOffer(int rank,ExecutorType type)
        {
            if(!IsIdlePrompt || Card==null || DirectLethal())return false;
            int id=Card.Id;
            var handler=RankedHandler(type,id);
            if(handler==null)return false;
            // A real summon trigger and emergency defensive chain retain the
            // baseline path; this dispatcher handles quiet development only.
            RouteChoice choice;
            List<RouteChoice> routes;
            try
            {
                routes=MainRoutes();
                if(rank>=routes.Count)return false;
                choice=routes[rank];
                if(!MatchesRoot(choice,Card,type,ActivateDescription))return false;
                if(choice.SelectedObjective==RouteObjective.None&&choice.AttemptReason==null)return false;
            }
            catch(Exception ex){Audit("ranked planner unavailable "+ex.GetType().Name);InvalidateRoute();return false;}
            Audit("planner ranked offer rank="+rank+" "+type+" card="+id+" goal="+StrategicGoal()+
                " objective="+choice.SelectedObjective+" proved="+choice.Outcome.ToString("")+" hold="+routeHoldOutcome.ToString("")+
                " maxxDraws="+choice.ProofDraws+" attempt="+(choice.AttemptReason??"-")+" guide="+choice.GuideContinuation+" resources="+(choice.ResourceCost==null?"unproved":choice.ResourceCost.ToString())+" path="+choice.BestPath+" response="+choice.FailurePath);
            bool accepted=EvaluateOffer(type,id,()=>ExecutePlanned(choice,handler));
            if (accepted && choice.ImmediateRecovery != null)
            {
                Audit("commit risk bounce=" + (choice.Returned != null) + " purge=" + choice.PurgeRisk +
                    " wipe=" + choice.WipeRisk + " uncertain=" + (choice.Interrupted != null));
                foreach (var branch in choice.ImmediateRecovery)
                    Audit((branch.StressOnly ? "unknown set stress after " : "immediate recovery after ") + type + " card=" + id + " goal=" + FirstObjective(branch.Goal) +
                        " steps=" + branch.Steps.Count + " next=" + (branch.Steps.Count == 0 ? "hold" :
                            string.Join(" ", branch.Steps[0].Split(':').Take(2))));
            }
            if(accepted){RememberPlan(choice);pendingSearchRoute=null;plannedZeroSearch=null;plannedKagariSearch=null;
                if(choice.Next==CardId.Zero || choice.Type==ExecutorType.SpSummon&&choice.Id==CardId.Zero)plannedZeroSearch=choice.Search!=0;
                if(choice.Next==CardId.Kagari || choice.Type==ExecutorType.SpSummon&&choice.Id==CardId.Kagari)plannedKagariSearch=choice.Search!=0;}
            if(accepted && choice.Search!=0)
            {
                pendingSearchRoute=choice;
                pendingSearchSource=choice.Id==CardId.Engage||choice.Id==CardId.Rota?choice.Id:
                    choice.Next!=0?choice.Next:choice.Id;
            }
            TurnPlan rejectedPlan;
            if (!accepted && decisionClock != null && decisionClock.ElapsedMilliseconds < SearchLimitMs &&
                plannedRoots.TryGetValue(choice, out rejectedPlan) &&
                (rejectedPlan.OpeningContract || HasObjective(rejectedPlan.Goal, RouteObjective.Win | RouteObjective.ContestedWin)
                    || (rank == 0 && activePlan != null)))
            {
                // The next rank must search without the rejected first step.
                // Otherwise the same shortest witness can suppress every alternative.
                rejectedPlanPrompt = Duel.MainPhase;
                rejectedPlanSteps.Add(WitnessActionKey(choice));
                ClearActivePlan();
                InvalidateRoute();
                var replacement = MainRoutes();
                int alternatives = replacement.Count;
                replacement.InsertRange(0, routes.Take(rank + 1));
                Audit("full-plan first step rejected; fresh alternatives=" + alternatives);
            }
            Audit("planner ranked result rank="+rank+" card="+id+" accepted="+accepted);
            return accepted;
        }
        private bool ExecutePlanned(RouteChoice a,Func<bool> fallback)
        {
            // Dispatch by action kind BEFORE inspecting effect identity.
            // The same card can be a legal set, a summon, or an activation.
            if(a.Type==ExecutorType.SpellSet)return Bot.GetSpells().Count(c=>c.Sequence<5)<5;
            if(a.Type==ExecutorType.Summon||a.Type==ExecutorType.MonsterSet)
            {if(normalUsed)return false;normalUsed=true;return true;}
            if(a.Type==ExecutorType.Repos)return true;
            // Engine offers establish legality. Do not re-run strategic vetoes.
            if(a.Type==ExecutorType.SpSummon&&a.Id==CardId.Typhon)
            {
                if(typhonSummonLocked||linkageLock)return false;
                var materials=ResolvePlannedMaterials(a.Materials);
                if(materials==null||materials.Count!=1)return false;
                AI.SelectMaterials(materials,HintMsg.XyzMaterial);return true;
            }
            if(a.Type==ExecutorType.Activate&&a.Id==CardId.Typhon&&a.Target>=0&&a.Target<routeEnemies.Count)
            {
                var target=routeEnemies[a.Target].Card;
                if(typhonBounceUsed||!Card.HasXyzMaterial()||!CompatibleRemoval(target,RemovalMethod.Bounce,true,false))return false;
                plannedTyphonTarget=target;return true;
            }
            if(a.Type==ExecutorType.Activate&&a.Id==CardId.Ecclesia&&a.Target>=0&&a.Target<routeEnemies.Count)
            {
                var target=routeEnemies[a.Target].Card;
                if(ecclesiaUsed||Card.Location!=CardLocation.Grave||!(Bot.HasInGraveyard(CardId.Albion)||Bot.Banished.Any(c=>c.IsFaceup()&&c.IsCode(CardId.Albion)))||
                    !CompatibleRemoval(target,RemovalMethod.Bounce,true,true))return false;
                plannedEcclesiaTarget=target;return true;
            }
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Camellia && a.Search!=0)
            {
                if(!Desc(CardId.Camellia,0)||camelliaMillUsed||DefaultCheckWhetherCardIsNegated(Card))return false;
                plannedMill=a.Search;return true;
            }
            if(a.Id==CardId.Talent && a.Mode!=0)
            {
                if(talentUsed)return false;
                plannedOption=StringId(CardId.Talent,a.Mode);
                plannedControlTarget=a.Target>=0?routeEnemies[a.Target].Card:null;return true;
            }
            if(a.Id==CardId.Fallen && a.Mode==2)
            {
                if(fallenSpent || !Bot.Graveyard.Concat(Bot.GetMonsters().Where(c=>c.IsFaceup()))
                    .Any(c=>c.IsMonster()&&c.HasSetcode(0x1d7)))return false;
                plannedFallenReviveTarget=a.Target>=0&&a.Target<routeEnemies.Count?routeEnemies[a.Target].Card:
                    Bot.Graveyard.FirstOrDefault(c=>c.Id==a.Search);
                if(plannedFallenReviveTarget==null||plannedFallenReviveTarget.Location!=CardLocation.Grave)return false;
                plannedOption=StringId(CardId.Fallen,2);plannedRevive=a.Search;plannedFallenTarget=null;plannedFallenExtra=0;return true;
            }
            if(a.Id==CardId.Fallen && a.Target>=0 && a.Target<routeEnemies.Count)
            {
                var target=routeEnemies[a.Target].Card;
                if(fallenSpent || GraveRedirect(true) || !target.IsFaceup() || !CompatibleRemoval(target,RemovalMethod.Destroy,false,true) ||
                    !Bot.HasInExtra(a.Cost))return false;
                plannedOption=StringId(CardId.Fallen,1);plannedRevive=0;plannedFallenTarget=target;plannedFallenExtra=a.Cost;return true;
            }
            if(a.Id==CardId.Droplet && a.DropletCosts!=null&&a.DropletTargets!=null)
            {
                var available=Bot.Hand.Concat(Bot.GetSpells()).Concat(Bot.GetMonsters()).Where(c=>c!=Card&&
                    !c.IsCode(CardId.Token)&&!CannotReachGrave(c)).ToList();
                var costs=new List<ClientCard>();
                foreach(var spec in a.DropletCosts)
                {
                    var cost=spec.Id<0&&-spec.Id-1<routeEnemies.Count?routeEnemies[-spec.Id-1].Card:
                        available.FirstOrDefault(c=>c.Id==spec.Id&&c.Location==spec.Source);
                    if(cost==null||cost.Location!=spec.Source||!available.Remove(cost))return false;
                    costs.Add(cost);
                }
                var targets=a.DropletTargets.Select(i=>routeEnemies[i].Card).ToList();
                if(targets.Count!=costs.Count||targets.Any(t=>!Enemy.GetMonsters().Contains(t)||
                    !CompatibleRemoval(t,RemovalMethod.Negate,false,false)))return false;
                plannedDropletCosts=costs;plannedDropletTargets=targets;plannedReactionCost=null;
                pendingDropletTarget=targets[0];plannedDropletCount=costs.Count;return true;
            }
            if(a.Id==CardId.Droplet && a.Target>=0 && a.Target<routeEnemies.Count && a.Cost!=0)
            {
                var target=routeEnemies[a.Target].Card;
                var cost=Bot.Hand.FirstOrDefault(c=>c!=Card && c.Id==a.Cost &&
                    !c.IsCode(CardId.Token) && !CannotReachGrave(c));
                if(cost==null || !Enemy.GetMonsters().Contains(target) ||
                    !CompatibleRemoval(target,RemovalMethod.Negate,false,false))return false;
                pendingDropletTarget=target;plannedDropletCount=1;plannedReactionCost=cost;return true;
            }
            if(a.Id==CardId.Vision && a.Cost!=0)
            {
                var discard=Bot.Hand.FirstOrDefault(c=>c!=Card&&c.Id==a.Cost&&c.HasType(CardType.QuickPlay));
                if(discard==null||!DefaultCheckWhetherBotCanDraw()||visionUsed)return false;
                plannedVisionDiscard=a.Cost;return true;
            }
            if(a.Type==ExecutorType.Activate&&a.Id==CardId.PotOfDesires)
                return !desiresUsed&&Bot.Deck.Count>=12&&DefaultCheckWhetherBotCanDraw();
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Zeke && a.Fuel!=0)
            {
                if(!Desc(CardId.Zeke,1)||zekeBoostUsed||DefaultCheckWhetherCardIsNegated(Card))return false;
                plannedZekeFuel=Bot.GetSpells().Concat(Bot.GetMonsters()).FirstOrDefault(c=>c!=Card&&c.Id==a.Fuel);
                if(plannedZekeFuel==null)return false;zekeBoostUsed=true;return true;
            }
            if(a.Id==CardId.Lemnisgate && a.Recycle!=null)
            {
                if(Card.Location==CardLocation.Grave||a.Recycle.GroupBy(id=>id).Any(g=>Bot.Graveyard.Count(c=>c.Id==g.Key)<g.Count()))return false;
                plannedRecycle=a.Recycle.ToList();plannedBounce=a.Bounce.Select(i=>routeEnemies[i].Card).ToList();
                recyclePairs=a.Recycle.Length/2;recycleClicks=0;return true;
            }
            if(a.Type==ExecutorType.SpellSet)return Bot.GetSpells().Count(c=>c.Sequence<5)<5;
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Zero)
            {
                if(!Desc(CardId.Zero,1)||!CanSplit||DefaultCheckWhetherCardIsNegated(Card))return false;
                plannedSplitTarget=a.Target>=0&&a.Target<routeEnemies.Count?routeEnemies[a.Target].Card:null;
                if(plannedSplitTarget!=null&&!ZeroDestroyTarget(plannedSplitTarget))return false;
                plannedSplitDecision=true;plannedSplitSelf=a.SelfDestroy;plannedSplitSources=a.SplitSources;return true;
            }
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Raye && a.Next!=0)
            {
                if(rayeTagSpent||!Ready(a.Next)||DefaultCheckWhetherCardIsNegated(Card))return false;
                tagTarget=a.Next;plannedLinkZone=a.Zone;return true;
            }
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Crown && a.Target>=0 && a.Target<routeEnemies.Count)
            {
                var target=routeEnemies[a.Target].Card;
                if(!Enemy.GetMonsters().Contains(target)||!CompatibleRemoval(target,RemovalMethod.Negate,false,false))return false;
                pendingCrown=target;return true;
            }
            if(a.Type==ExecutorType.Activate && a.Id==CardId.HornetDrones)return Open;
            if(a.Type==ExecutorType.Activate && a.Id==CardId.Upstart)return DefaultCheckWhetherBotCanDraw();
            if(a.Type==ExecutorType.Summon||a.Type==ExecutorType.MonsterSet)
            {if(normalUsed)return false;normalUsed=true;return true;}
            if(a.Type==ExecutorType.Repos)return true;
            if(a.Type==ExecutorType.SpSummon && RouteLinks.Contains(a.Id))
            {
                if(!Ready(a.Id))return false;
                var materials=ResolvePlannedMaterials(a.Materials);
                if(materials==null||materials.Count==0)return false;
                plannedLinkMaterials=materials;plannedLinkZone=a.Zone;
                if(a.Id==CardId.Zeke){plannedZekeTarget=a.Target>=0&&a.Target<routeEnemies.Count?routeEnemies[a.Target].Card:null;plannedZekeTrigger=true;}
                if(a.Id==CardId.Azalea)
                {
                    plannedAzaleaTarget=a.Target>=0&&a.Target<routeEnemies.Count?routeEnemies[a.Target].Card:null;
                    if(plannedAzaleaTarget!=null&&!CompatibleRemoval(plannedAzaleaTarget,RemovalMethod.Destroy,true,true))return false;
                    plannedAzaleaTrigger=true;
                }
                return true;
            }
            if(a.Id==CardId.Linkage && a.Next!=0)
            {
                var fuel=Bot.GetMonsters().Concat(Bot.GetSpells()).FirstOrDefault(c=>c.Id==a.Fuel && c!=Card && !CannotReachGrave(c));
                if(!Open||fuel==null||!Ready(a.Next))return false;
                linkageFuel=fuel;linkageTarget=a.Next;plannedLinkZone=a.Zone;return true;
            }
            if(a.Id==CardId.WidowAnchor && a.Target>=0 && a.Target<routeEnemies.Count)
            {
                var target=routeEnemies[a.Target].Card;
                if(!Open || !Enemy.GetMonsters().Contains(target) || !CanAnchor(target))return false;
                if(a.TakeControl && (Spells<3 || !CompatibleRemoval(target,RemovalMethod.Control,false,true)))return false;
                pendingAnchor=target;stealAnchor=a.TakeControl;
                Audit("planner Anchor target="+target.Id+" control="+stealAnchor);return true;
            }
            if(a.Type==ExecutorType.SpSummon && a.Id==CardId.Zeke)
            {
                if(!Ready(a.Id)||Bot.GetMonsterCount()!=2)return false;
                plannedZekeTarget=a.Target>=0 && a.Target<routeEnemies.Count?routeEnemies[a.Target].Card:null;
                return true;
            }
            if(a.Type==ExecutorType.Activate&&a.Id==CardId.Engage)return Open && DefaultCheckWhetherBotCanSearch();
            if(a.Type==ExecutorType.Activate&&a.Id==CardId.Rota)
            {if(!DefaultCheckWhetherBotCanSearch())return false;AI.SelectCard(a.Search);return true;}
            return fallback();
        }
        private string StrategicGoal()
        {
            if(DirectLethal())return "lethal";
            if(Enemy.GetMonsters().Any(LiveDisruptor) || KnownCounterTraps()>0)return "break-board";
            if(SurvivalRisk())return "survive";
            return StarterInHand() || Ace!=null?"control":"recover";
        }
        private bool EvaluateOffer(ExecutorType type,int id,Func<bool> handler)
        {
            // State is captured before handlers that mutate HOPT or selection
            // preferences. It is not an enumeration of all server offers.
            string before=AuditState();
            if(type==ExecutorType.Activate && Card!=null && IsIdlePrompt && RankedHandler(type,id)==null)
                Audit("UNMODELED_ACTION card="+id+" desc="+ActivateDescription+" location="+Card.Location+" handler="+handler.Method.Name);
            bool accepted=!(type==ExecutorType.Activate&&Card!=null&&DefaultCheckWhetherCardIdIsNegated(Card.Id)) &&
                !(type==ExecutorType.Activate && Card!=null && (Card.IsSpell()||Card.IsTrap()) &&
                (Card.Location==CardLocation.Hand||Card.Location==CardLocation.SpellZone) &&
                (DefaultCheckWhetherSpellActivateWillBeNegated(Card)||
                 Card.Location==CardLocation.SpellZone&&infiniteImpermanenceNegatedColumns.Contains(Card.Sequence))) && handler();
            string name=handler.Method.Name;
            if(!accepted)
            {
                string key=type+":"+id+":"+ActivateDescription+":"+name+":"+before;
                if(rejectedOffers.Count<256 && rejectedOffers.Add(key))
                    Audit("reject "+type+" card="+id+" desc="+ActivateDescription+" handler="+name+
                        " reason="+RejectReason(type,id,name)+" "+before);
                return false;
            }
            var a=new DecisionAudit{Number=++decisionNumber,CardId=id,Action=type.ToString(),Handler=name,
                Before=before,BeforeHand=Bot.Hand.Count,BeforeMonsters=Bot.GetMonsterCount()};
            if(type==ExecutorType.Activate)
            {
                if(id==CardId.Linkage)a.ExpectedLink=linkageTarget;
                if(id==CardId.Raye && Card.Location==CardLocation.MonsterZone)a.ExpectedLink=tagTarget;
                if(id==CardId.Crown){a.Target=pendingCrown;a.ExpectNegation=true;}
                if(id==CardId.WidowAnchor){a.Target=pendingAnchor;a.ExpectNegation=true;}
                if(id==CardId.Droplet){a.Target=pendingDropletTarget;a.ExpectNegation=true;}
                if((id==CardId.Zeke && !Desc(CardId.Zeke,1)) || id==CardId.Azalea || id==CardId.Fallen || id==CardId.Typhon)
                    a.ExpectRemoval=true; // exact target populated by actual selection
                pendingDecision=a;
            }
            else pendingDecision=a;
            Audit("#"+a.Number+" accept "+a.Action+" card="+id+" handler="+name+
                " desc="+ActivateDescription+" expectedLink="+a.ExpectedLink+" target="+AuditCard(a.Target)+" "+before);
            // Accepted actions invalidate the pre-action projection even if
            // the next engine callback does not contain a movement event.
            InvalidateRoute();
            return true;
        }
        private string RejectReason(ExecutorType type,int id,string handler)
        {
            if(type==ExecutorType.Activate && Card!=null && DefaultCheckWhetherCardIsNegated(Card))return "activation currently negated";
            if(type==ExecutorType.Summon && normalUsed)return "normal summon unavailable";
            if(id==CardId.Linkage && GraveRedirect(false))return "spell cannot reach grave";
            if(id==CardId.Linkage && !Open)return "main monster zone occupied";
            if(id==CardId.Zero && zeroSpent)return "shared Zero HOPT consumed";
            if(id==CardId.Raye && Card!=null && Card.Location==CardLocation.MonsterZone && rayeTagSpent)return "Raye tag consumed";
            if(id==CardId.Fallen && fallenSpent)return "Fallen HOPT consumed";
            if(id==CardId.Fallen && GraveRedirect(true))return "extra monster cannot reach grave as cost";
            if(id==CardId.Droplet && DropletCosts().Count==0)return "no affordable legal grave cost";
            if(id==CardId.WidowAnchor && !Open)return "main monster zone occupied";
            if(type==ExecutorType.SpSummon && !Ready(id) && id!=CardId.Typhon)return "extra summon unavailable";
            return handler+" predicate false (see state and specialized hold trace)";
        }
        private void AuditChainResult(DecisionAudit a,bool negated)
        {
            string observed="unverified";
            if(a.ExpectedLink!=0)observed=Bot.HasInMonstersZone(a.ExpectedLink)?"expected link present":"expected link absent";
            else if(a.Search!=0)observed=Bot.HasInHand(a.Search)?"selected card in hand":"selected card not in hand";
            else if(a.Target!=null && a.ExpectRemoval)observed=a.Target.Controller!=1 ||
                a.Target.Location!=CardLocation.MonsterZone && a.Target.Location!=CardLocation.SpellZone?
                "target left opposing field":"target still on opposing field";
            else if(a.Target!=null && a.ExpectNegation)observed=a.Target.IsDisabled()||a.Target.Controller==0?
                "target disabled or controlled":"negation not confirmed";
            Audit("#"+a.Number+" chainResult reportedNegated="+negated+" observed="+observed+" "+AuditState());
        }
        private void RecordSelection(IList<ClientCard> offered,IList<ClientCard> chosen,int hint,int min,int max)
        {
            var x=Duel.GetCurrentSolvingChainInfo()??Duel.CurrentChainInfo.LastOrDefault();
            if(chosen==null){Audit("select delegated hint="+hint+" offeredCount="+offered.Count);return;}
            if(x==null){Audit("select no-chain hint="+hint+" chosen="+string.Join(",",chosen.Select(AuditCard)));return;}
            int index=Duel.SolvingChainIndex>0?Duel.SolvingChainIndex:Duel.CurrentChainInfo.Count;
            DecisionAudit a;
            if (x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Crown) &&
                (hint == HintMsg.Faceup || hint == HintMsg.Disable) && chosen.Count == 1)
                crownSelections[index] = chosen[0];
            if(!chainAudit.TryGetValue(index,out a))a=pendingDecision;
            if(a!=null && x.ActivatePlayer==0 && a.CardId==x.ActivateId && chosen.Count>0)
            {
                if(hint==HintMsg.AddToHand)a.Search=chosen[0].Id;
                if(hint==HintMsg.SpSummon && a.ExpectedLink!=0)a.ExpectedLink=chosen[0].Id;
                if(a.ExpectRemoval && chosen[0].Controller==1)a.Target=chosen[0];
                if(a.ExpectNegation && chosen[0].Controller==1)a.Target=chosen[0];
            }
            Audit("select chain="+index+" source="+x.ActivateId+" player="+x.ActivatePlayer+
                " hint="+hint+" min="+min+" max="+max+" offered="+string.Join(",",offered.Select(AuditCard))+
                " chosen="+string.Join(",",chosen.Select(AuditCard)));
        }
        private int redirectThroughTurn;
        private List<RouteChoice> routeCache;
        private MainPhase routePrompt, chainPromptMain;
        private readonly HashSet<string> observedChainOffers=new HashSet<string>();
        private RouteGoal routeHoldOutcome;
        private List<RouteEnemy> routeEnemies;
        private List<ControlThreat> routeControlThreats;
        private List<int> routeHandCounters=new List<int>();
        private HashSet<int> routeFallenEnablers;
        private sealed class RouteEnemy
        {
            public ClientCard Card;
            public int PublicSet;
            public bool UncertainSet, Rescue, Purge;
            public int Attack, ReturnAttack, BattleBoost;
            public bool ReturningRule, GraveDirectAttack, UnknownEffect, QuickRemoval, LeaveTrigger, QuickFusion, QuickReplacement, GroupSummonLock;
            public Departure LeaveEvents;
            public bool Recurring, TrapCounter, SearchLock, AlbazFusion, Fusion, BrandedKing;
            public bool Monster, Counter, MonsterCounter, SharedCounter, DestroySpell, DestroyMonster, DestroyNonTarget, BanishMonster, BounceSpell, NegateSpell, Anchor, Control, RedirectAll, RedirectMonster;
            public bool GraveReviveCandidate;
        }
        private sealed class RouteState
        {
            // D holds guaranteed copies in the Deck. Unknown draws/banishes reduce
            // each per-ID lower bound; the actual remaining deck size is separate.
            public Dictionary<int,int> H = new Dictionary<int,int>(), D = new Dictionary<int,int>(),
                G = new Dictionary<int,int>(), E = new Dictionary<int,int>(),
                B = new Dictionary<int,int>(), L = new Dictionary<int,int>(), R = new Dictionary<int,int>();
            public List<int> Bodies = new List<int>();
            public Dictionary<int,int> BodyBonus = new Dictionary<int,int>();
            // Keep real MMZ/EMZ placement even when it differs from the usual card-type placement.
            public Dictionary<int,bool> MainZoneOverrides = new Dictionary<int,bool>();
            public Dictionary<int,int> ZoneByBody=new Dictionary<int,int>();
            public int Removed, Muted, Protected, Counters, MonsterCounters, Spells, LP, Mask, DrawCredit, Steps;
            public int Temporary, EnemyDraws, RemovalSpent, ZekeBoost, RecycleSpent, HandCountersSpent, HalfAttack, AnchorMuted, EnemyGraveTaken;
            public bool OpeningAvailable, MaxxActive, PublicMaxxSpent, PublicDrollSpent, PublicFuwalosSpent, EnemyDrawLocked;
            public int SummonEvents, DeckExtraSummonEvents, FuwalosActive, PendingEnemyTrigger, EndPhaseTriggers;
            public bool SpentProtectedFuel, KagariRecovered, AlbionSent, ShizukuSearchAvailable;
            public HashSet<int> ProtectedSpent=new HashSet<int>();
            public bool TyphonLocked, TyphonActive, TyphonUsed;
            public int TyphonOverlay, TyphonOwnMaterial;
            public HashSet<int> DisabledBodies=new HashSet<int>(), FaceDownBodies=new HashSet<int>(), DefenseBodies=new HashSet<int>();
            public bool ZekeUsed, RozeHandUsed, CamelliaMillUsed, TalentUsed, EcclesiaUsed, LemnisgateUsed;
            public bool RayeReviveUsed,RozeGraveUsed,PendingRayeRevive,PendingRozeHand,PendingRozeGrave,LemnisgateGraveUsed,PendingLemnisgateLink;
            public int DeckRemaining, UnknownDeckMoves, EnemyHand, EnemyRecursion;
            public bool EnemyMainEffect, LingeringSearchLock;
            public string Path="";
            public bool Normal, Split, Tag, Fallen, Droplet, Crown, Lock, Vision, Desires, CanDraw, CanSearch, RayeGY;
            public RouteState Copy()
            {
                var n = (RouteState)MemberwiseClone();
                n.H = new Dictionary<int,int>(H); n.D = new Dictionary<int,int>(D);
                n.G = new Dictionary<int,int>(G); n.E = new Dictionary<int,int>(E); n.R=new Dictionary<int,int>(R);
                n.B = new Dictionary<int,int>(B); n.L = new Dictionary<int,int>(L);
                n.Bodies = new List<int>(Bodies);n.BodyBonus=new Dictionary<int,int>(BodyBonus);n.DisabledBodies=new HashSet<int>(DisabledBodies);n.FaceDownBodies=new HashSet<int>(FaceDownBodies);n.DefenseBodies=new HashSet<int>(DefenseBodies);
                n.ProtectedSpent=new HashSet<int>(ProtectedSpent);
                n.MainZoneOverrides=new Dictionary<int,bool>(MainZoneOverrides);
                n.ZoneByBody=new Dictionary<int,int>(ZoneByBody);
                return n;
            }
        }
        private sealed class RouteCost
        {
            public int Id;
            public CardLocation Source;
        }
        private sealed class RouteChoice
        {
            public ExecutorType Type;
            public int Id, Search, Target = -1, Fuel, Cost, Next, Mode, SelfDestroy;
            public CardLocation Source;
            public bool FromGrave, LockMonster, TakeControl;
            public int[] Recycle, Bounce, Materials;
            public int SplitSources=-1,Zone=-1;
            public RouteCost[] DropletCosts;
            public int[] DropletTargets;
            public int DropletLockTypes;
            public RouteGoal Outcome,SuccessOutcome,FailureOutcome;
            public RouteObjective SelectedObjective;
            public int ProofActions, ProofDraws;
            public string AttemptReason;
            public bool GuideContinuation, TimingOutcomesBuilt, RemovalOutcomesBuilt;
            public List<RecoveryBranch> ImmediateRecovery;
            public RouteState Paid, Interrupted, Returned;
            public bool PurgeRisk, WipeRisk, IzunaRisk;
            public bool KnownRisk
            {
                get { return Returned != null || PurgeRisk || WipeRisk || IzunaRisk; }
            }
            public EndboardCost ResourceCost;
            public string BestPath,FailurePath;
            public RouteState Success, Failure;
            public List<RouteState> OtherFailures = new List<RouteState>();
            public IEnumerable<RouteState> Failures()
            { if(Failure!=null)yield return Failure; foreach(var f in OtherFailures)yield return f; }
            public void AddFailure(RouteState f)
            { if(Failure==null)Failure=f;else OtherFailures.Add(f); }
            public string Label;
        }
        private static readonly int[] RouteLinks = { CardId.Kagari, CardId.Hayate, CardId.Shizuku,
            CardId.Zero, CardId.Zeke, CardId.Camellia, CardId.Azalea, CardId.Amatsu };
        private static readonly int[] RouteSearches = { CardId.Engage, CardId.Raye, CardId.Roze,
            CardId.HornetDrones, CardId.Linkage, CardId.WidowAnchor, CardId.Lemnisgate };
        private static int N(Dictionary<int,int> a, int id) { int n; return a.TryGetValue(id, out n) ? n : 0; }
        private static void Change(Dictionary<int,int> a, int id, int delta)
        {
            int n = N(a,id) + delta;
            if (n > 0) a[id] = n; else a.Remove(id);
        }
        private static bool RouteDefaultMainBody(int id) { return id < 0 || !RouteLinks.Contains(id); }
        private static bool RouteMainBody(RouteState n,int id)
        {
            bool main;
            return n.MainZoneOverrides.TryGetValue(id,out main)?main:RouteDefaultMainBody(id);
        }
        private static void RouteRememberZone(RouteState n,int id,bool main)
        {
            if(main!=RouteDefaultMainBody(id))n.MainZoneOverrides[id]=main;
            else n.MainZoneOverrides.Remove(id);
        }
        private static void RouteForgetBody(RouteState n,int id)
        {
            if(n.Bodies.Contains(id))return;
            if(id==CardId.Shizuku)n.ShizukuSearchAvailable=false;
            n.BodyBonus.Remove(id);n.DisabledBodies.Remove(id);
            n.DefenseBodies.Remove(id);n.FaceDownBodies.Remove(id);n.MainZoneOverrides.Remove(id);n.ZoneByBody.Remove(id);
        }
        private static bool RouteSpell(int id)
        {
            return id == CardId.Engage || id == CardId.Rota || id == CardId.HornetDrones ||
                id == CardId.Linkage || id == CardId.WidowAnchor || id == CardId.Lemnisgate ||
                id == CardId.Fallen || id == CardId.Droplet || id == CardId.Crown || id == CardId.Crossout ||
                id == CardId.Upstart || id == CardId.Vision || id == CardId.PotOfDesires || id == CardId.Talent;
        }
        private static bool RouteSkySpell(int id)
        {
            return id == CardId.Engage || id == CardId.HornetDrones || id == CardId.Linkage ||
                id == CardId.WidowAnchor || id == CardId.Lemnisgate;
        }
        private static bool RouteOpen(RouteState n) { return !n.Bodies.Any(id=>RouteMainBody(n,id)); }
        private static int RouteMainSlots(RouteState n)
        { return Math.Max(0,5-n.Bodies.Count(id=>RouteMainBody(n,id))); }
        private static bool RouteZeroHasRoom(RouteState n)
        { return RouteMainSlots(n)+(n.Bodies.Contains(CardId.Zero)&&RouteMainBody(n,CardId.Zero)?1:0)>=2; }
        private bool RouteStandingSpell(RouteState n,int id)
        {
            return routeEnemies.Where((e,i)=>RouteActive(n,i)).Any(e=>e.Card.IsCode(id)&&
                e.Card.IsFaceup()&&!e.Card.IsDisabled()&&e.Card.Location==CardLocation.SpellZone)||
                Bot.GetSpells().Any(c=>c.IsCode(id)&&c.IsFaceup()&&!c.IsDisabled());
        }
        private bool RouteGraveLocked(RouteState n) { return RouteStandingSpell(n,47355498); }
        private bool RouteAntiSpell(RouteState n) { return RouteStandingSpell(n,58921041); }
        private static bool RouteCanActivateSpell(RouteState n,int id,bool antiSpell)
        {
            return N(n.L,id)>0||!antiSpell&&N(n.H,id)>0&&n.B.Values.Sum()<5;
        }
        // Opponent-turn forecast: the shared Zero HOPT resets at turn change.
        // The extra zone occupied by Zero does not count toward the two MMZs.
        private static bool RouteZeroReadyNextTurn(RouteState n)
        {
            return n.Bodies.Contains(CardId.Zero)&&!n.DisabledBodies.Contains(CardId.Zero)&&!n.FaceDownBodies.Contains(CardId.Zero)&&
                RouteZeroHasRoom(n)&&
                N(n.D,CardId.Raye)+N(n.G,CardId.Raye)>0&&
                N(n.D,CardId.Roze)+N(n.G,CardId.Roze)>0;
        }
        private static int RouteLemnisgatePairs(RouteState n,bool afterSplit)
        {
            int monsters=n.G.Where(p=>RouteLinks.Contains(p.Key)||p.Key==CardId.Raye||p.Key==CardId.Roze).Sum(p=>p.Value);
            int spells=n.G.Where(p=>RouteSkySpell(p.Key)).Sum(p=>p.Value);
            if(afterSplit&&RouteZeroReadyNextTurn(n))
            {
                // Tribute adds Zero. The two pilots leave the GY if available.
                // Match the executor's grave-first selection, not double-count.
                monsters+=1-(N(n.G,CardId.Raye)>0?1:0)-(N(n.G,CardId.Roze)>0?1:0);
            }
            return Math.Max(0,Math.Min(monsters,spells));
        }
        private int RouteControlSetup(RouteState n)
        {
            if(!RouteOpen(n))return 0;
            bool split=RouteZeroReadyNextTurn(n)&&!RouteRedirect(n,true)&&!RouteGroupSummonBlocked(n)&&
                (!RouteGraveLocked(n)||N(n.D,CardId.Raye)>0&&N(n.D,CardId.Roze)>0);
            if(!split)return 0;
            // Game8 Engage opening: two spent links + Zero + three spells
            // allow two bounces after the split. A set card, not a hand card,
            // is required. This is a resource witness, not guaranteed resolution.
            int pairs=Math.Max(RouteLemnisgatePairs(n,false),RouteLemnisgatePairs(n,true));
            return !RouteGraveLocked(n)&&N(n.B,CardId.Lemnisgate)>0&&pairs>=2?1+Math.Min(2,RouteBounceLimit(pairs*2)):1;
        }
        private static bool RouteHas(RouteState n, int id) { return N(n.H,id) + N(n.L,id) > 0; }
        private bool RouteSpellActivationBlocked(RouteState n)
        {
            // c68462976.lua: opposing Village locks our spell activations
            // only while its controller has a face-up Spellcaster and we do not.
            if(!routeEnemies.Where((e,i)=>RouteActive(n,i)).Any(e=>e.Card.IsCode(68462976)&&e.Card.IsFaceup()&&!e.Card.IsDisabled()))return false;
            bool enemyCaster=routeEnemies.Where((e,i)=>RouteLive(n,i)).Any(e=>e.Monster&&e.Card.IsFaceup()&&(e.Card.Race&2)!=0);
            bool ownCaster=n.Bodies.Any(id=>!n.FaceDownBodies.Contains(id)&&(id<0?(routeEnemies[-id-1].Card.Race&2)!=0:
                YGOSharp.OCGWrapper.NamedCard.Get(id)!=null&&(YGOSharp.OCGWrapper.NamedCard.Get(id).Race&2)!=0));
            return enemyCaster&&!ownCaster;
        }
        private bool RouteKnownRevive(ClientCard c)
        {
            return c!=null&&c.Location==CardLocation.Grave&&c.IsMonster()&&!c.IsExtraCard()&&
                (c.HasType(CardType.Normal)||c.IsCode(CardId.Raye,CardId.Roze,CardId.AshBlossom,CardId.GhostBelle,
                    CardId.MaxxC,CardId.DrollLockBird,CardId.Fuwalos));
        }
        private bool RouteEffectAvailable(RouteState n,int id)
        {
            return RouteHas(n,id)&&!DefaultCheckWhetherCardIdIsNegated(id)&&(!RouteSpell(id)||
                RouteCanActivateSpell(n,id,RouteAntiSpell(n))&&!RouteSpellActivationBlocked(n)&&!RouteStandingSpell(n,61740673));
        }
        private static bool RouteSearchLock(ClientCard c)
        {
            return c!=null&&c.IsFaceup()&&!c.IsDisabled()&&
                (c.Location==CardLocation.MonsterZone&&c.IsCode(71564252,15291624)||
                 c.Location==CardLocation.SpellZone&&c.IsCode(1149109,59305593,80320877));
        }
        private static bool RouteReady(RouteState n, int id)
        {
            int i = Array.IndexOf(RouteLinks,id);
            return !n.TyphonLocked && i >= 0 && N(n.E,id) > 0 && (n.Mask & (1 << i)) == 0;
        }
        private static bool RouteLive(RouteState n, int i) { return (n.Removed & (1 << i)) == 0; }
        private static bool RouteActive(RouteState n, int i) { return RouteLive(n,i) && (n.Muted & (1 << i)) == 0; }
        private bool RouteRedirect(RouteState n, bool monster)
        {
            if (redirectThroughTurn >= Duel.Turn && redirectThroughTurn != 0) return true;
            for (int i=0;i<routeEnemies.Count;i++)
                if (RouteActive(n,i) && (routeEnemies[i].RedirectAll || monster && routeEnemies[i].RedirectMonster)) return true;
            return false;
        }
        // c6772168.lua: Oceanus in EMZ redirects opponent-owned monsters;
        // in MMZ it instead restricts attack targets.
        private bool OceanusRedirect(ClientCard c)
        {
            return c!=null && c.Controller==1 && c.IsCode(6772168) &&
                c.Location==CardLocation.MonsterZone && c.Sequence>=5 &&
                c.IsFaceup() && !c.IsDisabled() && !crownProtected.Contains(c) &&
                !Bot.HasInSpellZone(30459350,true,true) && !Enemy.HasInSpellZone(30459350,true,true);
        }
        private bool GraveRedirect(bool monster)
        {
            return DefaultCheckWhetherBotWillBeBanished(monster?CardType.Monster:CardType.Spell,
                monster?CardLocation.MonsterZone:CardLocation.SpellZone) ||
                monster && Enemy.GetMonsters().Any(OceanusRedirect) ||
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c=>LuaRedirect(c,monster));
        }
        private bool CannotReachGrave(ClientCard c)
        {
            return c==null || DefaultCheckWhetherBotWillBeBanished(c) ||
                c.IsMonster() && Enemy.GetMonsters().Any(OceanusRedirect) ||
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(e=>LuaRedirect(e,c.IsMonster()));
        }
        private bool ActiveRuleThreat(ClientCard c)
        {
            return c!=null && c.Controller==1 && c.IsFaceup() && !c.IsDisabled() &&
                !crownProtected.Contains(c) && (c.IsCode(6772168)?
                    c.Location==CardLocation.MonsterZone && (OceanusRedirect(c) || c.Sequence<5 || LuaHas(c,LuaKind.Rule,true)):
                    PublicGroupSummonLock(c)||c.IsFloodgate() || LuaHas(c,LuaKind.Rule,true));
        }
        private enum OpponentEffect { Unknown, AttributeChange, Removal, Engine, Counter, Persistent, Damage, BattleInterference }
        private static bool ChainActivationZone(LuaEffect e,CardLocation location)
        {
            if(e.Type.Contains("EFFECT_TYPE_ACTIVATE"))return location==CardLocation.SpellZone;
            if(!(e.Type.Contains("EFFECT_TYPE_TRIGGER")||e.Type.Contains("EFFECT_TYPE_QUICK")||
                e.Type.Contains("EFFECT_TYPE_IGNITION")||e.Type.Contains("EFFECT_TYPE_FLIP")))return false;
            if(e.Range.Length>0)
                return (location==CardLocation.MonsterZone||location==CardLocation.SpellZone)&&e.Range.Contains("LOCATION_ONFIELD")||
                    location==CardLocation.Deck&&e.Range.Contains("LOCATION_DECK")||
                    location==CardLocation.Hand&&e.Range.Contains("LOCATION_HAND")||
                    location==CardLocation.Grave&&e.Range.Contains("LOCATION_GRAVE")||
                    location==CardLocation.Removed&&e.Range.Contains("LOCATION_REMOVED")||
                    location==CardLocation.MonsterZone&&e.Range.Contains("LOCATION_MZONE")||
                    location==CardLocation.SpellZone&&(e.Range.Contains("LOCATION_SZONE")||
                        e.Range.Contains("LOCATION_FZONE")||e.Range.Contains("LOCATION_PZONE"))||
                    location==CardLocation.Extra&&e.Range.Contains("LOCATION_EXTRA");
            // Single event triggers often have no SetRange in Lua.
            if(e.Code=="EVENT_TO_GRAVE")return location==CardLocation.Grave;
            if(e.Code=="EVENT_REMOVE")return location==CardLocation.Removed;
            if(e.Code=="EVENT_SUMMON_SUCCESS"||e.Code=="EVENT_SPSUMMON_SUCCESS"||
                e.Code=="EVENT_FLIP_SUMMON_SUCCESS"||e.Code=="EVENT_FLIP"||
                e.Type.Contains("EFFECT_TYPE_FLIP"))return location==CardLocation.MonsterZone;
            if(e.Code=="EVENT_LEAVE_FIELD"||e.Code=="EVENT_DESTROYED")
                return location==CardLocation.Grave||location==CardLocation.Removed||
                    location==CardLocation.Hand||location==CardLocation.Extra||location==CardLocation.Deck;
            return false;
        }
        private List<LuaEffect> ChainKnowledge(ChainInfo x)
        {
            if(x==null)return new List<LuaEffect>();
            var p=Profile(x.ActivateId);
            var exact=p.Effects.Where(e=>e.Description>=0 &&
                x.ActivateDescription==StringId(x.ActivateId,e.Description)).ToList();
            // A description can be shared across registrations. Prefer a
            // compatible activation snapshot; a range-less unusual callback
            // remains usable by exact description if no known zone contradicts it.
            if(exact.Count>0)
            {
                var located=exact.Where(e=>ChainActivationZone(e,x.ActivateLocation)).ToList();
                if(located.Count>0)return located;
                return exact.Where(e=>e.Range.Length==0 &&
                    !e.Type.Contains("EFFECT_TYPE_ACTIVATE") &&
                    (e.Type.Contains("EFFECT_TYPE_TRIGGER")||e.Type.Contains("EFFECT_TYPE_QUICK")||
                     e.Type.Contains("EFFECT_TYPE_IGNITION")||e.Type.Contains("EFFECT_TYPE_FLIP")) &&
                    e.Code!="EVENT_TO_GRAVE"&&e.Code!="EVENT_REMOVE"&&e.Code!="EVENT_SUMMON_SUCCESS"&&
                    e.Code!="EVENT_SPSUMMON_SUCCESS"&&e.Code!="EVENT_FLIP_SUMMON_SUCCESS"&&e.Code!="EVENT_FLIP"&&
                    e.Code!="EVENT_LEAVE_FIELD"&&e.Code!="EVENT_DESTROYED").ToList();
            }
            bool generic=x.ActivateDescription==0||x.ActivateDescription==-1||
                x.ActivateDescription==StringId(x.ActivateId,0);
            if(!generic)return exact;
            // No-description clones (Torrential, Bystials, summon triggers)
            // can share an outcome. Preserve all plausible candidates; callers
            // require agreement and must not assume a particular event resolved.
            return p.Effects.Where(e=>
                (e.Description<0||x.ActivateDescription==0||x.ActivateDescription==-1)&&
                ChainActivationZone(e,x.ActivateLocation)).ToList();
        }
        private bool PendingNonTargetMonsterEffect()
        {
            for(int i=0;i<Duel.CurrentChainInfo.Count;i++)
            {
                var x=Duel.CurrentChainInfo[i];
                if(x.ActivatePlayer!=1||!PendingLink(i)||PendingNegation(x.RelatedCard))continue;
                var matches=ChainKnowledge(x);
                if(matches.Count>0 && matches.All(e=>e.Impact.Any(v=>v=="non_target_monster_banish"||v=="non_target_monster_negate_all"||v=="non_target_monster_send") ||
                    (e.Kind&(LuaKind.Remove|LuaKind.Negate))!=0 && e.Target.IndexOf("Duel.SelectTarget",StringComparison.Ordinal)<0 &&
                    e.Operation.Contains("LOCATION_MZONE") && (e.Operation.Contains("Duel.Remove")||e.Operation.Contains("Duel.Destroy")||e.Operation.Contains("EFFECT_DISABLE")) &&
                    !e.Operation.Contains("Duel.GetFirstTarget") && !e.Operation.Contains("CHAININFO_TARGET_CARDS")))return true;
                if(x.ActivateLocation==CardLocation.SpellZone&&PublicQuickFusion(x.RelatedCard)&&
                    Profile(x.ActivateId).Effects.Any(e=>e.Impact.Contains("non_target_monster_send")))return true;
            }
            return false;
        }
        private OpponentEffect ReadOpponentEffect(ChainInfo x)
        {
            if(x==null || x.ActivatePlayer!=1)return OpponentEffect.Unknown;
            // Public monster-zone activations. Ripper's search is effect 0.
            if (x.ActivateLocation == CardLocation.MonsterZone)
            {
                if (x.IsActivateCode(HarpieSistersTx) && x.ActivateDescription == StringId(HarpieSistersTx, 2))
                    return OpponentEffect.Removal;
                if (x.IsActivateCode(K9Ripper) && x.ActivateDescription == StringId(K9Ripper, 1))
                    return OpponentEffect.Counter;
            }
            var profile=Profile(x.ActivateId);
            var matches=ChainKnowledge(x);
            // Cloned registrations can share the same description and outcome.
            if(matches.Count>0 && matches.Select(e=>e.Kind).Distinct().Count()==1)
            {
                var k=matches[0].Kind;
                if(matches.All(e=>e.Operation.Contains("Duel.SendtoHand") && e.Target.Contains("LOCATION_DECK") && !e.Operation.Contains("Duel.Destroy") && !e.Operation.Contains("Duel.Remove")))return OpponentEffect.Engine;
                if((k&LuaKind.Negate)!=0)return OpponentEffect.Counter;
                if((k&LuaKind.Remove)!=0)return OpponentEffect.Removal;
                if((k&LuaKind.Damage)!=0)return OpponentEffect.Damage;
                if((k&LuaKind.BattleInterference)!=0)return OpponentEffect.BattleInterference;
                if((k&(LuaKind.Engine|LuaKind.Direct|LuaKind.Boost|LuaKind.Rule))!=0)return OpponentEffect.Engine;
                if(k==LuaKind.Attribute && profile.VersionVerified)return OpponentEffect.AttributeChange;
            }
            // Extracted tags are clues, not authoritative outcomes. Require an
            // exact/unambiguous chain match and explicit operation evidence before
            // treating a formerly unclassified activation as a possible threat.
            if(matches.Count>0)
            {
                if(matches.All(e=>e.Evidence.Contains("phase_or_chain_rule") && e.Operation.Contains("Duel.ChangeChainOperation")))
                {Audit("KB possible chain replacement card="+x.ActivateId);return OpponentEffect.Counter;}
                if(matches.All(e=>e.Evidence.Contains("control_change") && e.Operation.Contains("Duel.GetControl") &&
                    (e.Target.Contains("0,LOCATION_MZONE")||e.Operation.Contains("0,LOCATION_MZONE"))))
                {Audit("KB possible opposing control change card="+x.ActivateId);return OpponentEffect.Removal;}
                if(matches.Any(e=>e.Evidence.Length>0))
                    Audit("KB effect evidence card="+x.ActivateId+" tags="+string.Join(",",matches.SelectMany(e=>e.Evidence).Distinct()));
            }
            if(profile.Found){
                // With description 0 the activation and a face-up continuous
                // effect may be indistinguishable. Use only the shared
                // persistent-source property, not a made-up exact operation.
                if(profile.ScriptMatched&&x.ActivateLocation==CardLocation.SpellZone&&
                    x.RelatedCard!=null&&PersistentSpellTrap(x.RelatedCard)&&
                    (x.ActivateDescription==0||x.ActivateDescription==-1||x.ActivateDescription==StringId(x.ActivateId,0))&&
                    profile.Effects.Any(e=>e.Impact.Contains("persistent_rule")&&e.Type.Contains("EFFECT_TYPE_ACTIVATE")))
                {
                    Audit("KB persistent-source response card="+x.ActivateId+" exact effect unresolved");
                    return OpponentEffect.Persistent;
                }
                // Some clients report no usable description for a trigger. A
                // possible wipe is enough to protect resources, not proof it resolves.
                if(Bot.GetSpells().Count>0 && profile.Effects.Any(e=>e.Impact.Contains("backrow_wipe")))
                {Audit("KB possible backrow wipe card="+x.ActivateId);return OpponentEffect.Removal;}
                Audit("lua chain unknown card="+x.ActivateId+" desc="+x.ActivateDescription);return OpponentEffect.Unknown;
            }
            // Verified against bundled scripts. Description identifies an
            // effect, not a generic measure of the danger of its source.
            if(x.IsActivateCode(33166263))
            {
                if(x.ActivateDescription==StringId(x.ActivateId,1))return OpponentEffect.AttributeChange;
                if(x.ActivateDescription==StringId(x.ActivateId,0))return OpponentEffect.Removal;
            }
            if(x.IsActivateCode(10673071))
            {
                if(x.ActivateDescription==StringId(x.ActivateId,2))return OpponentEffect.Counter;
                if(x.ActivateDescription==StringId(x.ActivateId,1) || x.ActivateDescription==StringId(x.ActivateId,0))
                    return OpponentEffect.Engine;
            }
            if(x.IsActivateCode(70383419) && x.ActivateDescription==StringId(x.ActivateId,0))return OpponentEffect.Engine;
            if(IsCounterDescription(x))return OpponentEffect.Counter;
            if(x.RelatedCard!=null && x.ActivateLocation==CardLocation.SpellZone &&
                PersistentSpellTrap(x.RelatedCard))return OpponentEffect.Persistent;
            return OpponentEffect.Unknown;
        }
        private ChainInfo PendingHostileEffect(ClientCard c)
        {
            for(int i=Duel.CurrentChainInfo.Count-1;i>=0;i--)
            {
                var x=Duel.CurrentChainInfo[i];
                if(x.ActivatePlayer==1 && x.RelatedCard==c && PendingLink(i))return x;
            }
            return null;
        }
        private bool MeaningfulHostileEffect(ClientCard c)
        {
            var x=PendingHostileEffect(c);
            if(x==null)return false;
            var effect=ReadOpponentEffect(x);
            if(effect==OpponentEffect.AttributeChange)
            {
                Audit("interaction hold: attribute-only effect card="+x.ActivateId+" desc="+x.ActivateDescription);
                return false;
            }
            if(effect!=OpponentEffect.Unknown)return true;
            if(x.ActivateLocation==CardLocation.MonsterZone&&x.IsActivateCode(68468459)&&Bot.GetMonsters().Count>0)return true;
            // Unknown effects need actual evidence rather than raw attack.
            return (x.Targets!=null && x.Targets.Any(t=>t.Controller==0)) ||
                (c!=null && Bot.GetSpells().Count>0 && Profile(x.ActivateId).Effects.Any(e=>e.Impact.Contains("backrow_wipe"))) ||
                ActiveRuleThreat(c) || EngineHub(c) ||
                c!=null && c.IsMonsterShouldBeDisabledBeforeItUseEffect();
        }
        private bool UrgentOpponentRemoval(ClientCard c)
        {
            return ActiveRuleThreat(c) || DangerousAttacker(c) ||
                PendingEnemyFieldEffect(c) && c.Location==CardLocation.SpellZone && PersistentSpellTrap(c) ||
                MeaningfulHostileEffect(c) && (c.Location==CardLocation.MonsterZone && EngineHub(c));
        }
        private RouteState RouteSnapshot(bool allowEndPhase=false,bool allowOpponentMain=false)
        {
            // Current public zone geometry is known. Future linked-zone arrows
            // still are not projected: native offers remain authoritative.
            // ID-keyed state cannot distinguish two same-name bodies with
            // incompatible position/disable/zone flags; decline that snapshot.
            if ((!Main&&!(allowOpponentMain&&Game8OpponentMain())&&!(allowEndPhase&&Duel.Phase==DuelPhase.End)) || Bot.GetMonsters().Any(c=>!c.IsFaceup()&&!c.IsCode(CardId.Raye,CardId.Roze)) ||
                Bot.GetMonsters().Where(c=>!borrowedMonsters.Contains(c))
                    .GroupBy(c=>c.Id).Any(g=>g.Select(c=>new{ Main=c.Sequence<5,Faceup=c.IsFaceup(),Attack=c.IsAttack(),Disabled=c.IsDisabled() }).Distinct().Count()>1))
                return null;
            routeEnemies = new List<RouteEnemy>();
            foreach (var c in Enemy.GetMonsters().Concat(Enemy.GetSpells()).Concat(Bot.GetMonsters().Where(c=>borrowedMonsters.Contains(c))).Take(20))
            {
                bool publicCard = c.IsFaceup();
                var e = new RouteEnemy { Card = c, Monster = c.Location == CardLocation.MonsterZone,
                    Attack = publicCard && c.IsMonster() ? Math.Max(0,c.Attack) : 0,
                    ReturningRule=publicCard && ReturningRule(c), GraveDirectAttack=publicCard && (LuaGraveDirect(c)||c.IsCode(6772168)),
                    ReturnAttack=publicCard && c.IsMonster()?Math.Max(c.Attack,c.BaseAttack):0,
                    BattleBoost=publicCard?KnownBattleBoost(c):0 };
                if (publicCard)
                {
                    e.Recurring = RecurringEngine(c);
                    e.Fusion=c.HasType(CardType.Fusion);e.AlbazFusion=e.Fusion&&PublicAlbazFusion(c);
                    e.SearchLock=RouteSearchLock(c);
                    e.UnknownEffect=LuaUnknown(c);
                    e.LeaveEvents=PublicLeaveEvents(c);e.LeaveTrigger=e.LeaveEvents!=Departure.None;
                    e.QuickFusion=PublicQuickFusion(c);
                    e.QuickReplacement=PublicQuickExtraReplacement(c);
                    e.GroupSummonLock=PublicGroupSummonLock(c);
                    e.QuickRemoval=Threat(c)&&Profile(c.Id).Effects.Any(f=>LuaRange(f,c) && f.Type.Contains("EFFECT_TYPE_QUICK") && (f.Kind&LuaKind.Remove)!=0 && (f.Operation.Contains("Duel.Remove")||f.Operation.Contains("Duel.Destroy")) && !f.Operation.Contains("Duel.GetFirstTarget") && !f.Target.Contains("Duel.SelectTarget"));
                    // c27533198 destroys opposing spells/traps only. Its
                    // face-up ID is public even on clients missing its name.
                    if (c.IsCode(HarpieSistersTx))
                        e.QuickRemoval = e.Monster && !c.IsDisabled() && !backrowWipeUsed.Contains(c);
                    e.Counter = SpellNegator(c) || SpecialSummonNegator(c);
                    e.SharedCounter=LuaCounter(c)||c.IsCode(89604813,21123811,84815190,27548199,61257789,70636044,37818794);
                    e.MonsterCounter=Threat(c) && !CounterSpentInChain(c,false) &&
                        (e.SharedCounter && e.Counter || c.IsCode(12381100,50954680,80453041) &&
                        !monsterCounterUsed.Contains(c) && !(c.IsCode(12381100)&&magiaMonsterUsed));
                    e.DestroySpell = CompatibleRemoval(c,RemovalMethod.Destroy,false,true) && UsefulRemoval(c,false);
                    e.DestroyMonster = CompatibleRemoval(c,RemovalMethod.Destroy,true,true);
                    e.DestroyNonTarget = ZeroDestroyTarget(c);
                    e.BanishMonster = CompatibleRemoval(c,RemovalMethod.Banish,true,true);
                    e.BounceSpell=CompatibleRemoval(c,RemovalMethod.Bounce,false,false);
                    e.NegateSpell = Threat(c) && CompatibleRemoval(c,RemovalMethod.Negate,false,false);
                    e.Anchor = CanAnchor(c);
                    e.Control = CompatibleRemoval(c,RemovalMethod.Control,false,false);
                    e.RedirectAll = !c.IsDisabled() && (LuaRedirect(c,false)||c.IsCode(48626373,58481572,30241314));
                    e.RedirectMonster = !c.IsDisabled() && (LuaRedirect(c,true)||c.IsCode(81674782) || OceanusRedirect(c));
                }
                if(!publicCard){e.BounceSpell=CompatibleRemoval(c,RemovalMethod.Bounce,false,false);e.DestroyNonTarget=ZeroDestroyTarget(c);e.DestroyMonster=CompatibleRemoval(c,RemovalMethod.Destroy,true,true);}
                if (!publicCard && c.Controller == 1 && c.Location == CardLocation.SpellZone && c.IsFacedown())
                {
                    knownEnemySets.TryGetValue(c, out e.PublicSet);
                    e.Rescue = e.PublicSet == AmazonessRescue && !rescueUsed;
                    e.Purge = e.PublicSet == DominusPurge && !purgeUsed;
                    // Unclassified revealed effects still warrant a stress check.
                    // Never consult a packet ID on an unconfirmed face-down card.
                    e.UncertainSet = e.PublicSet != AmazonessRescue && e.PublicSet != DominusPurge &&
                        e.PublicSet != 41420027 && e.PublicSet != 51339637 &&
                        e.PublicSet != 703897 && e.PublicSet != 19271881;
                }
                if(KnownCounterTrap(c)){e.Counter=true;e.TrapCounter=true;int publicId;e.BrandedKing=knownEnemySets.TryGetValue(c,out publicId)&&publicId==19271881;if(e.BrandedKing)e.MonsterCounter=true;}
                routeEnemies.Add(e);
            }
            // Public GY monsters with known ordinary summon procedures can
            // be considered for Fallen. Unknown inherent summon conditions
            // are deliberately not certified by the projection.
            foreach(var graveCard in Enemy.Graveyard.Where(RouteKnownRevive).Take(Math.Max(0,30-routeEnemies.Count)))
                routeEnemies.Add(new RouteEnemy{Card=graveCard,Monster=true,GraveReviveCandidate=true,
                    Attack=RouteBaseAttack(graveCard.Id),ReturnAttack=0});
            CaptureControlThreats();
            routeUncertainBackrow = routeEnemies.Any(e => e.UncertainSet);
            routeIzuna = KnownPublicHandIds().Contains(K9Izuna) && !observedEnemyHandEffects.Contains(K9Izuna);
            routePublicDroll=KnownPublicHandIds().Contains(CardId.DrollLockBird)&&!observedEnemyHandEffects.Contains(CardId.DrollLockBird)&&!DefaultCheckWhetherCardIdIsNegated(CardId.DrollLockBird);
            routePublicMaxx=KnownPublicHandIds().Contains(CardId.MaxxC)&&!observedEnemyHandEffects.Contains(CardId.MaxxC)&&!DefaultCheckWhetherCardIdIsNegated(CardId.MaxxC);
            routePublicFuwalos=KnownPublicHandIds().Contains(CardId.Fuwalos)&&!observedEnemyHandEffects.Contains(CardId.Fuwalos)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Fuwalos);
            routeHandCounters=KnownPublicHandIds().Where(id=>id==19096726||id==CardId.AshBlossom||id==CardId.GhostBelle||
                id==DominusPurge&&!purgeUsed)
                .Where(id=>!observedEnemyHandEffects.Contains(id)).Distinct().ToList();
            // c30271097: revival requires a face-up 0x1d7 monster in our field/GY.
            // Being listed on an Albaz support card is NOT the same setcode.
            routeFallenEnablers=new HashSet<int>(Bot.Graveyard.Concat(Bot.GetMonsters()).Concat(Bot.ExtraDeck)
                .Concat(Bot.Hand).Where(c=>c.IsMonster()&&c.HasSetcode(0x1d7)).Select(c=>c.Id));
            // An uncommon own redirect source is not modeled as removable.
            if (Bot.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsCode(30241314,81674782))) return null;
            var typhon=Bot.GetMonsters().FirstOrDefault(c=>c.IsCode(CardId.Typhon));
            var n = new RouteState { Normal = !normalUsed&&!typhonSummonLocked, Split = !zeroSpent&&!typhonSummonLocked, Tag = !rayeTagSpent&&!typhonSummonLocked,
                TyphonLocked=typhonSummonLocked,TyphonUsed=typhonBounceUsed,
                TyphonActive=typhon!=null&&(typhonXyzSummoned||typhon.HasXyzMaterial()),
                TyphonOverlay=typhon==null?0:typhon.Overlays.Count,KagariRecovered=kagariRecoveryResolved,AlbionSent=albionSentThisTurn,
                ShizukuSearchAvailable=summonedLinks.Contains(CardId.Shizuku)&&!shizukuSearchResolved,
                Fallen = !fallenSpent, Droplet = !routeDropletUsed, Crown = !routeCrownUsed, Lock = linkageLock, Vision = !visionUsed,
                Desires = !desiresUsed, Spells = Spells, LP = Enemy.LifePoints,
                CanDraw = DefaultCheckWhetherBotCanDraw(), CanSearch = DefaultCheckWhetherBotCanSearch(),
                RayeGY = Bot.HasInGraveyard(CardId.Raye), ZekeUsed=zekeBoostUsed,
                RozeHandUsed=rozeHandSpent,RayeReviveUsed=rayeReviveSpent,RozeGraveUsed=rozeGraveSpent,CamelliaMillUsed=camelliaMillUsed,TalentUsed=talentUsed,EcclesiaUsed=ecclesiaUsed,LemnisgateUsed=lemnisgateUsed,LemnisgateGraveUsed=lemnisgateGraveUsed,
                DeckRemaining=Bot.Deck.Count,EnemyHand=Enemy.Hand.Count,EnemyMainEffect=enemyMainEffect,
                EnemyRecursion=Enemy.Graveyard.Count(c=>PublicRecursion(c)),
                OpeningAvailable=Enemy.Graveyard.Any(PublicDestructionReplacement),MaxxActive=enemyMaxxActive,FuwalosActive=enemyFuwalosActive,EnemyDrawLocked=bothDrawLocked,EnemyDraws=actualMaxxDraws,
                ZekeBoost=Bot.GetMonsters().Where(c=>c.IsCode(CardId.Zeke)).Select(c=>Math.Max(0,c.Attack-1500)).DefaultIfEmpty(0).Max() };
            n.LingeringSearchLock=DefaultHasLingeringSearchLock()||Bot.GetMonsters().Concat(Bot.GetSpells()).Any(RouteSearchLock)||
                !n.CanSearch&&!routeEnemies.Any(e=>e.SearchLock);
            foreach(var c in Bot.Hand) Change(n.H,c.Id,1);
            foreach(var c in Bot.Graveyard) Change(n.G,c.Id,1);
            foreach(var c in Bot.Banished.Where(c=>c.IsFaceup()))Change(n.R,c.Id,1);
            foreach(var c in Bot.ExtraDeck) Change(n.E,c.Id,1);
            bool antiSpell=RouteAntiSpell(n);
            foreach(var c in Bot.GetSpells())
            {
                Change(n.B,c.Id,1);
                if ((!setThisTurn.Contains(c)||!RouteQuick(c.Id)&&!antiSpell) && !c.IsDisabled() && !infiniteImpermanenceNegatedColumns.Contains(c.Sequence)) Change(n.L,c.Id,1);
            }
            foreach(var c in Bot.GetMonsters())
            {
                int borrowed=routeEnemies.FindIndex(e=>e.Card==c);
                if(borrowed>=0 && borrowedMonsters.Contains(c))
                {
                    n.Bodies.Add(-borrowed-1);n.Removed|=1<<borrowed;
                    if(!revivedEnemyMonsters.Contains(c))n.Temporary|=1<<borrowed;
                    else n.EnemyGraveTaken|=1<<borrowed;
                    RouteRememberZone(n,-borrowed-1,c.Sequence<5);n.ZoneByBody[-borrowed-1]=c.Sequence;
                    if(!c.IsAttack())n.DefenseBodies.Add(-borrowed-1);
                }
                else
                {
                    n.Bodies.Add(c.Id);RouteRememberZone(n,c.Id,c.Sequence<5);
                    if(n.Bodies.Count(x=>x==c.Id)==1)n.ZoneByBody[c.Id]=c.Sequence;else n.ZoneByBody.Remove(c.Id);
                    if(!c.IsFaceup())n.FaceDownBodies.Add(c.Id);
                    if(!c.IsAttack())n.DefenseBodies.Add(c.Id);
                    if(c.IsDisabled())n.DisabledBodies.Add(c.Id);
                    if(FinishIds.Contains(c.Id))
                    {
                        int baseline=c.Id==CardId.Zero?2000:1500;
                        if(c.Id==CardId.Kagari)baseline+=Spells*100;
                        int bonus=Math.Max(0,c.Attack-baseline);if(bonus>0)n.BodyBonus[c.Id]=bonus;
                    }
                }
            }
            foreach(int id in RouteSearches.Concat(new[]{CardId.Rota,CardId.AshBlossom,CardId.GhostBelle,CardId.MaxxC,CardId.DrollLockBird,CardId.Crossout,CardId.Fallen,CardId.Vision,CardId.Droplet,CardId.Crown,CardId.Talent,CardId.PotOfDesires,CardId.Upstart}).Distinct())
                Change(n.D,id,Bot.GetCardCountInDeck(id));
            for(int i=0;i<RouteLinks.Length;i++) if(summonedLinks.Contains(RouteLinks[i])) n.Mask |= 1<<i;
            for(int i=0;i<routeEnemies.Count;i++)if(routeEnemies[i].GraveReviveCandidate)n.Removed|=1<<i;
            for(int i=0;i<routeEnemies.Count;i++)
            { if(RouteLive(n,i)&&routeEnemies[i].Counter)n.Counters|=1<<i; if(RouteLive(n,i)&&routeEnemies[i].MonsterCounter)n.MonsterCounters|=1<<i; }
            for (int i = 0; i < routeEnemies.Count; i++)
                if (backrowWipeUsed.Contains(routeEnemies[i].Card))
                    n.RemovalSpent |= 1 << i;
            // Unknown replacement rules must not be assumed away.
            if(RouteRedirect(n,false)!=GraveRedirect(false)||RouteRedirect(n,true)!=GraveRedirect(true))return null;
            routeInitialState=n.Copy();
            return n;
        }
        private void RouteToGrave(RouteState n,int id,bool monster)
        {
            if(id<0){int bit=1<<(-id-1);bool banished=RouteRedirect(n,true);RecordDeparture(n,-id-1,Departure.Leave|(banished?Departure.Banish:Departure.Grave));n.Temporary&=~bit;n.AnchorMuted&=~bit;if(!banished)n.EnemyGraveTaken&=~bit;RouteForgetBody(n,id);return;} // borrowed material goes to owner's GY
            if(monster)RouteForgetBody(n,id);
            if (id == CardId.Token) return;
            if (RouteRedirect(n,monster)){Change(n.R,id,1);return;}
            Change(n.G,id,1);
            if(id==CardId.Albion)n.AlbionSent=true;
            if (!monster && RouteSpell(id)) n.Spells++;
            if (id == CardId.Raye) n.RayeGY = true;
        }
        private void RoutePaySpell(RouteState n,int id,CardLocation source)
        {
            if(source==CardLocation.Hand) Change(n.H,id,-1);
            else { Change(n.L,id,-1); Change(n.B,id,-1); }
            RouteToGrave(n,id,false);
            n.Steps++;
        }
        private static void RouteMarkProtected(RouteState n,int id)
        {
            n.ProtectedSpent.Add(id);n.SpentProtectedFuel=true;
        }
        private static void RouteLoseUnknownDeckCards(RouteState n,int count)
        {
            // The actual engine will reveal draws to us and provide a fresh
            // snapshot. Until then no particular identity is guaranteed.
            count=Math.Min(Math.Max(0,count),n.DeckRemaining);
            if(count==0)return;
            n.DeckRemaining-=count;n.UnknownDeckMoves+=count;
            foreach(int id in n.D.Keys.ToArray())
                Change(n.D,id,-Math.Min(count,N(n.D,id)));
        }
        private static void RouteDrawUnknown(RouteState n,int count)
        {
            count=Math.Min(Math.Max(0,count),n.DeckRemaining);
            RouteLoseUnknownDeckCards(n,count);
            n.DrawCredit+=count;
        }
        private static void RouteTake(RouteState n,int id,bool grave)
        {
            Change(grave?n.G:n.D,id,-1); Change(n.H,id,1);
            // Only a concrete successful search/recovery restores a spent
            // unique resource. Theoretical searchability is not enough.
            if(n.ProtectedSpent.Remove(id))n.SpentProtectedFuel=n.ProtectedSpent.Count>0;
            if(grave && RouteSpell(id)) n.Spells=Math.Max(0,n.Spells-1);
            if(!grave)n.DeckRemaining=Math.Max(0,n.DeckRemaining-1);
            if(grave && id==CardId.Raye)n.RayeGY=N(n.G,id)>0;
        }
        private void RouteRemove(RouteState n,int i,bool suppress,bool protect)
        {RouteRemoveCore(n,i,suppress,protect,Departure.Any);}
        private void RouteRemoveCore(RouteState n,int i,bool suppress,bool protect,Departure departure)
        {
            if(suppress) n.Muted |= 1<<i; else
            {
                if(RouteLive(n,i))
                {
                    RecordDeparture(n,i,departure);
                    if((departure&Departure.Leave)!=0&&routeEnemies[i].Monster&&routeEnemies[i].Card.Sequence>=5&&
                        N(n.G,CardId.Roze)>0&&!n.RozeGraveUsed)n.PendingRozeGrave=true;
                }
                n.Removed |= 1<<i;
            }
            if(protect) n.Protected |= 1<<i;
            n.Counters &= ~(1<<i); n.MonsterCounters &= ~(1<<i);
            if(routeEnemies[i].SearchLock)
                n.CanSearch=!n.LingeringSearchLock&&!routeEnemies.Where((e,j)=>RouteActive(n,j)).Any(e=>e.SearchLock);
        }
        // Branded Opening (c36637374): GY replacement for effect
        // destruction of a face-up Fusion, once per turn. Not a negate.
        [Flags]
        private enum Departure { None=0, Leave=1, Grave=2, Banish=4, Destroy=8, Any=15 }
        private Departure PublicLeaveEvents(ClientCard c)
        {
            if(c==null||!PublicLuaCard(c)&&!(borrowedMonsters.Contains(c)&&c.IsFaceup()))return Departure.None;
            // A previously public stolen card retains its owner's GY triggers.
            var result=Departure.None;
            // A destination-zone trigger is not filtered by the card's current
            // field range. Use the registered event and operation evidence.
            foreach(var e in Profile(c.Id).Effects)
            {
                if((e.Kind&(LuaKind.Engine|LuaKind.Remove|LuaKind.Recur|LuaKind.Negate))==0)continue;
                if(e.Code.Contains("EVENT_LEAVE_FIELD"))result|=Departure.Leave;
                if(e.Code.Contains("EVENT_TO_GRAVE"))result|=Departure.Grave;
                if(e.Code.Contains("EVENT_REMOVE"))result|=Departure.Banish;
                if(e.Code.Contains("EVENT_DESTROYED"))result|=Departure.Destroy;
            }
            // c45484331.lua searches on summon. "Is banished" describes the
            // Branded Spell/Trap Kitt can retrieve, not a departure of Kitt.
            if (c.IsCode(45484331) && Profile(c.Id).ScriptMatched)
                return result;
            // Public card text is a conservative fallback for helper calls
            // that static Lua extraction could not resolve.
            string t=PublicEffectText(c);
            if(t.Contains("special summon")||t.Contains("destroy all")||t.Contains("add 1"))
            {
                if(t.Contains("leaves the field")||t.Contains("left the field"))result|=Departure.Leave;
                if(t.Contains("sent to the gy")||t.Contains("sent to the graveyard"))result|=Departure.Grave;
                if(t.Contains("is banished"))result|=Departure.Banish;
            }
            return result;
        }
        // A quick self-replacement from Extra is not an omni-negate; it can
        // evade a selected target or introduce an entirely different effect.
        private bool PublicQuickExtraReplacement(ClientCard c)
        {
            if(!Threat(c))return false;
            return Profile(c.Id).Effects.Any(e=>LuaRange(e,c)&&LuaCondition(e,c)!=0&&
                e.Type.Contains("EFFECT_TYPE_QUICK")&&e.Cost.Contains("Duel.Release")&&
                (e.Target.Contains("LOCATION_EXTRA")||e.Operation.Contains("LOCATION_EXTRA"))&&
                e.Operation.Contains("Duel.SpecialSummon"))||c.IsCode(59822133);
        }
        // The engine's c76072561 explicitly checks this registered player effect.
        // Muting/removing its field source in a projected state lifts the rule.
        private bool PublicGroupSummonLock(ClientCard c)
        {return c!=null&&c.IsFaceup()&&!c.IsDisabled()&&c.Location==CardLocation.MonsterZone&&c.IsCode(59822133);}
        private bool GroupSummonBlocked()
        {return Bot.GetMonsters().Concat(Enemy.GetMonsters()).Any(PublicGroupSummonLock);}
        private bool RouteGroupSummonBlocked(RouteState n)
        {return routeEnemies.Where((e,i)=>RouteActive(n,i)).Any(e=>e.GroupSummonLock)||Bot.GetMonsters().Any(PublicGroupSummonLock);}
        private bool PublicQuickFusion(ClientCard c)
        {
            if(c==null||c.Controller!=1||!c.IsFaceup()||c.IsDisabled())return false;
            var p=Profile(c.Id);
            // Arena-reviewed continuous quick Fusion (e.g. Schism). It is
            // not an invented exact Fusion or a guarantee of legal materials.
            // A matching script is required for this semantic annotation.
            bool main=Duel.Phase==DuelPhase.Main1||Duel.Phase==DuelPhase.Main2;
            bool annotated=p.ScriptMatched&&p.Effects.Any(e=>e.Impact.Contains("quick_fusion")&&
                LuaRange(e,c)&&e.Type.Contains("EFFECT_TYPE_QUICK"));
            bool parsed=p.ScriptMatched&&p.Effects.Any(e=>LuaRange(e,c)&&LuaCondition(e,c)!=0&&
                e.Type.Contains("EFFECT_TYPE_QUICK")&&
                (e.Operation.Contains("Fusion.Summon")||e.Operation.Contains("FusionSummon")||
                 e.Target.Contains("Fusion.Summon")||e.Target.Contains("FusionSummon")||
                 e.Operation.Contains("Duel.SpecialSummon")&&e.Operation.Contains("SUMMON_TYPE_FUSION")));
            if(c.Location==CardLocation.SpellZone&&PersistentSpellTrap(c))return main&&(annotated||parsed);
            if(!Threat(c))return false;
            if(annotated||parsed)return main;
            string t=PublicEffectText(c);
            return t.Contains("quick effect")&&t.Contains("fusion summon")&&Main1;
        }
        private void RecordDeparture(RouteState n,int i,Departure departure)
        {
            if(departure==Departure.None)return; // control change is not leaving the field
            if((routeEnemies[i].LeaveEvents&departure)==0)return;
            int bit=1<<i;
            if((n.PendingEnemyTrigger&bit)==0)n.EnemyRecursion++;
            n.PendingEnemyTrigger|=bit;
            // c44146295.lua desop registers desop2 at EVENT_PHASE + PHASE_END.
            // Keep that risk for control plans. It cannot remove an attacker
            // during this Battle Phase. The live Quick Effect remains a threat.
            if (routeEnemies[i].Card.IsCode(44146295))
                n.EndPhaseTriggers |= bit;
        }

        private static bool BeforeBattleTrigger(RouteState n)
        {
            return (n.PendingEnemyTrigger & ~n.EndPhaseTriggers) != 0;
        }
        private bool PublicDestructionReplacement(ClientCard c)
        {
            return c!=null&&c.Controller==1&&c.Location==CardLocation.Grave&&c.IsCode(36637374)&&
                !openingReplacementSpent&&Profile(c.Id).Effects.Any(e=>e.Code.Contains("EFFECT_DESTROY_REPLACE")&&e.Range.Contains("LOCATION_GRAVE"));
        }
        private void RouteDestroy(RouteChoice a,int i)
        {
            if(a.Success.OpeningAvailable&&routeEnemies[i].Fusion)
            {
                var replaced=a.Success.Copy();replaced.OpeningAvailable=false;
                replaced.EnemyRecursion=Math.Max(0,replaced.EnemyRecursion-1);
                a.AddFailure(replaced);
            }
            RouteRemoveCore(a.Success,i,false,false,Departure.Leave|Departure.Destroy|(RouteRedirect(a.Success,routeEnemies[i].Monster)?Departure.Banish:Departure.Grave));
        }
        private bool PublicAlbazFusion(ClientCard c)
        {
            // Exact material-list witnesses from bundled Lua for the
            // public Fusions observed in the supplied games.
            if(c.IsCode(44146295,38811586,87746184,70534340))return true;
            string source;
            if(scriptSources.TryGetValue("c"+c.Id+".lua",out source))
            {
                try{return Regex.IsMatch(ReadScript(source)??"", @"(?:AddFusionProcCodeFun|AddFusionProcCode2|AddFusionProcCodeFunRep|AddMaterialCodeList)\s*\([^\r\n]*\b68468459\b");}
                catch{return false;}
            }
            return false;
        }
        private bool routePublicDroll,routePublicMaxx,routePublicFuwalos,routeUncertainBackrow;
        private bool routeIzuna;
        private bool RouteHandCounterLive(RouteState n,int i)
        {
            return (n.HandCountersSpent&(1<<i))==0&&
                (routeHandCounters[i]!=19096726||!RouteRedirect(n,true)&&routeEnemies.Where((e,j)=>RouteLive(n,j)).Any(e=>e.AlbazFusion));
        }
        private void AddHandCounterFailures(RouteChoice a,RouteState paid,bool monster,bool deck,bool grave)
        {
            // Purge covers drawing and adding from Deck. A mill (Camellia)
            // or a grave-only recovery does not meet that condition.
            bool adds = deck && (!monster || a.Id == CardId.Zero || a.Next == CardId.Zero);
            if (adds && !purgeUsed && !DefaultCheckWhetherCardIdIsNegated(DominusPurge))
            {
                for (int i = 0; i < routeEnemies.Count; i++)
                {
                    if (!routeEnemies[i].Purge || !RouteActive(paid, i))
                        continue;
                    var failure = paid.Copy();
                    RouteRemoveCore(failure, i, false, false, Departure.Leave);
                    a.PurgeRisk = true;
                    a.AddFailure(failure);
                }
            }
            for(int i=0;i<routeHandCounters.Count;i++)
            {
                int id=routeHandCounters[i];if(!RouteHandCounterLive(paid,i))continue;
                if (id == DominusPurge)
                {
                    // The activating spell itself is on the field at CL1.
                    if (!adds || monster && paid.Bodies.Count == 0 && paid.B.Count == 0)
                        continue;
                    a.PurgeRisk = true;
                    var purged = paid.Copy();
                    purged.HandCountersSpent |= 1 << i;
                    purged.EnemyHand = Math.Max(0, purged.EnemyHand - 1);
                    a.AddFailure(purged);
                    continue;
                }
                bool applies=id==19096726?monster:id==CardId.AshBlossom?deck:id==CardId.GhostBelle&&grave;
                if(!applies||DefaultCheckWhetherCardIdIsNegated(id))continue;
                var fail=paid.Copy();fail.HandCountersSpent|=1<<i;fail.EnemyHand=Math.Max(0,fail.EnemyHand-1);
                a.AddFailure(fail);
            }
        }
        private static void RouteSpecialSummon(RouteState n,bool fromDeckOrExtra=false)
        {
            n.SummonEvents++;
            if(fromDeckOrExtra)n.DeckExtraSummonEvents++;
            int draws=n.EnemyDrawLocked?0:(n.MaxxActive?1:0)+(fromDeckOrExtra?n.FuwalosActive:0);
            n.EnemyDraws+=draws;n.EnemyHand+=draws;
        }
        private int RouteOwnLinkedMMZ(RouteState n,int id,int zone)
        {
            var card=id<0?routeEnemies[-id-1].Card.Data:YGOSharp.OCGWrapper.NamedCard.Get(id);
            if(card==null||!card.HasType(CardType.Link))return 0;
            int arrows=card.LinkMarker,mask=0;
            if(zone>=0&&zone<=4)
            {
                if(zone>0&&(arrows&(int)CardLinkMarker.Left)!=0)mask|=1<<(zone-1);
                if(zone<4&&(arrows&(int)CardLinkMarker.Right)!=0)mask|=1<<(zone+1);
            }
            else if(zone==5||zone==6)
            {
                int center=zone==5?1:3;
                if((arrows&(int)CardLinkMarker.BottomLeft)!=0)mask|=1<<(center-1);
                if((arrows&(int)CardLinkMarker.Bottom)!=0)mask|=1<<center;
                if((arrows&(int)CardLinkMarker.BottomRight)!=0)mask|=1<<(center+1);
            }
            return mask;
        }
        private int RouteFreeMainMask(RouteState n)
        {
            int occupied=0;
            foreach(int id in n.Bodies.Where(id=>RouteMainBody(n,id)))
            {
                int zone;
                if(!n.ZoneByBody.TryGetValue(id,out zone)||zone<0||zone>4)return 0;
                occupied|=1<<zone;
            }
            return 31&~occupied;
        }
        private IEnumerable<int> RouteLinkZones(RouteState n,bool emzOnly)
        {
            int blocked=0,ownEmz=0,linked=0;
            foreach(int id in n.Bodies)
            {
                int zone;
                if(!n.ZoneByBody.TryGetValue(id,out zone))
                {
                    // Legacy projected states without exact geometry can only
                    // certify a new EMZ if they have no existing EMZ body.
                    if(!RouteMainBody(n,id))ownEmz|=0x60;
                    continue;
                }
                if(zone>=5)ownEmz|=1<<zone;
                if(!n.FaceDownBodies.Contains(id))linked|=RouteOwnLinkedMMZ(n,id,zone);
            }
            for(int i=0;i<routeEnemies.Count;i++)
            {
                var e=routeEnemies[i];
                if(!RouteLive(n,i)||!e.Monster||e.Card.Controller!=1||e.Card.Sequence<5)continue;
                blocked|=1<<(11-e.Card.Sequence);
                if(e.Card.IsFaceup())linked|=(e.Card.GetLinkedZones()>>16)&31;
            }
            if(ownEmz==0)
                for(int zone=5;zone<=6;zone++)if((blocked&(1<<zone))==0)yield return zone;
            if(!emzOnly)
            {
                int legal=linked&RouteFreeMainMask(n);
                for(int zone=0;zone<5;zone++)if((legal&(1<<zone))!=0)yield return zone;
            }
        }
        private void RoutePlaceMain(RouteState n,int id)
        {
            if(n.Bodies.Count(x=>x==id)>0){n.ZoneByBody.Remove(id);return;}
            int free=RouteFreeMainMask(n);
            for(int i=0;i<5;i++)if((free&(1<<i))!=0){n.ZoneByBody[id]=i;break;}
            RouteRememberZone(n,id,true);
        }
        private void RouteSummon(RouteState n,int id,int zone=-1)
        {
            if(zone<0)zone=RouteLinkZones(n,true).DefaultIfEmpty(-1).First();
            Change(n.E,id,-1);
            n.Mask |= 1<<Array.IndexOf(RouteLinks,id);
            n.Bodies.Add(id);
            if(id==CardId.Shizuku)n.ShizukuSearchAvailable=true;
            if(zone>=0){n.ZoneByBody[id]=zone;RouteRememberZone(n,id,zone<5);}
            RouteRozeSummonWindow(n,id);
            RouteSpecialSummon(n,true);RouteLemnisgateWindow(n);
        }
        // Match the checked-in Lua Link procedures, including attributes and
        // exact two-material requirements. Material groups are choices, not
        // an assumption that every monster must be consumed.
        private int RouteAttribute(int body)
        {
            if(body<0)return routeEnemies[-body-1].Card.Attribute;
            if(body==CardId.Token)return 32; // DARK Sky Striker Ace Token
            var c=YGOSharp.OCGWrapper.NamedCard.Get(body);return c==null?0:c.Attribute;
        }
        private bool RouteEffectMonster(int body)
        {
            if(body<0)return routeEnemies[-body-1].Card.HasType(CardType.Effect);
            var card=YGOSharp.OCGWrapper.NamedCard.Get(body);return body!=CardId.Token&&card!=null&&(card.Type&(int)CardType.Effect)!=0;
        }
        private bool RouteSkyBody(int body)
        {
            return body>0?(RouteLinks.Contains(body)||body==CardId.Raye||body==CardId.Roze||body==CardId.Token):IsAce(routeEnemies[-body-1].Card);
        }
        private bool RootLinkUnavailable(RouteState n,int id)
        {
            var initial=routeInitialState;
            if(initial==null||!IsIdlePrompt)return false;
            // Setting a spell, drawing, or searching does not create an
            // EMZ/material permission. Only use a negative root observation
            // while the relevant material and restrictions are unchanged.
            if(n.Lock!=initial.Lock||n.Removed!=initial.Removed||n.Muted!=initial.Muted||
                n.Mask!=initial.Mask||n.Bodies.Count!=initial.Bodies.Count||
                !n.Bodies.OrderBy(x=>x).SequenceEqual(initial.Bodies.OrderBy(x=>x))||
                !n.FaceDownBodies.SetEquals(initial.FaceDownBodies)||
                !n.DisabledBodies.SetEquals(initial.DisabledBodies)||
                RouteMapKey(n.ZoneByBody)!=RouteMapKey(initial.ZoneByBody)||
                n.MainZoneOverrides.Count!=initial.MainZoneOverrides.Count||
                n.MainZoneOverrides.Any(x=>!initial.MainZoneOverrides.ContainsKey(x.Key)||initial.MainZoneOverrides[x.Key]!=x.Value))return false;
            return !Duel.MainPhase.SpecialSummonableCards.Any(c=>c.Id==id);
        }
        private IEnumerable<int[]> RouteMaterials(RouteState n,int id,bool effectSummon=false)
        {
            if(!RouteReady(n,id)||!effectSummon&&RootLinkUnavailable(n,id))yield break;
            bool two=id==CardId.Zero||id==CardId.Zeke||id==CardId.Camellia||id==CardId.Azalea;
            var eligible=n.Bodies.Where(x=>x!=CardId.Zero&&!n.FaceDownBodies.Contains(x)).ToArray();
            var seen=new HashSet<string>();
            for(int i=0;i<eligible.Length;i++)
            for(int j=two?i+1:i;j<(two?eligible.Length:i+1);j++)
            {
                int[] group=two?new[]{eligible[i],eligible[j]}:new[]{eligible[i]};
                bool valid;
                if(id==CardId.Zero)valid=group.All(RouteSkyBody);
                else if(id==CardId.Zeke)valid=group.Any(RouteSkyBody);
                else if(id==CardId.Camellia)valid=group.All(RouteEffectMonster);
                else if(id==CardId.Azalea)valid=group.All(x=>(RouteAttribute(x)&48)!=0);
                else
                {
                    int attr=RouteAttribute(group[0]);
                    int forbidden=id==CardId.Kagari?4:id==CardId.Hayate?8:id==CardId.Shizuku?2:0;
                    valid=RouteSkyBody(group[0])&&group[0]!=id&&(forbidden==0||attr!=0&&(attr&~forbidden)!=0);
                }
                if(!valid)continue;
                var remaining=n.Copy();
                foreach(int body in group){remaining.Bodies.Remove(body);RouteForgetBody(remaining,body);}
                if(!RouteLinkZones(remaining,false).Any())continue;
                string key=string.Join(",",group.OrderBy(x=>x));if(seen.Add(key))yield return group;
            }
        }
        private bool RouteMaterial(RouteState n,int id){return RouteMaterials(n,id).Any();}
        private List<ClientCard> ResolvePlannedMaterials(int[] ids)
        {
            var available=Bot.GetMonsters().Where(c=>c.IsFaceup()&&!c.IsCode(CardId.Zero)).ToList();
            var result=new List<ClientCard>();
            foreach(int id in ids??new int[0])
            {
                var c=id<0&&-id-1<routeEnemies.Count?routeEnemies[-id-1].Card:available.FirstOrDefault(x=>x.Id==id);
                if(c==null||!available.Remove(c))return null;
                result.Add(c);
            }
            return result;
        }
        private RouteChoice SpellRoute(RouteState n,int id,int target=-1,int cost=0,bool lockMonster=false,RouteCost[] dropletCosts=null)
        {
            var source=N(n.L,id)>0?CardLocation.SpellZone:CardLocation.Hand;
            // A live set copy is not necessarily the copy offered by the core
            // (e.g. a different position restriction). At the actual root,
            // prefer the offered hand copy when the set copy is not offered.
            if(source==CardLocation.SpellZone&&N(n.H,id)>0&&routeInitialState!=null&&
                n.Steps==routeInitialState.Steps&&IsIdlePrompt)
            {
                var offers=Duel.MainPhase.ActivableCards;
                if(!offers.Any(c=>c.Id==id&&c.Location==CardLocation.SpellZone&&
                    !infiniteImpermanenceNegatedColumns.Contains(c.Sequence))&&
                    offers.Any(c=>c.Id==id&&c.Location==CardLocation.Hand))
                    source=CardLocation.Hand;
            }
            var q=n.Copy(); RoutePaySpell(q,id,source);
            int lockTypes=0;
            if(dropletCosts!=null)
            {
                foreach(var paid in dropletCosts)
                {
                    int type=RouteOriginalType(paid.Id);
                    lockTypes|=type;
                    if(paid.Id>0&&!CanSpendRouteCard(q,paid.Id))RouteMarkProtected(q,paid.Id);
                    if(paid.Source==CardLocation.Hand)Change(q.H,paid.Id,-1);
                    else if(paid.Source==CardLocation.SpellZone)
                    {Change(q.B,paid.Id,-1);Change(q.L,paid.Id,-1);}
                    else q.Bodies.Remove(paid.Id);
                    RouteToGrave(q,paid.Id,(type&(int)CardType.Monster)!=0);
                }
                lockMonster=(lockTypes&(int)CardType.Monster)!=0;
            }
            else if(cost!=0) { Change(q.H,cost,-1); RouteToGrave(q,cost,!RouteSpell(cost)); }
            var choice=new RouteChoice { Type=ExecutorType.Activate,Id=id,Source=source,Target=target,Cost=cost,
                LockMonster=lockMonster,DropletCosts=dropletCosts,DropletLockTypes=lockTypes,Success=q,Label="spell "+id };
            if (n.Steps == 0 && routeUncertainBackrow)
                choice.Paid = q.Copy();
            // One publicly observed response is a branch, not an invented
            // probability of hidden hand traps. Pay the actual cost in both.
            int applicableCounters=n.Counters;
            for(int i=0;i<routeEnemies.Count;i++)if(!PublicCounterCondition(n,i))applicableCounters&=~(1<<i);
            if(id!=CardId.HornetDrones && id!=CardId.Linkage)
                for(int enemyIndex=0;enemyIndex<routeEnemies.Count;enemyIndex++)
                    if(routeEnemies[enemyIndex].Card.IsCode(84330567)) applicableCounters &= ~(1<<enemyIndex);
            if(dropletCosts!=null)
            {
                for(int i=0;i<routeEnemies.Count;i++)
                    if(!RouteActive(q,i)||DropletBlocksResponse(choice,routeEnemies[i]))applicableCounters&=~(1<<i);
            }
            else if(lockMonster || id==CardId.Crown)
            {
                for(int i=0;i<routeEnemies.Count;i++)if(!routeEnemies[i].TrapCounter)applicableCounters&=~(1<<i);
            }
            if(applicableCounters!=0)
            {
                // Preserve the most dangerous remaining counter rather than assuming zone order.
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    int bit=1<<i;if((applicableCounters&bit)==0)continue;
                    var fail=q.Copy();fail.Counters&=~bit;
                    if(routeEnemies[i].SharedCounter||routeEnemies[i].BrandedKing||routeEnemies[i].Card.IsCode(84330567))fail.MonsterCounters&=~bit;
                    if(IsPublicSolemn(i))SpendPublicSolemn(fail,i);
                    choice.AddFailure(fail);
                }
            }
            if(!lockMonster)AddHandCounterFailures(choice,q,false,id==CardId.Engage||id==CardId.Rota||id==CardId.Upstart||id==CardId.PotOfDesires||id==CardId.Vision,id==CardId.Lemnisgate);
            // Linkage and Hornet Drones do not include a Main Deck summon, so Ash is not applicable.
            return choice;
        }
        // Summon negation is a different window from negating an activated
        // effect that summons. Only a positively identified, available
        // Judgment is projected here; never infer the identity of a set card.
        private int RouteOriginalType(int id)
        {
            var data=id<0?routeEnemies[-id-1].Card.Data:YGOSharp.OCGWrapper.NamedCard.Get(id);
            if(data==null)return RouteSpell(id)?(int)CardType.Spell:0;
            return data.Type&((int)CardType.Monster|(int)CardType.Spell|(int)CardType.Trap);
        }
        private bool DropletBlocksResponse(RouteChoice a,RouteEnemy e)
        {
            if(a.Id!=CardId.Droplet)return false;
            if(a.DropletCosts==null)return a.Cost!=0&&(RouteSpell(a.Cost)?e.Card.IsSpell():e.Card.IsMonster());
            int type=e.TrapCounter?(int)CardType.Trap:e.Monster?(int)CardType.Monster:RouteOriginalType(e.Card.Id);
            return (a.DropletLockTypes&type)!=0;
        }
        private IEnumerable<RouteCost[]> DropletCostGroups(RouteCost[] pool,int start,int count)
        {
            if(count==0){yield return new RouteCost[0];yield break;}
            for(int i=start;i<=pool.Length-count;i++)
            {
                if(i>start&&pool[i].Id==pool[i-1].Id&&pool[i].Source==pool[i-1].Source)continue;
                foreach(var tail in DropletCostGroups(pool,i+1,count-1))
                    yield return new[]{pool[i]}.Concat(tail).ToArray();
            }
        }
        // Large draw hands can produce tens of thousands of payments before
        // the first battle check. Preserve target subsets and response locks,
        // choosing expendable copies first within each original card type.
        private IEnumerable<RouteCost[]> DropletPayments(RouteState inventory, RouteCost[] legal, int count)
        {
            if (legal.Length <= 8 || count == 1)
            {
                foreach (var costs in DropletCostGroups(legal, 0, count))
                    yield return costs;
                yield break;
            }
            if (searchBudget != null)
                searchBudget.SampledPayments = true;
            var ordered = legal.GroupBy(c => c.Id)
                .SelectMany(group => group.Select((cost, index) => new
                {
                    Cost = cost, Type = RouteOriginalType(cost.Id),
                    Spare = index + 1 < group.Count()
                }))
                .OrderByDescending(c => c.Cost.Source == CardLocation.Hand)
                .ThenByDescending(c => c.Cost.Id == CardId.DrollLockBird)
                .ThenByDescending(c => c.Cost.Id == CardId.Upstart)
                .ThenByDescending(c => c.Spare && c.Cost.Id != CardId.Engage && c.Cost.Id != CardId.Linkage)
                .ThenByDescending(c => c.Spare)
                .ThenByDescending(c => CanSpendRouteCard(inventory, c.Cost.Id))
                .ToList();
            var types = ordered.Select(c => c.Type).Distinct().ToArray();
            foreach (var mask in RouteSubsets(types, 0, count).Where(m => m.Length > 0)
                .OrderByDescending(m => m.Contains((int)CardType.Monster)).ThenByDescending(m => m.Length))
            {
                var payment = mask.Select(type => ordered.First(c => c.Type == type).Cost).ToList();
                payment.AddRange(ordered.Where(c => mask.Contains(c.Type) && !payment.Contains(c.Cost))
                    .Take(count - payment.Count).Select(c => c.Cost));
                if (payment.Count == count)
                    yield return payment.ToArray();
            }
        }

        // A newly set Quick-Play cannot chain this turn. Do not expose
        // Droplet to a public, unused spell/trap wipe, even as Linkage fuel.
        private bool ExposesDroplet(RouteState state, RouteChoice action)
        {
            if (action.Type != ExecutorType.SpellSet || action.Id != CardId.Droplet)
                return false;
            for (int i = 0; i < routeEnemies.Count; i++)
            {
                var enemy = routeEnemies[i];
                if (!enemy.Monster || !enemy.Card.IsFaceup() || !RouteActive(state, i) || RouteTyphonStops(state, i))
                    continue;
                if (enemy.QuickRemoval && enemy.Card.IsCode(HarpieSistersTx) && (state.RemovalSpent & (1 << i)) == 0)
                    return true;
                // Keep a response to Ripper when developing hand/GY monster
                // effects. Do not block the only Linkage fuel or a Main2 set.
                if (Main1 && !ripperNegateUsed && enemy.Card.IsCode(K9Ripper) && enemy.NegateSpell &&
                    enemy.Card.HasXyzMaterial() && state.Droplet && RouteEffectAvailable(state, CardId.Droplet) &&
                    (N(state.H, CardId.Roze) > 0 || state.Bodies.Contains(CardId.Roze) ||
                        N(state.G, CardId.Roze) > 0 || N(state.G, CardId.Raye) > 0) &&
                    !(RouteHas(state, CardId.Linkage) && state.Bodies.Count == 0 && state.B.Count == 0))
                    return true;
            }
            return false;
        }

        private IEnumerable<RouteChoice> RouteDropletEdges(RouteState n)
        {
            if(!n.Droplet||!RouteEffectAvailable(n,CardId.Droplet))yield break;
            var targets=Enumerable.Range(0,routeEnemies.Count).Where(i=>RouteActive(n,i)&&
                routeEnemies[i].Monster&&routeEnemies[i].NegateSpell&&(n.Protected&(1<<i))==0).ToArray();
            if(targets.Length==0)yield break;
            var inventory=SpellRoute(n,CardId.Droplet).Success;
            var pool=new List<RouteCost>();
            foreach(var pair in inventory.H.OrderBy(x=>x.Key))
                for(int j=0;j<pair.Value;j++)pool.Add(new RouteCost{Id=pair.Key,Source=CardLocation.Hand});
            foreach(var pair in inventory.B.OrderBy(x=>x.Key))
                for(int j=0;j<pair.Value;j++)pool.Add(new RouteCost{Id=pair.Key,Source=CardLocation.SpellZone});
            foreach(int body in inventory.Bodies.OrderBy(x=>x))
                pool.Add(new RouteCost{Id=body,Source=CardLocation.MonsterZone});
            var legal=pool.Where(x=>x.Id!=CardId.Token&&RouteOriginalType(x.Id)!=0&&
                !RouteRedirect(n,(RouteOriginalType(x.Id)&(int)CardType.Monster)!=0)).ToArray();
            int maximum = Math.Min(targets.Length, legal.Length);
            for (int step = 0; step < maximum; step++)
            {
                int count = legal.Length > 8 ? maximum - step : step + 1;
                foreach (var costs in DropletPayments(inventory, legal, count))
                    foreach(var set in RouteSubsets(targets,0,count).Where(x=>x.Length==count))
                    {
                        if (SearchExpired())
                            yield break;
                        var a=SpellRoute(n,CardId.Droplet,set[0],costs[0].Id,false,costs);
                        a.DropletTargets=set;a.Success.Droplet=false;
                        foreach(var f in a.Failures())f.Droplet=false;
                        foreach(int i in set){RouteRemove(a.Success,i,true,false);a.Success.HalfAttack|=1<<i;}
                        yield return a;
                    }
            }
        }
        private bool IsPublicSolemn(int i)
        {
            int id;
            return routeEnemies[i].TrapCounter&&
                knownEnemySets.TryGetValue(routeEnemies[i].Card,out id)&&id==41420027;
        }
        private void SpendPublicSolemn(RouteState n,int i)
        {
            n.LP-=n.LP/2;
            RouteRemoveCore(n,i,false,false,Departure.Leave|
                (RouteRedirect(n,false)?Departure.Banish:Departure.Grave));
        }
        private void AddNativeSummonFailures(RouteChoice a,RouteState paid,bool fromExtra)
        {
            if (routeUncertainBackrow && paid.Steps == 1)
            {
                a.Paid = paid.Copy();
                if (fromExtra)
                    Change(a.Paid.E, a.Id, -1);
            }
            for(int i=0;i<routeEnemies.Count;i++)
            {
                if(!RouteActive(paid,i)||(paid.Counters&(1<<i))==0||!IsPublicSolemn(i))continue;
                var fail=paid.Copy();
                SpendPublicSolemn(fail,i);
                if(fromExtra)Change(fail.E,a.Id,-1);
                // The summon never succeeded: no body, HOPT summon mask,
                // summon-trigger search, or Maxx C draw.
                RouteToGrave(fail,a.Id,true);
                a.AddFailure(fail);
            }
        }
        private void AddMonsterFailures(RouteChoice a,RouteState paid,bool deck=false,bool grave=false,bool summons=false)
        {
            if (routeUncertainBackrow && a.Paid == null && paid.Steps <= 1)
                a.Paid = paid.Copy();
            for(int i=0;i<routeEnemies.Count;i++)
            {
                int bit=1<<i;
                if(routeEnemies[i].Card.IsCode(84330567))continue; // only effects that include Special Summoning
                if((paid.MonsterCounters&bit)==0||!RouteActive(paid,i)||!PublicCounterCondition(paid,i))continue;
                var f=paid.Copy();f.MonsterCounters&=~bit;
                if(routeEnemies[i].SharedCounter||routeEnemies[i].BrandedKing)f.Counters&=~bit;
                a.AddFailure(f);
            }
            if(summons)AddSpecialSummonEffectFailures(a,paid);
            AddHandCounterFailures(a,paid,true,deck,grave);
        }
        private void AddSpecialSummonEffectFailures(RouteChoice a,RouteState paid)
        {
            for(int i=0;i<routeEnemies.Count;i++)
            {
                int bit=1<<i;
                if((paid.Counters&bit)==0||!RouteActive(paid,i)||!PublicCounterCondition(paid,i)||
                    !routeEnemies[i].Card.IsCode(84330567))continue;
                var fail=paid.Copy();fail.Counters&=~bit;fail.MonsterCounters&=~bit;
                a.AddFailure(fail);
            }
        }
        private bool RouteTyphonStops(RouteState n,int i)
        {
            // c93039339: forbids activating monster effects with ATK >= 3000;
            // it does not negate a standing continuous effect or Spell/Trap.
            var e=routeEnemies[i];
            return n.TyphonActive&&n.Bodies.Contains(CardId.Typhon)&&!n.DisabledBodies.Contains(CardId.Typhon)&&
                e.Monster&&((n.HalfAttack&(1<<i))==0?e.Attack:e.Attack/2)>=3000;
        }
        private bool PublicCounterCondition(RouteState n,int i)
        {
            if (routeEnemies[i].Monster && routeEnemies[i].Card.IsFaceup() && routeEnemies[i].Card.IsCode(Georgius) &&
                !routeEnemies.Where((e, j) => !e.Monster && e.Card.IsFaceup() && e.Card.EquipTarget != null &&
                    RouteLive(n, j) && routeEnemies.Where((target, k) => target.Card == e.Card.EquipTarget && RouteLive(n, k)).Any()).Any())
                return false;
            return !RouteTyphonStops(n,i)&&(!routeEnemies[i].BrandedKing||routeEnemies.Where((e,j)=>e.AlbazFusion&&RouteLive(n,j)).Any());
        }
        private int CounterReserve(RouteState n)
        {
            int count=0;
            for(int i=0;i<routeEnemies.Count;i++)
                if(((n.Counters|n.MonsterCounters)&(1<<i))!=0&&PublicCounterCondition(n,i))count++;
            for(int i=0;i<routeHandCounters.Count;i++)if(RouteHandCounterLive(n,i))count++;
            return count;
        }
        private static IEnumerable<int[]> RouteRecycleGroups(int[] pool,int start,int count)
        {
            if(count==0){yield return new int[0];yield break;}
            var seen=new HashSet<int>();
            for(int i=start;i<=pool.Length-count;i++)
            {
                if(!seen.Add(pool[i]))continue;
                foreach(var tail in RouteRecycleGroups(pool,i+1,count-1))
                    yield return new[]{pool[i]}.Concat(tail).ToArray();
            }
        }
        private static int RouteBounceLimit(int returnedToDeckOrExtra)
        {return Math.Max(0,returnedToDeckOrExtra)/3;}
        private static void RouteRecycleOwn(RouteState n,int[] recycle)
        {
            foreach(int id in recycle)
            {
                Change(n.G,id,-1);
                bool extra=RouteLinks.Contains(id);
                Change(extra?n.E:n.D,id,1);
                if(!extra)n.DeckRemaining++;
                if(RouteSkySpell(id))n.Spells=Math.Max(0,n.Spells-1);
            }
            n.RecycleSpent+=recycle.Length;
            n.RayeGY=N(n.G,CardId.Raye)>0;
        }
        private static IEnumerable<int[]> RouteSubsets(int[] targets,int start,int remaining)
        {
            yield return new int[0];
            if(remaining<=0)yield break;
            for(int i=start;i<targets.Length;i++)
                foreach(var rest in RouteSubsets(targets,i+1,remaining-1))
                    yield return new[]{targets[i]}.Concat(rest).ToArray();
        }
        // Actions with position/turn-specific engine legality are offered only at
        // the real root. Do not invent future flips, extra-zone placement or sets.
        private IEnumerable<RouteChoice> RootOnlyEdges(RouteState n)
        {
            if(Duel.MainPhase==null)yield break;
            // An alternate Xyz summon is projected only from a native root
            // offer. The deck has no native Level-12 main-deck monster. Do not
            // guess future turn/Extra summon history or unknown overlay owners.
            if(!n.Lock&&!n.TyphonLocked&&N(n.E,CardId.Typhon)>0&&
                Duel.MainPhase.SpecialSummonableCards.Any(c=>c.IsCode(CardId.Typhon))&&
                !Bot.HasInMonstersZone(CardId.Typhon)&&
                Bot.GetMonsters().Count(c=>c.IsFaceup()&&c.Level==12&&!c.IsExtraCard())<2)
            {
                var faceup=Bot.GetMonsters().Where(c=>c.IsFaceup()).ToList();
                int highest=faceup.Select(c=>c.Attack).DefaultIfEmpty(-1).Max();
                foreach(var c in faceup.Where(c=>c.Attack==highest&&!borrowedMonsters.Contains(c)&&
                    !c.IsCode(CardId.Token,CardId.Zero)&&!c.HasType(CardType.Xyz)&&n.Bodies.Count(x=>x==c.Id)==1))
                {
                    var q=n.Copy();q.Bodies.Remove(c.Id);RouteForgetBody(q,c.Id);
                    Change(q.E,CardId.Typhon,-1);q.Bodies.Add(CardId.Typhon);
                    q.TyphonLocked=q.TyphonActive=true;q.TyphonOverlay=1;q.TyphonOwnMaterial=c.Id;
                    q.Normal=q.Split=q.Tag=false;q.Steps++;RouteSpecialSummon(q,true);
                    var a=new RouteChoice{Type=ExecutorType.SpSummon,Id=CardId.Typhon,
                        Materials=new[]{c.Id},Success=q,Label="native offered alternate Typhon"};
                    var paid=n.Copy();paid.Bodies.Remove(c.Id);
                    // On a negated Xyz summon the attached material also goes
                    // to the GY; the successful-summon lock never applies.
                    RouteToGrave(paid,c.Id,true);paid.Steps++;
                    AddNativeSummonFailures(a,paid,true);
                    yield return a;
                }
            }
            if(n.B.Values.Sum()<5)
                foreach(var c in Duel.MainPhase.SpellSetableCards.Where(c=>c.IsSpell()&&RouteSpell(c.Id)&&N(n.H,c.Id)>0)
                    .GroupBy(c=>c.Id).Select(g=>g.First()))
                {
                    int id=c.Id;
                    if(RouteQuick(id)&&id!=CardId.Vision&&id!=CardId.HornetDrones&&N(n.B,id)==0)continue; // existing general edge
                    if(n.B.Count==0&&RouteEffectAvailable(n,CardId.Linkage)&&(n.Bodies.Count==0||SetForAmatsu(n))&&RouteOpen(n)&&
                        (id!=CardId.Linkage||N(n.H,id)>1))continue; // existing fuel edge
                    var q=n.Copy();Change(q.H,id,-1);Change(q.B,id,1);
                    if(!RouteQuick(id)&&!RouteAntiSpell(n))Change(q.L,id,1);q.Steps++;
                    var set = new RouteChoice { Type = ExecutorType.SpellSet, Id = id, Success = q, Label = "set " + id };
                    if (!ExposesDroplet(n, set))
                        yield return set;
                }
            if(n.Normal&&RouteMainSlots(n)>0)
                foreach(var c in Duel.MainPhase.MonsterSetableCards.Where(c=>c.IsCode(CardId.Raye,CardId.Roze)&&N(n.H,c.Id)>0&&!n.Bodies.Contains(c.Id))
                    .GroupBy(c=>c.Id).Select(g=>g.First()))
                {
                    var q=n.Copy();q.Normal=false;Change(q.H,c.Id,-1);RoutePlaceMain(q,c.Id);q.Bodies.Add(c.Id);
                    q.FaceDownBodies.Add(c.Id);q.DefenseBodies.Add(c.Id);q.Steps++;
                    yield return new RouteChoice{Type=ExecutorType.MonsterSet,Id=c.Id,Success=q,Label="set monster "+c.Id};
                }
            foreach(var c in Duel.MainPhase.ReposableCards.Where(c=>!c.HasType(CardType.Link)))
            {
                int id=c.Id;int borrowed=routeEnemies.FindIndex(e=>e.Card==c);
                if(borrowed>=0&&borrowedMonsters.Contains(c))id=-borrowed-1;
                if(n.Bodies.Count(x=>x==id)!=1)continue;
                var q=n.Copy();q.FaceDownBodies.Remove(id);
                if(c.IsAttack())q.DefenseBodies.Add(id);else q.DefenseBodies.Remove(id);
                q.Steps++;
                yield return new RouteChoice{Type=ExecutorType.Repos,Id=c.Id,Success=q,Label="position "+c.Id};
            }
        }
        private void RouteRozeSummonWindow(RouteState n,int id)
        {
            if(id!=CardId.Roze&&RouteSkyBody(id)&&N(n.H,CardId.Roze)>0&&!n.RozeHandUsed)
                n.PendingRozeHand=true;
        }
        private IEnumerable<RouteChoice> RouteTriggerEdges(RouteState n)
        {
            if(n.TyphonLocked)yield break;
            foreach(var link in RouteLemnisgateEdges(n))yield return link;
            if(RouteMainSlots(n)==0)yield break;
            foreach(int mode in new[]{1,2,3})
            {
                int id=mode==1?CardId.Raye:CardId.Roze;
                bool grave=mode!=2;
                if(mode==1&&(!n.PendingRayeRevive||n.RayeReviveUsed)||
                    mode==2&&(!n.PendingRozeHand||n.RozeHandUsed)||
                    mode==3&&(!n.PendingRozeGrave||n.RozeGraveUsed))continue;
                if(N(grave?n.G:n.H,id)==0||grave&&RouteGraveLocked(n)||DefaultCheckWhetherCardIdIsNegated(id))continue;
                var paid=n.Copy();
                // Consuming one optional trigger must not erase the other
                // pending trigger offers from the same event.
                if(mode==1){paid.RayeReviveUsed=true;paid.PendingRayeRevive=false;}
                if(mode==2){paid.RozeHandUsed=true;paid.PendingRozeHand=false;}
                if(mode==3){paid.RozeGraveUsed=true;paid.PendingRozeGrave=false;}
                paid.Steps++;
                var q=paid.Copy();Change(grave?q.G:q.H,id,-1);RoutePlaceMain(q,id);q.Bodies.Add(id);
                if(id==CardId.Raye){q.RayeGY=N(q.G,id)>0;RouteRozeSummonWindow(q,id);}
                RouteSpecialSummon(q);RouteLemnisgateWindow(q);
                var targets=new[]{-1}.Concat(mode==3?Enumerable.Range(0,routeEnemies.Count)
                    .Where(i=>RouteActive(q,i)&&routeEnemies[i].Monster&&routeEnemies[i].NegateSpell):Enumerable.Empty<int>());
                foreach(int target in targets)
                {
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=id,Source=grave?CardLocation.Grave:CardLocation.Hand,
                        Target=target,Mode=mode,Success=q.Copy(),Label="conditional pilot trigger "+mode};
                    if(target>=0)RouteRemove(a.Success,target,true,false);
                    AddMonsterFailures(a,paid,grave:grave,summons:true);
                    yield return a;
                }
            }
        }
        // The native Link command and the Lemnisgate grave effect share the
        // same materials, zone, summon and on-summon transitions.
        private IEnumerable<RouteChoice> RouteLinkEdges(RouteState n,bool effectSummon=false)
        {
            foreach(int id in RouteLinks)
            foreach(var materials in RouteMaterials(n,id,effectSummon))
            {
                var q=n.Copy();
                foreach(int body in materials){q.Bodies.Remove(body);RouteToGrave(q,body,true);}
                q.Steps++;var paid=q.Copy();
                foreach(int zone in RouteLinkZones(paid,false))
                {
                q=paid.Copy();RouteSummon(q,id,zone);
                var a=new RouteChoice{Type=ExecutorType.SpSummon,Id=id,Materials=materials,Zone=zone,Success=q,Label="link "+id};
                AddNativeSummonFailures(a,paid,true);
                if(id==CardId.Zeke || id==CardId.Azalea)
                {
                    for(int i=0;i<routeEnemies.Count;i++)
                    {
                        var e=routeEnemies[i];
                        if(!RouteLive(q,i) || (q.Protected&(1<<i))!=0 ||
                            !(id==CardId.Zeke?e.BanishMonster && e.Monster:e.DestroyMonster)) continue;
                        var b=new RouteChoice{Type=a.Type,Id=id,Materials=materials,Zone=a.Zone,Success=q.Copy(),Target=i,Label=a.Label,Paid=a.Paid};
                        foreach(var f in a.Failures())b.AddFailure(f);
                        AddMonsterFailures(b,q);
                        if(id==CardId.Azalea)RouteDestroy(b,i);else RouteRemoveCore(b.Success,i,false,false,Departure.Leave|Departure.Banish);
                        if(id==CardId.Zeke)b.Success.Temporary|=1<<i; // returns at opposing End Phase
                        if(id==CardId.Azalea && q.Spells<=3) {b.Success.Bodies.Remove(id);RouteToGrave(b.Success,id,true);}
                        yield return b;
                    }
                }
                // Zeke may still convert borrowed material if no opposing target remains.
                foreach(var branch in RouteAfterSummon(a,id)) yield return branch; // include declining an optional trigger
                }
            }
        }
        private static void RouteLemnisgateWindow(RouteState n)
        {
            if(!n.LemnisgateGraveUsed&&N(n.G,CardId.Lemnisgate)>0)n.PendingLemnisgateLink=true;
        }
        private IEnumerable<RouteChoice> RouteLemnisgateEdges(RouteState n)
        {
            if(n.TyphonLocked||!n.PendingLemnisgateLink||n.LemnisgateGraveUsed||RouteGraveLocked(n)||
                N(n.G,CardId.Lemnisgate)==0||DefaultCheckWhetherCardIdIsNegated(CardId.Lemnisgate))yield break;
            // Banish the spell as cost, BEFORE choosing and consuming materials.
            var paid=n.Copy();
            paid.PendingLemnisgateLink=false;paid.LemnisgateGraveUsed=true;
            Change(paid.G,CardId.Lemnisgate,-1);Change(paid.R,CardId.Lemnisgate,1);
            paid.Spells=Math.Max(0,paid.Spells-1);
            foreach(var link in RouteLinkEdges(paid,true))
            {
                var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Lemnisgate,Source=CardLocation.Grave,
                    Next=link.Id,Materials=link.Materials,Zone=link.Zone,Target=link.Target,
                    Search=link.Search,FromGrave=link.FromGrave,Success=link.Success,Label="Lemnisgate GY link "+link.Id};
                foreach(var failure in link.Failures())a.AddFailure(failure);
                // A generic effect-negating counter can stop the grave spell.
                // In that case its banish cost is paid but materials stay.
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    var e=routeEnemies[i];int bit=1<<i;
                    if(!e.SharedCounter||!RouteActive(paid,i)||(paid.Counters&bit)==0||!PublicCounterCondition(paid,i))continue;
                    var stop=paid.Copy();stop.Steps++;stop.Counters&=~bit;stop.MonsterCounters&=~bit;
                    a.AddFailure(stop);
                }
                yield return a;
            }
        }
        private static bool IsClosingSet(RouteChoice move)
        {
            return move != null && (move.Type == ExecutorType.SpellSet || move.Type == ExecutorType.MonsterSet);
        }

        // Canonical order for commuting actions. Only a payment that needs
        // the newly set card can reopen development after setting a card.
        private static bool FollowsSet(PlanNode parent, RouteChoice next)
        {
            if (!IsClosingSet(parent.Move) || IsClosingSet(next))
                return true;
            if (parent.Move.Type != ExecutorType.SpellSet || parent.Parent != null && IsClosingSet(parent.Parent.Move))
                return false;
            int id = parent.Move.Id;
            return next.Fuel == id || next.DropletCosts != null &&
                next.DropletCosts.Any(c => c.Source == CardLocation.SpellZone && c.Id == id);
        }

        private bool DefenseOnly(PlanNode node)
        {
            return IsClosingSet(node.FirstMove) &&
                !HasObjective(node.Goal, RouteObjective.Win | RouteObjective.ContestedWin) &&
                PlanPath(node).All(step => IsClosingSet(step.Move));
        }

        private bool SetForAmatsu(RouteState n)
        {
            return Main1 && Duel.Turn > 1 && !amatsuBattleSpent && n.B.Count == 0 &&
                n.Bodies.Count == 1 && n.Bodies[0] == CardId.Amatsu && RouteOpen(n) &&
                RouteEffectAvailable(n, CardId.Linkage) && Enemy.GetMonsterCount() > 0;
        }

        private IEnumerable<RouteChoice> RouteEdges(RouteState n)
        {
            if (SearchExpired())
                yield break;
            foreach(var a in RouteTriggerEdges(n)){AddPublicTimingOutcomes(n,a);yield return a;}
            // Optional triggers belong to the preceding event, not a later
            // unrelated action. Declining them expires the old window.
            var quiet=n;
            if(n.PendingRayeRevive||n.PendingRozeHand||n.PendingRozeGrave||n.PendingLemnisgateLink)
            {
                quiet=n.Copy();quiet.PendingRayeRevive=quiet.PendingRozeHand=quiet.PendingRozeGrave=quiet.PendingLemnisgateLink=false;
            }
            bool earlyDroplet = quiet.Droplet && N(quiet.H, CardId.Droplet) + N(quiet.B, CardId.Droplet) > 0 &&
                quiet.H.Values.Sum() > 8;
            var edges = RouteEdgesCore(quiet, earlyDroplet);
            if (earlyDroplet)
                edges = RouteInterleave(RouteDropletEdges(quiet), edges);
            foreach (var a in edges)
            {
                if (SearchExpired())
                    yield break;
                if (ExposesDroplet(quiet, a))
                    continue;
                AddPublicTimingOutcomes(quiet, a);
                yield return a;
            }
        }
        private IEnumerable<RouteChoice> RouteEdgesCore(RouteState n, bool earlyDroplet)
        {
            bool open=RouteOpen(n);
            // c78397661.lua: the GY effect returns Ecclesia and a Level-8
            // Fusion (Albion in this deck) plus a targeted field card to deck.
            // All three must resolve; none is an activation cost.
            if(!n.EcclesiaUsed&&!RouteGraveLocked(n)&&N(n.G,CardId.Ecclesia)>0&&N(n.G,CardId.Albion)+N(n.R,CardId.Albion)>0&&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Ecclesia))
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    var enemy=routeEnemies[i].Card;
                    if(!RouteLive(n,i)||!CompatibleRemoval(enemy,RemovalMethod.Bounce,true,true))continue;
                    var paid=n.Copy();paid.EcclesiaUsed=true;paid.Steps++;
                    var q=paid.Copy();
                    Change(q.G,CardId.Ecclesia,-1);Change(N(q.G,CardId.Albion)>0?q.G:q.R,CardId.Albion,-1);
                    q.AlbionSent=false;
                    Change(q.E,CardId.Ecclesia,1);Change(q.E,CardId.Albion,1);
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Ecclesia,Source=CardLocation.Grave,
                        Target=i,Success=q,Label="Ecclesia recycle and bounce"};
                    RouteRemoveCore(q,i,false,false,Departure.Leave);AddMonsterFailures(a,paid,grave:true);yield return a;
                }
            if(n.Bodies.Contains(CardId.Typhon)&&!n.DisabledBodies.Contains(CardId.Typhon)&&
                !n.TyphonUsed&&n.TyphonOverlay>0&&!DefaultCheckWhetherCardIdIsNegated(CardId.Typhon))
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    if(!RouteLive(n,i)||!routeEnemies[i].Monster||
                        !CompatibleRemoval(routeEnemies[i].Card,RemovalMethod.Bounce,true,false))continue;
                    var paid=n.Copy();paid.TyphonUsed=true;paid.TyphonOverlay--;paid.Steps++;
                    if(paid.TyphonOwnMaterial>0){RouteToGrave(paid,paid.TyphonOwnMaterial,true);paid.TyphonOwnMaterial=0;}
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Typhon,Source=CardLocation.MonsterZone,
                        Target=i,Success=paid.Copy(),Label="Typhon bounce"};
                    RouteRemoveCore(a.Success,i,false,false,Departure.Leave);
                    AddMonsterFailures(a,paid);yield return a;
                }
            if(n.CanDraw && n.Desires && n.DeckRemaining>=12 && RouteEffectAvailable(n,CardId.PotOfDesires)&&
                !HasIndependentStarter(n)&&CountRecovery(n,true)==0)
            {
                var a=SpellRoute(n,CardId.PotOfDesires);
                foreach(var q in new[]{a.Success}.Concat(a.Failures()))
                {q.Desires=false;RouteLoseUnknownDeckCards(q,10);}
                RouteDrawUnknown(a.Success,2);yield return a;
            }
            if(n.EnemyMainEffect && !n.TalentUsed && RouteEffectAvailable(n,CardId.Talent))
            {
                if(n.CanDraw&&n.DeckRemaining>=2)
                {
                    var a=SpellRoute(n,CardId.Talent);a.Mode=1;
                    AddHandCounterFailures(a,a.Success,false,true,false);
                    RouteDrawUnknown(a.Success,2);
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.TalentUsed=true;yield return a;
                }
                for(int i=0;i<routeEnemies.Count;i++)
                    if(RouteMainSlots(n)>0&&RouteLive(n,i)&&routeEnemies[i].Monster&&routeEnemies[i].Control&&(n.Protected&(1<<i))==0)
                    {
                        var a=SpellRoute(n,CardId.Talent,i);a.Mode=2;a.TakeControl=true;
                        foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.TalentUsed=true;
                        RouteRemoveCore(a.Success,i,false,false,Departure.None);a.Success.Temporary|=1<<i;RoutePlaceMain(a.Success,-i-1);a.Success.Bodies.Add(-i-1);
                        if(!routeEnemies[i].Card.IsAttack())a.Success.DefenseBodies.Add(-i-1);
                        if(!routeEnemies[i].Card.IsFaceup())a.Success.FaceDownBodies.Add(-i-1);
                        if((n.Muted&(1<<i))!=0||routeEnemies[i].Card.IsDisabled())a.Success.DisabledBodies.Add(-i-1);
                        yield return a;
                    }
                if(n.EnemyHand>0)
                {
                    var a=SpellRoute(n,CardId.Talent);a.Mode=3;a.Success.EnemyHand--;
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.TalentUsed=true;yield return a;
                }
            }
            if(n.Bodies.Contains(CardId.Camellia)&&!n.DisabledBodies.Contains(CardId.Camellia)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Camellia)&&!n.CamelliaMillUsed&&n.Spells<4)
                foreach(int id in RouteSearches.Where(id=>N(n.D,id)>0))
                {
                    var q=n.Copy();q.CamelliaMillUsed=true;Change(q.D,id,-1);
                    q.DeckRemaining=Math.Max(0,q.DeckRemaining-1);
                    RouteToGrave(q,id,!RouteSpell(id));q.Steps++;
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Camellia,Source=CardLocation.MonsterZone,Search=id,Success=q,Label="Camellia mill "+id};
                    var paid=n.Copy();paid.CamelliaMillUsed=true;paid.Steps++;AddMonsterFailures(a,paid,deck:true);yield return a;
                }
            if(!n.TyphonLocked&&!RouteGraveLocked(n)&&n.Fallen&&RouteEffectAvailable(n,CardId.Fallen)&&RouteMainSlots(n)>0&&routeFallenEnablers!=null&&
                routeFallenEnablers.Any(id=>N(n.G,id)>0||n.Bodies.Contains(id)&&!n.FaceDownBodies.Contains(id)))
                foreach(int id in new[]{CardId.Raye,CardId.Roze,CardId.AshBlossom,CardId.GhostBelle,CardId.MaxxC,CardId.DrollLockBird}.Where(id=>N(n.G,id)>0))
                {
                    var a=SpellRoute(n,CardId.Fallen);a.Mode=2;a.Search=id;
                    AddSpecialSummonEffectFailures(a,a.Success);
                    AddHandCounterFailures(a,a.Success,false,false,true);
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.Fallen=false;
                    Change(a.Success.G,id,-1);RoutePlaceMain(a.Success,id);a.Success.Bodies.Add(id);a.Success.RayeGY=N(a.Success.G,CardId.Raye)>0;
                    RouteRozeSummonWindow(a.Success,id);RouteSpecialSummon(a.Success);if(RouteSkyBody(id))RouteLemnisgateWindow(a.Success);yield return a;
                }
            if(!n.TyphonLocked&&!RouteGraveLocked(n)&&n.Fallen&&RouteEffectAvailable(n,CardId.Fallen)&&RouteMainSlots(n)>0&&
                routeFallenEnablers!=null&&routeFallenEnablers.Any(id=>N(n.G,id)>0||n.Bodies.Contains(id)&&!n.FaceDownBodies.Contains(id)))
            {
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    if(!routeEnemies[i].GraveReviveCandidate||(n.EnemyGraveTaken&(1<<i))!=0)continue;
                    var a=SpellRoute(n,CardId.Fallen,i);a.Mode=2;
                    AddSpecialSummonEffectFailures(a,a.Success);
                    AddHandCounterFailures(a,a.Success,false,false,true);
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.Fallen=false;
                    a.Success.EnemyGraveTaken|=1<<i;
                    RoutePlaceMain(a.Success,-i-1);a.Success.Bodies.Add(-i-1);
                    RouteSpecialSummon(a.Success);
                    RouteRozeSummonWindow(a.Success,-i-1);
                    if(RouteSkyBody(-i-1))RouteLemnisgateWindow(a.Success);
                    yield return a;
                }
            }
            if(Main1 && Duel.Turn>1 && n.Bodies.Contains(CardId.Zeke) && !n.DisabledBodies.Contains(CardId.Zeke)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Zeke) && !n.ZekeUsed)
            {
                foreach(int fuel in n.B.Keys.Concat(n.Bodies.Where(id=>id!=CardId.Zeke && id>0)).Distinct())
                {
                    var q=n.Copy();q.ZekeUsed=true;q.ZekeBoost+=1000;q.Steps++;
                    if(N(q.B,fuel)>0)
                    {
                        if(!CanSpendRouteCard(n,fuel))RouteMarkProtected(q,fuel);
                        Change(q.B,fuel,-1);Change(q.L,fuel,-1);RouteToGrave(q,fuel,false);
                    }
                    else
                    {
                        if((fuel==CardId.Raye||fuel==CardId.Roze)&&!CanSpendRouteCard(n,fuel))RouteMarkProtected(q,fuel);
                        q.Bodies.Remove(fuel);RouteToGrave(q,fuel,true);
                    }
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zeke,Fuel=fuel,Success=q,Label="Zeke boost/send "+fuel};
                    var paid=n.Copy();paid.ZekeUsed=true;paid.Steps++;AddMonsterFailures(a,paid);yield return a;
                }
            }
            // With no body, or after Amatsu clears itself, Linkage needs
            // another card on the field. Prefer Upstart over live disruption.
            bool amatsuFuel = SetForAmatsu(n);
            bool offerFuel = amatsuFuel || open && n.Bodies.Count == 0 && n.B.Count == 0 && RouteEffectAvailable(n, CardId.Linkage);
            if (n.B.Values.Sum() < 5)
            {
                foreach (int id in n.H.Keys.OrderByDescending(x => amatsuFuel && x == CardId.Upstart))
                {
                    bool fuel = offerFuel && RouteSpell(id) && (id != CardId.Linkage || N(n.H, id) > 1);
                    bool defend = RouteQuick(id) && id != CardId.Vision && id != CardId.HornetDrones && N(n.B, id) == 0;
                    if (!fuel && !defend)
                        continue;
                    var q = n.Copy();
                    Change(q.H, id, -1);
                    Change(q.B, id, 1);
                    if (!RouteQuick(id) && !RouteAntiSpell(n))
                        Change(q.L, id, 1);
                    q.Steps++;
                    yield return new RouteChoice { Type = ExecutorType.SpellSet, Id = id, Success = q,
                        Label = (fuel ? "fuel " : "set interaction ") + id };
                }
            }
            if(n.Normal && RouteMainSlots(n)>0)
            {
                foreach(int id in new[]{CardId.Raye,CardId.Roze}) if(N(n.H,id)>0)
                {
                    var paid=n.Copy();paid.Normal=false;Change(paid.H,id,-1);paid.Steps++;
                    var q=paid.Copy();RoutePlaceMain(q,id);q.Bodies.Add(id);RouteRozeSummonWindow(q,id);
                    var a=new RouteChoice{Type=ExecutorType.Summon,Id=id,Success=q,Label="normal "+id};
                    AddNativeSummonFailures(a,paid,false);yield return a;
                }
            }
            if(n.CanSearch && open && RouteEffectAvailable(n,CardId.Engage))
                foreach(int id in RouteSearches.Where(x=>x!=CardId.Engage && N(n.D,x)>0))
                {
                    var a=SpellRoute(n,CardId.Engage); a.Search=id;
                    RouteTake(a.Success,id,false);
                    if(n.CanDraw && n.Spells>=3 && a.Success.DeckRemaining>0)RouteDrawUnknown(a.Success,1);
                    yield return a;
                }
            if(n.CanSearch && RouteEffectAvailable(n,CardId.Rota))
                foreach(int id in new[]{CardId.Raye,CardId.Roze}.Where(x=>N(n.D,x)>0))
                {
                    var a=SpellRoute(n,CardId.Rota); a.Search=id; RouteTake(a.Success,id,false); yield return a;
                }
            if(!n.TyphonLocked&&open && RouteMainSlots(n)>0 && RouteEffectAvailable(n,CardId.HornetDrones))
            {
                var a=SpellRoute(n,CardId.HornetDrones); RoutePlaceMain(a.Success,CardId.Token);a.Success.Bodies.Add(CardId.Token);a.Success.DefenseBodies.Add(CardId.Token);
                if(n.Spells>=3)a.Success.BodyBonus[CardId.Token]=1500; // count before Drones itself reaches GY
                RouteRozeSummonWindow(a.Success,CardId.Token);RouteSpecialSummon(a.Success);RouteLemnisgateWindow(a.Success); yield return a;
            }
            if(n.CanDraw && n.DeckRemaining>0 && RouteEffectAvailable(n,CardId.Upstart))
            {
                var a=SpellRoute(n,CardId.Upstart); a.Success.LP+=1000; RouteDrawUnknown(a.Success,1); yield return a;
            }
            if(n.CanDraw && n.DeckRemaining>=2 && n.Vision && RouteEffectAvailable(n,CardId.Vision))
            {
                foreach(int cost in n.H.Keys.Where(x=>RouteQuick(x) && (x!=CardId.Vision||N(n.H,x)>1||N(n.L,x)>0)))
                {
                    var a=SpellRoute(n,CardId.Vision);
                    if(N(a.Success.H,cost)==0)continue;
                    a.Cost=cost;a.Success.Vision=false;
                    foreach(var f in a.Failures())f.Vision=false;
                    // Draw first, then discard on successful resolution; no
                    // prepayment or invented identity for the two draws.
                    // With no known eligible discard the whole hand is at risk:
                    // do not certify an optimistic route from that activation.
                    RouteDrawUnknown(a.Success,2);
                    if(!CanSpendRouteCard(n,cost))RouteMarkProtected(a.Success,cost);
                    Change(a.Success.H,cost,-1); RouteToGrave(a.Success,cost,false);
                    yield return a;
                }
            }
            if(open && RouteEffectAvailable(n,CardId.Linkage) && n.Bodies.Count<=1)
            {
                bool body=n.Bodies.Count==1;
                var fuels=(body?n.Bodies:Enumerable.Empty<int>()).Concat(n.B.Keys.Where(x=>x!=CardId.Linkage || N(n.B,x)>(N(n.L,x)>0?1:0))).Distinct().ToArray();
                foreach(int fuel in fuels.Where(id=>id!=0 && !RouteRedirect(n,n.Bodies.Contains(id))))
                    foreach(int id in RouteLinks.Where(x=>x!=CardId.Azalea && x!=CardId.Zeke && x!=CardId.Camellia && RouteReady(n,x)))
                    {
                        var a=SpellRoute(n,CardId.Linkage); a.Fuel=fuel; a.Next=id;
                        // Linkage sends as effect, not cost: failure keeps fuel.
                        bool bodyFuel=n.Bodies.Contains(fuel);
                        if(bodyFuel) {a.Success.Bodies.Remove(fuel);RouteForgetBody(a.Success,fuel);}
                        else {Change(a.Success.B,fuel,-1); if(N(a.Success.L,fuel)>0)Change(a.Success.L,fuel,-1);}
                        if(!bodyFuel&&!CanSpendRouteCard(n,fuel)&&(HasIndependentStarter(n)||fuel==CardId.PotOfDesires&&n.H.Keys.Concat(n.B.Keys).Any(x=>x!=fuel&&x!=CardId.Linkage&&RouteSpell(x))))RouteMarkProtected(a.Success,fuel);
                         RouteToGrave(a.Success,fuel,bodyFuel); a.Success.Lock=true;
                        int zone=RouteLinkZones(a.Success,true).DefaultIfEmpty(-1).First();if(zone<0)continue;
                        a.Zone=zone;RouteSummon(a.Success,id,zone);
                        int attributes=0;
                        foreach(int ace in a.Success.G.Keys.Concat(a.Success.Bodies.Where(x=>!a.Success.FaceDownBodies.Contains(x))).Where(RouteSkyBody))
                            attributes|=RouteAttribute(ace);
                        if((attributes&48)==48)a.Success.BodyBonus[id]=1000;
                        foreach(var branch in RouteAfterSummon(a,id)) yield return branch;
                    }
            }
            // Model Raye's tribute as a cost and Zero's shared search/split
            // allowance as one resource. A split only removes a card if that
            // destruction would actually be compatible.
            if(n.Tag && n.Bodies.Contains(CardId.Raye) && !n.FaceDownBodies.Contains(CardId.Raye) && !n.DisabledBodies.Contains(CardId.Raye)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Raye))
                foreach(int id in RouteLinks.Where(x=>x!=CardId.Azalea && x!=CardId.Zeke && x!=CardId.Camellia && RouteReady(n,x)))
                {
                    var q=n.Copy();q.Tag=false;q.Bodies.Remove(CardId.Raye);
                    RouteToGrave(q,CardId.Raye,true);int zone=RouteLinkZones(q,true).DefaultIfEmpty(-1).First();if(zone<0)continue;
                    RouteSummon(q,id,zone);q.Steps++;
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Raye,Next=id,Zone=zone,Success=q,Label="tag "+id};
                    var paid=n.Copy();paid.Tag=false;paid.Bodies.Remove(CardId.Raye);RouteToGrave(paid,CardId.Raye,true);paid.Steps++;
                    AddMonsterFailures(a,paid,summons:true);
                    foreach(var branch in RouteAfterSummon(a,id))yield return branch;
                }
            if(n.Split && !RouteGroupSummonBlocked(n) && n.Bodies.Contains(CardId.Zero) && !n.FaceDownBodies.Contains(CardId.Zero)&&!n.DisabledBodies.Contains(CardId.Zero)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Zero) &&
                RouteZeroHasRoom(n) &&
                N(n.D,CardId.Raye)+N(n.G,CardId.Raye)>0 && N(n.D,CardId.Roze)+N(n.G,CardId.Roze)>0)
            {
                var paid=n.Copy();paid.Split=false;paid.Bodies.Remove(CardId.Zero);RouteToGrave(paid,CardId.Zero,true);paid.Steps++;
                // Preserve grave-first enumeration for existing guide witnesses,
                // but evaluate all four distinct legal Deck/GY source pairs.
                foreach(int sources in new[]{3,1,2,0})
                {
                    if(sources!=0&&RouteGraveLocked(paid))continue;
                    if(N((sources&1)!=0?paid.G:paid.D,CardId.Raye)==0||
                        N((sources&2)!=0?paid.G:paid.D,CardId.Roze)==0)continue;
                    var q=paid.Copy();
                    foreach(int id in new[]{CardId.Raye,CardId.Roze})
                    {
                        bool fromGrave=(sources&(id==CardId.Raye?1:2))!=0;
                        Change(fromGrave?q.G:q.D,id,-1);
                        if(!fromGrave)q.DeckRemaining=Math.Max(0,q.DeckRemaining-1);
                        RoutePlaceMain(q,id);q.Bodies.Add(id);if(id==CardId.Raye)q.RayeGY=N(q.G,id)>0;
                    }
                    RouteRozeSummonWindow(q,CardId.Raye);RouteSpecialSummon(q,sources!=3);RouteLemnisgateWindow(q);
                    var noDestroy=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,Success=q.Copy(),Label="split without destruction"};
                    AddMonsterFailures(noDestroy,paid,deck:true,grave:true,summons:true);yield return noDestroy;
                    for(int i=0;i<routeEnemies.Count;i++)
                        if(RouteLive(q,i)&&(q.Protected&(1<<i))==0&&routeEnemies[i].DestroyNonTarget)
                        {
                            var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,Target=i,Success=q.Copy(),Label="split"};
                            RouteDestroy(a,i);AddMonsterFailures(a,paid,deck:true,grave:true,summons:true);yield return a;
                        }
                    foreach(int sacrifice in q.Bodies.Where(id=>id>0).Distinct().Concat(q.B.Keys).Distinct())
                    {
                        var result=q.Copy();
                        if(result.Bodies.Contains(sacrifice)){result.Bodies.Remove(sacrifice);RouteToGrave(result,sacrifice,true);}
                        else{Change(result.B,sacrifice,-1);Change(result.L,sacrifice,-1);RouteToGrave(result,sacrifice,false);}
                        var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,SelfDestroy=sacrifice,Success=result,Label="split destroy own "+sacrifice};
                        AddMonsterFailures(a,paid,deck:true,grave:true,summons:true);yield return a;
                    }
                }
            }
            foreach(var link in RouteLinkEdges(n))yield return link;
            for(int i=0;i<routeEnemies.Count;i++)
            {
                var e=routeEnemies[i]; if(!RouteLive(n,i) || (n.Protected&(1<<i))!=0) continue;
                if(n.Fallen && RouteEffectAvailable(n,CardId.Fallen) && e.Card.IsFaceup() && e.DestroySpell && !RouteRedirect(n,true) &&
                    (e.Monster||MustAddressThreat(e.Card)||e.Counter||e.SearchLock||e.RedirectAll||e.RedirectMonster) &&
                    (N(n.E,CardId.Albion)>0 || N(n.E,CardId.Ecclesia)>0))
                {
                    foreach(int extra in new[]{CardId.Albion,CardId.Ecclesia}.Where(id=>N(n.E,id)>0))
                    {
                        var a=SpellRoute(n,CardId.Fallen,i);a.Cost=extra;
                        foreach (var q in new[] { a.Success, a.Paid }.Where(state => state != null).Concat(a.Failures()))
                        {
                            q.Fallen = false;
                            Change(q.E, extra, -1);
                            RouteToGrave(q, extra, true);
                        }
                        RouteDestroy(a,i);yield return a;
                    }
                }
                if(RouteActive(n,i) && e.NegateSpell && n.Crown && RouteEffectAvailable(n,CardId.Crown) && ((n.Counters|n.MonsterCounters)&(1<<i))!=0)
                {
                    var a=SpellRoute(n,CardId.Crown,i);foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.Crown=false;RouteRemove(a.Success,i,true,true);yield return a;
                }
                if(e.Anchor && RouteActive(n,i) && open && RouteEffectAvailable(n,CardId.WidowAnchor))
                {
                    if(RouteActive(n,i)){var a=SpellRoute(n,CardId.WidowAnchor,i);RouteRemove(a.Success,i,true,false);yield return a;}
                    if(n.Spells>=3 && e.Control && e.Monster && RouteMainSlots(n)>0)
                    {
                        var steal=SpellRoute(n,CardId.WidowAnchor,i);steal.TakeControl=true;
                        RouteRemoveCore(steal.Success,i,false,false,Departure.None);steal.Success.Temporary|=1<<i;
                        RoutePlaceMain(steal.Success,-i-1);steal.Success.Bodies.Add(-i-1);steal.Success.AnchorMuted|=1<<i;steal.Success.DisabledBodies.Add(-i-1);
                        if(!e.Card.IsAttack())steal.Success.DefenseBodies.Add(-i-1);
                        yield return steal;
                    }
                }
            }
            var recycle = RouteLemnisgateRecycleEdges(n);
            if (!earlyDroplet)
                recycle = RouteInterleave(recycle, RouteDropletEdges(n));
            foreach (var a in recycle)
                yield return a;
        }
        private IEnumerable<RouteChoice> RouteLemnisgateRecycleEdges(RouteState n)
        {
            if(!n.LemnisgateUsed && !RouteGraveLocked(n) && RouteEffectAvailable(n,CardId.Lemnisgate))
            {
                var monsters=n.G.Where(x=>RouteLinks.Contains(x.Key)||x.Key==CardId.Raye||x.Key==CardId.Roze)
                    .OrderBy(x=>RouteLinks.Contains(x.Key)?0:1).SelectMany(x=>Enumerable.Repeat(x.Key,x.Value)).ToArray();
                var spells=n.G.Where(x=>RouteSkySpell(x.Key)).OrderBy(x=>x.Key==CardId.Engage||x.Key==CardId.Linkage?1:0)
                    .SelectMany(x=>Enumerable.Repeat(x.Key,x.Value)).ToArray();
                var targets=Enumerable.Range(0,routeEnemies.Count).Where(i=>RouteLive(n,i)&&routeEnemies[i].BounceSpell).ToArray();
                for(int pairs=1;pairs<=monsters.Length&&pairs<=spells.Length;pairs++)
                foreach(var monsterGroup in RouteRecycleGroups(monsters,0,pairs))
                foreach(var spellGroup in RouteRecycleGroups(spells,0,pairs))
                {
                    var recycle=monsterGroup.Concat(spellGroup).ToArray();
                    foreach(var bounce in RouteSubsets(targets,0,RouteBounceLimit(recycle.Length)))
                    {
                        if (SearchExpired())
                            yield break;
                        var a=SpellRoute(n,CardId.Lemnisgate,bounce.Length==0?-1:bounce[0]);
                        a.Recycle=recycle;a.Bounce=bounce;
                        foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.LemnisgateUsed=true;
                        RouteRecycleOwn(a.Success,recycle);
                        foreach(int t in a.Bounce)RouteRemoveCore(a.Success,t,false,false,Departure.Leave);
                        yield return a;
                    }
                }
            }
        }
        private static IEnumerable<RouteChoice> RouteInterleave(params IEnumerable<RouteChoice>[] sources)
        {
            var live=sources.Select(s=>s.GetEnumerator()).ToList();
            try
            {
                while(live.Count>0)
                {
                    for(int i=0;i<live.Count;)
                    {
                        var iterator=live[i];
                        if(iterator.MoveNext()){yield return iterator.Current;i++;}
                        else {iterator.Dispose();live.RemoveAt(i);}
                    }
                }
            }
            finally {foreach(var iterator in live)iterator.Dispose();}
        }
        private static bool RouteQuick(int id)
        {
            return id==CardId.Vision || id==CardId.HornetDrones || id==CardId.Linkage ||
                id==CardId.WidowAnchor || id==CardId.Lemnisgate || id==CardId.Fallen ||
                id==CardId.Droplet || id==CardId.Crown || id==CardId.Crossout;
        }
        private static bool CanSpendRouteCard(RouteState n,int id)
        {
            if(N(n.H,id)+N(n.B,id)>1)return true;
            // A unique starter/key may be recovered only from a concrete
            // legal access line. Do not treat theoretical searchability as free.
            if(id==CardId.Rota&&N(n.H,CardId.Raye)+N(n.H,CardId.Roze)>0&&
                (!n.CanSearch||N(n.D,CardId.Raye)+N(n.D,CardId.Roze)==0))return true;
            if(id==CardId.PotOfDesires&&n.Desires&&n.CanDraw&&n.DeckRemaining>=12)return false;
            return id==CardId.Vision||id==CardId.Upstart||id==CardId.PotOfDesires||id==CardId.Talent||
                (!RouteQuick(id)&&id!=CardId.Engage&&id!=CardId.Rota&&id!=CardId.Raye&&id!=CardId.Roze);
        }
        private bool UsefulEarlyWarriorSearch(RouteState n,RouteChoice edge)
        {
            return n.Normal&&RouteOpen(n)&&n.CanSearch&&n.Spells<3&&
                N(n.H,CardId.Raye)>0&&N(n.H,CardId.Engage)>0&&
                edge.Type==ExecutorType.Activate&&edge.Id==CardId.Rota&&
                (edge.Search==CardId.Roze||edge.Search==CardId.Raye&&N(n.D,CardId.Roze)==0)&&
                N(n.D,edge.Search)>0&&!routePublicDroll&&
                !RouteRedirect(n,false)&&!RouteSpellActivationBlocked(n);
        }
        private bool HasIndependentStarter(RouteState n)
        {
            return n.Normal&&(N(n.H,CardId.Raye)+N(n.H,CardId.Roze)>0||
                n.CanSearch&&RouteEffectAvailable(n,CardId.Rota)&&(N(n.D,CardId.Raye)+N(n.D,CardId.Roze)>0))||
                RouteOpen(n)&&(n.CanSearch&&RouteEffectAvailable(n,CardId.Engage)&&
                RouteSearches.Any(id=>id!=CardId.Engage&&N(n.D,id)>0)||RouteEffectAvailable(n,CardId.HornetDrones));
        }
        private IEnumerable<RouteChoice> RouteAfterSummon(RouteChoice a,int id)
        {
            var n=a.Success;
            if(id!=CardId.Kagari && (id!=CardId.Zero || !n.Split) || DefaultCheckWhetherCardIdIsNegated(id)) {yield return a;yield break;}
            foreach(int target in RouteSearches.Where(RouteSkySpell))
            {
                bool grave=N(n.G,target)>0&&!RouteGraveLocked(n);
                if(!n.CanSearch && N(n.D,target)>0 && id==CardId.Zero && !grave) continue;
                if(id==CardId.Kagari && !grave || id==CardId.Zero && !grave && N(n.D,target)==0) continue;
                foreach(bool fromGrave in new[]{true,false}.Where(g=>g?grave:id==CardId.Zero&&n.CanSearch&&N(n.D,target)>0))
                {
                var q=n.Copy();RouteTake(q,target,fromGrave);if(id==CardId.Zero)q.Split=false;
                if(id==CardId.Kagari)q.KagariRecovered=true;
                var result=new RouteChoice{Type=a.Type,Id=a.Id,Next=a.Next,Fuel=a.Fuel,Target=a.Target,Paid=a.Paid,
                    Cost=a.Cost,Source=a.Source,Search=target,FromGrave=fromGrave,Materials=a.Materials,Zone=a.Zone,Success=q,Label=a.Label};
                foreach(var f in a.Failures())result.AddFailure(f);
                // The summon succeeded. Only the subsequent search is negated;
                // no rollback of materials, summon masks or draw events.
                var handPaid=n.Copy();if(id==CardId.Zero)handPaid.Split=false;
                AddMonsterFailures(result,handPaid,deck:id==CardId.Zero,grave:true);
                yield return result;
                }
            }
            yield return a; // decline only if the chosen goal requires it
        }
        [Flags]
        private enum RouteObjective
        {
            None=0, Win=1, ContestedWin=2, ClearBoard=4, ClearThreat=8, PreparedControl=16, Stabilize=4096,
            CoverKnown=32, BattleMill=64, KeepEngine=128, Replenish=256, Control=512, Recover=1024, Survive=2048, ExpandControl=8192, OpenWindow=16384,
            DigForStarter=32768
        }
        // Explicit goal policy; each predicate has an independent path witness.
        private static readonly RouteObjective[] ObjectiveOrder={
            RouteObjective.Win,RouteObjective.ContestedWin,RouteObjective.ClearBoard,RouteObjective.Stabilize,RouteObjective.ClearThreat,
            RouteObjective.OpenWindow,RouteObjective.DigForStarter,RouteObjective.PreparedControl,RouteObjective.CoverKnown,RouteObjective.ExpandControl,RouteObjective.BattleMill,RouteObjective.KeepEngine,
            RouteObjective.Replenish,RouteObjective.Control,RouteObjective.Recover,RouteObjective.Survive};
        private sealed class RouteGoal
        {
            public RouteObjective Objectives;
            public int Setup, Lethal, Safe; // diagnostic facts only
            public string ToString(string ignored){return Objectives.ToString();}
        }
        private static RouteGoal GoalProof(RouteObjective objectives)
        {
            return new RouteGoal{Objectives=objectives,Lethal=(objectives&RouteObjective.Win)!=0?1:0,
                Safe=(objectives&RouteObjective.Survive)!=0?1:0,Setup=(objectives&RouteObjective.PreparedControl)!=0?3:0};
        }
        private static bool HasObjective(RouteGoal proof,RouteObjective objective)
        {return proof!=null&&(proof.Objectives&objective)!=0;}
        private static RouteGoal CommonGoals(RouteGoal a,RouteGoal b)
        {return GoalProof(a.Objectives&b.Objectives);}
        private static RouteObjective FirstObjective(RouteGoal proof)
        {return ObjectiveOrder.FirstOrDefault(o=>HasObjective(proof,o));}
        private static bool ProvesEarlierGoal(RouteGoal candidate,RouteGoal baseline)
        {
            if(candidate==null)return false;
            if(baseline==null)return true;
            foreach(var objective in ObjectiveOrder)
            {
                bool have=HasObjective(candidate,objective),held=HasObjective(baseline,objective);
                if(have!=held)return have;
            }
            return false;
        }
        private RouteState routeInitialState;
        private static bool RoutePermanentlyGone(RouteState n,int i)
        {return !RouteLive(n,i)&&(n.Temporary&(1<<i))==0;}
        private static bool RouteHasUnspentBorrowedBody(RouteState n)
        {return n.Bodies.Any(id=>id<0&&(n.Temporary&(1<<(-id-1)))!=0);}
        private bool RouteRelevantObstacle(RouteState n,RouteEnemy e)
        {
            if(e.GraveReviveCandidate)return false;
            if(e.Rescue||e.Purge||e.Counter||e.MonsterCounter||e.TrapCounter||e.SearchLock||e.GroupSummonLock||
                e.RedirectAll||e.RedirectMonster||e.ReturningRule||e.QuickRemoval||e.QuickFusion||
                e.QuickReplacement||e.Recurring||e.UnknownEffect&&!e.Card.HasType(CardType.Normal))return true;
            if(e.Monster)
            {
                if(e.Card.IsFacedown())return false;
                if(Game8MaterialThreat(e.Card)||BattleProtected(e.Card))return true;
                int pilotPower=CountRecovery(n,true)>0?1500:0;
                int power=n.Bodies.Select(id=>id<0?RouteBorrowedAttack(n,id):
                    RouteBaseAttack(id)+N(n.BodyBonus,id)).DefaultIfEmpty(0).Max();
                return e.ReturnAttack>=Bot.LifePoints||
                    (Math.Max(power,pilotPower)>0&&e.Attack>=Math.Max(power,pilotPower));
            }
            return ActiveRuleThreat(e.Card)||KnownCounterTrap(e.Card);
        }
        private int SuppressedDisruptions(RouteState n)
        {
            if (routeInitialState == null || n.Muted == routeInitialState.Muted)
                return 0;
            int count = 0;
            for (int i = 0; i < routeEnemies.Count; i++)
            {
                var e = routeEnemies[i];
                if (!e.Monster || !RouteActive(routeInitialState, i) || !RouteLive(n, i) ||
                    RouteActive(n, i) || !e.Card.IsFaceup())
                    continue;
                if (e.Card.IsCode(K9Ripper) ? !ripperNegateUsed && e.Card.HasXyzMaterial() :
                    e.Counter || e.MonsterCounter || e.QuickRemoval || e.SearchLock)
                    count++;
            }
            return count;
        }

        private RouteGoal RouteValue(RouteState n)
        {
            var f=Forecast(n);
            var goals=RouteObjective.None;
            if(f.CanSurviveVisible&&f.UnansweredKnown==0&&n.PendingEnemyTrigger==0&&!RouteHasUnspentBorrowedBody(n))goals|=RouteObjective.Survive;
            // Do not call a borrowed monster a completed nonlethal plan.
            // Keep searching for material conversion; lethal is checked separately.
            bool preserve=!n.SpentProtectedFuel&&n.PendingEnemyTrigger==0&&!RouteHasUnspentBorrowedBody(n);
            // Temporary suppression expires at end of turn. Credit a chance
            // to continue through visible disruption, never removal or safety.
            if (preserve && SuppressedDisruptions(n) > 0 && UnderBoardPressure() &&
                HasIndependentStarter(n) && RouteOpen(n))
                goals |= RouteObjective.OpenWindow;
            bool recovery=f.Recovery>0;
            bool usableLink=n.Bodies.Any(id=>RouteLinks.Contains(id)&&!n.DisabledBodies.Contains(id)&&!n.FaceDownBodies.Contains(id));
            // A spent or purposeless link is not an endboard objective merely
            // because it exists. Credit concrete follow-up or an actual effect.
            bool usefulEndLink=n.Bodies.Any(id=>!n.DisabledBodies.Contains(id)&&!n.FaceDownBodies.Contains(id)&&
                (id==CardId.Zero&&RouteZeroReadyNextTurn(n)||
                 id==CardId.Shizuku&&RouteShizukuSearches(n).Any()||
                 id==CardId.Kagari&&n.KagariRecovered||
                 id==CardId.Hayate&&Main1&&Duel.Turn>1&&n.D.Keys.Any(RouteSkySpell)));
            bool futureEngine=usableLink&&(usefulEndLink&&recovery||
                n.Bodies.Contains(CardId.Kagari)&&!n.DisabledBodies.Contains(CardId.Kagari)&&
                n.KagariRecovered&&RouteOpen(n));
            if(f.CanSurviveVisible&&preserve&&(routeInitialState==null||CountRecovery(routeInitialState,false)==0||recovery||futureEngine))
            {
                if(f.RecoveryWithoutBoard>0)goals|=RouteObjective.Recover;
                if(futureEngine)goals|=RouteObjective.KeepEngine;
                if(recovery&&f.Interruptions>0)goals|=RouteObjective.Control;
                // Visible pressure below LP is not a sufficient endboard when
                // the opponent has disclosed engine continuations. Require a
                // real available interruption plus a recovery route.
                if(recovery&&f.Interruptions>0&&routeControlThreats!=null&&routeControlThreats.Count>0&&
                    f.UnansweredKnown==0)
                    goals|=RouteObjective.Stabilize;
                if(recovery&&f.Interruptions>0&&f.UnansweredKnown==0)goals|=RouteObjective.CoverKnown;
                if(RouteControlSetup(n)>=3)goals|=RouteObjective.PreparedControl;
                if(routeInitialState!=null)
                {
                    var initial=routeInitialState;
                    // A meaningful additional set is allowed only when it
                    // improves actual control without spending the established
                    // opening, normal summon, or known access.
                    if(RouteControlSetup(n)>=3&&f.Interruptions>Forecast(initial).Interruptions)
                        goals|=RouteObjective.ExpandControl;
                    // Clearing a harmless normal monster is not itself an
                    // engine/control goal. OTK remains evaluated separately.
                    var obstacles=routeEnemies.Select((e,i)=>new{Enemy=e,Index=i})
                        .Where(x=>!RoutePermanentlyGone(initial,x.Index)&&RouteRelevantObstacle(initial,x.Enemy)).ToList();
                    bool cleared=obstacles.Any(x=>x.Enemy.Monster)&&
                        obstacles.Where(x=>x.Enemy.Monster).All(x=>RoutePermanentlyGone(n,x.Index));
                    bool threatRemoved=obstacles.Any(x=>RoutePermanentlyGone(n,x.Index));
                    if(recovery||futureEngine)
                    {
                        if(cleared)goals|=RouteObjective.ClearBoard;
                        if(threatRemoved)goals|=RouteObjective.ClearThreat;
                    }
                    if(n.H.Values.Sum()+n.B.Values.Sum()>initial.H.Values.Sum()+initial.B.Values.Sum()&&
                        (recovery||futureEngine)||f.RecoveryWithoutBoard>CountRecovery(initial,false)||
                        FallenFutureAccess(n)>FallenFutureAccess(initial)||
                        n.EcclesiaUsed&&!initial.EcclesiaUsed&&
                        N(n.E,CardId.Albion)+N(n.E,CardId.Ecclesia)>N(initial.E,CardId.Albion)+N(initial.E,CardId.Ecclesia))
                        goals|=RouteObjective.Replenish;
                }
                if(Main1&&Duel.Turn>1&&n.Bodies.Contains(CardId.Hayate)&&!n.DisabledBodies.Contains(CardId.Hayate)&&
                    !n.FaceDownBodies.Contains(CardId.Hayate)&&!n.DefenseBodies.Contains(CardId.Hayate)&&
                    n.D.Keys.Any(id=>RouteSkySpell(id)||id==CardId.Raye||id==CardId.Roze))goals|=RouteObjective.BattleMill;
            }
            return GoalProof(goals);
        }
        private sealed class TurnForecast
        {
            public int CurrentPressure, EndPhasePressure, Responses, Recovery, RecoveryWithoutBoard, Interruptions, UnansweredKnown, EndPhaseAccess;
            public bool CanSurviveVisible, CanSurviveNoBackrow;
        }
        private static IEnumerable<int> RouteShizukuSearches(RouteState n)
        {
            if(!n.ShizukuSearchAvailable||!n.CanSearch||!n.Bodies.Contains(CardId.Shizuku)||
                n.DisabledBodies.Contains(CardId.Shizuku)||n.FaceDownBodies.Contains(CardId.Shizuku))yield break;
            foreach(int id in RouteSearches.Where(RouteSkySpell))
                if(N(n.D,id)>0&&N(n.G,id)==0)yield return id;
        }
        // End Phase is a real transition, not simply a bonus for having an eligible card.
        // Re-evaluate when a native trigger or option is offered; no speculative activation.
        private static RouteState ApplyEndPhaseEffect(RouteState before,int source,int search,bool set)
        {
            if(before==null||before.DeckRemaining<=0||N(before.D,search)<=0)return null;
            if(source==CardId.Shizuku)
            {
                if(set||!RouteShizukuSearches(before).Contains(search))return null;
            }
            else if(source==CardId.Albion)
            {
                if(!before.AlbionSent||N(before.G,CardId.Albion)==0||search!=CardId.Fallen)return null;
                if(set?before.B.Values.Sum()>=5:!before.CanSearch)return null;
            }
            else return null;
            var next=before.Copy();next.Steps++;
            if(source==CardId.Shizuku)next.ShizukuSearchAvailable=false;
            else next.AlbionSent=false;
            if(set)
            {
                Change(next.D,search,-1);next.DeckRemaining--;Change(next.B,search,1);
                // Newly set Quick-Play is not activatable this turn.
            }
            else RouteTake(next,search,false);
            return next;
        }
        private double EndPhaseValue(RouteState n)
        {
            var f=Forecast(n);
            return 150*f.Interruptions+100*f.Recovery+130*f.RecoveryWithoutBoard
                -100*f.UnansweredKnown+(f.CanSurviveVisible?1000:0)
                +15*n.H.Values.Sum()+10*n.B.Values.Sum();
        }
        private ClientCard EndPhaseSearch(IList<ClientCard> offered,int source)
        {
            var n=RouteSnapshot(true);if(n==null)return null;
            // The selection is made during resolution; activation eligibility
            // was already established by the engine.
            if(source==CardId.Shizuku)n.ShizukuSearchAvailable=true;
            var order=SearchOrder(false,false,source==CardId.Shizuku);
            return offered.Where(c=>c.Controller==0&&c.Location==CardLocation.Deck)
                .Select(c=>new{Card=c,State=ApplyEndPhaseEffect(n,source,c.Id,false)})
                .Where(x=>x.State!=null).OrderByDescending(x=>EndPhaseValue(x.State))
                .ThenBy(x=>order.Contains(x.Card.Id)?order.IndexOf(x.Card.Id):int.MaxValue)
                .Select(x=>x.Card).FirstOrDefault();
        }
        private int CountRecovery(RouteState n,bool intact)
        {
            // Count independent known access families, not copies of the
            // same card. The next normal summon and Link HOPT reset.
            bool extra=N(n.E,CardId.Kagari)+N(n.E,CardId.Hayate)+N(n.E,CardId.Shizuku)+N(n.E,CardId.Zero)>0;
            if(!extra)return 0;
            int recovery=0;
            bool normal=N(n.H,CardId.Raye)+N(n.H,CardId.Roze)>0 ||
                N(n.H,CardId.Rota)>0 && N(n.D,CardId.Raye)+N(n.D,CardId.Roze)>0;
            if(normal)recovery++;
            if(N(n.H,CardId.Engage)>0 && RouteSearches.Any(id=>id!=CardId.Engage && N(n.D,id)>0))recovery++;
            if(N(n.H,CardId.HornetDrones)>0)recovery++;
            if(N(n.H,CardId.Linkage)>0 && (intact && n.Bodies.Count>0 ||
                n.H.Keys.Any(id=>id!=CardId.Linkage && RouteSpell(id))))recovery++;
            if(intact&&!DefaultCheckWhetherCardIdIsNegated(CardId.Shizuku)&&RouteShizukuSearches(n).Any())recovery++;
            if(intact && n.Bodies.Any(id=>!RouteMainBody(n,id)) && n.RayeGY)recovery++;
            if(intact && RouteZeroReadyNextTurn(n)&&!RouteRedirect(n,true)&&!RouteGroupSummonBlocked(n)&&!n.RayeGY)recovery++;
            if(intact && !RouteGraveLocked(n)&&N(n.B,CardId.Lemnisgate)>0&&RouteLemnisgatePairs(n,false)>=2)recovery++;
            return recovery;
        }
        private sealed class ControlThreat
        {
            public int Index, Id, Attack;
            public bool MonsterField, Deck, Grave, Persistent, Unknown;
        }
        private void CaptureControlThreats()
        {
            // Public, possible effects only. Do not read unrevealed hand or deck.
            routeControlThreats=new List<ControlThreat>();
            var seen=new HashSet<string>();
            foreach(var card in routeEnemies.Select(e=>e.Card).Where(PublicLuaCard)
                .Concat(Enemy.Graveyard.Where(PublicLuaCard)))
            {
                int index=routeEnemies.FindIndex(e=>e.Card==card&&!e.GraveReviveCandidate);
                var profile=Profile(card.Id);
                foreach(var effect in profile.Effects)
                {
                    if(!LuaRange(effect,card)||LuaCondition(effect,card)==0||
                        !effect.Type.Contains("EFFECT_TYPE_ACTIVATE")&&!effect.Type.Contains("EFFECT_TYPE_TRIGGER")&&
                        !effect.Type.Contains("EFFECT_TYPE_IGNITION")&&!effect.Type.Contains("EFFECT_TYPE_QUICK"))continue;
                    if((effect.Kind&(LuaKind.Engine|LuaKind.Remove|LuaKind.Negate|LuaKind.Rule|LuaKind.Recur))==0)continue;
                    string key=card.Id+":"+effect.Description+":"+effect.Code+":"+card.Location;
                    if(!seen.Add(key))continue;
                    string operation=effect.Target+" "+effect.Operation;
                    routeControlThreats.Add(new ControlThreat{Index=index,Id=card.Id,Attack=card.Attack,
                        MonsterField=card.Location==CardLocation.MonsterZone&&card.IsMonster(),
                        Deck=operation.Contains("LOCATION_DECK")||operation.Contains("Duel.Draw"),
                        Grave=operation.Contains("LOCATION_GRAVE")&&(operation.Contains("Duel.SpecialSummon")||
                            operation.Contains("Duel.SendtoHand")||operation.Contains("Duel.Remove")||operation.Contains("Duel.SendtoDeck")),
                        Persistent=card.Location==CardLocation.SpellZone&&PersistentSpellTrap(card),
                        Unknown=!profile.VersionVerified});
                }
            }
        }
        private bool CanAnswerControlThreat(int answer,ControlThreat threat,RouteState n)
        {
            if(answer==CardId.AshBlossom)return threat.Deck;
            // Droll needs a completed search before it can constrain later searches.
            // Do not count it as an answer to the first public effect.
            if(answer==CardId.DrollLockBird)return false;
            if(answer==CardId.GhostBelle)return threat.Grave;
            if(answer==CardId.Crossout)return N(n.D,threat.Id)>0;
            if(answer==CardId.Amatsu)return threat.MonsterField&&threat.Attack>=2000;
            // Destroying a persistent source can interrupt its effect; destroying
            // an ordinary monster does not negate its already activated effect.
            if(answer==CardId.Zero)return threat.Persistent&&threat.Index>=0&&
                routeEnemies[threat.Index].DestroyNonTarget;
            if(answer==CardId.WidowAnchor||answer==CardId.Crown||answer==CardId.Droplet)
                return threat.MonsterField && (threat.Index<0||routeEnemies[threat.Index].NegateSpell);
            if(answer==CardId.Fallen||answer==CardId.Lemnisgate)
                return threat.Persistent&&(threat.Index<0||(answer==CardId.Fallen?
                    routeEnemies[threat.Index].DestroySpell:routeEnemies[threat.Index].BounceSpell));
            return false;
        }
        private int UnansweredControlThreats(RouteState n,List<int> responses)
        {
            if(routeControlThreats==null)return 0;
            var threats=routeControlThreats.Where(t=>t.Index<0||RouteLive(n,t.Index)||n.Bodies.Contains(-t.Index-1)).ToList();
            if(threats.Count==0)return 0;
            var assigned=Enumerable.Repeat(-1,responses.Count).ToArray();
            Func<int,bool[],bool> match=null;
            match=(i,visited)=>{
                for(int j=0;j<responses.Count;j++)
                {
                    if(visited[j]||!CanAnswerControlThreat(responses[j],threats[i],n))continue;
                    visited[j]=true;
                    if(assigned[j]<0||match(assigned[j],visited)){assigned[j]=i;return true;}
                }
                return false;
            };
            int covered=0;
            for(int i=0;i<threats.Count;i++)if(match(i,new bool[responses.Count]))covered++;
            return threats.Count-covered;
        }
        private TurnForecast Forecast(RouteState n)
        {
            var f=new TurnForecast();
            var attackers=new List<RouteEnemy>();
            // Muted/protected statuses expire at END of our turn; Zeke's
            // removed target returns at END of the opponent's turn.
            for(int i=0;i<routeEnemies.Count;i++)
            {
                var e=routeEnemies[i];
                if(!e.Monster)continue;
                if(RouteLive(n,i))
                {
                    f.CurrentPressure+=e.Attack;
                    if(e.ReturnAttack>0)attackers.Add(e);
                }
                else if(n.Bodies.Contains(-i-1) && (n.Temporary&(1<<i))!=0 && e.ReturnAttack>0)attackers.Add(e); // returns at our End Phase
                if((n.Temporary&(1<<i))!=0 || RouteLive(n,i))f.EndPhasePressure+=e.ReturnAttack;
            }
            int slots=Math.Max(0,5-n.B.Values.Sum());
            var answers=new List<int>();
            bool open=RouteOpen(n);
            // An un-set quick-play in hand is not live on the opposing turn.
            foreach(int id in new[]{CardId.WidowAnchor,CardId.Crown,CardId.Fallen,CardId.Droplet,CardId.Lemnisgate})
            {
                bool can=id==CardId.WidowAnchor?open:
                    id==CardId.Fallen?N(n.E,CardId.Albion)+N(n.E,CardId.Ecclesia)>0&&!RouteRedirect(n,true):
                    id==CardId.Droplet?!RouteRedirect(n,false)&&n.H.Keys.Any(c=>c!=id&&CanSpendRouteCard(n,c)):
                    id==CardId.Lemnisgate?!RouteGraveLocked(n)&&Math.Max(RouteLemnisgatePairs(n,false),
                        RouteRedirect(n,true)||RouteGroupSummonBlocked(n)?0:RouteLemnisgatePairs(n,true))>=2:true;
                if(!can)continue;
                bool target=routeEnemies.Where((e,i)=>e.Monster&&RouteLive(n,i)).Any(e=>
                    id==CardId.Fallen?e.DestroySpell:id==CardId.WidowAnchor?e.Anchor:
                    id==CardId.Lemnisgate?e.BounceSpell:e.NegateSpell);
                if(!target && n.EnemyHand==0 && n.EnemyRecursion==0 && !(routeControlThreats??new List<ControlThreat>()).Any(t=>t.Persistent))continue;
                int set=N(n.B,id)>0?1:0;
                int hand=N(n.H,id)>0&&set==0&&slots>0?1:0;
                if(set>0)answers.Add(id); // only actual set cards are available next turn
            }
            f.Responses=answers.Count;
            var controlAnswers=answers.ToList();
            if(n.AlbionSent&&!RouteGraveLocked(n)&&N(n.G,CardId.Albion)>0&&N(n.D,CardId.Fallen)>0&&slots>0&&
                N(n.B,CardId.Fallen)==0&&N(n.E,CardId.Albion)+N(n.E,CardId.Ecclesia)>0&&!RouteRedirect(n,true)&&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Albion))
            {
                f.EndPhaseAccess=1; // projected Albion Set, not a present legal activation
                controlAnswers.Add(CardId.Fallen);
            }
            foreach(int id in new[]{CardId.AshBlossom,CardId.GhostBelle})
                if(N(n.H,id)>0&&!DefaultCheckWhetherCardIdIsNegated(id))controlAnswers.Add(id);
            if(N(n.B,CardId.Crossout)>0)controlAnswers.Add(CardId.Crossout);
            if(n.Bodies.Contains(CardId.Amatsu)&&!n.DisabledBodies.Contains(CardId.Amatsu))controlAnswers.Add(CardId.Amatsu);
            // Zero resets its shared once-per-turn on the opposing turn. Count
            // only a board with room and both required summonable pilots.
            bool zeroReady=RouteZeroReadyNextTurn(n)&&!RouteGroupSummonBlocked(n)&&
                (!RouteGraveLocked(n)||N(n.D,CardId.Raye)>0&&N(n.D,CardId.Roze)>0);
            if(zeroReady)controlAnswers.Add(CardId.Zero);
            f.Interruptions=controlAnswers.Count;
            f.UnansweredKnown=UnansweredControlThreats(n,controlAnswers);
            // Only a rough visible battle-pressure scenario, not predicted
            // enemy draws, summons, damage or a guarantee of survival.
            var remaining=attackers.OrderByDescending(e=>e.ReturnAttack).ToList();
            int boost=remaining.Any(e=>e.BattleBoost>0)?1000*KnownAleisterCount():0;
            int residual=remaining.Sum(e=>e.ReturnAttack)+boost;
            bool directThreat=OceanusGraveThreat() || routeEnemies.Where((e,i)=>e.GraveDirectAttack && !RouteLive(n,i) && (n.Temporary&(1<<i))==0).Any();
            // A set response is not a resolved effect. With a public counter or
            // unknown live interaction, keep the adverse no-response battle
            // scenario instead of subtracting its full attack optimistically.
            bool contested=routeEnemies.Where((e,i)=>RouteLive(n,i)||n.Bodies.Contains(-i-1))
                .Any(e=>e.Counter||e.MonsterCounter||e.QuickRemoval||e.QuickFusion||e.QuickReplacement||e.UnknownEffect||e.Card.IsFacedown());
            foreach(int id in contested?new List<int>():answers)
            {
                var target=remaining.FirstOrDefault(e=>id==CardId.Fallen?e.DestroySpell:
                    id==CardId.WidowAnchor?e.Anchor:id==CardId.Lemnisgate?e.BounceSpell:e.NegateSpell);
                if(target==null)continue;
                // Negating a monster does not remove its ATK. Crown is an attack
                // stop, Anchor only removes pressure when control is legal.
                int reduction=id==CardId.Droplet?target.ReturnAttack/2:
                    id==CardId.WidowAnchor?(n.Spells>=3&&target.Control?target.ReturnAttack:0):target.ReturnAttack;
                residual-=reduction;
                if(reduction==target.ReturnAttack)remaining.Remove(target);
            }
            int bodies=n.Bodies.Count(x=>x>0);
            int blocked=!contested&&!directThreat && bodies>0&&remaining.Count>0?Math.Min(1500,remaining.Max(e=>e.ReturnAttack)):0;
            if(!contested&&!directThreat && n.RayeGY && bodies>0 && !routeEnemies.Where((e,i)=>e.ReturningRule && RouteLive(n,i)).Any())blocked+=Math.Min(1500,Math.Max(0,residual-blocked));
            f.CanSurviveVisible=Math.Max(0,residual-blocked)<Bot.LifePoints;
            // The board-loss stress case must not credit a body or Raye revival.
            f.CanSurviveNoBackrow=attackers.Sum(e=>e.ReturnAttack)+boost<Bot.LifePoints;
            f.Recovery=CountRecovery(n,true);
            f.RecoveryWithoutBoard=CountRecovery(n,false);
            return f;
        }
        private string ForecastText(RouteState n)
        {
            var f=Forecast(n);
            return "knownAleister="+KnownAleisterCount()+" oceanusGY="+OceanusGraveThreat()+" visiblePressure="+f.CurrentPressure+" pressureAfterReturn="+f.EndPhasePressure+
                " possibleResponses="+f.Responses+" endPhaseAccess="+f.EndPhaseAccess+" controlAnswers="+f.Interruptions+" unmatchedPublicThreats="+f.UnansweredKnown+" survivesVisibleScenario="+f.CanSurviveVisible+
                " survivesBackrowLossScenario="+f.CanSurviveNoBackrow+" recovery="+f.Recovery+
                " recoveryAfterBoardLoss="+f.RecoveryWithoutBoard;
        }
        private static string RouteMapKey(Dictionary<int,int> d)
        { return string.Join(",",d.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value)); }
        private static string[] RouteKeyParts(RouteState n)
        {
            return new[]
            {
                RouteMapKey(n.H), RouteMapKey(n.D), RouteMapKey(n.G), RouteMapKey(n.E),
                RouteMapKey(n.B), RouteMapKey(n.L), RouteMapKey(n.R),
                n.AlbionSent + ":" + n.ShizukuSearchAvailable, RouteMapKey(n.BodyBonus),
                RouteMapKey(n.ZoneByBody), string.Join(",", n.Bodies.OrderBy(x => x)),
                n.LemnisgateUsed + ":" + n.LemnisgateGraveUsed + ":" + n.PendingLemnisgateLink + ":" +
                    n.RozeHandUsed + ":" + n.RayeReviveUsed + ":" + n.RozeGraveUsed + ":" +
                    n.PendingRayeRevive + ":" + n.PendingRozeHand + ":" + n.PendingRozeGrave + ":" +
                    n.CamelliaMillUsed + ":" + n.TalentUsed + ":" + n.EcclesiaUsed,
                n.DeckRemaining + ":" + n.UnknownDeckMoves + ":" + n.EnemyHand + ":" + n.EnemyRecursion + ":" +
                    n.EnemyMainEffect + ":" + n.ZekeUsed + ":" + n.ZekeBoost + ":" + n.EnemyDraws,
                n.RemovalSpent + ":" + n.Mask + ":" + n.Removed + ":" + n.Muted + ":" + n.Protected + ":" +
                    n.Temporary + ":" + n.EnemyGraveTaken + ":" + n.Counters + ":" + n.MonsterCounters,
                n.Spells + ":" + n.LP + ":" + n.DrawCredit,
                n.Normal + ":" + n.Split + n.Tag + n.Fallen + n.Droplet + n.Crown + n.Lock + n.Vision + n.Desires + n.RayeGY,
                n.CanDraw + ":" + n.CanSearch + n.LingeringSearchLock + ":" + n.HandCountersSpent + ":" +
                    n.OpeningAvailable + ":" + n.MaxxActive + ":" + n.PublicMaxxSpent + ":" + n.PublicDrollSpent + ":" +
                    n.PublicFuwalosSpent + ":" + n.EnemyDrawLocked + ":" + n.FuwalosActive,
                n.DeckExtraSummonEvents + ":" + n.SummonEvents + ":" + n.PendingEnemyTrigger + ":" + n.EndPhaseTriggers,
                n.SpentProtectedFuel + ":" + string.Join(",", n.ProtectedSpent.OrderBy(x => x)),
                n.HalfAttack + ":" + n.AnchorMuted + ":" + n.KagariRecovered + ":" + n.TyphonLocked + ":" +
                    n.TyphonActive + ":" + n.TyphonUsed + ":" + n.TyphonOverlay + ":" + n.TyphonOwnMaterial,
                string.Join(",", n.DisabledBodies.OrderBy(x => x)),
                string.Join(",", n.FaceDownBodies.OrderBy(x => x)),
                string.Join(",", n.DefenseBodies.OrderBy(x => x)),
                string.Join(",", n.MainZoneOverrides.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))
            };
        }
        private string RouteKey(RouteState n)
        {
            return string.Join("|", RouteKeyParts(n));
        }

        // Inventory maps and groups of flags recur across thousands of nodes.
        // Assign local IDs by exact string equality. The sequence of IDs is
        // lossless, and the table is released with this traversal.
        private sealed class PreparationSet
        {
            private readonly Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly HashSet<string> states = new HashSet<string>(StringComparer.Ordinal);

            public bool Add(RouteState state)
            {
                var parts = RouteKeyParts(state);
                for (int i = 0; i < parts.Length; i++)
                {
                    string id;
                    if (!ids.TryGetValue(parts[i], out id))
                    {
                        id = ids.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        ids.Add(parts[i], id);
                    }
                    parts[i] = id;
                }
                return states.Add(string.Join(",", parts));
            }
        }

        private void AddPublicTimingOutcomes(RouteState before,RouteChoice a)
        {
            if(a.TimingOutcomesBuilt)return;
            a.TimingOutcomesBuilt=true;
            // Izuna can extend after a hand/GY monster effect. The
            // triggering effect still resolves. Wait for the new board
            // instead of assuming the identity of a card sent from Deck.
            if (routeIzuna && Main && a.Type == ExecutorType.Activate &&
                (a.Source == CardLocation.Hand || a.Source == CardLocation.Grave) &&
                (a.Id == CardId.Roze || a.Id == CardId.Raye) && before.EnemyHand > 0 &&
                HasSpareEnemyZone(a.Success) && !DefaultCheckWhetherCardIdIsNegated(K9Izuna))
            {
                var extension = a.Success.Copy();
                extension.EnemyHand--;
                extension.EnemyRecursion++;
                // Route enemies use bits 0..29. This is an unresolved hand
                // extension without an existing monster or target index.
                extension.PendingEnemyTrigger |= 1 << 30;
                a.IzunaRisk = true;
                a.AddFailure(extension);
            }
            if(!routePublicMaxx&&!routePublicDroll&&!routePublicFuwalos)return;
            // Droll is a response AFTER a successful Deck-to-hand addition.
            // It does not undo the search. Maxx C adds opponent draw pressure
            // without manufacturing a negate or identifying an unknown draw.
            // Maxx C and Droll must reach the GY as cost; Fuwalos only discards.
            bool sendAllowed=!RouteRedirect(before,true);
            var outcomes=new[]{a.Success}.Concat(a.Failures()).ToList();
            foreach(var state in outcomes)
            {
                if(sendAllowed&&routePublicMaxx&&!state.PublicMaxxSpent&&!state.MaxxActive&&state.SummonEvents>before.SummonEvents)
                {
                    var q=state.Copy();q.PublicMaxxSpent=true;q.MaxxActive=true;
                    int draws=state.EnemyDrawLocked?0:state.SummonEvents-before.SummonEvents;q.EnemyDraws+=draws;
                    q.EnemyHand=Math.Max(0,q.EnemyHand-1)+draws;a.AddFailure(q);
                }
            }
            // Fuwalos is a separate draw effect; no draws for pilots revived from GY,
            // a hand Roze, a token or other non-Deck/Extra summons.
            foreach(var state in new[]{a.Success}.Concat(a.Failures()).ToList())
            {
                if(!routePublicFuwalos||routeEnemies.Where((e,i)=>RouteLive(before,i)&&!e.GraveReviveCandidate).Any()||state.PublicFuwalosSpent||state.FuwalosActive>0||
                    state.DeckExtraSummonEvents<=before.DeckExtraSummonEvents)continue;
                var q=state.Copy();q.PublicFuwalosSpent=true;q.FuwalosActive++;
                int draws=state.EnemyDrawLocked?0:state.DeckExtraSummonEvents-before.DeckExtraSummonEvents;
                q.EnemyDraws+=draws;q.EnemyHand=Math.Max(0,q.EnemyHand-1)+draws;a.AddFailure(q);
            }
            // Only a known successful addition or draw may trigger Droll.
            bool search=a.Search!=0&&!a.FromGrave&&(a.Id==CardId.Engage||a.Id==CardId.Rota||a.Id==CardId.Zero||
                a.Next==CardId.Zero||a.Type==ExecutorType.SpSummon&&a.Id==CardId.Zero);
            if(sendAllowed&&routePublicDroll&&!a.Success.PublicDrollSpent&&before.CanSearch&&
                (search||a.Success.DrawCredit>before.DrawCredit))
            {
                var q=a.Success.Copy();q.PublicDrollSpent=true;q.CanSearch=false;q.CanDraw=false;
                q.LingeringSearchLock=true;q.EnemyDrawLocked=true;q.EnemyHand=Math.Max(0,q.EnemyHand-1);a.AddFailure(q);
                foreach(var maxx in a.Failures().Where(f=>(f.MaxxActive&&!before.MaxxActive&&f.PublicMaxxSpent||f.FuwalosActive>before.FuwalosActive&&f.PublicFuwalosSpent)&&
                    f.DrawCredit==a.Success.DrawCredit&&RouteMapKey(f.H)==RouteMapKey(a.Success.H)).ToList())
                {
                    var both=maxx.Copy();both.PublicDrollSpent=true;both.CanSearch=false;both.CanDraw=false;
                    both.LingeringSearchLock=true;both.EnemyDrawLocked=true;both.EnemyHand=Math.Max(0,both.EnemyHand-1);a.AddFailure(both);
                }
            }
        }
        private bool HasSpareEnemyZone(RouteState n)
        {
            int used = 0;
            for (int i = 0; i < routeEnemies.Count; i++)
            {
                var enemy = routeEnemies[i];
                if (enemy.Monster && !enemy.GraveReviveCandidate && enemy.Card.Sequence < 5 && RouteLive(n, i))
                    used++;
            }
            return used < 5;
        }

        // c5059914 summons before returning a monster. The summoned card
        // is unknown until resolution. Keep this a conditional interruption,
        // never certify damage or a clear through that missing body.
        private void CheckBackrow(RouteState before, RouteChoice action)
        {
            var after = action.Success;
            if (after == null)
                return;
            bool summon = action.Type == ExecutorType.Summon || action.Type == ExecutorType.SpSummon;
            bool uncertain = false;
            for (int i = 0; i < routeEnemies.Count; i++)
            {
                var enemy = routeEnemies[i];
                if (!RouteActive(before, i))
                    continue;
                if (enemy.UncertainSet)
                    uncertain = true;
                if (!enemy.Rescue || action.Returned != null || !RouteActive(after, i) ||
                    !HasSpareEnemyZone(after) || (Enemy.Deck.Count == 0 && after.EnemyHand == 0) ||
                    DefaultCheckWhetherCardIdIsNegated(AmazonessRescue))
                    continue;
                int body = after.Bodies.FirstOrDefault(id => id > 0 && id != CardId.Token &&
                    after.Bodies.Count(x => x == id) > before.Bodies.Count(x => x == id));
                if (body == 0)
                    continue;
                var bounce = after.Copy();
                bounce.Bodies.Remove(body);
                RouteForgetBody(bounce, body);
                Change(RouteLinks.Contains(body) || body == CardId.Typhon ? bounce.E : bounce.H, body, 1);
                bounce.PendingRozeHand = false;
                RouteRemoveCore(bounce, i, false, false, Departure.Leave);
                bounce.PendingEnemyTrigger |= 1 << i;
                action.Returned = bounce;
                action.AddFailure(bounce);
            }

            // Stress test our own commitment once per move regardless of
            // the number of unknown sets. Do not assign them IDs, effects,
            // zones of departure or costs. This is not a legal enemy move.
            if (!uncertain)
                return;
            RouteState stopped = null;
            if (action.Paid != null)
                stopped = action.Paid.Copy();
            else if (action.Type == ExecutorType.SpellSet || action.Type == ExecutorType.MonsterSet)
            {
                stopped = before.Copy();
                Change(stopped.H, action.Id, -1);
                if (action.Type == ExecutorType.MonsterSet)
                    stopped.Normal = false;
            }
            else if (action.Type == ExecutorType.Activate || summon)
            {
                stopped = before.Copy();
                if (action.Source == CardLocation.Hand && N(stopped.H, action.Id) > 0)
                    Change(stopped.H, action.Id, -1);
                if (action.Type == ExecutorType.Summon)
                    stopped.Normal = false;
            }
            if (stopped == null)
                return;
            // A failed effect gives no draw, search or payoff. Preserve usage
            // restrictions so recovery cannot simply repeat the same effect.
            stopped.Droplet = after.Droplet;
            stopped.Fallen = after.Fallen;
            stopped.Crown = after.Crown;
            stopped.Vision = after.Vision;
            stopped.Desires = after.Desires;
            stopped.TalentUsed = after.TalentUsed;
            stopped.LemnisgateUsed = after.LemnisgateUsed;
            stopped.Steps = after.Steps;
            action.Interrupted = stopped;
            action.AddFailure(stopped);
        }

        private void AddPublicRemovalOutcomes(RouteState before,RouteChoice a)
        {
            if (a.RemovalOutcomesBuilt)
                return;
            a.RemovalOutcomesBuilt = true;
            AddPublicTimingOutcomes(before,a);
            CheckBackrow(before, a);
            // Public quick Fusion can evade the target or create a new threat.
            // Until the actual Fusion/material prompts resolve, this is an
            // unresolved outcome, not a phantom exact summoned monster.
            bool fusionWindow=a.Type==ExecutorType.Activate&&(a.Target>=0||a.Search!=0||
                a.Success.SummonEvents>before.SummonEvents)||a.Type==ExecutorType.Summon||a.Type==ExecutorType.SpSummon;
            if(fusionWindow)
                for(int j=0;j<routeEnemies.Count;j++)if(routeEnemies[j].QuickFusion&&RouteActive(before,j)&&!RouteTyphonStops(before,j)&&(before.RemovalSpent&(1<<j))==0)
                {
                    var source=routeEnemies[j].Card;
                    if(a.Id==CardId.Crown&&a.Type==ExecutorType.Activate&&source.IsMonster())continue;
                    if(DropletBlocksResponse(a,routeEnemies[j]))continue;
                    var f=a.Success.Copy();f.RemovalSpent|=1<<j;f.PendingEnemyTrigger|=1<<j;f.EnemyRecursion++;
                    a.AddFailure(f);
                }
            // A public quick Extra replacement can evade removal even when
            // the chosen target is different (e.g. a new protection grant).
            // Do not manufacture the unrevealed Extra monster. Keep an
            // unresolved adverse branch, which cannot certify board clearance.
            if(a.Target>=0 && a.Target<routeEnemies.Count &&
                (a.Id==CardId.Zero||a.Id==CardId.Azalea||a.Id==CardId.Zeke||
                 a.Id==CardId.WidowAnchor||a.Id==CardId.Fallen||a.Id==CardId.Droplet||a.Id==CardId.Crown))
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    int bit=1<<i;
                    if(!routeEnemies[i].QuickReplacement||!RouteActive(before,i)||RouteTyphonStops(before,i)||(before.RemovalSpent&bit)!=0)continue;
                    // Droplet sending a monster as cost prevents monster chaining.
                    if(DropletBlocksResponse(a,routeEnemies[i]))continue;
                    var f=a.Success.Copy();f.RemovalSpent|=bit;f.PendingEnemyTrigger|=bit;
                    a.AddFailure(f);
                }
            // Adverse post-action outcomes, not a full chain interpreter.
            for(int i=0;i<routeEnemies.Count;i++)
            {
                int bit=1<<i;var enemy=routeEnemies[i];
                if(!enemy.QuickRemoval||!RouteActive(before,i)||RouteTyphonStops(before,i)||(before.RemovalSpent&bit)!=0)continue;
                if (enemy.Card.IsCode(HarpieSistersTx))
                {
                    if (a.Success.B.Count == 0 || DropletBlocksResponse(a, enemy) ||
                        (a.Type == ExecutorType.Activate && a.Id == CardId.Crown))
                        continue;
                    if (a.Type == ExecutorType.SpellSet)
                        a.WipeRisk = true;
                    var wipe = a.Success.Copy();
                    wipe.RemovalSpent |= bit;
                    foreach (var pair in wipe.B)
                        for (int count = 0; count < pair.Value; count++)
                            RouteToGrave(wipe, pair.Key, false);
                    wipe.B.Clear();
                    wipe.L.Clear();
                    a.AddFailure(wipe);
                    continue;
                }
                if(!RouteActive(a.Success,i)&&(!before.Bodies.Any()||DropletBlocksResponse(a,enemy)))continue;
                foreach(int body in a.Success.Bodies.Where(x=>x>0).Distinct().ToList())
                {
                    // The exact operation may be unknown: retain a conservative
                    // banish-like outcome and a grave outcome, not a free revival.
                    var f=a.Success.Copy();f.RemovalSpent|=bit;f.Bodies.Remove(body);
                    if(RouteLinks.Contains(body)&&N(f.G,CardId.Raye)>0&&!f.RayeReviveUsed)f.PendingRayeRevive=true;
                    RouteForgetBody(f,body);
                    a.AddFailure(f);
                    if(!RouteRedirect(f,true)&&body!=CardId.Token)
                    {var g=f.Copy();RouteToGrave(g,body,true);a.AddFailure(g);}
                }
            }
        }
        private string RouteLabel(RouteChoice a)
        {
            return a.Label+(a.Materials==null?"":" materials="+string.Join(",",a.Materials))+(a.Search==0?"":" search="+a.Search)+(a.Next==0?"":" next="+a.Next)+
                (a.Target<0?"":" target="+a.Target)+(a.Cost==0?"":" cost="+a.Cost)+(a.TakeControl?" take-control":"");
        }
        // A reference witness for the documented Engage opening. It is a
        // candidate continuation through the SAME state transitions as the portfolio,
        // not an unconditional script or a new executor. Each root is still
        // constrained by the live legal offers and every modeled failure.
        // Source: https://game8.jp/yugioh-masterduel/424029
        private const int GuideOpeningLength=8;
        private static bool GuideOpeningEdge(RouteChoice a,int stage)
        {
            switch(stage)
            {
                case 0:return a.Id==CardId.Engage&&a.Search==CardId.HornetDrones;
                case 1:return a.Id==CardId.HornetDrones&&a.Type==ExecutorType.Activate;
                case 2:return a.Id==CardId.Kagari&&a.Type==ExecutorType.SpSummon&&a.Search==CardId.Engage&&a.FromGrave;
                case 3:return a.Id==CardId.Engage&&a.Search==CardId.Linkage;
                case 4:return a.Id==CardId.Hayate&&a.Type==ExecutorType.SpSummon;
                case 5:return a.Id==CardId.Linkage&&a.Fuel==CardId.Hayate&&a.Next==CardId.Zero&&a.Search==CardId.Engage&&!a.FromGrave;
                case 6:return a.Id==CardId.Engage&&a.Search==CardId.Lemnisgate;
                case 7:return a.Id==CardId.Lemnisgate&&a.Type==ExecutorType.SpellSet;
                default:return false;
            }
        }
        // Measured terminal resources, not points or a rating per card.
        // Unknown draws are deliberately not counted as known usable cards.
        private sealed class EndboardCost
        {
            public int Draws, KnownCards, Extra, Normal, Summons, InertSets, KeyReserve;
            public override string ToString()
            {return "opponentDraws="+Draws+" knownHandSet="+KnownCards+" extraLeft="+Extra+
                " normalLeft="+Normal+" specialSummonEvents="+Summons+" inertSets="+InertSets+" keyReserve="+KeyReserve;}
        }
        private int RouteKeyReserve(RouteState n)
        {
            // Count distinct useful resources, not copies; duplicates are
            // reserved only insofar as the projected line actually uses them.
            int starter=CountRecovery(n,true);
            int interaction=new[]{CardId.WidowAnchor,CardId.Crown,CardId.Droplet,CardId.Fallen,CardId.Lemnisgate,CardId.Crossout}
                .Count(id=>N(n.H,id)+N(n.B,id)>0);
            int engine=new[]{CardId.Engage,CardId.Linkage,CardId.HornetDrones}
                .Count(id=>N(n.H,id)+N(n.B,id)>0);
            return starter*4+engine*2+interaction;
        }
        private EndboardCost EndboardResources(RouteState n)
        {
            return new EndboardCost{Draws=n.EnemyDraws,KnownCards=n.H.Values.Sum()+n.B.Values.Sum(),
                Extra=n.E.Values.Sum(),Normal=n.Normal?1:0,Summons=n.SummonEvents,KeyReserve=RouteKeyReserve(n),
                InertSets=n.B.Where(x=>!RouteQuick(x.Key)||x.Key==CardId.Vision||x.Key==CardId.HornetDrones).Sum(x=>x.Value)};
        }
        // Search attack ordering and target assignments on public combat state.
        // No speculative battle-trigger resolutions or concealed stats.
        private static int RouteBaseAttack(int id)
        {
            if(id==CardId.Token)return 0;
            var c=YGOSharp.OCGWrapper.NamedCard.Get(id);
            return c==null?0:Math.Max(0,c.Attack);
        }
        private int RouteBorrowedAttack(RouteState n,int id)
        {
            var e=routeEnemies[-id-1];
            if(Bot.GetMonsters().Contains(e.Card))return Math.Max(0,e.Card.Attack);
            // Anchor negates the monster's field effect. Never project a
            // self-generated ATK boost from its pre-negation field value.
            return (n.AnchorMuted&(1<<(-id-1)))!=0?Math.Min(e.Attack,RouteBaseAttack(e.Card.Id)):e.Attack;
        }
        private int StaticBattleDamage(RouteState n)
        {
            var ids=n.Bodies.ToArray();
            int defenders=0;
            for(int i=0;i<routeEnemies.Count;i++)if(RouteLive(n,i)&&routeEnemies[i].Monster)defenders|=1<<i;
            var cache=new Dictionary<long,int>();
            Func<int,int,int> visit=null;
            visit=(used,remaining)=>{
                long key=((long)used<<32)|(uint)remaining;int best;
                if(cache.TryGetValue(key,out best))return best;
                best=0;
                for(int j=0;j<ids.Length;j++)
                {
                    int bit=1<<j;if((used&bit)!=0)continue;int id=ids[j];
                    int attack=id<0?RouteBorrowedAttack(n,id):id==CardId.Kagari?1500+n.Spells*100:
                        id==CardId.Zeke?1500+n.ZekeBoost:RouteBaseAttack(id);
                    if(id>0)attack+=N(n.BodyBonus,id);
                    if(id==CardId.Kagari&&n.DisabledBodies.Contains(id))attack=Math.Max(0,attack-n.Spells*100);
                    var actual=Bot.GetMonsters().FirstOrDefault(c=>id<0?c==routeEnemies[-id-1].Card:c.Id==id);
                    if(n.FaceDownBodies.Contains(id)||n.DefenseBodies.Contains(id)||actual!=null&&(actual.Attacked||crownProtected.Contains(actual)))continue;
                    if(actual!=null&&id!=CardId.Kagari&&id!=CardId.Zeke)attack=RouteSkyBody(id)?Math.Min(attack,Math.Max(0,actual.Attack)):Math.Max(0,actual.Attack);
                    if(attack<=0)continue;
                    if(remaining==0||id==CardId.Hayate&&!n.DisabledBodies.Contains(id)&&(actual==null||!actual.IsDisabled()))
                        best=Math.Max(best,attack+visit(used|bit,remaining));
                    for(int i=0;i<routeEnemies.Count;i++)
                    {
                        if((remaining&(1<<i))==0||(n.Protected&(1<<i))!=0)continue;
                        var e=routeEnemies[i];var c=e.Card;
                        int strength=RouteCombatStrength(n,i);
                        // Azalea can destroy a battle target before calculation.
                        // The spell banish is a cost; do not count battle damage
                        // or assume floating targets disappear without consequences.
                        if(id==CardId.Azalea&&!azaleaBattleSpent&&n.Spells>0&&!RouteGraveLocked(n)&&!n.DisabledBodies.Contains(id)&&
                            (actual==null||!actual.IsDisabled())&&c.IsFaceup()&&
                            !e.LeaveTrigger&&e.DestroyNonTarget&&!(n.OpeningAvailable&&e.Fusion))
                            best=Math.Max(best,visit(used|bit,remaining&~(1<<i)));
                        if(!c.IsFaceup()||BattleProtected(c)||attack<=strength)continue;
                        int damage=c.IsAttack()?Math.Max(0,attack-strength):0;
                        best=Math.Max(best,damage+visit(used|bit,remaining&~(1<<i)));
                    }
                }
                cache[key]=best;return best;
            };
            return visit(0,defenders);
        }
        private int RouteCombatStrength(RouteState n,int i)
        {
            var e=routeEnemies[i];var c=e.Card;
            int power=c.IsAttack()?e.Attack:Math.Max(0,c.Defense);
            if(c.IsFaceup()&&!EffectImmune(c,true))
            {
                int oldAura=routeInitialState!=null&&routeInitialState.Bodies.Contains(CardId.Shizuku)&&
                    !routeInitialState.DisabledBodies.Contains(CardId.Shizuku)&&!routeInitialState.FaceDownBodies.Contains(CardId.Shizuku)?routeInitialState.Spells*100:0;
                int newAura=n.Bodies.Contains(CardId.Shizuku)&&!n.DisabledBodies.Contains(CardId.Shizuku)&&
                    !n.FaceDownBodies.Contains(CardId.Shizuku)?n.Spells*100:0;
                power=Math.Max(0,power+oldAura-newAura);
            }
            if(c.IsAttack()&&(n.HalfAttack&(1<<i))!=0)power=(power+1)/2;
            return power+e.BattleBoost;
        }
        private bool RouteCanProjectBattle(RouteState n)
        {
            return Main1 && Duel.Turn>1 && (!IsIdlePrompt||Duel.MainPhase.CanBattlePhase) &&
                (n.Bodies.Count>0||Game8SetFuelReady(n)) &&
                n.Bodies.All(x=>x<0||RouteLinks.Contains(x)||x==CardId.Raye||x==CardId.Roze||x==CardId.Token) &&
                !RouteRedirect(n,false) && !RouteRedirect(n,true)&&!RouteSpellActivationBlocked(n)&&
                !RouteGraveLocked(n)&&!RouteAntiSpell(n)&&!RouteStandingSpell(n,61740673);
        }
        private static bool Game8SetFuelReady(RouteState n)
        {
            return n.Bodies.Count==0&&N(n.H,CardId.Linkage)+N(n.L,CardId.Linkage)>0&&
                (n.B.Any(x=>x.Key!=CardId.Linkage&&x.Value>0)||
                 N(n.B,CardId.Linkage)>N(n.L,CardId.Linkage));
        }
        private int ProjectedBattleDamage(RouteState n)
        {
            var finish=new FinishState {LP=n.LP,Spells=n.Spells,AzaleaSpent=azaleaBattleSpent,AmatsuSpent=amatsuBattleSpent,
                Links=DefaultCheckWhetherCardIdIsNegated(CardId.Linkage)?0:
                    (n.B.Values.Sum()<5?N(n.H,CardId.Linkage):0)+N(n.L,CardId.Linkage),
                GraveLinks=N(n.G,CardId.Linkage),DeckLinks=N(n.D,CardId.Linkage),
                DeckMillSpells=RouteSearches.Where(id=>RouteSkySpell(id)&&id!=CardId.Linkage).Sum(id=>N(n.D,id)),
                DeckMillRaye=N(n.D,CardId.Raye),DeckMillRoze=N(n.D,CardId.Roze),
                SpellFuel = n.B.Keys.All(RouteSpell),
                Fuel=n.B.Where(x=>x.Key!=CardId.Linkage).Sum(x=>x.Value)+
                    Math.Max(0,N(n.B,CardId.Linkage)-N(n.L,CardId.Linkage)),
                Tag=n.Tag&&!DefaultCheckWhetherCardIdIsNegated(CardId.Raye),
                Split=n.Split&&!DefaultCheckWhetherCardIdIsNegated(CardId.Zero),SplitBlocked=RouteGroupSummonBlocked(n),CanSearch=n.CanSearch,RayeGY=N(n.G,CardId.Raye)>0,
                RozeGY=N(n.G,CardId.Roze)>0,ZeroGY=N(n.G,CardId.Zero)>0,
                RayeAccess=N(n.D,CardId.Raye)+N(n.G,CardId.Raye)>0,
                RozeAccess=N(n.D,CardId.Roze)+N(n.G,CardId.Roze)>0,
                RozeHand=!n.RozeHandUsed&&!n.TyphonLocked&&!DefaultCheckWhetherCardIdIsNegated(CardId.Roze)&&N(n.H,CardId.Roze)>0};
            foreach(int id in FinishIds)if(RouteReady(n,id))finish.Mask|=FinishBit(id);
            for(int i=0;i<routeEnemies.Count;i++)if(RouteLive(n,i)&&routeEnemies[i].Monster)
            {
                var e=routeEnemies[i];var c=e.Card;
                AddFinishBlocker(finish,c,RouteCombatStrength(n,i),(n.Protected&(1<<i))==0&&e.DestroyNonTarget&&!(n.OpeningAvailable&&e.Fusion),
                    (n.Protected&(1<<i))==0&&!BattleProtected(c));
            }
            foreach(int id in n.Bodies)
            {
                // Use conservative base damage; do not invent Linkage boosts
                // or effects from hidden information in projected states.
                int atk=(id<0?RouteBorrowedAttack(n,id):id==CardId.Zeke?1500+n.ZekeBoost:RouteBaseAttack(id))+N(n.BodyBonus,id);
                var existing=Bot.GetMonsters().FirstOrDefault(c=>id<0?c==routeEnemies[-id-1].Card:c.Id==id);
                if(existing!=null)atk=Math.Min(atk,Math.Max(0,existing.Attack-(id==CardId.Kagari?Spells*100:0)));
                finish.Bodies.Add(new FinishBody{Id=id,Atk=atk,SkyAce=RouteSkyBody(id),DirectAllowed=id==CardId.Hayate,
                    DestructionProtected=existing!=null&&EffectDestructionProtected(existing),CanSacrifice=RouteSkyBody(id)&&!n.FaceDownBodies.Contains(id)&&(existing==null||!existing.IsShouldNotBeTarget()&&!existing.IsShouldNotBeMonsterTarget()),
                    Main=RouteMainBody(n,id),Kagari=id==CardId.Kagari&&!n.DisabledBodies.Contains(id),
                    BattleTradeSafe=(id==CardId.Raye||id==CardId.Roze)&&existing==null,
                    Attacked=n.FaceDownBodies.Contains(id)||n.DefenseBodies.Contains(id)||existing!=null&&(existing.Attacked||crownProtected.Contains(existing)),
                    Disabled=n.FaceDownBodies.Contains(id)||n.DisabledBodies.Contains(id)||existing!=null&&(existing.IsDisabled()||crownProtected.Contains(existing))});
            }
            var plan=FinishChoose(finish,FullBattleDepth);
            return plan.Damage;
        }
        // Retain only compact winning witnesses; replay against fresh state
        // and every newly modeled response before using a previous plan.
        private string PreparationKey(RouteChoice action)
        {
            return WitnessActionKey(action) + "|" + (action.Success == null ? "" : RouteKey(action.Success));
        }

        private string WitnessActionKey(RouteChoice a)
        {
            Func<int,string> body=id=>id>=0?id.ToString():(-id-1<routeEnemies.Count?
                "enemy:"+routeEnemies[-id-1].Card.Id+":"+routeEnemies[-id-1].Card.Sequence:"invalid");
            Func<int,string> target=i=>i>=0&&i<routeEnemies.Count?
                (routeEnemies[i].Card.IsFaceup() ? routeEnemies[i].Card.Id : routeEnemies[i].PublicSet) +
                    ":" + routeEnemies[i].Card.Sequence + ":" + routeEnemies[i].Card.Location : "-";
            return a.Type+":"+a.Id+":"+a.Source+":"+a.Search+":"+a.FromGrave+":"+a.Next+":"+a.Mode+
                ":"+a.TakeControl+":"+a.LockMonster+":"+a.Zone+":"+a.SplitSources+":"+a.Cost+":"+body(a.Fuel)+":"+a.SelfDestroy+":"+target(a.Target)+
                ":"+string.Join(",",(a.Materials??new int[0]).Select(body).OrderBy(x=>x))+
                ":"+string.Join(",",a.Recycle??new int[0])+":"+string.Join(",",(a.Bounce??new int[0]).Select(target).OrderBy(x=>x))+
                ":"+string.Join(",",(a.DropletCosts??new RouteCost[0]).Select(x=>body(x.Id)+"@"+x.Source).OrderBy(x=>x))+
                ":"+string.Join(",",(a.DropletTargets??new int[0]).Select(target).OrderBy(x=>x));
        }
        // Rebuild V1: goal-directed portfolio search with persistent, replayable plans.
        // The simulator remains a projection; native offers and actual selections are authoritative.
        private enum Strategy { Lethal, BreakBoard, Control, Recovery, Survival, Game8Control }
        private sealed class PlanNode
        {
            public RouteState State;
            public PlanNode Parent;
            public RouteChoice Move;
            public int Depth, Guide;
            public RouteChoice FirstMove;
            public double Rank, Value;
            public RouteGoal Goal;
        }
        private sealed class TurnPlan
        {
            public Strategy Strategy;
            public int Turn, Phase;
            public List<string> Steps=new List<string>();
            public RouteGoal Goal;
            public double Value, Fallback;
            public string ExpectedRoot, QuietBoard;
            public bool ResilienceChecked, OpeningContract;
            public List<RecoveryBranch> Branches=new List<RecoveryBranch>();
        }
        private sealed class RecoveryBranch
        {
            public int AtStep;
            public bool StressOnly;
            public string StateKey;
            public RouteGoal Goal;
            public double Value;
            public List<string> Steps=new List<string>();
        }
        private TurnPlan activePlan;
        private MainPhase rejectedPlanPrompt;
        private readonly HashSet<string> rejectedPlanSteps = new HashSet<string>();
        private readonly Dictionary<RouteChoice,TurnPlan> plannedRoots=new Dictionary<RouteChoice,TurnPlan>();
        private string lastRolloutPath="";
        private bool lastRolloutLethal;
        private bool UnderBoardPressure()
        {
            if (!Main1 || Duel.Turn <= 1 || Enemy.LifePoints < 6000 || Bot.GetMonsterCount() > 1)
                return false;
            int monsters = Enemy.GetMonsterCount();
            return monsters >= 4 && monsters + Enemy.GetSpells().Count() >= 7;
        }

        private Strategy SelectStrategy(RouteState n)
        {
            var f=Forecast(n);
            if (UnderBoardPressure())
                return f.CanSurviveVisible ? Strategy.BreakBoard : Strategy.Survival;
            if(Main1&&Duel.Turn>1&&n.LP>0)return Strategy.Lethal;
            if(!f.CanSurviveVisible)return Strategy.Survival;
            if(routeEnemies.Where((e,i)=>RouteActive(n,i)).Any(e=>e.Counter||e.MonsterCounter||e.SearchLock||e.GroupSummonLock||e.RedirectAll||e.RedirectMonster))
                return Strategy.BreakBoard;
            if(f.Recovery==0&&!HasIndependentStarter(n)&&!n.Bodies.Any(RouteSkyBody))return Strategy.Recovery;
            return Strategy.Control;
        }
        // Goal flags describe a single terminal state, not an intersection across branches.
        private RouteGoal TerminalGoal(RouteState n,bool project)
        {
            return GoalProof(RouteValue(n).Objectives | BattleObjectives(n, project));
        }

        private RouteObjective BattleObjectives(RouteState n, bool project)
        {
            var goals = RouteObjective.None;
            if(!Main1||Duel.Turn<=1||IsIdlePrompt&&!Duel.MainPhase.CanBattlePhase||
                (n.Bodies.Count==0&&!Game8SetFuelReady(n))||BeforeBattleTrigger(n))return goals;
            bool leave=routeEnemies.Where((e,i)=>RouteLive(n,i)&&e.Monster&&e.LeaveTrigger&&!e.Card.IsCode(44146295)).Any();
            int damage=leave?n.Bodies.Count(id=>id==CardId.Hayate&&!n.DisabledBodies.Contains(id)&&!n.DefenseBodies.Contains(id)&&!n.FaceDownBodies.Contains(id))*1500:StaticBattleDamage(n);
            int direct=damage;
            if(project&&!leave&&damage<n.LP&&RouteCanProjectBattle(n))
                damage=Math.Max(damage,ProjectedBattleDamage(n));
            if(damage>=n.LP)
            {
                goals|=RouteObjective.ContestedWin;
                if(direct>=n.LP&&!leave&&n.PendingEnemyTrigger==0&&CounterReserve(n)==0&&!routeEnemies.Where((e,i)=>RouteLive(n,i)).Any(e=>e.UnknownEffect||e.Card.IsFacedown()||e.ReturningRule||e.QuickReplacement||e.QuickRemoval||e.QuickFusion))
                    goals|=RouteObjective.Win;
            }
            return goals;
        }
        // Preserve verified battle witnesses independently of control rank.
        private bool ProveBattleNode(PlanNode node, Strategy strategy)
        {
            if (node == null || BeforeBattleTrigger(node.State))
                return false;
            var battle = BattleObjectives(node.State, true);
            if (battle == RouteObjective.None)
                return false;
            var goal = GoalProof(RouteValue(node.State).Objectives | battle);
            node.Goal = goal;
            node.Value = TerminalValue(node.State, goal, strategy) - node.Depth * 4;
            node.Rank = node.Value + SearchPotential(node.State, strategy) + node.Guide * 35;
            return true;
        }
        private double TerminalValue(RouteState n,RouteGoal goal,Strategy strategy)
        {
            if(HasObjective(goal,RouteObjective.Win))return 100000;
            if(HasObjective(goal,RouteObjective.ContestedWin))return 70000;
            var f=Forecast(n);
            int ownLinks=n.Bodies.Count(id=>id>0&&RouteLinks.Contains(id)&&!n.DisabledBodies.Contains(id));
            int activeCounters=0,removed=0;
            for(int i=0;i<routeEnemies.Count;i++)
            {
                var e=routeEnemies[i];
                if(RouteActive(n,i)&&(e.Counter||e.MonsterCounter)&&((n.Counters|n.MonsterCounters)&(1<<i))!=0)activeCounters++;
                if(!e.GraveReviveCandidate&&RoutePermanentlyGone(n,i)&&(e.Monster||e.Counter||e.SearchLock||e.GroupSummonLock))removed++;
            }
            // Control is live answers and follow-up, not raw monster count.
            double v=(f.CanSurviveVisible?500:-850)-f.UnansweredKnown*85+
                f.Interruptions*110-f.EndPhaseAccess*45+f.Recovery*100+f.RecoveryWithoutBoard*45+
                RouteControlSetup(n)*95+RouteKeyReserve(n)*13+
                (n.H.Values.Sum()+n.B.Values.Sum())*12+n.E.Values.Sum()*9+
                (n.Normal?12:0)+Math.Min(n.DrawCredit,2)*30+
                Math.Min(n.Spells,3)*12-activeCounters*95+removed*65-
                f.EndPhasePressure/80.0-n.EnemyDraws*90;
            if (HasObjective(goal, RouteObjective.OpenWindow))
            {
                v += 240 * SuppressedDisruptions(n);
                for (int i = 0; i < routeEnemies.Count; i++)
                    if ((n.HalfAttack & (1 << i)) != 0 && RouteLive(n, i))
                        v += routeEnemies[i].Attack / 80.0;
            }
            if(strategy==Strategy.BreakBoard||strategy==Strategy.Lethal)v+=removed*50-activeCounters*50;
            if(strategy==Strategy.Survival&&!f.CanSurviveVisible)v-=700;
            if(strategy==Strategy.Recovery)v+=f.Recovery*60;
            if(!RouteOpen(n))v-=75;
            if(n.SpentProtectedFuel)v-=240;
            if(n.PendingEnemyTrigger!=0)v-=450;
            if(RouteHasUnspentBorrowedBody(n))v-=220;
            if(ownLinks>0&&f.Recovery==0&&f.Interruptions==0)v-=100;
            if(n.PendingRayeRevive||n.PendingRozeHand||n.PendingRozeGrave||n.PendingLemnisgateLink)v-=25;
            return v;
        }
        private double SearchPotential(RouteState n,Strategy s)
        {
            double v=0;
            if(n.Bodies.Any(id=>id==CardId.Raye||id==CardId.Roze||id==CardId.Token))v+=85;
            if(RouteOpen(n)&&RouteHas(n,CardId.Engage)&&n.CanSearch)v+=100;
            if(RouteReady(n,CardId.Zero)&&n.Bodies.Count>0)v+=55;
            if(RouteReady(n,CardId.Kagari)&&N(n.G,CardId.Engage)>0)v+=70;
            if(s==Strategy.Lethal&&Main1)v+=Math.Min(n.LP,StaticBattleDamage(n))/20.0;
            return v;
        }
        // Resolve a draw before evaluating the next hand. Unknown draws are
        // neither search targets nor evidence of lethal. An otherwise dead
        // hand should not dominate the draw just because it retains more IDs.
        private int StarterDrawPriority(RouteState before, RouteChoice move)
        {
            if (move == null || move.Type != ExecutorType.Activate || move.Success == null ||
                move.Success.DrawCredit <= before.DrawCredit || !before.CanDraw || !Main1 ||
                before.Bodies.Count != 0 || HasIndependentStarter(before) || CountRecovery(before, true) != 0 ||
                RouteEffectAvailable(before, CardId.Linkage) && before.B.Count > 0)
                return 0;
            if (move.Id == CardId.Talent && move.Mode == 1)
                return 5;
            if (move.Id == CardId.Vision && move.Cost != 0)
            {
                // Keep a live response. Lemnisgate without a recycle pair is
                // useful in the grave and cannot currently answer a threat.
                if (CanSpendRouteCard(before, move.Cost) ||
                    move.Cost == CardId.Lemnisgate && RouteLemnisgatePairs(before, false) == 0)
                    return 4;
                return 1;
            }
            if (move.Id == CardId.Upstart)
                return 3;
            return move.Id == CardId.PotOfDesires ? 2 : 0;
        }

        private PlanNode MakePlanNode(RouteState state,PlanNode parent,RouteChoice action,Strategy strategy,int guide,bool project)
        {
            var g=TerminalGoal(state,project);
            if (parent != null && parent.Depth == 0 && StarterDrawPriority(parent.State, action) > 0)
                g.Objectives |= RouteObjective.DigForStarter;
            var node=new PlanNode{State=state,Parent=parent,Move=action,Depth=parent==null?0:parent.Depth+1,Guide=guide,Goal=g};
            node.FirstMove=parent==null?null:parent.FirstMove??action;
            node.Value=TerminalValue(state,g,strategy)-node.Depth*4;
            node.Rank=node.Value+SearchPotential(state,strategy)+guide*35;
            return node;
        }
        private static List<PlanNode> PlanPath(PlanNode n)
        {
            var p=new List<PlanNode>();
            for(;n!=null&&n.Move!=null;n=n.Parent)p.Add(n);
            p.Reverse();return p;
        }
        // Reference routes are preference hints only; every step uses the same action model.
        private int GuideAdvance(PlanNode node,RouteChoice a)
        {
            int stage=node.Guide;
            if(Duel.Turn==1&&stage<GuideOpeningLength&&GuideOpeningEdge(a,stage))return stage+1;
            return stage;
        }
        // Compare terminal goal contracts before heuristic scores. Existing
        // scores remain exploration tie breakers, not cross-goal proof.
        private bool BetterTerminal(PlanNode candidate,PlanNode held)
        {
            if(candidate==null)return false;
            if(held==null)return true;
            if(ProvesEarlierGoal(candidate.Goal,held.Goal))return true;
            if(ProvesEarlierGoal(held.Goal,candidate.Goal))return false;
            var a=candidate.State;var b=held.State;
            if(a.EnemyDraws!=b.EnemyDraws)return a.EnemyDraws<b.EnemyDraws;
            if(a.SpentProtectedFuel!=b.SpentProtectedFuel)return !a.SpentProtectedFuel;
            // A real retained resource dominates only if no other listed
            // resource is lost. Do not assign a fixed price to each card.
            int ah=a.H.Values.Sum()+a.B.Values.Sum(),bh=b.H.Values.Sum()+b.B.Values.Sum();
            int ae=a.E.Values.Sum(),be=b.E.Values.Sum();
            int ar=CountRecovery(a,true),br=CountRecovery(b,true);
            int ac=FallenFutureAccess(a),bc=FallenFutureAccess(b);
            bool ad=ah>=bh&&ae>=be&&ar>=br&&ac>=bc&&(!b.Normal||a.Normal)&&a.SummonEvents<=b.SummonEvents;
            bool bd=bh>=ah&&be>=ae&&br>=ar&&bc>=ac&&(!a.Normal||b.Normal)&&b.SummonEvents<=a.SummonEvents;
            if(ad!=bd)return ad;
            return candidate.Value>held.Value;
        }
        private int FallenFutureAccess(RouteState n)
        {
            // Count copies reachable in the next cycle, not an arbitrary
            // card score. Pending EP add/set is a legal, conditional transition.
            int live=N(n.H,CardId.Fallen)+N(n.B,CardId.Fallen);
            if(n.AlbionSent&&N(n.G,CardId.Albion)>0&&N(n.D,CardId.Fallen)>0&&n.DeckRemaining>0&&
                !RouteGraveLocked(n)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Albion)&&
                (n.CanSearch||n.B.Values.Sum()<5))live++;
            bool canDestroy=N(n.E,CardId.Albion)+N(n.E,CardId.Ecclesia)>0&&!RouteRedirect(n,true);
            bool canRevive=N(n.G,CardId.Ecclesia)>0&&!RouteGraveLocked(n)&&!RouteRedirect(n,true)&&
                (N(n.G,CardId.Raye)+N(n.G,CardId.Roze)>0||
                 routeEnemies.Where((e,i)=>e.GraveReviveCandidate&&(n.EnemyGraveTaken&(1<<i))==0).Any());
            bool canRecycle=N(n.G,CardId.Ecclesia)>0&&N(n.G,CardId.Albion)+N(n.R,CardId.Albion)>0&&
                !RouteGraveLocked(n)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Ecclesia);
            return (canDestroy||canRevive||canRecycle)?live:0;
        }
        private string DiversityKey(PlanNode n)
        {
            var first=n.FirstMove;
            return (first==null?"stop":first.Type+":"+first.Id+":"+first.Search+":"+first.Cost+":"+first.Target+":"+first.Mode)+
                "|"+string.Join(",",n.State.Bodies.OrderBy(x=>x))+"|"+n.State.Mask+
                "|"+n.State.Removed+":"+n.State.Muted+":"+n.State.AlbionSent+":"+
                N(n.State.G,CardId.Ecclesia)+":"+N(n.State.G,CardId.Albion);
        }
        private List<PlanNode> DiverseFrontier(IEnumerable<PlanNode> candidates,int width,bool guided,Strategy strategy)
        {
            var sorted=candidates.OrderByDescending(n=>guided?n.Rank:n.Value+SearchPotential(n.State,strategy)*0.5).ToList();
            var result=new List<PlanNode>();var used=new HashSet<PlanNode>();var counts=new Dictionary<string,int>();
            // Independent frontiers within the same bounded beam. Allocate
            // by round robin, not by adding new weights to a shared score.
            // The remaining beam slots still use the established RDA-style
            // guided order for the heuristic portfolio.
            var lanes=new List<List<PlanNode>>();
            if(Main1&&Duel.Turn>1)
                lanes.Add(sorted.Where(n=>RouteCanProjectBattle(n.State)).OrderByDescending(n=>HasObjective(n.Goal,RouteObjective.Win|RouteObjective.ContestedWin))
                    .ThenByDescending(n=>n.State.Tag&&n.State.Bodies.Contains(CardId.Raye))
                    .ThenByDescending(n=>N(n.State.H,CardId.Linkage)+N(n.State.L,CardId.Linkage))
                    .ThenByDescending(n=>n.State.Bodies.Count).ToList());
            lanes.Add(sorted.OrderByDescending(n=>HasObjective(n.Goal,RouteObjective.ClearBoard|RouteObjective.ClearThreat|RouteObjective.Stabilize))
                .ThenBy(n=>CounterReserve(n.State)).ThenByDescending(n=>routeEnemies.Where((e,i)=>e.Monster&&!e.GraveReviveCandidate&&RoutePermanentlyGone(n.State,i)).Count()).ToList());
            lanes.Add(sorted.OrderByDescending(n=>CountRecovery(n.State,false)).ThenByDescending(n=>CountRecovery(n.State,true)).ToList());
            lanes.Add(sorted.Where(n=>FallenFutureAccess(n.State)>0||N(n.State.G,CardId.Ecclesia)>0||n.State.AlbionSent)
                .OrderByDescending(n=>FallenFutureAccess(n.State)).ThenByDescending(n=>n.State.AlbionSent)
                .ThenByDescending(n=>N(n.State.E,CardId.Albion)+N(n.State.E,CardId.Ecclesia)).ToList());
            lanes.Add(sorted.OrderByDescending(n=>HasObjective(n.Goal,RouteObjective.PreparedControl|RouteObjective.CoverKnown|RouteObjective.Control))
                .ThenByDescending(n=>RouteControlSetup(n.State)).ToList());
            var offsets=new int[lanes.Count];
            int laneBudget=Math.Max(1,width/2);
            while(result.Count<laneBudget)
            {
                bool added=false;
                for(int j=0;j<lanes.Count&&result.Count<laneBudget;j++)
                {
                    while(offsets[j]<lanes[j].Count)
                    {
                        var n=lanes[j][offsets[j]++];
                        if(used.Contains(n))continue;
                        string key=DiversityKey(n);int count;counts.TryGetValue(key,out count);
                        if(count>=2)continue;
                        counts[key]=count+1;result.Add(n);used.Add(n);added=true;break;
                    }
                }
                if(!added)break;
            }
            foreach(var n in sorted)
            {
                if(result.Count>=width)break;
                if(used.Contains(n))continue;
                string key=DiversityKey(n);int count;counts.TryGetValue(key,out count);
                if(count>=3)continue;
                result.Add(n);used.Add(n);counts[key]=count+1;
            }
            foreach(var n in sorted)
            {
                if(result.Count>=width)break;
                if(used.Add(n))result.Add(n);
            }
            return result;
        }
        private bool PortfolioFull()
        {
            if (SearchExpired())
                return true;
            if(searchBudget.Nodes>=RouteNodeLimit||searchBudget.Edges>=RouteEdgeLimit)
            {searchBudget.Limited=true;return true;}
            return false;
        }
        // Fit legal opening routes as complete candidate lines before ordinary beam expansion.
        // A missing card, material, zone or effect means that branch of the book simply fails.
        // REASON LEARN SS-RL-054: on an uninterrupted first turn the Game8
        // Zero + Lemnisgate line is a GOAP terminal contract, not a beam bonus.
        // Preserve the normal summon and pilots; spend exactly the necessary
        // Links. Unknown draw results are conditional and must be resnapshotted.
        private static int Game8OpeningTier(RouteState n)
        {
            if(n.Bodies.Count!=1||!n.Bodies.Contains(CardId.Zero)||!RouteOpen(n)||
                n.DisabledBodies.Contains(CardId.Zero)||n.FaceDownBodies.Contains(CardId.Zero)||
                N(n.B,CardId.Lemnisgate)==0||N(n.G,CardId.Kagari)==0||N(n.G,CardId.Hayate)==0||
                n.G.Where(p=>RouteSkySpell(p.Key)).Sum(p=>p.Value)<3||n.Spells<3)return 0;
            if(RouteZeroReadyNextTurn(n)&&RouteLemnisgatePairs(n,true)>=3)return 2;
            // A draw can hide the last copy of a pilot from a lower-bound
            // inventory. Never report this tier as a guaranteed split.
            return n.UnknownDeckMoves>0?1:0;
        }
        private static bool OpeningDrawPressure(RouteState n)
        {return !n.EnemyDrawLocked&&(n.MaxxActive||n.FuwalosActive>0);}
        private bool Game8Policy(RouteState n)
        {
            return Main1&&Duel.Turn==1&&!OpeningDrawPressure(n)&&
                !routeEnemies.Where((e,i)=>RouteLive(n,i)).Any()&&
                !RouteGraveLocked(n)&&!RouteAntiSpell(n)&&!RouteRedirect(n,true)&&!RouteRedirect(n,false)&&
                !RouteSpellActivationBlocked(n)&&!RouteStandingSpell(n,61740673)&&!RouteGroupSummonBlocked(n)&&
                !n.TyphonLocked&&!n.LingeringSearchLock;
        }
        private static int Game8SearchTarget(RouteState n,int step)
        {
            if(step==0&&N(n.H,CardId.HornetDrones)+N(n.L,CardId.HornetDrones)==0)
                return CardId.HornetDrones;
            if(step==6&&N(n.H,CardId.Lemnisgate)+N(n.B,CardId.Lemnisgate)==0)
                return CardId.Lemnisgate;
            foreach(int id in new[]{CardId.Linkage,CardId.WidowAnchor,CardId.Lemnisgate})
                if(N(n.D,id)>0&&N(n.H,id)+N(n.B,id)==0)return id;
            // All required pieces already held: take concrete follow-up,
            // rather than spending another link to make the same board.
            return new[]{CardId.WidowAnchor,CardId.Linkage,CardId.Lemnisgate,CardId.Raye,CardId.Roze}
                .FirstOrDefault(id=>N(n.D,id)>0);
        }
        private static bool Game8OpeningStep(RouteState before,RouteChoice a,int step)
        {
            bool activate=a.Type==ExecutorType.Activate;
            bool summon=a.Type==ExecutorType.SpSummon;
            switch(step)
            {
                case 0:return activate&&a.Id==CardId.Engage&&a.Search==Game8SearchTarget(before,0);
                case 1:return activate&&a.Id==CardId.HornetDrones;
                case 2:return summon&&a.Id==CardId.Kagari&&a.Search==CardId.Engage&&a.FromGrave&&
                    a.Materials!=null&&a.Materials.Length==1&&a.Materials[0]==CardId.Token;
                case 3:return activate&&a.Id==CardId.Engage&&a.Search==Game8SearchTarget(before,3);
                case 4:return summon&&a.Id==CardId.Hayate&&a.Materials!=null&&a.Materials.Length==1&&a.Materials[0]==CardId.Kagari;
                case 5:return activate&&a.Id==CardId.Linkage&&a.Fuel==CardId.Hayate&&a.Next==CardId.Zero&&
                    a.Search==CardId.Engage&&!a.FromGrave;
                case 6:return activate&&a.Id==CardId.Engage&&a.Search==Game8SearchTarget(before,6);
                case 7:return a.Type==ExecutorType.SpellSet&&a.Id==CardId.Lemnisgate;
                case 8:return a.Type==ExecutorType.SpellSet&&a.Id==CardId.WidowAnchor;
                default:return false;
            }
        }
        private static int Game8OpeningStage(RouteState n)
        {
            if(n.Bodies.Count==1&&n.Bodies[0]==CardId.Zero&&N(n.G,CardId.Kagari)>0&&N(n.G,CardId.Hayate)>0)
            {
                if(N(n.B,CardId.Lemnisgate)>0)return 8;
                if(N(n.H,CardId.Engage)+N(n.L,CardId.Engage)>0&&N(n.G,CardId.Engage)<2)return 6;
                if(N(n.H,CardId.Lemnisgate)>0&&n.Spells>=3)return 7;
                return 6;
            }
            if(n.Bodies.Count==1&&n.Bodies[0]==CardId.Hayate&&N(n.G,CardId.Kagari)>0)return 5;
            if(n.Bodies.Count==1&&n.Bodies[0]==CardId.Kagari)
                return N(n.H,CardId.Engage)>0&&N(n.G,CardId.Engage)==0?3:4;
            if(n.Bodies.Count==1&&n.Bodies[0]==CardId.Token)return 2;
            if(n.Bodies.Count==0)return RouteHas(n,CardId.HornetDrones)&&N(n.G,CardId.Engage)>0?1:0;
            return -1;
        }
        private static bool Game8PreservesOpeningResources(RouteState start,RouteState end)
        {
            return (!start.Normal||end.Normal)&&(!start.Tag||end.Tag)&&
                N(end.H,CardId.Raye)>=N(start.H,CardId.Raye)&&N(end.H,CardId.Roze)>=N(start.H,CardId.Roze)&&
                N(end.E,CardId.Shizuku)>=N(start.E,CardId.Shizuku)&&
                N(end.E,CardId.Amatsu)>=N(start.E,CardId.Amatsu)&&
                N(end.E,CardId.Camellia)>=N(start.E,CardId.Camellia)&&
                N(end.E,CardId.Zeke)>=N(start.E,CardId.Zeke);
        }
        private PlanNode FitGame8Opening(RouteState start,List<RouteChoice> roots,Strategy strategy)
        {
            int stage=Game8OpeningStage(start);
            if(stage<0||!Game8Policy(start))return null;
            var frontier=new List<PlanNode>{MakePlanNode(start,null,null,strategy,0,false)};
            for(int step=stage;step<=8;step++)
            {
                var next=new List<PlanNode>();
                foreach(var parent in frontier)
                {
                    var state=parent.State;
                    // Already held Lemnisgate need not be searched a second
                    // time, but do use Engage for a legal additional answer.
                    if(step==6&&(N(state.H,CardId.Lemnisgate)+N(state.B,CardId.Lemnisgate)>0)&&
                        Game8SearchTarget(state,6)==0)
                    {next.Add(parent);continue;}
                    if(step==7&&N(state.B,CardId.Lemnisgate)>0||step==8&&
                        (N(state.H,CardId.WidowAnchor)==0||N(state.B,CardId.WidowAnchor)>0))
                    {next.Add(parent);continue;}
                    if(PortfolioFull())return null;
                    searchBudget.Nodes++;
                    foreach(var a in parent.Depth==0?(IEnumerable<RouteChoice>)roots:RouteEdges(state))
                    {
                        if(PortfolioFull())return null;
                        if(a.Success==null||!Game8OpeningStep(state,a,step))continue;
                        searchBudget.Edges++;
                        next.Add(MakePlanNode(a.Success,parent,a,strategy,step+1,false));
                    }
                }
                if(next.Count==0)return null; // never promote an incomplete book prefix
                frontier=next.GroupBy(x=>RouteKey(x.State)).Select(g=>g.OrderBy(x=>x.Depth).First())
                    .OrderByDescending(x=>Game8OpeningTier(x.State)).ThenByDescending(x=>x.State.E.Values.Sum())
                    .ThenByDescending(x=>x.Value).Take(8).ToList();
            }
            return frontier.Where(n=>Game8OpeningTier(n.State)>0&&Game8PreservesOpeningResources(start,n.State))
                .OrderByDescending(n=>Game8OpeningTier(n.State)).ThenByDescending(n=>N(n.State.B,CardId.WidowAnchor))
                .ThenByDescending(n=>n.State.E.Values.Sum()).ThenBy(n=>n.Depth).FirstOrDefault();
        }
        // Public interactions can require comparing a contested battle line
        // with the portfolio even after the damage simulation succeeds.
        private bool ReferenceBattleSafe(RouteState n)
        {
            return !OpeningDrawPressure(n)&&!n.TyphonLocked&&n.PendingEnemyTrigger==0&&
                !routeEnemies.Where((e,i)=>RouteActive(n,i)&&!e.GraveReviveCandidate)
                    .Any(e=>e.Counter||e.MonsterCounter||e.TrapCounter||e.SearchLock||e.ReturningRule||
                        e.QuickRemoval||e.QuickReplacement||e.QuickFusion||e.LeaveTrigger||
                        e.Card.IsFacedown()||LiveDisruptor(e.Card)||ActiveRuleThreat(e.Card))&&
                !routePublicDroll&&!routePublicMaxx&&!routePublicFuwalos&&
                (routeHandCounters==null||routeHandCounters.Count==0);
        }
        private PlanNode FindLethalPreparation(RouteState start, List<RouteChoice> roots, Strategy strategy)
        {
            return SearchForLethal(start, roots, strategy, new Dictionary<RouteChoice, PlanNode>());
        }

        // One traversal ranks control and tests battle on the same nodes.
        // Mark on admission before scoring. Keep the first real witness with
        // its original costs, targets and prompt identity. Nothing survives a
        // change to the legal roots or to the observed state.
        private PlanNode SearchForLethal(RouteState start, List<RouteChoice> roots, Strategy strategy,
            Dictionary<RouteChoice, PlanNode> best, PlanNode origin = null)
        {
            if (!Main1 || Duel.Turn <= 1 || (IsIdlePrompt && !Duel.MainPhase.CanBattlePhase) ||
                roots.Count == 0)
                return null;

            if (origin == null)
                origin = MakePlanNode(start, null, null, strategy, 0, false);
            var ordered = roots.Where(a => a.Success != null)
                .OrderByDescending(a => a.Success.Removed != start.Removed)
                .ThenByDescending(a => a.Type == ExecutorType.Summon && a.Id == CardId.Raye)
                .ThenByDescending(a => a.Type == ExecutorType.SpellSet && a.Id == CardId.Upstart && SetForAmatsu(start))
                .ThenByDescending(a => a.Type == ExecutorType.SpellSet && Game8SetFuelReady(a.Success))
                .ThenByDescending(a => CanSpendRouteCard(start, a.Id));
            var seen = new PreparationSet();
            seen.Add(start);
            var frontier = new List<PlanNode> { origin };
            var deferred = new Stack<PlanNode>();
            const int batch = 64;
            while (frontier.Count > 0 && !SearchExpired())
            {
                var next = new List<PlanNode>();
                foreach (var parent in frontier)
                {
                    if (SearchExpired())
                        break;
                    if (parent != origin)
                        searchBudget.ExpandedPreparations++;
                    var edges = parent == origin ? (IEnumerable<RouteChoice>)ordered : RouteEdges(parent.State);
                    foreach (var edge in edges)
                    {
                        if (SearchExpired())
                            break;
                        if (edge.Success == null || !FollowsSet(parent, edge))
                            continue;
                        if (!seen.Add(edge.Success))
                        {
                            if (parent == origin)
                                best.Remove(edge);
                            searchBudget.DuplicatePreparations++;
                            continue;
                        }
                        searchBudget.Preparations++;
                        SearchProgress(parent.Depth + 1);
                        PlanNode node;
                        if (parent != origin || !best.TryGetValue(edge, out node))
                            node = MakePlanNode(edge.Success, parent, edge, strategy, 0, true);
                        else if (RouteCanProjectBattle(node.State))
                            ProveBattleNode(node, strategy);
                        PlanNode previous;
                        if (!best.TryGetValue(node.FirstMove, out previous) || BetterTerminal(node, previous))
                            best[node.FirstMove] = node;
                        // A pending immediate trigger needs a real resolution.
                        if (BeforeBattleTrigger(node.State))
                            continue;
                        if (HasObjective(node.Goal, RouteObjective.Win | RouteObjective.ContestedWin))
                        {
                            if (IsIdlePrompt && node.FirstMove.ImmediateRecovery == null && !SearchExpired())
                                PrepareImmediateRecovery(start, new List<RouteChoice> { node.FirstMove }, strategy);
                            Audit("OTK search witness depth=" + node.Depth + " preparations=" + searchBudget.Preparations);
                            return node;
                        }
                        next.Add(node);
                    }
                }
                if (SearchExpired())
                    break;
                // Keep all immediate scores even if recovery work is interrupted.
                if (frontier[0] == origin && IsIdlePrompt)
                    PrepareImmediateRecovery(start, searchBudget.SampledPayments
                        ? next.OrderByDescending(n => n.Move.LockMonster && HasObjective(n.Goal, RouteObjective.OpenWindow))
                            .ThenByDescending(n => n.Value).Take(3).Select(n => n.Move).ToList()
                        : roots, strategy);
                // Cover short preparations in breadth order. On larger boards,
                // descend in batches so we can release finished subtrees instead
                // of retaining an entire deep layer of mutable duel states.
                if (frontier[0].Depth < 3)
                {
                    frontier = next;
                    continue;
                }
                foreach (var node in next.OrderBy(n => n.Rank))
                    deferred.Push(node);
                frontier.Clear();
                while (deferred.Count > 0 && frontier.Count < batch)
                    frontier.Add(deferred.Pop());
            }
            Audit("OTK search " + (SearchExpired() ? "incomplete; deadline reached" :
                searchBudget.SampledPayments ? "incomplete; sampled Droplet payments" : "model exhausted") +
                " preparations=" + searchBudget.Preparations + " duplicates=" + searchBudget.DuplicatePreparations);
            return null;
        }

        private Dictionary<RouteChoice,PlanNode> FitOpeningBook(RouteState start,List<RouteChoice> roots,Strategy strategy)
        {
            var best=new Dictionary<RouteChoice,PlanNode>();
            if(Duel.Turn!=1)return best;
            Func<RouteChoice,bool> normal=a=>a.Type==ExecutorType.Summon&&
                (a.Id==CardId.Raye||a.Id==CardId.Roze);
            Func<RouteChoice,bool> link1=a=>a.Type==ExecutorType.SpSummon&&
                (a.Id==CardId.Kagari||a.Id==CardId.Hayate||a.Id==CardId.Shizuku);
            Func<RouteChoice,bool> zero=a=>a.Type==ExecutorType.SpSummon&&a.Id==CardId.Zero;
            Func<RouteChoice,bool> linkage=a=>a.Id==CardId.Linkage&&a.Type==ExecutorType.Activate&&a.Next==CardId.Zero;
            Func<RouteChoice,bool> set=a=>a.Type==ExecutorType.SpellSet&&a.Id==CardId.Lemnisgate;
            Func<RouteChoice,bool> engage=a=>a.Id==CardId.Engage&&a.Search==CardId.Lemnisgate;
            Func<RouteChoice,bool> drones=a=>a.Id==CardId.HornetDrones&&a.Type==ExecutorType.Activate;
            Func<RouteChoice,bool> roze=a=>a.Id==CardId.Roze&&a.Type==ExecutorType.Activate&&a.Source==CardLocation.Hand;
            Func<RouteChoice,bool> rota=a=>a.Id==CardId.Rota&&a.Type==ExecutorType.Activate;
            var standard=Enumerable.Range(0,GuideOpeningLength).Select(i=>(Func<RouteChoice,bool>)(a=>GuideOpeningEdge(a,i))).ToArray();
            var templates=new[]{standard,new[]{normal,link1,linkage,engage,set},new[]{normal,roze,zero,engage,set},
                new[]{drones,link1,linkage,engage,set},new[]{rota,normal,link1,linkage,engage,set},
                new[]{normal,roze,zero,set},new[]{normal,link1},new[]{drones,link1},new[]{linkage,engage,set}};
            var origin=MakePlanNode(start,null,null,strategy,0,false);
            foreach(var route in templates)
            {
                if(PortfolioFull())break;
                // Permit legal suffixes when opening pieces have already resolved.
                for(int offset=0;offset<route.Length&&!PortfolioFull();offset++)
                {
                    var frontier=new List<PlanNode>{origin};
                    for(int stage=offset;stage<route.Length&&frontier.Count>0&&!PortfolioFull();stage++)
                    {
                        var next=new List<PlanNode>();
                        foreach(var parent in frontier)
                        {
                            if(PortfolioFull())break;
                            searchBudget.Nodes++;
                            foreach(var a in parent.Depth==0?(IEnumerable<RouteChoice>)roots:RouteEdges(parent.State))
                            {
                                if(PortfolioFull())break;
                                if(a.Success==null||!FollowsSet(parent, a)||!route[stage](a))continue;
                                searchBudget.Edges++;
                                var node=MakePlanNode(a.Success,parent,a,strategy,stage+1,false);
                                PlanNode previous;
                                if(!best.TryGetValue(node.FirstMove,out previous)||node.Value>previous.Value)
                                    best[node.FirstMove]=node;
                                next.Add(node);
                            }
                        }
                        frontier=next.OrderByDescending(n=>n.Rank).Take(6).ToList();
                    }
                }
            }
            return best;
        }
        private Dictionary<RouteChoice,PlanNode> SearchPortfolio(RouteState start,List<RouteChoice> roots,Strategy strategy,int depth,int width,bool guidedOnly)
        {
            var origin=MakePlanNode(start,null,null,strategy,0,false);
            var best=new Dictionary<RouteChoice,PlanNode>();
            var frontier=new List<PlanNode>();
            var seen = new PreparationSet();
            seen.Add(start);
            // Preserve each native offer for dispatch, expand a common result once.
            foreach(var a in roots)
            {
                if (SearchExpired())
                    break;
                if(a.Success==null)continue;
                var child=MakePlanNode(a.Success,origin,a,strategy,GuideAdvance(origin,a),false);
                best[a] = child;
                if (seen.Add(a.Success))
                    frontier.Add(child);
            }
            // Probe immediate preparations and intermediate states BEFORE
            // control ranking can discard them. Keep distinct native roots.
            bool battleGoal=Main1&&Duel.Turn>1;
            var battleSeen = new HashSet<PlanNode>();
            int battleProbes=0;
            Action<IEnumerable<PlanNode>,int> probe=(nodes,limit)=>{
                if(!battleGoal)return;
                foreach(var node in nodes.Where(x=>RouteCanProjectBattle(x.State))
                    .OrderByDescending(x=>x.Rank-x.Value-x.Guide*35+
                        (x.State.Tag&&x.State.Bodies.Contains(CardId.Raye)?175:0)+
                        (N(x.State.H,CardId.Linkage)+N(x.State.L,CardId.Linkage))*80)
                    .GroupBy(x=>DiversityKey(x)).Select(g=>g.First()))
                {
                    if(limit<=0||battleProbes>=32||PortfolioFull())break;
                    if (!battleSeen.Add(node)) continue;
                    limit--;battleProbes++;
                    if(ProveBattleNode(node,strategy)&&BetterTerminal(node,best[node.FirstMove]))
                        best[node.FirstMove]=node;
                }
            };
            if (SearchExpired())
                return best;
            probe(frontier,6);
            if (SearchExpired())
                return best;
            // Guided and control rankings select from the same scored layer.
            Func<List<PlanNode>, List<PlanNode>> select = layerNodes =>
            {
                var selected = DiverseFrontier(layerNodes, width, true, strategy);
                if (!guidedOnly && !PortfolioFull())
                    selected = selected.Union(DiverseFrontier(layerNodes, 40, false, strategy)).ToList();
                return selected;
            };
            frontier = select(frontier);
            for(int layer=1;layer<depth&&frontier.Count>0&&!PortfolioFull();layer++)
            {
                SearchProgress(layer);
                var next=new List<PlanNode>();
                foreach(var parent in frontier)
                {
                    if(PortfolioFull())break;
                    if(HasObjective(parent.Goal,RouteObjective.Win)||
                        HasObjective(parent.Goal,RouteObjective.ContestedWin)&&ReferenceBattleSafe(parent.State))continue;
                    searchBudget.Nodes++;
                    foreach(var a in RouteEdges(parent.State))
                    {
                        if(PortfolioFull())break;
                        if(a.Success==null || !FollowsSet(parent, a))continue;
                        searchBudget.Edges++;
                        if (!seen.Add(a.Success))
                            continue;
                        var n=MakePlanNode(a.Success,parent,a,strategy,GuideAdvance(parent,a),false);
                        var root=n.FirstMove;
                        if(BetterTerminal(n,best[root]))best[root]=n;
                        next.Add(n);
                    }
                }
                if (SearchExpired())
                    break;
                if(layer<=6||layer%3==0)probe(next,3);
                if (SearchExpired())
                    break;
                frontier = select(next);
            }
            // Final bounded projection of additional candidate endpoints.
            if(Main1&&Duel.Turn>1&&!SearchExpired())
                foreach(var n in best.Values.OrderByDescending(x=>x.Rank).Take(12))
                {
                    if(PortfolioFull())break;
                    if (battleSeen.Add(n))
                        ProveBattleNode(n,strategy);
                }
            return best;
        }
        private PlanNode BestContinuation(RouteState state,Strategy strategy,int depth,int width)
        {
            var stop=MakePlanNode(state,null,null,strategy,0,false);
            if(depth<=0||PortfolioFull())return stop;
            if(Main1&&Duel.Turn>1&&ReferenceBattleSafe(state)&&ProveBattleNode(stop,strategy))return stop;
            var roots=RouteEdges(state).Take(256).ToList();
            var candidates=SearchPortfolio(state,roots,strategy,depth,width,true);
            foreach(var n in candidates.Values)if(BetterTerminal(n,stop))stop=n;
            return stop;
        }
        // Before deep OTK expansion, check each modeled interruption of the
        // action we can actually dispatch. Save the best next move or hold.
        // Equivalent failure states share the same calculation in this prompt.
        private void PrepareImmediateRecovery(RouteState root, List<RouteChoice> roots, Strategy strategy)
        {
            var solved = new Dictionary<string, RecoveryBranch>(StringComparer.Ordinal);
            foreach (var action in roots)
            {
                if (SearchExpired())
                    return;
                AddPublicRemovalOutcomes(root, action);
                var branches = new List<RecoveryBranch>();
                foreach (var failure in action.Failures())
                {
                    if (SearchExpired())
                        return;
                    bool stress = ReferenceEquals(failure, action.Interrupted);
                    string key = RouteKey(failure);
                    RecoveryBranch branch;
                    if (!solved.TryGetValue(key, out branch))
                    {
                        // Include a short setup (e.g. pilot into Link) before
                        // comparing against holding all remaining resources.
                        var best = BeforeBattleTrigger(failure)
                            ? MakePlanNode(failure, null, null, strategy, 0, false)
                            : BestContinuation(failure, strategy, searchBudget.SampledPayments ? 1 : 3, 6);
                        if (PortfolioFull())
                            return;
                        branch = new RecoveryBranch
                        {
                            StateKey = key, Goal = best.Goal, Value = best.Value,
                            Steps = PlanPath(best).Select(step => WitnessActionKey(step.Move)).ToList()
                        };
                        solved.Add(key, branch);
                    }
                    if (stress)
                        branch = new RecoveryBranch
                        {
                            StateKey = key, StressOnly = true, Goal = branch.Goal,
                            Value = branch.Value, Steps = branch.Steps
                        };
                    if (!branches.Contains(branch))
                        branches.Add(branch);
                }
                action.ImmediateRecovery = branches;
            }
            Audit("immediate recovery offers=" + roots.Count + " distinct outcomes=" + solved.Count +
                " publicBounce=" + roots.Count(a => a.Returned != null) +
                " purge=" + roots.Count(a => a.PurgeRisk) + " wipe=" + roots.Count(a => a.WipeRisk) +
                " uncertain=" + roots.Count(a => a.Interrupted != null));
        }

        private TurnPlan BuildTurnPlan(PlanNode terminal,Strategy strategy,double fallback,RouteState root)
        {
            var plan = new TurnPlan{Turn=Duel.Turn,Phase=(int)Duel.Phase,Strategy=strategy,Goal=terminal.Goal,Value=terminal.Value,
                Fallback=fallback,ExpectedRoot=RouteKey(root),Steps=PlanPath(terminal).Select(n=>WitnessActionKey(n.Move)).ToList()};
            var action = terminal.FirstMove;
            if (action != null && action.ImmediateRecovery != null)
            {
                plan.Branches.AddRange(action.ImmediateRecovery);
                plan.Fallback = plan.Branches.Select(b => b.Value).DefaultIfEmpty(terminal.Value).Min();
                plan.ResilienceChecked = true;
            }
            return plan;
        }
        // Test the first meaningful adverse branch separately instead of requiring the same goal.
        private void AssessResilience(PlanNode terminal,TurnPlan plan)
        {
            if (terminal.FirstMove != null && terminal.FirstMove.ImmediateRecovery != null)
                return;
            var path=PlanPath(terminal);
            plan.Fallback=terminal.Value;
            for(int index=0;index<path.Count;index++)
            {
                if(PortfolioFull()){plan.ResilienceChecked=false;return;}
                var step=path[index];
                var a=step.Move;
                AddPublicRemovalOutcomes(step.Parent.State,a);
                var failures=a.Failures().GroupBy(RouteKey).Select(g=>g.First()).ToList();
                if(failures.Count==0)continue;
                foreach(var failure in failures)
                {
                    var fallback=BestContinuation(failure,plan.Strategy,12,16);
                    plan.Branches.Add(new RecoveryBranch{AtStep=index,StateKey=RouteKey(failure),Value=fallback.Value,
                        Goal=fallback.Goal,Steps=PlanPath(fallback).Select(x=>WitnessActionKey(x.Move)).ToList()});
                    plan.Fallback=Math.Min(plan.Fallback,fallback.Value);
                    if(PortfolioFull()){plan.ResilienceChecked=false;return;}
                }
                // Like RDA, concentrate on the first critical action; later
                // disruptions are handled by fresh repair on the live state.
                plan.ResilienceChecked=true;return;
            }
            plan.ResilienceChecked=true;
        }
        // RouteKey uses enemy indices within one snapshot. Check the public
        // board separately before reusing a nonlethal plan across prompts.
        private string PublicBoardKey()
        {
            return Bot.LifePoints + "|" + string.Join(",", KnownPublicHandIds().OrderBy(id => id)) + "|" +
                string.Join("|", routeEnemies.Select(e =>
                AuditCard(e.Card) + "," + e.PublicSet + "," + e.Card.Position + (e.Card.IsFaceup() ?
                    "," + e.Card.Attack + "," + e.Card.Defense + "," + e.Card.IsDisabled() + "," + e.QuickRemoval : "")));
        }

        private TurnPlan ShiftPlan(TurnPlan plan,RouteChoice choice)
        {
            return new TurnPlan{Turn=plan.Turn,Phase=plan.Phase,Strategy=plan.Strategy,Goal=plan.Goal,
                Value=plan.Value,Fallback=plan.Fallback,ResilienceChecked=plan.ResilienceChecked,OpeningContract=plan.OpeningContract,
                QuietBoard = (choice.Type == ExecutorType.SpellSet || choice.Type == ExecutorType.Summon) &&
                    plan.Steps.Count > 1 ? PublicBoardKey() : null,
                ExpectedRoot=RouteKey(choice.Success),Steps=plan.Steps.Skip(1).ToList(),
                Branches=plan.Branches.Where(b=>b.AtStep>=0 && !b.StressOnly).Select(b=>new RecoveryBranch{
                    AtStep=b.AtStep-1,StateKey=b.StateKey,Value=b.Value,Goal=b.Goal,Steps=b.Steps.ToList()}).ToList()};
        }
        private TurnPlan SelectRecovery(RouteState root,TurnPlan plan)
        {
            string key=RouteKey(root);
            var branch=plan.Branches.Where(b=>b.AtStep==-1&&b.StateKey==key)
                .OrderByDescending(b=>b.Value).FirstOrDefault();
            if(branch==null)return plan;
            Audit("full-plan matched modeled interruption; saved recovery steps="+branch.Steps.Count);
            return new TurnPlan{Turn=plan.Turn,Phase=plan.Phase,Strategy=plan.Strategy,Goal=branch.Goal,Value=branch.Value,
                Fallback=branch.Value,ExpectedRoot=key,QuietBoard=PublicBoardKey(),Steps=branch.Steps.ToList()};
        }
        private PlanNode ReplaySuffix(RouteState root,List<RouteChoice> roots,TurnPlan plan,Strategy strategy)
        {
            var current=MakePlanNode(root,null,null,strategy,0,false);
            for(int i=0;i<plan.Steps.Count;i++)
            {
                if (SearchExpired())
                    return null;
                var options=i==0?(IEnumerable<RouteChoice>)roots:RouteEdges(current.State);
                var a=options.FirstOrDefault(x=>WitnessActionKey(x)==plan.Steps[i]);
                if(a==null||a.Success==null||!FollowsSet(current, a))return null;
                current=MakePlanNode(a.Success,current,a,strategy,GuideAdvance(current,a),false);
            }
            if(!ProveBattleNode(current,strategy))
            {
                current.Goal=TerminalGoal(current.State,false);
                current.Value=TerminalValue(current.State,current.Goal,strategy)-current.Depth*4;
            }
            return current;
        }
        private void ClearActivePlan(){activePlan=null;plannedRoots.Clear();}
        private void RememberPlan(RouteChoice choice)
        {
            TurnPlan p;
            if(!plannedRoots.TryGetValue(choice,out p)){ClearActivePlan();return;}
            activePlan=ShiftPlan(p,choice);
            Audit("full-plan accepted step="+WitnessActionKey(choice)+" remaining="+activePlan.Steps.Count);
        }
        private bool BindNativeTrigger(RouteChoice action)
        {
            if(action.Id==CardId.Roze)
            {
                plannedRozeDecision=action.Source==CardLocation.Grave;
                plannedRozeNegate=action.Target>=0?routeEnemies[action.Target].Card:null;
                return true;
            }
            if(action.Id==CardId.Raye)return true;
            if(action.Id!=CardId.Lemnisgate||action.Next==0)return false;
            var materials=ResolvePlannedMaterials(action.Materials);
            if(materials==null||materials.Count==0||!Ready(action.Next))return false;
            lemnisgateGraveLink=action.Next;plannedLinkMaterials=materials;plannedLinkZone=action.Zone;
            if(action.Next==CardId.Zero)plannedZeroSearch=action.Search!=0;
            if(action.Next==CardId.Kagari)plannedKagariSearch=action.Search!=0;
            if(action.Search!=0){pendingSearchRoute=action;pendingSearchSource=action.Next;}
            if(action.Next==CardId.Zeke)
            {
                plannedZekeTrigger=true;plannedZekeTarget=action.Target>=0?routeEnemies[action.Target].Card:null;
            }
            if(action.Next==CardId.Azalea)
            {
                plannedAzaleaTrigger=true;plannedAzaleaTarget=action.Target>=0?routeEnemies[action.Target].Card:null;
            }
            return true;
        }
        private bool? PlanNativeOwnTrigger(int id,int mode)
        {
            if((!Main&&!(Game8OpponentMain()&&(id==CardId.Raye||id==CardId.Lemnisgate)))||!Quiet)return null; // no projected resolution of an in-flight chain
            bool owner=EnterSearch();
            try
            {
                var n=RouteSnapshot(false,!Own);if(n==null)return null;
                if(id==CardId.Lemnisgate)n.PendingLemnisgateLink=true;
                else if(id==CardId.Raye)n.PendingRayeRevive=true;
                else if(mode==2)n.PendingRozeHand=true;
                else n.PendingRozeGrave=true;
                var roots=RouteTriggerEdges(n).Where(a=>a.Id==id&&(id==CardId.Lemnisgate||a.Mode==mode))
                    .GroupBy(PreparationKey).Select(g=>g.First()).ToList();
                if(roots.Count==0)return false;
                // Actual Raye revival after the Amatsu replacement opens the
                // Lemnisgate trigger. Use the production legal transition.
                if(!Own&&id==CardId.Raye&&mode==1&&!rayeReviveSpent&&
                    Bot.HasInMonstersZone(CardId.Roze,false,false,true)&&
                    Bot.HasInGraveyard(CardId.Amatsu)&&Bot.HasInGraveyard(CardId.Lemnisgate)&&
                    !lemnisgateGraveUsed&&Ready(CardId.Zeke))
                {
                    var revive=roots.FirstOrDefault(a=>BindNativeTrigger(a));
                    if(revive!=null){Audit("REASON_LEARN SS-RL-055 restore Raye for Lemnisgate link");return true;}
                }
                if(!Own&&id==CardId.Lemnisgate&&!lemnisgateGraveUsed)
                {
                    // A trigger on the Amatsu summon is too early: preserve
                    // the GY effect for the Raye revival if there is no emergency.
                    if(Game8HoldLemnisgateForRevive())
                        return false;
                    if(Game8Pilots())
                    {
                        var zeke=roots.Where(a=>a.Next==CardId.Zeke&&a.Materials!=null&&
                            a.Materials.Length==2&&a.Materials.Contains(CardId.Raye)&&a.Materials.Contains(CardId.Roze)&&
                            a.Target>=0&&a.Target<routeEnemies.Count&&Game8MaterialThreat(routeEnemies[a.Target].Card))
                            .OrderByDescending(a=>ReactionThreat(routeEnemies[a.Target].Card)).FirstOrDefault();
                        if(zeke!=null&&BindNativeTrigger(zeke))
                        {Audit("REASON_LEARN SS-RL-055 legal Lemnisgate Raye+Roze -> Zeke");return true;}
                    }
                }
                if(!Own)return null; // do not project our normal Main actions during the opponent turn
                // Optional hand Roze must not destroy the open-zone invariant
                // of a validated Game8 line. A live interruption invalidates
                // the contract and permits ordinary trigger planning.
                if(id==CardId.Roze&&mode==2&&activePlan!=null&&activePlan.OpeningContract&&Game8Policy(n))
                {
                    Audit("REASON_LEARN SS-RL-054 decline Roze; preserve Game8 opening");
                    return false;
                }
                foreach(var action in roots)AddPublicTimingOutcomes(n,action);
                var strategy=SelectStrategy(n);
                var stop=n.Copy();
                stop.PendingRayeRevive=stop.PendingRozeHand=stop.PendingRozeGrave=stop.PendingLemnisgateLink=false;
                var hold=MakePlanNode(stop,null,null,strategy,0,false);
                if(Main1&&Duel.Turn>1&&id==CardId.Roze&&mode==2&&ReferenceBattleSafe(stop))
                {
                    if(ProveBattleNode(hold,strategy))
                    {Audit("REASON_LEARN SS-RL-057 decline Roze; existing battle lethal");return false;}
                }
                if(activePlan!=null&&activePlan.Turn==Duel.Turn&&activePlan.Phase==(int)Duel.Phase&&activePlan.Steps.Count>0)
                {
                    var exact=roots.FirstOrDefault(a=>WitnessActionKey(a)==activePlan.Steps[0]);
                    if(exact!=null)
                    {
                        var replay=ReplaySuffix(n,roots,activePlan,activePlan.Strategy);
                        if(replay!=null&&replay.Value>hold.Value&&BindNativeTrigger(exact))
                        {
                            activePlan=ShiftPlan(activePlan,exact);
                            Audit("full-plan native trigger "+id+" remaining="+activePlan.Steps.Count);return true;
                        }
                    }
                    else
                    {
                        // A planned decline is retained if the existing suffix is
                        // still a legal and worthwhile continuation without this trigger.
                        var skip=ReplaySuffix(stop,RouteEdges(stop).ToList(),activePlan,activePlan.Strategy);
                        if(skip!=null&&skip.Value>hold.Value){Audit("full-plan decline optional trigger "+id);return false;}
                    }
                    ClearActivePlan();
                }
                PlanNode best = null;
                var baseline = hold;
                if (Main1 && Duel.Turn > 1)
                {
                    if (ProveBattleNode(hold, strategy) && ReferenceBattleSafe(stop))
                        return false;
                    // Compare accepting the trigger with declining and making a
                    // later Main action. Both can reach the same continuation.
                    // Only edges in the original trigger offer may be bound here.
                    var choices = new Dictionary<RouteChoice, PlanNode>();
                    var afterPass = RouteEdges(stop).ToList();
                    SearchForLethal(n, roots.Concat(afterPass).ToList(), strategy, choices);
                    foreach (var entry in choices)
                    {
                        if (roots.Contains(entry.Key))
                        {
                            if (BetterTerminal(entry.Value, best))
                                best = entry.Value;
                        }
                        else if (BetterTerminal(entry.Value, baseline))
                            baseline = entry.Value;
                    }
                }
                else
                {
                    baseline = BestContinuation(stop, strategy, 12, 24);
                    foreach (var choice in SearchPortfolio(n, roots, strategy, 18, 24, true).Values)
                        if (BetterTerminal(choice, best))
                            best = choice;
                }
                bool lethal = best != null && HasObjective(best.Goal, RouteObjective.Win | RouteObjective.ContestedWin);
                if (best == null || (lethal ? !BetterTerminal(best, baseline) : best.Value <= baseline.Value + 1) ||
                    !BindNativeTrigger(best.FirstMove))
                    return false;
                var plan=BuildTurnPlan(best,strategy,baseline.Value,n);
                activePlan=ShiftPlan(plan,best.FirstMove);
                Audit("full-plan native trigger replanned "+id+" next="+best.FirstMove.Next+" remaining="+activePlan.Steps.Count);
                return true;
            }
            finally{LeaveSearch(owner);}
        }
        private void SetPlanMetadata(RouteChoice a,PlanNode n,TurnPlan p,RouteGoal baseline)
        {
            a.Outcome=a.SuccessOutcome=n.Goal;
            a.FailureOutcome=GoalProof(RouteObjective.None);
            a.SelectedObjective=FirstObjective(n.Goal);
            a.ProofActions=n.Depth;
            a.ProofDraws=n.State.EnemyDraws;
            a.ResourceCost=EndboardResources(n.State);
            a.AttemptReason="full-plan "+p.Strategy;
            a.BestPath=string.Join(" -> ",PlanPath(n).Select(x=>RouteLabel(x.Move)));
            a.FailurePath="fallback value="+p.Fallback.ToString("F1")+" checked="+p.ResilienceChecked+" branches="+p.Branches.Count;
            plannedRoots[a]=p;
        }
        private Dictionary<RouteChoice, PlanNode> PlanAlternatives(RouteState root, List<RouteChoice> roots, Strategy strategy)
        {
            var primary = SearchPortfolio(root, roots, strategy, RouteDepth, 64, false);
            if (!PortfolioFull())
            {
                var book = FitOpeningBook(root, roots, strategy);
                foreach (var entry in book)
                    if (!primary.ContainsKey(entry.Key) || BetterTerminal(entry.Value, primary[entry.Key]))
                        primary[entry.Key] = entry.Value;
            }
            return primary;
        }

        private List<RouteChoice> MainRoutes()
        {
            if(!IsIdlePrompt)return new List<RouteChoice>();
            if(routeCache!=null&&ReferenceEquals(routePrompt,Duel.MainPhase))return routeCache;
            bool owner=EnterSearch();
            try
            {
                routePrompt=Duel.MainPhase;routeCache=new List<RouteChoice>();routeHoldOutcome=null;
                plannedRoots.Clear();routeInitialState=null;
                var root=RouteSnapshot();
                if(root==null){ClearActivePlan();AuditRootCoverage(routeCache);return routeCache;}
                var strategy=SelectStrategy(root);
                var stopNode = MakePlanNode(root, null, null, strategy, 0, false);
                routeHoldOutcome = stopNode.Goal;
                double hold = stopNode.Value;
                var offered = RouteEdges(root).Concat(RootOnlyEdges(root)).Where(RootOffered);
                bool battleSearch = Main1 && Duel.Turn > 1 && Duel.MainPhase.CanBattlePhase;
                var primary = new Dictionary<RouteChoice, PlanNode>();
                var roots = new List<RouteChoice>();
                var unique = new HashSet<string>(StringComparer.Ordinal);
                if (!ReferenceEquals(rejectedPlanPrompt, Duel.MainPhase))
                {
                    rejectedPlanPrompt = null;
                    rejectedPlanSteps.Clear();
                }
                foreach (var action in offered)
                {
                    if (!unique.Add(PreparationKey(action)) || rejectedPlanSteps.Count > 0 &&
                        rejectedPlanSteps.Contains(WitnessActionKey(action)))
                        continue;
                    roots.Add(action);
                    AddPublicTimingOutcomes(root, action);
                    if (!battleSearch)
                        continue;
                    AddPublicRemovalOutcomes(root, action);
                    // Retain immediate scores even if enumerating later moves
                    // consumes the budget. Defer battle projections to the
                    // traversal so a single combat tree cannot block this pass.
                    if (action.Success != null && !SearchExpired())
                        primary[action] = MakePlanNode(action.Success, stopNode, action, strategy, 0, false);
                }
                AuditRootCoverage(roots);
                Audit("public interaction sets=" + string.Join(",", routeEnemies.Where(e => e.PublicSet > 0)
                    .Select(e => e.PublicSet + "@" + e.Card.Sequence)) +
                    " uncertain=" + routeEnemies.Count(e => e.UncertainSet) +
                    " hand=" + string.Join(",", KnownPublicHandIds()) + " izuna=" + routeIzuna);
                // Goal-first opening: evaluate the complete reference line
                // before any generic score-based search or old-plan repair.
                if(Game8Policy(root)&&!ReferenceEquals(rejectedPlanPrompt,Duel.MainPhase))
                {
                    PlanNode reference=null;
                    if(activePlan!=null&&activePlan.OpeningContract&&activePlan.Turn==Duel.Turn&&
                        activePlan.Phase==(int)Duel.Phase&&activePlan.Steps.Count>0)
                    {
                        var replay=ReplaySuffix(root,roots,activePlan,Strategy.Game8Control);
                        if(replay!=null&&Game8OpeningTier(replay.State)>0&&Game8PreservesOpeningResources(root,replay.State))
                        {
                            reference=replay;
                            Audit("REASON_LEARN SS-RL-054 synchronized Game8 suffix");
                        }
                    }
                    if(reference==null)
                        reference=FitGame8Opening(root,roots,Strategy.Game8Control);
                    if(reference!=null)
                    {
                        if(reference.Depth==0)
                        {
                            activePlan=null;
                            Audit("REASON_LEARN SS-RL-054 Game8 goal reached; preserve resources; PASS");
                            return routeCache;
                        }
                        var p=BuildTurnPlan(reference,Strategy.Game8Control,hold,root);
                        p.OpeningContract=true;
                        AssessResilience(reference,p);
                        var action=reference.FirstMove;
                        SetPlanMetadata(action,reference,p,routeHoldOutcome);
                        routeCache.Add(action);
                        Audit("REASON_LEARN SS-RL-054 Game8 goal selected tier="+Game8OpeningTier(reference.State)+
                            " remaining="+p.Steps.Count+" normal="+reference.State.Normal+" tag="+reference.State.Tag+
                            " path="+action.BestPath);
                        return routeCache;
                    }
                    if(activePlan!=null&&activePlan.OpeningContract)
                    {
                        Audit("REASON_LEARN SS-RL-054 reference no longer legal; repair from observed state");
                        activePlan=null;
                    }
                }
                if(activePlan!=null&&activePlan.OpeningContract&&!Game8Policy(root))activePlan=null;
                if (activePlan != null && activePlan.Turn == Duel.Turn && activePlan.Phase == (int)Duel.Phase)
                    activePlan = SelectRecovery(root, activePlan);
                bool battleBeforeDefense = Main1 && Duel.Turn > 1 && Duel.MainPhase.CanBattlePhase &&
                    Bot.GetMonsters().Any(ProfitableAttack);
                // A quiet set or normal summon can leave the exact predicted
                // continuation available. A chain, mismatch or rejected offer
                // invalidates this shortcut. Rebind every step before dispatch.
                bool resume = Main1 && Duel.Turn > 1 && activePlan != null &&
                    activePlan.QuietBoard != null && activePlan.QuietBoard == PublicBoardKey() &&
                    activePlan.ExpectedRoot == RouteKey(root) && Duel.MainPhase.CanBattlePhase &&
                    !ReferenceEquals(rejectedPlanPrompt, Duel.MainPhase) &&
                    !HasObjective(activePlan.Goal, RouteObjective.Win | RouteObjective.ContestedWin);
                if (Main1 && Duel.Turn > 1 && activePlan != null && !resume &&
                    !HasObjective(activePlan.Goal, RouteObjective.Win | RouteObjective.ContestedWin))
                    activePlan = null;
                if(activePlan!=null&&activePlan.Turn==Duel.Turn&&activePlan.Phase==(int)Duel.Phase)
                {
                    bool sync=activePlan.ExpectedRoot==RouteKey(root);
                    var replay=activePlan.Steps.Count==0?null:ReplaySuffix(root,roots,activePlan,activePlan.Strategy);
                    if (replay != null && battleBeforeDefense && DefenseOnly(replay))
                        replay = null;
                    if (replay != null && Main1 && Duel.Turn > 1)
                    {
                        AddPublicRemovalOutcomes(root, replay.FirstMove);
                        if (replay.FirstMove.KnownRisk)
                        {
                            Audit("public interruption on saved step; compare fresh alternatives");
                            replay = null;
                        }
                    }
                    if(replay!=null&&replay.Value>hold&&
                        (!(Main1 && Duel.Turn > 1) || HasObjective(replay.Goal, RouteObjective.Win | RouteObjective.ContestedWin) ||
                         resume && sync && BetterTerminal(replay, stopNode) && FirstObjective(replay.Goal) == FirstObjective(activePlan.Goal)))
                    {
                        if (Main1 && Duel.Turn > 1)
                            PrepareImmediateRecovery(root, new List<RouteChoice> { replay.FirstMove }, strategy);
                        var p=BuildTurnPlan(replay,activePlan.Strategy,activePlan.Fallback,root);
                        if (!p.ResilienceChecked)
                        {
                            p.Branches=activePlan.Branches;
                            p.ResilienceChecked=activePlan.ResilienceChecked;
                        }
                        var action=PlanPath(replay)[0].Move;
                        SetPlanMetadata(action,replay,p,routeHoldOutcome);
                        routeCache.Add(action);
                        Audit("full-plan "+(sync?"sync":"repair")+" remaining="+p.Steps.Count+" goal="+p.Goal.ToString(""));
                        return routeCache;
                    }
                    Audit("full-plan repair rejected; fresh search");
                }
                activePlan=null;
                if(roots.Count==0)return routeCache;
                if (!battleSearch)
                    primary = PlanAlternatives(root, roots, strategy);
                var lethal = battleSearch ? SearchForLethal(root, roots, strategy, primary, stopNode) : null;
                if (lethal != null && !SearchExpired() && !lethal.FirstMove.KnownRisk &&
                    lethal.FirstMove.Interrupted == null &&
                    (HasObjective(lethal.Goal, RouteObjective.Win) || ReferenceBattleSafe(lethal.State)))
                {
                    var plan = BuildTurnPlan(lethal, strategy, hold, root);
                    AssessResilience(lethal, plan);
                    SetPlanMetadata(lethal.FirstMove, lethal, plan, routeHoldOutcome);
                    routeCache.Add(lethal.FirstMove);
                    return routeCache;
                }
                var ranked=new List<KeyValuePair<RouteChoice,double>>();
                int contender=0;
                foreach(var entry in primary.OrderByDescending(x=>x.Value.Value))
                {
                    var n=entry.Value;
                    if(!BetterTerminal(n,stopNode))continue;
                    if (battleBeforeDefense && DefenseOnly(n))
                        continue;
                    var p=BuildTurnPlan(n,strategy,hold,root);
                    if(contender++<3 && !SearchExpired())AssessResilience(n,p);
                    double fallback=p.Fallback;
                    SetPlanMetadata(entry.Key,n,p,routeHoldOutcome);
                    // Preserve OTK potential without pretending it is guaranteed in every response.
                    double penalty=Math.Min(900,Math.Max(0,hold-fallback)*0.5)+(p.ResilienceChecked?0:50);
                    // Under an uncertain set, compare the position after
                    // interruption as well as the successful route.
                    double value = n.Value - penalty;
                    if (entry.Key.Interrupted != null && p.ResilienceChecked &&
                        !HasObjective(n.Goal, RouteObjective.Win | RouteObjective.ContestedWin))
                        value = Math.Min(value, fallback);
                    ranked.Add(new KeyValuePair<RouteChoice,double>(entry.Key, value));
                }
                ranked.Sort((a,b)=>{
                    var ag=primary[a.Key].Goal;var bg=primary[b.Key].Goal;
                    bool aWin = HasObjective(ag, RouteObjective.Win | RouteObjective.ContestedWin);
                    bool bWin = HasObjective(bg, RouteObjective.Win | RouteObjective.ContestedWin);
                    if (aWin != bWin)
                        return aWin ? -1 : 1;
                    if (!aWin && IsClosingSet(a.Key) != IsClosingSet(b.Key))
                        return IsClosingSet(a.Key) ? 1 : -1;
                    // Avoid committing a starter to a revealed bounce or
                    // spending a search into a confirmed negate when another
                    // improving line of the same lethal class is available.
                    bool riskA = a.Key.KnownRisk;
                    bool riskB = b.Key.KnownRisk;
                    if (riskA != riskB)
                        return riskA ? 1 : -1;
                    bool uncheckedA = a.Key.Interrupted != null && a.Key.ImmediateRecovery == null;
                    bool uncheckedB = b.Key.Interrupted != null && b.Key.ImmediateRecovery == null;
                    if (uncheckedA != uncheckedB)
                        return uncheckedA ? 1 : -1;
                    if(ProvesEarlierGoal(ag,bg))return -1;
                    if(ProvesEarlierGoal(bg,ag))return 1;
                    if (!aWin && HasObjective(ag, RouteObjective.DigForStarter))
                    {
                        int draw = StarterDrawPriority(root, b.Key).CompareTo(StarterDrawPriority(root, a.Key));
                        if (draw != 0)
                            return draw;
                    }
                    if (!aWin && HasObjective(ag, RouteObjective.OpenWindow))
                    {
                        int coverage = SuppressedDisruptions(b.Key.Success).CompareTo(SuppressedDisruptions(a.Key.Success));
                        if (coverage != 0)
                            return coverage;
                    }
                    return b.Value.CompareTo(a.Value);
                });
                routeCache=ranked.Select(x=>x.Key).Take(RouteDispatchLimit).ToList();
                Audit("full-plan strategy="+strategy+" roots="+roots.Count+" candidates="+routeCache.Count+" hold="+hold.ToString("F1")+
                    " timeout="+searchBudget.TimedOut+" chosen="+(routeCache.Count==0?"hold":routeCache[0].BestPath));
                return routeCache;
            }
            finally{LeaveSearch(owner);}
        }
        private RouteGoal RouteRollout(RouteState start,int depth)
        {
            bool owner=EnterSearch();
            try
            {
                var strategy=SelectStrategy(start);
                var n=BestContinuation(start,strategy,Math.Min(depth,18),24);
                lastRolloutLethal=HasObjective(n.Goal,RouteObjective.Win|RouteObjective.ContestedWin);
                lastRolloutPath=string.Join(" -> ",PlanPath(n).Select(x=>RouteLabel(x.Move)));
                return n.Goal;
            }
            finally{LeaveSearch(owner);}
        }
        private void InvalidateRoute(){routeCache=null;routePrompt=null;routeHoldOutcome=null;}

        private bool visionUsed, desiresUsed, routeCrownUsed, routeDropletUsed;
        private readonly HashSet<ClientCard> monsterCounterUsed=new HashSet<ClientCard>();
        private bool magiaSpellUsed, magiaMonsterUsed;
        private ClientCard plannedZekeTarget,plannedSplitTarget,plannedAzaleaTarget;
        private bool plannedAzaleaTrigger,plannedZekeTrigger;
        private List<ClientCard> plannedLinkMaterials=new List<ClientCard>();
        private List<int> plannedRecycle;
        private ClientCard plannedZekeFuel, plannedControlTarget, plannedEcclesiaTarget;
        private ClientCard plannedAmatsuOwn, plannedAmatsuEnemy;
        private bool amatsuOwnChosen, amatsuEnemyChosen;
        private ClientCard plannedFallenTarget, plannedFallenReviveTarget;
        private int plannedFallenExtra;
        private int plannedOption=-1, plannedMill, plannedRevive, plannedVisionDiscard;
        private bool enemyMainEffect, talentUsed, camelliaMillUsed, ecclesiaUsed, lemnisgateUsed, lemnisgateGraveUsed;
        private ClientCard plannedRozeNegate;
        private bool plannedRozeDecision;
        private bool zekeBoostUsed, azaleaBattleSpent,amatsuBattleSpent,kagariRecoveryResolved;
        private ClientCard battleEffectAttacker,battleEffectTarget,battleEffectSacrifice;
        private string battleEffectAction;
        private bool typhonSummonLocked,typhonXyzSummoned,typhonBounceUsed,typhonPendingExtra;
        private ClientCard plannedTyphonTarget;
        private List<ClientCard> plannedBounce;
        private bool? plannedZeroSearch, plannedKagariSearch;
        private bool plannedSplitDecision;
        private int plannedSplitSelf,plannedSplitSources=-1,plannedLinkZone=-1;
        private bool enemyMaxxActive;
        private int enemyFuwalosActive;
        private bool bothDrawLocked;
        private int actualMaxxDraws;
        private bool zekeSummonTrigger;
        private ClientCard plannedCamelliaTarget;

        private bool Own { get { return Duel.Player == 0; } }
        private bool Main1 { get { return Own && Duel.Phase == DuelPhase.Main1; } }
        private bool Main { get { return Own && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2); } }
        private bool Battle { get { return Own && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2; } }
        private bool Open { get { return Bot.GetMonstersInMainZone().Count == 0; } }
        private bool Quiet { get { return Duel.CurrentChain.Count == 0; } }
        private bool Has(int id) { return Bot.HasInHand(id); }
        private bool Ready(int id) { return Bot.HasInExtra(id) && !summonedLinks.Contains(id); }
        private bool Access(int id) { return Bot.HasInDeck(id) || Bot.HasInGraveyard(id); }
        private bool LiveLinkage { get { return Has(CardId.Linkage) || Bot.GetSpells().Any(c => c.IsCode(CardId.Linkage) && !setThisTurn.Contains(c)); } }
        private bool CanSplit
        {
            get
            {
                if(zeroSpent||typhonSummonLocked||GroupSummonBlocked())return false;
                int free=5-Bot.GetMonstersInMainZone().Count;
                if(Bot.GetMonstersInMainZone().Any(c=>c.IsCode(CardId.Zero)))free++;
                if(free<2)return false;
                bool graveLocked=Bot.GetSpells().Concat(Enemy.GetSpells()).Any(c=>c.IsCode(47355498)&&c.IsFaceup()&&!c.IsDisabled());
                return graveLocked?Bot.HasInDeck(CardId.Raye)&&Bot.HasInDeck(CardId.Roze):
                    Access(CardId.Raye)&&Access(CardId.Roze);
            }
        }
        private int Spells { get { return Bot.GetGraveyardSpells().Count; } }
        private ClientCard Ace { get { return Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && IsAce(c)); } }
        private ClientCard EnemyChain { get { return Duel.LastChainPlayer == 1 ? Duel.GetCurrentChainCard() : null; } }
        private bool IsAce(ClientCard c) { return c != null && (c.IsCode(CardId.Raye, CardId.Roze, CardId.Token) || c.HasSetcode(0x1115)); }
        private bool IsAceLink(ClientCard c) { return IsAce(c) && c.HasType(CardType.Link); }
        private bool SkySpell(ClientCard c) { return c != null && c.IsSpell() && c.HasSetcode(0x115); }
        private bool Threat(ClientCard c) { return c != null && c.Controller == 1 && c.IsFaceup() && c.IsMonster() && !c.IsDisabled() && !crownProtected.Contains(c) && c.HasType(CardType.Effect); }
        private int Power(ClientCard c) { return c.IsAttack() ? Math.Max(0, c.Attack) : Math.Max(0, c.Defense); }
        private int StringId(int id, int offset) { return Util.GetStringId(id, offset); }
        private bool Desc(int id, int offset) { return ActivateDescription == StringId(id, offset); }

        // GameBehavior maps generic trigger 221 to -1 in SelectEffectYn and
        // to 0 in SelectChain. Neither value identifies an effect on its own.
        private bool GenericTrigger
        {
            get { return (ActivateDescription == -1 || ActivateDescription == 0) && !IsIdlePrompt; }
        }

        private bool LiveBattlePair()
        {
            return Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 &&
                Card == Bot.BattlingMonster && Card.IsFaceup() && Bot.GetMonsters().Contains(Card) &&
                Enemy.BattlingMonster != null && Enemy.BattlingMonster.Controller == 1 &&
                Enemy.GetMonsters().Contains(Enemy.BattlingMonster);
        }
        private bool PendingLink(int index)
        {
            return !Duel.NegatedChainIndexList.Contains(index + 1) &&
                (Duel.SolvingChainIndex == 0 || index + 1 < Duel.SolvingChainIndex);
        }

        private static bool BackrowRemoval(ChainInfo link, ClientCard card)
        {
            if (card.Controller != 0 || card.Location != CardLocation.SpellZone)
                return false;
            if (link.ActivateLocation == CardLocation.MonsterZone)
                return link.IsActivateCode(HarpieSistersTx);
            if (link.ActivateLocation != CardLocation.SpellZone && link.ActivateLocation != CardLocation.Hand)
                return false;
            // Feather Duster and Heavy Storm wipe without targeting. MST,
            // Twin Twisters and Cosmic Cyclone affect only the chosen cards.
            return link.IsActivateCode(18144506, 19613556) ||
                link.IsActivateCode(5318639, 43898403, 8267140) && link.Targets.Contains(card);
        }

        private bool PendingBackrowLoss(ClientCard card)
        {
            if (card.Location != CardLocation.SpellZone || card.Controller != 0)
                return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 1 || !PendingLink(i) || NegationAbove(link.RelatedCard, i))
                    continue;
                if (BackrowRemoval(link, card) || link.Targets.Contains(card) &&
                    ReadOpponentEffect(link) == OpponentEffect.Removal)
                    return true;
            }
            return false;
        }

        private bool Threatened(ClientCard c)
        {
            if (c == null) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (!PendingLink(i) || x.ActivatePlayer != 1)
                    continue;
                if ((BackrowRemoval(x, c) || x.Targets != null && x.Targets.Contains(c)) && !NegationAbove(x.RelatedCard, i))
                    return true;
            }
            return false;
        }

        // Publicly observed recurring omni-negate; its Lua tributes itself as cost.
        private bool KnownLiveTributeNegate()
        {
            return Enemy.GetMonsters().Any(c => c.IsCode(61257789) && c.IsFaceup() && !c.IsDisabled());
        }

        private bool UnderLosingAttack(ClientCard c)
        {
            return !Own && Bot.UnderAttack && Bot.BattlingMonster == c && Enemy.BattlingMonster != null &&
                Enemy.BattlingMonster.Attack >= Power(c);
        }

        public override bool OnSelectHand() { return false; }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            decisionClock = null;
            decisionPrompt = null;
            reactionStops.Clear();pendingResponseLink=0;
            ClearActivePlan();
            foreach(var c in resolvedGrants.Keys.Where(c=>resolvedGrants[c].ThroughTurn<Duel.Turn||!c.IsFaceup()||c.Location!=CardLocation.MonsterZone).ToList())resolvedGrants.Remove(c);
            ResetReaction();
            zekeBoostUsed=azaleaBattleSpent=kagariRecoveryResolved=typhonSummonLocked=typhonBounceUsed=typhonPendingExtra=false;plannedTyphonTarget=null;plannedZekeFuel=null;enemyMainEffect=talentUsed=camelliaMillUsed=ecclesiaUsed=lemnisgateUsed=lemnisgateGraveUsed=false;
            plannedRozeDecision=false;plannedRozeNegate=null;
            plannedOption=-1;plannedMill=plannedRevive=plannedVisionDiscard=0;plannedControlTarget=plannedEcclesiaTarget=null;
            plannedFallenTarget=null;plannedFallenReviveTarget=null;plannedFallenExtra=0;
            plannedAmatsuOwn=plannedAmatsuEnemy=null;amatsuOwnChosen=amatsuEnemyChosen=false;
            plannedCamelliaTarget = null;
            plannedRecycle=null;plannedBounce=null;
            pendingSearchRoute=null;
            RefreshScripts();
            InvalidateRoute();
            rejectedOffers.Clear();chainAudit.Clear();pendingDecision=null;auditedPhase=-1;
            visionUsed=desiresUsed=routeCrownUsed=routeDropletUsed=false;
            observedEnemyHandEffects.Clear();openingReplacementSpent=false;
            plannedZekeTarget=null;plannedAzaleaTarget=null;plannedAzaleaTrigger=plannedZekeTrigger=false;plannedLinkMaterials.Clear();plannedSplitTarget=null;plannedZeroSearch=plannedKagariSearch=null;plannedSplitDecision=false;plannedSplitSelf=0;plannedSplitSources=-1;plannedLinkZone=-1;enemyMaxxActive=false;enemyFuwalosActive=0;bothDrawLocked=false;actualMaxxDraws=0;
            zekeSummonTrigger=false;
            summonedLinks.Clear();amatsuBattleSpent=false;battleEffectAttacker=battleEffectTarget=battleEffectSacrifice=null;battleEffectAction=null;
            crownProtected.Clear();
            crownSelections.Clear();
            rulkallosUsed = false;
            setThisTurn.Clear();
            pendingCrown = pendingDropletTarget = pendingAnchor = null;
            pendingCrossoutLink = 0;
            rayeReviveSpent = fallenSpent = normalUsed = rozeHandSpent = rozeGraveSpent = false;
            spellNegateUsed.Clear();
            rescueUsed = purgeUsed = false;
            ripperNegateUsed = false;
            backrowWipeUsed.Clear();
            monsterCounterUsed.Clear(); magiaSpellUsed=magiaMonsterUsed=false;
            plannedDropletCount = 0;
            probedSetThisTurn = false;
            probeLifePoints = observedSetDefense = 0;
            zeroSpent = rayeTagSpent = zeroJustSummoned = enemySearched = linkageLock = shizukuSearchResolved = albionSentThisTurn = false;
            linkageTarget = tagTarget = recycleClicks = recyclePairs = announceId = dropletCount = 0;
            linkageFuel = null;
            plannedClearRoze = lemnisgateLethalClear = false;
            lemnisgateGraveLink = 0;
            stealAnchor = false;
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            foreach(var ace in Duel.SummoningCards.Where(c=>c!=null&&c.Controller==0&&IsAceLink(c)))
            {
                summonedLinks.Add(ace.Id);
                if (ace.IsCode(CardId.Zero))
                    zeroJustSummoned = true;
                if (ace.IsCode(CardId.Zeke))
                    zekeSummonTrigger = true;
            }
            if(typhonPendingExtra&&Duel.SummoningCards.Any(c=>c!=null&&c.Controller==0&&c.IsCode(CardId.Typhon)))
            {
                // Mark restriction only on native successful summon, not a
                // move that can still be negated. Our deck uses alternate Xyz.
                typhonPendingExtra=false;typhonXyzSummoned=true;typhonSummonLocked=true;
            }
            InvalidateRoute();
        }
        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            InvalidateRoute();rejectedOffers.Clear();
            if (card == null) return;
            if(card.IsCode(CardId.Albion)&&currentControler==0)
            {
                if(currentLocation==(int)CardLocation.Grave&&previousLocation!=(int)CardLocation.Removed)albionSentThisTurn=true;
                else if(currentLocation!=(int)CardLocation.Grave)albionSentThisTurn=false;
            }
            if(card.IsCode(CardId.Typhon))
            {
                if(currentControler==0&&currentLocation==(int)CardLocation.MonsterZone&&previousLocation==(int)CardLocation.Extra)
                {typhonPendingExtra=true;}
                else if(previousControler==0&&previousLocation==(int)CardLocation.MonsterZone&&
                    (currentControler!=0||currentLocation!=(int)CardLocation.MonsterZone))
                {typhonXyzSummoned=false;typhonPendingExtra=false;}
            }
            if(previousLocation==(int)CardLocation.MonsterZone&&(currentLocation!=(int)CardLocation.MonsterZone||previousControler!=currentControler||!card.IsFaceup()))resolvedGrants.Remove(card);
            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone &&
                (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone))
            {
                if (card.IsCode(CardId.Zero))
                    zeroJustSummoned = false;
                if (card.IsCode(CardId.Zeke))
                    zekeSummonTrigger = false;
            }
            int previouslyRevealed;publicHand.TryGetValue(card,out previouslyRevealed);
            knownEnemySets.Remove(card);
            publicHand.Remove(card);
            if(previousControler==1&&previousLocation==(int)CardLocation.Hand&&
                (currentControler!=1||currentLocation!=(int)CardLocation.Hand)&&previouslyRevealed==0)
            {
                bool visible=currentLocation==(int)CardLocation.Grave||card.IsFaceup()&&
                    (currentLocation==(int)CardLocation.MonsterZone||currentLocation==(int)CardLocation.SpellZone||currentLocation==(int)CardLocation.Removed);
                if(visible&&card.Id>0)Change(unlocatedPublicHand,card.Id,-1);
                else foreach(int id in unlocatedPublicHand.Keys.ToList())Change(unlocatedPublicHand,id,-1);
            }
            if(previousControler==1&&previousLocation==(int)CardLocation.Grave&&currentLocation==(int)CardLocation.Removed&&card.IsCode(36637374))
                openingReplacementSpent=true;
            if(previousControler==1&&previousLocation==(int)CardLocation.Hand&&currentControler==1&&currentLocation==(int)CardLocation.SpellZone&&card.IsFacedown()&&previouslyRevealed>0){knownEnemySets[card]=previouslyRevealed;Audit("public set tracked from hand card="+previouslyRevealed);}
            if(currentControler==1 && currentLocation==(int)CardLocation.Hand &&
                previousControler==1 && (previousLocation==(int)CardLocation.Grave ||
                previousLocation==(int)CardLocation.Removed && card.IsFaceup() ||
                previousLocation==(int)CardLocation.MonsterZone && card.IsFaceup()) && card.Id!=0)
            {publicHand[card]=card.Id;Audit("public hand return card="+card.Id);}
            // Invocation returns a publicly selected banished Aleister. Some
            // clients hide the move ID; the chain target is public evidence.
            if(currentControler==1 && currentLocation==(int)CardLocation.Hand &&
                previousLocation==(int)CardLocation.Removed && card.Id==0)
            {
                var x=Duel.GetCurrentSolvingChainInfo();
                if(x!=null && x.ActivatePlayer==1 && x.IsActivateCode(74063034) &&
                    x.Targets!=null && x.Targets.Any(t=>t.IsCode(86120751)))
                {publicHand[card]=86120751;Audit("public hand return: Invocation recovered Aleister");}
            }
            // If the client replaces a hand object, discard uncertain identity
            // instead of retaining an unsupported exact hand claim.
            foreach(var key in publicHand.Keys.Where(k=>!Enemy.Hand.Contains(k) && k!=card).ToList())publicHand.Remove(key);
            if(previousControler==1 && previousLocation==(int)CardLocation.Grave && currentControler==1 &&
                currentLocation==(int)CardLocation.SpellZone && card.IsFacedown() && card.Id!=0)
            {knownEnemySets[card]=card.Id;Audit("public set tracked from GY card="+card.Id);}
            if(pendingDecision!=null && pendingDecision.Action!=ExecutorType.Activate.ToString() &&
                currentControler==0 && card.Id==pendingDecision.CardId &&
                (currentLocation==(int)CardLocation.MonsterZone || currentLocation==(int)CardLocation.SpellZone))
            {Audit("#"+pendingDecision.Number+" observedMove "+AuditCard(card)+" "+AuditState());pendingDecision=null;}
            if (previousControler == 1 && previousLocation == (int)CardLocation.MonsterZone &&
                (currentControler != 1 || currentLocation != (int)CardLocation.MonsterZone))
            {
                spellNegateUsed.Remove(card);
                backrowWipeUsed.Remove(card);
                monsterCounterUsed.Remove(card);
                baronneUsed.Remove(card);
            }
            if (previousControler == 1 && currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                (previousLocation == (int)CardLocation.MonsterZone||previousLocation==(int)CardLocation.Grave))
            {
                borrowedMonsters.Add(card);
                if(previousLocation==(int)CardLocation.Grave)revivedEnemyMonsters.Add(card);
            }
            else if (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone)
            {borrowedMonsters.Remove(card);revivedEnemyMonsters.Remove(card);}
            if (currentControler == 0 && currentLocation == (int)CardLocation.SpellZone && card.IsFacedown()) setThisTurn.Add(card);
            else setThisTurn.Remove(card);
            if (previousControler == 1 && currentControler == 1 && previousLocation == (int)CardLocation.Deck &&
                currentLocation == (int)CardLocation.Hand && Duel.Phase != DuelPhase.Draw) enemySearched = true;
            if (currentLocation != (int)CardLocation.MonsterZone)
            {
                crownProtected.Remove(card);
                foreach (int link in crownSelections.Where(entry => entry.Value == card).Select(entry => entry.Key).ToList())
                    crownSelections.Remove(link);
            }
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            InvalidateRoute();rejectedOffers.Clear();
            // GameBehavior calls this BEFORE appending the new ChainInfo. The previous
            // chain link is not this activation. Use the supplied card and location.
            if (card == null) return;
            if (activePlan != null)
                activePlan.QuietBoard = null;
            if (player == 1 && Duel.LastChainLocation == CardLocation.SpellZone && card.IsCode(AmazonessRescue))
                rescueUsed = true;
            if (player == 1 && (Duel.LastChainLocation == CardLocation.Hand || Duel.LastChainLocation == CardLocation.SpellZone) &&
                card.IsCode(DominusPurge))
                purgeUsed = true;
            // c27533198 has only one activated field effect, once per copy.
            if (player == 1 && Duel.LastChainLocation == CardLocation.MonsterZone &&
                card.IsFaceup() && card.IsCode(HarpieSistersTx))
                backrowWipeUsed.Add(card);
            int index=Duel.CurrentChainInfo.Count+1;
            if(player==0&&pendingResponseLink>0)
            {reactionStops[index]=pendingResponseLink;pendingResponseLink=0;}
            if(player==0 && pendingDecision!=null && pendingDecision.CardId==card.Id)
            {chainAudit[index]=pendingDecision;pendingDecision=null;}
            Audit("chainAdd index="+index+" player="+player+" card="+card.Id+" location="+Duel.LastChainLocation);
            // The new ChainInfo is not appended yet. Do not infer a negate
            // from a card name alone; inspect the actual description below.
            if(player==1){if(Main && card.IsMonster())enemyMainEffect=true;
                if(Duel.LastChainLocation==CardLocation.Hand)observedEnemyHandEffects.Add(card.Id);return;}
            if(card.IsCode(CardId.Talent))talentUsed=true;
            if(card.IsCode(CardId.Typhon))typhonBounceUsed=true;
            // Azalea battle HOPT is consumed only by its battle effect, not its summon trigger.
            if(card.IsCode(CardId.Lemnisgate))
            {
                if(Duel.LastChainLocation==CardLocation.Grave)lemnisgateGraveUsed=true;
                else lemnisgateUsed=true;
            }
            if(card.IsCode(CardId.Camellia)&&Duel.LastChainLocation==CardLocation.MonsterZone)camelliaMillUsed=true;
            if(card.IsCode(CardId.Ecclesia)&&Duel.LastChainLocation==CardLocation.Grave)ecclesiaUsed=true;
            if (card.IsCode(CardId.Vision) && Duel.LastChainLocation!=CardLocation.Grave) visionUsed=true;
            if (card.IsCode(CardId.PotOfDesires)) desiresUsed=true;
            if (card.IsCode(CardId.Crown)) routeCrownUsed=true;
            if (card.IsCode(CardId.Droplet)) routeDropletUsed=true;
            if (card.IsCode(CardId.Roze) && Duel.LastChainLocation == CardLocation.Hand) rozeHandSpent = true;
            if (card.IsCode(CardId.Roze) && Duel.LastChainLocation == CardLocation.Grave) rozeGraveSpent = true;
            if (card.IsCode(CardId.Zero)) { zeroSpent = true; zeroJustSummoned = false; }
            if (card.IsCode(CardId.Fallen)) fallenSpent = true;
            if (card.IsCode(CardId.Raye))
            {
                if (Duel.LastChainLocation == CardLocation.Grave) rayeReviveSpent = true;
                else if (Duel.LastChainLocation == CardLocation.MonsterZone || tagTarget != 0) rayeTagSpent = true;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            InvalidateRoute();
            ChainInfo x = Duel.GetCurrentSolvingChainInfo();
            ObserveResolvedGrants(x);
            DecisionAudit audit;
            if(chainAudit.TryGetValue(chainIndex,out audit))AuditChainResult(audit,Duel.IsCurrentSolvingChainNegated());
            if(x!=null && x.ActivatePlayer==1 && x.IsActivateCode(CardId.MaxxC) && !Duel.IsCurrentSolvingChainNegated())enemyMaxxActive=true;
            if(x!=null && x.ActivatePlayer==1 && x.IsActivateCode(CardId.Fuwalos) && !Duel.IsCurrentSolvingChainNegated())enemyFuwalosActive=Math.Min(2,enemyFuwalosActive+1);
            if(x!=null && x.IsActivateCode(CardId.DrollLockBird) && !Duel.IsCurrentSolvingChainNegated())bothDrawLocked=true;
            if(x!=null && x.IsActivateCode(91800273) && !Duel.IsCurrentSolvingChainNegated()) redirectThroughTurn=Duel.Turn+1;
            if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Linkage) && !Duel.IsCurrentSolvingChainNegated())
                linkageLock = true;
            if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Shizuku) && !Duel.IsCurrentSolvingChainNegated())
                shizukuSearchResolved = true;
            if(x!=null&&x.ActivatePlayer==0&&x.IsActivateCode(CardId.Kagari)&&!Duel.IsCurrentSolvingChainNegated())
                kagariRecoveryResolved=true;
            // MSG_CHAIN_SOLVED may precede the field's disabled-status refresh.
            // Track the actual resolution selection rather than a predicted target.
            ClientCard crownChoice;
            if (crownSelections.TryGetValue(chainIndex, out crownChoice))
            {
                crownSelections.Remove(chainIndex);
                if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Crown) &&
                    !Duel.IsCurrentSolvingChainNegated() && crownChoice.Location == CardLocation.MonsterZone &&
                    crownChoice.IsFaceup() && !EffectImmune(crownChoice, false))
                {
                    crownProtected.Add(crownChoice);
                    Audit("Crown resolved protection card=" + AuditCard(crownChoice));
                }
            }
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            if (Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1 &&
                link.IsActivateCode(K9Ripper) && link.ActivateLocation == CardLocation.MonsterZone &&
                link.ActivateDescription == StringId(K9Ripper, 1)))
                ripperNegateUsed = true;
            reactionStops.Clear();pendingResponseLink=0;
            ResetReaction();
            plannedRecycle=null;plannedBounce=null;plannedOption=-1;plannedMill=plannedRevive=plannedVisionDiscard=0;
            plannedFallenTarget=null;plannedFallenReviveTarget=null;plannedFallenExtra=0;
            plannedAmatsuOwn=plannedAmatsuEnemy=null;amatsuOwnChosen=amatsuEnemyChosen=false;
            plannedCamelliaTarget = null;
            plannedZekeFuel=plannedControlTarget=plannedEcclesiaTarget=plannedTyphonTarget=null;plannedRozeNegate=null;plannedRozeDecision=false;plannedSplitDecision=false;plannedSplitSelf=0;plannedSplitSources=-1;
            for(int i=1;i<Duel.CurrentChainInfo.Count;i++)
            {
                var x=Duel.CurrentChainInfo[i];var previous=Duel.CurrentChainInfo[i-1];
                if(x.ActivatePlayer!=1 || previous.ActivatePlayer!=0 || x.RelatedCard==null)continue;
                if(!IsCounterDescription(x))continue;
                bool spell=(previous.ActivateType&(int)CardType.Spell)!=0;
                bool monster=(previous.ActivateType&(int)CardType.Monster)!=0;
                if(x.IsActivateCode(84330567)) rulkallosUsed=true;
                else if(x.IsActivateCode(12381100))
                { if(spell)magiaSpellUsed=true;if(monster)magiaMonsterUsed=true; }
                else if(x.IsActivateCode(50954680,80453041))
                {if(monster)monsterCounterUsed.Add(x.RelatedCard);}
                else if(x.IsActivateCode(63767246))
                {if(spell)spellNegateUsed.Add(x.RelatedCard);}
                else
                {
                    spellNegateUsed.Add(x.RelatedCard);
                    monsterCounterUsed.Add(x.RelatedCard);
                    if(x.IsActivateCode(84815190))baronneUsed.Add(x.RelatedCard);
                }
            }
            InvalidateRoute();
            chainAudit.Clear();crownSelections.Clear();pendingDecision=null;rejectedOffers.Clear();
            // A Linkage/Link summon may offer a follow-up search in a new chain.
            // Keep its source-specific preference until the next real search.
            linkageTarget = tagTarget = recycleClicks = recyclePairs = announceId = dropletCount = 0;
            linkageFuel = null;
            plannedClearRoze = lemnisgateLethalClear = false;
            lemnisgateGraveLink = 0;
            stealAnchor = false;
            pendingCrown = pendingDropletTarget = pendingAnchor = null;
            pendingCrossoutLink = 0;
            plannedDropletCount = 0;
        }

        // Route evaluation is deliberately optimistic only about an empty / one known
        // beatable monster board. It never invents a draw or unknown opponent identity.
        // Actual legal offers and LP after each attack decide subsequent actions.
        public override void OnNewPhase() { base.OnNewPhase(); InvalidateRoute();rejectedOffers.Clear();
            zeroJustSummoned = zekeSummonTrigger = false;
            if(pendingDecision!=null){Audit("#"+pendingDecision.Number+" phaseChanged "+AuditState());pendingDecision=null;}
            Audit("phase "+AuditState()); }
        public override void OnPosChange(ClientCard card,int previousPosition,int currentPosition)
        {
            base.OnPosChange(card,previousPosition,currentPosition); InvalidateRoute();
            if(card != null && !card.IsFaceup()) {crownProtected.Remove(card);resolvedGrants.Remove(card);}
        }
        public override void OnDraw(int player) { base.OnDraw(player); if(player==1&&Own&&(enemyMaxxActive||enemyFuwalosActive>0))actualMaxxDraws++; InvalidateRoute(); }

        private int FirstDamage(int attack)
        {
            List<ClientCard> enemies = Enemy.GetMonsters();
            if (enemies.Count == 0) return attack;
            if (enemies.Count != 1 || !enemies[0].IsFaceup() || crownProtected.Contains(enemies[0]) ||
                !SafeBattleRemoval(enemies[0], attack)) return -1;
            return enemies[0].IsAttack() ? attack - Power(enemies[0]) : 0;
        }

        private int RayeDamage()
        {
            int first = FirstDamage(1500);
            if (first < 0 || rayeTagSpent || !Ready(CardId.Zero) || !Ready(CardId.Kagari) ||
                (!Ready(CardId.Hayate) && !Ready(CardId.Shizuku)) ||
                (!LiveLinkage && !Access(CardId.Linkage))) return 0;
            return first + 2000 + 2500 + 2500;
        }

        private int LinkageDamage()
        {
            if (!LiveLinkage || !Ready(CardId.Kagari) || !Ready(CardId.Zero) ||
                (!Ready(CardId.Hayate) && !Ready(CardId.Shizuku)) || rayeTagSpent || !CanSplit)
                return 0;
            int first = FirstDamage(1500);
            return first < 0 ? 0 : first + 2000 + 3000 + 1500;
        }

        private bool StarterInHand()
        {
            // Keep this test independent of threat ranking: that ranking itself
            // queries starter availability to estimate battle power.
            bool normal = !normalUsed && (Bot.GetMonsterCount() == 0 ||
                Open && Bot.GetMonsterCount() == 1 && IsAceLink(Ace) && !Ace.IsCode(CardId.Zero) && Ready(CardId.Zero)) &&
                (Has(CardId.Raye) || Has(CardId.Roze) || Has(CardId.Rota) && Bot.HasInDeck(CardId.Raye, CardId.Roze));
            return normal || Open && Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() ||
                Has(CardId.HornetDrones) && Open && (Ready(CardId.Kagari) || Ready(CardId.Zero)) ||
                Open && LiveLinkage &&
                (Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) ||
                 Bot.Hand.Any(c => c.IsSpell() && !c.IsCode(CardId.Linkage)));
        }

        // Hidden cards are not identified or assumed to be negates. They
        // justify preparing an available independent route before committing
        // to an effect-dependent OTK, but never delay direct attack lethal.
        private bool BattlePreparationAvailable()
        {
            if (!Main1 || Duel.Turn <= 1 || !Quiet || DirectLethal()) return false;
            bool risk = Enemy.GetSpells().Any(c => c.IsFacedown()) ||
                KnownPublicHandIds().Any(id=>id==19096726||id==CardId.AshBlossom||id==CardId.GhostBelle||
                    id==CardId.DrollLockBird||id==CardId.MaxxC||id==CardId.Fuwalos)||
                Enemy.GetMonsters().Any(LiveDisruptor);
            if (!risk) return false;
            if (Open && Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() &&
                Bot.HasInDeck(CardId.Linkage, CardId.HornetDrones, CardId.Raye, CardId.Roze, CardId.WidowAnchor))
                return true;
            if (Open && Has(CardId.HornetDrones) && !Bot.HasInMonstersZone(CardId.Zero) &&
                (Bot.GetMonsterCount() == 0 && Ready(CardId.Kagari) ||
                 Bot.GetMonsterCount() == 1 && Ready(CardId.Zero)))
                return true;
            if (Bot.GetMonsterCount() == 1 && Ace != null && Ace.IsCode(CardId.Raye, CardId.Roze) &&
                Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() &&
                (Ready(CardId.Hayate) || Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell)))
                return true;
            return false;
        }

        private bool ImmediateRoute()
        {
            if (BattlePreparationAvailable()) return false;
            if (!Main1 || Duel.Turn <= 1) return false;
            if (Enemy.GetMonsterCount() > 0)
            {
                var clear = FinishThroughBattle();
                return clear != null && clear.Damage >= Enemy.LifePoints &&
                    !Enemy.GetMonsters().Any(LiveDisruptor) && !Enemy.GetSpells().Any(c=>c.IsFacedown()) ||
                    Bot.GetMonsters().Any(c => c.IsCode(CardId.Hayate) && BattleReady(c) && !c.IsDisabled() && c.Attack >= Enemy.LifePoints) &&
                    !Enemy.GetMonsters().Any(LiveDisruptor);
            }
            var plan = CurrentFinish();
            if (plan != null && plan.Damage >= Enemy.LifePoints) return true;
            if (plan != null && Bot.GetMonsterCount() > 0) return false;
            // Evaluate a known hand starter with its actual summon allowance,
            // rather than assuming a fixed 8500 route on every empty board.
            if (Bot.GetMonsterCount() == 0 && !normalUsed && Has(CardId.Raye))
            {
                var opener = FinishSnapshot();
                if (opener != null)
                {
                    opener.Bodies.Add(new FinishBody { Id = CardId.Raye,SkyAce=true,CanSacrifice=true,Main = true, Atk = 1500 });
                    if (FinishAfterRoze(opener, FullBattleDepth).Damage >= opener.LP) return true;
                }
            }
            if (Open && !GraveRedirect(false) && !GraveRedirect(true) && LinkageDamage() >= Enemy.LifePoints &&
                (Bot.GetMonstersInExtraZone().Count > 0 || Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) ||
                 !Has(CardId.Engage) && !Has(CardId.Rota) && Bot.Hand.Any(c => c.IsSpell() && !c.IsCode(CardId.Linkage) && CanSpendCard(c)))) return true;
            return DirectLethal();
        }

        private void Trace(string route)
        {
            Logger.DebugWriteLine("[SkyStriker2026:OTK] " + route + " LP=" + Enemy.LifePoints + " phase=" + Duel.Phase);
        }

        private bool BattleReady(ClientCard c)
        {
            return c != null && c.IsFaceup() && c.IsAttack() && !c.Attacked && c.Attack > 0 && !crownProtected.Contains(c) && !Threatened(c);
        }

        private bool DirectLethal()
        {
            return Enemy.GetMonsterCount() == 0 &&
                Bot.GetMonsters().Where(BattleReady).Sum(c => Math.Max(0, c.Attack)) >= Enemy.LifePoints;
        }

        private bool AzaleaBattleRemoval(ClientCard attacker, ClientCard target)
        {
            return CanUseAzaleaBattle(attacker, target, false);
        }

        private bool CanUseAzaleaBattle(ClientCard attacker, ClientCard target, bool planned)
        {
            return attacker!=null&&attacker.IsCode(CardId.Azalea)&&!attacker.IsDisabled()&&
                !azaleaBattleSpent&&Spells>0&&!Bot.GetSpells().Concat(Enemy.GetSpells()).Any(c=>c.IsCode(47355498)&&c.IsFaceup()&&!c.IsDisabled())&&target!=null&&target.Controller==1&&
                CompatibleRemoval(target,RemovalMethod.Destroy,true,false)&&
                (planned || target.IsFacedown()||Power(target)+KnownBattleBoost(target)>=attacker.Attack||BattleProtected(target));
        }
        private bool ProfitableAttack(ClientCard c)
        {
            if (!BattleReady(c)) return false;
            var defenders = Enemy.GetMonsters();
            if (defenders.Count == 0) return true;
            if (c.IsCode(CardId.Hayate) && !c.IsDisabled()) return true;
            return defenders.Any(d => SafeBattleRemoval(d,c.Attack)||AzaleaBattleRemoval(c,d)) || CanProbeSetMonster(c);
        }

        private bool CanExpandExistingAce()
        {
            return !normalUsed && Open && Bot.GetMonsterCount() == 1 && Ace != null && IsAceLink(Ace) &&
                !Ace.IsCode(CardId.Zero) && (Ready(CardId.Zero) || CanPrepareRemovalLink()) &&
                (Has(CardId.Raye) || Has(CardId.Roze)) && (!LiveLinkage || CanPrepareRemovalLink());
        }

        private bool CanClearTyphonWithAzalea()
        {
            return !linkageLock && Ready(CardId.Azalea) && Bot.HasInMonstersZone(CardId.Typhon) &&
                (Bot.GetMonsterCount() == 1 && !normalUsed && (Has(CardId.Raye) || Has(CardId.Roze)) ||
                 Bot.GetMonsters().Any(c => c.IsCode(CardId.Raye, CardId.Roze)));
        }

        private bool EarlyBattleLethal()
        {
            if(!Main1||Duel.Turn<=1||!Quiet||Enemy.GetMonsters().Any(LiveDisruptor))return false;
            if(DirectLethal())return true;
            if((enemyMaxxActive||enemyFuwalosActive>0)&&!bothDrawLocked)return false;
            var finish=Enemy.GetMonsterCount()>0?FinishThroughBattle():CurrentFinish();
            if(finish!=null&&finish.Damage>=Enemy.LifePoints&&(finish.Action=="attack"||finish.Action=="clear-attack"||finish.Action=="trade-attack"||
                finish.Action=="azalea-attack"||finish.Action=="amatsu-attack"||
                finish.Action=="tag"&&Bot.HasInMonstersZone(CardId.Raye,true,false,true)&&!rayeTagSpent&&Ready(finish.Id)||
                finish.Action=="split"&&Bot.HasInMonstersZone(CardId.Zero,true,false,true)&&CanSplit||
                finish.Action=="linkage"&&Bot.GetMonsterCount()==0&&LiveLinkage&&Bot.GetSpells().Any(c=>(!c.IsCode(CardId.Linkage)||setThisTurn.Contains(c))&&!CannotReachGrave(c))) &&
                !Enemy.GetSpells().Any(c=>c.IsFacedown())&&!KnownPublicHandIds().Any(id=>id==19096726||id==CardId.AshBlossom||id==CardId.GhostBelle||id==CardId.DrollLockBird||id==CardId.MaxxC||id==CardId.Fuwalos))
            {Trace("battle root: available lethal before Main1 resource conversion "+finish.Damage);return true;}
            return false;
        }

        private bool StartBattle()
        {
            if (!Main1 || Duel.Turn <= 1 || !Quiet) return false;
            if (DirectLethal()) { Trace("Plan A: direct lethal"); return true; }
            if(Bot.GetMonsters().Any(a=>BattleReady(a) && Enemy.GetMonsters().Any(c=>CanClearReturningRule(c,a.Attack))))
            {Audit("battle goal: permanently clear returning floodgate");return true;}
            if (Bot.GetMonsters().Any(c => BattleReady(c) && c.IsCode(CardId.Hayate) &&
                !c.IsDisabled() && c.Attack >= Enemy.LifePoints) &&
                !Enemy.GetMonsters().Any(LiveDisruptor))
            { Trace("Plan A: Hayate direct lethal"); return true; }
            if (Bot.GetMonsters().Any(Threatened) || HasBorrowedMaterial() || CanConvertCamellia()) return false;
            if (BattlePreparationAvailable())
            { Trace("Plan A: develop independent route before Battle"); return false; }
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints)
            {
                // An effect-dependent clear is not guaranteed against visible
                // interaction. Let the remaining Main1 handlers prepare first.
                if(Enemy.GetMonsters().Any(LiveDisruptor) || Enemy.GetSpells().Any(c=>c.IsFacedown()))
                {Trace("Plan A: contested battle-clear; allow Main1 preparation");return false;}
                Trace("Plan A: battle-clear lethal " + through.Damage); return true;
            }
            var finish = CurrentFinish();
            if (finish != null && finish.Damage >= Enemy.LifePoints)
            { Trace("Plan A: battle lethal " + finish.Damage + " first=" + finish.Action); return true; }
            // Nonlethal attacks must not pre-empt available Main1 development.
            return false;
        }

        private bool FallbackBattle()
        {
            if (!Main1 || Duel.Turn <= 1 || !Quiet) return false;
            if (HasBorrowedMaterial() || CanConvertCamellia()) return false;
            if (!Bot.GetMonsters().Any(ProfitableAttack)) return false;
            if(MainRoutes().Any(a=>a.SelectedObjective!=RouteObjective.None||a.AttemptReason!=null))return false;
            Trace("Plan B: useful battle after Main1 development");
            return true;
        }

        private bool NormalAce()
        {
            if (!Main || !Quiet || normalUsed) return false;
            if (Bot.GetMonsterCount() != 0 &&
                !CanExpandExistingAce() && !CanClearTyphonWithAzalea() &&
                !(Bot.GetMonsterCount() == 1 && Bot.GetMonsters().Any(c => borrowedMonsters.Contains(c)) && Ready(CardId.Zeke))) return false;
            if (Card.IsCode(CardId.Roze) && Has(CardId.Raye)) return false;
            if (Card.IsCode(CardId.Roze) && Main1 && LinkageDamage() >= Enemy.LifePoints &&
                Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage))) return false;
            normalUsed = true;
            return true;
        }

        private bool Rota()
        {
            if (!Main || !Quiet || !DefaultCheckWhetherBotCanSearch()) return false;
            if (ImmediateRoute() || !Bot.HasInDeck(CardId.Raye, CardId.Roze)) return false;
            if(normalUsed&&!Has(CardId.Engage))return false;
            AI.SelectCard(Has(CardId.Raye)?CardId.Roze:CardId.Raye,CardId.Raye,CardId.Roze);
            return true;
        }

        private bool Engage()
        {
            if (!Main || !Quiet || !Open || !DefaultCheckWhetherBotCanSearch()) return false;
            if (Main1 && (SpellNegateCount() > 0 || KnownCounterTraps()>0) && !Has(CardId.Crown) &&
                Has(CardId.Upstart) && DefaultCheckWhetherBotCanDraw() &&
                !ImmediateRoute()) return false;
            // Engage can bait a visible negate while a normal starter remains.
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsterCount() == 0)
            {
                if (DirectLethal()) return false;
                var n = FinishSnapshot();
                if (n != null && n.Bodies.Count > 0)
                {
                    var before = FinishChoose(n, FullBattleDepth);
                    if (before.Damage >= n.LP && !BattlePreparationAvailable()) return false;
                    // Known search + the resolving Engage entering GY; no invented draw.
                    if (n.DeckLinks > 0)
                    {
                        var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                        var improved = FinishChoose(after, FullBattleDepth);
                        if (improved.Damage > before.Damage)
                        {
                            Trace("Engage before battle: " + before.Damage + " -> " + improved.Damage);
                            return true;
                        }
                    }
                }
                // With no body, allow the existing one-card Raye opener to retain
                // its optional Engage when its known route is already sufficient.
                if (n != null && n.Bodies.Count == 0 && ImmediateRoute() && Spells < 3 &&
                    Has(CardId.Raye)) return false;
            }
            return true;
        }

        private bool Drones()
        {
            if (!Main || !Quiet || !Open || ImmediateRoute()) return false;
            if (Bot.HasInMonstersZone(CardId.Zero)) return false;
            if (Main1 && (Has(CardId.Raye) || Has(CardId.Roze)) && Bot.GetMonsterCount() == 0 &&
                !(BattlePreparationAvailable() && Ready(CardId.Kagari))) return false;
            return Bot.GetMonsterCount() == 0 || Ready(CardId.Zero) || CanPrepareRemovalLink();
        }

        private bool DrawTalent() { return Main && Quiet && !ImmediateRoute() && !DefaultCheckWhetherCardIsNegated(Card); }

        private ClientCard TalentStealTarget()
        {
            if (!Main1 || !Open || Enemy.GetMonsterCount() == 0) return null;
            var candidates = Enemy.GetMonsters().Where(c => c.IsFaceup() && CompatibleRemoval(c, RemovalMethod.Control, false, false))
                .OrderByDescending(MustAddressThreat).ThenByDescending(Power).ToList();
            var target = candidates.FirstOrDefault();
            if (target == null) return null;
            int ownAttack = Bot.GetMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack));
            bool lethal = Enemy.GetMonsterCount() == 1 && target.IsAttack() && ownAttack + Math.Max(0, target.Attack) >= Enemy.LifePoints;
            bool material = Ready(CardId.Zeke) &&
                (Ace != null && !Ace.IsCode(CardId.Zero) && Bot.GetMonsterCount() == 1 ||
                 Bot.GetMonsterCount() == 0 && !normalUsed && (Has(CardId.Raye) || Has(CardId.Roze)));
            return lethal || material && MustAddressThreat(target) ? target : null;
        }
        private bool VisionResetOffer()
        {
            // Only the destroyed-card effect can be offered off the field.
            // The host checks the MST destruction condition and set legality.
            return (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed) &&
                (Desc(CardId.Vision, 1) || GenericTrigger);
        }

        private bool DrawVision()
        {
            if (VisionResetOffer())
                return !DefaultCheckWhetherCardIsNegated(Card);
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed ||
                Desc(CardId.Vision, 1)) return false;
            return Main && Quiet && !ImmediateRoute() && DefaultCheckWhetherBotCanDraw() &&
                Bot.Hand.Any(c => c != Card && c.HasType(CardType.QuickPlay) && CanSpendForDraw(c));
        }
        private bool DrawDesires()
        {
            if (!Main || !Quiet || ImmediateRoute() || StarterInHand() || Bot.Deck.Count < 12) return false;
            // A working field plus recovery is not a brick; do not banish ten to
            // chase marginal advantage. Reconsider when the engine is genuinely exhausted.
            if (Ace != null && (Bot.HasInGraveyard(CardId.Engage) || Has(CardId.Engage) ||
                CanSplit || Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell))) return false;
            return DefaultPotOfDesires();
        }
        private bool DrawUpstart()
        {
            if (!Main || !Quiet || ImmediateRoute() || !DefaultCheckWhetherBotCanDraw()) return false;
            if (Main1 && (SpellNegateCount() > 0 || KnownCounterTraps()>0) && (Has(CardId.Engage) || Has(CardId.Linkage) || Has(CardId.Rota))) return true;
            if (StarterInHand() || Enemy.LifePoints <= 1500 && Ace != null) return false;
            // Before giving the opponent 1000 LP, try free Kagari recovery first.
            if (Ace != null && Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell)) return false;
            // A live Drones/Kagari recovery line must be resolved before drawing
            // at the cost of 1000 opposing LP. A token is an engine resource too.
            if (Bot.HasInMonstersZone(CardId.Token) && Ready(CardId.Kagari)) return false;
            return true;
        }

        private bool SetBattleFuel()
        {
            return Main1 && Quiet && Bot.GetSpells().Count(c=>c.Sequence<5)<4 && Bot.GetMonsterCount() == 0 && LiveLinkage &&
                !(BattlePreparationAvailable() && Has(CardId.HornetDrones) && Ready(CardId.Kagari)) &&
                !Has(CardId.Raye) && !Has(CardId.Rota) && !Has(CardId.Engage) &&
                !Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) &&
                Card.IsSpell() && !Card.IsCode(CardId.Linkage) && CanSpendCard(Card);
        }

        private bool SetDefense()
        {
            if (!Main || !Quiet || !Card.HasType(CardType.QuickPlay)) return false;
            if(Bot.GetSpells().Count(c=>c.Sequence<5)>=4)
            {Audit("constraint: reserve spell zone for next turn");return false;}
            // HOPT disruptions: keep the second copy for a later turn or cost.
            if (Card.IsCode(CardId.Fallen, CardId.Crown, CardId.Crossout, CardId.Lemnisgate, CardId.Droplet) &&
                Bot.GetSpells().Any(c => c != Card && c.IsCode(Card.Id))) return false;
            return Card.IsCode(CardId.Lemnisgate, CardId.WidowAnchor, CardId.Linkage, CardId.Droplet,
                CardId.Crown, CardId.Fallen, CardId.Crossout) &&
                !(Card.IsCode(CardId.Linkage) && Bot.HasInMonstersZone(CardId.Shizuku) && Ready(CardId.Zero) &&
                  summonedLinks.Contains(CardId.Shizuku) && !KnownLiveTributeNegate() && SpellNegateCount() == 0 && !GraveRedirect(true) &&
                  Bot.Hand.Count(c => c.IsCode(CardId.Linkage)) == 1);
        }

        private bool Raye()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if(rayeReviveSpent)return false;
                var planned=PlanNativeOwnTrigger(CardId.Raye,1);
                if(planned.HasValue)return planned.Value;
                return Bot.GetMonsterCount()==0||!Own;
            }
            if (Card.Location != CardLocation.MonsterZone || rayeTagSpent) return false;
            int next = 0;
            ChainInfo hostile = Duel.CurrentChainInfo.LastOrDefault();
            if (Battle && Card.IsAttack() && !rayeReviveSpent && hostile != null &&
                hostile.ActivatePlayer == 1 && hostile.IsActivateCode(44095762))
            {
                // Mirror Force destroys all attack-position monsters, including the
                // incoming Link. Use a spare Link so Raye can revive from GY after it
                // is destroyed, rather than sacrifice Zero and its engine.
                next = Ready(CardId.Shizuku) ? CardId.Shizuku :
                    Ready(CardId.Hayate) ? CardId.Hayate : Ready(CardId.Amatsu) ? CardId.Amatsu : 0;
                if (next != 0) Logger.DebugWriteLine("[SkyStriker2026:react] Mirror Force: tag for Raye graveyard recovery");
            }
            else if (Threatened(Card) && !PendingNonTargetMonsterEffect())
            {
                // Dimensional Prison / targeted removal: preserve the body on EITHER turn.
                // This is an escape, not a claim that the interrupted attack dealt damage.
                next = Own && Ready(CardId.Zero) && !zeroSpent ? CardId.Zero :
                    !Own && Ready(CardId.Amatsu) ? CardId.Amatsu : BestFinalLink();
                if (next != 0) Logger.DebugWriteLine("[SkyStriker2026:react] Raye escapes hostile target");
            }
            else if (Battle && Quiet && (Card.Attacked||Enemy.GetMonsterCount()>0))
            {
                var plan = CurrentFinish();
                if (plan != null)
                {
                    if(plan.Action!="tag")return false;
                    if(plan.Damage<Enemy.LifePoints&&(!SafeDamageConversion(plan.Id)||FinishUtility(plan)<=0))return false;
                    next=plan.Id;
                }
                else if (Enemy.GetMonsterCount() == 0 && LiveLinkage && CanSplit && Ready(CardId.Kagari) && Ready(CardId.Zero) &&
                    Enemy.LifePoints <= 6500 + Spells * 100)
                    next = CardId.Kagari; // Raye + Linkage: preserve Zero's split for the last two attacks.
                else if (Ready(CardId.Zero) && !zeroSpent && (LiveLinkage || Access(CardId.Linkage)))
                    next = CardId.Zero;
                else next = BestFinalLink();
            }
            else if (UnderLosingAttack(Card))
            {
                if (AlreadyCovered(Enemy.BattlingMonster)) return false;
                next = DefensiveTag();
            }
            else if (Game8AmatsuWindow())
                next = CardId.Amatsu;
            else if (!Own && Quiet && Duel.Phase == DuelPhase.End)
                next = Ready(CardId.Shizuku) ? CardId.Shizuku : BestFinalLink();
            if (next == 0) return false;
            tagTarget = next;
            Trace("Raye tag to " + next);
            return true;
        }

        // Bounded direct-damage lookahead. Rebuild from the real duel state on
        // every offer; never assume an opponent response or a future draw.
        private sealed class FinishBody
        {
            public int Id, Atk;
            public bool Main, Attacked, Kagari, Disabled, SkyAce, DirectAllowed, DestructionProtected, CanSacrifice, BattleTradeSafe;
            public FinishBody Copy() { return (FinishBody)MemberwiseClone(); }
        }
        private sealed class FinishBlocker
        {
            public int Strength, BoardValue;
            public bool Known, AttackPosition, BattleRemovable, Destroyable, TargetDestroyable, TradeSafe;
        }
        private static void AddFinishBlocker(FinishState n,ClientCard c,int power,bool destroyable,bool battleRemovable)
        {
            // Unknown DEF is never treated as zero. Destruction is still
            // possible without knowing a concealed card's identity.
            n.RemainingBlockers|=1<<n.Blockers.Count;
            n.Blockers.Add(new FinishBlocker{Strength=power,Known=c.IsFaceup(),AttackPosition=c.IsAttack(),
                BattleRemovable=c.IsFaceup()&&battleRemovable,Destroyable=destroyable,
                TradeSafe=c.IsFaceup()&&battleRemovable&&c.HasType(CardType.Normal),
                TargetDestroyable=destroyable&&!c.IsShouldNotBeTarget()&&!c.IsShouldNotBeMonsterTarget(),
                BoardValue=550+Math.Min(500,Math.Max(0,power)/6)});
        }
        private sealed class FinishState
        {
            public List<FinishBlocker> Blockers=new List<FinishBlocker>();
            public int RemainingBlockers;
            public List<FinishBody> Bodies = new List<FinishBody>();
            public int LP, Spells, Links, GraveLinks, DeckLinks, Fuel, Mask;
            public int DeckMillSpells,DeckMillRaye,DeckMillRoze;
            public bool Tag, Split, SplitBlocked, RayeGY, RozeGY, ZeroGY, RayeAccess, RozeAccess, RozeHand, CanSearch;
            public bool AzaleaSpent, AmatsuSpent, SpellFuel;
            public FinishState Copy()
            {
                var n = (FinishState)MemberwiseClone();
                n.Bodies = Bodies.Select(b => b.Copy()).ToList();
                return n;
            }
        }
        private sealed class FinishPlan
        {
            public int Damage, Steps, Id, Target=-1, AttackerIndex=-1, SacrificeIndex=-1, BoardGain, ResourceLoss;
            public string Action = "";
            public FinishPlan Next; // immutable witness tail, same bounded search/cache
            public bool ClearRoze;
        }
        private static readonly int[] FinishIds = { CardId.Zero, CardId.Kagari, CardId.Hayate, CardId.Shizuku };
        private int FinishBit(int id) { return 1 << Array.IndexOf(FinishIds, id); }
        private FinishState FinishSnapshot() { return BuildFinishSnapshot(false); }
        private FinishState BuildFinishSnapshot(bool afterBoardClear)
        {
            if (!Own || GraveRedirect(false) || GraveRedirect(true) || !afterBoardClear && Enemy.GetMonsterCount() != 0 ||
                Bot.GetSpells().Concat(Enemy.GetSpells()).Any(c=>c.IsFaceup()&&!c.IsDisabled()&&c.IsCode(47355498,58921041,61740673,68462976)) ||
                Bot.GetMonsters().Any(c => !c.IsFaceup() || !IsAce(c)&&!borrowedMonsters.Contains(c))) return null;
            var n = new FinishState
            {
                LP = Enemy.LifePoints, Spells = Spells, CanSearch=DefaultCheckWhetherBotCanSearch(),
                AzaleaSpent=azaleaBattleSpent,AmatsuSpent=amatsuBattleSpent,
                Links = DefaultCheckWhetherCardIdIsNegated(CardId.Linkage)?0:
                    (Bot.GetSpells().Count(c=>c.Sequence<5)<5?Bot.Hand.Count(c=>c.IsCode(CardId.Linkage)):0)+
                    Bot.GetSpells().Count(c=>c.IsCode(CardId.Linkage)&&!setThisTurn.Contains(c)&&!c.IsDisabled()&&!infiniteImpermanenceNegatedColumns.Contains(c.Sequence)),
                GraveLinks = Bot.Graveyard.Count(c => c.IsCode(CardId.Linkage)),
                DeckLinks = Bot.GetCardCountInDeck(CardId.Linkage),
                DeckMillSpells=RouteSearches.Where(id=>RouteSkySpell(id)&&id!=CardId.Linkage).Sum(id=>Bot.GetCardCountInDeck(id)),
                DeckMillRaye=Bot.GetCardCountInDeck(CardId.Raye),DeckMillRoze=Bot.GetCardCountInDeck(CardId.Roze),
                SpellFuel = Bot.GetSpells().All(c => c.IsSpell()),
                Fuel = Bot.GetSpells().Count(c => !c.IsCode(CardId.Linkage)||setThisTurn.Contains(c)),
                Tag = !rayeTagSpent&&!typhonSummonLocked&&!DefaultCheckWhetherCardIdIsNegated(CardId.Raye),
                Split = !zeroSpent&&!DefaultCheckWhetherCardIdIsNegated(CardId.Zero), SplitBlocked=typhonSummonLocked||GroupSummonBlocked(),
                RayeGY = Bot.HasInGraveyard(CardId.Raye), RozeGY = Bot.HasInGraveyard(CardId.Roze),
                ZeroGY = Bot.HasInGraveyard(CardId.Zero),
                RayeAccess = Access(CardId.Raye), RozeAccess = Access(CardId.Roze),
                RozeHand = !rozeHandSpent && !typhonSummonLocked && !DefaultCheckWhetherCardIdIsNegated(CardId.Roze) && Has(CardId.Roze)
            };
            foreach (int id in FinishIds)
                // A Link summoned on a PREVIOUS turn does not consume this turn's
                // summon allowance. Its next copy becomes legal when the old body leaves.
                if (!typhonSummonLocked&&Ready(id)) n.Mask |= FinishBit(id);
            foreach (var c in Bot.GetMonsters())
                n.Bodies.Add(new FinishBody { Id = c.Id,SkyAce=IsAce(c),DirectAllowed=!Battle||c.CanDirectAttack,
                    DestructionProtected=EffectDestructionProtected(c),CanSacrifice=IsAce(c)&&!c.IsShouldNotBeTarget()&&!c.IsShouldNotBeMonsterTarget(),
                    BattleTradeSafe=(c.IsCode(CardId.Raye,CardId.Roze)||c.HasType(CardType.Normal))&&!BattleProtected(c),
                    Main = c.Sequence < 5, Attacked = c.Attacked || !c.IsAttack() || crownProtected.Contains(c) || Threatened(c),
                    Disabled = c.IsDisabled() || crownProtected.Contains(c), Kagari = c.IsCode(CardId.Kagari) && !c.IsDisabled() && !crownProtected.Contains(c),
                    Atk = Math.Max(0, c.Attack) - (c.IsCode(CardId.Kagari) && !c.IsDisabled() ? Spells * 100 : 0) });
            return n;
        }
        private FinishState CombatFinishSnapshot()
        {
            var n=BuildFinishSnapshot(true);if(n==null)return null;
            bool opening=Enemy.Graveyard.Any(PublicDestructionReplacement);
            foreach(var c in Enemy.GetMonsters())AddFinishBlocker(n,c,Power(c)+KnownBattleBoost(c),
                ZeroDestroyTarget(c)&&!(opening&&c.HasType(CardType.Fusion)),!BattleProtected(c));
            return n;
        }
        private static int FinishAttack(FinishState n, FinishBody b)
        { return Math.Max(0, b.Atk + (b.Kagari ? n.Spells * 100 : 0)); }
        private static void FinishSend(FinishState n, int index)
        {
            int id = n.Bodies[index].Id;
            if (id == CardId.Raye) { n.RayeGY = true; n.RayeAccess = true; }
            if (id == CardId.Roze) { n.RozeGY = true; n.RozeAccess = true; }
            if (id == CardId.Zero) n.ZeroGY = true;
            n.Bodies.RemoveAt(index);
        }
        private void FinishSummon(FinishState n, int id, bool linkage)
        {
            n.Mask &= ~FinishBit(id);
            bool dark = n.RayeGY || n.Bodies.Any(b => b.Id == CardId.Raye);
            bool light = n.RozeGY || n.ZeroGY || id == CardId.Zero ||
                n.Bodies.Any(b => b.Id == CardId.Roze || b.Id == CardId.Zero);
            bool disabled=DefaultCheckWhetherCardIdIsNegated(id);
            n.Bodies.Add(new FinishBody { Id = id,SkyAce=true,CanSacrifice=true,DirectAllowed=id==CardId.Hayate&&!disabled, Main = false, Disabled=disabled, Kagari = id == CardId.Kagari&&!disabled,
                Atk = (id == CardId.Zero ? 2000 : 1500) + (linkage && dark && light ? 1000 : 0) });
        }
        private static bool BetterFinish(FinishPlan a, FinishPlan b, int lp)
        {
            bool al = a.Damage >= lp, bl = b.Damage >= lp;
            if (al != bl) return al;
            if(al){if(a.Steps!=b.Steps)return a.Steps<b.Steps;return a.ResourceLoss<b.ResourceLoss;}
            int av=FinishUtility(a),bv=FinishUtility(b);
            if(av!=bv)return av>bv;
            if(a.ResourceLoss!=b.ResourceLoss)return a.ResourceLoss<b.ResourceLoss;
            if(a.Damage!=b.Damage)return a.Damage>b.Damage;
            return a.Steps<b.Steps;
        }
        private static int FinishUtility(FinishPlan plan)
        {return plan.Damage+plan.BoardGain-plan.ResourceLoss-plan.Steps*8;}
        private static FinishPlan FinishWrap(FinishPlan next, string action, int id, int damage, bool clear,
            int target=-1,int attacker=-1,int sacrifice=-1,int boardGain=0,int resourceLoss=0)
        {
            return new FinishPlan { Damage = damage + next.Damage, Steps = next.Steps + 1,
                Id = id, Action = action, Next=next, ClearRoze = clear,Target=target,AttackerIndex=attacker,SacrificeIndex=sacrifice,
                BoardGain=boardGain+next.BoardGain,ResourceLoss=resourceLoss+next.ResourceLoss };
        }
        // Each root query owns its cache; no predictions survive a real action,
        // interruption, or another duel. Limit retained entries, not legal offers.
        private Dictionary<string, FinishPlan> finishCache;
        // A battle starts with at most seven bodies. Each remaining Link name
        // can be summoned once. Split adds two pilots and hand Roze adds one.
        // Allow an attack and a mill per body, a summon and a recovery per
        // Link, plus split and Roze. No modeled action restores those uses.
        private static readonly int FullBattleDepth = 2 * (7 + FinishIds.Length + 3)
            + 2 * FinishIds.Length + 2;

        private string FinishKey(FinishState n, int depth)
        {
            return depth + ":" + n.LP + ":" + n.Spells + ":" + n.Links + ":" + n.GraveLinks +
                ":" + n.DeckLinks + ":" + n.DeckMillSpells + ":" + n.DeckMillRaye + ":" + n.DeckMillRoze + ":" + n.Fuel + ":" + n.SpellFuel + ":" + n.Mask + ":" +
                (n.Tag ? 1 : 0) + (n.Split ? 1 : 0) + (n.SplitBlocked ? 1 : 0) + (n.RayeGY ? 1 : 0) +
                (n.RozeGY ? 1 : 0) + (n.ZeroGY ? 1 : 0) + (n.RayeAccess ? 1 : 0) +
                (n.RozeAccess ? 1 : 0) + (n.RozeHand ? 1 : 0) + (n.CanSearch ? 1 : 0) + ":" +
                n.AzaleaSpent+":"+n.AmatsuSpent+":"+n.RemainingBlockers+":"+string.Join(";",n.Blockers.Select(b=>b.Strength+","+b.BoardValue+","+b.Known+b.AttackPosition+b.BattleRemovable+b.Destroyable+b.TargetDestroyable+b.TradeSafe))+":"+
                string.Join(";", n.Bodies.Select(b => b.Id + "," + b.Atk + "," +
                    (b.Main ? 1 : 0) + (b.Attacked ? 1 : 0) + (b.Kagari ? 1 : 0) + (b.Disabled ? 1 : 0)+","+b.SkyAce+b.DirectAllowed+b.DestructionProtected+b.CanSacrifice+b.BattleTradeSafe));
        }

        private FinishPlan FinishChoose(FinishState n, int depth)
        {
            bool root=finishCache==null;
            bool owner=false;
            if(root)
            {
                owner=EnterSearch();
                finishCache=searchBudget.Combat;
            }
            try
            {
                if (depth <= 0 || n.LP <= 0 || SearchExpired())
                    return new FinishPlan();
                // Excess depth is immaterial. Each unused Link permits a summon,
                // recovery, attack and mill. Split adds two bodies, hand Roze one.
                // Keep a genuinely shorter horizon distinct.
                int horizon = 2 * n.Bodies.Count(b => !b.Attacked) + (n.Split ? 5 : 0) + (n.RozeHand ? 3 : 0);
                for (int mask = n.Mask; mask != 0; mask &= mask - 1)
                    horizon += 4;
                string key = FinishKey(n, Math.Min(depth, horizon));
                FinishPlan result;
                if (finishCache.TryGetValue(key, out result))
                {
                    searchBudget.CombatHits++;
                    return result;
                }
                searchBudget.FinishWork++;
                result = FinishChooseCore(n, depth);
                // A cutoff can only give a lower bound. Never cache a partial
                // continuation as an exact solution for another query.
                if (searchBudget.TimedOut)
                    return result;
                finishCache[key] = result;
                return result;
            }
            finally
            {
                if(root){finishCache=null;LeaveSearch(owner);}
            }
        }

        // Explicit battle actions, including non-damaging removal, with
        // conservative outcomes for unknown DEF and attack replay.
        private IEnumerable<FinishPlan> FinishAttackEdges(FinishState n,int i,int depth)
        {
            if(depth<=0 || SearchExpired())yield break;
            var b=n.Bodies[i];
            int atk=FinishAttack(n,b);
            if(b.Attacked||atk<=0)yield break;
            if(n.RemainingBlockers==0||b.Id==CardId.Hayate&&!b.Disabled&&b.DirectAllowed)
            {
                var q=n.Copy();q.Bodies[i].Attacked=true;q.LP-=atk;
                var tail=b.Id==CardId.Hayate&&!b.Disabled?FinishAfterHayate(q,depth-1):FinishChoose(q,depth-1);
                yield return FinishWrap(tail,"attack",b.Id,atk,false,attacker:i);
            }
            for(int target=0;target<n.Blockers.Count;target++)
            {
                if((n.RemainingBlockers&(1<<target))==0)continue;
                var blocker=n.Blockers[target];
                if(blocker.Known&&blocker.BattleRemovable&&atk>blocker.Strength)
                {
                    var q=n.Copy();q.Bodies[i].Attacked=true;q.RemainingBlockers&=~(1<<target);
                    int damage=blocker.AttackPosition?atk-blocker.Strength:0;q.LP-=damage;
                    var tail=b.Id==CardId.Hayate&&!b.Disabled?FinishAfterHayate(q,depth-1):FinishChoose(q,depth-1);
                    yield return FinishWrap(tail,"clear-attack",b.Id,damage,false,target,i,boardGain:blocker.BoardValue);
                }
                if(blocker.Known&&blocker.AttackPosition&&blocker.TradeSafe&&b.BattleTradeSafe&&atk==blocker.Strength)
                {
                    var q=n.Copy();q.RemainingBlockers&=~(1<<target);FinishSend(q,i);
                    yield return FinishWrap(FinishChoose(q,depth-1),"trade-attack",b.Id,0,false,target,i,
                        boardGain:blocker.BoardValue,resourceLoss:900);
                }
                if(b.Disabled)continue;
                if(b.Id==CardId.Azalea&&!n.AzaleaSpent&&n.Spells>0&&blocker.Destroyable)
                {
                    var q=n.Copy();q.AzaleaSpent=true;q.Bodies[i].Attacked=true;q.Spells--;
                    if(n.Spells<=n.GraveLinks)q.GraveLinks=Math.Max(0,q.GraveLinks-1);
                    q.RemainingBlockers&=~(1<<target);
                    yield return FinishWrap(FinishChoose(q,depth-1),"azalea-attack",b.Id,0,false,target,i,
                        boardGain:blocker.BoardValue,resourceLoss:180);
                }
                if(b.Id==CardId.Amatsu&&!n.AmatsuSpent&&blocker.TargetDestroyable)
                {
                    for(int own=0;own<n.Bodies.Count;own++)
                    {
                        var sacrifice=n.Bodies[own];if(!sacrifice.SkyAce||!sacrifice.CanSacrifice)continue;
                        var q=n.Copy();q.AmatsuSpent=true;q.Bodies[i].Attacked=true;
                        q.RemainingBlockers&=~(1<<target);
                        int loss=sacrifice.DestructionProtected?0:sacrifice.Id==CardId.Zero?1600:
                            sacrifice.Id==CardId.Raye||sacrifice.Id==CardId.Roze?900:850;
                        if(!sacrifice.DestructionProtected)FinishSend(q,own);
                        yield return FinishWrap(FinishChoose(q,depth-1),"amatsu-attack",b.Id,0,false,target,i,own,
                            boardGain:blocker.BoardValue,resourceLoss:loss);
                    }
                }
            }
        }
        private FinishPlan FinishChooseCore(FinishState n, int depth)
        {
            var best = new FinishPlan();
            if (depth <= 0 || n.LP <= 0) return best;
            for (int i = 0; i < n.Bodies.Count && !SearchExpired(); i++)
            {
                var b = n.Bodies[i];
                foreach(var attack in FinishAttackEdges(n,i,depth))
                    if(BetterFinish(attack,best,n.LP))best=attack;
                if (b.Id == CardId.Raye && !b.Disabled && n.Tag && (b.Attacked||n.RemainingBlockers!=0) && !n.Bodies.Any(c => !c.Main))
                {
                    foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                    {
                        var q = n.Copy(); q.Tag = false; FinishSend(q, i); FinishSummon(q, id, false);
                        var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "tag", id, 0, false,resourceLoss:300);
                        if (BetterFinish(a, best, n.LP)) best = a;
                    }
                }
                if (b.Id == CardId.Zero && !b.Disabled && (b.Attacked||n.RemainingBlockers!=0) && n.Split && !n.SplitBlocked && n.RayeAccess && n.RozeAccess &&
                    n.Bodies.Count(c => c.Main)-(b.Main?1:0) <= 3)
                {
                    for(int target=-2;target<n.Blockers.Count;target++)
                    {
                        if(target>=0&&((n.RemainingBlockers&(1<<target))==0||!n.Blockers[target].Destroyable))continue;
                        bool clear=target==-2;
                        var q=n.Copy();q.Split=false;FinishSend(q,i);
                        q.RayeGY=false;q.RozeGY=clear;
                        q.Bodies.Add(new FinishBody{Id=CardId.Raye,SkyAce=true,CanSacrifice=true,Main=true,Atk=1500,BattleTradeSafe=true,Disabled=DefaultCheckWhetherCardIdIsNegated(CardId.Raye)});
                        if(!clear)q.Bodies.Add(new FinishBody{Id=CardId.Roze,SkyAce=true,CanSacrifice=true,Main=true,Atk=1500,BattleTradeSafe=true,Disabled=DefaultCheckWhetherCardIdIsNegated(CardId.Roze)});
                        if(target>=0)q.RemainingBlockers&=~(1<<target);
                        var a=FinishWrap(FinishAfterRoze(q,depth-1),"split",CardId.Zero,0,clear,target>=0?target:-1,
                            boardGain:target>=0?n.Blockers[target].BoardValue:0,resourceLoss:clear?950:550);
                        if(BetterFinish(a,best,n.LP))best=a;
                    }
                }
            }
            if (!SearchExpired() && n.Links > 0 && !n.Bodies.Any(b => b.Main) &&
                (n.Bodies.Count == 0 ? n.Fuel > 0 : n.Bodies.Count == 1 && (n.Bodies[0].Attacked||n.RemainingBlockers!=0)))
            {
                foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                {
                    // Linkage can replace an old copy with a fresh copy of the same
                    // name, provided the turn's summon allowance is unused.
                    var q = n.Copy(); q.Links--; q.GraveLinks++; q.Spells++;
                    if (q.Bodies.Count > 0) FinishSend(q, 0);
                    else
                    {
                        q.Fuel--;
                        // Count Kagari's bonus only when every possible payment is a Spell.
                        if (q.SpellFuel)
                            q.Spells++;
                    }
                    FinishSummon(q, id, true);
                    var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "linkage", id, 0, false,resourceLoss:750);
                    if (BetterFinish(a, best, n.LP)) best = a;
                }
            }
            return best;
        }
        // c8491308 EVENT_BATTLED: optional mill resolves after the attack.
        // Branch on known Deck cards; no invented draw or extra summon.
        private bool FinishMill(FinishState n,int id)
        {
            if(id==CardId.Linkage && n.DeckLinks>0)
            {n.DeckLinks--;n.GraveLinks++;n.Spells++;return true;}
            if(id==CardId.Raye && n.DeckMillRaye>0)
            {n.DeckMillRaye--;n.RayeGY=n.RayeAccess=true;return true;}
            if(id==CardId.Roze && n.DeckMillRoze>0)
            {n.DeckMillRoze--;n.RozeGY=n.RozeAccess=true;return true;}
            if(id!=CardId.Linkage && RouteSkySpell(id) && n.DeckMillSpells>0)
            {n.DeckMillSpells--;n.Spells++;return true;}
            return false;
        }
        private FinishPlan FinishAfterHayate(FinishState n,int depth)
        {
            var best=FinishChoose(n,depth);
            if(depth<=0||n.LP<=0)return best;
            // All non-Linkage Sky spells are equivalent for this battle-only
            // projection: one additional spell for Kagari.
            foreach(int id in new[]{CardId.Linkage,CardId.Engage,CardId.Raye,CardId.Roze})
            {
                var q=n.Copy();if(!FinishMill(q,id))continue;
                var route=FinishWrap(FinishChoose(q,depth-1),"mill",id,0,false);
                if(BetterFinish(route,best,n.LP))best=route;
            }
            return best;
        }
        private ClientCard BattleMillChoice(IList<ClientCard> cards)
        {
            bool owner=EnterSearch();
            try{return BattleMillChoiceCore(cards);}finally{LeaveSearch(owner);}
        }
        private ClientCard BattleMillChoiceCore(IList<ClientCard> cards)
        {
            if(!Own||!Battle)return null;
            var state=CombatFinishSnapshot();if(state==null)return null;
            var baseline=FinishChoose(state,FullBattleDepth);FinishPlan best=baseline;
            ClientCard chosen=null;
            foreach(var c in cards.Where(c=>c.Controller==0&&c.Location==CardLocation.Deck))
            {
                var q=state.Copy();if(!FinishMill(q,c.Id))continue;
                var plan=FinishChoose(q,FullBattleDepth);
                if(BetterFinish(plan,best,state.LP)){best=plan;chosen=c;}
            }
            if(chosen!=null)Audit("Hayate battle mill="+chosen.Id+" projected remaining damage="+best.Damage+" LP="+state.LP);
            return chosen;
        }
        private FinishPlan FinishAfterRoze(FinishState n, int depth)
        {
            var best = FinishChoose(n, depth);
            if (depth <= 0 || !n.RozeHand || n.Bodies.Count(b => b.Main) >= 5) return best;
            var z = n.Copy(); z.RozeHand = false;
            z.Bodies.Add(new FinishBody { Id = CardId.Roze,SkyAce=true,CanSacrifice=true,Main = true, Atk = 1500 });
            var extend = FinishWrap(FinishChoose(z, depth - 1), "roze", CardId.Roze, 0, false,resourceLoss:350);
            return BetterFinish(extend, best, n.LP) ? extend : best;
        }

        private FinishPlan FinishAfterSummon(FinishState n, int id, int depth)
        {
            var best = FinishAfterRoze(n, depth);
            if (depth <= 0||DefaultCheckWhetherCardIdIsNegated(id)) return best;
            var q = n.Copy();
            if (id == CardId.Kagari && q.GraveLinks > 0)
            {
                q.GraveLinks--; q.Spells--; q.Links++;
            }
            else if (id == CardId.Zero && q.Split && (q.GraveLinks > 0 || q.CanSearch&&q.DeckLinks > 0))
            {
                q.Split = false; q.Links++;
                if (q.CanSearch&&q.DeckLinks > 0) q.DeckLinks--;
                else { q.GraveLinks--; q.Spells--; }
            }
            else return best;
            var a = FinishWrap(FinishAfterRoze(q, depth - 1), "recover", id, 0, false,resourceLoss:-250);
            return BetterFinish(a, best, n.LP) ? a : best;
        }
        // One visible, battle-removable monster: simulate the attack that
        // clears it, then replan the remaining direct damage. No hidden DEF.
        private FinishPlan FinishThroughBattle()
        {
            if(!Own||Enemy.GetMonsterCount()==0)return null;
            var n=CombatFinishSnapshot();
            return n==null?null:FinishChoose(n,FullBattleDepth);
        }

        private FinishPlan CurrentFinish()
        {
            var n=Battle?CombatFinishSnapshot():FinishSnapshot();
            return n==null?null:FinishChoose(n,FullBattleDepth);
        }
        private bool PreferFinishRecovery(int id)
        {
            var n = CombatFinishSnapshot();
            if (n == null) return true;
            return FinishAfterSummon(n, id, FullBattleDepth).Action == "recover";
        }
        private bool RecoveryForLethal(int id)
        {
            var n = CombatFinishSnapshot();
            if (n == null) return false;
            var p = FinishAfterSummon(n, id, FullBattleDepth);
            return p.Action == "recover" && p.Damage >= n.LP;
        }
        private bool plannedClearRoze, lemnisgateLethalClear;
        private int lemnisgateGraveLink;

        // Search is not worthless just because it adds no damage. When the
        // already-available battle line is lethal, take a real resource if
        // the shared HOPT and possible loss of a GY spell do not break it.
        private bool ZeroSearchKeepsLethal(FinishState state,int id,bool grave)
        {
            if(state==null||!RouteSkySpell(id)||!grave&&!state.CanSearch)return false;
            var q=state.Copy();q.Split=false;
            if(grave)q.Spells=Math.Max(0,q.Spells-1);
            if(id==CardId.Linkage)
            {
                if(grave){if(q.GraveLinks<=0)return false;q.GraveLinks--;}
                else{if(q.DeckLinks<=0)return false;q.DeckLinks--;}
                q.Links++;
            }
            return FinishChoose(q,FullBattleDepth).Damage>=q.LP;
        }
        private bool ZeroHasLethalSearch()
        {
            var state=CombatFinishSnapshot();
            if(state==null)return false;
            // Never invent a search target; only tracked Deck or actual GY.
            foreach(int id in RouteSearches.Where(RouteSkySpell))
                if(Bot.HasInDeck(id)&&ZeroSearchKeepsLethal(state,id,false)||
                    Bot.HasInGraveyard(id)&&ZeroSearchKeepsLethal(state,id,true))return true;
            return false;
        }
        private bool ZeroNeedsSplitThisTurn(ClientCard zero)
        {
            if(PendingBoardRemoval(zero))return true;
            var attacker=Enemy.BattlingMonster;
            // A replacement summoned during an attack can already wall the
            // attacker. Do not discard the optional search for a stale attack.
            if(Bot.UnderAttack&&attacker!=null&&!AlreadyCovered(attacker)&&
                attacker.GetAttackPower()+KnownBattleBoost(attacker)>=Power(zero))return true;
            if(SurvivalRisk())return true;
            bool main=Duel.Phase==DuelPhase.Main1||Duel.Phase==DuelPhase.Main2;
            return main&&Enemy.GetMonsters().Any(c=>LiveDisruptor(c)&&ZeroDestroyTarget(c));
        }
        private bool Zero()
        {
            if (zeroSpent || DefaultCheckWhetherCardIsNegated(Card)) return false;
            bool search = Desc(CardId.Zero, 0) || GenericTrigger && zeroJustSummoned &&
                Card.Location == CardLocation.MonsterZone && Bot.GetMonsters().Contains(Card);
            if (search)
            {
                zeroJustSummoned = false;
                if(plannedZeroSearch.HasValue){bool use=plannedZeroSearch.Value;plannedZeroSearch=null;Audit("planner Zero search="+use);return use;}
                if((Battle||Main1&&Duel.Turn>1)&&ZeroHasLethalSearch())
                {Audit("Zero search: legal resource retains projected lethal without split");return true;}
                if(Battle && CanSplit)
                {
                    var live=CombatFinishSnapshot();
                    if(live!=null)
                    {
                        var keep=FinishChoose(live,FullBattleDepth);
                        var spend=live.Copy();spend.Split=false;
                        if(keep.Damage>=live.LP && FinishChoose(spend,FullBattleDepth).Damage<live.LP &&
                            !RecoveryForLethal(CardId.Zero))
                        {Audit("Zero hold search: split is required for lethal");return false;}
                    }
                }
                if ((Battle || Main1 && Duel.Turn > 1) && Enemy.GetMonsterCount() == 0 &&
                    (Access(CardId.Linkage) || CanSplit))
                {
                    var n = FinishSnapshot();
                    if (n != null && FinishAfterSummon(n, CardId.Zero, FullBattleDepth).Damage < n.LP)
                        return true; // nonlethal: preserve follow-up instead of forcing split
                    return PreferFinishRecovery(CardId.Zero);
                }
                if (Main1 && Enemy.GetMonsterCount() > 1 && Enemy.GetMonsters().Any(c => c.IsFacedown() || BattleProtected(c))) return true;
                if (!Own && CanSplit && ZeroNeedsSplitThisTurn(Card))
                { Trace("reserve Zero split for defense"); return false; }
                // Kagari/other Linkage opener must reserve the shared HOPT for split.
                if (Own && Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2 && CanSplit &&
                    (!rayeTagSpent || summonedLinks.Contains(CardId.Kagari) && Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= Card.Attack + 3000) &&
                    (summonedLinks.Contains(CardId.Kagari) || LiveLinkage || Battle))
                { Trace("decline Zero search; reserve split"); return false; }
                return true;
            }
            if (!Desc(CardId.Zero, 1) || !CanSplit) return false;
            if(PendingBoardRemoval(Card)){Audit("Zero split: pending removal threatens board");return true;}
            if(SplitLocksLiveAnchor() && !Threatened(Card) && !Bot.UnderAttack)
            {Audit("Zero hold: split closes Anchor against known direct-attack threat");return false;}
            if (Battle && Quiet && (Card.Attacked||Enemy.GetMonsterCount()>0))
            {
                var plan = CurrentFinish();
                if (plan == null && Enemy.GetMonsterCount() > 0)
                {
                    // Split on a blocked board only if the destruction clears a
                    // genuine obstacle or the resulting Hayate line finishes.
                    bool clear = Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                        MustAddressThreat(c) && ZeroDestroyTarget(c));
                    bool hayateLethal = !rayeTagSpent && Ready(CardId.Hayate) && Enemy.LifePoints <= 1500;
                    if (!clear && !hayateLethal || probedSetThisTurn && Bot.LifePoints < probeLifePoints &&
                        Enemy.GetMonsters().Count(c => c.IsFacedown()) > 1 && !hayateLethal) return false;
                }
                if (plan != null)
                {
                    if (plan.Action != "split" || plan.Damage < Enemy.LifePoints && (plan.BoardGain<=0||FinishUtility(plan)<=0)) return false;
                    plannedClearRoze = plan.ClearRoze;
                    plannedSplitTarget=plan.Target>=0?Enemy.GetMonsters().ElementAtOrDefault(plan.Target):null;
                    plannedSplitDecision=true;plannedSplitSelf=plan.ClearRoze?CardId.Roze:0;
                    Trace("replan split; self-clear Roze=" + plannedClearRoze + " potential=" + plan.Damage);
                }
                else if (rayeTagSpent && LiveLinkage && Ready(CardId.Kagari)) return false;
                Trace("Zero split after attack");
                return true;
            }
            // Continuous/Field/Equip effects need their face-up source to resolve normally.
            // Spend the split on a live activation, not merely a persistent card existing.
            var hostile=EnemyChain;
            if(!Own && hostile!=null && hostile.Location==CardLocation.SpellZone && hostile.IsFaceup() &&
                PersistentSpellTrap(hostile) && PendingEnemyFieldEffect(hostile) && ZeroDestroyTarget(hostile) &&
                !PendingNegation(hostile) && !KnownLiveTributeNegate())
            {Audit("Zero split: interrupt persistent spell/trap activation");return true;}
            // Do not tribute Zero just because an unrelated opposing effect was activated.
            // Keep a live board and force the opponent to commit removal first.
            if(!Own && !SplitLocksLiveAnchor() && !KnownLiveTributeNegate() &&
                Enemy.GetMonsters().Any(c=>ActiveRuleThreat(c) && ZeroDestroyTarget(c)) &&
                Duel.Phase==DuelPhase.Main1 && !Quiet)
            {Audit("Zero split: remove active rule source before opponent extends");return true;}
            // Deny a demonstrated live engine or floodgate before the opponent
            // converts it into material. Do not claim to negate a monster chain.
            if(!Own && Quiet && Duel.Phase==DuelPhase.Main1 && !SplitLocksLiveAnchor() &&
                !KnownLiveTributeNegate() && Enemy.GetMonsters().Any(c=>ZeroDestroyTarget(c)&&
                    (ActiveRuleThreat(c)||RecurringEngine(c))))
            {Audit("Zero split: deny live public engine before extension");return true;}
            if (Threatened(Card)) return true;
            if (!Own && UnderLosingAttack(Card)) return !AlreadyCovered(Enemy.BattlingMonster);
            if (!Own && Quiet && SurvivalRisk() && !Enemy.GetMonsters().Any(SpellNegator) &&
                Enemy.GetMonsters().Count(c => c.IsFaceup() && MustAddressThreat(c)) >= 2 &&
                Enemy.GetMonsters().Any(c => ZeroDestroyTarget(c) && MustAddressThreat(c))) return true;
            if (!Own && Quiet && Duel.Phase == DuelPhase.End && !SplitLocksLiveAnchor() && !KnownLiveTributeNegate() &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && Power(c) >= Card.Attack && ZeroDestroyTarget(c)))
                return true;
            return false;
        }

        private int KagariBaseDamage() { return 1500 + Spells * 100; }

        private int DefensiveTag()
        {
            int enemy = Enemy.BattlingMonster == null ? 0 : Enemy.BattlingMonster.Attack;
            if (Ready(CardId.Zero) && !zeroSpent && CanSplit) return CardId.Zero;
            if (Ready(CardId.Kagari) && KagariBaseDamage() > enemy) return CardId.Kagari;
            if (Ready(CardId.Shizuku) && 1500 + Spells * 100 > enemy) return CardId.Shizuku;
            if (Ready(CardId.Amatsu)) return CardId.Amatsu;
            // A weak replacement with no revival left just consumes the Extra Deck.
            if (rayeReviveSpent) return 0;
            return Ready(CardId.Shizuku) ? CardId.Shizuku : BestFinalLink();
        }

        private int BestFinalLink()
        {
            // On an open board Hayate's direct-attack effect has no advantage.
            // Compare real available damage rather than a fixed Extra Deck order.
            // Kagari can decline recovery if the last 100 ATK is needed for lethal.
            if (Battle && Enemy.GetMonsterCount() == 0 && Ready(CardId.Kagari) &&
                KagariBaseDamage() > 1500) return CardId.Kagari;
            if (Ready(CardId.Hayate)) return CardId.Hayate;
            if (Ready(CardId.Kagari)) return CardId.Kagari;
            if (Ready(CardId.Shizuku)) return CardId.Shizuku;
            if (Ready(CardId.Amatsu)) return CardId.Amatsu;
            return 0;
        }

        private bool SafeDamageConversion(int id)
        {
            if(!Ready(id) || Enemy.GetMonsters().Any(LiveDisruptor))return false;
            return id==CardId.Kagari && Bot.Graveyard.Any(SkySpell) || id==CardId.Shizuku ||
                id==CardId.Zero || Has(CardId.Raye)||Has(CardId.Roze)||Has(CardId.Engage)||
                Bot.GetSpells().Any(c=>c.IsCode(CardId.WidowAnchor,CardId.Droplet,CardId.Fallen));
        }
        private bool PendingBoardRemoval(ClientCard body)
        {
            if(body==null)return false;
            if(Threatened(body))return true;
            for(int i=0;i<Duel.CurrentChainInfo.Count;i++)
            {
                var x=Duel.CurrentChainInfo[i];
                if(x.ActivatePlayer!=1||x.ActivateLocation!=CardLocation.MonsterZone||!PendingLink(i)||PendingNegation(x.RelatedCard))continue;
                var effects=ChainKnowledge(x);
                if(effects.Count>0 && effects.All(e=>(e.Kind&LuaKind.Remove)!=0 && (e.Operation.Contains("Duel.Remove")||e.Operation.Contains("Duel.Destroy")) && !e.Operation.Contains("Duel.GetFirstTarget") && !e.Target.Contains("Duel.SelectTarget")))return true;
            }
            return false;
        }
        // A resolving normal/quick-play spell need not remain on the field
        // to resolve. For Fallen's destruction mode, reuse the already-paid
        // card rather than let it leave and consume another hand card.
        // c30271097.activate checks its TARGET's chain relation, not the
        // handler's field presence. c9726840 sends during resolution.
        private int FallenLinkageOpening(out ClientCard fuel)
        {
            bool owner=EnterSearch();
            try{return FallenLinkageOpeningCore(out fuel);}finally{LeaveSearch(owner);}
        }
        private int FallenLinkageOpeningCore(out ClientCard fuel)
        {
            fuel=null;
            if(!Main1||!Open||Bot.GetMonsterCount()!=0||
                Duel.CurrentChainInfo.Count!=1||
                SpellNegateCount()>0||KnownCounterTraps()>0||
                DefaultCheckWhetherCardIdIsNegated(CardId.Fallen)||
                DefaultCheckWhetherCardIdIsNegated(CardId.Linkage))return 0;
            var chain=Duel.CurrentChainInfo[0];
            if(chain.ActivatePlayer!=0||!chain.IsActivateCode(CardId.Fallen)||
                chain.ActivateLocation!=CardLocation.SpellZone||!PendingLink(0)||
                chain.RelatedCard==null||chain.RelatedCard.Location!=CardLocation.SpellZone||
                !chain.RelatedCard.IsFaceup()||CannotReachGrave(chain.RelatedCard)||
                chain.Targets==null||chain.Targets.Count!=1)return 0;
            var target=chain.Targets.First();
            if(target==null||!target.IsFaceup()||
                !CompatibleRemoval(target,RemovalMethod.Destroy,false,true)||target.HasType(CardType.Fusion)&&Enemy.Graveyard.Any(PublicDestructionReplacement))return 0;
            // The destruction is conditional on the lower link resolving.
            // Only that target may leave; other enemy monsters stay.
            // An open-field lethal is one candidate, not a requirement.
            if(Duel.Turn>1&&Enemy.GetMonsterCount()==1&&Enemy.GetMonsters().Contains(target))
            {
                var finish=BuildFinishSnapshot(true);
                if(finish!=null)
                {
                    finish.Fuel = 1;
                    finish.SpellFuel = true;
                    var plan=FinishChoose(finish,FullBattleDepth);
                    if(plan.Action=="linkage"&&plan.Damage>=Enemy.LifePoints&&Ready(plan.Id))
                    {fuel=chain.RelatedCard;return plan.Id;}
                }
            }
            var state=RouteSnapshot();
            if(state==null)return 0;
            int index=routeEnemies.FindIndex(e=>e.Card==target);
            if(index<0||N(state.B,CardId.Fallen)==0)return 0;
            // Compare waiting for CL1 against using the already-spent
            // spell. The pending Fallen is not a fresh activation.
            state.Fallen=false;
            Change(state.L,CardId.Fallen,-N(state.L,CardId.Fallen));
            var wait=state.Copy();
            Change(wait.B,CardId.Fallen,-1);RouteToGrave(wait,CardId.Fallen,false);
            RouteRemove(wait,index,false,false);
            const int followDepth=5;
            var baseline=RouteRollout(wait,followDepth);
            RouteGoal best=baseline;int next=0;
            foreach(var edge in RouteEdges(state).Where(a=>a.Id==CardId.Linkage&&
                a.Type==ExecutorType.Activate&&a.Fuel==CardId.Fallen&&Ready(a.Next)))
            {
                var resolved=edge.Success.Copy();
                RouteRemove(resolved,index,false,false);
                var proof=RouteRollout(resolved,followDepth-1);
                foreach(var outcome in edge.Failures())
                {
                    var failure=outcome.Copy();
                    // A negated CL2 leaves Fallen on field until CL1 ends.
                    if(N(failure.B,CardId.Fallen)>0)
                    {Change(failure.B,CardId.Fallen,-1);RouteToGrave(failure,CardId.Fallen,false);}
                    var adverse=RouteRollout(failure,followDepth-1);
                    proof=CommonGoals(proof,adverse);
                }
                if(ProvesEarlierGoal(proof,best)){best=proof;next=edge.Next;}
            }
            if(next!=0)
            {
                fuel=chain.RelatedCard;
                Audit("Fallen-Linkage continuation: "+best.ToString("")+" vs wait "+baseline.ToString(""));
            }
            return next;
        }
        private bool Linkage()
        {
            if (!Open || Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Linkage)))
                return false;
            ClientCard chainFuel;
            int chainOpening=FallenLinkageOpening(out chainFuel);
            if(chainOpening!=0)
            {
                linkageFuel=chainFuel;linkageTarget=chainOpening;
                Trace("Linkage chains to Fallen; reuse resolving spell, next="+chainOpening);
                return true;
            }
            ClientCard ace = Ace;
            ClientCard fuel = ace != null && ace.Sequence >= 5 ? ace :
                Bot.GetSpells().Where(c => c != Card && !CannotReachGrave(c)).OrderByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource).FirstOrDefault();
            if(CannotReachGrave(fuel))
            {Audit("precondition Linkage: fuel cannot reach GY");return false;}
            int next = 0;
            if (Battle && Quiet)
            {
                var plan = CurrentFinish();
                if (plan != null)
                {
                    if (plan.Action != "linkage") return false;
                    if(plan.Damage<Enemy.LifePoints && (FinishUtility(plan)<=0||
                        Enemy.GetSpells().Any(c=>c.IsFacedown())||!SafeDamageConversion(plan.Id)))return false;
                    next = plan.Id;
                }
                else if (ace == null && Ready(CardId.Kagari)) next = CardId.Kagari;
                else if (ace != null && ace.Attacked)
                {
                    if (Enemy.GetMonsterCount() > 0)
                    {
                        if (!Ready(CardId.Hayate) || Enemy.LifePoints > 2500) return false;
                        bool boosted = Bot.HasInGraveyard(CardId.Raye) && (Bot.HasInGraveyard(CardId.Roze) ||
                            Bot.HasInGraveyard(CardId.Zero) || ace.IsCode(CardId.Zero));
                        if (Enemy.LifePoints > (boosted ? 2500 : 1500)) return false;
                        next = CardId.Hayate;
                    }
                    else if (ace.IsCode(CardId.Zero) && CanSplit && !rayeTagSpent) return false;
                    else if (ace.IsCode(CardId.Zero) && Ready(CardId.Kagari)) next = CardId.Kagari;
                    else if (ace.IsCode(CardId.Kagari, CardId.Hayate, CardId.Shizuku) &&
                        Ready(CardId.Zero) && CanSplit && (!rayeTagSpent || Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 5000)) next = CardId.Zero;
                    else next = BestFinalLink();
                }
            }
            else if (ace != null && Threatened(ace) && !PendingNonTargetMonsterEffect())
            {
                // After an interrupted Zero attack, Kagari can recover the resolving
                // Linkage and extend instead of spending our last conversion on Hayate.
                next = Own && Battle && Ready(CardId.Kagari) ? CardId.Kagari :
                    Ready(CardId.Zero) ? CardId.Zero : BestFinalLink();
            }
            else if (!Own && ace==null && SurvivalRisk())
                next=Ready(CardId.Zero)&&CanSplit?CardId.Zero:Ready(CardId.Kagari)?CardId.Kagari:BestFinalLink();
            else if (!Own && Bot.UnderAttack && DangerousAttacker(Enemy.BattlingMonster) &&
                (ace == null || UnderLosingAttack(ace)) && !AlreadyCovered(Enemy.BattlingMonster))
            {
                if (Ready(CardId.Zero) && CanSplit && (ace == null || !ace.IsCode(CardId.Zero)))
                    next = CardId.Zero;
                else if (Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell)) next = CardId.Kagari;
                else if (Ready(CardId.Shizuku)) next = CardId.Shizuku;
            }
            else if (Own && Quiet && Duel.Phase == DuelPhase.End && ace != null &&
                ace.IsCode(CardId.Shizuku) && shizukuSearchResolved && Ready(CardId.Zero) && !KnownLiveTributeNegate() &&
                SpellNegateCount() == 0)
                next = CardId.Zero;
            else if (Main && Quiet && (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || Main1 && ace == null))
            {
                var opening = Main1 ? CurrentFinish() : null;
                if (opening != null && opening.Damage >= Enemy.LifePoints) return false;
                if (ace == null && Ready(CardId.Kagari) && (Bot.Graveyard.Any(SkySpell) || !Has(CardId.Raye) && !Has(CardId.Engage) && !Has(CardId.Rota) && !Has(CardId.HornetDrones))) next = CardId.Kagari;
                else if (ace != null && !ace.IsCode(CardId.Zero, CardId.Shizuku) &&
                    Ready(CardId.Zero) && !Ready(CardId.Shizuku)) next = CardId.Zero;
            }
            if (next == 0 || ace != null && ace.IsCode(next) && !Ready(next)) return false;
            linkageFuel = fuel;
            linkageTarget = next;
            Trace("Linkage -> " + next + " using " + fuel.Id);
            return true;
        }

        private bool Kagari()
        {
            if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card)) return false;
            if(plannedKagariSearch.HasValue){bool use=plannedKagariSearch.Value;plannedKagariSearch=null;return use;}
            if (Battle && Enemy.GetMonsterCount() == 0 && !Card.Attacked)
            {
                int damage = Card.Attack + Bot.GetMonsters().Where(c => c != Card && c.IsAttack() && !c.Attacked)
                    .Sum(c => Math.Max(0, c.Attack));
                // Recovering a Spell removes 100 ATK. Keep exact lethal instead.
                if (damage >= Enemy.LifePoints && damage - 100 < Enemy.LifePoints)
                {
                    Trace("Kagari decline recovery; preserve lethal ATK=" + damage);
                    return false;
                }
                var finish = CurrentFinish();
                if (finish != null && finish.Damage >= Enemy.LifePoints &&
                    Bot.HasInGraveyard(CardId.Linkage) && !PreferFinishRecovery(CardId.Kagari)) return false;
            }
            return true;
        }
        private bool Hayate() { return !DefaultCheckWhetherCardIsNegated(Card); }
        private bool Shizuku() { return !DefaultCheckWhetherCardIsNegated(Card); }
        private bool Roze()
        {
            bool owner=EnterSearch();
            try{return RozeCore();}finally{LeaveSearch(owner);}
        }
        private bool RozeCore()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)||Card.Location==CardLocation.Grave&&rozeGraveSpent||Card.Location==CardLocation.Hand&&rozeHandSpent) return false;
            if(Card.Location==CardLocation.Grave||Card.Location==CardLocation.Hand)
            {
                var planned=PlanNativeOwnTrigger(CardId.Roze,Card.Location==CardLocation.Grave?3:2);
                if(planned.HasValue)return planned.Value;
            }
            if (Card.Location == CardLocation.Grave)
            {
                bool useful = Enemy.GetMonsters().Any(c => Threat(c) && MustAddressThreat(c) &&
                    CompatibleRemoval(c, RemovalMethod.Negate, true, true));
                if (!Own) return useful || Bot.GetMonsterCount() == 0;
                if (Battle) return Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 1500 ||
                    useful && !LiveLinkage;
                return useful && !LiveLinkage && !Has(CardId.Engage) &&
                    !Bot.GetSpells().Any(c => c.IsCode(CardId.WidowAnchor));
            }
            // A hand Roze is not needed for the Raye OTK and blocks all Striker spells.
            if (Card.Location != CardLocation.Hand) return false;
            if(Main1&&Duel.Turn==1&&activePlan!=null&&activePlan.OpeningContract&&
                !enemyMaxxActive&&enemyFuwalosActive==0&&Enemy.GetFieldCount()==0&&EnemyChain==null)
                return false;
            if (Battle && Enemy.GetMonsterCount() == 0 &&
                (Quiet || Duel.CurrentChainInfo.All(x => x.ActivatePlayer == 0)))
            {
                var n = FinishSnapshot();
                if (n == null || rozeHandSpent || n.Bodies.Count(b => b.Main) >= 5) return false;
                var before = FinishChoose(n, FullBattleDepth);
                n.RozeHand = false;
                n.Bodies.Add(new FinishBody { Id = CardId.Roze,SkyAce=true,CanSacrifice=true,Main = true, Atk = 1500 });
                return before.Damage < n.LP && FinishChoose(n, FullBattleDepth).Damage >= n.LP;
            }
            return Main && Duel.Turn == 1 && Ready(CardId.Zero) &&
                Bot.GetMonsters().Count == 1 && IsAce(Bot.GetMonsters()[0]) && !Bot.HasInMonstersZone(CardId.Zero) &&
                !Has(CardId.Engage) && !Bot.HasInGraveyard(CardId.Engage);
        }

        private bool SummonZero() { return Main && Quiet && Ready(CardId.Zero) &&
            !Bot.HasInMonstersZone(CardId.Zero) && Bot.GetMonsters().Count(IsAce) >= 2 &&
            !(Main1 && Duel.Turn > 1 && DirectLethal()); }
        private bool SummonKagari()
        {
            if (!Main || !Quiet || !Ready(CardId.Kagari) || Bot.HasInMonstersZone(CardId.Zero) || CanClearTyphonWithAzalea()) return false;
            if ((Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2) && Bot.HasInMonstersZone(CardId.Shizuku)) return false;
            if((Duel.Turn==1 || Duel.Phase==DuelPhase.Main2) && Ready(CardId.Shizuku) &&
                !Bot.Graveyard.Any(SkySpell) && !CanConvertCamellia())return false;
            if(Main1 && Duel.Turn>1 && Enemy.GetMonsters().Any(c=>CanClearReturningRule(c,KagariBaseDamage())))return true;
            if (Main1 && Duel.Turn > 1 && StartBattle()) return false;
            // Preserve a useful Hayate attack before conversion when Kagari
            // cannot recover a spell that opens a new OTK route.
            if (Main1 && Ace != null && Ace.IsCode(CardId.Hayate) && ProfitableAttack(Ace) &&
                Bot.GetMonsterCount()==1 && !StarterInHand() &&
                !Enemy.GetMonsters().Any(LiveDisruptor) &&
                !Bot.Graveyard.Any(c=>c.IsCode(CardId.Engage,CardId.Linkage))) return false;
            if (Main1 && Duel.Turn > 1 && Bot.HasInMonstersZone(CardId.Roze) && LiveLinkage && Ready(CardId.Hayate))
                return false;
            return CanConvertCamellia() || Bot.Graveyard.Any(SkySpell) || Bot.HasInMonstersZone(CardId.Token) ||
                Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2;
        }
        private bool SummonHayate()
        {
            return Main1 && Duel.Turn > 1 && Quiet && Ready(CardId.Hayate) && !CanClearTyphonWithAzalea() &&
                !(Ready(CardId.Kagari) && Enemy.GetMonsters().Any(c=>CanClearReturningRule(c,KagariBaseDamage()))) &&
                !Bot.HasInMonstersZone(CardId.Zero) && !StartBattle() &&
                !(Ace != null && Ace.IsCode(CardId.Hayate) && ProfitableAttack(Ace));
        }
        private bool PreferAmatsu()
        {
            // Rewrite a >=2000 ATK monster field effect into destruction of
            // an Ace Link. Raye recovery can preserve a body afterward.
            return Ready(CardId.Amatsu) && Bot.GetMonsters().Any(c => IsAceLink(c) && !c.IsCode(CardId.Zero)) &&
                Bot.HasInGraveyard(CardId.Raye) && Enemy.GetMonsters().Any(c =>
                    Threat(c) && c.Attack >= 2000 && (EngineHub(c) || SpellNegator(c))) &&
                (SurvivalRisk() || Enemy.GetMonsters().Count(LiveDisruptor) >= 2);
        }

        private bool SummonShizuku()
        {
            return Main && Quiet && Ready(CardId.Shizuku) && !PreferAmatsu() && !CanClearTyphonWithAzalea() && !Bot.HasInMonstersZone(CardId.Zero) &&
                (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || CanConvertCamellia());
        }
        private bool SummonAmatsu() { return Main && Quiet && Ready(CardId.Amatsu) && !CanClearTyphonWithAzalea() && !Bot.HasInMonstersZone(CardId.Zero) &&
            (PreferAmatsu() || !Ready(CardId.Shizuku) && !Bot.HasInMonstersZone(CardId.Shizuku)) &&
            (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || CanConvertCamellia()); }
        private bool LinkRemovalTarget(ClientCard c)
        {
            return CompatibleRemoval(c, RemovalMethod.Banish, true, true) && !AlreadyCovered(c) &&
                MustAddressThreat(c);
        }

        private bool HasBorrowedMaterial()
        {
            return Bot.GetMonsterCount() == 2 && Ready(CardId.Zeke) &&
                Bot.GetMonsters().Any(c => borrowedMonsters.Contains(c)) &&
                Bot.GetMonsters().Any(c => IsAce(c) && !c.IsCode(CardId.Zero));
        }

        private bool CanConvertCamellia()
        {
            return Bot.HasInMonstersZone(CardId.Camellia) && Enemy.GetMonstersInMainZone().Count < 5 &&
                Enemy.GetMonsters().Any(c => LinkRemovalTarget(c) && CompatibleRemoval(c, RemovalMethod.Send, true, true)) &&
                (Ready(CardId.Kagari) || Ready(CardId.Hayate) || Ready(CardId.Shizuku) || Ready(CardId.Amatsu));
        }

        private bool CanPrepareRemovalLink()
        {
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c)) &&
                (Ready(CardId.Zeke) || Ready(CardId.Camellia) || Ready(CardId.Azalea));
        }

        private bool SummonZeke()
        {
            if(!Main || !Quiet || !Ready(CardId.Zeke) || DirectLethal() ||
                Bot.GetMonsterCount()!=2 || Bot.HasInMonstersZone(CardId.Zero))return false;
            var target=Enemy.GetMonsters().Where(c=>c.IsFaceup()&&LinkRemovalTarget(c))
                .OrderByDescending(MustAddressThreat).ThenByDescending(Power).FirstOrDefault();
            if(target==null&&!HasBorrowedMaterial())return false;
            // If a second visible threat can interrupt this temporary removal,
            // recover an actual spell before risking the last two bodies.
            if (target!=null && Main1 && !HasBorrowedMaterial() &&
                Enemy.GetMonsters().Any(c=>c!=target && LiveDisruptor(c)) &&
                !SurvivalRisk() && Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell) &&
                Bot.GetMonsters().Any(c=>IsAce(c) && !c.IsCode(CardId.Zero)) &&
                !Bot.Hand.Any(c=>c.IsCode(CardId.Engage,CardId.Linkage,CardId.Raye,CardId.Roze)))
            { Audit("Plan B: prefer Kagari recovery to vulnerable Zeke investment"); return false; }
            plannedZekeTarget=target;
            return true;
        }

        private bool SummonCamellia()
        {
            if (!Main || !Quiet || !Ready(CardId.Camellia) || DirectLethal() ||
                Bot.HasInMonstersZone(CardId.Zero) ||
                Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Effect)) < 2) return false;
            // Camellia can send a problem monster to GY when converted into
            // another Ace. Only commit if a follow-up Link-1 is available.
            bool convert = Ready(CardId.Kagari) || Ready(CardId.Hayate) || Ready(CardId.Shizuku) || Ready(CardId.Amatsu);
            return convert && Enemy.GetMonstersInMainZone().Count < 5 && Enemy.GetMonsters().Any(c =>
                LinkRemovalTarget(c) && CompatibleRemoval(c, RemovalMethod.Send, true, true));
        }

        private bool SummonAzalea()
        {
            if (!Main || !Quiet || !Ready(CardId.Azalea) || DirectLethal() ||
                Bot.GetMonsterCount() < 2 || Bot.HasInMonstersZone(CardId.Zero)) return false;
            if (Bot.HasInMonstersZone(CardId.Typhon)) return true; // restore access to empty-main-zone spells, even on a clear field
            // Azalea destroys itself after successful removal with <=3 spells.
            // Prefer a lasting body when possible; use Zeke/Camellia in that case.
            return Spells >= 4 && Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c) &&
                CompatibleRemoval(c, RemovalMethod.Destroy, true, true) && !c.IsCode(44508094, 61257789));
        }
        private bool SummonTyphon()
        {
            if (!Main || !Quiet || linkageLock || ImmediateRoute() || DirectLethal() ||
                Enemy.GetMonsterCount() == 0 || Bot.GetMonsterCount() == 0) return false;
            // Last resort, not a generic upgrade. Its alternate Xyz summon locks
            // summoning for the turn and occupies the Main Monster Zone afterward.
            // One blocker + lethal after bounce is the narrow exception.
            if(Enemy.GetMonsters().Any(c=>Threat(c) && c.Attack<3000 &&
                Profile(c.Id).Effects.Any(e=>e.Code.Contains("EVENT_SPSUMMON_SUCCESS") && (e.Kind&LuaKind.Remove)!=0 && e.Type.Contains("EFFECT_TYPE_FIELD"))))
            {Audit("TY-PHON rejected: visible summon-trigger removal survives its ATK lock");return false;}
            if(Enemy.GetMonsters().Any(c=>Threat(c)&&c.Attack<3000&&!Profile(c.Id).Found))
            {Audit("TY-PHON hold: unknown lower-ATK response");return false;}
            if (Main1 && Enemy.GetMonsterCount() == 1 && Enemy.LifePoints <= 2900 &&
                Enemy.GetMonsters().Any(c => CompatibleRemoval(c, RemovalMethod.Bounce, true, false))) return true;
            bool emergency = SurvivalRisk() && Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                (c.Attack >= 3000 && LiveDisruptor(c) || BattleProtected(c))) &&
                !Bot.GetSpells().Any(c => c.IsCode(CardId.Crown, CardId.WidowAnchor, CardId.Droplet, CardId.Fallen));
            if (emergency && (Duel.Phase == DuelPhase.Main2 || !Open && normalUsed))
            {
                Logger.DebugWriteLine("[SkyStriker2026:defend] TY-PHON emergency over stalled engine");
                return true;
            }
            if (StarterInHand() || LiveLinkage || CanExpandExistingAce() ||
                Bot.HasInMonstersZone(CardId.Zero) && CanSplit ||
                Ace != null && Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell))
            {
                Logger.DebugWriteLine("[SkyStriker2026:hold] TY-PHON would lock a live Striker engine");
                return false;
            }
            // A face-down monster by itself is not evidence of an emergency.
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && !crownProtected.Contains(c) &&
                (c.Attack >= 3000 || Power(c) >= 2900)) &&
                (Ace == null || Enemy.GetMonsters().All(c => !c.IsFaceup() || Power(c) >= Ace.Attack));
        }

        // The engine offers Droll only after a legal add from Main Deck, including draws.
        private bool Droll() { return !Own && Duel.Phase != DuelPhase.Draw && !DefaultCheckWhetherCardIsNegated(Card); }
        private bool WorthHandInterruption(ClientCard c)
        {
            if(c==null||PendingNegation(c))return false;
            // Do not spend a scarce response on an optional one-card cantrip
            // while the opponent still has unrevealed resources. Protect our
            // current engine from hand traps, and allow real threats.
            if(c.IsCode(CardId.Upstart)&&!Own&&Enemy.Hand.Count>0)return false;
            if(c.IsCode(CardId.MaxxC,CardId.AshBlossom,CardId.GhostBelle,CardId.DrollLockBird)&&Own)return true;
            return MeaningfulHostileEffect(c)||MustAddressThreat(c);
        }
        private bool AshStrategic()
        {return WorthHandInterruption(EnemyChain)&&DefaultAshBlossomAndJoyousSpring();}
        private bool BelleStrategic()
        {return WorthHandInterruption(EnemyChain)&&DefaultGhostBelleAndHauntedMansion();}
        private bool MaxxWindow()
        {
            if (Own || GraveRedirect(true) || !DefaultCheckWhetherBotCanDraw())
                return false;
            // A full opposing hand alone says nothing about a summon.
            // Allow pressure before a non-chain Extra Deck summon only
            // after two face-up bodies have actually reached the field.
            if (Quiet)
                return (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) &&
                    Enemy.GetMonsters().Count(c => c.IsFaceup()) >= 2;

            int last = Duel.CurrentChainInfo.Count - 1;
            if (last < 0 || !PendingLink(last))
                return false;
            var link = Duel.CurrentChainInfo[last];
            if (link.ActivatePlayer != 1 || link.ActivateId <= 0)
                return false;
            var effects = ChainKnowledge(link);
            return effects.Count > 0 && effects.All(e =>
                Regex.IsMatch(e.Operation, @"Duel\.(?:SpecialSummon(?:Step)?|LinkSummon|SynchroSummon|XyzSummon)\s*\(") ||
                e.Target.Contains("CATEGORY_SPECIAL_SUMMON"));
        }

        private bool MaxxStrategic()
        {
            return MaxxWindow() && DefaultMaxxC();
        }
        private bool Crossout()
        {
            ClientCard c = EnemyChain;
            if (c == null || c.Id == 0 || !Bot.HasInDeck(c.Id) || !WorthHandInterruption(c)) return false;
            pendingCrossoutLink = Duel.CurrentChainInfo.Count;
            announceId = c.Id;
            return true;
        }
        public override int OnAnnounceCard(IList<int> avail)
        { return announceId != 0 && avail.Contains(announceId) ? announceId : base.OnAnnounceCard(avail); }

        private ClientCard BestEnemy(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c.Controller == 1 && !crownProtected.Contains(c))
                .OrderByDescending(MustAddressThreat).ThenByDescending(c => c.IsMonster() && c.IsFaceup() && !c.IsDisabled())
                .ThenByDescending(c => c.IsMonster() ? Power(c) : 1800).FirstOrDefault();
        }
        private bool HasLiveQuick(int id)
        {
            return Own && Has(id) || Bot.GetSpells().Any(c=>c.IsCode(id)&&!setThisTurn.Contains(c)&&!c.IsDisabled());
        }
        private bool Crown()
        {
            ClientCard c = EnemyChain;
            // Crown also prevents attack and destruction; never use it as a generic board breaker.
            if (Threat(c) && MeaningfulHostileEffect(c) && c.Location == CardLocation.MonsterZone && CompatibleRemoval(c, RemovalMethod.Negate, false, false) && !PendingNegation(c) &&
                (!Own || !ImmediateRoute() || Bot.GetMonsters().Any(Threatened) ||
                    Duel.CurrentChainInfo.Any(x=>x.ActivatePlayer==0) &&
                    (LiveDisruptor(c) || IsCounterDescription(Duel.CurrentChainInfo.LastOrDefault()))))
            {
                pendingCrown = c;
                return true;
            }
            // Crown is non-targeting and blocks attacks, not merely effects.
            // Spend it when a declared attack threatens the body or survival.
            var attacker = Enemy.BattlingMonster;
            if (DangerousAttacker(attacker) && CompatibleRemoval(attacker, RemovalMethod.Negate, false, false))
            {
                pendingCrown = attacker;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Crown stops dangerous attack");
                return true;
            }
            // Against a known self-tribute omni-negate on the opponent's turn,
            // Crown's chain limit prevents monster responses; successful resolution
            // locks attacks, effects and tribute. Do not use it proactively on our
            // OTK turn because it also grants protection.
            if (!Own && Quiet && Bot.HasInMonstersZone(CardId.Zero) && CanSplit)
            {
                ClientCard negate = Enemy.GetMonsters().FirstOrDefault(m => m.IsCode(61257789) &&
                    Threat(m) && !crownProtected.Contains(m));
                if (negate != null)
                {
                    pendingCrown = negate;
                    Logger.DebugWriteLine("[SkyStriker2026:react] Crown before committing Zero against recurring omni-negate");
                    return true;
                }
            }
            return false;
        }
        private bool ShouldTakeAnchor(ClientCard c)
        {
            if(c==null || Spells<3 || !Open || !CompatibleRemoval(c,RemovalMethod.Control,false,true))return false;
            if(!Own)return true; // returns at this End Phase; denies materials and attacks
            int afterNegate=Math.Min(Math.Max(0,c.Attack),RouteBaseAttack(c.Id));
            bool lethal=Main1&&c.IsAttack()&&Enemy.GetMonsterCount()==1&&afterNegate+
                Bot.GetMonsters().Where(m=>m.IsAttack()).Sum(m=>Math.Max(0,m.Attack))>=Enemy.LifePoints;
            if(lethal)return true;
            // On our turn a reaction must not speculate about a later conversion.
            // The main planner alone can prove a continuation after taking control.
            return false;
        }
        private bool Anchor()
        {
            if (!Open) return false;
            ClientCard c = EnemyChain;
            if (CanAnchor(c) && MeaningfulHostileEffect(c) && c.Location == CardLocation.MonsterZone)
            {
                if(HasLiveQuick(CardId.Crown) && CompatibleRemoval(c,RemovalMethod.Negate,false,false) &&
                    Enemy.GetMonsters().Any(m=>m!=c&&SpellNegator(m)) &&
                    (!Own || !ImmediateRoute() || Duel.CurrentChainInfo.Any(x=>x.ActivatePlayer==0)))
                {Audit("Anchor defer to Crown: visible secondary monster counter");return false;}
                pendingAnchor = c;
                // Stealing on the opponent's turn is useful only when a material or
                // attack needs denying; do not block our own remaining Striker spells.
                stealAnchor = ShouldTakeAnchor(c);
                return true;
            }
            if(!Own && Quiet && Spells>=3 && OceanusGraveThreat() &&
                Duel.Phase>DuelPhase.Main1 && Duel.Phase<DuelPhase.Main2)
            {
                var direct=Enemy.GetMonsters().Where(m=>CanAnchor(m) && m.HasType(CardType.Fusion) &&
                    m.Attack+KnownBattleBoost(m)>=Bot.LifePoints).OrderByDescending(m=>m.Attack).FirstOrDefault();
                if(direct!=null){pendingAnchor=direct;stealAnchor=true;Audit("Anchor: deny known GY direct-attack route");return true;}
            }
            if (DangerousAttacker(Enemy.BattlingMonster) && CanAnchor(Enemy.BattlingMonster) && Spells >= 3)
            {
                pendingAnchor = Enemy.BattlingMonster;
                stealAnchor = true;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Anchor steals attacking monster");
                return true;
            }
            // Quiet main decisions belong to the persistent planner.
            return false;
        }
        // Choose removal before paying for temporary suppression when a single
        // face-up blocker can be removed by an available Fallen. This is a
        // preference, not a claim that every unknown monster is destructible.
        // Distinguish a live disruptive effect from a monster merely having
        // EFFECT type. Use the shared public-card classifications first.
        // Public effect categories from bundled card scripts, not opponent deck identity.
        // Classify public, script-verified effect capabilities. These are
        // card properties, never an assumption about an opponent's deck.
        // Known public resource hubs; distinguish recurring recovery from raw ATK.
        private readonly Dictionary<ClientCard,int> knownEnemySets=new Dictionary<ClientCard,int>();
        // Track only identities obtained from public locations, never inspect
        // the IDs of unknown cards in the opponent's hand.
        private readonly Dictionary<ClientCard,int> publicHand=new Dictionary<ClientCard,int>();
        // A public reveal proves a card is in hand, not its post-shuffle slot.
        // Unknown departures invalidate a lower bound; never read hidden IDs.
        private readonly Dictionary<int,int> unlocatedPublicHand=new Dictionary<int,int>();
        private readonly HashSet<int> observedEnemyHandEffects=new HashSet<int>();
        private bool openingReplacementSpent;
        private IEnumerable<int> KnownPublicHandIds()
        {
            return publicHand.Where(p=>Enemy.Hand.Contains(p.Key)).Select(p=>p.Value)
                .Concat(unlocatedPublicHand.SelectMany(p=>Enumerable.Repeat(p.Key,p.Value))).Take(Enemy.Hand.Count);
        }
        public override void OnConfirmCard(ClientCard card,int id)
        {
            base.OnConfirmCard(card,id);
            if(card==null||id<=0||card.Controller!=1)return;
            if (card.Location == CardLocation.SpellZone && card.IsFacedown())
            {
                knownEnemySets[card] = id;
                InvalidateRoute();
                Audit("public set confirmed card=" + id + " slot=" + card.Sequence);
                return;
            }
            if(card.Location!=CardLocation.Hand)return;
            if(publicHand.ContainsKey(card))return;
            if(N(unlocatedPublicHand,id)>0)Change(unlocatedPublicHand,id,-1);
            publicHand[card]=id;InvalidateRoute();Audit("public hand confirmed card="+id);
        }
        public override void OnShuffleSetCard(ClientCard card)
        {
            // A shuffle severs the association between a reveal and a slot.
            if (knownEnemySets.Remove(card))
            {
                InvalidateRoute();
                ClearActivePlan();
            }
        }
        public override void OnShuffleHand(int player)
        {
            base.OnShuffleHand(player);if(player!=1)return;
            foreach(int id in publicHand.Values)Change(unlocatedPublicHand,id,1);
            publicHand.Clear();InvalidateRoute();
        }
        private int KnownAleisterCount()
        {
            return KnownPublicHandIds().Count(id=>id==86120751);
        }
        private int KnownBattleBoost(ClientCard c)
        {
            return c!=null && c.Controller==1 && c.HasType(CardType.Fusion)?
                1000*KnownAleisterCount():0;
        }
        private bool ReturningRule(ClientCard c)
        {
            return c!=null && c.Controller==1 && c.IsFaceup() &&
                (c.IsCode(6772168) && c.Sequence>=5 || c.IsFloodgate() || LuaHas(c,LuaKind.Rule,true));
        }
        private bool OceanusGraveThreat()
        {
            return Enemy.Graveyard.Any(c=>LuaGraveDirect(c)||c.IsCode(6772168));
        }
        private bool SplitLocksLiveAnchor()
        {
            return !Own && Open && HasLiveQuick(CardId.WidowAnchor) &&
                Bot.LifePoints<=Enemy.GetMonsters().Where(c=>c.IsFaceup() && c.HasType(CardType.Fusion))
                    .Select(c=>Math.Max(c.Attack,c.BaseAttack)+KnownBattleBoost(c)).DefaultIfEmpty(0).Max() &&
                (OceanusGraveThreat() || Enemy.GetMonsters().Any(c=>c.IsFaceup() && c.IsCode(6772168)));
        }
        private bool CanClearReturningRule(ClientCard c,int attack)
        {
            return ReturningRule(c) && SafeBattleRemoval(c,attack);
        }

        // Read-only resolver. No Lua execution, extraction, network or hidden card IDs.
        // Reflection keeps the optional framework ZIP assembly out of the shared csproj.
        private string scriptRoot;
        private string scriptRevision="";
        private readonly Dictionary<int,LuaProfile> luaProfiles=new Dictionary<int,LuaProfile>();
        private readonly Dictionary<string,string> scriptSources=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        private void InitializeScriptRoot()
        {
            try
            {
                string configured=Environment.GetEnvironmentVariable("MDPRO4_ROOT");
                var candidates=new List<string>();
                if(!string.IsNullOrWhiteSpace(configured))candidates.Add(configured);
                foreach(string start in new[]{Environment.CurrentDirectory,AppDomain.CurrentDomain.BaseDirectory})
                {
                    var d=new DirectoryInfo(start);
                    for(int i=0;d!=null && i<6;i++,d=d.Parent)
                    {candidates.Add(d.FullName);candidates.Add(Path.Combine(d.FullName,"MDPro4"));}
                }
                scriptRoot=candidates.FirstOrDefault(p=>File.Exists(Path.Combine(p,"Data","script.zip")));
                if(scriptRoot==null)Audit("lua resolver unavailable: using packaged KB as unverified-version evidence where available");
                else {Audit("lua resolver root="+scriptRoot);RefreshScripts();}
            }
            catch(Exception e){Audit("lua resolver error "+e.GetType().Name);}
        }
        private void RefreshScripts()
        {
            if(scriptRoot==null)return;
            try
            {
                string official=Path.Combine(scriptRoot,"Data","script.zip");
                string expansion=Path.Combine(scriptRoot,"Expansions");
                string loose=Path.Combine(expansion,"script");
                var archives=new List<string>{official};
                if(Directory.Exists(expansion))archives.AddRange(Directory.GetFiles(expansion,"*.ypk").OrderBy(p=>p,StringComparer.OrdinalIgnoreCase));
                var files=Directory.Exists(loose)?Directory.GetFiles(loose,"*.lua",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray():new string[0];
                string revision=string.Join("|",archives.Concat(files).Select(p=>p+":"+File.GetLastWriteTimeUtc(p).Ticks+":"+new FileInfo(p).Length));
                if(revision==scriptRevision)return;
                scriptSources.Clear();luaProfiles.Clear();
                foreach(string archive in archives)
                {
                    try {IndexArchive(archive);}
                    catch(Exception ex){Audit("lua archive unavailable "+archive+" "+ex.GetType().Name);}
                }
                foreach(string file in files)scriptSources[Path.GetFileName(file)]=file;
                scriptRevision=revision;
                InvalidateRoute();
                Audit("lua index scripts="+scriptSources.Count+" archives="+archives.Count+" loose="+files.Length+
                    " priority=official<sorted expansion<loose");
            }
            catch(Exception ex){Audit("lua refresh failed "+ex.GetType().Name);}
        }
        private static object OpenScriptArchive(string path)
        {
            var asm=Assembly.Load("System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            var type=asm.GetType("System.IO.Compression.ZipFile",true);
            return type.GetMethod("OpenRead",new[]{typeof(string)}).Invoke(null,new object[]{path});
        }
        private void IndexArchive(string path)
        {
            object archive=OpenScriptArchive(path);
            try
            {
                var entries=(System.Collections.IEnumerable)archive.GetType().GetProperty("Entries").GetValue(archive,null);
                foreach(object entry in entries)
                {
                    string name=(string)entry.GetType().GetProperty("FullName").GetValue(entry,null);
                    if(!name.EndsWith(".lua",StringComparison.OrdinalIgnoreCase))continue;
                    scriptSources[Path.GetFileName(name)]=path+"|"+name;
                }
            }
            finally{((IDisposable)archive).Dispose();}
        }
        private string ReadScript(string source)
        {
            int bar=source.IndexOf('|');
            if(bar<0)return new FileInfo(source).Length<=1048576?File.ReadAllText(source):null;
            object archive=OpenScriptArchive(source.Substring(0,bar));
            try
            {
                object entry=archive.GetType().GetMethod("GetEntry").Invoke(archive,new object[]{source.Substring(bar+1)});
                if(entry==null || (long)entry.GetType().GetProperty("Length").GetValue(entry,null)>1048576)return null;
                using(var stream=(Stream)entry.GetType().GetMethod("Open").Invoke(entry,null))
                using(var reader=new StreamReader(stream))return reader.ReadToEnd();
            }
            finally{((IDisposable)archive).Dispose();}
        }
        [Flags]
        private enum LuaKind { None=0, Unknown=1, Redirect=2, Rule=4, Negate=8, Remove=16,
            Engine=32, Attribute=64, Direct=128, BattleProtection=256, Recur=512, Boost=1024, Damage=2048, BattleInterference=4096 }
        private sealed class LuaEffect
        {
            public string Code="",Range="",Condition="",Target="",Value="",Operation="",Cost="",Type="",TargetRange="";
            public int Description=-1;
            public string[] Impact=new string[0];
            public string[] Evidence=new string[0];
            public LuaKind Kind;
            public LuaEffect Copy(){return (LuaEffect)MemberwiseClone();}
        }
        private sealed class LuaProfile
        {
            public bool Found, VersionVerified, ScriptMatched;
            public List<LuaEffect> Effects=new List<LuaEffect>();
        }
        private static string LuaStrip(string text)
        {
            // Preserve quoted strings while removing ordinary and long comments.
            return Regex.Replace(text,@"--\[(=*)\[.*?\]\1\]|--[^\r\n]*|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'",
                m=>m.Value.StartsWith("--",StringComparison.Ordinal)?" ":m.Value,RegexOptions.Singleline);
        }
        private static string LuaBody(string text,string name,HashSet<string> seen,int depth)
        {
            if(string.IsNullOrEmpty(name)||depth>5||!seen.Add(name))return "";
            var m=Regex.Match(text,@"(?:^|\n)\s*(?:local\s+)?function\s+"+Regex.Escape(name)+@"\s*\(",RegexOptions.Multiline);
            if(!m.Success)return "";
            int start=m.Index+m.Length;
            // Named top-level functions in card scripts normally end on an
            // unindented end. Unsupported layout remains a partial profile.
            var end=Regex.Match(text.Substring(start),@"(?m)^end\b");
            if(!end.Success)return "";
            string body=text.Substring(start,end.Index);
            foreach(Match call in Regex.Matches(body,@"\b(?:s|c\d+)\.\w+(?=\s*\()"))
                body+="\n"+LuaBody(text,call.Value,seen,depth+1);
            return body;
        }
        private static string LuaCallback(string text,string name)
        {
            return name+" "+LuaBody(text,name.Trim(),new HashSet<string>(),0);
        }
        [DataContract]
        private sealed class KnowledgeDocument
        {
            [DataMember(Name="schema")] public int Schema;
            [DataMember(Name="cards")] public List<KnowledgeCard> Cards;
            [DataMember(Name="generatedEvidence")] public KnowledgeEvidence GeneratedEvidence;
        }
        [DataContract]
        private sealed class KnowledgeEvidence
        {
            [DataMember(Name="tags")] public string[] Tags;
            [DataMember(Name="cards")] public List<KnowledgeEvidenceCard> Cards;
        }
        [DataContract]
        private sealed class KnowledgeEvidenceCard
        {
            [DataMember(Name="id")] public int Id;
            [DataMember(Name="sha")] public string Sha;
            [DataMember(Name="effects")] public List<int[]> Effects;
        }
        [DataContract]
        private sealed class KnowledgeCard
        {
            [DataMember(Name="id")] public int Id;
            [DataMember(Name="sha")] public string Sha;
            [DataMember(Name="reviewed")] public bool? Reviewed;
            [DataMember(Name="effects")] public List<KnowledgeEffect> Effects;
        }
        [DataContract]
        private sealed class KnowledgeEffect
        {
            [DataMember(Name="description")] public int Description;
            [DataMember(Name="kind")] public string Kind;
            [DataMember(Name="code")] public string Code;
            [DataMember(Name="type")] public string Type;
            [DataMember(Name="range")] public string Range;
            [DataMember(Name="condition")] public string Condition;
            [DataMember(Name="target")] public string Target;
            [DataMember(Name="targetRange")] public string TargetRange;
            [DataMember(Name="value")] public string Value;
            [DataMember(Name="operation")] public string Operation;
            [DataMember(Name="cost")] public string Cost;
            [DataMember(Name="impact")] public string[] Impact;
        }
        private readonly Dictionary<int,KnowledgeCard> knowledge=new Dictionary<int,KnowledgeCard>();
        private readonly Dictionary<int,KnowledgeCard> generatedKnowledge=new Dictionary<int,KnowledgeCard>();
        private readonly Dictionary<int,KnowledgeEvidenceCard> evidenceByCard=new Dictionary<int,KnowledgeEvidenceCard>();
        private string[] evidenceTags=new string[0];
        private sealed class KnowledgeFileCache
        {
            public long Length, Ticks;
            public KnowledgeDocument Document;
        }
        private static readonly object KnowledgeCacheLock=new object();
        private static readonly Dictionary<string,KnowledgeFileCache> KnowledgeCache=new Dictionary<string,KnowledgeFileCache>();
        private string FindKnowledgeFile(string name,string environmentKey)
        {
            var paths=new List<string>();
            var explicitPath=Environment.GetEnvironmentVariable(environmentKey);
            if(!string.IsNullOrWhiteSpace(explicitPath))paths.Add(explicitPath);
            foreach(string start in new[]{AppDomain.CurrentDomain.BaseDirectory,Environment.CurrentDirectory})
                for(var d=new DirectoryInfo(start);d!=null;d=d.Parent)
                {paths.Add(Path.Combine(d.FullName,"Knowledge",name));paths.Add(Path.Combine(d.FullName,"WindBot","Knowledge",name));}
            return paths.FirstOrDefault(File.Exists);
        }
        private KnowledgeDocument ReadKnowledgeFile(string file)
        {
            lock(KnowledgeCacheLock)
            {
                var info=new FileInfo(file);
                KnowledgeFileCache cached;
                if(KnowledgeCache.TryGetValue(info.FullName,out cached) &&
                    cached.Length==info.Length && cached.Ticks==info.LastWriteTimeUtc.Ticks)return cached.Document;
                KnowledgeDocument doc;
                using(var stream=File.OpenRead(file))
                    doc=(KnowledgeDocument)new DataContractJsonSerializer(typeof(KnowledgeDocument),
                        new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=int.MaxValue}).ReadObject(stream);
                KnowledgeCache[info.FullName]=new KnowledgeFileCache{Length=info.Length,Ticks=info.LastWriteTimeUtc.Ticks,Document=doc};
                return doc;
            }
        }
        private KnowledgeDocument LoadKnowledgeTable(string name,string environmentKey,Dictionary<int,KnowledgeCard> table)
        {
            try
            {
                string file=FindKnowledgeFile(name,environmentKey);
                if(file==null){Audit("KB unavailable: "+name);return null;}
                var doc=ReadKnowledgeFile(file);
                if(doc==null||doc.Schema!=1||doc.Cards==null){Audit("KB unsupported schema: "+name);return null;}
                foreach(var card in doc.Cards)
                    if(card!=null && card.Id>0 && card.Effects!=null && Regex.IsMatch(card.Sha??"","^[0-9a-f]{40}$"))table[card.Id]=card;
                Audit("KB loaded cards="+table.Count+" table="+name+" source="+file);
                return doc;
            }
            catch(Exception ex){table.Clear();Audit("KB load failed "+name+" "+ex.GetType().Name);return null;}
        }
        private void LoadKnowledge()
        {
            var overlay=LoadKnowledgeTable("cards.json","SKYNET_KB_PATH",knowledge);
            LoadKnowledgeTable("cards.generated.json","SKYNET_GENERATED_KB_PATH",generatedKnowledge);
            var evidence=overlay==null?null:overlay.GeneratedEvidence;
            if(evidence!=null && evidence.Tags!=null && evidence.Tags.Length>0 && evidence.Tags.Length<=30 && evidence.Cards!=null)
            {
                evidenceTags=evidence.Tags;
                int records=0;
                foreach(var card in evidence.Cards)
                {
                    KnowledgeCard generated;
                    if(card==null || card.Effects==null || !generatedKnowledge.TryGetValue(card.Id,out generated) || card.Sha!=generated.Sha)continue;
                    if(card.Effects.Any(row=>row==null || row.Length!=2 || row[0]<0 || row[0]>=generated.Effects.Count ||
                        row[1]<=0 || (row[1]>>evidenceTags.Length)!=0))continue;
                    if(card.Effects.Select(row=>row[0]).Distinct().Count()!=card.Effects.Count)continue;
                    evidenceByCard[card.Id]=card;
                    records+=card.Effects.Count;
                }
                Audit("KB generated evidence cards="+evidenceByCard.Count+" effects="+records);
            }
            Audit("KB unique cards="+knowledge.Keys.Union(generatedKnowledge.Keys).Count());
        }
        private string[] EffectEvidence(KnowledgeCard card,int index)
        {
            KnowledgeEvidenceCard entry;
            if(!evidenceByCard.TryGetValue(card.Id,out entry) || entry.Sha!=card.Sha)return new string[0];
            var row=entry.Effects.FirstOrDefault(e=>e[0]==index);
            if(row==null)return new string[0];
            return evidenceTags.Where((tag,i)=>(row[1]&(1<<i))!=0).ToArray();
        }
        private static string GitBlobHash(string raw)
        {
            byte[] bytes=Encoding.UTF8.GetBytes(raw);
            byte[] header=Encoding.ASCII.GetBytes("blob "+bytes.Length+"\0");
            using(var sha=SHA1.Create())return BitConverter.ToString(sha.ComputeHash(header.Concat(bytes).ToArray())).Replace("-","").ToLowerInvariant();
        }
        private bool UseKnowledge(int id,LuaProfile p,string raw)
        {
            KnowledgeCard reviewed,generated,k=null;
            knowledge.TryGetValue(id,out reviewed);
            generatedKnowledge.TryGetValue(id,out generated);
            bool machine=false;
            string hash=raw==null?null:GitBlobHash(raw);
            if(hash!=null)
            {
                if(reviewed!=null && reviewed.Sha==hash){k=reviewed;machine=reviewed.Reviewed==false;}
                else if(generated!=null && generated.Sha==hash){k=generated;machine=true;}
                else
                {
                    if(reviewed!=null||generated!=null)Audit("KB revision mismatch card="+id+"; use live script");
                    return false;
                }
            }
            else
            {
                // Generated snapshot reflects the selected expansion. A reviewed
                // record takes precedence only for the same script revision.
                if(generated!=null && (reviewed==null||reviewed.Sha!=generated.Sha)){k=generated;machine=true;}
                else if(reviewed!=null){k=reviewed;machine=reviewed.Reviewed==false;}
                else return false;
            }
            // Extraction is not semantic verification, even if the version matches.
            p.VersionVerified=hash!=null && !machine;
            p.ScriptMatched=hash!=null;
            for(int index=0;index<k.Effects.Count;index++)
            {
                var e=k.Effects[index];
                LuaKind kind;if(!Enum.TryParse<LuaKind>(e.Kind??"Unknown",out kind))kind=LuaKind.Unknown;
                // Evidence indices belong to the generated registration order only.
                // Reviewed overlay registrations may be grouped or reordered.
                string[] evidence=ReferenceEquals(k,generated)?EffectEvidence(k,index):new string[0];
                p.Effects.Add(new LuaEffect{Description=e.Description,Kind=kind,Code=e.Code??"",Type=e.Type??"",
                    Range=e.Range??"",Condition=e.Condition??"",Target=e.Target??"",TargetRange=e.TargetRange??"",
                    Value=e.Value??"",Operation=e.Operation??"",Cost=e.Cost??"",Impact=e.Impact??new string[0],Evidence=evidence});
            }
            p.Found=p.Effects.Count>0;
            Audit("KB profile card="+id+" version="+(hash!=null?"hash-match":"unverified")+
                " review="+(machine?"generated":"reviewed")+" effects="+p.Effects.Count);
            return p.Found;
        }
        private LuaProfile Profile(int id)
        {
            LuaProfile p;
            if(luaProfiles.TryGetValue(id,out p))return p;
            p=new LuaProfile();luaProfiles[id]=p;
            if(id<=0)return p;
            string source;
            if(!scriptSources.TryGetValue("c"+id+".lua",out source)){UseKnowledge(id,p,null);return p;}
            try
            {
                string raw=ReadScript(source);if(string.IsNullOrEmpty(raw))return p;
                if(UseKnowledge(id,p,raw))return p;
                p.VersionVerified=false; // Static extraction is not a semantic review.
                p.ScriptMatched=true; // exact live text, not a reviewed semantic profile
                string text=LuaStrip(raw);
                var effects=new Dictionary<string,LuaEffect>();
                // Only initial registrations describe standing or available effects.
                // Effects dynamically created in operations are consequences,
                // not standing rules on the card that created them.
                var initial=Regex.Match(text,@"(?m)^\s*function\s+((?:s|c\d+)\.initial_effect)\s*\(");
                string registrations=initial.Success?LuaBody(text,initial.Groups[1].Value,new HashSet<string>(),0):"";
                // Recognize registrations and clones in source order.
                foreach(Match m in Regex.Matches(registrations,@"(?m)^\s*(?:local\s+)?(\w+)\s*=\s*(?:Effect\.CreateEffect\([^\r\n]*?\)|(\w+):Clone\(\))|^\s*(\w+):Set(\w+)\((.*?)\)\s*(?:;)?\s*$|^\s*\w+:RegisterEffect\((\w+)\)",RegexOptions.Multiline))
                {
                    if(m.Groups[1].Success)
                    {
                        LuaEffect parent;
                        effects[m.Groups[1].Value]=m.Groups[2].Success&&effects.TryGetValue(m.Groups[2].Value,out parent)?parent.Copy():new LuaEffect();
                    }
                    else if(m.Groups[3].Success)
                    {
                        LuaEffect e;if(!effects.TryGetValue(m.Groups[3].Value,out e))continue;
                        string value=m.Groups[5].Value.Trim();
                        switch(m.Groups[4].Value)
                        {
                            case "Code":e.Code=value;break;
                            case "Range":e.Range=value;break;
                            case "Type":e.Type=value;break;
                            case "Condition":e.Condition=value;break;
                            case "Target":e.Target=value;break;
                            case "TargetRange":e.TargetRange=value;break;
                            case "Value":e.Value=value;break;
                            case "Operation":e.Operation=value;break;
                            case "Cost":e.Cost=value;break;
                            case "Description":
                                var d=Regex.Match(value,@",\s*(\d+)\s*\)");
                                int desc;if(d.Success&&int.TryParse(d.Groups[1].Value,out desc))e.Description=desc;
                                break;
                        }
                    }
                    else if(m.Groups[6].Success)
                    {
                        LuaEffect e;if(!effects.TryGetValue(m.Groups[6].Value,out e))continue;
                        e=e.Copy();
                        e.Condition=LuaCallback(text,e.Condition);
                        e.Target=LuaCallback(text,e.Target);
                        e.Value=LuaCallback(text,e.Value);
                        e.Cost=LuaCallback(text,e.Cost);
                        e.Operation=LuaCallback(text,e.Operation);
                        string op=e.Operation;
                        if(e.Code.Contains("EFFECT_TO_GRAVE_REDIRECT") && e.Value.Contains("LOCATION_REMOVED"))e.Kind|=LuaKind.Redirect|LuaKind.Rule;
                        if((e.Type.Contains("EFFECT_TYPE_FIELD")||e.Type.Contains("EFFECT_TYPE_SINGLE")) &&
                            (e.Code.Contains("EFFECT_CANNOT_")||e.Code.Contains("EFFECT_DISABLE")||e.Code.Contains("EFFECT_IMMUNE_EFFECT")))e.Kind|=LuaKind.Rule;
                        if(e.Code.Contains("EFFECT_INDESTRUCTABLE_BATTLE"))e.Kind|=LuaKind.BattleProtection;
                        if(Regex.IsMatch(op,@"Duel\.Negate(?:Activation|Effect)\s*\("))e.Kind|=LuaKind.Negate;
                        if(Regex.IsMatch(op,@"Duel\.(?:Destroy|Remove|SendtoGrave|SendtoDeck|SendtoHand)\s*\("))e.Kind|=LuaKind.Remove;
                        if(Regex.IsMatch(op,@"Duel\.(?:SpecialSummon|Summon|Draw|SendtoHand|SSet)\s*\("))e.Kind|=LuaKind.Engine;
                        if(e.Range.Contains("LOCATION_GRAVE") && (e.Kind&LuaKind.Engine)!=0)e.Kind|=LuaKind.Recur;
                        if(op.Contains("EFFECT_DIRECT_ATTACK"))e.Kind|=LuaKind.Direct;
                        if(op.Contains("EFFECT_UPDATE_ATTACK")||op.Contains("EFFECT_SET_ATTACK"))e.Kind|=LuaKind.Boost;
                        if(op.Contains("EFFECT_CHANGE_ATTRIBUTE"))e.Kind|=LuaKind.Attribute;
                        if(e.Kind==LuaKind.None)e.Kind=LuaKind.Unknown;
                        p.Effects.Add(e);
                    }
                }
                p.Found=p.Effects.Count>0;
                Audit("lua profile card="+id+" source="+source+" effects="+p.Effects.Count+
                    " kinds="+string.Join(",",p.Effects.Select(e=>e.Description+":"+e.Kind)));
            }
            catch(Exception ex){Audit("lua profile failed card="+id+" "+ex.GetType().Name);}
            return p;
        }
        private bool PublicLuaCard(ClientCard c)
        {
            return c!=null && c.Id>0 && c.Controller==1 &&
                (c.Location==CardLocation.Grave || c.IsFaceup() &&
                 (c.Location==CardLocation.MonsterZone||c.Location==CardLocation.SpellZone||c.Location==CardLocation.Removed));
        }
        private bool LuaRange(LuaEffect e,ClientCard c)
        {
            if(e.Range.Length==0)return true;
            return (c.Location==CardLocation.MonsterZone||c.Location==CardLocation.SpellZone)&&e.Range.Contains("LOCATION_ONFIELD") ||
                c.Location==CardLocation.MonsterZone&&e.Range.Contains("LOCATION_MZONE") ||
                c.Location==CardLocation.SpellZone&&(e.Range.Contains("LOCATION_SZONE")||e.Range.Contains("LOCATION_FZONE")||e.Range.Contains("LOCATION_PZONE")) ||
                c.Location==CardLocation.Grave&&e.Range.Contains("LOCATION_GRAVE") ||
                c.Location==CardLocation.Hand&&e.Range.Contains("LOCATION_HAND") ||
                c.Location==CardLocation.Removed&&e.Range.Contains("LOCATION_REMOVED") ||
                c.Location==CardLocation.Extra&&e.Range.Contains("LOCATION_EXTRA") ||
                c.Location==CardLocation.Deck&&e.Range.Contains("LOCATION_DECK");
        }
        // Three-valued conditions: only recognized exact zone tests and empty
        // conditions are proved true. Unknown is not an unconditional rule.
        private int LuaCondition(LuaEffect e,ClientCard c)
        {
            string cond=e.Condition.Trim();
            if(cond.Length==0)return 1;
            if(cond=="emz")return c.Sequence>=5?1:0;
            if(cond=="mmz")return c.Sequence<5?1:0;
            if(Regex.IsMatch(cond,@"^[\w.]+\s*e\s*\)\s*return\s+Duel\.IsExistingMatchingCard\(\s*Card\.IsFacedown\s*,\s*e:GetHandlerPlayer\(\)\s*,\s*LOCATION_ONFIELD\s*,\s*0\s*,\s*1\s*,\s*nil\s*\)\s*$"))
            {
                var field=c.Controller==0?Bot:Enemy;
                return field.GetMonsters().Concat(field.GetSpells()).Any(t=>t.IsFacedown())?1:0;
            }
            // Exact public equip-count predicates, not an inference from tags.
            var eq=Regex.Match(cond,@"^[\w.]+\s*e\s*\)\s*return\s+e:GetHandler\(\):GetEquipCount\(\)\s*(==|>|>=)\s*(\d+)\s*$");
            if(eq.Success)
            {
                int count=c.EquipCards.Count(t=>t.IsFaceup()&&t.Location==CardLocation.SpellZone);
                int value=int.Parse(eq.Groups[2].Value);
                return (eq.Groups[1].Value=="=="?count==value:eq.Groups[1].Value==">"?count>value:count>=value)?1:0;
            }
            // Some exact field conditions pass a callback as an argument.
            // Recover that callback from the matching script instead of
            // assuming an arbitrary IsExistingMatchingCard is true.
            var fieldEquip=Regex.Match(cond,@"^[\w.]+\s*e\s*\)\s*return\s+Duel\.IsExistingMatchingCard\(\s*((?:s|c\d+)\.\w+)\s*,\s*e:GetHandlerPlayer\(\)\s*,\s*LOCATION_ONFIELD\s*,\s*0\s*,\s*1\s*,\s*nil\s*\)\s*$");
            if(fieldEquip.Success)
            {
                string source;
                if(scriptSources.TryGetValue("c"+c.Id+".lua",out source))
                {
                    try
                    {
                        string body=LuaBody(LuaStrip(ReadScript(source)??""),fieldEquip.Groups[1].Value,new HashSet<string>(),0);
                        if(Regex.IsMatch(body,@"^\s*c\s*\)\s*return\s+c:GetEquipTarget\(\)\s+or\s+\(c:IsFaceup\(\)\s+and\s+c:IsType\(TYPE_EQUIP\)\)\s*$"))
                        {
                            var field=c.Controller==0?Bot:Enemy;
                            return field.GetSpells().Any(t=>t.IsFaceup()&&(t.EquipTarget!=null||t.HasType(CardType.Equip)))?1:0;
                        }
                    }
                    catch(IOException){}
                }
            }
            var m=Regex.Match(cond,@"^[\w.]+\s*e\s*\)\s*return\s+e:GetHandler\(\):GetSequence\(\)\s*(<|>)\s*(\d+)\s*$");
            if(!m.Success)return -1;
            int limit;if(!int.TryParse(m.Groups[2].Value,out limit))return -1;
            return (m.Groups[1].Value=="<"?c.Sequence<limit:c.Sequence>limit)?1:0;
        }
        private bool LuaHas(ClientCard c,LuaKind kind,bool possible=false)
        {
            return PublicLuaCard(c)&&(possible||Profile(c.Id).VersionVerified)&&Profile(c.Id).Effects.Any(e=>(e.Kind&kind)!=0&&LuaRange(e,c)&&
                (possible?LuaCondition(e,c)!=0:LuaCondition(e,c)==1));
        }
        private bool LuaGraveDirect(ClientCard c)
        {
            return PublicLuaCard(c)&&Profile(c.Id).Effects.Any(e=>e.Range.Contains("LOCATION_GRAVE")&&(e.Kind&LuaKind.Direct)!=0);
        }
        private bool LuaRedirect(ClientCard c,bool monster)
        {
            if(!PublicLuaCard(c)||!c.IsFaceup()||c.IsDisabled()||crownProtected.Contains(c))return false;
            return Profile(c.Id).VersionVerified && Profile(c.Id).Effects.Any(e=>(e.Kind&LuaKind.Redirect)!=0&&LuaRange(e,c)&&LuaCondition(e,c)==1&&
                (e.TargetRange.Replace(" ","").StartsWith("1,1",StringComparison.Ordinal)||
                 e.TargetRange.Replace(" ","").StartsWith("0,",StringComparison.Ordinal)&&e.Target.Contains("GetOwner()~=e:GetHandlerPlayer()"))&&
                (e.Target.Trim().Length==0 || monster&&e.Target.Contains("aux.DimensionalFissureTarget")));
        }
        private bool LuaCounter(ClientCard c)
        {
            // A generic EVENT_CHAINING registration is not proof of an omni-negate.
            // Only unconditional conditions or explicit chain-disablable checks
            // without location/type restrictions qualify as a shared counter.
            return PublicLuaCard(c)&&Profile(c.Id).Effects.Any(e=>{
                if((e.Kind&LuaKind.Negate)==0 || !LuaRange(e,c) || !e.Code.Contains("EVENT_CHAINING") || LuaCondition(e,c)==0)return false;
                if(e.Impact.Contains("grave_chain_negate"))return false;
                string cond=e.Condition;
                if(cond.Length==0)return true;
                return (cond.Contains("Duel.IsChainDisablable")||cond.Contains("Duel.IsChainNegatable")) &&
                    !new[]{"LOCATION_","CHAININFO_TRIGGERING_LOCATION","IsActiveType","IsHasType","IsType","TYPE_","IsSetCard","IsCode","GetHandler","GetAttack","GetTurnPlayer","GetCurrentPhase","GetFlagEffect","IsSummonType"}.Any(token=>cond.Contains(token));
            });
        }
        private bool LuaUnknown(ClientCard c)
        {
            if(!PublicLuaCard(c))return false;
            var p=Profile(c.Id);
            return !p.Found || !p.VersionVerified || p.Effects.Any(e=>LuaRange(e,c)&&
                ((e.Kind&LuaKind.Unknown)!=0||LuaCondition(e,c)<0));
        }

        private string PublicEffectText(ClientCard c)
        {
            if(c==null || c.Data==null)return "";
            if(c.Controller==1 && (c.Location==CardLocation.Hand ||
                c.Location==CardLocation.Deck || c.IsFacedown() && c.Location!=CardLocation.Grave))return "";
            return (c.Data.Description??"").ToLowerInvariant();
        }
        private bool KnownCounterTrap(ClientCard c)
        {
            if(c==null || c.Controller!=1 || c.Location!=CardLocation.SpellZone)return false;
            int id;
            if(!knownEnemySets.TryGetValue(c,out id))return false;
            // Publicly moved to the set zone from the graveyard, not guessed
            // from hidden card IDs. Check known activation requirements.
            if(id==51339637)return Enemy.GetMonsters().Any(m=>m.IsFaceup() && m.HasType(CardType.Link) && m.HasSetcode(0x119));
            if(id==703897)return Enemy.GetMonsters().Any(m=>m.IsFaceup() && m.HasSetcode(0x11b) && m.HasType(CardType.Link));
            if(id==19271881)return c.IsFacedown()&&Enemy.GetMonsters().Any(m=>m.IsFaceup()&&m.HasType(CardType.Fusion)&&PublicAlbazFusion(m));
            return id==41420027;
        }
        private int KnownCounterTraps(){return Enemy.GetSpells().Count(KnownCounterTrap);}
        private bool PublicRecursion(ClientCard c)
        {
            return LuaHas(c,LuaKind.Recur,true) || PublicLuaCard(c)&&Profile(c.Id).Effects.Any(e=>
                (e.Kind&LuaKind.Engine)!=0&&e.Operation.Contains("LOCATION_GRAVE"));
        }
        private bool RecurringEngine(ClientCard c)
        {
            return c!=null && c.Controller==1 && c.IsFaceup() && !c.IsDisabled() &&
                (PublicRecursion(c) || c.IsCode(87871125,26889158,87327776,56003780,20618081) && c.Location==CardLocation.MonsterZone ||
                 c.IsCode(1295111) && c.Location==CardLocation.SpellZone && Enemy.GetMonsters().Any(m=>m.IsFaceup() && m.IsCode(87871125,14812471,41463181)));
        }
        private bool EngineHub(ClientCard c)
        {
            return Threat(c) && (RecurringEngine(c) || c.IsCode(63436931, 73542331, 95474755, 7511613,
                34909328, 9603252, 69964858, 22623509, 7656689, 84523092,
                21522601, 62318994, 67680512, 80453041));
        }

        private bool CanAnchor(ClientCard c)
        {
            return Threat(c) && CompatibleRemoval(c, RemovalMethod.Negate, false, true) && !PendingNegation(c);
        }

        private int EnemyAttackPressure()
        {
            return Enemy.GetMonsters().Where(c => c.IsFaceup() &&
                !crownProtected.Contains(c) && (c.IsAttack() || c.IsMonsterAttackWhileInDefPos()) &&
                !borrowedMonsters.Contains(c)).Sum(c => Math.Max(0, c.GetAttackPower()));
        }

        private bool SurvivalRisk()
        {
            int pressure = EnemyAttackPressure();
            // Gross visible pressure, not guaranteed damage: bodies, replay,
            // revival and unknown attack restrictions can change the result.
            // The danger margin must never hide actual lethal at low LP.
            // Gross pressure is still only a warning, not guaranteed damage.
            return pressure>0&&(pressure>=Bot.LifePoints||
                pressure>=Math.Max(1500,Bot.LifePoints-1500)||
                Bot.LifePoints<=2500&&pressure>=1500);
        }
        private bool CurrentAttackLethal(ClientCard attacker)
        {
            if(Own||!Bot.UnderAttack||attacker==null||attacker!=Enemy.BattlingMonster||
                !attacker.IsFaceup()||crownProtected.Contains(attacker)||AlreadyCovered(attacker))return false;
            var defender=Bot.BattlingMonster;
            int attack=Math.Max(0,attacker.GetAttackPower());
            // A normal defence-position battle does not deal LP damage.
            // Unmodelled piercing remains a separate risk, not a lethal proof.
            int damage=defender==null?attack:defender.IsAttack()?Math.Max(0,attack-Power(defender)):0;
            return damage>0&&damage>=Bot.LifePoints;
        }

        private bool DangerousAttacker(ClientCard c)
        {
            return !Own && Bot.UnderAttack && c != null && c == Enemy.BattlingMonster &&
                c.Controller == 1 && c.IsFaceup() && !crownProtected.Contains(c) &&
                !AlreadyCovered(c) && (Bot.BattlingMonster == null ||
                c.GetAttackPower() >= Power(Bot.BattlingMonster) || SurvivalRisk());
        }

        private bool IsCounterDescription(ChainInfo x)
        {
            return x!=null && (x.IsActivateCode(89604813,12381100,27548199,37818794,84815190,70636044,Georgius) &&
                x.ActivateDescription==StringId(x.ActivateId,1) ||
                x.IsActivateCode(63767246,50954680,80453041,84330567) && x.ActivateDescription==StringId(x.ActivateId,0));
        }
        private bool CounterSpentInChain(ClientCard c,bool spell)
        {
            if(c==null)return false;
            for(int i=1;i<Duel.CurrentChainInfo.Count;i++)
            {
                var x=Duel.CurrentChainInfo[i];var prev=Duel.CurrentChainInfo[i-1];
                if(x.ActivatePlayer!=1 || prev.ActivatePlayer!=0 || !IsCounterDescription(x))continue;
                if(x.IsActivateCode(12381100) && c.IsCode(12381100))
                {if((prev.ActivateType&(int)(spell?CardType.Spell:CardType.Monster))!=0)return true;continue;}
                if(x.RelatedCard!=c)continue;
                if(spell && x.IsActivateCode(50954680,80453041) || !spell && x.IsActivateCode(63767246))continue;
                return true;
            }
            return false;
        }
        private bool SpellNegator(ClientCard c)
        {
            return Threat(c) && !crownProtected.Contains(c) && !spellNegateUsed.Contains(c) &&
                !baronneUsed.Contains(c) && !(c.IsCode(12381100)&&magiaSpellUsed) && !CounterSpentInChain(c,true) &&
                (c.IsCode(Georgius) ? Enemy.GetSpells().Any(e => e.IsFaceup() && e.EquipTarget != null) :
                LuaCounter(c)||c.IsCode(89604813,12381100,21123811,84815190,27548199,63767246,61257789,33198837,99916754,70636044,37818794));
        }

        private int SpellNegateCount()
        {
            return Enemy.GetMonsters().Count(SpellNegator);
        }

        private bool CanPayDroplet(ClientCard c)
        {
            if(c==null||c==Card||c.IsCode(CardId.Token))return false;
            if(CanSpendFieldRaye(c)||IsSpentActivation(c))return true;
            if(c.IsCode(CardId.Raye,CardId.Roze))return Bot.Hand.Any(x=>x!=c&&x.IsCode(c.Id));
            if(c.IsCode(CardId.HornetDrones,CardId.Rota,CardId.Engage,CardId.Linkage))return false;
            if(c.IsMonster()&&c.Location==CardLocation.MonsterZone)return false;
            if(c.IsCode(CardId.WidowAnchor,CardId.Crown,CardId.Fallen,CardId.Lemnisgate,CardId.Droplet,CardId.Crossout))
                return Bot.Hand.Count(x=>x.Id==c.Id)>1;
            return CanSpendCard(c);
        }

        private List<ClientCard> DropletCosts()
        {
            return LimitDropletCosts(Bot.Hand.Concat(Bot.GetSpells()).Concat(Bot.GetMonsters()).Where(c => c != Card &&
                !CannotReachGrave(c) && CanPayDroplet(c)));
        }

        private List<ClientCard> LimitDropletCosts(IEnumerable<ClientCard> cards)
        {
            // Multiple individually affordable copies are not necessarily
            // affordable together. Always leave one copy of each starter.
            var result = new List<ClientCard>();
            foreach (var c in cards.OrderByDescending(IsSpentActivation).ThenByDescending(IsDrawResource))
            {
                if (c.Location == CardLocation.Hand && c.IsCode(CardId.Raye, CardId.Roze) &&
                    result.Count(x => x.Location == CardLocation.Hand && x.Id == c.Id) >= Bot.Hand.Count(x => x.Id == c.Id) - 1) continue;
                result.Add(c);
            }
            return result;
        }

        private bool CheapSpellBait()
        {
            // Only defer a breaker for a bait which a handler can actually play.
            return Has(CardId.Upstart) && DefaultCheckWhetherBotCanDraw() &&
                    (Has(CardId.Engage) || Has(CardId.Linkage) || Has(CardId.Rota)) ||
                !normalUsed && !Has(CardId.Raye) && Has(CardId.Rota) && Has(CardId.Engage) &&
                    Bot.HasInDeck(CardId.Raye, CardId.Roze) ||
                Open && Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() &&
                    (Has(CardId.Linkage) || Has(CardId.Fallen) || Has(CardId.HornetDrones) || !normalUsed && Has(CardId.Raye));
        }

        // Rulkallos negates effects that include Special Summoning, not
        // arbitrary Spells. Keep its once-per-turn allowance separate.
        private bool SpecialSummonNegator(ClientCard c)
        {
            return Threat(c) && c.IsCode(84330567) && !rulkallosUsed && !CounterSpentInChain(c,true);
        }

        private bool DropletEscapeResponse(ClientCard c)
        {
            // Public effects which can move a threatened monster out of the
            // resolution pool (I:P, S:P), rather than every generic engine card.
            return Threat(c) && c.IsCode(65741786, 29301450) &&
                (c.IsCode(29301450) || Enemy.GetMonsterCount() >= 2);
        }

        private bool NeedMonsterDropletCost()
        {
            return SpellNegateCount() > 0 || Enemy.GetMonsters().Any(DropletEscapeResponse);
        }

        private bool CanSpendFieldRaye(ClientCard c)
        {
            // Only trade the on-field starter when its replacement is already
            // available: Droplet opens the main zone for Drones -> Kagari,
            // while Raye is retained in GY for future revival.
            return Own && Main1 && c != null && c.IsCode(CardId.Raye) &&
                c.Location == CardLocation.MonsterZone && c.Controller == 0 &&
                Bot.GetMonsterCount() == 1 && !crownProtected.Contains(c) &&
                Enemy.GetMonsters().Any(DropletEscapeResponse) && Has(CardId.HornetDrones) &&
                Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell) &&
                !GraveRedirect(true) && !DirectLethal();
        }

        private bool LiveDisruptor(ClientCard c)
        {
            return Threat(c) && (ActiveRuleThreat(c) || c.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
                SpellNegator(c) || SpecialSummonNegator(c) || DropletEscapeResponse(c) || EngineHub(c) || c.IsCode(50954680, 44508094, 26268488, 94977269));
        }

        private bool BattleProtected(ClientCard c)
        {
            if (c == null) return false;
            if (crownProtected.Contains(c)) return true;
            if (c.IsCode(78371393, 4779091, 31764700, 90829280, 80453041, 47172959) &&
                Enemy.GetSpells().Any(x => x.IsCode(65261141) && x.IsFaceup() && !x.IsDisabled())) return true;
            return !c.IsDisabled() && (LuaHas(c,LuaKind.BattleProtection,true)||c.IsMonsterInvincible() || c.IsMonsterDangerous() ||
                c.IsCode(80453041, 78371393, 4779091, 31764700, 90829280, 47172959));
        }

        private bool SafeBattleRemoval(ClientCard c, int attack)
        {
            return c != null && c.IsFaceup() && !BattleProtected(c) && Power(c)+KnownBattleBoost(c) < attack;
        }

        private int AvailableBattlePower()
        {
            int power = Bot.GetMonsters().Where(c => c.IsAttack() && (!Battle || !c.Attacked))
                .Select(c => Math.Max(0, c.Attack)).DefaultIfEmpty(0).Max();
            if (Main1 && (StarterInHand() || Ace != null))
            {
                if (Ready(CardId.Kagari)) power = Math.Max(power, KagariBaseDamage());
                if (Ready(CardId.Zero)) power = Math.Max(power, 2000);
                if (LiveLinkage && (Bot.HasInGraveyard(CardId.Raye) || Has(CardId.Raye) ||
                    Bot.HasInMonstersZone(CardId.Raye)))
                    power = Math.Max(power, Ready(CardId.Zero) ? 3000 : 2500);
            }
            return power;
        }

        private bool PendingEnemyFieldEffect(ClientCard c)
        {
            if (c == null) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.ActivatePlayer == 1 && x.RelatedCard == c) return true;
            }
            return false;
        }

        // A removal must answer a real threat, rule or combat obstruction.
        private bool MustAddressThreat(ClientCard c)
        {
            if(c==null||c.Controller!=1||crownProtected.Contains(c))return false;
            if(DangerousAttacker(c)||MeaningfulHostileEffect(c)&&(c.IsMonster()||PersistentSpellTrap(c))||
                ActiveRuleThreat(c)||KnownCounterTrap(c)||RecurringEngine(c))return true;
            if(c.IsFaceup()&&!c.IsDisabled()&&c.IsCode(90351981)&&
                Enemy.Graveyard.Any(g=>g.IsCode(4055337,57835716,21441617,93920420)))return true;
            if(c.IsMonster())
            {
                if(c.IsFacedown())return false;
                if(LiveDisruptor(c)||BattleProtected(c)||!Own&&SurvivalRisk()&&c.IsAttack()&&c.Attack>=1500)return true;
                int power=AvailableBattlePower();
                return power>0&&Power(c)>=power||!Own&&c.Attack>=Bot.LifePoints;
            }
            int knownId;
            if(c.IsFacedown()&&knownEnemySets.TryGetValue(c,out knownId))
            {
                if(knownId==80280737&&!Enemy.GetMonsters().Any(m=>m.IsFaceup()&&m.HasType(CardType.Synchro)))return false;
                var profile=Profile(knownId);
                return profile.Found&&profile.Effects.Any(e=>(e.Kind&(LuaKind.Negate|LuaKind.Remove))!=0);
            }
            return false;
        }

        private bool NeedsProactiveSuppression(ClientCard c)
        {
            if (!Threat(c) || !CompatibleRemoval(c, RemovalMethod.Negate, false, false)) return false;
            if (LiveDisruptor(c) || BattleProtected(c)) return true;
            int power = AvailableBattlePower();
            return power > 0 && Power(c) >= power && c.IsAttack() && c.Attack / 2 < power;
        }

        private bool PreferFallenRemoval()
        {
            if (!Main1 || !Quiet || fallenSpent ||
                !Bot.HasInExtra(CardId.Albion) && !Bot.HasInExtra(CardId.Ecclesia)) return false;
            if (!Has(CardId.Fallen) && !Bot.GetSpells().Any(c => c.IsCode(CardId.Fallen) &&
                !setThisTurn.Contains(c) && !c.IsDisabled())) return false;
            var enemies = Enemy.GetMonsters();
            if (enemies.Count != 1 || !UsefulRemoval(enemies[0], false)) return false;
            var blocker = enemies[0];
            if (!MustAddressThreat(blocker) || blocker.IsShouldNotBeTarget() || blocker.IsShouldNotBeSpellTrapTarget()) return false;
            // Preserve the option to suppress a known live omni-negate before
            // removal if a monster cost can actually block its response.
            if (SpellNegator(blocker)) return false;
            return true;
        }

        private bool Droplet()
        {
            var costs = DropletCosts();
            if (GraveRedirect(false) || costs.Count == 0) return false;
            var active = EnemyChain;
            bool reactive = Threat(active) && MeaningfulHostileEffect(active) && active.Location == CardLocation.MonsterZone &&
                CompatibleRemoval(active, RemovalMethod.Negate, false, false) && !PendingNegation(active);
            var problems = Enemy.GetMonsters().Where(c => NeedsProactiveSuppression(c) && !AlreadyCovered(c))
                .OrderByDescending(MustAddressThreat).ToList();
            int counters = Enemy.GetMonsters().Count(c => SpellNegator(c) && c != active);
            bool monsterLock = costs.Any(c => c.IsMonster());
            bool escapeResponse = Enemy.GetMonsters().Any(DropletEscapeResponse);
            if (reactive)
            {
                if ((counters > 0 || escapeResponse) && !monsterLock && Own && !EngineHub(active) && !SurvivalRisk() &&
                    !Bot.GetMonsters().Any(Threatened) && !Bot.UnderAttack)
                {
                    Logger.DebugWriteLine("[SkyStriker2026:hold] Droplet: live secondary negate and no safe monster cost");
                    return false;
                }
                pendingDropletTarget = active;
                plannedDropletCount = 1;
                if (Own && Main1 && monsterLock)
                    plannedDropletCount = Math.Min(costs.Count, Math.Max(1, problems.Count + (problems.Contains(active) ? 0 : 1)));
                return true;
            }
            if (DangerousAttacker(Enemy.BattlingMonster) && Threat(Enemy.BattlingMonster) &&
                CompatibleRemoval(Enemy.BattlingMonster, RemovalMethod.Negate, false, false))
            {
                pendingDropletTarget = Enemy.BattlingMonster;
                plannedDropletCount = 1;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Droplet reduces dangerous attack");
                return true;
            }
            if (!Main1 || !Quiet || ImmediateRoute() || problems.Count == 0 || HoldQuietMainReaction(CardId.Droplet)) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints) return false;
            if (PreferFallenRemoval()) return false;
            if (KnownCounterTraps()>0 && CheapSpellBait())
            {Audit("Droplet hold: publicly tracked counter trap; bait first");return false;}
            if (SpellNegateCount() > 0 && !monsterLock && (CheapSpellBait() || HasLiveQuick(CardId.Crown) ||
                HasLiveQuick(CardId.WidowAnchor) && Open && Enemy.GetMonsters().Any(CanAnchor)))
            {
                Logger.DebugWriteLine("[SkyStriker2026:hold] Droplet: preserve breaker until spell negate is baited");
                return false;
            }
            pendingDropletTarget = problems[0];
            plannedDropletCount = monsterLock ? Math.Min(costs.Count, problems.Count) : 1;
            return true;
        }

        // Ordinary Spells/Traps resolve even if destroyed or bounced; do not
        // mistake removal for negation. Persistent cards are different.
        private bool PersistentSpellTrap(ClientCard c)
        {
            return c.HasType(CardType.Continuous) || c.HasType(CardType.Field) ||
                c.HasType(CardType.Equip) || c.HasType(CardType.Pendulum);
        }

        private bool PendingNegation(ClientCard c)
        {
            if (c == null) return false;
            // A lower chain link cannot negate an effect which resolves
            // before it. Locate the latest activation of the card.
            int activation = -1;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
                if (Duel.CurrentChainInfo[i].ActivatePlayer == 1 &&
                    Duel.CurrentChainInfo[i].RelatedCard == c && PendingLink(i)) activation = i;
            return NegationAbove(c, activation);
        }

        private static bool IsLaterChainResponse(int response,int target,int activation)
        {return activation>=0&&response>target&&target==activation+1;}
        private bool NegationAbove(ClientCard c, int activation)
        {
            if (c == null) return false;
            for (int i = activation + 1; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                int answered;
                if(reactionStops.TryGetValue(i+1,out answered)&&IsLaterChainResponse(i+1,answered,activation))return true;
                if (x.IsActivateCode(CardId.WidowAnchor) &&
                    (c == pendingAnchor || x.Targets != null && x.Targets.Contains(c))) return true;
                if (x.IsActivateCode(CardId.Droplet) && c == pendingDropletTarget ||
                    x.IsActivateCode(CardId.Crown) && c == pendingCrown) return true;
                if (x.IsActivateCode(CardId.Crossout) && pendingCrossoutLink > 0 &&
                    pendingCrossoutLink <= Duel.CurrentChainInfo.Count &&
                    Duel.CurrentChainInfo[pendingCrossoutLink - 1].RelatedCard == c) return true;
            }
            return false;
        }

        private bool AwaitingOwnRemoval()
        {
            int index = Duel.CurrentChainInfo.Count - 1;
            if (index < 0 || !PendingLink(index))
                return false;
            var link = Duel.CurrentChainInfo[index];
            if (link.ActivatePlayer != 0)
                return false;
            if (link.IsActivateCode(CardId.Zero))
                return plannedSplitDecision && plannedSplitTarget != null &&
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).Contains(plannedSplitTarget);
            if (link.IsActivateCode(CardId.Lemnisgate))
                return plannedBounce != null && plannedBounce.Any(c => c.Controller == 1);
            return link.IsActivateCode(CardId.Fallen, CardId.Amatsu, CardId.Azalea, CardId.Camellia, CardId.Zeke) &&
                link.Targets.Any(c => c.Controller == 1);
        }

        private bool AlreadyCovered(ClientCard c)
        {
            if (c == null) return false;
            if (crownProtected.Contains(c)) return true;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1)) continue;
                // During resolution only lower links still have to resolve.
                if (Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                // Zero and Lemnisgate choose their removals on resolution.
                // Their reserved victims never appear in the native target list.
                if (x.IsActivateCode(CardId.Zero) && plannedSplitDecision && c == plannedSplitTarget ||
                    x.IsActivateCode(CardId.Lemnisgate) && plannedBounce != null && plannedBounce.Contains(c))
                    return true;
                if (x.IsActivateCode(CardId.Fallen, CardId.Ecclesia, CardId.Zero, CardId.Amatsu, CardId.Azalea, CardId.Camellia, CardId.Zeke, CardId.WidowAnchor) &&
                    x.Targets != null && x.Targets.Contains(c)) return true;
                if (x.IsActivateCode(CardId.Droplet) && c == pendingDropletTarget ||
                    x.IsActivateCode(CardId.Crown) && c == pendingCrown ||
                    x.IsActivateCode(CardId.WidowAnchor) && c == pendingAnchor) return true;
                if (x.IsActivateCode(CardId.Crossout) && pendingCrossoutLink > 0 &&
                    pendingCrossoutLink <= Duel.CurrentChainInfo.Count &&
                    Duel.CurrentChainInfo[pendingCrossoutLink - 1].RelatedCard == c) return true;
            }
            return false;
        }

        // The intended operation and its source matter more than threat rank.
        // These properties come from the bundled Lua scripts, not opponent
        // deck labels. Unknown/conditional protections are not guaranteed.
        private enum RemovalMethod { Destroy, Bounce, Banish, Send, Negate, Control }

        private bool EffectImmune(ClientCard c, bool monsterSource)
        {
            if (c == null || !c.IsFaceup()) return false;
            if (crownProtected.Contains(c)) return true;
            if(PublicStandingProtection(c,"EFFECT_IMMUNE_EFFECT"))return true;
            if (c.IsDisabled()) return false;
            if (c.IsCode(86221741, 11738489, 54082269) ||
                c.IsCode(42632209) && c.Sequence >= 5) return true;
            if (monsterSource && c.HasSetcode(0x145) && Enemy.GetMonsters().Any(m =>
                m.IsCode(51522296) && m.IsFaceup() && !m.IsDisabled())) return true;
            return false;
        }

        [Flags]
        private enum GrantedRule { None=0, Destroy=1, Target=2 }
        private sealed class ResolvedGrant
        {
            public GrantedRule Rules;
            public int ThroughTurn;
        }
        // Per affected card, not per source: effects registered on another
        // monster may remain after their source leaves or is negated.
        private readonly Dictionary<ClientCard,ResolvedGrant> resolvedGrants=new Dictionary<ClientCard,ResolvedGrant>();
        private bool HasResolvedGrant(ClientCard c,GrantedRule rule)
        {
            ResolvedGrant g;
            return c!=null&&c.IsFaceup()&&c.Location==CardLocation.MonsterZone&&
                resolvedGrants.TryGetValue(c,out g)&&Duel.Turn<=g.ThroughTurn&&(g.Rules&rule)!=0;
        }
        private void ObserveResolvedGrants(ChainInfo x)
        {
            if(x==null||Duel.IsCurrentSolvingChainNegated())return;
            // Verified c40908371.effop: take the face-up Dragons at resolution,
            // register SINGLE protection with CANNOT_DISABLE and END reset=2.
            // The standby revival has a different description.
            if(!x.IsActivateCode(40908371)||
                (x.ActivateDescription!=StringId(40908371,0)&&
                 !(x.ActivateDescription==-1&&Duel.Phase!=DuelPhase.Standby)))return;
            var field=x.ActivatePlayer==0?Bot:Enemy;
            foreach(var c in field.GetMonsters().Where(c=>c.IsFaceup()&&c.HasRace(CardRace.Dragon)))
            {
                resolvedGrants[c]=new ResolvedGrant{Rules=GrantedRule.Destroy|GrantedRule.Target,ThroughTurn=Duel.Turn+1};
                Audit("resolved grant destroy+target card="+AuditCard(c)+" throughTurn="+(Duel.Turn+1));
            }
        }
        // Interpret a narrow exact subset of initial Lua registrations.
        // It applies to any matching card in the KB, including field-wide
        // protection granted by another monster and equipped-card rules.
        // Unsupported conditions are conservative possible restrictions,
        // not evidence that a removal will succeed.
        private static bool MatchRuleLiteral(ClientCard c,string predicate,string literal)
        {
            int id;
            if(predicate=="IsCode"||predicate=="IsSetCard")
            {
                if(literal.StartsWith("0x",StringComparison.OrdinalIgnoreCase))
                {if(!int.TryParse(literal.Substring(2),System.Globalization.NumberStyles.HexNumber,null,out id))return false;}
                else if(!int.TryParse(literal,out id))return false;
                return predicate=="IsCode"?c.IsCode(id):c.HasSetcode(id);
            }
            if(predicate=="IsAttribute"&&literal.StartsWith("ATTRIBUTE_",StringComparison.Ordinal))
            {
                CardAttribute attr;
                return Enum.TryParse<CardAttribute>(literal.Substring(10).Replace("_",""),true,out attr)&&
                    (c.Attribute&(int)attr)!=0;
            }
            if(predicate=="IsRace"&&literal.StartsWith("RACE_",StringComparison.Ordinal))
            {
                CardRace race;
                return Enum.TryParse<CardRace>(literal.Substring(5).Replace("_",""),true,out race)&&c.HasRace(race);
            }
            if(predicate=="IsType"&&literal.StartsWith("TYPE_",StringComparison.Ordinal))
            {
                CardType type;
                return Enum.TryParse<CardType>(literal.Substring(5).Replace("_",""),true,out type)&&c.HasType(type);
            }
            return false;
        }
        private static bool MatchStandingTarget(ClientCard affected,ClientCard source,string target)
        {
            target=target.Trim();
            if(target==""||target=="aux.TRUE")return true;
            // Linked-group protection is relative to the source controller.
            // Use the public link markers, not adjacency or archetype guesses.
            if(Regex.IsMatch(target,@"^(?:[\w.]+\s*;\s*|[\w.]+\s*e\s*,\s*c\s*\)\s*return\s+)e:GetHandler\(\):GetLinkedGroup\(\):IsContains\(c\)\s*$"))
            {
                if(source==null||affected.Location!=CardLocation.MonsterZone||
                    affected.Sequence<0||affected.Sequence>6)return false;
                int bit=affected.Sequence+(source.Controller==affected.Controller?0:16);
                return (source.GetLinkedZones()&(1<<bit))!=0;
            }
            var simple=Regex.Match(target,@"^aux\.TargetBoolFunction\(\s*Card\.(IsSetCard|IsCode|IsAttribute|IsRace|IsType)\s*,\s*([\w]+)\s*\)$");
            if(simple.Success)return MatchRuleLiteral(affected,simple.Groups[1].Value,simple.Groups[2].Value);
            // A set-code callback may accept more than one archetype.
            var multiSet=Regex.Match(target,@"^[\w.]+\s*e\s*,\s*c\s*\)\s*return\s+c:IsSetCard\(\s*([\w]+)\s*,\s*([\w]+)\s*\)\s*$");
            if(multiSet.Success)return MatchRuleLiteral(affected,"IsSetCard",multiSet.Groups[1].Value)||
                MatchRuleLiteral(affected,"IsSetCard",multiSet.Groups[2].Value);
            // A common aura excludes its own handler (e.g. Haine).
            var callback=Regex.Match(target,@"^[\w.]+\s*e\s*,\s*c\s*\)\s*return\s+(c\s*~=\s*e:GetHandler\(\)\s+and\s+)?c:(IsSetCard|IsCode|IsAttribute|IsRace|IsType)\(\s*([\w]+)\s*\)\s*$");
            return callback.Success&&(!callback.Groups[1].Success||affected!=source)&&
                MatchRuleLiteral(affected,callback.Groups[2].Value,callback.Groups[3].Value);
        }
        private bool PublicStandingProtection(ClientCard affected,string code)
        {
            if(affected==null||!affected.IsFaceup())return false;
            var sources=Bot.GetMonsters().Concat(Bot.GetSpells()).Concat(Enemy.GetMonsters()).Concat(Enemy.GetSpells());
            foreach(var source in sources.Where(c=>c.IsFaceup()&&!c.IsDisabled()&&c.Id>0))
            {
                var profile=Profile(source.Id);
                foreach(var e in profile.Effects.Where(e=>e.Code.Trim()==code&&LuaRange(e,source)))
                {
                    var value=e.Value.Trim();
                    bool opposingImmunity=code=="EFFECT_IMMUNE_EFFECT"&&
                        Regex.IsMatch(value,@"^[\w.]+\s*e\s*,\s*re\s*\)\s*return\s+re:GetOwnerPlayer\(\)\s*~=\s*e:GetHandlerPlayer\(\)\s*$");
                    if(value!="1"&&value!="aux.tgoval"&&value!="aux.indoval"&&!opposingImmunity)continue;
                    if((value=="aux.tgoval"||value=="aux.indoval"||opposingImmunity)&&source.Controller==0)continue;
                    if(LuaCondition(e,source)==0)continue;
                    string type=e.Type.Trim();
                    if(type=="EFFECT_TYPE_EQUIP"&&source.EquipTarget==affected)return true;
                    if((type=="EFFECT_TYPE_SINGLE"||type=="EFFECT_TYPE_SINGLE+EFFECT_TYPE_CONTINUOUS")&&source==affected)return true;
                    if(type!="EFFECT_TYPE_FIELD")continue;
                    var range=e.TargetRange.Replace(" ","").Split(',');
                    if(range.Length!=2)continue;
                    string zone=range[source.Controller==affected.Controller?0:1];
                    if(zone!="LOCATION_ONFIELD"&&!(affected.Location==CardLocation.MonsterZone&&zone=="LOCATION_MZONE")&&
                        !(affected.Location==CardLocation.SpellZone&&zone=="LOCATION_SZONE"))continue;
                    if(MatchStandingTarget(affected,source,e.Target))return true;
                }
            }
            return false;
        }
        private bool EffectDestructionProtected(ClientCard c)
        {
            if(HasResolvedGrant(c,GrantedRule.Destroy))return true;
            if(c==null||!c.IsFaceup())return false;
            if(PublicStandingProtection(c,"EFFECT_INDESTRUCTABLE_EFFECT"))return true;
            if(c.IsDisabled())return false;
            // Exact unconditional SINGLE registrations in the verified KB.
            // Do not confuse a conditional cost/replacement with immunity.
            var p=Profile(c.Id);
            return c.IsCode(55410871,20654247,37818794,94977269,98630720)||
                p.VersionVerified&&p.Effects.Any(e=>e.Code=="EFFECT_INDESTRUCTABLE_EFFECT"&&
                    e.Type=="EFFECT_TYPE_SINGLE"&&LuaRange(e,c)&&LuaCondition(e,c)==1&&e.Value.Trim()=="1");
        }

        // Conditional protection against non-targeting destruction is not
        // blanket immunity (King's Sarcophagus). Only the verified source
        // predicate is used, and only for destruction without a card target.
        private bool PublicNonTargetDestructionProtection(ClientCard affected)
        {
            if(affected==null||!affected.IsFaceup()||affected.Location!=CardLocation.MonsterZone)return false;
            var field=affected.Controller==0?Bot:Enemy;
            foreach(var source in field.GetSpells().Where(c=>c.IsFaceup()&&!c.IsDisabled()))
            {
                var profile=Profile(source.Id);
                if(!profile.ScriptMatched)continue;
                if(profile.Effects.Any(e=>e.Code=="EFFECT_INDESTRUCTABLE_EFFECT"&&
                    e.Type=="EFFECT_TYPE_FIELD"&&LuaRange(e,source)&&
                    e.TargetRange.Replace(" ","")=="LOCATION_MZONE,0"&&
                    e.Impact.Contains("non_target_destruction_protection")&&
                    e.Target=="c16528181.intg e,c) return c:IsFaceup() and c:IsSetCard(0x19d)"&&
                    e.Value=="c16528181.efilter conditional on card target property and CHAININFO_TARGET_CARDS"&&
                    affected.HasSetcode(0x19d)))return true;
            }
            return false;
        }

        private bool CompatibleRemoval(ClientCard c, RemovalMethod method, bool monsterSource, bool targets)
        {
            if (c == null || c.Controller != 1 || EffectImmune(c, monsterSource)) return false;
            if (c.Location != CardLocation.MonsterZone && c.Location != CardLocation.SpellZone) return false;
            if (method == RemovalMethod.Destroy && (EffectDestructionProtected(c) ||
                !targets&&PublicNonTargetDestructionProtection(c))) return false;
            if (targets && c.IsFaceup() && (HasResolvedGrant(c,GrantedRule.Target) || PublicStandingProtection(c,"EFFECT_CANNOT_BE_EFFECT_TARGET") || c.IsShouldNotBeTarget() ||
                (monsterSource ? c.IsShouldNotBeMonsterTarget() : c.IsShouldNotBeSpellTrapTarget()))) return false;
            return true;
        }

        private bool ZeroDestroyTarget(ClientCard c)
        {
            return CompatibleRemoval(c, RemovalMethod.Destroy, true, false) && !AlreadyCovered(c);
        }

        private ClientCard SplitRemoval(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c.Controller == 1 && ZeroDestroyTarget(c))
                .Where(c => !(c.IsFaceup() && c.HasType(CardType.Fusion) && Enemy.Graveyard.Any(PublicDestructionReplacement)))
                .Where(c => c == plannedSplitTarget || PublicLeaveEvents(c) == Departure.None)
                .OrderByDescending(c => c == plannedSplitTarget)
                .ThenByDescending(MustAddressThreat)
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone)
                .ThenByDescending(c => c.IsFaceup() ? Power(c) : 0)
                .FirstOrDefault();
        }

        private bool UsefulRemoval(ClientCard c, bool bounce)
        {
            if (!CompatibleRemoval(c, bounce ? RemovalMethod.Bounce : RemovalMethod.Destroy, false, !bounce) ||
                AlreadyCovered(c)) return false;
            if (c.Location == CardLocation.MonsterZone)
                return c.IsFaceup() || Own && bounce;
            if (c.Location != CardLocation.SpellZone) return false;
            if (c.IsFacedown()) return Main1 && (bounce || KnownCounterTrap(c));
            if (!PersistentSpellTrap(c)) return false;
            // Returning a Field Spell on its controller's turn lets them replay it.
            if (bounce && !Own && c.HasType(CardType.Field)) return false;
            return true;
        }

        private List<ClientCard> RemovalTargets(bool bounce)
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(c => UsefulRemoval(c, bounce)).ToList();
        }

        // A legal quick-play window is not a reason to spend an interruption.
        // For the current chain, destruction only stops an effect that needs
        // the source to remain face-up. Ordinary monster/GY effects continue.
        private ClientCard FallenReactionTarget(ClientCard spell)
        {
            if(spell==null||fallenSpent||GraveRedirect(true)||
                !Bot.HasInExtra(CardId.Albion)&&!Bot.HasInExtra(CardId.Ecclesia))return null;
            var targets=RemovalTargets(false).Where(c=>c.IsFaceup()).ToList();
            if(targets.Count==0)return null;
            var active=EnemyChain;
            bool threatened=Threatened(spell);
            var attack=Enemy.BattlingMonster;
            if(targets.Contains(attack)&&FallenAttackNeedsAnswer(attack))
                return attack;
            if(active!=null&&targets.Contains(active)&&active.Location==CardLocation.SpellZone&&
                PersistentSpellTrap(active)&&PendingEnemyFieldEffect(active)&&MeaningfulHostileEffect(active))
                return active;
            // When the set interaction is actually about to be lost, use
            // a compatible live threat rather than allow it to disappear.
            if (threatened)
            {
                bool losingFallen = PendingBackrowLoss(spell);
                return targets.Where(c => (losingFallen || MustAddressThreat(c)) && (PublicLeaveEvents(c) &
                        (Departure.Leave | Departure.Grave | Departure.Destroy)) == Departure.None &&
                        !(c.HasType(CardType.Fusion) && Enemy.Graveyard.Any(PublicDestructionReplacement)))
                    .OrderByDescending(MustAddressThreat).ThenByDescending(ReactionThreat)
                    .ThenByDescending(Power).FirstOrDefault();
            }
            return null;
        }
        // A direct attack is not automatically an urgent resource exchange.
        // Preserve removal against normal bodies unless survival or a real
        // endangered engine requires the current response.
        // Only certify the quiet EP revival when destruction is not even
        // a legal alternative: the native offered activation then confirms
        // the revival window. Do not infer a legal summon through a floodgate.
        private ClientCard FallenReviveRecoveryTarget(ClientCard spell)
        {
            if(spell==null||fallenSpent||Own||Duel.Phase!=DuelPhase.End||!Quiet||
                typhonSummonLocked||Bot.GetMonsterCount()!=0||StarterInHand()||
                !Bot.Graveyard.Any(c=>c.IsCode(CardId.Ecclesia))||
                Bot.GetSpells().Concat(Enemy.GetSpells()).Concat(Enemy.GetMonsters()).Any(c=>c.IsFaceup())||
                !Ready(CardId.Kagari)&&!Ready(CardId.Zero)&&!Ready(CardId.Shizuku))return null;
            return Bot.Graveyard.Where(c=>c.IsCode(CardId.Raye,CardId.Roze))
                .OrderByDescending(c=>c.IsCode(CardId.Raye)).FirstOrDefault();
        }
        private bool FallenAttackNeedsAnswer(ClientCard attack)
        {
            if(!DangerousAttacker(attack))return false;
            if(CurrentAttackLethal(attack))return true;
            if(SurvivalRisk())return true;
            var defender=Bot.BattlingMonster;
            if(defender!=null&&IsAce(defender)&&!EffectDestructionProtected(defender)&&
                attack.GetAttackPower()>=Power(defender))
                return !defender.IsCode(CardId.Raye)||rayeTagSpent;
            return Game8MaterialThreat(attack)||ActiveRuleThreat(attack);
        }
        private int FallenReactionExtra()
        {
            bool albion=Bot.HasInExtra(CardId.Albion),ecclesia=Bot.HasInExtra(CardId.Ecclesia);
            // A remaining searchable Fallen is concrete EP access. If all
            // copies are already drawn, Albion does NOT manufacture a copy.
            // Keep the standard Albion-first sequence unless Ecclesia opens
            // an actual revival of our pilot with another retained Fallen.
            if(!albion)return ecclesia?CardId.Ecclesia:0;
            if(ecclesia&&Bot.GetCardCountInDeck(CardId.Fallen)==0&&
                Bot.Hand.Count(c=>c.IsCode(CardId.Fallen))+
                Bot.GetSpells().Count(c=>c.IsCode(CardId.Fallen))>=2&&
                Bot.Graveyard.Any(c=>c.IsCode(CardId.Raye,CardId.Roze))&&
                !Bot.Graveyard.Any(c=>c.IsCode(CardId.Ecclesia))&&!GraveRedirect(true))
                return CardId.Ecclesia;
            return CardId.Albion;
        }
        private bool PlanFallenReaction(ClientCard target)
        {
            if(target==null)return false;
            plannedFallenTarget=target;
            plannedFallenExtra=FallenReactionExtra();
            if(plannedFallenExtra==0)return false;
            plannedOption=StringId(CardId.Fallen,1);plannedRevive=0;plannedFallenReviveTarget=null;
            Audit("Fallen reaction witness target="+AuditCard(target)+" extra="+plannedFallenExtra+
                " reason="+(target==Enemy.BattlingMonster?"attack":target==EnemyChain?"persistent-chain":"interaction threatened"));
            return true;
        }
        private bool Fallen()
        {
            if(fallenSpent||DefaultCheckWhetherCardIsNegated(Card))return false;
            // Idle development is exclusively dispatched by MainRoutes.
            if(Own&&Quiet)return false;
            if(!Quiet&&EnemyChain==null)return false;
            var target=FallenReactionTarget(Card);
            if(target==null)
            {
                Audit("Fallen hold: no demonstrated current-chain or attack outcome; retain interaction");
                return false;
            }
            return PlanFallenReaction(target);
        }
        private bool Ecclesia()
        {
            if(!Main||!Quiet||Card.Location!=CardLocation.Grave||ecclesiaUsed||
                DefaultCheckWhetherCardIsNegated(Card))return false;
            // Native offer confirms the companion Fusion is legal even if it
            // is banished (not represented by the main GY projection).
            plannedEcclesiaTarget=Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(c=>
                CompatibleRemoval(c,RemovalMethod.Bounce,true,true)&&MustAddressThreat(c))
                .OrderByDescending(LiveDisruptor).ThenByDescending(Power).FirstOrDefault();
            return plannedEcclesiaTarget!=null;
        }
        private bool Albion() { return Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End &&
            !DefaultCheckWhetherCardIsNegated(Card) && Bot.GetCardCountInDeck(CardId.Fallen)>0 &&
            (DefaultCheckWhetherBotCanSearch()||Bot.SpellZone.Take(5).Any(c=>c==null)); }
        private bool Amatsu()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Desc(CardId.Amatsu, 0))
                return EnemyChain != null && !AlreadyCovered(EnemyChain) &&
                    (EngineHub(EnemyChain) || SpellNegator(EnemyChain) || Bot.GetMonsters().Any(Threatened) ||
                     Bot.HasInGraveyard(CardId.Raye) && !rayeReviveSpent);
            if (amatsuBattleSpent || !LiveBattlePair())
                return false;
            // On defense there is no preselected attack. Require the actual
            // incoming attack before considering the existing trade policy.
            bool bound = Battle && battleEffectAttacker == Card && battleEffectAction == "amatsu-attack" &&
                battleEffectTarget == Enemy.BattlingMonster && Enemy.GetMonsters().Contains(battleEffectTarget) &&
                battleEffectSacrifice != null && Bot.GetMonsters().Contains(battleEffectSacrifice) &&
                battleEffectSacrifice.IsFaceup() && IsAce(battleEffectSacrifice) &&
                !battleEffectSacrifice.IsShouldNotBeTarget() && !battleEffectSacrifice.IsShouldNotBeMonsterTarget() &&
                CompatibleRemoval(battleEffectTarget, RemovalMethod.Destroy, true, true);
            bool defending = !Own && Bot.UnderAttack;
            if (!Desc(CardId.Amatsu, 1) && !(GenericTrigger && Quiet && (bound || defending)))
                return false;
            if (bound)
            {
                plannedAmatsuOwn = battleEffectSacrifice;
                plannedAmatsuEnemy = battleEffectTarget;
                amatsuOwnChosen = amatsuEnemyChosen = false;
                amatsuBattleSpent = true;
                return true;
            }
            plannedAmatsuOwn=Bot.GetMonsters().Where(c=>c.IsFaceup()&&IsAce(c)&&
                !c.IsShouldNotBeTarget()&&!c.IsShouldNotBeMonsterTarget())
                .OrderByDescending(EffectDestructionProtected)
                .ThenBy(c=>c.IsCode(CardId.Zero)?3:c.IsCode(CardId.Raye,CardId.Roze)?2:c==Card?1:0)
                .ThenBy(Power).FirstOrDefault();
            plannedAmatsuEnemy=Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Where(c=>CompatibleRemoval(c,RemovalMethod.Destroy,true,true)&&!AlreadyCovered(c))
                .Where(c=>MustAddressThreat(c)||c==Enemy.BattlingMonster&&Power(c)>=Power(Card))
                .OrderByDescending(c=>c==Enemy.BattlingMonster&&DangerousAttacker(c))
                .ThenByDescending(MustAddressThreat).ThenByDescending(Power).FirstOrDefault();
            amatsuOwnChosen=amatsuEnemyChosen=false;
            if(plannedAmatsuOwn==null||plannedAmatsuEnemy==null)return false;
            // Do not trade the attacking body for an unrelated card when combat already wins.
            bool accept=EffectDestructionProtected(plannedAmatsuOwn)||plannedAmatsuOwn!=Card||
                Power(Enemy.BattlingMonster)>=Power(Card)||!Own&&SurvivalRisk();
            if(accept)amatsuBattleSpent=true;return accept;
        }
        private bool Zeke()
        {
            if(Desc(CardId.Zeke,1))return false; // ignition is selected by planner, not summon-trigger handler
            if (DefaultCheckWhetherCardIsNegated(Card) || !(Desc(CardId.Zeke, 0) ||
                GenericTrigger && zekeSummonTrigger && Card.Location == CardLocation.MonsterZone &&
                Bot.GetMonsters().Contains(Card)))
                return false;
            zekeSummonTrigger=false;
            if(plannedZekeTrigger)
            {
                plannedZekeTrigger=false;
                return plannedZekeTarget!=null&&Enemy.GetMonsters().Contains(plannedZekeTarget)&&
                    plannedZekeTarget.IsFaceup()&&CompatibleRemoval(plannedZekeTarget,RemovalMethod.Banish,true,true)&&!AlreadyCovered(plannedZekeTarget);
            }
            if(plannedZekeTarget!=null && Enemy.GetMonsters().Contains(plannedZekeTarget) &&
                plannedZekeTarget.IsFaceup() && CompatibleRemoval(plannedZekeTarget,RemovalMethod.Banish,true,true) &&
                !AlreadyCovered(plannedZekeTarget))return true;
            plannedZekeTarget=Enemy.GetMonsters().Where(c=>c.IsFaceup() && CompatibleRemoval(c,RemovalMethod.Banish,true,true) && !AlreadyCovered(c))
                .OrderByDescending(MustAddressThreat).ThenByDescending(Power).FirstOrDefault();
            return plannedZekeTarget!=null;
        }
        private IEnumerable<ClientCard> CamelliaVictims(IEnumerable<ClientCard> cards)
        {
            // Sending bypasses destruction protection. The opponent receives
            // a 1500 ATK Link until the End Phase and may spend it before then.
            return cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone &&
                    CompatibleRemoval(c, RemovalMethod.Send, true, true) && !AlreadyCovered(c))
                .OrderByDescending(c => c == plannedCamelliaTarget)
                .ThenByDescending(c => c.IsFaceup() && MustAddressThreat(c))
                .ThenByDescending(c => c.IsFaceup() ? Power(c) : 0);
        }

        private bool Camellia()
        {
            if(DefaultCheckWhetherCardIsNegated(Card))return false;
            if (Card.Location == CardLocation.Grave)
            {
                plannedCamelliaTarget = null;
                if (!(Desc(CardId.Camellia, 1) || GenericTrigger) || !Bot.Graveyard.Contains(Card) ||
                    Enemy.GetMonstersInMainZone().Count >= 5 || typhonSummonLocked ||
                    Own && Main1 && Duel.Turn > 1 && EarlyBattleLethal())
                    return false;
                plannedCamelliaTarget = CamelliaVictims(Enemy.GetMonsters()).FirstOrDefault(c =>
                    c.IsFaceup() && (MustAddressThreat(c) || Power(c) > 1500) &&
                    (PublicLeaveEvents(c) & (Departure.Leave | Departure.Grave)) == Departure.None);
                Audit("Camellia grave send=" + AuditCard(plannedCamelliaTarget));
                return plannedCamelliaTarget != null;
            }
            if (Card.Location != CardLocation.MonsterZone || Desc(CardId.Camellia, 1))
                return false;
            // Mill is optional; the primary value is the cleared main zone.
            if(!Main||!Quiet||camelliaMillUsed||Spells>=4)return false;
            bool recover=Ready(CardId.Kagari)&&Bot.HasInDeck(CardId.Engage)&&!Bot.HasInGraveyard(CardId.Engage);
            bool threshold=Spells==2&&(Has(CardId.Engage)||HasLiveQuick(CardId.WidowAnchor))||
                Spells==3&&Ready(CardId.Azalea)&&Enemy.GetFieldCount()>1;
            return recover||threshold;
        }
        private bool Azalea()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            // At battle start the opposing monster is not targeted. Never
            // fall through to the on-summon targeting effect on a declined trade.
            if (Desc(CardId.Azalea, 1) || GenericTrigger && Bot.BattlingMonster == Card)
            {
                if (!LiveBattlePair())
                    return false;
                bool bound = Battle && battleEffectAttacker == Card && battleEffectAction == "azalea-attack";
                if (bound && battleEffectTarget != Enemy.BattlingMonster)
                    return false;
                if (!CanUseAzaleaBattle(Card, Enemy.BattlingMonster, bound))
                    return false;
                azaleaBattleSpent = true;
                return true;
            }
            if (!Desc(CardId.Azalea, 0) && !(GenericTrigger && Card.Location == CardLocation.MonsterZone &&
                (plannedAzaleaTrigger || Duel.LastSummonedCards.Contains(Card))))
                return false;
            if (plannedAzaleaTrigger)
            {
                plannedAzaleaTrigger = false;
                return plannedAzaleaTarget != null && !AlreadyCovered(plannedAzaleaTarget) &&
                    CompatibleRemoval(plannedAzaleaTarget, RemovalMethod.Destroy, true, true);
            }
            plannedAzaleaTarget=Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Where(c=>!AlreadyCovered(c) && CompatibleRemoval(c,RemovalMethod.Destroy,true,true))
                .OrderByDescending(MustAddressThreat).FirstOrDefault();
            return plannedAzaleaTarget!=null;
        }
        private bool Typhon()
        {
            return !DefaultCheckWhetherCardIsNegated(Card) &&
                Enemy.GetMonsters().Any(c => CompatibleRemoval(c, RemovalMethod.Bounce, true, false));
        }

        private bool RescueBackrow(ClientCard c)
        {
            if (c == null || c.Controller != 0 || c.Location != CardLocation.SpellZone ||
                !c.IsFacedown() || c.IsCode(CardId.Lemnisgate)) return false;
            return PendingBackrowLoss(c);
        }



        private bool WorthLemnisgateBounce(ClientCard c)
        {
            if (RescueBackrow(c)) return true;
            return UsefulRemoval(c, true) &&
                (MustAddressThreat(c) || Main1 && lemnisgateLethalClear && c.IsFacedown());
        }

        private bool Lemnisgate()
        {
            bool owner=EnterSearch();
            try{return LemnisgateCore();}finally{LeaveSearch(owner);}
        }
        private bool LemnisgateCore()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave)
            {
                if(lemnisgateGraveUsed||Game8HoldLemnisgateForRevive())return false;
                var planned=PlanNativeOwnTrigger(CardId.Lemnisgate,0);
                if(planned.HasValue)return planned.Value;
                if (Own || !Ready(CardId.Zeke) || Bot.GetMonsterCount() < 2 ||
                    !Bot.GetMonsters().Any(c => IsAce(c) && !c.IsCode(CardId.Zero)) ||
                    !Enemy.GetMonsters().Any(c => c.IsFaceup() && MustAddressThreat(c) &&
                        !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())) return false;
                lemnisgateGraveLink = CardId.Zeke;
                return true;
            }
            // Main2 bounce of a replayable card is normally a resource loss.
            // Keep Lemnisgate set for an actual opposing play. Its GY effect
            // is handled separately above.
            var rescue = Bot.GetSpells().Where(RescueBackrow).ToList();
            if (rescue.Count > 0)
            {
                int available = Math.Min(Bot.Graveyard.Count(IsAce), Bot.Graveyard.Count(SkySpell));
                if (available >= 2)
                {
                    recyclePairs = rescue.Count >= 2 && available >= 3 ? 3 : 2;
                    recycleClicks = 0;
                    Logger.DebugWriteLine("[SkyStriker2026:react] Lemnisgate rescue threatened backrow");
                    return true;
                }
            }
            if (Own && (!Main1 || ImmediateRoute())) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints && Quiet) return false;
            // Do not spend the bounce merely because the opponent has a body.
            // Let them commit a play, unless a floodgate or attack needs an answer now.
            if (!Own && Quiet && !Bot.UnderAttack && !SurvivalRisk() &&
                !RemovalTargets(true).Any(ActiveRuleThreat))
                return false;
            if (!Quiet && EnemyChain == null) return false;
            if (Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Kagari, CardId.Zero)))
                return false;
            bool lethalClear = false;
            var targets = RemovalTargets(true).Where(c => MustAddressThreat(c)).ToList();
            // A pre-battle set card is worth bouncing only when the resulting
            // known direct route can finish; do not recycle just to clear space.
            if (Own && Main1 && targets.Count == 0)
            {
                var potential = FinishAfterRecycle(2);
                if (potential != null && potential.Damage >= Enemy.LifePoints)
                {
                    targets = RemovalTargets(true).Where(c => c.IsFacedown()).ToList();
                    lethalClear = targets.Count > 0;
                }
            }
            int usefulTargets = targets.Count;
            // Do not activate merely to recycle when the only removal target is transient
            // or already covered by an earlier chain link.
            if (usefulTargets == 0)
            {
                if (EnemyChain != null) Logger.DebugWriteLine("[SkyStriker2026:hold] Lemnisgate has no useful enemy bounce target");
                return false;
            }
            int monsters = Bot.Graveyard.Count(IsAce);
            int spells = Bot.Graveyard.Count(SkySpell);
            int pairs = Math.Min(monsters, spells);
            if (pairs < 2 || Own && !Quiet) return false;
            // 4 cards -> one bounce, 6 cards -> two. In Main1 compare the
            // resulting lethal with the same resources that the selector will return.
            recyclePairs = Math.Min(pairs, usefulTargets >= 2 && pairs >= 3 ? 3 : 2);
            if (Main1 && recyclePairs == 3 && Enemy.GetMonsterCount() <= 1)
            {
                var two = FinishAfterRecycle(2);
                var three = FinishAfterRecycle(3);
                if (two != null && (two.Damage >= Enemy.LifePoints ||
                    three != null && two.Damage > three.Damage))
                {
                    recyclePairs = 2;
                    Trace("Lemnisgate conserve third pair; projected damage=" + two.Damage);
                }
                else if (Has(CardId.Engage) && Spells - 2 + 1 >= 3 && Spells - 3 + 1 < 3)
                    recyclePairs = 2;
            }
            recycleClicks = 0;
            lemnisgateLethalClear = lethalClear;
            return true;
        }

        private bool IsDrawResource(ClientCard c)
        {return c!=null&&c.IsCode(CardId.Vision,CardId.Upstart,CardId.PotOfDesires,CardId.Talent);}
        private bool IsSpentActivation(ClientCard c)
        {
            return c!=null&&c.Location==CardLocation.SpellZone&&c.IsSpell()&&!PersistentSpellTrap(c)&&
                Duel.CurrentChainInfo.Any(x=>x.ActivatePlayer==0&&x.RelatedCard==c);
        }
        private bool CanSpendCard(ClientCard c)
        {
            if(c==null||IsAceLink(c))return false;
            if(IsSpentActivation(c))return true;
            if(c.IsCode(CardId.PotOfDesires)&&!desiresUsed&&Bot.Deck.Count>=12&&DefaultCheckWhetherBotCanDraw())return false;
            if(IsDrawResource(c))return true;
            if(Bot.Hand.Count(x=>x.Id==c.Id)>1)return true;
            if(c.IsCode(CardId.Raye,CardId.Roze,CardId.Engage,CardId.Linkage,CardId.Rota,CardId.HornetDrones))return false;
            if(c.IsCode(CardId.WidowAnchor,CardId.Droplet,CardId.Crown,CardId.Crossout,CardId.Fallen,CardId.Lemnisgate))
                return !Has(CardId.Engage)&&!Has(CardId.Rota)&&!Has(CardId.Raye)&&!Has(CardId.Roze)&&!Has(CardId.HornetDrones);
            return true;
        }
        private bool CanSpendForDraw(ClientCard c)
        {
            if(!CanSpendCard(c))return false;
            if(c.IsCode(CardId.WidowAnchor,CardId.Droplet,CardId.Crown,CardId.Crossout,CardId.Fallen,CardId.Lemnisgate))
                return Bot.Hand.Count(x=>x.Id==c.Id)>1;
            return !c.IsCode(CardId.Raye,CardId.Roze,CardId.Rota,CardId.Engage,CardId.Linkage,CardId.HornetDrones);
        }

        private List<int> SearchOrder(bool zero, bool kagari, bool shizuku)
        {
            List<int> ids = new List<int>();
            if (Battle && (zero || kagari) && RecoveryForLethal(zero ? CardId.Zero : CardId.Kagari))
            {
                // If the current Linkage already supports the remaining lethal route,
                // preserve Engage follow-up; otherwise recover Linkage for another attack.
                ids.Add(CardId.Linkage);
                ids.Add(CardId.Engage);
            }
            if (!zero && !kagari && !shizuku && Main1 && Duel.Turn > 1 &&
                Open && Ace != null && Bot.HasInDeck(CardId.Linkage))
            {
                var n = CombatFinishSnapshot();
                if (n != null)
                {
                    var before = FinishChoose(n, FullBattleDepth);
                    var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                    if (before.Damage < n.LP && FinishChoose(after, FullBattleDepth).Damage > before.Damage)
                        ids.Add(CardId.Linkage);
                }
            }
            if (zero && Main1 && Duel.Turn > 1 && RecoveryForLethal(CardId.Zero)) ids.Add(CardId.Linkage);
            if (Enemy.GetMonsters().Any(c => CanAnchor(c) && (LiveDisruptor(c) || SurvivalRisk())) &&
                !Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) &&
                (Main1 || shizuku && SurvivalRisk()))
                ids.Add(CardId.WidowAnchor);
            if (Enemy.GetMonsters().Count(c => c.IsFaceup() && MustAddressThreat(c)) >= 2 &&
                Bot.Graveyard.Count(IsAce) >= 2 && Bot.Graveyard.Count(SkySpell) >= 2 &&
                !Bot.HasInHandOrInSpellZone(CardId.Lemnisgate)) ids.Add(CardId.Lemnisgate);
            if (shizuku && Ready(CardId.Zero) && !LiveLinkage && SpellNegateCount() == 0) ids.Add(CardId.Linkage);
            if (!Has(CardId.Raye) && !Bot.HasInMonstersZone(CardId.Raye) &&
                Bot.GetMonsterCount() == 0 && !kagari && !zero && !shizuku) ids.Add(CardId.Raye);
            if (zero || kagari) ids.Add(CardId.Engage);
            if (kagari && Main && !LiveLinkage && !Has(CardId.Engage) &&
                !Has(CardId.Raye) && !Has(CardId.Roze) && !Has(CardId.Rota) &&
                Ready(CardId.Zero) && Bot.HasInGraveyard(CardId.HornetDrones))
                ids.Add(CardId.HornetDrones);
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsters().Any(c => c.IsFacedown()) &&
                !Bot.HasInHandOrInSpellZone(CardId.Lemnisgate) &&
                Bot.Graveyard.Count(IsAce) >= 2 && Bot.Graveyard.Count(SkySpell) >= 2)
                ids.Add(CardId.Lemnisgate);
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsters().Any(Threat) &&
                !Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) && !ImmediateRoute())
                ids.Add(CardId.WidowAnchor);
            if ((Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || shizuku) &&
                !Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) &&
                (SurvivalRisk() || Enemy.GetMonsters().Any(LiveDisruptor))) ids.Add(CardId.WidowAnchor);
            if (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                if (!Bot.HasInHandOrInSpellZone(CardId.Lemnisgate)) ids.Add(CardId.Lemnisgate);
            if (!LiveLinkage) ids.Add(CardId.Linkage);
            if (!Has(CardId.Raye) && !Bot.HasInMonstersZone(CardId.Raye) && !zero && !kagari && !shizuku)
                ids.Add(CardId.Raye);
            ids.AddRange(new[] { CardId.Engage, CardId.WidowAnchor, CardId.Lemnisgate, CardId.Linkage, CardId.HornetDrones, CardId.Raye, CardId.Roze });
            return ids.Distinct().ToList();
        }

        private IList<ClientCard> Pick(IList<ClientCard> cards, IEnumerable<ClientCard> ordered, int min, int max, int desired = 1)
        {
            List<ClientCard> chosen = ordered.Where(c => c != null && cards.Contains(c)).Distinct().Take(Math.Min(max, Math.Max(min, desired))).ToList();
            return chosen.Count >= min ? chosen : null;
        }
        private IList<ClientCard> ById(IList<ClientCard> cards, IEnumerable<int> ids, int min, int max)
        {
            List<int> order = ids.Distinct().ToList();
            return Pick(cards, cards.OrderBy(c => order.Contains(c.Id) ? order.IndexOf(c.Id) : int.MaxValue), min, max);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            StartDecision(DecisionKey());
            var result=SelectCardCore(cards,min,max,hint,cancelable);
            RecordSelection(cards,result,hint,min,max);
            return result;
        }
        private IList<ClientCard> SelectCardCore(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if(hint==HintMsg.LinkMaterial&&plannedLinkMaterials.Count>0){var selected=SelectPlannedLinkMaterials(cards,min,max);if(selected!=null)return selected;}
            ChainInfo x = Duel.GetCurrentSolvingChainInfo() ?? Duel.CurrentChainInfo.LastOrDefault();
            if(x!=null && x.ActivatePlayer==0 && x.IsActivateCode(CardId.Vision) && plannedVisionDiscard!=0 &&
                cards.All(c=>c.Controller==0&&c.Location==CardLocation.Hand) && cards.Any(c=>c.Id==plannedVisionDiscard))
                return ById(cards,new[]{plannedVisionDiscard},min,max);
            if (hint == HintMsg.Discard && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                return Pick(cards, cards.OrderByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max, min);
            if (x!=null && x.ActivatePlayer==1 && cards.Count>0 && cards.All(c=>c.Controller==0 &&
                (c.Location==CardLocation.Extra || c.Location==CardLocation.Hand)) &&
                (hint==HintMsg.ToGrave || hint==HintMsg.Remove || hint==HintMsg.Discard) &&
                cards.Any(c=>c.Location==CardLocation.Extra))
                return SelectForcedLoss(cards,min,max,hint);
            // c24299458 selects the payment during activation. The latest
            // chain link can still be the opponent's effect at this point.
            if (hint == HintMsg.ToGrave && plannedDropletCosts != null && cards.Count > 0 &&
                cards.All(c => c.Controller == 0 && (c.Location == CardLocation.Hand ||
                    c.Location == CardLocation.SpellZone || c.Location == CardLocation.MonsterZone)))
            {
                var costs = plannedDropletCosts;
                plannedDropletCosts = null;
                if (costs.Count >= min && costs.Count <= max && costs.All(cards.Contains))
                {
                    dropletCount = costs.Count;
                    return Pick(cards, costs, min, max, costs.Count);
                }
                Audit("PLAN_MISMATCH Droplet costs");
                InvalidateRoute();
                ClearActivePlan();
                plannedDropletTargets = null;
            }
            // Hosts can ask for activation targets before sending MSG_CHAINING.
            if (plannedCamelliaTarget != null && hint == HintMsg.ToGrave && cards.Count > 0 &&
                cards.All(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone))
            {
                var selected = Pick(cards, CamelliaVictims(cards), min, max);
                plannedCamelliaTarget = null;
                if (selected != null)
                    return selected;
                if (cancelable || min == 0)
                    return new List<ClientCard>();
                return Pick(cards, cards, min, max);
            }
            if (x == null || x.ActivatePlayer != 0) return base.OnSelectCard(cards, min, max, hint, cancelable);
            int id = x.ActivateId;
            if(id==CardId.Roze && plannedRozeNegate!=null&&cards.Contains(plannedRozeNegate))return Pick(cards,new[]{plannedRozeNegate},min,max);
            if(id==CardId.Camellia && hint==HintMsg.ToGrave && plannedMill!=0 && cards.Any(c=>c.Location==CardLocation.Deck&&c.Id==plannedMill))
                return ById(cards,new[]{plannedMill},min,max);
            if(id==CardId.Talent && plannedControlTarget!=null&&cards.Contains(plannedControlTarget))
                return Pick(cards,new[]{plannedControlTarget},min,max);
            if(id==CardId.Talent && hint==HintMsg.ToDeck && cards.Count>0&&cards.All(c=>c.Controller==1&&c.Location==CardLocation.Hand))
                return Pick(cards,cards.OrderByDescending(c=>c.IsCode(CardId.MaxxC,CardId.Fuwalos,CardId.AshBlossom,CardId.DrollLockBird,CardId.GhostBelle))
                    .ThenByDescending(EngineHub).ThenByDescending(PublicRecursion).ThenByDescending(Power),min,max);
            if(id==CardId.Fallen&&hint==HintMsg.SpSummon&&plannedFallenReviveTarget!=null)
            {
                if(cards.Contains(plannedFallenReviveTarget))return Pick(cards,new[]{plannedFallenReviveTarget},min,max);
                ClearActivePlan();InvalidateRoute();Audit("PLAN_MISMATCH Fallen revive target");plannedFallenReviveTarget=null;
            }
            if(id==CardId.Fallen && hint==HintMsg.SpSummon && plannedRevive!=0&&cards.Any(c=>c.Id==plannedRevive&&c.Controller==0))
                return Pick(cards,cards.Where(c=>c.Id==plannedRevive&&c.Controller==0),min,max);
            if(id==CardId.Zeke && hint==HintMsg.ToGrave && plannedZekeFuel!=null && cards.Contains(plannedZekeFuel))
                return Pick(cards,new[]{plannedZekeFuel},min,max);
            if (id == CardId.Linkage)
            {
                if (hint == HintMsg.ToGrave) return Pick(cards, cards.OrderBy(c=>CannotReachGrave(c)).ThenByDescending(c=>c==linkageFuel).ThenByDescending(CanSpendCard).ThenByDescending(IsSpentActivation), min, max);
                if (hint == HintMsg.SpSummon) return ById(cards, new[] { linkageTarget, CardId.Kagari, CardId.Zero, CardId.Hayate, CardId.Shizuku, CardId.Amatsu }, min, max);
            }
            if (id == CardId.Raye && hint == HintMsg.SpSummon)
                return ById(cards, new[] { tagTarget, CardId.Zero, CardId.Hayate, CardId.Kagari, CardId.Shizuku, CardId.Amatsu }, min, max);
            if(id==CardId.Zero && hint==HintMsg.Destroy && plannedSplitDecision)
            {
                var target=plannedSplitSelf!=0?cards.FirstOrDefault(c=>c.Controller==0&&c.Id==plannedSplitSelf):plannedSplitTarget;
                if(target!=null&&cards.Contains(target)&&(target.Controller==0||ZeroDestroyTarget(target)))return Pick(cards,new[]{target},min,max);
                var replacement = SplitRemoval(cards);
                if (replacement != null)
                    return Pick(cards, new[] { replacement }, min, max);
                InvalidateRoute();ClearActivePlan();Audit("PLAN_MISMATCH Zero destruction target no longer compatible; replanning required");
                if(cancelable||min==0)return new List<ClientCard>();
            }
            if (id == CardId.Zero && hint == HintMsg.Destroy && plannedClearRoze)
            {
                var roze = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Roze));
                if (roze != null) return Pick(cards, new[] { roze }, min, max);
            }
            if (id == CardId.Zero && hint == HintMsg.Destroy)
            {
                var valid = cards.Where(ZeroDestroyTarget).OrderByDescending(c=>c==plannedSplitTarget).ThenByDescending(c=>c.Location==CardLocation.SpellZone &&
                    PersistentSpellTrap(c) && PendingEnemyFieldEffect(c)).ThenByDescending(MustAddressThreat).ThenByDescending(Power).ToList();
                if (valid.Count >= min && valid.Count > 0) return Pick(cards, valid, min, max);
                if (cancelable || min == 0) return new List<ClientCard>();
                // Mandatory selection: avoid destroying our own resources if a
                // previously compatible enemy disappeared during resolution.
                return Pick(cards, cards.OrderByDescending(c => c.Controller == 1).ThenByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max);
            }
            if (id == CardId.Zero && cards.All(c => c.IsCode(CardId.Raye, CardId.Roze) &&
                (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)))
            {
                List<ClientCard> pair = new List<ClientCard>();
                var rSource=plannedSplitSources<0||(plannedSplitSources&1)!=0?CardLocation.Grave:CardLocation.Deck;
                var zSource=plannedSplitSources<0||(plannedSplitSources&2)!=0?CardLocation.Grave:CardLocation.Deck;
                ClientCard r = cards.FirstOrDefault(c => c.IsCode(CardId.Raye) && c.Location == rSource);
                ClientCard z = cards.FirstOrDefault(c => c.IsCode(CardId.Roze) && c.Location == zSource);
                if(plannedSplitSources>=0&&((r==null&&cards.Any(c=>c.IsCode(CardId.Raye)))||
                    (z==null&&cards.Any(c=>c.IsCode(CardId.Roze)))))
                {Audit("PLAN_MISMATCH Zero split source");InvalidateRoute();ClearActivePlan();}
                r=r??cards.FirstOrDefault(c=>c.IsCode(CardId.Raye));z=z??cards.FirstOrDefault(c=>c.IsCode(CardId.Roze));
                if (r != null) pair.Add(r);
                if (z != null) pair.Add(z);
                return Pick(cards, pair, min, max, Math.Min(max, 2));
            }
            if (hint==HintMsg.AddToHand && pendingSearchRoute!=null && id==pendingSearchSource)
            {
                var intent=pendingSearchRoute;pendingSearchRoute=null;
                var chosen=cards.FirstOrDefault(c=>c.Id==intent.Search &&
                    (intent.FromGrave?c.Location==CardLocation.Grave:c.Location==CardLocation.Deck));
                if(chosen!=null){Audit("planner selection applied card="+chosen.Id);return Pick(cards,new[]{chosen},min,max);}
                ClearActivePlan();Audit("planner selection unavailable; replan after resolution");
            }
            if ((id == CardId.Engage || id == CardId.Zero || id == CardId.Kagari || id == CardId.Shizuku) && hint == HintMsg.AddToHand)
            {
                if(id==CardId.Shizuku&&Duel.Phase==DuelPhase.End&&min==1)
                {
                    var endChoice=EndPhaseSearch(cards,id);
                    if(endChoice!=null)return Pick(cards,new[]{endChoice},min,max);
                }
                var order = SearchOrder(id == CardId.Zero, id == CardId.Kagari, id == CardId.Shizuku);
                var baseline=cards.OrderBy(c=>order.Contains(c.Id)?order.IndexOf(c.Id):int.MaxValue)
                    .ThenBy(c=>id==CardId.Zero && c.Location==CardLocation.Deck?0:1).FirstOrDefault();
                if(id==CardId.Zero&&(Battle||Main1&&Duel.Turn>1)&&min==1)
                {
                    var state=CombatFinishSnapshot();
                    var safe=cards.Where(c=>c.Controller==0&&(c.Location==CardLocation.Deck||c.Location==CardLocation.Grave)&&
                        ZeroSearchKeepsLethal(state,c.Id,c.Location==CardLocation.Grave))
                        .OrderBy(c=>order.Contains(c.Id)?order.IndexOf(c.Id):int.MaxValue)
                        .ThenBy(c=>c.Location==CardLocation.Deck?0:1).FirstOrDefault();
                    if(safe!=null)return Pick(cards,new[]{safe},min,max);
                }
                ClientCard revised=null;
                if(min==1)
                {
                    try { revised=VerifiedSearch(cards,id,baseline); }
                    catch(Exception ex){Audit("search advisory unavailable "+ex.GetType().Name);InvalidateRoute();}
                }
                if(revised!=null)return Pick(cards,new[]{revised},min,max);
                // For Zero, prefer the same-name Deck copy before depleting GY
                // attributes/Spell count; this matches the lethal simulation.
                if (id == CardId.Zero)
                    return Pick(cards, cards.OrderBy(c => order.Contains(c.Id) ? order.IndexOf(c.Id) : int.MaxValue)
                        .ThenBy(c => c.Location == CardLocation.Deck ? 0 : 1), min, max);
                return ById(cards, order, min, max);
            }
            if(id==CardId.Hayate && hint==HintMsg.ToGrave)
            {
                var mill=BattleMillChoice(cards);
                if(mill!=null)return Pick(cards,new[]{mill},min,max);
            }
            if ((id == CardId.Hayate || id == CardId.Camellia) && hint == HintMsg.ToGrave && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
            {
                if (!Bot.HasInGraveyard(CardId.Raye) && !Has(CardId.Raye)) return ById(cards, new[] { CardId.Raye, CardId.Engage, CardId.Roze }, min, max);
                return ById(cards, new[] { CardId.Engage, CardId.Roze, CardId.Linkage, CardId.Lemnisgate }, min, max);
            }
            if (id == CardId.Vision && (hint == HintMsg.Discard || hint == HintMsg.ToGrave))
                return Pick(cards, cards.OrderByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max);
            if (id == CardId.Droplet)
            {
                if (hint == HintMsg.ToGrave)
                {
                    if(plannedReactionCost!=null&&cards.Contains(plannedReactionCost)&&min<=1&&max>=1)
                    {
                        var cost=plannedReactionCost;plannedReactionCost=null;dropletCount=1;
                        return Pick(cards,new[]{cost},min,max,1);
                    }
                    // Reacting to one activation needs one cost, unless another
                    // independent threat is deliberately being handled in Main1.
                    var safe = LimitDropletCosts(cards.Where(c => CanPayDroplet(c)));
                    dropletCount = Math.Min(max, Math.Max(min, Math.Min(Math.Max(1, plannedDropletCount), safe.Count)));
                    var ordered = safe.OrderByDescending(cost=>NeedMonsterDropletCost()&&cost.IsMonster()).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource);
                    if (NeedMonsterDropletCost() && safe.Any(cost => cost.IsMonster()))
                        Audit("Droplet cost: block live monster response");
                    return Pick(cards, ordered, min, max, dropletCount);
                }
                if (hint == HintMsg.OperateCard || hint == HintMsg.Disable)
                {
                    if(plannedDropletTargets!=null)
                    {
                        var targets=plannedDropletTargets;plannedDropletTargets=null;
                        if(targets.Count>=min&&targets.Count<=max&&targets.All(cards.Contains))
                            return Pick(cards,targets,min,max,targets.Count);
                        Audit("PLAN_MISMATCH Droplet targets");InvalidateRoute();ClearActivePlan();
                    }
                    return Pick(cards, cards.OrderByDescending(c=>CompatibleRemoval(c,RemovalMethod.Negate,false,false))
                        .ThenByDescending(c=>c==pendingDropletTarget).ThenByDescending(MustAddressThreat).ThenByDescending(Power), min, max, Math.Max(min, dropletCount));
                }
            }
            if (id == CardId.WidowAnchor && pendingAnchor != null && cards.Contains(pendingAnchor) &&
                (hint == HintMsg.Target || hint == HintMsg.Disable || hint == HintMsg.Faceup))
                return Pick(cards, new[] { pendingAnchor }, min, max);
            if (id == CardId.Crossout && hint == HintMsg.Remove) return ById(cards, new[] { announceId }, min, max);
            if (id == CardId.Fallen)
            {
                if (hint == HintMsg.ToGrave) return ById(cards, new[] { plannedFallenExtra, CardId.Albion, CardId.Ecclesia }, min, max);
                if (hint == HintMsg.SpSummon) return Pick(cards, cards.OrderByDescending(c => c.Controller == 0 && c.IsCode(CardId.Raye)).ThenByDescending(c => c.Attack), min, max);
                if (hint == HintMsg.Destroy && plannedFallenTarget!=null && cards.Contains(plannedFallenTarget))
                    return Pick(cards,new[]{plannedFallenTarget},min,max);
                if (hint == HintMsg.Destroy)
                {
                    if(plannedFallenTarget!=null&&!cards.Contains(plannedFallenTarget))
                    {
                        Audit("PLAN_MISMATCH Fallen target="+AuditCard(plannedFallenTarget)+" legal="+string.Join(",",cards.Select(AuditCard)));
                        InvalidateRoute();ClearActivePlan();plannedFallenTarget=null;
                        if(cancelable)return null;
                        // The engine has already committed the cost. Re-evaluate
                        // the actual legal target set rather than trust stale plan.
                        var legal=cards.Where(c=>UsefulRemoval(c,false)).ToList();
                        var live=legal.FirstOrDefault(c=>c==Enemy.BattlingMonster||c==EnemyChain&&PersistentSpellTrap(c))
                            ??legal.FirstOrDefault(c=>MustAddressThreat(c)&&PublicLeaveEvents(c)==Departure.None);
                        if(live!=null)return Pick(cards,new[]{live},min,max);
                    }
                    return Pick(cards, cards.Where(c => UsefulRemoval(c, false)).OrderByDescending(c=>!Own && UrgentOpponentRemoval(c))
                        .ThenByDescending(MustAddressThreat).ThenByDescending(Power), min, max);
                }
            }
            if (id == CardId.Albion) return ById(cards, new[] { CardId.Fallen }, min, max);
            if (id == CardId.Lemnisgate)
            {
                if (hint == HintMsg.ToDeck)
                {
                    if(plannedRecycle!=null)
                    {
                        var selected=new List<ClientCard>();
                        var wantedIds=plannedRecycle.ToList();
                        if(max<=1)wantedIds=wantedIds.OrderByDescending(wanted=>
                            cards.Any(candidate=>candidate.Id==wanted&&candidate.IsSpell()==(recycleClicks%2==0))).ToList();
                        foreach(int wanted in wantedIds)
                        {
                            var c=cards.FirstOrDefault(candidate=>candidate.Id==wanted&&!selected.Contains(candidate));
                            if(c==null)continue;
                            selected.Add(c);if(selected.Count>=max)break;
                        }
                        if(selected.Count>=min && selected.Count>0)
                        {foreach(var c in selected)plannedRecycle.Remove(c.Id);recycleClicks+=selected.Count;return selected;}
                        if(plannedRecycle.Count==0 && min==0 && cancelable)return new List<ClientCard>();
                        Audit("PLAN_MISMATCH Lemnisgate recycle targets");ClearActivePlan();InvalidateRoute();plannedRecycle=null;
                    }
                    if (max <= 1)
                    {
                        if (recycleClicks >= recyclePairs * 2 && min == 0 && cancelable) return new List<ClientCard>();
                        bool spell = recycleClicks % 2 == 0;
                        ClientCard next = cards.Where(c => spell ? c.IsSpell() : c.IsMonster()).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).FirstOrDefault();
                        if (next == null) return null;
                        recycleClicks++;
                        return new List<ClientCard> { next };
                    }
                    int n = Math.Min(recyclePairs, Math.Min(cards.Count(c => c.IsSpell()), cards.Count(c => c.IsMonster())));
                    n = Math.Min(n, max / 2);
                    if (n * 2 < min) return null;
                    return Pick(cards, cards.Where(c => c.IsSpell()).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).Take(n)
                        .Concat(cards.Where(c => c.IsMonster()).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).Take(n)), min, max, n * 2);
                }
                if (hint == HintMsg.SpSummon) return ById(cards, new[] { lemnisgateGraveLink, CardId.Zeke, CardId.Amatsu, CardId.Kagari, CardId.Shizuku }, min, max);
            }
            if(id==CardId.Ecclesia&&hint==HintMsg.ToDeck)
            {
                if(cards.All(c=>c.Controller==0&&(c.Location==CardLocation.Grave||c.Location==CardLocation.Removed)))
                    return ById(cards,new[]{CardId.Albion},min,max);
                if(plannedEcclesiaTarget!=null&&cards.Contains(plannedEcclesiaTarget))
                {
                    var target=plannedEcclesiaTarget;plannedEcclesiaTarget=null;
                    return Pick(cards,new[]{target},min,max);
                }
                if(plannedEcclesiaTarget!=null){InvalidateRoute();ClearActivePlan();Audit("PLAN_MISMATCH Ecclesia field target absent");plannedEcclesiaTarget=null;}
                return Pick(cards,cards.OrderByDescending(c=>CompatibleRemoval(c,RemovalMethod.Bounce,true,true))
                    .ThenByDescending(MustAddressThreat),min,max);
            }
            if(id==CardId.Amatsu&&hint==HintMsg.Destroy&&plannedAmatsuOwn!=null&&plannedAmatsuEnemy!=null)
            {
                var own=cards.Contains(plannedAmatsuOwn)?plannedAmatsuOwn:cards.Where(c=>c.Controller==0&&IsAce(c)&&c.IsFaceup())
                    .OrderByDescending(EffectDestructionProtected).ThenBy(c=>c.IsCode(CardId.Zero)?2:0).ThenBy(Power).FirstOrDefault();
                var enemy=cards.Contains(plannedAmatsuEnemy)?plannedAmatsuEnemy:cards.Where(c=>CompatibleRemoval(c,RemovalMethod.Destroy,true,true))
                    .OrderByDescending(MustAddressThreat).ThenByDescending(Power).FirstOrDefault();
                if(max>=2&&own!=null&&enemy!=null)
                    return Pick(cards,new[]{own,enemy},min,max,2);
                // SelectUnselect may ask for a single member at a time; retain opposite-controller intent.
                var next=!amatsuEnemyChosen&&enemy!=null?enemy:!amatsuOwnChosen?own:null;
                if(next!=null&&min<=1){if(next.Controller==0)amatsuOwnChosen=true;else amatsuEnemyChosen=true;return Pick(cards,new[]{next},min,max);}
                if(cancelable||min==0)return new List<ClientCard>();
            }
            if (hint == HintMsg.Destroy && cards.All(c => c.Controller == 0) &&
                (id == CardId.Amatsu || Bot.HasInMonstersZone(CardId.Amatsu) && cards.All(IsAceLink)))
                return Pick(cards, cards.OrderBy(c => c.IsCode(CardId.Amatsu) ? 0 : c.IsCode(CardId.Zero) ? 2 : 1), min, max);
            if (id == CardId.Crown && cards.Count>0 && cards.All(c=>c.Location==CardLocation.MonsterZone))
            {
                ClientCard target = pendingCrown != null && cards.Contains(pendingCrown) &&
                    CompatibleRemoval(pendingCrown,RemovalMethod.Negate,false,false) ? pendingCrown :
                    cards.Where(c=>CompatibleRemoval(c,RemovalMethod.Negate,false,false)).OrderByDescending(MustAddressThreat).FirstOrDefault();
                if (target != null) { pendingCrown = target; return Pick(cards, new[] { target }, min, max); }
            }
            if (id == CardId.Azalea && hint == HintMsg.Remove && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
                return Pick(cards, cards.OrderBy(c=>c.IsCode(CardId.Linkage)).ThenBy(c=>c.IsCode(CardId.Engage)).ThenByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max);
            if (id == CardId.Camellia && hint == HintMsg.ToGrave && cards.Any(c => c.Controller == 1))
                return Pick(cards, CamelliaVictims(cards), min, max);
            if (id == CardId.Lemnisgate && hint == HintMsg.ReturnToHand)
            {
                if(plannedBounce!=null){var selected=plannedBounce.Where(cards.Contains).Take(max).ToList();if(selected.Count>=min&&selected.Count>0)return selected;}
                var useful = cards.Where(WorthLemnisgateBounce).ToList();
                if (useful.Count >= min)
                    return Pick(cards, useful.OrderByDescending(RescueBackrow).ThenByDescending(MustAddressThreat).ThenByDescending(Power), min, max, Math.Min(useful.Count, Math.Max(1, recyclePairs * 2 / 3)));
                // The bounce is optional; OnSelectYesNo declines before this prompt if
                // no useful enemy target remains. Do not fall through to generic self-bounce.
                if (cancelable || min == 0) return new List<ClientCard>();
                Logger.DebugWriteLine("[SkyStriker2026:warn] mandatory bounce prompt without preferred enemy target");
                // A mandatory prompt cannot be cancelled. Prefer an enemy if offered.
                return Pick(cards, cards.OrderByDescending(c => c.Controller == 1).ThenByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max);
            }
            if(id==CardId.Zeke && hint==HintMsg.Remove)
            {
                var legal=cards.Where(c=>c.IsFaceup()&&CompatibleRemoval(c,RemovalMethod.Banish,true,true))
                    .OrderByDescending(c=>c==plannedZekeTarget).ThenByDescending(MustAddressThreat).ThenByDescending(Power).ToList();
                plannedZekeTarget=null;
                if(legal.Count>=min)return Pick(cards,legal,min,max);
                if(cancelable || min==0)return new List<ClientCard>();
            }
            if (id == CardId.Typhon && hint == HintMsg.ReturnToHand)
            {
                var target=plannedTyphonTarget;plannedTyphonTarget=null;
                if(target!=null&&cards.Contains(target))return Pick(cards,new[]{target},min,max);
                if(target!=null){InvalidateRoute();ClearActivePlan();Audit("PLAN_MISMATCH Typhon bounce target absent");}
                return Pick(cards, cards.OrderByDescending(c =>
                    CompatibleRemoval(c, RemovalMethod.Bounce, true, false)).ThenByDescending(MustAddressThreat)
                    .ThenByDescending(c => c.Controller == 1), min, max);
            }
            if(id==CardId.Azalea&&hint==HintMsg.Destroy)
            {
                var target=plannedAzaleaTarget;plannedAzaleaTarget=null;
                var legal=cards.Where(c=>CompatibleRemoval(c,RemovalMethod.Destroy,true,true)).ToList();
                if(target!=null&&legal.Contains(target))return Pick(cards,new[]{target},min,max);
                if(legal.Count>0)return Pick(cards,legal.OrderByDescending(MustAddressThreat).ThenByDescending(Power),min,max);
                InvalidateRoute();ClearActivePlan();Audit("PLAN_MISMATCH Azalea no compatible enemy in actual target offer");
                if(cancelable||min==0)return new List<ClientCard>();
                // Activation already committed; mandatory legal selection only.
                return Pick(cards,cards.OrderByDescending(c=>c.Controller==1).ThenByDescending(IsSpentActivation).ThenByDescending(CanSpendCard),min,max);
            }
            if ((id == CardId.Azalea || id == CardId.Amatsu) && hint == HintMsg.Destroy && cards.Any(c => c.Controller == 1))
                return Pick(cards, cards.OrderByDescending(c => CompatibleRemoval(c, RemovalMethod.Destroy, true, true))
                    .ThenByDescending(MustAddressThreat).ThenByDescending(c => c.Controller == 1), min, max);
            if (id == CardId.Talent && cards.All(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone))
                return Pick(cards, cards.OrderByDescending(c => CompatibleRemoval(c, RemovalMethod.Control, false, false))
                    .ThenByDescending(MustAddressThreat).ThenByDescending(Power), min, max);
            if (id == CardId.Zero || id == CardId.Fallen || id == CardId.Ecclesia || id == CardId.Amatsu ||
                id == CardId.Azalea || id == CardId.Zeke || id == CardId.WidowAnchor ||
                id == CardId.Roze || id == CardId.Typhon || id == CardId.Lemnisgate || id == CardId.Talent)
            {
                ClientCard enemy = BestEnemy(cards);
                if (enemy != null) return Pick(cards, cards.Where(c => c.Controller == 1 && !crownProtected.Contains(c))
                    .OrderByDescending(c => c == enemy).ThenByDescending(Power), min, max, min);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private FinishPlan FinishAfterRecycle(int pairs)
        {
            if (Enemy.GetMonsterCount() > 1 || Enemy.GetMonsters().Any(c => !UsefulRemoval(c, true))) return null;
            var n = BuildFinishSnapshot(true);
            if (n == null) return null;
            var monsters = Bot.Graveyard.Where(IsAce).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).Take(pairs).ToList();
            var spells = Bot.Graveyard.Where(SkySpell).OrderByDescending(CanRecycleWithoutLosingAccess).ThenByDescending(IsAceLink).Take(pairs).ToList();
            if (monsters.Count != pairs || spells.Count != pairs) return null;
            n.Spells += 1 - pairs; // Lemnisgate itself enters GY after resolving
            // Its own field slot is not available as Linkage fuel after resolution.
            if (Card != null && Card.Location == CardLocation.SpellZone && n.Fuel > 0) n.Fuel--;
            foreach (var c in monsters)
                if (FinishIds.Contains(c.Id) && !summonedLinks.Contains(c.Id)) n.Mask |= FinishBit(c.Id);
            int links = spells.Count(c => c.IsCode(CardId.Linkage));
            n.GraveLinks -= links; n.DeckLinks += links;
            n.RayeGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Raye) && !monsters.Contains(c));
            n.RozeGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Roze) && !monsters.Contains(c));
            n.ZeroGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Zero) && !monsters.Contains(c));
            var best = FinishChoose(n, FullBattleDepth);
            if (Has(CardId.Engage) && n.DeckLinks > 0 && !n.Bodies.Any(b => b.Main))
            {
                var q = n.Copy(); q.DeckLinks--; q.Links++; q.Spells++;
                var search = FinishWrap(FinishChoose(q, FullBattleDepth), "engage", CardId.Linkage, 0, false);
                if (BetterFinish(search, best, n.LP)) best = search;
            }
            return best;
        }

        private ClientCard VerifiedSearch(IList<ClientCard> offered,int source,ClientCard baseline)
        {
            bool owner=EnterSearch();
            try{return VerifiedSearchCore(offered,source,baseline);}finally{LeaveSearch(owner);}
        }
        private ClientCard VerifiedSearchCore(IList<ClientCard> offered,int source,ClientCard baseline)
        {
            if(!Main || offered.Count==0 || baseline==null || ImmediateRoute() || Enemy.GetMonsterCount()==0&&Duel.Turn!=1)return null;
            var n=RouteSnapshot();if(n==null)return null;
            if(source==CardId.Engage)
            {
                // The resolving spell is not reusable fuel or a second Engage.
                var resolving=Duel.GetCurrentSolvingChainInfo() ?? Duel.CurrentChainInfo.LastOrDefault();
                if(resolving!=null && resolving.RelatedCard!=null && resolving.RelatedCard.Location==CardLocation.SpellZone)
                {Change(n.B,source,-1);Change(n.L,source,-1);RouteToGrave(n,source,false);}
            }
            ClientCard best=null;RouteGoal bestProof=null,baseProof=null;
            ClientCard lethalCandidate=null;RouteGoal lethalProof=null;bool baselineLethal=false;
            TurnForecast bestForecast=null,baseForecast=null;
            foreach(var c in offered.Where(c=>c.Controller==0 &&
                (c.Location==CardLocation.Deck || c.Location==CardLocation.Grave))
                .GroupBy(c=>c.Id+":"+c.Location).Select(g=>g.First()).Take(14))
            {
                var q=n.Copy();
                // The engine's offered list is authoritative even if an
                // inventory estimate was stale.
                bool grave=c.Location==CardLocation.Grave;
                RouteTake(q,c.Id,grave);
                if(source==CardId.Zero)q.Split=false;
                var proof=RouteRollout(q,RouteDepth-1);
                var forecast=Forecast(q);
                Audit("searchCandidate source="+source+" card="+c.Id+" loc="+c.Location+" proof="+proof.ToString("F1")+
                    " "+ForecastText(q)+" path="+lastRolloutPath);
                if(c.Id==baseline.Id && c.Location==baseline.Location)
                {baseProof=proof;baseForecast=forecast;baselineLethal=lastRolloutLethal;}
                if(Main1 && lastRolloutLethal && ProvesEarlierGoal(proof,lethalProof))
                {lethalCandidate=c;lethalProof=proof;}
                if(ProvesEarlierGoal(proof,bestProof)){bestProof=proof;best=c;bestForecast=forecast;}
            }
            InvalidateRoute();
            // The actual legal search offer is authoritative. Prefer a newly
            // projected lethal route over a recovery-only scalar improvement;
            // re-evaluate from real state after the search resolves.
            if(Main1 && lethalCandidate!=null && !baselineLethal && baseForecast!=null &&
                (lethalCandidate.Id!=baseline.Id || lethalCandidate.Location!=baseline.Location))
            {
                Audit("Plan A: projected lethal search "+lethalCandidate.Id+" instead of "+baseline.Id);
                return lethalCandidate;
            }
            // Do not replace the established search with a speculative scalar
            // improvement. Require an independently checkable additional
            // recovery family after board loss, with no worse visible survival.
            bool survivalGain=baseForecast!=null && bestForecast!=null &&
                (!baseForecast.CanSurviveVisible && bestForecast.CanSurviveVisible ||
                 !baseForecast.CanSurviveNoBackrow && bestForecast.CanSurviveNoBackrow);
            bool verified=best!=null && baseForecast!=null && bestForecast!=null && best.Id!=baseline.Id &&
                baseProof!=null && ProvesEarlierGoal(bestProof,baseProof) &&
                (bestForecast.RecoveryWithoutBoard>baseForecast.RecoveryWithoutBoard ||
                 survivalGain && bestForecast.RecoveryWithoutBoard>=baseForecast.RecoveryWithoutBoard) &&
                bestForecast.Responses>=baseForecast.Responses &&
                (!baseForecast.CanSurviveVisible || bestForecast.CanSurviveVisible) &&
                (!baseForecast.CanSurviveNoBackrow || bestForecast.CanSurviveNoBackrow) &&
                !baseline.IsCode(CardId.Linkage) && !best.IsCode(CardId.Roze);
            bool setupGain=Duel.Turn==1&&best!=null&&baseProof!=null&&bestProof.Setup>baseProof.Setup&&
                ProvesEarlierGoal(bestProof,baseProof)&&bestProof.Safe>=baseProof.Safe;
            verified|=setupGain;
            Audit("searchDecision source="+source+" baseline="+baseline.Id+" projected="+(best==null?0:best.Id)+
                " verifiedOverride="+verified+" reason="+(verified?(survivalGain?"verified survival improvement":"additional independent recovery"):"preserve validated baseline"));
            return verified?best:null;
        }

        private IList<ClientCard> SelectPlannedLinkMaterials(IList<ClientCard> cards,int min,int max)
        {
            var selected=plannedLinkMaterials.Where(cards.Contains).Take(max).ToList();
            if(selected.Count==0||selected.Count<min)return null;
            foreach(var c in selected)plannedLinkMaterials.Remove(c);
            Audit("planner material selected="+string.Join(",",selected.Select(AuditCard)));
            return selected;
        }
        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards,int min,int max)
        {
            StartDecision(DecisionKey());
            if(plannedLinkMaterials.Count>0)
            {
                var selected=SelectPlannedLinkMaterials(cards,min,max);if(selected!=null)return selected;
                Audit("planner material selection unavailable; fallback to legal offers");plannedLinkMaterials.Clear();
            }
            // Variable/incremental material offers are left to the existing
            // dispatcher. Choose a full fixed-size group only for the exact
            // requested Striker Link, from actual offered cards.
            int link=pendingDecision!=null && pendingDecision.Action==ExecutorType.SpSummon.ToString()?
                pendingDecision.CardId:0;
            if(min!=max || min<1 || min>2 || !RouteLinks.Contains(link))return base.OnSelectLinkMaterial(cards,min,max);
            var eligible=cards.Where(c=>c.Controller==0 && c.IsFaceup()&&!c.IsCode(CardId.Zero)).ToList();
            IList<ClientCard> chosen=null;
            if(min==1 && new[]{CardId.Kagari,CardId.Hayate,CardId.Shizuku,CardId.Amatsu}.Contains(link))
                chosen=Pick(cards,eligible.Where(IsAce).OrderByDescending(c=>borrowedMonsters.Contains(c))
                    .ThenByDescending(c=>c.IsCode(CardId.Token))
                    .ThenByDescending(c=>c.IsCode(CardId.Raye)&&!Bot.HasInGraveyard(CardId.Raye))
                    .ThenByDescending(c=>c.IsCode(CardId.Roze)),min,max);
            if(min==2 && (link==CardId.Zero || link==CardId.Zeke || link==CardId.Camellia))
            {
                var pairs=new List<List<ClientCard>>();
                for(int i=0;i<eligible.Count;i++)for(int j=i+1;j<eligible.Count;j++)
                {
                    var pair=new List<ClientCard>{eligible[i],eligible[j]};
                    bool valid=link==CardId.Zero?pair.All(IsAce):
                        link==CardId.Zeke?pair.Any(IsAce):
                        pair.All(c=>c.HasType(CardType.Effect));
                    if(valid)pairs.Add(pair);
                }
                chosen=pairs.OrderByDescending(pair=>pair.Any(c=>borrowedMonsters.Contains(c)))
                    .ThenByDescending(pair=>pair.Any(c=>c.IsCode(CardId.Token)))
                    .ThenByDescending(pair=>pair.Any(c=>c.IsCode(CardId.Raye)&&!Bot.HasInGraveyard(CardId.Raye))).FirstOrDefault();
            }
            if(chosen!=null)
                Audit("material link="+link+" offered="+string.Join(",",cards.Select(AuditCard))+
                    " chosen="+string.Join(",",chosen.Select(AuditCard)));
            return chosen??base.OnSelectLinkMaterial(cards,min,max);
        }

        private IList<ClientCard> SelectForcedLoss(IList<ClientCard> cards,int min,int max,int hint)
        {
            var selected=new List<ClientCard>();
            var remaining=cards.ToList();
            var counts=Bot.ExtraDeck.GroupBy(c=>c.Id).ToDictionary(g=>g.Key,g=>g.Count());
            while(selected.Count<min && remaining.Count>0)
            {
                // Required loss: first exploit real GY effects, then preserve
                // unique links and independent hand routes where possible.
                var next=remaining.FirstOrDefault(c=>c.Location==CardLocation.Extra&&
                    c.IsCode(CardId.Albion)&&hint==HintMsg.ToGrave&&!GraveRedirect(true)&&Bot.GetCardCountInDeck(CardId.Fallen)>0)
                    ??remaining.FirstOrDefault(c=>c.Location==CardLocation.Extra&&c.IsCode(CardId.Ecclesia)&&hint==HintMsg.ToGrave&&!GraveRedirect(true))
                    ??remaining.FirstOrDefault(c=>c.Location==CardLocation.Extra&&N(counts,c.Id)>1)
                    ??remaining.FirstOrDefault(c=>c.Location==CardLocation.Extra&&!c.IsCode(CardId.Zero,CardId.Kagari,CardId.Hayate,CardId.Shizuku,CardId.Zeke,CardId.Camellia,CardId.Amatsu))
                    ??remaining.FirstOrDefault(c=>c.Location==CardLocation.Hand&&CanSpendCard(c))
                    ??remaining.FirstOrDefault(c=>c.Location==CardLocation.Extra&&c.IsCode(CardId.Zeke,CardId.Camellia,CardId.Amatsu))
                    ??remaining.First();
                selected.Add(next);remaining.Remove(next);
                if(next.Location==CardLocation.Extra)Change(counts,next.Id,-1);
            }
            return selected.Count>=min?selected:null;
        }

        private bool CanRecycleWithoutLosingAccess(ClientCard c)
        {
            if(c.IsCode(CardId.Raye,CardId.Roze))return Bot.Graveyard.Count(x=>x.IsCode(c.Id))>1;
            if(c.IsCode(CardId.Zero)&&!Bot.HasInGraveyard(CardId.Roze)&&
                Bot.Graveyard.Count(x=>x.IsCode(CardId.Zero))==1&&LiveLinkage)return false;
            if(c.IsCode(CardId.Linkage,CardId.Engage)&&Ready(CardId.Kagari)&&
                Bot.Graveyard.Count(x=>x.IsCode(c.Id))==1)return false;
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            StartDecision(DecisionKey());
            bool answer=SelectYesNoCore(desc);
            Audit("yesno desc="+desc+" answer="+answer+" "+AuditState());return answer;
        }
        private bool SelectYesNoCore(int desc)
        {
            if (desc == StringId(CardId.Zero, 2))
            {
                if (plannedSplitSelf != 0 && Bot.GetMonsters().Concat(Bot.GetSpells()).Any(c => c.Id == plannedSplitSelf) ||
                    plannedClearRoze && Bot.HasInMonstersZone(CardId.Roze))
                    return true;
                // Preserve an explicit pass in our own combo. A defensive
                // rescue or a vanished victim needs a fresh board evaluation.
                if (Own && plannedSplitDecision && plannedSplitSelf == 0 && plannedSplitTarget == null)
                    return false;
                plannedSplitSelf = 0;
                plannedClearRoze = false;
                plannedSplitTarget = SplitRemoval(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
                plannedSplitDecision = true;
                Audit("Zero split resolution destroy=" + AuditCard(plannedSplitTarget));
                return plannedSplitTarget != null;
            }
            if (desc == StringId(CardId.Lemnisgate, 2))
            {
                if(plannedBounce!=null)return plannedBounce.Any(c=>(c.Controller==1||RescueBackrow(c))&&(c.Location==CardLocation.MonsterZone||c.Location==CardLocation.SpellZone));
                bool bounce = RemovalTargets(true).Any(WorthLemnisgateBounce) || Bot.GetSpells().Any(RescueBackrow);
                if (!bounce) Logger.DebugWriteLine("[SkyStriker2026:hold] decline optional Lemnisgate bounce; preserve own board");
                return bounce;
            }
            if (desc == StringId(CardId.WidowAnchor, 1)) return stealAnchor;
            if (desc == StringId(CardId.Roze, 2)) return plannedRozeDecision?plannedRozeNegate!=null:Enemy.GetMonsters().Any(c => Threat(c) &&
                CompatibleRemoval(c, RemovalMethod.Negate, true, false));
            if (desc == StringId(CardId.Engage, 0)) return DefaultCheckWhetherBotCanDraw();
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            StartDecision(DecisionKey());
            int result=SelectOptionCore(options);
            Audit("option offered="+string.Join(",",options)+" selectedIndex="+result+" "+AuditState());return result;
        }
        private int SelectOptionCore(IList<int> options)
        {
            if(plannedOption>=0)
            {
                int chosen=options.IndexOf(plannedOption);plannedOption=-1;
                if(chosen>=0)return chosen;
                ClearActivePlan();InvalidateRoute();Audit("PLAN_MISMATCH mode unavailable");
            }
            // Alba Zoa's controller chooses between returning all Extra
            // bodies or sending half our Extra count from hand/Extra.
            int returnBoard=options.IndexOf(StringId(51522296,2));
            if(returnBoard>=0 && options.Contains(StringId(51522296,1)) &&
                Bot.GetMonsters().Count(c=>c.HasType(CardType.Link)||c.HasType(CardType.Fusion)||
                    c.HasType(CardType.Synchro)||c.HasType(CardType.Xyz))<=1 &&
                Bot.ExtraDeck.Count/2>=3)return returnBoard;
            int albionSet=options.IndexOf(StringId(CardId.Albion,3));
            if(albionSet>=0)
            {
                int add=options.IndexOf(573);
                if(add<0)return albionSet;
                var n=RouteSnapshot(true);
                if(n!=null)
                {
                    n.AlbionSent=true;
                    var setState=ApplyEndPhaseEffect(n,CardId.Albion,CardId.Fallen,true);
                    var handState=ApplyEndPhaseEffect(n,CardId.Albion,CardId.Fallen,false);
                    if(setState!=null&&handState!=null)
                        return EndPhaseValue(setState)>=EndPhaseValue(handState)?albionSet:add;
                    if(setState!=null)return albionSet;
                    if(handState!=null)return add;
                }
                return Bot.GetSpells().Any(c=>c.IsCode(CardId.Fallen))?add:albionSet;
            }
            int steal = options.IndexOf(StringId(CardId.Talent, 2));
            if (steal >= 0 && TalentStealTarget() != null)
            {
                Logger.DebugWriteLine("[SkyStriker2026:break] Talent take control for lethal or material");
                return steal;
            }
            int[] desired = { StringId(CardId.Vision, 2), StringId(CardId.Fallen, 1),
                StringId(CardId.Talent, 1), 1153 };
            foreach (int option in desired)
            {
                int index = options.IndexOf(option);
                if (index >= 0) return index;
            }
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            StartDecision(DecisionKey());
            if(player==0 && location==CardLocation.SpellZone && (available&31)!=0)
            {
                var legal=Enumerable.Range(0,5).Where(i=>(available&(1<<i))!=0).ToList();
                int chosen=legal.OrderBy(i=>infiniteImpermanenceNegatedColumns.Contains(i))
                    .ThenBy(i=>Enemy.SpellZone[4-i]!=null && Enemy.SpellZone[4-i].IsFacedown())
                    .ThenBy(i=>i==2).First();
                Audit("spell column="+chosen+" negated="+string.Join(",",infiniteImpermanenceNegatedColumns));
                return 1<<chosen;
            }
            if(player==0&&location==CardLocation.MonsterZone&&plannedLinkZone>=0&&RouteLinks.Contains(cardId))
            {
                int zone=plannedLinkZone;plannedLinkZone=-1;
                if((available&(1<<zone))!=0)return 1<<zone;
                Audit("PLAN_MISMATCH Link zone");InvalidateRoute();ClearActivePlan();
            }
            if (player == 0 && location == CardLocation.MonsterZone && (available & 0x60) != 0 &&
                new[] { CardId.Zero, CardId.Kagari, CardId.Hayate, CardId.Shizuku, CardId.Amatsu, CardId.Zeke, CardId.Camellia, CardId.Azalea }.Contains(cardId))
                return (available & 0x20) != 0 ? 0x20 : 0x40;
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (Own && positions.Contains(CardPosition.FaceUpAttack)) return CardPosition.FaceUpAttack;
            if (!Own && positions.Contains(CardPosition.FaceUpDefence)) return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool CanProbeSetMonster(ClientCard attacker)
        {
            if (attacker == null || attacker.Attack < 1500 || probedSetThisTurn) return false;
            // One bounded probe, never a sequence of attacks into unknown DEF.
            // A revealed defender is public information; unseen identities are not.
            int knownDefense = Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsDefense())
                .Select(c => Math.Max(0, c.Defense)).DefaultIfEmpty(0).Max();
            if (knownDefense >= attacker.Attack || observedSetDefense >= attacker.Attack) return false;
            int sets = Enemy.GetMonsters().Count(c => c.IsFacedown());
            if (sets > 1 && attacker.Attack < 2500) return false;
            if (Bot.GetMonsters().Any(c => c.IsCode(CardId.Hayate) && c.IsAttack() && !c.Attacked)) return false;
            return sets > 0 && Bot.LifePoints > 3000 && (attacker.Attack >= 2000 ||
                sets == 1 && attacker.IsCode(CardId.Raye) && !rayeTagSpent && Ready(CardId.Hayate));
        }

        // The attackable list comes from the engine. Evaluate only legal root
        // attackers, then search their continuations in the same battle model.
        private FinishPlan ChooseNativeAttack(IList<ClientCard> attackers,IList<ClientCard> defenders)
        {
            var state=CombatFinishSnapshot();
            if(state==null)return null;
            var own=Bot.GetMonsters();
            var enemy=Enemy.GetMonsters();
            if(state.Bodies.Count!=own.Count||state.Blockers.Count!=enemy.Count)return null;
            bool owner=EnterSearch();
            try
            {
                var best=new FinishPlan();
                for(int i=0;i<own.Count;i++)
                {
                    if(!attackers.Contains(own[i])||!BattleReady(own[i]))continue;
                    foreach(var candidate in FinishAttackEdges(state,i,FullBattleDepth))
                    {
                        if(candidate.Target>=0&&!defenders.Contains(enemy[candidate.Target]))continue;
                        if(candidate.Action=="attack"&&defenders.Count>0&&!own[i].CanDirectAttack)continue;
                        if(BetterFinish(candidate,best,state.LP))best=candidate;
                    }
                }
                return best.AttackerIndex>=0?best:null;
            }
            finally{LeaveSearch(owner);}
        }
        private bool BindBattleAttack(FinishPlan plan,IList<ClientCard> attackers,IList<ClientCard> defenders)
        {
            battleEffectAttacker=battleEffectTarget=battleEffectSacrifice=null;battleEffectAction=null;
            if(plan==null)return false;
            var attacker=Bot.GetMonsters().ElementAtOrDefault(plan.AttackerIndex);
            var target=plan.Target>=0?Enemy.GetMonsters().ElementAtOrDefault(plan.Target):null;
            if(attacker==null||!attackers.Contains(attacker)||target!=null&&!defenders.Contains(target))return false;
            if(plan.Action=="attack"&&target==null&&defenders.Count>0&&!attacker.CanDirectAttack)return false;
            if(plan.Action=="clear-attack"&&(target==null||!SafeBattleRemoval(target,attacker.Attack)))return false;
            if(plan.Action=="trade-attack"&&(target==null||!target.IsFaceup()||!target.IsAttack()||
                !target.HasType(CardType.Normal)||BattleProtected(target)||BattleProtected(attacker)||
                !(attacker.IsCode(CardId.Raye,CardId.Roze)||attacker.HasType(CardType.Normal))||
                attacker.Attack!=Power(target)+KnownBattleBoost(target)))return false;
            if(plan.Action=="azalea-attack"&&(target==null||!AzaleaBattleRemoval(attacker,target)))return false;
            if(plan.Action=="amatsu-attack")
            {
                var sacrifice=Bot.GetMonsters().ElementAtOrDefault(plan.SacrificeIndex);
                if(sacrifice==null||!IsAce(sacrifice)||sacrifice.IsShouldNotBeTarget()||sacrifice.IsShouldNotBeMonsterTarget()||
                    target==null||!CompatibleRemoval(target,RemovalMethod.Destroy,true,true))return false;
                battleEffectSacrifice=sacrifice;
            }
            battleEffectAttacker=attacker;battleEffectTarget=target;battleEffectAction=plan.Action;
            return true;
        }
        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers,IList<ClientCard> defenders)
        {
            // OnBattle is the single owner of ordering and target selection.
            return null;
        }
        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers,IList<ClientCard> defenders)
        {
            var plan=ChooseNativeAttack(attackers,defenders);
            if(BindBattleAttack(plan,attackers,defenders))
            {
                Audit("battle portfolio action="+battleEffectAction+" attacker="+AuditCard(battleEffectAttacker)+
                    " target="+AuditCard(battleEffectTarget)+" damage="+plan.Damage+" board="+plan.BoardGain+" resource="+plan.ResourceLoss);
                return AI.Attack(battleEffectAttacker,battleEffectTarget);
            }
            // If the reduced projection is unavailable (e.g. a floodgate),
            // only a verified immediate safe attack is permitted.
            if(defenders.Count==0)
            {
                var a=attackers.Where(BattleReady).OrderByDescending(c=>c.Attack).FirstOrDefault();
                if(a!=null)return AI.Attack(a,null);
            }
            return null;
        }
        private ClientCard SelectSafeBattleTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker == null) return null;
            return defenders.Where(c => SafeBattleRemoval(c, attacker.Attack)||AzaleaBattleRemoval(attacker,c))
                .OrderByDescending(c => c.IsAttack() && attacker.Attack - Power(c) >= Enemy.LifePoints)
                .ThenByDescending(ReturningRule)
                .ThenByDescending(c => EngineHub(c) || SpellNegator(c))
                .ThenByDescending(MustAddressThreat)
                .ThenBy(c => c.IsAttack() ? 0 : 1).ThenBy(Power).FirstOrDefault();
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if(!BattleReady(attacker))return null;
            var plan=ChooseNativeAttack(new[]{attacker},defenders);
            if(BindBattleAttack(plan,new[]{attacker},defenders))return AI.Attack(attacker,battleEffectTarget);
            ClientCard target = SelectSafeBattleTarget(attacker, defenders);
            if (attacker.IsCode(CardId.Hayate) && attacker.CanDirectAttack &&
                (attacker.Attack >= Enemy.LifePoints || target == null || defenders.Count > 1 && !ReturningRule(target)))
            { Audit("attack direct attacker="+AuditCard(attacker)+" reason=Hayate direct route "+AuditState());return AI.Attack(attacker,null); }
            if (target != null)
            { Audit("attack attacker="+AuditCard(attacker)+" target="+AuditCard(target)+" reason=compatible battle "+AuditState());return AI.Attack(attacker,target); }
            if (attacker.IsCode(CardId.Hayate) && attacker.CanDirectAttack)
            { Audit("attack direct attacker="+AuditCard(attacker)+" reason=Hayate direct route "+AuditState());return AI.Attack(attacker,null); }
            if (CanProbeSetMonster(attacker))
            {
                ClientCard set = defenders.FirstOrDefault(c => c.IsFacedown());
                if (set != null)
                {
                    probedSetThisTurn = true;
                    probeLifePoints = Bot.LifePoints;
                    observedSetDefense = attacker.Attack;
                    Logger.DebugWriteLine("[SkyStriker2026:battle] one bounded probe with ATK=" + attacker.Attack);
                    return AI.Attack(attacker, set);
                }
            }
            // No suicidal attack to manufacture a route. A face-down monster's DEF is unknown.
            Audit("attack hold attacker="+AuditCard(attacker)+" reason=no safe known target "+AuditState());
            return null;
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,ClientCard preferred,IList<ClientCard> legalTargets,bool cancelable)
        {
            StartDecision(DecisionKey());
            if(preferred!=null&&legalTargets.Contains(preferred))return new List<ClientCard>{preferred};
            // An attack-target restriction or replay invalidated the projected
            // target. Re-evaluate the actual offer instead of attacking blindly.
            battleEffectAttacker=battleEffectTarget=battleEffectSacrifice=null;battleEffectAction=null;
            var plan=ChooseNativeAttack(new[]{attacker},legalTargets);
            if(BindBattleAttack(plan,new[]{attacker},legalTargets)&&battleEffectTarget!=null)
                return new List<ClientCard>{battleEffectTarget};
            var safe=SelectSafeBattleTarget(attacker,legalTargets);
            if(safe!=null)return new List<ClientCard>{safe};
            if(cancelable)return new List<ClientCard>();
            return legalTargets.OrderBy(Power).Take(1).ToList();
        }
        public override bool OnSelectBattleDirectAttack(ClientCard attacker, bool preselectedAnswer)
        {
            StartDecision(DecisionKey());
            if (attacker != null && attacker.IsCode(CardId.Hayate) && preselectedAnswer) return true;
            return base.OnSelectBattleDirectAttack(attacker, preselectedAnswer);
        }
    }
}
