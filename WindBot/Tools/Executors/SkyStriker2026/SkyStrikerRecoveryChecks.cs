using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Reconstructed observed-state/dispatcher fixtures, NOT an ocgcore replay.
// Actual Lua-backed companion cases are run separately. No unknown hand or
// facedown identities from the supplied logs are populated in these fixtures.
internal static class SkyStrikerRecoveryChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static |
        BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<object> Results = new List<object>();
    private static int Failures;
    private sealed class Fixture
    {
        public Duel Duel = new Duel();
        public GameAI AI;
        public SkyStriker2026Executor Bot;
        public Fixture(int turn = 15, int player = 1)
        {
            for (int i = 0; i < 2; i++)
            {
                Duel.Fields[i].Init(0, 0, i);
                Duel.Fields[i].LifePoints = 8000;
                Duel.Fields[i].SetInitialDeck(new List<NamedCard>());
            }
            Duel.Turn = turn;
            Duel.Player = player;
            Duel.Phase = DuelPhase.Main1;
            AI = new GameAI(new GameClient(new WindBotInfo { Name = "RecoveryQA",
                Dialog = "default", Chat = false }), Duel);
            Bot = new SkyStriker2026Executor(AI, Duel);
            AI.Executor = Bot;
        }
        public void BindBundledScript(int id)
        {
            // Offline fixtures have no MDPro4 installation. Verify against the
            // repository Lua bytes, not an unverified packaged KB snapshot.
            string name = "c" + id + ".lua";
            for (var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null; d = d.Parent)
            {
                string source = Path.Combine(d.FullName, "DeckWorkshop", "Data", "standard", "scripts", name);
                if (!File.Exists(source)) continue;
                ((Dictionary<string,string>)Field(Bot,"scriptSources"))[name] = source;
                ((System.Collections.IDictionary)Field(Bot,"luaProfiles")).Remove(id);
                return;
            }
            throw new FileNotFoundException("Bundled Lua fixture missing: " + name);
        }
        public ClientCard Add(int id, int player, CardLocation location, int zone = 0)
        {
            var c = new ClientCard(id, location, zone, (int)CardPosition.FaceUpAttack);
            c.Controller = player;
            foreach (string p in new[] { "Type", "Attack", "Defense", "Attribute", "Race", "Level" })
                typeof(ClientCard).GetProperty(p).SetValue(c,
                    c.Data.GetType().GetProperty(p).GetValue(c.Data, null), null);
            Set(c, "LinkCount", c.HasType(CardType.Link) ? c.Level : 0);
            Set(c, "ProcCompleted", 1);
            var field = Duel.Fields[player];
            if (location == CardLocation.MonsterZone) field.MonsterZone[zone] = c;
            else if (location == CardLocation.SpellZone) field.SpellZone[zone] = c;
            else if (location == CardLocation.Hand) field.Hand.Add(c);
            else if (location == CardLocation.Grave) field.Graveyard.Add(c);
            else if (location == CardLocation.Extra) field.ExtraDeck.Add(c);
            return c;
        }
        public ChainInfo Chain(ClientCard c, int offset, params ClientCard[] targets)
        {
            var info = new ChainInfo(c, c.Controller, c.Id * 16 + offset);
            foreach (var t in targets) info.Targets.Add(t);
            Duel.CurrentChain.Add(c);
            Duel.CurrentChainInfo.Add(info);
            Duel.LastChainPlayer = c.Controller;
            return info;
        }
        public int Offer(params ClientCard[] cards)
        {
            return AI.OnSelectChain(cards, cards.Select(c => c.Id * 16).ToList(),
                cards.Select(c => false).ToList());
        }
        public bool Handler(string method, ClientCard c, int offset = 0)
        {
            Bot.SetCard(ExecutorType.Activate, c, c.Id * 16 + offset);
            return (bool)Call(Bot, method);
        }
    }
    private static object Call(object o, string method, params object[] args)
    {
        return o.GetType().GetMethod(method, Flags).Invoke(o, args);
    }
    private static void Set(object o, string name, object value)
    {
        o.GetType().GetProperty(name, Flags).SetValue(o, value, null);
    }
    private static void Check(string name, string evidence, string expected, Func<object> run)
    {
        object actual;
        try { actual = run(); }
        catch (Exception e) { actual = "ERROR: " + e.GetBaseException().Message; }
        bool pass = Convert.ToString(actual) == expected;
        if (!pass) Failures++;
        Results.Add(new { name, evidence, expected, actual, passed = pass });
        Console.WriteLine((pass ? "PASS " : "FAIL ") + name + " actual=" + actual);
    }
    private static Fixture Otk()
    {
        var f = new Fixture(2, 0);
        foreach (int id in new[] { 76072561, 63288573, 8491308, 90673288 })
            f.Add(id, 0, CardLocation.Extra);
        f.Add(26077387, 0, CardLocation.Grave);
        f.Add(37351133, 0, CardLocation.Grave);
        return f;
    }
    private static object Field(object target,string name)
    {
        return target.GetType().GetField(name,Flags).GetValue(target);
    }
    private static void Put(object target,string name,object value)
    {
        target.GetType().GetField(name,Flags).SetValue(target,value);
    }
    private static Dictionary<int,int> Map(object state,string name)
    {
        return (Dictionary<int,int>)Field(state,name);
    }
    private static object OpeningState(Fixture f)
    {
        object state=Call(f.Bot,"RouteSnapshot");
        Map(state,"H")[63166095]=1;
        foreach(var p in new Dictionary<int,int>{{63166095,2},{52340444,1},{9726840,3},
            {26077387,3},{37351133,2},{34433770,2},{98338152,3}})
            Map(state,"D")[p.Key]=p.Value;
        foreach(var p in new Dictionary<int,int>{{76072561,3},{63288573,3},{8491308,1},
            {90673288,1},{25072579,1},{75147529,1}})
            Map(state,"E")[p.Key]=p.Value;
        Put(state,"DeckRemaining",35);
        Put(state,"CanSearch",true);Put(state,"CanDraw",true);
        return state;
    }
    private static object WitnessGoal(Fixture f,object state,int depth)
    {
        object pair=Call(f.Bot,"GuideOpening",state,depth);
        return pair.GetType().GetProperty("Key").GetValue(pair,null);
    }
    private static object Endboard(Fixture f,object state)
    {
        for(int stage=0;stage<8;stage++)
        {
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",state)).Cast<object>();
            object edge=edges.FirstOrDefault(a=>(bool)Call(f.Bot,"GuideOpeningEdge",a,stage)&&
                (stage!=5||!(bool)Field(a,"FromGrave")));
            if(edge==null)throw new InvalidOperationException("Game8 edge missing at stage "+stage);
            state=Field(edge,"Success");
        }
        return state;
    }
    private static Fixture FallenOpening(out ClientCard fallen,out ClientCard link,out ClientCard blocker)
    {
        var f=new Fixture(2,0);
        f.Duel.Fields[0].SetInitialDeck(new[]{NamedCard.Get(26077387),NamedCard.Get(37351133),
            NamedCard.Get(9726840),NamedCard.Get(63166095)});
        foreach(int id in new[]{76072561,63288573,8491308,90673288})f.Add(id,0,CardLocation.Extra);
        f.Add(35261759,0,CardLocation.Grave);
        f.Add(87746184,0,CardLocation.Grave);
        f.Add(98338152,0,CardLocation.Hand);
        fallen=f.Add(30271097,0,CardLocation.SpellZone);
        link=f.Add(9726840,0,CardLocation.Hand);
        blocker=f.Add(3431737,1,CardLocation.MonsterZone);
        return f;
    }
    private static void CheckArenaKnowledge(int id, CardLocation location, int offset, string expected)
    {
        Check("Arena KB source-matched classification "+id+" zone="+location+" offset="+offset,
            "Bundled Lua revision and activation snapshot; not native effect legality","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(id);
            var c=f.Add(id,1,location,0);
            var p=Call(f.Bot,"Profile",id);
            return (bool)Field(p,"ScriptMatched")&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(c,1,offset<0?0:id*16+offset)).ToString()==expected;
        });
    }
    private static void AuditArenaBacklog()
    {
        Check("Arena KB full queue runtime lookup coverage",
            "All observed IDs; packaged profile lookup plus bundled script comparison; not semantic or native certification","True",()=>{
            string queue=null;
            for(var d=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);d!=null;d=d.Parent)
            {
                string candidate=Path.Combine(d.FullName,"WindBot","Knowledge","arena-review-queue.json");
                if(File.Exists(candidate)){queue=candidate;break;}
            }
            if(queue==null)throw new FileNotFoundException("Arena review queue not found");
            var root=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(queue));
            var rows=((object[])root["cards"]).Cast<Dictionary<string,object>>().ToList();
            var f=new Fixture(2,0);
            var missing=new List<int>();var noSource=new List<int>();var noLiveProfile=new List<int>();
            var sourceBound=new List<int>();int packaged=0;
            foreach(var row in rows)
            {
                int id=Convert.ToInt32(row["id"]);
                var p=Call(f.Bot,"Profile",id);
                bool has=(bool)Field(p,"Found");
                if(has)packaged++;else missing.Add(id);
                try{f.BindBundledScript(id);}
                catch(FileNotFoundException){noSource.Add(id);continue;}
                p=Call(f.Bot,"Profile",id);
                if((bool)Field(p,"ScriptMatched"))sourceBound.Add(id);
                if(!(bool)Field(p,"Found"))noLiveProfile.Add(id);
            }
            Console.WriteLine("ARENA_KB_AUDIT total="+rows.Count+" packaged="+packaged+
                " sourceBound="+sourceBound.Count+" missingPackaged="+string.Join(",",missing)+
                " noBundledSource="+string.Join(",",noSource)+" noLiveProfile="+string.Join(",",noLiveProfile));
            // Missing packaged entries are not automatically missing at runtime:
            // the bot can parse the selected live Lua. Do not silently count an
            // empty profile as successful coverage when neither layer works.
            var uncovered=missing.Where(id=>noSource.Contains(id)||noLiveProfile.Contains(id)).ToList();
            Console.WriteLine("ARENA_KB_AUDIT uncovered="+string.Join(",",uncovered));
            return rows.Count>0&&rows.Select(row=>Convert.ToInt32(row["id"])).Distinct().Count()==rows.Count&&uncovered.Count==0;
        });
    }
    private static void RunArenaPriorityKnowledge()
    {
        AuditArenaBacklog();
        CheckArenaKnowledge(32731036,CardLocation.Hand,-1,"Engine");
        CheckArenaKnowledge(32731036,CardLocation.MonsterZone,-1,"Engine");
        CheckArenaKnowledge(27053506,CardLocation.SpellZone,-1,"Damage");
        CheckArenaKnowledge(50907446,CardLocation.MonsterZone,0,"Counter");
        CheckArenaKnowledge(50907446,CardLocation.Grave,1,"Engine");
        CheckArenaKnowledge(86132414,CardLocation.SpellZone,0,"Engine");
        CheckArenaKnowledge(86132414,CardLocation.SpellZone,1,"BattleInterference");
        CheckArenaKnowledge(86132414,CardLocation.Grave,2,"Engine");
        CheckArenaKnowledge(8324284,CardLocation.SpellZone,0,"BattleInterference");
        CheckArenaKnowledge(8324284,CardLocation.SpellZone,1,"Counter");
        CheckArenaKnowledge(16528181,CardLocation.SpellZone,1,"Removal");
        CheckArenaKnowledge(16528181,CardLocation.SpellZone,-1,"Persistent");
        CheckArenaKnowledge(62256492,CardLocation.SpellZone,-1,"Persistent");
        CheckArenaKnowledge(8240199,CardLocation.MonsterZone,-1,"Engine");
        CheckArenaKnowledge(8240199,CardLocation.Hand,-1,"Engine");
        CheckArenaKnowledge(8567955,CardLocation.MonsterZone,0,"Engine");
        CheckArenaKnowledge(8567955,CardLocation.Removed,1,"Engine");
        CheckArenaKnowledge(85742772,CardLocation.SpellZone,-1,"Persistent");
        CheckArenaKnowledge(95515789,CardLocation.Hand,-1,"Engine");
        CheckArenaKnowledge(95515789,CardLocation.MonsterZone,-1,"Engine");
        CheckArenaKnowledge(95515789,CardLocation.Grave,-1,"Engine");
        CheckArenaKnowledge(54842941,CardLocation.SpellZone,0,"Removal");
        CheckArenaKnowledge(54842941,CardLocation.Hand,1,"Engine");
        CheckArenaKnowledge(54842941,CardLocation.MonsterZone,2,"Counter");
        CheckArenaKnowledge(54842941,CardLocation.MonsterZone,3,"BattleInterference");
        Check("Arena KB Cartesia quick fusion Main1/Main2 only",
            "Actual Lua hash; potential Fusion is not guaranteed available","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(95515789);
            var c=f.Add(95515789,1,CardLocation.MonsterZone,0);
            bool main1=(bool)Call(f.Bot,"PublicQuickFusion",c);
            f.Duel.Phase=DuelPhase.Main2;
            bool main2=(bool)Call(f.Bot,"PublicQuickFusion",c);
            f.Duel.Phase=DuelPhase.End;
            return main1&&main2&&!(bool)Call(f.Bot,"PublicQuickFusion",c);
        });
        Check("Arena KB Horus Sarcophagus non-target destruction only",
            "Source hash; non-target destruction is blocked, targeting and banish remain distinct","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(16528181);
            f.Add(16528181,1,CardLocation.SpellZone,0);
            var horus=f.Add(84941194,1,CardLocation.MonsterZone,0);
            var other=f.Add(89631139,1,CardLocation.MonsterZone,1);
            return (bool)Call(f.Bot,"PublicNonTargetDestructionProtection",horus)&&
                !(bool)Call(f.Bot,"PublicNonTargetDestructionProtection",other)&&
                !(bool)Call(f.Bot,"EffectDestructionProtected",horus);
        });

        CheckArenaKnowledge(16625614,CardLocation.SpellZone,-1,"Persistent");
        CheckArenaKnowledge(41999284,CardLocation.MonsterZone,-1,"BattleInterference");
        CheckArenaKnowledge(41999284,CardLocation.Grave,-1,"Engine");
        CheckArenaKnowledge(73542331,CardLocation.MonsterZone,0,"Engine");
        CheckArenaKnowledge(73542331,CardLocation.MonsterZone,1,"Engine");
        CheckArenaKnowledge(94212438,CardLocation.SpellZone,0,"Engine");
        CheckArenaKnowledge(85562745,CardLocation.SpellZone,0,"Damage");
        CheckArenaKnowledge(25801745,CardLocation.MonsterZone,-1,"Engine");
        CheckArenaKnowledge(25801745,CardLocation.Grave,-1,"Engine");
        CheckArenaKnowledge(95072744,CardLocation.MonsterZone,0,"Unknown");
        CheckArenaKnowledge(95072744,CardLocation.Grave,1,"Engine");
        CheckArenaKnowledge(27541563,CardLocation.SpellZone,1,"Counter");
        CheckArenaKnowledge(8852158,CardLocation.MonsterZone,0,"BattleInterference");
        CheckArenaKnowledge(8852158,CardLocation.Grave,1,"Engine");
        CheckArenaKnowledge(27381364,CardLocation.MonsterZone,-1,"Engine");
        CheckArenaKnowledge(53582587,CardLocation.SpellZone,-1,"Removal");
        CheckArenaKnowledge(7733560,CardLocation.MonsterZone,1,"Engine");
        CheckArenaKnowledge(29432356,CardLocation.SpellZone,0,"Engine");
        CheckArenaKnowledge(29432356,CardLocation.MonsterZone,3,"Engine");
        CheckArenaKnowledge(36361633,CardLocation.SpellZone,-1,"BattleInterference");
        CheckArenaKnowledge(17621695,CardLocation.SpellZone,1,"Engine");
        CheckArenaKnowledge(6637331,CardLocation.Hand,-1,"Removal");
        CheckArenaKnowledge(6637331,CardLocation.Grave,-1,"Removal");
        CheckArenaKnowledge(29401950,CardLocation.SpellZone,-1,"Removal");
        CheckArenaKnowledge(36975314,CardLocation.SpellZone,-1,"Removal");
        CheckArenaKnowledge(50251045,CardLocation.Hand,0,"Engine");
        CheckArenaKnowledge(50251045,CardLocation.MonsterZone,1,"Damage");
        CheckArenaKnowledge(50251045,CardLocation.Grave,2,"BattleInterference");
        CheckArenaKnowledge(62279055,CardLocation.SpellZone,-1,"Damage");
        Check("Arena KB Spright Elf linked protection only on its actual arrows",
            "Linked-group Lua predicate; linked enemy target forbidden, unlinked allowed, disabled source lifts protection","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(27381364);
            var elf=f.Add(27381364,1,CardLocation.MonsterZone,5);
            Set(elf,"LinkMarker",(int)(CardLinkMarker.BottomLeft|CardLinkMarker.BottomRight));
            var linked=f.Add(89631139,1,CardLocation.MonsterZone,0);
            var unlinked=f.Add(89631139,1,CardLocation.MonsterZone,1);
            return (bool)Call(f.Bot,"PublicStandingProtection",linked,"EFFECT_CANNOT_BE_EFFECT_TARGET")&&
                !(bool)Call(f.Bot,"PublicStandingProtection",unlinked,"EFFECT_CANNOT_BE_EFFECT_TARGET")&&
                !(bool)Call(f.Bot,"PublicStandingProtection",elf,"EFFECT_CANNOT_BE_EFFECT_TARGET");
        });
        Check("Arena KB Michion destruction immunity is not blanket effect immunity",
            "Unconditional Lua EFFECT_INDESTRUCTABLE_EFFECT does not prohibit banish/bounce","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(7733560);
            var c=f.Add(7733560,1,CardLocation.MonsterZone,0);
            return (bool)Call(f.Bot,"EffectDestructionProtected",c)&&
                !(bool)Call(f.Bot,"EffectImmune",c,true);
        });
        Check("Arena KB Grysta grave effect cannot be inferred from a field snapshot",
            "Wrong explicit activation zone must not inherit grave Fusion","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(95072744);
            var c=f.Add(95072744,1,CardLocation.MonsterZone,0);
            return !((System.Collections.IEnumerable)Call(f.Bot,"ChainKnowledge",new ChainInfo(c,1,95072744*16+1))).Cast<object>().Any();
        });
    }
    private static object NewRouteChoice(int id, ExecutorType type)
    {
        var c=Activator.CreateInstance(typeof(SkyStriker2026Executor).GetNestedType("RouteChoice",Flags),true);
        Put(c,"Id",id);Put(c,"Type",type);return c;
    }
    private static object NewWinWitness(Fixture f,object edge,string goal)
    {
        var type=typeof(SkyStriker2026Executor).GetNestedType("WinWitness",Flags);
        var w=Activator.CreateInstance(type,true);
        Put(w,"Action",Call(f.Bot,"WitnessActionKey",edge));
        Put(w,"Goal",Enum.Parse(typeof(SkyStriker2026Executor).GetNestedType("RouteObjective",Flags),goal));
        return w;
    }
    private static ClientCard PublicJudgment(Fixture f)
    {
        var trap=f.Add(41420027,1,CardLocation.SpellZone);
        Set(trap,"Position",(int)CardPosition.FaceDownDefence);
        ((Dictionary<ClientCard,int>)Field(f.Bot,"knownEnemySets"))[trap]=41420027;
        return trap;
    }
    private static void RunV51ActionModelChecks()
    {
        Check("V51 Zero enumerates all four Deck/GY pilot source pairs",
            "Both pilots present in Deck and GY; preserve chosen sources and inventory","True",()=>{
            var f=new Fixture(2,0);f.Add(76072561,0,CardLocation.MonsterZone,5);
            f.Add(26077387,0,CardLocation.Grave);f.Add(37351133,0,CardLocation.Grave);
            var n=Call(f.Bot,"RouteSnapshot");Map(n,"D")[26077387]=1;Map(n,"D")[37351133]=1;Put(n,"DeckRemaining",10);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .Where(a=>(int)Field(a,"Id")==76072561&&(int)Field(a,"SelfDestroy")==0&&(int)Field(a,"Target")==-1).ToList();
            return edges.Count==4&&edges.Select(a=>(int)Field(a,"SplitSources")).Distinct().Count()==4&&
                edges.All(a=>{
                    int sources=(int)Field(a,"SplitSources");var q=Field(a,"Success");
                    return Map(q,"G").ContainsKey(26077387)==((sources&1)==0)&&
                        Map(q,"G").ContainsKey(37351133)==((sources&2)==0)&&
                        Map(q,"D").ContainsKey(26077387)==((sources&1)!=0)&&
                        Map(q,"D").ContainsKey(37351133)==((sources&2)!=0)&&
                        (int)Field(q,"DeckRemaining")==10-((sources&1)==0?1:0)-((sources&2)==0?1:0)&&
                        (int)Field(q,"SummonEvents")==1;
                });
        });
        Check("V51 Zero selection follows planned Deck/GY pair",
            "Native select prompt receives exact planned source, not grave-first fallback","True",()=>{
            var f=new Fixture(2,0);var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);
            var rg=f.Add(26077387,0,CardLocation.Grave);var zg=f.Add(37351133,0,CardLocation.Grave);
            var rd=new ClientCard(26077387,CardLocation.Deck,0,(int)CardPosition.FaceDownDefence);
            var zd=new ClientCard(37351133,CardLocation.Deck,0,(int)CardPosition.FaceDownDefence);
            Put(f.Bot,"plannedSplitSources",2);f.Chain(zero,1);
            var picked=(IList<ClientCard>)Call(f.Bot,"SelectCardCore",new List<ClientCard>{rg,zg,rd,zd},2,2,HintMsg.SpSummon,false);
            return picked.Count==2&&picked.Contains(rd)&&picked.Contains(zg);
        });
        Check("V51 Roze hand trigger exists only after qualifying summon",
            "Normal Raye opens window; declining for another action expires it","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.Hand);f.Add(37351133,0,CardLocation.Hand);
            f.Add(70368879,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"DeckRemaining",10);
            Func<object,object[]> edges=s=>((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>().ToArray();
            if(edges(n).Any(a=>(int)Field(a,"Id")==37351133&&(int)Field(a,"Mode")==2))return false;
            var normal=edges(n).First(a=>(int)Field(a,"Id")==26077387&&(ExecutorType)Field(a,"Type")==ExecutorType.Summon);
            var q=Field(normal,"Success");var trigger=edges(q).First(a=>(int)Field(a,"Id")==37351133&&(int)Field(a,"Mode")==2);
            var summoned=Field(trigger,"Success");
            var draw=edges(q).First(a=>(int)Field(a,"Id")==70368879);
            return (bool)Field(summoned,"RozeHandUsed")&&!Map(summoned,"H").ContainsKey(37351133)&&
                ((List<int>)Field(summoned,"Bodies")).Contains(37351133)&&
                !edges(Field(draw,"Success")).Any(a=>(int)Field(a,"Id")==37351133&&(int)Field(a,"Mode")==2);
        });
        Check("V51 grave Roze only triggers when opposing EMZ monster leaves by our effect",
            "Roze GY event requires EMZ, not an ordinary MMZ departure or control change","True",()=>{
            var f=new Fixture(2,0);f.Add(37351133,0,CardLocation.Grave);
            f.Add(89631139,1,CardLocation.MonsterZone,0);f.Add(84815190,1,CardLocation.MonsterZone,5);
            var n=Call(f.Bot,"RouteSnapshot");var mm=Call(n,"Copy");var em=Call(n,"Copy");
            var departure=n.GetType().DeclaringType.GetNestedType("Departure",Flags);
            var leave=Enum.Parse(departure,"Leave");
            Call(f.Bot,"RouteRemoveCore",mm,0,false,false,leave);Call(f.Bot,"RouteRemoveCore",em,1,false,false,leave);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",em)).Cast<object>();
            return !(bool)Field(mm,"PendingRozeGrave")&&(bool)Field(em,"PendingRozeGrave")&&
                edges.Any(a=>(int)Field(a,"Id")==37351133&&(int)Field(a,"Mode")==3&&
                    (bool)Field(Field(a,"Success"),"RozeGraveUsed"));
        });
        Check("V51 Raye grave revival is conditional and consumes its own once per turn",
            "No free GY special; qualifying opponent removal opens one window","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.Grave);
            var n=Call(f.Bot,"RouteSnapshot");
            Func<object,object[]> edges=s=>((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>().ToArray();
            if(edges(n).Any(a=>(int)Field(a,"Id")==26077387&&(int)Field(a,"Mode")==1))return false;
            Put(n,"PendingRayeRevive",true);
            var a1=edges(n).First(a=>(int)Field(a,"Id")==26077387&&(int)Field(a,"Mode")==1);
            var q=Field(a1,"Success");
            return (bool)Field(q,"RayeReviveUsed")&&!(bool)Field(q,"RayeGY")&&
                ((List<int>)Field(q,"Bodies")).Contains(26077387)&&!(bool)Field(q,"PendingRayeRevive");
        });
        Check("V51 Droplet sends hand and field cards for two exact negates",
            "Pay both costs even on failure; monster+spell response lock; no fabricated third target","True",()=>{
            var f=new Fixture(2,0);f.Add(24299458,0,CardLocation.Hand);
            f.Add(14558127,0,CardLocation.Hand);f.Add(70368879,0,CardLocation.SpellZone);
            f.Add(84815190,1,CardLocation.MonsterZone,0);f.Add(89631139,1,CardLocation.MonsterZone,1);
            PublicJudgment(f);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"Counters",7);
            var enemies=(System.Collections.IEnumerable)Field(f.Bot,"routeEnemies");
            foreach(var e in enemies.Cast<object>().Where(e=>(bool)Field(e,"Monster")))Put(e,"NegateSpell",true);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .Where(a=>(int)Field(a,"Id")==24299458&&(ExecutorType)Field(a,"Type")==ExecutorType.Activate);
            var a2=edges.First(a=>((int[])Field(a,"DropletTargets")).Length==2);
            var q=Field(a2,"Success");var fail=Field(a2,"Failure");
            return (int)Field(a2,"DropletLockTypes")==((int)CardType.Monster|(int)CardType.Spell)&&
                (int)Field(q,"Muted")==3&&(int)Field(q,"HalfAttack")==3&&!Map(q,"H").ContainsKey(14558127)&&
                !Map(q,"B").ContainsKey(70368879)&&Map(q,"G").ContainsKey(14558127)&&Map(q,"G").ContainsKey(70368879)&&
                fail!=null&&(int)Field(fail,"Muted")==0&&Map(fail,"G").ContainsKey(14558127)&&Map(fail,"G").ContainsKey(70368879);
        });
        Check("V51 linked MMZ is legal while EMZ occupied, but unrelated MMZ is not",
            "Real link arrows plus occupied zones constrain projected native summon","True",()=>{
            var f=new Fixture(2,0);var link=f.Add(63288573,0,CardLocation.MonsterZone,5);
            f.Add(26077387,0,CardLocation.MonsterZone,4);
            var n=Call(f.Bot,"RouteSnapshot");
            var zones=((System.Collections.IEnumerable)Call(f.Bot,"RouteLinkZones",n,false)).Cast<int>().ToArray();
            int expected=(int)Call(f.Bot,"RouteOwnLinkedMMZ",n,63288573,5)&15;
            return zones.All(z=>z<5)&&zones.Aggregate(0,(mask,z)=>mask|(1<<z))==expected&&
                !((System.Collections.IEnumerable)Call(f.Bot,"RouteLinkZones",n,true)).Cast<int>().Any();
        });
        Check("V51 enemy EMZ occupancy excludes mirrored shared zone",
            "Opponent sequence 5 occupies own sequence 6; cannot use both EMZs","True",()=>{
            var f=new Fixture(2,0);f.Add(63288573,1,CardLocation.MonsterZone,5);
            var n=Call(f.Bot,"RouteSnapshot");
            var zones=((System.Collections.IEnumerable)Call(f.Bot,"RouteLinkZones",n,true)).Cast<int>().ToArray();
            return zones.SequenceEqual(new[]{5});
        });
    }
    private static void RunV50ActionModelChecks()
    {
        RunV51ActionModelChecks();
        Check("V50 actual MMZ Link does not enable empty-main-zone spells",
            "Returned Camellia or other Link in MMZ, not its default Extra zone","True",()=>{
            var f=new Fixture(2,0);f.Add(63013339,0,CardLocation.MonsterZone,2);
            f.Add(63166095,0,CardLocation.Hand);var n=Call(f.Bot,"RouteSnapshot");
            Map(n,"D")[26077387]=1;
            return n!=null&&!(bool)Call(f.Bot,"RouteOpen",n)&&
                !((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                    .Any(x=>(int)Field(x,"Id")==63166095&&(ExecutorType)Field(x,"Type")==ExecutorType.Activate);
        });
        Check("V50 actual EMZ TY-PHON permits empty-main-zone spell",
            "Native zone, not Xyz type, decides whether our MMZ is occupied","True",()=>{
            var f=new Fixture(2,0);f.Add(93039339,0,CardLocation.MonsterZone,5);
            f.Add(63166095,0,CardLocation.Hand);var n=Call(f.Bot,"RouteSnapshot");
            Map(n,"D")[26077387]=1;
            return n!=null&&(bool)Call(f.Bot,"RouteOpen",n)&&
                ((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                    .Any(x=>(int)Field(x,"Id")==63166095&&(ExecutorType)Field(x,"Type")==ExecutorType.Activate);
        });
        Check("V50 zone overrides survive copy and separate otherwise identical states",
            "BFS must not merge a body in Main Zone with the same body in Extra Zone","True",()=>{
            var f=new Fixture(2,0);f.Add(63013339,0,CardLocation.MonsterZone,2);
            var n=Call(f.Bot,"RouteSnapshot");var q=Call(n,"Copy");
            ((Dictionary<int,bool>)Field(q,"MainZoneOverrides")).Clear();
            return !(bool)Call(f.Bot,"RouteOpen",n)&&(bool)Call(f.Bot,"RouteOpen",q)&&
                !Equals(Call(f.Bot,"RouteKey",n),Call(f.Bot,"RouteKey",q));
        });
        Check("V50 sending another copy from deck does not erase existing body state",
            "Mill Raye while same-name disabled face-up Raye is still present","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.MonsterZone,0);
            var n=Call(f.Bot,"RouteSnapshot");((HashSet<int>)Field(n,"DisabledBodies")).Add(26077387);
            Call(f.Bot,"RouteToGrave",n,26077387,true);
            return ((HashSet<int>)Field(n,"DisabledBodies")).Contains(26077387)&&
                ((List<int>)Field(n,"Bodies")).Contains(26077387)&&Map(n,"G").ContainsKey(26077387);
        });
        Check("V50 Ash cannot negate a Hornet Drones token summon",
            "Token summon is not a Special Summon from Deck","True",()=>{
            var f=new Fixture(2,0);f.Add(52340444,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");Put(f.Bot,"routeHandCounters",new List<int>{14558127});
            Put(n,"EnemyHand",1);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==52340444&&(ExecutorType)Field(x,"Type")==ExecutorType.Activate);
            return !((System.Collections.IEnumerable)Call(a,"Failures")).Cast<object>()
                .Any(x=>(int)Field(x,"HandCountersSpent")!=0);
        });
        Check("V50 Ash negates Talent draw mode but not hand disruption mode",
            "Public Ash branch depends on selected Talent effect","True",()=>{
            var f=new Fixture(2,0);f.Add(25311006,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");Put(f.Bot,"routeHandCounters",new List<int>{14558127});
            Put(n,"EnemyHand",2);Put(n,"EnemyMainEffect",true);Put(n,"DeckRemaining",10);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .Where(x=>(int)Field(x,"Id")==25311006).ToList();
            var draw=edges.First(x=>(int)Field(x,"Mode")==1);var hand=edges.First(x=>(int)Field(x,"Mode")==3);
            return ((System.Collections.IEnumerable)Call(draw,"Failures")).Cast<object>()
                .Any(x=>(int)Field(x,"HandCountersSpent")==1&&(int)Field(x,"DeckRemaining")==10&&(bool)Field(x,"TalentUsed"))&&
                !((System.Collections.IEnumerable)Call(hand,"Failures")).Cast<object>()
                .Any(x=>(int)Field(x,"HandCountersSpent")!=0);
        });
        Check("V50 Rulkallos can negate activated Raye tag but not native Link",
            "Effect including Special Summon, distinct from native summon","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.MonsterZone);
            var kagari=f.Add(63288573,0,CardLocation.Extra);
            f.Add(84330567,1,CardLocation.MonsterZone);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(kagari);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"Counters",1);Put(n,"MonsterCounters",1);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>().ToList();
            var tag=edges.First(x=>(int)Field(x,"Id")==26077387&&(int)Field(x,"Next")==63288573);
            var link=edges.First(x=>(int)Field(x,"Id")==63288573&&(int)Field(x,"Search")==0);
            return ((System.Collections.IEnumerable)Call(tag,"Failures")).Cast<object>()
                .Any(x=>(int)Field(x,"Counters")==0&&Map(x,"G").ContainsKey(26077387)&&
                    !((List<int>)Field(x,"Bodies")).Contains(63288573)&&Map(x,"E").ContainsKey(63288573))&&
                !((System.Collections.IEnumerable)Call(link,"Failures")).Cast<object>().Any();
        });
        Check("V50 Fallen revival admits Rulkallos and Belle without losing revival target on failure",
            "Fallen mode 2 includes grave Special Summon; mode 1 is destruction only","True",()=>{
            var f=new Fixture(2,0);f.Add(30271097,0,CardLocation.Hand);
            f.Add(87746184,0,CardLocation.Grave);f.Add(26077387,0,CardLocation.Grave);
            f.Add(84330567,1,CardLocation.MonsterZone);var n=Call(f.Bot,"RouteSnapshot");
            Put(f.Bot,"routeFallenEnablers",new HashSet<int>{87746184});
            Put(f.Bot,"routeHandCounters",new List<int>{73642296});Put(n,"EnemyHand",1);Put(n,"Counters",1);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>().ToList();
            var revive=edges.First(x=>(int)Field(x,"Id")==30271097&&(int)Field(x,"Mode")==2);
            var failures=((System.Collections.IEnumerable)Call(revive,"Failures")).Cast<object>().ToList();
            return failures.Any(x=>(int)Field(x,"HandCountersSpent")==1)&&
                failures.Any(x=>(int)Field(x,"Counters")==0)&&
                failures.All(x=>Map(x,"G").ContainsKey(26077387)&&!(bool)Field(x,"Fallen"))&&
                !Map(Field(revive,"Success"),"G").ContainsKey(26077387);
        });
        Check("V50 native Link negation pays materials but never grants summon or trigger",
            "Public Solemn Judgment versus native Link; no Maxx draw on failed summon","True",()=>{
            var f=new Fixture(2,0);
            f.Add(26077387,0,CardLocation.MonsterZone);var kagari=f.Add(63288573,0,CardLocation.Extra);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(kagari);
            f.Add(63166095,0,CardLocation.Grave);PublicJudgment(f);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"MaxxActive",true);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63288573&&(int)Field(x,"Search")==63166095);
            var q=Field(a,"Success");
            var fail=((System.Collections.IEnumerable)Call(a,"Failures")).Cast<object>().FirstOrDefault(x=>
                !((List<int>)Field(x,"Bodies")).Contains(63288573));
            return fail!=null&&Map(fail,"G").ContainsKey(26077387)&&Map(fail,"G").ContainsKey(63288573)&&
                Map(fail,"G").ContainsKey(63166095)&&!Map(fail,"H").ContainsKey(63166095)&&
                !Map(fail,"E").ContainsKey(63288573)&&(int)Field(fail,"Mask")== (int)Field(n,"Mask")&&
                (int)Field(fail,"LP")==4000&&(int)Field(fail,"Removed")==1&&(int)Field(fail,"Counters")==0&&
                (int)Field(fail,"SummonEvents")== (int)Field(n,"SummonEvents")&&
                (int)Field(fail,"EnemyDraws")== (int)Field(n,"EnemyDraws")&&
                (int)Field(q,"EnemyDraws")== (int)Field(n,"EnemyDraws")+1;
        });
        Check("V50 native Normal Summon negation consumes the normal allowance",
            "Public Judgment cannot turn a failed normal into a free retry","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.Hand);PublicJudgment(f);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(ExecutorType)Field(x,"Type")==ExecutorType.Summon);
            var fail=Field(a,"Failure");
            return fail!=null&&!(bool)Field(fail,"Normal")&&!Map(fail,"H").ContainsKey(26077387)&&
                Map(fail,"G").ContainsKey(26077387)&&((List<int>)Field(fail,"Bodies")).Count==0&&
                (int)Field(fail,"LP")==4000;
        });
        Check("V50 negated TY-PHON does not apply lock or retain phantom overlay",
            "Public Judgment on native Xyz; both cards leave, no successful summon","True",()=>{
            var f=new Fixture(2,0);
            f.Add(26077387,0,CardLocation.MonsterZone);var t=f.Add(93039339,0,CardLocation.Extra);
            PublicJudgment(f);f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(t);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==93039339);
            var fail=Field(a,"Failure");
            return fail!=null&&Map(fail,"G").ContainsKey(26077387)&&Map(fail,"G").ContainsKey(93039339)&&
                !Map(fail,"E").ContainsKey(93039339)&&!(bool)Field(fail,"TyphonLocked")&&
                !(bool)Field(fail,"TyphonActive")&&(int)Field(fail,"TyphonOverlay")==0&&
                (bool)Field(fail,"Normal")&&(int)Field(fail,"SummonEvents")==0;
        });
        Check("V50 Rulkallos cannot negate a native TY-PHON Xyz summon",
            "Activated special-summon effect is distinct from native summon procedure","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.MonsterZone);
            var t=f.Add(93039339,0,CardLocation.Extra);f.Add(84330567,1,CardLocation.MonsterZone);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(t);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==93039339);
            return !((System.Collections.IEnumerable)Call(a,"Failures")).Cast<object>().Any();
        });
        Check("V50 Camellia mill reduces DeckRemaining only on successful resolution",
            "Official mill sends one card from Deck; negation preserves deck","True",()=>{
            var f=new Fixture(2,0);f.Add(63013339,0,CardLocation.MonsterZone,5);
            f.Add(84815190,1,CardLocation.MonsterZone);
            var n=Call(f.Bot,"RouteSnapshot");Map(n,"D")[63166095]=1;Put(n,"DeckRemaining",10);
            Put(n,"MonsterCounters",1);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63013339&&(int)Field(x,"Search")==63166095);
            var q=Field(a,"Success");var fail=Field(a,"Failure");
            return (int)Field(q,"DeckRemaining")==9&&!Map(q,"D").ContainsKey(63166095)&&
                Map(q,"G").ContainsKey(63166095)&&fail!=null&&(int)Field(fail,"DeckRemaining")==10&&
                Map(fail,"D").ContainsKey(63166095)&&!Map(fail,"G").ContainsKey(63166095);
        });
        Check("V50 root chooses offered hand copy rather than unavailable set copy",
            "Exact native activation source with duplicate Engage","True",()=>{
            var f=new Fixture(2,0);var hand=f.Add(63166095,0,CardLocation.Hand);
            var set=f.Add(63166095,0,CardLocation.SpellZone);Set(set,"Position",(int)CardPosition.FaceDownDefence);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.ActivableCards.Add(hand);
            f.Duel.MainPhase.ActivableDescs.Add(-1);
            var n=Call(f.Bot,"RouteSnapshot");Map(n,"D")[26077387]=1;Put(n,"DeckRemaining",10);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63166095&&(int)Field(x,"Search")==26077387);
            var q=Field(a,"Success");
            return (CardLocation)Field(a,"Source")==CardLocation.Hand&&
                (bool)Call(f.Bot,"RootOffered",a)&&Map(q,"B").ContainsKey(63166095)&&!Map(q,"H").ContainsKey(63166095);
        });
        Check("V50 spell activation negated by public Judgment pays LP and consumes trap",
            "Public counter resource cannot be reused in later projected states","True",()=>{
            var f=new Fixture(2,0);f.Add(63166095,0,CardLocation.Hand);PublicJudgment(f);
            var n=Call(f.Bot,"RouteSnapshot");Map(n,"D")[26077387]=1;Put(n,"DeckRemaining",10);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63166095&&(int)Field(x,"Search")==26077387);
            var fail=Field(a,"Failure");
            return fail!=null&&(int)Field(fail,"LP")==4000&&(int)Field(fail,"Removed")==1&&
                (int)Field(fail,"Counters")==0&&!Map(fail,"H").ContainsKey(26077387)&&Map(fail,"G").ContainsKey(63166095);
        });
    }
    private static void RunV49ReasonChecks()
    {
        RunV50ActionModelChecks();
        Check("V49 protected resource debt clears only after successful concrete recovery",
            "A recoverable key can be spent, but a hypothetical search is not a recovered card","True",()=>{
            var f=new Fixture(2,0);var n=Call(f.Bot,"RouteSnapshot");
            Call(f.Bot,"RouteMarkProtected",n,98338152);Call(f.Bot,"RouteMarkProtected",n,63166095);
            Map(n,"D")[98338152]=1;Map(n,"G")[63166095]=1;
            var q=Call(n,"Copy");
            Call(f.Bot,"RouteTake",q,98338152,false);
            if(!(bool)Field(q,"SpentProtectedFuel")||!(bool)Field(n,"SpentProtectedFuel"))return false;
            Call(f.Bot,"RouteTake",q,63166095,true);
            return !(bool)Field(q,"SpentProtectedFuel")&&(bool)Field(n,"SpentProtectedFuel")&&
                Map(q,"H").ContainsKey(98338152)&&Map(q,"H").ContainsKey(63166095);
        });
        Check("V49 Ecclesia returns both Extra monsters only on successful resolution",
            "Official c78397661.lua; targeted deck return, not a cost","True",()=>{
            var f=new Fixture(2,0);
            f.Add(78397661,0,CardLocation.Grave);f.Add(87746184,0,CardLocation.Grave);
            f.Add(84815190,1,CardLocation.MonsterZone);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"MonsterCounters",1);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==78397661);
            var q=Field(a,"Success");var fail=Field(a,"Failure");
            return (bool)Field(q,"EcclesiaUsed")&&Map(q,"E").ContainsKey(78397661)&&
                Map(q,"E").ContainsKey(87746184)&&!Map(q,"G").ContainsKey(87746184)&&
                (int)Field(q,"Removed")==1&&fail!=null&&Map(fail,"G").ContainsKey(87746184)&&
                Map(fail,"G").ContainsKey(78397661)&&(int)Field(fail,"Removed")==0;
        });
        Check("V49 Kagari with GY spell but no resolved recovery is not engine completion",
            "Do not credit an optional summon trigger that was skipped or negated","True",()=>{
            var f=new Fixture(1,0);f.Add(63288573,0,CardLocation.MonsterZone,5);
            f.Add(63166095,0,CardLocation.Grave);f.Add(26077387,0,CardLocation.Hand);
            f.Add(90673288,0,CardLocation.Extra);
            var n=Call(f.Bot,"RouteSnapshot");
            return !Field(Call(f.Bot,"RouteValue",n),"Objectives").ToString().Contains("KeepEngine");
        });
        Check("V49 Crown cannot negate Ash from hand by picking another monster",
            "Arena Albaz Room 708929840 D1 T13; preserve Crown","False",()=>{
            var f=new Fixture(13,0);var z=f.Add(76072561,0,CardLocation.MonsterZone,5);
            var ash=f.Add(14558127,1,CardLocation.Hand);f.Add(60242223,1,CardLocation.MonsterZone,0);
            var crown=f.Add(98829635,0,CardLocation.Hand);
            f.Chain(z,0);f.Chain(ash,0);
            return f.Handler("Crown",crown);
        });
        Check("V49 ROTA is ranked before normal Raye with Engage held on empty board",
            "ROTA -> legal Roze search, preserves Engage and normal summon; actual ranked root","True",()=>{
            var f=new Fixture(1,0);
            var raye=f.Add(26077387,0,CardLocation.Hand);var engage=f.Add(63166095,0,CardLocation.Hand);
            var rota=f.Add(32807846,0,CardLocation.Hand);
            f.Duel.Fields[0].SetInitialDeck(new[]{26077387,37351133,52340444,9726840,34433770,98338152}.Select(NamedCard.Get).ToList());
            foreach(int id in new[]{63288573,8491308,90673288,76072561,75147529})f.Add(id,0,CardLocation.Extra);
            f.Duel.MainPhase=new MainPhase();
            f.Duel.MainPhase.ActivableCards.Add(rota);f.Duel.MainPhase.ActivableDescs.Add(-1);
            f.Duel.MainPhase.ActivableCards.Add(engage);f.Duel.MainPhase.ActivableDescs.Add(-1);
            f.Duel.MainPhase.SummonableCards.Add(raye);
            var first=((System.Collections.IEnumerable)Call(f.Bot,"MainRoutes")).Cast<object>().First();
            return (int)Field(first,"Id")==32807846&&(int)Field(first,"Search")==37351133;
        });
        Check("V49 TY-PHON alternate Xyz is only modeled from native offer and material stays overlay",
            "Official c93039339.lua; no future summon history guessed","True",()=>{
            var f=new Fixture(2,0);
            f.Add(26077387,0,CardLocation.MonsterZone,0);
            f.Add(63288573,0,CardLocation.Extra);var typhon=f.Add(93039339,0,CardLocation.Extra);
            f.Add(89631139,1,CardLocation.MonsterZone,0);
            f.Add(52340444,0,CardLocation.Hand);
            f.Duel.MainPhase=new MainPhase();
            var n=Call(f.Bot,"RouteSnapshot");
            Func<object[]> roots=()=>((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>().ToArray();
            if(roots().Any(candidate=>(int)Field(candidate,"Id")==93039339))return false;
            f.Duel.MainPhase.SpecialSummonableCards.Add(typhon);
            var a=roots().First(x=>(int)Field(x,"Id")==93039339);
            var q=Field(a,"Success");
            if(!(bool)Field(q,"TyphonLocked")||!(bool)Field(q,"TyphonActive")||
                (bool)Field(q,"Normal")||Map(q,"G").ContainsKey(26077387)||
                (int)Field(q,"TyphonOwnMaterial")!=26077387)return false;
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",q)).Cast<object>().ToList();
            if(edges.Any(x=>(ExecutorType)Field(x,"Type")==ExecutorType.SpSummon||
                (ExecutorType)Field(x,"Type")==ExecutorType.Summon||
                (int)Field(x,"Id")==52340444&&(ExecutorType)Field(x,"Type")==ExecutorType.Activate))return false;
            var bounce=edges.First(x=>(int)Field(x,"Id")==93039339);
            var after=Field(bounce,"Success");
            return (bool)Field(after,"TyphonUsed")&&(int)Field(after,"TyphonOverlay")==0&&
                Map(after,"G").ContainsKey(26077387)&&(int)Field(after,"Removed")==1;
        });
        Check("V49 TY-PHON ATK activation lock does not suppress low-ATK or standing rules",
            "Only monster effect activation at ATK >=3000 is blocked","True",()=>{
            var f=new Fixture(2,0);
            var t=f.Add(93039339,0,CardLocation.MonsterZone,0);t.Overlays.Add(26077387);
            f.Add(89631139,1,CardLocation.MonsterZone,0);
            f.Add(26077387,1,CardLocation.MonsterZone,1);
            var n=Call(f.Bot,"RouteSnapshot");
            return (bool)Call(f.Bot,"RouteTyphonStops",n,0)&&
                !(bool)Call(f.Bot,"RouteTyphonStops",n,1)&&
                (bool)Call(f.Bot,"RouteActive",n,0);
        });
        Check("V49 TY-PHON lock is applied only after successful native summon",
            "OnMove is not successful summon; native SPSUMMONED is authoritative","True",()=>{
            var f=new Fixture(2,0);var t=f.Add(93039339,0,CardLocation.MonsterZone,0);
            f.Bot.OnMove(t,0,(int)CardLocation.Extra,0,(int)CardLocation.MonsterZone);
            if((bool)Field(f.Bot,"typhonSummonLocked"))return false;
            f.Duel.SummoningCards.Add(t);f.Bot.OnSpSummoned();
            return (bool)Field(f.Bot,"typhonSummonLocked")&&(bool)Field(f.Bot,"typhonXyzSummoned");
        });

        Check("V49 retained win witness is proved on fresh public state and invalidated by changed LP",
            "A search cutoff does not erase a valid continuation; an actual state change can","True",()=>{
            var f=new Fixture(2,0);f.Duel.Fields[1].LifePoints=1500;
            f.Add(26077387,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(a=>(int)Field(a,"Id")==26077387&&(ExecutorType)Field(a,"Type")==ExecutorType.Summon);
            var w=NewWinWitness(f,edge,"Win");
            if(!(bool)Call(f.Bot,"ReproveWinEdge",edge,w,192))return false;
            Put(Field(edge,"Success"),"LP",8000);
            return !(bool)Call(f.Bot,"ReproveWinEdge",edge,w,192);
        });
        Check("V49 retained win rejects newly modeled adverse outcome",
            "A prior winning witness is not an unconditional script after interruption","True",()=>{
            var f=new Fixture(2,0);f.Duel.Fields[1].LifePoints=1500;
            f.Add(26077387,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(a=>(int)Field(a,"Id")==26077387&&(ExecutorType)Field(a,"Type")==ExecutorType.Summon);
            var w=NewWinWitness(f,edge,"Win");
            Call(edge,"AddFailure",n);
            return !(bool)Call(f.Bot,"ReproveWinEdge",edge,w,192);
        });
        Check("V49 Azalea can choose attack against a stronger monster, but not after battle effect spent",
            "Official c98462037.lua, damage step non-target destruction; no repeat HOPT","True",()=>{
            var f=new Fixture(2,0);var a=f.Add(98462037,0,CardLocation.MonsterZone,5);
            var b=f.Add(89631139,1,CardLocation.MonsterZone);
            f.Add(70368879,0,CardLocation.Grave);
            if(!(bool)Call(f.Bot,"AzaleaBattleRemoval",a,b)||!(bool)Call(f.Bot,"ProfitableAttack",a))return false;
            Put(f.Bot,"azaleaBattleSpent",true);
            return !(bool)Call(f.Bot,"AzaleaBattleRemoval",a,b);
        });
        Check("V49 Zeke unique Anchor fuel is marked protected; excess duplicate is not",
            "Boost only when its payoff justifies losing a unique interaction","True",()=>{
            var f=new Fixture(2,0);f.Add(75147529,0,CardLocation.MonsterZone,5);
            f.Add(98338152,0,CardLocation.SpellZone);
            var n=Call(f.Bot,"RouteSnapshot");
            Func<object,object> boost=state=>((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",state)).Cast<object>()
                .First(a=>(int)Field(a,"Id")==75147529&&(int)Field(a,"Fuel")==98338152);
            if(!(bool)Field(Field(boost(n),"Success"),"SpentProtectedFuel"))return false;
            Map(n,"H")[98338152]=1;
            return !(bool)Field(Field(boost(n),"Success"),"SpentProtectedFuel");
        });
        Check("V49 Camellia mill is not mandatory without useful threshold or recovery",
            "MMZ clearance is the primary purpose; avoid needless mill","False",()=>{
            var f=new Fixture(2,0);var c=f.Add(63013339,0,CardLocation.MonsterZone,5);
            return f.Handler("Camellia",c);
        });
        Check("V49 already-set negated column is not a legal planner witness",
            "Preserve safe-column selection and reject activation in known Imperm column","True",()=>{
            var f=new Fixture(2,0);
            var c=f.Add(63166095,0,CardLocation.SpellZone,1);
            ((System.Collections.Generic.IList<int>)Field(f.Bot,"infiniteImpermanenceNegatedColumns")).Add(1);
            var a=NewRouteChoice(63166095,ExecutorType.Activate);
            Put(a,"Source",CardLocation.SpellZone);
            return !(bool)Call(f.Bot,"MatchesRoot",a,c,ExecutorType.Activate,-1);
        });

        Check("V49 Yosenju: planned Pot set is not activation",
            "Arena 708929759 D1 T6; ranked SpellSet Pot rejected by activation handler","True",()=>{
            var f=new Fixture(6,0);var pot=f.Add(35261759,0,CardLocation.Hand);
            f.Bot.SetCard(ExecutorType.SpellSet,pot,-1);
            var a=NewRouteChoice(35261759,ExecutorType.SpellSet);
            bool invoked=false;
            bool result=(bool)Call(f.Bot,"ExecutePlanned",a,new Func<bool>(()=>{invoked=true;return false;}));
            return result&&!invoked;
        });
        Check("V49 generic sets do not call card-specific activation predicates",
            "Set Engage, ROTA, Vision, Droplet, Crossout and Fallen for valid fuel or interaction","True",()=>{
            foreach(int id in new[]{63166095,32807846,20508881,24299458,65681983,30271097,98338152})
            {
                var f=new Fixture(2,0);var c=f.Add(id,0,CardLocation.Hand);
                f.Bot.SetCard(ExecutorType.SpellSet,c,-1);
                if(!(bool)Call(f.Bot,"ExecutePlanned",NewRouteChoice(id,ExecutorType.SpellSet),new Func<bool>(()=>false)))return false;
            }
            return true;
        });
        Check("V49 Vision is a legal modeled root set without Linkage",
            "V48 root coverage; Vision was excluded by both generators","True",()=>{
            var f=new Fixture(1,0);var c=f.Add(20508881,0,CardLocation.Hand);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpellSetableCards.Add(c);
            var n=Call(f.Bot,"RouteSnapshot");
            return ((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>()
                .Any(a=>(int)Field(a,"Id")==20508881&&(ExecutorType)Field(a,"Type")==ExecutorType.SpellSet);
        });
        Check("V49 empty Kagari is not a completed KeepEngine goal",
            "Arena 708930265 D2 T1; Roze to Kagari without any Sky spell, then end","True",()=>{
            var f=new Fixture(1,0);
            f.Add(63288573,0,CardLocation.MonsterZone,5);f.Add(26077387,0,CardLocation.Grave);
            f.Add(90673288,0,CardLocation.Extra);f.Add(76072561,0,CardLocation.Extra);
            f.Add(26077387,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");var goal=Call(f.Bot,"RouteValue",n);
            return !Field(goal,"Objectives").ToString().Contains("KeepEngine");
        });
        Check("V49 Kagari recovery is still valuable",
            "Positive control; do not ban a useful Kagari or Linkage recovery","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.MonsterZone);
            var kagari=f.Add(63288573,0,CardLocation.Extra);f.Add(76072561,0,CardLocation.Extra);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(kagari);
            f.Add(63166095,0,CardLocation.Grave);f.Add(26077387,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63288573&&(int)Field(x,"Search")==63166095);
            var q=Field(a,"Success");
            return (bool)Field(q,"KagariRecovered")&&Map(q,"H").ContainsKey(63166095);
        });
        Check("V49 Village blocks all projected spell activations until restriction lifted",
            "Arena 708929991 D1 T2; c68462976.lua face-up Spellcaster asymmetry","True",()=>{
            var f=new Fixture(2,0);
            f.Add(42790071,1,CardLocation.MonsterZone);f.Add(68462976,1,CardLocation.SpellZone,5);
            f.Add(63166095,0,CardLocation.Hand);f.Add(9726840,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");
            if(!(bool)Call(f.Bot,"RouteSpellActivationBlocked",n))return false;
            if((bool)Call(f.Bot,"RouteEffectAvailable",n,63166095))return false;
            Put(n,"Removed",1);
            return !(bool)Call(f.Bot,"RouteSpellActivationBlocked",n);
        });
        Check("V49 stolen Eater of Millions cannot retain its original self-boost",
            "Arena 708930205 D1 T8; Anchor negates Eater field effects","True",()=>{
            var f=new Fixture(2,0);var enemy=f.Add(63845230,1,CardLocation.MonsterZone);
            Set(enemy,"Attack",2500);f.Add(98338152,0,CardLocation.Hand);
            foreach(int id in new[]{63166095,9726840,52340444})f.Add(id,0,CardLocation.Grave);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==98338152&&(bool)Field(x,"TakeControl"));
            return (int)Call(f.Bot,"RouteBorrowedAttack",Field(a,"Success"),-1)==0;
        });
        Check("V49 warrior search uses Roze when Raye and Engage already held",
            "ROTA is a legal search and grave spell while a normal starter is retained","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.Hand);f.Add(63166095,0,CardLocation.Hand);
            f.Add(32807846,0,CardLocation.Hand);
            f.Duel.Fields[0].SetInitialDeck(new[]{26077387,37351133,52340444}.Select(NamedCard.Get).ToList());
            var n=Call(f.Bot,"RouteSnapshot");
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>();
            return edges.Any(x=>(int)Field(x,"Id")==32807846&&(int)Field(x,"Search")==37351133&&
                (bool)Call(f.Bot,"UsefulEarlyWarriorSearch",n,x));
        });
        Check("V49 scarce key reserve outranks expendable duplicate",
            "Equivalent end state; preserve unique interruption over excess card","True",()=>{
            var f=new Fixture(2,0);var n=Call(f.Bot,"RouteSnapshot");
            var a=Call(n,"Copy");var b=Call(n,"Copy");
            Map(a,"H")[98829635]=1;Map(a,"H")[20508881]=1;Map(b,"H")[20508881]=2;
            return (bool)Call(f.Bot,"CheaperEndboard",Call(f.Bot,"EndboardResources",a),2,
                Call(f.Bot,"EndboardResources",b),2);
        });
        Check("V49 duplicate resource is spendable; unique Anchor is not",
            "No arbitrary three-spell threshold over a unique live interaction","True",()=>{
            var f=new Fixture(2,0);var n=Call(f.Bot,"RouteSnapshot");Map(n,"H")[98338152]=1;
            if((bool)Call(f.Bot,"CanSpendRouteCard",n,98338152))return false;
            Map(n,"H")[98338152]=2;
            return (bool)Call(f.Bot,"CanSpendRouteCard",n,98338152);
        });
        Check("V49 Fallen does not invent a reason to destroy Mountain",
            "Arena 708930274 D1; face-up stat field spell with no opposing monsters","True",()=>{
            var f=new Fixture(2,0);f.Add(50913601,1,CardLocation.SpellZone,5);
            f.Add(30271097,0,CardLocation.Hand);f.Add(78397661,0,CardLocation.Extra);
            var n=Call(f.Bot,"RouteSnapshot");
            return !((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .Any(a=>(int)Field(a,"Id")==30271097&&(int)Field(a,"Target")>=0);
        });
        Check("V49 Camellia can clear occupied MMZ without requiring mill",
            "User strategy: main purpose is MMZ clearance; mill is optional","True",()=>{
            var f=new Fixture(2,0);f.Add(26077387,0,CardLocation.MonsterZone,0);f.Add(37351133,0,CardLocation.MonsterZone,1);
            var camellia=f.Add(63013339,0,CardLocation.Extra);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpecialSummonableCards.Add(camellia);
            var n=Call(f.Bot,"RouteSnapshot");
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==63013339&&(ExecutorType)Field(x,"Type")==ExecutorType.SpSummon);
            return (bool)Call(f.Bot,"RouteOpen",Field(a,"Success"));
        });
        Check("V49 Azalea battle destruction clears a defender before a different direct attacker",
            "c98462037.lua EVENT_BATTLE_START; no damage from destroyed battle target","1500",()=>{
            var f=new Fixture(2,0);f.Add(98462037,0,CardLocation.MonsterZone,5);
            f.Add(26077387,0,CardLocation.MonsterZone,0);f.Add(89631139,1,CardLocation.MonsterZone,0);
            f.Add(70368879,0,CardLocation.Grave);
            var n=Call(f.Bot,"RouteSnapshot");return Call(f.Bot,"StaticBattleDamage",n);
        });
        Check("V49 do not Ash or Crossout an optional Upstart when opponent retains hand",
            "Arena 708930022 D1 and 708930251 D1; later engine actions mattered","True",()=>{
            var f=new Fixture(1,1);var up=f.Add(70368879,1,CardLocation.SpellZone,0);
            f.Add(26077387,1,CardLocation.Hand);f.Chain(up,0);
            return !(bool)Call(f.Bot,"WorthHandInterruption",up);
        });
        Check("V49 Maxx C not blind-fired against empty hand and backrow only",
            "Arena 708930278 D1 T5; no demonstrated summon source","False",()=>{
            var f=new Fixture(5,1);f.Duel.Phase=DuelPhase.Draw;
            var maxx=f.Add(23434538,0,CardLocation.Hand);
            return f.Handler("MaxxStrategic",maxx);
        });
        Check("V49 existing spell placement avoids opposing facedown",
            "Preserve V48 column logic: avoid known risk when a safe zone exists","True",()=>{
            var f=new Fixture(2,0);var set=f.Add(10045474,1,CardLocation.SpellZone,4);
            Set(set,"Position",(int)CardPosition.FaceDownDefence);
            return f.Bot.OnSelectPlace(63166095,0,CardLocation.SpellZone,3)==2;
        });
    }
    private static void RunV39()
    {
        RunV49ReasonChecks();
        RunArenaPriorityKnowledge();
        Check("Arena KB Eternal Soul actually grants protection through runtime KB reader",
            "Arena 221 unknown observations; hash-matched Lua e3 grants immunity only to Dark Magician","True",()=>{
            var f=new Fixture(2,0);
            f.BindBundledScript(48680970);
            var soul=f.Add(48680970,1,CardLocation.SpellZone,0);
            var dm=f.Add(46986414,1,CardLocation.MonsterZone,0);
            var other=f.Add(89631139,1,CardLocation.MonsterZone,1);
            return (bool)Field(Call(f.Bot,"Profile",48680970),"ScriptMatched")&&
                (bool)Call(f.Bot,"EffectImmune",dm,true)&&
                !(bool)Call(f.Bot,"EffectImmune",other,true)&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(soul,1,0)).ToString()=="Persistent";
        });
        Check("Arena KB Schism is possible quick Fusion and persistent source",
            "Arena 179 unknown observations; Lua allows Fusion and non-target send during Main Phase","True",()=>{
            var f=new Fixture(2,0);f.BindBundledScript(21011044);var schism=f.Add(21011044,1,CardLocation.SpellZone,0);
            return (bool)Field(Call(f.Bot,"Profile",21011044),"ScriptMatched")&&
                (bool)Call(f.Bot,"PublicQuickFusion",schism)&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(schism,1,0)).ToString()=="Persistent";
        });
        Check("Arena KB Arise-Heart attachment is not banishment removal",
            "Arena 88 unknown descriptions: offset 1 overlays, offset 2 banishes","True",()=>{
            var f=new Fixture(2,0);var arise=f.Add(48626373,1,CardLocation.MonsterZone,0);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(arise,1,48626373*16+1)).ToString()=="Engine"&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(arise,1,48626373*16+2)).ToString()=="Removal";
        });
        Check("Arena KB Ghost Ogre is removal and Skill Drain is a field rule",
            "Arena 71+56 unknown observations; Ogre destroys without negation; Skill Drain does not negate activation","True",()=>{
            var f=new Fixture(2,0);var ogre=f.Add(59438930,1,CardLocation.Hand);
            var drain=f.Add(82732705,1,CardLocation.SpellZone,0);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(ogre,1,0)).ToString()=="Removal"&&
                (bool)Call(f.Bot,"ActiveRuleThreat",drain)&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(drain,1,0)).ToString()=="Engine";
        });
        Check("V47 generic KB attribute, race and code protection predicates",
            "Voiceless Barrier protects LIGHT; Witchcrafter Haine protects other Spellcasters; True Light protects Blue-Eyes","True",()=>{
            var f=new Fixture(2,0);
            var lo=f.Add(25801745,1,CardLocation.MonsterZone,0);
            var barrier=f.Add(98477480,1,CardLocation.SpellZone,0);
            var haine=f.Add(84523092,1,CardLocation.MonsterZone,1);
            var verre=f.Add(21522601,1,CardLocation.MonsterZone,2);
            var blue=f.Add(89631139,1,CardLocation.MonsterZone,3);
            var light=f.Add(62089826,1,CardLocation.SpellZone,1);
            return (bool)Call(f.Bot,"MatchStandingTarget",lo,barrier,"aux.TargetBoolFunction(Card.IsAttribute,ATTRIBUTE_LIGHT)")&&
                (bool)Call(f.Bot,"MatchStandingTarget",verre,haine,"c84523092.tgtg e,c) return c~=e:GetHandler() and c:IsRace(RACE_SPELLCASTER)")&&
                !(bool)Call(f.Bot,"MatchStandingTarget",haine,haine,"c84523092.tgtg e,c) return c~=e:GetHandler() and c:IsRace(RACE_SPELLCASTER)")&&
                (bool)Call(f.Bot,"MatchStandingTarget",blue,light,"aux.TargetBoolFunction(Card.IsCode,89631139)");
        });
        Check("V47 no-description hand counter is identified from activation zone",
            "Ash's Lua has no SetDescription; activation snapshot identifies its single hand quick effect","True",()=>{
            var f=new Fixture(2,0);var ash=f.Add(14558127,1,CardLocation.Hand);
            var x=new ChainInfo(ash,1,0);
            return Call(f.Bot,"ReadOpponentEffect",x).ToString()=="Counter";
        });
        Check("Arena KB clone registrations agree without effect description",
            "Torrential normal, flip and special summon registrations share non-targeting field wipe","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(53582587,1,CardLocation.SpellZone,0);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(c,1,0)).ToString()=="Removal";
        });
        Check("Arena KB Lo summon clones agree but GY revival is separate",
            "Implicit SINGLE summon triggers and explicit GY trigger use activation zone","True",()=>{
            var f=new Fixture(2,0);var lo=f.Add(25801745,1,CardLocation.MonsterZone,0);
            var gy=f.Add(25801745,1,CardLocation.Grave);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(lo,1,0)).ToString()=="Engine"&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(gy,1,0)).ToString()=="Engine";
        });
        Check("Arena KB Bystial hand clones and GY trigger classified separately",
            "Druiswurm hand ignition/quick share targeted grave banish; GY effect targets opponent monster","True",()=>{
            var f=new Fixture(2,0);var hand=f.Add(6637331,1,CardLocation.Hand);
            var gy=f.Add(6637331,1,CardLocation.Grave);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(hand,1,0)).ToString()=="Removal"&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(gy,1,0)).ToString()=="Removal";
        });
        Check("Arena KB attack restriction and burn are not generic removal",
            "Threatening Roar prevents future declarations; Magic Cylinder negates targeted attack and burns","True",()=>{
            var f=new Fixture(2,0);var roar=f.Add(36361633,1,CardLocation.SpellZone,0);
            var cylinder=f.Add(62279055,1,CardLocation.SpellZone,1);
            return Call(f.Bot,"ReadOpponentEffect",new ChainInfo(roar,1,0)).ToString()=="BattleInterference"&&
                Call(f.Bot,"ReadOpponentEffect",new ChainInfo(cylinder,1,0)).ToString()=="Damage";
        });
        Check("Arena KB exact description must match explicit activation range",
            "Shangri-Ira Standby summon cannot activate from GY; exact description not a license to ignore zone","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(73542331,1,CardLocation.Grave);
            var matches=(System.Collections.IEnumerable)Call(f.Bot,"ChainKnowledge",new ChainInfo(c,1,73542331*16));
            return !matches.Cast<object>().Any();
        });
        Check("V47 unknown draws are not a known resource improvement",
            "Draw credit alone cannot certify Replenish","True",()=>{
            var f=new Fixture(1,0);var n=Endboard(f,OpeningState(f));
            Put(f.Bot,"routeInitialState",n);var q=Call(n,"Copy");
            Put(q,"DrawCredit",(int)Field(q,"DrawCredit")+2);
            return !Field(Call(f.Bot,"RouteValue",q),"Objectives").ToString().Contains("Replenish");
        });
        Check("V47 additional defensive interaction preserves completed Game8 control",
            "Keep Zero and Lemnisgate, normal summon and hand resources; setting Anchor adds actual response access","True",()=>{
            var f=new Fixture(1,0);var n=Endboard(f,OpeningState(f));
            Map(n,"H")[98338152]=1;Put(n,"EnemyHand",5);
            Put(f.Bot,"routeInitialState",n);var hold=Call(f.Bot,"RouteValue",n);
            Put(f.Bot,"searchHold",hold);
            var e=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(ExecutorType)Field(x,"Type")==ExecutorType.SpellSet&&(int)Field(x,"Id")==98338152);
            var after=Call(f.Bot,"RouteValue",Field(e,"Success"));
            return Field(after,"Objectives").ToString().Contains("PreparedControl")&&
                Field(after,"Objectives").ToString().Contains("ExpandControl");
        });
        Check("V47 Arena Mikanko regression: field and equip protection are not legal targeted destruction",
            "Room 562549308 duel 1: Furi grants target protection to all Mikanko cards while an Equip exists","True",()=>{
            var f=new Fixture(2,0);
            var furi=f.Add(6327734,1,CardLocation.MonsterZone,2);
            var other=f.Add(81260679,1,CardLocation.MonsterZone,3);
            var equip=f.Add(43527730,1,CardLocation.SpellZone,0);equip.SetEquipTarget(other);
            var azalea=f.Add(98462037,0,CardLocation.MonsterZone,5);
            bool shield=(bool)Call(f.Bot,"PublicStandingProtection",furi,"EFFECT_CANNOT_BE_EFFECT_TARGET")&&
                (bool)Call(f.Bot,"PublicStandingProtection",other,"EFFECT_CANNOT_BE_EFFECT_TARGET")&&
                (bool)Call(f.Bot,"PublicStandingProtection",equip,"EFFECT_CANNOT_BE_EFFECT_TARGET")&&
                (bool)Call(f.Bot,"EffectDestructionProtected",other);
            return shield&&!f.Handler("Azalea",azalea);
        });
        Check("V47 optional removal trigger respects explicit no-target plan",
            "A planned Azalea summon without a removal target cannot independently destroy another card","True",()=>{
            var f=new Fixture(2,0);var azalea=f.Add(98462037,0,CardLocation.MonsterZone,5);
            f.Add(89631139,1,CardLocation.MonsterZone,0);
            Put(f.Bot,"plannedAzaleaTrigger",true);
            return !f.Handler("Azalea",azalea);
        });
        Check("V47 Arena Dragunity regression: no lower goal at expense of prepared control",
            "Room 562549318 duel 1: PreparedControl was traded for Set Raye and Vision discard","True",()=>{
            var f=new Fixture(1,0);var obj=typeof(SkyStriker2026Executor).GetNestedType("RouteObjective",Flags);
            var baseline=Call(f.Bot,"GoalProof",Enum.Parse(obj,"PreparedControl, CoverKnown, KeepEngine, Control, Recover, Survive"));
            var worse=Call(f.Bot,"GoalProof",Enum.Parse(obj,"CoverKnown, KeepEngine, Replenish, Control, Survive"));
            Put(f.Bot,"searchHold",baseline);
            var joint=Call(f.Bot,"JointTerminalGoals",worse);
            return Call(f.Bot,"NewObjective",worse,baseline).ToString()=="None"&&
                !Field(joint,"Objectives").ToString().Contains("Replenish");
        });
        Check("V47 prepared opening forbids speculative resource burning",
            "Arena room 562549318 duel 1: Set Raye closes spell access; Vision discards Anchor","True",()=>{
            var f=new Fixture(1,0);var n=Endboard(f,OpeningState(f));
            Map(n,"H")[26077387]=1;Map(n,"H")[20508881]=1;Map(n,"H")[98338152]=1;
            var hold=Call(f.Bot,"RouteValue",n);Put(f.Bot,"routeHoldOutcome",hold);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>().ToList();
            return Field(hold,"Objectives").ToString().Contains("PreparedControl")&&
                edges.All(e=>Call(f.Bot,"ProgressAttempt",n,e)==null)&&
                !edges.Any(e=>(int)Field(e,"Id")==20508881&&(int)Field(e,"Cost")==98338152&&
                    !(bool)Field(Field(e,"Success"),"SpentProtectedFuel"));
        });
        Check("V47 Arena Archfiend regression: a Set does not unlock unoffered Azalea",
            "Room 562549123 duel 1 turn 4: Roze and Zeke present; only Linkage Set offered","True",()=>{
            var f=new Fixture(4,0);f.Add(37351133,0,CardLocation.MonsterZone,2);
            f.Add(75147529,0,CardLocation.MonsterZone,5);f.Add(98462037,0,CardLocation.Extra);
            var set=f.Add(9726840,0,CardLocation.Hand);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpellSetableCards.Add(set);
            var n=Call(f.Bot,"RouteSnapshot");
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(e=>(ExecutorType)Field(e,"Type")==ExecutorType.SpellSet&&(int)Field(e,"Id")==9726840);
            var next=Field(edge,"Success");
            return (bool)Call(f.Bot,"RootLinkUnavailable",next,98462037)&&
                !((System.Collections.IEnumerable)Call(f.Bot,"RouteMaterials",next,98462037)).Cast<object>().Any();
        });
        Check("V47 Desires is not used when an independent starter exists",
            "Opening Engage has known engine access; do not banish ten to chase a lower draw objective","True",()=>{
            var f=new Fixture(1,0);var n=OpeningState(f);Map(n,"H")[35261759]=1;
            return !((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .Any(e=>(int)Field(e,"Id")==35261759&&(ExecutorType)Field(e,"Type")==ExecutorType.Activate);
        });
        Check("V45 equivalent endboards retain actual resources before minimizing action count",
            "Same goal; more known retained cards and extra deck reserve beat shorter but wasteful route","True",()=>{
            var f=new Fixture(1,0);
            var n=Call(f.Bot,"RouteSnapshot");
            var cheap=Call(n,"Copy");var expensive=Call(n,"Copy");
            Map(cheap,"H")[26077387]=1;Map(cheap,"E")[63288573]=2;
            Map(expensive,"E")[63288573]=1;
            var c=Call(f.Bot,"EndboardResources",cheap);var e=Call(f.Bot,"EndboardResources",expensive);
            return (bool)Call(f.Bot,"CheaperEndboard",c,5,e,3)&&
                !(bool)Call(f.Bot,"CheaperEndboard",e,3,c,5);
        });
        Check("V45 Game8 is an available costed witness, not a mandatory root",
            "Legal reference combo retains actual terminal state for comparison","True",()=>{
            var f=new Fixture(1,0);var n=OpeningState(f);
            var guide=Call(f.Bot,"GuideResourceSuffix",n,0,10);
            if(guide==null)return false;
            var terminal=Field(guide,"Terminal");
            return (int)Call(f.Bot,"RouteControlSetup",terminal)>=3&&
                (int)Field(guide,"Actions")==8&&Call(f.Bot,"EndboardResources",terminal)!=null;
        });
        Check("V46 resolved Dragon protection persists independently of source and expires",
            "Real Lua c40908371: existing face-up Dragons, two End Phases; later Dragons are not granted protection","True",()=>{
            var f=new Fixture(2,0);
            var dragon=f.Add(89631139,1,CardLocation.MonsterZone,0);
            var azure=f.Add(40908371,1,CardLocation.MonsterZone,1);
            Call(f.Bot,"ObserveResolvedGrants",new ChainInfo(azure,1,40908371*16));
            var later=f.Add(89631139,1,CardLocation.MonsterZone,2);
            bool granted=(bool)Call(f.Bot,"EffectDestructionProtected",dragon)&&
                (bool)Call(f.Bot,"EffectDestructionProtected",azure)&&
                !(bool)Call(f.Bot,"EffectDestructionProtected",later);
            f.Duel.Fields[1].MonsterZone[1]=null;
            f.Duel.Turn=3;
            bool persists=(bool)Call(f.Bot,"EffectDestructionProtected",dragon);
            f.Duel.Turn=4;
            return granted&&persists&&!(bool)Call(f.Bot,"EffectDestructionProtected",dragon);
        });
        Check("V46 Spirit Dragon blocks simultaneous Zero split but not search",
            "c76072561 checks player effect 59822133; no illegal split edges","True",()=>{
            var f=Otk();f.Add(59822133,1,CardLocation.MonsterZone,0);
            f.Add(76072561,0,CardLocation.MonsterZone,5);
            var n=Call(f.Bot,"RouteSnapshot");
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>().ToList();
            return (bool)Call(f.Bot,"RouteGroupSummonBlocked",n)&&
                !edges.Any(e=>(int)Field(e,"Id")==76072561&&(ExecutorType)Field(e,"Type")==ExecutorType.Activate);
        });
        Check("V46 no protected target removal edge after Azure resolution",
            "Protected Blue-Eyes and Azure; split and Azalea must not pretend to destroy either","True",()=>{
            var f=Otk();f.Add(89631139,1,CardLocation.MonsterZone,0);
            var azure=f.Add(40908371,1,CardLocation.MonsterZone,1);
            Call(f.Bot,"ObserveResolvedGrants",new ChainInfo(azure,1,40908371*16));
            f.Add(76072561,0,CardLocation.MonsterZone,5);f.Add(98462037,0,CardLocation.Extra);
            var n=Call(f.Bot,"RouteSnapshot");
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>().ToList();
            return !edges.Any(e=>((int)Field(e,"Id")==76072561||(int)Field(e,"Id")==98462037)&&
                (int)Field(e,"Target")>=0);
        });
        Check("V45 a lethal visible board cannot be called survival by setting against Dragoon",
            "Observed Witchcrafter board: actual exposed counter and 11200 visible ATK; no simulated resolved response","True",()=>{
            var f=new Fixture(2,0);f.Add(37818794,1,CardLocation.MonsterZone,0);
            f.Add(89631139,1,CardLocation.MonsterZone,1);f.Add(89631139,1,CardLocation.MonsterZone,2);
            f.Add(98829635,0,CardLocation.SpellZone,0);f.Add(30271097,0,CardLocation.SpellZone,1);
            f.Add(87746184,0,CardLocation.Extra);
            var n=Call(f.Bot,"RouteSnapshot");
            return !(bool)Field(Call(f.Bot,"Forecast",n),"CanSurviveVisible")&&
                !Field(Call(f.Bot,"RouteValue",n),"Objectives").ToString().Contains("Survive");
        });
        Check("V45 no certain win does not forbid a safe starter attempt",
            "Unproved hold against two 3000 ATK threats with Raye and available Link-1","True",()=>{
            var f=Otk();f.Duel.Fields[0].LifePoints=2000;
            f.Add(89631139,1,CardLocation.MonsterZone,0);f.Add(89631139,1,CardLocation.MonsterZone,1);
            f.Add(26077387,0,CardLocation.Hand);f.Add(26077387,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");Put(f.Bot,"routeHoldOutcome",Call(f.Bot,"RouteValue",n));
            var action=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(ExecutorType)Field(x,"Type")==ExecutorType.Summon);
            return Call(f.Bot,"ProgressAttempt",n,action).ToString()=="develop legal starter";
        });
        Check("V45 brick draw is a legal attempt, not invented recovery or survival",
            "Two Vision and Upstart versus visible lethal, unknown cards remain unknown","True",()=>{
            var f=new Fixture(2,0);f.Add(37818794,1,CardLocation.MonsterZone,0);
            f.Add(89631139,1,CardLocation.MonsterZone,1);f.Duel.Fields[0].LifePoints=2000;
            f.Add(20508881,0,CardLocation.Hand);f.Add(20508881,0,CardLocation.Hand);
            f.Add(70368879,0,CardLocation.Hand);f.Add(76072561,0,CardLocation.Extra);
            f.Duel.Fields[0].SetInitialDeck(new[]{63166095,26077387,37351133,9726840,98338152}.Select(NamedCard.Get).ToList());
            // SetInitialDeck initializes counts, not the physical Deck list in this fixture.
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"DeckRemaining",5);
            Put(f.Bot,"routeHoldOutcome",Call(f.Bot,"RouteValue",n));
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(x=>(int)Field(x,"Id")==20508881&&(int)Field(x,"Cost")==20508881);
            var after=Field(a,"Success");
            return Call(f.Bot,"ProgressAttempt",n,a)!=null&&Map(after,"H").Values.Sum()==1&&
                (int)Field(after,"DrawCredit")==2&&!Field(Call(f.Bot,"RouteValue",after),"Objectives").ToString().Contains("Survive");
        });
        Check("Link material enumeration preserves the second pilot","Lua exact Link-1 material; no need to consume every body","True",()=>{
            var f=Otk();var n=Call(f.Bot,"RouteSnapshot");
            ((List<int>)Field(n,"Bodies")).AddRange(new[]{26077387,37351133});
            var groups=((System.Collections.IEnumerable)Call(f.Bot,"RouteMaterials",n,63288573)).Cast<int[]>().ToList();
            return groups.Count==2&&groups.All(g=>g.Length==1);
        });
        Check("Incremental material prompt follows planned group","Actual cards; do not silently consume another monster","True",()=>{
            var f=Otk();var a=f.Add(26077387,0,CardLocation.MonsterZone,0);var b=f.Add(37351133,0,CardLocation.MonsterZone,1);
            Put(f.Bot,"plannedLinkMaterials",new List<ClientCard>{b,a});
            var first=f.Bot.OnSelectLinkMaterial(new List<ClientCard>{a,b},1,1).Single();
            var second=f.Bot.OnSelectLinkMaterial(new List<ClientCard>{a},1,1).Single();
            return first==b&&second==a;
        });
        Check("Ranked Blue-Eyes offer takes control instead of Crown","Known lone Alternative; stolen 3000 plus normal Raye is lethal","True",()=>{
            var f=new Fixture(2,0);f.Duel.Fields[1].LifePoints=4500;
            f.Add(38517737,1,CardLocation.MonsterZone);
            foreach(int id in new[]{63166095,9726840,52340444})f.Add(id,0,CardLocation.Grave);
            var anchor=f.Add(98338152,0,CardLocation.Hand);var crown=f.Add(98829635,0,CardLocation.Hand);var raye=f.Add(26077387,0,CardLocation.Hand);
            f.Duel.MainPhase=new MainPhase();
            f.Duel.MainPhase.ActivableCards.Add(anchor);f.Duel.MainPhase.ActivableDescs.Add(0);
            f.Duel.MainPhase.ActivableCards.Add(crown);f.Duel.MainPhase.ActivableDescs.Add(0);
            f.Duel.MainPhase.SummonableCards.Add(raye);
            f.Duel.MainPhase.CanBattlePhase=true;
            var routes=((System.Collections.IEnumerable)Call(f.Bot,"MainRoutes")).Cast<object>().ToList();
            return routes.Count>0&&(int)Field(routes[0],"Id")==98338152&&(bool)Field(routes[0],"TakeControl")&&
                !routes.Any(e=>(int)Field(e,"Id")==98829635);
        });
        Check("Known Droll preserves completed Engage search then locks later adds","Revealed hand; response timing not a negate","True",()=>{
            var f=new Fixture(2,0);var n=OpeningState(f);Put(f.Bot,"routePublicDroll",true);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(e=>(int)Field(e,"Id")==63166095&&(int)Field(e,"Search")==52340444);
            Call(f.Bot,"AddPublicTimingOutcomes",n,a);
            var q=((System.Collections.IEnumerable)Call(a,"Failures")).Cast<object>().First(e=>(bool)Field(e,"PublicDrollSpent"));
            return Map(q,"H")[52340444]==1&&!(bool)Field(q,"CanSearch")&&!(bool)Field(q,"CanDraw")&&(bool)Field(q,"LingeringSearchLock");
        });
        Check("Known Maxx C models successful summons, not fictitious negation","Public hand timing; draws unknown","True",()=>{
            var f=new Fixture(2,0);var n=OpeningState(f);Map(n,"H")[52340444]=1;Put(f.Bot,"routePublicMaxx",true);
            var a=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>()
                .First(e=>(int)Field(e,"Id")==52340444&&(ExecutorType)Field(e,"Type")==ExecutorType.Activate);
            Call(f.Bot,"AddPublicTimingOutcomes",n,a);
            var q=((System.Collections.IEnumerable)Call(a,"Failures")).Cast<object>().First(e=>(bool)Field(e,"MaxxActive"));
            int old=(int)Field(q,"EnemyDraws");Call(f.Bot,"RouteSpecialSummon",q);
            return old==1&&(int)Field(q,"EnemyDraws")==2&&((List<int>)Field(q,"Bodies")).Count==1;
        });
        Check("Droplet does not halve DEF","Lua c24299458 modifies ATK only","2500",()=>{
            var f=new Fixture(2,0);var c=f.Add(89631139,1,CardLocation.MonsterZone);
            Set(c,"Position",CardPosition.FaceUpDefence);
            var n=Call(f.Bot,"RouteSnapshot");Put(n,"HalfAttack",1);
            return Call(f.Bot,"RouteCombatStrength",n,0);
        });
        Check("Set normal spell remains usable this turn","Root set of a known normal spell is not quick-play timing","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(63166095,0,CardLocation.Hand);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.SpellSetableCards.Add(c);
            var n=Call(f.Bot,"RouteSnapshot");
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>().Single();
            return Map(Field(edge,"Success"),"L")[63166095]==1;
        });
        Check("Set pilot cannot attack or be link material","Actual engine set offer; consumes normal summon","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(26077387,0,CardLocation.Hand);f.Add(63288573,0,CardLocation.Extra);
            f.Duel.MainPhase=new MainPhase();f.Duel.MainPhase.MonsterSetableCards.Add(c);
            var n=Call(f.Bot,"RouteSnapshot");
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RootOnlyEdges",n)).Cast<object>().Single();
            var q=Field(edge,"Success");
            return !(bool)Field(q,"Normal")&&!(bool)Call(f.Bot,"RouteMaterial",q,63288573)&&(int)Call(f.Bot,"StaticBattleDamage",q)==0;
        });
        Check("Zero does not reserve split against weaker replay attacker","Albaz turn 3; boosted Zero already walls attacker","False",()=>{
            var f=Otk();f.Duel.Player=1;f.Duel.Phase=DuelPhase.BattleStart;
            var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);Set(zero,"Attack",3000);
            var enemy=f.Add(89631139,1,CardLocation.MonsterZone);Set(enemy,"Attack",2500);
            f.Duel.Fields[0].UnderAttack=true;f.Duel.Fields[1].BattlingMonster=enemy;
            return Call(f.Bot,"ZeroNeedsSplitThisTurn",zero);
        });
        Check("Zero split clears a known blocker before attacking for lethal",
            "Blue-Eyes Alternative 3000 ATK; two pilots deal 3000 after split","True",()=>{
            var f=Otk();f.Duel.Phase=DuelPhase.BattleStart;f.Duel.Fields[1].LifePoints=3000;
            var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);
            var enemy=f.Add(38517737,1,CardLocation.MonsterZone);
            Put(f.Bot,"rayeTagSpent",true);
            var plan=Call(f.Bot,"CurrentFinish");
            return (string)Field(plan,"Action")=="split"&&(int)Field(plan,"Damage")>=3000&&
                f.Handler("Zero",zero,1)&&Field(f.Bot,"plannedSplitTarget")==enemy;
        });
        Check("Main projection can see the same blocked-board lethal",
            "No assumption that an enemy disappears before Battle","True",()=>{
            var f=Otk();f.Duel.Fields[1].LifePoints=3000;f.Add(76072561,0,CardLocation.MonsterZone,5);
            f.Add(38517737,1,CardLocation.MonsterZone);Put(f.Bot,"rayeTagSpent",true);
            object state=Call(f.Bot,"RouteSnapshot");
            return (bool)Call(f.Bot,"RouteCanProjectBattle",state)&&(int)Call(f.Bot,"ProjectedBattleDamage",state)>=3000;
        });
        Check("Crown protection cannot be mistaken for a destructible blocker",
            "Public protected Alternative; split cannot remove it","True",()=>{
            var f=Otk();f.Duel.Phase=DuelPhase.BattleStart;f.Duel.Fields[1].LifePoints=3000;
            f.Add(76072561,0,CardLocation.MonsterZone,5);var enemy=f.Add(38517737,1,CardLocation.MonsterZone);
            Put(f.Bot,"rayeTagSpent",true);((HashSet<ClientCard>)Field(f.Bot,"crownProtected")).Add(enemy);
            var plan=Call(f.Bot,"CurrentFinish");
            return (int)Field(plan,"Damage")<3000;
        });
        Check("Projected stolen Blue-Eyes contributes its actual 3000 ATK",
            "Widow Anchor control and attack, not a fictitious Sky Link","True",()=>{
            var f=new Fixture(2,0);f.Duel.Fields[1].LifePoints=3000;f.Add(38517737,1,CardLocation.MonsterZone);
            var state=Call(f.Bot,"RouteSnapshot");((List<int>)Field(state,"Bodies")).Add(-1);Put(state,"Removed",1);
            return (int)Call(f.Bot,"ProjectedBattleDamage",state)==3000;
        });

        Check("Public confirm and shuffle preserve a known Mercourier",
            "Albaz turn 1 explicit confirm, then shuffled hand; no hidden IDs read","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(19096726,1,CardLocation.Hand);
            f.AI.OnConfirmCard(c,19096726);f.AI.OnShuffleHand(1);
            return ((System.Collections.IEnumerable)Call(f.Bot,"KnownPublicHandIds")).Cast<int>().Contains(19096726);
        });
        Check("Known Mercourier creates a monster-negate outcome with Albaz Fusion",
            "Albaz Mirrorjade public; Zero monster effect can be negated","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(19096726,1,CardLocation.Hand);f.AI.OnConfirmCard(c,19096726);
            f.Add(44146295,1,CardLocation.MonsterZone);
            object s=OpeningState(f);((List<int>)Field(s,"Bodies")).Add(76072561);
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>()
                .First(a=>(int)Field(a,"Id")==76072561&&(ExecutorType)Field(a,"Type")==ExecutorType.Activate);
            return ((System.Collections.IEnumerable)Call(edge,"Failures")).Cast<object>().Any(x=>(int)Field(x,"HandCountersSpent")!=0);
        });
        Check("No phantom Mercourier without a listed fusion",
            "Known hand alone cannot negate a monster effect","True",()=>{
            var f=new Fixture(2,0);var c=f.Add(19096726,1,CardLocation.Hand);f.AI.OnConfirmCard(c,19096726);
            f.Add(38517737,1,CardLocation.MonsterZone);
            object s=OpeningState(f);((List<int>)Field(s,"Bodies")).Add(76072561);
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>().First(a=>(int)Field(a,"Id")==76072561&&(ExecutorType)Field(a,"Type")==ExecutorType.Activate);
            return !((System.Collections.IEnumerable)Call(edge,"Failures")).Cast<object>().Any(x=>(int)Field(x,"HandCountersSpent")!=0);
        });
        Check("Branded Opening preserves a fusion against Zero destruction",
            "Albaz known grave replacement, preserve split bodies and consume only replacement","True",()=>{
            var f=new Fixture(2,0);f.Add(36637374,1,CardLocation.Grave);f.Add(38811586,1,CardLocation.MonsterZone);
            object s=OpeningState(f);((List<int>)Field(s,"Bodies")).Add(76072561);
            var edge=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>()
                .First(a=>(int)Field(a,"Id")==76072561&&(int)Field(a,"Target")==0);
            return (bool)Field(s,"OpeningAvailable")&&((System.Collections.IEnumerable)Call(edge,"Failures")).Cast<object>().Any(x=>
                !(bool)Field(x,"OpeningAvailable")&&(int)Field(x,"Removed")==0&&
                ((List<int>)Field(x,"Bodies")).Contains(26077387)&&((List<int>)Field(x,"Bodies")).Contains(37351133));
        });
        Check("Quiet Main chain does not spend Crown or Droplet ahead of planner",
            "Blue-Eyes Alternative; voluntary suppression belongs to Main command","True",()=>{
            var f=new Fixture(2,0);f.Bot.OnSelectChain(new List<ClientCard>());
            return (bool)Call(f.Bot,"HoldQuietMainReaction",98829635)&&(bool)Call(f.Bot,"HoldQuietMainReaction",24299458);
        });
        Check("V43 global BFS and battle budgets are installed","Depth 10; bounded total graph and combat work","True",()=>{
            var type=typeof(SkyStriker2026Executor);
            return (int)type.GetField("RouteDepth",Flags).GetRawConstantValue()==10&&
                (int)type.GetField("RouteNodeLimit",Flags).GetRawConstantValue()==16384&&
                (int)type.GetField("RouteEdgeLimit",Flags).GetRawConstantValue()==65536&&
                (int)type.GetField("RouteTimeMs",Flags).GetRawConstantValue()==2000&&
                (int)type.GetField("FinishWorkLimit",Flags).GetRawConstantValue()==32000;
        });
        Check("V43 observed Branded board returns a ranked decision under bounded work",
            "Reconstructed Turn 2 from 23:06:55 log; revealed information only","True",()=>{
            var f=new Fixture(2,0);
            f.Duel.Fields[0].SetInitialDeck(new[]{26077387,37351133,63166095,63166095,52340444,9726840,9726840,34433770,98338152,98829635,30271097,24299458,35261759,20508881}.Select(NamedCard.Get).ToList());
            foreach(int id in new[]{25072579,8491308,63288573,63288573,63288573,90673288,63013339,75147529,98462037,76072561,76072561,76072561})
                f.Add(id,0,CardLocation.Extra);
            f.Add(32731036,1,CardLocation.MonsterZone,0);
            f.Add(44146295,1,CardLocation.MonsterZone,2);
            f.Add(45484331,1,CardLocation.MonsterZone,4);
            f.Add(32756828,1,CardLocation.SpellZone,4);
            f.Add(23434538,1,CardLocation.Grave);
            Put(f.Bot,"enemyMaxxActive",true);
            var main=new MainPhase();f.Duel.MainPhase=main;main.CanBattlePhase=true;main.CanEndPhase=true;
            foreach(int id in new[]{34433770,35261759,63166095,26077387,35261759,98338152})
            {
                var c=f.Add(id,0,CardLocation.Hand);
                if(id==26077387)main.SummonableCards.Add(c);
                else{main.ActivableCards.Add(c);main.ActivableDescs.Add(0);main.SpellSetableCards.Add(c);}
            }
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var routes=((System.Collections.IEnumerable)Call(f.Bot,"MainRoutes")).Cast<object>().ToList();
            watch.Stop();
            Console.WriteLine("V43 Branded planning elapsedMs="+watch.ElapsedMilliseconds+" routes="+routes.Count+" nodes="+Field(f.Bot,"lastBfsNodes")+" edges="+Field(f.Bot,"lastBfsEdges"));
            return routes.Count>0&&routes.All(a=>Field(a,"Outcome")!=null)&&watch.ElapsedMilliseconds<8000&&
                (int)Field(f.Bot,"lastBfsNodes")<=16384&&(int)Field(f.Bot,"lastBfsEdges")<=65536&&Field(f.Bot,"searchBudget")==null;
        });
        Check("Chain Linkage to Fallen and preserve Widow Anchor",
            "V39 21:48:59 log; Fallen CL1 destroys final blocker, Linkage CL2 sends Fallen","True",()=>{
            ClientCard fallen,link,blocker;var f=FallenOpening(out fallen,out link,out blocker);
            f.Chain(fallen,0,blocker);
            if(!f.Handler("Linkage",link))return false;
            return Field(f.Bot,"linkageFuel")==fallen&&(int)Field(f.Bot,"linkageTarget")==63288573;
        });
        Check("Use Fallen for development even when targeting backrow",
            "Nonlethal continuation; enemy monster stays","True",()=>{
            ClientCard fallen,link,blocker;var f=FallenOpening(out fallen,out link,out blocker);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard>());
            f.Duel.Fields[0].Hand.Remove(f.Duel.Fields[0].Hand.First(c=>c.IsCode(98338152)));
            f.Chain(fallen,0,f.Add(57103969,1,CardLocation.SpellZone));
            return f.Handler("Linkage",link)&&Field(f.Bot,"linkageFuel")==fallen;
        });
        Check("Do not chain Linkage to negated Fallen",
            "Negative control; no guaranteed pending destruction","False",()=>{
            ClientCard fallen,link,blocker;var f=FallenOpening(out fallen,out link,out blocker);
            f.Chain(fallen,0,blocker);f.Duel.NegatedChainIndexList.Add(1);
            return f.Handler("Linkage",link);
        });
        Check("Use Fallen for development with multiple enemy monsters",
            "Nonlethal continuation; second blocker stays","True",()=>{
            ClientCard fallen,link,blocker;var f=FallenOpening(out fallen,out link,out blocker);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard>());
            f.Duel.Fields[0].Hand.Remove(f.Duel.Fields[0].Hand.First(c=>c.IsCode(98338152)));
            f.Add(3431737,1,CardLocation.MonsterZone,1);
            f.Chain(fallen,0,blocker);
            return f.Handler("Linkage",link)&&Field(f.Bot,"linkageFuel")==fallen;
        });
        Check("Fallen-Linkage opens an engine with no lethal route",
            "Only Kagari in Extra; no pilots or further Links","True",()=>{
            ClientCard fallen,link,blocker;var f=FallenOpening(out fallen,out link,out blocker);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard>());
            f.Duel.Fields[0].Hand.Remove(f.Duel.Fields[0].Hand.First(c=>c.IsCode(98338152)));
            foreach(var c in f.Duel.Fields[0].ExtraDeck.Where(c=>!c.IsCode(63288573)).ToList())
                f.Duel.Fields[0].ExtraDeck.Remove(c);
            f.Chain(fallen,0,blocker);
            return f.Handler("Linkage",link)&&Field(f.Bot,"linkageFuel")==fallen&&
                (int)Field(f.Bot,"linkageTarget")==63288573;
        });
        Check("Zero searches when a known deck resource keeps lethal without split",
            "One Linkage already sufficient, search Engage does not change damage","True",()=>{
            var f=Otk();f.Duel.Phase=DuelPhase.BattleStart;f.Duel.Fields[1].LifePoints=3500;
            var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);
            f.Add(9726840,0,CardLocation.Hand);
            f.Duel.Fields[0].SetInitialDeck(new[]{NamedCard.Get(63166095)});
            return f.Handler("Zero",zero,0);
        });
        Check("Zero keeps split if search would lose lethal",
            "No Linkage; Raye and Roze are needed to reach 5000","False",()=>{
            var f=Otk();f.Duel.Phase=DuelPhase.BattleStart;f.Duel.Fields[1].LifePoints=5000;
            var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);
            f.Duel.Fields[0].SetInitialDeck(new[]{NamedCard.Get(63166095)});
            return f.Handler("Zero",zero,0);
        });
        Check("Zero cannot search or split a second time in the same turn",
            "Shared name-based HOPT; previous Zero split in Draw","True",()=>{
            var f=Otk();f.Duel.Phase=DuelPhase.BattleStart;f.Duel.Fields[1].LifePoints=1500;
            var zero=f.Add(76072561,0,CardLocation.MonsterZone,5);
            Put(f.Bot,"zeroSpent",true);
            return !f.Handler("Zero",zero,0)&&!f.Handler("Zero",zero,1);
        });
        Check("Game8 Engage opening: all eight projected actions exist",
            "Game8 424029; real RouteEdges, no duel server","True",()=>{
            var f=new Fixture(1,0);
            object start=OpeningState(f);
            string key=(string)Call(f.Bot,"RouteKey",start);
            object end=Endboard(f,start);
            return (int)Call(f.Bot,"RouteControlSetup",end)==3&&
                ((List<int>)Field(end,"Bodies")).SequenceEqual(new[]{76072561})&&
                Map(end,"B").ContainsKey(34433770)&&
                (int)Field(end,"DrawCredit")==1&&
                (int)Field(end,"Steps")==8&&key==(string)Call(f.Bot,"RouteKey",start);
        });
        Check("Game8 opening is a selectable proved continuation",
            "Real GuideOpening and BfsTerminal","True",()=>{
            var f=new Fixture(1,0);object start=OpeningState(f);
            object goal=WitnessGoal(f,start,10);
            return goal!=null&&(int)Field(goal,"Setup")==3;
        });
        Check("Game8 opening is not invented beyond depth limit",
            "Only the initial Engage exists","True",()=>{
            var f=new Fixture(1,0);return WitnessGoal(f,OpeningState(f),7)==null;
        });
        Check("Droll invalidates the search-dependent reference opening",
            "No fictional Deck searches","True",()=>{
            var f=new Fixture(1,0);object s=OpeningState(f);Put(s,"CanSearch",false);
            return WitnessGoal(f,s,10)==null;
        });
        Check("Missing Hornet Drones invalidates the Engage reference opening",
            "No fictional Deck targets","True",()=>{
            var f=new Fixture(1,0);object s=OpeningState(f);Map(s,"D").Remove(52340444);
            return WitnessGoal(f,s,10)==null;
        });
        Check("Missing Roze invalidates the two-bounce control setup",
            "Zero requires both pilots","True",()=>{
            var f=new Fixture(1,0);object s=OpeningState(f);Map(s,"D").Remove(37351133);
            return WitnessGoal(f,s,10)==null;
        });
        Check("Zero spent this turn still contributes next-turn interruption",
            "Shared HOPT resets on opponent turn","True",()=>{
            var f=new Fixture(1,0);object s=Endboard(f,OpeningState(f));
            return !(bool)Field(s,"Split")&&(bool)Call(f.Bot,"RouteZeroReadyNextTurn",s);
        });
        Check("Disabled Zero is not counted as usable",
            "Negative control","True",()=>{
            var f=new Fixture(1,0);object s=Endboard(f,OpeningState(f));
            ((HashSet<int>)Field(s,"DisabledBodies")).Add(76072561);
            return !(bool)Call(f.Bot,"RouteZeroReadyNextTurn",s)&&
                (int)Call(f.Bot,"RouteControlSetup",s)==0;
        });
        Check("Lemnisgate in hand is not a prepared opponent-turn bounce",
            "Quick-play spell must be set","True",()=>{
            var f=new Fixture(1,0);object s=Endboard(f,OpeningState(f));
            Map(s,"B").Remove(34433770);Map(s,"H")[34433770]=1;
            return (int)Call(f.Bot,"RouteControlSetup",s)==1;
        });
        Check("Grave-first pilots are not counted as remaining recycle resources",
            "Zero tribute adds one monster; both pilots leave GY","True",()=>{
            var f=new Fixture(1,0);object s=Endboard(f,OpeningState(f));
            Map(s,"G")[26077387]=1;Map(s,"G")[37351133]=1;
            return (int)Call(f.Bot,"RouteLemnisgatePairs",s,false)==4&&
                (int)Call(f.Bot,"RouteLemnisgatePairs",s,true)==3;
        });
        Check("Known interruption prevents a guaranteed guide reward",
            "Visible Magia counter; success and failure have separate goal witnesses","True",()=>{
            var f=new Fixture(1,0);
            f.Add(12381100,1,CardLocation.MonsterZone);
            object s=OpeningState(f);
            object goal=WitnessGoal(f,s,10);
            return goal==null||(int)Field(goal,"Setup")<3;
        });
        Check("No numeric card ratings remain in local fallback selectors",
            "Threat, cost, material and recycling decisions use explicit predicates","True",()=>{
            var t=typeof(SkyStriker2026Executor);
            return new[]{"RemovalPriority","CostValue","DropletCostValue","RecycleValue","LemnisgateBouncePriority","RouteSacrifice","CompareReaction"}
                .All(name=>t.GetMethod(name,Flags)==null);
        });
        Check("No score comparator; each goal needs a common witness across interruptions",
            "Real goal proof intersection, disjoint successful and adverse objectives cannot be combined","True",()=>{
            var f=new Fixture(1,0);
            var objective=typeof(SkyStriker2026Executor).GetNestedType("RouteObjective",Flags);
            var goal=typeof(SkyStriker2026Executor).GetNestedType("RouteGoal",Flags);
            var success=Call(f.Bot,"GoalProof",Enum.Parse(objective,"Win, Survive"));
            var failure=Call(f.Bot,"GoalProof",Enum.Parse(objective,"Recover, Survive"));
            var common=Call(f.Bot,"CommonGoals",success,failure);
            return goal.GetMethod("CompareTo",Flags)==null&&
                Field(common,"Objectives").ToString()=="Survive"&&
                Call(f.Bot,"NewObjective",success,common).ToString()=="Win"&&
                Call(f.Bot,"NewObjective",common,common).ToString()=="None";
        });
        Check("Public Quaeritis leaving the field creates an unresolved trigger obligation",
            "23:16:06-07 Zeke banishes Quaeritis then Fallen of Albaz appears; KB or public text","True",()=>{
            var f=Otk();var quaeritis=f.Add(72272462,1,CardLocation.MonsterZone);
            var n=Call(f.Bot,"RouteSnapshot");
            if(Call(f.Bot,"PublicLeaveEvents",quaeritis).ToString()=="None")return false;
            var dep=typeof(SkyStriker2026Executor).GetNestedType("Departure",Flags);
            var control=Call(n,"Copy");
            Call(f.Bot,"RouteRemoveCore",control,0,false,false,Enum.Parse(dep,"None"));
            Call(f.Bot,"RouteRemoveCore",n,0,false,false,Enum.Parse(dep,"Leave, Banish"));
            var proof=Call(f.Bot,"BfsTerminal",n);
            return (int)Field(control,"PendingEnemyTrigger")==0&&(int)Field(n,"PendingEnemyTrigger")!=0&&
                !Field(proof,"Objectives").ToString().Contains("ClearBoard")&&(int)Field(proof,"Lethal")==0;
        });
        Check("Cartesia quick Fusion is an adverse outcome for Anchor",
            "23:16:05 Anchor target escapes via Fusion; no invented exact Extra Deck card","True",()=>{
            var f=Otk();var cartesia=f.Add(95515789,1,CardLocation.MonsterZone);
            f.Add(98338152,0,CardLocation.Hand);
            var n=Call(f.Bot,"RouteSnapshot");
            if(!(bool)Call(f.Bot,"PublicQuickFusion",cartesia))return false;
            var action=Call(f.Bot,"SpellRoute",n,98338152,0,0,false,null);
            Call(f.Bot,"AddPublicRemovalOutcomes",n,action);
            return ((System.Collections.IEnumerable)Call(action,"Failures")).Cast<object>()
                .Any(x=>(int)Field(x,"PendingEnemyTrigger")!=0);
        });
        Check("Sanctifire-injected own Maxx C is a real occupied zone, not a Sky Striker material",
            "23:13:18-19 Maxx C returned to our Main Monster Zone","True",()=>{
            var f=Otk();f.Add(23434538,0,CardLocation.MonsterZone,0);
            var n=Call(f.Bot,"RouteSnapshot");
            return n!=null&&!(bool)Call(f.Bot,"RouteOpen",n)&&!(bool)Call(f.Bot,"RouteSkyBody",23434538)&&
                !((System.Collections.IEnumerable)Call(f.Bot,"RouteMaterials",n,63288573)).Cast<object>().Any();
        });
        Check("Crown fuel is not a nonlethal goal when Engage and ROTA are usable",
            "23:16:03 Crown set and consumed by Linkage while starters remain","True",()=>{
            var f=Otk();f.Add(62962630,1,CardLocation.MonsterZone);
            f.Add(98829635,0,CardLocation.SpellZone);
            f.Add(9726840,0,CardLocation.Hand);
            f.Add(63166095,0,CardLocation.Hand);
            f.Add(32807846,0,CardLocation.Hand);
            f.Duel.Fields[0].SetInitialDeck(new[]{26077387,37351133,52340444,63166095,34433770}.Select(NamedCard.Get).ToList());
            var n=Call(f.Bot,"RouteSnapshot");
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>();
            var burn=edges.FirstOrDefault(x=>(int)Field(x,"Id")==9726840&&(int)Field(x,"Fuel")==98829635);
            if(burn==null)return false;
            var paid=Field(burn,"Success");
            var proof=Call(f.Bot,"BfsTerminal",paid);
            return (bool)Field(paid,"SpentProtectedFuel")&&
                !Field(proof,"Objectives").ToString().Contains("KeepEngine")&&
                !Field(proof,"Objectives").ToString().Contains("Control");
        });
        Check("V44 temporary Anchor control is not permanent board removal",
            "Borrowed monster returns in End Phase unless used; no false ClearBoard or recovery witness","True",()=>{
            // Anchor must target an EFFECT monster, not normal Blue-Eyes.
            var f=Otk();f.Add(38517737,1,CardLocation.MonsterZone,0);
            f.Add(98338152,0,CardLocation.Hand);f.Add(63166095,0,CardLocation.Hand);
            f.Add(9726840,0,CardLocation.Grave);f.Add(63166095,0,CardLocation.Grave);
            f.Add(98338152,0,CardLocation.Grave);
            var n=Call(f.Bot,"RouteSnapshot");
            Put(n,"Spells",3);
            var edges=((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",n)).Cast<object>();
            var steal=edges.FirstOrDefault(x=>(int)Field(x,"Id")==98338152&&(bool)Field(x,"TakeControl"));
            if(steal==null)return false;
            var borrowed=Field(steal,"Success");
            var proof=Call(f.Bot,"RouteValue",borrowed);
            bool held=!(bool)Call(f.Bot,"RoutePermanentlyGone",borrowed,0)&&
                !(bool)Call(f.Bot,"RouteOpen",borrowed)&&!Field(proof,"Objectives").ToString().Contains("ClearBoard");
            ((List<int>)Field(borrowed,"Bodies")).Remove(-1);
            Call(f.Bot,"RouteToGrave",borrowed,-1,true);
            return held&&(bool)Call(f.Bot,"RoutePermanentlyGone",borrowed,0)&&(bool)Call(f.Bot,"RouteOpen",borrowed);
        });
        Check("V44 Fallen holds against Branded Retribution in our Draw Phase",
            "Fallen cannot stop GY recovery and should not spend interaction for an unrelated target","True",()=>{
            var f=new Fixture(2,0);f.Duel.Phase=DuelPhase.Draw;
            f.Add(87746184,0,CardLocation.Extra);f.Add(78397661,0,CardLocation.Extra);
            f.Add(32731036,1,CardLocation.MonsterZone,0);f.Add(95515789,1,CardLocation.MonsterZone,2);
            f.Add(44146295,1,CardLocation.MonsterZone,4);f.Add(32756828,1,CardLocation.SpellZone,0);
            f.Chain(f.Add(17751597,1,CardLocation.Grave),0);
            var fallen=f.Add(30271097,0,CardLocation.Hand);
            return !f.Handler("Fallen",fallen);
        });
        Check("V44 Fallen holds in opposing Draw Phase until committed action",
            "Beast is face-up but has not activated; retain interruption","True",()=>{
            var f=new Fixture(3,1);f.Duel.Phase=DuelPhase.Draw;
            f.Add(78397661,0,CardLocation.Extra);f.Add(95515789,1,CardLocation.MonsterZone,2);
            f.Add(32756828,1,CardLocation.SpellZone,0);
            return !f.Handler("Fallen",f.Add(30271097,0,CardLocation.SpellZone));
        });
        Check("V44 Maxx C does not veto a real control and recovery endboard",
            "Three additional draws do not erase an achieved defensive objective","True",()=>{
            var f=new Fixture(1,0);var n=Endboard(f,OpeningState(f));
            var before=Call(f.Bot,"RouteValue",n);
            Put(n,"MaxxActive",true);Put(n,"EnemyDraws",3);
            var after=Call(f.Bot,"RouteValue",n);
            return (int)Field(before,"Setup")==3&&(int)Field(after,"Setup")==3;
        });
        Check("Maxx C draws persist between real planning prompts",
            "OnDraw event and next snapshot; do not reset opponent draws on each action","True",()=>{
            var f=Otk();Put(f.Bot,"enemyMaxxActive",true);
            f.Bot.OnDraw(1);f.Bot.OnDraw(1);
            var n=Call(f.Bot,"RouteSnapshot");
            return (int)Field(n,"EnemyDraws")==2;
        });
        Check("Fallen of Albaz receives Anchor before Crown when no other monster counter is present",
            "23:13:15 missed Fusion disruption; actual legal chain choices","True",()=>{
            var f=new Fixture(3,1);f.Add(25072579,0,CardLocation.MonsterZone,5);
            var anchor=f.Add(98338152,0,CardLocation.SpellZone,0);
            var crown=f.Add(98829635,0,CardLocation.SpellZone,1);
            var albaz=f.Add(68468459,1,CardLocation.MonsterZone,0);
            f.Chain(albaz,0);
            if(!(bool)Call(f.Bot,"MeaningfulHostileEffect",albaz))return false;
            return f.Offer(anchor,crown)==0;
        });
        Check("Removing public Colossus unlocks subsequent Deck search",
            "Going-second projection, no unresolved Droll","True",()=>{
            var f=new Fixture(2,0);f.Add(15291624,1,CardLocation.MonsterZone);
            object s=OpeningState(f);if((bool)Field(s,"CanSearch")&&
                (bool)Call(f.Bot,"DefaultCheckWhetherBotCanSearch"))return false;
            Put(s,"CanSearch",false);
            Call(f.Bot,"RouteRemove",s,0,false,false);
            return (bool)Field(s,"CanSearch");
        });
        Check("Removing Colossus does not erase a resolved Droll restriction",
            "Independent lingering restriction","True",()=>{
            var f=new Fixture(2,0);f.Add(15291624,1,CardLocation.MonsterZone);
            var resolved=(List<int>)typeof(DefaultExecutor).GetField("resolvedEffectIdList",Flags).GetValue(f.Bot);
            resolved.Add(94145021);
            object s=OpeningState(f);Put(s,"CanSearch",false);
            Call(f.Bot,"RouteRemove",s,0,false,false);
            return !(bool)Field(s,"CanSearch");
        });
        Check("Name-negated Engage is not a successful future action",
            "Crossout known name, no invented searches","True",()=>{
            var f=new Fixture(1,0);
            var names=(List<int>)typeof(DefaultExecutor).GetField("crossoutDesignatorIdList",Flags).GetValue(f.Bot);
            names.Add(63166095);
            object s=OpeningState(f);
            return !((System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",s)).Cast<object>()
                .Any(edge=>(int)Field(edge,"Id")==63166095&&
                    (ExecutorType)Field(edge,"Type")==ExecutorType.Activate);
        });
        Check("Raye opening still projects 8500","Game8 clear-board OTK","8500",()=>{
            var f=Otk();f.Add(26077387,0,CardLocation.MonsterZone);
            f.Add(9726840,0,CardLocation.Grave);return Call(f.Bot,"RayeDamage");
        });
        Check("Linkage opening still projects 8000","Game8 clear-board OTK","8000",()=>{
            var f=Otk();f.Add(9726840,0,CardLocation.Hand);
            return Call(f.Bot,"LinkageDamage");
        });
        Check("Every current deck ID has generated KB or reviewed data",
            "Packaged KB lookup; profile extraction is not full semantic verification","True",()=>{
            var f=new Fixture(1,0);
            var ids=new[]{26077387,37351133,73642296,14558127,23434538,94145021,35261759,
                63166095,20508881,25311006,30271097,34433770,9726840,52340444,32807846,
                70368879,65681983,98338152,24299458,98829635,76072561,87746184,78397661,
                93039339,98462037,75147529,63013339,90673288,63288573,8491308,25072579};
            return ids.All(id=>(bool)Field(Call(f.Bot,"Profile",id),"Found"));
        });
    }
    private static void Run()
    {
        Check("Raye projects 8500", "Game8 / combo 46; clear board", "8500", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(9726840, 0, CardLocation.Grave);
            return Call(f.Bot, "RayeDamage");
        });
        Check("Enter battle with Raye", "Game8 / combo 46", "True", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(9726840, 0, CardLocation.Grave);
            return Call(f.Bot, "StartBattle");
        });
        Check("Raye does not tag before attack", "Battle timing", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            return f.Handler("Raye", f.Add(26077387, 0, CardLocation.MonsterZone));
        });
        Check("Linkage opener projects 8000", "Game8", "8000", () =>
        {
            var f = Otk();
            f.Add(9726840, 0, CardLocation.Hand);
            return Call(f.Bot, "LinkageDamage");
        });
        Check("Zero declines search to preserve split", "Shared once-per-turn", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(9726840, 0, CardLocation.Hand);
            return f.Handler("Zero", zero, 0);
        });
        Check("Raye escapes Dimensional Prison on own Battle Phase", "23:16:31 replay; target already public", "True", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            var prison = f.Add(70342110, 1, CardLocation.SpellZone);
            f.Chain(prison, 0, raye);
            return f.Handler("Raye", raye);
        });
        Check("Raye does not tag against unrelated trap", "Targeted escape negative control", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            var prison = f.Add(70342110, 1, CardLocation.SpellZone);
            f.Chain(prison, 0);
            return f.Handler("Raye", raye);
        });
        Check("First chain records Zero HOPT before ChainInfo append", "GameBehavior callback order", "True", () =>
        {
            var f = new Fixture(2, 0);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Duel.LastChainLocation = CardLocation.MonsterZone;
            f.Bot.OnChaining(0, zero);
            return typeof(SkyStriker2026Executor).GetField("zeroSpent", Flags).GetValue(f.Bot);
        });
        Check("First chain records Raye tag before ChainInfo append", "GameBehavior callback order", "True", () =>
        {
            var f = new Fixture(2, 0);
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Duel.LastChainLocation = CardLocation.MonsterZone;
            f.Bot.OnChaining(0, raye);
            return typeof(SkyStriker2026Executor).GetField("rayeTagSpent", Flags).GetValue(f.Bot);
        });
        Check("Zero holds against unrelated Dragon Ravine plus live omni-negate", "23:16:33 replay", "False", () =>
        {
            var f = new Fixture(3, 1);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Chain(f.Add(62265044, 1, CardLocation.SpellZone, 5), 0);
            return f.Handler("Zero", zero, 1);
        });
        Check("Zero escapes an actual hostile target", "Positive defensive response", "True", () =>
        {
            var f = new Fixture(3, 1);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            f.Chain(f.Add(70342110, 1, CardLocation.SpellZone), 0, zero);
            return f.Handler("Zero", zero, 1);
        });
        Check("Lemnisgate does not bounce only a replayable Field Spell", "23:16:33 replay", "False", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(63288573, 0, CardLocation.Grave);
            f.Add(76072561, 0, CardLocation.Grave);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Add(34433770, 0, CardLocation.Grave);
            var ravine = f.Add(62265044, 1, CardLocation.SpellZone, 5);
            f.Chain(ravine, 0);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.SpellZone));
        });
        Check("Keep Shizuku for End Phase search", "23:16:32 replay", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return f.Handler("SummonAmatsu", f.Add(25072579, 0, CardLocation.Extra));
        });
        Check("Keep successful final Roze extension", "23:16:36 replay; 2200 LP remains", "True", () =>
        {
            var f = new Fixture(4, 0);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 2200;
            var oldRoze = f.Add(37351133, 0, CardLocation.MonsterZone);
            oldRoze.Attacked = true;
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return f.Handler("Roze", f.Add(37351133, 0, CardLocation.Hand));
        });
        Check("Crown suppresses known recurring negate before Zero", "23:16:33 replay; opponent turn", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            f.Add(61257789, 1, CardLocation.MonsterZone);
            return f.Handler("Crown", f.Add(98829635, 0, CardLocation.SpellZone));
        });
        Check("Fallen holds against a resolving normal draw spell", "V2 Assault Teleport chain; equivalent public normal spell type", "False", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(87746184, 0, CardLocation.Extra);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Chain(f.Add(70368879, 1, CardLocation.SpellZone), 0);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.SpellZone));
        });
        Check("Fallen holds against idle Field Spell without a current blocker", "V7 00:47:45 Dragon Ravine", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(87746184, 0, CardLocation.Extra);
            f.Add(62265044, 1, CardLocation.SpellZone, 5);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.Hand));
        });
        Check("Lemnisgate declines optional bounce of resolving draw spell", "V2 Shizuku self-bounce", "False", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Chain(f.Add(70368879, 1, CardLocation.SpellZone), 0);
            f.Chain(f.Add(34433770, 0, CardLocation.SpellZone), 0);
            return f.Bot.OnSelectYesNo(34433770 * 16 + 1);
        });
        Check("Lemnisgate declines target already covered by Fallen", "No redundant removal", "False", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            var enemy = f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Chain(f.Add(30271097, 0, CardLocation.SpellZone), 0, enemy);
            f.Chain(f.Add(34433770, 0, CardLocation.SpellZone, 1), 0);
            return f.Bot.OnSelectYesNo(34433770 * 16 + 1);
        });
        Check("Lemnisgate still accepts useful opposing monster bounce", "Positive control", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Chain(f.Add(34433770, 0, CardLocation.SpellZone), 0);
            return f.Bot.OnSelectYesNo(34433770 * 16 + 1);
        });
        Check("Legal Droll offer after opponent effect draw", "V2 Assault Teleport draw two", "True", () =>
        {
            var f = new Fixture(3, 1);
            return f.Handler("Droll", f.Add(94145021, 0, CardLocation.Hand));
        });
        Check("Linkage escapes Zero into Kagari before Hayate", "V2 second Dimensional Prison", "63288573", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Add(63288573, 0, CardLocation.Extra);
            f.Add(8491308, 0, CardLocation.Extra);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Chain(f.Add(70342110, 1, CardLocation.SpellZone), 0, zero);
            if (!f.Handler("Linkage", f.Add(9726840, 0, CardLocation.Hand))) return 0;
            return typeof(SkyStriker2026Executor).GetField("linkageTarget", Flags).GetValue(f.Bot);
        });
        Check("Upstart waits for available Kagari recovery", "V2 Turn 2 Main2", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(8491308, 0, CardLocation.MonsterZone, 5);
            f.Add(63288573, 0, CardLocation.Extra);
            f.Add(63166095, 0, CardLocation.Grave);
            return f.Handler("DrawUpstart", f.Add(70368879, 0, CardLocation.Hand));
        });
        Check("Reject TY-PHON over live Zero and Linkage", "V3 Turn 4; 6500 LP and one unknown set monster", "False", () =>
        {
            var f = Otk();
            f.Duel.Turn = 4;
            f.Duel.Fields[1].LifePoints = 6500;
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(9726840, 0, CardLocation.Hand);
            f.Add(26077387, 0, CardLocation.Hand);
            var defender = f.Add(61257789, 1, CardLocation.MonsterZone);
            Set(defender, "Position", (int)CardPosition.FaceDownDefence);
            return f.Handler("SummonTyphon", f.Add(93039339, 0, CardLocation.Extra));
        });
        Check("TY-PHON remains available for bounce lethal", "Single blocker; no other immediate lethal", "True", () =>
        {
            var f = new Fixture(4, 0);
            f.Duel.Fields[1].LifePoints = 2900;
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Add(61257789, 1, CardLocation.MonsterZone);
            return f.Handler("SummonTyphon", f.Add(93039339, 0, CardLocation.Extra));
        });
        Check("Recover existing TY-PHON with Raye and Azalea", "V3 Main Monster Zone lock", "True", () =>
        {
            var f = new Fixture(6, 0);
            f.Add(93039339, 0, CardLocation.MonsterZone);
            f.Add(98462037, 0, CardLocation.Extra);
            return f.Handler("NormalAce", f.Add(26077387, 0, CardLocation.Hand));
        });
        Check("Do not consume Raye before Azalea clears TY-PHON", "Recovery material preservation", "False", () =>
        {
            var f = new Fixture(6, 0);
            f.Add(93039339, 0, CardLocation.MonsterZone);
            f.Add(26077387, 0, CardLocation.MonsterZone, 1);
            f.Add(98462037, 0, CardLocation.Extra);
            f.Add(63166095, 0, CardLocation.Grave);
            return f.Handler("SummonKagari", f.Add(63288573, 0, CardLocation.Extra));
        });
        Check("Expand old Shizuku instead of passing into battle", "V2 stale board", "False", () =>
        {
            var f = new Fixture(6, 0);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Add(76072561, 0, CardLocation.Extra);
            f.Add(26077387, 0, CardLocation.Hand);
            return Call(f.Bot, "StartBattle");
        });
        Check("Normal Raye alongside old Shizuku", "V2 stale board", "True", () =>
        {
            var f = new Fixture(6, 0);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Add(76072561, 0, CardLocation.Extra);
            return f.Handler("NormalAce", f.Add(26077387, 0, CardLocation.Hand));
        });
        Check("Mirror Force tag for Raye graveyard recovery", "V2 non-targeting destruction", "True", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Chain(f.Add(44095762, 1, CardLocation.SpellZone), 0);
            return f.Handler("Raye", raye);
        });
        Check("Desires not necessary with working Kagari and Engage recovery", "V2 Main2 banish ten", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            f.Add(63166095, 0, CardLocation.Grave);
            return f.Handler("DrawDesires", f.Add(35261759, 0, CardLocation.Hand));
        });
        Check("Fallen does not duplicate pending Droplet", "V3 23:52:36 redundant disruption", "False", () =>
        {
            var f = new Fixture(9, 1);
            var enemy = f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Add(87746184, 0, CardLocation.Extra);
            f.Chain(enemy, 0);
            f.Add(70368879, 0, CardLocation.Hand);
            var droplet = f.Add(24299458, 0, CardLocation.SpellZone);
            if (!f.Handler("Droplet", droplet)) return true;
            f.Chain(droplet, 0);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.SpellZone, 1));
        });
        Check("TY-PHON probes unknown set defense", "V3 repeated empty Battle Phase; no hidden DEF inspection", "True", () =>
        {
            var f = new Fixture(6, 0);
            f.Duel.Fields[1].MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            return Call(f.Bot, "CanProbeSetMonster", f.Add(93039339, 0, CardLocation.MonsterZone));
        });
        Check("Raye can probe set defense with healthy LP", "Avoid permanent set-monster stall", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Fields[1].MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            f.Add(8491308, 0, CardLocation.Extra);
            return Call(f.Bot, "CanProbeSetMonster", f.Add(26077387, 0, CardLocation.MonsterZone));
        });
        Check("Do not stack Fallen on own resolved-intent disruption", "V3 Droplet then Fallen on same monster", "False", () =>
        {
            var f = new Fixture(9, 1);
            f.Add(87746184, 0, CardLocation.Extra);
            var enemy = f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Chain(enemy, 0);
            f.Chain(f.Add(24299458, 0, CardLocation.SpellZone), 0);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.SpellZone, 1));
        });
        Check("Do not set duplicate HOPT Fallen", "V3 two copies occupy backrow", "False", () =>
        {
            var f = new Fixture(4, 0);
            f.Add(30271097, 0, CardLocation.SpellZone);
            return f.Handler("SetDefense", f.Add(30271097, 0, CardLocation.Hand));
        });
        Check("Fallen may respond again if previous removal is negated", "A negated pending link must not reserve its target", "False", () =>
        {
            var f = new Fixture(3, 1);
            var enemy = f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Chain(enemy, 0);
            f.Chain(f.Add(30271097, 0, CardLocation.SpellZone), 0, enemy);
            f.Duel.NegatedChainIndexList.Add(2);
            return Call(f.Bot, "AlreadyCovered", enemy);
        });
        Check("Raye selects Kagari exact lethal rather than Hayate", "V4 00:08:23; 2100 LP, six GY spells, Zero already spent", "63288573", () =>
        {
            var f = Otk();
            f.Duel.Turn = 4;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 2100;
            foreach (int id in new[] { 20508881, 70368879, 30271097, 30271097, 34433770, 63166095 })
                f.Add(id, 0, CardLocation.Grave);
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            var roze = f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            raye.Attacked = roze.Attacked = true;
            f.Add(9726840, 0, CardLocation.Hand);
            typeof(SkyStriker2026Executor).GetField("zeroSpent", Flags).SetValue(f.Bot, true);
            var summoned = (HashSet<int>)typeof(SkyStriker2026Executor).GetField("summonedLinks", Flags).GetValue(f.Bot);
            summoned.Add(76072561);
            if (!f.Handler("Raye", raye)) return 0;
            return typeof(SkyStriker2026Executor).GetField("tagTarget", Flags).GetValue(f.Bot);
        });
        Check("Kagari keeps exact 2100 ATK instead of recovering a Spell", "V4 missed lethal by 600", "False", () =>
        {
            var f = new Fixture(4, 0);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 2100;
            var kagari = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(kagari, "Attack", 2100);
            return f.Handler("Kagari", kagari);
        });
        Check("Kagari may recover when 100 ATK loss still leaves lethal", "Positive control", "True", () =>
        {
            var f = new Fixture(4, 0);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 2000;
            var kagari = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(kagari, "Attack", 2100);
            return f.Handler("Kagari", kagari);
        });
        Check("Hornet Drones is a starter", "V4 opening hand", "True", () =>
        {
            var f = Otk();
            f.Add(52340444, 0, CardLocation.Hand);
            return Call(f.Bot, "StarterInHand");
        });
        Check("Do not Upstart before converting token into Kagari", "V4 healed enemy before recovery", "False", () =>
        {
            var f = Otk();
            f.Add(52340445, 0, CardLocation.MonsterZone);
            f.Add(52340444, 0, CardLocation.Grave);
            return f.Handler("DrawUpstart", f.Add(70368879, 0, CardLocation.Hand));
        });
        Check("Kagari prefers Drones over Widow Anchor if no other engine spell", "V4 recovery instead of a dead end", "52340444", () =>
        {
            var f = Otk();
            f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            var drones = f.Add(52340444, 0, CardLocation.Grave);
            var anchor = f.Add(98338152, 0, CardLocation.Grave);
            var order = (List<int>)Call(f.Bot, "SearchOrder", false, true, false);
            return order.IndexOf(drones.Id) < order.IndexOf(anchor.Id) ? drones.Id : anchor.Id;
        });
        Check("Replan Zero conversion when one Linkage is already lethal", "Open board: no unnecessary split", "linkage", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 2600;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            f.Add(9726840, 0, CardLocation.Hand);
            f.Add(63166095, 0, CardLocation.Grave);
            var plan = Call(f.Bot, "CurrentFinish");
            return plan.GetType().GetField("Action", Flags).GetValue(plan);
        });
        Check("Replan split with self-destruction of Roze to unlock Linkage", "Open board: preserving Roze misses lethal; clearing it enables extension", "True", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 6000;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            f.Add(9726840, 0, CardLocation.Hand);
            foreach (int id in new[] { 20508881, 70368879, 30271097, 30271097, 34433770, 63166095 })
                f.Add(id, 0, CardLocation.Grave);
            // Only one conversion Link available besides Kagari.
            var shizuku = f.Duel.Fields[0].ExtraDeck.First(c => c.IsCode(90673288));
            f.Duel.Fields[0].ExtraDeck.Remove(shizuku);
            // No known DARK in GY before splitting.
            var state = Call(f.Bot, "FinishSnapshot");
            state.GetType().GetField("RayeGY", Flags).SetValue(state, false);
            var plan = Call(f.Bot, "FinishChoose", state, 13);
            return plan.GetType().GetField("ClearRoze", Flags).GetValue(plan);
        });
        Check("Replan after actual LP update, do not split before attacking", "Zero starts battle", "attack", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 7100;
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(9726840, 0, CardLocation.Hand);
            var plan = Call(f.Bot, "CurrentFinish");
            return plan.GetType().GetField("Action", Flags).GetValue(plan);
        });
        Check("Previous-turn Zero can be replaced by a second Zero after split", "V6 00:25:04; exact open-board 8000", "8000", () =>
        {
            var f = Otk();
            f.Duel.Turn = 3;
            f.Duel.Phase = DuelPhase.BattleStart;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            Set(zero, "Attack", 3000);
            foreach (int id in new[] { 30271097, 34433770, 63166095 })
                f.Add(id, 0, CardLocation.Grave);
            var plan = Call(f.Bot, "CurrentFinish");
            return plan.GetType().GetField("Damage", Flags).GetValue(plan);
        });
        Check("Same-turn Zero cannot be summoned again", "SetSPSummonOnce negative control", "7800", () =>
        {
            var f = Otk();
            f.Duel.Turn = 3;
            f.Duel.Phase = DuelPhase.BattleStart;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            Set(zero, "Attack", 3000);
            foreach (int id in new[] { 30271097, 34433770, 63166095 })
                f.Add(id, 0, CardLocation.Grave);
            ((HashSet<int>)typeof(SkyStriker2026Executor).GetField("summonedLinks", Flags).GetValue(f.Bot)).Add(76072561);
            var plan = Call(f.Bot, "CurrentFinish");
            return plan.GetType().GetField("Damage", Flags).GetValue(plan);
        });
        Check("Linkage can convert previous-turn Zero into a fresh Zero", "Same-name replacement is legal after old body leaves", "76072561", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 3000;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            var link = f.Add(9726840, 0, CardLocation.Hand);
            if (!f.Handler("Linkage", link)) return 0;
            return typeof(SkyStriker2026Executor).GetField("linkageTarget", Flags).GetValue(f.Bot);
        });
        Check("Engage extends insufficient open-board damage before battle", "Known Linkage search, no assumed draw", "9726840", () =>
        {
            var f = Otk();
            f.Duel.Turn = 3;
            f.Duel.Fields[0].SetInitialDeck(new[] { NamedCard.Get(9726840), NamedCard.Get(9726840) });
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(63166095, 0, CardLocation.Hand);
            ((HashSet<int>)typeof(SkyStriker2026Executor).GetField("summonedLinks", Flags).GetValue(f.Bot)).Add(76072561);
            var order = (List<int>)Call(f.Bot, "SearchOrder", false, false, false);
            return order[0];
        });
        Check("Lemnisgate conserves third pair when four cards already open lethal", "One blocker plus backrow; old boosted Zero", "2", () =>
        {
            var f = Otk();
            f.Duel.Turn = 3;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            Set(zero, "Attack", 3000);
            f.Add(63288573, 0, CardLocation.Grave);
            foreach (int id in new[] { 63166095, 63166095, 9726840, 30271097 })
                f.Add(id, 0, CardLocation.Grave);
            f.Add(61257789, 1, CardLocation.MonsterZone);
            f.Add(62265044, 1, CardLocation.SpellZone);
            var lem = f.Add(34433770, 0, CardLocation.Hand);
            if (!f.Handler("Lemnisgate", lem)) return 0;
            return typeof(SkyStriker2026Executor).GetField("recyclePairs", Flags).GetValue(f.Bot);
        });
        Check("Prefer Fallen alone against Crystal Wing", "V6 00:43:50; one face-up blocker and both breakers available", "False", () =>
        {
            var f = Otk();
            f.Add(50954680, 1, CardLocation.MonsterZone);
            f.Add(87746184, 0, CardLocation.Extra);
            f.Add(30271097, 0, CardLocation.Hand);
            f.Add(20508881, 0, CardLocation.Hand);
            return f.Handler("Droplet", f.Add(24299458, 0, CardLocation.Hand));
        });
        Check("Droplet remains an option when Fallen was spent", "One breaker may fail; do not disable the fallback", "True", () =>
        {
            var f = Otk();
            f.Add(50954680, 1, CardLocation.MonsterZone);
            f.Add(87746184, 0, CardLocation.Extra);
            f.Add(30271097, 0, CardLocation.Hand);
            f.Add(20508881, 0, CardLocation.Hand);
            typeof(SkyStriker2026Executor).GetField("fallenSpent", Flags).SetValue(f.Bot, true);
            return f.Handler("Droplet", f.Add(24299458, 0, CardLocation.Hand));
        });
        Check("Preserve Droplet against battle-removable Assault Beast", "V7 00:48:52; Raye and Drones available", "False", () =>
        {
            var f = Otk();
            f.Add(3431737, 1, CardLocation.MonsterZone);
            f.Add(26077387, 0, CardLocation.Hand);
            f.Add(52340444, 0, CardLocation.Hand);
            return f.Handler("Droplet", f.Add(24299458, 0, CardLocation.Hand));
        });
        Check("Do not spend Fallen on battle-removable Assault Beast", "Actual blocker priority", "False", () =>
        {
            var f = Otk();
            f.Add(3431737, 1, CardLocation.MonsterZone);
            f.Add(26077387, 0, CardLocation.Hand);
            f.Add(87746184, 0, CardLocation.Extra);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.Hand));
        });
        Check("Preserve Lemnisgate in Main2 against set backrow", "V7 00:48:54; four cards recycled for no lasting tempo", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(63288573, 0, CardLocation.Grave);
            f.Add(76072561, 0, CardLocation.Grave);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Add(52340444, 0, CardLocation.Grave);
            var set = f.Add(44095762, 1, CardLocation.SpellZone);
            Set(set, "Position", (int)CardPosition.FaceDownDefence);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.Hand));
        });
        Check("Fallen can remove an active persistent spell", "Field Spell effect committed", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Add(87746184, 0, CardLocation.Extra);
            var ravine = f.Add(62265044, 1, CardLocation.SpellZone, 5);
            f.Chain(ravine, 0);
            return f.Handler("Fallen", f.Add(30271097, 0, CardLocation.SpellZone));
        });
        Check("Negate threat requires an answer, ordinary beatable body does not", "Crystal Wing versus Assault Beast", "True", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.Hand);
            var boss = f.Add(50954680, 1, CardLocation.MonsterZone);
            var body = f.Add(3431737, 1, CardLocation.MonsterZone, 1);
            return (bool)Call(f.Bot, "MustAddressThreat", boss) && !(bool)Call(f.Bot, "MustAddressThreat", body);
        });
        Check("Hold Lemnisgate on quiet opponent board", "Wait for committed action", "False", () =>
        {
            var f = Otk();
            f.Duel.Player = 1;
            f.Add(63288573, 0, CardLocation.Grave);
            f.Add(76072561, 0, CardLocation.Grave);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Add(52340444, 0, CardLocation.Grave);
            f.Add(50954680, 1, CardLocation.MonsterZone);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.SpellZone));
        });
        Check("Lemnisgate rescues backrow from Duster", "V8 01:00:08; two recycle pairs and four threatened backrow", "True", () =>
        {
            var f = new Fixture(2, 1);
            f.Add(63288573, 0, CardLocation.Grave);
            f.Add(90673288, 0, CardLocation.Grave);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Add(9726840, 0, CardLocation.Grave);
            var fallen = f.Add(30271097, 0, CardLocation.SpellZone, 1);
            Set(fallen, "Position", (int)CardPosition.FaceDownDefence);
            f.Chain(f.Add(18144506, 1, CardLocation.SpellZone), 0);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.SpellZone));
        });
        Check("Rescue only actually threatened set cards", "MST target versus other backrow", "True", () =>
        {
            var f = new Fixture(3, 1);
            var fallen = f.Add(30271097, 0, CardLocation.SpellZone, 1);
            var anchor = f.Add(98338152, 0, CardLocation.SpellZone, 2);
            Set(fallen, "Position", (int)CardPosition.FaceDownDefence);
            Set(anchor, "Position", (int)CardPosition.FaceDownDefence);
            f.Chain(f.Add(5318639, 1, CardLocation.SpellZone), 0, fallen);
            return (bool)Call(f.Bot, "RescueBackrow", fallen) && !(bool)Call(f.Bot, "RescueBackrow", anchor);
        });
        Check("Hold Lemnisgate GY after Zero clears last enemy", "V8 01:00:08; preserve Raye and Roze", "False", () =>
        {
            var f = new Fixture(2, 1);
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            f.Add(75147529, 0, CardLocation.Extra);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.Grave), 2);
        });
        Check("Lemnisgate GY permits Zeke to remove urgent threat", "Opponent has Crystal Wing and we have two legal materials", "True", () =>
        {
            var f = new Fixture(2, 1);
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            f.Add(75147529, 0, CardLocation.Extra);
            f.Add(50954680, 1, CardLocation.MonsterZone);
            return f.Handler("Lemnisgate", f.Add(34433770, 0, CardLocation.Grave), 2);
        });
        Check("Zeke can clear Alternative without spending Zero", "Two materials and 3000 ATK enemy", "True", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            f.Add(75147529, 0, CardLocation.Extra);
            f.Add(38517737, 1, CardLocation.MonsterZone);
            return Call(f.Bot, "SummonZeke");
        });
        Check("Camellia can convert into Link-1 to send problem monster", "Two Effect monsters and available Kagari", "True", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            f.Add(63013339, 0, CardLocation.Extra);
            f.Add(38517737, 1, CardLocation.MonsterZone);
            return Call(f.Bot, "SummonCamellia");
        });
        Check("Zeke consumes borrowed monster even with no enemy remaining", "Anchor material conversion must reopen Main Monster Zone", "True", () =>
        {
            var f = Otk();
            f.Add(8491308, 0, CardLocation.MonsterZone, 5);
            var borrowed = f.Add(38517737, 0, CardLocation.MonsterZone);
            f.Add(75147529, 0, CardLocation.Extra);
            ((HashSet<ClientCard>)typeof(SkyStriker2026Executor).GetField("borrowedMonsters", Flags).GetValue(f.Bot)).Add(borrowed);
            return Call(f.Bot, "SummonZeke");
        });
        Check("Do not feed spell-only Droplet into several live counters", "Arena BE2025 M#498985862 duel 1", "False", () =>
        {
            var f = Otk();
            f.Add(89604813, 1, CardLocation.MonsterZone);
            f.Add(12381100, 1, CardLocation.MonsterZone, 1);
            f.Add(52340444, 0, CardLocation.Hand);
            f.Add(63166095, 0, CardLocation.Hand);
            f.Add(20508881, 0, CardLocation.Hand);
            return f.Handler("Droplet", f.Add(24299458, 0, CardLocation.Hand));
        });
        Check("Retain independent Drones even when Engage is held", "Arena BE2025 M#498985862 duel 1", "True", () =>
        {
            var f = Otk();
            var drone = f.Add(52340444, 0, CardLocation.Hand);
            f.Add(63166095, 0, CardLocation.Hand);
            return !(bool)Call(f.Bot, "CanPayDroplet", drone);
        });
        Check("Droplet can pay a duplicate monster to suppress independent counters", "Legal monster response lock", "2", () =>
        {
            var f = Otk();
            f.Add(89604813, 1, CardLocation.MonsterZone);
            f.Add(12381100, 1, CardLocation.MonsterZone, 1);
            f.Add(26077387, 0, CardLocation.Hand);
            f.Add(26077387, 0, CardLocation.Hand);
            f.Add(20508881, 0, CardLocation.Hand);
            if (!f.Handler("Droplet", f.Add(24299458, 0, CardLocation.Hand))) return 0;
            return typeof(SkyStriker2026Executor).GetField("plannedDropletCount", Flags).GetValue(f.Bot);
        });
        Check("Limit cost pool to one of two duplicate starters", "Never pay both copies as a single Droplet cost", "1", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.Hand);
            f.Add(26077387, 0, CardLocation.Hand);
            return ((List<ClientCard>)Call(f.Bot, "DropletCosts")).Count;
        });
        Check("Observe spent spell negate without exhausting a second boss", "Number 38 plus Magia", "1", () =>
        {
            var f = Otk();
            var number38 = f.Add(63767246, 1, CardLocation.MonsterZone);
            f.Add(12381100, 1, CardLocation.MonsterZone, 1);
            f.Chain(f.Add(63166095, 0, CardLocation.SpellZone), 0);
            f.Bot.OnChaining(1, number38);
            f.Chain(number38,0); // actual server description arrives after callback
            return Call(f.Bot, "SpellNegateCount");
        });
        Check("Zero does not split for nonlethal direct damage", "Arena Blue-Eyes M#498986087 duel 2", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 9000;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            f.Add(9726840, 0, CardLocation.Hand);
            return f.Handler("Zero", zero, 1);
        });
        Check("Linkage is retained when known follow-up cannot finish", "Control instead of damage-only conversion", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 9000;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            return f.Handler("Linkage", f.Add(9726840, 0, CardLocation.Hand));
        });
        Check("Model hand Roze after Raye tags into Kagari", "V8 01:00:12; known hand extender", "3000", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[1].LifePoints = 3000;
            foreach(var c in f.Duel.Fields[0].ExtraDeck.Where(c=>!c.IsCode(63288573)).ToList())f.Duel.Fields[0].ExtraDeck.Remove(c);
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            raye.Attacked = true;
            f.Add(37351133, 0, CardLocation.Hand);
            var plan = Call(f.Bot, "CurrentFinish");
            return plan.GetType().GetField("Damage", Flags).GetValue(plan);
        });
        Check("One visible battle target can be cleared for lethal", "No unnecessary breaker on ordinary small body", "True", () =>
        {
            var f = Otk();
            f.Duel.Fields[1].LifePoints = 1000;
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(79814787, 1, CardLocation.MonsterZone);
            var plan = Call(f.Bot, "FinishThroughBattle");
            return plan != null && (int)plan.GetType().GetField("Damage", Flags).GetValue(plan) >= 1000;
        });
        Check("Talent chooses control when stolen monster opens a material route", "Non-targeted board breaker option", "True", () =>
        {
            var f = Otk();
            f.Add(8491308, 0, CardLocation.MonsterZone, 5);
            f.Add(75147529, 0, CardLocation.Extra);
            var target = f.Add(38517737, 1, CardLocation.MonsterZone);
            return Call(f.Bot, "TalentStealTarget") == target;
        });
        Check("Do not probe five unknown defenders with 2000 ATK", "Arena Enneacraft M#456779314 duel 1", "False", () =>
        {
            var f = Otk();
            for (int i = 0; i < 5; i++)
                f.Duel.Fields[1].MonsterZone[i] = new ClientCard(0, CardLocation.MonsterZone, i, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            return Call(f.Bot, "CanProbeSetMonster", f.Add(76072561, 0, CardLocation.MonsterZone, 5));
        });
        Check("No repeated unknown probe after a previous attack", "Arena Enneacraft 2500 self-inflicted damage", "False", () =>
        {
            var f = Otk();
            f.Duel.Fields[1].MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            typeof(SkyStriker2026Executor).GetField("probedSetThisTurn", Flags).SetValue(f.Bot, true);
            return Call(f.Bot, "CanProbeSetMonster", f.Add(26077387, 0, CardLocation.MonsterZone));
        });
        Check("Do not attack Phantom of Yubel even with high ATK", "Lua c80453041 battle indestructibility and battle damage prevention", "False", () =>
        {
            var f = Otk();
            return Call(f.Bot, "SafeBattleRemoval", f.Add(80453041, 1, CardLocation.MonsterZone), 3000);
        });
        Check("Do not attack Spirit of Yubel under live Nightmare Pain", "Arena Yubel; continuous damage redirection", "False", () =>
        {
            var f = Otk();
            f.Add(65261141, 1, CardLocation.SpellZone);
            return Call(f.Bot, "SafeBattleRemoval", f.Add(90829280, 1, CardLocation.MonsterZone), 3000);
        });
        Check("Use Crown on declared dangerous attack", "Arena Enneacraft held Crown and lost multiple bodies", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[0].LifePoints = 2200;
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[1].BattlingMonster = f.Add(38517737, 1, CardLocation.MonsterZone);
            return f.Handler("Crown", f.Add(98829635, 0, CardLocation.SpellZone));
        });
        Check("Anchor steals attacking effect monster when three spells are available", "Survival rather than hold negation for an effect", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[0].LifePoints = 2200;
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[1].BattlingMonster = f.Add(38517737, 1, CardLocation.MonsterZone);
            foreach (int id in new[] { 63166095, 9726840, 20508881 }) f.Add(id, 0, CardLocation.Grave);
            if (!f.Handler("Anchor", f.Add(98338152, 0, CardLocation.SpellZone))) return false;
            return typeof(SkyStriker2026Executor).GetField("stealAnchor", Flags).GetValue(f.Bot);
        });
        Check("Drop an attacker below lethal damage", "Battle survival when other answers are absent", "True", () =>
        {
            var f = new Fixture(3, 1);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[0].LifePoints = 2200;
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[1].BattlingMonster = f.Add(38517737, 1, CardLocation.MonsterZone);
            f.Add(70368879, 0, CardLocation.Hand);
            return f.Handler("Droplet", f.Add(24299458, 0, CardLocation.SpellZone));
        });
        Check("Crimson Dragon is an engine hub before it makes the boss", "Lua c63436931 quick summon", "True", () =>
        {
            var f = Otk();
            return Call(f.Bot, "EngineHub", f.Add(63436931, 1, CardLocation.MonsterZone));
        });
        Check("Detonator is an engine hub despite lower attack than many bosses", "Lua c34909328 repeated destruction", "True", () =>
        {
            var f = Otk();
            return Call(f.Bot, "EngineHub", f.Add(34909328, 1, CardLocation.MonsterZone));
        });
        Check("Zero preserves split in an emergency enemy battle", "Newly summoned Zero must not search away its defense", "False", () =>
        {
            var f = Otk();
            f.Duel.Player = 1;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[1].BattlingMonster = f.Add(38517737, 1, CardLocation.MonsterZone);
            return f.Handler("Zero", f.Add(76072561, 0, CardLocation.MonsterZone, 5), 0);
        });
        Check("Amatsu is considered instead of a passive Shizuku into multiple live threats", "Lua c25072579 rewrites a field monster effect", "True", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(25072579, 0, CardLocation.Extra);
            f.Add(8491308, 0, CardLocation.MonsterZone, 5);
            f.Add(37818794, 1, CardLocation.MonsterZone);
            f.Add(34909328, 1, CardLocation.MonsterZone, 1);
            return Call(f.Bot, "PreferAmatsu");
        });
        Check("Linkage must not send fuel into a full grave redirect", "V12 M#917777126 duel 2; c9726840 requires arrival in GY", "False", () =>
        {
            var f = Otk();
            f.Add(48626373, 1, CardLocation.MonsterZone);
            f.Add(98338152, 0, CardLocation.SpellZone);
            return f.Handler("Linkage", f.Add(9726840, 0, CardLocation.Hand));
        });
        Check("Monster-only redirect is not a spell redirect", "Lua c81674782", "True", () =>
        {
            var f = Otk();
            f.Add(81674782, 1, CardLocation.SpellZone);
            return !(bool)Call(f.Bot, "GraveRedirect", false) && (bool)Call(f.Bot, "GraveRedirect", true);
        });
        Check("Forced Extra loss preserves essential unique engine links", "V12 M#917777122 duel 1; enemy chooses effect, bot chooses own cards", "True", () =>
        {
            var f = new Fixture(2, 1);
            foreach(int id in new[]{76072561,76072561,76072561,63288573,63288573,63288573,
                90673288,8491308,87746184,78397661,93039339,98462037})
                f.Add(id,0,CardLocation.Extra);
            var cards=f.Duel.Fields[0].ExtraDeck;
            var result=(IList<ClientCard>)Call(f.Bot,"SelectForcedLoss",cards,5,5,HintMsg.ToGrave);
            return result.Count==5 && cards.Except(result).Any(c=>c.IsCode(76072561)) &&
                cards.Except(result).Any(c=>c.IsCode(63288573)) &&
                cards.Except(result).Any(c=>c.IsCode(90673288)) && cards.Except(result).Any(c=>c.IsCode(8491308));
        });
        Check("Projection does not mutate the real hand or Extra Deck", "Forward search state isolation", "True", () =>
        {
            var f = new Fixture(1,0);
            f.Add(26077387,0,CardLocation.Hand);
            f.Add(63288573,0,CardLocation.Extra);
            f.Add(90673288,0,CardLocation.Extra);
            var state=Call(f.Bot,"RouteSnapshot");
            string before=(string)Call(f.Bot,"RouteKey",state);
            var edges=(System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",state);
            foreach(var ignored in edges) {}
            return before==(string)Call(f.Bot,"RouteKey",state) &&
                f.Duel.Fields[0].Hand.Count==1 && f.Duel.Fields[0].ExtraDeck.Count==2;
        });
        Check("Lookahead compares a real normal summon and downstream link conversions", "Turn one no opponent information required", "True", () =>
        {
            var f = new Fixture(1,0);
            var raye=f.Add(26077387,0,CardLocation.Hand);
            f.Add(63288573,0,CardLocation.Extra);
            f.Add(90673288,0,CardLocation.Extra);
            f.Bot.SetCard(ExecutorType.Summon,raye,-1);
            var routes=(System.Collections.IEnumerable)Call(f.Bot,"MainRoutes");
            bool normal=routes.Cast<object>().Any(x=> (int)x.GetType().GetField("Id",Flags).GetValue(x)==26077387);
            return normal && (bool)Call(f.Bot,"NormalAce");
        });
        Check("Never plan Linkage into link-summon-only monsters", "Lua c75147529, c98462037, c63013339", "True", () =>
        {
            var f = new Fixture(1,0);
            f.Add(9726840,0,CardLocation.Hand);
            f.Add(70368879,0,CardLocation.SpellZone);
            foreach(int id in new[]{75147529,98462037,63013339,63288573})
                f.Add(id,0,CardLocation.Extra);
            var state=Call(f.Bot,"RouteSnapshot");
            var edges=(System.Collections.IEnumerable)Call(f.Bot,"RouteEdges",state);
            bool kagari=false;
            foreach(var edge in edges)
            {
                var t=edge.GetType();
                if((int)t.GetField("Id",Flags).GetValue(edge)!=9726840)continue;
                int next=(int)t.GetField("Next",Flags).GetValue(edge);
                if(next==75147529 || next==98462037 || next==63013339)return false;
                if(next==63288573)kagari=true;
            }
            return kagari;
        });
        Check("Visible spell counter produces a failed activation branch without spending another starter", "Public response model", "True", () =>
        {
            var f = new Fixture(2,0);
            f.Add(12381100,1,CardLocation.MonsterZone);
            f.Add(63166095,0,CardLocation.Hand);
            f.Add(26077387,0,CardLocation.Hand);
            var state=Call(f.Bot,"RouteSnapshot");
            var edge=Call(f.Bot,"SpellRoute",state,63166095,-1,0,false,null);
            var failure=edge.GetType().GetField("Failure",Flags).GetValue(edge);
            if(failure==null)return false;
            var hand=(Dictionary<int,int>)failure.GetType().GetField("H",Flags).GetValue(failure);
            return hand.ContainsKey(26077387) && !hand.ContainsKey(63166095);
        });
        Check("Replan after a public move discards the previous route cache", "Actual action invalidates speculative choices", "True", () =>
        {
            var f=new Fixture(1,0);
            var raye=f.Add(26077387,0,CardLocation.Hand);
            f.Add(63288573,0,CardLocation.Extra);
            Call(f.Bot,"MainRoutes");
            f.Bot.OnMove(raye,0,(int)CardLocation.Hand,0,(int)CardLocation.MonsterZone);
            return typeof(SkyStriker2026Executor).GetField("routeCache",Flags).GetValue(f.Bot)==null;
        });
        Check("No generic activation or summon pass bypasses a card handler", "V13 regression: predicted Zeke removal without actual trigger", "True", () =>
        {
            var f=new Fixture(1,0);
            return !f.Bot.Executors.Any(e=>e.CardId==-1 &&
                (e.Type==ExecutorType.Activate || e.Type==ExecutorType.Summon || e.Type==ExecutorType.SpSummon));
        });
        Check("Zeke retains the compatible target justified before spending materials", "V13 M#463318108 duel 1", "True", () =>
        {
            var f=new Fixture(2,0);
            var zeke=f.Add(75147529,0,CardLocation.Extra);
            f.Add(63288573,0,CardLocation.MonsterZone,5);
            f.Add(26077387,0,CardLocation.MonsterZone,0);
            var enemy=f.Add(89631139,1,CardLocation.MonsterZone);
            f.Bot.SetCard(ExecutorType.SpSummon,zeke,-1);
            if(!(bool)Call(f.Bot,"SummonZeke"))return false;
            var intended=typeof(SkyStriker2026Executor).GetField("plannedZekeTarget",Flags).GetValue(f.Bot);
            if(intended!=enemy)return false;
            f.Duel.Fields[0].MonsterZone[0]=null;
            f.Duel.Fields[0].MonsterZone[5]=null;
            var onField=f.Add(75147529,0,CardLocation.MonsterZone,5);
            if(!f.Handler("Zeke",onField,0))return false;
            f.Chain(onField,0);
            return f.Bot.OnSelectCard(new List<ClientCard>{enemy},1,1,HintMsg.Remove,false).Single()==enemy;
        });
        Check("Do not spend Kagari with no recoverable spell before Shizuku", "Resource economy; turn one", "False", () =>
        {
            var f=new Fixture(1,0);
            f.Add(26077387,0,CardLocation.MonsterZone);
            f.Add(90673288,0,CardLocation.Extra);
            return f.Handler("SummonKagari",f.Add(63288573,0,CardLocation.Extra));
        });
        Check("Temporary removal returns to future pressure", "Zeke Lua c75147529 returns at opposing end phase", "True", () =>
        {
            var f=new Fixture(2,0);
            f.Add(89631139,1,CardLocation.MonsterZone);
            var state=Call(f.Bot,"RouteSnapshot");
            state.GetType().GetField("Removed",Flags).SetValue(state,1);
            state.GetType().GetField("Temporary",Flags).SetValue(state,1);
            var forecast=Call(f.Bot,"Forecast",state);
            return (int)forecast.GetType().GetField("CurrentPressure",Flags).GetValue(forecast)==0 &&
                (int)forecast.GetType().GetField("EndPhasePressure",Flags).GetValue(forecast)==3000;
        });
        Check("Droplet defense halves pressure rather than removing all damage", "Lua c24299458", "False", () =>
        {
            var f=new Fixture(2,0);
            f.Duel.Fields[0].LifePoints=1000;
            f.Add(37818794,1,CardLocation.MonsterZone);
            f.Add(24299458,0,CardLocation.Hand);
            f.Add(70368879,0,CardLocation.Hand);
            var state=Call(f.Bot,"RouteSnapshot");
            var forecast=Call(f.Bot,"Forecast",state);
            return forecast.GetType().GetField("CanSurviveVisible",Flags).GetValue(forecast);
        });
        Check("Open board search remains with existing exact battle policy", "Protect established OTK paths", "True", () =>
        {
            var f=Otk();
            var c=f.Add(9726840,0,CardLocation.Deck);
            return Call(f.Bot,"VerifiedSearch",new List<ClientCard>{c},63166095,c)==null;
        });
        Check("Magia monster negate does not consume the spell allowance", "Lua c12381100 distinct flags", "True", () =>
        {
            var f=Otk();
            var magia=f.Add(12381100,1,CardLocation.MonsterZone);
            f.Chain(f.Add(26077387,0,CardLocation.MonsterZone),0);
            f.Chain(magia,1);
            return Call(f.Bot,"SpellNegator",magia);
        });
        Check("Unrecognized boss effect description does not consume the negate allowance", "Only observed counter descriptions", "True", () =>
        {
            var f=Otk();
            var boss=f.Add(84815190,1,CardLocation.MonsterZone);
            f.Chain(f.Add(63166095,0,CardLocation.SpellZone),0);
            f.Chain(boss,0);
            return Call(f.Bot,"SpellNegator",boss);
        });
        Check("V15 nonlethal Hayate cannot preempt Main1 setup", "OTK first; nonlethal battle is fallback", "False", () =>
        {
            var f=new Fixture(2,0);
            f.Add(8491308,0,CardLocation.MonsterZone,5);
            return Call(f.Bot,"StartBattle");
        });
        Check("V15 Hayate chip remains available as fallback", "Control fallback", "True", () =>
        {
            var f=new Fixture(2,0);
            f.Add(8491308,0,CardLocation.MonsterZone,5);
            return Call(f.Bot,"FallbackBattle");
        });
        Check("V15 immediate direct lethal takes battle priority", "Plan A", "True", () =>
        {
            var f=new Fixture(2,0);
            f.Duel.Fields[1].LifePoints=1500;
            f.Add(8491308,0,CardLocation.MonsterZone,5);
            return Call(f.Bot,"StartBattle");
        });
        Check("V15 stronger blocker prevents a nonlethal ordinary attack", "Control fallback", "False", () =>
        {
            var f=new Fixture(2,0);
            f.Add(90673288,0,CardLocation.MonsterZone,5);
            f.Add(89631139,1,CardLocation.MonsterZone);
            return Call(f.Bot,"FallbackBattle");
        });
        Check("No battle on turn one", "Game rules", "False", () =>
        {
            var f = Otk();
            f.Duel.Turn = 1;
            return Call(f.Bot, "StartBattle");
        });
    }
    private static void LiveChecks()
    {
        Environment.SetEnvironmentVariable("SKYSTRIKER_LIVE_LUA", "1");
        Check("Self recovery is not removal", "Grave operation", "Recover", () =>
        {
            var f = new Fixture();
            var link = f.Chain(f.Add(56651978, 1, CardLocation.Grave), 2);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Banish cost does not remove our field", "Target in the activating grave", "Recover", () =>
        {
            var f = new Fixture();
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            var link = f.Chain(f.Add(17751597, 1, CardLocation.Grave), 0, f.Add(44362883, 1, CardLocation.Grave));
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Extra dump and deck search use different groups", "Select from a local group", "Gain", () =>
        {
            var f = new Fixture();
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(29948294, 1, CardLocation.SpellZone), 0));
        });
        Check("Multiple possible sources stay possible", "Deck or grave", "Gain, Recover", () =>
        {
            var f = new Fixture();
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(1984618, 1, CardLocation.SpellZone), 0));
        });
        Check("Draw grant is not a draw now", "Registered operation", "DeferredDraw", () =>
        {
            var f = new Fixture(2, 0);
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(42141493, 1, CardLocation.Hand), 0));
        });
        Check("Same operation changes response with board", "Only a monster is exposed", "False/True", () =>
        {
            var f = new Fixture(2, 0);
            var link = f.Chain(f.Add(44146295, 1, CardLocation.MonsterZone), 0);
            var empty = Call(f.Bot, "LiveResponse", link);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return empty + "/" + Call(f.Bot, "LiveResponse", link);
        });
        Check("New field activation and subsequent effect", "Public transition and target", "Gain/LockTarget", () =>
        {
            var f = new Fixture();
            var field = f.Add(35371948, 1, CardLocation.SpellZone, 5);
            f.Bot.OnMove(field, 1, (int)CardLocation.Hand, 1, (int)CardLocation.SpellZone);
            f.Bot.OnChaining(1, field);
            var link = new ChainInfo(field, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            f.Duel.CurrentChain.Add(field);
            var opening = Call(f.Bot, "ForecastImpact", link);
            f.Bot.OnChainEnd();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.CurrentChain.Clear();
            var target = f.Add(30271097, 0, CardLocation.SpellZone);
            target.Position = (int)CardPosition.FaceDownDefence;
            f.Bot.OnChaining(1, field);
            return opening + "/" + Call(f.Bot, "ForecastImpact", f.Chain(field, 1, target));
        });
        Check("No observed activation remains ambiguous", "Description zero in isolation", "Unknown", () =>
        {
            var f = new Fixture();
            var c = f.Add(35371948, 1, CardLocation.SpellZone, 5);
            var link = new ChainInfo(c, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Set from deck depends on available space", "Same link on two boards", "True/False", () =>
        {
            var f = new Fixture();
            var link = f.Chain(f.Add(30741503, 1, CardLocation.MonsterZone), 0,
                f.Add(57835716, 1, CardLocation.Removed));
            var available = Call(f.Bot, "LiveResponse", link);
            for (int i = 0; i < 5; i++) f.Add(25542642, 1, CardLocation.SpellZone, i);
            return available + "/" + Call(f.Bot, "LiveResponse", link);
        });
        Check("Continuous target belongs to the affected player", "Compare the two controllers", "Disable/Unknown", () =>
        {
            var f = new Fixture();
            var trap = f.Add(25542642, 1, CardLocation.SpellZone);
            var link = new ChainInfo(trap, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            link.Targets.Add(f.Add(90673288, 0, CardLocation.MonsterZone, 5));
            var ours = Call(f.Bot, "ForecastImpact", link);
            link.Targets.Clear();
            link.Targets.Add(f.Add(30741503, 1, CardLocation.MonsterZone, 6));
            return ours + "/" + Call(f.Bot, "ForecastImpact", link);
        });
        Check("Alternate printing uses base operation", "Script missing for alternate art", "LoadGrave", () =>
        {
            var f = new Fixture();
            var link = new ChainInfo(f.Add(81439174, 1, CardLocation.SpellZone), 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Routine set waits behind same-goal development", "Preserve battle costs and emergency defense", "True", () =>
        {
            var f = new Fixture(2, 0);
            var obj = typeof(SkyStriker2026Executor).GetNestedType("RouteObjective", Flags);
            var set = NewRouteChoice(98338152, ExecutorType.SpellSet);
            Put(set, "SelectedObjective", Enum.Parse(obj, "ContestedWin"));
            Put(f.Bot, "routeHoldOutcome", Call(f.Bot, "GoalProof", Enum.Parse(obj, "Survive")));
            if (!(bool)Call(f.Bot, "DeferSetup", set)) return false;
            Put(set, "BattleFuel", true);
            if ((bool)Call(f.Bot, "DeferSetup", set)) return false;
            f.Duel.Turn = 1;
            if (!(bool)Call(f.Bot, "DeferSetup", set)) return false;
            f.Duel.Turn = 2;
            Put(set, "BattleFuel", false);
            Put(set, "SelectedObjective", Enum.Parse(obj, "Win"));
            if ((bool)Call(f.Bot, "DeferSetup", set)) return false;
            Put(set, "SelectedObjective", Enum.Parse(obj, "PreparedControl"));
            Put(f.Bot, "routeHoldOutcome", Call(f.Bot, "GoalProof", Enum.Parse(obj, "None")));
            return !(bool)Call(f.Bot, "DeferSetup", set);
        });
        // These are synthetic offers, not a claim that every opening hand
        // meets the activation requirements of every card in the list.
        foreach (int id in new[] { 20508881, 24299458, 25311006, 30271097, 32807846,
            34433770, 35261759, 52340444, 63166095, 65681983, 70368879, 98338152, 98829635, 55144522 })
        {
            Check("Linkage reuses spell " + id, "Own normal or quick-play activation", "True", () =>
            {
                var f = new Fixture(2, 0);
                f.Add(63288573, 0, CardLocation.Extra);
                var spell = f.Add(id, 0, CardLocation.SpellZone);
                var linkage = f.Add(9726840, 0, CardLocation.Hand);
                f.Chain(spell, 0);
                return f.Offer(linkage) == 0 && Field(f.Bot, "linkageFuel") == spell;
            });
        }
        Check("Linkage follows the exact pending copy", "Own CL1, enemy CL2, Linkage CL3", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(63288573, 0, CardLocation.Extra);
            var spell = f.Add(70368879, 0, CardLocation.SpellZone);
            var other = f.Add(70368879, 0, CardLocation.SpellZone, 1);
            var linkage = f.Add(9726840, 0, CardLocation.SpellZone, 2);
            f.Chain(spell, 0);
            f.Chain(f.Add(27548199, 1, CardLocation.MonsterZone), 0);
            f.Chain(linkage, 0);
            f.Duel.SolvingChainIndex = 3;
            var cards = new List<ClientCard> { other, spell };
            var choice = (IList<ClientCard>)Call(f.Bot, "SelectCardCore", cards, 1, 1, HintMsg.ToGrave, false);
            cards.Remove(spell);
            return choice.Single() == spell && Call(f.Bot, "PendingLinkageSpell", cards) == null;
        });
        Check("Linkage rejects unsafe sources", "Field, continuous, equip, trap, opponent, negated, resolved", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Chain(f.Add(35371948, 0, CardLocation.SpellZone, 5), 0);
            f.Chain(f.Add(81674782, 0, CardLocation.SpellZone), 0);
            f.Chain(f.Add(56747793, 0, CardLocation.SpellZone, 1), 0);
            f.Chain(f.Add(10045474, 0, CardLocation.SpellZone, 2), 0);
            f.Chain(f.Add(70368879, 1, CardLocation.SpellZone), 0);
            f.Chain(f.Add(70368879, 0, CardLocation.SpellZone, 3), 0);
            f.Duel.NegatedChainIndexList.Add(6);
            f.Chain(f.Add(63166095, 0, CardLocation.SpellZone, 4), 0);
            f.Duel.SolvingChainIndex = 7;
            return Call(f.Bot, "PendingLinkageSpell", new object[] { null }) == null;
        });
        Check("Linkage cannot free an occupied EMZ with a spell", "Existing Ace requires a different line", "0", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(63288573, 0, CardLocation.Extra);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return Call(f.Bot, "PendingSpellLinkageTarget");
        });
        Check("Movement belongs to its resolving link", "No cost or cross-link leakage", "True", () =>
        {
            var f = new Fixture();
            var first = f.Chain(f.Add(56651978, 1, CardLocation.Grave), 2);
            var last = f.Chain(f.Add(17751597, 1, CardLocation.Grave), 0);
            var seen = (System.Collections.IDictionary)Field(f.Bot, "observations");
            Call(f.Bot, "ObserveMovement", 1, CardLocation.Deck, 1, CardLocation.Hand);
            if (seen.Count != 0) return false;
            f.Duel.SolvingChainIndex = 2;
            Call(f.Bot, "ObserveMovement", 1, CardLocation.Grave, 1, CardLocation.Hand);
            if (seen.Contains(first) || Convert.ToString(seen[last]) != "Recover") return false;
            f.Bot.OnChainSolved(2);
            return seen.Count == 0;
        });
    }

    public static int Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        if (args.Length > 2 && args[2] == "--live-lua") LiveChecks();
        else if(args.Length>2&&args[2]=="--v39-only")RunV39();else {RunV39();Run();}
        File.WriteAllText(args[1], new JavaScriptSerializer().Serialize(new {
            kind = "observed-state-dispatcher; not engine legality", checks = Results,
            passed = Failures == 0, failures = Failures }));
        return Failures == 0 ? 0 : 1;
    }
}
