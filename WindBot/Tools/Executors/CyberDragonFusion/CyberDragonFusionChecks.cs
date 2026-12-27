using System;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.CyberDragonFusionExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic legal offers. Run against the Standard CDB and AI_CyberDragonFusion.ydk.
internal static class CyberDragonFusionChecks
{
    private static Deck deck;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int checks;

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("FAIL " + message);
        Console.WriteLine("PASS " + message);
        checks++;
    }

    private static ClientCard Make(int id, CardLocation location)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = 0 };
    }

    private static ClientCard Body(int id, int slot)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        card.Sequence = slot;
        bot.MonsterZone[slot] = card;
        return card;
    }

    private static void Start()
    {
        duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count, 0, 0);
        bot.SetInitialDeck(deck.Cards);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        foreach (NamedCard card in deck.ExtraCards)
            bot.ExtraDeck.Add(Make(card.Id, CardLocation.Extra));
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "CyberDragonFusion", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static Action Offer(bool bond, bool little = false)
    {
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        if (bond)
        {
            duel.MainPhase.ActivableCards.Add(Make(Id.Bond, CardLocation.Hand));
            duel.MainPhase.ActivableDescs.Add(0);
            duel.MainPhase.ActivableIndexes.Add(0);
        }
        if (little)
            duel.MainPhase.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Little));
        return ai.OnSelectIdleCmd(duel.MainPhase).Action;
    }

    private static void ResolveFusion(int spell, int fusion, bool negated = false)
    {
        ClientCard card = Make(spell, CardLocation.SpellZone);
        ai.OnChaining(card, 0);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, 0, 0));
        duel.LastChainPlayer = 0;
        duel.SolvingChainIndex = 1;
        if (negated)
            duel.NegatedChainIndexList.Add(1);
        else
        {
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == fusion));
            ai.OnMove(Body(fusion, 0), 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        }
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
    }

    private static void BondChecks()
    {
        Start();
        Check(NamedCard.Get(Id.Eternity).Attack == 2800 && NamedCard.Get(Id.Rampage).Attack == 2100
            && NamedCard.Get(Id.Dawn).Attack == 0, "Printed Fusion attacks match the Standard deck");
        Check(Offer(true) == Action.Activate, "First Power Bond can resolve safely");
        ResolveFusion(Id.Bond, Id.Rampage);
        Check(Offer(true) == Action.ToEndPhase, "Do not stack two Rampage damage payments at 8000 LP");
        bot.MonsterZone[0] = null;
        Check(Offer(true) == Action.ToEndPhase, "Using Rampage as material does not clear End Phase damage");
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Offer(true) == Action.Activate, "Damage does not carry over to another turn");
        Start();
        ResolveFusion(Id.Bond, Id.Rampage, true);
        Check(Offer(true) == Action.Activate, "A negated Bond leaves no pending damage");
        ResolveFusion(Id.Cyberload, Id.Rampage);
        Check(Offer(true) == Action.Activate, "Cyberload summoning Rampage does not incur Bond damage");
        Start();
        ResolveFusion(Id.Bond, Id.Dawn);
        Check(Offer(true) == Action.Activate, "Zero original ATK does not incur Bond damage");
        Start();
        bot.LifePoints = 2800;
        Check(Offer(true) == Action.ToEndPhase, "Avoid lethal damage when Eternity may be required");
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Eternity));
        Check(Offer(true) == Action.Activate, "Rampage is affordable with Eternity out of the Extra Deck");
        bot.LifePoints = 2100;
        Check(Offer(true) == Action.ToEndPhase, "Do not spend the last 2100 LP on Rampage");
    }

    private static void LittleKnightChecks()
    {
        Start();
        ClientCard wurm = Body(Id.Wurm, 0);
        ClientCard nachster = Body(Id.Nachster, 1);
        Check(Offer(false) == Action.ToEndPhase, "Never synthesize Little Knight through a Machine lock");
        Check(Offer(true, true) == Action.Activate, "Preserve the Fusion route before the fallback");
        Check(Offer(false, true) == Action.SpSummon, "Use stranded Wurm and Nachster on turn one");
        var selected = ai.OnSelectCard(new[] { nachster, wurm }, 2, 2, HintMsg.LinkMaterial, false);
        Check(selected.Count == 2 && selected.Contains(wurm) && selected.Contains(nachster),
            "Use the two offered effect monsters");
        ai.CleanSelectMaterials();
        duel.Turn = 3;
        Check(Offer(false, true) == Action.ToEndPhase, "Keep bodies before combat");
        duel.Phase = DuelPhase.Main2;
        Check(Offer(false, true) == Action.SpSummon, "Convert spent bodies in Main Phase 2");
        ai.CleanSelectMaterials();
        Body(Id.Rampage, 2);
        Check(Offer(false, true) == Action.ToEndPhase, "Preserve Wurm for Nova when Rampage is on the field");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        Check(DecksManager.HasDeck("CyberDragonFusion") && deck != null && deck.Cards.Count == 43
            && deck.ExtraCards.Count == 15, "CyberDragonFusion registration and 43/15 list");
        BondChecks();
        LittleKnightChecks();
        Console.WriteLine("Passed {0} CyberDragonFusion checks.", checks);
        return 0;
    }
}
