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
            Console.WriteLine("PASS "+count+" model/dispatch assertions");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
