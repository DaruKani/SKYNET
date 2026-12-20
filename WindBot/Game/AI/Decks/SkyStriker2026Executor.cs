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
            public const int GhostBelle = 73642296, Crossout = 65681983, Rota = 32807846;
            public const int PotOfDesires = 35261759, Upstart = 70368879, Talent = 25311006;
            public const int Vision = 20508881, Fallen = 30271097, Droplet = 24299458, Crown = 98829635;
            public const int Albion = 87746184, Ecclesia = 78397661, Typhon = 93039339;
        }

        private readonly HashSet<int> summonedLinks = new HashSet<int>();
        private bool zeroSpent, rayeTagSpent, zeroJustSummoned, enemySearched, linkageLock, shizukuSearchResolved;
        private int linkageTarget, tagTarget, recycleClicks, recyclePairs, announceId;
        private ClientCard linkageFuel;
        private bool stealAnchor;
        private int dropletCount;
        private readonly HashSet<ClientCard> crownProtected = new HashSet<ClientCard>();
        private readonly Dictionary<int, ClientCard> crownSelections = new Dictionary<int, ClientCard>();
        private bool rulkallosUsed;
        private readonly HashSet<ClientCard> setThisTurn = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> borrowedMonsters = new HashSet<ClientCard>();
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
            Logger.DebugWriteLine("[SkyStriker2026] goal-first routes v51-dev (split source, conditional trigger and action model)");
            if (liveLua)
                Audit("KB unique cards=0 live Lua only");
            else
                LoadKnowledge();
            InitializeScriptRoot();
            // The dispatcher visits every offered activation for each executor.
            // Collect the real prompt first without activating anything.
            AddExecutor(ExecutorType.Activate,()=>false);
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
            // V13's generic priority passes could bypass the card-specific
            // handler and assume a trigger was resolved. V14 deliberately
            // routes every real activation through its verified handler.
            // Each rank is tried against actual engine offers before the next rank.
            // No speculative handler invocation and no changes to shared dispatcher.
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

        // Bounded, executor-local forward search. Its state is a projection of
        // public cards and our own inventory, not a second duel engine.
        private const int RouteDepth = 10, RouteNodeLimit = 16384, RouteEdgeLimit = 65536, RouteDispatchLimit = 128;
        private const int RouteTimeMs = 2000, RouteExpandMs = 1500, FinishWorkLimit = 32000, FinishProjectionLimit = 768;
        // One cooperative deadline and work budget for the whole planning operation.
        // Reserve time for scoring/back-up and dispatch; no thread survives a prompt.
        private sealed class SearchBudget
        {
            public readonly Stopwatch Clock=Stopwatch.StartNew();
            public readonly Dictionary<string,FinishPlan> Combat=new Dictionary<string,FinishPlan>();
            public int Nodes, Edges, FinishWork, Cuts, NextProgress=500;
            public bool Limited;
        }
        private SearchBudget searchBudget;
        private bool EnterSearch()
        {
            if(searchBudget!=null)return false;
            searchBudget=new SearchBudget();return true;
        }
        private void LeaveSearch(bool owner)
        {
            if(!owner)return;
            var b=searchBudget;
            searchBudget=null;
            Audit("search budget elapsedMs="+b.Clock.ElapsedMilliseconds+" nodes="+b.Nodes+
                " edges="+b.Edges+" combatWork="+b.FinishWork+" combatCache="+b.Combat.Count+" cuts="+b.Cuts+" limited="+b.Limited);
        }
        private bool SearchExpired(int milliseconds)
        {
            if(searchBudget==null||searchBudget.Clock.ElapsedMilliseconds<milliseconds)return false;
            searchBudget.Limited=true;return true;
        }
        private void SearchProgress(int depth)
        {
            var b=searchBudget;
            if(b==null||b.Clock.ElapsedMilliseconds<b.NextProgress)return;
            b.NextProgress=(int)b.Clock.ElapsedMilliseconds+500;
            Audit("search progress elapsedMs="+b.Clock.ElapsedMilliseconds+" depth="+depth+
                " nodes="+b.Nodes+" edges="+b.Edges+" combatWork="+b.FinishWork+" cuts="+b.Cuts);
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
                if(IsIdlePrompt && !DirectLethal() && RankedHandler(type,id)!=null)
                {
                    var routes=MainRoutes();
                    if(routeHoldOutcome!=null&&(routes.Any(a=>MatchesRoot(a,Card,type,ActivateDescription))||
                        HasObjective(routeHoldOutcome,RouteObjective.PreparedControl)))return false;
                }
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
                    if(routeHoldOutcome!=null&&(routes.Any(a=>MatchesRoot(a,Card,type,ActivateDescription))||
                        HasObjective(routeHoldOutcome,RouteObjective.PreparedControl)&&type!=ExecutorType.SpellSet))return false;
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
            return Main && Quiet && !AI.SelectingEffectYn && !IsIdlePrompt &&
                (id==CardId.Crown||id==CardId.Droplet||id==CardId.WidowAnchor||id==CardId.Vision||id==CardId.Linkage||id==CardId.Fallen);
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
        private sealed class ReactionPlan
        {
            public OfferedReaction Offer;
            public ClientCard Target,Cost;
            public bool Steal;
            // Ordered goal predicates, never a weighted sum.
            public int Survival, StopEffect, DenyMaterial, PreserveEngine;
        }
        private readonly List<OfferedReaction> reactionOffers=new List<OfferedReaction>();
        private bool reactionPrompt,reactionEvaluated;
        private ReactionPlan reactionPlan;
        private ClientCard plannedReactionCost;
        private List<ClientCard> plannedDropletCosts,plannedDropletTargets;
        private bool IsReactionPrompt
        {
            get{return reactionPrompt&&(!Own||EnemyChain!=null)&&!AI.SelectingEffectYn&&ReferenceEquals(chainPromptMain,Duel.MainPhase);}
        }
        private void ResetReaction()
        {
            reactionPrompt=reactionEvaluated=false;reactionOffers.Clear();reactionPlan=null;plannedReactionCost=null;plannedDropletCosts=null;plannedDropletTargets=null;
        }
        private bool ProvesReaction(ReactionPlan a,ReactionPlan b)
        {
            if(a==null||a.Offer==null)return false;
            if(b==null||b.Offer==null)return a.Survival!=0||a.StopEffect!=0||a.DenyMaterial!=0;
            if((a.Survival!=0)!=(b.Survival!=0))return a.Survival!=0;
            if((a.StopEffect!=0)!=(b.StopEffect!=0))return a.StopEffect!=0;
            if(a.StopEffect!=0&&b.StopEffect!=0&&a.Target==b.Target)
            {
                bool secondary=Enemy.GetMonsters().Any(m=>m!=a.Target&&SpellNegator(m));
                if(a.Offer.Card.IsCode(CardId.WidowAnchor)&&b.Offer.Card.IsCode(CardId.Crown))return !secondary;
                if(a.Offer.Card.IsCode(CardId.Crown)&&b.Offer.Card.IsCode(CardId.WidowAnchor))return secondary;
            }
            if(a.Cost==null&&b.Cost!=null)return true;
            if(a.Cost!=null&&b.Cost==null)return false;
            if(a.PreserveEngine!=0&&b.PreserveEngine==0)return true;
            if(a.PreserveEngine==0&&b.PreserveEngine!=0)return false;
            return a.DenyMaterial!=0&&b.DenyMaterial==0;
        }
        private bool TryOpponentResponse()
        {
            if(!IsReactionPrompt)return false;
            if(!reactionEvaluated)
            {
                reactionEvaluated=true;
                var active=EnemyChain;
                var attack=Enemy.BattlingMonster;
                bool hostile=active!=null&&!AlreadyCovered(active)&&MeaningfulHostileEffect(active);
                bool danger=DangerousAttacker(attack);
                // Pass is a real candidate. Only claim a response outcome for
                // known operations; other legal effects still use their handlers.
                var best=new ReactionPlan{PreserveEngine=1};
                foreach(var offer in reactionOffers.Where(o=>o.Allowed))
                {
                    var c=offer.Card;
                    if(c==null||c.IsDisabled()||((c.IsSpell()||c.IsTrap())&&
                        DefaultCheckWhetherSpellActivateWillBeNegated(c)))continue;
                    if(hostile&&c.IsCode(CardId.AshBlossom,CardId.GhostBelle)&&WorthHandInterruption(active))
                    {
                        // The native offer confirms that this immediate response
                        // is legal. It does not prove the opponent cannot counter.
                        var a=new ReactionPlan{Offer=offer,Target=active,StopEffect=1,PreserveEngine=1};
                        if(ProvesReaction(a,best))best=a;
                    }
                    if(hostile&&c.IsCode(CardId.Crossout)&&active.Id!=0&&Bot.HasInDeck(active.Id)&&WorthHandInterruption(active))
                    {
                        var a=new ReactionPlan{Offer=offer,Target=active,StopEffect=1,PreserveEngine=1};
                        if(ProvesReaction(a,best))best=a;
                    }
                    if(c.IsCode(CardId.Fallen))
                    {
                        var victim=FallenReactionTarget(c);
                        if(victim!=null)
                        {
                            var a=new ReactionPlan{Offer=offer,Target=victim,Survival=danger&&victim==attack?1:0,
                                StopEffect=victim==active&&PersistentSpellTrap(victim)?1:0,DenyMaterial=1,PreserveEngine=1};
                            if(ProvesReaction(a,best))best=a;
                        }
                        continue;
                    }
                    // A persistent effect must remain face-up to resolve. Compare
                    // removal with negation, without claiming that destruction
                    // negates an ordinary monster or normal spell.
                    if(c.IsCode(CardId.Zero)&&offer.Description==StringId(CardId.Zero,1)&&CanSplit&&
                        !SplitLocksLiveAnchor()&&!KnownLiveTributeNegate())
                    {
                        var persistent=active!=null&&hostile&&active.Location==CardLocation.SpellZone&&
                            PersistentSpellTrap(active)&&PendingEnemyFieldEffect(active)&&ZeroDestroyTarget(active)?active:null;
                        var victim=persistent??(danger&&attack!=null&&ZeroDestroyTarget(attack)?attack:null);
                        if(victim!=null&&!(victim.HasType(CardType.Fusion)&&Enemy.Graveyard.Any(PublicDestructionReplacement)))
                        {
                            var a=new ReactionPlan{Offer=offer,Target=victim,Survival=danger&&victim==attack?1:0,
                                StopEffect=persistent!=null?1:0,DenyMaterial=1,PreserveEngine=1};
                            if(ProvesReaction(a,best))best=a;
                        }
                    }
                    var target=hostile&&Threat(active)&&active.Location==CardLocation.MonsterZone?active:
                        danger?attack:null;
                    if(target==null||PendingNegation(target)||!Threat(target))continue;
                    bool stop=hostile&&target==active;
                    bool defend=danger&&target==attack;
                    bool lethal=defend&&Bot.BattlingMonster==null&&target.GetAttackPower()>=Bot.LifePoints;
                    if(c.IsCode(CardId.Crown)&&CompatibleRemoval(target,RemovalMethod.Negate,false,false))
                    {
                        var a=new ReactionPlan{Offer=offer,Target=target,Survival=lethal?1:0,StopEffect=stop?1:0,
                            DenyMaterial=defend?1:0,PreserveEngine=1};
                        if(ProvesReaction(a,best))best=a;
                    }
                    if(c.IsCode(CardId.WidowAnchor)&&Open&&CanAnchor(target))
                    {
                        foreach(bool steal in new[]{false,true})
                        {
                            if(steal&&!ShouldTakeAnchor(target)||!steal&&!stop)continue;
                            var a=new ReactionPlan{Offer=offer,Target=target,Steal=steal,Survival=lethal&&steal?1:0,
                                StopEffect=stop?1:0,DenyMaterial=steal?1:0,PreserveEngine=1};
                            if(ProvesReaction(a,best))best=a;
                        }
                    }
                    if(c.IsCode(CardId.Droplet)&&CompatibleRemoval(target,RemovalMethod.Negate,false,false)&&!GraveRedirect(false))
                    {
                        foreach(var cost in Bot.Hand.Concat(Bot.GetSpells()).Concat(Bot.GetMonsters()).Where(k=>
                            k!=null&&k!=c&&!k.IsCode(CardId.Token)&&!CannotReachGrave(k)))
                        {
                            bool engine=cost.IsCode(CardId.Engage,CardId.Linkage,CardId.Raye,CardId.Roze,CardId.Zero)||
                                cost.Location==CardLocation.MonsterZone;
                            bool preventsLethal=lethal&&target.GetAttackPower()/2<Bot.LifePoints;
                            if(!stop&&!preventsLethal&&!defend)continue;
                            var a=new ReactionPlan{Offer=offer,Target=target,Cost=cost,Survival=preventsLethal?1:0,
                                StopEffect=stop?1:0,DenyMaterial=0,PreserveEngine=engine?0:1};
                            if(ProvesReaction(a,best))best=a;
                        }
                    }
                }
                reactionPlan=best.Offer==null?null:best;
                Audit("opponent-goal immediate legal responses="+reactionOffers.Count+
                    " selected="+(reactionPlan==null?"pass-to-other-effects":AuditCard(reactionPlan.Offer.Card))+
                    " horizon=current-prompt; future engine responses not simulated");
            }
            var plan=reactionPlan;
            if(plan==null||Card!=plan.Offer.Card||ActivateDescription!=plan.Offer.Description)return false;
            return EvaluateOffer(ExecutorType.Activate,Card.Id,()=>{
                if(Card.IsCode(CardId.Crossout)){pendingCrossoutLink=Duel.CurrentChainInfo.Count;announceId=plan.Target.Id;}
                else if(Card.IsCode(CardId.Crown))pendingCrown=plan.Target;
                else if(Card.IsCode(CardId.WidowAnchor)){pendingAnchor=plan.Target;stealAnchor=plan.Steal;}
                else if(Card.IsCode(CardId.Droplet)){pendingDropletTarget=plan.Target;plannedDropletCount=1;plannedReactionCost=plan.Cost;}
                else if(Card.IsCode(CardId.Fallen))return PlanFallenReaction(plan.Target);
                else if(Card.IsCode(CardId.Zero)){plannedSplitTarget=plan.Target;plannedSplitDecision=true;plannedSplitSelf=0;plannedClearRoze=false;}
                return true;
            });
        }
        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            ResetReaction();reactionPrompt=true;
            if (liveLua)
            {
                foreach (var link in Duel.CurrentChainInfo.Where(x => x.ActivatePlayer == 1))
                    ForecastImpact(link);
            }
            chainPromptMain=Duel.MainPhase;observedChainOffers.Clear();InvalidateRoute();
            Audit("chain legal candidates="+string.Join(",",cards.Select(AuditCard)));
        }
        public override bool OnPreActivate(ClientCard card)
        {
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
            if(type==ExecutorType.Activate)
            {
                if(DefaultCheckWhetherCardIdIsNegated(c.Id))return "negated-card";
                if(c.Location==CardLocation.SpellZone&&infiniteImpermanenceNegatedColumns.Contains(c.Sequence))return "negated-column";
                if(c.IsCode(CardId.PotOfDesires)&&routeInitialState!=null&&
                    (HasIndependentStarter(routeInitialState)||CountRecovery(routeInitialState,true)>0))return "preserve-deck-with-engine";
                if(c.IsCode(CardId.Camellia)&&c.Location==CardLocation.MonsterZone&&desc==StringId(c.Id,0)&&Spells>=4)return "mill-condition";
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
            try
            {
                var routes=MainRoutes();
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
            if(accepted){RememberWin(choice);pendingSearchRoute=null;plannedZeroSearch=null;plannedKagariSearch=null;
                if(choice.Next==CardId.Zero || choice.Type==ExecutorType.SpSummon&&choice.Id==CardId.Zero)plannedZeroSearch=choice.Search!=0;
                if(choice.Next==CardId.Kagari || choice.Type==ExecutorType.SpSummon&&choice.Id==CardId.Kagari)plannedKagariSearch=choice.Search!=0;}
            if(accepted && choice.Search!=0)
            {
                pendingSearchRoute=choice;
                pendingSearchSource=choice.Id==CardId.Engage||choice.Id==CardId.Rota?choice.Id:
                    choice.Next!=0?choice.Next:choice.Id;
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
                if(ecclesiaUsed||Card.Location!=CardLocation.Grave||!Bot.HasInGraveyard(CardId.Albion)||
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
                plannedOption=StringId(CardId.Talent,a.Mode-1);
                plannedControlTarget=a.Target>=0?routeEnemies[a.Target].Card:null;return true;
            }
            if(a.Id==CardId.Fallen && a.Mode==2)
            {
                if(fallenSpent || !Bot.Graveyard.Concat(Bot.GetMonsters().Where(c=>c.IsFaceup()))
                    .Any(c=>c.IsMonster()&&c.HasSetcode(0x1d7)) || !Bot.HasInGraveyard(a.Search))return false;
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
                if(Card.Location==CardLocation.Grave)return false;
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
            // The expensive, imperfect model is advisory. One snapshot per
            // own Main Phase; actual card prompts are evaluated separately.
            // It cannot alter any selection or activation through this path.
            if(Main && Quiet && (auditedPhaseTurn!=Duel.Turn || auditedPhase!=(int)Duel.Phase))
            {
                auditedPhaseTurn=Duel.Turn;auditedPhase=(int)Duel.Phase;
                try { AuditAdvisory(a.Number); }
                catch(Exception ex){Audit("advisory unavailable "+ex.GetType().Name);}
            }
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
        private void AuditAdvisory(int number)
        {
            // NormalAce has already reserved the summon in its handler; avoid
            // comparing that mutated state against a pre-action snapshot.
            if(pendingDecision!=null && pendingDecision.Action==ExecutorType.Summon.ToString())
            {Audit("#"+number+" advisory deferred: normal summon reserved");auditedPhase=-1;return;}
            var routes=MainRoutes();
            if(routes.Count==0){Audit("#"+number+" advisory none: unsupported state, lethal path or no improvement");return;}
            foreach(var a in routes)
                Audit("#"+number+" advisory "+a.Label+" search="+a.Search+" next="+a.Next+
                    " target="+a.Target+" success="+a.SuccessOutcome.ToString("F1")+" failure="+a.FailureOutcome.ToString("F1")+
                    " proof="+a.Outcome.ToString("F1")+" path="+a.BestPath+" responsePath="+a.FailurePath);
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
            public int Attack, ReturnAttack, BattleBoost;
            public bool ReturningRule, GraveDirectAttack, UnknownEffect, QuickRemoval, LeaveTrigger, QuickFusion, QuickReplacement, GroupSummonLock;
            public Departure LeaveEvents;
            public bool Recurring, TrapCounter, SearchLock, AlbazFusion, Fusion, BrandedKing;
            public bool Monster, Counter, MonsterCounter, SharedCounter, DestroySpell, DestroyMonster, DestroyNonTarget, BanishMonster, BounceSpell, NegateSpell, Anchor, Control, RedirectAll, RedirectMonster;
        }
        private sealed class RouteState
        {
            public Dictionary<int,int> H = new Dictionary<int,int>(), D = new Dictionary<int,int>(),
                G = new Dictionary<int,int>(), E = new Dictionary<int,int>(),
                B = new Dictionary<int,int>(), L = new Dictionary<int,int>();
            public List<int> Bodies = new List<int>();
            public Dictionary<int,int> BodyBonus = new Dictionary<int,int>();
            // Keep real MMZ/EMZ placement even when it differs from the usual card-type placement.
            public Dictionary<int,bool> MainZoneOverrides = new Dictionary<int,bool>();
            public Dictionary<int,int> ZoneByBody=new Dictionary<int,int>();
            public int Removed, Muted, Protected, Counters, MonsterCounters, Spells, LP, Mask, DrawCredit, Steps;
            public int Temporary, EnemyDraws, RemovalSpent, ZekeBoost, RecycleSpent, HandCountersSpent, HalfAttack, AnchorMuted;
            public bool OpeningAvailable, MaxxActive, PublicMaxxSpent, PublicDrollSpent;
            public int SummonEvents, PendingEnemyTrigger;
            public bool SpentProtectedFuel, KagariRecovered;
            public HashSet<int> ProtectedSpent=new HashSet<int>();
            public bool TyphonLocked, TyphonActive, TyphonUsed;
            public int TyphonOverlay, TyphonOwnMaterial;
            public HashSet<int> DisabledBodies=new HashSet<int>(), FaceDownBodies=new HashSet<int>(), DefenseBodies=new HashSet<int>();
            public bool ZekeUsed, RozeHandUsed, CamelliaMillUsed, TalentUsed, EcclesiaUsed, LemnisgateUsed;
            public bool RayeReviveUsed,RozeGraveUsed,PendingRayeRevive,PendingRozeHand,PendingRozeGrave;
            public int DeckRemaining, EnemyHand, EnemyRecursion;
            public bool EnemyMainEffect, LingeringSearchLock;
            public string Path="";
            public bool Normal, Split, Tag, Fallen, Droplet, Crown, Lock, Vision, Desires, CanDraw, CanSearch, RayeGY;
            public RouteState Copy()
            {
                var n = (RouteState)MemberwiseClone();
                n.H = new Dictionary<int,int>(H); n.D = new Dictionary<int,int>(D);
                n.G = new Dictionary<int,int>(G); n.E = new Dictionary<int,int>(E);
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
            public bool GuideContinuation, RetainedWitness, BattleFuel;
            public List<BfsNode> WitnessOutcomes;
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
        // Opponent-turn forecast: the shared Zero HOPT resets at turn change.
        // The extra zone occupied by Zero does not count toward the two MMZs.
        private static bool RouteZeroReadyNextTurn(RouteState n)
        {
            return n.Bodies.Contains(CardId.Zero)&&!n.DisabledBodies.Contains(CardId.Zero)&&
                n.Bodies.Count(id=>RouteMainBody(n,id))<=3&&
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
            bool split=RouteZeroReadyNextTurn(n)&&!RouteRedirect(n,true)&&!RouteGroupSummonBlocked(n);
            if(!split)return 0;
            // Game8 Engage opening: two spent links + Zero + three spells
            // allow two bounces after the split. A set card, not a hand card,
            // is required. This is a resource witness, not guaranteed resolution.
            int pairs=Math.Max(RouteLemnisgatePairs(n,false),RouteLemnisgatePairs(n,true));
            return N(n.B,CardId.Lemnisgate)>0&&pairs>=2?1+Math.Min(2,pairs*2/3):1;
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
        private bool RouteEffectAvailable(RouteState n,int id)
        {
            return RouteHas(n,id)&&!DefaultCheckWhetherCardIdIsNegated(id)&&(!RouteSpell(id)||!RouteSpellActivationBlocked(n));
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
            return !n.TyphonLocked && i >= 0 && N(n.E,id) > 0 && (n.Mask & (1 << i)) == 0 &&
                (!n.Lock || id != CardId.Azalea);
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
            int scriptId = x.ActivateId;
            if (liveLua && !scriptSources.ContainsKey("c" + scriptId + ".lua") &&
                YGOSharp.OCGWrapper.NamedCard.IsAltartAlias(scriptId, x.ActivateAlias))
                scriptId = x.ActivateAlias;
            var p = Profile(scriptId);
            var exact=p.Effects.Where(e=>e.Description>=0 &&
                (x.ActivateDescription == StringId(x.ActivateId, e.Description) ||
                 x.ActivateDescription == StringId(scriptId, e.Description))).ToList();
            // Description zero alone does not distinguish a card activation
            // from a later effect in the same zone. Bind the transition to one link.
            if (liveLua && x.ActivatePlayer == 1 && x.ActivateLocation == CardLocation.SpellZone &&
                (x.ActivateDescription == 0 || x.ActivateDescription == -1) &&
                openingLinks.Contains(Duel.CurrentChainInfo.IndexOf(x) + 1))
                return p.Effects.Where(e => e.Type.Contains("EFFECT_TYPE_ACTIVATE")).ToList();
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
        // Parse the configured script on demand. Cache its syntax, never the response.
        private readonly bool liveLua = Environment.GetEnvironmentVariable("SKYSTRIKER_LIVE_LUA") == "1";

        [Flags]
        private enum BoardChange
        {
            Unknown = 0, Gain = 1, Recover = 2, Develop = 4, LoseField = 8,
            Disable = 16, StopLink = 32, Attribute = 64, Damage = 128,
            DeferredDraw = 256, LoadGrave = 512, LoseHand = 1024,
            SetFromDeck = 2048, LockTarget = 4096
        }

        private readonly Dictionary<ChainInfo, BoardChange> forecasts = new Dictionary<ChainInfo, BoardChange>();
        private readonly Dictionary<ChainInfo, BoardChange> observations = new Dictionary<ChainInfo, BoardChange>();
        private readonly HashSet<int> openingLinks = new HashSet<int>();
        private ClientCard openingSpell;

        private static bool FieldZone(CardLocation zone)
        {
            return zone == CardLocation.MonsterZone || zone == CardLocation.SpellZone;
        }

        private static bool ExposesZone(string body, string zone)
        {
            // In a matching group the second location mask is relative to tp.
            return Regex.IsMatch(body, @"\btp,(?:0|LOCATION_\w+(?:[+|]LOCATION_\w+)*),(?:(?:LOCATION_\w+)[+|])*(?:LOCATION_ONFIELD|LOCATION_" + zone + @")\b");
        }

        // Follow simple straight-line bindings backwards from the argument of a
        // movement call. Another group in the same operation can be unrelated.
        private static string MovementSource(string script, Match call)
        {
            string value = call.Groups[2].Value;
            string preceding = script.Substring(0, call.Index);
            for (int depth = 0; depth < 5 && Regex.IsMatch(value, @"^\w+$"); depth++)
            {
                var binding = Regex.Match(preceding, @"(?m)^[ \t]*(?:local[ \t]+)?" +
                    Regex.Escape(value) + @"[ \t]*=[ \t]*([^=\r\n;]+)", RegexOptions.RightToLeft);
                if (!binding.Success) return "";
                string expression = Regex.Replace(binding.Groups[1].Value, @"\s+", "");
                var derived = Regex.Match(expression, @"^(\w+):(?:GetFirst|Select|RandomSelect)\(");
                if (!derived.Success) return expression;
                value = derived.Groups[1].Value;
                preceding = preceding.Substring(0, binding.Index);
            }
            return value;
        }

        private BoardChange MovementRisk(ChainInfo link, string script)
        {
            BoardChange risk = BoardChange.Unknown;
            // Follow the actual group being set. A different group in this
            // operation can be returned to the deck or sent to the grave.
            foreach (Match call in Regex.Matches(script, @"\bDuel\.(SSet)\s*\(\s*tp\s*,\s*(\w+)\s*[,)]"))
            {
                if (MovementSource(script, call).Contains(",tp,LOCATION_DECK,0,") &&
                    Enemy.SpellZone.Take(5).Any(zone => zone == null))
                    risk |= BoardChange.SetFromDeck;
            }
            foreach (Match call in Regex.Matches(script,
                @"\bDuel\.(Remove|Destroy|SendtoDeck|SendtoGrave|GetControl|SendtoHand)\s*\(\s*(e:GetHandler\(\)|Duel\.GetFirstTarget\(\)|\w+)\s*[,)]"))
            {
                string method = call.Groups[1].Value;
                string source = MovementSource(script, call);
                bool selected = source.StartsWith("Duel.GetFirstTarget(") || source.Contains("CHAININFO_TARGET_CARDS");
                if (selected && link.Targets.Any(t => t.Controller == 0 && FieldZone(t.Location)))
                    risk |= BoardChange.LoseField;
                if (call.Groups[2].Value == "eg" && script.Contains("Duel.NegateActivation(ev)"))
                {
                    int index = Duel.CurrentChainInfo.IndexOf(link);
                    if (index > 0 && Duel.CurrentChainInfo[index - 1].ActivatePlayer == 0 &&
                        FieldZone(Duel.CurrentChainInfo[index - 1].RelatedCard.Location)) risk |= BoardChange.LoseField;
                }
                if (Bot.GetMonsters().Count > 0 && ExposesZone(source, "MZONE") ||
                    Bot.GetSpells().Count > 0 && ExposesZone(source, "SZONE")) risk |= BoardChange.LoseField;
                if (Bot.Hand.Count > 0 && source.Contains(",tp,0,LOCATION_HAND,")) risk |= BoardChange.LoseHand;
                var locations = Regex.Match(source, @",tp,(LOCATION_\w+(?:[+|]LOCATION_\w+)*),0,");
                string mask = locations.Groups[1].Value;
                if (method == "SendtoGrave" && mask == "LOCATION_DECK") risk |= BoardChange.LoadGrave;
                if (method != "SendtoHand" ||
                    !Regex.IsMatch(script.Substring(call.Index + call.Length), @"^\s*(?:nil|tp)\s*,")) continue;
                if (mask.Contains("LOCATION_DECK")) risk |= BoardChange.Gain;
                if (mask.Contains("LOCATION_GRAVE") || mask.Contains("LOCATION_EXTRA") || mask.Contains("LOCATION_REMOVED") ||
                    selected && link.Targets.Any(t => t.Controller == 1 && RecoveryZone(t.Location)) ||
                    source == "e:GetHandler()" && RecoveryZone(link.ActivateLocation)) risk |= BoardChange.Recover;
            }
            return risk;
        }

        private static bool RecoveryZone(CardLocation location)
        {
            return location == CardLocation.Grave || location == CardLocation.Extra || location == CardLocation.Removed;
        }

        private BoardChange ReadOperation(ChainInfo link, LuaEffect effect)
        {
            // Only inspect the registered operation. Costs have already been paid.
            string op = Regex.Replace(effect.Operation, @"\s+", "");
            string target = Regex.Replace(effect.Target, @"\s+", "");
            string body = target + " " + op;
            BoardChange change = MovementRisk(link, effect.Operation);
            if (effect.DeferredDraw) change |= BoardChange.DeferredDraw;
            bool usesTargets = op.Contains("Duel.GetFirstTarget(") || op.Contains("CHAININFO_TARGET_CARDS");
            bool aimed = usesTargets && link.Targets.Any(t => t.Controller == 0 && FieldZone(t.Location));
            if (aimed && op.Contains(":SetCardTarget("))
            {
                if (op.Contains("EFFECT_CANNOT_TRIGGER")) change |= BoardChange.LockTarget;
                if (target.Contains("CATEGORY_DISABLE") && link.Targets.Any(t =>
                    t.Controller == 0 && t.Location == CardLocation.MonsterZone && t.IsFaceup() && !t.IsDisabled()))
                    change |= BoardChange.Disable;
            }
            bool exposed = aimed || (Bot.GetMonsters().Count > 0 && ExposesZone(body, "MZONE")) ||
                (Bot.GetSpells().Count > 0 && ExposesZone(body, "SZONE"));
            bool returns = op.Contains("Duel.SendtoHand(");
            bool moves = Regex.IsMatch(op, @"Duel\.(?:Remove|Destroy|SendtoDeck|SendtoGrave|GetControl)\(");
            if (exposed && op.Contains("EFFECT_DISABLE")) change |= BoardChange.Disable;
            if (Regex.IsMatch(op, @"Duel\.(?:NegateActivation|NegateEffect|ChangeChainOperation)\(ev[,)]"))
            {
                int index = Duel.CurrentChainInfo.IndexOf(link);
                if (index > 0 && Duel.CurrentChainInfo[index - 1].ActivatePlayer == 0) change |= BoardChange.StopLink;
            }
            if (op.Contains("Duel.Damage(1-tp,")) change |= BoardChange.Damage;
            if (Regex.IsMatch(op, @"Duel\.SpecialSummon(?:Step)?\([^,]+,[^,]+,tp,tp,|Duel\.(?:Synchro|Xyz|Link)Summon\(tp,"))
                change |= BoardChange.Develop;
            if (op.Contains("Duel.Draw(tp,") || (op.Contains("Duel.Draw(") && target.Contains("CATEGORY_DRAW,nil,0,tp,")))
                change |= BoardChange.Gain;
            if (change == BoardChange.Unknown && !moves && !returns && op.Contains("EFFECT_CHANGE_ATTRIBUTE"))
                change = BoardChange.Attribute;
            return change;
        }

        private BoardChange ForecastImpact(ChainInfo link)
        {
            var matches = ChainKnowledge(link);
            BoardChange change = BoardChange.Unknown;
            if (matches.Count > 0)
            {
                change = ReadOperation(link, matches[0]);
                for (int i = 1; i < matches.Count; i++) change &= ReadOperation(link, matches[i]);
            }
            BoardChange previous;
            if (!forecasts.TryGetValue(link, out previous) || previous != change)
                Audit("live forecast card=" + link.ActivateId + " desc=" + link.ActivateDescription +
                    " matches=" + matches.Count + " possible=" + change);
            forecasts[link] = change;
            return change;
        }

        private bool LiveResponse(ChainInfo link)
        {
            BoardChange change = ForecastImpact(link);
            bool urgent = (change & (BoardChange.LoseField | BoardChange.Disable | BoardChange.StopLink | BoardChange.Damage)) != 0;
            urgent |= (change & (BoardChange.LoseHand | BoardChange.LockTarget)) != 0;
            bool extend = (change & (BoardChange.Develop | BoardChange.Gain | BoardChange.LoadGrave |
                BoardChange.SetFromDeck)) != 0;
            bool futureDraw = (change & BoardChange.DeferredDraw) != 0 && Own && Duel.Phase <= DuelPhase.Main2;
            bool recovery = (change & BoardChange.Recover) != 0;
            // On their turn a recovered card can be played immediately. During
            // our push preserve interaction for a direct threat or a new body.
            bool respond = urgent || extend || futureDraw || (recovery && !Own && Enemy.Hand.Count <= 1);
            if (change == BoardChange.Unknown)
                respond = link.Targets.Any(t => t.Controller == 0);
            Audit("live response card=" + link.ActivateId + " possible=" + change + " interrupt=" + respond);
            return respond;
        }

        private void ObserveMovement(int from, CardLocation source, int to, CardLocation destination)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 1) return;
            BoardChange seen;
            observations.TryGetValue(link, out seen);
            if (from == 0 && source == CardLocation.Hand && destination != CardLocation.Hand) seen |= BoardChange.LoseHand;
            if (from == 1 && source == CardLocation.Deck && to == 1 && destination == CardLocation.Grave)
                seen |= BoardChange.LoadGrave;
            if (from == 0 && FieldZone(source) && (to != 0 || !FieldZone(destination))) seen |= BoardChange.LoseField;
            if (to == 1 && destination == CardLocation.MonsterZone &&
                (from != 1 || source != CardLocation.MonsterZone)) seen |= BoardChange.Develop;
            if (to == 1 && destination == CardLocation.Hand && from == 1)
            {
                if (source == CardLocation.Deck) seen |= BoardChange.Gain;
                if (source == CardLocation.Grave || source == CardLocation.Extra || source == CardLocation.Removed)
                    seen |= BoardChange.Recover;
            }
            observations[link] = seen;
        }

        private void CheckResolution(int index)
        {
            if (index < 1 || index > Duel.CurrentChainInfo.Count) return;
            var link = Duel.CurrentChainInfo[index - 1];
            if (link.ActivatePlayer != 1) return;
            BoardChange expected, seen;
            bool evaluated = forecasts.TryGetValue(link, out expected);
            observations.TryGetValue(link, out seen);
            Audit("live result link=" + index + " card=" + link.ActivateId + " negated=" +
                Duel.NegatedChainIndexList.Contains(index) + " possible=" + (evaluated ? expected.ToString() : "Unassessed") +
                " movement=" + seen);
            observations.Remove(link);
            forecasts.Remove(link);
        }

        private bool MeaningfulHostileEffect(ClientCard c)
        {
            var x=PendingHostileEffect(c);
            if(x==null)return false;
            if (liveLua) return LiveResponse(x);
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
        private RouteState RouteSnapshot()
        {
            // Current public zone geometry is known. Future linked-zone arrows
            // still are not projected: native offers remain authoritative.
            // ID-keyed state cannot distinguish two same-name bodies with
            // incompatible position/disable/zone flags; decline that snapshot.
            if (!Main || Bot.GetMonsters().Any(c=>!c.IsFaceup()&&!c.IsCode(CardId.Raye,CardId.Roze)) ||
                Bot.GetMonsterCount()>3 || Bot.GetMonsters().Where(c=>!borrowedMonsters.Contains(c))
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
                if(KnownCounterTrap(c)){e.Counter=true;e.TrapCounter=true;int publicId;e.BrandedKing=knownEnemySets.TryGetValue(c,out publicId)&&publicId==19271881;if(e.BrandedKing)e.MonsterCounter=true;}
                routeEnemies.Add(e);
            }
            CaptureControlThreats();
            routePublicDroll=KnownPublicHandIds().Contains(CardId.DrollLockBird)&&!observedEnemyHandEffects.Contains(CardId.DrollLockBird)&&!DefaultCheckWhetherCardIdIsNegated(CardId.DrollLockBird);
            routePublicMaxx=KnownPublicHandIds().Contains(CardId.MaxxC)&&!observedEnemyHandEffects.Contains(CardId.MaxxC)&&!DefaultCheckWhetherCardIdIsNegated(CardId.MaxxC);
            routeHandCounters=KnownPublicHandIds().Where(id=>id==19096726||id==CardId.AshBlossom||id==CardId.GhostBelle)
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
                TyphonOverlay=typhon==null?0:typhon.Overlays.Count,KagariRecovered=kagariRecoveryResolved,
                Fallen = !fallenSpent, Droplet = !routeDropletUsed, Crown = !routeCrownUsed, Lock = linkageLock, Vision = !visionUsed,
                Desires = !desiresUsed, Spells = Spells, LP = Enemy.LifePoints,
                CanDraw = DefaultCheckWhetherBotCanDraw(), CanSearch = DefaultCheckWhetherBotCanSearch(),
                RayeGY = Bot.HasInGraveyard(CardId.Raye), ZekeUsed=zekeBoostUsed,
                RozeHandUsed=rozeHandSpent,RayeReviveUsed=rayeReviveSpent,RozeGraveUsed=rozeGraveSpent,CamelliaMillUsed=camelliaMillUsed,TalentUsed=talentUsed,EcclesiaUsed=ecclesiaUsed,LemnisgateUsed=lemnisgateUsed,
                DeckRemaining=Bot.Deck.Count,EnemyHand=Enemy.Hand.Count,EnemyMainEffect=enemyMainEffect,
                EnemyRecursion=Enemy.Graveyard.Count(c=>PublicRecursion(c)),
                OpeningAvailable=Enemy.Graveyard.Any(PublicDestructionReplacement),MaxxActive=enemyMaxxActive,EnemyDraws=actualMaxxDraws,
                ZekeBoost=Bot.GetMonsters().Where(c=>c.IsCode(CardId.Zeke)).Select(c=>Math.Max(0,c.Attack-1500)).DefaultIfEmpty(0).Max() };
            n.LingeringSearchLock=DefaultHasLingeringSearchLock()||Bot.GetMonsters().Concat(Bot.GetSpells()).Any(RouteSearchLock)||
                !n.CanSearch&&!routeEnemies.Any(e=>e.SearchLock);
            foreach(var c in Bot.Hand) Change(n.H,c.Id,1);
            foreach(var c in Bot.Graveyard) Change(n.G,c.Id,1);
            foreach(var c in Bot.ExtraDeck) Change(n.E,c.Id,1);
            foreach(var c in Bot.GetSpells())
            {
                Change(n.B,c.Id,1);
                if ((!RouteQuick(c.Id)||!setThisTurn.Contains(c)) && !c.IsDisabled() && !infiniteImpermanenceNegatedColumns.Contains(c.Sequence)) Change(n.L,c.Id,1);
            }
            foreach(var c in Bot.GetMonsters())
            {
                int borrowed=routeEnemies.FindIndex(e=>e.Card==c);
                if(borrowed>=0 && borrowedMonsters.Contains(c))
                {
                    n.Bodies.Add(-borrowed-1);n.Removed|=1<<borrowed;n.Temporary|=1<<borrowed;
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
            for(int i=0;i<routeEnemies.Count;i++)
            { if(RouteLive(n,i)&&routeEnemies[i].Counter)n.Counters|=1<<i; if(RouteLive(n,i)&&routeEnemies[i].MonsterCounter)n.MonsterCounters|=1<<i; }
            // Unknown replacement rules must not be assumed away.
            if(RouteRedirect(n,false)!=GraveRedirect(false)||RouteRedirect(n,true)!=GraveRedirect(true))return null;
            routeInitialState=n.Copy();
            return n;
        }
        private void RouteToGrave(RouteState n,int id,bool monster)
        {
            if(id<0){RecordDeparture(n,-id-1,Departure.Leave|(RouteRedirect(n,true)?Departure.Banish:Departure.Grave));n.Temporary&=~(1<<(-id-1));n.AnchorMuted&=~(1<<(-id-1));RouteForgetBody(n,id);return;} // borrowed material goes to owner's GY
            if(monster)RouteForgetBody(n,id);
            if (RouteRedirect(n,monster)) return;
            if (id == CardId.Token) return;
            Change(n.G,id,1);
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
        private bool routePublicDroll,routePublicMaxx;
        private bool RouteHandCounterLive(RouteState n,int i)
        {
            return (n.HandCountersSpent&(1<<i))==0&&
                (routeHandCounters[i]!=19096726||!RouteRedirect(n,true)&&routeEnemies.Where((e,j)=>RouteLive(n,j)).Any(e=>e.AlbazFusion));
        }
        private void AddHandCounterFailures(RouteChoice a,RouteState paid,bool monster,bool deck,bool grave)
        {
            for(int i=0;i<routeHandCounters.Count;i++)
            {
                int id=routeHandCounters[i];if(!RouteHandCounterLive(paid,i))continue;
                bool applies=id==19096726?monster:id==CardId.AshBlossom?deck:id==CardId.GhostBelle&&grave;
                if(!applies||DefaultCheckWhetherCardIdIsNegated(id))continue;
                var fail=paid.Copy();fail.HandCountersSpent|=1<<i;fail.EnemyHand=Math.Max(0,fail.EnemyHand-1);
                a.AddFailure(fail);
            }
        }
        private static void RouteSpecialSummon(RouteState n)
        {
            n.SummonEvents++;
            if(n.MaxxActive){n.EnemyDraws++;n.EnemyHand++;}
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
            if(zone>=0){n.ZoneByBody[id]=zone;RouteRememberZone(n,id,zone<5);}
            RouteRozeSummonWindow(n,id);
            RouteSpecialSummon(n);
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
        private IEnumerable<int[]> RouteMaterials(RouteState n,int id)
        {
            if(!RouteReady(n,id)||RootLinkUnavailable(n,id))yield break;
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
            for(int count=1;count<=Math.Min(targets.Length,legal.Length);count++)
                foreach(var costs in DropletCostGroups(legal,0,count))
                    foreach(var set in RouteSubsets(targets,0,count).Where(x=>x.Length==count))
                    {
                        if(SearchExpired(RouteExpandMs)&&count>1)yield break;
                        var a=SpellRoute(n,CardId.Droplet,set[0],costs[0].Id,false,costs);
                        a.DropletTargets=set;a.Success.Droplet=false;
                        foreach(var f in a.Failures())f.Droplet=false;
                        foreach(int i in set){RouteRemove(a.Success,i,true,false);a.Success.HalfAttack|=1<<i;}
                        yield return a;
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
        private void AddMonsterFailures(RouteChoice a,RouteState paid)
        {
            for(int i=0;i<routeEnemies.Count;i++)
            {
                int bit=1<<i;
                if(routeEnemies[i].Card.IsCode(84330567))continue; // only effects that include Special Summoning
                if((paid.MonsterCounters&bit)==0||!PublicCounterCondition(paid,i))continue;
                var f=paid.Copy();f.MonsterCounters&=~bit;
                if(routeEnemies[i].SharedCounter||routeEnemies[i].BrandedKing)f.Counters&=~bit;
                a.AddFailure(f);
            }
            if(a.Type==ExecutorType.Activate&&(a.Id==CardId.Raye||a.Id==CardId.Zero||a.Id==CardId.Roze))
                AddSpecialSummonEffectFailures(a,paid);
            AddHandCounterFailures(a,paid,true,a.Id==CardId.Zero||a.Id==CardId.Camellia,a.Id==CardId.Zero||a.Id==CardId.Ecclesia);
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
                    q.Normal=q.Split=q.Tag=false;q.Steps++;RouteSpecialSummon(q);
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
                    if(n.B.Count==0&&RouteEffectAvailable(n,CardId.Linkage)&&n.Bodies.Count==0&&RouteOpen(n)&&
                        (id!=CardId.Linkage||N(n.H,id)>1))continue; // existing fuel edge
                    var q=n.Copy();Change(q.H,id,-1);Change(q.B,id,1);
                    if(!RouteQuick(id))Change(q.L,id,1);q.Steps++;
                    yield return new RouteChoice{Type=ExecutorType.SpellSet,Id=id,Success=q,Label="set "+id};
                }
            if(n.Normal&&n.Bodies.Count<2)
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
            if(id!=CardId.Roze&&id!=CardId.Token&&RouteSkyBody(id)&&N(n.H,CardId.Roze)>0&&!n.RozeHandUsed)
                n.PendingRozeHand=true;
        }
        private IEnumerable<RouteChoice> RouteTriggerEdges(RouteState n)
        {
            if(n.TyphonLocked||n.Bodies.Count(id=>RouteMainBody(n,id))>=5)yield break;
            foreach(int mode in new[]{1,2,3})
            {
                int id=mode==1?CardId.Raye:CardId.Roze;
                bool grave=mode!=2;
                if(mode==1&&(!n.PendingRayeRevive||n.RayeReviveUsed)||
                    mode==2&&(!n.PendingRozeHand||n.RozeHandUsed)||
                    mode==3&&(!n.PendingRozeGrave||n.RozeGraveUsed))continue;
                if(N(grave?n.G:n.H,id)==0||DefaultCheckWhetherCardIdIsNegated(id))continue;
                var paid=n.Copy();paid.PendingRayeRevive=paid.PendingRozeHand=paid.PendingRozeGrave=false;
                if(mode==1)paid.RayeReviveUsed=true;
                if(mode==2)paid.RozeHandUsed=true;
                if(mode==3)paid.RozeGraveUsed=true;
                paid.Steps++;
                var q=paid.Copy();Change(grave?q.G:q.H,id,-1);RoutePlaceMain(q,id);q.Bodies.Add(id);
                if(id==CardId.Raye){q.RayeGY=N(q.G,id)>0;RouteRozeSummonWindow(q,id);}
                RouteSpecialSummon(q);
                var targets=new[]{-1}.Concat(mode==3?Enumerable.Range(0,routeEnemies.Count)
                    .Where(i=>RouteActive(q,i)&&routeEnemies[i].Monster&&routeEnemies[i].NegateSpell):Enumerable.Empty<int>());
                foreach(int target in targets)
                {
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=id,Source=grave?CardLocation.Grave:CardLocation.Hand,
                        Target=target,Mode=mode,Success=q.Copy(),Label="conditional pilot trigger "+mode};
                    if(target>=0)RouteRemove(a.Success,target,true,false);
                    AddMonsterFailures(a,paid);
                    if(grave)AddHandCounterFailures(a,paid,true,false,true);
                    yield return a;
                }
            }
        }
        private IEnumerable<RouteChoice> RouteEdges(RouteState n)
        {
            foreach(var a in RouteTriggerEdges(n))yield return a;
            // Optional triggers belong to the preceding event, not a later
            // unrelated action. Declining them expires the old window.
            var quiet=n;
            if(n.PendingRayeRevive||n.PendingRozeHand||n.PendingRozeGrave)
            {
                quiet=n.Copy();quiet.PendingRayeRevive=quiet.PendingRozeHand=quiet.PendingRozeGrave=false;
            }
            foreach(var a in RouteEdgesCore(quiet))yield return a;
        }
        private IEnumerable<RouteChoice> RouteEdgesCore(RouteState n)
        {
            bool open=RouteOpen(n);
            // c78397661.lua: the GY effect returns Ecclesia and a Level-8
            // Fusion (Albion in this deck) plus a targeted field card to deck.
            // All three must resolve; none is an activation cost.
            if(!n.EcclesiaUsed&&N(n.G,CardId.Ecclesia)>0&&N(n.G,CardId.Albion)>0&&
                !DefaultCheckWhetherCardIdIsNegated(CardId.Ecclesia))
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    var enemy=routeEnemies[i].Card;
                    if(!RouteLive(n,i)||!CompatibleRemoval(enemy,RemovalMethod.Bounce,true,true))continue;
                    var paid=n.Copy();paid.EcclesiaUsed=true;paid.Steps++;
                    var q=paid.Copy();
                    Change(q.G,CardId.Ecclesia,-1);Change(q.G,CardId.Albion,-1);
                    Change(q.E,CardId.Ecclesia,1);Change(q.E,CardId.Albion,1);
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Ecclesia,Source=CardLocation.Grave,
                        Target=i,Success=q,Label="Ecclesia recycle and bounce"};
                    RouteRemoveCore(q,i,false,false,Departure.Leave);AddMonsterFailures(a,paid);yield return a;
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
                foreach(var q in new[]{a.Success}.Concat(a.Failures())){q.Desires=false;q.DeckRemaining-=10;}
                // Unknown banished cards cannot be treated as guaranteed future searches.
                foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.D.Clear();
                a.Success.DrawCredit+=2;a.Success.DeckRemaining-=2;yield return a;
            }
            if(n.EnemyMainEffect && !n.TalentUsed && RouteEffectAvailable(n,CardId.Talent))
            {
                if(n.CanDraw&&n.DeckRemaining>=2)
                {
                    var a=SpellRoute(n,CardId.Talent);a.Mode=1;
                    AddHandCounterFailures(a,a.Success,false,true,false);
                    a.Success.DrawCredit+=2;a.Success.DeckRemaining-=2;
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.TalentUsed=true;yield return a;
                }
                for(int i=0;i<routeEnemies.Count;i++)
                    if(RouteLive(n,i)&&routeEnemies[i].Monster&&routeEnemies[i].Control&&(n.Protected&(1<<i))==0)
                    {
                        var a=SpellRoute(n,CardId.Talent,i);a.Mode=2;a.TakeControl=true;
                        foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.TalentUsed=true;
                        RouteRemoveCore(a.Success,i,false,false,Departure.None);a.Success.Temporary|=1<<i;RoutePlaceMain(a.Success,-i-1);a.Success.Bodies.Add(-i-1);
                        if(!routeEnemies[i].Card.IsAttack())a.Success.DefenseBodies.Add(-i-1);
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
                    var paid=n.Copy();paid.CamelliaMillUsed=true;paid.Steps++;AddMonsterFailures(a,paid);yield return a;
                }
            if(!n.TyphonLocked&&n.Fallen&&RouteEffectAvailable(n,CardId.Fallen)&&n.Bodies.Count<2&&routeFallenEnablers!=null&&
                routeFallenEnablers.Any(id=>N(n.G,id)>0||n.Bodies.Contains(id)))
                foreach(int id in new[]{CardId.Raye,CardId.Roze}.Where(id=>N(n.G,id)>0))
                {
                    var a=SpellRoute(n,CardId.Fallen);a.Mode=2;a.Search=id;
                    AddSpecialSummonEffectFailures(a,a.Success);
                    AddHandCounterFailures(a,a.Success,false,false,true);
                    foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.Fallen=false;
                    Change(a.Success.G,id,-1);RoutePlaceMain(a.Success,id);a.Success.Bodies.Add(id);a.Success.RayeGY=N(a.Success.G,CardId.Raye)>0;
                    RouteRozeSummonWindow(a.Success,id);RouteSpecialSummon(a.Success);yield return a;
                }
            if(!n.LemnisgateUsed && RouteEffectAvailable(n,CardId.Lemnisgate))
            {
                var monsters=n.G.Where(x=>RouteLinks.Contains(x.Key)||x.Key==CardId.Raye||x.Key==CardId.Roze)
                    .OrderBy(x=>RouteLinks.Contains(x.Key)?0:1).SelectMany(x=>Enumerable.Repeat(x.Key,x.Value)).ToArray();
                var spells=n.G.Where(x=>RouteSkySpell(x.Key)).OrderBy(x=>x.Key==CardId.Engage||x.Key==CardId.Linkage?1:0)
                    .SelectMany(x=>Enumerable.Repeat(x.Key,x.Value)).ToArray();
                var targets=Enumerable.Range(0,routeEnemies.Count).Where(i=>RouteLive(n,i)&&routeEnemies[i].BounceSpell).ToArray();
                for(int pairs=1;pairs<=monsters.Length&&pairs<=spells.Length;pairs++)
                {
                    var recycle=monsters.Take(pairs).Concat(spells.Take(pairs)).ToArray();
                    foreach(var bounce in RouteSubsets(targets,0,pairs*2/3))
                    {
                        var a=SpellRoute(n,CardId.Lemnisgate,bounce.Length==0?-1:bounce[0]);
                        a.Success.RecycleSpent+=recycle.Length;
                        a.Recycle=recycle;a.Bounce=bounce;
                        foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.LemnisgateUsed=true;
                        foreach(int id in recycle){Change(a.Success.G,id,-1);Change(RouteLinks.Contains(id)?a.Success.E:a.Success.D,id,1);if(!RouteLinks.Contains(id))a.Success.DeckRemaining++;if(RouteSkySpell(id))a.Success.Spells=Math.Max(0,a.Success.Spells-1);}
                        a.Success.RayeGY=N(a.Success.G,CardId.Raye)>0;
                        foreach(int t in a.Bounce)RouteRemoveCore(a.Success,t,false,false,Departure.Leave);
                        yield return a;
                    }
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
            if(n.B.Values.Sum()<5)
                foreach(int id in n.H.Keys.Where(id=>RouteQuick(id)&&id!=CardId.Vision&&id!=CardId.HornetDrones&&N(n.B,id)==0))
                {
                    var q=n.Copy();Change(q.H,id,-1);Change(q.B,id,1);q.Steps++;
                    yield return new RouteChoice{Type=ExecutorType.SpellSet,Id=id,Success=q,Label="set interaction "+id};
                }
            if(n.Normal && (n.Bodies.Count==0 || n.Bodies.Count==1 && n.Bodies[0]!=CardId.Zero))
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
                    if(n.CanDraw && n.Spells>=3 && a.Success.DeckRemaining>0){a.Success.DrawCredit++;a.Success.DeckRemaining--;}
                    yield return a;
                }
            if(n.CanSearch && RouteEffectAvailable(n,CardId.Rota))
                foreach(int id in new[]{CardId.Raye,CardId.Roze}.Where(x=>N(n.D,x)>0))
                {
                    var a=SpellRoute(n,CardId.Rota); a.Search=id; RouteTake(a.Success,id,false); yield return a;
                }
            if(!n.TyphonLocked&&open && n.Bodies.Count<2 && !n.Bodies.Contains(CardId.Zero) && RouteEffectAvailable(n,CardId.HornetDrones) &&
                (n.Bodies.Count==0 || RouteReady(n,CardId.Zero) || RouteReady(n,CardId.Zeke) ||
                 RouteReady(n,CardId.Camellia) || RouteReady(n,CardId.Azalea)))
            {
                var a=SpellRoute(n,CardId.HornetDrones); RoutePlaceMain(a.Success,CardId.Token);a.Success.Bodies.Add(CardId.Token);RouteSpecialSummon(a.Success); yield return a;
            }
            if(n.CanDraw && n.DeckRemaining>0 && RouteEffectAvailable(n,CardId.Upstart))
            {
                var a=SpellRoute(n,CardId.Upstart); a.Success.LP+=1000; a.Success.DrawCredit++;a.Success.DeckRemaining--; yield return a;
            }
            if(n.CanDraw && n.DeckRemaining>=2 && n.Vision && RouteEffectAvailable(n,CardId.Vision))
            {
                foreach(int cost in n.H.Keys.Where(x=>RouteQuick(x) && (x!=CardId.Vision||N(n.H,x)>1||N(n.L,x)>0)))
                {
                    var a=SpellRoute(n,CardId.Vision); a.Cost=cost;a.Success.Vision=false;
                    foreach(var f in a.Failures())f.Vision=false;
                    if(!CanSpendRouteCard(n,cost))RouteMarkProtected(a.Success,cost);
                     Change(a.Success.H,cost,-1); RouteToGrave(a.Success,cost,false);
                    a.Success.DrawCredit+=2;a.Success.DeckRemaining=Math.Max(0,a.Success.DeckRemaining-2);yield return a;
                }
            }
            // Unknown draws never create a known starter in the projection.
            if(open && n.Bodies.Count==0 && RouteEffectAvailable(n,CardId.Linkage) && n.B.Count==0)
                foreach(int id in n.H.Keys.Where(x=>RouteSpell(x) && (x!=CardId.Linkage||N(n.H,x)>1)))
                {
                    var q=n.Copy(); Change(q.H,id,-1); Change(q.B,id,1);if(!RouteQuick(id))Change(q.L,id,1);q.Steps++;
                    yield return new RouteChoice {Type=ExecutorType.SpellSet,Id=id,Success=q,BattleFuel=true,Label="fuel "+id};
                }
            if(open && RouteEffectAvailable(n,CardId.Linkage) && n.Bodies.Count<=1)
            {
                bool body=n.Bodies.Count==1;
                var fuels=body?n.Bodies.ToArray():n.B.Keys.Where(x=>x!=CardId.Linkage || N(n.B,x)>(N(n.L,x)>0?1:0)).ToArray();
                foreach(int fuel in fuels.Where(id=>id!=0 && !RouteRedirect(n,body)))
                    foreach(int id in RouteLinks.Where(x=>x!=CardId.Azalea && x!=CardId.Zeke && x!=CardId.Camellia && RouteReady(n,x)))
                    {
                        var a=SpellRoute(n,CardId.Linkage); a.Fuel=fuel; a.Next=id;
                        // Linkage sends as effect, not cost: failure keeps fuel.
                        if(body) {a.Success.Bodies.Clear();RouteForgetBody(a.Success,fuel);}
                        else {Change(a.Success.B,fuel,-1); if(N(a.Success.L,fuel)>0)Change(a.Success.L,fuel,-1);}
                        if(!body&&!CanSpendRouteCard(n,fuel)&&(HasIndependentStarter(n)||fuel==CardId.PotOfDesires&&n.H.Keys.Concat(n.B.Keys).Any(x=>x!=fuel&&x!=CardId.Linkage&&RouteSpell(x))))RouteMarkProtected(a.Success,fuel);
                         RouteToGrave(a.Success,fuel,body); a.Success.Lock=true;
                        int zone=RouteLinkZones(a.Success,true).DefaultIfEmpty(-1).First();if(zone<0)continue;
                        a.Zone=zone;RouteSummon(a.Success,id,zone);
                        if((N(a.Success.G,CardId.Raye)>0||a.Success.Bodies.Contains(CardId.Raye)) &&
                            (N(a.Success.G,CardId.Roze)+N(a.Success.G,CardId.Zero)>0||a.Success.Bodies.Contains(CardId.Roze)||a.Success.Bodies.Contains(CardId.Zero)))
                            a.Success.BodyBonus[id]=1000;
                        foreach(var branch in RouteAfterSummon(a,id)) yield return branch;
                    }
            }
            // Model Raye's tribute as a cost and Zero's shared search/split
            // allowance as one resource. A split only removes a card if that
            // destruction would actually be compatible.
            if(n.Tag && n.Bodies.Contains(CardId.Raye) && !n.FaceDownBodies.Contains(CardId.Raye) && !n.DisabledBodies.Contains(CardId.Raye)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Raye) && n.Bodies.All(x=>x>0 && RouteMainBody(n,x)))
                foreach(int id in RouteLinks.Where(x=>x!=CardId.Azalea && x!=CardId.Zeke && x!=CardId.Camellia && RouteReady(n,x)))
                {
                    var q=n.Copy();q.Tag=false;q.Bodies.Remove(CardId.Raye);
                    RouteToGrave(q,CardId.Raye,true);int zone=RouteLinkZones(q,true).DefaultIfEmpty(-1).First();if(zone<0)continue;
                    RouteSummon(q,id,zone);q.Steps++;
                    var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Raye,Next=id,Zone=zone,Success=q,Label="tag "+id};
                    var paid=n.Copy();paid.Tag=false;paid.Bodies.Remove(CardId.Raye);RouteToGrave(paid,CardId.Raye,true);paid.Steps++;
                    AddMonsterFailures(a,paid);
                    foreach(var branch in RouteAfterSummon(a,id))yield return branch;
                }
            if(n.Split && !RouteGroupSummonBlocked(n) && n.Bodies.Contains(CardId.Zero) && !n.DisabledBodies.Contains(CardId.Zero)&&!DefaultCheckWhetherCardIdIsNegated(CardId.Zero) &&
                n.Bodies.Count(id=>id!=CardId.Zero&&RouteMainBody(n,id))<=3 &&
                N(n.D,CardId.Raye)+N(n.G,CardId.Raye)>0 && N(n.D,CardId.Roze)+N(n.G,CardId.Roze)>0)
            {
                var paid=n.Copy();paid.Split=false;paid.Bodies.Remove(CardId.Zero);RouteToGrave(paid,CardId.Zero,true);paid.Steps++;
                // Preserve grave-first enumeration for existing guide witnesses,
                // but evaluate all four distinct legal Deck/GY source pairs.
                foreach(int sources in new[]{3,1,2,0})
                {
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
                    RouteRozeSummonWindow(q,CardId.Raye);RouteSpecialSummon(q);
                    var noDestroy=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,Success=q.Copy(),Label="split without destruction"};
                    AddMonsterFailures(noDestroy,paid);yield return noDestroy;
                    for(int i=0;i<routeEnemies.Count;i++)
                        if(RouteLive(q,i)&&(q.Protected&(1<<i))==0&&routeEnemies[i].DestroyNonTarget)
                        {
                            var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,Target=i,Success=q.Copy(),Label="split"};
                            RouteDestroy(a,i);AddMonsterFailures(a,paid);yield return a;
                        }
                    foreach(int sacrifice in q.Bodies.Where(id=>id>0).Distinct().Concat(q.B.Keys).Distinct())
                    {
                        var result=q.Copy();
                        if(result.Bodies.Contains(sacrifice)){result.Bodies.Remove(sacrifice);RouteToGrave(result,sacrifice,true);}
                        else{Change(result.B,sacrifice,-1);Change(result.L,sacrifice,-1);RouteToGrave(result,sacrifice,false);}
                        var a=new RouteChoice{Type=ExecutorType.Activate,Id=CardId.Zero,Source=CardLocation.MonsterZone,SplitSources=sources,SelfDestroy=sacrifice,Success=result,Label="split destroy own "+sacrifice};
                        AddMonsterFailures(a,paid);yield return a;
                    }
                }
            }
            foreach(int id in RouteLinks)
            foreach(var materials in RouteMaterials(n,id))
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
                        var b=new RouteChoice{Type=a.Type,Id=id,Materials=materials,Zone=a.Zone,Success=q.Copy(),Target=i,Label=a.Label};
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
                        foreach(var q in new[]{a.Success}.Concat(a.Failures()))
                        {q.Fallen=false;Change(q.E,extra,-1);RouteToGrave(q,extra,true);}
                        RouteDestroy(a,i);yield return a;
                    }
                }
                if(RouteActive(n,i) && e.NegateSpell && n.Crown && RouteEffectAvailable(n,CardId.Crown) && ((n.Counters|n.MonsterCounters)&(1<<i))!=0)
                {
                    var a=SpellRoute(n,CardId.Crown,i);foreach(var q in new[]{a.Success}.Concat(a.Failures()))q.Crown=false;RouteRemove(a.Success,i,true,true);yield return a;
                }
                if(e.Anchor && open && RouteEffectAvailable(n,CardId.WidowAnchor))
                {
                    if(RouteActive(n,i)){var a=SpellRoute(n,CardId.WidowAnchor,i);RouteRemove(a.Success,i,true,false);yield return a;}
                    if(n.Spells>=3 && e.Control && e.Monster && n.Bodies.Count<=1)
                    {
                        var steal=SpellRoute(n,CardId.WidowAnchor,i);steal.TakeControl=true;
                        RouteRemoveCore(steal.Success,i,false,false,Departure.None);steal.Success.Temporary|=1<<i;
                        RoutePlaceMain(steal.Success,-i-1);steal.Success.Bodies.Add(-i-1);steal.Success.AnchorMuted|=1<<i;
                        if(!e.Card.IsAttack())steal.Success.DefenseBodies.Add(-i-1);
                        yield return steal;
                    }
                }
            }
            foreach(var a in RouteDropletEdges(n))yield return a;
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
                bool grave=N(n.G,target)>0;
                if(!n.CanSearch && N(n.D,target)>0 && id==CardId.Zero && !grave) continue;
                if(id==CardId.Kagari && !grave || id==CardId.Zero && !grave && N(n.D,target)==0) continue;
                foreach(bool fromGrave in new[]{true,false}.Where(g=>g?grave:id==CardId.Zero&&n.CanSearch&&N(n.D,target)>0))
                {
                var q=n.Copy();RouteTake(q,target,fromGrave);if(id==CardId.Zero)q.Split=false;
                if(id==CardId.Kagari)q.KagariRecovered=true;
                var result=new RouteChoice{Type=a.Type,Id=a.Id,Next=a.Next,Fuel=a.Fuel,Target=a.Target,
                    Cost=a.Cost,Source=a.Source,Search=target,FromGrave=fromGrave,Materials=a.Materials,Zone=a.Zone,Success=q,Label=a.Label};
                foreach(var f in a.Failures())result.AddFailure(f);
                for(int i=0;i<routeEnemies.Count;i++)
                {
                    int bit=1<<i;if((n.MonsterCounters&bit)==0||routeEnemies[i].Card.IsCode(84330567))continue;
                    var stopped=n.Copy();
                    if(id==CardId.Zero)stopped.Split=false;
                    stopped.MonsterCounters&=~bit;
                    if(routeEnemies[i].SharedCounter)stopped.Counters&=~bit;
                    result.AddFailure(stopped);
                }
                var handPaid=n.Copy();if(id==CardId.Zero)handPaid.Split=false;
                AddHandCounterFailures(result,handPaid,true,id==CardId.Zero,fromGrave||id==CardId.Zero);
                yield return result;
                }
            }
            yield return a; // decline only if the chosen goal requires it
        }
        [Flags]
        private enum RouteObjective
        {
            None=0, Win=1, ContestedWin=2, ClearBoard=4, ClearThreat=8, PreparedControl=16, Stabilize=4096,
            CoverKnown=32, BattleMill=64, KeepEngine=128, Replenish=256, Control=512, Recover=1024, Survive=2048, ExpandControl=8192
        }
        // Explicit goal policy; each predicate has an independent path witness.
        private static readonly RouteObjective[] ObjectiveOrder={
            RouteObjective.Win,RouteObjective.ContestedWin,RouteObjective.ClearBoard,RouteObjective.Stabilize,RouteObjective.ClearThreat,
            RouteObjective.PreparedControl,RouteObjective.CoverKnown,RouteObjective.ExpandControl,RouteObjective.BattleMill,RouteObjective.KeepEngine,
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
        private static RouteObjective NewObjective(RouteGoal candidate,RouteGoal baseline)
        {
            if(candidate==null||HasObjective(baseline,RouteObjective.Win))return RouteObjective.None;
            if(HasObjective(candidate,RouteObjective.Win))return RouteObjective.Win;
            if(HasObjective(baseline,RouteObjective.Survive)&&!HasObjective(candidate,RouteObjective.Survive))return RouteObjective.None;
            if(HasObjective(baseline,RouteObjective.Recover)&&
                !HasObjective(candidate,RouteObjective.Recover|RouteObjective.KeepEngine|RouteObjective.PreparedControl|RouteObjective.ContestedWin))
                return RouteObjective.None;
            foreach(var objective in ObjectiveOrder)
            {
                bool have=HasObjective(candidate,objective),held=HasObjective(baseline,objective);
                if(have&&!held)return objective;
                if(held&&!have)return RouteObjective.None;
            }
            return RouteObjective.None;
        }
        private static bool ProvesEarlierGoal(RouteGoal candidate,RouteGoal baseline)
        {
            var next=NewObjective(candidate,baseline);
            if(next==RouteObjective.None)return false;
            var current=FirstObjective(baseline);
            return current==RouteObjective.None||Array.IndexOf(ObjectiveOrder,next)<Array.IndexOf(ObjectiveOrder,current)||
                HasObjective(candidate,current);
        }
        // Each backed-up objective is a witness for that objective AND all
        // already achieved higher-priority objectives, at the SAME terminal.
        // An OR-union of independent end states is not a joint endboard.
        private RouteGoal searchHold;
        private RouteGoal JointTerminalGoals(RouteGoal terminal)
        {
            if(searchHold==null)return terminal;
            var allowed=RouteObjective.None;
            bool retained=true;
            foreach(var objective in ObjectiveOrder)
            {
                bool completed=HasObjective(searchHold,RouteObjective.PreparedControl);
                bool secondary=Array.IndexOf(ObjectiveOrder,objective)>Array.IndexOf(ObjectiveOrder,RouteObjective.ExpandControl);
                bool retainsSafety=!HasObjective(searchHold,RouteObjective.Survive)||HasObjective(terminal,RouteObjective.Survive);
                bool preservesRecovery=!HasObjective(searchHold,RouteObjective.Recover)||
                    HasObjective(terminal,RouteObjective.Recover|RouteObjective.KeepEngine|RouteObjective.PreparedControl|RouteObjective.ContestedWin);
                if(retained&&HasObjective(terminal,objective)&&
                    (objective==RouteObjective.Win||retainsSafety&&preservesRecovery)&&
                    (!completed||!secondary||HasObjective(searchHold,objective)))allowed|=objective;
                if(HasObjective(searchHold,objective)&&!HasObjective(terminal,objective))retained=false;
            }
            return GoalProof(allowed);
        }
        private RouteState routeInitialState;
        private static bool RoutePermanentlyGone(RouteState n,int i)
        {return !RouteLive(n,i)&&(n.Temporary&(1<<i))==0;}
        private static bool RouteHasUnspentBorrowedBody(RouteState n)
        {return n.Bodies.Any(id=>id<0);}
        private RouteGoal RouteValue(RouteState n)
        {
            var f=Forecast(n);
            var goals=RouteObjective.None;
            if(f.CanSurviveVisible&&f.UnansweredKnown==0&&n.PendingEnemyTrigger==0&&!RouteHasUnspentBorrowedBody(n))goals|=RouteObjective.Survive;
            // Do not call a borrowed monster a completed nonlethal plan.
            // Keep searching for material conversion; lethal is checked separately.
            bool preserve=!n.SpentProtectedFuel&&n.PendingEnemyTrigger==0&&!RouteHasUnspentBorrowedBody(n);
            bool recovery=f.Recovery>0;
            bool usableLink=n.Bodies.Any(id=>RouteLinks.Contains(id)&&!n.DisabledBodies.Contains(id)&&!n.FaceDownBodies.Contains(id));
            // A spent or purposeless link is not an endboard objective merely
            // because it exists. Credit concrete follow-up or an actual effect.
            bool usefulEndLink=n.Bodies.Any(id=>!n.DisabledBodies.Contains(id)&&!n.FaceDownBodies.Contains(id)&&
                (id==CardId.Zero&&RouteZeroReadyNextTurn(n)||
                 id==CardId.Shizuku&&RouteSearches.Any(x=>RouteSkySpell(x)&&N(n.D,x)>0&&N(n.G,x)==0)||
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
                    if(HasObjective(searchHold,RouteObjective.PreparedControl)&&RouteControlSetup(n)>=3&&
                        n.Normal==initial.Normal&&n.E.Values.Sum()>=initial.E.Values.Sum()&&
                        n.H.Values.Sum()+n.B.Values.Sum()>=initial.H.Values.Sum()+initial.B.Values.Sum()&&
                        f.Recovery>=CountRecovery(initial,true)&&f.Interruptions>Forecast(initial).Interruptions)
                        goals|=RouteObjective.ExpandControl;
                    bool hasBoard=routeEnemies.Where((e,i)=>e.Monster&&!RoutePermanentlyGone(initial,i)).Any();
                    bool cleared=hasBoard&&!routeEnemies.Where((e,i)=>e.Monster&&!RoutePermanentlyGone(n,i)).Any();
                    bool threatRemoved=routeEnemies.Where((e,i)=>!RoutePermanentlyGone(initial,i)&&
                        (e.Monster||e.Counter||e.ReturningRule)&&RoutePermanentlyGone(n,i)).Any();
                    if(recovery||futureEngine)
                    {
                        if(cleared)goals|=RouteObjective.ClearBoard;
                        if(threatRemoved)goals|=RouteObjective.ClearThreat;
                    }
                    if(n.H.Values.Sum()+n.B.Values.Sum()>initial.H.Values.Sum()+initial.B.Values.Sum()&&
                        (recovery||futureEngine)||f.RecoveryWithoutBoard>CountRecovery(initial,false))goals|=RouteObjective.Replenish;
                }
                if(Main1&&Duel.Turn>1&&n.Bodies.Contains(CardId.Hayate)&&!n.DisabledBodies.Contains(CardId.Hayate)&&
                    !n.FaceDownBodies.Contains(CardId.Hayate)&&!n.DefenseBodies.Contains(CardId.Hayate)&&
                    n.D.Keys.Any(id=>RouteSkySpell(id)||id==CardId.Raye||id==CardId.Roze))goals|=RouteObjective.BattleMill;
            }
            return GoalProof(goals);
        }
        private sealed class TurnForecast
        {
            public int CurrentPressure, EndPhasePressure, Responses, Recovery, RecoveryWithoutBoard, Interruptions, UnansweredKnown;
            public bool CanSurviveVisible, CanSurviveNoBackrow;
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
            if(intact && n.Bodies.Contains(CardId.Shizuku)&&!n.DisabledBodies.Contains(CardId.Shizuku) &&
                RouteSearches.Any(id=>RouteSkySpell(id)&&N(n.D,id)>0&&N(n.G,id)==0))recovery++;
            if(intact && n.Bodies.Any(id=>!RouteMainBody(n,id)) && n.RayeGY)recovery++;
            if(intact && RouteZeroReadyNextTurn(n)&&!RouteRedirect(n,true)&&!RouteGroupSummonBlocked(n)&&!n.RayeGY)recovery++;
            if(intact && N(n.B,CardId.Lemnisgate)>0&&RouteLemnisgatePairs(n,false)>=2)recovery++;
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
                int index=routeEnemies.FindIndex(e=>e.Card==card);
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
                else if(n.Bodies.Contains(-i-1) && e.ReturnAttack>0)attackers.Add(e); // returns at our End Phase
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
                    id==CardId.Lemnisgate?Math.Max(RouteLemnisgatePairs(n,false),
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
            foreach(int id in new[]{CardId.AshBlossom,CardId.GhostBelle})
                if(N(n.H,id)>0&&!DefaultCheckWhetherCardIdIsNegated(id))controlAnswers.Add(id);
            if(N(n.B,CardId.Crossout)>0)controlAnswers.Add(CardId.Crossout);
            if(n.Bodies.Contains(CardId.Amatsu)&&!n.DisabledBodies.Contains(CardId.Amatsu))controlAnswers.Add(CardId.Amatsu);
            // Zero resets its shared once-per-turn on the opposing turn. Count
            // only a board with room and both required summonable pilots.
            bool zeroReady=RouteZeroReadyNextTurn(n)&&!RouteGroupSummonBlocked(n);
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
                " possibleResponses="+f.Responses+" controlAnswers="+f.Interruptions+" unmatchedPublicThreats="+f.UnansweredKnown+" survivesVisibleScenario="+f.CanSurviveVisible+
                " survivesBackrowLossScenario="+f.CanSurviveNoBackrow+" recovery="+f.Recovery+
                " recoveryAfterBoardLoss="+f.RecoveryWithoutBoard;
        }
        private static string RouteMapKey(Dictionary<int,int> d)
        { return string.Join(",",d.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value)); }
        private string RouteKey(RouteState n)
        {
            return RouteMapKey(n.H)+"|"+RouteMapKey(n.D)+"|"+RouteMapKey(n.G)+"|"+RouteMapKey(n.E)+"|"+
                RouteMapKey(n.B)+"|"+RouteMapKey(n.L)+"|"+RouteMapKey(n.BodyBonus)+"|"+RouteMapKey(n.ZoneByBody)+"|"+string.Join(",",n.Bodies.OrderBy(x=>x))+"|"+
                n.LemnisgateUsed+":"+n.RozeHandUsed+":"+n.RayeReviveUsed+":"+n.RozeGraveUsed+":"+n.PendingRayeRevive+":"+n.PendingRozeHand+":"+n.PendingRozeGrave+":"+n.CamelliaMillUsed+":"+n.TalentUsed+":"+n.EcclesiaUsed+":"+n.DeckRemaining+":"+n.EnemyHand+":"+n.EnemyRecursion+":"+n.EnemyMainEffect+":"+n.ZekeUsed+":"+n.ZekeBoost+":"+n.EnemyDraws+":"+n.RemovalSpent+":"+n.Mask+":"+n.Removed+":"+n.Muted+":"+n.Protected+":"+n.Temporary+":"+n.Counters+":"+n.MonsterCounters+":"+n.Spells+":"+n.LP+":"+n.DrawCredit+
                ":"+n.Normal+n.Split+n.Tag+n.Fallen+n.Droplet+n.Crown+n.Lock+n.Vision+n.Desires+n.RayeGY+
                ":"+n.CanDraw+n.CanSearch+n.LingeringSearchLock+":"+n.HandCountersSpent+":"+n.OpeningAvailable+":"+n.MaxxActive+":"+n.PublicMaxxSpent+":"+n.PublicDrollSpent+":"+n.SummonEvents+":"+n.PendingEnemyTrigger+":"+n.SpentProtectedFuel+":"+string.Join(",",n.ProtectedSpent.OrderBy(x=>x))+":"+n.HalfAttack+":"+n.AnchorMuted+":"+n.KagariRecovered+":"+n.TyphonLocked+":"+n.TyphonActive+":"+n.TyphonUsed+":"+n.TyphonOverlay+":"+n.TyphonOwnMaterial+":"+string.Join(",",n.DisabledBodies.OrderBy(x=>x))+":"+string.Join(",",n.FaceDownBodies.OrderBy(x=>x))+":"+string.Join(",",n.DefenseBodies.OrderBy(x=>x))+":"+string.Join(",",n.MainZoneOverrides.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value));
        }
        private void AddPublicTimingOutcomes(RouteState before,RouteChoice a)
        {
            // Droll is a response AFTER a successful Deck-to-hand addition.
            // It does not undo the search. Maxx C adds opponent draw pressure
            // without manufacturing a negate or identifying an unknown draw.
            bool sendAllowed=!RouteRedirect(before,true);
            if(!sendAllowed)return;
            var outcomes=new[]{a.Success}.Concat(a.Failures()).ToList();
            foreach(var state in outcomes)
            {
                if(routePublicMaxx&&!state.PublicMaxxSpent&&!state.MaxxActive&&state.SummonEvents>before.SummonEvents)
                {
                    var q=state.Copy();q.PublicMaxxSpent=true;q.MaxxActive=true;
                    int draws=state.SummonEvents-before.SummonEvents;q.EnemyDraws+=draws;
                    q.EnemyHand=Math.Max(0,q.EnemyHand-1)+draws;a.AddFailure(q);
                }
            }
            // Only a known successful addition or draw may trigger Droll.
            bool search=a.Search!=0&&!a.FromGrave&&(a.Id==CardId.Engage||a.Id==CardId.Rota||a.Id==CardId.Zero||
                a.Next==CardId.Zero||a.Type==ExecutorType.SpSummon&&a.Id==CardId.Zero);
            if(routePublicDroll&&!a.Success.PublicDrollSpent&&before.CanSearch&&
                (search||a.Success.DrawCredit>before.DrawCredit))
            {
                var q=a.Success.Copy();q.PublicDrollSpent=true;q.CanSearch=false;q.CanDraw=false;
                q.LingeringSearchLock=true;q.EnemyHand=Math.Max(0,q.EnemyHand-1);a.AddFailure(q);
                foreach(var maxx in a.Failures().Where(f=>f.MaxxActive&&!before.MaxxActive&&f.PublicMaxxSpent&&
                    f.DrawCredit==a.Success.DrawCredit&&RouteMapKey(f.H)==RouteMapKey(a.Success.H)).ToList())
                {
                    var both=maxx.Copy();both.PublicDrollSpent=true;both.CanSearch=false;both.CanDraw=false;
                    both.LingeringSearchLock=true;both.EnemyHand=Math.Max(0,both.EnemyHand-1);a.AddFailure(both);
                }
            }
        }
        private void AddPublicRemovalOutcomes(RouteState before,RouteChoice a)
        {
            AddPublicTimingOutcomes(before,a);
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
        private string lastRolloutPath="";
        private bool lastRolloutLethal;
        // FIFO breadth-first graph construction, then backward AND/OR backup.
        // No beam ranking or per-layer top-K pruning. Each action is an OR
        // choice; its success and modeled interruption states are AND outcomes.
        private sealed class BfsNode
        {
            public RouteState State;
            public int Depth;
            public RouteGoal Goal;
            public int[] Distance, Draws;
            public EndboardCost[] Costs;
            public BfsAction[] Witness;
            public RouteObjective GuideGoals;
            public string GuidePath;
            public string Path;
            public List<BfsAction> Actions=new List<BfsAction>();
        }
        private sealed class BfsAction
        {
            public string Label;
            public RouteChoice Choice;
            public BfsNode Success;
            public List<BfsNode> Failures=new List<BfsNode>();
        }
        private BfsNode BfsGet(RouteState state,int depth,Dictionary<string,BfsNode> seen,List<BfsNode> nodes)
        {
            string key=depth+"|"+RouteKey(state);
            BfsNode node;
            if(seen.TryGetValue(key,out node))return node;
            node=NewProofNode(state,depth);
            seen.Add(key,node);nodes.Add(node);searchBudget.Nodes++;
            return node;
        }
        private BfsNode NewProofNode(RouteState state,int depth)
        {
            var proof=JointTerminalGoals(BfsTerminal(state));
            return new BfsNode{State=state,Depth=depth,Goal=proof,Path="[stop]",
                Distance=ObjectiveOrder.Select(o=>HasObjective(proof,o)?0:-1).ToArray(),
                Draws=ObjectiveOrder.Select(o=>HasObjective(proof,o)?state.EnemyDraws:int.MaxValue).ToArray(),
                Costs=ObjectiveOrder.Select(o=>HasObjective(proof,o)?EndboardResources(state):null).ToArray(),
                Witness=new BfsAction[ObjectiveOrder.Length]};
        }
        private RouteGoal BfsTerminal(RouteState n)
        {
            var value=RouteValue(n);
            if(!Main1||Duel.Turn<=1||n.Bodies.Count==0||n.PendingEnemyTrigger!=0)return value;
            int damage=StaticBattleDamage(n);
            int staticDamage=damage;
            bool leaveRisk=routeEnemies.Where((e,i)=>RouteLive(n,i)&&e.Monster&&e.LeaveTrigger).Any();
            if(leaveRisk)
                damage=n.Bodies.Where(id=>id==CardId.Hayate&&!n.DisabledBodies.Contains(id)&&!n.DefenseBodies.Contains(id)&&!n.FaceDownBodies.Contains(id)).Sum(id=>1500);
            else if(damage<n.LP&&RouteCanProjectBattle(n)&&!SearchExpired(RouteExpandMs)&&
                (searchBudget==null||searchBudget.FinishWork<FinishWorkLimit))
                damage=Math.Max(damage,ProjectedBattleDamage(n));
            if(damage>=n.LP)
            {
                value.Objectives|=RouteObjective.ContestedWin;
                if(staticDamage>=n.LP&&!leaveRisk&&CounterReserve(n)==0&&!routeEnemies.Where((e,i)=>RouteLive(n,i)).Any(e=>e.UnknownEffect||e.Card.IsFacedown()||e.ReturningRule||e.QuickReplacement||e.QuickRemoval||e.QuickFusion))
                    value.Objectives|=RouteObjective.Win;
            }
            return GoalProof(value.Objectives);
        }
        private string ProofPath(BfsNode node,RouteObjective objective)
        {
            if(node==null||objective==RouteObjective.None||!HasObjective(node.Goal,objective))return "[unproved]";
            int slot=Array.IndexOf(ObjectiveOrder,objective);
            var edge=node.Witness[slot];
            if(edge==null)return (node.GuideGoals&objective)!=0&&node.Distance[slot]>0?
                "[Game8 witness] "+node.GuidePath:(objective==RouteObjective.Win||objective==RouteObjective.ContestedWin?"["+objective+" projected; battle not resolved]":"["+objective+" achieved in projection]");
            string path=edge.Label+" -> "+ProofPath(edge.Success,objective);
            if(edge.Failures.Count>0)path+=" [alternative outcomes proved: "+edge.Failures.Count+"]";
            return path.Length>640?path.Substring(0,640)+"...":path;
        }
        private string RouteLabel(RouteChoice a)
        {
            return a.Label+(a.Materials==null?"":" materials="+string.Join(",",a.Materials))+(a.Search==0?"":" search="+a.Search)+(a.Next==0?"":" next="+a.Next)+
                (a.Target<0?"":" target="+a.Target)+(a.Cost==0?"":" cost="+a.Cost)+(a.TakeControl?" take-control":"");
        }
        // A reference witness for the documented Engage opening. It is a
        // candidate continuation through the SAME state transitions as BFS,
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
        private KeyValuePair<RouteGoal,string> GuideOpeningSuffix(RouteState state,int stage)
        {
            if(SearchExpired(RouteExpandMs))return new KeyValuePair<RouteGoal,string>(null,"");
            if(stage==GuideOpeningLength)
                return RouteControlSetup(state)>=3?
                    new KeyValuePair<RouteGoal,string>(BfsTerminal(state),"[Zero + two-bounce Lemnisgate prepared]"):
                    new KeyValuePair<RouteGoal,string>(null,"");
            RouteGoal best=null;string path="";
            foreach(var edge in RouteEdges(state).Where(a=>GuideOpeningEdge(a,stage)))
            {
                var next=GuideOpeningSuffix(edge.Success,stage+1);
                if(next.Key==null)continue;
                AddPublicRemovalOutcomes(state,edge);
                var worst=next.Key;
                string interruption="";
                foreach(var failure in edge.Failures())
                {
                    // A failure never inherits the success reward. This
                    // supplemental witness takes the immediate stop value;
                    // general BFS can independently find better recovery.
                    var stopped=BfsTerminal(failure);
                    worst=CommonGoals(worst,stopped);interruption=" [if interrupted: stop]";
                }
                if(best==null||ProvesEarlierGoal(worst,best))
                {best=worst;path=RouteLabel(edge)+" -> "+next.Value+interruption;}
            }
            return new KeyValuePair<RouteGoal,string>(best,path);
        }
        private KeyValuePair<RouteGoal,string> GuideOpening(RouteState state,int depth)
        {
            var best=new KeyValuePair<RouteGoal,string>(null,"");
            if(!Main1||Duel.Turn!=1||!state.CanSearch||!RouteOpen(state)&&
                !(state.Bodies.Count==1&&state.Bodies[0]==CardId.Token))return best;
            // Only start suffixes for which the relevant intermediate board
            // is present; do not invent materials or cards to finish the guide.
            for(int stage=Math.Max(0,GuideOpeningLength-depth);stage<GuideOpeningLength;stage++)
            {
                bool relevant=stage==0?state.Bodies.Count==0&&RouteHas(state,CardId.Engage):
                    stage==1?state.Bodies.Count==0&&RouteHas(state,CardId.HornetDrones):
                    stage==2?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Token):
                    stage==3||stage==4?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Kagari):
                    stage==5?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Hayate):
                    state.Bodies.Count==1&&state.Bodies.Contains(CardId.Zero);
                if(!relevant)continue;
                var candidate=GuideOpeningSuffix(state,stage);
                if(candidate.Key!=null&&ProvesEarlierGoal(candidate.Key,best.Key))best=candidate;
            }
            return best;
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
        private static EndboardCost WorstResources(IEnumerable<EndboardCost> outcomes)
        {
            var a=outcomes.ToList();
            if(a.Count==0||a.Any(x=>x==null))return null;
            // Conservative bounds across the modeled opponent outcomes.
            return new EndboardCost{Draws=a.Max(x=>x.Draws),KnownCards=a.Min(x=>x.KnownCards),
                Extra=a.Min(x=>x.Extra),Normal=a.Min(x=>x.Normal),Summons=a.Max(x=>x.Summons),InertSets=a.Max(x=>x.InertSets),KeyReserve=a.Min(x=>x.KeyReserve)};
        }
        private static bool CheaperEndboard(EndboardCost a,int steps,EndboardCost b,int otherSteps)
        {
            if(a==null)return false;
            if(b==null)return true;
            // Explicit resource policy for incomparable outcomes: opponent
            // draws, remaining known hand/set, Extra reserve, normal, summons,
            // then actions. No weighted sum and no per-card value.
            if(a.Draws!=b.Draws)return a.Draws<b.Draws;
            if(a.KeyReserve!=b.KeyReserve)return a.KeyReserve>b.KeyReserve;
            if(a.KnownCards!=b.KnownCards)return a.KnownCards>b.KnownCards;
            if(a.Extra!=b.Extra)return a.Extra>b.Extra;
            if(a.Normal!=b.Normal)return a.Normal>b.Normal;
            if(a.InertSets!=b.InertSets)return a.InertSets<b.InertSets;
            if(a.Summons!=b.Summons)return a.Summons<b.Summons;
            return steps<otherSteps;
        }
        private sealed class GuideWitness
        {
            public RouteState Terminal;
            public int Actions;
            public string Path;
        }
        private GuideWitness GuideResourceSuffix(RouteState state,int stage,int depth)
        {
            if(SearchExpired(RouteExpandMs)||depth<0)return null;
            if(stage==GuideOpeningLength)
                return RouteControlSetup(state)>=3?new GuideWitness{Terminal=state,Actions=0,
                    Path="[Zero + two-bounce Lemnisgate prepared]"}:null;
            GuideWitness best=null;
            foreach(var a in RouteEdges(state).Where(x=>GuideOpeningEdge(x,stage)))
            {
                AddPublicRemovalOutcomes(state,a);
                // The general BFS, not the guide, handles disputed continuations.
                if(a.Failures().Any())continue;
                var tail=GuideResourceSuffix(a.Success,stage+1,depth-1);
                if(tail==null)continue;
                if(best==null||CheaperEndboard(EndboardResources(tail.Terminal),tail.Actions+1,
                    EndboardResources(best.Terminal),best.Actions))
                    best=new GuideWitness{Terminal=tail.Terminal,Actions=tail.Actions+1,Path=RouteLabel(a)+" -> "+tail.Path};
            }
            return best;
        }
        // An attempt is NOT a proof of survival. It is permitted when stopping
        // is already unsafe or the engine is undeveloped. Every condition below
        // uses a concrete transition, not a card score or fabricated draw.
        private string ProgressAttempt(RouteState before,RouteChoice edge)
        {
            var after=edge.Success;
            if(after==null||after.SpentProtectedFuel||after.PendingEnemyTrigger!=0||
                RouteHasUnspentBorrowedBody(after))return null;
            if(edge.Failures().Any(f=>f.SpentProtectedFuel||RouteHasUnspentBorrowedBody(f)))return null;
            // Speculation cannot trade a completed opening for an uncertain
            // lower goal. Only actual witnessed higher goals can replace it.
            if(HasObjective(routeHoldOutcome,RouteObjective.PreparedControl)||
                HasObjective(routeHoldOutcome,RouteObjective.Stabilize))return null;
            bool noEngine=!before.Bodies.Any(id=>id>0&&RouteLinks.Contains(id));
            bool unsafeHold=!HasObjective(routeHoldOutcome,RouteObjective.Survive);
            if(!unsafeHold&&!noEngine)return null;
            if(edge.Type==ExecutorType.SpellSet||edge.Type==ExecutorType.Repos)return null;
            // Only use known legal starters/links; preserve the live engine.
            if(edge.Type==ExecutorType.Summon&&noEngine&&
                (edge.Id==CardId.Raye||edge.Id==CardId.Roze)&&
                RouteLinks.Any(id=>RouteReady(after,id)&&RouteMaterials(after,id).Any()))
                return "develop legal starter";
            if(edge.Type==ExecutorType.SpSummon&&RouteLinks.Contains(edge.Id)&&
                (noEngine&&(edge.Id!=CardId.Kagari||edge.Search!=0)&&
                 (edge.Id!=CardId.Hayate||Main1&&Duel.Turn>1)||
                 edge.Id==CardId.Zero&&edge.Search!=0||edge.Id==CardId.Kagari&&edge.Search!=0))
                return "develop or recover engine";
            if(edge.Type==ExecutorType.Activate)
            {
                if(edge.Search!=0&&(edge.Id==CardId.Engage||edge.Id==CardId.Rota||
                    edge.Id==CardId.Kagari||edge.Id==CardId.Zero))
                    return "known engine access";
                if(noEngine&&edge.Id==CardId.HornetDrones&&after.Bodies.Contains(CardId.Token))
                    return "develop token";
                if(noEngine&&edge.Id==CardId.Linkage&&after.Bodies.Any(id=>RouteLinks.Contains(id))&&
                    (edge.Next!=CardId.Kagari||edge.Search!=0))
                    return "develop link";
                if(after.DrawCredit>before.DrawCredit&&
                    (edge.Id==CardId.Upstart||edge.Id==CardId.Vision&&CanSpendRouteCard(before,edge.Cost)||
                     edge.Id==CardId.PotOfDesires&&!HasIndependentStarter(before)||edge.Id==CardId.Talent)&&
                    (noEngine&&!HasIndependentStarter(before)||unsafeHold))
                    return "draw or consume a public counter; unknown result";
                if(unsafeHold&&edge.Target>=0&&RouteLive(before,edge.Target)&&
                    ((RoutePermanentlyGone(after,edge.Target)&&
                      (routeEnemies[edge.Target].Monster||MustAddressThreat(routeEnemies[edge.Target].Card)))||
                     ((before.Counters|before.MonsterCounters)&(1<<edge.Target))!=0&&
                     ((after.Counters|after.MonsterCounters)&(1<<edge.Target))==0)&&
                    (edge.Id==CardId.Fallen||edge.Id==CardId.Crown||edge.Id==CardId.WidowAnchor||edge.Id==CardId.Droplet))
                    return "contest public threat; resolution not guaranteed";
            }
            // A real set body can absorb an attack when no link is available,
            // but only as a last resort, never in preference to engine access.
            if(unsafeHold&&before.Bodies.Count==0&&edge.Type==ExecutorType.MonsterSet)
                return "last resort defensive body";
            return null;
        }
        private int lastBfsNodes,lastBfsDepth,lastBfsEdges;
        private bool lastBfsLimited;
        // All offered roots and all their adverse outcomes enter one depth-layered
        // graph before expansion. Equivalent states at equal depth share nodes.
        // The stop value is computed on insertion, so a cutoff leaves a valid
        // lower-bound continuation for every admitted state, never half an edge.
        private void BfsSearch(List<BfsNode> nodes,Dictionary<string,BfsNode> seen,int depth,int localNodes,int localMs)
        {
            int reached=0;
            int startNodes=searchBudget.Nodes;
            long deadline=Math.Min(RouteExpandMs,searchBudget.Clock.ElapsedMilliseconds+localMs);
            bool limited=false;
            for(int head=0;head<nodes.Count;head++)
            {
                var node=nodes[head];reached=Math.Max(reached,node.Depth);
                SearchProgress(node.Depth);
                if(node.Depth>=depth)continue;
                if(searchBudget.Clock.ElapsedMilliseconds>=deadline||searchBudget.Nodes>=RouteNodeLimit||
                    searchBudget.Edges>=RouteEdgeLimit||searchBudget.Nodes-startNodes>=localNodes)
                {limited=true;break;}
                var distinctActions=new HashSet<string>();
                foreach(var a in RouteEdges(node.State))
                {
                    if(searchBudget.Clock.ElapsedMilliseconds>=deadline){limited=true;break;}
                    AddPublicRemovalOutcomes(node.State,a);
                    string prefix=(node.Depth+1)+"|";
                    string successKey=prefix+RouteKey(a.Success);
                    var uniqueFailures=a.Failures().GroupBy(f=>prefix+RouteKey(f))
                        .Where(g=>g.Key!=successKey).ToDictionary(g=>g.Key,g=>g.First());
                    string signature=successKey+"#"+string.Join("#",uniqueFailures.Keys.OrderBy(k=>k,StringComparer.Ordinal));
                    if(!distinctActions.Add(signature))continue;
                    int added=(seen.ContainsKey(successKey)?0:1)+uniqueFailures.Keys.Count(k=>!seen.ContainsKey(k));
                    if(searchBudget.Nodes+added>RouteNodeLimit||searchBudget.Edges+1+uniqueFailures.Count>RouteEdgeLimit||
                        searchBudget.Nodes-startNodes+added>localNodes)
                    {limited=true;break;}
                    var edge=new BfsAction{Label=RouteLabel(a),Choice=a,Success=BfsGet(a.Success,node.Depth+1,seen,nodes)};
                    foreach(var f in uniqueFailures.Values)edge.Failures.Add(BfsGet(f,node.Depth+1,seen,nodes));
                    node.Actions.Add(edge);searchBudget.Edges+=1+uniqueFailures.Count;
                }
                if(limited)break;
            }
            // OR over actions and AND over outcomes, independently for each goal.
            for(int i=nodes.Count-1;i>=0;i--)
            {
                var node=nodes[i];
                foreach(var edge in node.Actions)
                {
                    var common=edge.Success.Goal.Objectives;
                    foreach(var failure in edge.Failures)common&=failure.Goal.Objectives;
                    for(int k=0;k<ObjectiveOrder.Length;k++)
                    {
                        var objective=ObjectiveOrder[k];
                        if((common&objective)==0)continue;
                        int distance=1+edge.Success.Distance[k];
                        foreach(var failure in edge.Failures)distance=Math.Max(distance,1+failure.Distance[k]);
                        var resources=WorstResources(new[]{edge.Success.Costs[k]}.Concat(edge.Failures.Select(f=>f.Costs[k])));
                        int draws=resources==null?int.MaxValue:resources.Draws;
                        // Maxx C is a real resource cost, not an action veto.
                        // Minimize the worst draw count only among witnesses
                        // of the SAME goal. Winning is never postponed for it.
                        bool winning=objective==RouteObjective.Win||objective==RouteObjective.ContestedWin;
                        if(node.Distance[k]>=0&&(winning?node.Distance[k]<=distance:
                            !CheaperEndboard(resources,distance,node.Costs[k],node.Distance[k])))continue;
                        node.Distance[k]=distance;node.Draws[k]=draws;node.Costs[k]=resources;node.Witness[k]=edge;
                        node.Goal.Objectives|=objective;
                    }
                }
                node.Goal=GoalProof(node.Goal.Objectives);
            }
            searchBudget.Limited|=limited;
            lastBfsNodes=nodes.Count;lastBfsDepth=reached;lastBfsEdges=searchBudget.Edges;lastBfsLimited=limited;
        }
        private void BfsGuide(BfsNode root,int depth)
        {
            var state=root.State;
            if(!Main1||Duel.Turn!=1||state.MaxxActive||routePublicMaxx||routePublicDroll||
                CounterReserve(state)!=0||routeEnemies.Where((e,i)=>RouteLive(state,i)).Any())return;
            GuideWitness best=null;
            for(int stage=Math.Max(0,GuideOpeningLength-depth);stage<GuideOpeningLength;stage++)
            {
                bool relevant=stage==0?state.Bodies.Count==0&&RouteHas(state,CardId.Engage):
                    stage==1?state.Bodies.Count==0&&RouteHas(state,CardId.HornetDrones):
                    stage==2?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Token):
                    stage==3||stage==4?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Kagari):
                    stage==5?state.Bodies.Count==1&&state.Bodies.Contains(CardId.Hayate):
                    state.Bodies.Count==1&&state.Bodies.Contains(CardId.Zero);
                if(!relevant)continue;
                var candidate=GuideResourceSuffix(state,stage,depth);
                if(candidate!=null&&(best==null||CheaperEndboard(EndboardResources(candidate.Terminal),
                    candidate.Actions,EndboardResources(best.Terminal),best.Actions)))best=candidate;
            }
            if(best==null)return;
            var proof=JointTerminalGoals(BfsTerminal(best.Terminal));
            var resources=EndboardResources(best.Terminal);
            root.GuidePath=best.Path;
            for(int k=0;k<ObjectiveOrder.Length;k++)
                if(HasObjective(proof,ObjectiveOrder[k])&&(root.Distance[k]<0||
                    CheaperEndboard(resources,best.Actions,root.Costs[k],root.Distance[k])))
                {
                    root.Distance[k]=best.Actions;
                    root.Draws[k]=resources.Draws;
                    root.Costs[k]=resources;
                    root.GuideGoals|=ObjectiveOrder[k];
                    root.Goal.Objectives|=ObjectiveOrder[k];
                }
            root.Goal=GoalProof(root.Goal.Objectives);
        }
        private RouteGoal RouteRollout(RouteState start,int depth)
        {
            bool owner=EnterSearch();
            try
            {
                var seen=new Dictionary<string,BfsNode>();
                var nodes=new List<BfsNode>();
                // Once the shared budget is spent, return a cheap stop value;
                // do not start another graph or claim a speculative combo.
                if(searchBudget.Nodes>=RouteNodeLimit||SearchExpired(RouteExpandMs))
                {
                    searchBudget.Limited=true;lastBfsNodes=lastBfsDepth=lastBfsEdges=0;lastBfsLimited=true;
                    var stopped=BfsTerminal(start);lastRolloutLethal=stopped.Lethal>0;lastRolloutPath="[budget stop]";
                    return stopped;
                }
                var root=BfsGet(start,0,seen,nodes);
                BfsGuide(root,depth);
                BfsSearch(nodes,seen,depth,owner?RouteNodeLimit:768,owner?RouteExpandMs:250);
                lastRolloutLethal=root.Goal.Lethal>0;
                lastRolloutPath=start.Path+" -> "+ProofPath(root,FirstObjective(root.Goal))+" [BFS nodes="+nodes.Count+
                    " depth="+lastBfsDepth+"/"+depth+" limited="+lastBfsLimited+"]";
                return root.Goal;
            }
            finally{LeaveSearch(owner);}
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
                    if(remaining==0||id==CardId.Hayate&&(actual==null||!actual.IsDisabled()))
                        best=Math.Max(best,attack+visit(used|bit,remaining));
                    for(int i=0;i<routeEnemies.Count;i++)
                    {
                        if((remaining&(1<<i))==0||(n.Protected&(1<<i))!=0)continue;
                        var e=routeEnemies[i];var c=e.Card;
                        int strength=RouteCombatStrength(n,i);
                        // Azalea can destroy a battle target before calculation.
                        // The spell banish is a cost; do not count battle damage
                        // or assume floating targets disappear without consequences.
                        if(id==CardId.Azalea&&!azaleaBattleSpent&&n.Spells>0&&!n.DisabledBodies.Contains(id)&&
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
            if(c.IsAttack()&&(n.HalfAttack&(1<<i))!=0)power/=2;
            return power+e.BattleBoost;
        }
        private bool RouteCanProjectBattle(RouteState n)
        {
            return Main1 && Duel.Turn>1 && n.Bodies.Count>0 &&
                n.Bodies.All(x=>x<0||RouteLinks.Contains(x)||x==CardId.Raye||x==CardId.Roze||x==CardId.Token) &&
                !RouteRedirect(n,false) && !RouteRedirect(n,true)&&!RouteSpellActivationBlocked(n);
        }
        private int ProjectedBattleDamage(RouteState n)
        {
            var finish=new FinishState {LP=n.LP,Spells=n.Spells,
                Links=N(n.H,CardId.Linkage)+N(n.L,CardId.Linkage),
                GraveLinks=N(n.G,CardId.Linkage),DeckLinks=N(n.D,CardId.Linkage),
                DeckMillSpells=RouteSearches.Where(id=>RouteSkySpell(id)&&id!=CardId.Linkage).Sum(id=>N(n.D,id)),
                DeckMillRaye=N(n.D,CardId.Raye),DeckMillRoze=N(n.D,CardId.Roze),
                Fuel=n.B.Where(x=>x.Key!=CardId.Linkage).Sum(x=>x.Value),
                Tag=n.Tag,Split=n.Split&&!RouteGroupSummonBlocked(n),CanSearch=n.CanSearch,RayeGY=N(n.G,CardId.Raye)>0,
                RozeGY=N(n.G,CardId.Roze)>0,ZeroGY=N(n.G,CardId.Zero)>0,
                RayeAccess=N(n.D,CardId.Raye)+N(n.G,CardId.Raye)>0,
                RozeAccess=N(n.D,CardId.Roze)+N(n.G,CardId.Roze)>0,
                RozeHand=!n.RozeHandUsed&&N(n.H,CardId.Roze)>0};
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
                finish.Bodies.Add(new FinishBody{Id=id,Atk=atk,Main=RouteMainBody(n,id),Kagari=id==CardId.Kagari&&!n.DisabledBodies.Contains(id),
                    Attacked=n.FaceDownBodies.Contains(id)||n.DefenseBodies.Contains(id)||existing!=null&&(existing.Attacked||crownProtected.Contains(existing)),
                    Disabled=n.FaceDownBodies.Contains(id)||n.DisabledBodies.Contains(id)||existing!=null&&(existing.IsDisabled()||crownProtected.Contains(existing))});
            }
            var plan=FinishChoose(finish,13);
            return plan.Damage;
        }
        // Retain only compact winning witnesses; replay against fresh state
        // and every newly modeled response before using a previous plan.
        private sealed class WinWitness
        {
            public string Action;
            public RouteObjective Goal;
            public List<WinWitness> Children=new List<WinWitness>();
        }
        private List<WinWitness> retainedWin=new List<WinWitness>();
        private int retainedWinTurn;
        private string WitnessActionKey(RouteChoice a)
        {
            Func<int,string> body=id=>id>=0?id.ToString():(-id-1<routeEnemies.Count?
                "enemy:"+routeEnemies[-id-1].Card.Id+":"+routeEnemies[-id-1].Card.Sequence:"invalid");
            Func<int,string> target=i=>i>=0&&i<routeEnemies.Count?
                routeEnemies[i].Card.Id+":"+routeEnemies[i].Card.Sequence+":"+routeEnemies[i].Card.Location:"-";
            return a.Type+":"+a.Id+":"+a.Source+":"+a.Search+":"+a.FromGrave+":"+a.Next+":"+a.Mode+
                ":"+a.TakeControl+":"+a.LockMonster+":"+a.Zone+":"+a.SplitSources+":"+a.Cost+":"+body(a.Fuel)+":"+a.SelfDestroy+":"+target(a.Target)+
                ":"+string.Join(",",(a.Materials??new int[0]).Select(body).OrderBy(x=>x))+
                ":"+string.Join(",",a.Recycle??new int[0])+":"+string.Join(",",(a.Bounce??new int[0]).Select(target).OrderBy(x=>x))+
                ":"+string.Join(",",(a.DropletCosts??new RouteCost[0]).Select(x=>body(x.Id)+"@"+x.Source).OrderBy(x=>x))+
                ":"+string.Join(",",(a.DropletTargets??new int[0]).Select(target).OrderBy(x=>x));
        }
        private WinWitness CaptureWinWitness(BfsNode node,RouteObjective goal,ref int remaining)
        {
            if(node==null||remaining<=0||!HasObjective(node.Goal,goal))return null;
            int slot=Array.IndexOf(ObjectiveOrder,goal);
            if(slot<0||node.Witness[slot]==null||node.Witness[slot].Choice==null)return null;
            remaining--;
            var edge=node.Witness[slot];var w=new WinWitness{Action=WitnessActionKey(edge.Choice),Goal=goal};
            foreach(var state in new[]{edge.Success}.Concat(edge.Failures))
            {
                var next=CaptureWinWitness(state,goal,ref remaining);
                if(next!=null)w.Children.Add(next);
            }
            return w;
        }
        private void RememberWin(RouteChoice chosen)
        {
            if(chosen.RetainedWitness)
            {
                var key=WitnessActionKey(chosen);
                retainedWin=retainedWin.Where(w=>w.Action==key).SelectMany(w=>w.Children).ToList();
                return;
            }
            retainedWin.Clear();
            if(chosen.SelectedObjective!=RouteObjective.Win&&chosen.SelectedObjective!=RouteObjective.ContestedWin)return;
            if(chosen.WitnessOutcomes==null)return;
            int remaining=96;
            foreach(var node in chosen.WitnessOutcomes)
            {
                var w=CaptureWinWitness(node,chosen.SelectedObjective,ref remaining);
                if(w!=null)retainedWin.Add(w);
            }
            retainedWinTurn=Duel.Turn;
            Audit("goal witness saved goal="+chosen.SelectedObjective+" next="+retainedWin.Count);
        }
        private bool ReproveWinState(RouteState state,RouteObjective goal,List<WinWitness> options,ref int work)
        {
            if(work--<=0||SearchExpired(RouteExpandMs))return false;
            if(HasObjective(JointTerminalGoals(BfsTerminal(state)),goal))return true;
            if(options.Count==0)return false;
            foreach(var edge in RouteEdges(state))
            {
                if(work<=0||SearchExpired(RouteExpandMs))return false;
                foreach(var w in options.Where(x=>x.Goal==goal&&x.Action==WitnessActionKey(edge)))
                {
                    AddPublicRemovalOutcomes(state,edge);
                    if(ReproveWinEdge(edge,w,ref work))return true;
                    break;
                }
            }
            return false;
        }
        private bool ReproveWinEdge(RouteChoice edge,WinWitness witness,ref int work)
        {
            foreach(var state in new[]{edge.Success}.Concat(edge.Failures()))
                if(!ReproveWinState(state,witness.Goal,witness.Children,ref work))return false;
            return true;
        }
        private static int WitnessLength(WinWitness w)
        {return 1+(w.Children.Count==0?0:w.Children.Max(WitnessLength));}
        private void RestoreWinWitness(RouteState current,List<RouteChoice> roots)
        {
            if(retainedWinTurn!=Duel.Turn||!Main1||retainedWin.Count==0){retainedWin.Clear();return;}
            int work=192;
            foreach(var root in roots)
            {
                if(work<=0||SearchExpired(RouteExpandMs))break;
                foreach(var w in retainedWin.Where(x=>x.Action==WitnessActionKey(root)).OrderBy(x=>x.Goal==RouteObjective.Win?0:1))
                {
                    if(!ReproveWinEdge(root,w,ref work))continue;
                    root.RetainedWitness=true;
                    root.SelectedObjective=w.Goal;
                    root.Outcome=GoalProof(w.Goal);
                    root.ProofActions=WitnessLength(w);
                    root.BestPath=RouteLabel(root)+" -> [revalidated previous goal witness]";
                    Audit("goal witness revalidated "+w.Goal+" "+RouteLabel(root));
                    break;
                }
            }
        }
        // Preserve the objective ordering. Keep a quick-play spell available
        // while developing a line, unless the set is a required battle cost
        // or we need an emergency defense. Retain the set as a fallback.
        private bool DeferSetup(RouteChoice choice)
        {
            if (!liveLua || choice.Type != ExecutorType.SpellSet ||
                choice.RetainedWitness || choice.SelectedObjective == RouteObjective.Win ||
                choice.SelectedObjective == RouteObjective.Survive) return false;
            if (choice.BattleFuel && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1) return false;
            return choice.SelectedObjective == RouteObjective.ContestedWin ||
                HasObjective(routeHoldOutcome, RouteObjective.Survive);
        }

        private List<RouteChoice> MainRoutes()
        {
            if(!IsIdlePrompt)return new List<RouteChoice>();
            if(routeCache!=null && ReferenceEquals(routePrompt,Duel.MainPhase))return routeCache;
            bool owner=EnterSearch();
            try
            {
                routePrompt=Duel.MainPhase;routeCache=new List<RouteChoice>();routeHoldOutcome=null;
                routeInitialState=null;var n=RouteSnapshot();if(n==null){AuditRootCoverage(routeCache);return routeCache;}
                // A forecast of a later battle is not an achieved hold state.
                var baseline=RouteValue(n);
                routeHoldOutcome=baseline;searchHold=baseline;
                Audit("advisory hold proof="+baseline.ToString("F1")+" "+ForecastText(n));
                var roots=RouteEdges(n).Concat(RootOnlyEdges(n)).Where(RootOffered).ToList();AuditRootCoverage(roots);
                var nodes=new List<BfsNode>();
                var seen=new Dictionary<string,BfsNode>();
                var rootNodes=new List<KeyValuePair<RouteChoice,List<BfsNode>>>();
                foreach(var action in roots)
                {
                    AddPublicRemovalOutcomes(n,action);
                    var outcomes=new List<BfsNode>();
                    // Root offers are small but must always be examined, even
                    // if expansion has exhausted the time allowance.
                    foreach(var state in new[]{action.Success}.Concat(action.Failures()))
                    {
                        string key="0|"+RouteKey(state);
                        BfsNode node;
                        if(!seen.TryGetValue(key,out node))
                        {
                            if(searchBudget.Nodes<RouteNodeLimit)node=BfsGet(state,0,seen,nodes);
                            else
                            {
                                searchBudget.Limited=true;
                                node=NewProofNode(state,0);
                            }
                        }
                        outcomes.Add(node);
                    }
                    rootNodes.Add(new KeyValuePair<RouteChoice,List<BfsNode>>(action,outcomes));
                }
                RestoreWinWitness(n,roots);
                Audit("BFS shared roots="+roots.Count+" outcomeStates="+nodes.Count);
                foreach(var node in nodes)
                {
                    if(SearchExpired(RouteExpandMs))break;
                    BfsGuide(node,RouteDepth-1);
                }
                BfsSearch(nodes,seen,RouteDepth-1,RouteNodeLimit,RouteExpandMs);
                foreach(var entry in rootNodes)
                {
                    var action=entry.Key;var outcomes=entry.Value;var success=outcomes[0];
                    action.SuccessOutcome=success.Goal;
                    var common=success.Goal;
                    foreach(var failure in outcomes.Skip(1))common=CommonGoals(common,failure.Goal);
                    action.FailureOutcome=outcomes.Count==1?success.Goal:
                        outcomes.Skip(1).Select(x=>x.Goal).Aggregate(CommonGoals);
                    action.Outcome=common;
                    var fresh=NewObjective(common,baseline);
                    if(action.RetainedWitness&&fresh!=RouteObjective.Win)
                    {
                        action.Outcome=GoalProof(action.SelectedObjective);
                        action.SuccessOutcome=action.Outcome;action.FailureOutcome=action.Outcome;
                        action.FailurePath="revalidated all newly modeled outcomes";
                        continue;
                    }
                    action.RetainedWitness=false;
                    action.SelectedObjective=fresh;
                    action.WitnessOutcomes=fresh==RouteObjective.Win||fresh==RouteObjective.ContestedWin?outcomes:null;
                    var chosen=action.SelectedObjective==RouteObjective.None?FirstObjective(common):action.SelectedObjective;
                    int slot=Array.IndexOf(ObjectiveOrder,chosen);
                    action.ProofActions=slot<0?int.MaxValue:1+outcomes.Max(x=>x.Distance[slot]);
                    action.ProofDraws=slot<0?int.MaxValue:outcomes.Max(x=>x.Draws[slot]);
                    action.BestPath=RouteLabel(action)+" -> "+ProofPath(success,chosen);
                    action.FailurePath=outcomes.Count==1?"no modeled interruption (unknown responses possible)":
                        ProofPath(outcomes.Skip(1).First(),chosen);
                    action.ResourceCost=slot<0?null:WorstResources(outcomes.Select(x=>x.Costs[slot]));
                    action.GuideContinuation=slot>=0&&(success.GuideGoals&chosen)!=0&&success.Witness[slot]==null;
                    if(action.SelectedObjective==RouteObjective.None)action.AttemptReason=ProgressAttempt(n,action);
                }
                Audit("BFS depth limit="+RouteDepth+" roots="+roots.Count+" shared graph nodes="+nodes.Count+
                    " edges="+searchBudget.Edges+" reached="+(lastBfsDepth+1)+" limited="+searchBudget.Limited);
                routeCache=new List<RouteChoice>();
                foreach(var objective in ObjectiveOrder.Where(o=>o!=RouteObjective.Survive))
                {
                    var candidates=roots.Where(x=>x.SelectedObjective==objective);
                    if(objective==RouteObjective.Win||objective==RouteObjective.ContestedWin)
                        routeCache.AddRange(candidates.OrderBy(DeferSetup).ThenBy(x=>x.ProofActions));
                    else
                        routeCache.AddRange(candidates.OrderBy(x=>x.ResourceCost==null?int.MaxValue:x.ResourceCost.Draws)
                            .ThenBy(DeferSetup)
                            .ThenByDescending(x=>x.ResourceCost==null?-1:x.ResourceCost.KeyReserve)
                            .ThenByDescending(x=>x.ResourceCost==null?-1:x.ResourceCost.KnownCards)
                            .ThenByDescending(x=>x.ResourceCost==null?-1:x.ResourceCost.Extra)
                            .ThenByDescending(x=>x.ResourceCost==null?-1:x.ResourceCost.Normal)
                            .ThenBy(x=>x.ResourceCost==null?int.MaxValue:x.ResourceCost.InertSets)
                            .ThenBy(x=>x.ResourceCost==null?int.MaxValue:x.ResourceCost.Summons)
                            .ThenBy(x=>x.ProofActions).ThenBy(x=>x.Type==ExecutorType.SpellSet?1:0));
                }
                // A limited survival scenario must not block trying to build an
                // engine or contest a lethal board. Defensive body is last.
                routeCache.AddRange(roots.Where(x=>x.AttemptReason!=null&&x.Type!=ExecutorType.MonsterSet)
                    .OrderByDescending(x=>x.AttemptReason=="known engine access"||x.AttemptReason.StartsWith("develop"))
                    .ThenByDescending(x=>x.AttemptReason.StartsWith("draw")&&x.Cost==CardId.Vision));
                routeCache.AddRange(roots.Where(x=>x.SelectedObjective==RouteObjective.Survive));
                routeCache.AddRange(roots.Where(x=>x.AttemptReason!=null&&x.Type==ExecutorType.MonsterSet));
                routeCache.AddRange(roots.Where(x=>x.SelectedObjective==RouteObjective.None&&x.AttemptReason==null));
                // A search while the normal starter is still in hand can
                // preserve Engage for its enhanced effect and avoid spending
                // the normal summon before a legal independent search.
                // Never override a witnessed lethal, board break or survival goal.
                if(!routeCache.Any(a=>a.SelectedObjective==RouteObjective.Win||
                    a.SelectedObjective==RouteObjective.ContestedWin||a.SelectedObjective==RouteObjective.ClearBoard||
                    a.SelectedObjective==RouteObjective.ClearThreat||a.SelectedObjective==RouteObjective.Stabilize))
                {
                    var early=routeCache.FirstOrDefault(a=>UsefulEarlyWarriorSearch(n,a));
                    if(early!=null&&HasObjective(routeHoldOutcome,RouteObjective.Survive)&&
                        !HasObjective(routeHoldOutcome,RouteObjective.PreparedControl))
                    {
                        if(early.SelectedObjective==RouteObjective.None)early.AttemptReason="prepare known warrior access before normal";
                        routeCache.Remove(early);routeCache.Insert(0,early);
                    }
                }
                routeCache=routeCache.Take(RouteDispatchLimit).ToList();
                return routeCache;
            }
            finally{searchHold=null;LeaveSearch(owner);}
        }
        private void InvalidateRoute() { routeCache=null; routePrompt=null;routeHoldOutcome=null; }
        private bool visionUsed, desiresUsed, routeCrownUsed, routeDropletUsed;
        private readonly HashSet<ClientCard> monsterCounterUsed=new HashSet<ClientCard>();
        private bool magiaSpellUsed, magiaMonsterUsed;
        private ClientCard plannedZekeTarget,plannedSplitTarget,plannedAzaleaTarget;
        private bool plannedAzaleaTrigger,plannedZekeTrigger;
        private List<ClientCard> plannedLinkMaterials=new List<ClientCard>();
        private List<int> plannedRecycle;
        private ClientCard plannedZekeFuel, plannedControlTarget, plannedEcclesiaTarget;
        private ClientCard plannedFallenTarget;
        private int plannedFallenExtra;
        private int plannedOption=-1, plannedMill, plannedRevive, plannedVisionDiscard;
        private bool enemyMainEffect, talentUsed, camelliaMillUsed, ecclesiaUsed, lemnisgateUsed;
        private ClientCard plannedRozeNegate;
        private bool plannedRozeDecision;
        private bool zekeBoostUsed, azaleaBattleSpent,kagariRecoveryResolved;
        private bool typhonSummonLocked,typhonXyzSummoned,typhonBounceUsed,typhonPendingExtra;
        private ClientCard plannedTyphonTarget;
        private List<ClientCard> plannedBounce;
        private bool? plannedZeroSearch, plannedKagariSearch;
        private bool plannedSplitDecision;
        private int plannedSplitSelf,plannedSplitSources=-1,plannedLinkZone=-1;
        private bool enemyMaxxActive;
        private int actualMaxxDraws;
        private bool zekeSummonTrigger;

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
        private bool CanSplit { get { return !zeroSpent && !GroupSummonBlocked() && Access(CardId.Raye) && Access(CardId.Roze); } }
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
        private bool PendingLink(int index)
        {
            return !Duel.NegatedChainIndexList.Contains(index + 1) &&
                (Duel.SolvingChainIndex == 0 || index + 1 < Duel.SolvingChainIndex);
        }

        private bool Threatened(ClientCard c)
        {
            if (c == null) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (PendingLink(i) && x.ActivatePlayer == 1 && x.Targets != null &&
                    x.Targets.Contains(c) && !NegationAbove(x.RelatedCard, i)) return true;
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
            openingLinks.Clear();
            openingSpell = null;
            observations.Clear();
            forecasts.Clear();
            retainedWin.Clear();retainedWinTurn=0;
            foreach(var c in resolvedGrants.Keys.Where(c=>resolvedGrants[c].ThroughTurn<Duel.Turn||!c.IsFaceup()||c.Location!=CardLocation.MonsterZone).ToList())resolvedGrants.Remove(c);
            ResetReaction();
            zekeBoostUsed=azaleaBattleSpent=kagariRecoveryResolved=typhonSummonLocked=typhonBounceUsed=typhonPendingExtra=false;plannedTyphonTarget=null;plannedZekeFuel=null;enemyMainEffect=talentUsed=camelliaMillUsed=ecclesiaUsed=lemnisgateUsed=false;
            plannedRozeDecision=false;plannedRozeNegate=null;
            plannedOption=-1;plannedMill=plannedRevive=plannedVisionDiscard=0;plannedControlTarget=plannedEcclesiaTarget=null;
            plannedFallenTarget=null;plannedFallenExtra=0;
            plannedRecycle=null;plannedBounce=null;
            pendingSearchRoute=null;
            RefreshScripts();
            InvalidateRoute();
            rejectedOffers.Clear();chainAudit.Clear();pendingDecision=null;auditedPhase=-1;
            visionUsed=desiresUsed=routeCrownUsed=routeDropletUsed=false;
            observedEnemyHandEffects.Clear();openingReplacementSpent=false;
            plannedZekeTarget=null;plannedAzaleaTarget=null;plannedAzaleaTrigger=plannedZekeTrigger=false;plannedLinkMaterials.Clear();plannedSplitTarget=null;plannedZeroSearch=plannedKagariSearch=null;plannedSplitDecision=false;plannedSplitSelf=0;plannedSplitSources=-1;plannedLinkZone=-1;enemyMaxxActive=false;actualMaxxDraws=0;
            zekeSummonTrigger=false;
            summonedLinks.Clear();
            crownProtected.Clear();
            crownSelections.Clear();
            rulkallosUsed = false;
            setThisTurn.Clear();
            pendingCrown = pendingDropletTarget = pendingAnchor = null;
            pendingCrossoutLink = 0;
            rayeReviveSpent = fallenSpent = normalUsed = rozeHandSpent = rozeGraveSpent = false;
            spellNegateUsed.Clear();
            monsterCounterUsed.Clear(); magiaSpellUsed=magiaMonsterUsed=false;
            plannedDropletCount = 0;
            probedSetThisTurn = false;
            probeLifePoints = observedSetDefense = 0;
            zeroSpent = rayeTagSpent = zeroJustSummoned = enemySearched = linkageLock = shizukuSearchResolved = false;
            linkageTarget = tagTarget = recycleClicks = recyclePairs = announceId = dropletCount = 0;
            linkageFuel = null;
            plannedClearRoze = lemnisgateLethalClear = false;
            lemnisgateGraveLink = 0;
            stealAnchor = false;
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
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
            if (liveLua && card != null)
            {
                if (card == openingSpell) openingSpell = null;
                if (previousControler == 1 && previousLocation == (int)CardLocation.Deck &&
                    currentControler == 1 && currentLocation == (int)CardLocation.SpellZone && card.IsFacedown())
                {
                    var resolving = Duel.GetCurrentSolvingChainInfo();
                    if (resolving != null && resolving.ActivatePlayer == 1)
                    {
                        BoardChange seen;
                        observations.TryGetValue(resolving, out seen);
                        observations[resolving] = seen | BoardChange.SetFromDeck;
                    }
                }
                if (Duel.SolvingChainIndex == 0 && previousControler == 1 && currentControler == 1 &&
                    previousLocation == (int)CardLocation.Hand && currentLocation == (int)CardLocation.SpellZone &&
                    card.IsFaceup()) openingSpell = card;
            }
            if (liveLua)
                ObserveMovement(previousControler, (CardLocation)previousLocation, currentControler, (CardLocation)currentLocation);
            InvalidateRoute();rejectedOffers.Clear();
            if (card == null) return;
            if(card.IsCode(CardId.Typhon))
            {
                if(currentControler==0&&currentLocation==(int)CardLocation.MonsterZone&&previousLocation==(int)CardLocation.Extra)
                {typhonPendingExtra=true;}
                else if(previousControler==0&&previousLocation==(int)CardLocation.MonsterZone&&
                    (currentControler!=0||currentLocation!=(int)CardLocation.MonsterZone))
                {typhonXyzSummoned=false;typhonPendingExtra=false;}
            }
            if(previousLocation==(int)CardLocation.MonsterZone&&(currentLocation!=(int)CardLocation.MonsterZone||previousControler!=currentControler||!card.IsFaceup()))resolvedGrants.Remove(card);
            if(card.IsCode(CardId.Zeke) && currentControler==0 && currentLocation==(int)CardLocation.MonsterZone && previousLocation==(int)CardLocation.Extra)zekeSummonTrigger=true;
            if(card.IsCode(CardId.Zeke) && previousControler==0 && previousLocation==(int)CardLocation.MonsterZone && (currentControler!=0 || currentLocation!=(int)CardLocation.MonsterZone))zekeSummonTrigger=false;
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
                monsterCounterUsed.Remove(card);
                baronneUsed.Remove(card);
            }
            if (previousControler == 1 && currentControler == 0 &&
                previousLocation == (int)CardLocation.MonsterZone && currentLocation == (int)CardLocation.MonsterZone)
                borrowedMonsters.Add(card);
            else if (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone)
                borrowedMonsters.Remove(card);
            if (currentControler == 0 && currentLocation == (int)CardLocation.SpellZone && card.IsFacedown()) setThisTurn.Add(card);
            else setThisTurn.Remove(card);
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                previousLocation == (int)CardLocation.Extra && IsAceLink(card))
            {
                summonedLinks.Add(card.Id);
                if (card.IsCode(CardId.Zero)) zeroJustSummoned = true;
            }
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
            if (liveLua)
            {
                if (player == 1 && card != null && openingSpell == card)
                    openingLinks.Add(Duel.CurrentChainInfo.Count + 1);
                openingSpell = null;
            }
            InvalidateRoute();rejectedOffers.Clear();
            // GameBehavior calls this BEFORE appending the new ChainInfo. The previous
            // chain link is not this activation. Use the supplied card and location.
            if (card == null) return;
            int index=Duel.CurrentChainInfo.Count+1;
            if(player==0 && pendingDecision!=null && pendingDecision.CardId==card.Id)
            {chainAudit[index]=pendingDecision;pendingDecision=null;}
            Audit("chainAdd index="+index+" player="+player+" card="+card.Id+" location="+Duel.LastChainLocation);
            // The new ChainInfo is not appended yet. Do not infer a negate
            // from a card name alone; inspect the actual description below.
            if(player==1){if(Main && card.IsMonster())enemyMainEffect=true;
                if(Duel.LastChainLocation==CardLocation.Hand)observedEnemyHandEffects.Add(card.Id);return;}
            if(card.IsCode(CardId.Talent))talentUsed=true;
            if(card.IsCode(CardId.Typhon))typhonBounceUsed=true;
            if(card.IsCode(CardId.Azalea)&&Duel.Phase>DuelPhase.Main1&&Duel.Phase<DuelPhase.Main2)azaleaBattleSpent=true;
            if(card.IsCode(CardId.Lemnisgate)&&Duel.LastChainLocation!=CardLocation.Grave)lemnisgateUsed=true;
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
            if (liveLua) CheckResolution(chainIndex);
            InvalidateRoute();
            ChainInfo x = Duel.GetCurrentSolvingChainInfo();
            ObserveResolvedGrants(x);
            DecisionAudit audit;
            if(chainAudit.TryGetValue(chainIndex,out audit))AuditChainResult(audit,Duel.IsCurrentSolvingChainNegated());
            if(x!=null && x.ActivatePlayer==1 && x.IsActivateCode(CardId.MaxxC) && !Duel.IsCurrentSolvingChainNegated())enemyMaxxActive=true;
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
            openingLinks.Clear();
            openingSpell = null;
            observations.Clear();
            forecasts.Clear();
            ResetReaction();
            plannedRecycle=null;plannedBounce=null;plannedOption=-1;plannedMill=plannedRevive=plannedVisionDiscard=0;
            plannedFallenTarget=null;plannedFallenExtra=0;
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
            openingSpell = null;
            if(pendingDecision!=null){Audit("#"+pendingDecision.Number+" phaseChanged "+AuditState());pendingDecision=null;}
            Audit("phase "+AuditState()); }
        public override void OnPosChange(ClientCard card,int previousPosition,int currentPosition)
        {
            base.OnPosChange(card,previousPosition,currentPosition); InvalidateRoute();
            if (liveLua && card != null && card.Controller == 1 && card.Location == CardLocation.SpellZone)
            {
                if (card == openingSpell) openingSpell = null;
                if (Duel.SolvingChainIndex == 0 && (previousPosition & (int)CardPosition.FaceDown) != 0 &&
                    (currentPosition & (int)CardPosition.FaceUp) != 0) openingSpell = card;
            }
            if(card != null && !card.IsFaceup()) {crownProtected.Remove(card);resolvedGrants.Remove(card);}
        }
        public override void OnDraw(int player)
        {
            base.OnDraw(player);
            if (liveLua && player == 1) ObserveMovement(player, CardLocation.Deck, player, CardLocation.Hand);
            if (player == 1 && Own && enemyMaxxActive) actualMaxxDraws++;
            InvalidateRoute();
        }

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
            bool risk = Enemy.GetSpells().Any(c => c.IsFacedown()) || Enemy.Hand.Count >= 2 ||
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
                    opener.Bodies.Add(new FinishBody { Id = CardId.Raye, Main = true, Atk = 1500 });
                    if (FinishAfterRoze(opener, 13).Damage >= opener.LP) return true;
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

        private bool AzaleaBattleRemoval(ClientCard attacker,ClientCard target)
        {
            return attacker!=null&&attacker.IsCode(CardId.Azalea)&&!attacker.IsDisabled()&&
                !azaleaBattleSpent&&Spells>0&&target!=null&&target.Controller==1&&
                CompatibleRemoval(target,RemovalMethod.Destroy,true,false)&&
                (target.IsFacedown()||Power(target)+KnownBattleBoost(target)>=attacker.Attack||BattleProtected(target));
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
            var finish=Enemy.GetMonsterCount()>0?FinishThroughBattle():CurrentFinish();
            if(finish!=null&&finish.Damage>=Enemy.LifePoints&&(finish.Action=="attack"||finish.Action=="clear-attack") &&
                !Enemy.GetSpells().Any(c=>c.IsFacedown())&&!KnownPublicHandIds().Any(id=>id==19096726||id==CardId.AshBlossom||id==CardId.GhostBelle||id==CardId.DrollLockBird))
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
                    var before = FinishChoose(n, 13);
                    if (before.Damage >= n.LP && !BattlePreparationAvailable()) return false;
                    // Known search + the resolving Engage entering GY; no invented draw.
                    if (n.DeckLinks > 0)
                    {
                        var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                        var improved = FinishChoose(after, 13);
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
        private bool DrawVision()
        {
            if (Card.Location == CardLocation.Grave) return true;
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
            if (Card.Location == CardLocation.Grave) return !rayeReviveSpent && (Bot.GetMonsterCount() == 0 || !Own);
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
                    if (plan.Damage < Enemy.LifePoints)
                    {
                        if(plan.Action=="tag" && Enemy.GetMonsterCount()==0 && SafeDamageConversion(plan.Id))
                        {tagTarget=plan.Id;return true;}
                        if (Bot.GetMonsterCount() != 1) return false;
                        next = Ready(CardId.Shizuku) ? CardId.Shizuku : Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell) ? CardId.Kagari : 0;
                    }
                    else { if (plan.Action != "tag") return false; next = plan.Id; }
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
            public bool Main, Attacked, Kagari, Disabled;
            public FinishBody Copy() { return (FinishBody)MemberwiseClone(); }
        }
        private sealed class FinishBlocker
        {
            public int Strength;
            public bool Known, AttackPosition, BattleRemovable, Destroyable;
        }
        private static void AddFinishBlocker(FinishState n,ClientCard c,int power,bool destroyable,bool battleRemovable)
        {
            // Unknown DEF is never treated as zero. Destruction is still
            // possible without knowing a concealed card's identity.
            n.RemainingBlockers|=1<<n.Blockers.Count;
            n.Blockers.Add(new FinishBlocker{Strength=power,Known=c.IsFaceup(),AttackPosition=c.IsAttack(),
                BattleRemovable=c.IsFaceup()&&battleRemovable,Destroyable=destroyable});
        }
        private sealed class FinishState
        {
            public List<FinishBlocker> Blockers=new List<FinishBlocker>();
            public int RemainingBlockers;
            public List<FinishBody> Bodies = new List<FinishBody>();
            public int LP, Spells, Links, GraveLinks, DeckLinks, Fuel, Mask;
            public int DeckMillSpells,DeckMillRaye,DeckMillRoze;
            public bool Tag, Split, RayeGY, RozeGY, ZeroGY, RayeAccess, RozeAccess, RozeHand, CanSearch;
            public FinishState Copy()
            {
                var n = (FinishState)MemberwiseClone();
                n.Bodies = Bodies.Select(b => b.Copy()).ToList();
                return n;
            }
        }
        private sealed class FinishPlan
        {
            public int Damage, Steps, Id, Target=-1;
            public string Action = "";
            public bool ClearRoze;
        }
        private static readonly int[] FinishIds = { CardId.Zero, CardId.Kagari, CardId.Hayate, CardId.Shizuku };
        private int FinishBit(int id) { return 1 << Array.IndexOf(FinishIds, id); }
        private FinishState FinishSnapshot() { return BuildFinishSnapshot(false); }
        private FinishState BuildFinishSnapshot(bool afterBoardClear)
        {
            if (!Own || GraveRedirect(false) || GraveRedirect(true) || !afterBoardClear && Enemy.GetMonsterCount() != 0 ||
                Bot.GetMonsters().Any(c => !c.IsFaceup() || !IsAce(c)&&!borrowedMonsters.Contains(c))) return null;
            var n = new FinishState
            {
                LP = Enemy.LifePoints, Spells = Spells, CanSearch=DefaultCheckWhetherBotCanSearch(),
                Links = Bot.Hand.Count(c => c.IsCode(CardId.Linkage)) +
                    Bot.GetSpells().Count(c => c.IsCode(CardId.Linkage) && !setThisTurn.Contains(c)),
                GraveLinks = Bot.Graveyard.Count(c => c.IsCode(CardId.Linkage)),
                DeckLinks = Bot.GetCardCountInDeck(CardId.Linkage),
                DeckMillSpells=RouteSearches.Where(id=>RouteSkySpell(id)&&id!=CardId.Linkage).Sum(id=>Bot.GetCardCountInDeck(id)),
                DeckMillRaye=Bot.GetCardCountInDeck(CardId.Raye),DeckMillRoze=Bot.GetCardCountInDeck(CardId.Roze),
                Fuel = Bot.GetSpells().Count(c => !c.IsCode(CardId.Linkage)),
                Tag = !rayeTagSpent, Split = !zeroSpent&&!GroupSummonBlocked(),
                RayeGY = Bot.HasInGraveyard(CardId.Raye), RozeGY = Bot.HasInGraveyard(CardId.Roze),
                ZeroGY = Bot.HasInGraveyard(CardId.Zero),
                RayeAccess = Access(CardId.Raye), RozeAccess = Access(CardId.Roze),
                RozeHand = !rozeHandSpent && Has(CardId.Roze)
            };
            foreach (int id in FinishIds)
                // A Link summoned on a PREVIOUS turn does not consume this turn's
                // summon allowance. Its next copy becomes legal when the old body leaves.
                if (Ready(id)) n.Mask |= FinishBit(id);
            foreach (var c in Bot.GetMonsters())
                n.Bodies.Add(new FinishBody { Id = c.Id, Main = c.Sequence < 5, Attacked = c.Attacked || !c.IsAttack() || crownProtected.Contains(c) || Threatened(c),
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
            n.Bodies.Add(new FinishBody { Id = id, Main = false, Kagari = id == CardId.Kagari,
                Atk = (id == CardId.Zero ? 2000 : 1500) + (linkage && dark && light ? 1000 : 0) });
        }
        private static bool BetterFinish(FinishPlan a, FinishPlan b, int lp)
        {
            bool al = a.Damage >= lp, bl = b.Damage >= lp;
            if (al != bl) return al;
            if (al && a.Steps != b.Steps) return a.Steps < b.Steps;
            if (a.Damage != b.Damage) return a.Damage > b.Damage;
            return a.Steps < b.Steps;
        }
        private static FinishPlan FinishWrap(FinishPlan next, string action, int id, int damage, bool clear,int target=-1)
        {
            return new FinishPlan { Damage = damage + next.Damage, Steps = next.Steps + 1,
                Id = id, Action = action, ClearRoze = clear,Target=target };
        }
        // Each root query owns its cache; no predictions survive a real action,
        // interruption, or another duel. Limit retained entries, not legal offers.
        private Dictionary<string, FinishPlan> finishCache;
        private int finishQueryWork, finishQueryLimit;

        private string FinishKey(FinishState n, int depth)
        {
            return depth + ":" + n.LP + ":" + n.Spells + ":" + n.Links + ":" + n.GraveLinks +
                ":" + n.DeckLinks + ":" + n.DeckMillSpells + ":" + n.DeckMillRaye + ":" + n.DeckMillRoze + ":" + n.Fuel + ":" + n.Mask + ":" +
                (n.Tag ? 1 : 0) + (n.Split ? 1 : 0) + (n.RayeGY ? 1 : 0) +
                (n.RozeGY ? 1 : 0) + (n.ZeroGY ? 1 : 0) + (n.RayeAccess ? 1 : 0) +
                (n.RozeAccess ? 1 : 0) + (n.RozeHand ? 1 : 0) + (n.CanSearch ? 1 : 0) + ":" +
                n.RemainingBlockers+":"+string.Join(";",n.Blockers.Select(b=>b.Strength+","+b.Known+b.AttackPosition+b.BattleRemovable+b.Destroyable))+":"+
                string.Join(";", n.Bodies.Select(b => b.Id + "," + b.Atk + "," +
                    (b.Main ? 1 : 0) + (b.Attacked ? 1 : 0) + (b.Kagari ? 1 : 0) + (b.Disabled ? 1 : 0)));
        }

        private FinishPlan FinishChoose(FinishState n, int depth)
        {
            bool root=finishCache==null;
            bool owner=false;
            if(root)
            {
                owner=EnterSearch();
                finishCache=searchBudget.Combat;
                finishQueryWork=0;
                finishQueryLimit=owner?FinishWorkLimit:FinishProjectionLimit;
            }
            try
            {
                if(depth<=0||n.LP<=0)return new FinishPlan();
                // Bound actual recursive work, including cache misses after the
                // cache fills. Partial results are legal lower bounds but are
                // never stored as exact results for other queries.
                if(finishQueryWork>=finishQueryLimit||searchBudget.FinishWork>=FinishWorkLimit||
                    SearchExpired(owner?RouteTimeMs:RouteExpandMs))
                {
                    searchBudget.Cuts++;searchBudget.Limited=true;return new FinishPlan();
                }
                finishQueryWork++;searchBudget.FinishWork++;
                string key=FinishKey(n,depth);
                FinishPlan result;
                if(finishCache.TryGetValue(key,out result))return result;
                int cuts=searchBudget.Cuts;
                result=FinishChooseCore(n,depth);
                if(cuts==searchBudget.Cuts&&finishCache.Count<FinishWorkLimit)finishCache[key]=result;
                return result;
            }
            finally
            {
                if(root){finishCache=null;LeaveSearch(owner);}
            }
        }

        private FinishPlan FinishChooseCore(FinishState n, int depth)
        {
            var best = new FinishPlan();
            if (depth <= 0 || n.LP <= 0) return best;
            for (int i = 0; i < n.Bodies.Count; i++)
            {
                var b = n.Bodies[i];
                if (!b.Attacked && FinishAttack(n,b)>0)
                {
                    int atk=FinishAttack(n,b);
                    if(n.RemainingBlockers==0||b.Id==CardId.Hayate&&!b.Disabled)
                    {
                        var q=n.Copy();q.Bodies[i].Attacked=true;q.LP-=atk;
                        var continuation=b.Id==CardId.Hayate&&!b.Disabled?FinishAfterHayate(q,depth-1):FinishChoose(q,depth-1);
                        var a=FinishWrap(continuation,"attack",b.Id,atk,false);
                        if(BetterFinish(a,best,n.LP))best=a;
                    }
                    for(int target=0;target<n.Blockers.Count;target++)
                    {
                        var blocker=n.Blockers[target];
                        if((n.RemainingBlockers&(1<<target))==0||!blocker.Known||!blocker.BattleRemovable||atk<=blocker.Strength)continue;
                        var q=n.Copy();q.Bodies[i].Attacked=true;q.RemainingBlockers&=~(1<<target);
                        int d=blocker.AttackPosition?atk-blocker.Strength:0;q.LP-=d;
                        var continuation=b.Id==CardId.Hayate&&!b.Disabled?FinishAfterHayate(q,depth-1):FinishChoose(q,depth-1);
                        var a=FinishWrap(continuation,"clear-attack",b.Id,d,false,target);
                        if(BetterFinish(a,best,n.LP))best=a;
                    }
                }
                if (b.Id == CardId.Raye && !b.Disabled && n.Tag && (b.Attacked||n.RemainingBlockers!=0) && !n.Bodies.Any(c => !c.Main))
                {
                    foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                    {
                        var q = n.Copy(); q.Tag = false; FinishSend(q, i); FinishSummon(q, id, false);
                        var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "tag", id, 0, false);
                        if (BetterFinish(a, best, n.LP)) best = a;
                    }
                }
                if (b.Id == CardId.Zero && !b.Disabled && (b.Attacked||n.RemainingBlockers!=0) && n.Split && n.RayeAccess && n.RozeAccess &&
                    n.Bodies.Count(c => c.Main) <= 3)
                {
                    for(int target=-2;target<n.Blockers.Count;target++)
                    {
                        if(target>=0&&((n.RemainingBlockers&(1<<target))==0||!n.Blockers[target].Destroyable))continue;
                        bool clear=target==-2;
                        var q=n.Copy();q.Split=false;FinishSend(q,i);
                        q.RayeGY=false;q.RozeGY=clear;
                        q.Bodies.Add(new FinishBody{Id=CardId.Raye,Main=true,Atk=1500});
                        if(!clear)q.Bodies.Add(new FinishBody{Id=CardId.Roze,Main=true,Atk=1500});
                        if(target>=0)q.RemainingBlockers&=~(1<<target);
                        var a=FinishWrap(FinishAfterRoze(q,depth-1),"split",CardId.Zero,0,clear,target>=0?target:-1);
                        if(BetterFinish(a,best,n.LP))best=a;
                    }
                }
            }
            if (n.Links > 0 && !n.Bodies.Any(b => b.Main) &&
                (n.Bodies.Count == 0 ? n.Fuel > 0 : n.Bodies.Count == 1 && (n.Bodies[0].Attacked||n.RemainingBlockers!=0)))
            {
                foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                {
                    // Linkage can replace an old copy with a fresh copy of the same
                    // name, provided the turn's summon allowance is unused.
                    var q = n.Copy(); q.Links--; q.GraveLinks++; q.Spells++;
                    if (q.Bodies.Count > 0) FinishSend(q, 0);
                    else { q.Fuel--; /* facedown fuel might be a trap; no speculative spell bonus */ }
                    FinishSummon(q, id, true);
                    var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "linkage", id, 0, false);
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
            var state=FinishSnapshot();if(state==null)return null;
            var baseline=FinishChoose(state,12);FinishPlan best=baseline;
            ClientCard chosen=null;
            foreach(var c in cards.Where(c=>c.Controller==0&&c.Location==CardLocation.Deck))
            {
                var q=state.Copy();if(!FinishMill(q,c.Id))continue;
                var plan=FinishChoose(q,12);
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
            z.Bodies.Add(new FinishBody { Id = CardId.Roze, Main = true, Atk = 1500 });
            var extend = FinishWrap(FinishChoose(z, depth - 1), "roze", CardId.Roze, 0, false);
            return BetterFinish(extend, best, n.LP) ? extend : best;
        }

        private FinishPlan FinishAfterSummon(FinishState n, int id, int depth)
        {
            var best = FinishAfterRoze(n, depth);
            if (depth <= 0) return best;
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
            var a = FinishWrap(FinishAfterRoze(q, depth - 1), "recover", id, 0, false);
            return BetterFinish(a, best, n.LP) ? a : best;
        }
        // One visible, battle-removable monster: simulate the attack that
        // clears it, then replan the remaining direct damage. No hidden DEF.
        private FinishPlan FinishThroughBattle()
        {
            if(!Own||Enemy.GetMonsterCount()==0)return null;
            var n=CombatFinishSnapshot();
            return n==null?null:FinishChoose(n,13);
        }

        private FinishPlan CurrentFinish()
        {
            var n=Battle?CombatFinishSnapshot():FinishSnapshot();
            return n==null?null:FinishChoose(n,13);
        }
        private bool PreferFinishRecovery(int id)
        {
            var n = FinishSnapshot();
            if (n == null) return true;
            return FinishAfterSummon(n, id, 13).Action == "recover";
        }
        private bool RecoveryForLethal(int id)
        {
            var n = FinishSnapshot();
            if (n == null) return false;
            var p = FinishAfterSummon(n, id, 13);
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
            return FinishChoose(q,13).Damage>=q.LP;
        }
        private bool ZeroHasLethalSearch()
        {
            var state=Battle?CombatFinishSnapshot():FinishSnapshot();
            if(state==null||FinishChoose(state,13).Damage<state.LP)return false;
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
            bool search = Desc(CardId.Zero, 0) || ActivateDescription == -1 && zeroJustSummoned;
            if (search)
            {
                if(plannedZeroSearch.HasValue){bool use=plannedZeroSearch.Value;plannedZeroSearch=null;Audit("planner Zero search="+use);return use;}
                if(Battle&&ZeroHasLethalSearch())
                {Audit("Zero search: legal resource retains projected lethal without split");return true;}
                if(Battle && CanSplit)
                {
                    var live=CombatFinishSnapshot();
                    if(live!=null)
                    {
                        var keep=FinishChoose(live,13);
                        var spend=live.Copy();spend.Split=false;
                        if(keep.Damage>=live.LP && FinishChoose(spend,13).Damage<live.LP &&
                            !RecoveryForLethal(CardId.Zero))
                        {Audit("Zero hold search: split is required for lethal");return false;}
                    }
                }
                if ((Battle || Main1 && Duel.Turn > 1) && Enemy.GetMonsterCount() == 0 &&
                    (Access(CardId.Linkage) || CanSplit))
                {
                    var n = FinishSnapshot();
                    if (n != null && FinishAfterSummon(n, CardId.Zero, 13).Damage < n.LP)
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
                    if (plan.Damage < Enemy.LifePoints || plan.Action != "split") return false;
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
                    finish.Fuel=1;finish.Spells++;
                    var plan=FinishChoose(finish,13);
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
        // A normal or quick-play spell on a lower link normally leaves the
        // field anyway. Linkage sends it during resolution, not on activation.
        private ClientCard PendingLinkageSpell(IList<ClientCard> offered)
        {
            for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
            {
                var link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 0 || link.ActivateLocation != CardLocation.SpellZone ||
                    !PendingLink(i) || link.IsActivateCode(CardId.Linkage)) continue;
                var spell = link.RelatedCard;
                if (spell == null || spell.Controller != 0 || spell.Location != CardLocation.SpellZone ||
                    spell.Id != link.ActivateId || !spell.IsFaceup() || !spell.IsSpell() ||
                    PersistentSpellTrap(spell) || spell.IsDisabled() || CannotReachGrave(spell) ||
                    !Bot.GetSpells().Contains(spell) || (offered != null && !offered.Contains(spell))) continue;

                // A few otherwise disposable spells require their own source
                // to remain related. A condition on the target is different.
                if (ChainKnowledge(link).Any(RequiresSpellOnField)) continue;
                return spell;
            }
            return null;
        }

        private static bool RequiresSpellOnField(LuaEffect effect)
        {
            string op = effect.Operation;
            const string check = @":\s*(?:IsRelateToEffect|IsOnField|IsFaceup|IsLocation)\s*\(";
            if (Regex.IsMatch(op, @"e:GetHandler\(\)\s*" + check)) return true;
            foreach (Match alias in Regex.Matches(op, @"\b(\w+)\s*=\s*e:GetHandler\(\)"))
            {
                if (Regex.IsMatch(op, @"\b" + Regex.Escape(alias.Groups[1].Value) + @"\s*" + check))
                    return true;
            }
            return false;
        }

        private int PendingSpellLinkageTarget()
        {
            // Sending a spell does not vacate an occupied Extra Monster Zone.
            // The server can still offer Linkage because it could send the Ace.
            if (Bot.GetMonsterCount() != 0 || typhonSummonLocked || Duel.SolvingChainIndex != 0 ||
                (Enemy.MonsterZone[5] != null && Enemy.MonsterZone[6] != null)) return 0;
            if (Ready(CardId.Zero) && CanSplit && (!Own || Enemy.GetMonsterCount() > 1))
                return CardId.Zero;
            // Linkage itself will also be available for recovery after the chain.
            if (Ready(CardId.Kagari) && !DefaultCheckWhetherCardIdIsNegated(CardId.Kagari))
                return CardId.Kagari;
            if (Ready(CardId.Zero) && !zeroSpent) return CardId.Zero;
            if (Battle && Ready(CardId.Hayate)) return CardId.Hayate;
            if (Ready(CardId.Shizuku)) return CardId.Shizuku;
            return BestFinalLink();
        }

        private bool Linkage()
        {
            if (!Open || Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Linkage)))
                return false;
            var chainFuel = PendingLinkageSpell(null);
            if (chainFuel != null)
            {
                int nextLink = PendingSpellLinkageTarget();
                if (nextLink != 0)
                {
                    // Preserve the existing removal/finisher proof when available.
                    // All other activations use the same eligibility and selection.
                    ClientCard projectedFuel;
                    int finisher = FallenLinkageOpening(out projectedFuel);
                    if (finisher != 0 && projectedFuel == chainFuel) nextLink = finisher;
                    linkageFuel = chainFuel;
                    linkageTarget = nextLink;
                    Audit("Linkage reuse source=" + chainFuel.Id + " depth=" + Duel.CurrentChainInfo.Count +
                        " next=" + nextLink);
                    return true;
                }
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
                    if(plan.Damage<Enemy.LifePoints && (Enemy.GetMonsterCount()>0 ||
                        ace==null || !ace.Attacked || Enemy.GetSpells().Any(c=>c.IsFacedown()) ||
                        !SafeDamageConversion(plan.Id)))return false;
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
            if (Main && Quiet && (Card.Location==CardLocation.Grave||Card.Location==CardLocation.Hand))
            {
                var n=RouteSnapshot();
                if(n!=null && n.Bodies.Count<2)
                {
                    bool grave=Card.Location==CardLocation.Grave;
                    var start=n.Copy();Change(grave?start.G:start.H,CardId.Roze,-1);start.Bodies.Add(CardId.Roze);start.RozeHandUsed|=!grave;start.Steps++;
                    RouteSpecialSummon(start);
                    var hold=RouteRollout(n,RouteDepth-1);
                    var best=RouteRollout(start,RouteDepth-1);ClientCard target=null;
                    if(grave)
                        for(int i=0;i<routeEnemies.Count;i++)
                            if(RouteActive(start,i)&&routeEnemies[i].NegateSpell)
                            {
                                var q=start.Copy();RouteRemove(q,i,true,false);var candidate=RouteRollout(q,RouteDepth-1);
                                if(ProvesEarlierGoal(candidate,best)){best=candidate;target=routeEnemies[i].Card;}
                            }
                    if(!ProvesEarlierGoal(best,hold))return false;
                    plannedRozeDecision=grave;plannedRozeNegate=target;
                    Audit("Roze legal trigger: BFS chooses "+(grave?"revive":"hand summon")+" target="+AuditCard(target));return true;
                }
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
            if (Battle && Enemy.GetMonsterCount() == 0 &&
                (Quiet || Duel.CurrentChainInfo.All(x => x.ActivatePlayer == 0)))
            {
                var n = FinishSnapshot();
                if (n == null || rozeHandSpent || n.Bodies.Count(b => b.Main) >= 5) return false;
                var before = FinishChoose(n, 13);
                n.RozeHand = false;
                n.Bodies.Add(new FinishBody { Id = CardId.Roze, Main = true, Atk = 1500 });
                return before.Damage < n.LP && FinishChoose(n, 13).Damage >= n.LP;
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
                (Ready(CardId.Zeke) || Ready(CardId.Camellia) || !linkageLock && Ready(CardId.Azalea));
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
            if (!Main || !Quiet || linkageLock || !Ready(CardId.Azalea) || DirectLethal() ||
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
            if(c==null||AlreadyCovered(c))return false;
            if (liveLua) return MeaningfulHostileEffect(c);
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
        private bool MaxxStrategic()
        {
            if(!Own&&Quiet&&Enemy.Hand.Count==0&&!Enemy.GetMonsters().Any(EngineHub)&&
                !Enemy.Graveyard.Any(PublicRecursion))return false;
            return DefaultMaxxC();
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
            // Quiet main decisions must carry a BFS witness through ExecutePlanned.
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
            if(card.Location==CardLocation.SpellZone&&card.IsFacedown())
            {knownEnemySets[card]=id;InvalidateRoute();Audit("public set confirmed card="+id);return;}
            if(card.Location!=CardLocation.Hand)return;
            if(publicHand.ContainsKey(card))return;
            if(N(unlocatedPublicHand,id)>0)Change(unlocatedPublicHand,id,-1);
            publicHand[card]=id;InvalidateRoute();Audit("public hand confirmed card="+id);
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
                scriptRoot=liveLua ? (!string.IsNullOrWhiteSpace(configured) && File.Exists(Path.Combine(configured,"Data","script.zip")) ? configured : null)
                    : candidates.FirstOrDefault(p=>File.Exists(Path.Combine(p,"Data","script.zip")));
                if(scriptRoot==null)Audit(liveLua ? "live Lua unavailable, check MDPRO4_ROOT" : "lua resolver unavailable: using packaged KB as unverified-version evidence where available");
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
            public bool DeferredDraw;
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
            if(!scriptSources.TryGetValue("c"+id+".lua",out source)){if (!liveLua) UseKnowledge(id,p,null);return p;}
            try
            {
                string raw=ReadScript(source);if(string.IsNullOrEmpty(raw))return p;
                if(!liveLua && UseKnowledge(id,p,raw))return p;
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
                        if (liveLua && op.Contains("Duel.RegisterEffect"))
                        {
                            foreach (Match callback in Regex.Matches(op, @":SetOperation\(\s*([\w.]+)\s*\)"))
                            {
                                if (Regex.IsMatch(LuaCallback(text, callback.Groups[1].Value), @"Duel\.Draw\(\s*tp\s*,"))
                                    e.DeferredDraw = true;
                            }
                        }
                        if(e.Code.Contains("EFFECT_TO_GRAVE_REDIRECT") && e.Value.Contains("LOCATION_REMOVED"))e.Kind|=LuaKind.Redirect|LuaKind.Rule;
                        if((e.Type.Contains("EFFECT_TYPE_FIELD")||e.Type.Contains("EFFECT_TYPE_SINGLE")) &&
                            (e.Code.Contains("EFFECT_CANNOT_")||e.Code.Contains("EFFECT_DISABLE")||e.Code.Contains("EFFECT_IMMUNE_EFFECT")))e.Kind|=LuaKind.Rule;
                        if(e.Code.Contains("EFFECT_INDESTRUCTABLE_BATTLE"))e.Kind|=LuaKind.BattleProtection;
                        if(Regex.IsMatch(op,@"Duel\.Negate(?:Activation|Effect)\s*\("))e.Kind|=LuaKind.Negate;
                        if (Regex.IsMatch(op, @"Duel\.(?:Destroy|Remove|SendtoGrave|SendtoDeck)\s*\(") ||
                            !liveLua && Regex.IsMatch(op, @"Duel\.SendtoHand\s*\(")) e.Kind |= LuaKind.Remove;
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
            return pressure >= Math.Max(1500, Bot.LifePoints - 1500) ||
                Bot.LifePoints <= 2500 && pressure >= 1500;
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
            return x!=null && (x.IsActivateCode(89604813,12381100,27548199,37818794,84815190,70636044) &&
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
                (LuaCounter(c)||c.IsCode(89604813,12381100,21123811,84815190,27548199,63767246,61257789,33198837,99916754,70636044,37818794));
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

        private bool NegationAbove(ClientCard c, int activation)
        {
            if (c == null) return false;
            for (int i = activation + 1; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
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
                if (x.IsActivateCode(CardId.Fallen, CardId.Ecclesia, CardId.Zero, CardId.Amatsu, CardId.Azalea, CardId.Zeke, CardId.WidowAnchor) &&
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
            if(!Own&&DangerousAttacker(attack)&&targets.Contains(attack))
                return attack;
            if(active!=null&&targets.Contains(active)&&active.Location==CardLocation.SpellZone&&
                PersistentSpellTrap(active)&&PendingEnemyFieldEffect(active)&&MeaningfulHostileEffect(active))
                return active;
            // When the set interaction is actually about to be lost, use
            // a compatible live threat rather than allow it to disappear.
            if(threatened)
                return targets.FirstOrDefault(c=>MustAddressThreat(c)&&PublicLeaveEvents(c)==Departure.None);
            return null;
        }
        private bool PlanFallenReaction(ClientCard target)
        {
            if(target==null)return false;
            plannedFallenTarget=target;
            plannedFallenExtra=Bot.HasInExtra(CardId.Albion)&&
                (Bot.GetCardCountInDeck(CardId.Fallen)>0||!Bot.HasInExtra(CardId.Ecclesia))?CardId.Albion:CardId.Ecclesia;
            plannedOption=StringId(CardId.Fallen,1);plannedRevive=0;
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
        private bool Albion() { return Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End; }
        private bool Amatsu()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Desc(CardId.Amatsu, 0))
                return EnemyChain != null && !AlreadyCovered(EnemyChain) &&
                    (EngineHub(EnemyChain) || SpellNegator(EnemyChain) || Bot.GetMonsters().Any(Threatened) ||
                     Bot.HasInGraveyard(CardId.Raye) && !rayeReviveSpent);
            return Desc(CardId.Amatsu, 1) && Enemy.GetFieldCount() > 0 &&
                (!Own && DangerousAttacker(Enemy.BattlingMonster) || Own && !ImmediateRoute());
        }
        private bool Zeke()
        {
            if(Desc(CardId.Zeke,1))return false; // ignition is selected by planner, not summon-trigger handler
            if(DefaultCheckWhetherCardIsNegated(Card) || !(Desc(CardId.Zeke,0) || ActivateDescription==-1 && zekeSummonTrigger))return false;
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
        private bool Camellia()
        {
            if(DefaultCheckWhetherCardIsNegated(Card))return false;
            if(Card.Location==CardLocation.Grave)
                return Enemy.GetMonstersInMainZone().Count<5&&Enemy.GetMonsters().Any(c=>
                    LinkRemovalTarget(c)&&CompatibleRemoval(c,RemovalMethod.Send,true,true));
            // Mill is optional; the primary value is the cleared main zone.
            if(!Main||!Quiet||camelliaMillUsed||Spells>=4)return false;
            bool recover=Ready(CardId.Kagari)&&Bot.HasInDeck(CardId.Engage)&&!Bot.HasInGraveyard(CardId.Engage);
            bool threshold=Spells==2&&(Has(CardId.Engage)||HasLiveQuick(CardId.WidowAnchor))||
                Spells==3&&Ready(CardId.Azalea)&&Enemy.GetFieldCount()>1;
            return recover||threshold;
        }
        private bool Azalea()
        {
            if(plannedAzaleaTrigger&&!Desc(CardId.Azalea,1))
            {
                plannedAzaleaTrigger=false;
                return !DefaultCheckWhetherCardIsNegated(Card)&&plannedAzaleaTarget!=null&&
                    CompatibleRemoval(plannedAzaleaTarget,RemovalMethod.Destroy,true,true);
            }
            if(DefaultCheckWhetherCardIsNegated(Card))return false;
            if(Desc(CardId.Azalea,1))
                return AzaleaBattleRemoval(Card,Enemy.BattlingMonster);
            plannedAzaleaTarget=Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Where(c=>CompatibleRemoval(c,RemovalMethod.Destroy,true,true))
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
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 1 || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.IsActivateCode(18144506) || // Harpie's Feather Duster
                    x.IsActivateCode(5318639, 43898403, 8267140) && x.Targets != null && x.Targets.Contains(c))
                    return true; // MST, Twin Twisters, Cosmic Cyclone
            }
            return false;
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
                // Banishing a recyclable quick-play is an actual resource cost.
                // Only take the link summon if it immediately removes a serious
                // opposing body; do not convert a freshly split Raye/Roze on an empty board.
                if(Main && Quiet)
                {
                    var n=RouteSnapshot();
                    if(n!=null)
                    {
                        var hold=RouteRollout(n,RouteDepth-1);var best=hold;int chosen=0;
                        foreach(var route in RouteEdges(n).Where(a=>a.Type==ExecutorType.SpSummon&&RouteLinks.Contains(a.Id)))
                        {
                            var q=route.Success.Copy();Change(q.G,CardId.Lemnisgate,-1);q.Spells=Math.Max(0,q.Spells-1);
                            var proof=RouteRollout(q,RouteDepth-1);
                            if(ProvesEarlierGoal(proof,best)){best=proof;chosen=route.Id;}
                        }
                        if(chosen==0)return false;
                        lemnisgateGraveLink=chosen;Audit("Lemnisgate GY legal trigger: BFS chooses "+chosen);return true;
                    }
                }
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
                Enemy.GetMonsterCount() == 0 && Open && Ace != null && Bot.HasInDeck(CardId.Linkage))
            {
                var n = FinishSnapshot();
                if (n != null)
                {
                    var before = FinishChoose(n, 13);
                    var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                    if (before.Damage < n.LP && FinishChoose(after, 13).Damage > before.Damage)
                        ids.Add(CardId.Linkage);
                }
            }
            if (zero && Main1 && Duel.Turn > 1 && Enemy.GetMonsterCount() == 0 &&
                RecoveryForLethal(CardId.Zero)) ids.Add(CardId.Linkage);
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
            if (x == null || x.ActivatePlayer != 0) return base.OnSelectCard(cards, min, max, hint, cancelable);
            int id = x.ActivateId;
            if(id==CardId.Roze && plannedRozeNegate!=null&&cards.Contains(plannedRozeNegate))return Pick(cards,new[]{plannedRozeNegate},min,max);
            if(id==CardId.Camellia && hint==HintMsg.ToGrave && plannedMill!=0 && cards.Any(c=>c.Location==CardLocation.Deck&&c.Id==plannedMill))
                return ById(cards,new[]{plannedMill},min,max);
            if(id==CardId.Talent && plannedControlTarget!=null&&cards.Contains(plannedControlTarget))
                return Pick(cards,new[]{plannedControlTarget},min,max);
            if(id==CardId.Fallen && hint==HintMsg.SpSummon && plannedRevive!=0&&cards.Any(c=>c.Id==plannedRevive))
                return ById(cards,new[]{plannedRevive},min,max);
            if(id==CardId.Zeke && hint==HintMsg.ToGrave && plannedZekeFuel!=null && cards.Contains(plannedZekeFuel))
                return Pick(cards,new[]{plannedZekeFuel},min,max);
            if (id == CardId.Linkage)
            {
                if (hint == HintMsg.ToGrave)
                {
                    var pending = PendingLinkageSpell(cards);
                    if (pending != null && Bot.GetMonsterCount() == 0)
                    {
                        Audit("Linkage selected pending source=" + pending.Id);
                        return Pick(cards, new[] { pending }, min, max);
                    }
                    return Pick(cards, cards.OrderBy(c=>CannotReachGrave(c)).ThenByDescending(c=>c==linkageFuel).ThenByDescending(CanSpendCard).ThenByDescending(IsSpentActivation), min, max);
                }
                if (hint == HintMsg.SpSummon) return ById(cards, new[] { linkageTarget, CardId.Kagari, CardId.Zero, CardId.Hayate, CardId.Shizuku, CardId.Amatsu }, min, max);
            }
            if (id == CardId.Raye && hint == HintMsg.SpSummon)
                return ById(cards, new[] { tagTarget, CardId.Zero, CardId.Hayate, CardId.Kagari, CardId.Shizuku, CardId.Amatsu }, min, max);
            if(id==CardId.Zero && hint==HintMsg.Destroy && plannedSplitDecision)
            {
                var target=plannedSplitSelf!=0?cards.FirstOrDefault(c=>c.Controller==0&&c.Id==plannedSplitSelf):plannedSplitTarget;
                if(target!=null&&cards.Contains(target)&&(target.Controller==0||ZeroDestroyTarget(target)))return Pick(cards,new[]{target},min,max);
                InvalidateRoute();Audit("PLAN_MISMATCH Zero destruction target no longer compatible; replanning required");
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
                {Audit("PLAN_MISMATCH Zero split source");InvalidateRoute();retainedWin.Clear();}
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
                Audit("planner selection unavailable; replan after resolution");
            }
            if ((id == CardId.Engage || id == CardId.Zero || id == CardId.Kagari || id == CardId.Shizuku) && hint == HintMsg.AddToHand)
            {
                var order = SearchOrder(id == CardId.Zero, id == CardId.Kagari, id == CardId.Shizuku);
                var baseline=cards.OrderBy(c=>order.Contains(c.Id)?order.IndexOf(c.Id):int.MaxValue)
                    .ThenBy(c=>id==CardId.Zero && c.Location==CardLocation.Deck?0:1).FirstOrDefault();
                if(id==CardId.Zero&&Battle&&min==1)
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
                    if(plannedDropletCosts!=null)
                    {
                        var costs=plannedDropletCosts;plannedDropletCosts=null;
                        if(costs.Count>=min&&costs.Count<=max&&costs.All(cards.Contains))
                        {dropletCount=costs.Count;return Pick(cards,costs,min,max,costs.Count);}
                        Audit("PLAN_MISMATCH Droplet costs");InvalidateRoute();retainedWin.Clear();plannedDropletTargets=null;
                    }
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
                        Audit("PLAN_MISMATCH Droplet targets");InvalidateRoute();retainedWin.Clear();
                    }
                    return Pick(cards, cards.OrderByDescending(c=>CompatibleRemoval(c,RemovalMethod.Negate,false,false))
                        .ThenByDescending(c=>c==pendingDropletTarget).ThenByDescending(MustAddressThreat).ThenByDescending(Power), min, max, Math.Max(min, dropletCount));
                }
            }
            if (id == CardId.WidowAnchor && pendingAnchor != null && cards.Contains(pendingAnchor) &&
                (hint == HintMsg.Disable || hint == HintMsg.Faceup))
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
                        InvalidateRoute();plannedFallenTarget=null;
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
                        foreach(int wanted in plannedRecycle.ToList())
                        {
                            var c=cards.FirstOrDefault(candidate=>candidate.Id==wanted&&!selected.Contains(candidate));
                            if(c==null)continue;
                            if(max<=1 && (recycleClicks%2==0)!=c.IsSpell())continue;
                            selected.Add(c);if(selected.Count>=max)break;
                        }
                        if(selected.Count>=min && selected.Count>0)
                        {foreach(var c in selected)plannedRecycle.Remove(c.Id);recycleClicks+=selected.Count;return selected;}
                        if(plannedRecycle.Count==0 && min==0 && cancelable)return new List<ClientCard>();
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
                if(plannedEcclesiaTarget!=null){InvalidateRoute();Audit("PLAN_MISMATCH Ecclesia field target absent");plannedEcclesiaTarget=null;}
                return Pick(cards,cards.OrderByDescending(c=>CompatibleRemoval(c,RemovalMethod.Bounce,true,true))
                    .ThenByDescending(MustAddressThreat),min,max);
            }
            if (hint == HintMsg.Destroy && cards.All(c => c.Controller == 0) &&
                (id == CardId.Amatsu || Bot.HasInMonstersZone(CardId.Amatsu) && cards.All(IsAceLink)))
                return Pick(cards, cards.OrderBy(c => c.IsCode(CardId.Amatsu) ? 0 : c.IsCode(CardId.Zero) ? 2 : 1), min, max);
            if (id == CardId.Crown && (hint == HintMsg.Faceup || hint == HintMsg.Disable))
            {
                ClientCard target = pendingCrown != null && cards.Contains(pendingCrown) &&
                    CompatibleRemoval(pendingCrown,RemovalMethod.Negate,false,false) ? pendingCrown :
                    cards.Where(c=>CompatibleRemoval(c,RemovalMethod.Negate,false,false)).OrderByDescending(MustAddressThreat).FirstOrDefault();
                if (target != null) { pendingCrown = target; return Pick(cards, new[] { target }, min, max); }
            }
            if (id == CardId.Azalea && hint == HintMsg.Remove && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
                return Pick(cards, cards.OrderByDescending(CanSpendCard).ThenByDescending(IsSpentActivation).ThenByDescending(IsDrawResource), min, max);
            if (id == CardId.Camellia && hint == HintMsg.ToGrave && cards.Any(c => c.Controller == 1))
                return Pick(cards, cards.Where(c => CompatibleRemoval(c, RemovalMethod.Send, true, true))
                    .OrderByDescending(MustAddressThreat).ThenByDescending(Power), min, max);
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
                if(target!=null){InvalidateRoute();Audit("PLAN_MISMATCH Typhon bounce target absent");}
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
                InvalidateRoute();Audit("PLAN_MISMATCH Azalea no compatible enemy in actual target offer");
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
            var best = FinishChoose(n, 13);
            if (Has(CardId.Engage) && n.DeckLinks > 0 && !n.Bodies.Any(b => b.Main))
            {
                var q = n.Copy(); q.DeckLinks--; q.Links++; q.Spells++;
                var search = FinishWrap(FinishChoose(q, 12), "engage", CardId.Linkage, 0, false);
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
            bool answer=SelectYesNoCore(desc);
            Audit("yesno desc="+desc+" answer="+answer+" "+AuditState());return answer;
        }
        private bool SelectYesNoCore(int desc)
        {
            if(desc==StringId(CardId.Zero,2) && plannedSplitDecision)
                return plannedSplitSelf!=0&&Bot.GetMonsters().Concat(Bot.GetSpells()).Any(c=>c.Id==plannedSplitSelf)||
                    plannedSplitTarget!=null&&ZeroDestroyTarget(plannedSplitTarget);
            if (desc == StringId(CardId.Zero, 2))
                return plannedClearRoze && Bot.HasInMonstersZone(CardId.Roze) ||
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(ZeroDestroyTarget);
            if (desc == StringId(CardId.Lemnisgate, 1))
            {
                if(plannedBounce!=null)return plannedBounce.Any(c=>c.Controller==1&&(c.Location==CardLocation.MonsterZone||c.Location==CardLocation.SpellZone));
                bool bounce = RemovalTargets(true).Any(WorthLemnisgateBounce) || Bot.GetSpells().Any(RescueBackrow);
                if (!bounce) Logger.DebugWriteLine("[SkyStriker2026:hold] decline optional Lemnisgate bounce; preserve own board");
                return bounce;
            }
            if (desc == StringId(CardId.WidowAnchor, 0)) return stealAnchor;
            if (desc == StringId(CardId.Roze, 2)) return plannedRozeDecision?plannedRozeNegate!=null:Enemy.GetMonsters().Any(c => Threat(c) &&
                CompatibleRemoval(c, RemovalMethod.Negate, true, false));
            if (desc == StringId(CardId.Engage, 0)) return DefaultCheckWhetherBotCanDraw();
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int result=SelectOptionCore(options);
            Audit("option offered="+string.Join(",",options)+" selectedIndex="+result+" "+AuditState());return result;
        }
        private int SelectOptionCore(IList<int> options)
        {
            if(plannedOption>=0 && options.Contains(plannedOption)){int chosen=options.IndexOf(plannedOption);plannedOption=-1;return chosen;}
            // Alba Zoa's controller chooses between returning all Extra
            // bodies or sending half our Extra count from hand/Extra.
            int returnBoard=options.IndexOf(StringId(51522296,2));
            if(returnBoard>=0 && options.Contains(StringId(51522296,1)) &&
                Bot.GetMonsters().Count(c=>c.HasType(CardType.Link)||c.HasType(CardType.Fusion)||
                    c.HasType(CardType.Synchro)||c.HasType(CardType.Xyz))<=1 &&
                Bot.ExtraDeck.Count/2>=3)return returnBoard;
            int steal = options.IndexOf(StringId(CardId.Talent, 1));
            if (steal >= 0 && TalentStealTarget() != null)
            {
                Logger.DebugWriteLine("[SkyStriker2026:break] Talent take control for lethal or material");
                return steal;
            }
            int[] desired = { StringId(CardId.Vision, 2), StringId(CardId.Fallen, 1),
                StringId(CardId.Talent, 0), 1153 };
            foreach (int option in desired)
            {
                int index = options.IndexOf(option);
                if (index >= 0) return index;
            }
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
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
                Audit("PLAN_MISMATCH Link zone");InvalidateRoute();retainedWin.Clear();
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

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            var direct = attackers.FirstOrDefault(c => c.IsCode(CardId.Hayate) && c.CanDirectAttack && c.Attack >= Enemy.LifePoints);
            if (direct != null) return direct;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints)
            {
                var clear = attackers.FirstOrDefault(c => c.IsCode(through.Id) &&
                    (through.Action=="attack"&&c.IsCode(CardId.Hayate)&&c.CanDirectAttack||through.Action=="clear-attack"&&
                    defenders.Any(d=>SafeBattleRemoval(d,c.Attack))));
                if (clear != null) return clear;
            }
            var azalea=attackers.FirstOrDefault(c=>defenders.Any(d=>AzaleaBattleRemoval(c,d)));
            if(azalea!=null&&defenders.Count>0&&!attackers.Any(c=>defenders.Any(d=>SafeBattleRemoval(d,c.Attack))))
                return azalea;
            if (defenders.Any(c => c.IsFacedown() || BattleProtected(c)))
                return attackers.OrderByDescending(c => c.IsCode(CardId.Hayate) && c.CanDirectAttack)
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
            return attackers.OrderBy(c => c.IsCode(CardId.Roze) ? 0 : c.IsCode(CardId.Raye) ? 1 : 2)
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
            {
                var plan = CurrentFinish();
                ClientCard a = plan != null && plan.Action == "attack" ?
                    attackers.FirstOrDefault(c => c.IsCode(plan.Id)) : null;
                if (a == null) a = OnSelectAttacker(attackers, defenders);
                if (a != null)
                {
                    if (plan != null) Trace("replan attack " + a.Id + " potential=" + plan.Damage);
                    Audit("attack direct attacker="+AuditCard(a)+" "+AuditState());
                    return AI.Attack(a, null);
                }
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
            var plan=CurrentFinish();
            if(plan!=null&&plan.Damage>=Enemy.LifePoints&&attacker.IsCode(plan.Id))
            {
                if(plan.Action=="attack"&&attacker.IsCode(CardId.Hayate)&&attacker.CanDirectAttack)return AI.Attack(attacker,null);
                var chosen=plan.Target>=0?Enemy.GetMonsters().ElementAtOrDefault(plan.Target):null;
                if(plan.Action=="clear-attack"&&chosen!=null&&defenders.Contains(chosen)&&(SafeBattleRemoval(chosen,attacker.Attack)||AzaleaBattleRemoval(attacker,chosen)))
                    return AI.Attack(attacker,chosen);
            }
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

        public override bool OnSelectBattleDirectAttack(ClientCard attacker, bool preselectedAnswer)
        {
            if (attacker != null && attacker.IsCode(CardId.Hayate) && preselectedAnswer) return true;
            return base.OnSelectBattleDirectAttack(attacker, preselectedAnswer);
        }
    }
}
