using System;
using CardId = WindBot.Game.AI.Decks.PumpkingExecutor.CardId;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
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

    private static void VarudrasDetach()
    {
        Start();
        var boss = Put(CardId.Varudras, M);
        var lord = C(Eldlich, CardLocation.Overlay);
        var mad = C(CardId.EldlichTheMadGoldenLord, CardLocation.Overlay);
        AddLink(boss, 1);
        Check(Select(HintMsg.RemoveXyz, 1, 1, mad, lord).Single() == lord,
            "Varudras detaches the main-deck Eldlich first for the negate");
        Check(Select(HintMsg.DeattachFrom, 1, 1, lord, mad).Single() == lord,
            "Varudras keeps the same priority in reversed overlay order");
        duel.SolvingChainIndex = 1;
        Check(Select(0, 1, 1, mad, lord).Single() == lord,
            "Varudras also prefers Eldlich for its optional destruction payment");
        Check(Select(HintMsg.RemoveXyz, 1, 1, mad).Single() == mad,
            "Varudras can still detach Mad Golden Lord when it is the only offer");
        Start();
        AddLink(Put(Legion, M), 0);
        Check(Select(HintMsg.RemoveXyz, 1, 1, lord, mad).Single() == mad,
            "other Xyz monsters retain their detach priorities");
    }

    private static void StareTargets()
    {
        const int sageId = 22938501, originId = 79621896;
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        var sage = Put(sageId, M, 2, 1); // Regenesis Sage
        AddLink(sage, 1);
        Solve(1);
        var origin = Put(originId, M, 0, 1); // Archfiend's Origin
        var stare = Put(Snake, M);
        var plan = typeof(PumpkingExecutor).GetField("pendingSnakehairDisableTarget", Hidden);
        plan.SetValue(ai.Executor, sage);
        AddLink(origin, 1);
        AddLink(stare, 1);
        Check(Select(HintMsg.Disable, 1, 1, sage, origin).Single() == origin,
            "Stare interrupts Origin at chain link one instead of the previously planned Sage");
        var fresh = Put(RaiOh, M, 1, 1);
        Check(Select(HintMsg.Disable, 1, 1, fresh, origin).Single() == origin,
            "Stare can stop an unresolved effect before covering an unused monster");
        Solve(2);
        Solve(1);

        Start();
        sage = Put(sageId, M, 2, 1);
        var other = Put(sageId, M, 0, 1);
        stare = Put(Snake, M);
        AddLink(sage, 1);
        Solve(1);
        plan.SetValue(ai.Executor, sage);
        AddLink(stare, 1);
        Check(Select(HintMsg.Disable, 1, 1, sage, other).Single() == other,
            "Stare prefers the unused copy even when an earlier plan names the spent copy");
        Check(Select(HintMsg.Disable, 1, 1, sage).Single() == sage,
            "Stare can still stop a spent monster when it is the only offer");
        Solve(1);
        duel.Turn++;
        ai.OnNewTurn();
        plan.SetValue(ai.Executor, sage);
        AddLink(stare, 1);
        Check(Select(HintMsg.Disable, 1, 1, other, sage).Single() == sage,
            "Stare forgets field activations next turn and honors an equally live planned target");

        Start();
        origin = Put(originId, H, 0, 1);
        AddLink(origin);
        Move(origin, M);
        Solve(1);
        sage = Put(sageId, M, 2, 1);
        AddLink(sage, 1);
        Solve(1);
        AddLink(Put(Snake, M), 1);
        Check(Select(HintMsg.Disable, 1, 1, sage, origin).Single() == origin,
            "Origin's hand effect does not spend its on-field effect");
        Move(sage, G);
        Move(sage, M, 2);
        plan.SetValue(ai.Executor, sage);
        Check(Select(HintMsg.Disable, 1, 1, origin, sage).Single() == sage,
            "a monster that left the field no longer carries its previous activation history");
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

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int Call = CardId.CallOfTheHaunted, Forgotten = CardId.CallOfTheForgotten;
    private const int Fortification = CardId.EctoplasmicFortification, Changshi = CardId.ChangshiTheSpiridao;
    private const int Uni = CardId.UniZombie, Hubrow = CardId.Hublot, Ash = CardId.AshBlossom;
    private const int Burial = CardId.FoolishBurial, Samuel = CardId.OfficiatorOfDoomSamuel;
    private const int Legion = CardId.TheUndyingLegion, Great = CardId.PumpkingTheGreatGhostKing;

    private static ClientCard Put(int id, CardLocation location, int slot = 0, int player = 0)
    {
        var card = C(id, location, player);
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
            typeof(ClientCard).GetProperty(field).SetValue(card, typeof(NamedCard).GetProperty(field).GetValue(card.Data));
        if (player == 0 && bot.GetCardCountInDeck(id) > 0)
        {
            typeof(ClientField).GetMethod("TrackRemoveFromDeck", Hidden).Invoke(bot, new object[] { id });
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        duel.AddCard(location, card, player, slot, card.Position, id);
        return card;
    }

    private static void Move(ClientCard card, CardLocation destination, int zone = 0)
    {
        var from = card.Location;
        int player = card.Controller;
        duel.RemoveCard(from, card, player, card.Sequence);
        duel.AddCard(destination, card, player, zone, card.Position, card.Id);
        ai.OnMove(card, player, (int)from, player, (int)destination);
    }

    private static MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Offer(MainPhase menu, ClientCard card, int index, int desc = 0)
    {
        menu.ActivableCards.Add(card);
        menu.ActivableIndexes.Add(index);
        menu.ActivableDescs.Add(desc);
    }

    private static void AddLink(ClientCard card, int offset = 0, int? description = null)
    {
        duel.SolvingChainIndex = 0;
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, description ?? card.Id * 16 + offset));
        duel.LastChainPlayer = card.Controller;
    }

    private static void Solve(int index, bool negated = false)
    {
        duel.SolvingChainIndex = index;
        if (negated)
            duel.NegatedChainIndexList.Add(index);
        ai.OnChainSolved(index);
        if (index != 1)
            return;
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
    }

    private static bool CanSpecial(int id, CardLocation from)
    {
        var capture = typeof(PumpkingExecutor).GetMethod("Capture", Hidden);
        var position = capture.Invoke(ai.Executor, new object[] { Menu() });
        return (bool)position.GetType().GetMethod("CanSpecial").Invoke(position, new object[] { id, from, false });
    }

    private static bool CostObserved()
    {
        var pending = typeof(PumpkingExecutor).GetField("_pending", Hidden).GetValue(ai.Executor);
        if (pending == null)
            throw new InvalidOperationException("Expected an accepted activation");
        return (bool)pending.GetType().GetField("CostObserved").GetValue(pending);
    }

    private static void PaidStare(bool withPumpking)
    {
        Start();
        var primary = Put(withPumpking ? Ghost : Uni, H);
        var stare = Put(Snake, H);
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        var menu = Menu();
        if (withPumpking)
            Offer(menu, primary, 2, Ghost * 16);
        else
        {
            primary.ActionIndex[0] = 4;
            menu.SummonableCards.Add(primary);
        }
        stare.ActionIndex[0] = 5;
        menu.SummonableCards.Add(stare);
        Offer(menu, stare, 7, Snake * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
            "Stare searches before committing " + primary.Name);
        AddLink(stare);
        Move(stare, G);
        Check(CostObserved(), "Stare pays its cost before the opposing response");
        AddLink(Put(Ash, G, 0, 1));
        Solve(2);
        Solve(1, true);
        menu = Menu();
        if (withPumpking)
            Offer(menu, primary, 6, Ghost * 16);
        else
            menu.SummonableCards.Add(primary);
        action = ai.OnSelectIdleCmd(menu);
        Check(stare.Location == G && bot.Hand.Count == 4 && bot.Hand.All(c => !c.IsCode(Forgotten, Fortification)),
            "Ash leaves Stare paid without an imaginary search");
        if (withPumpking)
        {
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
                "replan to Pumpking from the fresh menu after Stare is negated");
            AddLink(primary);
            duel.SolvingChainIndex = 1;
            Pick(Call, HintMsg.Set, D, Call, Call);
            var set = Put(Call, S);
            set.Position = (int)CardPosition.FaceDown;
            Check(Select(0, 1, 1, bot.Hand.Reverse().ToArray()).Single() == primary,
                "the resolving Pumpking discards itself after setting Call");
            Move(primary, G);
            Check(!CostObserved(), "Pumpking discards on resolution after setting Call");
            Solve(1);
            menu = Menu();
            Offer(menu, set, 8);
            action = ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 8,
                "use the same-turn privilege on the offered Call");
            Check(Select(HintMsg.SpSummon, 1, 1, stare, primary).Single() == primary,
                "target the discarded Pumpking instead of the paid Stare");
        }
        else
        {
            Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 4,
                "without Pumpking use the live Uni-Zombie Normal Summon");
            Move(primary, M);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            menu = Menu();
            Offer(menu, primary, 2, Uni * 16);
            Offer(menu, primary, 8, Uni * 16 + 1);
            action = ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 8,
                "choose Uni-Zombie's deck effect by description rather than menu order");
            AddLink(primary, 1);
            Check(Select(HintMsg.Faceup, 1, 1, primary).Single() == primary, "Uni targets the offered monster");
            duel.SolvingChainIndex = 1;
            Pick(Bloom, HintMsg.ToGrave, D, CardId.Mezuki, Changshi, Bloom);
            Solve(1);
        }
    }

    private static void BurialStarter()
    {
        Start();
        var spell = Put(Burial, H);
        Put(Ash, H);
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        var menu = Menu();
        Offer(menu, spell, 7);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7, "Burial starts an otherwise empty field");
        Move(spell, S);
        AddLink(spell);
        duel.SolvingChainIndex = 1;
        Pick(Bloom, HintMsg.ToGrave, D, Eldlich, Changshi, Ghost, Bloom);
        var bloom = Put(Bloom, G);
        Solve(1);
        Move(spell, G);
        Check(ai.OnSelectEffectYn(bloom, Bloom * 16), "accept Bloom after Burial sends it");
        AddLink(bloom);
        Move(bloom, CardLocation.Removed);
        duel.SolvingChainIndex = 1;
        Pick(Ghost, HintMsg.AddToHand, D, Eldlich, Ghost, Changshi, Army);
        Solve(1);
    }

    private static void Restrictions(bool negated)
    {
        Start();
        var pumpkin = Put(Ghost, M);
        AddLink(pumpkin, 1);
        if (!negated)
            Put(Changshi, M, 1);
        Solve(1, negated);
        Check(CanSpecial(CardId.Linkuriboh, X) && CanSpecial(CardId.MaxxC, G) == negated
            && CanSpecial(Army, G), "Pumpking only restricts hand and graveyard summons after resolution");
        Start();
        var bloom = Put(Bloom, G);
        AddLink(bloom);
        Move(bloom, CardLocation.Removed);
        Solve(1, negated);
        Check(CanSpecial(CardId.Linkuriboh, X) == negated && CanSpecial(CardId.FlyingMary, X),
            "Bloom blocks non-Zombie Links only on successful resolution");
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(CanSpecial(CardId.Linkuriboh, X), "Bloom's restriction expires on the next turn");
        Start();
        var forgotten = Put(Forgotten, S, 5);
        AddLink(forgotten);
        if (!negated)
        {
            duel.SolvingChainIndex = 1;
            Put(Call, S).Position = (int)CardPosition.FaceDown;
        }
        Solve(1, negated);
        Check(CanSpecial(CardId.Varudras, X) == negated && CanSpecial(CardId.MaxxC, G) && CanSpecial(Legion, X),
            "Forgotten allows graveyard summons of any type but only Zombie Extra Deck monsters after it sets Call");
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(CanSpecial(CardId.Varudras, X) == negated, "the observed Forgotten restriction spans the opposing turn");
        duel.Turn++;
        duel.Player = 0;
        ai.OnNewTurn();
        Check(CanSpecial(CardId.Varudras, X), "the Forgotten restriction ends before the next own turn");
    }

    private static bool CanSetCall()
    {
        return CanPlanActivation(Ghost);
    }

    private static bool CanPlanActivation(int source)
    {
        var type = typeof(PumpkingExecutor);
        var state = type.GetMethod("Capture", Hidden).Invoke(ai.Executor, new object[] { Menu() });
        var expand = type.GetMethod("Expand", BindingFlags.Static | BindingFlags.NonPublic);
        var moves = (System.Collections.IEnumerable)expand.Invoke(null, new[] { state });
        return moves.Cast<object>().Any(m => (int)m.GetType().GetField("Source").GetValue(m) == source
            && (ExecutorType)m.GetType().GetField("Kind").GetValue(m) == ExecutorType.Activate);
    }

    private static void Resources()
    {
        Start();
        Put(Ghost, H);
        Check(CanSetCall(), "Pumpking may set an available Call");
        Put(Call, H);
        Put(Call, H);
        var last = Put(Call, H);
        Check(!CanSetCall(), "no fourth Call when all three copies are drawn");
        Move(last, G);
        Check(CanSetCall(), "a Call in the graveyard reopens the set effect");
        for (int i = 0; i < 5; i++)
            Put(i < 3 ? Fortification : CardId.InfiniteImpermanence, S, i).Position = (int)CardPosition.FaceDown;
        Check(!CanSetCall(), "no free Spell or Trap Zone for another Call");
        Start();
        Put(Ghost, G);
        Put(47355498, S, 5, 1);
        Check(!CanSpecial(Ghost, G) && CanSpecial(Changshi, D), "Necrovalley blocks revival but not a deck summon");
        Start();
        for (int i = 0; i < 5; i++)
            Put(i < 3 ? Snake : Hubrow, M, i);
        Check(!CanSpecial(Ghost, G) && !CanSpecial(Changshi, D), "five occupied main zones block both parts of the line");
        Start();
        Put(42009836, M, 0, 1);
        Check(!CanSpecial(Ghost, G) && !CanSpecial(Legion, X), "Fossil Dyna blocks revival and Xyz Summons");
    }

    private static void RankSix(bool allowSamuel, bool fuwalos, bool lordInGrave = false)
    {
        Start();
        if (fuwalos)
        {
            AddLink(Put(42141493, G, 0, 1));
            Solve(1);
        }
        if (!allowSamuel)
        {
            foreach (var card in bot.ExtraDeck.Where(x => x.Id == Samuel).ToArray())
                bot.ExtraDeck.Remove(card);
        }
        Put(Ash, H);
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        if (lordInGrave)
            Put(Eldlich, G);
        var pumpkin = Put(Ghost, H);
        var first = Menu();
        Offer(first, pumpkin, 4, Ghost * 16);
        var starter = ai.OnSelectIdleCmd(first);
        Check(starter.Action == MainPhaseAction.MainAction.Activate && starter.Index == 4,
            "dispatch the Pumpking hand effect before the Changshi route");
        AddLink(pumpkin);
        duel.SolvingChainIndex = 1;
        Pick(Call, HintMsg.Set, D, Call, Call);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        Check(Select(0, 1, 1, bot.Hand.Reverse().ToArray()).Single() == pumpkin,
            "set Call and spend Pumpking from hand before choosing the Changshi route");
        Move(pumpkin, G);
        Solve(1);
        var activation = Menu();
        Offer(activation, call, 8);
        var revive = ai.OnSelectIdleCmd(activation);
        Check(revive.Action == MainPhaseAction.MainAction.Activate && revive.Index == 8,
            "the Call set by Pumpking may revive it this turn");
        Check(Select(HintMsg.SpSummon, 1, 1, bot.Graveyard.Reverse().ToArray()).Single() == pumpkin,
            "revive Pumpking from the observed graveyard");
        call.Position = (int)CardPosition.FaceUp;
        AddLink(call);
        Move(pumpkin, M);
        Solve(1);
        Check(ai.OnSelectEffectYn(pumpkin, Ghost * 16 + 1), "use the offered Pumpking recruit");
        AddLink(pumpkin, 1);
        var changshi = Put(Changshi, M, 1);
        Solve(1);
        var menu = Menu();
        foreach (var extra in bot.ExtraDeck.Where(x => x.IsCode(Great, Samuel)))
        {
            extra.ActionIndex[1] = extra.Id == Great ? 2 : 4;
            menu.SpecialSummonableCards.Add(extra);
        }
        Offer(menu, changshi, 5, Changshi * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "mill before using Changshi as an Xyz material");
        AddLink(changshi);
        duel.SolvingChainIndex = 1;
        var offers = new[] { CardId.DoomkingBalerdroch, Eldlich, CardId.Mezuki, Ash, Bloom, Army }
            .Where(id => bot.GetCardCountInDeck(id) > 0).Select(id => C(id, D)).ToArray();
        int target = Select(HintMsg.ToGrave, 1, 1, offers).Single().Id;
        if (fuwalos)
            Check(target == CardId.DoomkingBalerdroch || target == Bloom,
                "under Fuwalos support the shorter Great Ghost King line");
        else if (allowSamuel)
            Check(target == Army, "a live Samuel and Changshi reserve Army for the second Xyz");
        else if (lordInGrave)
            Check(target == CardId.Mezuki, "with Eldlich already in the graveyard provide access through Mezuki");
        else
            Check(target == Bloom, "without Samuel send Bloom for the Stare and Vortex branch");
        Put(target, G);
        Solve(1);
        if (target == Bloom)
        {
            var bloom = bot.Graveyard.Single(c => c.Id == Bloom);
            Check(ai.OnSelectEffectYn(bloom, Bloom * 16), "accept the offered Bloom from Changshi");
            AddLink(bloom);
            Move(bloom, CardLocation.Removed);
            duel.SolvingChainIndex = 1;
            Pick(Snake, HintMsg.AddToHand, D, Eldlich, Ghost, Snake, Army);
            Put(Snake, H);
            Solve(1);
        }
        if (target != Army)
            return;
        menu.ActivableCards.Clear();
        menu.ActivableDescs.Clear();
        menu.ActivableIndexes.Clear();
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 4,
            "use Samuel before Great to preserve both Rank 6 summons");
    }

    private static void SamuelAfterAsh(int original, bool denied = false)
    {
        Start();
        duel.Turn = 4;
        ai.OnNewTurn();
        var target = Put(original, G);
        if (original == Great)
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Great));
        Put(Army, H);
        var pumpkin = Put(Ghost, H);
        AddLink(pumpkin);
        var call = Put(Call, S);
        Move(pumpkin, G);
        Solve(1);
        AddLink(call);
        Move(pumpkin, M);
        Solve(1);
        AddLink(pumpkin, 1);
        var changshi = Put(Changshi, M, 1);
        Solve(1);
        AddLink(changshi);
        AddLink(Put(Ash, G, 0, 1));
        Solve(2);
        Solve(1, true);
        Move(pumpkin, CardLocation.Overlay);
        Move(changshi, CardLocation.Overlay);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        var samuel = Put(Samuel, M, 5);
        samuel.RawOverlays.AddRange(new[] { Ghost, Changshi });
        if (original == CardId.MaxxC || original == Great)
        {
            Check(!CanPlanActivation(Samuel), "Samuel needs a revivable Zombie before detaching, even with " + target.Name);
            return;
        }
        var menu = Menu();
        Offer(menu, samuel, 8, Samuel * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 8,
            "Samuel can start with only " + target.Name + " in the graveyard");
        AddLink(samuel);
        Check(Select(HintMsg.RemoveXyz, 1, 1, changshi, pumpkin).Single() == pumpkin,
            "detach Pumpking to form the second Level 6 pair with Army");
        samuel.RawOverlays.Remove(Ghost);
        Move(pumpkin, G);
        Check(Select(HintMsg.SpSummon, 1, 1, target, pumpkin).Single() == pumpkin,
            "target the newly detached Pumpking over the original Zombie");
        if (denied)
        {
            AddLink(Put(CardId.GhostBelle, G, 0, 1));
            Solve(2);
            Solve(1, true);
            Check(pumpkin.Location == G && samuel.OverlayCount == 1 && !CanPlanActivation(Samuel),
                "Ghost Belle stops Samuel with the detach and use spent");
        }
        else
        {
            duel.SolvingChainIndex = 1;
            Move(pumpkin, M);
            Solve(1);
        }
    }

    private static void ArmyEffects(int description, bool negated = false, bool opponent = false, bool full = false)
    {
        Start();
        duel.Turn = opponent ? 3 : 4;
        duel.Player = opponent ? 1 : 0;
        ai.OnNewTurn();
        Put(Ghost, M);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        Put(Samuel, M, 5);
        Put(Call, S);
        var target = Put(Call, G);
        if (full)
            for (int i = 1; i < 5; i++)
                Put(i < 3 ? Fortification : CardId.InfiniteImpermanence, S, i).Position = (int)CardPosition.FaceDown;
        var army = Put(Army, M, 1);
        Move(army, G);
        bool accept = description == 0
            ? ai.OnSelectChain(new[] { army }, new[] { 0 }, new[] { false }, 0) == 0
            : ai.OnSelectEffectYn(army, description);
        if (full)
        {
            Check(!accept && !ai.HaveSelectedCards(), "hold Army's Set trigger with no free back row");
            return;
        }
        Check(accept, "use Army's graveyard Set while another Call is face-up");
        AddLink(army, description: description < 0 ? 221 : description);
        Check(Select(HintMsg.Set, 1, 1, target).Single() == target && !ai.HaveSelectedCards(),
            "target the offered graveyard Call once on " + (opponent ? "the opposing turn" : "our turn"));
        if (negated)
        {
            AddLink(Put(84815190, M, 0, 1), 1); // Baronne de Fleur
            Solve(2);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            target.Position = (int)CardPosition.FaceDown;
            Move(target, S, 1);
        }
        Solve(1, negated);
        if (opponent)
            return;
        var menu = Menu();
        Offer(menu, army, 6, Army * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "Army can still summon itself after its " + (negated ? "negated" : "resolved") + " Set");
    }

    private const int Typhoon = 5318639, Cyclone = 8267140;

    private static void GreatSearch(bool uniRoute, int removal, bool drawnForgotten = false, CardLocation spareCalls = D)
    {
        Start();
        duel.Turn = 2;
        ai.OnNewTurn();
        if (uniRoute)
        {
            var uni = Put(Uni, M, 1);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            AddLink(uni, 1);
            var bloom = Put(Bloom, G);
            typeof(ClientCard).GetProperty("Level").SetValue(uni, 4);
            Solve(1);
            AddLink(bloom);
            Move(bloom, CardLocation.Removed);
            Solve(1);
        }
        else
        {
            var stare = Put(Snake, H);
            AddLink(stare);
            Move(stare, G);
            Solve(1);
            var fort = Put(Fortification, S);
            AddLink(fort);
            Solve(1);
            Move(fort, G);
        }
        var pumpkin = Put(Ghost, H);
        var menu = Menu();
        Offer(menu, pumpkin, 4, Ghost * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "commit Pumpking before Great's search");
        AddLink(pumpkin);
        var call = Put(Call, S);
        Move(pumpkin, G);
        Solve(1);
        AddLink(call);
        Move(pumpkin, M);
        Solve(1);
        Check(ai.OnSelectEffectYn(pumpkin, Ghost * 16 + 1), "accept Pumpking's summon trigger");
        AddLink(pumpkin, 1);
        Solve(1);

        // Resume at the second Rank 6 summon. Call lost its target when
        // Pumpking became material, so removing Call leaves both Xyz intact.
        Move(pumpkin, CardLocation.Overlay);
        var samuel = bot.ExtraDeck.First(c => c.Id == Samuel);
        Move(samuel, M, 5);
        samuel.RawOverlays.Add(Put(Changshi, CardLocation.Overlay).Id);
        var great = bot.ExtraDeck.First(c => c.Id == Great);
        Move(great, M);
        great.RawOverlays.AddRange(new[] { Ghost, Put(Army, CardLocation.Overlay).Id });
        if (drawnForgotten)
            Put(Forgotten, H);
        if (spareCalls != D)
        {
            Put(Call, spareCalls);
            Put(Call, spareCalls);
        }
        Check(ai.OnSelectEffectYn(great, Great * 16 + 1), "accept the Great Ghost King search");
        AddLink(great, 1);
        if (removal != 0)
        {
            var reply = Put(removal, S, 0, 1);
            AddLink(reply);
            if (removal == Cyclone)
                enemy.LifePoints -= 1000;
            duel.SolvingChainIndex = 2;
            Move(call, removal == Typhoon ? G : CardLocation.Removed);
            Solve(2);
        }
        duel.SolvingChainIndex = 1;
        int expected = drawnForgotten ? CardId.VortexOfTime : uniRoute ? Snake : Forgotten;
        var choices = new[] { Fortification, Ghost, CardId.VortexOfTime, Snake, Forgotten, Call }
            .Where(id => bot.HasInDeck(id)).Select(id => C(id, D)).ToArray();
        var target = Select(HintMsg.AddToHand, 1, 1, uniRoute ? choices.Reverse().ToArray() : choices).Single();
        if (spareCalls == CardLocation.Removed)
        {
            Check(target.Id != Forgotten, "do not search Forgotten with all three Calls banished");
            Solve(1);
            return;
        }
        Check(target.Id == expected,
            "Great search on " + (uniRoute ? "Uni" : "Stare") + " route after " + removal + " expects " + expected);
        var result = Put(expected, H);
        Solve(1);
        if (spareCalls == H)
        {
            var held = bot.Hand.Where(c => c.Id == Call).ToArray();
            menu = Menu();
            Offer(menu, result, 4, Forgotten * 16);
            foreach (var card in held)
                menu.SpellSetableCards.Add(card);
            Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
                "activate Forgotten for the Calls that can be set from hand");
            Move(result, S, 5);
            AddLink(result);
            Check(held.Length == 2 && !bot.HasInDeck(Call) && !bot.HasInGraveyard(Call),
                "Forgotten skips the optional Set prompt with no Call in deck or graveyard");
            Solve(1);
            SetHeldCalls(held);
        }
        if (expected != Snake)
            return;
        menu = Menu();
        Offer(menu, result, 6, Snake * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "use the live Stare from Great for Forgotten");
        AddLink(result);
        Move(result, G);
        duel.SolvingChainIndex = 1;
        Pick(Forgotten, HintMsg.AddToHand, D, Fortification, Forgotten, Call);
        Solve(1);
    }

    private static void SetHeldCalls(ClientCard[] held)
    {
        for (int i = 0; i < held.Length; i++)
        {
            var menu = Menu();
            held[i].ActionIndex[4] = i + 2;
            menu.SpellSetableCards.Add(held[i]);
            var action = ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.SetSpell && action.Index == i + 2,
                "set the offered Call from hand alongside Forgotten");
            held[i].Position = (int)CardPosition.FaceDown;
            Move(held[i], S, i);
        }
    }

    private static void StareAfterGreat(bool negated)
    {
        Start(Great);
        duel.Turn = 2;
        ai.OnNewTurn();
        Put(Ghost, H);
        var great = bot.MonsterZone[0];
        var stare = negated ? Put(Snake, H) : null;
        Check(ai.OnSelectEffectYn(great, Great * 16 + 1), "accept Great before the later Stare search");
        AddLink(great, 1);
        if (negated)
        {
            AddLink(Put(Ash, G, 0, 1));
            Solve(2);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            Pick(Snake, HintMsg.AddToHand, D, Fortification, Snake, Call);
            stare = Put(Snake, H);
        }
        Solve(1, negated);
        var menu = Menu();
        Offer(menu, stare, 7, Snake * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "use Stare on the next chain with Pumpking in hand");
        AddLink(stare);
        Move(stare, G);
        AddLink(Put(CardId.MaxxC, G, 0, 1));
        Solve(2);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, C(Fortification, D), C(Call, D), C(Forgotten, D)).Single().Id == Forgotten,
            "Stare owns the search after Maxx C and a " + (negated ? "negated" : "resolved") + " Great search");
        Solve(1);
    }

    private static void DeltaStarter(bool withPumpking)
    {
        Start();
        var belle = Put(CardId.GhostBelle, H);
        var delta = Put(Delta, H);
        var pumpkin = withPumpking ? Put(Ghost, H) : null;
        var menu = Menu();
        belle.ActionIndex[0] = 4;
        menu.SummonableCards.Add(belle);
        Offer(menu, delta, 2, Delta * 16);
        if (withPumpking)
            Offer(menu, pumpkin, 9, Ghost * 16);
        var action = ai.OnSelectIdleCmd(menu);
        if (withPumpking)
            Check(action.Action == MainPhaseAction.MainAction.Activate && (action.Index == 2 || action.Index == 9),
                "start a live Pumpking and Delta hand without committing Ghost Belle");
        if (action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2)
        {
            Move(delta, S, 5);
            AddLink(delta);
            duel.SolvingChainIndex = 1;
            Pick(Eldlich, HintMsg.ToGrave, D, Army, CardId.DoomkingBalerdroch, Eldlich);
            Put(Eldlich, G);
            Solve(1);
            menu = Menu();
            menu.SummonableCards.Add(belle);
            if (withPumpking)
                Offer(menu, pumpkin, 9, Ghost * 16);
            action = ai.OnSelectIdleCmd(menu);
        }
        if (!withPumpking)
        {
            Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 4,
                "without Pumpking the Normal Summon of a Zombie still enables Delta");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "set Call before spending the only hand trap");
        AddLink(pumpkin);
        duel.SolvingChainIndex = 1;
        Pick(Call, HintMsg.Set, D, Call, Call);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        Check(Select(0, 1, 1, bot.Hand.Reverse().ToArray()).Single() == pumpkin,
            "discard Pumpking and keep Ghost Belle for interaction");
        Move(pumpkin, G);
        Solve(1);
        menu = Menu();
        menu.SummonableCards.Add(belle);
        Offer(menu, call, 7);
        if (delta.Location == H)
            Offer(menu, delta, 2, Delta * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && (action.Index == 7 || action.Index == 2 && delta.Location == H),
            "do not Normal Summon Belle with a live Pumpking revival");
    }

    // S_390398731 and S_390398775 offered the same triggers in opposite
    // orders. Grace spends LP first, then Delta can still return at CL2.
    private static void DeltaAfterEldlich(bool reverse)
    {
        Start();
        duel.Turn = reverse ? 3 : 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.LifePoints = reverse ? 6000 : 8000;
        Put(reverse ? Ghost : Hubrow, M);
        Put(Fortification, G);
        var delta = Put(Delta, reverse ? G : S, 5);
        var grace = Put(CardId.VampireGrace, G);
        var cost = reverse ? Put(Call, S) : delta;
        var lord = Put(Eldlich, G);
        AddLink(lord, 1);
        Move(cost, G);
        duel.SolvingChainIndex = 1;
        Move(lord, H);
        Move(lord, M, 4);
        Solve(1);
        var offers = reverse ? new[] { delta, grace } : new[] { grace, delta };
        var descriptions = offers.Select(c => c.Id * 16 + (c == delta ? 2 : 0)).ToArray();
        int answer = ai.OnSelectChain(offers, descriptions, new[] { false, false }, 32896);
        Check(answer == (reverse ? 1 : 0), "keep the offered Grace revival first");
        AddLink(grace);
        bot.LifePoints -= 2000;
        Check(ai.OnSelectChain(new[] { delta }, new[] { Delta * 16 + 2 }, new[] { false }, 0) == 0,
            "recover Delta above Grace after Eldlich returns to hand and summons itself");
        AddLink(delta, 2);
        Move(delta, H);
        Solve(2);
        Move(grace, M, 1);
        Solve(1);
        Check(bot.Hand.Contains(delta) && bot.MonsterZone.Contains(grace) && !ai.HaveSelectedCards(),
            "Delta recovery leaves no stale selections for Grace");
    }

    private static void DeltaRecoveryReset(bool valley)
    {
        Start();
        var delta = Put(Delta, S, 5);
        AddLink(delta);
        var lord = Put(Eldlich, G);
        Solve(1);
        AddLink(lord, 1);
        Move(delta, G);
        duel.SolvingChainIndex = 1;
        Move(lord, H);
        Move(lord, M);
        Solve(1);
        Check(ai.OnSelectEffectYn(delta, -1), "accept Delta's lone graveyard prompt after its field activation");
        AddLink(delta, description: 221);
        AddLink(Put(CardId.GhostBelle, G, 0, 1));
        Solve(2);
        Solve(1, true);
        string used = typeof(PumpkingExecutor).GetField("_used", Hidden).GetValue(ai.Executor).ToString();
        Check(used.Contains("DeltaRecover") && used.Contains("DeltaField") && !used.Contains("MakeToken"),
            "a negated Delta recovery consumes only its own use alongside the earlier activation");

        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        if (valley)
        {
            Put(Necrovalley, S, 5, 1);
            Put(62473983, M, 1, 1); // Gravekeeper's Chief protects only the opponent's graveyard
        }
        var target = Put(Ash, G, 0, 1);
        AddLink(Put(74848038, S, 0, 1)); // Monster Reincarnation
        duel.CurrentChainInfo.Last().Targets.Add(target);
        Move(target, H);
        Solve(1);
        Check(ai.OnSelectChain(new[] { delta }, new[] { 0 }, new[] { false }, 0) == (valley ? -1 : 0),
            valley ? "hold Delta under Necrovalley" : "recover Delta on the next turn after an opposing retrieval");
    }

    private static void BattleOrder()
    {
        Start();
        duel.Turn = 3;
        ai.OnNewTurn();
        var strong = Put(Legion, M);
        var small = Put(Uni, M, 1);
        strong.ActionIndex[1] = 4;
        small.ActionIndex[1] = 8;
        strong.CanDirectAttack = small.CanDirectAttack = true;
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        enemy.LifePoints = 2000;
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(small);
        battle.AttackableCards.Add(strong);
        var action = ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 4,
            "take direct lethal with Legion before Uni-Zombie");
        bot.BattlingMonster = small;
        small.CanDirectAttack = false;
        Put(Eldlich, M, 0, 1);
        Check(!ai.OnSelectBattleReplay(), "decline a losing replay when Eldlich appears");
    }

    private static void ResetDiscardedCall(bool valley)
    {
        Start();
        var uni = Put(Uni, M);
        var ghost = Put(Ghost, H);
        var first = Put(Call, H);
        var second = Put(Call, H);
        var third = Put(Call, H);
        if (valley)
            Put(Necrovalley, S, 5, 1);
        var menu = Menu();
        Offer(menu, uni, 9, Uni * 16);
        menu.SpellSetableCards.Add(first);
        var action = ai.OnSelectIdleCmd(menu);
        if (valley)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate,
                "do not discard Call for a revival blocked by Necrovalley");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "use the offered Uni discard when Pumpking has no Call to set");
        AddLink(uni);
        Check(Select(HintMsg.Faceup, 1, 1, uni).Single() == uni,
            "target the offered Uni before discarding");
        duel.SolvingChainIndex = 1;
        var chosen = Select(HintMsg.Discard, 1, 1, ghost, third, second, first).Single();
        Check(chosen.Id == Call, "retain Pumpking and discard a Call on resolution");
        Move(chosen, G);
        Solve(1);
        menu = Menu();
        Offer(menu, ghost, 5, Ghost * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "recover the discarded Call with Pumpking");
    }

    private static void StrandedStare(bool lethal, bool response = false, bool offered = true, bool macro = false)
    {
        Start();
        duel.Turn = 2;
        ai.OnNewTurn();
        var fort = Put(Fortification, S);
        AddLink(fort);
        Solve(1);
        Move(fort, CardLocation.Removed);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        Put(CardId.DarkMagician, M, 0, 1);
        bot.LifePoints = lethal ? 2500 : 2501;
        var stare = Put(Snake, H);
        var other = Put(Snake, H);
        Put(Reverie, H);
        var menu = Menu();
        Offer(menu, other, 3, Snake * 16);
        Offer(menu, stare, 7, Snake * 16);
        var action = ai.OnSelectIdleCmd(menu);
        if (!lethal)
        {
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase,
                "preserve Stare when the exposed board is not lethal");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
            "search after spending Fortification and the Normal Summon against lethal");
        AddLink(other);
        Move(other, G);
        if (response)
        {
            AddLink(macro ? Put((int)WindBot.Game.AI.Enums.Floodgate.MacroCosmos, S, 0, 1)
                : Put(CardId.MaxxC, G, 0, 1));
            Solve(2);
            Check(CostObserved(), "the opposing response does not return the discarded Stare");
        }
        duel.SolvingChainIndex = 1;
        if (!offered)
        {
            Pick(Call, HintMsg.AddToHand, D, Call);
            Solve(1);
            return;
        }
        Pick(Forgotten, HintMsg.AddToHand, D, Call, Fortification, Forgotten);
        var field = Put(Forgotten, H);
        Solve(1);
        menu = Menu();
        Offer(menu, field, 8, Forgotten * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 8,
            "use Forgotten while Stare is a live revival target");
    }

    private enum UniInterruption
    {
        Mill, BloomSearch, DrawnBloom, AllCallsDrawn, CallSet, CallsBanished, Macro
    }

    private static void StareAfterUni(UniInterruption scenario, bool reverse = false)
    {
        Start();
        if (scenario == UniInterruption.Macro || scenario == UniInterruption.CallSet || scenario == UniInterruption.CallsBanished)
        {
            duel.Turn = 6;
            ai.OnNewTurn();
        }
        var uni = Put(Uni, H);
        var stare = Put(Snake, H);
        if (scenario == UniInterruption.AllCallsDrawn)
        {
            for (int i = 0; i < 3; i++)
                Put(Call, H);
        }
        else
        {
            Put(scenario == UniInterruption.DrawnBloom ? Bloom : CardId.GhostBelle, H);
            Put(CardId.MaxxC, H);
            Put(CardId.InfiniteImpermanence, H);
            if (scenario == UniInterruption.CallsBanished || scenario == UniInterruption.CallSet)
            {
                Put(Call, CardLocation.Removed);
                Put(Call, CardLocation.Removed);
                if (scenario == UniInterruption.CallSet)
                    Put(Call, S).Position = (int)CardPosition.FaceDown;
                else
                    Put(Call, CardLocation.Removed);
            }
        }

        // Start from the observed Normal Summon, without assuming that Uni
        // takes priority over an available Stare in the opening menu.
        Move(uni, M);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        AddLink(uni, 1);
        if (scenario == UniInterruption.BloomSearch)
        {
            duel.SolvingChainIndex = 1;
            Pick(Bloom, HintMsg.ToGrave, D, Changshi, Bloom, CardId.Mezuki);
            var bloom = Put(Bloom, G);
            typeof(ClientCard).GetProperty("Level").SetValue(uni, 4);
            Solve(1);
            AddLink(bloom);
            Move(bloom, CardLocation.Removed);
        }
        AddLink(Put(Ash, G, 0, 1));
        Solve(2);
        Solve(1, true);
        if (scenario == UniInterruption.BloomSearch)
            Check(bot.Banished.Any(c => c.Id == Bloom) && !bot.HasInHand(Ghost),
                "Ash stops Bloom's search without refunding its banish cost");
        if (scenario == UniInterruption.Macro)
        {
            AddLink(Put((int)WindBot.Game.AI.Enums.Floodgate.MacroCosmos, S, 0, 1));
            Solve(1);
        }

        var menu = Menu();
        if (reverse)
            Offer(menu, stare, 7, Snake * 16);
        Offer(menu, uni, 3, Uni * 16);
        if (!reverse)
            Offer(menu, stare, 7, Snake * 16);
        var action = ai.OnSelectIdleCmd(menu);
        if (scenario == UniInterruption.CallsBanished || scenario == UniInterruption.Macro)
        {
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && stare.Location == H,
                "hold Stare without a live Forgotten revival after " + scenario);
            return;
        }
        if (scenario == UniInterruption.DrawnBloom)
        {
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
                "preserve the live Uni discard into a drawn Bloom after Ash stops the mill");
            AddLink(uni);
            duel.SolvingChainIndex = 1;
            Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray()).Single().Id == Bloom,
                "discard the drawn Bloom and retain Stare");
            Solve(1);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
            "use Stare after Ash stops " + scenario + " with Uni still on the field");
        AddLink(stare);
        Move(stare, G);
        Check(CostObserved() && bot.Hand.Count == 3, "Stare pays before the search response");
        if (reverse)
        {
            AddLink(Put(CardId.MaxxC, G, 0, 1));
            Solve(2);
        }
        duel.SolvingChainIndex = 1;
        var choices = new[] { Fortification, Call, Forgotten }.Where(id => bot.HasInDeck(id));
        Pick(Forgotten, HintMsg.AddToHand, D, (reverse ? choices.Reverse() : choices).ToArray());
        var field = Put(Forgotten, H);
        Solve(1);
        menu = Menu();
        Offer(menu, field, 8, Forgotten * 16);
        var held = bot.Hand.Where(c => c.Id == Call).ToArray();
        foreach (var card in held)
            menu.SpellSetableCards.Add(card);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 8,
            "use Forgotten to prepare Calls with Stare in the graveyard");
        Move(field, S, 5);
        AddLink(field);
        duel.SolvingChainIndex = 1;
        if (scenario == UniInterruption.AllCallsDrawn || scenario == UniInterruption.CallSet)
        {
            Solve(1);
            SetHeldCalls(held);
            int expected = scenario == UniInterruption.CallSet ? 1 : 3;
            Check(bot.GetSpells().Count(c => c.Id == Call && c.IsFacedown()) == expected
                && stare.Location == G && CanSpecial(CardId.Varudras, X),
                "manual Calls retain Stare as a target without imposing Forgotten's summon restriction");
            return;
        }
        Check(ai.OnSelectYesNo(Forgotten * 16 + 2)
            && Select(HintMsg.Set, 1, 3, C(Call, D), C(Call, D), C(Call, D)).Count == 3,
            "accept the optional Set and choose all three distinct Calls");
        for (int i = 0; i < 3; i++)
            Put(Call, S, i).Position = (int)CardPosition.FaceDown;
        Solve(1);
        if (scenario != UniInterruption.Mill || reverse)
            return;
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        duel.Player = 0;
        duel.Turn++;
        ai.OnNewTurn();
        ai.OnNewPhase();
        menu = Menu();
        Offer(menu, uni, 6, Uni * 16 + 1);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "the surviving Uni can mill again on the next own turn");
    }

    private static void UniDiscard()
    {
        Start();
        var uni = Put(Uni, M);
        var bloom = Put(Bloom, H);
        var menu = Menu();
        Offer(menu, uni, 9, -1);
        Offer(menu, uni, 3, 0);
        Offer(menu, uni, 7, Uni * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
            "only a known Uni-Zombie discard description may claim this offer");
        AddLink(uni);
        Check(Select(HintMsg.Faceup, 1, 1, uni).Single() == uni && !CostObserved(),
            "targeting a monster has not paid a discard");
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.Discard, 1, 1, bloom).Single() == bloom,
            "Uni-Zombie discards the offered Bloom during resolution");
        Move(bloom, G);
        Check(!CostObserved(), "a resolving Uni-Zombie discard is not an activation cost");
        Solve(1);
        Move(uni, G);
        Put(CardId.Varudras, M);
        Check(PotentialDamage() == 3000, "the discard effect does not restrict Varudras");
    }

    private static int PotentialDamage()
    {
        var method = typeof(PumpkingExecutor).GetMethod("GetPotentialDirectBattleDamage", Hidden);
        return (int)method.Invoke(ai.Executor, new object[] { null });
    }

    private static CardPosition SamuelPosition()
    {
        return ai.OnSelectPosition(Samuel, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
    }

    private static void AttackEligibility()
    {
        Start();
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        enemy.LifePoints = 1000;
        var varudras = Put(CardId.Varudras, M);
        varudras.Position = (int)CardPosition.FaceUpDefence;
        var menu = Menu();
        menu.CanBattlePhase = true;
        Check(SamuelPosition() == CardPosition.FaceUpAttack && PotentialDamage() == 0,
            "a newly summoned defender cannot replace Samuel as the finisher");
        menu.ReposableCards.Add(varudras);
        Check(SamuelPosition() == CardPosition.FaceUpDefence && PotentialDamage() == 3000,
            "an offered position change makes Varudras available for lethal");
        var uni = Put(Uni, M, 1);
        AddLink(uni, 1);
        Move(uni, G);
        Solve(1);
        Check(PotentialDamage() == 0 && SamuelPosition() == CardPosition.FaceUpAttack,
            "the resolved mill restricts attacks even if its target left the field");
        varudras.ActionIndex[2] = 4;
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action != MainPhaseAction.MainAction.Repos,
            "keep the locked Wyrm in defense despite an offered position change");
        typeof(ClientCard).GetProperty("Race").SetValue(varudras, (int)CardRace.Zombie);
        varudras.Position = (int)CardPosition.FaceUpAttack;
        menu.ReposableCards.Clear();
        Check(PotentialDamage() == 3000 && SamuelPosition() == CardPosition.FaceUpDefence,
            "a live Zombie race makes Varudras eligible under the restriction");
        varudras.Attacked = true;
        Check(PotentialDamage() == 0, "spent attackers contribute no further damage");
        varudras.Attacked = false;
        typeof(ClientCard).GetProperty("Race").SetValue(varudras, (int)CardRace.Wyrm);
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(PotentialDamage() == 3000, "Uni-Zombie's attack restriction expires when the turn changes");
    }

    private static void Finishers()
    {
        foreach (bool negated in new[] { false, true })
        {
            Start();
            duel.Turn = 3;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var varudras = Put(CardId.Varudras, M, 0);
            var uni = Put(Uni, M, 1);
            AddLink(uni, 1);
            Solve(1, negated);
            Move(uni, G);
            enemy.LifePoints = 1000;
            var position = SamuelPosition();
            Check((position == CardPosition.FaceUpAttack) == !negated,
                "Samuel supplies lethal when Uni-Zombie locks Varudras out of battle");
            Move(varudras, G);
            var boss = ai.OnSelectPosition(CardId.Varudras, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
            Check((boss == CardPosition.FaceUpAttack) == negated,
                "choose defense for a new Varudras only while the attack restriction applies");
        }
    }

    private static ClientCard UniRecoveryBoard()
    {
        Start();
        duel.Turn = 6;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.LifePoints = 3800;
        enemy.LifePoints = 5400;
        return Put(84815190, M, 0, 1); // Baronne de Fleur
    }

    private static void RecoverUni(bool spent)
    {
        UniRecoveryBoard();
        var uni = Put(Uni, M);
        if (spent)
        {
            AddLink(uni, 1);
            Solve(1, true);
        }
        Move(uni, G);
        Put(Fortification, G);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        var menu = Menu();
        Offer(menu, call, 7);
        var action = ai.OnSelectIdleCmd(menu);
        if (spent)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate,
                "a negated send stays spent even after Uni-Zombie leaves the field");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
            "recover a live Uni-Zombie with no other revival targets");
        Check(Select(HintMsg.SpSummon, 1, 1, uni).Single() == uni,
            "target the offered tuner from the graveyard");
        AddLink(call);
        call.Position = (int)CardPosition.FaceUp;
        Move(uni, M);
        Solve(1);
        menu = Menu();
        Offer(menu, uni, 9, Uni * 16 + 1);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "use the recovered tuner's live send on the next menu");
    }

    private enum BloomRecovery
    {
        Live, DiscardSpent, BloomSpent, Macro, IronWall, Drain, DisabledOnReturn
    }

    private static void RecoverUniDiscard(BloomRecovery state, bool reverse = false)
    {
        var baronne = UniRecoveryBoard();
        var uni = Put(Uni, M);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        var belle = Put(CardId.GhostBelle, H);
        var bloom = Put(Bloom, H);
        var other = Put(CardId.MaxxC, G);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        if (state == BloomRecovery.BloomSpent)
        {
            var first = Put(Bloom, G);
            AddLink(first);
            Move(first, CardLocation.Removed);
            AddLink(Put(Ash, G, 0, 1));
            Solve(2);
            Solve(1, true);
        }
        if (state == BloomRecovery.DiscardSpent)
        {
            AddLink(uni);
            duel.SolvingChainIndex = 1;
            Move(belle, G);
            Solve(1);
        }
        AddLink(uni, 1);
        AddLink(baronne, 1);
        duel.SolvingChainIndex = 2;
        Move(uni, G);
        Solve(2);
        Solve(1, true);
        if (state == BloomRecovery.Macro)
            Put((int)WindBot.Game.AI.Enums.Floodgate.MacroCosmos, S, 0, 1);
        if (state == BloomRecovery.IronWall)
            Put(30459350, S, 0, 1); // Imperial Iron Wall
        if (state == BloomRecovery.Drain)
            Put(SkillDrain, S, 0, 1);
        var menu = Menu();
        Offer(menu, call, 7);
        var action = ai.OnSelectIdleCmd(menu);
        if (state != BloomRecovery.Live && state != BloomRecovery.DisabledOnReturn)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate,
                "hold Call when Uni cannot turn the drawn Bloom into a search under " + state);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
            "revive Uni for its unused discard after Baronne stops the mill");
        AddLink(call);
        Check(Select(HintMsg.SpSummon, 1, 1, reverse ? new[] { uni, other } : new[] { other, uni }).Single() == uni,
            "target the offered Uni over Maxx C");
        duel.SolvingChainIndex = 1;
        call.Position = (int)CardPosition.FaceUp;
        Move(uni, M);
        call.AddCardTarget(uni);
        Solve(1);
        if (state == BloomRecovery.DisabledOnReturn)
            typeof(ClientCard).GetProperty("Disabled").SetValue(uni, 1);
        menu = Menu();
        Offer(menu, uni, 9, Uni * 16);
        action = ai.OnSelectIdleCmd(menu);
        if (state == BloomRecovery.DisabledOnReturn)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate && bloom.Location == H,
                "do not commit the discard if Uni is disabled after revival");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "use the other Uni effect to discard Bloom");
        AddLink(uni);
        Check(Select(HintMsg.Faceup, 1, 1, baronne, uni).Single() == uni && bloom.Location == H && !CostObserved(),
            "target the revived Uni while keeping Bloom in hand until resolution");
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.Discard, 1, 1, reverse ? new[] { bloom, belle } : new[] { belle, bloom }).Single() == bloom,
            "discard the drawn Bloom instead of Ghost Belle");
        Move(bloom, G);
        Check(!CostObserved(), "the revived Uni discards only on resolution");
        Solve(1);
        Check(ai.OnSelectEffectYn(bloom, Bloom * 16), "accept Bloom after the recovered discard");
        AddLink(bloom);
        Move(bloom, CardLocation.Removed);
        duel.SolvingChainIndex = 1;
        Pick(Ghost, HintMsg.AddToHand, D, Army, Changshi, Ghost, Eldlich);
        Solve(1);
    }

    private static void RecoverEldlich(bool threatened, bool spareCall)
    {
        Start();
        duel.Turn = 10;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.LifePoints = threatened ? 1500 : 3800;
        Put(83755611, M, 0, 1); // Baxia, Brightness of the Yang Zing
        var lord = Put(Eldlich, G);
        var trap = Put(CardId.InfiniteImpermanence, S);
        trap.Position = (int)CardPosition.FaceDown;
        var call = spareCall ? Put(Call, S, 1) : null;
        var belle = Put(CardId.GhostBelle, H);
        var menu = Menu();
        menu.SummonableCards.Add(belle);
        Offer(menu, lord, 6, Eldlich * 16 + 1);
        Offer(menu, trap, 8);
        var action = ai.OnSelectIdleCmd(menu);
        if (!threatened)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate || action.Index != 6,
                "keep a set Impermanence when the visible attack is not lethal");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "recover Eldlich to defend against visible lethal damage");
        AddLink(lord, 1);
        var costs = spareCall ? new[] { trap, call } : new[] { trap };
        var paid = Select(HintMsg.ToGrave, 1, 1, costs).Single();
        Check(paid == (spareCall ? call : trap),
            "prefer an unlinked Call and spend Impermanence only as a last resort");
        Move(paid, G);
        duel.SolvingChainIndex = 1;
        Move(lord, H);
        Check(Select(HintMsg.SpSummon, 1, 1, belle, lord).Single() == lord,
            "summon the recovered Golden Lord from hand");
        Solve(1);
    }

    private static void EmergencyLock()
    {
        Start();
        duel.Turn = 4;
        ai.OnNewTurn();
        bot.LifePoints = 1000;
        Put(42009836, M, 0, 1); // Fossil Dyna Pachycephalo
        var lord = Put(Eldlich, G);
        Put(CardId.InfiniteImpermanence, S).Position = (int)CardPosition.FaceDown;
        var menu = Menu();
        Offer(menu, lord, 6, Eldlich * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action != MainPhaseAction.MainAction.Activate,
            "preserve Impermanence when the Golden Lord cannot be Special Summoned");
    }

    private enum ImpermanenceWindow
    {
        Beast, Reversed, Reinoheart, Falco, Disabled, Negated, LeftField, Immune, Covered, Ashed
    }

    // Pumpking seat, S_735226692 prompt 74. Kitkallos in lane 1 activated,
    // the copy in lane 3 did not. Beast's draw sits above the search.
    private static void ImpermanenceUnderTrigger(ImpermanenceWindow window)
    {
        const int kit = 92731385, beast = 3717252, scheiren = 572850, reinoheart = 73956664;
        const int meshachrer = 32467459, mst = 5318639, droplet = 24299458;
        Start();
        duel.Player = 1;
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var imperm = Put(CardId.InfiniteImpermanence, S, 4);
        imperm.Position = (int)CardPosition.FaceDown;
        var call = Put(Call, S);
        call.AddCardTarget(Put(Snake, M));
        var source = Put(window == ImpermanenceWindow.Immune ? meshachrer : kit, M, 1, 1);
        var middle = Put(window == ImpermanenceWindow.Reinoheart ? reinoheart : scheiren, M, 2, 1);
        var copy = Put(kit, M, 3, 1);
        Put(6767771, S, 0, 1); // Tearlaments Scream opposite the set Impermanence
        AddLink(source, source.Id == kit ? 0 : 1);
        if (window == ImpermanenceWindow.Falco)
        {
            AddLink(Put(37445295, G, 0, 1), 1); // Shaddoll Falco revives itself
            var impulse = Put(40366668, S, 3); // stock Dominus Impulse printing
            impulse.Position = (int)CardPosition.FaceDown;
            Check(ai.OnSelectChain(new[] { imperm, impulse }, new[] { 0, CardId.DominusImpulse * 16 },
                new[] { false, false }, 0) == 1, "keep the immediate Dominus Impulse response to Falco");
            return;
        }
        if (window == ImpermanenceWindow.Reinoheart)
            AddLink(middle);
        else if (window == ImpermanenceWindow.LeftField)
        {
            AddLink(Put(droplet, S, 2, 1));
            Move(source, G);
        }
        else if (window == ImpermanenceWindow.Covered || window == ImpermanenceWindow.Ashed
            || window == ImpermanenceWindow.Immune)
        {
            if (window == ImpermanenceWindow.Covered)
            {
                AddLink(Put(CardId.InfiniteImpermanence, S, 3));
                duel.CurrentChainInfo.Last().Targets.Add(source);
            }
            if (window == ImpermanenceWindow.Ashed)
                AddLink(Put(Ash, G));
            AddLink(Put(mst, S, 2, 1));
            duel.CurrentChainInfo.Last().Targets.Add(call);
        }
        else
        {
            AddLink(Put(beast, G, 0, 1), 1);
            if (window == ImpermanenceWindow.Disabled)
                typeof(ClientCard).GetProperty("Disabled").SetValue(source, 1);
            if (window == ImpermanenceWindow.Negated)
                duel.NegatedChainIndexList.Add(1);
        }
        int answer = ai.OnSelectChain(new[] { imperm }, new[] { 0 }, new[] { false }, 0);
        if (window != ImpermanenceWindow.Beast && window != ImpermanenceWindow.Reversed
            && window != ImpermanenceWindow.Reinoheart)
        {
            Check(answer == -1, "preserve Impermanence when the lower link is unavailable or covered: " + window);
            return;
        }
        Check(answer == 0, "activate the set Impermanence against the pending field effect: " + window);
        imperm.Position = (int)CardPosition.FaceUp;
        AddLink(imperm, description: 0);
        var choices = window == ImpermanenceWindow.Beast
            ? new[] { source, middle, copy } : new[] { copy, middle, source };
        var target = Select(HintMsg.Disable, 1, 1, choices).Single();
        Check(target == (window == ImpermanenceWindow.Reinoheart ? middle : source),
            "prefer an actionable latest link or the exact earlier Kitkallos: " + window);
    }

    private static void ImpermanenceUnderSoldier(int remaining, bool earlierKitkallos)
    {
        const int soldier = 46659709, kit = 92731385, mst = 5318639;
        Start();
        duel.Player = 1;
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var imperm = Put(CardId.InfiniteImpermanence, S, 4);
        imperm.Position = (int)CardPosition.FaceDown;
        var call = Put(Call, S, 2);
        call.AddCardTarget(Put(Snake, M));
        for (int i = 0; i < remaining + 1; i++)
            enemy.Hand.Add(C(0, H, 1));
        var galaxy = Put(soldier, M, 1, 1);
        galaxy.Position = (int)CardPosition.FaceUpDefence;
        var kitkallos = earlierKitkallos ? Put(kit, M, 3, 1) : null;
        if (kitkallos != null)
            AddLink(kitkallos);
        AddLink(galaxy, 1);
        Func<int> answer = () => ai.OnSelectChain(new[] { imperm }, new[] { 0 }, new[] { false }, 0);
        Check(answer() == -1, "Hold Impermanence on Galaxy Soldier with " + enemy.Hand.Count + " cards in hand");

        // MST targets Call outside Impermanence's column. Only the public
        // hand count changed the value of stopping Soldier's search.
        enemy.Hand.RemoveAt(enemy.Hand.Count - 1);
        AddLink(Put(mst, S, 1, 1), description: 0);
        duel.CurrentChainInfo.Last().Targets.Add(call);
        duel.LastChainTargets.Add(call);
        duel.ChainTargets.Add(call);
        if (remaining >= 3 && kitkallos == null)
        {
            Check(answer() == -1 && !ai.HaveSelectedCards(),
                "Keep holding Impermanence on Galaxy Soldier beneath an unrelated MST with three cards left");
            return;
        }
        Check(answer() == 0, "Answer the pending monster effect below MST");
        imperm.Position = (int)CardPosition.FaceUp;
        AddLink(imperm, description: 0);
        var choices = kitkallos == null ? new[] { galaxy } : new[] { galaxy, kitkallos };
        var target = Select(HintMsg.Disable, 1, 1, choices).Single();
        Check(target == (kitkallos ?? galaxy) && !ai.HaveSelectedCards(), kitkallos == null
            ? "Stop Galaxy Soldier when MST reduces the opposing hand to two"
            : "Skip Galaxy Soldier but still answer the earlier Kitkallos");
    }

    private enum LegionWindow
    {
        Revival, Mandate, Typhoon, Announced, Draw, Negated, Valley, Belle
    }

    // S_271366984 prompts 313-315. Fonix must remain related to its
    // graveyard trigger to return, even after Mandate and MST chain above it.
    private static void LegionAgainstRevival(LegionWindow window, int reviver)
    {
        const int krosea = 16922142, mst = 5318639;
        Start();
        duel.Player = 1;
        duel.Turn = 4;
        bot.LifePoints = 1800;
        enemy.LifePoints = 5300;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var legion = Put(Legion, M);
        legion.RawOverlays.AddRange(new[] { Army, Great });
        var call = Put(Call, S, 1);
        var swen = Put(80538047, M, 1, 1);
        var meghala = Put(27755794, M, 2, 1);
        var field = Put(krosea, M, 3, 1);
        var mandate = Put(53813120, S, 2, 1);
        var typhoon = Put(mst, G, 0, 1);
        var grave = Put(krosea, G, 0, 1);
        var source = Put(reviver, G, 0, 1);
        var copy = window == LegionWindow.Mandate ? Put(reviver, G, 0, 1) : null;
        if (window == LegionWindow.Valley)
            Put(Necrovalley, S, 5, 1);
        if (window == LegionWindow.Draw)
            AddLink(Put(3717252, G, 0, 1), 1); // Shaddoll Beast draws even if moved
        else
            AddLink(source, 2);
        if (window == LegionWindow.Negated)
            duel.NegatedChainIndexList.Add(1);
        if (window == LegionWindow.Announced)
        {
            AddLink(Put(Call, S, 0, 1), description: 0);
            duel.CurrentChainInfo.Last().Targets.Add(grave);
            duel.ChainTargets.Add(grave);
        }
        if (window == LegionWindow.Mandate || window == LegionWindow.Typhoon)
        {
            AddLink(mandate);
            foreach (var spell in new[] { typhoon, Put(67115133, G, 0, 1), Put(20508881, G, 0, 1) })
            {
                duel.CurrentChainInfo.Last().Targets.Add(spell);
                duel.ChainTargets.Add(spell);
            }
        }
        if (window == LegionWindow.Belle)
            AddLink(Put(CardId.GhostBelle, G));
        if (window == LegionWindow.Typhoon || window == LegionWindow.Belle)
        {
            AddLink(Put(mst, S, 1, 1), description: 0);
            duel.CurrentChainInfo.Last().Targets.Add(call);
            duel.ChainTargets.Add(call);
        }
        int answer = ai.OnSelectChain(new[] { legion }, new[] { Legion * 16 + 1 }, new[] { false }, 0);
        if (window == LegionWindow.Draw || window == LegionWindow.Negated
            || window == LegionWindow.Valley || window == LegionWindow.Belle)
        {
            Check(answer == -1, "preserve Legion when attaching cannot stop the graveyard effect: " + window);
            return;
        }
        Check(answer == 0, "activate Legion to intercept " + source.Name + " in " + window);
        AddLink(legion, 1);
        var cost = Select(HintMsg.RemoveXyz, 2, 2, C(Great, CardLocation.Overlay), C(Army, CardLocation.Overlay));
        legion.RawOverlays.Clear();
        foreach (var card in cost)
            Move(card, G);
        // GameBehavior automatically cancels the optional field-only prompt (575).
        var options = new[] { copy, field, grave, swen, meghala, source }.Where(c => c != null).ToArray();
        if (window == LegionWindow.Typhoon)
            Array.Reverse(options);
        var target = Select(HintMsg.XyzMaterial, 1, 1, options).Single();
        Check(target == (window == LegionWindow.Announced ? grave : source),
            "attach the announced graveyard target or the exact reviving " + source.Name + " in " + window);
    }

    private static void LegionAgainstFieldEffect(bool marine)
    {
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        var legion = Put(Legion, M);
        legion.RawOverlays.Add(Great);
        Put(53927851, G, 0, 1);
        Put(Typhoon, G, 0, 1);
        if (marine)
        {
            // Marine Eidolon's offset 2 places a Trap from the Deck or GY.
            AddLink(Put(39341885, M, 5, 1), 2);
        }
        else
        {
            AddLink(Put(CardId.MaxxC, G));
            var other = Put(53927851, M, 2, 1);
            other.Position = (int)CardPosition.FaceUpDefence;
            AddLink(other, 1);
        }
        Check(ai.OnSelectChain(new[] { legion }, new[] { Legion * 16 + 1 }, new[] { false }, 0) == -1,
            "do not attach an idle Varuroon in the graveyard for another monster's field effect");
    }

    private enum LegionBattle
    {
        RevivalResolved, Exact, Survive, Trade, Defence, Protected, MainTwo, Disabled, Friendly,
        DefendingLegion, DefendingSurvive, LoneAttacker
    }

    private static void LegionBeforeBattle(LegionBattle state)
    {
        // S_271366984 prompt 316. Mandate gave each WIND attacker 300 ATK.
        // Passing exposes the lone 2700 ATK Legion to 5800 battle damage.
        Start();
        duel.Player = 1;
        duel.Turn = 4;
        duel.Phase = state == LegionBattle.MainTwo ? DuelPhase.Main2 : DuelPhase.Main1;
        bot.LifePoints = state == LegionBattle.Exact ? 5800 : state == LegionBattle.Survive ? 5801 : 1800;
        enemy.LifePoints = 5300;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var legion = Put(Legion, M);
        legion.RawOverlays.Add(Great);
        if (state == LegionBattle.DefendingLegion || state == LegionBattle.DefendingSurvive
            || state == LegionBattle.LoneAttacker)
        {
            legion.Position = (int)CardPosition.FaceUpDefence;
            // The 800 ATK Meghala can clear 0 DEF, leaving 7700 direct damage.
            if (state != LegionBattle.LoneAttacker)
                bot.LifePoints = state == LegionBattle.DefendingLegion ? 7700 : 7701;
        }
        if (state != LegionBattle.Trade)
            legion.RawOverlays.Add(Army);
        if (state == LegionBattle.Disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(legion, 1);
        var threat = Put(state == LegionBattle.Protected ? 10000000
            : state == LegionBattle.Trade ? Legion : 85315450, M, 0, 1);
        if (state != LegionBattle.LoneAttacker)
        {
            Put(80538047, M, 1, 1);
            Put(27755794, M, 2, 1);
            Put(16922142, M, 3, 1);
        }
        Put(53813120, S, 2, 1);
        foreach (var attacker in enemy.GetMonsters().Where(c => c.HasAttribute(CardAttribute.Wind)))
            typeof(ClientCard).GetProperty("Attack").SetValue(attacker, attacker.Attack + 300);
        if (state == LegionBattle.Defence)
            threat.Position = (int)CardPosition.FaceUpDefence;
        if (state == LegionBattle.Friendly)
        {
            AddLink(Put(Call, S), description: 0);
            duel.CurrentChainInfo.Last().Targets.Add(Put(Ghost, G));
        }
        bool use = ai.OnSelectChain(new[] { legion }, new[] { Legion * 16 + 1 },
            new[] { false }, state == LegionBattle.RevivalResolved ? 8421504 : 0) == 0;
        if (state != LegionBattle.RevivalResolved && state != LegionBattle.Exact
            && state != LegionBattle.Trade && state != LegionBattle.DefendingLegion)
        {
            Check(!use, "hold Legion without a live, removable lethal attacker: " + state);
            return;
        }
        Check(use, "protect the lone Legion before battle: " + state);
        AddLink(legion, 1);
        int count = legion.RawOverlays.Count;
        var costs = legion.RawOverlays.Select(id => C(id, CardLocation.Overlay)).ToArray();
        foreach (var card in Select(HintMsg.RemoveXyz, count, count, costs))
            Move(card, G);
        legion.RawOverlays.Clear();
        var options = enemy.GetMonsters().ToArray();
        if (state != LegionBattle.Exact)
            Array.Reverse(options);
        Check(Select(HintMsg.XyzMaterial, 1, 1, options).Single() == threat,
            "attach the attacker that can remove Legion: " + state);
    }

    private enum ChangshiTribute
    {
        AfterMezuki, MainTwo, ArmySpent, NoCall, Valley, Macro, Lethal, SecondAlly, NoArmy, NoOffer, Maxx
    }

    // S_271367008. Turn 4 spent Army's summon. On turn 8 Varuroon
    // stopped Mezuki, but Army can still return after a Tribute Summon.
    private static void TributeArmy(ChangshiTribute state, bool held = false)
    {
        Start();
        duel.Turn = state == ChangshiTribute.ArmySpent ? 4 : state == ChangshiTribute.MainTwo ? 6 : 8;
        duel.Phase = state == ChangshiTribute.MainTwo ? DuelPhase.Main2 : DuelPhase.Main1;
        bot.LifePoints = 5900;
        enemy.LifePoints = state == ChangshiTribute.Lethal ? 2400 : 6900;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var changshi = Put(Changshi, H);
        if (state != ChangshiTribute.NoCall)
        {
            Put(Call, S);
            Put(Call, S, 2);
        }
        var pumpkin = Put(Ghost, G);
        Put(Snake, G);
        Put(Snake, G);
        Put(Forgotten, G);
        Put(Bloom, CardLocation.Removed);
        var spare = Put(Call, G);
        var army = Put(state == ChangshiTribute.NoArmy ? Snake : Army, M);
        if (state == ChangshiTribute.ArmySpent)
        {
            Move(army, H);
            AddLink(army);
            Move(army, M);
            Solve(1);
        }
        if (state == ChangshiTribute.SecondAlly)
            Put(Snake, M, 1);
        if (state == ChangshiTribute.Macro)
            Put((int)WindBot.Game.AI.Enums.Floodgate.MacroCosmos, S, 0, 1);
        if (state == ChangshiTribute.Valley)
            Put(Necrovalley, S, 5, 1);
        if (state == ChangshiTribute.Maxx)
        {
            AddLink(Put(CardId.MaxxC, G, 0, 1));
            Solve(1);
        }
        if (state == ChangshiTribute.AfterMezuki || state == ChangshiTribute.MainTwo)
        {
            var vortex = Put(53927851, M, 1, 1);
            vortex.Position = (int)CardPosition.FaceUpDefence;
            Put(53813120, S, 2, 1);
            if (state == ChangshiTribute.AfterMezuki)
            {
                Put(54143349, M, 2, 1);
                Put(Typhoon, G, 0, 1);
                Put(Burial, G);
                var mezuki = Put(CardId.Mezuki, G);
                AddLink(mezuki);
                Move(mezuki, CardLocation.Removed);
                duel.CurrentChainInfo.Last().Targets.Add(pumpkin);
                AddLink(vortex, 1);
                Solve(2);
                Solve(1, true);
            }
        }
        var menu = Menu();
        menu.CanBattlePhase = duel.Phase == DuelPhase.Main1;
        if (state != ChangshiTribute.ArmySpent)
            menu.ReposableCards.Add(army);
        if (state != ChangshiTribute.NoOffer)
        {
            changshi.ActionIndex[0] = 3;
            menu.SummonableCards.Add(changshi);
            menu.MonsterSetableCards.Add(changshi);
        }
        var action = ai.OnSelectIdleCmd(menu);
        if (state != ChangshiTribute.AfterMezuki && state != ChangshiTribute.MainTwo)
        {
            Check(action.Action != MainPhaseAction.MainAction.Summon && action.Action != MainPhaseAction.MainAction.SetMonster,
                "preserve the field instead of tributing into a blocked route: " + state);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3,
            "Tribute Summon Changshi while Army can still return: " + state);
        army.OpParam1 = 1;
        Check(ai.OnSelectTribute(new[] { army }, 1, 1, HintMsg.Tribute, false).Single() == army,
            "tribute the offered Army");
        Move(army, G);
        Move(changshi, M);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        Check(ai.OnSelectEffectYn(army, Army * 16 + 1), "use Army's independent Set trigger");
        AddLink(army, 1);
        Check(Select(HintMsg.Set, 1, 1, spare).Single() == spare, "recover the spare Call");
        duel.SolvingChainIndex = 1;
        spare.Position = (int)CardPosition.FaceDown;
        Move(spare, S, 1);
        Solve(1);
        menu = Menu();
        Offer(menu, army, 2, Army * 16);
        Offer(menu, changshi, 5, Changshi * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && (action.Index == 2 || action.Index == 5),
            "continue with Army or Changshi after recovering Call");
        if (action.Index == 5)
        {
            AddLink(changshi);
            if (!held)
            {
                duel.SolvingChainIndex = 1;
                var targets = new[] { Ash, Bloom, Eldlich, CardId.Mezuki, CardId.VampireGrace, Reverie }
                    .Where(id => bot.HasInDeck(id)).Select(id => C(id, D)).ToArray();
                var mill = Select(HintMsg.ToGrave, 1, 1, targets).Single();
                Check(mill.Id != Ash, "send a live extender after the tribute");
                Put(mill.Id, G);
                Solve(1);
                return;
            }
            AddLink(Put(Ash, G, 0, 1));
            Solve(2);
            Solve(1, true);
            menu = Menu();
            Offer(menu, army, 2, Army * 16);
            action = ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2,
            "Army's graveyard summon survives the Set and an interrupted mill");
    }

    private static void MirrorTargets(bool sendFirst)
    {
        Start();
        duel.Player = 1;
        duel.Turn = 4;
        duel.Phase = DuelPhase.Draw;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var legion = Put(Legion, M, 0, 1);
        legion.RawOverlays.Add(Changshi);
        var mammoth = Put(CardId.GreatMammothOfTheNetherworld, M, 1, 1);
        var pumpkin = Put(Ghost, M, 2, 1);
        var field = Put(Forgotten, S, 5);
        var stare = Put(Snake, G);
        var call = Put(Call, S);
        AddLink(call);
        Move(stare, M);
        call.AddCardTarget(stare);
        Solve(1);

        var first = sendFirst ? field : stare;
        var second = sendFirst ? stare : field;
        int firstHint = sendFirst ? HintMsg.ToGrave : HintMsg.Disable;
        int secondHint = sendFirst ? HintMsg.Disable : HintMsg.ToGrave;
        AddLink(first, 1);
        var target = Select(firstHint, 1, 1, pumpkin, mammoth, legion).Single();
        Check(target == legion, first.Name + " targets the opposing Legion");
        duel.CurrentChainInfo.Last().Targets.Add(target);
        AddLink(second, 1);
        Check(Select(secondHint, 1, 1, legion, pumpkin, mammoth).Single() == mammoth,
            second.Name + " covers Mammoth while the first trigger covers Legion");
        Check(Select(secondHint, 1, 1, legion).Single() == legion,
            "retain the sole offered target when the effects must overlap");
        duel.NegatedChainIndexList.Add(1);
        Check(Select(secondHint, 1, 1, mammoth, legion).Single() == legion,
            "a negated first trigger does not reserve Legion");
        duel.NegatedChainIndexList.Clear();
        typeof(ClientCard).GetProperty("Disabled").SetValue(first, 1);
        Check(Select(secondHint, 1, 1, mammoth, legion).Single() == legion,
            "a disabled source does not reserve Legion");
        Solve(2, true);
        Solve(1, true);
        typeof(ClientCard).GetProperty("Disabled").SetValue(first, 0);
        duel.Turn++;
        duel.Player = 0;
        ai.OnNewTurn();
        var next = Put(Snake, G);
        AddLink(Put(Call, S, 1));
        Move(next, M, 1);
        Solve(1);
        AddLink(sendFirst ? next : field, 1);
        Check(Select(secondHint, 1, 1, mammoth, legion).Single() == legion,
            "previous chain targets do not survive into a new chain");
    }

    private static void StareBeforePendingSend()
    {
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        var pumpkin = Put(Ghost, M, 1, 1);
        var other = Put(Ghost, M, 3, 1);
        AddLink(pumpkin, 1);
        AddLink(Put(Forgotten, S, 5), 1);
        duel.CurrentChainInfo.Last().Targets.Add(pumpkin);
        AddLink(Put(Snake, M), 1);
        Check(Select(HintMsg.Disable, 1, 1, other, pumpkin).Single() == pumpkin,
            "Stare negates the pending recruit even when Forgotten will send that copy");
    }

    private static void ForgottenTrigger()
    {
        Start();
        var field = Put(Forgotten, S, 5);
        Check(!ai.OnSelectEffectYn(field, -1), "decline a send with no opposing monster");
        var enemyCard = Put(83755611, M, 0, 1);
        Check(ai.OnSelectEffectYn(field, -1), "recognize the send trigger on the active Field Spell");
        ai.OnChaining(field, 0);
        duel.CurrentChain.Add(field);
        duel.CurrentChainInfo.Add(new ChainInfo(field, 0, -1));
        Check(Select(HintMsg.ToGrave, 1, 1, enemyCard).Single() == enemyCard,
            "choose the opposing monster from the live send prompt");
        Solve(1);
        string used = typeof(PumpkingExecutor).GetField("_used", Hidden).GetValue(ai.Executor).ToString();
        Check(used.Contains("ForgottenSend") && !used.Contains("ForgottenField"),
            "distinguish the send from the initial activation that sets Calls");
        Start();
        Put(83755611, M, 0, 1);
        var set = Put(Forgotten, S, 5);
        set.Position = (int)CardPosition.FaceDown;
        Check(!ai.OnSelectEffectYn(set, -1), "a face-down Field Spell cannot claim the send");
    }

    private static void DirectAttackCall(int life, bool occupied, bool spent, bool zeroOnly,
        int timing = 8, bool negated = false)
    {
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        bot.LifePoints = life;
        var attacker = Put(83755611, M, 0, 1); // Baxia, 2300 ATK
        if (timing == 0x1000)
            enemy.BattlingMonster = attacker;
        if (occupied)
            Put(Hubrow, M);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        var belle = Put(CardId.GhostBelle, G);
        ClientCard stare = null;
        ClientCard mammoth = null;
        if (!zeroOnly)
        {
            stare = Put(Snake, spent ? M : G, 1);
            if (spent)
            {
                AddLink(stare, 1);
                Solve(1, negated);
                Move(stare, G);
            }
            mammoth = Put(CardId.GreatMammothOfTheNetherworld, G, 2);
        }
        int chosen = ai.OnSelectChain(new[] { call }, new[] { -1 }, new[] { false }, timing);
        if (zeroOnly || occupied || life > 2300 || timing == 0x4000000 || timing == 0x10)
        {
            Check(chosen < 0, "hold Call without a useful direct lethal defense");
            return;
        }
        Check(chosen == 0, "respond to an open Battle Phase before a lethal direct attack");
        Check(Select(HintMsg.SpSummon, 1, 1, mammoth, belle, stare).Single() == (spent ? mammoth : stare),
            "prefer a live Stare, then the stronger offered blocker after Stare was used");
    }

    private const int SkillDrain = 82732705, Necrovalley = 47355498;

    private static void DirectAttackCall(int floodgate, int controller, bool forgotten = false)
    {
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        bot.LifePoints = 800;
        var attacker = Put(CardId.DarkMagician, M, 0, 1);
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        if (floodgate == Snake)
        {
            var names = (List<int>)typeof(DefaultExecutor)
                .GetField("crossoutDesignatorIdList", Hidden).GetValue(ai.Executor);
            names.Add(Snake);
        }
        else
            Put(floodgate, S, floodgate == Necrovalley ? 5 : 1, controller);
        if (forgotten)
            Put(Forgotten, S, 5);
        var stare = Put(Snake, G);
        var mammoth = Put(CardId.GreatMammothOfTheNetherworld, G, 1);
        int chosen = ai.OnSelectChain(new[] { call }, new[] { -1 }, new[] { false }, 8);
        if (floodgate == Necrovalley)
        {
            Check(chosen == (forgotten ? 0 : -1), forgotten
                ? "preserve the independent Forgotten send through Necrovalley"
                : "hold emergency Call when Necrovalley prevents revival");
            return;
        }
        Check(chosen == 0 && !attacker.IsDisabled() && attacker.Attack == 2500,
            "defend against a Normal Monster even when Stare is negated");
        var target = Select(HintMsg.SpSummon, 1, 1, stare, mammoth).Single();
        Check(target == mammoth && attacker.Attack - target.Attack < bot.LifePoints
            && attacker.Attack - stare.Attack >= bot.LifePoints,
            "choose the 2200 ATK Mammoth when a negated Stare would take lethal damage");
    }

    private static void OfferRanks(MainPhase menu, bool reverse)
    {
        foreach (int id in reverse ? new[] { Great, Samuel } : new[] { Samuel, Great })
        {
            var rank = bot.ExtraDeck.FirstOrDefault(c => c.Id == id);
            if (rank == null)
                continue;
            rank.ActionIndex[1] = id == Samuel ? 4 : 2;
            menu.SpecialSummonableCards.Add(rank);
        }
    }

    private static int MainZone(int id)
    {
        int available = Enumerable.Range(0, 5).Where(i => bot.MonsterZone[i] == null).Sum(i => 1 << i);
        int chosen = ai.Executor.OnSelectPlace(id, 0, M, available);
        return Enumerable.Range(0, 5).Single(i => (chosen & available & (1 << i)) != 0);
    }

    // Stock openings 7 and 11. The controls replace Ash with a second
    // Impermanence or remove Samuel from the available Extra Deck.
    private static void ChangshiOpening(bool hubrow, bool reverse, bool control = false)
    {
        Start();
        var third = Put(hubrow ? Hubrow : Reverie, H);
        var pumpkin = hubrow ? null : Put(Ghost, H);
        if (hubrow)
            Put(control ? CardId.InfiniteImpermanence : Ash, H);
        else if (control)
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        var menu = Menu();
        if (hubrow)
        {
            third.ActionIndex[0] = 3;
            menu.SummonableCards.Add(third);
            var summon = ai.OnSelectIdleCmd(menu);
            Check(summon.Action == MainPhaseAction.MainAction.Summon && summon.Index == 3,
                "start with Hubrow before recovering Pumpking");
            Move(third, M, MainZone(Hubrow));
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            AddLink(third, 1);
            duel.SolvingChainIndex = 1;
            Pick(Ghost, HintMsg.ToGrave, D, Army, Changshi, Ghost, Eldlich);
            pumpkin = Put(Ghost, G);
            Check(ai.OnSelectYesNo(Hubrow * 16 + 3) && Select(HintMsg.AddToHand, 1, 1, pumpkin).Single() == pumpkin,
                "recover the offered Pumpking from the graveyard");
            Move(pumpkin, H);
            Solve(1);
            menu = Menu();
        }
        else
            Offer(menu, third, 6, Reverie * 16);
        Offer(menu, pumpkin, 9, Ghost * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "use Pumpking before committing another body");
        AddLink(pumpkin);
        duel.SolvingChainIndex = 1;
        var call = Put(Call, S);
        call.Position = (int)CardPosition.FaceDown;
        Move(pumpkin, G);
        Solve(1);
        AddLink(call);
        call.Position = (int)CardPosition.FaceUp;
        Move(pumpkin, M, MainZone(Ghost));
        call.AddCardTarget(pumpkin);
        Solve(1);
        Check(ai.OnSelectEffectYn(pumpkin, Ghost * 16 + 1), "accept Pumpking's recruit before Changshi");
        AddLink(pumpkin, 1);
        var changshi = Put(Changshi, M, MainZone(Changshi));
        Solve(1);
        menu = Menu();
        OfferRanks(menu, reverse);
        if (!hubrow)
            Offer(menu, third, 6, Reverie * 16);
        Offer(menu, changshi, 5, Changshi * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "use Changshi before the offered Xyz or Reverie");
        AddLink(changshi);
        duel.SolvingChainIndex = 1;
        int expected = control ? (hubrow ? Ash : Bloom) : Army;
        var offers = new[] { Ash, Bloom, Army, CardId.VampireGrace, Eldlich, Reverie, CardId.Mezuki }
            .Where(id => bot.HasInDeck(id)).Select(id => C(id, D))
            .Concat(bot.Hand.Where(c => c.Race == (int)CardRace.Zombie)).ToArray();
        var mill = Select(HintMsg.ToGrave, 1, 1, reverse ? offers.Reverse().ToArray() : offers).Single();
        Check(mill.Id == expected && mill.Location == D,
            "Changshi with " + third.Name + " expects deck " + expected + " and chose " + mill.Id);
        var army = Put(mill.Id, G);
        Solve(1);
        if (control)
            return;
        if (hubrow)
        {
            SamuelWithArmy(pumpkin, changshi, third, army, reverse);
            return;
        }
        menu = Menu();
        OfferRanks(menu, reverse);
        Offer(menu, army, 2, Army * 16);
        Offer(menu, third, 6, Reverie * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "use Reverie while Army stays available for Samuel");
        if (!reverse)
            AddLink(third);
        var payments = bot.Hand.Where(c => c != third).ToArray();
        var discard = Select(HintMsg.Discard, 1, 1, reverse ? payments.Reverse().ToArray() : payments).Single();
        Check(discard.Id == CardId.GhostBelle, "preserve the only Impermanence and Maxx C by paying Ghost Belle");
        Move(discard, G);
        if (reverse)
            AddLink(third);
        duel.SolvingChainIndex = 1;
        Move(third, M, MainZone(Reverie));
        Solve(1);
        SamuelWithArmy(pumpkin, changshi, third, army, reverse);
    }

    private static void SamuelWithArmy(ClientCard pumpkin, ClientCard changshi, ClientCard third,
        ClientCard army, bool reverse)
    {
        var menu = Menu();
        OfferRanks(menu, reverse);
        Offer(menu, army, 2, Army * 16);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 4,
            "summon Samuel while Army remains a revival target");
        var bodies = new[] { pumpkin, third, changshi };
        var materials = Select(HintMsg.XyzMaterial, 2, 2, reverse ? bodies.Reverse().ToArray() : bodies);
        // The free planner can tie on different pairs. Only the occupied
        // search-slot cases (reversed offers) exercise the exact fallback.
        if (!reverse)
        {
            Check(materials.All(c => c.Level == 6 && c.Location == M),
                "the free planner selects two offered Level 6 bodies for Samuel");
            return;
        }
        Check(materials.Contains(third) && materials.Contains(changshi),
            "leave the linked Pumpking for Great and overlay Changshi with " + third.Name);
        duel.LastSummonPlayer = 0;
        ai.OnSpSummoning();
        foreach (var card in materials)
            Move(card, CardLocation.Overlay);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        var samuel = Put(Samuel, M, 5);
        samuel.RawOverlays.AddRange(materials.Select(c => c.Id));
        ai.OnSpSummoned();
        Check(ai.OnSelectChain(new[] { samuel }, new[] { Samuel * 16 }, new[] { false }, 0) == 0,
            "use Samuel at the summon response window");
        AddLink(samuel);
        Check(Select(HintMsg.RemoveXyz, 1, 1, third, changshi).Single() == changshi,
            "detach Changshi before reviving Army");
        samuel.RawOverlays.Remove(Changshi);
        Move(changshi, G);
        Check(Select(HintMsg.SpSummon, 1, 1, bot.Graveyard.Reverse().ToArray()).Single() == army,
            "revive Army over the detached Changshi");
        duel.SolvingChainIndex = 1;
        Move(army, M, 1);
        Solve(1);
        Check(!CanPlanActivation(Samuel), "preserve Samuel's spent use after the revival");
    }

    private enum AshReturn
    {
        Orphan, Reversed, Linked, Vortex, Lord, PendingArmy, NoLegion, Opposing
    }

    // Historical T22 with occupied planner slots. Fortification met Ash.
    // Hubrow recovered Pumpking, and Samuel revived our own Ash.
    private static void RecoverAshAndCall(AshReturn state)
    {
        Start();
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        var fort = Put(Fortification, S);
        AddLink(fort);
        AddLink(Put(Ash, G, 0, 1));
        Solve(2);
        Solve(1, true);
        Move(fort, G);
        var call = Put(Call, S, 2);
        var ash = Put(Ash, G);
        var great = Put(Great, M, 5);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Great));
        var pumpkin = Put(Ghost, CardLocation.Overlay);
        great.RawOverlays.AddRange(new[] { Hubrow, Ghost });
        AddLink(great, 1);
        var army = Put(Army, H);
        Solve(1);
        if (state != AshReturn.PendingArmy)
        {
            AddLink(army);
            Move(army, M);
            Solve(1);
            Move(army, CardLocation.Overlay);
        }
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        var samuel = Put(Samuel, M, 1);
        var detached = state == AshReturn.PendingArmy ? Put(Reverie, CardLocation.Overlay) : army;
        samuel.RawOverlays.AddRange(new[] { detached.Id, Changshi });
        AddLink(samuel);
        samuel.RawOverlays.Remove(detached.Id);
        Move(detached, G);
        Move(ash, M);
        Solve(1);
        if (state == AshReturn.Linked)
            call.AddCardTarget(Put(Snake, M, 3));
        if (state == AshReturn.Vortex)
            Put(CardId.VortexOfTime, H);
        if (state == AshReturn.Lord)
            Put(Eldlich, G);
        if (state == AshReturn.NoLegion)
            foreach (var rank in bot.ExtraDeck.Where(c => c.Id == Legion).ToArray())
                bot.ExtraDeck.Remove(rank);
        var enemyCard = state == AshReturn.Opposing ? Put(RaiOh, M, 0, 1) : null;
        var menu = Menu();
        Offer(menu, great, 6, Great * 16 + 2);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "use Great's effect to recover Ash: " + state);
        AddLink(great, 2);
        Check(Select(HintMsg.RemoveXyz, 1, 1, C(Hubrow, CardLocation.Overlay), pumpkin).Single() == pumpkin,
            "detach Pumpking to give the recycled Call a revival target");
        great.RawOverlays.Remove(Ghost);
        Move(pumpkin, G);
        var options = bot.GetMonsters().Concat(bot.GetSpells()).Concat(enemy.GetMonsters()).ToArray();
        if (state == AshReturn.Reversed)
            Array.Reverse(options);
        var targets = Select(HintMsg.ReturnToHand, 1, 2, options);
        Check(targets.Contains(ash), "return the revived Ash to hand");
        if (state != AshReturn.Orphan && state != AshReturn.Reversed)
        {
            Check(!targets.Contains(call) && (enemyCard == null ? targets.Count == 1 : targets.Contains(enemyCard)),
                "preserve Call when needed or answer the opponent first: " + state);
            return;
        }
        Check(targets.Contains(call), "also return the orphaned Call before climbing into Legion");
        duel.SolvingChainIndex = 1;
        Move(ash, H);
        Move(call, H);
        Solve(1);
        menu = Menu();
        call.ActionIndex[4] = 4;
        menu.SpellSetableCards.Add(call);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.SetSpell && action.Index == 4,
            "set the recovered Call for the next turn");
    }

    private static void SamuelMaterialsControl(bool hasArmy)
    {
        Start();
        var pumpkin = Put(Ghost, M);
        Put(Call, S).AddCardTarget(pumpkin);
        Check(ai.OnSelectEffectYn(pumpkin, Ghost * 16 + 1), "accept Pumpking in the two-body control");
        AddLink(pumpkin, 1);
        var changshi = Put(Changshi, M, 1);
        Solve(1);
        if (!hasArmy)
            Put(Hubrow, M, 2);
        AddLink(changshi);
        Put(hasArmy ? Army : CardId.GhostBelle, G);
        Solve(1);
        var menu = Menu();
        OfferRanks(menu, false);
        var action = ai.OnSelectIdleCmd(menu);
        bool samuel = action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 4;
        if (!hasArmy)
        {
            Check(!samuel, "hold the three-body Samuel route when only Ghost Belle can be revived");
            return;
        }
        Check(samuel && Select(HintMsg.XyzMaterial, 2, 2, changshi, pumpkin).Contains(pumpkin),
            "retain the original Pumpking and Changshi pair without a third body");
    }

    private static void ReverieDiscardControl(bool duplicate)
    {
        Start();
        var reverie = Put(Reverie, H);
        var other = Put(duplicate ? CardId.GhostBelle : CardId.MaxxC, H);
        var first = Put(CardId.InfiniteImpermanence, H);
        var menu = Menu();
        if (duplicate)
            Put(CardId.InfiniteImpermanence, H);
        Offer(menu, reverie, 6, Reverie * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "accept Reverie before the cost prompt");
        if (duplicate)
            AddLink(reverie);
        var payments = bot.Hand.Where(c => c != reverie).ToArray();
        var discard = Select(HintMsg.ToGrave, 1, 1, duplicate ? payments : new[] { first, other }).Single();
        Check(duplicate ? discard.Id == CardId.InfiniteImpermanence : discard == other,
            duplicate ? "spend a duplicate Impermanence before Ghost Belle" : "retain the only Impermanence without Belle");
        Move(discard, G);
        if (!duplicate)
            AddLink(reverie);
        Move(reverie, M);
        Solve(1);
    }

    // Opening 10. Grace and Hubrow are already on Great when the next
    // idle menu offers both the Legion overlay and Changshi's mill.
    private static void GraceOpening(bool reverse, bool offerLegion = true, bool ashSearch = false)
    {
        Start();
        var pumpkin = Put(Ghost, H);
        var hubrow = Put(Hubrow, H);
        Put(CardId.GhostBelle, H);
        Put(CardId.MaxxC, H);
        Put(CardId.InfiniteImpermanence, H);
        var menu = Menu();
        Offer(menu, pumpkin, 9, Ghost * 16);
        hubrow.ActionIndex[0] = 3;
        menu.SummonableCards.Add(hubrow);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3,
            "summon Hubrow before spending the drawn Pumpking");
        Move(hubrow, M, 2);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        AddLink(hubrow, 1);
        duel.SolvingChainIndex = 1;
        Pick(CardId.VampireGrace, HintMsg.ToGrave, D, Ghost, Army, CardId.VampireGrace, Eldlich);
        var grace = Put(CardId.VampireGrace, G);
        Check(!ai.OnSelectYesNo(Hubrow * 16 + 3), "leave Grace in the graveyard for the paid revival");
        Solve(1);
        AddLink(pumpkin);
        var call = Put(Call, S);
        Move(pumpkin, G);
        Solve(1);
        AddLink(call);
        Move(pumpkin, M);
        call.AddCardTarget(pumpkin);
        Solve(1);
        Check(ai.OnSelectEffectYn(pumpkin, Ghost * 16 + 1), "accept Pumpking to recruit Changshi before Grace");
        AddLink(pumpkin, 1);
        var changshi = Put(Changshi, M, 1);
        Solve(1);
        Check(ai.OnSelectEffectYn(grace, CardId.VampireGrace * 16), "accept the Vampire Grace revival");
        AddLink(grace);
        bot.LifePoints -= 2000;
        Move(grace, M, 3);
        Solve(1);
        AddLink(hubrow, 2);
        Move(grace, CardLocation.Overlay);
        Move(hubrow, CardLocation.Overlay);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Great));
        var great = Put(Great, M, 5);
        great.RawOverlays.AddRange(new[] { Hubrow, CardId.VampireGrace });
        Solve(1);
        Check(ai.OnSelectEffectYn(great, Great * 16 + 1), "accept Great's search on the Grace line");
        AddLink(great, 1);
        ClientCard army = null;
        if (ashSearch)
        {
            AddLink(Put(Ash, G, 0, 1));
            Solve(2);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            Pick(Army, HintMsg.AddToHand, D, Snake, Ghost, Call, Army, Forgotten);
            army = Put(Army, H);
        }
        Solve(1, ashSearch);
        menu = Menu();
        var legion = bot.ExtraDeck.First(c => c.Id == Legion);
        legion.ActionIndex[1] = 8;
        if (offerLegion && reverse)
            menu.SpecialSummonableCards.Add(legion);
        OfferRanks(menu, reverse);
        if (offerLegion && !reverse)
            menu.SpecialSummonableCards.Add(legion);
        if (army != null)
            Offer(menu, army, 6, Army * 16);
        Offer(menu, great, 7, Great * 16 + 2);
        Offer(menu, changshi, 5, Changshi * 16);
        action = ai.OnSelectIdleCmd(menu);
        if (!offerLegion || ashSearch)
        {
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
                "retain Changshi's mill when the Legion offer or searched Army is missing");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 8,
            "overlay Great with Legion before sending Eldlich or summoning Army");
        Check(Select(HintMsg.XyzMaterial, 1, 1, great).Single() == great,
            "use the offered Great as Legion's base");
        ai.OnSpSummoning();
        Move(great, CardLocation.Overlay);
        bot.ExtraDeck.Remove(legion);
        legion = Put(Legion, M, 5);
        legion.RawOverlays.AddRange(new[] { Hubrow, CardId.VampireGrace, Great });
        ai.OnSpSummoned();
        menu = Menu();
        OfferRanks(menu, reverse);
        Offer(menu, army, 6, Army * 16);
        Offer(menu, changshi, 5, Changshi * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "mill for Samuel after climbing to Legion");
        AddLink(changshi);
        duel.SolvingChainIndex = 1;
        Pick(Eldlich, HintMsg.ToGrave, D, Bloom, CardId.Mezuki, Eldlich, Ash);
        var lord = Put(Eldlich, G);
        Solve(1);

        menu = Menu();
        Offer(menu, army, 6, Army * 16);
        Offer(menu, lord, 9, Eldlich * 16 + 1);
        OfferRanks(menu, reverse);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 4,
            "summon Samuel before using Army or spending Call on Eldlich");
        var pair = Select(HintMsg.XyzMaterial, 2, 2, changshi, pumpkin);
        ai.OnSpSummoning();
        call.RemoveCardTarget(pumpkin);
        foreach (var card in pair)
            Move(card, CardLocation.Overlay);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Samuel));
        var samuel = Put(Samuel, M);
        samuel.RawOverlays.AddRange(pair.Select(c => c.Id));
        ai.OnSpSummoned();

        menu = Menu();
        Offer(menu, army, 6, Army * 16);
        Offer(menu, lord, 9, Eldlich * 16 + 1);
        Offer(menu, samuel, 2, Samuel * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2,
            "activate Samuel with Eldlich in the graveyard");
        AddLink(samuel);
        Check(Select(HintMsg.RemoveXyz, 1, 1, changshi, pumpkin).Single() == pumpkin,
            "detach Pumpking and retain Changshi under Samuel");
        samuel.RawOverlays.Remove(Ghost);
        Move(pumpkin, G);
        Check(Select(HintMsg.SpSummon, 1, 1, pumpkin, lord).Single() == lord,
            "revive Eldlich over the newly detached Pumpking");
        duel.SolvingChainIndex = 1;
        Move(lord, M, 1);
        Solve(1);
        menu = Menu();
        var angel = bot.ExtraDeck.Single(c => c.Id == CardId.FallenAngelOfTheGoldenLand);
        angel.ActionIndex[1] = 3;
        menu.SpecialSummonableCards.Add(angel);
        Offer(menu, army, 6, Army * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "summon Army after the Eldlich revival and before Fallen Angel");
    }

    private static void StareWithoutSearchSlot()
    {
        Start();
        var stare = Put(Snake, H);
        Put(Ghost, H);
        var menu = Menu();
        Offer(menu, stare, 7, Snake * 16);
        var slots = (System.Threading.SemaphoreSlim)typeof(PumpkingExecutor)
            .GetField("SearchSlots", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        int held = 0;
        try
        {
            while (slots.Wait(0))
                held++;
            var action = ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
                "accept the legal Stare fallback after the search wait expires");
            AddLink(stare);
            Move(stare, G);
            Check(CostObserved(), "observe the Stare payment even when the planner timed out");
            StareAfterUni(UniInterruption.Mill, true);
            RecoverUniDiscard(BloomRecovery.Live, true);
            ChangshiOpening(true, true);
            ChangshiOpening(false, true);
            ChangshiOpening(true, false, true);
            ChangshiOpening(false, false, true);
            ReverieDiscardControl(true);
            ReverieDiscardControl(false);
            SamuelMaterialsControl(true);
            SamuelMaterialsControl(false);
            GraceOpening(true);
            GraceOpening(false, offerLegion: false);
            GraceOpening(false, ashSearch: true);
            TributeArmy(ChangshiTribute.AfterMezuki, true);
            foreach (AshReturn state in Enum.GetValues(typeof(AshReturn)))
                RecoverAshAndCall(state);
        }
        finally
        {
            if (held > 0)
                slots.Release(held);
        }
    }

    private static void NormalAfterReverie()
    {
        foreach (int id in new[] { Hubrow, Bloom })
        {
            Start();
            var reverie = Put(Reverie, H);
            var starter = Put(id, H);
            Move(reverie, M);
            duel.LastSummonPlayer = 0;
            duel.SummoningCards.Add(reverie);
            reverie.IsSpecialSummoned = true;
            ai.OnSpSummoned();
            duel.SummoningCards.Clear();
            var menu = Menu();
            starter.ActionIndex[0] = 3;
            menu.SummonableCards.Add(starter);
            var action = ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3,
                "Reverie leaves the offered Normal Summon for " + starter.Name);
            Move(starter, M, 1);
            ai.OnSummoning();
            Check((int)typeof(PumpkingExecutor).GetField("summonCount", Hidden).GetValue(ai.Executor) == 0,
                "consume the Normal Summon on its own announcement");
        }
    }

    private static void LastBlocker()
    {
        foreach (int life in new[] { 8000, 3800, 2300, 1500, 1000 })
        {
            Start();
            if (life != 8000)
            {
                duel.Turn = 4;
                ai.OnNewTurn();
                ai.OnNewPhase();
                var baxia = Put(83755611, M, 0, 1);
                if (life == 1000)
                    baxia.Position = (int)CardPosition.FaceUpDefence;
            }
            bot.LifePoints = life;
            Put(CardId.DoomkingBalerdroch, H);
            Put(Army, H);
            var field = Put(Forgotten, H);
            Put(Changshi, H);
            var blocker = Put(CardId.Mezuki, H);
            var choices = Menu();
            blocker.ActionIndex[3] = 4;
            choices.SummonableCards.Add(blocker);
            choices.MonsterSetableCards.Add(blocker);
            choices.SpellSetableCards.Add(field);
            Offer(choices, field, 8, Forgotten * 16);
            var action = ai.OnSelectIdleCmd(choices);
            if (life == 1500 || life == 2300)
                Check(action.Action == MainPhaseAction.MainAction.SetMonster && action.Index == 4,
                    "set a stranded Mezuki to block visible lethal damage");
            else
                Check(action.Action == MainPhaseAction.MainAction.ToEndPhase,
                    "keep Mezuki in hand without a visible lethal threat");
        }
        Start();
        duel.Turn = 4;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.LifePoints = 1500;
        Put(83755611, M, 0, 1);
        var primary = Put(Ghost, H);
        var mezuki = Put(CardId.Mezuki, H);
        var menu = Menu();
        menu.MonsterSetableCards.Add(mezuki);
        Offer(menu, primary, 2, Ghost * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "a live Pumpking starter takes priority over setting Mezuki");
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        DecksManager.Init();
        VarudrasDetach();
        StareTargets();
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
        PaidStare(true);
        PaidStare(false);
        BurialStarter();
        Restrictions(true);
        Restrictions(false);
        Resources();
        RankSix(true, false);
        RankSix(false, false);
        RankSix(false, false, true);
        RankSix(true, true);
        SamuelAfterAsh(CardId.GhostBelle);
        SamuelAfterAsh(Uni);
        SamuelAfterAsh(Bloom, true);
        SamuelAfterAsh(CardId.MaxxC);
        SamuelAfterAsh(Great);
        ArmyEffects(Army * 16 + 1);
        ArmyEffects(Army * 16 + 1, negated: true);
        ArmyEffects(-1);
        ArmyEffects(0, negated: true);
        ArmyEffects(Army * 16 + 1, opponent: true);
        ArmyEffects(Army * 16 + 1, full: true);
        GreatSearch(false, Typhoon);
        GreatSearch(true, Cyclone);
        GreatSearch(false, 0);
        GreatSearch(true, 0);
        GreatSearch(false, 0, drawnForgotten: true);
        GreatSearch(false, Cyclone, spareCalls: H);
        GreatSearch(false, Cyclone, spareCalls: CardLocation.Removed);
        StareAfterGreat(false);
        StareAfterGreat(true);
        DeltaStarter(false);
        DeltaStarter(true);
        DeltaAfterEldlich(false);
        DeltaAfterEldlich(true);
        DeltaRecoveryReset(false);
        DeltaRecoveryReset(true);
        Finishers();
        UniDiscard();
        AttackEligibility();
        RecoverUni(false);
        RecoverUni(true);
        foreach (BloomRecovery state in Enum.GetValues(typeof(BloomRecovery)))
            RecoverUniDiscard(state);
        RecoverEldlich(true, false);
        RecoverEldlich(false, false);
        RecoverEldlich(true, true);
        EmergencyLock();
        ForgottenTrigger();
        MirrorTargets(false);
        MirrorTargets(true);
        StareBeforePendingSend();
        // The Varuroon cases replay its public GY trigger in an opposing
        // Main Phase with Legion available, as a counterfactual to the trace.
        foreach (int reviver in new[] { 85315450, 53927851 })
            foreach (LegionWindow window in Enum.GetValues(typeof(LegionWindow)))
                LegionAgainstRevival(window, reviver);
        LegionAgainstFieldEffect(false);
        LegionAgainstFieldEffect(true);
        foreach (LegionBattle state in Enum.GetValues(typeof(LegionBattle)))
            LegionBeforeBattle(state);
        foreach (ChangshiTribute state in Enum.GetValues(typeof(ChangshiTribute)))
            TributeArmy(state);
        foreach (ImpermanenceWindow window in Enum.GetValues(typeof(ImpermanenceWindow)))
            ImpermanenceUnderTrigger(window);
        ImpermanenceUnderSoldier(3, false);
        ImpermanenceUnderSoldier(2, false);
        ImpermanenceUnderSoldier(3, true);
        LastBlocker();
        NormalAfterReverie();
        DirectAttackCall(2300, false, false, false);
        DirectAttackCall(2000, false, true, false);
        DirectAttackCall(2301, false, false, false);
        DirectAttackCall(1500, true, false, false);
        DirectAttackCall(1500, false, false, true);
        DirectAttackCall(2000, false, true, false, 0x1000, true);
        DirectAttackCall(500, false, false, false, 0x4000000);
        DirectAttackCall(500, false, false, false, 0x10);
        StrandedStare(true);
        StrandedStare(false);
        StrandedStare(true, true);
        StrandedStare(true, true, false);
        StrandedStare(true, true, macro: true);
        ResetDiscardedCall(false);
        ResetDiscardedCall(true);
        StareAfterUni(UniInterruption.Mill);
        StareAfterUni(UniInterruption.Mill, true);
        StareAfterUni(UniInterruption.BloomSearch);
        StareAfterUni(UniInterruption.DrawnBloom);
        StareAfterUni(UniInterruption.AllCallsDrawn);
        StareAfterUni(UniInterruption.CallSet, true);
        StareAfterUni(UniInterruption.CallsBanished);
        StareAfterUni(UniInterruption.Macro);
        ChangshiOpening(true, false);
        ChangshiOpening(false, false);
        GraceOpening(false);
        StareWithoutSearchSlot();
        DirectAttackCall(SkillDrain, 1);
        DirectAttackCall(SkillDrain, 0);
        DirectAttackCall(Snake, 1);
        DirectAttackCall(Necrovalley, 1);
        DirectAttackCall(Necrovalley, 0);
        DirectAttackCall(Necrovalley, 1, true);
        BattleOrder();
        Console.WriteLine(ok+" assertions passed");
    }
}
