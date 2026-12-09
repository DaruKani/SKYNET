// Offline assertions against the actual private simulator/dispatch methods.
// No duel server, cards.cdb, hidden card IDs or mocked scoring implementation.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;

public static class SkyStrikerRebuildEffects
{
    private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    private static Type botType,stateType,choiceType;
    private static object bot;
    private static int count;
    private static object New(Type type){return Activator.CreateInstance(type,true);}
    private static object State(){return New(stateType);}
    private static FieldInfo Field(object target,string name){return target.GetType().GetField(name,Flags);}
    private static void Set(object target,string name,object value){Field(target,name).SetValue(target,value);}
    private static T Get<T>(object target,string name){return (T)Field(target,name).GetValue(target);}
    private static object Call(string name,params object[] args)
    {
        var method=botType.GetMethod(name,Flags);
        return method.Invoke(method.IsStatic?null:bot,args);
    }
    private static void Check(string name,bool ok)
    {
        if(!ok)throw new Exception("FAIL "+name);
        count++;Console.WriteLine("PASS "+name);
    }
    private static int Desc(int id,int offset){return checked(id*16+offset);}
    private static void Summon(object state,bool extra){Call("RouteSpecialSummon",state,extra);}
    public static int Main(string[] args)
    {
        try
        {
            var asm=Assembly.LoadFrom(args[0]);
            botType=asm.GetType("WindBot.Game.AI.Decks.SkyStriker2026Executor",true);
            stateType=botType.GetNestedType("RouteState",Flags);
            choiceType=botType.GetNestedType("RouteChoice",Flags);
            bot=FormatterServices.GetUninitializedObject(botType);
            var duel=New(asm.GetType("WindBot.Game.Duel",true));
            var util=Activator.CreateInstance(asm.GetType("WindBot.Game.AI.AIUtil",true),new[]{duel});
            var executor=asm.GetType("WindBot.Game.AI.Executor",true);
            executor.GetProperty("Util",Flags).GetSetMethod(true).Invoke(bot,new[]{util});
            const int zero=76072561,azalea=98462037,token=52340445,roze=37351133;
            const int anchor=98338152,lemnisgate=34433770,talent=25311006;
            var s=State();
            Set(s,"MaxxActive",true);
            Set(s,"FuwalosActive",1);
            Summon(s,false);
            Check("Maxx draws for hand/GY/token summon; Fuwalos does not",Get<int>(s,"EnemyDraws")==1);
            Summon(s,true);
            Check("Both effects draw for a Deck/Extra summon event",Get<int>(s,"EnemyDraws")==3&&Get<int>(s,"DeckExtraSummonEvents")==1);
            Set(s,"EnemyDrawLocked",true);Summon(s,true);
            Check("Resolved Droll suppresses both draw effects",Get<int>(s,"EnemyDraws")==3);
            var two=State();Set(two,"FuwalosActive",2);Summon(two,true);
            Check("Two resolved Fuwalos count two cards",Get<int>(two,"EnemyDraws")==2);
            var f=State();Set(f,"FuwalosActive",1);Summon(f,false);
            Check("Fuwalos alone does not draw for GY/hand/token",Get<int>(f,"EnemyDraws")==0);
            var r=State();
            Get<Dictionary<int,int>>(r,"E")[azalea]=1;
            Set(r,"Lock",true);
            Check("Linkage restriction permits Azalea native Link Summon",(bool)Call("RouteReady",r,azalea));
            Set(r,"TyphonLocked",true);
            Check("Typhon restriction prevents extra summons",!(bool)Call("RouteReady",r,azalea));
            var h=State();Get<Dictionary<int,int>>(h,"H")[roze]=1;
            Call("RouteRozeSummonWindow",h,token);
            Check("Hornet token creates Roze hand trigger",Get<bool>(h,"PendingRozeHand"));
            Set(h,"PendingRozeHand",false);Set(h,"RozeHandUsed",true);
            Call("RouteRozeSummonWindow",h,token);
            Check("Roze hand HOPT respected",!Get<bool>(h,"PendingRozeHand"));
            var gy=State();Get<Dictionary<int,int>>(gy,"G")[lemnisgate]=1;
            Call("RouteLemnisgateWindow",gy);
            Check("Lemnisgate grave trigger becomes pending after valid summon",Get<bool>(gy,"PendingLemnisgateLink"));
            var beforeUse=(string)Call("RouteKey",gy);
            Set(gy,"PendingLemnisgateLink",false);Set(gy,"LemnisgateGraveUsed",true);
            Call("RouteLemnisgateWindow",gy);
            Check("Lemnisgate grave HOPT prevents another window",!Get<bool>(gy,"PendingLemnisgateLink"));
            Check("Lemnisgate grave HOPT changes state identity",beforeUse!=(string)Call("RouteKey",gy));
            // Native spell-zone capacity and Anti-Spell are distinct from MMZ restrictions.
            const int engage=63166095,raye=26077387,kagari=63288573,linkage=9726840;
            var field=State();
            Get<Dictionary<int,int>>(field,"H")[engage]=1;
            Check("Hand normal spell allowed with open spell slot",(bool)Call("RouteCanActivateSpell",field,engage,false));
            Check("Anti-Spell blocks spell activation from hand",!(bool)Call("RouteCanActivateSpell",field,engage,true));
            Get<Dictionary<int,int>>(field,"B")[linkage]=5;
            Check("Full backrow blocks spell activation from hand",!(bool)Call("RouteCanActivateSpell",field,engage,false));
            Get<Dictionary<int,int>>(field,"B")[linkage]=4;Get<Dictionary<int,int>>(field,"B")[engage]=1;
            Get<Dictionary<int,int>>(field,"L")[engage]=1;
            Check("Previously set spell can activate despite full backrow",(bool)Call("RouteCanActivateSpell",field,engage,true));
            var room=State();var bodies=Get<List<int>>(room,"Bodies");
            bodies.AddRange(new[]{zero,raye,roze,token,14558127});
            Check("Zero in EMZ and four MMZ bodies cannot split",!(bool)Call("RouteZeroHasRoom",room));
            Get<Dictionary<int,bool>>(room,"MainZoneOverrides")[zero]=true;
            Check("Zero in full MMZ does not free two zones",!(bool)Call("RouteZeroHasRoom",room));
            bodies.Remove(token);
            Check("Tributing MMZ Zero with one free slot provides two zones",(bool)Call("RouteZeroHasRoom",room));
            Get<Dictionary<int,int>>(room,"D")[raye]=1;Get<Dictionary<int,int>>(room,"D")[roze]=1;
            Check("Next-turn split is available with both pilots and room",(bool)Call("RouteZeroReadyNextTurn",room));
            Get<HashSet<int>>(room,"FaceDownBodies").Add(zero);
            Check("Face-down Zero cannot provide next-turn split",!(bool)Call("RouteZeroReadyNextTurn",room));
            // Lemnisgate selects equal monster/spell counts. Each distinct
            // multiset is legal; duplicate copies may be selected when present.
            var groups=(IEnumerable)Call("RouteRecycleGroups",new[]{engage,engage,linkage},0,2);
            int groupCount=0;bool doubleEngage=false,mixed=false;
            foreach(int[] group in groups){groupCount++;if(group[0]==engage&&group[1]==engage)doubleEngage=true;if(group[0]==engage&&group[1]==linkage)mixed=true;}
            Check("Recycle enumerates distinct multisets, including duplicates",groupCount==2&&doubleEngage&&mixed);
            Check("Two returned cards do not permit bounce",(int)Call("RouteBounceLimit",2)==0);
            Check("Four returned cards permit one bounce",(int)Call("RouteBounceLimit",4)==1);
            Check("Six returned cards permit two bounces",(int)Call("RouteBounceLimit",6)==2);
            var rec=State();var grave=Get<Dictionary<int,int>>(rec,"G");
            grave[kagari]=1;grave[raye]=1;grave[engage]=1;grave[linkage]=1;
            Set(rec,"Spells",3);Set(rec,"DeckRemaining",20);Set(rec,"RayeGY",true);
            Call("RouteRecycleOwn",rec,new[]{kagari,raye,engage,linkage});
            Check("Recycle moves Extra Deck and Main Deck cards to their correct zones",Get<Dictionary<int,int>>(rec,"E")[kagari]==1&&Get<Dictionary<int,int>>(rec,"D")[raye]==1&&Get<Dictionary<int,int>>(rec,"D")[engage]==1&&Get<Dictionary<int,int>>(rec,"D")[linkage]==1);
            Check("Recycle removes GY cards and updates remaining deck and spell threshold",grave.Count==0&&Get<int>(rec,"Spells")==1&&Get<int>(rec,"DeckRemaining")==23&&!Get<bool>(rec,"RayeGY"));
            var draw=State();var deck=Get<Dictionary<int,int>>(draw,"D");
            deck[engage]=3;deck[linkage]=1;Set(draw,"DeckRemaining",12);
            Call("RouteDrawUnknown",draw,1);
            Check("Unknown draw reduces guaranteed copies without inventing a hand card",deck[engage]==2&&!deck.ContainsKey(linkage)&&Get<Dictionary<int,int>>(draw,"H").Count==0);
            Check("Draw updates exact deck size and unknown credit",Get<int>(draw,"DeckRemaining")==11&&Get<int>(draw,"DrawCredit")==1&&Get<int>(draw,"UnknownDeckMoves")==1);
            var negated=stateType.GetMethod("Copy",Flags).Invoke(draw,null);
            Call("RouteLoseUnknownDeckCards",negated,10);
            Check("Desires cost can remove guaranteed access even if draw is negated",Get<Dictionary<int,int>>(negated,"D").Count==0&&Get<int>(negated,"DeckRemaining")==1&&Get<int>(negated,"DrawCredit")==1);
            Check("Cost branch does not mutate the source state",deck[engage]==2&&Get<int>(draw,"DeckRemaining")==11);
            var returned=Get<Dictionary<int,int>>(negated,"G");returned[linkage]=1;Set(negated,"Spells",1);
            Call("RouteRecycleOwn",negated,new[]{linkage});
            Check("A known returned card restores guaranteed deck access after unknown banishes",Get<Dictionary<int,int>>(negated,"D")[linkage]==1);
            const int shizuku=90673288;
            var ep=State();Get<List<int>>(ep,"Bodies").Add(shizuku);
            Get<Dictionary<int,int>>(ep,"D")[engage]=1;Get<Dictionary<int,int>>(ep,"D")[linkage]=1;
            Get<Dictionary<int,int>>(ep,"G")[linkage]=1;Set(ep,"CanSearch",true);
            Check("Old Shizuku body alone has no End Phase search",!((IEnumerable)Call("RouteShizukuSearches",ep)).GetEnumerator().MoveNext());
            Set(ep,"ShizukuSearchAvailable",true);
            var eligible=new List<int>();foreach(int id in (IEnumerable)Call("RouteShizukuSearches",ep))eligible.Add(id);
            Check("New Shizuku may search only a spell absent from GY",eligible.Count==1&&eligible[0]==engage);
            Set(ep,"DeckRemaining",2);
            var searched=Call("ApplyEndPhaseEffect",ep,shizuku,engage,false);
            Check("Shizuku End Phase transition moves one Deck card into hand",searched!=null&&Get<int>(searched,"DeckRemaining")==1&&Get<Dictionary<int,int>>(searched,"H")[engage]==1);
            Check("Shizuku transition consumes its window without changing source state",!Get<bool>(searched,"ShizukuSearchAvailable")&&Get<bool>(ep,"ShizukuSearchAvailable")&&Get<int>(ep,"DeckRemaining")==2);
            Check("Shizuku cannot search a spell already in GY",Call("ApplyEndPhaseEffect",ep,shizuku,linkage,false)==null);
            const int albion=87746184,fallen=30271097;
            var ae=State();Set(ae,"AlbionSent",true);Set(ae,"DeckRemaining",1);
            Get<Dictionary<int,int>>(ae,"G")[albion]=1;Get<Dictionary<int,int>>(ae,"D")[fallen]=1;
            var aset=Call("ApplyEndPhaseEffect",ae,albion,fallen,true);
            Check("Albion can Set under Droll without adding to hand",aset!=null&&Get<Dictionary<int,int>>(aset,"B")[fallen]==1&&Get<Dictionary<int,int>>(aset,"H").Count==0);
            Check("Albion Set consumes Deck copy, not a live Quick-Play",Get<int>(aset,"DeckRemaining")==0&&Get<Dictionary<int,int>>(aset,"L").Count==0&&!Get<bool>(aset,"AlbionSent"));
            Check("Albion cannot add to hand under Droll",Call("ApplyEndPhaseEffect",ae,albion,fallen,false)==null);
            Set(ae,"CanSearch",true);Get<Dictionary<int,int>>(ae,"B")[linkage]=5;
            Check("Albion cannot Set with full backrow",Call("ApplyEndPhaseEffect",ae,albion,fallen,true)==null);
            var ahand=Call("ApplyEndPhaseEffect",ae,albion,fallen,false);
            Check("Albion may add with full backrow if searching is legal",ahand!=null&&Get<Dictionary<int,int>>(ahand,"H")[fallen]==1);
            Set(ep,"CanSearch",false);
            Check("Droll prevents Shizuku End Phase search",!((IEnumerable)Call("RouteShizukuSearches",ep)).GetEnumerator().MoveNext());
            Set(ep,"CanSearch",true);Get<List<int>>(ep,"Bodies").Remove(shizuku);
            Call("RouteForgetBody",ep,shizuku);
            Check("Leaving field clears Shizuku search eligibility",!Get<bool>(ep,"ShizukuSearchAvailable"));
            var copy=stateType.GetMethod("Copy",Flags).Invoke(h,null);
            Get<Dictionary<int,int>>(copy,"H")[roze]=2;
            Get<Dictionary<int,int>>(copy,"R")[87746184]=1;
            Check("State copy does not alias hand or banished inventory",Get<Dictionary<int,int>>(h,"H")[roze]==1&&Get<Dictionary<int,int>>(h,"R").Count==0);
            Check("Banished Fusion distinguishes projected states",(string)Call("RouteKey",h)!=(string)Call("RouteKey",copy));
            var lock1=State();var lock2=State();Set(lock2,"FuwalosActive",1);
            Check("Fuwalos included in state identity",(string)Call("RouteKey",lock1)!=(string)Call("RouteKey",lock2));
            Set(lock2,"FuwalosActive",0);Set(lock2,"EnemyDrawLocked",true);
            Check("Droll draw lock included in state identity",(string)Call("RouteKey",lock1)!=(string)Call("RouteKey",lock2));
            Set(bot,"stealAnchor",true);
            Check("Anchor steal uses actual Lua yes/no description",(bool)Call("SelectYesNoCore",Desc(anchor,1)));
            Set(bot,"stealAnchor",false);
            Check("Anchor can deliberately decline control",!(bool)Call("SelectYesNoCore",Desc(anchor,1)));
            var cardType=asm.GetType("WindBot.Game.ClientCard",true);
            var list=(IList)New(typeof(List<>).MakeGenericType(cardType));
            Set(bot,"plannedBounce",list);
            Check("Lemnisgate optional bounce can be declined",!(bool)Call("SelectYesNoCore",Desc(lemnisgate,2)));
            var enemy=FormatterServices.GetUninitializedObject(cardType);
            cardType.GetProperty("Controller").SetValue(enemy,1,null);
            var location=cardType.GetProperty("Location");
            location.SetValue(enemy,Enum.Parse(location.PropertyType,"MonsterZone"),null);
            list.Add(enemy);
            Check("Lemnisgate planned enemy bounce uses actual Lua description",(bool)Call("SelectYesNoCore",Desc(lemnisgate,2)));
            for(int mode=1;mode<=3;mode++)
            {
                var action=New(choiceType);
                Set(action,"Id",talent);Set(action,"Mode",mode);
                Set(action,"Type",Enum.Parse(Field(action,"Type").FieldType,"Activate"));
                Set(action,"Target",-1);
                Check("Talent mode "+mode+" executes",(bool)Call("ExecutePlanned",action,null));
                var options=new List<int>{Desc(talent,3),Desc(talent,1),Desc(talent,2)};
                Check("Talent mode "+mode+" maps to offered description",options[(int)Call("SelectOptionCore",options)]==Desc(talent,mode));
            }
            // A pending response is attached to a particular activation, not
            // the card's name. A higher activation cannot be answered by a lower link.
            Check("Chain 3 answers activation at Chain 2",(bool)Call("IsLaterChainResponse",3,2,1));
            Check("Chain 2 cannot answer a later Chain 3 activation",!(bool)Call("IsLaterChainResponse",2,1,2));
            Check("Response to another effect of the same card is not a response to this activation",!(bool)Call("IsLaterChainResponse",4,1,2));
            Check("Reaction Pass beats an action with no positive value",!(bool)Call("BetterReactionValue",-1.0,0.0));
            Check("Positive interruption beats Pass",(bool)Call("BetterReactionValue",1.0,0.0));

            var finishType=botType.GetNestedType("FinishState",Flags);
            var finishBodyType=botType.GetNestedType("FinishBody",Flags);
            var blockerType=botType.GetNestedType("FinishBlocker",Flags);
            var finishPlanType=botType.GetNestedType("FinishPlan",Flags);
            var stop=New(finishPlanType);
            var clearPlan=New(finishPlanType);Set(clearPlan,"BoardGain",900);Set(clearPlan,"Steps",1);
            Check("Battle planner can prefer zero-damage board clearance to Pass",(bool)Call("BetterFinish",clearPlan,stop,8000));
            var waste=New(finishPlanType);Set(waste,"Damage",500);Set(waste,"ResourceLoss",900);Set(waste,"Steps",1);
            Check("Battle planner declines resource loss for negligible chip damage",!(bool)Call("BetterFinish",waste,stop,8000));
            var lethalPlan=New(finishPlanType);Set(lethalPlan,"Damage",8000);Set(lethalPlan,"ResourceLoss",10000);
            Check("Actual lethal outranks nonlethal board preservation",(bool)Call("BetterFinish",lethalPlan,clearPlan,8000));

            var fight=New(finishType);Set(fight,"LP",8000);Set(fight,"Spells",1);Set(fight,"RemainingBlockers",1);
            var ownBodies=Get<IList>(fight,"Bodies");
            var az=New(finishBodyType);Set(az,"Id",azalea);Set(az,"Atk",1500);Set(az,"SkyAce",true);Set(az,"CanSacrifice",true);ownBodies.Add(az);
            var blocker=New(blockerType);Set(blocker,"Strength",3000);Set(blocker,"Known",true);Set(blocker,"AttackPosition",true);
            Set(blocker,"Destroyable",true);Set(blocker,"TargetDestroyable",true);Set(blocker,"BattleRemovable",true);Set(blocker,"BoardValue",1000);
            Get<IList>(fight,"Blockers").Add(blocker);
            var azEdges=new List<object>();foreach(var edge in (IEnumerable)Call("FinishAttackEdges",fight,0,1))azEdges.Add(edge);
            Check("Azalea can remove a stronger blocker without fabricating damage",azEdges.Count==1&&Get<string>(azEdges[0],"Action")=="azalea-attack"&&Get<int>(azEdges[0],"Damage")==0&&Get<int>(azEdges[0],"BoardGain")==1000);
            Check("Azalea evaluation keeps original GY spell inventory",Get<int>(fight,"Spells")==1);
            Set(fight,"AzaleaSpent",true);
            Check("Azalea cannot use the battle effect twice",!((IEnumerable)Call("FinishAttackEdges",fight,0,1)).GetEnumerator().MoveNext());
            Set(fight,"AzaleaSpent",false);Set(fight,"Spells",0);
            Check("Azalea cannot destroy without a spell to banish",!((IEnumerable)Call("FinishAttackEdges",fight,0,1)).GetEnumerator().MoveNext());

            var am=New(finishBodyType);Set(am,"Id",25072579);Set(am,"Atk",1500);Set(am,"SkyAce",true);Set(am,"CanSacrifice",true);
            ownBodies.Clear();ownBodies.Add(am);
            var protectedAce=New(finishBodyType);Set(protectedAce,"Id",roze);Set(protectedAce,"Atk",1500);Set(protectedAce,"SkyAce",true);Set(protectedAce,"CanSacrifice",true);Set(protectedAce,"DestructionProtected",true);ownBodies.Add(protectedAce);
            object safeTrade=null;foreach(var edge in (IEnumerable)Call("FinishAttackEdges",fight,0,1))if(Get<int>(edge,"SacrificeIndex")==1)safeTrade=edge;
            Check("Amatsu models a protected own Ace as an explicit sacrifice choice",safeTrade!=null&&Get<int>(safeTrade,"ResourceLoss")==0&&Get<int>(safeTrade,"BoardGain")==1000);
            Check("Amatsu projection does not mutate original body inventory",ownBodies.Count==2);
            Set(fight,"AmatsuSpent",true);
            Check("Amatsu battle effect HOPT is enforced",!((IEnumerable)Call("FinishAttackEdges",fight,0,1)).GetEnumerator().MoveNext());

            Console.WriteLine("PASS "+count+" model/dispatch assertions");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
