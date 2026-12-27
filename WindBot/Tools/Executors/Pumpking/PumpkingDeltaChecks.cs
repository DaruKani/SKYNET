using System;
using CardId = WindBot.Game.AI.Decks.PumpkingExecutor.CardId;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class PumpkingDeltaChecks
{
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot, enemy;
    private static int ok;
    private const int Ghost = CardId.PumpkingTheKingOfGraveGhosts;
    private const int Snake = CardId.StareOfTheSnakeHair;
    private const int Bloom = CardId.GlowUpBloom;
    private const int Army = CardId.ArmyOfTheHaunted;
    private const int Delta = CardId.DeltaOfInvitation;
    private const int Eldlich = CardId.EldlichTheGoldenLord;
    private const int Reverie = CardId.OfficiatingReverie;
    private const int Colossus = 15291624; // Thunder Dragon Colossus
    private const int RaiOh = 71564252; // Thunder King Rai-Oh
    private const CardLocation H=CardLocation.Hand, D=CardLocation.Deck, G=CardLocation.Grave, M=CardLocation.MonsterZone,
        S=CardLocation.SpellZone, X=CardLocation.Extra;

    private static void Check(bool cond, string title)
    {
        if (!cond)
            throw new Exception(title);
        Console.WriteLine("PASS " + title);
        ok++;
    }

    private static ClientCard C(int id, CardLocation loc, int p=0, bool disabled=false)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller=p };
        if (card.Data == null || loc != M) return card;
        var data=card.Data;
        using (var stream=new MemoryStream())
        {
            var w=new BinaryWriter(stream);
            w.Write((int)(Query.Type|Query.Level|Query.Attribute|Query.Race|Query.Attack|Query.Status));
            w.Write(data.Type); w.Write(data.Level); w.Write(data.Attribute);
            w.Write(data.Race); w.Write(data.Attack); w.Write(disabled ? 1 : 0);
            stream.Position=0; card.Update(new BinaryReader(stream),duel);
        }
        return card;
    }

    private static void Start(params int[] monsters)
    {
        duel=new Duel {Turn=1,Player=0,Phase=DuelPhase.Main1,IsNewRule=true,IsNewRule2020=true};
        bot=duel.Fields[0];enemy=duel.Fields[1];
        bot.Init(40,0,0); enemy.Init(40,0,1);
        bot.LifePoints=enemy.LifePoints=8000;
        var ids=File.ReadAllLines("Decks/AI_Pumpking.ydk");
        bot.SetInitialDeck(ids.SkipWhile(s=>s!="#main").Skip(1).TakeWhile(s=>s!="#extra").Select(s=>NamedCard.Get(int.Parse(s))));
        foreach(var s in ids.SkipWhile(s=>s!="#extra").Skip(1).TakeWhile(s=>s!="!side"))
            bot.ExtraDeck.Add(C(int.Parse(s), X));
        for (int i=0;i<monsters.Length;i++)
        {
            bot.MonsterZone[i]=C(monsters[i],M);
            bot.MonsterZone[i].Sequence=i;
        }
        ai=new GameAI(new GameClient(new WindBotInfo { Chat=false }),duel);
        ai.Executor = new PumpkingExecutor(ai, duel);
        ai.OnNewTurn(); ai.OnNewPhase();
    }

    private static bool Accept(int id,CardLocation loc,int offset=0,bool disabled=false)
    {
        var card=C(id,loc,0,disabled);
        return ai.OnSelectChain(new[]{card},new[]{id*16+offset},new[]{false})==0;
    }

    private static void Chain(int id, CardLocation loc=S,int offset=0,int player=0)
    {
        var c=C(id,loc,player);
        ai.OnChaining(c,player);
        duel.CurrentChain.Add(c);
        duel.CurrentChainInfo.Add(new ChainInfo(c,player,id*16+offset));
        duel.LastChainPlayer=player;
        duel.SolvingChainIndex=duel.CurrentChain.Count;
    }

    private static void End(bool negated=false)
    {
        if(negated) duel.NegatedChainIndexList.Add(duel.SolvingChainIndex);
        ai.OnChainSolved(duel.SolvingChainIndex);
        ai.OnChainEnd();duel.CurrentChain.Clear();duel.CurrentChainInfo.Clear();duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex=0;duel.LastChainPlayer=-1;
    }

    private static IList<ClientCard> Select(int hint,int min,int max,params ClientCard[] cards)
    {
        var pick=ai.OnSelectCard(cards,min,max,hint,false);
        if(pick.Count<min || pick.Count>max || pick.Distinct().Count()!=pick.Count || pick.Any(c=>!cards.Contains(c)))
            throw new Exception("Invalid response for "+hint);
        return pick;
    }

    private static void Pick(int expected,int hint,CardLocation loc,params int[] ids)
    {
        int got=Select(hint,1,1,ids.Select(id=>C(id,loc)).ToArray())[0].Id;
        Check(got==expected,"hint "+hint+" expects "+expected+" got "+got);
    }


    private static void Prepare(bool disabled=false)
    {
        Start(Reverie);
        duel.Turn=2;
        bot.MonsterZone[0].Position=(int)CardPosition.FaceDownDefence;
        enemy.MonsterZone[0]=C(Colossus,M,1,disabled);
        bot.Hand.Add(C(Snake,H));
        bot.Hand.Add(C(Bloom,H));
        bot.Hand.Add(C(Delta,H));
        ai.OnNewTurn(); ai.OnNewPhase();
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        DecksManager.Init();
        Prepare(true);
        Check(!Accept(Delta,H),"hold Delta against a disabled Colossus");
        Prepare();
        enemy.MonsterZone[0].Position=(int)CardPosition.FaceDownDefence;
        Check(!Accept(Delta,H),"ignore hidden monster");
        Prepare();
        duel.Phase=DuelPhase.Main2;
        Check(!Accept(Delta,H),"do not plan a battle in Main Phase 2");
        Prepare();
        enemy.MonsterZone[1]=C(Ghost,M,1);
        Check(!Accept(Delta,H),"preserve the live token option");
        Prepare();
        Check(Accept(Delta,H),"use Delta with face-down Reverie under an active search lock");
        bot.Hand.Remove(bot.Hand.First(x=>x.IsCode(Delta)));
        bot.SpellZone[5]=C(Delta,S);
        Chain(Delta,S);
        Pick(Eldlich,HintMsg.ToGrave,D,CardId.DoomkingBalerdroch,Eldlich,Army);
        bot.Graveyard.Add(C(Eldlich,G));
        End();
        Check(Accept(Eldlich,G,1),"use stranded Delta to pay for Eldlich");
        Check(Select(HintMsg.ToGrave,1,1,bot.SpellZone[5])[0]==bot.SpellZone[5],"select the offered Delta");
        Prepare();
        enemy.MonsterZone[0]=C(RaiOh,M,1);
        Check(Accept(Delta,H),"also break Thunder King Rai-Oh");
        Console.WriteLine(ok+" assertions passed");
    }
}
