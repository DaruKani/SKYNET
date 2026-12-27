// Synthetic legal offers and callback timing for Odion. Run beside WindBot.exe with the Standard CDB.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.OdionExecutor.CardId;

internal sealed class OdionChecks
{
    private const int Duster = 18144506;
    private static int passed;
    private readonly Duel duel = new Duel { Turn = 2, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI ai;
    private ClientField Bot { get { return duel.Fields[0]; } }
    private ClientField Enemy { get { return duel.Fields[1]; } }

    private OdionChecks()
    {
        Bot.Init(40, 0, 0);
        Enemy.Init(40, 0, 1);
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Odion", Dialog = "default" }), duel);
        ai.Executor = new OdionExecutor(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static void Check(bool success, string label)
    {
        if (!success) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        ++passed;
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int slot = 0,
        int player = 0, bool set = false)
    {
        var card = new ClientCard(id, location, slot, (int)(set ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack))
        {
            Controller = player
        };
        if (card.Data != null)
            typeof(ClientCard).GetProperty("Type").SetValue(card, card.Data.Type);
        return card;
    }

    private void Chain(ClientCard card)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16));
        duel.LastChainPlayer = card.Controller;
    }

    private void Verdict()
    {
        ClientCard verdict = Bot.SpellZone[0] = Card(Id.VerdictOfAnubis, CardLocation.SpellZone, 0, 0, true);
        Bot.SpellZone[1] = Card(Id.ApophisTheSerpent, CardLocation.SpellZone, 1, 0, true);
        Bot.SpellZone[2] = Card(Id.StatueOfAnguishPattern, CardLocation.SpellZone, 2, 0, true);
        Bot.SpellZone[5] = Card(Id.TreasuresOfTheKings, CardLocation.SpellZone, 5);
        Enemy.MonsterZone[0] = Card(0, CardLocation.MonsterZone, 0, 1, true);
        var offer = new[] { verdict };
        int desc = Id.VerdictOfAnubis * 16;
        Check(ai.OnSelectChain(offer, new[] { desc }, new[] { false }) == -1, "no response without an opposing link");
        Chain(Enemy.SpellZone[0] = Card(Duster, CardLocation.SpellZone, 0, 1));
        Check(ai.OnSelectChain(offer, new[] { desc }, new[] { false }) == 0, "Verdict answers an opposing Spell");
        Chain(verdict);
        duel.SolvingChainIndex = 2;
        Check(ai.OnSelectYesNo(desc + 1), "Treasures supplies the Temple name for Verdict against a hidden monster");
        Enemy.MonsterZone[0] = null;
        Check(!ai.OnSelectYesNo(desc + 1), "empty monster zone after interruption");
    }

    private void Search()
    {
        ClientCard mark = Bot.MonsterZone[0] = Card(Id.TheManWithTheMark, CardLocation.MonsterZone);
        ClientCard temple = Card(Id.TempleOfTheKings);
        ClientCard field = Card(Id.TreasuresOfTheKings);
        ClientCard verdict = Card(Id.VerdictOfAnubis);
        Check(ai.OnSelectEffectYn(mark, mark.Id * 16), "accept Mark");
        Check(!ai.HaveSelectedCards(), "no preselection before Mark resolves");
        Chain(mark);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { temple, field }, 1, 1, HintMsg.OperateCard, false).Single() == field,
            "Mark finds missing field");
        Check(ai.OnSelectOption(new[] { 1191, 1190 }) == 1, "return the offered index for add to hand");
        Bot.Hand.Add(Card(Id.TreasuresOfTheKings, CardLocation.Hand));
        Check(ai.OnSelectCard(new[] { field, temple }, 1, 1, HintMsg.OperateCard, false).Single() == temple,
            "with Treasures in hand get Temple");
        Bot.Hand.Clear();
        Bot.SpellZone[5] = Card(Id.TreasuresOfTheKings, CardLocation.SpellZone, 5);
        Check(ai.OnSelectCard(new[] { field, temple }, 1, 1, HintMsg.OperateCard, false).Single() == temple,
            "an active Treasures still needs the real Temple");
        Bot.Hand.Add(Card(Id.TempleOfTheKings, CardLocation.Hand));
        Check(ai.OnSelectCard(new[] { field, verdict }, 1, 1, HintMsg.OperateCard, false).Single() == verdict,
            "Verdict is a legal follow-up when both engine Spells are covered");
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        ai.OnNewTurn();
        Check(ai.OnSelectEffectYn(mark, mark.Id * 16), "Mark resets next turn");
    }

    private void SecondSet()
    {
        Bot.SpellZone[5] = Card(Id.TreasuresOfTheKings, CardLocation.SpellZone, 5);
        Bot.SpellZone[0] = Card(Id.ApophisTheSerpent, CardLocation.SpellZone, 0, 0, true);
        ClientCard called = Card(Id.CalledByTheGrave, CardLocation.Hand);
        ClientCard poly = Card(Id.SuperPolymerization, CardLocation.Hand);
        ClientCard ash = Card(Id.AshBlossomJoyousSpring, CardLocation.Hand);
        Bot.Hand.Add(called);
        Bot.Hand.Add(poly);
        Bot.Hand.Add(ash);
        called.ActionIndex[4] = 2;
        poly.ActionIndex[4] = 7;
        duel.MainPhase.SpellSetableCards.Add(called);
        duel.MainPhase.SpellSetableCards.Add(poly);
        duel.MainPhase.MonsterSetableCards.Add(ash);
        MainPhaseAction action = ai.OnSelectIdleCmd(duel.MainPhase);
        Check(action.Action == MainPhaseAction.MainAction.SetSpell && action.Index == 7,
            "Set Super Polymerization before spending the Normal Summon or Called by the Grave");
    }

    private void SerketCost()
    {
        Bot.SpellZone[5] = Card(Id.TreasuresOfTheKings, CardLocation.SpellZone, 5);
        ClientCard serket = Card(Id.MercilessScorpionOfSerket, CardLocation.Hand);
        Bot.Hand.Add(serket);
        duel.MainPhase.SpecialSummonableCards.Add(serket);
        Check(ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon,
            "Treasures enables Merciless Scorpion");
        ClientCard spare = Card(Id.AnubisTheLastJudge);
        var offered = new[] { Card(Id.NibiruThePrimalBeing), spare, Card(Id.AnubisTheLastJudge) };
        Check(ai.OnSelectCard(offered, 1, 1, HintMsg.Remove, true).Single() == spare,
            "banish a spare Anubis from the Deck and keep Nibiru");
    }

    private void Breakers()
    {
        ClientCard duster = Card(Duster, CardLocation.Hand);
        Bot.Hand.Add(duster);
        Enemy.SpellZone[0] = Card(0, CardLocation.SpellZone, 0, 1, true);
        Enemy.SpellZone[1] = Card(0, CardLocation.SpellZone, 1, 1, true);
        Check(ai.OnSelectEffectYn(duster, -1), "side-deck Duster can clear two unknown sets");
        ClientCard garura = Card(Id.GaruraWingsOfResonantLife, CardLocation.Grave);
        Bot.Graveyard.Add(garura);
        Check(ai.OnSelectEffectYn(garura, garura.Id * 16), "Garura draws from the GY");
        while (Bot.Deck.Count > 1) Bot.Deck.RemoveAt(0);
        Check(!ai.OnSelectEffectYn(garura, garura.Id * 16), "preserve a final draw");
    }

    private static void Main(string[] args)
    {
        Config.Load(new string[0]);
        Program.InitDatas(Path.GetFullPath(args[0]));
        new OdionChecks().Verdict();
        new OdionChecks().Search();
        new OdionChecks().SecondSet();
        new OdionChecks().SerketCost();
        new OdionChecks().Breakers();
        Console.WriteLine("{0} synthetic checks passed.", passed);
    }
}
