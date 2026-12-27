using System;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Run against WindBot.exe from its output directory, passing the Standard CDB and AI_ChaosRitual.ydk.
internal static class ChaosRitualChecks
{
    private const int Griffoh = 97462632, BlackChaos = 98684220, Shuffle = 24749710;
    private const int Ritual = 33599853, Skull = 24088928, Magician = 44001993, Soldier = 70405001;
    private static int passed;
    private static Duel duel;
    private static GameAI ai;

    private static void Check(string name, bool ok)
    {
        if (!ok)
            throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        ++passed;
    }

    private static ClientCard Card(int id, CardLocation where, int player = 0)
    {
        var card = new ClientCard(id, where, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack" })
            typeof(ClientCard).GetProperty(key).SetValue(card, typeof(NamedCard).GetProperty(key).GetValue(card.Data, null), null);
        return card;
    }

    private static void Link(ClientCard card, int offset, bool resolve)
    {
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, ai.Executor.Util.GetStringId(card.Id, offset)));
        duel.LastChainPlayer = card.Controller;
        duel.SolvingChainIndex = resolve ? 1 : 0;
    }

    private static ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private static void CheckOpening(ClientField bot)
    {
        var shuffle = Card(Shuffle, CardLocation.SpellZone);
        var skull = Card(Skull, CardLocation.Deck);
        var griffoh = Card(Griffoh, CardLocation.Grave);
        var black = Card(BlackChaos, CardLocation.Grave);
        var magician = Card(Magician, CardLocation.Hand);
        var ritual = Card(Ritual, CardLocation.Grave);
        Link(Card(Griffoh, CardLocation.Hand), 0, true);
        Check("Griffoh sets Mind Shuffle", Pick(HintMsg.Set, Card(77456448, CardLocation.Deck),
            Card(Shuffle, CardLocation.Deck)).Id == Shuffle);
        ai.OnChainEnd();
        Link(shuffle, 0, true);
        Check("Search Skull", Pick(HintMsg.AddToHand, Card(Soldier, CardLocation.Deck), skull) == skull);
        bot.SetInitialDeck(new[] { NamedCard.Get(Ritual) });
        var lastSkull = Card(Skull, CardLocation.Hand);
        Check("Discard the last Skull even when the Deck count is zero",
            Pick(HintMsg.Discard, Card(84192580, CardLocation.Hand), lastSkull) == lastSkull);
        ai.OnChainEnd();
        Link(Card(Skull, CardLocation.Grave), 1, false);
        var cost = Card(Ritual, CardLocation.Deck);
        Check("Pay with Deck copy", Pick(HintMsg.ToGrave, Card(Ritual, CardLocation.Hand), cost) == cost);
        duel.SolvingChainIndex = 1;
        Check("Skull finds Magician", Pick(HintMsg.AddToHand, Card(Soldier, CardLocation.Deck),
            Card(44001994, CardLocation.Deck)).Id == Magician);
        ai.OnChainEnd();
        Link(ritual, 1, true);
        var recovered = Card(Skull, CardLocation.Grave);
        Check("After a lost search retrieve a ritual monster",
            Pick(HintMsg.AddToHand, recovered, Card(Magician, CardLocation.Grave)).Id == Magician);
        bot.Hand.Add(magician);
        Check("With a boss ready retrieve Skull", Pick(HintMsg.AddToHand, black, griffoh, recovered) == recovered);
        ai.OnChainEnd();
        Link(Card(Ritual, CardLocation.SpellZone), 0, true);
        Check("Ritual Summon Magician", Pick(HintMsg.SpSummon, Card(Soldier, CardLocation.Hand), magician) == magician);
        griffoh.OpParam1 = 1;
        griffoh.OpParam2 = 8;
        black.OpParam1 = 8;
        var options = new[] { black, griffoh };
        Check("Use the offered Level 8 replacement", ai.OnSelectSum(options, new ClientCard[0],
            8, 1, 2, HintMsg.Release, false).Single() == griffoh);
        griffoh.OpParam2 = 0;
        Check("Without replacement use Black Chaos", ai.OnSelectSum(options, new ClientCard[0],
            8, 1, 2, HintMsg.Release, false).Single() == black && griffoh.OpParam2 == 0);
        Check("Confirm a finishable ritual", ai.OnSelectCard(options, 0, 1, HintMsg.Release, true).Count == 0);
        Link(Card(Magician, CardLocation.MonsterZone), 0, true);
        Check("Recover Ritual before Crimson Call", Pick(HintMsg.AddToHand,
            Card(99398682, CardLocation.Grave), ritual) == ritual);
        ai.OnChainEnd();
    }

    private static void CheckSwap(ClientField bot)
    {
        duel.Player = 1;
        duel.Turn = 2;
        bot.Hand.Clear();
        bot.MonsterZone[0] = Card(Magician, CardLocation.MonsterZone);
        var shuffle = Card(Shuffle, CardLocation.SpellZone);
        bot.SpellZone[0] = shuffle;
        ai.Executor.OnNewTurn();
        Link(shuffle, 0, true);
        Check("Search Soldier before Unity", Pick(HintMsg.AddToHand, Card(97818130, CardLocation.Deck),
            Card(70405002, CardLocation.Deck)).Id == Soldier);
        ai.OnChainEnd();
        var soldier = Card(Soldier, CardLocation.Hand);
        bot.Hand.Add(soldier);
        int swap = ai.Executor.Util.GetStringId(Shuffle, 1);
        Link(Card(18144506, CardLocation.SpellZone, 1), 0, false);
        Check("Keep protection against Duster", !ai.OnSelectEffectYn(shuffle, swap) && !ai.HaveSelectedCards());
        var enemy = Card(8240199, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = enemy;
        Link(enemy, 0, false);
        Check("Swap on enemy activation", ai.OnSelectEffectYn(shuffle, swap));
        Link(shuffle, 1, true);
        Check("Summon Soldier from actual hand offer", Pick(HintMsg.SpSummon,
            Card(97818130, CardLocation.Hand), soldier) == soldier);
        ai.OnChainEnd();
        Link(Card(94145021, CardLocation.Hand, 1), 0, true);
        ai.Executor.OnChainSolved(1);
        ai.OnChainEnd();
        Link(shuffle, 0, false);
        Check("Droll stops the search", !ai.OnSelectEffectYn(shuffle, ai.Executor.Util.GetStringId(Shuffle, 0)));
        ++duel.Turn;
        ai.Executor.OnNewTurn();
        Check("New turn restores search", ai.OnSelectEffectYn(shuffle, ai.Executor.Util.GetStringId(Shuffle, 0)));
    }

    private static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        Deck deck = Deck.Load(args[1]);
        duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        ClientField bot = duel.Fields[0];
        bot.Init(deck.Cards.Count, 0, 0);
        bot.SetInitialDeck(deck.Cards);
        duel.Fields[1].Init(40, 0, 1);
        ai = new GameAI(new GameClient(new WindBotInfo { Deck = "ChaosRitual", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        Check("Registered ritual list", ai.Executor.Deck == "AI_ChaosRitual" && bot.HasInDeck(Shuffle));
        CheckOpening(bot);
        bot.SetInitialDeck(deck.Cards);
        CheckSwap(bot);
        Console.WriteLine("PASS {0} ChaosRitual checks", passed);
    }
}
